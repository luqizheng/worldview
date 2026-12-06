using System;
using SkiaSharp;

namespace WorldView.Desktop.Rendering;

/// <summary>Physical device-pixel coordinate, created only at the Skia boundary.</summary>
internal readonly record struct DevicePixel(float X, float Y)
{
    internal static DevicePixel FromLogical(ViewportLogicalPixel logical, double renderScaling)
    {
        if (!double.IsFinite(renderScaling) || renderScaling <= 0)
            throw new ArgumentOutOfRangeException(nameof(renderScaling), "Render scaling must be finite and positive.");

        var x = (float)(logical.X * renderScaling);
        var y = (float)(logical.Y * renderScaling);
        if (!float.IsFinite(x) || !float.IsFinite(y))
            throw new ArgumentOutOfRangeException(nameof(logical), "Logical-to-device conversion exceeded finite device-pixel range.");
        return new DevicePixel(x, y);
    }

    /// <summary>
    /// Converts a map-space length through zoom and DPI scaling, narrowing only after the
    /// complete device-pixel value has been checked for finite float representability.
    /// </summary>
    internal static float FromMapLength(double mapLength, double zoom, double renderScaling)
    {
        if (!double.IsFinite(mapLength) || mapLength < 0)
            throw new ArgumentOutOfRangeException(nameof(mapLength), "Map length must be finite and non-negative.");
        if (!double.IsFinite(zoom) || zoom <= 0)
            throw new ArgumentOutOfRangeException(nameof(zoom), "Zoom must be finite and positive.");
        if (!double.IsFinite(renderScaling) || renderScaling <= 0)
            throw new ArgumentOutOfRangeException(nameof(renderScaling), "Render scaling must be finite and positive.");

        var logicalLength = mapLength * zoom;
        if (!double.IsFinite(logicalLength))
            throw new ArgumentOutOfRangeException(nameof(mapLength), "Map-length zoom conversion overflowed.");

        var deviceLength = logicalLength * renderScaling;
        if (!double.IsFinite(deviceLength) || deviceLength > float.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(mapLength), "Map-length conversion exceeded finite device-pixel range.");

        var narrowed = (float)deviceLength;
        if (!float.IsFinite(narrowed))
            throw new ArgumentOutOfRangeException(nameof(mapLength), "Map-length conversion exceeded finite device-pixel range.");
        return narrowed;
    }

    /// <summary>
    /// Non-throwing rendering probe for map-space lengths. Invalid or unrepresentable
    /// values are reported to the renderer so one malformed style cannot escape the
    /// Avalonia render callback.
    /// </summary>
    internal static bool TryFromMapLength(double mapLength, double zoom, double renderScaling, out float deviceLength)
    {
        deviceLength = 0;
        if (!double.IsFinite(mapLength) || mapLength < 0
            || !double.IsFinite(zoom) || zoom <= 0
            || !double.IsFinite(renderScaling) || renderScaling <= 0)
            return false;

        var logicalLength = mapLength * zoom;
        if (!double.IsFinite(logicalLength))
            return false;

        var scaledLength = logicalLength * renderScaling;
        if (!double.IsFinite(scaledLength) || scaledLength > float.MaxValue)
            return false;

        var narrowed = (float)scaledLength;
        if (!float.IsFinite(narrowed))
            return false;

        deviceLength = narrowed;
        return true;
    }

    internal SKPoint ToSkPoint() => new(X, Y);
}
