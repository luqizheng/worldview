using System;
using System.Collections.Generic;
using System.Linq;

namespace WorldView.Presentation.Scene.HitTesting;

/// <summary>
/// 单条不可变命中证据（V0.3 §2.4）：识别几何族与区域、element/part 索引、
/// Exact/Near 分类、footprint 距离与相关边界/中心线距离、证据来源。
/// </summary>
/// <param name="Region">命中的真实绘制足迹区域（V0.3 §2.1 region-几何映射权威）。</param>
/// <param name="Class">Exact 或 Near（闭区间语义）。</param>
/// <param name="FootprintDistanceMapUnits">
/// Exact 恒为 0；Near 为查询点到实际 footprint 边界的正距离（&gt; 0 且 ≤ 容差）。
/// 恒为有限值——缩放核心的重缩放溢出产出「无事实」而不是无限距离的事实（V0.3 §10.2 条目 3）。
/// </param>
/// <param name="BoundaryDistanceMapUnits">
/// 信息性：到 stroke 中心线 / 填充边界的距离。仅在真值超出 binary64 可表示范围时为 null
/// （例如 N1 的近 MaxValue 环——fill 事实不需要小距离）；绝不携带 ±∞。
/// </param>
/// <param name="Source">证据来源的绘制操作（fill / stroke / line capsule）。</param>
/// <param name="GeometryElementIndex">
/// polygon element 索引（≥ 0）/ line part 索引（≥ 0）；point 恒为 −1（V0.1 §4.3 约定）。
/// </param>
public sealed record SceneHitEvidence(
    SceneHitRegion Region,
    SceneHitClass Class,
    double FootprintDistanceMapUnits,
    double? BoundaryDistanceMapUnits,
    SceneHitEvidenceSource Source,
    int GeometryElementIndex)
{
    /// <summary>
    /// 代表性证据选择的确定性行序（V0.3 §2.4）：Exact 先于 Near；同类取最小 footprint 距离；
    /// 再按 region 固定枚举序数（<see cref="SceneHitRegion"/> 声明顺序，文档与测试固定）；
    /// 最后取最小 GeometryElementIndex（point 为 −1）。行序各分量为全序且末分量唯一 ⇒
    /// 代表存在且唯一，是（证据值，索引）的纯函数，与评估顺序无关（V0.3 §10.3）。
    /// </summary>
    public static SceneHitEvidence SelectRepresentative(IReadOnlyList<SceneHitEvidence> evidence)
    {
        ArgumentNullException.ThrowIfNull(evidence);
        if (evidence.Count == 0)
            throw new ArgumentException("At least one evidence record is required.", nameof(evidence));
        SceneHitEvidence best = evidence[0];
        foreach (var candidate in evidence.Skip(1))
            if (CompareForRepresentation(candidate, best) < 0)
                best = candidate;
        return best;
    }

    /// <summary>行序比较（负数 = left 更优先）。纯键比较，不含任何评估顺序依赖。</summary>
    public static int CompareForRepresentation(SceneHitEvidence left, SceneHitEvidence right)
    {
        var classRank = ClassRank(left.Class).CompareTo(ClassRank(right.Class));
        if (classRank != 0)
            return classRank;
        var distance = left.FootprintDistanceMapUnits.CompareTo(right.FootprintDistanceMapUnits);
        if (distance != 0)
            return distance;
        var region = ((int)left.Region).CompareTo((int)right.Region);
        if (region != 0)
            return region;
        return left.GeometryElementIndex.CompareTo(right.GeometryElementIndex);
    }

    private static int ClassRank(SceneHitClass classification) => classification switch
    {
        SceneHitClass.Exact => 0,
        SceneHitClass.Near => 1,
        _ => throw new ArgumentOutOfRangeException(nameof(classification), classification, null),
    };
}

/// <summary>
/// 单个 <see cref="SceneContentItem"/> 的命中候选（V0.3 §2.4 record 形状修正，取代 V0.1 §4.3
/// 的单事实候选）：完整不可变证据列表 + 确定性代表证据访问器。同一 Item 绝不产生两个候选，
/// 几何重合的不同 Item 保持为不同候选。
/// </summary>
public sealed record SceneHitCandidate
{
    public SceneHitCandidate(
        SceneContentItem item,
        IReadOnlyList<SceneHitEvidence> evidence)
    {
        Item = item ?? throw new ArgumentNullException(nameof(item));
        ArgumentNullException.ThrowIfNull(evidence);
        if (evidence.Count == 0)
            throw new ArgumentException("A candidate requires at least one evidence record.", nameof(evidence));
        Evidence = evidence;
        RepresentativeEvidence = SceneHitEvidence.SelectRepresentative(evidence);
    }

    /// <summary>评估快照中的原始不可变项引用（绝不复制内容；ReferenceEquals 对身份检查有意义，V0.1 §4.4）。</summary>
    public SceneContentItem Item { get; }

    /// <summary>全部匹配 element/part 的不可变证据列表（诊断/未来交互用；绝不静默丢弃）。</summary>
    public IReadOnlyList<SceneHitEvidence> Evidence { get; }

    /// <summary>确定性代表证据（V0.3 §2.4 行序；§10.3 严格性证明）。</summary>
    public SceneHitEvidence RepresentativeEvidence { get; }

    /// <summary>
    /// 1 起始的确定性排名（由 <see cref="SceneHitRanking.Rank"/> 物化，V0.1 §4.4 规则 3；
    /// 评估阶段为 0）。
    /// </summary>
    public int Rank { get; init; }

    // —— 身份便捷访问器（查询级候选恒从 Item.Source 派生，V0.1 §4.3）——

    public string ItemId => Item.ItemId;
    public SceneContentFingerprint ContentFingerprint => Item.ContentFingerprint;
    public Guid MapId => Item.Source.MapId;
    public Guid ObjectIdentityId => Item.Source.ObjectIdentityId;
    public Guid GeometryComponentId => Item.Source.GeometryComponentId;
    public Guid RevisionId => Item.Source.RevisionId;
    public string ObjectTypeKey => Item.Source.ObjectTypeKey;

    /// <summary>候选分类 = 代表证据分类（Exact 证据必然赢得代表选择 ⇒ 语义一致）。</summary>
    public SceneHitClass Class => RepresentativeEvidence.Class;
}
