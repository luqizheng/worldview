using System;
using System.Collections.Generic;
using System.Linq;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Scene.HitTesting;
using WorldView.Presentation.Scene.Preparation;

namespace WorldView.Desktop.Rendering;

/// <summary>
/// PRA-03 G3 帧绑定命中测试编排（Desktop 内部；任务 §3.6 / V0.3 §5、§10.1）。
///
/// - D-3 A′：入口处经 <see cref="MapViewportBinding.CaptureFrame"/>（唯一捕获点）捕获
///   一个最新完整不可变帧，整条查询（指针→世界换算、broad phase、窄相评估、排序、
///   身份回声）一致地使用该帧。这是事件时最新帧近似——不承诺 compositor 已呈现，
///   无固定时间上界（§5）；陈旧拒绝只防止结果在帧身份变化后被使用。
/// - 帧字段守卫镜像 renderer（宽/高/zoom 非有限或非正 ⇒ 渲染器只画背景 ⇒
///   InvalidFrameFields）；RenderScaling 无效按 renderer 语义回落 1.0。
/// - demo 帧不画正式内容 ⇒ InvalidFrameFields（正式快照内容查询无法安全作答）。
/// - §10.1 可变换世界窗口守卫：任一合格项的 RenderBounds 逃逸 cam ± MaxValue/(2·Zoom)
///   ⇒ 整帧 Indeterminate（RendererTransformFailure）——空白帧绝不伪装成 NoHit。
/// - 容差：D-1 默认 6 逻辑像素，绝不乘 RenderScaling；T_px/Zoom 溢出 ⇒ Indeterminate
///   （ToleranceNotRepresentable，绝不钳制），下溢 0 是合法的 exact-only 查询。
/// - broad phase：查询框 P ± (T_map + ε_AA)（ε_AA = 1/(Zoom·RS)，其候选完备性角色见
///   V0.3 §6）；索引按其身份契约原样消费（绑定校验在 <see cref="SnapshotSpatialIndex"/> 内），
///   缺失/不匹配走 G2 FIX-01 的 fail-open（当前快照全部合格项）。
/// - 候选完备性（N-01/N-02）：broad phase 未返回的合格项，若其收窄位移可能把绘制边缘
///   推进容差圈（dist(P, RenderBounds) ≤ T_map + 位移界）⇒ 查询 Indeterminate——
///   绝不静默 NoHit（V0.3 §10.4 recorded limitation）。
/// - 无 UI 手势接线；结果携带完整帧身份三元组，由消费者对照当前状态校验（D-3 §5）。
/// </summary>
internal static class ViewportHitTest
{
    /// <summary>D-1（绑定产品决策）：默认命中容差 = 6 逻辑像素（DIP），不乘 RenderScaling。</summary>
    public const double DefaultToleranceLogicalPixels = 6.0;

    /// <summary>
    /// 指针事件入口（D-3 A′）：在调用点捕获最新完整不可变帧并立即评估。
    /// </summary>
    /// <param name="binding">视口绑定（捕获边界）。</param>
    /// <param name="index">G2 快照空间索引（可 null；按其身份契约消费，不匹配时 fail-open）。</param>
    /// <param name="pointer">视口相对逻辑像素指针位置（DIP）。</param>
    /// <param name="toleranceLogicalPixels">逻辑像素容差；默认 6（D-1）。必须有限且 ≥ 0。</param>
    public static SceneHitTestResult Query(
        MapViewportBinding binding,
        SnapshotSpatialIndex? index,
        ViewportLogicalPixel pointer,
        double toleranceLogicalPixels = DefaultToleranceLogicalPixels)
    {
        ArgumentNullException.ThrowIfNull(binding);
        // A′ 捕获：一次同步值拷贝，捕获后立即使用同一帧（D-3）。
        var frame = binding.CaptureFrame();
        return Query(in frame, index, pointer, toleranceLogicalPixels);
    }

