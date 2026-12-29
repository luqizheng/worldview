# PRA-05 V1 实现报告 v0.1（P05-01 ~ P05-08，含 P05-00 阻塞）

日期：2026-12-28（Asia/Shanghai）
工作方式：直接基于 `master`，不建 PR（用户明确指示）。
基线提交：`7ac1ae46 docs(pra-05): add implementation design mapping and taskbook`
实现提交：`29e63abb feat(pra-05): implement prepared chunks, LOD, caches and rendering integration`
本报告提交：`29e63abb` 之后的文档提交。

## 1. 范围与结论

按用户 `go` 对 `docs/map-engine/PRA-05-IMPLEMENTATION-DESIGN-v0.1.md` 与 `PRA-05-DESIGN-01-TASKBOOK-v0.1.md` 的执行授权，完成：

- **P05-01 ~ P05-06、P05-07 参数候选记录**：固定网格分块、确定性 Fragment 与裁剪、Large Feature、纯函数 LOD 选择器、有界 LRU 缓存、Prepared 帧内容与纯构建器、异步准备协调器、`SceneSnapshot` Prepared 帧支持、`MapSceneRenderer` 与 `ViewportHitTest` / `SceneHitRanking` Prepared 分支，以及对应核心/集成/基准测试。
- **未完成 / 阻塞**：P05-00（authored dense-city `.wvproject` 物化）因仓库既有领域约束与夹具配方冲突而阻塞；Prepared 协调器未接入默认窗口/Binding 运行时；100k/300k/500k prepared 基准因按 chunk 线性候选查询过慢而终止；macOS 豁免。

**状态：IMPLEMENTATION DELIVERED — PARTIAL GATES / PENDING INDEPENDENT REVIEW**。本报告不宣称任务书全部 gate 已满足，也不宣称生产默认行为已切换到 Prepared 路径。

## 2. 变更文件

新增：

- `WorldView/src/WorldView.Presentation/Scene/Chunking/ChunkingModel.cs`：`ChunkAddress`、`ChunkRange`、`ChunkGridSpec`、`ISceneCandidateQuery`、`SnapshotSpatialIndexCandidateQuery`。
- `WorldView/src/WorldView.Presentation/Scene/Chunking/RenderFragment.cs`：`RenderFragment`、`RenderFragmentFactory`（`pra05-clip-v1` 裁剪与 SHA-256 稳定 FragmentId）。
- `WorldView/src/WorldView.Presentation/Scene/Chunking/ChunkSceneProduct.cs`：`LargeFeaturePolicy`、`ChunkSceneProduct`、`SceneChunkBuilder`。
- `WorldView/src/WorldView.Presentation/Scene/Lod/LodPolicy.cs`：`LodLevel`、`LodPolicy`、`LodSelector`、恒等策略。
- `WorldView/src/WorldView.Presentation/Scene/Caching/SceneCaches.cs`：`BoundedLruCache`、`FragmentCache`、`ChunkSceneCache`、键与诊断。
- `WorldView/src/WorldView.Presentation/Scene/Preparation/PreparedSceneContent.cs`：`PreparedViewportRequest`、`ChunkPreparationOptions`、`PreparedSceneContentBuilder`、`PreparedSceneContent` 与诊断。
- `WorldView/src/WorldView.Presentation/Scene/Preparation/ChunkPreparationCoordinator.cs`：最新请求优先、generation 拒绝、后台准备、原子发布、失败保留上一完整帧、Dispose 迟到结果失效。
- `WorldView/tests/WorldView.Presentation.Tests/Scene/Pra05CoreContractTests.cs`：18 条核心契约测试。
- `WorldView/tests/WorldView.Desktop.Tests/Rendering/Pra05PreparedRenderingTests.cs`：5 条 Desktop 集成测试。
- `docs/map-engine/PRA-05-PARAMETER-DECISION-v0.1.md`：基准配置与参数候选/未冻结记录。
- `docs/map-engine/PRA-05-BASELINE-EVIDENCE-v0.1.json`：`pra05-baseline-v2` 5 个代表夹具含 Prepared 指标（39k 行）。

修改：

- `WorldView/src/WorldView.Presentation/Scene/SceneSnapshot.cs`：新增 internal 构造参数 `PreparedSceneContent? preparedContent = null`、`PreparedContent` 属性、源绘制顺序 rank（Prepared 帧复用源快照 rank），拒绝 Prepared 帧混入 legacy layer，几何/Render bounds 与源快照联合。
- `WorldView/src/WorldView.Presentation/Scene/HitTesting/SceneHitRanking.cs`：Prepared 帧按源快照 rank 维持与 legacy 相同的同族顺序；拒绝非源内容候选。
- `WorldView/src/WorldView.Desktop/Rendering/MapSceneRenderer.cs`：Prepared 分支仅消费 `snapshot.PreparedContent.DrawItems`（polygon/line/point 三遍），保留原标签管线与 legacy 路径；`LastPreparedDrawItemCount` 诊断。
- `WorldView/src/WorldView.Desktop/Rendering/ViewportHitTest.cs`：Prepared 帧 eligible entries 来自 Prepared DrawItems 按 ItemId 去重，query 超出 `VisibleBounds` fail-safe 为 `Indeterminate`，保持窗口守卫、N-01 完整性与窄相/排序逻辑。
- `WorldView/tests/WorldView.Desktop.Tests/Benchmarks/Pra05BaselineHarnessTests.cs`：扩展 `pra05-baseline-v2`，逐夹具加入 Prepared 准备/渲染/缓存指标与参数配置摘要。

## 3. API 与语义要点

1. **固定分块**：`ChunkGridSpec` 使用半开点归属（`[min,max)`），负坐标数值 floor，候选 chunk 范围闭包向外扩展；非法范围返回 `InvalidViewportQuery` / `VisibleChunkLimitExceeded` / `InvalidPartitionGeometry`。
2. **确定性 Fragment**：Fragment 保存源对象引用、来源字段/指纹、chunk 地址、LOD 策略/级别/表现版本、裁剪算法版本、序号与 Large Feature 视口范围作用域；FragmentId 为上述稳定输入的 SHA-256，不使用随机值或运行期缓存状态。
3. **V1 恒等表示**：`LodPolicy.FullDetailIdentity()` 不做几何简化；`LodSelector` 支持初始直接选择、滞回保持、直接跨级与 policy version 变化清空状态，供未来真实 LOD 策略复用。
4. **集中源连续绘制**：Prepared DrawItems 按源快照源顺序排序且按 ItemId 去重，每个源要素在一帧最多绘制一次；chunk fragment 仍用于缓存/边界，跨 chunk 不双描。
5. **Large Feature**：`LargeFeaturePolicy` 阈值可空、可禁用，排除 Point；超阈值要素走视口范围专用查询，去重后每源至多一个视口 Fragment 与一次绘制。
6. **有界缓存**：`BoundedLruCache` 同时受条目数与逻辑载荷字节双上限约束；键包含内容身份、映射空间、分区、chunk、LOD、样式修订、Large Feature 策略等失效维度；字节为确定性逻辑估算，不是进程总内存保证。
7. **Prepared 快照与失败行为**：Prepared 帧快照保留源快照的标签全局内容和指纹，不按 chunk 生成标签；协调器发布完整帧后原子切换，旧 generation 丢弃，失败/取消保留上一完整帧，关闭后拒绝迟到结果。
8. **命中与渲染**：renderer 只消费 Prepared DrawItems，不枚举源层、不发现 chunk、不查询候选；hit-test 在 Prepared 覆盖范围外不返回部分/过期 NoHit，而返回 Indeterminate。

## 4. 验证结果

- Presentation 全量：`491` 通过 / 0 失败（含 `Pra05CoreContractTests` 18 条）。
- Desktop PRA-05 目标测试：`5` 通过 / 0 失败（像素等价/跨 seam 去重、Large Feature 去重、全局标签、命中等价与越界 fail-safe、renderer 纯消费）。
- **Debug 全解决方案**：`dotnet test WorldView/WorldView.sln -c Debug --no-restore` → **2472 通过 / 0 失败**（Domain 784、Application 200、Presentation 491、Desktop 575、Infrastructure 422）。
- **Release 全解决方案**：`dotnet build WorldView/WorldView.sln -c Release --no-restore` 0 错误；`dotnet test ... -c Release --no-build` → **2468 通过 / 0 失败**（较 Debug 少 4 条既有 `#if DEBUG` 测试）。

### 4.1 基准证据摘要

完整数字见 `docs/map-engine/PRA-05-PARAMETER-DECISION-v0.1.md` 与 `PRA-05-BASELINE-EVIDENCE-v0.1.json`。要点：

- 5 个 ≤25k 代表夹具执行 Prepared 连续缩放 162 步 + 重复平移 50 步全脚本。
- 热平移 P95：20k ~32 ms、25k ~35 ms、小夹具 ~0.5–1 ms；缓存条目/字节始终在界内。
- 冷全图视角暴露严重性能缺陷：`dense-urban-20k` 最大单帧 33.5 s、`mixed-vector-raster-25k` 最大单帧 45.6 s，根因是每个可见 chunk 都通过现有一维线性 `SnapshotSpatialIndex` 做范围扫描。该数字说明当前参数与候选查询边界**不可直接作为生产默认性能结论**。
- 100k/300k/500k Prepared 基准尝试超过 10 分钟被终止；数量扫描夹具仍在旧基线 v1 证据中有整幅查询/渲染数据，但本次 `pra05-baseline-v2` 未包含其 Prepared 指标。

## 5. 未完成项、阻塞与风险

1. **P05-00 authored dense-city 物化阻塞（已复查并决定延后，见 §7）**：尝试通过生产 Core Domain authoring + 真实 `.wvproject` 加载路径物化 1,000 建筑 + 120 道路 + 3 河流 + 60 POI + 17 大地块时，`landmass` 描述符强制要求非空 `canonical_name`，因此无法同时满足"1,000 个无标签建筑替身 + 总计 77 标签源"的目录配方；而正式的 `building` / `road` 类型未在 `MapSceneContentProjector` 的 V1 投影路径中支持。按任务书"不发明生产格式/不新增产品能力"的约束终止，未提交伪造物化。最终取舍：PRA-05 V1 接受 8 个合成夹具证据，authored 稠密城市包延后到具备批量初始内容导入能力后重开，不为了夹具扩展生产 authoring 门或塞入伪对象。
2. **默认运行时未接入 Prepared 路径**：`ChunkPreparationCoordinator` 已实现并有单测，但没有接入 `MapViewportBinding` / `ViewportPresentationRuntime` / 控件绘制/命中入口；默认地图仍走 legacy 全量快照。因此真实窗口行为未改变，Windows GUI 冒烟不适用（也未被宣称通过）；在默认运行时接入与独立审查完成前不建议直接切换默认路径。
3. **候选查询扩展性**：`SnapshotSpatialIndexCandidateQuery` 仅是设计允许的临时适配器；线性索引按 chunk 重复扫描导致密集夹具冷帧秒级到数十秒，已由 `ChunkGridCandidateQuery` 替换（见 §6），500k 最终的候选阶段最大约 0.84 s（见 §8）；旧线性适配器保留作兼容/正确性对照。
4. **参数未冻结**：512 网格、4 span 阈值、4096 项/128 MiB 缓存仅为基准注入候选，未固化为生产默认；按参数决策记录保留待复测（见 §8 优化后数据）。
5. **字段/范围限制**：mixed 夹具仍仅使用 16×16 raster stand-in 描述符，真实 Field 栅格呈现留待 PRA-07 并重跑；V1 无有损简化、无标签缩放阈值或 declutter；`FragmentCache` 逻辑字节不保证托管/原生总内存；macOS 按产品决定 WAIVED。
6. **独立审查未进行**：本报告仅是实现者交付与自测验证，不构成独立审查或产品验收。
## 6. 后续修订（c951b188）：Prepared 候选查询扩展性修复

