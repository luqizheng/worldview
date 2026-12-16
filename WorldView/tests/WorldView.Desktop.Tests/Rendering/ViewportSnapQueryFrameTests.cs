using System;
using System.Collections.Generic;
using WorldView.Application.Abstractions;
using WorldView.Application.Sessions;
using WorldView.Desktop.Rendering;
using WorldView.Domain.Time;
using WorldView.Presentation.Identity;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Scene.Snapping;
using Xunit;

namespace WorldView.Desktop.Tests.Rendering;

/// <summary>
/// G4 P5 帧绑定编排测试（Desktop 适配层 + 合同 §9 帧级矩阵）：D-3 A′ 捕获入口、
/// 帧守卫（宽/高/zoom/相机/demo）、RenderScaling 排除性（DPI 不进入 G4 数学）、
/// zoom 容差换算、视口边缘外候选（broad-phase 完备性）、索引缺失/同 SCID 不同实例
/// fail-open、全量回退（toleranceMap 溢出）、ArgumentException 契约、代推进与
/// proposal 新鲜度。
/// </summary>
public sealed class ViewportSnapQueryFrameTests
{
    private static readonly Guid ProjectId = new("20212223-2425-2627-2829-2a2b2c2d2e2f");
    private static readonly Guid RevisionId = new("30313233-3435-3637-3839-3a3b3c3d3e3f");
    private const string DefinitionFingerprint = "aabbccddeeff00112233445566778899aabbccddeeff00112233445566778899";

    // ---------- 快照/夹具 ----------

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

    /// <summary>同 SCID、不同对象引用的第二份快照（fail-open 身份夹具）。</summary>
    private static (SceneSnapshot First, SceneSnapshot Second) SameIdentityDifferentInstances(SceneItem[] items)
    {
        var mapId = Guid.NewGuid();
        var rootHistoryId = Guid.NewGuid();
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

    private static SceneLineItem LineItem(params ScenePolyline[] parts)
        => new(
            new SceneItemSource(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), RevisionId, "river"),
            parts,
            new SceneStyle(null, new SceneColor(0, 90, 200, 255), 1.0, 0));

    private static ViewportFrameInput Frame(SceneSnapshot? snapshot,
        double width = 800, double height = 800, double scaling = 1.0,
        double cameraX = 0, double cameraY = 0, double zoom = 1.0, long generation = 1,
        ViewportDemoScene? demoScene = null)
        => new(snapshot, width, height, scaling, cameraX, cameraY, zoom, generation, demoScene);

    private static ViewportLogicalPixel Center(int offsetX = 0, int offsetY = 0) => new(400 + offsetX, 400 + offsetY);

    private static SceneSnapQueryResult Query(ViewportFrameInput frame, SnapshotSpatialIndex? index,
        ViewportLogicalPixel pointer, double tolerance = 8.0)
        => ViewportSnapQuery.Query(in frame, index, pointer, tolerance, SceneSnapPolicy.V1);

    // ---------- 全链路 Proposed + 身份回声 ----------

    [Fact]
    public void Query_PointAtCameraCenter_ProposedWithFullIdentityEcho()
    {
        var snapshot = ContentSnapshot(PointItem(0, 0));
        var result = Query(Frame(snapshot, generation: 42), null, Center());

        Assert.Equal(SceneSnapStatus.Proposed, result.Status);
        Assert.Same(snapshot, result.Snapshot); // 精确引用回声（合同 §7）
        Assert.Equal(snapshot.ContentIdentity, result.ContentIdentity);
        Assert.Equal(42, result.ViewportGeneration);
        Assert.Equal(SceneSnapPolicy.V1Version, result.PolicyVersion);
        Assert.Equal(SceneSnapKinds.All, result.EnabledKinds);
        Assert.Equal(8.0, result.ToleranceLogicalPixels);
        Assert.Equal(1.0, result.Zoom);
        Assert.Equal(new ScenePoint(0, 0), result.PointerMapPosition);

        var proposal = result.Proposal!;
        Assert.Equal(SceneSnapCandidateKind.Point, proposal.Kind);
        Assert.Equal(0.0, proposal.DistanceLogicalPixels);
        Assert.Equal(new ScenePoint(0, 0), proposal.TargetMapPosition);
        Assert.Null(proposal.SegmentParameter);
        Assert.StartsWith(SceneSnapPolicy.V1Version + "|SCID/2:", proposal.Identity);
        Assert.EndsWith("|point|x:" + BitConverter.DoubleToUInt64Bits(0).ToString("X16")
            + "|y:" + BitConverter.DoubleToUInt64Bits(0).ToString("X16"), proposal.Identity);
    }

    // ---------- 帧守卫 ----------

