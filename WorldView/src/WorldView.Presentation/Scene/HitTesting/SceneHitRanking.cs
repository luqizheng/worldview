using System;
using System.Collections.Generic;
using System.Linq;

namespace WorldView.Presentation.Scene.HitTesting;

/// <summary>
/// G3 确定性候选聚合与全局排序（V0.3 §3 / §4.3 / §10.3）。
///
/// 排序键（严格全序，§10.3 证明）：
/// 1. Exact 先于 Near；
/// 2. Visual Stack 家族优先级：Point &gt; Line &gt; Polygon（renderer 类型主序绘制顺序的逆）；
/// 3. 家族内按绘制顺序逆序：先层绘制序（稳定 Order 排序 + 同 Order 层按集合顺序，
///    后收集者后绘制 = 更高），再层内靠后项（higher item index）；
/// 4. 较小 footprint 距离（代表证据）；
/// 5. ItemId ordinal 升序（byte-wise，文化不变）。
/// 排序结果物化为 1 起始的 Rank（消费端重排序后顺序仍可恢复）。
///
/// 聚合传播（§4.3）：任何候选级失败 ⇒ 整个查询 Indeterminate，绝不返回部分可选候选，
/// 绝不把失败候选静默丢弃为 NoHit；NoHit 仅在全部候选评估成功且无一命中时允许。
/// </summary>
public static class SceneHitRanking
{
    /// <summary>聚合单项评估：失败非空 ⇒ 查询失败；否则按 §3 键全局排序（Rank 物化）。</summary>
    public static (IReadOnlyList<SceneHitCandidate> RankedCandidates, IReadOnlyList<SceneHitCandidateFailure> Failures)
        Aggregate(IEnumerable<SceneItemEvaluation> evaluations, SceneSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(evaluations);
        ArgumentNullException.ThrowIfNull(snapshot);

        var failures = new List<SceneHitCandidateFailure>();
        var candidates = new List<SceneHitCandidate>();
        foreach (var evaluation in evaluations)
        {
            if (evaluation.Failure is { } failure)
                failures.Add(failure); // 成功候选绝不掩盖失败候选（§4.3 规则 2）
            else if (evaluation.Candidate is { } candidate)
                candidates.Add(candidate);
        }

        if (failures.Count > 0)
            return (Array.Empty<SceneHitCandidate>(), failures); // Indeterminate：无可选候选（§4.3 规则 4）
        return (Rank(candidates, snapshot), Array.Empty<SceneHitCandidateFailure>());
    }

    /// <summary>按 §3 键排序并物化 Rank。同一 ItemId 出现两次是上游契约违反（防御性抛出）。</summary>
    public static IReadOnlyList<SceneHitCandidate> Rank(IEnumerable<SceneHitCandidate> candidates, SceneSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(snapshot);

        var materialized = candidates.ToList();
        var paintKeys = new Dictionary<SceneContentItem, (int PaintSequence, int ItemIndex)>(ReferenceEqualityComparer.Instance);
        foreach (var candidate in materialized)
            paintKeys[candidate.Item] = DrawOrderKey(snapshot, candidate.Item);

        var seenItemIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var candidate in materialized)
        {
            if (!seenItemIds.Add(candidate.ItemId))
                throw new InvalidOperationException(
                    $"Duplicate candidate for ItemId '{candidate.ItemId}'; one candidate per SceneContentItem is mandatory (V0.3 §2.4).");
        }

        // 排序用显式比较器；§10.3 保证键为严格全序 ⇒ 排序结果唯一（稳定性不影响确定性）。
        var sorted = materialized
            .Select(candidate => (Candidate: candidate, Key: paintKeys[candidate.Item]))
            .ToList();
        sorted.Sort((left, right) => Compare(left.Candidate, right.Candidate, paintKeys));
        var result = new List<SceneHitCandidate>(sorted.Count);
        for (var index = 0; index < sorted.Count; index++)
            result.Add(sorted[index].Candidate with { Rank = index + 1 });
        return result;
    }

    /// <summary>§3 严格全序比较器（负数 = left 更优先）。仅使用候选值与帧枚举键，绝不用评估顺序。</summary>
    public static int Compare(
        SceneHitCandidate left,
        SceneHitCandidate right,
        IReadOnlyDictionary<SceneContentItem, (int PaintSequence, int ItemIndex)> paintKeys)
    {
        // 1. Exact 先于 Near。
        var classRank = ClassRank(left.RepresentativeEvidence.Class) - ClassRank(right.RepresentativeEvidence.Class);
        if (classRank != 0)
            return classRank;
        // 2. Visual Stack：Point &gt; Line &gt; Polygon。
        var family = FamilyRank(left.Item) - FamilyRank(right.Item);
        if (family != 0)
            return family;
        // 3. 绘制顺序逆序：后绘制者优先（paint sequence 大者、层内索引大者）。
        var leftKey = paintKeys[left.Item];
        var rightKey = paintKeys[right.Item];
        var paint = rightKey.PaintSequence - leftKey.PaintSequence;
        if (paint != 0)
            return paint;
        var itemIndex = rightKey.ItemIndex - leftKey.ItemIndex;
        if (itemIndex != 0)
            return itemIndex;
        // 4. 较小 footprint 距离优先。
        var distance = left.RepresentativeEvidence.FootprintDistanceMapUnits
            .CompareTo(right.RepresentativeEvidence.FootprintDistanceMapUnits);
        if (distance != 0)
            return distance;
        // 5. ItemId ordinal 升序（最终决胜；ItemId 嵌入身份三元组 ⇒ 候选间必不同，§10.3 严格性）。
        return string.CompareOrdinal(left.ItemId, right.ItemId);
    }

    /// <summary>renderer 绘制序键：Where(MapGeometry).OrderBy(Order)（稳定）枚举的层序 + 层内索引。</summary>
    public static (int PaintSequence, int ItemIndex) DrawOrderKey(SceneSnapshot snapshot, SceneContentItem item)
    {
        if (snapshot.PreparedContent is not null)
        {
            // Prepared frames retain the source snapshot's layer/family/item draw-order rank;
            // ranking only orders items that survive viewport/chunk preparation.
            var sourceRank = snapshot.GetSourceOrder(item);
            if (sourceRank == int.MaxValue)
                throw new InvalidOperationException("Candidate item is not part of the prepared frame's source content.");
            return (sourceRank, 0);
        }

        var paintSequence = 0;
        foreach (var layer in snapshot.Layers
            .Where(static l => string.Equals(l.LayerId, SceneLayerIds.MapGeometry, StringComparison.Ordinal))
            .OrderBy(static l => l.Order)) // LINQ OrderBy 稳定排序：同 Order 层按集合顺序（R2-04）
        {
            var items = layer.Items;
            for (var index = 0; index < items.Count; index++)
            {
                if (ReferenceEquals(items[index], item))
                    return (paintSequence, index);
            }
            paintSequence++;
        }
        throw new InvalidOperationException("Candidate item is not part of the snapshot's MapGeometry layers.");
    }

    private static int ClassRank(SceneHitClass classification) => classification switch
    {
        SceneHitClass.Exact => 0,
        SceneHitClass.Near => 1,
        _ => throw new ArgumentOutOfRangeException(nameof(classification), classification, null),
    };

    private static int FamilyRank(SceneContentItem item) => item switch
    {
        ScenePointItem => 0,
        SceneLineItem => 1,
        ScenePolygonItem => 2,
        _ => 3,
    };
}
