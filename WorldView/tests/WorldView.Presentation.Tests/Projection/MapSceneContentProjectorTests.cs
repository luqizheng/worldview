using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using WorldView.Domain.Geometry;
using WorldView.Domain.Maps;
using WorldView.Application.Abstractions;
using WorldView.Presentation.Identity;
using WorldView.Presentation.Projection;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Tests.TestSupport;
using Xunit;

namespace WorldView.Presentation.Tests.Projection;

public sealed class MapSceneContentProjectorTests
{
    private static readonly Guid ProjectId = new("20212223-2425-2627-2829-2a2b2c2d2e2f");
    private static readonly Guid MapId = TestContexts.MapA;
    private static readonly Guid RevisionId = new("30313233-3435-3637-3839-3a3b3c3d3e3f");
    private static readonly Guid MapSpaceId = new("50515253-5455-5657-5859-5a5b5c5d5e5f");
    private static readonly string SpatialReferenceId = $"local-cartesian-2d-world-unit-{MapId:N}";
    private const string DefinitionFingerprint = "aabbccddeeff00112233445566778899aabbccddeeff00112233445566778899";

    private static PresentationContext Context()
        => TestContexts.Create(
            mapId: MapId,
            historicalTime: WorldView.Domain.Time.HistoricalTime.Epoch,
            sceneAssemblerVersion: PresentationAssemblerVersions.ContentProjection);

    private static MapSceneProjectionSourceSnapshot Source(
        IReadOnlyList<MapSceneProjectionMemberSnapshot>? members = null)
    {
        var mapIdentity = MapInitialStateContentIdentity.FromAuthoritativeRead(ProjectId, MapId, RevisionId);
        var spatialIdentity = SpatialReferenceDefinitionIdentity.FromValidatedDefinition(
            ProjectId, SpatialReferenceId, 1, DefinitionFingerprint);
        var spatial = new MapSceneSpatialReferenceSnapshot(
            ProjectId, SpatialReferenceId, 1, "LocalCartesian", "world-unit", "XY", 2,
            "{}", "None", null, null, "{}", "{}", "{}", DefinitionFingerprint, 0);
        return new MapSceneProjectionSourceSnapshot(
            ProjectId, MapId, MapSpaceId.ToString("D"), 0, mapIdentity, spatialIdentity,
            SpatialReferenceAdmissionBranch.BranchA,
            spatial, null, members ?? Array.Empty<MapSceneProjectionMemberSnapshot>());
    }

    private static MapSceneGeometryAssetDescriptor Descriptor(Guid componentId)
        => new(
            componentId, "location", "point", 2, SpatialReferenceId, 1,
            Guid.Parse("60616263-6465-6667-6869-6a6b6c6d6e6f"), DefinitionFingerprint,
            null, null, 100, "sha-256", "application/json", "1", "assets/unused");

    [Fact]
    public void EmptyAuthoritativeSource_ProducesCompletedScid2ContentProjection()
    {
        var context = Context();
        var source = Source();

        var result = MapSceneContentProjector.Project(
            context, source, Array.Empty<MapSceneLoadedGeometryAsset>());

        Assert.Equal(WorldView.Presentation.Results.PresentationResultStatus.Completed, result.Status);
        Assert.Equal(WorldView.Presentation.Assembly.PresentationSubsystems.ContentScene, result.SubsystemName);
        Assert.Equal(2, result.SchemaVersion);
        Assert.Empty(result.Payload!.Items);
        Assert.Equal(2, result.Payload.ContentIdentity.IdentitySchemaVersion);
        Assert.Equal(source.MapInitialStateIdentity, result.Payload.MapInitialStateIdentity);
        Assert.Equal(source.SpatialReferenceIdentity, result.Payload.SpatialReferenceIdentity);
    }

    [Fact]
    public void UnsupportedObjectTypeWithGeometryManifest_FailsClosed()
    {
        var member = new MapSceneProjectionMemberSnapshot(
            Guid.Parse("70717273-7475-7677-7879-7a7b7c7d7e7f"),
            "building", "building-semantics/v1", 1,
            new[] { Descriptor(Guid.Parse("80818283-8485-8687-8889-8a8b8c8d8e8f")) });
        var result = MapSceneContentProjector.Project(
            Context(), Source(new[] { member }), Array.Empty<MapSceneLoadedGeometryAsset>());

        Assert.Equal(WorldView.Presentation.Results.PresentationResultStatus.Failed, result.Status);
        Assert.Contains("Unsupported Object Type", result.Diagnostic, StringComparison.Ordinal);
        Assert.Null(result.Payload);
    }

