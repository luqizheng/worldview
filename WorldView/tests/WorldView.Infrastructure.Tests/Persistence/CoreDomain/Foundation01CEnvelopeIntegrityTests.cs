using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using WorldView.Application.Bootstrap;
using WorldView.Application.UseCases;
using WorldView.Domain.Assets;
using WorldView.Domain.Geometry;
using WorldView.Domain.Maps;
using WorldView.Domain.Objects;
using WorldView.Domain.Persistence;
using WorldView.Domain.Projects;
using WorldView.Infrastructure.Assets;
using WorldView.Infrastructure.Persistence;
using WorldView.Infrastructure.Persistence.CoreDomain;
using Xunit;

namespace WorldView.Infrastructure.Tests.Persistence.CoreDomain;

/// <summary>
/// FOUNDATION-01C-R2 §7: geometry envelope semantic validation evidence at the low-level formal
/// insertion boundary. Every test calls <see cref="ObjectCreationService.InsertObject"/> directly
/// (never the Application use case) against a real SQLite package, so a bypass of the Application
/// layer cannot hide a missing gate. Each rejection proves that Object, registration, definition,
/// revision, member, link, cursor and reservation are unchanged.
/// </summary>
public sealed class Foundation01CEnvelopeIntegrityTests : IDisposable
{
    private const long Now = 30_000L;
    private const string ProfileId = "test-01c-r2:coordinate-precision-v1";
    private const string OtherProfileId = "test-01c-r2:coordinate-precision-v2";
    private const string SpatialReferenceId = "test-01c-r2:local-cartesian-v1";
    private const string OtherSpatialReferenceId = "test-01c-r2:local-cartesian-v2";

    private readonly string _root;
    private readonly SqlitePackageDatabase _database;
    private readonly SqliteCoreDomainDatabase _core;

    public Foundation01CEnvelopeIntegrityTests()
    {
        _root = Path.Combine(Path.GetTempPath(), $"wv-01c-r2-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_root);
        _database = (SqlitePackageDatabase)new SqlitePackageDatabaseFactory()
            .CreateForFile(Path.Combine(_root, "project.sqlite"));
        _database.OpenAsync().GetAwaiter().GetResult();
        new ApplicationBootstrapper().InitializeNewDatabaseAsync(_database, DateTimeOffset.UtcNow)
            .GetAwaiter().GetResult();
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

    private SqliteException ExecuteRawExpectingFailure(string sql) =>
        Assert.Throws<SqliteException>(() => ExecuteRaw(sql));

    // ---- fixtures ----

    private (ProjectRecord Project, Guid MapId) SeedMap(
        string? profileId = ProfileId,
        string spatialReferenceId = SpatialReferenceId,
        string coordinateUnit = GeometryAssetEnvelope.WorldUnit,
        SpatialAxisOrder axisOrder = SpatialAxisOrder.XY)
    {
        var project = ProjectRules.CreateProject("R2 envelope", Now);
        _core.InsertProject(ProjectCreationPlan.Create(project));
        var mapPlan = MapRules.CreateMap(project, "R2 Map", Now + 1);
        mapPlan = mapPlan with
        {
            Map = mapPlan.Map with { MapSpaceId = Guid.NewGuid().ToString("N") },
        };
        _core.CreateMapStructure(mapPlan);

        if (profileId is not null)
        {
            _ = SpatialReferenceService.RegisterDefinition(
                _core, TestSpatialReference(project.ProjectId, spatialReferenceId, profileId, coordinateUnit, axisOrder));
            _ = MapSpatialReferenceService.BindInitial(
                _core, project.ProjectId, mapPlan.Map.MapId, spatialReferenceId, Now + 2);
        }

        return (project, mapPlan.Map.MapId);
    }

    private static SpatialReferenceDefinitionRecord TestSpatialReference(
        Guid projectId,
        string spatialReferenceId,
        string profileId,
        string coordinateUnit = GeometryAssetEnvelope.WorldUnit,
        SpatialAxisOrder axisOrder = SpatialAxisOrder.XY) => new()
    {
        ProjectId = projectId,
        SpatialReferenceId = spatialReferenceId,
        DefinitionVersion = 1,
        Kind = SpatialReferenceKind.LocalCartesian,
        CoordinateUnit = coordinateUnit,
        AxisOrder = axisOrder,
        Dimension = 2,
        ValidDomainJson = """{"max_x":"1000000","max_y":"1000000","min_x":"-1000000","min_y":"-1000000"}""",
        WrapBehavior = SpatialWrapBehavior.None,
        VerticalReferenceId = null,
        PrecisionProfile = new CoordinatePrecisionProfileRecord
        {
            ProfileId = profileId,
            Version = 1,
            CoordinateUnit = coordinateUnit,
            AxisOrder = axisOrder,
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

    private static byte[] EnvelopeBytes(
        string family,
        string profileId = ProfileId,
        string spatialReferenceId = SpatialReferenceId,
        long formatVersion = 1,
        int dimension = 2,
        string axisOrder = "XY",
        string unit = GeometryAssetEnvelope.WorldUnit)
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
            format_version = formatVersion,
            spatial_reference_id = spatialReferenceId,
            axis_order = axisOrder,
            unit,
            coordinate_precision_profile_id = profileId,
            geometry_family = family,
            dimension,
            body,
        }));
    }

