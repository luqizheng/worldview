using System;
using System.Collections.Generic;
using System.Linq;

namespace WorldView.Presentation.Scene.HitTesting;

/// <summary>
/// 命中评估的帧标量输入（Presentation 侧纯数值，不含任何 Desktop/Avalonia 类型；
/// 坐标变换本身仍在 Desktop——Presentation 评估器保持 camera-free 的依赖方向，
/// 只消费已换算完成的标量）。字段约束与 renderer 帧守卫一致：
/// Zoom 有限正；RenderScaling 有限正（无效值由调用方按 renderer 语义回落 1.0 后再传入）；
/// 相机与视口尺寸有限。
/// </summary>
public sealed record SceneHitQueryScalars(
    double Zoom,
    double RenderScaling,
    double CameraX,
    double CameraY,
    double ViewportWidth,
    double ViewportHeight)
{
    internal void Validate()
    {
        if (!double.IsFinite(Zoom) || Zoom <= 0)
            throw new ArgumentException("Zoom must be finite and positive.", nameof(Zoom));
        if (!double.IsFinite(RenderScaling) || RenderScaling <= 0)
            throw new ArgumentException("RenderScaling must be finite and positive.", nameof(RenderScaling));
        if (!double.IsFinite(CameraX) || !double.IsFinite(CameraY))
            throw new ArgumentException("Camera values must be finite.", nameof(CameraX));
        if (!double.IsFinite(ViewportWidth) || !double.IsFinite(ViewportHeight)
            || ViewportWidth <= 0 || ViewportHeight <= 0)
            throw new ArgumentException("Viewport dimensions must be finite and positive.", nameof(ViewportWidth));
    }
}

/// <summary>
/// 单个内容项的评估结果：候选 / 失败二选一，二者皆 null = 评估成功且无候选。
/// 公开可见（Desktop 编排层消费；无任何可变状态）。
/// </summary>
public sealed record SceneItemEvaluation(
    SceneContentItem Item,
    SceneHitCandidate? Candidate,
    SceneHitCandidateFailure? Failure)
{
    public bool NoCandidate => Candidate is null && Failure is null;
}

/// <summary>stroke 渲染状态解析（renderer-mirroring）。</summary>
internal enum SceneStrokeRenderState
{
    /// <summary>该 stroke 未被渲染（无 StrokeColor，或宽度换算失败——渲染器跳过该 paint）。</summary>
    NotRendered,

    /// <summary>stroke 已渲染（普通宽度或 hairline），halfWidth 有效。</summary>
    Rendered,

    /// <summary>hairline 半宽常数非有限——fail closed（渲染器语义之外的数值失败）。</summary>
    NumericallyUnsafe,
}

/// <summary>
/// G3 窄相评估器（V0.1 §11.1 公开入口；V0.3 §2 footprint 语义逐条实现）。
///
/// 每个 <see cref="SceneContentItem"/> 恰好产生一个候选或零个候选或一个候选级失败；
/// footprint 键定实际绘制的 paint（§2.1 六行风格表）；renderer-mirroring skip 产生
/// 「无候选」（不是 Indeterminate）；数值失败 fail closed 并把整个查询拖为
/// Indeterminate（§4.3，由聚合层执行）。
/// </summary>
public static class SceneHitEvaluator
{
    /// <summary>hairline 解析模型的 map 空间半宽常数 0.5/(Zoom×RenderScaling)（V0.3 §2.1 / §6 条目 4）。</summary>
    public static double HairlineHalfWidthMapUnits(double zoom, double renderScaling)
        => 0.5 / (zoom * renderScaling);

