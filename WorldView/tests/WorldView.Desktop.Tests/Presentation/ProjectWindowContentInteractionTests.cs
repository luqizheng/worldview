using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using WorldView.Application.Abstractions;
using WorldView.Desktop.Tests.Testing;
using WorldView.Desktop.ViewModels;
using WorldView.Desktop.Views;
using Xunit;

namespace WorldView.Desktop.Tests.Presentation;

/// <summary>
/// WP-30C-UI-LAYOUT-02：Project Content 地图条目双击打开的输入级验收
/// （headless 真实指针管线）：
/// - 单击地图条目：仅选中（ListBox 既有语义），不打开工作区；
/// - 快速双击同一条目：经 <see cref="ProjectWorkspaceViewModel.OpenMapAsync(
///   WorldView.Application.Abstractions.MapSummary, CancellationToken)"/> 唯一编排
///   打开，且活动页自动聚焦 Map Editor；
/// - 再次双击同一地图：快速激活复用既有会话，不产生第二个会话/Tab。
/// 输入经 headless 指针设备进入真实事件管线（合成 Tapped/DoubleTapped 手势），
/// 覆盖 XAML 绑定与 code-behind 入口的真实接线。
/// </summary>
public class ProjectWindowContentInteractionTests
{
    private static readonly Lazy<HeadlessUnitTestSession> _session = new(
        () => HeadlessUnitTestSession.GetOrStartForAssembly(typeof(ProjectWindowContentInteractionTests).Assembly),
        LazyThreadSafetyMode.ExecutionAndPublication);

    [Fact]
    public Task DoubleClickMapEntry_OpensWorkspace_ReusesSession_AndSwitchesToEditorTab() =>
        _session.Value.Dispatch(async () =>
        {
            var mapQuery = new FakeMapQueryService();
            var vm = ProjectWindowLayoutTests.CreateViewModel(mapQuery);
            var map = new MapSummary { MapId = Guid.NewGuid(), DisplayName = "双击打开验收地图" };
            mapQuery.Maps.Add(map);

            var window = new ProjectWindow();
            try
            {
                window.DataContext = vm;
                window.Width = 1440;
                window.Height = 900;
                window.Show();
                Dispatcher.UIThread.RunJobs();

                // 进入 Project Content 页（模拟用户点击页签后的状态）。
                vm.SelectedProjectTabIndex = (int)ProjectWorkspaceTab.ProjectContent;
                Dispatcher.UIThread.RunJobs();

                var mapList = window.FindControl<ListBox>("ProjectContentMapList");
                Assert.NotNull(mapList);

                // 第一次单击：仅选中，不打开。
                var entryCenter = GetMapEntryCenter(window, mapList);
                Assert.True(entryCenter.HasValue, "地图条目未实现（须在列表中可见）");
                window.MouseDown(entryCenter.Value, MouseButton.Left);
                window.MouseUp(entryCenter.Value, MouseButton.Left);
                Dispatcher.UIThread.RunJobs();
                Assert.Same(map, vm.SelectedMap);
                Assert.Equal(0, vm.Workspaces.Count);
                Assert.Equal((int)ProjectWorkspaceTab.ProjectContent, vm.SelectedProjectTabIndex);

                // 快速双击（与上一击在双击间隔内）：打开工作区并自动聚焦 Map Editor 页。
                entryCenter = GetMapEntryCenter(window, mapList);
                window.MouseDown(entryCenter.Value, MouseButton.Left);
                window.MouseUp(entryCenter.Value, MouseButton.Left);
                await WaitOpenSettledAsync(vm);

                Assert.Equal(1, vm.Workspaces.Count);
                Assert.False(vm.IsOpeningMap);
                Assert.Equal((int)ProjectWorkspaceTab.MapEditor, vm.SelectedProjectTabIndex);
                Assert.True(window.EditorPage.IsVisible);
                Assert.True(window.ViewportBorder.IsEffectivelyVisible);

                // 回到 Project Content 再双击同一地图：快速激活复用既有会话。
                vm.SelectedProjectTabIndex = (int)ProjectWorkspaceTab.ProjectContent;
                Dispatcher.UIThread.RunJobs();
                entryCenter = GetMapEntryCenter(window, mapList);
                window.MouseDown(entryCenter.Value, MouseButton.Left);
                window.MouseUp(entryCenter.Value, MouseButton.Left);
                entryCenter = GetMapEntryCenter(window, mapList);
                window.MouseDown(entryCenter.Value, MouseButton.Left);
                window.MouseUp(entryCenter.Value, MouseButton.Left);
                Dispatcher.UIThread.RunJobs();

                Assert.Equal(1, vm.Workspaces.Count);
                Assert.Equal((int)ProjectWorkspaceTab.MapEditor, vm.SelectedProjectTabIndex);
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);

    /// <summary>
    /// 泵空 UI 队列直到打开编排结束（stub 解析同步完成，连续 RunJobs 即可排空
    /// 全部 await 续体）；上限 500 次防死循环。
    /// </summary>
    private static async Task WaitOpenSettledAsync(ProjectWorkspaceViewModel vm)
    {
        for (var i = 0; i < 500 && vm.IsOpeningMap; i++)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Yield();
        }

        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>
    /// 取 Project Content 列表中地图条目模板 Border 的中心（窗口相对坐标）。
    /// 找不到条目（未实现/列表为空）时返回 null。
    /// </summary>
    private static Point? GetMapEntryCenter(Window window, ListBox mapList)
    {
        Dispatcher.UIThread.RunJobs();
        var entry = mapList.GetVisualDescendants()
            .OfType<Border>()
            .FirstOrDefault(b => b.DataContext is MapSummary
                && b.GetVisualAncestors().OfType<ListBoxItem>().Any());
        if (entry is null)
        {
            return null;
        }

        return entry.TranslatePoint(
            new Point(entry.Bounds.Width / 2, entry.Bounds.Height / 2), window);
    }
}
