# PRA-03 G2-FIX-01 P3 Follow-up（F-1 / F-2）独立 Fresh-Clone 审查报告

- 日期：2026-12-09
- 审查对象：PR [#120](https://github.com/luqizheng/worldview/pull/120)（`fix/pra-03-g2-review-followups`）— G2-FIX-01 两项 P3 follow-up：
  - **F-1**：`SnapshotSpatialIndex.GetEligibleEntries` 的 10 个直接 Presentation 单元测试；
  - **F-2**：Taskbook 对 16 个环境特有测试失败的描述修正。
- **精确审查 SHA：`66f5e1919d63798e9ae6f80b15f31711c61c4beb`**（`git rev-parse HEAD` 逐字验证一致）
- Base：`85ec62407964815db4dd2e403a5a03628a2e64e7`（PR #119 head，`git merge-base --is-ancestor` 验证为其直系后代）
- 被审查实现（G2-FIX-01 本体）：PR #119 @ `6a607e3e9a13613b305e864bf703169a263f86b9`，本审查**未修改、未合并、未替代其审查结论**。
- **专家/后续审阅者请从 GitHub 读取本文档**（分支 `review/pra-03-g2-fix01-followup-independent-review`），GitHub 副本为权威版本。

---

## 1. Fresh-Clone 过程与工作区状态

- 全新 clone 自 GitHub（SSH over 443，本机直连 HTTPS 被阻断），路径 `C:\projects\tmp\pra-03-g2-fix01-review\worldview`——全新空目录，**非实现者工作目录**（`C:\projects\world-view`），未复用其 bin、obj、测试结果或任何构建缓存。
- `git checkout 66f5e1919d63798e9ae6f80b15f31711c61c4beb` → detached HEAD；`git rev-parse HEAD` 与 `git log -1` 确认 HEAD 即审查 SHA（"docs(pra-03): record G2-FIX-01 P3 follow-up delivery (F-1/F-2) on follow-up branch"）。
- 全程未修改任何实现/测试文件；审查结束时 `git status --short` 为空（构建产物仅存在于被 gitignore 的 `bin/obj`）。
- 代码 HEAD 与 docs HEAD 关系核实：分支结构为 `85ec6240`（base）→ `51993ced8f1043738d0943988b3fb180b20d2f0c`（新增测试文件 + Taskbook 修订）→ `66f5e191`（仅 plan.md +14 行）。plan.md §10.75 中"code HEAD `51993ced`，两者间仅 docs 差异，生产实现不变"的声明与实际提交逐条吻合。

### 审查前阅读材料

- `plan.md` §10.70–§10.75（G2 设计审查、范围收敛、实施授权、交付、FIX-01、follow-up 交付记录）。
- `docs/map-engine/PRA-03-IMPLEMENTATION-TASKBOOK-v0.5.md` G2 implementation record 与 G2-FIX-01 条款全文（含本 PR 新增的 F-2 限定段与 Review status supplement）。
- `docs/map-engine/PRA-03-G2-DESIGN-REVIEW-AND-IMPLEMENTATION-PREP-v0.1.md`（结构全文；§4 G2 implementation decisions 为 `SnapshotSpatialIndex.cs` 头注释引用的设计契约）。
- 原独立审查报告 `PRA-03-G2-FIX-01-INDEPENDENT-REVIEW.md`——**不在本 HEAD 的 docs 树中**，按任务书指引从分支 `review/pra-03-g2-fix01-independent-review`（`8c78546`）读取，仅作背景与 F-2 数字核对；其结论未替代本审查的任何独立检查。

## 2. 实际环境信息

| 项 | 值 |
|---|---|
| OS | Windows 10.0.26300 x64（win32 / Git Bash） |
| .NET SDK | 11.0.100 |
| global.json | `{"test": {"runner": "Microsoft.Testing.Platform"}}`（`WorldView/global.json`） |
| clone 路径 | `C:\projects\tmp\pra-03-g2-fix01-review\worldview` |
| CI 对照 | run [47718502585](https://github.com/luqizheng/worldview/actions/runs/47718502585)：`headSha=51993ced`（精确 code HEAD）、event=workflow_dispatch、windows-latest Debug ✓ / Release ✓，与 plan.md §10.75 声明一致 |

## 3. 完整 Diff 审查

`git diff 85ec6240 66f5e191 --stat`：恰好 3 个文件，+369/−1：

| 文件 | 变更 | 性质 |
|---|---|---|
| `WorldView/tests/WorldView.Presentation.Tests/Scene/SnapshotSpatialIndexEligibleEntriesTests.cs` | +350（新文件） | 纯测试，归入既有 `WorldView.Presentation.Tests` 工程 |
| `docs/map-engine/PRA-03-IMPLEMENTATION-TASKBOOK-v0.5.md` | +5/−1 | F-2 文档修订 |
| `plan.md` | +14 | 新增 §10.75 交付记录 |

确认没有：

- **生产实现变更：无。** `SnapshotSpatialIndex.cs`、`ViewportQueryRegion.cs`、`SceneContentModel.cs` 及全部 src/ 文件零改动（diff 只含上述 3 文件，其中 2 个为纯 docs）。
- **Renderer / Binding / Coordinator 变更：无。**
- **G3 / G4 / G5 相关工作：无。**
- **无关重构：无。**
- **未授权依赖或基础设施变更：无。** 无 csproj/sln/props/targets 改动，无新 NuGet 包（测试文件仅用 BCL `System.Reflection` 与既有 TestSupport）。
- Taskbook/plan.md 门禁表述核对：G3–G5 在所有修改处均保持 **BLOCKED / NOT AUTHORIZED**；G2 未被宣布 APPROVED；PR #119 未合并状态未改变。

## 4. F-1 逐项审查（10 项测试）

目标文件 `SnapshotSpatialIndexEligibleEntriesTests.cs` 全文独立阅读；生产权威 `BuildEligibleEntries`（`SnapshotSpatialIndex.cs:89-110`）逐行对照；关键类型（`SceneContentItem.RenderBounds` get-only 自动属性、`SceneBounds.Empty`/`IsEmpty`、`SceneContentIdentity` SCID/1=1 与 SCID/2=2、`ItemId = scene.item.{kind}.v1/...`、`BlankBackgroundItem : SceneItem` 非 content、`SceneLayer`/`SceneSnapshot` 构造、`InternalsVisibleTo WorldView.Presentation.Tests`）逐一从源码验证。

| # | 检查项 | 对应测试 | 结论与依据 |
|---|---|---|---|
| 1 | SCID/1 空白 Snapshot 返回空集合 | `GetEligibleEntries_BlankScid1Snapshot_ReturnsEmpty` | **PASS**。经真实 `SceneAssembler.Assemble` 构建（非手工拼装）；先断言 `IdentitySchemaVersion == BlankSceneSchemaVersion`（=1）锚定 SCID/1，再断言空集合——不是空洞测试。 |
| 2 | SCID/2 空内容 Snapshot 返回空集合 | `GetEligibleEntries_EmptyScid2Snapshot_ReturnsEmpty` | **PASS**。经真实 `AssembleContent` 空内容投影构建，断言 `== CurrentSchemaVersion`（=2）锚定 SCID/2。 |
| 3 | 正式 MapGeometry 内容返回正确 Entry | `GetEligibleEntries_ReturnsFormalMapGeometryContent_WithExpectedEntryValues` | **PASS**。预期由各 item 自身字段直接推导（从 Snapshot 图层按 ItemId 找到 item，逐一比对 `ItemId`/`ContentFingerprint`/`RenderBounds` 三字段），不读生产索引状态。 |
| 4 | 非 MapGeometry 层被排除 | `GetEligibleEntries_ExcludesItemsOutsideMapGeometryLayer` | **PASS**。Background 层正式内容项 + 自定义层内容项均被排除；`Assert.Single` + 唯一命中项 ItemId 精确断言 + 对两个排除项的引用反证（`DoesNotContain`+`ReferenceEquals`）。层过滤用 ordinal 语义与生产一致（`SceneLayerIds` 常量）。 |
| 5 | 非 SceneContentItem 被排除 | `GetEligibleEntries_ExcludesPresentationOnlyItems` | **PASS**。`BlankBackgroundItem` 被放入 **MapGeometry 层内**，真正触发生产的 `is not SceneContentItem` 分支（不是放错层造成的假阳性通过）；正向 `Assert.Same(eligiblePoint, entry.Item)`。源码核实 `BlankBackgroundItem` 是 `sealed record : SceneItem`，非 content item。 |
| 6 | 空 RenderBounds 被排除 | `GetEligibleEntries_ExcludesItemsWithEmptyRenderBounds` | **PASS**（反射注入合理且必要）。源码核实：`SceneContentItem` 构造期拒绝 Empty `GeometryBounds`，`Expand`（BitDecrement/BitIncrement 外扩）保持非空——公开构造路径不可能产生空 RenderBounds，该资格分支是防御分支，**反射注入是唯一可行手段**且不修改生产实现。`RenderBounds` 为 get-only 自动属性，`<RenderBounds>k__BackingField` 是 Roslyn 稳定命名约定；helper 内置 `Assert.NotNull(field)` 与注入后 `Assert.True(item.RenderBounds.IsEmpty)`，若约定变化将响亮失败（不会静默假通过）。夹具将该 item 置于 MapGeometry 层内，`IsEmpty` 分支真实触发。注：此技术在本仓库测试中为首次使用，无既有先例，已在测试注释中如实说明。 |
| 7 | ItemId ordinal 排序 | `GetEligibleEntries_OrdersByItemIdOrdinal_IndependentOfInsertionOrder` | **PASS**。预期顺序由测试侧 `OrderBy(StringComparer.Ordinal)` 独立计算；另断言结果自身严格有序；并以打乱的插入顺序重建快照复验顺序不变。ItemId 格式（`scene.item.{kind}.v1/...`）使 kind 前缀 ordinal 序为 line < point < polygon，插入序（point→polygon→line→point2）≠ ordinal 序——该夹具真实具备捕获插入序依赖的能力。 |
| 8 | Entry.Item 指向传入 Snapshot 的原始对象 | `GetEligibleEntries_ItemReferences_PointToThePassedSnapshotObjects` | **PASS**。同 source → 同 ItemId、独立构造 → 不同引用（先以 `Assert.NotSame` 证明两个 item 引用可区分）；`Assert.Same(itemInPassedSnapshot, entry.Item)` + `Assert.NotSame(itemInOtherSnapshot, entry.Item)` 正反两面；再以 `Assert.All` + `ReferenceEquals` 证明全部条目引用都能在传入 Snapshot 的 MapGeometry 层中原样找到。这是 FIX-01 核心性质在 Presentation 层的直接守卫。 |
| 9 | null 参数抛 `ArgumentNullException` | `GetEligibleEntries_NullSnapshot_ThrowsArgumentNullException` | **PASS**。与生产 `ArgumentNullException.ThrowIfNull`（`SnapshotSpatialIndex.cs:84`）一一对应。 |
| 10 | 混合夹具与测试侧独立 oracle 一致 | `GetEligibleEntries_MatchesTestSideOracle_OnMixedFixture` | **PASS**。`OracleEligibleItemIds` 为测试侧独立 oracle：直接重扫 Snapshot 层结构、按序应用三条资格规则、测试侧 ordinal 排序——**不调用生产 `BuildEligibleEntries`/`GetEligibleEntries`**（全文核实）。混合夹具同时在 MapGeometry 层内布置合格 point/polygon、presentation-only 项、反射注入空 RenderBounds 项，及 Background 层内容项，单夹具覆盖全部三个过滤分支。另附硬编码精确期望 `[point, polygon]`，兜底"oracle 与实现共享同一错误"的理论风险。 |

### 重点审查项结论

- **预期值独立于生产实现推导** ✅：所有预期来自夹具字段、测试侧排序/oracle 或硬编码字面量；无任何一处调用生产候选构建逻辑构造预期。
- **是否间接调用生产 `BuildEligibleEntries`** ✅ 无：grep 证实 PR 前 `GetEligibleEntries` 在全部测试代码中零直接调用（唯一消费入口是 Desktop `SelectVisibleCandidates`，ViewportQueryRegion.cs:147），F-1 缺口真实存在且本 PR 恰好补齐；新文件内 oracle 无生产调用。
- **测试与实现共享同一错误假设** ✅ 风险受控：oracle 等价测试固有地重述资格规则，但测试 3/4/5/6 以具体夹具逐规则独立锚定（错一条规则即 `Assert.Single`/精确 ItemId 失败），测试 10 另有硬编码精确期望兜底——单靠 oracle 共谬无法造成假通过。
- **夹具是否真正覆盖目标分支** ✅：`BuildEligibleEntries` 的全部分支——层过滤（4、10）、类型过滤（5、10）、空 RenderBounds（6、10）、happy path（3、7、8）、ordinal 排序（7、10）、null 守卫（9）、空快照（1、2）——均有直接触发。
- **反射注入 Empty RenderBounds 合理性/稳定性** ✅：见上表第 6 项；必要（公开构造不可达）、响亮失败（双重自检）、不触生产实现。
- **边界遗漏**：null、空值、排序、引用身份四类边界全部覆盖。未覆盖的边缘（如同一 Snapshot 内重复 MapGeometry 层 id、跨层重复 ItemId）超出 F-1 授权范围（"空集合、排序、排除规则"）且部分受 `SceneSnapshot` 装配约束管辖，不构成发现。
- **测试通过但未验证真实行为**：未发现。空集合测试以 SCID schema 版本断言锚定夹具真实性；值断言覆盖 Entry 全部三个数据字段；引用断言正反两面。

## 5. F-2 文档审查（Taskbook 环境记录修正）

`git diff` 逐行核对 Taskbook G2-FIX-01 条款（原句注记 +2 段落新增），并与原审查报告 §5 表格逐字对照：

1. **16 个失败被准确限定为实现者报告环境现象** ✅。原报告句内在 "reproduced against baseline `bdc8773`" 后加粗插入 "**in the implementer's reporting environment**"；新增 "F-2 environment qualification" 段明确表述为 "machine-specific phenomenon of the implementer's reporting environment only"，并声明不得描述为 "pre-existing failures verified as general facts"。
2. **准确区分独立 Fresh-Clone 结果** ✅。新段引用原审查报告 §5：baseline `bdc8773` 与实现 HEAD `6a607e3e` 两处 Infrastructure/Application 均为 **422/422 与 200/200**——与原报告表格逐字一致（本审查已从 review 分支取原报告核对）。
3. **未错误推断失败根因** ✅。"the root cause has **not** been determined"；"(e.g. local database/environment configuration)" 以 e.g. 标记为例示性假设，紧随 not-determined 声明之后，未被表述为结论。
4. **未将未定根因描述为已确定事实** ✅。同上；证据边界完整保持。
5. **历史记录与当前状态清晰区分** ✅。三层结构：原报告句保留为 historical record → F-2 资格限定段（follow-up 2026-12-07）→ Review status supplement 声明"the sentence above reflects the status at delivery time and is retained as historical record"。观察项 O-1（见 §7）记录一处轻微字面张力，不构成缺陷。
6. **未错误改变 G2 验收门禁** ✅。原 "Review/gate" 段原样保留（含"Do not describe this as a fresh-clone review or claim G2 approval"的交付时状态）；supplement 段仅记录审查已完成的事实并重申：G2 门禁批准仍需产品负责人签收、PR #119 未合并、G3–G5 BLOCKED / NOT AUTHORIZED。门禁语义零变化。

**证据边界（本审查环境的三次独立证实）**：16 个 `FieldPackageValidationException` 失败在本 fresh-clone 环境再次零复现——Infrastructure 422/422、Application 200/200（Debug 与 Release 双配置，见 §6 表）。本审查**不据此声称已查明实现者本地环境的故障根因**，仅确认其环境特有性与 F-2 表述相符。

## 6. 实际验证记录（Fresh-Clone，精确 HEAD 66f5e191）

命令与结果（全部在本审查环境独立执行，未采信 CI 或交付文档数字）：

```text
git clone git@github.com:luqizheng/worldview.git
git checkout 66f5e1919d63798e9ae6f80b15f31711c61c4beb
dotnet test WorldView.sln -c Debug          # 41s534ms, exit 0
dotnet test WorldView.sln -c Release        # 43s305ms, exit 0
dotnet exec tests/WorldView.Presentation.Tests/bin/Debug/net11.0/WorldView.Presentation.Tests.dll \
  -list tests                               # 恰好发现 10 个 EligibleEntries 测试
dotnet exec …\Presentation.Tests.dll -class "…SnapshotSpatialIndexEligibleEntriesTests"   # Debug / Release 各一次
dotnet exec … -class "…" -xml <report>      # 逐测试 XML 证据（10 × result="Pass"）
```

| 项目 | Debug @ 66f5e191 | Release @ 66f5e191 |
|---|---|---|
| Domain | 784/784 ✅ | 784/784 ✅ |
| Infrastructure | **422/422 ✅（0 失败）** | **422/422 ✅（0 失败）** |
| Application | **200/200 ✅（0 失败）** | **200/200 ✅（0 失败）** |
| Presentation | **209/209 ✅（199+10 新增）** | **209/209 ✅（199+10 新增）** |
| Desktop | 231/231 ✅ | 227/227 ✅ |
| **合计** | **1846/1846，0 失败** | **1842/1842，0 失败** |

- **独立执行确认（任务书 §7 第 7 项）**：`-list tests` 发现的 EligibleEntries 测试恰好 10 个；`-class` 定向执行 Debug **10/10**（Errors 0, Failed 0, 0.118s）、Release **10/10**（0.120s）；XML 报告逐一列出 10 个测试名且全部 `result="Pass"`。
- 与交付声明（plan.md §10.75）对照：Presentation 209/209 双配置、Desktop 231/227、Domain 784/784 全部吻合；实现者环境报告的 16 个失败在本环境零复现，与 F-2 表征一致。
- 无测试基础设施故障或环境配置问题需区分；solution 级 `dotnet test`（MTP）在本 fresh-clone 环境正常工作。
- Debug/Release Desktop 测试数差异（231 vs 227）为条件编译既有差异，与 PR #119 交付记录及原审查 §5 一致，非本 PR 引入。

## 7. 新发现问题

**无 P0 / P1 / P2 / P3 级阻断或需修问题。** 以下两条为非阻断信息性观察，**不要求修改 PR #120**：

| ID | 级别 | 位置 | 描述 |
|---|---|---|---|
| O-1 | 信息（非阻断，无需行动） | Taskbook G2-FIX-01 报告句 | F-2 对原历史句子的处理是**原地加粗注记**（插入 "in the implementer's reporting environment"）而非逐字节保留原句，与段落末尾 "The original reporting sentence above is retained as historical record" 存在轻微字面张力。数字、失败计数与 CI 链接完整保留，注记提升句子准确性、防止孤立阅读时误导——判定为改善而非篡改，不构成缺陷。 |
| O-2 | 信息（非阻断，超出本 PR 范围） | plan.md §10.74（base 既有内容，本 PR 未触碰） | 该历史记录存在转写错位："Presentation 416/422 (six…)" 与 "Desktop 199/199" 的项目标签与 Taskbook 权威记录（Infrastructure 416/422、Application 190/200、Presentation 199/199）不符。本 PR 新增的 §10.75 已给出正确映射。属于历史记录小瑕疵，可作为未来 docs 清理的可选项，不属于本次复审的整改要求。 |

## 8. Independence Disclosure

- 本审查自 GitHub 全新 clone（`C:\projects\tmp\pra-03-g2-fix01-review\worldview`），checkout 精确 SHA `66f5e191`，与实现者工作目录（`C:\projects\world-view`）及其 bin/obj/测试结果/构建缓存完全隔离。
- 原审查报告从 `review/pra-03-g2-fix01-independent-review` 分支读取，仅用于任务书要求的背景阅读与 F-2 数字核对；本报告对 F-1 的全部判断（含生产 `BuildEligibleEntries` 逐行对照、关键类型源码验证、夹具分支覆盖分析）均由本审查独立完成，未沿用原报告结论作为证据。
- **透明披露**：原 G2-FIX-01 独立审查与本 follow-up 复审由同一评审职能的先后会话执行（同一 AI 评审角色）；本报告的全部技术判断、执行结果与结论均为本次 fresh-clone 独立再生成。
- 全部构建/测试在本审查环境独立执行，未以 CI 结论或交付文档陈述替代本地验证（§7 实际验证）。
- 未修改 PR #120 的实现文件；未合并 PR #120；未修改 PR #119；未批准 G2；未启动 G3–G5。

## 9. 最终结论

**APPROVED**

- **F-1**：10 项检查全部 PASS。测试预期全部独立于生产实现推导，不调用生产 `BuildEligibleEntries`；资格规则全部分支获得真实触发的直接守卫；反射注入空 RenderBounds 是必要、合理、响亮失败的手段；引用身份、排序、空集合、异常边界完整；无空洞测试。缺口（PR 前 `GetEligibleEntries` 零直接测试覆盖）真实存在且恰好补齐。
- **F-2**：6 项检查全部 PASS。16 个失败被准确限定为实现者报告环境特有现象，独立 fresh-clone 结果（422/422、200/200）引用准确，根因未定边界保持，历史记录与当前状态清晰分层，G2 门禁语义零变化。
- **Diff 范围**：恰好 3 文件（+369/−1），零生产实现变更，零 Renderer/Binding/Coordinator 触碰，零 G3–G5 工作，零依赖/基础设施变更；提交结构与 plan.md §10.75 声明逐条吻合；CI run 47718502585 在精确 code HEAD `51993ced` 双 job 绿。
- **验证**：Debug 1846/1846、Release 1842/1842 全绿；10 个新测试在双配置下显式执行 10/10 并有逐测试 XML 证据；16 个环境特有失败在本环境第三次独立零复现。

**门禁状态**：本复审通过**不等于** G2 整体通过。PR #120 复审完成后等待产品负责人验收；G2 整体仍需独立审查与明确验收；PR #119 保持 Draft 未合并；G3–G5 继续 **BLOCKED / NOT AUTHORIZED**。任务完成后停止，不自行启动下一阶段。
