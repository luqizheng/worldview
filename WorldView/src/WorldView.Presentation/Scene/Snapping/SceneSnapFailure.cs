using System;

namespace WorldView.Presentation.Scene.Snapping;

/// <summary>
/// 候选级失败类别（诊断；进入 Indeterminate 结果携带的失败集合）。
/// 任何进入窄相评估的候选都已通过完备性检查——即其「容差外」从未被证明，
/// 因此这里的失败意味着「无法安全判定该候选在容差内还是外」，整条查询必须
/// 返回 Indeterminate（合同 §4 状态语义 + §8：绝不伪造坐标或静默降级为 NoCandidate）。
/// </summary>
public enum SceneSnapFailureCategory
{
    /// <summary>目标坐标的 map→logical 投影溢出到非有限值，且无法以 map 空间界证明排除。</summary>
    UnrepresentableProjection,

    /// <summary>线段投影参数或目标坐标无法以有限 binary64 值安全建立。</summary>
    UnrepresentableSegmentParameter,

    /// <summary>
    /// 精确认证与 binary64 呈现结果相矛盾（胜者排序或容差分类）——合同 §9「高精度
    /// oracle 排序分歧 ⇒ Indeterminate」；正确胜者/分类不可证明（G4-IR-02 修复）。
    /// </summary>
    NumericUncertainty,
}

/// <summary>一个候选的失败诊断（ItemId 命名第一个不可判定的来源项）。</summary>
public sealed record SceneSnapCandidateFailure(string ItemId, SceneSnapFailureCategory Category, string Message);