    /// <summary>帧绑定核心：消费已捕获的帧（身份回声与评估一致使用该帧）。</summary>
    public static SceneHitTestResult Query(
        in ViewportFrameInput frame,
        SnapshotSpatialIndex? index,
        ViewportLogicalPixel pointer,
        double toleranceLogicalPixels = DefaultToleranceLogicalPixels)
    {
        // —— 查询参数契约（V0.1 §12.5：非法查询坐标 ⇒ ArgumentException）——
        if (!double.IsFinite(pointer.X) || !double.IsFinite(pointer.Y))
            throw new ArgumentException("Pointer position must be finite.", nameof(pointer));
        if (!double.IsFinite(toleranceLogicalPixels) || toleranceLogicalPixels < 0)
            throw new ArgumentException("Tolerance must be finite and non-negative.", nameof(toleranceLogicalPixels));

        var screenPosition = new SceneHitScreenPosition(pointer.X, pointer.Y);

        // —— 帧字段守卫（镜像 renderer DrawSnapshotContent :47–54）——
        var snapshot = frame.Snapshot;
        var contentIdentity = snapshot?.ContentIdentity ?? default;
        if (!double.IsFinite(frame.Width) || frame.Width <= 0
            || !double.IsFinite(frame.Height) || frame.Height <= 0
            || !double.IsFinite(frame.Zoom) || frame.Zoom <= 0)
            return SceneHitTestResult.Indeterminate(snapshot, contentIdentity, frame.ViewportGeneration,
                screenPosition, null, null, toleranceLogicalPixels, frame.Zoom,
                SceneHitIndeterminateReason.InvalidFrameFields,
                new[] { new SceneHitCandidateFailure(string.Empty, SceneHitCandidateFailureCategory.UnrepresentableBounds, "Frame width/height/zoom would fail renderer guards; renderer paints background only.") });
        if (frame.DemoScene is not null)
            return SceneHitTestResult.Indeterminate(snapshot, contentIdentity, frame.ViewportGeneration,
                screenPosition, null, null, toleranceLogicalPixels, frame.Zoom,
                SceneHitIndeterminateReason.InvalidFrameFields,
                new[] { new SceneHitCandidateFailure(string.Empty, SceneHitCandidateFailureCategory.UnrepresentableBounds, "Demo-scene frame draws transient fixture content, not formal snapshot content; formal hit query cannot answer safely.") });

        // RenderScaling 无效按 renderer 语义回落 1.0（DrawSnapshotContent :52–54）。
        var renderScaling = double.IsFinite(frame.RenderScaling) && frame.RenderScaling > 0 ? frame.RenderScaling : 1.0;
        var zoom = frame.Zoom;

        // —— 指针 → 世界（同一捕获帧）——
        ScenePoint world;
        try
        {
            var transform = new ViewportTransform(
                new ViewportCamera(frame.CameraX, frame.CameraY, zoom), frame.Width, frame.Height);
            world = transform.ScreenToWorld(pointer);
        }
        catch (ArgumentOutOfRangeException exception)
        {
            // 非有限相机（渲染器会整帧清空）或逆变换溢出到非有限。
            var isInvalidCamera = !double.IsFinite(frame.CameraX) || !double.IsFinite(frame.CameraY);
            return SceneHitTestResult.Indeterminate(snapshot, contentIdentity, frame.ViewportGeneration,
                screenPosition, null, null, toleranceLogicalPixels, zoom,
                isInvalidCamera ? SceneHitIndeterminateReason.InvalidFrameFields : SceneHitIndeterminateReason.FrameTransformFailure,
                new[] { new SceneHitCandidateFailure(string.Empty, SceneHitCandidateFailureCategory.UnrepresentableBounds, $"ScreenToWorld failed: {exception.Message}") });
        }

        // —— 容差换算（§10.2 条目 4）——
        var toleranceMapUnits = toleranceLogicalPixels / zoom;
        if (!double.IsFinite(toleranceMapUnits))
        {
            // 溢出到 +∞ ⇒ Indeterminate；绝不钳制（无限容差会把一切判为 Near）。
            return SceneHitTestResult.Indeterminate(snapshot, contentIdentity, frame.ViewportGeneration,
                screenPosition, world, null, toleranceLogicalPixels, zoom,
                SceneHitIndeterminateReason.ToleranceNotRepresentable,
                Array.Empty<SceneHitCandidateFailure>());
        }

        var scalars = new SceneHitQueryScalars(zoom, renderScaling, frame.CameraX, frame.CameraY, frame.Width, frame.Height);

        // 空态帧（渲染器只画背景）：无可评估内容 ⇒ 合法 NoHit（§4.3 规则 7 空真）。
        if (snapshot is null)
        {
            return new SceneHitTestResult(
                SceneHitTestStatus.NoHit,
                null,
                Array.Empty<SceneHitCandidateFailure>(),
                null,
                default,
                frame.ViewportGeneration,
                screenPosition,
                world,
                toleranceMapUnits,
                toleranceLogicalPixels,
                zoom,
                Array.Empty<SceneHitCandidate>());
        }

        // —— §10.1 可变换世界窗口守卫（全体合格项；N5/N8 语义）——
        var prepared = snapshot!.PreparedContent;
        var eligibleEntries = prepared is null
            ? SnapshotSpatialIndex.GetEligibleEntries(snapshot!)
            : BuildPreparedEligibleEntries(prepared);
        // MaxValue/(2·Zoom)：zoom 极小时真窗口超出可表示范围（+∞ = 事实上无限——一切有限
        // 顶点都安全变换，无人逃逸）；zoom > MaxValue/2 时 2·Zoom 溢出为 +∞ ⇒ 商为 0
        // （保守收窄：多余项逃逸只产生合法的 spurious Indeterminate）。NaN 不可能出现。
        var halfWindow = double.MaxValue / (2.0 * zoom);
        foreach (var entry in eligibleEntries)
        {
            var bounds = entry.RenderBounds;
            var escapes = bounds.MinX < frame.CameraX - halfWindow || bounds.MaxX > frame.CameraX + halfWindow
                || bounds.MinY < frame.CameraY - halfWindow || bounds.MaxY > frame.CameraY + halfWindow;
            if (escapes)
            {
                return SceneHitTestResult.Indeterminate(snapshot, contentIdentity, frame.ViewportGeneration,
                    screenPosition, world, toleranceMapUnits, toleranceLogicalPixels, zoom,
                    SceneHitIndeterminateReason.RendererTransformFailure,
                    new[] { new SceneHitCandidateFailure(entry.ItemId, SceneHitCandidateFailureCategory.UnrepresentableBounds, $"RenderBounds escapes the transformable world window ±{halfWindow}; renderer Draw would AOORE and blank the frame (§10.1).") });
            }
        }

        // —— 查询界与 broad phase（P ± (T_map + ε_AA)；N7 语义）——
        var antialiasGuard = 1.0 / (zoom * renderScaling); // ε_AA：broad-phase 候选完备性余量（§6）
        var queryRadius = toleranceMapUnits;
        if (double.IsFinite(antialiasGuard) && antialiasGuard > 0
            && double.IsFinite(toleranceMapUnits + antialiasGuard))
            queryRadius = toleranceMapUnits + antialiasGuard;

        SceneBounds queryBounds;
        var expandedBounds = TryCreateBounds(world, queryRadius);
        if (expandedBounds is not null)
        {
            queryBounds = expandedBounds.Value;
        }
        else
        {
            // P ± T_map 本身不可表示（N7）——查询界 fail closed；绝不退化为"全部命中"。
            var toleranceBounds = TryCreateBounds(world, toleranceMapUnits);
            if (toleranceBounds is null)
                return SceneHitTestResult.Indeterminate(snapshot, contentIdentity, frame.ViewportGeneration,
                    screenPosition, world, toleranceMapUnits, toleranceLogicalPixels, zoom,
                    SceneHitIndeterminateReason.UnrepresentableQueryBounds,
                    Array.Empty<SceneHitCandidateFailure>());
            queryBounds = toleranceBounds.Value;
        }

        IReadOnlyList<SnapshotSpatialIndexEntry> broadPhase;
        if (prepared is not null)
        {
            // Prepared frame coverage is bounded by its conservative visible bounds. A pointer
            // query reaching outside that coverage cannot be answered as a NoHit safely.
            var coverage = prepared.VisibleBounds;
            if (!coverage.HasContent
                || queryBounds.MinX < coverage.MinX || queryBounds.MaxX > coverage.MaxX
                || queryBounds.MinY < coverage.MinY || queryBounds.MaxY > coverage.MaxY)
            {
                return SceneHitTestResult.Indeterminate(snapshot!, contentIdentity, frame.ViewportGeneration,
                    screenPosition, world, toleranceMapUnits, toleranceLogicalPixels, zoom,
                    SceneHitIndeterminateReason.CandidateEvaluationFailure,
                    new[] { new SceneHitCandidateFailure(string.Empty, SceneHitCandidateFailureCategory.UnrepresentableBounds, "Pointer hit query extends outside prepared viewport coverage; refusing a stale/partial hit answer.") });
            }

            // Deduplicate prepared source candidates by source identity before exact evaluation.
            var preparedBroadPhase = new List<SnapshotSpatialIndexEntry>();
            var seenSourceIdentities = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in eligibleEntries)
            {
                var identity = $"{entry.Item.Source.ObjectIdentityId:D}/{entry.Item.Source.GeometryComponentId:D}";
                if (!seenSourceIdentities.Add(identity))
                    continue;
                if (entry.RenderBounds.Overlaps(queryBounds))
                    preparedBroadPhase.Add(entry);
            }
            broadPhase = preparedBroadPhase;
        }
        else if (index is not null && ReferenceEquals(index.SourceSnapshot, snapshot))
        {
            broadPhase = index.Query(snapshot, queryBounds);
        }
        else
        {
            // 索引缺失或不匹配当前快照（含同 SCID 不同实例）⇒ G2 FIX-01 单一 fail-open。
            broadPhase = eligibleEntries;
        }

