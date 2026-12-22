// Advansys MDMS load benchmark harness (MDMS-12).
//
// Measures, on a disposable PostgreSQL 16 container created for this run:
//   1. landing write throughput (bulk COPY into hes.read_batch, hes.interval_read, hes.register_read);
//   2. ingestion + VEE throughput of the real worker ingestion loop (Advansys.Mdms.Worker.IngestionLoop),
//      with a configurable number of parallel loops;
//   3. storage used by the high-volume tables, split into heap and indexes;
//   4. usage calculation time of the real worker usage loop for the run's days;
//   5. duration of the real dashboard query (GetDashboard through the mediator), cold and warm.
//
// Safety: the only accepted target is "disposable-testcontainers". The harness starts its own container,
// installs the generated schema into it and removes the container at the end. It never reads a connection
// string, so it cannot touch an existing local database or a production database.
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using Advansys.Data;
using Advansys.Data.PostgreSql;
using Advansys.Mdms.Application.Common;
using Advansys.Mdms.DbTool;
using Advansys.Mdms.Domain.Time;
using Advansys.Mdms.Infrastructure.Data;
using Advansys.Mdms.Landing;
using Advansys.Mdms.Worker;
using Advansys.Mdms.Application.Features.Reports;
using Advansys.Mdms.Application.Messaging;
using Advansys.Mdms.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Testcontainers.PostgreSql;

namespace Advansys.Mdms.Load;

internal static class Program
{
    private const string AllowedTarget = "disposable-testcontainers";
    private const int DefaultMeters = 100;
    private const int LargeRunThreshold = 50_000;
    private const string Image = "postgres:16-alpine";

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static async Task<int> Main(string[] args)
    {
        Options o;
        try
        {
            o = Options.Parse(args);
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine("ERROR: " + ex.Message);
            Console.Error.WriteLine(Options.Usage);
            return 2;
        }

        if (o.ShowHelp)
        {
            Console.WriteLine(Options.Usage);
            return 0;
        }

        if (!string.Equals(o.Target, AllowedTarget, StringComparison.Ordinal))
        {
            Console.Error.WriteLine($"REFUSED: --target must be '{AllowedTarget}'. The harness only runs against a throw-away container it creates itself.");
            return 3;
        }

        if (o.Meters > LargeRunThreshold && !o.AllowLarge)
        {
            Console.Error.WriteLine($"REFUSED: --meters {o.Meters} is above {LargeRunThreshold}. Add --allow-large to confirm a long run on the disposable container.");
            return 3;
        }

        var root = FindRepoRoot();
        var container = new PostgreSqlBuilder(Image).Build();
        Console.WriteLine($"Starting disposable container from {Image} ...");
        await container.StartAsync().ConfigureAwait(false);
        try
        {
            var result = await RunAsync(o, root, container.GetConnectionString()).ConfigureAwait(false);
            var json = JsonSerializer.Serialize(result, JsonOptions);
            Console.WriteLine(json);
            if (o.Output is not null)
            {
                var path = Path.GetFullPath(o.Output);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                await File.WriteAllTextAsync(path, json).ConfigureAwait(false);
                Console.WriteLine("Result written to " + path);
            }

            return 0;
        }
        finally
        {
            await container.DisposeAsync().ConfigureAwait(false);
            Console.WriteLine("Disposable container removed.");
        }
    }

