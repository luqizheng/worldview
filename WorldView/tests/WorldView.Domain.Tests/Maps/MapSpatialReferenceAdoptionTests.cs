using System;
using System.Collections.Generic;
using System.Linq;
using WorldView.Domain.Fields;
using WorldView.Domain.Maps;
using WorldView.Domain.Objects;
using WorldView.Domain.Persistence;
using WorldView.Domain.Projects;
using WorldView.Domain.Tests.TestDoubles;
using Xunit;

namespace WorldView.Domain.Tests.Maps;

/// <summary>
/// WP-DESIGN-EXTENT-R1-EMPTY-MAP-READOPTION-CLOSURE（R1 P1-1 方案 B）Domain 语义测试：
/// 空 Map 的 Profile 采用/重采用生命周期（内置默认 → V1 → V2 → V3）、坐标框架不变约束、
/// 坐标承载内容拒绝（含已 Undo 旧 revision 的几何成员）、Map 间隔离、旧 Definition
/// 不可变与失败原子性。判定谓词与真实 SQLite 实现及契约（所有权契约 §7、EXTENT 契约
/// §20.3 规则 1/4）使用同一规则：Map Object 注册 ∪ revision 几何证据行 ∪ Field Dataset。
/// </summary>
public sealed class MapSpatialReferenceAdoptionTests
{
    private const long Now = 1_000;

    private readonly FakeCoreDomainDatabase _database = new();
    private readonly ProjectRecord _project;
    private readonly Guid _mapId;

    public MapSpatialReferenceAdoptionTests()
    {
        _project = ProjectRules.CreateProject("Adoption", Now);
        _database.InsertProject(ProjectCreationPlan.Create(_project));
        var map = MapRules.CreateMap(_project, "World", Now + 1);
        _database.CreateMapStructure(map);
        _mapId = map.Map.MapId;
    }

    /// <summary>与内置默认帧逐项等价、仅携带 Profile/身份/Provenance 差异的候选。</summary>
    private static SpatialReferenceDefinitionRecord Candidate(
        Guid projectId, string id, int version = 1, long createdAt = Now + 5) => new()
    {
        ProjectId = projectId,
        SpatialReferenceId = id,
        DefinitionVersion = version,
        Kind = SpatialReferenceKind.LocalCartesian,
        CoordinateUnit = "world-unit",
        AxisOrder = SpatialAxisOrder.XY,
        Dimension = 2,
        ValidDomainJson = "{}",
        WrapBehavior = SpatialWrapBehavior.None,
        VerticalReferenceId = null,
        PrecisionProfile = new CoordinatePrecisionProfileRecord
        {
            ProfileId = $"profile:{id}",
            Version = 1,
            CoordinateUnit = "world-unit",
            AxisOrder = SpatialAxisOrder.XY,
            NumericRepresentation = "decimal",
            MaximumAbsoluteQuantizationError = 0.000001m,
            RoundingMode = MidpointRounding.ToEven,
            MinimumAuthoringTolerance = 0.001m,
            SmallestMeaningfulFeatureSize = 0.01m,
        },
        DefinitionParametersJson = "{\"origin\":\"map-local\"}",
        MeasurementCapabilitiesJson = "{}",
        ProvenanceJson = $"{{\"source\":\"test-fixture\",\"adopted\":\"{id}\"}}",
        DefinitionFingerprint = "",
        CreatedAtUtcMs = createdAt,
    };

    private SpatialReferenceDefinitionRecord CurrentDefinition() =>
        SpatialReferenceService.FindDefinition(_database, _project.ProjectId,
            _database.FindMap(_project.ProjectId, _mapId)!.SpatialReferenceId!)!;

    // ---- 场景 1：Built-in Default → V1 成功 ----

    [Fact]
    public void Adopt_FromBuiltInDefault_Succeeds()
    {
        var before = CurrentDefinition();

        var adopted = MapSpatialReferenceService.AdoptDefinition(
            _database, _project.ProjectId, _mapId, Candidate(_project.ProjectId, "adopt:v1"), Now + 10);

        Assert.Equal("adopt:v1", adopted.SpatialReferenceId);
        var stored = SpatialReferenceService.FindDefinition(_database, _project.ProjectId, "adopt:v1")!;
        Assert.NotNull(stored.PrecisionProfile);
        Assert.Equal("profile:adopt:v1", stored.PrecisionProfile!.ProfileId);
        // 旧内置默认定义原样保留（按其自身身份读取——绑定已指向新一代）。
        Assert.Equal(before, SpatialReferenceService.FindDefinition(
            _database, _project.ProjectId, before.SpatialReferenceId));
    }

    // ---- 场景 2/3：V1 → V2 → V3 多次重采用成功（Map 无坐标承载内容） ----

