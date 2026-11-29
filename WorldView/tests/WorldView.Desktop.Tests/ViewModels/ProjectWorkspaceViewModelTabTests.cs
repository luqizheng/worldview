using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using WorldView.Application.Abstractions;
using WorldView.Application.Sessions;
using WorldView.Application.UseCases;
using WorldView.Desktop.Rendering;
using WorldView.Desktop.Tests.Testing;
using WorldView.Desktop.ViewModels;
using Xunit;

namespace WorldView.Desktop.Tests.ViewModels;

/// <summary>
/// WP-30C-UI-TABS-01：地图编辑会话 Tab 工作区的 ViewModel 交互契约。
/// 覆盖 Tab 打开/激活/复用、会话切换状态隔离（相机/选择）、关闭邻位激活、
/// 空工作区状态与"只关会话不动项目/地图数据"。生命周期编排沿用 C1/C2
/// （ProjectSession.OpenWorkspaceAsync / CloseWorkspaceAsync），不新增第二套管理。
/// </summary>
public class ProjectWorkspaceViewModelTabTests
{
    private static (ProjectWorkspaceViewModel Vm, ProjectSession Session, FakeMapQueryService MapQuery) Build()
    {
        var session = TestSessions.CreateReadySession();
        var mapQuery = new FakeMapQueryService();
        var vm = new ProjectWorkspaceViewModel(
            session,
            mapQuery: mapQuery,
            contextResolver: new StubContextResolver(),
            createMap: new CreateMapUseCase(session, new FakeMapCreationService(mapQuery)));
        return (vm, session, mapQuery);
    }

    private static async Task<MapWorkspaceSession> OpenAsync(
        ProjectWorkspaceViewModel vm, FakeMapQueryService mapQuery, string name)
    {
        var map = new MapSummary { MapId = Guid.NewGuid(), DisplayName = name };
        mapQuery.Maps.Add(map);
        vm.SelectedMap = map;
        await vm.OpenWorkspaceCommand.ExecuteAsync(CancellationToken.None);
        return vm.Workspaces.Single(w => w.MapName == name);
    }

    [Fact]
    public async Task OpenWorkspace_NewMap_CreatesTab_AndActivatesIt()
    {
        var (vm, session, mapQuery) = Build();

        var workspace = await OpenAsync(vm, mapQuery, "南海群岛");

        Assert.Single(vm.Workspaces);
        Assert.Single(session.Workspaces);
        Assert.Same(workspace, vm.SelectedWorkspace);
        Assert.True(vm.HasOpenWorkspaces);
        Assert.Equal("南海群岛", workspace.MapName); // Tab 主标题是地图名，不是 UUID
    }

    [Fact]
    public async Task OpenSecondMap_SecondTab_LastOpenedIsActive()
    {
        var (vm, _, mapQuery) = Build();
        var first = await OpenAsync(vm, mapQuery, "第一张");
        var second = await OpenAsync(vm, mapQuery, "第二张");

        Assert.Equal(2, vm.Workspaces.Count);
        Assert.Same(second, vm.SelectedWorkspace);
        Assert.NotSame(first, second);
        Assert.True(vm.HasOpenWorkspaces);
    }

    [Fact]
    public async Task ReopenSameMap_NoDuplicateTab_ActivatesExisting()
    {
        var (vm, session, mapQuery) = Build();
        var first = await OpenAsync(vm, mapQuery, "世界总览");
        await OpenAsync(vm, mapQuery, "其他地图");

        // 再次打开同一张地图：Session 层去重（B3）返回既有工作区，UI 不新增 Tab。
        var sameMap = session.Workspaces.First(w => w.MapName == "世界总览");
        var mapSummary = new MapSummary
        {
            MapId = sameMap.Context.MapId,
            DisplayName = "世界总览",
        };
        vm.SelectedMap = mapSummary;
        await vm.OpenWorkspaceCommand.ExecuteAsync(CancellationToken.None);

        Assert.Equal(2, vm.Workspaces.Count); // 不产生重复 Tab
        Assert.Same(first, vm.SelectedWorkspace); // 直接激活已有 Tab
    }

