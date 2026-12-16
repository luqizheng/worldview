using System;
using System.Collections.Generic;
using System.Linq;
using WorldView.Application.Abstractions;
using WorldView.Application.Sessions;
using WorldView.Desktop.Rendering;
using WorldView.Domain.Time;
using WorldView.Presentation.Identity;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Scene.HitTesting;
using Xunit;

namespace WorldView.Desktop.Tests.Rendering;

/// <summary>
/// G3 P4 帧绑定编排测试：帧守卫、指针/容差换算（D-1/D-3）、§10.1 窗口守卫（N5/N8）、
/// N4/N6/N7 数值向量、broad phase 身份契约与 G2 FIX-01 fail-open、候选完备性
/// （N-01/N-02 beyond-Domain-A 夹具）、身份回声与捕获点语义。
/// </summary>
public sealed class ViewportHitTestFrameTests
{
    private static readonly Guid ProjectId = new("20212223-2425-2627-2829-2a2b2c2d2e2f");
    private static readonly Guid RevisionId = new("30313233-3435-3637-3839-3a3b3c3d3e3f");
    private const string DefinitionFingerprint = "aabbccddeeff00112233445566778899aabbccddeeff00112233445566778899";

    // ---------- 快照/夹具 ----------

    private static SceneSnapshot ContentSnapshot(params SceneItem[] items) => ContentSnapshotLayers(new SceneLayer(SceneLayerIds.MapGeometry, 1, items));

