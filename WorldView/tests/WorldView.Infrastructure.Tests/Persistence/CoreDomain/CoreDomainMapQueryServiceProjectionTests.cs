using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using WorldView.Application.Abstractions;
using WorldView.Domain.Maps;
using WorldView.Domain.Objects;
using WorldView.Domain.Persistence;
using WorldView.Domain.Projects;
using WorldView.Infrastructure.Persistence;
using WorldView.Infrastructure.Persistence.CoreDomain;
using WorldView.Infrastructure.Tests.Persistence.Fixtures;
using Xunit;

namespace WorldView.Infrastructure.Tests.Persistence.CoreDomain;

/// <summary>
/// Real-SQLite (:memory:) persistence semantics for the MapSummary.DeclaredExtent
/// projection (WP-MAP-EXTENT-01-P2-FIX). The projection must surface the active
/// immutable revision's extent through the verified authoritative read path, follow
/// undo/redo/branch selection, and fail closed on any persisted-state corruption.
/// Mapping/port-interaction logic is covered separately by the mock test class.
/// </summary>
public sealed class CoreDomainMapQueryServiceProjectionTests : IDisposable
{
    private const long Now = 10_000L;
    private const string ProfileId = "test-mapquery:coordinate-precision-v1";
    private const string SpatialReferenceId = "test-mapquery:local-cartesian-v1";

    private readonly SqliteMemoryDatabase _database = new();
    private readonly SqliteCoreDomainDatabase _core;
    private readonly CoreDomainMapQueryService _query;

    public CoreDomainMapQueryServiceProjectionTests()
    {
        _core = _database.Core;
        _query = new CoreDomainMapQueryService(_core);
    }

    public void Dispose() =>
        _database.DisposeAsync().AsTask().GetAwaiter().GetResult();

    private SqliteConnectionAccess Access() => _database.Access;

    private (ProjectRecord Project, Guid DeclaredMapId, Guid PlainMapId) SeedProjectWithTwoMaps()
    {
        var project = ProjectRules.CreateProject("map-query-seed", Now);
        _core.InsertProject(ProjectCreationPlan.Create(project));

        var declaredMap = CreateMap(project, "map-query-declared");
        var plainMap = CreateMap(project, "map-query-plain");
        SpatialReferenceFixtureSeed.SeedDefinition(Access(), TestSpatialReference(project.ProjectId));
        SpatialReferenceFixtureSeed.SeedBinding(_database.Access,  project.ProjectId, declaredMap, SpatialReferenceId, Now + 2);
        SpatialReferenceFixtureSeed.SeedBinding(_database.Access,  project.ProjectId, plainMap, SpatialReferenceId, Now + 3);

        return (project, declaredMap, plainMap);
    }

    private Guid CreateMap(ProjectRecord project, string name)
    {
        var mapPlan = MapRules.CreateMap(project, name, Now + 1);
        mapPlan = mapPlan with
        {
            Map = mapPlan.Map with { MapSpaceId = Guid.NewGuid().ToString("N") },
        };
        _core.CreateMapStructure(mapPlan);
        return mapPlan.Map.MapId;
    }

    private static SpatialReferenceDefinitionRecord TestSpatialReference(Guid projectId) => new()
    {
        ProjectId = projectId,
        SpatialReferenceId = SpatialReferenceId,
        DefinitionVersion = 1,
        Kind = SpatialReferenceKind.LocalCartesian,
        CoordinateUnit = "world-unit",
        AxisOrder = SpatialAxisOrder.XY,
        Dimension = 2,
        ValidDomainJson = """{"max_x":"1000000","max_y":"1000000","min_x":"-1000000","min_y":"-1000000"}""",
        WrapBehavior = SpatialWrapBehavior.None,
        VerticalReferenceId = null,
        PrecisionProfile = new CoordinatePrecisionProfileRecord
        {
            ProfileId = ProfileId,
            Version = 1,
            CoordinateUnit = "world-unit",
            AxisOrder = SpatialAxisOrder.XY,
            // r10 形状：decimal-fixed/2；坐标族 0..1000 全部通过 B3/B4′。
            NumericRepresentation = "decimal-fixed/2",
            MaximumAbsoluteQuantizationError = 0.05m,
            RoundingMode = MidpointRounding.ToEven,
            MinimumAuthoringTolerance = 0.5m,
            SmallestMeaningfulFeatureSize = 1m,
        },
        DefinitionParametersJson = """{"origin_x":"0","origin_y":"0"}""",
        MeasurementCapabilitiesJson = """{"area":true,"distance":true}""",
        ProvenanceJson = """{"source":"test-fixture"}""",
        DefinitionFingerprint = string.Empty,
        CreatedAtUtcMs = Now + 1,
    };

