# PRA-05-FIXTURES-01 — Deterministic Fixture & Benchmark Plan v0.1

- 日期：2026-12-28
- 分支：`feat/pra-05-fixtures-01`（基线 `master @ 702c3e42`）
- 状态：**候选交付 / 待独立审查**；本包只交付夹具支持库、基准计划与基线证据，不构成 PRA-05 实现或参数冻结。
- 输入依据：`docs/map-engine/PRA-05-ADMISSION-AUDIT-v0.1.md`、`docs/map-engine/world-view-render-spatial-chunk-and-lod-contract-v0.1.md` §12、`docs/baseline/BASELINE-01_POST_MERGE_UPDATE.md` §5。

## 1. 范围与非目标

本包回答 PRA-05 准入审计指出的唯一阻塞门：**“确定性代表性地图夹具（含 dense/mixed workloads）”** 的夹具定义、确定性生成器、交互脚本、基线测量程序与 Windows 基线测量记录。

明确不做（NOT IN SCOPE）：

- 不实现 Render Chunk、fragment、Large Feature 准备、LOD 选择器/阈值、chunk/产品缓存、栅格呈现或编辑失效生产代码。
- 不冻结任何 Chunk 尺寸、网格原点、LOD 阈值/迟滞带、简化容差、缓存预算、帧率或延迟目标。
- 不物化 authored dense-city 的真实 `.wvproject` 包（本包只冻结配方、种子、期望投影计数与摘要；物化属于 authored-package harness）。
- 不实现 Field Package 栅格解码/采样/着色/缓存；mixed 夹具当前只含 contract-level stand-in 描述符（见 §6 待决事项）。
- 不修改 `Master` 或 PRA-05 契约文档；不执行 PRA-05 实现授权。
- 本包基线仅 Windows；macOS 按 2026-12-26 产品决定在 V1 范围外，未测量。

## 2. 夹具库定位

新增测试支持库 `WorldView/tests/WorldView.TestFixtures`（`WorldView.TestFixtures.csproj`），只依赖 Domain/Application/Presentation 既有公开与内部 API（`InternalsVisibleTo WorldView.TestFixtures`），**不引用 Avalonia、Skia、数据库、Desktop 渲染栈或任何 PRA-05 生产实现**。

| 文件 | 作用 |
|---|---|
| `Pra05/Pra05FixtureModel.cs` | 定义、配方、构建结果、视口脚本步骤、编辑探针、overlay 脚本记录类型 |
| `Pra05/Pra05FixtureCatalog.cs` | 冻结目录 `pra05-fixtures-v1`（9 个夹具定义 + authored 配方） |
| `Pra05/Pra05DeterministicRng.cs` | 自实现 SplitMix64（不依赖 `System.Random` 版本行为） |
| `Pra05/Pra05DeterministicIds.cs` | 纯函数 GUID 派生（family, seed, index；无 `Guid.NewGuid`、无时钟、无进程状态） |
| `Pra05/Pra05FixtureDigest.cs` | `pra05-fixture-spec-v1`、`pra05-fixture-content-v1`、`pra05-authored-recipe-v1` SHA-256 摘要 |
| `Pra05/Pra05RasterStandIn.cs` | mixed 夹具的 16×16 contract-level 栅格替身描述符 |
| `Pra05/Pra05FixtureScripts.cs` | 连续缩放、重复平移、候选网格编辑探针、overlay 选择/位姿脚本 |
| `Pra05/Pra05FixtureFactory.cs` | 合成场景构建为不可变 `SceneSnapshot`（含 `MapLabelContent` 与 `SnapshotSpatialIndex`） |

## 3. 夹具目录与 §12.1 覆盖矩阵

所有定义均使用 `CanonicalExtent = (-10000,-10000)-(10000,10000)`，除非单列。每个对象对应一个 V1 形式 `SceneContentItem`（1:1），不含 presentation-only 项；所有坐标、bounds 与标签锚点必须位于各自 extent 内（由测试断言）。

