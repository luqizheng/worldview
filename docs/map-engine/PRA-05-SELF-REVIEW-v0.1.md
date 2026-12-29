# PRA-05 V1 自审与 Gate 核对报告 v0.1（单维护者，不构成独立审查）

状态：**SELF-REVIEWED / COMMENTED — NOT INDEPENDENT APPROVAL**
基线：`master @ de0b416e`（含 `50c6e699` Prepared 运行时接入、`4c70e207` 渲染器 scratch SKPath 复用、`de0b416e` 真实窗口冒烟截图证据），加本轮 1 条断言测试补强。每项结论均可在对应提交与测试/文档中复查；本报告不替代独立审查、产品验收或 production sign-off。

## 1. Gate 1–12 自审核对

| Gate | 证据 | 自审结论 |
|---|---|---|
| 1 确定性 LOD 状态 | `Pra05CoreContractTests`（LOD 选择器、滞回与确定性测试）；identity full-detail 为唯一生产注入策略 | PASS（自审） |
| 2 Policy 失效 | `Pra05CoreContractTests`（LOD/缓存键失效用例）与 `PreparedSceneContentBuilder` StyleRevision/Policies 键测试 | PASS（自审）；详见 §2 参数未冻结说明 |
| 3 Fragment 身份 | `Pra05CoreContractTests` 精确 SHA-256 `pra05.fragment.v1/<sha256>` 回归；懒计算不改变身份值 | PASS（自审） |
| 4 Chunk seam/无重复 | `Pra05PreparedRenderingTests` legacy vs prepared 同视口像素等价、跨 seam、无重复绘制 | PASS（自审） |
| 5 Large Feature 路径 | `Pra05CoreContractTests` Large Feature 分类/去重/never point；`ChunkGridCandidateQuery` unindexed 大跨度查询；500k 证据 `37,957` 候选与绘制一致 | PASS（自审） |
| 6 有界缓存失效 | `Pra05CoreContractTests` 条目/字节双上限、驱逐、失效、绕过 fragment cap；证据 peak 字节符合上限 | PASS（自审） |
| 7 Prepared 快照一致性与异步发布 | `Pra05CoreContractTests` coordinator latest-request-wins/stale-discard/failure/close；`Pra05PreparedRuntimeIntegrationTests` 运行时发布、相机更新、请求匹配回退、失败保留上一帧、关闭顺序 | PASS（自审）；详见 §2 发布/覆盖层架构评论 |
| 8 标签全局/视口级/无 chunk 重复 | 既有 PRA-04 标签测试 + `Pra05PreparedRenderingTests` 标签 parity；运行时真实窗口冒烟显示标签正常 | PASS（自审） |
| 9 渲染器纯度与失败诊断 | `Pra05PreparedRenderingTests` 仅消费不可变 PreparedContent；`DrawCore` 对 `ArgumentOutOfRangeException` fail-clear；像素/标签测试 | PASS（自审） |
| 10 命中/选择身份 parity | 既有 `ViewportHitTest`/`SceneHitRanking` Prepared 分支测试（Presentation 全量套件内） | PASS（自审） |
| 11 夹具与基准覆盖 | 8 合成夹具全部完成（`PRA-05-BASELINE-EVIDENCE-v0.1.json`，`generatedAtUtc = 2026-12-29T01:45:22.2861962+00:00`）；`mixed-vector-raster-25k` 仅 stand-in；`authored-dense-city-1200` 按 P05-00 决定延后并在证据 JSON 明确说明 | PASS WITH ACCEPTED LIMITATION（自审） |
| 12 回归/构建与真实窗口冒烟 | Debug `2,480` / Release `2,476` 通过、0 失败、构建 0 错误；`PRA-05-WINDOWS-REAL-WINDOW-SMOKE-v0.1/` 含真实窗口截图（269%/224%）与步骤/限制说明 | PASS（自审） |

## 2. 自审评论（COMMENTED，供独立审查跟进）

