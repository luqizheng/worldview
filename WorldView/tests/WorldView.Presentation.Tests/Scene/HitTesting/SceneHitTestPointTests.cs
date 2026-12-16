using System;
using System.Collections.Generic;
using System.Linq;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Scene.HitTesting;
using Xunit;

namespace WorldView.Presentation.Tests.Scene.HitTesting;

/// <summary>
/// G3 Point 命中评估（V0.3 §2.1 六行风格表 + §7 风格组合夹具；V0.1 §12.4 Pt1–Pt8）。
/// 所有期望由 §12.1 独立 Oracle（精确圆盘/环带比较）计算——绝不调用生产评估器生成期望。
/// 闭区间语义逐边断言（d == r、d == r+w/2、d == r+w/2+T 全含）。
/// </summary>
public sealed class SceneHitTestPointTests
{
    private static readonly SceneHitQueryScalars Scalars = new(Zoom: 1, RenderScaling: 1, CameraX: 0, CameraY: 0, ViewportWidth: 800, ViewportHeight: 800);
    private const double Tolerance = 6.0;

    private static SceneItemEvaluation Evaluate(SceneContentItem item, double px, double py, double tolerance = Tolerance)
        => SceneHitEvaluator.EvaluateItem(item, new ScenePoint(px, py), tolerance, Scalars);

    // ---------- fill-only（dyadic r = 1.25） ----------

    [Fact]
    public void FillOnly_CenterAndInterior_ExactMarkerFill()
    {
        var item = SceneHitFixtures.PointItem(10, 10, SceneHitFixtures.PointFillOnly(1.25));
        foreach (var (px, py) in new[] { (10.0, 10.0), (10.5, 10.0), (10.5, 10.75) })
        {
            var evaluation = Evaluate(item, px, py);
            var candidate = Assert.IsType<SceneHitCandidate>(evaluation.Candidate);
            Assert.Equal(SceneHitClass.Exact, candidate.RepresentativeEvidence.Class);
            Assert.Equal(SceneHitRegion.MarkerFill, candidate.RepresentativeEvidence.Region);
            Assert.Equal(0, candidate.RepresentativeEvidence.FootprintDistanceMapUnits);
            Assert.Equal(SceneHitEvidenceSource.Fill, candidate.RepresentativeEvidence.Source);
            Assert.Equal(-1, candidate.RepresentativeEvidence.GeometryElementIndex);
            Assert.Equal(item.ItemId, candidate.ItemId);
        }
    }

    [Fact]
    public void FillOnly_FillEdgeInclusive()
    {
        var item = SceneHitFixtures.PointItem(0, 0, SceneHitFixtures.PointFillOnly(1.25));
        // d == r 精确（dyadic：P = (1.25, 0)）→ 闭区间 Exact。
        var onEdge = Evaluate(item, 1.25, 0);
        Assert.Equal(SceneHitClass.Exact, onEdge.Candidate!.RepresentativeEvidence.Class);
        Assert.Equal(0, onEdge.Candidate.RepresentativeEvidence.FootprintDistanceMapUnits);
    }

    [Fact]
    public void FillOnly_NearBandAndExactToleranceEdge()
    {
        var item = SceneHitFixtures.PointItem(0, 0, SceneHitFixtures.PointFillOnly(1.25));
        // r < d ≤ r + T：d = 2.25 → Near，FootprintDistance = d − r = 1。
        var near = Evaluate(item, 2.25, 0);
        Assert.Equal(SceneHitClass.Near, near.Candidate!.RepresentativeEvidence.Class);
        Assert.Equal(SceneHitRegion.MarkerFill, near.Candidate.RepresentativeEvidence.Region);
        Assert.Equal(1.0, near.Candidate.RepresentativeEvidence.FootprintDistanceMapUnits, 12);

        // d == r + T 精确（= 7.25）→ 含端 Near。
        var edge = Evaluate(item, 7.25, 0);
        Assert.Equal(SceneHitClass.Near, edge.Candidate!.RepresentativeEvidence.Class);
        Assert.Equal(6.0, edge.Candidate.RepresentativeEvidence.FootprintDistanceMapUnits, 12);

        // d > r + T（下一位 dyadic 值 7.5）→ 无候选。
        var beyond = Evaluate(item, 7.5, 0);
        Assert.True(beyond.NoCandidate);
    }

