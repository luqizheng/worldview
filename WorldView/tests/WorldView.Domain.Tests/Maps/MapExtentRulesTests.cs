using System;
using System.Globalization;
using WorldView.Domain.Maps;
using Xunit;

namespace WorldView.Domain.Tests.Maps;

public sealed class MapExtentRulesTests
{
    [Fact]
    public void Validate_RequiresStrictlyPositiveWidthAndHeight()
    {
        MapExtentRules.Validate(new MapExtent(-10m, -20m, 10m, 20m));

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            MapExtentRules.Validate(new MapExtent(1m, 0m, 1m, 2m)));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            MapExtentRules.Validate(new MapExtent(0m, 2m, 1m, 2m)));
    }

    [Fact]
    public void FormatCoordinate_UsesNormalizedInvariantFixedPoint()
    {
        var originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            Assert.Equal("0", MapExtentRules.FormatCoordinate(-0.000m));
            Assert.Equal("1234.0000000000000000000000001",
                MapExtentRules.FormatCoordinate(1234.0000000000000000000000001m));
            Assert.Equal("-0.125", MapExtentRules.FormatCoordinate(-0.125m));
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    [Theory]
    [InlineData("01")]
    [InlineData("1.0")]
    [InlineData("1e2")]
    [InlineData("+1")]
    [InlineData(" 1")]
    [InlineData("1,25")]
    public void ParseCoordinate_RejectsNonCanonicalSpellings(string value)
    {
        Assert.Throws<FormatException>(() => MapExtentRules.ParseCoordinate(value));
    }

    [Fact]
    public void ParseAndFormat_PreserveHighPrecisionDecimalExactly()
    {
        const string minX = "-12345678901234567890.12345678";
        const string minY = "0";
        const string maxX = "12345678901234567890.12345678";
        const string maxY = "0.0000000000000000000000000001";

        var extent = MapExtentRules.Parse(minX, minY, maxX, maxY);
        var formatted = MapExtentRules.Format(extent);

        Assert.Equal(minX, formatted.MinX);
        Assert.Equal(minY, formatted.MinY);
        Assert.Equal(maxX, formatted.MaxX);
        Assert.Equal(maxY, formatted.MaxY);
        Assert.Equal(extent, MapExtentRules.Parse(
            formatted.MinX, formatted.MinY, formatted.MaxX, formatted.MaxY));
    }

    [Fact]
    public void Parse_RejectsInvalidRectangle()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            MapExtentRules.Parse("2", "0", "1", "1"));
    }
}
