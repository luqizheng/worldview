using System;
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
/// WP-30C-UI-TABS-01：打开地图 Loading 状态机与防重复入口守卫契约。
/// 验收矩阵（补充规格）：连续点击 10 次只产生一个会话和一个 Tab；不同地图连点遵循
/// 同一单一在途打开策略；已打开地图直接激活 Tab 且不产生多余 Loading；失败后 Loading
/// 退出、错误可见、可立即重试；取消正确退出 Loading 且无半初始化会话；
/// Loading 期间"正在打开地图……"指示可见、结束后消失。
/// 门控经 <see cref="GatedWorkspaceContextResolver"/> 把打开固定在途（无轮询无延迟）。
/// </summary>
public class ProjectWorkspaceViewModelOpenLoadingTests
{
    private static (ProjectWorkspaceViewModel Vm, ProjectSession Session, FakeMapQueryService MapQuery, GatedWorkspaceContextResolver Resolver) BuildGated()
    {
        var session = TestSessions.CreateReadySession();
        var mapQuery = new FakeMapQueryService();
        var resolver = new GatedWorkspaceContextResolver();
        var vm = new ProjectWorkspaceViewModel(
            session,
            mapQuery: mapQuery,
            contextResolver: resolver,
            createMap: new CreateMapUseCase(session, new FakeMapCreationService(mapQuery)));
        return (vm, session, mapQuery, resolver);
    }

    private static MapSummary AddMap(FakeMapQueryService mapQuery, string name)
    {
        var map = new MapSummary { MapId = Guid.NewGuid(), DisplayName = name };
        mapQuery.Maps.Add(map);
        return map;
    }

    [Fact]
    public async Task TenClicksWhileOpening_OnlyOneSessionAndTab_ThenLoadingExits()
    {
        var (vm, session, mapQuery, resolver) = BuildGated();
        vm.SelectedMap = AddMap(mapQuery, "世界总览");

        // 第 1 次点击：进入 Loading 并固定在途（解析层门控挂起）。
        var first = vm.OpenMapAsync();
        Assert.True(vm.IsOpeningMap, "点击后必须立即进入 Loading（首个 await 之前置位）。");
        Assert.Equal(OpenLoadingState.OpeningMap, vm.OpenLoadingState);
        Assert.False(vm.CanOpenWorkspace, "Loading 期间打开入口必须禁用。");

        // 第 2–10 次点击：全部被入口守卫拒绝（不到达解析层，更不会创建会话）。
        var retries = Enumerable.Range(0, 9)
            .Select(_ => vm.OpenMapAsync())
            .ToArray();
        Assert.Equal(1, resolver.ResolveCount);

        resolver.Release();
        await first;
        await Task.WhenAll(retries);

        // 只产生一个会话（Application 层）和一个 Tab（Presentation 层），Loading 已退出。
        Assert.Single(session.Workspaces);
        Assert.Single(vm.Workspaces);
        Assert.False(vm.IsOpeningMap);
        Assert.Equal(OpenLoadingState.Idle, vm.OpenLoadingState);
        Assert.True(vm.CanOpenWorkspace, "Loading 结束后入口必须恢复可用。");
        Assert.Same(vm.Workspaces.Single(), vm.SelectedWorkspace);
    }

    [Fact]
    public async Task ClickDifferentMapWhileOpening_RejectedBySamePolicy_NoDuplicateSession()
    {
        var (vm, session, mapQuery, resolver) = BuildGated();
        var mapA = AddMap(mapQuery, "地图甲");
        var mapB = AddMap(mapQuery, "地图乙");

        // 打开地图甲在途；期间点击地图乙：同一守卫拒绝，不产生第二个会话。
        vm.SelectedMap = mapA;
        var first = vm.OpenMapAsync();
        vm.SelectedMap = mapB;
        var second = vm.OpenMapAsync();

        Assert.Equal(1, resolver.ResolveCount);
        Assert.Contains("正在打开地图", vm.WorkspaceStatusText, StringComparison.Ordinal);

        resolver.Release();
        await first;
        await second;

        Assert.Single(session.Workspaces);
        Assert.Single(vm.Workspaces);
        Assert.Equal("地图甲", vm.Workspaces.Single().MapName);
    }

