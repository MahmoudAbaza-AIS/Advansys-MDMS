extern alias worker;

using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Advansys.Data;
using Advansys.Data.PostgreSql;
using Advansys.Data.SqlServer;
using DotNet.Testcontainers.Containers;
using Microsoft.Data.SqlClient;
using Testcontainers.MsSql;
using Advansys.Mdms.Application.Common;
using Advansys.Mdms.Application.Features.Usage;
using Advansys.Mdms.Application.Security;
using Advansys.Mdms.DbTool;
using Advansys.Mdms.Domain.Time;
using Advansys.Mdms.Infrastructure.Data;
using Advansys.Mdms.Landing;
using worker::Advansys.Mdms.Worker;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Advansys.Mdms.Integration.Tests;

/// <summary>
/// End-to-end environment: disposable PostgreSQL 16 with the generated schema installed by the real installer,
/// the three runtime logins, test users per role, the API hosted in-process (Jwt mode) and the real worker loops.
/// </summary>
public sealed class MdmsFixture : IAsyncLifetime
{
    /// <summary>Password of every seeded test user.</summary>
    public const string Password = "Integration1Test";

    /// <summary>Provider under test: PostgreSql (default) or SqlServer (set MDMS_IT_PROVIDER=SqlServer).</summary>
    public static string Provider { get; } = Environment.GetEnvironmentVariable("MDMS_IT_PROVIDER") is { Length: > 0 } p ? p : "PostgreSql";

