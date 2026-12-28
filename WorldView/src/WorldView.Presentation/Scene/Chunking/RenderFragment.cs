using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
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
    private readonly ImmutableArray<ScenePolyline> _derivedLines;
    private readonly ImmutableArray<ScenePolygonRings> _derivedPolygons;

    public string FragmentId { get; }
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
        string fragmentId,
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
        ScenePoint? derivedPoint,
        IEnumerable<ScenePolyline>? derivedLines,
        IEnumerable<ScenePolygonRings>? derivedPolygons,
        SceneBounds derivedBounds,
        int derivedVertexCount)
    {
        FragmentId = fragmentId ?? throw new ArgumentNullException(nameof(fragmentId));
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
        DerivedPoint = derivedPoint;
        _derivedLines = derivedLines is null ? ImmutableArray<ScenePolyline>.Empty : derivedLines.ToImmutableArray();
        _derivedPolygons = derivedPolygons is null ? ImmutableArray<ScenePolygonRings>.Empty : derivedPolygons.ToImmutableArray();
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
                var id = ComputeFragmentId(address, point, lodSelection, isLargeFeature, clipBounds, ordinal: 0);
                return new RenderFragment(
                    id, address, SceneLayerIds.MapGeometry, point, RenderItemKind.Point,
                    lodSelection.PolicyVersion, lodSelection.Level, lodSelection.RepresentationVersion,
                    ClipAlgorithmVersion, ordinal: 0, isLargeFeature,
                    derivedPoint: point.Position, derivedLines: null, derivedPolygons: null,
                    derivedBounds: point.GeometryBounds, derivedVertexCount: 1);
            }
            case SceneLineItem line:
            {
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
                var id = ComputeFragmentId(address, line, lodSelection, isLargeFeature, clipBounds, ordinal: 0);
                return new RenderFragment(
                    id, address, SceneLayerIds.MapGeometry, line, RenderItemKind.Line,
                    lodSelection.PolicyVersion, lodSelection.Level, lodSelection.RepresentationVersion,
                    ClipAlgorithmVersion, ordinal: 0, isLargeFeature,
                    derivedPoint: null, derivedLines: clipped, derivedPolygons: null,
                    derivedBounds: bounds, derivedVertexCount: vertexCount);
            }
            case ScenePolygonItem polygon:
            {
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
                var id = ComputeFragmentId(address, polygon, lodSelection, isLargeFeature, clipBounds, ordinal: 0);
                return new RenderFragment(
                    id, address, SceneLayerIds.MapGeometry, polygon, RenderItemKind.Polygon,
                    lodSelection.PolicyVersion, lodSelection.Level, lodSelection.RepresentationVersion,
                    ClipAlgorithmVersion, ordinal: 0, isLargeFeature,
                    derivedPoint: null, derivedLines: null, derivedPolygons: clippedPolygons,
                    derivedBounds: bounds, derivedVertexCount: vertexCount);
            }
            default:
                return null;
        }
    }

    private static string ComputeFragmentId(
        ChunkAddress address,
        SceneContentItem item,
        LodSelection lodSelection,
        bool isLargeFeature,
        SceneBounds clipBounds,
        int ordinal)
    {
        var builder = new StringBuilder();
        builder.Append("pra05-fragment-v1");
        Append(builder, address.ToString());
        Append(builder, item.ItemId);
        Append(builder, item.ContentFingerprint.ToString());
        Append(builder, lodSelection.PolicyVersion);
        Append(builder, ((int)lodSelection.Level).ToString(CultureInfo.InvariantCulture));
        Append(builder, lodSelection.RepresentationVersion);
        Append(builder, ClipAlgorithmVersion);
        Append(builder, ordinal.ToString(CultureInfo.InvariantCulture));
        if (isLargeFeature)
        {
            Append(builder, "large-feature");
            Append(builder, FormattableString.Invariant($"{clipBounds.MinX:R},{clipBounds.MinY:R},{clipBounds.MaxX:R},{clipBounds.MaxY:R}"));
        }
        else
        {
            Append(builder, "chunk");
        }
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString()));
        return "pra05.fragment.v1/" + Convert.ToHexString(hash).ToLowerInvariant();

        static void Append(StringBuilder target, string value)
        {
            target.Append('\u001f');
            target.Append(value.Length.ToString(CultureInfo.InvariantCulture));
            target.Append(':');
            target.Append(value);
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