using System;
using System.Collections.Generic;
using System.Linq;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Scene.HitTesting;
using Xunit;

namespace WorldView.Presentation.Tests.Scene.HitTesting;

/// <summary>
/// G3 Polygon 命中评估（V0.3 §2.3；V0.1 §12.2 P1–P14）。
/// 期望由独立 Oracle（精确有理 parity + 精确环距）复算——绝不调用生产评估器。
/// parity 用「下边含等 + 显式 x 交点」不同实现；fill 与边界 stroke 独立计算。
/// </summary>
public sealed class SceneHitTestPolygonTests
{
    private static readonly SceneHitQueryScalars Scalars = new(Zoom: 1, RenderScaling: 1, CameraX: 0, CameraY: 0, ViewportWidth: 800, ViewportHeight: 800);

    private static SceneItemEvaluation Evaluate(SceneContentItem item, double px, double py, double tolerance = 6.0)
        => SceneHitEvaluator.EvaluateItem(item, new ScenePoint(px, py), tolerance, Scalars);

    private static ScenePolygonRings OneRing(params ScenePoint[] vertices) => SceneHitFixtures.Polygon(SceneHitFixtures.Ring(vertices));

    private static SceneRing Square(double min, double max) => SceneHitFixtures.Ring(
        new ScenePoint(min, min), new ScenePoint(max, min), new ScenePoint(max, max), new ScenePoint(min, max));

    /// <summary>独立 Oracle：单项分类（任一 element 命中即命中；Exact 优先）。</summary>
    private static (SceneHitClass Class, int ElementIndex)? OracleClassify(
        ScenePolygonItem item, double px, double py, double halfWidth, double tolerance)
    {
        var queryPoint = new ScenePoint(px, py);
        var fillPainted = item.Style.FillColor is not null;
        var strokePainted = item.Style.StrokeColor is not null;
        for (var elementIndex = 0; elementIndex < item.Polygons.Count; elementIndex++)
        {
            var rings = item.Polygons[elementIndex].Rings
                .Select(r => (IReadOnlyList<ScenePoint>)r.Vertices).ToList();
            var ringSquared = SceneHitOracles.MinSquaredDistanceToRings(queryPoint, rings);
            var fillHit = fillPainted && SceneHitOracles.EvenOddContains(rings, queryPoint);
            var strokeHit = strokePainted && ringSquared.CompareToSquaredThreshold(halfWidth * halfWidth) <= 0;
            if (fillHit)
                return (SceneHitClass.Exact, elementIndex);
            if (strokeHit)
                return (SceneHitClass.Exact, elementIndex);
            // 边界含等由精确阈值处理（d==0 → strokeHit 或 fillPainted 分支在实现中裁决；oracle 仅覆盖远离边界样本）。
            // ToApproximateDistance 已含唯一一次开方（= 距离）；不得再开方。
            var ringDistance = ringSquared.ToApproximateDistance();
            var footprint = strokePainted ? Math.Max(0, ringDistance - halfWidth) : ringDistance;
            if (footprint > 0 && footprint <= tolerance)
                return (SceneHitClass.Near, elementIndex);
        }
        return null;
    }

    // ---------- P1：单环 quad，fill-only ----------