- 基线／前序实现：`29e63abb`；本修订提交：`c951b188 perf(pra-05): use chunk-grid candidate index for prepared frames`。
- 新增 `ChunkGridCandidateQuery`（`WorldView.Presentation/Scene/Chunking/ChunkGridCandidateQuery.cs`）：每个源快照通过 `ConditionalWeakTable` 懒构建一次网格桶索引，cell 查询直接返回桶内按 ItemId ordinal 排序的条目，多 cell 查询去重并按 ItemId ordinal 排序；结果与线性 `SnapshotSpatialIndex.Query` 保持完全一致（新增单测覆盖单 cell、多 cell、空/外部边界与每快照只建一次索引）。`ChunkPreparationOptions.Query` 默认改用该查询；显式注入 `CandidateQuery` 仍优先；旧 `SnapshotSpatialIndexCandidateQuery` 保留供兼容/对照。
- 重新生成 `PRA-05-BASELINE-EVIDENCE-v0.1.json`，完成 8 个合成夹具（含 `formal-vectors-100k/300k/500k`，5 zoom + 2 pan 采样）；`authored-dense-city-1200` 仍因 P05-00 阻塞未包含。
- 关键复测：dense-urban-20k 最大单帧准备 33,479.5 → 265.4 ms、缩放 162 步总准备 39,432.1 → 5,689.8 ms；mixed-25k 最大单帧 45,625.7 → 519.7 ms、缩放总 49,837.6 → 2,690.3 ms；100k/300k/500k Prepared 基准由 >10 分钟终止变为全部完成（8 夹具总运行 2m21s）。500k 最大单帧仍为 28.7 s，主因变为恒等全细节下约 515k fragment/500k draw item 的构建与缓存驱逐，不是候选扫描；参数仍不冻结。
- 最新验证：Presentation 492 通过；Debug 全解决方案 **2473 通过 / 0 失败**；Release 构建 0 错误、Release 全量 **2469 通过 / 0 失败**（少 4 条既有 `#if DEBUG` 测试）。

## 7. P05-00 复查与产品取舍：authored dense-city 延后（2026-12-28）

在获得"由助手决定产品取舍"的授权后，对真实 `.wvproject` 物化路径做了端到端试验（未提交探索代码，仓库保持实现状态干净），得到三项可复现结论：

1. **扩投影无法绕过领域/持久化门禁**：即使给 `MapSceneContentProjector` 临时加上 `terrain_region`/`road` 分支，`AuthorFirstSliceGeometryUseCase` 与 `SqliteCoreDomainDatabase` 的 `FirstSliceGeometryRoles.ValidateFirstSliceManifests` 仍会拒绝非首批类型（`terrain_region`/`road`）的任何几何组件。要支持它们必须改 FOUNDATION-01C 接受类型白名单及持久化门禁，属于新的作者化契约能力，不是夹具工作；该临时投影扩展已回滚，不保留死代码。
2. **首批类型必然全量带标签**：首批可作者化类型只有 `point_of_interest`/`river`/`landmass` 且三者的 `canonical_name` 都是必填非空白字符串，无法构造 1,000 个"无标签"几何建筑替身；改用首批类型真实物化会得到 1,200 个标签源而不是 77 个。
3. **逐对象生产作者化不适合 1,200 对象夹具**：真实作者化每个对象追加一个完整 Map Initial State revision（含全量历史/指纹重算）。即使采用首批类型和 1,200 标签，实测运行超过 7 分钟未完成、中途 `project.sqlite` 已增长到 215 MB；继续会得到难以入库/在 CI 重复生成的大包，不能作为基准夹具交付。

**决定**：

- P05-00 authored dense-city 包在 PRA-05 V1 **延后**，不宣称物化完成；PRA-05 V1 的实测证据由 8 个合成夹具 + Desktop Prepared 集成测试承担，并明确记录不包含 authored 包真实加载路径。
- 不为了夹具改 FOUNDATION-01C 作者化类型/持久化门禁，也不提交伪造包或静默改写标签计数。
- 重开条件：产品提供批量初始内容创建/导入路径（一次修订写入多对象，避免 O(N²) revision 历史），或明确授权扩展首批作者化类型并接受新契约评审后再物化。
- 这是对夹具范围的取舍，不降低 PRA-05 运行时验收标准；500k fragment 成本、默认运行时接入和独立审查仍是推进默认前的阻塞项。

## 8. 后续修订：500k 低缩放 Prepared 帧 fragment 构建优化（2026-12-28）

**范围**：只优化 Prepared 路径的构建/候选查询/缓存与绘制批处理成本，保持 identity full-detail 语义、Fragment ID canonical 规范（`pra05.fragment.v1/<sha256>`）、分块归属/裁剪语义、缓存容量与失效边界不变；不引入几何简化或可见集裁剪，不改默认运行时。

**实现要点**：

- `PreparedSceneContentBuilder.BuildDrawItems`：移除 HashSet 重复去重（源顺序本身保证唯一），预解析每项 `sourceSnapshot.GetSourceOrder(item)` 为整数 rank 后 `Array.Sort(ranks, items)`，避免 `ImmutableArray.Sort` 比较器内重复字典查找。
- `FragmentCacheKey` 改为 `readonly record struct`；`FragmentCache` 新增 `MaxEntries` 与 `Set(key, fragment)`；`SceneChunkBuilder` 复用同一 key 查询/写入，避免二次构造。
- 可见候选数超过 fragment 缓存条目上限时，本帧绕过 fragment 缓存（仍保留 chunk 缓存与双上限断言），消除 500k 必然 LRU 抖动但零命中的查询/逐出开销。
- `ChunkGridCandidateQuery.GridCellIndex`：cell 从保存 `SnapshotSpatialIndexEntry[]`/HashSet/字符串排序改为保存 `_entries` + 每 cell `int[]` ordinal；多 cell 查询收集 ordinal 后 `ordinals.Sort()` 去重映射；单 cell 走快路径；结果与旧查询逐项等价。
- `PreparedSceneTiming` 新增 `CandidateQueryMilliseconds` / `ChunkBuildMilliseconds` / `DrawBatchMilliseconds` 阶段计时（默认 0 兼容旧构造测试）；基准记录对应 `MaxCandidateQueryMs` / `MaxChunkBuildMs` / `MaxDrawBatchMs`。
- `RenderFragmentFactory.CreateForBounds`：line/polygon 几何完全落在 clip 矩形内时走无裁剪快路径，复用源 `Parts`/`Polygons` 与 `GeometryBounds`，顶点数直接统计源顶点；`RenderFragment` 派生几何集合由 `ImmutableArray<T>` 改为 `IReadOnlyList<T>`（null 用 `Array.Empty<T>()`），去掉每 fragment 的 `ToImmutableArray()` 拷贝。
- Fragment ID 无字符串中间分配：`RenderFragment.ComputeFragmentId` 用 `ArrayPool<byte>` 写 UTF-8 canonical 字段 + `SHA256.HashData` + `Convert.ToHexStringLower`；新增 `ChunkAddress.TryWriteCanonicalUtf8` 与 `SceneContentFingerprint.WriteCanonicalText` 直接写地址/指纹字节；修正 header `pra05-fragment-v1` 为无长度前缀的原始字节（与 legacy `StringBuilder` 规范一致），并新增 `Fragment_Identity_MatchesPra05V1CanonicalSha256Format_ForContainedAndClippedItems` 以测试内 legacy 编码器对比 contained point 与 clipped line 的精确 SHA-256 ID。

**500k 复测（`formal-vectors-500k`，同基准配置，Debug，单次运行）**：

| 指标 | 优化前（`9a78640c` 证据） | 优化后（本轮证据） | 变化 |
|---|---|---|---|
| 连续缩放 5 步准备总耗时 | 49,457.5 ms | **12,354.2 ms** | 约 4.0× 降低 |
| 最大单帧准备 | 28,700.83 ms | **6,781.87 ms** | 约 4.2× 降低 |
| 最大候选查询 / chunk 构建 / draw batch | 未分阶段 | **839.98 / 5,464.82 / 536.49 ms** | 候选与绘制批已非主因，chunk 构建仍为主 |
| 采样帧渲染最大 | — | **2,427.19 ms** | 仅 3 个采样帧计时，非实时帧 |
| 单帧最大 fragment / draw item | 515,442 / 500,000 | 515,442 / 500,000 | 语义不变 |
| fragment 缓存 miss / evict / peak bytes | 1,041,469 / 1,027,026 / 1,206,544 | **1,820 / 0 / 523,920** | 可见候选超 4096 的帧绕过 fragment 缓存；pan 小帧仍正常缓存 |
| chunk 缓存 hit/miss/evict, peak bytes | 52 / 5,128 / 2,881 / 134,217,680 | 52 / 5,128 / 2,881 / 134,217,680 | 语义与预算不变 |

其他代表夹具同轮复测：`dense-urban-20k` 缩放总 5,689.8 → **2,747.3 ms**、最大 265.38 → **116.15 ms**；`mixed-vector-raster-25k` 2,690.3 → **1,242.9 ms**、最大 519.72 → **307.61 ms**；`formal-vectors-100k` 3,244.3 → **1,516.6 ms**、最大 2,639.19 → **1,358.42 ms**；`formal-vectors-300k` 9,360.1 → **4,441.6 ms**、最大 7,096.88 → **3,968.98 ms**（完整 8 夹具表见 `PRA-05-PARAMETER-DECISION-v0.1.md` §2）。

**证据与验证**：

- 已重新生成 `docs/map-engine/PRA-05-BASELINE-EVIDENCE-v0.1.json`（`pra05-baseline-v2`，`generatedAtUtc = 2026-12-28T18:28:18.0670566+08:00`）：8 个合成夹具全部完成（含 100k/300k/500k 的 5 zoom + 2 pan Prepared 采样），总运行约 1m19s；`authoredDenseCity` 说明同步更新为 `DEFERRED at P05-00 (2026-12-28 product decision)`，`authored-dense-city-1200` 仍未物化且不在证据中（理由见 §7）。
- Presentation 全量 **493 通过 / 0 失败**；Desktop `Pra05PreparedRenderingTests` **5 通过 / 0 失败**；Debug 全解决方案 **2,474 通过 / 0 失败**；Release 构建 0 错误、Release 全量 **2,470 通过 / 0 失败**（少 4 条既有 `#if DEBUG` 测试）。
- **仍未完成/风险**：500k 最大单帧 6.78 s 仍非可交互低缩放全图预算，主因剩余为 identity full-detail 下约 515k fragment/draw item 构建（chunk build 5.46 s）；进一步下降需要可见集/LOD/简化策略或缓存预算调整，属于产品/契约决策，本轮未改变语义。默认运行时未接入、参数未冻结、独立审查未进行、authored 包延后均保持未变；本报告不构成独立审查或生产验收。

## 9. 后续修订：FragmentId 懒计算（2026-12-28）

**范围**：仅消除缓存旁路帧上不必要的 Fragment ID 计算；identity full-detail、canonical `pra05.fragment.v1/<sha256>` 值、分块归属/裁剪、缓存容量与失效边界均不变。

**实现**：`RenderFragment.FragmentId` 从构造时预计算字符串改为基于不可变字段（地址、源 item、LOD policy/level/representation、clip 算法版本、identity clip bounds、large-feature 标记、ordinal）的懒计算 getter，并把 `ComputeFragmentId` 调整为 `RenderFragmentFactory` internal 供 getter 使用。`FragmentCacheKey`/缓存路径、chunk 诊断、绘制批与命中测试都不依赖预计算 ID；缓存旁路帧不再为每个 fragment 计算 SHA-256/十六进制字符串，任何读取 `FragmentId` 的调用方仍得到同一 canonical ID（`Fragment_Identity_MatchesPra05V1CanonicalSha256Format_ForContainedAndClippedItems` 精确 SHA-256 回归保持通过）。

**复测（同配置 Debug 单次运行，替换 §8 数字为最新证据）**：

