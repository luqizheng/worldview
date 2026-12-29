# PRA-05 低缩放可见集预算设计提案 v0.1

状态：**IMPLEMENTED (opt-in candidate) / 未冻结 / 默认 identity**（实现与证据见 `PRA-05-IMPLEMENTATION-REPORT-v0.1.md` §16–§18、`PRA-05-OVERVIEW-VISIBLE-SET-EVIDENCE-v0.1.json`）
日期：2026-12-29
基线：`master @ b64316b4`
范围：仅针对 PRA-05 Prepared 帧在低缩放/大视口下的 CPU 准备与渲染成本；不改变中高缩放全量 identity full-detail 语义，不引入有损几何简化，不改变默认运行时配置。

## 1. 问题与目标

`formal-vectors-500k` 在 identity full-detail 下最低缩放帧需要同时准备并绘制约 515k fragment / 500k draw item：

- 候选查询约 0.8 s（首个快照含一次性网格索引构建）
- chunk 构建约 1.0–1.14 s（受 128 MiB 缓存与并行度影响）
- CPU 软件光栅渲染最大约 2.0–2.1 s
- 缩放准备总耗时约 3.96 s

继续做 CPU 微优化的收益已明显递减；GPU 后端是另一个方向，但仍需要明确的可见量上限来约束上传/绘制负载。本设计定义一个**只在低缩放大视口触发的确定性可见集预算**，目标是：

1. 将 500k 低缩放帧的 fragment/draw item 数量限制在有界的候选预算内，使 chunk 准备与 CPU/未来 GPU 绘制成本随预算而非全量对象数增长；
2. 中高缩放仍保持现有 identity full-detail 输出（候选数不超过预算时与当前实现逐项、逐像素一致）；
3. 选择、绘制、命中与缓存失效语义可测试、可诊断、可复现；
4. 不猜测也不冻结任何数值参数；预算值通过夹具 sweep 形成独立决策记录。

非目标：

- 不做几何简化、不改变 Fragment ID 规范、不改变裁剪边界、不改变源快照/发布器权威边界；
- 不实现部分场景发布或渐进式半成品帧（违反 PRA-05 整帧原子发布契约）；
- 不引入 GPU 实现，不改变标签布局规则。

## 2. 方案比较

| 方案 | 结论 | 理由 |
|---|---|---|
| A. 继续 CPU 微优化 | 不再作为主方向 | 候选查询已由 ~1.0 s 降至 ~0.8 s，drawBatch ~0.45 s；剩余成本主要是 515k fragment 构建与 500k 次软件光栅，无法量级下降 |
| B. 渐进式分批发布/部分帧 | 拒绝 | PRA-05 要求整帧原子发布、失败保留上一完整帧；半成品帧会破坏快照一致性与命中语义 |
| C. 低缩放确定性可见集预算 | **推荐** | 不改几何/身份/缓存基础语义，只在候选超预算时选确定性代表子集；实现范围可控，可独立验证并随时回退 identity |
| D. GPU 后端 | 暂缓且可叠加 | 需要独立技术验证；预算策略同样能约束未来 GPU 可见 draw 上限，两者不冲突 |

## 3. 建议的 v1 语义（候选，未冻结）

### 3.1 策略对象

新增候选策略 `OverviewVisibleSetPolicy`（工作名称，最终类型名以实现为准）：

- `PolicyVersion`：当前为 `pra05-overview-visible-set-v2`（v2 在 v1 排序基础上增加标签对象预留额度），进入 Prepared 缓存键与诊断；`IdentityKey` 由 `{PolicyVersion}:max={MaxDrawItems}:labelReserve={ReservedLabelBudgetFraction:0.00}` 组成（如 `pra05-overview-visible-set-v2:max=5000:labelReserve=0.10`），保证只改预留比例也会改变缓存身份；
- `MaxDrawItems`：单帧允许的最大可见绘制要素数（候选值仅用于 sweep：5,000 / 10,000 / 20,000 / 50,000，均不冻结）；
- 默认 `null` = 完全保持当前 identity full-detail 路径。

