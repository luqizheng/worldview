using System;
using System.Collections.Generic;
using System.Linq;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Scene.HitTesting;
using Xunit;

namespace WorldView.Presentation.Tests.Scene.HitTesting;

/// <summary>
/// G3 Line 命中评估（V0.3 §2.2 capsule 足迹；V0.1 §12.3 L1–L10）。
/// 期望由独立 Oracle（精确 clamp 平方距离 vs h²/(h+T)² 阈值）复算——绝不调用生产评估器。
/// </summary>
public sealed class SceneHitTestLineTests
{
    private static readonly SceneHitQueryScalars Scalars = new(Zoom: 1, RenderScaling: 1, CameraX: 0, CameraY: 0, ViewportWidth: 800, ViewportHeight: 800);

    private static SceneItemEvaluation Evaluate(SceneContentItem item, double px, double py, double tolerance = 6.0)
        => SceneHitEvaluator.EvaluateItem(item, new ScenePoint(px, py), tolerance, Scalars);

    /// <summary>独立 Oracle：单项 capsule 分类（Exact/Near/无候选）+ 最近 part 索引。</summary>
    private static (SceneHitClass Class, int PartIndex, double FootprintDistance)? OracleClassify(
        SceneLineItem item, double px, double py, double halfWidth, double tolerance)
    {
        var queryPoint = new ScenePoint(px, py);
        SceneHitClass? bestClass = null;
        var bestDistance = double.MaxValue;
        var bestPart = -1;
        var bestFootprint = double.MaxValue;
        for (var partIndex = 0; partIndex < item.Parts.Count; partIndex++)
        {
            ExactSquaredDistance min = default;
            var first = true;
            var vertices = item.Parts[partIndex].Vertices;
            for (var i = 0; i + 1 < vertices.Count; i++)
            {
                var squared = SceneHitOracles.SquaredDistanceToPoint(queryPoint, vertices[i], vertices[i + 1]);
                if (first || squared.CompareTo(min) < 0)
                {
                    min = squared;
                    first = false;
                }
            }
            if (min.CompareToSquaredThreshold(halfWidth * halfWidth) <= 0)
            {
                (bestClass, bestPart, bestFootprint) = (SceneHitClass.Exact, partIndex, 0.0);
                break; // Exact 即最优（代表选择规则 1）
            }
            if (min.CompareToSquaredThreshold((halfWidth + tolerance) * (halfWidth + tolerance)) <= 0)
            {
                // ToApproximateDistance 已含唯一一次开方（= 距离）；不得再开方。
                var approx = min.ToApproximateDistance();
                if (approx < bestDistance)
                {
                    bestDistance = approx;
                    bestClass = SceneHitClass.Near;
                    bestPart = partIndex;
                    bestFootprint = approx - halfWidth;
                }
            }
        }
        return bestClass is null ? null : (bestClass.Value, bestPart, bestFootprint);
    }

    // ---------- L1：单段 ----------

    [Fact]
    public void SingleSegment_BodyExact_OutsideToleranceNoCandidate()
    {
        var item = SceneHitFixtures.LineItem(SceneHitFixtures.StrokeOnly(1.0), SceneHitFixtures.Polyline(new ScenePoint(0, 0), new ScenePoint(10, 0)));
        // 身体内：d = 0.3 ≤ h = 0.5 → Exact。
        var body = Evaluate(item, 5, 0.3);
        Assert.Equal(SceneHitClass.Exact, body.Candidate!.RepresentativeEvidence.Class);
        Assert.Equal(0, body.Candidate.RepresentativeEvidence.FootprintDistanceMapUnits);
        // d = 0.8 ∈ (0.5, 6.5] → Near 距 0.3。
        var near = Evaluate(item, 5, 0.8);
        Assert.Equal(SceneHitClass.Near, near.Candidate!.RepresentativeEvidence.Class);
        Assert.Equal(0.3, near.Candidate.RepresentativeEvidence.FootprintDistanceMapUnits, 12);
        // d = 6.5 含端 Near；下一位（7）无候选。
        Assert.Equal(SceneHitClass.Near, Evaluate(item, 5, 6.5).Candidate!.RepresentativeEvidence.Class);
        Assert.True(Evaluate(item, 5, 7).NoCandidate);
    }

    // ---------- L2：多顶点折线（段最小 + 顶点 join 盘） ----------

