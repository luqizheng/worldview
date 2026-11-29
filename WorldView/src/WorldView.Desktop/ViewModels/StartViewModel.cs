using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WorldView.Application.Abstractions;
using WorldView.Application.Sessions;
using WorldView.Application.UseCases;

namespace WorldView.Desktop.ViewModels;

/// <summary>
/// 启动面 ViewModel（AF-01 §4.1 第 6 步）：创建项目 / 打开项目 / 最近项目。
/// 只通过 Application 用例交互；不做任何领域 SQL 或文件写入。
///
/// WP-30C-UI-TABS-01 打开项目 Loading 契约：
/// - 点击打开后立即（首个 await 之前）进入 <see cref="OpenLoadingState.OpeningProject"/>；
/// - 防重复的权威手段是命令入口处检查 <see cref="OpenLoadingState"/>（点击产生的新请求
///   直接拒绝，不进入用例，绝不会重复创建 ProjectSession）；按钮禁用只是可见性呈现；
/// - 加载期间打开/浏览/创建入口全部禁用（<see cref="CanOpenProject"/> 等派生布尔）；
/// - Loading 的退出是方法级 try/catch/finally：成功 → Idle（进入项目界面）、取消 →
///   Idle（<see cref="CancelPendingOpenProject"/>，窗口关闭时由窗口层触发）、异常 →
///   Failed（错误可见、入口恢复、可立即重试）；任何路径不得停留在 Opening*；
/// - <see cref="OpenPackageCoreAsync"/> 是用例调用的唯一 seam（internal virtual），
///   Application 侧"失败/取消按逆序释放资源"的契约保证无半初始化会话泄漏。
///
/// WP-30C-REVIEW-FIX-01 创建项目统一在途契约：
/// - "创建项目包 → 创建成功后打开该项目包"是一个完整的、不可重入的用户操作——
///   创建入口一次性获取在途操作权（<see cref="OpenLoadingState.CreatingProject"/>），
///   创建成功后在同一操作内切换到 OpeningProject 进入打开阶段，互斥权全程不释放，
///   绝不经过公开打开入口守卫（否则会被自身的在途状态拒绝）；
/// - 创建期间的再创建 / 打开已有项目 / 打开最近项目 / 浏览改路径入口统一被
///   权威守卫拒绝（<see cref="IsInFlightOperation"/> 同一判定）；
/// - 创建失败 / 取消 / 打开失败均正确退出在途状态，失败后可立即重试；
///   不产生重复创建、重复会话或半初始化会话。
/// </summary>
public partial class StartViewModel : ObservableObject
{
    private readonly CreateProjectUseCase _createProjectUseCase;
    private readonly OpenProjectUseCase _openProjectUseCase;
    private readonly IRecentProjectsStore _recentProjectsStore;
    private readonly IAppLog? _log;

    /// <summary>在途打开的取消源（窗口关闭时取消；进行中才非 null，收尾即置空）。</summary>
    private CancellationTokenSource? _openProjectCts;

    public StartViewModel(
        CreateProjectUseCase createProjectUseCase,
        OpenProjectUseCase openProjectUseCase,
        IRecentProjectsStore recentProjectsStore,
        IAppLog? log = null)
    {
        _createProjectUseCase = createProjectUseCase;
        _openProjectUseCase = openProjectUseCase;
        _recentProjectsStore = recentProjectsStore;
        _log = log;
    }

    /// <summary>会话就绪事件：窗口层切换到项目工作区。</summary>
    public event Action<ProjectSession>? ProjectOpened;

    /// <summary>状态栏文本（操作结果与诊断摘要）。</summary>
    [ObservableProperty]
    private string _statusText = "就绪";

    /// <summary>打开流程加载状态（WP-30C-UI-TABS-01，语义见 <see cref="OpenLoadingState"/>）。</summary>
    [ObservableProperty]
    private OpenLoadingState _openLoadingState = OpenLoadingState.Idle;

    /// <summary>是否正在打开项目（Loading 指示器的可见性输入）。</summary>
    public bool IsOpeningProject => OpenLoadingState is OpenLoadingState.OpeningProject;

    /// <summary>是否正在创建项目包（WP-30C-REVIEW-FIX-01：UI 准确区分当前在途操作）。</summary>
    public bool IsCreatingProject => OpenLoadingState is OpenLoadingState.CreatingProject;

