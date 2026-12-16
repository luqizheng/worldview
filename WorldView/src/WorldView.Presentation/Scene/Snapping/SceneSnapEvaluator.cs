using System;
using System.Collections.Generic;

namespace WorldView.Presentation.Scene.Snapping;

/// <summary>单项评估产物：容差内候选 + 可选的不可判定失败（互斥语义见 <see cref="Failure"/>）。</summary>
public sealed record SceneItemSnapEvaluation(
    IReadOnlyList<SceneSnapCandidate> WithinTolerance,
    SceneSnapCandidateFailure? Failure)
{
    public bool IsIndecidable => Failure is not null;
}

/// <summary>
/// G4 窄相评估与确定性排序（合同 §3/§5）。
///
/// 资格规则（V1 冻结）：仅正式 Point 与 Line；Polygon 顶点/边界永不产生候选，
/// 也绝不拆解为合成 Point/Line（合同 §10 绑定产品决定）。评估只消费捕获帧标量
/// 与指针位置；距离按「目标坐标 → 捕获帧变换 → 逻辑像素」计算（§5.1–5.2），
/// binary64 普通数值序、无 epsilon（§5.3）。G3 的 6 DIP 命中容差、绘制足迹语义
/// 与排序完全不参与本评估器。
///
/// 排序为严格全序（§5.3–5.5）：binary64 距离升序 → 精确相等时 Point 先于 Line →
/// 稳定源身份 ItemId ordinal 升序 → part index 升序 → segment-start vertex index
/// 升序。候选枚举/索引/哈希顺序绝不影响结果。
/// </summary>
public static class SceneSnapEvaluator
{
    /// <summary>
    /// 对单个场景项做窄相评估。<paramref name="pointerMap"/> 必须来自同一捕获帧的
    /// 指针换算；<paramref name="toleranceLogicalPixels"/> 必须已验证为正有限。
    /// 评估失败的语义：进入窄相的候选此前未被证明容差外，失败 ⇒ 无法证明正确胜者
    /// ⇒ 调用方必须返回 Indeterminate（绝不静默丢弃）。
    /// </summary>
    public static SceneItemSnapEvaluation EvaluateItem(
        SceneContentItem item,
        ScenePoint pointerMap,
        SceneSnapLogicalPointer pointerLogical,
        SceneSnapFrameScalars scalars,
        double toleranceLogicalPixels,
        SceneSnapKinds enabledKinds)
    {
        ArgumentNullException.ThrowIfNull(item);
        switch (item)
        {
            case ScenePointItem pointItem:
                if ((enabledKinds & SceneSnapKinds.Point) == 0)
                    return Empty();
                return EvaluatePointItem(pointItem, pointerLogical, scalars, toleranceLogicalPixels);
            case SceneLineItem lineItem:
                if ((enabledKinds & SceneSnapKinds.Line) == 0)
                    return Empty();
                return EvaluateLineItem(lineItem, pointerMap, pointerLogical, scalars, toleranceLogicalPixels);
            case ScenePolygonItem:
                // V1 冻结排除：Polygon 顶点不是 Point 目标、边不是 Line 目标（合同 §10）。
                return Empty();
            default:
                // 未知正式内容族：V1 无资格规则 ⇒ 不产生候选（与索引资格一致）。
                return Empty();
        }

        static SceneItemSnapEvaluation Empty() => new(Array.Empty<SceneSnapCandidate>(), null);
    }

    private static SceneItemSnapEvaluation EvaluatePointItem(
        ScenePointItem item,
        SceneSnapLogicalPointer pointerLogical,
        SceneSnapFrameScalars scalars,
        double toleranceLogicalPixels)
    {
        if (!SceneSnapGeometry.TryMapToLogical(scalars, item.Position, out var logicalX, out var logicalY))
            return Indecidable(item.ItemId, SceneSnapFailureCategory.UnrepresentableProjection,
                "Point canonical position overflowed the captured-frame map→logical transform; the candidate was not provably outside tolerance.");

        var distance = SceneSnapGeometry.ScaledDistance(pointerLogical.X - logicalX, pointerLogical.Y - logicalY);
        // G4-IR-02：精确认证（距离² 与容差² 均为实数语义的精确 dyadic）。
        // binary64 距离仍是排序权威值；认证仅在「精确分类与 binary64 分类相矛盾」时
        // 不可判定——此时正确胜者/容差分类不可证明 ⇒ Indeterminate（合同 §8/§9）。
        var exactSquared = SceneSnapExact.PointSquaredLogicalDistance(scalars, item.Position, pointerLogical);
        var toleranceSquared = SceneSnapExact.ToleranceSquared(toleranceLogicalPixels);
        var exactWithin = SnapDyadicRatio.CompareToDyadic(new SnapDyadicRatio(exactSquared, SnapDyadic.One), toleranceSquared) <= 0;
        var binaryWithin = distance <= toleranceLogicalPixels;
        if (exactWithin != binaryWithin)
        {
            return Indecidable(item.ItemId, SceneSnapFailureCategory.NumericUncertainty,
                "Point tolerance classification is ambiguous: the binary64 distance and the exact certified distance disagree on which side of the tolerance boundary the candidate lies.");
        }
        if (!binaryWithin)
            return new SceneItemSnapEvaluation(Array.Empty<SceneSnapCandidate>(), null);

        var candidate = new SceneSnapCandidate(
            SceneSnapCandidateKind.Point, item, -1, -1, null, item.Position, distance)
        {
            CertifiedSquaredDistance = new SnapDyadicRatio(exactSquared, SnapDyadic.One),
        };
        return new SceneItemSnapEvaluation(new[] { candidate }, null);
    }