    // ---------- fill+stroke（r = 1.25, w = 0.5 ⇒ 圆盘 1.5；region 在 r 处拆分） ----------

    [Fact]
    public void FillPlusStroke_DiscExtendsToOuterRadius_RegionSplitsAtMarkerRadius()
    {
        var item = SceneHitFixtures.PointItem(0, 0, SceneHitFixtures.PointFillAndStroke(1.25, 0.5));
        // d = 1.3 ∈ (r, 1.5] → Exact/MarkerStrokeBand（V0.3 §7 fill+stroke 行）。
        var band = Evaluate(item, 1.3, 0);
        Assert.Equal(SceneHitClass.Exact, band.Candidate!.RepresentativeEvidence.Class);
        Assert.Equal(SceneHitRegion.MarkerStrokeBand, band.Candidate.RepresentativeEvidence.Region);
        Assert.Equal(0, band.Candidate.RepresentativeEvidence.FootprintDistanceMapUnits);

        // d == 1.5 精确 → 含端 Exact/MarkerStrokeBand。
        var outerEdge = Evaluate(item, 1.5, 0);
        Assert.Equal(SceneHitClass.Exact, outerEdge.Candidate!.RepresentativeEvidence.Class);
        Assert.Equal(SceneHitRegion.MarkerStrokeBand, outerEdge.Candidate.RepresentativeEvidence.Region);

        // d ≤ r → Exact/MarkerFill。
        var fillSide = Evaluate(item, 1.25, 0);
        Assert.Equal(SceneHitRegion.MarkerFill, fillSide.Candidate!.RepresentativeEvidence.Region);
        Assert.Equal(SceneHitEvidenceSource.Fill, fillSide.Candidate.RepresentativeEvidence.Source);
    }

    [Fact]
    public void FillPlusStroke_NearMeasuredFromTrueOuterEdge()
    {
        var item = SceneHitFixtures.PointItem(0, 0, SceneHitFixtures.PointFillAndStroke(1.25, 0.5));
        // d = 2.25 ∈ (1.5, 1.5+6] → Near，FootprintDistance = 0.75（从 1.5 量）。
        var near = Evaluate(item, 2.25, 0);
        Assert.Equal(SceneHitClass.Near, near.Candidate!.RepresentativeEvidence.Class);
        Assert.Equal(0.75, near.Candidate.RepresentativeEvidence.FootprintDistanceMapUnits, 12);
        Assert.Equal(SceneHitRegion.MarkerStrokeBand, near.Candidate.RepresentativeEvidence.Region);

        // d == 1.5 + 6 = 7.5 精确 → 含端 Near。
        var edge = Evaluate(item, 7.5, 0);
        Assert.Equal(6.0, edge.Candidate!.RepresentativeEvidence.FootprintDistanceMapUnits, 12);

        // 下一位 dyadic：d = 7.75 → 无候选。
        Assert.True(Evaluate(item, 7.75, 0).NoCandidate);
    }

    // ---------- stroke-only（r = 1.25, w = 0.5 ⇒ 环带 [1.0, 1.5]） ----------

    [Fact]
    public void StrokeOnly_BandEdgesAndMidband_ExactInclusive()
    {
        var item = SceneHitFixtures.PointItem(0, 0, SceneHitFixtures.PointStrokeOnly(1.25, 0.5));
        foreach (var d in new[] { 1.0, 1.25, 1.5 })
        {
            var evaluation = Evaluate(item, d, 0);
            var candidate = Assert.IsType<SceneHitCandidate>(evaluation.Candidate);
            Assert.Equal(SceneHitClass.Exact, candidate.RepresentativeEvidence.Class);
            Assert.Equal(SceneHitRegion.MarkerStrokeBand, candidate.RepresentativeEvidence.Region);
            Assert.Equal(0, candidate.RepresentativeEvidence.FootprintDistanceMapUnits);
            Assert.Equal(d, candidate.RepresentativeEvidence.BoundaryDistanceMapUnits!.Value, 12);
            Assert.Equal(SceneHitEvidenceSource.Stroke, candidate.RepresentativeEvidence.Source);
        }
    }

