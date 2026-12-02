using System;
using System.Linq;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using WorldView.Domain.Maps;
using WorldView.Domain.Persistence;
using WorldView.Infrastructure.Persistence.CoreDomain.EfCore;

namespace WorldView.Infrastructure.Persistence.CoreDomain;

/// <summary>Persistence operations for immutable project-scoped Spatial Reference definitions.</summary>
public sealed partial class SqliteCoreDomainDatabase
{
    public SpatialReferenceDefinitionRecord? FindSpatialReferenceDefinition(Guid projectId, string spatialReferenceId) =>
        _ef.Execute(db =>
        {
            var entity = db.SpatialReferences.AsNoTracking().SingleOrDefault(x =>
                x.ProjectId == projectId && x.SpatialReferenceId == spatialReferenceId);
            return entity is null ? null : MapSpatialReference(entity);
        });

    public void InsertSpatialReferenceDefinition(SpatialReferenceDefinitionRecord definition)
    {
        var validated = SpatialReferenceRules.Validate(definition);
        // Ownership V1 §11.1/§24：普通注册永远不是 Adoption 路径。Profile-bearing 候选
        // 一律拒绝——即使通过通用形状校验（泛型 Create/Validate 不足以放行）。
        if (validated.PrecisionProfile is not null)
            throw new CoreDomainConflictException(
                "InsertSpatialReferenceDefinition 不接受 Precision Profile；profile-bearing 定义只允许在 AdoptMapSpatialReference 原子事务内、完整 r10 验证通过后插入。");
        _ef.Execute(db =>
        {
            using var transaction = db.Database.BeginTransaction();
            try
            {
                if (!db.Projects.Any(x => x.ProjectId == validated.ProjectId))
                    throw new CoreDomainConflictException("Spatial Reference Project 不存在。");
                if (db.SpatialReferences.Any(x => x.ProjectId == validated.ProjectId
                    && x.SpatialReferenceId == validated.SpatialReferenceId))
                    throw new CoreDomainConflictException("Spatial Reference identity 已存在且不可覆盖。");

                db.SpatialReferences.Add(MapSpatialReferenceEntity(validated));
                db.SaveChanges();
                transaction.Commit();
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqliteException sqlite)
            {
                transaction.Rollback();
                throw sqlite;
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        });
    }

    public MapRecord BindMapSpatialReference(Guid projectId, Guid mapId, string spatialReferenceId, long nowUtcMs) =>
        _ef.Execute(db =>
        {
            using var transaction = db.Database.BeginTransaction();
            try
            {
                var map = db.Maps.SingleOrDefault(x => x.ProjectId == projectId && x.MapId == mapId)
                    ?? throw new CoreDomainConflictException("Map 不存在或不属于当前 Project。");

                // Ownership V1 §10.2/§11.1(2)/§24(2)：事务内独立重读绑定与目标定义。
                // 仅接受 NULL 绑定 + profile-free 目标；已绑定 Map 即使相同 ID 也拒绝，
                // fixture 或任何其他路线插入的 profile-bearing 定义同样拒绝。
                var definitionEntity = db.SpatialReferences.AsNoTracking().SingleOrDefault(x =>
                    x.ProjectId == projectId && x.SpatialReferenceId == spatialReferenceId)
                    ?? throw new CoreDomainConflictException("Spatial Reference 不存在或不属于当前 Project。");
                if (MapSpatialReference(definitionEntity).PrecisionProfile is not null)
                    throw new CoreDomainConflictException(
                        "BindMapSpatialReference 只接受 profile-free 目标定义；Precision Profile 只能通过 AdoptMapSpatialReference 安装。");
                if (map.SpatialReferenceId is not null)
                    throw new CoreDomainConflictException(
                        "Map 已绑定 Spatial Reference；再次绑定（包括相同 ID）一律拒绝，既有绑定的唯一变更路径是 AdoptMapSpatialReference。");

                map.SpatialReferenceId = spatialReferenceId;
                map.UpdatedAtUtcMs = nowUtcMs;
                db.SaveChanges();
                transaction.Commit();
                return MapMap(map);
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqliteException sqlite)
            {
                transaction.Rollback();
                throw sqlite;
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        });

    /// <summary>
    /// 唯一允许安装 Precision Profile 的原子 Adoption 事务（DESIGN-EXTENT §23/§24；
    /// Ownership V1 §7/§11/§12）。事务内重读全部权威事实并逐项与 plan 预期比对；
    /// 用同一 Domain <see cref="ProfileAdoptionValidator"/> 以事务重读事实重验证并与
    /// plan 候选逐项比对（持久化层不实现第二份数值推导）；独立执行候选身份唯一性、
    /// 确定性版本递增与 Empty-Map Predicate（无 MapObjectRefs、无任何 Initial State
    /// revision 的 Asset 引用——包括非活动/撤销 revision 保留的引用、无 Field Dataset；
    /// Declared Extent 本身不是 geometry-bearing content，不阻止 Adoption）。
    /// 全部通过后同一事务插入新 immutable 定义并切换绑定；任何失败整体回滚。
    /// </summary>
    public MapRecord AdoptMapSpatialReference(SpatialReferenceAdoptionPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(plan.Candidate);

        return _ef.Execute(db =>
        {
            using var transaction = db.Database.BeginTransaction();
            try
            {
                // ---- 事务内重读权威事实（不信任事务外快照）----
                if (!db.Projects.AsNoTracking().Any(x => x.ProjectId == plan.ProjectId))
                    throw new CoreDomainConflictException("Spatial Reference Project 不存在。");
                var map = db.Maps.SingleOrDefault(x => x.ProjectId == plan.ProjectId && x.MapId == plan.MapId)
                    ?? throw new CoreDomainConflictException("Map 不存在或不属于当前 Project。");

                if (map.SpatialReferenceId is null
                    || !string.Equals(map.SpatialReferenceId, plan.ExpectedCurrentSpatialReferenceId, StringComparison.Ordinal))
                    throw new CoreDomainConflictException(
                        "当前绑定与计划预期不一致（stale binding 或未绑定），拒绝 Adoption。");
                var currentEntity = db.SpatialReferences.AsNoTracking().SingleOrDefault(x =>
                    x.ProjectId == plan.ProjectId && x.SpatialReferenceId == plan.ExpectedCurrentSpatialReferenceId)
                    ?? throw new CoreDomainDataException("Map 当前绑定的 Spatial Reference 定义缺失。");
                var current = MapSpatialReference(currentEntity);

                var cursor = db.MapInitialStateCursors.AsNoTracking().SingleOrDefault(x =>
                    x.project_id == plan.ProjectId && x.map_id == plan.MapId)
                    ?? throw new CoreDomainDataException("Map 缺少 Initial State cursor（数据损坏）。");
                if (cursor.active_revision_id != plan.ExpectedActiveRevisionId)
                    throw new CoreDomainConflictException(
                        "活动 Initial State revision 与计划预期不一致（stale revision），拒绝 Adoption。");
                if (cursor.cursor_version != plan.ExpectedCursorVersion)
                    throw new CoreDomainConflictException(
                        "cursor version 与计划预期不一致（stale cursor），拒绝 Adoption。");

                var revision = db.MapInitialStateRevisions.AsNoTracking().SingleOrDefault(x =>
                    x.project_id == plan.ProjectId
                    && x.map_id == plan.MapId
                    && x.initial_state_id == cursor.initial_state_id
                    && x.revision_id == cursor.active_revision_id)
                    ?? throw new CoreDomainDataException("cursor 指向的活动 revision 不存在（数据损坏）。");
                var extent = ReadRevisionExtent(revision)
                    ?? throw new CoreDomainConflictException("活动 revision 未声明 Map Extent，拒绝 Adoption。");
                if (!ExtentEquals(extent, plan.Extent))
                    throw new CoreDomainConflictException(
                        "活动 Extent 边界与计划预期不一致（stale extent），拒绝 Adoption。");

                // ---- 同一 Domain validator 用事务重读事实重验证 ----
                var facts = new ProfileAdoptionFacts
                {
                    MapId = plan.MapId,
                    CurrentDefinition = current,
                    ActiveRevisionId = cursor.active_revision_id,
                    CursorVersion = cursor.cursor_version,
                    Extent = extent,
                    S = plan.SmallestMeaningfulFeatureSize,
                };
                var result = ProfileAdoptionValidator.Validate(facts);
                if (!result.Accepted)
                    throw ProfileAdoptionRejections.ToConflict(result);
                var candidate = result.Candidate!;

                // Plan 与事务事实不一致时不得继续写入：候选 identity/version/Provenance/
                // Profile 与派生数值逐项比对（validator 重推导是唯一权威）。
                if (!string.Equals(candidate.SpatialReferenceId, plan.Candidate.SpatialReferenceId, StringComparison.Ordinal)
                    || candidate.DefinitionVersion != plan.Candidate.DefinitionVersion
                    || !string.Equals(candidate.ProvenanceJson, plan.Candidate.ProvenanceJson, StringComparison.Ordinal)
                    || candidate.T != plan.Candidate.T
                    || candidate.Q != plan.Candidate.Q
                    || candidate.M != plan.Candidate.M
                    || candidate.PStar != plan.Candidate.PStar
                    || !PrecisionProfileEquals(candidate.Profile, plan.Candidate.Profile))
                    throw new CoreDomainConflictException(
                        "计划候选与事务重读事实的重推导候选不一致，拒绝 Adoption。");

                // ---- 独立事务约束 ----
                if (db.SpatialReferences.AsNoTracking().Any(x =>
                        x.ProjectId == plan.ProjectId && x.SpatialReferenceId == candidate.SpatialReferenceId))
                    throw new CoreDomainConflictException("候选 Spatial Reference identity 已被占用，拒绝 Adoption。");
                if (candidate.DefinitionVersion != current.DefinitionVersion + 1)
                    throw new CoreDomainConflictException("候选 definition version 不符合确定性递增规则，拒绝 Adoption。");

                // Empty-Map Predicate（persisted state，非调用方断言；§23.3 / 任务书 5.3）。
                if (db.MapObjectRefs.AsNoTracking().Any(x => x.project_id == plan.ProjectId && x.map_id == plan.MapId))
                    throw new CoreDomainConflictException("Map 已有 Object 注册，Empty-Map Predicate 拒绝 Adoption。");
                if (db.MapInitialStateRevisionAssets.AsNoTracking().Any(x =>
                        x.project_id == plan.ProjectId && x.map_id == plan.MapId))
                    throw new CoreDomainConflictException(
                        "Map 的 Initial State revision（含非活动/撤销 revision）保留 geometry Asset 引用，Empty-Map Predicate 拒绝 Adoption。");
                if (db.FieldDatasets.AsNoTracking().Any(x => x.ProjectId == plan.ProjectId && x.MapId == plan.MapId))
                    throw new CoreDomainConflictException("Map 已有 Field Dataset，Empty-Map Predicate 拒绝 Adoption。");

                // ---- 原子提交：插入新 immutable 定义 → 切换绑定（两步写入同一事务）----
                var definition = SpatialReferenceRules.Create(candidate.CreateDefinition(plan.NowUtcMs, "pending"));
                db.SpatialReferences.Add(MapSpatialReferenceEntity(definition));
                db.SaveChanges();

                map.SpatialReferenceId = definition.SpatialReferenceId;
                map.UpdatedAtUtcMs = plan.NowUtcMs;
                db.SaveChanges();
                transaction.Commit();
                return MapMap(map);
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqliteException sqlite)
            {
                transaction.Rollback();
                throw sqlite;
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        });
    }

    private static bool ExtentEquals(MapExtent left, MapExtent right) =>
        left.MinX == right.MinX && left.MinY == right.MinY
        && left.MaxX == right.MaxX && left.MaxY == right.MaxY;

    private static bool PrecisionProfileEquals(CoordinatePrecisionProfileRecord left, CoordinatePrecisionProfileRecord right) =>
        string.Equals(left.ProfileId, right.ProfileId, StringComparison.Ordinal)
        && left.Version == right.Version
        && string.Equals(left.CoordinateUnit, right.CoordinateUnit, StringComparison.Ordinal)
        && left.AxisOrder == right.AxisOrder
        && string.Equals(left.NumericRepresentation, right.NumericRepresentation, StringComparison.Ordinal)
        && left.MaximumAbsoluteQuantizationError == right.MaximumAbsoluteQuantizationError
        && left.RoundingMode == right.RoundingMode
        && left.MinimumAuthoringTolerance == right.MinimumAuthoringTolerance
        && left.SmallestMeaningfulFeatureSize == right.SmallestMeaningfulFeatureSize;

    private static SpatialReferenceDefinitionRecord MapSpatialReference(CoreSpatialReferenceEntity entity)
    {
        if (!Enum.TryParse<SpatialReferenceKind>(entity.ReferenceKind, false, out var kind)
            || !Enum.IsDefined(kind)
            || !Enum.TryParse<SpatialAxisOrder>(entity.AxisOrder, false, out var axisOrder)
            || !Enum.IsDefined(axisOrder)
            || !Enum.TryParse<SpatialWrapBehavior>(entity.WrapBehavior, false, out var wrapBehavior)
            || !Enum.IsDefined(wrapBehavior))
            throw new CoreDomainDataException($"Spatial Reference {entity.SpatialReferenceId} contains invalid coordinate-frame values.");

        CoordinatePrecisionProfileRecord? profile = null;
        var precisionValues = new[] { entity.PrecisionProfileId, entity.PrecisionCoordinateUnit, entity.PrecisionAxisOrder,
            entity.NumericRepresentation, entity.MaximumAbsoluteQuantizationError, entity.RoundingMode,
            entity.MinimumAuthoringTolerance, entity.SmallestMeaningfulFeatureSize };
        var hasAnyPrecisionValue = precisionValues.Any(x => x is not null) || entity.PrecisionProfileVersion is not null;
        if (hasAnyPrecisionValue)
        {
            if (precisionValues.Any(x => x is null) || entity.PrecisionProfileVersion is null
                || !Enum.TryParse<SpatialAxisOrder>(entity.PrecisionAxisOrder, false, out var precisionAxisOrder)
                || !Enum.IsDefined(precisionAxisOrder)
                || !Enum.TryParse<MidpointRounding>(entity.RoundingMode, false, out var roundingMode)
                || !Enum.IsDefined(roundingMode)
                || !TryParseProfileDecimalText(entity.MaximumAbsoluteQuantizationError, out var maxError)
                || !TryParseProfileDecimalText(entity.MinimumAuthoringTolerance, out var minTolerance)
                || !TryParseProfileDecimalText(entity.SmallestMeaningfulFeatureSize, out var minFeature))
                throw new CoreDomainDataException($"Spatial Reference {entity.SpatialReferenceId} contains an incomplete or invalid precision profile.");
            profile = new CoordinatePrecisionProfileRecord
            {
                ProfileId = entity.PrecisionProfileId!, Version = entity.PrecisionProfileVersion.Value,
                CoordinateUnit = entity.PrecisionCoordinateUnit!, AxisOrder = precisionAxisOrder,
                NumericRepresentation = entity.NumericRepresentation!, MaximumAbsoluteQuantizationError = maxError,
                RoundingMode = roundingMode, MinimumAuthoringTolerance = minTolerance, SmallestMeaningfulFeatureSize = minFeature,
            };
        }

        var definition = new SpatialReferenceDefinitionRecord
        {
            ProjectId = entity.ProjectId, SpatialReferenceId = entity.SpatialReferenceId,
            DefinitionVersion = entity.DefinitionVersion, Kind = kind, CoordinateUnit = entity.CoordinateUnit,
            AxisOrder = axisOrder, Dimension = entity.Dimension, ValidDomainJson = entity.ValidDomainJson,
            WrapBehavior = wrapBehavior, VerticalReferenceId = entity.VerticalReferenceId, PrecisionProfile = profile,
            DefinitionParametersJson = entity.DefinitionParametersJson, MeasurementCapabilitiesJson = entity.MeasurementCapabilitiesJson,
            ProvenanceJson = entity.ProvenanceJson, DefinitionFingerprint = entity.DefinitionFingerprint, CreatedAtUtcMs = entity.CreatedAtUtcMs,
        };
        try { return SpatialReferenceRules.Validate(definition); }
        catch (ArgumentException ex) { throw new CoreDomainDataException($"Spatial Reference {entity.SpatialReferenceId} violates its immutable definition contract.", ex); }
    }

    /// <summary>
    /// Spatial Reference 定义的统一持久化行映射。Profile-bearing 列只有
    /// <see cref="AdoptMapSpatialReference"/> 事务（完整 r10 验证之后）与 Map 创建的
    /// profile-free 默认定义会写入；调用方必须已通过各自的入口约束。
    /// </summary>
    private static CoreSpatialReferenceEntity MapSpatialReferenceEntity(SpatialReferenceDefinitionRecord validated) =>
        new()
        {
            ProjectId = validated.ProjectId,
            SpatialReferenceId = validated.SpatialReferenceId,
            DefinitionVersion = validated.DefinitionVersion,
            ReferenceKind = validated.Kind.ToString(),
            CoordinateUnit = validated.CoordinateUnit,
            AxisOrder = validated.AxisOrder.ToString(),
            Dimension = validated.Dimension,
            ValidDomainJson = validated.ValidDomainJson,
            WrapBehavior = validated.WrapBehavior.ToString(),
            VerticalReferenceId = validated.VerticalReferenceId,
            PrecisionProfileId = validated.PrecisionProfile?.ProfileId,
            PrecisionProfileVersion = validated.PrecisionProfile?.Version,
            PrecisionCoordinateUnit = validated.PrecisionProfile?.CoordinateUnit,
            PrecisionAxisOrder = validated.PrecisionProfile?.AxisOrder.ToString(),
            NumericRepresentation = validated.PrecisionProfile?.NumericRepresentation,
            MaximumAbsoluteQuantizationError = validated.PrecisionProfile is null ? null : FormatDecimal(validated.PrecisionProfile.MaximumAbsoluteQuantizationError),
            RoundingMode = validated.PrecisionProfile?.RoundingMode.ToString(),
            MinimumAuthoringTolerance = validated.PrecisionProfile is null ? null : FormatDecimal(validated.PrecisionProfile.MinimumAuthoringTolerance),
            SmallestMeaningfulFeatureSize = validated.PrecisionProfile is null ? null : FormatDecimal(validated.PrecisionProfile.SmallestMeaningfulFeatureSize),
            DefinitionParametersJson = validated.DefinitionParametersJson,
            MeasurementCapabilitiesJson = validated.MeasurementCapabilitiesJson,
            ProvenanceJson = validated.ProvenanceJson,
            DefinitionFingerprint = validated.DefinitionFingerprint,
            CreatedAtUtcMs = validated.CreatedAtUtcMs,
        };

    /// <summary>
    /// Profile Decimal 的 invariant TEXT 持久化统一走 Domain 共享精确 formatter
    /// （DESIGN-EXTENT §8.1/§23.2：一个 canonical fixed-point 权威；不使用平台默认
    /// G29 格式）。读取侧同样统一走 Domain 共享精确解析器（FIX1）：只接受精确、
    /// 规范的 invariant fixed-point TEXT——底层为 BigInteger 精确构造，不经过
    /// <c>decimal.TryParse</c>（其对 29 位以上有效数字会静默舍入）。无法精确读取
    /// 即返回 false，由统一的数据完整性异常 fail-closed；绝不静默修正或舍入损坏字段。
    /// </summary>
    private static string FormatDecimal(decimal value) => ExactDecimalText.Format(value);

    /// <summary>
    /// SQLite Profile Decimal TEXT 的精确读取（FIX1）：TEXT 必须是规范的 invariant
    /// fixed-point 表示（无 exponent、无前导正号/零、无尾随小数零、无空白）且可被
    /// 精确表示为 System.Decimal；任何非规范或不可精确表示的形式 fail-closed。
    /// </summary>
    private static bool TryParseProfileDecimalText(string? text, out decimal value)
    {
        value = default;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        try
        {
            value = ExactDecimalText.Parse(text);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