    /// <summary>Verified bytes only — no envelope evidence (R2: integrity is not authorization).</summary>
    private AssetRecord RegisterVerified(Guid projectId, byte[] bytes)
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

    /// <summary>Verified bytes plus envelope evidence produced by the trusted validator.</summary>
    private AssetRecord RegisterValidated(Guid projectId, byte[] bytes)
    {
        var asset = RegisterVerified(projectId, bytes);
        _core.RecordAssetEnvelopeValidation(
            projectId, asset.AssetId, GeometryEnvelopeValidator.Validate(bytes), Now + 4);
        return asset;
    }

    private static InitialObjectMembership Membership(
        AssetRecord asset,
        string role,
        string family,
        Guid? componentId = null,
        int dimension = 2,
        string spatialReferenceId = SpatialReferenceId,
        string? contentHash = null) => new()
    {
        MembershipPayloadJson = CanonicalJson.Canonicalize(JsonSerializer.Serialize(new
        {
            geometry_components = new[]
            {
                new
                {
                    geometry_component_id = (componentId ?? Guid.NewGuid()).ToString("D"),
                    geometry_role = role,
                    geometry_family = family,
                    dimension,
                    spatial_reference_id = spatialReferenceId,
                    geometry_schema_version = 1,
                    asset_id = asset.AssetId.ToString("D"),
                    content_hash = contentHash ?? asset.ContentHash,
                },
            },
        })),
    };

    private static string Definition(string typeKey) => typeKey switch
    {
        "point_of_interest" => """{"canonical_name":"Spring","poi_category":"natural_feature"}""",
        "river" => """{"canonical_name":"River","river_class":"perennial"}""",
        "landmass" => """{"canonical_name":"Island","landform_class":"island"}""",
        _ => throw new ArgumentOutOfRangeException(nameof(typeKey)),
    };

    private (Guid ReservationId, Guid IdentityId) Bind(Guid projectId, string typeKey)
    {
        var allocation = ObjectIdReservationService.ReserveByTypeKey(_core, projectId, typeKey, null, Now + 5);
        var bound = ObjectIdReservationService.Bind(
            _core, projectId, allocation.Reservation.ReservationId,
            ObjectSharingScope.ProjectShared, null, Now + 6);
        return (allocation.Reservation.ReservationId, bound.ObjectIdentityId!.Value);
    }

    private void InsertDirectly(
        Guid projectId,
        Guid reservationId,
        Guid identityId,
        string typeKey,
        Guid mapId,
        InitialObjectMembership membership)
    {
        ObjectCreationService.InsertObject(
            _core, projectId, reservationId,
            new ObjectDefinitionRecord
            {
                ProjectId = projectId,
                ObjectIdentityId = identityId,
                DefinitionSchemaVersion = BuiltinObjectTypes.DescriptorSchemaVersion,
                DefinitionPayloadJson = Definition(typeKey),
                DefinitionHash = string.Empty,
                UpdatedAtUtcMs = Now + 7,
            },
            new MapObjectRegistration { MapObjectRefId = Guid.NewGuid(), MapId = mapId },
            membership,
            Now + 7);
    }

    private sealed record FormalState(
        Guid ActiveRevisionId,
        long CursorVersion,
        long RevisionCount,
        long MemberCount,
        long LinkCount,
        long RegistrationCount);