    private void ExecuteRaw(string sql) =>
        Access().Execute(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            command.ExecuteNonQuery();
            return 0;
        });

    [Fact]
    public async Task DeclaredExtent_ProjectsThroughListAndSingleMapConsistently()
    {
        var (project, declaredMapId, plainMapId) = SeedProjectWithTwoMaps();
        var extent = new MapExtent(-12345678901234567890.12345678m, -20.25m, 100.0000000000000000000000001m, 200.5m);
        var declared = MapInitialStateService.DeclareMapExtent(
            _core, project.ProjectId, declaredMapId,
            ActiveRevisionId(project.ProjectId, declaredMapId), CursorVersion(project.ProjectId, declaredMapId),
            extent, Now + 10);
        Assert.Equal(3, declared.Snapshot.Revision.BaselineSchemaVersion);

        var summaries = await _query.ListMapsAsync(project.ProjectId);
        var declaredSummary = summaries.Single(s => s.MapId == declaredMapId);
        var plainSummary = summaries.Single(s => s.MapId == plainMapId);
        Assert.Equal(extent, declaredSummary.DeclaredExtent);
        Assert.Null(plainSummary.DeclaredExtent);

        var single = await _query.GetMapAsync(project.ProjectId, declaredMapId);
        Assert.NotNull(single);
        Assert.Equal(extent, single!.DeclaredExtent);
        var singlePlain = await _query.GetMapAsync(project.ProjectId, plainMapId);
        Assert.NotNull(singlePlain);
        Assert.Null(singlePlain!.DeclaredExtent);
    }

    [Fact]
    public async Task Undo_ProjectionFollowsParentRevisionExtent()
    {
        var (project, declaredMapId, _) = SeedProjectWithTwoMaps();
        var first = new MapExtent(0m, 0m, 100m, 100m);
        var firstState = MapInitialStateService.DeclareMapExtent(
            _core, project.ProjectId, declaredMapId,
            ActiveRevisionId(project.ProjectId, declaredMapId), CursorVersion(project.ProjectId, declaredMapId),
            first, Now + 10);
        var second = new MapExtent(0m, 0m, 200m, 250m);
        var secondState = MapInitialStateService.DeclareMapExtent(
            _core, project.ProjectId, declaredMapId,
            firstState.Cursor.ActiveRevisionId, firstState.Cursor.CursorVersion,
            second, Now + 11);

        var undone = MapInitialStateService.Undo(
            _core, project.ProjectId, declaredMapId,
            secondState.Cursor.ActiveRevisionId, secondState.Cursor.CursorVersion, Now + 12);
        Assert.Equal(first, undone.Snapshot.Extent);

        var projected = await _query.GetMapAsync(project.ProjectId, declaredMapId);
        Assert.NotNull(projected);
        Assert.Equal(first, projected!.DeclaredExtent);
    }

    [Fact]
    public async Task Redo_ProjectionRestoresChildRevisionExtent()
    {
        var (project, declaredMapId, _) = SeedProjectWithTwoMaps();
        var first = new MapExtent(0m, 0m, 100m, 100m);
        var firstState = MapInitialStateService.DeclareMapExtent(
            _core, project.ProjectId, declaredMapId,
            ActiveRevisionId(project.ProjectId, declaredMapId), CursorVersion(project.ProjectId, declaredMapId),
            first, Now + 10);
        var second = new MapExtent(0m, 0m, 200m, 250m);
        var secondState = MapInitialStateService.DeclareMapExtent(
            _core, project.ProjectId, declaredMapId,
            firstState.Cursor.ActiveRevisionId, firstState.Cursor.CursorVersion,
            second, Now + 11);
        var undone = MapInitialStateService.Undo(
            _core, project.ProjectId, declaredMapId,
            secondState.Cursor.ActiveRevisionId, secondState.Cursor.CursorVersion, Now + 12);

        var redone = MapInitialStateService.Redo(
            _core, project.ProjectId, declaredMapId,
            undone.Cursor.ActiveRevisionId, undone.Cursor.CursorVersion, null, Now + 13);
        Assert.Equal(second, redone.Snapshot.Extent);

        var projected = await _query.GetMapAsync(project.ProjectId, declaredMapId);
        Assert.NotNull(projected);
        Assert.Equal(second, projected!.DeclaredExtent);
    }

    [Fact]
    public async Task SelectRedoChild_ProjectionRestoresSelectedSiblingExtent()
    {
        var (project, declaredMapId, _) = SeedProjectWithTwoMaps();
        var firstExtent = new MapExtent(0m, 0m, 100m, 100m);
        var declared = MapInitialStateService.DeclareMapExtent(
            _core, project.ProjectId, declaredMapId,
            ActiveRevisionId(project.ProjectId, declaredMapId), CursorVersion(project.ProjectId, declaredMapId),
            firstExtent, Now + 10);

        var firstBranchExtent = new MapExtent(-10m, -10m, 110m, 110m);
        var firstBranch = MapInitialStateService.DeclareMapExtent(
            _core, project.ProjectId, declaredMapId,
            declared.Cursor.ActiveRevisionId, declared.Cursor.CursorVersion,
            firstBranchExtent, Now + 11);

        var backToParent = MapInitialStateService.Undo(
            _core, project.ProjectId, declaredMapId,
            firstBranch.Cursor.ActiveRevisionId, firstBranch.Cursor.CursorVersion, Now + 12);
        var siblingExtent = new MapExtent(-50m, -50m, 150m, 150m);
        var sibling = MapInitialStateService.DeclareMapExtent(
            _core, project.ProjectId, declaredMapId,
            backToParent.Cursor.ActiveRevisionId, backToParent.Cursor.CursorVersion,
            siblingExtent, Now + 13);

        var parentAgain = MapInitialStateService.Undo(
            _core, project.ProjectId, declaredMapId,
            sibling.Cursor.ActiveRevisionId, sibling.Cursor.CursorVersion, Now + 14);

        // SelectRedoChild only marks the redo target; the active revision (and therefore the
        // projected extent) stays on the parent until Redo actually advances the cursor.
        var beforeRedo = await _query.GetMapAsync(project.ProjectId, declaredMapId);
        Assert.NotNull(beforeRedo);
        Assert.Equal(firstExtent, beforeRedo!.DeclaredExtent);

        var selectedFirst = MapInitialStateService.SelectRedoChild(
            _core, project.ProjectId, declaredMapId,
            parentAgain.Cursor.ActiveRevisionId, parentAgain.Cursor.CursorVersion,
            firstBranch.Cursor.ActiveRevisionId, Now + 15);
        var redoneFirst = MapInitialStateService.Redo(
            _core, project.ProjectId, declaredMapId,
            selectedFirst.Cursor.ActiveRevisionId, selectedFirst.Cursor.CursorVersion, null, Now + 16);
        Assert.Equal(firstBranchExtent, redoneFirst.Snapshot.Extent);

        var projected = await _query.GetMapAsync(project.ProjectId, declaredMapId);
        Assert.NotNull(projected);
        Assert.Equal(firstBranchExtent, projected!.DeclaredExtent);
    }

    [Fact]
    public async Task TamperedExtentColumn_FailsClosedInsteadOfProjectedValue()
    {
        var (project, declaredMapId, _) = SeedProjectWithTwoMaps();
        var extent = new MapExtent(-12.5m, -20m, 30m, 40m);
        var declared = MapInitialStateService.DeclareMapExtent(
            _core, project.ProjectId, declaredMapId,
            ActiveRevisionId(project.ProjectId, declaredMapId), CursorVersion(project.ProjectId, declaredMapId),
            extent, Now + 10);

        ExecuteRaw("DROP TRIGGER trg_core_map_initial_state_revision_no_update;");
        ExecuteRaw(
            $"UPDATE core_map_initial_state_revision SET extent_min_x = '01' "
            + $"WHERE revision_id = '{declared.Cursor.ActiveRevisionId:D}';");

        await Assert.ThrowsAsync<CoreDomainDataException>(
            () => _query.GetMapAsync(project.ProjectId, declaredMapId));
        await Assert.ThrowsAsync<CoreDomainDataException>(
            () => _query.ListMapsAsync(project.ProjectId));
    }

    [Fact]
    public async Task FingerprintMismatch_FailsClosedThroughProjection()
    {
        var (project, declaredMapId, _) = SeedProjectWithTwoMaps();
        var extent = new MapExtent(0m, 0m, 50m, 60m);
        var declared = MapInitialStateService.DeclareMapExtent(
            _core, project.ProjectId, declaredMapId,
            ActiveRevisionId(project.ProjectId, declaredMapId), CursorVersion(project.ProjectId, declaredMapId),
            extent, Now + 10);

        ExecuteRaw("DROP TRIGGER trg_core_map_initial_state_revision_no_update;");
        ExecuteRaw(
            $"UPDATE core_map_initial_state_revision SET content_fingerprint = '{new string('f', 64)}' "
            + $"WHERE revision_id = '{declared.Cursor.ActiveRevisionId:D}';");

        await Assert.ThrowsAsync<CoreDomainDataException>(
            () => _query.GetMapAsync(project.ProjectId, declaredMapId));
    }

    [Fact]
    public async Task UnknownRevisionVersionOnActiveRevision_FailsClosedThroughProjection()
    {
        var (project, declaredMapId, _) = SeedProjectWithTwoMaps();
        var declared = MapInitialStateService.DeclareMapExtent(
            _core, project.ProjectId, declaredMapId,
            ActiveRevisionId(project.ProjectId, declaredMapId), CursorVersion(project.ProjectId, declaredMapId),
            new MapExtent(0m, 0m, 10m, 10m), Now + 10);
        var state = _core.FindMapInitialStateRevisionState(project.ProjectId, declaredMapId)!;

        // A future/foreign composition version written directly into a persisted row (and the
        // cursor moved onto it) must fail closed through the projection instead of surfacing
        // an unverified extent. The version/shape CHECK only allows {1,2,3}, so injection
        // legitimately requires ignore_check_constraints.
        var foreignRevisionId = Guid.NewGuid();
        ExecuteRaw(
            "PRAGMA ignore_check_constraints = ON; "
            + "INSERT INTO core_map_initial_state_revision (revision_id, project_id, map_id, initial_state_id, "
            + "revision_number, parent_revision_id, baseline_schema_version, content_fingerprint, operation_kind, operation_payload_json, created_at_utc_ms) "
            + $"VALUES ('{foreignRevisionId:D}', '{project.ProjectId:D}', '{declaredMapId:D}', '{state.Cursor.InitialStateId:D}', 2, "
            + $"'{state.Cursor.ActiveRevisionId:D}', 4, '{new string('0', 64)}', 'snapshot_replace', '{{}}', {Now + 30}); "
            + "PRAGMA ignore_check_constraints = OFF;");
        ExecuteRaw(
            $"UPDATE core_map_initial_state_cursor SET active_revision_id = '{foreignRevisionId:D}', "
            + $"cursor_version = cursor_version + 1, updated_at_utc_ms = {Now + 31} "
            + $"WHERE project_id = '{project.ProjectId:D}' AND map_id = '{declaredMapId:D}';");

        await Assert.ThrowsAsync<CoreDomainDataException>(
            () => _query.GetMapAsync(project.ProjectId, declaredMapId));
        await Assert.ThrowsAsync<CoreDomainDataException>(
            () => _query.ListMapsAsync(project.ProjectId));
    }

    [Fact]
    public async Task UnknownOrForeignMap_NeverLeaksAnotherMapsExtent()
    {
        var (project, declaredMapId, plainMapId) = SeedProjectWithTwoMaps();
        var extent = new MapExtent(0m, 0m, 10m, 10m);
        MapInitialStateService.DeclareMapExtent(
            _core, project.ProjectId, declaredMapId,
            ActiveRevisionId(project.ProjectId, declaredMapId), CursorVersion(project.ProjectId, declaredMapId),
            extent, Now + 10);

        Assert.Null(await _query.GetMapAsync(project.ProjectId, Guid.NewGuid()));
        Assert.Null(await _query.GetMapAsync(Guid.NewGuid(), declaredMapId));
        var plain = await _query.GetMapAsync(project.ProjectId, plainMapId);
        Assert.NotNull(plain);
        Assert.Null(plain!.DeclaredExtent);
    }

    private Guid ActiveRevisionId(Guid projectId, Guid mapId) =>
        _core.FindMapInitialStateRevisionState(projectId, mapId)!.Cursor.ActiveRevisionId;

    private long CursorVersion(Guid projectId, Guid mapId) =>
        _core.FindMapInitialStateRevisionState(projectId, mapId)!.Cursor.CursorVersion;
}
