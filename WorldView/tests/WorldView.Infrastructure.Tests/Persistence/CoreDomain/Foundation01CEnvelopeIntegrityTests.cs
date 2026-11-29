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
    public void Neg02_EnvelopePrecisionProfileMismatch_RejectedAndNoEvidenceIsFabricated()
    {
        var (project, mapId) = SeedMap();
        var bytes = EnvelopeBytes("point", profileId: OtherProfileId);
        var asset = RegisterValidated(project.ProjectId, bytes);
        var (reservationId, identityId) = Bind(project.ProjectId, "point_of_interest");
        var before = ReadFormalState(project.ProjectId, mapId);

        AssertRejectedWithoutFormalState(project.ProjectId, mapId, reservationId, identityId, before, () =>
            InsertDirectly(project.ProjectId, reservationId, identityId, "point_of_interest", mapId,
                Membership(asset, "location", "point")));

        // Evidence exists (the bytes really say other-profile) but publication is still closed.
        var evidence = _core.FindAssetEnvelopeValidation(project.ProjectId, asset.AssetId);
        Assert.NotNull(evidence);
        Assert.Equal(OtherProfileId, evidence.CoordinatePrecisionProfileId);
        Assert.Equal(0, CountRows("core_map_initial_state_revision_asset"));
    }

    // ---- R2-NEG-03: envelope family differs from the manifest family ----

    [Fact]
    public void Neg03_EnvelopeFamilyMismatch_Rejected()
    {
        var (project, mapId) = SeedMap();
        var asset = RegisterValidated(project.ProjectId, EnvelopeBytes("multi_line_string"));
        var (reservationId, identityId) = Bind(project.ProjectId, "river");
        var before = ReadFormalState(project.ProjectId, mapId);

        var error = Assert.Throws<CoreDomainConflictException>(() =>
            InsertDirectly(project.ProjectId, reservationId, identityId, "river", mapId,
                Membership(asset, "centerline", "line_string")));

        Assert.Contains("geometry_family", error.Message);
        AssertNoFormalInsertion(project.ProjectId, mapId, reservationId, identityId, before);
    }

    // ---- R2-NEG-04: envelope dimension cannot match a non-2D manifest ----

    [Fact]
    public void Neg04_UnsupportedEnvelopeDimension_CannotProduceEvidenceOrBeForged()
    {
        var (project, mapId) = SeedMap();

        // (a) The validator refuses a 3D envelope, so no evidence can exist for it.
        var threeDimensional = EnvelopeBytes("point", dimension: 3);
        Assert.Throws<CoreDomainDataException>(() => GeometryEnvelopeValidator.Validate(threeDimensional));

        // (b) The persisted evidence schema refuses a forged dimension even via raw SQL.
        var asset = RegisterVerified(project.ProjectId, EnvelopeBytes("point"));
        var checkViolation = ExecuteRawExpectingFailure($"""
            INSERT INTO core_asset_geometry_validation
                (project_id, asset_id, content_hash, byte_length, envelope_schema_id,
                 envelope_schema_version, geometry_family, dimension, axis_order, unit,
                 coordinate_precision_profile_id, spatial_reference_id, validator_version, validated_at_utc_ms)
            VALUES ('{project.ProjectId:D}', '{asset.AssetId:D}', '{asset.ContentHash}', {asset.ByteLength},
                'worldview.geometry-json', 1, 'point', 3, 'XY', 'world-unit', '{ProfileId}', '{SpatialReferenceId}',
                '{AssetEnvelopeValidationRules.ValidatorVersion}', {Now});
            """);
        Assert.Contains("CHECK", checkViolation.Message, StringComparison.OrdinalIgnoreCase);

        // (c) Publication stays closed without evidence.
        var (reservationId, identityId) = Bind(project.ProjectId, "point_of_interest");
        var before = ReadFormalState(project.ProjectId, mapId);
        AssertRejectedWithoutFormalState(project.ProjectId, mapId, reservationId, identityId, before, () =>
            InsertDirectly(project.ProjectId, reservationId, identityId, "point_of_interest", mapId,
                Membership(asset, "location", "point")));
    }

    // ---- R2-NEG-05: evidence bound to another content hash ----

    [Fact]
    public void Neg05_EvidenceBoundToAnotherContentHash_Rejected()
    {
        var (project, mapId) = SeedMap();
        var asset = RegisterVerified(project.ProjectId, EnvelopeBytes("point"));
        // The evidence row describes different bytes than the Asset actually holds.
        ExecuteRaw($"""
            INSERT INTO core_asset_geometry_validation
                (project_id, asset_id, content_hash, byte_length, envelope_schema_id,
                 envelope_schema_version, geometry_family, dimension, axis_order, unit,
                 coordinate_precision_profile_id, spatial_reference_id, validator_version, validated_at_utc_ms)
            VALUES ('{project.ProjectId:D}', '{asset.AssetId:D}', '{new string('c', 64)}', {asset.ByteLength},
                'worldview.geometry-json', 1, 'point', 2, 'XY', 'world-unit', '{ProfileId}', '{SpatialReferenceId}',
                '{AssetEnvelopeValidationRules.ValidatorVersion}', {Now});
            """);

        var (reservationId, identityId) = Bind(project.ProjectId, "point_of_interest");
        var before = ReadFormalState(project.ProjectId, mapId);

        var error = Assert.Throws<CoreDomainConflictException>(() =>
            InsertDirectly(project.ProjectId, reservationId, identityId, "point_of_interest", mapId,
                Membership(asset, "location", "point")));

        Assert.Contains("content_hash", error.Message);
        AssertNoFormalInsertion(project.ProjectId, mapId, reservationId, identityId, before);
    }

    // ---- R2-NEG-06: evidence cannot be borrowed across Asset or Project ----

    [Fact]
    public void Neg06_EvidenceForAnotherAssetOrProject_CannotAuthorizePublication()
    {
        var (project, mapId) = SeedMap();
        var validated = RegisterValidated(project.ProjectId, EnvelopeBytes("point", spatialReferenceId: SpatialReferenceId));
        var otherBytes = EnvelopeBytes("point", spatialReferenceId: SpatialReferenceId);
        // Different coordinates => different content hash, so a distinct Asset with no evidence.
        otherBytes = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(otherBytes).Replace("[1,2]", "[7,8]"));
        var otherAsset = RegisterVerified(project.ProjectId, otherBytes);
        Assert.NotEqual(validated.ContentHash, otherAsset.ContentHash);

        var (reservationId, identityId) = Bind(project.ProjectId, "point_of_interest");
        var before = ReadFormalState(project.ProjectId, mapId);
        AssertRejectedWithoutFormalState(project.ProjectId, mapId, reservationId, identityId, before, () =>
            InsertDirectly(project.ProjectId, reservationId, identityId, "point_of_interest", mapId,
                Membership(otherAsset, "location", "point")));

        // Cross-Project evidence is impossible at the schema level: the composite FK requires the
        // Asset to exist in the same Project.
        var otherProjectId = Guid.NewGuid();
        ExecuteRaw($"""
            INSERT INTO core_project (project_id, project_name, project_format_version, created_at_utc_ms, updated_at_utc_ms)
            VALUES ('{otherProjectId:D}', 'other project', 1, {Now}, {Now});
            """);
        var foreignKeyViolation = ExecuteRawExpectingFailure($"""
            INSERT INTO core_asset_geometry_validation
                (project_id, asset_id, content_hash, byte_length, envelope_schema_id,
                 envelope_schema_version, geometry_family, dimension, axis_order, unit,
                 coordinate_precision_profile_id, spatial_reference_id, validator_version, validated_at_utc_ms)
            VALUES ('{otherProjectId:D}', '{otherAsset.AssetId:D}', '{otherAsset.ContentHash}', {otherAsset.ByteLength},
                'worldview.geometry-json', 1, 'point', 2, 'XY', 'world-unit', '{ProfileId}', '{SpatialReferenceId}',
                '{AssetEnvelopeValidationRules.ValidatorVersion}', {Now});
            """);
        Assert.Contains("FOREIGN KEY", foreignKeyViolation.Message, StringComparison.OrdinalIgnoreCase);
    }

    // ---- R2-NEG-07: unsupported envelope schema version ----

    [Fact]
    public void Neg07_UnsupportedSchemaVersion_ProducesNoEvidenceAndIsRejected()
    {
        var (project, mapId) = SeedMap();
        var futureVersion = EnvelopeBytes("point", formatVersion: 2);
        Assert.Throws<CoreDomainDataException>(() => GeometryEnvelopeValidator.Validate(futureVersion));

        var asset = RegisterVerified(project.ProjectId, futureVersion);
        var checkViolation = ExecuteRawExpectingFailure($"""
            INSERT INTO core_asset_geometry_validation
                (project_id, asset_id, content_hash, byte_length, envelope_schema_id,
                 envelope_schema_version, geometry_family, dimension, axis_order, unit,
                 coordinate_precision_profile_id, spatial_reference_id, validator_version, validated_at_utc_ms)
            VALUES ('{project.ProjectId:D}', '{asset.AssetId:D}', '{asset.ContentHash}', {asset.ByteLength},
                'worldview.geometry-json', 2, 'point', 2, 'XY', 'world-unit', '{ProfileId}', '{SpatialReferenceId}',
                '{AssetEnvelopeValidationRules.ValidatorVersion}', {Now});
            """);
        Assert.Contains("CHECK", checkViolation.Message, StringComparison.OrdinalIgnoreCase);

        var (reservationId, identityId) = Bind(project.ProjectId, "point_of_interest");
        var before = ReadFormalState(project.ProjectId, mapId);
        AssertRejectedWithoutFormalState(project.ProjectId, mapId, reservationId, identityId, before, () =>
            InsertDirectly(project.ProjectId, reservationId, identityId, "point_of_interest", mapId,
                Membership(asset, "location", "point")));
    }

    // ---- R2-NEG-08: valid envelope bytes, Verified, but no evidence row ----

    [Fact]
    public void Neg08_ValidEnvelopeWithoutRecordedEvidence_Rejected()
    {
        var (project, mapId) = SeedMap();
        var asset = RegisterVerified(project.ProjectId, EnvelopeBytes("landmass", spatialReferenceId: SpatialReferenceId));
        var (reservationId, identityId) = Bind(project.ProjectId, "landmass");
        var before = ReadFormalState(project.ProjectId, mapId);

        var error = Assert.Throws<CoreDomainConflictException>(() =>
            InsertDirectly(project.ProjectId, reservationId, identityId, "landmass", mapId,
                Membership(asset, "extent", "polygon")));

        Assert.Contains("evidence", error.Message);
        AssertNoFormalInsertion(project.ProjectId, mapId, reservationId, identityId, before);
    }

    // ---- R2-NEG-09: evidence bound to a Spatial Reference the Map no longer uses ----

    [Fact]
    public void Neg09_EvidenceBoundToDifferentSpatialReference_RejectedInsideTransaction()
    {
        var project = ProjectRules.CreateProject("R2 SR swap", Now);
        _core.InsertProject(ProjectCreationPlan.Create(project));
        var mapPlan = MapRules.CreateMap(project, "R2 SR Map", Now + 1);
        mapPlan = mapPlan with
        {
            Map = mapPlan.Map with { MapSpaceId = Guid.NewGuid().ToString("N") },
        };
        _core.CreateMapStructure(mapPlan);
        _ = SpatialReferenceService.RegisterDefinition(
            _core, TestSpatialReference(project.ProjectId, SpatialReferenceId, ProfileId));
        _ = SpatialReferenceService.RegisterDefinition(
            _core, TestSpatialReference(project.ProjectId, OtherSpatialReferenceId, OtherProfileId));

        // Evidence is produced against the first Spatial Reference...
        var asset = RegisterValidated(
            project.ProjectId, EnvelopeBytes("point", ProfileId, SpatialReferenceId));

        // ...but the Map is bound to the second one, so the evidence must not authorize anything.
        _ = MapSpatialReferenceService.BindInitial(
            _core, project.ProjectId, mapPlan.Map.MapId, OtherSpatialReferenceId, Now + 2);

        var (reservationId, identityId) = Bind(project.ProjectId, "point_of_interest");
        var before = ReadFormalState(project.ProjectId, mapPlan.Map.MapId);

        var error = Assert.Throws<CoreDomainConflictException>(() =>
            InsertDirectly(project.ProjectId, reservationId, identityId, "point_of_interest",
                mapPlan.Map.MapId, Membership(asset, "location", "point")));

        Assert.Contains("Spatial Reference", error.Message);
        AssertNoFormalInsertion(project.ProjectId, mapPlan.Map.MapId, reservationId, identityId, before);
    }

    // ---- R2-NEG-10: complete evidence, but the link write fails -> full rollback ----

    [Fact]
    public void Neg10_EvidenceCompleteButRevisionWriteFails_RollsBackEverythingAndRetrySucceeds()
    {
        var (project, mapId) = SeedMap();
        var asset = RegisterValidated(project.ProjectId, EnvelopeBytes("point"));
        var (reservationId, identityId) = Bind(project.ProjectId, "point_of_interest");
        var before = ReadFormalState(project.ProjectId, mapId);

        ExecuteRaw("""
            CREATE TRIGGER fail_r2_link BEFORE INSERT ON core_map_initial_state_revision_asset
            BEGIN SELECT RAISE(ABORT, 'injected r2 link write failure'); END;
            """);

        try
        {
            Assert.ThrowsAny<Exception>(() =>
                InsertDirectly(project.ProjectId, reservationId, identityId, "point_of_interest", mapId,
                    Membership(asset, "location", "point")));
        }
        finally
        {
            ExecuteRaw("DROP TRIGGER fail_r2_link;");
        }

        AssertNoFormalInsertion(project.ProjectId, mapId, reservationId, identityId, before);

        // Evidence was written before the failed publication and is still valid for the retry.
        Assert.NotNull(_core.FindAssetEnvelopeValidation(project.ProjectId, asset.AssetId));

        InsertDirectly(project.ProjectId, reservationId, identityId, "point_of_interest", mapId,
            Membership(asset, "location", "point"));

        Assert.Equal(ReservationState.Inserted, _core.FindReservation(project.ProjectId, reservationId)!.State);
        Assert.Equal(1, CountRows("core_map_initial_state_revision_asset"));
    }

    // ---- R2.1-NEG-01: envelope axis order differs from the Map Spatial Reference ----

    [Fact]
    public void R21Neg01_EnvelopeAxisOrderMismatch_Rejected()
    {
        var (project, mapId) = SeedMap();
        // Everything is legal and matching except the coordinate interpretation: the bytes are YX
        // while the Map frame is XY. The validator accepts YX as a known axis order, so this is
        // purely an authorization decision, not a parse failure.
        var bytes = EnvelopeBytes("point", axisOrder: "YX");
        var asset = RegisterValidated(project.ProjectId, bytes);
        var evidence = _core.FindAssetEnvelopeValidation(project.ProjectId, asset.AssetId)!;
        Assert.Equal("YX", evidence.AxisOrder);

        var (reservationId, identityId) = Bind(project.ProjectId, "point_of_interest");
        var before = ReadFormalState(project.ProjectId, mapId);

        var error = Assert.Throws<CoreDomainConflictException>(() =>
            InsertDirectly(project.ProjectId, reservationId, identityId, "point_of_interest", mapId,
                Membership(asset, "location", "point")));

        Assert.Contains("axis_order", error.Message);
        AssertNoFormalInsertion(project.ProjectId, mapId, reservationId, identityId, before);
    }

    // ---- R2.1-NEG-02: physical unit cannot produce evidence at all ----

    [Fact]
    public void R21Neg02_EnvelopeUnitMeters_ProducesNoEvidenceAndIsRejected()
    {
        var (project, mapId) = SeedMap();

        // (a) The validator refuses a physical unit: V1 has no unit-conversion contract, so
        // "meters" is not silently read as the abstract world unit.
        var metricBytes = EnvelopeBytes("point", unit: "meters");
        var validationError = Assert.Throws<CoreDomainDataException>(
            () => GeometryEnvelopeValidator.Validate(metricBytes));
        Assert.Contains("unit", validationError.Message);

        // (b) The evidence schema refuses it too, even via raw SQL.
        var asset = RegisterVerified(project.ProjectId, metricBytes);
        var checkViolation = ExecuteRawExpectingFailure($"""
            INSERT INTO core_asset_geometry_validation
                (project_id, asset_id, content_hash, byte_length, envelope_schema_id,
                 envelope_schema_version, geometry_family, dimension, axis_order, unit,
                 coordinate_precision_profile_id, spatial_reference_id, validator_version, validated_at_utc_ms)
            VALUES ('{project.ProjectId:D}', '{asset.AssetId:D}', '{asset.ContentHash}', {asset.ByteLength},
                'worldview.geometry-json', 1, 'point', 2, 'XY', 'meters', '{ProfileId}', '{SpatialReferenceId}',
                '{AssetEnvelopeValidationRules.ValidatorVersion}', {Now});
            """);
        Assert.Contains("CHECK", checkViolation.Message, StringComparison.OrdinalIgnoreCase);

        // (c) No evidence was fabricated, so formal insertion stays closed.
        var (reservationId, identityId) = Bind(project.ProjectId, "point_of_interest");
        var before = ReadFormalState(project.ProjectId, mapId);
        AssertRejectedWithoutFormalState(project.ProjectId, mapId, reservationId, identityId, before, () =>
            InsertDirectly(project.ProjectId, reservationId, identityId, "point_of_interest", mapId,
                Membership(asset, "location", "point")));
        Assert.Equal(0, CountRows(
            "core_asset_geometry_validation", $"WHERE project_id = '{project.ProjectId:D}'"));
    }

    // ---- R2.1-NEG-03: genuine evidence, Map frame declares a different axis order ----

    [Fact]
    public void R21Neg03_EvidenceAxisOrderDiffersFromMapSpatialReference_Rejected()
    {
        // The Map's own Spatial Reference is YX; the envelope (and therefore the evidence) is XY.
        var (project, mapId) = SeedMap(axisOrder: SpatialAxisOrder.YX);
        var asset = RegisterValidated(project.ProjectId, EnvelopeBytes("point", axisOrder: "XY"));

        var (reservationId, identityId) = Bind(project.ProjectId, "point_of_interest");
        var before = ReadFormalState(project.ProjectId, mapId);

        var error = Assert.Throws<CoreDomainConflictException>(() =>
            InsertDirectly(project.ProjectId, reservationId, identityId, "point_of_interest", mapId,
                Membership(asset, "location", "point")));

        Assert.Contains("axis_order", error.Message);
        AssertNoFormalInsertion(project.ProjectId, mapId, reservationId, identityId, before);
    }

    // ---- R2.1-NEG-04: genuine evidence, Map frame declares a physical unit ----

    [Fact]
    public void R21Neg04_EvidenceUnitDiffersFromMapSpatialReference_Rejected()
    {
        // The Map's Spatial Reference declares a physical unit. The evidence is genuine
        // world-unit, but V1 cannot convert between the two, so publication is refused.
        var (project, mapId) = SeedMap(coordinateUnit: "m");
        var asset = RegisterValidated(project.ProjectId, EnvelopeBytes("point"));
        var evidence = _core.FindAssetEnvelopeValidation(project.ProjectId, asset.AssetId)!;
        Assert.Equal(GeometryAssetEnvelope.WorldUnit, evidence.Unit);

        var (reservationId, identityId) = Bind(project.ProjectId, "point_of_interest");
        var before = ReadFormalState(project.ProjectId, mapId);

        var error = Assert.Throws<CoreDomainConflictException>(() =>
            InsertDirectly(project.ProjectId, reservationId, identityId, "point_of_interest", mapId,
                Membership(asset, "location", "point")));

        Assert.Contains("unit", error.Message);
        AssertNoFormalInsertion(project.ProjectId, mapId, reservationId, identityId, before);
    }

    // ---- success matrix ----

    [Theory]
    [InlineData("point_of_interest", "location", "point")]
    [InlineData("river", "centerline", "line_string")]
    [InlineData("landmass", "extent", "polygon")]
    public void Success_ValidatedEnvelope_IsPublishedAtomically(
        string typeKey, string role, string family)
    {
        var (project, mapId) = SeedMap();
        var componentId = Guid.NewGuid();
        var asset = RegisterValidated(project.ProjectId, EnvelopeBytes(family));
        var (reservationId, identityId) = Bind(project.ProjectId, typeKey);

        InsertDirectly(project.ProjectId, reservationId, identityId, typeKey, mapId,
            Membership(asset, role, family, componentId));

        var state = _core.FindMapInitialStateRevisionState(project.ProjectId, mapId)!;
        Assert.Equal(1, state.Snapshot.Revision.RevisionNumber);
        Assert.Equal(1, state.Cursor.CursorVersion);
        Assert.Equal(ReservationState.Inserted, _core.FindReservation(project.ProjectId, reservationId)!.State);
        Assert.Equal(ObjectLifecycleStatus.Active, _core.FindObject(project.ProjectId, identityId)!.LifecycleStatus);
        Assert.Equal(
            new[] { $"{identityId:D}|{componentId:D}|{role}|{asset.AssetId:D}" },
            ReadLinks(state.Cursor.ActiveRevisionId));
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