1. **发布权威与 Prepared 覆盖层（架构评论）**：`SceneSnapshotPublisher` 仍是源快照唯一发布权威；Prepared 帧是 `PreparedViewportSession` 的视口覆盖层，版本号通过 `Publisher.AllocateCandidateVersion()` 单调分配但不改写 `Publisher.Current`。`Pra05PreparedRuntimeIntegrationTests` 已显式断言 Prepared 帧消费后 `Publisher.Current` 仍为源快照。独立审查应确认该“源快照权威 + 视口 Prepared 覆盖层”边界符合原契约意图；本自审不替代契约裁决。
2. **运行时参数未冻结**：`Program` 注入的 `PreparedViewportRuntimeConfig.BenchmarkCandidate` 是候选运行时配置，不是冻结默认值；参数决策记录仍标 `PRODUCTION DEFAULTS NOT FROZEN`。冻结前需产品/架构决定与独立审查。
3. **500k 性能仍非实时**：`formal-vectors-500k` 最新证据缩放准备总/最大 `4,402.5 / 2,493.77 ms`，Prepared 渲染采样最大 `2,328.23 ms`，全帧渲染最大 `2,507.05 ms`；identity full-detail 不做有损 LOD，GPU 未启用。不得宣称 500k 达到实时目标。
4. **P05-00 authored dense-city 延后**：延后依据见实现报告 §7（领域约束/逐对象 revision 性能）；当前证据仅 8 个合成夹具，不包含 authored 包真实加载路径。
5. **标签/窗口尺寸差异记录**：PRA-05 真实窗口冒烟截图在本机 `1568×1047` 窗口、`269%/224%` 下四标签均可见；PRA-04 旧证据在较小窗口 `267%` 下 `River` 被碰撞丢弃。差异来自视口/DPI 布局，PRA-05 未改标签规则；独立审查可核对这是否需要单独的标签布局说明。
6. **测试补强**：本轮在 `Pra05PreparedRuntimeIntegrationTests` 增加“Prepared 消费不改 Publisher.Current”断言；不改变生产代码。

## 3. 可复现验证

在 `C:\projects\worldview\WorldView` 下：

```powershell
dotnet build WorldView.sln -c Debug --nologo
dotnet test WorldView.sln -c Debug --no-build --output normal
dotnet build WorldView.sln -c Release --nologo
dotnet test WorldView.sln -c Release --no-build --output normal
dotnet test tests\WorldView.Desktop.Tests\WorldView.Desktop.Tests.csproj --output normal
```

全量计数见实现报告 §13/§14；截图与步骤见 `docs/map-engine/PRA-05-WINDOWS-REAL-WINDOW-SMOKE-v0.1/README.md`。

## 4. 结论

**COMMENTED（单维护者自审）**：PRA-05 实现与运行时接入可按上述证据进入独立审查；本报告明确不构成独立批准、参数冻结或生产验收。独立审查尚未执行，authored dense-city 延后与 500k 非实时风险仍开放。
## 5. 自审后性能修订

`0024fdf5` 自审之后新增 `ChunkGridCandidateQuery.GridCellIndex` bitset 物化（见实现报告 §15）：`Pra05CoreContractTests` 新增 1 条大结果 bitset 路径测试；全量测试计数更新为 Debug `2,481`、Release `2,477`；证据 `generatedAtUtc = 2026-12-29T07:07:18.9049599+00:00`，500k 缩放总/最大 `3,960.14 / 2,151.78 ms`。自审结论与开放风险不变：仍为 **COMMENTED（单维护者自审）**，500k 仍非实时、参数未冻结、独立审查未进行。

后续又实现 opt-in 低缩放可见集预算（见实现报告 §16，默认运行时仍 identity，不改变本自审结论）：新增 5 条测试（core +3、prepared hit +1、harness sweep +1），全量更新为 Presentation `501`、Desktop `579`、Debug `2,486`、Release `2,482`；独立 sweep 证据 `PRA-05-OVERVIEW-VISIBLE-SET-EVIDENCE-v0.1.json`（`generatedAtUtc = 2026-12-29T10:33:25.1034269+00:00`）500k 预算 5k 时缩放最大 `1,633.92 ms`、renderMax `366.09 ms`，但 5k/10k 全部走 Large Feature 且点与细部被抑制、候选查询仍约 0.78 s，预算未冻结。V7 真实窗口手工截图本轮未重采，默认 identity 路径由既有像素等价测试与全量回归覆盖。
后续修订（实现报告 §26）：可见集策略升为 `pra05-overview-visible-set-v2`，为带标签对象保留至多 10% 预算额度；最新 sweep（`generatedAtUtc = 2026-12-29T15:16:02.0558000+00:00`）500k 被抑制帧标签候选恢复为 5k/10k/20k/50k = `500/1000/2000/5000`，最多绘制 `162/209/243/266`；headless 500k 与 identity 像素差异 `61.87%/27.28%/10.01%`。全量 Debug `2,498` / Release `2,494` 通过 / 0 失败（Presentation 506）。预算仍未冻结、默认 identity、真实低缩放窗口截图与独立审查仍未进行，结论仍为 COMMENTED。
后续性能修订（实现报告 §27）：`ApplyOverviewVisibleSet` 改用确定性原地部分选择（`SelectTopK`，median-of-three + 深度回退排序 + k=1 最小值），并在可见集策略启用（包括 under-budget 帧）时改用当前可见候选子集构建 `SelectedNonLargeQuery`，不预先构建全快照 non-Large 网格索引；identity 路径不变。新增 `OverviewVisibleSet_UnderBudget_DoesNotBuildFullGridIndex` 测试；最新 sweep（`generatedAtUtc = 2026-12-29T15:33:26.4952127+00:00`）500k prepMax 5k/10k/20k/50k = `147.1/150.8/251.7/425.4 ms`，选择最大 `112.2/97.5/112.8/100.5 ms`，4 张复核 PNG SHA-256 与此前完全一致；全量 Debug `2,499` / Release `2,495` 通过 / 0 失败（Presentation 507）。预算仍未冻结、默认 identity、真实低缩放窗口截图与独立审查仍未进行，结论仍为 COMMENTED。

