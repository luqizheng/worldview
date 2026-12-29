# PRA-05 V1 参数决策记录 v0.1（P05-07 + 候选查询修复后复测）

状态：**MEASURED CANDIDATES RECORDED / PRODUCTION DEFAULTS NOT FROZEN**。本记录只说明 V1 注入的基准配置、8 个合成夹具的测量结果与候选/未决项，不将任何数值冻结为产品默认值或性能验收阈值。

## 1. 基准配置（仅基准注入，不是生产默认）

| 参数 | 本基准取值 | 说明 |
|---|---|---|
| 分区方案 | `pra05-benchmark-grid` v1，原点 `(0,0)`，方形 `512 × 512` 世界单位 | 通过 `ChunkPreparationOptions` 显式注入；生产默认值未定 |
| 最大可见 chunk | `4096` | 安全上界；超出返回 `VisibleChunkLimitExceeded` |
| LOD 策略 | 恒等全细节 `LodPolicy.FullDetailIdentity()`（`pra05-lod-policy-identity-v1` / `pra05-representation-identity-v1`） | V1 不做有损简化；LOD 状态机与滞回由单测覆盖 |
| Large Feature 阈值 | 渲染包围盒跨 chunk 数 `> 4` | 独立可空配置；基准注入值，不冻结 |
| 样式修订 | `pra05-benchmark-style-v1` | 缓存失效键组成部分 |
| 候选查询 | `ChunkGridCandidateQuery`（默认；每个源快照懒构建一次网格桶索引并跨帧复用） | 取代逐 chunk 重复线性扫描；显式 `CandidateQuery` 仍可注入 |
| Fragment / Chunk 缓存 | 各 `4096` 项、各 `128 MiB` 逻辑载荷估算 | 条目与字节双上限；与"物理总内存保证"无关 |
| 准备脚本 | 连续缩放 162 步 + 重复平移 50 步，每步执行 `PreparedSceneContentBuilder.Build`；>25k 夹具按基准采样 5 zoom + 2 pan | 5 个 ≤25k 夹具全步执行；3 个数量扫描夹具采样 |
| 准备渲染采样 | 每个脚本仅首帧/中帧/尾帧共 3 帧经 `MapSceneRenderer` 绘制并计时 | 基准采样策略，不代表实时帧性能 |

## 2. 代表夹具测量结果（Windows 10.0.26300 x64 / .NET 11.0.1 / 20 逻辑处理器 / Debug，单次运行）

证据文件：`docs/map-engine/PRA-05-BASELINE-EVIDENCE-v0.1.json`（`schemaVersion = pra05-baseline-v2`，`generatedAtUtc = 2026-12-29T07:07:18.9049599+00:00`，8 个合成夹具全部完成；`authored-dense-city-1200` 按 P05-00 决定延后物化，不在本次证据中；本轮为 `ChunkGridCandidateQuery.GridCellIndex` 大结果 bitset 物化，最新 500k 为缩放总/最大 3,960.1/2,151.78 ms、Prepared 渲染最大 2,033.25 ms，详见实现报告 §15；数值随单次运行波动）。本节数字为 Prepared chunk 并行预构建 + 渲染器逐帧 paint 缓存/路径复用 + 网格候选查询 bitset 物化后的最新单次运行结果。

