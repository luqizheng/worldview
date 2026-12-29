using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Threading;
using WorldView.Presentation.Scene;

namespace WorldView.Presentation.Scene.Chunking;

/// <summary>
/// Chunk-grid-aligned broad-phase candidate query (P05 follow-up follow-up). It replaces
/// repeated linear scans of <see cref="SnapshotSpatialIndex"/> for prepared chunk preparation:
/// each source snapshot gets one immutable grid-bucket index (built lazily, reused across
/// viewport frames and chunk queries), while results keep the exact <see cref="SnapshotSpatialIndex"/>
/// contract: eligible MapGeometry entries only, conservative RenderBounds overlap, stable
/// ItemId ordinal ordering, no duplicates.
/// </summary>
public sealed class ChunkGridCandidateQuery : ISceneCandidateQuery
{
    private readonly ChunkGridSpec _grid;
    private readonly ConditionalWeakTable<SceneSnapshot, GridCellIndex> _indexes = new();
    private readonly ConditionalWeakTable<SceneSnapshot, ConcurrentDictionary<LargeFeaturePolicy, Lazy<GridCellIndex>>> _nonLargeIndexes = new();
    private int _indexBuildCount;

    public ChunkGridCandidateQuery(ChunkGridSpec grid)
    {
        _grid = grid ?? throw new ArgumentNullException(nameof(grid));
    }

    /// <summary>Diagnostic count: how many per-snapshot grid indexes this query has built.</summary>
    public int IndexBuildCount => Volatile.Read(ref _indexBuildCount);

    public IReadOnlyList<SnapshotSpatialIndexEntry> Query(SceneSnapshot sourceSnapshot, SceneBounds queryBounds)
    {
        ArgumentNullException.ThrowIfNull(sourceSnapshot);
        if (queryBounds.IsEmpty)
            return Array.Empty<SnapshotSpatialIndexEntry>();
        // A viewport that fully contains all indexed geometry can skip building the grid index
        // entirely; every eligible entry's RenderBounds overlaps and ordinal order is preserved.
        var allGeometryBounds = sourceSnapshot.SpatialIndex.GeometryBounds;
        if (allGeometryBounds.HasContent
            && queryBounds.MinX <= allGeometryBounds.MinX
            && queryBounds.MaxX >= allGeometryBounds.MaxX
            && queryBounds.MinY <= allGeometryBounds.MinY
            && queryBounds.MaxY >= allGeometryBounds.MaxY)
            return sourceSnapshot.SpatialIndex.QueryAll(sourceSnapshot);
        if (!_grid.TryGetCandidateRange(queryBounds, out var range))
            return sourceSnapshot.SpatialIndex.Query(sourceSnapshot, queryBounds);
        if (TryGetRangeCount(range, out var count) && count > 65_536)
            return sourceSnapshot.SpatialIndex.Query(sourceSnapshot, queryBounds);

        var index = _indexes.GetValue(sourceSnapshot, snapshot =>
        {
            Interlocked.Increment(ref _indexBuildCount);
            return GridCellIndex.Build(snapshot, _grid);
        });
        return index.Query(queryBounds, range);
    }

