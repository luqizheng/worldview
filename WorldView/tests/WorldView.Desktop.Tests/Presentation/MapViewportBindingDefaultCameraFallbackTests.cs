using System;
using System.Threading.Tasks;
using WorldView.Application.Abstractions;
using WorldView.Application.Sessions;
using WorldView.Desktop.Rendering;
using WorldView.Domain.Time;
using WorldView.Presentation.Assembly;
using WorldView.Presentation.Identity;
using WorldView.Presentation.Publication;
using WorldView.Presentation.Projection;
using WorldView.Presentation.Results;
using WorldView.Presentation.Scene;
using Xunit;

namespace WorldView.Desktop.Tests.Presentation;

/// <summary>
/// Regression coverage for the three-level default-camera source/fallback contract.
/// These tests intentionally publish SCID/2 snapshots so both source identities are
/// present and the empty-bounds case exercises the final fallback with a real snapshot.
/// </summary>
public sealed class MapViewportBindingDefaultCameraFallbackTests
{
    private static readonly Guid ProjectId = Guid.Parse("a1d0c9a0-1f5b-4b6e-9d6e-2b2c3d4e5f60");

    private static MapInitialStateContentIdentity InitialState(Guid mapId, Guid revisionId)
        => MapInitialStateContentIdentity.FromAuthoritativeRead(ProjectId, mapId, revisionId);

    private static SpatialReferenceDefinitionIdentity SpatialReference(char fingerprint)
        => SpatialReferenceDefinitionIdentity.FromValidatedDefinition(
            ProjectId, "local-cartesian", 1, new string(fingerprint, 64));

    private static ViewportPresentationRuntime CreateContentRuntime(
        MapInitialStateContentIdentity mapInitialState,
        SpatialReferenceDefinitionIdentity spatialReference,
        bool includePoint)
        => ViewportPresentationRuntime.Create(contentPreparationFactory: request =>
        {
            var identity = SceneContentIdentity.Compute(request.Context, mapInitialState, spatialReference);
            SceneItem[] items = includePoint
                ? new SceneItem[]
                {
                    new ScenePointItem(
                        new SceneItemSource(
                            request.Context.MapId,
                            Guid.NewGuid(),
                            Guid.NewGuid(),
                            mapInitialState.RevisionId,
                            "point_of_interest"),
                        new ScenePoint(100, 200),
                        BuiltinNeutralSceneStyles.PoiPoint)
                }
                : Array.Empty<SceneItem>();

            var content = new ContentSceneProjection(identity, mapInitialState, spatialReference, items);
            var background = PresentationResult<BlankSceneContent>.Completed(
                request.Fingerprint,
                PresentationSubsystems.BlankScene,
                PresentationResultSchemas.BlankScene,
                new BlankSceneContent(new BlankBackgroundItem(
                    SceneItemIds.BlankBackground,
                    NeutralBackgroundTokens.BuiltinNeutralV1)));
            var contentResult = PresentationResult<ContentSceneProjection>.Completed(
                request.Fingerprint,
                PresentationSubsystems.ContentScene,
                PresentationResultSchemas.ContentScene,
                content);
            return new ContentScenePreparationPlan(
                request.Context,
                mapInitialState,
                spatialReference,
                _ => Task.FromResult(new ContentScenePreparationOutput(background, contentResult)));
        });

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Binding_DeclaredExtentWithEitherMismatchedSnapshotIdentity_FitsSnapshotRenderBounds(
        bool mismatchMapInitialState,
        bool mismatchSpatialReference)
    {
        var mapId = Guid.NewGuid();
        var viewState = new WorkspaceViewState();
        var publishedInitialState = InitialState(mapId, Guid.NewGuid());
        var publishedSpatialReference = SpatialReference('b');
        var staleInitialState = mismatchMapInitialState
            ? InitialState(mapId, Guid.NewGuid())
            : publishedInitialState;
        var staleSpatialReference = mismatchSpatialReference
            ? SpatialReference('c')
            : publishedSpatialReference;
        var runtime = CreateContentRuntime(publishedInitialState, publishedSpatialReference, includePoint: true);
        var binding = new MapViewportBinding(viewState, runtime: runtime);

        try
        {
            binding.OnViewportChanged(800, 600, 1);
            binding.SetDeclaredMapExtent(
                new MapSceneExtentSnapshot(10_000m, 10_000m, 20_000m, 20_000m),
                staleInitialState,
                staleSpatialReference);

            var outcome = await binding.RequestSceneAsync(new ValidatedWorkspaceContext
            {
                MapId = mapId,
                BranchId = null,
                RootHistoryId = Guid.NewGuid(),
                HistoricalTime = HistoricalTime.Epoch
            }, TestContext.Current.CancellationToken);

            Assert.Equal(PresentationRequestState.Published, outcome.Outcome.State);
            var frame = binding.CaptureFrame();

            Assert.NotNull(frame.Snapshot);
            Assert.Equal(mismatchMapInitialState, !publishedInitialState.Equals(staleInitialState));
            Assert.Equal(mismatchSpatialReference, !publishedSpatialReference.Equals(staleSpatialReference));
            Assert.True(frame.Snapshot!.RenderBounds.HasContent);
            Assert.Equal(100, viewState.CameraX, 8);
            Assert.Equal(200, viewState.CameraY, 8);
            Assert.True(viewState.Zoom > 0);
            Assert.True(viewState.CameraX < 1_000);
            Assert.True(viewState.CameraY < 1_000);
        }
        finally
        {
            await binding.RequestClose();
        }
    }

