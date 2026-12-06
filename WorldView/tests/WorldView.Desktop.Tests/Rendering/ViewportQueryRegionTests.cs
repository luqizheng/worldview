using System;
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
/// </summary>
public sealed class ViewportQueryRegionTests
{
    private static readonly Guid ProjectId = new("20212223-2425-2627-2829-2a2b2c2d2e2f");
    private static readonly Guid RevisionId = new("30313233-3435-3637-3839-3a3b3c3d3e3f");
    private const string DefinitionFingerprint = "aabbccddeeff00112233445566778899aabbccddeeff00112233445566778899";

    private static SceneSnapshot ContentSnapshot(params SceneItem[] items)
        => ContentSnapshot(Guid.NewGuid(), items);

    private static SceneSnapshot ContentSnapshot(Guid mapId, params SceneItem[] items)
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
        return BuildSnapshot(context, initialState, spatialReference, items);
    }

    private static SceneSnapshot BuildSnapshot(
        PresentationContext context,
        MapInitialStateContentIdentity initialState,
        SpatialReferenceDefinitionIdentity spatialReference,
        params SceneItem[] items)
    {
        var identity = SceneContentIdentity.Compute(context, initialState, spatialReference);
        return new SceneSnapshot(
            context, snapshotVersion: 1,
            new[] { new SceneLayer(SceneLayerIds.MapGeometry, 1, items) },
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
    public void SelectVisibleCandidates_NullIndexOrNullSnapshot_ReturnsEmpty()
    {
        var snapshot = ContentSnapshot(BarePoint(0, 0));
        var index = new SnapshotSpatialIndex(snapshot);

        Assert.Empty(ViewportQueryRegion.SelectVisibleCandidates(null, Frame(snapshot)));
        Assert.Empty(ViewportQueryRegion.SelectVisibleCandidates(index, Frame(null)));
    }

    // ---------- 精确快照身份 ----------

    [Fact]
    public void SelectVisibleCandidates_RejectsSameScidDifferentSnapshotReference()
    {
        var item = BarePoint(0, 0);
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
        // 相同 context/identity + 相同项 → 相同 SCID 的两个不同快照对象。
        var snapshotA = BuildSnapshot(context, initialState, spatialReference, item);
        var snapshotB = BuildSnapshot(context, initialState, spatialReference, item);
        Assert.NotSame(snapshotA, snapshotB);
        Assert.Equal(snapshotA.ContentIdentity, snapshotB.ContentIdentity);

        var index = new SnapshotSpatialIndex(snapshotA);
        Assert.Throws<InvalidOperationException>(
            () => ViewportQueryRegion.SelectVisibleCandidates(index, Frame(snapshotB)));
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
