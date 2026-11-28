using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using WorldView.Application.Bootstrap;
using WorldView.Domain.Assets;
using WorldView.Domain.Maps;
using WorldView.Domain.Objects;
using WorldView.Domain.Persistence;
using WorldView.Domain.Projects;
using WorldView.Infrastructure.Persistence;
using WorldView.Infrastructure.Persistence.CoreDomain;
using Xunit;

namespace WorldView.Infrastructure.Tests.Persistence.CoreDomain;

/// <summary>
/// FOUNDATION-01C-R1 SQLite evidence: direct calls to the low-level
/// ObjectCreationService.InsertObject must leave no partial formal state when first-slice
/// geometry requirements are unmet. Registration, identity, definition, revision, member,
/// link, cursor and reservation are all inspected after each typed rejection.
/// </summary>
public sealed class Foundation01CInsertionBoundaryTests : IDisposable
{
    private const long Now = 20_000L;
    private const string ProfileId = "test-01c-r1:coordinate-precision-v1";
    private const string SpatialReferenceId = "test-01c-r1:local-cartesian-v1";

    private readonly string _root;
    private readonly SqlitePackageDatabase _database;
    private readonly SqliteCoreDomainDatabase _core;

    public Foundation01CInsertionBoundaryTests()
    {
        _root = Path.Combine(Path.GetTempPath(), $"wv-01c-r1-{Guid.NewGuid():N}");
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

    private (ProjectRecord Project, Guid MapId) SeedMap(bool withPrecisionProfile)
    {
        var project = ProjectRules.CreateProject("R1 boundary", Now);
        _core.InsertProject(ProjectCreationPlan.Create(project));
        var mapPlan = MapRules.CreateMap(project, "R1 Map", Now + 1);
        mapPlan = mapPlan with
        {
            Map = mapPlan.Map with { MapSpaceId = Guid.NewGuid().ToString("N") },
        };
        _core.CreateMapStructure(mapPlan);

        if (withPrecisionProfile)
        {
            _ = SpatialReferenceService.RegisterDefinition(_core, TestSpatialReference(project.ProjectId));
            _ = MapSpatialReferenceService.BindInitial(
                _core, project.ProjectId, mapPlan.Map.MapId, SpatialReferenceId, Now + 2);
        }

        return (project, mapPlan.Map.MapId);
    }

    private static SpatialReferenceDefinitionRecord TestSpatialReference(Guid projectId) => new()
    {
        ProjectId = projectId,
        SpatialReferenceId = SpatialReferenceId,
        DefinitionVersion = 1,
        Kind = SpatialReferenceKind.LocalCartesian,
        CoordinateUnit = "m",
        AxisOrder = SpatialAxisOrder.XY,
        Dimension = 2,
        ValidDomainJson = """{"max_x":"1000000","max_y":"1000000","min_x":"-1000000","min_y":"-1000000"}""",
        WrapBehavior = SpatialWrapBehavior.None,
        VerticalReferenceId = null,
        PrecisionProfile = new CoordinatePrecisionProfileRecord
        {
            ProfileId = ProfileId,
            Version = 1,
            CoordinateUnit = "m",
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

    private AssetRecord RegisterAsset(Guid projectId, bool verified)
    {
        var bytes = Encoding.UTF8.GetBytes("r1-boundary-asset-bytes");
        var hash = AssetRules.Sha256Hex(bytes);
        var asset = AssetService.RegisterAsset(
            _core, projectId, Guid.NewGuid(), hash, bytes.LongLength,
            "application/json", "1", Now + 3);
        if (verified)
        {
            _core.MarkAssetVerified(
                projectId,
                asset.AssetId,
                AssetByteDigest.MeasureAsync(new MemoryStream(bytes)).GetAwaiter().GetResult(),
                Now + 4);
        }
        return asset;
    }

    private static InitialObjectMembership Membership(
        AssetRecord asset, string role, string family) => new()
    {
        MembershipPayloadJson = CanonicalJson.Canonicalize(JsonSerializer.Serialize(new
        {
            geometry_components = new[]
            {
                new
                {
                    geometry_component_id = Guid.NewGuid().ToString("D"),
                    geometry_role = role,
                    geometry_family = family,
                    dimension = 2,
                    spatial_reference_id = SpatialReferenceId,
                    geometry_schema_version = 1,
                    asset_id = asset.AssetId.ToString("D"),
                    content_hash = asset.ContentHash,
                },
            },
        })),
    };

    private static string Definition(string typeKey) => typeKey switch
    {
        "point_of_interest" => """{"canonical_name":"POI","poi_category":"landmark"}""",
        "river" => """{"canonical_name":"River","river_class":"perennial"}""",
        "landmass" => """{"canonical_name":"Landmass","landform_class":"island"}""",
        _ => throw new ArgumentOutOfRangeException(nameof(typeKey)),
    };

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
            CountRows("core_map_initial_state_revision", $"WHERE project_id = '{projectId:D}' AND map_id = '{mapId:D}'"),
            CountRows("core_map_initial_state_revision_member", $"WHERE project_id = '{projectId:D}' AND map_id = '{mapId:D}'"),
            CountRows("core_map_initial_state_revision_asset", $"WHERE project_id = '{projectId:D}' AND map_id = '{mapId:D}'"),
            CountRows("core_map_object_ref", $"WHERE project_id = '{projectId:D}' AND map_id = '{mapId:D}'"));
    }

    private (Guid ReservationId, Guid IdentityId) Bind(
        Guid projectId, string typeKey)
    {
        var allocation = ObjectIdReservationService.ReserveByTypeKey(
            _core, projectId, typeKey, null, Now + 5);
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
        bool withRegistration,
        InitialObjectMembership? membership)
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
            withRegistration
                ? new MapObjectRegistration { MapObjectRefId = Guid.NewGuid(), MapId = mapId }
                : null,
            membership,
            Now + 7);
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
        Assert.Equal(
            ObjectLifecycleStatus.Draft,
            _core.FindObject(projectId, identityId)!.LifecycleStatus);
        Assert.Null(_core.ReadObjectDefinition(projectId, identityId));
        Assert.Null(_core.FindMapObjectRef(projectId, mapId, identityId));

