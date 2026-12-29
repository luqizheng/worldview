using System;
using System.Threading;
using System.Threading.Tasks;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Scene.Caching;
using WorldView.Presentation.Scene.Lod;

namespace WorldView.Presentation.Scene.Preparation;

public enum PreparedFramePreparationStatus
{
    Published = 0,
    StaleDiscarded = 1,
    Cancelled = 2,
    Failed = 3,
    RejectedClosed = 4,
}

public sealed record PreparedFramePreparationOutcome(
    PreparedFramePreparationStatus Status,
    SceneSnapshot? Snapshot,
    long RequestId,
    string? FailureCategory = null,
    string? Diagnostic = null);

/// <summary>
/// Latest-request-wins asynchronous preparation coordinator for prepared frame snapshots.
/// Workers build immutable content off-thread but never publish; the coordinator validates
/// request identity, viewport generation and source snapshot reference before an atomic
/// reference exchange. Stale/cancelled/failed work leaves the previous complete snapshot
/// visible. Dispose invalidates generations so late results cannot resurrect the viewport.
/// </summary>
public sealed class ChunkPreparationCoordinator : IDisposable
{
    private readonly object _gate = new();
    private readonly ChunkPreparationOptions _options;
    private readonly Func<long>? _snapshotVersionProvider;
    private CancellationTokenSource? _activeCts;
    private SceneSnapshot? _activeSource;
    private long _activeRequestId;
    private long _activeGeneration;
    private long _latestAcceptedGeneration;
    private long _publishedVersion;
    private long _nextRequestId;
    private bool _disposed;
    private SceneSnapshot? _current;
    private LodScaleState? _lodState;

    private long _publishedCount;
    private long _staleDiscardedCount;
    private long _failureCount;
    private PreparedFramePreparationOutcome? _lastOutcome;

