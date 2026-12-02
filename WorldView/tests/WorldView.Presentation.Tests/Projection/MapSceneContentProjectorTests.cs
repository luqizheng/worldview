using System;
using System.Collections.Generic;
using WorldView.Application.Abstractions;
using WorldView.Presentation.Identity;
using WorldView.Presentation.Projection;
using WorldView.Presentation.Tests.TestSupport;
using Xunit;

namespace WorldView.Presentation.Tests.Projection;

public sealed class MapSceneContentProjectorTests
{
    private static readonly Guid ProjectId = new("20212223-2425-2627-2829-2a2b2c2d2e2f");
    private static readonly Guid MapId = TestContexts.MapA;
    private static readonly Guid RevisionId = new("30313233-3435-3637-3839-3a3b3c3d3e3f");
    private static readonly Guid MapSpaceId = new("50515253-5455-5657-5859-5a5b5c5d5e5f");
    private const string SpatialReferenceId = "local-cartesian-2d-world-unit-test";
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
        Assert.Contains("Loaded geometry count", result.Diagnostic, StringComparison.Ordinal);
        Assert.Null(result.Payload);
    }
}
