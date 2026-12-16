using System;
using System.Numerics;

namespace WorldView.Presentation.Tests.Scene.HitTesting;

/// <summary>
/// G3 P1 独立 Oracle 的精确二进制有理数引擎（仅测试程序集使用）。
///
/// 每个binary64值被分解为 Mantissa·2^Exponent 的精确表示（含 subnormal），
/// 所有差、积、比较都以 BigInteger 精确完成——Oracle 因此对任何有限 double
/// 输入给出数学上精确的符号/顺序判定，与生产端的缩放归一化 + 过滤谓词
/// 策略完全独立（V0.1 §12.1 Oracle 隔离规则）。
/// </summary>
internal readonly struct ExactDouble : IEquatable<ExactDouble>
{
    public BigInteger Mantissa { get; }
    public int Exponent { get; }

    private ExactDouble(BigInteger mantissa, int exponent)
    {
        Mantissa = mantissa;
        Exponent = exponent;
    }

    public static ExactDouble From(double value)
    {
        if (!double.IsFinite(value))
            throw new ArgumentException("Oracle exact arithmetic requires finite doubles.", nameof(value));
        var bits = BitConverter.DoubleToInt64Bits(value);
        var sign = bits < 0 ? -1 : 1;
        var exponentBits = (int)((bits >> 52) & 0x7FF);
        ulong fraction = (ulong)(bits & 0xFFFFFFFFFFFFF);
        BigInteger mantissa;
        int exponent;
        if (exponentBits == 0)
        {
            // subnormal（含 ±0）：无隐含位。
            mantissa = new BigInteger(fraction) * sign;
            exponent = -1074;
        }
        else
        {
            mantissa = new BigInteger(fraction | 0x10000000000000UL) * sign;
            exponent = exponentBits - 1075;
        }
        return new ExactDouble(mantissa, exponent);
    }

    public bool IsZero => Mantissa.IsZero;

    public int Sign => Mantissa.Sign;

    /// <summary>精确加/减法：对齐到较小指数后合并（BigInteger 精确，无舍入）。</summary>
    public static ExactDouble operator -(ExactDouble left, ExactDouble right)
        => Combine(left, right, static (a, b) => a - b);

    public static ExactDouble operator +(ExactDouble left, ExactDouble right)
        => Combine(left, right, static (a, b) => a + b);

    private static ExactDouble Combine(ExactDouble left, ExactDouble right, Func<BigInteger, BigInteger, BigInteger> combine)
    {
        var common = Math.Min(left.Exponent, right.Exponent);
        var leftMantissa = left.Exponent == common ? left.Mantissa : left.Mantissa << (left.Exponent - common);
        var rightMantissa = right.Exponent == common ? right.Mantissa : right.Mantissa << (right.Exponent - common);
        return new ExactDouble(combine(leftMantissa, rightMantissa), common);
    }

    /// <summary>精确乘法：尾数相乘、指数相加。</summary>
    public static ExactDouble operator *(ExactDouble left, ExactDouble right)
        => new(left.Mantissa * right.Mantissa, left.Exponent + right.Exponent);

    public int CompareTo(ExactDouble other)
    {
        var common = Math.Min(Exponent, other.Exponent);
        var left = Exponent == common ? Mantissa : Mantissa << (Exponent - common);
        var right = other.Exponent == common ? other.Mantissa : other.Mantissa << (other.Exponent - common);
        return left.CompareTo(right);
    }

    public static bool operator <(ExactDouble left, ExactDouble right) => left.CompareTo(right) < 0;
    public static bool operator >(ExactDouble left, ExactDouble right) => left.CompareTo(right) > 0;
    public static bool operator <=(ExactDouble left, ExactDouble right) => left.CompareTo(right) <= 0;
    public static bool operator >=(ExactDouble left, ExactDouble right) => left.CompareTo(right) >= 0;

    public bool Equals(ExactDouble other) => CompareTo(other) == 0;
    public override bool Equals(object? obj) => obj is ExactDouble other && Equals(other);
    public override int GetHashCode() => Mantissa.GetHashCode() ^ Exponent.GetHashCode();

    /// <summary>诊断用近似 double（可能舍入；绝不用于判定）。范围安全的分解：先把大整数
    /// 降位再缩放，避免中间 ±∞/0 污染（如 NaN = ∞/∞）。</summary>
    public double ToApproximateDouble()
    {
        if (Mantissa.IsZero)
            return 0d;
        var bitLength = (int)Mantissa.GetBitLength();
        var highExponent = bitLength - 1 + Exponent; // ⌈log₂|value|⌉ 邻域
        if (highExponent > 1023)
        {
            // 值超出 double 范围：保留 53 位相对精度后缩放（合法地得到 ±∞）。
            var reduced = (double)(Mantissa >> (bitLength - 53));
            return reduced * Math.Pow(2, highExponent);
        }
        if (highExponent < -1074)
            return 0d; // 低于最小 subnormal（合法近似为 0）
        var shift = Math.Max(0, bitLength - 53);
        var mantissa = (double)(Mantissa >> shift);
        return mantissa * Math.Pow(2, Exponent + shift);
    }

    public override string ToString() => $"{Mantissa}·2^{Exponent}";
}
