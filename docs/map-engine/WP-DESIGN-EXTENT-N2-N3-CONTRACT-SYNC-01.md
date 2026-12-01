# WP-DESIGN-EXTENT-N2-N3-CONTRACT-SYNC-01 — 正式契约同步任务书

- **任务类型：** 设计契约同步（documentation-only）
- **状态：** READY FOR EXECUTION
- **基线分支：** `design/extent-n2-n3-product-decisions`
- **基线 SHA：** `967866162f7cf3c72fe53f6f7d9d0b40f7133254`（PR #59 merge commit）
- **执行分支：** `docs/extent-n2-n3-contract-sync-r1`
- **任务书提交：** 本文件所在分支的当前提交
- **前置工作：** WP-DESIGN-EXTENT-N2-N3-SIGNOFF-01，PR #59，已合并并独立复审通过
- **禁止事项：** 不启动 WP-40-B1；不修改生产代码、数据库、迁移或运行时行为

---

## 1. 目标

把已经通过独立复审并合并的 N2/N3 产品决策和验证证据，正式同步进当前权威设计契约，消除研究决策登记簿与正式契约之间的状态差异。

本任务不是重新研究或重新选择数值。所有产品决策均已关闭，不得重新打开：

- OD-N2-1：L0，无尺度等级；作者输入最小有意义要素尺寸 s。
- OD-N2-2：N/A；不进行尺度分类。
- OD-N2-3：全局固定 t = s / 2。
- OD-N2-4：Profile Adoption 时执行精确数值覆盖能力门；t ≥ 10·u·M，等号接受。
- OD-N3-1：nearest / ties-to-even，采用 MidpointRounding.ToEven。
- OD-N3-2：作者输入规则及 46 个产品 Fixture 的双实现证据通过。
- OD-N3-3：t 的合法 System.Decimal 值域及 scale 约束已确定。
- OD-N3-4：Windows/macOS × Debug/Release 四格 CI 工件已实际检查并接受。

最终目标是让 DESIGN-EXTENT、Spatial Reference Ownership 和 Scene 消费侧引用一致、明确、可供后续实现包使用。完成本任务不代表 WP-40-B1 自动获准。

## 2. 必读基线

执行前重新核对当前分支、HEAD、远端、工作区及文件，不得只依赖本任务书中的 SHA。

必须阅读：

1. 根目录 `plan.md`，尤其 §2.3、§2.4、§7、§8、§10、§12。
2. `docs/map-engine/DESIGN-EXTENT-contract-v0.1.md` 当前 r9。
3. `docs/architecture/core-domain/map-spatial-reference-ownership-contract-v1.md` 当前修订。
4. `docs/map-engine/DESIGN-SCENE-contract-v0.1.md` 当前 r8。
5. `docs/map-engine/research/extent-n2-n3/EXTENT-N2-N3-OPEN-DECISIONS.md`。
6. `docs/map-engine/research/extent-n2-n3/WP-DESIGN-EXTENT-N2-N3-SIGNOFF-01-REPORT.md`。
7. PR #59 的最终 head、最终独立复审记录和最终 CI 证据。

已知 PR #59 的事实（仍须重新核对）：

- PR #59 已合并到 `design/extent-n2-n3-product-decisions`，不是 master。
- Merge commit：`967866162f7cf3c72fe53f6f7d9d0b40f7133254`。
- 最终 PR head：`1e046ead3af09187ef7d5c2325eab3f3fdb95499`。
- 最终独立复审：PASS / READY FOR INDEPENDENT DESIGN REVIEW。
- 最终 PR run：`46560692847`；产品 Fixture 46/46、研究 Fixture 71/71、23 个真实 mutation 全检出，Windows/macOS × Debug/Release 四格全绿，工件已检查。
- PR #59 的范围没有修改正式 DESIGN-EXTENT、Spatial Reference Ownership、生产代码或 plan.md。

## 3. 必须同步的正式规则

### 3.1 L0：不引入尺度等级

正式契约必须明确：

- V1 不定义 World / Region / Locality / Site 等 Profile 尺度等级。
- 不存在 Extent → 等级分类器，也不存在由 Extent 尺寸自动推导 s 的规则。
- 作者显式提供正的最小有意义要素尺寸 s。
- Extent 仍是 Profile Adoption 的必要前置条件和派生来源快照；Extent 的幅值不参与 s、t、Q 或 p* 的推导。
- 不得把研究 Fixture 中的示例值误写成默认值、推荐值或隐式 Profile。

### 3.2 t、Q、舍入模式和表示 token

正式契约必须固定：

