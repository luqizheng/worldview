using System;
using System.Linq;
using System.Threading.Tasks;
using WorldView.Application.Abstractions;
using WorldView.Application.Sessions;
using WorldView.Desktop.Rendering;
using WorldView.Domain.Time;
using WorldView.Presentation.Assembly;
using WorldView.Presentation.Identity;
using WorldView.Presentation.Projection;
using WorldView.Presentation.Publication;
using WorldView.Presentation.Results;
using WorldView.Presentation.Scene;
using Xunit;

namespace WorldView.Desktop.Tests.Presentation;

public sealed class Pra05PreparedRuntimeIntegrationTests
{
    private static ViewportPresentationRuntime ContentRuntime(int itemCount = 1)
        => ViewportPresentationRuntime.Create(contentPreparationFactory: request =>
        {
            var projectId = Guid.NewGuid();
            var mapInitialState = MapInitialStateContentIdentity.FromAuthoritativeRead(
                projectId, request.Context.MapId, Guid.NewGuid());
            var spatialReference = SpatialReferenceDefinitionIdentity.FromValidatedDefinition(
                projectId, "local-cartesian", 1, new string('b', 64));
            var identity = SceneContentIdentity.Compute(request.Context, mapInitialState, spatialReference);
            var items = new SceneContentItem[itemCount];
            for (var index = 0; index < items.Length; index++)
            {
                items[index] = new ScenePointItem(
                    new SceneItemSource(
                        request.Context.MapId,
                        Guid.Parse($"00000000-0000-0000-0000-{index + 1:D12}"),
                        Guid.Parse($"10000000-0000-0000-0000-{index + 1:D12}"),
                        mapInitialState.RevisionId,
                        "point_of_interest"),
                    new ScenePoint(100 + index * 10, 200 + index * 10),
                    BuiltinNeutralSceneStyles.PoiPoint);
            }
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

    private static ValidatedWorkspaceContext Context(Guid mapId)
        => new()
        {
            MapId = mapId,
            BranchId = null,
            RootHistoryId = Guid.NewGuid(),
            HistoricalTime = HistoricalTime.Epoch,
        };

    private static async Task<ViewportFrameInput> WaitForPreparedFrameAsync(MapViewportBinding binding)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(30);
        while (DateTime.UtcNow < deadline)
        {
            var frame = binding.CaptureFrame();
            if (frame.Snapshot?.PreparedContent is not null)
                return frame;
            await Task.Delay(10);
        }

        throw new TimeoutException("Prepared frame was not published before the deadline.");
    }

    [Fact]
    public async Task Binding_WithPreparedRuntime_PublishesSourceThenPreparedFrame_AndClosesInOrder()
    {
        var mapId = Guid.NewGuid();
        var viewState = new WorkspaceViewState();
        var runtime = ContentRuntime(itemCount: 2);
        var config = PreparedViewportRuntimeConfig.BenchmarkCandidate with
        {
            ChunkWidth = 64,
            ChunkHeight = 64,
            Debounce = TimeSpan.Zero,
        };
        var binding = new MapViewportBinding(
            viewState,
            runtime: runtime,
            preparedPresentationConfig: config);
        try
        {
            binding.OnViewportChanged(128, 96, 1);
            var published = await binding.RequestSceneAsync(Context(mapId));
            Assert.Equal(PresentationRequestState.Published, published.Outcome.State);
            var baseSnapshot = binding.Runtime.Publisher.Current;
            Assert.NotNull(baseSnapshot);
            Assert.Equal(2, baseSnapshot!.ContentIdentity.IdentitySchemaVersion);

            var preparedFrame = await WaitForPreparedFrameAsync(binding);
            var prepared = preparedFrame.Snapshot;
            Assert.NotNull(prepared);
            Assert.NotSame(baseSnapshot, prepared);
            Assert.NotNull(prepared!.PreparedContent);
            Assert.Same(baseSnapshot, prepared.PreparedContent!.SourceSnapshot);
            Assert.Equal(2, prepared.PreparedContent.DrawItems.Count);
            Assert.True(prepared.SnapshotVersion > baseSnapshot.SnapshotVersion);
            Assert.Same(prepared, binding.CaptureFrame().Snapshot);
            // Prepared frames are a viewport overlay; the publisher's authoritative source snapshot is unchanged.
            Assert.Same(baseSnapshot, binding.Runtime.Publisher.Current);

            // Camera changes schedule a newer generation and replace the prepared frame.
            binding.SetCamera(new ViewportCamera(110, 210, 4));
            var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(30);
            SceneSnapshot? updated = null;
            while (DateTime.UtcNow < deadline)
            {
                var candidate = binding.CaptureFrame().Snapshot;
                if (candidate is not null && candidate.PreparedContent is not null
                    && !ReferenceEquals(candidate, prepared))
                {
                    updated = candidate;
                    break;
                }
                await Task.Delay(10);
            }

            Assert.NotNull(updated);
            Assert.True(updated!.SnapshotVersion > prepared.SnapshotVersion);
            Assert.Same(baseSnapshot, updated.PreparedContent!.SourceSnapshot);
            Assert.NotEqual(prepared.PreparedContent.VisibleBounds, updated.PreparedContent.VisibleBounds);
        }
        finally
        {
            await binding.RequestClose();
        }

        Assert.Null(binding.PreparedSession);
        Assert.Equal(
            new[] { "is_closed", "coordinator_closed", "publisher_disposed", "renderer_disposed" },
            binding.CloseStageLog);
    }

    [Fact]
    public async Task Binding_WithRuntimeVisibleSetBudget_PublishesReducedDrawItems()
    {
        var mapId = Guid.NewGuid();
        var viewState = new WorkspaceViewState();
        var runtime = ContentRuntime(itemCount: 2);
        var config = PreparedViewportRuntimeConfig.BenchmarkCandidate with
        {
            ChunkWidth = 64,
            ChunkHeight = 64,
            Debounce = TimeSpan.Zero,
            OverviewVisibleSetPolicy = PreparedViewportRuntimeConfig.ParseVisibleSetBudget("1"),
        };
        Assert.NotNull(config.OverviewVisibleSetPolicy);
        var binding = new MapViewportBinding(
            viewState,
            runtime: runtime,
            preparedPresentationConfig: config);
        try
        {
            binding.OnViewportChanged(128, 96, 1);
            var published = await binding.RequestSceneAsync(Context(mapId));
            Assert.Equal(PresentationRequestState.Published, published.Outcome.State);
            var preparedFrame = await WaitForPreparedFrameAsync(binding);
            var prepared = preparedFrame.Snapshot!.PreparedContent!;
            Assert.Single(prepared.DrawItems);
            Assert.Equal(2, prepared.Diagnostics.VisibleSetCandidateCount);
            Assert.Equal(1, prepared.Diagnostics.VisibleSetSelectedCount);
            Assert.Equal(1, prepared.Diagnostics.VisibleSetSuppressedCount);
        }
        finally
        {
            await binding.RequestClose();
        }
    }

    [Fact]
    public async Task Binding_WithoutPreparedConfig_KeepsLegacySnapshotBehavior()
    {
        var mapId = Guid.NewGuid();
        var viewState = new WorkspaceViewState();
        var runtime = ContentRuntime(itemCount: 1);
        var binding = new MapViewportBinding(viewState, runtime: runtime);
        try
        {
            binding.OnViewportChanged(128, 96, 1);
            var published = await binding.RequestSceneAsync(Context(mapId));
            Assert.Equal(PresentationRequestState.Published, published.Outcome.State);
            var baseSnapshot = binding.Runtime.Publisher.Current;
            Assert.NotNull(baseSnapshot);
            Assert.Same(baseSnapshot, binding.CaptureFrame().Snapshot);
            Assert.Null(binding.PreparedSession);
        }
        finally
        {
            await binding.RequestClose();
        }
    }
}