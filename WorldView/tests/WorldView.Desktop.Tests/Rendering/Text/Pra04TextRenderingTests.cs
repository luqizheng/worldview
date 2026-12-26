using System;
using System.Collections.Generic;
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
/// PRA-04 P3/P5/P6: pinned font resolution, Avalonia shaping golden corpus, Option B Skia rasterization
/// and bounded label caches. Each test body runs inside the shared Avalonia headless session
/// (HeadlessTestAppBuilder), which is the only place where Avalonia's font manager exists.
/// </summary>
public sealed class Pra04TextRenderingTests
{
    private static readonly Lazy<HeadlessUnitTestSession> _session = new(
        () => HeadlessUnitTestSession.GetOrStartForAssembly(typeof(Pra04TextRenderingTests).Assembly),
        LazyThreadSafetyMode.ExecutionAndPublication);

    private static readonly Guid ProjectId = new("20212223-2425-2627-2829-2a2b2c2d2e2f");
    private static readonly Guid RevisionId = new("30313233-3435-3637-3839-3a3b3c3d3e3f");
    private const string DefinitionFingerprint = "aabbccddeeff00112233445566778899aabbccddeeff00112233445566778899";

    private const string CjkSha256 = "2c76254f6fc379fddfce0a7e84fb5385bb135d3e399294f6eeb6680d0365b74b";
    private const string ArabicSha256 = "63111b5b2e074dd48cc67692e0a2726d86ee94c1c37fe8598257b7b4e87e869e";

    // ------------------------------------------------------------------ P3 pinned fonts

    [Fact]
    public Task PinnedFonts_ResolveThreeFaces_WithExpectedContentHashesAndVersionStrings() =>
        _session.Value.Dispatch(() =>
        {
            var fonts = PinnedMapFonts.Create();

            Assert.Equal("Inter", fonts.Inter.Identity.FamilyName);
            Assert.Equal(CjkSha256, fonts.Cjk.Identity.ContentSha256);
            Assert.Equal("Noto Sans CJK SC", fonts.Cjk.Identity.FamilyName);
            Assert.Equal(ArabicSha256, fonts.Arabic.Identity.ContentSha256);
            Assert.Equal("Noto Sans Arabic", fonts.Arabic.Identity.FamilyName);
            Assert.Matches("^[0-9a-f]{64}$", fonts.Inter.Identity.ContentSha256);
            Assert.NotEqual(fonts.Inter.Identity.ContentSha256, fonts.Cjk.Identity.ContentSha256);
            Assert.NotEqual(fonts.Cjk.Identity.ContentSha256, fonts.Arabic.Identity.ContentSha256);
            Assert.Equal("pra04-fontset-v1", fonts.FontSetIdentity);
            Assert.False(string.IsNullOrWhiteSpace(fonts.Cjk.Identity.FontVersion));
            Assert.Equal(fonts.Cjk.Identity.ContentSha256, fonts.Identify(fonts.Cjk.GlyphTypeface).ContentSha256);
        }, CancellationToken.None);

    // ------------------------------------------------------------------ P3 shaping golden corpus

    [Fact]
    public Task Shaper_LatinText_ProducesSingleInterRun_WithStableGoldenGlyphIds() =>
        _session.Value.Dispatch(() =>
        {
            var shaper = new AvaloniaMapLabelShaper(PinnedMapFonts.Create());
            var sourceId = Guid.Parse("11111111-1111-4111-8111-111111111111");

            var shaped = shaper.Shape(sourceId, "hello world");
            var again = shaper.Shape(sourceId, "hello world");

            var run = Assert.Single(shaped.Runs);
            Assert.Equal("Latn", run.ScriptCode);
            Assert.Equal(TextDirection.LeftToRight, run.Direction);
            Assert.Equal((sbyte)0, run.BidiLevel);
            Assert.Equal(TextDirection.LeftToRight, shaped.ParagraphDirection);
            Assert.Equal(new TextSourceRange(0, 11), run.SourceRange);
            Assert.Equal("Inter", run.Typeface.FamilyName);
            Assert.Equal(13.0, run.FontRenderingEmSize, 9);
            Assert.Equal(new ushort[] { 660, 612, 723, 723, 775, 1681, 936, 775, 837, 723, 594 },
                run.Glyphs.Select(static g => g.GlyphId).ToArray());
            Assert.Equal(Enumerable.Range(0, 11).ToArray(), run.Glyphs.Select(static g => g.SourceCluster).ToArray());
            Assert.Equal(ShapedLabel.ComputeSourceContentFingerprint("hello world"), shaped.SourceContentFingerprint);
            Assert.Equal(shaped.ResultFingerprint, again.ResultFingerprint);
        }, CancellationToken.None);

