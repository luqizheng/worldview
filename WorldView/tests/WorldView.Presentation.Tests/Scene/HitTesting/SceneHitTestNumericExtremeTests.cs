using System;
using System.Collections.Generic;
using System.Linq;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Scene.HitTesting;
using Xunit;

namespace WorldView.Presentation.Tests.Scene.HitTesting;

/// <summary>
/// G3 数值极值向量（V0.3 §10.5 N1–N9 与 §4.4 数值安全族）。
/// N4/N5/N6/N7/N8 的查询级行为在 Desktop.Tests（ViewportHitTestFrameTests）钉住；
/// 本文件钉住 N1/N2/N3/N9 的评估器/数值核心层期望与 §4.4 补充向量。
/// 已知勘误（见实现报告）：N4 的字面输入（d = 1e-10 &lt; r = 1.25）数学上为 Exact，
/// 设计文本的 NoHit 由远点探针保留意图。
/// </summary>
public sealed class SceneHitTestNumericExtremeTests
{
    private static readonly SceneHitQueryScalars Scalars = new(Zoom: 1, RenderScaling: 1, CameraX: 0, CameraY: 0, ViewportWidth: 800, ViewportHeight: 800);

    private static SceneItemEvaluation Evaluate(SceneContentItem item, double px, double py, double tolerance = 6.0)
        => SceneHitEvaluator.EvaluateItem(item, new ScenePoint(px, py), tolerance, Scalars);

    private static ScenePointItem PointItem(double x, double y, double radius, double width)
        => new(
            new SceneItemSource(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "point_of_interest"),
            new ScenePoint(x, y),
            new SceneStyle(new SceneColor(200, 10, 10, 255), width > 0 ? new SceneColor(0, 90, 200, 255) : null, width, radius));

    private static SceneLineItem LineItem(double width, params ScenePoint[] vertices)
        => new(
            new SceneItemSource(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "river"),
            new[] { new ScenePolyline(vertices) },
            new SceneStyle(null, new SceneColor(0, 90, 200, 255), width, 0));

    private static ScenePolygonItem PolygonItem(double width, params ScenePoint[] vertices)
        => new(
            new SceneItemSource(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "landmass"),
            new[] { new ScenePolygonRings(new[] { new SceneRing(vertices) }) },
            new SceneStyle(new SceneColor(10, 20, 30, 255), width > 0 ? new SceneColor(0, 90, 200, 255) : null, width, 0));

    // ---------- N1：近 MaxValue 环，fill parity 由精确谓词判定 ----------

    [Fact]
    public void N1_NearMaxValueRing_FillExact_BoundaryDistanceUnrepresentable()
    {
        var ring = PolygonItem(0,
            new ScenePoint(-1.5e308, -1.0e308), new ScenePoint(1.5e308, -1.0e308), new ScenePoint(0, 1.0e308));
        var evaluation = Evaluate(ring, 0, 0);

        var candidate = Assert.IsType<SceneHitCandidate>(evaluation.Candidate); // 不是 Indeterminate、不是静默 NoHit
        Assert.Equal(SceneHitClass.Exact, candidate.RepresentativeEvidence.Class);
        Assert.Equal(SceneHitRegion.PolygonFill, candidate.RepresentativeEvidence.Region);
        Assert.Equal(0, candidate.RepresentativeEvidence.FootprintDistanceMapUnits);
        // 巨大环距（~6e307）可表示 ⇒ 照常携带（绝不 ±∞；null 仅保留给真正不可表示的值）。
        var boundary = candidate.RepresentativeEvidence.BoundaryDistanceMapUnits;
        Assert.True(boundary is null || double.IsFinite(boundary.Value));
        // 任何证据字段都不携带 NaN/±∞。
        Assert.All(candidate.Evidence, static e =>
        {
            Assert.True(double.IsFinite(e.FootprintDistanceMapUnits));
            if (e.BoundaryDistanceMapUnits is { } boundary)
                Assert.True(double.IsFinite(boundary));
        });
    }

    // ---------- N2：对号大坐标线段——raw 差溢出 + NaN 传播回归钉（FIX-03 pin） ----------

