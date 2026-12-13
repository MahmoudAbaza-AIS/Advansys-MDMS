using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Advansys.Mdms.Domain.Audit;

/// <summary>Content of one audit row that the hash covers.</summary>
public sealed record AuditContent(
    string ChainId,
    long ChainSeq,
    DateTime OccurredAtUtc,
    string Username,
    string Action,
    string EntityType,
    string? EntityId,
    string? BeforeJson,
    string? AfterJson,
    string? Note,
    string? CorrId,
    string? PrevHash);

/// <summary>Tamper-evident hash chain for mdm.audit_log.</summary>
public static class AuditHash
{
    /// <summary>
    /// SHA-256 (lower-case hex) over a canonical, length-prefixed serialisation of the row content and the previous
    /// row's hash. Timestamps are truncated to milliseconds (the stored precision).
    /// </summary>
    public static string Compute(AuditContent c)
    {
        ArgumentNullException.ThrowIfNull(c);
        var ts = new DateTime(c.OccurredAtUtc.Ticks - (c.OccurredAtUtc.Ticks % TimeSpan.TicksPerMillisecond), DateTimeKind.Utc);
        var sb = new StringBuilder();
        foreach (var part in new[]
                 {
                     c.ChainId, c.ChainSeq.ToString(CultureInfo.InvariantCulture), ts.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
                     c.Username, c.Action, c.EntityType, c.EntityId, c.BeforeJson, c.AfterJson, c.Note, c.CorrId, c.PrevHash,
                 })
        {
            if (part is null)
            {
                sb.Append("-1:");
            }
            else
            {
                sb.Append(part.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(part);
            }

            sb.Append('|');
        }

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString())));
    }
}

/// <summary>Canonical JSON for hashing: object keys sorted (ordinal), no insignificant whitespace, numbers and strings as written.
/// Survives storage in PostgreSQL jsonb (which reorders keys and drops whitespace) and in text columns alike.</summary>
public static class CanonicalJson
{
    /// <summary>Canonicalises a JSON text; null stays null.</summary>
    public static string? From(string? json)
    {
        if (json is null)
        {
            return null;
        }

        using var doc = System.Text.Json.JsonDocument.Parse(json);
        var sb = new StringBuilder();
        Write(doc.RootElement, sb);
        return sb.ToString();
    }

    private static void Write(System.Text.Json.JsonElement e, StringBuilder sb)
    {
        switch (e.ValueKind)
        {
            case System.Text.Json.JsonValueKind.Object:
                sb.Append('{');
                var first = true;
                foreach (var p in e.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal))
                {
                    if (!first)
                    {
                        sb.Append(',');
                    }

                    first = false;
                    sb.Append(System.Text.Json.JsonSerializer.Serialize(p.Name)).Append(':');
                    Write(p.Value, sb);
                }

                sb.Append('}');
                break;
            case System.Text.Json.JsonValueKind.Array:
                sb.Append('[');
                var i = 0;
                foreach (var item in e.EnumerateArray())
                {
                    if (i++ > 0)
                    {
                        sb.Append(',');
                    }

                    Write(item, sb);
                }

                sb.Append(']');
                break;
            case System.Text.Json.JsonValueKind.String:
                sb.Append(System.Text.Json.JsonSerializer.Serialize(e.GetString()));
                break;
            default:
                sb.Append(e.GetRawText());
                break;
        }
    }
}
