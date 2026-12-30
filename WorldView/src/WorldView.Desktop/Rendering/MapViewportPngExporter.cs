using System;
using System.IO;
using SkiaSharp;

namespace WorldView.Desktop.Rendering;

/// <summary>Pixel size and encoded byte count of an exported viewport PNG.</summary>
internal readonly record struct ViewportPngExportResult(int PixelWidth, int PixelHeight, long ByteCount);

/// <summary>
/// Renders the captured current viewport frame (map geometry and labels, excluding editor
/// overlays) to an offscreen Skia surface and encodes it as PNG. The frame is captured on the
/// UI thread by <see cref="MapViewportBinding.CaptureFrame"/> before calling the exporter.
/// </summary>
internal static class MapViewportPngExporter
{
    public static ViewportPngExportResult ExportToFile(MapViewportBinding binding, string filePath)
    {
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        if (binding.IsClosed)
        {
            throw new InvalidOperationException("当前地图工作区已关闭，无法导出视口。");
        }

        var frame = binding.CaptureFrame();
        return ExportFrameToFile(frame, filePath);
    }

    internal static ViewportPngExportResult ExportFrameToFile(ViewportFrameInput frame, string filePath)
    {
        if (frame.Snapshot is null && frame.DemoScene is null)
        {
            throw new InvalidOperationException("当前视口还没有可导出的地图画面。");
        }

        if (!double.IsFinite(frame.Width) || !double.IsFinite(frame.Height)
            || frame.Width <= 0 || frame.Height <= 0)
        {
            throw new InvalidOperationException("当前视口尺寸无效，无法导出。");
        }

        var scaling = double.IsFinite(frame.RenderScaling) && frame.RenderScaling > 0
            ? frame.RenderScaling
            : 1.0;
        var pixelWidth = checked((int)Math.Ceiling(frame.Width * scaling));
        var pixelHeight = checked((int)Math.Ceiling(frame.Height * scaling));

        using var surface = SKSurface.Create(new SKImageInfo(
            pixelWidth, pixelHeight, SKColorType.Bgra8888, SKAlphaType.Premul))
            ?? throw new InvalidOperationException("无法创建导出用的离屏绘制表面。");
        using var renderer = new MapSceneRenderer();
        renderer.Draw(surface.Canvas, frame);
        using var image = surface.Snapshot();
        using var data = image.Encode(SKEncodedImageFormat.Png, 100)
            ?? throw new InvalidOperationException("PNG 编码失败。");

        var directory = Path.GetDirectoryName(Path.GetFullPath(filePath));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tempPath = filePath + ".tmp-" + Guid.NewGuid().ToString("N");
        try
        {
            using (var stream = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                data.SaveTo(stream);
            }

            File.Move(tempPath, filePath, overwrite: true);
        }
        catch
        {
            try
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
            catch
            {
                // Preserve the original export failure.
            }

            throw;
        }

        return new ViewportPngExportResult(pixelWidth, pixelHeight, data.Size);
    }
}
