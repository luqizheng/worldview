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
