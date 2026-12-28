using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using WorldView.Presentation.Scene.Caching;
using WorldView.Presentation.Scene.Chunking;
using WorldView.Presentation.Scene.Lod;

namespace WorldView.Presentation.Scene.Preparation;

/// <summary>Immutable viewport preparation request captured from the UI frame values.</summary>
public sealed record PreparedViewportRequest(
    double Width,
    double Height,
    double RenderScaling,
    double CameraX,
    double CameraY,
    double Zoom,
    long ViewportGeneration)
{
    public void Validate()
    {
        if (!double.IsFinite(Width) || Width < 0 || !double.IsFinite(Height) || Height < 0)
            throw new ArgumentOutOfRangeException(nameof(Width), "Viewport dimensions must be finite and non-negative.");
        if (!double.IsFinite(RenderScaling) || RenderScaling <= 0)
            throw new ArgumentOutOfRangeException(nameof(RenderScaling), "RenderScaling must be finite and positive.");
        if (!double.IsFinite(CameraX) || !double.IsFinite(CameraY))
            throw new ArgumentOutOfRangeException(nameof(CameraX), "Camera center must be finite.");
        if (!double.IsFinite(Zoom) || Zoom <= 0)
            throw new ArgumentOutOfRangeException(nameof(Zoom), "Zoom must be finite and positive.");
    }
}

public sealed record ChunkPreparationOptions(
    ChunkGridSpec Grid,
    LodPolicy LodPolicy,
    LargeFeaturePolicy LargeFeaturePolicy,
    string StyleRevision,
    int MaxVisibleChunks,
    ISceneCandidateQuery? CandidateQuery = null,
    FragmentCache? FragmentCache = null,
    ChunkSceneCache? ChunkSceneCache = null)
{
    private ISceneCandidateQuery? _defaultQuery;

    public ISceneCandidateQuery Query
    {
        get
        {
            if (CandidateQuery is not null)
                return CandidateQuery;
            var existing = Volatile.Read(ref _defaultQuery);
            if (existing is not null)
                return existing;
            var created = new ChunkGridCandidateQuery(Grid);
            return Interlocked.CompareExchange(ref _defaultQuery, created, null) ?? created;
        }
    }

    public void Validate()
    {
        ArgumentNullException.ThrowIfNull(Grid);
        ArgumentNullException.ThrowIfNull(LodPolicy);
        ArgumentNullException.ThrowIfNull(LargeFeaturePolicy);
        if (string.IsNullOrWhiteSpace(StyleRevision))
            throw new ArgumentException("StyleRevision must be non-empty.", nameof(StyleRevision));
        if (MaxVisibleChunks < 1)
            throw new ArgumentOutOfRangeException(nameof(MaxVisibleChunks));
    }
}

/// <summary>One deterministically ordered source-continuous item in a prepared draw batch.</summary>
public sealed record PreparedDrawItem(
    SceneContentItem Item,
    LodLevel LodLevel,
    string RepresentationVersion);

public sealed record PreparedSceneTiming(double PreparationMilliseconds)
{
    /// <summary>Visible viewport candidate query phase (subset of PreparationMilliseconds).</summary>
    public double CandidateQueryMilliseconds { get; init; }
    /// <summary>Visible chunk build/reuse loop phase (subset of PreparationMilliseconds).</summary>
    public double ChunkBuildMilliseconds { get; init; }
    /// <summary>Large-feature + deduplicated draw batch phase (subset of PreparationMilliseconds).</summary>
    public double DrawBatchMilliseconds { get; init; }
}

public sealed record PreparedSceneDiagnostics(
    int VisibleChunkCount,
    int BuiltChunkCount,
    int ReusedChunkCount,
    int FragmentCount,
    int CachedFragmentHits,
    int BuiltFragmentCount,
    int LargeFeatureCandidateCount,
    int LargeFeatureFragmentCount,
    int DrawItemCount,
    PreparedSceneTiming Timing,
    ChunkCacheDiagnostics Cache);

