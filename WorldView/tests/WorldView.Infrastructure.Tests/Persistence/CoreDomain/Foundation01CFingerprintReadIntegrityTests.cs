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
using WorldView.Infrastructure.Persistence.CoreDomain;
using Xunit;

namespace WorldView.Infrastructure.Tests.Persistence.CoreDomain;

/// <summary>
/// FOUNDATION-01C §3.6 read-path fingerprint contract (closure remediation): every revision
/// snapshot / active-state resolution recomputes the content fingerprint from the committed
/// member rows using the revision's OWN persisted baseline_schema_version and compares it with
/// content_fingerprint. Legal v1/v2/mixed-chain data reads succeed; tampered membership,
/// tampered placement, a fingerprint/algorithm-version mismatch, or an unsupported stored
/// version fail closed through the real public read entry points
/// (<c>MapInitialStateService.ReadRevisionSnapshot</c>, <c>ReadActiveState</c> and the
/// low-level adapter methods they delegate to).
/// </summary>
public sealed class Foundation01CFingerprintReadIntegrityTests : IDisposable
{
    private const long Now = 50_000L;
    private const string ProfileId = "test-01c:fingerprint-precision-v1";
    private const string SpatialReferenceId = "test-01c:fingerprint-cartesian-v1";

    private readonly string _root;
    private readonly SqlitePackageDatabase _database;
    private readonly SqliteCoreDomainDatabase _core;

    public Foundation01CFingerprintReadIntegrityTests()
    {
        _root = Path.Combine(Path.GetTempPath(), $"wv-01c-fp-{Guid.NewGuid():N}");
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
        try { Directory.Delete(_root, recursive: true); }
        catch (IOException) { }
    }