    private static async Task<BenchmarkResult> RunAsync(Options o, string root, string connectionString)
    {
        var db = new SqlDb(new PostgreSqlModule(), connectionString, commandTimeoutSeconds: 600);
        var calendar = LocalCalendar.ForId(LocalCalendar.DefaultTimeZoneId);
        var setup = Stopwatch.StartNew();

        var scripts = ScriptSet.Load(Path.Combine(root, "database", "generated", "postgresql"));
        var first = o.EndDate.AddDays(-o.Days - 1);
        await new PostgreSqlInstaller(connectionString)
            .InstallAsync(scripts, new LoginPasswords(null, null, null), first, o.EndDate.AddDays(1))
            .ConfigureAwait(false);

        var electricity = (int)Math.Round(o.Meters * o.ElectricityShare, MidpointRounding.AwayFromZero);
        var water = o.Meters - electricity;
        await CreateMasterDataAsync(db, electricity, water, o.EndDate.AddDays(-o.Days - 30)).ConfigureAwait(false);
        setup.Stop();

        var days = Enumerable.Range(0, o.Days).Select(i => o.EndDate.AddDays(-(o.Days - 1 - i))).ToList();
        var landing = Stopwatch.StartNew();
        long intervalRows = 0, registerRows = 0, batches = 0;
        foreach (var day in days)
        {
            var (b, iv, rg) = await LandDayAsync(db, calendar, day, electricity, water).ConfigureAwait(false);
            batches += b;
            intervalRows += iv;
            registerRows += rg;
        }

        landing.Stop();

        var settings = new DbSettings(db, TimeProvider.System);
        var partitions = new PartitionMaintenance();
        var processing = Stopwatch.StartNew();
        var loops = Enumerable.Range(1, o.Loops)
            .Select(i => new IngestionLoop(db, new WorkerOptions { WorkerId = "load-benchmark" }, settings, partitions, TimeProvider.System, NullLogger<IngestionLoop>.Instance, i))
            .ToList();
        var processed = 0;
        while (true)
        {
            var counts = await Task.WhenAll(loops.Select(l => l.DrainOnceAsync(CancellationToken.None))).ConfigureAwait(false);
            var n = counts.Sum();
            processed += n;
            if (n == 0)
            {
                break;
            }
        }

        processing.Stop();

        // Usage calculation for the run's days: one request per service type, drained by the real worker loop.
        await using (var q = await db.OpenAsync().ConfigureAwait(false))
        {
            foreach (var st in new[] { "E", "W" })
            {
                await q.ExecuteAsync(
                    "INSERT INTO mdm.usage_request (request_no, service_point_id, service_type, period_start, period_end, auto_queue, status, requested_by, requested_at_utc) VALUES (@no, NULL, @st, @ps, @pe, @aq, 'NEW', 'load-benchmark', @now)",
                    new { no = "LOAD-" + st, st, ps = days[0], pe = days[^1], aq = false, now = DateTime.UtcNow }).ConfigureAwait(false);
            }
        }

        var usage = Stopwatch.StartNew();
        var usageLoop = new UsageLoop(db, new WorkerOptions { WorkerId = "load-benchmark" }, settings, TimeProvider.System, NullLogger<UsageLoop>.Instance);
        while (await usageLoop.DrainOnceAsync(CancellationToken.None).ConfigureAwait(false) > 0)
        {
        }

        usage.Stop();

        // Dashboard: the real GetDashboard handler through the mediator, timed cold and warm.
        var dashboardMs = new List<double>();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Mdms:Database:Provider"] = "PostgreSql", ["Mdms:Database:ConnectionString"] = connectionString }).Build();
        var services = new ServiceCollection().AddLogging().AddMdmsCore(config, "load-benchmark");
        services.AddScoped<ICurrentUser, BenchmarkUser>();
        await using (var sp = services.BuildServiceProvider())
        {
            for (var i = 0; i < 3; i++)
            {
                await using var scope = sp.CreateAsyncScope();
                var sw = Stopwatch.StartNew();
                _ = await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new GetDashboard(14), CancellationToken.None).ConfigureAwait(false);
                dashboardMs.Add(Math.Round(sw.Elapsed.TotalMilliseconds, 1));
            }
        }

