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
