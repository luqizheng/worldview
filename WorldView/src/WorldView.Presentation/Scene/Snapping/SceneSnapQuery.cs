using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace WorldView.Presentation.Scene.Snapping;

/// <summary>
/// G4 snap proposal 查询核心（Presentation/Map Engine 所有；合同 v0.4 §1–§8）。
/// Desktop 经 <c>ViewportSnapQuery</c> 提供帧捕获适配后进入本核心；本核心只消费
/// 已捕获帧的纯数据标量（<see cref="SceneSnapFrameScalars"/>）与精确指针位置——
/// 无 Avalonia/Skia/Desktop 类型。
///
/// - Broad phase（§8.1–8.4）：指针中心 map AABB，半宽 tolerance/zoom，四角保守向外
///   舍入；G2 inclusive RenderBounds 查询；索引缺失或不绑定当前快照（含同 SCID
///   不同实例）⇒ G2 FIX-01 fail-open 全量合格候选；查询框不可表示 ⇒ 同样全量回退
///   （§8.5——溢出的 toleranceMap 不是失败，最终包含性以逻辑像素度量）。
/// - 完备性（<see cref="SceneSnapCompleteness"/>）：未进 broad-phase 集的合格项，
///   唯有「逻辑像素距离 &gt; 容差」可证明时才允许跳过；否则一律窄相评估——绝不因
///   截断候选集返回错误 NoCandidate。
/// - 窄相/排序（<see cref="SceneSnapEvaluator"/>）：binary64 逻辑像素距离、无 epsilon、
///   Point 先于 Line、稳定源身份/线段索引破平局；任一候选评估不可判定 ⇒
///   Indeterminate（绝不伪造坐标或降级为 NoCandidate，§4/§8）。
/// </summary>
public static class SceneSnapQuery
{
    /// <summary>
    /// 对一份已捕获快照执行单一胜出 snap 评估。
    /// </summary>
    /// <param name="snapshot">精确捕获快照引用（非 null；空态帧由适配层处理）。</param>
    /// <param name="viewportGeneration">捕获帧的视口代（由捕获方传入；只作身份回声）。</param>
    /// <param name="index">G2 快照空间索引（可 null；缺失/不匹配 fail-open）。</param>
    /// <param name="scalars">同一捕获帧的纯数据标量（构造器保证有限/正值）。</param>
    /// <param name="pointerLogical">精确捕获的视口逻辑像素指针位置。</param>
    /// <param name="toleranceLogicalPixels">逻辑像素 snap 容差；必须有限且 &gt; 0（§6）。</param>
    /// <param name="policy">显式 snap 策略（§4）。</param>
    /// <exception cref="ArgumentException">InvalidRequest：policy 为 null、policy 版本不受
    /// 引擎支持或启用 kinds 为空（G4-IR-03：共享校验最先执行）、指针非有限、容差非有限
    /// 或 ≤ 0（API 契约违约；§4）。</exception>
    public static SceneSnapQueryResult Query(
        SceneSnapshot snapshot,
        long viewportGeneration,
        SnapshotSpatialIndex? index,
        SceneSnapFrameScalars scalars,
        SceneSnapLogicalPointer pointerLogical,
        double toleranceLogicalPixels,
        SceneSnapPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(scalars);
        ArgumentNullException.ThrowIfNull(policy);
        // G4-IR-03：policy 校验（适配层与核心共用 EnsureValidForEngine）先于其余全部校验
        // 与任何评估分支——InvalidRequest 绝不因下游分支而缺席。
        policy.EnsureValidForEngine();
        if (!double.IsFinite(pointerLogical.X) || !double.IsFinite(pointerLogical.Y))
            throw new ArgumentException("Pointer position must be finite.", nameof(pointerLogical));
        if (!double.IsFinite(toleranceLogicalPixels) || toleranceLogicalPixels <= 0)
            throw new ArgumentException("Snap tolerance must be finite and positive.", nameof(toleranceLogicalPixels));

        var zoom = scalars.Zoom;
        var generation = viewportGeneration;

        // —— 指针 → map（同一捕获帧；ScreenToWorld 运算顺序镜像）——
        if (!SceneSnapGeometry.TryPointerToMap(scalars, pointerLogical, out var pointerMap))
            return SceneSnapQueryResult.Indeterminate(snapshot, generation, policy.Version, policy.EnabledKinds,
                pointerLogical, null, toleranceLogicalPixels, zoom,
                SceneSnapIndeterminateReason.FrameTransformFailure,
                new[] { new SceneSnapCandidateFailure(string.Empty, SceneSnapFailureCategory.UnrepresentableProjection, "Pointer map conversion overflowed to non-finite; the query cannot answer safely.") });

        // —— Broad phase 查询（§8.4 合同强制：指针中心 AABB + inclusive G2 查询）——
        var toleranceMapUnits = toleranceLogicalPixels / zoom;
        var queryBox = TryCreateOutwardRoundedBox(pointerMap, toleranceMapUnits);
        var useBox = queryBox is not null;

        var eligibleEntries = SnapshotSpatialIndex.GetEligibleEntries(snapshot);
        IReadOnlyList<SnapshotSpatialIndexEntry> broadPhase;
        var indexServed = false;
        if (!useBox)
        {
            broadPhase = eligibleEntries;
        }
        else if (index is not null && ReferenceEquals(index.SourceSnapshot, snapshot))
        {
            broadPhase = index.Query(snapshot, queryBox!.Value);
            indexServed = true;
        }
        else
        {
            // 索引缺失或不匹配当前快照（含同 SCID 不同实例）⇒ G2 FIX-01 单一 fail-open。
            broadPhase = eligibleEntries;
        }

        // —— 窄相评估集合（G4-IR-05 修复：G2 查询结果真实参与候选集构造）。——
        // 1) indexServed 时：broad-phase 结果经「项引用 ∈ 当前快照合格集 + 与查询框
        //    inclusive 重叠」一致性防御后直接进入评估集合（精确快照/项身份校验）；
        //    任何不一致 ⇒ 弃用结果，整体回退全量规则（§8.5 fail-open）。
        // 2) 未进 broad-phase 集的合格项唯有「逻辑像素距离 > 容差」可证明时才允许跳过
        //    （SceneSnapCompleteness）——绝不因截断候选集返回错误 NoCandidate（§8.5）。
        //    查询框不可表示 ⇒ 全量评估。确定性：评估集合按稳定 ItemId ordinal 顺序
        //    组装；胜者由评估器严格比较器决定，枚举顺序绝不影响结果（§5.5）。
        List<SnapshotSpatialIndexEntry>? evaluationSet = null;
        HashSet<SceneContentItem>? broadPhaseSeen = null;
        if (indexServed)
        {
            var eligibleItems = new HashSet<SceneContentItem>(eligibleEntries.Count, System.Collections.Generic.ReferenceEqualityComparer.Instance);
            foreach (var entry in eligibleEntries)
                eligibleItems.Add(entry.Item);
            var accepted = new List<SnapshotSpatialIndexEntry>(broadPhase.Count);
            var seen = new HashSet<SceneContentItem>(broadPhase.Count, System.Collections.Generic.ReferenceEqualityComparer.Instance);
            var consistent = true;
            foreach (var entry in broadPhase)
            {
                if (!eligibleItems.Contains(entry.Item) || !entry.RenderBounds.Overlaps(queryBox!.Value))
                {
                    consistent = false; // 索引结果与当前快照/查询框不一致 ⇒ 弃用并全量回退
                    break;
                }
                accepted.Add(entry);
                seen.Add(entry.Item);
            }
            if (consistent)
            {
                evaluationSet = accepted;
                broadPhaseSeen = seen;
            }
            else
            {
                evaluationSet = null;
                broadPhaseSeen = null;
            }
        }

        foreach (var entry in eligibleEntries)
        {
            if (broadPhaseSeen is not null && broadPhaseSeen.Contains(entry.Item))
                continue; // 已由 broad-phase 结果收录
            if (useBox && !entry.RenderBounds.Overlaps(queryBox!.Value)
                && SceneSnapCompleteness.TryProveOutsideTolerance(
                    entry.RenderBounds, queryBox!.Value, scalars, pointerMap, pointerLogical, toleranceLogicalPixels))
            {
                continue; // 可证明容差外——安全跳过
            }
            evaluationSet ??= new List<SnapshotSpatialIndexEntry>();
            evaluationSet.Add(entry);
        }

        // —— 窄相评估（防御性按引用去重：同一项引用可经多图层重复出现）。
        //    全部候选被证明容差外 ⇒ evaluationSet 为空 ⇒ 走合法 NoCandidate。——
        var candidates = new List<SceneSnapCandidate>();
        SceneSnapCandidateFailure? firstFailure = null;
        var evaluated = new HashSet<SceneContentItem>(evaluationSet?.Count ?? 0, System.Collections.Generic.ReferenceEqualityComparer.Instance);
        if (evaluationSet is not null)
        {
            foreach (var entry in evaluationSet)
            {
                if (!evaluated.Add(entry.Item))
                    continue;
                EvaluateEntry(entry, scalars, pointerMap, pointerLogical, toleranceLogicalPixels, policy.EnabledKinds,
                    candidates, ref firstFailure);
            }
        }

        if (firstFailure is not null)
        {
            // 失败传播：一个不可判定候选既不能变成 NoCandidate 也不能产生可能错误的胜者（§4/§9）。
            return SceneSnapQueryResult.Indeterminate(snapshot, generation, policy.Version, policy.EnabledKinds,
                pointerLogical, pointerMap, toleranceLogicalPixels, zoom,
                SceneSnapIndeterminateReason.CandidateEvaluationFailure,
                new[] { firstFailure });
        }

        var winner = SceneSnapEvaluator.SelectWinner(candidates);
        if (winner is null)
        {
            // NoCandidate 仅在全部进入窄相的候选成功评估、无一在容差内且精确认证一致时合法（§5.6）。
            return SceneSnapQueryResult.NoCandidate(snapshot, generation, policy.Version, policy.EnabledKinds,
                pointerLogical, pointerMap, toleranceLogicalPixels, zoom);
        }

        // —— G4-IR-02：胜者认证。binary64 呈现的胜者必须被证明就是精确最近者
        //    （或精确平局组的合同键胜者）；排序相悖或「精确平局被 binary64 呈现为
        //    严格序」⇒ 不可证明 ⇒ Indeterminate（§8/§9——绝不把未决 binary64 平局
        //    伪造成已证精确平局）。良构分离/精确平局情形照常 Proposed。——
        var winnerCertified = winner.CertifiedSquaredDistance;
        var exactBest = winnerCertified;
        foreach (var candidate in candidates)
        {
            if (SnapDyadicRatio.Compare(candidate.CertifiedSquaredDistance, exactBest) < 0)
                exactBest = candidate.CertifiedSquaredDistance;
        }
        if (SnapDyadicRatio.Compare(winnerCertified, exactBest) != 0)
        {
            return SceneSnapQueryResult.Indeterminate(snapshot, generation, policy.Version, policy.EnabledKinds,
                pointerLogical, pointerMap, toleranceLogicalPixels, zoom,
                SceneSnapIndeterminateReason.NumericalDisagreement,
                new[] { new SceneSnapCandidateFailure(winner.ItemId, SceneSnapFailureCategory.NumericUncertainty,
                    "Winner ordering cannot be proven: the binary64 ranking disagrees with the exact certified distance ordering.") });
        }
        foreach (var candidate in candidates)
        {
            if (SnapDyadicRatio.Compare(candidate.CertifiedSquaredDistance, winnerCertified) == 0
                && candidate.DistanceLogicalPixels != winner.DistanceLogicalPixels)
            {
                return SceneSnapQueryResult.Indeterminate(snapshot, generation, policy.Version, policy.EnabledKinds,
                    pointerLogical, pointerMap, toleranceLogicalPixels, zoom,
                    SceneSnapIndeterminateReason.NumericalDisagreement,
                    new[] { new SceneSnapCandidateFailure(winner.ItemId, SceneSnapFailureCategory.NumericUncertainty,
                        "Exact-distance tie is presented as a strict binary64 ordering; the winner cannot be proven under the contract.") });
            }
        }

        return SceneSnapQueryResult.Proposed(
            SceneSnapProposal.FromCandidate(winner, toleranceLogicalPixels, snapshot, generation, policy.Version),
            snapshot, generation, policy.Version, policy.EnabledKinds,
            pointerLogical, pointerMap, toleranceLogicalPixels, zoom);
    }

