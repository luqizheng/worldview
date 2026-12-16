using System;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Scene.Snapping;

namespace WorldView.Desktop.Rendering;

/// <summary>
/// PRA-03 G4 帧绑定 snap proposal 查询入口（Desktop 内部适配层；合同 v0.4 §2/§4–§8）。
///
/// Desktop 只负责帧捕获与帧守卫，引擎语义全部在 Presentation
/// <see cref="SceneSnapQuery"/>（G4 归 Spatial Presentation / Map Engine 所有）：
///
/// - 捕获语义与 G3 一致（D-3 A′）：入口经 <see cref="MapViewportBinding.CaptureFrame"/>
///   （唯一捕获点）取一个最新完整不可变帧；事件时最新帧近似，不承诺 compositor
///   已呈现。新鲜性由结果信封的完整身份字段交给消费方校验（§7）。
/// - 帧字段守卫镜像 renderer（宽/高/zoom/相机非有限或非法 ⇒ InvalidFrameFields；
///   demo 帧不画正式内容 ⇒ InvalidFrameFields）。
/// - RenderScaling 刻意不参与任何 G4 换算（§2.4：DPI 只在逻辑/设备渲染边界出现）。
/// - 空态帧（null 快照）＝渲染器只画背景 ⇒ 合法 NoCandidate（§9 空场景情形）。
/// - 无 UI 手势接线；proposal 仅为临时建议，不进入 Domain/持久化/项目文件格式。
/// </summary>
internal static class ViewportSnapQuery
{
    /// <summary>
    /// 指针事件入口：在调用点捕获最新完整不可变帧并立即评估。
    /// </summary>
    /// <param name="binding">视口绑定（捕获边界）。</param>
    /// <param name="index">G2 快照空间索引（可 null；缺失/不匹配按其身份契约 fail-open）。</param>
    /// <param name="pointer">视口相对逻辑像素指针位置（DIP）。</param>
    /// <param name="toleranceLogicalPixels">逻辑像素 snap 容差；必须有限且 &gt; 0（§6）。</param>
    /// <param name="policy">显式 snap 策略（版本 + 启用 kinds；§4）。</param>
    /// <exception cref="ArgumentException">InvalidRequest：指针坐标非有限、容差非有限或 ≤ 0、
    /// policy 为 null、policy 版本不受引擎支持或启用 kinds 为空（API 契约违约；§4）。</exception>
    public static SceneSnapQueryResult Query(
        MapViewportBinding binding,
        SnapshotSpatialIndex? index,
        ViewportLogicalPixel pointer,
        double toleranceLogicalPixels,
        SceneSnapPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(binding);
        // A′ 捕获：一次同步值拷贝，捕获后立即使用同一帧。
        var frame = binding.CaptureFrame();
        return Query(in frame, index, pointer, toleranceLogicalPixels, policy);
    }

    /// <summary>帧绑定核心：消费已捕获的帧（身份回声与评估一致使用该帧）。</summary>
    /// <exception cref="ArgumentException">InvalidRequest（同上；§4）。</exception>
    public static SceneSnapQueryResult Query(
        in ViewportFrameInput frame,
        SnapshotSpatialIndex? index,
        ViewportLogicalPixel pointer,
        double toleranceLogicalPixels,
        SceneSnapPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);
        // G4-IR-03：policy 校验（null/版本/kinds）必须先于全部帧守卫与空态提前返回——
        // 否则不支持的版本会经 malformed/demo/null-snapshot 分支以 Indeterminate/
        // NoCandidate「成功」返回，绕过 InvalidRequest/ArgumentException 契约。
        // 校验入口与 Presentation 核心共享（EnsureValidForEngine），两侧不漂移。
        policy.EnsureValidForEngine();
        if (!double.IsFinite(pointer.X) || !double.IsFinite(pointer.Y))
            throw new ArgumentException("Pointer position must be finite.", nameof(pointer));
        if (!double.IsFinite(toleranceLogicalPixels) || toleranceLogicalPixels <= 0)
            throw new ArgumentException("Snap tolerance must be finite and positive.", nameof(toleranceLogicalPixels));

        var pointerLogical = new SceneSnapLogicalPointer(pointer.X, pointer.Y);
        var snapshot = frame.Snapshot;
        var generation = frame.ViewportGeneration;

        // —— 帧字段守卫（镜像 renderer DrawSnapshotContent 的宽/高/zoom 守卫；
        //    相机非有限时 ViewportTransform 会 AOORE——同属 InvalidFrameFields）——
        if (!double.IsFinite(frame.Width) || frame.Width <= 0
            || !double.IsFinite(frame.Height) || frame.Height <= 0
            || !double.IsFinite(frame.Zoom) || frame.Zoom <= 0
            || !double.IsFinite(frame.CameraX) || !double.IsFinite(frame.CameraY))
            return SceneSnapQueryResult.Indeterminate(snapshot, generation, policy.Version, policy.EnabledKinds,
                pointerLogical, null, toleranceLogicalPixels, frame.Zoom,
                SceneSnapIndeterminateReason.InvalidFrameFields,
                new[] { new SceneSnapCandidateFailure(string.Empty, SceneSnapFailureCategory.UnrepresentableProjection, "Frame width/height/zoom/camera would fail renderer guards; the captured frame is malformed and cannot answer safely.") });
        if (frame.DemoScene is not null)
            return SceneSnapQueryResult.Indeterminate(snapshot, generation, policy.Version, policy.EnabledKinds,
                pointerLogical, null, toleranceLogicalPixels, frame.Zoom,
                SceneSnapIndeterminateReason.InvalidFrameFields,
                new[] { new SceneSnapCandidateFailure(string.Empty, SceneSnapFailureCategory.UnrepresentableProjection, "Demo-scene frame draws transient fixture content, not formal snapshot content; a formal snap query cannot answer safely.") });

        var scalars = new SceneSnapFrameScalars(frame.Zoom, frame.CameraX, frame.CameraY, frame.Width, frame.Height);

        // 空态帧（渲染器只画背景）：无可吸附内容 ⇒ 合法 NoCandidate（§9 空场景情形）。
        if (snapshot is null)
            return SceneSnapQueryResult.NoCandidate(null, generation, policy.Version, policy.EnabledKinds,
                pointerLogical, null, toleranceLogicalPixels, frame.Zoom);

        return SceneSnapQuery.Query(snapshot, generation, index, scalars, pointerLogical, toleranceLogicalPixels, policy);
    }
}
