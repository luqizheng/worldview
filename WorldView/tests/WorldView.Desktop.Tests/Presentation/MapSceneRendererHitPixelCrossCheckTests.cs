using System;
using System.Collections.Generic;
using System.Linq;
using SkiaSharp;
using WorldView.Application.Abstractions;
using WorldView.Desktop.Rendering;
using WorldView.Domain.Time;
using WorldView.Presentation.Identity;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Scene.HitTesting;
using Xunit;

namespace WorldView.Desktop.Tests.Presentation;

/// <summary>
/// G3 P5 Renderer 像素交叉验证（V0.3 §7 像素义务；V0.1 §12.6 方法）：
/// 同一帧同时经过真实 <see cref="MapSceneRenderer"/>（Skia CPU 软件光栅）与
/// <see cref="ViewportHitTest"/>（解析模型），在区域中心（≥ 1 device px 离任何边界）
/// 采样像素并与解析分类对账；对称配对样本验证边界内外。
/// 专项义务：Skia hairline（零宽 stroke）与 N-04 半径下溢（r 收窄到 device 0.0）
/// 的 raster-only 行为记录——解析分类与光栅行为分开断言，绝不互相改写语义。
/// 另含 DevicePixel↔Presentation 镜像等价矩阵与 Oracle-4 全枚举排名对照（§12.1 Oracle 4）。
/// </summary>
public sealed class MapSceneRendererHitPixelCrossCheckTests
{
    private const int Size = 64;
    private static readonly SKColor Background = new(0xE8, 0xE9, 0xEB);
    private static readonly SKColor PointFill = new(230, 140, 50, 255);
    private static readonly SKColor StrokeColor = new(0, 90, 200, 255);
    private static readonly SKColor PolygonFill = new(10, 20, 30, 255);
    private static readonly SceneColor PointFillColor = new(230, 140, 50, 255);
    private static readonly SceneColor StrokeSceneColor = new(0, 90, 200, 255);
    private static readonly SceneColor PolygonFillColor = new(10, 20, 30, 255);

    private static readonly Guid ProjectId = new("20212223-2425-2627-2829-2a2b2c2d2e2f");
    private static readonly Guid RevisionId = new("30313233-3435-3637-3839-3a3b3c3d3e3f");
    private const string DefinitionFingerprint = "aabbccddeeff00112233445566778899aabbccddeeff00112233445566778899";