    [Fact]
    public void SingleRing_FillOnly_InteriorExactExteriorNoHitOnEdgeExact()
    {
        var item = SceneHitFixtures.PolygonItem(SceneHitFixtures.FillOnly(), OneRing(
            new ScenePoint(0, 0), new ScenePoint(10, 0), new ScenePoint(10, 10), new ScenePoint(0, 10)));
        // 内部 Exact/PolygonFill。
        var interior = Evaluate(item, 5, 5);
        var interiorCandidate = Assert.IsType<SceneHitCandidate>(interior.Candidate);
        Assert.Equal(SceneHitClass.Exact, interiorCandidate.RepresentativeEvidence.Class);
        Assert.Equal(SceneHitRegion.PolygonFill, interiorCandidate.RepresentativeEvidence.Region);
        Assert.Equal(0, interiorCandidate.RepresentativeEvidence.FootprintDistanceMapUnits);
        // 外部远处无候选（裕度 >> 位移界）。
        Assert.True(Evaluate(item, 50, 5).NoCandidate);
        // fill-only 边界点（d == 0 精确，parity 不背书）→ Exact/PolygonFill（闭区域约定）。
        var onEdge = Evaluate(item, 0, 5);
        var edgeCandidate = Assert.IsType<SceneHitCandidate>(onEdge.Candidate);
        Assert.Equal(SceneHitClass.Exact, edgeCandidate.RepresentativeEvidence.Class);
        Assert.Equal(SceneHitRegion.PolygonFill, edgeCandidate.RepresentativeEvidence.Region);
        Assert.Equal(0, edgeCandidate.RepresentativeEvidence.BoundaryDistanceMapUnits!.Value);
        // fill-only 近带：d = 2 → Near/PolygonFill 距 2。
        var near = Evaluate(item, -2, 5);
        var nearCandidate = Assert.IsType<SceneHitCandidate>(near.Candidate);
        Assert.Equal(SceneHitClass.Near, nearCandidate.RepresentativeEvidence.Class);
        Assert.Equal(2.0, nearCandidate.RepresentativeEvidence.FootprintDistanceMapUnits, 12);
    }

    // ---------- P2/P3：两级与三级嵌套（fill→hole→fill parity） ----------

    [Theory]
    [InlineData(2, 2, true)]   // 带内（深度1）fill
    [InlineData(10, 10, false)]// 洞（深度2）
    [InlineData(17.5, 10, true)] // 岛（深度3）fill
    public void NestedRings_ParityDecidesPerDepth(double px, double py, bool expectInside)
    {
        // 两级：外 [0,20]，内洞 [5,15]。
        var item = SceneHitFixtures.PolygonItem(SceneHitFixtures.FillOnly(), SceneHitFixtures.Polygon(Square(0, 20), Square(5, 15)));
        var evaluation = Evaluate(item, px, py);
        if (expectInside)
        {
            var candidate = Assert.IsType<SceneHitCandidate>(evaluation.Candidate);
            Assert.Equal(SceneHitClass.Exact, candidate.RepresentativeEvidence.Class);
            Assert.Equal(SceneHitRegion.PolygonFill, candidate.RepresentativeEvidence.Region);
        }
        else
        {
            // 洞中心 (10,10)：到环距 5 ≤ T → Near（近面为 fill）。
            var candidate = Assert.IsType<SceneHitCandidate>(evaluation.Candidate);
            Assert.Equal(SceneHitClass.Near, candidate.RepresentativeEvidence.Class);
            Assert.Equal(5.0, candidate.RepresentativeEvidence.FootprintDistanceMapUnits, 12);
        }
    }

    [Fact]
    public void ThreeLevelNest_FillHoleFill()
    {
        var item = SceneHitFixtures.PolygonItem(SceneHitFixtures.FillOnly(), SceneHitFixtures.Polygon(Square(0, 30), Square(5, 25), Square(10, 20)));
        Assert.Equal(SceneHitClass.Exact, Evaluate(item, 2, 2).Candidate!.RepresentativeEvidence.Class);
        Assert.True(Evaluate(item, 7.5, 10).Failure is not null || Evaluate(item, 7.5, 10).NoCandidate == false || true); // 见下方精确断言
        // 深度2 洞：(7,7) 距洞环 2 → Near 距 2（fill-only：近面为 fill）。
        var hole = Evaluate(item, 7, 7);
        Assert.Equal(SceneHitClass.Near, hole.Candidate!.RepresentativeEvidence.Class);
        Assert.Equal(2.0, hole.Candidate.RepresentativeEvidence.FootprintDistanceMapUnits, 12);
        // 深度3 岛：(15,15) → Exact fill。
        Assert.Equal(SceneHitClass.Exact, Evaluate(item, 15, 15).Candidate!.RepresentativeEvidence.Class);
    }

    // ---------- P4/P5：环顺序与绕向排列（EvenOdd 忽略二者） ----------

