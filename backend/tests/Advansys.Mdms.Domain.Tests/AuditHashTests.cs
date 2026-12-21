using System.Security.Cryptography;
using System.Text;
using Advansys.Mdms.Domain.Audit;

namespace Advansys.Mdms.Domain.Tests;

/// <summary>Tamper-evident audit hash and canonical JSON.</summary>
public sealed class AuditHashTests
{
    private static readonly AuditContent Sample = new(
        "api", 7, new DateTime(2026, 12, 10, 8, 30, 15, 123, DateTimeKind.Utc), "ops1", "MEASUREMENT_EDITED", "measurement_day", "42",
        "{\"value\":1}", "{\"value\":2}", "corrected", "corr-1", "abc");

    [Fact]
    public void Hash_is_lower_case_sha256_of_the_length_prefixed_content()
    {
        var canonical = "3:api|1:7|24:2026-12-10T08:30:15.123Z|4:ops1|18:MEASUREMENT_EDITED|15:measurement_day|2:42|11:{\"value\":1}|11:{\"value\":2}|9:corrected|6:corr-1|3:abc|";
        var expected = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
        var hash = AuditHash.Compute(Sample);
        Assert.Equal(expected, hash);
        Assert.Matches("^[0-9a-f]{64}$", hash);
    }

    [Fact]
    public void Hash_is_deterministic_and_changes_when_any_field_changes()
    {
        var hash = AuditHash.Compute(Sample);
        Assert.Equal(hash, AuditHash.Compute(Sample with { }));
        Assert.NotEqual(hash, AuditHash.Compute(Sample with { Username = "ops2" }));
        Assert.NotEqual(hash, AuditHash.Compute(Sample with { AfterJson = "{\"value\":3}" }));
        Assert.NotEqual(hash, AuditHash.Compute(Sample with { PrevHash = "abd" }));
        Assert.NotEqual(hash, AuditHash.Compute(Sample with { ChainSeq = 8 }));
        Assert.NotEqual(hash, AuditHash.Compute(Sample with { Note = null }));
    }

    [Fact]
    public void Null_and_empty_values_hash_differently()
    {
        Assert.NotEqual(AuditHash.Compute(Sample with { Note = null }), AuditHash.Compute(Sample with { Note = string.Empty }));
    }

    [Fact]
    public void Length_prefixes_prevent_field_boundary_ambiguity()
    {
        var a = AuditHash.Compute(Sample with { Action = "AB", EntityType = "C" });
        var b = AuditHash.Compute(Sample with { Action = "A", EntityType = "BC" });
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void Sub_millisecond_ticks_do_not_change_the_hash()
    {
        var precise = Sample with { OccurredAtUtc = Sample.OccurredAtUtc.AddTicks(4321) };
        Assert.Equal(AuditHash.Compute(Sample), AuditHash.Compute(precise));
        Assert.NotEqual(AuditHash.Compute(Sample), AuditHash.Compute(Sample with { OccurredAtUtc = Sample.OccurredAtUtc.AddMilliseconds(1) }));
    }

    [Fact]
    public void Canonical_json_sorts_keys_and_removes_whitespace_like_jsonb()
    {
        Assert.Null(CanonicalJson.From(null));
        Assert.Equal("{\"a\":[1,{\"x\":true,\"y\":null}],\"b\":\"text\"}", CanonicalJson.From("{ \"b\" : \"text\", \"a\": [1, {\"y\": null, \"x\": true}] }"));
        Assert.Equal(CanonicalJson.From("{\"b\":\"عداد\"}"), CanonicalJson.From("{ \"b\": \"\\u0639\\u062F\\u0627\\u062F\" }"));
        Assert.Equal(CanonicalJson.From("{\"z\":1,\"a\":2}"), CanonicalJson.From("{\"a\":2,\"z\":1}"));
    }
}