    [Fact]
    public void Adopt_ReadoptionChain_DefaultToV1ToV2ToV3_Succeeds()
    {
        MapSpatialReferenceService.AdoptDefinition(
            _database, _project.ProjectId, _mapId, Candidate(_project.ProjectId, "adopt:v1"), Now + 10);
        MapSpatialReferenceService.AdoptDefinition(
            _database, _project.ProjectId, _mapId, Candidate(_project.ProjectId, "adopt:v2", version: 2), Now + 20);
        var third = MapSpatialReferenceService.AdoptDefinition(
            _database, _project.ProjectId, _mapId, Candidate(_project.ProjectId, "adopt:v3", version: 3), Now + 30);

        Assert.Equal("adopt:v3", third.SpatialReferenceId);
        Assert.Equal(3, _database.SpatialReferenceDefinitions.Count(x => x.SpatialReferenceId.StartsWith("adopt:", StringComparison.Ordinal)));
        // 每次采用都是新身份；前两代原样保留。
        Assert.Equal("adopt:v2", FindAdopted("adopt:v2").SpatialReferenceId);
        Assert.Equal(2, FindAdopted("adopt:v2").DefinitionVersion);
        Assert.NotNull(FindAdopted("adopt:v1").PrecisionProfile);
    }

    // ---- 场景 4：有坐标承载内容时拒绝（对象注册 / 已 Undo 旧 revision 几何成员 / Field Dataset） ----

    [Fact]
    public void Adopt_WithRegisteredMapObject_Rejected()
    {
        MapSpatialReferenceService.AdoptDefinition(
            _database, _project.ProjectId, _mapId, Candidate(_project.ProjectId, "adopt:v1"), Now + 10);
        _database.MapObjectRefs.Add(new MapObjectRefRecord
        {
            MapObjectRefId = Guid.NewGuid(),
            ProjectId = _project.ProjectId,
            MapId = _mapId,
            ObjectIdentityId = Guid.NewGuid(),
            CreatedAtUtcMs = Now + 40,
        });

        var conflict = Assert.Throws<CoreDomainConflictException>(() =>
            MapSpatialReferenceService.AdoptDefinition(
                _database, _project.ProjectId, _mapId, Candidate(_project.ProjectId, "adopt:v2", version: 2), Now + 50));
        Assert.Equal("adopt:v1", _database.FindMap(_project.ProjectId, _mapId)!.SpatialReferenceId);
        Assert.Null(FindAdopted("adopt:v2"));
        Assert.NotNull(conflict.Message);
    }

    [Fact]
    public void Adopt_WithGeometryMemberInUndoneRevision_StillRejected()
    {
        // Undo 语义：旧 revision 行与几何证据行永久保留；cursor 回退不解除采用限制。
        // 当前活动 revision（revision zero）不含该几何成员——阻止依据是持久化保留的历史行。
        MapSpatialReferenceService.AdoptDefinition(
            _database, _project.ProjectId, _mapId, Candidate(_project.ProjectId, "adopt:v1"), Now + 10);
        var undoneRevisionId = Guid.NewGuid(); // 非活动、仅历史保留的 revision
        _database.InitialStateRevisionAssets.Add((
            ProjectId: _project.ProjectId,
            MapId: _mapId,
            RevisionId: undoneRevisionId,
            ObjectIdentityId: Guid.NewGuid(),
            AssetId: Guid.NewGuid(),
            GeometryRole: "centerline"));

        Assert.Throws<CoreDomainConflictException>(() =>
            MapSpatialReferenceService.AdoptDefinition(
                _database, _project.ProjectId, _mapId, Candidate(_project.ProjectId, "adopt:v2", version: 2), Now + 50));
        Assert.Equal("adopt:v1", _database.FindMap(_project.ProjectId, _mapId)!.SpatialReferenceId);
    }

    [Fact]
    public void Adopt_WithFieldDataset_Rejected()
    {
        _database.FieldDatasets.Add(new FieldDatasetRecord
        {
            FieldDatasetId = Guid.NewGuid(),
            ProjectId = _project.ProjectId,
            MapId = _mapId,
            FieldKey = "elevation",
            DescriptorSchemaVersion = 1,
            SemanticsId = "fixture:semantics",
            CurrentFieldRevisionId = null,
            CreatedAtUtcMs = Now + 40,
            UpdatedAtUtcMs = Now + 40,
        });

        Assert.Throws<CoreDomainConflictException>(() =>
            MapSpatialReferenceService.AdoptDefinition(
                _database, _project.ProjectId, _mapId, Candidate(_project.ProjectId, "adopt:v1"), Now + 50));
        Assert.Equal($"local-cartesian-2d-world-unit-{_mapId:N}",
            _database.FindMap(_project.ProjectId, _mapId)!.SpatialReferenceId);
        Assert.Null(FindAdopted("adopt:v1"));
    }

