using System;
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
using WorldView.Infrastructure.Persistence;
using WorldView.Infrastructure.Persistence.CoreDomain;
using Xunit;

namespace WorldView.Infrastructure.Tests.Persistence.CoreDomain;

/// <summary>
/// FOUNDATION-01C §3.3 read-path contract. Legally written link rows are tampered with via
/// raw SQL (after explicitly disabling the immutability trigger where needed); every snapshot
/// or active-state resolution must fail closed with CoreDomainDataException.
/// </summary>
public sealed class Foundation01CReadIntegrityTests : IDisposable
{
    private const long Now = 20_000L;
    private const string ProfileId = "test-01c:read-integrity-profile";
    private const string SpatialReferenceId = "test-01c:read-integrity-sr";

    private readonly string _root;
    private readonly SqlitePackageDatabase _database;
    private readonly SqliteCoreDomainDatabase _core;

    public Foundation01CReadIntegrityTests()
    {
        _root = Path.Combine(Path.GetTempPath(), $"wv-01c-read-{Guid.NewGuid():N}");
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

    private (ProjectRecord Project, Guid MapId, Guid InitialStateId, Guid RevisionId, Guid ObjectId, Guid ComponentId, Guid AssetId)
        SeedGeometryRevision()
    {
        var project = ProjectRules.CreateProject("01C read integrity", Now);
        _core.InsertProject(ProjectCreationPlan.Create(project));
        var mapPlan = MapRules.CreateMap(project, "Map", Now + 1);
        mapPlan = mapPlan with { Map = mapPlan.Map with { MapSpaceId = Guid.NewGuid().ToString("N") } };
        _core.CreateMapStructure(mapPlan);
        _ = SpatialReferenceService.RegisterDefinition(_core, new SpatialReferenceDefinitionRecord
        {
            ProjectId = project.ProjectId,
            SpatialReferenceId = SpatialReferenceId,
            DefinitionVersion = 1,
            Kind = SpatialReferenceKind.LocalCartesian,
            CoordinateUnit = "world-unit",
            AxisOrder = SpatialAxisOrder.XY,
            Dimension = 2,
            ValidDomainJson = "{}",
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
            DefinitionParametersJson = "{}",
            MeasurementCapabilitiesJson = "{}",
            ProvenanceJson = """{"source":"test-fixture"}""",
            DefinitionFingerprint = string.Empty,
            CreatedAtUtcMs = Now + 1,
        });
        _ = MapSpatialReferenceService.BindInitial(
            _core, project.ProjectId, mapPlan.Map.MapId, SpatialReferenceId, Now + 2);

        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new
        {
            format_id = GeometryAssetEnvelope.FormatId,
            format_version = 1,
            spatial_reference_id = SpatialReferenceId,
            axis_order = "XY",
            unit = "world-unit",
            coordinate_precision_profile_id = ProfileId,
            geometry_family = "point",
            dimension = 2,
            body = new double[] { 1, 2 },
        }));
        var hash = AssetRules.Sha256Hex(bytes);
        var asset = AssetService.RegisterAsset(
            _core, project.ProjectId, Guid.NewGuid(), hash, bytes.LongLength,
            "application/json", "1", Now + 3);
        _core.MarkAssetVerified(
            project.ProjectId,
            asset.AssetId,
            AssetByteDigest.MeasureAsync(new MemoryStream(bytes)).GetAwaiter().GetResult(), Now + 4);
        _core.RecordAssetEnvelopeValidation(
            project.ProjectId, asset.AssetId, GeometryEnvelopeValidator.Validate(bytes), Now + 4);

        var componentId = Guid.NewGuid();
        var membership = CanonicalJson.Canonicalize(JsonSerializer.Serialize(new
        {
            geometry_components = new[]
            {
                new
                {
                    geometry_component_id = componentId.ToString("D"),
                    geometry_role = "location",
                    geometry_family = "point",
                    dimension = 2,
                    coordinate_context_id = "test-context",
                    child_context = new { },
                    asset_id = asset.AssetId.ToString("D"),
                    content_hash = hash,
                    spatial_reference_id = SpatialReferenceId,
                    geometry_schema_version = 1,
                    provenance = new { source_kind = "authored" },
                    validity_metadata = new { status = "valid", validation_profile_id = "v1", issue_codes = Array.Empty<string>() },
                },
            },
        }));

        var allocation = ObjectIdReservationService.ReserveByTypeKey(_core, project.ProjectId, "point_of_interest", null, Now + 5);
        var bound = ObjectIdReservationService.Bind(
            _core, project.ProjectId, allocation.Reservation.ReservationId,
            ObjectSharingScope.MapLocal, mapPlan.Map.MapId, Now + 6);
        var objectId = bound.ObjectIdentityId!.Value;
        ObjectCreationService.InsertObject(
            _core, project.ProjectId, allocation.Reservation.ReservationId,
            new ObjectDefinitionRecord
            {
                ProjectId = project.ProjectId,
                ObjectIdentityId = objectId,
                DefinitionSchemaVersion = BuiltinObjectTypes.DescriptorSchemaVersion,
                DefinitionPayloadJson = """{"canonical_name":"Spring","poi_category":"natural_feature"}""",
                DefinitionHash = string.Empty,
                UpdatedAtUtcMs = Now + 7,
            },
            new MapObjectRegistration { MapObjectRefId = Guid.NewGuid(), MapId = mapPlan.Map.MapId },
            new InitialObjectMembership { MembershipPayloadJson = membership },
            Now + 7);

