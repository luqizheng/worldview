# PRA-05 维护者只读复核（钉定 `eb9a288c`）

> **性质说明**：本报告由实现维护者在钉定提交上只读复核生成，**不是独立第三方审查**，不构成独立审查通过、参数冻结或生产验收。独立审查仍需由未参与实现的审查者执行。

## 1. 复核基线

| 项 | 值 |
|---|---|
| 仓库 | `C:\projects\worldview` (`luqizheng/worldview`) |
| 分支 | `master` |
| 钉定提交 | `eb9a288c8c78a353c8d913190575f18d9746b1ad` |
| 工作区 | 复核时干净（无未提交修改） |
| 复核范围 | PRA-05 可见集 v2（标签预留额度、部分选择、under-budget 子集查询、设置页接入、标签过滤与缓存身份）及现有验证证据 |

复核期间未修改生产代码、测试或提交历史；仅新增本报告文件。

## 2. 结论

**Verdict：APPROVED_WITH_FOLLOW_UP（仅维护者只读复核，不等于独立审查通过）**

未发现阻断级（P0/P1/P2）正确性缺陷。设计边界、确定性选择、标签过滤、identity 默认路径与设置页持久化行为与实现报告/参数决策一致；发现 3 项 P3 级跟进项，不阻塞进入独立审查，但建议在独立审查前或随后处理。

现有证据边界仍然成立：预算数值未冻结、默认运行时为 identity、真实窗口 500k 低缩放截图未完成、authored dense-city 延后、独立审查未执行。

## 3. Findings

### P3-01 设置文件允许非选项预算值，导致 UI 显示与实际策略不一致

- **位置**：
  - `WorldView/src/WorldView.Desktop/Settings/JsonAppSettingsStore.cs:45-48`：`LowZoomMaxDrawItems` 只校验 `>= 1` 即接受任意正整数。
  - `WorldView/src/WorldView.Desktop/Settings/AppSettingsService.cs:43-48`：`EffectiveVisibleSetPolicy` 直接使用该原始值。
  - `WorldView/src/WorldView.Desktop/ViewModels/ProjectWorkspaceViewModel.cs:750-757`：下拉框只匹配 `50,000` / `20,000` 两个选项，匹配不到时回退显示 `50,000`。
- **触发条件**：用户手工编辑 `%LOCALAPPDATA%/WorldView/preferences/app-settings.json`，或历史/未来版本写入了不在当前 `BudgetOptions` 中的合法正整数（例如 `LowZoomMaxDrawItems = 1234`）。
- **影响**：设置页显示 `50,000（推荐，保留细节最多）`，但重新打开地图时实际生效的 `OverviewVisibleSetPolicy.MaxDrawItems` 是 `1234`；用户无法从界面得知真实预算，且再次切换下拉框可能覆盖该值。
- **修复建议**：在 `JsonAppSettingsStore.Load` 中把预算规范化为受支持选项（不在 `AppSettingsService.BudgetOptions` 内则回退默认值），或在 ViewModel 中显式展示“自定义预算”；补充加载非选项值的测试。
- **现有测试**：`AppSettingsTests` 覆盖默认值、持久化往返、损坏文件回退与环境变量优先级，未覆盖“合法 JSON 但预算值不在选项列表”。

### P3-02 `SelectTopK` 分区路径缺少精确结果断言

- **位置**：
  - `WorldView/src/WorldView.Presentation/Scene/Preparation/PreparedSceneContent.cs:659-743`（`SelectTopK` / `MedianOfThree` / `Swap`）。
  - `WorldView/tests/WorldView.Presentation.Tests/Scene/Pra05CoreContractTests.cs:282-305` 旧选择测试候选数仅 5，会直接走 `right - left < 32` 的全排序回退分支，不执行分区路径。
  - `Pra05CoreContractTests.cs:363-404` 的标签预留测试候选数为 120，确实会进入分区路径，但只断言“选中 50 项中恰有 5 个带标签点”，没有断言剩余 45 个无标签非点的具体 extent/ordinal 选择顺序。
- **触发条件**：可见候选数超过 32 且选择预算小于候选数时，`SelectTopK` 走 median-of-three + Lomuto 分区路径。
- **影响**：当前实现对 500k 复核图做过一次性 SHA-256 字节一致性比对（4 张图一致，见实现报告 §27），但该等价性没有固化为自动化测试；后续修改分区/回退逻辑时，选择顺序回归可能只被性能 sweep 或人工图片比对发现。
- **修复建议**：新增确定性测试：构造 >32 个带不同 extent 的非点与点（其中若干带标签）、预算取候选数的一半左右，使用完整排序参考实现计算期望的选中对象集合/顺序，断言 `DrawItems` 与 `VisibleLabelSourceIds` 与参考结果一致。

### P3-03 `OverviewVisibleSetPolicy.IdentityKey` 未包含标签预留比例常量

- **位置**：`WorldView/src/WorldView.Presentation/Scene/Preparation/PreparedSceneContent.cs:52,67-68`。
- **触发条件**：未来只修改 `ReservedLabelBudgetFraction`（例如从 `0.10` 改为 `0.05`）而忘记同步升级 `PolicyVersion`。
- **影响**：`ChunkSceneCacheKey` 与 `VisibleLabelFilterIdentity` 会继续使用旧策略键，已缓存的 chunk 产品/标签布局可能被错误复用。
- **修复建议**：把预留比例以 invariant 文本加入 `IdentityKey`（如 `:labelReserve=0.10`），或在策略构造/常量旁加显式版本约束测试，确保比例变化必然改变缓存身份。
- **说明**：当前 v2 的 `PolicyVersion` 已包含预留规则，现有证据 JSON 的 `policyKey` 与实现一致，因此不是当前缺陷。

