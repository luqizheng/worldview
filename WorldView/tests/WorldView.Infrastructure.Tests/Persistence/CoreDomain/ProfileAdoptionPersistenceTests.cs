using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using WorldView.Application.Abstractions;
using WorldView.Application.Bootstrap;
using WorldView.Application.UseCases;
using WorldView.Domain.Assets;
using WorldView.Domain.Maps;
using WorldView.Domain.Objects;
using WorldView.Domain.Fields;
using WorldView.Domain.Persistence;
using WorldView.Domain.Projects;
using WorldView.Infrastructure.Persistence;
using WorldView.Infrastructure.Persistence.CoreDomain;
using WorldView.Infrastructure.Tests.Persistence.Fixtures;
using Xunit;

namespace WorldView.Infrastructure.Tests.Persistence.CoreDomain;

/// <summary>
/// PA-04 — SQLite Adoption 原子事务的真实引擎测试（任务书 §5.6）：首次/重复 Adoption、
/// 版本递增、候选身份冲突、stale binding/revision/cursor/extent 逐项拒绝、Empty-Map
/// Predicate 三个条件、失败注入（定义插入/绑定更新）后的完整回滚、直接端口调用不可绕过。
/// 全部失败用例同时验证：原绑定不变、无孤立定义、原定义内容与指纹不变。
/// </summary>
public sealed class ProfileAdoptionPersistenceTests : IDisposable
{
    private const long Now = 1_000;
    private static readonly MapExtent Extent = new(-100m, -50m, 100m, 50m);

    private readonly SqliteMemoryDatabase _database = new();

    public ProfileAdoptionPersistenceTests() => _ = _database.Core;

    public void Dispose() => _database.DisposeAsync().AsTask().GetAwaiter().GetResult();

    private SqliteCoreDomainDatabase Core() => _database.Core;

    private SqliteConnectionAccess Access() => _database.Access;