| 夹具 id | 场景 / Kind | seed | Extent | 组成（点 / 线 / 面 / 标签） | §12.1 覆盖与说明 |
|---|---|---:|---|---|---|
| `formal-vectors-100k` | `CountSweep` / Synthetic | 20261227 | 规范 20000×20000 | 60,000 / 25,000 / 15,000 / 1,000 | 100,000 形式向量对象；每 20 个对象 12 点/5 线/3 面；标签为 1% 的首批点对象；分布 70% 城市簇 / 22% 乡村散布 / 8% 长线大面 |
| `formal-vectors-300k` | `CountSweep` / Synthetic | 20261228 | 规范 | 180,000 / 75,000 / 45,000 / 3,000 | 300,000 计数扫描；同一生成器仅变计数 |
| `formal-vectors-500k` | `CountSweep` / Synthetic | 20261229 | 规范 | 300,000 / 125,000 / 75,000 / 5,000 | 500,000 计数扫描；同一生成器仅变计数 |
| `dense-urban-20k` | `DenseUrban` / Synthetic | 20261230 | `(-1000,-640)-(1000,640)` | 500 / 3,500 / 16,000 / 500 | 160×100 pitch 12 建筑矩形替身（`landmass` 小面）+ 道路线段替身（`river` 线）+ 500 带标签 POI；高标签密度（500 标签） |
| `long-corridors-1152` | `LongCorridors` / Synthetic | 20261231 | 规范 | 1,024 / 128 / 0 / 128 | 64 条 33 顶点蜿蜒长河横贯整幅地图 + 64 条 9 顶点长道路横/纵贯穿；河流/道路各 64 标签锚定中点 |
| `large-polygons-sparse-2144` | `LargePolygonsSparse` / Synthetic | 20261232 | 规范 | 2,048 / 64 / 32 / 32 | 32 个 8–16 顶点星形内凹大面（半径 700–1,200，8×4 网格排布，全部带标签）+ 64 条长 120–900 稀疏线 + 2,048 稀疏点 |
| `multilingual-labels-2k` | `MultilingualLabels` / Synthetic | 20261233 | `(-2000,-1250)-(2000,1250)` | 2,048 / 256 / 256 / 2,048 | 64 列 × 32 行抖动网格带标签 POI；256 线 + 256 面；语料含拉丁/简体中文/阿拉伯语/混排（PRA-04 内嵌字体支持脚本），优先级分层 |
| `mixed-vector-raster-25k` | `MixedVectorRaster` / Synthetic | 20261234 | 规范 | 15,000 / 6,250 / 3,750 / 250 | 与 count sweep 同生成器（25,000 对象）+ 16×16 contract-level 栅格替身描述符（见 §6） |
| `authored-dense-city-1200` | `AuthoredDenseCity` / AuthoredPackageRecipe | 20261235 | `(-600,-400)-(600,400)` | 60 / 123 / 1,017 / 77 | authored 稠密城市 `.wvproject` 配方：1,000 建筑 `landmass` + 120 道路 `river` + 3 河流 `river` + 60 带 `canonical_name` POI + 17 带名大 `landmass` = 1,200 对象 / 77 标签；当前只冻结配方，`Pra05FixtureFactory.Build` 明确抛 `NotSupportedException` |

### 3.1 V1 Domain 类型限制

V1 正式对象类型只有 `point_of_interest`（点）、`river`（线）、`landmass`（面），没有 `building`、`road` 类型。因此：

- `dense-urban-20k` 的建筑使用小 `landmass` 矩形面替身，道路使用 `river` 线段替身；
- `authored-dense-city-1200` 同样用 `landmass`/`river` 作为建筑/道路的语义替身；
- 夹具不在测试支持库中新增 Domain 类型、不改变 V1 schema。若后续产品决定引入正式 building/road 类型，需要同步更新配方与内容摘要并重跑基线。

## 4. 确定性契约与钉住摘要

- **生成器版本**：`Pra05FixtureCatalog.GeneratorVersion = "pra05-fixtures-v1"`。
- **随机来源**：自实现 **SplitMix64**，种子直接来自各定义；测试钉住 `NextUInt64()` 前两个输出（`0xE220A8397B1DCDAFUL`、`0x6E789E6AA1B965F4UL`）防止实现漂移。
- **ID 来源**：`Pra05DeterministicIds` 以 `(family, seed, index)` 通过小端 `BinaryPrimitives` 写入 16 字节生成 GUID；完全纯函数，无时钟/进程/Guid.NewGuid。
- **内容摘要**：`Pra05FixtureDigest.ComputeContent(snapshot)` = SHA-256（schema `pra05-fixture-content-v1`，覆盖图层顺序/层 id、item 顺序/ItemId/ContentFingerprint、`LabelSourceFingerprint`、`Labels.LayoutInputsFingerprint`、标签源/候选计数）；明确排除 `UtcAssembledAt` 与耗时诊断。
- **重复构建验证**：测试对 5 个 ≤25k 夹具分别构建两次，断言 `ContentIdentity`、`LabelSourceFingerprint`、`LayoutInputsFingerprint` 与内容摘要完全一致，并钉住内容摘要；另有 100k 摘要钉住测试，以及完整计数/边界/标签锚点断言。

