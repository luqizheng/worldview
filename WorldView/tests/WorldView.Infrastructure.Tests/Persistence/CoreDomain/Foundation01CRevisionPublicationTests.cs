using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using WorldView.Application.UseCases;
using WorldView.Domain.Assets;
using WorldView.Domain.Geometry;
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

    private readonly SqliteMemoryDatabase _database = new();
    private readonly SqliteCoreDomainDatabase _core;

    public Foundation01CRevisionPublicationTests() => _core = _database.Core;

    public void Dispose() =>
        _database.DisposeAsync().AsTask().GetAwaiter().GetResult();

    private SqliteConnectionAccess Access() => _database.Access;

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
        var core = _core;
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
            _ = SpatialReferenceFixtureSeed.SeedDefinition(Access(), TestSpatialReference(project.ProjectId));
            SpatialReferenceFixtureSeed.SeedBinding(_database.Access,  project.ProjectId, mapPlan.Map.MapId, SpatialReferenceId, Now + 2);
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
            projectId, asset.AssetId, GeometryEnvelopeValidator.Validate(bytes, TestPrecisionEnvelopeProfile.Create("test-01c:coordinate-precision-v1")), Now + 4);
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

    [Fact]
    public void MapExtent_DeclareChangeMemberEditUndoRedoAndClearUseImmutableRevisionHistory()
    {
        var (project, mapId) = SeedMap(withPrecisionProfile: true);
        var initial = _core.FindMapInitialStateRevisionState(project.ProjectId, mapId)!;
        Assert.Null(initial.Snapshot.Extent);
        Assert.Equal(2, initial.Snapshot.Revision.BaselineSchemaVersion);

        var firstExtent = new MapExtent(
            -12345678901234567890.12345678m, -20.25m, 100.0000000000000000000000001m, 200.5m);
        var declared = MapInitialStateService.DeclareMapExtent(
            _core, project.ProjectId, mapId,
            initial.Cursor.ActiveRevisionId, initial.Cursor.CursorVersion,
            firstExtent, Now + 10);
        Assert.Equal(firstExtent, declared.Snapshot.Extent);
        Assert.Equal(3, declared.Snapshot.Revision.BaselineSchemaVersion);

        var secondExtent = new MapExtent(-500m, -300m, 800m, 900m);
        var changed = MapInitialStateService.DeclareMapExtent(
            _core, project.ProjectId, mapId,
            declared.Cursor.ActiveRevisionId, declared.Cursor.CursorVersion,
            secondExtent, Now + 11);
        Assert.Equal(secondExtent, changed.Snapshot.Extent);
        Assert.Contains("\"extent\"", changed.Snapshot.Revision.OperationPayloadJson);
        Assert.Contains("\"minX\":\"-12345678901234567890.12345678\"", changed.Snapshot.Revision.OperationPayloadJson);

        // Ordinary member edits preserve the complete parent extent and remain v3.
        var memberEdit = MapInitialStateService.AppendRevision(
            _core, project.ProjectId, mapId,
            changed.Cursor.ActiveRevisionId, changed.Cursor.CursorVersion,
            Array.Empty<InitialObjectWrite>(), Now + 12);
        Assert.Equal(secondExtent, memberEdit.Snapshot.Extent);
        Assert.Equal(3, memberEdit.Snapshot.Revision.BaselineSchemaVersion);

        var undone = MapInitialStateService.Undo(
            _core, project.ProjectId, mapId,
            memberEdit.Cursor.ActiveRevisionId, memberEdit.Cursor.CursorVersion, Now + 13);
        Assert.Equal(secondExtent, undone.Snapshot.Extent);
        var redone = MapInitialStateService.Redo(
            _core, project.ProjectId, mapId,
            undone.Cursor.ActiveRevisionId, undone.Cursor.CursorVersion, null, Now + 14);
        Assert.Equal(secondExtent, redone.Snapshot.Extent);

        var cleared = MapInitialStateService.ClearMapExtent(
            _core, project.ProjectId, mapId,
            redone.Cursor.ActiveRevisionId, redone.Cursor.CursorVersion, Now + 15);
        Assert.Null(cleared.Snapshot.Extent);
        Assert.Equal(2, cleared.Snapshot.Revision.BaselineSchemaVersion);
        Assert.Contains("\"to\":null", cleared.Snapshot.Revision.OperationPayloadJson);

        var restored = MapInitialStateService.Undo(
            _core, project.ProjectId, mapId,
            cleared.Cursor.ActiveRevisionId, cleared.Cursor.CursorVersion, Now + 16);
        Assert.Equal(secondExtent, restored.Snapshot.Extent);
        var clearedAgain = MapInitialStateService.Redo(
            _core, project.ProjectId, mapId,
            restored.Cursor.ActiveRevisionId, restored.Cursor.CursorVersion, null, Now + 17);
        Assert.Null(clearedAgain.Snapshot.Extent);
    }

    [Fact]
    public void ObjectInsertion_InheritsDeclaredExtentFromActiveParentRevision()
    {
        var (project, mapId) = SeedMap(withPrecisionProfile: true);
        var initial = _core.FindMapInitialStateRevisionState(project.ProjectId, mapId)!;
        var extent = new MapExtent(-100m, -200m, 300m, 400m);
        var declared = MapInitialStateService.DeclareMapExtent(
            _core, project.ProjectId, mapId,
            initial.Cursor.ActiveRevisionId, initial.Cursor.CursorVersion, extent, Now + 10);

        var asset = CreateVerifiedAsset(project.ProjectId, EnvelopeBytes("line_string"));
        var component = Guid.NewGuid();
        _ = InsertFirstSlice(
            project.ProjectId, mapId, "river",
            """{"canonical_name":"Extent River","river_class":"perennial"}""",
            Membership(Manifest(component, asset.AssetId, asset.ContentHash, "centerline", "line_string")));

        var afterInsert = _core.FindMapInitialStateRevisionState(project.ProjectId, mapId)!;
        Assert.Equal(extent, afterInsert.Snapshot.Extent);
        Assert.Equal(3, afterInsert.Snapshot.Revision.BaselineSchemaVersion);
    }

    [Fact]
    public void MapExtent_RequiresBoundSupportedSpatialReferenceAndStaleCursorConflictWins()
    {
        var (project, mapId) = SeedMap(withPrecisionProfile: false);
        ExecuteRaw($"UPDATE core_map SET spatial_reference_id = NULL WHERE map_id = '{mapId:D}';");
        var state = _core.FindMapInitialStateRevisionState(project.ProjectId, mapId)!;
        var extent = new MapExtent(0m, 0m, 10m, 10m);

        Assert.Throws<CoreDomainConflictException>(() =>
            MapInitialStateService.DeclareMapExtent(
                _core, project.ProjectId, mapId,
                Guid.NewGuid(), state.Cursor.CursorVersion, extent, Now + 10));
        Assert.Throws<CoreDomainConflictException>(() =>
            MapInitialStateService.DeclareMapExtent(
                _core, project.ProjectId, mapId,
                state.Cursor.ActiveRevisionId, state.Cursor.CursorVersion, extent, Now + 11));
        Assert.Throws<CoreDomainConflictException>(() =>
            MapInitialStateService.ClearMapExtent(
                _core, project.ProjectId, mapId,
                state.Cursor.ActiveRevisionId, state.Cursor.CursorVersion, Now + 12));

        Assert.Equal(state.Cursor.ActiveRevisionId,
            _core.FindMapInitialStateRevisionState(project.ProjectId, mapId)!.Cursor.ActiveRevisionId);
    }

    [Fact]
    public void DirectPersistenceAppend_CannotBypassExtentShapeOrSpatialReferenceRules()
    {
        var (project, mapId) = SeedMap(withPrecisionProfile: false);
        ExecuteRaw($"UPDATE core_map SET spatial_reference_id = NULL WHERE map_id = '{mapId:D}';");
        var state = _core.FindMapInitialStateRevisionState(project.ProjectId, mapId)!;
        var extent = new MapExtent(0m, 0m, 10m, 10m);

        var unsupportedReferencePlan = new AppendMapInitialStateRevisionPlan
        {
            ProjectId = project.ProjectId,
            MapId = mapId,
            InitialStateId = state.Cursor.InitialStateId,
            ExpectedActiveRevisionId = state.Cursor.ActiveRevisionId,
            ExpectedCursorVersion = state.Cursor.CursorVersion,
            RevisionId = Guid.NewGuid(),
            Members = Array.Empty<InitialObjectWrite>(),
            Extent = extent,
            BaselineSchemaVersion = 3,
            ContentFingerprint = InitialStateFingerprint.Compute(3, Array.Empty<InitialObjectWrite>(), extent),
            OperationPayloadJson = InitialStateRevisionRules.BuildOperationPayload(
                state.Snapshot.Revision.ContentFingerprint,
                InitialStateFingerprint.Compute(3, Array.Empty<InitialObjectWrite>(), extent),
                state.Snapshot.Members,
                Array.Empty<InitialObjectWrite>(),
                null,
                extent),
            NowUtcMs = Now + 10,
        };
        Assert.Throws<CoreDomainConflictException>(() => _core.AppendMapInitialStateRevision(unsupportedReferencePlan));

        var invalidRectanglePlan = unsupportedReferencePlan with
        {
            RevisionId = Guid.NewGuid(),
            Extent = new MapExtent(5m, 0m, 5m, 10m),
            ContentFingerprint = new string('0', 64),
            OperationPayloadJson = "{}",
        };
        Assert.Throws<ArgumentOutOfRangeException>(() => _core.AppendMapInitialStateRevision(invalidRectanglePlan));
        Assert.Equal(state.Cursor.ActiveRevisionId,
            _core.FindMapInitialStateRevisionState(project.ProjectId, mapId)!.Cursor.ActiveRevisionId);
    }

    [Fact]
    public void ApplicationDeclareExtentUseCase_IdenticalRedeclarationIsNoOpButStillChecksCursor()
    {
        var (project, mapId) = SeedMap(withPrecisionProfile: true);
        var initial = _core.FindMapInitialStateRevisionState(project.ProjectId, mapId)!;
        var extent = new MapExtent(-10m, -20m, 30m, 40m);
        var useCase = new DeclareMapExtentUseCase(_core);

        var declared = useCase.Execute(new DeclareMapExtentRequest
        {
            ProjectId = project.ProjectId,
            MapId = mapId,
            ExpectedActiveRevisionId = initial.Cursor.ActiveRevisionId,
            ExpectedCursorVersion = initial.Cursor.CursorVersion,
            Extent = extent,
        });
        var revisionCount = CountRows("core_map_initial_state_revision", $"WHERE map_id = '{mapId:D}'");

        var noOp = useCase.Execute(new DeclareMapExtentRequest
        {
            ProjectId = project.ProjectId,
            MapId = mapId,
            ExpectedActiveRevisionId = declared.Cursor.ActiveRevisionId,
            ExpectedCursorVersion = declared.Cursor.CursorVersion,
            Extent = extent,
        });
        Assert.Equal(declared.Cursor.ActiveRevisionId, noOp.Cursor.ActiveRevisionId);
        Assert.Equal(revisionCount,
            CountRows("core_map_initial_state_revision", $"WHERE map_id = '{mapId:D}'"));

        Assert.Throws<CoreDomainConflictException>(() =>
            useCase.Execute(new DeclareMapExtentRequest
            {
                ProjectId = project.ProjectId,
                MapId = mapId,
                ExpectedActiveRevisionId = initial.Cursor.ActiveRevisionId,
                ExpectedCursorVersion = initial.Cursor.CursorVersion,
                Extent = extent,
            }));
    }

    [Fact]
    public void NonCanonicalPersistedExtentCoordinate_ReadFailsClosed()
    {
        var (project, mapId) = SeedMap(withPrecisionProfile: true);
        var initial = _core.FindMapInitialStateRevisionState(project.ProjectId, mapId)!;
        var declared = MapInitialStateService.DeclareMapExtent(
            _core, project.ProjectId, mapId,
            initial.Cursor.ActiveRevisionId, initial.Cursor.CursorVersion,
            new MapExtent(-12.5m, -20m, 30m, 40m), Now + 10);

        ExecuteRaw("DROP TRIGGER trg_core_map_initial_state_revision_no_update;");
        ExecuteRaw(
            $"UPDATE core_map_initial_state_revision SET extent_min_x = '01' "
            + $"WHERE revision_id = '{declared.Cursor.ActiveRevisionId:D}';");

        Assert.Throws<CoreDomainDataException>(() =>
            MapInitialStateService.ReadActiveState(_core, project.ProjectId, mapId));
    }

    [Fact]
    public void UndoRedo_SelectedSiblingBranchRestoresItsOwnDeclaredExtent()
    {
        var (project, mapId) = SeedMap(withPrecisionProfile: true);
        var root = _core.FindMapInitialStateRevisionState(project.ProjectId, mapId)!;
        var firstExtent = new MapExtent(0m, 0m, 100m, 100m);
        var declared = MapInitialStateService.DeclareMapExtent(
            _core, project.ProjectId, mapId,
            root.Cursor.ActiveRevisionId, root.Cursor.CursorVersion, firstExtent, Now + 10);

        var firstBranchExtent = new MapExtent(-10m, -10m, 110m, 110m);
        var firstBranch = MapInitialStateService.DeclareMapExtent(
            _core, project.ProjectId, mapId,
            declared.Cursor.ActiveRevisionId, declared.Cursor.CursorVersion, firstBranchExtent, Now + 11);

        var backToParent = MapInitialStateService.Undo(
            _core, project.ProjectId, mapId,
            firstBranch.Cursor.ActiveRevisionId, firstBranch.Cursor.CursorVersion, Now + 12);
        var siblingExtent = new MapExtent(-50m, -50m, 150m, 150m);
        var sibling = MapInitialStateService.DeclareMapExtent(
            _core, project.ProjectId, mapId,
            backToParent.Cursor.ActiveRevisionId, backToParent.Cursor.CursorVersion, siblingExtent, Now + 13);

        var parentAgain = MapInitialStateService.Undo(
            _core, project.ProjectId, mapId,
            sibling.Cursor.ActiveRevisionId, sibling.Cursor.CursorVersion, Now + 14);
        var selectedFirst = MapInitialStateService.SelectRedoChild(
            _core, project.ProjectId, mapId,
            parentAgain.Cursor.ActiveRevisionId, parentAgain.Cursor.CursorVersion,
            firstBranch.Cursor.ActiveRevisionId, Now + 15);
        var redoneFirst = MapInitialStateService.Redo(
            _core, project.ProjectId, mapId,
            selectedFirst.Cursor.ActiveRevisionId, selectedFirst.Cursor.CursorVersion, null, Now + 16);
        Assert.Equal(firstBranchExtent, redoneFirst.Snapshot.Extent);

        var parentOnceMore = MapInitialStateService.Undo(
            _core, project.ProjectId, mapId,
            redoneFirst.Cursor.ActiveRevisionId, redoneFirst.Cursor.CursorVersion, Now + 17);
        var selectedSibling = MapInitialStateService.SelectRedoChild(
            _core, project.ProjectId, mapId,
            parentOnceMore.Cursor.ActiveRevisionId, parentOnceMore.Cursor.CursorVersion,
            sibling.Cursor.ActiveRevisionId, Now + 18);
        var redoneSibling = MapInitialStateService.Redo(
            _core, project.ProjectId, mapId,
            selectedSibling.Cursor.ActiveRevisionId, selectedSibling.Cursor.CursorVersion, null, Now + 19);
        Assert.Equal(siblingExtent, redoneSibling.Snapshot.Extent);
    }

    [Fact]
    public void UnsupportedSpatialReferenceUnitAndAxisAreRejectedByDomainAndPersistencePort()
    {
        // One database holds exactly one project (CD-01 invariant), so both unsupported-frame
        // scenarios use separate maps inside the same project instead of two projects.
        var project = SeedProject();
        _core.InsertProject(ProjectCreationPlan.Create(project));

        Guid CreateUnboundMap(string name)
        {
            var mapPlan = MapRules.CreateMap(project, name, Now + 1);
            mapPlan = mapPlan with
            {
                Map = mapPlan.Map with { MapSpaceId = Guid.NewGuid().ToString("N") },
            };
            _core.CreateMapStructure(mapPlan);
            return mapPlan.Map.MapId;
        }

        var unitMapId = CreateUnboundMap("extent-unit-map");
        var unsupportedUnitId = "test-extent:meters";
        var unsupportedUnit = SpatialReferenceRules.Create(TestSpatialReference(project.ProjectId) with
        {
            SpatialReferenceId = unsupportedUnitId,
            Kind = SpatialReferenceKind.Projected,
            CoordinateUnit = "meter",
            PrecisionProfile = null,
            DefinitionFingerprint = string.Empty,
        });
        SpatialReferenceService.RegisterDefinition(_core, unsupportedUnit);
        SpatialReferenceFixtureSeed.SeedBinding(Access(), project.ProjectId, unitMapId, unsupportedUnitId, Now + 5);

        var unitState = _core.FindMapInitialStateRevisionState(project.ProjectId, unitMapId)!;
        var extent = new MapExtent(0m, 0m, 10m, 10m);
        Assert.Throws<CoreDomainConflictException>(() =>
            MapInitialStateService.DeclareMapExtent(
                _core, project.ProjectId, unitMapId,
                unitState.Cursor.ActiveRevisionId, unitState.Cursor.CursorVersion, extent, Now + 6));

        var axisMapId = CreateUnboundMap("extent-axis-map");
        var unsupportedAxisId = "test-extent:yx";
        var unsupportedAxis = SpatialReferenceRules.Create(TestSpatialReference(project.ProjectId) with
        {
            SpatialReferenceId = unsupportedAxisId,
            AxisOrder = SpatialAxisOrder.YX,
            PrecisionProfile = null,
            DefinitionFingerprint = string.Empty,
        });
        SpatialReferenceService.RegisterDefinition(_core, unsupportedAxis);
        SpatialReferenceFixtureSeed.SeedBinding(Access(), project.ProjectId, axisMapId, unsupportedAxisId, Now + 7);

        var axisState = _core.FindMapInitialStateRevisionState(project.ProjectId, axisMapId)!;
        var fingerprint = InitialStateFingerprint.Compute(3, Array.Empty<InitialObjectWrite>(), extent);
        var plan = new AppendMapInitialStateRevisionPlan
        {
            ProjectId = project.ProjectId,
            MapId = axisMapId,
            InitialStateId = axisState.Cursor.InitialStateId,
            ExpectedActiveRevisionId = axisState.Cursor.ActiveRevisionId,
            ExpectedCursorVersion = axisState.Cursor.CursorVersion,
            RevisionId = Guid.NewGuid(),
            Members = Array.Empty<InitialObjectWrite>(),
            Extent = extent,
            BaselineSchemaVersion = 3,
            ContentFingerprint = fingerprint,
            OperationPayloadJson = InitialStateRevisionRules.BuildOperationPayload(
                axisState.Snapshot.Revision.ContentFingerprint,
                fingerprint,
                axisState.Snapshot.Members,
                Array.Empty<InitialObjectWrite>(),
                null,
                extent),
            NowUtcMs = Now + 8,
        };
        Assert.Throws<CoreDomainConflictException>(() => _core.AppendMapInitialStateRevision(plan));
    }

    [Fact]
    public void DirectPersistenceAppend_CannotCreateNewLegacyV1Revision()
    {
        var (project, mapId) = SeedMap(withPrecisionProfile: false);
        var state = _core.FindMapInitialStateRevisionState(project.ProjectId, mapId)!;
        var childFingerprint = InitialStateFingerprint.Compute(1, Array.Empty<InitialObjectWrite>());
        var plan = new AppendMapInitialStateRevisionPlan
        {
            ProjectId = project.ProjectId,
            MapId = mapId,
            InitialStateId = state.Cursor.InitialStateId,
            ExpectedActiveRevisionId = state.Cursor.ActiveRevisionId,
            ExpectedCursorVersion = state.Cursor.CursorVersion,
            RevisionId = Guid.NewGuid(),
            Members = Array.Empty<InitialObjectWrite>(),
            Extent = null,
            BaselineSchemaVersion = 1,
            ContentFingerprint = childFingerprint,
            OperationPayloadJson = InitialStateRevisionRules.BuildOperationPayload(
                state.Snapshot.Revision.ContentFingerprint,
                childFingerprint,
                state.Snapshot.Members,
                Array.Empty<InitialObjectWrite>()),
            NowUtcMs = Now + 10,
        };

        Assert.Throws<CoreDomainConflictException>(() => _core.AppendMapInitialStateRevision(plan));

        var after = _core.FindMapInitialStateRevisionState(project.ProjectId, mapId)!;
        Assert.Equal(state.Cursor.ActiveRevisionId, after.Cursor.ActiveRevisionId);
        Assert.Equal(state.Cursor.CursorVersion, after.Cursor.CursorVersion);
        Assert.Equal(1, CountRows("core_map_initial_state_revision", $"WHERE map_id = '{mapId:D}'"));
    }

}