触发规则：

- `visibleCandidates.Count <= MaxDrawItems`：**完全不选择、不排序、不剔除**，输出与当前 identity full-detail 路径一致；中高缩放（包括 repeated-pan 等小视口）保持现状。
- `visibleCandidates.Count > MaxDrawItems`：从该帧的全部 eligible 可见候选中选出一个确定性子集，子集大小 = `MaxDrawItems`。

### 3.2 确定性选择规则

对全部 eligible 可见候选使用与缩放无关的静态排序键（世界坐标下计算，不注入 DPI/RenderScaling，不依赖时间/随机数/字典遍历顺序）：

1. 非点要素优先于点要素（点要素投影尺寸恒为符号大小，在最低缩放层不提供可辨几何信息）；
2. 非点要素按 `RenderBounds` 的最大世界边长（`max(width, height)`）降序；
3. 同类且同尺寸按 `ItemId` ordinal 升序（即 `SnapshotSpatialIndex` 的稳定顺序）。

v2 选择分两阶段执行（`OverviewVisibleSetPolicy.ReservedLabelBudgetFraction = 0.10`）：

1. **标签对象预留**：当候选超过预算时，先按上述排序键从带有 PRA-04 标签候选的对象中选出至多 `max(1, floor(MaxDrawItems × 10%))` 个，保证点密集型场景的低缩放画面仍保留标签与对应点符号；
2. **剩余额度填充**：再按上述排序键填入未入选候选直到 `MaxDrawItems`；若标签对象本身在普通排序中靠前，可能额外入选，因此 10% 是保底额度而不是硬上限。

实现上两阶段均使用确定性原地部分选择（median-of-three 枢轴 + 最坏深度回退排序），只找出前 K 个键并按 ordinal 归位，不排序全部 500k 候选；在可见集策略启用但候选未超预算（画面等同 identity）时，chunk 批次直接针对当前可见候选子集构建 `SelectedNonLargeQuery`，不预先构建全快照 non-Large 网格索引（identity 默认路径保持原实现）。

说明与待评估点：

- 排序键是静态的、与 zoom 无关：同一批候选中已选要素在缩放变化时不会因投影比例改变而重排；只有可见候选集合本身变化（移出视口或数量跌破预算）才改变入选集合。
- 非标签点仍排在非点之后，只有非点不足预算时才按 ordinal 补入；标签点通过预留额度进入，缓解 v1 中 500k 夹具“点与全部标签被抑制”的问题。点集仍缺少空间均匀采样，若后续真实窗口显示分布不均，再评估空间网格/确定性哈希采样。
- 不引入 zoom 相关的选择阈值（避免预冻结 LOD 数值）；预算 sweep 单独进行。

### 3.3 选中集合的语义边界

- **绘制**：`PreparedSceneContent.DrawItems` 仅包含选中要素，仍保持源快照的 layer/family/source 顺序，每个源要素最多一次；未选中要素不生成 chunk fragment、不绘制。
- **chunk 构建**：只对选中要素构建 chunk 产品；未选中要素不进入 `SceneChunkBuilder` 的 candidate 列表。Large Feature 从选中集合中按原 `CreateViewportScopedLargeFeature` 路径处理。
- **Fragment 身份**：选中要素的 Fragment ID、裁剪、LOD/representation 字段完全沿用现有规范，不因选择策略改变；选择只决定哪些源要素进入本帧准备。
- **命中测试**：可见集是本帧的权威可见集合；未选中要素在该帧不可命中。命中结果必须与绘制集合一致（命中到某个源要素时，其身份、顺序与绘制项一致），不能命中不可见要素。
- **标签**：保持 PRA-04 视口全局布局语义，不按 chunk 拆分。候选数不超过预算（含 identity）时沿用全局标签；预算实际抑制候选时，渲染管线只保留被选中 draw item 源对象的标签（`PreparedSceneContent.VisibleLabelSourceIds` / `VisibleLabelFilterIdentity`），与可见集绘制及命中保持一致，同时帧快照仍保留全局标签内容指纹。v2 通过 10% 标签对象预留额度让被抑制帧仍保留一部分带标签对象及其标签。