        await using var s = await db.OpenAsync().ConfigureAwait(false);
        var statuses = await s.QueryAsync<StatusCount>("SELECT status, COUNT(*) AS count FROM hes.read_batch GROUP BY status ORDER BY status", null).ConfigureAwait(false);
        var dayStatuses = await s.QueryAsync<StatusCount>("SELECT status, COUNT(*) AS count FROM mdm.measurement_day GROUP BY status ORDER BY status", null).ConfigureAwait(false);
        var exceptions = await s.ScalarAsync<long>("SELECT COUNT(*) FROM mdm.vee_exception", null).ConfigureAwait(false);
        var usageTxns = await s.QueryAsync<StatusCount>("SELECT status, COUNT(*) AS count FROM mdm.usage_txn GROUP BY status ORDER BY status", null).ConfigureAwait(false);
        var usageRequests = await s.QueryAsync<StatusCount>("SELECT status, COUNT(*) AS count FROM mdm.usage_request GROUP BY status ORDER BY status", null).ConfigureAwait(false);
        var stored = new Dictionary<string, long>(StringComparer.Ordinal)
        {
            ["mdm.interval_value"] = await s.ScalarAsync<long>("SELECT COUNT(*) FROM mdm.interval_value", null).ConfigureAwait(false),
            ["mdm.measurement_day"] = await s.ScalarAsync<long>("SELECT COUNT(*) FROM mdm.measurement_day", null).ConfigureAwait(false),
            ["mdm.register_value"] = await s.ScalarAsync<long>("SELECT COUNT(*) FROM mdm.register_value", null).ConfigureAwait(false),
            ["mdm.imd"] = await s.ScalarAsync<long>("SELECT COUNT(*) FROM mdm.imd", null).ConfigureAwait(false),
            ["mdm.interval_change"] = await s.ScalarAsync<long>("SELECT COUNT(*) FROM mdm.interval_change", null).ConfigureAwait(false),
        };
        var sizes = await s.QueryAsync<TableSize>(
            """
            SELECT pn.nspname || '.' || p.relname AS table_name,
                   COALESCE(SUM(pg_relation_size(c.oid)), 0)::bigint AS heap_bytes,
                   COALESCE(SUM(pg_indexes_size(c.oid)), 0)::bigint AS index_bytes,
                   COALESCE(SUM(pg_total_relation_size(c.oid)), 0)::bigint AS total_bytes,
                   COUNT(c.oid)::int AS partitions
              FROM pg_class p
              JOIN pg_namespace pn ON pn.oid = p.relnamespace
              LEFT JOIN pg_inherits i ON i.inhparent = p.oid
              LEFT JOIN pg_class c ON c.oid = i.inhrelid AND c.relkind = 'r'
             WHERE p.relkind = 'p' AND pn.nspname IN ('hes', 'mdm')
             GROUP BY pn.nspname, p.relname
             ORDER BY 1
            """,
            null).ConfigureAwait(false);
        var dbBytes = await s.ScalarAsync<long>("SELECT pg_database_size(current_database())", null).ConfigureAwait(false);
        var pgVersion = await s.ScalarAsync<string>("SELECT version()", null).ConfigureAwait(false);
        var landingSeconds = landing.Elapsed.TotalSeconds;
        var processingSeconds = processing.Elapsed.TotalSeconds;
        return new BenchmarkResult(
            DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
            "disposable Testcontainers PostgreSQL (removed after the run)",
            pgVersion ?? string.Empty,
            RuntimeInformation.OSDescription,
            RuntimeInformation.FrameworkDescription,
            Environment.ProcessorCount,
            o.Meters,
            electricity,
            water,
            o.Days,
            days[0].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            days[^1].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            o.Loops,
            Math.Round(setup.Elapsed.TotalSeconds, 3),
            batches,
            intervalRows,
            registerRows,
            Math.Round(landingSeconds, 3),
            Rate(batches, landingSeconds),
            Rate(intervalRows + registerRows, landingSeconds),
            processed,
            Math.Round(processingSeconds, 3),
            Rate(processed, processingSeconds),
            Rate(intervalRows, processingSeconds),
            statuses.ToDictionary(x => x.Status, x => x.Count),
            dayStatuses.ToDictionary(x => x.Status, x => x.Count),
            exceptions,
            stored,
            sizes,
            dbBytes,
            Math.Round(usage.Elapsed.TotalSeconds, 3),
            usageRequests.ToDictionary(x => x.Status, x => x.Count),
            usageTxns.ToDictionary(x => x.Status, x => x.Count),
            dashboardMs);
    }

    /// <summary>Creates accounts, service points, devices, measuring components and installations with set-based inserts.</summary>
    private static async Task CreateMasterDataAsync(SqlDb db, int electricity, int water, DateOnly installedFrom)
    {
        await using var s = await db.OpenAsync().ConfigureAwait(false);
        await s.BeginAsync().ConfigureAwait(false);
        await s.ExecuteAsync("INSERT INTO mdm.district (code, name, governorate, is_active) VALUES ('LD1', 'Load district', 'Cairo', @t)", new { t = true }).ConfigureAwait(false);
        await s.ExecuteAsync("INSERT INTO mdm.tariff (code, name, service_type, is_active) VALUES ('LE', 'Load electricity', 'E', @t), ('LW', 'Load water', 'W', @t)", new { t = true }).ConfigureAwait(false);
        await s.ExecuteAsync(
            """
            CREATE TEMP TABLE load_meter (n int PRIMARY KEY, meter_no text, sp_no text, account_no text, service_type char(1), config_code text);
            INSERT INTO load_meter
            SELECT g, 'EM' || (700000 + g), 'SP-E-' || g, 'A-E-' || g, 'E', 'ELEC-1P' FROM generate_series(1, @e) g;
            INSERT INTO load_meter
            SELECT @e + g, 'WM' || (800000 + g), 'SP-W-' || g, 'A-W-' || g, 'W', 'WATER' FROM generate_series(1, @w) g;

            INSERT INTO mdm.account (account_no, customer_name, customer_class, status, source, created_at_utc, created_by)
            SELECT account_no, 'Load customer ' || n, 'R', 'ACTIVE', 'IMPORT', now(), 'load-benchmark' FROM load_meter;

            INSERT INTO mdm.service_point (sp_no, service_type, premise_class, district_id, address_line, tariff_code, account_id, status, source, created_at_utc, created_by)
            SELECT m.sp_no, m.service_type, 'R', (SELECT id FROM mdm.district WHERE code = 'LD1'), 'Load street ' || m.n,
                   CASE WHEN m.service_type = 'E' THEN 'LE' ELSE 'LW' END, a.id, 'ACTIVE', 'IMPORT', now(), 'load-benchmark'
              FROM load_meter m JOIN mdm.account a ON a.account_no = m.account_no;

            INSERT INTO mdm.device (meter_no, service_type, device_config_id, manufacturer, model, serial_no, status, source, created_at_utc, created_by)
            SELECT m.meter_no, m.service_type, c.id, 'LoadCo', 'L1', 'SN-' || m.meter_no, 'INSTALLED', 'IMPORT', now(), 'load-benchmark'
              FROM load_meter m JOIN mdm.device_config c ON c.code = m.config_code;

            INSERT INTO mdm.measuring_component (device_id, config_channel_id, mc_code, channel_code, uom_code, channel_kind, interval_minutes, dial_max, is_active)
            SELECT d.id, cc.id, d.meter_no || '.' || cc.channel_code, cc.channel_code, cc.uom_code, cc.channel_kind, cc.interval_minutes, cc.dial_max, @t
              FROM load_meter m
              JOIN mdm.device d ON d.meter_no = m.meter_no
              JOIN mdm.config_channel cc ON cc.device_config_id = d.device_config_id;

            INSERT INTO mdm.install_event (device_id, service_point_id, event_type, effective_from_utc, start_read, created_at_utc, created_by)
            SELECT d.id, sp.id, 'INSTALL', @from, 0, now(), 'load-benchmark'
              FROM load_meter m
              JOIN mdm.device d ON d.meter_no = m.meter_no
              JOIN mdm.service_point sp ON sp.sp_no = m.sp_no;
            """,
            new { e = electricity, w = water, t = true, from = installedFrom.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc) }).ConfigureAwait(false);
        await s.CommitAsync().ConfigureAwait(false);
    }

    /// <summary>Lands one message per meter for one local day with bulk COPY, the same way the HES simulator writes.</summary>
    private static async Task<(long Batches, long Intervals, long Registers)> LandDayAsync(SqlDb db, LocalCalendar calendar, DateOnly day, int electricity, int water)
    {
        var (start, end) = calendar.DayBoundsUtc(day);
        var elecCount = calendar.IntervalCount(day, 15);
        var waterCount = calendar.IntervalCount(day, 60);
        var now = DateTime.UtcNow;

        var batches = new List<object?[]>(electricity + water);
        var intervalsByRef = new Dictionary<string, List<LandingInterval>>(StringComparer.Ordinal);
        var registersByRef = new Dictionary<string, List<LandingRegister>>(StringComparer.Ordinal);
        var dayIndex = day.DayNumber;

        for (var i = 1; i <= electricity + water; i++)
        {
            var isElec = i <= electricity;
            var meter = isElec ? "EM" + (700000 + i) : "WM" + (800000 + (i - electricity));
            var batchRef = $"LB-{meter}-{day:yyyyMMdd}";
            var intervals = new List<LandingInterval>();
            decimal sum = 0;
            if (isElec)
            {
                for (var k = 1; k <= elecCount; k++)
                {
                    var v = 0.20m + ((i + k) % 17) * 0.01m;
                    sum += v;
                    intervals.Add(new LandingInterval(LandingContract.ElecActive, "kWh", (short)k, v));
                    intervals.Add(new LandingInterval(LandingContract.ElecReactive, "kvarh", (short)k, 0.05m));
                }
            }
            else
            {
                for (var k = 1; k <= waterCount; k++)
                {
                    var v = 0.010m + ((i + k) % 7) * 0.002m;
                    sum += v;
                    intervals.Add(new LandingInterval(LandingContract.WaterVolume, "m3", (short)k, v));
                }
            }

            var register = new LandingRegister(isElec ? LandingContract.ElecRegister : LandingContract.WaterRegister, isElec ? "kWh" : "m3", 1000m + (dayIndex % 300) * sum);
            intervalsByRef[batchRef] = intervals;
            registersByRef[batchRef] = [register];
            var hash = LandingContract.PayloadHash(intervals, [register]);
            batches.Add([batchRef, "HES_SIM", meter, day, now, (short)(isElec ? 3 : 2), hash, false, false, Guid.NewGuid().ToString("N")]);
        }

        await using var s = await db.OpenAsync().ConfigureAwait(false);
        await s.BeginAsync().ConfigureAwait(false);
        await s.BulkLoadAsync(
            new BulkTable("hes.read_batch",
            [
                new("batch_ref", BulkColumnType.Text), new("source_system", BulkColumnType.Text), new("meter_no", BulkColumnType.Text),
                new("read_date", BulkColumnType.Date), new("received_at_utc", BulkColumnType.TimestampUtc), new("channel_count", BulkColumnType.Int16),
                new("payload_hash", BulkColumnType.Text), new("is_late", BulkColumnType.Boolean), new("is_resend", BulkColumnType.Boolean), new("corr_id", BulkColumnType.Text),
            ]),
            batches).ConfigureAwait(false);

        var ids = (await s.QueryAsync<BatchId>("SELECT id, batch_ref FROM hes.read_batch WHERE read_date = @d AND batch_ref LIKE 'LB-%'", new { d = day }).ConfigureAwait(false))
            .ToDictionary(b => b.BatchRef, b => b.Id, StringComparer.Ordinal);

        var intervalRows = new List<object?[]>();
        var registerRows = new List<object?[]>();
        foreach (var (batchRef, intervals) in intervalsByRef)
        {
            var id = ids[batchRef];
            foreach (var iv in intervals)
            {
                var minutes = iv.ChannelCode == LandingContract.WaterVolume ? 60 : 15;
                intervalRows.Add([id, day, iv.ChannelCode, iv.UomCode, iv.SeqNo, start.AddMinutes((iv.SeqNo - 1) * minutes), (short)minutes, iv.Value, 0]);
            }

            foreach (var r in registersByRef[batchRef])
            {
                registerRows.Add([id, day, r.ChannelCode, r.UomCode, end.AddMinutes(-1), r.Value, 0]);
            }
        }

        await s.BulkLoadAsync(
            new BulkTable("hes.interval_read",
            [
                new("batch_id", BulkColumnType.Int64), new("read_date", BulkColumnType.Date), new("channel_code", BulkColumnType.Text), new("uom_code", BulkColumnType.Text),
                new("seq_no", BulkColumnType.Int16), new("interval_start_utc", BulkColumnType.TimestampUtc), new("interval_minutes", BulkColumnType.Int16),
                new("value", BulkColumnType.Decimal), new("status_flags", BulkColumnType.Int32),
            ]),
            intervalRows).ConfigureAwait(false);
        await s.BulkLoadAsync(
            new BulkTable("hes.register_read",
            [
                new("batch_id", BulkColumnType.Int64), new("read_date", BulkColumnType.Date), new("channel_code", BulkColumnType.Text), new("uom_code", BulkColumnType.Text),
                new("read_at_utc", BulkColumnType.TimestampUtc), new("value", BulkColumnType.Decimal), new("status_flags", BulkColumnType.Int32),
            ]),
            registerRows).ConfigureAwait(false);
        await s.CommitAsync().ConfigureAwait(false);
        return (batches.Count, intervalRows.Count, registerRows.Count);
    }

    private static double Rate(long count, double seconds) => seconds > 0 ? Math.Round(count / seconds, 1) : 0;

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Advansys.Mdms.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root (Advansys.Mdms.slnx) not found. Run from inside the repository.");
    }

    private sealed record StatusCount(string Status, long Count);

    private sealed record BatchId(long Id, string BatchRef);
}

