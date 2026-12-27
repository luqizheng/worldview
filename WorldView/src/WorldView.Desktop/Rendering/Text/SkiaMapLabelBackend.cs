using System;
using System.Collections.Generic;
using Avalonia.Media;
using SkiaSharp;
using WorldView.Presentation.Text;

namespace WorldView.Desktop.Rendering.Text;

/// <summary>Pinned raster/backend policy constants (cache keys include the version).</summary>
internal static class MapLabelRasterPolicy
{
    public const string Version = "pra04-raster-skia-v1";
}

/// <summary>
/// Skia positioned-glyph-run payload for one placed label, cached per device raster key.
/// Blob draw offsets are stored relative to the label text origin so the same raster can be
/// drawn at any screen position (pan, zoom-independent move); the device origin is applied at
/// draw time and never baked into the cached payload.
/// </summary>
internal sealed class RasterizedLabel : IDisposable
{
    private readonly SKTextBlob[] _blobs;
    private readonly float[] _drawX;
    private readonly float[] _drawY;

    internal RasterizedLabel(SKTextBlob[] blobs, float[] drawX, float[] drawY, SKColor color, long estimatedBytes)
    {
        _blobs = blobs;
        _drawX = drawX;
        _drawY = drawY;
        Color = color;
        EstimatedBytes = estimatedBytes;
    }

    public SKColor Color { get; }
    public long EstimatedBytes { get; }
    public int RunCount => _blobs.Length;

    internal SKTextBlob BlobAt(int index) => _blobs[index];
    internal float DrawXAt(int index) => _drawX[index];
    internal float DrawYAt(int index) => _drawY[index];

    public void Dispose()
    {
        for (var i = 0; i < _blobs.Length; i++)
            _blobs[i]?.Dispose();
    }
}

/// <summary>
/// PRA-04 P5 Option B glyph backend: rebuilds Skia text blobs from the immutable shaped DTOs with
/// positioned runs (glyph ids from shaping, advances/offsets from shaping — never re-shaped and
/// never reordered) at the device raster scale. SKTextBlobs are retained by the raster cache and
/// disposed on eviction/dispose.
/// </summary>
internal sealed class SkiaMapLabelBackend : IDisposable
{
    private readonly PinnedMapFonts _fonts;
    private readonly Dictionary<string, SKTypeface> _skTypefaces = new(StringComparer.Ordinal);
    private bool _disposed;

    public SkiaMapLabelBackend(PinnedMapFonts fonts)
    {
        _fonts = fonts ?? throw new ArgumentNullException(nameof(fonts));
    }

    public RasterizedLabel Rasterize(PlacedMapLabel placed, double renderScaling, SKColor color)
    {
        ThrowIfDisposed();
        var scale = placed.GlyphScale * renderScaling;
        if (!double.IsFinite(scale) || scale <= 0)
            throw new ArgumentOutOfRangeException(nameof(renderScaling));
        if (!double.IsFinite(placed.TextOriginX) || !double.IsFinite(placed.TextOriginY))
            throw new ArgumentOutOfRangeException(nameof(placed));

        var runs = placed.Shaped.Runs;
        var blobs = new SKTextBlob[runs.Count];
        var drawX = new float[runs.Count];
        var drawY = new float[runs.Count];
        long glyphCount = 0;
        try
        {
            for (var r = 0; r < runs.Count; r++)
            {
                var run = runs[r];
                var typeface = GetSkTypeface(run.Typeface);
                var emDevice = run.FontRenderingEmSize * scale;
                using var font = new SKFont(typeface, (float)emDevice)
                {
                    Edging = SKFontEdging.Antialias,
                    Subpixel = true,
                };

                var glyphs = run.Glyphs;
                var count = glyphs.Count;
                glyphCount += count;
                var glyphIds = new ushort[count];
                var positions = new SKPoint[count];
                var pen = 0.0;
                for (var i = 0; i < count; i++)
                {
                    var glyph = glyphs[i];
                    glyphIds[i] = glyph.GlyphId;
                    positions[i] = new SKPoint(
                        (float)((pen + glyph.OffsetX) * scale),
                        (float)(glyph.OffsetY * scale));
                    pen += glyph.AdvanceX;
                }

                using var builder = new SKTextBlobBuilder();
                var buffer = builder.AllocatePositionedRun(font, count, null);
                buffer.SetGlyphs(glyphIds);
                buffer.SetPositions(positions);
                blobs[r] = builder.Build()
                    ?? throw new InvalidOperationException("Skia failed to build a positioned text blob.");
                drawX[r] = (float)(run.LayoutBaselineOriginX * scale);
                drawY[r] = (float)(run.LayoutBaselineOriginY * scale);
                if (!float.IsFinite(drawX[r]) || !float.IsFinite(drawY[r]))
                    throw new ArgumentOutOfRangeException(nameof(placed));
            }
        }
        catch
        {
            for (var i = 0; i < blobs.Length; i++)
                blobs[i]?.Dispose();
            throw;
        }

        var estimatedBytes = 96 + runs.Count * 64 + glyphCount * 24;
        return new RasterizedLabel(blobs, drawX, drawY, color, estimatedBytes);
    }

    public void Draw(SKCanvas canvas, RasterizedLabel label, double deviceOriginX, double deviceOriginY)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(label);
        ThrowIfDisposed();
        if (!double.IsFinite(deviceOriginX) || !double.IsFinite(deviceOriginY))
            throw new ArgumentOutOfRangeException(nameof(deviceOriginX), "Label device origin must be finite.");
        using var paint = new SKPaint
        {
            Color = label.Color,
            IsAntialias = true,
        };
        var originX = (float)deviceOriginX;
        var originY = (float)deviceOriginY;
        for (var i = 0; i < label.RunCount; i++)
            canvas.DrawText(label.BlobAt(i), originX + label.DrawXAt(i), originY + label.DrawYAt(i), paint);
    }

    private SKTypeface GetSkTypeface(TypefaceIdentity identity)
    {
        if (_skTypefaces.TryGetValue(identity.ContentSha256, out var existing))
            return existing;

        ResolvedMapTypeface? resolved = null;
        foreach (var candidate in new[] { _fonts.Inter, _fonts.Cjk, _fonts.Arabic })
        {
            if (string.Equals(candidate.Identity.ContentSha256, identity.ContentSha256, StringComparison.Ordinal))
            {
                resolved = candidate;
                break;
            }
        }

        if (resolved is null)
            throw new InvalidOperationException(
                $"Typeface '{identity.FamilyName}' is not a pinned map-label font.");

        var bytes = PinnedMapFonts.ReadFontBytes(resolved.GlyphTypeface);
        using var data = SKData.CreateCopy(bytes);
        var skTypeface = SKTypeface.FromData(data)
            ?? throw new InvalidOperationException($"Skia could not load pinned font '{identity.FamilyName}'.");
        _skTypefaces.Add(identity.ContentSha256, skTypeface);
        return skTypeface;
    }

    private void ThrowIfDisposed()
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(SkiaMapLabelBackend));
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        foreach (var typeface in _skTypefaces.Values)
            typeface.Dispose();
        _skTypefaces.Clear();
    }
}