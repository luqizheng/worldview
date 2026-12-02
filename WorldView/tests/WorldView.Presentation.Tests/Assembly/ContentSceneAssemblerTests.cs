using System;
using System.Collections.Generic;
using WorldView.Application.Abstractions;
using WorldView.Domain.Time;
using WorldView.Presentation.Assembly;
using WorldView.Presentation.Identity;
using WorldView.Presentation.Projection;
using WorldView.Presentation.Results;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Tests.TestSupport;
using Xunit;

namespace WorldView.Presentation.Tests.Assembly;

public sealed class ContentSceneAssemblerTests
{
    private static readonly Guid ProjectId = new("20212223-2425-2627-2829-2a2b2c2d2e2f");
    private static readonly Guid RevisionId = new("30313233-3435-3637-3839-3a3b3c3d3e3f");
    private const string SpatialReferenceId = "test.spatial-reference/v2";
    private const string DefinitionFingerprint = "aabbccddeeff00112233445566778899aabbccddeeff00112233445566778899";

    private static PresentationContext Context(Guid? mapId = null, long generation = 1, HistoricalTime? historicalTime = null)
        => TestContexts.Create(
            mapId: mapId,
            historicalTime: historicalTime ?? HistoricalTime.Epoch,
            viewportGeneration: generation,
            sceneAssemblerVersion: PresentationAssemblerVersions.ContentProjection);

    private static MapInitialStateContentIdentity MapIdentity(Guid mapId)
        => MapInitialStateContentIdentity.FromAuthoritativeRead(ProjectId, mapId, RevisionId);

    private static SpatialReferenceDefinitionIdentity SpatialIdentity()
        => SpatialReferenceDefinitionIdentity.FromValidatedDefinition(
            ProjectId, SpatialReferenceId, 2, DefinitionFingerprint);

    private static PresentationResult<BlankSceneContent> Background(PresentationContext context)
        => PresentationResult<BlankSceneContent>.Completed(
            context.Fingerprint,
            PresentationSubsystems.BlankScene,
            PresentationResultSchemas.BlankScene,
            new BlankSceneContent(new BlankBackgroundItem(
                SceneItemIds.BlankBackground, NeutralBackgroundTokens.BuiltinNeutralV1)));

    private static SceneItemSource Source(Guid mapId, Guid objectId, Guid componentId, string typeKey, Guid? revisionId = null)
        => new(mapId, objectId, componentId, revisionId ?? RevisionId, typeKey);

    private static ScenePointItem Point(Guid mapId, Guid objectId, Guid componentId, Guid? revisionId = null)
        => new(Source(mapId, objectId, componentId, "point_of_interest", revisionId),
            new ScenePoint(4, 8), BuiltinNeutralSceneStyles.PoiPoint);

    private static SceneLineItem Line(Guid mapId, Guid objectId, Guid componentId, Guid? revisionId = null)
        => new(Source(mapId, objectId, componentId, "river", revisionId),
            new[] { new ScenePolyline(new[] { new ScenePoint(0, 0), new ScenePoint(1, 2) }) },
            BuiltinNeutralSceneStyles.RiverLine);

    private static ScenePolygonItem Polygon(Guid mapId, Guid objectId, Guid componentId, Guid? revisionId = null)
        => new(Source(mapId, objectId, componentId, "landmass", revisionId),
            new[]
            {
                new ScenePolygonRings(new[]
                {
                    new SceneRing(new[] { new ScenePoint(0, 0), new ScenePoint(0, 2), new ScenePoint(2, 2) }),
                }),
            },
            BuiltinNeutralSceneStyles.LandmassPolygon);

    private static PresentationResult<ContentSceneProjection> Content(
        PresentationContext context,
        MapInitialStateContentIdentity mapIdentity,
        SpatialReferenceDefinitionIdentity spatialIdentity,
        IReadOnlyList<SceneItem> items,
        PresentationContext? identityContext = null)
    {
        var identity = SceneContentIdentity.Compute(
            identityContext ?? context, mapIdentity, spatialIdentity);
        var payload = new ContentSceneProjection(identity, mapIdentity, spatialIdentity, items);
        return PresentationResult<ContentSceneProjection>.Completed(
            context.Fingerprint, PresentationSubsystems.ContentScene, PresentationResultSchemas.ContentScene, payload);
    }

