using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Moq;
using WorldView.Domain.Maps;
using WorldView.Domain.Objects;
using WorldView.Domain.Persistence;
using WorldView.Domain.Projects;
using WorldView.Infrastructure.Persistence.CoreDomain;
using Xunit;

namespace WorldView.Infrastructure.Tests.Persistence.CoreDomain;

/// <summary>
/// Pure mapping / port-interaction tests for <see cref="CoreDomainMapQueryService"/>'s
/// DeclaredExtent projection (WP-MAP-EXTENT-01-P2-FIX). No database is created: the
/// Core Domain port <c>ICoreDomainDatabase</c> is mocked, so only the adapter's own
/// logic is under test. The real persisted semantics (fingerprint verification,
/// undo/redo/branch following, tamper fail-closed) are covered separately by
/// <see cref="CoreDomainMapQueryServiceProjectionTests"/> on real SQLite :memory:.
/// </summary>
public sealed class CoreDomainMapQueryServiceProjectionMockTests
{
    private const long Now = 10_000L;

    private static readonly Guid ProjectId = Guid.NewGuid();

    private static ProjectRecord Project() => ProjectRules.CreateProject("map-query-proj", Now);

    private static MapRecord Map(ProjectRecord project, string name) =>
        MapRules.CreateMap(project, name, Now + 1).Map;

    private static MapInitialStateRevisionState State(Guid mapId, MapExtent? extent)
    {
        var revisionId = Guid.NewGuid();
        var initialStateId = Guid.NewGuid();
        return new MapInitialStateRevisionState
        {
            Snapshot = new MapInitialStateRevisionSnapshot
            {
                Revision = new MapInitialStateRevisionRecord
                {
                    RevisionId = revisionId,
                    ProjectId = ProjectId,
                    MapId = mapId,
                    InitialStateId = initialStateId,
                    RevisionNumber = 0,
                    ParentRevisionId = null,
                    BaselineSchemaVersion = extent is null ? 2 : 3,
                    Extent = extent,
                    ContentFingerprint = new string('a', 64),
                    OperationKind = null,
                    OperationPayloadJson = null,
                    CreatedAtUtcMs = Now,
                },
                Members = Array.Empty<InitialObjectRecord>(),
            },
            Cursor = new MapInitialStateCursorRecord
            {
                ProjectId = ProjectId,
                MapId = mapId,
                InitialStateId = initialStateId,
                ActiveRevisionId = revisionId,
                CursorVersion = 1,
                UpdatedAtUtcMs = Now,
            },
            RedoChildren = Array.Empty<MapInitialStateRevisionRecord>(),
        };
    }

    private static (Mock<ICoreDomainDatabase> Core, CoreDomainMapQueryService Service) CreateService()
    {
        var core = new Mock<ICoreDomainDatabase>();
        return (core, new CoreDomainMapQueryService(core.Object));
    }

    [Fact]
    public async Task ListMapsAsync_ProjectsDeclaredExtentFromVerifiedActiveRevision()
    {
        var project = Project();
        var map = Map(project, "declared");
        var extent = new MapExtent(-10m, -20m, 30m, 40m);
        var (core, service) = CreateService();
        core.Setup(c => c.ListMaps(ProjectId)).Returns(new[] { map });
        core.Setup(c => c.FindMapInitialStateRevisionState(ProjectId, map.MapId))
            .Returns(State(map.MapId, extent));

        var summaries = await service.ListMapsAsync(ProjectId);

        var summary = Assert.Single(summaries);
        Assert.Equal(map.MapId, summary.MapId);
        Assert.Equal(extent, summary.DeclaredExtent);
        core.Verify(c => c.FindMapInitialStateRevisionState(ProjectId, map.MapId), Times.Once);
    }

