using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Scene.HitTesting;

namespace WorldView.Desktop.Rendering;

/// <summary>Minimal manual editor pointer tool.</summary>
internal enum MapEditTool
{
    Select,
    CreatePoint,
    CreateLine,
    CreatePolygon,
}

/// <summary>
/// 地图视口控件（WP-30B ADR-07）：只保留 Avalonia 本职——布局、输入/焦点、
/// 尺寸/DPI 观察及转发、<see cref="InvalidateVisual"/>、生命周期事件转发。
/// 持有单个 <see cref="MapViewportBinding"/> 引用；不得直接持有 Runtime / Renderer、
/// 不得直接读取 Publisher、不得推进 generation、不得组装帧输入（唯一捕获点在
/// <see cref="MapViewportBinding.CaptureFrame"/>，ADR-11）。
///
/// 生命周期（ADR-10 四分模型）：
/// - 暂时 Detach（<see cref="OnDetachedFromVisualTree"/>）：只解除 Binding 登记，
///   不关闭、不释放；重新挂载复用同一 Binding。
/// - 永久关闭：由拥有者（ViewModel 的 C1 / C2 编排）显式触发，控件不自作主张。
/// </summary>
internal sealed class MapViewportControl : Control
{
    /// <summary>
    /// 右键平移激活阈值（WP-30C-INPUT-PAN-RIGHT-02，P2-01）：按下后移动距离
    /// <b>达到</b>该值（DIP，欧氏距离）才正式进入平移；死区内移动不改相机，
    /// 右键单击（死区内按下+释放）不改相机。
    /// </summary>
    private const double PanActivationThresholdDips = 5;
    private const double EditDragThresholdDips = 4;

    private static readonly IBrush SelectionRingBrush = new SolidColorBrush(Color.Parse("#2563EB"));
    private static readonly IBrush PreviewBrush = new SolidColorBrush(Color.Parse("#2563EB"), 0.45);

    private MapViewportBinding? _binding;
    private TopLevel? _topLevel;
    private MapEditTool _editTool = MapEditTool.Select;
    private ScenePoint? _selectedWorldPoint;
    private Guid? _selectedGeometryObjectId;
    private ScenePoint[] _selectedGeometryVertices = Array.Empty<ScenePoint>();
    private bool _selectedGeometryIsClosed;
    private int _selectedGeometryVertexIndex = -1;
    private bool _pressedGeometryWasSelected;
    private IPointer? _primaryPointer;
    private Point _primaryOriginPoint;
    private bool _primaryDragActive;
    private bool _primaryIsPoint;
    private bool _primaryIsGeometry;
    private bool _primaryIsVertex;
    private int _primaryVertexIndex = -1;
    private Guid? _primaryObjectId;
    private ScenePoint? _dragPreviewWorldPoint;
    private ScenePoint? _dragVertexPreviewWorldPoint;
    private Point? _createPreviewPoint;
    private readonly List<ScenePoint> _draftVertices = new();
    private ScenePoint? _draftPreviewWorldPoint;

    /// <summary>Primary click on an object or empty canvas; null clears selection.</summary>
    internal event Action<Guid?>? SelectionRequested;

    /// <summary>Confirmed point creation at world coordinates.</summary>
    internal event Action<ScenePoint>? CreatePointRequested;

    /// <summary>Confirmed point move at world coordinates.</summary>
    internal event Action<Guid, ScenePoint>? MovePointRequested;

    /// <summary>Confirmed drag translation for a selected line or polygon (world-unit delta).</summary>
    internal event Action<Guid, double, double>? TranslateGeometryRequested;

    /// <summary>Arrow-key nudge request for the selected point/line/polygon (world-unit delta).</summary>
    internal event Action<double, double>? NudgeSelectedObjectRequested;

    /// <summary>Confirmed drag of one selected line/polygon vertex to a new world position.</summary>
    internal event Action<Guid, int, ScenePoint>? MoveVertexRequested;

    /// <summary>Double click on a selected line/polygon segment: insert a vertex at the given index.</summary>
    internal event Action<Guid, int, ScenePoint>? InsertVertexRequested;

    /// <summary>Double click on a selected line/polygon vertex handle: delete that vertex.</summary>
    internal event Action<Guid, int>? DeleteVertexRequested;

    /// <summary>Confirmed line/polygon draft committed by Enter or double click.</summary>
    internal event Action<MapEditTool, IReadOnlyList<ScenePoint>>? GeometryDraftCommitRequested;

    /// <summary>Draft vertex count changed (0 = cleared); host updates its status hint.</summary>
    internal event Action<MapEditTool, int>? DraftChanged;

    internal MapEditTool EditTool
    {
        get => _editTool;
        set
        {
            if (_editTool == value)
            {
                return;
            }

            _editTool = value;
            CancelPrimaryGesture();
            _selectedGeometryVertexIndex = -1;
            _createPreviewPoint = null;
            _dragPreviewWorldPoint = null;
            _draftVertices.Clear();
            _draftPreviewWorldPoint = null;
            InvalidateVisual();
        }
    }

    internal int DraftVertexCount => _draftVertices.Count;

    internal void CancelDraft()
    {
        if (_draftVertices.Count == 0 && _draftPreviewWorldPoint is null)
        {
            return;
        }

        _draftVertices.Clear();
        _draftPreviewWorldPoint = null;
        InvalidateVisual();
    }

