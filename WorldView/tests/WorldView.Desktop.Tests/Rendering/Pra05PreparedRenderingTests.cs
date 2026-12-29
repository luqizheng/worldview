using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Headless;
using SkiaSharp;
using WorldView.Application.Abstractions;
using WorldView.Desktop.Rendering;
using WorldView.Domain.Time;
using WorldView.Presentation.Assembly;
using WorldView.Presentation.Identity;
using WorldView.Presentation.Projection;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Scene.Caching;
using WorldView.Presentation.Scene.Chunking;
using WorldView.Presentation.Scene.HitTesting;
using WorldView.Presentation.Scene.Lod;
using WorldView.Presentation.Scene.Preparation;
using WorldView.Presentation.Text;
using Xunit;

namespace WorldView.Desktop.Tests.Rendering;

/// <summary>
/// PRA-05 prepared-frame rendering and hit-testing gates: source-continuous deduplicated
/// draw is pixel-equivalent to the legacy whole-snapshot renderer across chunk seams and
/// pans, labels stay global, and frame-bound hit testing preserves source identity.
/// </summary>
public sealed class Pra05PreparedRenderingTests
{
    private static readonly Guid ProjectId = new("51525354-5556-5758-595a-5b5c5d5e5f60");
    private static readonly Guid RevisionId = new("61626364-6566-6768-696a-6b6c6d6e6f70");
    private static readonly Guid MapSpaceId = new("71727374-7576-7778-797a-7b7c7d7e7f80");
    private static readonly string DefinitionFingerprint = new('c', 64);

    private static PresentationContext Context()
        => PresentationContextFactory.ForContentProjection(
            PresentationContextFactory.FromValidatedWorkspace(
                new ValidatedWorkspaceContext
                {
                    MapId = Guid.Parse("00010203-0405-0607-0809-0a0b0c0d0e0f"),
                    BranchId = null,
                    RootHistoryId = Guid.NewGuid(),
                    HistoricalTime = HistoricalTime.Epoch,
                },
                viewportGeneration: 1));

    private static SceneItemSource Source(string type, out Guid objectId)
    {
        objectId = Guid.NewGuid();
        return new SceneItemSource(Context().MapId, objectId, Guid.NewGuid(), RevisionId, type);
    }

    private static SceneSnapshot BuildSource(params SceneItem[] items)
        => BuildSource(items, labels: null);

    private static SceneSnapshot BuildSource(SceneItem[] items, MapLabelContent? labels)
    {
        var context = Context();
        var mapIdentity = MapInitialStateContentIdentity.FromAuthoritativeRead(ProjectId, context.MapId, RevisionId);
        var spatialIdentity = SpatialReferenceDefinitionIdentity.FromValidatedDefinition(
            ProjectId, "pra05-desktop-local", 1, DefinitionFingerprint);
        var identity = SceneContentIdentity.Compute(context, mapIdentity, spatialIdentity);
        return new SceneSnapshot(
            context, 1, new[] { new SceneLayer(SceneLayerIds.MapGeometry, 1, items) },
            identity, mapIdentity, spatialIdentity, labels);
    }

    private static SceneSnapshot BuildPreparedFrame(
        SceneSnapshot source,
        double width = 64,
        double height = 64,
        double renderScaling = 1,
        double cameraX = 0,
        double cameraY = 0,
        double zoom = 4,
        long generation = 1,
        LargeFeaturePolicy? largePolicy = null,
        OverviewVisibleSetPolicy? visibleSetPolicy = null)
    {
        var options = new ChunkPreparationOptions(
            new ChunkGridSpec(MapSpaceId, "pra05-desktop-grid", 1, 0, 0, 10, 10),
            LodPolicy.FullDetailIdentity(),
            largePolicy ?? LargeFeaturePolicy.Disabled,
            "pra05-neutral-style-v1",
            MaxVisibleChunks: 256,
            OverviewVisibleSetPolicy: visibleSetPolicy);
        var result = PreparedSceneContentBuilder.Build(
            source,
            new PreparedViewportRequest(width, height, renderScaling, cameraX, cameraY, zoom, generation),
            options);
        Assert.True(result.Succeeded, result.Diagnostic);
        return new SceneSnapshot(
            source.Context, 2, Array.Empty<SceneLayer>(), source.ContentIdentity,
            source.MapInitialStateIdentity, source.SpatialReferenceIdentity, source.Labels, result.Content);
    }

