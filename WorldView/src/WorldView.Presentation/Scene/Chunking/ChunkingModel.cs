using System;
using System.Buffers.Text;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using WorldView.Presentation.Scene;

namespace WorldView.Presentation.Scene.Chunking;

/// <summary>
/// Deterministic render-chunk address (PRA-05 contract §4). V1 has one fixed partition
/// level (0); viewport, zoom, DPI, style, selection, cache path and backend identity are
/// deliberately absent.
/// </summary>
public readonly record struct ChunkAddress
{
    public Guid MapSpaceId { get; }
    public string PartitionSchemeId { get; }
    public int PartitionSchemeVersion { get; }
    public int PartitionLevel { get; }
    public long ChunkX { get; }
    public long ChunkY { get; }

    public ChunkAddress(
        Guid mapSpaceId,
        string partitionSchemeId,
        int partitionSchemeVersion,
        int partitionLevel,
        long chunkX,
        long chunkY)
    {
        if (mapSpaceId == Guid.Empty)
            throw new ArgumentException("MapSpaceId must be non-empty.", nameof(mapSpaceId));
        if (string.IsNullOrWhiteSpace(partitionSchemeId))
            throw new ArgumentException("PartitionSchemeId must be non-empty.", nameof(partitionSchemeId));
        if (partitionSchemeVersion < 1)
            throw new ArgumentOutOfRangeException(nameof(partitionSchemeVersion));
        if (partitionLevel != 0)
            throw new ArgumentOutOfRangeException(nameof(partitionLevel), "V1 supports partition level 0 only.");

        MapSpaceId = mapSpaceId;
        PartitionSchemeId = partitionSchemeId;
        PartitionSchemeVersion = partitionSchemeVersion;
        PartitionLevel = partitionLevel;
        ChunkX = chunkX;
        ChunkY = chunkY;
    }

    public override string ToString()
        => string.Create(
            CultureInfo.InvariantCulture,
            $"{MapSpaceId:D}/{PartitionSchemeId}/v{PartitionSchemeVersion}/L{PartitionLevel}/{ChunkX}/{ChunkY}");

    /// <summary>Writes the exact UTF-8 text of <see cref="ToString"/> without allocating; false if destination is too small.</summary>
    internal bool TryWriteCanonicalUtf8(Span<byte> destination, out int written)
    {
        written = 0;
        if (!MapSpaceId.TryFormat(destination, out var count, "D"))
            return false;
        written += count;
        if (written >= destination.Length) return false;
        destination[written++] = (byte)'/';
        var schemeBytes = Encoding.UTF8.GetByteCount(PartitionSchemeId);
        if (written + schemeBytes + 1 + 1 + 2 >= destination.Length) return false;
        written += Encoding.UTF8.GetBytes(PartitionSchemeId, destination[written..]);
        destination[written++] = (byte)'/';
        destination[written++] = (byte)'v';
        if (!Utf8Formatter.TryFormat(PartitionSchemeVersion, destination[written..], out count, default)) return false;
        written += count;
        if (written + 2 >= destination.Length) return false;
        destination[written++] = (byte)'/';
        destination[written++] = (byte)'L';
        if (!Utf8Formatter.TryFormat(PartitionLevel, destination[written..], out count, default)) return false;
        written += count;
        if (written >= destination.Length) return false;
        destination[written++] = (byte)'/';
        if (!Utf8Formatter.TryFormat(ChunkX, destination[written..], out count, default)) return false;
        written += count;
        if (written >= destination.Length) return false;
        destination[written++] = (byte)'/';
        if (!Utf8Formatter.TryFormat(ChunkY, destination[written..], out count, default)) return false;
        written += count;
        return true;
    }
}

/// <summary>Inclusive chunk index rectangle (conservative candidate/visible range).</summary>
public readonly record struct ChunkRange(long MinX, long MinY, long MaxX, long MaxY)
{
    public bool IsEmpty => MinX > MaxX || MinY > MaxY;

    /// <summary>True when the product of axis spans exceeds the threshold or overflows.</summary>
    public bool SpanExceeds(int threshold)
    {
        if (threshold < 0)
            throw new ArgumentOutOfRangeException(nameof(threshold));
        if (IsEmpty)
            return false;
        try
        {
            var width = checked(MaxX - MinX + 1);
            var height = checked(MaxY - MinY + 1);
            var count = checked(width * height);
            return count > threshold;
        }
        catch (OverflowException)
        {
            return true;
        }
    }

    public long Count
    {
        get
        {
            if (IsEmpty)
                return 0;
            try
            {
                return checked(checked(MaxX - MinX + 1) * checked(MaxY - MinY + 1));
            }
            catch (OverflowException)
            {
                throw new OverflowException("Chunk range is too large to enumerate.");
            }
        }
    }
}

