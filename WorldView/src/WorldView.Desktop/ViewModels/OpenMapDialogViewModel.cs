using System;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using WorldView.Application.Abstractions;

namespace WorldView.Desktop.ViewModels;

/// <summary>
/// 「打开地图」对话框 ViewModel（WP-30C-UI-LAYOUT-03 快速打开；Ctrl+P / Session
/// Tab 栏「+」/ 空态按钮共用）。只做名称过滤与选中承载，不做任何打开动作——
/// 对话框以选中地图收尾，真正的打开由窗口层交给
/// <see cref="ProjectWorkspaceViewModel.OpenMapAsync(WorldView.Application.Abstractions.MapSummary,
/// System.Threading.CancellationToken)"/> 唯一编排（Loading 守卫、会话去重全部一致）。
/// </summary>
public partial class OpenMapDialogViewModel : ObservableObject
{
    private readonly IReadOnlyList<MapSummary> _maps;

    public OpenMapDialogViewModel(IReadOnlyList<MapSummary> maps)
    {
        ArgumentNullException.ThrowIfNull(maps);
        _maps = maps;
        ApplyFilter();
    }

    /// <summary>过滤后的地图列表（对话框列表绑定目标）。</summary>
    public ObservableCollection<MapSummary> FilteredMaps { get; } = new();

    /// <summary>过滤框文本（空 = 全部地图）。</summary>
    [ObservableProperty]
    private string _filterText = string.Empty;

    /// <summary>列表当前选中地图（「打开」的收尾结果）。</summary>
    [ObservableProperty]
    private MapSummary? _selectedMap;

    /// <summary>项目地图总数（与过滤无关，对话框底部计数用）。</summary>
    public int TotalCount => _maps.Count;

    partial void OnFilterTextChanged(string value) => ApplyFilter();

    /// <summary>重新应用过滤：名称包含匹配，大小写不敏感（对中文无副作用）。</summary>
    private void ApplyFilter()
    {
        FilteredMaps.Clear();
        foreach (var map in _maps.Where(m =>
            m.DisplayName?.Contains(FilterText, StringComparison.OrdinalIgnoreCase) == true))
        {
            FilteredMaps.Add(map);
        }
    }
}