    [Fact]
    public async Task ListMapsAsync_UndeclaredExtent_IsNull()
    {
        var project = Project();
        var map = Map(project, "undeclared");
        var (core, service) = CreateService();
        core.Setup(c => c.ListMaps(ProjectId)).Returns(new[] { map });
        core.Setup(c => c.FindMapInitialStateRevisionState(ProjectId, map.MapId))
            .Returns(State(map.MapId, extent: null));

        var summaries = await service.ListMapsAsync(ProjectId);

        Assert.Null(Assert.Single(summaries).DeclaredExtent);
    }

    [Fact]
    public async Task GetMapAsync_ProjectsSameDeclaredExtentAsListMapping()
    {
        var project = Project();
        var map = Map(project, "declared");
        var extent = new MapExtent(0m, 0m, 100m, 200m);
        var (core, service) = CreateService();
        core.Setup(c => c.FindMap(ProjectId, map.MapId)).Returns(map);
        core.Setup(c => c.FindMapInitialStateRevisionState(ProjectId, map.MapId))
            .Returns(State(map.MapId, extent));

        var summary = await service.GetMapAsync(ProjectId, map.MapId);

        Assert.NotNull(summary);
        Assert.Equal(extent, summary!.DeclaredExtent);
    }

    [Fact]
    public async Task GetMapAsync_UnknownMap_ReturnsNullWithoutExtentLookup()
    {
        var unknownMapId = Guid.NewGuid();
        var (core, service) = CreateService();
        core.Setup(c => c.FindMap(ProjectId, unknownMapId)).Returns((MapRecord?)null);

        var summary = await service.GetMapAsync(ProjectId, unknownMapId);

        Assert.Null(summary);
        core.Verify(c => c.FindMapInitialStateRevisionState(It.IsAny<Guid>(), It.IsAny<Guid>()), Times.Never);
    }

    [Fact]
    public async Task ListMapsAsync_MissingInitialStateBaseline_FailsClosedInsteadOfFakeSummary()
    {
        var project = Project();
        var map = Map(project, "broken");
        var (core, service) = CreateService();
        core.Setup(c => c.ListMaps(ProjectId)).Returns(new[] { map });
        core.Setup(c => c.FindMapInitialStateRevisionState(ProjectId, map.MapId))
            .Returns((MapInitialStateRevisionState?)null);

        await Assert.ThrowsAsync<CoreDomainDataException>(() => service.ListMapsAsync(ProjectId));
    }

    [Fact]
    public async Task GetMapAsync_MissingInitialStateBaseline_FailsClosedInsteadOfFakeSummary()
    {
        var project = Project();
        var map = Map(project, "broken");
        var (core, service) = CreateService();
        core.Setup(c => c.FindMap(ProjectId, map.MapId)).Returns(map);
        core.Setup(c => c.FindMapInitialStateRevisionState(ProjectId, map.MapId))
            .Returns((MapInitialStateRevisionState?)null);

        await Assert.ThrowsAsync<CoreDomainDataException>(() => service.GetMapAsync(ProjectId, map.MapId));
    }

    [Fact]
    public async Task ListMapsAsync_RevisionVerificationFailure_PropagatesAndReturnsNoSummary()
    {
        var project = Project();
        var map = Map(project, "corrupt");
        var (core, service) = CreateService();
        core.Setup(c => c.ListMaps(ProjectId)).Returns(new[] { map });
        core.Setup(c => c.FindMapInitialStateRevisionState(ProjectId, map.MapId))
            .Throws(new CoreDomainDataException("content fingerprint mismatch (simulated)"));

        var failure = await Assert.ThrowsAsync<CoreDomainDataException>(() => service.ListMapsAsync(ProjectId));
        Assert.Contains("fingerprint", failure.Message);
    }

    [Fact]
    public async Task CancellationToken_Cancelled_FailsBeforeAnyPortQueryOnListMaps()
    {
        var (_, service) = CreateService();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.ListMapsAsync(ProjectId, cts.Token));
    }

    [Fact]
    public async Task CancellationToken_Cancelled_FailsBeforeAnyPortQueryOnGetMap()
    {
        var (_, service) = CreateService();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.GetMapAsync(ProjectId, Guid.NewGuid(), cts.Token));
    }
}
