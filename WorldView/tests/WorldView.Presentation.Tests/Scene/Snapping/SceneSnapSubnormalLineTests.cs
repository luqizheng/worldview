using System;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Scene.Snapping;
using Xunit;

namespace WorldView.Presentation.Tests.Scene.Snapping;

/// <summary>
/// G4-IR-04 修复测试（R4）：线段投影的 2 的幂预缩放必须指数安全——旧实现构造
/// scale = Math.ScaleB(1, −(ILogB(m)+1))，当 m 为最小 subnormal（ILogB = −1074）时
/// scale = 2^1073 不可表示 ⇒ scale = ∞ ⇒ subnormal 坐标乘 ∘ 产生 NaN/Infinity ⇒
/// 简单有限线段被迫 Indeterminate。修复后以 Math.ScaleB 逐操作数缩放，从不构造
/// 不可表示的比例因子；缩放空间结果以逆 ScaleB 还原。端点行为、零长线段恒等与
/// [0,1] 钳制全部保留，并与独立精确 oracle 交叉核对。
/// </summary>
public sealed class SceneSnapSubnormalLineTests
{
    private static readonly ScenePoint Eps = new(double.Epsilon, 0);
    private static readonly ScenePoint TwoEps = new(2 * double.Epsilon, 0);

    // ---------- 单元级：投影有限性与端点行为 ----------

    [Fact]
    public void Projection_MinimumSubnormalSegment_ProducesFiniteProjection()
    {
        // 旧实现：m = 3ε（ILogB = −1074）⇒ scale = 2^1073 = ∞ ⇒ 全部缩放坐标 = NaN ⇒ false。
        // 修复后：t、q 必须有限。
        var ok = SceneSnapGeometry.TrySegmentProjection(
            new ScenePoint(1.5 * double.Epsilon, double.Epsilon), Eps, TwoEps, out var t, out var q);
        Assert.True(ok);
        Assert.True(double.IsFinite(t));
        Assert.True(double.IsFinite(q.X) && double.IsFinite(q.Y));
    }

    [Theory]
    [InlineData(0)]      // p = 原点（A 侧之外）⇒ 钳制到 A
    [InlineData(1)]      // p = A ⇒ t = 0、Q = A（精确保留）
    [InlineData(2)]      // p = B ⇒ t = 1、Q = B（精确保留）
    [InlineData(3)]      // p = 3ε（B 侧之外）⇒ 钳制到 B
    public void Projection_MinimumSubnormalEndpoints_PreserveClampedEndpointBehavior(int pointerKind)
    {
        var p = pointerKind switch
        {
            0 => new ScenePoint(0, 0),
            1 => Eps,
            2 => TwoEps,
            _ => new ScenePoint(3 * double.Epsilon, 0),
        };
        var ok = SceneSnapGeometry.TrySegmentProjection(p, Eps, TwoEps, out var t, out var q);
        Assert.True(ok);

        if (pointerKind == 1 || pointerKind == 0)
        {
            Assert.Equal(0.0, t);
            Assert.Equal(Eps, q);
        }
        else
        {
            Assert.Equal(1.0, t);
            Assert.Equal(TwoEps, q);
        }
    }

    [Fact]
    public void Projection_AllCoordinatesMinimumSubnormal_InteriorProjectionFinite()
    {
        // 全 subnormal 输入（含非零 y）：m = 3ε，ILogB = −1073 ⇒ 旧 scale = 2^1072 = ∞
        // （2^e 在 e > 1023 时全部溢出）。修复后内部投影（dot ∈ (0, len²)）t ∈ (0,1)
        // 且 Q 有限。注意 subnormal 只有整数倍 ε 可表示。
        var ok = SceneSnapGeometry.TrySegmentProjection(
            new ScenePoint(2 * double.Epsilon, double.Epsilon),
            new ScenePoint(double.Epsilon, 0), new ScenePoint(3 * double.Epsilon, 0),
            out var t, out var q);
        Assert.True(ok);
        Assert.True(t > 0 && t < 1);
        Assert.True(double.IsFinite(q.X) && double.IsFinite(q.Y));
    }

    [Fact]
    public void Projection_ZeroLengthMinimumSubnormal_IsLineCandidateWithTZero()
    {
        // A == B（均为最小 subnormal）⇒ 零长线段恒等：t = 0、Q = A（合同 §8）。
        var ok = SceneSnapGeometry.TrySegmentProjection(
            new ScenePoint(3 * double.Epsilon, 0),
            new ScenePoint(double.Epsilon, double.Epsilon), new ScenePoint(double.Epsilon, double.Epsilon),
            out var t, out var q);
        Assert.True(ok);
        Assert.Equal(0.0, t);
        Assert.Equal(new ScenePoint(double.Epsilon, double.Epsilon), q);
    }

    [Fact]
    public void Projection_MixedNormalAndSubnormal_IsFinite()
    {
        // 混合量级：正常幅值端点与 subnormal 指针/端点共存（缩放指数由最大幅值主导，
        // subnormal 操作数安全下溢——结果仍必须有限）。
        var ok = SceneSnapGeometry.TrySegmentProjection(
            new ScenePoint(double.Epsilon, 0), new ScenePoint(0, 0), new ScenePoint(1e300, 0),
            out var t, out var q);
        Assert.True(ok);
        Assert.Equal(0.0, t); // 指针在 A 处 ⇒ t = 0、Q = A
        Assert.Equal(new ScenePoint(0, 0), q);
    }

    // ---------- 全链路：与独立精确 oracle 交叉核对 ----------

