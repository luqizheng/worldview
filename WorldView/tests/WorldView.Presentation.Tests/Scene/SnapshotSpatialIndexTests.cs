using System;
using System.Collections.Generic;
using System.Linq;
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
/// PRA-03 G2：SnapshotSpatialIndex 行为测试（空白/空内容快照、RenderBounds 语义、
/// inclusive 查询、确定性顺序、独立线性 oracle 等价、精确快照身份绑定）。
/// 独立 oracle 直接扫描正式 SceneContentItem.RenderBounds，不调用生产索引查询实现。
/// </summary>
public sealed class SnapshotSpatialIndexTests
{
    private static readonly Guid ProjectId = new("20212223-2425-2627-2829-2a2b2c2d2e2f");
    private static readonly Guid RevisionId = new("30313233-3435-3637-3839-3a3b3c3d3e3f");
    private const string SpatialReferenceId = "test.spatial-reference/v2";
    private const string DefinitionFingerprint = "aabbccddeeff00112233445566778899aabbccddeeff00112233445566778899";

    private static PresentationContext Context(long generation = 1)
        => TestContexts.Create(
            historicalTime: WorldView.Domain.Time.HistoricalTime.Epoch,
            viewportGeneration: generation,
            sceneAssemblerVersion: PresentationAssemblerVersions.ContentProjection);

    private static PresentationContext BlankContext()
        => TestContexts.Create();

    private static MapInitialStateContentIdentity MapIdentity(Guid mapId)
        => MapInitialStateContentIdentity.FromAuthoritativeRead(ProjectId, mapId, RevisionId);

    private static SpatialReferenceDefinitionIdentity SpatialIdentity()
        => SpatialReferenceDefinitionIdentity.FromValidatedDefinition(
            ProjectId, SpatialReferenceId, 2, DefinitionFingerprint);

    private static PresentationResult<BlankSceneContent> Background(PresentationContext context)
        => PresentationResult<BlankSceneContent>.Completed(
            context.Fingerprint,
            PresentationSubsystems.BlankScene,
            PresentationResultSchemas.BlankScene,
            new BlankSceneContent(new BlankBackgroundItem(
                SceneItemIds.BlankBackground, NeutralBackgroundTokens.BuiltinNeutralV1)));

    private static SceneItemSource Source(Guid mapId, Guid objectId, Guid componentId)
        => new(mapId, objectId, componentId, RevisionId, ObjectTypeKeyOf(objectId));

    private static string ObjectTypeKeyOf(Guid objectId)
    {
        // 用 objectId 低位编码决定种类，便于固定夹具描述。
        return objectId.ToString()[^1] switch
        {
            '1' or '4' or '7' or 'a' or 'd' => "point_of_interest",
            '2' or '5' or '8' or 'b' or 'e' => "river",
            _ => "landmass",
        };
    }

    private static ScenePointItem Point(Guid mapId, Guid objectId, Guid componentId, double x, double y)
        => new(Source(mapId, objectId, componentId), new ScenePoint(x, y), BuiltinNeutralSceneStyles.PoiPoint);

    private static SceneLineItem Line(Guid mapId, Guid objectId, Guid componentId,
        double x0, double y0, double x1, double y1)
        => new(Source(mapId, objectId, componentId),
            new[] { new ScenePolyline(new[] { new ScenePoint(x0, y0), new ScenePoint(x1, y1) }) },
            BuiltinNeutralSceneStyles.RiverLine);

    private static ScenePolygonItem Polygon(Guid mapId, Guid objectId, Guid componentId,
        double minX, double minY, double maxX, double maxY)
        => new(Source(mapId, objectId, componentId),
            new[] { new ScenePolygonRings(new[] { new SceneRing(new[]
            {
                new ScenePoint(minX, minY), new ScenePoint(maxX, minY), new ScenePoint(maxX, maxY),
                new ScenePoint(minX, maxY),
            }) }) },
            BuiltinNeutralSceneStyles.LandmassPolygon);

