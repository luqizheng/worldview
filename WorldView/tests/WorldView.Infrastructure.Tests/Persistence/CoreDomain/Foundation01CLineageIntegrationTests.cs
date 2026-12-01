using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using WorldView.Application.Bootstrap;
using WorldView.Domain.Assets;
using WorldView.Domain.Geometry;
using WorldView.Domain.Maps;
using WorldView.Domain.Objects;
using WorldView.Domain.Persistence;
using WorldView.Domain.Projects;
using WorldView.Domain.Registry;
using WorldView.Infrastructure.Persistence;
using WorldView.Infrastructure.Tests.Persistence.Fixtures;
using WorldView.Infrastructure.Persistence.CoreDomain;
using Xunit;

namespace WorldView.Infrastructure.Tests.Persistence.CoreDomain;

/// <summary>
/// FOUNDATION-01C §3.6/§7 explicit package-file reopen scenario: a committed v1 parent keeps
/// its original fingerprint while new children write v2 composition with geometry links, and
/// the full lineage (undo, redo and explicit redo-branch selection included) survives opening
/// the same database file through a fresh database instance. Undo/Redo/branch SQL semantics
/// are asserted on isolated SQLite :memory: in Foundation01CLineageIntegrationMemoryTests.
/// </summary>
public sealed class Foundation01CLineageIntegrationTests : IDisposable
{
    private const long Now = 40_000L;
    private const string ProfileId = "test-01c:lineage-precision-v1";
    private const string SpatialReferenceId = "test-01c:lineage-cartesian-v1";

    private readonly string _root;
    private readonly SqlitePackageDatabase _database;
    private readonly SqliteCoreDomainDatabase _core;

    public Foundation01CLineageIntegrationTests()
    {
        _root = Path.Combine(Path.GetTempPath(), $"wv-01c-lineage-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_root);
        _database = (SqlitePackageDatabase)new SqlitePackageDatabaseFactory()
            .CreateForFile(Path.Combine(_root, "project.sqlite"));
        _database.OpenAsync().GetAwaiter().GetResult();
        new ApplicationBootstrapper().InitializeNewDatabaseAsync(_database, DateTimeOffset.UtcNow).GetAwaiter().GetResult();
        _core = new SqliteCoreDomainDatabase(_database);
    }

    public void Dispose()
    {
        _database.DisposeAsync().AsTask().GetAwaiter().GetResult();
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private SqliteConnectionAccess Access() => ((ISqliteConnectionProvider)_database).GetAccess();

    private void ExecuteRaw(string sql) =>
        Access().Execute(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            command.ExecuteNonQuery();
        });

    private string[] ReadLinks(Guid revisionId) =>
        Access().Execute(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = $"""
                SELECT geometry_component_id, asset_id FROM core_map_initial_state_revision_asset
                WHERE revision_id = '{revisionId:D}';
                """;
            using var reader = command.ExecuteReader();
            var rows = new List<string>();
            while (reader.Read())
            {
                rows.Add($"{reader.GetGuid(0):D}|{reader.GetGuid(1):D}");
            }

            return rows.ToArray();
        });

    private sealed record V1Baseline(
        Guid ProjectId,
        Guid MapId,
        Guid InitialStateId,
        Guid RevisionId,
        Guid RoadObjectId,
        string Fingerprint);

