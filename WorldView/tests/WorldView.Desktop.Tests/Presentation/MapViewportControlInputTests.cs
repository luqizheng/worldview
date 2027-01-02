using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using WorldView.Application.Sessions;
using WorldView.Desktop.Rendering;
using WorldView.Presentation.Scene;
using Xunit;

namespace WorldView.Desktop.Tests.Presentation;

/// <summary>
/// WP-30C 桌面 GUI 验收（输入级，Avalonia Headless 平台）：
/// 事件经真实输入管线（headless 指针设备 → 直接路由）进入
/// <see cref="MapViewportControl"/>，相机状态经 <see cref="MapViewportBinding.Camera"/>
/// 观察——覆盖人工验收清单的可自动化部分：
/// 1. 右键拖动 → 视口相机随鼠标移动（Pan 语义）；移动距离达到 5 DIP 才激活
///    （WP-30C-INPUT-PAN-RIGHT-02 拖动阈值），死区内移动与右键单击不改相机，
///    激活点起算连续平移、无坐标跳变。
/// 2. 滚轮缩放 → 鼠标指向的世界位置保持不动（ZoomAt 锚点语义）。
/// 3. 窗口尺寸 / 显示缩放（RenderScaling）变化 → 坐标变换仍正确。
/// 4. 焦点切换 / Detach → 拖动取消、指针捕获释放（OS 级"切换工作区"的控件侧
///    事件路径：LostFocus / DetachedFromVisualTree / CaptureLost）。
/// 5. 松开右键 → 拖动立即结束。
/// 6. 中键 / 左键拖动不改变相机（WP-30C-INPUT-PAN-RIGHT-01：平移键=右键，中键
///    不再触发平移）。
/// 7. 右键单击与拖动全程不触发 <c>ContextRequested</c>（不弹上下文菜单；Avalonia
///    以右键释放的未处理事件合成该请求）。
/// 8. 混合按键（WP-30C-INPUT-PAN-RIGHT-02 P2-02）：右键平移中按住左键、释放右键
///    ——Avalonia 12.1.6 管线在仍有按键按住时<b>不产生</b> PointerReleased
///    （MouseDevice 按 ButtonCount 分流），平移持续到全部按键释放，结束唯一释放
///    事件被 Handled，不弹上下文菜单。测试用显式 RawInputModifiers 复现真实
///    平台的多键 modifiers 语义（headless 缺省 modifiers=None 时各键独立）。
///
/// 实现说明：不经 <c>Avalonia.Headless.XUnit</c> 集成包（其当前版本仅兼容
/// xunit.v3.extensibility.core 3.x，与本测试项目 xunit.v3 4.0.3 的
/// <c>TestIntrospectionHelper.GetTestCaseDetails</c> 签名不兼容），直接使用
/// <see cref="HeadlessUnitTestSession"/>：每个测试体经
/// <see cref="HeadlessUnitTestSession.Dispatch(Action, CancellationToken)"/>
/// 派发到 headless UI 线程执行，保持与集成包相同的执行语义。
///
/// OS 级真机行为（真实硬件右键/中键、Alt-Tab、工作区切换、系统 DPI 设置）仍属人工
/// 验收范围；headless 证据覆盖的是控件对这些系统事件所走代码路径的正确响应。
/// </summary>
public class MapViewportControlInputTests
{
    /// <summary>拖动精度断言的小数位（double 比较容差）。</summary>
    private const int _precision = 10;

