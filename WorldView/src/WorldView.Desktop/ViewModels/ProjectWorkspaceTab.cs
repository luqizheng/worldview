namespace WorldView.Desktop.ViewModels;

/// <summary>
/// 项目工作区顶部功能页（WP-30C-UI-LAYOUT-02）。活动页身份是桌面 Presentation
/// 状态（<see cref="ProjectWorkspaceViewModel.SelectedProjectTabIndex"/>），
/// 不进 Core Domain；页签顺序固定：Overview → Project Content → Map Editor
/// → Tasks → Risks → Settings。
/// </summary>
public enum ProjectWorkspaceTab
{
    /// <summary>项目概要（现有身份/列表数据的只读摘要）。</summary>
    Overview = 0,

    /// <summary>项目内容（地图列表；双击地图条目打开/切换编辑器页签）。</summary>
    ProjectContent = 1,

    /// <summary>地图编辑器（Map Session Tabs + 工具栏 + 视口画布；默认页）。</summary>
    MapEditor = 2,

    /// <summary>任务（尚未实现，功能页占位，不模拟数据）。</summary>
    Tasks = 3,

    /// <summary>风险（尚未实现，功能页占位，不模拟数据）。</summary>
    Risks = 4,

    /// <summary>设置（尚未实现，功能页占位，不模拟数据）。</summary>
    Settings = 5,
}

/// <summary>
/// 项目功能页签条目（显示名载体；独立 record 以支持 XAML 编译绑定
/// <c>x:DataType</c>，字符串直接 <c>{Binding}</c> 在编译绑定默认开启时不可用）。
/// </summary>
public sealed record ProjectTabItem(string Name);