    [Fact]
    public void MultiVertex_JoinDiscsAtVertices()
    {
        var item = SceneHitFixtures.LineItem(
            SceneHitFixtures.StrokeOnly(1.0),
            SceneHitFixtures.Polyline(new ScenePoint(0, 0), new ScenePoint(5, 0), new ScenePoint(5, 5)));
        // 反射顶点 (5,0) 的外角平分线方向 (0.6,−0.6)·d：d = 0.5 时 |P−(5,0)| = √0.5 ≈ 0.707 > h = 0.5
        // 但到两段的垂直距离均 0.5·cos45° ≈ 0.354 ≤ h → Exact（round join 由 min-over-segments 实现）。
        var join = Evaluate(item, 5 + 0.35, -0.35);
        Assert.Equal(SceneHitClass.Exact, join.Candidate!.RepresentativeEvidence.Class);
        // 端帽 (0,0) 外侧：d = 0.4 ≤ h → Exact。
        Assert.Equal(SceneHitClass.Exact, Evaluate(item, -0.4, 0).Candidate!.RepresentativeEvidence.Class);
    }

    // ---------- L3：多 part（最近 part 索引；part 独立） ----------

    [Fact]
    public void MultiPart_NearestPartIndexRule()
    {
        var part0 = SceneHitFixtures.Polyline(new ScenePoint(0, 0), new ScenePoint(4, 0));
        var part1 = SceneHitFixtures.Polyline(new ScenePoint(8, 0), new ScenePoint(12, 0));
        var item = SceneHitFixtures.LineItem(SceneHitFixtures.StrokeOnly(1.0), part0, part1);
        // P=(6.8, 0.5)：到 part1 更近（1.3 vs 2.8）→ Near 证据索引 1。
        var near = Evaluate(item, 6.8, 0.5);
        var candidate = Assert.IsType<SceneHitCandidate>(near.Candidate);
        Assert.Equal(SceneHitClass.Near, candidate.RepresentativeEvidence.Class);
        Assert.Equal(1, candidate.RepresentativeEvidence.GeometryElementIndex);
        // P=(2, 0.2)：part0 更近 → 索引 0。
        var exact = Evaluate(item, 2, 0.2);
        Assert.Equal(0, exact.Candidate!.RepresentativeEvidence.GeometryElementIndex);
    }

    [Fact]
    public void MultiPart_AllMatchingPartsRetainedAsEvidence()
    {
        // 两段重合（同 item 不同 part）：一个候选、两条 Exact 证据。
        var item = SceneHitFixtures.LineItem(
            SceneHitFixtures.StrokeOnly(1.0),
            SceneHitFixtures.Polyline(new ScenePoint(0, 0), new ScenePoint(4, 0)),
            SceneHitFixtures.Polyline(new ScenePoint(0, 0), new ScenePoint(4, 0)));
        var candidate = Assert.IsType<SceneHitCandidate>(Evaluate(item, 2, 0.1).Candidate);
        Assert.Equal(2, candidate.Evidence.Count);
        Assert.All(candidate.Evidence, e => Assert.Equal(SceneHitClass.Exact, e.Class));
        // 代表：同距 + 同 region → 最低 part 索引 0。
        Assert.Equal(0, candidate.RepresentativeEvidence.GeometryElementIndex);
    }

    // ---------- L4：端帽（round cap = 端点半径 h 圆盘） ----------

    [Fact]
    public void RoundCap_EndpointDisc()
    {
        var item = SceneHitFixtures.LineItem(SceneHitFixtures.StrokeOnly(1.0), SceneHitFixtures.Polyline(new ScenePoint(0, 0), new ScenePoint(10, 0)));
        // 端点 (10,0) 正右方 d = 0.5（clamp 到端点）：Exact 含端。
        Assert.Equal(SceneHitClass.Exact, Evaluate(item, 10.5, 0).Candidate!.RepresentativeEvidence.Class);
        // 端帽正上 d = 0.5 精确（dyadic）→ Exact。
        Assert.Equal(SceneHitClass.Exact, Evaluate(item, 10, 0.5).Candidate!.RepresentativeEvidence.Class);
        // d = 1.0 → Near 距 0.5。
        var near = Evaluate(item, 11, 0);
        Assert.Equal(0.5, near.Candidate!.RepresentativeEvidence.FootprintDistanceMapUnits, 12);
    }

    // ---------- L6：零长段（A,A = 半径 h 点盘） ----------

