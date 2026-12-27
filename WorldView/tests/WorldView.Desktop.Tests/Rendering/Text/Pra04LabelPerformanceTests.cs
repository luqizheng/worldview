using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Headless;
using SkiaSharp;
using WorldView.Application.Abstractions;
using WorldView.Application.Sessions;
using WorldView.Desktop.Rendering.Text;
using WorldView.Domain.Time;
using WorldView.Presentation.Identity;
using WorldView.Presentation.Projection;
using WorldView.Presentation.Publication;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Text;
using Xunit;

namespace WorldView.Desktop.Tests.Rendering.Text;

/// <summary>
/// PRA-04 performance probe: measures warm shaping, single-viewport layout and full pipeline frames
/// (cold, warm-cached, panned) in the headless Avalonia session. It is diagnostic only and never
/// asserts timing budgets (CI machines vary); when WV_PRA04_PERF_OUT is set the measurements are
/// also written to that file for the implementation report.
/// </summary>
public sealed class Pra04LabelPerformanceTests
{
    private static readonly Lazy<HeadlessUnitTestSession> _session = new(
        () => HeadlessUnitTestSession.GetOrStartForAssembly(typeof(Pra04LabelPerformanceTests).Assembly),
        LazyThreadSafetyMode.ExecutionAndPublication);

    private static readonly Guid ProjectId = new("20212223-2425-2627-2829-2a2b2c2d2e2f");
    private static readonly Guid RevisionId = new("30313233-3435-3637-3839-3a3b3c3d3e3f");
    private const string DefinitionFingerprint = "aabbccddeeff00112233445566778899aabbccddeeff00112233445566778899";

    private static readonly string[] Corpus =
    {
        "Spring",
        "北京",
        "القاهرة",
        "北京 Riyadh القاهرة hello",
        "Mississippi River Basin",
        "Second spring",
        "Island",
        "北",
        "الرياض",
        "Coastal Lowlands",
    };

