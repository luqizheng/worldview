using System;
using System.IO;
using System.Text;
using System.Text.Json;
using WorldView.Domain.Assets;
using WorldView.Domain.Maps;
using WorldView.Domain.Objects;
using WorldView.Domain.Persistence;
using WorldView.Domain.Projects;
using WorldView.Domain.Tests.TestDoubles;
using Xunit;

namespace WorldView.Domain.Tests.Objects;

/// <summary>
/// FOUNDATION-01C-R1: the formal Core Domain insertion boundary refuses geometry-less
/// POI/River/Landmass and accepts only complete required-geometry first-slice authoring.
/// Non-first-slice types keep their original no-membership insertion semantics.
/// </summary>
public sealed class FirstSliceGeometryInsertionGateTests
{
    private const long Now = 1_000L;
    private const string ProfileId = "test-01c-r1:precision-v1";
    private const string SpatialReferenceId = "test-01c-r1:local-cartesian-v1";

    private static readonly (string TypeKey, string Role, string Family)[] FirstSliceTypes =
    [
        ("point_of_interest", "location", "point"),
        ("river", "centerline", "line_string"),
        ("landmass", "extent", "polygon"),
    ];

    private sealed record Fixture(
        FakeCoreDomainDatabase Db,
        ProjectRecord Project,
        Guid MapId,
        AssetRecord Asset,
        byte[] Bytes);

