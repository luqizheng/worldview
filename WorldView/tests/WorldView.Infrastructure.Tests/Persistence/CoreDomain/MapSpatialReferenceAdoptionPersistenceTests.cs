using System;
using Microsoft.Data.Sqlite;
using System.IO;
using System.Linq;
using WorldView.Application.Abstractions;
using WorldView.Application.Bootstrap;
using WorldView.Domain.Fields;
using WorldView.Domain.Maps;
using WorldView.Domain.Objects;
using WorldView.Domain.Persistence;
using WorldView.Domain.Projects;
using WorldView.Infrastructure.Persistence;
using WorldView.Infrastructure.Persistence.CoreDomain;
using Xunit;

namespace WorldView.Infrastructure.Tests.Persistence.CoreDomain;

/// <summary>
/// WP-DESIGN-EXTENT-R1-EMPTY-MAP-READOPTION-CLOSURE（R1 P1-1 方案 B）真实 SQLite 集成测试：
/// 空 Map 的 Profile 采用/重采用在真实 Microsoft.Data.Sqlite 上的事务原子性——Definition
/// 创建与 Binding 更新同一事务；成功链路（默认→V1→V2→V3、Map 间隔离）与失败路径
/// （坐标承载内容拒绝、坐标框架不等价拒绝、Definition 插入失败回滚、Binding 更新失败
/// 回滚且无孤儿 Definition）。失败注入使用测试专用的 SQLite 触发器（真实 SQL 层失败，
/// 非测试替身）。内容判定谓词与 Domain 测试、契约使用同一规则。
/// </summary>
public sealed class MapSpatialReferenceAdoptionPersistenceTests : IDisposable
{
    private const long Now = 1_000;

    private readonly string _root;
    private readonly SqlitePackageDatabaseFactory _factory = new();
    private readonly ApplicationBootstrapper _bootstrapper = new();
    private readonly SqlitePackageDatabase _database;

    public MapSpatialReferenceAdoptionPersistenceTests()
    {
        _root = Path.Combine(Path.GetTempPath(), $"wv-adopt-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_root);
        _database = (SqlitePackageDatabase)_factory.CreateForFile(Path.Combine(_root, "project.sqlite"));
        _database.OpenAsync().GetAwaiter().GetResult();
        _bootstrapper.InitializeNewDatabaseAsync(_database, DateTimeOffset.UtcNow).GetAwaiter().GetResult();
        _ = new SqliteCoreDomainDatabase(_database);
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

    private SqliteCoreDomainDatabase Core() => new(_database);

    private SqliteConnectionAccess Access() => ((ISqliteConnectionProvider)_database).GetAccess();

    private long CountRows(string table, string? where = null)
    {
        return Access().Execute(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = $"SELECT COUNT(*) FROM {table} {where ?? string.Empty};";
            return (long)command.ExecuteScalar()!;
        });
    }

    private void ExecuteRaw(string sql)
    {
        Access().Execute(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            command.ExecuteNonQuery();
        });
    }