| 指标 | §8（`d5568de1` 证据） | 本轮（懒计算 ID） | 累计相对 `9a78640c` |
|---|---:|---:|---:|
| formal-vectors-500k 缩放总准备 | 12,354.2 ms | **11,109.2 ms** | 49,457.5 ms → 11,109.2 ms（约 4.45×） |
| formal-vectors-500k 最大单帧准备 | 6,781.87 ms | **5,572.92 ms** | 28,700.83 ms → 5,572.92 ms（约 5.15×） |
| 最大阶段 candidate / chunk / drawBatch | 839.98 / 5,464.82 / 536.49 ms | **888.51 / 4,668.54 / 563.93 ms** | chunk 构建约减少 0.8 s |
| formal-vectors-100k 缩放总 / 最大 | 1,516.6 / 1,358.42 ms | **1,247.3 / 1,115.42 ms** | 3,244.3 / 2,639.19 ms |
| formal-vectors-300k 缩放总 / 最大 | 4,441.6 / 3,968.98 ms | **3,510.2 / 3,070.88 ms** | 9,360.1 / 7,096.88 ms |
| dense-urban-20k 缩放总 / 最大 | 2,747.3 / 116.15 ms | **2,184.1 / 77.63 ms** | 5,689.8 / 265.38 ms |
| mixed-vector-raster-25k 缩放总 / 最大 | 1,242.9 / 307.61 ms | **1,005.7 / 230.80 ms** | 2,690.3 / 519.72 ms |
| 500k 采样帧渲染最大 | 2,427.19 ms | **2,439.33 ms** | 单次运行波动 |

**证据与验证**：已重新生成 `docs/map-engine/PRA-05-BASELINE-EVIDENCE-v0.1.json`（`generatedAtUtc = 2026-12-28T19:06:58.0798251+08:00`，8 个合成夹具，总运行约 1m14s）；参数决策 §2 表/§2.2/§2.3/§3 同步更新。Presentation 全量 **493 通过 / 0 失败**；Desktop `Pra05PreparedRenderingTests` **5 通过 / 0 失败**；Debug 全解决方案 **2,474 通过 / 0 失败**；Release 构建 0 错误、Release 全量 **2,470 通过 / 0 失败**。

**仍未完成/风险**：500k 最大单帧 5.57 s 仍非可交互低缩放全图预算，剩余主因仍是 identity full-detail 下约 515k fragment/draw item 的 chunk 构建（4.67 s）；继续下降需要可见集/LOD 简化策略或缓存/分批预算决定。默认运行时未接入、参数未冻结、独立审查未进行、authored 包延后均保持未变；本报告不构成独立审查或生产验收。

## 10. 后续修订：chunk 候选排除 Large Feature 与大跨度条目 unindexed（2026-12-28）

**问题定位**：在 500k 夹具上阶段计时显示 chunk build 的最大耗时不是 fragment 裁剪本身（contained 线约 65 ms、clipped 线约 149 ms），而是每个 chunk 都对同一批跨越整图的 Large Feature 重复做 `IsLargeFeature` 判断和候选遍历——约 37,957 个 Large Feature 候选按 cell 重复出现，使 2,560 个 chunk 累计重复扫描上亿次；同时顶层可见候选查询的 cell 索引把大跨度条目重复计入成百上千 cell。

**实现**：

- `ChunkGridCandidateQuery` 新增 internal `QueryNonLarge(snapshot, bounds, policy)` 与 `NonLargeChunkCandidateQuery`：按 `(snapshot, LargeFeaturePolicy)` 缓存一个独立的非 Large Feature cell 索引；构建该索引时跳过 Large Feature（保留点对象永不分类为 Large Feature 的规则），并复用已解析 `ChunkRange` 通过 `LargeFeaturePolicy.IsLargeFeatureRange` 判断，避免重复解析。结果保持资格过滤、保守 RenderBounds 重叠、ordinal 稳定排序、无重复。
- `SceneChunkBuilder.BuildChunk` 增加可选参数 `largeFeaturesAlreadyFiltered = false`；默认调用（含既有直接调用测试）行为完全不变；Prepared 路径传入 true，不再逐 chunk 收集随后被丢弃的 Large Feature 列表，Large Feature 仍由 builder 在顶层可见候选上统一收集、去重、按 ItemId 排序并生成 viewport-scoped fragment。
- `GridCellIndex.Build` 将网格跨度 >256 cell 的大跨度条目放入 `unindexed` 列表（查询时仍做精确 RenderBounds 重叠过滤并参与 ordinal 排序），避免单个 ordinal 在成百上千 cell 重复出现；普通 `Query` 与线性 `SnapshotSpatialIndexQuery` 结果逐项一致。
- 新增回归测试 `ChunkGridCandidateQuery_HugeUnindexedBounds_StillMatchLinearIndex`；既有 `LargeFeature_UsesDedicatedCandidatePath_NoChunkDuplication` 在实现过程中捕获并修正了“点对象 RenderBounds 因样式 margin 跨多 cell 被误分类为 Large Feature”的问题，最终通过。

**复测（替换 §8/§9 数字为最新证据）**：

| 指标 | §9（`3f6e13ad` 证据） | 本轮 | 累计相对 `9a78640c` |
|---|---:|---:|---:|
| formal-vectors-500k 缩放总准备 | 11,109.2 ms | **5,746.7 ms** | 49,457.5 ms → 5,746.7 ms（约 8.6×） |
| formal-vectors-500k 最大单帧准备 | 5,572.92 ms | **3,575.07 ms** | 28,700.83 ms → 3,575.07 ms（约 8.0×） |
| 最大阶段 candidate / chunk / drawBatch | 888.51 / 4,668.54 / 563.93 ms | **1,079.92 / 2,026.79 / 472.33 ms** | chunk 构建约降 56% |
| formal-vectors-500k 最大 fragment / Large Feature 候选数 | 515,442 / 37,957 | **515,442 / 37,957** | 语义与集合不变 |
| 500k 缓存 hit/miss/evict, fragment miss/evict, peak bytes | 52/5,128/2,881; 1,820/0; 523,920 | **完全一致** | 缓存边界未变 |
| formal-vectors-100k 缩放总 / 最大 | 1,247.3 / 1,115.42 ms | **728.4 / 593.91 ms** | 3,244.3 / 2,639.19 ms |
| formal-vectors-300k 缩放总 / 最大 | 3,510.2 / 3,070.88 ms | **2,211.5 / 1,665.55 ms** | 9,360.1 / 7,096.88 ms |
| dense-urban-20k 缩放总 / 最大 | 2,184.1 / 77.63 ms | **2,321.6 / 88.69 ms** | 5,689.8 / 265.38 ms（较小规模受单次运行波动） |
| mixed-vector-raster-25k 缩放总 / 最大 | 1,005.7 / 230.80 ms | **1,176.8 / 132.88 ms** | 2,690.3 / 519.72 ms |
| 500k 采样帧渲染最大 | 2,439.33 ms | **3,177.53 ms** | CPU 软件光栅单次运行波动，本轮未改渲染路径 |

**证据与验证**：已重新生成 `docs/map-engine/PRA-05-BASELINE-EVIDENCE-v0.1.json`（`generatedAtUtc = 2026-12-28T23:32:48.1645060+08:00`，8 个合成夹具全部完成，总运行约 1m18s）；参数决策 §2 表/§2.2/§2.3/§3 同步更新。Presentation 全量 **494 通过 / 0 失败**（含新增 unindexed 大边界查询回归）；Desktop `Pra05PreparedRenderingTests` **5 通过 / 0 失败**；Debug 全解决方案 **2,475 通过 / 0 失败**；Release 构建 0 错误、Release 全量 **2,471 通过 / 0 失败**。

**仍未完成/风险**：500k 最大单帧 3.58 s、总 5.75 s 已比初始降低约一个数量级，但仍非可交互低缩放全图预算；剩余成本主要是首次全量/非 Large 索引构建、identity full-detail 下 515k fragment 构建与对象/缓存内存压力，以及 CPU 软件光栅渲染采样约 3.18 s。继续下降需要可见集/LOD 简化、缓存/分批预算或渲染批处理决策；默认运行时未接入、参数未冻结、独立审查未进行、authored 包延后均保持未变；本报告不构成独立审查或生产验收。

## 11. 后续修订：大帧 chunk 并行预构建与索引单飞（2026-12-29）

**范围与语义**：仅优化无 fragment 缓存大帧的 chunk 构建调度与非 Large 索引初始化；identity full-detail、Fragment ID 格式、分块裁剪、缓存容量/失效边界、LRU 顺序与驱逐、Large Feature 集合、唯一性/排序/输出均不变。

**实现**：

- `ChunkGridCandidateQuery` 的非 Large 索引缓存值改为 `Lazy<GridCellIndex>`（`ExecutionAndPublication`）并新增 internal `GetOrCreateNonLargeIndex`，Prepared 构建在 chunk 构建前预建一次；修复并行 worker 同时进入 `ConcurrentDictionary.GetOrAdd` 时可能重复构建同一 500k 条索引的问题。
- `BoundedLruCache` / `ChunkSceneCache` 新增 internal `TryPeek`（只读查表，不改 LRU 顺序、不更新 hit/miss 计数）。`PreparedSceneContentBuilder.Build` 在 `effectiveFragmentCache is null`、可见 chunk 数 ≥64 且可见候选数 ≥20,000 时，先用 `TryPeek` 筛出未命中 chunk，在最多 `Math.Min(8, Environment.ProcessorCount)` 个并行工作线程上通过 `SceneChunkBuilder.BuildChunk` 预构建，再按原顺序回放权威 `TryGet`/`Set` 循环。并行阶段捕获的异常按原顺序重新抛出或映射为 `InvalidPartitionGeometry`，不改变单线程失败选择；小规模/稀疏夹具（候选数 <20,000）保持串行，避免并行调度开销。
- `SceneChunkBuilder.BuildChunk` 按候选数预分配 fragment 列表容量，减少每个 chunk 的 List 扩容拷贝。

**复测（同配置 Debug 单次运行，最新证据替换 §8–§10 数字）**：

| 指标 | §10（`6154fca0` 证据） | 本轮 | 累计相对 `9a78640c` |
|---|---:|---:|---:|
| formal-vectors-500k 缩放总准备 | 5,746.7 ms | **4,447.1 ms** | 49,457.5 ms → 4,447.1 ms（约 11.1×） |
| formal-vectors-500k 最大单帧准备 | 3,575.07 ms | **2,307.77 ms** | 28,700.83 ms → 2,307.77 ms（约 12.4×） |
| 最大阶段 candidate / chunk / drawBatch | 1,079.92 / 2,026.79 / 472.33 ms | **900.39 / 1,211.31 / 553.15 ms** | chunk 再降约 40% |
| formal-vectors-500k 最大 fragment / Large Feature 候选数 | 515,442 / 37,957 | **515,442 / 37,957** | 语义与集合不变 |
| 500k 缓存 hit/miss/evict, fragment miss/evict, peak bytes | 52/5,128/2,881; 1,820/0; 523,920 | **完全一致** | 缓存边界与统计不变 |
| formal-vectors-100k 缩放总 / 最大 | 728.4 / 593.91 ms | **771.9 / 532.81 ms** | 单次运行波动 |
| formal-vectors-300k 缩放总 / 最大 | 2,211.5 / 1,665.55 ms | **1,911.0 / 1,355.62 ms** | 9,360.1 / 7,096.88 ms |
| dense-urban-20k 缩放总 / 最大 | 2,321.6 / 88.69 ms | **2,380.1 / 74.10 ms** | 5,689.8 / 265.38 ms |
| mixed-vector-raster-25k 缩放总 / 最大 | 1,176.8 / 132.88 ms | **999.5 / 96.61 ms** | 2,690.3 / 519.72 ms |
| long-corridors-1152 / large-polygons-2144 最大 | 13.40 / 20.61 ms | **14.77 / 19.72 ms** | 小夹具沿用串行路径 |

**证据与验证**：已重新生成 `docs/map-engine/PRA-05-BASELINE-EVIDENCE-v0.1.json`（`generatedAtUtc = 2026-12-29T01:46:17.5719248+08:00`，总运行约 1m13s，8 个合成夹具全部完成）；参数决策 §2 表/§2.2/§2.3/§3 同步更新。Presentation 全量 **494 通过 / 0 失败**；Desktop `Pra05PreparedRenderingTests` **5 通过 / 0 失败**；Debug 构建 0 错误、全解决方案 **2,475 通过 / 0 失败**；Release 构建 0 错误、全量 **2,471 通过 / 0 失败**（少 4 条既有 `#if DEBUG` 测试）。

**仍未完成/风险**：500k 最大单帧 2.31 s、总 4.45 s 仍非可交互低缩放全图预算；chunk 1.21 s、candidate 0.90 s、CPU 软件光栅 renderMax 2.38 s。并行受分配/GC 与 128 MiB chunk 缓存保留压力限制，收益为中等；进一步下降需要可见集/LOD 简化、缓存/分批预算或渲染批处理决策。默认运行时未接入、参数未冻结、独立审查未进行、authored 包延后均保持未变；本报告不构成独立审查或生产验收。

