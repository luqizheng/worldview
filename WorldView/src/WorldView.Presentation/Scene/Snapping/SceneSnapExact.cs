using System;
using System.Numerics;

namespace WorldView.Presentation.Scene.Snapping;

/// <summary>
/// 精确 dyadic 值（值 = <see cref="Mantissa"/>·2<see cref="Exponent"/>；BigInteger 尾数）。
/// G4-IR-02 修复的认证基础：对每条候选的逻辑像素距离²以精确算术重算，据此
/// 证明（或否证）binary64 呈现结果的胜者与容差分类——认证机制，不改变
/// binary64 排序/分类语义本身（合同 §5.2/§5.3 仍是规范计算语义）。
///
/// 任何有限 double 都可被精确分解（53 位尾数 + 指数；subnormal 同样精确），
/// 全部运算在 BigInteger 上无舍入、无溢出——因此不存在「无法建立」的中间结果；
/// 只有「精确结果与 binary64 呈现结果相矛盾」这一种不可证明情形（⇒ Indeterminate）。
/// </summary>
internal readonly struct SnapDyadic : IEquatable<SnapDyadic>
{
    public BigInteger Mantissa { get; }

    /// <summary>值 = Mantissa · 2^Exponent。规格化不变量：Mantissa == 0 ⇒ Exponent == 0；
    /// 否则 Mantissa 为奇数。</summary>
    public int Exponent { get; }

    private SnapDyadic(BigInteger mantissa, int exponent)
    {
        Mantissa = mantissa;
        Exponent = exponent;
    }

    public static SnapDyadic Zero { get; } = new(BigInteger.Zero, 0);

    public static SnapDyadic One { get; } = new(BigInteger.One, 0);

    /// <summary>有限 double 的精确分解（含 subnormal；±0 规格化为 Zero）。</summary>
    public static SnapDyadic FromDouble(double value)
    {
        if (!double.IsFinite(value))
            throw new InvalidOperationException("SnapDyadic requires a finite double input.");
        if (value == 0)
            return Zero; // ±0 规格化

        var bits = BitConverter.DoubleToUInt64Bits(value);
        var biasedExponent = (int)((bits >> 52) & 0x7FF);
        var negative = (bits >> 63) != 0;
        var fraction = bits & 0xF_FFFF_FFFF_FFFF;

        BigInteger mantissa;
        int exponent;
        if (biasedExponent == 0)
        {
            // subnormal：值 = fraction · 2⁻¹⁰⁷⁴（53 位之内的整数尾数，精确）。
            mantissa = fraction;
            exponent = -1074;
        }
        else
        {
            // normal：值 = (fraction + 2⁵²) · 2^(biasedExponent − 1075)。
            mantissa = (BigInteger)(fraction | (1UL << 52));
            exponent = biasedExponent - 1075;
        }

        if (negative)
            mantissa = -mantissa;
        return Normalize(mantissa, exponent);
    }

    public static SnapDyadic operator -(SnapDyadic value) => new(-value.Mantissa, value.Exponent);

    public static SnapDyadic operator +(SnapDyadic left, SnapDyadic right)
    {
        if (left.Mantissa.IsZero)
            return right;
        if (right.Mantissa.IsZero)
            return left;
        if (left.Exponent >= right.Exponent)
            return Normalize((left.Mantissa << (left.Exponent - right.Exponent)) + right.Mantissa, right.Exponent);
        return Normalize((right.Mantissa << (right.Exponent - left.Exponent)) + left.Mantissa, left.Exponent);
    }

    public static SnapDyadic operator -(SnapDyadic left, SnapDyadic right) => left + (-right);

    public static SnapDyadic operator *(SnapDyadic left, SnapDyadic right)
        => Normalize(left.Mantissa * right.Mantissa, left.Exponent + right.Exponent);

    public SnapDyadic Square => this * this;

    public int Sign => Mantissa.Sign;

    /// <summary>精确比较（对齐指数后做减法取符号）。</summary>
    public int CompareTo(SnapDyadic other) => (this - other).Sign;

    public bool Equals(SnapDyadic other) => Exponent == other.Exponent && Mantissa.Equals(other.Mantissa);
    public override bool Equals(object? obj) => obj is SnapDyadic other && Equals(other);
    public override int GetHashCode() => HashCode.Combine(Mantissa, Exponent);

    private static SnapDyadic Normalize(BigInteger mantissa, int exponent)
    {
        if (mantissa.IsZero)
            return Zero;
        while (mantissa.IsEven)
        {
            mantissa >>= 1;
            exponent++;
        }
        return new SnapDyadic(mantissa, exponent);
    }
}

/// <summary>精确有理数（dyadic 分子 / 正 dyadic 分母）——候选距离² 的精确载体。</summary>
internal readonly struct SnapDyadicRatio
{
    public SnapDyadic Numerator { get; }

    /// <summary>不变量：分母恒为正 dyadic（构造点保证），故交叉相乘保持序。</summary>
    public SnapDyadic Denominator { get; }

    public SnapDyadicRatio(SnapDyadic numerator, SnapDyadic denominator)
    {
        if (denominator.Sign <= 0)
            throw new InvalidOperationException("SnapDyadicRatio requires a positive denominator.");
        Numerator = numerator;
        Denominator = denominator;
    }

    /// <summary>精确比较：N_l·D_r vs N_r·D_l（分母为正 ⇒ 序保持）。</summary>
    public static int Compare(SnapDyadicRatio left, SnapDyadicRatio right)
        => (left.Numerator * right.Denominator).CompareTo(right.Numerator * left.Denominator);

    /// <summary>与正 dyadic 标量比较：N vs d·D。</summary>
    public static int CompareToDyadic(SnapDyadicRatio left, SnapDyadic scalar)
    {
        if (scalar.Sign < 0)
            throw new InvalidOperationException("SnapDyadicRatio requires a non-negative scalar here.");
        return left.Numerator.CompareTo(scalar * left.Denominator);
    }
}

