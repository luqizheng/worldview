using System;

namespace WorldView.Presentation.Scene.Snapping;

/// <summary>
/// Broad-phase 完备性证明（合同 §8 条目 4–5；「绝不因截断候选集返回错误 NoCandidate」）。
///
/// G2 指针中心 AABB 查询返回的候选直接进入窄相；未返回的合格项只有在
/// 「逻辑像素距离 &gt; 容差」可被证明时才允许跳过。本证明把目标逻辑位移相对
/// 「zoom·轴向超出」的全部 binary64 误差逐项上界（G4-IR-01 修复：全部项由
/// <b>幅值</b>构成——有符号操作数会在 max/min 组合下相消，低估位移界）。
///
/// 误差清单（x 轴；y 轴对称；u = 2⁻⁵³；输入均为有限 binary64）：
///   Pmap = fl(cam + fl(fl(px − w/2)/zoom))：|e| ≤ 2⁻⁵²·(|cam| + |d|)/1（加法），
///         其中 d = fl(px − halfW)，|d 的误差| ≤ 2⁻⁵²·|d| + ½ulp(halfW)；除法误差
///         经 zoom 回乘后 ≤ u·|d|(1+u)（逻辑像素）。
///   L(c) = fl(halfW + fl((c − cam)·zoom))：乘法 ≤ u·zoom·(|c|界 + |cam|)；
///         加法 ≤ 2⁻⁵²·halfW + 2⁻⁵²·zoom·(|c|界 + |cam|)。
///   dx = fl(px − L(c))；ScaledDistance 与最终比较再各贡献 ≤ 2⁻⁵² 相对量。
/// 合并（逐项保守系数，均放大后累加；永不形成溢出量级的幅值和——逐项缩放后再合并）：
///
///   B = Σ轴 [ RelB·zoom·(|c|界 + |cam|)  + UlpBound(|px − halfW|) + UlpBound(halfW)
///             + UlpBound(|Pmap|)·zoom   + UlpBound(|c|界) + UlpBound(|cam|) ]
///
/// 其中 RelB = 2⁻⁴⁹ ≥ 相对舍入总需求（≈ 3·2⁻⁵²，含余量）；UlpBound(x) =
/// |x|·1.2e-15 + 1e-323 ≥ 2⁻⁵² 系数经 binade 边界因子 2 放大后的需求并含
/// subnormal 下限余量。末项 UlpBound(|c|界)/UlpBound(|cam|) 为推导外保守余量项。
/// 最终比较再做相对收缩 (1 − 3.6e-15)（≥ 所需 4·2⁻⁵² 的 4 倍）并 BitDecrement
/// 一次（覆盖绝对量级的 subnormal 舍入）。
///
/// 轴向超出（map 单位）取 RenderBounds 对查询框的超出（RenderBounds ⊇ 目标 ⇒
/// 目标超出 ≥ 该值）；框角 BitDecrement/BitIncrement 向外舍入 + excess 一次
/// BitDecrement + zoom 积一次 BitDecrement 覆盖该链全部舍入；zoom·excess 溢出时以
/// BitDecrement(MaxValue) 为保守替身（B 有限时仍成立）。任何界无法以有限 binary64
/// 建立（含 NaN/溢出/累加溢出）⇒ 不排除（该项进入窄相评估——绝不静默丢弃）。
/// </summary>
internal static class SceneSnapCompleteness
{
    /// <summary>保守乘子：相对舍入界 2⁻⁴⁹ ≥ 需求 ≈ 3·2⁻⁵²（含余量）；幅值影响可忽略。</summary>
    private const double RelativeRoundingBound = 1.7763568394002505e-15; // 2⁻⁴⁹

    /// <summary>½ulp 系数经 binade 边界因子放大后的保守 ulp 界：|x|·1.2e-15 ≥ 需求
    /// ≈ 5.5·2⁻⁵³·2（binade 因子）≈ 2.5e-16 的约 5 倍；+1e-323 为 subnormal 下限余量。</summary>
    private const double UlpRelativeBound = 1.2e-15;

    /// <summary>最终比较的相对收缩因子 (1 − 3.6e-15)：≥ 所需 4·2⁻⁵² ≈ 8.9e-16 的 4 倍。</summary>
    private const double FinalRelativeShrink = 3.6e-15;

    private const double SubnormalFloor = 1e-323;

