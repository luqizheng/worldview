using System;
using System.Collections.Generic;
using System.Numerics;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Scene.Snapping;
using Xunit;
using static WorldView.Presentation.Tests.Scene.HitTesting.ExactDouble;

namespace WorldView.Presentation.Tests.Scene.Snapping;

/// <summary>
/// G4 Oracle 自检（P5 纪律：Oracle 自检先于任何生产评估器测试——G3 同一纪律）。
/// 验证精确引擎已知答案（含 binary64 丢失案例）、精确变换、闭线段投影三分支、
/// 有理数距离²比较与平局规则，全部手算核对。
/// </summary>
public sealed class SceneSnapOracleSelfTests
{
    private static SceneSnapFrameScalars Default => SceneSnapFixtures.Scalars();

    // ---------- 精确引擎已知答案 ----------

    [Fact]
    public void ExactEngine_Binary64LossyCases_AreExact()
    {
        // 0.1 + 0.2 在 binary64 = 0.30000000000000004，精确引擎给出精确和（dyadic）。
        var sum = From(0.1) + From(0.2);
        Assert.NotEqual(From(0.3), sum);
        // 精确和 ≠ binary64 舍入和（差 1 ulp）——这正是精确引擎的存在意义。
        Assert.NotEqual(From(0.1 + 0.2), sum);

        // 大数吞小数：binary64 把 2⁵³+1 吸收为 2⁵³，精确引擎如实区分（这不是引擎缺陷而是其用途）。
        Assert.NotEqual(From(Math.Pow(2, 53)), From(Math.Pow(2, 53)) + From(1));
        Assert.NotEqual(From(Math.Pow(2, 53)), From(Math.Pow(2, 53)) + From(0.5));
        Assert.Equal(From(Math.Pow(2, 53)), From(Math.Pow(2, 53) + 1)); // binary64 舍入后的分解

        // 负零与零精确相等。
        Assert.Equal(From(0.0), From(-0.0));
    }

    [Fact]
    public void ExactEngine_Subnormals_DecomposeExactly()
    {
        var subnormal = double.Epsilon; // 2⁻¹⁰⁷⁴
        var value = From(subnormal);
        Assert.Equal(new BigInteger(1), value.Mantissa);
        Assert.Equal(-1074, value.Exponent);
        Assert.Equal(From(double.Epsilon * 3), From(subnormal) + From(subnormal) + From(subnormal));
    }

    // ---------- 精确变换 ----------

    [Fact]
    public void ExactLogical_DyadicFrame_IsHandComputed()
    {
        var scalars = Default; // w=h=800, cam=(0,0), zoom=1
        Assert.Equal(From(400), SceneSnapOracles.ExactLogical(0, scalars, xAxis: true));
        Assert.Equal(From(408), SceneSnapOracles.ExactLogical(8, scalars, xAxis: true));
        Assert.Equal(From(392), SceneSnapOracles.ExactLogical(-8, scalars, xAxis: true));
    }

    [Fact]
    public void ExactLogical_ZoomScalesExactly()
    {
        var scalars = SceneSnapFixtures.Scalars(zoom: 2, cameraX: 0);
        Assert.Equal(From(416), SceneSnapOracles.ExactLogical(8, scalars, xAxis: true)); // 400 + 8·2
        var shifted = SceneSnapFixtures.Scalars(zoom: 2, cameraX: 10);
        Assert.Equal(From(396), SceneSnapOracles.ExactLogical(8, shifted, xAxis: true)); // 400 + (8−10)·2
    }

    // ---------- 精确 Point 距离² ----------