    /// <summary>
    /// Prepared chunk-building query: identical to <see cref="Query"/> except Large Feature
    /// sources are omitted and never indexed into ordinary chunk cells. This keeps per-chunk
    /// candidate sets proportional to the small features that actually produce fragments instead
    /// of repeating map-spanning Large Features in every cell. Results retain eligibility,
    /// conservative bounds overlap, stable ordinal order and no duplicates.
    /// </summary>
    internal IReadOnlyList<SnapshotSpatialIndexEntry> QueryNonLarge(
        SceneSnapshot sourceSnapshot,
        SceneBounds queryBounds,
        LargeFeaturePolicy largeFeaturePolicy)
    {
        ArgumentNullException.ThrowIfNull(sourceSnapshot);
        ArgumentNullException.ThrowIfNull(largeFeaturePolicy);
        if (queryBounds.IsEmpty)
            return Array.Empty<SnapshotSpatialIndexEntry>();
        if (!_grid.TryGetCandidateRange(queryBounds, out var range))
        {
            return FilterNonLarge(
                sourceSnapshot.SpatialIndex.Query(sourceSnapshot, queryBounds),
                largeFeaturePolicy);
        }
        if (TryGetRangeCount(range, out var count) && count > 65_536)
        {
            return FilterNonLarge(
                sourceSnapshot.SpatialIndex.Query(sourceSnapshot, queryBounds),
                largeFeaturePolicy);
        }

        var index = GetOrCreateNonLargeIndex(sourceSnapshot, largeFeaturePolicy);
        return index.Query(queryBounds, range);
    }

    /// <summary>
    /// Single-shot candidate query for visible-set preparation: uses the linear source index
    /// (or QueryAll for full-map coverage) instead of building a grid index that selected-subset
    /// chunk preparation will not use.
    /// </summary>
    internal IReadOnlyList<SnapshotSpatialIndexEntry> QueryLinearOrAll(
        SceneSnapshot sourceSnapshot,
        SceneBounds queryBounds)
    {
        ArgumentNullException.ThrowIfNull(sourceSnapshot);
        if (queryBounds.IsEmpty)
            return Array.Empty<SnapshotSpatialIndexEntry>();
        var allGeometryBounds = sourceSnapshot.SpatialIndex.GeometryBounds;
        if (allGeometryBounds.HasContent
            && queryBounds.MinX <= allGeometryBounds.MinX
            && queryBounds.MaxX >= allGeometryBounds.MaxX
            && queryBounds.MinY <= allGeometryBounds.MinY
            && queryBounds.MaxY >= allGeometryBounds.MaxY)
            return sourceSnapshot.SpatialIndex.QueryAll(sourceSnapshot);
        return sourceSnapshot.SpatialIndex.Query(sourceSnapshot, queryBounds);
    }

    /// <summary>
    /// Prepared candidate query that merges the cached non-Large cell index with the excluded
    /// Large Feature entries. Avoids building a second full cell index after a full-map frame
    /// already built the non-Large index during chunk preparation.
    /// </summary>
    internal IReadOnlyList<SnapshotSpatialIndexEntry> QueryWithLargeFeaturesForPolicy(
        SceneSnapshot sourceSnapshot,
        SceneBounds queryBounds,
        LargeFeaturePolicy largeFeaturePolicy)
    {
        ArgumentNullException.ThrowIfNull(sourceSnapshot);
        ArgumentNullException.ThrowIfNull(largeFeaturePolicy);
        if (queryBounds.IsEmpty)
            return Array.Empty<SnapshotSpatialIndexEntry>();
        var allGeometryBounds = sourceSnapshot.SpatialIndex.GeometryBounds;
        if (allGeometryBounds.HasContent
            && queryBounds.MinX <= allGeometryBounds.MinX
            && queryBounds.MaxX >= allGeometryBounds.MaxX
            && queryBounds.MinY <= allGeometryBounds.MinY
            && queryBounds.MaxY >= allGeometryBounds.MaxY)
            return sourceSnapshot.SpatialIndex.QueryAll(sourceSnapshot);
        if (!_grid.TryGetCandidateRange(queryBounds, out var range))
            return sourceSnapshot.SpatialIndex.Query(sourceSnapshot, queryBounds);
        if (TryGetRangeCount(range, out var count) && count > 65_536)
            return sourceSnapshot.SpatialIndex.Query(sourceSnapshot, queryBounds);

        var index = GetOrCreateNonLargeIndex(sourceSnapshot, largeFeaturePolicy);
        return index.QueryIncludingExcludedLarge(queryBounds, range);
    }