    /// <summary>
    /// 程序集共享的 headless 测试会话（读 <see cref="AvaloniaTestApplicationAttribute"/>
    /// 指向的 <see cref="Testing.HeadlessTestAppBuilder"/> 装配 headless 平台）。
    /// Lazy + ExecutionAndPublication：并发首访只初始化一次（配合程序集级
    /// DisableTestParallelization 双重防护）。
    /// </summary>
    private static readonly Lazy<HeadlessUnitTestSession> _session =
        new(
            () => HeadlessUnitTestSession.GetOrStartForAssembly(typeof(MapViewportControlInputTests).Assembly),
            LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>
    /// 验收 1 + 5：右键拖动移动相机（位移 = 像素差 / 缩放，方向相反）；
    /// 越过 5 DIP 阈值才激活，激活瞬间相机不变（死区位移被丢弃、无跳变）；
    /// 松开右键后拖动立即结束（后续移动不再改变相机）。
    /// </summary>
    [Fact]
    public Task RightDrag_PansCamera_AndReleaseEndsDrag() => RunOnHeadlessUiThread(() =>
    {
        using var host = ViewportHost.Create();
        host.Show();
        Dispatcher.UIThread.RunJobs();

        // 右键按下：先死区内小位移（2 DIP），相机不得变化。
        host.MouseDown(new Point(400, 300), MouseButton.Right);
        host.MouseMove(new Point(402, 300));
        Assert.Equal(0, host.Binding.Camera.CenterX, _precision);
        Assert.Equal(0, host.Binding.Camera.CenterY, _precision);

        // 大位移越过阈值（距离 ≈36 DIP）→ 正式激活；激活这一步不改相机。
        host.MouseMove(new Point(430, 320));
        Assert.Equal(0, host.Binding.Camera.CenterX, _precision);
        Assert.Equal(0, host.Binding.Camera.CenterY, _precision);

        // 激活后连续平移：增量从激活点起算（delta = (30,30)），相机反向移动。
        host.MouseMove(new Point(460, 350));
        Assert.Equal(-30, host.Binding.Camera.CenterX, _precision);
        Assert.Equal(-30, host.Binding.Camera.CenterY, _precision);
        Assert.Equal(1, host.Binding.Camera.Zoom, _precision);

        // 验收 5：松开右键后移动立即不再生效。
        host.MouseUp(new Point(460, 350), MouseButton.Right);
        host.MouseMove(new Point(520, 410));
        Assert.Equal(-30, host.Binding.Camera.CenterX, _precision);
        Assert.Equal(-30, host.Binding.Camera.CenterY, _precision);
    });

    /// <summary>
    /// 验收 1（WP-30C-INPUT-PAN-RIGHT-02 P2-01）：移动恰好 5 DIP 即激活平移；
    /// 激活那一步相机不变（无跳变），后续移动连续（每步全量 delta 生效）；
    /// 释放后停止。
    /// </summary>
    [Fact]
    public Task RightDrag_AtExactThreshold_ActivatesWithoutJump_ThenContinues() =>
        RunOnHeadlessUiThread(() =>
    {
        using var host = ViewportHost.Create();
        host.Show();
        Dispatcher.UIThread.RunJobs();

        // 距离恰好 5 DIP（欧氏）：达到阈值 → 激活；此步不应用位移。
        host.MouseDown(new Point(400, 300), MouseButton.Right);
        host.MouseMove(new Point(405, 300));
        Assert.Equal(0, host.Binding.Camera.CenterX, _precision);

        // 激活后第一步：delta = (2,0) → 相机 -2（从激活点连续起算，无跳变补差）。
        host.MouseMove(new Point(407, 300));
        Assert.Equal(-2, host.Binding.Camera.CenterX, _precision);

        host.MouseMove(new Point(412, 300));
        Assert.Equal(-7, host.Binding.Camera.CenterX, _precision);

        host.MouseUp(new Point(412, 300), MouseButton.Right);
        host.MouseMove(new Point(430, 300));
        Assert.Equal(-7, host.Binding.Camera.CenterX, _precision);
    });

    /// <summary>
    /// 验收 1（P2-01）：死区内移动（2 DIP）+ 释放 = 右键单击/微动，相机完全不变化。
    /// </summary>
    [Fact]
    public Task RightClick_BelowThreshold_DoesNotChangeCamera() => RunOnHeadlessUiThread(() =>
    {
        using var host = ViewportHost.Create();
        host.Show();
        Dispatcher.UIThread.RunJobs();

        host.MouseDown(new Point(400, 300), MouseButton.Right);
        host.MouseMove(new Point(402, 300)); // 2 DIP < 5 DIP 阈值
        host.MouseUp(new Point(402, 300), MouseButton.Right);
        host.MouseMove(new Point(500, 400));

        Assert.Equal(0, host.Binding.Camera.CenterX, _precision);
        Assert.Equal(0, host.Binding.Camera.CenterY, _precision);
        Assert.Equal(1, host.Binding.Camera.Zoom, _precision);
    });

    /// <summary>
    /// 验收 8（WP-30C-INPUT-PAN-RIGHT-02 P2-02，混合按键）：右键平移中按下左键、
    /// 再释放右键（左键仍按住）——Avalonia 12.1.6 管线在仍有按键按住时不产生
    /// PointerPressed/PointerReleased（MouseDevice 按 ButtonCount 分流，已核实），
    /// 因此平移持续到最后一枚键释放才结束，全程不触发 ContextRequested。
    /// 用显式 RawInputModifiers 复现真实平台的多键 modifiers（headless 缺省
    /// modifiers=None 会把各键当作独立按下/释放）。
    /// </summary>
    [Fact]
    public Task RightDrag_MixedButtons_PanContinuesUntilAllButtonsReleased() =>
        RunOnHeadlessUiThread(() =>
    {
        using var host = ViewportHost.Create();
        host.Show();
        Dispatcher.UIThread.RunJobs();

        var contextRequested = false;
        host.AddHandler(
            Control.ContextRequestedEvent,
            (_, _) => contextRequested = true,
            RoutingStrategies.Bubble);

        // 右键按下 + 越过阈值 + 平移两步：Center = (-4, 0)。
        host.MouseDown(new Point(400, 300), MouseButton.Right);
        host.MouseMove(new Point(406, 300)); // 6 DIP ≥ 5 → 激活，相机不变
        host.MouseMove(new Point(408, 300)); // delta 2 → -2
        host.MouseMove(new Point(410, 300)); // delta 2 → -4
        Assert.Equal(-4, host.Binding.Camera.CenterX, _precision);

        // 右键按住时按下左键（modifiers 带两键 → 管线 ButtonCount=2 → 只发 Move，
        // 不产生 PointerPressed）：控件不受影响，手势保持。
        host.MouseDown(new Point(410, 300), MouseButton.Left,
            RawInputModifiers.LeftMouseButton | RawInputModifiers.RightMouseButton);
        Assert.Equal(-4, host.Binding.Camera.CenterX, _precision);

        // 移动仍连续平移。
        host.MouseMove(new Point(412, 300));
        Assert.Equal(-6, host.Binding.Camera.CenterX, _precision);

        // 释放右键（左键仍按住 → ButtonCount=1 → 只发 Move，不产生 PointerReleased）：
        // 平移状态必须继续。
        host.MouseUp(new Point(412, 300), MouseButton.Right,
            RawInputModifiers.LeftMouseButton);
        host.MouseMove(new Point(414, 300));
        Assert.Equal(-8, host.Binding.Camera.CenterX, _precision);

        // 释放最后一枚键（左键）→ ButtonCount=0 → 唯一的 PointerReleased → 手势结束。
        host.MouseUp(new Point(414, 300), MouseButton.Left);
        host.MouseMove(new Point(430, 300));
        Assert.Equal(-8, host.Binding.Camera.CenterX, _precision);
        Assert.False(contextRequested, "混合按键手势全程不得触发 ContextRequested");
    });

    /// <summary>
    /// 验收 6（WP-30C-INPUT-PAN-RIGHT-01）：中键拖动不得改变相机位置或缩放
    /// （中键已不是平移键，按下/移动/释放全程静默冒泡）。
    /// </summary>
    [Fact]
    public Task MiddleButtonDrag_DoesNotPan() => RunOnHeadlessUiThread(() =>
    {
        using var host = ViewportHost.Create();
        host.Show();
        Dispatcher.UIThread.RunJobs();

        host.MouseDown(new Point(400, 300), MouseButton.Middle);
        host.MouseMove(new Point(480, 380));
        host.MouseUp(new Point(480, 380), MouseButton.Middle);
        host.MouseMove(new Point(560, 460));

        Assert.Equal(0, host.Binding.Camera.CenterX, _precision);
        Assert.Equal(0, host.Binding.Camera.CenterY, _precision);
        Assert.Equal(1, host.Binding.Camera.Zoom, _precision);
    });

    /// <summary>验收 2：滚轮缩放时鼠标指向的世界位置保持不动，zoom 精确乘 1.2^delta。</summary>
    [Fact]
    public Task WheelZoom_KeepsPointerWorldAnchorStationary() => RunOnHeadlessUiThread(() =>
    {
        using var host = ViewportHost.Create();
        host.Show();
        Dispatcher.UIThread.RunJobs();

        var width = host.Viewport.Bounds.Width;
        var height = host.Viewport.Bounds.Height;
        var anchor = new Point(175, 410);

        var worldBefore = ScreenToWorld(host.Binding.Camera, anchor, width, height);

        host.MouseWheel(anchor, new Vector(0, 1));
        Assert.Equal(1.2, host.Binding.Camera.Zoom, _precision);

        var worldAfterUp = ScreenToWorld(host.Binding.Camera, anchor, width, height);
        Assert.Equal(worldBefore.X, worldAfterUp.X, _precision);
        Assert.Equal(worldBefore.Y, worldAfterUp.Y, _precision);

        host.MouseWheel(anchor, new Vector(0, -1));
        Assert.Equal(1.0, host.Binding.Camera.Zoom, _precision);
        var worldAfterDown = ScreenToWorld(host.Binding.Camera, anchor, width, height);
        Assert.Equal(worldBefore.X, worldAfterDown.X, _precision);
        Assert.Equal(worldBefore.Y, worldAfterDown.Y, _precision);
    });

    /// <summary>
    /// 验收 2（任意相机状态下成立）：先拖动把相机推离原点，再在非中心锚点滚轮
    /// 缩放——锚点世界位置仍保持不动。
    /// </summary>
    [Fact]
    public Task WheelZoom_AfterPan_StillAnchorsPointerWorldPoint() => RunOnHeadlessUiThread(() =>
    {
        using var host = ViewportHost.Create();
        host.Show();
        Dispatcher.UIThread.RunJobs();

        // 先拖出非零相机（Center = (-90, -60)）：第一步越过 5 DIP 阈值（仅激活，
        // 相机不变），第二步从激活点起算 delta (90,60)。
        host.MouseDown(new Point(400, 300), MouseButton.Right);
        host.MouseMove(new Point(410, 300));
        host.MouseMove(new Point(500, 360));
        host.MouseUp(new Point(500, 360), MouseButton.Right);
        Assert.Equal(-90, host.Binding.Camera.CenterX, _precision);
        Assert.Equal(-60, host.Binding.Camera.CenterY, _precision);

        var width = host.Viewport.Bounds.Width;
        var height = host.Viewport.Bounds.Height;
        var anchor = new Point(650, 120);
        var worldBefore = ScreenToWorld(host.Binding.Camera, anchor, width, height);

        host.MouseWheel(anchor, new Vector(0, 2)); // 1.44x
        Assert.Equal(1.44, host.Binding.Camera.Zoom, 6);

        var worldAfter = ScreenToWorld(host.Binding.Camera, anchor, width, height);
        Assert.Equal(worldBefore.X, worldAfter.X, _precision);
        Assert.Equal(worldBefore.Y, worldAfter.Y, _precision);
    });

    /// <summary>
    /// 验收 3（尺寸部分）：窗口尺寸变化后，Binding 捕获的视口标量同步更新，
    /// 坐标变换在新尺寸下往返一致；相机不被 resize 改动（世界锚点不变）。
    /// </summary>
    [Fact]
    public Task WindowResize_KeepsCoordinateTransformCorrect() => RunOnHeadlessUiThread(() =>
    {
        using var host = ViewportHost.Create();
        host.Show();
        Dispatcher.UIThread.RunJobs();

        // 先缩放一次，使相机处于非默认状态（锚点 = 窗口左上象限内一点）。
        var anchor = new Point(200, 150);
        var widthBefore = host.Viewport.Bounds.Width;
        var heightBefore = host.Viewport.Bounds.Height;
        var worldBefore = ScreenToWorld(host.Binding.Camera, anchor, widthBefore, heightBefore);
        host.MouseWheel(anchor, new Vector(0, 1));

        // 改变窗口尺寸：布局 pass 触发 SizeChanged → PushViewportSize。
        host.Width = 420;
        host.Height = 280;
        Dispatcher.UIThread.RunJobs();

        var frame = host.Binding.CaptureFrame();
        Assert.Equal(host.Viewport.Bounds.Width, frame.Width, _precision);
        Assert.Equal(host.Viewport.Bounds.Height, frame.Height, _precision);
        Assert.True(frame.Width > 0 && frame.Height > 0, "resize 后视口标量应为新逻辑尺寸");

        // 相机未被 resize 改动：锚点世界位置保持缩放时的值（ZoomAt 已生效）。
        var worldAfter = ScreenToWorld(host.Binding.Camera, anchor, widthBefore, heightBefore);
        Assert.Equal(worldBefore.X, worldAfter.X, _precision);
        Assert.Equal(worldBefore.Y, worldAfter.Y, _precision);

        // 新尺寸下往返一致（Resize 不破坏 WorldToScreen/ScreenToWorld 恒等性）。
        var transform = new ViewportTransform(host.Binding.Camera, frame.Width, frame.Height);
        var world = new ScenePoint(-12.5, 87.25);
        var roundTrip = transform.ScreenToWorld(transform.WorldToScreen(world));
        Assert.Equal(world.X, roundTrip.X, _precision);
        Assert.Equal(world.Y, roundTrip.Y, _precision);
    });

    /// <summary>
    /// 验收 3（DPI 部分）：显示缩放（RenderScaling）变化 → ScalingChanged →
    /// PushViewportSize：帧捕获携带新 DPI；相机与 logical 坐标变换不受影响
    /// （变换契约为 logical pixels，缩放只作用于 Skia 边界）。
    /// </summary>
    [Fact]
    public Task RenderScalingChange_UpdatesFrameScaling_KeepsLogicalTransformUnchanged() =>
        RunOnHeadlessUiThread(() =>
    {
        using var host = ViewportHost.Create();
        host.Show();
        Dispatcher.UIThread.RunJobs();

        var anchor = new Point(200, 150);
        var widthBefore = host.Viewport.Bounds.Width;
        var heightBefore = host.Viewport.Bounds.Height;
        var worldBefore = ScreenToWorld(host.Binding.Camera, anchor, widthBefore, heightBefore);
        host.MouseWheel(anchor, new Vector(0, 1));
        Assert.Equal(1.2, host.Binding.Camera.Zoom, _precision);

        // 模拟 DPI 变化（如拖到 150% 显示缩放的显示器）：headless 平台触发
        // ScalingChanged + 布局 pass，走生产 ScalingChanged 订阅路径。
        host.SetRenderScaling(1.5);
        Dispatcher.UIThread.RunJobs();

        var frame = host.Binding.CaptureFrame();
        Assert.Equal(1.5, frame.RenderScaling, _precision);
        Assert.Equal(1.2, host.Binding.Camera.Zoom, _precision);

        // logical 坐标系下的锚点世界位置不变。
        var worldAfter = ScreenToWorld(
            host.Binding.Camera, anchor, host.Viewport.Bounds.Width, host.Viewport.Bounds.Height);
        Assert.Equal(worldBefore.X, worldAfter.X, _precision);
        Assert.Equal(worldBefore.Y, worldAfter.Y, _precision);
    });

    /// <summary>
    /// 验收 4（焦点部分）：拖动中把焦点切到同窗口其他可聚焦控件 → LostFocus →
    /// 拖动取消、捕获释放——后续移动不再改变相机。
    /// </summary>
    [Fact]
    public Task FocusLoss_DuringDrag_CancelsPanAndReleasesCapture() => RunOnHeadlessUiThread(() =>
    {
        using var host = ViewportHost.Create();
        host.Show();
        Dispatcher.UIThread.RunJobs();

        host.MouseDown(new Point(400, 300), MouseButton.Right);
        host.MouseMove(new Point(420, 320)); // 越过 5 DIP 阈值：激活，相机不变
        host.MouseMove(new Point(440, 340)); // delta (20,20)
        Assert.Equal(-20, host.Binding.Camera.CenterX, _precision);
        Assert.Equal(-20, host.Binding.Camera.CenterY, _precision);

        // 焦点切换：控件侧事件路径与 Alt-Tab / 点击其他窗口触发的 LostFocus 相同。
        host.FocusTarget.Focus();
        Dispatcher.UIThread.RunJobs();

        host.MouseMove(new Point(560, 460));
        Assert.Equal(-20, host.Binding.Camera.CenterX, _precision);
        Assert.Equal(-20, host.Binding.Camera.CenterY, _precision);
    });

    /// <summary>
    /// 验收 4（Detach 部分）：拖动中控件脱离视觉树（标签切换 / reparent /
    /// 工作区内容切换的控件侧路径）→ OnDetachedFromVisualTree → 捕获释放；
    /// 重新挂载后同一指针的移动不再驱动相机。
    /// </summary>
    [Fact]
    public Task DetachDuringDrag_ReleasesCapture_AfterReattachPointerMoveDoesNotPan() =>
        RunOnHeadlessUiThread(() =>
    {
        using var host = ViewportHost.Create();
        host.Show();
        Dispatcher.UIThread.RunJobs();

        host.MouseDown(new Point(400, 300), MouseButton.Right);
        host.MouseMove(new Point(420, 320)); // 越过 5 DIP 阈值：激活，相机不变
        host.MouseMove(new Point(440, 340)); // delta (20,20) → 相机 -20
        Assert.Equal(-20, host.Binding.Camera.CenterX, _precision);

        host.Content = null;
        Dispatcher.UIThread.RunJobs();

        // 重新挂载同一控件（生命周期 A：复用同一 Binding）。
        host.Content = host.RootGrid;
        Dispatcher.UIThread.RunJobs();

        host.MouseMove(new Point(560, 460));
        Assert.Equal(-20, host.Binding.Camera.CenterX, _precision);
        Assert.Equal(-20, host.Binding.Camera.CenterY, _precision);
    });

    /// <summary>左键拖动不得平移相机（WP-30C-INPUT-PAN-RIGHT-01：平移键=右键）。</summary>
    [Fact]
    public Task LeftButtonDrag_DoesNotPan() => RunOnHeadlessUiThread(() =>
    {
        using var host = ViewportHost.Create();
        host.Show();
        Dispatcher.UIThread.RunJobs();

        host.MouseDown(new Point(400, 300), MouseButton.Left);
        host.MouseMove(new Point(480, 380));
        host.MouseUp(new Point(480, 380), MouseButton.Left);

        Assert.Equal(0, host.Binding.Camera.CenterX, _precision);
        Assert.Equal(0, host.Binding.Camera.CenterY, _precision);
        Assert.Equal(1, host.Binding.Camera.Zoom, _precision);
    });

    /// <summary>
    /// 验收 7（WP-30C-INPUT-PAN-RIGHT-01/02）：右键拖动全程（按下/移动/释放）、
    /// 视口上无移动的右键单击、以及未越过 5 DIP 阈值的微动单击都不得触发
    /// <c>ContextRequested</c>——Avalonia 由 <c>Control.OnPointerReleased</c> 在
    /// 右键释放未被处理时合成该请求（上下文菜单入口），控件在按下与释放两侧置
    /// Handled 后请求不会被合成，也不会冒泡到宿主。
    /// 阴性对照：对不处理右键的宿主按钮做同样右键单击，窗口级监听必须收到请求
    /// （证明监听位置有效，断言不是恒 false）。
    /// </summary>
    [Fact]
    public Task RightDrag_DoesNotRaiseContextRequested_PlainRightClickOnButtonDoes() =>
        RunOnHeadlessUiThread(() =>
    {
        using var host = ViewportHost.Create();
        host.Show();
        Dispatcher.UIThread.RunJobs();

        var contextRequested = false;
        host.AddHandler(
            Control.ContextRequestedEvent,
            (_, _) => contextRequested = true,
            RoutingStrategies.Bubble);

        // 右键拖动：按下 → 越过阈值（激活步相机不变）→ 连续平移 → 释放，
        // 全程不得产生上下文菜单请求。
        host.MouseDown(new Point(400, 300), MouseButton.Right);
        host.MouseMove(new Point(430, 320)); // 激活（死区位移丢弃，相机不变）
        host.MouseMove(new Point(440, 330)); // delta (10,10) → 相机 -10
        Assert.Equal(-10, host.Binding.Camera.CenterX, _precision); // 拖动确实生效
        host.MouseUp(new Point(440, 330), MouseButton.Right);
        Assert.False(contextRequested, "右键平移期间不得触发 ContextRequested");

        // 视口上的无移动右键单击（死区内按下+立即释放）同样不得产生请求。
        host.MouseDown(new Point(400, 300), MouseButton.Right);
        host.MouseUp(new Point(400, 300), MouseButton.Right);
        Assert.Equal(-10, host.Binding.Camera.CenterX, _precision); // 相机不变
        Assert.False(contextRequested, "视口右键单击不得触发 ContextRequested");

        // 未越过阈值的微动单击（按下 → 移动 2 DIP → 释放）相机不变、不弹菜单。
        host.MouseDown(new Point(400, 300), MouseButton.Right);
        host.MouseMove(new Point(402, 300));
        host.MouseUp(new Point(402, 300), MouseButton.Right);
        Assert.Equal(-10, host.Binding.Camera.CenterX, _precision);
        Assert.False(contextRequested, "死区内右键微动不得触发 ContextRequested");

        // 阴性对照：宿主按钮上的右键单击（无人处理）→ 窗口级监听收到请求。
        var buttonPoint = host.FocusTarget.TranslatePoint(new Point(30, 15), host)
            ?? throw new InvalidOperationException("FocusTarget 未布局完成，无法换算窗口坐标");
        host.MouseDown(buttonPoint, MouseButton.Right);
        host.MouseUp(buttonPoint, MouseButton.Right);
        Assert.True(contextRequested, "阴性对照失败：未处理右键必须产生 ContextRequested");
    });

    /// <summary>平移键按下之前的移动不得驱动平移（无活动拖动）。</summary>
    [Fact]
    public Task PointerMove_BeforePanPress_DoesNotPan() => RunOnHeadlessUiThread(() =>
    {
        using var host = ViewportHost.Create();
        host.Show();
        Dispatcher.UIThread.RunJobs();

        host.MouseMove(new Point(380, 280));
        host.MouseMove(new Point(500, 420));

        Assert.Equal(0, host.Binding.Camera.CenterX, _precision);
        Assert.Equal(0, host.Binding.Camera.CenterY, _precision);
    });

    /// <summary>创建点工具：左键单击释放后按世界坐标发出创建请求，且不改变相机。</summary>
    [Fact]
    public Task CreatePointTool_LeftClick_RequestsCreateAtWorldPointWithoutPan() => RunOnHeadlessUiThread(() =>
    {
        using var host = ViewportHost.Create();
        host.Show();
        Dispatcher.UIThread.RunJobs();

        ScenePoint? created = null;
        var calls = 0;
        host.Viewport.CreatePointRequested += world =>
        {
            created = world;
            calls++;
        };
        host.Viewport.EditTool = MapEditTool.CreatePoint;

        host.MouseDown(new Point(600, 200), MouseButton.Left);
        host.MouseMove(new Point(620, 210));
        host.MouseUp(new Point(620, 210), MouseButton.Left);

        Assert.Equal(1, calls);
        var expected = ScreenToWorld(host.Binding.Camera, new Point(620, 210), 800, 600);
        Assert.NotNull(created);
        Assert.Equal(expected.X, created!.Value.X, _precision);
        Assert.Equal(expected.Y, created.Value.Y, _precision);
        Assert.Equal(0, host.Binding.Camera.CenterX, _precision);
        Assert.Equal(0, host.Binding.Camera.CenterY, _precision);
    });

    /// <summary>选择工具：左键单击空白画布请求清除选择，且不改变相机。</summary>
    [Fact]
    public Task SelectTool_LeftClickEmptyCanvas_RequestsClearSelectionWithoutPan() => RunOnHeadlessUiThread(() =>
    {
        using var host = ViewportHost.Create();
        host.Show();
        Dispatcher.UIThread.RunJobs();

        var called = false;
        Guid? selection = Guid.NewGuid();
        host.Viewport.SelectionRequested += id =>
        {
            called = true;
            selection = id;
        };
        host.Viewport.EditTool = MapEditTool.Select;

        host.MouseDown(new Point(400, 300), MouseButton.Left);
        host.MouseUp(new Point(400, 300), MouseButton.Left);

        Assert.True(called);
        Assert.Null(selection);
        Assert.Equal(0, host.Binding.Camera.CenterX, _precision);
        Assert.Equal(0, host.Binding.Camera.CenterY, _precision);
    });

    [Fact]
    public Task CreateLineTool_AddsVertices_BackspaceRemoves_EnterCommitsDraft() => RunOnHeadlessUiThread(() =>
    {
        using var host = ViewportHost.Create();
        host.Show();
        Dispatcher.UIThread.RunJobs();

        MapEditTool? committedTool = null;
        IReadOnlyList<ScenePoint>? committedVertices = null;
        var commitCalls = 0;
        var draftCounts = new List<int>();
        host.Viewport.GeometryDraftCommitRequested += (tool, vertices) =>
        {
            committedTool = tool;
            committedVertices = vertices;
            commitCalls++;
        };
        host.Viewport.DraftChanged += (_, count) => draftCounts.Add(count);
        host.Viewport.EditTool = MapEditTool.CreateLine;

        host.MouseDown(new Point(200, 200), MouseButton.Left);
        host.MouseUp(new Point(200, 200), MouseButton.Left);
        host.MouseDown(new Point(400, 200), MouseButton.Left);
        host.MouseUp(new Point(400, 200), MouseButton.Left);
        host.MouseDown(new Point(400, 400), MouseButton.Left);
        host.MouseUp(new Point(400, 400), MouseButton.Left);
        Assert.Equal(3, host.Viewport.DraftVertexCount);

        host.KeyPress(Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null);
        Assert.Equal(2, host.Viewport.DraftVertexCount);
        host.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        Assert.Equal(1, commitCalls);
        Assert.Equal(MapEditTool.CreateLine, committedTool);
        Assert.NotNull(committedVertices);
        Assert.Equal(2, committedVertices!.Count);
        var expectedFirst = ScreenToWorld(host.Binding.Camera, new Point(200, 200), 800, 600);
        var expectedSecond = ScreenToWorld(host.Binding.Camera, new Point(400, 200), 800, 600);
        Assert.Equal(expectedFirst.X, committedVertices[0].X, _precision);
        Assert.Equal(expectedFirst.Y, committedVertices[0].Y, _precision);
        Assert.Equal(expectedSecond.X, committedVertices[1].X, _precision);
        Assert.Equal(expectedSecond.Y, committedVertices[1].Y, _precision);
        Assert.Equal(0, host.Viewport.DraftVertexCount);
        Assert.Equal(new[] { 1, 2, 3, 2 }, draftCounts);
        Assert.Equal(0, host.Binding.Camera.CenterX, _precision);
        Assert.Equal(0, host.Binding.Camera.CenterY, _precision);
    });

    [Fact]
    public Task CreatePolygonTool_RequiresThreeVertices_CancelClearsDraft_EnterCommits() =>
        RunOnHeadlessUiThread(() =>
    {
        using var host = ViewportHost.Create();
        host.Show();
        Dispatcher.UIThread.RunJobs();

        var committed = new List<(MapEditTool Tool, int VertexCount)>();
        host.Viewport.GeometryDraftCommitRequested += (tool, vertices) =>
            committed.Add((tool, vertices.Count));
        host.Viewport.EditTool = MapEditTool.CreatePolygon;

        host.MouseDown(new Point(150, 150), MouseButton.Left);
        host.MouseUp(new Point(150, 150), MouseButton.Left);
        host.MouseDown(new Point(450, 150), MouseButton.Left);
        host.MouseUp(new Point(450, 150), MouseButton.Left);
        Assert.Equal(2, host.Viewport.DraftVertexCount);

        host.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        Assert.Empty(committed);
        Assert.Equal(2, host.Viewport.DraftVertexCount);

        host.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        Assert.Equal(0, host.Viewport.DraftVertexCount);
        Assert.Empty(committed);

        host.MouseDown(new Point(180, 180), MouseButton.Left);
        host.MouseUp(new Point(180, 180), MouseButton.Left);
        host.MouseDown(new Point(480, 180), MouseButton.Left);
        host.MouseUp(new Point(480, 180), MouseButton.Left);
        host.MouseDown(new Point(330, 420), MouseButton.Left);
        host.MouseUp(new Point(330, 420), MouseButton.Left);
        Assert.Equal(3, host.Viewport.DraftVertexCount);
        Assert.Empty(committed);

        host.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        Assert.Single(committed);
        Assert.Equal((MapEditTool.CreatePolygon, 3), committed[0]);
        Assert.Equal(0, host.Viewport.DraftVertexCount);
    });

    [Fact]
    public Task CreateLineTool_DoubleClick_CommitsDraftWithoutDuplicatingLastVertex() =>
        RunOnHeadlessUiThread(() =>
    {
        using var host = ViewportHost.Create();
        host.Show();
        Dispatcher.UIThread.RunJobs();

        IReadOnlyList<ScenePoint>? committed = null;
        var commitCalls = 0;
        host.Viewport.GeometryDraftCommitRequested += (_, vertices) =>
        {
            committed = vertices;
            commitCalls++;
        };
        host.Viewport.EditTool = MapEditTool.CreateLine;

        host.MouseDown(new Point(200, 200), MouseButton.Left);
        host.MouseUp(new Point(200, 200), MouseButton.Left);
        host.MouseDown(new Point(400, 220), MouseButton.Left);
        host.MouseUp(new Point(400, 220), MouseButton.Left);
        host.MouseDown(new Point(500, 350), MouseButton.Left);
        host.MouseUp(new Point(500, 350), MouseButton.Left);
        Assert.Equal(3, host.Viewport.DraftVertexCount);

        host.MouseDown(new Point(500, 350), MouseButton.Left);
        host.MouseUp(new Point(500, 350), MouseButton.Left);
        Assert.Equal(1, commitCalls);
        Assert.NotNull(committed);
        Assert.Equal(3, committed!.Count);
        Assert.Equal(0, host.Viewport.DraftVertexCount);
    });

    [Fact]
    public Task SelectTool_ArrowKeys_RequestSelectedObjectNudge_WithShiftMultiplier() =>
        RunOnHeadlessUiThread(() =>
    {
        using var host = ViewportHost.Create();
        host.Show();
        Dispatcher.UIThread.RunJobs();

        var requests = new List<(double Dx, double Dy)>();
        host.Viewport.NudgeSelectedObjectRequested += (dx, dy) => requests.Add((dx, dy));
        host.Viewport.EditTool = MapEditTool.Select;
        host.Viewport.SetSelectedWorldPoint(new ScenePoint(0, 0));
        host.Viewport.Focus();
        Dispatcher.UIThread.RunJobs();

        host.KeyPress(Key.Right, RawInputModifiers.None, PhysicalKey.ArrowRight, null);
        host.KeyPress(Key.Up, RawInputModifiers.Shift, PhysicalKey.ArrowUp, null);
        host.KeyPress(Key.Left, RawInputModifiers.None, PhysicalKey.ArrowLeft, null);
        host.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null);

        Assert.Equal(new[] { (1d, 0d), (0d, -10d), (-1d, 0d), (0d, 1d) }, requests);

        host.Viewport.SetSelectedWorldPoint(null);
        host.KeyPress(Key.Right, RawInputModifiers.None, PhysicalKey.ArrowRight, null);
        Assert.Equal(4, requests.Count);
    });

