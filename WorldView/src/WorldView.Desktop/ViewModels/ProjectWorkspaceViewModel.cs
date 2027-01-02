using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WorldView.Application.Abstractions;
using WorldView.Application.Sessions;
using WorldView.Application.UseCases;
using WorldView.Desktop.Rendering;
using WorldView.Desktop.Settings;
using WorldView.Desktop.Ui;
using WorldView.Infrastructure.Persistence.CoreDomain;
using WorldView.Presentation.Publication;
using WorldView.Presentation.Scene;

namespace WorldView.Desktop.ViewModels;

/// <summary>
/// 项目工作区 ViewModel：显示项目身份/地图列表并打开地图工作区会话。
/// 地图数据只经 Core Domain 查询端口获取；端口未实现时如实显示依赖门槛，
/// 绝不以占位数据冒充真实地图（AF-02 §4.6）。
/// 地图创建经会话绑定的 CreateMapUseCase（正式 Core Domain 路径，WP-20a）。
///
/// 视口生命周期（WP-30B ADR-10）：
/// - 每个工作区一个 <see cref="MapViewportBinding"/>（工作区打开时创建，创建者唯一）；
/// - C1（<see cref="CloseWorkspaceCommand"/>）：先关目标 Binding → 关工作区 → 移除集合 → Dispose；
/// - C2（<see cref="CloseProjectLifetimeAsync"/>）：唯一业务编排入口——先关全部存活
///   Binding → 关会话 → 清集合 → ProjectClosed 一次；进行中重复调用共享同一编排任务
///   （幂等契约）；失败后可再次调用进入重试（重试只补未完成阶段，已成功释放的
///   资源不重复释放），但关闭的不可逆性不随重试撤销（启动即 sticky）。
///
/// P1-01 关闭期间不可逆契约：C2 启动（共享任务字段的 CAS 成功）即线性化点，此后
/// 项目进入不可逆关闭状态——新的 OpenWorkspace 一律拒绝（<see
/// cref="IsProjectCloseLifetimeStarted"/>）；C2 启动前已开始、尚未完成的 OpenWorkspace
/// 在注册前复查该状态，已启动则就地关闭该工作区（不登记、不展示），防止泄漏。
/// Binding 登记 / 移除与关闭状态检查共用 <see cref="_lifecycleGate"/>（锁内无 await），
/// C2 步骤 1 以排空循环关闭全部存活 Binding，清集合前断言"无未关闭 Binding"
/// （不变量破坏即失败，绝不静默清掉未关闭资源）。
/// </summary>
public partial class ProjectWorkspaceViewModel : ObservableObject
{
    private readonly IMapQueryService? _mapQuery;
    private readonly IWorkspaceContextResolver? _contextResolver;
    private readonly IAppLog? _log;
    private readonly ContentScenePreparationFactory? _contentPreparationFactory;
    private readonly PreparedViewportRuntimeConfig? _preparedPresentationConfig;
    private readonly AppSettingsService? _appSettings;
    private MapEditingUseCase? _mapEditing;

    /// <summary>
    /// UI Dispatcher 边界（WP-RA-02-A R1-P1-01）：<c>ContextSwitched</c> 由
    /// SwitchContextAsync 的异步解析完成线程触发（真实异步解析时可能为
    /// ThreadPool），该线程不存在 Avalonia SynchronizationContext——由事件触发的
    /// ViewModel 属性更新必须经本抽象投递到 UI 线程。生产组合根注入
    /// AvaloniaUiDispatcher；默认值同为 Avalonia 实现（缺省即安全）。
    /// </summary>
    private readonly IUiDispatcher _uiDispatcher;

    /// <summary>存活视口登记（workspaceId → entry）。仅用于枚举的私有小集合：
    /// 不是全局注册表、不注册 DI、不拥有释放权（释放归 binding 自身的幂等关闭，ADR-10 §8B 第 25 条）。
    /// entry 同时持有该工作区的 ContextSwitched 订阅（WP-RA-02-A：语义切换 → 重请求；
    /// 关闭时退订，防止重复打开/关闭路径上的订阅泄漏）。
    /// 全部增删与"C2 是否已启动"的联合判定经 <see cref="_lifecycleGate"/> 串行化。</summary>
    private readonly Dictionary<Guid, WorkspaceViewportEntry> _viewportBindings = new();

    /// <summary>单个工作区的视口登记：Binding + 该工作区的上下文切换订阅。</summary>
    private sealed record WorkspaceViewportEntry(MapWorkspaceSession Workspace, MapViewportBinding Binding);

    /// <summary>Binding 登记 / 移除与 C2 启动状态联合判定的串行化门（锁内不含任何 await）。</summary>
    private readonly object _lifecycleGate = new();

    /// <summary>C2 当前编排任务（非 null 即"当前有一次编排已启动且未失败"）。
    /// 失败后重置为 null（重试入口）；成功后保留（终态，重复调用返回同一任务）。
    /// 线性化点语义见 <see cref="_closeLifetimeStarted"/>。</summary>
    private Task? _projectCloseLifetimeTask;

    /// <summary>C2 是否曾经启动（sticky，一旦置位永不复位）。独立于任务字段：
    /// 失败重试会重置任务字段，但关闭的不可逆性（禁止新建 Workspace）不随之撤销。</summary>
    private bool _closeLifetimeStarted;

    /// <summary>最近一次 C2 编排是否已结束（成功或失败均算结束；按次复位）。</summary>
    private volatile bool _projectCloseLifetimeFinished;

