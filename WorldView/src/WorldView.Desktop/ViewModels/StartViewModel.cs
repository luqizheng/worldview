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

    /// <summary>打开项目按钮可用性：已选择包路径且当前没有在途打开。</summary>
    public bool CanOpenProject
        => !IsOpeningProject && !string.IsNullOrWhiteSpace(SelectedPackagePath);

    /// <summary>打开所选最近项目按钮可用性：已选中条目且当前没有在途打开。</summary>
    public bool CanOpenRecent => !IsOpeningProject && SelectedRecentItem is not null;

    /// <summary>创建项目按钮可用性：已选择保存位置且当前没有在途打开。</summary>
    public bool CanCreateProject
        => !IsOpeningProject && !string.IsNullOrWhiteSpace(CreateParentDirectory);

    /// <summary>浏览/选择路径按钮可用性（加载期间禁止改变输入）。</summary>
    public bool CanBrowsePaths => !IsOpeningProject;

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

    /// <summary>创建项目包（目标父目录由窗口层选择）。创建成功后走同一打开编排。</summary>
    [RelayCommand]
    private Task CreateProjectAsync(CancellationToken cancellationToken)
    {
        // 入口守卫：加载期间拒绝创建（创建成功会立即走打开编排，必须同样串行化）。
        if (OpenLoadingState is OpenLoadingState.OpeningProject)
        {
            StatusText = "正在打开项目，请等待当前打开完成。";
            return Task.CompletedTask;
        }

        if (string.IsNullOrWhiteSpace(CreateParentDirectory))
        {
            StatusText = "请先选择保存位置。";
            return Task.CompletedTask;
        }

        return CreateProjectCoreAsync(CreateParentDirectory, NewProjectName.Trim(), cancellationToken);
    }

    private async Task CreateProjectCoreAsync(string parentDirectory, string projectName, CancellationToken cancellationToken)
    {
        StatusText = "正在创建项目包…";
        var result = await _createProjectUseCase.ExecuteAsync(
            parentDirectory, projectName, projectName, cancellationToken)
            .ConfigureAwait(true);

        switch (result.Outcome)
        {
            case CreateProjectOutcome.Succeeded:
                StatusText = $"项目包已创建：{result.PackageRootPath}";
                await OpenProjectPackageAsync(result.PackageRootPath!, cancellationToken).ConfigureAwait(true);
                break;
            case CreateProjectOutcome.CoreDomainProjectCreationUnavailable:
                StatusText = "已停止在 bootstrap 边界（依赖门槛）：Core Domain 项目创建服务尚未实现，"
                    + "未生成任何包文件，详见 AF-02 实施报告。";
                break;
            case CreateProjectOutcome.DestinationExists:
                StatusText = result.Diagnostic ?? "目标路径已存在。";
                break;
            default:
                StatusText = result.Diagnostic ?? "创建失败。";
                break;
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
    /// 打开项目包的唯一编排入口（命令与"创建后立即打开"共用；WP-30C-UI-TABS-01）：
    /// 入口守卫拒绝在途打开期间的任何新请求（含同一项目与不同项目——单一在途打开策略），
    /// 成功/取消/异常分别收尾，绝不把状态机留在 Loading。
    /// </summary>
    public async Task OpenProjectPackageAsync(string packagePath, CancellationToken cancellationToken = default)
    {
        // 权威入口守卫（非仅按钮禁用）：Loading 期间的新点击直接拒绝，不进入用例。
        if (OpenLoadingState is OpenLoadingState.OpeningProject)
        {
            StatusText = "正在打开项目，请等待当前打开完成。";
            return;
        }

        if (string.IsNullOrWhiteSpace(packagePath))
        {
            StatusText = "请先选择 .wvproject 包目录。";
            return;
        }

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
    /// 取消在途的项目打开（窗口关闭 / 应用退出时由窗口层调用；WP-30C-UI-TABS-01
    /// 生命周期契约"窗口关闭时正确取消仍在进行的加载任务"）。用例按取消契约逆序
    /// 释放已获取资源，不产生半初始化会话；无在途打开时为空操作。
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
}
