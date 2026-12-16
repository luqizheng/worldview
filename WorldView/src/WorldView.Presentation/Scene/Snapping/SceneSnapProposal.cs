using System;
using System.Globalization;
using WorldView.Presentation.Identity;

namespace WorldView.Presentation.Scene.Snapping;

/// <summary>
/// G4 单一胜出 snap proposal（合同 §4）。
///
/// 只服务当前交互的临时建议（advisory）——不是 Domain 身份、不是持久化标识符、
/// 不授予任何提交权限（合同 §1/§7）。可消费性由消费方对照全部捕获身份字段
/// 校验（§7）：快照引用、ContentIdentity、ViewportGeneration、policy version、
/// 活动交互 token；任何不匹配即失效，消费方必须对新鲜帧重查。
///
/// <see cref="Identity"/> 是交互作用域的确定性身份（G4-REV-03 规范编码）：
/// policy version | SCID | viewport generation | ItemId | snap kind | 规范目标
/// 坐标/线段参数。坐标与 t 以 binary64 位型编码，负零规范为正零。
/// </summary>
public sealed record SceneSnapProposal
{
    public string Identity { get; }
    public SceneSnapCandidateKind Kind { get; }
    public string ItemId { get; }

    /// <summary>源对象/几何组件身份（合同 §4「source item/object/component identity」）。</summary>
    public SceneItemSource Source { get; }

    /// <summary>Polyline part index（Point 恒为 -1）。</summary>
    public int PartIndex { get; }

    /// <summary>segment-start vertex index（Point 恒为 -1）。</summary>
    public int SegmentIndex { get; }

    /// <summary>闭线段投影参数 t（Point 为 null；合同 §4）。</summary>
    public double? SegmentParameter { get; }

    /// <summary>提议的 map 坐标（Point=规范坐标；Line=A+t(B−A)，端点行为精确保留）。</summary>
    public ScenePoint TargetMapPosition { get; }

    /// <summary>指针到目标的逻辑像素距离（binary64 排序权威值）。</summary>
    public double DistanceLogicalPixels { get; }

    /// <summary>评估时的配置容差（逻辑像素）。</summary>
    public double ToleranceLogicalPixels { get; }

    /// <summary>精确源快照引用（新鲜度校验三元组之一；§7）。</summary>
    public SceneSnapshot Snapshot { get; }

    public SceneContentIdentity ContentIdentity { get; }

    public long ViewportGeneration { get; }

    public string PolicyVersion { get; }

    private SceneSnapProposal(
        string identity,
        SceneSnapCandidateKind kind,
        SceneContentItem sourceItem,
        int partIndex,
        int segmentIndex,
        double? segmentParameter,
        ScenePoint targetMapPosition,
        double distanceLogicalPixels,
        double toleranceLogicalPixels,
        SceneSnapshot snapshot,
        long viewportGeneration,
        string policyVersion)
    {
        Identity = identity;
        Kind = kind;
        ItemId = sourceItem.ItemId;
        Source = sourceItem.Source;
        PartIndex = partIndex;
        SegmentIndex = segmentIndex;
        SegmentParameter = segmentParameter;
        TargetMapPosition = targetMapPosition;
        DistanceLogicalPixels = distanceLogicalPixels;
        ToleranceLogicalPixels = toleranceLogicalPixels;
        Snapshot = snapshot;
        ContentIdentity = snapshot.ContentIdentity;
        ViewportGeneration = viewportGeneration;
        PolicyVersion = policyVersion;
    }

    /// <summary>从胜出候选组装 proposal（含规范身份编码）。</summary>
    public static SceneSnapProposal FromCandidate(
        SceneSnapCandidate candidate,
        double toleranceLogicalPixels,
        SceneSnapshot snapshot,
        long viewportGeneration,
        string policyVersion)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        var isLine = candidate.Kind == SceneSnapCandidateKind.Line;
        var identity = BuildIdentity(
            policyVersion,
            snapshot.ContentIdentity,
            viewportGeneration,
            candidate.ItemId,
            candidate.Kind,
            candidate.PartIndex,
            candidate.SegmentIndex,
            isLine ? candidate.SegmentParameter : null,
            candidate.TargetMapPosition);
        return new SceneSnapProposal(
            identity,
            candidate.Kind,
            candidate.SourceItem,
            candidate.PartIndex,
            candidate.SegmentIndex,
            isLine ? candidate.SegmentParameter : null,
            candidate.TargetMapPosition,
            candidate.DistanceLogicalPixels,
            toleranceLogicalPixels,
            snapshot,
            viewportGeneration,
            policyVersion);
    }

    /// <summary>
    /// 规范身份编码（G4-REV-03）。派生字段与顺序固定：policy version、SCID、
    /// generation、ItemId、kind、（Line：part/seg 索引）、规范目标坐标、（Line：t）。
    /// 负零在编码前规范为正零；坐标以 binary64 位型的 16 位大写十六进制编码——
    /// 相同输入永远产生相同字符串，任何位差异（含 ±0）都产生不同字符串。
    /// </summary>
    public static string BuildIdentity(
        string policyVersion,
        SceneContentIdentity contentIdentity,
        long viewportGeneration,
        string itemId,
        SceneSnapCandidateKind kind,
        int partIndex,
        int segmentIndex,
        double? segmentParameter,
        ScenePoint target)
    {
        var isLine = kind == SceneSnapCandidateKind.Line;
        // 数字字段（long/int/位型十六进制）的默认格式均为纯数字，与区域设置无关；
        // SCID/ItemId/版本为显式字符串。编码因此逐字节确定。
        return $"{policyVersion}|{contentIdentity}|g{viewportGeneration}|{itemId}|{(isLine ? "line" : "point")}"
            + (isLine ? $"|part:{partIndex}|seg:{segmentIndex}" : string.Empty)
            + $"|x:{EncodeScalar(target.X)}|y:{EncodeScalar(target.Y)}"
            + (isLine && segmentParameter.HasValue ? $"|t:{EncodeScalar(segmentParameter.Value)}" : string.Empty);
    }

    /// <summary>binary64 位型十六进制编码；±0 规范为 +0（G4-REV-03 负零规范）。</summary>
    private static string EncodeScalar(double value)
    {
        var normalized = value == 0 ? 0.0 : value;
        return BitConverter.DoubleToUInt64Bits(normalized).ToString("X16", CultureInfo.InvariantCulture);
    }
}