补充 headless 画面复核（`PRA-05-OVERVIEW-VISIBLE-SET-REVIEW-v0.1`）：`formal-vectors-500k` 最低缩放首帧 identity 保留全局标签，budget 帧按选中 draw item 过滤标签；未出现布局崩坏，5k 缺少部分底层填充；不是真实窗口截图，不改变 COMMENTED 结论与开放风险（预算仍未冻结、未进行真实低缩放窗口截图与独立审查）。

后续又完成查询优化（见实现报告 §17）：全域视口跳过网格索引、visible-set chunk 查询只作用于选中子集，新增 2 条 `Pra05CoreContractTests`；全量更新为 Presentation `503`、Desktop `579`、Debug `2,488`、Release `2,484`。最新证据：identity 基线 `generatedAtUtc = 2026-12-29T11:08:03.6629400+00:00`（full），500k 缩放总/最大 `3,126.19 / 1,296.60 ms`、renderMax `1,826.21 ms`；sweep `generatedAtUtc = 2026-12-29T11:05:15.7895337+00:00`，500k 预算 5k 缩放总/最大 `1,351.8 / 1,054.9 ms`、renderMax `423.8 ms`、chunkMax `6.5 ms`，但 5k/10k 仍 `maxFragments = 0`、candidateMax 约 `0.55–0.60 s`。默认运行时仍 identity，预算未冻结，独立审查未进行，结论仍为 COMMENTED。

补充候选查询复用 non-Large 索引（实现报告 §19）：identity 后续非全域帧不再重建完整 `GridCellIndex`，500k `candidateMax` 从 `540.59 ms` 降至 `2.47 ms`；新增 1 条 core 测试，全量更新为 Presentation `504`、Desktop `581`（Debug）/`577`（Release）、Debug `2,491`、Release `2,487`（首次 Release 运行出现 1 条未复现失败，原样重跑全量通过）。最新证据 `PRA-05-BASELINE-EVIDENCE-v0.1.json`（`2026-12-29T12:05:00.8264579+00:00`）500k 缩放总/最大 `2,852.82 / 1,428.14 ms`、renderMax `2,135.46 ms`；sweep（`2026-12-29T12:05:39.9558709+00:00`）500k 5k 缩放总/最大 `838.7 / 541.3 ms`、renderMax `415.2 ms`，visible-set 候选查询仍需首次构建 nonLarge 索引（约 `0.49–0.53 s`）。默认 identity、未冻结与 COMMENTED 结论不变。

补充 visible-set 候选查询线性化（实现报告 §20）：visible-set 模式改为 `QueryLinearOrAll`（全域 `QueryAll`，否则线性 `SpatialIndex.Query`），不再为单次候选选择构建全量网格索引；500k sweep candidateMax 从 `491.9–530.1 ms` 降至 `33.4–38.2 ms`（证据 `2026-12-29T12:15:45.4244177+00:00`）。本轮全量 Debug `2,491` / Release `2,487` 通过 / 0 失败，Presentation 504；默认 identity、预算未冻结与 COMMENTED 结论不变。

后续复核修复（实现报告 §28）：维护者只读复核（钉定 `eb9a288c`）发现的 3 项 P3 已处理——设置加载将不受支持预算规范化为默认 `50,000` 且服务拒绝不受支持值；新增超过 32 候选阈值的部分选择与完整排序参考精确对照测试（`DrawItems` 与 `VisibleLabelSourceIds`，4 组预算）；`OverviewVisibleSetPolicy.IdentityKey` 加入 `:labelReserve=0.10`。最新 sweep（`generatedAtUtc = 2026-12-29T15:48:03.1638500+00:00`）500k 标签候选/绘制统计与选择集合不变，prepMax `146.2/182.5/242.7/418.9 ms`。全量 Debug `2,502` / Release `2,498` 通过 / 0 失败（Desktop 588/584、Presentation 508）。预算仍未冻结、默认 identity、真实低缩放窗口截图未做、独立审查未进行，自审结论仍为 COMMENTED。
