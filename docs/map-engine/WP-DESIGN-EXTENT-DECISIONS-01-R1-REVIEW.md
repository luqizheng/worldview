# WP-DESIGN-EXTENT-DECISIONS-01-R1 — 独立复审报告

- 复审结论：**CHANGES REQUESTED**（R1 需一次纯文档修订后复审）
- N2/N3 Fixture Research：**ALLOWED WITH CONDITIONS**（四项条件，见 §9）
- 问题计数：BLOCKER 0 · P1 1 · P2 6
- 复审日期：2026-11-30
- 仓库：`github.com/luqizheng/worldview`
- 复审分支：`design/extent-scene-contracts`
- 复审目标 HEAD：`2641264c6969c8a651e88fe1e6e547147dd68f4c`（与推送时 `origin/design/extent-scene-contracts` tip 一致）
- 复审基线（master）：`be78741f29e7c46ddca1fdc1a19d4ea7b47bb08b`
- 被复审交付物：`docs/map-engine/WP-DESIGN-EXTENT-DECISIONS-01-R1-DELIVERY.md` + `docs/map-engine/DESIGN-EXTENT-contract-v0.1.md` 的 r8+R1 修订（提交 `61e07c4`、`cb24f03`、`0184c03`、`2641264`）

## 0. 复审独立性声明

- 全程只读：未修改任何既有文件、未创建 PR、未合并、未启动 WP-40-B1、未触碰 N2/N3 数值决策。复审期间唯一的仓库状态变化是 `git fetch` 更新远程跟踪引用。
- 本报告是按目标提交独立取证后撰写的：契约按 `2641264` 版本全文通读（984 行），并逐行核对了 `bd2cd45..2641264` 的 diff；交付报告仅作对照，不作结论依据。
- 代码结论全部来自阅读 `WorldView/` 源码与测试（该目录在分支上与 master 零差异），未运行测试；R1 无代码改动，无需构建证据。
- 本文所引契约行号均指 `2641264c6969c8a651e88fe1e6e547147dd68f4c` 版本的 `docs/map-engine/DESIGN-EXTENT-contract-v0.1.md`，可用 `git show 2641264:docs/map-engine/DESIGN-EXTENT-contract-v0.1.md` 复查。

## 1. Git / 范围核查（复审要求 9）

| 项 | 结果 |
|---|---|
| 目标 HEAD = 远端 tip | 一致（`2641264`） |
| 分支领先 master | 13 个提交；merge-base 即 master `be78741`；master 在分支生命周期内未移动 |
| 分支文件范围 | 仅新增 5 个 `docs/map-engine/` 文件（+2602 行）；`WorldView/`、`plan.md`、其余文档零改动 |
| R1 四提交范围 | 仅改 2 个文件（契约 +34/−11 行为契约修订；+82 行为 R1 交付报告）；逐提交核对无越界 |
| PR / CI | 无 PR、无 CI run；`plan.md` 未被分支修改，队列 #10 仍为 PENDING |
| 推送方式 | 快进、无 force；master 未动 |

**PASS。**

## 2. 首次 Profile 采用可否使用 `BindInitial`（复审要求 3）

**首次采用：成立。** 证据链：

1. FOUNDATION-01A §4（`docs/architecture/FOUNDATION-01A-default-spatial-reference-implementation-v0.1.md:54`）明文允许：在 Map objects、Initial State members、Field Datasets 均不存在时，initial-bind 操作可用显式选定定义替换内置默认帧；内容产生后该 API 不可再用，变更须走独立坐标转换流程。
2. 实现（`WorldView/src/WorldView.Infrastructure/Persistence/CoreDomain/SqliteCoreDomainDatabase.SpatialReferences.cs:80-128`）：当前绑定为内置默认（通过 `ValidateDefaultLocalCartesian`）且三张内容表均无行时，重绑放行并在一个事务内完成。
3. 仅声明 Extent 的修订（DESIGN-EXTENT §5.3/§6.2 设计）只写 revision 行与四个 extent 列，不产生成员行——`BindInitial` 的内容检查不会被触发。"Extent 修订本身不是坐标内容"的 R1 断言与实现一致。
4. 采用只附加 Profile、不改坐标框架，`FirstSliceGeometryInsertionGate` 与 Field 发布闸门读取绑定后定义，行为不变——首次采用无需几何转换成立。

**之后的任何采用：不成立**（P1-1）。

## 3. BLOCKER / P1 / P2 问题

