# PRA-05 V1 参数决策记录 v0.1（P05-07）

状态：**MEASURED CANDIDATES RECORDED / PRODUCTION DEFAULTS NOT FROZEN**。本记录只说明 V1 注入的基准配置、代表性夹具测量结果与建议保留为候选/待决的数值，不将任何数值冻结为产品默认值或性能验收阈值。

## 1. 基准配置（仅基准注入，不是生产默认）

| 参数 | 本基准取值 | 说明 |
|---|---|---|
| 分区方案 | `pra05-benchmark-grid` v1，原点 `(0,0)`，方形 `512 × 512` 世界单位 | 通过 `ChunkPreparationOptions` 显式注入；生产默认值未定 |
| 最大可见 chunk | `4096` | 安全上界；超出返回 `VisibleChunkLimitExceeded` |
| LOD 策略 | 恒等全细节 `LodPolicy.FullDetailIdentity()`（`pra05-lod-policy-identity-v1` / `pra05-representation-identity-v1`） | V1 不做有损简化；LOD 状态机与滞回由单测覆盖 |
| Large Feature 阈值 | 渲染包围盒跨 chunk 数 `> 4` | 独立可空配置；基准注入值，不冻结 |
| 样式修订 | `pra05-benchmark-style-v1` | 缓存失效键组成部分 |
| Fragment / Chunk 缓存 | 各 `4096` 项、各 `128 MiB` 逻辑载荷估算 | 条目与字节双上限；与"物理总内存保证"无关 |
| 准备脚本 | 连续缩放 162 步 + 重复平移 50 步，每步执行 `PreparedSceneContentBuilder.Build` | 5 个 ≤25k 代表夹具全步执行 |
| 准备渲染采样 | 每个脚本仅首帧/中帧/尾帧共 3 帧经 `MapSceneRenderer` 绘制并计时 | 基准采样策略，不代表实时帧性能 |

## 2. 代表夹具测量结果（Windows 10.0.26300 x64 / .NET 11.0.1 / 20 逻辑处理器 / Debug，单次运行）

证据文件：`docs/map-engine/PRA-05-BASELINE-EVIDENCE-v0.1.json`（`schemaVersion = pra05-baseline-v2`，`generatedAtUtc = 2026-12-28T10:26:40Z`，5 个代表夹具：`dense-urban-20k`、`long-corridors-1152`、`large-polygons-sparse-2144`、`multilingual-labels-2k`、`mixed-vector-raster-25k`）。

| 夹具（对象数） | 缩放 162 步准备总/P95/最大 ms | 平移 50 步准备总/P95 ms | 单帧最大 fragment 数 / draw item 数 | 最大可见 chunk 内 Large Feature 候选（缩放总） | chunk 缓存 (hit/miss/evict, peak bytes) | fragment 缓存 (hit/miss/evict, peak bytes) |
|---|---|---|---|---|---|---|
| dense-urban-20k (20,000) | 39,432.1 / 72.64 / 33,479.53 | 654.7 / 32.08 | 20,552 / 20,000 | 0 | 37,083 / 2,560 / 0 / 6,767,424 | 0 / 20,701 / 16,456 / 1,304,992 |
| long-corridors-1152 (1,152) | 1,007.7 / 2.88 / 871.36 | 21.0 / 0.54 | 1,024 / 1,152 | 4,910（缩放）/ 506（平移） | 37,667 / 2,560 / 0 / 606,208 | 0 / 1,038 / 0 / 278,528 |
| large-polygons-sparse-2144 (2,144) | 1,897.6 / 3.30 / 1,727.28 | 35.8 / 0.89 | 2,174 / 2,144 | 894（缩放）/ 51（平移） | 37,667 / 2,560 / 0 / 923,872 | 0 / 2,215 / 0 / 596,192 |
| multilingual-labels-2k (2,560) | 2,433.0 / 4.10 / 2,120.60 | 41.2 / 0.99 | 2,842 / 2,560 | 0 | 37,099 / 2,560 / 0 / 1,134,528 | 0 / 2,886 / 0 / 806,848 |
| mixed-vector-raster-25k (25,000) | 49,837.6 / 67.79 / 45,625.68 | 891.0 / 35.12 | 25,785 / 25,000 | 39,248（缩放）/ 4,026（平移） | 37,667 / 2,560 / 0 / 7,731,376 | 0 / 26,037 / 21,689 / 1,180,848 |

