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

    internal SKPoint ToSkPoint() => new(X, Y);
}