    private static byte[] RenderPixels(SceneSnapshot snapshot, MapSceneRenderer? renderer = null,
        double width = 64, double height = 64, double renderScaling = 1,
        double cameraX = 0, double cameraY = 0, double zoom = 4)
    {
        using var surface = SKSurface.Create(new SKImageInfo((int)width, (int)height,
            SKColorType.Bgra8888, SKAlphaType.Premul));
        Assert.NotNull(surface);
        var frame = new ViewportFrameInput(
            snapshot, width, height, renderScaling, cameraX, cameraY, zoom, ViewportGeneration: 1);
        (renderer ?? new MapSceneRenderer()).Draw(surface.Canvas, frame);
        using var image = surface.Snapshot();
        using var bitmap = SKBitmap.FromImage(image);
        return bitmap.Bytes;
    }

    private static SceneItem[] SeamCrossingItems()
    {
        var polygon = new ScenePolygonItem(
            Source("landmass", out _),
            new[]
            {
                new ScenePolygonRings(new[]
                {
                    new SceneRing(new[]
                    {
                        new ScenePoint(-6, -4), new ScenePoint(6, -4),
                        new ScenePoint(6, 6), new ScenePoint(-6, 6),
                    })
                })
            },
            BuiltinNeutralSceneStyles.LandmassPolygon);
        var line = new SceneLineItem(
            Source("river", out _),
            new[]
            {
                new ScenePolyline(new[] { new ScenePoint(-14, 2), new ScenePoint(-4, 3), new ScenePoint(1, 1), new ScenePoint(12, 4) })
            },
            BuiltinNeutralSceneStyles.RiverLine);
        var pointA = new ScenePointItem(Source("point_of_interest", out _), new ScenePoint(-3, -3), BuiltinNeutralSceneStyles.PoiPoint);
        var pointB = new ScenePointItem(Source("point_of_interest", out _), new ScenePoint(9, 2), BuiltinNeutralSceneStyles.PoiPoint);
        return new SceneItem[] { polygon, line, pointA, pointB };
    }

    [Fact]
    public void PreparedRenderer_IsPixelEquivalentToLegacy_AcrossSeamsAndPans()
    {
        var source = BuildSource(SeamCrossingItems());
        var prepared = BuildPreparedFrame(source, cameraX: 0, cameraY: 0, zoom: 4);
        Assert.NotNull(prepared.PreparedContent);
        Assert.All(prepared.PreparedContent!.Chunks.SelectMany(static c => c.Fragments)
            .Where(f => f.SourceItem is SceneLineItem),
            fragment => Assert.Equal(RenderItemKind.Line, fragment.Kind));
        // The crossing line is referenced by more than one visible chunk fragment, but the
        // prepared draw batch contains its source only once (no seams / double strokes).
        Assert.True(prepared.PreparedContent.Chunks.SelectMany(static c => c.Fragments)
            .Count(f => f.SourceItem is SceneLineItem) >= 2);
        Assert.Equal(1, prepared.PreparedContent.DrawItems.Count(d => d.Item is SceneLineItem));
        Assert.Equal(4, prepared.PreparedContent.DrawItems.Count);

        var legacyPixels = RenderPixels(source);
        var preparedRenderer = new MapSceneRenderer();
        var preparedPixels = RenderPixels(prepared, preparedRenderer);
        Assert.Equal(legacyPixels, preparedPixels);
        Assert.Equal(prepared.PreparedContent.DrawItems.Count, preparedRenderer.LastPreparedDrawItemCount);

        // Pan/zoom across different chunk sets remains pixel-equivalent.
        var pannedSourcePixels = RenderPixels(source, cameraX: 5, cameraY: -2, zoom: 2.5);
        var preparedPanFrame = BuildPreparedFrame(source, cameraX: 5, cameraY: -2, zoom: 2.5, generation: 2);
        var pannedPreparedPixels = RenderPixels(preparedPanFrame, cameraX: 5, cameraY: -2, zoom: 2.5);
        Assert.Equal(pannedSourcePixels, pannedPreparedPixels);
    }

