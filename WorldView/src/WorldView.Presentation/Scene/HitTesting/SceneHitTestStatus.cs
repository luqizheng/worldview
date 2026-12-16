using System;

namespace WorldView.Presentation.Scene.HitTesting;

/// <summary>查询级结果状态（G3 V0.3 §4.3 / V0.1 §4.3）。</summary>
public enum SceneHitTestStatus
{
    /// <summary>存在一个或多个已排序候选。</summary>
    Candidates,

    /// <summary>每个合格候选都成功评估且无一命中。仅在全部候选评估成功后才允许（V0.3 §4.3 规则 7）。</summary>
    NoHit,

    /// <summary>查询无法安全产出可选答案；绝不暴露部分可选候选（V0.3 §4.3）。</summary>
    Indeterminate,
}

/// <summary>Exact / Near 分类（闭区间语义；Exact ⇔ FootprintDistance == 0）。</summary>
public enum SceneHitClass
{
    /// <summary>查询点位于真实绘制 footprint 之上。</summary>
    Exact,

    /// <summary>查询点在 footprint 之外但位于交互容差内。</summary>
    Near,
}

/// <summary>
/// 命中的真实绘制足迹区域（V0.3 §2.1 权威：region 键定实际绘制的分量，
/// 不影响距离或排序；枚举声明顺序即代表性证据选择的固定序数，见 §2.4 规则 3）。
/// </summary>
public enum SceneHitRegion
{
    /// <summary>Point：实际绘制的 fill 圆盘内（含边界）。</summary>
    MarkerFill,

    /// <summary>Point：实际绘制的 stroke 圆环带（stroke-only 时包括内孔一侧的 Near 证据）。</summary>
    MarkerStrokeBand,

    /// <summary>Polygon：单个 element 的 EvenOdd 填充内部（含 fill-only 边界点约定）。</summary>
    PolygonFill,

    /// <summary>Polygon：实际渲染的边界 stroke 带（含洞边内侧与外环外侧）。</summary>
    PolygonBoundaryStrokeBand,

    /// <summary>Line：round-cap/round-join capsule 带内。</summary>
    LineStrokeBand,
}

/// <summary>证据来源的绘制操作（V0.3 §2.4：fill、stroke 或 line capsule）。</summary>
public enum SceneHitEvidenceSource
{
    /// <summary>来自实际绘制的 fill（点标记圆盘 / polygon EvenOdd 填充）。</summary>
    Fill,

    /// <summary>来自实际渲染的 stroke（点圆环带 / polygon 边界带）。</summary>
    Stroke,

    /// <summary>来自 line 的 round-cap/round-join stroke capsule。</summary>
    LineCapsule,
}

/// <summary>
/// 查询无法可靠评估的原因（V0.3 §4.3 取代 V0.1 的 frame-only 模型；
/// V0.1 的保留型 <c>FootprintNotRepresentable</c> 按 V0.3 §4.3 移除）。
/// </summary>
public enum SceneHitIndeterminateReason
{
    /// <summary>renderer 帧守卫会失败的帧字段（宽/高/zoom 非有限或非正；含 demo 帧——正式内容未被绘制）。</summary>
    InvalidFrameFields,

    /// <summary>非有限指针/世界坐标——API 契约违反路径（调用层以 ArgumentException 拒绝；成员保留为诊断回声）。</summary>
    InvalidQueryPoint,

    /// <summary>ScreenToWorld / WorldToScreen 抛出 ArgumentOutOfRangeException（含逆变换溢出到非有限）。</summary>
    FrameTransformFailure,

    /// <summary>逻辑像素容差换算溢出到 +∞（V0.3 §10.2 条目 4：绝不钳制——无限容差会把一切判为 Near）。</summary>
    ToleranceNotRepresentable,

    /// <summary>查询点 ± 容差的查询矩形不可表示（V0.3 §10.5 N7）。</summary>
    UnrepresentableQueryBounds,

    /// <summary>任一合格项的 RenderBounds 逃逸可变换世界窗口（V0.3 §10.1：renderer 的 Draw 会 AOORE 并清空整帧）。</summary>
    RendererTransformFailure,

    /// <summary>任一可能影响查询的候选无法可靠评估（V0.3 §4.3 规则 1；成功候选不得掩盖失败候选）。</summary>
    CandidateEvaluationFailure,
}

/// <summary>
/// 候选级失败类别（V0.3 §4.3：距离评估、parity/定向、阈值换算、不可表示界限）。
/// V1 三个几何族在 §10.2 实例化下本应不可达——这些路径是防御性 fail-closed 出口，
/// 每条都有独立测试（任务 §5.3 / N-01、N-02 防护）。
/// </summary>
public enum SceneHitCandidateFailureCategory
{
    /// <summary>距离核心无法可靠判定（数值歧义；不得改判为 NoHit）。</summary>
    DistanceEvaluationFailed,

    /// <summary>多边形 parity/定向无法精确判定。</summary>
    PolygonParityFailed,

    /// <summary>阈值算术不可表示（如 hairline 半宽 0.5/(Zoom·RenderScaling) 溢出为非有限）。</summary>
    ThresholdConversionFailed,

    /// <summary>操作数/界限不可建立（N-01：变换操作数界限无法建立时 fail closed）。</summary>
    UnrepresentableBounds,

    /// <summary>排除判定裕度 ≤ 收窄位移界（N-01/N-02：在超出 Domain A/B 的收窄误差下，"不命中"不可信）。</summary>
    NarrowingMarginUnprovable,
}