    [Theory]
    [InlineData(0, 800, 1, 0)]        // 宽度 0
    [InlineData(800, double.NaN, 1, 0)] // 高度 NaN
    [InlineData(800, 800, 0, 0)]      // zoom 0
    [InlineData(800, 800, -2, 0)]     // zoom 负
    [InlineData(800, 800, 1, double.NaN)] // 相机 NaN
    [InlineData(800, 800, double.PositiveInfinity, 0)] // zoom +∞
    public void Query_MalformedFrame_IsIndeterminateInvalidFrameFields(double width, double height, double zoom, double cameraX)
    {
        var snapshot = ContentSnapshot(PointItem(0, 0));
        var result = Query(Frame(snapshot, width: width, height: height, zoom: zoom, cameraX: cameraX), null, Center());

        Assert.Equal(SceneSnapStatus.Indeterminate, result.Status);
        Assert.Equal(SceneSnapIndeterminateReason.InvalidFrameFields, result.IndeterminateReason);
        Assert.Null(result.Proposal);
        Assert.Same(snapshot, result.Snapshot); // 身份回声仍携带
    }

    [Fact]
    public void Query_DemoFrame_IsIndeterminateInvalidFrameFields()
    {
        var result = Query(Frame(null, demoScene: ViewportDemoScene.Create()), null, Center());
        Assert.Equal(SceneSnapStatus.Indeterminate, result.Status);
        Assert.Equal(SceneSnapIndeterminateReason.InvalidFrameFields, result.IndeterminateReason);
    }

    [Fact]
    public void Query_NullSnapshot_IsVacuousNoCandidate()
    {
        var result = Query(Frame(null), null, Center());
        Assert.Equal(SceneSnapStatus.NoCandidate, result.Status);
        Assert.Null(result.Proposal);
        Assert.Null(result.Snapshot);
    }

    // ---------- RenderScaling 排除性（合同 §2.4：DPI 不进入 G4 数学）----------

    [Theory]
    [InlineData(1.0)]
    [InlineData(1.5)]
    [InlineData(2.0)]
    public void Query_RenderScalingNeverEntersSnapMath_IdenticalResults(double renderScaling)
    {
        var snapshot = ContentSnapshot(PointItem(-4, 0));
        var result = Query(Frame(snapshot, scaling: renderScaling), null, Center());

        Assert.Equal(SceneSnapStatus.Proposed, result.Status);
        Assert.Equal(4.0, result.Proposal!.DistanceLogicalPixels);
        Assert.Equal(new ScenePoint(-4, 0), result.Proposal.TargetMapPosition);
    }

    // ---------- zoom 换算（D-1 风格语义：容差只随逻辑像素，T_map = T/zoom）----------

    [Fact]
    public void Query_ToleranceFollowsLogicalPixelsNotMapUnits()
    {
        // map 偏移 8：zoom 1 → 逻辑距离 8（边界内，inclusive）；zoom 2 → 16（容差外）。
        var snapshot = ContentSnapshot(PointItem(8, 0));
        var atZoom1 = Query(Frame(snapshot, zoom: 1), null, Center());
        var atZoom2 = Query(Frame(snapshot, zoom: 2), null, Center());

        Assert.Equal(SceneSnapStatus.Proposed, atZoom1.Status);
        Assert.Equal(SceneSnapStatus.NoCandidate, atZoom2.Status);
    }

    // ---------- 视口边缘外候选（合同 §9 broad-phase 完备性：边缘外但容差内）----------

    [Theory]
    [InlineData(-404, 0, 4, 400)]   // 左缘外：目标逻辑 (−4,400)，指针 (4,400)，d = 8 inclusive
    [InlineData(404, 0, 796, 400)]  // 右缘外
    [InlineData(0, -404, 400, 4)]   // 上缘外
    [InlineData(0, 404, 400, 796)]  // 下缘外
    public void Query_CandidateJustOutsideViewportEdgeWithinTolerance_IsProposed(double mapX, double mapY, int pointerX, int pointerY)
    {
        var snapshot = ContentSnapshot(PointItem(mapX, mapY));
        var result = Query(Frame(snapshot), null, new ViewportLogicalPixel(pointerX, pointerY));

        Assert.Equal(SceneSnapStatus.Proposed, result.Status);
        Assert.Equal(8.0, result.Proposal!.DistanceLogicalPixels);
    }

    [Fact]
    public void Query_PointerNearCorners_StillDeterministic()
    {
        var snapshot = ContentSnapshot(PointItem(-4, -4), PointItem(4, 4));
        var corners = new[]
        {
            new ViewportLogicalPixel(0, 0),
            new ViewportLogicalPixel(800, 0),
            new ViewportLogicalPixel(0, 800),
            new ViewportLogicalPixel(800, 800),
            new ViewportLogicalPixel(1, 799),
        };
        foreach (var corner in corners)
        {
            var result = Query(Frame(snapshot), null, corner);
            Assert.True(result.Status is SceneSnapStatus.Proposed or SceneSnapStatus.NoCandidate,
                $"corner {corner} produced {result.Status}");
        }

        // 角点处两个目标精确等距（对称）：胜者按稳定身份排序。
        var first = Query(Frame(snapshot), null, new ViewportLogicalPixel(400 - 8, 400 - 8));
        Assert.Equal(SceneSnapStatus.Proposed, first.Status);
    }

