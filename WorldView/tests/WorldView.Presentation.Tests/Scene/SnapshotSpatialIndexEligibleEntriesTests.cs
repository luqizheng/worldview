using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using WorldView.Application.Abstractions;
using WorldView.Presentation.Assembly;
using WorldView.Presentation.Identity;
using WorldView.Presentation.Results;
using WorldView.Presentation.Projection;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Tests.TestSupport;
using Xunit;

namespace WorldView.Presentation.Tests.Scene;

/// <summary>
/// PRA-03 G2 FIX-01 独立审查 F-1：SnapshotSpatialIndex.GetEligibleEntries 的
/// Presentation 层直接单元测试（不经过 Desktop 的 SelectVisibleCandidates 间接路径）。
/// 全部预期由测试侧独立推导（直接列举合格项、测试侧 ordinal 排序、对象引用断言），
/// 不调用生产 BuildEligibleEntries / 索引查询实现。
/// </summary>
public sealed class SnapshotSpatialIndexEligibleEntriesTests
{
    private static readonly Guid ProjectId = new("20212223-2425-2627-2829-2a2b2c2d2e2f");
    private static readonly Guid RevisionId = new("30313233-3435-3637-3839-3a3b3c3d3e3f");
    private const string SpatialReferenceId = "test.spatial-reference/v2";
    private const string DefinitionFingerprint = "aabbccddeeff00112233445566778899aabbccddeeff00112233445566778899";

    // ---------- 夹具（与 SnapshotSpatialIndexTests 同源的确定性构建，直接构造不经装配器排序约束） ----------

    private static PresentationContext Context()
        => TestContexts.Create(
            historicalTime: WorldView.Domain.Time.HistoricalTime.Epoch,
            viewportGeneration: 1,
            sceneAssemblerVersion: PresentationAssemblerVersions.ContentProjection);

    private static SceneSnapshot BuildSnapshot(params SceneLayer[] layers)
    {
        var context = Context();
        var mapIdentity = MapInitialStateContentIdentity.FromAuthoritativeRead(ProjectId, context.MapId, RevisionId);
        var spatialIdentity = SpatialReferenceDefinitionIdentity.FromValidatedDefinition(
            ProjectId, SpatialReferenceId, 2, DefinitionFingerprint);
        var identity = SceneContentIdentity.Compute(context, mapIdentity, spatialIdentity);
        return new SceneSnapshot(context, snapshotVersion: 1, layers, identity, mapIdentity, spatialIdentity);
    }

    private static SceneSnapshot ContentSnapshot(params SceneItem[] items)
        => BuildSnapshot(new SceneLayer(SceneLayerIds.MapGeometry, 1, items));

    /// <summary>经真实装配器构建 SCID/1 空白快照（与 SnapshotSpatialIndexTests 同源夹具）。</summary>
    private static SceneSnapshot AssembleBlankSnapshot()
    {
        var context = TestContexts.Create();
        var assembly = new SceneAssembler().Assemble(
            context,
            PresentationResult<BlankSceneContent>.Completed(
                context.Fingerprint, PresentationSubsystems.BlankScene, PresentationResultSchemas.BlankScene,
                new BlankSceneContent(new BlankBackgroundItem(
                    SceneItemIds.BlankBackground, NeutralBackgroundTokens.BuiltinNeutralV1))),
            null,
            candidateSnapshotVersion: 1);
        Assert.True(assembly.Success, assembly.Diagnostic);
        return assembly.Snapshot!;
    }

    /// <summary>经真实装配器构建 SCID/2 内容快照（背景层 + MapGeometry 层）。</summary>
    private static SceneSnapshot AssembleContentSnapshot(params SceneItem[] items)
    {
        var context = Context();
        var mapIdentity = MapInitialStateContentIdentity.FromAuthoritativeRead(ProjectId, context.MapId, RevisionId);
        var spatialIdentity = SpatialReferenceDefinitionIdentity.FromValidatedDefinition(
            ProjectId, SpatialReferenceId, 2, DefinitionFingerprint);
        var identity = SceneContentIdentity.Compute(context, mapIdentity, spatialIdentity);
        var content = PresentationResult<ContentSceneProjection>.Completed(
            context.Fingerprint, PresentationSubsystems.ContentScene, PresentationResultSchemas.ContentScene,
            new ContentSceneProjection(identity, mapIdentity, spatialIdentity, items));
        var background = PresentationResult<BlankSceneContent>.Completed(
            context.Fingerprint, PresentationSubsystems.BlankScene, PresentationResultSchemas.BlankScene,
            new BlankSceneContent(new BlankBackgroundItem(
                SceneItemIds.BlankBackground, NeutralBackgroundTokens.BuiltinNeutralV1)));
        var result = new SceneAssembler().AssembleContent(
            context, background, content, mapIdentity, spatialIdentity, candidateSnapshotVersion: 1);
        Assert.True(result.Success, result.Diagnostic);
        return Assert.IsType<SceneSnapshot>(result.Snapshot);
    }

