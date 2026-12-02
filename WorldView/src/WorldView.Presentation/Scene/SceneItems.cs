using System;

namespace WorldView.Presentation.Scene;

/// <summary>
/// Common read-only scene item contract. Presentation-only records and formal content
/// classes share this interface without imposing one inheritance shape on both.
/// </summary>
public interface SceneItem
{
    string ItemId { get; }
    SceneContentFingerprint ContentFingerprint { get; }
}

/// <summary>Presentation-only neutral background item; record value equality is preserved.</summary>
public sealed record BlankBackgroundItem : SceneItem
{
    public string ItemId { get; }
    public string NeutralBackgroundToken { get; }
    public SceneContentFingerprint ContentFingerprint { get; }

    public BlankBackgroundItem(string itemId, string neutralBackgroundToken)
    {
        if (string.IsNullOrWhiteSpace(itemId))
            throw new ArgumentException("Scene item ID cannot be blank.", nameof(itemId));
        if (string.IsNullOrWhiteSpace(neutralBackgroundToken))
            throw new ArgumentException("Neutral background token cannot be blank.", nameof(neutralBackgroundToken));
        ItemId = itemId;
        NeutralBackgroundToken = neutralBackgroundToken;
        ContentFingerprint = SceneContentFingerprint.ComputeBackground(neutralBackgroundToken);
    }
}

/// <summary>Common immutable contract for formal Map Initial State content items.</summary>
public abstract class SceneContentItem : SceneItem
{
    public string ItemId { get; }
    public SceneItemSource Source { get; }
    public SceneStyle Style { get; }
    public SceneBounds GeometryBounds { get; }
    public SceneBounds RenderBounds { get; }
    public SceneContentFingerprint ContentFingerprint { get; }

    protected SceneContentItem(
        string kind,
        SceneItemSource source,
        SceneStyle style,
        SceneBounds geometryBounds,
        double renderMargin,
        SceneContentFingerprint contentFingerprint)
    {
        Source = source ?? throw new ArgumentNullException(nameof(source));
        Style = style ?? throw new ArgumentNullException(nameof(style));
        if (!geometryBounds.HasContent)
            throw new ArgumentException("Content item geometry bounds cannot be Empty.", nameof(geometryBounds));
        if (!contentFingerprint.IsValid)
            throw new ArgumentException("Content item fingerprint must be valid.", nameof(contentFingerprint));
        var expectedObjectType = kind switch
        {
            "point" => "point_of_interest",
            "line" => "river",
            "polygon" => "landmass",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), "Unknown V1 scene content item kind."),
        };
        if (!string.Equals(source.ObjectTypeKey, expectedObjectType, StringComparison.Ordinal))
            throw new ArgumentException($"A {kind} item requires ObjectTypeKey '{expectedObjectType}'.", nameof(source));
        ItemId = CreateItemId(kind, source);
        GeometryBounds = geometryBounds;
        RenderBounds = geometryBounds.Expand(renderMargin);
        ContentFingerprint = contentFingerprint;
    }

    public override bool Equals(object? other)
        => other is SceneContentItem item
            && GetType() == item.GetType()
            && string.Equals(ItemId, item.ItemId, StringComparison.Ordinal)
            && ContentFingerprint == item.ContentFingerprint;

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(ItemId);

    private static string CreateItemId(string kind, SceneItemSource source)
        => $"scene.item.{kind}.v1/{source.MapId:D}/{source.ObjectIdentityId:D}/{source.GeometryComponentId:D}";
}

/// <summary>POI location projected as one Point item.</summary>
public sealed class ScenePointItem : SceneContentItem
{
    public ScenePoint Position { get; }

    public ScenePointItem(SceneItemSource source, ScenePoint position, SceneStyle style)
        : base(
            "point",
            source,
            style,
            SceneBounds.FromCorners(position.X, position.Y, position.X, position.Y),
            GetRenderMargin(style),
            SceneContentFingerprint.ComputePoint(position, style))
    {
        Position = position;
    }

    private static double GetRenderMargin(SceneStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);
        if (style.MarkerRadius <= 0)
            throw new ArgumentException("Point item style requires a positive marker radius.", nameof(style));
        return style.MarkerRadius + (style.StrokeColor is null ? 0 : style.StrokeWidth / 2);
    }
}