    [Fact]
    public void MatchingInputs_AssembleBackgroundAndOrderedContentLayerWithScid2()
    {
        var context = Context();
        var mapIdentity = MapIdentity(context.MapId);
        var spatialIdentity = SpatialIdentity();
        var items = new SceneItem[]
        {
            Polygon(context.MapId, Guid.Parse("00000000-0000-0000-0000-000000000001"), Guid.Parse("10000000-0000-0000-0000-000000000001")),
            Line(context.MapId, Guid.Parse("00000000-0000-0000-0000-000000000002"), Guid.Parse("10000000-0000-0000-0000-000000000002")),
            Point(context.MapId, Guid.Parse("00000000-0000-0000-0000-000000000003"), Guid.Parse("10000000-0000-0000-0000-000000000003")),
        };

        var result = new SceneAssembler().AssembleContent(
            context, Background(context), Content(context, mapIdentity, spatialIdentity, items),
            mapIdentity, spatialIdentity, candidateSnapshotVersion: 1);

        Assert.True(result.Success, result.Diagnostic);
        var snapshot = Assert.IsType<SceneSnapshot>(result.Snapshot);
        Assert.Equal(2, snapshot.Layers.Count);
        Assert.Equal(SceneLayerIds.Background, snapshot.Layers[0].LayerId);
        Assert.Equal(0, snapshot.Layers[0].Order);
        Assert.Equal(SceneLayerIds.MapGeometry, snapshot.Layers[1].LayerId);
        Assert.Equal(1, snapshot.Layers[1].Order);
        Assert.Equal(3, snapshot.Layers[1].Items.Count);
        Assert.Equal(2, snapshot.ContentIdentity.IdentitySchemaVersion);
        Assert.Equal(SceneContentIdentity.Compute(context, mapIdentity, spatialIdentity), snapshot.ContentIdentity);
        Assert.Equal(mapIdentity, snapshot.MapInitialStateIdentity);
        Assert.Equal(spatialIdentity, snapshot.SpatialReferenceIdentity);
        Assert.True(snapshot.GeometryBounds.HasContent);
        Assert.True(snapshot.RenderBounds.HasContent);
        Assert.Equal(1, snapshot.Diagnostics.PointItemCount);
        Assert.Equal(1, snapshot.Diagnostics.LineItemCount);
        Assert.Equal(1, snapshot.Diagnostics.PolygonItemCount);
    }

    [Fact]
    public void ZeroItemContent_IsValidScid2SnapshotAndIsNotBlankScid1()
    {
        var context = Context();
        var mapIdentity = MapIdentity(context.MapId);
        var spatialIdentity = SpatialIdentity();

        var result = new SceneAssembler().AssembleContent(
            context, Background(context), Content(context, mapIdentity, spatialIdentity, Array.Empty<SceneItem>()),
            mapIdentity, spatialIdentity, candidateSnapshotVersion: 1);

        Assert.True(result.Success, result.Diagnostic);
        var snapshot = Assert.IsType<SceneSnapshot>(result.Snapshot);
        Assert.Equal(2, snapshot.Layers.Count);
        Assert.Empty(snapshot.Layers[1].Items);
        Assert.True(snapshot.GeometryBounds.IsEmpty);
        Assert.True(snapshot.RenderBounds.IsEmpty);
        Assert.Equal(2, snapshot.ContentIdentity.IdentitySchemaVersion);
    }

    [Fact]
    public void DifferentMapInitialStateIdentity_IsRejected()
    {
        var context = Context();
        var expected = MapIdentity(context.MapId);
        var stale = MapInitialStateContentIdentity.FromAuthoritativeRead(ProjectId, context.MapId,
            Guid.Parse("40414243-4445-4647-4849-4a4b4c4d4e4f"));
        var spatial = SpatialIdentity();

        var result = new SceneAssembler().AssembleContent(
            context, Background(context), Content(context, stale, spatial, Array.Empty<SceneItem>()),
            expected, spatial, 1);

        Assert.False(result.Success);
        Assert.Equal("content_source_identity_mismatch", result.RejectionStage);
        Assert.Null(result.Snapshot);
    }

    [Fact]
    public void ViewportGenerationOnlyChange_DoesNotChangeScid2OrInvalidateContent()
    {
        var context = Context();
        var mapIdentity = MapIdentity(context.MapId);
        var spatial = SpatialIdentity();
        var otherContext = Context(generation: 2);
        Assert.NotEqual(context.Fingerprint, otherContext.Fingerprint);

        var result = new SceneAssembler().AssembleContent(
            context, Background(context),
            Content(context, mapIdentity, spatial, Array.Empty<SceneItem>(), identityContext: otherContext),
            mapIdentity, spatial, 1);

        Assert.True(result.Success, result.Diagnostic);
        Assert.Equal(SceneContentIdentity.Compute(context, mapIdentity, spatial), result.Snapshot!.ContentIdentity);
    }