    [Fact]
    public Task Shaper_DefaultFeatures_FormNoLigatures_AndKeepOneGlyphPerSourceCharacter() =>
        _session.Value.Dispatch(() =>
        {
            var shaper = new AvaloniaMapLabelShaper(PinnedMapFonts.Create());

            // Latin ligature-capable sequences in Inter stay one glyph per UTF-16 code unit under the engine's default features.
            foreach (var latin in new[] { "office affinity", "fi fl ffi" })
            {
                var shaped = shaper.Shape(Guid.Parse("44444444-4444-4444-8444-444444444444"), latin);
                var run = Assert.Single(shaped.Runs);
                Assert.Equal("Inter", run.Typeface.FamilyName);
                Assert.Equal(latin.Length, run.Glyphs.Count);
                Assert.Equal(Enumerable.Range(0, latin.Length).ToArray(), run.Glyphs.Select(static g => g.SourceCluster).ToArray());
            }

            // Arabic lam-alef sequences keep separate contextual glyphs (visual order right-to-left) instead of a ligature.
            foreach (var arabic in new[] { "لا", "الله" })
            {
                var shaped = shaper.Shape(Guid.Parse("44444444-4444-4444-8444-444444444444"), arabic);
                var run = Assert.Single(shaped.Runs);
                Assert.Equal("Noto Sans Arabic", run.Typeface.FamilyName);
                Assert.Equal(TextDirection.RightToLeft, run.Direction);
                Assert.Equal(arabic.Length, run.Glyphs.Count);
                Assert.Equal(Enumerable.Range(0, arabic.Length).Reverse().ToArray(), run.Glyphs.Select(static g => g.SourceCluster).ToArray());
            }
        }, CancellationToken.None);

    [Fact]
    public Task Shaper_MixedScriptText_ProducesRunsInLogicalOrder_WithResolvedScriptsAndBidi() =>
        _session.Value.Dispatch(() =>
        {
            var fonts = PinnedMapFonts.Create();
            var shaper = new AvaloniaMapLabelShaper(fonts);
            const string text = "北京 Riyadh القاهرة hello";

            var shaped = shaper.Shape(Guid.Parse("22222222-2222-4222-8222-222222222222"), text);

            Assert.Equal(text.Length, shaped.SourceTextLength);
            Assert.Equal(TextDirection.LeftToRight, shaped.ParagraphDirection);
            Assert.Equal(4, shaped.Runs.Count);
            Assert.Equal(Enumerable.Range(0, 4).ToArray(), shaped.Runs.Select(static r => r.VisualOrderIndex).ToArray());

            var cjk = shaped.Runs[0];
            Assert.Equal(0, cjk.SourceRange.Start);
            Assert.Equal(2, cjk.SourceRange.Length);
            Assert.Equal("Hani", cjk.ScriptCode);
            Assert.Equal(CjkSha256, cjk.Typeface.ContentSha256);
            Assert.Equal(TextDirection.LeftToRight, cjk.Direction);

            var latin1 = shaped.Runs[1];
            Assert.Equal(2, latin1.SourceRange.Start);
            Assert.Equal(8, latin1.SourceRange.Length); // " Riyadh " with the trailing space clustered into the strong run
            Assert.Equal("Latn", latin1.ScriptCode);
            Assert.Equal(fonts.Inter.Identity.ContentSha256, latin1.Typeface.ContentSha256);

            var arabic = shaped.Runs[2];
            Assert.Equal(10, arabic.SourceRange.Start);
            Assert.Equal(7, arabic.SourceRange.Length); // "القاهرة" is 7 UTF-16 code units
            Assert.Equal("Arab", arabic.ScriptCode);
            Assert.Equal(ArabicSha256, arabic.Typeface.ContentSha256);
            Assert.Equal(TextDirection.RightToLeft, arabic.Direction);
            Assert.Equal(1, arabic.BidiLevel % 2);
            Assert.NotEmpty(arabic.Glyphs);

            var latin2 = shaped.Runs[3];
            Assert.Equal(17, latin2.SourceRange.Start);
            Assert.Equal(6, latin2.SourceRange.Length);
            Assert.Equal("Latn", latin2.ScriptCode);
            Assert.Equal(fonts.Inter.Identity.ContentSha256, latin2.Typeface.ContentSha256);

            foreach (var run in shaped.Runs)
            {
                Assert.All(run.Glyphs, g => Assert.InRange(g.SourceCluster, 0, run.SourceRange.Length - 1));
                Assert.All(run.Glyphs, g => Assert.True(double.IsFinite(g.AdvanceX) && double.IsFinite(g.OffsetX) && double.IsFinite(g.OffsetY)));
            }
        }, CancellationToken.None);

