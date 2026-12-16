using System;
using System.Collections.Generic;
using System.Numerics;

namespace WorldView.Presentation.Scene.HitTesting;

/// <summary>
/// 命中测试的纯 map-space 数值核心（G3 V0.3 §4.2 / §10.2 的规范实例化；internal 纯函数）。
///
/// 策略（V0.3 §10.2 逐条实现，无自由度）：
/// 1. 二次幂预缩放：M = 涉及坐标的最大模；e = Ilogb(M)+1（M = 0 ⇒ e = 0）；
///    坐标以 v·2^(−e) ∈ [−1, 1] 进入运算——二次幂乘法精确，除非下溢
///    （绝对误差 ≤ M·2^−1074，相对 M 的 ≤ 2^−1074）。
/// 2. 有界中间量：缩放差 ≤ 2、积 ≤ 4、和 ≤ 8、距离 ≤ 6——任何有限输入都不可能溢出/NaN。
///    L′ == 0（含缩放塌缩）走显式端点分支，塌缩误差以真实段长为界。
/// 3. 先重缩放再比较：距离以精确 ScaleB(d′, e) 回到 map 单位；全部阈值比较发生在
///    原始 map 单位（阈值绝不缩放）；重缩放溢出到 +∞ 即可证「超出一切有限阈值」——
///    是可证的「无事实」，绝不是失败、也绝不是 Indeterminate（V0.3 §10.5 N9）。
/// 4. 多边形 parity：缩放空间的过滤精确谓词——|det| &gt; 2^−47·(|p₁|+|p₂|) + 2^−1060 时
///    取 fl(det) 符号（≤ 8 次舍入贡献 ≤ 2^−50·(|p₁|+|p₂|)，常数含 ≥ 8× 裕度；附加项以
///    ≥ 2^12 裕度盖住预缩放下溢噪声）；否则对原始 double 的精确有理值做
///    System.Numerics.BigInteger 精确重算（BCL，无第三方依赖）。parity 对任何有限输入
///    无数值歧义、无定义失败路径（V0.3 §10.2 条目 5）。
/// 5. 半开交叉规则：边计 crossing 当且仅当 (Vi.Y &gt; P.Y) ≠ (Vi+1.Y &gt; P.Y) 且
///    sign(cross) == sign(Vi+1.Y − Vi.Y)；cross == 0 不计（严格 P.X &lt; x* 约定）。
///    水平边与零长边永不计（两侧比较相等）。
///
/// 数值注记（N-03 纪律）：不复制设计评审发现的错误不等式；本文档只使用重算值
/// 4u₆₄·2^22.2 ≈ 2.18×10⁻⁹ ≈ 2⁻²⁸·⁸（若需引用 Domain A 的 binary64 贡献量级）。
///
/// 不变量：任何候选证据字段绝不携带 NaN/±∞（+∞ 距离只产生「无事实」）。
/// 不引入任何 epsilon 拓宽闭区间语义（V0.3 §4.4）。
/// </summary>
internal static class SceneHitGeometry
{
    /// <summary>
    /// 坐标路径的相对收窄界：4 次 binary64 正确舍入 + 一次 binary32 收窄
    /// （4u₆₄ + 2⁻²⁴ ≈ 5.97×10⁻⁸，binary32 主导；V0.3 §10.4 修正后的推导）。
    /// </summary>
    public static double CoordinateNarrowingRelativeBound { get; } = 4.0 * Pow2(-53) + Pow2(-24);

    /// <summary>
    /// 长度（stroke 宽 / marker 半径）路径的相对收窄界：2 次 binary64 乘法 + 一次 binary32 收窄
    /// （2u₆₄ + 2⁻²⁴ ≈ 5.96×10⁻⁸；V0.3 §10.4 条目 3；N-02：marker 半径走同一长度转换路径，
    /// 必须与宽度一样进入预算）。
    /// </summary>
    public static double LengthNarrowingRelativeBound { get; } = 2.0 * Pow2(-53) + Pow2(-24);

    /// <summary>过滤谓词的相对阈值常数（2⁻⁴⁷；对 ≤ 2⁻⁵⁰ 的舍入误差含 ≥ 8× 裕度）。</summary>
    private static readonly double CrossFilterRelative = Pow2(-47);

