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
}