    private void ExecuteRaw(string sql) =>
        ((ISqliteConnectionProvider)_database).GetAccess().Execute(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            command.ExecuteNonQuery();
        });

    private sealed record MixedChainSeed(
        ProjectRecord Project,
        Guid MapId,
        Guid V1RevisionId,
        Guid V2RevisionId,
        Guid ObjectId);

    /// <summary>
    /// A committed v1 revision zero (no geometry manifests, v1 fingerprint) with a committed v2
    /// child carrying a real POI geometry manifest — the mixed lineage §3.6 requires to be
    /// verified per revision with its own stored version.
    /// </summary>
    private MixedChainSeed SeedMixedChain()
    {
        var project = ProjectRules.CreateProject("01C fingerprint", Now);
        _core.InsertProject(ProjectCreationPlan.Create(project));
        _ = SpatialReferenceService.RegisterDefinition(_core, TestSpatialReference(project.ProjectId));

        var mapId = Guid.NewGuid();
        var initialStateId = Guid.NewGuid();
        var revisionId = Guid.NewGuid();
        var roadTypeId = _core.FindObjectTypeByTypeKey(project.ProjectId, "road")!.ObjectTypeId;
        var roadObjectId = Guid.NewGuid();
        var registrationId = Guid.NewGuid();

        ExecuteRaw($"""
            INSERT INTO core_map (map_id, project_id, map_space_id, map_name, lifecycle_status, created_at_utc_ms, updated_at_utc_ms)
            VALUES ('{mapId:D}', '{project.ProjectId:D}', '{Guid.NewGuid():D}', '01C fingerprint', 'active', {Now}, {Now});
            INSERT INTO core_object (object_identity_id, project_id, object_type_id, object_type_schema_version, object_type_semantics_id, sharing_scope, owner_map_id, lifecycle_status, created_at_utc_ms, updated_at_utc_ms)
            VALUES ('{roadObjectId:D}', '{project.ProjectId:D}', '{roadTypeId:D}', 2, 'world-view.object-type.road.v1', 'map_local', '{mapId:D}', 'active', {Now}, {Now});
            INSERT INTO core_map_object_ref (map_object_ref_id, project_id, map_id, object_identity_id, created_at_utc_ms)
            VALUES ('{registrationId:D}', '{project.ProjectId:D}', '{mapId:D}', '{roadObjectId:D}', {Now});
            INSERT INTO core_map_initial_state (initial_state_id, project_id, map_id, created_at_utc_ms)
            VALUES ('{initialStateId:D}', '{project.ProjectId:D}', '{mapId:D}', {Now});
            """);

        _ = MapSpatialReferenceService.BindInitial(
            _core, project.ProjectId, mapId, SpatialReferenceId, Now + 1);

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
        var v1Fingerprint = InitialStateFingerprint.ComputeV1(1, [member]);

        ExecuteRaw($"""
            INSERT INTO core_map_initial_state_revision (revision_id, project_id, map_id, initial_state_id, revision_number, parent_revision_id, baseline_schema_version, content_fingerprint, operation_kind, operation_payload_json, created_at_utc_ms)
            VALUES ('{revisionId:D}', '{project.ProjectId:D}', '{mapId:D}', '{initialStateId:D}', 0, NULL, 1, '{v1Fingerprint}', NULL, NULL, {Now});
            INSERT INTO core_map_initial_state_revision_member (project_id, map_id, initial_state_id, revision_id, object_identity_id, initial_membership_payload_json, initial_placement_payload_json, initial_placement_schema_version, created_at_utc_ms)
            VALUES ('{project.ProjectId:D}', '{mapId:D}', '{initialStateId:D}', '{revisionId:D}', '{roadObjectId:D}', '{member.MembershipPayloadJson}', NULL, NULL, {Now});
            INSERT INTO core_map_initial_state_cursor (project_id, map_id, initial_state_id, active_revision_id, selected_redo_child_revision_id, cursor_version, updated_at_utc_ms)
            VALUES ('{project.ProjectId:D}', '{mapId:D}', '{initialStateId:D}', '{revisionId:D}', NULL, 0, {Now});
            """);

        // Append the v2 child through the formal one-step POI publication path.
        var v2RevisionId = PublishPoiWithPlacement(project.ProjectId, mapId, out var poiObjectId);

        return new MixedChainSeed(project, mapId, revisionId, v2RevisionId, poiObjectId);
    }

    private Guid PublishPoiWithPlacement(Guid projectId, Guid mapId, out Guid objectId)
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
            body = new double[] { 7, 8 },
        }));
        var hash = AssetRules.Sha256Hex(bytes);
        var asset = AssetService.RegisterAsset(
            _core, projectId, Guid.NewGuid(), hash, bytes.LongLength,
            "application/json", "1", Now + 2);
        _core.MarkAssetVerified(
            projectId, asset.AssetId,
            AssetByteDigest.MeasureAsync(new MemoryStream(bytes)).GetAwaiter().GetResult(), Now + 3);
        _core.RecordAssetEnvelopeValidation(
            projectId, asset.AssetId, GeometryEnvelopeValidator.Validate(bytes), Now + 3);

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
        objectId = bound.ObjectIdentityId!.Value;

        ObjectCreationService.InsertObject(
            _core, projectId, allocation.Reservation.ReservationId,
            new ObjectDefinitionRecord
            {
                ProjectId = projectId,
                ObjectIdentityId = objectId,
                DefinitionSchemaVersion = BuiltinObjectTypes.DescriptorSchemaVersion,
                DefinitionPayloadJson = """{"canonical_name":"Spring","poi_category":"natural_feature"}""",
                DefinitionHash = string.Empty,
                UpdatedAtUtcMs = Now + 6,
            },
            new MapObjectRegistration { MapObjectRefId = Guid.NewGuid(), MapId = mapId },
            new InitialObjectMembership
            {
                MembershipPayloadJson = membershipJson,
                PlacementPayloadJson = """{"x":7,"y":8}""",
                PlacementSchemaVersion = 1,
            },
            Now + 6);

        return _core.FindMapInitialStateRevisionState(projectId, mapId)!.Cursor.ActiveRevisionId;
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
            NumericRepresentation = "decimal",
            MaximumAbsoluteQuantizationError = 0.000001m,
            RoundingMode = MidpointRounding.ToEven,
            MinimumAuthoringTolerance = 0.001m,
            SmallestMeaningfulFeatureSize = 0.01m,
        },
        DefinitionParametersJson = """{"origin_x":"0","origin_y":"0"}""",
        MeasurementCapabilitiesJson = """{"area":true,"distance":true}""",
        ProvenanceJson = """{"source":"test-fixture"}""",
        DefinitionFingerprint = string.Empty,
        CreatedAtUtcMs = Now,
    };

    /// <summary>
    /// Snapshot resolution (Domain + adapter entry points) must fail closed for the corrupted
    /// revision. ReadActiveState additionally fails only when the corrupted revision is the one
    /// the cursor points at (it verifies the active revision, not the whole tree).
    /// </summary>
    private void AssertSnapshotReadsFail(MixedChainSeed seed, Guid revisionId, bool activeStateFails)
    {
        Assert.Throws<CoreDomainDataException>(() =>
            MapInitialStateService.ReadRevisionSnapshot(_core, seed.Project.ProjectId, seed.MapId, revisionId));
        Assert.Throws<CoreDomainDataException>(() =>
            _core.FindMapInitialStateRevisionSnapshot(seed.Project.ProjectId, seed.MapId, revisionId));

        if (activeStateFails)
        {
            Assert.Throws<CoreDomainDataException>(() =>
                MapInitialStateService.ReadActiveState(_core, seed.Project.ProjectId, seed.MapId));
            Assert.Throws<CoreDomainDataException>(() =>
                _core.FindMapInitialStateRevisionState(seed.Project.ProjectId, seed.MapId));
        }
        else
        {
            // The cursor points at the untampered v2 revision; active-state resolution stays legal.
            _ = MapInitialStateService.ReadActiveState(_core, seed.Project.ProjectId, seed.MapId);
        }
    }

    private void AssertAllPublicReadEntriesSucceed(MixedChainSeed seed, Guid revisionId)
    {
        var viaDomain = MapInitialStateService.ReadRevisionSnapshot(
            _core, seed.Project.ProjectId, seed.MapId, revisionId);
        Assert.Equal(revisionId, viaDomain.Revision.RevisionId);
        var viaAdapter = _core.FindMapInitialStateRevisionSnapshot(
            seed.Project.ProjectId, seed.MapId, revisionId);
        Assert.Equal(viaDomain.Revision.ContentFingerprint, viaAdapter.Revision.ContentFingerprint);

        var active = MapInitialStateService.ReadActiveState(_core, seed.Project.ProjectId, seed.MapId);
        Assert.NotEmpty(active.RedoChildren.Append(active.Snapshot.Revision).ToList());
    }

    [Fact]
    public void MixedChain_V1Parent_V2Child_BothEndsReadSuccessfully()
    {
        var seed = SeedMixedChain();

        var v1 = MapInitialStateService.ReadRevisionSnapshot(
            _core, seed.Project.ProjectId, seed.MapId, seed.V1RevisionId);
        Assert.Equal(1, v1.Revision.BaselineSchemaVersion);

        var v2 = MapInitialStateService.ReadRevisionSnapshot(
            _core, seed.Project.ProjectId, seed.MapId, seed.V2RevisionId);
        Assert.Equal(2, v2.Revision.BaselineSchemaVersion);

        // Each revision's fingerprint is re-derivable with its own stored version.
        Assert.Equal(
            v1.Revision.ContentFingerprint,
            InitialStateFingerprint.ComputeV1(v1.Revision.BaselineSchemaVersion, v1.Members));
        Assert.Equal(
            v2.Revision.ContentFingerprint,
            InitialStateFingerprint.Compute(v2.Revision.BaselineSchemaVersion, v2.Members));

        // The active cursor points at the v2 child; the full public read path succeeds.
        var active = MapInitialStateService.ReadActiveState(_core, seed.Project.ProjectId, seed.MapId);
        Assert.Equal(seed.V2RevisionId, active.Cursor.ActiveRevisionId);

        AssertAllPublicReadEntriesSucceed(seed, seed.V1RevisionId);
        AssertAllPublicReadEntriesSucceed(seed, seed.V2RevisionId);
    }

    [Fact]
    public void V1MembershipTampered_ReadFailsClosed()
    {
        var seed = SeedMixedChain();
        ExecuteRaw("DROP TRIGGER trg_core_map_initial_state_revision_member_no_update;");
        ExecuteRaw(
            $"UPDATE core_map_initial_state_revision_member SET initial_membership_payload_json = '{{\"side\":\"tampered\"}}' "
            + $"WHERE revision_id = '{seed.V1RevisionId:D}';");
        AssertSnapshotReadsFail(seed, seed.V1RevisionId, activeStateFails: false);
    }

    [Fact]
    public void V2MembershipTampered_ReadFailsClosed()
    {
        var seed = SeedMixedChain();
        ExecuteRaw("DROP TRIGGER trg_core_map_initial_state_revision_member_no_update;");
        ExecuteRaw(
            $"UPDATE core_map_initial_state_revision_member SET initial_membership_payload_json = '{{\"geometry_components\":[]}}' "
            + $"WHERE revision_id = '{seed.V2RevisionId:D}';");
        AssertSnapshotReadsFail(seed, seed.V2RevisionId, activeStateFails: true);
    }

    [Fact]
    public void V2PlacementTampered_ReadFailsClosed()
    {
        var seed = SeedMixedChain();
        ExecuteRaw("DROP TRIGGER trg_core_map_initial_state_revision_member_no_update;");
        ExecuteRaw(
            $"UPDATE core_map_initial_state_revision_member SET initial_placement_payload_json = '{{\"x\":99,\"y\":99}}' "
            + $"WHERE revision_id = '{seed.V2RevisionId:D}' AND object_identity_id = '{seed.ObjectId:D}';");
        AssertSnapshotReadsFail(seed, seed.V2RevisionId, activeStateFails: true);
    }

    [Fact]
    public void V2ActiveStateMembershipTampered_ActiveStateReadFailsClosed()
    {
        var seed = SeedMixedChain();
        Assert.Equal(seed.V2RevisionId,
            _core.FindMapInitialStateRevisionState(seed.Project.ProjectId, seed.MapId)!.Cursor.ActiveRevisionId);
        ExecuteRaw("DROP TRIGGER trg_core_map_initial_state_revision_member_no_update;");
        ExecuteRaw(
            $"UPDATE core_map_initial_state_revision_member SET initial_membership_payload_json = '{{}}' "
            + $"WHERE revision_id = '{seed.V2RevisionId:D}';");
        AssertSnapshotReadsFail(seed, seed.V2RevisionId, activeStateFails: true);
    }

    [Fact]
    public void FingerprintMismatch_WithIntactGeometryLinks_ReadFailsClosed()
    {
        var seed = SeedMixedChain();

        // Geometry link rows stay exactly correct; only content_fingerprint drifts (a valid
        // 64-hex value, as if written by a corrupt writer). The read must still fail closed.
        var storedLinks = ((ISqliteConnectionProvider)_database).GetAccess().Execute(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = $"SELECT COUNT(*) FROM core_map_initial_state_revision_asset WHERE revision_id = '{seed.V2RevisionId:D}';";
            return (long)command.ExecuteScalar()!;
        });
        Assert.Equal(1, storedLinks);

        ExecuteRaw("DROP TRIGGER trg_core_map_initial_state_revision_no_update;");
        ExecuteRaw(
            $"UPDATE core_map_initial_state_revision SET content_fingerprint = '{new string('f', 64)}' "
            + $"WHERE revision_id = '{seed.V2RevisionId:D}';");
        AssertSnapshotReadsFail(seed, seed.V2RevisionId, activeStateFails: true);
    }

    [Fact]
    public void UnsupportedBaselineSchemaVersion_ReadFailsClosed()
    {
        var seed = SeedMixedChain();
        var state = _core.FindMapInitialStateRevisionState(seed.Project.ProjectId, seed.MapId)!;

        // A future/foreign composition version (e.g. written by a newer binary with an unknown
        // composition) cannot be validated by this build and must fail closed instead of being
        // hashed with the wrong algorithm.
        var foreignRevisionId = Guid.NewGuid();
        ExecuteRaw(
            "PRAGMA ignore_check_constraints = ON; "
            + "INSERT INTO core_map_initial_state_revision (revision_id, project_id, map_id, initial_state_id, "
            + "revision_number, parent_revision_id, baseline_schema_version, content_fingerprint, operation_kind, operation_payload_json, created_at_utc_ms) "
            + $"VALUES ('{foreignRevisionId:D}', '{seed.Project.ProjectId:D}', '{seed.MapId:D}', '{state.Cursor.InitialStateId:D}', 2, "
            + $"'{state.Cursor.ActiveRevisionId:D}', 4, '{new string('0', 64)}', 'snapshot_replace', '{{}}', {Now + 30}); "
            + "PRAGMA ignore_check_constraints = OFF;");

        Assert.Throws<CoreDomainDataException>(() =>
            MapInitialStateService.ReadRevisionSnapshot(
                _core, seed.Project.ProjectId, seed.MapId, foreignRevisionId));
    }

    [Fact]
    public async Task ReopenedDatabase_MixedChainStillVerifiedFailClosed()
    {
        var seed = SeedMixedChain();
        ExecuteRaw("DROP TRIGGER trg_core_map_initial_state_revision_member_no_update;");
        ExecuteRaw(
            $"UPDATE core_map_initial_state_revision_member SET initial_placement_payload_json = '{{\"x\":0,\"y\":0}}' "
            + $"WHERE revision_id = '{seed.V2RevisionId:D}' AND object_identity_id = '{seed.ObjectId:D}';");

        // A fresh database instance over the same file sees the same corruption.
        await using var reopened = new SqlitePackageDatabase(Path.Combine(_root, "project.sqlite"));
        await reopened.OpenAsync();
        var reopenedCore = new SqliteCoreDomainDatabase(reopened);
        Assert.Throws<CoreDomainDataException>(() =>
            MapInitialStateService.ReadActiveState(reopenedCore, seed.Project.ProjectId, seed.MapId));
    }
}
