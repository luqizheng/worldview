# PRA-03 G2-FIX-01 P3 Follow-up（F-1 / F-2）第二轮独立 Fresh-Clone 审查报告（REVIEW-02）

- 日期：2026-12-09
- 任务书：`WV-PRA-03-G2-FIX01-REVIEW-02`（G2-FIX-01 P3 Follow-up 独立复审，第二轮）
- 审查对象：PR [#120](https://github.com/luqizheng/worldview/pull/120)（`fix/pra-03-g2-review-followups`）— G2-FIX-01 两项 P3 follow-up：
  - **F-1**：`SnapshotSpatialIndex.GetEligibleEntries` 的 10 个直接 Presentation 单元测试；
  - **F-2**：Taskbook 对 16 个环境特有测试失败的描述修正。
- **精确审查 SHA：`66f5e1919d63798e9ae6f80b15f31711c61c4beb`**（`git rev-parse HEAD` 逐字验证一致）
- Base：`85ec62407964815db4dd2e403a5a03628a2e64e7`（PR #119 docs head；提交链 `85ec6240` → `51993ced8f1043738d0943988b3fb180b20d2f0c`（F-1/F-2 交付）→ `66f5e191`（plan.md 交付记录））
- 被审查实现（G2-FIX-01 本体）：PR #119 @ `6a607e3e9a13613b305e864bf703169a263f86b9`，本审查**未修改、未替代其审查结论**。
- **第二轮复审说明**：本报告为对同一精确 SHA 的第二轮独立 fresh-clone 复审（REVIEW-02）。第一轮复审报告存在于分支 `review/pra-03-g2-fix01-followup-independent-review`（`9fb9f19f`）；任务书指定的报告分支名已被第一轮占用，故本报告发布于 `review/pra-03-g2-fix01-followup-independent-review-r2`，第一轮分支未被触碰。**专家/后续审阅者请从 GitHub 读取本文档**（分支 `-r2`），GitHub 副本为权威版本。
- **审查对象当前状态（如实记录）**：本审查开始时 PR #120 已是 **MERGED**（head `66f5e191` 为 `origin/master` 祖先）；PR #119 亦已于 2026-12-09T03:09:32Z 合并。合并均非本审查所为；本审查仅针对精确 SHA 复审内容本身。

---

## 1. Fresh-Clone 过程与工作区状态

- 全新 clone 自 GitHub（SSH over 443，本机直连 HTTPS 被阻断），路径 `C:\projects\review-tmp\pra03-g2fix01-review02\worldview`——全新空目录，**非实现者工作目录**（`C:\projects\world-view`），未复用其 bin、obj、测试结果或任何构建输出。NuGet 包缓存为机器级全局缓存（`~/.nuget/packages`），与实现工作区构建产物无关。
- `git checkout 66f5e1919d63798e9ae6f80b15f31711c61c4beb` → detached HEAD；`git rev-parse HEAD` 确认即审查 SHA（"docs(pra-03): record G2-FIX-01 P3 follow-up delivery (F-1/F-2) on follow-up branch"）。
- 审查全程未修改任何实现/测试文件；分支结构核实：`51993ced` 自身 diff = 测试文件 +350 与 Taskbook +5/−1，`66f5e191` 自身 diff = plan.md +14——与 plan.md §10.75 的 code-HEAD/docs-HEAD 叙述逐条吻合。

### 审查前阅读材料（任务书 §3）

- `plan.md` §10.70–§10.75（G2 设计审查、实施授权、交付、FIX-01、follow-up 交付记录）。
- `docs/map-engine/PRA-03-IMPLEMENTATION-TASKBOOK-v0.5.md` G2 implementation record 与 G2-FIX-01 条款全文（含本 PR 的 F-2 限定段与 Review status supplement）。
- `docs/map-engine/PRA-03-G2-DESIGN-REVIEW-AND-IMPLEMENTATION-PREP-v0.1.md`（§4 G2 implementation decisions 为 `SnapshotSpatialIndex.cs` 头注释引用的设计契约；§6 Required tests 为测试验收清单）。
- 原独立审查报告 `PRA-03-G2-FIX-01-INDEPENDENT-REVIEW.md`（F-1/F-2 的出处）——不在本 HEAD docs 树中，从分支 `review/pra-03-g2-fix01-independent-review`（`8c78546`）读取；第一轮 follow-up 复审报告从分支 `9fb9f19f` 读取。两份报告仅作任务书要求的背景阅读与 F-2 数字核对，**未替代本审查的任何独立检查**。

## 2. 实际环境信息

| 项 | 值 |
|---|---|
| OS | Windows 10.0.26300 x64（win32 / Git Bash） |
| .NET SDK | 11.0.100 |
| global.json | `{"test": {"runner": "Microsoft.Testing.Platform"}}`（`WorldView/global.json`，根目录无 global.json） |
| clone 路径 | `C:\projects\review-tmp\pra03-g2fix01-review02\worldview` |
| CI 对照 | run [47718502585](https://github.com/luqizheng/worldview/actions/runs/47718502585)：`headSha=51993ced`（精确 code HEAD）、event=workflow_dispatch、conclusion=success、jobs = windows-latest Debug ✓ / Release ✓——与 plan.md §10.75 声明一致（经 GitHub API 独立核对） |

## 3. 完整 Diff 审查

`git diff --stat 85ec6240 66f5e191`：恰好 3 个文件，+369/−1，无其他任何变更：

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
- 门禁表述核对：新增文本中 G2 未被宣布 APPROVED；G3–G5 在所有修改处均保持 **BLOCKED / NOT AUTHORIZED**（plan.md §10.75、Taskbook supplement）。

## 4. F-1 逐项审查（10 项测试）

目标文件全文独立阅读；生产权威 `BuildEligibleEntries`（`SnapshotSpatialIndex.cs:89-110`）逐行对照；关键类型逐一从源码验证：`SceneContentItem.RenderBounds` 为 get-only 自动属性且构造期 `geometryBounds.HasContent` 校验 + margin ≥ 0（point: MarkerRadius>0 强制；line/polygon: StrokeWidth/2 或 0）→ 公开构造恒非空 RenderBounds；`ItemId = scene.item.{kind}.v1/{MapId:D}/{ObjectIdentityId:D}/{GeometryComponentId:D}`（全小写字符空间）；`BlankBackgroundItem` 为 `sealed record : SceneItem`（非 content item）；`SceneLayerIds.MapGeometry = "scene.layer.map.geometry.v1"`。

| # | 检查项 | 对应测试 | 结论与依据 |
|---|---|---|---|
| 1 | SCID/1 空白 Snapshot 返回空集合 | `GetEligibleEntries_BlankScid1Snapshot_ReturnsEmpty` | **PASS**。经真实 `SceneAssembler.Assemble` 构建；先断言 `IdentitySchemaVersion == BlankSceneSchemaVersion` 锚定 SCID/1，再断言空集合——非空洞测试。 |
| 2 | SCID/2 空内容 Snapshot 返回空集合 | `GetEligibleEntries_EmptyScid2Snapshot_ReturnsEmpty` | **PASS**。经真实 `AssembleContent` 空内容投影构建，断言 `== CurrentSchemaVersion` 锚定 SCID/2。 |
| 3 | 正式 MapGeometry 内容返回正确 Entry | `GetEligibleEntries_ReturnsFormalMapGeometryContent_WithExpectedEntryValues` | **PASS**。恰好 3 个正式内容项（point/line/polygon）；每条目预期从 Snapshot 图层按 ItemId 定位 item 后比对 `ItemId`/`ContentFingerprint`/`RenderBounds` 三字段——由 item 自身字段直接推导，不读生产索引状态。 |
| 4 | 非 MapGeometry 层被排除 | `GetEligibleEntries_ExcludesItemsOutsideMapGeometryLayer` | **PASS**。夹具将**正式内容项**（非 presentation-only）放入 Background 层与自定义层，直接触发层过滤分支（比仅放 presentation-only 项更强的夹具设计）；`Assert.Single` + 唯一命中 ItemId 精确断言 + 两排除项引用反证。 |
| 5 | 非 SceneContentItem 被排除 | `GetEligibleEntries_ExcludesPresentationOnlyItems` | **PASS**。`BlankBackgroundItem` 被放入 **MapGeometry 层内**，真正触发生产的 `is not SceneContentItem` 分支（排除层错位造成的假阳性通过）；正向 `Assert.Same(eligiblePoint, entry.Item)`。 |
| 6 | 空 RenderBounds 被排除 | `GetEligibleEntries_ExcludesItemsWithEmptyRenderBounds` | **PASS**（反射注入合理、必要且稳定）。源码核实该资格分支为防御分支：构造期拒绝 Empty GeometryBounds 且 margin ≥ 0 使 `Expand` 保持非空，公开构造路径不可达——反射注入是唯一可行手段且不修改生产实现。`RenderBounds` 为 get-only 自动属性，`<RenderBounds>k__BackingField` 是 Roslyn 自动属性稳定命名约定；helper 内置 `Assert.NotNull(field)` 与注入后 `Assert.True(item.RenderBounds.IsEmpty)` 双重自检，若约定变化将响亮失败而非静默假通过。夹具将该 item 置于 MapGeometry 层内，`IsEmpty` 分支真实触发。 |
| 7 | ItemId ordinal 排序 | `GetEligibleEntries_OrdersByItemIdOrdinal_IndependentOfInsertionOrder` | **PASS**。预期顺序由测试侧 `OrderBy(StringComparer.Ordinal)` 独立计算；另断言结果自身严格有序；并以打乱插入顺序重建快照复验顺序不变。插入序（point→polygon→line→point2）≠ ordinal 序（line<point<polygon 前缀 + 序号尾数），夹具真实具备捕获插入序依赖的能力。 |
| 8 | Entry.Item 指向传入 Snapshot 的原始对象 | `GetEligibleEntries_ItemReferences_PointToThePassedSnapshotObjects` | **PASS**。同 source → 同 ItemId、独立构造 → 不同引用（先 `Assert.NotSame` 证明两引用可区分）；`Assert.Same(itemInPassedSnapshot, entry.Item)` + `Assert.NotSame(itemInOtherSnapshot, entry.Item)` 正反两面；`Assert.All` + `ReferenceEquals` 证明全部条目引用都能在传入 Snapshot 的 MapGeometry 层中原样找到。FIX-01 核心性质（候选只来自当前 Snapshot）在 Presentation 层的直接守卫。 |
| 9 | null 参数抛 `ArgumentNullException` | `GetEligibleEntries_NullSnapshot_ThrowsArgumentNullException` | **PASS**。与生产 `ArgumentNullException.ThrowIfNull`（`SnapshotSpatialIndex.cs:84`）一一对应。 |
| 10 | 混合夹具与测试侧独立 oracle 一致 | `GetEligibleEntries_MatchesTestSideOracle_OnMixedFixture` | **PASS**。`OracleEligibleItemIds` 为测试侧独立 oracle：直接重扫 Snapshot 层结构、按序应用三条资格规则（MapGeometry ordinal、`SceneContentItem`、非空 RenderBounds）、测试侧 ordinal 排序——不调用任何生产候选构建逻辑。混合夹具单夹具覆盖全部三个过滤分支；另附硬编码精确期望 `[point, polygon]`，兜底 oracle 与实现共谬的理论风险。 |

### 重点审查项结论

- **预期值独立于生产实现推导** ✅：全部预期来自夹具字段、测试侧排序/oracle 或硬编码字面量；无任何一处调用生产候选构建逻辑构造预期。
- **是否间接调用生产 `BuildEligibleEntries`** ✅ 无：新文件内对 `SnapshotSpatialIndex` 的唯一引用即被测函数 `GetEligibleEntries` 本身（SUT）；oracle 为纯测试侧重实现；无 Desktop `SelectVisibleCandidates` 间接路径。
- **测试与实现共享同一错误假设** ✅ 风险受控：oracle 等价测试固有地重述资格规则，但测试 3/4/5/6 以具体夹具逐规则独立锚定（错任一条规则即 `Assert.Single`/精确 ItemId 断言失败），测试 10 的硬编码精确期望进一步兜底——单靠 oracle 共谬无法造成假通过。
- **夹具是否真正覆盖目标分支** ✅：`BuildEligibleEntries` 全部分支——层过滤（4、10）、类型过滤（5、10）、空 RenderBounds（6、10）、happy path（3、7、8）、ordinal 排序（7、10）、null 守卫（9）、空快照（1、2）——均有直接触发。
- **边界遗漏**：任务书要求的异常、空值、排序、引用身份四类边界全部覆盖。未覆盖的边缘（如同一 Snapshot 内重复 ItemId 的排序稳定性、跨层同 ItemId）超出 F-1 授权范围（"空集合、排序、排除规则"），且重复 ItemId 场景受上游装配唯一性约束管辖，不构成发现。
- **测试通过但未验证真实行为**：未发现。空集合测试以 SCID schema 版本断言锚定夹具真实性；值断言覆盖 Entry 全部三个数据字段；引用断言正反两面；排序测试含打乱插入序复验。

## 5. F-2 文档审查（Taskbook 环境记录修正）

`git diff` 逐行核对 Taskbook G2-FIX-01 条款（原句注记 + 两段落新增），并与原独立审查报告 §5 表格逐字对照：

1. **16 个失败被准确限定为实现者报告环境现象** ✅。原报告句内在 "reproduced against baseline `bdc8773`" 后加粗插入 "**in the implementer's reporting environment**"；新增 "F-2 environment qualification" 段明确表述为 "machine-specific phenomenon of the implementer's reporting environment only"，并声明不得描述为 "pre-existing failures verified as general facts"。
2. **准确区分独立 Fresh-Clone 结果** ✅。新段引用原审查报告 §5：baseline `bdc8773` 与实现 HEAD `6a607e3e` 两处 Infrastructure/Application 均为 **422/422 与 200/200**——与原报告表格逐字一致（本审查已从 review 分支取原报告核对）。
3. **未错误推断失败根因** ✅。"the root cause has **not** been determined"；"(e.g. local database/environment configuration)" 以 e.g. 标记为例示性假设，紧随 not-determined 声明之后，未被表述为结论。
4. **未将未定根因描述为已确定事实** ✅。同上；证据边界完整保持。
5. **历史记录与当前状态清晰区分** ✅。三层结构：原报告句保留（historical record）→ F-2 资格限定段（follow-up 2026-12-07）→ Review status supplement（声明前句为交付时状态的历史记录，记录独立审查已完成）。观察项 O-1（§7）记录一处轻微字面张力，不构成缺陷。
6. **未错误改变 G2 验收门禁** ✅。原 "Review/gate" 段原样保留（含 "Do not describe this as a fresh-clone review or claim G2 approval" 的交付时状态）；supplement 仅记录审查已完成的事实并重申：G2 门禁批准仍需产品负责人签收、G3–G5 BLOCKED / NOT AUTHORIZED。门禁语义零变化。

**证据边界**：16 个 `FieldPackageValidationException` 失败在本 fresh-clone 环境再次零复现——Infrastructure 422/422、Application 200/200（Debug 与 Release 双配置，见 §6）。本审查**不据此声称已查明实现者本地环境的故障根因**，仅确认其环境特有性与 F-2 表征一致。

## 6. 实际验证记录（Fresh-Clone，精确 HEAD 66f5e191）

全部命令与结果在本审查环境独立执行，未采信 CI 结论或交付文档数字：

```text
git clone git@github.com:luqizheng/worldview.git            # SSH over 443，全新目录
git checkout 66f5e1919d63798e9ae6f80b15f31711c61c4beb       # rev-parse 逐字验证
dotnet build WorldView.sln -c Debug                         # 0 错误（1011 个既有 analyzer 警告），13.1s
dotnet test  WorldView.sln -c Debug --nologo                # exit 0，总 1846/1846
dotnet build WorldView.sln -c Release                       # 0 错误，6.6s
dotnet test  WorldView.sln -c Release --nologo              # exit 0，总 1842/1842
dotnet exec tests/WorldView.Presentation.Tests/bin/Debug/net11.0/WorldView.Presentation.Tests.dll -list tests
                                                            # EligibleEntries 恰好 10 个
dotnet exec …Presentation.Tests.dll -class …SnapshotSpatialIndexEligibleEntriesTests
      -xml <evidence>/presentation-eligible-debug.xml       # Total 10, Errors 0, Failed 0, 0.148s
dotnet exec …Presentation.Tests.dll -class …SnapshotSpatialIndexEligibleEntriesTests
      -result-xml <evidence>/presentation-eligible-release.xml  # Total 10, Errors 0, Failed 0, 0.111s
```

| 项目 | Debug @ 66f5e191 | Release @ 66f5e191 |
|---|---|---|
| Domain | 784/784 ✅ | 784/784 ✅ |
| Infrastructure | **422/422 ✅（0 失败）** | **422/422 ✅（0 失败）** |
| Application | **200/200 ✅（0 失败）** | **200/200 ✅（0 失败）** |
| Presentation | **209/209 ✅（199+10 新增）** | **209/209 ✅（199+10 新增）** |
| Desktop | 231/231 ✅ | 227/227 ✅ |
| **合计** | **1846/1846，0 失败** | **1842/1842，0 失败** |

- **独立执行确认（任务书 §7 第 7 项）**：`-list tests` 发现的 EligibleEntries 测试恰好 10 个、与任务书清单一一对应；`-class` 定向执行 Debug **10/10**、Release **10/10**（均为 Errors 0, Failed 0）；XML 报告两份，逐一列出 10 个测试名且全部 `result="Pass"`。
- 与交付声明（plan.md §10.75）对照：Presentation 209/209 双配置、Desktop 231/227、Domain 784/784 全部吻合；实现者环境报告的 16 个失败在本环境零复现，与 F-2 表征一致。
- 无测试基础设施故障或环境配置问题需区分；solution 级 `dotnet test`（MTP）在本 fresh-clone 环境正常工作。
- Debug/Release Desktop 测试数差异（231 vs 227）为条件编译既有差异，与 PR #119 交付记录及原审查报告 §5 一致，非本 PR 引入。

## 7. 新发现问题

**无 P0 / P1 / P2 / P3 级阻断或需修问题。** 以下三条为非阻断信息性观察，**不要求修改任何已交付内容**：

| ID | 级别 | 位置 | 描述 |
|---|---|---|---|
| O-1 | 信息（非阻断，无需行动） | Taskbook G2-FIX-01 报告句 | F-2 对原历史句子的处理是**原地加粗注记**（插入 "in the implementer's reporting environment"）而非逐字节保留原句，与段落末尾 "The original reporting sentence above is retained as historical record" 存在轻微字面张力。数字、失败计数与 CI 链接完整保留，注记提升句子准确性、防止孤立阅读时误导——判定为改善而非篡改，不构成缺陷。 |
| O-2 | 信息（非阻断，超出 PR #120 范围） | plan.md §10.74（base 既有内容，本 PR 未触碰） | 该历史记录存在转写错位："Presentation 416/422 (six…)" 与 "Desktop 199/199" 的项目标签与权威记录（Infrastructure 416/422、Application 190/200、Presentation 199/199）不符。本审查是在阅读 §10.74 原文时独立发现该错位、并经 Taskbook/原审查报告双重核对确认的。PR #120 新增的 §10.75 已给出正确映射。属历史记录小瑕疵，可作为未来 docs 清理的可选项。 |
| O-3 | 信息（非阻断，超出 PR #120 范围） | plan.md §10.75 环境描述 | §10.75 称 MTP `dotnet test` named-pipe 握手故障 "machine-wide in this dev environment"。本 fresh-clone 环境（与实现者工作区同一物理机）solution 级 `dotnet test` Debug/Release 均正常完成（~44s/45s），与第一轮复审的 fresh-clone 体验一致——该故障呈现为**实现者 dev 工作区局部**而非机器全局。不影响本 PR 任何内容（该句是对实现者本地验证方式的真实描述，且 CI 提供了独立全量验证），仅作环境表征记录。 |

## 8. 与第一轮复审报告的关系

第一轮复审（REVIEW-01，分支 `9fb9f19f`）与本轮（REVIEW-02）针对同一精确 SHA `66f5e191`。本轮的全部技术判断——F-1 十项逐一对照、生产实现与关键类型源码验证、F-2 六项对照、diff 范围核实、Debug/Release 全量与定向执行——均由本轮独立重新生成；两轮结论一致（10/10 + 6/6 PASS，验证数字吻合，O-2 错标由本轮在阅读第一轮报告 §7 之前独立发现）。本报告自含全部证据，不依赖第一轮报告成立。

## 9. Independence Disclosure

- 本审查自 GitHub 全新 clone（`C:\projects\review-tmp\pra03-g2fix01-review02\worldview`），checkout 精确 SHA `66f5e191`，与实现者工作目录（`C:\projects\world-view`）及其 bin/obj/测试结果/构建输出完全隔离；NuGet 包缓存为机器级全局缓存，非实现工作区产物。
- round-0 与 round-1 两份审查报告按任务书 §3 作为背景阅读；本报告对 F-1 的全部判断（生产 `BuildEligibleEntries` 逐行对照、关键类型源码验证、夹具分支覆盖分析）与对 F-2 的全部判断均由本审查独立完成，未沿用先前报告结论作为证据。
- **透明披露**：原 G2-FIX-01 独立审查、第一轮 follow-up 复审与本轮复审由同一评审职能的先后会话执行（同一 AI 评审角色）；本轮全部技术判断、执行结果与结论均为本次 fresh-clone 独立再生成。
- 全部构建/测试在本审查环境独立执行，未以 CI 结论或交付文档陈述替代本地验证；CI 仅作为交叉核对项（§2）。
- macOS 未运行：任务书 §7 仅要求 Windows Debug/Release；macOS 在 plan.md §10.36 下继续延后至 V1.0 之后——作为环境限制如实披露，不计入验证缺口。
- 未修改 PR #120 的任何文件（报告提交于独立 review 分支）；未执行任何合并操作（PR #119/#120 的 MERGED 状态在本审查开始前已存在）；未修改 PR #119；未批准或改变任何门禁；未启动 G3–G5。

## 10. 最终结论

**APPROVED**

- **F-1**：10 项检查全部 PASS。测试预期全部独立于生产实现推导，不调用生产 `BuildEligibleEntries`；资格规则全部分支获得真实触发的直接守卫；反射注入空 RenderBounds 是必要（公开构造不可达）、稳定（Roslyn 自动属性命名约定 + 双重自检响亮失败）、不触生产实现的手段；引用身份、排序、空集合、异常边界完整；无空洞测试。
- **F-2**：6 项检查全部 PASS。16 个失败被准确限定为实现者报告环境特有现象，独立 fresh-clone 结果（422/422、200/200）引用准确，根因未定边界保持，历史记录与当前状态清晰分层，G2 门禁语义零变化。
- **Diff 范围**：恰好 3 文件（+369/−1），零生产实现变更，零 Renderer/Binding/Coordinator 触碰，零 G3–G5 工作，零依赖/基础设施变更；提交结构与 plan.md §10.75 声明逐条吻合；CI run 47718502585 在精确 code HEAD `51993ced` 双 job 绿（API 独立核对）。
- **验证**：Debug 1846/1846、Release 1842/1842 全绿；10 个新测试在双配置下显式执行 10/10 并有逐测试 XML 证据（Debug 0.148s / Release 0.111s）；16 个环境特有失败在本环境再次零复现。
- **新发现**：0 个 P0–P3 需修问题；3 条非阻断信息性观察（O-1 历史句注记的字面张力、O-2 plan.md §10.74 既有项目名错标、O-3 MTP 故障的环境范围表征）。

**门禁状态**：本轮复审通过**不等于** G2 整体自动通过，也不改变任何门禁。审查对象 PR #120 在本审查开始前已被产品负责人合并（2026-12-09）；本审查未执行、未阻碍、未替代任何验收动作。G3、G4、G5 相关工作继续不在本任务书授权范围内。任务完成后停止，不自行启动下一阶段。