    // ---- 场景 5：坐标框架变化一律拒绝（fail-closed；转换流程不在本操作范围） ----

    [Theory]
    [InlineData("unit")]
    [InlineData("kind")]
    [InlineData("axisOrder")]
    [InlineData("dimension")]
    [InlineData("wrapBehavior")]
    [InlineData("verticalReference")]
    [InlineData("validDomain")]
    [InlineData("definitionParameters")]
    [InlineData("measurementCapabilities")]
    public void Adopt_CoordinateFrameChange_Rejected(string aspect)
    {
        var candidate = Candidate(_project.ProjectId, "adopt:frame-change");
        candidate = aspect switch
        {
            "unit" => candidate with { CoordinateUnit = "m", PrecisionProfile = candidate.PrecisionProfile! with { CoordinateUnit = "m" } },
            "kind" => candidate with { Kind = SpatialReferenceKind.Projected },
            "axisOrder" => candidate with { AxisOrder = SpatialAxisOrder.YX, PrecisionProfile = candidate.PrecisionProfile! with { AxisOrder = SpatialAxisOrder.YX } },
            "dimension" => candidate with { Dimension = 3 },
            "wrapBehavior" => candidate with { WrapBehavior = SpatialWrapBehavior.WrapX },
            "verticalReference" => candidate with { VerticalReferenceId = "fixture:vertical" },
            "validDomain" => candidate with { ValidDomainJson = "{\"max_x\":\"1000\",\"max_y\":\"1000\",\"min_x\":\"-1000\",\"min_y\":\"-1000\"}" },
            "definitionParameters" => candidate with { DefinitionParametersJson = "{\"origin\":\"global\"}" },
            "measurementCapabilities" => candidate with { MeasurementCapabilitiesJson = "{\"area\":true}" },
            _ => throw new ArgumentOutOfRangeException(nameof(aspect), aspect, null),
        };

        Assert.Throws<CoreDomainConflictException>(() =>
            MapSpatialReferenceService.AdoptDefinition(_database, _project.ProjectId, _mapId, candidate, Now + 10));
        Assert.Equal($"local-cartesian-2d-world-unit-{_mapId:N}",
            _database.FindMap(_project.ProjectId, _mapId)!.SpatialReferenceId);
        Assert.Null(FindAdopted("adopt:frame-change"));
    }

    [Fact]
    public void Adopt_ProfileOnlyDifference_IsNotAFrameChange()
    {
        // 框架等价 Partition 的正向证明：仅身份/版本/Profile/Provenance/时间不同 → 允许。
        var candidate = Candidate(_project.ProjectId, "adopt:profile-only") with
        {
            PrecisionProfile = Candidate(_project.ProjectId, "adopt:profile-only").PrecisionProfile! with
            {
                ProfileId = "profile:tighter",
                Version = 2,
                MaximumAbsoluteQuantizationError = 0.0000001m,
            },
            ProvenanceJson = "{\"source\":\"test-fixture\",\"derived\":\"re-adoption\"}",
            CreatedAtUtcMs = Now + 99,
        };

        var adopted = MapSpatialReferenceService.AdoptDefinition(
            _database, _project.ProjectId, _mapId, candidate, Now + 100);

        Assert.Equal("adopt:profile-only", adopted.SpatialReferenceId);
        Assert.Equal("profile:tighter",
            SpatialReferenceService.FindDefinition(_database, _project.ProjectId, "adopt:profile-only")!.PrecisionProfile!.ProfileId);
    }

    // ---- 场景 6：Map A 重采用不影响 Map B ----

    [Fact]
    public void Adopt_MapA_LeavesMapB_BindingAndDefinitionUnchanged()
    {
        var mapB = MapRules.CreateMap(_project, "Other", Now + 2);
        _database.CreateMapStructure(mapB);
        var mapBDefault = _database.FindMap(_project.ProjectId, mapB.Map.MapId)!.SpatialReferenceId;
        MapSpatialReferenceService.AdoptDefinition(
            _database, _project.ProjectId, _mapId, Candidate(_project.ProjectId, "adopt:v1"), Now + 10);

        MapSpatialReferenceService.AdoptDefinition(
            _database, _project.ProjectId, _mapId, Candidate(_project.ProjectId, "adopt:v2", version: 2), Now + 20);

        var mapBAfter = _database.FindMap(_project.ProjectId, mapB.Map.MapId)!;
        Assert.Equal(mapBDefault, mapBAfter.SpatialReferenceId);
        // Map B 的内置默认定义内容不变（同 Project 内每 Map 独立默认行）。
        var mapBDefinition = SpatialReferenceService.FindDefinition(_database, _project.ProjectId, mapBDefault!)!;
        Assert.Null(mapBDefinition.PrecisionProfile);
    }