    [Fact]
    public void Query_MinimumSubnormalLine_PointerNearEndpoint_ProposedAndMatchesOracle()
    {
        // camera 0、zoom 1、pointer 居中 ⇒ pointerMap = (0, 0)：位于 A 侧之外 ⇒
        // 生产目标 A（t=0）；oracle（逻辑空间精确投影）同样钳制到 A ⇒ 状态/目标一致。
        var a = new ScenePoint(double.Epsilon, 0);
        var b = new ScenePoint(2 * double.Epsilon, 0);
        var scalars = SceneSnapFixtures.Scalars();
        var pointer = SceneSnapFixtures.Center();
        var snapshot = SceneSnapFixtures.Snapshot(SceneSnapFixtures.LineItem(SceneSnapFixtures.Polyline(a, b)));

        var result = SceneSnapQuery.Query(snapshot, 1, null, scalars, pointer, 8.0, SceneSnapFixtures.V1());
        var exact = SceneSnapOracles.ExactSegment(a, b, scalars, pointer);

        Assert.Equal(SceneSnapStatus.Proposed, result.Status);
        Assert.Equal(SceneSnapCandidateKind.Line, result.Proposal!.Kind);
        Assert.Equal(0.0, result.Proposal.SegmentParameter!.Value); // A 端点钳制（两侧分支一致）
        Assert.Equal(a, result.Proposal.TargetMapPosition);
        Assert.True(SceneSnapOracles.ExactRatio.Compare(
                exact.SquaredDistance,
                new SceneSnapOracles.ExactRatio(
                    HitTesting.ExactDouble.From(64.0), HitTesting.ExactDouble.From(1)))
            <= 0); // oracle：精确距离 ≤ 8 ⇒ Proposed 合法
    }

    [Fact]
    public void Query_MinimumSubnormalLine_CameraAnchoredPointerAtB_EndpointClampPreserved()
    {
        // camera = (2ε, 0) 使 pointerMap = B 本身：map 空间投影 t = 1、Q = B 精确保留
        // （合同 §3.1/§8.1：投影消费捕获帧换算的 pointerMap）。oracle 仅核对「精确
        // 距离 ≤ 容差」证明 Proposed 合法（pointerMap 是 fl 逆换算，与 oracle 的理想
        // 逆换算可差 subnormal ulp，分支不要求逐位一致）。
        var a = new ScenePoint(double.Epsilon, 0);
        var b = new ScenePoint(2 * double.Epsilon, 0);
        var scalars = SceneSnapFixtures.Scalars(zoom: 1, cameraX: 2 * double.Epsilon);
        var pointer = SceneSnapFixtures.Center();
        var snapshot = SceneSnapFixtures.Snapshot(SceneSnapFixtures.LineItem(SceneSnapFixtures.Polyline(a, b)));

        var result = SceneSnapQuery.Query(snapshot, 1, null, scalars, pointer, 8.0, SceneSnapFixtures.V1());

        Assert.Equal(SceneSnapStatus.Proposed, result.Status);
        Assert.Equal(1.0, result.Proposal!.SegmentParameter!.Value);
        Assert.Equal(b, result.Proposal.TargetMapPosition);

        var exact = SceneSnapOracles.ExactSegment(a, b, scalars, pointer);
        Assert.True(SceneSnapOracles.ExactRatio.Compare(
                exact.SquaredDistance,
                new SceneSnapOracles.ExactRatio(
                    HitTesting.ExactDouble.From(64.0), HitTesting.ExactDouble.From(1)))
            <= 0);
    }

    [Fact]
    public void Query_SubnormalLine_ToleranceAboveSubnormalSpan_Proposed()
    {
        // 容差 1e-320 ≥ 精确跨度：pointerMap = 0 与线段 [ε, 2ε] 的精确距离 = ε（界内），
        // fl 变换吸收后距离 0（界内）——两侧一致 ⇒ Proposed。
        var scalars = SceneSnapFixtures.Scalars();
        var pointer = SceneSnapFixtures.Center();
        var hit = SceneSnapFixtures.Snapshot(SceneSnapFixtures.LineItem(
            SceneSnapFixtures.Polyline(new ScenePoint(double.Epsilon, 0), new ScenePoint(2 * double.Epsilon, 0))));

        var result = SceneSnapQuery.Query(hit, 1, null, scalars, pointer, 1e-320, SceneSnapFixtures.V1());

        Assert.Equal(SceneSnapStatus.Proposed, result.Status);
    }

    [Fact]
    public void Query_SubnormalLine_ToleranceBelowTransformResolution_IsIndeterminate()
    {
        // 容差 = ε：线段 [10ε, 20ε] 距 pointerMap = 0 精确 10ε（精确界外）；
        // 但 L(10ε) = fl(400 + 10ε) = 400（400 尺度的 ulp ≫ 10ε，吸收）⇒ fl 距离 0（界内）。
        // binary64 无法对该分类给出可证明答案——这正是合同 §8/§9 的 Indeterminate 条件
        // （源于换算分辨率，而非 R4 已修复的缩放溢出；缩放路径已有限投影结果）。
        var scalars = SceneSnapFixtures.Scalars();
        var pointer = SceneSnapFixtures.Center();
        var miss = SceneSnapFixtures.Snapshot(SceneSnapFixtures.LineItem(
            SceneSnapFixtures.Polyline(new ScenePoint(10 * double.Epsilon, 0), new ScenePoint(20 * double.Epsilon, 0))));

        var result = SceneSnapQuery.Query(miss, 1, null, scalars, pointer, double.Epsilon, SceneSnapFixtures.V1());

        Assert.Equal(SceneSnapStatus.Indeterminate, result.Status);
        Assert.Null(result.Proposal);
    }
}