    [Fact]
    public void PreparedRenderer_LargeFeatureDrawnOnce_AndPixelEquivalent()
    {
        var longLine = new SceneLineItem(
            Source("river", out _),
            new[]
            {
                new ScenePolyline(new[] { new ScenePoint(-40, 0), new ScenePoint(0, 1), new ScenePoint(40, 0) })
            },
            BuiltinNeutralSceneStyles.RiverLine);
        var point = new ScenePointItem(Source("point_of_interest", out _), new ScenePoint(1, 1), BuiltinNeutralSceneStyles.PoiPoint);
        var source = BuildSource(longLine, point);
        var prepared = BuildPreparedFrame(source, zoom: 2, largePolicy: new LargeFeaturePolicy(chunkSpanThreshold: 2));
        var content = prepared.PreparedContent!;
        Assert.Equal(1, content.Diagnostics.LargeFeatureCandidateCount);
        Assert.Single(content.LargeFeatureFragments);
        Assert.Equal(1, content.DrawItems.Count(d => d.Item.ItemId == longLine.ItemId));
        Assert.Equal(RenderPixels(source, zoom: 2), RenderPixels(prepared, zoom: 2));
    }

    [Fact]
    public void PreparedRenderer_ConsumesOnlyPreparedDrawItems_WithoutChunkDiscoveryOrMutation()
    {
        var source = BuildSource(SeamCrossingItems());
        var prepared = BuildPreparedFrame(source, cameraX: 0, cameraY: 0, zoom: 4);
        var original = prepared.PreparedContent!;
        var drawItems = original.DrawItems;
        var sourceItemsBefore = source.Layers.SelectMany(static l => l.Items).ToArray();
        var drawItemReferences = drawItems.Select(static d => d.Item).ToArray();
        var content = new PreparedSceneContent(
            source,
            original.Grid,
            original.LodSelection,
            original.ViewportGeneration,
            original.StyleRevision,
            original.VisibleBounds,
            chunks: Array.Empty<ChunkSceneProduct>(),
            largeFeatureFragments: Array.Empty<RenderFragment>(),
            drawItems: drawItems,
            diagnostics: new PreparedSceneDiagnostics(0, 0, 0, 0, 0, 0, 0, 0, drawItems.Count,
                new PreparedSceneTiming(0), new ChunkCacheDiagnostics(0, 0, 0, 0, 0, 0, 0, 0, 0, 0)));
        var frameSnapshot = new SceneSnapshot(
            source.Context, 2, Array.Empty<SceneLayer>(), source.ContentIdentity,
            source.MapInitialStateIdentity, source.SpatialReferenceIdentity, source.Labels, content);
        var renderer = new MapSceneRenderer();

        var pixels = RenderPixels(frameSnapshot, renderer, cameraX: 0, cameraY: 0, zoom: 4);

        Assert.Equal(RenderPixels(source, cameraX: 0, cameraY: 0, zoom: 4), pixels);
        Assert.Equal(drawItems.Count, renderer.LastPreparedDrawItemCount);
        Assert.Equal(sourceItemsBefore, source.Layers.SelectMany(static l => l.Items).ToArray());
        Assert.Equal(drawItemReferences, drawItems.Select(static d => d.Item).ToArray());
        Assert.All(drawItems, item => Assert.Equal(item.LodLevel, original.LodSelection.Level));
    }

    private static readonly Lazy<HeadlessUnitTestSession> _session = new(
        () => HeadlessUnitTestSession.GetOrStartForAssembly(typeof(Pra05PreparedRenderingTests).Assembly),
        LazyThreadSafetyMode.ExecutionAndPublication);

