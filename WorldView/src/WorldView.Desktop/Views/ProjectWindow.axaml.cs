using System;
using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using WorldView.Application.Abstractions;
using WorldView.Application.Sessions;
using WorldView.Desktop.Rendering;
using WorldView.Desktop.ViewModels;

namespace WorldView.Desktop.Views;

/// <summary>
/// 项目工作区窗口（WP-30B 3A 统一生命周期 + WP-30C-UI-LAYOUT-02 布局）：
/// - 命令入口（CloseProjectCommand）与 Window.Closing 入口汇聚同一 C2 编排
///   （<see cref="ProjectWorkspaceViewModel.CloseProjectLifetimeAsync"/>）——两入口
///   并发触发时共享同一编排任务，不并行、不重复释放；
/// - Closing 先取消本次立即关闭，接入编排并等待：成功路径由 ProjectClosed（编排
///   步骤 4，会话已 Closed）置 <see cref="_allowClose"/> 后重入 Closing 放行；
///   失败路径保留窗口并复位在途标记，用户可再次关闭重试（统一裁决 2.2：失败不
///   永久锁死生命周期对象；窗口不强制关闭避免会话停留 CloseFailed 后无人重试）；
/// - 窗口销毁时按订阅时的实例退订，避免 DataContext 切换导致订阅泄漏（PR #34 模式）；
/// - 布局层职责（WP-30C-UI-LAYOUT-02）：Project Content 双击打开、应用导航页级
///   跳转、缩放按钮/适应窗口、缩放读数同步——全部复用 ViewModel 既有编排，
///   不新增第二条生命周期路径。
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
        KeyDown += OnDebugFaultKeyDown;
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
                // 编排失败后任务字段已复位，再次 Closing / 命令都会启动重试编排。
                vm.WorkspaceStatusText = $"项目关闭失败：{ex.Message}（可再次关闭重试；详见日志）";
            }
            finally
            {
                // 成功路径由 ProjectClosed 关闭窗口；失败路径取消本次关闭但保留再次尝试能力。
                // 所有分支都必须复位，否则窗口会永久拒绝关闭。
                _closeInProgress = false;
#if DEBUG
                // 故障被消费后同步撤下标题栏武装标记，避免误导后续重试。
                RefreshDebugFaultTitle();
#endif
            }
        };

        // 项目会话关闭 → 允许并执行最终窗口关闭（返回启动面）。
        // ProjectClosed 仅在 C2 编排全部阶段成功时触发（此时会话已 Closed），
        // 因此该次 Close() 直接被 Closing 处理器放行，无重入循环。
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
    /// 标题栏与状态栏同时提示；再次按同一组合键重复武装仍只有"一次"故障。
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
    }

    /// <summary>
    /// 为选中工作区创建/替换视口控件；无选中或 Binding 已关闭时清空宿主。
    /// 替换时按实例退订旧控件的相机事件（WP-30C-UI-LAYOUT-02 缩放读数），
    /// 新控件 Bind 后立即刷新一次读数（快速激活/切 Tab 的初始读数）。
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
        }

        var workspace = vm.SelectedWorkspace;
        var binding = workspace is null ? null : vm.GetViewportBinding(workspace);
        if (binding is null)
        {
            _viewportControl = null;
            ViewportHost.Content = null;
            UpdateZoomReadout();
            return;
        }

        var control = new MapViewportControl();
        control.CameraChanged += OnViewportCameraChanged;
        control.Bind(binding);
        _viewportControl = control;
        ViewportHost.Content = control;
        UpdateZoomReadout();
    }

    /// <summary>相机变化（平移/缩放/适应窗口/Demo 生成）→ 同步工具栏与状态栏缩放读数。</summary>
    private void OnViewportCameraChanged() => UpdateZoomReadout();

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
    /// Project Content 地图条目双击（WP-30C-UI-LAYOUT-02）：单击仅选中（ListBox
    /// 既有语义），双击经 <see cref="ProjectWorkspaceViewModel.OpenMapAsync(MapSummary,
    /// CancellationToken)"/> 打开——快速激活既有会话、Loading 守卫与防重复全部在
    /// VM 唯一编排内；打开成功后 VM 自动切换到 Map Editor 页签。
    /// Loading 在途时直接忽略（权威入口守卫会拒绝并呈现状态，此处静默即可）。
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

    /// <summary>应用导航页级跳转（Tag = <see cref="ProjectWorkspaceTab"/> 名称）。</summary>
    private void OnAppNavTabClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not ProjectWorkspaceViewModel vm)
        {
            return;
        }

        if (sender is Button { Tag: string tag }
            && Enum.TryParse(tag, out ProjectWorkspaceTab tab))
        {
            vm.SelectedProjectTabIndex = (int)tab;
        }
    }

    /// <summary>工具栏放大（视口中心锚点；复用滚轮同一 ZoomAt 数学）。</summary>
    private void OnZoomInClick(object? sender, RoutedEventArgs e)
        => _viewportControl?.ZoomAtCenter(ZoomStep);

    /// <summary>工具栏缩小（视口中心锚点；复用滚轮同一 ZoomAt 数学）。</summary>
    private void OnZoomOutClick(object? sender, RoutedEventArgs e)
        => _viewportControl?.ZoomAtCenter(1 / ZoomStep);

    /// <summary>
    /// 适应窗口：仅当视口驻留 Demo 诊断地图时可适配；正式地图尚无权威 extent
    /// （DESIGN-EXTENT 门槛），如实呈现说明，不虚构适配行为。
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
            : "适应窗口当前仅对已生成的 Demo 诊断地图可用（正式地图尚无权威显示范围）。";
    }

    /// <summary>
    /// Tab 关闭按钮（WP-30C-UI-TABS-01）：只关闭对应 MapWorkspaceSession（经
    /// ViewModel 唯一核心路径，先关 Binding 再关会话，最后邻位激活）；不删除地图
    /// 数据、不关闭项目会话。异常不吞掉：呈现诊断并保留重试能力。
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
                "Demo 地图已生成。中键拖动平移，滚轮缩放；此诊断内容仅驻留内存，不会保存到项目。";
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