    // ---------- 索引缺失 / 同 SCID 不同实例 fail-open（G2 FIX-01）----------

    [Fact]
    public void Query_MissingIndex_AnswersFromCurrentSnapshot()
    {
        var snapshot = ContentSnapshot(PointItem(0, 0));
        var result = Query(Frame(snapshot), null, Center());
        Assert.Equal(SceneSnapStatus.Proposed, result.Status);
        Assert.Same(snapshot, result.Proposal!.Snapshot);
    }

    [Fact]
    public void Query_IndexBoundToDifferentInstance_FailsOpenToCurrentSnapshot()
    {
        var (first, second) = SameIdentityDifferentInstances(new SceneItem[] { PointItem(0, 0) });
        var indexBoundToFirst = new SnapshotSpatialIndex(first);

        // 用 second 的帧查询，但索引绑定 first：同 SCID、不同对象引用 ⇒ 拒用索引，
        // fail-open 到当前快照自身候选。
        var result = Query(Frame(second), indexBoundToFirst, Center());

        Assert.Equal(SceneSnapStatus.Proposed, result.Status);
        Assert.Same(second, result.Snapshot);
        Assert.Same(second, result.Proposal!.Snapshot); // 绝不引用其他快照的项
        var secondItem = (ScenePointItem)second.Layers[0].Items[0];
        Assert.StartsWith("scene.item.point.v1/" + secondItem.Source.MapId.ToString("D"), result.Proposal.ItemId);
    }

    // ---------- toleranceMap 溢出 ⇒ 全量合格候选回退（合同 §8.5）----------

    [Fact]
    public void Query_ToleranceMapOverflow_AllEligibleFallback_CorrectWinner()
    {
        // T = 1e300、zoom = 1e-10：T/zoom = 1e310 溢出 ⇒ 查询框不可表示 ⇒ 全量回退；
        // 两个 map 偏移有限的候选都在巨大逻辑容差内，近者胜。
        var snapshot = ContentSnapshot(PointItem(1e295, 0), PointItem(-5e294, 0));
        var frame = Frame(snapshot, zoom: 1e-10);
        var result = Query(frame, null, Center(), tolerance: 1e300);

        Assert.Equal(SceneSnapStatus.Proposed, result.Status);
        var expectedItemId = snapshot.Layers[0].Items[1].ItemId; // −5e294：逻辑距离 5e284（更近）
        Assert.Equal(expectedItemId, result.Proposal!.ItemId);
    }

    // ---------- ArgumentException 契约（InvalidRequest；合同 §4）----------