    /// <summary>fill-only polygon：RenderBounds 精确等于几何范围，便于独立推导预期。</summary>
    private static ScenePolygonItem Polygon(string objectIdTail, string componentIdTail, double minX, double minY, double maxX, double maxY)
        => new(
            new SceneItemSource(ProjectId, ObjectId(objectIdTail), ComponentId(componentIdTail), RevisionId, "landmass"),
            new[] { new ScenePolygonRings(new[] { new SceneRing(new[]
            {
                new ScenePoint(minX, minY), new ScenePoint(maxX, minY),
                new ScenePoint(maxX, maxY), new ScenePoint(minX, maxY),
            }) }) },
            new SceneStyle(fillColor: new SceneColor(10, 20, 30, 255), strokeColor: null, strokeWidth: 0, markerRadius: 0));

    private static ScenePointItem Point(string objectIdTail, string componentIdTail, double x, double y)
        => new(
            new SceneItemSource(ProjectId, ObjectId(objectIdTail), ComponentId(componentIdTail), RevisionId, "point_of_interest"),
            new ScenePoint(x, y),
            new SceneStyle(fillColor: new SceneColor(200, 10, 10, 255), strokeColor: null, strokeWidth: 0, markerRadius: 1.0));

    private static SceneLineItem Line(string objectIdTail, string componentIdTail, double x0, double y0, double x1, double y1)
        => new(
            new SceneItemSource(ProjectId, ObjectId(objectIdTail), ComponentId(componentIdTail), RevisionId, "river"),
            new[] { new ScenePolyline(new[] { new ScenePoint(x0, y0), new ScenePoint(x1, y1) }) },
            new SceneStyle(fillColor: null, strokeColor: new SceneColor(0, 90, 200, 255), strokeWidth: 2, markerRadius: 0));

    private static Guid ObjectId(string tail) => Guid.Parse($"00000000-0000-0000-0000-{tail}");
    private static Guid ComponentId(string tail) => Guid.Parse($"10000000-0000-0000-0000-{tail}");