    [Fact]
    public Task PerfProbe_ShapingLayoutAndPipelineFrames() =>
        _session.Value.Dispatch(() =>
        {
            var lines = new List<string>();
            var fonts = PinnedMapFonts.Create();
            var shaper = new AvaloniaMapLabelShaper(fonts);
            var color = new SKColor(0x26, 0x2F, 0x36);

            // ---- 1. warm shaping -----------------------------------------------------
            for (var i = 0; i < 50; i++)
            {
                _ = shaper.Shape(new Guid(i + 1, 0, 0, new byte[8]), Corpus[i % Corpus.Length]);
            }

            const int shapeSamples = 500;
            var shapeTimings = new List<double>(shapeSamples);
            for (var i = 0; i < shapeSamples; i++)
            {
                var text = Corpus[i % Corpus.Length];
                var watch = Stopwatch.StartNew();
                _ = shaper.Shape(new Guid(i + 1, 0, 0, new byte[8]), text);
                watch.Stop();
                shapeTimings.Add(watch.Elapsed.TotalMilliseconds);
            }

            lines.Add($"shaping.samples={shapeTimings.Count}");
            lines.Add($"shaping.ms.avg={shapeTimings.Average().ToString("F4", CultureInfo.InvariantCulture)}");
            lines.Add($"shaping.ms.p50={Percentile(shapeTimings, 0.50).ToString("F4", CultureInfo.InvariantCulture)}");
            lines.Add($"shaping.ms.p95={Percentile(shapeTimings, 0.95).ToString("F4", CultureInfo.InvariantCulture)}");

            // ---- 2. layout (500 shaped labels, single viewport) ----------------------
            const int labelCount = 500;
            var candidates = new List<ShapedLabelCandidate>(labelCount);
            for (var i = 0; i < labelCount; i++)
            {
                var text = Corpus[i % Corpus.Length] + " " + i.ToString(CultureInfo.InvariantCulture);
                // Shape the plain corpus text and reuse it for geometry-only layout timing.
                var shaped = shaper.Shape(new Guid(i + 1, 0, 0, new byte[8]), text);
                var column = i % 25;
                var row = i / 25;
                var x = -700 + column * 56;
                var y = -400 + row * 40;
                var candidate = new LabelCandidate(new Guid(i + 1, 0, 0, new byte[8]), text, x, y);
                candidates.Add(new ShapedLabelCandidate(candidate, shaped));
            }

            var layoutTimings = new List<double>();
            LabelLayoutResult? lastLayout = null;
            for (var i = 0; i < 15; i++)
            {
                var viewport = new LabelViewport(1600, 1000, 0, 0, 1.0);
                var watch = Stopwatch.StartNew();
                lastLayout = LabelLayoutEngine.Layout(viewport, candidates);
                watch.Stop();
                layoutTimings.Add(watch.Elapsed.TotalMilliseconds);
            }

            lines.Add($"layout.labels={labelCount}");
            lines.Add($"layout.placed={lastLayout!.Placed.Count}");
            lines.Add($"layout.ms.avg={layoutTimings.Average().ToString("F3", CultureInfo.InvariantCulture)}");
            lines.Add($"layout.ms.p50={Percentile(layoutTimings, 0.50).ToString("F3", CultureInfo.InvariantCulture)}");

            // ---- 3. pipeline frames (200 labels on a 1600x1000 surface) --------------
            const int frameLabels = 200;
            var frameCandidates = new List<LabelCandidate>(frameLabels);
            for (var i = 0; i < frameLabels; i++)
            {
                var text = Corpus[i % Corpus.Length] + " " + i.ToString(CultureInfo.InvariantCulture);
                var column = i % 20;
                var row = i / 20;
                frameCandidates.Add(new LabelCandidate(new Guid(i + 1, 0, 0, new byte[8]), text, -760 + column * 80, -360 + row * 64));
            }

            var snapshot = SnapshotWithLabels(frameCandidates.ToArray());
            using var pipeline = new MapLabelRenderPipeline();
            using var surface = SKSurface.Create(new SKImageInfo(1600, 1000, SKColorType.Bgra8888, SKAlphaType.Premul));
            Assert.NotNull(surface);
            var viewport0 = new LabelViewport(1600, 1000, 0, 0, 1.0);

            var coldWatch = Stopwatch.StartNew();
            var cold = pipeline.Draw(surface.Canvas, snapshot, viewport0, 1.0, color);
            coldWatch.Stop();
            lines.Add($"pipeline.cold.ms={coldWatch.Elapsed.TotalMilliseconds.ToString("F2", CultureInfo.InvariantCulture)}");
            lines.Add($"pipeline.cold.candidates={cold.CandidateCount}");
            lines.Add($"pipeline.cold.placed={cold.PlacedCount}");
            lines.Add($"pipeline.cold.shapingFailures={cold.ShapingFailureCount}");
            lines.Add($"pipeline.cold.noPlacement={cold.RejectedNoPlacementCount}");

            // Warm: same viewport, layout+raster cache hits.
            for (var i = 0; i < 3; i++)
                _ = pipeline.Draw(surface.Canvas, snapshot, viewport0, 1.0, color);
            var warmTimings = new List<double>();
            MapLabelRenderStats warmStats = default;
            for (var i = 0; i < 30; i++)
            {
                var watch = Stopwatch.StartNew();
                warmStats = pipeline.Draw(surface.Canvas, snapshot, viewport0, 1.0, color);
                watch.Stop();
                warmTimings.Add(watch.Elapsed.TotalMilliseconds);
            }

            lines.Add($"pipeline.warm.ms.avg={warmTimings.Average().ToString("F3", CultureInfo.InvariantCulture)}");
            lines.Add($"pipeline.warm.ms.p50={Percentile(warmTimings, 0.50).ToString("F3", CultureInfo.InvariantCulture)}");
            lines.Add($"pipeline.warm.layoutCacheHit={warmStats.LayoutCacheHit}");
            lines.Add($"pipeline.warm.rasterHits={warmStats.RasterCacheHits}");
            lines.Add($"pipeline.warm.rasterMisses={warmStats.RasterCacheMisses}");

            // Pan: layout key changes (new layout), shaped labels reused, raster blobs reused.
            var panTimings = new List<double>();
            MapLabelRenderStats panStats = default;
            for (var i = 1; i <= 10; i++)
            {
                var viewport = new LabelViewport(1600, 1000, i * 4.0, 0, 1.0);
                var watch = Stopwatch.StartNew();
                panStats = pipeline.Draw(surface.Canvas, snapshot, viewport, 1.0, color);
                watch.Stop();
                panTimings.Add(watch.Elapsed.TotalMilliseconds);
            }

            lines.Add($"pipeline.pan.ms.avg={panTimings.Average().ToString("F2", CultureInfo.InvariantCulture)}");
            lines.Add($"pipeline.pan.placed={panStats.PlacedCount}");
            lines.Add($"pipeline.pan.shapedHits={panStats.ShapedCacheHits}");
            lines.Add($"pipeline.pan.shapedMisses={panStats.ShapedCacheMisses}");

            // Device scaling ×2 frame (new layout key + new raster keys, shaped labels reused).
            var scaledWatch = Stopwatch.StartNew();
            var scaled = pipeline.Draw(surface.Canvas, snapshot, viewport0, 2.0, color);
            scaledWatch.Stop();
            lines.Add($"pipeline.scale2.ms={scaledWatch.Elapsed.TotalMilliseconds.ToString("F2", CultureInfo.InvariantCulture)}");
            lines.Add($"pipeline.scale2.placed={scaled.PlacedCount}");
            lines.Add($"pipeline.scale2.shapedHits={scaled.ShapedCacheHits}");
            lines.Add($"pipeline.scale2.shapedMisses={scaled.ShapedCacheMisses}");

            lines.Add($"cache.shaped.entries={pipeline.ShapedStatistics.EntryCount} bytes={pipeline.ShapedStatistics.PayloadBytes}");
            lines.Add($"cache.layout.entries={pipeline.LayoutStatistics.EntryCount} bytes={pipeline.LayoutStatistics.PayloadBytes}");
            lines.Add($"cache.raster.entries={pipeline.RasterStatistics.EntryCount} bytes={pipeline.RasterStatistics.PayloadBytes}");

            var outputPath = Environment.GetEnvironmentVariable("WV_PRA04_PERF_OUT");
            if (!string.IsNullOrWhiteSpace(outputPath))
            {
                File.WriteAllLines(outputPath, lines);
            }

            Assert.True(cold.CandidateCount == frameLabels);
            Assert.True(warmStats.PlacedCount > 0);
        }, CancellationToken.None);