    /// <summary>
    /// 尝试证明 <paramref name="renderBounds"/> 的窄相目标必然在容差外。
    /// true ⇒ 安全跳过；false ⇒ 无法证明（必须进入窄相评估）。
    /// </summary>
    public static bool TryProveOutsideTolerance(
        SceneBounds renderBounds,
        SceneBounds queryBox,
        SceneSnapFrameScalars scalars,
        ScenePoint pointerMap,
        SceneSnapLogicalPointer pointerLogical,
        double toleranceLogical)
    {
        // —— 轴向超出（map 单位）：RenderBounds 在框外 ⇒ 目标点的 map 距离 ≥ 轴向超出。——
        var excessX = Math.Max(queryBox.MinX - renderBounds.MaxX, renderBounds.MinX - queryBox.MaxX);
        var excessY = Math.Max(queryBox.MinY - renderBounds.MaxY, renderBounds.MinY - queryBox.MaxY);
        var excess = Math.Max(Math.Max(excessX, excessY), 0);
        if (excess <= 0)
            return false; // 与框重叠（或不分胜负）——不可排除
        excess = Math.BitDecrement(excess); // 覆盖减法的向上舍入（低估方向安全）

        var mapDistanceLb = scalars.Zoom * excess;
        if (double.IsPositiveInfinity(mapDistanceLb))
            mapDistanceLb = Math.BitDecrement(double.MaxValue); // 真实界 > MaxValue·(1−2⁻⁵³)：替身仍保守
        else if (double.IsFinite(mapDistanceLb))
            mapDistanceLb = Math.BitDecrement(mapDistanceLb); // 覆盖乘法向上舍入
        else
            return false; // NaN 不可能出现；防御性不排除

        // —— 位移界 B（逻辑像素单位；任一累加溢出 ⇒ 不排除）。G4-IR-01：全部
        //    操作数取幅值（Math.Abs(camera) 等）——幅值项恒非负，max/min 组合
        //    不可能相消；targetAbsBound 本身已是幅值。——
        var targetAbsBoundX = Math.Max(Math.Abs(renderBounds.MinX), Math.Abs(renderBounds.MaxX));
        var boundX = BuildAxisBound(
            targetAbsBoundX, Math.Abs(scalars.CameraX), scalars.Zoom, Math.Abs(pointerMap.X),
            Math.Abs(pointerLogical.X - scalars.Width / 2), scalars.Width / 2);
        if (boundX is null)
            return false;
        var targetAbsBoundY = Math.Max(Math.Abs(renderBounds.MinY), Math.Abs(renderBounds.MaxY));
        var boundY = BuildAxisBound(
            targetAbsBoundY, Math.Abs(scalars.CameraY), scalars.Zoom, Math.Abs(pointerMap.Y),
            Math.Abs(pointerLogical.Y - scalars.Height / 2), scalars.Height / 2);
        if (boundY is null)
            return false;

        var bound = AddConservative(boundX.Value, boundY.Value);
        if (bound is null)
            return false;

        var difference = mapDistanceLb - bound.Value;
        if (!double.IsFinite(difference))
            return false;
        var shrunk = difference * (1.0 - FinalRelativeShrink); // 覆盖 dx/ScaledDistance/比较链的相对舍入
        if (!double.IsFinite(shrunk) || shrunk <= 0)
            return false;
        shrunk = Math.BitDecrement(shrunk); // 覆盖收缩乘法的向下舍入 + subnormal 绝对量级
        return shrunk > toleranceLogical;
    }

    /// <summary>
    /// 单轴位移界（逻辑像素；全部操作数为幅值，恒非负——G4-IR-01）：
    ///   RelB·zoom·(|c|界 + |cam|) 逐项缩放后合并（永不形成溢出量级的幅值和）
    ///   + UlpBound(|px − halfW|)      （覆盖 d 的舍入、u·|d| 除法回乘、e_a 的 |q| 部）
    ///   + UlpBound(halfW)             （覆盖 halfW 的舍入与 L 加法舍入的 halfW 部）
    ///   + UlpBound(|Pmap|)·zoom       （覆盖 Pmap 加法舍入的 |cam+q| 部经 zoom 回乘）
    ///   + UlpBound(|c|界) + UlpBound(|cam|)（推导外保守余量项）
    /// 任一累加溢出 ⇒ null（不可证明 ⇒ 调用方评估该项）。
    /// </summary>
    private static double? BuildAxisBound(
        double targetAbsBound, double cameraAbs, double zoom, double pointerMapAbs,
        double pointerHalfDeltaAbs, double halfExtent)
    {
        // 相对舍入项：RelB·(max + min)·zoom = (RelB·max)·zoom + (RelB·min)·zoom
        // （逐项缩放，绝不形成 max+min 本身——±MaxValue 尺度会溢出）。
        var relativeMax = targetAbsBound * RelativeRoundingBound;
        if (!double.IsFinite(relativeMax))
            return null;
        var relativeMin = cameraAbs * RelativeRoundingBound;
        if (!double.IsFinite(relativeMin))
            return null;
        var relative = AddConservative(relativeMax, relativeMin);
        if (relative is null)
            return null;
        var relativeZoomed = relative.Value * zoom;
        if (!double.IsFinite(relativeZoomed))
            return null;

        var pointerTerm = UlpBound(pointerHalfDeltaAbs);
        var halfExtentTerm = UlpBound(halfExtent);
        var pointerMapTerm = UlpBound(pointerMapAbs) * zoom;
        if (!double.IsFinite(pointerMapTerm))
            return null;
        var targetUlpTerm = UlpBound(targetAbsBound);
        var cameraUlpTerm = UlpBound(cameraAbs);

        double? total = 0.0;
        total = AddConservative(total.Value, relativeZoomed);
        if (total is null) return null;
        total = AddConservative(total.Value, pointerTerm);
        if (total is null) return null;
        total = AddConservative(total.Value, halfExtentTerm);
        if (total is null) return null;
        total = AddConservative(total.Value, pointerMapTerm);
        if (total is null) return null;
        total = AddConservative(total.Value, targetUlpTerm);
        if (total is null) return null;
        total = AddConservative(total.Value, cameraUlpTerm);
        return total;
    }

    /// <summary>保守 ulp 界：|x|·1.2e-15 + 1e-323 ≥ ½ulp(x) 经 binade 因子与误差系数放大后的需求。</summary>
    private static double UlpBound(double magnitude)
        => Math.Abs(magnitude) * UlpRelativeBound + SubnormalFloor;

    /// <summary>保守加法：向上舍入一位（低估方向的舍入安全，无需处理）。</summary>
    private static double? AddConservative(double left, double right)
    {
        var sum = left + right;
        if (!double.IsFinite(sum))
            return null;
        return Math.BitIncrement(sum);
    }
}
