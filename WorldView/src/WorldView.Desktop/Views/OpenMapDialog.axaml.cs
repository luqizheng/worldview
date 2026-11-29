using System;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using WorldView.Application.Abstractions;
using WorldView.Desktop.ViewModels;

namespace WorldView.Desktop.Views;

/// <summary>
/// 「打开地图」对话框（WP-30C-UI-LAYOUT-03 快速打开）：搜索 + 选中 + 收尾。
/// 不执行任何打开动作——以选中的 <see cref="MapSummary"/> 作为 ShowDialog 结果
/// 返回给调用方，由窗口层交给 VM 唯一打开编排。Enter / 双击条目 = 确认，
/// Esc / 取消 = 关闭（结果为 null）。
/// </summary>
public partial class OpenMapDialog : Window
{
    public OpenMapDialog()
    {
        InitializeComponent();
        KeyDown += OnDialogKeyDown;
        // 打开即聚焦搜索框；无过滤时默认选中第一项（Enter 直接打开）。
        Opened += (_, _) =>
        {
            FilterBox.Focus();
            if (DataContext is OpenMapDialogViewModel vm && vm.SelectedMap is null
                && vm.FilteredMaps.Count > 0)
            {
                vm.SelectedMap = vm.FilteredMaps[0];
            }
        };
    }

    public OpenMapDialog(OpenMapDialogViewModel viewModel) : this()
    {
        DataContext = viewModel;
    }

    private void OnDialogKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Return)
        {
            Confirm();
            e.Handled = true;
        }
    }

    private void OnMapListDoubleTapped(object? sender, TappedEventArgs e)
    {
        e.Handled = true;
        Confirm();
    }

    private void OnConfirmClick(object? sender, RoutedEventArgs e) => Confirm();

    private void OnCancelClick(object? sender, RoutedEventArgs e) => Close(null);

    /// <summary>以选中地图收尾；无选中（列表空/未选）时保持对话框打开。</summary>
    private void Confirm()
    {
        if (DataContext is OpenMapDialogViewModel { SelectedMap: { } map })
        {
            Close(map);
        }
    }
}