    private static Fixture Seed()
    {
        var db = new FakeCoreDomainDatabase();
        var project = ProjectRules.CreateProject("R1", Now);
        db.InsertProject(ProjectCreationPlan.Create(project));
        var mapPlan = MapRules.CreateMap(project, "R1 Map", Now + 1);
        db.CreateMapStructure(mapPlan);

        _ = SpatialReferenceService.RegisterDefinition(db, TestSpatialReference(project.ProjectId));
        _ = MapSpatialReferenceService.BindInitial(
            db, project.ProjectId, mapPlan.Map.MapId, SpatialReferenceId, Now + 2);

        var bytes = Encoding.UTF8.GetBytes("first-slice-r1-test-bytes");
        var hash = AssetRules.Sha256Hex(bytes);
        var asset = AssetService.RegisterAsset(
            db, project.ProjectId, Guid.NewGuid(), hash, bytes.LongLength,
            "application/json", "1", Now + 3);
        db.MarkAssetVerified(
            project.ProjectId,
            asset.AssetId,
            AssetByteDigest.MeasureAsync(new MemoryStream(bytes)).GetAwaiter().GetResult(),
            Now + 4);

        return new Fixture(db, project, mapPlan.Map.MapId, asset, bytes);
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

    private static string Definition(string typeKey) => typeKey switch
    {
        "point_of_interest" => """{"canonical_name":"POI","poi_category":"landmark"}""",
        "river" => """{"canonical_name":"River","river_class":"perennial"}""",
        "landmass" => """{"canonical_name":"Landmass","landform_class":"island"}""",
        "road" => """{"road_class":"local"}""",
        _ => throw new ArgumentOutOfRangeException(nameof(typeKey)),
    };

    private static InitialObjectMembership Membership(
        AssetRecord asset,
        string role,
        string family) => new()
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

    private static InitialObjectMembership EmptyMembership() => new()
    {
        MembershipPayloadJson = """{"geometry_components":[]}""",
    };

    private static (Guid ReservationId, Guid IdentityId) Bound(
        Fixture fixture, string typeKey)
    {
        var allocation = ObjectIdReservationService.ReserveByTypeKey(
            fixture.Db, fixture.Project.ProjectId, typeKey, null, Now + 5);
        var bound = ObjectIdReservationService.Bind(
            fixture.Db, fixture.Project.ProjectId, allocation.Reservation.ReservationId,
            ObjectSharingScope.ProjectShared, null, Now + 6);
        return (allocation.Reservation.ReservationId, bound.ObjectIdentityId!.Value);
    }

    private static ObjectDefinitionRecord DefinitionRecord(
        Fixture fixture, Guid identityId, string definitionPayload) => new()
    {
        ProjectId = fixture.Project.ProjectId,
        ObjectIdentityId = identityId,
        DefinitionSchemaVersion = BuiltinObjectTypes.DescriptorSchemaVersion,
        DefinitionPayloadJson = definitionPayload,
        DefinitionHash = string.Empty,
        UpdatedAtUtcMs = Now + 7,
    };

    private static MapObjectRegistration Registration(Fixture fixture) => new()
    {
        MapObjectRefId = Guid.NewGuid(),
        MapId = fixture.MapId,
    };

    private static void AssertStillBound(Fixture fixture, Guid reservationId, Guid identityId)
    {
        var reservation = fixture.Db.FindReservation(fixture.Project.ProjectId, reservationId)!;
        Assert.Equal(ReservationState.Bound, reservation.State);
        Assert.Equal(identityId, reservation.ObjectIdentityId);
        Assert.Equal(
            ObjectLifecycleStatus.Draft,
            fixture.Db.FindObject(fixture.Project.ProjectId, identityId)!.LifecycleStatus);
        Assert.Null(fixture.Db.ReadObjectDefinition(fixture.Project.ProjectId, identityId));
    }

    [Theory]
    [MemberData(nameof(FirstSliceTypeCases))]
    public void InsertObject_FirstSliceWithoutInitialMembership_Rejected(
        string typeKey, string role, string family)
    {
        var fixture = Seed();
        var (reservationId, identityId) = Bound(fixture, typeKey);
        _ = (role, family, fixture.Asset);

        Assert.Throws<CoreDomainConflictException>(() =>
            ObjectCreationService.InsertObject(
                fixture.Db, fixture.Project.ProjectId, reservationId,
                DefinitionRecord(fixture, identityId, Definition(typeKey)),
                Registration(fixture), null, Now + 7));

        AssertStillBound(fixture, reservationId, identityId);
    }

    [Theory]
    [MemberData(nameof(FirstSliceTypeCases))]
    public void InsertObject_FirstSliceWithoutMapRegistration_Rejected(
        string typeKey, string role, string family)
    {
        var fixture = Seed();
        var (reservationId, identityId) = Bound(fixture, typeKey);

        Assert.Throws<CoreDomainConflictException>(() =>
            ObjectCreationService.InsertObject(
                fixture.Db, fixture.Project.ProjectId, reservationId,
                DefinitionRecord(fixture, identityId, Definition(typeKey)),
                null, Membership(fixture.Asset, role, family), Now + 7));

        AssertStillBound(fixture, reservationId, identityId);
    }

    [Theory]
    [MemberData(nameof(FirstSliceTypeCases))]
    public void InsertObject_FirstSliceWithEmptyGeometryManifest_Rejected(
        string typeKey, string role, string family)
    {
        var fixture = Seed();
        var (reservationId, identityId) = Bound(fixture, typeKey);
        _ = (role, family);

        Assert.Throws<CoreDomainConflictException>(() =>
            ObjectCreationService.InsertObject(
                fixture.Db, fixture.Project.ProjectId, reservationId,
                DefinitionRecord(fixture, identityId, Definition(typeKey)),
                Registration(fixture), EmptyMembership(), Now + 7));

        AssertStillBound(fixture, reservationId, identityId);
    }

    [Fact]
    public void InsertObject_RiverReachRole_Rejected()
    {
        var fixture = Seed();
        var (reservationId, identityId) = Bound(fixture, "river");

        Assert.Throws<CoreDomainConflictException>(() =>
            ObjectCreationService.InsertObject(
                fixture.Db, fixture.Project.ProjectId, reservationId,
                DefinitionRecord(fixture, identityId, Definition("river")),
                Registration(fixture), Membership(fixture.Asset, "reach", "line_string"), Now + 7));

        AssertStillBound(fixture, reservationId, identityId);
    }

    [Theory]
    [MemberData(nameof(FirstSliceTypeCases))]
    public void InsertObject_FirstSliceWithRequiredGeometry_Accepted(
        string typeKey, string role, string family)
    {
        var fixture = Seed();
        var (reservationId, identityId) = Bound(fixture, typeKey);

        ObjectCreationService.InsertObject(
            fixture.Db, fixture.Project.ProjectId, reservationId,
            DefinitionRecord(fixture, identityId, Definition(typeKey)),
            Registration(fixture), Membership(fixture.Asset, role, family), Now + 7);

        Assert.Equal(
            ReservationState.Inserted,
            fixture.Db.FindReservation(fixture.Project.ProjectId, reservationId)!.State);
        Assert.Equal(
            ObjectLifecycleStatus.Active,
            fixture.Db.FindObject(fixture.Project.ProjectId, identityId)!.LifecycleStatus);
        Assert.NotNull(fixture.Db.FindMapObjectRef(fixture.Project.ProjectId, fixture.MapId, identityId));
        var state = MapInitialStateService.ReadActiveState(fixture.Db, fixture.Project.ProjectId, fixture.MapId);
        Assert.Equal(1, state.Snapshot.Revision.RevisionNumber);
        Assert.Contains(state.Snapshot.Members, m => m.ObjectIdentityId == identityId);
    }

    [Fact]
    public void InsertObject_NonFirstSliceWithoutMembership_StillAccepted()
    {
        var fixture = Seed();
        var (reservationId, identityId) = Bound(fixture, "road");

        ObjectCreationService.InsertObject(
            fixture.Db, fixture.Project.ProjectId, reservationId,
            DefinitionRecord(fixture, identityId, Definition("road")),
            null, null, Now + 7);

        Assert.Equal(
            ReservationState.Inserted,
            fixture.Db.FindReservation(fixture.Project.ProjectId, reservationId)!.State);
        Assert.Equal(
            ObjectLifecycleStatus.Active,
            fixture.Db.FindObject(fixture.Project.ProjectId, identityId)!.LifecycleStatus);
        Assert.Equal(
            0,
            MapInitialStateService.ListRevisions(fixture.Db, fixture.Project.ProjectId, fixture.MapId)
                .Single(r => r.RevisionNumber == 0).RevisionNumber);
    }

    public static TheoryData<string, string, string> FirstSliceTypeCases()
    {
        var data = new TheoryData<string, string, string>();
        foreach (var (typeKey, role, family) in FirstSliceTypes)
        {
            data.Add(typeKey, role, family);
        }
        return data;
    }
}