    public static bool IsSqlServer => Provider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase);

    private readonly IDatabaseContainer container = IsSqlServer
        ? new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build()
        : new PostgreSqlBuilder("postgres:16-alpine").Build();

    public string SetupConnection { get; private set; } = string.Empty;

    public string AppConnection { get; private set; } = string.Empty;

    public string HesConnection { get; private set; } = string.Empty;

    public WebApplicationFactory<Program> Api { get; private set; } = null!;

    public LocalCalendar Calendar { get; } = LocalCalendar.ForId("Africa/Cairo");

    public FakeBilling Billing { get; } = new();

    /// <summary>Log entries written by the in-process API (level, category, message).</summary>
    public CapturedLogs Logs { get; } = new();

    public async ValueTask InitializeAsync()
    {
        await this.container.StartAsync();
        var pw = new LoginPasswords(Secret(), Secret(), Secret());
        if (IsSqlServer)
        {
            var master = new SqlConnectionStringBuilder(this.container.GetConnectionString()) { Pooling = false };
            await using (var m = await Open(master.ConnectionString))
            {
                await m.ExecuteRawAsync("CREATE DATABASE mdms_it");
            }

            this.SetupConnection = new SqlConnectionStringBuilder(master.ConnectionString) { InitialCatalog = "mdms_it" }.ConnectionString;
            var scripts = ScriptSet.Load(Path.Combine(RepoRoot(), "database", "generated", "sqlserver"));
            await new SqlServerInstaller(this.SetupConnection).InstallAsync(scripts, pw, new DateOnly(2026, 11, 25), new DateOnly(2026, 12, 15));
        }
        else
        {
            this.SetupConnection = this.container.GetConnectionString();
            var scripts = ScriptSet.Load(Path.Combine(RepoRoot(), "database", "generated", "postgresql"));
            await new PostgreSqlInstaller(this.SetupConnection).InstallAsync(scripts, pw, new DateOnly(2026, 11, 25), new DateOnly(2026, 12, 15));
        }

        this.AppConnection = this.As("mdms_app", pw.AppPassword!);
        this.HesConnection = this.As("mdms_hes", pw.HesPassword!);

        await using (var s = await Open(this.AppConnection))
        {
            await s.ExecuteAsync("INSERT INTO mdm.district (code, name, governorate, is_active) VALUES ('D01', 'Nasr City', 'Cairo', @t), ('D02', 'Heliopolis', 'Cairo', @t)", new { t = true });
            await s.ExecuteAsync("INSERT INTO mdm.tariff (code, name, service_type, is_active) VALUES ('E-RES', 'Electricity residential', 'E', @t), ('W-RES', 'Water residential', 'W', @t)", new { t = true });
            foreach (var (user, roles) in new[] { ("adm", "ADM"), ("ops1", "OPS"), ("ops2", "OPS"), ("dqa", "DQA"), ("bil", "BIL"), ("int", "INT"), ("aud", "AUD") })
            {
                var id = await s.InsertReturningIdAsync("INSERT INTO mdm.app_user (username, display_name, auth_source, password_hash, is_active) VALUES (@u, @u, 'LOCAL', @h, @t)", "id", new { u = user, h = PasswordHasher.Hash(Password), t = true });
                await s.ExecuteAsync("INSERT INTO mdm.user_role (user_id, role_id) SELECT @id, id FROM mdm.app_role WHERE code = @r", new { id, r = roles });
            }
        }

        this.Api = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Development");
            b.UseSetting("Mdms:Database:Provider", Provider);
            b.UseSetting("Mdms:Database:ConnectionString", this.AppConnection);
            b.UseSetting("Mdms:Auth:Mode", "Jwt");
            b.UseSetting("Mdms:Auth:SigningKey", Secret() + Secret() + Secret());
            b.UseSetting("ApiDocs:Enabled", "true");
            b.ConfigureTestServices(s => s.AddSingleton<ILoggerProvider>(this.Logs));
        });
    }

    public async ValueTask DisposeAsync()
    {
        await this.Api.DisposeAsync();
        await this.container.DisposeAsync();
    }

    public static IDbProviderModule Module() => IsSqlServer ? new SqlServerModule() : new PostgreSqlModule();

    public static Task<DbSession> Open(string cs) => new SqlDb(Module(), cs).OpenAsync();

    /// <summary>Signs in through the API and returns a client carrying the access token.</summary>
    public async Task<HttpClient> ClientAsync(string username)
    {
        var c = this.Api.CreateClient();
        var r = await c.PostAsJsonAsync("/api/v1/auth/login", new { username, password = Password });
        r.EnsureSuccessStatusCode();
        var t = await r.Content.ReadFromJsonAsync<TokenBody>();
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", t!.AccessToken);
        return c;
    }

    /// <summary>Runs every worker loop once (twice for ingestion so freed claims are picked up), like the worker process does.</summary>
    public async Task<int> RunWorkerAsync(int rounds = 2)
    {
        var db = new SqlDb(Module(), this.AppConnection);
        var opts = new WorkerOptions { WorkerId = "it-worker", BillingBaseUrl = "http://billing.invalid" };
        var settings = new DbSettings(db, TimeProvider.System);
        var parts = new PartitionMaintenance();
        var total = 0;
        for (var r = 0; r < rounds; r++)
        {
            total += await new IngestionLoop(db, opts, settings, parts, TimeProvider.System, NullLogger<IngestionLoop>.Instance, 1).DrainOnceAsync(CancellationToken.None);
            total += await new HesLoop(db, opts, TimeProvider.System, NullLogger<HesLoop>.Instance).DrainOnceAsync(CancellationToken.None);
            total += await new UsageLoop(db, opts, settings, TimeProvider.System, NullLogger<UsageLoop>.Instance).DrainOnceAsync(CancellationToken.None);
            total += await new BillingLoop(db, opts, settings, this.Billing, TimeProvider.System, NullLogger<BillingLoop>.Instance).DrainOnceAsync(CancellationToken.None);
        }

        return total;
    }

    /// <summary>Lands one message (meter, day, channels) through the HES login, as a head-end would.</summary>
    public async Task<(long Id, string BatchRef)> LandAsync(string meterNo, DateOnly day, IEnumerable<(string Channel, string Uom, int Minutes, decimal?[] Values)> intervals, IEnumerable<(string Channel, string Uom, decimal? Value)>? registers = null, string? batchRef = null, bool isResend = false)
    {
        await using var s = await Open(this.HesConnection);
        if (IsSqlServer)
        {
            await s.ExecuteAsync("EXEC mdm.usp_ensure_partitions @f, @t", new { f = day.AddDays(-1), t = day.AddDays(1) });
        }
        else
        {
            await s.ScalarAsync<int>("SELECT hes.ensure_partitions(@f, @t)", new { f = day.AddDays(-1), t = day.AddDays(1) });
        }
        var (start, _) = this.Calendar.DayBoundsUtc(day);
        var iv = intervals.ToList();
        var regs = (registers ?? []).ToList();
        var flat = iv.SelectMany(c => c.Values.Select((v, i) => new LandingInterval(c.Channel, c.Uom, (short)(i + 1), v))).ToList();
        var hash = LandingContract.PayloadHash(flat, regs.Select(r => new LandingRegister(r.Channel, r.Uom, r.Value)));
        batchRef ??= $"IT-{meterNo}-{day:yyyyMMdd}-{Guid.NewGuid():N}"[..48];
        await s.BeginAsync();
        var id = await s.InsertReturningIdAsync(
            "INSERT INTO hes.read_batch (batch_ref, source_system, meter_no, read_date, sent_at_utc, channel_count, payload_hash, is_resend, corr_id) VALUES (@r, 'HES_SIM', @m, @d, @now, @n, @h, @rs, @c)",
            "id", new { r = batchRef, m = meterNo, d = day, now = DateTime.UtcNow, n = (short)(iv.Count + regs.Count), h = hash, rs = isResend, c = Guid.NewGuid().ToString("N") });
        foreach (var c in iv)
        {
            for (var i = 0; i < c.Values.Length; i++)
            {
                await s.ExecuteAsync(
                    "INSERT INTO hes.interval_read (batch_id, read_date, channel_code, uom_code, seq_no, interval_start_utc, interval_minutes, value) VALUES (@b, @d, @ch, @u, @seq, @t, @min, @v)",
                    new { b = id, d = day, ch = c.Channel, u = c.Uom, seq = (short)(i + 1), t = start.AddMinutes(i * c.Minutes), min = (short)c.Minutes, v = c.Values[i] });
            }
        }

        foreach (var r in regs)
        {
            await s.ExecuteAsync("INSERT INTO hes.register_read (batch_id, read_date, channel_code, uom_code, read_at_utc, value) VALUES (@b, @d, @ch, @u, @t, @v)", new { b = id, d = day, ch = r.Channel, u = r.Uom, t = start.AddDays(1).AddMinutes(-1), v = r.Value });
        }

        await s.CommitAsync();
        return (id, batchRef);
    }

    /// <summary>A flat electricity day: every quarter-hour = 0.25 kWh (reactive 0.1), with the register advancing by the sum.</summary>
    public (List<(string, string, int, decimal?[])> Intervals, List<(string, string, decimal?)> Registers) ElecDay(DateOnly day, decimal registerStart, Func<int, decimal?>? value = null)
    {
        var n = this.Calendar.IntervalCount(day, 15);
        var ai = Enumerable.Range(0, n).Select(i => value is null ? 0.25m : value(i)).ToArray();
        var ri = Enumerable.Repeat<decimal?>(0.1m, n).ToArray();
        var sum = ai.Sum(v => v ?? 0);
        return ([("E_AI", "kWh", 15, ai), ("E_RI", "kvarh", 15, ri)], [("E_AI_REG", "kWh", registerStart + sum)]);
    }

    /// <summary>Creates account, service point, meter and installation through the API (as OPS).</summary>
    public async Task<string> ProvisionMeterAsync(HttpClient ops, string meterNo, string config = "ELEC-1P", string serviceType = "E", DateTime? from = null)
    {
        var spNo = "SP-" + meterNo;
        (await ops.PostAsJsonAsync("/api/v1/accounts", new { account = new { accountNo = "A-" + meterNo, customerName = "Customer " + meterNo, phone = "0100", email = (string?)null, customerClass = "R", status = "ACTIVE" } })).EnsureSuccessStatusCode();
        (await ops.PostAsJsonAsync("/api/v1/service-points", new { servicePoint = new { spNo, serviceType, districtCode = "D01", addressLine = "1 Street", tariffCode = serviceType == "E" ? "E-RES" : "W-RES", accountNo = "A-" + meterNo, premiseClass = "R", status = "PENDING_INSTALL" } })).EnsureSuccessStatusCode();
        (await ops.PostAsJsonAsync("/api/v1/devices", new { device = new { meterNo, serialNo = "SN-" + meterNo, configCode = config, manufacturer = "Acme", model = "M1", firmware = "1.0", status = "IN_STOCK" } })).EnsureSuccessStatusCode();
        (await ops.PostAsJsonAsync("/api/v1/installations", new { meterNo, spNo, effectiveFromUtc = from ?? new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc), startRead = 0 })).EnsureSuccessStatusCode();
        return spNo;
    }

    public static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Advansys.Mdms.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }

    private static string Secret() => "Aa1!" + Convert.ToBase64String(RandomNumberGenerator.GetBytes(18)).Replace('/', 'x').Replace('+', 'y');

    // Runtime logins use connection pooling, as the API and worker do in production. Without it every query opened a
    // new connection; where opening is slow (Docker Desktop port proxy) opens exceeded the 15 s connect timeout and the
    // API returned 500 (Linux reproduction of CI run 50783714010, Phase F 2026-12-21).
    private string As(string user, string password) => IsSqlServer
        ? new SqlConnectionStringBuilder(this.SetupConnection) { UserID = user, Password = password, Pooling = true }.ConnectionString
        : new NpgsqlConnectionStringBuilder(this.SetupConnection) { Username = user, Password = password, Pooling = true }.ConnectionString;

    public sealed record TokenBody(string AccessToken, string RefreshToken);
}

