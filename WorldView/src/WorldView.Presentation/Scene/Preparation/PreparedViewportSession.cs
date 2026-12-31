using System;
using System.Threading;
using System.Threading.Tasks;
using WorldView.Presentation.Identity;
using WorldView.Presentation.Scene.Chunking;

namespace WorldView.Presentation.Scene.Preparation;

/// <summary>
/// Per-viewport Prepared frame session. Owns one latest-request-wins
/// <see cref="ChunkPreparationCoordinator"/> for a fixed map space, schedules preparation for
/// captured viewport requests, and exposes the last complete prepared frame for the currently
/// scheduled source snapshot. Viewport changes keep the previous complete prepared frame as
/// last-known-good while a newer request runs; a new source snapshot falls back to the base
/// snapshot until its own prepared frame is published. Frame publication is delivered through
/// <see cref="FramePublished"/> from a worker thread; consumers must marshal UI work themselves.
/// </summary>
public sealed class PreparedViewportSession : IDisposable
{
    private readonly object _gate = new();
    private readonly Func<Guid, ChunkPreparationOptions> _optionsFactory;
    private readonly TimeSpan _debounce;
    private readonly Func<long>? _snapshotVersionProvider;

    private ChunkPreparationCoordinator? _coordinator;
    private Guid _mapSpaceId;
    private CancellationTokenSource? _activeCts;
    private long _scheduleId;
    private SceneSnapshot? _scheduledSource;
    private SceneSnapshot? _preparedSource;
    private SceneSnapshot? _preparedSnapshot;
    private PreparedViewportRequest? _preparedRequest;
    private SceneSnapshot? _activeKeySource;
    private PreparedViewportRequest? _activeKeyRequest;
    private Task<PreparedFramePreparationOutcome?>? _activeTask;
    private bool _disposed;

    public PreparedViewportSession(
        Func<Guid, ChunkPreparationOptions> optionsFactory,
        TimeSpan? debounce = null,
        Func<long>? snapshotVersionProvider = null)
    {
        _optionsFactory = optionsFactory ?? throw new ArgumentNullException(nameof(optionsFactory));
        _debounce = debounce ?? TimeSpan.Zero;
        if (_debounce < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(debounce));
        _snapshotVersionProvider = snapshotVersionProvider;
    }

    /// <summary>Invoked on a worker thread after a prepared frame is accepted into the session.</summary>
    public event Action<SceneSnapshot>? FramePublished;

    /// <summary>Last complete prepared frame accepted for the currently scheduled source.</summary>
    public SceneSnapshot? PreparedSnapshot => Volatile.Read(ref _preparedSnapshot);

    /// <summary>Whether a source snapshot is eligible for prepared-frame composition (SCID/2 only).</summary>
    public static bool CanPrepare(SceneSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return snapshot.ContentIdentity.IdentitySchemaVersion == SceneContentIdentity.CurrentSchemaVersion;
    }

    /// <summary>
    /// Schedules preparation for the source snapshot and captured viewport. Identical
    /// (source, request) pairs reuse the in-flight/completed successful task; a failed,
    /// cancelled, stale or rejected attempt is not cached, so a later schedule for the same
    /// pair may retry. Newer requests cancel the previous debounce/build and become the latest
    /// accepted generation. Never throws for ordinary preparation failures; inspect the
    /// returned outcome.
    /// </summary>
    public async Task<PreparedFramePreparationOutcome?> ScheduleAsync(
        SceneSnapshot sourceSnapshot,
        PreparedViewportRequest request)
    {
        ArgumentNullException.ThrowIfNull(sourceSnapshot);
        ArgumentNullException.ThrowIfNull(request);
        request.Validate();
        if (!CanPrepare(sourceSnapshot))
            return null;

        Task<PreparedFramePreparationOutcome?>? existing;
        Task<PreparedFramePreparationOutcome?> task;
        CancellationTokenSource? previousCts = null;
        lock (_gate)
        {
            if (_disposed)
            {
                return new PreparedFramePreparationOutcome(
                    PreparedFramePreparationStatus.RejectedClosed,
                    null,
                    0,
                    "SessionDisposed",
                    "Prepared viewport session is disposed.");
            }

            if (ReferenceEquals(_activeKeySource, sourceSnapshot)
                && _activeKeyRequest == request
                && _activeTask is not null)
            {
                existing = _activeTask;
                task = null!;
            }
            else
            {
                existing = null;
                var mapSpaceId = sourceSnapshot.Context.MapId;
                if (_coordinator is null || _mapSpaceId != mapSpaceId)
                {
                    _coordinator?.Dispose();
                    _coordinator = new ChunkPreparationCoordinator(
                        _optionsFactory(mapSpaceId),
                        _snapshotVersionProvider);
                    _mapSpaceId = mapSpaceId;
                }

                previousCts = _activeCts;
                _activeCts = new CancellationTokenSource();
                var scheduleId = ++_scheduleId;
                var coordinator = _coordinator;
                var token = _activeCts.Token;
                Volatile.Write(ref _scheduledSource, sourceSnapshot);
                _activeKeySource = sourceSnapshot;
                _activeKeyRequest = request;
                task = RunAsync(scheduleId, coordinator, sourceSnapshot, request, token);
                _activeTask = task;
            }
        }

        previousCts?.Cancel();
        previousCts?.Dispose();
        return await (existing ?? task).ConfigureAwait(false);
    }

