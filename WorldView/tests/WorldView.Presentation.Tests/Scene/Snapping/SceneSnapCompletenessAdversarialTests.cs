using System;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Scene.Snapping;
using Xunit;

namespace WorldView.Presentation.Tests.Scene.Snapping;

/// <summary>
/// G4-IR-01 修复对抗性测试（R1）：broad-phase 排除证明的位移界必须由「幅值」构成。
/// 旧实现对负相机直接传入有符号值，max/min 混合正负操作数后相对舍入项可相消，
/// 界被低估——证明的正确性依赖「表示操作数幅值的项恒非负」。
///
/// 本组测试按任务要求断言：
/// 1) 镜像符号相机（±|C|）的证明结果与全链路查询结果逐一对称（旧代码在 |C| ≥ 2⁵³
///    量级上不对称——相对项随符号相消）；
/// 2) 正/负、相机幅值 ≫ 目标幅值、目标幅值 ≫ 相机幅值、非对称符号、大有限幅值、
///    恰好/刚进容差的候选——解析容差内候选与独立精确 oracle 全量一致（绝不出现
///    「解析在容差内却被 broad-phase 排除」的 NoCandidate）。
/// </summary>
public sealed class SceneSnapCompletenessAdversarialTests
{
    // ---------- 单元级：TryProveOutsideTolerance 镜像符号对称性 ----------

    [Theory]
    [InlineData(97.0)]
    [InlineData(1e16)]
    [InlineData(1e300)]
    public void TryProveOutsideTolerance_MirroredCameraSigns_BothProvable(double magnitude)
    {
        // 相机 (±|C|, 0)，目标 RenderBounds 在查询框外侧（超出量随相机尺度缩放，
        // 真实距离 ≫ 容差 8）：修复后的界只依赖幅值，两侧都必须可证明排除。
        // 旧代码的位移界相对项在 −|C| 侧随符号相消（|C| ≥ 2⁵³ 量级），1e16 情形
        // 负相机侧无法证明——证明随相机符号失效即 G4-IR-01 缺陷的直接证据。
        // （偏移选取：97/1e16 用 200/201；1e300 的 ulp ≈ 2e284 ≫ 200，改用 1e286。）
        var offset = magnitude >= 1e200 ? 1e286 : 200.0;
        var tolerance = 8.0;
        var scalarsPositive = SceneSnapFixtures.Scalars(zoom: 1, cameraX: magnitude);
        var scalarsNegative = SceneSnapFixtures.Scalars(zoom: 1, cameraX: -magnitude);
        var pointerLogical = SceneSnapFixtures.Center();
        var pointerMapPositive = new ScenePoint(magnitude, 0);
        var pointerMapNegative = new ScenePoint(-magnitude, 0);

        var boxPositive = MakeBox(pointerMapPositive, tolerance);
        var boxNegative = MakeBox(pointerMapNegative, tolerance);

        var boundsPositive = SceneBounds.FromCorners(magnitude + offset, -1, magnitude + offset + offset / 200, 1);
        var boundsNegative = SceneBounds.FromCorners(-magnitude - offset - offset / 200, -1, -magnitude - offset, 1);

        var positive = SceneSnapCompleteness.TryProveOutsideTolerance(
            boundsPositive, boxPositive, scalarsPositive, pointerMapPositive, pointerLogical, tolerance);
        var negative = SceneSnapCompleteness.TryProveOutsideTolerance(
            boundsNegative, boxNegative, scalarsNegative, pointerMapNegative, pointerLogical, tolerance);

        Assert.True(positive, $"positive camera {magnitude} must prove far bounds outside tolerance");
        Assert.True(negative, $"negative camera -{magnitude} must prove far bounds outside tolerance");
    }