    // ---- 场景 7：重采用后旧 Definition 原样保留（含指纹） ----

    [Fact]
    public void Adopt_PreviousDefinitions_RemainImmutable()
    {
        var v1 = MapSpatialReferenceService.AdoptDefinition(
            _database, _project.ProjectId, _mapId, Candidate(_project.ProjectId, "adopt:v1"), Now + 10);
        var v1Snapshot = SpatialReferenceService.FindDefinition(_database, _project.ProjectId, v1.SpatialReferenceId)!;

        MapSpatialReferenceService.AdoptDefinition(
            _database, _project.ProjectId, _mapId, Candidate(_project.ProjectId, "adopt:v2", version: 2), Now + 20);

        var v1After = SpatialReferenceService.FindDefinition(_database, _project.ProjectId, "adopt:v1")!;
        Assert.Equal(v1Snapshot, v1After);
        Assert.Equal(v1Snapshot.DefinitionFingerprint, v1After.DefinitionFingerprint);
        Assert.Equal(1, v1After.DefinitionVersion);
    }

    // ---- 场景 8：Definition 创建失败 → 原 Binding 不变、无孤儿 ----

    [Fact]
    public void Adopt_CandidateIdentityConflict_BindingUnchanged()
    {
        MapSpatialReferenceService.AdoptDefinition(
            _database, _project.ProjectId, _mapId, Candidate(_project.ProjectId, "adopt:v1"), Now + 10);

        // 候选身份已被上一代占用（重放同一候选）→ 创建失败，绑定不变。
        Assert.Throws<CoreDomainConflictException>(() =>
            MapSpatialReferenceService.AdoptDefinition(
                _database, _project.ProjectId, _mapId, Candidate(_project.ProjectId, "adopt:v1"), Now + 20));
        Assert.Equal("adopt:v1", _database.FindMap(_project.ProjectId, _mapId)!.SpatialReferenceId);
        Assert.Equal(1, _database.SpatialReferenceDefinitions.Count(x => x.SpatialReferenceId == "adopt:v1"));
    }

    [Fact]
    public void Adopt_TamperedCandidateFingerprint_RejectedBeforeAnyWrite()
    {
        // 端口层 fail-closed：指纹与内容不符的候选在创建前被拒（不写入任何行）。
        var tampered = SpatialReferenceRules.Create(Candidate(_project.ProjectId, "adopt:tampered"))
            with { ProvenanceJson = "{\"source\":\"tampered\"}" };

        Assert.Throws<ArgumentException>(() => _database.AdoptMapSpatialReference(new SpatialReferenceAdoptionPlan
        {
            ProjectId = _project.ProjectId,
            MapId = _mapId,
            CandidateDefinition = tampered,
            NowUtcMs = Now + 10,
        }));
        Assert.Equal($"local-cartesian-2d-world-unit-{_mapId:N}",
            _database.FindMap(_project.ProjectId, _mapId)!.SpatialReferenceId);
        Assert.Null(FindAdopted("adopt:tampered"));
    }

    [Fact]
    public void Adopt_CrossProjectCandidate_Rejected()
    {
        var foreignProject = ProjectRules.CreateProject("Foreign", Now);
        Assert.Throws<CoreDomainConflictException>(() =>
            MapSpatialReferenceService.AdoptDefinition(
                _database, _project.ProjectId, _mapId, Candidate(foreignProject.ProjectId, "adopt:foreign"), Now + 10));
        Assert.Null(FindAdopted("adopt:foreign"));
    }

    // ---- 范围守卫：未绑定 Map 不是采用/重采用 ----

    [Fact]
    public void Adopt_UnboundMap_Rejected()
    {
        var unbound = _database.FindMap(_project.ProjectId, _mapId)! with { SpatialReferenceId = null };
        _database.Maps.Remove(_database.Maps.Single(m => m.MapId == _mapId));
        _database.Maps.Add(unbound);

        Assert.Throws<CoreDomainConflictException>(() =>
            MapSpatialReferenceService.AdoptDefinition(
                _database, _project.ProjectId, _mapId, Candidate(_project.ProjectId, "adopt:v1"), Now + 10));
        Assert.Null(FindAdopted("adopt:v1"));
    }

    private SpatialReferenceDefinitionRecord? FindAdopted(string id) =>
        _database.SpatialReferenceDefinitions.FirstOrDefault(x => x.SpatialReferenceId == id);
}
