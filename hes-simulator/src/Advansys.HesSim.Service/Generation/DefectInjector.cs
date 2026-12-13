using System.Globalization;

namespace Advansys.HesSim.Generation;

/// <summary>The ten defect types of the HES Simulator Guide §5.</summary>
public enum DefectType
{
    /// <summary>A run of intervals is sent with NULL values (rows kept). MDMS rule MISS.</summary>
    MissingIntervals,

    /// <summary>One interval multiplied by 20–60. MDMS rule SPK.</summary>
    Spike,

    /// <summary>One interval made negative. MDMS rule NEG.</summary>
    Negative,

    /// <summary>Every interval zero (register stuck at yesterday's value). MDMS rule ZERO.</summary>
    ZeroDay,

    /// <summary>Main channel sent in Wh (electricity) or L (water), values ×1000. MDMS rule UOM.</summary>
    WrongUnit,

    /// <summary>The message is sent twice, with the same or a new message ID. MDMS duplicate detection.</summary>
    Duplicate,

    /// <summary>Interval list truncated or channel renamed. MDMS rules CNT, DEV.</summary>
    Malformed,

    /// <summary>Meter number not in the fleet or master data (EM9xxxxx / WM9xxxxx). MDMS rule DEV.</summary>
    UnknownMeter,

    /// <summary>Register below the previous day's register (never near the dial maximum). MDMS rule REG.</summary>
    RegisterDecrease,

    /// <summary>Register no longer equals previous register plus interval sum. MDMS rule SUM.</summary>
    RegisterMismatch,
}

/// <summary>Variant of a defect, for scenarios that need one specific form.</summary>
public enum DefectVariant
{
    /// <summary>Random choice.</summary>
    Any,

    /// <summary>Missing intervals: a short gap.</summary>
    ShortGap,

    /// <summary>Missing intervals: a long gap (beyond typical estimation limits).</summary>
    LongGap,

    /// <summary>Duplicate: same message ID.</summary>
    SameId,

    /// <summary>Duplicate: new message ID.</summary>
    NewId,

    /// <summary>Malformed: interval list truncated.</summary>
    Truncate,

    /// <summary>Malformed: channel renamed.</summary>
    RenameChannel,
}

/// <summary>Applies one defect to a clean message.</summary>
public static class DefectInjector
{
    /// <summary>Gets all defect types.</summary>
    public static IReadOnlyList<DefectType> All { get; } = Enum.GetValues<DefectType>();

    /// <summary>Defects that a later resend can correct.</summary>
    public static bool IsCorrectable(DefectType type) => type is not (DefectType.Duplicate or DefectType.UnknownMeter);

    /// <summary>Parses a setting value: <c>all</c>, empty, or a comma-separated list of names (case-insensitive).</summary>
    public static IReadOnlyList<DefectType> Parse(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Trim().Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            return All;
        }

