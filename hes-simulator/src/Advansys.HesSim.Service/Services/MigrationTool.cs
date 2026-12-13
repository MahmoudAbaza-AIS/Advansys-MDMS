using System.Globalization;
using System.Text;
using Advansys.HesSim.Generation;

namespace Advansys.HesSim.Services;

/// <summary>A legacy reading row: one meter, channel, interval start (or register read time) and value.</summary>
public sealed record LegacyRow(string MeterNo, string Channel, string Uom, DateTime StartUtc, int? Minutes, decimal? Value);

/// <summary>Baseline totals of one meter, day and channel.</summary>
public sealed record BaselineRow(string MeterNo, DateOnly ReadDate, string Channel, int Count, decimal Total);

/// <summary>One line of a reconciliation report.</summary>
public sealed record ReconcileRow(string MeterNo, DateOnly ReadDate, string Channel, int BaselineCount, decimal BaselineTotal, int LandedCount, decimal LandedTotal, string Result);

/// <summary>
/// Simple legacy-reading migration: export a sample in the legacy CSV format, import it into the landing schema as
/// messages per meter and day (source MIGRATION, batch reference <c>MIG-&lt;batch&gt;-&lt;meter&gt;-&lt;yyyyMMdd&gt;</c>),
/// write a baseline, and reconcile the baseline against what landed in <c>hes</c>.
/// </summary>
public sealed class MigrationTool
{
    /// <summary>Header of the legacy CSV format.</summary>
    public const string LegacyHeader = "meter_no,channel_code,uom_code,interval_start_utc,interval_minutes,value";

    private readonly SimContext ctx;

    /// <summary>Initializes a new instance of the <see cref="MigrationTool"/> class.</summary>
    public MigrationTool(SimContext ctx) => this.ctx = ctx ?? throw new ArgumentNullException(nameof(ctx));

    /// <summary>Writes a legacy sample (clean generated readings) for <paramref name="meters"/> meters and <paramref name="days"/> days ending at <paramref name="end"/>.</summary>
    public async Task<int> ExportLegacySampleAsync(string file, int days, int meters, DateOnly end, CancellationToken ct)
    {
        var sb = new StringBuilder(LegacyHeader).Append('\n');
        int rows = 0;
        var inv = CultureInfo.InvariantCulture;
        foreach (var m in this.ctx.Fleet.Select(meters))
        {
            for (var d = end.AddDays(1 - days); d <= end; d = d.AddDays(1))
            {
                var msg = this.ctx.Generator.Generate(m, d, this.ctx.UtcNow);
                foreach (var i in msg.Intervals)
                {
                    sb.Append(inv, $"{msg.MeterNo},{i.Channel},{i.Uom},{i.StartUtc:yyyy-MM-ddTHH:mm:ssZ},{i.Minutes},{i.Value:F4}\n");
                    rows++;
                }

                foreach (var r in msg.Registers)
                {
                    sb.Append(inv, $"{msg.MeterNo},{r.Channel},{r.Uom},{r.ReadAtUtc:yyyy-MM-ddTHH:mm:ssZ},,{r.Value:F6}\n");
                    rows++;
                }
            }
        }

        await File.WriteAllTextAsync(file, sb.ToString(), new UTF8Encoding(false), ct);
        return rows;
    }

