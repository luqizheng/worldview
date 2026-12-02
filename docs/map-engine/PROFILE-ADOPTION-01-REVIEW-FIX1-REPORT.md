# PROFILE-ADOPTION-01 — REVIEW-FIX1 Report（精确 Decimal 解析修复）

- Date: 2026-12-02
- Status: **FIX1 IMPLEMENTATION COMPLETE — READY FOR INDEPENDENT REVIEW**
- Repository: `https://github.com/luqizheng/worldview`
- Branch: `feat/profile-adoption-01` · PR: [#68](https://github.com/luqizheng/worldview/pull/68) (**Draft, unmerged**)
- 修复基线 HEAD: `845833cf7ea1031e134dc78f0475610fae9f21a2`
- FIX1 修复提交（代码+测试）: `86d677ccdcf9aa57ca3f54faf271923789756dd9`
- 最终分支 tip: 本报告（docs-only 提交）；CI 以 PR #68 checks 上对应 exact SHA 的四 job 结果为权威记录
- 审查来源: PROFILE-ADOPTION-01 独立复审发现的 P1（Geometry 原始 token 舍入绕过 B3）与 P2（SQLite Profile Decimal TEXT 读取未保证精确规范）
- 规范基线: DESIGN-EXTENT r12 §8.3/§23、Ownership V1 §7/§§10–12、任务书 `PROFILE-ADOPTION-01-IMPLEMENTATION-TASKBOOK.md` §4.5/§4.7、根 `plan.md` 未改动

---

## 1. 修复前后 SHA 与提交

| 项 | SHA |
|---|---|
| 修复前（PA-06 报告基线） | `845833cf7ea1031e134dc78f0475610fae9f21a2` |
| FIX1 修复提交（`fix(numeric)`） | `86d677ccdcf9aa57ca3f54faf271923789756dd9` |
| 最终 tip（本报告 docs 提交） | 见 PR #68 checks；代码内容与 `86d677c` 完全一致（docs-only） |

单串行提交，无并行分支/worktree；未覆盖其他工作区未提交改动（`.workbuddy/`、`scratch/`、`docs/map-engine/research/` 等未跟踪内容原样保留、未加入提交）。

## 2. 根因与修复

### 2.1 P1 — Geometry 原始 token 经 `decimal.TryParse` 舍入后绕过 B3

**根因（.NET 11 实证）**：`ExactGeometryCoordinates.TryParseNumberToken` 词法检查后用
`decimal.TryParse` 构造 `Decimal`。.NET 的 decimal 解析器在 29 位以上有效数字时
**静默舍入**而非拒绝：

| token | `decimal.TryParse` 实际结果 | 数学精确值 |
|---|---|---|
| `1.00000000000000000000000000001`（29 位小数，scale 29） | `1.0000000000000000000000000000`（= 1，规范化后 scale 0） | 1 + 10^-29（不可表示） |
| `0.0000000000000000000000000000001`（scale 31） | `0` | 10^-31（不可表示） |
| `79228162514264337593543950336`（系数 2^96） | 失败（唯一正确的拒绝） | — |

舍入值 `1`（或 `0`）恰好落在**任意 p\* 的网格**上：旧实现让 B3 针对舍入值而非原始值执行，
`RequireOnGridWithinCoefficient(1, 0)` 通过——正是复审指出的 B3 绕过。

**修复**：`TryParseNumberToken` 的**词法契约逐字保留**（42 字符上限、禁指数/前导零/前导
正号/空白/尾随垃圾/`"1."`），数值构造改走共享精确核心
`ExactDecimalText.TryCreateFromDigitRuns`（BigInteger 精确系数）。不可精确表示的 token
在解析层直接拒绝（fail-closed），绝不产生舍入值。

### 2.2 P2 — SQLite Profile Decimal TEXT 读取未保证精确规范

**根因**：`SqliteCoreDomainDatabase.MapSpatialReference` 对三个 Profile 字段
（`MaximumAbsoluteQuantizationError` / `MinimumAuthoringTolerance` /
`SmallestMeaningfulFeatureSize`）直接使用 `decimal.TryParse(NumberStyles.Float)`：
`NumberStyles.Float` 含 `AllowExponent`（接受 `1E-5`），且对 29 位以上有效数字静默
舍入——损坏字段（如 `0.0500000000000000000000000000001`）会被舍入成
`0.05` 当作有效 Profile Q 使用。

**修复**：三个字段统一改走 `ExactDecimalText.Parse`（共享解析器），任何非规范词法或不可
精确表示的 TEXT 返回 false，走既有统一失败路径
`CoreDomainDataException("Spatial Reference {id} contains an incomplete or invalid
precision profile.")`——fail-closed，绝不静默修正、舍入或截断。

**同时按任务要求消除共享解析器内部的精度依赖**：`ExactDecimalText.Parse` 原实现也是
`decimal.TryParse` + canonical 比对（比对使其"碰巧"不接受舍入值，但底层仍是有损解析器）。
现重写为：严格字符扫描（可选 `-`、ASCII 数字、可选 `.`+数字、全消费）→ 共享精确核心 →
`Format` 往返逐字符比对强制规范拼写。对外行为语义不变（同一非规范集合拒绝），并在
`TryCreateFromDigitRuns` 精确化后新增正确接受能力：恰好可表示的 29 位有效数字 canonical
文本（旧实现经舍入路径会误拒）。

## 3. 精确 token 解析算法

新增 `ExactDecimalText.TryCreateFromDigitRuns(bool negative, ReadOnlySpan<char>
integerDigits, ReadOnlySpan<char> fractionDigits, out decimal result)` —— 本工程**唯一的**
token→Decimal 精确转换核心（Geometry JSON token 与 SQLite canonical TEXT 共用；无第二套
Decimal 算法，Infrastructure 无任何数值运算）：

1. 防御性去整数段前导零（两个生产调用点的词法都无前导零；只影响超长损坏输入）；
2. 去小数段**末尾**十进制零（唯一允许的规范化：scale 减少而数学值不变）；
3. 剪枝：小数段去零后位数 > 28 或整数段位数 > 29（≥10^29 > 2^96−1）直接 false——
   任何长度的损坏输入都不会构造巨型 BigInteger；
4. 全零 token（`0`、`0.000`）单一路径返回规范零（负零规范化为无符号零）；
5. `BigInteger.Parse` 组合数字段得精确系数（stackalloc ≤29+28 字符）；
6. `ExactDecimalText.TryCreateDecimal`（既有）：系数 ≤ 2^96−1 且 scale ∈ 0..28 才构造
   `Decimal`——构造即精确（从 (符号, 系数, scale) 逐位组装，无中间数值类型），
   **"构造值 == 原始 token 数学值"由构造方式保证**，绝不舍入。

Geometry 侧保留 JSON number 词法裁决（前导零、指数、正号、空白、尾随垃圾、长度）；
canonical 判定归 `Format` 往返比对；NaN/Inf/非数值由 envelope 层的 `ValueKind` 检查拒绝
（既有行为）。

### BigInteger coefficient / scale 边界

| 输入 | 判定 |
|---|---|
| 系数 = 2^96−1（`79228162514264337593543950335` = `decimal.MaxValue`） | 精确接受 |
| 系数 = 2^96（`…0336`） | 拒绝 |
| scale = 28（`0.0000000000000000000000000001`、`7.9228162514264337593543950335`、`-0.0000000000000000000000000001`） | 精确接受（M_max(28) 边界） |
| 规范化后 scale = 29/31/32（含 29 位小数的复审原例） | 拒绝（不可精确表示） |
| 29 位有效数字恰好可表示（`1.0000000000000000000000000001`，系数 10^28+1 @ scale 28） | 精确接受（`Format` 往返逐字符相等） |
| 尾随零（`1.2300`→`1.23`；`1.0…0`→`1`；`-0.000`→`0`） | 去零规范化后精确接受 |
| `-0` | 单一零表示，规范化为 `0`（§8.5） |
| 词法违规（指数/前导零/正号/空白/尾随垃圾/`"1."`/空串） | 拒绝（词法层，行为与修复前一致） |

**长度限制不放宽**：42 字符上限逐字保留。核对依据：canonical 表示的最大 token 为
`-79228162514264337593543950335`（30 字符）与 `-7.9228162514264337593543950335`（31 字符）
均 ≤ 42；超出 42 的恰可表示形式（如超长尾随零串）按 V1 未授权词法拒绝，与规范无冲突。

## 4. SQLite Profile TEXT 读取策略

- 三字段统一经 `TryParseProfileDecimalText` → `ExactDecimalText.Parse`：
  空白/null 即 false；严格词法扫描 + BigInteger 精确构造 + `Format` 往返逐字符比对
  （禁 exponent、前导正号/零、尾随小数零、`-0`、空白、垃圾）。
- 失败 → 既有统一数据完整性异常路径（`CoreDomainDataException`），消息不变；
  读取路径无写副作用，损坏字段原样保留（测试证明再读仍失败、行内容未被修正）。
- 恰好可表示的 29 位有效数字 canonical TEXT 精确读取成功（可表示性只由数学值决定）。
- 指纹一致性是第二道完整性防线：篡改单字段会使 `SpatialReferenceRules.Validate` 的
  DefinitionFingerprint 重算比对失败——本修复保证第一道防线（数值读取）本身精确规范。

## 5. 新增回归测试清单

### Domain（+17，`ExactDecimalTextTests` +7、`ExactGeometryCoordinatesTests` +10）

| 测试 | 覆盖 |
|---|---|
| `Parse_AcceptsExactTwentyNineSignificantDigitCanonicalText` | 29 位有效数字恰可表示文本精确接受（系数/scale 断言 + Format 往返） |
| `Parse_RejectsTextBeyondExactDecimalPrecision_InsteadOfRounding`（×5） | scale 29/31、系数 2^96、`"1."`、`"1.2.3"` 拒绝（不因舍入接受） |
| `Parse_RoundTripsExactScaleTwentyEightMaximumMagnitude` | M_max(28) 与 `decimal.MaxValue` 精确往返 |
| `NumberToken_TwentyNineSignificantDigits_ParseExactly_AndB3SeesTheRawValue` | 29 位有效数字 token 精确解析；B3 针对原始值（p\*=0 拒、p\*=28 过） |
| `NumberToken_NotExactlyRepresentable_IsRejectedWithoutRounding`（×5） | scale 29/31/32、系数 2^96、负号超精度 → token 层拒绝 |
| `NumberToken_TrailingZeros_NormalizeExactly` | `1.2300`→1.23、`1.0…0`→1、`-0.000`→0、`0.50…0`→0.5、`-1.2300`→-1.23 |
| `NumberToken_DecimalBoundaryVectors_AcceptExactAndRejectBeyond` | MaxValue/MinValue 精确接受；2^96 拒；scale 28 边界正负两侧 |
| `Envelope_RoundingOntoGridToken_CannotBypassB3` | **复审 P1 原例**：29 位小数 token（旧实现舍入成 1 过 B3）→ envelope 层 fail-closed；超精度小坐标（旧舍入成 0）同理；合法 `1` 对照通过 |
| `Envelope_BeyondSignificanceToken_IsRejectedNotRoundedOntoGrid` | 同一 token 在 p\*=1 剖面下拒绝（旧实现舍入值恰合法且过 B4′） |

### Infrastructure 真实 SQLite（+18，新文件 `SpatialReferenceProfileTextIntegrityTests`）

| 测试 | 覆盖 |
|---|---|
| `AdoptedProfile_TextReadsBackExactly_CanonicalFixedPoint` | 经唯一生产路径（Adoption）写入的合法行：三字段读回与推导值逐字段精确相等；持久化 TEXT 与 `Format` canonical 逐字符一致 |
| `TamperedProfileText_FailsClosed_WithoutSilentRepair`（×15） | 3 列 × {`1E-5`/`1e-1`/`5E+1`、超精度 ×3、`1.2300`、`00.5`、`+1`、前导/尾随空白、`-0`、空串、`garbage`、`1.2.3`} → `CoreDomainDataException`；行内容原样保留、再读仍失败（无静默修正） |
| `RoundedCorruption_CannotBeSilentlyReadAsValidProfile` | **P2 回归核心**：Q 列写入 29 位有效数字损坏 TEXT，旧实现舍入成 `0.05` 当有效 Q；新实现 fail-closed |
| `ExactlyRepresentableTwentyNineSignificantDigitCanonicalText_ReadsExactly` | fixture 整行自洽指纹构造 29 位有效数字值 → 精确读取逐位无损（不误拒） |

## 6. 测试结果（本地 Windows，exact 修复提交 `86d677c`）

直调测试 DLL（本地 MTP 管道既知故障的既定规避路径）：

| 项目 | Debug | Release |
|---|---|---|
| WorldView.Domain.Tests | 633/633 | 633/633 |
| WorldView.Infrastructure.Tests | 420/420 | 420/420 |
| WorldView.Application.Tests | 190/190 | 190/190 |
| WorldView.Presentation.Tests | 111/111 | 111/111 |
| WorldView.Desktop.Tests | 182/182 | 178/178（4 个 DEBUG-only 故障注入测试按设计排除，与基线一致） |
| **合计** | **1,536 通过 / 0 失败** | **1,532 通过 / 0 失败** |

对照基线（`845833c`：Debug 1,501 / Release 1,497）：净增 35（Domain +17、Infrastructure
+18），**零测试删除、零断言弱化**；全部既有合法边界向量（PA-01…PA-06、Extent、B3/B4′、
Evidence v1/v2、writer 往返、fingerprint/provenance）原样通过。

## 7. CI（Windows Debug/Release 为强制放行门禁）

| HEAD | Run | 结果 |
|---|---|---|
| `86d677c`（FIX1 修复提交，exact HEAD） | `46788595994` | **四 job 全 SUCCESS**：windows-latest Debug、windows-latest Release（均强制门禁）、macos-latest Debug/Release（informational，亦绿） |
| 最终 tip（本报告 docs 提交） | 见 PR #68 checks | docs-only，代码内容与 `86d677c` 一致；四 job 结果以该 exact SHA 的 run 为权威记录 |

CI 失败必须修复重跑：本次一次通过，无忽略/重跑豁免。

## 8. 其他有损解析路径排查（任务 §6）

全仓生产源码 grep `decimal.TryParse` / `decimal.Parse` / `NumberStyles.Float`：
修复前仅 3 处（P1 的 Geometry token、P2 的 SQLite 三字段、`ExactDecimalText.Parse` 底层），
**本次全部消除**；修复后生产源码对这三个模式零命中（仅注释文字提及）。`GetDouble()` 的
剩余使用均为 PA-06 报告 §10 已记录的既有非权威路径（v1 结构分支、membership 载荷
canonicalizer、Registry/Schema/Aggregate 校验），不触碰 Profile/Geometry 权威数值，
不属于本修复范围（未改动）。`MapExtentRules.ParseCoordinate`/`FormatCoordinate` 已在
PA-01 委托 `ExactDecimalText`，随本次底层精确化自动受益（持久化 Extent TEXT 的读取侧
同样不再经过有损解析器）。

## 9. 未解决问题

1. **无遗留 P0/P1**。修复不改变 B3/B4′ 数学定义、Evidence Version 设计、Adoption 事务、
   fingerprint/provenance 语义；无新迁移、无 schema 变化。
2. macOS 结果为 informational（产品拥有者 2026-12-01 决策）；本次 macOS 亦绿，无双平台
   行为分叉风险（改动均为平台中立纯计算）。
3. 与 REVIEW 无关的既有事实保持不变：`GeometryComponentCollectionCanonicalization` 与
   v1 结构 envelope 分支的 legacy `GetDouble` 路径（PA-06 报告 §10.4/§10.5 记录，membership
   载荷/历史语义，无坐标流经）。
4. 42 字符 token 上限与规范核对无冲突（§3 末段记录依据）；未放宽任何词法/长度/范围限制。

---

**最终状态：`FIX1 IMPLEMENTATION COMPLETE — READY FOR INDEPENDENT REVIEW`。**
PR #68 保持 Draft，不合并，不修改根 `plan.md`，等待独立复审。