    private FormalState ReadFormalState(Guid projectId, Guid mapId)
    {
        var state = _core.FindMapInitialStateRevisionState(projectId, mapId)
            ?? throw new CoreDomainDataException("Map 缺少 Initial State cursor。");
        return new FormalState(
            state.Cursor.ActiveRevisionId,
            state.Cursor.CursorVersion,
            CountRows("core_map_initial_state_revision", $"WHERE project_id = '{projectId:D}'"),
            CountRows("core_map_initial_state_revision_member", $"WHERE project_id = '{projectId:D}'"),
            CountRows("core_map_initial_state_revision_asset", $"WHERE project_id = '{projectId:D}'"),
            CountRows("core_map_object_ref", $"WHERE project_id = '{projectId:D}'"));
    }

    private void AssertNoFormalInsertion(
        Guid projectId,
        Guid mapId,
        Guid reservationId,
        Guid identityId,
        FormalState before)
    {
        var reservation = _core.FindReservation(projectId, reservationId)!;
        Assert.Equal(ReservationState.Bound, reservation.State);
        Assert.Equal(identityId, reservation.ObjectIdentityId);
        Assert.Equal(ObjectLifecycleStatus.Draft, _core.FindObject(projectId, identityId)!.LifecycleStatus);
        Assert.Null(_core.ReadObjectDefinition(projectId, identityId));
        Assert.Null(_core.FindMapObjectRef(projectId, mapId, identityId));

        var after = ReadFormalState(projectId, mapId);
        Assert.Equal(before.ActiveRevisionId, after.ActiveRevisionId);
        Assert.Equal(before.CursorVersion, after.CursorVersion);
        Assert.Equal(before.RevisionCount, after.RevisionCount);
        Assert.Equal(before.MemberCount, after.MemberCount);
        Assert.Equal(before.LinkCount, after.LinkCount);
        Assert.Equal(before.RegistrationCount, after.RegistrationCount);
    }

    private void AssertRejectedWithoutFormalState(
        Guid projectId,
        Guid mapId,
        Guid reservationId,
        Guid identityId,
        FormalState before,
        Action action)
    {
        var error = Assert.ThrowsAny<Exception>(action);
        Assert.True(
            error is CoreDomainConflictException or CoreDomainDataException,
            $"expected a typed domain rejection, got {error.GetType().Name}: {error.Message}");
        AssertNoFormalInsertion(projectId, mapId, reservationId, identityId, before);
    }

    // ---- R2-NEG-01: arbitrary non-envelope bytes that are correctly Verified ----

    [Theory]
    [InlineData("point_of_interest", "location", "point")]
    [InlineData("river", "centerline", "line_string")]
    [InlineData("landmass", "extent", "polygon")]
    public void Neg01_NonEnvelopeBytes_VerifiedWithoutEvidence_Rejected(
        string typeKey, string role, string family)
    {
        var (project, mapId) = SeedMap();
        var bytes = Encoding.UTF8.GetBytes($"arbitrary-bytes-{Guid.NewGuid():N}");
        var asset = RegisterVerified(project.ProjectId, bytes);
        var (reservationId, identityId) = Bind(project.ProjectId, typeKey);
        var before = ReadFormalState(project.ProjectId, mapId);

        var error = Assert.Throws<CoreDomainConflictException>(() =>
            InsertDirectly(project.ProjectId, reservationId, identityId, typeKey, mapId,
                Membership(asset, role, family)));

        Assert.Contains("evidence", error.Message);
        AssertNoFormalInsertion(project.ProjectId, mapId, reservationId, identityId, before);
        Assert.Equal(0, CountRows("core_asset_geometry_validation"));
    }

    // ---- R2-NEG-02: envelope precision profile differs from the Map Spatial Reference ----

