using Avalonia;
using Avalonia.Headless;

[assembly: AvaloniaTestApplication(typeof(WorldView.Desktop.Tests.Testing.HeadlessTestAppBuilder))]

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
            .UseHeadless(new AvaloniaHeadlessPlatformOptions());
}

/// <summary>最小测试 Application：headless 平台下不创建任何生产窗口。</summary>
public sealed class HeadlessTestApp : Avalonia.Application
{
    public override void Initialize()
    {
        // 无 XAML、无主题：被测 MapViewportControl 不依赖主题资源。
    }
}
