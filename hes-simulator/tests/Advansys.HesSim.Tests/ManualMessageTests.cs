using System.Text.Json;
using Advansys.HesSim.Api;

namespace Advansys.HesSim.Tests;

/// <summary>Manual messages (Ingestion upload / compose, Q-17): prototype validateMsg rules and conversion to landing rows.</summary>
public sealed class ManualMessageTests
{
    private static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement;

    [Fact]
    public void Valid_interval_and_register_channels_become_one_landing_message()
    {
        var ctx = Sim.Context();
        var day = ctx.LocalToday.AddDays(-1).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var values = string.Join(",", Enumerable.Repeat("0.25", 96));
        var (msg, errors) = ManualMessages.Parse(Json($$"""{"msgId":"MAN-1","meterId":"EM100001","date":"{{day}}","channels":[{"code":"E_AI","uom":"kWh","values":[{{values}}]},{"code":"E_AI_REG","uom":"kWh","reading":"1234.5"}]}"""), ctx);
        Assert.Empty(errors);
        Assert.NotNull(msg);
        Assert.Equal("MAN-1", msg!.BatchRef);
        Assert.Equal(96, msg.Intervals.Count);
        Assert.Equal(15, msg.Intervals[1].Minutes);
        Assert.Equal(1234.5m, Assert.Single(msg.Registers).Value);
    }

    [Theory]
    [InlineData("[1,2]", "Payload is not a message object")]
    [InlineData("""{"meterId":"EM1","date":"2026-01-01","channels":[{"code":"E_AI","uom":"kWh","values":[1]}]}""", "msgId missing")]
    [InlineData("""{"msgId":"M","meterId":"EM1","date":"2026-02-30","channels":[{"code":"E_AI","uom":"kWh","values":[1]}]}""", "date missing or invalid")]
    [InlineData("""{"msgId":"M","meterId":"EM1","date":"2099-01-01","channels":[{"code":"E_AI","uom":"kWh","values":[1]}]}""", "date is after the business date")]
    [InlineData("""{"msgId":"M","meterId":"EM1","date":"2026-01-01","channels":[]}""", "channels missing")]
    [InlineData("""{"msgId":"M","meterId":"EM1","date":"2026-01-01","channels":[{"code":"E_AI","values":[1]}]}""", "E_AI: uom missing")]
    [InlineData("""{"msgId":"M","meterId":"EM1","date":"2026-01-01","channels":[{"code":"E_AI","uom":"kWh"}]}""", "E_AI: values or reading required")]
    [InlineData("""{"msgId":"M","meterId":"EM1","date":"2026-01-01","channels":[{"code":"E_AI","uom":"kWh","values":[1,"x"]}]}""", "E_AI: non-numeric interval value")]
    public void Malformed_messages_are_rejected_with_the_prototype_reasons(string json, string reason)
    {
        var (msg, errors) = ManualMessages.Parse(Json(json), Sim.Context());
        Assert.Null(msg);
        Assert.Contains(errors, e => e.StartsWith(reason, StringComparison.Ordinal));
    }

    [Fact]
    public void Empty_strings_and_nulls_are_missing_intervals_not_zero()
    {
        var (msg, errors) = ManualMessages.Parse(Json("""{"msgId":"M","meterId":"EM1","date":"2026-01-01","channels":[{"code":"E_AI","uom":"kWh","values":[1,null,""]}]}"""), Sim.Context());
        Assert.Empty(errors);
        Assert.Equal([1m, null, null], msg!.Intervals.Select(i => i.Value));
    }
}