    [Fact]
    public void StrokeOnly_InnerHoleIsNotExact_NearFromInnerEdge()
    {
        var item = SceneHitFixtures.PointItem(0, 0, SceneHitFixtures.PointStrokeOnly(1.25, 0.5));
        // d = 0.75 < a = 1.0：绝不 Exact；0 < 1.0 − 0.75 = 0.25 ≤ T → Near/MarkerStrokeBand。
        var inner = Evaluate(item, 0.75, 0);
        var candidate = Assert.IsType<SceneHitCandidate>(inner.Candidate);
        Assert.Equal(SceneHitClass.Near, candidate.RepresentativeEvidence.Class);
        Assert.Equal(SceneHitRegion.MarkerStrokeBand, candidate.RepresentativeEvidence.Region);
        Assert.Equal(0.25, candidate.RepresentativeEvidence.FootprintDistanceMapUnits, 12);

        // 中心（d = 0）：同样来自内孔侧 → Near，FootprintDistance = 1.0。
        var center = Evaluate(item, 0, 0);
        Assert.Equal(SceneHitClass.Near, center.Candidate!.RepresentativeEvidence.Class);
        Assert.Equal(1.0, center.Candidate.RepresentativeEvidence.FootprintDistanceMapUnits, 12);

        // 内孔远侧（1.0 − d > T）：d = −5.5 → |d| = 5.5，1.0 − 5.5 < 0 → 其实是外侧……
        // 改用内孔深处不可达（a = 1.0, T = 6 ⇒ 内孔整个都在 Near 内）。取 T = 0.5 的窄容差查询：
        var narrowInner = SceneHitEvaluator.EvaluateItem(item, new ScenePoint(0, 0), 0.5, Scalars);
        Assert.True(narrowInner.NoCandidate); // 1.0 − 0 = 1.0 > 0.5 → 无候选
    }

    [Fact]
    public void StrokeOnly_OuterSideNear()
    {
        var item = SceneHitFixtures.PointItem(0, 0, SceneHitFixtures.PointStrokeOnly(1.25, 0.5));
        // d = 2.0：外距 2.0 − 1.5 = 0.5 → Near。
        var near = Evaluate(item, 2.0, 0);
        Assert.Equal(SceneHitClass.Near, near.Candidate!.RepresentativeEvidence.Class);
        Assert.Equal(0.5, near.Candidate.RepresentativeEvidence.FootprintDistanceMapUnits, 12);
        // d = 1.5 + 6 = 7.5 含端；7.5 下一位无候选。
        Assert.Equal(SceneHitClass.Near, Evaluate(item, 7.5, 0).Candidate!.RepresentativeEvidence.Class);
        Assert.True(Evaluate(item, 7.75, 0).NoCandidate);
    }

    // ---------- stroke-only w ≥ 2r（r = 1.25, w = 3 ⇒ [0, 2.75] = 全盘） ----------

    [Fact]
    public void StrokeOnly_WideStrokeDegeneratesToDisc_CenterExactByClosedConvention()
    {
        var item = SceneHitFixtures.PointItem(0, 0, SceneHitFixtures.PointStrokeOnly(1.25, 3.0));
        // 中心 d = 0：a = 0，闭区间约定 Exact（V0.3 §7）。
        var center = Evaluate(item, 0, 0);
        Assert.Equal(SceneHitClass.Exact, center.Candidate!.RepresentativeEvidence.Class);
        Assert.Equal(0, center.Candidate!.RepresentativeEvidence.FootprintDistanceMapUnits);

        // 半径 2.75 的盘分类：d = 2.75 Exact 含端；d = 3.25 Near 距 0.5；d = 8.75 Near 含端。
        Assert.Equal(SceneHitClass.Exact, Evaluate(item, 2.75, 0).Candidate!.RepresentativeEvidence.Class);
        var near = Evaluate(item, 3.25, 0);
        Assert.Equal(0.5, near.Candidate!.RepresentativeEvidence.FootprintDistanceMapUnits, 12);
        Assert.Equal(6.0, Evaluate(item, 8.75, 0).Candidate!.RepresentativeEvidence.FootprintDistanceMapUnits, 12);
        Assert.True(Evaluate(item, 9.0, 0).NoCandidate);
    }

    // ---------- 宽度正常换算 vs 换算失败（renderer 回落镜像） ----------