    /// <summary>
    /// Builds (once, thread-safely) the non-Large cell index for a snapshot/policy. Prepared
    /// builds call this before parallel chunk work so worker threads never compete to construct
    /// the same index.
    /// </summary>
    internal GridCellIndex GetOrCreateNonLargeIndex(
        SceneSnapshot sourceSnapshot,
        LargeFeaturePolicy largeFeaturePolicy)
    {
        var indexes = _nonLargeIndexes.GetValue(
            sourceSnapshot,
            static _ => new ConcurrentDictionary<LargeFeaturePolicy, Lazy<GridCellIndex>>());
        var lazy = indexes.GetOrAdd(
            largeFeaturePolicy,
            policy => new Lazy<GridCellIndex>(
                () => GridCellIndex.Build(sourceSnapshot, _grid, policy),
                LazyThreadSafetyMode.ExecutionAndPublication));
        return lazy.Value;
    }

    private IReadOnlyList<SnapshotSpatialIndexEntry> FilterNonLarge(
        IReadOnlyList<SnapshotSpatialIndexEntry> candidates,
        LargeFeaturePolicy largeFeaturePolicy)
    {
        List<SnapshotSpatialIndexEntry>? filtered = null;
        for (var index = 0; index < candidates.Count; index++)
        {
            var entry = candidates[index];
            if (largeFeaturePolicy.IsLargeFeature(_grid, entry.Item))
                continue;
            filtered ??= new List<SnapshotSpatialIndexEntry>(candidates.Count);
            filtered.Add(entry);
        }
        return filtered ?? (IReadOnlyList<SnapshotSpatialIndexEntry>)Array.Empty<SnapshotSpatialIndexEntry>();
    }

    public IReadOnlyList<SnapshotSpatialIndexEntry> QueryAll(SceneSnapshot sourceSnapshot)
    {
        ArgumentNullException.ThrowIfNull(sourceSnapshot);
        return sourceSnapshot.SpatialIndex.QueryAll(sourceSnapshot);
    }

    private static bool TryGetRangeCount(ChunkRange range, out long count)
    {
        try
        {
            count = range.Count;
            return true;
        }
        catch (OverflowException)
        {
            count = long.MaxValue;
            return false;
        }
    }

    /// <summary>
    /// Builds a chunk candidate query over only the visible-set selected entries. Used when an
    /// overview visible set is active so chunk preparation never scans/indexes unselected items.
    /// Results retain selected ordinal order, Conservative RenderBounds overlap and exclusion of
    /// Large Features (which are collected separately from the selected set).
    /// </summary>
    internal static ISceneCandidateQuery CreateSelectedNonLargeQuery(
        IReadOnlyList<SnapshotSpatialIndexEntry> selected,
        ChunkGridSpec grid,
        LargeFeaturePolicy largeFeaturePolicy)
        => new SelectedNonLargeQuery(selected, grid, largeFeaturePolicy);

    private sealed class SelectedNonLargeQuery : ISceneCandidateQuery
    {
        private readonly IReadOnlyList<SnapshotSpatialIndexEntry> _selected;
        private readonly ChunkGridSpec _grid;
        private readonly LargeFeaturePolicy _policy;
        private readonly GridCellIndex _index;

        public SelectedNonLargeQuery(
            IReadOnlyList<SnapshotSpatialIndexEntry> selected,
            ChunkGridSpec grid,
            LargeFeaturePolicy largeFeaturePolicy)
        {
            _selected = selected ?? throw new ArgumentNullException(nameof(selected));
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            _policy = largeFeaturePolicy ?? throw new ArgumentNullException(nameof(largeFeaturePolicy));
            _index = GridCellIndex.BuildFromEntries(_selected, _grid, _policy);
        }

        public IReadOnlyList<SnapshotSpatialIndexEntry> Query(SceneSnapshot sourceSnapshot, SceneBounds queryBounds)
        {
            ArgumentNullException.ThrowIfNull(sourceSnapshot);
            if (queryBounds.IsEmpty)
                return Array.Empty<SnapshotSpatialIndexEntry>();
            if (!_grid.TryGetCandidateRange(queryBounds, out var range)
                || (TryGetRangeCount(range, out var count) && count > 65_536))
                return FilterSelectedNonLarge(queryBounds);
            return _index.Query(queryBounds, range);
        }

