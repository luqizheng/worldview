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
/// WP-30C-UI-LAYOUT-02：项目工作区窗口「地图为核心」布局的结构与实测验收。
///
/// 布局契约（取代 WP-30C-UI-TABS-01 的编辑区 5 行布局）：
/// - 窗口根为两列：应用导航栏（AppNavRail，可折叠：默认仅图标 48px，展开 176px）+ 主区；
/// - 主区四行：0=项目名称与状态 / 1=项目功能 Tabs（紧凑单行，Auto）
///   / 2=* =页面区 / 3=底部状态栏（Auto，紧凑单行）；
/// - Map Editor 页内三行：0=Map Session Tabs / 1=地图工具栏 / 2=* =地图画布
///   （ViewportBorder）；任何子元素 Grid.Row 不得越界（守卫 LAYOUT-FIX-01 原缺陷）；
/// - 旧的「左侧常驻 Project Content 面板」「编辑器标题行」「关闭操作行」已删除：
///   Project Content 是独立功能页（双击地图条目打开），关闭操作在工具栏「更多操作」；
/// - 画布在三种验收分辨率（1440×900 / 1920×1080 / 2560×1440）下占据主要可用
///   高度（≥60% 客户区高度）且不被任何操作行/状态栏/导航覆盖；
/// - 页面切换：活动页身份 = SelectedProjectTabIndex（Presentation 层），
///   非活动页不参与布局（IsVisible=false）。
///
/// ProjectWindow 构造不依赖 DI 组合根（DataContext 允许为空，生命周期与布局
/// 逻辑均空值安全），可在 headless 会话中直接实例化做真实布局测量。
/// </summary>
public class ProjectWindowLayoutTests
{
    private static readonly Lazy<HeadlessUnitTestSession> _session = new(
        () => HeadlessUnitTestSession.GetOrStartForAssembly(typeof(ProjectWindowLayoutTests).Assembly),
        LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>
    /// 验收矩阵：任务规定的三种桌面分辨率 + 1280×800 + 窗口最小尺寸（680）边界场景。
    /// 第三列为该尺寸下画布高度保守下限（总纵向装饰 ≈ 210px，再留余量避免
    /// 字体/主题度量差异导致脆弱断言）。
    /// </summary>
    public static TheoryData<double, double, double> Sizes => new()
    {
        { 1440, 900, 560 },
        { 1920, 1080, 740 },
        { 2560, 1440, 1100 },
        { 1280, 800, 460 },
        { 1040, 680, 340 },
    };

    /// <summary>构造带假件的 VM（真实打开会话走 Application 会话编排）。</summary>
    internal static ProjectWorkspaceViewModel CreateViewModel(FakeMapQueryService? mapQuery = null)
    {
        var query = mapQuery ?? new FakeMapQueryService();
        var session = TestSessions.CreateReadySession();
        return new ProjectWorkspaceViewModel(
            session,
            mapQuery: query,
            contextResolver: new StubContextResolver(),
            createMap: new CreateMapUseCase(session, new FakeMapCreationService(query)));
    }

    /// <summary>
    /// 结构守卫：根两列（导航栏+主区）；主区四行（名称/项目Tabs/页面区*/状态栏）；
    /// 编辑器页三行（Session Tabs/工具栏/画布*）；画布是 * 行且 MinHeight=180；
    /// 任何子元素 Grid.Row 不越界；旧布局控件（常驻内容面板/关闭操作行）不存在。
    /// </summary>
    [Fact]
    public Task XamlStructure_RowsAndColumns_MatchContract_AndViewportIsStarRow() =>
        _session.Value.Dispatch(() =>
        {
            var window = new ProjectWindow();
            var rail = window.AppNavRail;
            var editorPage = window.EditorPage;
            var viewportBorder = window.ViewportBorder;
            var tabBar = window.WorkspaceTabBar;
            var toolbar = window.MapToolbar;
            var statusBar = window.StatusBarRow;
            var projectTabs = window.ProjectTabList;

            // 根：两列（应用导航 | 主区）。
            var root = (Grid)rail.Parent;
            Assert.Equal(2, root.ColumnDefinitions.Count);

            // 主区：四行，页面区（index 2）是 * 行，状态栏最后（index 3）；
            // 项目 Tabs 容器（Tab 条列表的父 Border）在第 1 行。
            var main = (Grid)root.Children[1];
            Assert.Equal(4, main.RowDefinitions.Count);
            Assert.True(main.RowDefinitions[2].Height.GridUnitType == GridUnitType.Star,
                "页面区（index 2）必须是 * 行");
            var tabStrip = (Border)projectTabs.Parent;
            Assert.Equal(1, Grid.GetRow(tabStrip));
            Assert.Equal(3, Grid.GetRow(statusBar));

            // 编辑器页：三行；画布（index 2）是 * 行且保持最低可用高度。
            var editorGrid = (Grid)viewportBorder.Parent;
            Assert.Equal(3, editorGrid.RowDefinitions.Count);
            Assert.True(editorGrid.RowDefinitions[2].Height.GridUnitType == GridUnitType.Star,
                "画布行（index 2）必须是 * 行");
            Assert.Equal(180, viewportBorder.MinHeight);
            Assert.Equal(0, Grid.GetRow(tabBar));
            Assert.Equal(1, Grid.GetRow(toolbar));
            Assert.Equal(2, Grid.GetRow(viewportBorder));

            // 任何子元素的 Grid.Row 都不得越界（原缺陷：越界行子元素覆盖画布）。
            foreach (var child in editorGrid.Children)
            {
                Assert.True(Grid.GetRow(child) < editorGrid.RowDefinitions.Count,
                    $"{child.GetType().Name} Grid.Row={Grid.GetRow(child)} 越界（仅声明 {editorGrid.RowDefinitions.Count} 行）");
            }

            // 旧布局结构已删除：常驻内容列与关闭操作行不再存在。
            Assert.Null(window.FindControl<Control>("WorkspaceActionsRow"));
            Assert.Null(window.FindControl<Control>("CloseActionsRow"));
            Assert.Null(window.FindControl<Control>("OpenWorkspaceList"));
        }, CancellationToken.None);

    [Theory]
    [MemberData(nameof(Sizes))]
    public Task Layout_AtWindowSize_ViewportFillsRemainingSpace_AndChromeNeverCoversMap(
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
                var tabBar = window.WorkspaceTabBar;
                var toolbar = window.MapToolbar;
                var statusBar = window.StatusBarRow;
                var rail = window.AppNavRail;
                Assert.All(
                    new Control[] { viewport, tabBar, toolbar, statusBar, rail },
                    e => Assert.True(e.IsArrangeValid, $"{e.Name} 未完成布局"));

                // 1. 画布获得该尺寸下的主要可用高度（* 行生效）。
                Assert.True(viewport.Bounds.Height >= minViewportHeight,
                    $"{width}×{height}：画布高度 {viewport.Bounds.Height:F0} 应 ≥ {minViewportHeight}");

                // 2. 装饰行与画布矩形不相交（窗口相对坐标统一比较）。
                var viewportTop = viewport.TranslatePoint(new Point(0, 0), window)?.Y ?? -1;
                var viewportBottom = viewport.TranslatePoint(
                    new Point(0, viewport.Bounds.Height), window)?.Y ?? -1;
                var tabBarBottom = tabBar.TranslatePoint(
                    new Point(0, tabBar.Bounds.Height), window)?.Y ?? -1;
                var toolbarBottom = toolbar.TranslatePoint(
                    new Point(0, toolbar.Bounds.Height), window)?.Y ?? -1;
                var statusBarTop = statusBar.TranslatePoint(new Point(0, 0), window)?.Y ?? -1;
                Assert.True(tabBarBottom <= viewportTop + 0.5,
                    $"Session Tab 栏(bottom={tabBarBottom:F0}) 与画布(top={viewportTop:F0}) 重叠");
                Assert.True(toolbarBottom <= viewportTop + 0.5,
                    $"工具栏(bottom={toolbarBottom:F0}) 与画布(top={viewportTop:F0}) 重叠");
                Assert.True(statusBarTop >= viewportBottom - 0.5,
                    $"状态栏(top={statusBarTop:F0}) 覆盖画布(bottom={viewportBottom:F0})");

                // 3. 应用导航与画布水平不相交（独立列；折叠态宽度受限）。
                var railRight = rail.TranslatePoint(new Point(rail.Bounds.Width, 0), window)?.X ?? -1;
                var viewportLeft = viewport.TranslatePoint(new Point(0, 0), window)?.X ?? -1;
                Assert.True(railRight <= viewportLeft + 0.5,
                    $"导航栏(right={railRight:F0}) 与画布(left={viewportLeft:F0}) 重叠");
                Assert.True(rail.Bounds.Width <= 60,
                    $"默认折叠态导航栏宽度 {rail.Bounds.Width:F0} 应 ≤ 60（仅图标）");

                // 4. 工具栏/Session Tab 栏/状态栏均为单行紧凑高度（不换行挤压画布）。
                Assert.True(tabBar.Bounds.Height <= 64,
                    $"Session Tab 栏高度 {tabBar.Bounds.Height:F0} 应为单行（≤64）");
                Assert.True(toolbar.Bounds.Height <= 64,
                    $"工具栏高度 {toolbar.Bounds.Height:F0} 应为单行（≤64）");
                Assert.True(statusBar.Bounds.Height <= 44,
                    $"状态栏高度 {statusBar.Bounds.Height:F0} 应为紧凑单行（≤44）");

                // 5. 画布高度显著大于任何装饰行（画布是视觉中心）。
                Assert.True(viewport.Bounds.Height > toolbar.Bounds.Height * 2,
                    "画布高度应显著大于工具栏高度");
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);

    /// <summary>
    /// 验收分辨率（1440×900 / 1920×1080 / 2560×1440）：画布占据主要可用高度
    /// （≥60% 客户区高度）——"最大化地图画布"的可量化契约。
    /// </summary>
    [Theory]
    [InlineData(1440, 900)]
    [InlineData(1920, 1080)]
    [InlineData(2560, 1440)]
    public Task Layout_AcceptanceSizes_ViewportDominatesClientHeight(double width, double height) =>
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

                var viewportHeight = window.ViewportBorder.Bounds.Height;
                var clientHeight = window.ClientSize.Height;
                Assert.True(viewportHeight >= clientHeight * 0.6,
                    $"{width}×{height}：画布 {viewportHeight:F0} 应占客户区高度 {clientHeight:F0} 的 ≥60%");
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);