1. s 是正的 System.Decimal 输入。
2. 全局固定关系：t = s / 2。必须精确计算；不得舍入、截断或静默修正。
3. t 必须是正的 System.Decimal，规范化后 scale ≤ 27；不能精确表示或不满足合法值域时，Adoption 必须 fail-closed。
4. Q = t / 10 = s / 20。Q 的合法值域、规范化、系数和 scale 约束必须与现有 Gate Q1 规则一致；不得假设 Q 一定能用任意 Decimal 文本或 binary64 表示。
5. rounding mode 固定为 nearest / ties-to-even，即 .NET 的 MidpointRounding.ToEven。V1 不再把 AwayFromZero 或 directed rounding 列为可选产品策略。
6. p* 是满足量化误差界的最小非负整数，使用精确整数/有理数比较求解。对于 nearest / ToEven：
   - e_q = 10^(-p*) / 2；
   - p* = min { p ∈ [0, 28] : 2·Q·10^p ≥ 1 }。
7. NumericRepresentation 固定为 decimal-fixed/<p*>；p* 不得超过 28。
8. 必须保留 Q ≤ t/10、e_q ≤ Q、B3 Decimal representability 和 B4′ per-coordinate binary64 capability 的独立语义。
9. 决策路径不得使用 Math.Log10、double、float 或任何浮点近似来决定 p*、Adoption 或坐标是否可发布。

对 Q 的表达如需展开为整数/尺度形式，必须与现有精确算法及 SIGNOFF-01 Fixture 一致，不得另造等价性未经证明的算法。

### 3.3 OD-N2-4：Extent 覆盖能力 Adoption Gate

正式契约必须明确：

- 成功 Adoption 必须具有一个已声明且有效的 Map Extent。
- 矩形有效性先于数值能力门：MinX < MaxX 且 MinY < MaxY；反向、退化、缺失或非法 Extent 均 fail-closed。
- M = max(|MinX|, |MinY|, |MaxX|, |MaxY|)，来自本次 Adoption 所绑定的 Extent 快照。
- u = 2^-53（binary64 unit roundoff）。
- 必须精确检查 t ≥ 10·u·M；等号接受，不满足则拒绝 Adoption。
- 该检查证明整个声明 Extent 矩形的数值覆盖能力，不是几何内容合法域。
- Extent 外的几何内容仍然允许；每个坐标仍独立接受 B3/B4′ 的发布检查。
- 任何地方不得将 OD-N2-4 写成“对象必须落在 Map Extent 内”。

必须明确采用精确整数/有理数运算，不得将 u·M 或 10·u·M 先转成 double 再比较。实现表达必须与已通过的 C#/Python 双实现及 SIGN-EXT Fixture 一致。

### 3.4 Adoption provenance

正式契约必须把 Adoption 的来源快照定义完整，避免只写“derived from extent”。

至少明确以下信息的权威来源和持久化位置：

- source Map identity；
- source Extent revision identity；
- 该 Extent 的四个精确边界值；
- 作者输入 s；
- 派生 t、Q；
- rounding mode；
- p* / NumericRepresentation；
- 派生算法或规则版本标识。

要求：

1. 先检查现有 `SpatialReferenceDefinitionRecord.ProvenanceJson` 和 definition fingerprint 的真实实现；不要新增表或字段，除非证明现有结构无法承载。
2. Provenance 必须不可变并绑定到新建的 Map-specific Spatial Reference Definition identity。
3. 后续 Extent revision、Extent 清除或 Undo/Redo 不得改写历史 Profile 的 provenance。
4. 精确十进制量在 JSON provenance 中必须采用可无损往返的规范十进制文本；不得经 JSON number → binary64 → Decimal 的路径。
5. provenance 输入清单必须包含 rounding mode 和 t，不能只记录 s / Extent。
6. 不得复用另一 Map 的派生定义版本；每次 Adoption 创建新的 Map-specific immutable definition。
7. **DefinitionFingerprint 的十进制精确性检查（本任务新增的强制审查项）：** 当前 `SpatialReferenceRules.ComputeFingerprint` 将 `decimal` profile 成员作为 JSON number 放入匿名对象，再经 `FieldManifestCanonicalizer` 的 RFC 8785 JCS canonicalization。RFC 8785 的 JSON number 模型基于 IEEE-754 binary64；这条路径不能作为任意 System.Decimal 值的无损身份编码。正式契约必须明确：
   - `MaximumAbsoluteQuantizationError`、`MinimumAuthoringTolerance`、`SmallestMeaningfulFeatureSize` 在 fingerprint payload 中使用规范十进制 **JSON string**，不是 JSON number；
   - 字符串采用 invariant、唯一、无多余前导/尾随零、无正号、无负零、无指数形式的十进制文本；规范化规则必须在文档中固定，并与 SQLite invariant TEXT 持久化规则一致；
   - ProvenanceJson 内的 Extent 边界、s、t、Q 同样使用该规范十进制字符串；
   - JCS 只负责 JSON 对象/字符串/属性排序的确定性，不再承担十进制数值的 binary64 canonicalization；
   - DefinitionFingerprint 仍覆盖完整 Profile 数值和完整 ProvenanceJson；任何一个十进制值变化都必须改变 fingerprint。
