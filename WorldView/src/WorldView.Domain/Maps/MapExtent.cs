using System;

namespace WorldView.Domain.Maps;

/// <summary>
/// An exact, axis-aligned rectangle in the owning Map's declared world-unit XY space.
/// Coordinates are decimals by design; Map Extent must never pass through binary floating point.
/// </summary>
public sealed record MapExtent(decimal MinX, decimal MinY, decimal MaxX, decimal MaxY);

/// <summary>Pure validation and canonical persistence rules for Map Extent coordinates.</summary>
public static class MapExtentRules
{
    /// <summary>Validate that the rectangle has strictly positive width and height.</summary>
    public static void Validate(MapExtent extent)
    {
        ArgumentNullException.ThrowIfNull(extent);
        if (extent.MinX >= extent.MaxX)
            throw new ArgumentOutOfRangeException(nameof(extent), "Map Extent requires MinX to be less than MaxX.");
        if (extent.MinY >= extent.MaxY)
            throw new ArgumentOutOfRangeException(nameof(extent), "Map Extent requires MinY to be less than MaxY.");
    }

    /// <summary>Format a decimal as canonical invariant fixed-point text.</summary>
    public static string FormatCoordinate(decimal value) => ExactDecimalText.Format(value);

    /// <summary>Parse only canonical invariant fixed-point text.</summary>
    public static decimal ParseCoordinate(string value) => ExactDecimalText.Parse(value);

    /// <summary>Validate and serialize the four coordinates in invariant fixed-point form.</summary>
    public static (string MinX, string MinY, string MaxX, string MaxY) Format(MapExtent extent)
    {
        Validate(extent);
        return (
            FormatCoordinate(extent.MinX),
            FormatCoordinate(extent.MinY),
            FormatCoordinate(extent.MaxX),
            FormatCoordinate(extent.MaxY));
    }

    /// <summary>Parse and validate a complete persisted rectangle.</summary>
    public static MapExtent Parse(string minX, string minY, string maxX, string maxY)
    {
        var extent = new MapExtent(
            ParseCoordinate(minX),
            ParseCoordinate(minY),
            ParseCoordinate(maxX),
            ParseCoordinate(maxY));
        Validate(extent);
        return extent;
    }
}