    private static double Percentile(List<double> samples, double p)
    {
        var sorted = samples.OrderBy(static value => value).ToArray();
        var index = Math.Clamp((int)Math.Ceiling(p * sorted.Length) - 1, 0, sorted.Length - 1);
        return sorted[index];
    }

    private static SceneSnapshot SnapshotWithLabels(params LabelCandidate[] candidates)
    {
        var mapId = Guid.NewGuid();
        var initialState = MapInitialStateContentIdentity.FromAuthoritativeRead(ProjectId, mapId, RevisionId);
        var spatialReference = SpatialReferenceDefinitionIdentity.FromValidatedDefinition(
            ProjectId, "test.spatial-reference/v2", 2, DefinitionFingerprint);
        var context = PresentationContextFactory.ForContentProjection(
            PresentationContextFactory.FromValidatedWorkspace(
                new ValidatedWorkspaceContext
                {
                    MapId = mapId,
                    BranchId = null,
                    RootHistoryId = Guid.NewGuid(),
                    HistoricalTime = HistoricalTime.Epoch,
                },
                viewportGeneration: 1));
        var identity = SceneContentIdentity.Compute(context, initialState, spatialReference);
        var ordered = candidates.OrderBy(static c => c.SourceId).ToArray();
        var sources = new List<LabelSourceEntry>();
        foreach (var candidate in ordered)
        {
            sources.Add(new LabelSourceEntry(candidate.SourceId, candidate.Text));
        }

        var labels = new MapLabelContent(
            sources,
            ordered,
            new MapLabelSourceDiagnostics(candidates.Length, candidates.Length, 0, 0, 0, 0));
        return new SceneSnapshot(
            context, snapshotVersion: 1, layers: Array.Empty<SceneLayer>(), identity,
            initialState, spatialReference, labels);
    }
}