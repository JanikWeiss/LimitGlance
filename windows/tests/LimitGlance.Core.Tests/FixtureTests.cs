using System.Text.Json;
using LimitGlance.Core;
using Xunit;

namespace LimitGlance.Core.Tests;

public class FixtureTests
{
    private static readonly string Dir = Path.Combine(AppContext.BaseDirectory, "fixtures");
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 16, 0, 0, TimeSpan.Zero);

    public static IEnumerable<object[]> UsageFixtures() =>
        new[] { "pro_basic", "team_limits_array", "max_with_models", "enterprise_usage_based", "dashboard_disabled", "ultra_no_session" }
            .Select(n => new object[] { n });

    [Theory]
    [MemberData(nameof(UsageFixtures))]
    public void ParsesFixtureLikeExpected(string name)
    {
        var json = File.ReadAllText(Path.Combine(Dir, name + ".json"));
        var snap = UsageParser.ParseUsage(json, Now);
        using var expectedDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Dir, "expected.json")));
        var exp = expectedDoc.RootElement.GetProperty(name);

        Assert.Equal(exp.GetProperty("status").GetString(), StatusName(snap.Status));
        AssertLimit(exp.GetProperty("session"), snap.Session);
        AssertLimit(exp.GetProperty("weekly"), snap.Weekly);

        var models = exp.GetProperty("models").EnumerateArray().ToList();
        Assert.Equal(models.Count, snap.Models.Count);
        for (var i = 0; i < models.Count; i++)
        {
            Assert.Equal(models[i].GetProperty("name").GetString(), snap.Models[i].Name);
            AssertLimit(models[i], snap.Models[i]);
        }
        AssertExtra(exp.GetProperty("extra"), snap.Extra);
    }

    [Fact]
    public void ParsesOverageEndpoint()
    {
        var json = File.ReadAllText(Path.Combine(Dir, "overage_spend_limit.json"));
        using var expectedDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Dir, "expected.json")));
        AssertExtra(expectedDoc.RootElement.GetProperty("overage_spend_limit").GetProperty("extra"), UsageParser.ParseExtra(json));
    }

    [Fact]
    public void OverageFallbackTurnsEmptyResponseIntoUsageBased()
    {
        var json = File.ReadAllText(Path.Combine(Dir, "dashboard_disabled.json"));
        var snap = UsageParser.ParseUsage(json, Now, new ExtraUsage(true, 100, null, "USD"));
        Assert.Equal(PlanStatus.NoWindowLimits, snap.Status);
    }

    [Fact]
    public void ParsesOrganizations()
    {
        var orgs = UsageParser.ParseOrganizations("""
            [{"id":1,"uuid":"a-1","name":"Janik","capabilities":["chat","claude_pro"]},
             {"id":2,"uuid":"b-2","name":"Firma GmbH","capabilities":["chat","raven"]},
             {"id":3,"name":"kaputt"}]
            """);
        Assert.Equal(2, orgs.Count);
        Assert.Equal("Firma GmbH", orgs[1].Name);
        Assert.Contains("raven", orgs[1].Capabilities);
    }

    internal static string StatusName(PlanStatus s) => s switch
    {
        PlanStatus.Limits => "limits",
        PlanStatus.NoWindowLimits => "noWindowLimits",
        PlanStatus.DashboardDisabled => "dashboardDisabled",
        _ => "noData",
    };

    private static void AssertLimit(JsonElement exp, UsageLimit? actual)
    {
        if (exp.ValueKind == JsonValueKind.Null) { Assert.Null(actual); return; }
        Assert.NotNull(actual);
        Assert.Equal(exp.GetProperty("percent").GetDouble(), actual!.Percent, 3);
        var reset = exp.GetProperty("resetsAt");
        if (reset.ValueKind == JsonValueKind.Null) Assert.Null(actual.ResetsAt);
        else Assert.Equal(reset.GetString(), IsoDate.Format(actual.ResetsAt!.Value));
    }

    private static void AssertExtra(JsonElement exp, ExtraUsage? actual)
    {
        if (exp.ValueKind == JsonValueKind.Null) { Assert.Null(actual); return; }
        Assert.NotNull(actual);
        Assert.Equal(exp.GetProperty("enabled").GetBoolean(), actual!.Enabled);
        Assert.Equal(exp.GetProperty("currency").GetString(), actual.Currency);
        var used = exp.GetProperty("usedMinor");
        Assert.Equal(used.ValueKind == JsonValueKind.Null ? null : used.GetDouble(), actual.UsedMinor);
        var limit = exp.GetProperty("limitMinor");
        Assert.Equal(limit.ValueKind == JsonValueKind.Null ? null : limit.GetDouble(), actual.LimitMinor);
    }
}
