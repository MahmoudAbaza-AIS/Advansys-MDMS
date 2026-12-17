namespace Advansys.Mdms.Domain.Vee;

/// <summary>Estimation of missing or invalid intervals.</summary>
public static class Estimator
{
    /// <summary>Interpolation between the nearest valid neighbours.</summary>
    public const string Interpolation = "INTERP";

    /// <summary>Typical profile from history.</summary>
    public const string Profile = "PROFILE";

    /// <summary>Historical average interval.</summary>
    public const string Historical = "HIST";

    /// <summary>
    /// Fills positions whose value is null (or that the caller marked invalid) and returns the estimates by index.
    /// Interior gaps are linearly interpolated between the nearest usable neighbours. Edge gaps (no neighbour on one
    /// side) use the typical profile when available, else the historical average, else the nearest usable value.
    /// Returns null for a position only when nothing at all is known (no usable value and no history).
    /// </summary>
    public static (decimal?[] Values, string Method) Fill(IReadOnlyList<decimal?> values, IReadOnlyList<bool> usable, ChannelHistory history)
    {
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(usable);
        ArgumentNullException.ThrowIfNull(history);
        var n = values.Count;
        var result = new decimal?[n];
        var method = Interpolation;
        for (var i = 0; i < n; i++)
        {
            if (usable[i])
            {
                result[i] = values[i];
                continue;
            }

            var prev = i - 1;
            while (prev >= 0 && !usable[prev])
            {
                prev--;
            }

            var next = i + 1;
            while (next < n && !usable[next])
            {
                next++;
            }

            if (prev >= 0 && next < n)
            {
                var a = values[prev]!.Value;
                var b = values[next]!.Value;
                result[i] = Math.Round(a + ((b - a) * (i - prev) / (next - prev)), 4);
            }
            else if (history.TypicalProfile is { } profile && i < profile.Count)
            {
                result[i] = Math.Round(profile[i], 4);
                method = Profile;
            }
            else if (history.AverageInterval is { } avg)
            {
                result[i] = Math.Round(avg, 4);
                method = Historical;
            }
            else if (prev >= 0)
            {
                result[i] = values[prev];
            }
            else if (next < n)
            {
                result[i] = values[next];
            }
            else
            {
                result[i] = null;
            }
        }

        return (result, method);
    }

    /// <summary>Returns the canonical method code (INTERP, HIST, PROFILE) for a code in any case, or null when unknown.</summary>
    public static string? Normalize(string? method) => method?.Trim().ToUpperInvariant() switch
    {
        "INTERP" or "INTERPOLATION" => Interpolation,
        "HIST" or "HISTORICAL" => Historical,
        "PROFILE" => Profile,
        _ => null,
    };

    /// <summary>
    /// Fills unusable positions with the chosen method (prototype <c>estimate()</c> semantics, PROPOSED Q-07).
    /// <list type="bullet">
    /// <item><c>INTERP</c>: linear between the nearest usable neighbours when the gap between them is at most
    /// <paramref name="maxInterpolationGap"/> intervals; otherwise falls back to <c>HIST</c>.</item>
    /// <item><c>HIST</c>: the historical value for the same interval position (typical profile from recent FINAL days),
    /// else the average interval, else the nearest usable value.</item>
    /// <item><c>PROFILE</c>: the typical profile shape scaled to the recent average daily total; without a profile it
    /// falls back to <c>HIST</c>. (Class load-profile shapes are not in the model; see Q-07.)</item>
    /// </list>
    /// Results are clamped to be non-negative and rounded to 3 decimals. A position stays null only when nothing is known.
    /// </summary>
    public static decimal?[] Fill(IReadOnlyList<decimal?> values, IReadOnlyList<bool> usable, ChannelHistory history, string method, int maxInterpolationGap)
    {
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(usable);
        ArgumentNullException.ThrowIfNull(history);
        var m = Normalize(method) ?? throw new ArgumentException($"Unknown estimation method '{method}'.", nameof(method));
        var n = values.Count;
        var result = new decimal?[n];
        var profileSum = history.TypicalProfile is { Count: > 0 } tp ? tp.Sum() : 0m;
        for (var i = 0; i < n; i++)
        {
            if (usable[i])
            {
                result[i] = values[i];
                continue;
            }

            var prev = i - 1;
            while (prev >= 0 && !usable[prev])
            {
                prev--;
            }

            var next = i + 1;
            while (next < n && !usable[next])
            {
                next++;
            }

            decimal? e = null;
            if (m == Interpolation && prev >= 0 && next < n && next - prev - 1 <= maxInterpolationGap)
            {
                var a = values[prev]!.Value;
                var b = values[next]!.Value;
                e = a + ((b - a) * (i - prev) / (next - prev));
            }
            else if (m == Profile && history.TypicalProfile is { } shape && i < shape.Count && profileSum > 0 && history.AverageDailyTotal is { } daily)
            {
                e = shape[i] * daily / profileSum;
            }

            e ??= HistoricalValue(i, values, prev, next, history);
            result[i] = e is { } v ? Math.Round(Math.Max(0m, v), 3) : null;
        }

        return result;
    }

    private static decimal? HistoricalValue(int i, IReadOnlyList<decimal?> values, int prev, int next, ChannelHistory history)
    {
        if (history.TypicalProfile is { } profile && i < profile.Count)
        {
            return profile[i];
        }

        if (history.AverageInterval is { } avg)
        {
            return avg;
        }

        if (prev >= 0)
        {
            return values[prev];
        }

        return next < values.Count ? values[next] : null;
    }

    /// <summary>Length of the longest run of unusable positions.</summary>
    public static int LongestGap(IReadOnlyList<bool> usable)
    {
        ArgumentNullException.ThrowIfNull(usable);
        int longest = 0, run = 0;
        foreach (var ok in usable)
        {
            run = ok ? 0 : run + 1;
            longest = Math.Max(longest, run);
        }

        return longest;
    }
}