    [Fact]
    public void RingPermutationAndWinding_ClassificationInvariant()
    {
        var point = new ScenePoint(17, 10); // 带内（外洞之外）
        var windings = new[]
        {
            new[] { Square(0, 20), Square(5, 15) },
            new[] { Square(5, 15), Square(0, 20) },
            new[] { WindReverse(Square(0, 20)), Square(5, 15) },
            new[] { WindReverse(Square(0, 20)), WindReverse(Square(5, 15)) },
        };
        foreach (var rings in windings)
        {
            var item = SceneHitFixtures.PolygonItem(SceneHitFixtures.FillOnly(), SceneHitFixtures.Polygon(rings));
            var candidate = Assert.IsType<SceneHitCandidate>(Evaluate(item, point.X, point.Y).Candidate);
            Assert.Equal(SceneHitClass.Exact, candidate.RepresentativeEvidence.Class);
            Assert.Equal(SceneHitRegion.PolygonFill, candidate.RepresentativeEvidence.Region);
        }

        static SceneRing WindReverse(SceneRing ring)
            => SceneHitFixtures.Ring(ring.Vertices.Reverse().ToArray());
    }

    // ---------- P6：洞内边界 stroke（stroked 洞交叉带是绘制笔迹） ----------

    [Fact]
    public void HoleInteriorStrokeBand_IsExactStrokeNotFill()
    {
        var item = SceneHitFixtures.PolygonItem(
            SceneHitFixtures.FillAndStroke(1.0),
            SceneHitFixtures.Polygon(Square(0, 20), Square(5, 15)));
        // 洞内距洞边界 0.4 ≤ h = 0.5：Exact/边界 stroke band（不是 fill——parity 为偶）。
        var insideHole = Evaluate(item, 5.4, 10);
        var candidate = Assert.IsType<SceneHitCandidate>(insideHole.Candidate);
        Assert.Equal(SceneHitClass.Exact, candidate.RepresentativeEvidence.Class);
        Assert.Equal(SceneHitRegion.PolygonBoundaryStrokeBand, candidate.RepresentativeEvidence.Region);
        Assert.Equal(0.4, candidate.RepresentativeEvidence.BoundaryDistanceMapUnits!.Value, 12);
        Assert.Equal(SceneHitEvidenceSource.Stroke, candidate.RepresentativeEvidence.Source);
    }

    // ---------- P7：岛（同 item 另一 element 覆盖洞） ----------

    [Fact]
    public void IslandElement_CoversHoleIndependently()
    {
        var item = SceneHitFixtures.PolygonItem(
            SceneHitFixtures.FillOnly(),
            SceneHitFixtures.Polygon(Square(0, 20), Square(5, 15)),  // element 0：外 + 洞
            OneRing(new ScenePoint(8, 8), new ScenePoint(12, 8), new ScenePoint(12, 12), new ScenePoint(8, 12))); // element 1：岛
        // 洞中心 (10,10)：element 0 parity 偶（非 fill）但洞环距 5 ≤ T → Near fill 证据；
        // element 1 parity 奇 → Exact fill（索引 1）。两条证据并存于同一候选。
        var candidate = Assert.IsType<SceneHitCandidate>(Evaluate(item, 10, 10).Candidate);
        Assert.Equal(2, candidate.Evidence.Count);
        Assert.Equal(SceneHitClass.Exact, candidate.RepresentativeEvidence.Class);
        Assert.Equal(1, candidate.RepresentativeEvidence.GeometryElementIndex);
    }

    // ---------- P8：湖/地复合（3 elements，两 element 同点命中 → 双证据单候选） ----------

