using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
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
/// FOUNDATION-01C Stage 3: geometry-bearing Initial State insertions and appends go through the
/// real Domain/SQLite adapters. The adapter re-reads precision/SR/descriptor/Asset facts inside
/// the short transaction, derives the complete link set from the canonical manifest and commits
/// revision + member + link + cursor atomically. Precision profiles here are test-only fixtures.
/// </summary>
public sealed class Foundation01CRevisionPublicationTests : IDisposable
{
    private const long Now = 10_000L;
    private const string ProfileId = "test-01c:coordinate-precision-v1";
    private const string SpatialReferenceId = "test-01c:local-cartesian-v1";

    private readonly string _root;
    private readonly SqlitePackageDatabase _database;
    private readonly SqliteCoreDomainDatabase _core;

    public Foundation01CRevisionPublicationTests()
    {
        _root = Path.Combine(Path.GetTempPath(), $"wv-01c-publish-{Guid.NewGuid():N}");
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

    private SqliteConnectionAccess Access() => ((ISqliteConnectionProvider)_database).GetAccess();

    private long CountRows(string table, string? where = null) =>
        Access().Execute(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = $"SELECT COUNT(*) FROM {table} {where ?? string.Empty};";
            return (long)command.ExecuteScalar()!;
        });

    private void ExecuteRaw(string sql) =>
        Access().Execute(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            command.ExecuteNonQuery();
        });

    private ProjectRecord SeedProject(string name = "01C publish") =>
        ProjectRules.CreateProject(name, Now);

    private (ProjectRecord Project, Guid MapId) SeedMap(bool withPrecisionProfile)
    {
        var core = new SqliteCoreDomainDatabase(_database);
        var project = SeedProject();
        core.InsertProject(ProjectCreationPlan.Create(project));
        var mapPlan = MapRules.CreateMap(project, "01C Map", Now + 1);
        mapPlan = mapPlan with
        {
            Map = mapPlan.Map with { MapSpaceId = Guid.NewGuid().ToString("N") },
        };
        core.CreateMapStructure(mapPlan);

        if (withPrecisionProfile)
        {
            _ = SpatialReferenceService.RegisterDefinition(core, TestSpatialReference(project.ProjectId));
            _ = MapSpatialReferenceService.BindInitial(
                core, project.ProjectId, mapPlan.Map.MapId, SpatialReferenceId, Now + 2);
        }

        return (project, mapPlan.Map.MapId);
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

    private AssetRecord CreateVerifiedAsset(Guid projectId, byte[] bytes)
    {
        var hash = AssetRules.Sha256Hex(bytes);
        var asset = AssetService.RegisterAsset(
            _core, projectId, Guid.NewGuid(), hash, bytes.LongLength,
            "application/json", "1", Now + 3);
        _core.MarkAssetVerified(
            projectId,
            asset.AssetId,
            AssetByteDigest.MeasureAsync(new MemoryStream(bytes)).GetAwaiter().GetResult(),
            Now + 4);
        // FOUNDATION-01C-R2: integrity alone is not publication authorization; the bytes must
        // also carry persisted envelope validation evidence bound to this content hash.
        _core.RecordAssetEnvelopeValidation(
            projectId, asset.AssetId, GeometryEnvelopeValidator.Validate(bytes), Now + 4);
        return asset;
    }

    /// <summary>Verified bytes with no envelope evidence (R2: must stay closed to publication).</summary>
    private AssetRecord CreateIntegrityOnlyAsset(Guid projectId, byte[] bytes)
    {
        var hash = AssetRules.Sha256Hex(bytes);
        var asset = AssetService.RegisterAsset(
            _core, projectId, Guid.NewGuid(), hash, bytes.LongLength,
            "application/json", "1", Now + 3);
        _core.MarkAssetVerified(
            projectId,
            asset.AssetId,
            AssetByteDigest.MeasureAsync(new MemoryStream(bytes)).GetAwaiter().GetResult(),
            Now + 4);
        return asset;
    }

    private static byte[] EnvelopeBytes(string family, string profile = ProfileId)
    {
        object body = family switch
        {
            "point" => new double[] { 1, 2 },
            "polygon" => new[] { new double[][] { [0, 0], [4, 0], [4, 4], [0, 0] } },
            "multi_line_string" => new[] { new double[][] { [1, 2], [3, 4] } },
            _ => new double[][] { [1, 2], [3, 4] },
        };

        return Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new
        {
            format_id = GeometryAssetEnvelope.FormatId,
            format_version = 1,
            spatial_reference_id = SpatialReferenceId,
            axis_order = "XY",
            unit = "world-unit",
            coordinate_precision_profile_id = profile,
            geometry_family = family,
            dimension = 2,
            body,
        }));
    }

    private static string Manifest(
        Guid componentId,
        Guid assetId,
        string hash,
        string role,
        string family,
        string spatialReferenceId = SpatialReferenceId) =>
        CanonicalJson.Canonicalize(JsonSerializer.Serialize(new
        {
            geometry_components = new[]
            {
                new
                {
                    geometry_component_id = componentId.ToString("D"),
                    geometry_role = role,
                    geometry_family = family,
                    dimension = 2,
                    coordinate_context_id = "test-context",
                    child_context = new { },
                    asset_id = assetId.ToString("D"),
                    content_hash = hash,
                    spatial_reference_id = spatialReferenceId,
                    geometry_schema_version = 1,
                    provenance = new { source_kind = "authored" },
                    validity_metadata = new { status = "valid", validation_profile_id = "v1", issue_codes = Array.Empty<string>() },
                },
            },
        }));

    private static InitialObjectMembership Membership(params string[] manifests) =>
        new()
        {
            MembershipPayloadJson = CanonicalJson.Canonicalize(JsonSerializer.Serialize(
                new { geometry_components = manifests.SelectMany(m =>
                    JsonDocument.Parse(m).RootElement.GetProperty("geometry_components").EnumerateArray()
                        .Select(e => JsonSerializer.Deserialize<JsonElement>(e.GetRawText()))).ToArray() })),
        };

    private Guid InsertFirstSlice(
        Guid projectId,
        Guid mapId,
        string typeKey,
        string definitionPayload,
        InitialObjectMembership membership,
        Guid? reuseReservationId = null)
    {
        var reservationId = reuseReservationId;
        if (reservationId is null)
        {
            var allocation = ObjectIdReservationService.ReserveByTypeKey(_core, projectId, typeKey, null, Now + 5);
            reservationId = allocation.Reservation.ReservationId;
        }

        var reservation = _core.FindReservation(projectId, reservationId.Value)
            ?? throw new CoreDomainDataException($"Reservation {reservationId.Value} 不存在。");
        Guid identityId;
        if (reservation.State == ReservationState.Bound && reservation.ObjectIdentityId is not null)
        {
            // Retry after a rolled-back formal insertion reuses the same bound identity.
            identityId = reservation.ObjectIdentityId.Value;
        }
        else
        {
            var bound = ObjectIdReservationService.Bind(
                _core, projectId, reservationId.Value, ObjectSharingScope.MapLocal, mapId, Now + 6);
            identityId = bound.ObjectIdentityId!.Value;
        }

        ObjectCreationService.InsertObject(
            _core, projectId, reservationId.Value,
            new ObjectDefinitionRecord
            {
                ProjectId = projectId,
                ObjectIdentityId = identityId,
                DefinitionSchemaVersion = BuiltinObjectTypes.DescriptorSchemaVersion,
                DefinitionPayloadJson = definitionPayload,
                DefinitionHash = string.Empty,
                UpdatedAtUtcMs = Now + 7,
            },
            new MapObjectRegistration
            {
                MapObjectRefId = Guid.NewGuid(),
                MapId = mapId,
            },
            membership,
            Now + 7);
        return identityId;
    }

    private Guid Reserve(Guid projectId, string typeKey, string? requestKey = null) =>
        ObjectIdReservationService.ReserveByTypeKey(_core, projectId, typeKey, requestKey, Now + 5)
            .Reservation.ReservationId;

    private string[] ReadLink(Guid revisionId) =>
        Access().Execute(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = $"""
                SELECT object_identity_id, geometry_component_id, geometry_role, asset_id
                FROM core_map_initial_state_revision_asset WHERE revision_id = '{revisionId:D}';
                """;
            using var reader = command.ExecuteReader();
            var rows = new List<string>();
            while (reader.Read())
            {
                rows.Add(string.Join("|",
                    reader.GetGuid(0).ToString("D"),
                    reader.GetGuid(1).ToString("D"),
                    reader.GetString(2),
                    reader.GetGuid(3).ToString("D")));
            }
            return rows.ToArray();
        });

    [Fact]
    public void PoiOneStepInsertion_WritesV2RevisionMemberLinkAndCursorAtomically()
    {
        var (project, mapId) = SeedMap(withPrecisionProfile: true);
        var asset = CreateVerifiedAsset(project.ProjectId, EnvelopeBytes("point"));
        var componentId = Guid.NewGuid();
        var membership = Membership(Manifest(componentId, asset.AssetId, asset.ContentHash, "location", "point"));

        var identityId = InsertFirstSlice(
            project.ProjectId, mapId, "point_of_interest",
            """{"canonical_name":"Spring","poi_category":"natural_feature"}""", membership);

        var state = _core.FindMapInitialStateRevisionState(project.ProjectId, mapId)!;
        Assert.Equal(2, state.Snapshot.Revision.BaselineSchemaVersion);
        Assert.Equal(1, state.Snapshot.Revision.RevisionNumber);
        Assert.Equal(1, state.Cursor.CursorVersion);
        var member = Assert.Single(state.Snapshot.Members);
        Assert.Equal(identityId, member.ObjectIdentityId);
        Assert.Equal(
            state.Snapshot.Revision.ContentFingerprint,
            InitialStateFingerprint.Compute(state.Snapshot.Revision.BaselineSchemaVersion, state.Snapshot.Members));
        Assert.Equal(
            new[] { $"{identityId:D}|{componentId:D}|location|{asset.AssetId:D}" },
            ReadLink(state.Cursor.ActiveRevisionId));
    }

    [Fact]
    public void RiverAndLandmassRequiredRoles_WriteTypedLinks()
    {
        var (project, mapId) = SeedMap(withPrecisionProfile: true);
        var lineAsset = CreateVerifiedAsset(project.ProjectId, EnvelopeBytes("line_string"));
        var polygonAsset = CreateVerifiedAsset(project.ProjectId, EnvelopeBytes("polygon"));
        var riverComponent = Guid.NewGuid();
        var landComponent = Guid.NewGuid();

        var riverId = InsertFirstSlice(
            project.ProjectId, mapId, "river",
            """{"canonical_name":"River","river_class":"perennial"}""",
            Membership(Manifest(riverComponent, lineAsset.AssetId, lineAsset.ContentHash, "centerline", "line_string")));
        var riverRevision = _core.FindMapInitialStateRevisionState(project.ProjectId, mapId)!.Cursor.ActiveRevisionId;
        var landId = InsertFirstSlice(
            project.ProjectId, mapId, "landmass",
            """{"canonical_name":"Island","landform_class":"island"}""",
            Membership(Manifest(landComponent, polygonAsset.AssetId, polygonAsset.ContentHash, "extent", "polygon")));
        var state = _core.FindMapInitialStateRevisionState(project.ProjectId, mapId)!;

        var riverLink = $"{riverId:D}|{riverComponent:D}|centerline|{lineAsset.AssetId:D}";
        var landLink = $"{landId:D}|{landComponent:D}|extent|{polygonAsset.AssetId:D}";
        Assert.Contains(riverLink, ReadLink(riverRevision));
        // A complete snapshot carries every previously added member in later revisions.
        Assert.Contains(riverLink, ReadLink(state.Cursor.ActiveRevisionId));
        Assert.Contains(landLink, ReadLink(state.Cursor.ActiveRevisionId));
        Assert.Equal(2, state.Cursor.CursorVersion);
    }

    [Fact]
    public void RiverReachAndWrongFamily_AreRejectedWithoutPartialState_AndRetryReusesReservation()
    {
        var (project, mapId) = SeedMap(withPrecisionProfile: true);
        var asset = CreateVerifiedAsset(project.ProjectId, EnvelopeBytes("line_string"));
        var reservationId = Reserve(project.ProjectId, "river");

        var reach = Assert.Throws<CoreDomainConflictException>(() => InsertFirstSlice(
            project.ProjectId, mapId, "river",
            """{"canonical_name":"River","river_class":"perennial"}""",
            Membership(Manifest(Guid.NewGuid(), asset.AssetId, asset.ContentHash, "reach", "line_string")),
            reservationId));
        Assert.Contains("reach", reach.Message);
        Assert.Equal(0, CountRows("core_map_initial_state_revision_asset"));
        Assert.Equal(0, CountRows("core_map_initial_state_revision", "WHERE revision_number > 0"));

        var identityId = InsertFirstSlice(
            project.ProjectId, mapId, "river",
            """{"canonical_name":"River","river_class":"perennial"}""",
            Membership(Manifest(Guid.NewGuid(), asset.AssetId, asset.ContentHash, "centerline", "line_string")),
            reservationId);
        Assert.NotNull(_core.FindObject(project.ProjectId, identityId));
        Assert.Equal(1, CountRows("core_map_initial_state_revision_asset"));
    }

    [Fact]
    public void MissingPrecisionProfile_RejectsFirstSliceInsertion()
    {
        var (project, mapId) = SeedMap(withPrecisionProfile: false);
        var asset = CreateVerifiedAsset(project.ProjectId, EnvelopeBytes("point"));
        var reservationId = Reserve(project.ProjectId, "point_of_interest");
        var error = Assert.Throws<CoreDomainConflictException>(() => InsertFirstSlice(
            project.ProjectId, mapId, "point_of_interest",
            """{"canonical_name":"Spring","poi_category":"natural_feature"}""",
            Membership(Manifest(Guid.NewGuid(), asset.AssetId, asset.ContentHash, "location", "point")),
            reservationId));
        Assert.Contains("precision policy is not defined", error.Message);
        Assert.Equal(0, CountRows("core_map_initial_state_revision_asset"));
        Assert.Equal(0, CountRows("core_object", $"WHERE project_id = '{project.ProjectId:D}' AND lifecycle_status = 'active'"));
    }

    [Fact]
    public void ManifestSpatialReferenceMismatch_RejectsFirstSliceInsertion()
    {
        var (project, mapId) = SeedMap(withPrecisionProfile: true);
        var asset = CreateVerifiedAsset(project.ProjectId, EnvelopeBytes("point"));
        var reservationId = Reserve(project.ProjectId, "point_of_interest");
        var error = Assert.Throws<CoreDomainConflictException>(() => InsertFirstSlice(
            project.ProjectId, mapId, "point_of_interest",
            """{"canonical_name":"Spring","poi_category":"natural_feature"}""",
            Membership(Manifest(Guid.NewGuid(), asset.AssetId, asset.ContentHash, "location", "point", "wrong:sr")),
            reservationId));
        Assert.Contains("Spatial Reference", error.Message);
        Assert.Equal(0, CountRows("core_map_initial_state_revision_asset"));
    }

    [Fact]
    public void AssetValidation_UnverifiedHashMismatchAndWrongProject_RejectedWithoutPartialState()
    {
        var (project, mapId) = SeedMap(withPrecisionProfile: true);
        var unverifiedBytes = EnvelopeBytes("point");
        var unverifiedHash = AssetRules.Sha256Hex(unverifiedBytes);
        var unverified = AssetService.RegisterAsset(
            _core, project.ProjectId, Guid.NewGuid(), unverifiedHash, unverifiedBytes.LongLength,
            "application/json", "1", Now + 3);
        var reservationA = Reserve(project.ProjectId, "point_of_interest");
        var unverifiedError = Assert.Throws<CoreDomainConflictException>(() => InsertFirstSlice(
            project.ProjectId, mapId, "point_of_interest",
            """{"canonical_name":"Spring","poi_category":"natural_feature"}""",
            Membership(Manifest(Guid.NewGuid(), unverified.AssetId, unverifiedHash, "location", "point")),
            reservationA));
        Assert.Contains("Verified", unverifiedError.Message);

        var verified = CreateVerifiedAsset(project.ProjectId, EnvelopeBytes("point"));
        var reservationB = Reserve(project.ProjectId, "point_of_interest");
        var hashError = Assert.Throws<CoreDomainConflictException>(() => InsertFirstSlice(
            project.ProjectId, mapId, "point_of_interest",
            """{"canonical_name":"Spring","poi_category":"natural_feature"}""",
            Membership(Manifest(Guid.NewGuid(), verified.AssetId, new string('a', 64), "location", "point")),
            reservationB));
        Assert.Contains("content_hash", hashError.Message);

        // One database owns one Project by Domain rule; inject the foreign metadata row
        // directly to simulate a wrong-Project Asset reference at the persistence boundary.
        var otherProjectId = Guid.NewGuid();
        ExecuteRaw($"""
            INSERT INTO core_project (project_id, project_name, project_format_version, created_at_utc_ms, updated_at_utc_ms)
            VALUES ('{otherProjectId:D}', 'other project', 1, {Now}, {Now});
            """);
        var foreign = CreateVerifiedAsset(otherProjectId, EnvelopeBytes("point"));
        var reservationC = Reserve(project.ProjectId, "point_of_interest");
        var foreignError = Assert.Throws<CoreDomainConflictException>(() => InsertFirstSlice(
            project.ProjectId, mapId, "point_of_interest",
            """{"canonical_name":"Spring","poi_category":"natural_feature"}""",
            Membership(Manifest(Guid.NewGuid(), foreign.AssetId, foreign.ContentHash, "location", "point")),
            reservationC));
        Assert.Contains("不属于 Project", foreignError.Message);

        Assert.Equal(0, CountRows("core_map_initial_state_revision_asset"));
        Assert.Equal(0, CountRows("core_map_initial_state_revision", "WHERE revision_number > 0"));
    }

    [Fact]
    public void LinkWriteFailureInjection_RollsBackInsertionAndRetrySucceeds()
    {
        var (project, mapId) = SeedMap(withPrecisionProfile: true);
        var asset = CreateVerifiedAsset(project.ProjectId, EnvelopeBytes("point"));
        var reservationId = Reserve(project.ProjectId, "point_of_interest");
        ExecuteRaw("""
            CREATE TRIGGER fail_01c_link BEFORE INSERT ON core_map_initial_state_revision_asset
            BEGIN SELECT RAISE(ABORT, 'injected link write failure'); END;
            """);

        try
        {
            Assert.ThrowsAny<Exception>(() => InsertFirstSlice(
                project.ProjectId, mapId, "point_of_interest",
                """{"canonical_name":"Spring","poi_category":"natural_feature"}""",
                Membership(Manifest(Guid.NewGuid(), asset.AssetId, asset.ContentHash, "location", "point")),
                reservationId));
        }
        finally
        {
            ExecuteRaw("DROP TRIGGER fail_01c_link;");
        }

        Assert.Equal(0, CountRows("core_map_initial_state_revision_asset"));
        Assert.Equal(0, CountRows("core_map_initial_state_revision", "WHERE revision_number > 0"));
        Assert.Equal(0, CountRows("core_object", $"WHERE project_id = '{project.ProjectId:D}' AND lifecycle_status = 'active'"));

        var identityId = InsertFirstSlice(
            project.ProjectId, mapId, "point_of_interest",
            """{"canonical_name":"Spring","poi_category":"natural_feature"}""",
            Membership(Manifest(Guid.NewGuid(), asset.AssetId, asset.ContentHash, "location", "point")),
            reservationId);
        Assert.NotNull(_core.FindObject(project.ProjectId, identityId));
        Assert.Equal(1, CountRows("core_map_initial_state_revision_asset"));
    }

    [Fact]
    public void ComponentIdentityNoReuse_RemovedComponentCannotBeReintroduced_ButRetainedComponentMayGetNewAsset()
    {
        var (project, mapId) = SeedMap(withPrecisionProfile: true);
        var assetA = CreateVerifiedAsset(project.ProjectId, EnvelopeBytes("line_string"));
        var assetB = CreateVerifiedAsset(project.ProjectId, EnvelopeBytes("line_string"));
        var retained = Guid.NewGuid();
        var removed = Guid.NewGuid();

        var identityId = InsertFirstSlice(
            project.ProjectId, mapId, "river",
            """{"canonical_name":"River","river_class":"perennial"}""",
            Membership(
                Manifest(retained, assetA.AssetId, assetA.ContentHash, "centerline", "line_string"),
                Manifest(removed, assetA.AssetId, assetA.ContentHash, "centerline", "line_string")));

        var current = _core.FindMapInitialStateRevisionState(project.ProjectId, mapId)!;
        var retainedOnly = Membership(
            Manifest(retained, assetB.AssetId, assetB.ContentHash, "centerline", "line_string"));
        var refined = MapInitialStateService.AppendRevision(
            _core, project.ProjectId, mapId,
            current.Cursor.ActiveRevisionId, current.Cursor.CursorVersion,
            [new InitialObjectWrite
            {
                ObjectIdentityId = identityId,
                MembershipPayloadJson = retainedOnly.MembershipPayloadJson,
            }],
            Now + 20);
        Assert.Equal(
            new[] { $"{identityId:D}|{retained:D}|centerline|{assetB.AssetId:D}" },
            ReadLink(refined.Cursor.ActiveRevisionId));
        Assert.Equal(2, ReadLink(current.Cursor.ActiveRevisionId).Length);

        var reintroduced = Assert.Throws<CoreDomainConflictException>(() =>
            MapInitialStateService.AppendRevision(
                _core, project.ProjectId, mapId,
                refined.Cursor.ActiveRevisionId, refined.Cursor.CursorVersion,
                [new InitialObjectWrite
                {
                    ObjectIdentityId = identityId,
                    MembershipPayloadJson = Membership(
                        Manifest(retained, assetB.AssetId, assetB.ContentHash, "centerline", "line_string"),
                        Manifest(removed, assetA.AssetId, assetA.ContentHash, "centerline", "line_string"))
                        .MembershipPayloadJson,
                }],
                Now + 21));
        Assert.Contains("不得重新分配", reintroduced.Message);
        Assert.Equal(refined.Cursor.ActiveRevisionId,
            _core.FindMapInitialStateRevisionState(project.ProjectId, mapId)!.Cursor.ActiveRevisionId);
    }

    [Fact]
    public void RetainedComponentFamilyChange_RejectedWithoutPartialState()
    {
        // Closure remediation (component identity lifecycle): a retained component keeps role AND
        // geometry family; the content hash may change through a new immutable Asset, but a
        // line_string → multi_line_string switch is a semantic re-pointing and is rejected.
        var (project, mapId) = SeedMap(withPrecisionProfile: true);
        var lineAsset = CreateVerifiedAsset(project.ProjectId, EnvelopeBytes("line_string"));
        var multiAsset = CreateVerifiedAsset(project.ProjectId, EnvelopeBytes("multi_line_string"));
        var retained = Guid.NewGuid();

        var identityId = InsertFirstSlice(
            project.ProjectId, mapId, "river",
            """{"canonical_name":"River","river_class":"perennial"}""",
            Membership(Manifest(retained, lineAsset.AssetId, lineAsset.ContentHash, "centerline", "line_string")));

        var current = _core.FindMapInitialStateRevisionState(project.ProjectId, mapId)!;
        Assert.Throws<CoreDomainConflictException>(() =>
            MapInitialStateService.AppendRevision(
                _core, project.ProjectId, mapId,
                current.Cursor.ActiveRevisionId, current.Cursor.CursorVersion,
                [new InitialObjectWrite
                {
                    ObjectIdentityId = identityId,
                    MembershipPayloadJson = Membership(
                        Manifest(retained, multiAsset.AssetId, multiAsset.ContentHash, "centerline", "multi_line_string"))
                        .MembershipPayloadJson,
                }],
                Now + 20));

        // No half-written revision, member, link or cursor advance survived the rejection.
        var after = _core.FindMapInitialStateRevisionState(project.ProjectId, mapId)!;
        Assert.Equal(current.Cursor.ActiveRevisionId, after.Cursor.ActiveRevisionId);
        Assert.Equal(current.Cursor.CursorVersion, after.Cursor.CursorVersion);
        // Revision zero + the one committed R1 revision; the rejected append left no trace.
        Assert.Equal(2, CountRows("core_map_initial_state_revision", $"WHERE map_id = '{mapId:D}'"));
        Assert.Equal(1, CountRows("core_map_initial_state_revision_asset", $"WHERE map_id = '{mapId:D}'"));
    }

    [Fact]
    public void RemovedComponentReuse_FromAnotherBranch_Rejected()
    {
        // §3.3 item 7 (closure remediation): the identity union spans ALL committed revisions of
        // the baseline, so a component removed on one branch cannot be reintroduced under another
        // branch of the same Object.
        var (project, mapId) = SeedMap(withPrecisionProfile: true);
        var assetA = CreateVerifiedAsset(project.ProjectId, EnvelopeBytes("line_string"));
        var componentX = Guid.NewGuid();
        var componentY = Guid.NewGuid();
        var componentZ = Guid.NewGuid();

        // R1: river with centerline X.
        var identityId = InsertFirstSlice(
            project.ProjectId, mapId, "river",
            """{"canonical_name":"River","river_class":"perennial"}""",
            Membership(Manifest(componentX, assetA.AssetId, assetA.ContentHash, "centerline", "line_string")));
        var r1 = _core.FindMapInitialStateRevisionState(project.ProjectId, mapId)!;

        // R2 (child of R1): X removed, Y published.
        var r2 = MapInitialStateService.AppendRevision(
            _core, project.ProjectId, mapId,
            r1.Cursor.ActiveRevisionId, r1.Cursor.CursorVersion,
            [new InitialObjectWrite
            {
                ObjectIdentityId = identityId,
                MembershipPayloadJson = Membership(
                    Manifest(componentY, assetA.AssetId, assetA.ContentHash, "centerline", "line_string"))
                    .MembershipPayloadJson,
            }],
            Now + 20);

        // Undo to R1, then publish an abandoned sibling branch R3 that also removes X.
        var undone = MapInitialStateService.Undo(
            _core, project.ProjectId, mapId,
            r2.Cursor.ActiveRevisionId, r2.Cursor.CursorVersion, Now + 21);
        Assert.Equal(r1.Cursor.ActiveRevisionId, undone.Cursor.ActiveRevisionId);
        var r3 = MapInitialStateService.AppendRevision(
            _core, project.ProjectId, mapId,
            undone.Cursor.ActiveRevisionId, undone.Cursor.CursorVersion,
            [new InitialObjectWrite
            {
                ObjectIdentityId = identityId,
                MembershipPayloadJson = Membership(
                    Manifest(componentZ, assetA.AssetId, assetA.ContentHash, "centerline", "line_string"))
                    .MembershipPayloadJson,
            }],
            Now + 22);
        Assert.NotEqual(r2.Cursor.ActiveRevisionId, r3.Cursor.ActiveRevisionId);

        // R4 (child of R3, the other branch): reintroducing X is rejected even though X never
        // existed in R3 — it was consumed by the committed R2 branch.
        var reintroduced = Assert.Throws<CoreDomainConflictException>(() =>
            MapInitialStateService.AppendRevision(
                _core, project.ProjectId, mapId,
                r3.Cursor.ActiveRevisionId, r3.Cursor.CursorVersion,
                [new InitialObjectWrite
                {
                    ObjectIdentityId = identityId,
                    MembershipPayloadJson = Membership(
                        Manifest(componentX, assetA.AssetId, assetA.ContentHash, "centerline", "line_string"))
                        .MembershipPayloadJson,
                }],
                Now + 23));
        Assert.Contains("不得重新分配", reintroduced.Message);

        var after = _core.FindMapInitialStateRevisionState(project.ProjectId, mapId)!;
        Assert.Equal(r3.Cursor.ActiveRevisionId, after.Cursor.ActiveRevisionId);
    }
}
