using System;
using System.Globalization;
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

                db.SpatialReferences.Add(CreateSpatialReferenceEntity(validated));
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

    /// <inheritdoc cref="ICoreDomainDatabase.AdoptMapSpatialReference" />
    public MapRecord AdoptMapSpatialReference(SpatialReferenceAdoptionPlan plan)
    {
        var candidate = SpatialReferenceRules.Validate(plan.CandidateDefinition);
        return _ef.Execute(db =>
        {
            using var transaction = db.Database.BeginTransaction();
            try
            {
                // 1-2. 事务内重读目标 Map 与当前 Binding（WP 任务书 §5.2 步骤顺序）。
                var map = db.Maps.SingleOrDefault(x => x.ProjectId == plan.ProjectId && x.MapId == plan.MapId)
                    ?? throw new CoreDomainConflictException("Map 不存在或不属于当前 Project。");
                if (candidate.ProjectId != plan.ProjectId)
                    throw new CoreDomainConflictException("候选 Spatial Reference 与目标 Map 不属于同一 Project。");
                if (string.IsNullOrEmpty(map.SpatialReferenceId))
                    throw new CoreDomainConflictException(
                        "Map 尚未绑定 Spatial Reference；初始配置必须走 BindMapSpatialReference，不是采用/重采用。");
                if (db.SpatialReferences.Any(x => x.ProjectId == plan.ProjectId
                    && x.SpatialReferenceId == candidate.SpatialReferenceId))
                    throw new CoreDomainConflictException("Spatial Reference identity 已存在且不可覆盖。");

                // 3. 坐标框架等价：候选只允许改变 Profile 及其派生证据（身份/版本/Provenance/时间）。
                var currentEntity = db.SpatialReferences.SingleOrDefault(x =>
                    x.ProjectId == plan.ProjectId && x.SpatialReferenceId == map.SpatialReferenceId)
                    ?? throw new CoreDomainDataException("Map 当前绑定的 Spatial Reference 定义缺失。");
                var current = SpatialReferenceRules.Validate(MapSpatialReference(currentEntity));
                SpatialReferenceRules.ValidateCoordinateFrameEquivalence(current, candidate);

                // 4. 坐标承载内容检查（与所有权契约 §7 / EXTENT 契约 §20.3 规则 1 同一谓词）：
                //    Map Object 注册行 ∪ 任何 revision 成员引用几何 Asset（持久化证据为
                //    revision asset 行；已 Undo 的旧 revision 行永久保留，仍阻止采用）∪ Field Dataset。
                var hasCoordinateBearingContent =
                    db.MapObjectRefs.Any(x => x.project_id == plan.ProjectId && x.map_id == plan.MapId)
                    || db.MapInitialStateRevisionAssets.Any(x => x.project_id == plan.ProjectId && x.map_id == plan.MapId)
                    || db.FieldDatasets.Any(x => x.ProjectId == plan.ProjectId && x.MapId == plan.MapId);
                if (hasCoordinateBearingContent)
                    throw new CoreDomainConflictException(
                        "Map 已有坐标承载内容（Map Object、引用几何 Asset 的 Initial State 成员或 Field Dataset）；"
                        + "更换 Spatial Reference 必须经过坐标转换流程，空 Map 重采用不适用。");

                // 5-6. 同一事务：先插候选定义行（FK 依赖），再更新绑定；任一失败整体回滚，
                //      不产生孤儿 Definition，原 Binding 不变。
                db.SpatialReferences.Add(CreateSpatialReferenceEntity(candidate));
                db.SaveChanges();
                map.SpatialReferenceId = candidate.SpatialReferenceId;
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

    private static CoreSpatialReferenceEntity CreateSpatialReferenceEntity(SpatialReferenceDefinitionRecord validated) =>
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

    public MapRecord BindMapSpatialReference(Guid projectId, Guid mapId, string spatialReferenceId, long nowUtcMs) =>
        _ef.Execute(db =>
        {
            using var transaction = db.Database.BeginTransaction();
            try
            {
                var map = db.Maps.SingleOrDefault(x => x.ProjectId == projectId && x.MapId == mapId)
                    ?? throw new CoreDomainConflictException("Map 不存在或不属于当前 Project。");
                if (!db.SpatialReferences.Any(x => x.ProjectId == projectId && x.SpatialReferenceId == spatialReferenceId))
                    throw new CoreDomainConflictException("Spatial Reference 不存在或不属于当前 Project。");

                if (map.SpatialReferenceId is not null)
                {
                    if (string.Equals(map.SpatialReferenceId, spatialReferenceId, StringComparison.Ordinal))
                    {
                        transaction.Commit();
                        return MapMap(map);
                    }

                    var currentEntity = db.SpatialReferences.SingleOrDefault(x =>
                        x.ProjectId == projectId && x.SpatialReferenceId == map.SpatialReferenceId)
                        ?? throw new CoreDomainDataException("Map 当前绑定的 Spatial Reference 定义缺失。");
                    _ = SpatialReferenceRules.ValidateDefaultLocalCartesian(MapSpatialReference(currentEntity), mapId);

                    var hasMapContent = db.MapObjectRefs.Any(x => x.project_id == projectId && x.map_id == mapId)
                        || db.MapInitialStateRevisionMembers.Any(x => x.project_id == projectId && x.map_id == mapId)
                        || db.FieldDatasets.Any(x => x.ProjectId == projectId && x.MapId == mapId);
                    if (hasMapContent)
                        throw new CoreDomainConflictException(
                            "Map 已有对象、Initial State 成员或 Field Dataset；更换 Spatial Reference 必须经过坐标转换流程。");
                }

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
                || !decimal.TryParse(entity.MaximumAbsoluteQuantizationError, NumberStyles.Float, CultureInfo.InvariantCulture, out var maxError)
                || !decimal.TryParse(entity.MinimumAuthoringTolerance, NumberStyles.Float, CultureInfo.InvariantCulture, out var minTolerance)
                || !decimal.TryParse(entity.SmallestMeaningfulFeatureSize, NumberStyles.Float, CultureInfo.InvariantCulture, out var minFeature))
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

    private static string FormatDecimal(decimal value) => value.ToString("G29", CultureInfo.InvariantCulture);
}