    private (ProjectRecord Project, MapCreationPlan Map) SeedProjectAndMap(string mapName = "M")
    {
        var core = Core();
        var project = ProjectRules.CreateProject("Adoption", Now);
        core.InsertProject(ProjectCreationPlan.Create(project));
        var map = MapService.CreateMap(core, project.ProjectId, mapName, Now + 1);
        return (project, map);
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

    /// <summary>真实坐标承载内容：Reserve→Bind→Insert 带 Map 注册（非 first-slice 类型，
    /// 无 membership——按契约规则 1「无 Map Objects」任一注册行即阻止采用）。</summary>
    private void SeedRegisteredMapObject(Guid projectId, Guid mapId)
    {
        var core = Core();
        var allocation = ObjectIdReservationService.ReserveByTypeKey(core, projectId, "road", null, Now + 40);
        var bound = ObjectIdReservationService.Bind(
            core, projectId, allocation.Reservation.ReservationId, ObjectSharingScope.MapLocal, mapId, Now + 40);
        ObjectCreationService.InsertObject(
            core, projectId, bound.ReservationId,
            new ObjectDefinitionRecord
            {
                ProjectId = projectId,
                ObjectIdentityId = bound.ObjectIdentityId!.Value,
                DefinitionSchemaVersion = BuiltinObjectTypes.DescriptorSchemaVersion,
                DefinitionPayloadJson = """{"road_class":"local"}""",
                DefinitionHash = string.Empty,
                UpdatedAtUtcMs = Now + 40,
            },
            new MapObjectRegistration { MapObjectRefId = Guid.NewGuid(), MapId = mapId },
            null,
            Now + 40);
        Assert.Equal(1, CountRows("core_map_object_ref", $"WHERE map_id = '{mapId:D}'"));
    }

    // ---- 1. 默认定义首次采用（真实持久化） ----

    [Fact]
    public void FirstAdoption_PersistsDefinitionAndBindingAtomically()
    {
        var (project, map) = SeedProjectAndMap();
        var defaultId = $"local-cartesian-2d-world-unit-{map.Map.MapId:N}";
        var core = Core();
        var beforeDefault = core.FindSpatialReferenceDefinition(project.ProjectId, defaultId)!;

        var adopted = MapSpatialReferenceService.AdoptDefinition(
            core, project.ProjectId, map.Map.MapId, Candidate(project.ProjectId, "adopt:v1"), Now + 10);

        Assert.Equal("adopt:v1", adopted.SpatialReferenceId);
        // 重读（新适配器实例 = 新查询）确认持久化。
        var reread = Core();
        Assert.Equal("adopt:v1", reread.FindMap(project.ProjectId, map.Map.MapId)!.SpatialReferenceId);
        var stored = reread.FindSpatialReferenceDefinition(project.ProjectId, "adopt:v1")!;
        Assert.NotNull(stored.PrecisionProfile);
        Assert.Equal("profile:adopt:v1", stored.PrecisionProfile!.ProfileId);
        // 旧内置默认定义原样保留（未修改、未删除）。
        var defaultAfter = reread.FindSpatialReferenceDefinition(project.ProjectId, defaultId)!;
        Assert.Equal(beforeDefault, defaultAfter);
        Assert.Equal(1, CountRows("core_spatial_reference", $"WHERE spatial_reference_id = 'adopt:v1'"));
    }

    // ---- 2/3. 已采用 Definition 再次采用与多次重采用 ----

    [Fact]
    public void RepeatedReadoption_Chain_PersistsAllGenerationsImmutable()
    {
        var (project, map) = SeedProjectAndMap();
        var core = Core();
        MapSpatialReferenceService.AdoptDefinition(
            core, project.ProjectId, map.Map.MapId, Candidate(project.ProjectId, "adopt:v1"), Now + 10);
        var v1 = Core().FindSpatialReferenceDefinition(project.ProjectId, "adopt:v1")!;

        MapSpatialReferenceService.AdoptDefinition(
            core, project.ProjectId, map.Map.MapId, Candidate(project.ProjectId, "adopt:v2", version: 2, createdAt: Now + 15), Now + 20);
        var v2 = Core().FindSpatialReferenceDefinition(project.ProjectId, "adopt:v2")!;
        MapSpatialReferenceService.AdoptDefinition(
            core, project.ProjectId, map.Map.MapId, Candidate(project.ProjectId, "adopt:v3", version: 3, createdAt: Now + 25), Now + 30);

        var reread = Core();
        Assert.Equal("adopt:v3", reread.FindMap(project.ProjectId, map.Map.MapId)!.SpatialReferenceId);
        // 三代定义全部持久化且前两代逐字节保留。
        Assert.Equal(v1, reread.FindSpatialReferenceDefinition(project.ProjectId, "adopt:v1"));
        Assert.Equal(v2, reread.FindSpatialReferenceDefinition(project.ProjectId, "adopt:v2"));
        Assert.Equal(3, CountRows("core_spatial_reference", "WHERE spatial_reference_id LIKE 'adopt:%'"));
        Assert.Equal(4, CountRows("core_spatial_reference"));
    }

    // ---- 4. 存在坐标承载内容时拒绝（真实 Object 注册；进入当前绑定非默认的重采用分支） ----

    [Fact]
    public void Readoption_WithRealMapObjectContent_Rejected_BindingAndDefinitionUnchanged()
    {
        var (project, map) = SeedProjectAndMap();
        var core = Core();
        // 先完成首次采用：当前绑定携带 Profile（非默认），确保拒绝发生在重采用分支本身。
        MapSpatialReferenceService.AdoptDefinition(
            core, project.ProjectId, map.Map.MapId, Candidate(project.ProjectId, "adopt:v1"), Now + 10);
        var v1 = Core().FindSpatialReferenceDefinition(project.ProjectId, "adopt:v1")!;
        SeedRegisteredMapObject(project.ProjectId, map.Map.MapId);

        var candidate = Candidate(project.ProjectId, "adopt:v2", version: 2);
        Assert.Throws<CoreDomainConflictException>(() =>
            MapSpatialReferenceService.AdoptDefinition(
                core, project.ProjectId, map.Map.MapId, candidate, Now + 50));

        var reread = Core();
        Assert.Equal("adopt:v1", reread.FindMap(project.ProjectId, map.Map.MapId)!.SpatialReferenceId);
        Assert.Equal(v1, reread.FindSpatialReferenceDefinition(project.ProjectId, "adopt:v1"));
        Assert.Equal(0, CountRows("core_spatial_reference", "WHERE spatial_reference_id = 'adopt:v2'"));
    }

    // ---- 4b. BindInitial 既有 fail-closed 分支的证据（R1 P2-6 缺口；本包行为保持不变） ----

    [Fact]
    public void BindInitial_WithRealMapObjectContent_Rejected_BindingUnchanged()
    {
        var (project, map) = SeedProjectAndMap();
        var core = Core();
        var defaultId = $"local-cartesian-2d-world-unit-{map.Map.MapId:N}";
        SeedRegisteredMapObject(project.ProjectId, map.Map.MapId);

        // 已注册、框架与默认不同（unit m + vertical reference）的定义——正是 R1 P1-1 证据链
        // 中「内置默认绑定但已有内容」的场景：内容检查必须在默认帧校验之后独立拒绝。
        SpatialReferenceService.RegisterDefinition(core, Candidate(project.ProjectId, "other:frame") with
        {
            CoordinateUnit = "m",
            VerticalReferenceId = "fixture:vertical",
            PrecisionProfile = Candidate(project.ProjectId, "other:frame").PrecisionProfile! with { CoordinateUnit = "m" },
            ProvenanceJson = "{\"source\":\"test-fixture\"}",
        });

        Assert.Throws<CoreDomainConflictException>(() =>
            MapSpatialReferenceService.BindInitial(core, project.ProjectId, map.Map.MapId, "other:frame", Now + 50));

        Assert.Equal(defaultId, Core().FindMap(project.ProjectId, map.Map.MapId)!.SpatialReferenceId);
    }

    // ---- 5. 不同 Map 之间隔离 ----

    [Fact]
    public void AdoptOnMapA_IsolatesMapB()
    {
        var (project, mapA) = SeedProjectAndMap("A");
        var core = Core();
        var mapB = MapService.CreateMap(core, project.ProjectId, "B", Now + 2);
        var mapBDefaultId = $"local-cartesian-2d-world-unit-{mapB.Map.MapId:N}";
        var mapBDefault = core.FindSpatialReferenceDefinition(project.ProjectId, mapBDefaultId)!;

        MapSpatialReferenceService.AdoptDefinition(
            core, project.ProjectId, mapA.Map.MapId, Candidate(project.ProjectId, "adopt:v1"), Now + 10);
        MapSpatialReferenceService.AdoptDefinition(
            core, project.ProjectId, mapA.Map.MapId, Candidate(project.ProjectId, "adopt:v2", version: 2), Now + 20);

        var reread = Core();
        Assert.Equal(mapBDefaultId, reread.FindMap(project.ProjectId, mapB.Map.MapId)!.SpatialReferenceId);
        Assert.Equal(mapBDefault, reread.FindSpatialReferenceDefinition(project.ProjectId, mapBDefaultId));
        // A 的两次采用不影响 B 的默认定义行——各 Map 独立默认定义（01A 事实）。
        Assert.Equal(4, CountRows("core_spatial_reference"));
    }

    // ---- 6. 坐标框架不一致时拒绝（候选身份未被占用，拒绝来自框架等价分支） ----

    [Fact]
    public void Readoption_FrameMismatch_Rejected_NoOrphanDefinition()
    {
        var (project, map) = SeedProjectAndMap();
        var core = Core();
        MapSpatialReferenceService.AdoptDefinition(
            core, project.ProjectId, map.Map.MapId, Candidate(project.ProjectId, "adopt:v1"), Now + 10);

        // 除 CoordinateUnit（与 Profile 单位联动）外与当前绑定完全等价——框架变化一律拒绝。
        var baseCandidate = Candidate(project.ProjectId, "adopt:frame-change", version: 2);
        var candidate = baseCandidate with
        {
            CoordinateUnit = "m",
            PrecisionProfile = baseCandidate.PrecisionProfile! with { CoordinateUnit = "m" },
        };
        Assert.Throws<CoreDomainConflictException>(() =>
            MapSpatialReferenceService.AdoptDefinition(
                core, project.ProjectId, map.Map.MapId, candidate, Now + 50));

        var reread = Core();
        Assert.Equal("adopt:v1", reread.FindMap(project.ProjectId, map.Map.MapId)!.SpatialReferenceId);
        Assert.Equal(0, CountRows("core_spatial_reference", "WHERE spatial_reference_id = 'adopt:frame-change'"));
    }

    // ---- 7. Definition 插入失败时回滚（真实 SQL 层失败注入） ----

    [Fact]
    public void Adoption_DefinitionInsertFailure_RollsBack_BindingUnchanged()
    {
        var (project, map) = SeedProjectAndMap();
        var core = Core();
        MapSpatialReferenceService.AdoptDefinition(
            core, project.ProjectId, map.Map.MapId, Candidate(project.ProjectId, "adopt:v1"), Now + 10);
        var v1 = Core().FindSpatialReferenceDefinition(project.ProjectId, "adopt:v1")!;
        var defaultCount = CountRows("core_spatial_reference");

        // 测试专用触发器：候选定义行 INSERT 在 SQL 层 ABORT（真实失败，非替身）。
        ExecuteRaw($"""
            CREATE TRIGGER trg_adopt_block_insert
            BEFORE INSERT ON core_spatial_reference
            WHEN NEW.spatial_reference_id = 'adopt:v2'
            BEGIN SELECT RAISE(ABORT, 'test: definition insert blocked'); END;
            """);

        var candidate = Candidate(project.ProjectId, "adopt:v2", version: 2);
        Assert.Throws<SqliteException>(() =>
            MapSpatialReferenceService.AdoptDefinition(
                core, project.ProjectId, map.Map.MapId, candidate, Now + 50));

        var reread = Core();
        Assert.Equal("adopt:v1", reread.FindMap(project.ProjectId, map.Map.MapId)!.SpatialReferenceId);
        Assert.Equal(v1, reread.FindSpatialReferenceDefinition(project.ProjectId, "adopt:v1"));
        Assert.Equal(defaultCount, CountRows("core_spatial_reference"));
        Assert.Equal(0, CountRows("core_spatial_reference", "WHERE spatial_reference_id = 'adopt:v2'"));
    }

    // ---- 8/9/10. Binding 更新失败时回滚：无孤儿 Definition，原 Binding 与指纹不变 ----

    [Fact]
    public void Adoption_BindingUpdateFailure_RollsBack_NoOrphanDefinition()
    {
        var (project, map) = SeedProjectAndMap();
        var core = Core();
        MapSpatialReferenceService.AdoptDefinition(
            core, project.ProjectId, map.Map.MapId, Candidate(project.ProjectId, "adopt:v1"), Now + 10);
        var v1 = Core().FindSpatialReferenceDefinition(project.ProjectId, "adopt:v1")!;
        var defaultCount = CountRows("core_spatial_reference");

        // 定义行插入成功后、Map 绑定 UPDATE 在 SQL 层 ABORT——正是「不得出现 Binding
        // 更新成功但 Definition 插入失败」的镜像场景：必须整体回滚、无孤儿定义。
        ExecuteRaw($"""
            CREATE TRIGGER trg_adopt_block_rebind
            BEFORE UPDATE OF spatial_reference_id ON core_map
            WHEN NEW.map_id = '{map.Map.MapId:D}'
            BEGIN SELECT RAISE(ABORT, 'test: binding update blocked'); END;
            """);

        var candidate = Candidate(project.ProjectId, "adopt:v2", version: 2);
        Assert.Throws<SqliteException>(() =>
            MapSpatialReferenceService.AdoptDefinition(
                core, project.ProjectId, map.Map.MapId, candidate, Now + 50));

        var reread = Core();
        // 原 Binding 与指纹不变。
        Assert.Equal("adopt:v1", reread.FindMap(project.ProjectId, map.Map.MapId)!.SpatialReferenceId);
        Assert.Equal(v1, reread.FindSpatialReferenceDefinition(project.ProjectId, "adopt:v1"));
        // 事务失败后数据库不存在孤立 Definition。
        Assert.Equal(defaultCount, CountRows("core_spatial_reference"));
        Assert.Equal(0, CountRows("core_spatial_reference", "WHERE spatial_reference_id = 'adopt:v2'"));

        // 触发器解除后同一候选可成功采用（失败不消耗身份、不留状态）。
        ExecuteRaw("DROP TRIGGER trg_adopt_block_rebind;");
        var retry = MapSpatialReferenceService.AdoptDefinition(
            core, project.ProjectId, map.Map.MapId, candidate, Now + 60);
        Assert.Equal("adopt:v2", Core().FindMap(project.ProjectId, map.Map.MapId)!.SpatialReferenceId);
        Assert.Equal("adopt:v2", retry.SpatialReferenceId);
    }

    // ---- 端口层 fail-closed：篡改指纹的候选在真实库上被拒且零写入 ----

    [Fact]
    public void Adopt_TamperedFingerprint_RejectedBeforeWrite()
    {
        var (project, map) = SeedProjectAndMap();
        var core = Core();

        var tampered = SpatialReferenceRules.Create(Candidate(project.ProjectId, "adopt:tampered"))
            with { ProvenanceJson = "{\"source\":\"tampered\"}" };

        Assert.Throws<ArgumentException>(() => core.AdoptMapSpatialReference(
            new SpatialReferenceAdoptionPlan
            {
                ProjectId = project.ProjectId,
                MapId = map.Map.MapId,
                CandidateDefinition = tampered,
                NowUtcMs = Now + 10,
            }));
        Assert.Equal(0, CountRows("core_spatial_reference", "WHERE spatial_reference_id = 'adopt:tampered'"));
        Assert.Equal($"local-cartesian-2d-world-unit-{map.Map.MapId:N}",
            Core().FindMap(project.ProjectId, map.Map.MapId)!.SpatialReferenceId);
    }
}