    [Fact]
    public async Task ValidateUseCase_PersistsEvidenceForEnvelopeBytes_AndRefusesNonEnvelopeBytes()
    {
        var (project, _) = SeedMap();
        await using var store = new FileAssetStore(_root);
        var useCase = new ValidateGeometryAssetEnvelopeUseCase(_core, store);

        var envelopeBytes = EnvelopeBytes("point");
        var envelopePut = await store.PutAsync(new MemoryStream(envelopeBytes));
        Assert.True(envelopePut.Success);
        var envelopeAsset = AssetService.RegisterAsset(
            _core, project.ProjectId, Guid.NewGuid(), envelopePut.ContentHash, envelopeBytes.LongLength,
            "application/json", "1", Now + 3);

        var result = await useCase.ExecuteAsync(project.ProjectId, envelopeAsset.AssetId);

        Assert.Equal("point", result.GeometryFamily);
        Assert.Equal(ProfileId, result.CoordinatePrecisionProfileId);
        Assert.Equal(AssetIntegrityState.Verified,
            _core.FindAsset(project.ProjectId, envelopeAsset.AssetId)!.IntegrityState);
        var evidence = _core.FindAssetEnvelopeValidation(project.ProjectId, envelopeAsset.AssetId);
        Assert.NotNull(evidence);
        Assert.Equal(envelopeAsset.ContentHash, evidence.ContentHash);
        Assert.Equal(AssetEnvelopeValidationRules.ValidatorVersion, evidence.ValidatorVersion);

        // Arbitrary bytes: integrity verification succeeds, envelope validation does not, so no
        // evidence exists and the Asset can never authorize geometry publication.
        var junkBytes = Encoding.UTF8.GetBytes("definitely-not-a-geometry-envelope");
        var junkPut = await store.PutAsync(new MemoryStream(junkBytes));
        Assert.True(junkPut.Success);
        var junkAsset = AssetService.RegisterAsset(
            _core, project.ProjectId, Guid.NewGuid(), junkPut.ContentHash, junkBytes.LongLength,
            "application/json", "1", Now + 3);

        await Assert.ThrowsAsync<CoreDomainDataException>(
            () => useCase.ExecuteAsync(project.ProjectId, junkAsset.AssetId));

        Assert.Null(_core.FindAssetEnvelopeValidation(project.ProjectId, junkAsset.AssetId));
        Assert.Equal(AssetIntegrityState.Verified,
            _core.FindAsset(project.ProjectId, junkAsset.AssetId)!.IntegrityState);
    }

    [Fact]
    public async Task EvidenceAndLinks_SurviveReopenWithoutReparsingBytes()
    {
        var (project, mapId) = SeedMap();
        var asset = RegisterValidated(project.ProjectId, EnvelopeBytes("point"));
        var (reservationId, identityId) = Bind(project.ProjectId, "point_of_interest");
        InsertDirectly(project.ProjectId, reservationId, identityId, "point_of_interest", mapId,
            Membership(asset, "location", "point"));

        var revisionId = _core.FindMapInitialStateRevisionState(project.ProjectId, mapId)!.Cursor.ActiveRevisionId;

        await using var reopened = new SqlitePackageDatabase(Path.Combine(_root, "project.sqlite"));
        await reopened.OpenAsync();
        var reopenedCore = new SqliteCoreDomainDatabase(reopened);

        var evidence = reopenedCore.FindAssetEnvelopeValidation(project.ProjectId, asset.AssetId);
        Assert.NotNull(evidence);
        Assert.Equal(asset.ContentHash, evidence.ContentHash);
        Assert.Equal(GeometryAssetEnvelope.FormatId, evidence.EnvelopeSchemaId);
        Assert.Equal("point", evidence.GeometryFamily);
        Assert.Equal("XY", evidence.AxisOrder);
        Assert.Equal(GeometryAssetEnvelope.WorldUnit, evidence.Unit);
        Assert.Equal(ProfileId, evidence.CoordinatePrecisionProfileId);
        Assert.Equal(SpatialReferenceId, evidence.SpatialReferenceId);
        Assert.Equal(AssetEnvelopeValidationRules.ValidatorVersion, evidence.ValidatorVersion);

        var snapshot = reopenedCore.FindMapInitialStateRevisionSnapshot(project.ProjectId, mapId, revisionId);
        Assert.NotNull(snapshot);
        Assert.Single(snapshot.Members);
    }

    // ---- closure remediation: empty Multi geometry at every insertion boundary ----