### 4.1 规格摘要（`ComputeSpec` SHA-256）

| 夹具 id | `specDigest` |
|---|---|
| `formal-vectors-100k` | `18c44454ea839d4e8d1f8c9cfbeabfd8888e2340d4e3c821b337d09447a38991` |
| `formal-vectors-300k` | `8dfff63ff8c40a729b177d97d39fe01c3b637a49b41b53474756f76f26945904` |
| `formal-vectors-500k` | `3b500f3b5763f6babd1d24f19d867afd9c8279af0b8def5f6a1fd0e4005297c9` |
| `dense-urban-20k` | `558904b7ece9af237daac8fcf51729293120cecf47e85b2b65c3ae457cd7ea99` |
| `long-corridors-1152` | `3e9525b8c276baaca9a8fba0bce327330e32cc09d1e569b858a17ddee93f76f4` |
| `large-polygons-sparse-2144` | `1577c716ea59282ef7ee7d9e3f237008bd4cdecba735653a6bc6e6629c1450a8` |
| `multilingual-labels-2k` | `3aa8ff4938eaf3b77e67351f45f502cb6f69e0c31ba78b88d1b1f6bb50a1affb` |
| `mixed-vector-raster-25k` | `0b898ae313ebbb6fbc4e4b7b1c867500d4fbea0c56257a5388c54a49ebe6c739` |
| `authored-dense-city-1200` | `b15acd20082bf489e1fd101f7eb25a9ed8a92b489de0e9d68f3ec8bb57bccb8a` |

### 4.2 内容摘要（`ComputeContent` SHA-256）

| 夹具 id | `contentDigest` | 验证位置 |
|---|---|---|
| `formal-vectors-100k` | `9b2fa952da63cd5e5b126e4fc81473fab4945b7b710e4745af54e4795e59812b` | 单元测试钉住 |
| `formal-vectors-300k` | `2496c61e27ea4679a9fcd462a67ca609cabbb11e8e65b03c2f0037f95931c8fd` | 基线证据 JSON 记录（默认单测不构建 300k） |
| `formal-vectors-500k` | `2d4af76a5647a18ef0fb0f295d12b0f64f94b070ad98061a512f1c58e2572ed1` | 基线证据 JSON 记录（默认单测不构建 500k） |
| `dense-urban-20k` | `d922c7f9b853ed2a9e919140ca0fcc4982bfe5fc37c5bc75b0dad9e7cdac4c78` | 单元测试钉住 |
| `long-corridors-1152` | `f3b7dd61bc7635b18f27d85dd67569ae96a2e3d69b28b5008454b678ca09b1ae` | 单元测试钉住 |
| `large-polygons-sparse-2144` | `187ef251aebf2f99ed4f24abe335dba8df56483b8209ee177e31a95f0c1c0878` | 单元测试钉住 |
| `multilingual-labels-2k` | `a9621f8c36bd102635fc9d2c664c8f9238a315ff54a9db24ee2be7a78cb3db38` | 单元测试钉住 |
| `mixed-vector-raster-25k` | `47743339237afd37d924914652d5802b2aebfe27f31ebedfd9fe1dea241a36d0` | 单元测试钉住 |
| `authored-dense-city-1200` | 未物化 | 配方摘要 `ComputeRecipeSpec` = `96f6cc4c0869c25d87483a8b98599b53325fbb3b409e1032a4cd2374c0485f75` |

## 5. 交互脚本规格

所有脚本仅描述工作负载，不含生产策略阈值。默认视口 `1600×1000` logical px，`RenderScaling = 1.0`，缩放语义为 **logical px / world unit**（与 `ViewportFrameInput.Zoom` 一致）。

### 5.1 连续缩放（`CreateContinuousZoomScript`）

- 81 步 zoom-in：`0.05 → 16.0` 几何等比；81 步 zoom-out 回到 `0.05`；共 162 步。
- 相机中心固定在夹具 extent 中心；phase 分别为 `zoom-in` / `zoom-out`。
- 包含双方向遍历，供后续评估 LOD 切换与迟滞稳定性而**不预置任何 LOD 阈值**。