    [Fact]
    public Task Shaper_RtlParagraph_KeepsRunArrayLogical_WhileVisualOrderReverses() =>
        _session.Value.Dispatch(() =>
        {
            var shaper = new AvaloniaMapLabelShaper(PinnedMapFonts.Create());
            const string text = "القاهرة 123";

            var shaped = shaper.Shape(Guid.Parse("33333333-3333-4333-8333-333333333333"), text);

            Assert.Equal(TextDirection.RightToLeft, shaped.ParagraphDirection);
            Assert.Equal(0, shaped.Runs[0].SourceRange.Start);
            Assert.Equal("Arab", shaped.Runs[0].ScriptCode);
            Assert.Equal(TextDirection.RightToLeft, shaped.Runs[0].Direction);
            Assert.Equal(shaped.Runs.Count - 1, shaped.Runs[0].VisualOrderIndex);
            Assert.Equal(Enumerable.Range(0, shaped.Runs.Count).ToArray(),
                shaped.Runs.Select(static r => r.VisualOrderIndex).OrderBy(static i => i).ToArray());
            Assert.Equal(text.Length, shaped.Runs.Sum(static r => r.SourceRange.Length));
        }, CancellationToken.None);

    [Fact]
    public Task Shaper_UnpinnedFallbackFace_FailsClosed() =>
        _session.Value.Dispatch(() =>
        {
            var shaper = new AvaloniaMapLabelShaper(PinnedMapFonts.Create());
            // Emoji are covered by none of the three pinned faces; the shaper must reject the fallback
            // face rather than silently using an OS font.
            Assert.Throws<MapLabelShapingException>(() => shaper.Shape(Guid.NewGuid(), "Spring \U0001F600"));
        }, CancellationToken.None);

    // ------------------------------------------------------------------ P5 + P6 pipeline