    [Fact]
    public async Task ReopenAlreadyOpenMap_FastPathActivatesTab_NoLoading_NoSessionRoundTrip()
    {
        var (vm, session, mapQuery, resolver) = BuildGated();
        var mapA = AddMap(mapQuery, "地图甲");
        var mapB = AddMap(mapQuery, "地图乙");

        vm.SelectedMap = mapA;
        resolver.Release(); // 本测试只关心打开后的复用路径
        await vm.OpenMapAsync();
        vm.SelectedMap = mapB;
        await vm.OpenMapAsync();

        var resolvesAfterInitialOpens = resolver.ResolveCount;
        Assert.Equal(2, resolvesAfterInitialOpens);

        // 再次点击已打开的地图甲：直接激活既有 Tab——无 Loading 状态、无会话往返。
        vm.SelectedMap = mapA;
        await vm.OpenMapAsync();

        Assert.Same(vm.Workspaces.First(w => w.MapName == "地图甲"), vm.SelectedWorkspace);
        Assert.Equal(2, vm.Workspaces.Count); // 不产生重复 Tab
        Assert.Single(session.Workspaces.Where(w => w.MapName == "地图甲")); // 不产生重复会话
        Assert.Equal(resolvesAfterInitialOpens, resolver.ResolveCount); // 未触发会话往返
        Assert.Equal(OpenLoadingState.Idle, vm.OpenLoadingState); // 不产生多余 Loading
    }

    [Fact]
    public async Task OpenFailure_ExitsLoading_ShowsError_NoHalfSession_AllowsRetry()
    {
        var session = TestSessions.CreateReadySession();
        var mapQuery = new FakeMapQueryService();
        var resolver = new FakeWorkspaceContextResolver { Succeed = false };
        var vm = new ProjectWorkspaceViewModel(
            session,
            mapQuery: mapQuery,
            contextResolver: resolver,
            createMap: new CreateMapUseCase(session, new FakeMapCreationService(mapQuery)));

        vm.SelectedMap = AddMap(mapQuery, "问题地图");
        await vm.OpenMapAsync();

        // 失败路径：Loading 退出（Failed 态不禁用任何入口）、错误可见、无任何会话残留。
        Assert.Equal(OpenLoadingState.Failed, vm.OpenLoadingState);
        Assert.False(vm.IsOpeningMap);
        Assert.True(vm.CanOpenWorkspace, "失败后必须允许重新尝试。");
        Assert.Contains("打开地图失败", vm.WorkspaceStatusText, StringComparison.Ordinal);
        Assert.Empty(vm.Workspaces);
        Assert.Empty(session.Workspaces);
        Assert.Null(vm.SelectedWorkspace);

        // 立即重试：解析恢复成功后打开成功。
        resolver.Succeed = true;
        await vm.OpenMapAsync();

        Assert.Single(vm.Workspaces);
        Assert.Single(session.Workspaces);
        Assert.Equal(OpenLoadingState.Idle, vm.OpenLoadingState);
        Assert.True(vm.IsOpeningMap is false && vm.CanOpenWorkspace);
    }

    [Fact]
    public async Task CancelWhileOpening_ExitsLoading_NoWorkspaceCreated()
    {
        var (vm, session, mapQuery, resolver) = BuildGated();
        vm.SelectedMap = AddMap(mapQuery, "取消地图");

        using var cts = new CancellationTokenSource();
        var opening = vm.OpenMapAsync(cts.Token);
        Assert.True(vm.IsOpeningMap);

        // 在途取消：Loading 必须退出，且不得产生任何工作区（无半初始化会话）。
        cts.Cancel();
        await opening;

        Assert.False(vm.IsOpeningMap);
        Assert.Equal(OpenLoadingState.Idle, vm.OpenLoadingState);
        Assert.True(vm.CanOpenWorkspace);
        Assert.Contains("取消", vm.WorkspaceStatusText, StringComparison.Ordinal);
        Assert.Empty(vm.Workspaces);
        Assert.Empty(session.Workspaces);
    }