    [Fact]
    public void MissingLoadedAssetForManifest_FailsWholeProjection()
    {
        var member = new MapSceneProjectionMemberSnapshot(
            Guid.Parse("70717273-7475-7677-7879-7a7b7c7d7e7f"),
            "point_of_interest", "poi-semantics/v1", 1,
            new[] { Descriptor(Guid.Parse("80818283-8485-8687-8889-8a8b8c8d8e8f")) });
        var result = MapSceneContentProjector.Project(
            Context(), Source(new[] { member }), Array.Empty<MapSceneLoadedGeometryAsset>());

        Assert.Equal(WorldView.Presentation.Results.PresentationResultStatus.Failed, result.Status);
        Assert.Contains("was not loaded", result.Diagnostic, StringComparison.Ordinal);
        Assert.Null(result.Payload);
    }

    [Fact]
    public void ClosedM1GeometrySet_ProjectsExactPointLinePolygonAndSortsBySemanticDrawOrder()
    {
        var context = Context();
        var projectId = ProjectId;
        var spatialReference = SpatialReferenceRules.Create(new SpatialReferenceDefinitionRecord
        {
            ProjectId = projectId,
            SpatialReferenceId = SpatialReferenceId,
            DefinitionVersion = 1,
            Kind = SpatialReferenceKind.LocalCartesian,
            CoordinateUnit = "world-unit",
            AxisOrder = SpatialAxisOrder.XY,
            Dimension = 2,
            ValidDomainJson = "{}",
            WrapBehavior = SpatialWrapBehavior.None,
            VerticalReferenceId = null,
            PrecisionProfile = new CoordinatePrecisionProfileRecord
            {
                ProfileId = "world-unit-decimal-v1",
                Version = 1,
                CoordinateUnit = "world-unit",
                AxisOrder = SpatialAxisOrder.XY,
                NumericRepresentation = "decimal-fixed/2",
                MaximumAbsoluteQuantizationError = 0.005m,
                RoundingMode = MidpointRounding.ToEven,
                MinimumAuthoringTolerance = 0.05m,
                SmallestMeaningfulFeatureSize = 0.1m,
            },
            DefinitionParametersJson = "{}",
            MeasurementCapabilitiesJson = "{}",
            ProvenanceJson = "{}",
            DefinitionFingerprint = string.Empty,
            CreatedAtUtcMs = 0,
        });

        var poi = CreateLoaded("point_of_interest", "location", "point", "[1.25,2.50]",
            Guid.Parse("00000000-0000-0000-0000-000000000001"),
            Guid.Parse("10000000-0000-0000-0000-000000000001"),
            Guid.Parse("20000000-0000-0000-0000-000000000001"));
        var river = CreateLoaded("river", "centerline", "line_string", "[[0.00,0.00],[1.00,2.00]]",
            Guid.Parse("00000000-0000-0000-0000-000000000002"),
            Guid.Parse("10000000-0000-0000-0000-000000000002"),
            Guid.Parse("20000000-0000-0000-0000-000000000002"));
        var landmass = CreateLoaded("landmass", "extent", "polygon",
            "[[[0.00,0.00],[0.00,3.00],[3.00,3.00],[3.00,0.00],[0.00,0.00]]]",
            Guid.Parse("00000000-0000-0000-0000-000000000003"),
            Guid.Parse("10000000-0000-0000-0000-000000000003"),
            Guid.Parse("20000000-0000-0000-0000-000000000003"));

        var members = new[]
        {
            poi.Member,
            river.Member,
            landmass.Member,
        };
        var source = CreateSource(spatialReference, members);
        var loaded = new[] { poi.Asset, river.Asset, landmass.Asset };

        var result = MapSceneContentProjector.Project(context, source, loaded);

        Assert.Equal(WorldView.Presentation.Results.PresentationResultStatus.Completed, result.Status);
        Assert.Equal(3, result.Payload!.Items.Count);
        var polygonItem = Assert.IsType<ScenePolygonItem>(result.Payload.Items[0]);
        var lineItem = Assert.IsType<SceneLineItem>(result.Payload.Items[1]);
        var pointItem = Assert.IsType<ScenePointItem>(result.Payload.Items[2]);
        Assert.Equal(new ScenePoint(1.25, 2.50), pointItem.Position);
        Assert.Single(lineItem.Parts);
        Assert.Equal(2, lineItem.Parts[0].Vertices.Count);
        Assert.Single(polygonItem.Polygons);
        Assert.Equal(4, polygonItem.Polygons[0].Rings[0].Vertices.Count); // repeated closure removed
        Assert.Equal(BuiltinNeutralSceneStyles.PoiPoint, pointItem.Style);
        Assert.Equal(BuiltinNeutralSceneStyles.RiverLine, lineItem.Style);
        Assert.Equal(BuiltinNeutralSceneStyles.LandmassPolygon, polygonItem.Style);
        Assert.Equal($"scene.item.polygon.v1/{MapId:D}/00000000-0000-0000-0000-000000000003/10000000-0000-0000-0000-000000000003", polygonItem.ItemId);
        Assert.Equal($"scene.item.line.v1/{MapId:D}/00000000-0000-0000-0000-000000000002/10000000-0000-0000-0000-000000000002", lineItem.ItemId);
        Assert.Equal($"scene.item.point.v1/{MapId:D}/00000000-0000-0000-0000-000000000001/10000000-0000-0000-0000-000000000001", pointItem.ItemId);
        Assert.All(result.Payload.Items, item => Assert.True(item.ContentFingerprint.IsValid));
    }