## 12. 后续决策与修订：渲染器 paint 缓存与 path 复用（2026-12-29）

**决策**：在 PRA-05 V1 恒等全细节语义不变的前提下，暂不引入有损 LOD/可见集简化，也不把默认运行时直接切到尚未验证的 Prepared 路径；先消除渲染器中每要素重复创建 `SKPaint`/`SKPath` 的确定性分配开销，该优化对 CPU 软件光栅与后续 GPU 后端均有效且不改变像素契约。

**实现**：`MapSceneRenderer` 在 `DrawSnapshotContent` 单帧创建 `FramePaintCache`（`IDisposable`），按 `SKColor` 缓存填充 paint、按 `(SKColor, 设备线宽)` 缓存描边 paint，帧末统一释放；`DrawPolygonItem`/`DrawLineItem` 将 `SKPath` 提升到要素级循环外，逐 polygon/part `Reset()` 并恢复 EvenOdd 填充；legacy 与 Prepared 路径共用同一渲染辅助路径。像素等价/跨 seam/标签渲染测试均保持通过。

**复测（替换 §11 数字为最新证据）**：

| 指标 | §11（`fadefe85` 证据） | 本轮 | 累计相对 `9a78640c` |
|---|---:|---:|---:|
| formal-vectors-500k 缩放总准备 | 4,447.1 ms | **4,266.6 ms** | 49,457.5 ms → 4,266.6 ms（约 11.6×） |
| formal-vectors-500k 最大单帧准备 | 2,307.77 ms | **2,337.50 ms** | 28,700.83 ms → 2,337.50 ms（约 12.3×） |
| 最大阶段 candidate / chunk / drawBatch | 900.39 / 1,211.31 / 553.15 ms | **907.56 / 1,025.79 / 543.63 ms** | chunk 继续下降 |
| 500k 采样帧 renderMax | 2,376.48 ms | **2,686.53 ms**（定向 500k 单次 2,171.87 ms） | CPU 软件光栅单次波动，不以单次值作稳定结论 |
| formal-vectors-500k 最大 fragment / Large Feature 候选数 / 缓存统计 | 515,442 / 37,957；52/5,128/2,881 | **完全一致** | 语义、集合与缓存边界不变 |
| formal-vectors-100k 缩放总 / 最大 | 771.9 / 532.81 ms | **851.9 / 633.21 ms** | 单次运行波动 |
| formal-vectors-300k 缩放总 / 最大 | 1,911.0 / 1,355.62 ms | **1,823.1 / 1,357.87 ms** | — |
| dense-urban-20k 缩放总 / 最大 | 2,380.1 / 74.10 ms | **2,368.0 / 75.83 ms**（renderMax 142.48 → 117.76 ms） | — |
| mixed-vector-raster-25k 缩放总 / 最大 | 999.5 / 96.61 ms | **1,008.4 / 103.81 ms**（renderMax 163.88 → 155.63 ms） | — |

**证据与验证**：已重新生成 `docs/map-engine/PRA-05-BASELINE-EVIDENCE-v0.1.json`（`generatedAtUtc = 2026-12-29T01:54:45.2122837+08:00`，总运行约 1m09s，8 个合成夹具全部完成）；参数决策 §2 表/§2.2/§2.3/§3 同步更新。Presentation 全量 **494 通过 / 0 失败**；Desktop 全量 **575 通过 / 0 失败**；Debug 构建 0 错误、全解决方案 **2,475 通过 / 0 失败**；Release 构建 0 错误、全量 **2,471 通过 / 0 失败**。

**仍未完成/风险**：500k 最大单帧约 2.34 s、总 4.27 s；chunk 约 1.03 s、candidate 约 0.91 s，CPU 软件光栅渲染约 2.2–2.7 s。渲染分配复用未改变恒等全细节的几何数量成本；是否引入 GPU 渲染后端、LOD 简化/可见集或接受预算并接入默认运行时仍需后续产品/架构决定。默认运行时未接入、参数未冻结、独立审查未进行、authored 包延后均保持未变；本报告不构成独立审查或生产验收。

## 13. 后续修订：Prepared 路径接入默认桌面运行时（2026-12-29）

**范围**：在 `79d61fae` 基础上把 PRA-05 Prepared 帧接入 Desktop 窗口运行时，作为显式可注入的运行时配置启用，同时保留无配置时的 legacy 行为可回退。保持 identity full-detail 语义、Fragment ID 规范、缓存/裁剪边界、发布器唯一发布权威、关闭子序与既有 `CloseStageLog` 锚点不变；未引入有损 LOD/GPU。

**实现**：

- 新增 `WorldView.Presentation/Scene/Preparation/PreparedViewportSession.cs`：每视口一个 Prepared 会话，按 `MapId` 懒创建 `ChunkPreparationCoordinator`；相同 `(source, request)` 去重，视口变化 latest-request-wins；由发布器 `AllocateCandidateVersion()` 提供单调快照版本；`FramePublished` 从工作线程通知，`ResolveSnapshot(base, request)` 仅当 base 仍等于已调度/已准备的源快照且请求一致时返回 Prepared 帧，否则回退 base（避免新视口借用旧视口裁剪结果或新源借用旧 Prepared 帧）；`Reset`/`Dispose` 释放并拒绝迟到结果。
- `ChunkPreparationCoordinator` 增加可选 `Func<long>? snapshotVersionProvider` 构造参数（默认 null 保持原内部版本递增语义）；未改变 Prepared 构建、缓存与发布时机。
- 新增 `WorldView.Desktop/Rendering/PreparedViewportRuntimeConfig.cs`：公开可注入配置 record，`BenchmarkCandidate` 仍采用基准候选值（512 网格、span > 4、identity full-detail、4096 项/128 MiB 双缓存、75 ms 调度防抖；**仍是候选，未冻结为产品默认值**）。
- `MapViewportBinding`：构造可选传入 `PreparedViewportRuntimeConfig`；在 `RequestSceneAsync` 当前请求完成、`OnViewportChanged`、`SetCamera`、`ClearDemoScene` 与 `CaptureFrame`（默认相机应用后）触发 Prepared 调度；仅在未关闭、无 Demo 场景、宽高有效且源快照为 SCID/2 时调度；`CaptureFrame` 消费与当前请求匹配的 Prepared 帧；`FramePublished` 回调经 `MapViewportControl.NotifyPreparedFrameAvailable()` 从工作线程投递 UI `InvalidateVisual`；关闭时在 coordinator 阶段前释放会话且不新增 `CloseStageLog` 项。
- `MapViewportControl` 增加工作线程安全的 `NotifyPreparedFrameAvailable`；`ProjectWorkspaceViewModel` 增加可选 `preparedPresentationConfig` 并在有真实内容准备工厂时传给 Binding；`Program` 生产组合根为真实地图工作区显式注入 `PreparedViewportRuntimeConfig.BenchmarkCandidate`。测试/无配置构造仍走 legacy。

**验证**：

- Presentation 新增 3 条 `PreparedViewportSession` 测试（发布/去重/发布器版本单调、请求不匹配回退 base、失败保留上一 Prepared 帧/Reset 回退、Dispose 拒绝调度）；全量 **497 通过 / 0 失败**（较上轮 +3）。
- Desktop 新增 2 条运行时集成测试（启用 Prepared 后源快照先发布、Prepared 帧发布并随相机更新、关闭顺序日志仍为 `is_closed→coordinator_closed→publisher_disposed→renderer_disposed`、会话释放；无配置时保持 legacy）；全量 **577 通过 / 0 失败**（较上轮 +2）。
- Debug 全解决方案构建 0 错误、测试 **2,480 通过 / 0 失败**；Release 构建 0 错误、测试 **2,476 通过 / 0 失败**（少 4 条既有 `#if DEBUG` 测试）。
- **Windows 真实窗口冒烟（PASS，截图证据已归档）**：用现有 E2E 测试钩子导出真实 `.wvproject`（`WV_I7_GUI_FIXTURE_OUT`），启动 Debug `WorldView.Desktop.exe`，经“浏览项目包→打开项目→打开地图”打开 `I7 populated map`：默认取景显示 267%，状态栏显示“场景已发布（快照 v1）”，几何与标签（Island/River/Spring/Second spring）正常绘制；点击工具栏 `−` 到 222%、`+` 回 267%，相机读数与画面同步重绘、无异常或空白帧，退出正常。另在 `4c70e207` 上用 UI Automation + `CopyFromScreen` 捕获真实窗口截图（269% 初始 / 224% 缩小，四个标签均可见），归档于 `docs/map-engine/PRA-05-WINDOWS-REAL-WINDOW-SMOKE-v0.1/`（含 README、环境、步骤与 Windows-only 限制）。
- 既有 8 夹具基准证据 `PRA-05-BASELINE-EVIDENCE-v0.1.json` 仍对应 `79d61fae` 的 Prepared 核心路径；本轮仅接入运行时与调度，不改变基准构建/渲染算法与测量口径。

**仍未完成/风险**：运行时配置值仍是未冻结候选；500k 全图最大单帧仍约 2.34 s（非实时），GPU/LOD 简化未启用；Prepared 发布与源快照发布的双版本在发布器单调分配下工作，但真实窗口延迟/内存占用仍需后续性能观测；独立审查未进行，authored dense-city 仍延后。本记录不构成独立审查或生产验收。

## 14. 后续修订：渲染器帧级复用 SKPath（2026-12-29）

**决策**：在恒等全细节语义与绘制顺序不变的前提下，继续消除渲染热路径的逐要素原生对象分配，不引入 GPU/LOD 或像素行为变化。

**实现**：`MapSceneRenderer.DrawSnapshotContent` 在单帧 `using` 作用域内创建一条 `SKPath scratchPath`，与 `FramePaintCache` 同生命周期；`DrawPreparedContent` 与 legacy 循环把同一 scratch path 传给 `DrawPolygonItem`/`DrawLineItem`，多边形逐 polygon、折线逐 part 前 `Reset()`，并保持多边形 `EvenOdd` 填充类型。像素等价、跨 seam、Prepared 渲染及标签测试全部保持通过。

**复测（单次运行，Debug）**：全 8 夹具证据已重生成，`generatedAtUtc = 2026-12-29T01:45:22.2861962+00:00`，`schemaVersion = pra05-baseline-v2`。`formal-vectors-500k`：缩放准备总/最大 `4,402.5 / 2,493.77 ms`（上轮 `4,266.6 / 2,337.50 ms`，属单次运行波动；分阶段最大 candidate/chunk/drawBatch `1,011.37 / 1,024.62 / 492.60 ms`），Prepared 渲染采样 `renderTotal/renderMax = 4,577.6 / 2,328.23 ms`（上轮 `5,272.2 / 2,686.53 ms`），全帧渲染最大 `2,507.05 ms`（上轮 `2,686.53 ms`）；最大 fragment `515,442`、Large Feature 候选 `37,957`、chunk 缓存 `52/5,128/2,881/134,217,728`、fragment 缓存 `1,820/0/523,920` 完全不变。定向 500k 单帧采样分配：首帧 `323.6 MB → 308.4 MB`、末帧 `120.0 MB → 104.0 MB`（约 `15 MB/帧` 原生路径分配消除），耗时受 CPU 软件光栅波动影响不单独作为稳定收益结论。`formal-vectors-100k` 缩放总/最大 `758.6 / 550.45 ms`，`300k` `1,953.9 / 1,410.69 ms`，`dense-urban-20k` `2,566.9 / 76.94 ms`（renderMax 122.79 ms），`mixed-vector-raster-25k` `1,063.7 / 106.45 ms`（renderMax 161.67 ms），`long-corridors` 最大 `15.15 ms`，`large-polygons` 最大 `20.40 ms`，`multilingual` 最大 `25.76 ms`。

**验证**：Presentation `497` 通过、Desktop `577` 通过、Debug 全解决方案 `2,480` 通过 / 0 失败、Release `2,476` 通过 / 0 失败；构建 0 错误。像素等价与 Prepared 渲染测试通过。

