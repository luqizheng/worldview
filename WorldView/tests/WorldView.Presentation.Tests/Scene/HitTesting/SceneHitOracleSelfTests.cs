using System;
using System.Collections.Generic;
using System.Linq;
using WorldView.Presentation.Scene;
using Xunit;

namespace WorldView.Presentation.Tests.Scene.HitTesting;

/// <summary>
/// G3 P1 Oracle 自检（实现任务 §6 阶段 2：在接触生产评估器之前证明 Oracle 自身正确）。
/// 已知答案用例 + 交叉验证（精确算术 vs 暴力采样；两种奇偶约定逐案对账）。
/// </summary>
public sealed class SceneHitOracleSelfTests
{
    // ---------- ExactDouble 引擎 ----------

    [Fact]
    public void ExactDouble_DecomposesDoubleExactly()
    {
        // 0.1 在 binary64 中是最接近的有理数——分解必须精确还原它（而不是十进制 1/10）。
        var exact = ExactDouble.From(0.1);
        Assert.Equal(BitConverter.DoubleToInt64Bits(0.1), BitConverter.DoubleToInt64Bits(exact.ToApproximateDouble()));

        // subnormal 精确分解。
        var tiny = ExactDouble.From(double.MinValue / 4);
        Assert.Equal(double.MinValue / 4, tiny.ToApproximateDouble());

        Assert.Equal(0, ExactDouble.From(0d).Sign);
        Assert.True(ExactDouble.From(0d).IsZero);
    }

    [Fact]
    public void ExactDouble_SubtractionIsExactWhereBinary64Rounds()
    {
        // 1e300 − 1e284：binary64 中大数吃小数（结果精确等于 1e300 的 double）；
        // 精确算术必须保留小项——差严格为正、严格小于大数本身、且不等于大数。
        var large = ExactDouble.From(1e300);
        var small = ExactDouble.From(1e284);
        var difference = large - small;
        Assert.True(difference > ExactDouble.From(9.9e299));
        Assert.True(difference < large);
        Assert.False(difference.Equals(large));

        // binary64: 2^53 + 1 不可表示（+1 被吃掉）；精确算术必须找回 1。
        Assert.Equal(0, (ExactDouble.From(9007199254740992d) + ExactDouble.From(1d)
            - ExactDouble.From(9007199254740992d)).CompareTo(ExactDouble.From(1d)));

        // binary64: 0.1 + 0.2 != 0.3；精确算术: 0.1+0.2 > 0.3。
        Assert.True(ExactDouble.From(0.1) + ExactDouble.From(0.2) > ExactDouble.From(0.3));
    }

    [Fact]
    public void ExactDouble_CompareAcrossWildlyDifferentExponents()
    {
        Assert.True(ExactDouble.From(double.MinValue) < ExactDouble.From(-1.5e308));
        Assert.True(ExactDouble.From(1.5e308) < ExactDouble.From(double.MaxValue));
        Assert.True(ExactDouble.From(5e-324) > ExactDouble.From(0d));
        Assert.True(ExactDouble.From(-5e-324) < ExactDouble.From(0d));
        Assert.Equal(0, ExactDouble.From(2.5).CompareTo(ExactDouble.From(2.5)));
    }

    // ---------- Oracle 1：EvenOdd 包含 ----------

    [Fact]
    public void EvenOdd_SimpleQuadInteriorAndExterior()
    {
        var ring = new SceneRing(new[]
        {
            new ScenePoint(0, 0), new ScenePoint(10, 0), new ScenePoint(10, 10), new ScenePoint(0, 10),
        });
        Assert.True(SceneHitOracles.EvenOddContains(new[] { ring.Vertices }, new ScenePoint(5, 5)));
        Assert.False(SceneHitOracles.EvenOddContains(new[] { ring.Vertices }, new ScenePoint(15, 5)));
        Assert.False(SceneHitOracles.EvenOddContains(new[] { ring.Vertices }, new ScenePoint(-0.5, 5)));
    }

