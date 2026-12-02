using System;
using System.Collections.Generic;
using WorldView.Domain.Geometry;
using WorldView.Domain.Maps;
using WorldView.Domain.Objects;
using WorldView.Domain.Persistence;
using WorldView.Domain.Registry;
using Xunit;

namespace WorldView.Domain.Tests.Geometry;

public sealed class ExactGeometryEnvelopeReaderTests
{
    private static readonly Guid ProjectId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static CoordinatePrecisionProfileRecord Profile(
        int pStar = 2,
        decimal q = 0.05m) => new()
    {
        ProfileId = "test-scene:precision-v1",
        Version = 1,
        CoordinateUnit = "world-unit",
        AxisOrder = SpatialAxisOrder.XY,
        NumericRepresentation = $"decimal-fixed/{pStar}",
        MaximumAbsoluteQuantizationError = q,
        RoundingMode = MidpointRounding.ToEven,
        MinimumAuthoringTolerance = q * 10m,
        SmallestMeaningfulFeatureSize = q * 20m,
    };

    private static SpatialReferenceDefinitionRecord SpatialReference(
        CoordinatePrecisionProfileRecord? profile = null,
        bool includeProfile = true) =>
        SpatialReferenceRules.Create(new SpatialReferenceDefinitionRecord
        {
            ProjectId = ProjectId,
            SpatialReferenceId = "scene-test-sr",
            DefinitionVersion = 1,
            Kind = SpatialReferenceKind.LocalCartesian,
            CoordinateUnit = "world-unit",
            AxisOrder = SpatialAxisOrder.XY,
            Dimension = 2,
            ValidDomainJson = "{}",
            WrapBehavior = SpatialWrapBehavior.None,
            VerticalReferenceId = null,
            PrecisionProfile = includeProfile ? profile ?? Profile() : null,
            DefinitionParametersJson = "{\"origin\":\"map-local\"}",
            MeasurementCapabilitiesJson = "{}",
            ProvenanceJson = "{\"kind\":\"test\"}",
            DefinitionFingerprint = string.Empty,
            CreatedAtUtcMs = 1,
        });

    private static GeometryComponentManifest Manifest(
        string role,
        string family,
        long schemaVersion = 1) => new()
    {
        GeometryComponentId = Guid.NewGuid(),
        GeometryRole = role,
        GeometryFamily = family,
        Dimension = 2,
        SpatialReferenceId = "scene-test-sr",
        GeometrySchemaVersion = schemaVersion,
        AssetId = Guid.NewGuid(),
        ContentHash = new string('a', 64),
    };

    [Fact]
    public void ReadFirstSlice_PointRetainsExactDecimalCoordinates()
    {
        var profile = Profile(pStar: 16, q: 0.000000000000001m);
        var spatialReference = SpatialReference(profile);
        var manifest = Manifest("location", "point");
        var json = ExactGeometryEnvelopeWriter.WritePoint(
            spatialReference.SpatialReferenceId,
            spatialReference.AxisOrder.ToString(),
            spatialReference.CoordinateUnit,
            profile.ProfileId,
            new ExactGeometryPoint(1.0000000000000001m, -2.25m));

        var result = ExactGeometryEnvelopeReader.ReadFirstSlice(
            json, "point_of_interest", manifest, spatialReference);

        var point = Assert.IsType<ExactPointGeometryPayload>(result.Geometry);
        Assert.Equal(1.0000000000000001m, point.Position.X);
        Assert.Equal(-2.25m, point.Position.Y);
        Assert.Equal("point", result.Envelope.GeometryFamily);
    }