**仍未完成/风险**：500k 最大单帧仍约 `2.3–2.5 s`，非实时；参数仍未冻结、GPU/LOD 未启用、独立审查未进行、authored dense-city 延后。本记录不构成独立审查或生产验收。


## 15. 后续修订：网格候选查询大结果 bitset 物化（2026-12-29）

**决策**：在不改变 Prepared 候选语义（eligible、保守 RenderBounds 重叠、稳定 ItemId ordinal 顺序、无重复）与 identity full-detail 的前提下，继续降低大视口候选查询的 CPU 成本，不引入 GPU/LOD。

**实现**：`ChunkGridCandidateQuery.GridCellIndex.Query` 在多 cell 查询收集的 ordinal 数量超过 4096 时，走 `MaterializeWithBitset`：用 bitset 标记 ordinal，再按 ordinal 升序扫描 `_entries` 物化结果，替代 `List<int>.Sort()` + 去重循环；单 cell 路径与小结果路径保持原实现和顺序。新增 `Pra05CoreContractTests.ChunkGridCandidateQuery_LargeMultiCellResult_UsesBitsetPathAndMatchesLinearIndex`，覆盖 4,200 点 + 跨 4 cell 多边形（重复 ordinal 去重），结果与 `SnapshotSpatialIndex.Query` 逐项一致。构建/调优过程中评估过双遍 CSR cell 构建，但两遍重算 grid range 使 candidate 阶段回退，未保留；最终只保留 bitset 物化与现有单遍构建。

**复测（单次运行，Debug）**：全 8 夹具证据已重生成，`generatedAtUtc = 2026-12-29T07:07:18.9049599+00:00`，`schemaVersion = pra05-baseline-v2`。`formal-vectors-500k`：缩放准备总/最大 `3,960.14 / 2,151.78 ms`（上轮 `4,402.5 / 2,493.77 ms`），分阶段最大 candidate/chunk/drawBatch `798.42 / 1,142.31 / 451.21 ms`（上轮 `1,011.37 / 1,024.62 / 492.60 ms`；candidate/draw 下降，chunk 单次波动上升），Prepared 渲染采样 `renderTotal/renderMax = 4,032.60 / 2,033.25 ms`（上轮 `4,577.56 / 2,328.23 ms`），全帧渲染最大 `2,092.05 ms`（上轮 `2,507.05 ms`）；最大 fragment `515,442`、Large Feature 候选 `37,957`、最大 draw item `500,000`、chunk 缓存 `52/5,128/2,881/134,217,728`、fragment 缓存 `1,820/0/523,920` 完全不变。`formal-vectors-100k` 缩放总/最大 `599.33 / 475.70 ms`，`300k` `1,650.23 / 1,234.38 ms`，`dense-urban-20k` `2,349.47 / 72.66 ms`（renderMax 124.33 ms），`mixed-vector-raster-25k` `818.29 / 90.70 ms`（renderMax 140.43 ms），`long-corridors` 最大 `13.81 ms`，`large-polygons` 最大 `19.32 ms`，`multilingual` 最大 `19.89 ms`。

**验证**：Presentation `498` 通过（较上轮 +1）、Desktop `577` 通过、Debug 全解决方案构建 0 错误、`2,481` 通过 / 0 失败；Release 构建 0 错误、`2,477` 通过 / 0 失败（少 4 条既有 `#if DEBUG` 测试）。候选查询合同测试与大结果 bitset 路径测试通过。

**仍未完成/风险**：500k 最大单帧约 `2.0–2.15 s`，仍非实时；chunk 构建约 `1.0–1.14 s` 仍是最大准备阶段之一；参数未冻结、GPU/LOD 未启用、独立审查未进行、authored dense-city 延后均未变。本记录不构成独立审查或生产验收。

## 16. 后续修订：低缩放确定性可见集预算 opt-in 实现（2026-12-29）

**决策**：按 `PRA-05-OVERVIEW-VISIBLE-SET-DESIGN-v0.1.md` §7，以 **opt-in 候选策略**实现确定性可见集预算；默认运行时保持 identity full-detail（`OverviewVisibleSetPolicy = null`），不冻结 5k/10k/20k/50k 数值，不改变 Fragment ID、裁剪边界、LOD/representation、标签布局规则或源快照/发布器权威。

**实现**：
- 新增 `OverviewVisibleSetPolicy(PolicyVersion, MaxDrawItems)`：校验策略版本非空、预算 ≥1；`IdentityKey = "{PolicyVersion}:max={MaxDrawItems}"`。`ChunkPreparationOptions` 末尾新增可选 `OverviewVisibleSetPolicy?`。
- `PreparedSceneContentBuilder.Build` 在 `visibleCandidates` 候选查询后执行 `ApplyOverviewVisibleSet`：候选数 ≤ 预算时直接返回原引用（与 identity 逐项一致，不排序不剔除）；超预算时按“非点优先 → `RenderBounds` 最大世界边长降序 → `ItemId` ordinal 升序”选择前 N，再按源候选顺序输出。
- 选中集合作为后续唯一权威：`SelectedCandidateQuery` 过滤 chunk 构建候选；Large Feature 仅从选中集合走原路径；`BuildDrawItems` 只消费选中集合。未选中要素不生成 fragment、不绘制。
- 诊断新增 `VisibleSetPolicyKey`（默认 `identity`）、`VisibleSetCandidateCount`、`VisibleSetSelectedCount`、`VisibleSetSuppressedCount`、`VisibleSetSelectionMilliseconds`；既有 positional 字段保持不变。
- `ChunkSceneCacheKey` / `ChunkSceneProduct` / `SceneChunkBuilder.BuildChunk` 增加 `VisibleSetPolicyKey`（默认 `identity`）；策略版本或 `MaxDrawItems` 改变产生不同缓存键并重建；`FragmentCacheKey` 不变。并行 chunk 预构建阈值跟随实际选中集合大小。
- `PreparedViewportRuntimeConfig` 末尾新增可选 `OverviewVisibleSetPolicy?`，`BenchmarkCandidate` 与 `Program` 默认仍为 null/identity。
- 基准 harness 新增 env-gated `VisibleSetSweep_WhenEnabled_WritesSeparateEvidenceJson`（`WV_PRA05_VISIBLE_SET_OUT` / `WV_PRA05_VISIBLE_SET_FIXTURES` / `WV_PRA05_VISIBLE_SET_BUDGETS`），输出独立 `schemaVersion = pra05-visible-set-sweep-v1` 证据，不覆盖 identity 基线 `PRA-05-BASELINE-EVIDENCE-v0.1.json`。

**新增测试（共 5 条）**：
- `Pra05CoreContractTests` +3：预算内 identity 等价与策略校验；非点/边长/ordinal 选择、跨构建确定性、仅选中生成 fragment/source id；chunk 缓存按预算 key 隔离并重建。
- `Pra05PreparedRenderingTests` +1：可见集 Prepared 帧命中只返回选中要素，被抑制要素点击返回 `NoHit`。
- `Pra05BaselineHarnessTests` +1：未设置环境变量时 no-op，设置后写出独立 sweep JSON。

**Sweep 证据（首次实现记录，已被 §17 优化后证据取代）**：`docs/map-engine/PRA-05-OVERVIEW-VISIBLE-SET-EVIDENCE-v0.1.json`，`schemaVersion = pra05-visible-set-sweep-v1`，`generatedAtUtc = 2026-12-29T10:33:25.1034269+00:00`，`renderMode = full`，单次 Debug 运行，范围为 `formal-vectors-100k/300k/500k` × 预算 `5000/10000/20000/50000`（`policyVersion = pra05-overview-visible-set-v1`；其余 5 个夹具未在本轮 sweep 中重复，identity 基线仍为全 8 夹具）：

| 夹具 | 预算 | 缩放总 / 最大 (ms) | Prepared renderTotal / renderMax (ms) | maxFragments | maxDrawItems | candidateMax / chunkMax (ms) | LargeFeature 候选合计 |
|---|---:|---:|---:|---:|---:|---:|---:|
| 100k | 5,000 | 546.68 / 434.34 | 608.81 / 493.94 | 2,940 | 5,000 | 187.35 / 58.42 | 7,688 |
| 100k | 10,000 | 506.30 / 392.37 | 409.48 / 295.96 | 10,004 | 10,000 | 142.16 / 78.88 | 7,688 |
| 100k | 20,000 | 467.22 / 335.26 | 496.37 / 324.86 | 21,870 | 20,000 | 146.24 / 39.77 | 7,688 |
| 100k | 50,000 | 564.37 / 384.81 | 537.13 / 304.17 | 53,135 | 50,000 | 161.87 / 49.21 | 7,688 |
| 300k | 5,000 | 1,231.01 / 990.34 | 445.50 / 282.16 | 0 | 5,000 | 497.82 / 131.51 | 13,514 |
| 300k | 10,000 | 1,164.50 / 960.41 | 705.41 / 452.90 | 651 | 10,000 | 436.94 / 106.51 | 22,672 |
| 300k | 20,000 | 1,262.16 / 978.06 | 731.11 / 444.94 | 16,701 | 20,000 | 459.12 / 52.70 | 22,672 |
| 300k | 50,000 | 1,308.05 / 1,021.03 | 891.09 / 531.33 | 54,002 | 50,000 | 468.72 / 101.31 | 22,672 |
| 500k | 5,000 | 1,966.01 / 1,633.92 | 791.80 / 366.09 | 0 | 5,000 | 777.21 / 230.32 | 15,769 |
| 500k | 10,000 | 2,054.69 / 1,677.10 | 1,077.73 / 618.63 | 0 | 10,000 | 771.56 / 245.71 | 25,769 |
| 500k | 20,000 | 1,902.37 / 1,538.38 | 1,204.21 / 611.25 | 6,265 | 20,000 | 760.61 / 55.32 | 37,957 |
| 500k | 50,000 | 2,075.63 / 1,594.49 | 1,451.24 / 707.01 | 50,127 | 50,000 | 747.76 / 117.46 | 37,957 |

**观察与风险**：
1. 500k 对比 identity 基线（缩放最大 `2,151.78 ms`、renderMax `2,033.25 ms`、maxFragments `515,442`、maxDraw `500,000`）：预算 5k 时缩放最大降至 `1,633.92 ms`、renderMax 降至 `366.09 ms`、draw 限为 `5,000`；预算 50k 时 renderMax `707.01 ms`、maxFragments `50,127`。候选查询仍约 `0.75–0.78 s`，是当前最大单阶段；所有预算下 chunk 缓存命中/未命中与可见 chunk 数相同（每轮 `2,560` 次构建），5k/10k 即使 chunk fragment 为 0 仍构建空 chunk 产品，chunkMax `230–246 ms` 仍有优化空间，本轮不扩展。
2. 500k 在 5k/10k 预算下按最大边长优先选中的全部是大型多边形，走 Large Feature 路径，`maxFragmentCount = 0`、逐帧全部小几何与点被抑制；300k/500k 最低预算均出现 `maxFragmentCount = 0` 的同类现象。该极端预算的视觉覆盖效果与标签一致性（PRA-04 全局标签仍可能显示被抑制点源的标签）尚未经低缩放真实截图与产品确认。
3. 点要素仅在非点不足预算时按 ordinal 补入，仍存在空间分布不均风险；未选中要素不可命中是本实现的帧内权威语义（V4 测试覆盖），产品是否接受低缩放“不可见不可点”待确认。
4. `Pra05CoreContractTests` 对预算内 identity 等价与超预算确定性已有覆盖，但本轮未为“Large Feature 选中项仅绘制一次”单列新测试；该路径沿用既有 Large Feature 测试与“selectedCandidates → LargeFeature”过滤实现。
5. V7 真实窗口手工冒烟截图本轮未重新采集；默认运行时 `OverviewVisibleSetPolicy = null` 与原路径一致，既有 Prepared 像素等价/跨 seam/标签/真实窗口证据与全量回归测试保持通过。若后续把预算接入默认运行时，需补低缩放真实窗口截图与独立审查。
6. 预算数值、点抽样策略、标签与命中产品语义均未冻结；默认运行时仍为 identity full-detail；本实现不构成独立审查或生产验收。

**验证**：Presentation `501` 通过、Desktop `579` 通过；Debug 全解决方案构建 0 错误、`2,486` 通过 / 0 失败；Release 构建 0 错误、`2,482` 通过 / 0 失败（少 4 条既有 `#if DEBUG` 测试）。