        public IReadOnlyList<SnapshotSpatialIndexEntry> QueryAll(SceneSnapshot sourceSnapshot)
        {
            ArgumentNullException.ThrowIfNull(sourceSnapshot);
            return FilterSelected(_selected);
        }

        private IReadOnlyList<SnapshotSpatialIndexEntry> FilterSelectedNonLarge(SceneBounds queryBounds)
        {
            List<SnapshotSpatialIndexEntry>? filtered = null;
            for (var index = 0; index < _selected.Count; index++)
            {
                var entry = _selected[index];
                if (_policy.IsLargeFeature(_grid, entry.Item))
                    continue;
                if (!entry.RenderBounds.Overlaps(queryBounds))
                    continue;
                filtered ??= new List<SnapshotSpatialIndexEntry>(_selected.Count);
                filtered.Add(entry);
            }
            return filtered ?? (IReadOnlyList<SnapshotSpatialIndexEntry>)Array.Empty<SnapshotSpatialIndexEntry>();
        }

        private IReadOnlyList<SnapshotSpatialIndexEntry> FilterSelected(
            IReadOnlyList<SnapshotSpatialIndexEntry> entries)
        {
            List<SnapshotSpatialIndexEntry>? filtered = null;
            for (var index = 0; index < entries.Count; index++)
            {
                var entry = entries[index];
                if (_policy.IsLargeFeature(_grid, entry.Item))
                    continue;
                filtered ??= new List<SnapshotSpatialIndexEntry>(entries.Count);
                filtered.Add(entry);
            }
            return filtered ?? (IReadOnlyList<SnapshotSpatialIndexEntry>)Array.Empty<SnapshotSpatialIndexEntry>();
        }
    }

    internal sealed class GridCellIndex
    {
        private const int BitsetMaterializeThreshold = 4_096;
        private readonly IReadOnlyList<SnapshotSpatialIndexEntry> _entries;
        private readonly Dictionary<(long X, long Y), int[]> _cells;
        private readonly int[] _unindexed;
        private readonly int[] _excludedLarge;

        private GridCellIndex(
            IReadOnlyList<SnapshotSpatialIndexEntry> entries,
            Dictionary<(long X, long Y), int[]> cells,
            int[] unindexed,
            int[] excludedLarge)
        {
            _entries = entries;
            _cells = cells;
            _unindexed = unindexed;
            _excludedLarge = excludedLarge;
        }

        public static GridCellIndex Build(
            SceneSnapshot snapshot,
            ChunkGridSpec grid,
            LargeFeaturePolicy? excludeLargeFeaturePolicy = null)
            => BuildFromEntries(snapshot.SpatialIndex.Entries, grid, excludeLargeFeaturePolicy);