    [Fact]
    public void ZeroLengthSegment_IsPointDisc()
    {
        var item = SceneHitFixtures.LineItem(SceneHitFixtures.StrokeOnly(1.0), SceneHitFixtures.Polyline(new ScenePoint(5, 5), new ScenePoint(5, 5)));
        // d = 0.5 精确 → Exact。
        Assert.Equal(SceneHitClass.Exact, Evaluate(item, 5, 5.5).Candidate!.RepresentativeEvidence.Class);
        // d = 1.1 → Near 距 0.6；d = 6.5（h+T）含端 Near；d = 7 无候选（排除裕度 >> 位移界）。
        Assert.Equal(0.6, Evaluate(item, 5, 6.1).Candidate!.RepresentativeEvidence.FootprintDistanceMapUnits, 12);
        Assert.Equal(SceneHitClass.Near, Evaluate(item, 5, 11.5).Candidate!.RepresentativeEvidence.Class);
        Assert.True(Evaluate(item, 5, 12).NoCandidate);
    }

    // ---------- L7：共线重叠段 ----------

    [Fact]
    public void CollinearOverlappingSegments_MinOverSegmentsNoAnomaly()
    {
        var item = SceneHitFixtures.LineItem(
            SceneHitFixtures.StrokeOnly(1.0),
            SceneHitFixtures.Polyline(new ScenePoint(0, 0), new ScenePoint(4, 0), new ScenePoint(2, 0)));
        // 第二段 (4,0)→(2,0) 与第一段部分重叠：P=(3, 0.7) 距离 0.7 → Near 距 0.2，无重复计数异常。
        var near = Evaluate(item, 3, 0.7);
        Assert.Equal(SceneHitClass.Near, near.Candidate!.RepresentativeEvidence.Class);
        Assert.Equal(0.2, near.Candidate.RepresentativeEvidence.FootprintDistanceMapUnits, 12);
        Assert.Single(near.Candidate.Evidence); // 一个 part = 一条证据
    }

    // ---------- L8：顶点邻近（±1 ULP —— 两侧均为 Exact：h=0.5 >> 1 ULP，排除裕度不涉及） ----------

    [Fact]
    public void VertexProximateQueries_DeterministicExactBothSides()
    {
        var item = SceneHitFixtures.LineItem(SceneHitFixtures.StrokeOnly(1.0), SceneHitFixtures.Polyline(new ScenePoint(0, 0), new ScenePoint(4, 0), new ScenePoint(4, 4)));
        var joint = 4.0;
        var ulp = Math.BitIncrement(joint) - joint;
        Assert.Equal(SceneHitClass.Exact, Evaluate(item, joint - ulp, 0).Candidate!.RepresentativeEvidence.Class);
        Assert.Equal(SceneHitClass.Exact, Evaluate(item, joint + ulp, 0).Candidate!.RepresentativeEvidence.Class);
    }

    // ---------- L9：端点延伸线查询（clamp 实现端帽；超帽距离 = 到端点） ----------

    [Fact]
    public void EndpointBeyondQuery_ClampsToEndpoint()
    {
        var item = SceneHitFixtures.LineItem(SceneHitFixtures.StrokeOnly(1.0), SceneHitFixtures.Polyline(new ScenePoint(0, 0), new ScenePoint(10, 0)));
        // (13, 4)：最近点为端点 (10,0)，d = 5 → Near 距 4.5。
        var near = Evaluate(item, 13, 4);
        Assert.Equal(SceneHitClass.Near, near.Candidate!.RepresentativeEvidence.Class);
        Assert.Equal(4.5, near.Candidate.RepresentativeEvidence.FootprintDistanceMapUnits, 12);
        Assert.Equal(5.0, near.Candidate.RepresentativeEvidence.BoundaryDistanceMapUnits!.Value, 12);
    }

    // ---------- L10：stroke 边界（d == h；d == h + T） ----------

    [Fact]
    public void StrokeEdgeInclusiveThresholds()
    {
        var item = SceneHitFixtures.LineItem(SceneHitFixtures.StrokeOnly(1.0), SceneHitFixtures.Polyline(new ScenePoint(0, 0), new ScenePoint(10, 0)));
        // d == h = 0.5 → Exact 含端；d == 0.5 + 6 = 6.5 → Near 含端；7 → 无候选（裕度 >> 位移界）。
        Assert.Equal(SceneHitClass.Exact, Evaluate(item, 5, 0.5).Candidate!.RepresentativeEvidence.Class);
        Assert.Equal(SceneHitClass.Near, Evaluate(item, 5, 6.5).Candidate!.RepresentativeEvidence.Class);
        Assert.True(Evaluate(item, 5, 7).NoCandidate);
    }