    private static SceneSnapshot ContentSnapshotLayers(params SceneLayer[] layers)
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
        return new SceneSnapshot(context, snapshotVersion: 1, layers, identity, initialState, spatialReference);
    }

    /// <summary>同 SCID、不同对象引用的第二份快照（fail-open 身份夹具）。</summary>
    private static (SceneSnapshot First, SceneSnapshot Second) SameIdentityDifferentInstances(SceneItem[] items)
    {
        var mapId = Guid.NewGuid();
        var rootHistoryId = Guid.NewGuid(); // 两个实例共享全部上下文输入 ⇒ 同 SCID
        var initialState = MapInitialStateContentIdentity.FromAuthoritativeRead(ProjectId, mapId, RevisionId);
        var spatialReference = SpatialReferenceDefinitionIdentity.FromValidatedDefinition(
            ProjectId, "test.spatial-reference/v2", 2, DefinitionFingerprint);

        SceneSnapshot Build()
        {
            var context = PresentationContextFactory.ForContentProjection(
                PresentationContextFactory.FromValidatedWorkspace(
                    new ValidatedWorkspaceContext
                    {
                        MapId = mapId,
                        BranchId = null,
                        RootHistoryId = rootHistoryId,
                        HistoricalTime = HistoricalTime.Epoch,
                    },
                    viewportGeneration: 1));
            var identity = SceneContentIdentity.Compute(context, initialState, spatialReference);
            return new SceneSnapshot(context, snapshotVersion: 1,
                new[] { new SceneLayer(SceneLayerIds.MapGeometry, 1, items) }, identity, initialState, spatialReference);
        }
        return (Build(), Build());
    }

    private static ScenePointItem PointItem(double x, double y, double radius = 1.0)
        => new(
            new SceneItemSource(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), RevisionId, "point_of_interest"),
            new ScenePoint(x, y),
            new SceneStyle(new SceneColor(200, 10, 10, 255), null, 0, radius));

    private static ScenePolygonItem FillPolygon(params ScenePoint[] vertices)
        => new(
            new SceneItemSource(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), RevisionId, "landmass"),
            new[] { new ScenePolygonRings(new[] { new SceneRing(vertices) }) },
            new SceneStyle(new SceneColor(10, 20, 30, 255), null, 0, 0));

    private static ViewportFrameInput Frame(SceneSnapshot? snapshot,
        double width = 800, double height = 800, double scaling = 1.0,
        double cameraX = 0, double cameraY = 0, double zoom = 1.0, long generation = 1,
        ViewportDemoScene? demoScene = null)
        => new(snapshot, width, height, scaling, cameraX, cameraY, zoom, generation, demoScene);

    private static ViewportLogicalPixel Center(int offset = 0) => new(400 + offset, 400 + offset);

    // ---------- 全链路命中 + 身份回声 ----------

    [Fact]
    public void Query_PointAtCameraCenter_ExactWithFullIdentityEcho()
    {
        var snapshot = ContentSnapshot(PointItem(0, 0));
        var result = ViewportHitTest.Query(Frame(snapshot), null, Center());

        Assert.Equal(SceneHitTestStatus.Candidates, result.Status);
        Assert.Null(result.IndeterminateReason);
        Assert.Same(snapshot, result.Snapshot); // 精确引用回声（V0.1 §4.4 规则 1）
        Assert.Equal(snapshot.ContentIdentity, result.ContentIdentity);
        Assert.Equal(1, result.ViewportGeneration);
        Assert.Equal(400, result.QueryScreenPosition.X);
        Assert.Equal(0, result.QueryWorldPosition!.Value.X);
        Assert.Equal(0, result.QueryWorldPosition.Value.Y);
        Assert.Equal(6.0, result.ToleranceLogicalPixels);
        Assert.Equal(6.0, result.ToleranceMapUnits!.Value, 12); // T_px / zoom = 6
        Assert.Equal(1.0, result.Zoom);
        var candidate = Assert.Single(result.Candidates);
        Assert.Equal(1, candidate.Rank);
        Assert.Equal(SceneHitClass.Exact, candidate.RepresentativeEvidence.Class);
        Assert.Equal(-1, candidate.RepresentativeEvidence.GeometryElementIndex);
    }

    [Fact]
    public void Query_ToleranceIsLogicalPixelBased_ZoomAndScalingStable()
    {
        // 同一 marker（r = 1）与同一世界偏移 1.6：zoom 1 / 2 / RS 1 / 2 的分类与距离一致——
        // 容差只以逻辑像素表达（D-1：绝不乘 RenderScaling）。
        var snapshot = ContentSnapshot(PointItem(0, 0, radius: 1.0));
        var zoomOne = ViewportHitTest.Query(Frame(snapshot, zoom: 1.0), null, new ViewportLogicalPixel(401.6, 400));
        var zoomTwo = ViewportHitTest.Query(Frame(snapshot, zoom: 2.0), null, new ViewportLogicalPixel(403.2, 400));
        var scaled = ViewportHitTest.Query(Frame(snapshot, zoom: 2.0, scaling: 2.0), null, new ViewportLogicalPixel(403.2, 400));

        foreach (var result in new[] { zoomOne, zoomTwo, scaled })
        {
            Assert.Equal(SceneHitTestStatus.Candidates, result.Status);
            var candidate = Assert.Single(result.Candidates);
            Assert.Equal(SceneHitClass.Near, candidate.RepresentativeEvidence.Class);
            Assert.Equal(0.6, candidate.RepresentativeEvidence.FootprintDistanceMapUnits, 12);
        }
        Assert.Equal(6.0, zoomOne.ToleranceMapUnits!.Value, 12);
        Assert.Equal(3.0, zoomTwo.ToleranceMapUnits!.Value, 12); // T_map = 6/zoom；缩放稳定 // T_map = 6/zoom；缩放稳定
        Assert.Equal(3.0, scaled.ToleranceMapUnits!.Value, 12);  // RS 不参与  // RS 不参与
    }

    // ---------- 帧守卫 / 查询契约 ----------

    [Fact]
    public void Query_InvalidFrameFields_AreIndeterminate()
    {
        var snapshot = ContentSnapshot(PointItem(0, 0));
        foreach (var frame in new[]
        {
            Frame(snapshot, width: 0),
            Frame(snapshot, height: -5),
            Frame(snapshot, zoom: 0),
            Frame(snapshot, zoom: double.NaN),
        })
        {
            var result = ViewportHitTest.Query(frame, null, Center());
            Assert.Equal(SceneHitTestStatus.Indeterminate, result.Status);
            Assert.Equal(SceneHitIndeterminateReason.InvalidFrameFields, result.IndeterminateReason);
            Assert.Empty(result.Candidates);
        }
    }

    [Fact]
    public void Query_DemoFrame_IsIndeterminate()
    {
        var snapshot = ContentSnapshot(PointItem(0, 0));
        var frame = Frame(snapshot, demoScene: ViewportDemoScene.Create());
        var result = ViewportHitTest.Query(frame, null, Center());
        Assert.Equal(SceneHitTestStatus.Indeterminate, result.Status);
        Assert.Equal(SceneHitIndeterminateReason.InvalidFrameFields, result.IndeterminateReason);
        Assert.Contains("Demo", result.Failures.Single().Detail);
    }

    [Fact]
    public void Query_InvalidPointerOrTolerance_ThrowsArgumentException()
    {
        var frame = Frame(ContentSnapshot(PointItem(0, 0)));
        Assert.Throws<ArgumentException>(() => ViewportHitTest.Query(frame, null, new ViewportLogicalPixel(double.NaN, 0)));
        Assert.Throws<ArgumentException>(() => ViewportHitTest.Query(frame, null, Center(), -1));
        Assert.Throws<ArgumentException>(() => ViewportHitTest.Query(frame, null, Center(), double.PositiveInfinity));
    }

    [Fact]
    public void Query_NullSnapshot_EmptyStateIsLegalNoHit()
    {
        var result = ViewportHitTest.Query(Frame(null), null, Center());
        Assert.Equal(SceneHitTestStatus.NoHit, result.Status);
        Assert.Null(result.Snapshot);
        Assert.Equal(default, result.ContentIdentity);
        Assert.Empty(result.Candidates);
        Assert.Empty(result.Failures);
    }

    // ---------- N4：T_map 下溢 0（合法 exact-only 查询；设计文本算术勘误见实现报告） ----------

    [Fact]
    public void N4_ToleranceUnderflow_LegalExactOnlyQuery()
    {
        var snapshot = ContentSnapshot(PointItem(0, 0, radius: 1.25));
        var frame = Frame(snapshot, zoom: 1e20);
        var tolerance = 1e-320; // T_map = 1e-340 → 下溢 0

        // 字面输入 P_world = (1e-10, 0)：d = 1e-10 ≤ r = 1.25 ⇒ Exact（闭区间）。
        var inside = ViewportHitTest.Query(frame, null, new ViewportLogicalPixel(400 + 1e-10 * 1e20, 400), tolerance);
        Assert.Equal(SceneHitTestStatus.Candidates, inside.Status);
        Assert.Equal(SceneHitClass.Exact, Assert.Single(inside.Candidates).RepresentativeEvidence.Class);

        // 设计意图（NoHit 语义）由远点探针保留：d >> r 且 T_map = 0 ⇒ 无候选。
        var far = ViewportHitTest.Query(frame, null, new ViewportLogicalPixel(400 + 1e10 * 1e20, 400), tolerance);
        Assert.Equal(SceneHitTestStatus.NoHit, far.Status);
        Assert.Equal(0, far.ToleranceMapUnits);
    }

    // ---------- N5/N8：§10.1 可变换世界窗口守卫 ----------

    [Fact]
    public void N5_EscapingRenderBounds_IndeterminateRendererTransformFailure_NamesFirstOffender()
    {
        var itemA = PointItem(0, 0);
        var itemB = PointItem(1e9, 0);
        var snapshot = ContentSnapshot(itemA, itemB);
        var frame = Frame(snapshot, zoom: 1e300);
        // 指针在中心（P_world = (0,0)，无自身问题）——B 的 RenderBounds 逃逸 ±9e7 窗口。
        var result = ViewportHitTest.Query(frame, null, Center());
        Assert.Equal(SceneHitTestStatus.Indeterminate, result.Status);
        Assert.Equal(SceneHitIndeterminateReason.RendererTransformFailure, result.IndeterminateReason);
        var failure = Assert.Single(result.Failures);
        Assert.Equal(itemB.ItemId, failure.ItemId);
        Assert.Empty(result.Candidates); // A 的事实绝不作为部分结果返回（§4.3 规则 2）
    }

    [Fact]
    public void N8_WindowGuardIsFrameLevel_FiresEvenWithoutBroadPhaseCandidates()
    {
        var itemB = PointItem(1e9, 0);
        var snapshot = ContentSnapshot(itemB);
        var frame = Frame(snapshot, zoom: 1e300);
        // 指针远在高缩放世界坐标的空白处——broad phase 不会有候选，但守卫仍必须开火。
        var result = ViewportHitTest.Query(frame, null, new ViewportLogicalPixel(400, 400 + 5e8));
        Assert.Equal(SceneHitTestStatus.Indeterminate, result.Status);
        Assert.Equal(SceneHitIndeterminateReason.RendererTransformFailure, result.IndeterminateReason);
    }

    // ---------- N6/N7：容差溢出 / 查询界不可表示 ----------

    [Fact]
    public void N6_ToleranceConversionOverflow_IsIndeterminateNeverClamped()
    {
        var snapshot = ContentSnapshot(PointItem(0, 0));
        var frame = Frame(snapshot, zoom: 1e-100);
        var result = ViewportHitTest.Query(frame, null, Center(), 1e308);
        Assert.Equal(SceneHitTestStatus.Indeterminate, result.Status);
        Assert.Equal(SceneHitIndeterminateReason.ToleranceNotRepresentable, result.IndeterminateReason);
        Assert.Null(result.ToleranceMapUnits);
        Assert.Empty(result.Candidates);
    }

    [Fact]
    public void N7_UnrepresentableQueryBounds_IsIndeterminate()
    {
        // 空内容快照：窗口守卫空真（含项时保守窗口会先以 RendererTransformFailure 拒绝），
        // 隔离 N7 的查询界路径（与 §10.5 N7 一致）。
        var snapshot = ContentSnapshot();
        // 相机在 MaxValue：ScreenToWorld 成功（N7 隔离区域路径）。
        // 勘误纪律：binary64 的 MaxValue + 6 会吸收回 MaxValue（有穷），设计文本的
        // "P.X + lx 溢出"需要 T 本身达到 ~1e300 才真实溢出；意图（不可表示查询界 ⇒
        // Indeterminate）以此保留。
        var frame = Frame(snapshot, cameraX: double.MaxValue, zoom: 1.0);
        var result = ViewportHitTest.Query(frame, null, Center(), toleranceLogicalPixels: 1e300);
        Assert.Equal(SceneHitTestStatus.Indeterminate, result.Status);
        Assert.Equal(SceneHitIndeterminateReason.UnrepresentableQueryBounds, result.IndeterminateReason);
        Assert.Equal(double.MaxValue, result.QueryWorldPosition!.Value.X); // ScreenToWorld 本身成功
    }

    // ---------- broad phase 身份契约 / fail-open ----------

    [Fact]
    public void Query_IndexBoundToFrameSnapshot_NormalPath()
    {
        var snapshot = ContentSnapshot(PointItem(0, 0));
        var index = new SnapshotSpatialIndex(snapshot);
        var result = ViewportHitTest.Query(Frame(snapshot), index, Center());
        Assert.Equal(SceneHitTestStatus.Candidates, result.Status);
        Assert.Single(result.Candidates);
    }

    [Fact]
    public void Query_IndexBoundToDifferentInstance_FailOpenStillAnswersFromCurrentSnapshot()
    {
        var (first, second) = SameIdentityDifferentInstances(new SceneItem[] { PointItem(0, 0) });
        Assert.Equal(first.ContentIdentity, second.ContentIdentity);
        Assert.False(ReferenceEquals(first, second));
        var indexBoundToSecond = new SnapshotSpatialIndex(second);

        // 帧携带 first；索引绑定 second（同 SCID 不同实例）⇒ fail-open 到 first 自身候选。
        var result = ViewportHitTest.Query(Frame(first), indexBoundToSecond, Center());
        Assert.Equal(SceneHitTestStatus.Candidates, result.Status);
        var candidate = Assert.Single(result.Candidates);
        Assert.Same(first.Layers[0].Items[0], candidate.Item); // 绝不引用其他快照的对象
    }

    // ---------- N-01/N-02：beyond-Domain-A 候选完备性（mandated fixture） ----------

    [Fact]
    public void BeyondDomainA_NearThresholdExclusion_IsFailClosedIndeterminate()
    {
        // zoom 1e-20：巨大三角环覆盖指针；P 距环边仅比 T_map 多 1e14（<< 位移界 5.97e20）
        // ⇒ 解析排除不可信 ⇒ Indeterminate（§10.4 recorded limitation 夹具）。
        var huge = FillPolygon(
            new ScenePoint(-1e28, -1e28), new ScenePoint(1e28, -1e28), new ScenePoint(0, 1e28));
        var snapshot = ContentSnapshot(huge);
        var frame = Frame(snapshot, zoom: 1e-20);
        var worldY = -1e28 - 6e20 - 1e14; // 环外：d_ring = T_map + 1e14（parity 偶，仅走排除路径）
        var screenY = 400 + worldY * 1e-20;
        var result = ViewportHitTest.Query(frame, null, new ViewportLogicalPixel(400, screenY));
        Assert.Equal(SceneHitTestStatus.Indeterminate, result.Status);
        Assert.Equal(SceneHitIndeterminateReason.CandidateEvaluationFailure, result.IndeterminateReason);
        Assert.Contains(
            result.Failures,
            static failure => failure.Category == SceneHitCandidateFailureCategory.NarrowingMarginUnprovable);
        Assert.Empty(result.Candidates);
    }

    [Fact]
    public void FarCandidateWithHugeExclusionMargin_IsTrustedNoHit()
    {
        // 同帧但远点：排除裕度 >> 位移界 ⇒ 合法 NoHit（完备性检查通过）。
        var huge = FillPolygon(
            new ScenePoint(-1e28, -1e28), new ScenePoint(1e28, -1e28), new ScenePoint(0, 1e28));
        var snapshot = ContentSnapshot(huge);
        var frame = Frame(snapshot, zoom: 1e-20);
        var worldY = 1e29; // 环外（顶点 1e28 上方）：d_ring ≈ 9e28 >> T_map = 6e20
        var screenY = 400 + worldY * 1e-20;
        var result = ViewportHitTest.Query(frame, null, new ViewportLogicalPixel(400, screenY));
        Assert.Equal(SceneHitTestStatus.NoHit, result.Status);
        Assert.Empty(result.Failures);
    }

    // ---------- 绑定捕获入口（D-3 A′） ----------

    [Fact]
    public void BindingQuery_CapturesLatestFrame_AtCallTime()
    {
        var binding = new MapViewportBinding(new WorkspaceViewState());
        binding.OnViewportChanged(800, 600, 1.0);
        // 空态绑定：快照 null ⇒ NoHit；身份回声携带捕获时的视口代。
        var first = ViewportHitTest.Query(binding, null, Center());
        Assert.Equal(SceneHitTestStatus.NoHit, first.Status);
        Assert.Null(first.Snapshot);

        // SetCamera 推进视口代 ⇒ 下一次查询携带不同代——消费者据此拒绝陈旧结果（D-3 §5）。
        binding.SetCamera(new ViewportCamera(5, 0, 2));
        var second = ViewportHitTest.Query(binding, null, Center());
        Assert.NotEqual(first.ViewportGeneration, second.ViewportGeneration);
        Assert.Equal(5, second.QueryWorldPosition!.Value.X);
    }

    [Fact]
    public void BindingQuery_DemoScene_IsIndeterminate()
    {
        var binding = new MapViewportBinding(new WorkspaceViewState());
        binding.OnViewportChanged(800, 600, 1.0);
        binding.SetDemoScene(ViewportDemoScene.Create());
        var result = ViewportHitTest.Query(binding, null, Center());
        Assert.Equal(SceneHitTestStatus.Indeterminate, result.Status);
        Assert.Equal(SceneHitIndeterminateReason.InvalidFrameFields, result.IndeterminateReason);
    }
}
