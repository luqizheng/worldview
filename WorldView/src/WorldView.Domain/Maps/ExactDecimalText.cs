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
    private const NumberStyles ParseStyles =
        NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;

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
        if (!decimal.TryParse(text, ParseStyles, CultureInfo.InvariantCulture, out var value)
            || !string.Equals(Format(value), text, StringComparison.Ordinal))
        {
            throw new FormatException($"'{text}' is not canonical invariant fixed-point decimal text.");
        }

        return value;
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