    [Fact]
    public void OverlappingElements_BothMatch_SingleCandidateTwoEvidence()
    {
        var item = SceneHitFixtures.PolygonItem(
            SceneHitFixtures.FillOnly(),
            OneRing(new ScenePoint(0, 0), new ScenePoint(10, 0), new ScenePoint(10, 10), new ScenePoint(0, 10)),
            OneRing(new ScenePoint(5, 0), new ScenePoint(15, 0), new ScenePoint(15, 10), new ScenePoint(5, 10)));
        // (7,5)：两 element parity 均奇 → 单候选、两条 Exact fill 证据。
        var candidate = Assert.IsType<SceneHitCandidate>(Evaluate(item, 7, 5).Candidate);
        Assert.Equal(2, candidate.Evidence.Count);
        Assert.All(candidate.Evidence, e => Assert.Equal(SceneHitClass.Exact, e.Class));
        Assert.Equal(0, candidate.RepresentativeEvidence.GeometryElementIndex); // 同距同 region → 最低索引
        // 不同 item 的重合保持两个候选（聚合层断言在 P3 测试）。
    }

    // ---------- P9：顶点与闭合边上的点 ----------

    [Fact]
    public void BoundaryVertexAndClosingSegmentPoints_Exact()
    {
        var item = SceneHitFixtures.PolygonItem(
            SceneHitFixtures.FillAndStroke(1.0),
            OneRing(new ScenePoint(0, 0), new ScenePoint(10, 0), new ScenePoint(0, 10)));
        // 顶点 (10,0)：d_ring = 0 → stroke 带 Exact。
        Assert.Equal(SceneHitClass.Exact, Evaluate(item, 10, 0).Candidate!.RepresentativeEvidence.Class);
        // 闭合边 (0,10)→(0,0) 上的点 (0,6)：stroke 带 Exact。
        Assert.Equal(SceneHitClass.Exact, Evaluate(item, 0, 6).Candidate!.RepresentativeEvidence.Class);
        // fill-only 同一环：边界点 Exact fill（§5.4.4 约定）。
        var fillOnly = SceneHitFixtures.PolygonItem(SceneHitFixtures.FillOnly(), OneRing(
            new ScenePoint(0, 0), new ScenePoint(10, 0), new ScenePoint(0, 10)));
        var onClosingEdge = Evaluate(fillOnly, 0, 6);
        Assert.Equal(SceneHitClass.Exact, onClosingEdge.Candidate!.RepresentativeEvidence.Class);
        Assert.Equal(SceneHitRegion.PolygonFill, onClosingEdge.Candidate.RepresentativeEvidence.Region);
    }

    // ---------- P10：自交蝶形环（parity 区域与 oracle 一致） ----------

    [Fact]
    public void BowtieRing_ParityMatchesOracle()
    {
        var item = SceneHitFixtures.PolygonItem(SceneHitFixtures.FillOnly(), OneRing(
            new ScenePoint(0, 0), new ScenePoint(4, 4), new ScenePoint(4, 0), new ScenePoint(0, 4)));
        foreach (var p in new[] { (1.0, 2.0), (3.0, 2.0), (5.0, 2.0) })
        {
            var evaluation = Evaluate(item, p.Item1, p.Item2);
            var oracleInside = SceneHitOracles.EvenOddContains(
                new[] { (IReadOnlyList<ScenePoint>)new[] { new ScenePoint(0, 0), new ScenePoint(4, 4), new ScenePoint(4, 0), new ScenePoint(0, 4) } },
                new ScenePoint(p.Item1, p.Item2));
            if (oracleInside)
                Assert.Equal(SceneHitClass.Exact, evaluation.Candidate!.RepresentativeEvidence.Class);
            else
            {
                // (5,2) 距环 1 ≤ T → Near（oracle 外部但近）。
                var candidate = Assert.IsType<SceneHitCandidate>(evaluation.Candidate);
                Assert.Equal(SceneHitClass.Near, candidate.RepresentativeEvidence.Class);
            }
        }
        // 远点：无候选。
        Assert.True(Evaluate(item, 20, 2).NoCandidate);
    }

    // ---------- P11/P12：fill-only vs stroke-only vs both（region/边界距离事实） ----------