    [Fact]
    public void WidthConversionFailure_FillPlusStroke_FallsBackToFillDiscOnly()
    {
        // w = 1e50：logical 有限但 device 超 float.MaxValue ⇒ TryConvert 失败 ⇒ 渲染器只画 fill。
        var item = SceneHitFixtures.PointItem(0, 0, SceneHitFixtures.PointFillAndStroke(1.25, 1e50));
        // d = 2.25 > r = 1.25 且 ≤ r + T：Near，距离从 r 量 = 1.0（stroke 带不可达）。
        var near = Evaluate(item, 2.25, 0);
        var candidate = Assert.IsType<SceneHitCandidate>(near.Candidate);
        Assert.Equal(SceneHitClass.Near, candidate.RepresentativeEvidence.Class);
        Assert.Equal(SceneHitRegion.MarkerFill, candidate.RepresentativeEvidence.Region);
        Assert.Equal(1.0, candidate.RepresentativeEvidence.FootprintDistanceMapUnits, 12);
        // d = 1.2 ≤ r = 1.25：fill 盘内 → Exact/MarkerFill（stroke 未画）。
        Assert.Equal(SceneHitClass.Exact, Evaluate(item, 1.2, 0).Candidate!.RepresentativeEvidence.Class);
        Assert.Equal(SceneHitRegion.MarkerFill, Evaluate(item, 1.2, 0).Candidate!.RepresentativeEvidence.Region);
    }

    [Fact]
    public void WidthConversionFailure_StrokeOnly_RendersNothing_NoCandidate()
    {
        var item = SceneHitFixtures.PointItem(0, 0, SceneHitFixtures.PointStrokeOnly(1.25, 1e50));
        // 渲染器不画任何东西 ⇒ 任何查询点都无候选（renderer-mirroring skip，不是 Indeterminate）。
        foreach (var p in new[] { (0.0, 0.0), (1.25, 0.0), (5.0, 0.0), (100.0, 100.0) })
            Assert.True(Evaluate(item, p.Item1, p.Item2).NoCandidate);
    }

    // ---------- hairline 收窄（device 宽 0.0 ⇒ 0.5/(Zoom×RenderScaling) 带模型） ----------

    [Fact]
    public void HairlineNarrowing_AnalyticBandIsHalfDevicePixelNotMapWidth()
    {
        // zoom = 1e-40：r = 100（device 1e-38 正常换算），w = 1e-6（device 收窄到 0f → hairline）。
        var scalars = new SceneHitQueryScalars(Zoom: 1e-40, RenderScaling: 1, CameraX: 0, CameraY: 0, ViewportWidth: 800, ViewportHeight: 800);
        var item = SceneHitFixtures.PointItem(0, 0, SceneHitFixtures.PointStrokeOnly(100.0, 1e-6));
        var tolerance = 6.0 / 1e-40; // 6 DIP 换算（zoom 稳定语义）

        // 解析模型：带 [max(0, r−h), r+h]，h = 0.5/(1e-40) = 5e45 ⇒ 退化为全盘。
        // 若误用 map 宽 w/2 = 5e-7 的环带，d = 50 会落在「内孔」——两模型在此判然可分。
        var inner = SceneHitEvaluator.EvaluateItem(item, new ScenePoint(50, 0), tolerance, scalars);
        var candidate = Assert.IsType<SceneHitCandidate>(inner.Candidate);
        Assert.Equal(SceneHitClass.Exact, candidate.RepresentativeEvidence.Class);
        Assert.Equal(SceneHitRegion.MarkerStrokeBand, candidate.RepresentativeEvidence.Region);
        Assert.Equal(0, candidate.RepresentativeEvidence.FootprintDistanceMapUnits);
    }

    // ---------- 半径换算失败（renderer-mirroring skip）与零/极小半径 ----------

    [Fact]
    public void RadiusConversionFailure_RendersNothing_NoCandidate()
    {
        // r = 1e50 @ zoom 1：device 超 float.MaxValue ⇒ 渲染器跳过整项（fill/stroke 均不画）。
        var item = SceneHitFixtures.PointItem(0, 0, SceneHitFixtures.PointFillAndStroke(1e50, 1.0));
        foreach (var p in new[] { (0.0, 0.0), (1e50, 0.0) })
            Assert.True(Evaluate(item, p.Item1, p.Item2).NoCandidate);
    }