    private static void EvaluateEntry(
        SnapshotSpatialIndexEntry entry,
        SceneSnapFrameScalars scalars,
        ScenePoint pointerMap,
        SceneSnapLogicalPointer pointerLogical,
        double toleranceLogicalPixels,
        SceneSnapKinds enabledKinds,
        List<SceneSnapCandidate> candidates,
        ref SceneSnapCandidateFailure? firstFailure)
    {
        var evaluation = SceneSnapEvaluator.EvaluateItem(
            entry.Item, pointerMap, pointerLogical, scalars, toleranceLogicalPixels, enabledKinds);
        if (evaluation.Failure is not null)
        {
            firstFailure ??= evaluation.Failure;
            return;
        }
        candidates.AddRange(evaluation.WithinTolerance);
    }

    /// <summary>指针中心、半宽 radius 的查询框；四角保守向外舍入，任一角不可表示 ⇒ null。</summary>
    private static SceneBounds? TryCreateOutwardRoundedBox(ScenePoint center, double radius)
    {
        try
        {
            return SceneBounds.FromCorners(
                Math.BitDecrement(center.X - radius),
                Math.BitDecrement(center.Y - radius),
                Math.BitIncrement(center.X + radius),
                Math.BitIncrement(center.Y + radius));
        }
        catch (ArgumentOutOfRangeException)
        {
            // 角溢出到 ±∞ 或半径为 NaN：查询框不可表示 ⇒ 全量合格候选回退（§8.5）。
            return null;
        }
    }
}