    private static byte[] MultiEnvelopeBytes(string family) => Encoding.UTF8.GetBytes(
        "{\"format_id\":\"" + GeometryAssetEnvelope.FormatId + "\",\"format_version\":1,"
        + "\"spatial_reference_id\":\"" + SpatialReferenceId + "\",\"axis_order\":\"XY\","
        + "\"unit\":\"" + GeometryAssetEnvelope.WorldUnit + "\","
        + "\"coordinate_precision_profile_id\":\"" + ProfileId + "\","
        + "\"geometry_family\":\"" + family + "\",\"dimension\":2,"
        + "\"body\":" + (family == "multi_line_string"
            ? "[[[1,2],[3,4]],[[5,6],[7,8]]]"
            : "[[[[0,0],[4,0],[4,4],[0,0]]],[[[5,5],[9,5],[9,9],[5,5]]]]") + "}");

    [Theory]
    [InlineData("river", "centerline", "multi_line_string")]
    [InlineData("landmass", "extent", "multi_polygon")]
    public void Closure_EmptyMultiGeometry_ValidatorRefusesAndPublicationStaysClosed(
        string typeKey, string role, string family)
    {
        var (project, mapId) = SeedMap();
        var emptyBody = Encoding.UTF8.GetBytes(
            "{\"format_id\":\"" + GeometryAssetEnvelope.FormatId + "\",\"format_version\":1,"
            + "\"spatial_reference_id\":\"" + SpatialReferenceId + "\",\"axis_order\":\"XY\","
            + "\"unit\":\"" + GeometryAssetEnvelope.WorldUnit + "\","
            + "\"coordinate_precision_profile_id\":\"" + ProfileId + "\","
            + "\"geometry_family\":\"" + family + "\",\"dimension\":2,\"body\":[]}");

        // (a) The real Core Domain validator refuses the empty body at the geometry-body
        //     validation stage, so no envelope evidence can ever exist for these bytes.
        var validatorError = Assert.Throws<CoreDomainDataException>(
            () => GeometryEnvelopeValidator.Validate(emptyBody));
        Assert.Contains("空数组", validatorError.Message);

        // (b) An Asset holding exactly those bytes stays closed to publication: the Domain gate
        //     and the SQLite transaction both require evidence, so the formal insertion rejects
        //     with no revision, member, link, cursor advance or reservation transition.
        var asset = RegisterVerified(project.ProjectId, emptyBody);
        var (reservationId, identityId) = Bind(project.ProjectId, typeKey);
        var before = ReadFormalState(project.ProjectId, mapId);

        AssertRejectedWithoutFormalState(project.ProjectId, mapId, reservationId, identityId, before, () =>
            InsertDirectly(project.ProjectId, reservationId, identityId, typeKey, mapId,
                Membership(asset, role, family)));

        Assert.Equal(0, CountRows(
            "core_asset_geometry_validation", $"WHERE project_id = '{project.ProjectId:D}'"));
        Assert.Equal(0, CountRows("core_map_initial_state_revision_asset"));
    }

    [Theory]
    [InlineData("river", "centerline", "multi_line_string")]
    [InlineData("landmass", "extent", "multi_polygon")]
    public void Closure_NonEmptyMultiGeometry_IsSuccessfullyPublished(
        string typeKey, string role, string family)
    {
        var (project, mapId) = SeedMap();
        var componentId = Guid.NewGuid();
        var asset = RegisterValidated(project.ProjectId, MultiEnvelopeBytes(family));
        var (reservationId, identityId) = Bind(project.ProjectId, typeKey);

        InsertDirectly(project.ProjectId, reservationId, identityId, typeKey, mapId,
            Membership(asset, role, family, componentId));

        var state = _core.FindMapInitialStateRevisionState(project.ProjectId, mapId)!;
        Assert.Equal(1, state.Snapshot.Revision.RevisionNumber);
        Assert.Equal(ReservationState.Inserted, _core.FindReservation(project.ProjectId, reservationId)!.State);
        Assert.Equal(
            new[] { $"{identityId:D}|{componentId:D}|{role}|{asset.AssetId:D}" },
            ReadLinks(state.Cursor.ActiveRevisionId));
    }

    // ---- evidence immutability and replay rules ----