    [Fact]
    public void EvenOdd_TwoLevelNest_HoleIsEven()
    {
        var outer = new SceneRing(new[]
        {
            new ScenePoint(0, 0), new ScenePoint(20, 0), new ScenePoint(20, 20), new ScenePoint(0, 20),
        });
        var hole = new SceneRing(new[]
        {
            new ScenePoint(5, 5), new ScenePoint(15, 5), new ScenePoint(15, 15), new ScenePoint(5, 15),
        });
        Assert.True(SceneHitOracles.EvenOddContains(new[] { outer.Vertices, hole.Vertices }, new ScenePoint(2, 10)));
        Assert.False(SceneHitOracles.EvenOddContains(new[] { outer.Vertices, hole.Vertices }, new ScenePoint(10, 10)));
    }

    [Fact]
    public void EvenOdd_ThreeLevelNest_FillHoleFill()
    {
        var l1 = Square(0, 30);
        var l2 = Square(5, 25);
        var l3 = Square(10, 20);
        var rings = new[] { l1.Vertices, l2.Vertices, l3.Vertices };
        Assert.True(SceneHitOracles.EvenOddContains(rings, new ScenePoint(2, 2)));    // 深度1 fill
        Assert.False(SceneHitOracles.EvenOddContains(rings, new ScenePoint(7, 7)));   // 深度2 hole
        Assert.True(SceneHitOracles.EvenOddContains(rings, new ScenePoint(15, 15)));  // 深度3 fill
    }

    [Fact]
    public void EvenOdd_RingOrderAndWindingIrrelevant()
    {
        var l1 = Square(0, 30);
        var l2 = Square(5, 25);
        var l3 = Square(10, 20);
        var forward = new[] { l1.Vertices, l2.Vertices, l3.Vertices };
        var reversedOrder = new[] { l3.Vertices, l1.Vertices, l2.Vertices };
        var mixedWinding = new[] { l1.Vertices, WindReversed(l2), l3.Vertices };
        var allReversed = new[] { WindReversed(l1), WindReversed(l2), WindReversed(l3) };

        foreach (var permutation in new[] { forward, reversedOrder, mixedWinding, allReversed })
        {
            Assert.True(SceneHitOracles.EvenOddContains(permutation, new ScenePoint(2, 2)));
            Assert.False(SceneHitOracles.EvenOddContains(permutation, new ScenePoint(7, 7)));
            Assert.True(SceneHitOracles.EvenOddContains(permutation, new ScenePoint(15, 15)));
        }
    }

    [Fact]
    public void EvenOdd_BowtieParityMatchesHandComputation()
    {
        // 蝶形环 (0,0)(4,4)(4,0)(0,4)。y=2 处四个边的 x 交点：对角线 x=y → x*=2（两次），
        // 右竖边 x*=4，左竖边 x*=0。逐点向右计数（手算）：
        //   P=(1,2)：右侧 x* ∈ {2,2,4} → 3（奇）→ 内部；
        //   P=(3,2)：右侧 x* ∈ {4}   → 1（奇）→ 内部；
        //   P=(5,2)：右侧无          → 0（偶）→ 外部；
        //   P=(−1,2)：右侧 x* ∈ {0,2,2,4} → 4（偶）→ 外部。
        var ring = new SceneRing(new[]
        {
            new ScenePoint(0, 0), new ScenePoint(4, 4), new ScenePoint(4, 0), new ScenePoint(0, 4),
        });
        Assert.True(SceneHitOracles.EvenOddContains(new[] { ring.Vertices }, new ScenePoint(1, 2)));
        Assert.True(SceneHitOracles.EvenOddContains(new[] { ring.Vertices }, new ScenePoint(3, 2)));
        Assert.False(SceneHitOracles.EvenOddContains(new[] { ring.Vertices }, new ScenePoint(5, 2)));
        Assert.False(SceneHitOracles.EvenOddContains(new[] { ring.Vertices }, new ScenePoint(-1, 2)));
    }

