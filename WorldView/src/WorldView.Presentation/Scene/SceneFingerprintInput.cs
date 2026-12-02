using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace WorldView.Presentation.Scene;

/// <summary>Closed content-kind discriminator for canonical scene fingerprints.</summary>
public enum SceneFingerprintKind : byte
{
    Point = 1,
    Line = 2,
    Polygon = 3,
    Background = 16,
}

/// <summary>
/// Immutable, typed input to the SceneContentFingerprint canonical encoder.
/// Geometry collections are copied into immutable arrays at construction.
/// </summary>
public readonly struct SceneFingerprintInput
{
    private readonly ImmutableArray<ScenePolyline> _parts;
    private readonly ImmutableArray<ScenePolygonRings> _polygons;

    public SceneFingerprintKind Kind { get; }
    public ScenePoint Position { get; }
    public SceneStyle? Style { get; }
    public IReadOnlyList<ScenePolyline> Parts => _parts.IsDefault ? ImmutableArray<ScenePolyline>.Empty : _parts;
    public IReadOnlyList<ScenePolygonRings> Polygons => _polygons.IsDefault ? ImmutableArray<ScenePolygonRings>.Empty : _polygons;
    public string? BackgroundToken { get; }

    private SceneFingerprintInput(
        SceneFingerprintKind kind,
        ScenePoint position,
        SceneStyle? style,
        ImmutableArray<ScenePolyline> parts,
        ImmutableArray<ScenePolygonRings> polygons,
        string? backgroundToken)
    {
        Kind = kind;
        Position = position;
        Style = style;
        _parts = parts;
        _polygons = polygons;
        BackgroundToken = backgroundToken;
    }

    public static SceneFingerprintInput ForPoint(ScenePoint position, SceneStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);
        return new SceneFingerprintInput(SceneFingerprintKind.Point, position, style,
            ImmutableArray<ScenePolyline>.Empty, ImmutableArray<ScenePolygonRings>.Empty, null);
    }

    public static SceneFingerprintInput ForLine(IEnumerable<ScenePolyline> parts, SceneStyle style)
    {
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentNullException.ThrowIfNull(style);
        var owned = parts.ToImmutableArray();
        if (owned.Length == 0 || owned.Any(static part => part is null))
            throw new ArgumentException("Line fingerprint input requires at least one non-null part.", nameof(parts));
        return new SceneFingerprintInput(SceneFingerprintKind.Line, default, style,
            owned, ImmutableArray<ScenePolygonRings>.Empty, null);
    }

    public static SceneFingerprintInput ForPolygon(IEnumerable<ScenePolygonRings> polygons, SceneStyle style)
    {
        ArgumentNullException.ThrowIfNull(polygons);
        ArgumentNullException.ThrowIfNull(style);
        var owned = polygons.ToImmutableArray();
        if (owned.Length == 0 || owned.Any(static polygon => polygon is null))
            throw new ArgumentException("Polygon fingerprint input requires at least one non-null polygon.", nameof(polygons));
        return new SceneFingerprintInput(SceneFingerprintKind.Polygon, default, style,
            ImmutableArray<ScenePolyline>.Empty, owned, null);
    }

    public static SceneFingerprintInput ForBackground(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
            throw new ArgumentException("Background token cannot be blank.", nameof(token));
        return new SceneFingerprintInput(SceneFingerprintKind.Background, default, null,
            ImmutableArray<ScenePolyline>.Empty, ImmutableArray<ScenePolygonRings>.Empty, token);
    }
}