    private static SceneItemSnapEvaluation EvaluateLineItem(
        SceneLineItem item,
        ScenePoint pointerMap,
        SceneSnapLogicalPointer pointerLogical,
        SceneSnapFrameScalars scalars,
        double toleranceLogicalPixels)
    {
        List<SceneSnapCandidate>? within = null;
        var toleranceSquared = SceneSnapExact.ToleranceSquared(toleranceLogicalPixels);
        for (var partIndex = 0; partIndex < item.Parts.Count; partIndex++)
        {
            var vertices = item.Parts[partIndex].Vertices;
            for (var segmentStart = 0; segmentStart + 1 < vertices.Count; segmentStart++)
            {
                var a = vertices[segmentStart];
                var b = vertices[segmentStart + 1];
                if (!SceneSnapGeometry.TrySegmentProjection(pointerMap, a, b, out var t, out var target))
                    return Indecidable(item.ItemId, SceneSnapFailureCategory.UnrepresentableSegmentParameter,
                        $"Segment projection (part {partIndex}, segment start {segmentStart}) could not be established as finite; the candidate was not provably outside tolerance.");
                if (!SceneSnapGeometry.TryMapToLogical(scalars, target, out var logicalX, out var logicalY))
                    return Indecidable(item.ItemId, SceneSnapFailureCategory.UnrepresentableProjection,
                        $"Segment target (part {partIndex}, segment start {segmentStart}) overflowed the captured-frame map→logical transform; the candidate was not provably outside tolerance.");

                var distance = SceneSnapGeometry.ScaledDistance(pointerLogical.X - logicalX, pointerLogical.Y - logicalY);
                // G4-IR-02：精确认证（端点钳制/零长/内部投影按实数语义；见 SceneSnapExact）。
                var exactSquared = SceneSnapExact.SegmentSquaredLogicalDistance(scalars, a, b, pointerLogical);
                var exactWithin = SnapDyadicRatio.CompareToDyadic(exactSquared, toleranceSquared) <= 0;
                var binaryWithin = distance <= toleranceLogicalPixels;
                if (exactWithin != binaryWithin)
                {
                    return Indecidable(item.ItemId, SceneSnapFailureCategory.NumericUncertainty,
                        $"Segment tolerance classification is ambiguous (part {partIndex}, segment start {segmentStart}): the binary64 distance and the exact certified distance disagree on which side of the tolerance boundary the candidate lies.");
                }
                if (!binaryWithin)
                    continue;

                within ??= new List<SceneSnapCandidate>();
                within.Add(new SceneSnapCandidate(
                    SceneSnapCandidateKind.Line, item, partIndex, segmentStart, t, target, distance)
                {
                    CertifiedSquaredDistance = exactSquared,
                });
            }
        }

        return new SceneItemSnapEvaluation(within ?? (IReadOnlyList<SceneSnapCandidate>)Array.Empty<SceneSnapCandidate>(), null);
    }

    private static SceneItemSnapEvaluation Indecidable(string itemId, SceneSnapFailureCategory category, string message)
        => new(Array.Empty<SceneSnapCandidate>(), new SceneSnapCandidateFailure(itemId, category, message));

    /// <summary>
    /// 排序比较器（§5.3–5.5 严格全序；同一候选与自己比较返回 0——不同候选间四键
    /// 不可能全等：单项 Point 候选唯一，线段候选由 item+part+segment 唯一标识）。
    /// </summary>
    public static int Compare(SceneSnapCandidate left, SceneSnapCandidate right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        // 1) binary64 逻辑像素距离升序；普通数值序；无 epsilon/分桶（§5.3）。
        //    （距离恒非负且无 −0 路径；防御性规范 −0 以保证值相等语义。）
        var leftDistance = left.DistanceLogicalPixels == 0 ? 0.0 : left.DistanceLogicalPixels;
        var rightDistance = right.DistanceLogicalPixels == 0 ? 0.0 : right.DistanceLogicalPixels;
        if (leftDistance != rightDistance)
            return leftDistance < rightDistance ? -1 : 1;
        // 2) 精确相等：Point 先于 Line（§5.4）。
        if (left.Kind != right.Kind)
            return left.Kind == SceneSnapCandidateKind.Point ? -1 : 1;
        // 3) 稳定源身份 ordinal 升序（§5.5）。
        var itemCompare = string.CompareOrdinal(left.ItemId, right.ItemId);
        if (itemCompare != 0)
            return itemCompare;
        // 4) 稳定元素/线段索引：part，再 segment-start vertex（§5.5）。
        if (left.PartIndex != right.PartIndex)
            return left.PartIndex < right.PartIndex ? -1 : 1;
        if (left.SegmentIndex != right.SegmentIndex)
            return left.SegmentIndex < right.SegmentIndex ? -1 : 1;
        return 0;
    }

    /// <summary>
    /// 从容差内候选中选出唯一胜者（严格最小）。枚举顺序不影响结果；
    /// 空集合 ⇒ null（调用方据此返回 NoCandidate）。
    /// </summary>
    public static SceneSnapCandidate? SelectWinner(IReadOnlyList<SceneSnapCandidate> candidates)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        if (candidates.Count == 0)
            return null;
        var winner = candidates[0];
        for (var i = 1; i < candidates.Count; i++)
        {
            if (Compare(candidates[i], winner) < 0)
                winner = candidates[i];
        }
        return winner;
    }
}
