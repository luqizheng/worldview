using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace WorldView.Desktop.Views;

/// <summary>
/// WP-30C-UI-TABS-01：轻量连续旋转加载图标（打开项目 / 打开地图共用）。
/// 结构与动画定义见 <see cref="LoadingSpinner.axaml"/>；本控件无状态、无事件，
/// 可见性由使用方的 <c>IsVisible</c> 绑定驱动。
/// </summary>
public partial class LoadingSpinner : UserControl
{
    public LoadingSpinner()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