    [Fact]
    public void EvenOdd_VertexOnRay_IsDeterministicHalfOpen()
    {
        // 菱形顶点 (2,2) 恰在射线 y=2 上：约定把「等于下边」计入、「等于上边」不计——
        // 对每个候选点给出确定性结果且与穿过该顶点的边数奇偶一致（手工核算）。
        var ring = new SceneRing(new[]
        {
            new ScenePoint(0, 0), new ScenePoint(2, 2), new ScenePoint(4, 0), new ScenePoint(2, -2),
        });
        // P=(1,2)：四边 lower/upper：0..2、0..2、−2..0、−2..0 —— 恰在 upper=2 上的两条边
        // 因 upper 严格性不计；范围不含 2 的两条不计 → 0 条 → 外部（射线擦过顶点）。
        Assert.False(SceneHitOracles.EvenOddContains(new[] { ring.Vertices }, new ScenePoint(1, 2)));
        // P=(3,2)：同样 0 条计入 → 外部。
        Assert.False(SceneHitOracles.EvenOddContains(new[] { ring.Vertices }, new ScenePoint(3, 2)));
        // P=(2,1)：边 (0,0)→(2,2)：lower 0 ≤ 1 < 2 ✓，x* = 0 + (1)(2)/2 = 1 → Px=2 > 1 不计；
        // 边 (2,2)→(4,0)：x* = 2 + (1−2)(2)/(−2) = 3 > 2 计 1；(4,0)→(2,-2) 范围不含 1；
        // (2,-2)→(0,0) 不含。共 1 → 内部。
        Assert.True(SceneHitOracles.EvenOddContains(new[] { ring.Vertices }, new ScenePoint(2, 1)));
    }

    [Fact]
    public void EvenOdd_HorizontalEdgesNeverCross()
    {
        var ring = new SceneRing(new[]
        {
            new ScenePoint(0, 5), new ScenePoint(10, 5), new ScenePoint(10, 6), new ScenePoint(0, 6),
        });
        // 射线恰好沿两条水平边（y=5 与 y=6）：水平边永不计入。
        // P=(3,5)：恰在下边（半开约定下边计入 → 右竖边 x*=10 计 1 → 奇 → 视作内部）。
        // 边界点的奇偶由约定决定（生产端以 d_ring==0 边界规则裁决，不依赖 parity）；
        // 本用例固定 oracle 约定本身的确定性。
        Assert.True(SceneHitOracles.EvenOddContains(new[] { ring.Vertices }, new ScenePoint(3, 5)));
        // P=(3,6)：恰在上边（upper 严格 → 两条竖边都不计 → 偶 → 外部）。
        Assert.False(SceneHitOracles.EvenOddContains(new[] { ring.Vertices }, new ScenePoint(3, 6)));
        Assert.True(SceneHitOracles.EvenOddContains(new[] { ring.Vertices }, new ScenePoint(3, 5.5)));
    }

    [Fact]
    public void EvenOdd_ClosingSegmentIsIncluded()
    {
        // 三角形：查询点位于「首尾顶点连线」内侧——只有含闭合边才算对。
        var ring = new SceneRing(new[]
        {
            new ScenePoint(0, 0), new ScenePoint(10, 0), new ScenePoint(0, 10),
        });
        Assert.True(SceneHitOracles.EvenOddContains(new[] { ring.Vertices }, new ScenePoint(1, 1)));
        Assert.False(SceneHitOracles.EvenOddContains(new[] { ring.Vertices }, new ScenePoint(9, 9)));
    }

    // ---------- Oracle 2：精确距离 ----------

    [Fact]
    public void SegmentDistance_EndpointClampAndInteriorProjection()
    {
        var a = new ScenePoint(0, 0);
        var b = new ScenePoint(8, 0);
        // 端点 clamp：距离 = 3（平方 9）。
        Assert.Equal(3d, SceneHitOracles.SquaredDistanceToPoint(new ScenePoint(-3, 0), a, b).ToApproximateDistance(), 12);
        // 内点投影：(3,4) → d=4，d²=16（有理 interior 分支）。
        var interior = SceneHitOracles.SquaredDistanceToPoint(new ScenePoint(3, 4), a, b);
        Assert.Equal(4d, interior.ToApproximateDistance(), 12);
        // 精确阈值比较：16 vs 4²。
        Assert.Equal(0, interior.CompareToSquaredThreshold(16d));
        Assert.True(interior.CompareToSquaredThreshold(16.0000000000001) < 0);
        Assert.True(interior.CompareToSquaredThreshold(15.9999999999999) > 0);
    }