    [Fact]
    public async Task Binding_MismatchedExtentAndEmptyRenderBounds_UsesNeutralDefaultCamera()
    {
        var mapId = Guid.NewGuid();
        var viewState = new WorkspaceViewState();
        var publishedInitialState = InitialState(mapId, Guid.NewGuid());
        var publishedSpatialReference = SpatialReference('d');
        var staleInitialState = InitialState(mapId, Guid.NewGuid());
        var staleSpatialReference = SpatialReference('e');
        var runtime = CreateContentRuntime(publishedInitialState, publishedSpatialReference, includePoint: false);
        var binding = new MapViewportBinding(viewState, runtime: runtime);

        try
        {
            binding.OnViewportChanged(800, 600, 1);
            binding.SetDeclaredMapExtent(
                new MapSceneExtentSnapshot(10_000m, 10_000m, 20_000m, 20_000m),
                staleInitialState,
                staleSpatialReference);

            var outcome = await binding.RequestSceneAsync(new ValidatedWorkspaceContext
            {
                MapId = mapId,
                BranchId = null,
                RootHistoryId = Guid.NewGuid(),
                HistoricalTime = HistoricalTime.Epoch
            }, TestContext.Current.CancellationToken);

            Assert.Equal(PresentationRequestState.Published, outcome.Outcome.State);
            var frame = binding.CaptureFrame();
            var expected = ViewportCamera.Default;

            Assert.NotNull(frame.Snapshot);
            Assert.NotEqual(publishedInitialState, staleInitialState);
            Assert.NotEqual(publishedSpatialReference, staleSpatialReference);
            Assert.False(frame.Snapshot!.RenderBounds.HasContent);
            Assert.Equal(expected.CenterX, viewState.CameraX);
            Assert.Equal(expected.CenterY, viewState.CameraY);
            Assert.Equal(expected.Zoom, viewState.Zoom);
        }
        finally
        {
            await binding.RequestClose();
        }
    }