    [Fact]
    public Task PreparedRenderer_VisibleSetBudget_FiltersLabelsToSelectedDrawItems() =>
        _session.Value.Dispatch(() =>
        {
            var polygonId = Guid.Parse("13131313-1313-4313-8313-131313131313");
            var pointId = Guid.Parse("14141414-1414-4414-8414-141414141414");
            var polygon = new ScenePolygonItem(
                new SceneItemSource(Context().MapId, polygonId, Guid.NewGuid(), RevisionId, "landmass"),
                new[]
                {
                    new ScenePolygonRings(new[]
                    {
                        new SceneRing(new[]
                        {
                            new ScenePoint(-4, -4), new ScenePoint(4, -4),
                            new ScenePoint(4, 4), new ScenePoint(-4, 4),
                        })
                    })
                },
                BuiltinNeutralSceneStyles.LandmassPolygon);
            var point = new ScenePointItem(
                new SceneItemSource(Context().MapId, pointId, Guid.NewGuid(), RevisionId, "point_of_interest"),
                new ScenePoint(1, 1), BuiltinNeutralSceneStyles.PoiPoint);
            var labels = new MapLabelContent(
                new[]
                {
                    new LabelSourceEntry(polygonId, "Land"),
                    new LabelSourceEntry(pointId, "Spot"),
                },
                new[]
                {
                    new LabelCandidate(polygonId, "Land", 0, 0),
                    new LabelCandidate(pointId, "Spot", 1, 1),
                },
                new MapLabelSourceDiagnostics(2, 2, 0, 0, 0, 0));
            var source = BuildSource(new SceneItem[] { polygon, point }, labels);
            var policy = new OverviewVisibleSetPolicy("pra05-visible-set-test-v1", 1);
            var budgeted = BuildPreparedFrame(source, zoom: 4, visibleSetPolicy: policy);
            Assert.NotNull(budgeted.PreparedContent!.VisibleLabelSourceIds);
            Assert.Contains(polygonId, budgeted.PreparedContent.VisibleLabelSourceIds!);
            Assert.DoesNotContain(pointId, budgeted.PreparedContent.VisibleLabelSourceIds!);

            var budgetedRenderer = new MapSceneRenderer();
            RenderPixels(budgeted, budgetedRenderer, zoom: 4);
            Assert.NotNull(budgetedRenderer.LastLabelRenderStats);
            Assert.Equal(1, budgetedRenderer.LastLabelRenderStats!.Value.CandidateCount);
            Assert.Equal(1, budgetedRenderer.LastLabelRenderStats!.Value.PlacedCount);

            var identity = BuildPreparedFrame(source, zoom: 4);
            var identityRenderer = new MapSceneRenderer();
            RenderPixels(identity, identityRenderer, zoom: 4);
            Assert.Null(identity.PreparedContent!.VisibleLabelSourceIds);
            Assert.Equal(2, identityRenderer.LastLabelRenderStats!.Value.CandidateCount);
            Assert.Equal(2, identityRenderer.LastLabelRenderStats!.Value.PlacedCount);
        }, CancellationToken.None);

    [Fact]
    public Task PreparedRenderer_LabelsStayGlobalViewportWide_NoChunkDuplication() =>
        _session.Value.Dispatch(() =>
        {
            var sourceId = Guid.Parse("12121212-1212-4212-8212-121212121212");
            var labels = new MapLabelContent(
                new[] { new LabelSourceEntry(sourceId, "North") },
                new[] { new LabelCandidate(sourceId, "North", 0, 0) },
                new MapLabelSourceDiagnostics(1, 1, 0, 0, 0, 0));
            var point = new ScenePointItem(
                new SceneItemSource(Context().MapId, sourceId, Guid.NewGuid(), RevisionId, "point_of_interest"),
                new ScenePoint(0, 0), BuiltinNeutralSceneStyles.PoiPoint);
            var source = BuildSource(new SceneItem[] { point }, labels);
            var prepared = BuildPreparedFrame(source, zoom: 4);
            Assert.Same(source.Labels, prepared.Labels);
            Assert.Equal(source.LabelSourceFingerprint, prepared.LabelSourceFingerprint);
            Assert.DoesNotContain(prepared.PreparedContent!.Chunks.SelectMany(static c => c.Fragments),
                f => f.SourceItem.ItemId != point.ItemId);

            var legacyRenderer = new MapSceneRenderer();
            var preparedRenderer = new MapSceneRenderer();
            var legacyPixels = RenderPixels(source, legacyRenderer, zoom: 4);
            var preparedPixels = RenderPixels(prepared, preparedRenderer, zoom: 4);
            Assert.Equal(legacyPixels, preparedPixels);
            Assert.NotNull(preparedRenderer.LastLabelRenderStats);
            Assert.Equal(1, preparedRenderer.LastLabelRenderStats!.Value.CandidateCount);
            Assert.Equal(1, preparedRenderer.LastLabelRenderStats!.Value.PlacedCount);
        }, CancellationToken.None);