### P1-1 无坐标内容时的"再采用"走不通，R1 却记为已解决

R1 §2.3 / 契约 §20.3 规则 4（第 918 行）规定"无坐标内容时再采用走规则 1"，而规则 1（第 915 行）的机制是"通过 FOUNDATION-01A 现有 `BindInitial` 替换内置默认绑定"。这条分支在现有实现中不存在，五处证据：

1. **实现**：`SqliteCoreDomainDatabase.SpatialReferences.cs:102` 在重绑前要求当前绑定通过 `ValidateDefaultLocalCartesian`——即当前绑定只能是内置默认定义。首次采用后绑定携带 Profile，第二次调用在第 102 行即抛 `CoreDomainConflictException`，永远到不了第 104 行的内容检查。现有测试 `BindInitial_DoesNotReplaceAnExistingSpatialReference`（`SpatialReferenceServiceTests.cs:105`）固化的正是这一行为。
2. **所有权契约**：`docs/architecture/core-domain/map-spatial-reference-ownership-contract-v1.md:110` 明文 "The initial binding is one-time. Replacing an existing binding is rejected"；§9.2 将 no-rebind 规则记为 Completed。
3. **端口与服务文档**：`ICoreDomainDatabase.BindMapSpatialReference` 注释"不提供原位替换路径"；`MapSpatialReferenceService` XML 文档 "A later change is not exposed here"。
4. **上一轮交付自查**：工作区未跟踪的 `DESIGN-EXTENT-DECISIONS-01-DELIVERY.md` §6 已确认"`BindInitial` 一次性绑定"。
5. **R1 自身矛盾**：契约 §3 依赖表仍写 "binding is one-time"；§10 D2 仍写 "existing one-time binding replacement rule"——与规则 4 直接冲突。R1 的依赖影响清单只处理了所有权契约 §4.2/§5，未处理 §7。

**各状态下 R1 规则与现有实现对照**：

| Map 状态 | R1 规则指向 | 现有实现 |
|---|---|---|
| 内置默认绑定，无内容，已声明 Extent | 规则 1：首次采用 | 允许 |
| 已采用 Profile 的版本，无坐标内容 | 规则 4 → 走规则 1 | **拒绝**（非默认绑定不得替换） |
| 内置默认绑定，已有无几何对象 | 按规则 1 字面属"无坐标内容" | 拒绝（内容检查按行存在性，见 P2-1） |
| 任意绑定，已有坐标内容 | 规则 2：转换流程 | 拒绝（流程未实现，fail-closed 正确） |
| 绑定无 Profile 的自定义定义后想采用 | 未覆盖 | 拒绝 |

**后果**：声明 Extent → 采用 Profile → 发现尺度假设或最小要素选错，此时无任何坐标内容：规则 4 指向规则 1 被实现拒绝；规则 2 的转换流程未实现且本为转换内容而设。该 Map 只能重建。采用又不可撤销（规则 5），一次误操作即锁死。§20.3 测试要求清单中也没有"无内容再采用"这一条。

**附带措辞漂移**：§5.7 规则 4 由修订前 "must create a Map-specific version first" 改为 "creates/reuses only a definition version…"。若 "reuses" 指跨 Map 复用已含 Profile 的定义版本，则与规则 3 "来源绑定单一 source Map ID / Extent revision ID" 矛盾（复用版本携带的是别的 Map 的派生来源）。

**需产品负责人裁决（二选一）：**

- **方案 A — V1 不提供无内容再采用。** 改写规则 4：首次采用之后、转换流程落地之前不存在第二次采用路径；把该死局作为已知限制登记进 §16.5；补一条负向测试要求（二次 `BindInitial` 采用被拒且绑定/指纹不变）。改动最小，与所有权契约 §7 完全一致。
- **方案 B — 扩展绑定规则：无坐标内容时允许替换任意当前绑定**（仍一个事务内：插入新定义版本 + 重绑）。需同步修订所有权契约 §7、`ICoreDomainDatabase` 端口注释、`MapSpatialReferenceService` 文档，并在 Domain 与真实 SQLite 两层补测试（默认→V1、V1→V2、有内容拒绝、Map B 隔离、绑定框架不变性即 P2-2）。复审人推荐 B：空 Map 上改正选错的参数是自然产品需求，转换流程按定义是转换内容的，空 Map 并不需要它；但这改的是已实施并成文的规则，裁决权在产品负责人。

### P2-1 "坐标内容"前置条件的定义与实现不一致，并会挡住没有坐标可转换的 Map