    /// <summary>过滤谓词的绝对下限（2⁻¹⁰⁶⁰；对预缩放下溢噪声 ≤ ~2⁻¹⁰⁷² 含 ≥ 2¹² 裕度）。</summary>
    private static readonly double CrossFilterAbsoluteFloor = Pow2(-1060);

    private static double Pow2(int exponent) => Math.ScaleB(1.0, exponent);

    // ---------- 设备长度转换镜像（renderer `DevicePixel.TryFromMapLength` 的精确镜像） ----------

    /// <summary>
    /// 逐条镜像 <c>DevicePixel.TryFromMapLength</c>（baseline f00fc9cb :53–75）：
    /// binary64 两次乘法后检查，再收窄到 float 并检查。Presentation 不引用 Desktop；
    /// 等价性由 Desktop.Tests 的逐行对照矩阵独立验证（renderer 语义权威不变）。
    /// </summary>
    public static bool TryConvertDeviceLength(double mapLength, double zoom, double renderScaling, out float deviceLength)
    {
        deviceLength = 0;
        if (!double.IsFinite(mapLength) || mapLength < 0
            || !double.IsFinite(zoom) || zoom <= 0
            || !double.IsFinite(renderScaling) || renderScaling <= 0)
            return false;

        var logicalLength = mapLength * zoom;
        if (!double.IsFinite(logicalLength))
            return false;

        var scaledLength = logicalLength * renderScaling;
        if (!double.IsFinite(scaledLength) || scaledLength > float.MaxValue)
            return false;

        var narrowed = (float)scaledLength;
        if (!float.IsFinite(narrowed))
            return false;

        deviceLength = narrowed;
        return true;
    }

    // ---------- 缩放归一化（§10.2 条目 1–3） ----------

    /// <summary>
    /// 由查询点与全部涉及顶点计算局部缩放指数 e（M = max|·|，e = Ilogb(M)+1，M = 0 ⇒ e = 0）。
    /// 输入保证有限（Scene* 构造器强制）。
    /// </summary>
    public static int ComputeScaleExponent(ScenePoint queryPoint, IReadOnlyList<ScenePoint> vertices)
    {
        var max = Math.Max(Math.Abs(queryPoint.X), Math.Abs(queryPoint.Y));
        foreach (var vertex in vertices)
        {
            max = Math.Max(max, Math.Abs(vertex.X));
            max = Math.Max(max, Math.Abs(vertex.Y));
        }
        return max == 0 ? 0 : Math.ILogB(max) + 1;
    }

    /// <summary>二次幂缩放 v·2^(−e)：精确，除非下溢（计入 §10.2 条目 1 的误差界）。</summary>
    public static double ScaleDown(double value, int exponent) => Math.ScaleB(value, -exponent);

    /// <summary>
    /// 精确重缩放 d′·2^e。溢出返回 +∞——调用方据 §10.2 条目 3 判「可证超出一切有限阈值」，
    /// 产出「无事实」（不是失败、不是 Indeterminate）。
    /// </summary>
    public static double RescaleDistance(double scaledDistance, int exponent) => Math.ScaleB(scaledDistance, exponent);

    /// <summary>
    /// 缩放空间点到段距离（有界中间量；L′ == 0 显式端点分支）。
    /// 返回缩放空间距离 d′（≤ 6；调用方负责重缩放后比较）。
    /// </summary>
    public static double ScaledPointSegmentDistance(
        double px, double py, double ax, double ay, double bx, double by)
    {
        var dx = bx - ax; // ≤ 2
        var dy = by - ay; // ≤ 2
        var length = ScaledDistance(dx, dy); // ≤ 2√2；归一化 hypot 防止小分量平方下溢
        // length² 在 length < ~1e-154 时下溢为 0（dot 同时下溢 ⇒ t = 0/0 = NaN）。
        // 此时真实段长 < 1e-154（缩放单位）——按 L′ == 0 塌缩规则取端点分支
        // （塌缩误差以真实段长为界，V0.3 §10.2 条目 2），绝不把 NaN 送入分类。
        if (length == 0 || length * length == 0)
            return ScaledDistance(px - ax, py - ay);
        var dot = dx * (px - ax) + dy * (py - ay);   // ≤ 4 + 4 = 8（可下溢为 0：t = 0 = 端点投影，可判定）
        var t = Clamp(dot / (length * length), 0.0, 1.0);
        var cx = ax + t * dx; // ≤ 3
        var cy = ay + t * dy;
        return ScaledDistance(px - cx, py - cy);
    }