/// <summary>River centerline projected as one Line item, regardless of part count.</summary>
public sealed class SceneLineItem : SceneContentItem
{
    private readonly System.Collections.Immutable.ImmutableArray<ScenePolyline> _parts;
    public System.Collections.Generic.IReadOnlyList<ScenePolyline> Parts => _parts;

    public SceneLineItem(SceneItemSource source, System.Collections.Generic.IEnumerable<ScenePolyline> parts, SceneStyle style)
        : this(source, CopyParts(parts), style)
    {
    }

    private SceneLineItem(SceneItemSource source, System.Collections.Immutable.ImmutableArray<ScenePolyline> parts, SceneStyle style)
        : base("line", source, style, GetBounds(parts), GetRenderMargin(style), SceneContentFingerprint.ComputeLine(parts, style))
    {
        _parts = parts;
    }

    private static System.Collections.Immutable.ImmutableArray<ScenePolyline> CopyParts(System.Collections.Generic.IEnumerable<ScenePolyline> parts)
    {
        ArgumentNullException.ThrowIfNull(parts);
        var result = System.Collections.Immutable.ImmutableArray.CreateRange(parts);
        if (result.Length == 0 || System.Linq.Enumerable.Any(result, static part => part is null))
            throw new ArgumentException("Line item requires at least one non-null part.", nameof(parts));
        return result;
    }

    private static SceneBounds GetBounds(System.Collections.Immutable.ImmutableArray<ScenePolyline> parts)
    {
        var bounds = SceneBounds.Empty;
        foreach (var part in parts)
            bounds = SceneBounds.Union(bounds, part.Bounds);
        return bounds;
    }

    private static double GetRenderMargin(SceneStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);
        if (style.MarkerRadius != 0 || style.FillColor is not null)
            throw new ArgumentException("Line item style cannot have fill or marker radius.", nameof(style));
        return style.StrokeColor is null ? 0 : style.StrokeWidth / 2;
    }
}

/// <summary>Landmass extent projected as one Polygon item, regardless of polygon/ring count.</summary>
public sealed class ScenePolygonItem : SceneContentItem
{
    private readonly System.Collections.Immutable.ImmutableArray<ScenePolygonRings> _polygons;
    public System.Collections.Generic.IReadOnlyList<ScenePolygonRings> Polygons => _polygons;

    public ScenePolygonItem(SceneItemSource source, System.Collections.Generic.IEnumerable<ScenePolygonRings> polygons, SceneStyle style)
        : this(source, CopyPolygons(polygons), style)
    {
    }

    private ScenePolygonItem(SceneItemSource source, System.Collections.Immutable.ImmutableArray<ScenePolygonRings> polygons, SceneStyle style)
        : base("polygon", source, style, GetBounds(polygons), GetRenderMargin(style), SceneContentFingerprint.ComputePolygon(polygons, style))
    {
        if (style.FillColor is null && style.StrokeColor is null)
            throw new ArgumentException("Polygon item requires fill or stroke.", nameof(style));
        _polygons = polygons;
    }

    private static System.Collections.Immutable.ImmutableArray<ScenePolygonRings> CopyPolygons(System.Collections.Generic.IEnumerable<ScenePolygonRings> polygons)
    {
        ArgumentNullException.ThrowIfNull(polygons);
        var result = System.Collections.Immutable.ImmutableArray.CreateRange(polygons);
        if (result.Length == 0 || System.Linq.Enumerable.Any(result, static polygon => polygon is null))
            throw new ArgumentException("Polygon item requires at least one non-null polygon.", nameof(polygons));
        return result;
    }

    private static SceneBounds GetBounds(System.Collections.Immutable.ImmutableArray<ScenePolygonRings> polygons)
    {
        var bounds = SceneBounds.Empty;
        foreach (var polygon in polygons)
            bounds = SceneBounds.Union(bounds, polygon.Bounds);
        return bounds;
    }

    private static double GetRenderMargin(SceneStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);
        if (style.MarkerRadius != 0)
            throw new ArgumentException("Polygon item style cannot have a marker radius.", nameof(style));
        return style.StrokeColor is null ? 0 : style.StrokeWidth / 2;
    }
}

/// <summary>Stable scene item IDs.</summary>
public static class SceneItemIds
{
    public const string BlankBackground = "scene.item.background.neutral.v1";
}

/// <summary>Built-in neutral blank-scene background token.</summary>
public static class NeutralBackgroundTokens
{
    public const string BuiltinNeutralV1 = "builtin-neutral-background/v1";
}
