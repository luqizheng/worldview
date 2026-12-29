using System;
using System.Collections.Generic;
using SkiaSharp;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Text;

namespace WorldView.Desktop.Rendering.Text;

/// <summary>Per-frame PRA-04 label diagnostics (never part of any identity).</summary>
internal readonly record struct MapLabelRenderStats(
    int CandidateCount,
    int PlacedCount,
    int ShapingFailureCount,
    int DuplicateCount,
    int RejectedNonFiniteTransformCount,
    int RejectedNoPlacementCount,
    bool LayoutCacheHit,
    long ShapedCacheHits,
    long ShapedCacheMisses,
    long RasterCacheHits,
    long RasterCacheMisses);

internal readonly record struct RasterCacheKey(
    string ShapedResultFingerprint,
    string FontSetVersion,
    string RasterPolicyVersion,
    double RenderScaling,
    double GlyphScale,
    uint ColorArgb)
{
    public static RasterCacheKey Create(PlacedMapLabel placed, double renderScaling, SKColor color)
        => new(
            placed.Shaped.ResultFingerprint,
            PinnedMapFonts.FontSetVersion,
            MapLabelRasterPolicy.Version,
            renderScaling,
            placed.GlyphScale,
            unchecked((uint)((color.Alpha << 24) | (color.Red << 16) | (color.Green << 8) | color.Blue)));
}

/// <summary>
/// PRA-04 P6/P7 label presentation pipeline: bounded shaped-label cache (4096 entries / 16 MiB),
/// bounded viewport-layout cache (8 entries / 8 MiB) and bounded raster cache (8192 entries /
/// 32 MiB), plus Option B drawing. One instance is owned by a MapSceneRenderer (single UI/render
/// thread); Dispose releases caches and raster payloads. Label-free snapshots never touch caches
/// or the Avalonia/Skia text stacks.
/// </summary>
internal sealed class MapLabelRenderPipeline : IDisposable
{
    public const int ShapedCapacityEntries = 4096;
    public const long ShapedCapacityBytes = 16L * 1024 * 1024;
    public const int LayoutCapacityEntries = 8;
    public const long LayoutCapacityBytes = 8L * 1024 * 1024;
    public const int RasterCapacityEntries = 8192;
    public const long RasterCapacityBytes = 32L * 1024 * 1024;

    private sealed class ShapedCacheEntry
    {
        internal ShapedCacheEntry(ShapedLabel label, int sourceTextLength)
        {
            Label = label;
            var bytes = 320L + (long)sourceTextLength * 2;
            foreach (var run in label.Runs)
            {
                bytes += 192 + (long)run.Glyphs.Count * 32;
            }

            EstimatedBytes = bytes;
        }

        internal ShapedLabel Label { get; }
        internal long EstimatedBytes { get; }
    }

    /// <summary>Cached layout plus the shaping failures observed when that layout was computed,
    /// so per-frame shaping-failure stats stay truthful on layout cache hits.</summary>
    private sealed class LayoutCacheEntry
    {
        internal LayoutCacheEntry(LabelLayoutResult layout, int shapingFailureCount)
        {
            Layout = layout;
            ShapingFailureCount = shapingFailureCount;
            EstimatedBytes = layout.EstimatedPayloadBytes + 16;
        }

        internal LabelLayoutResult Layout { get; }
        internal int ShapingFailureCount { get; }
        internal long EstimatedBytes { get; }
    }

    private readonly PinnedMapFonts _fonts;
    private readonly AvaloniaMapLabelShaper _shaper;
    private readonly SkiaMapLabelBackend _backend;
    private readonly BoundedLruCache<ShapedLabelCacheKey, ShapedCacheEntry> _shapedCache;
    private readonly BoundedLruCache<ViewportLayoutCacheKey, LayoutCacheEntry> _layoutCache;
    private readonly BoundedLruCache<RasterCacheKey, RasterizedLabel> _rasterCache;
    private bool _disposed;

    public MapLabelRenderPipeline(PinnedMapFonts? fonts = null)
    {
        _fonts = fonts ?? PinnedMapFonts.Create();
        _shaper = new AvaloniaMapLabelShaper(_fonts);
        _backend = new SkiaMapLabelBackend(_fonts);
        _shapedCache = new BoundedLruCache<ShapedLabelCacheKey, ShapedCacheEntry>(
            "pra04.shaped-labels", ShapedCapacityEntries, ShapedCapacityBytes, static entry => entry.EstimatedBytes);
        _layoutCache = new BoundedLruCache<ViewportLayoutCacheKey, LayoutCacheEntry>(
            "pra04.label-layouts", LayoutCapacityEntries, LayoutCapacityBytes, static entry => entry.EstimatedBytes);
        _rasterCache = new BoundedLruCache<RasterCacheKey, RasterizedLabel>(
            "pra04.label-raster", RasterCapacityEntries, RasterCapacityBytes, static raster => raster.EstimatedBytes,
            onEvicted: static raster => raster.Dispose());
    }

    internal CacheStatistics ShapedStatistics => _shapedCache.Statistics;
    internal CacheStatistics LayoutStatistics => _layoutCache.Statistics;
    internal CacheStatistics RasterStatistics => _rasterCache.Statistics;

