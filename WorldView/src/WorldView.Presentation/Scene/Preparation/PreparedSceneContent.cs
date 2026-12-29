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
using WorldView.Presentation.Text;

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

/// <summary>
/// Candidate opt-in low-zoom visible-set budget policy. It only applies when the viewport's
/// eligible candidate count exceeds <see cref="MaxDrawItems"/>; null (identity) keeps the
/// full-detail identity path unchanged. Numeric budget values are not frozen production
/// defaults until measured and accepted by a parameter decision record.
/// </summary>
public sealed record OverviewVisibleSetPolicy
{
    /// <summary>
    /// Fraction of the draw-item budget reserved for objects that carry a label candidate.
    /// The selection keeps up to this quota so low-zoom budgets do not drop every label in
    /// label-bearing point-heavy scenes; remaining slots follow the normal non-point/extent order.
    /// </summary>
    public const double ReservedLabelBudgetFraction = 0.10;

    public string PolicyVersion { get; }
    public int MaxDrawItems { get; }

    public OverviewVisibleSetPolicy(string policyVersion, int maxDrawItems)
    {
        if (string.IsNullOrWhiteSpace(policyVersion))
            throw new ArgumentException("Overview visible-set policy version must be non-empty.", nameof(policyVersion));
        if (maxDrawItems < 1)
            throw new ArgumentOutOfRangeException(nameof(maxDrawItems), "MaxDrawItems must be positive.");
        PolicyVersion = policyVersion;
        MaxDrawItems = maxDrawItems;
    }

    public string IdentityKey
        => $"{PolicyVersion}:max={MaxDrawItems.ToString(System.Globalization.CultureInfo.InvariantCulture)}"
            + $":labelReserve={ReservedLabelBudgetFraction.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}";
}