（表中"缩放准备总/P95/最大"依次为 totalPreparationMs / p95PreparationMs / maxPreparationMs；逐帧分布集中处 P95 与最大值相同。所有已执行帧均通过缓存条目与字节上限断言，未发生越界。）

准备后渲染仅 3 个采样帧，`MapSceneRenderer` Debug 绘制中位/最大约：dense-urban-20k 155.45 ms、mixed-vector-raster-25k 164.01 ms、multilingual-labels-2k 141.28 ms；小夹具约 30–33 ms。该值与基线整幅渲染是同一 Debug 单次测量口径，不构成帧预算承诺。

### 2.1 关键观察与未决风险

1. **线性空间索引按 chunk 查询导致冷启动/全图视角爆炸**：`dense-urban-20k` 最大单帧 33.5 s、`mixed-vector-raster-25k` 最大单帧 45.6 s，均发生在最低缩放、可见 chunk 覆盖整幅 extent 的首帧；多数 chunk 对现有 `SnapshotSpatialIndex`（线性条目扫描）重复做 range query。热缓存后的平移 P95 已降至 32–35 ms。结论：不能以当前 512 网格 + 线性查询冻结生产 chunk 预算；正式启用 prepared 默认路径前需要真正的范围/层级候选查询（或 chunk 到源对象的反向分配/缓存），否则全图密集视角不可接受。
2. **Fragment cache 命中为 0 是预期结构**：正常重复视口由 `ChunkSceneCache` 命中（约 37k 次）直接返回整 chunk 产品，不再进入 Fragment 构建；`FragmentCache` 命中仅会在 chunk 产品失效/重建而 fragment 键仍匹配时出现，由单测覆盖。两者同时启用时的冗余预算与是否需要双缓存应继续评估。
3. **Fragment 缓存被 4096 项上限截断**：20k/25k 夹具在缩放脚本中分别驱逐 16,456 / 21,689 个 fragment；这不会破坏结果，但说明若未来依赖 chunk 重建，当前条目预算会明显降低复用。是否提升预算需在真实范围查询与几何简化策略落地后复测，不在 V1 冻结。
4. **Large Feature 候选数**：混合 25k 缩放脚本累计 39,248 次、长线走廊 4,910 次；候选按视口去重并在视口范围统一查询，绘制批次仍每源一次，但与逐 chunk 查询存在重复工作，后续可合并候选查询。
5. **未完成测量的夹具**：`formal-vectors-100k/300k/500k` 的准备路径在基准运行中因上述按 chunk 线性扫描开销超过 10 分钟被手动终止，未写入本次证据；`authored-dense-city-1200` 因 P05-00 阻塞未物化（见实现报告）。因此本证据覆盖 9 个夹具中的 5 个，其余夹具保留为后续性能门，不得将本文数字外推为 300k/500k 性能结论。

## 3. 参数处置建议

- **可继续作为基准候选、未冻结**：512 网格、4096 缓存条目/128 MiB 逻辑载荷、span > 4 的 Large Feature 阈值、恒等 LOD。它们在本证据中可运行、可重复且缓存始终受界，但数值本身没有经过多配置对照或真实产品负载验证。
- **明确不采用为产品默认值**：当前数值不得写死到 `MapViewportBinding` 或生产默认配置；V1 默认运行仍走旧全量快照路径（prepared 路径需要显式构造 `PreparedSceneContent` 帧才会启用）。
- **推进默认前的必要条件**：P05-00 物化决策解除、密集夹具可接受的范围候选查询、300k/500k 夹具 prepared 冒烟与独立复核。