    [Fact]
    public async Task ReopenSameMapWhileCloseFailed_FastPathSkips_SessionRejectionIsAuthoritative()
    {
        // B4.9 复现：工作区关闭失败 → 保留在会话与 UI 集合（CloseFailed）。
        // 再次点击同一地图：快速路径不得命中非 Ready 工作区，会话层"拒绝重复打开"
        // 的权威语义必须如实浮出（Failed 态 + 诊断 + 可重试），绝不被呈现层吞掉。
        var (vm, session, mapQuery, resolver) = BuildGated();
        resolver.Release();
        vm.SelectedMap = AddMap(mapQuery, "故障地图");
        await vm.OpenMapAsync();
        var workspace = vm.Workspaces.Single();
        workspace.DisposeFailureHookForTests = () => throw new IOException("注入：工作区释放失败。");

        Assert.False(await session.CloseWorkspaceAsync(workspace.WorkspaceId));
        Assert.Equal(MapWorkspaceState.CloseFailed, workspace.LifecycleState);
        Assert.Single(vm.Workspaces); // B4.9：失败保留集合项，可重试

        // 再次点击同一地图。
        vm.SelectedMap = mapQuery.Maps.Single(m => m.MapId == workspace.Context.MapId);
        await vm.OpenMapAsync();

        // 会话层拒绝如实呈现；Loading 退出；不产生第二个 Tab/会话；入口可重试。
        Assert.Equal(OpenLoadingState.Failed, vm.OpenLoadingState);
        Assert.False(vm.IsOpeningMap);
        Assert.True(vm.CanOpenWorkspace);
        Assert.Contains("正在关闭或等待重试", vm.WorkspaceStatusText, StringComparison.Ordinal);
        Assert.Single(vm.Workspaces);
        Assert.Single(session.Workspaces);
        Assert.Equal(1, resolver.ResolveCount); // 会话级早期拒绝：不触发第二次解析
    }

    /// <summary>
    /// WP-30C-REVIEW-FIX-01 测试 F：地图 A 打开在途时，经同一 OpenMapAsync(MapSummary)
    /// 重载请求地图 B——请求必须在修改 SelectedMap 之前被拒绝：选择状态保持 A、
    /// 不触发第二次 Context 解析、不产生第二个会话/Tab；A 正常完成后选中状态与
    /// 实际活动工作区一致。另验证空地图参数保持原有空操作语义。
    /// </summary>
    [Fact]
    public async Task OpenSecondMapViaSummaryOverloadWhileOpening_RejectedBeforeSelectionChange()
    {
        var (vm, session, mapQuery, resolver) = BuildGated();
        var mapA = AddMap(mapQuery, "地图甲");
        var mapB = AddMap(mapQuery, "地图乙");

        // 空地图参数：保持原有空操作语义（不触碰选择状态、不进入 Loading）。
        await vm.OpenMapAsync(null!);
        Assert.Null(vm.SelectedMap);
        Assert.Equal(OpenLoadingState.Idle, vm.OpenLoadingState);

        // 通过 MapSummary 重载启动 A 的打开，并固定在途（解析层门控挂起）。
        var first = vm.OpenMapAsync(mapA);
        Assert.True(vm.IsOpeningMap);
        Assert.Same(mapA, vm.SelectedMap);
        Assert.Equal(1, resolver.ResolveCount);

        // A 尚未完成时，经同一重载请求 B：准入判断先于选择状态修改——B 被拒绝，
        // SelectedMap 保持指向实际在途的 A。
        await vm.OpenMapAsync(mapB);

        Assert.Same(mapA, vm.SelectedMap); // 选择状态未被 B 改写
        Assert.Contains("请等待当前打开完成", vm.WorkspaceStatusText, StringComparison.Ordinal);
        Assert.Equal(1, resolver.ResolveCount); // 不触发第二次 Context 解析
        Assert.Equal(OpenLoadingState.OpeningMap, vm.OpenLoadingState); // A 仍在途

        // 释放 A 的门控：A 正常打开完成；只有 A 的会话与 Tab，选中与实际活动一致。
        resolver.Release();
        await first;

        Assert.Single(session.Workspaces); // Session 中只有地图 A
        Assert.Single(vm.Workspaces); // Workspace/Tab 中只有地图 A
        Assert.Equal("地图甲", vm.Workspaces.Single().MapName);
        Assert.Same(vm.Workspaces.Single(), vm.SelectedWorkspace); // 选中 = 实际活动工作区
        Assert.Same(mapA, vm.SelectedMap); // 选中 = 实际打开的地图
        Assert.Equal(1, resolver.ResolveCount);
        Assert.Equal(OpenLoadingState.Idle, vm.OpenLoadingState);
        Assert.False(vm.IsOpeningMap);
    }
}