/// <summary>In-test billing receiver: idempotent by key, with a controllable outage.</summary>
public sealed class FakeBilling : IBillingClient
{
    private readonly Dictionary<string, string> receipts = new(StringComparer.Ordinal);

    public int FailNext { get; set; }

    public int Requests { get; private set; }

    public IReadOnlyDictionary<string, string> Receipts => this.receipts;

    public Task<DeliveryResult> DeliverAsync(string idempotencyKey, string payloadJson, string? correlationId, CancellationToken cancellationToken)
    {
        lock (this.receipts)
        {
            this.Requests++;
            if (this.FailNext > 0)
            {
                this.FailNext--;
                return Task.FromResult(new DeliveryResult(false, false, null, "HTTP 503 Service Unavailable"));
            }

            if (!this.receipts.TryGetValue(idempotencyKey, out var r))
            {
                r = "R-" + this.receipts.Count.ToString(CultureInfo.InvariantCulture);
                this.receipts[idempotencyKey] = r;
            }

            return Task.FromResult(new DeliveryResult(true, false, r, null));
        }
    }
}

[CollectionDefinition(Name)]
public sealed class MdmsGroup : ICollectionFixture<MdmsFixture>
{
    public const string Name = "mdms";
}

/// <summary>In-memory logger provider for assertions on what the API logs.</summary>
public sealed class CapturedLogs : ILoggerProvider
{
    private readonly System.Collections.Concurrent.ConcurrentQueue<(LogLevel Level, string Category, string Message, Exception? Exception)> entries = new();

    public IReadOnlyList<(LogLevel Level, string Category, string Message, Exception? Exception)> Entries => this.entries.ToArray();

    public ILogger CreateLogger(string categoryName) => new Sink(this, categoryName);

    public void Dispose()
    {
    }

    private sealed class Sink(CapturedLogs owner, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (this.IsEnabled(logLevel))
            {
                owner.entries.Enqueue((logLevel, category, formatter(state, exception), exception));
            }
        }
    }
}