    [Fact]
    public void TryProveOutsideTolerance_NegativeCameraDominating_StillProvesFarTargets()
    {
        // |camera| ≫ |target|（负相机主导）：修正后的界按幅值构成，远目标仍可证明排除；
        // 与正相机镜像结论一致。
        var tolerance = 8.0;
        var scalars = SceneSnapFixtures.Scalars(zoom: 1, cameraX: -1e16);
        var box = MakeBox(new ScenePoint(-1e16, 0), tolerance);
        var bounds = SceneBounds.FromCorners(-1e16 - 201, -1, -1e16 - 200, 1);

        Assert.True(SceneSnapCompleteness.TryProveOutsideTolerance(
            bounds, box, scalars, new ScenePoint(-1e16, 0), SceneSnapFixtures.Center(), tolerance));
    }

    [Fact]
    public void TryProveOutsideTolerance_OverlappingOrInclusiveBounds_NeverProved()
    {
        // 与框 inclusive 重叠（含恰在框外 1 ulp 的边界情形）⇒ 永不可排除（保守方向）。
        var tolerance = 8.0;
        var scalars = SceneSnapFixtures.Scalars(zoom: 1, cameraX: -1e16);
        var box = MakeBox(new ScenePoint(-1e16, 0), tolerance);
        var overlapping = SceneBounds.FromCorners(-1e16 - 9, -1, -1e16 + 9, 1);
        Assert.False(SceneSnapCompleteness.TryProveOutsideTolerance(
            overlapping, box, scalars, new ScenePoint(-1e16, 0), SceneSnapFixtures.Center(), tolerance));

        var justOutside = SceneBounds.FromCorners(
            Math.BitDecrement(-1e16 - tolerance) - 1, -1,
            Math.BitDecrement(-1e16 - tolerance), 1);
        Assert.False(SceneSnapCompleteness.TryProveOutsideTolerance(
            justOutside, box, scalars, new ScenePoint(-1e16, 0), SceneSnapFixtures.Center(), tolerance));
    }

    // ---------- 全链路：解析容差内候选绝不被 broad-phase 排除（独立 oracle 全量核对）----------

    [Theory]
    [InlineData(0.0, 1.0)]
    [InlineData(1e16, 1.0)]
    [InlineData(-1e16, 1.0)]
    [InlineData(1e300, 4.98E-290)]   // 相机幅值 ≫ 目标幅值；zoom 使目标偏移落在容差内
    [InlineData(-1e300, 4.98E-290)]  // 镜像负相机
    [InlineData(97.0, 2.0)]
    public void Query_MirroredAndAsymmetricCameras_InToleranceCandidatesMatchOracle(double cameraX, double zoom)
    {
        // 候选相对 pointerMap（= 相机中心，pointer 居中时）的 map 偏移经 zoom 折算后
        // 分别为：0（精确命中）、明确界内、刚进界内、明确界外——全部与独立精确 oracle
        // 的状态/胜者核对。任何「解析容差内候选被 broad-phase 排除」都表现为
        // 生产 NoCandidate ≠ oracle Proposed，直接失败。
        var tolerance = 8.0;
        var pointerLogical = SceneSnapFixtures.Center();
        var scalars = SceneSnapFixtures.Scalars(zoom: zoom, cameraX: cameraX);

        // 偏移用与相机幅值同尺度的 dyadic 值（相机为 ±1e300 时 ulp ≈ 2e284，
        // 小于该 ulp 的偏移会被吸收为 0——此时 0 偏移候选即「精确命中」路径）。
        var ulpish = MagnitudeOfUlp(cameraX);
        var offsets = new[] { 0.0, 2 * ulpish, 6 * ulpish };
        var items = new SceneItem[offsets.Length + 2];
        for (var i = 0; i < offsets.Length; i++)
            items[i] = SceneSnapFixtures.PointItem(cameraX + offsets[i], 0);
        items[^2] = SceneSnapFixtures.PointItem(cameraX + 1e300 * zoom, 0);        // 近距项（zoom 折算后按 oracle 分类）
        items[^1] = SceneSnapFixtures.PointItem(cameraX + 1e305 * zoom, 0);        // 明确界外远项

        var snapshot = SceneSnapFixtures.Snapshot(items);
        var result = SceneSnapQuery.Query(snapshot, 1, null, scalars, pointerLogical, tolerance, SceneSnapFixtures.V1());
        var answer = SceneSnapOracles.ExpectedAnswer(snapshot, scalars, pointerLogical, tolerance, SceneSnapKinds.All);

        Assert.Equal(answer.Status, result.Status);
        if (answer.Status == SceneSnapStatus.Proposed)
        {
            Assert.Equal(answer.Item!.ItemId, result.Proposal!.ItemId);
            Assert.Equal(answer.Kind, result.Proposal.Kind);
        }
    }