    [Fact]
    public void N2_HugeLinePart_NearDistanceFromStrokeFootprint()
    {
        // B.X − A.X = 3e308 原始溢出为 +∞；V0.1 的平方公式退化 NaN ⇒ 静默假 NoHit。
        var line = LineItem(4.0, new ScenePoint(-1.5e308, 0), new ScenePoint(1.5e308, 0));
        var evaluation = Evaluate(line, 0, 5, tolerance: 10);

        var candidate = Assert.IsType<SceneHitCandidate>(evaluation.Candidate);
        Assert.Equal(SceneHitClass.Near, candidate.RepresentativeEvidence.Class);
        Assert.Equal(3.0, candidate.RepresentativeEvidence.FootprintDistanceMapUnits, 9); // d − h = 5 − 2
        Assert.Equal(5.0, candidate.RepresentativeEvidence.BoundaryDistanceMapUnits!.Value, 9);
    }

    // ---------- N3：缩放塌缩段（L′ == 0 端点分支；塌缩误差以段长为界） ----------

    [Fact]
    public void N3_CollapsedSubnormalSegment_NearFromEndpoint()
    {
        // B = 5 + 2^-1070 在 binary64 中舍回 5.0 ⇒ 缩放后 L′ == 0；真最近点 (5,5)；d = 1。
        var line = LineItem(0.5, new ScenePoint(5, 5), new ScenePoint(5 + Math.Pow(2, -1070), 5));
        var evaluation = Evaluate(line, 5, 6, tolerance: 2);

        var candidate = Assert.IsType<SceneHitCandidate>(evaluation.Candidate);
        Assert.Equal(SceneHitClass.Near, candidate.RepresentativeEvidence.Class);
        Assert.Equal(0.75, candidate.RepresentativeEvidence.FootprintDistanceMapUnits, 12); // 1 − 0.25
    }

    // ---------- N9：重缩放 +∞ = 可证无事实（不是 Indeterminate）；伴随探针的核心层判定 ----------

    [Fact]
    public void N9_Primary_RescaleOverflow_IsProvableNoHit()
    {
        // C = (1.7e308, 0)，P = (−1.7e308, 0)：缩放坐标 ±0.9456（e = 1024），
        // d′ ≈ 1.8913；重缩放 d′·2^1024 溢出为 +∞ ⇒ 超出一切有限阈值 ⇒ NoHit。
        var marker = PointItem(1.7e308, 0, radius: 1.25, width: 0.3);
        var evaluation = Evaluate(marker, -1.7e308, 0);
        Assert.True(evaluation.NoCandidate);
        Assert.Null(evaluation.Failure);
    }

    [Fact]
    public void N9_Companion_CoreDecidesFiniteDistanceNormally_ButSafeguardFailsClosed()
    {
        // 伴随探针 P = (1.7e308 − 1e300, 0)：核心层 d = 1e300 有穷且正常计算；
        // 但排除裕度（1e300 − 1.4）≤ 位移界（~1.0e301）⇒ N-01/N-02 防护 fail closed
        // （评估器层 Indeterminate；「near-extreme 正常评估」指数值核心——分层记录于实现报告）。
        var marker = PointItem(1.7e308, 0, radius: 1.25, width: 0.3);
        var evaluation = Evaluate(marker, 1.7e308 - 1e300, 0);
        Assert.NotNull(evaluation.Failure);
        Assert.Equal(SceneHitCandidateFailureCategory.NarrowingMarginUnprovable, evaluation.Failure!.Category);

        // 数值核心层：缩放距离与重缩放正常（无失败），重缩放值 ≈ 1e300（有穷）。
        var vertices = new List<ScenePoint> { new(1.7e308, 0) };
        var exponent = SceneHitGeometry.ComputeScaleExponent(new ScenePoint(1.7e308 - 1e300, 0), vertices);
        var scaled = SceneHitGeometry.ScaledDistance(
            SceneHitGeometry.ScaleDown(1.7e308 - 1e300, exponent) - SceneHitGeometry.ScaleDown(1.7e308, exponent), 0);
        var rescaled = SceneHitGeometry.RescaleDistance(scaled, exponent);
        Assert.True(double.IsFinite(rescaled));
        // P.x 与 A.x 两个存储字面量各自舍入 ≤ ulp(1.7e308)/2 ≈ 1e292 ⇒ 差的相对界 ~2e-8
        // （分析上界；缩放往返本身精确——ScaleDown/Rescale 是 2 的幂缩放，近等差值由 Sterbenz 引理保证精确）。
        // 核心层按存储坐标的精确有理值计算缩放距离，重缩放恢复到该界内。
        Assert.True(Math.Abs(rescaled - 1e300) <= 2e-8 * 1e300, $"rescaled={rescaled}");
    }