        return value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(v => Enum.TryParse<DefectType>(v.Replace("-", string.Empty, StringComparison.Ordinal), true, out var t) ? t : throw new ArgumentException($"Unknown defect type '{v}'.", nameof(value)))
            .Distinct()
            .ToList();
    }

    /// <summary>Picks a defect type for a meter; register decrease is not used on meters near the dial maximum.</summary>
    public static DefectType Pick(IReadOnlyList<DefectType> enabled, SimMeter meter, DetRandom rng)
    {
        ArgumentNullException.ThrowIfNull(enabled);
        ArgumentNullException.ThrowIfNull(meter);
        ArgumentNullException.ThrowIfNull(rng);
        var candidates = meter.IsRollover ? enabled.Where(t => t != DefectType.RegisterDecrease).ToList() : enabled.ToList();
        return candidates.Count == 0 ? DefectType.Spike : rng.Pick(candidates);
    }

    /// <summary>
    /// Applies a defect. Returns the messages to deliver: one, or two for <see cref="DefectType.Duplicate"/> (the
    /// original followed by the copy). <paramref name="previousRegister"/> is the meter's register at the end of the previous day.
    /// </summary>
    public static IReadOnlyList<LandingMessage> Apply(LandingMessage clean, SimMeter meter, DefectType type, DetRandom rng, decimal previousRegister, DefectVariant variant = DefectVariant.Any)
    {
        ArgumentNullException.ThrowIfNull(clean);
        ArgumentNullException.ThrowIfNull(meter);
        ArgumentNullException.ThrowIfNull(rng);
        var main = Channels.MainChannel(meter.ServiceType);
        var intervals = clean.Intervals.ToList();
        var registers = clean.Registers.ToList();
        var mainIdx = intervals.Select((v, i) => (v, i)).Where(x => x.v.Channel == main.Code).Select(x => x.i).ToList();
        string name = type.ToString();

        switch (type)
        {
            case DefectType.MissingIntervals:
            {
                bool longGap = variant == DefectVariant.LongGap || (variant != DefectVariant.ShortGap && rng.Chance(50));
                int n = mainIdx.Count;
                int len = meter.IsElectricity
                    ? (longGap ? rng.Next(16, 41) : rng.Next(1, 5))
                    : (longGap ? rng.Next(4, 11) : rng.Next(1, 3));
                len = Math.Min(len, n);
                int start = rng.Next(1, n - len + 2);
                for (int i = 0; i < intervals.Count; i++)
                {
                    if (intervals[i].SeqNo >= start && intervals[i].SeqNo < start + len)
                    {
                        intervals[i] = intervals[i] with { Value = null };
                    }
                }

                name += longGap ? "(long)" : "(short)";
                break;
            }

            case DefectType.Spike:
            {
                int idx = rng.Pick(mainIdx);
                int factor = rng.Next(20, 61);
                decimal v = intervals[idx].Value ?? 0m;
                intervals[idx] = intervals[idx] with { Value = Math.Round((v <= 0 ? 0.01m : v) * factor, 4) };
                name += string.Create(CultureInfo.InvariantCulture, $"(x{factor})");
                break;
            }

            case DefectType.Negative:
            {
                int idx = rng.Pick(mainIdx);
                decimal v = intervals[idx].Value ?? 0m;
                intervals[idx] = intervals[idx] with { Value = -(v == 0 ? 0.05m : Math.Abs(v)) };
                break;
            }

            case DefectType.ZeroDay:
            {
                for (int i = 0; i < intervals.Count; i++)
                {
                    intervals[i] = intervals[i] with { Value = 0m };
                }

                registers = registers.Select(r => r with { Value = Math.Round(previousRegister, 6) }).ToList();
                break;
            }

            case DefectType.WrongUnit:
            {
                string uom = meter.IsElectricity ? "Wh" : "L";
                foreach (int i in mainIdx)
                {
                    intervals[i] = intervals[i] with { Uom = uom, Value = intervals[i].Value * 1000m };
                }

                break;
            }

            case DefectType.Duplicate:
            {
                bool sameId = variant == DefectVariant.SameId || (variant != DefectVariant.NewId && rng.Chance(50));
                var original = clean with { Defect = name + (sameId ? "(original,sameId)" : "(original,newId)") };
                var copy = clean with
                {
                    CorrId = LandingMessage.NewCorrId(),
                    BatchRef = sameId ? clean.BatchRef : clean.BatchRef + "-DUP",
                    Defect = name + (sameId ? "(sameId)" : "(newId)"),
                };
                return [original, copy];
            }

            case DefectType.Malformed:
            {
                bool truncate = variant == DefectVariant.Truncate || (variant != DefectVariant.RenameChannel && rng.Chance(50));
                if (truncate)
                {
                    int keep = Math.Max(1, mainIdx.Count - rng.Next(Math.Max(1, mainIdx.Count / 8), Math.Max(2, mainIdx.Count / 2)));
                    intervals = intervals.Where(v => v.Channel != main.Code || v.SeqNo <= keep).ToList();
                    name += "(truncated)";
                }
                else
                {
                    foreach (int i in mainIdx)
                    {
                        intervals[i] = intervals[i] with { Channel = main.Code + "X" };
                    }

                    name += "(renamed)";
                }

                break;
            }

            case DefectType.UnknownMeter:
            {
                string unknown = string.Create(CultureInfo.InvariantCulture, $"{(meter.IsElectricity ? "EM" : "WM")}9{rng.Next(10000, 100000)}");
                return [clean with { MeterNo = unknown, BatchRef = LandingMessage.StandardRef(unknown, clean.ReadDate), Intervals = intervals, Registers = registers, Defect = name }];
            }

            case DefectType.RegisterDecrease:
            {
                decimal drop = Math.Max(1m, Math.Round(meter.DailyMean * (decimal)(0.5 + rng.NextDouble()), 3));
                decimal value = Math.Max(0m, previousRegister - drop);
                registers = registers.Select(r => r with { Value = Math.Round(value, 6) }).ToList();
                break;
            }

            case DefectType.RegisterMismatch:
            {
                decimal sum = intervals.Where(v => v.Channel == main.Code).Sum(v => v.Value ?? 0m);
                decimal delta = Math.Max(1m, Math.Round(sum * (decimal)(0.1 + (0.2 * rng.NextDouble())), 3));
                registers = registers.Select(r => r with { Value = Math.Round(ConsumptionModel.Wrap((r.Value ?? 0m) + delta, meter.DialMax), 6) }).ToList();
                break;
            }

            default:
                throw new ArgumentOutOfRangeException(nameof(type), type, null);
        }

        return [clean with { Intervals = intervals, Registers = registers, Defect = name }];
    }
}
