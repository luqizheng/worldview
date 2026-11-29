using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using WorldView.Application.Abstractions;
using WorldView.Application.Sessions;
using WorldView.Application.UseCases;
using WorldView.Desktop.Tests.Testing;
using WorldView.Desktop.ViewModels;
using Xunit;

namespace WorldView.Desktop.Tests.ViewModels;

/// <summary>
/// WP-30C-UI-TABS-01：打开项目 Loading 状态机与防重复入口守卫契约。
/// 验收矩阵（补充规格）：连续点击 10 次只执行一次有效打开（绝不重复创建
/// ProjectSession）；Loading 期间所有打开/浏览/创建入口禁用、指示可见；成功进入
/// 项目界面并恢复正常交互；失败后 Loading 退出、错误可见、可立即重试；窗口关闭
/// 取消在途打开且不产生半初始化会话。门控经 <see cref="GatedOpenProjectUseCase"/>
/// 子类覆写把打开固定在途（生产用例调用 seam，internal virtual）。
/// </summary>
public class StartViewModelLoadingTests
{
    /// <summary>
    /// 测试用 StartViewModel：覆写唯一用例调用 seam（构造器传 null 用例），
    /// 提供门控 + 调用计数 + 可配置成功/失败，替代完整 OpenProjectUseCase 组装。
    /// </summary>
    private sealed class GatedStartViewModel : StartViewModel
    {
        private readonly TaskCompletionSource _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public int OpenCount { get; private set; }

        public Exception? OpenFailure { get; set; }

        public void Release() => _gate.TrySetResult();

        public GatedStartViewModel() : base(null!, null!, new EmptyRecentProjectsStore())
        {
        }

        internal override async Task<OpenProjectResult> OpenPackageCoreAsync(string packagePath, CancellationToken cancellationToken)
        {
            OpenCount++;
            await _gate.Task.WaitAsync(cancellationToken);
            if (OpenFailure is { } failure)
            {
                throw failure;
            }

            return OpenProjectResult.Succeeded(TestSessions.CreateReadySession());
        }
    }

    /// <summary>空最近项目存储替身（本文件各测试 VM 共用）。</summary>
    private sealed class EmptyRecentProjectsStore : IRecentProjectsStore
    {
        public Task<IReadOnlyList<RecentProjectEntry>> LoadAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<RecentProjectEntry>>(Array.Empty<RecentProjectEntry>());

