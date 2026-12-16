using System;

namespace WorldView.Presentation.Scene.Snapping;

/// <summary>G4 候选族。V1 只有 Point 与 Line（合同 §3；Polygon 明确排除，无枚举位）。</summary>
public enum SceneSnapCandidateKind
{
    /// <summary>正式 Point 目标的规范坐标。</summary>
    Point = 0,

    /// <summary>正式 Line 单条现存线段的最近点（含端点钳制）。</summary>
    Line = 1,
}

/// <summary>
/// 一个已通过窄相评估、处于容差内的 G4 候选（合同 §5 排序输入）。
///
/// Line 候选按「源 item + Polyline part index + segment-start vertex index」标识
/// （合同 §5 资格规则）；<see cref="SegmentParameter"/> 是闭线段投影参数 t∈[0,1]，
/// 端点行为精确保留（t=0 ⇒ 目标=A，t=1 ⇒ 目标=B，合同 §8）。
/// Point 候选：<see cref="PartIndex"/>/<see cref="SegmentIndex"/> = -1，
/// <see cref="SegmentParameter"/> = null。
/// <see cref="DistanceLogicalPixels"/> 是排序权威值：目标坐标经捕获帧变换到
/// 逻辑像素后的指针距离（binary64、非负；合同 §5.2）。
/// </summary>
public sealed record SceneSnapCandidate(
    SceneSnapCandidateKind Kind,
    SceneContentItem SourceItem,
    int PartIndex,
    int SegmentIndex,
    double? SegmentParameter,
    ScenePoint TargetMapPosition,
    double DistanceLogicalPixels)
{
    public string ItemId => SourceItem.ItemId;

    /// <summary>
    /// 精确认证载体（G4-IR-02 修复）：该候选逻辑像素距离²的精确有理数（分子/正分母）。
    /// binary64 的 <see cref="DistanceLogicalPixels"/> 仍是排序权威值（§5.2/§5.3）；
    /// 认证只用精确值证明「呈现的胜者/分类」成立与否，不替代排序。
    /// </summary>
    internal SnapDyadicRatio CertifiedSquaredDistance { get; init; }
}