- 规则 1 写"no Map Objects, no Initial State members that reference coordinate-bearing Assets, and no Field Datasets"（三个否定并列）；实现是三张表**任一有行即拒**：`MapObjectRefs` ∪ 任一 revision 的 `MapInitialStateRevisionMembers` ∪ `FieldDatasets`（`SqliteCoreDomainDatabase.SpatialReferences.cs:104-106`）。
- 12 个内置 Object 类型中仅 `point_of_interest`/`river`/`landmass` 受 `FirstSliceGeometryInsertionGate` 约束（`FirstSliceGeometryInsertionGate.cs:33` 对其余类型直接 return）。其余 9 类（settlement、road、lake 等）可在无 Profile、无几何的情况下注册进 Map。先建一个 settlement 再采用 Profile 会被拒，理由是"必须经过坐标转换流程"，但该 Map 没有任何坐标可转换。
- 契约未说明已被 Undo 但仍保留的 revision 是否算"已有内容"；实现是算的（成员行按全 revisions 查）。

**建议**：规则 1 的"坐标内容"定义改为与事务内判定谓词逐字对应；明确无几何对象是否阻止采用（若保持阻止，写明"必须先采用再创作"以及解除方式）。

### P2-2 首次采用缺少"坐标框架保持不变"的前置条件

"已声明的 Extent 不是坐标内容"仅在采用后定义保持内置默认框架（LocalCartesian/XY/world-unit/map-local/None/`{}`）时成立——§5.1 自己写明换轴序须重新声明 Extent。但规则 1 只要求新版本"包含所采用的 Profile"；现有 `BindInitial` 接受任意已注册定义（Domain 测试绑定的就是单位 `m`、带有限 valid domain 的定义）。经同一路径绑入框架不同的定义，会让已声明的 Extent 被静默重新解释，与规则 3"adoption-time Extent 快照"的语义冲突。

**建议**：规则 1 增加前置条件——采用版本的坐标框架必须与内置默认逐项相同，仅身份/版本/Profile/Provenance 不同；框架变化一律走规则 2。

### P2-3 原子性与"已声明 Extent"校验点未落实

- 规则 1 要求"定义插入与 Map 重绑是一个原子操作"；现有路径是两个独立事务（`InsertSpatialReferenceDefinition` 与 `BindMapSpatialReference`）。重绑失败会永久遗留一行无引用定义——定义无删除 API、同身份重复注册也不幂等。规则 1 说 "uses the existing … `BindInitial` path" 与原子性要求不能同时成立，需要新的组合事务（§15 item 7 应登记）。
- "已声明、有效 Extent"前置在现有路径不存在（Extent 尚未实现）。R1 未规定该校验必须读活动修订并与内容检查同事务完成；只在用例层校验会与并发 Undo/Clear 竞态。

### P2-4 派生来源（provenance）：不可变性明确；持久化位置未定且自相矛盾；fingerprint 要求欠具体（复审要求 6）

- **不可变性**：明确（immutable、inspectable、绑定到新定义身份、后续 Extent 修订不得混同为原始输入）。PASS。
- **持久化位置**：留给采用设计在"定义内 vs 单独不可变采用记录"二选一。后者需要新表，与同一节 "No schema change; … not a column" 断言不一致。实际上 `SpatialReferenceDefinitionRecord.ProvenanceJson`（`SpatialReferenceDefinition.cs:26`）已存在且已纳入 `ComputeFingerprint`（第 265 行），是无 schema 变更的现成位置，R1 未点名。
- **fingerprint 完整性**仅写"纳入完整性/指纹边界"，缺三点：
  1. 指哪个 fingerprint、组成是否变化未指明；
  2. 十进制值编码路径：`ComputeFingerprint` 走 System.Text.Json 序列化 + RFC 8785 JCS（`FieldManifestCanonicalizer`），非整数数值按 IEEE-754 binary64 进入指纹——来源中的 Extent 值与 Profile 值若以 JSON number 写入 `ProvenanceJson` 会损失精度，违反契约自身的 exact-decimal 纪律；应规定以字符串承载十进制精确文本（此条为复审人依 RFC 8785 数值序列化规则的推断，未做实证）；
  3. 输入清单不全：舍入模式（N3 决策）与 `t` 的来源未列入；采用版本 definition identity 的命名/派生规则未定。
- R1 新引入的待定项均未登记进 §16.5/§19.4/§20.6 的 open-items 清单。

