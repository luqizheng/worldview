using System;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Scene.Snapping;
using Xunit;

namespace WorldView.Presentation.Tests.Scene.Snapping;

/// <summary>
/// G4 Point 候选测试（合同 §9）：精确命中、容差内/边界/外、多 Point 竞争、
/// zoom 变化不变性。全部期望由独立精确 Oracle 计算（良构 dyadic 夹具上
/// 生产端 binary64 必须与解析真值一致）。
/// </summary>
public sealed class SceneSnapPointTests
{
    private static SceneSnapQueryResult Query(
        SceneSnapshot snapshot, SceneSnapFrameScalars scalars, SceneSnapLogicalPointer pointer,
        double tolerance = 8.0, SceneSnapKinds kinds = SceneSnapKinds.All, long generation = 1)
        => SceneSnapQuery.Query(snapshot, generation, null, scalars, pointer, tolerance, SceneSnapFixtures.V1(kinds));

    // ---------- 精确命中 ----------

    [Fact]
    public void Point_ExactMatch_ProposedWithZeroDistance()
    {
        var scalars = SceneSnapFixtures.Scalars();
        var snapshot = SceneSnapFixtures.Snapshot(SceneSnapFixtures.PointItem(-8, 0));
        var result = Query(snapshot, scalars, SceneSnapFixtures.Center(-8, 0));

        Assert.Equal(SceneSnapStatus.Proposed, result.Status);
        Assert.NotNull(result.Proposal);
        Assert.Equal(SceneSnapCandidateKind.Point, result.Proposal!.Kind);
        Assert.Equal(0.0, result.Proposal.DistanceLogicalPixels);
        Assert.Equal(new ScenePoint(-8, 0), result.Proposal.TargetMapPosition);
        Assert.Null(result.Proposal.SegmentParameter);
        Assert.Null(result.IndeterminateReason);
    }

    [Fact]
    public void Point_InsideTolerance_ProposedWithExactDistance()
    {
        var scalars = SceneSnapFixtures.Scalars();
        var snapshot = SceneSnapFixtures.Snapshot(SceneSnapFixtures.PointItem(-4, 3)); // 逻辑偏移 (−4, 3)，d = 5
        var result = Query(snapshot, scalars, SceneSnapFixtures.Center());

        Assert.Equal(SceneSnapStatus.Proposed, result.Status);
        Assert.Equal(5.0, result.Proposal!.DistanceLogicalPixels); // 3-4-5 精确
        Assert.Equal(new ScenePoint(-4, 3), result.Proposal.TargetMapPosition);
    }

    /// <summary>容差边界：d 恰好等于 T ⇒ inclusive Proposed（无 epsilon，合同 §5.3/§6）。</summary>
    [Fact]
    public void Point_ExactlyOnToleranceBoundary_IsInclusive()
    {
        var scalars = SceneSnapFixtures.Scalars();
        var snapshot = SceneSnapFixtures.Snapshot(SceneSnapFixtures.PointItem(-8, 0)); // d = 8 = T
        var result = Query(snapshot, scalars, SceneSnapFixtures.Center());

        Assert.Equal(SceneSnapStatus.Proposed, result.Status);
        Assert.Equal(8.0, result.Proposal!.DistanceLogicalPixels);
        Assert.Equal(8.0, result.Proposal.ToleranceLogicalPixels);
    }

    /// <summary>容差外 1 ulp：d = BitIncrement(T) ⇒ NoCandidate（无 epsilon 的精确边界）。
    /// T = 512：该量级的 ulp（5.7e-14）远小于被测位步进，逻辑坐标加法不会吸收差异。</summary>
    [Fact]
    public void Point_OneUlpOutsideTolerance_IsNoCandidate()
    {
        var scalars = SceneSnapFixtures.Scalars();
        const double tolerance = 512.0;
        var outside = Math.BitIncrement(tolerance);
        var snapshot = SceneSnapFixtures.Snapshot(SceneSnapFixtures.PointItem(-outside, 0)); // zoom 1 ⇒ map 偏移=逻辑偏移
        var result = Query(snapshot, scalars, SceneSnapFixtures.Center(), tolerance: tolerance);

        Assert.Equal(SceneSnapStatus.NoCandidate, result.Status);
        Assert.Null(result.Proposal);
        Assert.Empty(result.Failures);
    }

    /// <summary>容差内 1 ulp ⇒ Proposed（同上 T = 512 构造）。</summary>
    [Fact]
    public void Point_OneUlpInsideTolerance_IsProposed()
    {
        var scalars = SceneSnapFixtures.Scalars();
        const double tolerance = 512.0;
        var inside = Math.BitDecrement(tolerance);
        var snapshot = SceneSnapFixtures.Snapshot(SceneSnapFixtures.PointItem(-inside, 0));
        var result = Query(snapshot, scalars, SceneSnapFixtures.Center(), tolerance: tolerance);

        Assert.Equal(SceneSnapStatus.Proposed, result.Status);
        Assert.Equal(inside, result.Proposal!.DistanceLogicalPixels);
    }