    [Fact]
    public async Task SwitchTabs_CameraAndSelection_StayPerSession()
    {
        var (vm, _, mapQuery) = Build();
        var a = await OpenAsync(vm, mapQuery, "地图甲");
        var b = await OpenAsync(vm, mapQuery, "地图乙");

        // 各会话自己的 Binding 写各自 ViewState：相机互不影响。
        var bindingA = vm.GetViewportBinding(a) ?? throw new InvalidOperationException("Binding A 缺失");
        var bindingB = vm.GetViewportBinding(b) ?? throw new InvalidOperationException("Binding B 缺失");
        bindingA.SetCamera(new ViewportCamera(120, 240, 2.5));
        bindingB.SetCamera(new ViewportCamera(-30, 15, 0.75));

        Assert.Equal(120, a.ViewState.CameraX);
        Assert.Equal(240, a.ViewState.CameraY);
        Assert.Equal(2.5, a.ViewState.Zoom);
        Assert.Equal(-30, b.ViewState.CameraX);
        Assert.Equal(15, b.ViewState.CameraY);
        Assert.Equal(0.75, b.ViewState.Zoom);

        // 切换 Tab（活动身份 = SelectedWorkspace）：相机回到对应会话的值。
        vm.SelectedWorkspace = b;
        Assert.Same(b, vm.SelectedWorkspace);
        Assert.Equal(-30, vm.GetViewportBinding(b)!.Camera.CenterX);
        Assert.Equal(0.75, vm.GetViewportBinding(b)!.Camera.Zoom);

        // 选择状态隔离：会话 A 的选择不出现在会话 B。
        a.ViewState.SelectedItemIds.Add(Guid.NewGuid());
        Assert.Empty(b.ViewState.SelectedItemIds);
    }

    [Fact]
    public async Task CloseCurrentTab_ActivatesRightNeighbor_ThenLeft_ThenEmptyState()
    {
        var (vm, session, mapQuery) = Build();
        var a = await OpenAsync(vm, mapQuery, "甲");
        var b = await OpenAsync(vm, mapQuery, "乙");
        var c = await OpenAsync(vm, mapQuery, "丙");

        vm.SelectedWorkspace = a;
        await vm.CloseTabAsync(a);
        Assert.Same(b, vm.SelectedWorkspace); // 右侧相邻优先

        await vm.CloseTabAsync(vm.SelectedWorkspace!);
        Assert.Same(c, vm.SelectedWorkspace);

        await vm.CloseTabAsync(vm.SelectedWorkspace!); // 最后一个 Tab：空工作区状态
        Assert.Empty(vm.Workspaces);
        Assert.Null(vm.SelectedWorkspace);
        Assert.False(vm.HasOpenWorkspaces);
        Assert.Empty(session.Workspaces);
    }

    [Fact]
    public async Task CloseLastTab_ActivatesLeftNeighbor()
    {
        var (vm, _, mapQuery) = Build();
        var a = await OpenAsync(vm, mapQuery, "甲");
        await OpenAsync(vm, mapQuery, "乙");

        // 打开"乙"后其为当前 Tab（最后一个）：关闭它应激活左侧"甲"。
        await vm.CloseTabAsync(vm.SelectedWorkspace!);

        Assert.Single(vm.Workspaces);
        Assert.Same(a, vm.SelectedWorkspace);
    }

    [Fact]
    public async Task CloseNonCurrentTab_ActiveTabUnchanged()
    {
        var (vm, session, mapQuery) = Build();
        var a = await OpenAsync(vm, mapQuery, "甲");
        var b = await OpenAsync(vm, mapQuery, "乙");
        await OpenAsync(vm, mapQuery, "丙");

        vm.SelectedWorkspace = a;
        await vm.CloseTabAsync(b); // 关闭非当前 Tab

        Assert.Same(a, vm.SelectedWorkspace);
        Assert.Equal(2, vm.Workspaces.Count);
        Assert.Equal(MapWorkspaceState.Closed, b.LifecycleState);
        Assert.True(b.IsDisposed);
        // 兄弟会话与项目会话不受影响
        Assert.Equal(MapWorkspaceState.Ready, a.LifecycleState);
        Assert.Equal(ProjectSessionState.Ready, session.State);
    }

    [Fact]
    public async Task CloseTab_DoesNotCloseProjectOrDeleteSessionSiblings()
    {
        var (vm, session, mapQuery) = Build();
        await OpenAsync(vm, mapQuery, "甲");
        await OpenAsync(vm, mapQuery, "乙");

        await vm.CloseTabAsync(vm.SelectedWorkspace!);

        Assert.Equal(ProjectSessionState.Ready, session.State); // 不关闭 ProjectSession
        Assert.Single(session.Workspaces); // 其余会话仍在
    }
}
