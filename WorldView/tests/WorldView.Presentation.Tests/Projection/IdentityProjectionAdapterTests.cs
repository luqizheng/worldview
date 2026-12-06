using System;
using System.Collections.Generic;
using System.Globalization;
using WorldView.Application.Abstractions;
using WorldView.Domain.Maps;
using WorldView.Presentation.Projection;
using WorldView.Presentation.Scene;
using Xunit;

namespace WorldView.Presentation.Tests.Projection;

public sealed class IdentityProjectionAdapterTests
{
    private static readonly Guid ProjectId = new("20212223-2425-2627-2829-2a2b2c2d2e2f");
    private static readonly Guid MapId = new("10111213-1415-1617-1819-1a1b1c1d1e1f");
    private static readonly Guid RevisionId = new("30313233-3435-3637-3839-3a3b3c3d3e3f");
    private static readonly string SpatialReferenceId = $"adopted-profile-{MapId:N}-v2-0123456789abcdef";
    private const string Fingerprint = "aabbccddeeff00112233445566778899aabbccddeeff00112233445566778899";

    private static MapSceneProjectionSourceSnapshot Source(
        string kind = "LocalCartesian",
        string axisOrder = "XY",
        string unit = "world-unit",
        int dimension = 2,
        string wrap = "None",
        string? verticalReferenceId = null,
        string profileAxis = "XY",
        string profileUnit = "world-unit")
    {
        var mapIdentity = MapInitialStateContentIdentity.FromAuthoritativeRead(ProjectId, MapId, RevisionId);
        var spatialIdentity = SpatialReferenceDefinitionIdentity.FromValidatedDefinition(
            ProjectId, SpatialReferenceId, 2, Fingerprint);
        var profile = new MapScenePrecisionProfileSnapshot(
             $"profile-{MapId:N}-v2", 2, profileUnit, profileAxis, "decimal-fixed/6",
            0.000001m, "ToEven", 0.000001m, 0.001m);
        var spatial = new MapSceneSpatialReferenceSnapshot(
            ProjectId, SpatialReferenceId, 2, kind, unit, axisOrder, dimension,
            "{}", wrap, verticalReferenceId, profile,
            "{\"origin\":\"map-local\"}", "{}", "{}", Fingerprint, 0);
        return new MapSceneProjectionSourceSnapshot(
            ProjectId, MapId, "40414243-4445-4647-4849-4a4b4c4d4e4f", 0, mapIdentity, spatialIdentity,
            SpatialReferenceAdmissionBranch.BranchB,
            spatial, null, Array.Empty<MapSceneProjectionMemberSnapshot>());
    }

    [Fact]
    public void Forward_UsesTheSingleAdmittedIdentityMappingAndPreservesBinary64()
    {
        var source = Source();
        var coordinate = new DomainCoordinate(1234567890123.125m, -0.000000125m, SpatialReferenceId);

        var result = IdentityProjectionAdapter.Forward(source, coordinate);

        Assert.True(result.IsValid, result.Failure);
        Assert.Equal("world-unit", result.Unit);
        Assert.Equal(double.Parse("1234567890123.125", CultureInfo.InvariantCulture), result.MapCoordinate!.Value.X);
        Assert.Equal(double.Parse("-0.000000125", CultureInfo.InvariantCulture), result.MapCoordinate!.Value.Y);
        Assert.Null(result.DomainCoordinate);
    }

    [Fact]
    public void Inverse_UsesInvariantRoundTripDecimalText()
    {
        var source = Source();

        var result = IdentityProjectionAdapter.Inverse(source, new ScenePoint(123.125, -456.5));

        Assert.True(result.IsValid, result.Failure);
        Assert.Equal(123.125m, result.DomainCoordinate!.Value.X);
        Assert.Equal(-456.5m, result.DomainCoordinate!.Value.Y);
        Assert.Equal(SpatialReferenceId, result.DomainCoordinate!.Value.SpatialReferenceId);
        Assert.Null(result.MapCoordinate);
    }


    [Fact]
    public void ForwardAndInverse_PreserveEveryFiniteBinary64RoundTripValue()
    {
        var source = Source();
        var original = new ScenePoint(1234567890123.125, -0.00000000000012345678);

        var inverse = IdentityProjectionAdapter.Inverse(source, original);
        Assert.True(inverse.IsValid, inverse.Failure);

        var forward = IdentityProjectionAdapter.Forward(source, inverse.DomainCoordinate!.Value);
        Assert.True(forward.IsValid, forward.Failure);
        Assert.Equal(BitConverter.DoubleToInt64Bits(original.X),
            BitConverter.DoubleToInt64Bits(forward.MapCoordinate!.Value.X));
        Assert.Equal(BitConverter.DoubleToInt64Bits(original.Y),
            BitConverter.DoubleToInt64Bits(forward.MapCoordinate!.Value.Y));
    }