        var after = ReadFormalState(projectId, mapId);
        Assert.Equal(before.ActiveRevisionId, after.ActiveRevisionId);
        Assert.Equal(before.CursorVersion, after.CursorVersion);
        Assert.Equal(before.RevisionCount, after.RevisionCount);
        Assert.Equal(before.MemberCount, after.MemberCount);
        Assert.Equal(before.LinkCount, after.LinkCount);
        Assert.Equal(before.RegistrationCount, after.RegistrationCount);
        Assert.Equal(0, after.MemberCount);
        Assert.Equal(0, after.LinkCount);
        Assert.Equal(0, after.RegistrationCount);
    }

    [Theory]
    [InlineData("point_of_interest", "location", "point")]
    [InlineData("river", "centerline", "line_string")]
    [InlineData("landmass", "extent", "polygon")]
    public void InsertObject_FirstSliceWithoutGeometry_LeavesNoFormalState(
        string typeKey, string role, string family)
    {
        var (project, mapId) = SeedMap(withPrecisionProfile: true);
        var asset = RegisterAsset(project.ProjectId, verified: true);
        var (reservationId, identityId) = Bind(project.ProjectId, typeKey);
        var before = ReadFormalState(project.ProjectId, mapId);
        _ = (asset, role, family);

        Assert.Throws<CoreDomainConflictException>(() =>
            InsertDirectly(project.ProjectId, reservationId, identityId, typeKey, mapId, true, null));

        AssertNoFormalInsertion(project.ProjectId, mapId, reservationId, identityId, before);
    }

    [Fact]
    public void InsertObject_GeometryWithoutRegistration_LeavesNoFormalState()
    {
        var (project, mapId) = SeedMap(withPrecisionProfile: true);
        var asset = RegisterAsset(project.ProjectId, verified: true);
        var (reservationId, identityId) = Bind(project.ProjectId, "river");
        var before = ReadFormalState(project.ProjectId, mapId);

        Assert.Throws<CoreDomainConflictException>(() =>
            InsertDirectly(
                project.ProjectId, reservationId, identityId, "river", mapId,
                withRegistration: false,
                Membership(asset, "centerline", "line_string")));

        AssertNoFormalInsertion(project.ProjectId, mapId, reservationId, identityId, before);
    }

    [Fact]
    public void InsertObject_UnverifiedGeometryAsset_LeavesNoFormalState()
    {
        var (project, mapId) = SeedMap(withPrecisionProfile: true);
        var asset = RegisterAsset(project.ProjectId, verified: false);
        var (reservationId, identityId) = Bind(project.ProjectId, "point_of_interest");
        var before = ReadFormalState(project.ProjectId, mapId);

        Assert.Throws<CoreDomainConflictException>(() =>
            InsertDirectly(
                project.ProjectId, reservationId, identityId, "point_of_interest", mapId,
                withRegistration: true,
                Membership(asset, "location", "point")));

        AssertNoFormalInsertion(project.ProjectId, mapId, reservationId, identityId, before);
    }

    [Fact]
    public void InsertObject_MissingPrecisionProfile_LeavesNoFormalState()
    {
        var (project, mapId) = SeedMap(withPrecisionProfile: false);
        var asset = RegisterAsset(project.ProjectId, verified: true);
        var (reservationId, identityId) = Bind(project.ProjectId, "landmass");
        var before = ReadFormalState(project.ProjectId, mapId);

        Assert.Throws<CoreDomainConflictException>(() =>
            InsertDirectly(
                project.ProjectId, reservationId, identityId, "landmass", mapId,
                withRegistration: true,
                Membership(asset, "extent", "polygon")));

        AssertNoFormalInsertion(project.ProjectId, mapId, reservationId, identityId, before);
    }
}
