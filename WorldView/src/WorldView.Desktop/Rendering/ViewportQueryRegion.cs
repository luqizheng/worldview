using System;
using System.Collections.Immutable;
using WorldView.Presentation.Scene;

namespace WorldView.Desktop.Rendering;

/// <summary>
/// PRA-03 G2 保守视口查询区域推导（Desktop Rendering 边界）。
///
/// 契约：
/// - 输入只使用捕获的不可变 <see cref="ViewportFrameInput"/>，绝不读取可变 ViewModel 状态。
/// - 用 <see cref="ViewportTransform.ScreenToWorld"/> 对视口四个角逆变换，
///   由四个 map-space 点构成保守 AABB（当前 transform 只有 pan + uniform zoom、
///   无 rotation input；不增加 synthetic rotation 参数或 rotation assertion，
///   四角推导形式在未来的旋转扩展下仍保持保守）。
/// - AA guard：ε = 1 / (Zoom × RenderScaling)，把 device pixel 剪影换算回 map-space
///   的最小保守边距（RenderBounds 已含 marker/stroke footprint，仅此一个 guard）。
/// - 数值安全：Width/Height/CameraX/CameraY/Zoom/RenderScaling、Zoom × RenderScaling、
///   四角逆变换结果与 bounds 扩展结果全部校验；任何不能安全表示的视口查询矩形
///   一律 fail-open（<see cref="SelectVisibleCandidates"/> 返回全部索引候选），
///   绝不因 NaN / Infinity / overflow / underflow 产生 false negative。
///   只保留这一个 fail-open 行为，不做多层 fallback。
/// - FIX-01：索引缺失或不与当前 Snapshot 绑定时，同样走单一 fail-open 路径——
///   从当前 Snapshot 提取全部合格内容候选，索引缺失/不匹配只降低查询效率，
///   绝不导致当前 Snapshot 的合法候选消失。
/// - 不增加第二套 camera transform；不接入生产 Renderer / Binding（G5 的工作）。
/// </summary>
internal static class ViewportQueryRegion
{
    /// <summary>
    /// 尝试由捕获帧推导保守可见 map-space 区域（含 AA guard）。
    /// 返回 false 表示区域不能安全表示，调用方必须 fail-open。
    /// </summary>
    public static bool TryComputeVisibleMapBounds(in ViewportFrameInput frame, out SceneBounds bounds)
    {
        bounds = SceneBounds.Empty;

        if (!double.IsFinite(frame.Width) || frame.Width < 0)
            return false;
        if (!double.IsFinite(frame.Height) || frame.Height < 0)
            return false;
        if (!double.IsFinite(frame.CameraX) || !double.IsFinite(frame.CameraY))
            return false;
        if (!double.IsFinite(frame.Zoom) || frame.Zoom <= 0)
            return false;
        if (!double.IsFinite(frame.RenderScaling) || frame.RenderScaling <= 0)
            return false;

        // device pixels per map unit；溢出/下溢/非正都不可安全换算。
        var devicePixelsPerMapUnit = frame.Zoom * frame.RenderScaling;
        if (!double.IsFinite(devicePixelsPerMapUnit) || devicePixelsPerMapUnit <= 0)
            return false;

        // AA guard：一个 device pixel 折算到 map-space 的保守边距。
        var antialiasGuard = 1.0 / devicePixelsPerMapUnit;
        if (!double.IsFinite(antialiasGuard) || antialiasGuard < 0)
            return false;

        var transform = new ViewportTransform(
            new ViewportCamera(frame.CameraX, frame.CameraY, frame.Zoom),
            frame.Width,
            frame.Height);

        double minX = 0, minY = 0, maxX = 0, maxY = 0;
        var first = true;
        for (var cornerIndex = 0; cornerIndex < 4; cornerIndex++)
        {
            var corner = cornerIndex switch
            {
                0 => new ViewportLogicalPixel(0, 0),
                1 => new ViewportLogicalPixel(frame.Width, 0),
                2 => new ViewportLogicalPixel(0, frame.Height),
                _ => new ViewportLogicalPixel(frame.Width, frame.Height),
            };
            ScenePoint world;
            try
            {
                // ScreenToWorld 对非有限输入/结果抛出（含逆变换溢出到 Infinity 的情况）。
                world = transform.ScreenToWorld(corner);
            }
            catch (ArgumentOutOfRangeException)
            {
                return false;
            }

            if (!double.IsFinite(world.X) || !double.IsFinite(world.Y))
                return false;

            if (first)
            {
                minX = maxX = world.X;
                minY = maxY = world.Y;
                first = false;
            }
            else
            {
                minX = Math.Min(minX, world.X);
                minY = Math.Min(minY, world.Y);
                maxX = Math.Max(maxX, world.X);
                maxY = Math.Max(maxY, world.Y);
            }
        }

        try
        {
            // Expand 用 BitDecrement/BitIncrement 做保守外扩；坐标溢出为非有限时抛出。
            bounds = SceneBounds.FromCorners(minX, minY, maxX, maxY).Expand(antialiasGuard);
        }
        catch (ArgumentOutOfRangeException)
        {
            return false;
        }

        return double.IsFinite(bounds.MinX) && double.IsFinite(bounds.MinY)
            && double.IsFinite(bounds.MaxX) && double.IsFinite(bounds.MaxY);
    }

    /// <summary>
    /// 视口候选选择入口（PRA-03 G2 FIX-01）：
    /// - 当前 Frame 无 Snapshot → 返回空集合（没有可服务的内容）。
    /// - 索引存在且绑定当前 Snapshot 对象引用 → 正常路径：区域可安全推导时返回
    ///   inclusive AABB 命中的候选（稳定 ItemId 顺序）；不能安全推导时返回全部索引候选。
    ///   精确快照身份校验仍由 <see cref="SnapshotSpatialIndex"/> 内部严格执行。
    /// - 索引缺失（null）或与当前 Snapshot 不匹配（包括同 SCID 不同实例）→ 单一
    ///   Fail-Open：从**当前 Frame Snapshot**直接返回全部合格内容候选
    ///   （<see cref="SnapshotSpatialIndex.GetEligibleEntries"/>，资格规则与索引构建一致）。
    ///   绝不引用旧 Snapshot 的对象；索引缺失或不匹配只降低查询效率，不丢失合法候选。
    /// </summary>
    public static IReadOnlyList<SnapshotSpatialIndexEntry> SelectVisibleCandidates(
        SnapshotSpatialIndex? index, in ViewportFrameInput frame)
    {
        var snapshot = frame.Snapshot;
        if (snapshot is null)
            return ImmutableArray<SnapshotSpatialIndexEntry>.Empty;

        if (index is not null && ReferenceEquals(index.SourceSnapshot, snapshot))
        {
            if (TryComputeVisibleMapBounds(frame, out var region))
                return index.Query(snapshot, region);

            // 唯一 fail-open 行为：返回全部索引候选。
            return index.QueryAll(snapshot);
        }

        // 索引缺失或不匹配当前 Snapshot（含同 SCID 不同实例）→ Fail-Open：
        // 直接从当前 Snapshot 提取全部合格候选，绝不使用旧索引 / 旧 Snapshot 的条目。
        return SnapshotSpatialIndex.GetEligibleEntries(snapshot);
    }
}
