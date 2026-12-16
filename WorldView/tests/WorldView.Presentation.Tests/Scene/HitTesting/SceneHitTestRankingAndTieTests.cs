using System;
using System.Collections.Generic;
using System.Linq;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Scene.HitTesting;
using Xunit;

namespace WorldView.Presentation.Tests.Scene.HitTesting;

/// <summary>
/// G3 候选聚合与确定性排序（V0.3 §3 / §4.3 / §10.3；V0.1 §12.5 确定性部分）。
/// 排序键全部由独立构造的夹具逐条钉住；permutation 不变性、重复运行确定性、
/// 失败传播（成功候选不掩盖失败候选）均覆盖。
/// </summary>
public sealed class SceneHitTestRankingAndTieTests
{
    private static readonly SceneHitQueryScalars Scalars = new(Zoom: 1, RenderScaling: 1, CameraX: 0, CameraY: 0, ViewportWidth: 800, ViewportHeight: 800);

    private static SceneHitCandidate EvaluateOne(SceneContentItem item, double px = 0, double py = 0, double tolerance = 6.0)
    {
        var evaluation = SceneHitEvaluator.EvaluateItem(item, new ScenePoint(px, py), tolerance, Scalars);
        Assert.Null(evaluation.Failure);
        return Assert.IsType<SceneHitCandidate>(evaluation.Candidate);
    }

    // ---------- 键 1：Exact 先于 Near ----------

    [Fact]
    public void ExactBeatsNear_AtSameLocation()
    {
        var polygon = SceneHitFixtures.PolygonItem(SceneHitFixtures.FillOnly(), SceneHitFixtures.Polygon(SceneHitFixtures.Ring(
            new ScenePoint(-5, -5), new ScenePoint(5, -5), new ScenePoint(5, 5), new ScenePoint(-5, 5))));
        // 线端点 (−11.5,0)：查询 (−5,0) → d = 6.5，footprint = 6.0 ≤ T → Near。
        var line = SceneHitFixtures.LineItem(SceneHitFixtures.StrokeOnly(1.0),
            SceneHitFixtures.Polyline(new ScenePoint(-20, 0), new ScenePoint(-11.5, 0)));
        var snapshot = SceneHitFixtures.Snapshot(line, polygon);
        var ranked = SceneHitRanking.Rank(new[] { EvaluateOne(line, -5, 0), EvaluateOne(polygon, -5, 0) }, snapshot);
        Assert.Equal(2, ranked.Count);
        Assert.Same(polygon, ranked[0].Item); // Exact（PolygonFill）压倒 Near（LineStrokeBand）
        Assert.Equal(SceneHitClass.Exact, ranked[0].RepresentativeEvidence.Class);
        Assert.Equal(1, ranked[0].Rank);
        Assert.Equal(2, ranked[1].Rank);
    }

    // ---------- 键 2：Visual Stack —— Point > Line > Polygon（全重叠） ----------

    [Fact]
    public void CrossFamilyOverlap_PointOverLineOverPolygon()
    {
        var polygon = SceneHitFixtures.PolygonItem(SceneHitFixtures.FillOnly(), SceneHitFixtures.Polygon(SceneHitFixtures.Ring(
            new ScenePoint(-5, -5), new ScenePoint(5, -5), new ScenePoint(5, 5), new ScenePoint(-5, 5))));
        var line = SceneHitFixtures.LineItem(SceneHitFixtures.StrokeOnly(1.0),
            SceneHitFixtures.Polyline(new ScenePoint(-10, 0), new ScenePoint(10, 0)));
        var point = SceneHitFixtures.PointItem(0, 0, SceneHitFixtures.PointFillOnly(1.0));
        var snapshot = SceneHitFixtures.Snapshot(polygon, line, point);
        var ranked = SceneHitRanking.Rank(new[] { EvaluateOne(polygon), EvaluateOne(line), EvaluateOne(point) }, snapshot);
        Assert.Equal(new[] { 0, 1, 2 }, ranked.Select(c => Array.IndexOf(new SceneContentItem[] { point, line, polygon }, c.Item)));
        Assert.Equal(new[] { 1, 2, 3 }, ranked.Select(c => c.Rank));
    }

    // ---------- 键 3：层 Order 高者先；同 Order 层按集合顺序（后收集 = 后绘制 = 高） ----------