### 3.4 缓存与诊断

- `ChunkPreparationOptions` 增加可选 `OverviewVisibleSetPolicy?`；`ChunkSceneCacheKey` 增加 `VisibleSetPolicyKey`（identity 时固定为 `identity`），`ChunkSceneProduct` 记录对应 key 或通过缓存键隔离；策略版本、`MaxDrawItems` 或 `ReservedLabelBudgetFraction` 改变必须使受影响 chunk 缓存键失效并重建，不能复用按旧预算构建的 chunk 产品。
- `FragmentCacheKey` 不变（fragment 内容只由源项/块地址/LOD/裁剪决定，与选择策略无关）；同一选中要素在不同预算下可复用同一 fragment。
- 诊断新增：`PolicyKey`、`CandidateCount`、`SelectedCount`、`SuppressedCount`、`SelectionMilliseconds`；现有 `DrawItemCount`/fragment 计数保持真实选中后的值。
- 基准证据不得覆盖现有 identity 证据：新增独立证据文件（如 `PRA-05-OVERVIEW-VISIBLE-SET-EVIDENCE-v0.1.json`），现有 `PRA-05-BASELINE-EVIDENCE-v0.1.json` 继续作为 identity full-detail 基线。

## 4. 实现触点（供实现任务使用）

1. `src/WorldView.Presentation/Scene/Preparation/PreparedSceneContent.cs`：
   - 定义 `OverviewVisibleSetPolicy`（版本、`MaxDrawItems`、`Identity` 默认）；
   - `ChunkPreparationOptions` 增加可选字段与校验；
   - `PreparedSceneContentBuilder.Build` 在 `visibleCandidates` 查询后、chunk 构建前执行选择；将选中候选用于 chunk 查询过滤、Large Feature 收集和 `BuildDrawItems`；
   - 诊断字段按 §3.4 扩展。
2. 选择过滤：选中集合使用 `ItemId`/引用集合传给 `SceneChunkBuilder` 的候选查询包装（或查询后过滤），保证 chunk 构建不扫描/不生成未选中要素；
3. `src/WorldView.Presentation/Scene/Caching/SceneCaches.cs`：`ChunkSceneCacheKey` 增加可见集策略 key，`ChunkSceneProduct` 保存/传递该 key；同步更新 `ChunkSceneProduct` 构造与所有 `ChunkSceneCacheKey.Create/From` 调用；
4. `src/WorldView.Desktop/Rendering/PreparedViewportRuntimeConfig.cs`：可选注入该策略；`Program` 默认仍为 identity，不改变当前生产运行时行为；
5. `tests/WorldView.Desktop.Tests/Benchmarks/Pra05BaselineHarnessTests.cs` 或新增 harness：按策略 sweep 输出独立证据，不改变现有 identity 证据格式/默认。

## 5. 验收门（实现时必须新增）

- **V1 identity 等价**：策略为 null 或候选数 ≤ 预算时，既有全量像素等价/跨 seam/Prepared 渲染/标签测试全部保持通过；输出与当前 `b64316b4` 逐项一致。
- **V2 确定性**：相同源快照、视口请求、策略在独立实例/重复构建中得到相同选中 ItemId 序列；不受并行度、字典顺序、时间影响。
- **V3 预算与子集**：候选数 > 预算时 `DrawItems.Count == MaxDrawItems`、无重复、源顺序保持；未选中要素不产生 fragment；Large Feature 选中项仍只绘制一次。
- **V4 命中一致性**：Prepared 帧命中只返回选中要素；被抑制要素不可命中。
- **V5 缓存失效**：改变策略版本或 `MaxDrawItems` 时对应 chunk 缓存未命中并重建；同策略跨 pan/相同请求可复用；fragment 缓存复用语义不变。
- **V6 诊断与证据**：诊断计数自洽（Candidate/Selected/Suppressed）；sweep 证据记录预算、耗时、fragment/draw 计数与缓存统计；不覆盖 identity 基线证据。
- **V7 回归**：Debug/Release 全解决方案测试、既有真实窗口冒烟（I7 populated map，小场景候选低于预算，应保持 identity 画面）通过。