    /// <summary>Parses a legacy CSV file.</summary>
    public static IReadOnlyList<LegacyRow> ParseLegacy(string file)
    {
        var rows = new List<LegacyRow>();
        int lineNo = 0;
        foreach (var line in File.ReadLines(file))
        {
            lineNo++;
            if (lineNo == 1 || string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            var p = line.Split(',');
            if (p.Length != 6)
            {
                throw new FormatException($"Line {lineNo}: expected 6 fields.");
            }

            var start = DateTime.Parse(p[3], CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal);
            int? minutes = p[4].Length == 0 ? null : int.Parse(p[4], CultureInfo.InvariantCulture);
            decimal? value = p[5].Length == 0 ? null : decimal.Parse(p[5], NumberStyles.Number, CultureInfo.InvariantCulture);
            rows.Add(new LegacyRow(p[0], p[1], p[2], start, minutes, value));
        }

        return rows;
    }

    /// <summary>Imports a legacy file as landing messages and writes the baseline. Returns (messages, baseline rows).</summary>
    public async Task<(long Messages, int Baseline, long RunId)> ImportAsync(string file, string batch, string baselineFile, string startedBy, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(batch);
        var rows = ParseLegacy(file);
        var cal = this.ctx.Calendar;
        var now = this.ctx.UtcNow;
        var messages = new List<LandingMessage>();
        foreach (var g in rows.GroupBy(r => (r.MeterNo, Date: cal.LocalDateOf(r.Minutes is not null ? r.StartUtc : r.StartUtc.AddSeconds(-1)))).OrderBy(g => g.Key.MeterNo, StringComparer.Ordinal).ThenBy(g => g.Key.Date))
        {
            var dayStart = cal.StartUtc(g.Key.Date);
            var intervals = g.Where(r => r.Minutes is not null)
                .Select(r => new IntervalValue(r.Channel, r.Uom, (short)(((r.StartUtc - dayStart).TotalMinutes / r.Minutes!.Value) + 1), r.StartUtc, (short)r.Minutes!.Value, r.Value))
                .OrderBy(i => i.Channel, StringComparer.Ordinal).ThenBy(i => i.SeqNo).ToList();
            var registers = g.Where(r => r.Minutes is null).Select(r => new RegisterValue(r.Channel, r.Uom, r.StartUtc, r.Value)).ToList();
            string batchRef = string.Create(CultureInfo.InvariantCulture, $"MIG-{batch}-{g.Key.MeterNo}-{g.Key.Date:yyyyMMdd}");
            messages.Add(new LandingMessage
            {
                BatchRef = batchRef,
                MeterNo = g.Key.MeterNo,
                ReadDate = g.Key.Date,
                SentAtUtc = now,
                SourceSystem = "MIGRATION",
                Intervals = intervals,
                Registers = registers,
            });
        }

        var baseline = Baseline(messages);
        await WriteBaselineAsync(baselineFile, baseline, ct);
        var store = this.ctx.Store;
        long runId = await store.StartRunAsync("MIGRATION", "B:" + batch, messages.Select(m => m.MeterNo).Distinct().Count(), this.ctx.Options.Fleet.Seed, 0, null, startedBy, ct);
        long written = 0;
        int size = Math.Max(1, this.ctx.State.Settings.BatchSize);
        for (int i = 0; i < messages.Count; i += size)
        {
            written += (await this.ctx.DeliverAsync(messages.Skip(i).Take(size).ToList(), [], "migration", ct)).Batches;
        }

        await store.UpdateRunAsync(runId, written, this.ctx.UtcNow, ct);
        return (written, baseline.Count, runId);
    }

    /// <summary>Compares the baseline with what landed in hes for the batch and writes the report. Returns the rows.</summary>
    public async Task<IReadOnlyList<ReconcileRow>> ReconcileAsync(string batch, string baselineFile, string reportFile, CancellationToken ct)
    {
        var baseline = ReadBaseline(baselineFile);
        await using var s = await this.ctx.Store.Db.OpenAsync(ct);
        var landed = await s.QueryAsync<LandedRow>(
            """
            SELECT b.meter_no, b.read_date, i.channel_code, count(i.value) AS cnt, COALESCE(sum(i.value), 0) AS total
              FROM hes.read_batch b
              JOIN hes.interval_read i ON i.batch_id = b.id AND i.read_date = b.read_date
             WHERE b.source_system = 'MIGRATION' AND b.batch_ref LIKE @prefix
             GROUP BY b.meter_no, b.read_date, i.channel_code
            """,
            new { prefix = "MIG-" + batch + "-%" },
            ct);
        var map = landed.ToDictionary(l => (l.MeterNo, l.ReadDate, l.ChannelCode));
        var report = new List<ReconcileRow>();
        foreach (var b in baseline)
        {
            if (!map.TryGetValue((b.MeterNo, b.ReadDate, b.Channel), out var l))
            {
                report.Add(new ReconcileRow(b.MeterNo, b.ReadDate, b.Channel, b.Count, b.Total, 0, 0m, "MISSING"));
                continue;
            }

            string result = l.Cnt == b.Count && l.Total == b.Total ? "MATCHED" : "DIFFERENT_TOTAL";
            report.Add(new ReconcileRow(b.MeterNo, b.ReadDate, b.Channel, b.Count, b.Total, (int)l.Cnt, l.Total, result));
        }

        var sb = new StringBuilder("meter_no,read_date,channel_code,baseline_count,baseline_total,landed_count,landed_total,result\n");
        foreach (var r in report)
        {
            sb.Append(CultureInfo.InvariantCulture, $"{r.MeterNo},{r.ReadDate:yyyy-MM-dd},{r.Channel},{r.BaselineCount},{r.BaselineTotal:F4},{r.LandedCount},{r.LandedTotal:F4},{r.Result}\n");
        }

        await File.WriteAllTextAsync(reportFile, sb.ToString(), new UTF8Encoding(false), ct);
        return report;
    }

    private static List<BaselineRow> Baseline(IEnumerable<LandingMessage> messages) =>
        messages.SelectMany(m => m.Intervals.GroupBy(i => i.Channel, StringComparer.Ordinal)
                .Select(g => new BaselineRow(m.MeterNo, m.ReadDate, g.Key, g.Count(i => i.Value is not null), g.Sum(i => i.Value ?? 0m))))
            .ToList();

    private static async Task WriteBaselineAsync(string file, IEnumerable<BaselineRow> rows, CancellationToken ct)
    {
        var sb = new StringBuilder("meter_no,read_date,channel_code,interval_count,total\n");
        foreach (var r in rows)
        {
            sb.Append(CultureInfo.InvariantCulture, $"{r.MeterNo},{r.ReadDate:yyyy-MM-dd},{r.Channel},{r.Count},{r.Total:F4}\n");
        }

        await File.WriteAllTextAsync(file, sb.ToString(), new UTF8Encoding(false), ct);
    }

    private static List<BaselineRow> ReadBaseline(string file) =>
        File.ReadLines(file).Skip(1).Where(l => l.Length > 0).Select(l => l.Split(','))
            .Select(p => new BaselineRow(p[0], DateOnly.ParseExact(p[1], "yyyy-MM-dd", CultureInfo.InvariantCulture), p[2], int.Parse(p[3], CultureInfo.InvariantCulture), decimal.Parse(p[4], CultureInfo.InvariantCulture)))
            .ToList();

    private sealed record LandedRow(string MeterNo, DateOnly ReadDate, string ChannelCode, long Cnt, decimal Total);
}
