using System;
using System.Collections.Generic;
using System.Linq;
using WorldView.Application.Abstractions;
using WorldView.Desktop.Rendering;
using WorldView.Presentation.Identity;
using WorldView.Presentation.Scene;
using Xunit;

namespace WorldView.Desktop.Tests.Rendering;

/// <summary>
/// PRA-03 G2：ViewportQueryRegion 保守视口查询区域测试（四角逆变换 AABB、
/// AA guard、pan/zoom/resize/DPI、视口边缘无 false negative、数值 fail-open、
/// 精确快照身份校验）。
/// FIX-01：索引缺失 / 不匹配（含同 SCID 不同实例）时 Fail-Open 到当前 Snapshot
/// 的全部合格候选——不丢失合法候选、不引用旧 Snapshot 对象、维持 ItemId ordinal
/// 排序、排除不合格内容；底层索引身份校验保持严格（见 SnapshotSpatialIndexTests）。
/// </summary>
public sealed class ViewportQueryRegionTests
{
    private static readonly Guid ProjectId = new("20212223-2425-2627-2829-2a2b2c2d2e2f");
    private static readonly Guid RevisionId = new("30313233-3435-3637-3839-3a3b3c3d3e3f");
    private const string DefinitionFingerprint = "aabbccddeeff00112233445566778899aabbccddeeff00112233445566778899";

    private static SceneSnapshot ContentSnapshot(params SceneItem[] items)
        => ContentSnapshot(Guid.NewGuid(), items);

    private static SceneSnapshot ContentSnapshot(Guid mapId, params SceneItem[] items)
        => ContentSnapshotLayers(mapId, new SceneLayer(SceneLayerIds.MapGeometry, 1, items));

    private static SceneSnapshot ContentSnapshotWithLayers(params SceneLayer[] layers)
        => ContentSnapshotLayers(Guid.NewGuid(), layers);

    private static SceneSnapshot ContentSnapshotLayers(Guid mapId, params SceneLayer[] layers)
    {
        var projectId = ProjectId;
        var initialState = MapInitialStateContentIdentity.FromAuthoritativeRead(
            projectId, mapId, RevisionId);
        var spatialReference = SpatialReferenceDefinitionIdentity.FromValidatedDefinition(
            projectId, "test.spatial-reference/v2", 2, DefinitionFingerprint);
        var context = WorldView.Presentation.Identity.PresentationContextFactory.ForContentProjection(
            WorldView.Presentation.Identity.PresentationContextFactory.FromValidatedWorkspace(
                new WorldView.Application.Abstractions.ValidatedWorkspaceContext
                {
                    MapId = mapId,
                    BranchId = null,
                    RootHistoryId = Guid.NewGuid(),
                    HistoricalTime = WorldView.Domain.Time.HistoricalTime.Epoch,
                },
                viewportGeneration: 1));
        return BuildSnapshot(context, initialState, spatialReference, layers);
    }

    private static SceneSnapshot BuildSnapshot(
        PresentationContext context,
        MapInitialStateContentIdentity initialState,
        SpatialReferenceDefinitionIdentity spatialReference,
        IEnumerable<SceneLayer> layers)
    {
        var identity = SceneContentIdentity.Compute(context, initialState, spatialReference);
        return new SceneSnapshot(
            context, snapshotVersion: 1,
            layers,
            identity, initialState, spatialReference);
    }