        internal static GridCellIndex BuildFromEntries(
            IReadOnlyList<SnapshotSpatialIndexEntry> entries,
            ChunkGridSpec grid,
            LargeFeaturePolicy? excludeLargeFeaturePolicy = null)
        {
            // Entries are already eligible, unique and sorted by ItemId ordinal. Index positions
            // preserve that order; query results sort integers and map back, avoiding per-query
            // string hashing and ordinal string comparisons on large viewports.
            var lists = new Dictionary<(long X, long Y), List<int>>();
            var unindexed = new List<int>();
            var excludedLarge = new List<int>();
            for (var ordinal = 0; ordinal < entries.Count; ordinal++)
            {
                var entry = entries[ordinal];
                if (!grid.TryGetCandidateRange(entry.RenderBounds, out var range))
                {
                    unindexed.Add(ordinal);
                    continue;
                }
                if (excludeLargeFeaturePolicy is not null
                    && entry.Item is not ScenePointItem
                    && excludeLargeFeaturePolicy.IsLargeFeatureRange(range))
                {
                    excludedLarge.Add(ordinal);
                    continue;
                }
                if (!TryGetRangeCount(range, out var span) || span > 256)
                {
                    // Map-spanning features stay off the cell index so a viewport query checks
                    // each once through the conservative overlap filter instead of repeating the
                    // same ordinal in every intersecting cell (quadratic blow-up on dense maps).
                    unindexed.Add(ordinal);
                    continue;
                }
                for (var y = range.MinY; ; y++)
                {
                    for (var x = range.MinX; ; x++)
                    {
                        var key = (x, y);
                        if (!lists.TryGetValue(key, out var list))
                        {
                            list = new List<int>();
                            lists.Add(key, list);
                        }
                        list.Add(ordinal);
                        if (x == range.MaxX) break;
                    }
                    if (y == range.MaxY) break;
                }
            }

            var cells = new Dictionary<(long X, long Y), int[]>(lists.Count);
            foreach (var pair in lists)
                cells.Add(pair.Key, pair.Value.ToArray());
            return new GridCellIndex(entries, cells, unindexed.ToArray(), excludedLarge.ToArray());
        }

        public IReadOnlyList<SnapshotSpatialIndexEntry> QueryIncludingExcludedLarge(
            SceneBounds queryBounds,
            ChunkRange range)
        {
            var indexed = Query(queryBounds, range);
            if (_excludedLarge.Length == 0)
                return indexed;

            List<SnapshotSpatialIndexEntry>? large = null;
            for (var i = 0; i < _excludedLarge.Length; i++)
            {
                var entry = _entries[_excludedLarge[i]];
                if (!entry.RenderBounds.Overlaps(queryBounds))
                    continue;
                large ??= new List<SnapshotSpatialIndexEntry>(_excludedLarge.Length);
                large.Add(entry);
            }
            if (large is null)
                return indexed;
            if (indexed.Count == 0)
                return large;

            // Both inputs are already ordered by ItemId ordinal; merge without re-sorting.
            var merged = new List<SnapshotSpatialIndexEntry>(indexed.Count + large.Count);
            var indexedIndex = 0;
            var largeIndex = 0;
            while (indexedIndex < indexed.Count && largeIndex < large.Count)
            {
                if (string.CompareOrdinal(indexed[indexedIndex].ItemId, large[largeIndex].ItemId) <= 0)
                    merged.Add(indexed[indexedIndex++]);
                else
                    merged.Add(large[largeIndex++]);
            }
            while (indexedIndex < indexed.Count)
                merged.Add(indexed[indexedIndex++]);
            while (largeIndex < large.Count)
                merged.Add(large[largeIndex++]);
            return merged;
        }