    private V1Baseline SeedV1Baseline()
    {
        var project = ProjectRules.CreateProject("01C lineage", Now);
        _core.InsertProject(ProjectCreationPlan.Create(project));
        SpatialReferenceFixtureSeed.SeedDefinition(Access(), TestSpatialReference(project.ProjectId));

        var mapId = Guid.NewGuid();
        var initialStateId = Guid.NewGuid();
        var revisionId = Guid.NewGuid();
        var roadTypeId = _core.FindObjectTypeByTypeKey(project.ProjectId, "road")!.ObjectTypeId;
        var roadObjectId = Guid.NewGuid();
        var registrationId = Guid.NewGuid();

        ExecuteRaw($"""
            INSERT INTO core_map (map_id, project_id, map_space_id, map_name, lifecycle_status, created_at_utc_ms, updated_at_utc_ms)
            VALUES ('{mapId:D}', '{project.ProjectId:D}', '{Guid.NewGuid():D}', '01C lineage', 'active', {Now}, {Now});
            INSERT INTO core_object (object_identity_id, project_id, object_type_id, object_type_schema_version, object_type_semantics_id, sharing_scope, owner_map_id, lifecycle_status, created_at_utc_ms, updated_at_utc_ms)
            VALUES ('{roadObjectId:D}', '{project.ProjectId:D}', '{roadTypeId:D}', 2, 'world-view.object-type.road.v1', 'map_local', '{mapId:D}', 'active', {Now}, {Now});
            INSERT INTO core_map_object_ref (map_object_ref_id, project_id, map_id, object_identity_id, created_at_utc_ms)
            VALUES ('{registrationId:D}', '{project.ProjectId:D}', '{mapId:D}', '{roadObjectId:D}', {Now});
            INSERT INTO core_map_initial_state (initial_state_id, project_id, map_id, created_at_utc_ms)
            VALUES ('{initialStateId:D}', '{project.ProjectId:D}', '{mapId:D}', {Now});
            """);

        SpatialReferenceFixtureSeed.SeedBinding(((ISqliteConnectionProvider)_database).GetAccess(),  project.ProjectId, mapId, SpatialReferenceId, Now + 1);

        var member = new InitialObjectRecord
        {
            ProjectId = project.ProjectId,
            MapId = mapId,
            InitialStateId = initialStateId,
            RevisionId = revisionId,
            ObjectIdentityId = roadObjectId,
            MembershipPayloadJson = """{"geometry_components":[]}""",
            PlacementPayloadJson = null,
            PlacementSchemaVersion = null,
            CreatedAtUtcMs = Now,
        };
        var fingerprint = InitialStateFingerprint.ComputeV1(1, [member]);

        ExecuteRaw($"""
            INSERT INTO core_map_initial_state_revision (revision_id, project_id, map_id, initial_state_id, revision_number, parent_revision_id, baseline_schema_version, content_fingerprint, operation_kind, operation_payload_json, created_at_utc_ms)
            VALUES ('{revisionId:D}', '{project.ProjectId:D}', '{mapId:D}', '{initialStateId:D}', 0, NULL, 1, '{fingerprint}', NULL, NULL, {Now});
            INSERT INTO core_map_initial_state_revision_member (project_id, map_id, initial_state_id, revision_id, object_identity_id, initial_membership_payload_json, initial_placement_payload_json, initial_placement_schema_version, created_at_utc_ms)
            VALUES ('{project.ProjectId:D}', '{mapId:D}', '{initialStateId:D}', '{revisionId:D}', '{roadObjectId:D}', '{member.MembershipPayloadJson}', NULL, NULL, {Now});
            INSERT INTO core_map_initial_state_cursor (project_id, map_id, initial_state_id, active_revision_id, selected_redo_child_revision_id, cursor_version, updated_at_utc_ms)
            VALUES ('{project.ProjectId:D}', '{mapId:D}', '{initialStateId:D}', '{revisionId:D}', NULL, 0, {Now});
            """);

        return new V1Baseline(project.ProjectId, mapId, initialStateId, revisionId, roadObjectId, fingerprint);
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
        CreatedAtUtcMs = Now,
    };

    private sealed record PublishedPoi(Guid RevisionId, Guid ComponentId, Guid AssetId);