/// <summary>
/// Immutable prepared frame payload attached to a frame-level <see cref="SceneSnapshot"/>.
/// It references the full immutable source snapshot for provenance/labels/hit testing while
/// carrying only the visible prepared products and deduplicated source-continuous draw batch.
/// </summary>
public sealed class PreparedSceneContent
{
    private readonly ImmutableArray<ChunkSceneProduct> _chunks;
    private readonly ImmutableArray<RenderFragment> _largeFeatureFragments;
    private readonly ImmutableArray<PreparedDrawItem> _drawItems;

    public SceneSnapshot SourceSnapshot { get; }
    public ChunkGridSpec Grid { get; }
    public LodSelection LodSelection { get; }
    public long ViewportGeneration { get; }
    public string StyleRevision { get; }
    /// <summary>Conservative prepared map-space coverage bounds (viewport bounds + AA guard).</summary>
    public SceneBounds VisibleBounds { get; }
    public IReadOnlyList<ChunkSceneProduct> Chunks => _chunks;
    public IReadOnlyList<RenderFragment> LargeFeatureFragments => _largeFeatureFragments;
    public IReadOnlyList<PreparedDrawItem> DrawItems => _drawItems;
    public PreparedSceneDiagnostics Diagnostics { get; }

    internal PreparedSceneContent(
        SceneSnapshot sourceSnapshot,
        ChunkGridSpec grid,
        LodSelection lodSelection,
        long viewportGeneration,
        string styleRevision,
        SceneBounds visibleBounds,
        IEnumerable<ChunkSceneProduct> chunks,
        IEnumerable<RenderFragment> largeFeatureFragments,
        IEnumerable<PreparedDrawItem> drawItems,
        PreparedSceneDiagnostics diagnostics)
    {
        SourceSnapshot = sourceSnapshot ?? throw new ArgumentNullException(nameof(sourceSnapshot));
        Grid = grid ?? throw new ArgumentNullException(nameof(grid));
        LodSelection = lodSelection ?? throw new ArgumentNullException(nameof(lodSelection));
        ViewportGeneration = viewportGeneration;
        StyleRevision = styleRevision ?? throw new ArgumentNullException(nameof(styleRevision));
        VisibleBounds = visibleBounds;
        _chunks = chunks.ToImmutableArray();
        _largeFeatureFragments = largeFeatureFragments.ToImmutableArray();
        _drawItems = drawItems.ToImmutableArray();
        Diagnostics = diagnostics ?? throw new ArgumentNullException(nameof(diagnostics));
    }
}

public sealed record PreparedSceneBuildResult(
    PreparedSceneContent? Content,
    string? FailureCategory,
    string? Diagnostic)
{
    public bool Succeeded => Content is not null;
}

/// <summary>
/// Pure-ish deterministic preparation builder. The only mutable inputs are the explicitly
/// injected bounded caches; source content, grid and policies are immutable.
/// </summary>
public static class PreparedSceneContentBuilder
{
    public const string FailureInvalidViewport = "InvalidViewportQuery";
    public const string FailureVisibleChunkLimit = "VisibleChunkLimitExceeded";
    public const string FailureInvalidPartitionGeometry = "InvalidPartitionGeometry";
    private const int ParallelChunkBuildThreshold = 64;
    private const int ParallelChunkCandidateThreshold = 20_000;

    public static PreparedSceneBuildResult Build(
        SceneSnapshot sourceSnapshot,
        PreparedViewportRequest request,
        ChunkPreparationOptions options,
        LodScaleState? previousLodState = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sourceSnapshot);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        cancellationToken.ThrowIfCancellationRequested();

        if (!TryComputeVisibleBounds(request, out var visibleBounds))
        {
            return new PreparedSceneBuildResult(null, FailureInvalidViewport, "Viewport bounds are not safely representable.");
        }

        LodSelection selection;
        try
        {
            selection = LodSelector.Select(request.Zoom, previousLodState, options.LodPolicy);
        }
        catch (ArgumentException exception)
        {
            return new PreparedSceneBuildResult(null, FailureInvalidViewport, exception.Message);
        }

        ChunkRange visibleRange;
        try
        {
            visibleRange = options.Grid.GetCandidateRange(visibleBounds);
        }
        catch (OverflowException exception)
        {
            return new PreparedSceneBuildResult(null, FailureInvalidPartitionGeometry, exception.Message);
        }