    [Fact]
    public void ItemWithWrongRevisionProvenance_IsRejectedAsWholeCandidate()
    {
        var context = Context();
        var mapIdentity = MapIdentity(context.MapId);
        var spatial = SpatialIdentity();
        var wrongRevision = Guid.Parse("40414243-4445-4647-4849-4a4b4c4d4e4f");
        var items = new SceneItem[]
        {
            Point(context.MapId, Guid.NewGuid(), Guid.NewGuid(), wrongRevision),
        };

        var result = new SceneAssembler().AssembleContent(
            context, Background(context), Content(context, mapIdentity, spatial, items),
            mapIdentity, spatial, 1);

        Assert.False(result.Success);
        Assert.Equal("content_item_provenance_mismatch", result.RejectionStage);
        Assert.Null(result.Snapshot);
    }

    [Fact]
    public void NonDeterministicLayerItemOrder_IsRejected()
    {
        var context = Context();
        var mapIdentity = MapIdentity(context.MapId);
        var spatial = SpatialIdentity();
        var items = new SceneItem[]
        {
            Point(context.MapId, Guid.NewGuid(), Guid.NewGuid()),
            Polygon(context.MapId, Guid.NewGuid(), Guid.NewGuid()),
        };

        var result = new SceneAssembler().AssembleContent(
            context, Background(context), Content(context, mapIdentity, spatial, items),
            mapIdentity, spatial, 1);

        Assert.False(result.Success);
        Assert.Equal("content_item_order_invalid", result.RejectionStage);
    }

    [Fact]
    public void WrongContentResultSchema_IsRejected()
    {
        var context = Context();
        var mapIdentity = MapIdentity(context.MapId);
        var spatial = SpatialIdentity();
        var payload = new ContentSceneProjection(
            SceneContentIdentity.Compute(context, mapIdentity, spatial),
            mapIdentity, spatial, Array.Empty<SceneItem>());
        var wrongSchema = PresentationResult<ContentSceneProjection>.Completed(
            context.Fingerprint, PresentationSubsystems.ContentScene, 1, payload);

        var result = new SceneAssembler().AssembleContent(
            context, Background(context), wrongSchema, mapIdentity, spatial, 1);

        Assert.False(result.Success);
        Assert.Equal("content_schema_unsupported", result.RejectionStage);
    }

    [Fact]
    public void NonEpochHistoricalTime_IsUnsupportedEvenWhenResultEnvelopeMatches()
    {
        var context = Context(historicalTime: new HistoricalTime(1200, 43200));
        var mapIdentity = MapIdentity(context.MapId);
        var spatial = SpatialIdentity();

        var result = new SceneAssembler().AssembleContent(
            context, Background(context), Content(context, mapIdentity, spatial, Array.Empty<SceneItem>()),
            mapIdentity, spatial, 1);

        Assert.False(result.Success);
        Assert.Equal("historical_time_unsupported", result.RejectionStage);
    }


    [Fact]
    public void ExplicitOptionalLayers_AreAppendedAfterContentInDeclaredOrder()
    {
        var context = Context();
        var mapIdentity = MapIdentity(context.MapId);
        var spatial = SpatialIdentity();
        var optional = PresentationResult<SceneLayerDescriptor>.Completed(
            context.Fingerprint, "scene.optional", PresentationResultSchemas.SceneLayerDescriptor,
            new SceneLayerDescriptor("scene.layer.optional.v1", Array.Empty<SceneItem>()));

        var result = new SceneAssembler().AssembleContent(
            context, Background(context), Content(context, mapIdentity, spatial, Array.Empty<SceneItem>()),
            mapIdentity, spatial, 1, new[] { optional });

        Assert.True(result.Success, result.Diagnostic);
        Assert.Equal(3, result.Snapshot!.Layers.Count);
        Assert.Equal(SceneLayerIds.Background, result.Snapshot.Layers[0].LayerId);
        Assert.Equal(SceneLayerIds.MapGeometry, result.Snapshot.Layers[1].LayerId);
        Assert.Equal("scene.layer.optional.v1", result.Snapshot.Layers[2].LayerId);
        Assert.Equal(2, result.Snapshot.Layers[2].Order);
    }


    [Fact]
    public void OptionalLayerCannotDuplicateReservedContentLayerIdentity()
    {
        var context = Context();
        var mapIdentity = MapIdentity(context.MapId);
        var spatial = SpatialIdentity();
        var optional = PresentationResult<SceneLayerDescriptor>.Completed(
            context.Fingerprint, "scene.optional", PresentationResultSchemas.SceneLayerDescriptor,
            new SceneLayerDescriptor(SceneLayerIds.MapGeometry, Array.Empty<SceneItem>()));

        var result = new SceneAssembler().AssembleContent(
            context, Background(context), Content(context, mapIdentity, spatial, Array.Empty<SceneItem>()),
            mapIdentity, spatial, 1, new[] { optional });

        Assert.False(result.Success);
        Assert.Equal("duplicate_layer_id", result.RejectionStage);
    }

}