    // ---------- 多 Point 竞争 ----------

    [Fact]
    public void MultiplePoints_NearestWins_OracleVerified()
    {
        var scalars = SceneSnapFixtures.Scalars();
        var near = SceneSnapFixtures.PointItem(3, 4);    // d = 5
        var far = SceneSnapFixtures.PointItem(-6, 0);    // d = 6
        var snapshot = SceneSnapFixtures.Snapshot(far, near); // 插入顺序故意倒置
        var result = Query(snapshot, scalars, SceneSnapFixtures.Center());

        var answer = SceneSnapOracles.ExpectedAnswer(snapshot, scalars, SceneSnapFixtures.Center(), 8.0, SceneSnapKinds.All);
        Assert.Equal(SceneSnapStatus.Proposed, result.Status);
        Assert.Equal(SceneSnapStatus.Proposed, answer.Status);
        Assert.Same(near, result.Proposal!.Snapshot is null ? null : FindItem(snapshot, result.Proposal.ItemId));
        Assert.Same(near, answer.Item);
        Assert.Equal(5.0, result.Proposal.DistanceLogicalPixels);
    }

    [Fact]
    public void AllPointsOutsideTolerance_IsNoCandidate()
    {
        var scalars = SceneSnapFixtures.Scalars();
        var snapshot = SceneSnapFixtures.Snapshot(SceneSnapFixtures.PointItem(20, 0), SceneSnapFixtures.PointItem(0, 20));
        var result = Query(snapshot, scalars, SceneSnapFixtures.Center());
        Assert.Equal(SceneSnapStatus.NoCandidate, result.Status);
    }

    // ---------- zoom 变化不变性 ----------

    [Theory]
    [InlineData(1.0)]
    [InlineData(2.0)]
    [InlineData(0.5)]
    [InlineData(4.0)]
    public void Point_ZoomVariation_SameLogicalGeometry_SameResult(double zoom)
    {
        // 相机中心指针 + 相机中心点目标：任何 zoom 下逻辑距离都为 4。
        var snapshot = SceneSnapFixtures.Snapshot(SceneSnapFixtures.PointItem(4 / zoom, 0));
        var scalars = SceneSnapFixtures.Scalars(zoom: zoom);
        var result = Query(snapshot, scalars, SceneSnapFixtures.Center());

        Assert.Equal(SceneSnapStatus.Proposed, result.Status);
        Assert.Equal(4.0, result.Proposal!.DistanceLogicalPixels);
        Assert.Equal(zoom, result.Zoom);
    }

    /// <summary>zoom 变化下容差换算：T_map = T/zoom（合同 §8.2）——同一 map 距离在不同 zoom 下分类不同。</summary>
    [Fact]
    public void Point_ToleranceConversion_FollowsZoom()
    {
        // map 偏移 8：zoom 1 ⇒ d = 8（边界内，inclusive）；zoom 2 ⇒ d = 16（容差外）。
        var snapshot = SceneSnapFixtures.Snapshot(SceneSnapFixtures.PointItem(8, 0));
        var atZoom1 = Query(snapshot, SceneSnapFixtures.Scalars(zoom: 1), SceneSnapFixtures.Center());
        var atZoom2 = Query(snapshot, SceneSnapFixtures.Scalars(zoom: 2), SceneSnapFixtures.Center());

        Assert.Equal(SceneSnapStatus.Proposed, atZoom1.Status);
        Assert.Equal(SceneSnapStatus.NoCandidate, atZoom2.Status);
    }

    // ---------- kind 门控 ----------

    [Fact]
    public void Point_LineOnlyPolicy_PointIgnored()
    {
        var scalars = SceneSnapFixtures.Scalars();
        var snapshot = SceneSnapFixtures.Snapshot(SceneSnapFixtures.PointItem(0, 0)); // 正中，d = 0
        var result = Query(snapshot, scalars, SceneSnapFixtures.Center(), kinds: SceneSnapKinds.Line);

        Assert.Equal(SceneSnapStatus.NoCandidate, result.Status);
        Assert.Equal(SceneSnapKinds.Line, result.EnabledKinds);
    }

    private static SceneContentItem FindItem(SceneSnapshot snapshot, string itemId)
    {
        foreach (var layer in snapshot.Layers)
        {
            foreach (var item in layer.Items)
            {
                if (item is SceneContentItem content && content.ItemId == itemId)
                    return content;
            }
        }
        throw new InvalidOperationException($"Item {itemId} not found.");
    }
}
