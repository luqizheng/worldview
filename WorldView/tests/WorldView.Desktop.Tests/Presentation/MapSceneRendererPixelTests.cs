using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using SkiaSharp;
using WorldView.Application.Abstractions;
using WorldView.Application.Sessions;
using WorldView.Desktop.Rendering;
using WorldView.Domain.Time;
using WorldView.Presentation.Assembly;
using WorldView.Presentation.Identity;
using WorldView.Presentation.Publication;
using WorldView.Presentation.Projection;
using WorldView.Presentation.Results;
using WorldView.Presentation.Scene;
using Xunit;

namespace WorldView.Desktop.Tests.Presentation;

/// <summary>
/// WP-RA-02-A R1-P2-03 MapSceneRenderer 真实 Skia 绘制像素测试。
///
/// 既有 A-01/A-03 的 RecordingRenderer 覆写 Draw、以 <c>Draw(canvas: null!)</c>
/// 验证快照引用传递——从不执行基类绘制路径，也不验证 ResolveBackground 的
/// 颜色解析行为。本组测试以真实 <see cref="MapSceneRenderer"/>（不覆写）在
/// Skia CPU Surface（纯软件光栅，无 GPU / 无平台图形设备依赖、无需 GUI）上
/// 实际执行绘制命令，对空态/中性背景、STYLE-01 Point/Line/Polygon 像素、
/// Landmass→River→POI 覆盖顺序、binary64 大坐标变换以及默认相机取景进行断言。
/// 资源（Surface / Bitmap / Pixmap / Runtime）全部 using / finally 释放。
/// </summary>
public class MapSceneRendererPixelTests
{
    private readonly Xunit.ITestOutputHelper _output;

    public MapSceneRendererPixelTests(ITestOutputHelper output) => _output = output;

    private static readonly int _size = 16;

    /// <summary>空态背景（MapSceneRenderer.EmptyStateBackground 的契约值）。</summary>
    private static readonly SKColor EmptyStateBackground = new(0x20, 0x22, 0x26);

    /// <summary>已发布中性背景（builtin-neutral-background/v1 的内置基线解释）。</summary>
    private static readonly SKColor PublishedNeutralBackground = new(0xE8, 0xE9, 0xEB);

    private static ViewportFrameInput Frame(SceneSnapshot? snapshot) => new(
        Snapshot: snapshot,
        Width: _size,
        Height: _size,
        RenderScaling: 1.0,
        CameraX: 0.0,
        CameraY: 0.0,
        Zoom: 1.0,
        ViewportGeneration: 1);

    /// <summary>
    /// 经真实生产管线发布一帧含已知背景 token 的快照（Context → Request →
    /// Prepare → Publish，M1 默认空白场景准备）。runtime 由调用方释放。
    /// </summary>
    private static async Task<(ViewportPresentationRuntime Runtime, SceneSnapshot Snapshot)> PublishBlankSnapshotAsync()
    {
        var runtime = ViewportPresentationRuntime.Create();
        var context = PresentationContextFactory.FromValidatedWorkspace(
            new ValidatedWorkspaceContext
            {
                MapId = Guid.NewGuid(),
                BranchId = null,
                RootHistoryId = Guid.NewGuid(),
                HistoricalTime = HistoricalTime.Epoch,
            },
            viewportGeneration: 1);
        var outcome = await runtime.RequestSceneAsync(context);
        Assert.Equal(PresentationRequestState.Published, outcome.State);
        Assert.NotNull(runtime.Publisher.Current);
        return (runtime, runtime.Publisher.Current!);
    }

    /// <summary>以真实渲染器在 CPU Surface 上绘制并取中心像素（资源就地释放）。</summary>
    private static SKColor RenderAndProbe(SceneSnapshot? snapshot)
    {
        using var surface = SKSurface.Create(new SKImageInfo(_size, _size, SKColorType.Bgra8888, SKAlphaType.Premul));
        Assert.NotNull(surface); // CPU 软件光栅可用（无 GPU / 平台图形设备依赖）

        new MapSceneRenderer().Draw(surface.Canvas, Frame(snapshot));

        using var pixmap = surface.PeekPixels()!;
        return pixmap.GetPixelColor(_size / 2, _size / 2);
    }

    [Fact]
    public void Draw_NullSnapshot_ProducesEmptyStateBackgroundPixels()
    {
        var pixel = RenderAndProbe(snapshot: null);

        Assert.Equal(EmptyStateBackground, pixel);
    }

    [Fact]
    public async Task Draw_PublishedNeutralSnapshot_ProducesNeutralBackgroundPixels()
    {
        var (runtime, snapshot) = await PublishBlankSnapshotAsync();
        try
        {
            var pixel = RenderAndProbe(snapshot);

            Assert.Equal(PublishedNeutralBackground, pixel);
        }
        finally
        {
            await runtime.DisposeAsync();
        }
    }