/// <summary>
/// Versioned fixed-grid partition configuration (contract §4). No numeric width/height/origin
/// is hardcoded here; callers inject the approved configuration.
/// </summary>
public sealed record ChunkGridSpec
{
    private const double MaxRepresentableIndex = 4_000_000_000_000_000d;

    public Guid MapSpaceId { get; }
    public string PartitionSchemeId { get; }
    public int PartitionSchemeVersion { get; }
    public int PartitionLevel { get; }
    public double OriginX { get; }
    public double OriginY { get; }
    public double ChunkWidth { get; }
    public double ChunkHeight { get; }

    public ChunkGridSpec(
        Guid mapSpaceId,
        string partitionSchemeId,
        int partitionSchemeVersion,
        double originX,
        double originY,
        double chunkWidth,
        double chunkHeight,
        int partitionLevel = 0)
    {
        if (mapSpaceId == Guid.Empty)
            throw new ArgumentException("MapSpaceId must be non-empty.", nameof(mapSpaceId));
        if (string.IsNullOrWhiteSpace(partitionSchemeId))
            throw new ArgumentException("PartitionSchemeId must be non-empty.", nameof(partitionSchemeId));
        if (partitionSchemeVersion < 1)
            throw new ArgumentOutOfRangeException(nameof(partitionSchemeVersion));
        if (partitionLevel != 0)
            throw new ArgumentOutOfRangeException(nameof(partitionLevel), "V1 supports partition level 0 only.");
        if (!double.IsFinite(originX) || !double.IsFinite(originY))
            throw new ArgumentOutOfRangeException(nameof(originX), "Grid origin must be finite.");
        if (!double.IsFinite(chunkWidth) || chunkWidth <= 0 || !double.IsFinite(chunkHeight) || chunkHeight <= 0)
            throw new ArgumentOutOfRangeException(nameof(chunkWidth), "Chunk dimensions must be finite and positive.");

        MapSpaceId = mapSpaceId;
        PartitionSchemeId = partitionSchemeId;
        PartitionSchemeVersion = partitionSchemeVersion;
        PartitionLevel = partitionLevel;
        OriginX = originX;
        OriginY = originY;
        ChunkWidth = chunkWidth;
        ChunkHeight = chunkHeight;
    }

    public ChunkAddress AddressOfPoint(ScenePoint point)
    {
        if (!double.IsFinite(point.X) || !double.IsFinite(point.Y))
            throw new OverflowException("Point coordinates must be finite to compute a chunk address.");
        return new ChunkAddress(
            MapSpaceId,
            PartitionSchemeId,
            PartitionSchemeVersion,
            PartitionLevel,
            FloorChunkCoordinate(point.X, OriginX, ChunkWidth),
            FloorChunkCoordinate(point.Y, OriginY, ChunkHeight));
    }

    public ChunkAddress AddressOf(long chunkX, long chunkY)
        => new(MapSpaceId, PartitionSchemeId, PartitionSchemeVersion, PartitionLevel, chunkX, chunkY);

    /// <summary>
    /// Conservative closed-bounds cell intersection range. A geometry whose closed bounds
    /// touch a shared grid line conservatively references the cell on the positive side too.
    /// </summary>
    public ChunkRange GetCandidateRange(SceneBounds bounds)
    {
        if (bounds.IsEmpty)
            return EmptyRange;
        var minX = FloorChunkCoordinate(bounds.MinX, OriginX, ChunkWidth);
        var maxX = FloorChunkCoordinate(bounds.MaxX, OriginX, ChunkWidth);
        var minY = FloorChunkCoordinate(bounds.MinY, OriginY, ChunkHeight);
        var maxY = FloorChunkCoordinate(bounds.MaxY, OriginY, ChunkHeight);
        return new ChunkRange(minX, minY, maxX, maxY);
    }

    public bool TryGetCandidateRange(SceneBounds bounds, out ChunkRange range)
    {
        try
        {
            range = GetCandidateRange(bounds);
            return true;
        }
        catch (OverflowException)
        {
            range = EmptyRange;
            return false;
        }
    }

    public SceneBounds CellBounds(ChunkAddress address)
    {
        if (address.MapSpaceId != MapSpaceId
            || !string.Equals(address.PartitionSchemeId, PartitionSchemeId, StringComparison.Ordinal)
            || address.PartitionSchemeVersion != PartitionSchemeVersion
            || address.PartitionLevel != PartitionLevel)
            throw new ArgumentException("Chunk address does not belong to this partition scheme.", nameof(address));

        var minX = OriginX + address.ChunkX * ChunkWidth;
        var maxX = OriginX + (address.ChunkX + 1d) * ChunkWidth;
        var minY = OriginY + address.ChunkY * ChunkHeight;
        var maxY = OriginY + (address.ChunkY + 1d) * ChunkHeight;
        if (!double.IsFinite(minX) || !double.IsFinite(maxX) || !double.IsFinite(minY) || !double.IsFinite(maxY)
            || minX >= maxX || minY >= maxY)
            throw new OverflowException("Chunk address cannot be represented as finite positive map-space bounds.");
        return SceneBounds.FromCorners(minX, minY, maxX, maxY);
    }