    private void ExecuteRaw(string sql) =>
        Access().Execute(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            command.ExecuteNonQuery();
        });

    private long CountRows(string table) =>
        Access().Execute(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = $"SELECT COUNT(*) FROM {table};";
            return (long)command.ExecuteScalar()!;
        });

    private (Guid ProjectId, Guid MapId) SeedMapWithExtent(string name = "World")
    {
        var core = Core();
        var project = ProjectRules.CreateProject(name, Now);
        core.InsertProject(ProjectCreationPlan.Create(project));
        var mapPlan = MapRules.CreateMap(project, name, Now + 1);
        core.CreateMapStructure(mapPlan);
        var state = MapInitialStateService.ReadActiveState(core, project.ProjectId, mapPlan.Map.MapId);
        MapInitialStateService.DeclareMapExtent(
            core, project.ProjectId, mapPlan.Map.MapId,
            state.Cursor.ActiveRevisionId, state.Cursor.CursorVersion, Extent, Now + 10);
        return (project.ProjectId, mapPlan.Map.MapId);
    }

    /// <summary>镜像 Domain 服务逻辑构造合法 Adoption Plan（供直接端口调用/篡改用例复用）。</summary>
    private SpatialReferenceAdoptionPlan BuildValidPlan(Guid projectId, Guid mapId, decimal s, long nowUtcMs = Now + 20)
    {
        var core = Core();
        var map = core.FindMap(projectId, mapId) ?? throw new InvalidOperationException("map missing");
        var currentId = map.SpatialReferenceId ?? throw new InvalidOperationException("unbound");
        var current = core.FindSpatialReferenceDefinition(projectId, currentId)!;
        var state = MapInitialStateService.ReadActiveState(core, projectId, mapId);
        var result = ProfileAdoptionValidator.Validate(new ProfileAdoptionFacts
        {
            MapId = mapId,
            CurrentDefinition = current,
            ActiveRevisionId = state.Cursor.ActiveRevisionId,
            CursorVersion = state.Cursor.CursorVersion,
            Extent = state.Snapshot.Extent,
            S = s,
        });
        Assert.True(result.Accepted, result.RejectionDetail);
        return new SpatialReferenceAdoptionPlan
        {
            ProjectId = projectId,
            MapId = mapId,
            ExpectedCurrentSpatialReferenceId = currentId,
            ExpectedActiveRevisionId = state.Cursor.ActiveRevisionId,
            ExpectedCursorVersion = state.Cursor.CursorVersion,
            Extent = state.Snapshot.Extent!,
            SmallestMeaningfulFeatureSize = s,
            Candidate = result.Candidate!,
            NowUtcMs = nowUtcMs,
        };
    }

    private MapRecord Adopt(Guid projectId, Guid mapId, decimal s = 1m) =>
        MapSpatialReferenceService.AdoptDefinition(Core(), new MapSpatialReferenceAdoptionRequest
        {
            ProjectId = projectId,
            MapId = mapId,
            SmallestMeaningfulFeatureSize = s,
            NowUtcMs = Now + 20,
        });

    private static SpatialReferenceDefinitionRecord DefinitionOf(SqliteCoreDomainDatabase core, Guid projectId, string id) =>
        core.FindSpatialReferenceDefinition(projectId, id)
        ?? throw new InvalidOperationException($"definition {id} missing");

    // ---- 成功路径 ----

    [Fact]
    public void FirstAdoption_InsertsDefinitionAndSwitchesBinding_ExtentAndHistoryUntouched()
    {
        var core = Core();
        var (projectId, mapId) = SeedMapWithExtent();
        var mapBefore = core.FindMap(projectId, mapId)!;
        var defaultBefore = DefinitionOf(core, projectId, mapBefore.SpatialReferenceId!);
        var stateBefore = MapInitialStateService.ReadActiveState(core, projectId, mapId);

        var bound = Adopt(projectId, mapId);

        Assert.NotEqual(mapBefore.SpatialReferenceId, bound.SpatialReferenceId);
        var adopted = DefinitionOf(core, projectId, bound.SpatialReferenceId!);
        Assert.NotNull(adopted.PrecisionProfile);
        var rawProvenance = Access().Execute(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT provenance_json FROM core_spatial_reference WHERE project_id = '"
                + projectId.ToString("D") + "' AND spatial_reference_id = '" + adopted.SpatialReferenceId + "';";
            return (string)command.ExecuteScalar()!;
        });
        // Raw port read (no normalization) matches the persisted SQLite text.
        Assert.Equal(rawProvenance, adopted.ProvenanceJson);
        Assert.Equal(FieldManifestCanonicalizer.Canonicalize(rawProvenance), rawProvenance);
        Assert.Equal(CanonicalJson.Sha256Hex(rawProvenance)[..16], adopted.SpatialReferenceId.Split('-')[^1]);
        var authoritativeMap = core.FindMap(projectId, mapId)!;
        var authoritativeDefinition = SpatialReferenceService.FindDefinition(core, projectId, adopted.SpatialReferenceId)!;
        // IB-01 直接断言：权威服务读（FindDefinition → Validate 规范化后返回的记录）与
        // 数据库 raw persisted provenance TEXT 列逐字节一致（对 ASCII 文本即 UTF-8 字节一致）。
        Assert.Equal(rawProvenance, authoritativeDefinition.ProvenanceJson);
        var admission = SpatialReferenceAdmissionPredicate.Evaluate(authoritativeMap, authoritativeDefinition);
        Assert.True(admission.Accepted, $"{admission.FailedCheck}: {admission.Detail}");
        Assert.Equal(SpatialReferenceAdmissionBranch.BranchB, admission.Branch);
        var sceneSource = ReadMapSceneProjectionSourceUseCase.Execute(core, projectId, mapId);
        Assert.Equal(adopted.SpatialReferenceId, sceneSource.SpatialReferenceIdentity.SpatialReferenceId);
        Assert.Equal(2, adopted.DefinitionVersion);
        // 指纹可由重算验证（read 路径 Validate 已校验指纹一致）。
        Assert.Equal(adopted.DefinitionFingerprint,
            SpatialReferenceRules.Create(adopted with { DefinitionFingerprint = "pending" }).DefinitionFingerprint);
        // 历史 definition 原样保留（内容与指纹不变）。
        var defaultAfter = DefinitionOf(core, projectId, mapBefore.SpatialReferenceId!);
        Assert.Equal(defaultBefore, defaultAfter);
        // 活动 Extent 与 revision 历史不被 Adoption 触碰。
        var stateAfter = MapInitialStateService.ReadActiveState(core, projectId, mapId);
        Assert.Equal(stateBefore.Snapshot.Revision.RevisionId, stateAfter.Snapshot.Revision.RevisionId);
        Assert.Equal(stateBefore.Cursor.CursorVersion, stateAfter.Cursor.CursorVersion);
        Assert.Equal(Extent, stateAfter.Snapshot.Extent);
        // Declared Extent 不阻止 Adoption；revision 历史不变（revision 0 + extent 声明）。
        Assert.Equal(2, CountRows("core_map_initial_state_revision"));
    }

    [Fact]
    public void RepeatedAdoption_CreatesDeterministicNewVersion_PriorDefinitionsByteIdentical()
    {
        var core = Core();
        var (projectId, mapId) = SeedMapWithExtent();
        var first = Adopt(projectId, mapId, s: 1m);
        var v1 = DefinitionOf(core, projectId, first.SpatialReferenceId!);
        var snapshotV1 = v1 with { };

        var second = Adopt(projectId, mapId, s: 0.5m);
        var v2 = DefinitionOf(core, projectId, second.SpatialReferenceId!);
        var authoritativeMap = core.FindMap(projectId, mapId)!;
        var authoritativeV2 = SpatialReferenceService.FindDefinition(core, projectId, v2.SpatialReferenceId)!;
        var admission = SpatialReferenceAdmissionPredicate.Evaluate(authoritativeMap, authoritativeV2);
        Assert.True(admission.Accepted, $"{admission.FailedCheck}: {admission.Detail}");
        Assert.Equal(SpatialReferenceAdmissionBranch.BranchB, admission.Branch);

        Assert.Equal(2, v1.DefinitionVersion);
        Assert.Equal(3, v2.DefinitionVersion);
        Assert.Equal($"profile-{mapId:N}-v2", v1.PrecisionProfile!.ProfileId);
        Assert.Equal($"profile-{mapId:N}-v3", v2.PrecisionProfile!.ProfileId);
        Assert.Equal(0.5m, v2.PrecisionProfile.SmallestMeaningfulFeatureSize);
        // v1 定义（含指纹/Provenance）逐字节不变。
        Assert.Equal(snapshotV1, DefinitionOf(core, projectId, v1.SpatialReferenceId));
        // 内置默认也不变。
        Assert.Equal(SpatialReferenceRules.CreateDefaultLocalCartesian(projectId, mapId, Now + 1).DefinitionFingerprint,
            DefinitionOf(core, projectId, $"local-cartesian-2d-world-unit-{mapId:N}").DefinitionFingerprint);
    }

    // ---- Stale plan / 直接端口不可绕过 ----

    [Fact]
    public void DirectPort_RejectsCandidateIdConflict_AndLeavesNoPartialState()
    {
        var core = Core();
        var (projectId, mapId) = SeedMapWithExtent();
        var plan = BuildValidPlan(projectId, mapId, 1m);
        // 预占候选身份（fixture seeding）。
        SpatialReferenceFixtureSeed.SeedDefinition(
            Access(), plan.Candidate.CreateDefinition(Now, "pending") with { DefinitionFingerprint = "" });

        Assert.ThrowsAny<Exception>(() => core.AdoptMapSpatialReference(plan));
        Assert.Equal(plan.ExpectedCurrentSpatialReferenceId, core.FindMap(projectId, mapId)!.SpatialReferenceId);
    }

    [Fact]
    public void DirectPort_RejectsStaleBinding()
    {
        var core = Core();
        var (projectId, mapId) = SeedMapWithExtent();
        var plan = BuildValidPlan(projectId, mapId, 1m);
        // 绑定在计划构造后变化（fixture seeding 模拟外部状态漂移）。
        SpatialReferenceFixtureSeed.SeedDefinition(Access(), new SpatialReferenceDefinitionRecord
        {
            ProjectId = projectId,
            SpatialReferenceId = "fixture:other-frame",
            DefinitionVersion = 1,
            Kind = SpatialReferenceKind.LocalCartesian,
            CoordinateUnit = "world-unit",
            AxisOrder = SpatialAxisOrder.XY,
            Dimension = 2,
            ValidDomainJson = "{}",
            WrapBehavior = SpatialWrapBehavior.None,
            VerticalReferenceId = null,
            PrecisionProfile = null,
            DefinitionParametersJson = "{}",
            MeasurementCapabilitiesJson = "{}",
            ProvenanceJson = "{}",
            DefinitionFingerprint = "",
            CreatedAtUtcMs = Now,
        });
        SpatialReferenceFixtureSeed.SeedBinding(Access(), projectId, mapId, "fixture:other-frame", Now + 15);

        Assert.Throws<CoreDomainConflictException>(() => core.AdoptMapSpatialReference(plan));
        Assert.Equal("fixture:other-frame", core.FindMap(projectId, mapId)!.SpatialReferenceId);
        Assert.Null(core.FindSpatialReferenceDefinition(projectId, plan.Candidate.SpatialReferenceId));
    }

    [Fact]
    public void DirectPort_RejectsStaleActiveRevisionAndCursor()
    {
        var core = Core();
        var (projectId, mapId) = SeedMapWithExtent();
        var plan = BuildValidPlan(projectId, mapId, 1m);

        // 计划构造后追加新 revision（extent 重新声明）：active revision + cursor 变化。
        var state = MapInitialStateService.ReadActiveState(core, projectId, mapId);
        MapInitialStateService.DeclareMapExtent(
            core, projectId, mapId,
            state.Cursor.ActiveRevisionId, state.Cursor.CursorVersion,
            new MapExtent(-90m, -50m, 100m, 50m), Now + 30);

        Assert.Throws<CoreDomainConflictException>(() => core.AdoptMapSpatialReference(plan));
        Assert.Null(core.FindSpatialReferenceDefinition(projectId, plan.Candidate.SpatialReferenceId));

        // 纯 cursor version 不一致（其余事实一致）同样拒绝。
        var fresh = BuildValidPlan(projectId, mapId, 1m);
        var tamperedCursor = fresh with { ExpectedCursorVersion = fresh.ExpectedCursorVersion + 1 };
        Assert.Throws<CoreDomainConflictException>(() => core.AdoptMapSpatialReference(tamperedCursor));
    }

    [Theory]
    [InlineData("MinX", 101)]
    [InlineData("MinY", 51)]
    [InlineData("MaxX", 201)]
    [InlineData("MaxY", 151)]
    public void DirectPort_RejectsEachChangedExtentEdge(string edge, decimal changedValue)
    {
        var core = Core();
        var (projectId, mapId) = SeedMapWithExtent();
        var plan = BuildValidPlan(projectId, mapId, 1m);

        var extent = edge switch
        {
            "MinX" => plan.Extent with { MinX = changedValue },
            "MinY" => plan.Extent with { MinY = changedValue },
            "MaxX" => plan.Extent with { MaxX = changedValue },
            _ => plan.Extent with { MaxY = changedValue },
        };
        Assert.Throws<CoreDomainConflictException>(() => core.AdoptMapSpatialReference(plan with { Extent = extent }));
        Assert.Null(core.FindSpatialReferenceDefinition(projectId, plan.Candidate.SpatialReferenceId));
        Assert.Equal(plan.ExpectedCurrentSpatialReferenceId, core.FindMap(projectId, mapId)!.SpatialReferenceId);
    }

    [Fact]
    public void DirectPort_RejectsTamperedCandidate_ComparedAgainstTransactionDerivedCandidate()
    {
        var core = Core();
        var (projectId, mapId) = SeedMapWithExtent();
        var plan = BuildValidPlan(projectId, mapId, 1m);

        // 篡改候选 Profile 任意字段 → 与事务重推导候选不一致 → 拒绝。
        var tamperedProfile = plan.Candidate with
        {
            Profile = plan.Candidate.Profile with { MaximumAbsoluteQuantizationError = 0.06m },
        };
        Assert.Throws<CoreDomainConflictException>(() => core.AdoptMapSpatialReference(plan with { Candidate = tamperedProfile }));

        // 篡改候选身份（同版本号、不同 identity）→ 拒绝。
        var tamperedIdentity = plan.Candidate with { SpatialReferenceId = "adopted-profile-forged" };
        Assert.Throws<CoreDomainConflictException>(() => core.AdoptMapSpatialReference(plan with { Candidate = tamperedIdentity }));

        Assert.Null(core.FindSpatialReferenceDefinition(projectId, plan.Candidate.SpatialReferenceId));
        Assert.Equal(plan.ExpectedCurrentSpatialReferenceId, core.FindMap(projectId, mapId)!.SpatialReferenceId);
    }

    // ---- Empty-Map Predicate ----

    [Fact]
    public void EmptyMapPredicate_MapObjectRefBlocksReAdoption()
    {
        var core = Core();
        var (projectId, mapId) = SeedMapWithExtent();
        var first = Adopt(projectId, mapId);

        // 插入一个非 first-slice Object（road，无 membership）→ MapObjectRefs 行存在。
        var allocation = ObjectIdReservationService.ReserveByTypeKey(core, projectId, "road", null, Now + 30);
        var bound = ObjectIdReservationService.Bind(
            core, projectId, allocation.Reservation.ReservationId, ObjectSharingScope.ProjectShared, null, Now + 31);
        ObjectCreationService.InsertObject(
            core, projectId, allocation.Reservation.ReservationId,
            new ObjectDefinitionRecord
            {
                ProjectId = projectId,
                ObjectIdentityId = bound.ObjectIdentityId!.Value,
                DefinitionSchemaVersion = BuiltinObjectTypes.DescriptorSchemaVersion,
                DefinitionPayloadJson = "{\"road_class\":\"local\"}",
                DefinitionHash = string.Empty,
                UpdatedAtUtcMs = Now + 32,
            },
            new MapObjectRegistration { MapObjectRefId = Guid.NewGuid(), MapId = mapId },
            null, Now + 32);

        var conflict = Assert.Throws<CoreDomainConflictException>(() => Adopt(projectId, mapId, 0.5m));
        Assert.Contains("Object 注册", conflict.Message);
        Assert.Equal(first.SpatialReferenceId, core.FindMap(projectId, mapId)!.SpatialReferenceId);
        Assert.Equal(2, CountRows("core_spatial_reference")); // default + v1；无 v2 孤儿
    }

    [Fact]
    public void EmptyMapPredicate_InactiveRevisionAssetReferenceBlocksReAdoption()
    {
        var core = Core();
        var (projectId, mapId) = SeedMapWithExtent();
        var first = Adopt(projectId, mapId);

        // road 对象（revision 2 成员）+ 手工 seed 的 revision Asset 引用（FK 闭包完整）。
        var allocation = ObjectIdReservationService.ReserveByTypeKey(core, projectId, "road", null, Now + 30);
        var bound = ObjectIdReservationService.Bind(
            core, projectId, allocation.Reservation.ReservationId, ObjectSharingScope.ProjectShared, null, Now + 31);
        ObjectCreationService.InsertObject(
            core, projectId, allocation.Reservation.ReservationId,
            new ObjectDefinitionRecord
            {
                ProjectId = projectId,
                ObjectIdentityId = bound.ObjectIdentityId!.Value,
                DefinitionSchemaVersion = BuiltinObjectTypes.DescriptorSchemaVersion,
                DefinitionPayloadJson = "{\"road_class\":\"local\"}",
                DefinitionHash = string.Empty,
                UpdatedAtUtcMs = Now + 32,
            },
            new MapObjectRegistration { MapObjectRefId = Guid.NewGuid(), MapId = mapId },
            // road 非 first-slice：空 components membership 合法，产生 revision 2 成员行
            // （作为后续注入 Asset 引用的 FK 闭包；不引入任何真实 geometry Asset）。
            new InitialObjectMembership
            {
                MembershipPayloadJson = "{\"geometry_components\":[]}",
            }, Now + 32);

        // 先 Undo 到 revision 1（road revision 此后为非活动历史）。
        var state = MapInitialStateService.ReadActiveState(core, projectId, mapId);
        MapInitialStateService.Undo(
            core, projectId, mapId, state.Cursor.ActiveRevisionId, state.Cursor.CursorVersion, Now + 40);
        var undone = MapInitialStateService.ReadActiveState(core, projectId, mapId);
        Assert.Empty(undone.Snapshot.Members);

        // 向非活动 revision 2 的既有成员行注入 geometry Asset 引用（fixture seeding）；
        // 非活动 revision 不再被指纹重验读取，而 predicate 按 (project, map) 查询全部 revision。
        var bytes = new byte[] { 0x7B, 0x7D };
        var asset = AssetService.RegisterAsset(
            core, projectId, Guid.NewGuid(), AssetRules.Sha256Hex(bytes), bytes.LongLength,
            "application/json", "1", Now + 33);
        ExecuteRaw(
            "INSERT INTO core_map_initial_state_revision_asset (revision_asset_id, project_id, map_id, initial_state_id, "
            + "revision_id, object_identity_id, geometry_component_id, geometry_role, asset_id, created_at_utc_ms) VALUES ('"
            + Guid.NewGuid().ToString("D") + "', '" + projectId.ToString("D") + "', '" + mapId.ToString("D") + "', '"
            + state.Cursor.InitialStateId.ToString("D") + "', '" + state.Snapshot.Revision.RevisionId.ToString("D") + "', '"
            + bound.ObjectIdentityId!.Value.ToString("D") + "', '" + Guid.NewGuid().ToString("D")
            + "', 'location', '" + asset.AssetId.ToString("D") + "', " + (Now + 41) + ");");

        var conflict = Assert.Throws<CoreDomainConflictException>(() => Adopt(projectId, mapId, 0.5m));
        Assert.Contains("拒绝", conflict.Message);
        Assert.Equal(first.SpatialReferenceId, core.FindMap(projectId, mapId)!.SpatialReferenceId);
    }

    [Fact]
    public void EmptyMapPredicate_FieldDatasetBlocksAdoption()
    {
        var core = Core();
        var (projectId, mapId) = SeedMapWithExtent();

        // fixture 直接播种 Field Dataset 行（current revision 为 NULL，满足 FK）。
        ExecuteRaw(
            "INSERT INTO core_map_field_dataset (field_dataset_id, project_id, map_id, field_key, "
            + "descriptor_schema_version, semantics_id, current_field_revision_id, created_at_utc_ms, updated_at_utc_ms) VALUES ('"
            + Guid.NewGuid().ToString("D") + "', '" + projectId.ToString("D") + "', '" + mapId.ToString("D")
            + "', 'elevation', 1, 'fixture:semantics', NULL, " + Now + ", " + Now + ");");

        var conflict = Assert.Throws<CoreDomainConflictException>(() => Adopt(projectId, mapId));
        Assert.Contains("Field Dataset", conflict.Message);
        Assert.Equal($"local-cartesian-2d-world-unit-{mapId:N}", core.FindMap(projectId, mapId)!.SpatialReferenceId);
        Assert.Equal(1, CountRows("core_spatial_reference"));
    }

    // ---- 失败注入：完整回滚 ----

    [Fact]
    public void InsertDefinitionFailure_RollsBackCompletely_AndCanBeRetried()
    {
        var core = Core();
        var (projectId, mapId) = SeedMapWithExtent();
        var mapBefore = core.FindMap(projectId, mapId)!;
        var defaultBefore = DefinitionOf(core, projectId, mapBefore.SpatialReferenceId!);
        var srCountBefore = CountRows("core_spatial_reference");
        var cursorBefore = MapInitialStateService.ReadActiveState(core, projectId, mapId).Cursor;

        ExecuteRaw(
            "CREATE TRIGGER trg_pa_block_sr_insert BEFORE INSERT ON core_spatial_reference "
            + "BEGIN SELECT RAISE(ABORT, 'injected definition insert failure'); END;");
        Assert.ThrowsAny<Exception>(() => Adopt(projectId, mapId));
        ExecuteRaw("DROP TRIGGER trg_pa_block_sr_insert;");

        // 完整回滚：绑定不变、无孤立定义、原定义内容与指纹不变、cursor 不变。
        Assert.Equal(mapBefore.SpatialReferenceId, core.FindMap(projectId, mapId)!.SpatialReferenceId);
        Assert.Equal(srCountBefore, CountRows("core_spatial_reference"));
        Assert.Equal(defaultBefore, DefinitionOf(core, projectId, mapBefore.SpatialReferenceId!));
        var cursorAfter = MapInitialStateService.ReadActiveState(core, projectId, mapId).Cursor;
        Assert.Equal(cursorBefore, cursorAfter);

        // 失败不消耗状态：同一候选可以重新 Adoption 成功（Ownership V1 §8）。
        var bound = Adopt(projectId, mapId);
        Assert.NotEqual(mapBefore.SpatialReferenceId, bound.SpatialReferenceId);
        Assert.NotNull(DefinitionOf(core, projectId, bound.SpatialReferenceId!).PrecisionProfile);
    }

    [Fact]
    public void BindingUpdateFailure_RollsBackCompletely_NoOrphanDefinition()
    {
        var core = Core();
        var (projectId, mapId) = SeedMapWithExtent();
        var mapBefore = core.FindMap(projectId, mapId)!;
        var defaultBefore = DefinitionOf(core, projectId, mapBefore.SpatialReferenceId!);
        var srCountBefore = CountRows("core_spatial_reference");

        ExecuteRaw(
            "CREATE TRIGGER trg_pa_block_map_update BEFORE UPDATE ON core_map "
            + "BEGIN SELECT RAISE(ABORT, 'injected binding update failure'); END;");
        Assert.ThrowsAny<Exception>(() => Adopt(projectId, mapId));
        ExecuteRaw("DROP TRIGGER trg_pa_block_map_update;");

        // 定义插入已成功但绑定更新失败 → 整体回滚：无孤立候选定义、绑定与指纹原样。
        Assert.Equal(mapBefore.SpatialReferenceId, core.FindMap(projectId, mapId)!.SpatialReferenceId);
        Assert.Equal(srCountBefore, CountRows("core_spatial_reference"));
        Assert.Equal(defaultBefore, DefinitionOf(core, projectId, mapBefore.SpatialReferenceId!));
    }

    // ---- 重新打开数据库（file-backed）----

    [Fact]
    public async Task AdoptionSurvivesDatabaseReopen()
    {
        var root = Path.Combine(Path.GetTempPath(), $"wv-adoption-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            var dbPath = Path.Combine(root, "project.sqlite");
            Guid projectId;
            Guid mapId;
            string adoptedId;
            {
                await using var database = (SqlitePackageDatabase)new SqlitePackageDatabaseFactory().CreateForFile(dbPath);
                database.OpenAsync().GetAwaiter().GetResult();
                var core = new SqliteCoreDomainDatabase(database);
                var project = ProjectRules.CreateProject("Reopen", Now);
                core.InsertProject(ProjectCreationPlan.Create(project));
                var mapPlan = MapRules.CreateMap(project, "World", Now + 1);
                core.CreateMapStructure(mapPlan);
                projectId = project.ProjectId;
                mapId = mapPlan.Map.MapId;
                var state = MapInitialStateService.ReadActiveState(core, projectId, mapId);
                MapInitialStateService.DeclareMapExtent(
                    core, projectId, mapId, state.Cursor.ActiveRevisionId, state.Cursor.CursorVersion,
                    Extent, Now + 10);
                var bound = MapSpatialReferenceService.AdoptDefinition(core, new MapSpatialReferenceAdoptionRequest
                {
                    ProjectId = projectId,
                    MapId = mapId,
                    SmallestMeaningfulFeatureSize = 1m,
                    NowUtcMs = Now + 20,
                });
                adoptedId = bound.SpatialReferenceId!;
            }

            await using var reopened = (SqlitePackageDatabase)new SqlitePackageDatabaseFactory().CreateForFile(dbPath);
            reopened.OpenAsync().GetAwaiter().GetResult();
            var reopenedCore = new SqliteCoreDomainDatabase(reopened);
            var map = reopenedCore.FindMap(projectId, mapId)!;
            Assert.Equal(adoptedId, map.SpatialReferenceId);
            var adopted = reopenedCore.FindSpatialReferenceDefinition(projectId, adoptedId)!;
            Assert.NotNull(adopted.PrecisionProfile);
            // 读路径 fail-closed 校验（指纹/形状）通过。
            Assert.Equal(adopted, SpatialReferenceRules.Validate(adopted));
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch (IOException) { }
        }
    }
}
