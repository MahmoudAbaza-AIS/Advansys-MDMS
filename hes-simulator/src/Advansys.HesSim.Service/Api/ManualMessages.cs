using System.Globalization;
using System.Text.Json;
using Advansys.HesSim.Generation;
using Advansys.HesSim.Services;

namespace Advansys.HesSim.Api;

/// <summary>One channel of a manual message (prototype message format).</summary>
public sealed record ManualChannel(string Code, string Uom, int? IntervalMinutes, IReadOnlyList<decimal?>? Values, decimal? Reading);

/// <summary>A manual message in the prototype format: <c>{ msgId, meterId, date, channels: [{ code, uom, values | reading }] }</c>.</summary>
public sealed record ManualMessage(string MsgId, string MeterId, string Date, IReadOnlyList<ManualChannel> Channels);

/// <summary>Per-message result of an injection.</summary>
public sealed record InjectResult(int Index, string? MsgId, string Outcome, IReadOnlyList<string> Errors, string? CorrId);

/// <summary>
/// Manual reading messages for the MDMS Ingestion "Upload file" and "Compose message" tabs (Q-17, PROPOSED): the UI sends them to the
/// simulator, which validates their structure like the prototype (<c>validateMsg</c>) and lands valid ones in <c>hes</c>, so MDMS keeps a
/// single inbound path. Demo / test tooling only (the simulator refuses to run in Production unless explicitly allowed).
/// </summary>
public static class ManualMessages
{
    /// <summary>Maps <c>POST /inject</c> and <c>GET /compose</c> under the simulator group.</summary>
    public static void Map(RouteGroupBuilder g)
    {
        ArgumentNullException.ThrowIfNull(g);

        g.MapPost("/inject", async (JsonElement body, SimContext ctx, CancellationToken ct) =>
        {
            var items = body.ValueKind == JsonValueKind.Array ? body.EnumerateArray().ToList()
                : body.ValueKind == JsonValueKind.Object && body.TryGetProperty("messages", out var m) && m.ValueKind == JsonValueKind.Array ? m.EnumerateArray().ToList()
                : body.ValueKind == JsonValueKind.Object ? [body]
                : [];
            if (items.Count is 0 or > 500)
            {
                return Results.Problem("Send 1 to 500 messages.", statusCode: StatusCodes.Status400BadRequest);
            }

            var results = new List<InjectResult>();
            var batch = new List<LandingMessage>();
            for (var i = 0; i < items.Count; i++)
            {
                var (msg, errors) = Parse(items[i], ctx);
                var msgId = items[i].ValueKind == JsonValueKind.Object && items[i].TryGetProperty("msgId", out var id) && id.ValueKind == JsonValueKind.String ? id.GetString() : null;
                if (errors.Count > 0 || msg is null)
                {
                    results.Add(new(i + 1, msgId, "Rejected", errors, null));
                    continue;
                }

                batch.Add(msg);
                results.Add(new(i + 1, msg.BatchRef, "Sent", [], msg.CorrId));
            }

            if (batch.Count > 0)
            {
                await ctx.DeliverAsync(batch, [], "manual", ct);
            }

            return Results.Ok(results);
        }).WithSummary("Validate and land manual reading messages (prototype format)");

        g.MapGet("/compose", (string meterNo, DateOnly date, string? defect, SimContext ctx) =>
        {
            var meter = ctx.Fleet.Find(meterNo);
            if (meter is null)
            {
                return Results.NotFound(new { message = $"Meter {meterNo} is not in the simulator fleet." });
            }

            if (date > ctx.LocalToday)
            {
                return Results.Problem("The date is after today.", statusCode: StatusCodes.Status400BadRequest);
            }

            IReadOnlyList<DefectType> types = [];
            if (!string.IsNullOrWhiteSpace(defect) && defect != "none")
            {
                if (!Enum.TryParse<DefectType>(defect, true, out var t))
                {
                    return Results.Problem($"Unknown defect '{defect}'.", statusCode: StatusCodes.Status400BadRequest);
                }

                types = [t];
            }

            var produced = ctx.Factory.Produce(meter, date, ctx.UtcNow, types.Count > 0 ? 100 : 0, types, 0, 0, false);
            var first = produced.Messages[0];
            var msgId = string.Create(CultureInfo.InvariantCulture, $"MAN-{first.MeterNo}-{date:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6]}");
            var channels = first.Intervals.GroupBy(x => (x.Channel, x.Uom, x.Minutes)).Select(grp => new ManualChannel(grp.Key.Channel, grp.Key.Uom, grp.Key.Minutes, grp.OrderBy(x => x.SeqNo).Select(x => x.Value).ToList(), null))
                .Concat(first.Registers.Select(r => new ManualChannel(r.Channel, r.Uom, null, null, r.Value)))
                .ToList();
            return Results.Ok(new { message = new ManualMessage(msgId, first.MeterNo, date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), channels), defect = produced.Defect?.ToString() });
        }).WithSummary("Generate a message for a meter and day, optionally with one defect");
    }

    /// <summary>Structural validation (prototype validateMsg) and conversion to a landing message.</summary>
    public static (LandingMessage? Message, List<string> Errors) Parse(JsonElement m, SimContext ctx)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        var e = new List<string>();
        if (m.ValueKind != JsonValueKind.Object)
        {
            return (null, ["Payload is not a message object"]);
        }

        string? Str(JsonElement o, string name) => o.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(v.GetString()) ? v.GetString()!.Trim() : null;
        var msgId = Str(m, "msgId");
        var meterId = Str(m, "meterId");
        var dateText = Str(m, "date");
        if (msgId is null) { e.Add("msgId missing"); }
        else if (msgId.Length > 64) { e.Add("msgId longer than 64 characters"); }
        if (meterId is null) { e.Add("meterId missing"); }
        DateOnly date = default;
        if (dateText is null || !DateOnly.TryParseExact(dateText, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
        {
            e.Add($"date missing or invalid ({dateText})");
        }
        else if (date > ctx.LocalToday)
        {
            e.Add("date is after the business date");
        }

        var intervals = new List<IntervalValue>();
        var registers = new List<RegisterValue>();
        if (!m.TryGetProperty("channels", out var chs) || chs.ValueKind != JsonValueKind.Array || chs.GetArrayLength() == 0)
        {
            e.Add("channels missing");
        }
        else
        {
            var index = 0;
            foreach (var c in chs.EnumerateArray())
            {
                index++;
                var code = c.ValueKind == JsonValueKind.Object ? Str(c, "code") : null;
                if (code is null) { e.Add($"channel {index}: code missing"); continue; }
                var uom = Str(c, "uom");
                if (uom is null) { e.Add($"{code}: uom missing"); }
                var hasValues = c.TryGetProperty("values", out var vals) && vals.ValueKind == JsonValueKind.Array;
                decimal? reading = c.TryGetProperty("reading", out var rd) && rd.ValueKind == JsonValueKind.Number ? rd.GetDecimal()
                    : rd.ValueKind == JsonValueKind.String && decimal.TryParse(rd.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var rv) ? rv : null;
                if (!hasValues && reading is null) { e.Add($"{code}: values or reading required"); continue; }
                if (hasValues)
                {
                    var list = new List<decimal?>();
                    var bad = false;
                    foreach (var v in vals.EnumerateArray())
                    {
                        if (v.ValueKind == JsonValueKind.Null || (v.ValueKind == JsonValueKind.String && v.GetString() == string.Empty)) { list.Add(null); }
                        else if (v.ValueKind == JsonValueKind.Number) { list.Add(v.GetDecimal()); }
                        else if (v.ValueKind == JsonValueKind.String && decimal.TryParse(v.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var dv)) { list.Add(dv); }
                        else { bad = true; }
                    }

                    if (bad) { e.Add($"{code}: non-numeric interval value"); continue; }
                    if (list.Count == 0) { e.Add($"{code}: no interval values"); continue; }
                    if (e.Count > 0) { continue; }
                    var minutes = c.TryGetProperty("intervalMinutes", out var im) && im.ValueKind == JsonValueKind.Number ? im.GetInt32() : 15;
                    var (start, _) = ctx.Calendar.DayBoundsUtc(date);
                    intervals.AddRange(list.Select((v, i) => new IntervalValue(code, uom!, (short)(i + 1), start.AddMinutes(i * minutes), (short)minutes, v)));
                }
                else if (e.Count == 0)
                {
                    var (_, end) = ctx.Calendar.DayBoundsUtc(date);
                    registers.Add(new RegisterValue(code, uom!, end.AddSeconds(-1), reading));
                }
            }
        }

        if (e.Count > 0)
        {
            return (null, e);
        }

        return (new LandingMessage { BatchRef = msgId!, MeterNo = meterId!, ReadDate = date, SentAtUtc = ctx.UtcNow, SourceSystem = "HES_SIM", Intervals = intervals, Registers = registers }, e);
    }
}