public sealed record ChunkPreparationOptions(
    ChunkGridSpec Grid,
    LodPolicy LodPolicy,
    LargeFeaturePolicy LargeFeaturePolicy,
    string StyleRevision,
    int MaxVisibleChunks,
    ISceneCandidateQuery? CandidateQuery = null,
    FragmentCache? FragmentCache = null,
    ChunkSceneCache? ChunkSceneCache = null,
    OverviewVisibleSetPolicy? OverviewVisibleSetPolicy = null)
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
    ChunkCacheDiagnostics Cache)
{
    /// <summary>"identity" or the active overview visible-set policy identity key.</summary>
    public string VisibleSetPolicyKey { get; init; } = "identity";
    public int VisibleSetCandidateCount { get; init; }
    public int VisibleSetSelectedCount { get; init; }
    public int VisibleSetSuppressedCount { get; init; }
    public double VisibleSetSelectionMilliseconds { get; init; }
}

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

    /// <summary>
    /// When an overview visible-set budget actually suppressed candidates, labels drawn for
    /// this frame are restricted to the selected draw items' source objects; null preserves
    /// the global PRA-04 label semantics (identity / under-budget frames).
    /// </summary>
    public IReadOnlySet<Guid>? VisibleLabelSourceIds { get; }

    /// <summary>Deterministic cache discriminator for the frame's visible label filter.</summary>
    public string VisibleLabelFilterIdentity { get; }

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

        if (diagnostics.VisibleSetSuppressedCount > 0)
        {
            var sourceIds = new HashSet<Guid>();
            foreach (var drawItem in _drawItems)
                sourceIds.Add(drawItem.Item.Source.ObjectIdentityId);
            VisibleLabelSourceIds = ImmutableHashSet.CreateRange(sourceIds);
            var canonicalIds = string.Join(
                "\n",
                sourceIds
                    .Select(static id => id.ToString("D"))
                    .OrderBy(static id => id, StringComparer.Ordinal));
            VisibleLabelFilterIdentity = ShapingCanonical.Sha256Hex(
                "pra05.visible-labels.v1\n" + diagnostics.VisibleSetPolicyKey + "\n" + canonicalIds);
        }
        else
        {
            VisibleLabelSourceIds = null;
            VisibleLabelFilterIdentity = "global";
        }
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
            visibleCandidates = query is ChunkGridCandidateQuery gridCandidateQuery
                ? options.OverviewVisibleSetPolicy is null
                    ? gridCandidateQuery.QueryWithLargeFeaturesForPolicy(
                        sourceSnapshot, visibleBounds, options.LargeFeaturePolicy)
                    : gridCandidateQuery.QueryLinearOrAll(sourceSnapshot, visibleBounds)
                : query.Query(sourceSnapshot, visibleBounds);
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or OverflowException)
        {
            return new PreparedSceneBuildResult(null, FailureInvalidViewport, exception.Message);
        }
        var candidateQueryMilliseconds = Stopwatch.GetElapsedTime(queryStartedAt).TotalMilliseconds;
        var selectedCandidates = ApplyOverviewVisibleSet(
            sourceSnapshot.Labels.Candidates,
            visibleCandidates,
            options.OverviewVisibleSetPolicy,
            out var visibleSetSelectionMilliseconds);
        var visibleSetPolicyKey = options.OverviewVisibleSetPolicy?.IdentityKey ?? "identity";
        // A frame whose built candidate count already exceeds the fragment cache entry cap
        // cannot retain that frame's fragments without certain LRU thrash; bypass the fragment
        // cache for this build instead of paying lookup/eviction cost with zero reuse.
        var effectiveFragmentCache = options.FragmentCache is not null
            && selectedCandidates.Count <= options.FragmentCache.MaxEntries
                ? options.FragmentCache
                : null;
        var chunkCandidatesExcludeLarge = query is ChunkGridCandidateQuery;
        ISceneCandidateQuery chunkQuery;
        if (query is ChunkGridCandidateQuery gridQuery)
        {
            if (ReferenceEquals(selectedCandidates, visibleCandidates)
                && options.OverviewVisibleSetPolicy is null)
            {
                chunkQuery = new NonLargeChunkCandidateQuery(gridQuery, options.Grid, options.LargeFeaturePolicy);
                gridQuery.GetOrCreateNonLargeIndex(sourceSnapshot, options.LargeFeaturePolicy);
            }
            else
            {
                // Visible-set frames build chunk candidates from the selected subset only, even
                // when the candidate count is under budget (scene-visible == identity). This
                // avoids building the full-snapshot non-Large grid index for a zoomed-in frame
                // that needs only a small subset; the visible-set candidate query itself already
                // used the linear/all path.
                chunkQuery = ChunkGridCandidateQuery.CreateSelectedNonLargeQuery(
                    selectedCandidates, options.Grid, options.LargeFeaturePolicy);
            }
        }
        else
        {
            chunkQuery = query;
            if (!ReferenceEquals(selectedCandidates, visibleCandidates))
                chunkQuery = new SelectedCandidateQuery(chunkQuery, selectedCandidates);
        }
        var chunkBuildStartedAt = Stopwatch.GetTimestamp();

        // Large frames without fragment-cache entries are independent chunk builds. Prebuild
        // cache misses across cores, then replay the original sequential loop below so chunk-cache
        // LRU order, eviction, hit/miss counters and failure selection stay identical.
        ChunkSceneCacheKey?[]? cacheKeys = null;
        ChunkBuildResult?[]? prebuiltResults = null;
        if (effectiveFragmentCache is null
            && visibleChunks.Count >= ParallelChunkBuildThreshold
            && selectedCandidates.Count >= ParallelChunkCandidateThreshold)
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
                        options.StyleRevision, options.LargeFeaturePolicy.IdentityKey, visibleSetPolicyKey);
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
                                largeFeaturesAlreadyFiltered: chunkCandidatesExcludeLarge,
                                visibleSetPolicyKey: visibleSetPolicyKey);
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
                sourceSnapshot.ContentIdentity, address, selection, options.StyleRevision,
                options.LargeFeaturePolicy.IdentityKey, visibleSetPolicyKey);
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
                    largeFeaturesAlreadyFiltered: chunkCandidatesExcludeLarge,
                    visibleSetPolicyKey: visibleSetPolicyKey);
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
        foreach (var entry in selectedCandidates)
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
        var drawItems = BuildDrawItems(sourceSnapshot, selectedCandidates, selection);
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
            cacheDiagnostics)
        {
            VisibleSetPolicyKey = visibleSetPolicyKey,
            VisibleSetCandidateCount = visibleCandidates.Count,
            VisibleSetSelectedCount = selectedCandidates.Count,
            VisibleSetSuppressedCount = visibleCandidates.Count - selectedCandidates.Count,
            VisibleSetSelectionMilliseconds = visibleSetSelectionMilliseconds,
        };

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

    private readonly struct VisibleSetSelectionKey : IComparable<VisibleSetSelectionKey>
    {
        public readonly bool IsPoint;
        public readonly double Extent;
        public readonly int OrdinalIndex;
        public readonly bool IsLabeled;

        public VisibleSetSelectionKey(bool isPoint, double extent, int ordinalIndex, bool isLabeled)
        {
            IsPoint = isPoint;
            Extent = extent;
            OrdinalIndex = ordinalIndex;
            IsLabeled = isLabeled;
        }

        public int CompareTo(VisibleSetSelectionKey other)
        {
            if (IsPoint != other.IsPoint)
                return IsPoint ? 1 : -1;
            if (!IsPoint)
            {
                var extentOrder = other.Extent.CompareTo(Extent);
                if (extentOrder != 0)
                    return extentOrder;
            }
            return OrdinalIndex.CompareTo(other.OrdinalIndex);
        }
    }

    private static IReadOnlyList<SnapshotSpatialIndexEntry> ApplyOverviewVisibleSet(
        IReadOnlyList<LabelCandidate> labelCandidates,
        IReadOnlyList<SnapshotSpatialIndexEntry> visibleCandidates,
        OverviewVisibleSetPolicy? policy,
        out double selectionMilliseconds)
    {
        selectionMilliseconds = 0;
        if (policy is null || visibleCandidates.Count <= policy.MaxDrawItems)
            return visibleCandidates;

        var startedAt = Stopwatch.GetTimestamp();
        var count = visibleCandidates.Count;
        HashSet<Guid>? labelSourceIds = null;
        if (labelCandidates.Count > 0)
        {
            labelSourceIds = new HashSet<Guid>(labelCandidates.Count);
            for (var index = 0; index < labelCandidates.Count; index++)
                labelSourceIds.Add(labelCandidates[index].SourceId);
        }

        var keys = new VisibleSetSelectionKey[count];
        List<VisibleSetSelectionKey>? labeledKeys = labelSourceIds is null ? null : new List<VisibleSetSelectionKey>();
        for (var index = 0; index < count; index++)
        {
            var entry = visibleCandidates[index];
            var isPoint = entry.Item is ScenePointItem;
            var extent = 0d;
            if (!isPoint)
            {
                var bounds = entry.RenderBounds;
                extent = Math.Max(bounds.MaxX - bounds.MinX, bounds.MaxY - bounds.MinY);
            }
            var isLabeled = labelSourceIds is not null
                && labelSourceIds.Contains(entry.Item.Source.ObjectIdentityId);
            var key = new VisibleSetSelectionKey(isPoint, extent, index, isLabeled);
            keys[index] = key;
            if (isLabeled)
                labeledKeys!.Add(key);
        }

        var budget = policy.MaxDrawItems;
        var labelQuota = Math.Min(
            budget,
            Math.Max(1, (int)(budget * OverviewVisibleSetPolicy.ReservedLabelBudgetFraction)));
        var chosen = new int[budget];
        var chosenFlags = new bool[count];
        var chosenCount = 0;

        // First pass: keep a bounded share of labeled objects (label-bearing points included).
        if (labeledKeys is { Count: > 0 })
        {
            var quota = Math.Min(labelQuota, labeledKeys.Count);
            SelectTopK(labeledKeys, quota);
            for (var index = 0; index < quota; index++)
            {
                var ordinal = labeledKeys[index].OrdinalIndex;
                chosen[chosenCount++] = ordinal;
                chosenFlags[ordinal] = true;
            }
        }

        // Second pass: fill remaining slots in the normal non-point/extent/ordinal order.
        var remaining = budget - chosenCount;
        if (remaining > 0)
        {
            var unselectedCount = 0;
            for (var index = 0; index < count; index++)
            {
                if (!chosenFlags[keys[index].OrdinalIndex])
                    keys[unselectedCount++] = keys[index];
            }
            SelectTopK(keys, remaining, unselectedCount);
            for (var index = 0; index < remaining; index++)
            {
                var ordinal = keys[index].OrdinalIndex;
                chosen[chosenCount++] = ordinal;
                chosenFlags[ordinal] = true;
            }
        }
        Array.Sort(chosen);

        var selected = new List<SnapshotSpatialIndexEntry>(chosen.Length);
        for (var index = 0; index < chosen.Length; index++)
            selected.Add(visibleCandidates[chosen[index]]);
        selectionMilliseconds = Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds;
        return selected;
    }

    /// <summary>
    /// Deterministic in-place partial selection: after return, keys[0..k) are the k smallest
    /// keys and keys[0..count) remain a permutation of the input. Avoids sorting all visible
    /// candidates when the budget is only a small fraction of a 500k-feature viewport.
    /// </summary>
    private static void SelectTopK(List<VisibleSetSelectionKey> keys, int k)
    {
        if (k <= 0 || k >= keys.Count)
            return;
        var array = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(keys);
        SelectTopK(array, k, array.Length);
    }

    private static void SelectTopK(Span<VisibleSetSelectionKey> keys, int k, int count)
    {
        if (k <= 0)
            return;
        if (k == 1)
        {
            var minIndex = 0;
            for (var index = 1; index < count; index++)
            {
                if (keys[index].CompareTo(keys[minIndex]) < 0)
                    minIndex = index;
            }
            Swap(keys, 0, minIndex);
            return;
        }
        if (k >= count)
        {
            keys.Slice(0, count).Sort();
            return;
        }

        var left = 0;
        var right = count - 1;
        var depth = 0;
        var maxDepth = 2 * (System.Numerics.BitOperations.Log2((uint)Math.Max(1, count)) + 1);
        while (left < right)
        {
            if (right - left < 32)
            {
                keys.Slice(left, right - left + 1).Sort();
                return;
            }
            if (depth++ > maxDepth)
            {
                keys.Slice(left, right - left + 1).Sort();
                return;
            }

            var middle = left + ((right - left) >> 1);
            var pivotIndex = MedianOfThree(keys, left, middle, right);
            var pivot = keys[pivotIndex];
            Swap(keys, pivotIndex, right);
            var store = left;
            for (var index = left; index < right; index++)
            {
                if (keys[index].CompareTo(pivot) < 0)
                    Swap(keys, index, store++);
            }
            Swap(keys, store, right);

            var lessCount = store - left;
            if (k <= lessCount)
            {
                right = store - 1;
            }
            else if (k == lessCount + 1)
            {
                return;
            }
            else
            {
                k -= lessCount + 1;
                left = store + 1;
            }
        }
    }

    private static int MedianOfThree(Span<VisibleSetSelectionKey> keys, int left, int middle, int right)
    {
        if (keys[middle].CompareTo(keys[left]) < 0)
            Swap(keys, left, middle);
        if (keys[right].CompareTo(keys[left]) < 0)
            Swap(keys, left, right);
        if (keys[right].CompareTo(keys[middle]) < 0)
            Swap(keys, middle, right);
        return middle;
    }

    private static void Swap(Span<VisibleSetSelectionKey> keys, int a, int b)
    {
        if (a == b)
            return;
        var temporary = keys[a];
        keys[a] = keys[b];
        keys[b] = temporary;
    }

    private sealed class SelectedCandidateQuery : ISceneCandidateQuery
    {
        private readonly ISceneCandidateQuery _inner;
        private readonly HashSet<SnapshotSpatialIndexEntry> _selected;

        public SelectedCandidateQuery(
            ISceneCandidateQuery inner,
            IReadOnlyList<SnapshotSpatialIndexEntry> selected)
        {
            _inner = inner;
            _selected = new HashSet<SnapshotSpatialIndexEntry>(
                selected, System.Collections.Generic.ReferenceEqualityComparer.Instance);
        }

        public IReadOnlyList<SnapshotSpatialIndexEntry> Query(SceneSnapshot sourceSnapshot, SceneBounds queryBounds)
            => Filter(_inner.Query(sourceSnapshot, queryBounds));

        public IReadOnlyList<SnapshotSpatialIndexEntry> QueryAll(SceneSnapshot sourceSnapshot)
            => Filter(_inner.QueryAll(sourceSnapshot));

        private IReadOnlyList<SnapshotSpatialIndexEntry> Filter(IReadOnlyList<SnapshotSpatialIndexEntry> entries)
        {
            List<SnapshotSpatialIndexEntry>? filtered = null;
            for (var index = 0; index < entries.Count; index++)
            {
                var entry = entries[index];
                if (!_selected.Contains(entry))
                    continue;
                filtered ??= new List<SnapshotSpatialIndexEntry>(entries.Count);
                filtered.Add(entry);
            }
            return filtered ?? (IReadOnlyList<SnapshotSpatialIndexEntry>)Array.Empty<SnapshotSpatialIndexEntry>();
        }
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