### 5.2 重复平移（`CreateRepeatedPanScript`）

- `RepeatedPanColumns = 12`，`RepeatedPanRows = 4`；视野世界宽度 = extent 宽度 / 12（`zoom = 12 × 1600 / extent.Width`），平移中心覆盖 extent 内的规则网点。共 50 步：
  - `unseen`：第 0、1 行各 12 列 = 24 步（首次未见区域）；
  - `cached-return`：第 1 行从第 10 列倒序回到第 0 列 = 11 步（已准备/缓存区域折返）；
  - `new-region`：第 2 行 12 列 = 12 步；
  - `revisit-old`：第 0 行第 0/5/11 列 = 3 步（最旧缓存区域重访）。

### 5.3 编辑边界探针（`CreateEditBoundaryProbes`）

- **调用方提供**候选 `chunkWidth`、`chunkHeight`、`originX`、`originY`；夹具不默认、不冻结任何 chunk 尺寸。
- 在 extent 中心两侧各取最近的 1 条候选 x/y 网格线（典型 2+2 条），每条网格线生成 `on`、`before`（`-1e-6×size`）、`after`（`+1e-6×size`）3 个探针，并加 2 个角点探针，共 14 个（2 条 x 线 + 2 条 y 线时）；探针 id、边界类型与偏移显式记录。
- 基线单测以 `256×128` 仅为测试参数验证探针数量/位置；**不是生产 chunk 参数**。

### 5.4 Overlay 脚本（`CreateOverlayScript`）

- 确定性选取 64 个不重复对象索引（dense 夹具），生成 120 帧移动标记位姿（位置均在 extent 内）。
- 本包只交付描述符：PRA-05 之前没有生产 overlay 渲染路径，因此基线证据记录 `rendererStatus = descriptor-only`，不伪造帧耗时。

## 6. Mixed vector + Field raster 范围（待产品负责人确认）

`mixed-vector-raster-25k` 当前实现 **方案 A（provisional）**：contract-level 栅格替身描述符，不实现任何 Field 栅格呈现。

- `Pra05RasterStandInDefinition`（schema `pra05-raster-standin-v1`）：`Id = field-standin-16x16`，覆盖夹具 extent 的 16×16 网格 = 256 tiles；每个 tile 携带 bounds、`Kind`（`Valid`/`ValidZero`/`NoData`）、`ValueMin`/`ValueMax`；显示 tile 候选 256×256，模拟解码字节 `262144` bytes/tile；`FieldRevisionFingerprint` 为固定占位 SHA-256（`0808a7aff32990d826cf46db3559bbfb312875eed3944584f2c9501a4f76ec35`）。
- tile 类型分布：`Valid` 236、`NoData` 11、`ValidZero` 9（由确定性 ordinal 规则产生，覆盖缺失/有效零/有效值三种语义）。
- 用途边界：只支持 PRA-05 设计阶段评估“向量可见内容 + 栅格 tile 覆盖/缓存交互”的描述符，不产生像素、不测解码/上传/采样耗时。

**需要产品负责人选择：**

- **方案 A（当前默认，推荐用于本包）**：mixed 夹具在 PRA-05 内使用 contract-level raster stand-in 描述符；真实 Field 栅格呈现与解码/采样/缓存交互留待 PRA-07 最小 Field 栅格呈现面，PRA-05 仅以描述符验证 chunk/缓存元数据与向量+栅格共存接口。
- **方案 B**：mixed 门阻塞到 PRA-07 最小 Field 栅格呈现面完成；在此之前不得声称覆盖“mixed vector + Field raster content”合同要求。

在决定前，本包不把方案 A 宣称为 Field 栅格渲染覆盖，只作为 baseline 可测的 stand-in 描述符；若选择 B，需在 PRA-05 设计任务书中把 mixed 门标为显式阻塞项。

## 7. 基线测量

### 7.1 Harness 与运行策略

- 测试：`tests/WorldView.Desktop.Tests/Benchmarks/Pra05BaselineHarnessTests.cs`。
- 仅在设置 `WV_PRA05_BASELINE_OUT=<path>.json` 时执行；未设置时为 no-op，不增加默认测试耗时。可选：
  - `WV_PRA05_BASELINE_FIXTURES=id1,id2` 仅测指定夹具；
  - `WV_PRA05_BASELINE_RENDER_MODE=compact` 缩小非 sweep 夹具的渲染帧数；默认 `full`。
