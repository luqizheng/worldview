using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using WorldView.Application.Abstractions;
using WorldView.Application.Sessions;
using WorldView.Application.UseCases;
using WorldView.Desktop.Tests.Testing;
using WorldView.Desktop.ViewModels;
using WorldView.Desktop.Views;
using Xunit;

namespace WorldView.Desktop.Tests.Presentation;

/// <summary>
/// WP-30C-UI-TABS-01：打开地图 Loading 指示器的窗口结构契约（headless 实测）。
/// - 指示器存在且由 Presentation 状态机驱动：IsOpeningMap=true 可见（含旋转图标
///   与「正在打开地图……」文案），false 隐藏（含 DataContext 缺省时 Fallback 隐藏）；
/// - 指示器位于编辑器标题行内，不进入视口绘制区域（轻量呈现，非全窗口阻塞弹窗）；
/// - 打开按钮的可用性与状态机绑定（CanOpenWorkspace）。
/// ProjectWindow 构造不依赖 DI 组合根，可在 headless 会话中直接实例化。
/// </summary>
public class ProjectWindowLoadingIndicatorTests
{
    private static readonly Lazy<HeadlessUnitTestSession> _session = new(
        () => HeadlessUnitTestSession.GetOrStartForAssembly(typeof(ProjectWindowLoadingIndicatorTests).Assembly),
        LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>构造已选地图的 VM：CanOpenWorkspace 只随 Loading 状态翻转（无地图干扰项）。</summary>
    private static ProjectWorkspaceViewModel BuildViewModelWithSelectedMap()
    {
        var session = TestSessions.CreateReadySession();
        var mapQuery = new FakeMapQueryService();
        var vm = new ProjectWorkspaceViewModel(
            session,
            mapQuery: mapQuery,
            contextResolver: new StubContextResolver(),
            createMap: new CreateMapUseCase(session, new FakeMapCreationService(mapQuery)));
        vm.SelectedMap = new MapSummary { MapId = Guid.NewGuid(), DisplayName = "验收地图" };
        return vm;
    }

    [Fact]
    public Task LoadingIndicator_FollowsPresentationState_AndStaysOutOfViewportRow() =>
        _session.Value.Dispatch(() =>
        {
            var vm = BuildViewModelWithSelectedMap();
            var window = new ProjectWindow();
            try
            {
                window.DataContext = vm;
                window.Width = 1280;
                window.Height = 800;
                window.Show();
                Dispatcher.UIThread.RunJobs();

                var indicator = window.OpenMapLoadingIndicator;
                var spinner = indicator.GetVisualDescendants().OfType<LoadingSpinner>().Single();
                var viewport = window.ViewportBorder;

                // Idle：指示器隐藏、打开按钮可用（已选地图时）。
                Assert.False(indicator.IsVisible);
                Assert.False(indicator.IsEffectivelyVisible);
                Assert.False(spinner.IsEffectivelyVisible);

                // OpeningMap：指示器可见；打开按钮禁用（CanOpenWorkspace 翻转）。
                vm.OpenLoadingState = OpenLoadingState.OpeningMap;
                Dispatcher.UIThread.RunJobs();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick(1);

                Assert.True(indicator.IsVisible, "Loading 期间指示器必须可见。");
                Assert.True(indicator.IsEffectivelyVisible);
                Assert.True(spinner.IsEffectivelyVisible, "Loading 期间旋转图标必须可见。");
                Assert.False(vm.CanOpenWorkspace);

                // 指示器不得与视口矩形相交（轻量标题行呈现，非遮罩式弹窗）。
                var indicatorTopLeft = indicator.TranslatePoint(new Avalonia.Point(0, 0), window)!.Value;
                var indicatorBottom = indicatorTopLeft.Y + indicator.Bounds.Height;
                var viewportTop = viewport.TranslatePoint(new Avalonia.Point(0, 0), window)!.Value.Y;
                Assert.True(indicatorBottom <= viewportTop + 0.5,
                    $"指示器(bottom={indicatorBottom:F0}) 不得与视口(top={viewportTop:F0}) 相交");

                // 回到 Idle：Loading 消失，交互恢复。
                vm.OpenLoadingState = OpenLoadingState.Idle;
                Dispatcher.UIThread.RunJobs();
                Assert.False(indicator.IsVisible);
                Assert.True(vm.CanOpenWorkspace);
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);

    [Fact]
    public Task LoadingIndicator_WithoutDataContext_FallsBackToHidden() =>
        _session.Value.Dispatch(() =>
        {
            // 无 DataContext（构造窗口即测试，亦为窗口构造早期状态）：
            // FallbackValue=False 保证 Loading 指示器绝不无中生有地显示。
            var window = new ProjectWindow();
            try
            {
                var indicator = window.OpenMapLoadingIndicator;
                Assert.False(indicator.IsVisible);
                Assert.False(indicator.IsEffectivelyVisible);
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);
}