        public Task RecordOpenedAsync(
            string packagePath,
            DateTimeOffset openedAtUtc,
            CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    [Fact]
    public async Task TenClicksWhileOpening_OnlyOneEffectiveOpen_SessionCreatedOnce()
    {
        var vm = new GatedStartViewModel();
        var opened = 0;
        vm.ProjectOpened += _ => opened++;

        // 真实用户流：先选择包路径，再点击"打开项目"。
        vm.SelectedPackagePath = @"C:\pkg\demo.wvproject";

        // 第 1 次点击：立即进入 Loading 并固定在途。
        var first = vm.OpenProjectPackageAsync(@"C:\pkg\demo.wvproject");
        Assert.True(vm.IsOpeningProject, "点击后必须立即进入 Loading（首个 await 之前置位）。");
        Assert.Equal(OpenLoadingState.OpeningProject, vm.OpenLoadingState);
        Assert.False(vm.CanOpenProject);
        Assert.False(vm.CanOpenRecent);
        Assert.False(vm.CanCreateProject);
        Assert.False(vm.CanBrowsePaths, "Loading 期间浏览/选择入口必须一并禁用。");

        // 第 2–10 次点击：全部被入口守卫拒绝（不进入用例，不重复创建会话）。
        var retries = Enumerable.Range(0, 9)
            .Select(_ => vm.OpenProjectPackageAsync(@"C:\pkg\demo.wvproject"))
            .ToArray();
        Assert.Equal(1, vm.OpenCount);

        vm.Release();
        await first;
        await Task.WhenAll(retries);

        // 只执行一次有效打开；Loading 退出、入口恢复；会话就绪事件恰好一次。
        Assert.Equal(1, vm.OpenCount);
        Assert.Equal(1, opened);
        Assert.False(vm.IsOpeningProject);
        Assert.Equal(OpenLoadingState.Idle, vm.OpenLoadingState);
        Assert.True(vm.CanOpenProject);
        Assert.True(vm.CanBrowsePaths);
    }

    [Fact]
    public async Task OpenFailure_ExitsLoading_ShowsError_AllowsImmediateRetry()
    {
        var vm = new GatedStartViewModel
        {
            OpenFailure = new IOException("注入：项目包打开失败。"),
        };
        var opened = 0;
        vm.ProjectOpened += _ => opened++;

        // 本测试不走门控（直接同步完成两次打开）。
        vm.Release();
        vm.SelectedPackagePath = @"C:\pkg\demo.wvproject";
        await vm.OpenProjectPackageAsync(vm.SelectedPackagePath);

        // 失败路径：Failed 态（仅呈现意义）、错误可见、全部入口恢复、可立即重试。
        Assert.Equal(OpenLoadingState.Failed, vm.OpenLoadingState);
        Assert.False(vm.IsOpeningProject);
        Assert.True(vm.CanOpenProject);
        Assert.True(vm.CanBrowsePaths);
        Assert.Contains("打开项目失败", vm.StatusText, StringComparison.Ordinal);
        Assert.Equal(0, opened);

        // 立即重试成功（无任何卡死状态）。
        vm.OpenFailure = null;
        vm.Release();
        await vm.OpenProjectPackageAsync(vm.SelectedPackagePath);

        Assert.Equal(OpenLoadingState.Idle, vm.OpenLoadingState);
        Assert.Equal(1, opened);
        Assert.Equal(2, vm.OpenCount);
    }

    [Fact]
    public async Task CancelPendingOpenWhileInFlight_ExitsLoading_NoSessionEvent()
    {
        var vm = new GatedStartViewModel();
        var opened = 0;
        vm.ProjectOpened += _ => opened++;

        var opening = vm.OpenProjectPackageAsync(@"C:\pkg\demo.wvproject");
        Assert.True(vm.IsOpeningProject);

        // 窗口关闭通道取消：Loading 正确退出，无 ProjectOpened（无半初始化会话外泄）。
        vm.CancelPendingOpenProject();
        await opening;

        Assert.False(vm.IsOpeningProject);
        Assert.Equal(OpenLoadingState.Idle, vm.OpenLoadingState);
        Assert.Contains("取消", vm.StatusText, StringComparison.Ordinal);
        Assert.Equal(0, opened);
    }

    [Fact]
    public void CancelPendingOpenWithoutInFlightOpen_IsNoOp()
    {
        var vm = new GatedStartViewModel();

        vm.CancelPendingOpenProject();

        Assert.Equal(OpenLoadingState.Idle, vm.OpenLoadingState);
        Assert.False(vm.IsOpeningProject);
    }

    [Fact]
    public async Task UseCaseReportsCancelledOutcome_ExitsToIdle_WithoutFailure()
    {
        // 用例自身把取消归一化为 Cancelled 结果（而非异常）时的路径：回到空闲态。
        var vm = new CancellingStartViewModel();
        var opened = 0;
        vm.ProjectOpened += _ => opened++;

        await vm.OpenProjectPackageAsync(@"C:\pkg\demo.wvproject");

        Assert.Equal(OpenLoadingState.Idle, vm.OpenLoadingState);
        Assert.False(vm.IsOpeningProject);
        Assert.Contains("取消", vm.StatusText, StringComparison.Ordinal);
        Assert.Equal(0, opened);
    }

    /// <summary>模拟用例返回 Cancelled 结果（OpenProjectOutcome.Cancelled 契约分支）。</summary>
    private sealed class CancellingStartViewModel : StartViewModel
    {
        public CancellingStartViewModel() : base(null!, null!, new EmptyRecentProjectsStore())
        {
        }

        internal override Task<OpenProjectResult> OpenPackageCoreAsync(string packagePath, CancellationToken cancellationToken)
            => Task.FromResult(OpenProjectResult.Gate(OpenProjectOutcome.Cancelled, "打开已取消。"));
    }

    /// <summary>
    /// 创建+打开双 seam 门控替身（WP-30C-REVIEW-FIX-01）：创建与打开阶段各自门控、
    /// 调用计数、可注入结果/失败；并捕获打开 seam 进入时刻的 Loading 状态——
    /// 验证"创建→打开全程互斥不释放、无缝衔接，绝不经公开入口守卫"。
    /// </summary>
    private sealed class GatedCreateStartViewModel : StartViewModel
    {
        private readonly TaskCompletionSource _createGate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _openGate = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public int CreateCount { get; private set; }

        public int OpenCount { get; private set; }

        /// <summary>注入创建结果（null = 默认成功）；失败注入用 <see cref="CreateProjectResult.Failed"/>。</summary>
        public CreateProjectResult? CreateResult { get; set; }

        /// <summary>注入创建 seam 异常（优先于 <see cref="CreateResult"/>）。</summary>
        public Exception? CreateFailure { get; set; }

        /// <summary>打开 seam 进入时刻的 Loading 状态（互斥全程持有的确定性观察点）。</summary>
        public OpenLoadingState? OpenStateAtSeamEntry { get; private set; }

        public void ReleaseCreate() => _createGate.TrySetResult();

        public void ReleaseOpen() => _openGate.TrySetResult();

        public GatedCreateStartViewModel() : base(null!, null!, new EmptyRecentProjectsStore())
        {
        }

        internal override async Task<CreateProjectResult> CreateProjectPackageCoreAsync(
            string parentDirectory, string projectName, CancellationToken cancellationToken)
        {
            CreateCount++;
            await _createGate.Task.WaitAsync(cancellationToken);
            if (CreateFailure is { } failure)
            {
                throw failure;
            }

            return CreateResult ?? CreateProjectResult.Succeeded(@"C:\pkg\created.wvproject", identity: null);
        }

        internal override async Task<OpenProjectResult> OpenPackageCoreAsync(string packagePath, CancellationToken cancellationToken)
        {
            OpenCount++;
            OpenStateAtSeamEntry = OpenLoadingState;
            await _openGate.Task.WaitAsync(cancellationToken);
            return OpenProjectResult.Succeeded(TestSessions.CreateReadySession());
        }
    }

    // ---------------------------------------------------------------------
    // WP-30C-REVIEW-FIX-01：项目创建纳入统一在途操作（测试 A–E）。
    // ---------------------------------------------------------------------

    /// <summary>
    /// 测试 A：创建过程中连续点击——第一次点击立即进入创建在途状态；连续再点击创建
    /// 全部被统一守卫拒绝（创建用例只进入一次）；创建期间打开已有项目、打开最近项目
    /// 均被拒绝；释放门控后成功完成，最终只产生一个有效项目打开事件。
    /// </summary>
    [Fact]
    public async Task RepeatedCreateClicksWhileCreating_OnlyOneCreate_OthersRejected_UntilComplete()
    {
        var vm = new GatedCreateStartViewModel();
        vm.ReleaseOpen(); // 创建成功后的自动打开直接完成（本测试关注创建阶段的统一互斥）
        var opened = 0;
        vm.ProjectOpened += _ => opened++;

        vm.CreateParentDirectory = @"C:\worlds";
        vm.SelectedPackagePath = @"C:\pkg\demo.wvproject";

        // 第 1 次点击：立即进入创建在途状态（首个 await 之前置位），且与打开阶段可区分。
        var first = vm.CreateProjectCommand.ExecuteAsync(null);
        Assert.True(vm.IsCreatingProject);
        Assert.Equal(OpenLoadingState.CreatingProject, vm.OpenLoadingState);
        Assert.False(vm.IsOpeningProject, "创建阶段不是打开阶段（UI 需准确反映当前操作）。");
        Assert.True(vm.IsInFlightOperation);
        Assert.False(vm.CanCreateProject);
        Assert.False(vm.CanOpenProject, "创建期间打开已有项目入口必须禁用。");
        Assert.False(vm.CanOpenRecent, "创建期间打开最近项目入口必须禁用。");
        Assert.False(vm.CanBrowsePaths, "创建期间浏览/选择路径入口必须禁用。");

        // 连续再次点击创建：创建命令刻意为普通 AsyncRelayCommand（不带 CancellationToken，
        // 避免"取消在途并重启"语义绕过统一守卫）——重入回调到达统一在途守卫被拒绝，
        // 立即完成，创建用例只进入一次。
        await vm.CreateProjectCommand.ExecuteAsync(null);
        await vm.CreateProjectCommand.ExecuteAsync(null);
        Assert.Equal(1, vm.CreateCount);

        // 创建期间打开已有项目：统一守卫拒绝（不进入打开用例）。
        await vm.OpenProjectPackageAsync(@"C:\pkg\other.wvproject");
        Assert.Equal(0, vm.OpenCount);
        Assert.Contains("请等待当前操作完成", vm.StatusText, StringComparison.Ordinal);

        // 创建期间打开最近项目：同一守卫拒绝。
        await vm.OpenRecentCommand.ExecuteAsync(new RecentProjectEntry
        {
            PackagePath = @"C:\pkg\recent.wvproject",
            LastOpenedAtUtc = DateTimeOffset.UtcNow,
        });
        Assert.Equal(0, vm.OpenCount);

        // 释放创建门控：创建成功 → 无缝进入打开 → 完成；只产生一个项目打开事件。
        vm.ReleaseCreate();
        await first;

        Assert.Equal(1, vm.CreateCount);
        Assert.Equal(1, vm.OpenCount);
        Assert.Equal(1, opened);
        Assert.Equal(OpenLoadingState.Idle, vm.OpenLoadingState);
        Assert.False(vm.IsCreatingProject);
        Assert.True(vm.CanCreateProject, "完成后入口必须恢复可用。");
        Assert.True(vm.CanBrowsePaths);
    }

    /// <summary>
    /// 测试 B：创建过程中尝试打开其他项目——打开入口被统一守卫拒绝（不产生第二个
    /// 打开流程）；创建操作不受影响，正常完成。
    /// </summary>
    [Fact]
    public async Task OpenOtherProjectWhileCreating_Rejected_CreateStillCompletes()
    {
        var vm = new GatedCreateStartViewModel();
        vm.ReleaseOpen();
        var opened = 0;
        vm.ProjectOpened += _ => opened++;
        vm.CreateParentDirectory = @"C:\worlds";

        var creating = vm.CreateProjectCommand.ExecuteAsync(null);
        Assert.True(vm.IsCreatingProject);

        // 创建在途期间调用打开已有项目入口：被统一守卫拒绝，不进入打开用例。
        await vm.OpenProjectPackageAsync(@"C:\pkg\existing.wvproject");
        Assert.Equal(0, vm.OpenCount);
        Assert.Contains("请等待当前操作完成", vm.StatusText, StringComparison.Ordinal);

        // 创建操作不受影响：正常完成（创建 → 自动打开 → 一次 ProjectOpened）。
        vm.ReleaseCreate();
        await creating;

        Assert.Equal(1, vm.CreateCount);
        Assert.Equal(1, vm.OpenCount);
        Assert.Equal(1, opened);
        Assert.Equal(OpenLoadingState.Idle, vm.OpenLoadingState);
        Assert.False(vm.IsCreatingProject);
    }

    /// <summary>
    /// 测试 C：创建成功后进入打开阶段——自动衔接不被统一在途守卫错误拒绝（打开用例
    /// 恰好进入一次）；打开 seam 进入时刻状态已是 OpeningProject（互斥全程持有、
    /// 从未提前释放）；最终只产生一次 ProjectOpened 事件。
    /// </summary>
    [Fact]
    public async Task CreateSuccess_FlowsIntoOpenPhase_MutexHeldThroughout_SingleProjectOpened()
    {
        var vm = new GatedCreateStartViewModel();
        var opened = 0;
        vm.ProjectOpened += _ => opened++;
        vm.CreateParentDirectory = @"C:\worlds";

        var creating = vm.CreateProjectCommand.ExecuteAsync(null);
        Assert.True(vm.IsCreatingProject);
        Assert.Equal(OpenLoadingState.CreatingProject, vm.OpenLoadingState);

        // 创建成功（释放创建门控）→ 自动衔接打开（释放打开门控）→ 全部完成。
        vm.ReleaseCreate();
        vm.ReleaseOpen();
        await creating;

        // 若自动打开被自身的在途状态拒绝，OpenCount 将为 0、无 ProjectOpened；
        // OpenStateAtSeamEntry 证明进入打开用例时互斥权仍在手（已切到 OpeningProject，
        // 从未回落 Idle），即"创建→打开期间互斥状态没有提前释放"。
        Assert.Equal(OpenLoadingState.OpeningProject, vm.OpenStateAtSeamEntry);
        Assert.Equal(1, vm.CreateCount);
        Assert.Equal(1, vm.OpenCount);
        Assert.Equal(1, opened);
        Assert.Equal(OpenLoadingState.Idle, vm.OpenLoadingState);
        Assert.False(vm.IsCreatingProject);
        Assert.False(vm.IsOpeningProject);
    }

    /// <summary>
    /// 测试 D：创建失败后可重试——失败注入后在途状态正确退出（Failed 仅呈现意义、
    /// 不禁用任何入口）、错误信息可见、不触发自动打开；立即重试可成功。
    /// </summary>
    [Fact]
    public async Task CreateFailure_ExitsInFlight_ShowsError_AllEntriesRestored_RetrySucceeds()
    {
        var vm = new GatedCreateStartViewModel
        {
            CreateResult = CreateProjectResult.Failed(
                CreateProjectOutcome.DestinationExists, "注入：目标路径已存在。"),
        };
        vm.ReleaseCreate(); // 失败立即返回（本测试不经创建门控挂起）
        var opened = 0;
        vm.ProjectOpened += _ => opened++;
        vm.CreateParentDirectory = @"C:\worlds";
        vm.SelectedPackagePath = @"C:\pkg\demo.wvproject";

        await vm.CreateProjectCommand.ExecuteAsync(null);

        // 失败路径：在途状态正确退出，错误可见，全部入口恢复（可立即重试）。
        Assert.Equal(OpenLoadingState.Failed, vm.OpenLoadingState);
        Assert.False(vm.IsCreatingProject);
        Assert.False(vm.IsInFlightOperation);
        Assert.True(vm.CanCreateProject, "失败后必须允许立即重试。");
        Assert.True(vm.CanOpenProject);
        Assert.True(vm.CanBrowsePaths);
        Assert.Contains("目标路径已存在", vm.StatusText, StringComparison.Ordinal);
        Assert.Equal(0, vm.OpenCount); // 创建失败不得触发自动打开
        Assert.Equal(0, opened);

        // 立即重试：创建成功并自动打开（一次 ProjectOpened）。
        vm.CreateResult = null;
        vm.ReleaseOpen();
        await vm.CreateProjectCommand.ExecuteAsync(null);

        Assert.Equal(OpenLoadingState.Idle, vm.OpenLoadingState);
        Assert.Equal(2, vm.CreateCount);
        Assert.Equal(1, vm.OpenCount);
        Assert.Equal(1, opened);
    }

    /// <summary>
    /// 测试 E：取消创建——窗口关闭取消通道（CancelPendingOpenProject，与打开共用）
    /// 在创建挂起期间取消；在途状态正确退出（取消不是失败 → Idle）、错误可见、
    /// 无 ProjectOpened、无遗留在途；事后释放门控不得复活任何流程。
    /// </summary>
    [Fact]
    public async Task CancelWhileCreating_ExitsInFlight_NoProjectOpened_NoStuckState()
    {
        var vm = new GatedCreateStartViewModel();
        var opened = 0;
        vm.ProjectOpened += _ => opened++;
        vm.CreateParentDirectory = @"C:\worlds";

        var creating = vm.CreateProjectCommand.ExecuteAsync(null);
        Assert.True(vm.IsCreatingProject);
        Assert.Equal(OpenLoadingState.CreatingProject, vm.OpenLoadingState);

        // 窗口关闭取消通道取消在途创建（确定性门控：seam 的 WaitAsync 立即抛出取消）。
        vm.CancelPendingOpenProject();
        await creating;

        // 状态正确退出（取消 → Idle 可重试），无项目打开事件，无遗留在途状态。
        Assert.Equal(OpenLoadingState.Idle, vm.OpenLoadingState);
        Assert.False(vm.IsCreatingProject);
        Assert.False(vm.IsInFlightOperation);
        Assert.True(vm.CanCreateProject);
        Assert.True(vm.CanBrowsePaths);
        Assert.Contains("取消", vm.StatusText, StringComparison.Ordinal);
        Assert.Equal(0, opened);
        Assert.Equal(0, vm.OpenCount); // 取消创建不得触发自动打开

        // 事后释放门控不得复活任何流程（无遗留副作用）。
        vm.ReleaseCreate();
        vm.ReleaseOpen();
        Assert.Equal(1, vm.CreateCount);
        Assert.Equal(0, vm.OpenCount);
        Assert.Equal(OpenLoadingState.Idle, vm.OpenLoadingState);
    }
}
