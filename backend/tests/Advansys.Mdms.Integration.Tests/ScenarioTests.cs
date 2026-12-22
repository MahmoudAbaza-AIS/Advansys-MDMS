using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Advansys.Mdms.Application.Features.Reports;

namespace Advansys.Mdms.Integration.Tests;

/// <summary>Checklist scenarios (U-01..U-13, F-16..F-19) against the in-process API and the real worker loops on PostgreSQL 16.</summary>
[Collection(MdmsGroup.Name)]
public sealed class ScenarioTests(MdmsFixture f)
{
    private static async Task<JsonElement> Json(HttpResponseMessage r)
    {
        var text = await r.Content.ReadAsStringAsync();
        Assert.True(r.IsSuccessStatusCode, $"{(int)r.StatusCode} {r.RequestMessage?.RequestUri}: {text}");
        return JsonDocument.Parse(text).RootElement;
    }

    private static async Task<string> Code(HttpResponseMessage r) => JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement.GetProperty("code").GetString()!;

    [Fact]
    public async Task Auth_login_refresh_rotation_reuse_and_lockout()
    {
        var c = f.Api.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/v1/auth/me")).StatusCode);
        var cfg = await Json(await c.GetAsync("/api/v1/auth/config"));
        Assert.Equal("Jwt", cfg.GetProperty("mode").GetString());

        var login = await Json(await c.PostAsJsonAsync("/api/v1/auth/login", new { username = "aud", password = MdmsFixture.Password }));
        var refresh1 = login.GetProperty("refreshToken").GetString();
        Assert.Contains("audit.view", login.GetProperty("user").GetProperty("permissions").EnumerateArray().Select(p => p.GetString()));
        var r2 = await Json(await c.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = refresh1 }));
        Assert.NotEqual(refresh1, r2.GetProperty("refreshToken").GetString());
        var reuse = await c.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = refresh1 });
        Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode);
        var afterReuse = await c.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = r2.GetProperty("refreshToken").GetString() });
        Assert.Equal(HttpStatusCode.Unauthorized, afterReuse.StatusCode); // whole family revoked

        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await c.PostAsJsonAsync("/api/v1/auth/login", new { username = "bil", password = "wrong-password" })).StatusCode);
        }

        var locked = await c.PostAsJsonAsync("/api/v1/auth/login", new { username = "bil", password = MdmsFixture.Password });
        Assert.Equal((HttpStatusCode)423, locked.StatusCode);
        var adm = await f.ClientAsync("adm");
        var users = await Json(await adm.GetAsync("/api/v1/admin/users?q=bil"));
        var bilId = users.GetProperty("items")[0].GetProperty("id").GetInt64();
        (await adm.PostAsync($"/api/v1/admin/users/{bilId}/unlock", null)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK, (await c.PostAsJsonAsync("/api/v1/auth/login", new { username = "bil", password = MdmsFixture.Password })).StatusCode);
    }

    /// <summary>
    /// Decision 23 drift guard (Phase F, Q-04): the permissions the API serves from the database, the permission
    /// constants the handlers check and the model catalogue are the same 28 codes, and every seeded role holds exactly
    /// the PROPOSED grants of the model. Fails if any of the three is changed without the others.
    /// </summary>
    [Fact]
    public async Task Permission_catalogue_and_proposed_matrix_match_model_code_and_database()
    {
        var model = Advansys.Mdms.DbModel.MdmsModel.Permissions.Select(p => p.Code).ToHashSet(StringComparer.Ordinal);
        var constants = typeof(Advansys.Mdms.Application.Common.Perm)
            .GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Where(x => x.IsLiteral).Select(x => (string)x.GetRawConstantValue()!).ToHashSet(StringComparer.Ordinal);
        var adm = await f.ClientAsync("adm");
        var served = (await Json(await adm.GetAsync("/api/v1/admin/permissions"))).EnumerateArray()
            .Select(p => p.GetProperty("code").GetString()!).ToHashSet(StringComparer.Ordinal);

        Assert.Equal(28, model.Count);
        Assert.True(constants.SetEquals(model), "Perm constants differ from the model: " + string.Join(", ", constants.Except(model).Concat(model.Except(constants))));
        Assert.True(served.SetEquals(model), "Database permissions differ from the model: " + string.Join(", ", served.Except(model).Concat(model.Except(served))));

        var roles = (await Json(await adm.GetAsync("/api/v1/admin/roles"))).EnumerateArray().ToList();
        Assert.Equal(6, Advansys.Mdms.DbModel.MdmsModel.ProposedMatrix.Count);
        foreach (var (role, codes) in Advansys.Mdms.DbModel.MdmsModel.ProposedMatrix)
        {
            var r = roles.Single(x => x.GetProperty("code").GetString() == role);
            var grants = r.GetProperty("permissions").EnumerateArray().ToList();
            Assert.True(grants.Select(g => g.GetProperty("code").GetString()!).ToHashSet(StringComparer.Ordinal).SetEquals(codes), $"{role} grants differ from the PROPOSED matrix");
            Assert.All(grants, g => Assert.Equal("PROPOSED", g.GetProperty("origin").GetString()));
            Assert.True(r.GetProperty("isSystem").GetBoolean(), $"{role} should be a system role");
        }
    }

    /// <summary>
    /// Decision 29 logging (Phase F): an expected refusal is logged once at Information with status and code, not as an
    /// "unhandled exception" at Error with a stack trace; the problem response still carries the correlation id.
    /// </summary>
    [Fact]
    public async Task Expected_refusals_are_logged_as_information_not_as_errors()
    {
        var ops = await f.ClientAsync("ops1");
        var corr = "it-refusal-" + Guid.NewGuid().ToString("N")[..8];
        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/v1/admin/audit");
        req.Headers.Add("X-Correlation-ID", corr);
        var denied = await ops.SendAsync(req);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal(corr, JsonDocument.Parse(await denied.Content.ReadAsStringAsync()).RootElement.GetProperty("correlationId").GetString());
        var missing = await ops.GetAsync("/api/v1/devices/987654321");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        var entries = f.Logs.Entries;
        Assert.Contains(entries, e => e.Level == Microsoft.Extensions.Logging.LogLevel.Information && e.Message.Contains("refused with 403 forbidden: GET /api/v1/admin/audit", StringComparison.Ordinal));
        Assert.Contains(entries, e => e.Level == Microsoft.Extensions.Logging.LogLevel.Information && e.Message.Contains("refused with 404", StringComparison.Ordinal) && e.Message.Contains("/api/v1/devices/987654321", StringComparison.Ordinal));
        Assert.DoesNotContain(entries, e => e.Level >= Microsoft.Extensions.Logging.LogLevel.Error && e.Exception is Advansys.Mdms.Application.Common.AppException { Status: < 500 });
        Assert.DoesNotContain(entries, e => e.Category == "Microsoft.AspNetCore.Diagnostics.ExceptionHandlerMiddleware");
    }

    /// <summary>
    /// Regression (Phase F): with pooling off every query opened a new connection, and on a slow Docker network the
    /// 15 s connect timeout surfaced as HTTP 500 in U03, U03b and U08. Runtime logins must pool, as in production.
    /// </summary>
    [Fact]
    public async Task Runtime_logins_pool_connections_like_production()
    {
        var pooled = MdmsFixture.IsSqlServer
            ? new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(f.AppConnection).Pooling && new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(f.HesConnection).Pooling
            : new Npgsql.NpgsqlConnectionStringBuilder(f.AppConnection).Pooling && new Npgsql.NpgsqlConnectionStringBuilder(f.HesConnection).Pooling;
        Assert.True(pooled, "App and HES test logins must use connection pooling.");

        // 50 sequential sessions open and close through the pool.
        for (var i = 0; i < 50; i++)
        {
            await using var s = await MdmsFixture.Open(f.AppConnection);
            Assert.Equal(1, await s.ScalarAsync<int>("SELECT 1"));
        }
    }

    [Fact]
    public async Task U02_master_data_configuration_determines_channels_and_pii_is_masked()
    {
        var ops = await f.ClientAsync("ops1");
        await f.ProvisionMeterAsync(ops, "EM700001", "ELEC-3P");
        var devices = await Json(await ops.GetAsync("/api/v1/devices?q=em700001"));
        Assert.Equal(1, devices.GetProperty("total").GetInt64());
        var id = devices.GetProperty("items")[0].GetProperty("id").GetInt64();
        var detail = await Json(await ops.GetAsync($"/api/v1/devices/{id}"));
        Assert.Equal(["E_AI", "E_AI_REG", "E_RI"], detail.GetProperty("channels").EnumerateArray().Select(x => x.GetProperty("channelCode").GetString()!).Order(StringComparer.Ordinal).ToArray());
        Assert.Equal("SP-EM700001", detail.GetProperty("device").GetProperty("spNo").GetString());

        var acc = await Json(await ops.GetAsync("/api/v1/accounts?q=a-em700001"));
        Assert.True(acc.GetProperty("items")[0].GetProperty("masked").GetBoolean());
        Assert.Equal(JsonValueKind.Null, acc.GetProperty("items")[0].GetProperty("customerName").ValueKind);
        var adm = await f.ClientAsync("adm");
        var accAdm = await Json(await adm.GetAsync("/api/v1/accounts?q=a-em700001"));
        Assert.Equal("Customer EM700001", accAdm.GetProperty("items")[0].GetProperty("customerName").GetString());

        var aud = await f.ClientAsync("aud");
        var denied = await aud.PostAsJsonAsync("/api/v1/accounts", new { account = new { accountNo = "X1", customerName = "X", customerClass = "R", status = "ACTIVE" } });
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal("forbidden", await Code(denied));
    }

    [Fact]
    public async Task U03_install_overlap_rejected_and_exchange_keeps_history()
    {
        var ops = await f.ClientAsync("ops1");
        await f.ProvisionMeterAsync(ops, "EM700101");
        (await ops.PostAsJsonAsync("/api/v1/devices", new { device = new { meterNo = "EM700102", serialNo = "SN-EM700102", configCode = "ELEC-1P", manufacturer = "Acme", model = "M1", status = "IN_STOCK" } })).EnsureSuccessStatusCode();
        var overlap = await ops.PostAsJsonAsync("/api/v1/installations", new { meterNo = "EM700102", spNo = "SP-EM700101", effectiveFromUtc = new DateTime(2026, 11, 15, 0, 0, 0, DateTimeKind.Utc) });
        Assert.Equal(HttpStatusCode.Conflict, overlap.StatusCode);
        Assert.Equal("install_overlap", await Code(overlap));

        await Json(await ops.PostAsJsonAsync("/api/v1/installations/exchange", new { oldMeterNo = "EM700101", newMeterNo = "EM700102", effectiveAtUtc = new DateTime(2026, 11, 20, 8, 0, 0, DateTimeKind.Utc), oldEndRead = 1234.5m, newStartRead = 0.5m, reason = "Faulty display" }));
        var hist = await Json(await ops.GetAsync("/api/v1/installations?spNo=SP-EM700101"));
        Assert.Equal(2, hist.GetArrayLength());
        var exchange = hist[0];
        Assert.Equal("EXCHANGE", exchange.GetProperty("eventType").GetString());
        Assert.Equal("EM700101", exchange.GetProperty("replacedMeterNo").GetString());
        Assert.Equal(0.5m, exchange.GetProperty("startRead").GetDecimal());
        Assert.Equal(1234.5m, hist[1].GetProperty("endRead").GetDecimal());
        var old = await Json(await ops.GetAsync("/api/v1/devices?q=em700101"));
        Assert.Equal("REMOVED", old.GetProperty("items")[0].GetProperty("status").GetString());
        var neu = await Json(await ops.GetAsync("/api/v1/devices?q=em700102"));
        Assert.Equal("INSTALLED", neu.GetProperty("items")[0].GetProperty("status").GetString());
    }

    [Fact]
    public async Task U03b_prototype_master_data_rules_and_reprocess_after_install()
    {
        var ops = await f.ClientAsync("ops1");
        // A new meter cannot start as INSTALLED (status follows installations).
        var bad = await ops.PostAsJsonAsync("/api/v1/devices", new { device = new { meterNo = "EM700151", serialNo = "SN-EM700151", configCode = "ELEC-1P", manufacturer = "Acme", model = "M1", status = "INSTALLED" } });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        (await ops.PostAsJsonAsync("/api/v1/devices", new { device = new { meterNo = "EM700151", serialNo = "SN-EM700151", configCode = "ELEC-1P", manufacturer = "Acme", model = "M1" } })).EnsureSuccessStatusCode();
        (await ops.PostAsJsonAsync("/api/v1/service-points", new { servicePoint = new { spNo = "SP-EM700151", serviceType = "E", districtCode = "D01", addressLine = "151 Street", tariffCode = "E-RES", accountNo = (string?)null, premiseClass = "R" } })).EnsureSuccessStatusCode();

        // Readings arrive before the installation exists: DEV ok (meter known) but INST fails.
        var day = new DateOnly(2026, 12, 5);
        var (iv, reg) = f.ElecDay(day, 10);
        await f.LandAsync("EM700151", day, iv, reg);
        await f.RunWorkerAsync();

        // Installation date in the future is refused.
        var future = await ops.PostAsJsonAsync("/api/v1/installations", new { meterNo = "EM700151", spNo = "SP-EM700151", effectiveFromUtc = DateTime.UtcNow.AddDays(2) });
        Assert.Equal(HttpStatusCode.BadRequest, future.StatusCode);
        (await ops.PostAsJsonAsync("/api/v1/installations", new { meterNo = "EM700151", spNo = "SP-EM700151", effectiveFromUtc = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc), startRead = 0 })).EnsureSuccessStatusCode();

        // The UI offers the meter's messages in error for reprocessing (INT: ing.view + ing.reprocess).
        var intc = await f.ClientAsync("int");
        var keys = await Json(await intc.GetAsync("/api/v1/ingestion/imd-in-error?meterNo=EM700151"));
        Assert.True(keys.GetArrayLength() >= 1);
        var n = await Json(await intc.PostAsJsonAsync("/api/v1/ingestion/reprocess", new { messages = keys, reason = "meter installed" }));
        Assert.True(n.GetInt32() >= 1);
        await f.RunWorkerAsync();
        Assert.Equal(0, (await Json(await intc.GetAsync("/api/v1/ingestion/imd-in-error?meterNo=EM700151"))).GetArrayLength());

        // An installed service point must stay ACTIVE.
        var sp = (await Json(await ops.GetAsync("/api/v1/service-points?q=sp-em700151"))).GetProperty("items")[0];
        var deactivate = await ops.PutAsJsonAsync($"/api/v1/service-points/{sp.GetProperty("id").GetInt64()}", new { servicePoint = new { spNo = "SP-EM700151", serviceType = "E", districtCode = "D01", addressLine = "151 Street", tariffCode = "E-RES", accountNo = (string?)null, premiseClass = "R", status = "INACTIVE" }, rowVersion = sp.GetProperty("rowVersion").GetInt32() });
        Assert.Equal(HttpStatusCode.BadRequest, deactivate.StatusCode);

        // Lists: SP found by its meter and filtered by status; installation search by state; removal in the future refused.
        var byMeter = await Json(await ops.GetAsync("/api/v1/service-points?q=em700151&status=ACTIVE"));
        Assert.Equal("SP-EM700151", byMeter.GetProperty("items")[0].GetProperty("spNo").GetString());
        var current = await Json(await ops.GetAsync("/api/v1/installations/search?state=current&q=em700151"));
        Assert.Equal(1, current.GetProperty("total").GetInt64());
        var instId = current.GetProperty("items")[0].GetProperty("id").GetInt64();
        var removeFuture = await ops.PostAsJsonAsync($"/api/v1/installations/{instId}/remove", new { effectiveToUtc = DateTime.UtcNow.AddDays(3), reason = "x" });
        Assert.Equal(HttpStatusCode.BadRequest, removeFuture.StatusCode);
        Assert.Equal(0, (await Json(await ops.GetAsync("/api/v1/installations/search?state=ended&q=em700151"))).GetProperty("total").GetInt64());

        // Daily values carry edited / rejected counts for the quality-coloured chart.
        var dev = (await Json(await ops.GetAsync("/api/v1/devices?q=em700151"))).GetProperty("items")[0];
        var detail = await Json(await ops.GetAsync($"/api/v1/devices/{dev.GetProperty("id").GetInt64()}"));
        var mcId = detail.GetProperty("channels").EnumerateArray().Single(c => c.GetProperty("channelCode").GetString() == "E_AI").GetProperty("id").GetInt64();
        var dqa = await f.ClientAsync("dqa");
        var daily = await Json(await dqa.GetAsync($"/api/v1/measurements/{mcId}/daily?from=2026-12-01&to=2026-12-06"));
        Assert.True(daily[0].TryGetProperty("editedCount", out _));
        Assert.Equal("FINAL", daily[0].GetProperty("status").GetString());
    }

    [Fact]
    public async Task U04_unknown_meter_and_duplicate_have_distinct_outcomes_then_reprocess_succeeds()
    {
        var day = new DateOnly(2026, 12, 2);
        var (iv, reg) = f.ElecDay(day, 100);
        var (unknownId, _) = await f.LandAsync("EM799999", day, iv, reg);
        await f.RunWorkerAsync();
        var adm = await f.ClientAsync("adm");
        var imd = await Json(await adm.GetAsync("/api/v1/ingestion/imd?meterNo=EM799999"));
        Assert.All(imd.GetProperty("items").EnumerateArray(), x => Assert.Equal("FAILED", x.GetProperty("status").GetString()));
        var exc = await Json(await adm.GetAsync("/api/v1/exceptions?meterNo=EM799999"));
        Assert.Equal("DEV", exc.GetProperty("items")[0].GetProperty("ruleCode").GetString());

        // Duplicate: same message ID and content again
        var ops = await f.ClientAsync("ops1");
        await f.ProvisionMeterAsync(ops, "EM700201");
        var (_, batchRef) = await f.LandAsync("EM700201", day, iv, reg);
        await f.LandAsync("EM700201", day, iv, reg, batchRef);
        await f.RunWorkerAsync();
        var landing = await Json(await adm.GetAsync("/api/v1/ingestion/landing?meterNo=EM700201"));
        Assert.Equal(["DUPLICATE", "PROCESSED"], landing.GetProperty("items").EnumerateArray().Select(x => x.GetProperty("status").GetString()!).Order(StringComparer.Ordinal).ToArray());

        // Create and install the missing meter, then reprocess the original message
        await f.ProvisionMeterAsync(ops, "EM799999");
        var intc = await f.ClientAsync("int");
        var n = await Json(await intc.PostAsJsonAsync("/api/v1/ingestion/reprocess", new { messages = new[] { new { id = unknownId, readDate = day } }, reason = "meter created" }));
        Assert.Equal(1, n.GetInt32());
        await f.RunWorkerAsync();
        var md = await Json(await adm.GetAsync("/api/v1/measurements?meterNo=EM799999"));
        Assert.Equal(3, md.GetProperty("total").GetInt64());
        Assert.All(md.GetProperty("items").EnumerateArray(), x => Assert.Equal("FINAL", x.GetProperty("status").GetString()));
        var excAfter = await Json(await adm.GetAsync("/api/v1/exceptions?meterNo=EM799999&ruleCode=DEV"));
        Assert.Equal("RESOLVED", excAfter.GetProperty("items")[0].GetProperty("status").GetString());
    }

    [Fact]
    public async Task U04b_same_content_under_a_new_message_id_is_duplicate_content_and_changed_content_supersedes()
    {
        var ops = await f.ClientAsync("ops1");
        await f.ProvisionMeterAsync(ops, "EM700251");
        var adm = await f.ClientAsync("adm");
        var day = new DateOnly(2026, 12, 2);

        // Held day: 10 missing intervals > maxEst 8
        var (held, heldReg) = f.ElecDay(day, 100, i => i is >= 20 and < 30 ? null : 0.25m);
        await f.LandAsync("EM700251", day, held, heldReg);
        await f.RunWorkerAsync();
        var miss = await Json(await adm.GetAsync("/api/v1/exceptions?meterNo=EM700251&ruleCode=MISS"));
        Assert.Equal("OPEN", miss.GetProperty("items")[0].GetProperty("status").GetString());

        // Same content, new message ID: duplicate content, no new version
        await f.LandAsync("EM700251", day, held, heldReg);
        await f.RunWorkerAsync();
        var md = await Json(await adm.GetAsync("/api/v1/measurements?meterNo=EM700251&size=100"));
        Assert.All(md.GetProperty("items").EnumerateArray(), x => Assert.Equal(1, x.GetProperty("versionNo").GetInt32()));
        var imd = await Json(await adm.GetAsync("/api/v1/ingestion/imd?meterNo=EM700251&size=100"));
        Assert.Equal(3, imd.GetProperty("items").EnumerateArray().Count(x => x.GetProperty("status").GetString() == "DUPLICATE"));

        // Changed content, new message ID: new version, day final, the superseded MISS exception closes
        var (full, fullReg) = f.ElecDay(day, 100);
        await f.LandAsync("EM700251", day, full, fullReg);
        await f.RunWorkerAsync();
        md = await Json(await adm.GetAsync("/api/v1/measurements?meterNo=EM700251&size=100"));
        var ai = md.GetProperty("items").EnumerateArray().Single(x => x.GetProperty("channelCode").GetString() == "E_AI");
        Assert.Equal(2, ai.GetProperty("versionNo").GetInt32());
        Assert.Equal("FINAL", ai.GetProperty("status").GetString());
        miss = await Json(await adm.GetAsync("/api/v1/exceptions?meterNo=EM700251&ruleCode=MISS"));
        Assert.Equal("RESOLVED", miss.GetProperty("items")[0].GetProperty("status").GetString());
    }

    [Fact]
    public async Task Overview_search_follows_permissions_and_pii_and_dashboard_has_prototype_kpis()
    {
        var ops = await f.ClientAsync("ops1");
        await f.ProvisionMeterAsync(ops, "EM709901");
        var day = new DateOnly(2026, 12, 3);
        var (iv, reg) = f.ElecDay(day, 10, i => i == 50 ? null : 0.25m);
        await f.LandAsync("EM709901", day, iv, reg);
        await f.RunWorkerAsync();

        var adm = await f.ClientAsync("adm");
        var hit = await Json(await adm.GetAsync("/api/v1/search?q=em7099"));
        Assert.Contains(hit.GetProperty("meters").EnumerateArray(), m => m.GetProperty("title").GetString() == "EM709901");
        var sp = hit.GetProperty("servicePoints").EnumerateArray().Single(x => x.GetProperty("title").GetString() == "SP-EM709901");
        Assert.NotNull(sp.GetProperty("detail").GetString());
        Assert.NotEmpty(hit.GetProperty("imd").EnumerateArray());
        Assert.Matches(@"^\d+\|2026-12-03$", hit.GetProperty("imd")[0].GetProperty("key").GetString()!);

        // BIL may not view exceptions or IMD: those categories come back empty, never forbidden.
        var bil = await f.ClientAsync("bil");
        var bilHit = await Json(await bil.GetAsync("/api/v1/search?q=em7099"));
        Assert.Empty(bilHit.GetProperty("imd").EnumerateArray());
        Assert.Equal(HttpStatusCode.BadRequest, (await adm.GetAsync("/api/v1/search?q=x")).StatusCode);

        var dash = await Json(await adm.GetAsync("/api/v1/dashboard?days=30"));
        Assert.Equal(31, dash.GetProperty("trend").GetArrayLength());
        Assert.Equal(JsonValueKind.Array, dash.GetProperty("openByRule").ValueKind);
        Assert.Equal(JsonValueKind.Array, dash.GetProperty("districtsYesterday").ValueKind);
        Assert.True(dash.GetProperty("openErrors").GetInt64() + dash.GetProperty("openWarnings").GetInt64() == dash.GetProperty("openExceptions").GetInt64());
    }

    [Fact]
    public async Task F16_electricity_and_water_reads_flow_from_hes_to_api_with_one_row_per_interval_and_dst_days()
    {
        var ops = await f.ClientAsync("ops1");
        await f.ProvisionMeterAsync(ops, "EM700301");
        await f.ProvisionMeterAsync(ops, "WM700301", "WATER", "W");
        var dst = new DateOnly(2026, 4, 24); // 23-hour day in Africa/Cairo
        var adm = await f.ClientAsync("adm");
        await adm.PutAsJsonAsync("/api/v1/admin/settings/display.time_zone", new { value = "Africa/Cairo" });

        // Back-date the installations so the DST day is covered.
        await using (var s = await MdmsFixture.Open(f.AppConnection))
        {
            await s.ExecuteAsync("UPDATE mdm.install_event SET effective_from_utc = @f WHERE device_id IN (SELECT id FROM mdm.device WHERE meter_no IN ('EM700301', 'WM700301'))", new { f = new DateTime(2026, 4, 1, 0, 0, 0, DateTimeKind.Utc) });
        }

        var (iv, reg) = f.ElecDay(dst, 10);
        Assert.Equal(92, iv[0].Item4.Length);
        await f.LandAsync("EM700301", dst, iv, reg);
        var water = Enumerable.Repeat<decimal?>(0.02m, f.Calendar.IntervalCount(dst, 60)).ToArray();
        await f.LandAsync("WM700301", dst, [("W_VOL", "m3", 60, water)], [("W_VOL_REG", "m3", 5m + water.Sum(v => v!.Value))]);
        await f.RunWorkerAsync();

        var days = await Json(await adm.GetAsync("/api/v1/measurements?meterNo=EM700301&from=2026-04-24&to=2026-04-24"));
        var ai = days.GetProperty("items").EnumerateArray().Single(x => x.GetProperty("channelCode").GetString() == "E_AI");
        Assert.Equal("FINAL", ai.GetProperty("status").GetString());
        Assert.Equal(92, ai.GetProperty("intervalCount").GetInt32());
        var detail = await Json(await adm.GetAsync($"/api/v1/measurements/{ai.GetProperty("mcId").GetInt64()}/2026-04-24"));
        Assert.Equal(92, detail.GetProperty("intervals").GetArrayLength());
        Assert.Equal(new DateTime(2026, 4, 23, 22, 0, 0, DateTimeKind.Utc), detail.GetProperty("intervals")[0].GetProperty("startUtc").GetDateTime().ToUniversalTime());
        Assert.Equal(23m, ai.GetProperty("totalValue").GetDecimal());

        var w = await Json(await adm.GetAsync("/api/v1/measurements?meterNo=WM700301"));
        Assert.Contains(w.GetProperty("items").EnumerateArray(), x => x.GetProperty("channelCode").GetString() == "W_VOL" && x.GetProperty("status").GetString() == "FINAL" && x.GetProperty("intervalCount").GetInt32() == 23);
        var imd = await Json(await adm.GetAsync("/api/v1/ingestion/imd?meterNo=WM700301"));
        Assert.False(string.IsNullOrEmpty(imd.GetProperty("items")[0].GetProperty("corrId").GetString()));
    }

    [Fact]
    public async Task Vee_spike_short_gap_long_gap_wrong_unit_and_register_decrease()
    {
        var ops = await f.ClientAsync("ops1");
        await f.ProvisionMeterAsync(ops, "EM700401");
        // History: 3 normal days
        for (var d = 1; d <= 3; d++)
        {
            var (hiv, hreg) = f.ElecDay(new DateOnly(2026, 11, 26 + d), 100 + (24 * (d - 1)));
            await f.LandAsync("EM700401", new DateOnly(2026, 11, 26 + d), hiv, hreg);
        }

        await f.RunWorkerAsync();
        // Spike at interval 10 and a 3-interval gap: estimated, day FINAL
        var day = new DateOnly(2026, 11, 30);
        var (iv, reg) = f.ElecDay(day, 172, i => i == 9 ? 12m : i is >= 40 and <= 42 ? null : 0.25m);
        await f.LandAsync("EM700401", day, iv, reg);
        // Long gap: held
        var day2 = new DateOnly(2026, 12, 1);
        var (iv2, reg2) = f.ElecDay(day2, 196, i => i is >= 10 and <= 30 ? null : 0.25m);
        await f.LandAsync("EM700401", day2, iv2, reg2);
        // Wrong unit
        var day3 = new DateOnly(2026, 12, 3);
        var (iv3, reg3) = f.ElecDay(day3, 220);
        await f.LandAsync("EM700401", day3, [("E_AI", "Wh", 15, iv3[0].Item4.Select(v => v * 1000).ToArray())], reg3);
        await f.RunWorkerAsync();

        var adm = await f.ClientAsync("adm");
        var exc = await Json(await adm.GetAsync("/api/v1/exceptions?meterNo=EM700401&size=100"));
        var rules = exc.GetProperty("items").EnumerateArray().Select(x => (x.GetProperty("ruleCode").GetString(), x.GetProperty("readDate").GetString())).ToList();
        Assert.Contains(("SPK", "2026-11-30"), rules);
        // 1 spike + 3 missing = 4 <= maxEst 8: estimated silently (warnOnEst 0, prototype semantics); 21 missing > 8: held.
        Assert.DoesNotContain(("MISS", "2026-11-30"), rules);
        Assert.Contains(("MISS", "2026-12-01"), rules);
        Assert.Contains(("UOM", "2026-12-03"), rules);
        var days = await Json(await adm.GetAsync("/api/v1/measurements?meterNo=EM700401&size=100"));
        string Status(string date) => days.GetProperty("items").EnumerateArray().Single(x => x.GetProperty("readDate").GetString() == date && x.GetProperty("channelCode").GetString() == "E_AI").GetProperty("status").GetString()!;
        Assert.Equal("FINAL", Status("2026-11-30"));
        Assert.Equal("PENDING", Status("2026-12-01"));
        Assert.DoesNotContain(days.GetProperty("items").EnumerateArray(), x => x.GetProperty("readDate").GetString() == "2026-12-03" && x.GetProperty("channelCode").GetString() == "E_AI");
        var held = days.GetProperty("items").EnumerateArray().Single(x => x.GetProperty("readDate").GetString() == "2026-12-01" && x.GetProperty("channelCode").GetString() == "E_AI");
        var detail = await Json(await adm.GetAsync($"/api/v1/measurements/{held.GetProperty("mcId").GetInt64()}/2026-12-01"));
        Assert.Equal(JsonValueKind.Null, detail.GetProperty("intervals")[15].GetProperty("value").ValueKind); // missing is not zero
        Assert.Equal("P", detail.GetProperty("intervals")[15].GetProperty("quality").GetString());
        var estimated = days.GetProperty("items").EnumerateArray().Single(x => x.GetProperty("readDate").GetString() == "2026-11-30" && x.GetProperty("channelCode").GetString() == "E_AI");
        var estDetail = await Json(await adm.GetAsync($"/api/v1/measurements/{estimated.GetProperty("mcId").GetInt64()}/2026-11-30"));
        Assert.Equal("E", estDetail.GetProperty("intervals")[9].GetProperty("quality").GetString()); // spike replaced
        Assert.Equal("E", estDetail.GetProperty("intervals")[41].GetProperty("quality").GetString()); // gap filled

        // Register decrease
        var day4 = new DateOnly(2026, 12, 4);
        var (iv4, _) = f.ElecDay(day4, 0);
        await f.LandAsync("EM700401", day4, iv4, [("E_AI_REG", "kWh", 50m)]);
        await f.RunWorkerAsync();
        var reg4 = await Json(await adm.GetAsync("/api/v1/exceptions?meterNo=EM700401&ruleCode=REG"));
        Assert.Equal(1, reg4.GetProperty("total").GetInt64());
    }

    [Fact]
    public async Task C3_accept_reject_method_estimation_missing_list_imd_detail_resolutions_and_scenario_trial()
    {
        var ops = await f.ClientAsync("ops1");
        await f.ProvisionMeterAsync(ops, "EM700901");
        var dqa = await f.ClientAsync("dqa");
        async Task<(long Mc, short V)> Day(string date)
        {
            var days = await Json(await dqa.GetAsync($"/api/v1/measurements?meterNo=EM700901&from={date}&to={date}&channel=primary"));
            var ai = days.GetProperty("items")[0];
            return (ai.GetProperty("mcId").GetInt64(), ai.GetProperty("versionNo").GetInt16());
        }

        // Two held days (10 missing) and a register decrease day.
        for (var d = 6; d <= 7; d++)
        {
            var (iv, reg) = f.ElecDay(new DateOnly(2026, 12, d), 100, i => i is >= 30 and < 40 ? null : 0.25m);
            await f.LandAsync("EM700901", new DateOnly(2026, 12, d), iv, reg);
        }

        await f.RunWorkerAsync();

        // Missing list: an installed channel-day with nothing received (12-08).
        var missing = await Json(await dqa.GetAsync("/api/v1/measurements?meterNo=EM700901&from=2026-12-08&to=2026-12-08&status=MISSING&channel=primary"));
        Assert.Equal("MISSING", missing.GetProperty("items")[0].GetProperty("status").GetString());

        // Accept as is is refused while values are missing; estimation with an explicit method finalises the day.
        var (mc6, v6) = await Day("2026-12-06");
        var refuse = await dqa.PostAsJsonAsync($"/api/v1/measurements/{mc6}/2026-12-06/accept", new { versionNo = v6, note = "x" });
        Assert.Equal(HttpStatusCode.Conflict, refuse.StatusCode);
        var v6b = (await Json(await dqa.PostAsJsonAsync($"/api/v1/measurements/{mc6}/2026-12-06/estimate", new { versionNo = v6, reason = "hist", method = "HIST" }))).GetInt16();
        var det6 = await Json(await dqa.GetAsync($"/api/v1/measurements/{mc6}/2026-12-06"));
        Assert.Equal("FINAL", det6.GetProperty("day").GetProperty("status").GetString());
        Assert.Contains(det6.GetProperty("history").EnumerateArray(), h => h.GetProperty("estMethod").GetString() == "HIST");
        Assert.Equal(v6 + 1, v6b);

        // NO_ACTION is refused while held; REJECTED rejects the whole day and resolves its exceptions.
        var (mc7, v7) = await Day("2026-12-07");
        var exc = (await Json(await dqa.GetAsync("/api/v1/exceptions?meterNo=EM700901&ruleCode=MISS&openOnly=true"))).GetProperty("items")[0];
        var noAction = await dqa.PostAsJsonAsync($"/api/v1/exceptions/{exc.GetProperty("id").GetInt64()}/actions", new { rowVersion = exc.GetProperty("rowVersion").GetInt32(), action = "RESOLVE", resolution = "NO_ACTION" });
        Assert.Equal(HttpStatusCode.Conflict, noAction.StatusCode);
        Assert.Equal("data_held", await Code(noAction));
        Assert.Equal("RESOLVED", (await Json(await dqa.PostAsJsonAsync($"/api/v1/exceptions/{exc.GetProperty("id").GetInt64()}/actions", new { rowVersion = exc.GetProperty("rowVersion").GetInt32(), action = "RESOLVE", resolution = "REJECTED", note = "Meter fault" }))).GetString());
        var det7 = await Json(await dqa.GetAsync($"/api/v1/measurements/{mc7}/2026-12-07"));
        Assert.Equal("REJECTED", det7.GetProperty("day").GetProperty("status").GetString());
        Assert.All(det7.GetProperty("intervals").EnumerateArray(), i => Assert.Equal("R", i.GetProperty("quality").GetString()));
        Assert.Equal(v7 + 1, det7.GetProperty("day").GetProperty("versionNo").GetInt16());

        // IMD detail with raw payload and history; today's counters; exception list filters.
        var intc = await f.ClientAsync("int");
        var imd = (await Json(await intc.GetAsync("/api/v1/ingestion/imd?meterNo=EM700901&size=10"))).GetProperty("items").EnumerateArray().First(x => x.GetProperty("channelCode").GetString() == "E_AI");
        var imdDetail = await Json(await intc.GetAsync($"/api/v1/ingestion/imd/{imd.GetProperty("id").GetInt64()}/{imd.GetProperty("readDate").GetString()}"));
        Assert.True(imdDetail.GetProperty("raw").GetArrayLength() >= 92);
        Assert.Equal(JsonValueKind.Null, imdDetail.GetProperty("raw")[30].GetProperty("value").ValueKind);
        Assert.True(imdDetail.GetProperty("history").GetArrayLength() >= 1);
        var today = await Json(await intc.GetAsync("/api/v1/ingestion/today"));
        Assert.Equal(JsonValueKind.Array, today.GetProperty("outcomes").ValueKind);
        var mine = await Json(await dqa.GetAsync("/api/v1/exceptions?assignedTo=me&serviceType=E"));
        Assert.Equal(JsonValueKind.Array, mine.GetProperty("items").ValueKind);

        // Assignees = users whose roles hold exc.work; "reject at source" needs a note.
        var assignees = await Json(await dqa.GetAsync("/api/v1/exceptions/assignees"));
        Assert.Contains(assignees.EnumerateArray(), a => a.GetProperty("username").GetString() == "dqa");
        Assert.DoesNotContain(assignees.EnumerateArray(), a => a.GetProperty("username").GetString() == "bil");
        var atSource = await dqa.PostAsJsonAsync($"/api/v1/exceptions/{exc.GetProperty("id").GetInt64()}/actions", new { rowVersion = 1, action = "RESOLVE", resolution = "REJECTED_AT_SOURCE" });
        Assert.Equal(HttpStatusCode.BadRequest, atSource.StatusCode);

        // Scenario trial on the active rule set (nothing persisted).
        var sets = await Json(await dqa.GetAsync("/api/v1/vee/rule-sets"));
        var active = sets.EnumerateArray().First(x => x.GetProperty("status").GetString() == "ACTIVE").GetProperty("id").GetInt64();
        var spike = await Json(await dqa.PostAsJsonAsync($"/api/v1/vee/rule-sets/{active}/test", new { meterNo = "EM700901", date = "2026-12-09", scenario = "spike" }));
        var ch = spike.GetProperty("channels")[0];
        Assert.Contains(ch.GetProperty("trace").EnumerateArray(), t => t.GetProperty("ruleCode").GetString() == "SPK" && t.GetProperty("outcome").GetString() == "flagged");
        var uom = await Json(await dqa.PostAsJsonAsync($"/api/v1/vee/rule-sets/{active}/test", new { meterNo = "EM700901", date = "2026-12-09", scenario = "uom" }));
        Assert.Equal("REJECTED", uom.GetProperty("channels")[0].GetProperty("outcome").GetString());
        Assert.False(spike.GetProperty("persisted").GetBoolean());
    }

    [Fact]
    public async Task U05_U06_edit_creates_version_keeps_original_refuses_stale_and_resolve_by_estimation_finalises_day()
    {
        var ops = await f.ClientAsync("ops1");
        await f.ProvisionMeterAsync(ops, "EM700501");
        var day = new DateOnly(2026, 12, 5);
        var (iv, reg) = f.ElecDay(day, 0, i => i is >= 20 and <= 40 ? null : 0.25m);
        await f.LandAsync("EM700501", day, iv, reg);
        await f.RunWorkerAsync();
        var dqa = await f.ClientAsync("dqa");
        var days = await Json(await dqa.GetAsync("/api/v1/measurements?meterNo=EM700501"));
        var ai = days.GetProperty("items").EnumerateArray().Single(x => x.GetProperty("channelCode").GetString() == "E_AI");
        var mc = ai.GetProperty("mcId").GetInt64();
        var v1 = ai.GetProperty("versionNo").GetInt16();

        var edited = await Json(await dqa.PostAsJsonAsync($"/api/v1/measurements/{mc}/2026-12-05/edit", new { versionNo = v1, edits = new[] { new { seq = 1, value = 0.3m }, new { seq = 2, value = 0.35m } }, reason = "Customer reading confirmed" }));
        Assert.Equal(v1 + 1, edited.GetInt16());
        var stale = await dqa.PostAsJsonAsync($"/api/v1/measurements/{mc}/2026-12-05/edit", new { versionNo = v1, edits = new[] { new { seq = 3, value = 1m } }, reason = "stale" });
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal("concurrency", await Code(stale));
        var detail = await Json(await dqa.GetAsync($"/api/v1/measurements/{mc}/2026-12-05"));
        Assert.Equal("D", detail.GetProperty("intervals")[0].GetProperty("quality").GetString());
        var change = detail.GetProperty("history").EnumerateArray().First(h => h.GetProperty("changeType").GetString() == "EDIT");
        Assert.Equal(0.25m, change.GetProperty("oldValue").GetDecimal());
        Assert.Equal("dqa", change.GetProperty("changedBy").GetString());

        // U-06: resolve the MISS exception by estimation
        var exc = detail.GetProperty("exceptions").EnumerateArray().Single(e => e.GetProperty("ruleCode").GetString() == "MISS");
        var excDetail = await Json(await dqa.GetAsync($"/api/v1/exceptions/{exc.GetProperty("id").GetInt64()}"));
        var rv = excDetail.GetProperty("exception").GetProperty("rowVersion").GetInt32();
        await Json(await dqa.PostAsJsonAsync($"/api/v1/exceptions/{exc.GetProperty("id").GetInt64()}/actions", new { rowVersion = rv, action = "START" }));
        var status = await Json(await dqa.PostAsJsonAsync($"/api/v1/exceptions/{exc.GetProperty("id").GetInt64()}/actions", new { rowVersion = rv + 1, action = "RESOLVE", resolution = "ESTIMATED", note = "Interpolated" }));
        Assert.Equal("RESOLVED", status.GetString());
        var after = await Json(await dqa.GetAsync($"/api/v1/measurements/{mc}/2026-12-05"));
        Assert.Equal("FINAL", after.GetProperty("day").GetProperty("status").GetString());
        Assert.Equal("E", after.GetProperty("intervals")[25].GetProperty("quality").GetString());
        var hist = await Json(await dqa.GetAsync($"/api/v1/exceptions/{exc.GetProperty("id").GetInt64()}"));
        Assert.Contains(hist.GetProperty("history").EnumerateArray(), h => h.GetProperty("action").GetString() == "RESOLVE:ESTIMATED" && h.GetProperty("username").GetString() == "dqa");
    }

    [Fact]
    public async Task U07_rule_draft_trial_without_persisting_then_activation_versions_new_data_only()
    {
        var ops = await f.ClientAsync("ops1");
        await f.ProvisionMeterAsync(ops, "EM700601");
        var day = new DateOnly(2026, 12, 6);
        var (iv, reg) = f.ElecDay(day, 0);
        await f.LandAsync("EM700601", day, iv, reg);
        await f.RunWorkerAsync();
        var dqa = await f.ClientAsync("dqa");
        var draftId = (await Json(await dqa.PostAsJsonAsync("/api/v1/vee/rule-sets", new { reason = "Tighter spike factor" }))).GetInt64();
        var sets = await Json(await dqa.GetAsync("/api/v1/vee/rule-sets"));
        var draft = sets.EnumerateArray().Single(x => x.GetProperty("id").GetInt64() == draftId);
        var rv = await Json(await dqa.PutAsJsonAsync($"/api/v1/vee/rule-sets/{draftId}/rules", new { rowVersion = draft.GetProperty("rowVersion").GetInt32(), rules = new[] { new { ruleCode = "SPK", sequenceNo = 60, severity = "WARNING", isEnabled = true, stopsChain = false, @params = "{\"factor\": 3, \"minAverage\": 0.01, \"historyDays\": 7}" } } }));
        var locked = await dqa.PutAsJsonAsync($"/api/v1/vee/rule-sets/{draftId}/rules", new { rowVersion = rv.GetInt32(), rules = new[] { new { ruleCode = "DEV", sequenceNo = 10, severity = "ERROR", isEnabled = false, stopsChain = true, @params = "{}" } } });
        Assert.Equal("rule_locked", await Code(locked));

        var before = await Json(await dqa.GetAsync("/api/v1/measurements?meterNo=EM700601"));
        var trial = await Json(await dqa.PostAsJsonAsync($"/api/v1/vee/rule-sets/{draftId}/test", new { meterNo = "EM700601", date = "2026-12-06" }));
        Assert.False(trial.GetProperty("persisted").GetBoolean());
        Assert.Equal(draft.GetProperty("versionNo").GetInt32(), trial.GetProperty("ruleSetVersion").GetInt32());
        var afterTrial = await Json(await dqa.GetAsync("/api/v1/measurements?meterNo=EM700601"));
        Assert.Equal(before.GetRawText(), afterTrial.GetRawText());

        var newVersion = (await Json(await dqa.PostAsJsonAsync($"/api/v1/vee/rule-sets/{draftId}/activate", new { rowVersion = rv.GetInt32() }))).GetInt32();
        var day2 = new DateOnly(2026, 12, 7);
        var (iv2, reg2) = f.ElecDay(day2, 24);
        await f.LandAsync("EM700601", day2, iv2, reg2);
        await f.RunWorkerAsync();
        var all = await Json(await dqa.GetAsync("/api/v1/measurements?meterNo=EM700601"));
        int Version(string d) => all.GetProperty("items").EnumerateArray().Single(x => x.GetProperty("readDate").GetString() == d && x.GetProperty("channelCode").GetString() == "E_AI").GetProperty("ruleSetVersion").GetInt32();
        Assert.Equal(newVersion, Version("2026-12-07"));
        Assert.Equal(newVersion - 1, Version("2026-12-06"));

        // Restore the original parameters for other tests (new draft from the active set, SPK factor back to 10).
        var restoreId = (await Json(await dqa.PostAsJsonAsync("/api/v1/vee/rule-sets", new { reason = "restore" }))).GetInt64();
        var restore = (await Json(await dqa.GetAsync("/api/v1/vee/rule-sets"))).EnumerateArray().Single(x => x.GetProperty("id").GetInt64() == restoreId);
        var rv2 = await Json(await dqa.PutAsJsonAsync($"/api/v1/vee/rule-sets/{restoreId}/rules", new { rowVersion = restore.GetProperty("rowVersion").GetInt32(), rules = new[] { new { ruleCode = "SPK", sequenceNo = 60, severity = "WARNING", isEnabled = true, stopsChain = false, @params = "{\"factor\": 10, \"minAverage\": 0.01, \"historyDays\": 7}" } } }));
        await Json(await dqa.PostAsJsonAsync($"/api/v1/vee/rule-sets/{restoreId}/activate", new { rowVersion = rv2.GetInt32() }));
    }

    [Fact]
    public async Task U08_simulated_disconnect_needs_a_second_approver_and_result_comes_back_from_hes()
    {
        var ops1 = await f.ClientAsync("ops1");
        var ops2 = await f.ClientAsync("ops2");
        await f.ProvisionMeterAsync(ops1, "EM700701");
        var cmd = await Json(await ops1.PostAsJsonAsync("/api/v1/commands", new { meterNo = "EM700701", commandType = "DISCONNECT", reason = "Non-payment (simulated)" }));
        Assert.Equal("PENDING_APPROVAL", cmd.GetProperty("status").GetString());
        var id = cmd.GetProperty("id").GetInt64();
        var self = await ops1.PostAsJsonAsync($"/api/v1/commands/{id}/approve", new { rowVersion = cmd.GetProperty("rowVersion").GetInt32() });
        Assert.Equal("four_eyes", await Code(self));
        var approved = await Json(await ops2.PostAsJsonAsync($"/api/v1/commands/{id}/approve", new { rowVersion = cmd.GetProperty("rowVersion").GetInt32() }));
        Assert.Equal("APPROVED", approved.GetProperty("status").GetString());
        await f.RunWorkerAsync(1);

        // The HES (simulator) executes the dispatched request.
        await using (var hes = await MdmsFixture.Open(f.HesConnection))
        {
            var n = await hes.ExecuteAsync("UPDATE hes.command_request SET status = 'EXECUTED', executed_at_utc = @now, result_code = 'OK', result_text = 'Relay open (simulated)' WHERE command_ref = @r AND status = 'NEW'", new { now = DateTime.UtcNow, r = cmd.GetProperty("commandNo").GetString() });
            Assert.Equal(1, n);
        }

        await f.RunWorkerAsync(1);
        var list = await Json(await ops1.GetAsync("/api/v1/commands?meterNo=EM700701"));
        var done = list.GetProperty("items")[0];
        Assert.Equal("EXECUTED", done.GetProperty("status").GetString());
        Assert.Equal("ops2", done.GetProperty("approvedBy").GetString());
        var aud = await f.ClientAsync("aud");
        var audit = await Json(await aud.GetAsync($"/api/v1/admin/audit?entityType=remote_command&entityId={id}"));
        var actions = audit.GetProperty("items").EnumerateArray().Select(a => (a.GetProperty("action").GetString(), a.GetProperty("username").GetString())).ToList();
        Assert.Contains(("COMMAND_REQUESTED", "ops1"), actions);
        Assert.Contains(("COMMAND_APPROVED", "ops2"), actions);

        // Expiry: a request left unapproved past its expiry becomes EXPIRED.
        var c2 = await Json(await ops1.PostAsJsonAsync("/api/v1/commands", new { meterNo = "EM700701", commandType = "RECONNECT", reason = "test expiry" }));
        await using (var s = await MdmsFixture.Open(f.AppConnection))
        {
            await s.ExecuteAsync("UPDATE mdm.remote_command SET expires_at_utc = @t WHERE id = @id", new { t = DateTime.UtcNow.AddMinutes(-1), id = c2.GetProperty("id").GetInt64() });
        }

        await f.RunWorkerAsync(1);
        var expired = await Json(await ops1.GetAsync("/api/v1/commands?meterNo=EM700701&status=EXPIRED"));
        Assert.Equal(1, expired.GetProperty("total").GetInt64());
    }

    [Fact]
    public async Task U09_usage_held_with_reasons_then_delivered_once_despite_outage_and_retries()
    {
        var ops = await f.ClientAsync("ops1");
        await f.ProvisionMeterAsync(ops, "EM700801");
        for (var d = 8; d <= 10; d++)
        {
            var (iv, reg) = f.ElecDay(new DateOnly(2026, 12, d), 24 * (d - 8));
            await f.LandAsync("EM700801", new DateOnly(2026, 12, d), iv, reg);
        }

        await f.RunWorkerAsync();
        var bil = await Json(await (await f.ClientAsync("bil")).PostAsJsonAsync("/api/v1/usage/requests", new { spNo = "SP-EM700801", periodStart = "2026-12-08", periodEnd = "2026-12-11" }));
        Assert.Equal("NEW", bil.GetProperty("status").GetString()); // the API only records the request; the worker calculates
        f.Billing.FailNext = 2;
        await f.RunWorkerAsync(1);
        var client = await f.ClientAsync("bil");
        var held = await Json(await client.GetAsync("/api/v1/usage?spNo=SP-EM700801"));
        Assert.Equal("HELD", held.GetProperty("items")[0].GetProperty("status").GetString());
        var heldDetail = await Json(await client.GetAsync($"/api/v1/usage/{held.GetProperty("items")[0].GetProperty("id").GetInt64()}"));
        Assert.Contains(heldDetail.GetProperty("issues").EnumerateArray(), i => i.GetProperty("issueCode").GetString() == "NO_DATA" && i.GetProperty("issueDate").GetString() == "2026-12-11");

        await Json(await client.PostAsJsonAsync("/api/v1/usage/requests", new { spNo = "SP-EM700801", periodStart = "2026-12-08", periodEnd = "2026-12-10" }));
        await f.RunWorkerAsync(1); // calculates + first delivery attempt fails (outage)
        var txns = await Json(await client.GetAsync("/api/v1/usage?spNo=SP-EM700801&status=QUEUED"));
        var txnId = txns.GetProperty("items")[0].GetProperty("id").GetInt64();
        var detail = await Json(await client.GetAsync($"/api/v1/usage/{txnId}"));
        var kwh = detail.GetProperty("determinants").EnumerateArray().Single(d => d.GetProperty("determinantCode").GetString() == "TOTAL_KWH").GetProperty("quantity").GetDecimal();
        Assert.Equal(72m, kwh); // 3 days x 96 x 0.25
        var outbox = detail.GetProperty("deliveries")[0];
        Assert.Equal("PENDING", outbox.GetProperty("status").GetString());
        Assert.Equal(1, outbox.GetProperty("attemptCount").GetInt32());
        Assert.Contains("503", outbox.GetProperty("lastError").GetString(), StringComparison.Ordinal);

        await using (var s = await MdmsFixture.Open(f.AppConnection))
        {
            await s.ExecuteAsync("UPDATE mdm.billing_outbox SET next_attempt_utc = @now WHERE usage_txn_id = @id", new { now = DateTime.UtcNow.AddSeconds(-1), id = txnId });
        }

        await f.RunWorkerAsync(1); // second attempt fails
        await using (var s = await MdmsFixture.Open(f.AppConnection))
        {
            await s.ExecuteAsync("UPDATE mdm.billing_outbox SET next_attempt_utc = @now WHERE usage_txn_id = @id", new { now = DateTime.UtcNow.AddSeconds(-1), id = txnId });
        }

        await f.RunWorkerAsync(1); // third attempt succeeds
        var final = await Json(await client.GetAsync($"/api/v1/usage/{txnId}"));
        Assert.Equal("DELIVERED", final.GetProperty("txn").GetProperty("status").GetString());
        var key = final.GetProperty("txn").GetProperty("idempotencyKey").GetString()!;
        Assert.Equal("ACKED", final.GetProperty("deliveries")[0].GetProperty("status").GetString());

        // A repeated delivery with the same key (e.g. after a lost acknowledgement) has one billing effect.
        await f.Billing.DeliverAsync(key, "{}", null, CancellationToken.None);
        Assert.Single(f.Billing.Receipts.Keys, k => k == key);

        // Recalculating identical data creates no new version (no second billing effect).
        await Json(await client.PostAsJsonAsync("/api/v1/usage/requests", new { spNo = "SP-EM700801", periodStart = "2026-12-08", periodEnd = "2026-12-10" }));
        await f.RunWorkerAsync(1);
        var versions = await Json(await client.GetAsync("/api/v1/usage?spNo=SP-EM700801&size=50"));
        Assert.Equal(2, versions.GetProperty("total").GetInt64()); // the HELD one and the delivered one

        // Changed data for a delivered period: a new version is calculated but its delivery is BLOCKED
        // (billing.redeliver_corrections = false, prototype idempotency rule, PROPOSED Q-06).
        var (corr, corrReg) = f.ElecDay(new DateOnly(2026, 12, 9), 24, _ => 0.3m);
        await f.LandAsync("EM700801", new DateOnly(2026, 12, 9), corr, corrReg);
        await f.RunWorkerAsync();
        await Json(await client.PostAsJsonAsync("/api/v1/usage/requests", new { spNo = "SP-EM700801", periodStart = "2026-12-08", periodEnd = "2026-12-10" }));
        await f.RunWorkerAsync(1);
        var blocked = await Json(await client.GetAsync("/api/v1/usage?spNo=SP-EM700801&status=BLOCKED"));
        var blockedId = blocked.GetProperty("items")[0].GetProperty("id").GetInt64();
        var blockedDetail = await Json(await client.GetAsync($"/api/v1/usage/{blockedId}"));
        Assert.Contains(blockedDetail.GetProperty("issues").EnumerateArray(), i => i.GetProperty("issueCode").GetString() == "DELIVERED");
        Assert.Equal(0, blockedDetail.GetProperty("deliveries").GetArrayLength());
    }

    [Fact]
    public async Task U10_reports_and_csv_export_are_unicode_and_formula_safe()
    {
        var adm = await f.ClientAsync("adm");
        var comp = await Json(await adm.GetAsync("/api/v1/reports/completeness?from=2026-12-01&to=2026-12-02"));
        Assert.Equal(4, comp.GetArrayLength());
        await Json(await adm.GetAsync("/api/v1/reports/consumption?from=2026-11-01&to=2026-12-31"));
        await Json(await adm.GetAsync("/api/v1/reports/exception-aging"));
        await Json(await adm.GetAsync("/api/v1/reports/validation?from=2026-11-01&to=2026-12-31"));
        var csv = await adm.GetAsync("/api/v1/reports/validation?from=2026-11-01&to=2026-12-31&format=csv");
        var bytes = await csv.Content.ReadAsByteArrayAsync();
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes[..3]);
        Assert.Equal("'=HYPERLINK(\"x\")", CsvExport.Quote("=HYPERLINK(\"x\")").Trim('"').Replace("\"\"", "\"", StringComparison.Ordinal));
        var arabic = Encoding.UTF8.GetString(CsvExport.Write(new[] { new { Name = "عداد كهرباء", Value = -5m } }));
        Assert.Contains("عداد كهرباء", arabic, StringComparison.Ordinal);
        Assert.Contains("-5", arabic, StringComparison.Ordinal); // numbers are not mangled by the guard
        var aud = await f.ClientAsync("aud");
        await Json(await aud.GetAsync("/api/v1/dashboard"));
        var ops = await f.ClientAsync("int");
        Assert.Equal(HttpStatusCode.Forbidden, (await ops.GetAsync("/api/v1/admin/audit")).StatusCode);
    }

    [Fact]
    public async Task U12_custom_role_changes_effective_permissions()
    {
        var adm = await f.ClientAsync("adm");
        var roleId = (await Json(await adm.PostAsJsonAsync("/api/v1/admin/roles", new { code = "VIEWER", name = "Viewer", description = "custom", permissions = new[] { "md.view" } }))).GetInt64();
        await Json(await adm.PostAsJsonAsync("/api/v1/admin/users", new { username = "viewer1", displayName = "Viewer One", authSource = "LOCAL", isActive = true, roles = new[] { "VIEWER" }, password = MdmsFixture.Password }));
        var v = await f.ClientAsync("viewer1");
        Assert.Equal(HttpStatusCode.OK, (await v.GetAsync("/api/v1/devices")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await v.GetAsync("/api/v1/exceptions")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await v.PostAsJsonAsync("/api/v1/devices", new { device = new { meterNo = "X", serialNo = "X", configCode = "ELEC-1P", manufacturer = "a", model = "b", status = "IN_STOCK" } })).StatusCode);
        await Json(await adm.PutAsJsonAsync($"/api/v1/admin/roles/{roleId}", new { code = "VIEWER", name = "Viewer", permissions = new[] { "md.view", "exc.view" } }));
        Assert.Equal(HttpStatusCode.OK, (await v.GetAsync("/api/v1/exceptions")).StatusCode);
        var roles = await Json(await adm.GetAsync("/api/v1/admin/roles"));
        Assert.Contains(roles.EnumerateArray().Single(r => r.GetProperty("code").GetString() == "VIEWER").GetProperty("permissions").EnumerateArray(), g => g.GetProperty("origin").GetString() == "ADMIN");
        Assert.All(roles.EnumerateArray().Single(r => r.GetProperty("code").GetString() == "OPS").GetProperty("permissions").EnumerateArray(), g => Assert.Equal("PROPOSED", g.GetProperty("origin").GetString()));
    }

    [Fact]
    public async Task U13_audit_chain_verifies_and_detects_tampering()
    {
        var adm = await f.ClientAsync("adm");
        await Json(await adm.PutAsJsonAsync("/api/v1/districts", new { code = "D99", name = "Audit test", governorate = "Giza" }));
        var ok = await Json(await adm.GetAsync("/api/v1/admin/audit/verify"));
        Assert.True(ok.GetProperty("valid").GetBoolean(), ok.GetRawText());
        Assert.True(ok.GetProperty("rowsChecked").GetInt64() > 0);
        await using (var s = await MdmsFixture.Open(f.SetupConnection))
        {
            await s.ExecuteAsync("UPDATE mdm.audit_log SET note = 'tampered' WHERE action = 'DISTRICT_SAVED'");
        }

        var bad = await Json(await adm.GetAsync("/api/v1/admin/audit/verify"));
        Assert.False(bad.GetProperty("valid").GetBoolean());
        Assert.Contains(bad.GetProperty("problems").EnumerateArray(), p => p.GetString()!.Contains("does not match its hash", StringComparison.Ordinal));
        await using (var s = await MdmsFixture.Open(f.SetupConnection))
        {
            await s.ExecuteAsync("UPDATE mdm.audit_log SET note = NULL WHERE action = 'DISTRICT_SAVED'");
        }
    }

    [Fact]
    public async Task U01_import_csv_and_xlsx_reports_bad_rows_and_reimport_does_not_duplicate()
    {
        var ops = await f.ClientAsync("ops1");
        var template = await ops.GetAsync("/api/v1/imports/templates/device?format=csv");
        Assert.Equal("text/csv", template.Content.Headers.ContentType!.MediaType);
        var sb = new StringBuilder("meter_no,serial_no,config_code,manufacturer,model,firmware\r\n");
        for (var i = 0; i < 10; i++)
        {
            sb.Append($"EM6000{i:D2},SN-EM6000{i:D2},ELEC-1P,Acme,M1,1.0\r\n");
        }

        sb.Append("EM600010,SN-EM600010,NO-SUCH-CONFIG,Acme,M1,1.0\r\n");
        sb.Append(",SN-EM600011,ELEC-1P,Acme,M1,1.0\r\n");
        var first = await Upload(ops, "devices.csv", Encoding.UTF8.GetBytes(sb.ToString()), "DEVICE");
        Assert.Equal("PARTIAL", first.GetProperty("job").GetProperty("status").GetString());
        Assert.Equal(10, first.GetProperty("job").GetProperty("createdRows").GetInt32());
        var errors = first.GetProperty("errors").EnumerateArray().Select(e => (e.GetProperty("rowNo").GetInt32(), e.GetProperty("fieldName").GetString())).ToList();
        Assert.Contains((12, "config_code"), errors);
        Assert.Contains((13, "meter_no"), errors);

        var fixedCsv = sb.ToString().Replace("NO-SUCH-CONFIG", "ELEC-1P", StringComparison.Ordinal).Replace(",SN-EM600011", "EM600011,SN-EM600011", StringComparison.Ordinal);
        var second = await Upload(ops, "devices.csv", Encoding.UTF8.GetBytes(fixedCsv), "DEVICE");
        Assert.Equal("DONE", second.GetProperty("job").GetProperty("status").GetString());
        Assert.Equal(10, second.GetProperty("job").GetProperty("unchangedRows").GetInt32());
        Assert.Equal(2, second.GetProperty("job").GetProperty("createdRows").GetInt32());

        var xlsx = await (await ops.GetAsync("/api/v1/imports/templates/account?format=xlsx")).Content.ReadAsByteArrayAsync();
        var third = await Upload(ops, "accounts.xlsx", xlsx, "ACCOUNT");
        Assert.Equal("DONE", third.GetProperty("job").GetProperty("status").GetString());
        Assert.Equal(1, third.GetProperty("job").GetProperty("createdRows").GetInt32());
        var again = await Upload(ops, "accounts.xlsx", xlsx, "ACCOUNT");
        Assert.Equal(1, again.GetProperty("job").GetProperty("unchangedRows").GetInt32());

        // The HES simulator master-data export layout (alias device_config_code, extra columns, no firmware) is accepted.
        var sim = "meter_no,service_type,device_config_code,manufacturer,model,serial_no,status\r\nEM600050,E,ELEC-1P,Acme,M1,SN-EM600050,IN_STOCK\r\n";
        var simJob = await Upload(ops, "devices.csv", Encoding.UTF8.GetBytes(sim), "DEVICE");
        Assert.Equal("DONE", simJob.GetProperty("job").GetProperty("status").GetString());
        Assert.Equal(1, simJob.GetProperty("job").GetProperty("createdRows").GetInt32());
    }

    [Fact]
    public async Task F18_rest_sync_creates_updates_rejects_and_logs_if03()
    {
        var intc = await f.ClientAsync("int");
        var body = new
        {
            messageRef = "CIS-0001",
            accounts = new[] { new { accountNo = "CIS-A1", customerName = "Sync Customer", customerClass = "C", status = "ACTIVE" } },
            servicePoints = new[] { new { spNo = "CIS-SP1", serviceType = "W", districtCode = "D02", addressLine = "2 Street", tariffCode = "W-RES", accountNo = "CIS-A1", premiseClass = "C", status = "PENDING_INSTALL" }, new { spNo = "CIS-SP2", serviceType = "X", districtCode = "D02", addressLine = "x", tariffCode = "W-RES", accountNo = "CIS-A1", premiseClass = "C", status = "PENDING_INSTALL" } },
            devices = new[] { new { meterNo = "CIS-WM1", serialNo = "SN-CIS-WM1", configCode = "WATER", manufacturer = "Aqua", model = "W1", status = "IN_STOCK" } },
            installations = new[] { new { meterNo = "CIS-WM1", spNo = "CIS-SP1", effectiveFromUtc = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc) } },
        };
        var r1 = await Json(await intc.PostAsJsonAsync("/api/v1/sync/master-data", body));
        Assert.True(r1.GetProperty("created").GetInt32() == 4, r1.GetRawText());
        Assert.Equal(1, r1.GetProperty("rejected").GetInt32());
        var r2 = await Json(await intc.PostAsJsonAsync("/api/v1/sync/master-data", body with { }));
        Assert.Equal(4, r2.GetProperty("unchanged").GetInt32());
        var r3 = await Json(await intc.PostAsJsonAsync("/api/v1/sync/master-data", new { messageRef = "CIS-0002", accounts = new[] { new { accountNo = "CIS-A1", customerName = "Sync Customer Renamed", customerClass = "C", status = "ACTIVE" } } }));
        Assert.Equal(1, r3.GetProperty("updated").GetInt32());
        var log = await Json(await intc.GetAsync("/api/v1/admin/interface-messages?interfaceCode=IF-03&size=100"));
        Assert.Contains(log.GetProperty("items").EnumerateArray(), m => m.GetProperty("outcome").GetString() == "REJECTED" && m.GetProperty("actor").GetString() == "int");
        var aud = await f.ClientAsync("aud");
        var audit = await Json(await aud.GetAsync("/api/v1/admin/audit?action=SYNC_ACCOUNT_UPDATED"));
        Assert.Equal(1, audit.GetProperty("total").GetInt64());
    }

    [Fact]
    public async Task F19_device_events_are_ingested_filtered_and_acknowledged_with_actor()
    {
        await using (var hes = await MdmsFixture.Open(f.HesConnection))
        {
            await hes.ExecuteAsync(
                "INSERT INTO hes.device_event (event_ref, meter_no, event_code, severity, occurred_at_utc, details) VALUES ('EV-1', 'EM700901', 'POWER_OUT', 'CRITICAL', @t, 'Phase loss'), ('EV-2', 'EM700901', 'POWER_RESTORE', 'INFO', @t2, NULL)",
                new { t = new DateTime(2026, 12, 9, 10, 0, 0, DateTimeKind.Utc), t2 = new DateTime(2026, 12, 9, 11, 0, 0, DateTimeKind.Utc) });
        }

        await f.RunWorkerAsync(1);
        var ops = await f.ClientAsync("ops1");
        var crit = await Json(await ops.GetAsync("/api/v1/events?meterNo=EM700901&severity=CRITICAL&fromUtc=2026-12-09T00:00:00Z&toUtc=2026-12-10T00:00:00Z"));
        Assert.Equal(1, crit.GetProperty("total").GetInt64());
        var id = crit.GetProperty("items")[0].GetProperty("id").GetInt64();
        Assert.Equal(1, (await Json(await ops.PostAsJsonAsync("/api/v1/events/acknowledge", new { ids = new[] { id }, note = "Crew dispatched" }))).GetInt32());
        var ev = await Json(await ops.GetAsync($"/api/v1/events/{id}"));
        Assert.Equal("ACKNOWLEDGED", ev.GetProperty("status").GetString());
        Assert.Equal("ops1", ev.GetProperty("acknowledgedBy").GetString());
        var aud = await f.ClientAsync("aud");
        Assert.Equal(HttpStatusCode.Forbidden, (await aud.PostAsJsonAsync("/api/v1/events/acknowledge", new { ids = new[] { id } })).StatusCode);
    }

    [Fact]
    public async Task Health_ready_reports_database_and_openapi_is_served()
    {
        var c = f.Api.CreateClient();
        var ready = await Json(await c.GetAsync("/health/ready"));
        Assert.Equal("Ready", ready.GetProperty("status").GetString());
        var doc = await Json(await c.GetAsync("/openapi/v1.json"));
        Assert.True(doc.GetProperty("paths").EnumerateObject().Count() > 60);
        var r = await c.GetAsync("/api/v1/auth/config");
        Assert.True(r.Headers.Contains("X-Correlation-ID"));
    }

    private static async Task<JsonElement> Upload(HttpClient c, string name, byte[] content, string type)
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(content);
        form.Add(file, "file", name);
        form.Add(new StringContent(type), "importType");
        return await Json(await c.PostAsync("/api/v1/imports", form));
    }
}