8. 增加设计验收向量：构造两组数值在 binary64 下可能映射到相同浮点值、但 System.Decimal 精确值不同的 Profile；确认规范字符串不同且最终 DefinitionFingerprint 不同。另覆盖等值不同词法输入（如尾随零）规范化后得到相同 canonical decimal string 和相同 fingerprint。
9. 当前代码路径尚未满足上述精确编码要求时，必须将其记录为**后续 Profile Adoption 实现的强制修复门**，不得在报告中声称现有 fingerprint 已经证明十进制精确。由于项目尚无正式用户/历史业务数据，本设计可以直接收敛到精确编码，不保留旧 fingerprint 双轨兼容。

若研究报告或现有代码无法证明某个 provenance 字段的确切名称/编码，先记录为明确问题，不得臆造现有实现。

## 4. 文件修改范围

### 必须修改

1. `docs/map-engine/DESIGN-EXTENT-contract-v0.1.md`
   - 新增 r10 修订记录，不覆盖历史 r9。
   - 更新 §5.7、§8.1、§8.3、§8.7、§9、§10 D2、§15、§16 的当前状态/依赖/未决项、§20 的 N2/N3 决策记录，并新增本轮修订历史。
   - 将 N2/N3 从 OPEN numeric gate 改为 CLOSED / product decisions signed off。
   - 删除当前规范性段落中已经被产品裁决取代的“t 如何由 s 选择尚未固定”“directed rounding 仍可选”等过时规则；历史修订记录可保留为历史事实。
   - 同步交叉引用、表格摘要、验收测试编号及状态，避免正文与摘要相互矛盾。

2. `docs/architecture/core-domain/map-spatial-reference-ownership-contract-v1.md`
   - 增加一次明确修订记录，保留 V1 文档身份，不随意改成新产品版本。
   - §3、§7、§8、§9 中凡涉及 Profile ownership、Adoption、Profile validation、provenance、验收条件的表述，必须引用 DESIGN-EXTENT 的权威数值规则。
   - §7 的 initial configuration、empty-Map adoption/readoption、coordinate-frame invariance、coordinate-bearing-content predicate、事务原子性规则必须保持与 r9 完全一致；不得重新引入 one-time/no-rebind 旧规则。
   - 不在此处复制另一套 p* 算法或数值公式；该契约负责所有权和生命周期，DESIGN-EXTENT 负责精度数值语义。

### 条件性修改：DESIGN-SCENE

`docs/map-engine/DESIGN-SCENE-contract-v0.1.md` 只允许进行必要的引用和依赖状态同步：

- 将旧的 DESIGN-EXTENT r7 引用更新到本次正式契约修订。
- 将“依赖 N2–N4 adoption”的描述拆分为：数值决策已签署；正式 Profile Adoption 实现仍是 WP-40-B1 / 后续实现包的前置条件。
- 不得改变 SCID、SCN、SceneItem、SceneStyle、SceneBounds、Scene Snapshot 或身份编码语义。
- 如果没有实际过期引用，不要为了凑文件数修改 DESIGN-SCENE。

### 禁止修改

- 根目录 `plan.md`。
- 任何生产代码、测试代码、生产数据库、Schema、EF migration。
- 研究 Fixture、产品 Fixture、C#/Python 研究验证器及 CI workflow。
- PRA-01、PRA-02、PRA-03、Renderer 实现。
- WP-40-B1 相关代码或任务执行。
- Theme 契约。
- 其他无关文档或工作包。

## 5. 上游契约冲突检查

必须检查 DESIGN-EXTENT 的依赖契约，尤其 ME-05-04 §5.1 / §11 和 P2-09-25 §5 / §7：

- 若上游契约中的“由 Extent 推导 Profile”与 L0（Extent 是 Adoption 前置条件/provenance 来源，不参与 s/t/Q/p* 数值推导）存在语义冲突，必须在正式契约中给出明确的解释或 supersession 引用。
- 不得仅修改 DESIGN-EXTENT 的摘要行而留下上游规范性条文冲突。
- 不得未经记录擅自扩大修改范围。若必须修改 ME-05-04 或 P2-09-25，先在交付报告中列出精确条款、冲突和最小修订建议，等待产品负责人批准后再扩展本任务。
- P2-09-25 的 Q ≤ t/10、精确十进制、版本化序列化原则不得被削弱。

## 6. 与 r9 空 Map Readoption 的关系

