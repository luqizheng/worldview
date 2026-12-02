using System;
using System.Collections.Generic;
using WorldView.Domain.Objects;
using WorldView.Domain.Persistence;

namespace WorldView.Domain.Maps;

/// <summary>
/// Profile Adoption 的调用方请求（Ownership V1 §7 / DESIGN-EXTENT §23）。调用者只能提供
/// 目标身份、作者输入 s（Smallest Meaningful Feature Size）与调用时间事实；
/// t、Q、p*、Precision Profile、Provenance JSON、最终候选 Spatial Reference 与任何
/// 可覆盖验证结果的字段都不是调用方输入，全部由 Domain 权威逻辑推导。
/// </summary>
public sealed record MapSpatialReferenceAdoptionRequest
{
    public required Guid ProjectId { get; init; }

    public required Guid MapId { get; init; }

    /// <summary>作者输入 s；必须为正 System.Decimal（无默认值、不得由 Extent 推导）。</summary>
    public required decimal SmallestMeaningfulFeatureSize { get; init; }

    /// <summary>调用时间事实（ms；由调用方提供，与既有服务约定一致）。</summary>
    public required long NowUtcMs { get; init; }
}

/// <summary>
/// 唯一 Adoption 持久化操作的不可变计划。除作者输入 s 与调用时间外，其余字段都是
/// Domain 服务从持久化事实读取并经 <see cref="ProfileAdoptionValidator"/> 推导的
/// 预期事实，供提交事务逐项重读比对（stale plan 拒绝；DESIGN-EXTENT §23.1/§24）。
/// </summary>
public sealed record SpatialReferenceAdoptionPlan
{
    public required Guid ProjectId { get; init; }

    public required Guid MapId { get; init; }

    /// <summary>预期当前绑定 Spatial Reference ID（事务内重读比对；已变化即 stale 拒绝）。</summary>
    public required string ExpectedCurrentSpatialReferenceId { get; init; }

    /// <summary>预期活动 Initial State revision 身份（事务内重读比对）。</summary>
    public required Guid ExpectedActiveRevisionId { get; init; }

    /// <summary>预期 cursor version（事务内重读比对）。</summary>
    public required long ExpectedCursorVersion { get; init; }

    /// <summary>活动 Extent 的四条精确边界（事务内逐边精确重读比对）。</summary>
    public required MapExtent Extent { get; init; }

    /// <summary>作者输入 s（原样进入事务重验证；派生值不在计划中出现）。</summary>
    public required decimal SmallestMeaningfulFeatureSize { get; init; }

    /// <summary>
    /// Validator 权威推导的候选（identity/version/Profile/Provenance/frame source）。
    /// 提交事务用事务重读事实重跑同一 validator，与本候选逐项比对后才允许写入。
    /// </summary>
    public required ProfileAdoptionCandidate Candidate { get; init; }

    public required long NowUtcMs { get; init; }
}

/// <summary>
/// Profile Adoption 的拒绝（fail-closed）表现为领域冲突异常：消息内嵌类型化
/// <see cref="ProfileAdoptionRejection"/> 代码与细节，可直接断言；CoreDomainConflictException
/// 是 sealed 权威类型。任何拒绝都不产生定义、不改变绑定、不触碰既有指纹。
/// </summary>
public static class ProfileAdoptionRejections
{
    /// <summary>把 validator 的类型化拒绝转为领域冲突异常（保留拒绝代码与细节文本）。</summary>
    public static CoreDomainConflictException ToConflict(ProfileAdoptionResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.Rejection is null)
            throw new ArgumentException("Result is not a rejection.", nameof(result));
        return new CoreDomainConflictException(
            $"Profile Adoption rejected ({result.Rejection.Value}): {result.RejectionDetail ?? string.Empty}");
    }
}

/// <summary>
/// Establishes a Map's initial immutable Spatial Reference binding and — Ownership V1 §7/§10 —
/// the single Profile Adoption entry point. <see cref="MapSpatialReferenceService.BindInitial"/>
/// is strictly the NULL-binding-only initial-configuration path for deliberately unconfigured
/// Maps; every change to an existing binding goes through <see cref="MapSpatialReferenceService.AdoptDefinition"/>,
/// which is the only production path that may install a coordinate precision profile.
/// </summary>
public static class MapSpatialReferenceService
{
    /// <summary>
    /// Establish the initial binding of a deliberately unbound Map. Ownership V1 §10.2:
    /// NULL-binding-only and profile-free-only — an already-bound Map is rejected even when the
    /// requested ID equals its current ID, and a profile-bearing candidate is rejected because
    /// initial configuration establishes a coordinate frame only (§11/§24).
    /// </summary>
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