    private static (MapSceneProjectionMemberSnapshot Member, MapSceneLoadedGeometryAsset Asset) CreateLoaded(
        string typeKey, string role, string family, string body,
        Guid objectId, Guid componentId, Guid assetId)
    {
        var envelope = $$"""
        {
          "format_id":"worldview.geometry-json",
          "format_version":1,
          "spatial_reference_id":"{{SpatialReferenceId}}",
          "axis_order":"XY",
          "unit":"world-unit",
          "coordinate_precision_profile_id":"world-unit-decimal-v1",
          "geometry_family":"{{family}}",
          "dimension":2,
          "body":{{body}}
        }
        """;
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(envelope))).ToLowerInvariant();
        var manifest = new GeometryComponentManifest
        {
            GeometryComponentId = componentId,
            GeometryRole = role,
            GeometryFamily = family,
            Dimension = 2,
            SpatialReferenceId = SpatialReferenceId,
            GeometrySchemaVersion = 1,
            AssetId = assetId,
            ContentHash = hash,
        };
        var descriptor = new MapSceneGeometryAssetDescriptor(
            componentId, role, family, 2, SpatialReferenceId, 1, assetId, hash,
            null, null, Encoding.UTF8.GetByteCount(envelope), "sha-256", "application/json",
            "1", $"sha256/{hash[..2]}/{hash}");
        var member = new MapSceneProjectionMemberSnapshot(
            objectId, typeKey, $"test-{typeKey}-semantics/v1", 1, new[] { descriptor });
        var validated = ExactGeometryEnvelopeReader.ReadFirstSlice(envelope, typeKey, manifest, BuildDomainSpatialReference());
        return (member, new MapSceneLoadedGeometryAsset(objectId, typeKey, descriptor, validated));
    }

    private static SpatialReferenceDefinitionRecord BuildDomainSpatialReference()
        => SpatialReferenceRules.Create(new SpatialReferenceDefinitionRecord
        {
            ProjectId = ProjectId,
            SpatialReferenceId = SpatialReferenceId,
            DefinitionVersion = 1,
            Kind = SpatialReferenceKind.LocalCartesian,
            CoordinateUnit = "world-unit",
            AxisOrder = SpatialAxisOrder.XY,
            Dimension = 2,
            ValidDomainJson = "{}",
            WrapBehavior = SpatialWrapBehavior.None,
            VerticalReferenceId = null,
            PrecisionProfile = new CoordinatePrecisionProfileRecord
            {
                ProfileId = "world-unit-decimal-v1",
                Version = 1,
                CoordinateUnit = "world-unit",
                AxisOrder = SpatialAxisOrder.XY,
                NumericRepresentation = "decimal-fixed/2",
                MaximumAbsoluteQuantizationError = 0.05m,
                RoundingMode = MidpointRounding.ToEven,
                MinimumAuthoringTolerance = 0.5m,
                SmallestMeaningfulFeatureSize = 1m,
            },
            DefinitionParametersJson = "{}",
            MeasurementCapabilitiesJson = "{}",
            ProvenanceJson = "{}",
            DefinitionFingerprint = string.Empty,
            CreatedAtUtcMs = 0,
        });

    private static MapSceneProjectionSourceSnapshot CreateSource(
        SpatialReferenceDefinitionRecord definition,
        IReadOnlyList<MapSceneProjectionMemberSnapshot> members)
    {
        var profile = definition.PrecisionProfile!;
        var profileSnapshot = new MapScenePrecisionProfileSnapshot(
            profile.ProfileId, profile.Version, profile.CoordinateUnit, profile.AxisOrder.ToString(),
            profile.NumericRepresentation, profile.MaximumAbsoluteQuantizationError,
            profile.RoundingMode.ToString(), profile.MinimumAuthoringTolerance,
            profile.SmallestMeaningfulFeatureSize);
        var snapshot = new MapSceneSpatialReferenceSnapshot(
            definition.ProjectId, definition.SpatialReferenceId, definition.DefinitionVersion,
            definition.Kind.ToString(), definition.CoordinateUnit, definition.AxisOrder.ToString(),
            definition.Dimension, definition.ValidDomainJson, definition.WrapBehavior.ToString(),
            definition.VerticalReferenceId, profileSnapshot, definition.DefinitionParametersJson,
            definition.MeasurementCapabilitiesJson, definition.ProvenanceJson,
            definition.DefinitionFingerprint, definition.CreatedAtUtcMs);
        return new MapSceneProjectionSourceSnapshot(
            ProjectId, MapId, MapSpaceId.ToString("D"), 0,
            MapInitialStateContentIdentity.FromAuthoritativeRead(ProjectId, MapId, RevisionId),
            SpatialReferenceDefinitionIdentity.FromValidatedDefinition(
                ProjectId, definition.SpatialReferenceId, definition.DefinitionVersion, definition.DefinitionFingerprint),
            SpatialReferenceAdmissionBranch.BranchB,
            snapshot, null, members);
    }


    [Fact]
    public void MultiLineAndMultiPolygonAssets_PreserveCanonicalPartAndPolygonOrder()
    {
        var multiLine = CreateLoaded("river", "centerline", "multi_line_string",
            "[[[0.00,0.00],[1.00,1.00]],[[2.00,2.00],[3.00,3.00]]]",
            Guid.Parse("00000000-0000-0000-0000-000000000011"),
            Guid.Parse("10000000-0000-0000-0000-000000000011"),
            Guid.Parse("20000000-0000-0000-0000-000000000011"));
        var multiPolygon = CreateLoaded("landmass", "extent", "multi_polygon",
            "[[[[0.00,0.00],[0.00,1.00],[1.00,1.00],[0.00,0.00]]],[[[2.00,2.00],[2.00,3.00],[3.00,3.00],[2.00,2.00]]]]",
            Guid.Parse("00000000-0000-0000-0000-000000000012"),
            Guid.Parse("10000000-0000-0000-0000-000000000012"),
            Guid.Parse("20000000-0000-0000-0000-000000000012"));
        var source = CreateSource(BuildDomainSpatialReference(), new[] { multiLine.Member, multiPolygon.Member });

        var result = MapSceneContentProjector.Project(
            Context(), source, new[] { multiLine.Asset, multiPolygon.Asset });

        Assert.Equal(WorldView.Presentation.Results.PresentationResultStatus.Completed, result.Status);
        Assert.Equal(2, result.Payload!.Items.Count);
        var polygonItem = Assert.IsType<ScenePolygonItem>(result.Payload.Items[0]);
        var lineItem = Assert.IsType<SceneLineItem>(result.Payload.Items[1]);
        Assert.Equal(2, polygonItem.Polygons.Count);
        Assert.Equal(3, polygonItem.Polygons[0].Rings[0].Vertices.Count);
        Assert.Equal(3, polygonItem.Polygons[1].Rings[0].Vertices.Count);
        Assert.Equal(2, lineItem.Parts.Count);
        Assert.Equal(new ScenePoint(0, 0), lineItem.Parts[0].Vertices[0]);
        Assert.Equal(new ScenePoint(2, 2), lineItem.Parts[1].Vertices[0]);
    }

}