| 夹具（对象数） | 缩放准备步数 | 缩放准备总/P95/最大 ms | 平移准备总/P95 ms | 单帧最大 fragment / draw item | chunk 缓存 (hit/miss/evict, peak bytes) | fragment 缓存 (miss/evict, peak bytes) |
|---|---|---|---|---|---|---|
| dense-urban-20k (20,000) | 162 | 2,349.5 / 31.79 / 72.66 | 22.0 / 0.37 | 20,552 / 20,000 | 37,083 / 2,560 / 0 / 6,767,424 | 0 / 0 / 0 |
| long-corridors-1152 (1,152) | 162 | 82.8 / 1.95 / 13.81 | 3.2 / 0.13 | 1,024 / 1,152 | 37,667 / 2,560 / 0 / 606,208 | 1,038 / 0 / 278,528 |
| large-polygons-sparse-2144 (2,144) | 162 | 69.2 / 1.95 / 19.32 | 1.5 / 0.06 | 2,174 / 2,144 | 37,667 / 2,560 / 0 / 923,872 | 2,215 / 0 / 596,192 |
| multilingual-labels-2k (2,560) | 162 | 134.9 / 2.33 / 19.89 | 1.1 / 0.05 | 2,842 / 2,560 | 37,099 / 2,560 / 0 / 1,134,528 | 2,886 / 0 / 806,848 |
| mixed-vector-raster-25k (25,000) | 162 | 818.3 / 26.05 / 90.70 | 56.9 / 1.24 | 25,785 / 25,000 | 37,667 / 2,560 / 0 / 7,731,376 | 0 / 0 / 0 |
| formal-vectors-100k (100,000) | 5 | 599.3 / 475.70 / 475.70 | 1.0 / 0.53 | 103,135 / 100,000 | 2,620 / 2,560 / 0 / 29,951,424 | 0 / 0 / 0 |
| formal-vectors-300k (300,000) | 5 | 1,650.2 / 1,234.38 / 1,234.38 | 2.0 / 1.06 | 309,246 / 300,000 | 2,620 / 2,560 / 0 / 89,161,152 | 0 / 0 / 0 |
| formal-vectors-500k (500,000) | 5 | 3,960.1 / 2,151.78 / 2,151.78 | 12.8 / 8.23 | 515,442 / 500,000 | 52 / 5,128 / 2,881 / 134,217,728 | 1,820 / 0 / 523,920 |

（除特别说明外 `fragmentHits = 0`：正常重复视口由 `ChunkSceneCache` 命中直接返回整 chunk 产品，不再查 fragment 缓存。所有已执行帧均通过条目/字节双上限断言；500k 的 chunk 峰值恰为 134,217,728 字节上限。3 个数量扫描夹具按基准采样 5 个 zoom 步、2 个 pan 步，非全脚本。可见候选数超过 fragment 缓存条目上限 4096 的帧绕过 fragment 缓存，因此 20k/25k/100k/300k 的 fragment miss/evict/peak 为 0；500k 仅 pan 等小帧进入 fragment 缓存。）

### 2.1 本轮修复前后对比（同夹具、同基准配置）

| 指标 | 线性候选查询（`29e63abb` 记录） | 网格桶候选查询（`c951b188`） |
|---|---|---|
| dense-urban-20k 最大单帧准备 | 33,479.5 ms | **265.4 ms**（约 126× 降低） |
| dense-urban-20k 缩放 162 步总准备 | 39,432.1 ms | **5,689.8 ms**（约 6.9× 降低） |
| dense-urban-20k 平移 50 步总准备 | 654.7 ms | **32.9 ms** |
| mixed-vector-raster-25k 最大单帧准备 | 45,625.7 ms | **519.7 ms**（约 88× 降低） |
| mixed-vector-raster-25k 缩放 162 步总准备 | 49,837.6 ms | **2,690.3 ms**（约 18.5× 降低） |
| mixed-vector-raster-25k 平移 50 步总准备 | 891.0 ms | **48.7 ms** |
| 100k/300k/500k Prepared 基准 | >10 分钟被终止 | 全部完成（总计 2m21s） |

`ChunkGridCandidateQuery` 对每个源快照懒构建一次网格桶索引（`ConditionalWeakTable` 绑定快照），cell 查询直接取桶内按 ItemId 排序的条目；多 cell 查询去重后按 ItemId ordinal 排序，与线性 `SnapshotSpatialIndex.Query` 结果顺序/内容保持一致（新增等价性单测覆盖单 cell、多 cell、空/外部边界）。该索引仅服务 Prepared 候选阶段，未改变既有 G2 线性索引作为正确性基线的语义。

### 2.2 Prepared fragment 构建优化前后对比（2026-12-28，同夹具/同配置）

