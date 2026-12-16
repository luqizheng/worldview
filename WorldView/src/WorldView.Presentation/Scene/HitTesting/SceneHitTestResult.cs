using System;
using System.Collections.Generic;
using WorldView.Presentation.Identity;

namespace WorldView.Presentation.Scene.HitTesting;

/// <summary>
/// Presentation 自有的屏幕位置值（V0.1 §4.3 注记的推荐形状；机械命名决策记录于实现报告）。
/// Desktop 内部 <c>ViewportLogicalPixel</c> 不被拓宽进 Presentation——本值由 Desktop 编排层
/// 用指针逻辑像素构造，语义等同（视口相对 DIP）。
/// </summary>
public readonly record struct SceneHitScreenPosition(double X, double Y);

/// <summary>候选级诊断（V0.3 §4.3：候选身份 + 失败类别；Indeterminate 时保留用于排障）。</summary>
public sealed record SceneHitCandidateFailure(
    string ItemId,
    SceneHitCandidateFailureCategory Category,
    string Detail);

/// <summary>
/// 查询级结果信封（V0.1 §4.3 字段集不变；V0.3 §4.3 追加候选级诊断集合）。
/// 携带被评估的完整帧身份；消费前必须对照当前状态校验身份三元组
/// （精确 Snapshot 引用 + ContentIdentity + ViewportGeneration，V0.1 §4.4 规则 1）。
/// </summary>
public sealed record SceneHitTestResult(
    SceneHitTestStatus Status,
    SceneHitIndeterminateReason? IndeterminateReason,
    IReadOnlyList<SceneHitCandidateFailure> Failures,
    SceneSnapshot? Snapshot,
    SceneContentIdentity ContentIdentity,
    long ViewportGeneration,
    SceneHitScreenPosition QueryScreenPosition,
    ScenePoint? QueryWorldPosition,
    double? ToleranceMapUnits,
    double ToleranceLogicalPixels,
    double Zoom,
    IReadOnlyList<SceneHitCandidate> Candidates)
{
    /// <summary>
    /// Indeterminate 结果工厂。身份回声取尽力而为策略：世界坐标与容差换算仅在成功执行时
    /// 回显（否则 null——绝不伪造占位值）；快照引用与身份三元组在帧可识别时照常回显，
    /// 供消费者把陈旧结果拒绝在身份检查上（D-3 §5）。
    /// </summary>
    public static SceneHitTestResult Indeterminate(
        SceneSnapshot? snapshot,
        SceneContentIdentity contentIdentity,
        long viewportGeneration,
        SceneHitScreenPosition queryScreenPosition,
        ScenePoint? queryWorldPosition,
        double? toleranceMapUnits,
        double toleranceLogicalPixels,
        double zoom,
        SceneHitIndeterminateReason reason,
        IReadOnlyList<SceneHitCandidateFailure> failures)
    {
        ArgumentNullException.ThrowIfNull(failures);
        return new SceneHitTestResult(
            SceneHitTestStatus.Indeterminate,
            reason,
            failures,
            snapshot,
            contentIdentity,
            viewportGeneration,
            queryScreenPosition,
            queryWorldPosition,
            toleranceMapUnits,
            toleranceLogicalPixels,
            zoom,
            Array.Empty<SceneHitCandidate>());
    }
}
