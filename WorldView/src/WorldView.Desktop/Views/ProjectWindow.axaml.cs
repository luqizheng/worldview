using System;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using WorldView.Application.Abstractions;
using WorldView.Application.Sessions;
using WorldView.Desktop.Rendering;
using WorldView.Desktop.ViewModels;
using WorldView.Presentation.Scene;

namespace WorldView.Desktop.Views;

/// <summary>
/// 项目工作区窗口（WP-30B 3A 统一生命周期 + WP-30C-UI-LAYOUT-03 布局）：
/// - 命令入口（CloseProjectCommand）与 Window.Closing 入口汇聚同一 C2 编排
///   （<see cref="ProjectWorkspaceViewModel.CloseProjectLifetimeAsync"/>）——两入口
///   并发触发时共享同一编排任务，不并行、不重复释放；
/// - Closing 先取消本次立即关闭，接入编排并等待：成功路径由 ProjectClosed（编排
///   步骤 4，会话已 Closed）置 <see cref="_allowClose"/> 后重入 Closing 放行；
///   失败路径保留窗口并复位在途标记，用户可再次关闭重试（统一裁决 2.2）；
/// - 窗口销毁时按订阅时的实例退订，避免 DataContext 切换导致订阅泄漏；
/// - 布局层职责（WP-30C-UI-LAYOUT-03）：快速打开对话框（Ctrl+P / Session Tab「+」/
///   空态按钮共用）、Project Content 双击打开、键盘导航（Ctrl+W 关闭当前地图、
///   Ctrl+Tab 切换、Ctrl+1…9 跳转、Ctrl+=/- 缩放）、缩放与指针世界坐标读数——
///   全部复用 ViewModel 既有编排，不新增第二条生命周期路径。
/// </summary>
public partial class ProjectWindow : Window
{
    /// <summary>工具栏放大/缩小的单步缩放系数（与滚轮一致，1.2^N）。</summary>
    private const double ZoomStep = 1.2;

    private bool _allowClose;
    private bool _closeInProgress;
    private ProjectWorkspaceViewModel? _subscribedViewModel;
    private MapViewportControl? _viewportControl;
#if DEBUG
    // 仅 Debug 编译：一次性故障注入的可见武装入口（Release 无此字段 / 快捷键 / 分支）。
    private readonly string _debugBaseTitle;
#endif

    public ProjectWindow()
    {
        InitializeComponent();
#if DEBUG
        _debugBaseTitle = Title ?? string.Empty;
#endif

        // 标题栏关闭也必须走项目会话关闭流程，不能只销毁窗口而遗留活动会话。
        Closing += async (_, e) =>
        {
            if (_allowClose)
            {
                return;
            }

            e.Cancel = true;
            if (_closeInProgress)
            {
                return;
            }

            if (DataContext is not ProjectWorkspaceViewModel vm)
            {
                _allowClose = true;
                Close();
                return;
            }

            _closeInProgress = true;
            try
            {
                // 与命令路径共享同一 C2 编排任务（幂等契约）：进行中的编排不重复启动。
                await vm.CloseProjectLifetimeAsync().ConfigureAwait(true);
            }
            catch (Exception ex)
            {
                // 编排体已记录诊断；此处呈现失败并保留窗口（重试入口）。
                vm.WorkspaceStatusText = $"项目关闭失败：{ex.Message}（可再次关闭重试；详见日志）";
            }
            finally
            {
                // 成功路径由 ProjectClosed 关闭窗口；失败路径取消本次关闭但保留再次尝试能力。
                _closeInProgress = false;
#if DEBUG
                // 故障被消费后同步撤下标题栏武装标记，避免误导后续重试。
                RefreshDebugFaultTitle();
#endif
            }
        };

        // 项目会话关闭 → 允许并执行最终窗口关闭（返回启动面）。
        PropertyChanged += (_, e) =>
        {
            if (e.Property.Name != nameof(DataContext))
            {
                return;
            }

            if (_subscribedViewModel is { } old)
            {
                old.ProjectClosed -= OnProjectClosed;
                old.PropertyChanged -= OnViewModelPropertyChanged;
            }

            _subscribedViewModel = e.NewValue as ProjectWorkspaceViewModel;
            if (_subscribedViewModel is { } fresh)
            {
                fresh.ProjectClosed += OnProjectClosed;
                fresh.PropertyChanged += OnViewModelPropertyChanged;
                UpdateZoomReadout();
            }
        };

        // 窗口销毁时按订阅时的实例退订，避免 DataContext 已切换导致订阅泄漏。
        Closed += (_, _) =>
        {
            if (_subscribedViewModel is { } closed)
            {
                closed.ProjectClosed -= OnProjectClosed;
                closed.PropertyChanged -= OnViewModelPropertyChanged;
            }

            _subscribedViewModel = null;
        };

#if DEBUG
        KeyDown += OnDebugFaultKeyDown;
#endif
        // 键盘导航（Ctrl/Cmd 修饰；macOS 上 Meta=⌘ 同样接受）。
        KeyDown += OnGlobalKeyDown;

        // 地图列表在窗口加载后拉取（经 Core Domain 查询端口；未实现时显示依赖门槛）。
        Opened += (_, _) =>
        {
            if (DataContext is ProjectWorkspaceViewModel loaded)
            {
                _ = loaded.LoadMapsAsync();
            }
        };
    }

#if DEBUG
    /// <summary>
    /// 人工验收专用入口：Ctrl+Shift+F9 武装一次性 Publisher 阶段关闭故障。
    /// </summary>
    private void OnDebugFaultKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.F9
            || (e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Shift))
                != (KeyModifiers.Control | KeyModifiers.Shift))
        {
            return;
        }

        DebugCloseFault.ArmOnce();
        RefreshDebugFaultTitle();
        if (DataContext is ProjectWorkspaceViewModel vm)
        {
            vm.WorkspaceStatusText =
                "[DEBUG] 一次性关闭故障已武装（Publisher 阶段）：首次点击 X 将失败，窗口保留；再次点击 X 正常关闭。";
        }

        e.Handled = true;
    }

    private void RefreshDebugFaultTitle()
        => Title = _debugBaseTitle
            + (DebugCloseFault.IsArmed ? DebugCloseFault.ArmedTitleSuffix : string.Empty);
