using System;
using System.Threading;
using System.Threading.Tasks;
using WorldView.Application.Abstractions;
using WorldView.Application.Sessions;
using WorldView.Domain.Time;
using WorldView.Desktop.Rendering;
using Xunit;

namespace WorldView.Desktop.Tests.Rendering;

public sealed class MapViewportBindingSourceMutationTests
{
    private static ValidatedWorkspaceContext Context()
        => new()
        {
            MapId = Guid.Parse("00010203-0405-0607-0809-0A0B0C0D0E0F"),
            RootHistoryId = Guid.Parse("21222324-2526-2728-292A-2B2C2D2E2F30"),
            HistoricalTime = HistoricalTime.Epoch,
        };

    [Fact]
    public async Task SourceMutation_InvalidatesInFlightRequests_ThenRefreshesFromAuthoritativeSource()
    {
        var context = Context();
        var binding = new MapViewportBinding(new WorkspaceViewState());
        var mutationStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseMutation = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        try
        {
            var initial = await binding.RequestSceneAsync(context);
            Assert.Equal(WorldView.Presentation.Publication.PresentationRequestState.Published, initial.Outcome.State);
            var lastKnownGood = binding.Runtime.Publisher.Current;
            Assert.NotNull(lastKnownGood);

            var executionTask = binding.ExecuteSourceMutationAsync(
                context,
                async cancellationToken =>
                {
                    mutationStarted.TrySetResult(true);
                    await releaseMutation.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
                    return "committed";
                });

            await mutationStarted.Task;
            Assert.Same(lastKnownGood, binding.Runtime.Publisher.Current);

            var blockedRequest = await binding.RequestSceneAsync(context);
            Assert.Equal(
                WorldView.Presentation.Publication.PresentationRequestState.Superseded,
                blockedRequest.Outcome.State);
            Assert.Same(lastKnownGood, binding.Runtime.Publisher.Current);

            releaseMutation.SetResult(true);
            var execution = await executionTask;

            Assert.Equal("committed", execution.MutationResult);
            Assert.Equal(
                WorldView.Presentation.Publication.PresentationRequestState.Published,
                execution.RefreshRequest.Outcome.State);
            Assert.NotSame(lastKnownGood, binding.Runtime.Publisher.Current);
            Assert.Equal(2, binding.Runtime.Publisher.PublishedCount);
        }
        finally
        {
            releaseMutation.TrySetResult(true);
            await binding.RequestClose();
        }
    }

    [Fact]
    public async Task ViewportResize_AdvancesFrameGenerationWithoutContentRefresh()
    {
        var binding = new MapViewportBinding(new WorkspaceViewState());
        try
        {
            var initial = await binding.RequestSceneAsync(Context());
            Assert.Equal(
                WorldView.Presentation.Publication.PresentationRequestState.Published,
                initial.Outcome.State);
            var snapshot = binding.Runtime.Publisher.Current;
            var publishedCount = binding.Runtime.Publisher.PublishedCount;
            var generation = binding.Runtime.ViewportGeneration.Current;

            binding.OnViewportChanged(1280, 720, 1.5);

            Assert.Equal(generation + 1, binding.Runtime.ViewportGeneration.Current);
            Assert.Equal(publishedCount, binding.Runtime.Publisher.PublishedCount);
            Assert.Same(snapshot, binding.Runtime.Publisher.Current);
        }
        finally
        {
            await binding.RequestClose();
        }
    }

    [Fact]
    public async Task FailedSourceMutation_ReissuesUnchangedSourceBeforePropagatingFailure()
    {
        var context = Context();
        var binding = new MapViewportBinding(new WorkspaceViewState());

        try
        {
            var initial = await binding.RequestSceneAsync(context);
            Assert.Equal(WorldView.Presentation.Publication.PresentationRequestState.Published, initial.Outcome.State);
            var initialVersion = binding.Runtime.Publisher.Current!.SnapshotVersion;

            var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                binding.ExecuteSourceMutationAsync<string>(
                    context,
                    _ => Task.FromException<string>(new InvalidOperationException("mutation rejected"))));

            Assert.Equal("mutation rejected", error.Message);
            Assert.NotNull(binding.Runtime.Publisher.Current);
            Assert.True(binding.Runtime.Publisher.Current!.SnapshotVersion > initialVersion);
            Assert.Equal(2, binding.Runtime.Publisher.PublishedCount);
        }
        finally
        {
            await binding.RequestClose();
        }
    }
}
