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
/// WP-30C-UI-LAYOUT-02：项目功能页签与应用导航折叠状态（桌面 Presentation 状态，
/// 不进 Core Domain），以及「打开地图成功 → 聚焦 Map Editor 页」的统一收尾契约。
/// Project Content 双击打开与工具栏打开共用 <see cref="ProjectWorkspaceViewModel
/// .OpenMapAsync(MapSummary, CancellationToken)"/> 唯一编排——Loading 守卫、快速
/// 激活、会话去重语义在既有打开测试中覆盖，这里验证页签切换与双击入口复用。
/// </summary>
public class ProjectWorkspaceViewModelProjectTabsTests
{
    private static ProjectWorkspaceViewModel CreateVm(
        FakeMapQueryService? mapQuery = null,
        IWorkspaceContextResolver? resolver = null)
    {
        var session = TestSessions.CreateReadySession();
        var query = mapQuery ?? new FakeMapQueryService();
        return new ProjectWorkspaceViewModel(
            session,
            mapQuery: query,
            contextResolver: resolver ?? new StubContextResolver(),
            createMap: new CreateMapUseCase(session, new FakeMapCreationService(query)));
    }

    private static MapSummary AddMap(FakeMapQueryService mapQuery, string name)
    {
        var map = new MapSummary { MapId = Guid.NewGuid(), DisplayName = name };
        mapQuery.Maps.Add(map);
        return map;
    }

    [Fact]
    public void Defaults_EditorTabActive_OtherPagesInactive_AppNavCollapsed()
    {
        var vm = CreateVm();

        Assert.Equal((int)ProjectWorkspaceTab.MapEditor, vm.SelectedProjectTabIndex);
        Assert.True(vm.IsMapEditorActive);
        Assert.False(vm.IsOverviewActive);
        Assert.False(vm.IsProjectContentActive);
        Assert.False(vm.IsTasksActive);
        Assert.False(vm.IsRisksActive);
        Assert.False(vm.IsSettingsActive);
        Assert.False(vm.IsAppNavExpanded, "应用导航默认折叠（不挤压地图画布）");
    }

    [Fact]
    public void SelectedProjectTab_ExactlyOnePageActive_AtAnyIndex()
    {
        var vm = CreateVm();

        for (var i = 0; i < vm.ProjectTabs.Count; i++)
        {
            vm.SelectedProjectTabIndex = i;
            var active = new[]
            {
                vm.IsOverviewActive, vm.IsProjectContentActive, vm.IsMapEditorActive,
                vm.IsTasksActive, vm.IsRisksActive, vm.IsSettingsActive,
            };
            Assert.Equal(1, active.Count(a => a));
            Assert.Equal(i, vm.SelectedProjectTabIndex);
        }
    }

    [Fact]
    public void AppNavExpanded_Toggles()
    {
        var vm = CreateVm();
        vm.IsAppNavExpanded = true;
        Assert.True(vm.IsAppNavExpanded);
        vm.IsAppNavExpanded = false;
        Assert.False(vm.IsAppNavExpanded);
    }

    [Fact]
    public async Task OpenMapAsync_Overload_Success_OpensWorkspaceAndSwitchesToEditorTab()
    {
        var mapQuery = new FakeMapQueryService();
        var vm = CreateVm(mapQuery);
        var map = AddMap(mapQuery, "双击打开验收");
        vm.SelectedProjectTabIndex = (int)ProjectWorkspaceTab.ProjectContent;

        // 双击入口：显式目标地图（无需预先 SelectedMap）。
        await vm.OpenMapAsync(map, CancellationToken.None);

        Assert.Equal(1, vm.Workspaces.Count);
        Assert.Same(map, vm.SelectedMap);
        Assert.Equal((int)ProjectWorkspaceTab.MapEditor, vm.SelectedProjectTabIndex);
        Assert.True(vm.IsMapEditorActive);
        Assert.Same(vm.Workspaces[0], vm.SelectedWorkspace);
    }

    [Fact]
    public async Task OpenMapAsync_Overload_FastPathReuse_SwitchesTabWithoutNewSession()
    {
        var mapQuery = new FakeMapQueryService();
        var resolver = new StubContextResolver();
        var vm = CreateVm(mapQuery, resolver);
        var map = AddMap(mapQuery, "复用验收");

        await vm.OpenMapAsync(map, CancellationToken.None);
        Assert.Equal(1, resolver.ResolveCount);

        // 离开编辑器页后再打开同一地图：快速激活复用既有会话（无第二次会话往返），
        // 同时把活动页拉回 Map Editor。
        vm.SelectedProjectTabIndex = (int)ProjectWorkspaceTab.Overview;
        await vm.OpenMapAsync(map, CancellationToken.None);

        Assert.Equal(1, resolver.ResolveCount);
        Assert.Equal(1, vm.Workspaces.Count);
        Assert.Equal((int)ProjectWorkspaceTab.MapEditor, vm.SelectedProjectTabIndex);
    }

    [Fact]
    public async Task OpenMapAsync_Overload_NullTarget_IsNoOp()
    {
        var vm = CreateVm();
        await vm.OpenMapAsync(null!, CancellationToken.None);
        Assert.Empty(vm.Workspaces);
        Assert.Equal((int)ProjectWorkspaceTab.MapEditor, vm.SelectedProjectTabIndex);
    }

    /// <summary>
    /// 双击入口与命令入口共享权威 Loading 守卫（验收项：加载期间不会重复触发打开）：
    /// 在途打开期间第二次 OpenMapAsync(map) 直接被入口守卫拒绝——不进入用例、
    /// 不产生第二个会话；放行后仅一个工作区，活动页聚焦编辑器。
    /// </summary>
    [Fact]
    public async Task OpenMapAsync_Overload_DuringInFlightOpen_IsRejectedByAuthoritativeGuard()
    {
        var session = TestSessions.CreateReadySession();
        var mapQuery = new FakeMapQueryService();
        var resolver = new GatedWorkspaceContextResolver();
        var vm = new ProjectWorkspaceViewModel(
            session,
            mapQuery: mapQuery,
            contextResolver: resolver,
            createMap: new CreateMapUseCase(session, new FakeMapCreationService(mapQuery)));

        var mapA = AddMap(mapQuery, "地图甲");
        var mapB = AddMap(mapQuery, "地图乙");

        // 第 1 次打开：进入 Loading 并固定在途（解析层门控挂起；同步前缀先置位状态）。
        var first = vm.OpenMapAsync(mapA, CancellationToken.None);
        Assert.True(vm.IsOpeningMap);
        Assert.Equal(1, resolver.ResolveCount);

        // 第 2 次（不同地图）：立即被权威入口守卫拒绝，不等待门控、不进入用例。
        await vm.OpenMapAsync(mapB, CancellationToken.None);
        Assert.Contains("正在打开地图", vm.WorkspaceStatusText, StringComparison.Ordinal);

        resolver.Release();
        await first;
        Assert.Equal(1, resolver.ResolveCount);
        Assert.Single(vm.Workspaces);
        Assert.False(vm.IsOpeningMap);
        Assert.Equal(mapA.MapId, vm.SelectedWorkspace!.Context.MapId);
        Assert.Equal((int)ProjectWorkspaceTab.MapEditor, vm.SelectedProjectTabIndex);
    }
}