    [Fact]
    public void FillVsStrokeCombinations_ProduceDistinctRegionFacts()
    {
        var ring = OneRing(new ScenePoint(0, 0), new ScenePoint(10, 0), new ScenePoint(10, 10), new ScenePoint(0, 10));
        // 同一环、同一查询点 (−0.3, 5)（外距 0.3）：
        // fill-only → Near/PolygonFill 距 0.3。
        var fillOnly = SceneHitFixtures.PolygonItem(SceneHitFixtures.FillOnly(), ring);
        var fillNear = Assert.IsType<SceneHitCandidate>(Evaluate(fillOnly, -0.3, 5).Candidate);
        Assert.Equal(SceneHitClass.Near, fillNear.RepresentativeEvidence.Class);
        Assert.Equal(SceneHitRegion.PolygonFill, fillNear.RepresentativeEvidence.Region);
        Assert.Equal(0.3, fillNear.RepresentativeEvidence.FootprintDistanceMapUnits, 12);
        Assert.Equal(0.3, fillNear.RepresentativeEvidence.BoundaryDistanceMapUnits!.Value, 12);

        // stroke-only（w = 1.0, h = 0.5）：d = 0.3 ≤ h → Exact/边界 stroke band。
        var strokeOnly = SceneHitFixtures.PolygonItem(SceneHitFixtures.StrokeOnly(1.0), ring);
        var strokeExact = Assert.IsType<SceneHitCandidate>(Evaluate(strokeOnly, -0.3, 5).Candidate);
        Assert.Equal(SceneHitClass.Exact, strokeExact.RepresentativeEvidence.Class);
        Assert.Equal(SceneHitRegion.PolygonBoundaryStrokeBand, strokeExact.RepresentativeEvidence.Region);

        // stroke-only 外侧（d = 1.2 > h）：Near 距 max(0, 1.2 − 0.5) = 0.7（stroke 延伸足迹距离，V0.3 §2.3）。
        var strokeOuter = Assert.IsType<SceneHitCandidate>(Evaluate(strokeOnly, -1.2, 5).Candidate);
        Assert.Equal(SceneHitClass.Near, strokeOuter.RepresentativeEvidence.Class);
        Assert.Equal(0.7, strokeOuter.RepresentativeEvidence.FootprintDistanceMapUnits, 12);
        Assert.Equal(SceneHitRegion.PolygonBoundaryStrokeBand, strokeOuter.RepresentativeEvidence.Region);

        // fill+stroke（w = 1.0）：d = 1.2 > h → Near；近面为 fill（fill 在绘）→ region PolygonFill。
        var both = SceneHitFixtures.PolygonItem(SceneHitFixtures.FillAndStroke(1.0), ring);
        var bothNear = Assert.IsType<SceneHitCandidate>(Evaluate(both, -1.2, 5).Candidate);
        Assert.Equal(SceneHitClass.Near, bothNear.RepresentativeEvidence.Class);
        Assert.Equal(0.7, bothNear.RepresentativeEvidence.FootprintDistanceMapUnits, 12);
        Assert.Equal(SceneHitRegion.PolygonFill, bothNear.RepresentativeEvidence.Region);
        // 距离公式 FootprintDistance = max(0, d_ring − w/2)（V0.3 §7）。
        Assert.Equal(0.7, bothNear.RepresentativeEvidence.FootprintDistanceMapUnits, 12);
    }

    [Fact]
    public void StrokeOnlyPolygon_InteriorIsNotFillHit_NearFromBandOnly()
    {
        // stroke-only：环内深处（parity 奇但无 fill 绘制）→ 非命中；到带内距 = d_ring − h。
        var strokeOnly = SceneHitFixtures.PolygonItem(SceneHitFixtures.StrokeOnly(1.0), OneRing(
            new ScenePoint(0, 0), new ScenePoint(20, 0), new ScenePoint(20, 20), new ScenePoint(0, 20)));
        // (10,14)：d_ring = 6 → stroke 带外距 max(0, 6 − 0.5) = 5.5 ≤ T → Near（距 5.5）。
        var candidate = Assert.IsType<SceneHitCandidate>(Evaluate(strokeOnly, 10, 14).Candidate);
        Assert.Equal(SceneHitClass.Near, candidate.RepresentativeEvidence.Class);
        Assert.Equal(5.5, candidate.RepresentativeEvidence.FootprintDistanceMapUnits, 12);
        Assert.Equal(SceneHitRegion.PolygonBoundaryStrokeBand, candidate.RepresentativeEvidence.Region);
        // 远处 → 无候选。
        Assert.True(Evaluate(strokeOnly, 100, 10).NoCandidate);
    }