    /// <summary>
    /// 是否有任一在途操作（创建或打开，WP-30C-REVIEW-FIX-01）：创建与打开共享同一
    /// 权威互斥——所有入口守卫与可用性投影均以本判定为准。
    /// </summary>
    public bool IsInFlightOperation
        => OpenLoadingState is OpenLoadingState.OpeningProject or OpenLoadingState.CreatingProject;

    /// <summary>打开项目按钮可用性：已选择包路径且当前没有在途操作。</summary>
    public bool CanOpenProject
        => !IsInFlightOperation && !string.IsNullOrWhiteSpace(SelectedPackagePath);

    /// <summary>打开所选最近项目按钮可用性：已选中条目且当前没有在途操作。</summary>
    public bool CanOpenRecent => !IsInFlightOperation && SelectedRecentItem is not null;

    /// <summary>创建项目按钮可用性：已选择保存位置且当前没有在途操作。</summary>
    public bool CanCreateProject
        => !IsInFlightOperation && !string.IsNullOrWhiteSpace(CreateParentDirectory);

    /// <summary>浏览/选择路径按钮可用性（任一在途操作期间禁止改变输入）。</summary>
    public bool CanBrowsePaths => !IsInFlightOperation;

    /// <summary>新建项目名（不含后缀时可自动补 .wvproject）。</summary>
    [ObservableProperty]
    private string _newProjectName = "我的世界";

    /// <summary>由窗口层文件/文件夹选择器设置的目标父目录与待打开包路径。</summary>
    [ObservableProperty]
    private string? _createParentDirectory;

    [ObservableProperty]
    private string? _selectedPackagePath;

    /// <summary>最近项目列表当前选中项。</summary>
    [ObservableProperty]
    private RecentProjectEntry? _selectedRecentItem;

    /// <summary>最近项目列表。</summary>
    public ObservableCollection<RecentProjectEntry> RecentProjects { get; } = new();

    public bool HasRecentProjects => RecentProjects.Count > 0;

    public bool IsRecentProjectsEmpty => RecentProjects.Count == 0;

    /// <summary>最近项目读取失败时的可见诊断（成功加载后清空）。</summary>
    [ObservableProperty]
    private string _recentProjectsLoadDiagnostic = string.Empty;

    /// <summary>输入变化 → 刷新按钮可用性投影（Loading 期间输入被冻结，恢复后重新评估）。</summary>
    partial void OnSelectedPackagePathChanged(string? value) => OnPropertyChanged(nameof(CanOpenProject));

    partial void OnSelectedRecentItemChanged(RecentProjectEntry? value) => OnPropertyChanged(nameof(CanOpenRecent));

    partial void OnCreateParentDirectoryChanged(string? value)
    {
        OnPropertyChanged(nameof(CanCreateProject));
        OnPropertyChanged(nameof(CanBrowsePaths));
    }

    partial void OnOpenLoadingStateChanged(OpenLoadingState value)
    {
        OnPropertyChanged(nameof(IsOpeningProject));
        OnPropertyChanged(nameof(IsCreatingProject));
        OnPropertyChanged(nameof(IsInFlightOperation));
        OnPropertyChanged(nameof(CanOpenProject));
        OnPropertyChanged(nameof(CanOpenRecent));
        OnPropertyChanged(nameof(CanCreateProject));
        OnPropertyChanged(nameof(CanBrowsePaths));
    }

    /// <summary>
    /// 启动时加载最近项目，并刷新空状态投影。存储读取失败转为状态与日志，
    /// 不向启动窗口抛出，也不影响新建/手动打开项目。
    /// </summary>
    public async Task LoadRecentProjectsAsync()
    {
        RecentProjects.Clear();
        try
        {
            var recents = await _recentProjectsStore.LoadAsync().ConfigureAwait(true);
            foreach (var entry in recents)
            {
                RecentProjects.Add(entry);
            }

            RecentProjectsLoadDiagnostic = string.Empty;
            if (StatusText.StartsWith("最近项目加载失败", StringComparison.Ordinal))
            {
                StatusText = "就绪";
            }
        }
        catch (Exception ex)
        {
            ReportRecentProjectsLoadFailure(ex);
        }
        finally
        {
            OnPropertyChanged(nameof(HasRecentProjects));
            OnPropertyChanged(nameof(IsRecentProjectsEmpty));
        }
    }

    /// <summary>把最近项目加载失败落为可见状态并写入应用日志（供启动窗口兜底路径复用）。</summary>
    internal void ReportRecentProjectsLoadFailure(Exception ex)
    {
        _log?.Error("StartWindow", "最近项目加载失败。", ex);
        RecentProjectsLoadDiagnostic = "最近项目加载失败（详见日志）。";
        StatusText = RecentProjectsLoadDiagnostic;
    }