## 6. 预期与风险

**预期（需 sweep 实测，不先承诺数值）**：500k 最低缩放帧选中约等于预算的要素后，chunk 构建、fragment 数量、draw item 与 CPU 光栅时间应大致随预算下降；候选查询阶段（约 0.8 s，含一次性索引）不会被本策略消除，可能成为下一主瓶颈。

**风险/待决项**：

1. 点要素退化抽样可能造成低缩放分布不均；需低缩放截图对比与可能的 v2 空间分层抽样；
2. 低缩放预算抑制候选后的标签/命中与可见集一致（标签过滤已在实现报告 §22 补齐）；
3. 命中测试与“看不见不可点”的产品语义需确认；
4. 预算 sweep 的数值、是否叠加屏幕尺寸阈值、是否引入切换滞回均不冻结，需测量后单独决策；
5. 本设计不替代独立审查或生产验收；实现前默认运行时保持 identity。

## 7. 建议决策

建议以“**opt-in 候选策略 + 独立 sweep 证据 + 默认仍 identity**”推进实现：先验证 V1–V7 与 500k/100k/300k 的预算收益，再由独立审查和参数决策记录决定是否冻结为低缩放默认策略。若产品不接受点要素抽样丢失或标签不一致，则退回继续 GPU/可见集其他方案讨论，不在本策略上硬推。

## 8. 实现状态（2026-12-29）

已按 §7 完成 opt-in 实现与 sweep，默认运行时保持 identity（`OverviewVisibleSetPolicy = null`）；5k/10k/20k/50k 均未冻结。最新 sweep（`generatedAtUtc = 2026-12-29T11:05:15.7895337+00:00`，已完成全域视口跳过网格索引与 selected-subset chunk 查询优化）显示 500k 预算 5k 时缩放总/最大 `1,351.8 / 1,054.9 ms`、renderMax `423.8 ms`、chunkMax `6.5 ms`（最新 identity 基线缩放总/最大 `3,126.19 / 1,296.60 ms`、renderMax `1,826.21 ms`），但 5k/10k 选中项仍全部为 Large Feature、`maxFragmentCount = 0`（点与细部被抑制），候选查询在非全域缩放帧仍约 `0.55–0.60 s`；视觉/标签/命中产品语义与真实低缩放截图尚未确认。详细实现、测试计数与风险见实现报告 §16–§17。

补充 headless 画面复核（`PRA-05-OVERVIEW-VISIBLE-SET-REVIEW-v0.1`）显示 500k 最低缩放首帧 identity 保留全局标签，budget 帧按选中 draw item 过滤标签且未出现明显布局崩坏，5k 缺少部分底层填充；该复核不是真实窗口截图，不构成冻结依据。

候选查询后续复用 nonLarge 索引（实现报告 §19）：identity 500k `candidateMax` 降至约 `2.5 ms`；visible-set 候选查询改为线性源索引/`QueryAll`（实现报告 §20），500k candidateMax 降至约 `33.4–38.2 ms`。最新 sweep（`2026-12-29T12:15:45.4244177+00:00`）500k 预算 5k renderMax `662.2 ms`、candidateMax `38.2 ms`，50k renderMax `1,080.3 ms`、`maxFragments = 50,127`；本轮渲染绝对耗时受机器负载影响偏高。默认运行时与未冻结状态不变，`WV_PRA05_VISIBLE_SET_BUDGET` 仍为显式 opt-in，设置页已接入（实现报告 §21）；标签在预算实际抑制候选时按选中源对象过滤（实现报告 §22）。