    /// <summary>
    /// 窗口尺寸变化 → 画布高度精确跟随：装饰行集合不变时，Δ画布高度 = Δ窗口高度。
    /// 这是"窗口放大跟随扩展、缩小时合理压缩"的可量化契约。
    /// </summary>
    [Fact]
    public Task Layout_Resize_ViewportHeightTracksWindowHeightExactly() =>
        _session.Value.Dispatch(() =>
        {
            var window = new ProjectWindow();
            try
            {
                window.Width = 1440;
                window.Height = 900;
                window.Show();
                Dispatcher.UIThread.RunJobs();

                var viewport = window.ViewportBorder;
                var atLarge = viewport.Bounds.Height;

                window.Height = 720;
                Dispatcher.UIThread.RunJobs();
                var atSmall = viewport.Bounds.Height;

                var deltaWindow = 900 - 720;
                var deltaViewport = atLarge - atSmall;
                Assert.True(Math.Abs(deltaWindow - deltaViewport) <= 1,
                    $"画布高度变化 {deltaViewport:F1} 应等于窗口高度变化 {deltaWindow}");
                Assert.True(atSmall >= 180, $"缩小后画布高度 {atSmall:F0} 不得低于 MinHeight=180");
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);

    /// <summary>
    /// 应用导航折叠契约（验收项：左侧导航可以折叠）：默认折叠（仅图标，≤60px），
    /// 展开后 ≤220px；展开/折叠都不与画布水平重叠；折叠态标签不可见、展开态可见。
    /// </summary>
    [Fact]
    public Task AppNavRail_CollapseAndExpand_WidthBounded_LabelsToggle_NeverCoversViewport() =>
        _session.Value.Dispatch(() =>
        {
            var vm = CreateViewModel();
            var window = new ProjectWindow();
            try
            {
                window.DataContext = vm;
                window.Width = 1440;
                window.Height = 900;
                window.Show();
                Dispatcher.UIThread.RunJobs();

                var rail = window.AppNavRail;
                var viewport = window.ViewportBorder;
                Assert.True(rail.Bounds.Width <= 60,
                    $"默认折叠宽度 {rail.Bounds.Width:F0} 应 ≤ 60");

                // 折叠态：标签不可见。
                var labels = rail.GetVisualDescendants().OfType<TextBlock>()
                    .Where(t => t.Classes.Contains("nav-label")).ToList();
                Assert.NotEmpty(labels);
                Assert.All(labels, l => Assert.False(l.IsVisible, "折叠态导航标签必须隐藏"));

                // 展开：图标+标签；宽度受限；画布仍在导航右侧。
                vm.IsAppNavExpanded = true;
                Dispatcher.UIThread.RunJobs();
                Assert.True(rail.Bounds.Width <= 220,
                    $"展开宽度 {rail.Bounds.Width:F0} 应 ≤ 220");
                Assert.True(rail.Bounds.Width > 60, "展开宽度应大于折叠宽度");
                Assert.All(labels, l => Assert.True(l.IsVisible, "展开态导航标签必须可见"));

                var railRight = rail.TranslatePoint(new Point(rail.Bounds.Width, 0), window)?.X ?? -1;
                var viewportLeft = viewport.TranslatePoint(new Point(0, 0), window)?.X ?? -1;
                Assert.True(railRight <= viewportLeft + 0.5,
                    "展开态导航栏仍不得与画布水平重叠");

                // 折叠回去：宽度恢复。
                vm.IsAppNavExpanded = false;
                Dispatcher.UIThread.RunJobs();
                Assert.True(rail.Bounds.Width <= 60);
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);

    /// <summary>
    /// 项目功能页签切换（验收项：项目级 Tabs 正常工作）：默认 Map Editor 页
    /// （编辑器可见、其余页隐藏）；切到 Project Content 显示地图列表页、编辑器
    /// 整页退出布局；切回 Map Editor 画布恢复。非活动页不参与布局。
    /// </summary>
    [Fact]
    public Task ProjectTabSwitching_DefaultsToEditor_AndSwapsPageVisibility() =>
        _session.Value.Dispatch(() =>
        {
            var vm = CreateViewModel();
            var window = new ProjectWindow();
            try
            {
                window.DataContext = vm;
                window.Width = 1440;
                window.Height = 900;
                window.Show();
                Dispatcher.UIThread.RunJobs();

                var editor = window.EditorPage;
                var viewport = window.ViewportBorder;

                // 默认页 = Map Editor（地图是视觉中心）。
                Assert.Equal((int)ProjectWorkspaceTab.MapEditor, vm.SelectedProjectTabIndex);
                Assert.True(editor.IsVisible);
                Assert.True(viewport.IsEffectivelyVisible);
                Assert.True(vm.IsMapEditorActive);
                Assert.False(vm.IsProjectContentActive);

                // 切到 Project Content：内容页可见（列表在视觉树中生效），编辑器整页隐藏。
                vm.SelectedProjectTabIndex = (int)ProjectWorkspaceTab.ProjectContent;
                Dispatcher.UIThread.RunJobs();
                Assert.False(editor.IsVisible, "编辑器页在 Project Content 页下必须整体退出布局");
                Assert.False(viewport.IsEffectivelyVisible);
                Assert.True(vm.IsProjectContentActive);

                var mapList = window.FindControl<ListBox>("ProjectContentMapList");
                Assert.NotNull(mapList);
                Assert.True(mapList.IsVisible);

                // 切回 Map Editor：画布恢复。
                vm.SelectedProjectTabIndex = (int)ProjectWorkspaceTab.MapEditor;
                Dispatcher.UIThread.RunJobs();
                Assert.True(editor.IsVisible);
                Assert.True(viewport.IsEffectivelyVisible);
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);

    /// <summary>
    /// 多 Session Tab + 超长地图名（沿用 WP-30C-UI-TABS-01 验收项）：真实打开
    /// 6 张地图（含超长名），Session Tab 栏保持单行高度（溢出走自身横向滚动）、
    /// Tab 条目宽度有界（长名截断不撑破布局）、画布仍保持合理宽高。
    /// </summary>
    [Fact]
    public Task Layout_ManyTabsAndLongNames_TabBarStaysSingleRow_ViewportKeepsSpace() =>
        _session.Value.Dispatch(async () =>
        {
            var mapQuery = new FakeMapQueryService();
            var vm = CreateViewModel(mapQuery);

            for (var i = 1; i <= 6; i++)
            {
                var name = i % 2 == 0
                    ? $"超长地图名称测试第{i}号——这是一个非常非常长的地图显示名用于验收 Tab 栏截断行为"
                    : $"地图 {i}";
                var map = new MapSummary { MapId = Guid.NewGuid(), DisplayName = name };
                mapQuery.Maps.Add(map);
                await vm.OpenMapAsync(map, CancellationToken.None);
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

                // Session Tab 栏保持单行自然高度（不随 Tab 数量纵向增长）。
                Assert.True(tabBar.Bounds.Height <= 64,
                    $"6 个 Tab 时 Session Tab 栏高度 {tabBar.Bounds.Height:F0} 应保持单行（≤64）");

                // Tab 条目宽度有界：超长名称被截断，不把 Tab 撑出无限宽。
                var tabList = window.WorkspaceTabList;
                Assert.True(tabList.Items.Count == 6, "Session Tab 栏应承载全部 6 个打开的会话");
                var wideTabs = tabList.GetRealizedContainers()
                    .OfType<ListBoxItem>()
                    .Where(item => item.Bounds.Width > 280)
                    .ToList();
                Assert.Empty(wideTabs);

                // 画布仍占据主内容空间（该窗口尺寸下的既有下限 460）。
                Assert.True(viewport.Bounds.Height >= 460,
                    $"多 Tab + 长名下画布高度 {viewport.Bounds.Height:F0} 应 ≥ 460");
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);

    /// <summary>
    /// 窗口宽度最小值 1040 下画布与导航栏无横向溢出（不出现不必要的横向滚动）。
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
                    $"最小宽度下画布右缘 {viewportRight:F0} 溢出客户区 {clientWidth:F0}");
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);
}