    /// <summary>
    /// 创建项目包命令入口（目标父目录由窗口层选择）。创建成功后走同一打开编排。
    /// WP-30C-REVIEW-FIX-01：创建纳入统一在途操作——本入口一次性获取在途操作权
    /// （<see cref="OpenLoadingState.CreatingProject"/>，首个 await 之前），创建→打开
    /// 全程持有；期间的再创建 / 打开已有项目 / 打开最近项目 / 浏览改路径入口均被
    /// 同一权威守卫（<see cref="IsInFlightOperation"/>）拒绝。
    ///
    /// 刻意不带 CancellationToken：带 token 的 [RelayCommand] 会生成"可取消"的
    /// AsyncRelayCommand，其 ExecuteAsync 语义是"取消在途执行并重启"——在途创建期间
    /// 再次点击会在本方法看到状态之前就把上一次创建静默取消，统一守卫失效。
    /// 普通命令的重入回调会真正到达本守卫并被拒绝（连续点击只执行一次创建）。
    /// 创建阶段的取消走窗口关闭通道 <see cref="CancelPendingOpenProject"/>。
    /// </summary>
    [RelayCommand]
    private Task CreateProjectAsync()
    {
        // 权威入口守卫（非仅按钮禁用）：任一在途操作期间的新请求直接拒绝，不进入用例。
        if (IsInFlightOperation)
        {
            StatusText = OpenLoadingState is OpenLoadingState.CreatingProject
                ? "正在创建项目，请等待当前操作完成。"
                : "正在打开项目，请等待当前打开完成。";
            return Task.CompletedTask;
        }

        if (string.IsNullOrWhiteSpace(CreateParentDirectory))
        {
            StatusText = "请先选择保存位置。";
            return Task.CompletedTask;
        }

        // 在途操作权在此获取；创建与后续打开共享同一互斥，全程不释放。
        OpenLoadingState = OpenLoadingState.CreatingProject;

        // 创建阶段的取消通道（窗口关闭 → CancelPendingOpenProject 取消任一在途操作）；
        // 创建成功进入打开阶段后，打开阶段会换成自己的链接 cts，此处只清理自己的。
        var cts = new CancellationTokenSource();
        _openProjectCts = cts;
        return CreateProjectCoreAsync(CreateParentDirectory, NewProjectName.Trim(), cts);
    }

    /// <summary>
    /// 创建项目核心（已持有在途操作权，WP-30C-REVIEW-FIX-01）：在途权由命令入口获取，
    /// 本方法全程不释放——创建成功后切换到 OpeningProject 并直接进入已持有在途权的
    /// 打开阶段（<see cref="OpenOwnedProjectPackageAsync"/>），绝不经过公开打开入口守卫
    /// （否则会被自身的在途状态拒绝，形成"包已创建但没有自动打开"的新缺陷）。
    /// 创建失败 / 取消 / 异常在本方法内收尾（Failed / Idle），任何路径不得停留在
    /// CreatingProject；失败后入口全部恢复，可立即重试。
    /// </summary>
    private async Task CreateProjectCoreAsync(string parentDirectory, string projectName, CancellationTokenSource createCts)
    {
        var cancellationToken = createCts.Token;
        StatusText = "正在创建项目包…";
        try
        {
            var result = await CreateProjectPackageCoreAsync(parentDirectory, projectName, cancellationToken)
                .ConfigureAwait(true);

            switch (result.Outcome)
            {
                case CreateProjectOutcome.Succeeded:
                    StatusText = $"项目包已创建：{result.PackageRootPath}";
                    // 创建→打开无缝衔接：同一在途操作内切换阶段（互斥权从不释放）。
                    await OpenOwnedProjectPackageAsync(result.PackageRootPath!, cancellationToken).ConfigureAwait(true);
                    break;
                case CreateProjectOutcome.Cancelled:
                    // 取消不是失败：回到空闲态（可立即重试）。
                    StatusText = "已取消创建项目。";
                    OpenLoadingState = OpenLoadingState.Idle;
                    break;
                case CreateProjectOutcome.CoreDomainProjectCreationUnavailable:
                    StatusText = "已停止在 bootstrap 边界（依赖门槛）：Core Domain 项目创建服务尚未实现，"
                        + "未生成任何包文件，详见 AF-02 实施报告。";
                    OpenLoadingState = OpenLoadingState.Failed;
                    break;
                case CreateProjectOutcome.DestinationExists:
                    StatusText = result.Diagnostic ?? "目标路径已存在。";
                    OpenLoadingState = OpenLoadingState.Failed;
                    break;
                default:
                    StatusText = result.Diagnostic ?? "创建失败。";
                    OpenLoadingState = OpenLoadingState.Failed;
                    break;
            }
        }
        catch (OperationCanceledException)
        {
            // 取消不是失败：回到空闲态（可立即重试）。
            StatusText = "已取消创建项目。";
            OpenLoadingState = OpenLoadingState.Idle;
        }
        catch (Exception ex)
        {
            // 异常后入口绝不永久禁用（Failed 态不禁用任何入口），错误可见、可立即重试。
            _log?.Warn("StartWindow", "创建项目失败。", ex);
            StatusText = $"创建项目失败：{ex.Message}（可重新尝试）。";
            OpenLoadingState = OpenLoadingState.Failed;
        }
        finally
        {
            // 兜底（生命周期契约）：任何路径都不得停留在 CreatingProject。
            // （创建成功进入打开阶段后，状态已切换为 OpeningProject，由打开阶段收尾。）
            if (OpenLoadingState is OpenLoadingState.CreatingProject)
            {
                OpenLoadingState = OpenLoadingState.Idle;
            }

            // 只清理创建阶段自己的取消通道（打开阶段已换上自己的链接 cts 时不动）。
            Interlocked.CompareExchange(ref _openProjectCts, null, createCts);
        }
    }

