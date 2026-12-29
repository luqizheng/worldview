using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using WorldView.Presentation.Scene.Caching;
using WorldView.Presentation.Scene.Lod;

namespace WorldView.Presentation.Scene.Chunking;

/// <summary>Configurable Large Feature classification policy; no numeric default is frozen.</summary>
public sealed class LargeFeaturePolicy
{
    /// <summary>Maximum intersecting chunk count before a feature takes the dedicated path; null disables classification.</summary>
    public int? ChunkSpanThreshold { get; }

    public LargeFeaturePolicy(int chunkSpanThreshold)
    {
        if (chunkSpanThreshold < 1)
            throw new ArgumentOutOfRangeException(nameof(chunkSpanThreshold));
        ChunkSpanThreshold = chunkSpanThreshold;
    }

    private LargeFeaturePolicy()
    {
        ChunkSpanThreshold = null;
    }

    public static LargeFeaturePolicy Disabled { get; } = new();

    public bool IsLargeFeature(ChunkGridSpec grid, SceneBounds renderBounds)
        => IsLargeFeature(grid, renderBounds, isPoint: false);

    public bool IsLargeFeature(ChunkGridSpec grid, SceneContentItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return IsLargeFeature(grid, item.RenderBounds, item is ScenePointItem);
    }

    private bool IsLargeFeature(ChunkGridSpec grid, SceneBounds renderBounds, bool isPoint)
    {
        if (isPoint || ChunkSpanThreshold is not { } threshold || !grid.TryGetCandidateRange(renderBounds, out var range))
            return false;
        return range.SpanExceeds(threshold);
    }

    internal bool IsLargeFeatureRange(ChunkRange range)
        => ChunkSpanThreshold is { } threshold && range.SpanExceeds(threshold);

    public string IdentityKey => ChunkSpanThreshold is { } threshold
        ? $"threshold:{threshold.ToString(System.Globalization.CultureInfo.InvariantCulture)}"
        : "disabled";
}

/// <summary>Immutable cached product for one chunk under one LOD/representation/style key.</summary>
public sealed class ChunkSceneProduct
{
    private readonly ImmutableArray<RenderFragment> _fragments;

    public ChunkAddress Address { get; }
    public SceneBounds CellBounds { get; }
    public IReadOnlyList<RenderFragment> Fragments => _fragments;
    public LodSelection LodSelection { get; }
    public string LargeFeaturePolicyKey { get; }
    public string VisibleSetPolicyKey { get; }
    public long LogicalBytes { get; }

    public ChunkSceneProduct(
        ChunkAddress address,
        SceneBounds cellBounds,
        IEnumerable<RenderFragment> fragments,
        LodSelection lodSelection,
        string largeFeaturePolicyKey,
        string visibleSetPolicyKey = "identity")
    {
        Address = address;
        CellBounds = cellBounds;
        ArgumentNullException.ThrowIfNull(fragments);
        LodSelection = lodSelection ?? throw new ArgumentNullException(nameof(lodSelection));
        LargeFeaturePolicyKey = string.IsNullOrWhiteSpace(largeFeaturePolicyKey)
            ? throw new ArgumentException("Large feature policy key must be non-empty.", nameof(largeFeaturePolicyKey))
            : largeFeaturePolicyKey;
        VisibleSetPolicyKey = string.IsNullOrWhiteSpace(visibleSetPolicyKey)
            ? throw new ArgumentException("Visible set policy key must be non-empty.", nameof(visibleSetPolicyKey))
            : visibleSetPolicyKey;
        _fragments = fragments.ToImmutableArray();
        long bytes = 128;
        foreach (var fragment in _fragments)
        {
            ArgumentNullException.ThrowIfNull(fragment);
            bytes += FragmentCache.EstimateSize(fragment);
        }
        LogicalBytes = bytes;
    }
}

public sealed record ChunkBuildResult(
    ChunkSceneProduct Product,
    IReadOnlyList<SceneContentItem> LargeFeatureCandidates,
    int CachedFragmentHits,
    int BuiltFragmentCount);

/// <summary>Builds deterministic per-chunk products using the interim candidate query boundary.</summary>
public static class SceneChunkBuilder
{
    public static ChunkBuildResult BuildChunk(
        SceneSnapshot sourceSnapshot,
        ChunkGridSpec grid,
        ChunkAddress address,
        LodSelection lodSelection,
        ISceneCandidateQuery candidateQuery,
        LargeFeaturePolicy largeFeaturePolicy,
        FragmentCache? fragmentCache = null,
        bool largeFeaturesAlreadyFiltered = false,
        string visibleSetPolicyKey = "identity")
    {
        ArgumentNullException.ThrowIfNull(sourceSnapshot);
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(candidateQuery);
        ArgumentNullException.ThrowIfNull(largeFeaturePolicy);
        var cellBounds = grid.CellBounds(address);
        var candidates = candidateQuery.Query(sourceSnapshot, cellBounds);
        var fragments = new List<RenderFragment>(candidates.Count);
        List<SceneContentItem>? largeFeatures = null;
        HashSet<string>? largeIds = null;
        var cachedHits = 0;
        var built = 0;

        foreach (var entry in candidates)
        {
            var item = entry.Item;
            if (!largeFeaturesAlreadyFiltered && largeFeaturePolicy.IsLargeFeature(grid, item))
            {
                largeIds ??= new HashSet<string>(StringComparer.Ordinal);
                largeFeatures ??= new List<SceneContentItem>();
                if (largeIds.Add(item.ItemId))
                    largeFeatures.Add(item);
                continue;
            }

            if (fragmentCache is not null)
            {
                var cacheKey = FragmentCacheKey.Create(item, address, lodSelection);
                if (fragmentCache.TryGet(cacheKey, out var cached))
                {
                    fragments.Add(cached);
                    cachedHits++;
                    continue;
                }

                var cachedFragment = RenderFragmentFactory.CreateForChunk(grid, address, item, lodSelection);
                if (cachedFragment is null)
                    continue;
                fragments.Add(cachedFragment);
                built++;
                fragmentCache.Set(cacheKey, cachedFragment);
                continue;
            }

            var fragment = RenderFragmentFactory.CreateForChunk(grid, address, item, lodSelection);
            if (fragment is null)
                continue;
            fragments.Add(fragment);
            built++;
        }

        var product = new ChunkSceneProduct(address, cellBounds, fragments, lodSelection, largeFeaturePolicy.IdentityKey, visibleSetPolicyKey);
        return new ChunkBuildResult(
            product,
            largeFeatures ?? (IReadOnlyList<SceneContentItem>)Array.Empty<SceneContentItem>(),
            cachedHits,
            built);
    }
}