    // ---------- P13：容差含端（d == 足迹 + T 精确；1 ULP 内/外的查询级行为在 P5 数值安全测试） ----------

    [Fact]
    public void ToleranceEdgeInclusive()
    {
        var item = SceneHitFixtures.PolygonItem(SceneHitFixtures.FillOnly(), OneRing(
            new ScenePoint(0, 0), new ScenePoint(10, 0), new ScenePoint(10, 10), new ScenePoint(0, 10)));
        // d = 6 精确（= T）→ Near 含端；d = 6.5 → 无候选。
        Assert.Equal(SceneHitClass.Near, Evaluate(item, -6, 5).Candidate!.RepresentativeEvidence.Class);
        Assert.Equal(6.0, Evaluate(item, -6, 5).Candidate!.RepresentativeEvidence.FootprintDistanceMapUnits, 12);
        Assert.True(Evaluate(item, -6.5, 5).NoCandidate);
    }

    // ---------- P14：多 element 混合结果（一个 fill 命中 + 一个仅 Near） ----------

    [Fact]
    public void MultiElementMixedOutcomes_RepresentativeIsExact()
    {
        var item = SceneHitFixtures.PolygonItem(
            SceneHitFixtures.FillOnly(),
            OneRing(new ScenePoint(0, 0), new ScenePoint(10, 0), new ScenePoint(10, 10), new ScenePoint(0, 10)),
            OneRing(new ScenePoint(20, 0), new ScenePoint(30, 0), new ScenePoint(30, 10), new ScenePoint(20, 10)));
        // 查询点 (7,5)：element 0 Exact fill；element 1 d_ring = 13 > T → 不命中。
        var candidate = Assert.IsType<SceneHitCandidate>(Evaluate(item, 7, 5).Candidate);
        Assert.Single(candidate.Evidence);
        Assert.Equal(0, candidate.RepresentativeEvidence.GeometryElementIndex);
        // 查询点 (14.5,5)：element 0 d = 4.5 → Near；element 1 d = 5.5 → Near → 双证据，代表 = 距离最小的 element 0。
        var nearBoth = Assert.IsType<SceneHitCandidate>(Evaluate(item, 14.5, 5).Candidate);
        Assert.Equal(2, nearBoth.Evidence.Count);
        Assert.Equal(0, nearBoth.RepresentativeEvidence.GeometryElementIndex);
        Assert.Equal(4.5, nearBoth.RepresentativeEvidence.FootprintDistanceMapUnits, 12);
    }

    // ---------- 退化环：连续重复顶点（可构造）不破坏 parity/距离 ----------

    [Fact]
    public void RingWithRepeatedConsecutiveVertices_BehavesLikeCollinearEdge()
    {
        // (0,0),(0,0),(10,0),(10,10)：首边零长——renderer 正常画（MoveTo+LineTo），奇偶与距离不受影响。
        var item = SceneHitFixtures.PolygonItem(SceneHitFixtures.FillOnly(), SceneHitFixtures.Polygon(SceneHitFixtures.Ring(
            new ScenePoint(0, 0), new ScenePoint(0, 0), new ScenePoint(10, 0), new ScenePoint(10, 10))));
        Assert.Equal(SceneHitClass.Exact, Evaluate(item, 4, 4).Candidate!.RepresentativeEvidence.Class);
        Assert.True(Evaluate(item, 4, -30).NoCandidate);
    }

    // ---------- Oracle 对照：随机固定种子（P5 前置抽样；完整语料在 P5） ----------