**低缩放画面复核（headless，补充于提交 `00b4b22b` 后）**：基准 harness 新增可选 `WV_PRA05_VISIBLE_SET_IMAGE_DIR` 输出，对 `formal-vectors-500k` 首个连续缩放帧（`zoom=0.05`、`1600×1000`）直接渲染 identity 与 5k/20k/50k 四张 PNG，记录见 `docs/map-engine/PRA-05-OVERVIEW-VISIBLE-SET-REVIEW-v0.1/README.md` 与 `artifacts/`。观察：四帧共享相同 5,000 条 PRA-04 全局标签，标签主导画面；5k/10k 全部走 Large Feature、`maxFragments=0` 在画面上表现为小几何与点符号被抑制、部分淡绿色 `landmass` 填充缺失，并未出现布局崩坏或明显空白。与 identity 任意 RGB 不同像素占比为 5k `60.39%`、20k `20.75%`、50k `9.46%`（含底层不同引起的文字抗锯齿混色差异，不等于语义严重度）。该复核为 headless 单夹具单帧，不是真实窗口截图；预算与默认运行时仍未冻结/未接入，真实低缩放窗口与产品语义确认仍待执行。

## 17. 后续修订：候选查询全域跳过与可见集子集 chunk 查询（2026-12-29）

**背景**：§16 证据显示 visible-set 帧仍会为选中子集构建整张 500k non-Large 网格索引，且 5k/10k 全部选中 Large Feature 时仍构建 2,560 个空 chunk；同时当视口完全覆盖地图几何范围时，构建网格索引本身没有收益。

**实现**：
- `SnapshotSpatialIndex` 新增 `GeometryBounds` 聚合属性：由 `BuildEligibleEntries` 顺带累积所有 eligible 条目的几何包围盒（空索引为 Empty）；`ChunkGridCandidateQuery.Query` 在 `queryBounds` 完全包含 `GeometryBounds` 时直接调用 `sourceSnapshot.SpatialIndex.QueryAll(sourceSnapshot)`，跳过网格索引构建并保持 ordinal 顺序。
- `GridCellIndex.Build` 抽出 `BuildFromEntries(IReadOnlyList<SnapshotSpatialIndexEntry>, grid, excludeLargeFeaturePolicy?)`。
- `ChunkGridCandidateQuery` 新增 `CreateSelectedNonLargeQuery(selected, grid, policy)` 与内部 `SelectedNonLargeQuery`：仅对可见集选中的子集构建 non-Large 网格索引；范围不可表示或过大时线性过滤选中集合。
- `PreparedSceneContentBuilder.Build`：当候选查询是 `ChunkGridCandidateQuery` 且 visible-set 实际缩减了候选（`selectedCandidates` 与原候选非同一引用）时，chunk 查询改为选中子集的 `SelectedNonLargeQuery`，不再构建全量 non-Large 索引，也不再经 `SelectedCandidateQuery` 包装全量查询；identity 路径仍为 `NonLargeChunkCandidateQuery` + `GetOrCreateNonLargeIndex`。

**新增测试（2 条，均在 `Pra05CoreContractTests`）**：
- `ChunkGridCandidateQuery_FullMapBounds_SkipsGridIndexAndMatchesLinearOrder`：全 `GeometryBounds` 查询返回 `QueryAll` 结果且 `IndexBuildCount == 0`；子范围查询仍构建索引并匹配线性结果顺序。
- `OverviewVisibleSet_WithLargeFeature_BuildsSelectedSubsetOnly_WithoutFullGridIndex`：预算 1 选中长线 Large Feature，断言 DrawItems 仅含该线、`LargeFeatureFragment` 1 条、chunk 无 line/point fragment，且 `ChunkGridCandidateQuery.IndexBuildCount == 0`。

**最新证据**（均由当前代码重新生成，Debug 单次运行）：
- `docs/map-engine/PRA-05-OVERVIEW-VISIBLE-SET-EVIDENCE-v0.1.json`：`generatedAtUtc = 2026-12-29T11:05:15.7895337+00:00`，3 夹具 × 4 预算：

| 夹具 | 预算 | 缩放总 / 最大 (ms) | Prepared renderMax (ms) | maxFragments | maxDrawItems | candidateMax / chunkMax (ms) |
|---|---:|---:|---:|---:|---:|---:|
| 100k | 5,000 | 353.9 / 255.1 | 157.5 | 2,940 | 5,000 | 151.2 / 15.6 |
| 100k | 10,000 | 346.2 / 208.2 | 184.3 | 10,004 | 10,000 | 108.6 / 31.4 |
| 100k | 20,000 | 409.5 / 223.9 | 188.5 | 21,870 | 20,000 | 123.7 / 21.6 |
| 100k | 50,000 | 522.0 / 207.9 | 308.6 | 53,135 | 50,000 | 110.9 / 47.2 |
| 300k | 5,000 | 792.9 / 611.5 | 304.7 | 0 | 5,000 | 332.5 / 6.8 |
| 300k | 10,000 | 849.2 / 624.7 | 405.4 | 651 | 10,000 | 317.7 / 11.1 |
| 300k | 20,000 | 948.2 / 634.9 | 473.7 | 16,701 | 20,000 | 332.7 / 29.7 |
| 300k | 50,000 | 1,197.7 / 637.3 | 450.3 | 54,002 | 50,000 | 349.9 / 96.2 |
| 500k | 5,000 | 1,351.8 / 1,054.9 | 423.8 | 0 | 5,000 | 591.3 / 6.5 |
| 500k | 10,000 | 1,372.5 / 1,046.5 | 631.9 | 0 | 10,000 | 555.4 / 6.5 |
| 500k | 20,000 | 1,480.4 / 1,062.5 | 704.4 | 6,265 | 20,000 | 581.1 / 18.2 |
| 500k | 50,000 | 1,787.1 / 1,035.2 | 708.5 | 50,127 | 50,000 | 545.0 / 217.5 |

- `docs/map-engine/PRA-05-BASELINE-EVIDENCE-v0.1.json`：`generatedAtUtc = 2026-12-29T11:08:03.6629400+00:00`，全 8 夹具 identity（`appliedRenderMode = full`）。500k：prepTotal/Max `3,126.19 / 1,296.60 ms`，candidateMax `540.59 ms`，chunkMax `841.93 ms`，drawBatchMax `422.10 ms`，renderTotal/Max `4,812.64 / 1,826.21 ms`，maxFragments `515,442`，maxDraw `500,000`（上一轮基线为 prepTotal/Max `3,960.14 / 2,151.78 ms`、renderTotal/Max `4,032.60 / 2,033.25 ms`、candidate `798.42`、chunk `1,142.31`）。100k：prep `511.77 / 273.16`、render `1,094.25 / 612.64`、maxFragments `103,135`；300k：`1,305.85 / 718.55`、render `2,555.78 / 1,234.71`、maxFragments `309,246`；dense-urban-20k `2,004.16 / 51.14`、render `5,148.44 / 142.43`；long-corridors-1152 `90.68 / 11.77`、render `305.06 / 32.06`；large-polygons-sparse-2144 `62.35 / 14.71`、render `251.81 / 32.37`；multilingual-labels-2k `107.97 / 17.56`、render `2,213.25 / 122.24`；mixed-vector-raster-25k `696.27 / 54.37`、render `3,255.25 / 157.56`。

**观察与限制**：
1. 全域查询快捷路径使首个覆盖全图的低缩放帧不再构建 500k 网格索引；但连续缩放脚本后续非全域帧仍会触发一次网格索引构建，因此 `candidateMax` 仍为数百毫秒（500k `545–591 ms`、300k `318–350 ms`），并非仍每帧构建；不同运行存在 GC/机器负载波动。
2. 可见集子集 chunk 查询使 5k/10k 不再构建全量 non-large 索引，且选中项全部为 Large Feature 时空 chunk 构建量显著减少：500k `chunkMax` 从 §16 的 `230–246 ms` 降至 `6.5 ms`；identity 路径仍须构建全量 non-Large 索引并有 2,560 个 chunk，`chunkMax 841.93 ms`，这是 20k/50k 仍有 chunk 构建成本的原因。
3. 5k/10k 全部走 Large Feature、`maxFragmentCount = 0`、全局标签一致性与不可见不可命中的产品语义均未改变，仍未冻结；默认运行时仍 identity。
4. 用当前代码重跑 headless 画面复核（`formal-vectors-500k` 四预算 PNG）：已提交的 identity/5k/20k/50k 四张 PNG 字节均未变化（`git status` 无修改），说明本轮查询优化未改变首帧绘制结果；该复核仍只是 headless 单夹具单帧，不是真实窗口截图。

**验证**：`Pra05CoreContractTests` 30 通过；`Pra05BaselineHarnessTests` 2 通过；Debug 全解决方案构建 0 错误、`2,488` 通过 / 0 失败（Presentation `503`、Desktop `579`）；Release 构建 0 错误、`2,484` 通过 / 0 失败（少 4 条 `#if DEBUG` 测试）。

## 18. 后续修订：运行时可见集预算开关与低缩放产品取舍（2026-12-29）

**产品取舍（由实现方代为决定）**：
- 默认运行时继续使用 identity full-detail；低缩放可见集预算仅通过显式环境变量启用，不影响既有真实窗口/像素等价行为。
- 若启用低缩放预算，首选候选为 `50,000`（`Pra05OverviewVisibleSetPolicyVersion = pra05-overview-visible-set-v1`）：5k/10k 在 300k/500k 会把所选大形状全部送入 Large Feature 路径并完全抑制点与小几何，不适合作为默认；50k 保留最多细节（500k 下 `maxFragments = 50,127`、renderMax 约 `708.5 ms`），20k 保留为更省性能的备选，5k/10k 仅用于压力测试。
- 命中语义按已实现的“所见即可点”（只命中 Prepared 帧的 DrawItems）执行；PRA-04 全局标签与可见集一致性仍作为待实现项，不因启用预算而宣称标签已过滤。

**实现**：`PreparedViewportRuntimeConfig` 新增 `ParseVisibleSetBudget(string? rawBudget)`（仅接受正整数，空白/非法/`0`/负数均返回 null = identity）、`OverviewVisibleSetPolicyVersion` 与 `RecommendedOverviewVisibleSetBudget = 50_000`；`Program` 在 Prepared 运行时启用时读取 `WV_PRA05_VISIBLE_SET_BUDGET`，通过 `BenchmarkCandidate with { OverviewVisibleSetPolicy = ... }` 注入。`WV_PRA05_PREPARED_RUNTIME=0` 仍关闭 Prepared 运行时。

**测试**：`PreparedViewportRuntimeConfigTests.RuntimeConfig_VisibleSetBudget_IsOptInAndParsedDefensively` 覆盖默认 null、非法值回退与 `" 50000 "` 解析；`Pra05PreparedRuntimeIntegrationTests.Binding_WithRuntimeVisibleSetBudget_PublishesReducedDrawItems` 覆盖通过 `BenchmarkCandidate with { OverviewVisibleSetPolicy = ParseVisibleSetBudget("1") }` 的运行时配置发布 Prepared 帧：2 个点只绘制 1 个，诊断 `VisibleSetCandidateCount = 2`、`VisibleSetSelectedCount = 1`、`VisibleSetSuppressedCount = 1`。全量更新为 Presentation `503`、Desktop `581`（Debug）/ `577`（Release）、Debug `2,490`、Release `2,486`，均 0 失败。

**限制**：尚未用该开关做 500k 真实窗口截图（现有真实窗口夹具为小场景）；预算数值仍不是冻结生产默认，独立审查仍未进行。

## 19. 后续修订：候选查询复用 NonLarge 索引（2026-12-29）

**背景**：§17 优化后，identity 首帧（全域）在 chunk 阶段构建了 non-Large 网格索引，但下一帧进入非全域视口时，候选查询仍重新构建一份完整 `GridCellIndex`（500k 下约 0.5–0.7 s）。

