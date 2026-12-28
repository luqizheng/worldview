using System;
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

    private sealed class GridCellIndex
    {
        private readonly Dictionary<(long X, long Y), SnapshotSpatialIndexEntry[]> _cells;
        private readonly SnapshotSpatialIndexEntry[] _unindexed;

        private GridCellIndex(
            Dictionary<(long X, long Y), SnapshotSpatialIndexEntry[]> cells,
            SnapshotSpatialIndexEntry[] unindexed)
        {
            _cells = cells;
            _unindexed = unindexed;
        }

        public static GridCellIndex Build(SceneSnapshot snapshot, ChunkGridSpec grid)
        {
            // Entries are already eligible, unique and sorted by ItemId ordinal. Inserting in
            // that order makes every cell array sorted by ItemId ordinal as well.
            var entries = snapshot.SpatialIndex.Entries;
            var lists = new Dictionary<(long X, long Y), List<SnapshotSpatialIndexEntry>>();
            var unindexed = new List<SnapshotSpatialIndexEntry>();
            foreach (var entry in entries)
            {
                if (!grid.TryGetCandidateRange(entry.RenderBounds, out var range))
                {
                    unindexed.Add(entry);
                    continue;
                }
                if (!TryGetRangeCount(range, out var span) || span > 100_000)
                {
                    // Pathologically huge bounds stay on the conservative always-included list;
                    // queries still filter them with exact RenderBounds overlap.
                    unindexed.Add(entry);
                    continue;
                }
                for (var y = range.MinY; ; y++)
                {
                    for (var x = range.MinX; ; x++)
                    {
                        var key = (x, y);
                        if (!lists.TryGetValue(key, out var list))
                        {
                            list = new List<SnapshotSpatialIndexEntry>();
                            lists.Add(key, list);
                        }
                        list.Add(entry);
                        if (x == range.MaxX) break;
                    }
                    if (y == range.MaxY) break;
                }
            }

            var cells = new Dictionary<(long X, long Y), SnapshotSpatialIndexEntry[]>(lists.Count);
            foreach (var pair in lists)
                cells.Add(pair.Key, pair.Value.ToArray());
            return new GridCellIndex(cells, unindexed.ToArray());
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
                    if (cell[i].RenderBounds.Overlaps(queryBounds))
                    {
                        filtered ??= new List<SnapshotSpatialIndexEntry>(cell.Length);
                        filtered.Add(cell[i]);
                    }
                }
                return filtered ?? (IReadOnlyList<SnapshotSpatialIndexEntry>)Array.Empty<SnapshotSpatialIndexEntry>();
            }

            var results = new List<SnapshotSpatialIndexEntry>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (var i = 0; i < _unindexed.Length; i++)
            {
                var entry = _unindexed[i];
                if (entry.RenderBounds.Overlaps(queryBounds) && seen.Add(entry.ItemId))
                    results.Add(entry);
            }
            for (var y = range.MinY; ; y++)
            {
                for (var x = range.MinX; ; x++)
                {
                    if (_cells.TryGetValue((x, y), out var cell))
                    {
                        for (var i = 0; i < cell.Length; i++)
                        {
                            var entry = cell[i];
                            if (entry.RenderBounds.Overlaps(queryBounds) && seen.Add(entry.ItemId))
                                results.Add(entry);
                        }
                    }
                    if (x == range.MaxX) break;
                }
                if (y == range.MaxY) break;
            }
            results.Sort(static (left, right) => string.CompareOrdinal(left.ItemId, right.ItemId));
            return results;
        }
    }
}