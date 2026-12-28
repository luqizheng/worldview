using System.Security.Cryptography;
using System.Text;

namespace WorldView.TestFixtures.Pra05;

public enum Pra05RasterTileKind
{
    Valid,
    ValidZero,
    NoData,
}

/// <summary>One deterministic raster coverage tile in the contract-level stand-in descriptor.</summary>
public sealed record Pra05RasterTile(
    int Column,
    int Row,
    Pra05MapExtent Bounds,
    Pra05RasterTileKind Kind,
    int ValueMin,
    int ValueMax);

/// <summary>
/// Contract-level raster stand-in for the §12.1 mixed vector + Field raster fixture. It is a
/// deterministic fixture descriptor only: no Field Package decode, display sampling, colorization,
/// raster cache or PRA-07 presentation path is implemented or implied.
/// </summary>
public sealed record Pra05RasterStandInDefinition(
    string Id,
    int FixtureSeed,
    Pra05MapExtent Extent,
    int Columns,
    int Rows,
    int DisplayTilePixelWidth,
    int DisplayTilePixelHeight,
    string FieldRevisionFingerprint,
    IReadOnlyList<Pra05RasterTile> Tiles)
{
    public int SimulatedDecodedRgbaBytesPerTile
        => checked(DisplayTilePixelWidth * DisplayTilePixelHeight * 4);
}

public static class Pra05RasterStandInFactory
{
    public const string SchemaVersion = "pra05-raster-standin-v1";
    public const int DefaultColumns = 16;
    public const int DefaultRows = 16;
    public const int DefaultDisplayTilePixelWidth = 256;
    public const int DefaultDisplayTilePixelHeight = 256;

    public static Pra05RasterStandInDefinition Create(int fixtureSeed, Pra05MapExtent extent)
    {
        ArgumentNullException.ThrowIfNull(extent);
        var rng = new Pra05DeterministicRng(unchecked((ulong)fixtureSeed ^ 0xA5A5_5A5A_1234_5678UL));
        var tiles = new List<Pra05RasterTile>(DefaultColumns * DefaultRows);
        var cellWidth = extent.Width / DefaultColumns;
        var cellHeight = extent.Height / DefaultRows;
        for (var row = 0; row < DefaultRows; row++)
        {
            for (var column = 0; column < DefaultColumns; column++)
            {
                var ordinal = row * DefaultColumns + column;
                var kind = ordinal % 23 == 5
                    ? Pra05RasterTileKind.NoData
                    : ordinal % 29 == 11
                        ? Pra05RasterTileKind.ValidZero
                        : Pra05RasterTileKind.Valid;
                var valueMin = kind switch
                {
                    Pra05RasterTileKind.NoData => -1,
                    Pra05RasterTileKind.ValidZero => 0,
                    _ => rng.NextInt(0, 30_000),
                };
                var valueMax = kind switch
                {
                    Pra05RasterTileKind.NoData => -1,
                    Pra05RasterTileKind.ValidZero => 0,
                    _ => valueMin + rng.NextInt(1, 30_000),
                };
                var bounds = new Pra05MapExtent(
                    extent.MinX + column * cellWidth,
                    extent.MinY + row * cellHeight,
                    extent.MinX + (column + 1) * cellWidth,
                    extent.MinY + (row + 1) * cellHeight);
                tiles.Add(new Pra05RasterTile(column, row, bounds, kind, valueMin, valueMax));
            }
        }

        var fingerprintInput = $"{SchemaVersion}|{fixtureSeed}|{extent.MinX:R}|{extent.MinY:R}|{extent.MaxX:R}|{extent.MaxY:R}";
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(fingerprintInput))).ToLowerInvariant();
        return new Pra05RasterStandInDefinition(
            Id: $"field-standin-{DefaultColumns}x{DefaultRows}",
            FixtureSeed: fixtureSeed,
            Extent: extent,
            Columns: DefaultColumns,
            Rows: DefaultRows,
            DisplayTilePixelWidth: DefaultDisplayTilePixelWidth,
            DisplayTilePixelHeight: DefaultDisplayTilePixelHeight,
            FieldRevisionFingerprint: fingerprint,
            Tiles: tiles);
    }
}