    internal bool TryCommitDraft()
    {
        var minimum = _editTool == MapEditTool.CreateLine ? 2 : 3;
        if (_draftVertices.Count < minimum)
        {
            DraftChanged?.Invoke(_editTool, _draftVertices.Count);
            return false;
        }

        var vertices = _draftVertices.ToArray();
        var tool = _editTool;
        _draftVertices.Clear();
        _draftPreviewWorldPoint = null;
        InvalidateVisual();
        GeometryDraftCommitRequested?.Invoke(tool, vertices);
        return true;
    }

    internal void SetSelectedWorldPoint(ScenePoint? point)
    {
        _selectedWorldPoint = point;
        InvalidateVisual();
    }

    internal void SetSelectedGeometry(Guid? objectIdentityId, IReadOnlyList<ScenePoint>? vertices, bool isClosed)
    {
        if (_selectedGeometryObjectId != objectIdentityId)
        {
            _pressedGeometryWasSelected = false;
            _selectedGeometryVertexIndex = -1;
        }

        _selectedGeometryObjectId = objectIdentityId;
        _selectedGeometryVertices = vertices is null ? Array.Empty<ScenePoint>() : vertices.ToArray();
        _selectedGeometryIsClosed = isClosed && _selectedGeometryVertices.Length >= 3;
        if (_selectedGeometryVertexIndex >= _selectedGeometryVertices.Length)
        {
            _selectedGeometryVertexIndex = -1;
        }

        InvalidateVisual();
    }

    internal int SelectedGeometryVertexIndex => _selectedGeometryVertexIndex;

    /// <summary>
    /// Geometry vertices as they should be displayed now: during a vertex drag the
    /// dragged vertex is replaced by the live pointer preview while the authoritative
    /// scene snapshot remains unchanged until pointer release commits the edit.
    /// </summary>
    internal IReadOnlyList<ScenePoint> GeometryPreviewVertices
    {
        get
        {
            if (_selectedGeometryVertices.Length == 0)
            {
                return Array.Empty<ScenePoint>();
            }

            if (_dragVertexPreviewWorldPoint is { } preview
                && _primaryVertexIndex >= 0
                && _primaryVertexIndex < _selectedGeometryVertices.Length)
            {
                var copy = _selectedGeometryVertices.ToArray();
                copy[_primaryVertexIndex] = preview;
                return copy;
            }

            return _selectedGeometryVertices;
        }
    }

    /// <summary>右键手势指针：按下即登记（含死区阶段），捕获保证释放事件可达。</summary>
    private IPointer? _panPointer;

    /// <summary>按下起始屏幕坐标（死区距离判定的基准点）。</summary>
    private Point _panOriginPoint;

    /// <summary>是否已越过阈值进入正式平移（true 后移动才改相机）。</summary>
    private bool _panActive;

    /// <summary>上次增量基准点；激活瞬间重置为当前点（丢弃死区位移，无跳变）。</summary>
    private Point _lastPanPoint;

    /// <summary>
    /// 相机变化通知（WP-30C-UI-LAYOUT-02：工具栏/状态栏缩放读数更新用）。
    /// 覆盖输入/按钮/程序化相机变更，以及尺寸变化或默认取景在首帧/发布后
    /// 应用导致的相机变化。仅在 UI 线程触发；事件不携带参数，订阅方经
    /// <see cref="CurrentZoom"/> 读取。默认取景在 Render 内被应用时经 UI 队列
    /// 异步派发，避免在渲染过程中同步修改布局属性。
    /// </summary>
    internal event Action? CameraChanged;

    /// <summary>当前缩放（逻辑像素/世界单位；1 = 100%）。无存活 Binding 时为 NaN。</summary>
    internal double CurrentZoom => _binding is { IsClosed: false } binding ? binding.Camera.Zoom : double.NaN;

    /// <summary>
    /// 指针世界坐标通知（WP-30C-UI-LAYOUT-03 状态栏读数）。参数为指针处的世界坐标；
    /// null 表示指针已离开视口或无存活相机。仅 UI 线程触发。
    /// </summary>
    internal event Action<ScenePoint?>? PointerWorldPositionChanged;

