using System;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Scene.Snapping;
using Xunit;

namespace WorldView.Presentation.Tests.Scene.Snapping;

/// <summary>
/// Broad-phase 完备性证明单元测试（<see cref="SceneSnapCompleteness"/>，internal——
/// 经 InternalsVisibleTo 测试）：重叠项不可排除、良构远项可证明排除、界溢出不可排除、
/// zoom·excess 溢出替身路径、保守方向性。
/// </summary>
public sealed class SceneSnapCompletenessTests
{
    private static readonly SceneSnapFrameScalars Default = SceneSnapFixtures.Scalars();

    private static SceneBounds Box(ScenePoint center, double half)
        => SceneBounds.FromCorners(
            Math.BitDecrement(center.X - half), Math.BitDecrement(center.Y - half),
            Math.BitIncrement(center.X + half), Math.BitIncrement(center.Y + half));

    private static bool Proves(SceneBounds renderBounds, SceneBounds box, SceneSnapFrameScalars scalars,
        ScenePoint pointerMap, SceneSnapLogicalPointer pointer, double tolerance)
        => SceneSnapCompleteness.TryProveOutsideTolerance(renderBounds, box, scalars, pointerMap, pointer, tolerance);

    [Fact]
    public void OverlappingBounds_CannotBeExcluded()
    {
        var box = Box(new ScenePoint(0, 0), 8);
        var bounds = SceneBounds.FromCorners(-4, -4, 4, 4); // 与框重叠
        Assert.False(Proves(bounds, box, Default, new ScenePoint(0, 0), SceneSnapFixtures.Center(), 8.0));
    }

    [Fact]
    public void ClearlyFarBounds_SaneFrame_ProvablyExcluded()
    {
        var box = Box(new ScenePoint(0, 0), 8);
        var bounds = SceneBounds.FromCorners(1000, 1000, 1010, 1010); // 距框 ≥ 992 map 单位
        Assert.True(Proves(bounds, box, Default, new ScenePoint(0, 0), SceneSnapFixtures.Center(), 8.0));
    }

    [Fact]
    public void JustOutsideBox_CannotBeProven_MustBeEvaluated()
    {
        // 恰在框外 1 ulp：zoom·excess − B &gt; T 不成立 ⇒ 不可排除 ⇒ 进入窄相（保守正确方向）。
        var box = Box(new ScenePoint(0, 0), 8);
        var edge = Math.BitIncrement(8);
        var bounds = SceneBounds.FromCorners(edge, -1, edge + 1, 1);
        Assert.False(Proves(bounds, box, Default, new ScenePoint(0, 0), SceneSnapFixtures.Center(), 8.0));
    }

    [Fact]
    public void ZoomTimesExcessOverflow_FiniteBound_ProvablyExcluded()
    {
        // zoom=1 × ±MaxValue 尺度超出：zoom·excess 溢出 ⇒ MaxValue 替身；位移界有限 ⇒ 排除成立。
        var scalars = SceneSnapFixtures.Scalars(zoom: 1, cameraX: -1e308);
        var box = Box(new ScenePoint(-1e308, 0), 8);
        var bounds = SceneBounds.FromCorners(1e308, 0, 1e308, 0);
        Assert.True(Proves(bounds, box, scalars, new ScenePoint(-double.MaxValue, 0), SceneSnapFixtures.Center(), 8.0));
    }

    [Fact]
    public void DisplacementBoundOverflow_CannotBeProven_MustBeEvaluated()
    {
        // zoom=1e16 × ±MaxValue：位移界累加溢出 ⇒ 不可证明 ⇒ 必须评估（绝不静默截断）。
        var scalars = SceneSnapFixtures.Scalars(zoom: 1e16, cameraX: -1e308);
        var box = Box(new ScenePoint(-1e308, 0), 8);
        var bounds = SceneBounds.FromCorners(1e308, 0, 1e308, 0);
        Assert.False(Proves(bounds, box, scalars, new ScenePoint(-double.MaxValue, 0), SceneSnapFixtures.Center(), 8.0));
    }

    [Fact]
    public void HugeTolerance_CannotBeExcluded()
    {
        // 容差 = MaxValue：任何有限下界 − 有限界 &gt; MaxValue 不可能 ⇒ 不可排除。
        var box = Box(new ScenePoint(0, 0), double.MaxValue / 2);
        var bounds = SceneBounds.FromCorners(1e300, 1e300, 1e300, 1e300);
        Assert.False(Proves(bounds, box, Default, new ScenePoint(0, 0), SceneSnapFixtures.Center(), double.MaxValue));
    }

    /// <summary>zoom 放大排除强度：同一几何在 zoom 1 下即可证明排除（下界随 zoom 缩放）。</summary>
    [Fact]
    public void ZoomScalesTheProofStrength()
    {
        var far = SceneBounds.FromCorners(20, 20, 21, 21); // 距框 12 map 单位：zoom 1 时 12−B&gt;8 ✓
        var box = Box(new ScenePoint(0, 0), 8);
        Assert.True(Proves(far, box, Default, new ScenePoint(0, 0), SceneSnapFixtures.Center(), 8.0));
    }

    [Fact]
    public void NullPointerMapAxisValues_NotCrashing()
    {
        // 防御性：输入全部有限（构造器保证）；此处验证无异常路径即可。
        var box = Box(new ScenePoint(0, 0), 8);
        var bounds = SceneBounds.FromCorners(1000, 1000, 1010, 1010);
        var result = Proves(bounds, box, Default, new ScenePoint(0, 0), new SceneSnapLogicalPointer(0, 0), 8.0);
        Assert.True(result);
    }
}
