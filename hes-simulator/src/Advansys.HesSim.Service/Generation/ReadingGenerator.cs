namespace Advansys.HesSim.Generation;

/// <summary>
/// Produces the clean message of a meter and local day: 15-minute E_AI (kWh) and E_RI (kvarh) plus the E_AI_REG
/// register for electricity; 60-minute W_VOL (m3) plus the W_VOL_REG register for water. The interval count
/// follows the local calendar (92/96/100 quarter-hours). The main channel sums exactly to the daily total, and the
/// register equals the previous day's register plus that sum, wrapped at the dial maximum.
/// </summary>
public sealed class ReadingGenerator
{
    /// <summary>Initializes a new instance of the <see cref="ReadingGenerator"/> class.</summary>
    public ReadingGenerator(ConsumptionModel consumption) => this.Consumption = consumption ?? throw new ArgumentNullException(nameof(consumption));

    /// <summary>Gets the consumption model.</summary>
    public ConsumptionModel Consumption { get; }

    /// <summary>Generates the clean message of a meter and day.</summary>
    public LandingMessage Generate(SimMeter meter, DateOnly date, DateTime sentAtUtc, string? batchRef = null)
    {
        ArgumentNullException.ThrowIfNull(meter);
        var cal = this.Consumption.Calendar;
        var (dayStart, dayEnd) = cal.DayBoundsUtc(date);
        decimal total = this.Consumption.DailyTotal(meter, date);
        var intervals = new List<IntervalValue>();
        var main = Channels.MainChannel(meter.ServiceType);
        var mainValues = this.Shape(meter, date, dayStart, main.Minutes, total);
        for (int i = 0; i < mainValues.Length; i++)
        {
            intervals.Add(new IntervalValue(main.Code, main.Uom, (short)(i + 1), dayStart.AddMinutes(main.Minutes * i), (short)main.Minutes, mainValues[i]));
        }

        if (meter.IsElectricity)
        {
            var reactive = Channels.Intervals('E')[1];
            for (int i = 0; i < mainValues.Length; i++)
            {
                intervals.Add(new IntervalValue(reactive.Code, reactive.Uom, (short)(i + 1), dayStart.AddMinutes(reactive.Minutes * i), (short)reactive.Minutes, Math.Round(mainValues[i] * meter.ReactiveRatio, 4)));
            }
        }

        var reg = Channels.Register(meter.ServiceType);
        var registers = new List<RegisterValue> { new(reg.Code, reg.Uom, dayEnd, Math.Round(this.Consumption.RegisterEnd(meter, date), 6)) };
        return new LandingMessage
        {
            BatchRef = batchRef ?? LandingMessage.StandardRef(meter.MeterNo, date),
            MeterNo = meter.MeterNo,
            ReadDate = date,
            SentAtUtc = sentAtUtc,
            Intervals = intervals,
            Registers = registers,
        };
    }

    /// <summary>Register value of a meter at an instant (previous day's register plus completed intervals of the day).</summary>
    public decimal RegisterAt(SimMeter meter, DateTime utc)
    {
        ArgumentNullException.ThrowIfNull(meter);
        var cal = this.Consumption.Calendar;
        var date = cal.LocalDateOf(utc);
        var dayStart = cal.StartUtc(date);
        var main = Channels.MainChannel(meter.ServiceType);
        var values = this.Shape(meter, date, dayStart, main.Minutes, this.Consumption.DailyTotal(meter, date));
        decimal partial = 0m;
        for (int i = 0; i < values.Length; i++)
        {
            if (dayStart.AddMinutes(main.Minutes * (i + 1)) <= utc)
            {
                partial += values[i];
            }
        }

        return Math.Round(ConsumptionModel.Wrap(this.Consumption.RegisterEnd(meter, date.AddDays(-1)) + partial, meter.DialMax), 6);
    }

    /// <summary>Spreads a daily total over the intervals of the day with a load profile; the values sum exactly to the total.</summary>
    internal decimal[] Shape(SimMeter meter, DateOnly date, DateTime dayStartUtc, int minutes, decimal total)
    {
        var cal = this.Consumption.Calendar;
        int n = cal.IntervalCount(date, minutes);
        var r = new DetRandom(this.Consumption.Seed, meter.Key, date.DayNumber, DetRandom.Tag("shape"));
        var weights = new double[n];
        double sum = 0;
        for (int i = 0; i < n; i++)
        {
            var mid = dayStartUtc.AddMinutes((minutes * i) + (minutes / 2.0));
            var local = TimeZoneInfo.ConvertTimeFromUtc(mid, cal.Zone);
            double h = local.TimeOfDay.TotalHours;
            double w = Profile(meter, h) * (0.8 + (0.4 * r.NextDouble()));
            weights[i] = w;
            sum += w;
        }

        var values = new decimal[n];
        decimal assigned = 0m;
        int maxIdx = 0;
        for (int i = 0; i < n; i++)
        {
            values[i] = Math.Round(total * (decimal)(weights[i] / sum), 4);
            assigned += values[i];
            if (values[i] > values[maxIdx])
            {
                maxIdx = i;
            }
        }

        values[maxIdx] += total - assigned;
        return values;
    }

    private static double Profile(SimMeter meter, double h)
    {
        static double G(double h, double mu, double s) => Math.Exp(-((h - mu) * (h - mu)) / (2 * s * s));
        return (meter.ServiceType, meter.CustomerClass) switch
        {
            ('E', 'C') => 0.3 + (1.3 * G(h, 13, 3.5)),
            ('E', _) => 0.5 + (0.6 * G(h, 8, 1.5)) + (1.2 * G(h, 20.5, 2.5)),
            ('W', 'C') => 0.05 + G(h, 12, 3.5),
            _ => 0.05 + G(h, 7.5, 1.5) + (0.8 * G(h, 19.5, 2)),
        };
    }
}