internal sealed record TableSize(string TableName, long HeapBytes, long IndexBytes, long TotalBytes, int Partitions);

internal sealed record BenchmarkResult(
    string RunAtUtc,
    string Target,
    string DatabaseVersion,
    string OperatingSystem,
    string Runtime,
    int LogicalProcessors,
    int Meters,
    int ElectricityMeters,
    int WaterMeters,
    int Days,
    string FirstDay,
    string LastDay,
    int IngestionLoops,
    double SetupSeconds,
    long LandingMessages,
    long LandingIntervalRows,
    long LandingRegisterRows,
    double LandingSeconds,
    double LandingMessagesPerSecond,
    double LandingRowsPerSecond,
    long ProcessedMessages,
    double ProcessingSeconds,
    double ProcessedMessagesPerSecond,
    double ProcessedIntervalRowsPerSecond,
    Dictionary<string, long> LandingStatuses,
    Dictionary<string, long> MeasurementDayStatuses,
    long Exceptions,
    Dictionary<string, long> StoredRows,
    IReadOnlyList<TableSize> PartitionedTableSizes,
    long DatabaseBytes,
    double UsageSeconds,
    Dictionary<string, long> UsageRequestStatuses,
    Dictionary<string, long> UsageTransactionStatuses,
    IReadOnlyList<double> DashboardMilliseconds);