## 4. 已核验的重点项（未发现问题）

- **默认路径不变**：`OverviewVisibleSetPolicy` 为 null 时仍走 `QueryWithLargeFeaturesForPolicy` 与 `NonLargeChunkCandidateQuery`；identity 路径未受 v2 选择/查询优化影响。
- **确定性**：选择键只依赖 `IsPoint`、世界坐标 `RenderBounds` 最大边长与候选 ordinal，不含时间、随机数、字典遍历顺序或 DPI/RenderScaling；`IndexKey` 无 zoom 阈值。
- **部分选择等价性**：两阶段均为“标签取前 quota，压缩未选键后取前 budget-quota”，最后按 ordinal 升序归位；`k==1`、`k>=count`、小区间 `<32` 与最坏深度回退均有明确分支。
- **标签一致性**：仅在 `VisibleSetSuppressedCount > 0` 时构造 `VisibleLabelSourceIds`；`MapLabelRenderPipeline` 在布局前过滤候选，`ViewportLayoutCacheKey` 末位包含 `VisibleLabelFilterIdentity`，帧快照保留全局标签指纹。
- **缓存隔离**：`ChunkSceneCacheKey` 包含 `VisibleSetPolicyKey`；`FragmentCacheKey` 不含可见集策略但片段内容只依赖 item/address/LOD，共享安全。
- **under-budget 子集查询**：可见集策略启用且候选未超预算时，chunk 批次使用 `SelectedNonLargeQuery` 构建当前候选子集索引；Large Feature 仍由 `selectedCandidates` 统一收集并在 draw batch 生成 viewport-scoped fragment，命中与渲染只消费 `DrawItems`。
- **设置生效语义**：设置页写入 JSON，`CreateEffectivePreparedConfig` 仅在新建 viewport binding/重新打开地图时读取，符合“重新打开地图后生效”文案；合法 `WV_PRA05_VISIBLE_SET_BUDGET` 优先于设置页，非法值回退设置页；`WV_PRA05_PREPARED_RUNTIME=0` 回退 legacy。
- **证据对应**：`PRA-05-OVERVIEW-VISIBLE-SET-EVIDENCE-v0.1.json`（`generatedAtUtc = 2026-12-29T15:33:26.4952127+00:00`）中 500k 标签候选 `500/1000/2000/5000`、最多绘制 `162/209/243/266`、prepMax `147.1/150.8/251.7/425.4 ms` 与实现报告 §26/§27 一致；4 张 500k headless 复核 PNG SHA-256 与复核前一致。

## 5. 建议下一步

1. 处理 P3-01～P3-03 后再安排独立第三方审查（或作为独立审查的已知跟进项）。
2. 独立审查通过后，再决定是否默认开启低缩放大图性能模式及冻结预算数值。
3. 真实窗口低缩放验收仍需可打开的大规模 `.wvproject` 夹具路径；当前不阻塞代码独立审查，但不能据此宣称生产验收完成。

## 6. 跟进处理状态（2026-12-29，非独立复审）

复核报告钉定对象为 `eb9a288c`；以下 3 项 P3 已由维护者在后续提交 `67cc1e2f` 中修复，不改变本报告对 `eb9a288c` 的历史结论，也不构成独立审查通过。

- **P3-01 已修复**：`AppSettingsService` 新增 `IsSupportedBudget`；`JsonAppSettingsStore.Load` 将不在 `BudgetOptions` 中的预算规范化为默认 `50,000`；`SetLowZoomMaxDrawItems` 拒绝不受支持值并抛 `ArgumentOutOfRangeException`。`AppSettingsTests` 新增 `JsonStore_NormalizesUnsupportedBudgetToDefault`、`Service_RejectsUnsupportedBudget`（该类 5 条通过），设置页显示与实际策略一致。
- **P3-02 已修复**：`Pra05CoreContractTests` 新增 `OverviewVisibleSet_PartialSelection_MatchesFullSortReference_ForLargeCandidateSet`：80 个候选（60 个带标签源、不同 extent 的非点 + 点）超过 `SelectTopK` 的 32 项排序阈值，预算 `1/5/25/50` 下与完整排序参考实现精确对照 `DrawItems` 的 `ItemId` 集合及 `VisibleLabelSourceIds`（Core 35 条通过）。
- **P3-03 已修复**：`OverviewVisibleSetPolicy.IdentityKey` 改为 `{PolicyVersion}:max={MaxDrawItems}:labelReserve={ReservedLabelBudgetFraction:0.00}`，当前为 `pra05-overview-visible-set-v2:max=<budget>:labelReserve=0.10`；同步更新设计 §3.1/§3.4 与 sweep 证据 `generatedAtUtc = 2026-12-29T15:48:03.1638500+00:00`（500k 标签候选 `500/1000/2000/5000`、最多绘制 `162/209/243/266` 不变，prepMax `146.2/182.5/242.7/418.9 ms`、选择最大 `113.0/116.0/107.2/168.5 ms`）。
- **验证**：全量 Debug `2,502` 通过 / 0 失败（Desktop `588`、Presentation `508`、Domain `784`、Infrastructure `422`、Application `200`）；全量 Release `2,498` 通过 / 0 失败（Desktop `584`、Presentation `508`、Domain `784`、Infrastructure `422`、Application `200`）。详见实现报告 §28。
- **仍未完成**：独立第三方审查、500k 真实窗口低缩放截图、预算数值冻结与默认运行时开启；本跟进仅清理复核发现的 3 项 P3，不改变 `APPROVED_WITH_FOLLOW_UP` 的维护者预审定位。
