using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using SkiaSharp;
using WorldView.Desktop.Rendering.Text;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Text;

namespace WorldView.Desktop.Rendering;

/// <summary>
/// Stateless desktop renderer. Formal immutable SceneSnapshot content is drawn using the
/// approved STYLE-01 palette and the captured binary64 camera transform. An explicitly
/// requested transient demo fixture remains a separate Desktop-only acceptance path.
/// </summary>
internal class MapSceneRenderer : IDisposable
{
    private MapLabelRenderPipeline? _labelPipeline;
    private bool _labelPipelineFailed;

    /// <summary>Per-frame PRA-04 label diagnostics from the most recent frame (null when no labels).</summary>
    internal MapLabelRenderStats? LastLabelRenderStats { get; private set; }

    /// <summary>Test/diagnostic access to the owned label pipeline (created lazily on first labelled frame).</summary>
    internal MapLabelRenderPipeline? LabelPipelineForTesting => _labelPipeline;

    /// <summary>Number of deduplicated source items in the most recently drawn prepared frame.</summary>
    internal int? LastPreparedDrawItemCount { get; private set; }

    public virtual void Draw(SKCanvas canvas, ViewportFrameInput frame)
        => DrawCore(canvas, frame, useCulling: true);

    // Explicit uncullled baseline for the exact CPU pixel-equivalence oracle.
    // This is internal test infrastructure, not a production feature switch.
    internal void DrawUnculledForTesting(SKCanvas canvas, ViewportFrameInput frame)
        => DrawCore(canvas, frame, useCulling: false);

