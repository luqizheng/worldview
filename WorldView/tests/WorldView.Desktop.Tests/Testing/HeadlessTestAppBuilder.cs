using Avalonia;
using Avalonia.Headless;
using Xunit;

[assembly: AvaloniaTestApplication(typeof(WorldView.Desktop.Tests.Testing.HeadlessTestAppBuilder))]

// Headless 平台初始化（DefaultRenderLoop / Compositor 构造）非线程安全：
// 并行测试并发进入 HeadlessUnitTestSession.EnsureIsolatedApplication 会抛
// "The calling thread cannot access this object"（Windows Release CI 实测）。
// 本程序集全部测试开销在亚秒级，禁用并行化没有可测的成本。
[assembly: Xunit.v3.ParallelizationAttribute(Mode = Xunit.Sdk.ParallelMode.None)]

namespace WorldView.Desktop.Tests.Testing;

/// <summary>
/// Avalonia Headless 测试应用装配（WP-30C GUI 验收）：
/// 不复用生产 <c>WorldView.Desktop.App</c>——其
/// <c>OnFrameworkInitializationCompleted</c> 在桌面 lifetime 下会构造
/// <c>StartWindow</c>（依赖组合根 <c>App.Services</c>），headless 测试
/// 不需要也不应触碰启动面。这里使用最小 Application：无 XAML、无主题、无窗口，
/// 仅注册 Headless 平台（无窗口管理器依赖，可在 Windows/macOS/Linux 测试程序集中
/// 以相同方式驱动真实输入管线）。
/// </summary>
public static class HeadlessTestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<HeadlessTestApp>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions())
            // PRA-04: every Desktop test runs with the same pinned map-label font set and
            // deterministic fallback chain as production (Inter + embedded Noto CJK/Arabic).
            .WithInterFont()
            .With(WorldView.Desktop.Rendering.Text.PinnedMapFonts.CreateFontManagerOptions())
            .AfterSetup(_ => WorldView.Desktop.Rendering.Text.PinnedMapFonts.EnsureCollectionsRegistered());
}

/// <summary>最小测试 Application：headless 平台下不创建任何生产窗口。</summary>
public sealed class HeadlessTestApp : Avalonia.Application
{
    public override void Initialize()
    {
        // 无 XAML、无主题：被测 MapViewportControl 不依赖主题资源。
    }
}