        IReadOnlyList<ChunkAddress> visibleChunks;
        try
        {
            visibleChunks = options.Grid.EnumerateChunks(visibleRange, options.MaxVisibleChunks);
        }
        catch (Exception exception) when (exception is InvalidOperationException or OverflowException or ArgumentException)
        {
            return new PreparedSceneBuildResult(null, FailureVisibleChunkLimit, exception.Message);
        }

        var startedAt = Stopwatch.GetTimestamp();
        var query = options.Query;
        var queryStartedAt = Stopwatch.GetTimestamp();
        IReadOnlyList<SnapshotSpatialIndexEntry> visibleCandidates;
        try
        {
            visibleCandidates = query.Query(sourceSnapshot, visibleBounds);
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or OverflowException)
        {
            return new PreparedSceneBuildResult(null, FailureInvalidViewport, exception.Message);
        }
        var candidateQueryMilliseconds = Stopwatch.GetElapsedTime(queryStartedAt).TotalMilliseconds;
        // A frame whose visible candidate count already exceeds the fragment cache entry cap
        // cannot retain that frame's fragments without certain LRU thrash; bypass the fragment
        // cache for this build instead of paying lookup/eviction cost with zero reuse.
        var effectiveFragmentCache = options.FragmentCache is not null
            && visibleCandidates.Count <= options.FragmentCache.MaxEntries
                ? options.FragmentCache
                : null;
        var chunkCandidatesExcludeLarge = query is ChunkGridCandidateQuery;
        ISceneCandidateQuery chunkQuery = query is ChunkGridCandidateQuery gridQuery
            ? new NonLargeChunkCandidateQuery(gridQuery, options.Grid, options.LargeFeaturePolicy)
            : query;
        if (query is ChunkGridCandidateQuery preparedGridQuery)
            preparedGridQuery.GetOrCreateNonLargeIndex(sourceSnapshot, options.LargeFeaturePolicy);
        var chunkBuildStartedAt = Stopwatch.GetTimestamp();

        // Large frames without fragment-cache entries are independent chunk builds. Prebuild
        // cache misses across cores, then replay the original sequential loop below so chunk-cache
        // LRU order, eviction, hit/miss counters and failure selection stay identical.
        ChunkSceneCacheKey?[]? cacheKeys = null;
        ChunkBuildResult?[]? prebuiltResults = null;
        if (effectiveFragmentCache is null
            && visibleChunks.Count >= ParallelChunkBuildThreshold
            && visibleCandidates.Count >= ParallelChunkCandidateThreshold)
        {
            if (options.ChunkSceneCache is not null)
                cacheKeys = new ChunkSceneCacheKey?[visibleChunks.Count];
            var buildIndexes = new List<int>(visibleChunks.Count);
            for (var index = 0; index < visibleChunks.Count; index++)
            {
                ChunkSceneCacheKey? cacheKey = null;
                if (options.ChunkSceneCache is not null)
                {
                    cacheKey = ChunkSceneCacheKey.Create(
                        sourceSnapshot.ContentIdentity, visibleChunks[index], selection,
                        options.StyleRevision, options.LargeFeaturePolicy.IdentityKey);
                    cacheKeys![index] = cacheKey;
                    if (options.ChunkSceneCache.TryPeek(cacheKey, out _))
                        continue;
                }
                buildIndexes.Add(index);
            }

            if (buildIndexes.Count > 1)
            {
                prebuiltResults = new ChunkBuildResult?[visibleChunks.Count];
                var failures = new Exception?[visibleChunks.Count];
                Parallel.ForEach(
                    buildIndexes,
                    new ParallelOptions
                    {
                        CancellationToken = cancellationToken,
                        MaxDegreeOfParallelism = Math.Min(8, Environment.ProcessorCount),
                    },
                    index =>
                    {
                        try
                        {
                            prebuiltResults[index] = SceneChunkBuilder.BuildChunk(
                                sourceSnapshot, options.Grid, visibleChunks[index], selection, chunkQuery,
                                options.LargeFeaturePolicy, effectiveFragmentCache,
                                largeFeaturesAlreadyFiltered: chunkCandidatesExcludeLarge);
                        }
                        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                        {
                            throw;
                        }
                        catch (Exception exception) when (exception is not OutOfMemoryException)
                        {
                            failures[index] = exception;
                        }
                    });

                for (var index = 0; index < failures.Length; index++)
                {
                    if (failures[index] is not { } failure)
                        continue;
                    if (failure is OverflowException overflow)
                        return new PreparedSceneBuildResult(null, FailureInvalidPartitionGeometry, overflow.Message);
                    ExceptionDispatchInfo.Capture(failure).Throw();
                    throw new InvalidOperationException("Unreachable after ExceptionDispatchInfo.Throw.");
                }
            }
        }