    [Fact]
    public void ExactPointDistance_KnownAnswers()
    {
        var scalars = Default;
        var pointer = SceneSnapFixtures.Center();

        // 点在 (392,400)：逻辑距离 8 → d² = 64。
        Assert.Equal(From(64), SceneSnapOracles.ExactPointSquaredLogicalDistance(new ScenePoint(-8, 0), scalars, pointer));
        // 点在 (396,400)：距离 4 → d² = 16。
        Assert.Equal(From(16), SceneSnapOracles.ExactPointSquaredLogicalDistance(new ScenePoint(-4, 0), scalars, pointer));
        // 3-4-5：偏移 (3,4)（逻辑 (403,404)）→ d² = 25。
        Assert.Equal(From(25), SceneSnapOracles.ExactPointSquaredLogicalDistance(new ScenePoint(3, 4), scalars, pointer));
    }

    // ---------- 精确线段投影 ----------

    [Fact]
    public void ExactSegment_InteriorBranch_KnownAnswer()
    {
        var scalars = Default;
        var pointer = SceneSnapFixtures.Center();

        // 水平线段 (−10,4)-(10,4)（逻辑 (390,404)-(410,404)）：指针逻辑 (400,400) → t=0.5，最近点逻辑 (400,404)，d² = 16。
        var result = SceneSnapOracles.ExactSegment(new ScenePoint(-10, 4), new ScenePoint(10, 4), scalars, pointer);
        Assert.Equal(1, result.Branch);
        // d² = |dot·Δ − pa·len2|² / len2⁴：原始分子 = 1600² = 2,560,000，分母 = 400² = 160,000 → d² = 16 精确。
        Assert.Equal(From(2560000), result.SquaredDistance.Numerator);
        Assert.Equal(From(160000), result.SquaredDistance.Denominator);
        Assert.Equal(0, result.SquaredDistance.Numerator.CompareTo(From(16) * result.SquaredDistance.Denominator));
        // t = 0.5 精确（dot = (400−390)·20 + (400−404)·0 = 200；len2 = 400 → t = 1/2）。
        Assert.Equal(From(200), result.Parameter.Numerator);
        Assert.Equal(From(400), result.Parameter.Denominator);
    }

    [Fact]
    public void ExactSegment_EndpointClamps_Exact()
    {
        var scalars = Default;
        var pointer = SceneSnapFixtures.Center();

        // 指针在线段左侧之外：逻辑 (384,400) 到逻辑 (390,404)-(410,404) → t=0，目标 A，d² = 6²+4² = 52。
        var left = SceneSnapOracles.ExactSegment(new ScenePoint(-10, 4), new ScenePoint(10, 4),
            scalars, new SceneSnapLogicalPointer(384, 400));
        Assert.Equal(0, left.Branch);
        Assert.Equal(From(52), left.SquaredDistance.Numerator);
        Assert.Equal(From(0), left.Parameter.Numerator);

        // 指针右侧之外：逻辑 (416,400) → t=1，目标 B，d² = 6²+4² = 52。
        var right = SceneSnapOracles.ExactSegment(new ScenePoint(-10, 4), new ScenePoint(10, 4),
            scalars, new SceneSnapLogicalPointer(416, 400));
        Assert.Equal(2, right.Branch);
        Assert.Equal(From(52), right.SquaredDistance.Numerator);
        Assert.Equal(From(1), right.Parameter.Numerator);
    }

    [Fact]
    public void ExactSegment_ZeroLength_IsEndpointCandidate()
    {
        var scalars = Default;
        var result = SceneSnapOracles.ExactSegment(
            new ScenePoint(-4, 0), new ScenePoint(-4, 0), scalars, SceneSnapFixtures.Center());
        Assert.Equal(3, result.Branch);
        Assert.Equal(From(16), result.SquaredDistance.Numerator); // 距离 4
        Assert.Equal(From(0), result.Parameter.Numerator);
    }

