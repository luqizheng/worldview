using WorldView.Desktop.Rendering;
using Xunit;

namespace WorldView.Desktop.Tests.Rendering;

public sealed class PreparedViewportRuntimeConfigTests
{
    [Fact]
    public void RuntimeConfig_VisibleSetBudget_IsOptInAndParsedDefensively()
    {
        Assert.Null(PreparedViewportRuntimeConfig.BenchmarkCandidate.OverviewVisibleSetPolicy);
        Assert.Null(PreparedViewportRuntimeConfig.ParseVisibleSetBudget(null));
        Assert.Null(PreparedViewportRuntimeConfig.ParseVisibleSetBudget(" "));
        Assert.Null(PreparedViewportRuntimeConfig.ParseVisibleSetBudget("abc"));
        Assert.Null(PreparedViewportRuntimeConfig.ParseVisibleSetBudget("0"));
        Assert.Null(PreparedViewportRuntimeConfig.ParseVisibleSetBudget("-5"));

        var parsed = PreparedViewportRuntimeConfig.ParseVisibleSetBudget(" 50000 ");
        Assert.NotNull(parsed);
        Assert.Equal(PreparedViewportRuntimeConfig.OverviewVisibleSetPolicyVersion, parsed!.PolicyVersion);
        Assert.Equal(PreparedViewportRuntimeConfig.RecommendedOverviewVisibleSetBudget, parsed.MaxDrawItems);
    }
}