### P2-5 可追溯性缺口

- R1 修改了规范性文字但修订标签仍为 r8，§16 无对应修订历史条目——同一 r8 标签对应两个不同内容集（`bd2cd45` 与 `2641264`）。
- 交叉引用未同步：§9 N4 摘要行与 §16.4 仍写"post-content conversion workflow 是 profile-adoption 的依赖"，未反映 R1 的"仅内容后再采用需要"语义。
- R1 交付报告缺 plan.md §8 要求的字段：最终 HEAD SHA、文档验证结果、已知风险与下一包建议；§3 未描述 `0184c03` 引入的 provenance 规则（仅标题行提及）。
- DECISIONS-01 交付报告（`DESIGN-EXTENT-DECISIONS-01-DELIVERY.md`）未提交，R1 报告 §4 的 "Prior finding" 在分支上无书面来源可查。

### P2-6 已有内容后 fail-closed 的证据缺口（复审要求 7；master 既有，非 R1 引入）

- **API/事务层 fail-closed 成立**：`core_map.spatial_reference_id` 创建后唯一的写路径是 `BindMapSpatialReference`；内容检查在事务内重读；定义仅 Insert/Find 两个接口、无 UPDATE/DELETE 路径；`SpatialReferenceRules.Validate` 拒绝指纹不匹配。
- **测试证据缺口**：真实 SQLite 适配器上"已有内容拒绝重绑"分支无测试触达。唯一相关断言 `Cd02FieldDatasetPersistenceTests.cs:262` 中 `another:reference` 未被播种为定义，调用在"目标定义不存在"检查处即被拒，未达非默认绑定分支，更未达内容检查分支（复审人依测试代码推断，未运行）。R1 §20.3 的 post-content fail-closed 测试要求目前无对应实现载体。
- `core_map.spatial_reference_id` 与 `core_spatial_reference` 无数据库级触发器；不可变性仅由 API 保证（所有权契约 §8 已把 direct-SQL 触发器记为 separate hardening item）。
- R1 测试要求"mutating a referenced definition is rejected by fingerprint validation"受 P2-4 第 2 点限制：经 binary64 的指纹对相差不足 1 ulp 的 Q/t/s 篡改不成立（同样为推断，未实证）。

## 4. PASS 项汇总

| # | 项 | 依据 |
|---|---|---|
| 1 | Git HEAD/分支/文件范围/PR 状态 | §1 |
| 2 | 首次采用可用 `BindInitial`、无需几何转换 | §2 |
| 3 | Extent 修改/清除/Undo/Redo 不隐式改变已采用 Profile（复审要求 5） | 按设计 Extent 只进 Initial State 修订链（§4.2/§5.3）；实现层修订/cursor 操作不写 `core_map`（`AppendMapInitialStateRevision`/`MoveMapInitialStateCursor`/`SelectMapInitialStateRedoChild` 仅写 revision/member/cursor 表）；绑定唯一写路径为 `BindMapSpatialReference`；`core_map` 无 raw-SQL UPDATE。R1 规则 3/5 与实现机制一致 |
| 4 | 已有坐标内容后转换流程 fail-closed（API/事务层） | P2-6 第一条 |
| 5 | N1/N5/N6 未被 R1 改动 | §20.2/§20.4/§20.5 及 §5.4/§5.5/§7/§9/§10/§11 相关处在 `bd2cd45..2641264` diff 中逐字为零 |
| 6 | N2/N3 仍开放（复审要求 8） | §8/§8.6/§8.7/§13 不在 diff 内；§9 中 N2/N3 仍 OPEN；无任何数值被采纳 |
| 7 | 与上游契约方向一致 | ME-05-04 §4 规则 5–6（定义变更=新 identity，内容后须转换）；ARCH-01 §2（"Changing it after geometry exists requires a separately designed … coordinate-conversion operation"） |
| 8 | WP-40-B1 保持冻结、无实现授权声明 | 契约 §15/§20.6 与交付报告一致 |

## 5. 九项复审要求逐项结论

