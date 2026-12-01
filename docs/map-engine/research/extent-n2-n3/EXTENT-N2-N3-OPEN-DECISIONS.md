# EXTENT-N2-N3 Open Decisions

- Work package: `WP-DESIGN-EXTENT-N2-N3-FIXTURE-RESEARCH` / `WP-DESIGN-EXTENT-N2-N3-SIGNOFF-01`
- 修订:`PRODUCT-DECISIONS-01`(2026-12-01)——产品负责人已将后续 Open Decision 的常规技术/产品裁决委托给助手;本修订记录 OD-N2-1、OD-N2-4、OD-N2-3、OD-N3-1 的正式裁决,研究证据本身未被改写。
- 修订:`SIGNOFF-EVIDENCE-01`(2026-12-01)——`WP-DESIGN-EXTENT-N2-N3-SIGNOFF-01` 落地独立产品 Fixture 语料(29 fixtures,`fixtures/product-signoff-fixtures.json`,独立 schema,71 个研究 Fixture 逐字节未动)、C#/Python 双独立实现先对手推预期再互相交叉验证、负向自检全部检出(10 真实变异 + 控制组)、Windows 本地 Debug/Release 全绿;OD-N3-2 据此关闭。OD-N3-4 保持 Open,直至 Windows/macOS × Debug/Release 四格 CI 工件被查验并接受。
- 修订:`SIGNOFF-EVIDENCE-01-FIX1`(2026-12-01,PR #59 独立复审)——产品语料 29 → 41(schema v2),Extent 对成功 Adoption 必填 + 矩形有效性先于 M/能力门,负向自检 10 → 13 真实变异全检出。
- 修订:`SIGNOFF-EVIDENCE-01-FIX2`(2026-12-01,PR #59 第二轮独立复审三项 P2)——产品语料 41 → **46**(schema v3):R1 JSON 类型防御(`s` 为 null/number/boolean/object/array → `s_invalid`;`rounding_mode_token` 非字符串 → `rounding_mode_invalid`;**显式 null ≠ 属性缺失**,SIGN-ROUND-002 钉定缺失 → 默认 ToEven;修复前 C# 对多数类型输入未处理异常崩溃、Python 把显式 null 静默当缺失);R2 token 词法严格 ASCII(SIGN-TOKEN-001 增 6 个 Unicode 数字负向探针;修复前 Python `str.isdigit()`/`int()` 接受 Nd 类 Unicode 数字,与 C# 分歧);R3 报告/登记簿计数与证据统一为 FIX1 后真实数据并区分 PR head SHA 与 merge preview commit SHA;负向自检 13 → **23** 真实变异全检出。OD-N3-2 关闭依据的计数以本修订为准;OD-N3-4 保持 Open,直至最终 head 的四格工件被查验并接受。
- 修订:`SIGNOFF-EVIDENCE-01-FIX3`(2026-12-01,独立复审与最终 HEAD 四格工件验收)——基于 PR #59 run `46560136541` @ head `0397a14c01db09ffdcd39b49df463166381b3100`,实际检查 Windows/macOS × Debug/Release 四份工件:研究 71/71、产品 46/46、Python/C# 交叉比对 0 问题、23 mutation 全检出、构建零警告/错误。PR 事件 merge preview SHA=`45cdbb773697486e9ff1e67cf82c2f9c2a13cab3`;四格工件 ID:Windows Debug `15445602013`、Windows Release `15445576986`、macOS Debug `15445317327`、macOS Release `15445606733`。据此 **OD-N3-4 关闭**(平台证据已归档并接受);正式契约同步仍是独立后续步骤。
- 状态:OD-N2-1/2/3/4 与 OD-N3-1/2/3 已裁决/关闭;OD-N3-4 已关闭(平台证据已验收)。本文档是决策记录,最终规范语义须同步进入正式 EXTENT 契约后才可作为实现依据(该同步是独立评审后的显式步骤,不在 SIGNOFF-01 范围内)。
- 日期:2026-12-01
- 阅读顺序建议:OD-N2-1 → OD-N2-4 → OD-N2-3 → OD-N3-1 → OD-N3-2(其余按条件触发)

## Product decision register — 2026-12-01

| Decision | Outcome | Binding rule |
|---|---|---|
| OD-N2-1 | **CLOSED — L0** | V1 不引入尺度等级;作者直接提供最小有意义要素尺寸 `s`;Extent 不推导 Profile 参数。 |
| OD-N2-2 | **CLOSED — N/A** | OD-N2-1 选择 L0,不做 Extent 尺度分类,因此无需分类度量。 |
| OD-N2-4 | **CLOSED — A** | Profile Adoption 时精确检查 `t ≥ 10·u·M`;等号接受;失败则拒绝 Adoption。该检查只保证声明 Extent 范围内的数值覆盖能力,不把 Extent 变成几何合法域。 |
| OD-N2-3 | **CLOSED — fixed ratio** | 全局固定 `t = s/2`;不设分级表或按 Extent 改变系数。故 `Q=t/10=s/20`,并由所选舍入模式推导 `p*`。 |
| OD-N3-1 | **CLOSED — nearest / ToEven** | 使用 round-to-nearest, ties-to-even (`MidpointRounding.ToEven`)。 |
| OD-N3-2 | **CLOSED — author-input rule, evidence complete (SIGNOFF-EVIDENCE-01,计数经 FIX1/FIX2 修订)** | L0 下不提供等级表;作者输入 `s`,系统精确派生 `t=s/2`, `Q=s/20`, nearest/ToEven 的 `p*` 与 `decimal-fixed/<p*>`。fixture/双实现/交叉验证/负向自检证据已完整(当前 46 fixtures/C# 46/46 + Python 0 分歧/23 mutation 全检出;演进历程 29 → 41 → 46,见顶部修订记录);平台四格证据归 OD-N3-4,正式契约同步留待独立评审后的显式步骤。 |
| OD-N3-3 | **CLOSED — exact R7 domain** | `t` 必须为正 System.Decimal,规范化后 scale ≤ 27;等价于 R7 的完整载体特征化。验证器按精确整数/尺度检查,不得只检查 `t ≥ 10^-27`(合法值域存在间隙)。最小可实现值为 `10^-27`。 |
| OD-N3-4 | **CLOSED — Windows/macOS × Debug/Release evidence accepted (SIGNOFF-EVIDENCE-01-FIX3)** | GitHub Actions run `46560136541` @ PR head `0397a14c01db09ffdcd39b49df463166381b3100`;四格工件已实际下载检查并全部通过(研究 71/71、产品 46/46、Python/C# 0 分歧、23 mutation 全检出、0 warning/0 error)。工件 ID 与 merge preview SHA 见本文件顶部 FIX3 修订记录及交付报告 §6。正式契约同步仍留待独立后续步骤。 |

### Decision rationale

- `t=s/2`: 由契约总误差界 `e_q+e_c ≤ 2Q ≤ t/5`,可得作者坐标到 Scene 的数值误差不超过 `s/10`。这为最小有意义要素尺寸保留至少 90% 的数值尺度,同时避免 `t=s/10` 带来的不必要高精度、较大的 `p*` 与更窄的 B4′ 能力窗口;相比 `t=s`,它提供更稳妥的误差余量。该系数全局固定,不引入等级阈值。`s/2` 必须作为精确值可由 System.Decimal 表示,且所得 `t` 必须通过既有合法值域/Gate Q1;不允许四舍五入、截断或静默改写。若不满足,Profile Adoption 返回明确的参数不可表示错误,作者调整 `s` 后重试。
- `nearest / ToEven`: R5-F1 证明 nearest 的 `p*` 不大于 directed,且其量化误差界更小;ToEven 与 AwayFromZero 在本模型中有相同的 `p*` 和误差界,ToEven 的 tie 处理对称且无方向性偏置,因此采用 .NET 原生 `MidpointRounding.ToEven`。
- OD-N2-4 的 `M` 只用于 Profile Adoption 的能力覆盖检查;地图内容超出 Extent 仍然允许,并独立接受 B3/B4′ 逐坐标约束。

---

## OD-N2-1 — Extent→尺度等级映射是否存在、取哪种模型

- **问题 ID**:OD-N2-1
- **问题描述**:现有契约(r9)不存在"尺度等级"形式实体,也没有任何"任意合法 Extent 如何归入等级"的规则(ME-01-04 §3 明文四档为 working scopes 非 map 类型;§16.5 只登记了 t–s 关系,R1 §7 条件 2 点名该缺口)。若"Profile 由 Extent 推导"要成立,必须先决定等级概念是否存在、Extent 如何(或是否)归入。
- **影响范围**:§5.7 规则 3 的"declared extent first"叙事、profile-adoption 包的采纳入口设计、UI 的地图尺寸/建议提示、未来导出默认(Phase 11)。
- **现有证据**:本研究 §4.1/4.3/4.5(R1-A 独立性定理、候选模型、契约表达不一致);fixtures N2-L-901…906、N2-R-505。
- **候选方案**:
  - **L0 无等级(现状数学模型)**:作者直接选 (s,t)。优点:零新机制、与 §8.3 完全一致、无任意阈值;缺点:须修正"由 Extent 派生"措辞,UI 无法从 Extent 自动建议参数。
  - **L1 作者声明等级**:等级为作者输入;等级→(s,t) 查表。优点:总分类(无不可分类输入)、无剃刀、表即 N2 sign-off 形态、与"范围≠地图类型"相容;缺点:等级标签是纯作者上下文,不提供 Extent→参数自动推导。
  - **L2 幅值分带**:level = f(M_metric) 半开分带。优点:提供真实"Extent→等级"计算入口;缺点:度量选择改变结果(N2-R-505)、阈值任意(L-905 剃刀)、形式化与 ME-01-04 相抵触、无任何契约依据。
  - **L3 由 s 反推**:作者声明 s,等级=f(s) 仅展示。优点:s 已是 profile 输入;缺点:与 L2 同样有剃刀,且等级冗余。
- **各方案优缺点**见上;**本研究倾向(仅研究意见):L0 为数学最经济,L1 为产品最自然;L2/L3 证据反对**。
- **产品裁决(2026-12-01):CLOSED — L0。** V1 不引入尺度等级;作者直接选择 `s`,并按 OD-N2-3 的固定关系得到 `t`;Extent 不推导 Profile 参数。§5.7 规则 3 改为“先声明 Extent 作为 Adoption 前置条件及 provenance 来源快照,再由作者提供 `s` 并计算 Profile”;“先”不表示 Extent 幅值参与 `p*` 推导。
- **是否阻塞后续工作**:阻塞 profile-adoption 包的采纳入口设计;不阻塞本报告复审;不阻塞 OD-N2-3 之外的其他 OD。

## OD-N2-2 — 分类度量选择(条件性:仅当 OD-N2-1 选 L2/L3)

- **问题 ID**:OD-N2-2
- **问题描述**:若等级由幅值派生,必须先定义"幅值"用哪个度量:最大维度 D=max(MaxX−MinX,MaxY−MinY)、最小维度、面积、四边最大绝对值(可行域用的 M)、对角线——它们在非正方形/极端比例 Extent 上给出不同等级。
- **影响范围**:仅等级分类;不影响 p* 推导与 B3/B4′(它们只用 M=四边最大绝对值)。
- **现有证据**:N2-R-505(同一 1E9×1E-3 Extent:maxDim→World、minDim→Site、area→World(恰在带缘)、maxCoord→World)。
- **候选方案**:maxDim(倾向:与"地图覆盖跨度"直觉一致)/ minDim(对细长地图降级,可能意外)/ area / maxCoord(与可行域一致,复用同一 M)。
- **各方案优缺点**:maxCoord 与 B3/B4′ 共用同一量、最自洽;maxDim 最符合"范围"语义;minDim/area 在极端比例上行为反直觉。
- **产品裁决(2026-12-01):CLOSED — N/A。** OD-N2-1 选择 L0,不进行 Extent 尺度分类,因此无需分类度量。
- **是否阻塞**:条件性阻塞,不阻塞当前任何工作。

## OD-N2-3 — `t` 与 `s` 的关系(§16.5 已登记项的落地)

- **问题 ID**:OD-N2-3
- **问题描述**:契约明文"How `t` is chosen from `s` is the fixture's product decision and is not fixed here"(§8.3);§16.5 登记为 per-fixture product decision。采纳操作要从 (等级或作者输入) 得出 Profile,必须定下 s→t 的规则。
- **影响范围**:Profile 数值 sign-off(N2)的全部内容;每等级 p*;可行域窗口宽度。
- **现有证据**:本研究 §9.2 比较表(三候选在四等级示例上全部双模式可行);冲突面 c·s ≥ 10·u·M(N2-R-504 为唯一冲突形态)。
- **候选方案**:**t = s**(最宽松;p* 最小;总误差 ≤ s/5)/ **t = s/2**(折中)/ **t = s/10**(最精细;p* 最大;窗口最窄)/ 分级表(不同等级不同系数,是 L1 的自然形态)。
- **各方案优缺点**:更小的 t 给更细的栅格但更大的 p*(存储、可读性)与更小的 B4′ 能力界(Q·2^53); World 级示例在 t=s/10 下 p*=0 仍够用(§9.3),Site 级 t=s/10 下 p*=3;关键是冲突案例只出现在"大 M + 极小 s",需与 OD-N2-4 联合裁决。
- **产品裁决(2026-12-01):CLOSED — 全局固定 `t=s/2`。** 作者只需提供 `s`;系统精确推导 `t=s/2` 与 `Q=t/10=s/20`,不提供按等级变化的系数表。`t` 必须可由 System.Decimal 精确表示并通过 Gate Q1;不允许舍入或截断,不可表示时拒绝 Adoption 并提示作者调整 `s`。
- **是否阻塞**:阻塞 N2/N3 数值 sign-off 与 profile-adoption 包;不阻塞本报告复审。

- **产品裁决(2026-12-01):CLOSED — 采纳全局固定关系 `t = s/2`。** 不引入等级表或 Extent 相关系数。由 `Q=t/10` 得 `Q=s/20`;按总误差界 `e_q+e_c≤2Q`,作者坐标到 Scene 的数值误差上限为 `s/10`。此选择在精度余量与 B4′ 可行窗口之间取稳健折中;Profile Adoption 仍须通过 OD-N2-4 的精确能力检查。

## OD-N2-4 — Extent 可行性门(t ≥ 10·u·M)是否进入采用路径,及 §5.7 规则 3 措辞协调

- **问题 ID**:OD-N2-4
- **问题描述**:R2 表明,违反 t ≥ 10·u·M 的 (Extent, Profile) 组合会被**成功采纳**,随后在声明范围之内、且完全合法的内容上触发发布期 typed rejection(N2-M-203:±500 Extent 配 p*=28 → 最大可发布幅值 9.0×10^-13;N2-R-504 同型)。现有采用规则(§5.7/所有权契约 §7)未规定任何 Extent 可行性检查。同时 §5.7 规则 3 "declared extent first" 与 §8.3 "M 不进推导"的叙事张力(R1 §7 条件 2)需要一次措辞裁决。
- **影响范围**:profile-adoption 包(`AdoptDefinition` 前置条件清单)、§5.7 规则 3 与 §20.3 规则 1 的"declared, valid Extent"定义、 provenance 快照内容。
- **现有证据**:本研究 §4.2(R2/R3,含 B3 从属定理:一项检查覆盖两个界)、§7 反例 1/2。
- **语义边界(FIX1 §5 增补,与候选方案一起读)**:
  - **A. 数值覆盖能力保证**:`t ≥ 10·u·M` 作为 Profile Adoption 的额外可行性检查,保证声明的**整个 Extent 矩形范围**具备相应数值表示能力(范围内任何合法坐标可发布)。
  - **B. 几何内容合法域(否定)**:Extent **不是**几何内容的合法范围——现行契约明确允许几何对象位于 Extent 之外(§8.3 "never as a bound on content";R1 §7 option L 维持拒绝),几何内容的发布始终由独立的 B3/B4′ 逐坐标约束。
  - **A 不意味着 B**:采纳候选 A(fail-closed 采用检查)只建立"采纳成功 ⇒ 声明范围内坐标可发布",**不**引入"内容必须位于 Extent 内"的任何限制;范围外内容照旧按 B3/B4′ 独立判定。
  - 约束:任何选择都不得把 Extent 转变为几何内容的硬边界;本研究不得借文档引入与现行契约冲突的限制。**本段记录 FIX1 研究阶段的状态;2026-12-01 产品裁决已在下方关闭 OD-N2-4。**
- **候选方案**:
  - **A. fail-closed 采用检查**:采纳时精确比较 u·M ≤ Q(等号接受),违反即 typed rejection。优点:采纳即自洽,R3 证明一并覆盖 B3;缺点:给"Extent"增加一条与 Profile 相关的判定(须措辞为"Profile 能力对派生来源快照的检查",不得重新解释为几何合法域/存在边界——§7 option L 维持拒绝)。
  - **B. 顾问性诊断**:采纳时警告不阻止。优点:不增加拒绝路径;缺点:作者可在警告下制造必然发布失败的 Map。
  - **C. 无检查(现状)**:由发布期 fail-closed 兜底。优点:零新规则;缺点:采纳成功≠可用,"先采纳后作画画不进去"死局(N2-M-203 形态)。
- **各方案优缺点**见上;**本研究倾向(仅研究意见):A**,理由:单事务内一项精确整数比较、无浮点、R3 保证无第二检查;与既有 fail-closed 风格一致。
- **产品裁决(2026-12-01):CLOSED — A。** Adoption 时以精确整数/有理数运算检查 `t ≥ 10·u·M`,等号接受;不满足则返回明确的 typed rejection,不创建/绑定新定义。此检查验证声明 Extent 的整个矩形范围具有数值覆盖能力,不限制几何对象必须位于 Extent 内。L0 下 Extent 只作为 Adoption 前置条件及 provenance 快照,不参与 `p*` 推导。
- **是否阻塞**:阻塞 profile-adoption 包设计;不阻塞本报告复审。

## OD-N3-1 — 舍入模式组与组内 tie-break

- **问题 ID**:OD-N3-1
- **问题描述**:N3(numeric representation & rounding)开放项中,舍入模式的选择空间在 r9 §8.3 已收为两组(nearest={ToEven, AwayFromZero},directed={ToZero, ToPositiveInfinity, ToNegativeInfinity},同组共享 p*);本研究补充了组间关系的完整特征化律。
- **影响范围**:`RoundingMode` 字段取值(§2 项 11)、`e_q` 界、`p*`(经 R5 律)、存储小数位数。
- **现有证据**:R5-F1 分段定律(§5.1,FIX1 修正):**Q ≥ 1 → 两模式 p* 恒为 0(与首数字无关)**;0 < Q < 1 → directed p* = nearest p* + [首位有效数字 ≥ 5](6930 载体分段全扫描 + Python 复扫,0 违反;旧 990 例命题只在 Q < 1 段有效,在 Q ≥ 1 上被 CV-10/Q=5 反例否证);B1 ⇔ Q=5·10^-j(j ≥ 1;N2-B-403/404 剃刀);同 t 下 nearest 的 e_q 恒 ≤ directed(相差 0 档时减半、1 档时为 1/5)。
- **候选方案**:**nearest 组(本研究倾向,仅研究意见)**——p* 永不劣于 directed、误差更小、无补偿劣势;directed 组——无本研究发现的任何优势(其唯一语义差异:截断方向确定,但 e_q 界 q 已由契约记账,方向不影响任何下游量)。组内 tie-break:ToEven(标称无偏)vs AwayFromZero——**在本模型的每个决策路径中数值完全同值**(共享 p*、e_q 同),只剩惯例与上游默认;契约同时规定 B1 处两模式都允许(e_q = Q 精确,零边际)。
- **各方案优缺点**见上。
- **产品裁决(2026-12-01):CLOSED — nearest / ToEven。** 采用最近值舍入,平局取偶数(`MidpointRounding.ToEven`)。
- **是否阻塞**:阻塞 N3 sign-off;不阻塞其他 OD。

- **产品裁决(2026-12-01):CLOSED — 采纳 nearest 组 + `MidpointRounding.ToEven`。** R5-F1 证明 nearest 的 `p*` 不劣于 directed,且最大量化误差界更小;ToEven 与 AwayFromZero 在本模型中数值结果相同,选择 ToEven 是因为其 tie 处理对称、无方向性偏置,并与 .NET 原生枚举一致。

## OD-N3-2 — 每等级候选数值表(N2/N3 sign-off 的形态)

- **问题 ID**:OD-N3-2
- **问题描述**:N2 的最终交付形态是一张"等级→(s, t, Q, p*, rounding, representation)"表(或 L0 下的"作者输入→Profile"规则)。本研究 §9.3 给出示例形态与全部推导,但**所有数值均为演示**,非提案定稿——契约 §8.7:"N2/N3 are submitted for product-owner sign-off only with this evidence attached"。
- **影响范围**:N2/N3 sign-off;WP-40-B1 解冻门;profile-adoption 包的测试 fixture 形态。
- **现有证据**:§9.3 表(fixtures N2-G-101…106 直接汇总);ME-05-04 §11 gate 1。
- **候选方案**:按 OD-N2-1 的模型选择,从 §9.3 表出发由产品在四档上确认/修改 (s,t);representation 维持 `decimal-fixed/<p*>`(契约 §8.1 唯一 V1 词表,无第二候选)。
- **各方案优缺点**:表形态与 L1 天然匹配;L0 则退化为无表。
- **裁决状态**:不再要求四档数值表或 World 档;按本文件 Product decision register 的 L0 作者输入规则执行。
- **是否阻塞**:阻塞 N2/N3 关闭与 WP-40-B1 解冻;不阻塞本报告复审。

- **产品决策形态(2026-12-01):**L0 不存在“每等级数值表”,不设置 World 档或隐式默认值。作者输入 `s`;系统精确推导 `t=s/2`, `Q=t/10=s/20`,采用 nearest/ToEven 推导 `p*`,并固定表示 token `decimal-fixed/<p*>`。M1 不冻结所谓 World profile;Map 在 Profile Adoption 前仍可创建,但需要 Profile 的坐标发布继续 fail-closed。`s/2` 必须精确可表示为 System.Decimal,且 `t` 规范化后 scale ≤ 27;任何不满足项均拒绝 Adoption,不做舍入或自动修正。

- **要求的独立 Fixture 矩阵(SIGNOFF-EVIDENCE-01:已全部落地并由 C#/Python 双实现验证,详见 `WP-DESIGN-EXTENT-N2-N3-SIGNOFF-01-REPORT.md`):**
  - 正常推导: `(s,t,Q,p*) = (100,50,5,0)`, `(10,5,0.5,0)`, `(1,0.5,0.05,1)`, `(0.1,0.05,0.005,2)`, `(0.01,0.005,0.0005,3)`, `(2×10^-27,10^-27,10^-28,28)` — → SIGN-001…006,各例配套合法 Extent 并验证 OD-N2-4 等号/裕度行为。
  - 精确半值不可表示: `s=10^-28` → `s/2=5×10^-29` 超出 System.Decimal scale,必须拒绝 — → SIGN-NEG-003;系数溢出形态 `s=decimal.MaxValue` → SIGN-NEG-004。
  - `t` 可表示但 Gate Q1 不合法: `s=10^-27` → `t=5×10^-28`,但 `Q=5×10^-29` 规范化 scale=29,必须拒绝;`s=3×10^-27` → `t=1.5×10^-27` 同样必须拒绝 — → SIGN-NEG-005/006(两侧相邻边界另见 SIGN-BND-001…003:`2e-28` 载体一步之下、`2.1e-27` 幅值剃刀、`2e-26` 上侧接受)。
  - 最小合法边界: `s=2×10^-27` → `t=10^-27`,`Q=10^-28`,Gate Q1 接受且 nearest `p*=28` — → SIGN-006。
  - expected 值独立手算、未从工具输出回填(fixture 内 `hand_derivation` 逐条记录精确整数推导链);`s≤0`(SIGN-NEG-001/002)、malformed/nonfinite/missing(SIGN-NEG-007)、Extent 不可行性与等号接受(SIGN-EXT-001…008)均已覆盖。
  - 双实现验证结果(当前,SIGNOFF-EVIDENCE-01-FIX2):C# **46/46** PASS;Python 独立重导 **0 分歧**(46 组交叉比对 0 问题);token 词法严格 ASCII 经 51 探针向量双实现一致;负向自检 **23** 个真实变异全部检出、控制变异保持全绿、官方语料 SHA-256 逐字节未变。(历史:SIGNOFF-EVIDENCE-01 时 29/29 + 10 mutation;FIX1 后 41/41 + 13 mutation。)

## OD-N3-3 — 合法 t 下界 10^-27 的载体语义确认

- **问题 ID**:OD-N3-3
- **问题描述**:R7 给出合法 t 值域完整特征化:{sT ≤ 27} ∪ {sT=28 ∧ 10|nT};最小可实现 t = 10^-27(p*=28)。载体剃刀(N2-P-601/602/603):9.9×10^-27 被拒而 10^-27 被收——下界是尺度/载体约束而非幅值阈值。这比契约 NUM-1 的两个孤立反例更完整,建议在 profile-adoption 包验证器规则中如实表述。
- **影响范围**:profile-adoption 验证器规则文本、可能的作者报错文案("再小的 t 不可实现,下界 10^-27 → p*=28")。
- **现有证据**:本研究 §5.3(R7);fixtures N2-P-601/602/603/608;CV-07/08。
- **候选方案**:按 R7 原样规则化(唯一数学一致方案;"候选"仅在表述层:规则文字 vs 算法注释)。
- **各方案优缺点**:数学上无第二选择;表述层倾向显式规则文字(fail-closed 惯例)。
- **产品裁决(2026-12-01):CLOSED — 采纳 R7 的精确载体值域。** 具体规则见本节下方裁决记录。
- **是否阻塞**:不阻塞;随 profile-adoption 包落地。

- **产品裁决(2026-12-01):CLOSED — 采纳 R7 完整值域。** 对 `t` 先按十进制系数/尺度规范化,必须为正值且规范化 scale ≤ 27(与 R7 集合等价);不得只用 `t ≥ 10^-27` 作为判断,因为最小值以上仍存在因 `Q=t/10` 超出 Gate Q1 而不合法的间隙。最小可实现 `t` 为 `10^-27`;不合法输入返回独立 typed rejection。

## OD-N3-4 — macOS 平台证据缺口

- **问题 ID**:OD-N3-4
- **问题描述**:契约 §8.7 门要求 Windows 与 macOS × Debug/Release 全矩阵;本研究执行环境为 Windows 10.0.26300 x64(.NET 11.0.100),macOS 不可达。研究工具为自包含 console(零第三方依赖),跨平台运行成本≈0,但**证据尚不存在**。
- **影响范围**:采纳前平台验证轮;不影响本报告数学结论(精确整数算术平台无关,契约 §18.2 平台范围声明同此逻辑)。
- **现有证据**:`fixtures/VERIFICATION-REPORT.md`(Windows 环境);tools/README。
- **候选方案**:下一 macOS 验证轮执行同一命令并归档输出;或与既有 macOS CI 惯例(临时 CI PR)合并执行。
- **各方案优缺点**:独立归档更可审查;CI 合并更省一轮。
- **执行方式已选定**:使用 GitHub Actions macOS runner;尚待实际运行并归档证据。
- **是否阻塞**:阻塞 N2/N3 采纳前的 §8.7 门;不阻塞本报告复审。

- **执行载体裁决(2026-12-01):**采用 GitHub Actions macOS runner,运行与 Windows 相同的 .NET 11 研究工具、Python 交叉验证及负向自检。
- **证据验收(2026-12-01):CLOSED —** run `46560136541` 的 Windows/macOS × Debug/Release 四格工件均已实际下载并检查,各格研究 71/71、产品 46/46、Python/C# 交叉比对 0 问题、23 个真实 mutation 全检出,Debug/Release 构建零警告零错误。工件 ID 及 SHA 区分见顶部 `SIGNOFF-EVIDENCE-01-FIX3` 修订记录。

---

**汇总**:本研究结束时,N2/N3 的**数学空间已完全界定**(p* 唯一可计算、可行域封闭、舍入律完备、t 值域完整),剩余全部是**正式契约同步**这一独立后续工作;产品决策与平台证据均已关闭。没有任何数值、模型或措辞被本研究单方面采纳。