        // —— 候选完备性（N-01/N-02）：未进候选集的合格项，若收窄位移可能把绘制边缘
        //    推进容差圈 ⇒ Indeterminate（绝不静默 NoHit，§10.4 recorded limitation）。——
        var candidateItems = new HashSet<SceneContentItem>(
            broadPhase.Select(static entry => entry.Item), System.Collections.Generic.ReferenceEqualityComparer.Instance);
        foreach (var entry in eligibleEntries)
        {
            if (candidateItems.Contains(entry.Item))
                continue;
            if (entry.RenderBounds.Overlaps(queryBounds))
                continue; // broad phase 已包含（fail-open 集合内的恒真分支防御）
            if (!SceneHitEvaluator.TryNarrowingDisplacementBoundMap(entry.Item, scalars, out var displacementBound))
            {
                return SceneHitTestResult.Indeterminate(snapshot, contentIdentity, frame.ViewportGeneration,
                    screenPosition, world, toleranceMapUnits, toleranceLogicalPixels, zoom,
                    SceneHitIndeterminateReason.CandidateEvaluationFailure,
                    new[] { new SceneHitCandidateFailure(entry.ItemId, SceneHitCandidateFailureCategory.UnrepresentableBounds, "Narrowing operand bound (N-01) could not be established outside the broad-phase candidate set.") });
            }
            var distance = DistanceFromPointToBounds(world, entry.RenderBounds);
            if (distance <= toleranceMapUnits + displacementBound)
            {
                return SceneHitTestResult.Indeterminate(snapshot, contentIdentity, frame.ViewportGeneration,
                    screenPosition, world, toleranceMapUnits, toleranceLogicalPixels, zoom,
                    SceneHitIndeterminateReason.CandidateEvaluationFailure,
                    new[] { new SceneHitCandidateFailure(entry.ItemId, SceneHitCandidateFailureCategory.NarrowingMarginUnprovable, $"Item outside the broad-phase candidate set may still be hit after narrowing displacement ({displacementBound} map units > ε_AA); NoHit is not trustworthy (N-01/N-02).") });
            }
        }