    [Fact]
    public void Query_TargetMagnitudeDominatingCamera_InToleranceCandidateMatchesOracle()
    {
        // 目标幅值 ≫ 相机幅值：相机 0、zoom 2^-960、目标 ~1e290（逻辑距离 ≈ 8 界内）。
        var zoom = Math.Pow(2, -960);
        var tolerance = 8.0;
        var scalars = SceneSnapFixtures.Scalars(zoom: zoom, cameraX: 0);
        var pointerLogical = SceneSnapFixtures.Center();

        // dx·zoom ≈ 4 与 ≈ 8−ε：都在容差内且互不相等（近者胜，oracle 可分辨）。
        var near = 4.0 / zoom;
        var justInside = 7.0 / zoom;
        var snapshot = SceneSnapFixtures.Snapshot(
            SceneSnapFixtures.PointItem(justInside, 0),
            SceneSnapFixtures.PointItem(near, 0));

        var result = SceneSnapQuery.Query(snapshot, 1, null, scalars, pointerLogical, tolerance, SceneSnapFixtures.V1());
        var answer = SceneSnapOracles.ExpectedAnswer(snapshot, scalars, pointerLogical, tolerance, SceneSnapKinds.All);

        Assert.Equal(SceneSnapStatus.Proposed, answer.Status);
        Assert.Equal(answer.Status, result.Status);
        Assert.Equal(answer.Item!.ItemId, result.Proposal!.ItemId);
    }

    [Fact]
    public void Query_AsymmetricSignCameras_InToleranceCandidatesMatchOracle()
    {
        // 非对称符号相机 (+1e16, −1e16)：x/y 两轴符号相反，候选跨两轴。
        var tolerance = 8.0;
        var scalars = SceneSnapFixtures.Scalars(zoom: 1, cameraX: 1e16, cameraY: -1e16);
        var pointerLogical = SceneSnapFixtures.Center();

        var snapshot = SceneSnapFixtures.Snapshot(
            SceneSnapFixtures.PointItem(1e16 + 2, -1e16),
            SceneSnapFixtures.PointItem(1e16 - 6, -1e16 + 4));

        var result = SceneSnapQuery.Query(snapshot, 1, null, scalars, pointerLogical, tolerance, SceneSnapFixtures.V1());
        var answer = SceneSnapOracles.ExpectedAnswer(snapshot, scalars, pointerLogical, tolerance, SceneSnapKinds.All);

        Assert.Equal(answer.Status, result.Status);
        if (answer.Status == SceneSnapStatus.Proposed)
            Assert.Equal(answer.Item!.ItemId, result.Proposal!.ItemId);
    }

    private static SceneBounds MakeBox(ScenePoint center, double half)
        => SceneBounds.FromCorners(
            Math.BitDecrement(center.X - half), Math.BitDecrement(center.Y - half),
            Math.BitIncrement(center.X + half), Math.BitIncrement(center.Y + half));

    /// <summary>相机坐标处的 ulp 量级（0 ⇒ 1）：用于在大尺度相机上构造可表示偏移。</summary>
    private static double MagnitudeOfUlp(double cameraX)
    {
        if (cameraX == 0)
            return 1.0;
        var ulp = Math.Abs(cameraX) * 1.2e-16;
        return Math.Max(ulp, 1.0);
    }
}
