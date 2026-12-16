using System;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Scene.Snapping;
using Xunit;

namespace WorldView.Presentation.Tests.Scene.Snapping;

/// <summary>
/// G4 Line 候选测试（合同 §9）：内部投影、两端点钳制、段外投影、零长线段、
/// 多 part / 多线段枚举与索引标识、逐线段候选、Oracle 核对。
/// </summary>
public sealed class SceneSnapLineTests
{
    private static SceneSnapQueryResult Query(
        SceneSnapshot snapshot, SceneSnapFrameScalars scalars, SceneSnapLogicalPointer pointer,
        double tolerance = 8.0, SceneSnapKinds kinds = SceneSnapKinds.All)
        => SceneSnapQuery.Query(snapshot, 1, null, scalars, pointer, tolerance, SceneSnapFixtures.V1(kinds));

    // ---------- 内部投影 ----------

    [Fact]
    public void Line_InteriorProjection_ExactMidpoint()
    {
        var scalars = SceneSnapFixtures.Scalars();
        var snapshot = SceneSnapFixtures.Snapshot(
            SceneSnapFixtures.LineItem(SceneSnapFixtures.Polyline(new ScenePoint(-10, 4), new ScenePoint(10, 4))));
        var result = Query(snapshot, scalars, SceneSnapFixtures.Center()); // 指针 (400,400)：垂足 (400,404)，d = 4

        Assert.Equal(SceneSnapStatus.Proposed, result.Status);
        Assert.Equal(SceneSnapCandidateKind.Line, result.Proposal!.Kind);
        Assert.Equal(0, result.Proposal.PartIndex);
        Assert.Equal(0, result.Proposal.SegmentIndex);
        Assert.Equal(0.5, result.Proposal.SegmentParameter); // dot=200 / len2=400 精确
        Assert.Equal(4.0, result.Proposal.DistanceLogicalPixels);
        Assert.Equal(new ScenePoint(0, 4), result.Proposal.TargetMapPosition);
    }

    /// <summary>非 dyadic 投影参数：t = 120/225（非 2 的幂比值）——距离与垂足按 Oracle 有理数核对。</summary>
    [Fact]
    public void Line_NonDyadicParameter_DistanceOracleVerified()
    {
        var scalars = SceneSnapFixtures.Scalars();
        var snapshot = SceneSnapFixtures.Snapshot(
            SceneSnapFixtures.LineItem(SceneSnapFixtures.Polyline(new ScenePoint(-10, 0), new ScenePoint(2, 9))));
        var result = Query(snapshot, scalars, SceneSnapFixtures.Center()); // t = 8/15，d² = 36 ⇒ d = 6

        Assert.Equal(SceneSnapStatus.Proposed, result.Status);
        Assert.Equal(6.0, result.Proposal!.DistanceLogicalPixels, 12); // √36 精确
        Assert.Equal(120.0 / 225.0, result.Proposal.SegmentParameter!.Value, 15);
    }

    // ---------- 端点钳制 ----------

    [Theory]
    [InlineData(384, 0)]  // 左外：钳制到 A（指针 map −16：点积 ≤ 0）
    [InlineData(416, 1)]  // 右外：钳制到 B
    public void Line_OutsideSegment_ClampsToNearestEndpoint(double pointerX, int expectedSegment)
    {
        _ = expectedSegment;
        var scalars = SceneSnapFixtures.Scalars();
        var snapshot = SceneSnapFixtures.Snapshot(
            SceneSnapFixtures.LineItem(SceneSnapFixtures.Polyline(new ScenePoint(-10, 4), new ScenePoint(10, 4))));
        var result = Query(snapshot, scalars, new SceneSnapLogicalPointer(pointerX, 400));

        Assert.Equal(SceneSnapStatus.Proposed, result.Status);
        // 端点目标：A=(−10,4) 或 B=(10,4)（逻辑 (390,404)/(410,404)），d² = 6²+4² = 52（Oracle 精确值）。
        Assert.Equal(52.0, result.Proposal!.DistanceLogicalPixels * result.Proposal.DistanceLogicalPixels, 10);
        var target = result.Proposal.TargetMapPosition;
        Assert.True(target.X == -10 || target.X == 10, $"endpoint clamp expected, got {target}");
        Assert.Equal(4, target.Y);
        // 钳制分支的 t 精确保留端点行为（合同 §8）：0 或 1。
        Assert.True(result.Proposal.SegmentParameter!.Value is 0.0 or 1.0);
    }