    // ---------- 无 stroke / 宽度换算失败（渲染器整项跳过） ----------

    [Fact]
    public void UnstrokedLine_NothingPainted_NoCandidate()
    {
        // Line 需要 stroke（SceneLineItem 禁止 fill）——stroke-only 家族；无 stroke 不可构造（fingerprint 门）。
        Assert.Throws<ArgumentException>(
            () => SceneHitFixtures.LineItem(new SceneStyle(null, null, 0, 0), SceneHitFixtures.Polyline(new ScenePoint(0, 0), new ScenePoint(1, 0))));
    }

    [Fact]
    public void StrokeWidthConversionFailure_RendererSkipsEntireItem_NoCandidate()
    {
        var item = SceneHitFixtures.LineItem(SceneHitFixtures.StrokeOnly(1e50), SceneHitFixtures.Polyline(new ScenePoint(0, 0), new ScenePoint(10, 0)));
        foreach (var p in new[] { (5.0, 0.0), (0.0, 0.0), (5.0, 100.0) })
            Assert.True(Evaluate(item, p.Item1, p.Item2).NoCandidate);
    }

    // ---------- Oracle 对照：随机固定种子（P5 前置抽样；完整语料在 P5） ----------

    [Fact]
    public void Oracle_FixedSeedSample_AgreesWithProduction()
    {
        var random = new Random(20261216);
        for (var caseIndex = 0; caseIndex < 60; caseIndex++)
        {
            var ax = random.Next(-20, 20);
            var ay = random.Next(-20, 20);
            var bx = ax + random.Next(-15, 16);
            var by = ay + random.Next(-15, 16);
            var width = 0.5 + random.Next(4); // 0.5..4.5（dyadic）
            var px = random.Next(-25, 26);
            var py = random.Next(-25, 26);
            var tolerance = random.Next(0, 8);
            var item = SceneHitFixtures.LineItem(
                SceneHitFixtures.StrokeOnly(width),
                SceneHitFixtures.Polyline(new ScenePoint(ax, ay), new ScenePoint(bx, by)));
            var evaluation = Evaluate(item, px, py, tolerance);
            var oracle = OracleClassify(item, px, py, width / 2, tolerance);

            if (oracle is null)
            {
                Assert.True(evaluation.NoCandidate,
                    $"case {caseIndex}: oracle none but production {evaluation.Candidate?.RepresentativeEvidence.Class}");
            }
            else
            {
                var candidate = Assert.IsType<SceneHitCandidate>(evaluation.Candidate);
                Assert.True(candidate.RepresentativeEvidence.Class <= oracle.Value.Class,
                    $"case {caseIndex}: production Exact vs oracle Near is allowed only as Exact-wins; got {candidate.RepresentativeEvidence.Class} vs {oracle.Value.Class}");
                Assert.Equal(oracle.Value.Class, candidate.RepresentativeEvidence.Class);
                Assert.Equal(oracle.Value.PartIndex, candidate.RepresentativeEvidence.GeometryElementIndex);
                if (oracle.Value.Class == SceneHitClass.Near)
                    Assert.Equal(oracle.Value.FootprintDistance, candidate.RepresentativeEvidence.FootprintDistanceMapUnits, 10);
            }
        }
    }

    // ---------- 证据形状 ----------

    [Fact]
    public void Evidence_SourceIsLineCapsule_RegionIsLineStrokeBand()
    {
        var item = SceneHitFixtures.LineItem(SceneHitFixtures.StrokeOnly(2.0), SceneHitFixtures.Polyline(new ScenePoint(0, 0), new ScenePoint(8, 0)));
        var candidate = Assert.IsType<SceneHitCandidate>(Evaluate(item, 4, 0.5).Candidate);
        var evidence = candidate.RepresentativeEvidence;
        Assert.Equal(SceneHitRegion.LineStrokeBand, evidence.Region);
        Assert.Equal(SceneHitEvidenceSource.LineCapsule, evidence.Source);
        Assert.Equal(0, evidence.FootprintDistanceMapUnits);
        Assert.Equal(0.5, evidence.BoundaryDistanceMapUnits!.Value, 12);
    }
}