    /// <summary>
    /// Enumerates a range in deterministic order (Y ascending, then X ascending). Callers must
    /// bound visible ranges before enumeration; extreme ranges are rejected explicitly.
    /// </summary>
    public IReadOnlyList<ChunkAddress> EnumerateChunks(ChunkRange range, int maxChunks)
    {
        if (maxChunks < 1)
            throw new ArgumentOutOfRangeException(nameof(maxChunks));
        if (range.IsEmpty)
            return Array.Empty<ChunkAddress>();
        long count;
        try
        {
            count = range.Count;
        }
        catch (OverflowException)
        {
            throw new InvalidOperationException("Chunk range is too large to enumerate.");
        }
        if (count > maxChunks)
            throw new InvalidOperationException($"Chunk range yields {count} chunks which exceeds limit {maxChunks}.");

        var result = new List<ChunkAddress>(checked((int)count));
        for (var y = range.MinY; ; y++)
        {
            for (var x = range.MinX; ; x++)
            {
                result.Add(AddressOf(x, y));
                if (x == range.MaxX) break;
            }
            if (y == range.MaxY) break;
        }
        return result;
    }

    public static ChunkRange EmptyRange => new(0, -1, -1, 0);

    private static long FloorChunkCoordinate(double value, double origin, double size)
    {
        var offset = value - origin;
        if (!double.IsFinite(offset))
            throw new OverflowException("Coordinate subtraction overflowed the finite range.");
        var quotient = offset / size;
        if (!double.IsFinite(quotient))
            throw new OverflowException("Chunk coordinate quotient is not finite.");
        var floored = Math.Floor(quotient);
        if (!double.IsFinite(floored) || floored < -MaxRepresentableIndex || floored > MaxRepresentableIndex)
            throw new OverflowException("Chunk coordinate index is outside the representable safe integer range.");
        return (long)floored;
    }
}

/// <summary>
/// Scoped interim broad-phase candidate query boundary (contract §4.5). The default adapter
/// wraps the existing snapshot spatial index and never introduces a second spatial index.
/// </summary>
public interface ISceneCandidateQuery
{
    IReadOnlyList<SnapshotSpatialIndexEntry> Query(SceneSnapshot sourceSnapshot, SceneBounds queryBounds);
    IReadOnlyList<SnapshotSpatialIndexEntry> QueryAll(SceneSnapshot sourceSnapshot);
}

/// <summary>
/// V1 adapter over <see cref="SnapshotSpatialIndex"/>. Returns candidates in stable ItemId
/// ordinal order and fails open to all eligible entries when the index is missing/mismatched.
/// </summary>
public sealed class SnapshotSpatialIndexCandidateQuery : ISceneCandidateQuery
{
    private readonly SnapshotSpatialIndex? _index;

    public SnapshotSpatialIndexCandidateQuery(SnapshotSpatialIndex? index = null)
    {
        _index = index;
    }

    public IReadOnlyList<SnapshotSpatialIndexEntry> Query(SceneSnapshot sourceSnapshot, SceneBounds queryBounds)
    {
        ArgumentNullException.ThrowIfNull(sourceSnapshot);
        if (queryBounds.IsEmpty)
            return Array.Empty<SnapshotSpatialIndexEntry>();
        if (_index is not null && ReferenceEquals(_index.SourceSnapshot, sourceSnapshot))
            return _index.Query(sourceSnapshot, queryBounds);

        var entries = SnapshotSpatialIndex.GetEligibleEntries(sourceSnapshot);
        var results = new List<SnapshotSpatialIndexEntry>();
        foreach (var entry in entries)
        {
            if (entry.RenderBounds.Overlaps(queryBounds))
                results.Add(entry);
        }
        return results;
    }

    public IReadOnlyList<SnapshotSpatialIndexEntry> QueryAll(SceneSnapshot sourceSnapshot)
    {
        ArgumentNullException.ThrowIfNull(sourceSnapshot);
        if (_index is not null && ReferenceEquals(_index.SourceSnapshot, sourceSnapshot))
            return _index.QueryAll(sourceSnapshot);
        return SnapshotSpatialIndex.GetEligibleEntries(sourceSnapshot);
    }
}