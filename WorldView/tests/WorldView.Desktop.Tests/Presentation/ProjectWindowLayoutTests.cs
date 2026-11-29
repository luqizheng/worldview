using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using WorldView.Desktop.Views;
using Xunit;

namespace WorldView.Desktop.Tests.Presentation;

/// <summary>
/// WP-30C-UI-LAYOUT-FIX-01：项目工作区窗口纵向布局的结构与实测验收。
///
/// 修复前的缺陷（结构层，非渲染层）：
/// 1. 工作区卡片 Grid 只声明 4 行（Auto,*,Auto,Auto），但"关闭所选工作区/关闭项目"
///    操作行引用 Grid.Row=4 —— 越界子元素与地图视口行挤在同一绘制区域；
/// 2. "已打开的工作区"列表占据 * 行，地图视口被压进 Auto 行（仅 MinHeight=220），
///    1446×958 窗口下地图只剩底部一小条。
///
/// 修复后契约（这些测试同时是回归防线）：
/// - 卡片五行显式声明，任何子元素的 Grid.Row 都不得越界（守卫原缺陷）；
/// - 视口行必须是 * 行（吃剩余空间），工作区列表 Auto 行以 MaxHeight 封顶；
/// - 任何窗口尺寸下操作行与视口矩形不相交（按钮永不覆盖地图）；
/// - 视口高度随窗口高度线性跟随（Auto 行集合不变时 Δ视口 = Δ窗口）；
/// - 窗口底部状态栏与视口矩形不相交。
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
    /// 结构守卫（原缺陷根因）：卡片 Grid 显式声明 5 行；视口行是 * 行；
    /// 关闭操作行 Grid.Row=4 在声明范围内；工作区列表 MaxHeight 封顶。
    /// </summary>
    [Fact]
    public Task XamlStructure_WorkspaceCardGrid_DeclaredRowsMatchChildrenAndViewportIsStarRow() =>
        _session.Value.Dispatch(() =>
        {
            var window = new ProjectWindow();
            var viewportBorder = window.ViewportBorder;
            var closeActions = window.CloseActionsRow;
            var demoActions = window.WorkspaceActionsRow;
            var workspaceList = window.OpenWorkspaceList;

            var grid = viewportBorder.Parent as Grid
                ?? throw new InvalidOperationException("ViewportBorder 的父级应为工作区卡片 Grid。");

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

            Assert.Equal(4, Grid.GetRow(closeActions));
            Assert.Equal(2, Grid.GetRow(demoActions));
            Assert.Equal(1, Grid.GetRow(workspaceList));
            Assert.Equal(200, workspaceList.MaxHeight);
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
                var workspaceList = window.OpenWorkspaceList;
                Assert.All(
                    new Control[] { viewport, closeActions, demoActions, statusBar, workspaceList },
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

                // 4. 视口是卡片内的主内容区：高于工作区列表与任一操作行。
                Assert.True(viewport.Bounds.Height >= workspaceList.Bounds.Height,
                    "视口高度应不小于已打开工作区列表高度");
                Assert.True(viewport.Bounds.Height > closeActions.Bounds.Height,
                    "视口高度应显著大于操作行高度");

                // 5. 工作区列表以必要高度呈现（MaxHeight=200 封顶，不侵占主内容空间）。
                Assert.True(workspaceList.Bounds.Height <= 200.5,
                    $"工作区列表高度 {workspaceList.Bounds.Height:F0} 应被 MaxHeight=200 封顶");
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