    [Fact]
    public async Task Draw_EmptyStateVsPublished_PixelOutputsDistinguishable()
    {
        var (runtime, snapshot) = await PublishBlankSnapshotAsync();
        try
        {
            var emptyPixel = RenderAndProbe(snapshot: null);
            var publishedPixel = RenderAndProbe(snapshot);

            // 两态在实际像素输出上可区分（不是"永远同色"的假渲染）。
            Assert.Equal(EmptyStateBackground, emptyPixel);
            Assert.Equal(PublishedNeutralBackground, publishedPixel);
            Assert.NotEqual(emptyPixel, publishedPixel);
        }
        finally
        {
            await runtime.DisposeAsync();
        }
    }

    private static SKColor RenderAt(SceneSnapshot snapshot, int x, int y,
        double cameraX = 0, double cameraY = 0, double zoom = 1)
    {
        const int size = 64;
        using var surface = SKSurface.Create(new SKImageInfo(size, size, SKColorType.Bgra8888, SKAlphaType.Premul));
        Assert.NotNull(surface);
        var frame = new ViewportFrameInput(
            Snapshot: snapshot,
            Width: size,
            Height: size,
            RenderScaling: 1.0,
            CameraX: cameraX,
            CameraY: cameraY,
            Zoom: zoom,
            ViewportGeneration: 1);
        new MapSceneRenderer().Draw(surface.Canvas, frame);
        using var pixmap = surface.PeekPixels()!;
        return pixmap.GetPixelColor(x, y);
    }

    private static SceneSnapshot ContentSnapshot(params SceneItem[] items)
    {
        var projectId = Guid.NewGuid();
        var mapId = Guid.NewGuid();
        var initialState = MapInitialStateContentIdentity.FromAuthoritativeRead(
            projectId, mapId, Guid.NewGuid());
        var spatialReference = SpatialReferenceDefinitionIdentity.FromValidatedDefinition(
            projectId, "local-cartesian", 1, new string('a', 64));
        var workspace = new ValidatedWorkspaceContext
        {
            MapId = mapId,
            BranchId = null,
            RootHistoryId = Guid.NewGuid(),
            HistoricalTime = HistoricalTime.Epoch
        };
        var context = PresentationContextFactory.ForContentProjection(
            PresentationContextFactory.FromValidatedWorkspace(workspace, viewportGeneration: 1));
        var identity = SceneContentIdentity.Compute(context, initialState, spatialReference);
        return new SceneSnapshot(
            context,
            snapshotVersion: 1,
            new[] { new SceneLayer(SceneLayerIds.MapGeometry, 1, items) },
            identity,
            initialState,
            spatialReference);
    }