    /// <summary>
    /// 测试侧独立 oracle：直接扫描快照层结构推导合格 ItemId（ordinal 排序），
    /// 不调用任何生产候选构建逻辑。
    /// </summary>
    private static List<string> OracleEligibleItemIds(SceneSnapshot snapshot)
    {
        var result = new List<string>();
        foreach (var layer in snapshot.Layers)
        {
            if (!string.Equals(layer.LayerId, SceneLayerIds.MapGeometry, StringComparison.Ordinal))
                continue;
            foreach (var item in layer.Items)
            {
                if (item is not SceneContentItem content)
                    continue;
                if (content.RenderBounds.IsEmpty)
                    continue;
                result.Add(content.ItemId);
            }
        }
        return result.OrderBy(static id => id, StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// 通过反射将正式内容项的 RenderBounds 置为 SceneBounds.Empty。
    /// 仅测试手段：公开构造的 SceneContentItem 恒有非空 RenderBounds（构造期校验 +
    /// Expand 保持非空），资格规则中的空 RenderBounds 排除是防御分支，只能经由
    /// 反射注入触发；不修改生产实现。
    /// </summary>
    private static SceneContentItem WithEmptyRenderBounds(SceneContentItem item)
    {
        var field = typeof(SceneContentItem).GetField(
            "<RenderBounds>k__BackingField",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        field!.SetValue(item, SceneBounds.Empty);
        Assert.True(item.RenderBounds.IsEmpty);
        return item;
    }

    // ---------- 1/2：空白 SCID/1 与空内容 SCID/2 → 空集合 ----------

    [Fact]
    public void GetEligibleEntries_BlankScid1Snapshot_ReturnsEmpty()
    {
        var snapshot = AssembleBlankSnapshot();

        Assert.Equal(SceneContentIdentity.BlankSceneSchemaVersion, snapshot.ContentIdentity.IdentitySchemaVersion);
        Assert.Empty(SnapshotSpatialIndex.GetEligibleEntries(snapshot));
    }

    [Fact]
    public void GetEligibleEntries_EmptyScid2Snapshot_ReturnsEmpty()
    {
        var snapshot = AssembleContentSnapshot();

        Assert.Equal(SceneContentIdentity.CurrentSchemaVersion, snapshot.ContentIdentity.IdentitySchemaVersion);
        Assert.Empty(SnapshotSpatialIndex.GetEligibleEntries(snapshot));
    }

    // ---------- 3：正式 MapGeometry 内容正确返回 ----------

    [Fact]
    public void GetEligibleEntries_ReturnsFormalMapGeometryContent_WithExpectedEntryValues()
    {
        var point = Point("000000000001", "100000000001", 4, 8);
        var line = Line("000000000002", "100000000002", -10, -1, 30, 1);
        var polygon = Polygon("000000000003", "100000000003", -50, -70, 90, 120);
        var snapshot = ContentSnapshot(point, line, polygon);

        var entries = SnapshotSpatialIndex.GetEligibleEntries(snapshot);

        // 独立预期：恰好三个正式内容项，条目值由各 item 自身字段直接推导。
        Assert.Equal(3, entries.Count);
        foreach (var entry in entries)
        {
            var expected = Assert.IsAssignableFrom<SceneContentItem>(
                snapshot.Layers.Single(l => l.LayerId == SceneLayerIds.MapGeometry)
                    .Items.Single(i => i is SceneContentItem c && c.ItemId == entry.ItemId));
            Assert.Equal(expected.ItemId, entry.ItemId);
            Assert.Equal(expected.ContentFingerprint, entry.ContentFingerprint);
            Assert.Equal(expected.RenderBounds, entry.RenderBounds);
        }

        var pointEntry = entries.Single(e => e.ItemId == point.ItemId);
        Assert.Equal(point.RenderBounds, pointEntry.RenderBounds);
    }

    // ---------- 4：非 MapGeometry 层不进入候选 ----------

    [Fact]
    public void GetEligibleEntries_ExcludesItemsOutsideMapGeometryLayer()
    {
        var mapGeometryItem = Polygon("000000000001", "100000000001", 0, 0, 10, 10);
        var backgroundContentItem = Polygon("000000000002", "100000000002", -80, -80, 80, 80);
        var customLayerItem = Point("000000000003", "100000000003", 5, 5);
        var snapshot = BuildSnapshot(
            new SceneLayer(SceneLayerIds.Background, 0, new SceneItem[] { backgroundContentItem }),
            new SceneLayer("scene.layer.test.custom.v1", 2, new SceneItem[] { customLayerItem }),
            new SceneLayer(SceneLayerIds.MapGeometry, 1, new SceneItem[] { mapGeometryItem }));

        var entries = SnapshotSpatialIndex.GetEligibleEntries(snapshot);

        var entry = Assert.Single(entries);
        Assert.Equal(mapGeometryItem.ItemId, entry.ItemId);
        Assert.DoesNotContain(entries, e => ReferenceEquals(e.Item, backgroundContentItem));
        Assert.DoesNotContain(entries, e => ReferenceEquals(e.Item, customLayerItem));
    }

    // ---------- 5：非 SceneContentItem（presentation-only）不进入候选 ----------

    [Fact]
    public void GetEligibleEntries_ExcludesPresentationOnlyItems()
    {
        var eligiblePoint = Point("000000000001", "100000000001", 0, 0);
        var blankBackground = new BlankBackgroundItem(
            SceneItemIds.BlankBackground, NeutralBackgroundTokens.BuiltinNeutralV1);
        var snapshot = ContentSnapshot(eligiblePoint, blankBackground);

        var entries = SnapshotSpatialIndex.GetEligibleEntries(snapshot);

        var entry = Assert.Single(entries);
        Assert.Same(eligiblePoint, entry.Item);
        Assert.DoesNotContain(entries, e => e.ItemId == SceneItemIds.BlankBackground);
    }

    // ---------- 6：空 RenderBounds 不进入候选 ----------

    [Fact]
    public void GetEligibleEntries_ExcludesItemsWithEmptyRenderBounds()
    {
        var eligible = Polygon("000000000001", "100000000001", 0, 0, 10, 10);
        var emptyRenderBounds = WithEmptyRenderBounds(
            Polygon("000000000002", "100000000002", -5, -5, 5, 5));
        var snapshot = ContentSnapshot(eligible, emptyRenderBounds);

        var entries = SnapshotSpatialIndex.GetEligibleEntries(snapshot);

        var entry = Assert.Single(entries);
        Assert.Equal(eligible.ItemId, entry.ItemId);
        Assert.DoesNotContain(entries, e => ReferenceEquals(e.Item, emptyRenderBounds));
    }

    // ---------- 7：结果按 ItemId ordinal 排序 ----------

    [Fact]
    public void GetEligibleEntries_OrdersByItemIdOrdinal_IndependentOfInsertionOrder()
    {
        // 故意以非 ordinal 顺序创建 point / polygon / line；
        // kind 前缀的 ordinal 序为 line < point < polygon。
        var point = Point("000000000001", "100000000001", 0, 0);
        var polygon = Polygon("000000000002", "100000000002", -5, -5, 5, 5);
        var line = Line("000000000003", "100000000003", -10, -1, 10, 1);
        var point2 = Point("000000000004", "100000000004", 1, 1);
        var snapshot = ContentSnapshot(point, polygon, line, point2);

        // 测试侧独立 oracle 排序，不调用生产候选构建逻辑。
        var expectedOrder = new[] { point.ItemId, polygon.ItemId, line.ItemId, point2.ItemId }
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();

        var actualOrder = SnapshotSpatialIndex.GetEligibleEntries(snapshot)
            .Select(e => e.ItemId).ToArray();

        Assert.Equal(4, actualOrder.Length);
        Assert.Equal(expectedOrder, actualOrder);
        Assert.Equal(actualOrder, actualOrder.OrderBy(id => id, StringComparer.Ordinal).ToArray());

        // 打乱插入顺序重建快照 → 顺序不变。
        var shuffled = ContentSnapshot(point2, line, polygon, point);
        Assert.Equal(expectedOrder, SnapshotSpatialIndex.GetEligibleEntries(shuffled)
            .Select(e => e.ItemId).ToArray());
    }

    // ---------- 8：Entry.Item 引用传入 Snapshot 中的原始对象 ----------

    [Fact]
    public void GetEligibleEntries_ItemReferences_PointToThePassedSnapshotObjects()
    {
        // 内容相等但实例不同（同 source → 同 ItemId；独立构造 → 不同引用）。
        var rings = new[] { new ScenePolygonRings(new[] { new SceneRing(new[]
        {
            new ScenePoint(0, 0), new ScenePoint(10, 0), new ScenePoint(10, 10), new ScenePoint(0, 10),
        }) }) };
        var style = new SceneStyle(fillColor: new SceneColor(10, 20, 30, 255), strokeColor: null, strokeWidth: 0, markerRadius: 0);
        var source = new SceneItemSource(ProjectId, ObjectId("000000000001"), ComponentId("100000000001"), RevisionId, "landmass");
        var itemInOtherSnapshot = new ScenePolygonItem(source, rings, style);
        var itemInPassedSnapshot = new ScenePolygonItem(source, rings, style);
        Assert.Equal(itemInOtherSnapshot.ItemId, itemInPassedSnapshot.ItemId);
        Assert.NotSame(itemInOtherSnapshot, itemInPassedSnapshot);

        var otherSnapshot = ContentSnapshot(itemInOtherSnapshot);
        var passedSnapshot = ContentSnapshot(itemInPassedSnapshot);
        Assert.NotSame(otherSnapshot, passedSnapshot);

        var entries = SnapshotSpatialIndex.GetEligibleEntries(passedSnapshot);

        var entry = Assert.Single(entries);
        Assert.Same(itemInPassedSnapshot, entry.Item);
        Assert.NotSame(itemInOtherSnapshot, entry.Item);
        // 全部条目的 Item 引用都能在传入 Snapshot 的 MapGeometry 层中原样找到（引用相等）。
        var passedItems = passedSnapshot.Layers.Single(l => l.LayerId == SceneLayerIds.MapGeometry).Items;
        Assert.All(entries, e => Assert.Contains(passedItems, i => ReferenceEquals(i, e.Item)));
    }

    // ---------- 9：null 参数抛出 ArgumentNullException ----------

    [Fact]
    public void GetEligibleEntries_NullSnapshot_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => SnapshotSpatialIndex.GetEligibleEntries(null!));
    }

    // ---------- 交叉验证：资格规则与测试侧 oracle 一致（混合夹具） ----------

    [Fact]
    public void GetEligibleEntries_MatchesTestSideOracle_OnMixedFixture()
    {
        var eligiblePoint = Point("000000000001", "100000000001", 0, 0);
        var eligiblePolygon = Polygon("000000000002", "100000000002", -50, -50, 50, 50);
        var blankBackground = new BlankBackgroundItem(
            SceneItemIds.BlankBackground, NeutralBackgroundTokens.BuiltinNeutralV1);
        var emptyRenderBounds = WithEmptyRenderBounds(
            Line("000000000003", "100000000003", -1, -1, 1, 1));
        var backgroundContent = Polygon("000000000004", "100000000004", -80, -80, 80, 80);
        var snapshot = BuildSnapshot(
            new SceneLayer(SceneLayerIds.Background, 0, new SceneItem[] { backgroundContent }),
            new SceneLayer(SceneLayerIds.MapGeometry, 1,
                new SceneItem[] { eligiblePoint, blankBackground, emptyRenderBounds, eligiblePolygon }));

        var entries = SnapshotSpatialIndex.GetEligibleEntries(snapshot);

        Assert.Equal(
            OracleEligibleItemIds(snapshot),
            entries.Select(e => e.ItemId).ToList());
        Assert.Equal(new[] { eligiblePoint.ItemId, eligiblePolygon.ItemId }, entries.Select(e => e.ItemId));
    }
}