    /// <summary>
    /// 缩放空间欧氏距离——归一化 hypot：max·Sqrt(1 + (min/max)²)。
    /// 平方和的朴素实现会在 subnormal 分量上破坏性下溢（N2 回归钉捕获的缺陷）；
    /// 归一化形式在 |dx|,|dy| ≤ 3 的缩放界内无溢出，min/max ∈ [0,1] 无下溢，
    /// ratio² 低于 2⁻⁵³ 时的丢弃 ≤ max 的一个 ulp（可接受舍入，非破坏性）。
    /// </summary>
    public static double ScaledDistance(double dx, double dy)
    {
        var absX = Math.Abs(dx);
        var absY = Math.Abs(dy);
        var max = absX > absY ? absX : absY;
        if (max == 0)
            return 0;
        var min = absX > absY ? absY : absX;
        var ratio = min / max; // ∈ [0, 1]
        return max * Math.Sqrt(1.0 + ratio * ratio);
    }

    private static double Clamp(double value, double min, double max)
        => value < min ? min : (value > max ? max : value);

    // ---------- 多边形 parity：过滤精确谓词（§10.2 条目 5） ----------

    /// <summary>
    /// 一条边 (A→B) 是否被从 P 出发的 +X 射线计入。半开规则在原始 double 比较上精确；
    /// cross/Δy 符号走缩放过滤谓词，不可证时 BigInteger 精确兜底。
    /// </summary>
    public static bool EdgeCrossesHorizontalRay(ScenePoint a, ScenePoint b, ScenePoint p, int exponent)
    {
        var aboveA = a.Y > p.Y; // 精确比较（无算术）
        var aboveB = b.Y > p.Y;
        if (aboveA == aboveB)
            return false; // 含水平边与零长边（永不交叉）

        var deltaYScaled = ScaleDown(b.Y, exponent) - ScaleDown(a.Y, exponent);
        if (deltaYScaled == 0)
        {
            // 缩放下溢塌缩：Δy 的真实符号必须精确判定（sign 顺序被要求保真的场景）。
            var exactDelta = ExactScaledInteger(b.Y) - ExactScaledInteger(a.Y);
            var deltaSignExact = exactDelta.Sign;
            var crossSignExact = ExactCrossSign(a, b, p);
            return crossSignExact != 0 && crossSignExact == deltaSignExact;
        }

        var cross = ScaledCross(a, b, p, exponent);
        if (double.IsFinite(cross) && Math.Abs(cross) > FilterThreshold(a, b, p, exponent))
            return Math.Sign(cross) == Math.Sign(deltaYScaled);

        // 过滤不可证（或任何非有限中间量）：精确重算，无歧义。
        var crossSign = ExactCrossSign(a, b, p);
        return crossSign != 0 && crossSign == Math.Sign(deltaYScaled);
    }

    /// <summary>
    /// 缩放空间的 cross = Δx·(P.y−A.y) − Δy·(P.x−A.x)（积 ≤ 4，差 ≤ 8；无溢出/NaN）。
    /// x* &gt; P.X ⇔ sign(cross) = sign(Δy)；cross = 0 ⇒ 不计（严格 P.X &lt; x* 约定）。
    /// </summary>
    private static double ScaledCross(ScenePoint a, ScenePoint b, ScenePoint p, int exponent)
    {
        var dx = ScaleDown(b.X, exponent) - ScaleDown(a.X, exponent);
        var dy = ScaleDown(b.Y, exponent) - ScaleDown(a.Y, exponent);
        var ex = ScaleDown(p.X, exponent) - ScaleDown(a.X, exponent);
        var ey = ScaleDown(p.Y, exponent) - ScaleDown(a.Y, exponent);
        return dx * ey - dy * ex;
    }

    /// <summary>过滤阈值 2⁻⁴⁷·(|p₁| + |p₂|) + 2⁻¹⁰⁶⁰（p₁ = Δx·(P.y−A.y)，p₂ = Δy·(P.x−A.x)）。</summary>
    private static double FilterThreshold(ScenePoint a, ScenePoint b, ScenePoint p, int exponent)
    {
        var p1 = (ScaleDown(b.X, exponent) - ScaleDown(a.X, exponent)) * (ScaleDown(p.Y, exponent) - ScaleDown(a.Y, exponent));
        var p2 = (ScaleDown(b.Y, exponent) - ScaleDown(a.Y, exponent)) * (ScaleDown(p.X, exponent) - ScaleDown(a.X, exponent));
        return CrossFilterRelative * (Math.Abs(p1) + Math.Abs(p2)) + CrossFilterAbsoluteFloor;
    }