    [Fact]
    public Task Pipeline_RendersLabelOnce_CachesLayoutAndRaster_AndReportsStats() =>
        _session.Value.Dispatch(() =>
        {
            var candidate = new LabelCandidate(Guid.Parse("11111111-1111-4111-8111-111111111111"), "Spring", 0, 0);
            var snapshot = SnapshotWithLabels(candidate);
            var viewport = new LabelViewport(400, 300, 0, 0, 1.0);
            var color = new SKColor(0x26, 0x2F, 0x36);

            using var pipeline = new MapLabelRenderPipeline();
            using var surface = SKSurface.Create(new SKImageInfo(400, 300, SKColorType.Bgra8888, SKAlphaType.Premul));
            Assert.NotNull(surface);
            surface.Canvas.Clear(new SKColor(0xE8, 0xE9, 0xEB));

            var first = pipeline.Draw(surface.Canvas, snapshot, viewport, renderScaling: 1.0, color);
            Assert.Equal(1, first.CandidateCount);
            Assert.Equal(1, first.PlacedCount);
            Assert.Equal(0, first.ShapingFailureCount);
            Assert.Equal(0, first.RejectedNoPlacementCount);
            Assert.False(first.LayoutCacheHit);
            Assert.Equal(1, first.ShapedCacheMisses);
            Assert.Equal(1, first.RasterCacheMisses);
            Assert.True(CountInkPixels(surface) > 0, "Expected rasterized glyph pixels below the label origin.");

            var second = pipeline.Draw(surface.Canvas, snapshot, viewport, renderScaling: 1.0, color);
            Assert.Equal(1, second.PlacedCount);
            Assert.True(second.LayoutCacheHit);
            Assert.Equal(0, second.RasterCacheMisses);
            Assert.Equal(1, second.RasterCacheHits);
            Assert.Equal(0, second.ShapedCacheMisses);
            Assert.Equal(1, pipeline.LayoutStatistics.EntryCount);
            Assert.Equal(1, pipeline.ShapedStatistics.EntryCount);
            Assert.Equal(1, pipeline.RasterStatistics.EntryCount);

            // A pan far away changes the layout cache key; the shaped label is reused and nothing is drawn.
            var offscreen = pipeline.Draw(surface.Canvas, snapshot, new LabelViewport(400, 300, 5000, 5000, 1.0), 1.0, color);
            Assert.Equal(1, offscreen.CandidateCount);
            Assert.Equal(0, offscreen.PlacedCount);
            Assert.False(offscreen.LayoutCacheHit);
            Assert.Equal(1, offscreen.ShapedCacheHits);
            Assert.Equal(0, offscreen.ShapedCacheMisses);
            Assert.Equal(0, offscreen.RasterCacheMisses);
        }, CancellationToken.None);

    [Fact]
    public Task Pipeline_ShapingFailure_IsIsolatedAndReported() =>
        _session.Value.Dispatch(() =>
        {
            var bad = new LabelCandidate(Guid.Parse("44444444-4444-4444-8444-444444444444"), "Spring \U0001F600", 0, 0);
            var good = new LabelCandidate(Guid.Parse("55555555-5555-4555-8555-555555555555"), "River", 60, 0);
            var snapshot = SnapshotWithLabels(bad, good);
            var viewport = new LabelViewport(400, 300, 0, 0, 1.0);

            using var pipeline = new MapLabelRenderPipeline();
            using var surface = SKSurface.Create(new SKImageInfo(400, 300, SKColorType.Bgra8888, SKAlphaType.Premul));
            Assert.NotNull(surface);
            surface.Canvas.Clear(new SKColor(0xE8, 0xE9, 0xEB));

            var stats = pipeline.Draw(surface.Canvas, snapshot, viewport, 1.0, new SKColor(0x26, 0x2F, 0x36));

            Assert.Equal(2, stats.CandidateCount);
            Assert.Equal(1, stats.ShapingFailureCount);
            Assert.Equal(1, stats.PlacedCount);

            // Review finding (PRA-04 review F3): shaping-failure stats must stay truthful on a layout cache hit.
            var cached = pipeline.Draw(surface.Canvas, snapshot, viewport, 1.0, new SKColor(0x26, 0x2F, 0x36));
            Assert.True(cached.LayoutCacheHit);
            Assert.Equal(1, cached.ShapingFailureCount);
            Assert.Equal(1, cached.PlacedCount);
        }, CancellationToken.None);

