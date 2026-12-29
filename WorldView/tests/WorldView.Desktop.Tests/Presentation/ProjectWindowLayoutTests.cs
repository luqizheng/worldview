using System;
using System.IO;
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
using WorldView.Desktop.Settings;
using WorldView.Desktop.ViewModels;
using WorldView.Desktop.Views;
using Xunit;

namespace WorldView.Desktop.Tests.Presentation;

/// <summary>
/// WP-30C-UI-LAYOUT-03：项目工作区窗口「地图为核心」布局的结构与实测验收。
///
/// 布局契约（取代 WP-30C-UI-LAYOUT-02 的左导航栏两列布局）：
/// - 窗口根三行：0=项目栏（项目菜单 + 项目功能 Tabs + 快速打开，单行 ≤48px）
///   / 1=* =页面区 / 2=底部状态栏（紧凑单行）。独立左导航栏已删除——它与此前的
///   项目页签指向相同页面，属重复导航；应用级入口收进项目菜单。
/// - Map Editor 页内三行：0=Map Session Tabs（含「+」快速打开）/ 1=单行工具栏
///   / 2=* =画布（ViewportBorder，含加载/失败重试/空态三个覆盖层）；
///   任何子元素 Grid.Row 不得越界（守卫 LAYOUT-FIX-01 原缺陷）。
/// - 画布在验收分辨率（1440×900 / 1920×1080 / 2560×1440）下占据主要可用高度
///   （≥60% 客户区）且不被任何装饰行覆盖。
/// - 打开发起（engage）即聚焦编辑器页并显示画布加载覆盖层；失败显示诊断与
///   「重试」；空态显示下一步动作按钮。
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
    /// 第三列为该尺寸下画布高度保守下限。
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
    /// 结构守卫：根三行（项目栏/页面区*/状态栏）；编辑器页三行（Session Tabs/
    /// 工具栏/画布 *）；画布是 * 行且 MinHeight=180；画布 Panel 内含加载/失败/
    /// 空态三个覆盖层；任何子元素 Grid.Row 不越界；旧结构（左导航栏/关闭操作行）
    /// 不存在。
    /// </summary>
    [Fact]
    public Task XamlStructure_RowsAndColumns_MatchContract_AndViewportIsStarRow() =>
        _session.Value.Dispatch(() =>
        {
            var window = new ProjectWindow();
            var projectBar = window.ProjectBar;
            var editorPage = window.EditorPage;
            var viewportBorder = window.ViewportBorder;
            var tabBar = window.WorkspaceTabBar;
            var toolbar = window.MapToolbar;
            var statusBar = window.StatusBarRow;
            var projectTabs = window.ProjectTabList;

            // 根：三行；页面区（index 1）是 * 行；状态栏最后（index 2）。
            var root = (Grid)projectBar.Parent;
            Assert.Equal(3, root.RowDefinitions.Count);
            Assert.True(root.RowDefinitions[1].Height.GridUnitType == GridUnitType.Star,
                "页面区（index 1）必须是 * 行");
            Assert.Equal(0, Grid.GetRow(projectBar));
            // 页签列表在项目栏三列 Grid 的中列（左=项目菜单，右=快速打开）。
            Assert.Equal(1, Grid.GetColumn(projectTabs));
            Assert.Equal(2, Grid.GetRow(statusBar));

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

            // 画布 Panel 内三态覆盖层齐备（加载 / 失败重试 / 空态引导）。
            Assert.NotNull(window.FindControl<Control>("LoadingOverlay"));
            Assert.NotNull(window.FindControl<Control>("ErrorOverlay"));
            Assert.NotNull(window.FindControl<Control>("EmptyWorkspaceState"));

            // 旧布局结构已删除：独立左导航栏与关闭操作行不再存在。
            Assert.Null(window.FindControl<Control>("AppNavRail"));
            Assert.Null(window.FindControl<Control>("WorkspaceActionsRow"));
            Assert.Null(window.FindControl<Control>("CloseActionsRow"));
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
                var projectBar = window.ProjectBar;
                Assert.All(
                    new Control[] { viewport, tabBar, toolbar, statusBar, projectBar },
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

                // 3. 项目栏为单行紧凑高度（项目菜单+页签+快速打开同层，≤48px）。
                Assert.True(projectBar.Bounds.Height <= 48,
                    $"项目栏高度 {projectBar.Bounds.Height:F0} 应为单行紧凑（≤48）");

                // 4. 工具栏/Session Tab 栏/状态栏均为单行紧凑高度（不换行挤压画布）。
                Assert.True(tabBar.Bounds.Height <= 64,
                    $"Session Tab 栏高度 {tabBar.Bounds.Height:F0} 应为单行（≤64）");
                Assert.True(toolbar.Bounds.Height <= 64,
                    $"工具栏高度 {toolbar.Bounds.Height:F0} 应为单行（≤64）");
                Assert.True(statusBar.Bounds.Height <= 44,
                    $"状态栏高度 {statusBar.Bounds.Height:F0} 应为紧凑单行（≤44）");

                // 5. 画布宽度贯穿全部水平空间（无侧栏挤压）且高度显著大于装饰行。
                var viewportLeft = viewport.TranslatePoint(new Point(0, 0), window)?.X ?? -1;
                Assert.True(viewportLeft <= 30,
                    $"画布左缘 {viewportLeft:F0} 应贴近窗口左缘（无侧栏）");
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

    [Fact]
    public Task SettingsPage_BindsLowZoomControls_AndPersistsChanges() =>
        _session.Value.Dispatch(() =>
        {
            var root = Path.Combine(Path.GetTempPath(), "worldview-settings-ui-" + Guid.NewGuid().ToString("N"));
            try
            {
                var query = new FakeMapQueryService();
                var session = TestSessions.CreateReadySession();
                var settings = new AppSettingsService(new JsonAppSettingsStore(root));
                var vm = new ProjectWorkspaceViewModel(
                    session,
                    mapQuery: query,
                    contextResolver: new StubContextResolver(),
                    createMap: new CreateMapUseCase(session, new FakeMapCreationService(query)),
                    appSettings: settings);
                vm.SelectedProjectTabIndex = (int)ProjectWorkspaceTab.Settings;

                var window = new ProjectWindow();
                try
                {
                    window.DataContext = vm;
                    window.Width = 1440;
                    window.Height = 900;
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    var toggle = window.FindControl<CheckBox>("LowZoomPerformanceModeCheckBox");
                    var budget = window.FindControl<ComboBox>("LowZoomBudgetComboBox");
                    var status = window.FindControl<TextBlock>("SettingsStatusText");
                    Assert.NotNull(toggle);
                    Assert.NotNull(budget);
                    Assert.NotNull(status);
                    Assert.True(toggle!.IsEffectivelyVisible);
                    Assert.True(budget!.IsEffectivelyVisible);
                    Assert.False(toggle.IsChecked == true);
                    Assert.False(budget.IsEffectivelyEnabled);

                    toggle.IsChecked = true;
                    Dispatcher.UIThread.RunJobs();
                    Assert.True(vm.IsLowZoomPerformanceModeEnabled);
                    Assert.True(budget.IsEffectivelyEnabled);

                    budget.SelectedItem = vm.LowZoomBudgetOptions.Single(option => option.MaxDrawItems == 20_000);
                    Dispatcher.UIThread.RunJobs();
                    Assert.Equal(20_000, settings.LowZoomMaxDrawItems);
                    Assert.Contains("重新打开地图后生效", status!.Text);

                    var persisted = new JsonAppSettingsStore(root).Load();
                    Assert.True(persisted.LowZoomPerformanceModeEnabled);
                    Assert.Equal(20_000, persisted.LowZoomMaxDrawItems);
                }
                finally
                {
                    window.Close();
                }
            }
            finally
            {
                if (Directory.Exists(root))
                    Directory.Delete(root, recursive: true);
            }
        }, CancellationToken.None);

    /// <summary>
    /// 打开反馈三处可见（WP-30C-UI-LAYOUT-03，修复 LAYOUT-02 的隐形加载缺陷）：
    /// 打开发起（gated 在途）即——活动页已切到 Map Editor、画布加载覆盖层可见
    /// （含目标地图名）、工具栏整条禁用；放行后覆盖层消失、工具栏恢复。
    /// </summary>
    [Fact]
    public Task LoadingOverlay_VisibleAtEngage_EditorPageFocused_ToolbarDisabled_UntilDone() =>
        _session.Value.Dispatch(async () =>
        {
            var session = TestSessions.CreateReadySession();
            var mapQuery = new FakeMapQueryService();
            var resolver = new GatedWorkspaceContextResolver();
            var vm = new ProjectWorkspaceViewModel(
                session,
                mapQuery: mapQuery,
                contextResolver: resolver,
                createMap: new CreateMapUseCase(session, new FakeMapCreationService(mapQuery)));
            var map = new MapSummary { MapId = Guid.NewGuid(), DisplayName = "加载反馈验收" };
            mapQuery.Maps.Add(map);
            vm.SelectedProjectTabIndex = (int)ProjectWorkspaceTab.ProjectContent;

            var window = new ProjectWindow();
            try
            {
                window.DataContext = vm;
                window.Width = 1440;
                window.Height = 900;
                window.Show();
                Dispatcher.UIThread.RunJobs();

                // 打开发起（不等待）：engage 即可见三处反馈。
                var open = vm.OpenMapAsync(map, CancellationToken.None);
                Dispatcher.UIThread.RunJobs();

                Assert.True(vm.IsOpeningMap);
                Assert.Equal((int)ProjectWorkspaceTab.MapEditor, vm.SelectedProjectTabIndex);
                Assert.True(window.EditorPage.IsVisible, "打开发起即须聚焦编辑器页");

                var overlay = window.FindControl<Control>("LoadingOverlay");
                Assert.NotNull(overlay);
                Assert.True(overlay.IsVisible, "画布加载覆盖层必须在打开发起时可见");

                var toolbar = window.MapToolbar;
                Assert.False(toolbar.IsEffectivelyEnabled, "Loading 在途工具栏必须禁用");

                // 放行：打开完成，覆盖层消失、工具栏恢复。
                resolver.Release();
                await open;
                Dispatcher.UIThread.RunJobs();
                Assert.False(vm.IsOpeningMap);
                Assert.False(overlay.IsVisible);
                Assert.True(toolbar.IsEffectivelyEnabled);
                Assert.Equal(1, vm.Workspaces.Count);
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);

    /// <summary>
    /// 失败覆盖层（WP-30C-UI-LAYOUT-03）：打开失败 → 画布显示诊断与「重试」；
    /// 修正依赖后重试成功 → 覆盖层消失、工作区打开。
    /// </summary>
    [Fact]
    public Task ErrorOverlay_ShowsDiagnosticOnFailure_AndRetrySucceedsAfterDependencyFixed() =>
        _session.Value.Dispatch(async () =>
        {
            var session = TestSessions.CreateReadySession();
            var mapQuery = new FakeMapQueryService();
            var resolver = new FakeWorkspaceContextResolver { Succeed = false };
            var vm = new ProjectWorkspaceViewModel(
                session,
                mapQuery: mapQuery,
                contextResolver: resolver,
                createMap: new CreateMapUseCase(session, new FakeMapCreationService(mapQuery)));
            var map = new MapSummary { MapId = Guid.NewGuid(), DisplayName = "失败重试验收" };
            mapQuery.Maps.Add(map);

            var window = new ProjectWindow();
            try
            {
                window.DataContext = vm;
                window.Width = 1440;
                window.Height = 900;
                window.Show();
                Dispatcher.UIThread.RunJobs();

                // 第一次打开：解析失败 → Failed 态 + 诊断可见。
                await vm.OpenMapAsync(map, CancellationToken.None);
                Assert.True(vm.IsOpenMapFailed);
                Assert.NotNull(vm.OpenMapFailureText);
                Assert.Contains("解析未通过", vm.OpenMapFailureText, StringComparison.Ordinal);
                Assert.True(vm.ShowEmptyWorkspaceState == false);

                var errorOverlay = window.FindControl<Control>("ErrorOverlay");
                var loadingOverlay = window.FindControl<Control>("LoadingOverlay");
                Assert.NotNull(errorOverlay);
                Assert.True(errorOverlay.IsVisible, "失败后画布必须显示失败覆盖层");
                Assert.False(loadingOverlay!.IsVisible, "失败态不得显示加载覆盖层");

                // 修正依赖后重试：成功、覆盖层消失。
                resolver.Succeed = true;
                await vm.RetryLastOpenMapAsync(CancellationToken.None);
                Dispatcher.UIThread.RunJobs();
                Assert.False(vm.IsOpenMapFailed);
                Assert.Null(vm.OpenMapFailureText);
                Assert.False(errorOverlay.IsVisible);
                Assert.Equal(1, vm.Workspaces.Count);
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);

    /// <summary>
    /// 多 Session Tab + 超长地图名（沿用 WP-30C-UI-TABS-01 验收项）：Session Tab 栏
    /// 保持单行高度、Tab 条目宽度有界、画布仍保持合理宽高。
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

                Assert.True(tabBar.Bounds.Height <= 64,
                    $"6 个 Tab 时 Session Tab 栏高度 {tabBar.Bounds.Height:F0} 应保持单行（≤64）");

                var tabList = window.WorkspaceTabList;
                Assert.True(tabList.Items.Count == 6, "Session Tab 栏应承载全部 6 个打开的会话");
                var wideTabs = tabList.GetRealizedContainers()
                    .OfType<ListBoxItem>()
                    .Where(item => item.Bounds.Width > 280)
                    .ToList();
                Assert.Empty(wideTabs);

                Assert.True(viewport.Bounds.Height >= 460,
                    $"多 Tab + 长名下画布高度 {viewport.Bounds.Height:F0} 应 ≥ 460");
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);

    /// <summary>
    /// 窗口宽度最小值 1040 下画布无横向溢出（不出现不必要的横向滚动）。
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