- 测量内容（pre-PRA-05 既有路径）：
  1. **构建**：`Pra05FixtureFactory.Build` 耗时（≤25k 采样 3 次，100k 2 次，300k/500k 1 次）与本线程托管分配；`SnapshotSpatialIndex` 构建耗时/分配/条目数；`Pra05FixtureDigest.ComputeContent` 耗时。
  2. **视口查询**：既有 `ViewportQueryRegion.SelectVisibleCandidates(snapshot.SpatialIndex, ViewportFrameInput)` 对完整连续缩放 162 步与重复平移 50 步逐帧计时，记录候选数与每步耗时；查询前做 1 次不计时 warmup。
  3. **渲染**：既有 `MapSceneRenderer.Draw` 在 1600×1000 Bgra8888/Premul CPU `SKSurface` 上执行；≤25k 夹具在 `full` 模式下执行全部 212 帧（162 zoom + 50 pan），100k/300k/500k sweep 固定采样 5 个 zoom 步 + 2 个 pan 步 = 7 帧；首帧为冷帧（不做 warmup 剔除）；读取 `MapSceneRenderer.LastLabelRenderStats` 记录标签候选/放置/塑形失败等统计；逐帧记录本线程托管分配。
  4. **未测/不适用**：authored 配方不物化、overlay 无生产渲染路径、raster 仅描述符；`pendingPra05Metrics` 列出 chunk/fragment/Large Feature/LOD/cache/编辑失效/overdraw/macOS 等尚待 PRA-05 实现后测量的项目。

记录格式 `pra05-baseline-v1` 见证据文件 `docs/map-engine/PRA-05-FIXTURES-01-BASELINE-EVIDENCE-v0.1.json`；包含 `runtime`、`measurementPolicy`、每个夹具的 `extent/expected/specDigest/build/viewportQuery/render/overlayScript/authoredRecipe`，以及每步查询与每帧渲染的明细数组。

### 7.2 本机测量环境

- `generatedAtUtc`: `2026-12-28T09:34:24Z`（本地运行于 Windows 10.0.26300 x64，20 逻辑处理器，.NET 11.0.1，Debug 配置；以下数据为单次诊断运行，受机器负载影响，不作为验收阈值）。

### 7.3 构建与视口查询基线（Windows Debug，仅诊断，不设阈值）

| 夹具 | 对象数 | 构建中位耗时 ms | 索引条目 / 构建 ms | 连续缩放 162 步总 ms（p50 / p95 单步 ms） | 缩放最大候选数 | 重复平移 50 步总 ms（p95 单步 ms） | 平移最大候选数 |
|---|---:|---:|---:|---:|---:|---:|---:|
| `formal-vectors-100k` | 100,000 | 747.0 | 100,000 / 149.0 | 1,127.6（6.63 / 9.64） | 100,000 | 237.4（8.03） | 2,402 |
| `formal-vectors-300k` | 300,000 | 1,607.1 | 300,000 / 393.5 | 2,978.2（17.49 / 27.19） | 300,000 | 840.6（29.80） | 7,013 |
| `formal-vectors-500k` | 500,000 | 2,805.2 | 500,000 / 796.5 | 5,864.2（34.69 / 51.60） | 500,000 | 1,417.6（41.63） | 11,529 |
| `dense-urban-20k` | 20,000 | 88.9 | 20,000 / 10.7 | 168.1（0.69 / 1.36） | 20,000 | 28.0（0.88） | 186 |
| `long-corridors-1152` | 1,152 | 3.6 | 1,152 / 0.3 | 5.6（0.03 / 0.04） | 1,152 | 1.5（0.04） | 21 |
| `large-polygons-sparse-2144` | 2,144 | 3.7 | 2,144 / 0.6 | 10.8（0.06 / 0.08） | 2,144 | 2.7（0.09） | 16 |
| `multilingual-labels-2k` | 2,560 | 12.0 | 2,560 / 0.8 | 15.5（0.08 / 0.16） | 2,560 | 2.8（0.06） | 27 |
| `mixed-vector-raster-25k` | 25,000 | 135.8 | 25,000 / 37.5 | 178.4（1.07 / 1.77） | 25,000 | 83.6（1.49） | 597 |
| `authored-dense-city-1200` | 1,200 | 未物化 | — | — | — | — | — |