    public ProjectWorkspaceViewModel(
        ProjectSession session,
        IMapQueryService? mapQuery,
        IWorkspaceContextResolver? contextResolver,
        CreateMapUseCase createMap,
        IAppLog? log = null,
        IUiDispatcher? uiDispatcher = null,
        ContentScenePreparationFactory? contentPreparationFactory = null,
        PreparedViewportRuntimeConfig? preparedPresentationConfig = null,
        AppSettingsService? appSettings = null)
    {
        Session = session;
        _mapQuery = mapQuery;
        _contextResolver = contextResolver;
        CreateMap = createMap;
        _log = log;
        _uiDispatcher = uiDispatcher ?? AvaloniaUiDispatcher.Instance;
        _contentPreparationFactory = contentPreparationFactory;
        _preparedPresentationConfig = preparedPresentationConfig;
        _appSettings = appSettings;

        // WP-30C-UI-TABS-01：集合增删 → 派生布尔属性的可见性通知（空工作区状态）。
        Workspaces.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasOpenWorkspaces));
    }

    /// <summary>项目会话关闭事件（窗口层据此返回启动面）。C2 编排全程只触发一次。</summary>
    public event Action? ProjectClosed;

    public ProjectSession Session { get; }

    /// <summary>地图创建用例（会话绑定；窗口层创建对话框经此走正式创建路径）。</summary>
    public CreateMapUseCase CreateMap { get; }

    /// <summary>项目显示名（Core Domain 身份读取给出）。</summary>
    public string ProjectDisplayName => Session.ProjectDisplayName ?? $"（未命名项目 {Session.ProjectId}）";

    /// <summary>项目 ID（Core Domain 权威身份）。</summary>
    public string ProjectId => Session.ProjectId?.ToString() ?? "—";

    /// <summary>会话 ID（进程内临时标识，绝非 Project ID）。</summary>
    public string SessionId => Session.SessionId.ToString();

    /// <summary>地图摘要列表（Core Domain 读投影）。</summary>
    public ObservableCollection<MapSummary> Maps { get; } = new();

    /// <summary>已打开的工作区（每个 Tab 对应一个 MapWorkspaceSession；活动 Tab 身份由本层管理，不进 Core Domain）。</summary>
    public ObservableCollection<MapWorkspaceSession> Workspaces { get; } = new();

    /// <summary>
    /// 是否存在打开的工作区（WP-30C-UI-TABS-01 空工作区状态的可见性输入）：
    /// 最后一个 Tab 关闭后为 false，编辑区显示空工作区提示。
    /// </summary>
    public bool HasOpenWorkspaces => Workspaces.Count > 0;

    /// <summary>最近一次 C2 编排是否已结束（成功或失败）。按次复位：重试启动新编排时置回 false。</summary>
    public bool IsProjectCloseLifetimeFinished => _projectCloseLifetimeFinished;

    /// <summary>
    /// 项目功能页签条目（WP-30C-UI-LAYOUT-02；顺序即 <see cref="ProjectWorkspaceTab"/>
    /// 枚举顺序）。桌面 Presentation 状态，不进 Core Domain。
    /// </summary>
    public IReadOnlyList<ProjectTabItem> ProjectTabs { get; } = new[]
    {
        new ProjectTabItem("Overview"),
        new ProjectTabItem("Project Content"),
        new ProjectTabItem("Map Editor"),
        new ProjectTabItem("Tasks"),
        new ProjectTabItem("Risks"),
        new ProjectTabItem("Settings"),
    };

    /// <summary>当前项目功能页索引（0=Overview … 5=Settings；默认 Map Editor——地图是视觉中心）。</summary>
    [ObservableProperty]
    private int _selectedProjectTabIndex = (int)ProjectWorkspaceTab.MapEditor;

    public bool IsOverviewActive => SelectedProjectTabIndex == (int)ProjectWorkspaceTab.Overview;

    public bool IsProjectContentActive => SelectedProjectTabIndex == (int)ProjectWorkspaceTab.ProjectContent;

    public bool IsMapEditorActive => SelectedProjectTabIndex == (int)ProjectWorkspaceTab.MapEditor;

    public bool IsTasksActive => SelectedProjectTabIndex == (int)ProjectWorkspaceTab.Tasks;

    public bool IsRisksActive => SelectedProjectTabIndex == (int)ProjectWorkspaceTab.Risks;

    public bool IsSettingsActive => SelectedProjectTabIndex == (int)ProjectWorkspaceTab.Settings;

    partial void OnSelectedProjectTabIndexChanged(int value)
    {
        OnPropertyChanged(nameof(IsOverviewActive));
        OnPropertyChanged(nameof(IsProjectContentActive));
        OnPropertyChanged(nameof(IsMapEditorActive));
        OnPropertyChanged(nameof(IsTasksActive));
        OnPropertyChanged(nameof(IsRisksActive));
        OnPropertyChanged(nameof(IsSettingsActive));
    }

    /// <summary>
    /// C2 是否已启动（P1-01：启动即不可逆关闭状态）。线性化点为
    /// <see cref="CloseProjectLifetimeAsync"/> 中 CAS 成功时刻——该时刻之后新的
    /// OpenWorkspace 必须被拒绝，在途打开必须在注册前就地回收。
    /// sticky 语义（WP-30B 3A 统一裁决 2.4）：编排失败进入重试不会复位本标记——
    /// "关闭可重试"不等于"关闭可撤销"，已启动关闭的项目永不回到可新建工作区状态。
    /// 启动前取消（Token 已取消）不置位：未启动任何关闭动作。
    /// </summary>
    public bool IsProjectCloseLifetimeStarted => Volatile.Read(ref _closeLifetimeStarted);

    /// <summary>地图列表状态说明。</summary>
    [ObservableProperty]
    private string _mapsStatusText = "尚未加载。";

    /// <summary>工作区操作状态。</summary>
    [ObservableProperty]
    private string _workspaceStatusText = string.Empty;

    /// <summary>打开地图的加载状态（WP-30C-UI-TABS-01，语义见 <see cref="OpenLoadingState"/>）。</summary>
    [ObservableProperty]
    private OpenLoadingState _openLoadingState = OpenLoadingState.Idle;

    /// <summary>是否正在打开地图（Loading 指示器的可见性输入）。</summary>
    public bool IsOpeningMap => OpenLoadingState is OpenLoadingState.OpeningMap;

    /// <summary>正在打开的目标地图显示名（画布加载覆盖层文案；非 Loading 期为 null）。</summary>
    [ObservableProperty]
    private string? _openingMapName;

    /// <summary>最近一次打开失败的诊断（画布失败覆盖层文案；失败态才有值，成功/取消即清空）。</summary>
    [ObservableProperty]
    private string? _openMapFailureText;

    /// <summary>最近一次打开尝试的目标（「重试」按钮入口；null = 无可重试目标）。</summary>
    private MapSummary? _lastOpenAttempt;

    /// <summary>打开地图是否处于失败态（画布失败覆盖层可见性输入）。</summary>
    public bool IsOpenMapFailed => OpenLoadingState is OpenLoadingState.Failed;

    /// <summary>
    /// 空工作区状态可见性（WP-30C-UI-LAYOUT-03）：无打开工作区且不在 Loading/失败态。
    /// Loading 与失败覆盖层优先于空态提示（首次打开时显示加载而非"没有地图"）。
    /// </summary>
    public bool ShowEmptyWorkspaceState
        => !HasOpenWorkspaces && !IsOpeningMap && !IsOpenMapFailed;

    /// <summary>
    /// 打开地图工作区按钮可用性：已选地图、无在途打开、项目未进入不可逆关闭状态。
    /// 仅承担可见性呈现；防重复的权威判定在 <see cref="OpenMapAsync"/> 入口处。
    /// </summary>
    public bool CanOpenWorkspace
        => SelectedMap is not null
            && OpenLoadingState is not OpenLoadingState.OpeningMap
            && !IsProjectCloseLifetimeStarted;

    [ObservableProperty]
    private MapSummary? _selectedMap;

    partial void OnSelectedMapChanged(MapSummary? value) => OnPropertyChanged(nameof(CanOpenWorkspace));

    partial void OnOpenLoadingStateChanged(OpenLoadingState value)
    {
        OnPropertyChanged(nameof(IsOpeningMap));
        OnPropertyChanged(nameof(CanOpenWorkspace));
        OnPropertyChanged(nameof(IsOpenMapFailed));
        OnPropertyChanged(nameof(ShowEmptyWorkspaceState));
    }

    /// <summary>经 Core Domain 查询服务加载地图列表。</summary>
    public async Task LoadMapsAsync()
    {
        if (_mapQuery is null || Session.ProjectId is not { } projectId)
        {
            MapsStatusText = "依赖门槛：Core Domain 地图查询服务尚未实现，无法列出地图（不以占位数据冒充真实列表）。";
            return;
        }

        try
        {
            Maps.Clear();
            var maps = await _mapQuery.ListMapsAsync(projectId).ConfigureAwait(true);
            foreach (var map in maps)
            {
                Maps.Add(map);
            }

            MapsStatusText = $"共 {Maps.Count} 个地图。";
        }
        catch (Exception ex)
        {
            _log?.Warn("ProjectWorkspace", "地图列表加载失败。", ex);
            MapsStatusText = "地图列表加载失败（详见日志）。";
        }
    }

    /// <summary>打开地图工作区命令（命令入口，编辑器标题行）。</summary>
    [RelayCommand]
    private Task OpenWorkspaceAsync(CancellationToken cancellationToken)
        => OpenMapAsync(cancellationToken);

    /// <summary>
    /// 打开指定地图（WP-30C-UI-LAYOUT-02：Project Content 地图条目双击入口与
    /// 工具栏「打开」共用同一编排）。目标地图落到 <see cref="SelectedMap"/>
    /// （列表单击选中时幂等）后进入唯一打开编排 <see cref="OpenMapAsync(CancellationToken)"/>——
    /// Loading 守卫、快速激活、会话去重、防重复语义全部复用，不存在第二条打开路径。
    ///
    /// WP-30C-REVIEW-FIX-01：准入判断先于选择状态修改——在途打开期间的新请求在修改
    /// <see cref="SelectedMap"/> 之前被拒绝（同一权威守卫条件），选择状态保持指向
    /// 实际在途的目标，杜绝"选中 B、实际打开的是 A"的选择/工作区错位。
    /// </summary>
    public Task OpenMapAsync(MapSummary map, CancellationToken cancellationToken = default)
    {
        if (map is null)
        {
            return Task.CompletedTask;
        }

        // 权威准入前置（与唯一编排 OpenMapAsync(CancellationToken) 入口守卫同一条件）：
        // 在途打开期间拒绝新请求，绝不触碰选择状态。同步代码段内无 await，
        // 此检查与编排自身的守卫复查之间不存在交错窗口。
        if (OpenLoadingState is OpenLoadingState.OpeningMap)
        {
            WorkspaceStatusText = "正在打开地图，请等待当前打开完成。";
            return Task.CompletedTask;
        }

        SelectedMap = map;
        return OpenMapAsync(cancellationToken);
    }

    /// <summary>
    /// 重试最近一次失败的地图打开（WP-30C-UI-LAYOUT-03 画布失败覆盖层「重试」入口）。
    /// 无失败目标时为空操作；有目标时走唯一打开编排 <see cref="OpenMapAsync(MapSummary,
    /// CancellationToken)"/>——Loading 守卫、快速激活、会话去重、防重复语义完全一致，
    /// 不存在第二条重试路径。
    /// </summary>
    public Task RetryLastOpenMapAsync(CancellationToken cancellationToken = default)
        => _lastOpenAttempt is null
            ? Task.CompletedTask
            : OpenMapAsync(_lastOpenAttempt, cancellationToken);

    /// <summary>命令包装（画布失败覆盖层「重试」按钮绑定；见 <see cref="RetryLastOpenMapAsync"/>）。</summary>
    [RelayCommand]
    private Task RetryLastOpenMap(CancellationToken cancellationToken)
        => RetryLastOpenMapAsync(cancellationToken);

    /// <summary>
    /// 打开选定地图工作区的唯一编排入口（WP-30C-UI-TABS-01；命令与测试共用）。
    ///
    /// Loading 契约：
    /// - 权威入口守卫（非仅按钮禁用）：<see cref="OpenLoadingState.OpeningMap"/> 期间的
    ///   任何新请求（同一地图或不同地图）直接拒绝——单一在途打开策略，连续点击不可能
    ///   产生重复会话或重复 Tab；
    /// - 快速激活路径：目标地图已有存活且已镜像到 UI 的工作区时直接激活对应 Tab，
    ///   不进入 Loading、不做会话往返（验收项：正常打开与切换已有 Tab 不产生多余
    ///   Loading）；会话层同图去重仍是权威（本路径只是"UI 已镜像该会话"这一子集的
    ///   呈现优化，不创建、不销毁任何会话）；
    /// - Loading 立即置位（首个 await 之前），退出为方法级 try/catch/finally：
    ///   成功 → Idle（创建或激活 Tab）、取消 → Idle、异常 → Failed（错误可见、
    ///   入口恢复、可立即重试）；任何路径不得停留在 Loading；
    /// - 在途打开期间项目进入 C2 关闭编排时，注册前复查（P1-01）就地回收该次打开的
    ///   工作区，不产生半初始化会话；Loading 状态经 finally 正常退出。
    /// </summary>
    public async Task OpenMapAsync(CancellationToken cancellationToken = default)
    {
        // 权威入口守卫：Loading 期间一律拒绝（含同一地图重复点击与不同地图连点）。
        if (OpenLoadingState is OpenLoadingState.OpeningMap)
        {
            WorkspaceStatusText = "正在打开地图，请等待当前打开完成。";
            return;
        }

        if (SelectedMap is null)
        {
            WorkspaceStatusText = "请先选择一个地图。";
            return;
        }

        // C2 已启动：项目处于不可逆关闭状态，禁止新的打开（启动前拒绝，无副作用）。
        if (IsProjectCloseLifetimeStarted)
        {
            WorkspaceStatusText = "项目正在关闭，无法打开新的工作区。";
            return;
        }

        // 捕获目标身份：打开在途期间用户可能改变地图列表选择，登记仍归属本次请求。
        var targetMapId = SelectedMap.MapId;

        // 快速激活路径（见方法文档）：不进入 Loading，直接切换活动 Tab。
        if (TryActivateExistingWorkspaceTab(targetMapId))
        {
            return;
        }

        // WP-30C-UI-LAYOUT-03：打开一开始（首个 await 之前）即给出三处可见反馈并
        // 聚焦编辑器页——修复此前"从 Project Content 双击发起时，Loading 指示器在
        // 编辑器页内而活动页仍是内容页，全程无可见 Loading"的缺陷：
        // - 活动页切到 Map Editor（加载覆盖层/空态/失败态都在编辑器页呈现）；
        // - OpeningMapName 驱动画布中央「正在打开「X」……」覆盖层；
        // - 状态栏同步文案；上一次失败覆盖层被新尝试清除。
        var targetName = SelectedMap.DisplayName;
        _lastOpenAttempt = SelectedMap;
        SelectedProjectTabIndex = (int)ProjectWorkspaceTab.MapEditor;
        OpeningMapName = targetName;
        OpenMapFailureText = null;
        WorkspaceStatusText = $"正在打开地图「{targetName}」……";
        OpenLoadingState = OpenLoadingState.OpeningMap;
        try
        {
            var workspace = await Session.OpenWorkspaceAsync(
                targetMapId,
                branchId: null,
                historicalTimeInput: null,
                mapQueryService: _mapQuery ?? throw new InvalidOperationException(
                    "Core Domain 地图查询服务尚未实现，无法打开工作区。"),
                contextResolver: _contextResolver ?? throw new InvalidOperationException(
                    "Core Domain Branch/历史时间解析服务尚未实现，无法打开工作区。"),
                cancellationToken).ConfigureAwait(true);

            // 注册前复查（P1-01 第 3 条）：打开进行期间 C2 可能已经启动。判定、去重检查
            // 与登记在同一锁内完成，保证与 C2 的"启动判定 + 排空 + 清集合"互斥交错；
            // Session 层同图去重可能返回既有工作区（WP-UI-04B B3）：UI 集合只镜像一次，
            // 不重复添加（B4.10），既有工作区的 Binding 已在首次打开时登记，不重建。
            MapViewportBinding? newBinding = null;
            bool registered;
            bool isExisting;
            lock (_lifecycleGate)
            {
                registered = !IsProjectCloseLifetimeStarted;
                isExisting = Workspaces.Contains(workspace);
                if (registered && !isExisting)
                {
                    Workspaces.Add(workspace);
                    newBinding = CreateViewportBinding(workspace);
                    var entry = new WorkspaceViewportEntry(workspace, newBinding);
                    _viewportBindings.Add(workspace.WorkspaceId, entry);
                    // 语义切换订阅（WP-RA-02-A）：SwitchContextAsync 替换 Context 后重发场景请求。
                    SubscribeContextSwitched(entry);
                }
            }

            if (!registered)
            {
                await DiscardOrphanWorkspaceAsync(workspace).ConfigureAwait(true);
                return;
            }

            // WP-30C-UI-TABS-01：打开（新建或复用既有会话）即激活对应 Tab——
            // 活动身份是桌面 Presentation 状态（SelectedWorkspace），不进 Core Domain。
            // （活动页已在打开发起时切到 Map Editor，此处无需再切。）
            SelectedWorkspace = workspace;
            OpenMapFailureText = null;

            if (newBinding is not null)
            {
                // 初始场景请求（WP-RA-02-A 验收链路）：等待 Prepare 完成；结果可观察，
                // 失败不冒充成功（工作区仍保持打开，渲染侧显示空态直到有效发布）。
                // R1-P2-02：初始请求先于视口控件 Bind 发起（M1 空白场景与视口尺寸无关，
                // 契约 B）；R1-P2-01：若等待期间有更新的请求发起（如并发的语义切换），
                // 本请求已过期——仅当前有效请求才把结果写入状态文本，过期请求静默让位。
                // 注意：过期判定只看请求身份（是否存在更新的请求）；本请求自身的
                // RejectedClosed 等结果即便发生在关闭之后也如实显示（失败不冒充成功）。
                var initialRequest = await newBinding.RequestSceneAsync(
                    workspace.Context, cancellationToken).ConfigureAwait(true);
                // R2-P0：初始请求的管线异常已由 Binding 归一化为 Failed 结果（异常对象
                // 随结果返回），此处观察记录；失败经 DescribeOutcome 如实显示。
                if (initialRequest.Failure is { } initialFailure)
                {
                    _log?.Warn("ProjectWorkspace", "初始场景请求失败。", initialFailure);
                }

                var outcomeText = newBinding.LatestInitiatedRequestIdentity == initialRequest.RequestIdentity
                    ? DescribeOutcome(initialRequest.Outcome)
                    : string.Empty;
                WorkspaceStatusText = isExisting
                    ? $"地图「{workspace.MapName}」已有打开的工作区（{workspace.WorkspaceId:N}），复用现有工作区。"
                    : $"工作区「{workspace.MapName}」({workspace.WorkspaceId:N}) 已打开。{outcomeText}";
            }
            else
            {
                WorkspaceStatusText = isExisting
                    ? $"地图「{workspace.MapName}」已有打开的工作区（{workspace.WorkspaceId:N}），复用现有工作区。"
                    : $"工作区「{workspace.MapName}」({workspace.WorkspaceId:N}) 已打开。";
            }

            RefreshEditingState(workspace);
            OpenLoadingState = OpenLoadingState.Idle;
        }
        catch (OperationCanceledException)
        {
            // 取消不是失败：回到空闲态（可立即重试）。取消发生在会话创建前时无任何
            // 副作用；会话侧创建与晚到达保护保证不产生半初始化工作区。
            WorkspaceStatusText = "已取消打开地图。";
            OpenLoadingState = OpenLoadingState.Idle;
        }
        catch (Exception ex)
        {
            // 异常后按钮绝不永久禁用（Failed 态不禁用任何入口），错误可见、可立即重试。
            // 失败诊断同步落到画布失败覆盖层（WP-30C-UI-LAYOUT-03），带「重试」入口。
            _log?.Warn("ProjectWorkspace", "打开地图失败。", ex);
            WorkspaceStatusText = $"打开地图失败：{ex.Message}";
            OpenMapFailureText = ex.Message;
            OpenLoadingState = OpenLoadingState.Failed;
        }
        finally
        {
            // 兜底（生命周期契约）：任何路径都不得停留在 Loading——
            // 若上面某分支遗漏收尾，在此强制退出 Loading 态。
            OpeningMapName = null;
            if (OpenLoadingState is OpenLoadingState.OpeningMap)
            {
                OpenLoadingState = OpenLoadingState.Idle;
            }
        }
    }

    /// <summary>
    /// 快速激活路径（WP-30C-UI-TABS-01）：目标地图已有存活（Ready、未关闭）且已镜像
    /// 到 UI 集合的工作区时，直接把活动 Tab 切换过去，返回 true。此路径只改变
    /// Presentation 的活动身份，不调用会话、不创建/销毁任何会话；会话层同图去重
    /// （WP-UI-04B B3）仍是权威——关闭失败待重试（CloseFailed）或未镜像的工作区
    /// 不走本路径，由完整打开路径按会话语义处理。
    /// </summary>
    private bool TryActivateExistingWorkspaceTab(Guid mapId)
    {
        var existing = Workspaces.FirstOrDefault(w =>
            !w.IsClosed
            && w.LifecycleState == MapWorkspaceState.Ready
            && w.Context.MapId == mapId);
        if (existing is null)
        {
            return false;
        }

        SelectedWorkspace = existing;
        SelectedProjectTabIndex = (int)ProjectWorkspaceTab.MapEditor;
        // 快速激活即切换到既有工作区画布：此前的打开失败覆盖层不再属于当前画面。
        OpenMapFailureText = null;
        WorkspaceStatusText = $"地图「{existing.MapName}」已有打开的工作区，已切换到对应 Tab。";
        return true;
    }

    /// <summary>
    /// 就地回收"C2 启动后才完成打开"的孤儿工作区（P1-01 第 3 条）：该工作区已在
    /// Application 侧创建（会话仍 Ready 时挂载成功），但未进入任何 ViewModel 集合，
    /// 也不会被 C2 排空循环看到——必须在此处关闭，否则既泄漏工作区资源，
    /// 又会以"已打开"的假象出现在 Application 的会话状态里。
    /// 生命周期责任唯一归属 ProjectSession：合并后 Session.CloseWorkspaceAsync 即
    /// "Close → Dispose → 双成功才移除"的原子编排（WP-UI-04B B4/G3），DisposeAsync
    /// 已收为 internal，VM 不直接调用（释放不是 UI 的责任）。返回 false / 抛异常
    /// 均 best-effort 记诊断后继续（会话整体可能正在 / 已经关闭；日志异常不参与
    /// 控制流，同 DEF-03 纪律），工作区由项目关闭流程的子工作区排空兜底重试。
    /// </summary>
    private async Task DiscardOrphanWorkspaceAsync(MapWorkspaceSession workspace)
    {
        WorkspaceStatusText = "项目正在关闭：本次打开的工作区已被拦截并就地关闭。";

        // P2-01：本方法内的一切日志必须走 best-effort——日志实现自身抛异常时
        // 绝不允许提前退出，否则 CloseWorkspaceAsync 不会执行，
        // 孤儿工作区清理被日志故障阻断（违反 DEF-03 纪律：日志不参与生命周期
        // 收尾的控制流）。
        WarnBestEffort($"C2 启动后完成的工作区打开 {workspace.WorkspaceId:N} 已被拦截，就地关闭。");

        try
        {
            // 会话侧原子关闭（None：正在关闭的项目不接受中途取消，避免半关闭状态）。
            var closed = await Session.CloseWorkspaceAsync(workspace.WorkspaceId, CancellationToken.None).ConfigureAwait(true);
            if (!closed)
            {
                WarnBestEffort("拦截工作区的会话侧关闭返回失败（留待项目关闭流程重试）。");
            }
        }
        catch (Exception ex)
        {
            WarnBestEffort("拦截工作区的会话侧关闭失败（会话可能已整体关闭）。", ex);
        }
    }

    /// <summary>
    /// 关闭选定工作区（命令入口，编辑器操作行）。
    /// 生命周期责任唯一归属 ProjectSession（Close → Dispose → 双成功才移除）；
    /// 释放与编排细节见 <see cref="CloseTabCoreAsync"/>。
    /// </summary>
    [RelayCommand]
    private Task CloseWorkspaceAsync(CancellationToken cancellationToken)
        => CloseTabCoreAsync(SelectedWorkspace, cancellationToken);

    /// <summary>
    /// Tab 关闭按钮入口（WP-30C-UI-TABS-01）：只关闭对应的 MapWorkspaceSession——
    /// 不删除地图数据、不关闭 ProjectSession；其余语义与命令入口完全一致（同一核心），
    /// 不存在第二套工作区生命周期管理。
    /// </summary>
    public Task CloseTabAsync(MapWorkspaceSession workspace, CancellationToken cancellationToken = default)
        => CloseTabCoreAsync(workspace, cancellationToken);

    /// <summary>
    /// 关闭工作区核心（C1，ADR-10 §7.1）：先关目标 Binding → 关工作区 → 移除集合 → Dispose
    /// 责任归 Session。仅成功才移除 UI 集合项；失败保留集合项与诊断，可重试。
    /// WP-30C-UI-TABS-01 邻位激活：关闭的是当前 Tab 时，优先激活右侧相邻 Tab；
    /// 无右侧（关闭的是最后一个 Tab）则激活左侧；最后一个 Tab 关闭后 SelectedWorkspace
    /// 归空，编辑区显示空工作区状态。关闭非当前 Tab 不改变活动 Tab。
    /// </summary>
    private async Task CloseTabCoreAsync(MapWorkspaceSession? workspace, CancellationToken cancellationToken)
    {
        if (workspace is null)
        {
            return;
        }

        // 步骤 1：先关闭该工作区对应的视口 Binding（presentation 先于 Application，ADR-10 §7.1）。
        WorkspaceViewportEntry? entry;
        lock (_lifecycleGate)
        {
            _viewportBindings.TryGetValue(workspace.WorkspaceId, out entry);
        }

        if (entry is not null)
        {
            await entry.Binding.RequestClose().ConfigureAwait(true);
        }

        // 步骤 2–3：Application 侧原子关闭（Close → Dispose → 双成功才移除，WP-UI-04B B4/G3；
        // 释放责任唯一归属 ProjectSession，ViewModel 不调用 DisposeAsync）。
        var closed = await Session.CloseWorkspaceAsync(workspace.WorkspaceId, cancellationToken).ConfigureAwait(true);
        if (!closed)
        {
            // 关闭失败：工作区保留在 Session 列表（CloseFailed）与 UI 集合中，可再次尝试；
            // Binding 已关闭（幂等），重试时 RequestClose 直接返回。
            var diagnostic = workspace.CloseFailureDiagnostic is { Length: > 0 } detail ? $"：{detail}" : string.Empty;
            WorkspaceStatusText = $"关闭工作区失败{diagnostic}";
            return;
        }

        // 移除集合项并做邻位激活（见方法文档）。removedIndex 在移除前取：
        // 移除后同一 index 处的元素即右侧相邻 Tab；关闭最后一个 Tab 时 index 收敛到新末尾（左侧）。
        var removedIndex = Workspaces.IndexOf(workspace);
        Workspaces.Remove(workspace);
        lock (_lifecycleGate)
        {
            _viewportBindings.Remove(workspace.WorkspaceId);
        }

        // 关闭成功后退订语义切换事件（WP-RA-02-A：防止重复打开/关闭路径上的订阅泄漏）。
        UnsubscribeContextSwitched(workspace);

        if (SelectedWorkspace == workspace)
        {
            SelectedWorkspace = Workspaces.Count == 0
                ? null
                : Workspaces[Math.Min(removedIndex, Workspaces.Count - 1)];
        }

        WorkspaceStatusText = $"工作区「{workspace.MapName}」已关闭。";
    }

    [ObservableProperty]
    private MapWorkspaceSession? _selectedWorkspace;

    /// <summary>取工作区对应的存活 Binding（窗口层宿主视口控件用；无或已关闭则 null）。</summary>
    internal MapViewportBinding? GetViewportBinding(MapWorkspaceSession workspace)
    {
        lock (_lifecycleGate)
        {
            return _viewportBindings.TryGetValue(workspace.WorkspaceId, out var entry) && !entry.Binding.IsClosed
                ? entry.Binding
                : null;
        }
    }

    /// <summary>
    /// Export the selected workspace's current viewport (camera, size, geometry and labels)
    /// to a PNG file. Must be called on the UI thread because the frame is captured there.
    /// </summary>
    internal ViewportPngExportResult ExportSelectedViewportPng(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        var workspace = SelectedWorkspace
            ?? throw new InvalidOperationException("当前没有打开的地图工作区。");
        var binding = GetViewportBinding(workspace)
            ?? throw new InvalidOperationException("当前地图工作区没有可用的地图视口。");
        var result = MapViewportPngExporter.ExportToFile(binding, filePath);
        WorkspaceStatusText = $"已导出当前视口 PNG：{Path.GetFileName(filePath)}（{result.PixelWidth}×{result.PixelHeight}）";
        return result;
    }

    /// <summary>
    /// 唯一 Desktop host entry point for commands that mutate a Map's active Initial State or
    /// Spatial Reference. Callers must route every such command through this method so the
    /// current candidate is invalidated before mutation and the authoritative source is
    /// re-read/refreshed after success or failure.
    /// </summary>
    internal Task<SourceMutationExecution<T>> ExecuteMapSourceMutationAsync<T>(
        MapWorkspaceSession workspace,
        Func<CancellationToken, Task<T>> mutation,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        ArgumentNullException.ThrowIfNull(mutation);
        WorkspaceViewportEntry? entry;
        lock (_lifecycleGate)
        {
            if (_closeLifetimeStarted
                || !_viewportBindings.TryGetValue(workspace.WorkspaceId, out entry)
                || !ReferenceEquals(entry.Workspace, workspace)
                || entry.Binding.IsClosed)
                throw new InvalidOperationException("The Map workspace has no active viewport binding or the project is closing.");
        }

        return entry.Binding.ExecuteSourceMutationAsync(() => workspace.Context, mutation, cancellationToken);
    }

    /// <summary>Adapter for synchronous source-changing Application commands.</summary>
    internal Task<SourceMutationExecution<T>> ExecuteMapSourceMutationAsync<T>(
        MapWorkspaceSession workspace,
        Func<T> mutation,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(mutation);
        cancellationToken.ThrowIfCancellationRequested();
        return ExecuteMapSourceMutationAsync(workspace, _ => Task.FromResult(mutation()), cancellationToken);
    }

    // ================= Minimal manual Map Editor =================

    private MapEditingUseCase Editing => _mapEditing ??= new MapEditingUseCase(
        new SqliteCoreDomainDatabase(Session.Database), Session.AssetStore);

    [ObservableProperty]
    private bool _isEditingReady;

    [ObservableProperty]
    private bool _isEditingSetupRequired;

    [ObservableProperty]
    private bool _canInitializeEditing;

    [ObservableProperty]
    private string _editingSetupHint = "打开地图后可初始化编辑范围。";

    [ObservableProperty]
    private bool _canUndo;

    [ObservableProperty]
    private bool _canRedo;

    [ObservableProperty]
    private bool _isEditingBusy;

    [ObservableProperty]
    private Guid? _selectedObjectId;

    [ObservableProperty]
    private ScenePoint? _selectedObjectWorldPoint;

    [ObservableProperty]
    private bool _hasSelectedObject;

    [ObservableProperty]
    private bool _isSelectedPoint;

    [ObservableProperty]
    private bool _canDeleteSelectedObject;

    [ObservableProperty]
    private string _selectedObjectName = "未选择对象";

    [ObservableProperty]
    private string _editableObjectName = string.Empty;

    [ObservableProperty]
    private bool _canSaveObjectName;

    [ObservableProperty]
    private string _selectedObjectTypeText = "—";

    [ObservableProperty]
    private string _selectedAttributeLabel = "—";

    [ObservableProperty]
    private string _selectedAttributeValue = string.Empty;

    [ObservableProperty]
    private string _editableObjectAttributeValue = string.Empty;

    [ObservableProperty]
    private bool _hasEditableAttribute;

    [ObservableProperty]
    private bool _canSaveObjectAttribute;

    [ObservableProperty]
    private string _editablePointXText = string.Empty;

    [ObservableProperty]
    private string _editablePointYText = string.Empty;

    [ObservableProperty]
    private bool _canSavePointCoordinates;

    [ObservableProperty]
    private string _editableGeometryDeltaXText = string.Empty;

    [ObservableProperty]
    private string _editableGeometryDeltaYText = string.Empty;

    [ObservableProperty]
    private bool _canTranslateSelectedGeometry;

    [ObservableProperty]
    private string _selectedObjectGeometrySummaryText = string.Empty;

    [ObservableProperty]
    private string _selectedAttributeOptionsText = string.Empty;

    [ObservableProperty]
    private IReadOnlyList<string> _editableAttributeOptions = Array.Empty<string>();

    private string? _selectedAttributeKey;

    [ObservableProperty]
    private string _selectedObjectCoordinatesText = "—";

    [ObservableProperty]
    private string _selectedObjectHint = "点击画布或内容列表中的对象以查看属性。";

    /// <summary>Active map objects shown in the content/navigation panel (filtered, authoritative member order).</summary>
    public ObservableCollection<MapObjectListItem> MapObjects { get; } = new();

    private readonly List<MapObjectListItem> _allMapObjects = new();

    [ObservableProperty]
    private bool _hasMapObjects;

    [ObservableProperty]
    private bool _hasFilteredMapObjects;

    [ObservableProperty]
    private bool _hasMapObjectFilterNoMatches;

    [ObservableProperty]
    private string _mapObjectFilterText = string.Empty;

    /// <summary>
    /// 内容列表类型筛选：0=全部类型，1=点，2=线，3=面（对应 Inspector 下拉框索引）。
    /// 与文本筛选为 AND 关系；越界值按“全部类型”处理。
    /// </summary>
    [ObservableProperty]
    private int _mapObjectTypeFilterIndex;

    [ObservableProperty]
    private string _mapObjectSummaryText = "0 个对象";

    [ObservableProperty]
    private MapObjectListItem? _selectedMapObjectListItem;

    private bool _syncingMapObjectSelection;

    partial void OnMapObjectFilterTextChanged(string value)
    {
        ApplyMapObjectFilter();
    }

    partial void OnMapObjectTypeFilterIndexChanged(int value)
    {
        ApplyMapObjectFilter();
    }

    partial void OnSelectedWorkspaceChanged(MapWorkspaceSession? value)
    {
        SelectedObjectId = null;
        SelectedObjectWorldPoint = null;
        MapObjectFilterText = string.Empty;
        MapObjectTypeFilterIndex = 0;
        RefreshEditingState(value);
    }

    partial void OnSelectedMapObjectListItemChanged(MapObjectListItem? value)
    {
        if (_syncingMapObjectSelection)
        {
            return;
        }

        if (value is null)
        {
            // A ListBox selection reset during list rebuilds must not clear the authoritative
            // selection while the selected object is still present in the list.
            if (SelectedObjectId is { } currentId
                && MapObjects.Any(item => item.ObjectIdentityId == currentId))
            {
                return;
            }

            if (SelectedObjectId is not null)
            {
                SelectObject(null);
            }

            return;
        }

        if (value.ObjectIdentityId != SelectedObjectId)
        {
            SelectObject(value.ObjectIdentityId);
        }
    }

    private void RefreshMapObjects(MapWorkspaceSession? workspace)
    {
        _syncingMapObjectSelection = true;
        try
        {
            _allMapObjects.Clear();
            if (workspace is not null && Session.ProjectId is { } projectId)
            {
                try
                {
                    foreach (var info in Editing.ReadActiveObjects(projectId, workspace.Context.MapId))
                    {
                        _allMapObjects.Add(CreateMapObjectListItem(info));
                    }
                }
                catch (Exception)
                {
                    _allMapObjects.Clear();
                }
            }

            HasMapObjects = _allMapObjects.Count > 0;
            ApplyMapObjectFilterCore();
        }
        finally
        {
            _syncingMapObjectSelection = false;
        }
    }

    private void ApplyMapObjectFilter()
    {
        var previousSyncing = _syncingMapObjectSelection;
        _syncingMapObjectSelection = true;
        try
        {
            ApplyMapObjectFilterCore();
        }
        finally
        {
            _syncingMapObjectSelection = previousSyncing;
        }
    }

    private void ApplyMapObjectFilterCore()
    {
        var filter = MapObjectFilterText.Trim();
        var textFilterActive = filter.Length > 0;
        var typeFilterKey = MapObjectTypeFilterIndex switch
        {
            1 => MapEditingUseCase.PointTypeKey,
            2 => MapEditingUseCase.RiverTypeKey,
            3 => MapEditingUseCase.LandmassTypeKey,
            _ => null,
        };
        var filterActive = textFilterActive || typeFilterKey is not null;

        MapObjects.Clear();
        foreach (var item in _allMapObjects)
        {
            if ((!textFilterActive || MatchesMapObjectFilter(item, filter))
                && (typeFilterKey is null || item.TypeKey == typeFilterKey))
            {
                MapObjects.Add(item);
            }
        }

        HasFilteredMapObjects = MapObjects.Count > 0;
        HasMapObjectFilterNoMatches = _allMapObjects.Count > 0 && filterActive && MapObjects.Count == 0;

        var total = _allMapObjects.Count;
        if (total == 0)
        {
            MapObjectSummaryText = "0 个对象";
        }
        else if (filterActive)
        {
            MapObjectSummaryText = $"显示 {MapObjects.Count} / 共 {total} 个对象";
        }
        else
        {
            var points = _allMapObjects.Count(item => item.TypeKey == MapEditingUseCase.PointTypeKey);
            var lines = _allMapObjects.Count(item => item.TypeKey == MapEditingUseCase.RiverTypeKey);
            var polygons = _allMapObjects.Count(item => item.TypeKey == MapEditingUseCase.LandmassTypeKey);
            var others = total - points - lines - polygons;
            MapObjectSummaryText = others > 0
                ? $"共 {total} 个对象：点 {points} · 线 {lines} · 面 {polygons} · 其他 {others}"
                : $"共 {total} 个对象：点 {points} · 线 {lines} · 面 {polygons}";
        }

        SelectedMapObjectListItem = SelectedObjectId is { } selectedId
            ? MapObjects.FirstOrDefault(item => item.ObjectIdentityId == selectedId)
            : null;
    }

    private static bool MatchesMapObjectFilter(MapObjectListItem item, string filter)
    {
        return item.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)
            || item.TypeKey.Contains(filter, StringComparison.OrdinalIgnoreCase)
            || item.TypeBadge.Contains(filter, StringComparison.OrdinalIgnoreCase)
            || item.TypeLabel.Contains(filter, StringComparison.OrdinalIgnoreCase);
    }

    private void SyncMapObjectListSelection()
    {
        _syncingMapObjectSelection = true;
        try
        {
            SelectedMapObjectListItem = SelectedObjectId is { } selectedId
                ? MapObjects.FirstOrDefault(item => item.ObjectIdentityId == selectedId)
                : null;
        }
        finally
        {
            _syncingMapObjectSelection = false;
        }
    }

    private static MapObjectListItem CreateMapObjectListItem(MapObjectEditInfo info)
    {
        var (badge, label) = info.TypeKey switch
        {
            MapEditingUseCase.PointTypeKey => ("点", "点（point_of_interest）"),
            MapEditingUseCase.RiverTypeKey => ("线", "线（river）"),
            MapEditingUseCase.LandmassTypeKey => ("面", "面（landmass）"),
            _ => ("?", info.TypeKey),
        };
        return new MapObjectListItem(info.ObjectIdentityId, info.CanonicalName, info.TypeKey, badge, label, info.IsPoint);
    }

    /// <summary>Select an object from viewport hit testing, or clear the selection with null.</summary>
    public void SelectObject(Guid? objectIdentityId)
    {
        SelectedObjectId = objectIdentityId;
        RefreshSelectedObject(SelectedWorkspace);
    }

    public async Task InitializeMapEditingAsync(CancellationToken cancellationToken = default)
    {
        if (SelectedWorkspace is not { } workspace
            || Session.ProjectId is not { } projectId
            || IsEditingBusy)
        {
            return;
        }

        IsEditingBusy = true;
        try
        {
            await ExecuteMapSourceMutationAsync(
                workspace,
                token => Editing.InitializeForAuthoringAsync(projectId, workspace.Context.MapId, token),
                cancellationToken).ConfigureAwait(true);
            RefreshEditingState(workspace);
            WorkspaceStatusText = "地图编辑范围已初始化（-1000..1000，最小要素 1 单位），可以开始创建点、线、面。";
        }
        catch (Exception ex)
        {
            WorkspaceStatusText = $"初始化编辑范围失败：{ex.Message}";
            RefreshEditingState(workspace);
        }
        finally
        {
            IsEditingBusy = false;
        }
    }

    public async Task CreatePointAtAsync(ScenePoint world, CancellationToken cancellationToken = default)
    {
        if (SelectedWorkspace is not { } workspace
            || Session.ProjectId is not { } projectId
            || IsEditingBusy)
        {
            return;
        }

        if (!IsEditingReady)
        {
            WorkspaceStatusText = "请先初始化地图编辑范围，再创建点。";
            return;
        }

        var x = ToWorldDecimal(world.X);
        var y = ToWorldDecimal(world.Y);
        IsEditingBusy = true;
        try
        {
            var execution = await ExecuteMapSourceMutationAsync(
                workspace,
                token => Editing.CreatePointAsync(projectId, workspace.Context.MapId, x, y, token),
                cancellationToken).ConfigureAwait(true);
            var created = execution.MutationResult;
            SelectedObjectId = created.ObjectIdentityId;
            SelectedObjectWorldPoint = new ScenePoint((double)created.X, (double)created.Y);
            RefreshEditingState(workspace);
            WorkspaceStatusText = $"已创建点「{SelectedObjectName}」（已保存）。";
        }
        catch (Exception ex)
        {
            WorkspaceStatusText = $"创建点失败：{ex.Message}";
            RefreshEditingState(workspace);
        }
        finally
        {
            IsEditingBusy = false;
        }
    }

    public Task CreateLineAsync(
        IReadOnlyList<ScenePoint> vertices,
        CancellationToken cancellationToken = default)
        => CreateGeometryAsync(isPolygon: false, vertices, cancellationToken);

    public Task CreatePolygonAsync(
        IReadOnlyList<ScenePoint> vertices,
        CancellationToken cancellationToken = default)
        => CreateGeometryAsync(isPolygon: true, vertices, cancellationToken);

    private async Task CreateGeometryAsync(
        bool isPolygon,
        IReadOnlyList<ScenePoint> vertices,
        CancellationToken cancellationToken)
    {
        if (SelectedWorkspace is not { } workspace
            || Session.ProjectId is not { } projectId
            || IsEditingBusy)
        {
            return;
        }

        var label = isPolygon ? "面" : "线";
        if (!IsEditingReady)
        {
            WorkspaceStatusText = $"请先初始化地图编辑范围，再创建{label}。";
            return;
        }

        IsEditingBusy = true;
        try
        {
            var coordinates = new List<MapCoordinate>(vertices.Count);
            foreach (var vertex in vertices)
            {
                coordinates.Add(new MapCoordinate(ToWorldDecimal(vertex.X), ToWorldDecimal(vertex.Y)));
            }

            var execution = await ExecuteMapSourceMutationAsync(
                workspace,
                token => isPolygon
                    ? Editing.CreateLandmassAsync(projectId, workspace.Context.MapId, coordinates, token)
                    : Editing.CreateLineAsync(projectId, workspace.Context.MapId, coordinates, token),
                cancellationToken).ConfigureAwait(true);
            var created = execution.MutationResult;
            SelectedObjectId = created.ObjectIdentityId;
            SelectedObjectWorldPoint = null;
            RefreshEditingState(workspace);
            WorkspaceStatusText = $"已创建{label}「{SelectedObjectName}」（已保存）。";
        }
        catch (Exception ex)
        {
            WorkspaceStatusText = $"创建{label}失败：{ex.Message}";
            RefreshEditingState(workspace);
        }
        finally
        {
            IsEditingBusy = false;
        }
    }

    public async Task MoveSelectedPointAsync(
        Guid objectIdentityId,
        ScenePoint world,
        CancellationToken cancellationToken = default)
    {
        if (SelectedWorkspace is not { } workspace
            || Session.ProjectId is not { } projectId
            || IsEditingBusy)
        {
            return;
        }

        var x = ToWorldDecimal(world.X);
        var y = ToWorldDecimal(world.Y);
        IsEditingBusy = true;
        try
        {
            await ExecuteMapSourceMutationAsync(
                workspace,
                async token =>
                {
                    await Editing.MovePointAsync(projectId, workspace.Context.MapId, objectIdentityId, x, y, token)
                        .ConfigureAwait(false);
                    return true;
                },
                cancellationToken).ConfigureAwait(true);
            SelectedObjectId = objectIdentityId;
            SelectedObjectWorldPoint = new ScenePoint((double)x, (double)y);
            RefreshEditingState(workspace);
            WorkspaceStatusText = $"已移动点「{SelectedObjectName}」（已保存）。";
        }
        catch (Exception ex)
        {
            WorkspaceStatusText = $"移动点失败：{ex.Message}";
            RefreshEditingState(workspace);
        }
        finally
        {
            IsEditingBusy = false;
        }
    }

    /// <summary>
    /// Current selected line/polygon vertices from the published scene snapshot for editor
    /// overlay handles. Returns false for points, missing selections or absent geometry.
    /// </summary>
    internal bool TryGetSelectedGeometryOverlay(
        Guid? objectIdentityId,
        out IReadOnlyList<ScenePoint> vertices,
        out bool isClosed)
    {
        vertices = Array.Empty<ScenePoint>();
        isClosed = false;
        if (objectIdentityId is not { } id || SelectedWorkspace is not { } workspace)
        {
            return false;
        }

        var snapshot = GetViewportBinding(workspace)?.Runtime.Publisher.Current;
        if (snapshot is null)
        {
            return false;
        }

        foreach (var layer in snapshot.Layers)
        {
            foreach (var item in layer.Items)
            {
                if (item is SceneLineItem line && line.Source.ObjectIdentityId == id
                    && line.Parts.Count > 0)
                {
                    vertices = line.Parts[0].Vertices;
                    isClosed = false;
                    return true;
                }

                if (item is ScenePolygonItem polygon && polygon.Source.ObjectIdentityId == id
                    && polygon.Polygons.Count > 0 && polygon.Polygons[0].Rings.Count > 0)
                {
                    vertices = polygon.Polygons[0].Rings[0].Vertices;
                    isClosed = true;
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// 当前选中对象在已发布场景中的定位中心：点为自身位置，线/面为所有组成
    /// 范围包围盒中心（面的孔洞不参与取中心）。无选择或快照未发布时返回 false。
    /// </summary>
    internal bool TryGetSelectedObjectFocusPoint(out ScenePoint focusPoint)
    {
        focusPoint = default;
        if (!TryGetSelectedObjectBounds(out var bounds))
        {
            return false;
        }

        focusPoint = new ScenePoint(
            bounds.MinX / 2 + bounds.MaxX / 2,
            bounds.MinY / 2 + bounds.MaxY / 2);
        return double.IsFinite(focusPoint.X) && double.IsFinite(focusPoint.Y);
    }

    /// <summary>当前选中对象在已发布场景中的范围（点为零尺寸范围，线/面为外环顶点包围盒）。</summary>
    internal bool TryGetSelectedObjectBounds(out SceneBounds bounds)
    {
        bounds = SceneBounds.Empty;
        if (SelectedObjectId is not { } id || SelectedWorkspace is not { } workspace)
        {
            return false;
        }

        return TryGetSelectedObjectBounds(workspace, id, out bounds);
    }

    private bool TryGetSelectedObjectBounds(
        MapWorkspaceSession workspace,
        Guid objectIdentityId,
        out SceneBounds bounds)
    {
        bounds = SceneBounds.Empty;
        var snapshot = GetViewportBinding(workspace)?.Runtime.Publisher.Current;
        if (snapshot is null)
        {
            return false;
        }

        foreach (var layer in snapshot.Layers)
        {
            foreach (var item in layer.Items)
            {
                if (item is ScenePointItem point && point.Source.ObjectIdentityId == objectIdentityId)
                {
                    if (!double.IsFinite(point.Position.X) || !double.IsFinite(point.Position.Y))
                    {
                        return false;
                    }

                    bounds = SceneBounds.FromPoints(new[] { point.Position });
                    return true;
                }

                if (item is SceneLineItem line && line.Source.ObjectIdentityId == objectIdentityId)
                {
                    return TryComputeVertexBounds(
                        line.Parts.SelectMany(part => part.Vertices),
                        out bounds);
                }

                if (item is ScenePolygonItem polygon && polygon.Source.ObjectIdentityId == objectIdentityId)
                {
                    return TryComputeVertexBounds(
                        polygon.Polygons
                            .Where(poly => poly.Rings.Count > 0)
                            .SelectMany(poly => poly.Rings[0].Vertices),
                        out bounds);
                }
            }
        }

        return false;
    }

    private static bool TryComputeVertexBounds(IEnumerable<ScenePoint> vertices, out SceneBounds bounds)
    {
        bounds = SceneBounds.Empty;
        var minX = double.PositiveInfinity;
        var minY = double.PositiveInfinity;
        var maxX = double.NegativeInfinity;
        var maxY = double.NegativeInfinity;
        var any = false;
        foreach (var vertex in vertices)
        {
            if (!double.IsFinite(vertex.X) || !double.IsFinite(vertex.Y))
                continue;
            any = true;
            minX = Math.Min(minX, vertex.X);
            minY = Math.Min(minY, vertex.Y);
            maxX = Math.Max(maxX, vertex.X);
            maxY = Math.Max(maxY, vertex.Y);
        }

        if (!any)
            return false;
        bounds = SceneBounds.FromCorners(minX, minY, maxX, maxY);
        return true;
    }

    public async Task MoveSelectedVertexAsync(
        Guid objectIdentityId,
        int vertexIndex,
        ScenePoint world,
        CancellationToken cancellationToken = default)
    {
        if (SelectedWorkspace is not { } workspace
            || Session.ProjectId is not { } projectId
            || IsEditingBusy)
        {
            return;
        }

        if (!TryGetSelectedGeometryOverlay(objectIdentityId, out var vertices, out _)
            || vertexIndex < 0 || vertexIndex >= vertices.Count)
        {
            WorkspaceStatusText = "移动顶点失败：找不到选中的线/面顶点。";
            return;
        }

        var updated = new ScenePoint[vertices.Count];
        for (var index = 0; index < vertices.Count; index++)
        {
            updated[index] = index == vertexIndex ? world : vertices[index];
        }

        await PersistSelectedGeometryVerticesAsync(
            workspace, projectId, objectIdentityId, updated, "移动", "移动顶点失败", "顶点位置未变化。", cancellationToken)
            .ConfigureAwait(true);
    }

    public async Task InsertSelectedVertexAsync(
        Guid objectIdentityId,
        int insertIndex,
        ScenePoint world,
        CancellationToken cancellationToken = default)
    {
        if (SelectedWorkspace is not { } workspace
            || Session.ProjectId is not { } projectId
            || IsEditingBusy)
        {
            return;
        }

        if (!TryGetSelectedGeometryOverlay(objectIdentityId, out var vertices, out _)
            || insertIndex < 0 || insertIndex > vertices.Count)
        {
            WorkspaceStatusText = "添加顶点失败：找不到可插入的线/面位置。";
            return;
        }

        var updated = new ScenePoint[vertices.Count + 1];
        for (var index = 0; index < insertIndex; index++)
        {
            updated[index] = vertices[index];
        }

        updated[insertIndex] = world;
        for (var index = insertIndex; index < vertices.Count; index++)
        {
            updated[index + 1] = vertices[index];
        }

        await PersistSelectedGeometryVerticesAsync(
            workspace, projectId, objectIdentityId, updated, "添加", "添加顶点失败", "顶点未新增。", cancellationToken)
            .ConfigureAwait(true);
    }

    public async Task DeleteSelectedVertexAsync(
        Guid objectIdentityId,
        int vertexIndex,
        CancellationToken cancellationToken = default)
    {
        if (SelectedWorkspace is not { } workspace
            || Session.ProjectId is not { } projectId
            || IsEditingBusy)
        {
            return;
        }

        if (!TryGetSelectedGeometryOverlay(objectIdentityId, out var vertices, out var isClosed)
            || vertexIndex < 0 || vertexIndex >= vertices.Count)
        {
            WorkspaceStatusText = "删除顶点失败：找不到选中的线/面顶点。";
            return;
        }

        var minimumVertices = isClosed ? 3 : 2;
        if (vertices.Count <= minimumVertices)
        {
            WorkspaceStatusText = isClosed
                ? "删除顶点失败：面至少保留 3 个顶点。"
                : "删除顶点失败：线至少保留 2 个顶点。";
            return;
        }

        var updated = new ScenePoint[vertices.Count - 1];
        for (var index = 0; index < vertexIndex; index++)
        {
            updated[index] = vertices[index];
        }

        for (var index = vertexIndex + 1; index < vertices.Count; index++)
        {
            updated[index - 1] = vertices[index];
        }

        await PersistSelectedGeometryVerticesAsync(
            workspace, projectId, objectIdentityId, updated, "删除", "删除顶点失败", "顶点未删除。", cancellationToken)
            .ConfigureAwait(true);
    }

    private async Task PersistSelectedGeometryVerticesAsync(
        MapWorkspaceSession workspace,
        Guid projectId,
        Guid objectIdentityId,
        IReadOnlyList<ScenePoint> updated,
        string actionLabel,
        string failurePrefix,
        string unchangedMessage,
        CancellationToken cancellationToken)
    {
        var coordinates = new List<MapCoordinate>(updated.Count);
        foreach (var vertex in updated)
        {
            coordinates.Add(new MapCoordinate(ToWorldDecimal(vertex.X), ToWorldDecimal(vertex.Y)));
        }

        var badge = SelectedMapObjectListItem?.TypeBadge ?? "线/面";
        IsEditingBusy = true;
        try
        {
            var execution = await ExecuteMapSourceMutationAsync(
                workspace,
                token => Editing.UpdateGeometryVerticesAsync(
                    projectId, workspace.Context.MapId, objectIdentityId, coordinates, token),
                cancellationToken).ConfigureAwait(true);
            SelectedObjectId = objectIdentityId;
            RefreshEditingState(workspace);
            WorkspaceStatusText = execution.MutationResult
                ? $"已{actionLabel}{badge}顶点（已保存）。"
                : unchangedMessage;
        }
        catch (Exception ex)
        {
            WorkspaceStatusText = $"{failurePrefix}：{ex.Message}";
            RefreshEditingState(workspace);
        }
        finally
        {
            IsEditingBusy = false;
        }
    }

    public async Task NudgeSelectedObjectAsync(
        double deltaX,
        double deltaY,
        CancellationToken cancellationToken = default)
    {
        if (SelectedWorkspace is null
            || SelectedObjectId is not { } objectId
            || IsEditingBusy)
        {
            return;
        }

        if (IsSelectedPoint)
        {
            if (SelectedObjectWorldPoint is not { } currentPoint)
            {
                WorkspaceStatusText = "微调失败：当前选中点缺少坐标。";
                return;
            }

            await MoveSelectedPointAsync(
                objectId,
                new ScenePoint(currentPoint.X + deltaX, currentPoint.Y + deltaY),
                cancellationToken).ConfigureAwait(true);
            return;
        }

        await TranslateSelectedGeometryAsync(objectId, deltaX, deltaY, cancellationToken).ConfigureAwait(true);
    }

    /// <summary>
    /// Apply Inspector numeric X/Y fields to the currently selected point through the same
    /// revision-backed MovePoint path used by dragging and arrow-key nudging.
    /// </summary>
    public async Task SaveSelectedPointCoordinatesAsync(CancellationToken cancellationToken = default)
    {
        if (SelectedWorkspace is null
            || SelectedObjectId is not { } objectId
            || IsEditingBusy)
        {
            return;
        }

        if (!IsSelectedPoint)
        {
            WorkspaceStatusText = "仅点对象支持直接输入坐标；线/面请拖动或使用方向键微调。";
            return;
        }

        if (!TryParseInputCoordinate(EditablePointXText, out var x)
            || !TryParseInputCoordinate(EditablePointYText, out var y))
        {
            WorkspaceStatusText = "坐标格式无效：请输入十进制数字，例如 -34.3 或 120。";
            return;
        }

        await MoveSelectedPointAsync(objectId, new ScenePoint(x, y), cancellationToken).ConfigureAwait(true);
    }

    /// <summary>
    /// Translate the currently selected line/polygon by Inspector numeric delta values through
    /// the same revision-backed TranslateGeometry path used by dragging and arrow-key nudging.
    /// </summary>
    public async Task TranslateSelectedObjectByInputAsync(CancellationToken cancellationToken = default)
    {
        if (SelectedWorkspace is null
            || SelectedObjectId is not { } objectId
            || IsEditingBusy)
        {
            return;
        }

        if (IsSelectedPoint)
        {
            WorkspaceStatusText = "点对象请使用精确坐标输入或方向键微调。";
            return;
        }

        if (!CanTranslateSelectedGeometry)
        {
            WorkspaceStatusText = "当前选中对象缺少可平移几何。";
            return;
        }

        if (!TryParseInputCoordinate(EditableGeometryDeltaXText, out var deltaX)
            || !TryParseInputCoordinate(EditableGeometryDeltaYText, out var deltaY))
        {
            WorkspaceStatusText = "平移量格式无效：请输入十进制数字，例如 5 或 -2.5。";
            return;
        }

        if (deltaX == 0d && deltaY == 0d)
        {
            WorkspaceStatusText = "平移量为 0，未移动对象。";
            return;
        }

        await TranslateSelectedGeometryAsync(objectId, deltaX, deltaY, cancellationToken).ConfigureAwait(true);
    }

    private static bool TryParseInputCoordinate(string? text, out double value)
        => double.TryParse(
               (text ?? string.Empty).Trim(),
               NumberStyles.Float,
               CultureInfo.InvariantCulture,
               out value)
           && double.IsFinite(value);

    public async Task TranslateSelectedGeometryAsync(
        Guid objectIdentityId,
        double deltaX,
        double deltaY,
        CancellationToken cancellationToken = default)
    {
        if (SelectedWorkspace is not { } workspace
            || Session.ProjectId is not { } projectId
            || IsEditingBusy)
        {
            return;
        }

        var dx = ToWorldDecimal(deltaX);
        var dy = ToWorldDecimal(deltaY);
        var badge = SelectedMapObjectListItem?.TypeBadge ?? "对象";
        IsEditingBusy = true;
        try
        {
            var execution = await ExecuteMapSourceMutationAsync(
                workspace,
                token => Editing.TranslateGeometryAsync(
                    projectId, workspace.Context.MapId, objectIdentityId, dx, dy, token),
                cancellationToken).ConfigureAwait(true);
            SelectedObjectId = objectIdentityId;
            RefreshEditingState(workspace);
            WorkspaceStatusText = execution.MutationResult
                ? $"已平移{badge}「{SelectedObjectName}」（已保存）。"
                : "平移未改变几何位置。";
        }
        catch (Exception ex)
        {
            WorkspaceStatusText = $"平移对象失败：{ex.Message}";
            RefreshEditingState(workspace);
        }
        finally
        {
            IsEditingBusy = false;
        }
    }

    public async Task DeleteSelectedObjectAsync(CancellationToken cancellationToken = default)
    {
        if (SelectedWorkspace is not { } workspace
            || Session.ProjectId is not { } projectId
            || SelectedObjectId is not { } objectId
            || IsEditingBusy)
        {
            return;
        }

        IsEditingBusy = true;
        try
        {
            var deletedName = SelectedObjectName;
            await ExecuteMapSourceMutationAsync(
                workspace,
                async token =>
                {
                    await Editing.DeleteObjectAsync(projectId, workspace.Context.MapId, objectId, token)
                        .ConfigureAwait(false);
                    return true;
                },
                cancellationToken).ConfigureAwait(true);
            SelectedObjectId = null;
            SelectedObjectWorldPoint = null;
            RefreshEditingState(workspace);
            WorkspaceStatusText = $"已删除「{deletedName}」（可撤销；已保存）。";
        }
        catch (Exception ex)
        {
            WorkspaceStatusText = $"删除失败：{ex.Message}";
            RefreshEditingState(workspace);
        }
        finally
        {
            IsEditingBusy = false;
        }
    }

    public async Task SaveSelectedObjectNameAsync(
        string? editedName = null,
        CancellationToken cancellationToken = default)
    {
        if (SelectedWorkspace is not { } workspace
            || Session.ProjectId is not { } projectId
            || SelectedObjectId is not { } objectId
            || IsEditingBusy)
        {
            return;
        }

        var candidate = (editedName ?? EditableObjectName ?? string.Empty).Trim();
        if (candidate.Length == 0)
        {
            WorkspaceStatusText = "对象名称不能为空。";
            EditableObjectName = SelectedObjectName;
            return;
        }

        if (string.Equals(candidate, SelectedObjectName, StringComparison.Ordinal))
        {
            WorkspaceStatusText = "对象名称未变化。";
            EditableObjectName = SelectedObjectName;
            return;
        }

        IsEditingBusy = true;
        try
        {
            var execution = await ExecuteMapSourceMutationAsync(
                workspace,
                token => Editing.RenameObjectAsync(projectId, workspace.Context.MapId, objectId, candidate, token),
                cancellationToken).ConfigureAwait(true);
            var renamed = execution.MutationResult;
            SelectedObjectName = renamed.CanonicalName;
            EditableObjectName = renamed.CanonicalName;
            RefreshEditingState(workspace);
            WorkspaceStatusText = $"已重命名对象为「{SelectedObjectName}」（已保存）。";
        }
        catch (Exception ex)
        {
            WorkspaceStatusText = $"重命名失败：{ex.Message}";
            RefreshEditingState(workspace);
        }
        finally
        {
            IsEditingBusy = false;
        }
    }

    public async Task SaveSelectedObjectAttributeAsync(
        string? editedValue = null,
        CancellationToken cancellationToken = default)
    {
        if (SelectedWorkspace is not { } workspace
            || Session.ProjectId is not { } projectId
            || SelectedObjectId is not { } objectId
            || _selectedAttributeKey is not { Length: > 0 } attributeKey
            || IsEditingBusy)
        {
            return;
        }

        var candidate = (editedValue ?? EditableObjectAttributeValue ?? string.Empty).Trim();
        if (candidate.Length == 0)
        {
            WorkspaceStatusText = "属性值不能为空。";
            EditableObjectAttributeValue = SelectedAttributeValue;
            return;
        }

        if (string.Equals(candidate, SelectedAttributeValue, StringComparison.Ordinal))
        {
            WorkspaceStatusText = "属性值未变化。";
            EditableObjectAttributeValue = SelectedAttributeValue;
            return;
        }

        IsEditingBusy = true;
        try
        {
            var execution = await ExecuteMapSourceMutationAsync(
                workspace,
                token => Editing.UpdateObjectAttributeAsync(
                    projectId, workspace.Context.MapId, objectId, attributeKey, candidate, token),
                cancellationToken).ConfigureAwait(true);
            var updated = execution.MutationResult;
            SelectedAttributeValue = updated.AttributeValue;
            EditableObjectAttributeValue = updated.AttributeValue;
            RefreshEditingState(workspace);
            WorkspaceStatusText = $"已更新{SelectedAttributeLabel}为「{updated.AttributeValue}」（已保存）。";
        }
        catch (Exception ex)
        {
            WorkspaceStatusText = $"更新属性失败：{ex.Message}";
            RefreshEditingState(workspace);
        }
        finally
        {
            IsEditingBusy = false;
        }
    }

    public async Task UndoMapEditAsync(CancellationToken cancellationToken = default)
    {
        if (SelectedWorkspace is not { } workspace
            || Session.ProjectId is not { } projectId
            || IsEditingBusy)
        {
            return;
        }

        IsEditingBusy = true;
        try
        {
            await ExecuteMapSourceMutationAsync(
                workspace,
                async token =>
                {
                    await Editing.UndoAsync(projectId, workspace.Context.MapId, token).ConfigureAwait(false);
                    return true;
                },
                cancellationToken).ConfigureAwait(true);
            RefreshEditingState(workspace);
            WorkspaceStatusText = "已撤销上一步编辑。";
        }
        catch (Exception ex)
        {
            WorkspaceStatusText = $"撤销失败：{ex.Message}";
            RefreshEditingState(workspace);
        }
        finally
        {
            IsEditingBusy = false;
        }
    }

    public async Task RedoMapEditAsync(CancellationToken cancellationToken = default)
    {
        if (SelectedWorkspace is not { } workspace
            || Session.ProjectId is not { } projectId
            || IsEditingBusy)
        {
            return;
        }

        IsEditingBusy = true;
        try
        {
            await ExecuteMapSourceMutationAsync(
                workspace,
                async token =>
                {
                    await Editing.RedoAsync(projectId, workspace.Context.MapId, token).ConfigureAwait(false);
                    return true;
                },
                cancellationToken).ConfigureAwait(true);
            RefreshEditingState(workspace);
            WorkspaceStatusText = "已重做编辑。";
        }
        catch (Exception ex)
        {
            WorkspaceStatusText = $"重做失败：{ex.Message}";
            RefreshEditingState(workspace);
        }
        finally
        {
            IsEditingBusy = false;
        }
    }

    private static decimal ToWorldDecimal(double value)
    {
        if (!double.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(nameof(value), "坐标必须为有限数。");
        }

        return decimal.Round((decimal)value, 3, MidpointRounding.AwayFromZero);
    }

    private void RefreshEditingState(MapWorkspaceSession? workspace)
    {
        if (workspace is null || Session.ProjectId is not { } projectId)
        {
            ClearEditingState();
            return;
        }

        try
        {
            var readiness = Editing.ReadReadiness(projectId, workspace.Context.MapId);
            IsEditingReady = readiness.IsReady;
            IsEditingSetupRequired = !readiness.IsReady;
            CanInitializeEditing = !readiness.IsReady && readiness.MemberCount == 0;
            EditingSetupHint = readiness.IsReady
                ? "左键选择对象；选择点后按住拖动可移动；可切换工具创建点、线、面。"
                : readiness.MemberCount == 0
                    ? "此地图尚未配置编辑范围。点击“初始化编辑”后即可创建点、线、面。"
                    : "此地图已有内容但缺少编辑精度配置，当前无法初始化。";
            CanUndo = readiness.CanUndo;
            CanRedo = readiness.CanRedo;
            RefreshMapObjects(workspace);
            RefreshSelectedObject(workspace);
        }
        catch (Exception)
        {
            // Non-map or synthetic sessions used by shells/lifecycle tests may not expose
            // the Core Domain port; editing UI simply stays unavailable without touching
            // the workspace open/close error path.
            ClearEditingState();
        }
    }

    private void ClearEditingState()
    {
        IsEditingReady = false;
        IsEditingSetupRequired = false;
        CanInitializeEditing = false;
        EditingSetupHint = "打开地图后可初始化编辑范围。";
        CanUndo = false;
        CanRedo = false;
        SelectedObjectId = null;
        SelectedObjectWorldPoint = null;
        _syncingMapObjectSelection = true;
        try
        {
            _allMapObjects.Clear();
            MapObjects.Clear();
            HasMapObjects = false;
            HasFilteredMapObjects = false;
            HasMapObjectFilterNoMatches = false;
            MapObjectFilterText = string.Empty;
            MapObjectTypeFilterIndex = 0;
            MapObjectSummaryText = "0 个对象";
            SelectedMapObjectListItem = null;
        }
        finally
        {
            _syncingMapObjectSelection = false;
        }

        ClearSelectedObjectFields();
    }

    private void RefreshSelectedObject(MapWorkspaceSession? workspace)
    {
        if (workspace is null
            || Session.ProjectId is not { } projectId
            || SelectedObjectId is not { } objectId)
        {
            ClearSelectedObjectFields();
            SyncMapObjectListSelection();
            return;
        }

        try
        {
            var info = Editing.ReadObjectInfo(projectId, workspace.Context.MapId, objectId);
            if (info is null)
            {
                SelectedObjectId = null;
                SelectedObjectWorldPoint = null;
                ClearSelectedObjectFields();
                SyncMapObjectListSelection();
                return;
            }

            HasSelectedObject = true;
            IsSelectedPoint = info.IsPoint;
            CanDeleteSelectedObject = true;
            CanSaveObjectName = true;
            SelectedObjectName = info.CanonicalName;
            EditableObjectName = info.CanonicalName;
            _selectedAttributeKey = info.EditableAttributeKey;
            HasEditableAttribute = info.EditableAttributeKey is not null;
            CanSaveObjectAttribute = HasEditableAttribute;
            SelectedAttributeLabel = info.EditableAttributeLabel ?? "—";
            SelectedAttributeValue = info.EditableAttributeValue ?? string.Empty;
            EditableAttributeOptions = info.EditableAttributeOptions;
            EditableObjectAttributeValue = info.EditableAttributeValue ?? string.Empty;
            SelectedAttributeOptionsText = info.EditableAttributeOptions.Count > 0
                ? "可选值：" + string.Join(" / ", info.EditableAttributeOptions)
                : string.Empty;
            SelectedObjectTypeText = info.TypeKey switch
            {
                MapEditingUseCase.PointTypeKey => "点（point_of_interest）",
                MapEditingUseCase.RiverTypeKey => "线（river）",
                MapEditingUseCase.LandmassTypeKey => "面（landmass）",
                _ => info.TypeKey,
            };
            SelectedObjectHint = info.IsPoint
                ? "选中点：按住左键拖动可移动；方向键微调（Shift 加速）；可在下方输入精确坐标；可改名或删除（可撤销）。"
                : "选中线/面：拖动对象整体平移；方向键微调对象（Shift 加速）；可在下方输入整体平移量；拖动顶点手柄移动顶点；双击边线添加顶点，双击顶点删除顶点；可改名或删除（可撤销）。";
            var point = FindPointInSnapshot(workspace, objectId);
            var hasGeometryBounds = TryGetSelectedObjectBounds(workspace, objectId, out var geometryBounds);
            SelectedObjectWorldPoint = point;
            SelectedObjectCoordinatesText = info.IsPoint
                ? point is { } p
                    ? string.Create(CultureInfo.InvariantCulture, $"X {p.X:F1}  Y {p.Y:F1}")
                    : "—"
                : hasGeometryBounds
                    ? string.Create(
                        CultureInfo.InvariantCulture,
                        $"包围盒中心 X {geometryBounds.MinX / 2 + geometryBounds.MaxX / 2:F1}  Y {geometryBounds.MinY / 2 + geometryBounds.MaxY / 2:F1}")
                    : "—";
            SelectedObjectGeometrySummaryText = !info.IsPoint && hasGeometryBounds
                ? string.Create(
                    CultureInfo.InvariantCulture,
                    $"范围 {geometryBounds.MaxX - geometryBounds.MinX:F1} × {geometryBounds.MaxY - geometryBounds.MinY:F1}")
                : string.Empty;
            CanSavePointCoordinates = info.IsPoint && point is not null;
            EditablePointXText = point is { } editablePoint
                ? editablePoint.X.ToString("0.###", CultureInfo.InvariantCulture)
                : string.Empty;
            EditablePointYText = point is { } editablePointY
                ? editablePointY.Y.ToString("0.###", CultureInfo.InvariantCulture)
                : string.Empty;
            CanTranslateSelectedGeometry = !info.IsPoint && hasGeometryBounds;
            EditableGeometryDeltaXText = CanTranslateSelectedGeometry ? "0" : string.Empty;
            EditableGeometryDeltaYText = CanTranslateSelectedGeometry ? "0" : string.Empty;
            SyncMapObjectListSelection();
        }
        catch (Exception)
        {
            ClearSelectedObjectFields();
            SyncMapObjectListSelection();
        }
    }

    private void ClearSelectedObjectFields()
    {
        HasSelectedObject = false;
        IsSelectedPoint = false;
        CanDeleteSelectedObject = false;
        CanSaveObjectName = false;
        SelectedObjectName = "未选择对象";
        EditableObjectName = string.Empty;
        SelectedObjectTypeText = "—";
        _selectedAttributeKey = null;
        HasEditableAttribute = false;
        CanSaveObjectAttribute = false;
        SelectedAttributeLabel = "—";
        SelectedAttributeValue = string.Empty;
        EditableObjectAttributeValue = string.Empty;
        EditableAttributeOptions = Array.Empty<string>();
        SelectedAttributeOptionsText = string.Empty;
        SelectedObjectCoordinatesText = "—";
        SelectedObjectGeometrySummaryText = string.Empty;
        CanSavePointCoordinates = false;
        EditablePointXText = string.Empty;
        EditablePointYText = string.Empty;
        CanTranslateSelectedGeometry = false;
        EditableGeometryDeltaXText = string.Empty;
        EditableGeometryDeltaYText = string.Empty;
        SelectedObjectHint = "点击画布或内容列表中的对象以查看属性。";
    }

    private ScenePoint? FindPointInSnapshot(MapWorkspaceSession workspace, Guid objectIdentityId)
    {
        var binding = GetViewportBinding(workspace);
        var snapshot = binding?.Runtime.Publisher.Current;
        if (snapshot is null)
        {
            return null;
        }

        foreach (var layer in snapshot.Layers)
        {
            foreach (var item in layer.Items)
            {
                if (item is ScenePointItem point && point.Source.ObjectIdentityId == objectIdentityId)
                {
                    return point.Position;
                }
            }
        }

        return null;
    }

    /// <summary>视口 Binding 工厂（创建者唯一：工作区打开时创建，每工作区一个，M1 1:1）。</summary>
    internal virtual MapViewportBinding CreateViewportBinding(MapWorkspaceSession workspace)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        MapViewportBinding? binding = null;
        ContentScenePreparationFactory? factory = null;
        if (_contentPreparationFactory is not null)
        {
            factory = request =>
            {
                var plan = _contentPreparationFactory(request);
                // The extent and active Spatial Reference identity come from the same
                // synchronous authoritative source read used to activate SCID/2.
                binding?.SetDeclaredMapExtent(
                    plan.DeclaredExtent,
                    plan.MapInitialStateIdentity,
                    plan.SpatialReferenceIdentity);
                return plan;
            };
        }

        binding = new MapViewportBinding(
            workspace.ViewState,
            contentPreparationFactory: factory,
            preparedPresentationConfig: factory is null ? null : CreateEffectivePreparedConfig());
        return binding;
    }

    /// <summary>
    /// PRA-05 runtime configuration for a newly opened map. Explicit env override
    /// (already captured in <see cref="_preparedPresentationConfig"/>) wins; otherwise the
    /// persisted Settings-page preference decides whether low-zoom visible-set budget is on.
    /// </summary>
    internal PreparedViewportRuntimeConfig? CreateEffectivePreparedConfig()
    {
        if (_preparedPresentationConfig is null)
            return null;
        if (_preparedPresentationConfig.OverviewVisibleSetPolicy is not null)
            return _preparedPresentationConfig;
        var settingsPolicy = _appSettings?.EffectiveVisibleSetPolicy;
        return settingsPolicy is null
            ? _preparedPresentationConfig
            : _preparedPresentationConfig with { OverviewVisibleSetPolicy = settingsPolicy };
    }

    /// <summary>低缩放大图性能模式（设置页开关；默认关闭，完整显示）。</summary>
    public bool IsLowZoomPerformanceModeEnabled
    {
        get => _appSettings?.LowZoomPerformanceModeEnabled ?? false;
        set
        {
            if (_appSettings is null || _appSettings.LowZoomPerformanceModeEnabled == value)
                return;
            _appSettings.SetLowZoomPerformanceModeEnabled(value);
            OnPropertyChanged();
            OnPropertyChanged(nameof(SettingsStatusText));
        }
    }

    /// <summary>设置页可选预算项（50,000 推荐 / 20,000 更省性能）。</summary>
    public IReadOnlyList<LowZoomBudgetOption> LowZoomBudgetOptions => AppSettingsService.BudgetOptions;

    /// <summary>当前选中的低缩放大图绘制预算。</summary>
    public LowZoomBudgetOption SelectedLowZoomBudget
    {
        get
        {
            var current = _appSettings?.LowZoomMaxDrawItems ?? AppSettingsService.DefaultVisibleSetBudget;
            return LowZoomBudgetOptions.FirstOrDefault(option => option.MaxDrawItems == current)
                ?? LowZoomBudgetOptions[0];
        }
        set
        {
            if (_appSettings is null || value is null || _appSettings.LowZoomMaxDrawItems == value.MaxDrawItems)
                return;
            _appSettings.SetLowZoomMaxDrawItems(value.MaxDrawItems);
            OnPropertyChanged();
            OnPropertyChanged(nameof(SettingsStatusText));
        }
    }

    /// <summary>设置页持久化状态说明。</summary>
    public string SettingsStatusText => _appSettings is null
        ? "设置存储尚未接入。"
        : "设置已保存在本机；重新打开地图后生效。";

    /// <summary>
    /// 订阅工作区的语义上下文切换事件（WP-RA-02-A §3.4）：SwitchContextAsync 成功替换
    /// Context 后触发重请求——发起新的 Scene Request，旧 Context 的快照由发布器的
    /// 语义身份清空机制移除，绝不作为新 Context 的有效显示结果。订阅经 entry 保存，
    /// 关闭时退订（防重复订阅与订阅泄漏）。
    /// </summary>
    private void SubscribeContextSwitched(WorkspaceViewportEntry entry)
    {
        void Handler(ValidatedWorkspaceContext context)
            => OnWorkspaceContextSwitched(entry, context);

        entry.Workspace.ContextSwitched += Handler;
        _contextSwitchHandlers[entry.Workspace.WorkspaceId] = Handler;
    }

    /// <summary>退订工作区的语义切换事件（幂等；未订阅时无操作）。</summary>
    private void UnsubscribeContextSwitched(MapWorkspaceSession workspace)
    {
        if (_contextSwitchHandlers.Remove(workspace.WorkspaceId, out var handler))
        {
            workspace.ContextSwitched -= handler;
        }
    }

    /// <summary>语义切换订阅表（workspaceId → handler；与 _viewportBindings 同步增删）。</summary>
    private readonly Dictionary<Guid, Action<ValidatedWorkspaceContext>> _contextSwitchHandlers = new();

    /// <summary>
    /// 语义切换事件处理器：Binding 已关闭或工作区已进入关闭流程时忽略（关闭路径
    /// 已阻止新请求，迟到的切换事件不得触碰已关闭 Runtime）；否则发起重请求，
    /// 结果经状态文本可观察（失败不冒充成功）。事件可能在 ThreadPool 线程触发
    /// （R1-P1-01）：本方法只做线程无关的判定与请求发起，任何 ViewModel 属性
    /// 更新一律经 <see cref="_uiDispatcher"/> 投递到 UI 线程。
    /// </summary>
    private void OnWorkspaceContextSwitched(WorkspaceViewportEntry entry, ValidatedWorkspaceContext context)
    {
        if (entry.Binding.IsClosed || entry.Workspace.IsClosed)
        {
            return;
        }

        _ = HandleContextSwitchedAsync(entry, context);
    }

    private async Task HandleContextSwitchedAsync(WorkspaceViewportEntry entry, ValidatedWorkspaceContext context)
    {
        SceneRequestResult request;
        try
        {
            request = await entry.Binding.RequestSceneAsync(context).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // R2-P0 防御路径：管线失败已在 Binding 内归一化为携带请求身份的 Failed
            // 结果并经统一发布守卫（<see cref="PublishContextSwitchStatus"/>），正常
            // 不会到达此处。能到达此处的只有管线之外的异常（编程缺陷级），且无请求
            // 身份可用——只能记录观察（不得吞掉），绝不发布状态：无身份可判定该失败
            // 是否仍是最新请求，发布即可能让旧失败覆盖当前请求的状态（R2-P0 竞态）。
            _log?.Warn("ProjectWorkspace", "语义切换重请求异常（无请求身份，仅记录不发布状态）。", ex);
            return;
        }

        // R2-P0：请求携带的管线异常原样观察记录（Binding 归一化不吞异常）；
        // 失败是否可视化由统一发布守卫决定——仅当前有效请求（含失败结果）可发布。
        if (request.Failure is { } failure)
        {
            _log?.Warn("ProjectWorkspace", "语义切换重请求失败。", failure);
        }

        PublishContextSwitchStatus(entry, request);
    }

    /// <summary>
    /// 语义切换请求结果的 UI 状态发布（R1-P1-01 / R1-P2-01 / R2-P0 / R3-01 统一路径）：
    /// 成功结果与失败结果（含 Binding 归一化的管线异常）共用本方法。
    ///
    /// 三层守卫（R3-01 后的完整结构）：
    /// 1. 投递前预检（<see cref="IsRequestCurrent"/>）：注定过期的请求不入队（优化层，
    ///    非正确性层）；丢弃经 <see cref="LogDiscardedStatus"/> 留痕（可观察的完成信号）。
    /// 2. 投递回调内的关闭检查：Binding/工作区已关闭则放弃——二者均为 sticky 终态
    ///    （关闭后永不回开），对终态标志的 check-then-act 不存在"检查后被撤销"的窗口。
    /// 3. <see cref="MapViewportBinding.PublishIfRequestCurrent"/>：请求身份判定与
    ///    <c>WorkspaceStatusText</c> 赋值在 Binding 的 <c>_stateGate</c> 同一临界区内
    ///    <strong>原子完成</strong>（R3-01 正确性层）——该锁同时串行化
    ///    <see cref="MapViewportBinding.RequestSceneAsync"/> 的请求身份分配，因此
    ///    "新请求取得更新身份"不可能插入"旧请求身份判定通过"与"旧请求状态写入完成"
    ///    之间；R2 修复前的 check-then-write 竞态窗口从机制上消除。
    ///
    /// 线程与重入（R3-01 约束 3/7/8）：
    /// - UI 属性赋值仍只发生在 UI Dispatcher 线程（回调内同步执行，锁内无 await）；
    /// - <c>_stateGate</c> 为 Binding 实例私有锁（非全局），持有时间仅为"一次身份比较
    ///   + 一次属性赋值"，无 I/O、无 await，不与 <c>_lifecycleGate</c>/<c>_closeGate</c>
    ///   形成嵌套获取，无锁顺序问题；
    /// - 赋值触发的 <see cref="System.ComponentModel.INotifyPropertyChanged.PropertyChanged"/>
    ///   同步订阅者在本临界区内执行：同线程重入 <c>_stateGate</c>（Monitor 可重入）不会
    ///   死锁；若订阅者同步发起新请求（重入身份分配），其发生因果上晚于本次已通过的
    ///   身份判定，且新请求自身的发布随后覆盖——最终状态仍归属最新请求，无状态倒退。
    ///   订阅者异常由下方 catch 就地隔离，不会把锁留在损坏状态（Monitor 语义：异常即退出
    ///   临界区并释放锁）。
    /// </summary>
    private void PublishContextSwitchStatus(WorkspaceViewportEntry entry, SceneRequestResult request)
    {
        // 投递前预检（优化层）：投递期间工作区可能已关闭、更新的请求可能已发起，
        // 二者均不得再修改 ViewModel 状态——过期请求的结果（含失败）同样被丢弃。
        if (!IsRequestCurrent(entry.Binding, entry.Workspace, request))
        {
            LogDiscardedStatus(entry, request, "投递前守卫");
            return;
        }

        _uiDispatcher.Post(() =>
        {
            // 关闭检查（终态 sticky 标志；与 _stateGate 判定分开，见上文第 2 层说明）。
            if (entry.Binding.IsClosed || entry.Workspace.IsClosed)
            {
                LogDiscardedStatus(entry, request, "回调执行时关闭守卫");
                return;
            }

            try
            {
                // R3-01 正确性层：身份判定与状态写入在 Binding 的 _stateGate 临界区内
                // 原子完成（见本方法 XML 文档）。发布失败（请求已过期）同样留痕。
                var published = entry.Binding.PublishIfRequestCurrent(request.RequestIdentity, () =>
                {
                    WorkspaceStatusText = $"工作区「{entry.Workspace.MapName}」语义切换：{DescribeOutcome(request.Outcome)}";
                });

                if (!published)
                {
                    LogDiscardedStatus(entry, request, "回调执行时身份守卫");
                }
            }
            catch (Exception ex)
            {
                // PropertyChanged 订阅者异常不得外泄到 Dispatcher（否则成为不可观察
                // 的未处理异常）；就地记录保留诊断（R1-P1-01 第 8 条）。
                _log?.Warn("ProjectWorkspace", "语义切换状态更新失败。", ex);
            }
        });
    }

    /// <summary>
    /// 过期请求结果丢弃留痕（R3-02）：丢弃路径唯一可观察的诊断事件，既是生产侧
    /// 可观测性（过期结果丢弃本就是值得记录的呈现事件），也是回归测试的确定性
    /// 完成信号——测试据此确认"身份判定已执行且结果为丢弃"，再断言 Dispatcher
    /// 队列与 UI 状态（R3-02 第 3/4 条）。日志失败不参与控制流（调用方无 catch 依赖）。
    /// </summary>
    private void LogDiscardedStatus(WorkspaceViewportEntry entry, SceneRequestResult request, string guard)
        => _log?.Info(
            "ProjectWorkspace",
            $"语义切换请求结果已丢弃（{guard}）：请求 {request.RequestIdentity} 已非最新（当前 " +
            $"{entry.Binding.LatestInitiatedRequestIdentity}）或视口/工作区已关闭；UI 状态保持最新有效请求。");

    /// <summary>
    /// 请求结果发布守卫（R1-P2-01 / R2-P0，成功与失败唯一的有效性规则）：
    /// Binding/工作区存活，且该请求仍是本 Binding 最新发起的请求。请求身份为每
    /// 实例私有单调计数（非全局静态），工作区之间互不影响；关闭再重新打开的工作区
    /// 拥有全新 Binding 实例，旧实例的请求不可能污染新实例。失败结果（含归一化的
    /// 管线异常）走同一规则——不存在第二套判定逻辑。
    /// </summary>
    private static bool IsRequestCurrent(MapViewportBinding binding, MapWorkspaceSession workspace, SceneRequestResult request)
        => !binding.IsClosed
            && !workspace.IsClosed
            && binding.LatestInitiatedRequestIdentity == request.RequestIdentity;

    /// <summary>场景请求结果的人类可读描述（WP-RA-02-A §3.5：失败状态明确、可观察，不伪装成功）。</summary>
    private static string DescribeOutcome(PresentationRequestOutcome outcome) => outcome.State switch
    {
        PresentationRequestState.Published => $"场景已发布（快照 v{outcome.PublishedSnapshotVersion}）。",
        PresentationRequestState.Failed => $"场景请求失败：{outcome.Diagnostic}",
        PresentationRequestState.RejectedClosed => "场景请求被拒绝：视口呈现管线已关闭。",
        PresentationRequestState.RejectedStale => $"场景请求被拒绝（过期候选）：{outcome.Diagnostic}",
        PresentationRequestState.Cancelled => "场景请求已取消。",
        PresentationRequestState.Superseded => "场景请求已被更新的请求取代。",
        _ => $"场景请求结束（{outcome.State}）。",
    };

    /// <summary>
    /// 关闭项目会话命令：只委托唯一编排方法（ADR-10 §7.2；不得保留旧的
    /// "先 Session.CloseAsync 再 ProjectClosed"顺序）。失败呈现诊断并保留重试能力
    /// （WP-30B 3A 统一裁决 2.2：失败不永久锁死生命周期对象）。
    /// </summary>
    [RelayCommand]
    private async Task CloseProjectAsync(CancellationToken cancellationToken)
    {
        try
        {
            await CloseProjectLifetimeAsync(cancellationToken).ConfigureAwait(true);
            WorkspaceStatusText = "项目会话已关闭。";
        }
        catch (Exception ex)
        {
            // 异常已在编排内记录；此处保证命令路径也观察到异常（不留未观察异常），
            // 并如实呈现失败。失败后编排任务已复位，用户可再次触发重试。
            _log?.Error("ProjectWorkspace", "项目关闭失败。", ex);
            WorkspaceStatusText = $"项目关闭失败：{ex.Message}（可再次关闭重试；详见日志）。";
        }
    }

    /// <summary>
    /// C2 唯一业务编排入口（ADR-10 §7.2 + WP-30B 3A 统一裁决）：关闭该会话下全部存活
    /// Binding → 关闭 ProjectSession → 清理视图集合 → ProjectClosed 一次。
    ///
    /// 幂等契约（行为级）：进行中重复调用（含"关闭项目"命令与 Window.Closing 的并发
    /// 触发）共享并等待同一编排任务，不并行、不跳过、不重复释放。
    /// 重试契约（统一裁决 2.2/2.3）：编排失败后任务字段复位为 null——下一次调用启动
    /// 新一轮编排，只补未完成的阶段（Binding 失败阶段与 Session 失败阶段均有各自的
    /// 阶段级完成标记，已成功释放的资源不会重复释放）；成功为终态，任务字段保留。
    /// P1-01：CAS 成功即"不可逆关闭状态"的启动点（<see cref="_closeLifetimeStarted"/>
    /// sticky 置位）——此后新的 OpenWorkspace 被拒绝、在途打开被就地回收，重试不复位。
    /// 实现约定：先把"已启动"任务写入共享字段，编排体才开始执行——即使编排体在当前
    /// 调用栈内同步完成（ProjectClosed → Window.Close → Closing 重入链），重入也只会
    /// 看到已启动并等待同一任务，不会第二次执行。
    /// </summary>
    public Task CloseProjectLifetimeAsync(CancellationToken cancellationToken = default)
    {
        // 取消令牌只用于启动前的拒绝（ADR-10 幂等契约 6：启动后跑到结束，不中途放弃）。
        if (cancellationToken.IsCancellationRequested)
        {
            return Task.FromCanceled(cancellationToken);
        }

        var existing = Volatile.Read(ref _projectCloseLifetimeTask);
        if (existing is not null)
        {
            return existing;
        }

        // RunContinuationsAsynchronously：等待者（窗口 Closing 处理器）不得在编排体
        // 执行栈内同步恢复，避免重入链上的任何同步等待自旋。
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var raced = Interlocked.CompareExchange(ref _projectCloseLifetimeTask, completion.Task, null);
        if (raced is not null)
        {
            return raced;
        }

        // sticky 启动标记：CAS 成功即置位、永不复位（统一裁决 2.4 关闭不可逆）。
        Volatile.Write(ref _closeLifetimeStarted, true);
        _projectCloseLifetimeFinished = false;

        // 编排体的返回 Task 永不 fault（全部异常路由进 completion，由等待者观察），
        // 因此丢弃安全：不留未观察的后台任务。
        _ = ExecuteProjectCloseLifetimeAsync(completion);
        return completion.Task;
    }

    /// <summary>
    /// C2 编排体（ADR-10 §7.2 步骤 1–4，按依赖方向不可重排；WP-30B 3A 统一裁决 2.3）。
    /// 步骤 1 为单遍排空（P1-01 第 4 条）：对本轮启动时所有"关闭尚未成功"的 Binding
    /// 各尝试一次；单个失败记诊断、收集异常后继续其余 Binding（阶段隔离）——该 Binding
    /// 留待下一次编排重试（失败阶段可重新执行，不在此轮内死循环）。
    /// 步骤 2 的会话关闭不因 Binding 失败而跳过（后续阶段不因前一阶段异常被永久跳过）；
    /// 会话关闭失败时跳过步骤 3/4（集合状态与会话真实状态一致性依赖会话关闭成功），
    /// 留待重试。
    /// 异常传播（统一裁决 2.3/2.5）：单异常原样保留，多异常按阶段顺序聚合为
    /// AggregateException；原始异常信息不丢失。
    /// 日志纪律（DEF-03）：本方法内的所有日志都是 best-effort——日志实现自身的
    /// 异常绝不参与生命周期收尾的控制流，原始生命周期异常优先传递给等待者。
    /// </summary>
    private async Task ExecuteProjectCloseLifetimeAsync(TaskCompletionSource completion)
    {
        List<Exception>? failures = null;
        try
        {
            // 步骤 1：单遍排空本轮启动时所有"关闭尚未成功"的 Binding（B 子序；
            // 失败收集后继续其余 Binding，失败者留待重试——ADR-10 §7.2 阶段隔离）。
            WorkspaceViewportEntry[] pending;
            lock (_lifecycleGate)
            {
                pending = _viewportBindings.Values.Where(e => !e.Binding.IsCloseSucceeded).ToArray();
            }

            foreach (var entry in pending)
            {
                try
                {
                    await entry.Binding.RequestClose().ConfigureAwait(true);
                }
                catch (Exception ex)
                {
                    // best-effort 日志：即使 Warn 失败也必须继续关闭其余 Binding。
                    WarnBestEffort($"视口 Binding {entry.Binding.BindingId:N} 关闭失败，继续关闭其余视口。", ex);
                    (failures ??= new List<Exception>()).Add(ex);
                }
            }

            // 步骤 2：关闭 ProjectSession（以 None 跑到结束——中途取消会留下
            // "Binding 已关、会话未关"的半关闭状态）。Binding 失败不阻断本步骤
            // （统一裁决 2.3：后续阶段不因前一阶段异常被永久跳过）。
            try
            {
                await Session.CloseAsync(CancellationToken.None).ConfigureAwait(true);
            }
            catch (Exception ex)
            {
                WarnBestEffort("项目会话关闭失败，留待重试。", ex);
                (failures ??= new List<Exception>()).Add(ex);

                // 会话未关闭：跳过步骤 3/4（跳过不等于永久跳过——重试会重新到达）。
                throw BuildCloseFailure(failures);
            }

            // 步骤 2.5：会话已关闭但步骤 1 存在 Binding 失败——不得清空集合
            // （未成功关闭的呈现资源绝不被静默丢弃），以聚合异常失败本轮，
            // 失败 Binding 留待重试（届时 Session.CloseAsync 幂等返回，代价为零）。
            if (failures is not null)
            {
                throw BuildCloseFailure(failures);
            }

            // 步骤 3：清理视图集合（Session.CloseAsync 只清 Application 的 _workspaces，
            // 不会清 ViewModel 的 ObservableCollection）。
            // P1-01 第 5 条：清空 Binding 集合前断言"无未成功关闭的 Binding"——到达
            // 本步骤时步骤 1 已排空且全部成功，仍存在未关闭 Binding 属实现缺陷
            // （排空快照遗漏），宁可让 C2 失败，也绝不静默清掉未关闭的呈现资源。
            lock (_lifecycleGate)
            {
                var unclosed = _viewportBindings.Values.Where(e => !e.Binding.IsCloseSucceeded).ToList();
                if (unclosed.Count > 0)
                {
                    throw new InvalidOperationException(
                        $"C2 收尾不变量被破坏：清空 Binding 集合时仍有 {unclosed.Count} 个未成功关闭的 Binding。");
                }

                _viewportBindings.Clear();
            }

            // 全部 Binding 已成功关闭：退订全部语义切换订阅（WP-RA-02-A，防泄漏）。
            foreach (var workspace in Workspaces.ToArray())
            {
                UnsubscribeContextSwitched(workspace);
            }

            Workspaces.Clear();

            // 步骤 4：通知窗口（ProjectClosed → Window 允许最终关闭）。仅在全部阶段
            // 成功时触发（异常路径在此前已抛出）；因此 C2 全程 ProjectClosed 至多一次。
            // P2-02：逐订阅者隔离异常——订阅者失败既不阻断其余订阅者，也不把已经
            // 成功完成的资源关闭重新判定为失败（否则重试会重复触发通知，
            // 违反"至多通知一次"契约；详见 <see cref="NotifyProjectClosedSafely"/>）。
            NotifyProjectClosedSafely();
        }
        catch (Exception ex)
        {
            // DEF-03：先保存原始生命周期异常，再做 best-effort 日志——日志失败
            // 既不覆盖原始异常，也不会让下方 Finished / SetException 收尾被跳过。
            WarnBestEffort("项目生命周期关闭失败。", ex);
            FailCloseLifetime(completion, ex);
            return;
        }

        // DEF-02：先置 Finished（volatile 写）再完成任务。完成顺序不可交换——
        // 从 completion.Task 恢复的等待者在观察到任务完成时，必然已经能读到
        // Finished == true。成功与失败同序。
        _projectCloseLifetimeFinished = true;
        completion.SetResult();
    }

    /// <summary>
    /// C2 失败收尾（统一裁决 2.2）：置 Finished → 复位任务字段（重试入口）→
    /// 向等待者传播原始异常。任务字段复位必须晚于 Finished 置位且只复位自己的任务
    /// （比较后交换）：重试启动的新任务绝不会被旧编排的失败收尾误杀。
    /// </summary>
    private void FailCloseLifetime(TaskCompletionSource completion, Exception failure)
    {
        _projectCloseLifetimeFinished = true;
        Interlocked.CompareExchange(ref _projectCloseLifetimeTask, null, completion.Task);
        completion.SetException(failure);
    }

    /// <summary>按统一裁决 2.3/2.5 聚合本轮收集的异常：单个原样返回，多个按阶段顺序聚合。</summary>
    private static Exception BuildCloseFailure(List<Exception> failures)
        => failures.Count == 1 ? failures[0] : new AggregateException(failures);

    /// <summary>
    /// 按订阅注册顺序逐一通知 <see cref="ProjectClosed"/>；单个订阅者抛异常就地隔离
    /// （best-effort 日志），不阻断后续订阅者，也不改变 C2 已经成功的关闭结果。
    /// 设计依据：到达本方法时步骤 1–3（Binding 关闭、会话关闭、集合清理）已全部
    /// 成功——通知是"资源已全部关闭"的完成信号而非关闭阶段，没有可重试的未完成
    /// 阶段。若订阅者异常外泄导致 C2 判定失败，重试会在资源全部就绪的状态下再次
    /// 执行到本方法，造成第二次通知，违反"至多通知一次"契约（P2-02）。故唯一
    /// 一致的处置是：隔离 + 记录，C2 成功收尾（Finished / SetResult 照常执行）。
    /// 日志纪律（DEF-03）：单个订阅者异常经 <see cref="WarnBestEffort"/> 记录，
    /// 日志实现自身的异常同样不可能阻断通知循环或收尾。
    /// </summary>
    private void NotifyProjectClosedSafely()
    {
        var handlers = ProjectClosed;
        if (handlers is null)
        {
            return;
        }

        foreach (var handler in handlers.GetInvocationList())
        {
            try
            {
                ((Action)handler)();
            }
            catch (Exception ex)
            {
                WarnBestEffort("ProjectClosed 订阅者通知失败（已隔离，不影响其余订阅者与关闭结果）。", ex);
            }
        }
    }

    /// <summary>
    /// best-effort 警告日志（DEF-03）：日志实现的异常就地吞掉、不向外传播——
    /// 只限 C2 编排路径使用；日志失败不改变任何关闭决策。
    /// P2-01：<paramref name="exception"/> 可省略（无异常上下文的诊断日志同样
    /// 经此调用，保证孤儿工作区回收路径上的任何日志都不可能阻断清理流程）。
    /// </summary>
    private void WarnBestEffort(string message, Exception? exception = null)
    {
        try
        {
            _log?.Warn("ProjectWorkspace", message, exception);
        }
        catch
        {
            // 日志失败本身不可恢复也不可观察（再记一次日志只会级联失败）；
            // 生命周期收尾（Finished / SetException）不依赖本调用。
        }
    }
}