| 指标 | 优化前（`9a78640c` 证据） | 上一轮（`6154fca0` 证据） | 本轮证据 | 累计变化 |
|---|---|---|---|---|
| formal-vectors-500k 缩放总准备 | 49,457.5 ms | 5,746.7 ms | **4,447.1 ms** | 约 11.1× 降低 |
| formal-vectors-500k 最大单帧准备 | 28,700.83 ms | 3,575.07 ms | **2,307.77 ms** | 约 12.4× 降低 |
| formal-vectors-500k 最大候选查询 / chunk 构建 / draw batch | 未分阶段 | 1,079.92 / 2,026.79 / 472.33 ms | **900.39 / 1,211.31 / 553.15 ms** | chunk 构建再降约 40% |
| formal-vectors-500k fragment 缓存 miss / evict | 1,041,469 / 1,027,026 | 1,820 / 0 | **1,820 / 0** | 可见候选超 4096 的帧绕过 fragment 缓存 |
| formal-vectors-100k 缩放总 / 最大单帧 | 3,244.3 / 2,639.19 ms | 728.4 / 593.91 ms | **771.9 / 532.81 ms** | 单次运行波动 |
| formal-vectors-300k 缩放总 / 最大单帧 | 9,360.1 / 7,096.88 ms | 2,211.5 / 1,665.55 ms | **1,911.0 / 1,355.62 ms** | — |
| dense-urban-20k 缩放总 / 最大单帧 | 5,689.8 / 265.38 ms | 2,321.6 / 88.69 ms | **2,380.1 / 74.10 ms** | — |
| mixed-vector-raster-25k 缩放总 / 最大单帧 | 2,690.3 / 519.72 ms | 1,176.8 / 132.88 ms | **999.5 / 96.61 ms** | — |

优化项：`BuildDrawItems` 改为整数 rank `Array.Sort` 并去掉冗余 HashSet；`FragmentCacheKey` 改 `readonly record struct` 复用 key 查询/写入；可见候选超 `FragmentCache.MaxEntries` 时本帧绕过 fragment 缓存；`ChunkGridCandidateQuery.GridCellIndex` 改 cell 存 ordinal 数组 + 多 cell 排序去重；`RenderFragmentFactory` 对完全落入 clip 矩形的 line/polygon 走无裁剪快路径；`RenderFragment` 派生集合改 `IReadOnlyList` 去掉 `ToImmutableArray()` 拷贝；Fragment ID 改为 `ArrayPool<byte>` + UTF-8 canonical 字段 + `SHA256.HashData`（新增精确 SHA-256 回归测试锁定 legacy 规范）；`RenderFragment.FragmentId` 改为基于不可变字段的懒计算，缓存旁路的 500k 帧不再逐个计算 SHA-256/十六进制字符串。**本轮新增**：`ChunkGridCandidateQuery` 的 Prepared chunk 构建改用 `QueryNonLarge`，为非 Large Feature 建立独立 cell 索引，chunk 不再在每格重复扫描跨越整图的 Large Feature（37,957 次候选、碎片数与缓存统计完全一致）；`GridCellIndex.Build` 对网格跨度 >256 的大范围条目改放 `unindexed` 重叠检查列表，避免一个 ordinal 在成百上千 cell 重复出现，查询结果仍按 ordinal 排序去重并与线性索引逐项一致；`LargeFeaturePolicy` 增加基于已解析 `ChunkRange` 的快速判断并保留点对象永不分类为 Large Feature 的规则。**本轮并行化修订**：非 Large 索引改为 `Lazy<GridCellIndex>` 单飞并在 chunk 构建前预建，避免并行 worker 重复构建索引；对无 fragment 缓存且候选数 ≥20,000、可见 chunk ≥64 的大帧，用 `TryPeek` 规划未命中的 chunk 在最多 8 个并行工作线程上预构建，再按原顺序回放权威 `TryGet/Set`，保持 chunk 缓存 LRU 顺序、驱逐、命中/未命中计数、失败语义与输出完全一致；`SceneChunkBuilder.BuildChunk` 的 fragment 列表按候选数预分配容量。**渲染路径修订**：`MapSceneRenderer` 在单帧范围内缓存重复颜色/设备线宽的 `SKPaint`，并在多边形/折线要素内复用 `SKPath`（逐要素 `Reset`），消除 500k 帧逐要素创建 paint/path 的分配；像素等价/渲染测试全部通过。单次定向 500k 运行 renderMax 2,376.5 → 2,171.9 ms，但全量证据受 CPU 软件光栅单次波动影响 renderMax 为 2,686.5 ms，因此不将单次渲染值视为稳定收益。**候选查询去重修订**：`GridCellIndex.Query` 在多 cell 查询收集的 ordinal 超过 4096 时，改用 bitset 标记后按 ordinal 顺序扫描物化结果（不再排序），保持与线性索引一致的 ItemId ordinal 顺序和无重复语义；`ChunkGridCandidateQuery_LargeMultiCellResult_UsesBitsetPathAndMatchesLinearIndex` 覆盖大结果 + 跨 cell 多边形去重。单次全量证据 candidate 最大值 500k 从 1,011.37 ms 降至 798.42 ms、100k/300k 分别为 189.93/453.68 ms；chunk 构建与渲染受单次运行波动影响不单独归因（本轮 chunk 最大 1,142.31 ms）。identity full-detail 语义、Fragment ID 格式、缓存容量/失效边界、Large Feature 集合与绘制交付均未改变。

