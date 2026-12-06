# PRA-03 G2-FIX-01 独立 Fresh-Clone 审查报告

- 日期：2026-12-07
- 审查对象：PR #119（`feat/pra-03-g2-spatial-index`），G2-FIX-01「current-Snapshot fail-open 修正」
- **精确实现审查 SHA：`6a607e3e9a13613b305e864bf703169a263f86b9`**
- 文档更新 HEAD（仅对照阅读，未作为实现证据）：`85ec62407964815db4dd2e403a5a03628a2e64e7`
- 仓库：https://github.com/luqizheng/worldview
- **专家/后续审阅者请从 GitHub 读取本文档**（分支 `review/pra-03-g2-fix01-independent-review`），勿依赖本地副本；GitHub 副本为权威版本。

---

## 1. Fresh-Clone 过程与工作区状态

- 全新 clone 自 GitHub（非实现者工作目录、无实现者构建产物），路径 `C:\projects\reviews\wv-pra03-freshclone`。
- `git checkout 6a607e3e9a13613b305e864bf703169a263f86b9` → detached HEAD，`git log -1` 确认 HEAD 即审查 SHA（"fix(pra-03-g2): fail-open SelectVisibleCandidates to current snapshot candidates when index is missing or mismatched"）。
- 审查全程未修改任何实现/测试代码；`git status --short` 最终为空。构建产物仅存在于被 gitignore 的 `bin/obj`。
- 基线对照使用独立 `git worktree`（`bdc8773`），用后已移除，主工作区不受污染。
- 审查前已阅读：`plan.md` §10.70–§10.73（G2 设计审查、范围收敛、实施授权、交付记录）、`docs/map-engine/PRA-03-G2-DESIGN-REVIEW-AND-IMPLEMENTATION-PREP-v0.1.md` 全文、Taskbook v0.5 G2 implementation record 与 G2-FIX-01 条款（含 docs HEAD `85ec624` 新增段落）。

## 2. 变更范围核实

`git diff --stat bdc8773..6a607e3`：仅 3 个文件 —

| 文件 | 变更 |
|---|---|
| `WorldView/src/WorldView.Presentation/Scene/SnapshotSpatialIndex.cs` | +30 行：`SourceSnapshot` 属性上移、新增静态 `GetEligibleEntries`、抽出共用 `BuildEligibleEntries` |
| `WorldView/src/WorldView.Desktop/Rendering/ViewportQueryRegion.cs` | +33 行：`SelectVisibleCandidates` 分三路（null Snapshot / 匹配索引 / 索引缺失或不匹配） |
| `WorldView/tests/WorldView.Desktop.Tests/Rendering/ViewportQueryRegionTests.cs` | +168 行：FIX-01 回归测试 |

`MapSceneRenderer`、`MapViewportBinding`、Publisher/Coordinator 均未改动，符合 G2 不接入生产渲染器的约束。

## 3. 审查维度结论

### A. 当前 Snapshot 正确性 — ✅ PASS
- `index == null` 且 Snapshot 有效 → `GetEligibleEntries(frame.Snapshot)`，候选完全来自当前 Snapshot（ViewportQueryRegion.cs:147）。
- 索引绑定其他 Snapshot 实例时（`ReferenceEquals(index.SourceSnapshot, snapshot)` 为 false），**完全不触碰索引条目**，走 `GetEligibleEntries(snapshot)`；旧 Snapshot 的 item 引用不可能出现在结果中。
- 相同 SCID、不同 Snapshot 实例：`ReferenceEquals` 先于任何 `Query`/`QueryAll` 调用，同 SCID 不同实例在入口即被路由到当前 Snapshot 提取路径（含 `TryComputeVisibleMapBounds` 结果在内的所有情形）。
- 返回条目 `Item` 引用：`BuildEligibleEntries` 直接包装 `snapshot.Layers` 中遍历到的 item 对象，引用必然来自当前 Snapshot。
- `frame.Snapshot == null` → 返回 `ImmutableArray.Empty`（ViewportQueryRegion.cs:133-134）。

### B. 资格规则一致性 — ✅ PASS
- 索引构造与 `GetEligibleEntries` 调用**同一个**私有 `BuildEligibleEntries`（单一规则权威），不存在两套规则漂移的可能。
- 仅 `SceneLayerIds.MapGeometry`（ordinal 比较）、仅 `SceneContentItem`（`BlankBackgroundItem` 等 presentation-only 项被 `is not SceneContentItem` 排除）、空 `RenderBounds`（`IsEmpty`）排除。
- 构建期 `builder.Sort(CompareOrdinal(ItemId))`，查询/全量路径天然继承稳定 ItemId ordinal 顺序，不依赖哈希遍历顺序。