    [Fact]
    public void Forward_RejectsCoordinateFromDifferentSpatialReference()
    {
        var result = IdentityProjectionAdapter.Forward(Source(),
            new DomainCoordinate(1m, 2m, "different-spatial-reference"));

        Assert.False(result.IsValid);
        Assert.Null(result.MapCoordinate);
        Assert.Contains("does not match", result.Failure, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Geographic", "XY", "world-unit", 2, "None", null, "XY", "world-unit")]
    [InlineData("LocalCartesian", "YX", "world-unit", 2, "None", null, "XY", "world-unit")]
    [InlineData("LocalCartesian", "XY", "metre", 2, "None", null, "XY", "world-unit")]
    [InlineData("LocalCartesian", "XY", "world-unit", 3, "None", null, "XY", "world-unit")]
    [InlineData("LocalCartesian", "XY", "world-unit", 2, "Longitude", null, "XY", "world-unit")]
    [InlineData("LocalCartesian", "XY", "world-unit", 2, "None", "vertical-datum", "XY", "world-unit")]
    [InlineData("LocalCartesian", "XY", "world-unit", 2, "None", null, "YX", "world-unit")]
    [InlineData("LocalCartesian", "XY", "world-unit", 2, "None", null, "XY", "metre")]
    public void Forward_FailsClosedForUnsupportedCoordinateFrames(
        string kind, string axis, string unit, int dimension, string wrap,
        string? verticalReferenceId, string profileAxis, string profileUnit)
    {
        var source = Source(kind, axis, unit, dimension, wrap, verticalReferenceId, profileAxis, profileUnit);

        var result = IdentityProjectionAdapter.Forward(source, new DomainCoordinate(1m, 2m, SpatialReferenceId));

        Assert.False(result.IsValid);
        Assert.Null(result.MapCoordinate);
        Assert.NotNull(result.Failure);
    }

    [Fact]
    public void Inverse_RejectsNonFiniteMapCoordinates()
    {
        var result = IdentityProjectionAdapter.Inverse(Source(), new ScenePoint(double.NaN, 0));

        Assert.False(result.IsValid);
        Assert.Null(result.DomainCoordinate);
        Assert.Contains("finite", result.Failure, StringComparison.Ordinal);
    }

    [Fact]
    public void Inverse_RejectsBinary64OutsideDomainDecimalRange()
    {
        var result = IdentityProjectionAdapter.Inverse(Source(), new ScenePoint(double.MaxValue, 0));

        Assert.False(result.IsValid);
        Assert.Null(result.DomainCoordinate);
        Assert.Contains("Decimal", result.Failure, StringComparison.Ordinal);
    }
    [Fact]
    public void Inverse_RejectsBinary64ValuesThatWouldBeRoundedByDomainDecimal()
    {
        var source = Source();
        var coordinate = new ScenePoint(1.0000000000000001e-28, -1.0000000000000001e-28);

        var result = IdentityProjectionAdapter.Inverse(source, coordinate);

        Assert.False(result.IsValid);
        Assert.Null(result.DomainCoordinate);
        Assert.Contains("precision loss", result.Failure, StringComparison.Ordinal);
    }

    [Fact]
    public void Inverse_AcceptsExactlyRepresentableMinimumDecimalScale()
    {
        var source = Source();
        var coordinate = new ScenePoint(1e-28, -1e-28);

        var result = IdentityProjectionAdapter.Inverse(source, coordinate);

        Assert.True(result.IsValid, result.Failure);
        Assert.Equal(1e-28m, result.DomainCoordinate!.Value.X);
        Assert.Equal(-1e-28m, result.DomainCoordinate!.Value.Y);
        var forward = IdentityProjectionAdapter.Forward(source, result.DomainCoordinate.Value);
        Assert.True(forward.IsValid, forward.Failure);
        Assert.Equal(BitConverter.DoubleToInt64Bits(coordinate.X),
            BitConverter.DoubleToInt64Bits(forward.MapCoordinate!.Value.X));
        Assert.Equal(BitConverter.DoubleToInt64Bits(coordinate.Y),
            BitConverter.DoubleToInt64Bits(forward.MapCoordinate!.Value.Y));
    }

}