### 2.3 观察与未决风险

1. **大夹具最大单帧继续下降，但依然大于实时预算**：500k 采样缩放最大单帧 2.34 s、5 步总 4.27 s（初版优化前 28.7 s / 49.5 s）；分阶段最大 candidate 0.91 s、chunk 1.03 s、drawBatch 0.54 s、CPU 软件光栅 renderMax 2.69 s（单次运行波动较大）。原因仍是恒等全细节下最低缩放帧需要构建最高约 515k 个 fragment/500k draw item，chunk 缓存 4096 项/128 MiB 仍驱逐 2,881 个 chunk，后续采样帧再次重建；并行预构建受分配/GC 与 128 MiB 缓存保留压力限制，收益为中等而非线性核数倍。100k/300k 的采样最大单帧 0.63 s / 1.36 s。
2. **V1 恒等表示 + 无 LOD 简化是上述成本的主因之一**：在真实几何简化/更小可见对象策略/更合理的 fragment 预算落地前，不应把 512 网格、4096/128 MiB 缓存、span>4 阈值直接冻结为生产默认；也不应宣称 500k 场景已经达到实时目标。
3. **碎片缓存淘汰统计说明双缓存预算需重新评估**：50k 级以下夹具 chunk 缓存命中约 37k 次且无驱逐；20k/25k/100k/300k 的可见候选数超过 fragment 缓存条目上限，本帧绕过 fragment 缓存后 miss/evict/peak 为 0；500k 仅 pan 小帧进入 fragment 缓存（miss 1,820、evict 0）。是否保留双缓存、如何按 chunk/对象规模调整预算需在真实简化策略与运行时接入后决定。
4. **Large Feature 候选**：缩放脚本累计候选数（旧读数）long-corridors 4,910、large-polygons 894、mixed 39,248；本轮查询修复不影响语义，绘制仍每源一次。
5. **authored-dense-city-1200**：仍未物化；2026-12-28 复查后决定延后（依据见实现报告 §7：首批 authoring/持久化门禁拒绝 `terrain_region`/`road`；首批类型 `canonical_name` 必填导致无法保持 77 标签源；逐对象追加 revision 在 1,200 对象上超过 7 分钟未完成且数据库中途达 215 MB）。本次 8 个合成夹具数据不包含 authored 包的真实加载路径；重开需先有批量初始内容导入能力或扩展作者化契约。
6. **低缩放可见集预算 sweep（opt-in 候选，未冻结）**：`PRA-05-OVERVIEW-VISIBLE-SET-EVIDENCE-v0.1.json`（`generatedAtUtc = 2026-12-29T10:33:25.1034269+00:00`，3 夹具 × 4 预算，Debug 单次运行）显示预算可显著降低 500k 的 fragment/draw 与 CPU 渲染成本（见 §2.4），但候选查询仍约 0.75–0.78 s；最低预算 5k/10k 选中项全部落入 Large Feature、chunk fragment 为 0，点与细部被抑制的视觉可接受性未确认，预算不冻结、默认运行时仍 identity。

### 2.4 低缩放可见集预算 sweep（opt-in，未冻结）

| 夹具 | 预算 | 缩放总 / 最大 (ms) | Prepared renderMax (ms) | maxFragments | maxDrawItems | candidateMax / chunkMax (ms) |
|---|---:|---:|---:|---:|---:|---:|
| 100k | 5,000 | 468.8 / 180.2 | 629.6 | 2,940 | 5,000 | 9.9 / 57.8 |
| 100k | 10,000 | 390.2 / 157.5 | 435.3 | 10,004 | 10,000 | 5.9 / 74.4 |
| 100k | 20,000 | 406.4 / 152.0 | 466.9 | 21,870 | 20,000 | 8.1 / 44.8 |
| 100k | 50,000 | 559.0 / 242.7 | 460.3 | 53,135 | 50,000 | 6.8 / 56.1 |
| 300k | 5,000 | 745.9 / 396.0 | 564.1 | 0 | 5,000 | 20.3 / 11.4 |
| 300k | 10,000 | 822.0 / 407.1 | 858.1 | 651 | 10,000 | 20.1 / 9.6 |
| 300k | 20,000 | 952.5 / 473.2 | 845.2 | 16,701 | 20,000 | 24.0 / 35.9 |
| 300k | 50,000 | 1,150.9 / 462.0 | 857.0 | 54,002 | 50,000 | 19.6 / 91.8 |
| 500k | 5,000 | 1,236.0 / 701.5 | 662.2 | 0 | 5,000 | 38.2 / 12.5 |
| 500k | 10,000 | 1,269.9 / 701.0 | 732.0 | 0 | 10,000 | 35.1 / 12.8 |
| 500k | 20,000 | 1,296.7 / 644.8 | 1,043.5 | 6,265 | 20,000 | 35.4 / 17.9 |
| 500k | 50,000 | 1,532.3 / 578.1 | 1,080.3 | 50,127 | 50,000 | 33.4 / 101.6 |