    private static SceneItemSource Source(string objectTypeKey)
        => new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), objectTypeKey);

    [Fact]
    public void Draw_ContentSnapshot_RendersPoiWithApprovedStyle01()
    {
        var snapshot = ContentSnapshot(new ScenePointItem(
            Source("point_of_interest"), new ScenePoint(0, 0), BuiltinNeutralSceneStyles.PoiPoint));

        var center = RenderAt(snapshot, 32, 32, zoom: 4);

        Assert.Equal(new SKColor(231, 184, 91, 255), center);
    }

    [Fact]
    public void Draw_ContentSnapshot_RendersRiverLineWithApprovedStyle01()
    {
        var item = new SceneLineItem(
            Source("river"),
            new[] { new ScenePolyline(new[] { new ScenePoint(-12, 0), new ScenePoint(12, 0) }) },
            BuiltinNeutralSceneStyles.RiverLine);
        var snapshot = ContentSnapshot(item);

        var center = RenderAt(snapshot, 32, 32, zoom: 4);

        Assert.Equal(new SKColor(86, 140, 175, 255), center);
    }

    [Fact]
    public void Draw_ContentSnapshot_RendersLandmassPolygonWithApprovedStyle01()
    {
        var polygon = new ScenePolygonRings(new[]
        {
            new SceneRing(new[]
            {
                new ScenePoint(-12, -12),
                new ScenePoint(12, -12),
                new ScenePoint(12, 12),
                new ScenePoint(-12, 12)
            })
        });
        var snapshot = ContentSnapshot(new ScenePolygonItem(
            Source("landmass"), new[] { polygon }, BuiltinNeutralSceneStyles.LandmassPolygon));

        var center = RenderAt(snapshot, 32, 32);

        Assert.Equal(new SKColor(213, 222, 208, 255), center);
    }

    [Fact]
    public void Draw_OverlappingContent_UsesLandmassThenRiverThenPoiOrder()
    {
        var polygon = new ScenePolygonRings(new[]
        {
            new SceneRing(new[]
            {
                new ScenePoint(-12, -12), new ScenePoint(12, -12),
                new ScenePoint(12, 12), new ScenePoint(-12, 12)
            })
        });
        var items = new SceneItem[]
        {
            new ScenePointItem(Source("point_of_interest"), new ScenePoint(0, 0), BuiltinNeutralSceneStyles.PoiPoint),
            new SceneLineItem(Source("river"),
                new[] { new ScenePolyline(new[] { new ScenePoint(-12, 0), new ScenePoint(12, 0) }) },
                BuiltinNeutralSceneStyles.RiverLine),
            new ScenePolygonItem(Source("landmass"), new[] { polygon }, BuiltinNeutralSceneStyles.LandmassPolygon)
        };
        var snapshot = ContentSnapshot(items);

        var center = RenderAt(snapshot, 32, 32, zoom: 4);

        Assert.Equal(new SKColor(231, 184, 91, 255), center);
    }

    [Fact]
    public void Draw_LargeMapCoordinates_AppliesBinary64CameraTransformBeforeNarrowing()
    {
        const double cameraX = 16_777_216;
        var snapshot = ContentSnapshot(new ScenePointItem(
            Source("point_of_interest"),
            new ScenePoint(cameraX + 2, 0),
            BuiltinNeutralSceneStyles.PoiPoint));

        var oldCameraCenter = RenderAt(snapshot, 32, 32, cameraX: cameraX, zoom: 10);
        var transformedPoint = RenderAt(snapshot, 52, 32, cameraX: cameraX, zoom: 10);

        Assert.Equal(PublishedNeutralBackground, oldCameraCenter);
        Assert.Equal(new SKColor(231, 184, 91, 255), transformedPoint);
    }

    [Fact]
    public async Task Binding_DefaultCameraFitsDeclaredExtentAndPreservesUserCamera()
    {
        var viewState = new WorkspaceViewState();
        var binding = new MapViewportBinding(viewState);
        var projectId = Guid.NewGuid();
        var mapInitialState = MapInitialStateContentIdentity.FromAuthoritativeRead(
            projectId, Guid.NewGuid(), Guid.NewGuid());
        var spatialReference = SpatialReferenceDefinitionIdentity.FromValidatedDefinition(
            projectId, "local-cartesian", 1, new string('c', 64));
        try
        {
            binding.OnViewportChanged(800, 600, 1);
            binding.SetDeclaredMapExtent(
                new MapSceneExtentSnapshot(-100m, -50m, 100m, 50m),
                mapInitialState,
                spatialReference);
            _ = binding.CaptureFrame();

            Assert.Equal(0, viewState.CameraX);
            Assert.Equal(0, viewState.CameraY);
            Assert.Equal(3.64, viewState.Zoom, 10);

            binding.SetCamera(new ViewportCamera(20, 30, 2));
            binding.SetDeclaredMapExtent(
                new MapSceneExtentSnapshot(-500m, -250m, 500m, 250m),
                mapInitialState,
                spatialReference);
            _ = binding.CaptureFrame();

            Assert.Equal(20, viewState.CameraX);
            Assert.Equal(30, viewState.CameraY);
            Assert.Equal(2, viewState.Zoom);
        }
        finally
        {
            await binding.RequestClose();
        }
    }

    private static ViewportPresentationRuntime ContentRuntime(int itemCount = 1)
        => ViewportPresentationRuntime.Create(contentPreparationFactory: request =>
        {
            var projectId = Guid.NewGuid();
            var mapInitialState = MapInitialStateContentIdentity.FromAuthoritativeRead(
                projectId, request.Context.MapId, Guid.NewGuid());
            var spatialReference = SpatialReferenceDefinitionIdentity.FromValidatedDefinition(
                projectId, "local-cartesian", 1, new string('b', 64));
            var identity = SceneContentIdentity.Compute(request.Context, mapInitialState, spatialReference);
            var items = new SceneContentItem[itemCount];
            for (var index = 0; index < items.Length; index++)
            {
                items[index] = new ScenePointItem(
                    new SceneItemSource(
                        request.Context.MapId,
                        Guid.Parse($"00000000-0000-0000-0000-{index + 1:D12}"),
                        Guid.Parse($"10000000-0000-0000-0000-{index + 1:D12}"),
                        mapInitialState.RevisionId,
                        "point_of_interest"),
                    new ScenePoint(100 + index, 200 + index),
                    BuiltinNeutralSceneStyles.PoiPoint);
            }
            var content = new ContentSceneProjection(identity, mapInitialState, spatialReference, items);
            var background = PresentationResult<BlankSceneContent>.Completed(
                request.Fingerprint,
                PresentationSubsystems.BlankScene,
                PresentationResultSchemas.BlankScene,
                new BlankSceneContent(new BlankBackgroundItem(
                    SceneItemIds.BlankBackground,
                    NeutralBackgroundTokens.BuiltinNeutralV1)));
            var contentResult = PresentationResult<ContentSceneProjection>.Completed(
                request.Fingerprint,
                PresentationSubsystems.ContentScene,
                PresentationResultSchemas.ContentScene,
                content);
            return new ContentScenePreparationPlan(
                request.Context,
                mapInitialState,
                spatialReference,
                _ => Task.FromResult(new ContentScenePreparationOutput(background, contentResult)));
        });

    [Fact]
    public async Task Binding_WithoutDeclaredExtent_FitsPublishedRenderBounds()
    {
        var viewState = new WorkspaceViewState();
        var runtime = ContentRuntime();
        var binding = new MapViewportBinding(viewState, runtime: runtime);
        try
        {
            binding.OnViewportChanged(800, 600, 1);
            var outcome = await binding.RequestSceneAsync(new ValidatedWorkspaceContext
            {
                MapId = Guid.NewGuid(),
                BranchId = null,
                RootHistoryId = Guid.NewGuid(),
                HistoricalTime = HistoricalTime.Epoch
            });

            Assert.Equal(PresentationRequestState.Published, outcome.Outcome.State);
            _ = binding.CaptureFrame();

            Assert.Equal(100, viewState.CameraX, 8);
            Assert.Equal(200, viewState.CameraY, 8);
            Assert.True(viewState.Zoom > 0);
        }
        finally
        {
            await binding.RequestClose();
        }
    }


    private static SKColor[] RenderPixels(SceneSnapshot snapshot, ViewportFrameInput frame, bool culling)
    {
        var width = checked((int)frame.Width);
        var height = checked((int)frame.Height);
        using var surface = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul));
        Assert.NotNull(surface);
        var renderer = new MapSceneRenderer();
        if (culling)
            renderer.Draw(surface.Canvas, frame);
        else
            renderer.DrawUnculledForTesting(surface.Canvas, frame);

        using var pixmap = surface.PeekPixels()!;
        var pixels = new SKColor[width * height];
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
                pixels[(y * width) + x] = pixmap.GetPixelColor(x, y);
        return pixels;
    }

    [Fact]
    public void Draw_CullingIsExactlyPixelEquivalentToUnculledBaseline_ForFixedSeedScenes()
    {
        var random = new Random(2026121705);
        var scales = new[] { 1.0, 1.25, 2.0, double.NaN, 0.0 };
        var zooms = new[] { 0.05, 0.25, 1.0, 3.0, 20.0 };

        for (var sceneIndex = 0; sceneIndex < 24; sceneIndex++)
        {
            var items = new SceneItem[48];
            for (var itemIndex = 0; itemIndex < items.Length; itemIndex++)
            {
                var x = random.Next(-180, 181);
                var y = random.Next(-140, 141);
                switch (random.Next(3))
                {
                    case 0:
                    {
                        var radius = random.Next(2, 18);
                        items[itemIndex] = new ScenePointItem(
                            Source("point_of_interest"),
                            new ScenePoint(x, y),
                            new SceneStyle(
                                BuiltinNeutralSceneStyles.PoiPoint.FillColor,
                                BuiltinNeutralSceneStyles.PoiPoint.StrokeColor,
                                BuiltinNeutralSceneStyles.PoiPoint.StrokeWidth,
                                radius));
                        break;
                    }
                    case 1:
                    {
                        var dx = random.Next(-90, 91);
                        var dy = random.Next(-90, 91);
                        items[itemIndex] = new SceneLineItem(
                            Source("river"),
                            new[] { new ScenePolyline(new[]
                            {
                                new ScenePoint(x, y),
                                new ScenePoint(x + dx, y + dy),
                                new ScenePoint(x + dx / 2, y - dy / 2)
                            }) },
                            BuiltinNeutralSceneStyles.RiverLine);
                        break;
                    }
                    default:
                    {
                        var halfWidth = random.Next(4, 30);
                        var halfHeight = random.Next(4, 24);
                        var ring = new SceneRing(new[]
                        {
                            new ScenePoint(x - halfWidth, y - halfHeight),
                            new ScenePoint(x + halfWidth, y - halfHeight),
                            new ScenePoint(x + halfWidth, y + halfHeight),
                            new ScenePoint(x - halfWidth, y + halfHeight)
                        });
                        items[itemIndex] = new ScenePolygonItem(
                            Source("landmass"),
                            new[] { new ScenePolygonRings(new[] { ring }) },
                            BuiltinNeutralSceneStyles.LandmassPolygon);
                        break;
                    }
                }
            }

            var snapshot = ContentSnapshot(items);
            var frame = new ViewportFrameInput(
                Snapshot: snapshot,
                Width: 96,
                Height: 72,
                RenderScaling: scales[sceneIndex % scales.Length],
                CameraX: sceneIndex % 4 == 0 ? 1_000_000 : random.Next(-60, 61),
                CameraY: sceneIndex % 5 == 0 ? -1_000_000 : random.Next(-50, 51),
                Zoom: zooms[sceneIndex % zooms.Length],
                ViewportGeneration: sceneIndex + 1);

            var expected = RenderPixels(snapshot, frame, culling: false);
            var actual = RenderPixels(snapshot, frame, culling: true);
            Assert.Equal(expected, actual);
        }
    }

    [Fact]
    public void Draw_CullingIsPixelEquivalentAtBinary64AndExtremeScaleBoundaries()
    {
        // At 1e16, adjacent binary64 values are two world units apart. The
        // one-device-pixel query guard (one world unit at zoom/scaling 1) is
        // therefore smaller than one coordinate ULP.
        foreach (var center in new[] { 1.0e16, -1.0e16 })
        {
            var rightEdge = center + 32.0;
            var leftEdge = center - 32.0;
            var points = new SceneItem[]
            {
                // Just outside / exactly on / just inside the left and right
                // viewport boundaries, using adjacent representable doubles.
                new ScenePointItem(Source("point_of_interest"),
                    new ScenePoint(Math.BitDecrement(leftEdge), center),
                    BuiltinNeutralSceneStyles.PoiPoint),
                new ScenePointItem(Source("point_of_interest"),
                    new ScenePoint(leftEdge, center),
                    BuiltinNeutralSceneStyles.PoiPoint),
                new ScenePointItem(Source("point_of_interest"),
                    new ScenePoint(Math.BitIncrement(leftEdge), center),
                    BuiltinNeutralSceneStyles.PoiPoint),
                new ScenePointItem(Source("point_of_interest"),
                    new ScenePoint(Math.BitDecrement(rightEdge), center),
                    BuiltinNeutralSceneStyles.PoiPoint),
                new ScenePointItem(Source("point_of_interest"),
                    new ScenePoint(rightEdge, center),
                    BuiltinNeutralSceneStyles.PoiPoint),
                new ScenePointItem(Source("point_of_interest"),
                    new ScenePoint(Math.BitIncrement(rightEdge), center),
                    BuiltinNeutralSceneStyles.PoiPoint),
                // Repeat the same boundary triplet on the vertical edges.
                new ScenePointItem(Source("point_of_interest"),
                    new ScenePoint(center, Math.BitDecrement(leftEdge)),
                    BuiltinNeutralSceneStyles.PoiPoint),
                new ScenePointItem(Source("point_of_interest"),
                    new ScenePoint(center, leftEdge),
                    BuiltinNeutralSceneStyles.PoiPoint),
                new ScenePointItem(Source("point_of_interest"),
                    new ScenePoint(center, Math.BitIncrement(leftEdge)),
                    BuiltinNeutralSceneStyles.PoiPoint),
                new ScenePointItem(Source("point_of_interest"),
                    new ScenePoint(center, Math.BitDecrement(rightEdge)),
                    BuiltinNeutralSceneStyles.PoiPoint),
                new ScenePointItem(Source("point_of_interest"),
                    new ScenePoint(center, rightEdge),
                    BuiltinNeutralSceneStyles.PoiPoint),
                new ScenePointItem(Source("point_of_interest"),
                    new ScenePoint(center, Math.BitIncrement(rightEdge)),
                    BuiltinNeutralSceneStyles.PoiPoint),
                // A central visible marker ensures this is not a vacuous
                // equality case even when edge points round outside.
                new ScenePointItem(Source("point_of_interest"),
                    new ScenePoint(center, center),
                    BuiltinNeutralSceneStyles.PoiPoint)
            };
            var snapshot = ContentSnapshot(points);
            var frame = new ViewportFrameInput(
                snapshot, 64, 64, 1.0, center, center, 1.0, 1);

            var baseline = RenderPixels(snapshot, frame, culling: false);
            var indexed = RenderPixels(snapshot, frame, culling: true);

            Assert.Equal(baseline, indexed);
            Assert.Contains(baseline, pixel => pixel != PublishedNeutralBackground);
            Assert.True(Math.BitIncrement(center) - center >= 2.0);
        }
    }

    [Fact]
    public void Draw_CullingFailsOpenAndRemainsPixelEquivalentForFiniteScaleProductUnderflowAndOverflow()
    {
        var snapshot = ContentSnapshot(
            new ScenePointItem(Source("point_of_interest"),
                new ScenePoint(0, 0), BuiltinNeutralSceneStyles.PoiPoint),
            new SceneLineItem(Source("river"),
                new[] { new ScenePolyline(new[] { new ScenePoint(-10, 0), new ScenePoint(10, 0) }) },
                BuiltinNeutralSceneStyles.RiverLine));

        // Each input is finite and individually positive. Their product is
        // respectively zero (underflow) or infinity (overflow), so the
        // viewport query must return all eligible candidates.
        var extremeFrames = new[]
        {
            new ViewportFrameInput(snapshot, 64, 64, 0.5, 0, 0, double.Epsilon, 1),
            new ViewportFrameInput(snapshot, 64, 64, 2.0, 0, 0, double.MaxValue, 2)
        };

        foreach (var frame in extremeFrames)
        {
            Assert.False(ViewportQueryRegion.TryComputeVisibleMapBounds(frame, out _));
            var candidates = ViewportQueryRegion.SelectVisibleCandidates(snapshot.SpatialIndex, frame);
            Assert.Equal(snapshot.SpatialIndex.Count, candidates.Count);

            var baseline = RenderPixels(snapshot, frame, culling: false);
            var indexed = RenderPixels(snapshot, frame, culling: true);
            Assert.Equal(baseline, indexed);
        }
    }

    [Fact]
    public void SceneSnapshot_OwnsOneEagerIndex_AndRenderDoesNotReplaceIt()
    {
        var snapshot = ContentSnapshot(
            new ScenePointItem(Source("point_of_interest"), new ScenePoint(0, 0), BuiltinNeutralSceneStyles.PoiPoint),
            new SceneLineItem(Source("river"),
                new[] { new ScenePolyline(new[] { new ScenePoint(-20, 0), new ScenePoint(20, 0) }) },
                BuiltinNeutralSceneStyles.RiverLine));

        var index = snapshot.SpatialIndex;
        Assert.Same(snapshot, index.SourceSnapshot);
        Assert.Equal(2, index.Count);
        Assert.True(index.BuildDuration >= TimeSpan.Zero);
        Assert.True(index.BuildAllocatedBytes > 0);
        Assert.Equal(index.BuildDuration, snapshot.Diagnostics.SpatialIndexBuildDuration);
        Assert.Equal(index.BuildAllocatedBytes, snapshot.Diagnostics.SpatialIndexBuildAllocatedBytes);
        Assert.Equal(index.Count, snapshot.Diagnostics.SpatialIndexEntryCount);

        _ = RenderPixels(snapshot, Frame(snapshot), culling: true);

        Assert.Same(index, snapshot.SpatialIndex);
    }


    [Fact]
    public void Draw_CullingIsPixelEquivalentAtViewportEdges_ForAllGeometryFamilies()
    {
        var point = new ScenePointItem(
            Source("point_of_interest"),
            new ScenePoint(54, 0),
            new SceneStyle(new SceneColor(231, 184, 91, 255), new SceneColor(50, 60, 70, 255), 4, 8));
        var line = new SceneLineItem(
            Source("river"),
            new[] { new ScenePolyline(new[] { new ScenePoint(-100, 35), new ScenePoint(100, 35) }) },
            new SceneStyle(null, new SceneColor(86, 140, 175, 255), 8, 0));
        var polygon = new ScenePolygonItem(
            Source("landmass"),
            new[] { new ScenePolygonRings(new[]
            {
                new SceneRing(new[]
                {
                    new ScenePoint(38, -28), new ScenePoint(62, -28),
                    new ScenePoint(62, 28), new ScenePoint(38, 28)
                })
            }) },
            BuiltinNeutralSceneStyles.LandmassPolygon);
        var snapshot = ContentSnapshot(point, line, polygon);
        var frame = new ViewportFrameInput(snapshot, 96, 72, 1.5, 0, 0, 1, 1);

        Assert.Equal(
            RenderPixels(snapshot, frame, culling: false),
            RenderPixels(snapshot, frame, culling: true));
    }

    [Fact]
    public void ViewportQueryRegion_FailsOpenForMissingMismatchedAndUnsafeIndexInputs()
    {
        var snapshot = ContentSnapshot(
            new ScenePointItem(Source("point_of_interest"), new ScenePoint(0, 0), BuiltinNeutralSceneStyles.PoiPoint),
            new SceneLineItem(Source("river"),
                new[] { new ScenePolyline(new[] { new ScenePoint(-30, 0), new ScenePoint(30, 0) }) },
                BuiltinNeutralSceneStyles.RiverLine));
        var otherSnapshot = ContentSnapshot(
            new ScenePointItem(Source("point_of_interest"), new ScenePoint(100, 100), BuiltinNeutralSceneStyles.PoiPoint));
        var frame = Frame(snapshot);
        var expected = SnapshotSpatialIndex.GetEligibleEntries(snapshot);

        var missing = ViewportQueryRegion.SelectVisibleCandidates(null, frame);
        var mismatched = ViewportQueryRegion.SelectVisibleCandidates(otherSnapshot.SpatialIndex, frame);
        var unsafeRegion = ViewportQueryRegion.SelectVisibleCandidates(
            snapshot.SpatialIndex, frame with { RenderScaling = double.NaN });

        Assert.Equal(expected.Count, missing.Count);
        Assert.Equal(expected.Count, mismatched.Count);
        Assert.Equal(expected.Count, unsafeRegion.Count);
        Assert.All(missing, entry => Assert.Contains(expected, candidate => ReferenceEquals(candidate.Item, entry.Item)));
        Assert.All(mismatched, entry => Assert.Contains(expected, candidate => ReferenceEquals(candidate.Item, entry.Item)));
        Assert.All(unsafeRegion, entry => Assert.Contains(expected, candidate => ReferenceEquals(candidate.Item, entry.Item)));
    }


    /// <summary>
    /// Measures the retained managed object graph owned by SnapshotSpatialIndex,
    /// excluding the shared source snapshot/content graph. The same pre-existing
    /// source snapshot is referenced by every measured index; the holder array is
    /// allocated before the first heap sample and is therefore common to both samples.
    /// </summary>
    private static long MeasureRetainedIndexBytesPerInstance(SceneSnapshot snapshot)
    {
        const int batchSize = 64;
        var indexes = new SnapshotSpatialIndex[batchSize * 2];

        // Warm the constructor and force unrelated short-lived allocations out first.
        _ = new SnapshotSpatialIndex(snapshot);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        for (var index = 0; index < batchSize; index++)
            indexes[index] = new SnapshotSpatialIndex(snapshot);

        var firstBatchHeap = GC.GetTotalMemory(forceFullCollection: true);

        for (var index = batchSize; index < indexes.Length; index++)
            indexes[index] = new SnapshotSpatialIndex(snapshot);

        var secondBatchHeap = GC.GetTotalMemory(forceFullCollection: true);
        // Keep all measured indexes alive through the second full collection and heap read.
        GC.KeepAlive(indexes);

        // Both samples share the same holder array and source snapshot. Their difference
        // is the retained graph for one additional batch of indexes, averaged per index.
        return (secondBatchHeap - firstBatchHeap) / batchSize;
    }

    [Fact]
    public async Task G5_PerformanceEvidence_ReportsBuildMemoryAndPublicationCosts()
    {
        foreach (var count in new[] { 0, 32, 256, 1024 })
        {
            var items = new SceneItem[count];
            for (var index = 0; index < items.Length; index++)
                items[index] = new ScenePointItem(
                    Source("point_of_interest"),
                    new ScenePoint(index * 3, index * 2),
                    BuiltinNeutralSceneStyles.PoiPoint);

            // Warm the JIT and the exact snapshot/index construction path before sampling.
            _ = ContentSnapshot(items);
            var buildMilliseconds = new double[3];
            var buildAllocatedBytes = new long[3];
            var snapshotAllocatedBytes = new long[3];
            var retainedIndexBytes = new long[3];

            for (var sample = 0; sample < 3; sample++)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                var allocationBefore = GC.GetAllocatedBytesForCurrentThread();
                var startedAt = Stopwatch.GetTimestamp();
                var snapshot = ContentSnapshot(items);
                var constructionDuration = Stopwatch.GetElapsedTime(startedAt);
                snapshotAllocatedBytes[sample] = GC.GetAllocatedBytesForCurrentThread() - allocationBefore;
                buildMilliseconds[sample] = snapshot.Diagnostics.SpatialIndexBuildDuration.TotalMilliseconds;
                buildAllocatedBytes[sample] = snapshot.Diagnostics.SpatialIndexBuildAllocatedBytes;
                Assert.Equal(count, snapshot.SpatialIndex.Count);
                retainedIndexBytes[sample] = MeasureRetainedIndexBytesPerInstance(snapshot);

                _output.WriteLine(
                    $"G5 index scene items={count}; sample={sample + 1}; " +
                    $"indexBuildMs={buildMilliseconds[sample]:F3}; " +
                    $"indexAllocatedBytes={buildAllocatedBytes[sample]}; " +
                    $"snapshotConstructionMs={constructionDuration.TotalMilliseconds:F3}; " +
                    $"snapshotConstructionAllocatedBytes={snapshotAllocatedBytes[sample]}; " +
                    $"retainedIndexBytesPerInstance={retainedIndexBytes[sample]}");
                GC.KeepAlive(snapshot);
            }

            Array.Sort(buildMilliseconds);
            Array.Sort(buildAllocatedBytes);
            Array.Sort(snapshotAllocatedBytes);
            Array.Sort(retainedIndexBytes);
            _output.WriteLine(
                $"G5 index median scene items={count}; indexBuildMs={buildMilliseconds[1]:F3}; " +
                $"indexAllocatedBytes={buildAllocatedBytes[1]}; " +
                $"snapshotAllocatedBytes={snapshotAllocatedBytes[1]}; " +
                $"retainedIndexBytesPerInstance={retainedIndexBytes[1]}");

            var publicationCount = Math.Max(1, count);
            var runtime = ContentRuntime(publicationCount);
            var binding = new MapViewportBinding(new WorkspaceViewState(), runtime: runtime);
            try
            {
                binding.OnViewportChanged(256, 192, 1);
                // Exercise the real content-preparation path through the viewport binding.
                var warmupOutcome = await binding.RequestSceneAsync(new ValidatedWorkspaceContext
                {
                    MapId = Guid.NewGuid(),
                    BranchId = null,
                    RootHistoryId = Guid.NewGuid(),
                    HistoricalTime = HistoricalTime.Epoch
                });
                Assert.Equal(PresentationRequestState.Published, warmupOutcome.Outcome.State);
                Assert.Equal(publicationCount, runtime.Publisher.Current!.SpatialIndex.Count);

                var publicationMilliseconds = new double[3];
                for (var sample = 0; sample < publicationMilliseconds.Length; sample++)
                {
                    var context = new ValidatedWorkspaceContext
                    {
                        MapId = Guid.NewGuid(),
                        BranchId = null,
                        RootHistoryId = Guid.NewGuid(),
                        HistoricalTime = HistoricalTime.Epoch
                    };
                    var publicationStarted = Stopwatch.GetTimestamp();
                    var outcome = await binding.RequestSceneAsync(context);
                    publicationMilliseconds[sample] = Stopwatch.GetElapsedTime(publicationStarted).TotalMilliseconds;
                    Assert.Equal(PresentationRequestState.Published, outcome.Outcome.State);
                    Assert.Equal(publicationCount, runtime.Publisher.Current!.SpatialIndex.Count);
                    _output.WriteLine(
                        $"G5 content publication scene items={publicationCount}; sample={sample + 1}; " +
                        $"elapsedMs={publicationMilliseconds[sample]:F3}; " +
                        $"indexBuildMs={runtime.Publisher.Current.Diagnostics.SpatialIndexBuildDuration.TotalMilliseconds:F3}; " +
                        $"nonIndexPublicationMs={(publicationMilliseconds[sample] - runtime.Publisher.Current.Diagnostics.SpatialIndexBuildDuration.TotalMilliseconds):F3}");
                }

                Array.Sort(publicationMilliseconds);
                _output.WriteLine(
                    $"G5 content publication median scene items={publicationCount}; elapsedMs={publicationMilliseconds[1]:F3}");
            }
            finally
            {
                await binding.RequestClose();
            }
        }
    }

    private static SceneItem[] CreateG5BenchmarkItems(string scenario, int count)
    {
        var items = new SceneItem[count];
        for (var index = 0; index < count; index++)
        {
            if (scenario == "spanning")
            {
                var y = index - (count / 2);
                items[index] = new SceneLineItem(
                    Source("river"),
                    new[] { new ScenePolyline(new[] { new ScenePoint(-1000, y), new ScenePoint(1000, y) }) },
                    BuiltinNeutralSceneStyles.RiverLine);
            }
            else
            {
                var x = scenario == "sparse" ? (index + 1) * 1000.0 : (index % 32) - 16.0;
                var y = scenario == "sparse" ? (index + 1) * 1000.0 : (index / 32) - 8.0;
                items[index] = new ScenePointItem(
                    Source("point_of_interest"),
                    new ScenePoint(x, y),
                    BuiltinNeutralSceneStyles.PoiPoint);
            }
        }
        return items;
    }

    [Fact]
    public void G5_RendererPerformanceEvidence_ReportsCandidatesDrawFamiliesAndRenderTime()
    {
        var scenarios = new[]
        {
            ("empty", 0),
            ("sparse", 64),
            ("dense", 512),
            ("spanning", 2048)
        };

        foreach (var (scenario, count) in scenarios)
        {
            var snapshot = ContentSnapshot(CreateG5BenchmarkItems(scenario, count));
            var frame = new ViewportFrameInput(snapshot, 256, 192, 1.0, 0, 0, 1.0, 1);
            var baseline = RenderPixels(snapshot, frame, culling: false);
            var indexed = RenderPixels(snapshot, frame, culling: true);
            Assert.Equal(baseline, indexed);

            var candidates = ViewportQueryRegion.SelectVisibleCandidates(snapshot.SpatialIndex, frame);
            var polygonCount = candidates.Count(candidate => candidate.Item is ScenePolygonItem);
            var lineCount = candidates.Count(candidate => candidate.Item is SceneLineItem);
            var pointCount = candidates.Count(candidate => candidate.Item is ScenePointItem);

            // Warm both render paths before collecting three comparable samples.
            _ = RenderPixels(snapshot, frame, culling: false);
            _ = RenderPixels(snapshot, frame, culling: true);
            var uncullledMilliseconds = new double[3];
            var indexedMilliseconds = new double[3];
            for (var sample = 0; sample < 3; sample++)
            {
                var startedAt = Stopwatch.GetTimestamp();
                _ = RenderPixels(snapshot, frame, culling: false);
                uncullledMilliseconds[sample] = Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds;

                startedAt = Stopwatch.GetTimestamp();
                _ = RenderPixels(snapshot, frame, culling: true);
                indexedMilliseconds[sample] = Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds;
            }

            Array.Sort(uncullledMilliseconds);
            Array.Sort(indexedMilliseconds);
            _output.WriteLine(
                $"G5 render scenario={scenario}; totalItems={count}; candidates={candidates.Count}; " +
                $"polygonDrawItems={polygonCount}; lineDrawItems={lineCount}; pointDrawItems={pointCount}; " +
                $"uncullledMedianMs={uncullledMilliseconds[1]:F3}; indexedMedianMs={indexedMilliseconds[1]:F3}; " +
                $"indexBuildMs={snapshot.Diagnostics.SpatialIndexBuildDuration.TotalMilliseconds:F3}; " +
                $"indexAllocatedBytes={snapshot.Diagnostics.SpatialIndexBuildAllocatedBytes}");
        }
    }

}