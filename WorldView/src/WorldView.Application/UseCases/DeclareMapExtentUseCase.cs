using System;
using WorldView.Domain.Maps;
using WorldView.Domain.Objects;
using WorldView.Domain.Persistence;

namespace WorldView.Application.UseCases;

/// <summary>
/// Application boundary for declaring/changing a Map Extent. It owns the user-facing no-op
/// rule for an identical re-declaration; Domain remains the authority for revision semantics.
/// </summary>
public sealed record DeclareMapExtentRequest
{
    public required Guid ProjectId { get; init; }
    public required Guid MapId { get; init; }
    public required Guid ExpectedActiveRevisionId { get; init; }
    public required long ExpectedCursorVersion { get; init; }
    public required MapExtent Extent { get; init; }
}

public sealed class DeclareMapExtentUseCase(
    ICoreDomainDatabase database,
    TimeProvider? timeProvider = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public MapInitialStateRevisionState Execute(DeclareMapExtentRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Extent);

        var state = MapInitialStateService.ReadActiveState(database, request.ProjectId, request.MapId);
        if (state.Cursor.ActiveRevisionId != request.ExpectedActiveRevisionId
            || state.Cursor.CursorVersion != request.ExpectedCursorVersion)
        {
            throw new CoreDomainConflictException(
                "Initial State cursor changed before the Map Extent declaration was applied.");
        }

        MapExtentRules.Validate(request.Extent);
        if (Equals(state.Snapshot.Extent, request.Extent))
        {
            return state;
        }

        var nowUtcMs = _timeProvider.GetUtcNow().ToUnixTimeMilliseconds();
        return MapInitialStateService.DeclareMapExtent(
            database,
            request.ProjectId,
            request.MapId,
            request.ExpectedActiveRevisionId,
            request.ExpectedCursorVersion,
            request.Extent,
            nowUtcMs);
    }
}
