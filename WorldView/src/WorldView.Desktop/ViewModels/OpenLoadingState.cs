namespace WorldView.Desktop.ViewModels;

/// <summary>
/// WP-30C-UI-TABS-01：打开流程的 Presentation 层加载状态机（不进 Core Domain）。
/// 单机桌面应用的单一在途打开策略：同一时刻至多一个打开在途；防重复的权威手段是
/// 命令入口处的状态检查（<c>OpenMapAsync</c> / <c>OpenProjectPackageAsync</c>），
/// 按钮禁用只是可见性呈现，不承担正确性。
///
/// 状态迁移（两个 ViewModel 各自持有一台实例，语义一致）：
/// - Idle → Opening*：入口守卫通过后同步置位（首个 await 之前，测试可确定性观察）；
/// - Opening* → Idle：成功 / 取消（取消不是失败，直接回到可重试的空闲态）；
/// - Opening* → Failed：打开异常（错误已写入状态文本；Failed 不禁用任何入口，
///   下一次打开直接回到 Opening*，满足"失败后允许重新尝试"）；
/// - 任何路径都不允许停留在 Opening*：方法级 try/finally 兜底（异常后按钮永不永久禁用）。
/// </summary>
public enum OpenLoadingState
{
    /// <summary>空闲（或上一次取消后的可重试空闲态）。</summary>
    Idle,

    /// <summary>正在打开项目（StartViewModel）。</summary>
    OpeningProject,

    /// <summary>正在打开地图（ProjectWorkspaceViewModel）。</summary>
    OpeningMap,

    /// <summary>最近一次打开失败（仅呈现意义：入口全部恢复可用，可立即重试）。</summary>
    Failed,
}