    // ---------- §4.4：对号减法溢出（world 差直接不可表示，缩放核心必须存活） ----------

    [Fact]
    public void OppositeSignOverflow_VertexPair_ScaledCoreSurvives()
    {
        // ±1.7e308：原始差 3.4e308 溢出；P 在中心线上 → Exact。
        var line = LineItem(4.0, new ScenePoint(-1.7e308, 0), new ScenePoint(1.7e308, 0));
        var candidate = Assert.IsType<SceneHitCandidate>(Evaluate(line, 0, 0).Candidate);
        Assert.Equal(SceneHitClass.Exact, candidate.RepresentativeEvidence.Class);
    }

    // ---------- §4.4：subnormal 差 ----------

    [Fact]
    public void SubnormalDelta_SegmentDecisionIsExact()
    {
        // 段 [(0,0),(0,5e-324)]（subnormal 端点），P = (0, 1e-320)：真距离 ≈ 1e-320 << h = 0.25 → Exact。
        var line = LineItem(0.5, new ScenePoint(0, 0), new ScenePoint(0, 5e-324));
        var candidate = Assert.IsType<SceneHitCandidate>(Evaluate(line, 0, 1e-320).Candidate);
        Assert.Equal(SceneHitClass.Exact, candidate.RepresentativeEvidence.Class);
    }

    // ---------- §4.4：h + T 溢出为 +∞（阈值不可表示但比较仍可证正确） ----------

    [Fact]
    public void NearThresholdOverflow_FiniteDistanceClassifiesCorrectly()
    {
        // h = MaxValue/2，T = MaxValue ⇒ h + T = +∞：d = 1e308 ∈ (h, +∞) → Near（真值可证）。
        // 宽 MaxValue 必须配极小 zoom 才能通过设备长度转换镜像（renderer 语义）。
        var tinyZoomScalars = new SceneHitQueryScalars(Zoom: 1e-280, RenderScaling: 1, CameraX: 0, CameraY: 0, ViewportWidth: 800, ViewportHeight: 800);
        var line = LineItem(double.MaxValue, new ScenePoint(0, 0), new ScenePoint(10, 0));
        var evaluation = SceneHitEvaluator.EvaluateItem(line, new ScenePoint(5, 1e308), double.MaxValue, tinyZoomScalars);
        var candidate = Assert.IsType<SceneHitCandidate>(evaluation.Candidate);
        Assert.Equal(SceneHitClass.Near, candidate.RepresentativeEvidence.Class);
        Assert.Equal(1e308 - double.MaxValue / 2, candidate.RepresentativeEvidence.FootprintDistanceMapUnits, 6);
    }

    // ---------- §4.4：绝对距离不可表示的归一化比较（N9 主探针的同族） ----------

    [Fact]
    public void UnrepresentableAbsoluteDistance_ProvablyBeyondThreshold_NoHit()
    {
        // fill-only marker：d 重缩放溢出 ⇒ +∞ ⇒ 超出 r + T ⇒ NoHit（非 Indeterminate）。
        var marker = PointItem(1.5e308, 0, radius: 1.0, width: 0);
        var evaluation = Evaluate(marker, -1.5e308, 0);
        Assert.True(evaluation.NoCandidate);
        Assert.Null(evaluation.Failure);
    }

    // ---------- §4.4：大偏移 + 细薄特征 + 近共线边的 parity（精确谓词 vs Oracle） ----------

    [Fact]
    public void ThinFeatureWithHugeOffset_ParityMatchesExactOracle()
    {
        // 极薄三角形（高 1、宽 2e300）：P 在薄边附近，parity 由过滤谓词/精确兜底判定。
        var thin = PolygonItem(0,
            new ScenePoint(0, 0), new ScenePoint(2e300, 0), new ScenePoint(1e300, 1.0));
        var queryPoint = new ScenePoint(1e300, 0.5);
        var evaluation = Evaluate(thin, queryPoint.X, queryPoint.Y);

        var oracleRings = new List<IReadOnlyList<ScenePoint>>
        {
            new[] { new ScenePoint(0, 0), new ScenePoint(2e300, 0), new ScenePoint(1e300, 1.0) },
        };
        var oracleInside = SceneHitOracles.EvenOddContains(oracleRings, queryPoint);
        if (oracleInside)
        {
            var candidate = Assert.IsType<SceneHitCandidate>(evaluation.Candidate);
            Assert.Equal(SceneHitClass.Exact, candidate.RepresentativeEvidence.Class);
        }
        else
        {
            // 环外：d_ring ~ 0.5 << T → Near（fill-only）。
            var candidate = Assert.IsType<SceneHitCandidate>(evaluation.Candidate);
            Assert.Equal(SceneHitClass.Near, candidate.RepresentativeEvidence.Class);
        }
    }