说明：该表是线性空间索引在未分块、未简化、无 chunk 场景下的 pre-PRA-05 基线；最大候选数出现在连续缩放到最小 world scale 附近（整个 extent 可见）；**不**代表目标性能或 PRA-05 验收指标。

### 7.4 渲染与标签基线（Windows Debug，仅诊断）

| 夹具 | 渲染策略 / 执行帧数 | 总 ms | p50 / p95 / max 单帧 ms | 帧总分配 MB | 最大已放置标签数 | 塑形失败最大数 |
|---|---|---:|---:|---:|---:|---:|
| `formal-vectors-100k` | sampled / 7 | 1,404.5 | 39.43 / 787.9 / 787.9 | 204.7 | 205 | 0 |
| `formal-vectors-300k` | sampled / 7 | 3,803.2 | 179.31 / 1,907.5 / 1,907.5 | 408.7 | 268 | 0 |
| `formal-vectors-500k` | sampled / 7 | 6,877.3 | 439.91 / 2,565.1 / 2,565.1 | 946.8 | 266 | 0 |
| `dense-urban-20k` | full / 212 | 7,713.3 | 14.95 / 100.3 / 264.1 | 1,370.9 | 301 | 0 |
| `long-corridors-1152` | full / 212 | 344.6 | 0.80 / 5.5 / 34.4 | 98.0 | 64 | 0 |
| `large-polygons-sparse-2144` | full / 212 | 311.1 | 0.61 / 6.2 / 35.2 | 68.1 | 32 | 0 |
| `multilingual-labels-2k` | full / 212 | 3,111.5 | 10.05 / 38.2 / 159.1 | 823.7 | 404 | 0 |
| `mixed-vector-raster-25k` | full / 212 | 6,117.7 | 12.98 / 115.1 / 211.1 | 395.1 | 128 | 0 |
| `authored-dense-city-1200` | 未物化 / 0 | — | — | — | — | — |

说明：

- 100k/300k/500k 的 7 帧为确定性均匀采样（5 zoom + 2 pan），因未分块渲染器会对整幅快照逐项扫描并绘制可见内容，全 212 帧不适用于该阶段基线；small/medium 夹具执行完整脚本。
- 标签塑形失败在所有已执行帧均为 0；`MapSceneRenderer.LastLabelRenderStats` 的完整字段随每帧记录在证据 JSON 中。
- 渲染耗时包含 CPU 光栅化、Skia 绘制与 PRA-04 标签管线；不代表 GPU 或真实窗口合成开销。

## 8. Authored dense-city 物化计划（后续）

本包已冻结配方 `Pra05AuthoredFixtureRecipe`：

- 包目录名 `pra05-authored-dense-city.wvproject`；seed `20261235`；extent `(-600,-400)-(600,400)`。
- 1,000 建筑 `landmass` 多边形 + 120 道路 `river` 线 + 3 河流 `river` 线 + 60 带 `canonical_name` POI + 17 带 `canonical_name` 大 `landmass` = **1,200 对象**，77 标签（60 POI + 17 大面）。
- 配方摘要 `96f6cc4c0869c25d87483a8b98599b53325fbb3b409e1032a4cd2374c0485f75`；`Pra05FixtureFactory.Build` 对该 Kind 明确抛出 `NotSupportedException`，避免误用为已物化快照。
- 物化 harneess 要求（下一步实现）：以现有 E2E `.wvproject` 导出/写入模式为基础（参考 `DesktopRealMapContentEndToEndTests` 的 `WV_I7_GUI_FIXTURE_OUT` 路径），输出到测试临时/显式指定目录（禁止默认写入仓库），并在测试中断言投影后的对象数、标签数/文本来源、内容摘要/快照诊断与配方一致；建筑/道路在 V1 类型下仍使用前缀替身，若 Domain 引入正式类型需先更新配方并重跑本计划。
- 在物化完成前，baseline 证据中该夹具仅记录 `materialized = false` 与配方摘要，不伪造构建/渲染数据。

## 9. 基线记录字段与后续 PRA-05 指标映射

`pra05-baseline-v1` 当前记录：