    [Fact]
    public void ReadFirstSlice_RiverLineStringAndMultiLineStringAreTyped()
    {
        var spatialReference = SpatialReference();
        var profile = spatialReference.PrecisionProfile!;
        var lineManifest = Manifest("centerline", "line_string");
        var lineJson = ExactGeometryEnvelopeWriter.WriteLineString(
            spatialReference.SpatialReferenceId, "XY", "world-unit", profile.ProfileId,
            new[]
            {
                new ExactGeometryPoint(1m, 2m),
                new ExactGeometryPoint(3m, 4m),
            });

        var line = Assert.IsType<ExactLineStringGeometryPayload>(
            ExactGeometryEnvelopeReader.ReadFirstSlice(lineJson, "river", lineManifest, spatialReference).Geometry);
        Assert.Equal(new ExactGeometryPoint(1m, 2m), line.Points[0]);
        Assert.Equal(new ExactGeometryPoint(3m, 4m), line.Points[1]);

        var multiManifest = Manifest("centerline", "multi_line_string");
        var multiJson = ExactGeometryEnvelopeWriter.WriteMultiLineString(
            spatialReference.SpatialReferenceId, "XY", "world-unit", profile.ProfileId,
            new IReadOnlyList<ExactGeometryPoint>[]
            {
                new[] { new ExactGeometryPoint(1m, 2m), new ExactGeometryPoint(3m, 4m) },
                new[] { new ExactGeometryPoint(5m, 6m), new ExactGeometryPoint(7m, 8m) },
            });

        var multi = Assert.IsType<ExactMultiLineStringGeometryPayload>(
            ExactGeometryEnvelopeReader.ReadFirstSlice(multiJson, "river", multiManifest, spatialReference).Geometry);
        Assert.Equal(2, multi.Lines.Count);
        Assert.Equal(new ExactGeometryPoint(7m, 8m), multi.Lines[1][1]);
    }

    [Fact]
    public void ReadFirstSlice_LandmassPolygonAndMultiPolygonAreTyped()
    {
        var spatialReference = SpatialReference();
        var profile = spatialReference.PrecisionProfile!;
        var polygonManifest = Manifest("extent", "polygon");
        var ring = new[]
        {
            new ExactGeometryPoint(0m, 0m),
            new ExactGeometryPoint(4m, 0m),
            new ExactGeometryPoint(4m, 4m),
            new ExactGeometryPoint(0m, 0m),
        };
        var polygonJson = ExactGeometryEnvelopeWriter.WritePolygon(
            spatialReference.SpatialReferenceId, "XY", "world-unit", profile.ProfileId,
            new IReadOnlyList<ExactGeometryPoint>[] { ring });

        var polygon = Assert.IsType<ExactPolygonGeometryPayload>(
            ExactGeometryEnvelopeReader.ReadFirstSlice(polygonJson, "landmass", polygonManifest, spatialReference).Geometry);
        Assert.Equal(4, polygon.Rings[0].Count);

        var multiManifest = Manifest("extent", "multi_polygon");
        var multiJson = ExactGeometryEnvelopeWriter.WriteMultiPolygon(
            spatialReference.SpatialReferenceId, "XY", "world-unit", profile.ProfileId,
            new IReadOnlyList<IReadOnlyList<ExactGeometryPoint>>[]
            {
                new IReadOnlyList<ExactGeometryPoint>[] { ring },
                new IReadOnlyList<ExactGeometryPoint>[]
                {
                    new[]
                    {
                        new ExactGeometryPoint(10m, 10m),
                        new ExactGeometryPoint(12m, 10m),
                        new ExactGeometryPoint(12m, 12m),
                        new ExactGeometryPoint(10m, 10m),
                    },
                },
            });

        var multi = Assert.IsType<ExactMultiPolygonGeometryPayload>(
            ExactGeometryEnvelopeReader.ReadFirstSlice(multiJson, "landmass", multiManifest, spatialReference).Geometry);
        Assert.Equal(2, multi.Polygons.Count);
    }

    [Fact]
    public void ReadFirstSlice_RejectsMissingPrecisionProfile()
    {
        var spatialReference = SpatialReference(includeProfile: false);
        var manifest = Manifest("location", "point");
        var json = ExactGeometryEnvelopeWriter.WritePoint(
            spatialReference.SpatialReferenceId, "XY", "world-unit",
            "test-scene:precision-v1", new ExactGeometryPoint(1m, 2m));

        Assert.Throws<CoreDomainConflictException>(() =>
            ExactGeometryEnvelopeReader.ReadFirstSlice(json, "point_of_interest", manifest, spatialReference));
    }

