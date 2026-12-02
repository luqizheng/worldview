using System;
using WorldView.Domain.Maps;
using Xunit;

namespace WorldView.Domain.Tests.Maps;

public sealed class ExactDecimalTextTests
{
    [Theory]
    [InlineData("0", "0")]
    [InlineData("-0", "0")]
    [InlineData("1.2300", "1.23")]
    [InlineData("-1.2300", "-1.23")]
    [InlineData("0.0000000000000000000000000001", "0.0000000000000000000000000001")]
    [InlineData("79228162514264337593543950335", "79228162514264337593543950335")]
    [InlineData("-79228162514264337593543950335", "-79228162514264337593543950335")]
    public void Format_EmitsCanonicalFixedPoint(string input, string expected)
    {
        var value = decimal.Parse(input, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(expected, ExactDecimalText.Format(value));
    }

    [Theory]
    [InlineData("1.23")]
    [InlineData("-1.23")]
    [InlineData("0")]
    [InlineData("0.0000000000000000000000000001")]
    public void Parse_RoundTripsCanonicalText(string text)
    {
        Assert.Equal(text, ExactDecimalText.Format(ExactDecimalText.Parse(text)));
    }

    [Theory]
    [InlineData("+1")]
    [InlineData("01")]
    [InlineData("1.2300")]
    [InlineData("1e2")]
    [InlineData(" 1")]
    [InlineData("-0")]
    public void Parse_RejectsNonCanonicalText(string text)
    {
        Assert.Throws<FormatException>(() => ExactDecimalText.Parse(text));
    }

    // ---- FIX1：Parse 底层为 BigInteger 精确构造，绝不经过 decimal.TryParse 舍入 ----

    [Fact]
    public void Parse_AcceptsExactTwentyNineSignificantDigitCanonicalText()
    {
        // 28 位小数（29 位有效数字、系数 10^28+1 @ scale 28）：恰好可表示且拼写规范，
        // 必须精确接受——有效数字位数不构成舍入理由。
        const string text = "1.0000000000000000000000000001";
        var value = ExactDecimalText.Parse(text);

        var parts = ExactDecimalText.GetParts(value);
        Assert.Equal(
            System.Numerics.BigInteger.Parse("10000000000000000000000000001", System.Globalization.CultureInfo.InvariantCulture),
            parts.Coefficient);
        Assert.Equal(28, parts.Scale);
        Assert.Equal(text, ExactDecimalText.Format(value));
    }

    [Theory]
    [InlineData("1.000000000000000000000000000001")]   // scale 29：不可精确表示
    [InlineData("0.0000000000000000000000000000001")]  // scale 31：旧 decimal.TryParse 会舍入成 0
    [InlineData("79228162514264337593543950336")]      // 系数 = 2^96 越界
    [InlineData("1.")]                                 // 小数点后无数字
    [InlineData("1.2.3")]                              // 第二分隔符
    public void Parse_RejectsTextBeyondExactDecimalPrecision_InsteadOfRounding(string text)
    {
        Assert.Throws<FormatException>(() => ExactDecimalText.Parse(text));
    }

    [Fact]
    public void Parse_RoundTripsExactScaleTwentyEightMaximumMagnitude()
    {
        // M_max(28) = (2^96−1)·10^-28：29 位有效数字的精确往返。
        const string text = "7.9228162514264337593543950335";
        Assert.Equal(text, ExactDecimalText.Format(ExactDecimalText.Parse(text)));
        Assert.Equal(decimal.MaxValue, ExactDecimalText.Parse("79228162514264337593543950335"));
    }

    [Fact]
    public void CompareRational_UsesExactCrossMultiplication()
    {
        var huge = System.Numerics.BigInteger.Pow(10, 80);
        Assert.True(ExactDecimalText.CompareRational(huge, huge + 1, huge - 1, huge) > 0);
        Assert.True(ExactDecimalText.CompareRational(1, 3, 2, 5) < 0);
        Assert.True(ExactDecimalText.CompareRational(-1, 3, -2, 5) > 0);
    }

    [Fact]
    public void CompareRational_RequiresPositiveDenominators()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ExactDecimalText.CompareRational(1, 0, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ExactDecimalText.CompareRational(1, 1, 1, -1));
    }

    [Theory]
    [InlineData("0.1", "0.05")]
    [InlineData("1", "0.5")]
    [InlineData("0.0000000000000000000000000002", "0.0000000000000000000000000001")]
    public void TryDivideByTwo_ReturnsExactDecimal(string input, string expected)
    {
        var value = decimal.Parse(input, System.Globalization.CultureInfo.InvariantCulture);
        Assert.True(ExactDecimalText.TryDivideByTwo(value, out var result));
        Assert.Equal(expected, ExactDecimalText.Format(result));
    }

    [Fact]
    public void TryDivideByTwo_ScaleTwentySevenCanReachScaleTwentyEight()
    {
        Assert.True(ExactDecimalText.TryDivideByTwo(
            0.000000000000000000000000001m, out var result));
        Assert.Equal("0.0000000000000000000000000005", ExactDecimalText.Format(result));
    }

    [Fact]
    public void TryDivideByTwo_RejectsScaleTwentyEightOddCoefficient()
    {
        Assert.False(ExactDecimalText.TryDivideByTwo(0.0000000000000000000000000001m, out _));
    }

    [Theory]
    [InlineData("1", "0.1")]
    [InlineData("0.01", "0.001")]
    public void TryDivideByTen_ReturnsExactDecimal(string input, string expected)
    {
        var value = decimal.Parse(input, System.Globalization.CultureInfo.InvariantCulture);
        Assert.True(ExactDecimalText.TryDivideByTen(value, out var result));
        Assert.Equal(expected, ExactDecimalText.Format(result));
    }

    [Fact]
    public void TryDivideByTen_ZeroAlwaysRemainsRepresentable()
    {
        Assert.True(ExactDecimalText.TryDivideByTen(decimal.Zero, out var result));
        Assert.Equal(decimal.Zero, result);
    }

    [Fact]
    public void Format_MatchesExistingMapExtentCanonicalVectors()
    {
        decimal[] values =
        [
            decimal.MinValue,
            decimal.MaxValue,
            -0.0000000000000000000000000001m,
            1234.0000000000000000000000001m,
            -9999999999999999999999999999.9m,
            0m,
            1.2300000000000000000000000000m
        ];

        foreach (var value in values)
        {
            var legacy = value.ToString(
                "0.############################",
                System.Globalization.CultureInfo.InvariantCulture);
            Assert.Equal(legacy, ExactDecimalText.Format(value));
        }
    }

    [Fact]
    public void GetParts_NormalizesScaleAndNegativeZero()
    {
        var parts = ExactDecimalText.GetParts(-12.3400m);
        Assert.True(parts.IsNegative);
        Assert.Equal(new System.Numerics.BigInteger(1234), parts.Coefficient);
        Assert.Equal(2, parts.Scale);

        var zero = ExactDecimalText.GetParts(decimal.Negate(decimal.Zero));
        Assert.False(zero.IsNegative);
        Assert.Equal(System.Numerics.BigInteger.Zero, zero.Coefficient);
        Assert.Equal(0, zero.Scale);
    }
}
