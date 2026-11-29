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
/// FOUNDATION-01C §5 Asset reconciliation: every committed revision link protects an Asset,
/// including old revisions, abandoned branches and closed Maps. Definition links remain
/// references. Only an Asset with no Definition link and no revision link is an orphan.
/// </summary>
public sealed class Foundation01CReconciliationTests : IDisposable
{
    private const long Now = 30_000L;
    private const string ProfileId = "test-01c:reconciliation-precision-v1";
    private const string SpatialReferenceId = "test-01c:reconciliation-cartesian-v1";

    private readonly string _root;
    private readonly SqlitePackageDatabase _database;
    private readonly SqliteCoreDomainDatabase _core;

    public Foundation01CReconciliationTests()
    {
        _root = Path.Combine(Path.GetTempPath(), $"wv-01c-recon-{Guid.NewGuid():N}");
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

    private Guid[] ReadRevisionAssetIds(Guid revisionId) =>
        Access().Execute(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = $"""
                SELECT asset_id FROM core_map_initial_state_revision_asset WHERE revision_id = '{revisionId:D}';
                """;
            using var reader = command.ExecuteReader();
            var ids = new List<Guid>();
            while (reader.Read())
            {
                ids.Add(reader.GetGuid(0));
            }

            return ids.ToArray();
        });

