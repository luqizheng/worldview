using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace WorldView.Presentation.Scene;

/// <summary>Map-space binary64 coordinate. Owning geometry containers enforce finiteness.</summary>
public readonly record struct ScenePoint(double X, double Y);

/// <summary>Renderer-neutral sRGB byte color.</summary>
public readonly record struct SceneColor(byte R, byte G, byte B, byte A);

/// <summary>
/// Immutable map-space axis-aligned bounds. default(SceneBounds) is the unique Empty value.
/// </summary>
public readonly record struct SceneBounds
{
    private readonly bool _hasContent;

    private SceneBounds(bool hasContent, double minX, double minY, double maxX, double maxY)
    {
        _hasContent = hasContent;
        MinX = minX;
        MinY = minY;
        MaxX = maxX;
        MaxY = maxY;
    }

    public static SceneBounds Empty => default;
    public bool HasContent => _hasContent;
    public bool IsEmpty => !_hasContent;
    public double MinX { get; }
    public double MinY { get; }
    public double MaxX { get; }
    public double MaxY { get; }

    public static SceneBounds FromCorners(double minX, double minY, double maxX, double maxY)
    {
        if (!double.IsFinite(minX) || !double.IsFinite(minY) || !double.IsFinite(maxX) || !double.IsFinite(maxY))
            throw new ArgumentOutOfRangeException(nameof(minX), "Scene bounds coordinates must be finite.");
        if (minX > maxX || minY > maxY)
            throw new ArgumentException("Scene bounds corners must not be inverted.");
        return new SceneBounds(true, minX, minY, maxX, maxY);
    }

    public static SceneBounds FromPoints(IReadOnlyList<ScenePoint> points)
    {
        ArgumentNullException.ThrowIfNull(points);
        if (points.Count == 0)
            throw new ArgumentException("At least one point is required.", nameof(points));

        var first = points[0];
        EnsureFinite(first);
        var minX = first.X;
        var minY = first.Y;
        var maxX = first.X;
        var maxY = first.Y;
        for (var i = 1; i < points.Count; i++)
        {
            var point = points[i];
            EnsureFinite(point);
            minX = Math.Min(minX, point.X);
            minY = Math.Min(minY, point.Y);
            maxX = Math.Max(maxX, point.X);
            maxY = Math.Max(maxY, point.Y);
        }
        return FromCorners(minX, minY, maxX, maxY);
    }

    public SceneBounds Expand(double margin)
    {
        if (!double.IsFinite(margin) || margin < 0)
            throw new ArgumentOutOfRangeException(nameof(margin), "Margin must be finite and non-negative.");
        if (IsEmpty || margin == 0)
            return this;

        var minX = double.BitDecrement(MinX - margin);
        var minY = double.BitDecrement(MinY - margin);
        var maxX = double.BitIncrement(MaxX + margin);
        var maxY = double.BitIncrement(MaxY + margin);
        return FromCorners(minX, minY, maxX, maxY);
    }

    /// <summary>
    /// Inclusive map-space rectangle overlap test（PRA-03 G2 契约）。
    /// 边界相接（touch）算命中；任一方为 Empty 时恒为 false。
    /// 这是空间索引候选查询的唯一重叠语义入口；false negative 不可接受，
    /// 因此比较采用闭区间语义（≤ / ≥）。
    /// </summary>
    public bool Overlaps(SceneBounds other)
    {
        if (IsEmpty || other.IsEmpty)
            return false;
        return MinX <= other.MaxX
            && other.MinX <= MaxX
            && MinY <= other.MaxY
            && other.MinY <= MaxY;
    }

    public static SceneBounds Union(SceneBounds left, SceneBounds right)
    {
        if (left.IsEmpty) return right;
        if (right.IsEmpty) return left;
        return FromCorners(
            Math.Min(left.MinX, right.MinX),
            Math.Min(left.MinY, right.MinY),
            Math.Max(left.MaxX, right.MaxX),
            Math.Max(left.MaxY, right.MaxY));
    }

    private static void EnsureFinite(ScenePoint point)
    {
        if (!double.IsFinite(point.X) || !double.IsFinite(point.Y))
            throw new ArgumentOutOfRangeException(nameof(point), "Scene coordinates must be finite.");
    }
}

/// <summary>Immutable polyline component; collection equality is intentionally reference identity.</summary>
public sealed class ScenePolyline
{
    private readonly ImmutableArray<ScenePoint> _vertices;

    public IReadOnlyList<ScenePoint> Vertices => _vertices;

    public ScenePolyline(IEnumerable<ScenePoint> vertices)
    {
        ArgumentNullException.ThrowIfNull(vertices);
        var owned = vertices.ToImmutableArray();
        if (owned.Length < 2)
            throw new ArgumentException("A polyline requires at least two vertices.", nameof(vertices));
        foreach (var point in owned)
            EnsureFinite(point);
        _vertices = owned;
    }

    internal SceneBounds Bounds => SceneBounds.FromPoints(_vertices);