    /// <summary>
    /// 单项评估：返回带证据的候选（未排名）、无候选（renderer-mirroring skip 或可证超界）
    /// 或候选级失败（调用方必须把整个查询拖为 Indeterminate）。
    /// </summary>
    public static SceneItemEvaluation EvaluateItem(
        SceneContentItem item,
        ScenePoint queryPoint,
        double toleranceMapUnits,
        SceneHitQueryScalars scalars)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(scalars);
        scalars.Validate();
        if (!double.IsFinite(queryPoint.X) || !double.IsFinite(queryPoint.Y))
            throw new ArgumentException("Query point must be finite.", nameof(queryPoint));
        if (!double.IsFinite(toleranceMapUnits) || toleranceMapUnits < 0)
            throw new ArgumentException("Tolerance must be finite and non-negative.", nameof(toleranceMapUnits));

        return item switch
        {
            ScenePointItem point => EvaluatePoint(point, queryPoint, toleranceMapUnits, scalars),
            SceneLineItem line => EvaluateLine(line, queryPoint, toleranceMapUnits, scalars),
            ScenePolygonItem polygon => EvaluatePolygon(polygon, queryPoint, toleranceMapUnits, scalars),
            _ => throw new ArgumentException($"Unsupported scene content item type {item.GetType().Name}.", nameof(item)),
        };
    }

    // ---------- 共用 ----------

    private static void CollectVertices(SceneContentItem item, List<ScenePoint> target)
    {
        switch (item)
        {
            case ScenePointItem point:
                target.Add(point.Position);
                break;
            case SceneLineItem line:
                foreach (var part in line.Parts)
                    foreach (var vertex in part.Vertices)
                        target.Add(vertex);
                break;
            case ScenePolygonItem polygonItem:
                foreach (var element in polygonItem.Polygons)
                    foreach (var ring in element.Rings)
                        foreach (var vertex in ring.Vertices)
                            target.Add(vertex);
                break;
        }
    }

    /// <summary>
    /// 公开入口：单项的收窄位移界（map 单位；N-01/N-02 预算）。Desktop 编排层用它对
    /// broad phase 未返回的合格项做候选完备性检查（位移可能把绘制边缘推进容差圈的
    /// 项必须出现在候选集里，否则查询不可信）。返回 false = 界无法建立（fail closed）。
    /// </summary>
    public static bool TryNarrowingDisplacementBoundMap(SceneContentItem item, SceneHitQueryScalars scalars, out double bound)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(scalars);
        scalars.Validate();
        var maxConvertedLength = 0.0;
        switch (item)
        {
            case ScenePointItem point:
                maxConvertedLength = point.Style.MarkerRadius;
                if (ResolveStroke(point.Style, scalars, out var pointHalfWidth) == SceneStrokeRenderState.Rendered)
                    maxConvertedLength = Math.Max(maxConvertedLength, Math.Max(point.Style.StrokeWidth, pointHalfWidth));
                break;
            case SceneLineItem line:
                if (ResolveStroke(line.Style, scalars, out var lineHalfWidth) == SceneStrokeRenderState.Rendered)
                    maxConvertedLength = Math.Max(line.Style.StrokeWidth, lineHalfWidth);
                break;
            case ScenePolygonItem polygon:
                if (ResolveStroke(polygon.Style, scalars, out var polygonHalfWidth) == SceneStrokeRenderState.Rendered)
                    maxConvertedLength = Math.Max(polygon.Style.StrokeWidth, polygonHalfWidth);
                break;
        }
        return TryDisplacementBound(item, maxConvertedLength, scalars, out bound);
    }

    /// <summary>
    /// stroke 的实际渲染状态与半宽 h（map 单位）：无 StrokeColor 或宽换算失败 ⇒ NotRendered
    /// （渲染器跳过该 paint，镜像语义）；收窄到 0.0 ⇒ Skia hairline，解析模型取
    /// 0.5/(Zoom×RenderScaling)（§2.1/§6 条目 4），常数非有限时 NumericallyUnsafe（fail closed）；
    /// 否则 w/2。
    /// </summary>
    private static SceneStrokeRenderState ResolveStroke(SceneStyle style, SceneHitQueryScalars scalars, out double halfWidth)
    {
        halfWidth = 0;
        if (style.StrokeColor is null)
            return SceneStrokeRenderState.NotRendered;
        if (!SceneHitGeometry.TryConvertDeviceLength(style.StrokeWidth, scalars.Zoom, scalars.RenderScaling, out var deviceWidth))
            return SceneStrokeRenderState.NotRendered;
        if (deviceWidth == 0f)
        {
            // Skia hairline：解析模型取 0.5/(Zoom×RenderScaling)（像素行为由像素夹具钉住，§6 条目 4）。
            var hairline = HairlineHalfWidthMapUnits(scalars.Zoom, scalars.RenderScaling);
            if (!double.IsFinite(hairline))
                return SceneStrokeRenderState.NumericallyUnsafe;
            halfWidth = hairline;
        }
        else
        {
            halfWidth = style.StrokeWidth / 2;
        }
        return SceneStrokeRenderState.Rendered;
    }

    /// <summary>
    /// 收窄位移界（N-01/N-02）：最大已转换 map 长度（marker 半径与 stroke 宽都计入）+
    /// 全部顶点的操作数界；无法建立 ⇒ fail closed。
    /// </summary>
    private static bool TryDisplacementBound(
        SceneContentItem item,
        double maxConvertedMapLength,
        SceneHitQueryScalars scalars,
        out double bound)
    {
        var vertices = new List<ScenePoint>();
        CollectVertices(item, vertices);
        var viewportMaxHalf = Math.Max(scalars.ViewportWidth, scalars.ViewportHeight) / 2;
        return SceneHitGeometry.TryNarrowingDisplacementBound(
            vertices, maxConvertedMapLength, viewportMaxHalf, scalars.Zoom, scalars.CameraX, scalars.CameraY, out bound);
    }

    private static SceneItemEvaluation NoCandidate(SceneContentItem item) => new(item, null, null);

    private static SceneItemEvaluation Failure(SceneContentItem item, SceneHitCandidateFailureCategory category, string detail)
        => new(item, null, new SceneHitCandidateFailure(item.ItemId, category, detail));

    /// <summary>「无事实」时的收窄裕度检查：排除判定只有在其裕度严格大于位移界时才可信。</summary>
    private static SceneItemEvaluation ExcludeWithMarginCheck(
        SceneContentItem item,
        double minExclusionMargin,
        double maxConvertedMapLength,
        SceneHitQueryScalars scalars)
    {
        if (!TryDisplacementBound(item, maxConvertedMapLength, scalars, out var displacementBound))
            return Failure(item, SceneHitCandidateFailureCategory.UnrepresentableBounds,
                "Narrowing operand bound (N-01) could not be established; failing closed.");
        if (minExclusionMargin <= displacementBound)
            return Failure(item, SceneHitCandidateFailureCategory.NarrowingMarginUnprovable,
                $"Exclusion margin {minExclusionMargin} ≤ narrowing displacement bound {displacementBound}; NoHit is not trustworthy (N-01/N-02).");
        return NoCandidate(item);
    }

    /// <summary>
    /// 距离分类前的非有限防护（§4.2：检测非有限中间量，绝不重解释为 0/外部/NoHit）：
    /// NaN ⇒ fail closed；+∞ 距离对有限远阈值 = 可证无事实（正常放行）；
    /// +∞ 距离对 +∞ 远阈值（h+T 自身溢出）= 闭比较不可判定 ⇒ fail closed。返回 null = 放行。
    /// </summary>
    private static SceneItemEvaluation? GuardDistanceClassification(
        SceneContentItem item, double distance, double farThreshold)
    {
        if (double.IsNaN(distance))
            return Failure(item, SceneHitCandidateFailureCategory.DistanceEvaluationFailed,
                "Distance core produced NaN; refusing to classify (§4.2).");
        if (double.IsPositiveInfinity(distance) && double.IsPositiveInfinity(farThreshold))
            return Failure(item, SceneHitCandidateFailureCategory.DistanceEvaluationFailed,
                "Distance and far threshold both exceed binary64; the inclusive comparison is undecidable (§4.2).");
        return null;
    }

    private static SceneItemEvaluation Candidate(SceneContentItem item, IReadOnlyList<SceneHitEvidence> evidence)
        => new(item, new SceneHitCandidate(item, evidence), null);

    // ---------- Point（V0.3 §2.1 六行风格表） ----------

    private static SceneItemEvaluation EvaluatePoint(
        ScenePointItem item,
        ScenePoint queryPoint,
        double tolerance,
        SceneHitQueryScalars scalars)
    {
        var style = item.Style;
        // 半径换算是任何 paint 的前提；失败 ⇒ 渲染器跳过整项 ⇒ 无候选（V0.3 §2.1 第一行前置条件）。
        if (!SceneHitGeometry.TryConvertDeviceLength(style.MarkerRadius, scalars.Zoom, scalars.RenderScaling, out _))
            return NoCandidate(item);

        var fillPainted = style.FillColor is not null;
        var strokeState = ResolveStroke(style, scalars, out var halfWidth);
        if (strokeState == SceneStrokeRenderState.NumericallyUnsafe)
            return Failure(item, SceneHitCandidateFailureCategory.ThresholdConversionFailed,
                "Hairline half-width 0.5/(Zoom·RenderScaling) is not finite.");
        var strokePainted = strokeState == SceneStrokeRenderState.Rendered;
        if (!fillPainted && !strokePainted)
            return NoCandidate(item); // nothing painted

        // 缩放核心：d = |P − C|（重缩放 +∞ = 可证无事实）。
        var vertices = new List<ScenePoint> { item.Position };
        var exponent = SceneHitGeometry.ComputeScaleExponent(queryPoint, vertices);
        var dx = SceneHitGeometry.ScaleDown(queryPoint.X, exponent) - SceneHitGeometry.ScaleDown(item.Position.X, exponent);
        var dy = SceneHitGeometry.ScaleDown(queryPoint.Y, exponent) - SceneHitGeometry.ScaleDown(item.Position.Y, exponent);
        var distance = SceneHitGeometry.RescaleDistance(SceneHitGeometry.ScaledDistance(dx, dy), exponent);
        var farThreshold = strokePainted
            ? style.MarkerRadius + halfWidth + tolerance
            : style.MarkerRadius + tolerance;
        var guard = GuardDistanceClassification(item, distance, farThreshold);
        if (guard is not null)
            return guard;

        var maxConvertedLength = Math.Max(
            style.MarkerRadius,
            strokePainted ? Math.Max(style.StrokeWidth, halfWidth) : 0);

        if (strokePainted)
        {
            var outer = style.MarkerRadius + halfWidth;
            if (fillPainted)
            {
                // fill+stroke：圆盘半径 r + w/2（或 r + hairline）。
                if (distance <= outer)
                {
                    var region = distance <= style.MarkerRadius
                        ? SceneHitRegion.MarkerFill
                        : SceneHitRegion.MarkerStrokeBand;
                    return Candidate(item, SingleEvidence(region, SceneHitClass.Exact, 0, distance,
                        region == SceneHitRegion.MarkerFill ? SceneHitEvidenceSource.Fill : SceneHitEvidenceSource.Stroke));
                }
                if (distance <= outer + tolerance)
                    return Candidate(item, SingleEvidence(SceneHitRegion.MarkerStrokeBand, SceneHitClass.Near, distance - outer, distance, SceneHitEvidenceSource.Stroke));
                return ExcludeWithMarginCheck(item, distance - (outer + tolerance), maxConvertedLength, scalars);
            }

            // stroke-only：环带 [max(0, r−h), r+h]；未绘制的内盘绝不是 Exact（R2-01）。
            var inner = Math.Max(0, style.MarkerRadius - halfWidth);
            if (inner <= distance && distance <= outer)
                return Candidate(item, SingleEvidence(SceneHitRegion.MarkerStrokeBand, SceneHitClass.Exact, 0, distance, SceneHitEvidenceSource.Stroke));
            if (distance < inner)
            {
                var gap = inner - distance;
                if (gap <= tolerance)
                    return Candidate(item, SingleEvidence(SceneHitRegion.MarkerStrokeBand, SceneHitClass.Near, gap, distance, SceneHitEvidenceSource.Stroke));
                return ExcludeWithMarginCheck(item, gap - tolerance, maxConvertedLength, scalars);
            }
            {
                var gap = distance - outer;
                if (gap <= tolerance)
                    return Candidate(item, SingleEvidence(SceneHitRegion.MarkerStrokeBand, SceneHitClass.Near, gap, distance, SceneHitEvidenceSource.Stroke));
                return ExcludeWithMarginCheck(item, gap - tolerance, maxConvertedLength, scalars);
            }
        }

        // fill-only：圆盘半径 r。
        if (distance <= style.MarkerRadius)
            return Candidate(item, SingleEvidence(SceneHitRegion.MarkerFill, SceneHitClass.Exact, 0, distance, SceneHitEvidenceSource.Fill));
        if (distance <= style.MarkerRadius + tolerance)
            return Candidate(item, SingleEvidence(SceneHitRegion.MarkerFill, SceneHitClass.Near, distance - style.MarkerRadius, distance, SceneHitEvidenceSource.Fill));
        return ExcludeWithMarginCheck(item, distance - (style.MarkerRadius + tolerance), maxConvertedLength, scalars);
    }

    // ---------- Line（V0.3 §2.2 capsule 足迹） ----------

    private static SceneItemEvaluation EvaluateLine(
        SceneLineItem item,
        ScenePoint queryPoint,
        double tolerance,
        SceneHitQueryScalars scalars)
    {
        var strokeState = ResolveStroke(item.Style, scalars, out var halfWidth);
        if (strokeState == SceneStrokeRenderState.NotRendered)
            return NoCandidate(item); // 无 stroke 或宽度换算失败 ⇒ 渲染器整项跳过
        if (strokeState == SceneStrokeRenderState.NumericallyUnsafe)
            return Failure(item, SceneHitCandidateFailureCategory.ThresholdConversionFailed,
                "Hairline half-width 0.5/(Zoom·RenderScaling) is not finite.");

        var vertices = new List<ScenePoint>();
        CollectVertices(item, vertices);
        var exponent = SceneHitGeometry.ComputeScaleExponent(queryPoint, vertices);

        var evidence = new List<SceneHitEvidence>();
        var minExclusionMargin = double.PositiveInfinity;
        var lineFarThreshold = halfWidth + tolerance; // 可为 +∞（h + T 溢出）
        for (var partIndex = 0; partIndex < item.Parts.Count; partIndex++)
        {
            var partDistance = PartDistance(item.Parts[partIndex], queryPoint, exponent); // +∞ 可证无事实
            var partGuard = GuardDistanceClassification(item, partDistance, lineFarThreshold);
            if (partGuard is not null)
                return partGuard;
            if (partDistance <= halfWidth)
            {
                evidence.Add(new SceneHitEvidence(SceneHitRegion.LineStrokeBand, SceneHitClass.Exact, 0, partDistance, SceneHitEvidenceSource.LineCapsule, partIndex));
                continue;
            }
            if (partDistance <= halfWidth + tolerance)
            {
                evidence.Add(new SceneHitEvidence(SceneHitRegion.LineStrokeBand, SceneHitClass.Near, partDistance - halfWidth, partDistance, SceneHitEvidenceSource.LineCapsule, partIndex));
                continue;
            }
            minExclusionMargin = Math.Min(minExclusionMargin, partDistance - (halfWidth + tolerance));
        }

        if (evidence.Count > 0)
            return Candidate(item, evidence);
        return ExcludeWithMarginCheck(item, minExclusionMargin, Math.Max(item.Style.StrokeWidth, halfWidth), scalars);
    }

    /// <summary>part 的最小段距离（缩放核心；重缩放溢出 = +∞ = 可证无事实）。</summary>
    private static double PartDistance(ScenePolyline part, ScenePoint queryPoint, int exponent)
    {
        var px = SceneHitGeometry.ScaleDown(queryPoint.X, exponent);
        var py = SceneHitGeometry.ScaleDown(queryPoint.Y, exponent);
        var min = double.PositiveInfinity;
        var vertices = part.Vertices;
        for (var i = 0; i + 1 < vertices.Count; i++)
        {
            var a = vertices[i];
            var b = vertices[i + 1];
            var scaled = SceneHitGeometry.ScaledPointSegmentDistance(
                px, py,
                SceneHitGeometry.ScaleDown(a.X, exponent), SceneHitGeometry.ScaleDown(a.Y, exponent),
                SceneHitGeometry.ScaleDown(b.X, exponent), SceneHitGeometry.ScaleDown(b.Y, exponent));
            var rescaled = SceneHitGeometry.RescaleDistance(scaled, exponent);
            if (double.IsNaN(rescaled) || rescaled < min) // NaN 不被 `<` 静默丢弃（§4.2）
                min = rescaled;
        }
        return min; // part 构造器保证 ≥ 2 顶点 ⇒ 至少一段
    }

    // ---------- Polygon（V0.3 §2.3：fill parity 与边界 stroke 独立） ----------

    private static SceneItemEvaluation EvaluatePolygon(
        ScenePolygonItem item,
        ScenePoint queryPoint,
        double tolerance,
        SceneHitQueryScalars scalars)
    {
        var style = item.Style;
        var fillPainted = style.FillColor is not null;
        var strokeState = ResolveStroke(style, scalars, out var halfWidth);
        if (strokeState == SceneStrokeRenderState.NumericallyUnsafe)
            return Failure(item, SceneHitCandidateFailureCategory.ThresholdConversionFailed,
                "Hairline half-width 0.5/(Zoom·RenderScaling) is not finite.");
        var strokePainted = strokeState == SceneStrokeRenderState.Rendered;
        if (!fillPainted && !strokePainted)
            return NoCandidate(item); // 构造器已禁止；防御性镜像

        var vertices = new List<ScenePoint>();
        CollectVertices(item, vertices);
        var exponent = SceneHitGeometry.ComputeScaleExponent(queryPoint, vertices);

        var evidence = new List<SceneHitEvidence>();
        var minExclusionMargin = double.PositiveInfinity;
        var polygonFarThreshold = tolerance + (strokePainted ? halfWidth : 0); // 可为 +∞
        for (var elementIndex = 0; elementIndex < item.Polygons.Count; elementIndex++)
        {
            var polygon = item.Polygons[elementIndex];
            var ringDistance = RingDistance(polygon, queryPoint, exponent); // +∞ 可证无事实
            var ringGuard = GuardDistanceClassification(item, ringDistance, polygonFarThreshold);
            if (ringGuard is not null)
                return ringGuard;

            var fillHit = fillPainted && EvenOddContains(polygon, queryPoint, exponent);
            var strokeHit = strokePainted && ringDistance <= halfWidth;

            if (fillHit)
            {
                // fill 事实不需要小距离（N1）：环距不可表示时边界距离记 null（绝不 ±∞）。
                var boundary = double.IsFinite(ringDistance) ? ringDistance : (double?)null;
                evidence.Add(new SceneHitEvidence(SceneHitRegion.PolygonFill, SceneHitClass.Exact, 0, boundary, SceneHitEvidenceSource.Fill, elementIndex));
                continue;
            }
            if (strokeHit)
            {
                evidence.Add(new SceneHitEvidence(SceneHitRegion.PolygonBoundaryStrokeBand, SceneHitClass.Exact, 0, ringDistance, SceneHitEvidenceSource.Stroke, elementIndex));
                continue;
            }
            if (ringDistance == 0 && fillPainted)
            {
                // fill-only 边界点：闭区域约定 Exact fill（V0.1 §5.4.4；parity 在此不背书）。
                evidence.Add(new SceneHitEvidence(SceneHitRegion.PolygonFill, SceneHitClass.Exact, 0, 0.0, SceneHitEvidenceSource.Fill, elementIndex));
                continue;
            }

            var footprintDistance = strokePainted ? Math.Max(0, ringDistance - halfWidth) : ringDistance;
            if (footprintDistance > 0 && footprintDistance <= tolerance)
            {
                // Near：邻近绘制面为 fill（fill 在绘）或边界 stroke（stroke-only）。
                evidence.Add(new SceneHitEvidence(
                    fillPainted ? SceneHitRegion.PolygonFill : SceneHitRegion.PolygonBoundaryStrokeBand,
                    SceneHitClass.Near,
                    footprintDistance,
                    double.IsFinite(ringDistance) ? ringDistance : null,
                    fillPainted ? SceneHitEvidenceSource.Fill : SceneHitEvidenceSource.Stroke,
                    elementIndex));
                continue;
            }
            minExclusionMargin = Math.Min(minExclusionMargin, footprintDistance - tolerance);
        }

        if (evidence.Count > 0)
            return Candidate(item, evidence);
        var maxConvertedLength = strokePainted ? Math.Max(style.StrokeWidth, halfWidth) : 0;
        return ExcludeWithMarginCheck(item, minExclusionMargin, maxConvertedLength, scalars);
    }

    /// <summary>
    /// EvenOdd parity（per element，全部环；&lt;3 顶点的环防御性跳过——与 renderer 路径一致）。
    /// 精确谓词：缩放过滤 + BigInteger 兜底（V0.3 §10.2 条目 5）。
    /// </summary>
    private static bool EvenOddContains(ScenePolygonRings polygon, ScenePoint queryPoint, int exponent)
    {
        var crossings = 0;
        foreach (var ring in polygon.Rings)
        {
            var vertices = ring.Vertices;
            if (vertices.Count < 3)
                continue;
            for (var i = 0; i < vertices.Count; i++)
            {
                if (SceneHitGeometry.EdgeCrossesHorizontalRay(vertices[i], vertices[(i + 1) % vertices.Count], queryPoint, exponent))
                    crossings++;
            }
        }
        return (crossings & 1) == 1;
    }

    /// <summary>element 全部环（含闭合边）的最小边界距离（缩放核心；重缩放溢出 = +∞）。</summary>
    private static double RingDistance(ScenePolygonRings polygon, ScenePoint queryPoint, int exponent)
    {
        var min = double.PositiveInfinity;
        foreach (var ring in polygon.Rings)
        {
            var vertices = ring.Vertices;
            if (vertices.Count < 3)
                continue;
            for (var i = 0; i < vertices.Count; i++)
            {
                var a = vertices[i];
                var b = vertices[(i + 1) % vertices.Count]; // 含隐式闭合边
                var scaled = SceneHitGeometry.ScaledPointSegmentDistance(
                    SceneHitGeometry.ScaleDown(queryPoint.X, exponent), SceneHitGeometry.ScaleDown(queryPoint.Y, exponent),
                    SceneHitGeometry.ScaleDown(a.X, exponent), SceneHitGeometry.ScaleDown(a.Y, exponent),
                    SceneHitGeometry.ScaleDown(b.X, exponent), SceneHitGeometry.ScaleDown(b.Y, exponent));
                var rescaled = SceneHitGeometry.RescaleDistance(scaled, exponent);
                if (double.IsNaN(rescaled) || rescaled < min) // NaN 不被 `<` 静默丢弃（§4.2）
                    min = rescaled;
            }
        }
        return min;
    }

    private static IReadOnlyList<SceneHitEvidence> SingleEvidence(
        SceneHitRegion region, SceneHitClass classification, double footprintDistance, double boundaryDistance, SceneHitEvidenceSource source)
        => new[] { new SceneHitEvidence(region, classification, footprintDistance, boundaryDistance, source, -1) };
}