    [Fact]
    public void TinyRadius_NarrowedToZeroDevice_StillPaints()
    {
        // r = 1e-300 @ zoom 1：device 收窄为 0f——TryConvert 合法接受（V0.1 §5.5 行 3）⇒ 渲染器画半径 0 圆。
        var item = SceneHitFixtures.PointItem(0, 0, SceneHitFixtures.PointFillOnly(1e-300));
        // d = 1 ≤ r + T → Near，FootprintDistance = 1 − 1e-300。
        var near = Evaluate(item, 1.0, 0);
        var candidate = Assert.IsType<SceneHitCandidate>(near.Candidate);
        Assert.Equal(SceneHitClass.Near, candidate.RepresentativeEvidence.Class);
        Assert.Equal(1.0, candidate.RepresentativeEvidence.FootprintDistanceMapUnits, 12);
        // 中心 → Exact（d = 0 ≤ r，闭区间）。
        Assert.Equal(SceneHitClass.Exact, Evaluate(item, 0, 0).Candidate!.RepresentativeEvidence.Class);
    }

    // ---------- 无 fill 无 stroke（公开构造可达） ----------

    [Fact]
    public void NoFillNoStroke_PointItemsCannotExist_ConstructorGateDocumented()
    {
        // V0.3 §2.1 的「no fill + no stroke ⇒ nothing painted」行在 Point 族通过公开构造器
        // 不可达：SceneContentFingerprint.ComputePoint 强制 Point 项必须带 fill 或 stroke
        // （评估器的防御分支仍按该行实现，防御未知来源的类型扩展）。
        Assert.Throws<ArgumentException>(
            () => SceneHitFixtures.PointItem(0, 0, new SceneStyle(null, null, 0, 1.25)));
    }

    // ---------- Oracle 对照：期望距离全部由独立 Oracle 复算 ----------

    [Theory]
    [InlineData(0.0)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    [InlineData(2.25)]
    [InlineData(7.25)]
    [InlineData(7.5)]
    public void Oracle_CircleFootprint_AgreesWithClassification(double queryX)
    {
        var item = SceneHitFixtures.PointItem(0, 0, SceneHitFixtures.PointFillAndStroke(1.25, 0.5));
        var evaluation = Evaluate(item, queryX, 0);

        var exactDistance = SceneHitOracles.SquaredDistanceToPoint(new ScenePoint(queryX, 0), new ScenePoint(0, 0));
        const double r = 1.25;
        const double outer = 1.5;
        if (exactDistance.CompareToSquaredThreshold(outer * outer) <= 0)
        {
            var candidate = Assert.IsType<SceneHitCandidate>(evaluation.Candidate);
            Assert.Equal(SceneHitClass.Exact, candidate.RepresentativeEvidence.Class);
        }
        else if (exactDistance.CompareToSquaredThreshold((outer + Tolerance) * (outer + Tolerance)) <= 0)
        {
            var candidate = Assert.IsType<SceneHitCandidate>(evaluation.Candidate);
            Assert.Equal(SceneHitClass.Near, candidate.RepresentativeEvidence.Class);
            // Oracle 期望距离 = d − outer（精确 dyadic：d 在轴上，d − 1.5 精确）。
            Assert.Equal(queryX - outer, candidate.RepresentativeEvidence.FootprintDistanceMapUnits, 12);
        }
        else
        {
            Assert.True(evaluation.NoCandidate);
        }
    }

    // ---------- 候选形状：point 恒单证据 + 元素索引 −1 ----------

    [Fact]
    public void Candidate_CarriesSingleEvidenceWithElementIndexMinusOne()
    {
        var item = SceneHitFixtures.PointItem(3, 4, SceneHitFixtures.PointFillOnly(2.0));
        var candidate = Evaluate(item, 3, 4).Candidate!;
        Assert.Single(candidate.Evidence);
        Assert.Equal(-1, candidate.Evidence[0].GeometryElementIndex);
        Assert.Same(item, candidate.Item); // 引用同一性（V0.1 §4.4 规则 2）
        Assert.Equal(0, candidate.Rank);   // 排名前为 0
    }
}