    [Fact]
    public void ReadFirstSlice_RejectsManifestAndEnvelopeSpatialReferenceMismatch()
    {
        var spatialReference = SpatialReference();
        var manifest = Manifest("location", "point") with { SpatialReferenceId = "other-sr" };
        var json = ExactGeometryEnvelopeWriter.WritePoint(
            spatialReference.SpatialReferenceId, "XY", "world-unit",
            spatialReference.PrecisionProfile!.ProfileId, new ExactGeometryPoint(1m, 2m));

        Assert.Throws<CoreDomainDataException>(() =>
            ExactGeometryEnvelopeReader.ReadFirstSlice(json, "point_of_interest", manifest, spatialReference));
    }

    [Fact]
    public void ReadFirstSlice_RejectsEnvelopePrecisionProfileMismatch()
    {
        var spatialReference = SpatialReference();
        var manifest = Manifest("location", "point");
        var json = ExactGeometryEnvelopeWriter.WritePoint(
            spatialReference.SpatialReferenceId, "XY", "world-unit",
            "some-other-profile", new ExactGeometryPoint(1m, 2m));

        Assert.Throws<CoreDomainDataException>(() =>
            ExactGeometryEnvelopeReader.ReadFirstSlice(json, "point_of_interest", manifest, spatialReference));
    }

    [Fact]
    public void ReadFirstSlice_RejectsWrongRequiredRoleAndUnsupportedFamily()
    {
        var spatialReference = SpatialReference();
        var manifest = Manifest("reach", "line_string");
        var json = ExactGeometryEnvelopeWriter.WriteLineString(
            spatialReference.SpatialReferenceId, "XY", "world-unit",
            spatialReference.PrecisionProfile!.ProfileId,
            new[] { new ExactGeometryPoint(1m, 2m), new ExactGeometryPoint(3m, 4m) });

        Assert.Throws<CoreDomainConflictException>(() =>
            ExactGeometryEnvelopeReader.ReadFirstSlice(json, "river", manifest, spatialReference));

        var poiManifest = Manifest("location", "multi_point");
        var multiPointJson = ExactGeometryEnvelopeWriter.WriteMultiPoint(
            spatialReference.SpatialReferenceId, "XY", "world-unit",
            spatialReference.PrecisionProfile.ProfileId,
            new[] { new ExactGeometryPoint(1m, 2m), new ExactGeometryPoint(3m, 4m) });

        Assert.Throws<CoreDomainConflictException>(() =>
            ExactGeometryEnvelopeReader.ReadFirstSlice(multiPointJson, "point_of_interest", poiManifest, spatialReference));
    }

    [Fact]
    public void ReadFirstSlice_RejectsUnsupportedEnvelopeFormatVersion()
    {
        var spatialReference = SpatialReference();
        var manifest = Manifest("location", "point");
        var json = ExactGeometryEnvelopeWriter.WritePoint(
            spatialReference.SpatialReferenceId, "XY", "world-unit",
            spatialReference.PrecisionProfile!.ProfileId, new ExactGeometryPoint(1m, 2m))
            .Replace("\\"format_version\\":1", "\\"format_version\\":2", StringComparison.Ordinal);

        Assert.Throws<CoreDomainDataException>(() =>
            ExactGeometryEnvelopeReader.ReadFirstSlice(json, "point_of_interest", manifest, spatialReference));
    }

    [Fact]
    public void ReadFirstSlice_DoesNotConflateManifestAndEnvelopeVersionDomains()
    {
        var spatialReference = SpatialReference();
        var manifest = Manifest("location", "point", schemaVersion: 2);
        var json = ExactGeometryEnvelopeWriter.WritePoint(
            spatialReference.SpatialReferenceId, "XY", "world-unit",
            spatialReference.PrecisionProfile!.ProfileId, new ExactGeometryPoint(1m, 2m));

        var result = ExactGeometryEnvelopeReader.ReadFirstSlice(
            json, "point_of_interest", manifest, spatialReference);

        Assert.Equal(1, result.Envelope.FormatVersion);
        Assert.IsType<ExactPointGeometryPayload>(result.Geometry);
    }
}