    public ChunkPreparationCoordinator(
        ChunkPreparationOptions options,
        Func<long>? snapshotVersionProvider = null)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _options.Validate();
        _snapshotVersionProvider = snapshotVersionProvider;
    }

    public SceneSnapshot? Current => Volatile.Read(ref _current);
    public bool IsDisposed { get { lock (_gate) return _disposed; } }
    public long PublishedCount { get { lock (_gate) return _publishedCount; } }
    public long StaleDiscardedCount { get { lock (_gate) return _staleDiscardedCount; } }
    public long FailureCount { get { lock (_gate) return _failureCount; } }
    public PreparedFramePreparationOutcome? LastOutcome { get { lock (_gate) return _lastOutcome; } }

    public ChunkPreparationOptions Options => _options;

    public async Task<PreparedFramePreparationOutcome> PrepareAsync(
        SceneSnapshot sourceSnapshot,
        PreparedViewportRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sourceSnapshot);
        ArgumentNullException.ThrowIfNull(request);
        request.Validate();

        long requestId;
        long generation;
        CancellationTokenSource cts;
        LodScaleState? previousState;

        lock (_gate)
        {
            if (_disposed)
                return Remember(new PreparedFramePreparationOutcome(
                    PreparedFramePreparationStatus.RejectedClosed, null, RequestId: 0, "CoordinatorDisposed", "Preparation coordinator is disposed."));

            if (request.ViewportGeneration < _latestAcceptedGeneration)
            {
                _staleDiscardedCount++;
                return Remember(new PreparedFramePreparationOutcome(
                    PreparedFramePreparationStatus.StaleDiscarded, null, RequestId: _nextRequestId + 1,
                    "StaleViewportGeneration", "Viewport generation is older than the latest accepted request."));
            }

            requestId = ++_nextRequestId;
            generation = request.ViewportGeneration;
            _latestAcceptedGeneration = generation;
            _activeRequestId = requestId;
            _activeGeneration = generation;
            _activeSource = sourceSnapshot;
            previousState = _lodState;
            _activeCts?.Cancel();
            _activeCts?.Dispose();
            cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _activeCts = cts;
        }

        PreparedSceneBuildResult build;
        var token = cts.Token;
        try
        {
            build = await Task.Run(
                () => PreparedSceneContentBuilder.Build(sourceSnapshot, request, _options, previousState, token),
                token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            lock (_gate)
            {
                if (_disposed || requestId != _activeRequestId || token.IsCancellationRequested && cts.IsCancellationRequested)
                {
                    if (_disposed || requestId != _activeRequestId)
                    {
                        _staleDiscardedCount++;
                        return Remember(new PreparedFramePreparationOutcome(
                            PreparedFramePreparationStatus.StaleDiscarded, null, requestId,
                            "StaleResultDiscarded", "Superseded or closed viewport preparation was discarded."));
                    }
                    return Remember(new PreparedFramePreparationOutcome(
                        PreparedFramePreparationStatus.Cancelled, null, requestId, "Cancelled", "Preparation was cancelled."));
                }
                _staleDiscardedCount++;
                return Remember(new PreparedFramePreparationOutcome(
                    PreparedFramePreparationStatus.StaleDiscarded, null, requestId, "StaleResultDiscarded", "Preparation was superseded."));
            }
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            lock (_gate)
            {
                if (_disposed || requestId != _activeRequestId)
                {
                    _staleDiscardedCount++;
                    return Remember(new PreparedFramePreparationOutcome(
                        PreparedFramePreparationStatus.StaleDiscarded, null, requestId,
                        "StaleResultDiscarded", exception.Message));
                }
                _failureCount++;
                return Remember(new PreparedFramePreparationOutcome(
                    PreparedFramePreparationStatus.Failed, null, requestId,
                    "PreparationWorkerFailed", exception.Message));
            }
        }

        lock (_gate)
        {
            if (_disposed || requestId != _activeRequestId || generation != _activeGeneration
                || !ReferenceEquals(sourceSnapshot, _activeSource))
            {
                _staleDiscardedCount++;
                return Remember(new PreparedFramePreparationOutcome(
                    PreparedFramePreparationStatus.StaleDiscarded, null, requestId,
                    "StaleResultDiscarded", "Preparation result no longer matches the active viewport/source."));
            }

            if (!build.Succeeded)
            {
                _failureCount++;
                return Remember(new PreparedFramePreparationOutcome(
                    PreparedFramePreparationStatus.Failed, null, requestId,
                    build.FailureCategory ?? "PreparationFailed", build.Diagnostic));
            }

            try
            {
                var snapshotVersion = _snapshotVersionProvider is null
                    ? ++_publishedVersion
                    : _snapshotVersionProvider();
                if (_snapshotVersionProvider is null)
                    _publishedVersion = snapshotVersion;
                else
                    _publishedVersion = Math.Max(_publishedVersion, snapshotVersion);
                var frameSnapshot = new SceneSnapshot(
                    sourceSnapshot.Context,
                    snapshotVersion,
                    Array.Empty<SceneLayer>(),
                    sourceSnapshot.ContentIdentity,
                    sourceSnapshot.MapInitialStateIdentity,
                    sourceSnapshot.SpatialReferenceIdentity,
                    sourceSnapshot.Labels,
                    preparedContent: build.Content);
                Volatile.Write(ref _current, frameSnapshot);
                _lodState = build.Content!.LodSelection.State;
                _publishedCount++;
                var outcome = new PreparedFramePreparationOutcome(
                    PreparedFramePreparationStatus.Published, frameSnapshot, requestId);
                _lastOutcome = outcome;
                return outcome;
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                _failureCount++;
                return Remember(new PreparedFramePreparationOutcome(
                    PreparedFramePreparationStatus.Failed, null, requestId,
                    "PreparedSnapshotCompositionFailed", exception.Message));
            }
        }
    }

    /// <summary>Invalidates in-flight preparation (viewport close); previous snapshot stays readable.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
                return;
            _disposed = true;
            _activeRequestId = ++_nextRequestId;
            _activeSource = null;
            _activeCts?.Cancel();
            _activeCts?.Dispose();
            _activeCts = null;
        }
    }

    private PreparedFramePreparationOutcome Remember(PreparedFramePreparationOutcome outcome)
    {
        _lastOutcome = outcome;
        return outcome;
    }
}
