using System;
using System.Buffers;
using System.Buffers.Text;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using WorldView.Presentation.Scene.Lod;

namespace WorldView.Presentation.Scene.Chunking;

public enum RenderItemKind
{
    Point = 0,
    Line = 1,
    Polygon = 2,
}

/// <summary>
/// Immutable derived render fragment with complete source provenance (contract §5).
/// Fragment geometry is a copy clipped to a chunk (or viewport for the Large Feature path);
/// source <see cref="SceneContentItem"/> geometry and fingerprint are never mutated.
/// </summary>
public sealed class RenderFragment
{
    private readonly IReadOnlyList<ScenePolyline> _derivedLines;
    private readonly IReadOnlyList<ScenePolygonRings> _derivedPolygons;
    private readonly SceneBounds _identityClipBounds;
    private string? _fragmentId;

    /// <summary>
    /// Deterministic canonical fragment identity. Computed lazily from immutable fragment inputs:
    /// hot prepared frames that bypass the fragment cache never need the SHA-256 text, while any
    /// consumer of the identity still observes the exact canonical value from the first access.
    /// </summary>
    public string FragmentId => _fragmentId ??= RenderFragmentFactory.ComputeFragmentId(
        ChunkAddress, SourceItem, LodPolicyVersion, LodLevel, RepresentationVersion,
        ClipAlgorithmVersion, _identityClipBounds, IsLargeFeature, Ordinal);
    public ChunkAddress ChunkAddress { get; }
    public string LayerId { get; }
    public SceneContentItem SourceItem { get; }
    public string SourceItemId => SourceItem.ItemId;
    public SceneItemSource Source => SourceItem.Source;
    public SceneContentFingerprint SourceContentFingerprint => SourceItem.ContentFingerprint;
    public RenderItemKind Kind { get; }
    public SceneStyle Style => SourceItem.Style;
    public string LodPolicyVersion { get; }
    public LodLevel LodLevel { get; }
    public string RepresentationVersion { get; }
    public string ClipAlgorithmVersion { get; }
    public int Ordinal { get; }
    public bool IsLargeFeature { get; }
    public ScenePoint? DerivedPoint { get; }
    public IReadOnlyList<ScenePolyline> DerivedLines => _derivedLines;
    public IReadOnlyList<ScenePolygonRings> DerivedPolygons => _derivedPolygons;
    public SceneBounds DerivedGeometryBounds { get; }
    public int DerivedVertexCount { get; }

    internal RenderFragment(
        ChunkAddress chunkAddress,
        string layerId,
        SceneContentItem sourceItem,
        RenderItemKind kind,
        string lodPolicyVersion,
        LodLevel lodLevel,
        string representationVersion,
        string clipAlgorithmVersion,
        int ordinal,
        bool isLargeFeature,
        SceneBounds identityClipBounds,
        ScenePoint? derivedPoint,
        IReadOnlyList<ScenePolyline>? derivedLines,
        IReadOnlyList<ScenePolygonRings>? derivedPolygons,
        SceneBounds derivedBounds,
        int derivedVertexCount)
    {
        ChunkAddress = chunkAddress;
        LayerId = layerId ?? throw new ArgumentNullException(nameof(layerId));
        SourceItem = sourceItem ?? throw new ArgumentNullException(nameof(sourceItem));
        Kind = kind;
        LodPolicyVersion = lodPolicyVersion ?? throw new ArgumentNullException(nameof(lodPolicyVersion));
        LodLevel = lodLevel;
        RepresentationVersion = representationVersion ?? throw new ArgumentNullException(nameof(representationVersion));
        ClipAlgorithmVersion = clipAlgorithmVersion ?? throw new ArgumentNullException(nameof(clipAlgorithmVersion));
        Ordinal = ordinal;
        IsLargeFeature = isLargeFeature;
        _identityClipBounds = identityClipBounds;
        DerivedPoint = derivedPoint;
        _derivedLines = derivedLines ?? Array.Empty<ScenePolyline>();
        _derivedPolygons = derivedPolygons ?? Array.Empty<ScenePolygonRings>();
        DerivedGeometryBounds = derivedBounds;
        DerivedVertexCount = derivedVertexCount;
    }
}

/// <summary>Deterministic clipping and fragment-id construction (PRA-05 clip-v1).</summary>
public static class RenderFragmentFactory
{
    public const string ClipAlgorithmVersion = "pra05-clip-v1";