    [Fact]
    public void HitTest_PreparedFrame_MatchesLegacy_AndFailsSafeOutsideCoverage()
    {
        var source = BuildSource(SeamCrossingItems());
        var prepared = BuildPreparedFrame(source, width: 64, height: 64, zoom: 4);
        var frameLegacy = new ViewportFrameInput(source, 64, 64, 1, 0, 0, 4, ViewportGeneration: 1);
        var framePrepared = new ViewportFrameInput(prepared, 64, 64, 1, 0, 0, 4, ViewportGeneration: 1);
        var pointer = new ViewportLogicalPixel(32 + 4 * 4, 32 + 2 * 4);
        var legacyResult = ViewportHitTest.Query(in frameLegacy, source.SpatialIndex, pointer);
        var preparedResult = ViewportHitTest.Query(in framePrepared, prepared.SpatialIndex, pointer);
        Assert.Equal(legacyResult.Status, preparedResult.Status);
        Assert.Equal(legacyResult.Candidates.Select(static c => c.ItemId), preparedResult.Candidates.Select(static c => c.ItemId));
        Assert.Equal(prepared, preparedResult.Snapshot);
        Assert.All(preparedResult.Candidates, candidate =>
            Assert.StartsWith("scene.item.", candidate.ItemId));

        // Pointer near edge whose tolerance query extends outside prepared coverage must not
        // return a stale/partial NoHit answer.
        var edgePointer = new ViewportLogicalPixel(63.5, 32);
        var edge = ViewportHitTest.Query(in framePrepared, prepared.SpatialIndex, edgePointer);
        Assert.Equal(SceneHitTestStatus.Indeterminate, edge.Status);
    }

    [Fact]
    public void HitTest_PreparedFrame_WithOverviewVisibleSet_OnlySelectedDrawItemsAreHittable()
    {
        var bigPolygon = new ScenePolygonItem(
            Source("landmass", out _),
            new[]
            {
                new ScenePolygonRings(new[]
                {
                    new SceneRing(new[]
                    {
                        new ScenePoint(-7, -1), new ScenePoint(-1, -1),
                        new ScenePoint(-1, 1), new ScenePoint(-7, 1),
                    }),
                }),
            },
            BuiltinNeutralSceneStyles.LandmassPolygon);
        var smallPolygon = new ScenePolygonItem(
            Source("landmass", out _),
            new[]
            {
                new ScenePolygonRings(new[]
                {
                    new SceneRing(new[]
                    {
                        new ScenePoint(1, -1), new ScenePoint(3, -1),
                        new ScenePoint(3, 1), new ScenePoint(1, 1),
                    }),
                }),
            },
            BuiltinNeutralSceneStyles.LandmassPolygon);
        var source = BuildSource(bigPolygon, smallPolygon);
        var prepared = BuildPreparedFrame(
            source, width: 64, height: 64, zoom: 4,
            visibleSetPolicy: new OverviewVisibleSetPolicy("pra05-overview-visible-set-v1", 1));
        var drawItems = prepared.PreparedContent!.DrawItems;
        Assert.Equal(new[] { bigPolygon.ItemId }, drawItems.Select(static d => d.Item.ItemId));

        var framePrepared = new ViewportFrameInput(prepared, 64, 64, 1, 0, 0, 4, ViewportGeneration: 1);
        var selectedPointer = new ViewportLogicalPixel(32 + (-4) * 4, 32);
        var suppressedPointer = new ViewportLogicalPixel(32 + 2 * 4, 32);
        var selectedResult = ViewportHitTest.Query(in framePrepared, prepared.SpatialIndex, selectedPointer);
        Assert.Equal(SceneHitTestStatus.Candidates, selectedResult.Status);
        Assert.Equal(new[] { bigPolygon.ItemId }, selectedResult.Candidates.Select(static c => c.ItemId));

        var suppressedResult = ViewportHitTest.Query(in framePrepared, prepared.SpatialIndex, suppressedPointer);
        Assert.Equal(SceneHitTestStatus.NoHit, suppressedResult.Status);
        Assert.Empty(suppressedResult.Candidates);
    }
}