        var chunkProducts = new List<ChunkSceneProduct>(visibleChunks.Count);
        var largeCandidates = new Dictionary<string, SceneContentItem>(StringComparer.Ordinal);
        var totalFragments = 0;
        var cacheFragmentHits = 0;
        var builtFragments = 0;
        var builtChunks = 0;
        var reusedChunks = 0;

        for (var index = 0; index < visibleChunks.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var address = visibleChunks[index];
            var cacheKey = cacheKeys?[index] ?? ChunkSceneCacheKey.Create(
                sourceSnapshot.ContentIdentity, address, selection, options.StyleRevision, options.LargeFeaturePolicy.IdentityKey);
            if (options.ChunkSceneCache is not null && options.ChunkSceneCache.TryGet(cacheKey, out var cachedProduct))
            {
                chunkProducts.Add(cachedProduct);
                reusedChunks++;
                totalFragments += cachedProduct.Fragments.Count;
                continue;
            }

            ChunkBuildResult result;
            try
            {
                result = prebuiltResults?[index] ?? SceneChunkBuilder.BuildChunk(
                    sourceSnapshot, options.Grid, address, selection, chunkQuery,
                    options.LargeFeaturePolicy, effectiveFragmentCache,
                    largeFeaturesAlreadyFiltered: chunkCandidatesExcludeLarge);
            }
            catch (OverflowException exception)
            {
                return new PreparedSceneBuildResult(null, FailureInvalidPartitionGeometry, exception.Message);
            }

            chunkProducts.Add(result.Product);
            builtChunks++;
            totalFragments += result.Product.Fragments.Count;
            cacheFragmentHits += result.CachedFragmentHits;
            builtFragments += result.BuiltFragmentCount;
            if (!chunkCandidatesExcludeLarge)
            {
                foreach (var large in result.LargeFeatureCandidates)
                    largeCandidates[large.ItemId] = large;
            }
            options.ChunkSceneCache?.Set(cacheKey, result.Product);
        }

        var chunkBuildMilliseconds = Stopwatch.GetElapsedTime(chunkBuildStartedAt).TotalMilliseconds;
        var drawBatchStartedAt = Stopwatch.GetTimestamp();
        // Dedicated viewport query for Large Features (deduplicated once per source identity).
        foreach (var entry in visibleCandidates)
        {
            if (options.LargeFeaturePolicy.IsLargeFeature(options.Grid, entry.Item))
                largeCandidates[entry.Item.ItemId] = entry.Item;
        }

        var largeFragments = new List<RenderFragment>();
        foreach (var large in largeCandidates.Values.OrderBy(static item => item.ItemId, StringComparer.Ordinal))
        {
            var fragment = RenderFragmentFactory.CreateViewportScopedLargeFeature(
                options.Grid, visibleBounds, large, selection);
            if (fragment is not null)
                largeFragments.Add(fragment);
        }

        // Source-continuous deduplicated draw batch: exactly the conservative visible source
        // candidates, restored to legacy layer/family source order. Each source item is drawn
        // at most once even if fragments from multiple chunks reference it.
        var drawItems = BuildDrawItems(sourceSnapshot, visibleCandidates, selection);
        var drawBatchMilliseconds = Stopwatch.GetElapsedTime(drawBatchStartedAt).TotalMilliseconds;
        var elapsed = Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds;
        var cacheDiagnostics = BuildCacheDiagnostics(options.FragmentCache, options.ChunkSceneCache);
        var diagnostics = new PreparedSceneDiagnostics(
            visibleChunks.Count,
            builtChunks,
            reusedChunks,
            totalFragments,
            cacheFragmentHits,
            builtFragments,
            largeCandidates.Count,
            largeFragments.Count,
            drawItems.Length,
            new PreparedSceneTiming(elapsed)
            {
                CandidateQueryMilliseconds = candidateQueryMilliseconds,
                ChunkBuildMilliseconds = chunkBuildMilliseconds,
                DrawBatchMilliseconds = drawBatchMilliseconds,
            },
            cacheDiagnostics);

