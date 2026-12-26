using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using WorldView.Application.Abstractions;
using WorldView.Domain.Time;
using WorldView.Presentation.Assembly;
using WorldView.Presentation.Identity;
using WorldView.Presentation.Projection;
using WorldView.Presentation.Publication;
using WorldView.Presentation.Results;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Text;
using WorldView.Presentation.Tests.TestSupport;
using Xunit;

namespace WorldView.Presentation.Tests.Publication;

public sealed class ContentPublicationFreshnessTests
{
    private static readonly Guid ProjectId = new("20212223-2425-2627-2829-2a2b2c2d2e2f");
    private static readonly Guid RevisionId = new("30313233-3435-3637-3839-3a3b3c3d3e3f");
    private const string SpatialReferenceId = "test.spatial-reference/v2";
    private const string DefinitionFingerprint = "aabbccddeeff00112233445566778899aabbccddeeff00112233445566778899";

    private static PresentationContext Context(long generation = 1, Guid? branchId = null)
        => TestContexts.Create(
            branchId: branchId,
            historicalTime: HistoricalTime.Epoch,
            viewportGeneration: generation,
            sceneAssemblerVersion: PresentationAssemblerVersions.ContentProjection);

    private static MapInitialStateContentIdentity MapIdentity(Guid? revisionId = null)
        => MapInitialStateContentIdentity.FromAuthoritativeRead(
            ProjectId, TestContexts.MapA, revisionId ?? RevisionId);

    private static SpatialReferenceDefinitionIdentity SpatialIdentity()
        => SpatialReferenceDefinitionIdentity.FromValidatedDefinition(
            ProjectId, SpatialReferenceId, 2, DefinitionFingerprint);

    private static ContentScenePreparationOutput EmptyOutput(
        PresentationRequest request,
        MapInitialStateContentIdentity mapIdentity,
        SpatialReferenceDefinitionIdentity spatialIdentity)
    {
        var background = PresentationResult<BlankSceneContent>.Completed(
            request.Fingerprint,
            PresentationSubsystems.BlankScene,
            PresentationResultSchemas.BlankScene,
            new BlankSceneContent(new BlankBackgroundItem(
                SceneItemIds.BlankBackground, NeutralBackgroundTokens.BuiltinNeutralV1)));
        var identity = SceneContentIdentity.Compute(request.Context, mapIdentity, spatialIdentity);
        var content = new ContentSceneProjection(
            identity, mapIdentity, spatialIdentity, Array.Empty<SceneItem>());
        var contentResult = PresentationResult<ContentSceneProjection>.Completed(
            request.Fingerprint,
            PresentationSubsystems.ContentScene,
            PresentationResultSchemas.ContentScene,
            content);
        return new ContentScenePreparationOutput(background, contentResult);
    }

    [Fact]
    public async Task ContentRequest_CapturesScid2BeforeAsyncPreparation_AndPublishesEmptyContent()
    {
        var mapIdentity = MapIdentity();
        var spatialIdentity = SpatialIdentity();
        var preparationStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var identityActivatedBeforePreparation = false;
        ViewportPresentationRuntime? runtime = null;
        runtime = ViewportPresentationRuntime.Create(
            contentPreparationFactory: request =>
            {
                var desiredIdentity = SceneContentIdentity.Compute(request.Context, mapIdentity, spatialIdentity);
                return new ContentScenePreparationPlan(
                    request.Context,
                    mapIdentity,
                    spatialIdentity,
                    cancellationToken =>
                    {
                        identityActivatedBeforePreparation = runtime!.Publisher.IsDesiredContentRequest(
                            request.Sequence, request.Fingerprint, desiredIdentity, mapIdentity, spatialIdentity,
                            MapLabelContent.Empty.LabelSourceFingerprint);
                        preparationStarted.TrySetResult(true);
                        cancellationToken.ThrowIfCancellationRequested();
                        return Task.FromResult(EmptyOutput(request, mapIdentity, spatialIdentity));
                    });
            });

        try
        {
            var outcome = await runtime.RequestSceneAsync(Context());
            Assert.True(identityActivatedBeforePreparation);
            Assert.Equal(PresentationRequestState.Published, outcome.State);
            Assert.NotNull(runtime.Publisher.Current);
            Assert.Equal(2, runtime.Publisher.Current!.ContentIdentity.IdentitySchemaVersion);
            Assert.Equal(mapIdentity, runtime.Publisher.Current.MapInitialStateIdentity);
            Assert.Equal(spatialIdentity, runtime.Publisher.Current.SpatialReferenceIdentity);
            await preparationStarted.Task;
        }
        finally
        {
            await runtime.DisposeAsync();
        }
    }