    private static PresentationResult<ContentSceneProjection> Content(
        PresentationContext context,
        MapInitialStateContentIdentity mapIdentity,
        SpatialReferenceDefinitionIdentity spatialIdentity,
        IReadOnlyList<SceneItem> items)
    {
        var identity = SceneContentIdentity.Compute(context, mapIdentity, spatialIdentity);
        var payload = new ContentSceneProjection(identity, mapIdentity, spatialIdentity, items);
        return PresentationResult<ContentSceneProjection>.Completed(
            context.Fingerprint, PresentationSubsystems.ContentScene, PresentationResultSchemas.ContentScene, payload);
    }

    /// <summary>经真实装配器构建 SCID/2 内容快照（背景层 + MapGeometry 层；项须满足装配器确定性排序）。</summary>
    private static SceneSnapshot AssembleContentSnapshot(params SceneItem[] items)
    {
        var context = Context();
        var mapIdentity = MapIdentity(context.MapId);
        var spatialIdentity = SpatialIdentity();
        var result = new SceneAssembler().AssembleContent(
            context, Background(context), Content(context, mapIdentity, spatialIdentity, items),
            mapIdentity, spatialIdentity, candidateSnapshotVersion: 1);
        Assert.True(result.Success, result.Diagnostic);
        return Assert.IsType<SceneSnapshot>(result.Snapshot);
    }

    /// <summary>
    /// 直接构造不可变 SCID/2 快照（不经装配器确定性排序校验），
    /// 专供索引插入顺序/随机夹具使用；身份仍由真实 Compute 派生。
    /// </summary>
    private static SceneSnapshot BuildSnapshot(params SceneItem[] items)
    {
        var context = Context();
        var mapIdentity = MapIdentity(context.MapId);
        var spatialIdentity = SpatialIdentity();
        var identity = SceneContentIdentity.Compute(context, mapIdentity, spatialIdentity);
        return new SceneSnapshot(
            context, snapshotVersion: 1,
            new[] { new SceneLayer(SceneLayerIds.MapGeometry, 1, items) },
            identity, mapIdentity, spatialIdentity);
    }

    /// <summary>经真实装配器构建 SCID/1 空白快照。</summary>
    private static SceneSnapshot AssembleBlankSnapshot(long version = 1)
    {
        var context = BlankContext();
        var assembly = new SceneAssembler().Assemble(
            context,
            PresentationResult<BlankSceneContent>.Completed(
                context.Fingerprint, PresentationSubsystems.BlankScene, PresentationResultSchemas.BlankScene,
                new BlankSceneContent(new BlankBackgroundItem(
                    SceneItemIds.BlankBackground, NeutralBackgroundTokens.BuiltinNeutralV1))),
            null,
            version);
        Assert.True(assembly.Success, assembly.Diagnostic);
        return assembly.Snapshot!;
    }

