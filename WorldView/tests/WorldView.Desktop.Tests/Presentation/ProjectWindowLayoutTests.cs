using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using WorldView.Application.Abstractions;
using WorldView.Application.Sessions;
using WorldView.Application.UseCases;
using WorldView.Desktop.Tests.Testing;
using WorldView.Desktop.ViewModels;
using WorldView.Desktop.Views;
using Xunit;

namespace WorldView.Desktop.Tests.Presentation;

/// <summary>
/// WP-30C-UI-TABS-01：项目工作区窗口 Tab 工作区布局的结构与实测验收。
///
/// 布局契约（取代 WP-30C-UI-LAYOUT-FIX-01 的纵向列表布局）：
/// - 编辑区五显式行：0=编辑器标题 / 1=Tab 栏 / 2=Demo 操作行 / 3=* =地图视口
///   / 4=关闭操作行；任何子元素 Grid.Row 不得越界（守卫 LAYOUT-FIX-01 原缺陷）；
/// - 旧的纵向「已打开的工作区」列表（OpenWorkspaceList / MaxHeight=200）已删除，
///   由横向 Tab 栏取代；Tab 栏在 Auto 行，横向滚动处理溢出，绝不压缩视口；
/// - 视口行必须是 * 行；任何窗口尺寸下操作行与视口矩形不相交；
/// - 多 Tab 与超长地图名下视口仍保持合理宽高；窗口尺寸变化后布局正确。
///
/// ProjectWindow 构造不依赖 DI 组合根（DataContext 允许为空，生命周期与布局
/// 逻辑均空值安全），可在 headless 会话中直接实例化做真实布局测量。
/// </summary>
public class ProjectWindowLayoutTests
{
    private static readonly Lazy<HeadlessUnitTestSession> _session = new(
        () => HeadlessUnitTestSession.GetOrStartForAssembly(typeof(ProjectWindowLayoutTests).Assembly),
        LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>验收矩阵：任务规定的四种窗口尺寸 + 窗口最小尺寸（680）边界场景。</summary>
    public static TheoryData<double, double, double> Sizes => new()
    {
        // 宽, 高, 该尺寸下视口最小高度（保守下限，避免字体/主题度量差异导致脆弱断言）
        { 1446, 958, 380 },
        { 1280, 800, 280 },
        { 1024, 768, 180 },
        { 1600, 1000, 420 },
        { 1040, 680, 180 },
    };

    /// <summary>
    /// 结构守卫：编辑区 Grid 显式声明 5 行；Tab 栏在第 1 行、视口在第 3 行（* 行）；
    /// Demo 操作行第 2 行、关闭操作行第 4 行；旧纵向列表不存在。
    /// </summary>
    [Fact]
    public Task XamlStructure_EditorGrid_DeclaredRowsMatchChildrenAndViewportIsStarRow() =>
        _session.Value.Dispatch(() =>
        {
            var window = new ProjectWindow();
            var viewportBorder = window.ViewportBorder;
            var closeActions = window.CloseActionsRow;
            var demoActions = window.WorkspaceActionsRow;
            var tabBar = window.WorkspaceTabBar;

            var grid = viewportBorder.Parent as Grid
                ?? throw new InvalidOperationException("ViewportBorder 的父级应为编辑区 Grid。");

            Assert.Equal(5, grid.RowDefinitions.Count);

            // 视口占据 * 行：窗口放大时视口跟随扩展、缩小时合理压缩的结构前提。
            Assert.Equal(3, Grid.GetRow(viewportBorder));
            Assert.True(grid.RowDefinitions[3].Height.GridUnitType == GridUnitType.Star,
                "视口行（index 3）必须是 * 行");
            Assert.Equal(180, viewportBorder.MinHeight);

            // 任何子元素的 Grid.Row 都不得越界（原缺陷：关闭操作行引用了未声明的第 5 行）。
            foreach (var child in grid.Children)
            {
                Assert.True(Grid.GetRow(child) < grid.RowDefinitions.Count,
                    $"{child.GetType().Name} Grid.Row={Grid.GetRow(child)} 越界（仅声明 {grid.RowDefinitions.Count} 行）");
            }

            Assert.Equal(1, Grid.GetRow(tabBar));
            Assert.Equal(2, Grid.GetRow(demoActions));
            Assert.Equal(4, Grid.GetRow(closeActions));

            // 旧纵向列表已被 Tab 栏取代：编辑区 Grid 内不得再出现旧名控件
            // （名称未删除会被视作保留了冗余布局结构）。
            Assert.Null(window.FindControl<ListBox>("OpenWorkspaceList"));
        }, CancellationToken.None);

    [Theory]
    [MemberData(nameof(Sizes))]
    public Task Layout_AtWindowSize_ViewportFillsRemainingSpace_AndActionsNeverOverlapMap(
        double width, double height, double minViewportHeight) =>
        _session.Value.Dispatch(() =>
        {
            var window = new ProjectWindow();
            try
            {
                window.Width = width;
                window.Height = height;
                window.Show();
                Dispatcher.UIThread.RunJobs();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick(1);
                Dispatcher.UIThread.RunJobs();

                var viewport = window.ViewportBorder;
                var closeActions = window.CloseActionsRow;
                var demoActions = window.WorkspaceActionsRow;
                var statusBar = window.StatusBarRow;
                var tabBar = window.WorkspaceTabBar;
                Assert.All(
                    new Control[] { viewport, closeActions, demoActions, statusBar, tabBar },
                    e => Assert.True(e.IsArrangeValid, $"{e.Name} 未完成布局"));

                // 1. 视口获得合理可用高度（* 行生效，不再是 Auto 行小条）。
                Assert.True(viewport.Bounds.Height >= minViewportHeight,
                    $"{width}×{height}：视口高度 {viewport.Bounds.Height:F0} 应 ≥ {minViewportHeight}");

                // 2. 操作行与视口矩形不相交（窗口相对坐标；Bounds 是父级相对坐标，
                //    不同行元素的 Bounds 跨行比较没有意义，必须统一到窗口坐标系）。
                var viewportTop = viewport.TranslatePoint(new Point(0, 0), window)?.Y ?? -1;
                var viewportBottom = viewport.TranslatePoint(
                    new Point(0, viewport.Bounds.Height), window)?.Y ?? -1;
                var closeTop = closeActions.TranslatePoint(new Point(0, 0), window)?.Y ?? -1;
                var closeBottom = closeActions.TranslatePoint(
                    new Point(0, closeActions.Bounds.Height), window)?.Y ?? -1;
                var demoBottom = demoActions.TranslatePoint(
                    new Point(0, demoActions.Bounds.Height), window)?.Y ?? -1;
                Assert.True(closeTop >= viewportBottom - 0.5,
                    $"关闭操作行(top={closeTop:F0}) 与视口(bottom={viewportBottom:F0}) 重叠");
                Assert.True(demoBottom <= viewportTop + 0.5,
                    $"Demo 操作行(bottom={demoBottom:F0}) 与视口(top={viewportTop:F0}) 重叠");

                // 3. 状态栏贴住窗口底部且不与视口重叠。
                var statusBarTop = statusBar.TranslatePoint(new Point(0, 0), window)?.Y ?? -1;
                Assert.True(statusBarTop >= viewportBottom - 0.5,
                    $"状态栏(top={statusBarTop:F0}) 覆盖视口(bottom={viewportBottom:F0})");

                // 4. Tab 栏在视口上方（Auto 行），高度受限（单行 Tab），不侵占主内容空间。
                var tabBarBottom = tabBar.TranslatePoint(
                    new Point(0, tabBar.Bounds.Height), window)?.Y ?? -1;
                Assert.True(tabBarBottom <= viewportTop + 0.5,
                    $"Tab 栏(bottom={tabBarBottom:F0}) 与视口(top={viewportTop:F0}) 重叠");
                Assert.True(tabBar.Bounds.Height <= 80,
                    $"Tab 栏高度 {tabBar.Bounds.Height:F0} 应为单行自然高度（≤80）");
                Assert.True(viewport.Bounds.Height > closeActions.Bounds.Height,
                    "视口高度应显著大于操作行高度");
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);

    /// <summary>
    /// 窗口尺寸变化 → 视口高度精确跟随：Auto 行集合不变时，Δ视口高度 = Δ窗口高度。
    /// 这是"窗口放大跟随扩展、缩小时合理压缩"的可量化契约。
    /// </summary>
    [Fact]
    public Task Layout_Resize_ViewportHeightTracksWindowHeightExactly() =>
        _session.Value.Dispatch(() =>
        {
            var window = new ProjectWindow();
            try
            {
                window.Width = 1446;
                window.Height = 958;
                window.Show();
                Dispatcher.UIThread.RunJobs();

                var viewport = window.ViewportBorder;
                var atLarge = viewport.Bounds.Height;

                window.Height = 768;
                Dispatcher.UIThread.RunJobs();
                var atSmall = viewport.Bounds.Height;

                var deltaWindow = 958 - 768;
                var deltaViewport = atLarge - atSmall;
                Assert.True(Math.Abs(deltaWindow - deltaViewport) <= 1,
                    $"视口高度变化 {deltaViewport:F1} 应等于窗口高度变化 {deltaWindow}");
                Assert.True(atSmall >= 180, $"缩小后视口高度 {atSmall:F0} 不得低于 MinHeight=180");
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);

    /// <summary>
    /// 多 Tab + 超长地图名（WP-30C-UI-TABS-01 验收项）：真实打开 6 张地图（含超长名），
    /// Tab 栏保持单行高度（溢出走自身横向滚动）、Tab 条目宽度有界（长名截断不撑破布局）、
    /// 地图视口仍保持合理宽高。
    /// </summary>
    [Fact]
    public Task Layout_ManyTabsAndLongNames_TabBarStaysSingleRow_ViewportKeepsSpace() =>
        _session.Value.Dispatch(async () =>
        {
            var session = TestSessions.CreateReadySession();
            var mapQuery = new FakeMapQueryService();
            var vm = new ProjectWorkspaceViewModel(
                session,
                mapQuery: mapQuery,
                contextResolver: new StubContextResolver(),
                createMap: new CreateMapUseCase(session, new FakeMapCreationService(mapQuery)));

            for (var i = 1; i <= 6; i++)
            {
                var name = i % 2 == 0
                    ? $"超长地图名称测试第{i}号——这是一个非常非常长的地图显示名用于验收 Tab 栏截断行为"
                    : $"地图 {i}";
                mapQuery.Maps.Add(new MapSummary { MapId = Guid.NewGuid(), DisplayName = name });
                vm.SelectedMap = mapQuery.Maps[^1];
                await vm.OpenWorkspaceCommand.ExecuteAsync(CancellationToken.None);
            }

            Assert.Equal(6, vm.Workspaces.Count);

            var window = new ProjectWindow();
            try
            {
                window.DataContext = vm;
                window.Width = 1280;
                window.Height = 800;
                window.Show();
                Dispatcher.UIThread.RunJobs();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick(1);
                Dispatcher.UIThread.RunJobs();

                var viewport = window.ViewportBorder;
                var tabBar = window.WorkspaceTabBar;
                Assert.All(
                    new Control[] { viewport, tabBar },
                    e => Assert.True(e.IsArrangeValid, $"{e.Name} 未完成布局"));

                // Tab 栏保持单行自然高度（不随 Tab 数量纵向增长），溢出走横向滚动。
                Assert.True(tabBar.Bounds.Height <= 80,
                    $"6 个 Tab 时 Tab 栏高度 {tabBar.Bounds.Height:F0} 应保持单行（≤80）");

                // Tab 条目宽度有界：超长名称被截断，不把 Tab 撑出无限宽。
                var tabList = window.WorkspaceTabList;
                Assert.True(tabList.Items.Count == 6, "Tab 栏应承载全部 6 个打开的会话");
                var wideTabs = tabList.GetRealizedContainers()
                    .OfType<ListBoxItem>()
                    .Where(item => item.Bounds.Width > 280)
                    .ToList();
                Assert.Empty(wideTabs);

                // 视口仍占据主内容空间（该窗口尺寸下的既有下限 280）。
                Assert.True(viewport.Bounds.Height >= 280,
                    $"多 Tab + 长名下视口高度 {viewport.Bounds.Height:F0} 应 ≥ 280");
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);

    /// <summary>
    /// 窗口宽度假定不变、仅高度已验证；宽度方向最小值 1040 下视口与侧栏无横向溢出。
    /// </summary>
    [Fact]
    public Task Layout_MinWidth_NoHorizontalOverflow() =>
        _session.Value.Dispatch(() =>
        {
            var window = new ProjectWindow();
            try
            {
                window.Width = 1040;
                window.Height = 680;
                window.Show();
                Dispatcher.UIThread.RunJobs();

                var viewport = window.ViewportBorder;
                var viewportRight = viewport.TranslatePoint(
                    new Point(viewport.Bounds.Width, 0), window)?.X ?? -1;
                var clientWidth = window.ClientSize.Width;
                Assert.True(viewportRight <= clientWidth + 0.5,
                    $"最小宽度下视口右缘 {viewportRight:F0} 溢出客户区 {clientWidth:F0}");
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);
}