    [Fact]
    public async Task SourceMutationInvalidation_SupersedesCandidateAndPreservesLastKnownGood()
    {
        var mapIdentity = MapIdentity();
        var spatialIdentity = SpatialIdentity();
        var secondPreparationStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseSecondPreparation = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var preparationCount = 0;

        var runtime = ViewportPresentationRuntime.Create(
            contentPreparationFactory: request =>
            {
                var call = Interlocked.Increment(ref preparationCount);
                return new ContentScenePreparationPlan(
                    request.Context,
                    mapIdentity,
                    spatialIdentity,
                    async cancellationToken =>
                    {
                        if (call == 1)
                            return EmptyOutput(request, mapIdentity, spatialIdentity);
                        secondPreparationStarted.TrySetResult(true);
                        await releaseSecondPreparation.Task.ConfigureAwait(false);
                        return EmptyOutput(request, mapIdentity, spatialIdentity);
                    });
            });

        try
        {
            var first = await runtime.RequestSceneAsync(Context());
            Assert.Equal(PresentationRequestState.Published, first.State);
            var lastKnownGood = runtime.Publisher.Current;
            Assert.NotNull(lastKnownGood);

            var pending = runtime.RequestSceneAsync(Context());
            await secondPreparationStarted.Task;

            Assert.True(runtime.Coordinator.InvalidateForSourceMutation());
            Assert.Same(lastKnownGood, runtime.Publisher.Current);
            runtime.Coordinator.CompleteSourceMutation();

            releaseSecondPreparation.SetResult(true);
            var outcome = await pending;

            Assert.Equal(PresentationRequestState.Superseded, outcome.State);
            Assert.Same(lastKnownGood, runtime.Publisher.Current);
        }
        finally
        {
            releaseSecondPreparation.TrySetCanceled();
            await runtime.DisposeAsync();
        }
    }

    [Fact]
    public async Task SourceRevisionChangeWithUnchangedContextFingerprint_ChangesScid2AndPublishesReplacement()
    {
        var currentRevision = RevisionId;
        var spatialIdentity = SpatialIdentity();
        var runtime = ViewportPresentationRuntime.Create(
            contentPreparationFactory: request =>
            {
                var mapIdentity = MapIdentity(currentRevision);
                return new ContentScenePreparationPlan(
                    request.Context,
                    mapIdentity,
                    spatialIdentity,
                    cancellationToken =>
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        return Task.FromResult(EmptyOutput(request, mapIdentity, spatialIdentity));
                    });
            });