/// <summary>Read-only benchmark identity for the dashboard query (report.view only).</summary>
internal sealed class BenchmarkUser : ICurrentUser
{
    public bool IsAuthenticated => true;

    public long? UserId => null;

    public string Username => "load-benchmark";

    public IReadOnlyList<string> Roles { get; } = ["AUD"];

    public IReadOnlySet<string> Permissions { get; } = new HashSet<string>([Perm.ReportView], StringComparer.Ordinal);

    public string CorrelationId => "load-benchmark";

    public string? ClientIp => null;
}

internal sealed class Options
{
    public const string Usage = """
        Usage: dotnet run --project tools/load/Advansys.Mdms.Load -- --target disposable-testcontainers [options]

          --target disposable-testcontainers   Required. The only accepted target.
          --meters <n>                         Meters to load (default 100).
          --days <n>                           Consecutive local days per meter (default 1, max 31).
          --electricity-share <0..1>           Share of electricity meters (default 0.70).
          --loops <n>                          Parallel ingestion loops (default 2, the worker default).
          --end-date <yyyy-MM-dd>              Last local day (default: yesterday, UTC).
          --allow-large                        Required when --meters is above 50000.
          --output <file>                      Write the JSON result to this file.
        """;

    public string? Target { get; private set; }

    public int Meters { get; private set; } = 100;