    [Fact]
    public void SegmentDistance_ZeroLengthSegment_IsDistanceToEndpoint()
    {
        var a = new ScenePoint(5, 5);
        var d = SceneHitOracles.SquaredDistanceToPoint(new ScenePoint(5, 9), a, a);
        Assert.Equal(4d, d.ToApproximateDistance(), 12);
    }

    [Fact]
    public void SegmentDistance_DiagonalProjection_ExactRational()
    {
        // 段 (0,0)→(4,4)，P=(2,0)：垂足 (1,1)，d² = 2（精确有理 2/1）。
        var d = SceneHitOracles.SquaredDistanceToPoint(new ScenePoint(2, 0), new ScenePoint(0, 0), new ScenePoint(4, 4));
        Assert.Equal(0, d.CompareToSquaredThreshold(2d)); // d² == 2 精确
        Assert.Equal(Math.Sqrt(2), d.ToApproximateDistance(), 12);
    }

    [Fact]
    public void SegmentDistance_BruteForceSamplingCrossCheck()
    {
        // 独立暴力采样交叉验证（V0.1 §12.1 Oracle 2 的 sanity 检查）。
        var rnd = new Random(20261216);
        for (var caseIndex = 0; caseIndex < 200; caseIndex++)
        {
            var a = new ScenePoint(rnd.Next(-50, 50), rnd.Next(-50, 50));
            var b = new ScenePoint(rnd.Next(-50, 50), rnd.Next(-50, 50));
            var p = new ScenePoint(rnd.Next(-60, 60) + rnd.NextDouble(), rnd.Next(-60, 60) + rnd.NextDouble());
            var expected = SceneHitOracles.SquaredDistanceToPoint(p, a, b).ToApproximateDistance();
            var bruteForce = BruteForceSegmentDistance(p, a, b, samples: 200_000);
            // 采样上界：最大半段长的 1/步数（端点 clamp 由采样自然覆盖端点附近）。
            var segmentLength = Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
            var upperBound = expected + segmentLength / 2 / 100_000 + 1e-9;
            Assert.True(bruteForce <= upperBound + 1e-9,
                $"case {caseIndex}: analytic={expected} brute={bruteForce} bound={upperBound}");
            Assert.True(bruteForce >= expected - 1e-9,
                $"case {caseIndex}: analytic below brute force analytic={expected} brute={bruteForce}");
        }
    }

    [Fact]
    public void RingsDistance_IncludesImplicitClosingSegment()
    {
        var ring = new SceneRing(new[]
        {
            new ScenePoint(0, 0), new ScenePoint(10, 0), new ScenePoint(0, 10),
        });
        // P=(−3,5)：到闭合边 (0,10)→(0,0)（x=0, y∈[0,10]）的距离 = 3（垂足 (0,5) 在段内）；
        // 到另两条边（底边 34、斜边 32）都更远 → 最小值 9 由闭合边贡献。
        var d = SceneHitOracles.MinSquaredDistanceToRings(new ScenePoint(-3, 5), new[] { ring.Vertices });
        Assert.Equal(0, d.CompareToSquaredThreshold(9d));
    }

    // ---------- Oracle 3：圆 footprint ----------

    [Fact]
    public void CircleFootprint_DirectComparison()
    {
        var d = SceneHitOracles.SquaredDistanceToPoint(new ScenePoint(3, 4), new ScenePoint(0, 0));
        Assert.Equal(0, d.CompareToSquaredThreshold(25d));
        Assert.Equal(0, d.CompareToSquaredThreshold(24.999999999999999)); // 精确有理比较不受 double 噪声影响
        Assert.True(d.CompareToSquaredThreshold(26d) < 0);
    }