    public static RenderFragment? CreateForChunk(
        ChunkGridSpec grid,
        ChunkAddress address,
        SceneContentItem sourceItem,
        LodSelection lodSelection)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(sourceItem);
        ArgumentNullException.ThrowIfNull(lodSelection);
        var cell = grid.CellBounds(address);
        // Points are owned by exactly one half-open cell; never duplicate into adjacent chunks.
        if (sourceItem is ScenePointItem point && grid.AddressOfPoint(point.Position) != address)
            return null;
        return CreateForBounds(
            address,
            cell,
            sourceItem,
            lodSelection,
            isLargeFeature: false);
    }

    public static RenderFragment? CreateViewportScopedLargeFeature(
        ChunkGridSpec grid,
        SceneBounds viewportPreparedBounds,
        SceneContentItem sourceItem,
        LodSelection lodSelection)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(sourceItem);
        ArgumentNullException.ThrowIfNull(lodSelection);
        if (viewportPreparedBounds.IsEmpty)
            return null;
        // Deterministic owner address; large features are not duplicated into intersecting chunks.
        var owner = grid.AddressOfPoint(new ScenePoint(viewportPreparedBounds.MinX, viewportPreparedBounds.MinY));
        return CreateForBounds(owner, viewportPreparedBounds, sourceItem, lodSelection, isLargeFeature: true);
    }

    private static RenderFragment? CreateForBounds(
        ChunkAddress address,
        SceneBounds clipBounds,
        SceneContentItem sourceItem,
        LodSelection lodSelection,
        bool isLargeFeature)
    {
        switch (sourceItem)
        {
            case ScenePointItem point:
            {
                if (isLargeFeature)
                    return null;
                return new RenderFragment(
                    address, SceneLayerIds.MapGeometry, point, RenderItemKind.Point,
                    lodSelection.PolicyVersion, lodSelection.Level, lodSelection.RepresentationVersion,
                    ClipAlgorithmVersion, ordinal: 0, isLargeFeature, identityClipBounds: clipBounds,
                    derivedPoint: point.Position, derivedLines: null, derivedPolygons: null,
                    derivedBounds: point.GeometryBounds, derivedVertexCount: 1);
            }
            case SceneLineItem line:
            {
                if (BoundsContainedIn(line.GeometryBounds, clipBounds))
                {
                    // Geometry already lies wholly inside the clip rectangle: clipping would be an
                    // identity transform, so reuse the immutable source parts without copying every
                    // vertex/list. Derived vertex count stays the exact source vertex count.
                    var sourceVertices = 0;
                    foreach (var part in line.Parts)
                        sourceVertices += part.Vertices.Count;
                    return new RenderFragment(
                        address, SceneLayerIds.MapGeometry, line, RenderItemKind.Line,
                        lodSelection.PolicyVersion, lodSelection.Level, lodSelection.RepresentationVersion,
                        ClipAlgorithmVersion, ordinal: 0, isLargeFeature, identityClipBounds: clipBounds,
                        derivedPoint: null, derivedLines: line.Parts, derivedPolygons: null,
                        derivedBounds: line.GeometryBounds, derivedVertexCount: sourceVertices);
                }

                var clipped = new List<ScenePolyline>();
                var vertexCount = 0;
                foreach (var part in line.Parts)
                {
                    foreach (var piece in ClipPolyline(part.Vertices, clipBounds))
                    {
                        clipped.Add(piece);
                        vertexCount += piece.Vertices.Count;
                    }
                }
                if (clipped.Count == 0)
                    return null;
                var bounds = UnionLineBounds(clipped);
                return new RenderFragment(
                    address, SceneLayerIds.MapGeometry, line, RenderItemKind.Line,
                    lodSelection.PolicyVersion, lodSelection.Level, lodSelection.RepresentationVersion,
                    ClipAlgorithmVersion, ordinal: 0, isLargeFeature, identityClipBounds: clipBounds,
                    derivedPoint: null, derivedLines: clipped, derivedPolygons: null,
                    derivedBounds: bounds, derivedVertexCount: vertexCount);
            }
            case ScenePolygonItem polygon:
            {
                if (BoundsContainedIn(polygon.GeometryBounds, clipBounds))
                {
                    var sourceVertices = 0;
                    foreach (var polygonPart in polygon.Polygons)
                        foreach (var ring in polygonPart.Rings)
                            sourceVertices += ring.Vertices.Count;
                    return new RenderFragment(
                        address, SceneLayerIds.MapGeometry, polygon, RenderItemKind.Polygon,
                        lodSelection.PolicyVersion, lodSelection.Level, lodSelection.RepresentationVersion,
                        ClipAlgorithmVersion, ordinal: 0, isLargeFeature, identityClipBounds: clipBounds,
                        derivedPoint: null, derivedLines: null, derivedPolygons: polygon.Polygons,
                        derivedBounds: polygon.GeometryBounds, derivedVertexCount: sourceVertices);
                }

                var clippedPolygons = new List<ScenePolygonRings>();
                var vertexCount = 0;
                foreach (var sourcePolygon in polygon.Polygons)
                {
                    var rings = new List<SceneRing>();
                    foreach (var ring in sourcePolygon.Rings)
                    {
                        var clippedRing = ClipRing(ring.Vertices, clipBounds);
                        if (clippedRing is null)
                            continue;
                        rings.Add(clippedRing);
                        vertexCount += clippedRing.Vertices.Count;
                    }
                    if (rings.Count > 0)
                        clippedPolygons.Add(new ScenePolygonRings(rings));
                }
                if (clippedPolygons.Count == 0)
                    return null;
                var bounds = UnionPolygonBounds(clippedPolygons);
                return new RenderFragment(
                    address, SceneLayerIds.MapGeometry, polygon, RenderItemKind.Polygon,
                    lodSelection.PolicyVersion, lodSelection.Level, lodSelection.RepresentationVersion,
                    ClipAlgorithmVersion, ordinal: 0, isLargeFeature, identityClipBounds: clipBounds,
                    derivedPoint: null, derivedLines: null, derivedPolygons: clippedPolygons,
                    derivedBounds: bounds, derivedVertexCount: vertexCount);
            }
            default:
                return null;
        }
    }

    private static bool BoundsContainedIn(SceneBounds inner, SceneBounds outer)
        => !inner.IsEmpty && !outer.IsEmpty
            && inner.MinX >= outer.MinX && inner.MaxX <= outer.MaxX
            && inner.MinY >= outer.MinY && inner.MaxY <= outer.MaxY;

    internal static string ComputeFragmentId(
        ChunkAddress address,
        SceneContentItem item,
        string policyVersion,
        LodLevel level,
        string representationVersion,
        string clipAlgorithmVersion,
        SceneBounds clipBounds,
        bool isLargeFeature,
        int ordinal)
    {
        // Same canonical byte sequence as pra05-fragment-v1, written into a pooled UTF-8
        // buffer to avoid per-fragment StringBuilder/string/byte[] allocations at 500k scale.
        Span<byte> addressStack = stackalloc byte[256];
        var hasInlineAddress = address.TryWriteCanonicalUtf8(addressStack, out var addressLength);
        var buffer = ArrayPool<byte>.Shared.Rent(512);
        try
        {
            var position = 0;
            Ensure(ref buffer, ref position, "pra05-fragment-v1"u8.Length);
            "pra05-fragment-v1"u8.CopyTo(buffer.AsSpan(position));
            position += "pra05-fragment-v1"u8.Length;
            if (hasInlineAddress)
                AppendRaw(ref buffer, ref position, addressStack[..addressLength]);
            else
                Append(ref buffer, ref position, address.ToString());
            Append(ref buffer, ref position, item.ItemId);
            Span<byte> fingerprint = stackalloc byte[SceneContentFingerprint.CanonicalTextLength];
            item.ContentFingerprint.WriteCanonicalText(fingerprint);
            AppendRaw(ref buffer, ref position, fingerprint);
            Append(ref buffer, ref position, policyVersion);
            AppendInt(ref buffer, ref position, (int)level);
            Append(ref buffer, ref position, representationVersion);
            Append(ref buffer, ref position, clipAlgorithmVersion);
            AppendInt(ref buffer, ref position, ordinal);
            if (isLargeFeature)
            {
                Append(ref buffer, ref position, "large-feature");
                Append(ref buffer, ref position, FormattableString.Invariant($"{clipBounds.MinX:R},{clipBounds.MinY:R},{clipBounds.MaxX:R},{clipBounds.MaxY:R}"));
            }
            else
            {
                Append(ref buffer, ref position, "chunk");
            }

            Span<byte> hash = stackalloc byte[32];
            SHA256.HashData(buffer.AsSpan(0, position), hash);
            return "pra05.fragment.v1/" + Convert.ToHexStringLower(hash);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }

        static void AppendRaw(ref byte[] buffer, ref int position, ReadOnlySpan<byte> value)
        {
            // ASCII canonical text: UTF-8 byte count equals UTF-16 char count used by the prefix.
            Ensure(ref buffer, ref position, 1 + 11 + 1 + value.Length);
            buffer[position++] = 0x1F;
            Utf8Formatter.TryFormat(value.Length, buffer.AsSpan(position), out var writtenLength, default);
            position += writtenLength;
            buffer[position++] = (byte)':';
            value.CopyTo(buffer.AsSpan(position));
            position += value.Length;
        }

        static void Ensure(ref byte[] buffer, ref int position, int required)
        {
            if (position + required <= buffer.Length)
                return;
            var replacement = ArrayPool<byte>.Shared.Rent(Math.Max(buffer.Length * 2, position + required));
            Buffer.BlockCopy(buffer, 0, replacement, 0, position);
            ArrayPool<byte>.Shared.Return(buffer);
            buffer = replacement;
        }

        static void Append(ref byte[] buffer, ref int position, string value)
        {
            // Length prefix is the UTF-16 char count, matching the original StringBuilder format.
            Ensure(ref buffer, ref position, 1 + 11 + 1 + Encoding.UTF8.GetMaxByteCount(value.Length));
            buffer[position++] = 0x1F;
            Utf8Formatter.TryFormat(value.Length, buffer.AsSpan(position), out var writtenLength, default);
            position += writtenLength;
            buffer[position++] = (byte)':';
            position += Encoding.UTF8.GetBytes(value, buffer.AsSpan(position));
        }

        static void AppendInt(ref byte[] buffer, ref int position, int value)
        {
            Ensure(ref buffer, ref position, 1 + 11 + 1 + 11);
            Span<byte> scratch = stackalloc byte[16];
            Utf8Formatter.TryFormat(value, scratch, out var charLength, default);
            buffer[position++] = 0x1F;
            Utf8Formatter.TryFormat(charLength, buffer.AsSpan(position), out var writtenLength, default);
            position += writtenLength;
            buffer[position++] = (byte)':';
            scratch[..charLength].CopyTo(buffer.AsSpan(position));
            position += charLength;
        }
    }

    internal static IEnumerable<ScenePolyline> ClipPolyline(IReadOnlyList<ScenePoint> vertices, SceneBounds clip)
    {
        if (vertices.Count < 2)
            yield break;
        var current = new List<ScenePoint>();
        for (var index = 0; index + 1 < vertices.Count; index++)
        {
            var a = vertices[index];
            var b = vertices[index + 1];
            if (ClipSegment(a, b, clip, out var outA, out var outB))
            {
                if (current.Count == 0)
                {
                    current.Add(outA);
                }
                else if (!Same(current[^1], outA))
                {
                    // Previous segment ended elsewhere -> close current run and begin a new one.
                    if (current.Count >= 2)
                        yield return new ScenePolyline(current);
                    current = new List<ScenePoint> { outA };
                }

                if (!Same(current[^1], outB))
                    current.Add(outB);
            }
            else if (current.Count >= 2)
            {
                yield return new ScenePolyline(current);
                current = new List<ScenePoint>();
            }
            else
            {
                current.Clear();
            }
        }
        if (current.Count >= 2)
            yield return new ScenePolyline(current);
    }

    internal static SceneRing? ClipRing(IReadOnlyList<ScenePoint> ring, SceneBounds clip)
    {
        if (ring.Count < 3)
            return null;
        var output = ring.ToList();
        output = ClipEdge(output, p => p.X >= clip.MinX, (a, b) => IntersectX(a, b, clip.MinX));
        output = ClipEdge(output, p => p.X <= clip.MaxX, (a, b) => IntersectX(a, b, clip.MaxX));
        output = ClipEdge(output, p => p.Y >= clip.MinY, (a, b) => IntersectY(a, b, clip.MinY));
        output = ClipEdge(output, p => p.Y <= clip.MaxY, (a, b) => IntersectY(a, b, clip.MaxY));
        return BuildRing(output);
    }

    private static List<ScenePoint> ClipEdge(
        List<ScenePoint> input,
        Func<ScenePoint, bool> inside,
        Func<ScenePoint, ScenePoint, ScenePoint> intersect)
    {
        var output = new List<ScenePoint>();
        if (input.Count == 0)
            return output;
        var previous = input[^1];
        var previousInside = inside(previous);
        foreach (var current in input)
        {
            var currentInside = inside(current);
            if (currentInside)
            {
                if (!previousInside)
                {
                    var intersection = intersect(previous, current);
                    if (IsFinite(intersection)) output.Add(intersection);
                }
                output.Add(current);
            }
            else if (previousInside)
            {
                var intersection = intersect(previous, current);
                if (IsFinite(intersection)) output.Add(intersection);
            }
            previous = current;
            previousInside = currentInside;
        }
        return output;
    }

    private static SceneRing? BuildRing(List<ScenePoint> points)
    {
        if (points.Count == 0)
            return null;
        var cleaned = new List<ScenePoint>(points.Count);
        foreach (var point in points)
        {
            if (cleaned.Count == 0 || !Same(cleaned[^1], point))
                cleaned.Add(point);
        }
        if (cleaned.Count > 1 && Same(cleaned[0], cleaned[^1]))
            cleaned.RemoveAt(cleaned.Count - 1);
        if (cleaned.Count < 3 || cleaned.Distinct().Count() < 3)
            return null;
        try
        {
            return new SceneRing(cleaned);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static bool ClipSegment(
        ScenePoint a, ScenePoint b, SceneBounds clip,
        out ScenePoint outA, out ScenePoint outB)
    {
        // Liang–Barsky in binary64; deterministic and inclusive of boundary contact.
        var dx = b.X - a.X;
        var dy = b.Y - a.Y;
        var t0 = 0d;
        var t1 = 1d;
        if (!ClipTest(-dx, a.X - clip.MinX, ref t0, ref t1)
            || !ClipTest(dx, clip.MaxX - a.X, ref t0, ref t1)
            || !ClipTest(-dy, a.Y - clip.MinY, ref t0, ref t1)
            || !ClipTest(dy, clip.MaxY - a.Y, ref t0, ref t1))
        {
            outA = default;
            outB = default;
            return false;
        }
        outA = new ScenePoint(a.X + t0 * dx, a.Y + t0 * dy);
        outB = new ScenePoint(a.X + t1 * dx, a.Y + t1 * dy);
        if (!IsFinite(outA) || !IsFinite(outB))
            return false;
        return true;
    }

    private static bool ClipTest(double p, double q, ref double t0, ref double t1)
    {
        if (p == 0)
            return q >= 0;
        var r = q / p;
        if (p < 0)
        {
            if (r > t1) return false;
            if (r > t0) t0 = r;
        }
        else
        {
            if (r < t0) return false;
            if (r < t1) t1 = r;
        }
        return true;
    }

    private static ScenePoint IntersectX(ScenePoint a, ScenePoint b, double x)
    {
        var dx = b.X - a.X;
        if (dx == 0) return new ScenePoint(x, a.Y);
        var t = (x - a.X) / dx;
        return new ScenePoint(x, a.Y + t * (b.Y - a.Y));
    }

    private static ScenePoint IntersectY(ScenePoint a, ScenePoint b, double y)
    {
        var dy = b.Y - a.Y;
        if (dy == 0) return new ScenePoint(a.X, y);
        var t = (y - a.Y) / dy;
        return new ScenePoint(a.X + t * (b.X - a.X), y);
    }

    private static bool IsFinite(ScenePoint point)
        => double.IsFinite(point.X) && double.IsFinite(point.Y);

    private static bool Same(ScenePoint left, ScenePoint right)
        => left.X == right.X && left.Y == right.Y;

    private static SceneBounds UnionLineBounds(IReadOnlyList<ScenePolyline> lines)
    {
        var bounds = SceneBounds.Empty;
        foreach (var line in lines)
            bounds = SceneBounds.Union(bounds, SceneBounds.FromPoints(line.Vertices));
        return bounds;
    }

    private static SceneBounds UnionPolygonBounds(IReadOnlyList<ScenePolygonRings> polygons)
    {
        var bounds = SceneBounds.Empty;
        foreach (var polygon in polygons)
            foreach (var ring in polygon.Rings)
                bounds = SceneBounds.Union(bounds, SceneBounds.FromPoints(ring.Vertices));
        return bounds;
    }
}