/// <summary>
/// G4 认证用精确几何（G4-IR-02）。语义 = 合同公式的<b>实数</b>求值：
/// 逻辑变换 L(x) = w/2 + (x − cam)·zoom（§5.1 的精确语义；w/2 为实数除二，恒精确），
/// 线段闭投影 t = dot(P−A, B−A)/|B−A|² 钳制 [0,1]（§3.1），d² 为精确平方和/有理数。
/// 全部输入为有限 double（场景构造与帧守卫保证），无任何舍入或溢出路径。
/// 测试侧独立 oracle（<c>SceneSnapOracles</c>，测试程序集自有 ExactDouble）与本
/// 生产认证互不引用，二者独立成证。
/// </summary>
internal static class SceneSnapExact
{
    /// <summary>容差²（精确 dyadic；tolerance 已由查询验证为有限正值）。</summary>
    public static SnapDyadic ToleranceSquared(double tolerance)
        => SnapDyadic.FromDouble(tolerance).Square;

    /// <summary>Point 候选的精确逻辑像素距离²（目标 = 规范坐标，合同 §5）。</summary>
    public static SnapDyadic PointSquaredLogicalDistance(
        SceneSnapFrameScalars scalars, ScenePoint target, SceneSnapLogicalPointer pointer)
    {
        var dx = PointerMinusLogical(scalars, target.X, pointer.X, xAxis: true);
        var dy = PointerMinusLogical(scalars, target.Y, pointer.Y, xAxis: false);
        return dx.Square + dy.Square;
    }

    /// <summary>
    /// Line 候选的精确逻辑像素距离²（闭线段投影，端点钳制与零长线段语义同合同 §3.1/§8；
    /// 内部投影 d² = |dot·Δ − pa·len²|²/len²⁴ 以精确有理数携带）。分支按精确符号判定。
    /// </summary>
    public static SnapDyadicRatio SegmentSquaredLogicalDistance(
        SceneSnapFrameScalars scalars, ScenePoint a, ScenePoint b, SceneSnapLogicalPointer pointer)
    {
        var logicalAX = Logical(scalars, a.X, xAxis: true);
        var logicalAY = Logical(scalars, a.Y, xAxis: false);
        var paX = SnapDyadic.FromDouble(pointer.X) - logicalAX;
        var paY = SnapDyadic.FromDouble(pointer.Y) - logicalAY;
        var deltaX = Logical(scalars, b.X, xAxis: true) - logicalAX;
        var deltaY = Logical(scalars, b.Y, xAxis: false) - logicalAY;
        var atSquared = paX.Square + paY.Square;

        var dot = paX * deltaX + paY * deltaY;
        var lengthSquared = deltaX.Square + deltaY.Square;

        if (lengthSquared.Sign <= 0 || dot.Sign <= 0)
            return new SnapDyadicRatio(atSquared, SnapDyadic.One); // 零长线段 / t 钳制到 0：目标 = A

        if (dot.CompareTo(lengthSquared) >= 0)
        {
            var bx = SnapDyadic.FromDouble(pointer.X) - Logical(scalars, b.X, xAxis: true);
            var by = SnapDyadic.FromDouble(pointer.Y) - Logical(scalars, b.Y, xAxis: false);
            return new SnapDyadicRatio(bx.Square + by.Square, SnapDyadic.One); // t 钳制到 1：目标 = B
        }

        // 内部投影（逻辑空间与 map 空间的 t 精确相等——均匀缩放+平移的精确仿射；
        // 分子分母全程精确，除法只出现在最终的有理数表示里）。
        var numeratorX = dot * deltaX - paX * lengthSquared;
        var numeratorY = dot * deltaY - paY * lengthSquared;
        var numerator = numeratorX.Square + numeratorY.Square;
        var denominator = lengthSquared.Square;
        return new SnapDyadicRatio(numerator, denominator);
    }

    /// <summary>精确逻辑位置（实数语义；w/2 = dimension·0.5 恒精确）。</summary>
    private static SnapDyadic Logical(SceneSnapFrameScalars scalars, double mapCoord, bool xAxis)
        => SnapDyadic.FromDouble(xAxis ? scalars.Width : scalars.Height) * SnapDyadic.FromDouble(0.5)
           + (SnapDyadic.FromDouble(mapCoord)
              - SnapDyadic.FromDouble(xAxis ? scalars.CameraX : scalars.CameraY))
           * SnapDyadic.FromDouble(scalars.Zoom);

    private static SnapDyadic PointerMinusLogical(
        SceneSnapFrameScalars scalars, double mapCoord, double pointerCoord, bool xAxis)
        => SnapDyadic.FromDouble(pointerCoord) - Logical(scalars, mapCoord, xAxis);
}