    // ---------- Oracle 4 支撑：绘制序键 ----------

    [Fact]
    public void DrawOrderKey_StableSortCollectionOrderForEqualOrderLayers()
    {
        var early = SceneHitFixtures.PointItem(0, 0, SceneHitFixtures.PointFillOnly(1));
        var later = SceneHitFixtures.PointItem(5, 5, SceneHitFixtures.PointFillOnly(1));
        var layerA = new SceneLayer(SceneLayerIds.MapGeometry, 7, new SceneItem[] { early });
        var layerB = new SceneLayer(SceneLayerIds.MapGeometry, 7, new SceneItem[] { later });
        var snapshot = SceneHitFixtures.SnapshotLayers(layerA, layerB);

        // 同 Order：集合顺序即稳定排序顺序；后收集者绘制序更高（paintSequence 更大）。
        var (earlyPaint, _) = SceneHitOracles.DrawOrderKey(snapshot, early);
        var (laterPaint, _) = SceneHitOracles.DrawOrderKey(snapshot, later);
        Assert.True(laterPaint > earlyPaint);
    }

    [Fact]
    public void DrawOrderKey_HigherOrderPaintsLater()
    {
        var low = SceneHitFixtures.PointItem(0, 0, SceneHitFixtures.PointFillOnly(1));
        var high = SceneHitFixtures.PointItem(5, 5, SceneHitFixtures.PointFillOnly(1));
        var snapshot = SceneHitFixtures.SnapshotLayers(
            new SceneLayer(SceneLayerIds.MapGeometry, 1, new SceneItem[] { high }),
            new SceneLayer(SceneLayerIds.MapGeometry, 9, new SceneItem[] { low }));
        var (lowPaint, _) = SceneHitOracles.DrawOrderKey(snapshot, low);
        var (highPaint, _) = SceneHitOracles.DrawOrderKey(snapshot, high);
        Assert.True(highPaint < lowPaint); // Order=9 的层绘制序更大
    }

    [Fact]
    public void EligibleItems_IgnoresBackgroundAndEmptyBounds()
    {
        var background = new BlankBackgroundItem(SceneItemIds.BlankBackground, NeutralBackgroundTokens.BuiltinNeutralV1);
        var visible = SceneHitFixtures.PointItem(0, 0, SceneHitFixtures.PointFillOnly(1));
        var snapshot = SceneHitFixtures.SnapshotLayers(
            new SceneLayer(SceneLayerIds.Background, 0, new SceneItem[] { background }),
            new SceneLayer(SceneLayerIds.MapGeometry, 1, new SceneItem[] { visible }));
        var items = SceneHitOracles.EnumerateEligibleItems(snapshot);
        Assert.Single(items);
        Assert.Same(visible, items[0]);
    }

    // ---------- 辅助 ----------

    private static SceneRing Square(double min, double max) => new(new[]
    {
        new ScenePoint(min, min), new ScenePoint(max, min), new ScenePoint(max, max), new ScenePoint(min, max),
    });

    private static IReadOnlyList<ScenePoint> WindReversed(SceneRing ring)
        => ring.Vertices.Reverse().ToList();

    /// <summary>沿段均匀采样取最小点距（独立于闭式解的实现路径）。</summary>
    private static double BruteForceSegmentDistance(ScenePoint p, ScenePoint a, ScenePoint b, int samples)
    {
        var best = double.MaxValue;
        for (var i = 0; i <= samples; i++)
        {
            var t = (double)i / samples;
            var x = a.X + t * (b.X - a.X);
            var y = a.Y + t * (b.Y - a.Y);
            var distance = BruteForcePointDistance(p.X - x, p.Y - y);
            if (distance < best)
                best = distance;
        }
        return best;
    }

    /// <summary>平凡欧氏距离（夹具坐标有界，平方和不会溢出；独立于生产的缩放 hypot）。</summary>
    private static double BruteForcePointDistance(double dx, double dy)
        => Math.Sqrt(dx * dx + dy * dy);
}