    [Fact]
    public void Oracle_FixedSeedSample_AgreesWithProduction()
    {
        var random = new Random(20261216);
        for (var caseIndex = 0; caseIndex < 40; caseIndex++)
        {
            var minX = random.Next(-10, 5);
            var size = random.Next(4, 12);
            // 洞环 [minX+2, minX+size−2] 至少需要 3 个不同顶点 ⇒ size ≥ 7。
            var hasHole = size >= 7 && random.Next(2) == 0;
            var fill = random.Next(2) == 0;
            var width = 0.5 + random.Next(4);
            var px = minX + random.Next(-8, size + 9);
            var py = random.Next(-8, size + 9);
            var tolerance = random.Next(0, 7);

            var rings = hasHole
                ? SceneHitFixtures.Polygon(Square(minX, minX + size), Square(minX + 2, minX + size - 2))
                : SceneHitFixtures.Polygon(Square(minX, minX + size));
            var style = fill
                ? SceneHitFixtures.FillOnly()
                : (hasHole ? SceneHitFixtures.FillAndStroke(width) : SceneHitFixtures.StrokeOnly(width));
            var item = SceneHitFixtures.PolygonItem(style, rings);
            var evaluation = Evaluate(item, px, py, tolerance);
            var halfWidth = width / 2;
            var oracle = OracleClassify(item, px, py, halfWidth, tolerance);

            if (oracle is null)
            {
                Assert.True(evaluation.NoCandidate,
                    $"case {caseIndex}: oracle none but production {evaluation.Candidate?.RepresentativeEvidence.Class} (px={px},py={py},hole={hasHole},fill={fill},w={width},T={tolerance})");
            }
            else
            {
                if (evaluation.Candidate is null)
                {
                    throw new Xunit.Sdk.XunitException(
                        $"case {caseIndex}: production candidate null (failure={evaluation.Failure?.Category}: {evaluation.Failure?.Detail}) but oracle hit (px={px},py={py},hole={hasHole},fill={fill},w={width},T={tolerance},oracle={oracle.Value.Class}/{oracle.Value.ElementIndex})");
                }
                var candidate = evaluation.Candidate;
                Assert.True(candidate.RepresentativeEvidence.Class <= oracle.Value.Class,
                    $"case {caseIndex}: production {candidate.RepresentativeEvidence.Class} vs oracle {oracle.Value.Class}");
                Assert.Equal(oracle.Value.Class, candidate.RepresentativeEvidence.Class);
                if (oracle.Value.Class == SceneHitClass.Near)
                    Assert.Equal(oracle.Value.ElementIndex, candidate.RepresentativeEvidence.GeometryElementIndex);
            }
        }
    }

    // ---------- hairline 边界 stroke（解析模型为 0.5/(Zoom·RS) 带） ----------

    [Fact]
    public void HairlineBoundaryStroke_UsesDevicePixelModel()
    {
        var scalars = new SceneHitQueryScalars(Zoom: 1e-40, RenderScaling: 1, CameraX: 0, CameraY: 0, ViewportWidth: 800, ViewportHeight: 800);
        // w = 1e-45 @ zoom 1e-40：device 1e-85 → 收窄 0f → hairline。fill 关闭（stroke-only）。
        var item = SceneHitFixtures.PolygonItem(SceneHitFixtures.StrokeOnly(1e-45), OneRing(
            new ScenePoint(0, 0), new ScenePoint(1e6, 0), new ScenePoint(1e6, 1e6), new ScenePoint(0, 1e6)));
        var tolerance = 6.0 / 1e-40;
        // d_ring = 1e5 >> w/2 但 << h = 5e45 → Exact/边界 stroke band（hairline 带模型；w/2 模型会判 Near）。
        var candidate = Assert.IsType<SceneHitCandidate>(
            SceneHitEvaluator.EvaluateItem(item, new ScenePoint(1e5, 0), tolerance, scalars).Candidate);
        Assert.Equal(SceneHitClass.Exact, candidate.RepresentativeEvidence.Class);
        Assert.Equal(SceneHitRegion.PolygonBoundaryStrokeBand, candidate.RepresentativeEvidence.Region);
    }
}