- 身份/期望：`fixtureId/scenario/kind/generatorVersion/seed/extent/specDigest/expected/contractRequirements/notes`；
- 构建：`buildSamplesMs/buildMedianMs/buildP95Ms/buildAllocatedBytesSamples/contentDigest/contentDigestComputeMs/contentIdentity/labelSourceFingerprint/labelLayoutInputsFingerprint/snapshotDiagnostics`；
- 视口查询：`continuousZoom/repeatedPan` 各含 `stepCount/totalMs/meanMs/p50Ms/p95Ms/maxMs/totalCandidateCount/minCandidatesPerStep/maxCandidatesPerStep/steps[]`（每步含 index/phase/center/zoom/candidateCount/elapsedMs）；
- 渲染：`policy/surface/executedFrameCount/totalMs/meanMs/p50Ms/p95Ms/maxMs/totalAllocatedBytes/continuousZoom/repeatedPan/frames[]`（每帧含 index/phase/center/zoom/elapsedMs/allocatedBytes/labelStats）；
- overlay 描述符与 authored 配方字段；`measurementPolicy.pendingPra05Metrics` 明确列出尚未测的项目。

后续 PRA-05 实现接入后，由新 harness 在相同夹具/脚本上追加 §12.3 其余指标（visible chunks、candidate source features、exact visible features、fragments 分布、Large Feature 查询与准备耗时、scene prep/publication p50/p95/p99、pan/zoom input-to-visible latency、LOD switch latency/stability、chunk 缓存命中/未命中/淘汰与保留字节、编辑失效面积/重建耗时、overdraw、Windows/macOS parity）。本包不修改契约 §15 Deferred parameters，也不冻结任何数值。

## 10. 验证记录（本地）

- 夹具支持单测：`tests/WorldView.Presentation.Tests/Scene/Pra05FixtureSupportTests.cs`，12 条，全部通过（Debug）。
- 基线 harness：`tests/WorldView.Desktop.Tests/Benchmarks/Pra05BaselineHarnessTests.cs`，默认 no-op；以 `WV_PRA05_BASELINE_OUT=docs/map-engine/PRA-05-FIXTURES-01-BASELINE-EVIDENCE-v0.1.json`、`WV_PRA05_BASELINE_RENDER_MODE=full` 运行通过，生成 9 个夹具记录（8 合成已测 + 1 authored 配方）。
- 关键修复记录：首次实现后测试发现 `large-polygons-sparse` 大面半径超出规范 extent（已把半径上限收到 1,200 以保证所有几何/标签锚点在 extent 内）；测试断言修正了脚本 50 步计数（12 列 × 4 行阶段）与编辑探针 14 个（2 x 线 + 2 y 线 × 3 + 2 角点）。
- 全量测试与 Release 验证结果在交付报告/提交中记录（见 `plan.md` §10.121）。

## 11. 待决事项与下一步

1. **产品决策（需确认）**：§6 mixed vector + Field raster 范围选择方案 A（contract-level stand-in，当前实现）还是方案 B（阻塞到 PRA-07 最小 Field 栅格呈现面）。
2. **后续实现**：authored dense-city `.wvproject` 物化 harness（本包只锁定配方与摘要）。
3. **产品/架构范围**：V1 类型替身（建筑=landmass、道路=river）是否接受为 PRA-05/后续 authored 夹具长期口径，或等待正式 building/road Domain 类型。
4. **下一串行门**：本包交付并通过独立审查后，执行 `PRA-05-DESIGN-01`（实现设计与任务书评审），再请求 PRA-05 实现授权；在此之前 PRA-05 仍 **NOT ADMITTED / IMPLEMENTATION BLOCKED**。
5. macOS parity 未测（V1 Windows-only 产品决定）；真实窗口 GUI 交互不属于本基线 harness。

## 12. 复现命令（Windows PowerShell）

```powershell
# 夹具支持测试
Set-Location C:\projects\worldview\WorldView
dotnet test tests\WorldView.Presentation.Tests\WorldView.Presentation.Tests.csproj -c Debug --filter "FullyQualifiedName~Pra05FixtureSupportTests" --nologo

# 生成基线证据（约 50 秒；full 模式对 ≤25k 夹具执行全部 212 帧）
$env:WV_PRA05_BASELINE_OUT = "C:\projects\worldview\docs\map-engine\PRA-05-FIXTURES-01-BASELINE-EVIDENCE-v0.1.json"
$env:WV_PRA05_BASELINE_RENDER_MODE = "full"
dotnet test tests\WorldView.Desktop.Tests\WorldView.Desktop.Tests.csproj -c Debug --filter "FullyQualifiedName~Pra05BaselineHarnessTests" --nologo
```