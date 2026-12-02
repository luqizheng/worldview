using System;
using System.Buffers.Binary;
using System.Globalization;
using System.Numerics;

namespace WorldView.Domain.Maps;

/// <summary>
/// Exact System.Decimal decomposition and canonical fixed-point text shared by Extent,
/// precision profiles, provenance and geometry coordinates.
/// </summary>
public static class ExactDecimalText
{
    public readonly record struct Parts(bool IsNegative, BigInteger Coefficient, int Scale);

    public static Parts GetParts(decimal value)
    {
        var bits = decimal.GetBits(value);
        var coefficient = ((BigInteger)(uint)bits[2] << 64)
            | ((BigInteger)(uint)bits[1] << 32)
            | (uint)bits[0];
        var scale = (bits[3] >> 16) & 0xFF;
        var negative = (bits[3] & int.MinValue) != 0;
        NormalizeParts(ref coefficient, ref scale);
        return new Parts(negative && !coefficient.IsZero, coefficient, scale);
    }

    public static string Format(decimal value)
    {
        var parts = GetParts(value);
        if (parts.Coefficient.IsZero)
            return "0";

        var digits = parts.Coefficient.ToString(CultureInfo.InvariantCulture);
        string number;
        if (parts.Scale == 0)
        {
            number = digits;
        }
        else if (digits.Length <= parts.Scale)
        {
            number = "0." + new string('0', parts.Scale - digits.Length) + digits;
        }
        else
        {
            var split = digits.Length - parts.Scale;
            number = digits[..split] + "." + digits[split..];
        }

        return parts.IsNegative ? "-" + number : number;
    }

    /// <summary>Compare two rational values exactly; denominators must be positive.</summary>
    public static int CompareRational(
        BigInteger leftNumerator,
        BigInteger leftDenominator,
        BigInteger rightNumerator,
        BigInteger rightDenominator)
    {
        if (leftDenominator <= BigInteger.Zero)
            throw new ArgumentOutOfRangeException(nameof(leftDenominator), "Denominator must be positive.");
        if (rightDenominator <= BigInteger.Zero)
            throw new ArgumentOutOfRangeException(nameof(rightDenominator), "Denominator must be positive.");

        return (leftNumerator * rightDenominator)
            .CompareTo(rightNumerator * leftDenominator);
    }

    /// <summary>Divide by two without rounding; false means the exact result is not a System.Decimal.</summary>
    public static bool TryDivideByTwo(decimal value, out decimal result)
    {
        var parts = GetParts(value);
        var coefficient = parts.Coefficient;
        var scale = parts.Scale;
        if (coefficient.IsEven)
        {
            coefficient /= 2;
        }
        else
        {
            coefficient *= 5;
            scale++;
        }

        NormalizeParts(ref coefficient, ref scale);
        return TryCreateDecimal(parts.IsNegative, coefficient, scale, out result);
    }

    /// <summary>Divide by ten without rounding; false means the exact result is not a System.Decimal.</summary>
    public static bool TryDivideByTen(decimal value, out decimal result)
    {
        var parts = GetParts(value);
        var scale = parts.Scale + 1;
        var coefficient = parts.Coefficient;
        if (coefficient.IsZero)
        {
            result = decimal.Zero;
            return true;
        }

        NormalizeParts(ref coefficient, ref scale);
        return TryCreateDecimal(parts.IsNegative, coefficient, scale, out result);
    }

    internal static bool TryCreateDecimal(bool negative, BigInteger coefficient, int scale, out decimal result)
    {
        var maximum = (BigInteger.One << 96) - BigInteger.One;
        if (scale is < 0 or > 28 || coefficient.Sign < 0 || coefficient > maximum)
        {
            result = default;
            return false;
        }

        var bytes = coefficient.ToByteArray(isUnsigned: true, isBigEndian: false);
        Span<byte> padded = stackalloc byte[12];
        padded.Clear();
        bytes.AsSpan().CopyTo(padded);
        var lo = BinaryPrimitives.ReadInt32LittleEndian(padded[..4]);
        var mid = BinaryPrimitives.ReadInt32LittleEndian(padded.Slice(4, 4));
        var hi = BinaryPrimitives.ReadInt32LittleEndian(padded.Slice(8, 4));
        result = new decimal(lo, mid, hi, negative && !coefficient.IsZero, (byte)scale);
        return true;
    }

    public static decimal Parse(string text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        if (!TryParseCanonicalFixedPoint(text, out var value))
        {
            throw new FormatException($"'{text}' is not canonical invariant fixed-point decimal text.");
        }

        return value;
    }

