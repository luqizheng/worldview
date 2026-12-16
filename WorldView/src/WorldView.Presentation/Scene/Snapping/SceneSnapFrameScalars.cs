using System;

namespace WorldView.Presentation.Scene.Snapping;

/// <summary>
/// 一次捕获帧的纯数据标量（Presentation 侧副本；Desktop 帧类型不进入 Presentation）。
/// 全部值来自同一次捕获的不可变帧（合同 §2.3：同一捕获帧内完成换算——无混合帧计算）。
/// RenderScaling 刻意不在其中：G4 容差与排序距离只活在逻辑像素空间，DPI 只在
/// 渲染边界出现（合同 §2.4）。
/// </summary>
public sealed record SceneSnapFrameScalars
{
    public double Zoom { get; }
    public double CameraX { get; }
    public double CameraY { get; }
    public double Width { get; }
    public double Height { get; }

    public SceneSnapFrameScalars(double zoom, double cameraX, double cameraY, double width, double height)
    {
        if (!double.IsFinite(zoom) || zoom <= 0)
            throw new ArgumentOutOfRangeException(nameof(zoom), "Zoom must be finite and positive.");
        if (!double.IsFinite(cameraX) || !double.IsFinite(cameraY))
            throw new ArgumentOutOfRangeException(nameof(cameraX), "Camera center must be finite.");
        if (!double.IsFinite(width) || !double.IsFinite(height))
            throw new ArgumentOutOfRangeException(nameof(width), "Viewport dimensions must be finite.");
        Zoom = zoom;
        CameraX = cameraX;
        CameraY = cameraY;
        Width = width;
        Height = height;
    }
}