    [Fact]
    public void HigherLayerOrder_RanksFirst()
    {
        var lowLayerPoint = SceneHitFixtures.PointItem(0, 0, SceneHitFixtures.PointFillOnly(1.0));
        var highLayerPoint = SceneHitFixtures.PointItem(0, 0, SceneHitFixtures.PointFillOnly(1.0));
        var snapshot = SceneHitFixtures.SnapshotLayers(
            new SceneLayer(SceneLayerIds.MapGeometry, 1, new SceneItem[] { highLayerPoint }),
            new SceneLayer(SceneLayerIds.MapGeometry, 9, new SceneItem[] { lowLayerPoint }));
        var ranked = SceneHitRanking.Rank(new[] { EvaluateOne(lowLayerPoint), EvaluateOne(highLayerPoint) }, snapshot);
        Assert.Same(lowLayerPoint, ranked[0].Item); // Order=9 层后绘制 → 高
        Assert.Same(highLayerPoint, ranked[1].Item);
    }

    [Fact]
    public void EqualOrderLayers_CollectionOrderDecides_LaterCollectedTop()
    {
        var firstCollected = SceneHitFixtures.PointItem(0, 0, SceneHitFixtures.PointFillOnly(1.0));
        var laterCollected = SceneHitFixtures.PointItem(0, 0, SceneHitFixtures.PointFillOnly(1.0));
        var snapshot = SceneHitFixtures.SnapshotLayers(
            new SceneLayer(SceneLayerIds.MapGeometry, 7, new SceneItem[] { firstCollected }),
            new SceneLayer(SceneLayerIds.MapGeometry, 7, new SceneItem[] { laterCollected }));
        var ranked = SceneHitRanking.Rank(new[] { EvaluateOne(firstCollected), EvaluateOne(laterCollected) }, snapshot);
        Assert.Same(laterCollected, ranked[0].Item); // R2-04：后收集层后绘制 → 高
        Assert.Same(firstCollected, ranked[1].Item);
    }

    [Fact]
    public void WithinLayer_LaterItemIndexRanksFirst()
    {
        var first = SceneHitFixtures.PointItem(0, 0, SceneHitFixtures.PointFillOnly(1.0));
        var second = SceneHitFixtures.PointItem(0, 0, SceneHitFixtures.PointFillOnly(1.0));
        var snapshot = SceneHitFixtures.Snapshot(first, second);
        var ranked = SceneHitRanking.Rank(new[] { EvaluateOne(first), EvaluateOne(second) }, snapshot);
        Assert.Same(second, ranked[0].Item);
        Assert.Same(first, ranked[1].Item);
    }

    // ---------- 键 4/5：footprint 距离与 ItemId ordinal 决胜 ----------

    [Fact]
    public void DrawOrderBeatsDistanceWithinFamily_PerkContractKeyOrder()
    {
        // §3 键序：键 3（绘制序）先于键 4（footprint 距离）。同一层内 index 1 的远项
        // 压倒 index 0 的近项（两者均 Near）。
        var closer = SceneHitFixtures.PointItem(-5, 0, SceneHitFixtures.PointFillOnly(1.0)); // 查询 (−3,0)：d=2 → Near 距 1
        var farther = SceneHitFixtures.PointItem(4, 0, SceneHitFixtures.PointFillOnly(1.0)); // 查询 (−3,0)：d=7 → Near 距 6
        var snapshot = SceneHitFixtures.Snapshot(closer, farther);
        var ranked = SceneHitRanking.Rank(new[] { EvaluateOne(closer, -3, 0), EvaluateOne(farther, -3, 0) }, snapshot);
        Assert.Same(farther, ranked[0].Item); // 键 3：层内靠后者先（绘制序压倒距离）
        Assert.Same(closer, ranked[1].Item);
        Assert.Equal(6, ranked[0].RepresentativeEvidence.FootprintDistanceMapUnits, 12);
        Assert.Equal(1, ranked[1].RepresentativeEvidence.FootprintDistanceMapUnits, 12);
    }

