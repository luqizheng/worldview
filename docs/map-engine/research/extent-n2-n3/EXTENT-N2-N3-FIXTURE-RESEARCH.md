# EXTENT-N2-N3 Fixture Research — 研究总报告

- Work package: `WP-DESIGN-EXTENT-N2-N3-FIXTURE-RESEARCH`(plan.md §10 #10,已按 R1 复审 §7 条件 4 更新为 In Progress)
- 修订:`WP-DESIGN-EXTENT-N2-N3-FIX1`(2026-11-30,分支 `research/extent-n2-n3-fix1`)——按第一轮独立复审结论修复三项:① R5 舍入律修正为分段命题(§5.1);② B3 探针/M_max 表验证失败现在使 fixture 与进程退出状态失败(工具与 Python 双侧);③ OD-N2-4 的 Extent 语义澄清为"数值覆盖能力保证",非几何内容合法域(§4.2/OD-N2-4)。详见 `WP-DESIGN-EXTENT-N2-N3-FIX1-REPORT.md`。
- 状态:**READY FOR INDEPENDENT REVIEW**
- 研究性质:**只研究,不采纳**(工作包 §6)。本报告全部数值为推导演示与 fixture 证据,没有任何数值进入生产算法、生产配置、数据库 Schema 或契约规范条款。
- 日期:2026-11-30

---

## 1. 研究目标和边界

### 1.1 目标

1. 建立可复现的 N2/N3 Fixture 研究证据(独立可执行工具 + 双实现交叉验证)。
2. 解释 Extent 在 Profile 推导中的实际作用——尤其是 Extent 幅值是否、在哪里进入推导(R1 复审 §7 条件 2)。
3. 研究 `p*`、舍入模式、精度边界的行为与性质(N3)。
4. 研究任意合法 Extent 如何归入"尺度等级"、该归入是否存在契约定义(N2)。
5. 识别现有契约未充分定义的数学规则、边界条件与表达不一致,登记为 Open Decision,不替产品作决定。

### 1.2 边界(非目标)

不修改生产 Profile 推导算法、不采纳任何 `s`/`t`/`Q`/`p` 数值、不改 Schema、不改 Spatial Reference 语义、不实现 Profile Adoption、不解冻 WP-40-B1、不把候选模型写成规范。对现有契约的修订建议一律以 Open Decision 形式登记(`EXTENT-N2-N3-OPEN-DECISIONS.md`)。

## 2. 基线与依赖

### 2.1 Git 基线

| 项 | 值 |
|---|---|
| 仓库 | `luqizheng/worldview` |
| 基线分支 | `design/extent-scene-contracts` @ `d969854`(R1 复审目标 HEAD,与远端一致) |
| P1-1 修复分支 | `fix/extent-empty-map-readoption` @ `7058005`(修复)+ `5722443`(关闭交付报告);P1-1 独立复审已关闭(任务书确认) |
| 研究基线 HEAD | `5722443`(上述两支线汇合点,即本研究的基线提交) |
| 研究分支 | `research/extent-n2-n3-fixtures`(自 `5722443` 建立,未合并任何 PR) |
| 分支提交 | `4df3a83` plan.md §10 #10 → In Progress;`5efc113` fixtures + tools;`0ce3700` 报告 + OD + 交付报告(第一轮复审基线) |
| FIX1 修复分支 | `research/extent-n2-n3-fix1`(自远端 `research/extent-n2-n3-fixtures` HEAD `0ce37003044f1eef842e901b8792d2b961878342` 建立,独立分支,未合并任何 PR;详见 `WP-DESIGN-EXTENT-N2-N3-FIX1-REPORT.md`) |
| master | 未改动(`be78741`);工作区既有未跟踪文件(`.workbuddy/`、两个 stderr 日志、`DESIGN-EXTENT-DECISIONS-01-DELIVERY.md`)原样保留 |

### 2.2 阅读与依据(工作包 §3.1 全部完成)

优先 `plan.md`(603 行全文),随后:`DESIGN-EXTENT-contract-v0.1.md`(**r9**,git blob `20dda76`,SHA-256 `14c822e0…7015`)、`WP-DESIGN-EXTENT-DECISIONS-01-R1-REVIEW.md`(blob `SHA-256 7119ed97…8080`,N2/N3 "ALLOWED WITH CONDITIONS" 四条件 §7)、`map-spatial-reference-ownership-contract-v1.md`(blob `0360a10`,2026-11-30 修订版 §7 绑定生命周期)、`WP-DESIGN-EXTENT-R1-EMPTY-MAP-READOPTION-CLOSURE-DELIVERY.md`(SHA-256 `d8f30341…a6db`)。

上游模型源(任务书 §3.1 之外补充,派生语义的出处):ME-05-04 V0.1 §5.1/§5.3/§8/§11、P2-09-25 V0.1 §5/§7、ME-01-04 V0.1 §3(工作范围四分法)、所有权契约 §2 规则 4 / §4.2。

### 2.3 研究基线登记(工作包 §3.3)

| 项 | 基线事实 |
|---|---|
| EXTENT 契约版本 | r9(2026-11-30):P1-1 空图采用/重采用闭环;**无任何数值被采纳;算法与 fixture 零变化(§21)** |
| 已登记的 N2/N3 状态 | N2(Numeric values `Q`/`t`/`s`)**OPEN**;N3(Rounding mode & representation)**OPEN**(§9);N1/N4/N5/N6 已关闭(§20) |
| R1 §7 对 Fixture Research 的限制 | ① 只产出证据,不采纳进生产;② 任务书须写明 Extent 实际作用(r8/r9 模型下 p* 仅由 Q 与舍入模式决定,Extent 幅值不进任何 Profile 字段;须给出各等级 s、t 与 t–s 关系、舍入模式、任意合法 Extent 如何归入等级);③ P1-1 关闭是 profile-adoption 设计的前置(已满足);④ WP-40-B1 维持冻结 + plan.md #10 → In Progress(已执行,`4df3a83`) |
| §16.5 已有 t–s 关系记录 | "Relation between `t` and `s` — a per-fixture product decision — Owner: Fixture design";**未登记 Extent→等级映射**(R1 已点名) |
| 生产代码现状 | `CoordinatePrecisionProfileRecord` 字段已存在但"验证只查存在性/单位/正数,无数值关系"且"record 不存小数位数"(契约 §2 项 11);`FirstSliceGeometryInsertionGate` 因无 Profile 持续 fail-closed;生产代码不含任何候选数值(研究须且已经不混淆二者) |

## 3. 现有契约模型(本研究的被检对象)

r9 §8 固定的数值模型,是 N2/N3 的全部数学基础:

```
输入:t(存储 decimal,nT, sT)、s(最小有意义要素尺寸)、M(Extent 幅值,仅用于 fixture 尺寸)
Step 1  Q = t/10(精确有理数 (nT, sT+1) 规范化)→ Gate Q1:sQ ≤ 28 ∧ |nQ| ≤ 2^96−1
Step 2  p* = min{p ≥ 0 : c·10^p ≥ 10^sQ},c = 2nQ(nearest)| nQ(directed)→ Gate Q2:p* ≤ 28
Step 3  B3(Decimal 可表示性,k = |x|·10^p ≤ 2^96−1);B4′(逐坐标 u·|x| ≤ Q,精确整数比较)
Step 4  在 fixture 语料上双平台验证
```

关键既有结论(本报告直接沿用并经工具复现):B1/B2 边界(§8.3)、`p* ≤ 28` 定理(§17.2.2)、B4′ 比较算法与不物化 `Q·2^53`(§17.2.3)、位长界 191/284/283/243(§18.2)、`Math.Log10` 禁令(§11 不变量 11)。

**"尺度等级"的契约现状**:契约中不存在"尺度等级"形式实体。最接近的是 §8.6 的四个 fixture 类别 F-WORLD / F-REGION / F-LOCALITY / F-SITE("aligned with ME-01-04 working scopes"),而 ME-01-04 §3 明文:"World, Region, Locality and Site are **not four map types** … They are **working scopes** used to navigate, author, validate and present the same world";所有权契约 §2 规则 4 同向。即:**Extent→等级映射在现有契约中不存在、未被登记**(R1 §7 条件 2 点名),本研究必须把它的候选形态、数学性质与产品含义摆上桌面,而不是发明一个。

## 4. N2 研究结论

### 4.1 R1-A(独立性定理)— Extent 幅值不进入任何 Profile 字段

**命题。** r9 模型下,Profile 的全部数值字段(`Q`、`p*`、`e_q`、representation token `decimal-fixed/<p*>`)由且仅由 `(t, 舍入模式组)` 决定;Extent 幅值 `M` 不出现在 §8.3 步骤 1–2 的任何表达式。

**证明。** Step 1 `Q = t/10` 是 t 的一元函数;Step 2 `p* = min{p ≥ 0 : c(Q)·10^p ≥ 10^sQ}` 是 `(Q, mode)` 的函数。两步复合是 `(t, mode)` 的函数,与 `M` 无关。∎(工具层面:推导函数签名根本不接受 Extent 输入——`tools/extent-n2-n3-research` 的 `RunDerivation` 以 Extent 为可选可行性输入,见 4.2。)

**Fixture 证据。**
- N2-G-104(s=1,t=0.1,Extent ±3000)与 N2-G-106(s=0.1,t=0.1,Extent ±25):s 与 Extent 同时不同,Q/p* 完全相同(0.01, 2/2)→ p* 与 s、M 均无关。
- N2-P-605/606:t 的载体尺度(100.00 vs 100;0.1/0.10/0.1000000)不影响结果 → 推导是 t **值**的函数。
- N3-M-802:56 点 t 扫描的 p* 序列与任何 Extent 无关地确定。

### 4.2 R2(可行域结果)— Extent 幅值的真实入口是"可行性下界",不是"推导输入"

r9 §8.3 说 M "仅用于给 Extent 定尺寸并在 fixture 中演练 B3/B4′,从不当内容的界"。本研究把这句话落成可计算的形式:

**命题 R2。** 设 M 为 Extent 四边值的最大绝对值(精确有理数)。一个已采纳 Profile 要能发布 Extent 之内任意合法坐标,当且仅当:

```
B4′ 可行性:u·M ≤ Q  ⇔  t ≥ 10·u·M   (精确整数形式:nM·10^sQ ≤ nQ·2^53·10^sM,等号接受)
B3   可行性:M ≤ M_max(p*) = (2^96−1)·10^−p*
```

违反 B4′ 可行性的 Extent(如 N2-M-203:t=10^-27、p*=28、Extent ±500;N2-R-504:t=10^-9、M=5×10^8)会在**采纳成功之后**、在声明范围**之内**的正常内容上触发发布期 typed rejection——"先采纳、后作画、画不进去"。该可行性检查在现有契约(§5.7 采用规则)**未规定**;本研究将其登记为 Open Decision OD-N2-4(候选:fail-closed 采用检查 / 顾问性提示 / 无),并明示其措辞约束:它是 Profile 能力对**派生来源快照**的检查,不得重新把 Extent 变成几何合法域(§7 option L 维持拒绝)。

**OD-N2-4 的语义边界(FIX1 §5 修订,必须与候选方案一起读):**

- **A. 数值覆盖能力保证(本研究的真实发现):**`t ≥ 10·u·M` 可作为 Profile Adoption 的**额外可行性检查**——保证已采纳 Profile 的数值表示能力覆盖声明的**整个 Extent 矩形范围内的坐标**(该范围内任何合法坐标都可发布,由 R2/R3 支持)。
- **B. 几何内容合法域(明确否定):**Extent **不是**几何内容的合法范围。现行契约明确允许几何对象位于 Extent 之外(§8.3:M "never as a bound on content";§7 option L 维持拒绝存在边界语义);几何内容的发布仍由独立的 B3/B4′ 逐坐标约束,与 Extent 无关。
- **A 不意味着 B:**即便 OD-N2-4 采纳 A(fail-closed 采用检查),那只使"采纳成功 ⇒ 声明范围内的坐标可发布"成立,**不**引入"内容必须在 Extent 内"的任何限制;范围外的内容照旧走 B3/B4′。
- 约束:不得借研究文档把 Extent 转变为几何内容的硬边界;不得引入与现行契约冲突的限制;**OD-N2-4 保持 Open**,A/B/C 的裁决权在产品负责人。

**命题 R3(B3 从属定理)。** 若 B4′ 可行性成立(t ≥ 10·u·M),则 B3 对 Extent 量级坐标自动成立:由 p* 定义,2Q·10^(p*−1) < 1 → 10^(p*−1) < 1/(2Q) ≤ 2^52/M → M·10^p* < 2^52·10 = 4.5036×10^16 ≪ 2^96−1 = 7.9228×10^28(裕度 ≈ 1.76×10^12;directed 模式同理界为 2^53·10)。∎
**推论:**B4′ 可行性是 Extent 幅值与 Profile 之间**唯一**有效耦合;凡是 B3 在 Extent 量级上失败,必然 B4′ 下界已被违反(fixture 一致:N2-M-203 两标志同时为 false)。因此,若 OD-N2-4 采纳"fail-closed 采用检查",一项检查(t ≥ 10·u·M)即可同时覆盖两个界。

### 4.3 R4(Extent→尺度等级映射分析)

**现状结论:映射不存在。** 契约与上游(ME-05-04 §5.1 "derive the profile from declared world extent and smallest supported feature size";§5.7 规则 3 "declared extent first")给了"Extent 参与派生"的**叙事**,但没有任何"任意合法 Extent 如何归入等级"的规则。R1 §7 条件 2 明确要求本研究补齐这一点,"否则采用操作无法从 Extent 得出 Profile"。

候选模型(全部保持候选,不选定;详见 §9 比较表与 OPEN-DECISIONS OD-N2-1/OD-N2-2):

| 模型 | 内容 | 数学性质 | 主要问题 |
|---|---|---|---|
| **L0 无等级** | 作者直接选 (s,t);等级概念不形式化 | 总、单调无关、零新增规则 | 与 ME-05-04/§5.7 的"由 Extent 派生"叙事相左,须改写措辞(见 4.5) |
| **L1 作者声明等级** | 等级是作者输入标签;等级→(s,t) 查研究数值表;Extent 不参与分类 | 总(无不可分类输入);无阈值可发明;无剃刀 | "任意 Extent 归入等级"被消解为"作者说了算";需要等级→参数表(即 N2 sign-off 的形态) |
| **L2 幅值分带** | level = f(M_metric),半开区间分带 | 半开带可做到全盖、无空档/无重叠、单调;边界处是任意剃刀(N2-L-905:10^6 两侧翻转) | 度量选择改变结果(N2-R-505:同一 Extent,maxDim→World 而 minDim→Site);带宽无任何契约依据;形式化与 ME-01-04"工作范围≠地图类型"相抵触 |
| **L3 由 s 反推** | 作者声明 s;等级=f(s) 仅作展示 | 同 L2 的剃刀性质 | 与 L2 对称;s 本来就是 profile 输入,等级成为冗余标签 |

**Fixture 证据:**N2-L-901…904(四示例 Extent 落带)、N2-L-905(5 个阈值两侧夹逼:10^6/999999.9999999998、10^4、10^2/99.99——半开带全盖无空档,但每个边界是任意剃刀)、N2-L-906(同一 1E4 Extent 按带是 Region,而契约层面这一分类**没有任何依据**,记录在案)、N2-R-505(度量分歧)。

### 4.4 非正方形与极端比例 Extent

- 单一绝对量子(NUM-6 幅值不变性)服务两轴:比例 1E12 的 Extent(N2-R-502:X 宽 1E9、Y 宽 1E-3)在 t=s=10^-4 下 p*=5,细轴 e_q = 5×10^-6 = s/20 可用,粗轴 B3/B4′ 全过——**可行**;s 再收紧 10 倍(N2-R-503,p*=6)可行裕度只剩 1.8×;s=10^-9(N2-R-504)则 B4′ 失败(最大可发布幅值 9.0×10^5 ≪ 5×10^8)而 B3 仍过——**与 R3 推论一致**。
- 结构性限制:decimal-fixed 档案对极端比例 Extent 无法在两轴同时给出均匀相对精度;可服务窗口为 t ∈ [10·u·M, s-策略上界],其非空性依赖 (M, s) 组合。这是模型的已知性质,登记为 OD-N2-4 的附注,不阻塞。
- 非正方形本身不引入任何新规则:推导只见 t(4.1),宽度只进 M 的取值(取四边最大绝对值;若按"最大维度"取,数值不同但定理相同)。

### 4.5 契约表达与数学模型的一致性问题(工作包 N2 必答)

**存在,且已被 R1 点名;本研究将其落实为可裁决的 OD。**
- ME-05-04 §5.1 / §5.7 规则 3:"profile 由声明 Extent 派生 / 派生输入顺序:Extent 先、s 次、Q ≤ t/10"。
- §8.3 数学:Extent 幅值不进入步骤 1–2;`M` "never as a bound on content"。
- 两者的**真实关系**(本研究结论):Extent 在派生中的实际作用 = ① 采用前的**声明前置与派生来源快照**(provenance,§20.3 规则 3)——这是"先声明 Extent"叙事的真实内容;② **可行性输入**(R2,现为研究提案);③ 四个边值自身的 B3 合法性;**而非** `p*` 的决定项。若产品选择 L0/L1,"Extent 先"应措辞修正为"Extent 先**声明**(作为采纳前置与快照)"而非"Extent 先**参与计算**";若选择 L2,L2 才真正给"Extent→等级→s→t"一个计算入口,但那是一个新机制(OD-N2-1/2)。

## 5. N3 研究结论

### 5.1 R5-F1(舍入模式特征化律,FIX1 分段修正版)

> **FIX1 修订说明。**第一轮独立复审发现旧命题"directed p* = nearest p* + [首位有效数字 ≥ 5]"在 Q ≥ 1 上为假(反例 A:t = decimal.MaxValue → Q 首位数字 7,两模式 p* 均为 0;反例 B:t = 50 → Q = 5,首位数字 5,两模式 p* 均为 0)。旧命题由一个只覆盖 0 < Q < 1 的扫描(990 例,Q = d·10^-3 ∈ [0.01, 0.999))过度推广而来。以下为修正后的**分段命题**、完整证明与全值域证据。旧命题第二、三行规律**不得**推广到 Q ≥ 1。

**命题(R5-F1)。**设 Q = t/10 精确有理数规范化后的首位有效数字为 d(1…9),则:

| Q 范围 | nearest 与 directed 的关系 |
|---|---|
| Q ≥ 1 | 两者恒为 0(与 d 无关) |
| 0 < Q < 1,d ≥ 5 | directed p* = nearest p* + 1 |
| 0 < Q < 1,d ≤ 4 | directed p* = nearest p* |

且 B1(2Q·10^k = 1 精确成立)当且仅当 Q = 5·10^−j(**j ≥ 1**,即 Q ∈ {0.5, 0.05, 0.005, …};Q = 5·10^0 = 5 属于 Q ≥ 1 段,B1 恒假)。

**计算规则(前提)。**Q = t/10 为精确有理数 (nT, sT+1) 规范化,记 (nQ, sQ),nQ ≥ 1;sT ≤ 28、|nT| ≤ 2^96−1,且 Gate Q1 要求 sQ ≤ 28、|nQ| ≤ 2^96−1(§8.3 步骤 1)。两模式:

```
p*_nearest = min{ p ∈ Z≥0 : 2·nQ·10^p ≥ 10^sQ }
p*_directed = min{ p ∈ Z≥0 :   nQ·10^p ≥ 10^sQ }
```

**引理 1(存在性)。**Gate Q1 下两集合非空且 p* ≤ 28(§17.2.2 定理,Q ≥ 10^-28 ⇒ p=28 处 2Q·10^28 ≥ 2 ≥ 1 与 Q·10^28 ≥ 1)。∎

**证明(Q ≥ 1 段)。**Q ≥ 1 ⇔ nQ ≥ 10^sQ。directed 在 p = 0 即满足 nQ ≥ 10^sQ → p*_d = 0(p ≥ 0 下确界);nearest:2nQ ≥ 2·10^sQ > 10^sQ → p*_n = 0。两段均为最小允许 p,与 d 无关(反例 A 中 d = 7、反例 B 中 d = 5,结论不变)。∎

**证明(0 < Q < 1 段)。**Q < 1 ⇔ nQ < 10^sQ,故 p*_d ≥ 1。设 k = nQ 的十进制位数(nQ ∈ [10^(k−1), 10^k)),尾数 m = nQ·10^−(k−1) ∈ [1, 10),d = ⌊m⌋,j = sQ − k + 1 ≥ 1(由 nQ < 10^sQ ⇔ sQ ≥ k)。此时 Q = m·10^−j,且两边同除 10^(k−1) 后:

```
directed :   m·10^p ≥ 10^j      nearest : 2m·10^p ≥ 10^j
```

- directed:p = j 时 m·10^j ≥ 10^j ✓(m ≥ 1);p = j−1 时需 m ≥ 10,假(m < 10)→ **p*_d = j**。
- nearest:p = j−1 时 2m ≥ 10 ⇔ m ≥ 5 ⇔ d ≥ 5(m ∈ [1,10) 时 ⌊m⌋ ≥ 5 ⇔ m ≥ 5);成立则 p = j−2 需 2m ≥ 100,假(2m < 20),且 j = 1 时 p = −1 低于下确界 → **p*_n = j−1**;不成立(d ≤ 4)则 p = j−1 假、p = j 真(2m ≥ 2 ≥ 1)→ **p*_n = j**。

综上:0 < Q < 1 时 p*_d − p*_n = [d ≥ 5]。∎

**B1 特征化。**Q ≥ 1 段:p = 0 处 lhs = 2nQ ≥ 2·10^sQ > 10^sQ,严格,B1 恒假。0 < Q < 1 且 d ≥ 5:取胜 p = j−1,等式 2m·10^(j−1) = 10^j ⇔ m = 5(恰)⇔ nQ = 5·10^(k−1) ⇔ Q = 5·10^−j,j ≥ 1。0 < Q < 1 且 d ≤ 4:取胜 p = j 处 lhs = 2m·10^j ≥ 2·10^j > 10^j,严格。故 **B1 ⇔ Q = 5·10^−j(j ≥ 1)**。∎

**前提、合法输入域与边界条件。**① t 为合法正 System.Decimal(0 ≤ sT ≤ 28,1 ≤ |nT| ≤ 2^96−1);② Q 须经 Gate Q1(sQ ≤ 28 且 |nQ| ≤ 2^96−1),否则推导整体被拒,本命题不适用;③ p 有下确界 0——Q ≥ 1 段两模式同时触底,这正是旧命题失效的机制;④ p* ≤ 28 定理保证循环终止;⑤ 合法 t 值域(R7)两端都在证据内:最小 t = 10^-27 → Q = 10^-28(d=1,Q<1 段,p*=28 两模式,CV-08);最大 t = decimal.MaxValue → Q = decimal.MaxValue/10 = (2^96−1,1)(d=7,Q ≥ 1 段,p*=0 两模式,CV-10)。

**Decimal 最大值、精度与溢出边界。**Q 的最大合法值 = decimal.MaxValue/10(Gate Q1 系数恰在上界 2^96−1 通过,CV-10/N3-R-904);系数溢出或尺度超 28 的输入在步骤 1 之前即被拒,不进入本命题。全部决策为精确整数比较,无 System.Decimal、无浮点参与;e_q 文本(5·10^−(p*+1) nearest / 10^−p* directed)是导出误差**界**(有理数),不是存储字段(R10)。

**证据(FIX1 后)。**分段扫描 6930 例(t = d·10^(shift−2),d = 10..999,shift = 0..6 → Q = d·10^(shift−3) ∈ [0.01, 9.99×10^5),恰在 shift=1、d=100 处穿过 Q = 1):5850 例 Q ≥ 1 + 600 例 Q < 1 且 d ≥ 5 + 480 例 Q < 1 且 d ≤ 4,**0 违反**;Python 独立实现全量复扫一致(分段计数逐项相等)。原 990 例扫描(d·10^-2)的适用范围说明:其全部案例落在 0 < Q < 1 段,旧命题在该段与修正律重合,故扫描结论在**其自身值域内**有效,但不可外推。边界 fixture:N3-R-901(Q=1,两 0;directed 侧精确等式)、N3-R-902(Q=5,反例 B 定版)、N3-R-903(Q=7.5,反例 A 族)、N3-R-904(Q = decimal.MaxValue/100 经 (2^96−1,2) 载体,Gate Q1 系数恰在上界)、N3-R-905(d=4,相等)、N3-R-906(d=5,+1)、N3-R-907(Q=0.999,mantissa 9.99,nearest 已触底 0 而 directed=1)、CV-10(最大合法 t 边界,Q = decimal.MaxValue/10);工具对每个双模式推导计算机检分类 `r5_relation`,越出三段的任何组合被标为 `R5_LAW_VIOLATION` 并使 fixture 失败。

**N3 含义(进 OD-N3-1,不选定):**对一切合法 Q,p*_n ≤ p*_d 恒成立(Q ≥ 1 段相等,Q < 1 段相差 0 或 1);e_q 至少小 5 倍(p* 相差 1 时)或 2 倍(相差 0 时);directed 组无补偿优势;nearest 组内部 ToEven/AwayFromZero 在此模型中**完全同值**(共享 p*),选择只剩惯例/上游默认问题。B1 处 e_q = Q 精确成立(零边际,允许但无余量;再小的同尺度 Q 立即跳档,N2-B-403/404 剃刀)。

### 5.2 R6(单调性、顺序无关性、稳定性)

- p* 对 t 单调不增(N3-M-802:56 点 t=10^k 扫描,k=−27…28,序列 28,27,…,1,0,0,…,0;6 锚点全过;nearest 与 directed 各自单调)。解析:Q 增大 ⇔ {p : c·10^p ≥ 10^sQ} 收缩。∎
- 顺序/载体无关(N2-P-605/606):推导是 t 值的纯函数;多次重导逐位一致(N3-S-801,1000 次迭代)。
- **不存在"多个候选结果都符合约束"的非确定性**:同一 (t, mode) 唯一确定 (Q, p*);非唯一性只出现在**参数选择层**(多组 (s,t) 都满足约束——这正是 N2 是产品决策的原因),不在计算层。

### 5.3 R7(合法 t 值域的完整特征化,细化契约 NUM-1)

Gate Q1 对 Q=t/10 的载体检视给出合法 t 的精确值域:

```
合法 t = {t=(nT,sT): nT ≥ 1, |nT| ≤ 2^96−1, 且 [sT ≤ 27 或 (sT = 28 ∧ 10 | nT)]}
最小可实现 t = 10^-27(恰好,p* = 28,双模式;CV-08)
```

载体剃刀(N2-P-601/602/603):t = 9.9×10^-27(比 10^-27 **大**)因 Q=(99,29) 被拒;t = (10,28)=10^-27 因尾数剥离(→(1,28))被收。**合法 t 下界不是幅值阈值,而是载体/尺度约束**——这是 NUM-1 两个孤立反例背后的完整规则,建议随 profile-adoption 包写入验证器规则说明(非本包改动)。
极值端:t = decimal.MaxValue → Q=(2^96−1,1),p*=0(CV-10,Gate Q1 恰在系数上界通过)。合成域:直接输入 Q=10^-29(绕过 Gate Q1)得 p*=29,Gate Q2 防御性拒绝(CV-12,与 §17.2.2 定理一致,不可达性成立)。

### 5.4 精度与误差界

- B4′ 精确比较复现(Q=0.1:900719925474099.2 接受于精确等式、.3 拒绝,CV-13);`Q·2^53` 全程未物化。
- B3 复现:M_max(0)/M_max(6)/M_max(28) 逐字与契约一致(CV-14);k=2^96−1 恰在上界通过;2^96 拒(N2-X-303);最小非零 10^-28 合法、10^-29 非法(CV-15);尺度 28、28 位小数的 Extent 边值精确往返(N2-P-607,且按 §5.1/§16.5 Extent 不要求栅格对齐)。
- **R10(防误改记录):**p*=28 时 nearest 的 e_q = 5×10^-29 超出 System.Decimal 尺度——但 e_q 是导出误差**界**(有理数),不是存储字段;Q=10^-28 可存且 e_q ≤ Q 成立。无需也不得为此"修正"任何规则。
- 可行域窗口(每等级):t ∈ [10·u·M, +∞) 内 p* 从 floor-p*(由 M 决定,如 World M=5×10^6 → floor t≈5.55×10^-9 → p*≤9)向下随 t 增大而减小;结合 R3,B3 不再额外收窄窗口。

## 6. Fixture 分类与覆盖率

语料:`fixtures/derivation-fixtures.json`,**71 个**(FIX1 新增 7 个舍入律边界 fixture N3-R-901…907);执行结果 **71/71 PASS,契约锚定向向量 0 失败**(C# 工具,exit 0);Python 第二实现 89 项比较 + 6930 例分段律全扫,0 分歧。明细见 `fixtures/README.md`(覆盖矩阵)、`fixtures/VERIFICATION-REPORT.md`(逐 fixture 结果)、`fixtures/verification-results.json`(机器可读快照)。

| 工作包要求类别 | category | 数量 | 状态 |
|---|---|---|---|
| 正常输入 | normal-input | 6 | 全过(四等级 × 两种 t–s 关系) |
| 极小输入 | minimal-input | 4 | 全过(含不可行反例) |
| 极大输入 | maximal-input | 3 | 全过(±M_max(0) 边界等式) |
| 临界输入 | threshold-bracket | 5 | 全过(B1/B2 两侧夹逼) |
| 非正方形 | non-square | 1 | 全过 |
| 极端比例 | extreme-ratio | 4 | 全过(含 B4′ 冲突反例) |
| 精度边界 | precision-boundary | 7 | 全过(t 值域载体剃刀) |
| 退化输入 | degenerate | 10 | 全过(全部被正确拒绝) |
| 稳定性 | stability | 1 | 全过(1000 次逐位一致) |
| 单调性 | monotonicity | 2 | 全过(56 点扫描 + 6930 例分段律) |
| 契约锚定(自检) | contract-vector(-synthetic) | 15 | 全过(X1–X6、NUM-1/3/4、Gate Q1/Q2、B4′ 边界、M_max 表;FIX1 后含全结果向量强断言) |
| 舍入律边界(FIX1 新增) | rounding-law-boundary | 7 | 全过(N3-R-901…907:Q=1/Q=5/Q>1/Decimal 上界载体/d=4/d=5/Q=0.999) |
| 等级候选 | level-candidate | 6 | 全过(含"无契约依据"记录) |

可重复执行:主工具 exit 0 全绿、契约向量失败时 exit 2 拒绝继续;Python `-I` 交叉验证 exit 0。研究脚本与生产构建完全隔离(不入解决方案、无工程引用;`tools/README.md`)。

## 7. 反例及失败案例

**数学反例(fixture 定位的研究发现,非工具缺陷):**
1. **N2-M-203(采纳后不可发布的反例):**最小合法 t=10^-27(p*=28)配 ±500 Extent → B4′ 最大可发布幅值 9.0×10^-13、B3 M_max(28)=7.92 < 500,双双失败 → OD-N2-4 的核心证据。
2. **N2-R-504(B4′ 单独失败反例):**M=5×10^8、s=10^-9、t=s → p*=10 可"成功推导",但 B4′ 失败、B3 通过 → 证明 R3 推论:B4′ 是唯一有效幅值耦合。
3. **N2-P-601(载体剃刀反例):**t=9.9×10^-27 大于合法下界却被 Gate Q1 拒绝 → R7。
4. **N2-R-505(度量分歧反例):**同一 Extent 在不同分类度量下等级不同 → OD-N2-2。

**FIX1 修复轮发现(第一轮独立复审结论的复现与闭环):**
5. **R5 命题错误(反例 A/B,命题缺陷非计算缺陷):**旧命题"directed = nearest + [首位数字 ≥ 5]"在 Q ≥ 1 上为假——反例 A:t=decimal.MaxValue → Q 首位数字 7,两模式 p*=0(REPRO-A 复现,exit 0 记录于 FIX1 报告 §5);反例 B:t=50 → Q=5,首位数字 5,两模式 p*=0(REPRO-B)。已修正为分段命题 R5-F1(§5.1)并扩展 fixture(N3-R-901…907 + CV-10 定版)。
6. **B3 验证器假阳性(工具缺陷):**RunB3Probe 的探针/M_max 不一致只写旁路标志(`probe_mismatch`/`m_max_mismatch`),不改 `outcome`,而通用比较器只查 expected 中存在的键——已提交快照中 CV-14/CV-15 实际带着 `probe_mismatch=true` PASS(实证:verification-results.json @0ce3700)。独立复现:故意写错的探针预期与 M_max 表行(REPRO-FP-PROBE/REPRO-FP-MMAX)在旧工具下全部 PASS 且 exit 0;修复后同样输入 exit 1、逐项失败。修复:不一致现在进入失败列表使 fixture 与进程退出状态失败;CV-13/14/15 钉定完整结果向量(m_max_values/probe_results/probe_reasons);负向自检工具化(`tools/negative-selftest.py`)。
7. **分段律扫描的手推计数再被工具否证一次:**新 fixture N3-M-803 首次手推分段计数 590/490,工具实测 600/480,独立重算分段普查确认工具正确——预期与计算分离的校验闭环再次生效(如实记录)。

**开发过程失败与修正(如实记录,证明校验闭环有效):**
- 首轮运行 6 处 FAIL,逐一定位:10 个 fixture 的 `b1_exact_boundary` 预期由"Q=纯十进幂即 B1"的**错误直觉**写入;工具依据契约定义(2Q·10^k=1 精确)拒绝后,重推确认 **B1 ⇔ 尾数恰为 5×10^-j**,修正预期并沉淀为 R5 定律。
- CV-09/CV-12 的 q_text 尾零计数笔误、N2-P-604 的拒绝原因名、N2-P-606 的 Q 值笔误(t=0.1→Q=0.01 非 0.1)、N3-M-802 锚点 1E-1→p*=2(原写 1,被扫描序列否证)——全部按工具/双实现一致结果修正。
- 工具侧缺陷 2 处(sweep 锚点读取位置、合成 Q 的合法性旁路)已修复;修复后 64/64 + Python 0 分歧。
- 教训入库:预期值与计算值**必须**来自不同过程(手推 vs 工具),不一致即发现——本次 10+4 处预期错误全部由此暴露。

## 8. 尚未解决的问题(全部登记 OPEN-DECISIONS,此处仅索引)

| OD | 主题 | 阻塞对象 |
|---|---|---|
| OD-N2-1 | Extent→尺度等级映射是否存在、取哪种模型(L0/L1/L2/L3) | profile-adoption 包设计;"由 Extent 派生"措辞修订 |
| OD-N2-2 | 分类度量选择(maxDim/minDim/area/maxCoord) | 仅当 OD-N2-1 选 L2/L3 |
| OD-N2-3 | t–s 关系(t=s / s/2 / s/10 / 分级表) | N2 数值 sign-off |
| OD-N2-4 | Extent 可行性门(t ≥ 10·u·M)是否进入采用路径 + §5.7 规则 3 措辞协调 | profile-adoption 包;不阻塞本报告复审 |
| OD-N3-1 | 舍入模式组(nearest/directed)与组内 tie-break(ToEven/AwayFromZero) | N3 sign-off |
| OD-N3-2 | 每等级候选数值表(本报告 §9.3 为示例,非提案定稿) | N2/N3 sign-off;WP-40-B1 解冻门 |
| OD-N3-3 | 合法 t 下界 10^-27 的载体语义确认 | profile-adoption 验证器规则 |
| OD-N3-4 | macOS 平台证据(本会话不可达;§8.7 双平台门) | 采纳前的平台验证轮 |

## 9. 候选模型比较

### 9.1 等级模型(§4.3 表的决策视角)

| 维度 | L0 无等级 | L1 作者声明 | L2 幅值分带 | L3 由 s 反推 |
|---|---|---|---|---|
| 数学完整性 | 总(无分类) | 总 | 总(半开带)、无空档/重叠 | 总 |
| 任意 Extent 归入等级 | 不适用(概念不存在) | 作者声明 | 可分类,但度量依赖(R-505) | 可分类,同剃刀 |
| 新增契约机制 | 零 | 等级标签 + 等级→参数表 | 分带 + 度量定义 | 分带(s 轴) |
| 与 ME-01-04"范围≠地图类型" | 相容 | 相容(标签是作者上下文) | **须论证**(形式化即类型化) | 同 L2 |
| 剃刀边界 | 无 | 无 | 每个阈值两侧翻转(L-905) | 同 |
| 对 R1 条件 2 的回答 | "等级不存在;Extent 只作前置+可行性" | "等级是输入,不是推导" | 提供计算入口(新机制) | 提供计算入口 |
| 本研究倾向 | **数学上最经济;与 r9 §8.3 现状一致** | 产品上自然,表即 N2 sign-off 形态 | 无契约依据,证据反对 | 冗余 |

(倾向仅为研究意见;裁决权在产品负责人,见 OD-N2-1。)

### 9.2 t–s 关系候选(OD-N2-3;全部在四等级示例上双模式可行)

| 关系 | Q | e_q(nearest)≤ | 总误差 ≤ 2Q | World(±5×10^6,s=100) | Site(±25,s=0.1) | 备注 |
|---|---|---|---|---|---|---|
| t = s | s/10 | s/20 | s/5 | p*=0(N2-G-101) | p*=2(G-106) | 最宽松;p* 最小;B4′ 窗口最安全 |
| t = s/2 | s/20 | s/40 | s/10 | (插值,未单列 fixture) | — | 折中 |
| t = s/10 | s/100 | s/200 | s/50 | p*=0(G-102) | p*=3(G-105) | 最精细;p* 最大;可行性窗口收窄(R-504 型冲突) |

冲突面:t = c·s 可行 ⇔ c·s ≥ 10·u·M ⇔ s ≥ (10·u·M)/c。四等级示例全部远高于该下界;只有"大 M + 极小 s"(R-504)才会冲突——冲突**不是** p* 推导失败,而是发布期拒绝(4.2/4.4),故必须与 OD-N2-4 一起裁决。

### 9.3 每等级候选数值表(示例形态,即 OD-N3-2 的"表长什么样";数值全部为演示)

| 等级(示例标签) | 示例 Extent(±) | M | 示例 s | t = s/10 时 Q / p*(nearest/directed) | 可行 floor 10·u·M(精确分数) | B3 上界 M_max(p*) |
|---|---|---|---|---|---|---|
| World | 5,000,000 | 5×10^6 | 100 | 10 / 0·0(N2-G-102) | 50000000/9007199254740992 ≈ 5.55×10^-9 | 充裕 |
| Region | 50,000 | 5×10^4 | 10 | 1 / 1·1(N2-G-103) | 500000/9007199254740992 ≈ 5.55×10^-11 | 充裕 |
| Locality | 3,000 | 3×10^3 | 1 | 0.1 / 2·2(N2-G-104) | 30000/9007199254740992 ≈ 3.33×10^-12 | 充裕 |
| Site | 25 | 25 | 0.1 | 0.01 / 3·3(N2-G-105) | 250/9007199254740992 ≈ 2.78×10^-14 | 充裕 |

(该表是 fixture 语料的直接汇总;任何列值被采纳都须经 OD-N2-3/OD-N3-2 的产品 sign-off。)

## 10. 后续建议

1. **独立复审本报告与语料**(复核 §4/§5 全部命题与 fixture 一致性;R1 §7 四条件逐条对账)。
2. 复审通过后,按 OD 顺序裁决:**OD-N2-1**(等级模型)→ **OD-N2-4 + §5.7 规则 3 措辞**(可行性门与叙事协调)→ **OD-N2-3/OD-N3-1**(t–s、舍入)→ **OD-N3-2**(数值表 sign-off)。OD-N2-2 仅在 L2/L3 被选时需要。
3. **OD-N3-4(macOS 证据)**:下一 macOS 验证轮跑同一语料(工具为自包含 console,跨平台成本 ≈ 0)。
4. profile-adoption 包继承:R7 的验证器规则化、OD-N2-4 的检查实现位置(envelope evidence vs gate 事务,§16.5 既有项)、provenance 数值以字符串承载精确十进制文本(R1 P2-4 第 2 点,本研究补充:与 §5.7 规则 3 的派生来源快照一致)。
5. WP-40-B1 维持冻结;本研究不解冻任何门。

## 11. 交付物清单

| 路径 | 内容 |
|---|---|
| `docs/map-engine/research/extent-n2-n3/EXTENT-N2-N3-FIXTURE-RESEARCH.md` | 本报告 |
| `docs/map-engine/research/extent-n2-n3/EXTENT-N2-N3-OPEN-DECISIONS.md` | 8 项 Open Decision |
| `docs/map-engine/research/extent-n2-n3/fixtures/derivation-fixtures.json` | 71-fixture 语料(手推预期 + 推导过程 + 不确定度;FIX1: schema v2) |
| `docs/map-engine/research/extent-n2-n3/fixtures/verification-results.json` | C# 工具执行快照(FIX1: 含结果向量与 r5_relation) |
| `docs/map-engine/research/extent-n2-n3/fixtures/VERIFICATION-REPORT.md` | 人读验证报告 |
| `docs/map-engine/research/extent-n2-n3/fixtures/README.md` | 覆盖矩阵与执行说明 |
| `docs/map-engine/research/extent-n2-n3/tools/extent-n2-n3-research/` | C# 精确推导工具(独立工程,不入解决方案) |
| `docs/map-engine/research/extent-n2-n3/tools/cross-check-python/cross_check.py` | Python 第二独立实现(FIX1: +B3/B4/M_max/分段律/负向模式) |
| `docs/map-engine/research/extent-n2-n3/tools/negative-selftest.py` | B3 验证器负向自检驱动(FIX1 新增) |
| `docs/map-engine/research/extent-n2-n3/tools/README.md` | 工具运行说明与隔离纪律 |
| `docs/map-engine/research/extent-n2-n3/WP-DESIGN-EXTENT-N2-N3-FIX1-REPORT.md` | FIX1 交付报告 |
| `docs/map-engine/WP-DESIGN-EXTENT-N2-N3-FIXTURE-RESEARCH-DELIVERY.md` | 原始交付报告(历史记录,顶部带 FIX1 修订注记) |
