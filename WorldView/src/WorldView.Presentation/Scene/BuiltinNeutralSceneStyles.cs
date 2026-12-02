namespace WorldView.Presentation.Scene;

/// <summary>
/// Immutable STYLE-01 V1 palette values. These are simple value presets, not a mutable
/// style registry; the style token remains the identity/version authority.
/// </summary>
public static class BuiltinNeutralSceneStyles
{
    public static readonly SceneStyle PoiPoint = new(
        new SceneColor(231, 184, 91, 255),
        new SceneColor(70, 82, 94, 255),
        strokeWidth: 0.30,
        markerRadius: 1.25);

    public static readonly SceneStyle RiverLine = new(
        fillColor: null,
        new SceneColor(86, 140, 175, 255),
        strokeWidth: 0.55,
        markerRadius: 0);

    public static readonly SceneStyle LandmassPolygon = new(
        new SceneColor(213, 222, 208, 255),
        new SceneColor(122, 135, 116, 255),
        strokeWidth: 0.35,
        markerRadius: 0);
}