    private PublishedPoi PublishPoi(Guid projectId, Guid mapId, int marker)
    {
        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new
        {
            format_id = GeometryAssetEnvelope.FormatId,
            format_version = 1,
            spatial_reference_id = SpatialReferenceId,
            axis_order = "XY",
            unit = "world-unit",
            coordinate_precision_profile_id = ProfileId,
            geometry_family = "point",
            dimension = GeometryRules.SupportedDimension,
            body = new double[] { marker, marker },
        }));
        var hash = AssetRules.Sha256Hex(bytes);
        var asset = AssetService.RegisterAsset(
            _core, projectId, Guid.NewGuid(), hash, bytes.LongLength,
            "application/json", "1", Now + 2);
        _core.MarkAssetVerified(
            projectId,
            asset.AssetId,
            AssetByteDigest.MeasureAsync(new MemoryStream(bytes)).GetAwaiter().GetResult(),
            Now + 3);
        _core.RecordAssetEnvelopeValidation(
            projectId, asset.AssetId, GeometryEnvelopeValidator.Validate(bytes, TestPrecisionEnvelopeProfile.Create("test-01c:lineage-precision-v1")), Now + 3);

        var componentId = GeometryRules.NewComponentId();
        var membershipJson = CanonicalJson.Canonicalize(JsonSerializer.Serialize(new
        {
            geometry_components = new[]
            {
                new
                {
                    geometry_component_id = componentId.ToString("D"),
                    geometry_role = "location",
                    geometry_family = "point",
                    dimension = GeometryRules.SupportedDimension,
                    coordinate_context_id = SpatialReferenceId,
                    child_context = new { },
                    asset_id = asset.AssetId.ToString("D"),
                    content_hash = hash,
                    spatial_reference_id = SpatialReferenceId,
                    geometry_schema_version = 1,
                    provenance = """{"source_kind":"authored"}""",
                    validity_metadata = """{"status":"valid","validation_profile_id":"v1","issue_codes":[]}""",
                },
            },
        }));

        var allocation = ObjectIdReservationService.ReserveByTypeKey(
            _core, projectId, "point_of_interest", null, Now + 4);
        var bound = ObjectIdReservationService.Bind(
            _core, projectId, allocation.Reservation.ReservationId,
            ObjectSharingScope.MapLocal, mapId, Now + 5);
        var identityId = bound.ObjectIdentityId!.Value;

        ObjectCreationService.InsertObject(
            _core,
            projectId,
            allocation.Reservation.ReservationId,
            new ObjectDefinitionRecord
            {
                ProjectId = projectId,
                ObjectIdentityId = identityId,
                DefinitionSchemaVersion = BuiltinObjectTypes.DescriptorSchemaVersion,
                DefinitionPayloadJson = """{"canonical_name":"Spring","poi_category":"natural_feature"}""",
                DefinitionHash = string.Empty,
                UpdatedAtUtcMs = Now + 6,
            },
            new MapObjectRegistration
            {
                MapObjectRefId = Guid.NewGuid(),
                MapId = mapId,
            },
            new InitialObjectMembership { MembershipPayloadJson = membershipJson },
            Now + 6);

        var state = _core.FindMapInitialStateRevisionState(projectId, mapId)!;
        return new PublishedPoi(state.Cursor.ActiveRevisionId, componentId, asset.AssetId);
    }

    [Fact]
    public async Task MixedV1ToV2Lineage_SurvivesPackageFileReopen_PreserveExactLinks()
    {
        var baseline = SeedV1Baseline();
        var firstChild = PublishPoi(baseline.ProjectId, baseline.MapId, 1);

        // Undo, Redo and a branched redo-branch selection complete the lineage history.
        var firstChildState = _core.FindMapInitialStateRevisionState(baseline.ProjectId, baseline.MapId)!;
        var undone = MapInitialStateService.Undo(
            _core, baseline.ProjectId, baseline.MapId,
            firstChildState.Cursor.ActiveRevisionId, firstChildState.Cursor.CursorVersion, Now + 10);
        Assert.Equal(baseline.RevisionId, undone.Cursor.ActiveRevisionId);
        var redone = MapInitialStateService.Redo(
            _core, baseline.ProjectId, baseline.MapId,
            undone.Cursor.ActiveRevisionId, undone.Cursor.CursorVersion, null, Now + 11);
        Assert.Equal(firstChild.RevisionId, redone.Cursor.ActiveRevisionId);
        var secondUndone = MapInitialStateService.Undo(
            _core, baseline.ProjectId, baseline.MapId,
            redone.Cursor.ActiveRevisionId, redone.Cursor.CursorVersion, Now + 12);
        Assert.Equal(baseline.RevisionId, secondUndone.Cursor.ActiveRevisionId);
        var secondChild = PublishPoi(baseline.ProjectId, baseline.MapId, 2);
        Assert.NotEqual(firstChild.RevisionId, secondChild.RevisionId);
        var secondChildState = _core.FindMapInitialStateRevisionState(baseline.ProjectId, baseline.MapId)!;
        var branchParent = MapInitialStateService.Undo(
            _core, baseline.ProjectId, baseline.MapId,
            secondChildState.Cursor.ActiveRevisionId, secondChildState.Cursor.CursorVersion, Now + 13);
        Assert.Equal(2, branchParent.RedoChildren.Count);
        var selected = MapInitialStateService.SelectRedoChild(
            _core, baseline.ProjectId, baseline.MapId,
            branchParent.Cursor.ActiveRevisionId, branchParent.Cursor.CursorVersion,
            firstChild.RevisionId, Now + 14);
        Assert.Equal(firstChild.RevisionId, selected.Cursor.SelectedRedoChildRevisionId);
        var selectedRedo = MapInitialStateService.Redo(
            _core, baseline.ProjectId, baseline.MapId,
            selected.Cursor.ActiveRevisionId, selected.Cursor.CursorVersion, null, Now + 15);
        Assert.Equal(firstChild.RevisionId, selectedRedo.Cursor.ActiveRevisionId);

        // Reopen the same package file through a fresh database instance and resolve again.
        await using var reopened = new SqlitePackageDatabase(Path.Combine(_root, "project.sqlite"));
        await reopened.OpenAsync();
        var reopenedCore = new SqliteCoreDomainDatabase(reopened);
        var reopenedState = reopenedCore.FindMapInitialStateRevisionState(baseline.ProjectId, baseline.MapId)!;
        Assert.Equal(firstChild.RevisionId, reopenedState.Cursor.ActiveRevisionId);
        Assert.Equal(
            new[] { $"{firstChild.ComponentId:D}|{firstChild.AssetId:D}" },
            ReadLinks(reopenedState.Cursor.ActiveRevisionId));
        Assert.Equal(baseline.Fingerprint, reopenedCore.FindMapInitialStateRevisionSnapshot(
            baseline.ProjectId, baseline.MapId, baseline.RevisionId)!.Revision.ContentFingerprint);
    }
}