    [Fact]
    public Task Pipeline_PanKeepsLabelOnScreen_DrawsCachedRasterAtCurrentAnchor() =>
        _session.Value.Dispatch(() =>
        {
            var candidate = new LabelCandidate(Guid.Parse("12121212-1212-4212-8212-121212121212"), "Spring", 0, 0);
            var snapshot = SnapshotWithLabels(candidate);
            var color = new SKColor(0x26, 0x2F, 0x36);
            using var pipeline = new MapLabelRenderPipeline();
            using var surface = SKSurface.Create(new SKImageInfo(400, 300, SKColorType.Bgra8888, SKAlphaType.Premul));
            Assert.NotNull(surface);

            surface.Canvas.Clear(new SKColor(0xE8, 0xE9, 0xEB));
            var first = pipeline.Draw(surface.Canvas, snapshot, new LabelViewport(400, 300, 0, 0, 1.0), 1.0, color);
            Assert.Equal(1, first.PlacedCount);
            Assert.Equal(1, first.RasterCacheMisses);
            var firstInkX = MeanInkX(surface);
            Assert.True(firstInkX > 0, "Expected ink on the first frame.");

            // PRA-04 review F1: camera moves left by 60 map px; the anchor and label shift right by 60
            // logical px while remaining fully on screen. The shaped label and raster blob are reused,
            // but the label must be drawn at the new anchor, never at the cached frame's old position.
            surface.Canvas.Clear(new SKColor(0xE8, 0xE9, 0xEB));
            var panned = pipeline.Draw(surface.Canvas, snapshot, new LabelViewport(400, 300, -60, 0, 1.0), 1.0, color);
            Assert.Equal(1, panned.PlacedCount);
            Assert.False(panned.LayoutCacheHit);
            Assert.Equal(1, panned.ShapedCacheHits);
            Assert.Equal(1, panned.RasterCacheHits);
            Assert.Equal(0, panned.RasterCacheMisses);
            var pannedInkX = MeanInkX(surface);
            Assert.InRange(pannedInkX - firstInkX, 55.0, 65.0);
        }, CancellationToken.None);

    [Fact]
    public Task Pipeline_AnchorMovesOnSameViewport_RecomputesLayoutInsteadOfReusingStalePlacement() =>
        _session.Value.Dispatch(() =>
        {
            var id = Guid.Parse("13131313-1313-4313-8313-131313131313");
            var color = new SKColor(0x26, 0x2F, 0x36);
            var viewport = new LabelViewport(400, 300, 0, 0, 1.0);
            using var pipeline = new MapLabelRenderPipeline();
            using var surface = SKSurface.Create(new SKImageInfo(400, 300, SKColorType.Bgra8888, SKAlphaType.Premul));
            Assert.NotNull(surface);

            surface.Canvas.Clear(new SKColor(0xE8, 0xE9, 0xEB));
            var first = pipeline.Draw(
                surface.Canvas, SnapshotWithLabels(new LabelCandidate(id, "Spring", 0, 0)), viewport, 1.0, color);
            Assert.Equal(1, first.PlacedCount);
            var firstInkX = MeanInkX(surface);

            // PRA-04 review F2: same viewport, same label text/identity, but the anchor moved 60 map px
            // left (geometry moved without a rename). The layout cache key must miss and place anew.
            surface.Canvas.Clear(new SKColor(0xE8, 0xE9, 0xEB));
            var moved = pipeline.Draw(
                surface.Canvas, SnapshotWithLabels(new LabelCandidate(id, "Spring", -60, 0)), viewport, 1.0, color);
            Assert.Equal(1, moved.PlacedCount);
            Assert.False(moved.LayoutCacheHit);
            Assert.Equal(1, moved.ShapedCacheHits);
            var movedInkX = MeanInkX(surface);
            Assert.InRange(movedInkX - firstInkX, -65.0, -55.0);
        }, CancellationToken.None);

    // ------------------------------------------------------------------ helpers

    private static double MeanInkX(SKSurface surface)
    {
        using var image = surface.Snapshot();
        using var pixmap = image.PeekPixels();
        double sum = 0;
        var count = 0;
        for (var y = 0; y < pixmap.Height; y++)
        {
            for (var x = 0; x < pixmap.Width; x++)
            {
                var pixel = pixmap.GetPixelColor(x, y);
                if (pixel.Alpha == 255 && pixel.Red < 80 && pixel.Green < 90 && pixel.Blue < 100)
                {
                    sum += x;
                    count++;
                }
            }
        }

        return count == 0 ? -1 : sum / count;
    }

    private static int CountInkPixels(SKSurface surface)
    {
        using var image = surface.Snapshot();
        using var pixmap = image.PeekPixels();
        var count = 0;
        for (var y = 0; y < pixmap.Height; y++)
        {
            for (var x = 0; x < pixmap.Width; x++)
            {
                var pixel = pixmap.GetPixelColor(x, y);
                if (pixel.Alpha == 255 && pixel.Red < 80 && pixel.Green < 90 && pixel.Blue < 100)
                {
                    count++;
                }
            }
        }

        return count;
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