        public IReadOnlyList<SnapshotSpatialIndexEntry> Query(SceneBounds queryBounds, ChunkRange range)
        {
            var singleCell = range.MinX == range.MaxX && range.MinY == range.MaxY;
            if (singleCell && _unindexed.Length == 0)
            {
                if (!_cells.TryGetValue((range.MinX, range.MinY), out var cell))
                    return Array.Empty<SnapshotSpatialIndexEntry>();
                List<SnapshotSpatialIndexEntry>? filtered = null;
                for (var i = 0; i < cell.Length; i++)
                {
                    var entry = _entries[cell[i]];
                    if (entry.RenderBounds.Overlaps(queryBounds))
                    {
                        filtered ??= new List<SnapshotSpatialIndexEntry>(cell.Length);
                        filtered.Add(entry);
                    }
                }
                return filtered ?? (IReadOnlyList<SnapshotSpatialIndexEntry>)Array.Empty<SnapshotSpatialIndexEntry>();
            }

            var ordinals = new List<int>();
            for (var i = 0; i < _unindexed.Length; i++)
            {
                var ordinal = _unindexed[i];
                if (_entries[ordinal].RenderBounds.Overlaps(queryBounds))
                    ordinals.Add(ordinal);
            }
            for (var y = range.MinY; ; y++)
            {
                for (var x = range.MinX; ; x++)
                {
                    if (_cells.TryGetValue((x, y), out var cell))
                    {
                        for (var i = 0; i < cell.Length; i++)
                        {
                            var ordinal = cell[i];
                            if (_entries[ordinal].RenderBounds.Overlaps(queryBounds))
                                ordinals.Add(ordinal);
                        }
                    }
                    if (x == range.MaxX) break;
                }
                if (y == range.MaxY) break;
            }

            if (ordinals.Count == 0)
                return Array.Empty<SnapshotSpatialIndexEntry>();
            if (ordinals.Count > BitsetMaterializeThreshold)
                return MaterializeWithBitset(ordinals);
            ordinals.Sort();
            var results = new List<SnapshotSpatialIndexEntry>(ordinals.Count);
            var previous = -1;
            for (var i = 0; i < ordinals.Count; i++)
            {
                var ordinal = ordinals[i];
                if (ordinal == previous)
                    continue;
                previous = ordinal;
                results.Add(_entries[ordinal]);
            }
            return results;
        }

        private List<SnapshotSpatialIndexEntry> MaterializeWithBitset(List<int> ordinals)
        {
            // Large multi-cell viewports collect hundreds of thousands of ordinals (and polygons
            // repeat across cells). Marking ordinals then scanning in ordinal order gives sorted,
            // deduplicated output in O(entries + collected) without an O(n log n) sort.
            var words = new ulong[(_entries.Count + 63) >> 6];
            for (var i = 0; i < ordinals.Count; i++)
            {
                var ordinal = ordinals[i];
                words[ordinal >> 6] |= 1UL << (ordinal & 63);
            }
            var results = new List<SnapshotSpatialIndexEntry>(ordinals.Count);
            for (var wordIndex = 0; wordIndex < words.Length; wordIndex++)
            {
                var bits = words[wordIndex];
                while (bits != 0)
                {
                    var bit = System.Numerics.BitOperations.TrailingZeroCount(bits);
                    var ordinal = (wordIndex << 6) + bit;
                    if (ordinal < _entries.Count)
                        results.Add(_entries[ordinal]);
                    bits &= bits - 1;
                }
            }
            return results;
        }
    }
}

/// <summary>Internal candidate-query adapter that omits Large Features for chunk builds.</summary>
internal sealed class NonLargeChunkCandidateQuery : ISceneCandidateQuery
{
    private readonly ChunkGridCandidateQuery _query;
    private readonly ChunkGridSpec _grid;
    private readonly LargeFeaturePolicy _policy;

    public NonLargeChunkCandidateQuery(
        ChunkGridCandidateQuery query,
        ChunkGridSpec grid,
        LargeFeaturePolicy policy)
    {
        _query = query;
        _grid = grid;
        _policy = policy;
    }

    public IReadOnlyList<SnapshotSpatialIndexEntry> Query(SceneSnapshot sourceSnapshot, SceneBounds queryBounds)
        => _query.QueryNonLarge(sourceSnapshot, queryBounds, _policy);

    public IReadOnlyList<SnapshotSpatialIndexEntry> QueryAll(SceneSnapshot sourceSnapshot)
    {
        var all = _query.QueryAll(sourceSnapshot);
        List<SnapshotSpatialIndexEntry>? filtered = null;
        for (var index = 0; index < all.Count; index++)
        {
            var entry = all[index];
            if (_policy.IsLargeFeature(_grid, entry.Item))
                continue;
            filtered ??= new List<SnapshotSpatialIndexEntry>(all.Count);
            filtered.Add(entry);
        }
        return filtered ?? (IReadOnlyList<SnapshotSpatialIndexEntry>)Array.Empty<SnapshotSpatialIndexEntry>();
    }
}