DESIGN-EXTENT r9 与 Spatial Reference Ownership 当前修订已处理空 Map readoption 的 P1-1。该行为不属于本任务的重新设计范围。

本轮必须保留：

- 初次配置与 Profile Adoption 是不同操作；
- 未绑定 Map 的 initial configuration 仍走 BindInitial；
- first adoption / empty-Map readoption 走原子 AdoptDefinition / AdoptMapSpatialReference；
- 只有不存在 coordinate-bearing content 才允许 readoption；
- coordinate-frame equivalence 必须严格证明；
- 一旦有 coordinate-bearing content，后续定义变化仍 fail-closed，直到独立 conversion workflow；
- 每次 adoption 创建新的 Map-specific immutable definition；
- 不得因数值签署而修改 r9 的内容谓词、事务边界或测试范围。

## 7. 验证要求

本任务是纯文档同步，不要求重跑 SIGNOFF-01 的 71/46 fixtures；应复用并准确引用已经通过的证据，不得伪称本轮重新执行。

必须完成：

1. 全文检索 DESIGN-EXTENT 当前规范性内容中的 N2/N3 OPEN、t/s 未固定、directed rounding、旧的尺度等级表述和过期引用。
2. 全文检索 Spatial Reference Ownership 中的 one-time/no-rebind 旧措辞、Profile values remain open、无数值约束等过时表述。
3. 对照 SIGNOFF-01 决策登记簿和报告，逐项核对 N2-1、N2-2、N2-3、N2-4、N3-1、N3-2、N3-3、N3-4。
4. 重新计算或独立手算关键关系的少量代表值，确认文档公式没有抄写错误；不要重新生成或修改 Fixture。
5. 验证 provenance 精确十进制文本路径与现有 fingerprint 结构相容。
6. 验证 DESIGN-SCENE 仅引用 Extent 的定义，不引入第二套 numeric authority。
7. `git diff --check`。
8. 核对最终 diff 仅包含批准文件；无生产代码、数据库、migration、研究语料、workflow 或 plan.md 改动。

平台证据继承自 SIGNOFF-01 的最终 Windows/macOS × Debug/Release run `46560692847`，不是本轮平台测试。

## 8. Git 交付要求

- 执行前确认 `docs/extent-n2-n3-contract-sync-r1` 当前 HEAD；不得假设仍为本任务书提交。
- 不覆盖或丢弃已有 WIP。
- 只在该任务分支提交和推送。
- 不创建 PR，不合并任何分支，不修改 master。
- 不修改 plan.md。
- 最终状态：**READY FOR INDEPENDENT DESIGN REVIEW**，不得自行宣布正式接受。
- 交付报告写入 `docs/map-engine/WP-DESIGN-EXTENT-N2-N3-CONTRACT-SYNC-01-REPORT.md`。

## 9. 完成交付报告

报告必须包括：

1. 执行前和最终分支、HEAD、远端状态。
2. 基线 SHA、任务书 SHA、最终 commit SHA。
3. 修改文件清单、逐文件 diff 统计。
4. N2-1…N2-4、N3-1…N3-4 的逐项正式契约落点。
5. t、Q、p*、ToEven、Extent Gate 的规范性公式及精确算法说明。
6. Provenance 字段、规范编码、fingerprint 绑定方式。
7. Spatial Reference Ownership 各节同步内容和保留的 r9 生命周期规则。
8. DESIGN-SCENE 是否修改及理由。
9. ME-05-04 / P2-09-25 冲突审查结论；若存在未解决冲突，明确 BLOCKED。
10. SIGNOFF-01 的 Fixture、mutation、CI Run 和工件证据引用；明确本轮未重跑这些测试。
11. `git diff --check` 和最终范围检查结果。
12. 明确声明没有修改 plan.md、生产代码、数据库、migration、研究 Fixture、验证器或 workflow。
13. 明确 WP-40-B1 仍未授权。

## 10. 最终验收标准

只有同时满足以下条件，才可提交 READY FOR INDEPENDENT DESIGN REVIEW：

- 正式 DESIGN-EXTENT 已完整承载 N2/N3 已签署规则，不再保留旧的 OPEN 数值决策。
- 精确数值算法、Extent Adoption Gate、Extent 非几何合法域语义无歧义。
- Profile provenance 完整、不可变、精确十进制无损，并进入 definition fingerprint。
- Spatial Reference Ownership 与 DESIGN-EXTENT 的职责边界清晰，无重复算法、无生命周期冲突。
- DESIGN-SCENE 的引用与依赖状态准确。
- 上游依赖契约不存在未处理的规范性矛盾；若有，明确 BLOCKED，不得宣称通过。
- 没有越界修改。
- 本地与远端提交一致。

完成后停止，等待独立复审。WP-40-B1 不得在本任务中启动。