### C. 身份约束 — ✅ PASS
- `Query` / `QueryAll` / `ValidateBinding`（ReferenceEquals + ContentIdentity 双重校验）在本 FIX 中**零改动**（diff 逐行核实）；对象引用不同即拒绝，即使 SCID 相同。
- 全仓库 grep 确认 `SnapshotSpatialIndex` 的唯一消费入口是 `SelectVisibleCandidates` 与测试；`GetEligibleEntries` 虽为 public 且不做绑定校验，但它只按调用方**显式传入的 snapshot** 构建新条目，不存在借它回读旧索引/旧 Snapshot 数据的路径。失败时 `ValidateBinding` 抛 `InvalidOperationException`，不会静默降级为旧数据。
- `SnapshotVersion` / `ViewportGeneration` 未进入索引身份或结果（有专门反射测试守卫）。

### D. 数值安全与候选完整性 — ✅ PASS
- 正确绑定的索引 + `TryComputeVisibleMapBounds` 失败（NaN/Inf/≤0 zoom、scaling、溢出等）→ `index.QueryAll(snapshot)`（仍走严格身份校验）。
- 索引缺失或不匹配 → 无论 viewport bounds 可否计算，均返回当前 Snapshot 全量合格候选（保守超集，无 viewport 过滤，无 false negative）。
- 数值链路逐段核实：`Zoom × RenderScaling` 显式校验；`ScreenToWorld` 的 `EnsureFinite`（抛 `ArgumentOutOfRangeException`）与四角结果有限性校验；`Expand` 用 BitDecrement/BitIncrement 保守外扩，溢出时 `FromCorners` 抛出并被捕获 → fail-open。未发现 NaN/Infinity/overflow/underflow/边界条件产生 false negative 的路径（ε 下溢不可能为 0：`1/double.MaxValue ≈ 4.9e-324` 仍为正）。
- 零尺寸 viewport（0×0）安全并经测试覆盖。

### E. 测试质量 — ✅ PASS
- 独立预期：`SelectVisibleCandidates_NullIndex_FailsOpenToCurrentSnapshotCandidates` 由测试直接列举 2 个候选并逐个 `ReferenceEquals`；`FailOpen_MaintainsItemIdOrdinalOrder` 用测试侧 oracle 独立排序后比对，不调用生产逻辑。
- 引用归属证明：`SameScidDifferentSnapshotInstance` 测试用 `Assert.Same(itemInCurrentSnapshot, entry.Item)` + `Assert.NotSame(itemInOldSnapshot, entry.Item)`，确实证明对象引用来自当前 Snapshot；测试先构造同 SCID 不同实例（`Assert.NotSame(snapshotOld, snapshotCurrent)` + `Assert.Equal(ContentIdentity)`）。
- 覆盖矩阵：缺失索引 ✅、错误索引（不同 SCID）✅、相同 SCID 不同实例 ✅、不合格内容排除（MapGeometry 中的 BlankBackgroundItem + Background 层正式内容项）✅、稳定 ordinal 排序 ✅、旧 Snapshot 排除 ✅、NaN/Inf/零值/极端溢出 fail-open ✅、AA guard 与视口边缘无 false negative ✅。
- Presentation 侧身份测试（`Query_RejectsDifferentSnapshotReference_EvenWhenContentIdentityIsEqual` 等）继续守住索引层严格校验。

## 4. Findings

无 P0/P1/P2。以下为 P3：

| ID | 严重度 | 位置 | 描述 | 建议 |
|---|---|---|---|---|
| F-1 | P3 | `SnapshotSpatialIndex.GetEligibleEntries`（SnapshotSpatialIndex.cs:82-86） | Presentation 测试项目没有对 `GetEligibleEntries` 的直接单元测试；现有覆盖全部经由 Desktop 的 `SelectVisibleCandidates(null, …)` 间接达成。资格规则的单一权威实现值得在 Presentation 层有直接守卫。 | 在 `WorldView.Presentation.Tests` 补一组直接测试（空集合、排序、排除规则）。 |
| F-2 | P3 | Taskbook G2-FIX-01 条款（docs HEAD `85ec624`） | 实现者报告 Infrastructure 416/422、Application 190/200（6 + 10 个 `FieldPackageValidationException`）为「预存、已在 bdc8773 复现」。本审查环境（fresh clone）中，**bdc8773 与 6a607e3 两处均为 422/422 与 200/200 全通过**，这 16 个失败未在任何一处复现——应属实现者本机环境特有（如本地数据库/环境配置）。不构成代码缺陷，但 Taskbook 的「pre-existing」表述应对应报告环境加以限定，避免被误读为普遍事实。 | 在 Taskbook 中补注失败仅出现在报告者环境；建议实现者排查本机环境差异。 |
| F-3 | P3 | `ViewportQueryRegion.SelectVisibleCandidates`（ViewportQueryRegion.cs:145-147） | 索引不匹配但 viewport bounds 可安全计算时，仍返回全量候选而非视口过滤候选。这是契约内的保守超集（正确性优先），仅提示 G5 集成时若该路径频繁触发需关注查询效率。 | G5 评审时确认该路径的实际触发频率。 |