    [Fact]
    public void Comparator_FootprintDistance_And_ItemIdOrdinal_AreFinalTiebreaks()
    {
        // 键 4/5 在快照支撑的候选间不可达（每项占据唯一绘制序槽位），在比较器层面直接钉住：
        // 键 1–3 全平手时，较小 footprint 距离优先；距离再平手时 ItemId ordinal 升序。
        var firstPoint = SceneHitFixtures.PointItem(0, 0, SceneHitFixtures.PointFillOnly(1.0));
        var secondPoint = SceneHitFixtures.PointItem(10, 0, SceneHitFixtures.PointFillOnly(1.0));

        // 键 4：同类（Near）+ 合成同键 → 距离 1 压倒距离 3。
        var distanceNear = EvaluateOne(firstPoint, 2, 0);  // d = 2 → Near 距 1
        var distanceFar = EvaluateOne(secondPoint, 14, 0); // d = 4 → Near 距 3
        var keys = new System.Collections.Generic.Dictionary<SceneContentItem, (int, int)>(
            System.Collections.Generic.ReferenceEqualityComparer.Instance)
        {
            [firstPoint] = (0, 0),
            [secondPoint] = (0, 0),
        };
        Assert.True(SceneHitRanking.Compare(distanceNear, distanceFar, keys) < 0);
        Assert.True(SceneHitRanking.Compare(distanceFar, distanceNear, keys) > 0);

        // 键 5：距离也平手（两 Near 距 1）→ ItemId ordinal 升序。
        var tieA = EvaluateOne(firstPoint, 2, 0);  // Near 距 1
        var tieB = EvaluateOne(secondPoint, 8, 0); // d = 2 → Near 距 1
        if (string.CompareOrdinal(tieA.ItemId, tieB.ItemId) > 0)
            (tieA, tieB) = (tieB, tieA);
        Assert.True(SceneHitRanking.Compare(tieA, tieB, keys) < 0);
        Assert.True(SceneHitRanking.Compare(tieB, tieA, keys) > 0);
        Assert.Equal(0, SceneHitRanking.Compare(tieA, tieA, keys));
    }

    // ---------- 枚举顺序无关 + 重复运行确定性 ----------

    [Fact]
    public void EnumerationPermutation_DoesNotChangeResult()
    {
        var polygon = SceneHitFixtures.PolygonItem(SceneHitFixtures.FillOnly(), SceneHitFixtures.Polygon(SceneHitFixtures.Ring(
            new ScenePoint(-5, -5), new ScenePoint(5, -5), new ScenePoint(5, 5), new ScenePoint(-5, 5))));
        var line = SceneHitFixtures.LineItem(SceneHitFixtures.StrokeOnly(1.0),
            SceneHitFixtures.Polyline(new ScenePoint(-10, 0), new ScenePoint(10, 0)));
        var point = SceneHitFixtures.PointItem(0, 0, SceneHitFixtures.PointFillOnly(1.0));
        var snapshot = SceneHitFixtures.Snapshot(polygon, line, point);
        var candidates = new[] { EvaluateOne(polygon), EvaluateOne(line), EvaluateOne(point) };

        var expected = SceneHitRanking.Rank(candidates, snapshot).Select(c => c.ItemId).ToArray();
        Assert.Equal(expected, SceneHitRanking.Rank(candidates.Reverse(), snapshot).Select(c => c.ItemId).ToArray());
        Assert.Equal(expected, SceneHitRanking.Rank(candidates.Take(1).Concat(candidates.Skip(2)).Concat(candidates.Skip(1).Take(1)), snapshot).Select(c => c.ItemId).ToArray());
    }

    [Fact]
    public void RepeatedRuns_ProduceIdenticalRankedList()
    {
        var polygon = SceneHitFixtures.PolygonItem(SceneHitFixtures.FillOnly(), SceneHitFixtures.Polygon(SceneHitFixtures.Ring(
            new ScenePoint(-5, -5), new ScenePoint(5, -5), new ScenePoint(5, 5), new ScenePoint(-5, 5))));
        var point = SceneHitFixtures.PointItem(0, 0, SceneHitFixtures.PointFillOnly(1.0));
        var snapshot = SceneHitFixtures.Snapshot(polygon, point);
        var candidates = new[] { EvaluateOne(polygon), EvaluateOne(point) };
        for (var run = 0; run < 5; run++)
        {
            var ranked = SceneHitRanking.Rank(candidates, snapshot);
            Assert.Equal(new[] { 1, 2 }, ranked.Select(c => c.Rank).ToArray());
            Assert.Equal(point.ItemId, ranked[0].ItemId);
            Assert.Equal(polygon.ItemId, ranked[1].ItemId);
            Assert.All(ranked, c => Assert.Single(c.Evidence));
        }
    }

    // ---------- 单 ItemId 不变式 ----------