    /// <summary>把测试体派发到 headless UI 线程（保持测试体全同步、断言在 UI 线程上）。</summary>
    private static Task RunOnHeadlessUiThread(Action testBody) =>
        _session.Value.Dispatch(testBody, CancellationToken.None);

    private static ScenePoint ScreenToWorld(ViewportCamera camera, Point screen, double width, double height)
        => new ViewportTransform(camera, width, height)
            .ScreenToWorld(new ViewportLogicalPixel(screen.X, screen.Y));

    /// <summary>
    /// 输入级验收宿主窗口：视口控件铺满 + 右下角独立可聚焦按钮（焦点切换靶子）。
    /// 不经 XAML/主题，最小依赖；Dispose 走 Window.Close。
    /// </summary>
    private sealed class ViewportHost : Window, IDisposable
    {
        public MapViewportControl Viewport { get; }
        public MapViewportBinding Binding { get; }
        public Button FocusTarget { get; }
        public Grid RootGrid { get; }

        private ViewportHost()
        {
            Binding = new MapViewportBinding(new WorkspaceViewState());
            Viewport = new MapViewportControl();
            Viewport.Bind(Binding);

            FocusTarget = new Button
            {
                Content = "focus",
                Width = 60,
                Height = 30,
                // 无主题环境下 Button 无模板、无绘制几何，对 hit-test 不可见；
                // 透明背景使其 Bounds 参与命中（阴性对照右键点击依赖）。
                Background = Brushes.Transparent,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
            };

            RootGrid = new Grid();
            RootGrid.Children.Add(Viewport);
            RootGrid.Children.Add(FocusTarget);

            Title = "WP-30C input acceptance host";
            Width = 800;
            Height = 600;
            Content = RootGrid;
        }

        public static ViewportHost Create() => new();

        public void Dispose() => Close();
    }
}
