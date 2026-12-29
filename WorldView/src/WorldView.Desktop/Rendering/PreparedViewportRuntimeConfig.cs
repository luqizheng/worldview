using System;
using System.Globalization;
using WorldView.Presentation.Scene.Caching;
using WorldView.Presentation.Scene.Chunking;
using WorldView.Presentation.Scene.Lod;
using WorldView.Presentation.Scene.Preparation;

namespace WorldView.Desktop.Rendering;

/// <summary>
/// Candidate runtime configuration for PRA-05 Prepared presentation. Values are the measured
/// benchmark candidate (512 grid, span&gt;4 Large Feature, identity full-detail, 4096 entries /
/// 128 MiB caches) and are injectable per binding; they are not frozen production defaults
/// until the parameter decision record is accepted.
/// </summary>
public sealed record PreparedViewportRuntimeConfig(
    double ChunkWidth,
    double ChunkHeight,
    int LargeFeatureSpanThreshold,
    string StyleRevision,
    int MaxVisibleChunks,
    int CacheMaxEntries,
    long CacheMaxLogicalBytes,
    TimeSpan Debounce,
    OverviewVisibleSetPolicy? OverviewVisibleSetPolicy = null)
{
    internal static PreparedViewportRuntimeConfig BenchmarkCandidate { get; } = new(
        ChunkWidth: 512,
        ChunkHeight: 512,
        LargeFeatureSpanThreshold: 4,
        StyleRevision: "pra05-benchmark-style-v1",
        MaxVisibleChunks: 4096,
        CacheMaxEntries: 4096,
        CacheMaxLogicalBytes: 128L * 1024 * 1024,
        Debounce: TimeSpan.FromMilliseconds(75));

    internal const string OverviewVisibleSetPolicyVersion = "pra05-overview-visible-set-v1";
    internal const int RecommendedOverviewVisibleSetBudget = 50_000;

    internal static OverviewVisibleSetPolicy? ParseVisibleSetBudget(string? rawBudget)
    {
        if (string.IsNullOrWhiteSpace(rawBudget))
            return null;
        if (!int.TryParse(rawBudget.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var budget)
            || budget < 1)
        {
            return null;
        }

        return new OverviewVisibleSetPolicy(OverviewVisibleSetPolicyVersion, budget);
    }

    internal ChunkPreparationOptions CreateOptions(Guid mapSpaceId)
        => new(
            new ChunkGridSpec(
                mapSpaceId,
                "pra05-benchmark-grid",
                1,
                0,
                0,
                ChunkWidth,
                ChunkHeight),
            LodPolicy.FullDetailIdentity(),
            new LargeFeaturePolicy(LargeFeatureSpanThreshold),
            StyleRevision,
            MaxVisibleChunks,
            CandidateQuery: null,
            FragmentCache: new FragmentCache(CacheMaxEntries, CacheMaxLogicalBytes),
            ChunkSceneCache: new ChunkSceneCache(CacheMaxEntries, CacheMaxLogicalBytes),
            OverviewVisibleSetPolicy: OverviewVisibleSetPolicy);
}