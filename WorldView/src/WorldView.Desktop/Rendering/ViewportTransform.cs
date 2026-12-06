using System;

using WorldView.Presentation.Scene;

namespace WorldView.Desktop.Rendering;

/// <summary>Viewport-relative logical pixel position (DIP), never a Map coordinate.</summary>
internal readonly record struct ViewportLogicalPixel(double X, double Y);

/// <summary>Delta measured in viewport-relative logical pixels (DIP).</summary>
internal readonly record struct ViewportLogicalDelta(double X, double Y);

/// <summary>
/// Immutable viewport camera in world units. CenterX/CenterY identify the world point
/// at the viewport center; Zoom is logical pixels per world unit.
/// </summary>
internal readonly record struct ViewportCamera(double CenterX, double CenterY, double Zoom)
{
    public static ViewportCamera Default => new(0, 0, 1);
}

/// <summary>
/// Pure world/logical-pixel transform for a single viewport. DPI is deliberately not
/// included: Avalonia pointer coordinates and control bounds are both logical pixels.
/// Render scaling is applied only at the Skia boundary.
/// </summary>
internal readonly struct ViewportTransform
{
    private readonly ViewportCamera _camera;
    private readonly double _width;
    private readonly double _height;

    public ViewportTransform(ViewportCamera camera, double width, double height)
    {
        if (!double.IsFinite(camera.CenterX) || !double.IsFinite(camera.CenterY))
            throw new ArgumentOutOfRangeException(nameof(camera), "Camera center must be finite.");
        if (!double.IsFinite(camera.Zoom) || camera.Zoom <= 0)
            throw new ArgumentOutOfRangeException(nameof(camera), "Zoom must be finite and positive.");
        if (!double.IsFinite(width) || width < 0)
            throw new ArgumentOutOfRangeException(nameof(width));
        if (!double.IsFinite(height) || height < 0)
            throw new ArgumentOutOfRangeException(nameof(height));

        _camera = camera;
        _width = width;
        _height = height;
    }

    public ViewportLogicalPixel WorldToScreen(ScenePoint world)
    {
        EnsureFinite(world, nameof(world));
        var screen = new ViewportLogicalPixel(
            (_width / 2) + (world.X - _camera.CenterX) * _camera.Zoom,
            (_height / 2) + (world.Y - _camera.CenterY) * _camera.Zoom);
        EnsureFinite(screen, nameof(world));
        return screen;
    }

    public ScenePoint ScreenToWorld(ViewportLogicalPixel screen)
    {
        EnsureFinite(screen, nameof(screen));
        var world = new ScenePoint(
            _camera.CenterX + (screen.X - _width / 2) / _camera.Zoom,
            _camera.CenterY + (screen.Y - _height / 2) / _camera.Zoom);
        EnsureFinite(world, nameof(screen));
        return world;
    }

    /// <summary>Move the camera by a pointer delta expressed in logical pixels.</summary>
    public ViewportCamera Pan(ViewportLogicalDelta screenDelta)
    {
        EnsureFinite(screenDelta, nameof(screenDelta));
        var camera = _camera with
        {
            CenterX = _camera.CenterX - screenDelta.X / _camera.Zoom,
            CenterY = _camera.CenterY - screenDelta.Y / _camera.Zoom
        };
        EnsureFinite(camera);
        return camera;
    }

    /// <summary>Change zoom while keeping the world point under the pointer stationary.</summary>
    public ViewportCamera ZoomAt(ViewportLogicalPixel screenAnchor, double zoomFactor)
    {
        if (!double.IsFinite(zoomFactor) || zoomFactor <= 0)
            throw new ArgumentOutOfRangeException(nameof(zoomFactor));

        var anchorWorld = ScreenToWorld(screenAnchor);
        var nextZoom = _camera.Zoom * zoomFactor;
        if (!double.IsFinite(nextZoom) || nextZoom <= 0)
            throw new ArgumentOutOfRangeException(nameof(zoomFactor), "Resulting zoom must be finite and positive.");

        var camera = new ViewportCamera(
            anchorWorld.X - (screenAnchor.X - _width / 2) / nextZoom,
            anchorWorld.Y - (screenAnchor.Y - _height / 2) / nextZoom,
            nextZoom);
        EnsureFinite(camera);
        return camera;
    }

    private static void EnsureFinite(ScenePoint point, string parameterName)
    {
        if (!double.IsFinite(point.X) || !double.IsFinite(point.Y))
        {
            throw new ArgumentOutOfRangeException(parameterName, "Map coordinates must be finite.");
        }
    }

    private static void EnsureFinite(ViewportLogicalPixel point, string parameterName)
    {
        if (!double.IsFinite(point.X) || !double.IsFinite(point.Y))
        {
            throw new ArgumentOutOfRangeException(parameterName, "Coordinates must be finite.");
        }
    }

    private static void EnsureFinite(ViewportLogicalDelta point, string parameterName)
    {
        if (!double.IsFinite(point.X) || !double.IsFinite(point.Y))
        {
            throw new ArgumentOutOfRangeException(parameterName, "Coordinates must be finite.");
        }
    }

    private static void EnsureFinite(ViewportCamera camera)
    {
        if (!double.IsFinite(camera.CenterX) || !double.IsFinite(camera.CenterY)
            || !double.IsFinite(camera.Zoom) || camera.Zoom <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(camera), "Camera values must remain finite and zoom must be positive.");
        }
    }
}
