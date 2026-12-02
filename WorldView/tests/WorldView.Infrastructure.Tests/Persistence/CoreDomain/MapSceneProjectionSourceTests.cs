using System;
using WorldView.Application.UseCases;
using WorldView.Domain.Maps;
using WorldView.Domain.Objects;
using WorldView.Domain.Persistence;
using WorldView.Domain.Projects;
using WorldView.Infrastructure.Tests.Persistence.Fixtures;
using Xunit;

namespace WorldView.Infrastructure.Tests.Persistence.CoreDomain;

public sealed class MapSceneProjectionSourceTests : IDisposable
{
    private readonly SqliteMemoryDatabase _database = new();

    public MapSceneProjectionSourceTests() => _ = _database.Core;

    public void Dispose() => _database.DisposeAsync().AsTask().GetAwaiter().GetResult();

    [Fact]
    public void ReadsEmptyMapWithDistinctMapRevisionAndSpatialReferenceIdentities()
    {
        var core = _database.Core;
        var project = ProjectRules.CreateProject("Scene source", nowUtcMs: 1);
        core.InsertProject(ProjectCreationPlan.Create(project));
        var created = MapService.CreateMap(core, project.ProjectId, "Map", nowUtcMs: 2);

        var stateBefore = MapInitialStateService.ReadActiveState(core, project.ProjectId, created.Map.MapId);
        var mapBefore = core.FindMap(project.ProjectId, created.Map.MapId)!;

        var source = ReadMapSceneProjectionSourceUseCase.Execute(core, project.ProjectId, created.Map.MapId);

        Assert.Equal(project.ProjectId, source.ProjectId);
        Assert.Equal(created.Map.MapId, source.MapId);
        Assert.Equal(mapBefore.MapSpaceId, source.MapSpaceId);
        Assert.Equal(stateBefore.Snapshot.Revision.RevisionId, source.MapInitialStateIdentity.RevisionId);
        Assert.Equal(stateBefore.Cursor.CursorVersion, source.CursorVersion);
        Assert.Equal(mapBefore.SpatialReferenceId, source.SpatialReferenceIdentity.SpatialReferenceId);
        Assert.Equal(source.SpatialReference.DefinitionFingerprint, source.SpatialReferenceIdentity.DefinitionFingerprint);
        Assert.Null(source.SpatialReference.PrecisionProfile);
        Assert.Null(source.DeclaredExtent);
        Assert.Empty(source.Members);
    }

    [Fact]
    public void RejectsUnknownOrCrossProjectMapBeforeProducingSourceIdentity()
    {
        var core = _database.Core;
        var project = ProjectRules.CreateProject("Scene source", nowUtcMs: 1);
        core.InsertProject(ProjectCreationPlan.Create(project));

        Assert.Throws<CoreDomainConflictException>(
            () => ReadMapSceneProjectionSourceUseCase.Execute(core, project.ProjectId, Guid.NewGuid()));
        Assert.Throws<ArgumentException>(
            () => ReadMapSceneProjectionSourceUseCase.Execute(core, Guid.Empty, Guid.NewGuid()));
    }
}
