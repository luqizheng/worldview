using System;
using WorldView.Domain.Persistence;

namespace WorldView.Domain.Maps;

/// <summary>Registers immutable project-scoped Spatial Reference definitions.</summary>
public static class SpatialReferenceService
{
    public static SpatialReferenceDefinitionRecord RegisterDefinition(
        ICoreDomainDatabase database,
        SpatialReferenceDefinitionRecord candidate)
    {
        ArgumentNullException.ThrowIfNull(database);
        var definition = SpatialReferenceRules.Create(candidate);
        if (database.FindProject(definition.ProjectId) is null)
            throw new CoreDomainConflictException(
                $"Project {definition.ProjectId:D} does not exist; Spatial Reference cannot be registered.");

        database.InsertSpatialReferenceDefinition(definition);
        return definition;
    }

    public static SpatialReferenceDefinitionRecord? FindDefinition(
        ICoreDomainDatabase database,
        Guid projectId,
        string spatialReferenceId)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentException.ThrowIfNullOrWhiteSpace(spatialReferenceId);
        var definition = database.FindSpatialReferenceDefinition(projectId, spatialReferenceId);
        return definition is null ? null : SpatialReferenceRules.Validate(definition);
    }
}

/// <summary>
/// 空 Map Spatial Reference 采用/重采用计划（WP-DESIGN-EXTENT-R1 P1-1 方案 B）：
/// 候选定义（Domain 规范化并计算指纹后传入）与目标 Map。持久化层必须在同一事务内
/// 插入候选 Definition 并更新 Map Binding——不提供"先独立插入 Definition、再单独
/// 更新 Binding"的分离路径，也不提供无条件 Rebind。
/// </summary>
public sealed record SpatialReferenceAdoptionPlan
{
    public required Guid ProjectId { get; init; }

    public required Guid MapId { get; init; }

    /// <summary>新的 immutable Map-specific Definition（身份不得与既有定义重复；坐标框架必须与当前绑定等价）。</summary>
    public required SpatialReferenceDefinitionRecord CandidateDefinition { get; init; }

    public required long NowUtcMs { get; init; }
}

/// <summary>
/// Map Spatial Reference 绑定与采用的 Domain 服务。
/// <see cref="BindInitial"/>：初始配置路径（FOUNDATION-01A）——把已注册定义绑定到尚未
/// 绑定或仍绑定内置默认帧的 Map；它不是 Profile 采用路径，不能替换已携带 Profile 的绑定。
/// <see cref="AdoptDefinition"/>：空 Map 采用/重采用的唯一路径——同一事务内创建新的
/// immutable Map-specific Definition 并更新绑定，要求坐标框架逐项等价且 Map 无坐标承载
/// 内容；有坐标承载内容后任何直接替换都被拒绝，变更必须走独立设计的坐标转换流程。
/// </summary>
public static class MapSpatialReferenceService
{
    public static MapRecord BindInitial(
        ICoreDomainDatabase database,
        Guid projectId,
        Guid mapId,
        string spatialReferenceId,
        long nowUtcMs)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentException.ThrowIfNullOrWhiteSpace(spatialReferenceId);
        if (nowUtcMs < 0)
            throw new ArgumentOutOfRangeException(nameof(nowUtcMs));

        var definition = SpatialReferenceService.FindDefinition(database, projectId, spatialReferenceId)
            ?? throw new CoreDomainConflictException(
                $"Spatial Reference '{spatialReferenceId}' does not exist in Project {projectId:D}.");

        return database.BindMapSpatialReference(projectId, mapId, definition.SpatialReferenceId, nowUtcMs);
    }

    /// <summary>
    /// 空 Map 的 Profile 采用/重采用：规范化候选定义（计算 immutable 指纹）后经持久化层
    /// 在同一事务内完成 Definition 创建与 Binding 更新。旧 Definition 原样保留、不可修改；
    /// 候选坐标框架与当前绑定不等价、或 Map 已有坐标承载内容时整体拒绝（fail-closed）。
    /// </summary>
    public static MapRecord AdoptDefinition(
        ICoreDomainDatabase database,
        Guid projectId,
        Guid mapId,
        SpatialReferenceDefinitionRecord candidateDefinition,
        long nowUtcMs)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(candidateDefinition);
        if (nowUtcMs < 0)
            throw new ArgumentOutOfRangeException(nameof(nowUtcMs));

        var candidate = SpatialReferenceRules.Create(candidateDefinition);
        if (candidate.ProjectId != projectId)
            throw new CoreDomainConflictException(
                $"Candidate Spatial Reference '{candidate.SpatialReferenceId}' belongs to Project "
                + $"{candidate.ProjectId:D}, not the adopting Map's Project {projectId:D}.");

        return database.AdoptMapSpatialReference(new SpatialReferenceAdoptionPlan
        {
            ProjectId = projectId,
            MapId = mapId,
            CandidateDefinition = candidate,
            NowUtcMs = nowUtcMs,
        });
    }
}