## 5. 执行环境与测试结果

- **OS**：Windows（10.0.26300，win32 / bash）
- **SDK**：.NET SDK 11.0.100；运行时 Microsoft.NETCore.App 11.0.0 / 10.0.15，WindowsDesktop 11.0.0
- **命令**：`dotnet test tests/WorldView.Presentation.Tests/... -c Debug`、`dotnet test tests/WorldView.Desktop.Tests/... -c Debug`（聚焦）；`dotnet test WorldView.sln -c Debug`、`dotnet test WorldView.sln -c Release`（全量）；基线对照 `dotnet test` 于独立 worktree `bdc8773`。

| 项目 | Debug @ 6a607e3 | Release @ 6a607e3 | 基线 bdc8773 (Debug) |
|---|---|---|---|
| Domain | 784/784 ✅ | 784/784 ✅ | — |
| Infrastructure | 422/422 ✅（0 失败） | 422/422 ✅（0 失败） | 422/422 ✅（0 失败） |
| Application | 200/200 ✅（0 失败） | 200/200 ✅（0 失败） | 200/200 ✅（0 失败） |
| Presentation | 199/199 ✅ | 199/199 ✅ | — |
| Desktop | 231/231 ✅ | 227/227 ✅ | — |
| **合计** | **1836/1836，0 失败** | **1832/1832，0 失败** | Infrastructure+Application 全通过 |

Debug/Release Desktop 测试数差异（231 vs 227）与实现者报告一致，为条件编译的既有差异，非本 FIX 引入。报告中提到的 `FieldPackageValidationException` 失败（Infra 6 + App 10）已按要求与基线 bdc8773 对照验证：在两个 commit 上均**零复现**，属实现者本机环境问题，不归类为代码回归。

## 6. 审查独立性声明

- 本审查自 GitHub 全新 clone，checkout 精确 SHA `6a607e3`，与实现者工作目录、构建产物完全隔离。
- 实现代码与测试均由本审查独立阅读全文（含 `SnapshotSpatialIndex.cs`、`ViewportQueryRegion.cs`、`SceneContentModel.cs` 的 `SceneBounds`、`ViewportTransform.ScreenToWorld`、全部相关测试文件），并经 `git diff bdc8773..6a607e3` 逐行核实 FIX 范围；未以交付报告或 Taskbook 陈述替代源码检查。
- 全部构建/测试在本审查环境独立执行，未采信 CI 结论或实现者报告的测试数字（并在发现报告数字与环境不符时做了基线对照验证）。
- 未修改实现代码、未合并 PR #119、未批准 G2、未启动 G3–G5。

## 7. 最终结论

**APPROVED_WITH_FOLLOW_UP**

- G2-FIX-01 修正正确达成其契约：索引缺失或不匹配当前 Snapshot 时 fail-open 到**当前 Snapshot 自身**的全部合格候选；绝不返回旧 Snapshot 条目（含同 SCID 不同实例情形）；资格规则与索引构建单一权威共享；`Query`/`QueryAll`/`ValidateBinding` 严格身份校验原样保留；数值 fail-open 链路无 false negative 通道；测试具备独立预期与引用归属证明。
- Fresh-clone 环境下 Debug 1836/1836、Release 1832/1832 全通过。
- 附加条件（非阻塞）：F-1 Presentation 层 `GetEligibleEntries` 直接测试补齐；F-2 Taskbook 对「pre-existing failures」的环境限定修正。两项可在 PR #119 文档/测试跟进或 G2 收尾前完成，不阻塞本 FIX 技术判定。

**门禁状态**：G2-FIX-01 技术实现通过独立审查，但 G2 门禁批准仍需产品负责人正式签收；PR #119 保持未合并；G3–G5 维持 BLOCKED / NOT AUTHORIZED。