    /// <summary>
    /// Requests a redraw after a prepared frame becomes available. Safe to call from a worker
    /// thread; marshals to the UI thread. Ignored once the binding is closed or unbound.
    /// </summary>
    internal void NotifyPreparedFrameAvailable()
    {
        if (_binding is null || _binding.IsClosed)
            return;
        if (Dispatcher.UIThread.CheckAccess())
        {
            InvalidateVisual();
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            if (_binding is { IsClosed: false })
                InvalidateVisual();
        });
    }

    public MapViewportControl()
    {
        Focusable = true;
        SizeChanged += OnSizeChanged;
    }

    /// <summary>当前关联的 Binding（诊断 / 测试锚点）。</summary>
    internal MapViewportBinding? Binding => _binding;

    /// <summary>
    /// 关联 Binding。已永久关闭的 Binding 被拒绝（终态：需新建 Binding + Runtime，
    /// ADR-07 约束 10）。同一控件可在暂时 Detach 后重新 Bind 未关闭的 Binding。
    /// </summary>
    public void Bind(MapViewportBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        if (binding.IsClosed)
        {
            throw new InvalidOperationException(
                $"Binding {binding.BindingId:N} 已永久关闭，不能 Attach（终态，需新建 Binding）。");
        }

        _binding = binding;
        _selectedWorldPoint = null;
        _selectedGeometryObjectId = null;
        _selectedGeometryVertices = Array.Empty<ScenePoint>();
        _selectedGeometryIsClosed = false;
        _selectedGeometryVertexIndex = -1;
        CancelDraft();
        CancelPrimaryGesture();
        PushViewportSize();
        InvalidateVisual();
        CameraChanged?.Invoke();
    }

    /// <summary>Generate a repeatable in-memory map fixture for manual viewport acceptance.</summary>
    internal void GenerateDemoMap()
    {
        if (_binding is null || _binding.IsClosed) return;
        _binding.SetDemoScene(ViewportDemoScene.Create());
        InvalidateVisual();
        CameraChanged?.Invoke();
    }

    /// <summary>
    /// 以视口中心为锚点缩放一步（WP-30C-UI-LAYOUT-02 工具栏放大/缩小按钮）。
    /// 锚点=视口中心，与滚轮在中心点的 <see cref="ViewportTransform.ZoomAt"/>
    /// 路径完全一致——缩放数学不因布局调整改变。无效输入静默忽略（无相机可变）。
    /// </summary>
    internal void ZoomAtCenter(double factor)
    {
        if (_binding is null || _binding.IsClosed
            || !double.IsFinite(factor) || factor <= 0)
        {
            return;
        }

        var transform = new ViewportTransform(_binding.Camera, Bounds.Width, Bounds.Height);
        _binding.SetCamera(transform.ZoomAt(
            new ViewportLogicalPixel(Bounds.Width / 2, Bounds.Height / 2), factor));
        InvalidateVisual();
        CameraChanged?.Invoke();
    }

    /// <summary>
    /// 适应窗口（WP-30C-UI-LAYOUT-02）：优先适配当前诊断地图；否则适配正式地图的
    /// 权威 Map Extent 或已发布内容 RenderBounds，返回 true。无 Binding 或无可用
    /// 显示范围时返回 false（调用方如实呈现，不虚构适配行为）。
    /// </summary>
    internal bool ZoomToFit()
    {
        if (_binding is null || _binding.IsClosed)
        {
            return false;
        }

        if (!_binding.TryFitDemoScene() && !_binding.TryFitFormalMap())
        {
            return false;
        }

        InvalidateVisual();
        CameraChanged?.Invoke();
        return true;
    }

    /// <summary>
    /// 聚焦当前选中对象范围：点保持当前缩放仅居中，线/面按包围盒适配并限制极端放大。
    /// 场景快照/选中态不变；通过标准 SetCamera 提交并通知读数订阅者。
    /// </summary>
    internal bool FocusOnBounds(SceneBounds bounds)
    {
        if (_binding is null || _binding.IsClosed)
        {
            return false;
        }

        if (!_binding.TryFocusBounds(bounds))
        {
            return false;
        }

        InvalidateVisual();
        CameraChanged?.Invoke();
        return true;
    }

    /// <summary>
    /// 将视口相机中心移动到指定世界坐标并保持当前缩放。不改变场景快照或选中态；
    /// 通过标准 SetCamera 路径提交并通知读数订阅者。
    /// </summary>
    internal bool CenterOnWorldPoint(ScenePoint world)
    {
        if (_binding is null || _binding.IsClosed
            || !double.IsFinite(world.X) || !double.IsFinite(world.Y))
        {
            return false;
        }

        var camera = _binding.Camera;
        _binding.SetCamera(new ViewportCamera(world.X, world.Y, camera.Zoom));
        InvalidateVisual();
        CameraChanged?.Invoke();
        return true;
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        _topLevel = TopLevel.GetTopLevel(this);
        if (_topLevel is not null)
        {
            _topLevel.ScalingChanged += OnTopLevelScalingChanged;
        }

        // 已关闭的 Binding 在此抛出（终态拒绝）；未关闭则登记引用并恢复绘制。
        _binding?.Attach(this);
        PushViewportSize();
        InvalidateVisual();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        // 生命周期 A（暂时 Detach）：标签切换 / reparent / 模板重建都会走到这里——
        // 绝不在此关闭 Binding、关闭 Runtime 或触发任何关闭编排（ADR-10 §2 结论）。
        if (_topLevel is not null)
        {
            _topLevel.ScalingChanged -= OnTopLevelScalingChanged;
            _topLevel = null;
        }

        EndPanGesture();
        CancelPrimaryGesture();
        _binding?.Detach();
        base.OnDetachedFromVisualTree(e);
    }

    /// <summary>
    /// 绘制入口。<b>关闭检查必须是第一件事</b>（ADR-08 Q9）：volatile 读
    /// <see cref="MapViewportBinding.IsClosed"/>，读到 true 立即返回——不创建
    /// draw operation、不获取 lease、不发绘制命令；读到 false 则继续，之后即使
    /// 关闭置位，本在飞帧允许以已捕获数据自然结束（不保证零 post-close 绘制）。
    /// </summary>
    public override void Render(DrawingContext context)
    {
        var binding = _binding;
        if (binding is null || binding.IsClosed)
        {
            return;
        }

        base.Render(context);

        // Hit-test 基底：本控件是裸 Control，自身没有 Background / 绘制几何时不参与
        // 指针 hit-test——指针事件会穿透到外层宿主（Border 等），右键拖动与滚轮缩放
        // 在真实窗口中收不到输入（WP-30C 修复）。Transparent 填充提供覆盖 Bounds 的
        // 命中几何且视觉上不可见；绘制顺序在前，几何位于 MapDrawOperation 之下。
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));

        // 唯一捕获点（ADR-11）：控件只调用 CaptureFrame 并转发，不自行组装帧输入。
        // CaptureFrame 会在快照发布后应用默认取景（extent/RenderBounds）；若相机因此
        // 改变，需要通知读数订阅者，否则工具栏/状态栏会停留在默认的 100%。
        var cameraBefore = binding.Camera;
        var frame = binding.CaptureFrame();
        if (binding.Camera != cameraBefore)
        {
            // Render 过程中不直接改 TextBlock（避免布局属性在渲染中被同步修改）。
            Dispatcher.UIThread.Post(() => CameraChanged?.Invoke());
        }

        context.Custom(new MapDrawOperation(
            frame,
            binding.Renderer,
            new Rect(0, 0, frame.Width, frame.Height)));

        DrawEditingOverlay(context, binding);
    }

    private void DrawEditingOverlay(DrawingContext context, MapViewportBinding binding)
    {
        if (Bounds.Width <= 0 || Bounds.Height <= 0)
        {
            return;
        }

        var transform = new ViewportTransform(binding.Camera, Bounds.Width, Bounds.Height);
        if (_selectedWorldPoint is { } selected)
        {
            var screen = transform.WorldToScreen(selected);
            context.DrawEllipse(null, new Pen(SelectionRingBrush, 2),
                new Point(screen.X, screen.Y), 9, 9);
        }

        if (_editTool == MapEditTool.Select && _selectedGeometryObjectId is not null
            && _selectedGeometryVertices.Length > 0)
        {
            var previewVertices = GeometryPreviewVertices;
            var isDraggingVertex = _dragVertexPreviewWorldPoint is not null
                && _primaryVertexIndex >= 0
                && _primaryVertexIndex < previewVertices.Count;
            var geometryPen = new Pen(PreviewBrush, isDraggingVertex ? 2 : 1.5);
            var handlePen = new Pen(SelectionRingBrush, 1.5);
            Point? previous = null;
            Point first = default;
            for (var index = 0; index < previewVertices.Count; index++)
            {
                var screen = transform.WorldToScreen(previewVertices[index]);
                var current = new Point(screen.X, screen.Y);
                if (previous is { } prev)
                {
                    context.DrawLine(geometryPen, prev, current);
                }
                else
                {
                    first = current;
                }

                previous = current;
            }

            if (_selectedGeometryIsClosed && previous is { } last)
            {
                context.DrawLine(geometryPen, last, first);
            }

            var highlightedVertexIndex = isDraggingVertex ? _primaryVertexIndex : _selectedGeometryVertexIndex;
            for (var index = 0; index < previewVertices.Count; index++)
            {
                var screen = transform.WorldToScreen(previewVertices[index]);
                var isHighlighted = index == highlightedVertexIndex;
                context.DrawEllipse(
                    isHighlighted ? PreviewBrush : Brushes.White,
                    handlePen,
                    new Point(screen.X, screen.Y),
                    isHighlighted ? 5 : 4,
                    isHighlighted ? 5 : 4);
            }
        }

        if (_dragPreviewWorldPoint is { } preview)
        {
            var screen = transform.WorldToScreen(preview);
            if (_selectedWorldPoint is { } origin)
            {
                var originScreen = transform.WorldToScreen(origin);
                context.DrawLine(new Pen(SelectionRingBrush, 1.5),
                    new Point(originScreen.X, originScreen.Y), new Point(screen.X, screen.Y));
            }

            context.DrawEllipse(PreviewBrush, new Pen(SelectionRingBrush, 1.5),
                new Point(screen.X, screen.Y), 7, 7);
        }

        if (_editTool == MapEditTool.CreatePoint && _createPreviewPoint is { } pointer)
        {
            const double arm = 7;
            var pen = new Pen(SelectionRingBrush, 1.5);
            context.DrawLine(pen, new Point(pointer.X - arm, pointer.Y), new Point(pointer.X + arm, pointer.Y));
            context.DrawLine(pen, new Point(pointer.X, pointer.Y - arm), new Point(pointer.X, pointer.Y + arm));
            context.DrawEllipse(PreviewBrush, pen, pointer, 5, 5);
        }

        if ((_editTool is MapEditTool.CreateLine or MapEditTool.CreatePolygon) && _draftVertices.Count > 0)
        {
            var pen = new Pen(SelectionRingBrush, 1.5);
            Point? previous = null;
            Point first = default;
            foreach (var vertex in _draftVertices)
            {
                var screen = transform.WorldToScreen(vertex);
                var current = new Point(screen.X, screen.Y);
                if (previous is { } prev)
                {
                    context.DrawLine(pen, prev, current);
                }
                else
                {
                    first = current;
                }

                context.DrawEllipse(PreviewBrush, pen, current, 4, 4);
                previous = current;
            }

            if (_draftPreviewWorldPoint is { } previewWorld)
            {
                var previewScreen = transform.WorldToScreen(previewWorld);
                var previewPoint = new Point(previewScreen.X, previewScreen.Y);
                if (previous is { } last)
                {
                    context.DrawLine(new Pen(PreviewBrush, 1.5), last, previewPoint);
                }

                if (_editTool == MapEditTool.CreatePolygon && _draftVertices.Count >= 2)
                {
                    context.DrawLine(new Pen(PreviewBrush, 1), previewPoint, first);
                }
            }
        }
    }

    /// <summary>
    /// 右键按下 → 开始右键手势（WP-30C-INPUT-PAN-RIGHT-01，由中键平移改右键平移；
    /// 中键不再是平移键）。按下只<b>登记</b>手势（记录起始点、捕获指针），尚未平移——
    /// 移动距离达到 <see cref="PanActivationThresholdDips"/> 才正式进入平移
    /// （WP-30C-INPUT-PAN-RIGHT-02 P2-01 拖动阈值，右键单击/微动不改相机）。
    /// 按下即置 <c>Handled</c>：Avalonia 的
    /// <see cref="Avalonia.Controls.Control.OnPointerReleased"/> 仅在右键释放未被
    /// 处理时合成 <c>ContextRequested</c>（上下文菜单入口），按下与释放两侧都拦截，
    /// 整个手势期间（含死区与单击）不会意外弹出上下文菜单。中键 / 左键按下不进入
    /// 平移分支，照常向上冒泡。
    /// </summary>
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (_binding is null || _binding.IsClosed)
        {
            return;
        }

        var properties = e.GetCurrentPoint(this).Properties;
        if (properties.IsLeftButtonPressed)
        {
            if (_editTool is MapEditTool.CreateLine or MapEditTool.CreatePolygon)
            {
                HandleDraftPointerPressed(e);
                return;
            }

            if (_editTool == MapEditTool.Select
                && e.ClickCount >= 2
                && _pressedGeometryWasSelected
                && _selectedGeometryObjectId is { } selectedId
                && _selectedGeometryVertices.Length > 0)
            {
                var doubleClickPointer = e.GetPosition(this);
                if (TryHitSelectedVertex(doubleClickPointer, out var deleteVertexIndex))
                {
                    _pressedGeometryWasSelected = false;
                    _selectedGeometryVertexIndex = -1;
                    e.Handled = true;
                    DeleteVertexRequested?.Invoke(selectedId, deleteVertexIndex);
                    return;
                }

                if (TryHitSelectedGeometrySegment(doubleClickPointer, out var insertIndex, out var insertWorld))
                {
                    _pressedGeometryWasSelected = false;
                    _selectedGeometryVertexIndex = -1;
                    e.Handled = true;
                    InsertVertexRequested?.Invoke(selectedId, insertIndex, insertWorld);
                    return;
                }

                _pressedGeometryWasSelected = false;
            }

            BeginPrimaryGesture(e);
            return;
        }

        if (!properties.IsRightButtonPressed)
        {
            return;
        }

        Focus();
        _panPointer = e.Pointer;
        _panOriginPoint = e.GetPosition(this);
        _panActive = false;
        _lastPanPoint = _panOriginPoint;
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    private void HandleDraftPointerPressed(PointerPressedEventArgs e)
    {
        if (_binding is null || _binding.IsClosed)
        {
            return;
        }

        Focus();
        if (e.ClickCount >= 2)
        {
            e.Handled = true;
            TryCommitDraft();
            return;
        }

        var pointer = e.GetPosition(this);
        var transform = new ViewportTransform(_binding.Camera, Bounds.Width, Bounds.Height);
        var world = transform.ScreenToWorld(new ViewportLogicalPixel(pointer.X, pointer.Y));
        _draftVertices.Add(world);
        _draftPreviewWorldPoint = world;
        DraftChanged?.Invoke(_editTool, _draftVertices.Count);
        InvalidateVisual();
        e.Handled = true;
    }

    private void BeginPrimaryGesture(PointerPressedEventArgs e)
    {
        if (_binding is null || _binding.IsClosed)
        {
            return;
        }

        var pointer = e.GetPosition(this);
        _primaryOriginPoint = pointer;
        _primaryPointer = e.Pointer;
        _primaryDragActive = false;
        _primaryIsPoint = false;
        _primaryIsGeometry = false;
        _primaryIsVertex = false;
        _primaryVertexIndex = -1;
        _primaryObjectId = null;
        _dragPreviewWorldPoint = null;
        _dragVertexPreviewWorldPoint = null;
        _selectedGeometryVertexIndex = -1;
        if (e.ClickCount <= 1)
        {
            _pressedGeometryWasSelected = false;
        }

        if (_editTool == MapEditTool.CreatePoint)
        {
            Focus();
            _createPreviewPoint = pointer;
            e.Pointer.Capture(this);
            e.Handled = true;
            InvalidateVisual();
            return;
        }

        if (_editTool == MapEditTool.Select
            && _selectedGeometryObjectId is { } selectedGeometryId
            && TryHitSelectedVertex(pointer, out var vertexIndex))
        {
            _primaryObjectId = selectedGeometryId;
            _primaryIsVertex = true;
            _primaryVertexIndex = vertexIndex;
            _selectedGeometryVertexIndex = vertexIndex;
            if (e.ClickCount <= 1)
            {
                _pressedGeometryWasSelected = true;
            }

            Focus();
            e.Pointer.Capture(this);
            e.Handled = true;
            InvalidateVisual();
            return;
        }

        var hit = ViewportHitTest.Query(
            _binding,
            index: null,
            new ViewportLogicalPixel(pointer.X, pointer.Y));
        if (hit.Status is SceneHitTestStatus.Candidates)
        {
            var candidates = hit.Candidates;
            var pointCandidate = candidates.FirstOrDefault(c =>
                c.Item is ScenePointItem
                && string.Equals(c.ObjectTypeKey, "point_of_interest", StringComparison.Ordinal));
            var chosen = pointCandidate ?? candidates.FirstOrDefault();
            if (chosen is not null)
            {
                _primaryObjectId = chosen.ObjectIdentityId;
                if (chosen.Item is ScenePointItem pointItem)
                {
                    _primaryIsPoint = true;
                    _selectedWorldPoint = pointItem.Position;
                    InvalidateVisual();
                }
                else if (chosen.Item is SceneLineItem or ScenePolygonItem)
                {
                    _primaryIsGeometry = true;
                    if (e.ClickCount <= 1)
                    {
                        _pressedGeometryWasSelected = _selectedGeometryObjectId == chosen.ObjectIdentityId;
                    }
                }
            }
        }

        Focus();
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);

        // 指针世界坐标读数（状态栏）：无论是否在拖动中，只要相机存活就发布。
        if (_binding is { IsClosed: false } bindingForReading && Bounds.Width > 0 && Bounds.Height > 0)
        {
            var readTransform = new ViewportTransform(bindingForReading.Camera, Bounds.Width, Bounds.Height);
            var pointer = e.GetPosition(this);
            var world = readTransform.ScreenToWorld(new ViewportLogicalPixel(pointer.X, pointer.Y));
            PointerWorldPositionChanged?.Invoke(world);
        }
        else
        {
            PointerWorldPositionChanged?.Invoke(null);
        }

        if ((_editTool is MapEditTool.CreateLine or MapEditTool.CreatePolygon)
            && _binding is { IsClosed: false } draftBinding
            && Bounds.Width > 0 && Bounds.Height > 0
            && _draftVertices.Count > 0)
        {
            var draftPointer = e.GetPosition(this);
            var draftTransform = new ViewportTransform(draftBinding.Camera, Bounds.Width, Bounds.Height);
            _draftPreviewWorldPoint = draftTransform.ScreenToWorld(
                new ViewportLogicalPixel(draftPointer.X, draftPointer.Y));
            InvalidateVisual();
        }

        if (_primaryPointer is not null && ReferenceEquals(_primaryPointer, e.Pointer))
        {
            if (_binding is null || _binding.IsClosed)
            {
                CancelPrimaryGesture();
            }
            else
            {
                var pointerNow = e.GetPosition(this);
                if (_editTool == MapEditTool.CreatePoint)
                {
                    _createPreviewPoint = pointerNow;
                    InvalidateVisual();
                    e.Handled = true;
                }
                else if (_primaryIsPoint && _primaryObjectId is not null)
                {
                    var dx = pointerNow.X - _primaryOriginPoint.X;
                    var dy = pointerNow.Y - _primaryOriginPoint.Y;
                    if (_primaryDragActive || dx * dx + dy * dy >= EditDragThresholdDips * EditDragThresholdDips)
                    {
                        _primaryDragActive = true;
                        var dragTransform = new ViewportTransform(_binding.Camera, Bounds.Width, Bounds.Height);
                        _dragPreviewWorldPoint = dragTransform.ScreenToWorld(
                            new ViewportLogicalPixel(pointerNow.X, pointerNow.Y));
                        InvalidateVisual();
                        e.Handled = true;
                    }
                }
                else if (_primaryIsGeometry && _primaryObjectId is not null)
                {
                    var dx = pointerNow.X - _primaryOriginPoint.X;
                    var dy = pointerNow.Y - _primaryOriginPoint.Y;
                    if (_primaryDragActive || dx * dx + dy * dy >= EditDragThresholdDips * EditDragThresholdDips)
                    {
                        _primaryDragActive = true;
                        e.Handled = true;
                    }
                }
                else if (_primaryIsVertex && _primaryVertexIndex >= 0)
                {
                    var dx = pointerNow.X - _primaryOriginPoint.X;
                    var dy = pointerNow.Y - _primaryOriginPoint.Y;
                    if (_primaryDragActive || dx * dx + dy * dy >= EditDragThresholdDips * EditDragThresholdDips)
                    {
                        _primaryDragActive = true;
                        var dragTransform = new ViewportTransform(_binding.Camera, Bounds.Width, Bounds.Height);
                        _dragVertexPreviewWorldPoint = dragTransform.ScreenToWorld(
                            new ViewportLogicalPixel(pointerNow.X, pointerNow.Y));
                        InvalidateVisual();
                        e.Handled = true;
                    }
                }
            }
        }

        if (_panPointer is null || !ReferenceEquals(_panPointer, e.Pointer))
        {
            return;
        }

        if (_binding is null || _binding.IsClosed)
        {
            EndPanGesture();
            return;
        }

        var current = e.GetPosition(this);

        // 死区阶段（P2-01）：未越过阈值前不改相机；距离达到阈值才激活平移。
        // 激活瞬间把增量基准点重置为当前点——死区内的位移被丢弃而不是一次性
        // 应用，正式平移从激活点连续起算，不出现首次触发的坐标跳变。
        if (!_panActive)
        {
            var dx = current.X - _panOriginPoint.X;
            var dy = current.Y - _panOriginPoint.Y;
            if (dx * dx + dy * dy < PanActivationThresholdDips * PanActivationThresholdDips)
            {
                e.Handled = true;
                return;
            }

            _panActive = true;
            _lastPanPoint = current;
            e.Handled = true;
            return;
        }

        // 已激活：连续平移。
        var delta = current - _lastPanPoint;
        _lastPanPoint = current;
        if (delta.X == 0 && delta.Y == 0)
        {
            return;
        }

        var transform = new ViewportTransform(_binding.Camera, Bounds.Width, Bounds.Height);
        _binding.SetCamera(transform.Pan(new ViewportLogicalDelta(delta.X, delta.Y)));
        InvalidateVisual();
        CameraChanged?.Invoke();
        e.Handled = true;
    }

    /// <summary>
    /// 释放即结束手势（含未激活的死区/单击）：Avalonia 输入管线保证鼠标
    /// <c>PointerReleased</c> 仅在<b>最后一枚</b>按键释放时发出——仍有按键按住的
    /// 释放走 Move 路径、不产生释放事件（MouseDevice 按 <c>ButtonCount(props)</c>
    /// 分流，12.1.6 已核实），因此混合按键时平移会一直持续到全部按键释放，由这
    /// 唯一的释放事件结束手势；任何"其他按键的释放"都不会错误触发本逻辑或上下文
    /// 菜单。置 <c>Handled</c> 同时阻断 <c>Control.OnPointerReleased</c> 的
    /// <c>ContextRequested</c> 合成（右键单击与拖动释放均不弹上下文菜单）。注意
    /// 不能用 <c>InitialPressMouseButton == Right</c> 判定：多键序列下它记录的是
    /// 最后一次<b>单独按下</b>的键，不可靠。
    /// </summary>
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        if (_primaryPointer is not null && ReferenceEquals(_primaryPointer, e.Pointer))
        {
            CompletePrimaryGesture(e);
            e.Handled = true;
        }

        if (_panPointer is not null && ReferenceEquals(_panPointer, e.Pointer))
        {
            EndPanGesture();
            e.Handled = true;
        }

        base.OnPointerReleased(e);
    }

    private void CompletePrimaryGesture(PointerReleasedEventArgs e)
    {
        var tool = _editTool;
        var objectId = _primaryObjectId;
        var isPoint = _primaryIsPoint;
        var isGeometry = _primaryIsGeometry;
        var isVertex = _primaryIsVertex;
        var vertexIndex = _primaryVertexIndex;
        var dragActive = _primaryDragActive;
        var originPoint = _primaryOriginPoint;
        var binding = _binding;
        var pointer = e.GetPosition(this);
        var pointerToRelease = _primaryPointer;
        ClearPrimaryGestureState();
        pointerToRelease?.Capture(null);

        if (binding is null || binding.IsClosed)
        {
            InvalidateVisual();
            return;
        }

        ScenePoint ToWorld() =>
            new ViewportTransform(binding.Camera, Bounds.Width, Bounds.Height)
                .ScreenToWorld(new ViewportLogicalPixel(pointer.X, pointer.Y));

        if (tool == MapEditTool.CreatePoint)
        {
            _createPreviewPoint = null;
            InvalidateVisual();
            CreatePointRequested?.Invoke(ToWorld());
            return;
        }

        _dragPreviewWorldPoint = null;
        if (isPoint && dragActive && objectId is not null)
        {
            var world = ToWorld();
            _selectedWorldPoint = world;
            InvalidateVisual();
            MovePointRequested?.Invoke(objectId.Value, world);
            return;
        }

        if (isGeometry && dragActive && objectId is not null)
        {
            var transform = new ViewportTransform(binding.Camera, Bounds.Width, Bounds.Height);
            var start = transform.ScreenToWorld(
                new ViewportLogicalPixel(originPoint.X, originPoint.Y));
            var end = transform.ScreenToWorld(
                new ViewportLogicalPixel(pointer.X, pointer.Y));
            InvalidateVisual();
            TranslateGeometryRequested?.Invoke(objectId.Value, end.X - start.X, end.Y - start.Y);
            return;
        }

        if (isVertex && dragActive && objectId is not null && vertexIndex >= 0)
        {
            var world = ToWorld();
            _dragVertexPreviewWorldPoint = null;
            InvalidateVisual();
            MoveVertexRequested?.Invoke(objectId.Value, vertexIndex, world);
            return;
        }

        InvalidateVisual();
        SelectionRequested?.Invoke(objectId);
    }

    /// <summary>指针离开视口：状态栏坐标读数回到 —（null 发布）。</summary>
    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        PointerWorldPositionChanged?.Invoke(null);
    }

    protected override void OnKeyDown(Avalonia.Input.KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (_editTool == MapEditTool.Select
            && (_selectedWorldPoint is not null || _selectedGeometryObjectId is not null))
        {
            var step = (e.KeyModifiers & KeyModifiers.Shift) != 0 ? 10d : 1d;
            var dx = 0d;
            var dy = 0d;
            switch (e.Key)
            {
                case Key.Left:
                    dx = -step;
                    break;
                case Key.Right:
                    dx = step;
                    break;
                case Key.Up:
                    dy = -step;
                    break;
                case Key.Down:
                    dy = step;
                    break;
            }

            if (dx != 0d || dy != 0d)
            {
                e.Handled = true;
                NudgeSelectedObjectRequested?.Invoke(dx, dy);
                return;
            }
        }

        if (_editTool == MapEditTool.Select
            && e.Key == Key.Delete
            && _selectedGeometryObjectId is { } selectedGeometryId
            && _selectedGeometryVertexIndex >= 0
            && _selectedGeometryVertexIndex < _selectedGeometryVertices.Length)
        {
            var vertexIndex = _selectedGeometryVertexIndex;
            _selectedGeometryVertexIndex = -1;
            e.Handled = true;
            InvalidateVisual();
            DeleteVertexRequested?.Invoke(selectedGeometryId, vertexIndex);
            return;
        }

        if (_editTool is not (MapEditTool.CreateLine or MapEditTool.CreatePolygon))
        {
            return;
        }

        if (e.Key == Key.Escape)
        {
            CancelDraft();
            DraftChanged?.Invoke(_editTool, 0);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Back)
        {
            if (_draftVertices.Count > 0)
            {
                _draftVertices.RemoveAt(_draftVertices.Count - 1);
                _draftPreviewWorldPoint = _draftVertices.Count > 0 ? _draftVertices[^1] : null;
                DraftChanged?.Invoke(_editTool, _draftVertices.Count);
                InvalidateVisual();
            }

            e.Handled = true;
            return;
        }

        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            TryCommitDraft();
        }
    }

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        EndPanGesture();
        CancelPrimaryGesture();
        base.OnLostFocus(e);
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        ClearPanGestureState();
        ClearPrimaryGestureState();
        InvalidateVisual();
        base.OnPointerCaptureLost(e);
    }

    private void CancelPrimaryGesture()
    {
        var pointer = _primaryPointer;
        ClearPrimaryGestureState();
        pointer?.Capture(null);
    }

    private bool TryHitSelectedVertex(Point pointer, out int vertexIndex)
    {
        vertexIndex = -1;
        if (_binding is null || _binding.IsClosed
            || Bounds.Width <= 0 || Bounds.Height <= 0
            || _selectedGeometryVertices.Length == 0)
        {
            return false;
        }

        const double hitRadius = 8d;
        var bestSquared = hitRadius * hitRadius;
        var transform = new ViewportTransform(_binding.Camera, Bounds.Width, Bounds.Height);
        for (var index = 0; index < _selectedGeometryVertices.Length; index++)
        {
            var screen = transform.WorldToScreen(_selectedGeometryVertices[index]);
            var dx = screen.X - pointer.X;
            var dy = screen.Y - pointer.Y;
            var squared = dx * dx + dy * dy;
            if (squared <= bestSquared)
            {
                bestSquared = squared;
                vertexIndex = index;
            }
        }

        return vertexIndex >= 0;
    }

    private bool TryHitSelectedGeometrySegment(
        Point pointer,
        out int insertIndex,
        out ScenePoint insertWorld)
    {
        insertIndex = -1;
        insertWorld = default;
        if (_binding is null || _binding.IsClosed
            || Bounds.Width <= 0 || Bounds.Height <= 0
            || _selectedGeometryVertices.Length < 2
            || (_selectedGeometryIsClosed && _selectedGeometryVertices.Length < 3))
        {
            return false;
        }

        const double hitRadius = 8d;
        var bestSquared = hitRadius * hitRadius;
        var transform = new ViewportTransform(_binding.Camera, Bounds.Width, Bounds.Height);
        var count = _selectedGeometryVertices.Length;
        var segmentCount = _selectedGeometryIsClosed ? count : count - 1;
        for (var index = 0; index < segmentCount; index++)
        {
            var start = transform.WorldToScreen(_selectedGeometryVertices[index]);
            var end = transform.WorldToScreen(_selectedGeometryVertices[(index + 1) % count]);
            var dx = end.X - start.X;
            var dy = end.Y - start.Y;
            var lengthSquared = dx * dx + dy * dy;
            if (lengthSquared <= double.Epsilon)
            {
                continue;
            }

            var t = ((pointer.X - start.X) * dx + (pointer.Y - start.Y) * dy) / lengthSquared;
            t = Math.Clamp(t, 0d, 1d);
            var projectedX = start.X + dx * t;
            var projectedY = start.Y + dy * t;
            var offsetX = projectedX - pointer.X;
            var offsetY = projectedY - pointer.Y;
            var squared = offsetX * offsetX + offsetY * offsetY;
            if (squared <= bestSquared)
            {
                bestSquared = squared;
                insertIndex = index + 1;
                insertWorld = transform.ScreenToWorld(
                    new ViewportLogicalPixel(projectedX, projectedY));
            }
        }

        return insertIndex >= 0;
    }

    private void ClearPrimaryGestureState()
    {
        _primaryPointer = null;
        _primaryDragActive = false;
        _primaryIsPoint = false;
        _primaryIsGeometry = false;
        _primaryIsVertex = false;
        _primaryVertexIndex = -1;
        _primaryObjectId = null;
        _dragPreviewWorldPoint = null;
        _dragVertexPreviewWorldPoint = null;
        _createPreviewPoint = null;
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (_binding is null || _binding.IsClosed || e.Delta.Y == 0)
        {
            return;
        }

        var factor = Math.Pow(1.2, e.Delta.Y);
        var transform = new ViewportTransform(_binding.Camera, Bounds.Width, Bounds.Height);
        _binding.SetCamera(transform.ZoomAt(new ViewportLogicalPixel(e.GetPosition(this).X, e.GetPosition(this).Y), factor));
        InvalidateVisual();
        CameraChanged?.Invoke();
        e.Handled = true;
    }

    /// <summary>结束右键手势：释放捕获并清除全部手势状态（含阈值激活标志）。</summary>
    private void EndPanGesture()
    {
        var pointer = _panPointer;
        ClearPanGestureState();
        pointer?.Capture(null);
    }

    /// <summary>仅清除手势状态（捕获已被系统夺回时使用，不再重复释放捕获）。</summary>
    private void ClearPanGestureState()
    {
        _panPointer = null;
        _panActive = false;
    }

    private void OnSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        PushViewportSize();
        InvalidateVisual();
    }

    private void OnTopLevelScalingChanged(object? sender, EventArgs e)
    {
        PushViewportSize();
        InvalidateVisual();
    }

    /// <summary>尺寸 / DPI 变化 → 经 binding.OnViewportChanged 缓存并推进视口代。</summary>
    private void PushViewportSize()
    {
        if (_binding is null)
        {
            return;
        }

        var scaling = _topLevel?.RenderScaling ?? 1.0;
        var cameraBefore = _binding.Camera;
        _binding.OnViewportChanged(Bounds.Width, Bounds.Height, scaling);
        if (_binding.Camera != cameraBefore)
        {
            // 尺寸/DPI 变化可能触发默认取景重算（尚未手动调相机时）；同步通知读数。
            CameraChanged?.Invoke();
        }
    }
}