#endif

    /// <summary>
    /// 全局键盘导航（WP-30C-UI-LAYOUT-03）：Ctrl/Cmd+P 快速打开、Ctrl+W 关闭当前
    /// 地图工作区、Ctrl+Tab[/Shift+Tab] 切换地图、Ctrl+1…9 跳转、Ctrl+=/- 缩放。
    /// 在途打开（Loading）期间 P/W/Tab 一律忽略（与入口守卫同一策略）。
    /// </summary>
    private void OnGlobalKeyDown(object? sender, KeyEventArgs e)
    {
        var commandHeld = (e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0;
        if (!commandHeld)
        {
            if (e.Key == Key.Delete && DataContext is ProjectWorkspaceViewModel deleteVm && deleteVm.CanDeleteSelectedObject)
            {
                _ = DeleteSelectedFromKeyboardAsync(deleteVm);
                e.Handled = true;
            }

            return;
        }

        switch (e.Key)
        {
            case Key.Z:
                if (DataContext is ProjectWorkspaceViewModel undoVm)
                {
                    _ = (e.KeyModifiers & KeyModifiers.Shift) != 0
                        ? RedoFromKeyboardAsync(undoVm)
                        : UndoFromKeyboardAsync(undoVm);
                    e.Handled = true;
                }

                break;
            case Key.Y:
                if (DataContext is ProjectWorkspaceViewModel redoVm)
                {
                    _ = RedoFromKeyboardAsync(redoVm);
                    e.Handled = true;
                }

                break;
            case Key.P:
                _ = ShowOpenMapDialogAsync();
                e.Handled = true;
                break;
            case Key.W:
                CloseCurrentWorkspace();
                e.Handled = true;
                break;
            case Key.Tab:
                CycleWorkspaceTab((e.KeyModifiers & KeyModifiers.Shift) != 0);
                e.Handled = true;
                break;
            case Key.OemPlus or Key.Add:
                _viewportControl?.ZoomAtCenter(ZoomStep);
                e.Handled = true;
                break;
            case Key.OemMinus or Key.Subtract:
                _viewportControl?.ZoomAtCenter(1 / ZoomStep);
                e.Handled = true;
                break;
            default:
                var digit = e.Key - Key.D1;
                if (digit is >= 0 and < 9)
                {
                    JumpToWorkspace(digit);
                    e.Handled = true;
                }

                break;
        }
    }

    private void OnProjectClosed()
    {
        _allowClose = true;
        Close();
    }

    /// <summary>选中工作区变化 → 刷新视口宿主（M1：单视口，1 工作区 = 1 Binding = 1 控件）。</summary>
    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ProjectWorkspaceViewModel.SelectedWorkspace))
        {
            RefreshViewportHost();
        }
        else if (e.PropertyName is nameof(ProjectWorkspaceViewModel.SelectedObjectWorldPoint)
            or nameof(ProjectWorkspaceViewModel.SelectedObjectId))
        {
            UpdateViewportSelection();
        }
    }

    /// <summary>
    /// 为选中工作区创建/替换视口控件；无选中或 Binding 已关闭时清空宿主。
    /// 替换时按实例退订旧控件的相机/指针事件，新控件 Bind 后立即刷新读数。
    /// </summary>
    private void RefreshViewportHost()
    {
        if (DataContext is not ProjectWorkspaceViewModel vm)
        {
            return;
        }

        if (_viewportControl is not null)
        {
            _viewportControl.CameraChanged -= OnViewportCameraChanged;
            _viewportControl.PointerWorldPositionChanged -= OnPointerWorldPositionChanged;
            _viewportControl.SelectionRequested -= OnViewportSelectionRequested;
            _viewportControl.CreatePointRequested -= OnViewportCreatePointRequested;
            _viewportControl.MovePointRequested -= OnViewportMovePointRequested;
            _viewportControl.TranslateGeometryRequested -= OnViewportTranslateGeometryRequested;
            _viewportControl.NudgeSelectedObjectRequested -= OnViewportNudgeSelectedObjectRequested;
            _viewportControl.MoveVertexRequested -= OnViewportMoveVertexRequested;
            _viewportControl.InsertVertexRequested -= OnViewportInsertVertexRequested;
            _viewportControl.DeleteVertexRequested -= OnViewportDeleteVertexRequested;
            _viewportControl.GeometryDraftCommitRequested -= OnViewportGeometryDraftCommitRequested;
            _viewportControl.DraftChanged -= OnViewportDraftChanged;
        }

        var workspace = vm.SelectedWorkspace;
        var binding = workspace is null ? null : vm.GetViewportBinding(workspace);
        if (binding is null)
        {
            _viewportControl = null;
            ViewportHost.Content = null;
            UpdateZoomReadout();
            OnPointerWorldPositionChanged(null);
            return;
        }

        var control = new MapViewportControl();
        control.CameraChanged += OnViewportCameraChanged;
        control.PointerWorldPositionChanged += OnPointerWorldPositionChanged;
        control.SelectionRequested += OnViewportSelectionRequested;
        control.CreatePointRequested += OnViewportCreatePointRequested;
        control.MovePointRequested += OnViewportMovePointRequested;
        control.TranslateGeometryRequested += OnViewportTranslateGeometryRequested;
        control.NudgeSelectedObjectRequested += OnViewportNudgeSelectedObjectRequested;
        control.MoveVertexRequested += OnViewportMoveVertexRequested;
        control.InsertVertexRequested += OnViewportInsertVertexRequested;
        control.DeleteVertexRequested += OnViewportDeleteVertexRequested;
        control.GeometryDraftCommitRequested += OnViewportGeometryDraftCommitRequested;
        control.DraftChanged += OnViewportDraftChanged;
        control.Bind(binding);
        _viewportControl = control;
        ViewportHost.Content = control;
        UpdateViewportSelection();
        UpdateZoomReadout();
    }

    private void UpdateViewportSelection()
    {
        if (_viewportControl is null)
        {
            return;
        }

        var vm = DataContext as ProjectWorkspaceViewModel;
        _viewportControl.SetSelectedWorldPoint(vm?.SelectedObjectWorldPoint);
        if (vm is not null
            && vm.TryGetSelectedGeometryOverlay(vm.SelectedObjectId, out var vertices, out var isClosed))
        {
            _viewportControl.SetSelectedGeometry(vm.SelectedObjectId, vertices, isClosed);
        }
        else
        {
            _viewportControl.SetSelectedGeometry(null, null, isClosed: false);
        }
    }

    private void OnViewportSelectionRequested(Guid? objectIdentityId)
    {
        if (DataContext is ProjectWorkspaceViewModel vm)
        {
            vm.SelectObject(objectIdentityId);
            UpdateViewportSelection();
        }
    }

    private async void OnViewportCreatePointRequested(ScenePoint world)
    {
        if (DataContext is not ProjectWorkspaceViewModel vm)
        {
            return;
        }

        await vm.CreatePointAtAsync(world).ConfigureAwait(true);
        if (vm.HasSelectedObject && _viewportControl is not null)
        {
            _viewportControl.EditTool = MapEditTool.Select;
        }

        UpdateViewportSelection();
    }

    private async void OnViewportGeometryDraftCommitRequested(
        MapEditTool tool,
        System.Collections.Generic.IReadOnlyList<ScenePoint> vertices)
    {
        if (DataContext is not ProjectWorkspaceViewModel vm)
        {
            return;
        }

        var previousSelectedId = vm.SelectedObjectId;
        if (tool == MapEditTool.CreatePolygon)
        {
            await vm.CreatePolygonAsync(vertices).ConfigureAwait(true);
        }
        else
        {
            await vm.CreateLineAsync(vertices).ConfigureAwait(true);
        }

        if (vm.SelectedObjectId != previousSelectedId
            && vm.HasSelectedObject
            && _viewportControl is not null)
        {
            _viewportControl.EditTool = MapEditTool.Select;
        }

        UpdateViewportSelection();
    }

    private void OnViewportDraftChanged(MapEditTool tool, int vertexCount)
    {
        if (DataContext is not ProjectWorkspaceViewModel vm)
        {
            return;
        }

        var label = tool == MapEditTool.CreatePolygon ? "面" : "线";
        var minimum = tool == MapEditTool.CreatePolygon ? 3 : 2;
        if (vertexCount == 0)
        {
            vm.WorkspaceStatusText =
                $"创建{label}：单击左键添加顶点（至少 {minimum} 个）；Enter/双击提交，Backspace 删除上一顶点，Esc 取消。";
            return;
        }

        vm.WorkspaceStatusText = vertexCount < minimum
            ? $"创建{label}：已添加 {vertexCount} 个顶点，至少还需要 {minimum - vertexCount} 个；Enter/双击提交，Backspace 删除上一顶点，Esc 取消。"
            : $"创建{label}：已添加 {vertexCount} 个顶点；Enter/双击提交，Backspace 删除上一顶点，Esc 取消。";
    }

    private async void OnViewportMovePointRequested(Guid objectIdentityId, ScenePoint world)
    {
        if (DataContext is not ProjectWorkspaceViewModel vm)
        {
            return;
        }

        await vm.MoveSelectedPointAsync(objectIdentityId, world).ConfigureAwait(true);
        UpdateViewportSelection();
    }

    private async void OnViewportTranslateGeometryRequested(Guid objectIdentityId, double deltaX, double deltaY)
    {
        if (DataContext is not ProjectWorkspaceViewModel vm)
        {
            return;
        }

        await vm.TranslateSelectedGeometryAsync(objectIdentityId, deltaX, deltaY).ConfigureAwait(true);
        UpdateViewportSelection();
    }

    private async void OnViewportNudgeSelectedObjectRequested(double deltaX, double deltaY)
    {
        if (DataContext is not ProjectWorkspaceViewModel vm)
        {
            return;
        }

        await vm.NudgeSelectedObjectAsync(deltaX, deltaY).ConfigureAwait(true);
        UpdateViewportSelection();
    }

    private async void OnViewportMoveVertexRequested(Guid objectIdentityId, int vertexIndex, ScenePoint world)
    {
        if (DataContext is not ProjectWorkspaceViewModel vm)
        {
            return;
        }

        await vm.MoveSelectedVertexAsync(objectIdentityId, vertexIndex, world).ConfigureAwait(true);
        UpdateViewportSelection();
    }

    private async void OnViewportInsertVertexRequested(Guid objectIdentityId, int insertIndex, ScenePoint world)
    {
        if (DataContext is not ProjectWorkspaceViewModel vm)
        {
            return;
        }

        await vm.InsertSelectedVertexAsync(objectIdentityId, insertIndex, world).ConfigureAwait(true);
        UpdateViewportSelection();
    }

    private async void OnViewportDeleteVertexRequested(Guid objectIdentityId, int vertexIndex)
    {
        if (DataContext is not ProjectWorkspaceViewModel vm)
        {
            return;
        }

        await vm.DeleteSelectedVertexAsync(objectIdentityId, vertexIndex).ConfigureAwait(true);
        UpdateViewportSelection();
    }

    private void OnSelectToolClick(object? sender, RoutedEventArgs e)
    {
        if (_viewportControl is not null)
        {
            _viewportControl.EditTool = MapEditTool.Select;
            _viewportControl.Focus();
        }

        if (DataContext is ProjectWorkspaceViewModel vm)
        {
            vm.WorkspaceStatusText = "选择工具：左键选择对象；选中点后按住左键拖动可移动。";
        }
    }

    private void OnCreatePointToolClick(object? sender, RoutedEventArgs e)
    {
        if (_viewportControl is null)
        {
            return;
        }

        _viewportControl.EditTool = MapEditTool.CreatePoint;
        _viewportControl.Focus();
        if (DataContext is ProjectWorkspaceViewModel vm)
        {
            vm.WorkspaceStatusText = "创建点：在地图上单击放置新点。";
        }
    }

    private void OnCreateLineToolClick(object? sender, RoutedEventArgs e)
        => SelectDraftTool(MapEditTool.CreateLine, "线", 2);

    private void OnCreatePolygonToolClick(object? sender, RoutedEventArgs e)
        => SelectDraftTool(MapEditTool.CreatePolygon, "面", 3);

    private void SelectDraftTool(MapEditTool tool, string label, int minimumVertices)
    {
        if (_viewportControl is null)
        {
            return;
        }

        _viewportControl.EditTool = tool;
        _viewportControl.Focus();
        if (DataContext is ProjectWorkspaceViewModel vm)
        {
            vm.WorkspaceStatusText =
                $"创建{label}：单击左键添加顶点（至少 {minimumVertices} 个）；Enter/双击提交，Backspace 删除上一顶点，Esc 取消。";
        }
    }

    private async void OnInitializeEditingClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is ProjectWorkspaceViewModel vm)
        {
            await vm.InitializeMapEditingAsync().ConfigureAwait(true);
            UpdateViewportSelection();
        }
    }

    private async void OnUndoEditClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is ProjectWorkspaceViewModel vm)
        {
            await vm.UndoMapEditAsync().ConfigureAwait(true);
            UpdateViewportSelection();
        }
    }

    private async void OnRedoEditClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is ProjectWorkspaceViewModel vm)
        {
            await vm.RedoMapEditAsync().ConfigureAwait(true);
            UpdateViewportSelection();
        }
    }

    private async void OnDeleteSelectedClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is ProjectWorkspaceViewModel vm)
        {
            await vm.DeleteSelectedObjectAsync().ConfigureAwait(true);
            UpdateViewportSelection();
        }
    }

    private async void OnExportViewportPngClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not ProjectWorkspaceViewModel vm)
        {
            return;
        }

        if (vm.SelectedWorkspace is not { } workspace)
        {
            vm.WorkspaceStatusText = "当前没有打开的地图工作区，无法导出 PNG。";
            return;
        }

        var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storage is null || !storage.CanSave)
        {
            vm.WorkspaceStatusText = "当前环境不支持选择导出文件位置。";
            return;
        }

        try
        {
            var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "导出当前视口为 PNG",
                SuggestedFileName = SuggestViewportPngFileName(workspace.MapName),
                DefaultExtension = "png",
                ShowOverwritePrompt = true,
                FileTypeChoices = new[]
                {
                    new FilePickerFileType("PNG 图像") { Patterns = new[] { "*.png" } },
                },
            }).ConfigureAwait(true);
            if (file is null)
            {
                return;
            }

            var path = file.TryGetLocalPath();
            if (string.IsNullOrWhiteSpace(path))
            {
                vm.WorkspaceStatusText = "无法获取本地导出路径，导出已取消。";
                return;
            }

            vm.ExportSelectedViewportPng(path);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            vm.WorkspaceStatusText = $"导出 PNG 失败：{exception.Message}";
        }
    }

    private static string SuggestViewportPngFileName(string mapName)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var builder = new System.Text.StringBuilder(mapName.Length);
        foreach (var ch in mapName.Trim())
        {
            builder.Append(Array.IndexOf(invalid, ch) >= 0 ? '_' : ch);
        }

        var stem = builder.ToString().Trim().TrimEnd('.');
        return (stem.Length > 0 ? stem : "map") + ".png";
    }

    private async void OnSaveObjectNameClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is ProjectWorkspaceViewModel vm)
        {
            await vm.SaveSelectedObjectNameAsync().ConfigureAwait(true);
            UpdateViewportSelection();
        }
    }

    private async void OnInspectorNameKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
        {
            return;
        }

        e.Handled = true;
        if (DataContext is ProjectWorkspaceViewModel vm)
        {
            await vm.SaveSelectedObjectNameAsync().ConfigureAwait(true);
            UpdateViewportSelection();
        }
    }

    private async void OnSaveObjectAttributeClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is ProjectWorkspaceViewModel vm)
        {
            await vm.SaveSelectedObjectAttributeAsync().ConfigureAwait(true);
            UpdateViewportSelection();
        }
    }

    private async void OnSavePointCoordinatesClick(object? sender, RoutedEventArgs e)
    {
        await SaveSelectedPointCoordinatesAsync();
    }

    private async void OnInspectorCoordinateKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
        {
            return;
        }

        e.Handled = true;
        await SaveSelectedPointCoordinatesAsync();
    }

    private async Task SaveSelectedPointCoordinatesAsync()
    {
        if (DataContext is ProjectWorkspaceViewModel vm)
        {
            await vm.SaveSelectedPointCoordinatesAsync().ConfigureAwait(true);
            UpdateViewportSelection();
        }
    }

    private async void OnApplyGeometryTranslateClick(object? sender, RoutedEventArgs e)
    {
        await TranslateSelectedGeometryByInputAsync();
    }

    private async void OnInspectorGeometryDeltaKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
        {
            return;
        }

        e.Handled = true;
        await TranslateSelectedGeometryByInputAsync();
    }

    private async Task TranslateSelectedGeometryByInputAsync()
    {
        if (DataContext is ProjectWorkspaceViewModel vm)
        {
            await vm.TranslateSelectedObjectByInputAsync().ConfigureAwait(true);
            UpdateViewportSelection();
        }
    }

    private async Task UndoFromKeyboardAsync(ProjectWorkspaceViewModel vm)
    {
        await vm.UndoMapEditAsync().ConfigureAwait(true);
        UpdateViewportSelection();
    }

    private async Task RedoFromKeyboardAsync(ProjectWorkspaceViewModel vm)
    {
        await vm.RedoMapEditAsync().ConfigureAwait(true);
        UpdateViewportSelection();
    }

    private async Task DeleteSelectedFromKeyboardAsync(ProjectWorkspaceViewModel vm)
    {
        await vm.DeleteSelectedObjectAsync().ConfigureAwait(true);
        UpdateViewportSelection();
    }

    /// <summary>相机变化（平移/缩放/适应窗口/Demo 生成）→ 同步工具栏与状态栏缩放读数。</summary>
    private void OnViewportCameraChanged() => UpdateZoomReadout();

    /// <summary>指针世界坐标（状态栏读数；离开视口/无相机时显示 —）。UI 线程专用。</summary>
    private void OnPointerWorldPositionChanged(ScenePoint? world)
        => PointerPositionText.Text = world is { } w
            ? $"X {w.X.ToString("F1", CultureInfo.InvariantCulture)}  Y {w.Y.ToString("F1", CultureInfo.InvariantCulture)}"
            : "X —  Y —";

    /// <summary>缩放读数（百分比；无存活视口时显示 —）。UI 线程专用。</summary>
    private void UpdateZoomReadout()
    {
        var zoom = _viewportControl?.CurrentZoom;
        var text = double.IsFinite(zoom.GetValueOrDefault(double.NaN))
            ? $"{Math.Round(zoom.GetValueOrDefault() * 100)}%"
            : "—";
        ToolbarZoomText.Text = text;
        StatusBarZoomText.Text = $"缩放 {text}";
    }

    /// <summary>
    /// 快速打开对话框（Ctrl+P / Session Tab「+」/ 空态「打开地图」按钮的唯一入口）：
    /// 对话框只产出选中的地图，真正的打开交给 <see cref="ProjectWorkspaceViewModel
    /// .OpenMapAsync(MapSummary, CancellationToken)"/> 唯一编排。Loading 在途时忽略；
    /// 项目中无地图时给出状态提示（对话框空转没有意义）。
    /// </summary>
    private async void OnOpenMapDialogClick(object? sender, RoutedEventArgs e)
        => await ShowOpenMapDialogAsync().ConfigureAwait(true);

    private async System.Threading.Tasks.Task ShowOpenMapDialogAsync()
    {
        if (DataContext is not ProjectWorkspaceViewModel vm || vm.IsOpeningMap)
        {
            return;
        }

        if (vm.Maps.Count == 0)
        {
            vm.WorkspaceStatusText = "项目中还没有地图。请先在 Project Content 页创建。";
            return;
        }

        try
        {
            var dialog = new OpenMapDialog(new OpenMapDialogViewModel(vm.Maps.ToList()));
            var selected = await dialog.ShowDialog<MapSummary?>(this).ConfigureAwait(true);
            if (selected is not null)
            {
                await vm.OpenMapAsync(selected).ConfigureAwait(true);
            }
        }
        catch (Exception ex)
        {
            // 对话框自身流程异常兜底；打开错误已由 VM 状态机呈现。
            vm.WorkspaceStatusText = $"打开地图流程异常：{ex.Message}";
        }
    }

    /// <summary>Ctrl+W：关闭当前地图工作区（只关会话，不删数据；Loading 在途忽略）。</summary>
    private async void CloseCurrentWorkspace()
    {
        if (DataContext is not ProjectWorkspaceViewModel vm || vm.IsOpeningMap)
        {
            return;
        }

        var workspace = vm.SelectedWorkspace;
        if (workspace is null)
        {
            return;
        }

        try
        {
            await vm.CloseTabAsync(workspace).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            vm.WorkspaceStatusText = $"关闭工作区失败：{ex.Message}";
        }
    }

    /// <summary>Ctrl+Tab[/Shift+Tab]：在工作区 Tab 间循环切换（无工作区时空操作）。</summary>
    private void CycleWorkspaceTab(bool backwards)
    {
        if (DataContext is not ProjectWorkspaceViewModel vm || vm.Workspaces.Count == 0)
        {
            return;
        }

        var current = vm.Workspaces.IndexOf(vm.SelectedWorkspace!);
        var next = (current + (backwards ? -1 : 1) + vm.Workspaces.Count) % vm.Workspaces.Count;
        vm.SelectedWorkspace = vm.Workspaces[next];
    }

    /// <summary>Ctrl+1…9：跳转到第 N 个工作区 Tab（超出范围时空操作）。</summary>
    private void JumpToWorkspace(int index)
    {
        if (DataContext is not ProjectWorkspaceViewModel vm
            || index < 0 || index >= vm.Workspaces.Count)
        {
            return;
        }

        vm.SelectedWorkspace = vm.Workspaces[index];
    }

    /// <summary>
    /// Project Content 地图条目双击：单击仅选中（ListBox 既有语义），双击经
    /// <see cref="ProjectWorkspaceViewModel.OpenMapAsync(MapSummary,
    /// CancellationToken)"/> 打开——快速激活既有会话、Loading 守卫与防重复全部在
    /// VM 唯一编排内；打开发起即聚焦 Map Editor 页（加载反馈随之可见）。
    /// Loading 在途时直接忽略（权威入口守卫会拒绝并呈现状态）。
    /// </summary>
    private async void OnMapListDoubleTapped(object? sender, TappedEventArgs e)
    {
        e.Handled = true;
        if (DataContext is not ProjectWorkspaceViewModel vm || vm.IsOpeningMap)
        {
            return;
        }

        if (sender is Border { DataContext: MapSummary map })
        {
            await vm.OpenMapAsync(map).ConfigureAwait(true);
        }
    }

    /// <summary>
    /// 内容列表双击对象：先确保该对象被选中，再将其几何中心移到视口中心并保持当前缩放。
    /// 只响应真实列表项上的双击，忽略滚动条/空白区域。
    /// </summary>
    private void OnMapObjectListDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is not ProjectWorkspaceViewModel vm
            || _viewportControl is null
            || sender is not ListBox list
            || list.SelectedItem is not MapObjectListItem item
            || e.Source is not Visual source
            || source.FindAncestorOfType<ListBoxItem>() is null)
        {
            return;
        }

        e.Handled = true;
        if (vm.SelectedObjectId != item.ObjectIdentityId)
        {
            vm.SelectObject(item.ObjectIdentityId);
        }

        if (!vm.TryGetSelectedObjectFocusPoint(out var focusPoint)
            || !_viewportControl.CenterOnWorldPoint(focusPoint))
        {
            vm.WorkspaceStatusText = "定位对象失败：当前场景尚未发布或对象缺少可定位几何。";
            return;
        }

        vm.WorkspaceStatusText = $"已将视口居中到「{item.Name}」（保持当前缩放）。";
        _viewportControl.Focus();
    }

    /// <summary>工具栏放大（视口中心锚点；复用滚轮同一 ZoomAt 数学）。</summary>
    private void OnZoomInClick(object? sender, RoutedEventArgs e)
        => _viewportControl?.ZoomAtCenter(ZoomStep);

    /// <summary>工具栏缩小（视口中心锚点；复用滚轮同一 ZoomAt 数学）。</summary>
    private void OnZoomOutClick(object? sender, RoutedEventArgs e)
        => _viewportControl?.ZoomAtCenter(1 / ZoomStep);

    /// <summary>
    /// 适应窗口：诊断地图按其世界范围适配；正式地图优先按权威 Map Extent，
    /// 其次按已发布内容 RenderBounds 适配。无可用范围时如实提示。
    /// </summary>
    private void OnZoomToFitClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not ProjectWorkspaceViewModel vm)
        {
            return;
        }

        if (_viewportControl is null)
        {
            vm.WorkspaceStatusText = "请先打开并选中一个地图工作区，再使用适应窗口。";
            return;
        }

        vm.WorkspaceStatusText = _viewportControl.ZoomToFit()
            ? "已按当前视口适配显示范围。"
            : "当前地图暂无可适配的显示范围（请先打开地图并等待场景发布）。";
    }

    /// <summary>
    /// 聚焦选中对象：点为保持当前缩放居中；线/面按选中几何包围盒适配视口（极小对象
    /// 最多放大到当前缩放或 200% 中较大者）。只改变瞬态相机，不修改快照或撤销历史。
    /// </summary>
    private void OnFocusSelectionClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not ProjectWorkspaceViewModel vm)
        {
            return;
        }

        if (_viewportControl is null)
        {
            vm.WorkspaceStatusText = "请先打开并选中一个地图工作区，再聚焦选中对象。";
            return;
        }

        if (!vm.TryGetSelectedObjectBounds(out var bounds)
            || !_viewportControl.FocusOnBounds(bounds))
        {
            vm.WorkspaceStatusText = "聚焦选中对象失败：请先选中对象并等待场景发布。";
            return;
        }

        vm.WorkspaceStatusText = vm.IsSelectedPoint
            ? $"已将视口居中到「{vm.SelectedObjectName}」（点保持当前缩放）。"
            : $"已按选中对象范围聚焦「{vm.SelectedObjectName}」。";
        _viewportControl.Focus();
    }

    /// <summary>
    /// Tab 关闭按钮（WP-30C-UI-TABS-01）：只关闭对应 MapWorkspaceSession（经
    /// ViewModel 唯一核心路径）；不删除地图数据、不关闭项目会话。
    /// </summary>
    private async void OnTabCloseClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: MapWorkspaceSession workspace }
            || DataContext is not ProjectWorkspaceViewModel vm)
        {
            return;
        }

        try
        {
            await vm.CloseTabAsync(workspace).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            vm.WorkspaceStatusText = $"关闭工作区失败：{ex.Message}";
        }
    }

    /// <summary>生成仅驻留内存的诊断地图，用真实视口相机路径验收平移、缩放与 DPI。</summary>
    private void OnGenerateDemoMapClick(object? sender, RoutedEventArgs e)
    {
        if (_viewportControl is null)
        {
            if (DataContext is ProjectWorkspaceViewModel vm)
                vm.WorkspaceStatusText = "请先打开并选中一个地图工作区，再生成 Demo 地图。";
            return;
        }

        _viewportControl.GenerateDemoMap();
        if (DataContext is ProjectWorkspaceViewModel workspaceViewModel)
        {
            workspaceViewModel.WorkspaceStatusText =
                "Demo 地图已生成。右键拖动平移，滚轮缩放；此诊断内容仅驻留内存，不会保存到项目。";
        }
    }

    /// <summary>
    /// 创建地图（WP-20a）：打开创建对话框，经会话绑定的 CreateMapUseCase 正式创建；
    /// 成功后只刷新地图列表（不自动打开工作区），取消/失败无任何持久化变化。
    /// </summary>
    private async void OnCreateMapClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not ProjectWorkspaceViewModel vm)
        {
            return;
        }

        try
        {
            var dialog = new CreateMapDialog
            {
                DataContext = new CreateMapDialogViewModel(vm.CreateMap),
            };
            var created = await dialog.ShowDialog<bool>(this);
            if (created)
            {
                await vm.LoadMapsAsync();
            }
        }
        catch (Exception ex)
        {
            // 创建错误已在对话框内呈现；此处只兜底对话框流程自身异常，不影响会话。
            vm.WorkspaceStatusText = $"创建地图流程异常：{ex.Message}";
        }
    }
}
