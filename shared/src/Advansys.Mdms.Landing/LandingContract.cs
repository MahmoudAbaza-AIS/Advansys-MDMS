using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Advansys.Mdms.Landing;

/// <summary>
/// The landing-message contract shared by every writer of the <c>hes</c> schema (the HES simulator, a real
/// head-end adapter, the migration tool) and the MDMS worker that reads it. Channel codes follow assumption
/// A-03 (docs/project/open-decisions.md).
/// </summary>
public static class LandingContract
{
    /// <summary>Electricity active energy import, 15-minute intervals, kWh.</summary>
    public const string ElecActive = "E_AI";

    /// <summary>Electricity reactive energy import, 15-minute intervals, kvarh.</summary>
    public const string ElecReactive = "E_RI";

    /// <summary>Electricity active energy register, kWh.</summary>
    public const string ElecRegister = "E_AI_REG";

    /// <summary>Water volume, 60-minute intervals, m3.</summary>
    public const string WaterVolume = "W_VOL";

    /// <summary>Water volume register, m3.</summary>
    public const string WaterRegister = "W_VOL_REG";

    /// <summary>
    /// Computes the payload hash of a landing message: SHA-256 (lower-case hex) over a canonical text with one
    /// line per interval (<c>I|channel|uom|seq|value</c>, ordered by channel then seq) followed by one line per
    /// register (<c>R|channel|uom|value</c>, ordered by channel). Values use invariant culture with 4 (interval)
    /// or 6 (register) decimals; a missing value is written as <c>null</c>. Equal hashes mean equal content.
    /// </summary>
    public static string PayloadHash(IEnumerable<LandingInterval> intervals, IEnumerable<LandingRegister> registers)
    {
        ArgumentNullException.ThrowIfNull(intervals);
        ArgumentNullException.ThrowIfNull(registers);
        var sb = new StringBuilder();
        foreach (var i in intervals.OrderBy(i => i.ChannelCode, StringComparer.Ordinal).ThenBy(i => i.SeqNo))
        {
            sb.Append("I|").Append(i.ChannelCode).Append('|').Append(i.UomCode).Append('|')
              .Append(i.SeqNo.ToString(CultureInfo.InvariantCulture)).Append('|')
              .Append(i.Value is { } v ? v.ToString("F4", CultureInfo.InvariantCulture) : "null").Append('\n');
        }

        foreach (var r in registers.OrderBy(r => r.ChannelCode, StringComparer.Ordinal))
        {
            sb.Append("R|").Append(r.ChannelCode).Append('|').Append(r.UomCode).Append('|')
              .Append(r.Value is { } v ? v.ToString("F6", CultureInfo.InvariantCulture) : "null").Append('\n');
        }

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString())));
    }
}

/// <summary>One interval of a landing message.</summary>
public sealed record LandingInterval(string ChannelCode, string UomCode, short SeqNo, decimal? Value);

/// <summary>One register reading of a landing message.</summary>
public sealed record LandingRegister(string ChannelCode, string UomCode, decimal? Value);
