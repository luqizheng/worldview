using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using WorldView.Domain.Assets;
using WorldView.Domain.Geometry;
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
        Dictionary<string, AssetRecord> Assets);

    private static Fixture Seed(string coordinateUnit = "world-unit")
    {
        var db = new FakeCoreDomainDatabase();
        var project = ProjectRules.CreateProject("R1", Now);
        db.InsertProject(ProjectCreationPlan.Create(project));
        var mapPlan = MapRules.CreateMap(project, "R1 Map", Now + 1);
        db.CreateMapStructure(mapPlan);

        _ = SpatialReferenceService.RegisterDefinition(db, TestSpatialReference(project.ProjectId, coordinateUnit));
        _ = MapSpatialReferenceService.BindInitial(
            db, project.ProjectId, mapPlan.Map.MapId, SpatialReferenceId, Now + 2);

        return new Fixture(db, project, mapPlan.Map.MapId, new Dictionary<string, AssetRecord>(StringComparer.Ordinal));
    }

    /// <summary>
    /// Valid envelope bytes for one family, with integrity AND envelope validation evidence.
    /// R2: a Verified Asset without evidence is not publishable, so success paths must use this.
    /// </summary>
    private static AssetRecord AssetFor(Fixture fixture, string family)
    {
        if (fixture.Assets.TryGetValue(family, out var cached))
        {
            return cached;
        }

        var bytes = EnvelopeBytes(family);
        var asset = RegisterVerified(fixture, bytes);
        fixture.Db.RecordAssetEnvelopeValidation(
            fixture.Project.ProjectId, asset.AssetId, GeometryEnvelopeValidator.Validate(bytes), Now + 4);
        fixture.Assets[family] = asset;
        return asset;
    }

    /// <summary>Verified bytes with no envelope evidence (R2 negative fixture).</summary>
    private static AssetRecord IntegrityOnlyAsset(Fixture fixture, byte[] bytes)
    {
        var asset = RegisterVerified(fixture, bytes);
        fixture.Assets[Guid.NewGuid().ToString("N")] = asset;
        return asset;
    }

    private static AssetRecord RegisterVerified(Fixture fixture, byte[] bytes)
    {
        var hash = AssetRules.Sha256Hex(bytes);
        var asset = AssetService.RegisterAsset(
            fixture.Db, fixture.Project.ProjectId, Guid.NewGuid(), hash, bytes.LongLength,
            "application/json", "1", Now + 3);
        fixture.Db.MarkAssetVerified(
            fixture.Project.ProjectId,
            asset.AssetId,
            AssetByteDigest.MeasureAsync(new MemoryStream(bytes)).GetAwaiter().GetResult(),
            Now + 4);
        return asset;
    }

    private static byte[] EnvelopeBytes(
        string family,
        string profileId = ProfileId,
        long formatVersion = 1,
        string? spatialReferenceId = null,
        int dimension = 2,
        string axisOrder = "XY",
        string unit = "world-unit")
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
            spatial_reference_id = spatialReferenceId ?? SpatialReferenceId,
            axis_order = axisOrder,
            unit = unit,
            coordinate_precision_profile_id = profileId,
            geometry_family = family,
            dimension,
            body,
        }));
    }

    private static SpatialReferenceDefinitionRecord TestSpatialReference(
        Guid projectId, string coordinateUnit = "world-unit") => new()
    {
        ProjectId = projectId,
        SpatialReferenceId = SpatialReferenceId,
        DefinitionVersion = 1,
        Kind = SpatialReferenceKind.LocalCartesian,
        CoordinateUnit = coordinateUnit,
        AxisOrder = SpatialAxisOrder.XY,
        Dimension = 2,
        ValidDomainJson = """{"max_x":"1000000","max_y":"1000000","min_x":"-1000000","min_y":"-1000000"}""",
        WrapBehavior = SpatialWrapBehavior.None,
        VerticalReferenceId = null,
        PrecisionProfile = new CoordinatePrecisionProfileRecord
        {
            ProfileId = ProfileId,
            Version = 1,
            CoordinateUnit = coordinateUnit,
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
        _ = (role, family);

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
                null, Membership(AssetFor(fixture, family), role, family), Now + 7));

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
                Registration(fixture), Membership(AssetFor(fixture, "line_string"), "reach", "line_string"), Now + 7));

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
            Registration(fixture), Membership(AssetFor(fixture, family), role, family), Now + 7);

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

    [Theory]
    [MemberData(nameof(FirstSliceTypeCases))]
    public void InsertObject_VerifiedAssetWithoutEnvelopeEvidence_Rejected(
        string typeKey, string role, string family)
    {
        var fixture = Seed();
        var (reservationId, identityId) = Bound(fixture, typeKey);
        var integrityOnly = IntegrityOnlyAsset(fixture, EnvelopeBytes(family));

        var error = Assert.Throws<CoreDomainConflictException>(() =>
            ObjectCreationService.InsertObject(
                fixture.Db, fixture.Project.ProjectId, reservationId,
                DefinitionRecord(fixture, identityId, Definition(typeKey)),
                Registration(fixture), Membership(integrityOnly, role, family), Now + 7));

        Assert.Contains("envelope", error.Message, StringComparison.OrdinalIgnoreCase);
        AssertStillBound(fixture, reservationId, identityId);
    }

    [Fact]
    public void InsertObject_EvidencePrecisionProfileMismatch_Rejected()
    {
        var fixture = Seed();
        var (reservationId, identityId) = Bound(fixture, "point_of_interest");
        var bytes = EnvelopeBytes("point", profileId: "other-precision-profile");
        var asset = RegisterVerified(fixture, bytes);
        fixture.Db.RecordAssetEnvelopeValidation(
            fixture.Project.ProjectId, asset.AssetId, GeometryEnvelopeValidator.Validate(bytes), Now + 4);

        var error = Assert.Throws<CoreDomainConflictException>(() =>
            ObjectCreationService.InsertObject(
                fixture.Db, fixture.Project.ProjectId, reservationId,
                DefinitionRecord(fixture, identityId, Definition("point_of_interest")),
                Registration(fixture), Membership(asset, "location", "point"), Now + 7));

        Assert.Contains("precision profile", error.Message);
        AssertStillBound(fixture, reservationId, identityId);
    }

    [Fact]
    public void InsertObject_EvidenceFamilyMismatch_Rejected()
    {
        var fixture = Seed();
        var (reservationId, identityId) = Bound(fixture, "river");
        // The envelope truthfully describes a multi_line_string; the manifest claims line_string.
        var multiLine = AssetFor(fixture, "multi_line_string");

        var error = Assert.Throws<CoreDomainConflictException>(() =>
            ObjectCreationService.InsertObject(
                fixture.Db, fixture.Project.ProjectId, reservationId,
                DefinitionRecord(fixture, identityId, Definition("river")),
                Registration(fixture), Membership(multiLine, "centerline", "line_string"), Now + 7));

        Assert.Contains("geometry_family", error.Message);
        AssertStillBound(fixture, reservationId, identityId);
    }

    [Fact]
    public void InsertObject_EvidenceBoundToOtherContentHash_Rejected()    {
        var fixture = Seed();
        var (reservationId, identityId) = Bound(fixture, "point_of_interest");
        var asset = AssetFor(fixture, "point");
        // Simulate a persisted evidence row that was produced for different bytes.
        fixture.Db.AssetEnvelopeValidations.RemoveAll(x => x.AssetId == asset.AssetId);
        fixture.Db.AssetEnvelopeValidations.Add(new AssetEnvelopeValidationRecord
        {
            ProjectId = fixture.Project.ProjectId,
            AssetId = asset.AssetId,
            ContentHash = new string('b', 64),
            ByteLength = asset.ByteLength,
            EnvelopeSchemaId = GeometryAssetEnvelope.FormatId,
            EnvelopeSchemaVersion = 1,
            GeometryFamily = "point",
            Dimension = 2,
            AxisOrder = "XY",
            Unit = "m",
            CoordinatePrecisionProfileId = ProfileId,
            SpatialReferenceId = SpatialReferenceId,
            ValidatorVersion = AssetEnvelopeValidationRules.ValidatorVersion,
            ValidatedAtUtcMs = Now + 4,
        });

        var error = Assert.Throws<CoreDomainConflictException>(() =>
            ObjectCreationService.InsertObject(
                fixture.Db, fixture.Project.ProjectId, reservationId,
                DefinitionRecord(fixture, identityId, Definition("point_of_interest")),
                Registration(fixture), Membership(asset, "location", "point"), Now + 7));

        Assert.Contains("content_hash", error.Message);
        AssertStillBound(fixture, reservationId, identityId);
    }

    // ---- R2.1: axis order and unit are evidence facts that authorization must compare ----

    [Fact]
    public void InsertObject_EvidenceAxisOrderMismatch_Rejected()
    {
        var fixture = Seed();
        var (reservationId, identityId) = Bound(fixture, "point_of_interest");
        // Structurally valid envelope, but its tuples are YX while the Map frame is XY.
        var bytes = EnvelopeBytes("point", axisOrder: "YX");
        var asset = RegisterVerified(fixture, bytes);
        fixture.Db.RecordAssetEnvelopeValidation(
            fixture.Project.ProjectId, asset.AssetId, GeometryEnvelopeValidator.Validate(bytes), Now + 4);

        var error = Assert.Throws<CoreDomainConflictException>(() =>
            ObjectCreationService.InsertObject(
                fixture.Db, fixture.Project.ProjectId, reservationId,
                DefinitionRecord(fixture, identityId, Definition("point_of_interest")),
                Registration(fixture), Membership(asset, "location", "point"), Now + 7));

        Assert.Contains("axis_order", error.Message);
        AssertStillBound(fixture, reservationId, identityId);
    }

    [Fact]
    public void InsertObject_EvidenceUnitMismatch_Rejected()
    {
        // The Map Spatial Reference declares a physical unit; the envelope is genuinely world-unit.
        // V1 has no unit conversion, so the pair cannot be published.
        var fixture = Seed(coordinateUnit: "m");
        var (reservationId, identityId) = Bound(fixture, "point_of_interest");
        var asset = AssetFor(fixture, "point");

        var error = Assert.Throws<CoreDomainConflictException>(() =>
            ObjectCreationService.InsertObject(
                fixture.Db, fixture.Project.ProjectId, reservationId,
                DefinitionRecord(fixture, identityId, Definition("point_of_interest")),
                Registration(fixture), Membership(asset, "location", "point"), Now + 7));

        Assert.Contains("unit", error.Message);
        AssertStillBound(fixture, reservationId, identityId);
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