    /// <summary>打开选定包路径（由窗口层选择）。</summary>
    [RelayCommand]
    private Task OpenProjectAsync(CancellationToken cancellationToken)
        => OpenProjectPackageAsync(SelectedPackagePath!, cancellationToken);

    /// <summary>打开最近项目。</summary>
    [RelayCommand]
    private Task OpenRecentAsync(RecentProjectEntry? entry, CancellationToken cancellationToken)
    {
        if (entry is null)
        {
            return Task.CompletedTask;
        }

        return OpenProjectPackageAsync(entry.PackagePath, cancellationToken);
    }

    /// <summary>
    /// 打开项目包的唯一公开编排入口（命令共用；WP-30C-UI-TABS-01 / WP-30C-REVIEW-FIX-01）：
    /// 权威入口守卫拒绝任一在途操作（创建或打开）期间的新请求（含同一项目与不同项目），
    /// 通过后交由已持有在途权的唯一编排体 <see cref="OpenOwnedProjectPackageAsync"/> 执行；
    /// 成功/取消/异常分别收尾，绝不把状态机留在 Loading。
    /// </summary>
    public Task OpenProjectPackageAsync(string packagePath, CancellationToken cancellationToken = default)
    {
        // 权威入口守卫（非仅按钮禁用）：任一在途操作期间的新点击直接拒绝，不进入用例。
        if (IsInFlightOperation)
        {
            StatusText = OpenLoadingState is OpenLoadingState.CreatingProject
                ? "正在创建项目，请等待当前操作完成。"
                : "正在打开项目，请等待当前打开完成。";
            return Task.CompletedTask;
        }

        if (string.IsNullOrWhiteSpace(packagePath))
        {
            StatusText = "请先选择 .wvproject 包目录。";
            return Task.CompletedTask;
        }

        return OpenOwnedProjectPackageAsync(packagePath, cancellationToken);
    }

