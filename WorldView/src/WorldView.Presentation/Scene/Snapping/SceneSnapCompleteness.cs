using System;

namespace WorldView.Presentation.Scene.Snapping;

/// <summary>
/// Broad-phase 完备性证明（合同 §8 条目 4–5；「绝不因截断候选集返回错误 NoCandidate」）。
///
/// G2 指针中心 AABB 查询返回的候选直接进入窄相；未返回的合格项只有在
/// 「逻辑像素距离 &gt; 容差」可被证明时才允许跳过。证明式：
///
///   screen(c) − pointer = zoom·(c − Pmap) + E，|E| ≤ B（代数恒等式，逐舍入项展开）
///   B = Σx 4u·(|c.x|界+|camX|)·zoom + u·(W/2 + |px − W/2| + |Pmap.x|·zoom)
///     + Σy 4u·(|c.y|界+|camY|)·zoom + u·(H/2 + |py − H/2| + |Pmap.y|·zoom)
///
/// 其中 |c|界 取自 RenderBounds（窄相目标坐标必在其内）。map 距离下界取
/// RenderBounds 对查询框的轴向超出（RenderBounds ⊇ 目标 ⇒ 目标超出 ≥ 该值）。
/// 排除条件：BitDecrement(zoom·excess) − B &gt; tolerance。zoom·excess 溢出时以
/// BitDecrement(MaxValue) 为保守替身（B 有限时仍成立）。任何界无法以有限
/// binary64 建立 ⇒ 不排除（该项进入窄相评估——绝不静默丢弃）。
/// </summary>
internal static class SceneSnapCompleteness
{
    /// <summary>保守乘子：≥ 4·2⁻⁵³（三重相对舍入和）并留余量；幅值影响可忽略。</summary>
    private const double RelativeRoundingBound = 1.7763568394002505e-15; // 2⁻⁴⁹

    /// <summary>单个有限 double 的半个 ulp 上界（含 subnormal 下限余量）。</summary>
    private static double HalfUlpUpper(double x)
        => Math.Abs(x) * 2.25e-16 + 5e-324;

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

        // —— 位移界 B（逻辑像素单位；任一累加溢出 ⇒ 不排除）。——
        var boundX = BuildAxisBound(
            Math.Max(Math.Abs(renderBounds.MinX), Math.Abs(renderBounds.MaxX)),
            scalars.CameraX, scalars.Zoom, pointerMap.X,
            Math.Abs(pointerLogical.X - scalars.Width / 2), scalars.Width / 2);
        if (boundX is null)
            return false;
        var boundY = BuildAxisBound(
            Math.Max(Math.Abs(renderBounds.MinY), Math.Abs(renderBounds.MaxY)),
            scalars.CameraY, scalars.Zoom, pointerMap.Y,
            Math.Abs(pointerLogical.Y - scalars.Height / 2), scalars.Height / 2);
        if (boundY is null)
            return false;

        var bound = AddConservative(boundX.Value, boundY.Value);
        if (bound is null)
            return false;

        var difference = mapDistanceLb - bound.Value;
        if (!double.IsFinite(difference))
            return false;
        difference = Math.BitDecrement(difference); // 覆盖减法向上舍入
        return difference > toleranceLogical;
    }

    /// <summary>单轴位移界：4u·(|c|界+|cam|)·zoom + u·(半宽 + |px − 半宽|) + u·|Pmap|·zoom。</summary>
    private static double? BuildAxisBound(
        double targetAbsBound, double camera, double zoom, double pointerMap,
        double pointerHalfDelta, double halfExtent)
    {
        var operandSum = AddConservative(targetAbsBound, Math.Abs(camera));
        if (operandSum is null)
            return null;
        var subtractTerm = HalfUlpUpper(operandSum.Value);                       // (c − cam) 减法舍入
        var productOperand = AddConservative(operandSum.Value, subtractTerm);
        if (productOperand is null)
            return null;
        var scaled = productOperand.Value * zoom;                                 // (c − cam)·zoom 幅值界
        if (!double.IsFinite(scaled))
            return null;
        var relative = scaled * RelativeRoundingBound;                            // 三重相对舍入 × 幅值
        if (!double.IsFinite(relative))
            return null;
        var halfExtentTerm = HalfUlpUpper(halfExtent);                            // +w/2 加法舍入
        var pointerTerm = HalfUlpUpper(pointerHalfDelta);                         // Pmap 除法舍入（δ）
        var pointerMapTerm = HalfUlpUpper(Math.Abs(pointerMap)) * zoom;           // Pmap 加法舍入 × zoom
        if (!double.IsFinite(pointerMapTerm))
            return null;

        double? total = 0.0;
        total = AddConservative(total.Value, relative);
        if (total is null) return null;
        total = AddConservative(total.Value, halfExtentTerm);
        if (total is null) return null;
        total = AddConservative(total.Value, pointerTerm);
        if (total is null) return null;
        total = AddConservative(total.Value, pointerMapTerm);
        return total;
    }

    /// <summary>保守加法：向上舍入一位（低估方向的舍入安全，无需处理）。</summary>
    private static double? AddConservative(double left, double right)
    {
        var sum = left + right;
        if (!double.IsFinite(sum))
            return null;
        return Math.BitIncrement(sum);
    }
}