    public int Days { get; private set; } = 1;

    public double ElectricityShare { get; private set; } = 0.70;

    public int Loops { get; private set; } = 2;

    public DateOnly EndDate { get; private set; } = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);

    public bool AllowLarge { get; private set; }

    public string? Output { get; private set; }

    public bool ShowHelp { get; private set; }

    public static Options Parse(string[] args)
    {
        var o = new Options();
        for (var i = 0; i < args.Length; i++)
        {
            string Next() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"Missing value for {args[i]}.");
            switch (args[i])
            {
                case "--help" or "-h":
                    o.ShowHelp = true;
                    break;
                case "--target":
                    o.Target = Next();
                    break;
                case "--meters":
                    o.Meters = Int(Next(), "--meters", 1, 2_000_000);
                    break;
                case "--days":
                    o.Days = Int(Next(), "--days", 1, 31);
                    break;
                case "--electricity-share":
                    if (!double.TryParse(Next(), NumberStyles.Float, CultureInfo.InvariantCulture, out var share) || share is < 0 or > 1)
                    {
                        throw new ArgumentException("--electricity-share must be between 0 and 1.");
                    }

                    o.ElectricityShare = share;
                    break;
                case "--loops":
                    o.Loops = Int(Next(), "--loops", 1, 64);
                    break;
                case "--end-date":
                    o.EndDate = DateOnly.ParseExact(Next(), "yyyy-MM-dd", CultureInfo.InvariantCulture);
                    break;
                case "--allow-large":
                    o.AllowLarge = true;
                    break;
                case "--output":
                    o.Output = Next();
                    break;
                case "--connection" or "--connection-string":
                    throw new ArgumentException("Connection strings are not accepted. The harness only uses its own disposable container.");
                default:
                    throw new ArgumentException($"Unknown option '{args[i]}'.");
            }
        }

        return o;
    }

    private static int Int(string text, string name, int min, int max)
        => int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) && v >= min && v <= max
            ? v
            : throw new ArgumentException($"{name} must be an integer between {min} and {max}.");
}