        var content = new PreparedSceneContent(
            sourceSnapshot,
            options.Grid,
            selection,
            request.ViewportGeneration,
            options.StyleRevision,
            visibleBounds,
            chunkProducts,
            largeFragments,
            drawItems,
            diagnostics);
        return new PreparedSceneBuildResult(content, null, null);
    }

    public static bool TryComputeVisibleBounds(PreparedViewportRequest request, out SceneBounds bounds)
    {
        bounds = SceneBounds.Empty;
        try
        {
            request.Validate();
            var halfWidthMap = (request.Width / 2d) / request.Zoom;
            var halfHeightMap = (request.Height / 2d) / request.Zoom;
            var minX = request.CameraX - halfWidthMap;
            var maxX = request.CameraX + halfWidthMap;
            var minY = request.CameraY - halfHeightMap;
            var maxY = request.CameraY + halfHeightMap;
            if (!double.IsFinite(minX) || !double.IsFinite(maxX) || !double.IsFinite(minY) || !double.IsFinite(maxY))
                return false;
            var devicePixelsPerMapUnit = request.Zoom * request.RenderScaling;
            if (!double.IsFinite(devicePixelsPerMapUnit) || devicePixelsPerMapUnit <= 0)
                return false;
            var antialiasGuard = 1d / devicePixelsPerMapUnit;
            if (!double.IsFinite(antialiasGuard) || antialiasGuard < 0)
                return false;
            bounds = SceneBounds.FromCorners(minX, minY, maxX, maxY).Expand(antialiasGuard);
            return double.IsFinite(bounds.MinX) && double.IsFinite(bounds.MinY)
                && double.IsFinite(bounds.MaxX) && double.IsFinite(bounds.MaxY);
        }
        catch (Exception exception) when (exception is ArgumentException or ArgumentOutOfRangeException or OverflowException)
        {
            return false;
        }
    }

    private static ImmutableArray<PreparedDrawItem> BuildDrawItems(
        SceneSnapshot sourceSnapshot,
        IReadOnlyList<SnapshotSpatialIndexEntry> visibleCandidates,
        LodSelection selection)
    {
        // ISceneCandidateQuery contract: unique items. Resolve each item's source rank once and
        // sort integer keys, instead of hashing/deduplicating and doing two dictionary lookups
        // per comparison (which dominated 500k-object low-zoom frames).
        var count = visibleCandidates.Count;
        if (count == 0)
            return ImmutableArray<PreparedDrawItem>.Empty;
        var ranks = new int[count];
        var items = new PreparedDrawItem[count];
        for (var index = 0; index < count; index++)
        {
            var entry = visibleCandidates[index];
            ranks[index] = sourceSnapshot.GetSourceOrder(entry.Item);
            items[index] = new PreparedDrawItem(entry.Item, selection.Level, selection.RepresentationVersion);
        }

        Array.Sort(ranks, items);
        return ImmutableArray.Create(items);
    }

    private static ChunkCacheDiagnostics BuildCacheDiagnostics(FragmentCache? fragmentCache, ChunkSceneCache? chunkCache)
        => new(
            fragmentCache?.Hits ?? 0,
            fragmentCache?.Misses ?? 0,
            fragmentCache?.Evictions ?? 0,
            fragmentCache?.Count ?? 0,
            fragmentCache?.RetainedBytes ?? 0,
            chunkCache?.Hits ?? 0,
            chunkCache?.Misses ?? 0,
            chunkCache?.Evictions ?? 0,
            chunkCache?.Count ?? 0,
            chunkCache?.RetainedBytes ?? 0);
}