        if (definition.PrecisionProfile is not null)
            throw new CoreDomainConflictException(
                "BindInitial 只接受 profile-free 定义；初始绑定只建立坐标框架，Precision Profile 只能通过 Profile Adoption 安装（Ownership V1 §10.2/§11）。");

        return database.BindMapSpatialReference(projectId, mapId, definition.SpatialReferenceId, nowUtcMs);
    }

    /// <summary>
    /// 唯一的 Profile Adoption 生产入口（r10）：读取 Map 当前绑定与活动 Initial State 状态，
    /// 以 <see cref="ProfileAdoptionValidator"/> 早期验证并构造不可变 Adoption Plan，
    /// 再经持久化端口唯一 Adoption 事务原子提交。作者输入只有 s；派生值全部由 Domain 推导。
    /// 任何拒绝（fail-closed）不产生定义、不改变绑定、不触碰既有指纹。
    /// </summary>
    public static MapRecord AdoptDefinition(ICoreDomainDatabase database, MapSpatialReferenceAdoptionRequest request)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(request);
        if (request.NowUtcMs < 0)
            throw new ArgumentOutOfRangeException(nameof(request), "NowUtcMs must be non-negative.");

        var map = database.FindMap(request.ProjectId, request.MapId)
            ?? throw new CoreDomainConflictException(
                $"Map {request.MapId:D} 不存在或不属于 Project {request.ProjectId:D}；Profile Adoption 需要已绑定的目标 Map。");

        // Adoption 变更既有绑定（Built-in Default → V1 → V2 …）。未绑定 Map 的初始配置
        // 属于 BindInitial；这里显式拒绝 NULL 绑定，保持两条路径的唯一职责。
        var currentId = map.SpatialReferenceId
            ?? throw new CoreDomainConflictException(
                $"Map {request.MapId:D} 尚未绑定 Spatial Reference；初始配置必须走 BindInitial，Profile Adoption 仅适用于已绑定 Map。");

        var current = SpatialReferenceService.FindDefinition(database, request.ProjectId, currentId)
            ?? throw new CoreDomainDataException(
                $"Map {request.MapId:D} 绑定的 Spatial Reference '{currentId}' 定义缺失（数据损坏，fail-closed）。");

        // 活动 Initial State 状态读取自带 fail-closed 指纹/link 重验；
        // 未声明 Extent 的 Map 由 validator 以 MissingExtent 拒绝。
        var state = MapInitialStateService.ReadActiveState(database, request.ProjectId, request.MapId);

        var facts = new ProfileAdoptionFacts
        {
            MapId = request.MapId,
            CurrentDefinition = current,
            ActiveRevisionId = state.Cursor.ActiveRevisionId,
            CursorVersion = state.Cursor.CursorVersion,
            // validator 以 MissingExtent 拒绝未声明 Extent 的 Map；读侧不可能为 null。
            Extent = state.Snapshot.Extent!,
            S = request.SmallestMeaningfulFeatureSize,
        };
        var result = ProfileAdoptionValidator.Validate(facts);
        if (!result.Accepted)
            throw ProfileAdoptionRejections.ToConflict(result);

        var candidate = result.Candidate!;
        var plan = new SpatialReferenceAdoptionPlan
        {
            ProjectId = request.ProjectId,
            MapId = request.MapId,
            ExpectedCurrentSpatialReferenceId = currentId,
            ExpectedActiveRevisionId = state.Cursor.ActiveRevisionId,
            ExpectedCursorVersion = state.Cursor.CursorVersion,
            Extent = state.Snapshot.Extent!,
            SmallestMeaningfulFeatureSize = request.SmallestMeaningfulFeatureSize,
            Candidate = candidate,
            NowUtcMs = request.NowUtcMs,
        };

        return database.AdoptMapSpatialReference(plan);
    }
}
