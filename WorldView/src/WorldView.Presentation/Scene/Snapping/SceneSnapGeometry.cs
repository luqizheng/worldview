using System;

namespace WorldView.Presentation.Scene.Snapping;

/// <summary>
/// G4 窄相数值原语。全部公式按合同 §3.1/§8 的 binary64 语义实现：
///
/// - map→logical 与 logical→map 换算逐行镜像 Desktop <c>ViewportTransform.WorldToScreen /
///   ScreenToWorld</c> 的运算顺序（Presentation 不得引用 Desktop；等价性由
///   Desktop.Tests 的镜像矩阵钉死）。结果非有限 ⇒ false（调用方按合同 §8 处理，
///   绝不伪造坐标）。
/// - 距离使用归一化缩放 hypot（max·√(1+(min/max)²)）——不平方无界值（§8）；
///   真实距离 &gt; MaxValue 时按 IEEE 溢出为 +∞（对任何有限容差是可证明的排除）。
/// - 线段闭投影先做 2 的幂预缩放（Ilogb+1），dot/长度²/商在缩放空间内计算——
///   幂缩放精确、中间值不溢出；t 钳制到 [0,1]；t=0 ⇒ Q=A、t=1 ⇒ Q=B 精确保留
///   （§8 端点行为）；内部点在缩放空间组装后精确反缩放（|Q| ≤ max(|A|,|B|)，
///   不可能溢出）。
/// </summary>
public static class SceneSnapGeometry
{
    /// <summary>
    /// 指针逻辑像素 → map 坐标（镜像 <c>ScreenToWorld</c>：cam + (px − w/2)/zoom）。
    /// 指针坐标必须已验证有限；结果非有限（溢出）⇒ false。
    /// </summary>
    public static bool TryPointerToMap(
        SceneSnapFrameScalars scalars, SceneSnapLogicalPointer pointer, out ScenePoint map)
    {
        var worldX = scalars.CameraX + ((pointer.X - scalars.Width / 2) / scalars.Zoom);
        var worldY = scalars.CameraY + ((pointer.Y - scalars.Height / 2) / scalars.Zoom);
        if (double.IsFinite(worldX) && double.IsFinite(worldY))
        {
            map = new ScenePoint(worldX, worldY);
            return true;
        }

        map = default;
        return false;
    }

    /// <summary>
    /// map 坐标 → 逻辑像素（镜像 <c>WorldToScreen</c>：w/2 + (x − cam)·zoom）。
    /// 输入 map 坐标由场景构造保证有限；中间差积可溢出 ⇒ 结果非有限 ⇒ false。
    /// </summary>
    public static bool TryMapToLogical(
        SceneSnapFrameScalars scalars, ScenePoint map, out double logicalX, out double logicalY)
    {
        var screenX = (scalars.Width / 2) + (map.X - scalars.CameraX) * scalars.Zoom;
        var screenY = (scalars.Height / 2) + (map.Y - scalars.CameraY) * scalars.Zoom;
        if (double.IsFinite(screenX) && double.IsFinite(screenY))
        {
            logicalX = screenX;
            logicalY = screenY;
            return true;
        }

        logicalX = double.NaN;
        logicalY = double.NaN;
        return false;
    }

    /// <summary>
    /// 归一化缩放距离：max·√(1+(min/max)²)。有限输入 ⇒ 有限或 +∞；无 NaN 路径。
    /// +∞ 语义与合同公式的直接 binary64 求值一致（真实距离超出 MaxValue 时 IEEE
    /// 溢出），对任何有限容差（≤ MaxValue）都是可证明的「容差外」——绝不饱和为
    /// 伪造的有限值（§8）。
    /// </summary>
    public static double ScaledDistance(double dx, double dy)
    {
        var max = Math.Max(Math.Abs(dx), Math.Abs(dy));
        if (max == 0)
            return 0;
        var min = Math.Min(Math.Abs(dx), Math.Abs(dy));
        return max * Math.Sqrt(1.0 + (min / max) * (min / max));
    }