    private static SceneItemSource Source(string key) => new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), RevisionId, key);

    private static SceneSnapshot ContentSnapshot(params SceneItem[] items)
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
        return new SceneSnapshot(context, snapshotVersion: 1,
            new[] { new SceneLayer(SceneLayerIds.MapGeometry, 1, items) }, identity, initialState, spatialReference);
    }

    private static ViewportFrameInput Frame(SceneSnapshot snapshot) =>
        new(snapshot, Size, Size, 1.0, 0, 0, 1.0, 1);

    /// <summary>同一帧：渲染 + 像素采样（区域中心纪律）。</summary>
    private static SKColor PixelAt(SceneSnapshot snapshot, int x, int y)
    {
        using var surface = SKSurface.Create(new SKImageInfo(Size, Size, SKColorType.Bgra8888, SKAlphaType.Premul));
        Assert.NotNull(surface);
        new MapSceneRenderer().Draw(surface.Canvas, Frame(snapshot));
        using var pixmap = surface.PeekPixels()!;
        return pixmap.GetPixelColor(x, y);
    }

    private static bool LooksLike(SKColor pixel, SKColor target)
    {
        // AA 混合容差：每个通道向背景/目标的偏差在半个混合步长内视为命中目标色。
        return Math.Abs(pixel.Red - target.Red) <= 96
            && Math.Abs(pixel.Green - target.Green) <= 96
            && Math.Abs(pixel.Blue - target.Blue) <= 96;
    }

    private static bool LooksLikeBackground(SKColor pixel)
        => LooksLike(pixel, Background);

    // ---------- Point fill+stroke：填充/环带/足迹外的像素-解析对账 ----------

    [Fact]
    public void PointFillPlusStroke_PixelClassesMatchAnalyticRegions()
    {
        // r = 20, w = 4 ⇒ 足迹盘 22；中心 (32,32)。
        var item = new ScenePointItem(Source("point_of_interest"), new ScenePoint(0, 0),
            new SceneStyle(PointFillColor, StrokeSceneColor, 4.0, 20.0));
        var snapshot = ContentSnapshot(item);

        // 解析：d=10 → Exact/MarkerFill；像素 = fill 色。
        var query10 = ViewportHitTest.Query(Frame(snapshot), null, new ViewportLogicalPixel(32, 32 - 10));
        Assert.Equal(SceneHitClass.Exact, Assert.Single(query10.Candidates).RepresentativeEvidence.Class);
        Assert.Equal(SceneHitRegion.MarkerFill, Assert.Single(query10.Candidates).RepresentativeEvidence.Region);
        Assert.True(LooksLike(PixelAt(snapshot, 32, 22), PointFill));

        // 解析：d=21 ∈ (r, 22] → Exact/MarkerStrokeBand；像素 = stroke 色（带 [18,22] 内）。
        var query21 = ViewportHitTest.Query(Frame(snapshot), null, new ViewportLogicalPixel(32, 32 - 21));
        Assert.Equal(SceneHitRegion.MarkerStrokeBand, Assert.Single(query21.Candidates).RepresentativeEvidence.Region);
        Assert.True(LooksLike(PixelAt(snapshot, 32, 11), StrokeColor));

        // 解析：d=26 ∈ (22, 28] → Near（footprint 距 4）；像素 = 背景（Near 不是绘制区域）。
        var query26 = ViewportHitTest.Query(Frame(snapshot), null, new ViewportLogicalPixel(32, 32 - 26));
        var candidate26 = Assert.Single(query26.Candidates);
        Assert.Equal(SceneHitClass.Near, candidate26.RepresentativeEvidence.Class);
        Assert.Equal(4.0, candidate26.RepresentativeEvidence.FootprintDistanceMapUnits, 12);
        Assert.True(LooksLikeBackground(PixelAt(snapshot, 32, 6)));

        // 对称配对：足迹外 24（> 22 + AA）背景；足迹内 19 —— 环带 [18,22] → stroke 色。
        var dump = $"px(32,8)={PixelAt(snapshot, 32, 8)} px(32,13)={PixelAt(snapshot, 32, 13)} px(32,14)={PixelAt(snapshot, 32, 14)} bg={Background}";
        Assert.True(LooksLikeBackground(PixelAt(snapshot, 32, 8)), dump);
        Assert.True(LooksLike(PixelAt(snapshot, 32, 13), StrokeColor), dump);
    }

    // ---------- Point stroke-only：内盘未绘制（R2-01 的像素证明） ----------

    [Fact]
    public void PointStrokeOnly_InnerDiskUnpainted_AnalyticNearConsistent()
    {
        var item = new ScenePointItem(Source("point_of_interest"), new ScenePoint(0, 0),
            new SceneStyle(null, StrokeSceneColor, 4.0, 20.0));
        var snapshot = ContentSnapshot(item);

        // 解析：内盘点 d=14 < 内边 18 → Near（footprint 距 4 ≤ T）；像素 = 背景（内盘无绘制）。
        // （中心 d=0 的 gap = 18 > T=6 → 无候选——生产端正确；见 Report §4 的夹具勘误记录。）
        var innerDisk = ViewportHitTest.Query(Frame(snapshot), null, new ViewportLogicalPixel(32, 32 - 14));
        var innerCandidate = Assert.Single(innerDisk.Candidates);
        Assert.Equal(SceneHitClass.Near, innerCandidate.RepresentativeEvidence.Class);
        Assert.Equal(4.0, innerCandidate.RepresentativeEvidence.FootprintDistanceMapUnits, 12);
        Assert.True(LooksLikeBackground(PixelAt(snapshot, 32, 18)));

        // 环带中心 d=20 → Exact/MarkerStrokeBand；像素 = stroke。
        var band = ViewportHitTest.Query(Frame(snapshot), null, new ViewportLogicalPixel(32, 12));
        Assert.Equal(SceneHitClass.Exact, Assert.Single(band.Candidates).RepresentativeEvidence.Class);
        Assert.True(LooksLike(PixelAt(snapshot, 32, 12), StrokeColor));
    }

    // ---------- Line capsule：中心线内 / 带外像素对账 ----------

    [Fact]
    public void LineCapsule_PixelClassesMatchAnalytic()
    {
        var item = new SceneLineItem(Source("river"),
            new[] { new ScenePolyline(new[] { new ScenePoint(-30, 0), new ScenePoint(30, 0) }) },
            new SceneStyle(null, StrokeSceneColor, 6.0, 0));
        var snapshot = ContentSnapshot(item);

        // 中心线：Exact；像素 = stroke。
        var onLine = ViewportHitTest.Query(Frame(snapshot), null, new ViewportLogicalPixel(32, 32));
        Assert.Equal(SceneHitClass.Exact, Assert.Single(onLine.Candidates).RepresentativeEvidence.Class);
        Assert.True(LooksLike(PixelAt(snapshot, 32, 32), StrokeColor));

        // 带外 5px（> h=3 + AA）：Near 距 2；像素 = 背景。
        var outside = ViewportHitTest.Query(Frame(snapshot), null, new ViewportLogicalPixel(40, 27));
        var outsideCandidate = Assert.Single(outside.Candidates);
        Assert.Equal(SceneHitClass.Near, outsideCandidate.RepresentativeEvidence.Class);
        Assert.Equal(2.0, outsideCandidate.RepresentativeEvidence.FootprintDistanceMapUnits, 12);
        Assert.True(LooksLikeBackground(PixelAt(snapshot, 40, 27)));

        // 远点：无候选；像素 = 背景。
        Assert.Equal(SceneHitTestStatus.NoHit, ViewportHitTest.Query(Frame(snapshot), null, new ViewportLogicalPixel(40, 20)).Status);
        Assert.True(LooksLikeBackground(PixelAt(snapshot, 40, 20)));
    }

    // ---------- Polygon：填充/洞/足迹外对账 ----------

    [Fact]
    public void PolygonFillWithHole_PixelClassesMatchAnalytic()
    {
        var item = new ScenePolygonItem(Source("landmass"),
            new[] { new ScenePolygonRings(new[]
            {
                SquareRing(-30, 30), SquareRing(-10, 10), // 外环 + 洞（EvenOdd）
            }) },
            new SceneStyle(PolygonFillColor, null, 0, 0));
        var snapshot = ContentSnapshot(item);

        // 洞中心（世界 0,0）：parity 偶、距洞环 10 > T=6 → 无候选（洞不是 fill 命中）；像素 = 背景。
        Assert.Equal(SceneHitTestStatus.NoHit, ViewportHitTest.Query(Frame(snapshot), null, new ViewportLogicalPixel(32, 32)).Status);
        Assert.True(LooksLikeBackground(PixelAt(snapshot, 32, 32)));

        // 洞内近边（世界 8,0 → 距洞边 2 ≤ T）：Near 距 2；像素 = 背景（洞未填充，近面是 fill）。
        var holeNear = ViewportHitTest.Query(Frame(snapshot), null, new ViewportLogicalPixel(40, 32));
        var holeNearCandidate = Assert.Single(holeNear.Candidates);
        Assert.Equal(SceneHitClass.Near, holeNearCandidate.RepresentativeEvidence.Class);
        Assert.Equal(2.0, holeNearCandidate.RepresentativeEvidence.FootprintDistanceMapUnits, 12);
        Assert.True(LooksLikeBackground(PixelAt(snapshot, 40, 32)));

        // 填充带（世界 20,0）：Exact fill；像素 = polygon fill。
        var fill = ViewportHitTest.Query(Frame(snapshot), null, new ViewportLogicalPixel(52, 32));
        Assert.Equal(SceneHitClass.Exact, Assert.Single(fill.Candidates).RepresentativeEvidence.Class);
        Assert.True(LooksLike(PixelAt(snapshot, 52, 32), PolygonFill));

        // 带内（世界 25,0）：Exact fill；像素 = fill。
        Assert.Equal(SceneHitClass.Exact, Assert.Single(
            ViewportHitTest.Query(Frame(snapshot), null, new ViewportLogicalPixel(57, 32)).Candidates).RepresentativeEvidence.Class);
        Assert.True(LooksLike(PixelAt(snapshot, 57, 32), PolygonFill));

        // 足迹外（世界 −32,0 → 屏幕 0…取 (2,32) → 世界 −30 边界内側）；改用世界 −29 → 屏幕 3。
        var insideEdge = ViewportHitTest.Query(Frame(snapshot), null, new ViewportLogicalPixel(3, 32));
        Assert.Equal(SceneHitClass.Exact, Assert.Single(insideEdge.Candidates).RepresentativeEvidence.Class);
        Assert.True(LooksLike(PixelAt(snapshot, 3, 32), PolygonFill));
    }

    private static SceneRing SquareRing(double min, double max) => new(new[]
    {
        new ScenePoint(min, min), new ScenePoint(max, min), new ScenePoint(max, max), new ScenePoint(min, max),
    });

    // ---------- Visual Stack：Point > Line > Polygon（同一像素 + 同一排序结果） ----------

    [Fact]
    public void VisualStack_TopmostPaintWinsPixelAndRanking()
    {
        var polygon = new ScenePolygonItem(Source("landmass"),
            new[] { new ScenePolygonRings(new[] { SquareRing(-30, 30) }) },
            new SceneStyle(PolygonFillColor, null, 0, 0));
        var line = new SceneLineItem(Source("river"),
            new[] { new ScenePolyline(new[] { new ScenePoint(-30, 0), new ScenePoint(30, 0) }) },
            new SceneStyle(null, StrokeSceneColor, 6.0, 0));
        var point = new ScenePointItem(Source("point_of_interest"), new ScenePoint(0, 0),
            new SceneStyle(PointFillColor, (SceneColor?)null, 0, 8.0));
        var snapshot = ContentSnapshot(polygon, line, point);

        // 同一帧：像素 = 顶项（point fill）色；解析排序 = Point > Line > Polygon。
        Assert.True(LooksLike(PixelAt(snapshot, 32, 32), PointFill));
        var result = ViewportHitTest.Query(Frame(snapshot), null, new ViewportLogicalPixel(32, 32));
        Assert.Equal(3, result.Candidates.Count);
        Assert.Same(point, result.Candidates[0].Item);
        Assert.Same(line, result.Candidates[1].Item);
        Assert.Same(polygon, result.Candidates[2].Item);
        Assert.Equal(new[] { 1, 2, 3 }, result.Candidates.Select(static c => c.Rank));
    }

    // ---------- 三级嵌套（P3）：fill / 洞背景 / fill 的像素-奇偶对账 ----------

    [Fact]
    public void ThreeLevelNest_FillHoleFill_ParitiesMatchPixels()
    {
        // 外 [−30,30]、洞 [−15,15]、岛 [−6,6]：深度 1/2/3 → fill/背景/fill。
        var item = new ScenePolygonItem(Source("landmass"),
            new[] { new ScenePolygonRings(new[] { SquareRing(-30, 30), SquareRing(-15, 15), SquareRing(-6, 6) }) },
            new SceneStyle(PolygonFillColor, (SceneColor?)null, 0, 0));
        var snapshot = ContentSnapshot(item);

        // 深度1（世界 −25,0 → 屏幕 7,32）：Exact fill；像素 = fill。
        var depth1 = ViewportHitTest.Query(Frame(snapshot), null, new ViewportLogicalPixel(7, 32));
        Assert.Equal(SceneHitClass.Exact, Assert.Single(depth1.Candidates).RepresentativeEvidence.Class);
        Assert.True(LooksLike(PixelAt(snapshot, 7, 32), PolygonFill));

        // 深度2 洞（世界 −12,0 → 屏幕 20,32）：Near（距洞环 3 ≤ 6）；像素 = 背景。
        var depth2 = ViewportHitTest.Query(Frame(snapshot), null, new ViewportLogicalPixel(20, 32));
        Assert.Equal(SceneHitClass.Near, Assert.Single(depth2.Candidates).RepresentativeEvidence.Class);
        Assert.True(LooksLikeBackground(PixelAt(snapshot, 20, 32)));

        // 深度3 岛（世界 0,0 → 屏幕 32,32）：Exact fill；像素 = fill。
        var depth3 = ViewportHitTest.Query(Frame(snapshot), null, new ViewportLogicalPixel(32, 32));
        Assert.Equal(SceneHitClass.Exact, Assert.Single(depth3.Candidates).RepresentativeEvidence.Class);
        Assert.True(LooksLike(PixelAt(snapshot, 32, 32), PolygonFill));
    }

    // ---------- Polygon 边界 stroke 带（P6/P12）：带内像素 = stroke 色，fill 与 stroke 独立 ----------

    [Fact]
    public void PolygonBoundaryStrokeBand_PixelMatchesStrokeNotFill()
    {
        // 外 [−30,30] + 洞 [−15,15]，fill+stroke（w=4，带 ±2）：洞内近边点落在边界 stroke 带上。
        var item = new ScenePolygonItem(Source("landmass"),
            new[] { new ScenePolygonRings(new[] { SquareRing(-30, 30), SquareRing(-15, 15) }) },
            new SceneStyle(PolygonFillColor, (SceneColor?)StrokeSceneColor, 4.0, 0));
        var snapshot = ContentSnapshot(item);

        // 洞内带中心（世界 −14,0 → 屏幕 18,32）：距洞边 1 ≤ h=2 → Exact/边界 stroke band；像素 = stroke。
        var inBand = ViewportHitTest.Query(Frame(snapshot), null, new ViewportLogicalPixel(18, 32));
        var inBandCandidate = Assert.Single(inBand.Candidates);
        Assert.Equal(SceneHitClass.Exact, inBandCandidate.RepresentativeEvidence.Class);
        Assert.Equal(SceneHitRegion.PolygonBoundaryStrokeBand, inBandCandidate.RepresentativeEvidence.Region);
        Assert.True(LooksLike(PixelAt(snapshot, 18, 32), StrokeColor));

        // 洞深处（世界 −12,0 → 屏幕 20,32）：距洞边 3 > h，Near 距 1；像素 = 背景（洞未填充）。
        var holeDeep = ViewportHitTest.Query(Frame(snapshot), null, new ViewportLogicalPixel(20, 32));
        var holeDeepCandidate = Assert.Single(holeDeep.Candidates);
        Assert.Equal(SceneHitClass.Near, holeDeepCandidate.RepresentativeEvidence.Class);
        Assert.True(LooksLikeBackground(PixelAt(snapshot, 20, 32)));
    }

    // ---------- Line 端帽圆盘（L4）：端点外侧帽内像素 = stroke 色 ----------

    [Fact]
    public void LineCapDisc_EndpointBeyondPixelMatchesAnalytic()
    {
        // 段 (−30,0)→(26,0)（w=6，帽半径 3）：端点 (26,0) → 屏幕 (58,32)；帽外伸至 59。
        var item = new SceneLineItem(Source("river"),
            new[] { new ScenePolyline(new[] { new ScenePoint(-30, 0), new ScenePoint(26, 0) }) },
            new SceneStyle(null, (SceneColor?)StrokeSceneColor, 6.0, 0));
        var snapshot = ContentSnapshot(item);

        // 帽内（世界 28,0 → 屏幕 60,32）：距端点 2 ≤ h=3 → Exact；像素 = stroke。
        var capInside = ViewportHitTest.Query(Frame(snapshot), null, new ViewportLogicalPixel(60, 32));
        Assert.Equal(SceneHitClass.Exact, Assert.Single(capInside.Candidates).RepresentativeEvidence.Class);
        Assert.True(LooksLike(PixelAt(snapshot, 60, 32), StrokeColor));

        // 帽外（世界 31,0 → 屏幕 63,32）：距端点 5 ∈ (3, 9] → Near 距 2；像素 = 背景。
        var capOutside = ViewportHitTest.Query(Frame(snapshot), null, new ViewportLogicalPixel(63, 32));
        var capOutsideCandidate = Assert.Single(capOutside.Candidates);
        Assert.Equal(SceneHitClass.Near, capOutsideCandidate.RepresentativeEvidence.Class);
        Assert.Equal(2.0, capOutsideCandidate.RepresentativeEvidence.FootprintDistanceMapUnits, 12);
        Assert.True(LooksLikeBackground(PixelAt(snapshot, 63, 32)));
    }

    // ---------- hairline（零宽 stroke）：解析带模型与 Skia 光栅的分离钉扎 ----------

    [Fact]
    public void HairlineStroke_RasterIsOnePixelRing_AnalyticBandModelSeparate()
    {
        // w = 1e-46 @ zoom 1：设备宽度收窄为 0f ⇒ Skia hairline；解析模型带 [r−0.5, r+0.5]。
        var item = new ScenePointItem(Source("point_of_interest"), new ScenePoint(0, 0),
            new SceneStyle(null, StrokeSceneColor, 1e-46, 20.0));
        var snapshot = ContentSnapshot(item);

        // 解析：d=20 → Exact（hairline 带内）；d=16 / d=24 → Near（gap 3.5 ≤ 6）。
        var onRing = ViewportHitTest.Query(Frame(snapshot), null, new ViewportLogicalPixel(32, 12));
        Assert.Equal(SceneHitClass.Exact, Assert.Single(onRing.Candidates).RepresentativeEvidence.Class);
        Assert.Equal(SceneHitClass.Near, Assert.Single(
            ViewportHitTest.Query(Frame(snapshot), null, new ViewportLogicalPixel(32, 16)).Candidates).RepresentativeEvidence.Class);

        // 光栅：半径 20 处有笔迹（非背景）；半径 16/24（≥ 2px 离 hairline）为背景。
        Assert.False(LooksLikeBackground(PixelAt(snapshot, 32, 12)));
        Assert.True(LooksLikeBackground(PixelAt(snapshot, 32, 16)));
        Assert.True(LooksLikeBackground(PixelAt(snapshot, 32, 8)));
    }

    // ---------- N-04：正 map 半径收窄到 device 0.0（解析 Exact 与 raster-only 行为分开记录） ----------

    [Fact]
    public void RadiusUnderflowToZeroDevice_AnalyticExact_RasterRecorded()
    {
        // r = 1e-50 @ zoom 1：TryFromMapLength 合法接受收窄后的 0f（渲染器照常执行 DrawCircle）。
        var item = new ScenePointItem(Source("point_of_interest"), new ScenePoint(0, 0),
            new SceneStyle(PointFillColor, null, 0, 1e-50));
        var snapshot = ContentSnapshot(item);

        // 解析（map 语义）：中心 d = 0 ≤ r（闭区间）→ Exact；绝不因 Skia 光栅行为改写。
        var result = ViewportHitTest.Query(Frame(snapshot), null, new ViewportLogicalPixel(32, 32));
        Assert.Equal(SceneHitClass.Exact, Assert.Single(result.Candidates).RepresentativeEvidence.Class);

        // 光栅（raster-only 记录）：Skia 零半径 fill 圆不产生覆盖 → 中心像素 = 背景。
        // 本断言钉住 Skia 行为本身；解析分类保持独立（义务：不静默重定义 map 语义）。
        Assert.True(LooksLikeBackground(PixelAt(snapshot, 32, 32)));
    }

    // ---------- DevicePixel↔镜像等价矩阵 ----------

    public static IEnumerable<object[]> DeviceLengthMatrix()
    {
        foreach (var length in new[] { 0.0, 1e-320, 1e-10, 0.5, 4.0, 1e10, 1e38, 1e50, double.MaxValue })
            foreach (var zoom in new[] { 5e-324, 1e-40, 1e-6, 1.0, 1e6, 1e40, 1e300 })
                foreach (var scaling in new[] { 1.0, 1.5, 2.0, 4.0 })
                    yield return new object[] { length, zoom, scaling };
    }

    [Theory]
    [MemberData(nameof(DeviceLengthMatrix))]
    public void DevicePixelMirror_MatchesRendererImplementation(double mapLength, double zoom, double scaling)
    {
        var mirrorSuccess = SceneHitGeometry.TryConvertDeviceLength(mapLength, zoom, scaling, out var mirrorValue);
        var rendererSuccess = DevicePixel.TryFromMapLength(mapLength, zoom, scaling, out var rendererValue);
        Assert.Equal(rendererSuccess, mirrorSuccess);
        if (rendererSuccess)
            Assert.Equal(rendererValue, mirrorValue);
    }

    // ---------- Oracle 4：全枚举排名对照（忽略 broad phase；独立比较器） ----------

    [Fact]
    public void Oracle4_FullEnumerationRanking_MatchesViewportHitTestResult()
    {
        var random = new Random(2026121607);
        for (var sceneIndex = 0; sceneIndex < 40; sceneIndex++)
        {
            var items = new List<SceneItem>();
            var described = new List<(SceneContentItem Item, string Kind)>();
            void AddRange(double cx, double cy, bool fill, bool stroke)
            {
                if (random.Next(2) == 0)
                {
                    if (!fill && !stroke)
                        fill = true; // polygon 构造器要求至少一种 paint
                    var polygon = new ScenePolygonItem(Source("landmass"),
                        new[] { new ScenePolygonRings(new[] { SquareRing(cx - 12, cx + 12) }) },
                        new SceneStyle(fill ? (SceneColor?)PolygonFillColor : null, stroke ? (SceneColor?)StrokeSceneColor : null, stroke ? 2.0 : 0, 0));
                    items.Add(polygon);
                    described.Add((polygon, "polygon"));
                }
                if (random.Next(2) == 0)
                {
                    var line = new SceneLineItem(Source("river"),
                        new[] { new ScenePolyline(new[] { new ScenePoint(cx - 15, cy), new ScenePoint(cx + 15, cy) }) },
                        new SceneStyle(null, StrokeSceneColor, 2.0, 0));
                    items.Add(line);
                    described.Add((line, "line"));
                }
                if (random.Next(3) != 0)
                {
                    var point = new ScenePointItem(Source("point_of_interest"), new ScenePoint(cx, cy),
                        new SceneStyle(PointFillColor, stroke ? (SceneColor?)StrokeSceneColor : null, stroke ? 2.0 : 0, 6.0));
                    items.Add(point);
                    described.Add((point, "point"));
                }
            }
            AddRange(0, 0, random.Next(2) == 0, random.Next(2) == 0);
            AddRange(10, -8, random.Next(2) == 0, random.Next(2) == 0);
            if (described.Count < 2)
                AddRange(-8, 8, fill: true, stroke: false);

            var snapshot = ContentSnapshot(items.ToArray());
            var pointer = new ViewportLogicalPixel(32 + random.Next(-6, 7), 32 + random.Next(-6, 7));
            var result = ViewportHitTest.Query(Frame(snapshot), null, pointer);
            if (result.Status == SceneHitTestStatus.Indeterminate)
                continue; // 数值防护触发（正常路径之外；随机场景不构造该情形）

            // Oracle：忽略 broad phase，枚举全部合格项，独立分类 + 独立排序。
            var world = result.QueryWorldPosition!.Value;
            var expected = new List<(string ItemId, SceneHitClass Class, int ElementIndex)>();
            foreach (var (item, kind) in described)
            {
                var evaluation = OracleClassify(item, kind, world, toleranceMapUnits: 6.0);
                if (evaluation is not null)
                    expected.Add((item.ItemId, evaluation.Value.Class, evaluation.Value.ElementIndex));
            }
            // 独立比较器（§3 键序）：Exact 先于 Near → 家族 → 绘制序逆序 → 距离 → ItemId。
            var distanceByItemId = new Dictionary<string, double>();
            foreach (var (item, kind) in described)
            {
                var classified = OracleClassify(item, kind, world, 6.0);
                if (classified is not null)
                    distanceByItemId[item.ItemId] = OracleFootprint(item, kind, world);
            }
            expected.Sort((left, right) =>
            {
                var classRank = (left.Class == SceneHitClass.Exact ? 0 : 1) - (right.Class == SceneHitClass.Exact ? 0 : 1);
                if (classRank != 0) return classRank;
                var leftItem = described.First(d => d.Item.ItemId == left.ItemId).Item;
                var rightItem = described.First(d => d.Item.ItemId == right.ItemId).Item;
                var family = FamilyRank(leftItem) - FamilyRank(rightItem);
                if (family != 0) return family;
                // 绘制序逆序：left 先 ⟺ left 绘制序更晚（键更大）⇒ 比较 right − left。
                var index = CollectionIndex(snapshot, rightItem) - CollectionIndex(snapshot, leftItem);
                if (index != 0) return index;
                var distance = distanceByItemId[left.ItemId].CompareTo(distanceByItemId[right.ItemId]);
                if (distance != 0) return distance;
                return string.CompareOrdinal(left.ItemId, right.ItemId);
            });

            Assert.True(expected.Count == result.Candidates.Count,
                $"scene {sceneIndex}: oracle {expected.Count} candidates vs production {result.Candidates.Count}");
            for (var i = 0; i < expected.Count; i++)
            {
                Assert.True(expected[i].ItemId == result.Candidates[i].ItemId,
                    $"scene {sceneIndex} rank {i + 1}: oracleId={expected[i].ItemId} prodId={result.Candidates[i].ItemId} oracleIdx={CollectionIndex(snapshot, described.First(d => d.Item.ItemId == expected[i].ItemId).Item)} prodIdx={CollectionIndex(snapshot, result.Candidates[i].Item)} fp_o={OracleFootprint(described.First(d => d.Item.ItemId == expected[i].ItemId).Item, described.First(d => d.Item.ItemId == expected[i].ItemId).Kind, world)} fp_p={result.Candidates[i].RepresentativeEvidence.FootprintDistanceMapUnits}");
                Assert.True(expected[i].Class == result.Candidates[i].RepresentativeEvidence.Class,
                    $"scene {sceneIndex} rank {i + 1}: class mismatch");
            }
        }
    }

    private static (SceneHitClass Class, int ElementIndex)? OracleClassify(SceneContentItem item, string kind, ScenePoint p, double toleranceMapUnits)
    {
        switch (kind)
        {
            case "point":
            {
                var r = 6.0;
                var dx = p.X - ((ScenePointItem)item).Position.X;
                var dy = p.Y - ((ScenePointItem)item).Position.Y;
                var d = Math.Sqrt(dx * dx + dy * dy);
                var h = ((ScenePointItem)item).Style.StrokeColor is not null ? 1.0 : 0.0;
                var stroked = h > 0;
                var filled = ((ScenePointItem)item).Style.FillColor is not null;
                if (stroked)
                {
                    var outer = r + h;
                    if (filled)
                    {
                        if (d <= outer) return (SceneHitClass.Exact, -1);
                        if (d <= outer + toleranceMapUnits) return (SceneHitClass.Near, -1);
                        return null;
                    }
                    var inner = Math.Max(0, r - h);
                    if (d >= inner && d <= outer) return (SceneHitClass.Exact, -1);
                    var gap = d < inner ? inner - d : d - outer;
                    if (gap <= toleranceMapUnits) return (SceneHitClass.Near, -1);
                    return null;
                }
                if (d <= r) return (SceneHitClass.Exact, -1);
                if (d <= r + toleranceMapUnits) return (SceneHitClass.Near, -1);
                return null;
            }
            case "line":
            {
                const double h = 1.0;
                var vertices = ((SceneLineItem)item).Parts[0].Vertices;
                var min = double.MaxValue;
                for (var i = 0; i + 1 < vertices.Count; i++)
                    min = Math.Min(min, ClosedDistance(p, vertices[i], vertices[i + 1]));
                if (min <= h) return (SceneHitClass.Exact, 0);
                if (min <= h + toleranceMapUnits) return (SceneHitClass.Near, 0);
                return null;
            }
            default: // polygon
            {
                var rings = ((ScenePolygonItem)item).Polygons[0].Rings
                    .Select(r => (IReadOnlyList<ScenePoint>)r.Vertices).ToList();
                var stroked = ((ScenePolygonItem)item).Style.StrokeColor is not null;
                var filled = ((ScenePolygonItem)item).Style.FillColor is not null;
                const double h = 1.0;
                var ringDistance = double.MaxValue;
                foreach (var ring in rings)
                    for (var i = 0; i < ring.Count; i++)
                        ringDistance = Math.Min(ringDistance, ClosedDistance(p, ring[i], ring[(i + 1) % ring.Count]));
                if (filled && SceneHitOraclesFromDesktop.EvenOddContains(rings, p)) return (SceneHitClass.Exact, 0);
                if (stroked && ringDistance <= h) return (SceneHitClass.Exact, 0);
                var footprint = stroked ? Math.Max(0, ringDistance - h) : ringDistance;
                if (footprint > 0 && footprint <= toleranceMapUnits) return (SceneHitClass.Near, 0);
                return null;
            }
        }
    }

    /// <summary>Oracle footprint 距离（Near 排序键；Exact 恒 0）。</summary>
    private static double OracleFootprint(SceneContentItem item, string kind, ScenePoint p)
    {
        var classified = OracleClassify(item, kind, p, 6.0);
        if (classified is null || classified.Value.Class == SceneHitClass.Exact)
            return 0.0;
        switch (kind)
        {
            case "point":
            {
                var pointItem = (ScenePointItem)item;
                var dx = p.X - pointItem.Position.X;
                var dy = p.Y - pointItem.Position.Y;
                var d = Math.Sqrt(dx * dx + dy * dy);
                var stroked = pointItem.Style.StrokeColor is not null;
                var h = stroked ? 1.0 : 0.0;
                var filled = pointItem.Style.FillColor is not null;
                if (stroked && !filled)
                {
                    var inner = Math.Max(0, 6.0 - h);
                    return d < inner ? inner - d : d - (6.0 + h);
                }
                return d - (stroked ? 6.0 + h : 6.0);
            }
            case "line":
            {
                var vertices = ((SceneLineItem)item).Parts[0].Vertices;
                var min = double.MaxValue;
                for (var i = 0; i + 1 < vertices.Count; i++)
                    min = Math.Min(min, ClosedDistance(p, vertices[i], vertices[i + 1]));
                return min - 1.0;
            }
            default:
            {
                var polygonItem = (ScenePolygonItem)item;
                var stroked = polygonItem.Style.StrokeColor is not null;
                var ringDistance = double.MaxValue;
                foreach (var ring in polygonItem.Polygons[0].Rings)
                    for (var i = 0; i < ring.Vertices.Count; i++)
                        ringDistance = Math.Min(ringDistance,
                            ClosedDistance(p, ring.Vertices[i], ring.Vertices[(i + 1) % ring.Vertices.Count]));
                return stroked ? Math.Max(0, ringDistance - 1.0) : ringDistance;
            }
        }
    }

    private static double ClosedDistance(ScenePoint p, ScenePoint a, ScenePoint b)
    {
        var abx = b.X - a.X;
        var aby = b.Y - a.Y;
        var lengthSquared = abx * abx + aby * aby;
        if (lengthSquared == 0)
        {
            var dx0 = p.X - a.X;
            var dy0 = p.Y - a.Y;
            return Math.Sqrt(dx0 * dx0 + dy0 * dy0);
        }
        var t = Math.Clamp(((p.X - a.X) * abx + (p.Y - a.Y) * aby) / lengthSquared, 0.0, 1.0);
        var ex = p.X - (a.X + t * abx);
        var ey = p.Y - (a.Y + t * aby);
        return Math.Sqrt(ex * ex + ey * ey);
    }

    /// <summary>测试侧 EvenOdd（与 P1 Oracle 相同约定的本文件副本——测试程序集间不共享代码）。</summary>
    private static class SceneHitOraclesFromDesktop
    {
        public static bool EvenOddContains(List<IReadOnlyList<ScenePoint>> rings, ScenePoint p)
        {
            var crossings = 0;
            foreach (var ring in rings)
            {
                for (var i = 0; i < ring.Count; i++)
                {
                    var a = ring[i];
                    var b = ring[(i + 1) % ring.Count];
                    var ay = a.Y;
                    var by = b.Y;
                    var lower = Math.Min(ay, by);
                    var upper = Math.Max(ay, by);
                    if (!(lower <= p.Y && p.Y < upper))
                        continue;
                    var t = (p.Y - ay) / (by - ay); // lower 含等 ⇒ by ≠ ay
                    var xStar = a.X + t * (b.X - a.X);
                    if (p.X < xStar)
                        crossings++;
                }
            }
            return (crossings & 1) == 1;
        }
    }

    private static int FamilyRank(SceneContentItem item) => item switch
    {
        ScenePointItem => 0,
        SceneLineItem => 1,
        _ => 2,
    };

    private static int CollectionIndex(SceneSnapshot snapshot, SceneContentItem item)
    {
        var paintSequence = 0;
        foreach (var layer in snapshot.Layers
            .Where(static l => string.Equals(l.LayerId, SceneLayerIds.MapGeometry, StringComparison.Ordinal))
            .OrderBy(static l => l.Order))
        {
            for (var i = 0; i < layer.Items.Count; i++)
                if (ReferenceEquals(layer.Items[i], item))
                    return paintSequence * 1000 + i;
            paintSequence++;
        }
        throw new InvalidOperationException();
    }
}