**实现**：
- `ChunkGridCandidateQuery.GridCellIndex` 记录构建时被 Large Feature 策略排除的 ordinal（`_excludedLarge`）；新增 `QueryIncludingExcludedLarge`，将 non-Large 索引查询结果与排除的 Large Feature 条目按 `ItemId` ordinal 归并，不重新排序、不构建第二份索引。
- `ChunkGridCandidateQuery` 新增 `QueryWithLargeFeaturesForPolicy`：全域视口仍直接 `QueryAll`；非全域可表示范围复用 `GetOrCreateNonLargeIndex` 并合并 Large Feature；范围不可表示或候选 cell 数 > 65,536 时仍回退 `SpatialIndex.Query`。
- `PreparedSceneContentBuilder.Build` 对 `ChunkGridCandidateQuery` 使用该组合查询；identity 路径与 visible-set 路径的 chunk 查询保持原语义，只是 identity 后续帧不再重建全量网格索引。

**新增测试（1 条，`Pra05CoreContractTests`）**：`PreparedScene_WithGridQuery_ReusesNonLargeIndexForInteriorFrame` — 同一快照连续构建全域帧与内部视口帧，两帧 DrawItems 均为 2、内部帧 LargeFeatureFragment 为 1，且 `ChunkGridCandidateQuery.IndexBuildCount == 0`。

**最新证据**（当前机器负载下单次 Debug 运行）：
- `PRA-05-BASELINE-EVIDENCE-v0.1.json`：`generatedAtUtc = 2026-12-29T12:05:00.8264579+00:00`，full 模式。500k：prepTotal/Max `2,852.82 / 1,428.14 ms`、`candidateMax = 2.47 ms`（§17 为 `540.59 ms`）、chunkMax `937.79 ms`、drawBatchMax `506.77 ms`、renderTotal/Max `5,548.68 / 2,135.46 ms`、maxFragments `515,442`；100k candidateMax `0.84 ms`、prep `407.97 / 291.56`、render `1,119.78 / 645.01`；300k candidateMax `1.55 ms`、prep `1,154.22 / 835.51`、render `2,999.75 / 1,444.01`。渲染耗时受本轮机器负载影响较上一轮偏高，候选查询下降为结构性效果。
- `PRA-05-OVERVIEW-VISIBLE-SET-EVIDENCE-v0.1.json`：`generatedAtUtc = 2026-12-29T12:05:39.9558709+00:00`。500k：5k prepTotal/Max `838.7 / 541.3`、renderMax `415.2`、candidateMax `530.1`、chunkMax `7.4`、maxFragments `0`；10k `855.1 / 525.4`、renderMax `464.3`、candidateMax `513.9`、chunkMax `7.7`、fragments `0`；20k `914.0 / 511.4`、renderMax `614.4`、candidateMax `500.7`、chunkMax `6.7`、fragments `6,265`；50k `1,141.9 / 502.5`、renderMax `692.9`、candidateMax `491.9`、chunkMax `69.5`、fragments `50,127`。visible-set 的非全域候选查询仍需首次构建 nonLarge 索引（约 0.49–0.53 s），这是当前 sweep 候选查询仍约 0.5 s 的原因。

**验证**：`Pra05CoreContractTests` 31 通过；Debug 全解决方案构建 0 错误、`2,491` 通过 / 0 失败（Presentation `504`、Desktop `581`）；Release 构建 0 错误、`2,487` 通过 / 0 失败（Presentation `504`、Desktop `577`；首次运行出现 1 条未复现失败，原样重跑全量通过）。

## 20. 后续修订：可见集候选查询使用线性源索引（2026-12-29）

**背景**：§19 后 identity 候选查询降至约 2.5 ms，但 visible-set 模式下候选查询仍首次构建全量 nonLarge 网格索引（约 0.5 s），而 visible-set 的 chunk 准备只使用选中子集，不会复用该全量索引。

**实现**：`ChunkGridCandidateQuery` 新增 `QueryLinearOrAll`（全域覆盖仍走 `QueryAll`，否则走 `SnapshotSpatialIndex.Query` 线性扫描）；`PreparedSceneContentBuilder.Build` 在 `OverviewVisibleSetPolicy is not null` 时使用该单次查询，不再为候选选择构建不会被 chunk 复用的全量网格索引；identity 路径仍使用 §19 的 nonLarge 索引复用。`OverviewVisibleSet_WithLargeFeature_BuildsSelectedSubsetOnly_WithoutFullGridIndex` 扩展现有断言：额外构建一个内部视口帧，断言仍只选中该 Large Feature 且 `IndexBuildCount == 0`。

**最新 sweep 证据**：`PRA-05-OVERVIEW-VISIBLE-SET-EVIDENCE-v0.1.json`，`generatedAtUtc = 2026-12-29T12:15:45.4244177+00:00`。500k：5k `prepTotal/Max 1,236.0 / 701.5 ms`、`candidateMax 38.2 ms`、`chunkMax 12.5 ms`、renderMax `662.2 ms`、`maxFragments 0`；10k `1,269.9 / 701.0`、candidateMax `35.1`、chunkMax `12.8`、renderMax `732.0`、fragments `0`；20k `1,296.7 / 644.8`、candidateMax `35.4`、chunkMax `17.9`、renderMax `1,043.5`、fragments `6,265`；50k `1,532.3 / 578.1`、candidateMax `33.4`、chunkMax `101.6`、renderMax `1,080.3`、fragments `50,127`。100k/300k candidateMax 分别约 `5.9–9.9 ms` / `19.6–24.0 ms`。与 §19 相比，500k 可见集 candidateMax 从 `491.9–530.1 ms` 降至 `33.4–38.2 ms`；本轮 render/prep 绝对耗时受机器负载影响偏高，不据此比较渲染回归。

**验证**：`Pra05CoreContractTests` 31 通过；Debug 全解决方案 `2,491` 通过 / 0 失败、Release `2,487` 通过 / 0 失败（Presentation `504`、Desktop Debug `581` / Release `577`）。

## 21. 后续修订：低缩放性能模式加入设置页（2026-12-29）

**产品行为**：默认关闭“低缩放大图性能模式”，保持 identity 完整显示；开启后（推荐预算 `50,000`，备选 `20,000` 更省性能）由设置页持久化，无需手工环境变量。偏好保存在 `%LOCALAPPDATA%/WorldView/preferences/app-settings.json`；重新打开地图或新开地图工作区时生效，当前已打开 Binding 不热重建。`WV_PRA05_VISIBLE_SET_BUDGET` 作为开发/测试临时覆盖仍优先于设置页（仅合法正整数值生效），`WV_PRA05_PREPARED_RUNTIME=0` 仍回退 legacy。

**实现**：新增 `WorldView.Desktop.Settings.JsonAppSettingsStore`、`AppSettingsService` 与 `LowZoomBudgetOption`；`Program` 注册服务并注入 `ProjectWorkspaceViewModel`；ViewModel 暴露开关/预算/状态文案的双向绑定属性，`CreateViewportBinding` 在每次新建地图 Binding 时合成当前设置与环境变量覆盖；`ProjectWindow.axaml` 设置页由占位卡片替换为开关、预算下拉与持久化说明。既有 PRA-04 全局标签与可见集一致性问题不受本次设置页接入影响。

**测试**：新增 `AppSettingsTests` 3 条，覆盖默认关闭/损坏文件回退、持久化往返与策略开关、设置页 ViewModel 变更持久化并驱动新建地图配置且环境变量覆盖优先；Debug 全解决方案 `2,494` 通过 / 0 失败（Desktop `584`、Presentation `504`；首次全量运行有 1 条既有 `Pra05PreparedRuntimeIntegrationTests` 发布超时，原样定向重跑通过后再全量通过）；Release 全解决方案 `2,490` 通过 / 0 失败（Desktop `580`、Presentation `504`）。

## 22. 后续修订：可见集预算下的标签与绘制集合一致（2026-12-29）

**背景**：§16 实现可见集预算后，几何与命中只使用选中 draw item，但 PRA-04 标签仍按全局 5,000 条布局，低缩放时会出现“点/小几何已被抑制但标签仍显示”的不一致。

**实现**：
- `PreparedSceneContent` 新增不可变 `VisibleLabelSourceIds`（仅当 `VisibleSetSuppressedCount > 0` 时由选中 draw item 的源对象 `ObjectIdentityId` 构建）与 `VisibleLabelFilterIdentity`（基于策略 key 与排序后源 ID 的 SHA-256 缓存判别）；identity 或候选数未超预算时两者分别为 null / `"global"`，保持既有全局标签与像素等价。
- `SceneSnapshot` 仍保留全局标签内容与 `LabelSourceFingerprint` 不变式，不把过滤后的子集伪装为全局标签源；过滤只发生在渲染消费边界。
- `MapLabelRenderPipeline.Draw` 按 `VisibleLabelSourceIds` 过滤候选后再塑形/布局/绘制，并把 `VisibleLabelFilterIdentity` 纳入 `ViewportLayoutCacheKey`，避免全局布局缓存与过滤布局互相污染；标签统计 `CandidateCount` 为实际参与布局的候选数。
- 重采 headless 复核图：`formal-vectors-500k` 的 5k/20k/50k PNG 已更新（identity PNG 字节未变）；与 identity 任意 RGB 不同像素占比变为 5k `61.86%`、20k `26.00%`、50k `15.57%`（修订前 `60.39%/20.75%/9.46%`，上升来自标签同步过滤）。

**测试**：新增 2 条：`Pra05CoreContractTests.OverviewVisibleSet_LabelsFilterToSelectedObjectsOnlyWhenSuppressionOccurs` 覆盖 identity/未超预算不过滤、预算抑制时仅保留选中源对象；`Pra05PreparedRenderingTests.PreparedRenderer_VisibleSetBudget_FiltersLabelsToSelectedDrawItems` 覆盖预算 1 时 2 条标签只布局绘制 1 条、identity 仍为 2 条。标签内容指纹、点击/命中语义与默认运行时未改变。全量验证：Debug `2,496` 通过 / 0 失败（Presentation `505`、Desktop `585`）、Release `2,492` 通过 / 0 失败（Desktop `581`）；另将 `Pra05PreparedRuntimeIntegrationTests` 的 Prepared 帧等待截止时间从 10 s 放宽到 30 s，避免全量并行高负载下再次出现偶发超时误报。预算数值仍未冻结，真实窗口低缩放截图与独立审查仍未进行。

## 23. 后续修订：设置页真实控件绑定 headless 验证（2026-12-29）

**实现**：为设置页控件补充稳定名称 `LowZoomPerformanceModeCheckBox`、`LowZoomBudgetComboBox`、`SettingsStatusText`，不改变视觉与产品行为。新增 `ProjectWindowLayoutTests.SettingsPage_BindsLowZoomControls_AndPersistsChanges`：在真实 `ProjectWindow`（Avalonia headless）中切到 Settings 页，验证开关与预算下拉可见、默认关闭时预算下拉不可用、通过真实控件 `IsChecked`/`SelectedItem` 修改后 ViewModel 状态与 JSON 偏好文件同步持久化，状态文案包含“重新打开地图后生效”。该测试补齐设置页 XAML 控件到 `AppSettingsService` 持久化的绑定链路；真实桌面窗口手工截图仍未执行。全量验证：Debug `2,497` 通过 / 0 失败（Desktop `586`、Presentation `505`）、Release `2,493` 通过 / 0 失败（Desktop `582`、Presentation `505`）。

## 24. 后续修订：设置页真实桌面窗口验证（2026-12-29）

在真实 `WorldView.Desktop.exe`（Debug，Windows 11）中通过 Windows UI Automation 与真实窗口截图观察完成设置页冒烟，记录见 `docs/map-engine/PRA-05-SETTINGS-SMOKE-v0.1/README.md`：打开测试项目→切到 Settings，观察到开关默认 `false`、预算下拉禁用并显示 50,000、状态文案正确；真实点击开启后下拉可用；选择 20,000 后本机 `app-settings.json` 写入 `LowZoomPerformanceModeEnabled=true`/`LowZoomMaxDrawItems=20000`；关闭并重启应用重新打开项目后设置恢复为开启+20,000；在开启状态下重新打开 `I7 populated map` 成功发布场景（快照 v1、267%），无异常。测试后已删除临时偏好文件恢复默认关闭。该冒烟验证真实窗口控件/持久化/重启恢复/带设置打开地图，不代表 500k 真实窗口低缩放截图或独立审查。

## 25. 后续修订：可见集 sweep 证据补充标签过滤统计（2026-12-29）