    [Fact]
    public void EvidenceRow_CannotBeUpdatedOrDeleted()
    {
        var (project, _) = SeedMap();
        var asset = RegisterValidated(project.ProjectId, EnvelopeBytes("point"));

        var update = ExecuteRawExpectingFailure($"""
            UPDATE core_asset_geometry_validation
            SET spatial_reference_id = 'tampered'
            WHERE project_id = '{project.ProjectId:D}' AND asset_id = '{asset.AssetId:D}';
            """);
        Assert.Contains("immutable", update.Message, StringComparison.OrdinalIgnoreCase);

        var delete = ExecuteRawExpectingFailure($"""
            DELETE FROM core_asset_geometry_validation
            WHERE project_id = '{project.ProjectId:D}' AND asset_id = '{asset.AssetId:D}';
            """);
        Assert.Contains("immutable", delete.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void RecordingEvidence_RequiresVerifiedAssetAndMatchingProof()
    {
        var (project, _) = SeedMap();
        var bytes = EnvelopeBytes("point");
        var proof = GeometryEnvelopeValidator.Validate(bytes);

        // Unverified Asset cannot receive envelope evidence.
        var unverified = AssetService.RegisterAsset(
            _core, project.ProjectId, Guid.NewGuid(), AssetRules.Sha256Hex(bytes), bytes.LongLength,
            "application/json", "1", Now + 3);
        Assert.Throws<CoreDomainConflictException>(() =>
            _core.RecordAssetEnvelopeValidation(project.ProjectId, unverified.AssetId, proof, Now + 4));

        // Verified Asset accepts the matching proof once, and identical replay is idempotent.
        var verified = RegisterVerified(project.ProjectId, bytes);
        _core.RecordAssetEnvelopeValidation(project.ProjectId, verified.AssetId, proof, Now + 4);
        _core.RecordAssetEnvelopeValidation(project.ProjectId, verified.AssetId, proof, Now + 5);
        Assert.Equal(1, CountRows(
            "core_asset_geometry_validation", $"WHERE project_id = '{project.ProjectId:D}'"));
    }

    // ---- evidence generation flow (Application, real bytes) ----

    [Fact]
    public async Task ValidateUseCase_PersistsEvidenceForEnvelopeBytes_AndRefusesNonEnvelopeBytes()
    {
        var (project, _) = SeedMap();
        await using var store = new FileAssetStore(_root);
        var useCase = new ValidateGeometryAssetEnvelopeUseCase(_core, store);

        var envelopeBytes = EnvelopeBytes("point");
        var envelopePut = await store.PutAsync(new MemoryStream(envelopeBytes));
        Assert.True(envelopePut.Success);
        var envelopeAsset = AssetService.RegisterAsset(
            _core, project.ProjectId, Guid.NewGuid(), envelopePut.ContentHash, envelopeBytes.LongLength,
            "application/json", "1", Now + 3);

        var result = await useCase.ExecuteAsync(project.ProjectId, envelopeAsset.AssetId);

        Assert.Equal("point", result.GeometryFamily);
        Assert.Equal(ProfileId, result.CoordinatePrecisionProfileId);
        Assert.Equal(AssetIntegrityState.Verified,
            _core.FindAsset(project.ProjectId, envelopeAsset.AssetId)!.IntegrityState);
        var evidence = _core.FindAssetEnvelopeValidation(project.ProjectId, envelopeAsset.AssetId);
        Assert.NotNull(evidence);
        Assert.Equal(envelopeAsset.ContentHash, evidence.ContentHash);
        Assert.Equal(AssetEnvelopeValidationRules.ValidatorVersion, evidence.ValidatorVersion);

        // Arbitrary bytes: integrity verification succeeds, envelope validation does not, so no
        // evidence exists and the Asset can never authorize geometry publication.
        var junkBytes = Encoding.UTF8.GetBytes("definitely-not-a-geometry-envelope");
        var junkPut = await store.PutAsync(new MemoryStream(junkBytes));
        Assert.True(junkPut.Success);
        var junkAsset = AssetService.RegisterAsset(
            _core, project.ProjectId, Guid.NewGuid(), junkPut.ContentHash, junkBytes.LongLength,
            "application/json", "1", Now + 3);

        await Assert.ThrowsAsync<CoreDomainDataException>(
            () => useCase.ExecuteAsync(project.ProjectId, junkAsset.AssetId));

        Assert.Null(_core.FindAssetEnvelopeValidation(project.ProjectId, junkAsset.AssetId));
        Assert.Equal(AssetIntegrityState.Verified,
            _core.FindAsset(project.ProjectId, junkAsset.AssetId)!.IntegrityState);
    }

    private string[] ReadLinks(Guid revisionId) =>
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
}