    /// <summary>
    /// 独立线性 oracle：直接扫描正式内容层的 SceneContentItem.RenderBounds，
    /// 内联 inclusive 重叠判断（不调用 SceneBounds.Overlaps 与生产索引查询实现）。
    /// </summary>
    private static List<string> OracleQuery(SceneSnapshot snapshot, SceneBounds query)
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
                var bounds = content.RenderBounds;
                if (bounds.IsEmpty || query.IsEmpty)
                    continue;
                var overlaps = query.MinX <= bounds.MaxX && bounds.MinX <= query.MaxX
                    && query.MinY <= bounds.MaxY && bounds.MinY <= query.MaxY;
                if (overlaps)
                    result.Add(content.ItemId);
            }
        }
        return result.OrderBy(static id => id, StringComparer.Ordinal).ToList();
    }

    // ---------- SCID/1 / SCID/2 空场景 ----------

    [Fact]
    public void BlankScid1Snapshot_YieldsEmptyIndexAndEmptyQuery()
    {
        var snapshot = AssembleBlankSnapshot();
        var index = new SnapshotSpatialIndex(snapshot);

        Assert.Same(snapshot, index.SourceSnapshot);
        Assert.Equal(snapshot.ContentIdentity, index.ContentIdentity);
        Assert.Equal(0, index.Count);
        Assert.Empty(index.Query(snapshot, SceneBounds.FromCorners(-1e6, -1e6, 1e6, 1e6)));
        Assert.Empty(index.QueryAll(snapshot));
    }

    [Fact]
    public void EmptyContentScid2Snapshot_YieldsEmptyIndex()
    {
        var snapshot = AssembleContentSnapshot();
        var index = new SnapshotSpatialIndex(snapshot);

        Assert.Equal(0, index.Count);
        Assert.Empty(index.Query(snapshot, SceneBounds.FromCorners(-100, -100, 100, 100)));
    }

    [Fact]
    public void BackgroundItems_AreNeverIndexed()
    {
        // SCID/1 快照含背景层（presentation-only）；SCID/2 装配也带背景层。
        var blank = AssembleBlankSnapshot();
        var content = AssembleContentSnapshot(Point(
            Context().MapId, Guid.Parse("00000000-0000-0000-0000-000000000001"),
            Guid.Parse("10000000-0000-0000-0000-000000000001"), 4, 8));
        var blankIndex = new SnapshotSpatialIndex(blank);
        var contentIndex = new SnapshotSpatialIndex(content);

        Assert.DoesNotContain(blankIndex.Entries, e => e.ItemId == SceneItemIds.BlankBackground);
        Assert.Equal(1, contentIndex.Count);
        Assert.DoesNotContain(contentIndex.Entries, e => e.ItemId == SceneItemIds.BlankBackground);
    }

    // ---------- RenderBounds 语义 ----------

    [Fact]
    public void PointRenderBounds_CoverMarkerFootprint()
    {
        // PoiPoint: markerRadius 1.25 + stroke 0.30/2 = 1.40 保守边距。
        var snapshot = AssembleContentSnapshot(Point(
            Context().MapId, Guid.Parse("00000000-0000-0000-0000-000000000001"),
            Guid.Parse("10000000-0000-0000-0000-000000000001"), 4, 8));
        var entry = Assert.Single(new SnapshotSpatialIndex(snapshot).Entries);

        Assert.Equal(4 - 1.40, entry.RenderBounds.MinX, 9);
        Assert.Equal(8 - 1.40, entry.RenderBounds.MinY, 9);
        Assert.Equal(4 + 1.40, entry.RenderBounds.MaxX, 9);
        Assert.Equal(8 + 1.40, entry.RenderBounds.MaxY, 9);
    }

    [Fact]
    public void LongLineRenderBounds_CoverFullExtent()
    {
        var snapshot = AssembleContentSnapshot(Line(
            Context().MapId, Guid.Parse("00000000-0000-0000-0000-000000000002"),
            Guid.Parse("10000000-0000-0000-0000-000000000002"), 0, 0, 10000, 0));
        var entry = Assert.Single(new SnapshotSpatialIndex(snapshot).Entries);

        // RiverLine: stroke 0.55 → margin 0.275。
        Assert.Equal(-0.275, entry.RenderBounds.MinX, 9);
        Assert.Equal(10000 + 0.275, entry.RenderBounds.MaxX, 9);
        Assert.Equal(-0.275, entry.RenderBounds.MinY, 9);
        Assert.Equal(0.275, entry.RenderBounds.MaxY, 9);
    }

    [Fact]
    public void LargePolygonRenderBounds_CoverFullExtent()
    {
        var snapshot = AssembleContentSnapshot(Polygon(
            Context().MapId, Guid.Parse("00000000-0000-0000-0000-000000000003"),
            Guid.Parse("10000000-0000-0000-0000-000000000003"), -500, -700, 900, 1200));
        var entry = Assert.Single(new SnapshotSpatialIndex(snapshot).Entries);

        // LandmassPolygon: stroke 0.35 → margin 0.175。
        Assert.Equal(-500 - 0.175, entry.RenderBounds.MinX, 9);
        Assert.Equal(1200 + 0.175, entry.RenderBounds.MaxY, 9);
        Assert.True(entry.RenderBounds.HasContent);
    }

    [Fact]
    public void IndexEntries_PreserveItemReferenceFingerprintAndRenderBounds()
    {
        var snapshot = AssembleContentSnapshot(
            Point(Context().MapId, Guid.Parse("00000000-0000-0000-0000-000000000001"),
                Guid.Parse("10000000-0000-0000-0000-000000000001"), 1, 1));
        var entry = Assert.Single(new SnapshotSpatialIndex(snapshot).Entries);

        Assert.Same(snapshot.Layers.Single(l => l.LayerId == SceneLayerIds.MapGeometry).Items[0], entry.Item);
        Assert.Equal(entry.Item.ItemId, entry.ItemId);
        Assert.Equal(entry.Item.ContentFingerprint, entry.ContentFingerprint);
        Assert.Equal(entry.Item.RenderBounds, entry.RenderBounds);
    }

    // ---------- inclusive 查询语义 ----------

    [Fact]
    public void Query_EdgeTouchingBounds_AreInclusive()
    {
        var mapId = Context().MapId;
        // 无描边 line 的 RenderBounds 精确等于几何范围；这里用描边 line 并按精确值查询。
        var snapshot = AssembleContentSnapshot(Line(
            mapId, Guid.Parse("00000000-0000-0000-0000-000000000002"),
            Guid.Parse("10000000-0000-0000-0000-000000000002"), 0, 0, 10, 10));
        var index = new SnapshotSpatialIndex(snapshot);
        var render = index.Entries[0].RenderBounds;

        // 查询矩形与 RenderBounds 恰好共享一条边 → 命中。
        var touchFromOutside = SceneBounds.FromCorners(render.MaxX, render.MinY, render.MaxX + 5, render.MaxY + 5);
        Assert.Contains(index.Entries[0].ItemId, index.Query(snapshot, touchFromOutside).Select(e => e.ItemId));

        // 稍微错开 → 不命中。
        var disjoint = SceneBounds.FromCorners(render.MaxX + 0.0001, render.MinY, render.MaxX + 5, render.MaxY + 5);
        Assert.Empty(index.Query(snapshot, disjoint));
    }

    [Fact]
    public void Query_SupportsContainmentOverlapDisjointAndEmptyQuery()
    {
        var mapId = Context().MapId;
        var snapshot = AssembleContentSnapshot(Line(
            mapId, Guid.Parse("00000000-0000-0000-0000-000000000002"),
            Guid.Parse("10000000-0000-0000-0000-000000000002"), 0, 0, 10, 10));
        var index = new SnapshotSpatialIndex(snapshot);
        var render = index.Entries[0].RenderBounds;
        var itemId = index.Entries[0].ItemId;

        // 包含。
        var containing = SceneBounds.FromCorners(render.MinX - 10, render.MinY - 10, render.MaxX + 10, render.MaxY + 10);
        Assert.Equal(new[] { itemId }, index.Query(snapshot, containing).Select(e => e.ItemId));

        // 部分重叠。
        var overlapping = SceneBounds.FromCorners(render.MinX - 1, render.MinY - 1, render.MinX + 0.1, render.MinY + 0.1);
        Assert.Equal(new[] { itemId }, index.Query(snapshot, overlapping).Select(e => e.ItemId));

        // 空查询矩形（SceneBounds.Empty）→ 空结果。
        Assert.Empty(index.Query(snapshot, SceneBounds.Empty));
    }

    // ---------- 独立 oracle 等价（固定 seed 随机夹具） ----------

    [Fact]
    public void Query_MatchesIndependentLinearOracle_OnDeterministicRandomFixture()
    {
        const int seed = 20261206;
        var random = new Random(seed);
        var mapId = Context().MapId;
        var items = new List<SceneItem>();
        var counter = 0;
        Guid NextComponentId()
        {
            counter++;
            return Guid.Parse($"10000000-0000-0000-0000-{counter:D12}");
        }
        Guid ObjectIdForKind(int kind, out Guid componentId)
        {
            counter++;
            componentId = NextComponentId();
            // ObjectId 末位编码种类，与 ObjectTypeKeyOf 保持一致。
            var suffix = kind switch { 0 => "1", 1 => "2", _ => "3" };
            return Guid.Parse($"00000000-0000-0000-0000-{counter:D11}{suffix}");
        }

        for (var i = 0; i < 150; i++)
        {
            var x = random.NextDouble() * 200 - 100;
            var y = random.NextDouble() * 200 - 100;
            var kind = i % 3;
            switch (kind)
            {
                case 0:
                    items.Add(Point(mapId, ObjectIdForKind(0, out var pc), pc, x, y));
                    break;
                case 1:
                    items.Add(Line(mapId, ObjectIdForKind(1, out var lc), lc,
                        x, y, x + random.NextDouble() * 30, y + random.NextDouble() * 30));
                    break;
                default:
                    var w = 0.5 + random.NextDouble() * 20;
                    var h = 0.5 + random.NextDouble() * 20;
                    items.Add(Polygon(mapId, ObjectIdForKind(2, out var gc), gc, x, y, x + w, y + h));
                    break;
            }
        }

        var snapshot = BuildSnapshot(items.ToArray());
        var index = new SnapshotSpatialIndex(snapshot);
        Assert.Equal(150, index.Count);

        for (var q = 0; q < 120; q++)
        {
            SceneBounds query;
            if (q % 17 == 0)
            {
                query = SceneBounds.Empty; // 空查询矩形
            }
            else if (q % 13 == 0)
            {
                query = SceneBounds.FromCorners(-1e9, -1e9, 1e9, 1e9); // 全量覆盖
            }
            else
            {
                var qx = random.NextDouble() * 400 - 200;
                var qy = random.NextDouble() * 400 - 200;
                query = SceneBounds.FromCorners(qx, qy, qx + random.NextDouble() * 40, qy + random.NextDouble() * 40);
            }

            var expected = OracleQuery(snapshot, query);
            var actual = index.Query(snapshot, query).Select(e => e.ItemId).ToList();
            Assert.Equal(expected, actual);
        }
    }

    // ---------- 确定性顺序 ----------

    [Fact]
    public void Query_ResultOrder_IsStableAcrossRebuildsAndInsertionOrders()
    {
        var mapId = Context().MapId;
        var point = Point(mapId, Guid.Parse("00000000-0000-0000-0000-000000000001"),
            Guid.Parse("10000000-0000-0000-0000-000000000001"), 0, 0);
        var line = Line(mapId, Guid.Parse("00000000-0000-0000-0000-000000000002"),
            Guid.Parse("10000000-0000-0000-0000-000000000002"), -20, -20, 20, 20);
        var polygon = Polygon(mapId, Guid.Parse("00000000-0000-0000-0000-000000000003"),
            Guid.Parse("10000000-0000-0000-0000-000000000003"), -5, -5, 5, 5);

        var forward = BuildSnapshot(point, line, polygon);
        var shuffled = BuildSnapshot(polygon, point, line);
        var indexA = new SnapshotSpatialIndex(forward);
        var indexB = new SnapshotSpatialIndex(shuffled);
        var indexA2 = new SnapshotSpatialIndex(forward);

        var query = SceneBounds.FromCorners(-100, -100, 100, 100);
        var orderA = indexA.Query(forward, query).Select(e => e.ItemId).ToList();
        var orderB = indexB.Query(shuffled, query).Select(e => e.ItemId).ToList();
        var orderA2 = indexA2.Query(forward, query).Select(e => e.ItemId).ToList();

        Assert.Equal(orderA, orderB);
        Assert.Equal(orderA, orderA2);
        Assert.Equal(orderA, orderA.OrderBy(id => id, StringComparer.Ordinal).ToList());

        // 小矩形只命中部分项时顺序同样稳定。
        var smallQuery = SceneBounds.FromCorners(-6, -6, 6, 6);
        var smallOrder = indexA.Query(forward, smallQuery).Select(e => e.ItemId).ToList();
        Assert.Equal(smallOrder, indexB.Query(shuffled, smallQuery).Select(e => e.ItemId).ToList());
        Assert.Equal(smallOrder, smallOrder.OrderBy(id => id, StringComparer.Ordinal).ToList());
    }

    [Fact]
    public void Query_NeverReturnsDuplicates()
    {
        var mapId = Context().MapId;
        var snapshot = BuildSnapshot(
            Point(mapId, Guid.Parse("00000000-0000-0000-0000-000000000001"),
                Guid.Parse("10000000-0000-0000-0000-000000000001"), 0, 0),
            Line(mapId, Guid.Parse("00000000-0000-0000-0000-000000000002"),
                Guid.Parse("10000000-0000-0000-0000-000000000002"), -10, -10, 10, 10),
            Polygon(mapId, Guid.Parse("00000000-0000-0000-0000-000000000003"),
                Guid.Parse("10000000-0000-0000-0000-000000000003"), -3, -3, 3, 3));
        var index = new SnapshotSpatialIndex(snapshot);
        var result = index.Query(snapshot, SceneBounds.FromCorners(-50, -50, 50, 50));

        Assert.Equal(3, result.Count);
        Assert.Equal(result.Count, result.Select(e => e.ItemId).Distinct(StringComparer.Ordinal).Count());
    }

    // ---------- 精确快照身份 ----------

    [Fact]
    public void Query_RejectsDifferentSnapshotReference_EvenWhenContentIdentityIsEqual()
    {
        // 相同上下文 + 相同内容 + 相同 source identity → 相同 SCID；
        // candidateSnapshotVersion 不同 → 两个不同 SceneSnapshot 对象。
        var context = Context();
        var mapIdentity = MapIdentity(context.MapId);
        var spatialIdentity = SpatialIdentity();
        var items = new[]
        {
            Point(context.MapId, Guid.Parse("00000000-0000-0000-0000-000000000001"),
                Guid.Parse("10000000-0000-0000-0000-000000000001"), 4, 8),
        };
        var content = Content(context, mapIdentity, spatialIdentity, items);
        var background = Background(context);
        var snapshotA = Assert.IsType<SceneSnapshot>(new SceneAssembler().AssembleContent(
            context, background, content, mapIdentity, spatialIdentity, candidateSnapshotVersion: 1).Snapshot);
        var snapshotB = Assert.IsType<SceneSnapshot>(new SceneAssembler().AssembleContent(
            context, background, content, mapIdentity, spatialIdentity, candidateSnapshotVersion: 7).Snapshot);

        Assert.NotSame(snapshotA, snapshotB);
        Assert.Equal(snapshotA.ContentIdentity, snapshotB.ContentIdentity); // SCID 相等
        Assert.NotEqual(snapshotA.SnapshotVersion, snapshotB.SnapshotVersion); // 仅 publisher lifecycle counter 不同

        var index = new SnapshotSpatialIndex(snapshotA);

        // 引用一致 → 可查询；SnapshotVersion 不参与身份。
        Assert.Equal(1, index.Query(snapshotA, SceneBounds.FromCorners(0, 0, 10, 10)).Count);

        // 对象引用不同 → 拒绝，即使 ContentIdentity 相同。
        Assert.Throws<InvalidOperationException>(() => index.Query(snapshotB, SceneBounds.FromCorners(0, 0, 10, 10)));
        Assert.Throws<InvalidOperationException>(() => index.QueryAll(snapshotB));
    }

    [Fact]
    public void Query_RejectsNullAndMismatchedContentIdentitySnapshots()
    {
        var snapshot = AssembleContentSnapshot(Point(
            Context().MapId, Guid.Parse("00000000-0000-0000-0000-000000000001"),
            Guid.Parse("10000000-0000-0000-0000-000000000001"), 4, 8));
        var index = new SnapshotSpatialIndex(snapshot);
        var blank = AssembleBlankSnapshot();

        Assert.Throws<ArgumentNullException>(() => index.Query(null!, SceneBounds.FromCorners(0, 0, 1, 1)));
        Assert.Throws<InvalidOperationException>(() => index.Query(blank, SceneBounds.FromCorners(0, 0, 1, 1)));
    }

    [Fact]
    public void SnapshotVersion_IsNeverPartOfIndexIdentityOrQueryResults()
    {
        var snapshot = AssembleContentSnapshot(Point(
            Context().MapId, Guid.Parse("00000000-0000-0000-0000-000000000001"),
            Guid.Parse("10000000-0000-0000-0000-000000000001"), 4, 8));
        var index = new SnapshotSpatialIndex(snapshot);

        // 索引公开面不含 SnapshotVersion 语义的任何成员；身份校验只依赖引用 + ContentIdentity。
        var indexProperties = typeof(SnapshotSpatialIndex).GetProperties().Select(p => p.Name).ToList();
        Assert.DoesNotContain("SnapshotVersion", indexProperties);

        var entry = Assert.Single(index.Query(snapshot, SceneBounds.FromCorners(-10, -10, 10, 10)));
        var entryProperties = typeof(SnapshotSpatialIndexEntry).GetProperties().Select(p => p.Name).ToList();
        Assert.DoesNotContain("SnapshotVersion", entryProperties);
        Assert.Equal(snapshot.ContentIdentity, index.ContentIdentity);
    }
}