对照 identity 基线 500k（`PRA-05-BASELINE-EVIDENCE-v0.1.json`，`generatedAtUtc = 2026-12-29T12:05:00.8264579+00:00`，`appliedRenderMode = full`）：缩放总/最大 `2,852.82 / 1,428.14 ms`、renderTotal/Max `5,548.68 / 2,135.46 ms`、maxFragments `515,442`、maxDrawItems `500,000`、candidateMax `2.47 ms`、chunkMax `937.79 ms`。visible-set 候选查询已改为线性源索引/`QueryAll`（不再为单次候选选择构建全量网格索引），500k candidateMax 从上一轮 `491.9–530.1 ms` 降至 `33.4–38.2 ms`；identity 候选继续复用 nonLarge 索引（`2.47 ms`）。本轮 renderMax 与缩放总耗时受机器负载影响偏高，不作为渲染回归依据。5k/10k 选中大形状全部走 Large Feature，`maxFragments = 0`，点与细部被完全抑制，视觉/标签/命中产品语义待确认。

**低缩放 headless 画面复核**（`PRA-05-OVERVIEW-VISIBLE-SET-REVIEW-v0.1/README.md`，`formal-vectors-500k`、`zoom=0.05`、`1600×1000` 首帧）：修订后 identity 保留全局标签，budget 帧仅显示被选中 draw item 源对象的标签；5k 帧部分 `landmass` 填充缺失、点与小几何被抑制，但无布局崩坏或明显空白；与 identity 任意 RGB 不同像素占比 5k `61.86%`、20k `26.00%`、50k `15.57%`（含文字抗锯齿混色影响）。该复核不是真实窗口截图，不能替代产品确认、真实窗口验证或独立审查。

## 3. 参数处置建议

