using System.Text;

namespace Advansys.HesSim.Generation;

/// <summary>
/// Deterministic pseudo-random stream (SplitMix64) keyed by integers. The same keys always give the same
/// sequence on every platform and run, which makes the fleet and the readings reproducible from the seed.
/// Not for security purposes.
/// </summary>
public sealed class DetRandom
{
    private ulong state;

    /// <summary>Initializes a new instance of the <see cref="DetRandom"/> class from a list of keys.</summary>
    public DetRandom(params long[] keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        ulong s = 0x2545F4914F6CDD1DUL;
        foreach (var k in keys)
        {
            s = Mix(s ^ unchecked((ulong)k));
        }

        this.state = s;
    }

    /// <summary>Stable 64-bit hash of a text tag (FNV-1a); <see cref="string.GetHashCode()"/> is randomised per process.</summary>
    public static long Tag(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        ulong h = 14695981039346656037UL;
        foreach (var b in Encoding.UTF8.GetBytes(text))
        {
            h ^= b;
            h *= 1099511628211UL;
        }

        return unchecked((long)h);
    }

    /// <summary>Returns the next 64 random bits.</summary>
    public ulong NextULong()
    {
        this.state = unchecked(this.state + 0x9E3779B97F4A7C15UL);
        return Mix(this.state);
    }

    /// <summary>Returns a value in [0, 1).</summary>
    public double NextDouble() => (this.NextULong() >> 11) * (1.0 / (1UL << 53));

    /// <summary>Returns an integer in [min, maxExclusive).</summary>
    public int Next(int min, int maxExclusive)
    {
        if (maxExclusive <= min)
        {
            return min;
        }

        return min + (int)(this.NextULong() % (ulong)(maxExclusive - min));
    }

    /// <summary>Returns true with the given probability in percent.</summary>
    public bool Chance(double percent) => percent > 0 && this.NextDouble() * 100.0 < percent;

    /// <summary>Picks one element.</summary>
    public T Pick<T>(IReadOnlyList<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        return items[this.Next(0, items.Count)];
    }

    /// <summary>Shuffles a list in place (Fisher-Yates).</summary>
    public void Shuffle<T>(IList<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        for (int i = items.Count - 1; i > 0; i--)
        {
            int j = this.Next(0, i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }

    private static ulong Mix(ulong z)
    {
        unchecked
        {
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }
}