    [Fact]
    public async Task Binding_FormalMapFit_UsesMatchingDeclaredExtentAfterManualCameraChange()
    {
        var mapId = Guid.NewGuid();
        var viewState = new WorkspaceViewState();
        var publishedInitialState = InitialState(mapId, Guid.NewGuid());
        var publishedSpatialReference = SpatialReference('f');
        var runtime = CreateContentRuntime(publishedInitialState, publishedSpatialReference, includePoint: true);
        var binding = new MapViewportBinding(viewState, runtime: runtime);

        try
        {
            binding.OnViewportChanged(800, 600, 1);
            var outcome = await binding.RequestSceneAsync(new ValidatedWorkspaceContext
            {
                MapId = mapId,
                BranchId = null,
                RootHistoryId = Guid.NewGuid(),
                HistoricalTime = HistoricalTime.Epoch
            }, TestContext.Current.CancellationToken);
            Assert.Equal(PresentationRequestState.Published, outcome.Outcome.State);

            binding.SetDeclaredMapExtent(
                new MapSceneExtentSnapshot(-100m, -50m, 100m, 50m),
                publishedInitialState,
                publishedSpatialReference);
            binding.SetCamera(new ViewportCamera(40, 30, 0.5));

            Assert.True(binding.TryFitFormalMap());
            Assert.Equal(0, binding.Camera.CenterX, 8);
            Assert.Equal(0, binding.Camera.CenterY, 8);
            Assert.Equal((800d - 72d) / 200d, binding.Camera.Zoom, 8);
            Assert.Equal(3.64d, binding.Camera.Zoom, 8);
        }
        finally
        {
            await binding.RequestClose();
        }
    }

    [Fact]
    public async Task Binding_FormalMapFit_WithStaleDeclaredExtent_FallsBackToPublishedRenderBounds()
    {
        var mapId = Guid.NewGuid();
        var viewState = new WorkspaceViewState();
        var publishedInitialState = InitialState(mapId, Guid.NewGuid());
        var publishedSpatialReference = SpatialReference('1');
        var staleInitialState = InitialState(mapId, Guid.NewGuid());
        var staleSpatialReference = SpatialReference('2');
        var runtime = CreateContentRuntime(publishedInitialState, publishedSpatialReference, includePoint: true);
        var binding = new MapViewportBinding(viewState, runtime: runtime);

        try
        {
            binding.OnViewportChanged(800, 600, 1);
            var outcome = await binding.RequestSceneAsync(new ValidatedWorkspaceContext
            {
                MapId = mapId,
                BranchId = null,
                RootHistoryId = Guid.NewGuid(),
                HistoricalTime = HistoricalTime.Epoch
            }, TestContext.Current.CancellationToken);
            Assert.Equal(PresentationRequestState.Published, outcome.Outcome.State);

            binding.SetDeclaredMapExtent(
                new MapSceneExtentSnapshot(10_000m, 10_000m, 20_000m, 20_000m),
                staleInitialState,
                staleSpatialReference);
            binding.SetCamera(new ViewportCamera(0, 0, 1));

            Assert.True(binding.TryFitFormalMap());
            Assert.Equal(100, binding.Camera.CenterX, 8);
            Assert.Equal(200, binding.Camera.CenterY, 8);
            Assert.True(binding.Camera.Zoom > 0);
            Assert.NotEqual(15_000, binding.Camera.CenterX);
        }
        finally
        {
            await binding.RequestClose();
        }
    }

    [Fact]
    public async Task Binding_FormalMapFit_WithoutExtentOrContent_ReturnsFalseAndKeepsCamera()
    {
        var mapId = Guid.NewGuid();
        var viewState = new WorkspaceViewState();
        var publishedInitialState = InitialState(mapId, Guid.NewGuid());
        var publishedSpatialReference = SpatialReference('3');
        var runtime = CreateContentRuntime(publishedInitialState, publishedSpatialReference, includePoint: false);
        var binding = new MapViewportBinding(viewState, runtime: runtime);

        try
        {
            binding.OnViewportChanged(800, 600, 1);
            var outcome = await binding.RequestSceneAsync(new ValidatedWorkspaceContext
            {
                MapId = mapId,
                BranchId = null,
                RootHistoryId = Guid.NewGuid(),
                HistoricalTime = HistoricalTime.Epoch
            }, TestContext.Current.CancellationToken);
            Assert.Equal(PresentationRequestState.Published, outcome.Outcome.State);

            binding.SetCamera(new ViewportCamera(5, 6, 7));
            Assert.False(binding.TryFitFormalMap());
            Assert.Equal(new ViewportCamera(5, 6, 7), binding.Camera);
        }
        finally
        {
            await binding.RequestClose();
        }
    }
}
