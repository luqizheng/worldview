namespace WorldView.Desktop.ViewModels;

/// <summary>
/// WP-30C-UI-TABS-01：打开流程的 Presentation 层加载状态机（不进 Core Domain）。
/// 单机桌面应用的单一在途操作策略：同一时刻至多一个在途操作（创建项目或打开项目）；
/// 防重复的权威手段是命令入口处的状态检查（<c>OpenMapAsync</c> / <c>OpenProjectPackageAsync</c> /
/// <c>CreateProjectAsync</c>），按钮禁用只是可见性呈现，不承担正确性。
///
/// 状态迁移（两个 ViewModel 各自持有一台实例，语义一致）：
/// - Idle → Creating/Opening*：入口守卫通过后同步置位（首个 await 之前，测试可确定性观察）；
/// - CreatingProject → OpeningProject：创建成功后的无缝衔接（WP-30C-REVIEW-FIX-01）——
///   "创建项目包 → 打开该项目包"是一个完整的在途操作，互斥权在阶段切换时从不释放；
/// - Creating/Opening* → Idle：成功 / 取消（取消不是失败，直接回到可重试的空闲态）；
/// - Creating/Opening* → Failed：操作失败或异常（错误已写入状态文本；Failed 不禁用任何入口，
///   下一次操作直接回到 Creating/Opening*，满足"失败后允许重新尝试"）；
/// - 任何路径都不允许停留在 Creating/Opening*：方法级 try/finally 兜底（异常后按钮永不永久禁用）。
/// </summary>
public enum OpenLoadingState
{
    /// <summary>空闲（或上一次取消后的可重试空闲态）。</summary>
    Idle,

    /// <summary>正在创建项目包（StartViewModel；创建成功后无缝转入 OpeningProject，
    /// 创建→打开共享同一互斥权，WP-30C-REVIEW-FIX-01）。</summary>
    CreatingProject,

    /// <summary>正在打开项目（StartViewModel）。</summary>
    OpeningProject,

    /// <summary>正在打开地图（ProjectWorkspaceViewModel）。</summary>
    OpeningMap,

    /// <summary>最近一次打开失败（仅呈现意义：入口全部恢复可用，可立即重试）。</summary>
    Failed,
}