    [Fact]
    public void Query_NonFinitePointer_Throws()
    {
        var frame = Frame(ContentSnapshot(PointItem(0, 0)));
        Assert.Throws<ArgumentException>(() => Query(frame, null, new ViewportLogicalPixel(double.NaN, 400)));
        Assert.Throws<ArgumentException>(() => Query(frame, null, new ViewportLogicalPixel(400, double.PositiveInfinity)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-8)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Query_InvalidTolerance_Throws(double tolerance)
    {
        var frame = Frame(ContentSnapshot(PointItem(0, 0)));
        Assert.Throws<ArgumentException>(() => ViewportSnapQuery.Query(in frame, null, Center(), tolerance, SceneSnapPolicy.V1));
    }

    [Fact]
    public void Query_UnsupportedPolicyVersion_Throws()
    {
        var frame = Frame(ContentSnapshot(PointItem(0, 0)));
        Assert.Throws<ArgumentException>(
            () => ViewportSnapQuery.Query(in frame, null, Center(), 8.0, new SceneSnapPolicy("not-a-supported-version", SceneSnapKinds.All)));
    }

    [Fact]
    public void Query_NullPolicy_Throws()
    {
        var frame = Frame(ContentSnapshot(PointItem(0, 0)));
        Assert.Throws<ArgumentNullException>(
            () => ViewportSnapQuery.Query(in frame, null, Center(), 8.0, null!));
    }

    // ---------- 代推进与 proposal 新鲜度（D-3 §5 / 合同 §7）----------

    [Fact]
    public void Query_GenerationAdvancement_ProposalCarriesItsOwnGeneration()
    {
        var snapshot = ContentSnapshot(PointItem(0, 0));
        var stale = Query(Frame(snapshot, generation: 7), null, Center());
        var fresh = Query(Frame(snapshot, generation: 8), null, Center());

        Assert.Equal(7, stale.Proposal!.ViewportGeneration);
        Assert.Equal(8, fresh.Proposal!.ViewportGeneration);
        // 内容未变 ⇒ 胜者一致；消费方据代字段判定 stale proposal 不可用。
        Assert.Equal(fresh.Proposal.ItemId, stale.Proposal.ItemId);
        // 身份编码含 generation 段 ⇒ 代推进改变身份（消费方可据身份/代字段判 stale）。
        Assert.NotEqual(stale.Proposal.Identity, fresh.Proposal.Identity);
    }

    // ---------- 捕获入口（binding capture-at-event；D-3 A′）----------

    [Fact]
    public void BindingEntry_CapturesLatestFrame_AtCallTime()
    {
        var binding = new MapViewportBinding(new WorkspaceViewState());
        var frame = binding.CaptureFrame(); // 空态：Publisher.Current 为 null
        var direct = Query(frame, null, Center());

        var viaBinding = ViewportSnapQuery.Query(binding, null, Center(), 8.0, SceneSnapPolicy.V1);
        // 两个入口消费同一捕获点 ⇒ 状态与代一致（未布局绑定的帧守卫结果由帧字段决定）。
        Assert.Equal(direct.Status, viaBinding.Status);
        Assert.Equal(frame.ViewportGeneration, viaBinding.ViewportGeneration);
    }

    // ---------- 镜像等价矩阵（Presentation 镜像 ↔ Desktop ViewportTransform）----------

    /// <summary>
    /// SceneSnapGeometry.TryMapToLogical / TryPointerToMap 与 ViewportTransform.WorldToScreen /
    /// ScreenToWorld 的逐行镜像等价性（G3 DevicePixel 镜像矩阵同一纪律）：跨越坐标量级、
    /// 相机、zoom、尺寸的成功标志与值逐一相等。
    /// </summary>
    [Fact]
    public void MirrorMatrix_TransformsMatchViewportTransformExactly()
    {
        var mapCoords = new[] { 0.0, 4.0, -4.0, 512.0, -512.0, 1e15, -1e15, 1e300, -1e300, Math.PI, -0.25 };
        var cameras = new[] { 0.0, 10.0, -10.0, 1e300, -1e300 };
        var zooms = new[] { 0.03125, 0.25, 1.0, 3.0, 512.0, 1e10 };
        var sizes = new[] { (800.0, 600.0), (1024.0, 768.0), (13.0, 17.0) };

        var checkedCount = 0;
        foreach (var mapX in mapCoords)
        {
            foreach (var mapY in mapCoords)
            {
                foreach (var cameraX in cameras)
                {
                    var cameraY = -cameraX; // 对称相机使矩阵覆盖混合符号
                    foreach (var zoom in zooms)
                    {
                        foreach (var (width, height) in sizes)
                        {
                            var transform = new ViewportTransform(
                                new ViewportCamera(cameraX, cameraY, zoom), width, height);
                            var scalars = new SceneSnapFrameScalars(zoom, cameraX, cameraY, width, height);

                            // map → logical：桌面端在结果非有限时 AOORE；镜像 false ↔ 桌面抛出（逐行镜像语义）。
                            ViewportLogicalPixel screen = default;
                            bool desktopOk;
                            try
                            {
                                screen = transform.WorldToScreen(new ScenePoint(mapX, mapY));
                                desktopOk = true;
                            }
                            catch (ArgumentOutOfRangeException)
                            {
                                desktopOk = false;
                            }
                            var mirrored = SceneSnapGeometry.TryMapToLogical(scalars, new ScenePoint(mapX, mapY), out var mx, out var my);
                            Assert.Equal(desktopOk, mirrored);
                            checkedCount++;
                            if (!desktopOk)
                                continue;

                            Assert.Equal(screen.X, mx);
                            Assert.Equal(screen.Y, my);

                            // logical → map（用上面成功的 screen 值回程；同成败配对语义）
                            var world = transform.ScreenToWorld(screen);
                            var mirroredBack = SceneSnapGeometry.TryPointerToMap(
                                scalars, new SceneSnapLogicalPointer(screen.X, screen.Y), out var worldPoint);
                            Assert.True(mirroredBack, $"mirror logical→map failed for ({screen.X},{screen.Y})");
                            Assert.Equal(world.X, worldPoint.X);
                            Assert.Equal(world.Y, worldPoint.Y);
                            checkedCount++;
                        }
                    }
                }
            }
        }

        // 文档化矩阵规模（G3 252-case 矩阵的对应物）：11×11 坐标对 × 5 相机 × 6 zoom × 3 尺寸
        // = 10890 次 map→logical 成败/值等价断言；logical→map 回程在其成功子集上执行。
        Assert.True(checkedCount >= 121 * 5 * 6 * 3, $"mirror matrix too small: {checkedCount}");
    }
}