    /// <summary>
    /// 规范 invariant fixed-point 文本的真正精确解析：先按字符扫出符号与数字段，
    /// 再经 <see cref="TryCreateFromDigitRuns"/> 以 BigInteger 构造精确系数——全程
    /// 不经过 <c>decimal.TryParse</c>，绝不发生 .NET 解析器对 29 位以上有效数字的
    /// 静默舍入。最后仍以 <see cref="Format"/> 往返逐字符比对强制规范拼写
    /// （拒绝前导零、前导正号、尾随小数零、"-0"、指数、空白、垃圾）。
    /// </summary>
    private static bool TryParseCanonicalFixedPoint(string text, out decimal value)
    {
        value = default;
        var index = 0;
        var negative = false;
        if (index < text.Length && text[index] == '-')
        {
            negative = true;
            index++;
        }

        var integerStart = index;
        while (index < text.Length && text[index] is >= '0' and <= '9')
        {
            index++;
        }

        var integerLength = index - integerStart;
        if (integerLength == 0)
            return false;

        ReadOnlySpan<char> fractionDigits = [];
        if (index < text.Length)
        {
            if (text[index] != '.')
                return false;
            index++;
            var fractionStart = index;
            while (index < text.Length && text[index] is >= '0' and <= '9')
            {
                index++;
            }

            if (index == fractionStart)
                return false; // "1." 非法
            fractionDigits = text.AsSpan(fractionStart, index - fractionStart);
        }

        if (index != text.Length)
            return false; // 指数、第二分隔符、空白、尾随垃圾一律拒绝

        return TryCreateFromDigitRuns(
            negative, text.AsSpan(integerStart, integerLength), fractionDigits, out value)
            && string.Equals(Format(value), text, StringComparison.Ordinal);
    }

    /// <summary>
    /// 把固定点数字 token 的符号与数字段构造为精确 System.Decimal——本工程唯一的
    /// token→Decimal 精确转换核心（Geometry 原始 JSON number token 与 SQLite Profile
    /// TEXT 共用；不复制第二套 Decimal 算法）。数学值 = ±(integer·10^fraction位数
    /// + fraction)·10^-fraction位数，唯一允许的变换是删除小数段末尾的十进制零并同步
    /// 减少 scale。规范化后若系数超出 <c>2^96−1</c> 或 scale 不在 <c>0..28</c>
    /// （即精确值不是 System.Decimal）返回 false——绝不舍入、绝不截断。词法受理
    /// （前导零、指数、正号等）是调用方契约，本核心不做词法校验。
    /// </summary>
    internal static bool TryCreateFromDigitRuns(
        bool negative, ReadOnlySpan<char> integerDigits, ReadOnlySpan<char> fractionDigits, out decimal result)
    {
        result = default;
        if (integerDigits.IsEmpty && fractionDigits.IsEmpty)
            return false; // 无任何数字段（调用方词法缺陷）

        // 防御性去前导零（两个生产调用点的词法都不产生前导零；此处只影响超长损坏输入）。
        var integerStart = 0;
        while (integerStart < integerDigits.Length && integerDigits[integerStart] == '0')
        {
            integerStart++;
        }

        var integer = integerDigits[integerStart..];

        // 去小数段尾随零（scale 减少而数学值不变）后再判定，避免为损坏输入构造巨型系数。
        var fractionEnd = fractionDigits.Length;
        while (fractionEnd > 0 && fractionDigits[fractionEnd - 1] == '0')
        {
            fractionEnd--;
        }

        var fraction = fractionDigits[..fractionEnd];
        var scale = fraction.Length;
        if (scale > 28 || integer.Length > 29)
            return false; // ≥10^29 > 2^96−1：整数段位数即越界（无前导零）

        if (integer.IsEmpty && fraction.IsEmpty)
        {
            // "0"、"0.000" 等：零只有单一表示，负零规范为无符号零。
            return TryCreateDecimal(negative, BigInteger.Zero, 0, out result);
        }

        Span<char> digits = stackalloc char[29 + 28];
        integer.CopyTo(digits);
        fraction.CopyTo(digits[integer.Length..]);
        if (!BigInteger.TryParse(
                digits[..(integer.Length + fraction.Length)],
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var coefficient))
        {
            return false;
        }

        return TryCreateDecimal(negative, coefficient, scale, out result);
    }

    internal static void NormalizeParts(ref BigInteger coefficient, ref int scale)
    {
        while (scale > 0 && !coefficient.IsZero && BigInteger.Remainder(coefficient, 10).IsZero)
        {
            coefficient /= 10;
            scale--;
        }
    }
}