    /// <summary>fill-only polygon：RenderBounds 精确等于几何范围（无描边 margin）。</summary>
    private static ScenePolygonItem BarePolygon(double minX, double minY, double maxX, double maxY)
        => new(
            new SceneItemSource(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), RevisionId, "landmass"),
            new[] { new ScenePolygonRings(new[] { new SceneRing(new[]
            {
                new ScenePoint(minX, minY), new ScenePoint(maxX, minY),
                new ScenePoint(maxX, maxY), new ScenePoint(minX, maxY),
            }) }) },
            new SceneStyle(fillColor: new SceneColor(10, 20, 30, 255), strokeColor: null, strokeWidth: 0, markerRadius: 0));

    private static ScenePointItem BarePoint(double x, double y)
        => new(
            new SceneItemSource(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), RevisionId, "point_of_interest"),
            new ScenePoint(x, y),
            new SceneStyle(fillColor: new SceneColor(200, 10, 10, 255), strokeColor: null, strokeWidth: 0, markerRadius: 1e-9));

    /// <summary>stroke-only polyline：RenderBounds = 几何范围 + 半个描边宽。</summary>
    private static SceneLineItem BareLine(double minX, double minY, double maxX, double maxY)
        => new(
            new SceneItemSource(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), RevisionId, "river"),
            new[] { new ScenePolyline(new[] { new ScenePoint(minX, minY), new ScenePoint(maxX, maxY) }) },
            new SceneStyle(fillColor: null, strokeColor: new SceneColor(0, 90, 200, 255), strokeWidth: 2, markerRadius: 0));

    private static ViewportFrameInput Frame(SceneSnapshot? snapshot,
        double width = 100, double height = 100, double scaling = 1.0,
        double cameraX = 0, double cameraY = 0, double zoom = 1.0, long generation = 1)
        => new(snapshot, width, height, scaling, cameraX, cameraY, zoom, generation);

    private static SnapshotSpatialIndex IndexOf(params SceneItem[] items)
        => new(ContentSnapshot(items));

    // ---------- 四角逆变换 AABB ----------

    [Fact]
    public void TryCompute_CoversExactlyTheFourInverseTransformedCorners()
    {
        var frame = Frame(snapshot: null, width: 100, height: 60, cameraX: 12, cameraY: -3, zoom: 2.0);

        Assert.True(ViewportQueryRegion.TryComputeVisibleMapBounds(frame, out var bounds));

        // zoom=2、视口 100×60 → 中心 (12,-3)，半宽 25、半高 15；AA guard ε=1/(2×1)=0.5。
        // Expand 用 BitDecrement/Increment 做保守外扩（一个 ULP 内）。
        Assert.Equal(12 - 25 - 0.5, bounds.MinX, 9);
        Assert.Equal(12 + 25 + 0.5, bounds.MaxX, 9);
        Assert.Equal(-3 - 15 - 0.5, bounds.MinY, 9);
        Assert.Equal(-3 + 15 + 0.5, bounds.MaxY, 9);
    }

    [Fact]
    public void TryCompute_PanMovesRegion_ZoomAndResizeChangeExtent()
    {
        var baseFrame = Frame(null, width: 100, height: 100, cameraX: 0, cameraY: 0, zoom: 1);
        Assert.True(ViewportQueryRegion.TryComputeVisibleMapBounds(baseFrame, out var baseBounds));
        Assert.Equal(-51, baseBounds.MinX, 9); // ε=1
        Assert.Equal(51, baseBounds.MaxX, 9);

        var panned = Frame(null, width: 100, height: 100, cameraX: 40, cameraY: -7, zoom: 1);
        Assert.True(ViewportQueryRegion.TryComputeVisibleMapBounds(panned, out var panBounds));
        Assert.Equal(-11, panBounds.MinX, 9);
        Assert.Equal(91, panBounds.MaxX, 9);
        Assert.Equal(-58, panBounds.MinY, 9);
        Assert.Equal(44, panBounds.MaxY, 9);

        var zoomed = Frame(null, width: 100, height: 100, cameraX: 0, cameraY: 0, zoom: 4);
        Assert.True(ViewportQueryRegion.TryComputeVisibleMapBounds(zoomed, out var zoomBounds));
        Assert.Equal(-12.75, zoomBounds.MinX, 9); // ε=0.25
        Assert.Equal(12.75, zoomBounds.MaxX, 9);

        var resized = Frame(null, width: 200, height: 50, cameraX: 0, cameraY: 0, zoom: 1);
        Assert.True(ViewportQueryRegion.TryComputeVisibleMapBounds(resized, out var resizeBounds));
        Assert.Equal(-101, resizeBounds.MinX, 9);
        Assert.Equal(26, resizeBounds.MaxY, 9);
    }

    [Fact]
    public void TryCompute_IncludesAntialiasGuard_OneDevicePixelInMapUnits()
    {
        // zoom=1, scaling=2 → ε = 1/(1*2) = 0.5。
        var frame = Frame(null, width: 100, height: 100, scaling: 2.0, zoom: 1.0);
        Assert.True(ViewportQueryRegion.TryComputeVisibleMapBounds(frame, out var bounds));
        Assert.Equal(-50.5, bounds.MinX, 9);
        Assert.Equal(50.5, bounds.MaxX, 9);

        // zoom=2, scaling=1 → ε = 0.5；半宽 25 → 区域 [-25.5, 25.5]。
        var zoomed = Frame(null, width: 100, height: 100, scaling: 1.0, zoom: 2.0);
        Assert.True(ViewportQueryRegion.TryComputeVisibleMapBounds(zoomed, out var zoomBounds));
        Assert.Equal(-25.5, zoomBounds.MinX, 9);
        Assert.Equal(25.5, zoomBounds.MaxX, 9);

        // zoom=10, scaling=3 → ε = 1/30；半宽 5。
        var hi = Frame(null, width: 100, height: 100, scaling: 3.0, zoom: 10.0);
        Assert.True(ViewportQueryRegion.TryComputeVisibleMapBounds(hi, out var hiBounds));
        Assert.Equal(-5 - 1.0 / 30.0, hiBounds.MinX, 12);
        Assert.Equal(5 + 1.0 / 30.0, hiBounds.MaxX, 12);
    }

    // ---------- 视口候选选择：边缘无 false negative ----------

    [Fact]
    public void SelectVisibleCandidates_IncludesItemsTouchingViewportEdge()
    {
        // 视口 [-50,50]²；item RenderBounds 恰好接触右/上边缘（x=50）。
        var item = BarePolygon(50, 40, 50.01, 42);
        var snapshot = ContentSnapshot(item);
        var index = new SnapshotSpatialIndex(snapshot);
        var frame = Frame(snapshot, width: 100, height: 100, scaling: 1.0, zoom: 1.0);

        var candidates = ViewportQueryRegion.SelectVisibleCandidates(index, frame);
        Assert.Contains(candidates, e => e.ItemId == item.ItemId);
    }

    [Fact]
    public void SelectVisibleCandidates_IncludesItemsJustInsideEdge_ThanksToAntialiasGuard()
    {
        // item 位于 x=50.4：不含 AA guard（[-50,50]）会漏掉；guard ε=1 → [-51,51] 命中。
        var item = BarePolygon(50.4, 0, 50.6, 1);
        var snapshot = ContentSnapshot(item);
        var index = new SnapshotSpatialIndex(snapshot);

        Assert.Contains(
            ViewportQueryRegion.SelectVisibleCandidates(index, Frame(snapshot, scaling: 1.0, zoom: 1.0)),
            e => e.ItemId == item.ItemId);

        // scaling=2 → ε=0.5 → [-50.5, 50.5]，仍然覆盖 50.4。
        Assert.Contains(
            ViewportQueryRegion.SelectVisibleCandidates(index, Frame(snapshot, scaling: 2.0, zoom: 1.0)),
            e => e.ItemId == item.ItemId);
    }

    [Fact]
    public void SelectVisibleCandidates_ExcludesFarAwayItems()
    {
        var near = BarePolygon(0, 0, 10, 10);
        var far = BarePolygon(10000, 10000, 10100, 10100);
        var snapshot = ContentSnapshot(near, far);
        var index = new SnapshotSpatialIndex(snapshot);
        var frame = Frame(snapshot, width: 100, height: 100, scaling: 1.0, zoom: 1.0);

        var candidates = ViewportQueryRegion.SelectVisibleCandidates(index, frame);
        Assert.Contains(candidates, e => e.ItemId == near.ItemId);
        Assert.DoesNotContain(candidates, e => e.ItemId == far.ItemId);
    }

    [Fact]
    public void SelectVisibleCandidates_WithEmptyScene_ReturnsEmpty()
    {
        var snapshot = ContentSnapshot();
        var index = new SnapshotSpatialIndex(snapshot);
        Assert.Empty(ViewportQueryRegion.SelectVisibleCandidates(index, Frame(snapshot)));
    }

    [Fact]
    public void SelectVisibleCandidates_NullSnapshot_ReturnsEmpty()
    {
        var snapshot = ContentSnapshot(BarePoint(0, 0));
        var index = new SnapshotSpatialIndex(snapshot);

        // 当前 Frame 没有 Snapshot：没有可服务的内容，返回空集合。
        Assert.Empty(ViewportQueryRegion.SelectVisibleCandidates(index, Frame(null)));
        Assert.Empty(ViewportQueryRegion.SelectVisibleCandidates(null, Frame(null)));
    }

    [Fact]
    public void SelectVisibleCandidates_NullIndex_FailsOpenToCurrentSnapshotCandidates()
    {
        var point = BarePoint(0, 0);
        var polygon = BarePolygon(-100, -100, 100, 100);
        var snapshot = ContentSnapshot(point, polygon);

        // Snapshot 有效但索引缺失 → 当前 Snapshot 的全部合格候选（独立预期：由测试直接列举）。
        var candidates = ViewportQueryRegion.SelectVisibleCandidates(null, Frame(snapshot));
        Assert.Equal(2, candidates.Count);
        Assert.All(candidates, e => Assert.True(ReferenceEquals(e.Item, point) || ReferenceEquals(e.Item, polygon)));
        Assert.Contains(candidates, e => ReferenceEquals(e.Item, point));
        Assert.Contains(candidates, e => ReferenceEquals(e.Item, polygon));

        // 可见区域无法安全计算 + 索引缺失 → 仍是同一 Fail-Open 全量候选路径。
        var unsafeFrame = Frame(snapshot, width: double.NaN);
        Assert.False(ViewportQueryRegion.TryComputeVisibleMapBounds(unsafeFrame, out _));
        var failOpen = ViewportQueryRegion.SelectVisibleCandidates(null, unsafeFrame);
        Assert.Equal(2, failOpen.Count);
        Assert.Contains(failOpen, e => ReferenceEquals(e.Item, point));
        Assert.Contains(failOpen, e => ReferenceEquals(e.Item, polygon));
    }

    // ---------- 精确快照身份：不匹配 → Fail-Open 到当前 Snapshot ----------

    [Fact]
    public void SelectVisibleCandidates_SameScidDifferentSnapshotInstance_FailsOpenToCurrentSnapshot()
    {
        // 相同 context/identity + 相同内容（不同实例）→ 相同 SCID 的两个不同快照对象。
        var projectId = ProjectId;
        var mapId = Guid.NewGuid();
        var initialState = MapInitialStateContentIdentity.FromAuthoritativeRead(projectId, mapId, RevisionId);
        var spatialReference = SpatialReferenceDefinitionIdentity.FromValidatedDefinition(
            projectId, "test.spatial-reference/v2", 2, DefinitionFingerprint);
        var context = WorldView.Presentation.Identity.PresentationContextFactory.ForContentProjection(
            WorldView.Presentation.Identity.PresentationContextFactory.FromValidatedWorkspace(
                new WorldView.Application.Abstractions.ValidatedWorkspaceContext
                {
                    MapId = mapId,
                    BranchId = null,
                    RootHistoryId = Guid.NewGuid(),
                    HistoricalTime = WorldView.Domain.Time.HistoricalTime.Epoch,
                },
                viewportGeneration: 1));

        // 内容相等但实例不同的两个 item（同 source → 同 ItemId；独立构造 → 不同引用）。
        var source = new SceneItemSource(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), RevisionId, "landmass");
        var style = new SceneStyle(fillColor: new SceneColor(10, 20, 30, 255), strokeColor: null, strokeWidth: 0, markerRadius: 0);
        ScenePolygonRings Rings() => new(new[] { new SceneRing(new[]
        {
            new ScenePoint(0, 0), new ScenePoint(10, 0), new ScenePoint(10, 10), new ScenePoint(0, 10),
        }) });
        var itemInOldSnapshot = new ScenePolygonItem(source, new[] { Rings() }, style);
        var itemInCurrentSnapshot = new ScenePolygonItem(source, new[] { Rings() }, style);
        Assert.Equal(itemInOldSnapshot.ItemId, itemInCurrentSnapshot.ItemId);
        Assert.NotSame(itemInOldSnapshot, itemInCurrentSnapshot);

        var snapshotOld = BuildSnapshot(context, initialState, spatialReference,
            new[] { new SceneLayer(SceneLayerIds.MapGeometry, 1, new SceneItem[] { itemInOldSnapshot }) });
        var snapshotCurrent = BuildSnapshot(context, initialState, spatialReference,
            new[] { new SceneLayer(SceneLayerIds.MapGeometry, 1, new SceneItem[] { itemInCurrentSnapshot }) });
        Assert.NotSame(snapshotOld, snapshotCurrent);
        Assert.Equal(snapshotOld.ContentIdentity, snapshotCurrent.ContentIdentity);

        // 索引绑定旧快照；当前 Frame 携带新快照 → Fail-Open，返回**当前**快照的候选。
        var index = new SnapshotSpatialIndex(snapshotOld);
        var candidates = ViewportQueryRegion.SelectVisibleCandidates(index, Frame(snapshotCurrent));

        var entry = Assert.Single(candidates);
        Assert.Equal(itemInCurrentSnapshot.ItemId, entry.ItemId);
        // 关键：结果必须引用当前 Snapshot 的对象实例，绝不引用旧 Snapshot 的对象。
        Assert.Same(itemInCurrentSnapshot, entry.Item);
        Assert.NotSame(itemInOldSnapshot, entry.Item);
    }

    [Fact]
    public void SelectVisibleCandidates_MismatchedIndex_FailsOpenToCurrentSnapshotCandidates()
    {
        // 两个完全不同的快照（不同 SCID）：索引属于 snapshotOld，当前 Frame 携带 snapshotCurrent。
        var itemOld = BarePolygon(0, 0, 10, 10);
        var pointCurrent = BarePoint(0, 0);
        var polygonCurrent = BarePolygon(-80, -80, 80, 80);
        var snapshotOld = ContentSnapshot(itemOld);
        var snapshotCurrent = ContentSnapshot(pointCurrent, polygonCurrent);
        Assert.NotEqual(snapshotOld.ContentIdentity, snapshotCurrent.ContentIdentity);

        var index = new SnapshotSpatialIndex(snapshotOld);
        var candidates = ViewportQueryRegion.SelectVisibleCandidates(index, Frame(snapshotCurrent));

        // 独立预期：恰好当前 Snapshot 的两个合格候选，且全部引用当前 Snapshot 的对象。
        Assert.Equal(2, candidates.Count);
        Assert.Contains(candidates, e => ReferenceEquals(e.Item, pointCurrent));
        Assert.Contains(candidates, e => ReferenceEquals(e.Item, polygonCurrent));
        Assert.DoesNotContain(candidates, e => ReferenceEquals(e.Item, itemOld));
        Assert.All(candidates, e => Assert.True(ReferenceEquals(e.Item, pointCurrent) || ReferenceEquals(e.Item, polygonCurrent)));

        // 索引不匹配 + 可见区域无法安全计算 → 仍返回当前 Snapshot 全部合格候选（不抛异常）。
        var unsafeFrame = Frame(snapshotCurrent, zoom: double.NaN);
        Assert.False(ViewportQueryRegion.TryComputeVisibleMapBounds(unsafeFrame, out _));
        var failOpen = ViewportQueryRegion.SelectVisibleCandidates(index, unsafeFrame);
        Assert.Equal(2, failOpen.Count);
        Assert.Contains(failOpen, e => ReferenceEquals(e.Item, pointCurrent));
        Assert.Contains(failOpen, e => ReferenceEquals(e.Item, polygonCurrent));
    }

    [Fact]
    public void SelectVisibleCandidates_FailOpen_MaintainsItemIdOrdinalOrder()
    {
        // 故意以非 ordinal 顺序创建 point / polygon / line；
        // kind 前缀的 ordinal 序为 line < point < polygon。
        var point = BarePoint(0, 0);
        var polygon = BarePolygon(-5, -5, 5, 5);
        var line = BareLine(-10, -1, 10, 1);
        var snapshot = ContentSnapshot(point, polygon, line);

        // 独立预期（测试侧 oracle）：按 ItemId ordinal 排序，不调用生产候选提取逻辑。
        var expectedOrder = new[] { point.ItemId, polygon.ItemId, line.ItemId }
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(
            expectedOrder,
            ViewportQueryRegion.SelectVisibleCandidates(null, Frame(snapshot))
                .Select(e => e.ItemId).ToArray());
    }

    [Fact]
    public void SelectVisibleCandidates_FailOpen_ExcludesIneligibleContent()
    {
        // 不合格内容：MapGeometry 层的 presentation-only 项、Background 层的正式内容项。
        var eligiblePoint = BarePoint(0, 0);
        var backgroundContent = BarePolygon(-80, -80, 80, 80);
        var blankBackground = new BlankBackgroundItem(
            SceneItemIds.BlankBackground, NeutralBackgroundTokens.BuiltinNeutralV1);
        var snapshot = ContentSnapshotWithLayers(
            new SceneLayer(SceneLayerIds.MapGeometry, 1,
                new SceneItem[] { eligiblePoint, blankBackground }),
            new SceneLayer(SceneLayerIds.Background, 0,
                new SceneItem[] { backgroundContent }));

        // 独立预期：只有 MapGeometry 层的正式内容项合格。
        var candidates = ViewportQueryRegion.SelectVisibleCandidates(null, Frame(snapshot));
        var entry = Assert.Single(candidates);
        Assert.Same(eligiblePoint, entry.Item);
        Assert.DoesNotContain(candidates, e => ReferenceEquals(e.Item, backgroundContent));
        Assert.DoesNotContain(candidates, e => e.ItemId == SceneItemIds.BlankBackground);
    }

    // ---------- 数值安全：fail-open 返回全部候选 ----------

    [Fact]
    public void SelectVisibleCandidates_FailsOpen_OnNonFiniteOrInvalidInputs()
    {
        var snapshot = ContentSnapshot(BarePoint(0, 0), BarePolygon(-100, -100, 100, 100));
        var index = new SnapshotSpatialIndex(snapshot);
        var valid = ViewportQueryRegion.SelectVisibleCandidates(index, Frame(snapshot));
        Assert.Equal(2, valid.Count);

        // NaN / Infinity / zoom=0 / 非法 scaling → 全部候选。
        double[] badWidths = { double.NaN, double.PositiveInfinity, double.NegativeInfinity, -5 };
        foreach (var width in badWidths)
            Assert.Equal(2, ViewportQueryRegion.SelectVisibleCandidates(index, Frame(snapshot, width: width)).Count);

        double[] badHeights = { double.NaN, double.PositiveInfinity, -1 };
        foreach (var height in badHeights)
            Assert.Equal(2, ViewportQueryRegion.SelectVisibleCandidates(index, Frame(snapshot, height: height)).Count);

        double[] badCameras = { double.NaN, double.PositiveInfinity, double.NegativeInfinity };
        foreach (var camera in badCameras)
        {
            Assert.Equal(2, ViewportQueryRegion.SelectVisibleCandidates(index, Frame(snapshot, cameraX: camera)).Count);
            Assert.Equal(2, ViewportQueryRegion.SelectVisibleCandidates(index, Frame(snapshot, cameraY: camera)).Count);
        }

        foreach (var zoom in new[] { 0.0, -1.0, double.NaN, double.PositiveInfinity })
            Assert.Equal(2, ViewportQueryRegion.SelectVisibleCandidates(index, Frame(snapshot, zoom: zoom)).Count);

        foreach (var scaling in new[] { 0.0, -2.0, double.NaN, double.PositiveInfinity })
            Assert.Equal(2, ViewportQueryRegion.SelectVisibleCandidates(index, Frame(snapshot, scaling: scaling)).Count);
    }

    [Fact]
    public void SelectVisibleCandidates_FailsOpen_OnCornerTransformOverflow()
    {
        // zoom 极小 + 相机极大：corner 逆变换溢出到 Infinity → ScreenToWorld 抛出 → fail-open。
        var snapshot = ContentSnapshot(BarePoint(0, 0));
        var index = new SnapshotSpatialIndex(snapshot);
        var frame = Frame(snapshot, width: 100, height: 100, cameraX: 1.5e308, zoom: 1e-308);

        Assert.False(ViewportQueryRegion.TryComputeVisibleMapBounds(frame, out _));
        Assert.Single(ViewportQueryRegion.SelectVisibleCandidates(index, frame));
    }

    [Fact]
    public void TryCompute_HandlesExtremeButFiniteWorldCoordinates()
    {
        // 大坐标但可安全表示（zoom 与 camera 组合不溢出）→ 正常返回区域。
        var frame = Frame(null, width: 100, height: 100, cameraX: 1e300, cameraY: -1e300, zoom: 1e-290);
        Assert.True(ViewportQueryRegion.TryComputeVisibleMapBounds(frame, out var bounds));
        Assert.True(bounds.HasContent);
        Assert.True(double.IsFinite(bounds.MinX) && double.IsFinite(bounds.MaxY));
    }

    [Fact]
    public void TryCompute_ZeroSizedViewport_IsSafe()
    {
        var frame = Frame(null, width: 0, height: 0, cameraX: 3, cameraY: 4, zoom: 1.0);
        Assert.True(ViewportQueryRegion.TryComputeVisibleMapBounds(frame, out var bounds));
        Assert.Equal(3 - 1, bounds.MinX, 9); // ε=1
        Assert.Equal(4 - 1, bounds.MinY, 9);
    }
}