    [Fact]
    public void NearCollinearEdges_ParityAgreesWithExactOracle()
    {
        // 近共线四边形（1e-15 级偏斜）：任一点的 parity 必须与精确 Oracle 一致。
        var quad = PolygonItem(0,
            new ScenePoint(0, 0), new ScenePoint(100, 0),
            new ScenePoint(100, 100 + 1e-15), new ScenePoint(0, 100));
        foreach (var p in new[] { (50.0, 50.0), (50.0, 99.99999999999999), (150.0, 50.0), (-1e-15, 50.0) })
        {
            var evaluation = Evaluate(quad, p.Item1, p.Item2);
            var rings = new List<IReadOnlyList<ScenePoint>>
            {
                new[] { new ScenePoint(0, 0), new ScenePoint(100, 0), new ScenePoint(100, 100 + 1e-15), new ScenePoint(0, 100) },
            };
            var oracleInside = SceneHitOracles.EvenOddContains(rings, new ScenePoint(p.Item1, p.Item2));
            if (oracleInside)
                Assert.Equal(SceneHitClass.Exact, evaluation.Candidate!.RepresentativeEvidence.Class);
            else
                Assert.True(evaluation.NoCandidate || evaluation.Candidate!.RepresentativeEvidence.Class == SceneHitClass.Near);
        }
    }

    // ---------- 缩放指数极端（zoom 无关的纯核心层） ----------

    [Fact]
    public void ScaleExponent_CoversFullBinary64Range()
    {
        Assert.Equal(0, SceneHitGeometry.ComputeScaleExponent(new ScenePoint(0, 0), Array.Empty<ScenePoint>()));
        Assert.Equal(1024, SceneHitGeometry.ComputeScaleExponent(new ScenePoint(double.MaxValue, 0), Array.Empty<ScenePoint>()));
        Assert.Equal(-1073, SceneHitGeometry.ComputeScaleExponent(new ScenePoint(5e-324, 0), Array.Empty<ScenePoint>()));
        // 缩放值必须落在 (−1, 1]。
        var scaled = SceneHitGeometry.ScaleDown(double.MaxValue, 1024);
        Assert.True(scaled <= 1.0 && scaled > 0.5);
    }

    // ---------- 设备长度镜像的极端矩阵（Presentation 侧自洽；与 Desktop 真实实现的对照在 P5） ----------

    [Theory]
    [InlineData(1e-320, 1e20)]     // T_px 下溢族
    [InlineData(1e300, 1e-100)]    // 溢出族
    [InlineData(0.0, 1.0)]         // 零长度
    [InlineData(double.MaxValue, 1.0)]  // device 超 float
    [InlineData(1.0, 5e-324)]      // 极小 zoom
    public void DeviceLengthMirror_MatchesDocumentedSemantics(double mapLength, double zoom)
    {
        var expected = DevicePixelReference(mapLength, zoom, 1.0);
        Assert.Equal(expected.success, SceneHitGeometry.TryConvertDeviceLength(mapLength, zoom, 1.0, out var deviceLength));
        if (expected.success)
            Assert.Equal(expected.value, deviceLength);
    }

    /// <summary>独立重实现（不调用被测镜像；与 DevicePixel 语义逐条对照的参照）。</summary>
    private static (bool success, float value) DevicePixelReference(double mapLength, double zoom, double renderScaling)
    {
        if (!double.IsFinite(mapLength) || mapLength < 0 || !double.IsFinite(zoom) || zoom <= 0 || !double.IsFinite(renderScaling) || renderScaling <= 0)
            return (false, 0f);
        var logical = mapLength * zoom;
        if (!double.IsFinite(logical))
            return (false, 0f);
        var scaled = logical * renderScaling;
        if (!double.IsFinite(scaled) || scaled > (double)float.MaxValue)
            return (false, 0f);
        var narrowed = (float)scaled;
        return float.IsFinite(narrowed) ? (true, narrowed) : (false, 0f);
    }
}