    /// <summary>
    /// 对原始 double 的精确有理值重算 cross 的符号（BigInteger；每坐标精确值
    /// m·2^exp 统一放大 2^1074 成整数，符号不受统一缩放影响）。
    /// </summary>
    public static int ExactCrossSign(ScenePoint a, ScenePoint b, ScenePoint p)
    {
        var ax = ExactScaledInteger(a.X);
        var ay = ExactScaledInteger(a.Y);
        var bx = ExactScaledInteger(b.X);
        var by = ExactScaledInteger(b.Y);
        var px = ExactScaledInteger(p.X);
        var py = ExactScaledInteger(p.Y);
        var cross = (bx - ax) * (py - ay) - (by - ay) * (px - ax);
        return cross.Sign;
    }

    /// <summary>double 的精确整数值 m·2^(exp+1074)（对一切有限 double 成立，含 subnormal）。</summary>
    private static BigInteger ExactScaledInteger(double value)
    {
        var bits = BitConverter.DoubleToInt64Bits(value);
        var sign = bits < 0 ? -1L : 1L;
        var exponentBits = (int)((bits >> 52) & 0x7FF);
        ulong fraction = (ulong)(bits & 0xFFFFFFFFFFFFF);
        long mantissa;
        int shift;
        if (exponentBits == 0)
        {
            mantissa = unchecked((long)fraction) * sign; // subnormal：无隐含位
            shift = 0;
        }
        else
        {
            mantissa = unchecked((long)(fraction | 0x10000000000000UL)) * sign;
            shift = exponentBits - 1075 + 1074; // ∈ [0, 2097]
        }
        return new BigInteger(mantissa) << shift;
    }

    // ---------- N-01 / N-02 数值防护：收窄位移界（map 单位） ----------

    /// <summary>
    /// 估算候选「绘制边缘因浮点收窄而偏离解析边界」的 map 单位上界：
    /// CoordinateNarrowingRelativeBound·(max(|v.axis|+|cam.axis|) + 视口半长/zoom)
    /// + LengthNarrowingRelativeBound·(最大已转换 map 长度：marker 半径 r 与 stroke 宽 w，N-02)。
    /// 逐操作数上界（绝不信最终投影 |c|——N-01 禁止以 |c| 单独定界）；
    /// 任何非有限中间量 ⇒ 无法建立界限 ⇒ fail closed（返回 false）。
    /// </summary>
    public static bool TryNarrowingDisplacementBound(
        IReadOnlyList<ScenePoint> vertices,
        double maxConvertedMapLength,
        double viewportMaxHalf,
        double zoom,
        double cameraX,
        double cameraY,
        out double bound)
    {
        bound = 0;
        var maxAxisDistance = 0.0;
        foreach (var vertex in vertices)
        {
            var distanceX = Math.Abs(vertex.X) + Math.Abs(cameraX);
            var distanceY = Math.Abs(vertex.Y) + Math.Abs(cameraY);
            if (!double.IsFinite(distanceX) || !double.IsFinite(distanceY))
                return false;
            maxAxisDistance = Math.Max(maxAxisDistance, distanceX);
            maxAxisDistance = Math.Max(maxAxisDistance, distanceY);
        }

        if (!double.IsFinite(viewportMaxHalf) || viewportMaxHalf < 0
            || !double.IsFinite(zoom) || zoom <= 0
            || !double.IsFinite(maxConvertedMapLength) || maxConvertedMapLength < 0)
            return false;

        var viewportTerm = viewportMaxHalf / zoom; // "+W/2" 原点项折算回 map 单位
        if (!double.IsFinite(viewportTerm))
            return false;

        var coordinateTerm = maxAxisDistance + viewportTerm;
        if (!double.IsFinite(coordinateTerm))
            return false;

        bound = CoordinateNarrowingRelativeBound * coordinateTerm
            + LengthNarrowingRelativeBound * maxConvertedMapLength;
        return double.IsFinite(bound);
    }
}