    [Fact]
    public void ExactSegment_NonDyadicProjection_DistanceIsExact()
    {
        var scalars = Default;
        var pointer = SceneSnapFixtures.Center();

        // 斜线段 (−10,0)-(2,9)（逻辑 (390,400)-(402,409)）：pa = (10,0)，dot = 120，len2 = 225 → t = 8/15（非 dyadic）。
        var result = SceneSnapOracles.ExactSegment(new ScenePoint(-10, 0), new ScenePoint(2, 9), scalars, pointer);
        Assert.Equal(1, result.Branch);
        Assert.Equal(From(120), result.Parameter.Numerator);
        Assert.Equal(From(225), result.Parameter.Denominator);
        // 手算：pa = (400−390, 400−400) = (10, 0)；dot = 10·12 + 0·9 = 120；len2 = 12²+9² = 225
        // → t = 120/225 = 8/15（非 dyadic）；
        // Q − p = (8/15)·(12,9) − (10,0) = (96/15−10, 72/15) = (−54/15, 72/15)
        // d² = (54² + 72²)/15² = 8100/225 = 36（垂足恰在距离 6 处，手算自洽 ✓）。
        // 精确形式：num = |dot·Δ − pa·len2|² = |(1440−2250, 1080)|² = 810²+1080² = 1822500；den = 225² = 50625。
        Assert.Equal(From(1822500), result.SquaredDistance.Numerator);
        Assert.Equal(From(50625), result.SquaredDistance.Denominator);
        Assert.Equal(0, result.SquaredDistance.Numerator.CompareTo(From(36) * result.SquaredDistance.Denominator)); // d² = 36 精确
    }

    // ---------- 有理数比较 ----------

    [Fact]
    public void ExactRatio_Compare_CrossMultiplicationExact()
    {
        var half = new SceneSnapOracles.ExactRatio(From(1), From(2));
        var third = new SceneSnapOracles.ExactRatio(From(1), From(3));
        Assert.True(third <= half);
        Assert.False(half <= third);

        // 非常见分母：1/49 vs 2/97（1/49 ≈ 0.020408 > 2/97 ≈ 0.020619？→ 2/97 更大）。
        var a = new SceneSnapOracles.ExactRatio(From(1), From(49));
        var b = new SceneSnapOracles.ExactRatio(From(2), From(97));
        Assert.True(a <= b);
    }

    // ---------- 胜者 Oracle：平局规则 ----------

    [Fact]
    public void OracleTieRules_PointBeforeLine_ThenIdentityOrder()
    {
        var scalars = Default;
        var pointer = SceneSnapFixtures.Center();

        // 距离精确相等的 Point 与 Line：Point (408,400)（d=8）与线段 (408,392)-(408,408)（d=8）。
        var point = SceneSnapFixtures.PointItemControlled(8, 0, SceneSnapFixtures.OrderedObjectIdentity2);
        var line = new SceneLineItem(
            SceneSnapFixtures.ControlledSource("river", SceneSnapFixtures.OrderedObjectIdentity1),
            new[] { SceneSnapFixtures.Polyline(new ScenePoint(8, -8), new ScenePoint(8, 8)) },
            new SceneStyle(null, new SceneColor(0, 90, 200, 255), 1.0, 0));
        var snapshot = SceneSnapFixtures.Snapshot(point, line);

        var answer = SceneSnapOracles.ExpectedAnswer(snapshot, scalars, pointer, 8.0, SceneSnapKinds.All);
        Assert.Equal(SceneSnapStatus.Proposed, answer.Status);
        Assert.Same(point, answer.Item); // 精确平局 → Point 先于 Line
        Assert.Equal(SceneSnapCandidateKind.Point, answer.Kind);

        // 两个精确等距 Point：ItemId ordinal 升序决定（控制身份 1 < 2）。
        var pointLow = SceneSnapFixtures.PointItemControlled(-8, 0, SceneSnapFixtures.OrderedObjectIdentity1);
        var pointHigh = SceneSnapFixtures.PointItemControlled(8, 0, SceneSnapFixtures.OrderedObjectIdentity2);
        var snapshot2 = SceneSnapFixtures.Snapshot(pointHigh, pointLow); // 插入顺序故意倒置
        var answer2 = SceneSnapOracles.ExpectedAnswer(snapshot2, scalars, pointer, 8.0, SceneSnapKinds.All);
        Assert.Same(pointLow, answer2.Item);
    }
}