    [Fact]
    public void Line_PointExactlyAtA_TIsZeroTargetIsA()
    {
        var scalars = SceneSnapFixtures.Scalars();
        var snapshot = SceneSnapFixtures.Snapshot(
            SceneSnapFixtures.LineItem(SceneSnapFixtures.Polyline(new ScenePoint(-8, 0), new ScenePoint(10, 0))));
        var result = Query(snapshot, scalars, SceneSnapFixtures.Center(-8, 0)); // 指针 (392,400) = A

        Assert.Equal(SceneSnapStatus.Proposed, result.Status);
        Assert.Equal(0.0, result.Proposal!.DistanceLogicalPixels);
        Assert.Equal(0.0, result.Proposal.SegmentParameter!.Value);
        Assert.Equal(new ScenePoint(-8, 0), result.Proposal.TargetMapPosition);
    }

    [Fact]
    public void Line_PointExactlyAtB_TIsOneTargetIsB()
    {
        var scalars = SceneSnapFixtures.Scalars();
        var snapshot = SceneSnapFixtures.Snapshot(
            SceneSnapFixtures.LineItem(SceneSnapFixtures.Polyline(new ScenePoint(-10, 0), new ScenePoint(8, 0))));
        var result = Query(snapshot, scalars, SceneSnapFixtures.Center(8, 0)); // 指针 (408,400) = B

        Assert.Equal(SceneSnapStatus.Proposed, result.Status);
        Assert.Equal(0.0, result.Proposal!.DistanceLogicalPixels);
        Assert.Equal(1.0, result.Proposal.SegmentParameter!.Value);
        Assert.Equal(new ScenePoint(8, 0), result.Proposal.TargetMapPosition);
    }

    // ---------- 零长线段 ----------

    [Fact]
    public void Line_ZeroLengthSegment_IsLineCandidateWithTZero()
    {
        var scalars = SceneSnapFixtures.Scalars();
        var snapshot = SceneSnapFixtures.Snapshot(
            SceneSnapFixtures.LineItem(SceneSnapFixtures.Polyline(new ScenePoint(-4, 0), new ScenePoint(-4, 0))));
        var result = Query(snapshot, scalars, SceneSnapFixtures.Center()); // d = 4

        Assert.Equal(SceneSnapStatus.Proposed, result.Status);
        Assert.Equal(SceneSnapCandidateKind.Line, result.Proposal!.Kind); // 不静默转成 Point 目标（合同 §8）
        Assert.Equal(0.0, result.Proposal.SegmentParameter!.Value);
        Assert.Equal(new ScenePoint(-4, 0), result.Proposal.TargetMapPosition);
        Assert.Equal(4.0, result.Proposal.DistanceLogicalPixels);
    }

    /// <summary>Subnormal 跨度线段：预缩放下溢 ⇒ 端点塌缩分支，误差 ≤ |AB|（G3 同一纪律，逐项记录）。</summary>
    [Fact]
    public void Line_SubnormalSpan_CollapsesWithBoundedError()
    {
        var scalars = SceneSnapFixtures.Scalars();
        var a = new ScenePoint(-4, 0);
        var b = new ScenePoint(-4 + 4 * double.Epsilon, 0);
        var snapshot = SceneSnapFixtures.Snapshot(SceneSnapFixtures.LineItem(SceneSnapFixtures.Polyline(a, b)));
        // 指针在 B 侧之外 (400,400)：真最近点 B，精确 d ≈ 4；塌缩分支目标 A，d = 4；差 ≤ |AB| = 4ε。
        var result = Query(snapshot, scalars, SceneSnapFixtures.Center());

        Assert.Equal(SceneSnapStatus.Proposed, result.Status);
        Assert.Equal(0.0, result.Proposal!.SegmentParameter!.Value); // 塌缩分支 t=0
        var exact = SceneSnapOracles.ExactSegment(a, b, scalars, SceneSnapFixtures.Center());
        var exactDistance = Math.Sqrt(exact.SquaredDistance.Numerator.ToApproximateDouble()
            / exact.SquaredDistance.Denominator.ToApproximateDouble());
        Assert.True(Math.Abs(result.Proposal.DistanceLogicalPixels - exactDistance) <= 4 * double.Epsilon,
            $"collapse error must be ≤ |AB|: production {result.Proposal.DistanceLogicalPixels} vs exact {exactDistance}");
    }

    // ---------- 多 part / 多线段 ----------

    [Fact]
    public void Line_MultiPart_WinnerCarriesPartIndex()
    {
        var scalars = SceneSnapFixtures.Scalars();
        var snapshot = SceneSnapFixtures.Snapshot(SceneSnapFixtures.LineItem(
            SceneSnapFixtures.Polyline(new ScenePoint(100, 100), new ScenePoint(120, 100)),   // part 0：远离
            SceneSnapFixtures.Polyline(new ScenePoint(-10, -2), new ScenePoint(10, -2)))); // part 1：d = 2
        var result = Query(snapshot, scalars, SceneSnapFixtures.Center());

        Assert.Equal(SceneSnapStatus.Proposed, result.Status);
        Assert.Equal(1, result.Proposal!.PartIndex);
        Assert.Equal(2.0, result.Proposal.DistanceLogicalPixels);
    }

