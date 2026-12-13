using System.Globalization;

namespace Advansys.HesSim.Generation;

/// <summary>Result of producing the message(s) of one meter and day.</summary>
/// <param name="Messages">Messages to deliver now (two for a duplicate).</param>
/// <param name="Correction">Corrected resend to deliver later, if any.</param>
/// <param name="Defect">Injected defect, if any.</param>
/// <param name="Events">Device events of the meter on that day.</param>
public sealed record Produced(IReadOnlyList<LandingMessage> Messages, LandingMessage? Correction, DefectType? Defect, IReadOnlyList<DeviceEventRow> Events);

/// <summary>Combines the reading generator, the defect injector and the event generator with deterministic choices per meter and day.</summary>
public sealed class MessageFactory
{
    /// <summary>Initializes a new instance of the <see cref="MessageFactory"/> class.</summary>
    public MessageFactory(ReadingGenerator generator) => this.Generator = generator ?? throw new ArgumentNullException(nameof(generator));

    /// <summary>Gets the reading generator.</summary>
    public ReadingGenerator Generator { get; }

    /// <summary>Produces the messages of a meter and day.</summary>
    public Produced Produce(SimMeter meter, DateOnly date, DateTime sentAtUtc, double defectPercent, IReadOnlyList<DefectType> defectTypes, double correctionPercent, double eventsPerMeterPerDay, bool isLate)
    {
        ArgumentNullException.ThrowIfNull(meter);
        ArgumentNullException.ThrowIfNull(defectTypes);
        int seed = this.Generator.Consumption.Seed;
        var clean = this.Generator.Generate(meter, date, sentAtUtc) with { IsLate = isLate };
        var rng = new DetRandom(seed, meter.Key, date.DayNumber, DetRandom.Tag("defect"));
        IReadOnlyList<LandingMessage> messages = [clean];
        LandingMessage? correction = null;
        DefectType? defect = null;
        if (defectTypes.Count > 0 && rng.Chance(defectPercent))
        {
            var type = DefectInjector.Pick(defectTypes, meter, rng);
            defect = type;
            messages = DefectInjector.Apply(clean, meter, type, rng, this.Generator.Consumption.RegisterEnd(meter, date.AddDays(-1)));
            if (DefectInjector.IsCorrectable(type) && rng.Chance(correctionPercent))
            {
                correction = clean with { IsResend = true, IsLate = false, CorrId = LandingMessage.NewCorrId() };
            }
        }

        var evRng = new DetRandom(seed, meter.Key, date.DayNumber, DetRandom.Tag("events"));
        var events = new List<DeviceEventRow>();
        if (evRng.Chance(eventsPerMeterPerDay * 100.0))
        {
            var (start, end) = this.Generator.Consumption.Calendar.DayBoundsUtc(date);
            var at = start.AddSeconds(evRng.Next(0, (int)(end - start).TotalSeconds));
            events.AddRange(EventFactory.Random(meter, at, evRng));
        }

        return new Produced(messages, correction, defect, events);
    }
}

/// <summary>Creates simulated device events.</summary>
public static class EventFactory
{
    private static readonly string[] ElecCodes = ["POWER_OUT", "TAMPER", "COVER_OPEN", "MAGNETIC", "CLOCK_SYNC"];
    private static readonly string[] WaterCodes = ["LEAK", "REVERSE_FLOW", "LOW_BATTERY", "TAMPER", "MAGNETIC"];

    /// <summary>Severity of an event code (simulator assumption; the MDMS decides what needs acknowledgement).</summary>
    public static string Severity(string code) => code switch
    {
        "POWER_OUT" or "TAMPER" => "CRITICAL",
        "COVER_OPEN" or "MAGNETIC" or "LEAK" or "REVERSE_FLOW" or "LOW_BATTERY" => "WARNING",
        _ => "INFO",
    };

    /// <summary>Creates one event row.</summary>
    public static DeviceEventRow Create(string meterNo, string code, DateTime occurredAtUtc, string? details)
        => new("EV-" + Guid.NewGuid().ToString("N")[..24], meterNo, code, Severity(code), occurredAtUtc, details, LandingMessage.NewCorrId());

    /// <summary>A random event for the meter; a power outage comes with its restore.</summary>
    public static IReadOnlyList<DeviceEventRow> Random(SimMeter meter, DateTime occurredAtUtc, DetRandom rng)
    {
        ArgumentNullException.ThrowIfNull(meter);
        ArgumentNullException.ThrowIfNull(rng);
        string code = rng.Pick(meter.IsElectricity ? ElecCodes : WaterCodes);
        if (code == "POWER_OUT")
        {
            return Outage(meter.MeterNo, occurredAtUtc, rng.Next(5, 121));
        }

        return [Create(meter.MeterNo, code, occurredAtUtc, "Simulated event")];
    }

    /// <summary>A power outage and its restore after the given minutes.</summary>
    public static IReadOnlyList<DeviceEventRow> Outage(string meterNo, DateTime outAtUtc, int minutes) =>
    [
        Create(meterNo, "POWER_OUT", outAtUtc, "Simulated supply interruption"),
        Create(meterNo, "POWER_RESTORE", outAtUtc.AddMinutes(minutes), string.Create(CultureInfo.InvariantCulture, $"Supply restored after {minutes} min")),
    ];
}