        var state = _core.FindMapInitialStateRevisionState(project.ProjectId, mapPlan.Map.MapId)!;
        return (project, mapPlan.Map.MapId, state.Cursor.InitialStateId,
            state.Cursor.ActiveRevisionId, objectId, componentId, asset.AssetId);
    }

    private void AssertReadFails(ProjectRecord project, Guid mapId, Guid revisionId)
    {
        Assert.Throws<CoreDomainDataException>(() =>
            _core.FindMapInitialStateRevisionSnapshot(project.ProjectId, mapId, revisionId));
        Assert.Throws<CoreDomainDataException>(() =>
            _core.FindMapInitialStateRevisionState(project.ProjectId, mapId));
    }

    [Fact]
    public void MissingLinkRow_FailsClosed()
    {
        var seed = SeedGeometryRevision();
        ExecuteRaw("DROP TRIGGER trg_core_map_initial_state_revision_asset_no_delete;");
        ExecuteRaw($"DELETE FROM core_map_initial_state_revision_asset WHERE revision_id = '{seed.RevisionId:D}';");
        AssertReadFails(seed.Project, seed.MapId, seed.RevisionId);
    }

    [Fact]
    public void ExtraLinkRowNotBackedByManifest_FailsClosed()
    {
        var seed = SeedGeometryRevision();
        ExecuteRaw($"""
            INSERT INTO core_map_initial_state_revision_asset (
                revision_asset_id, project_id, map_id, initial_state_id, revision_id,
                object_identity_id, geometry_component_id, geometry_role, asset_id, created_at_utc_ms)
            VALUES ('{Guid.NewGuid():D}', '{seed.Project.ProjectId:D}', '{seed.MapId:D}', '{seed.InitialStateId:D}',
                    '{seed.RevisionId:D}', '{seed.ObjectId:D}', '{Guid.NewGuid():D}', 'location',
                    '{seed.AssetId:D}', {Now + 20});
            """);
        AssertReadFails(seed.Project, seed.MapId, seed.RevisionId);
    }

    [Fact]
    public void ComponentIdMismatch_FailsClosed()
    {
        var seed = SeedGeometryRevision();
        ExecuteRaw("DROP TRIGGER trg_core_map_initial_state_revision_asset_no_update;");
        ExecuteRaw($"UPDATE core_map_initial_state_revision_asset SET geometry_component_id = '{Guid.NewGuid():D}' WHERE revision_id = '{seed.RevisionId:D}';");
        AssertReadFails(seed.Project, seed.MapId, seed.RevisionId);
    }

    [Fact]
    public void AssetIdMismatch_FailsClosed()
    {
        var seed = SeedGeometryRevision();
        var otherAssetId = Guid.NewGuid();
        ExecuteRaw($"""
            INSERT INTO core_asset (asset_id, project_id, content_hash, hash_algorithm, byte_length,
                                    media_type, format_version, relative_path, publication_state,
                                    integrity_state, created_at_utc_ms)
            VALUES ('{otherAssetId:D}', '{seed.Project.ProjectId:D}', '{new string('b', 64)}', 'sha-256', 16,
                    'application/octet-stream', '1', '{otherAssetId:D}.bin', 'published', 'verified', {Now + 25});
            """);
        ExecuteRaw("DROP TRIGGER trg_core_map_initial_state_revision_asset_no_update;");
        ExecuteRaw($"UPDATE core_map_initial_state_revision_asset SET asset_id = '{otherAssetId:D}' WHERE revision_id = '{seed.RevisionId:D}';");
        AssertReadFails(seed.Project, seed.MapId, seed.RevisionId);
    }

    [Fact]
    public void AssetHashMismatch_FailsClosed()
    {
        var seed = SeedGeometryRevision();
        ExecuteRaw($"UPDATE core_asset SET content_hash = '{new string('0', 64)}' WHERE asset_id = '{seed.AssetId:D}';");
        AssertReadFails(seed.Project, seed.MapId, seed.RevisionId);
    }

    [Fact]
    public void UnverifiedAssetBehindLink_FailsClosed()
    {
        var seed = SeedGeometryRevision();
        ExecuteRaw($"UPDATE core_asset SET integrity_state = 'unverified' WHERE asset_id = '{seed.AssetId:D}';");
        AssertReadFails(seed.Project, seed.MapId, seed.RevisionId);
    }
}