    private void DrawCore(SKCanvas canvas, ViewportFrameInput frame, bool useCulling)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        var background = ResolveBackground(frame.Snapshot);
        try
        {
            if (frame.DemoScene is { } demoScene)
            {
                DrawDemoScene(canvas, frame, demoScene);
                return;
            }

            canvas.Clear(background);
            if (frame.Snapshot is { } snapshot)
                DrawSnapshotContent(canvas, frame, snapshot, useCulling);
        }
        catch (ArgumentOutOfRangeException)
        {
            // Invalid coordinates/camera values are frame data, not a renderer failure.
            // Clear any partially drawn content and let the next invalidation render again.
            canvas.Clear(background);
        }
    }

    /// <summary>
    /// Draws formal immutable SceneSnapshot content. Coordinates remain binary64 through
    /// the map-to-logical-viewport transform; narrowing happens only after DPI conversion
    /// at the Skia device-pixel boundary.
    /// </summary>
    private void DrawSnapshotContent(SKCanvas canvas, ViewportFrameInput frame, SceneSnapshot snapshot, bool useCulling)
    {
        if (!double.IsFinite(frame.Width) || !double.IsFinite(frame.Height)
            || frame.Width <= 0 || frame.Height <= 0
            || !double.IsFinite(frame.Zoom) || frame.Zoom <= 0)
            return;

        var scaling = double.IsFinite(frame.RenderScaling) && frame.RenderScaling > 0
            ? frame.RenderScaling
            : 1.0;
        var transform = new ViewportTransform(
            new ViewportCamera(frame.CameraX, frame.CameraY, frame.Zoom),
            frame.Width,
            frame.Height);

        using var paints = new FramePaintCache();
        using var scratchPath = new SKPath();
        if (snapshot.PreparedContent is { } prepared)
        {
            DrawPreparedContent(canvas, transform, scaling, frame.Zoom, prepared, paints, scratchPath);
            DrawLabels(canvas, frame, snapshot, scaling);
            return;
        }

        LastPreparedDrawItemCount = null;

        var orderedItems = snapshot.Layers
            .Where(static layer => string.Equals(layer.LayerId, SceneLayerIds.MapGeometry, StringComparison.Ordinal))
            .OrderBy(static layer => layer.Order)
            .SelectMany(static layer => layer.Items);

        HashSet<SceneContentItem>? visibleItems = null;
        if (useCulling)
        {
            try
            {
                var candidates = ViewportQueryRegion.SelectVisibleCandidates(snapshot.SpatialIndex, frame);
                var membership = new HashSet<SceneContentItem>(ReferenceEqualityComparer.Instance);
                foreach (var candidate in candidates)
                    membership.Add(candidate.Item);
                visibleItems = membership;
            }
            catch (Exception exception) when (
                exception is InvalidOperationException
                or ArgumentException
                or OverflowException)
            {
                // The broad phase is an optimization only. If candidate selection or
                // membership construction cannot be trusted, render the original stream.
                visibleItems = null;
            }
        }

        foreach (var item in orderedItems.OfType<ScenePolygonItem>())
            if (visibleItems is null || visibleItems.Contains(item))
                DrawPolygonItem(canvas, transform, scaling, frame.Zoom, item, paints, scratchPath);

        foreach (var item in orderedItems.OfType<SceneLineItem>())
            if (visibleItems is null || visibleItems.Contains(item))
                DrawLineItem(canvas, transform, scaling, frame.Zoom, item, paints, scratchPath);

        foreach (var item in orderedItems.OfType<ScenePointItem>())
            if (visibleItems is null || visibleItems.Contains(item))
                DrawPointItem(canvas, transform, scaling, frame.Zoom, item, paints);

        DrawLabels(canvas, frame, snapshot, scaling);
    }

    /// <summary>
    /// PRA-05 prepared frame draw: consumes only immutable PreparedSceneContent; never queries
    /// chunks/caches/Domain or discovers missing content in the draw callback. Each source
    /// feature is drawn at most once from source-continuous geometry in the legacy family order,
    /// so chunk-clipped fragments can never create seams or doubled strokes/symbols.
    /// </summary>
    private void DrawPreparedContent(
        SKCanvas canvas,
        ViewportTransform transform,
        double scaling,
        double zoom,
        WorldView.Presentation.Scene.Preparation.PreparedSceneContent prepared,
        FramePaintCache paints,
        SKPath scratchPath)
    {
        LastPreparedDrawItemCount = prepared.DrawItems.Count;
        foreach (var drawItem in prepared.DrawItems)
        {
            if (drawItem.Item is ScenePolygonItem polygon)
                DrawPolygonItem(canvas, transform, scaling, zoom, polygon, paints, scratchPath);
        }
        foreach (var drawItem in prepared.DrawItems)
        {
            if (drawItem.Item is SceneLineItem line)
                DrawLineItem(canvas, transform, scaling, zoom, line, paints, scratchPath);
        }
        foreach (var drawItem in prepared.DrawItems)
        {
            if (drawItem.Item is ScenePointItem point)
                DrawPointItem(canvas, transform, scaling, zoom, point, paints);
        }
    }

    /// <summary>
    /// PRA-04 P7: draws the snapshot's label candidates through the bounded shaping/layout/raster
    /// pipeline. Label-free snapshots return before touching caches or the text stack. Any failure
    /// fails closed for labels only — geometry content has already been drawn and remains visible.
    /// </summary>
    private void DrawLabels(SKCanvas canvas, ViewportFrameInput frame, SceneSnapshot snapshot, double scaling)
    {
        if (snapshot.Labels.Candidates.Count == 0)
        {
            LastLabelRenderStats = null;
            return;
        }

        if (_labelPipelineFailed)
            return;

        try
        {
            _labelPipeline ??= new MapLabelRenderPipeline();
            var viewport = new LabelViewport(frame.Width, frame.Height, frame.CameraX, frame.CameraY, frame.Zoom);
            LastLabelRenderStats = _labelPipeline.Draw(canvas, snapshot, viewport, scaling, LabelTextColor);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // Fail closed for labels: any failure in the label pipeline (pinned font set or
            // Avalonia text stack unavailable, or an unexpected pipeline error) disables labels
            // for this renderer instance. Never fall back to system fonts or partially rendered
            // text; geometry content already drawn stays visible.
            _labelPipelineFailed = true;
            LastLabelRenderStats = null;
            try
            {
                _labelPipeline?.Dispose();
            }
            catch (Exception disposeException) when (disposeException is not OutOfMemoryException)
            {
                // A disposal failure must not prevent the label fail-closed state from applying.
            }

            _labelPipeline = null;
        }
    }

    private static void DrawPolygonItem(
        SKCanvas canvas,
        ViewportTransform transform,
        double scaling,
        double zoom,
        ScenePolygonItem item,
        FramePaintCache paints,
        SKPath path)
    {
        var style = item.Style;
        foreach (var polygon in item.Polygons)
        {
            path.Reset();
            path.FillType = SKPathFillType.EvenOdd;
            foreach (var ring in polygon.Rings)
            {
                if (ring.Vertices.Count < 3)
                    continue;
                var first = TransformToDevice(transform, ring.Vertices[0], scaling).ToSkPoint();
                path.MoveTo(first);
                for (var index = 1; index < ring.Vertices.Count; index++)
                    path.LineTo(TransformToDevice(transform, ring.Vertices[index], scaling).ToSkPoint());
                path.Close();
            }

            if (style.FillColor is { } fillColor)
                canvas.DrawPath(path, paints.GetFill(fillColor));

            if (style.StrokeColor is { } strokeColor
                && paints.TryGetStroke(strokeColor, style.StrokeWidth, zoom, scaling, out var stroke))
                canvas.DrawPath(path, stroke);
        }
    }

    private static void DrawLineItem(
        SKCanvas canvas,
        ViewportTransform transform,
        double scaling,
        double zoom,
        SceneLineItem item,
        FramePaintCache paints,
        SKPath path)
    {
        var style = item.Style;
        if (style.StrokeColor is not { } strokeColor)
            return;

        if (!paints.TryGetStroke(strokeColor, style.StrokeWidth, zoom, scaling, out var stroke))
            return;

        foreach (var part in item.Parts)
        {
            if (part.Vertices.Count < 2)
                continue;
            path.Reset();
            path.MoveTo(TransformToDevice(transform, part.Vertices[0], scaling).ToSkPoint());
            for (var index = 1; index < part.Vertices.Count; index++)
                path.LineTo(TransformToDevice(transform, part.Vertices[index], scaling).ToSkPoint());
            canvas.DrawPath(path, stroke);
        }
    }

    private static void DrawPointItem(
        SKCanvas canvas,
        ViewportTransform transform,
        double scaling,
        double zoom,
        ScenePointItem item,
        FramePaintCache paints)
    {
        if (!TryToDeviceLength(item.Style.MarkerRadius, zoom, scaling, out var radius))
            return;

        var center = TransformToDevice(transform, item.Position, scaling).ToSkPoint();
        if (item.Style.FillColor is { } fillColor)
            canvas.DrawCircle(center, radius, paints.GetFill(fillColor));

        if (item.Style.StrokeColor is { } strokeColor
            && paints.TryGetStroke(strokeColor, item.Style.StrokeWidth, zoom, scaling, out var stroke))
            canvas.DrawCircle(center, radius, stroke);
    }

    /// <summary>
    /// Per-frame cache of immutable Skia paints shared across all items with the same color and
    /// device stroke width. Paint construction per feature dominated large-frame allocation;
    /// caching preserves identical paint state and disposal scope without retaining native
    /// resources across frames.
    /// </summary>
    private sealed class FramePaintCache : IDisposable
    {
        private readonly Dictionary<SKColor, SKPaint> _fills = new();
        private readonly Dictionary<(SKColor Color, float Width), SKPaint> _strokes = new();

        public SKPaint GetFill(SceneColor color)
        {
            var skColor = ToSkColor(color);
            if (_fills.TryGetValue(skColor, out var paint))
                return paint;
            paint = new SKPaint
            {
                Color = skColor,
                Style = SKPaintStyle.Fill,
                IsAntialias = true
            };
            _fills.Add(skColor, paint);
            return paint;
        }

        public bool TryGetStroke(
            SceneColor color,
            double mapWidth,
            double zoom,
            double scaling,
            out SKPaint paint)
        {
            if (!TryToDeviceLength(mapWidth, zoom, scaling, out var strokeWidth))
            {
                paint = null!;
                return false;
            }
            var skColor = ToSkColor(color);
            var key = (skColor, strokeWidth);
            if (_strokes.TryGetValue(key, out paint!))
                return true;
            paint = new SKPaint
            {
                Color = skColor,
                Style = SKPaintStyle.Stroke,
                StrokeWidth = strokeWidth,
                StrokeCap = SKStrokeCap.Round,
                StrokeJoin = SKStrokeJoin.Round,
                IsAntialias = true
            };
            _strokes.Add(key, paint);
            return true;
        }

        public void Dispose()
        {
            foreach (var paint in _fills.Values)
                paint.Dispose();
            foreach (var paint in _strokes.Values)
                paint.Dispose();
        }
    }

    private static DevicePixel TransformToDevice(ViewportTransform transform, ScenePoint point, double scaling)
    {
        var logical = transform.WorldToScreen(point);
        return DevicePixel.FromLogical(logical, scaling);
    }

    private static bool TryToDeviceLength(double mapLength, double zoom, double scaling, out float deviceLength)
        => DevicePixel.TryFromMapLength(mapLength, zoom, scaling, out deviceLength);

    private static SKColor ToSkColor(SceneColor color)
        => new(color.R, color.G, color.B, color.A);

    private static void DrawDemoScene(SKCanvas canvas, ViewportFrameInput frame, ViewportDemoScene scene)
    {
        var renderScaling = double.IsFinite(frame.RenderScaling) && frame.RenderScaling > 0
            ? frame.RenderScaling
            : 1.0;
        var zoom = frame.Zoom;
        var translateX = frame.Width / 2 - frame.CameraX * zoom;
        var translateY = frame.Height / 2 - frame.CameraY * zoom;
        var zoomFloat = (float)zoom;
        var scalingFloat = (float)renderScaling;
        if (!double.IsFinite(frame.Width) || frame.Width <= 0
            || !double.IsFinite(frame.Height) || frame.Height <= 0
            || !double.IsFinite(frame.CameraX) || !double.IsFinite(frame.CameraY)
            || !double.IsFinite(zoom) || zoom <= 0
            || !double.IsFinite(translateX) || Math.Abs(translateX) > float.MaxValue
            || !double.IsFinite(translateY) || Math.Abs(translateY) > float.MaxValue
            || !float.IsFinite(zoomFloat) || zoomFloat <= 0
            || !float.IsFinite(scalingFloat) || scalingFloat <= 0
            || !DevicePixel.TryFromMapLength(1.0, zoom, renderScaling, out var deviceScale)
            || deviceScale <= 0)
        {
            canvas.Clear(new SKColor(0xD8, 0xE7, 0xED));
            return;
        }

        var rootSave = canvas.Save();
        canvas.Scale(scalingFloat);
        canvas.Clear(new SKColor(0xD8, 0xE7, 0xED));

        var worldSave = canvas.Save();
        canvas.Translate((float)translateX, (float)translateY);
        canvas.Scale(zoomFloat);

        DrawGrid(canvas);
        DrawLandmasses(canvas, scene);
        DrawRivers(canvas, scene);
        DrawPointsOfInterest(canvas, scene, zoom, renderScaling);
        DrawWorldAxes(canvas);

        canvas.RestoreToCount(worldSave);
        canvas.RestoreToCount(rootSave);
    }

    private static void DrawGrid(SKCanvas canvas)
    {
        using var minor = new SKPaint { Color = new SKColor(0xB8, 0xCC, 0xD3, 0x95), StrokeWidth = 1, IsAntialias = true };
        using var major = new SKPaint { Color = new SKColor(0x9A, 0xB2, 0xBC, 0xB0), StrokeWidth = 2, IsAntialias = true };
        using var labels = new SKPaint { Color = new SKColor(0x5B, 0x74, 0x80), TextSize = 34, IsAntialias = true };

        for (var coordinate = -1500; coordinate <= 1500; coordinate += 100)
        {
            var paint = coordinate % 500 == 0 ? major : minor;
            canvas.DrawLine(coordinate, -1100, coordinate, 1100, paint);
            canvas.DrawLine(-1500, coordinate, 1500, coordinate, paint);
            if (coordinate % 500 == 0)
            {
                canvas.DrawText(coordinate.ToString(), coordinate + 8, -12, labels);
                canvas.DrawText(coordinate.ToString(), 8, coordinate - 8, labels);
            }
        }
    }

    private static void DrawLandmasses(SKCanvas canvas, ViewportDemoScene scene)
    {
        using var fill = new SKPaint { Color = new SKColor(0xA8, 0xC6, 0x9C), Style = SKPaintStyle.Fill, IsAntialias = true };
        using var outline = new SKPaint { Color = new SKColor(0x5F, 0x86, 0x67), Style = SKPaintStyle.Stroke, StrokeWidth = 8, IsAntialias = true };
        using var title = new SKPaint { Color = new SKColor(0x4B, 0x6B, 0x51), TextSize = 42, IsAntialias = true };

        foreach (var landmass in scene.Landmasses)
        {
            if (landmass.Outline.IsDefaultOrEmpty) continue;
            using var path = new SKPath();
            path.MoveTo((float)landmass.Outline[0].X, (float)landmass.Outline[0].Y);
            for (var i = 1; i < landmass.Outline.Length; i++)
                path.LineTo((float)landmass.Outline[i].X, (float)landmass.Outline[i].Y);
            path.Close();
            canvas.DrawPath(path, fill);
            canvas.DrawPath(path, outline);

            var center = landmass.Outline.Aggregate(new Point(0, 0),
                static (sum, point) => new Point(sum.X + point.X, sum.Y + point.Y));
            center = new Point(center.X / landmass.Outline.Length, center.Y / landmass.Outline.Length);
            canvas.DrawText(landmass.Name, (float)center.X, (float)center.Y, title);
        }
    }

    private static void DrawRivers(SKCanvas canvas, ViewportDemoScene scene)
    {
        using var bank = new SKPaint
        {
            Color = new SKColor(0x6D, 0xA8, 0xC5), Style = SKPaintStyle.Stroke,
            StrokeWidth = 26, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round, IsAntialias = true
        };
        using var water = new SKPaint
        {
            Color = new SKColor(0x4D, 0x9F, 0xC8), Style = SKPaintStyle.Stroke,
            StrokeWidth = 15, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round, IsAntialias = true
        };
        using var label = new SKPaint { Color = new SKColor(0x2E, 0x6F, 0x91), TextSize = 30, IsAntialias = true };

        foreach (var river in scene.Rivers)
        {
            if (river.Path.Length < 2) continue;
            using var path = new SKPath();
            path.MoveTo((float)river.Path[0].X, (float)river.Path[0].Y);
            for (var i = 1; i < river.Path.Length; i++)
                path.LineTo((float)river.Path[i].X, (float)river.Path[i].Y);
            canvas.DrawPath(path, bank);
            canvas.DrawPath(path, water);
            var midpoint = river.Path[river.Path.Length / 2];
            canvas.DrawText(river.Name, (float)midpoint.X + 18, (float)midpoint.Y - 22, label);
        }
    }

    private static void DrawPointsOfInterest(
        SKCanvas canvas,
        ViewportDemoScene scene,
        double zoom,
        double renderScaling)
    {
        using var marker = new SKPaint { Color = new SKColor(0xD7, 0x9A, 0x42), Style = SKPaintStyle.Fill, IsAntialias = true };
        using var ring = new SKPaint { Color = new SKColor(0x5D, 0x4A, 0x35), Style = SKPaintStyle.Stroke, StrokeWidth = 5, IsAntialias = true };
        using var label = new SKPaint { Color = new SKColor(0x32, 0x3C, 0x42), TextSize = 34, IsAntialias = true };

        foreach (var point in scene.PointsOfInterest)
        {
            if (!TryToDemoMapLength(point.Radius, zoom, renderScaling, out var radius)
                || !TryToDemoCoordinate(point.Position.X, out var x)
                || !TryToDemoCoordinate(point.Position.Y, out var y))
                continue;

            canvas.DrawCircle(x, y, radius, marker);
            canvas.DrawCircle(x, y, radius, ring);
            canvas.DrawText(point.Name, x + radius + 12, y - radius - 8, label);
        }
    }

    private static bool TryToDemoMapLength(
        double mapLength,
        double zoom,
        double renderScaling,
        out float mapSpaceLength)
    {
        mapSpaceLength = 0;
        if (!DevicePixel.TryFromMapLength(mapLength, zoom, renderScaling, out _)
            || mapLength > float.MaxValue)
            return false;

        var narrowed = (float)mapLength;
        if (!float.IsFinite(narrowed))
            return false;

        mapSpaceLength = narrowed;
        return true;
    }

    private static bool TryToDemoCoordinate(double coordinate, out float narrowed)
    {
        narrowed = 0;
        if (!double.IsFinite(coordinate) || Math.Abs(coordinate) > float.MaxValue)
            return false;

        var value = (float)coordinate;
        if (!float.IsFinite(value))
            return false;

        narrowed = value;
        return true;
    }

    private static void DrawWorldAxes(SKCanvas canvas)
    {
        using var xAxis = new SKPaint { Color = new SKColor(0xC0, 0x62, 0x58), StrokeWidth = 5, IsAntialias = true };
        using var yAxis = new SKPaint { Color = new SKColor(0x4F, 0x83, 0xB7), StrokeWidth = 5, IsAntialias = true };
        using var origin = new SKPaint { Color = new SKColor(0x26, 0x31, 0x38), StrokeWidth = 7, IsAntialias = true };
        using var center = new SKPaint { Color = SKColors.White, IsAntialias = true };

        canvas.DrawLine(-1600, 0, 1600, 0, xAxis);
        canvas.DrawLine(0, -1100, 0, 1100, yAxis);
        canvas.DrawCircle(0, 0, 20, origin);
        canvas.DrawCircle(0, 0, 5, center);
    }

    private static SKColor ResolveBackground(SceneSnapshot? snapshot)
    {
        if (snapshot is null) return EmptyStateBackground;
        foreach (var layer in snapshot.Layers)
            foreach (var item in layer.Items)
                if (item is BlankBackgroundItem blank
                    && string.Equals(blank.NeutralBackgroundToken, NeutralBackgroundTokens.BuiltinNeutralV1, StringComparison.Ordinal))
                    return PublishedNeutralBackground;
        return PublishedNeutralBackground;
    }

    public virtual void Dispose()
    {
        _labelPipeline?.Dispose();
        _labelPipeline = null;
    }

    private static readonly SKColor EmptyStateBackground = new(0x20, 0x22, 0x26);
    private static readonly SKColor PublishedNeutralBackground = new(0xE8, 0xE9, 0xEB);
    private static readonly SKColor LabelTextColor = new(0x26, 0x2F, 0x36);
}