    [Fact]
    public void DuplicateItemIdCandidates_AreRejected()
    {
        var point = SceneHitFixtures.PointItem(0, 0, SceneHitFixtures.PointFillOnly(1.0));
        var snapshot = SceneHitFixtures.Snapshot(point);
        var sameCandidate = EvaluateOne(point);
        Assert.Throws<InvalidOperationException>(() => SceneHitRanking.Rank(new[] { sameCandidate, sameCandidate }, snapshot));
    }

    // ---------- 聚合传播（§4.3） ----------

    [Fact]
    public void Aggregation_AnyFailure_MakesQueryIndeterminate_NoPartialCandidates()
    {
        var point = SceneHitFixtures.PointItem(0, 0, SceneHitFixtures.PointFillOnly(1.0));
        var snapshot = SceneHitFixtures.Snapshot(point);
        var successful = EvaluateOne(point);
        var syntheticFailure = new SceneHitCandidateFailure("scene.item.synthetic.v1", SceneHitCandidateFailureCategory.PolygonParityFailed, "injected");
        var evaluations = new[]
        {
            new SceneItemEvaluation(point, successful, null),
            new SceneItemEvaluation(point, null, syntheticFailure),
        };
        var (ranked, failures) = SceneHitRanking.Aggregate(evaluations, snapshot);
        Assert.Empty(ranked); // 成功候选绝不掩盖失败候选（无部分可选结果）
        Assert.Same(syntheticFailure, Assert.Single(failures));
    }

    [Fact]
    public void Aggregation_AllSuccessful_ProducesRankedCandidates()
    {
        var point = SceneHitFixtures.PointItem(0, 0, SceneHitFixtures.PointFillOnly(1.0));
        var polygon = SceneHitFixtures.PolygonItem(SceneHitFixtures.FillOnly(), SceneHitFixtures.Polygon(SceneHitFixtures.Ring(
            new ScenePoint(-5, -5), new ScenePoint(5, -5), new ScenePoint(5, 5), new ScenePoint(-5, 5))));
        var snapshot = SceneHitFixtures.Snapshot(polygon, point);
        var (ranked, failures) = SceneHitRanking.Aggregate(
            new SceneItemEvaluation[]
            {
                new(polygon, EvaluateOne(polygon), null),
                new(point, EvaluateOne(point), null),
            }, snapshot);
        Assert.Empty(failures);
        Assert.Equal(2, ranked.Count);
        Assert.Equal(point.ItemId, ranked[0].ItemId);
    }

    [Fact]
    public void Aggregation_NoCandidates_NoFailures_EmptyRankIsLegalNoHitShape()
    {
        var point = SceneHitFixtures.PointItem(0, 0, SceneHitFixtures.PointFillOnly(1.0));
        var snapshot = SceneHitFixtures.Snapshot(point);
        var farEvaluation = SceneHitEvaluator.EvaluateItem(point, new ScenePoint(500, 500), 6.0, Scalars);
        Assert.True(farEvaluation.NoCandidate); // 远离 + 排除裕度充足 ⇒ 合法无候选
        var (ranked, failures) = SceneHitRanking.Aggregate(new[] { farEvaluation }, snapshot);
        Assert.Empty(ranked);
        Assert.Empty(failures); // NoHit 仅在全部候选成功评估且无一命中时允许（§4.3 规则 7）
    }

    // ---------- 完全重叠项（同位置同形状）稳定排名 ----------

    [Fact]
    public void FullyOverlappingItems_StableDeterministicRanks()
    {
        var a = SceneHitFixtures.PointItem(0, 0, SceneHitFixtures.PointFillOnly(1.0));
        var b = SceneHitFixtures.PointItem(0, 0, SceneHitFixtures.PointFillOnly(1.0));
        var c = SceneHitFixtures.PointItem(0, 0, SceneHitFixtures.PointFillOnly(1.0));
        var snapshot = SceneHitFixtures.Snapshot(a, b, c);
        var candidates = new[] { EvaluateOne(c), EvaluateOne(a), EvaluateOne(b) };
        var firstRun = SceneHitRanking.Rank(candidates, snapshot).Select(x => x.ItemId).ToArray();
        for (var run = 0; run < 3; run++)
            Assert.Equal(firstRun, SceneHitRanking.Rank(candidates, snapshot).Select(x => x.ItemId).ToArray());
        // 同类同位同距 → 键 3 层内索引决胜：集合靠后者先（c, b, a）且跨运行不变。
        Assert.Equal(new[] { c.ItemId, b.ItemId, a.ItemId }, firstRun);
    }
}
