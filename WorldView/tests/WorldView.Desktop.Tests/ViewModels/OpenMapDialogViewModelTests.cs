using System;
using System.Linq;
using WorldView.Application.Abstractions;
using WorldView.Desktop.ViewModels;
using Xunit;

namespace WorldView.Desktop.Tests.ViewModels;

/// <summary>
/// WP-30C-UI-LAYOUT-03：「打开地图」对话框 ViewModel——名称过滤（大小写不敏感
/// 包含匹配；空过滤 = 全部）与选中承载。对话框不做打开动作（收尾交给唯一打开编排）。
/// </summary>
public class OpenMapDialogViewModelTests
{
    private static IReadOnlyList<MapSummary> SampleMaps() => new[]
    {
        new MapSummary { MapId = Guid.NewGuid(), DisplayName = "世界地图" },
        new MapSummary { MapId = Guid.NewGuid(), DisplayName = "Eastern Realm" },
        new MapSummary { MapId = Guid.NewGuid(), DisplayName = "以太之城" },
    };

    [Fact]
    public void EmptyFilter_ShowsAllMaps_KeepsOrder()
    {
        var maps = SampleMaps();
        var vm = new OpenMapDialogViewModel(maps);

        Assert.Equal(string.Empty, vm.FilterText);
        Assert.Equal(3, vm.FilteredMaps.Count);
        Assert.Equal(3, vm.TotalCount);
        Assert.True(maps.Select(m => m.MapId)
            .SequenceEqual(vm.FilteredMaps.Select(m => m.MapId)));
    }

    [Fact]
    public void Filter_NarrowsByName_CaseInsensitive()
    {
        var maps = SampleMaps();
        var vm = new OpenMapDialogViewModel(maps);

        vm.FilterText = "eastern";
        var filteredIds = vm.FilteredMaps.Select(m => m.MapId).ToList();
        Assert.Single(filteredIds);
        Assert.Equal(maps[1].MapId, filteredIds[0]);

        vm.FilterText = "之";
        Assert.Single(vm.FilteredMaps);
        Assert.Equal(maps[2].MapId, vm.FilteredMaps[0].MapId);
    }

    [Fact]
    public void Filter_NoMatch_ShowsEmptyList_SelectionRemainsCallerManaged()
    {
        var vm = new OpenMapDialogViewModel(SampleMaps());

        vm.FilterText = "不存在的地图";
        Assert.Empty(vm.FilteredMaps);

        var first = vm.FilteredMaps; // 引用稳定：清空/重填不更换集合实例。
        vm.FilterText = string.Empty;
        Assert.Equal(3, first.Count);
    }
}