    /// <summary>
    /// 闭线段投影（合同 §3.1）：t = dot(P−A, B−A) / dot(B−A, B−A)，钳制 [0,1]，
    /// Q = A + t(B−A)。零长线段（A==B）⇒ t=0、Q=A（仍是 Line 候选，合同 §8）。
    /// 返回 false 仅当输入非有限或内部结果不可证明有限——调用方按候选失败处理。
    /// </summary>
    public static bool TrySegmentProjection(ScenePoint p, ScenePoint a, ScenePoint b, out double t, out ScenePoint q)
    {
        t = 0;
        q = default;
        if (!double.IsFinite(p.X) || !double.IsFinite(p.Y)
            || !double.IsFinite(a.X) || !double.IsFinite(a.Y)
            || !double.IsFinite(b.X) || !double.IsFinite(b.Y))
            return false;

        // —— 2 的幂预缩放：最大幅值归入 [0.5,1)；幂缩放精确，dot/长度²/商的
        //    中间值 ≤ ~8，不可能溢出。G4-IR-04：以 Math.ScaleB 逐操作数缩放，从不
        //    构造比例因子本身——m 为最小 subnormal 时 ILogB = −1074，旧实现的
        //    scale = 2^1073 不可表示（= ∞），subnormal 坐标乘 ∞ 产生 NaN/Infinity。
        //    ScaleB(v, e) 对任何 (有限 v, int e) 只做指数搬移：结果可表示时精确，
        //    subnormal 结果的舍入 ≤ 一个 subnormal ulp，对容差分类不可见。逆缩放
        //    同样以 ScaleB(·, −e) 执行（/2^k 与 ScaleB(·, −k) 的 IEEE 语义一致）。——
        var m = Math.Max(Math.Max(Math.Abs(p.X), Math.Abs(p.Y)),
            Math.Max(Math.Max(Math.Abs(a.X), Math.Abs(a.Y)), Math.Max(Math.Abs(b.X), Math.Abs(b.Y))));
        if (m == 0)
        {
            t = 0;
            q = a; // 全零输入：零长线段于原点
            return true;
        }

        var scaleExponent = -(Math.ILogB(m) + 1);
        var px = Math.ScaleB(p.X, scaleExponent);
        var py = Math.ScaleB(p.Y, scaleExponent);
        var ax = Math.ScaleB(a.X, scaleExponent);
        var ay = Math.ScaleB(a.Y, scaleExponent);
        var bx = Math.ScaleB(b.X, scaleExponent);
        var by = Math.ScaleB(b.Y, scaleExponent);

        var abx = bx - ax;
        var aby = by - ay;
        var lengthSquared = abx * abx + aby * aby;
        if (lengthSquared == 0)
        {
            // A==B（精确）：零长线段 ⇒ t=0、Q=A（§8：不静默转成 Point 目标）。
            t = 0;
            q = a;
            return true;
        }

        var dot = (px - ax) * abx + (py - ay) * aby;
        t = dot / lengthSquared;
        if (!double.IsFinite(t))
            return false;
        if (t < 0)
            t = 0;
        else if (t > 1)
            t = 1;

        if (t == 0)
        {
            q = a; // 端点行为精确保留（§8）
            return true;
        }
        if (t == 1)
        {
            q = b; // 端点行为精确保留（§8）
            return true;
        }

        // 内部点：缩放空间组装（|Q'| ≤ max(|A'|,|B'|)·(1+ulp)，逆 ScaleB 不可能溢出）。
        var qx = Math.ScaleB(ax + t * abx, -scaleExponent);
        var qy = Math.ScaleB(ay + t * aby, -scaleExponent);
        if (!double.IsFinite(qx) || !double.IsFinite(qy))
            return false;
        q = new ScenePoint(qx, qy);
        return true;
    }
}