**改动**：`Pra05BaselineHarnessTests.MeasurePreparedScript` 增加标签统计采集并写入 `PRA-05-OVERVIEW-VISIBLE-SET-EVIDENCE-v0.1.json`（`generatedAtUtc = 2026-12-29T13:15:07.8088241+00:00`）：`labelRenderFrameCount`、`maxLabelCandidateCount`、`labelSuppressedFrameCount`、`min/maxLabelCandidateCountWhenSuppressed`、`maxLabelPlacedCountWhenSuppressed`，以及 `maxVisibleSetSuppressedCount`、`maxVisibleLabelSourceCount`、`maxExpectedVisibleLabelCandidates`。

**结果与发现**：
- 预算实际抑制候选的采样帧中，500k 的 5k/10k/20k/50k 标签候选均为 `0`（原全局 5000 条全部挂在点对象上；预算“非点优先”选中 200k 个非点对象，所有点及其标签被抑制）；100k 在 50k 预算下被抑制帧仍有 `180` 条标签候选、最多 `91` 条绘制（40k 非点先入选后保留部分点）；`multilingual-labels-2k` 未超预算，保持 `2048` 条标签候选不变。这证明标签过滤在真实夹具上生效，同时暴露“500k 合成夹具在 ≤50k 预算下无标签”的产品取舍：是否给标签/点保留预算比例仍待产品决定。
- 本次 sweep 在较低机器负载下运行，500k renderMax 为 `465.5 ms`（50k）/`387.5 ms`（5k），prepMax `607.8 ms`（50k），与上一轮数值仅作同版本对照，不作为冻结依据。默认运行时、预算未冻结、独立审查未进行不变。全量验证：Debug `2,497` 通过 / 0 失败（Desktop `586`、Presentation `505`）、Release `2,493` 通过 / 0 失败（Desktop `582`、Presentation `505`）。

## 26. 后续修订：可见集策略 v2 为带标签对象预留预算额度（2026-12-29）

**背景**：§25 的 sweep 统计显示，500k 合成夹具的 5000 条标签全部挂在点对象上；原“非点优先”策略在 5k–50k 预算下把点全部抑制，导致预算帧没有任何标签。产品决策授权后，为带标签对象保留有限预算额度。

**实现**：
- `OverviewVisibleSetPolicy` 新增常量 `ReservedLabelBudgetFraction = 0.10`；策略版本升至 `pra05-overview-visible-set-v2`（`PreparedViewportRuntimeConfig` 与基准 harness 同步）。
- `PreparedSceneContentBuilder.ApplyOverviewVisibleSet` 接收当前快照 `Labels.Candidates` 的源 ID 集合，将候选划分为带标签/不带标签：候选超预算时先按原非点/最大边长/ordinal 排序键选出至多 `max(1, floor(MaxDrawItems × 10%))` 个带标签对象，再按同一排序键填充剩余槽位；10% 是保底额度而非硬上限，若带标签对象在普通顺序中靠前仍可额外入选。
- 选择结果仍按 ordinal 归位以保持源候选顺序；未超预算/identity 路径完全不变，`VisibleLabelSourceIds` 过滤与全局标签指纹语义不变。`PolicyVersion` 改变使 `ChunkSceneCacheKey` 与标签过滤缓存自动区分旧策略。
- 新增 `Pra05CoreContractTests.OverviewVisibleSet_ReservesLabelQuota_ForLabeledPoints`：100 个无标签非点 + 20 个带标签点、预算 50，验证选中 50 项中恰有 5 个带标签点且其标签源进入可见集（无预留时会选中 50 个非点、0 个标签对象）。

**最新 sweep 证据**：`PRA-05-OVERVIEW-VISIBLE-SET-EVIDENCE-v0.1.json`，`generatedAtUtc = 2026-12-29T15:16:02.0558000+00:00`，全 8 夹具 × 4 预算，policyKey `pra05-overview-visible-set-v2:max=<budget>`。
- 500k（5000 条标签）：被抑制帧标签候选数 5k/10k/20k/50k = `500 / 1000 / 2000 / 5000`，最多绘制 `162 / 209 / 243 / 266`；prepMax `542.7 / 554.9 / 540.4 / 545.8 ms`，renderMax `368.6 / 353.8 / 481.2 / 951.1 ms`（机器负载有别，仅作同版本对照）。
- 100k（1000 条标签）：`500 / 1000 / 1000 / 1000`；300k：`500 / 1000 / 2000 / 3000`；`dense-urban-20k` 在 5k/10k 保留 `500 / 500`，20k/50k 未超预算；`multilingual-labels-2k` 仍为全局 `2048` 条。
- 重采 500k headless 复核图（identity PNG 字节未变，5k/20k/50k 更新）：与 identity 任意 RGB 不同像素占比 `61.87% / 27.28% / 10.01%`（50k 差异下降来自全部标签恢复）。

**验证**：Debug `2,498` 通过 / 0 失败（Presentation `506`、Desktop `586`）；Release `2,494` 通过 / 0 失败（Presentation `506`、Desktop `582`）。预算未冻结、默认运行时 identity、真实窗口低缩放截图与独立审查仍未进行。

## 27. 可见集选择与 under-budget chunk 查询性能修订（2026-12-29）

**背景**：v2 sweep 的计时拆分显示，500k 低缩放准备阶段除候选查询、chunk 构建、draw batch 外仍有较大未计开销：全量排序 500k 选择键约 `210–260 ms`；且可见集策略启用但当前视口候选未超预算（画面应等同 identity）时，chunk 路径仍走 `NonLargeChunkCandidateQuery` 并构建全快照 non-Large 网格索引，导致放大后的少候选帧额外消耗约数百毫秒。

**实现**：
- `PreparedSceneContentBuilder.ApplyOverviewVisibleSet` 改为确定性原地部分选择 `SelectTopK`（median-of-three 枢轴 + Lomuto 分区，ordinal 键互异故为二分分区；最坏深度回退排序，`k == 1` 线性取最小值），先为带标签候选选前 `quota`，再压缩未选键选剩余 `budget - quota`；最终仍按 ordinal 升序构造 `selectedCandidates`。选择集合与 v2 全排序语义一致。
- `PreparedSceneContentBuilder` 在 `OverviewVisibleSetPolicy != null` 时，即使 `selectedCandidates` 与 `visibleCandidates` 相同，也使用 `ChunkGridCandidateQuery.CreateSelectedNonLargeQuery(selectedCandidates, ...)` 构建当前子集索引，不再调用 `NonLargeChunkCandidateQuery` / `GetOrCreateNonLargeIndex` 构建全快照网格索引；默认 identity 路径保持不变。Large Feature 仍由 chunk 查询排除、在 draw batch 阶段按原逻辑单独处理。
- 基准 harness 的 `Pra05PreparedScriptRecord` 新增 `maxVisibleSetSelectionMs`，记录 `Diagnostics.VisibleSetSelectionMilliseconds`。
- 新增 `Pra05CoreContractTests.OverviewVisibleSet_UnderBudget_DoesNotBuildFullGridIndex`（6 点、预算 100 的 visible-set 帧断言 `IndexBuildCount == 0` 且绘制 6 项）。

**最新 sweep 证据**：`PRA-05-OVERVIEW-VISIBLE-SET-EVIDENCE-v0.1.json`，`generatedAtUtc = 2026-12-29T15:33:26.4952127+00:00`，全 8 夹具 × 4 预算，policyKey 仍为 `pra05-overview-visible-set-v2:max=<budget>`。
- 500k prepMax 5k/10k/20k/50k：`147.1 / 150.8 / 251.7 / 425.4 ms`（优化前 v2 首轮为 `542.7 / 554.9 / 540.4 / 545.8 ms`）；`maxVisibleSetSelectionMs`：`112.2 / 97.5 / 112.8 / 100.5 ms`（优化前全排序 `240.8 / 260.6 / 209.5 ms` 探针，见记录）。
- 500k 标签统计保持不变：被抑制帧候选 `500 / 1000 / 2000 / 5000`，最多绘制 `162 / 209 / 243 / 266`；当前 renderMax `365.1 / 324.8 / 556.1 / 699.7 ms`（渲染代码未变，数值受机器负载波动影响，仅作同版本对照）。
- 选择等价性验证：对 500k 重新输出 headless 复核图到临时目录，`identity/5000/20000/50000` 4 张 PNG SHA-256 与已提交复核图完全一致；未修改已提交 PNG。

**验证**：Debug `2,499` 通过 / 0 失败（Presentation `507`、Desktop `586`）；Release `2,495` 通过 / 0 失败（Presentation `507`、Desktop `582`）。预算未冻结、默认运行时 identity、真实窗口低缩放截图与独立审查仍未进行。

## 28. 复核 P3 修复：预算规范化、部分选择精确对照与策略缓存身份（2026-12-29）

**背景**：维护者只读复核（`PRA-05-MAINTAINER-REVIEW-v0.1.md`，钉定 `eb9a288c`）结论 `APPROVED_WITH_FOLLOW_UP`，无 P0/P1/P2，发现 3 项 P3。

**修复**：
- **P3-01（设置预算规范化）**：`AppSettingsService` 新增 `IsSupportedBudget(int)`；`JsonAppSettingsStore.Load` 对不在支持选项列表的预算值规范化为默认 `50,000`，保证设置页下拉显示与实际生效策略一致；`AppSettingsService.SetLowZoomMaxDrawItems` 对不受支持值抛出 `ArgumentOutOfRangeException`。`AppSettingsTests` 新增 `JsonStore_NormalizesUnsupportedBudgetToDefault`、`Service_RejectsUnsupportedBudget`。
- **P3-02（部分选择精确对照测试）**：`Pra05CoreContractTests` 新增 `OverviewVisibleSet_PartialSelection_MatchesFullSortReference_ForLargeCandidateSet`：40 个不同 extent 多边形 + 40 个点（60 个带标签源），候选数 80 超过 `SelectTopK` 的 `<32` 直接排序阈值；预算 `1/5/25/50` 下用完整排序参考实现计算期望集合，精确断言 `DrawItems` 的 `ItemId` 序列及 `VisibleLabelSourceIds` 一致，覆盖 median-of-three + Lomuto 分区路径与标签预留两阶段逻辑。
- **P3-03（预留比例纳入缓存身份）**：`OverviewVisibleSetPolicy.IdentityKey` 改为 `"{PolicyVersion}:max={MaxDrawItems}:labelReserve={ReservedLabelBudgetFraction:0.00}"`（invariant 文本），当前为 `pra05-overview-visible-set-v2:max=<budget>:labelReserve=0.10`；今后仅修改预留比例也会使 `ChunkSceneCacheKey` 与 `VisibleLabelFilterIdentity` 失效。设计 §3.1/§3.4 同步更新。

**最新 sweep 证据**：`PRA-05-OVERVIEW-VISIBLE-SET-EVIDENCE-v0.1.json`，`generatedAtUtc = 2026-12-29T15:48:03.1638500+00:00`，全 8 夹具 × 4 预算，policyKey `pra05-overview-visible-set-v2:max=<budget>:labelReserve=0.10`。
- 500k（5000 条标签）：被抑制帧标签候选 `500/1000/2000/5000`，最多绘制 `162/209/243/266`；prepMax `146.2/182.5/242.7/418.9 ms`，`maxVisibleSetSelectionMs` `113.0/116.0/107.2/168.5 ms`，renderMax `256.2/381.1/458.9/844.1 ms`（渲染与选择语义未变，数值受机器负载波动影响，仅作同版本对照）。
- 100k：`500/1000/1000/1000`；300k：`500/1000/2000/3000`；`multilingual-labels-2k` 未超预算保持 `2048`。本轮未改选择/渲染逻辑，未重写已跟踪的 4 张 500k 复核 PNG，其 SHA-256 与 §27 验证时一致。

**验证**：全量 Debug `2,502` 通过 / 0 失败（Desktop `588`、Presentation `508`、Domain `784`、Infrastructure `422`、Application `200`）；全量 Release `2,498` 通过 / 0 失败（Desktop `584`、Presentation `508`、Domain `784`、Infrastructure `422`、Application `200`）。3 项 P3 的处理状态已追加到复核报告 §6。预算未冻结、默认运行时 identity、500k 真实窗口低缩放截图与独立第三方审查仍未进行。