    [Fact]
    public void Line_MultiSegments_BothWithinTolerance_WinnerIsNearestSegment()
    {
        var scalars = SceneSnapFixtures.Scalars();
        var snapshot = SceneSnapFixtures.Snapshot(SceneSnapFixtures.LineItem(
            SceneSnapFixtures.Polyline(new ScenePoint(-400, 4), new ScenePoint(-4, 4), new ScenePoint(4, 4))));
        var result = Query(snapshot, scalars, SceneSnapFixtures.Center());

        // seg0 端点钳制 (396,404) d=√32≈5.66；seg1 内部垂足 (400,404) d=4 ⇒ 胜者 seg1。
        var answer = SceneSnapOracles.ExpectedAnswer(snapshot, scalars, SceneSnapFixtures.Center(), 8.0, SceneSnapKinds.All);
        Assert.Equal(SceneSnapStatus.Proposed, result.Status);
        Assert.Equal(2, answer.CandidateCount); // 两个线段候选都在容差内
        Assert.Equal(1, result.Proposal!.SegmentIndex);
        Assert.Equal(0, result.Proposal.PartIndex);
        Assert.Equal(4.0, result.Proposal.DistanceLogicalPixels);
    }

    /// <summary>同 item 两条线段精确等距 ⇒ 稳定 segment-start 索引破平局（合同 §5.5）。</summary>
    [Fact]
    public void Line_SegmentTie_LowerSegmentIndexWins()
    {
        var scalars = SceneSnapFixtures.Scalars();
        // seg0: (396,396)-(404,396)；seg1: (404,396)-(400,396)（反向）。两段到 (400,400) 的
        // 最近点都是 (400,396)，d² = 16 精确相等。
        var snapshot = SceneSnapFixtures.Snapshot(SceneSnapFixtures.LineItem(
            SceneSnapFixtures.Polyline(new ScenePoint(-4, -4), new ScenePoint(4, -4), new ScenePoint(0, -4))));
        var result = Query(snapshot, scalars, SceneSnapFixtures.Center());

        Assert.Equal(SceneSnapStatus.Proposed, result.Status);
        Assert.Equal(0, result.Proposal!.SegmentIndex); // 低索引胜出，与枚举顺序无关
        Assert.Equal(4.0, result.Proposal.DistanceLogicalPixels);
    }

    [Fact]
    public void Line_AllSegmentsOutsideTolerance_IsNoCandidate()
    {
        var scalars = SceneSnapFixtures.Scalars();
        var snapshot = SceneSnapFixtures.Snapshot(
            SceneSnapFixtures.LineItem(SceneSnapFixtures.Polyline(new ScenePoint(-400, -400), new ScenePoint(-380, -400))));
        var result = Query(snapshot, scalars, SceneSnapFixtures.Center());
        Assert.Equal(SceneSnapStatus.NoCandidate, result.Status);
    }

    [Fact]
    public void Line_PointOnlyPolicy_LineIgnored()
    {
        var scalars = SceneSnapFixtures.Scalars();
        var snapshot = SceneSnapFixtures.Snapshot(
            SceneSnapFixtures.LineItem(SceneSnapFixtures.Polyline(new ScenePoint(-10, 0), new ScenePoint(10, 0))));
        var result = Query(snapshot, scalars, SceneSnapFixtures.Center(), kinds: SceneSnapKinds.Point);

        Assert.Equal(SceneSnapStatus.NoCandidate, result.Status);
        Assert.Equal(SceneSnapKinds.Point, result.EnabledKinds);
    }

    /// <summary>零长线段在任何位置都按 Line 候选评估（跨 zoom；合同 §8）。</summary>
    [Theory]
    [InlineData(1.0)]
    [InlineData(0.25)]
    [InlineData(16.0)]
    public void Line_ZeroLength_ZoomInvariantClassification(double zoom)
    {
        // 点目标位于相机中心：零长线段也在相机中心 → 任何 zoom 都 d=0 Proposed（Line 胜 Point 之外的距离竞争已由竞争测试覆盖）。
        var snapshot = SceneSnapFixtures.Snapshot(
            SceneSnapFixtures.LineItem(SceneSnapFixtures.Polyline(new ScenePoint(0, 0), new ScenePoint(0, 0))));
        var scalars = SceneSnapFixtures.Scalars(zoom: zoom);
        var result = Query(snapshot, scalars, SceneSnapFixtures.Center());

        Assert.Equal(SceneSnapStatus.Proposed, result.Status);
        Assert.Equal(SceneSnapCandidateKind.Line, result.Proposal!.Kind);
        Assert.Equal(0.0, result.Proposal.DistanceLogicalPixels);
    }
}