        try
        {
            var context = Context();
            var first = await runtime.RequestSceneAsync(context);
            Assert.Equal(PresentationRequestState.Published, first.State);
            var firstSnapshot = runtime.Publisher.Current!;
            var firstIdentity = firstSnapshot.ContentIdentity;

            Assert.True(runtime.Coordinator.InvalidateForSourceMutation());
            currentRevision = Guid.Parse("40414243-4445-4647-4849-4a4b4c4d4e4f");
            runtime.Coordinator.CompleteSourceMutation();

            var second = await runtime.RequestSceneAsync(context);
            Assert.Equal(PresentationRequestState.Published, second.State);
            var secondSnapshot = runtime.Publisher.Current!;

            Assert.Equal(context.Fingerprint, secondSnapshot.Fingerprint);
            Assert.NotEqual(firstIdentity, secondSnapshot.ContentIdentity);
            Assert.Equal(currentRevision, secondSnapshot.MapInitialStateIdentity!.RevisionId);
            Assert.NotSame(firstSnapshot, secondSnapshot);
        }
        finally
        {
            await runtime.DisposeAsync();
        }
    }

    [Fact]
    public async Task SpatialReferenceIdentityChangeWithUnchangedContextFingerprint_ChangesScid2()
    {
        var definitionVersion = 2;
        var definitionFingerprint = DefinitionFingerprint;
        var mapIdentity = MapIdentity();
        var runtime = ViewportPresentationRuntime.Create(
            contentPreparationFactory: request =>
            {
                var spatialIdentity = SpatialReferenceDefinitionIdentity.FromValidatedDefinition(
                    ProjectId, SpatialReferenceId, definitionVersion, definitionFingerprint);
                return new ContentScenePreparationPlan(
                    request.Context,
                    mapIdentity,
                    spatialIdentity,
                    cancellationToken =>
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        return Task.FromResult(EmptyOutput(request, mapIdentity, spatialIdentity));
                    });
            });

        try
        {
            var context = Context();
            var first = await runtime.RequestSceneAsync(context);
            Assert.Equal(PresentationRequestState.Published, first.State);
            var firstSnapshot = runtime.Publisher.Current!;

            Assert.True(runtime.Coordinator.InvalidateForSourceMutation());
            definitionVersion = 3;
            definitionFingerprint = "bbccddeeff00112233445566778899aabbccddeeff00112233445566778899aa";
            runtime.Coordinator.CompleteSourceMutation();

            var second = await runtime.RequestSceneAsync(context);
            Assert.Equal(PresentationRequestState.Published, second.State);
            var secondSnapshot = runtime.Publisher.Current!;

            Assert.Equal(firstSnapshot.Fingerprint, secondSnapshot.Fingerprint);
            Assert.NotEqual(firstSnapshot.ContentIdentity, secondSnapshot.ContentIdentity);
            Assert.Equal(3, secondSnapshot.SpatialReferenceIdentity!.DefinitionVersion);
        }
        finally
        {
            await runtime.DisposeAsync();
        }
    }

    [Fact]
    public async Task SemanticBranchSwitch_RequestsNewContentIdentity()
    {
        var mapIdentity = MapIdentity();
        var spatialIdentity = SpatialIdentity();
        var runtime = ViewportPresentationRuntime.Create(
            contentPreparationFactory: request => new ContentScenePreparationPlan(
                request.Context,
                mapIdentity,
                spatialIdentity,
                cancellationToken => Task.FromResult(EmptyOutput(request, mapIdentity, spatialIdentity))));

        try
        {
            var first = await runtime.RequestSceneAsync(Context(branchId: TestContexts.BranchA));
            Assert.Equal(PresentationRequestState.Published, first.State);
            var firstSnapshot = runtime.Publisher.Current!;

            var second = await runtime.RequestSceneAsync(Context(branchId: TestContexts.BranchB));
            Assert.Equal(PresentationRequestState.Published, second.State);
            var secondSnapshot = runtime.Publisher.Current!;

            Assert.NotEqual(firstSnapshot.Fingerprint, secondSnapshot.Fingerprint);
            Assert.NotEqual(firstSnapshot.ContentIdentity, secondSnapshot.ContentIdentity);
            Assert.Equal(TestContexts.BranchB, secondSnapshot.Context.BranchId);
        }
        finally
        {
            await runtime.DisposeAsync();
        }
    }

    [Fact]
    public async Task MutationDuringSynchronousSourceCapture_PreventsAssetPreparationFromStarting()
    {
        var captureStarted = new ManualResetEventSlim();
        var releaseCapture = new ManualResetEventSlim();
        var assetPreparationStarted = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var mapIdentity = MapIdentity();
        var spatialIdentity = SpatialIdentity();
        var runtime = ViewportPresentationRuntime.Create(
            contentPreparationFactory: request =>
            {
                captureStarted.Set();
                releaseCapture.Wait();
                return new ContentScenePreparationPlan(
                    request.Context,
                    mapIdentity,
                    spatialIdentity,
                    cancellationToken =>
                    {
                        assetPreparationStarted.TrySetResult(true);
                        return Task.FromResult(EmptyOutput(request, mapIdentity, spatialIdentity));
                    });
            });

        try
        {
            var pending = Task.Run(async () => await runtime.RequestSceneAsync(Context()));
            Assert.True(captureStarted.Wait(TimeSpan.FromSeconds(10)));

            Assert.True(runtime.Coordinator.InvalidateForSourceMutation());
            runtime.Coordinator.CompleteSourceMutation();
            releaseCapture.Set();

            var outcome = await pending;
            Assert.Equal(PresentationRequestState.Superseded, outcome.State);
            Assert.False(assetPreparationStarted.Task.IsCompleted);
        }
        finally
        {
            releaseCapture.Set();
            captureStarted.Dispose();
            releaseCapture.Dispose();
            await runtime.DisposeAsync();
        }
    }

    [Fact]
    public void Publisher_RejectsCandidateWhoseScid2SourcesAreNotTheDesiredSources()
    {
        var context = Context();
        var expectedMap = MapIdentity();
        var staleMap = MapIdentity(Guid.Parse("40414243-4445-4647-4849-4a4b4c4d4e4f"));
        var spatial = SpatialIdentity();
        var candidateContentIdentity = SceneContentIdentity.Compute(context, staleMap, spatial);
        var content = new ContentSceneProjection(
            candidateContentIdentity, staleMap, spatial, Array.Empty<SceneItem>());
        var contentResult = PresentationResult<ContentSceneProjection>.Completed(
            context.Fingerprint, PresentationSubsystems.ContentScene, PresentationResultSchemas.ContentScene, content);
        var background = PresentationResult<BlankSceneContent>.Completed(
            context.Fingerprint, PresentationSubsystems.BlankScene, PresentationResultSchemas.BlankScene,
            new BlankSceneContent(new BlankBackgroundItem(
                SceneItemIds.BlankBackground, NeutralBackgroundTokens.BuiltinNeutralV1)));
        var assembled = new SceneAssembler().AssembleContent(
            context, background, contentResult, staleMap, spatial, candidateSnapshotVersion: 1);
        Assert.True(assembled.Success, assembled.Diagnostic);

        using var publisher = new SceneSnapshotPublisher();
        publisher.ActivateRequest(1, context.Fingerprint, context.SemanticIdentity);
        publisher.ActivateContentRequest(1, context.Fingerprint,
            SceneContentIdentity.Compute(context, expectedMap, spatial), expectedMap, spatial,
            MapLabelContent.Empty.LabelSourceFingerprint);

        var published = publisher.TryPublish(assembled.Snapshot!, 1, out _, out var reason);
        Assert.False(published);
        Assert.Equal("source_identity_mismatch", reason);
        Assert.Null(publisher.Current);
    }
}
