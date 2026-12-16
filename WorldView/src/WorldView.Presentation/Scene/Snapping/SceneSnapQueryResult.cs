using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using WorldView.Presentation.Identity;

namespace WorldView.Presentation.Scene.Snapping;

/// <summary>查询结果状态（合同 §4；InvalidRequest 以 API 契约异常表达，不作为状态值）。</summary>
public enum SceneSnapStatus
{
    /// <summary>恰好返回一个有效 proposal。</summary>
    Proposed = 0,

    /// <summary>评估成功完成且无合格目标落在容差内（仅在全部合格候选成功评估后合法）。</summary>
    NoCandidate = 1,

    /// <summary>至少一个相关候选/查询条件无法证明正确的胜者——绝不伪造坐标或降级为 NoCandidate。</summary>
    Indeterminate = 2,
}

/// <summary>Indeterminate 原因（诊断枚举；声明顺序即文档序）。</summary>
public enum SceneSnapIndeterminateReason
{
    /// <summary>帧字段非法（宽/高/zoom 非有限或非正；demo 帧）——渲染器守卫语义镜像。</summary>
    InvalidFrameFields = 0,

    /// <summary>指针 map 换算失败（非有限相机或逆变换溢出到非有限）。</summary>
    FrameTransformFailure = 1,

    /// <summary>候选评估失败且无法证明该候选在容差外——正确胜者不可证明。</summary>
    CandidateEvaluationFailure = 2,

    /// <summary>
    /// 精确认证与 binary64 呈现结果矛盾（胜者排序或容差分类不可证明，G4-IR-02 修复；
    /// 合同 §8「不可证明的候选排序」与 §9「oracle 排序分歧」⇒ Indeterminate）。
    /// </summary>
    NumericalDisagreement = 3,
}

/// <summary>视口相对逻辑像素指针位置（Presentation 侧值类型；不引入 Desktop 类型）。</summary>
public readonly record struct SceneSnapLogicalPointer(double X, double Y);

/// <summary>
/// G4 查询结果信封。Proposed 时 <see cref="Proposal"/> 恰好一个；NoCandidate 无 proposal
/// 但身份回声完整；Indeterminate 携带原因与失败诊断。所有状态都回声捕获帧身份
/// （快照引用、ContentIdentity、ViewportGeneration、policy version、启用的 kinds、
/// 容差、zoom）供消费方做 §7 新鲜度校验；换算失败时指针 map 位置为 null——
/// 绝不携带伪造占位坐标。
/// </summary>
public sealed record SceneSnapQueryResult
{
    public SceneSnapStatus Status { get; }

    public SceneSnapProposal? Proposal { get; }

    /// <summary>精确捕获快照引用（新鲜度三元组之一；§7）。</summary>
    public SceneSnapshot? Snapshot { get; }

    public SceneContentIdentity ContentIdentity { get; }

    public long ViewportGeneration { get; }

    public string PolicyVersion { get; }

    public SceneSnapKinds EnabledKinds { get; }

    public SceneSnapLogicalPointer PointerLogical { get; }

    /// <summary>指针的 map 位置（同一捕获帧换算；无法换算时为 null）。</summary>
    public ScenePoint? PointerMapPosition { get; }

    public double ToleranceLogicalPixels { get; }

    public double Zoom { get; }

    public SceneSnapIndeterminateReason? IndeterminateReason { get; }

    public IReadOnlyList<SceneSnapCandidateFailure> Failures { get; }

    private SceneSnapQueryResult(
        SceneSnapStatus status,
        SceneSnapProposal? proposal,
        SceneSnapshot? snapshot,
        long viewportGeneration,
        string policyVersion,
        SceneSnapKinds enabledKinds,
        SceneSnapLogicalPointer pointerLogical,
        ScenePoint? pointerMapPosition,
        double toleranceLogicalPixels,
        double zoom,
        SceneSnapIndeterminateReason? indeterminateReason,
        IReadOnlyList<SceneSnapCandidateFailure> failures)
    {
        Status = status;
        Proposal = proposal;
        Snapshot = snapshot;
        ContentIdentity = snapshot?.ContentIdentity ?? default;
        ViewportGeneration = viewportGeneration;
        PolicyVersion = policyVersion;
        EnabledKinds = enabledKinds;
        PointerLogical = pointerLogical;
        PointerMapPosition = pointerMapPosition;
        ToleranceLogicalPixels = toleranceLogicalPixels;
        Zoom = zoom;
        IndeterminateReason = indeterminateReason;
        Failures = failures;
    }

    public static SceneSnapQueryResult Proposed(
        SceneSnapProposal proposal,
        SceneSnapshot snapshot,
        long viewportGeneration,
        string policyVersion,
        SceneSnapKinds enabledKinds,
        SceneSnapLogicalPointer pointerLogical,
        ScenePoint pointerMapPosition,
        double toleranceLogicalPixels,
        double zoom)
        => new(
            SceneSnapStatus.Proposed,
            proposal ?? throw new ArgumentNullException(nameof(proposal)),
            snapshot ?? throw new ArgumentNullException(nameof(snapshot)),
            viewportGeneration, policyVersion, enabledKinds, pointerLogical, pointerMapPosition,
            toleranceLogicalPixels, zoom, null, ImmutableArray<SceneSnapCandidateFailure>.Empty);

    public static SceneSnapQueryResult NoCandidate(
        SceneSnapshot? snapshot,
        long viewportGeneration,
        string policyVersion,
        SceneSnapKinds enabledKinds,
        SceneSnapLogicalPointer pointerLogical,
        ScenePoint? pointerMapPosition,
        double toleranceLogicalPixels,
        double zoom)
        => new(
            SceneSnapStatus.NoCandidate,
            null,
            snapshot,
            viewportGeneration, policyVersion, enabledKinds, pointerLogical, pointerMapPosition,
            toleranceLogicalPixels, zoom, null, ImmutableArray<SceneSnapCandidateFailure>.Empty);

    public static SceneSnapQueryResult Indeterminate(
        SceneSnapshot? snapshot,
        long viewportGeneration,
        string policyVersion,
        SceneSnapKinds enabledKinds,
        SceneSnapLogicalPointer pointerLogical,
        ScenePoint? pointerMapPosition,
        double toleranceLogicalPixels,
        double zoom,
        SceneSnapIndeterminateReason reason,
        IReadOnlyList<SceneSnapCandidateFailure> failures)
    {
        ArgumentNullException.ThrowIfNull(failures);
        return new SceneSnapQueryResult(
            SceneSnapStatus.Indeterminate,
            null,
            snapshot,
            viewportGeneration, policyVersion, enabledKinds, pointerLogical, pointerMapPosition,
            toleranceLogicalPixels, zoom, reason, failures);
    }
}