| # | 复审要求 | 结论 | 关联问题 |
|---|---|---|---|
| 1 | 优先阅读 plan.md | 完成；分支未改 plan.md，#10 仍 PENDING | — |
| 2 | 独立阅读 R1 交付报告与契约 | 完成；交付报告范围陈述属实，但"再采用已解决"结论错误、provenance 规则未描述 | P1-1、P2-5 |
| 3 | 首次采用可否 `BindInitial` | 首次可以；此后任何采用不可以 | P1-1 |
| 4 | 首次采用前置条件完整性 | 不完整：谓词与实现不一致、缺框架保持、缺校验点 | P2-1/2/3 |
| 5 | Extent 修改/清除/Undo/Redo 不改 Profile | 成立 | — |
| 6 | 派生来源不可变性/持久化位置/fingerprint 明确性 | 不可变性明确；位置未定且与 no-schema-change 矛盾；fingerprint 欠具体 | P2-4 |
| 7 | 已有内容后转换 fail-closed | API/事务层成立；测试与 DB 级防护有缺口 | P2-6 |
| 8 | N1/N5/N6 未动、N2/N3 开放 | 成立；仅 §9 N4 摘要行滞后 | P2-5 |
| 9 | 分支 diff/文件范围/HEAD/plan.md | 成立 | — |

## 6. R1 是否通过的结论

**不建议按现状通过。** R1 声称已解决的"再采用语义"在无坐标内容分支上与现有实现及所有权契约 §7 直接冲突，且契约内部（§3、§10 D2 vs §20.3 规则 4）自相矛盾。需要一次纯文档修订后复审。

**R1 修订最小范围**：

1. P1-1 裁决（A 或 B）后，同步改写 §20.3 规则 1/规则 4、§15 item 7、依赖影响清单（含所有权契约 §7 的处置），并补对应测试要求；
2. "creates/reuses" 改回语义唯一表述；
3. 修订标签递增（r9 或 r8.1）+ §16 修订历史条目 + §9/§16.4 交叉引用同步 + 新增待定项登记进 open-items 清单。

P2-1…P2-4 可随同一次修订关闭，或登记为显式 open items 移交 profile-adoption 包设计，不单独阻塞 R1 通过。

## 7. 是否允许进入 N2/N3 Fixture Research

**允许，附四项条件：**

1. 研究只产出证据，不把任何数值采纳进生产路径（契约 §8.7 既有约束不变）。
2. 任务书须写明 Extent 在推导中的实际作用。r8 模型下 `p*` 仅由 `Q` 与舍入模式决定（§8.3 步骤 2），Extent 幅值不进入任何 Profile 字段——"Profile 由 Extent 推导"实际只体现为"尺度等级决定 `s`"。研究须给出各等级的 `s`、`t` 与 `s` 的关系、舍入模式，并说明任意合法 Extent 如何归入等级；否则采用操作无法从 Extent 得出 Profile。（§16.5 已登记 `t`–`s` 关系，但未登记 Extent→等级映射；此性质 r4 起即存在，非 R1 引入。）
3. P1-1 必须在 profile-adoption 设计开始前关闭（不要求在 fixture research 开始前）。
4. WP-40-B1 继续冻结；fixture research 启动时将 plan.md §10 #10 状态更新为 In Progress。

## 8. 附录：复审范围外的旁路发现

1. **持久化文档与代码不一致（master 既有）**：`docs/core-domain/P2-09-12_TX_COVERAGE_MATRIX_v0.1.md:57` 与 `docs/core-domain/CD-02-G3_GEOMETRY_MANIFEST_AND_TRANSACTION_GAP_ASSESSMENT_v0.1.md:182` 记载 `SqliteConnectionAccess` 已设置 `DefaultTimeout=5` 且存在测试 `BusyTimeout_ExternalWriterLock_FailsWithinBoundWithoutPartialWrite`；实际 `WorldView/src` 与 `WorldView/tests` 均无 `DefaultTimeout`，该测试名在全部 git 引用中仅出现于一次文档迁移提交（来源标注 unmerged PR #3）。文档同处记录"不设该项时命令等待实测约 30 秒"——即 master 上外部写锁冲突的实际表现可能就是约 30 秒后才报 `database is locked`（复审人未复现，仅引用文档记录）。建议以一次小的文档勘误澄清 TX-32 的真实状态。
2. **plan.md 内部状态滞后（master 既有）**：§10 表格第 7 行仍写 FOUNDATION-01 "IN REVIEW"，而 §Phase 3 已记 COMPLETE（PR #56）。

## 9. 结论一览

- R1：**CHANGES REQUESTED**（P1-1 裁决 + §6 最小修订后复审）
- N2/N3 Fixture Research：**ALLOWED WITH CONDITIONS**（§7 四项条件）
- WP-40-B1：维持冻结
- 本复审未修改任何既有文件、未创建 PR、未合并、未采纳任何数值