    public MapLabelRenderStats Draw(
        SKCanvas canvas,
        SceneSnapshot snapshot,
        LabelViewport viewport,
        double renderScaling,
        SKColor color)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(snapshot);
        ThrowIfDisposed();

        var labels = snapshot.Labels;
        IReadOnlyList<LabelCandidate> visibleCandidates = labels.Candidates;
        var labelFilter = snapshot.PreparedContent?.VisibleLabelSourceIds;
        if (labelFilter is not null)
        {
            var filtered = new List<LabelCandidate>(Math.Min(labels.Candidates.Count, labelFilter.Count));
            foreach (var candidate in labels.Candidates)
            {
                if (labelFilter.Contains(candidate.SourceId))
                    filtered.Add(candidate);
            }
            visibleCandidates = filtered;
        }
        if (visibleCandidates.Count == 0 || !viewport.IsValid)
            return new MapLabelRenderStats(visibleCandidates.Count, 0, 0, 0, 0, 0, false, 0, 0, 0, 0);

        var effectiveScaling = double.IsFinite(renderScaling) && renderScaling > 0 ? renderScaling : 1.0;
        var layoutKey = ViewportLayoutCacheKey.Create(
            viewport, labels.LabelSourceFingerprint, labels.LayoutInputsFingerprint,
            _fonts.FontSetIdentity, snapshot.PreparedContent?.VisibleLabelFilterIdentity ?? "global");

        var shapedHitsBefore = _shapedCache.Statistics.Hits;
        var shapedMissesBefore = _shapedCache.Statistics.Misses;
        var rasterHitsBefore = _rasterCache.Statistics.Hits;
        var rasterMissesBefore = _rasterCache.Statistics.Misses;

        var layoutHit = _layoutCache.TryGet(layoutKey, out var layoutEntry);
        if (!layoutHit)
        {
            var shapingFailures = 0;
            var shapedCandidates = new List<ShapedLabelCandidate>(visibleCandidates.Count);
            foreach (var candidate in visibleCandidates)
            {
                var key = ShapedLabelCacheKey.Create(
                    candidate.SourceId, candidate.Text, _fonts.FontSetIdentity, AvaloniaMapLabelShaper.EngineVersion);
                ShapedCacheEntry? entry = null;
                if (!_shapedCache.TryGet(key, out entry))
                {
                    try
                    {
                        var shaped = _shaper.Shape(candidate);
                        entry = new ShapedCacheEntry(shaped, candidate.Text.Length);
                    }
                    catch (Exception exception) when (
                        exception is MapLabelShapingException
                        or InvalidOperationException
                        or ArgumentException
                        or TypeInitializationException)
                    {
                        // Fail closed: a candidate that cannot be shaped with the pinned font set
                        // produces no label; the remaining labels still render.
                        shapingFailures++;
                        continue;
                    }

                    _shapedCache.TryAdd(key, entry);
                }

                shapedCandidates.Add(new ShapedLabelCandidate(candidate, entry!.Label));
            }

            var computedLayout = LabelLayoutEngine.Layout(viewport, shapedCandidates);
            layoutEntry = new LayoutCacheEntry(computedLayout, shapingFailures);
            _layoutCache.TryAdd(layoutKey, layoutEntry);
        }

        var layout = layoutEntry!.Layout;
        var placedLabels = layout.Placed;
        foreach (var placed in placedLabels)
        {
            var rasterKey = RasterCacheKey.Create(placed, effectiveScaling, color);
            var cacheHit = _rasterCache.TryGet(rasterKey, out var raster);
            var uncached = false;
            if (!cacheHit)
            {
                raster = _backend.Rasterize(placed, effectiveScaling, color);
                // Oversized/overflowing rasters are bypassed by the cache and stay caller-owned.
                uncached = !_rasterCache.TryAdd(rasterKey, raster);
            }

            // The cached raster is position-independent (blob offsets relative to the text origin);
            // the device origin is applied here, so a cache hit always draws at the current anchor.
            _backend.Draw(canvas, raster!, placed.TextOriginX * effectiveScaling, placed.TextOriginY * effectiveScaling);
            if (uncached)
                raster!.Dispose();
        }

        return new MapLabelRenderStats(
            visibleCandidates.Count,
            placedLabels.Count,
            layoutEntry.ShapingFailureCount,
            layout!.DuplicateCount,
            layout.RejectedNonFiniteTransformCount,
            layout.RejectedNoPlacementCount,
            LayoutCacheHit: layoutHit,
            ShapedCacheHits: _shapedCache.Statistics.Hits - shapedHitsBefore,
            ShapedCacheMisses: _shapedCache.Statistics.Misses - shapedMissesBefore,
            RasterCacheHits: _rasterCache.Statistics.Hits - rasterHitsBefore,
            RasterCacheMisses: _rasterCache.Statistics.Misses - rasterMissesBefore);
    }

    private void ThrowIfDisposed()
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(MapLabelRenderPipeline));
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _rasterCache.Dispose();
        _layoutCache.Dispose();
        _shapedCache.Dispose();
        _backend.Dispose();
    }
}