using System.Globalization;
using Advansys.Mdms.Landing;

namespace Advansys.HesSim.Generation;

/// <summary>One interval value of a message (row of <c>hes.interval_read</c>).</summary>
public sealed record IntervalValue(string Channel, string Uom, short SeqNo, DateTime StartUtc, short Minutes, decimal? Value, int StatusFlags = 0);

/// <summary>One register value of a message (row of <c>hes.register_read</c>).</summary>
public sealed record RegisterValue(string Channel, string Uom, DateTime ReadAtUtc, decimal? Value, int StatusFlags = 0);

/// <summary>One landing message: one meter, one local day (row of <c>hes.read_batch</c> plus its values).</summary>
public sealed record LandingMessage
{
    /// <summary>Gets the message ID (the same on a resend).</summary>
    public required string BatchRef { get; init; }

    /// <summary>Gets the correlation ID, unique per delivered message.</summary>
    public string CorrId { get; init; } = NewCorrId();

    /// <summary>Gets the meter number.</summary>
    public required string MeterNo { get; init; }

    /// <summary>Gets the local business date.</summary>
    public required DateOnly ReadDate { get; init; }

    /// <summary>Gets the time the simulated head-end sent the message.</summary>
    public DateTime SentAtUtc { get; init; }

    /// <summary>Gets a value indicating whether the message arrives after the collection window.</summary>
    public bool IsLate { get; init; }

    /// <summary>Gets a value indicating whether the message is a resend or correction.</summary>
    public bool IsResend { get; init; }

    /// <summary>Gets the source system code.</summary>
    public string SourceSystem { get; init; } = "HES_SIM";

    /// <summary>Gets the interval values.</summary>
    public required IReadOnlyList<IntervalValue> Intervals { get; init; }

    /// <summary>Gets the register values.</summary>
    public required IReadOnlyList<RegisterValue> Registers { get; init; }

    /// <summary>Gets the injected defect, if any (simulator bookkeeping only; not written to the database).</summary>
    public string? Defect { get; init; }

    /// <summary>Gets the number of distinct channels in the message.</summary>
    public short ChannelCount => (short)this.Intervals.Select(i => i.Channel).Concat(this.Registers.Select(r => r.Channel)).Distinct(StringComparer.Ordinal).Count();

    /// <summary>Creates a new correlation ID.</summary>
    public static string NewCorrId() => Guid.NewGuid().ToString("N");

    /// <summary>Standard message ID of a meter and day.</summary>
    public static string StandardRef(string meterNo, DateOnly date) => string.Create(CultureInfo.InvariantCulture, $"HS-{meterNo}-{date:yyyyMMdd}");

    /// <summary>Computes the payload hash with <see cref="LandingContract.PayloadHash"/>.</summary>
    public string PayloadHash() => LandingContract.PayloadHash(
        this.Intervals.Select(i => new LandingInterval(i.Channel, i.Uom, i.SeqNo, i.Value)),
        this.Registers.Select(r => new LandingRegister(r.Channel, r.Uom, r.Value)));

    /// <summary>Returns a copy that is a new delivery (new correlation ID).</summary>
    public LandingMessage Redeliver() => this with { CorrId = NewCorrId() };
}

/// <summary>A device event (row of <c>hes.device_event</c>).</summary>
public sealed record DeviceEventRow(string EventRef, string MeterNo, string EventCode, string Severity, DateTime OccurredAtUtc, string? Details, string CorrId);

/// <summary>A commissioning notice (row of <c>hes.commissioning</c>).</summary>
public sealed record CommissioningRow(SimMeter Meter, DateTime CommissionedAtUtc, string CorrId);