- **可继续作为基准候选、未冻结**：512 网格、4096 缓存条目/128 MiB 逻辑载荷、span > 4 的 Large Feature 阈值、恒等 LOD。候选查询已改为 `ChunkGridCandidateQuery`，并已完成 Prepared fragment 构建/缓存快速路径优化（§2.2）；数值本身仍需多配置复测/真实负载验证。
- **当前运行时注入方式**：默认 `MapViewportBinding` 构造仍保持 legacy 行为；`Program` 生产组合根在存在真实内容准备工厂时显式注入 `PreparedViewportRuntimeConfig.BenchmarkCandidate`（与基准候选相同数值 + 75 ms 调度防抖），可由配置替换或移除回退。该注入不代表数值已冻结为产品默认值。低缩放可见集预算通过 `WV_PRA05_VISIBLE_SET_BUDGET=<正整数>` 显式 opt-in（默认未设置 = identity；`WV_PRA05_PREPARED_RUNTIME=0` 回退 legacy 运行时）；首选评估预算 `50,000`，5k/10k 仅用于压力测试。
- **推进冻结前的必要条件**：最新 identity 基线 500k 最大准备帧约 1.43 s、renderMax 约 2.14 s（`full-detail` 约 515k fragment/500k draw item；候选查询已降至约 2.5 ms，剩余主要成本为 chunk 构建与 Skia 渲染），需决定可见集策略/LOD 简化或接受分批预算并复测，并在真实负载下观测 Prepared 调度延迟/内存与完成独立审查；authored 稠密城市包作为延后的补充证据项，不阻塞基于 8 个合成夹具继续推进运行时接入。
- **本轮可见集预算处置**：实现 opt-in `OverviewVisibleSetPolicy`，默认运行时（`PreparedViewportRuntimeConfig.BenchmarkCandidate` / `Program`）仍传 null = identity full-detail；5k/10k/20k/50k 仅作为 sweep 候选值，均未冻结。接入默认运行时前需补低缩放真实窗口截图评估（尤其 5k/10k 全部走 Large Feature、点与细部不可见的视觉影响）、确认标签与命中产品语义、并完成独立审查。
- **标签一致性与最新 sweep 统计（2026-12-29）**：预算抑制候选时标签已按选中 draw item 源对象过滤（实现报告 §22），最新 `PRA-05-OVERVIEW-VISIBLE-SET-EVIDENCE-v0.1.json`（`generatedAtUtc = 2026-12-29T13:15:07.8088241+00:00`）补充标签统计：500k 的 5000 条标签全在点对象，非点优先预算下 5k/10k/20k/50k 被抑制帧标签候选均为 0；100k 预算 50k 时仍有 180 条候选、最多绘制 91 条；`multilingual-labels-2k` 未超预算保持 2048 条不变。该结果暴露“500k 合成夹具在 ≤50k 预算下无标签”的产品取舍：是否给带标签对象/点保留预算比例（或在非点优先策略中混合保留点）待产品决定；在决定前预算仍不冻结，默认运行时仍 identity。
- **可见集 v2 标签预留额度（2026-12-29，取代上一条的未决状态）**：`OverviewVisibleSetPolicy` 增加 `ReservedLabelBudgetFraction = 0.10`，策略版本升至 `pra05-overview-visible-set-v2`；候选超预算时先为带 PRA-04 标签候选的对象保留至多 `max(1, floor(MaxDrawItems × 10%))` 个槽位，剩余额度再按非点/尺寸/ordinal 填充。最新 `PRA-05-OVERVIEW-VISIBLE-SET-EVIDENCE-v0.1.json`（`generatedAtUtc = 2026-12-29T15:16:02.0558000+00:00`）显示：500k 在 5k/10k/20k/50k 被抑制帧标签候选数为 `500/1000/2000/5000`（最多绘制 `162/209/243/266`），100k 为 `500/1000/1000/1000`，300k 为 `500/1000/2000/3000`，`multilingual-labels-2k` 保持全局 2048 条；500k 最新 renderMax `368.6/353.8/481.2/951.1 ms`、prepMax `542.7/554.9/540.4/545.8 ms`（同版本对照，不据此冻结）。500k headless 复核与 identity 像素差异 5k `61.87%`、20k `27.28%`、50k `10.01%`。预算数值仍未冻结，默认运行时仍 identity，真实窗口低缩放截图与独立审查仍未进行。
- **可见集 v2 准备阶段性能修订（2026-12-29，见实现报告 §27）**：选择改为确定性原地部分选择（不再全排序 500k 键），且可见集模式下 under-budget 帧用当前子集 `SelectedNonLargeQuery` 而不再构建全快照 non-Large 网格索引；identity 路径不变。最新证据 `generatedAtUtc = 2026-12-29T15:33:26.4952127+00:00`：500k prepMax 5k/10k/20k/50k 降至 `147.1 / 150.8 / 251.7 / 425.4 ms`（此前 `542.7 / 554.9 / 540.4 / 545.8 ms`），`maxVisibleSetSelectionMs = 112.2 / 97.5 / 112.8 / 100.5 ms`；标签统计与选择集合不变，4 张复核 PNG 字节一致；renderMax `365.1 / 324.8 / 556.1 / 699.7 ms`（渲染未变，仅负载波动）。预算仍未冻结、默认 identity、真实低缩放窗口截图与独立审查仍未进行。

- **复核 P3 修复与策略缓存身份（2026-12-29，见实现报告 §28）**：`JsonAppSettingsStore.Load` 将不在设置选项中的预算规范化为默认 `50,000`，`SetLowZoomMaxDrawItems` 拒绝不受支持值；`OverviewVisibleSetPolicy.IdentityKey` 增加 `:labelReserve=0.10`（当前 key `pra05-overview-visible-set-v2:max=<budget>:labelReserve=0.10`），预留比例单独变化也会失效 chunk/标签布局缓存。最新证据 `generatedAtUtc = 2026-12-29T15:48:03.1638500+00:00`：500k 标签候选 `500/1000/2000/5000`、最多绘制 `162/209/243/266`，prepMax `146.2/182.5/242.7/418.9 ms`、选择最大 `113.0/116.0/107.2/168.5 ms`、renderMax `256.2/381.1/458.9/844.1 ms`。预算仍未冻结、默认 identity、真实低缩放窗口截图与独立审查仍未进行。