    private void ExecuteRaw(string sql) =>
        Access().Execute(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            command.ExecuteNonQuery();
        });

    private ProjectRecord SeedProject()
    {
        var project = ProjectRules.CreateProject("01C reconciliation", Now);
        _core.InsertProject(ProjectCreationPlan.Create(project));
        _ = SpatialReferenceService.RegisterDefinition(_core, TestSpatialReference(project.ProjectId));
        return project;
    }

    private Guid SeedMap(Guid projectId, string name)
    {
        var project = _core.FindProject(projectId)!;
        var plan = MapRules.CreateMap(project, name, Now + 1);
        plan = plan with { Map = plan.Map with { MapSpaceId = Guid.NewGuid().ToString("N") } };
        _core.CreateMapStructure(plan);
        _ = MapSpatialReferenceService.BindInitial(
            _core, projectId, plan.Map.MapId, SpatialReferenceId, Now + 2);
        return plan.Map.MapId;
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
        CreatedAtUtcMs = Now + 1,
    };

    private static byte[] EnvelopeBytes(int marker) =>
        Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new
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

    private AssetRecord RegisterVerifiedAsset(Guid projectId, byte[] bytes, long nowUtcMs)
    {
        var asset = RegisterVerifiedBinaryAsset(projectId, bytes, nowUtcMs);
        _core.RecordAssetEnvelopeValidation(
            projectId, asset.AssetId, GeometryEnvelopeValidator.Validate(bytes), nowUtcMs + 1);
        return asset;
    }

    /// <summary>Verified bytes without envelope semantics (ordinary binary Asset).</summary>
    private AssetRecord RegisterVerifiedBinaryAsset(Guid projectId, byte[] bytes, long nowUtcMs)
    {
        var hash = AssetRules.Sha256Hex(bytes);
        var asset = AssetService.RegisterAsset(
            _core, projectId, Guid.NewGuid(), hash, bytes.LongLength,
            "application/json", "1", nowUtcMs);
        _core.MarkAssetVerified(
            projectId,
            asset.AssetId,
            AssetByteDigest.MeasureAsync(new MemoryStream(bytes)).GetAwaiter().GetResult(),
            nowUtcMs + 1);
        return asset;
    }

    private sealed record PublishedPoi(
        Guid ObjectIdentityId,
        Guid RevisionId,
        Guid ComponentId,
        Guid AssetId);

    private PublishedPoi PublishPoi(Guid projectId, Guid mapId, int marker)
    {
        var bytes = EnvelopeBytes(marker);
        var asset = RegisterVerifiedAsset(projectId, bytes, Now + 3);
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
                    content_hash = asset.ContentHash,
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
        return new PublishedPoi(identityId, state.Cursor.ActiveRevisionId, componentId, asset.AssetId);
    }

    [Fact]
    public void FindOrphanAssetIds_KeepsEveryHistoricalRevisionReferenceAndCollectsOnlyTrueOrphans()
    {
        var project = SeedProject();
        var mapId = SeedMap(project.ProjectId, "Reconciliation A");

        // R1 becomes an old revision once R2 is appended.
        var oldRevision = PublishPoi(project.ProjectId, mapId, 1);
        var abandoned = PublishPoi(project.ProjectId, mapId, 2);

        // Undo to R1, then edit again: R2 becomes an abandoned branch while a new child is active.
        var stateBeforeUndo = _core.FindMapInitialStateRevisionState(project.ProjectId, mapId)!;
        var undone = MapInitialStateService.Undo(
            _core, project.ProjectId, mapId,
            stateBeforeUndo.Cursor.ActiveRevisionId, stateBeforeUndo.Cursor.CursorVersion, Now + 10);
        Assert.Equal(oldRevision.RevisionId, undone.Cursor.ActiveRevisionId);
        var active = PublishPoi(project.ProjectId, mapId, 3);
        Assert.NotEqual(abandoned.RevisionId, active.RevisionId);

        // A closed Map's committed revision is still a formal reference.
        var closedMapId = SeedMap(project.ProjectId, "Reconciliation B");
        var closedMap = PublishPoi(project.ProjectId, closedMapId, 4);
        ExecuteRaw($"""
            UPDATE core_map
            SET lifecycle_status = 'closed', updated_at_utc_ms = {Now + 20}
            WHERE project_id = '{project.ProjectId:D}' AND map_id = '{closedMapId:D}';
            """);

        // Definition-only references remain protected. This is an ordinary binary Asset, not a
        // geometry envelope: integrity verification alone is the right fact for definition links.
        var definitionBytes = Encoding.UTF8.GetBytes($"definition-only-{Guid.NewGuid():N}");
        var definitionAsset = RegisterVerifiedBinaryAsset(project.ProjectId, definitionBytes, Now + 21);
        AssetService.LinkDefinitionAsset(
            _core, project.ProjectId, oldRevision.ObjectIdentityId,
            definitionAsset.AssetId, "location", Now + 22);

        // No revision link and no definition link: the only collectable orphan.
        var orphanBytes = Encoding.UTF8.GetBytes($"orphan-{Guid.NewGuid():N}");
        var orphan = AssetService.RegisterAsset(
            _core, project.ProjectId, Guid.NewGuid(), AssetRules.Sha256Hex(orphanBytes),
            orphanBytes.LongLength, "application/json", "1", Now + 23);

        // Every child revision is a complete snapshot, so earlier members are carried forward.
        Assert.Equal(new[] { oldRevision.AssetId }, ReadRevisionAssetIds(oldRevision.RevisionId));
        Assert.Contains(oldRevision.AssetId, ReadRevisionAssetIds(abandoned.RevisionId));
        Assert.Contains(abandoned.AssetId, ReadRevisionAssetIds(abandoned.RevisionId));
        Assert.Contains(oldRevision.AssetId, ReadRevisionAssetIds(active.RevisionId));
        Assert.Contains(active.AssetId, ReadRevisionAssetIds(active.RevisionId));
        Assert.DoesNotContain(abandoned.AssetId, ReadRevisionAssetIds(active.RevisionId));
        Assert.Equal(new[] { closedMap.AssetId }, ReadRevisionAssetIds(closedMap.RevisionId));

        var orphans = _core.FindOrphanAssetIds(project.ProjectId);
        Assert.DoesNotContain(oldRevision.AssetId, orphans);
        Assert.DoesNotContain(abandoned.AssetId, orphans);
        Assert.DoesNotContain(active.AssetId, orphans);
        Assert.DoesNotContain(closedMap.AssetId, orphans);
        Assert.DoesNotContain(definitionAsset.AssetId, orphans);
        Assert.Equal(new[] { orphan.AssetId }, orphans);

        // Reconciliation is read-only and repeatable: it never mutates references.
        Assert.Equal(new[] { orphan.AssetId }, _core.FindOrphanAssetIds(project.ProjectId));
        Assert.Equal(new[] { oldRevision.AssetId }, ReadRevisionAssetIds(oldRevision.RevisionId));
        Assert.Contains(abandoned.AssetId, ReadRevisionAssetIds(abandoned.RevisionId));
    }
}