    /// <summary>
    /// Returns the frame snapshot the renderer should consume: the last accepted prepared
    /// frame while the base source is still the scheduled source and (when supplied) the
    /// captured viewport request matches the prepared request, otherwise the base snapshot.
    /// A new authoritative source never borrows a prepared frame from its predecessor, and
    /// a viewport request that differs from the prepared frame never clips the new view.
    /// </summary>
    public SceneSnapshot? ResolveSnapshot(
        SceneSnapshot? baseSnapshot,
        PreparedViewportRequest? request = null)
    {
        if (baseSnapshot is null)
            return null;
        if (!ReferenceEquals(Volatile.Read(ref _scheduledSource), baseSnapshot))
            return baseSnapshot;
        if (!ReferenceEquals(Volatile.Read(ref _preparedSource), baseSnapshot))
            return baseSnapshot;
        if (request is not null && request != Volatile.Read(ref _preparedRequest))
            return baseSnapshot;
        return Volatile.Read(ref _preparedSnapshot) ?? baseSnapshot;
    }

    /// <summary>Cancels pending scheduling and invalidates any cached prepared frame.</summary>
    public void Reset()
    {
        lock (_gate)
        {
            if (_disposed)
                return;
            _scheduleId++;
            _activeCts?.Cancel();
            _activeCts?.Dispose();
            _activeCts = null;
            _activeKeySource = null;
            _activeKeyRequest = null;
            _activeTask = null;
            Volatile.Write(ref _scheduledSource, null);
            Volatile.Write(ref _preparedSource, null);
            Volatile.Write(ref _preparedSnapshot, null);
            Volatile.Write(ref _preparedRequest, null);
            _coordinator?.Dispose();
            _coordinator = null;
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
                return;
            _disposed = true;
            _scheduleId++;
            _activeCts?.Cancel();
            _activeCts?.Dispose();
            _activeCts = null;
            _activeKeySource = null;
            _activeKeyRequest = null;
            _activeTask = null;
            Volatile.Write(ref _scheduledSource, null);
            Volatile.Write(ref _preparedSource, null);
            Volatile.Write(ref _preparedSnapshot, null);
            Volatile.Write(ref _preparedRequest, null);
            _coordinator?.Dispose();
            _coordinator = null;
        }
    }

    private async Task<PreparedFramePreparationOutcome?> RunAsync(
        long scheduleId,
        ChunkPreparationCoordinator coordinator,
        SceneSnapshot sourceSnapshot,
        PreparedViewportRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            // Never run preparation inline under the session lock that scheduled it.
            await Task.Yield();
            if (_debounce > TimeSpan.Zero)
                await Task.Delay(_debounce, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            var outcome = await coordinator.PrepareAsync(sourceSnapshot, request, cancellationToken)
                .ConfigureAwait(false);
            if (outcome.Status == PreparedFramePreparationStatus.Published
                && outcome.Snapshot is { } snapshot)
            {
                var accepted = false;
                lock (_gate)
                {
                    if (!_disposed
                        && scheduleId == _scheduleId
                        && ReferenceEquals(Volatile.Read(ref _scheduledSource), sourceSnapshot))
                    {
                        Volatile.Write(ref _preparedSource, sourceSnapshot);
                        Volatile.Write(ref _preparedSnapshot, snapshot);
                        Volatile.Write(ref _preparedRequest, request);
                        accepted = true;
                    }
                }

                if (accepted)
                    FramePublished?.Invoke(snapshot);
                return outcome;
            }

            ClearCompletedAttempt(scheduleId, sourceSnapshot, request);
            return outcome;
        }
        catch (OperationCanceledException)
        {
            ClearCompletedAttempt(scheduleId, sourceSnapshot, request);
            return new PreparedFramePreparationOutcome(
                PreparedFramePreparationStatus.Cancelled,
                null,
                0,
                "Cancelled",
                "Prepared viewport scheduling was superseded or cancelled.");
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            ClearCompletedAttempt(scheduleId, sourceSnapshot, request);
            return new PreparedFramePreparationOutcome(
                PreparedFramePreparationStatus.Failed,
                null,
                0,
                "PreparedViewportSessionFailed",
                exception.Message);
        }
    }

    /// <summary>
    /// Drops a non-published attempt from the dedupe key so a later schedule for the same
    /// (source, request) can retry. Only clears state still owned by this attempt's schedule id.
    /// </summary>
    private void ClearCompletedAttempt(
        long scheduleId,
        SceneSnapshot sourceSnapshot,
        PreparedViewportRequest request)
    {
        lock (_gate)
        {
            if (scheduleId == _scheduleId
                && ReferenceEquals(_activeKeySource, sourceSnapshot)
                && _activeKeyRequest == request)
            {
                _activeKeySource = null;
                _activeKeyRequest = null;
                _activeTask = null;
            }
        }
    }
}