        // —— 窄相评估 + 聚合（§4.3 传播在 Aggregate 内执行）——
        var evaluations = new List<SceneItemEvaluation>(broadPhase.Count);
        foreach (var entry in broadPhase)
        {
            // 相同项可能经 fail-open 全量集合重复出现吗？GetEligibleEntries 按 ItemId 去重不保证——
            // 同一项可出现在多个 MapGeometry 层？项身份由 ItemId 承载；防御性按引用去重。
            if (evaluations.Exists(e => ReferenceEquals(e.Item, entry.Item)))
                continue;
            evaluations.Add(SceneHitEvaluator.EvaluateItem(entry.Item, world, toleranceMapUnits, scalars));
        }

        var (rankedCandidates, failures) = SceneHitRanking.Aggregate(evaluations, snapshot);

        if (failures.Count > 0)
        {
            return SceneHitTestResult.Indeterminate(snapshot, contentIdentity, frame.ViewportGeneration,
                screenPosition, world, toleranceMapUnits, toleranceLogicalPixels, zoom,
                SceneHitIndeterminateReason.CandidateEvaluationFailure, failures);
        }

        // NoHit 仅在全部合格候选成功评估且无一命中时允许（§4.3 规则 7）。
        return new SceneHitTestResult(
            rankedCandidates.Count == 0 ? SceneHitTestStatus.NoHit : SceneHitTestStatus.Candidates,
            null,
            failures,
            snapshot,
            contentIdentity,
            frame.ViewportGeneration,
            screenPosition,
            world,
            toleranceMapUnits,
            toleranceLogicalPixels,
            zoom,
            rankedCandidates);
    }

    private static IReadOnlyList<SnapshotSpatialIndexEntry> BuildPreparedEligibleEntries(PreparedSceneContent prepared)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<SnapshotSpatialIndexEntry>(prepared.DrawItems.Count);
        foreach (var drawItem in prepared.DrawItems)
        {
            if (!seen.Add(drawItem.Item.ItemId))
                continue;
            result.Add(new SnapshotSpatialIndexEntry(drawItem.Item, drawItem.Item.RenderBounds));
        }
        result.Sort(static (left, right) => string.CompareOrdinal(left.ItemId, right.ItemId));
        return result;
    }

/// <summary>P ± radius 的查询框；任一角不可表示 ⇒ null（调用方按 N7 fail closed）。</summary>
    private static SceneBounds? TryCreateBounds(ScenePoint center, double radius)
    {
        try
        {
            return SceneBounds.FromCorners(center.X - radius, center.Y - radius, center.X + radius, center.Y + radius);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    /// <summary>点到 AABB 的距离（溢出安全的缩放 hypot；不可表示视作"足够远"）。</summary>
    private static double DistanceFromPointToBounds(ScenePoint point, SceneBounds bounds)
    {
        var dx = Math.Max(Math.Max(bounds.MinX - point.X, point.X - bounds.MaxX), 0);
        var dy = Math.Max(Math.Max(bounds.MinY - point.Y, point.Y - bounds.MaxY), 0);
        var max = Math.Max(dx, dy);
        if (max == 0)
            return 0;
        var min = Math.Min(dx, dy);
        var scaled = max * Math.Sqrt(1.0 + (min / max) * (min / max));
        return double.IsFinite(scaled) ? scaled : double.MaxValue;
    }
}
