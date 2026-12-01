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

    /// <summary>
    /// r10 fixture：Precision Profile 只能经 Profile Adoption 安装（Ownership V1 §11），
    /// 因此 Seed 声明 Map Extent 后走 <see cref="MapSpatialReferenceService.AdoptDefinition"/>
    /// 唯一安装路径；envelope/manifest 必须引用 adopted 定义的 SR/Profile 身份。
    /// </summary>
    private sealed record Fixture(
        FakeCoreDomainDatabase Db,
        ProjectRecord Project,
        Guid MapId,
        Dictionary<string, AssetRecord> Assets,
        string SpatialReferenceId,
        string ProfileId)
    {
        /// <summary>Adoption 安装的可信 Precision Profile（validator v2 精确坐标验证输入）。</summary>
        public CoordinatePrecisionProfileRecord TrustedProfile => Db.FindSpatialReferenceDefinition(Project.ProjectId, SpatialReferenceId)!.PrecisionProfile!;
    }

    private static Fixture Seed()
    {
        var db = new FakeCoreDomainDatabase();
        var project = ProjectRules.CreateProject("R1", Now);
        db.InsertProject(ProjectCreationPlan.Create(project));
        var mapPlan = MapRules.CreateMap(project, "R1 Map", Now + 1);
        db.CreateMapStructure(mapPlan);
        var projectId = project.ProjectId;
        var mapId = mapPlan.Map.MapId;

        // Declared Extent 是 Adoption 的硬前置（Gate M 输入）；Envelope V1 要求
        // world-unit/XY/non-wrapping 绑定，与内置默认帧一致（frame-equivalent adoption）。
        var state = MapInitialStateService.ReadActiveState(db, projectId, mapId);
        MapInitialStateService.DeclareMapExtent(
            db, projectId, mapId,
            state.Cursor.ActiveRevisionId, state.Cursor.CursorVersion,
            new MapExtent(-1000m, -1000m, 1000m, 1000m), Now + 2);
        var bound = MapSpatialReferenceService.AdoptDefinition(db, new MapSpatialReferenceAdoptionRequest
        {
            ProjectId = projectId,
            MapId = mapId,
            SmallestMeaningfulFeatureSize = 0.5m,
            NowUtcMs = Now + 3,
        });
        var adopted = db.FindSpatialReferenceDefinition(projectId, bound.SpatialReferenceId!)
            ?? throw new InvalidOperationException("fixture adoption failed");

        return new Fixture(
            db, project, mapId,
            new Dictionary<string, AssetRecord>(StringComparer.Ordinal),
            adopted.SpatialReferenceId,
            adopted.PrecisionProfile!.ProfileId);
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

        var bytes = EnvelopeBytes(fixture, family);
        var asset = RegisterVerified(fixture, bytes);
        fixture.Db.RecordAssetEnvelopeValidation(
            fixture.Project.ProjectId, asset.AssetId, GeometryEnvelopeValidator.Validate(bytes, fixture.TrustedProfile), Now + 4);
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
        Fixture fixture,
        string family,
        string? profileId = null,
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
            spatial_reference_id = spatialReferenceId ?? fixture.SpatialReferenceId,
            axis_order = axisOrder,
            unit = unit,
            coordinate_precision_profile_id = profileId ?? fixture.ProfileId,
            geometry_family = family,
            dimension,
            body,
        }));
    }

    private static string Definition(string typeKey) => typeKey switch
    {
        "point_of_interest" => """{"canonical_name":"POI","poi_category":"landmark"}""",
        "river" => """{"canonical_name":"River","river_class":"perennial"}""",
        "landmass" => """{"canonical_name":"Landmass","landform_class":"island"}""",
        "road" => """{"road_class":"local"}""",
        _ => throw new ArgumentOutOfRangeException(nameof(typeKey)),
    };

    private static InitialObjectMembership Membership(
        Fixture fixture,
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
                    spatial_reference_id = fixture.SpatialReferenceId,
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
                null, Membership(fixture, AssetFor(fixture, family), role, family), Now + 7));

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
                Registration(fixture), Membership(fixture, AssetFor(fixture, "line_string"), "reach", "line_string"), Now + 7));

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
            Registration(fixture), Membership(fixture, AssetFor(fixture, family), role, family), Now + 7);

        Assert.Equal(
            ReservationState.Inserted,
            fixture.Db.FindReservation(fixture.Project.ProjectId, reservationId)!.State);
        Assert.Equal(
            ObjectLifecycleStatus.Active,
            fixture.Db.FindObject(fixture.Project.ProjectId, identityId)!.LifecycleStatus);
        Assert.NotNull(fixture.Db.FindMapObjectRef(fixture.Project.ProjectId, fixture.MapId, identityId));
        var state = MapInitialStateService.ReadActiveState(fixture.Db, fixture.Project.ProjectId, fixture.MapId);
        // revision 0（空）→ revision 1（Seed 声明 Extent）→ revision 2（本插入）。
        Assert.Equal(2, state.Snapshot.Revision.RevisionNumber);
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
        var integrityOnly = IntegrityOnlyAsset(fixture, EnvelopeBytes(fixture, family));

        var error = Assert.Throws<CoreDomainConflictException>(() =>
            ObjectCreationService.InsertObject(
                fixture.Db, fixture.Project.ProjectId, reservationId,
                DefinitionRecord(fixture, identityId, Definition(typeKey)),
                Registration(fixture), Membership(fixture, integrityOnly, role, family), Now + 7));

        Assert.Contains("envelope", error.Message, StringComparison.OrdinalIgnoreCase);
        AssertStillBound(fixture, reservationId, identityId);
    }

    [Fact]
    public void InsertObject_EvidencePrecisionProfileMismatch_Rejected()
    {
        var fixture = Seed();
        var (reservationId, identityId) = Bound(fixture, "point_of_interest");
        var bytes = EnvelopeBytes(fixture, "point", profileId: "other-precision-profile");
        var asset = RegisterVerified(fixture, bytes);
        fixture.Db.RecordAssetEnvelopeValidation(
            fixture.Project.ProjectId, asset.AssetId, GeometryEnvelopeValidator.Validate(bytes, fixture.TrustedProfile), Now + 4);

        var error = Assert.Throws<CoreDomainConflictException>(() =>
            ObjectCreationService.InsertObject(
                fixture.Db, fixture.Project.ProjectId, reservationId,
                DefinitionRecord(fixture, identityId, Definition("point_of_interest")),
                Registration(fixture), Membership(fixture, asset, "location", "point"), Now + 7));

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
                Registration(fixture), Membership(fixture, multiLine, "centerline", "line_string"), Now + 7));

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
            CoordinatePrecisionProfileId = fixture.ProfileId,
            SpatialReferenceId = fixture.SpatialReferenceId,
            ValidatorVersion = AssetEnvelopeValidationRules.ValidatorVersion,
            ValidatedAtUtcMs = Now + 4,
        });

        var error = Assert.Throws<CoreDomainConflictException>(() =>
            ObjectCreationService.InsertObject(
                fixture.Db, fixture.Project.ProjectId, reservationId,
                DefinitionRecord(fixture, identityId, Definition("point_of_interest")),
                Registration(fixture), Membership(fixture, asset, "location", "point"), Now + 7));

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
        var bytes = EnvelopeBytes(fixture, "point", axisOrder: "YX");
        var asset = RegisterVerified(fixture, bytes);
        fixture.Db.RecordAssetEnvelopeValidation(
            fixture.Project.ProjectId, asset.AssetId, GeometryEnvelopeValidator.Validate(bytes, fixture.TrustedProfile), Now + 4);

        var error = Assert.Throws<CoreDomainConflictException>(() =>
            ObjectCreationService.InsertObject(
                fixture.Db, fixture.Project.ProjectId, reservationId,
                DefinitionRecord(fixture, identityId, Definition("point_of_interest")),
                Registration(fixture), Membership(fixture, asset, "location", "point"), Now + 7));

        Assert.Contains("axis_order", error.Message);
        AssertStillBound(fixture, reservationId, identityId);
    }

    [Fact]
    public void InsertObject_EvidenceUnitMismatch_Rejected()
    {
        // r10 之后 Map 只能绑定 world-unit 帧（Declared Extent V1 硬前置），因此"SR 单位与
        // envelope 单位不一致"通过手写损坏证据行复现：除 unit 外与真实证据完全一致，
        // 授权比较必须拒绝（FOUNDATION-01C-R2.1 语义保持不变）。
        var fixture = Seed();
        var (reservationId, identityId) = Bound(fixture, "point_of_interest");
        var asset = AssetFor(fixture, "point");
        fixture.Db.AssetEnvelopeValidations.RemoveAll(x => x.AssetId == asset.AssetId);
        fixture.Db.AssetEnvelopeValidations.Add(new AssetEnvelopeValidationRecord
        {
            ProjectId = fixture.Project.ProjectId,
            AssetId = asset.AssetId,
            ContentHash = asset.ContentHash,
            ByteLength = asset.ByteLength,
            EnvelopeSchemaId = GeometryAssetEnvelope.FormatId,
            EnvelopeSchemaVersion = 1,
            GeometryFamily = "point",
            Dimension = 2,
            AxisOrder = "XY",
            Unit = "m",
            CoordinatePrecisionProfileId = fixture.ProfileId,
            SpatialReferenceId = fixture.SpatialReferenceId,
            ValidatorVersion = AssetEnvelopeValidationRules.ValidatorVersion,
            ValidatedAtUtcMs = Now + 4,
        });

        // V1 unit 词汇只有 world-unit，因此非词汇 unit 在证据读取边界即数据损坏
        // （fail-closed）；授权比较分支在单值词汇下不可达，此测试证明损坏证据不能授权发布。
        var error = Assert.Throws<CoreDomainDataException>(() =>
            ObjectCreationService.InsertObject(
                fixture.Db, fixture.Project.ProjectId, reservationId,
                DefinitionRecord(fixture, identityId, Definition("point_of_interest")),
                Registration(fixture), Membership(fixture, asset, "location", "point"), Now + 7));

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