    /// <summary>
    /// 已持有在途操作权的唯一打开编排体（WP-30C-REVIEW-FIX-01）：公开入口（通过守卫后）
    /// 与创建成功后的无缝衔接共用；本方法不再做入口守卫——调用方已通过权威守卫。
    /// Loading 在首个 await 之前置位（创建衔接路径由此从 CreatingProject 切换），
    /// 退出为方法级 try/catch/finally，任何路径不得停留在 Loading。
    /// </summary>
    private async Task OpenOwnedProjectPackageAsync(string packagePath, CancellationToken cancellationToken)
    {
        // Loading 立即置位（首个 await 之前）：用户点击的下一刻 UI 即进入 Loading 态。
        OpenLoadingState = OpenLoadingState.OpeningProject;
        StatusText = "正在打开项目……";

        // 窗口关闭取消通道（生命周期契约）：链接命令令牌，CancelPendingOpenProject 可随时取消。
        var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _openProjectCts = cts;
        try
        {
            var result = await OpenPackageCoreAsync(packagePath, cts.Token).ConfigureAwait(true);

            switch (result.Outcome)
            {
                case OpenProjectOutcome.Succeeded:
                    StatusText = $"已打开：{result.Session!.ProjectDisplayName ?? result.Session.CanonicalPackagePath}";
                    await _recentProjectsStore.RecordOpenedAsync(
                        result.Session.CanonicalPackagePath, DateTimeOffset.UtcNow).ConfigureAwait(true);
                    ProjectOpened?.Invoke(result.Session);
                    OpenLoadingState = OpenLoadingState.Idle;
                    break;

                case OpenProjectOutcome.Cancelled:
                    StatusText = "已取消打开项目。";
                    OpenLoadingState = OpenLoadingState.Idle;
                    break;

                case OpenProjectOutcome.DuplicateOpen:
                    // 同包已有会话：激活既有会话（不重复创建 ProjectSession）。
                    StatusText = result.Diagnostic ?? "该项目包已打开。";
                    ProjectOpened?.Invoke(result.ExistingSession!);
                    OpenLoadingState = OpenLoadingState.Idle;
                    break;

                case OpenProjectOutcome.ProjectIdentityUnavailable:
                    StatusText = "打开已 fail-closed（依赖门槛）：Core Domain 项目身份读取服务尚未实现，"
                        + "包结构与数据库校验已通过；正式打开需待 Core Domain 持久化落地。详见 AF-02 实施报告。";
                    OpenLoadingState = OpenLoadingState.Failed;
                    break;

                case OpenProjectOutcome.InvalidPackage:
                    StatusText = result.Report?.ToSummary() ?? "包校验失败。";
                    OpenLoadingState = OpenLoadingState.Failed;
                    break;

                default:
                    StatusText = result.Diagnostic ?? "打开失败。";
                    OpenLoadingState = OpenLoadingState.Failed;
                    break;
            }
        }
        catch (OperationCanceledException)
        {
            // 取消不是失败：回到空闲态（可立即重试）。用例侧已按逆序释放已获取资源。
            StatusText = "已取消打开项目。";
            OpenLoadingState = OpenLoadingState.Idle;
        }
        catch (Exception ex)
        {
            // 异常后按钮绝不永久禁用（Failed 态不禁用任何入口），错误可见、可立即重试。
            _log?.Warn("StartWindow", "打开项目失败。", ex);
            StatusText = $"打开项目失败：{ex.Message}（可重新尝试）。";
            OpenLoadingState = OpenLoadingState.Failed;
        }
        finally
        {
            // 兜底（生命周期契约）：任何路径都不得停留在 Loading——
            // 若上面某分支遗漏收尾，在此强制退出 Loading 态。
            _openProjectCts = null;
            if (OpenLoadingState is OpenLoadingState.OpeningProject)
            {
                OpenLoadingState = OpenLoadingState.Idle;
            }
        }
    }

    /// <summary>
    /// 取消在途操作（打开或创建；窗口关闭 / 应用退出时由窗口层调用；WP-30C-UI-TABS-01
    /// 生命周期契约"窗口关闭时正确取消仍在进行的加载任务"，WP-30C-REVIEW-FIX-01 扩展到
    /// 创建阶段）。用例按取消契约逆序释放已获取资源，不产生半初始化会话；无在途操作时为空操作。
    /// </summary>
    public void CancelPendingOpenProject()
        => Interlocked.Exchange(ref _openProjectCts, null)?.Cancel();

    /// <summary>
    /// 用例调用 seam（internal virtual，测试用）：与 <see cref="ProjectWorkspaceViewModel
    /// .CreateViewportBinding"/> 同模式——生产路径唯一，测试用子类覆写以注入在途门控与
    /// 调用计数，验证"连续点击只执行一次有效打开"。
    /// </summary>
    internal virtual Task<OpenProjectResult> OpenPackageCoreAsync(string packagePath, CancellationToken cancellationToken)
        => _openProjectUseCase.ExecuteAsync(packagePath, cancellationToken);

    /// <summary>
    /// 项目创建用例调用 seam（internal virtual，测试用；WP-30C-REVIEW-FIX-01）：
    /// 与 <see cref="OpenPackageCoreAsync"/> 同模式——生产路径唯一，测试用子类覆写以
    /// 注入在途门控、调用计数与失败注入，验证"连续点击只执行一次创建"。
    /// </summary>
    internal virtual Task<CreateProjectResult> CreateProjectPackageCoreAsync(
        string parentDirectory, string projectName, CancellationToken cancellationToken)
        => _createProjectUseCase.ExecuteAsync(parentDirectory, projectName, projectName, cancellationToken);
}