    private static void EnsureFinite(ScenePoint point)
    {
        if (!double.IsFinite(point.X) || !double.IsFinite(point.Y))
            throw new ArgumentOutOfRangeException(nameof(point), "Scene coordinates must be finite.");
    }
}

/// <summary>Immutable polygon ring; closure is implicit and the first vertex is not repeated.</summary>
public sealed class SceneRing
{
    private readonly ImmutableArray<ScenePoint> _vertices;

    public IReadOnlyList<ScenePoint> Vertices => _vertices;

    public SceneRing(IEnumerable<ScenePoint> vertices)
    {
        ArgumentNullException.ThrowIfNull(vertices);
        var owned = vertices.ToImmutableArray();
        if (owned.Length < 3)
            throw new ArgumentException("A ring requires at least three vertices.", nameof(vertices));
        foreach (var point in owned)
        {
            if (!double.IsFinite(point.X) || !double.IsFinite(point.Y))
                throw new ArgumentOutOfRangeException(nameof(vertices), "Scene coordinates must be finite.");
        }
        if (owned.Distinct().Count() < 3)
            throw new ArgumentException("A ring requires at least three distinct vertices.", nameof(vertices));
        if (owned.Length > 3 && owned[0] == owned[^1])
            throw new ArgumentException("Ring closure is implicit; the first vertex must not be repeated at the end.", nameof(vertices));
        _vertices = owned;
    }

    internal SceneBounds Bounds => SceneBounds.FromPoints(_vertices);
}

/// <summary>
/// One polygon: an ordered ring set. The renderer draws all rings of one polygon into a
/// single path filled with EvenOdd parity (Desktop MapSceneRenderer.DrawPolygonItem), so
/// nested rings alternate filled/unfilled by nesting depth — ring order carries no fixed
/// "exterior/holes" meaning. (The former "ring zero is exterior and remaining rings are
/// holes" wording was stale; corrected per PRA-03 G0 finding N3 — documentation-only change.)
/// </summary>
public sealed class ScenePolygonRings
{
    private readonly ImmutableArray<SceneRing> _rings;

    public IReadOnlyList<SceneRing> Rings => _rings;

    public ScenePolygonRings(IEnumerable<SceneRing> rings)
    {
        ArgumentNullException.ThrowIfNull(rings);
        var owned = rings.ToImmutableArray();
        if (owned.Length == 0 || owned.Any(static ring => ring is null))
            throw new ArgumentException("A polygon requires at least one non-null ring.", nameof(rings));
        _rings = owned;
    }

    internal SceneBounds Bounds
    {
        get
        {
            var bounds = SceneBounds.Empty;
            foreach (var ring in _rings)
                bounds = SceneBounds.Union(bounds, ring.Bounds);
            return bounds;
        }
    }
}

/// <summary>Immutable renderer-neutral style value.</summary>
public sealed record SceneStyle
{
    public SceneColor? FillColor { get; }
    public SceneColor? StrokeColor { get; }
    public double StrokeWidth { get; }
    public double MarkerRadius { get; }

    public SceneStyle(SceneColor? fillColor, SceneColor? strokeColor, double strokeWidth, double markerRadius)
    {
        if (!double.IsFinite(strokeWidth) || strokeWidth < 0)
            throw new ArgumentOutOfRangeException(nameof(strokeWidth));
        if (!double.IsFinite(markerRadius) || markerRadius < 0)
            throw new ArgumentOutOfRangeException(nameof(markerRadius));
        if ((strokeColor is null) != (strokeWidth == 0))
            throw new ArgumentException("StrokeWidth must be positive exactly when StrokeColor is present.");
        FillColor = fillColor;
        StrokeColor = strokeColor;
        StrokeWidth = strokeWidth;
        MarkerRadius = markerRadius;
    }
}

/// <summary>Immutable provenance from one projected component of an Initial State revision.</summary>
public sealed record SceneItemSource
{
    public Guid MapId { get; }
    public Guid ObjectIdentityId { get; }
    public Guid GeometryComponentId { get; }
    public Guid RevisionId { get; }
    public string ObjectTypeKey { get; }

    public SceneItemSource(Guid mapId, Guid objectIdentityId, Guid geometryComponentId, Guid revisionId, string objectTypeKey)
    {
        if (mapId == Guid.Empty || objectIdentityId == Guid.Empty || geometryComponentId == Guid.Empty || revisionId == Guid.Empty)
            throw new ArgumentException("Scene item provenance GUIDs must be non-empty.");
        if (objectTypeKey is not ("point_of_interest" or "river" or "landmass"))
            throw new ArgumentException("ObjectTypeKey must be one of the V1 content keys: point_of_interest, river or landmass.", nameof(objectTypeKey));
        MapId = mapId;
        ObjectIdentityId = objectIdentityId;
        GeometryComponentId = geometryComponentId;
        RevisionId = revisionId;
        ObjectTypeKey = objectTypeKey;
    }
}
