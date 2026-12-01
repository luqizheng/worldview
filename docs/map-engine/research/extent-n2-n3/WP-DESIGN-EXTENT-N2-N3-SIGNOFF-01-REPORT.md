# WP-DESIGN-EXTENT-N2-N3-SIGNOFF-01 — Delivery Report

- 工作包:`WP-DESIGN-EXTENT-N2-N3-SIGNOFF-01`(任务书:`WP-DESIGN-EXTENT-N2-N3-SIGNOFF-01.md`)
- 分支基线:`design/extent-n2-n3-product-decisions` @ `6165df453b719cd7f8c3e72234981df2ea181e40`(其父为研究基线 `research/extent-n2-n3-fix1` @ `1c4901338945632b4168b07bef1660f464b74245`)
- 实施分支:`research/extent-n2-n3-signoff-01`(PR 指向 `design/extent-n2-n3-product-decisions`,**不合并**)
- 决策登记簿:`EXTENT-N2-N3-OPEN-DECISIONS.md` 修订 `PRODUCT-DECISIONS-01`;本报告落地后登记簿增补修订 `SIGNOFF-EVIDENCE-01`
- 状态:**READY FOR INDEPENDENT REVIEW**(SIGNOFF-01-FIX1 复审修复完成;最终四格 run 见 §6 FIX1 小节;OD-N3-4 的工件验收与独立复审为后续门禁)
- 边界声明:本工作包**不等于** N2/N3 正式签署完成,**不授权** WP-40-B1;正式契约同步是独立评审后的显式后续步骤。

> **SIGNOFF-01-FIX1 修订(2026-12-01,PR #59 独立复审两项 P1)。**复审发现并在本轮修复:① **Extent Adoption fail-open**——产品处理器原来仅当 `extent` 属性存在时才执行能力门,合法 s 在缺失 Extent 时静默返回 `adopt`(C# 与 Python 双侧同缺陷;`extent: null` 与 JSON 数值边还会使进程未处理异常崩溃);② **矩形有效性未实现**——本报告原 §2 词表把 `extent_inverted`/`extent_degenerate` 列为"防御性"错误码、原 §7.3 声称"该 typed 拒绝路径在处理器内存在",**该描述不实**:处理器内从不存在任何矩形有效性检查,反向/零宽矩形按四边绝对值算 M 后被接受(复审复现确认)。修复:Extent 对成功 Adoption 必填(`extent_missing`/`extent_invalid` typed rejection),矩形有效性(契约 §5.1 MinX < MaxX、MinY < MaxY)在 M 与能力门**之前**强制(`extent_inverted`/`extent_degenerate`);新增 12 个 fixture(语料 29 → **41**,schema v2);SIGN-TIE/TOKEN/ROUND-001 补合法 Extent;C# 与 Python 独立同语义实现;产品负向自检 10 → **13** 真实变异(删 Extent/inverted/degenerate)全检出;OD-N3-3 处理器注释更正为登记簿语义(t 规范化 scale ≤ 27,载体 scale ≤ 28 不充分)。详见 §2 FIX1 小节、§4、§6。

## 1. 交付内容

| 交付物 | 位置 |
|---|---|
| 独立产品 Fixture 语料(41 fixtures,独立 schema `extent-n2-n3-product-signoff-fixtures-v2`;FIX1 前 29/v1) | `fixtures/product-signoff-fixtures.json` |
| 产品语料执行快照(Windows/.NET 11.0.0/Debug) | `fixtures/product-signoff-results.json` |
| C# 精确计算(`product-signoff` kind 处理器;BigInteger 整数/有理数,决策路径零浮点) | `tools/extent-n2-n3-research/Program.cs` |
| Python 独立实现 + 交叉验证(纯整数,独立编码) | `tools/cross-check-python/product_cross_check.py` |
| 产品负向自检驱动(§6 全部 7 类 mutation + 控制组) | `tools/product-negative-selftest.py` |
| CI 证据汇总器(环境/SHA/计数) | `tools/ci-evidence-summary.py` |
| 聚焦 CI workflow(Windows/macOS × Debug/Release) | `.github/workflows/extent-n2-n3-signoff-ci.yml` |
| 决策登记簿更新(OD-N3-2 关闭;OD-N3-4 保持 Open) | `EXTENT-N2-N3-OPEN-DECISIONS.md` |
| fixtures/tools README 更新(新命令与 CI 调用) | `fixtures/README.md`、`tools/README.md` |

## 2. Fixture 清单与覆盖(工作包 §4)

共 **41** 个产品 fixture(`fixture_id` 前缀 `SIGN-`;FIX1 前 29 个,FIX1 增 12 个,见 §2 FIX1 小节),与 71 个研究 Fixture **完全分离**(独立文件/schema/kind);研究语料未被改动:

| § | 组 | Fixtures | 关键钉定 |
|---|---|---|---|
| 4.1 | 正向推导 | SIGN-001…006 | 任务书表格逐行全钉(s/t/Q/p*/token/Extent 门/阈值分数);SIGN-003 链结果与研究 CV-02 精确一致(t=0.5→Q=0.05→p*=1,B1);SIGN-002 Q=0.5 为 B1 精确边界;SIGN-006 为最小合法推导边界(p*=28,decimal-fixed/28) |
| 4.2 | 半量子/载体拒绝 | SIGN-NEG-001…007 | `s=0`、`s<0`、`s=1e-28`(半值 scale 29)、`s=decimal.MaxValue`(半值系数 5·(2^96−1) 溢出,**拒绝而非接受四舍五入除法结果**)、`s=1e-27`/`3e-27`(t 合法而 Q Gate Q1 拒绝)、malformed/nonfinite/missing 词表(5 变体逐项钉 typed code) |
| 4.3 | 最小合法边界 | SIGN-006 + SIGN-BND-001…003 | 两侧相邻:`2e-28`(载体一步之下,t=1e-28 合法而 Q=1e-29 Gate Q1 拒)、`2.1e-27`(幅值大于被接受的 2e-27 却在 t 载体更早被拒——载体剃刀)、`2e-26`(上侧接受,p*=27)。全部以精确 (coeff, scale) 链证明载体边界,非幅值阈值比较 |
| 4.4 | Extent 采纳米门 | SIGN-EXT-001…008、SIGN-GEO-001 | 契约钉定 profile(s=2,t=1,Q=0.1,p*=1)上:精确等号 `M=900719925474099.2` 接受(`10·u·M = t` 阈值分数 `1/1`)、一步之外 `.3` 拒绝(`9007199254740993/9007199254740992`)、一步之内 `.1` 接受、两步之外 `.4` 拒绝、`10^15` 大幅值 Decimal 可表示但拒绝;非对称 Extent(width=900719925474199.2 ≠ M,判别"四边最大绝对值"语义)、全负、混合符号含零边;SIGN-GEO-001 发布探针:extent 外但 B3/B4′ 内的坐标(5000、900719925474099.2)发布不被拒,仅 B4′ 越界坐标(900719925474099.3)由**发布层**拒绝——Extent 非几何域 |
| 4.5 | 舍入/表示边界 | SIGN-TIE-001、SIGN-TOKEN-001、SIGN-ROUND-001、SIGN-LINK-001 | ToEven 在**实际坐标量化边界**验证(13 探针:tie 归偶 0.25→0.2 / 0.35→0.4、负 tie、tie 归零 ±0.05→0.0、奇偶保留整数 0/1/2/3 全覆盖、非 tie 与 on-grid 对照);token 词表恰为 `decimal-fixed/0..28`(29 接受 + 16 拒绝:29/-1/前导零/符号/小数/大小写/空白/缺斜杠/尾随垃圾/指数/舍入名);舍入模式词表仅 `ToEven`(AwayFromZero 及全部 directed 模式在产品验证器边界拒绝);SIGN-LINK-001 第三链锚点(s=50→t=25→Q=2.5→p*=0;研究锚点等价由 SIGN-001↔N3-R-902、SIGN-003↔CV-02 承载) |

每个 fixture 均含 `decision_refs`(OD 引用)、`hand_derivation`(独立手推的精确整数推导链)、`uncertainty` 标注。

### 预期值纪律(§5)

- 全部 expected 值在工具执行**之前**手推完成(以独立一次性精确算术脚本复核零计数/约分笔误,该脚本非交付物、非工具路径);工具输出未回填。
- Gate Q2 说明:对产品路径输入,Q2 拒绝按 §17.2.2 定理不可达(合法 (s,t,Q) 链的 p* ≤ 28);本语料以 token 词表 `decimal-fixed/28` 上限 + SIGN-006(p*=28 恰在上界)作防御性钉定,Q2 拒绝分支在工具内保留(defensive)。
- 拒绝原因词表(stable typed codes):`s_missing`、`s_empty`、`s_unparseable`、`s_scale_exceeds_28`、`s_coefficient_overflow`、`s_not_positive`、`rounding_mode_not_supported`、`t_half_not_decimal_representable`、`gate_q1_q_not_representable`、`gate_q2_p_star_exceeds_decimal_scale`、`extent_capability_exceeded`。accept 理由:`accept`、`accept_at_exact_threshold`;发布理由:`accept`、`accept_at_exact_bound`、`reject_beyond_capability_bound`。**FIX1 增补(实际实现,此前仅为词表占位、并未实现——见顶部修订注记)**:`extent_missing`(extent 属性缺失)、`extent_invalid`(extent 非 JSON 对象,或边值类型不是十进制文本字符串)、`extent_edge_missing`(缺任一边)、`extent_inverted`(任意轴 Min > Max)、`extent_degenerate`(任意轴 Min == Max);既有 `extent_edge_unparseable`/`extent_edge_empty`/`extent_edge_not_decimal_representable`/`extent_edge_cross_check_failed` 保持不变。

### FIX1 缺陷复现证据(修复前二进制 @ 复审基线 `69fdacc`)

| 复现输入 | 修复前行为 | 修复后行为 |
|---|---|---|
| 合法 s=2 + extent 属性完全缺失 | `outcome=adopt`,能力门被静默跳过,exit 0 | reject `extent_missing` |
| 合法 s=2 + `extent: null` | **进程未处理异常崩溃**(InvalidOperationException,无结果输出) | reject `extent_invalid` |
| 合法 s=2 + 边为 JSON 数值(`min_x: 1000`) | **进程未处理异常崩溃** | reject `extent_invalid` |
| X 轴反向(MinX=1000 > MaxX=−1000) | 按四边绝对值算 M=1000 → `extent_gate=accept`、adopt | reject `extent_inverted` |
| X 轴零宽(MinX == MaxX == 1000) | 接受 | reject `extent_degenerate` |

复现语料保存在会话临时目录(非交付物),证据摘录于本节;Python 侧同缺陷同修(`if "extent" in inp` 的静默跳过与非对象崩溃路径)。

### FIX1 新增 Fixture(12 个;语料 29 → 41,schema v1 → v2)

| Fixture | 内容 | 预期 |
|---|---|---|
| SIGN-EXT-M01 | 合法链 + extent 属性完全缺失 | reject `extent_missing`(钉定完整有效推导链 s/t/Q/p*/token,证明拒绝恰好发生在 Extent 校验处) |
| SIGN-EXT-M02 | extent = JSON null | reject `extent_invalid`(与"缺失"区分诊断) |
| SIGN-EXT-M03 | extent 缺 max_y | reject `extent_edge_missing` |
| SIGN-EXT-M04 | 边为 JSON 数值(非十进制文本) | reject `extent_invalid` |
| SIGN-EXT-R01 | X 轴反向(MinX=1000 > MaxX=−1000) | reject `extent_inverted`(反例陷阱:M=1000 本可通过能力门——有效性必须先于 M/gate) |
| SIGN-EXT-R02 | Y 轴反向(X 轴合法) | reject `extent_inverted`(X 轴先检,确定性优先级) |
| SIGN-EXT-R03 | X 轴零宽(MinX == MaxX) | reject `extent_degenerate` |
| SIGN-EXT-R04 | Y 轴零高(MinY == MaxY == 7.5) | reject `extent_degenerate` |
| SIGN-EXT-R05 | 合法非对称非 square 矩形(−5e14..1000 × −7..3) | adopt(M=5e14 严格在能力内) |
| SIGN-EXT-R06 | 合法全负矩形(−1000..−100 × −2000..−50) | adopt(负坐标≠无效;M=2000 取绝对值) |
| SIGN-EXT-R07 | 合法混合符号矩形(−1500..2500 × −1..800) | adopt |
| SIGN-EXT-R08 | 合法含零边矩形(−1000..1000 × 0..600) | adopt(零边≠退化;仅 Min==Max 才退化) |

SIGN-TIE/TOKEN/ROUND-001(三个 adopt 语义的探针 fixture)补合法 Extent(±1000)及 `extent_*` 预期字段——成功 Adoption 必须提供 Extent 的新语义下,缺失即拒绝。

### FIX1 实现与验证摘要

- **C#**(`Program.cs`):extent 处理重构为必填前置校验(缺失 → `extent_missing`;非对象 → `extent_invalid`),`ProductValidateExtentAndMaxEdge` 按确定性顺序(边存在 → 边类型 → 精确解析 → Decimal 交叉验证 → 矩形有效性,X 轴先检 → M)全部通过后才执行精确能力门;`outcome=adopt` 仅在门通过后设置。OD-N3-3 注释更正(登记簿语义:合法 t = 规范化 scale ≤ 27;载体 scale ≤ 28 不充分,Q=t/10 须过 Gate Q1,规范化 scale 28 的 t 系数不被 10 整除 → Q 恰在 scale 29 被拒)。
- **Python**(`product_cross_check.py`):同语义独立实现(必填检查、`validate_extent_and_max_edge`、`cmp_decimal` 精确比较、X 轴先检);不从 C# 结果读取答案。
- **验证(Windows,Debug 与 Release 双配置)**:研究语料 71/71(exit 0,快照与 `69fdacc` 提交版**逐字节一致**);产品语料 41/41(exit 0);Python 产品交叉验证 41 重导 + 41 交叉比对 0 问题;Python 研究交叉验证 89 比较 0 分歧;产品负向自检 **13** 真实变异全检出且归因正确 + 控制组全绿 + 两语料 SHA-256 逐字节未变;研究负向自检 3 变异 PASS;Python `--negative` 5 项(含 FIX1 删 Extent)全检出。
- 构建零警告(Debug/Release,`TreatWarningsAsErrors`)。

## 3. 双实现与交叉验证(§5)

- **C#(主执行器)**:`tools/extent-n2-n3-research`(自包含 console,零第三方依赖,`TreatWarningsAsErrors`)。`product-signoff` 处理器:精确 `t=5·nS·10^−(sS+1)`(规范化后载体检查);Q=t/10 + Gate Q1(复用 §8.3 精确算法);p* nearest/ToEven + Gate Q2;token;Extent 门为精确整数交叉相乘 `nT·2^53·10^sM ≥ 10·|nM|·10^sT`(等号接受;**不以 System.Decimal 乘法计算 `10·u·M`**,无浮点);ToEven 量化器(幅值取整、符号重加、无负零);词表验证;b3/b4 发布探针。System.Decimal 仅作解析一致性 oracle(与研究语料纪律一致)。
- **Python(独立第二实现)**:`tools/cross-check-python/product_cross_check.py`,从决策登记簿/任务书文本独立编码(纯整数,`-I` 隔离运行)。先逐字段比对 fixture 手推预期,再与 C# 输出逐字段交叉比对;**不读取 C# 结果作为自己的预期答案**。
- 结果(FIX1 后):Python 重导 41 fixtures 全部字段与手推预期一致;与 C# 41 组交叉比对 **0 问题**(FIX1 前 29+29 同样 0 分歧;计数见 §5 输出)。

## 4. 负向自检(§6)

`tools/product-negative-selftest.py`:官方语料只读(临时副本变异),子进程运行真实二进制,要求 exit ≠ 0 且 FAIL **归因到被变异 fixture**(解析 results JSON 断言)。

| Mutation | 目标 fixture | 类型(§6) | 结果 |
|---|---|---|---|
| m-t | SIGN-003 | 改预期 t | exit 1,归因 SIGN-003 ✓ |
| m-q | SIGN-002 | 改预期 Q | exit 1,归因 SIGN-002 ✓ |
| m-pstar | SIGN-004 | 改预期 p* | exit 1,归因 SIGN-004 ✓ |
| m-token | SIGN-005 | 改表示 token | exit 1,归因 SIGN-005 ✓ |
| m-ext-flip-accept | SIGN-EXT-001 | Extent 等号 accept→reject | exit 1,归因 SIGN-EXT-001 ✓ |
| m-ext-flip-reject | SIGN-EXT-002 | Extent 拒绝 reject→accept | exit 1,归因 SIGN-EXT-002 ✓ |
| m-reject-code | SIGN-NEG-005 | 改 typed rejection code | exit 1,归因 SIGN-NEG-005 ✓ |
| m-extent-edge-source | SIGN-EXT-004 | 改 Extent 源边(min_x −100→−900719925474099.3)使门翻转 | exit 1,归因 SIGN-EXT-004 ✓ |
| m-toeven-probe | SIGN-TIE-001 | 破坏 ToEven tie 预期(逐探针 0.2→0.3) | exit 1,归因 SIGN-TIE-001 ✓ |
| m-toeven-vector | SIGN-TIE-001 | 破坏 ToEven tie 预期(结果向量) | exit 1,归因 SIGN-TIE-001 ✓ |
| fix1-extent-removed | SIGN-EXT-003 | **删除 extent 属性**(FIX1 §5;修复前 fail-open 工具对此保持全绿) | exit 1,归因 SIGN-EXT-003 ✓ |
| fix1-extent-inverted | SIGN-EXT-005 | **合法 Extent 改为 X 轴反向**(FIX1 §5) | exit 1,归因 SIGN-EXT-005 ✓ |
| fix1-extent-degenerate | SIGN-EXT-005 | **合法 Extent 改为零宽**(MinX=MaxX;FIX1 §5) | exit 1,归因 SIGN-EXT-005 ✓ |
| control-description | SIGN-001 | 控制组:信息字段变异必须**保持全绿** | exit 0,41/41 ✓ |

纯净对照:两语料(71 + 41)exit 0 全过;全部变异前后官方语料 **SHA-256 逐字节未变**。Debug 与 Release 二进制分别通过(13 真实变异 × 2 配置)。另:`product_cross_check.py --negative` 5 项内存破坏(t/token/extent 门/rejection code/FIX1 删除 Extent)全部检出;研究语料既有负向自检(3 变异)保持全绿。

## 5. 本地执行证据(Windows)

环境:Windows 10.0.26300 x64,.NET SDK 11.0.100(runtime .NET 11.0.0),Python 3.15.2(`-I`)。构建 0 警告(Debug 与 Release)。

```
# 构建(0 警告 0 错误)
dotnet build tools/extent-n2-n3-research [-c Release]

# 研究语料(扩展前后输出逐字节一致,diff 已验证)
dotnet exec …/ExtentN2N3Research.dll fixtures/derivation-fixtures.json <out>
#   → total: 71  pass: 71  fail: 0  contract-vector failures: 0  (exit 0)

# 产品语料
dotnet exec …/ExtentN2N3Research.dll fixtures/product-signoff-fixtures.json <out> product-signoff-results.json
#   → total: 29  pass: 29  fail: 0  contract-vector failures: 0  (exit 0)

# Python 独立交叉验证
python -I tools/cross-check-python/cross_check.py fixtures/derivation-fixtures.json fixtures/verification-results.json
#   → 89 comparisons, 0 disagreements (law sweep 6930 cases, 0 violations)
python -I tools/cross-check-python/product_cross_check.py fixtures/product-signoff-fixtures.json <out>/product-signoff-results.json --negative
#   → 41 fixtures re-derived; 41 C# cross-comparisons; 0 problems; 5/5 内存破坏检出(FIX1 后)

# 负向自检(Debug 与 Release 各一次)
python -I tools/negative-selftest.py …/ExtentN2N3Research.dll            # PASS
python -I tools/product-negative-selftest.py …/ExtentN2N3Research.dll Debug|Release   # PASS(10 mutation + 控制组)

# 研究语料未变证据
diff <扩展后研究语料运行输出>/verification-results.json fixtures/verification-results.json
#   → 逐字节一致(byte-identical)
```

快照已提交:`fixtures/product-signoff-results.json`(29/29,Windows Debug);`fixtures/verification-results.json` 未改动。

## 6. CI(§7)——Windows/macOS × Debug/Release

- Workflow:`.github/workflows/extent-n2-n3-signoff-ci.yml`(仅此研究包;不进入生产解决方案/生产构建图;不改动 `dotnet-ci.yml`)。
- 钉版:.NET SDK `11.0.100`(与仓库 `global.json` 一致),Python `3.13`(本地另记录 3.15.2;两实现仅 stdlib)。
- 每格步骤:钉版工具链 → 警告即错构建 → 研究语料(71)→ 产品语料(41,FIX1 后)→ 两个 Python 独立交叉验证 → 两个负向自检(**匹配 configuration 的二进制**)→ `summary.json`(OS/arch/SDK/runtime/Python/configuration/commit SHA/语料 SHA-256/计数)+ 全部日志上传工件(保留 90 天)。
- 工件命名:`extent-n2-n3-signoff-<os>-<configuration>`。
- 触发:push 至 `design/extent-n2-n3-product-decisions` / `research/extent-n2-n3-signoff-01`;PR → `design/extent-n2-n3-product-decisions`;手动 dispatch。

### 四格矩阵结果

**SIGNOFF-01-FIX1 后的权威证据链(最终;历史 run 保留作审查轨迹):**

- **FIX1 实现内容 run(四格工件已下载并逐项核对)**:`https://github.com/luqizheng/worldview/actions/runs/46542402380`(push 事件),head `cf262bf22eded0ea121ab876de397cdcebfcef44`,**四 job 全 success**。四格 `summary.json` 核对记录:研究语料 **71/71**、产品语料 **41/41**;Python 3.13.17;macOS 26.7.2 arm64 / Windows Server 10.0.26100;钉版 SDK 11.0.100。(同 head 另有同 PR 事件的 merge 预览 run `46542408199`,四 job 亦全绿。)
- **最终权威规则(吸取 0e40d90 教训,不再引用过期中间提交)**:本报告所在提交即分支最终 head(以 `git ls-remote origin refs/heads/research/extent-n2-n3-signoff-01` 核对);**最终权威 CI 证据 = PR #59 checks 页与该 head SHA 相同的绿 run**。最终提交与 `cf262bf` 的差异仅为本文档回填,验证矩阵对两者执行完全相同步骤;文档回填之后不再有后续 push,checks 页该 SHA 的 run 即终态。工件命名 `extent-n2-n3-signoff-<os>-<configuration>`(保留 90 天)。
- **复审基线 run(69fdacc,本轮修复的审查基线)**:`https://github.com/luqizheng/worldview/actions/runs/46482458178`,head `69fdacc3d3762222c5be05aad3a87aea08c32c67`,四 job 全 success(同 SHA 另有手动 dispatch run `46483587820` 亦全绿)。此为独立复审时的活体验证;其验证步骤不含 FIX1 的 Extent 必填/矩形有效性语义,不作为修复后的权威。

**历史 run(实现期,已被上链取代)**:

- **实现提交 run**:`https://github.com/luqizheng/worldview/actions/runs/46473249362`,head `72d2cf6d16cb5688b4c14aca5656c5004373b66f`,四 job 全 success。
- **文档回填 run**:`https://github.com/luqizheng/worldview/actions/runs/46476436127`,head `0e40d9008d394186f285f1597a78830996ed0f5b`,四 job 全 success。~~本报告此前将其标为"最终权威"~~——该 run 的 head(`0e40d90`)并非分支最新提交,不能作为最终权威 CI 证据;权威以"与分支最终 head SHA 相同的 run"为准。

| OS | Configuration | 72d2cf6 | 0e40d90 | 69fdacc(复审基线) | cf262bf(FIX1 实现,run 46542402380) |
|---|---|---|---|---|---|
| windows-latest | Debug | success(45s) | success | success | success(工件已核对) |
| windows-latest | Release | success(38s) | success | success | success(工件已核对) |
| macos-latest | Debug | success(16s) | success(第 3 次尝试) | success | success(工件已核对) |
| macos-latest | Release | success(第 2 次尝试) | success(24s) | success | success(工件已核对) |

每格通过环境(各 run 一致):Python 3.13.17、macOS 26.7.2 arm64 / Windows(Server 10.0.26100 / latest)x64、钉版 SDK 11.0.100;研究语料 71/71;产品语料 FIX1 前 29/29、FIX1 后 41/41。说明:`summary.json` 记录的语料 SHA-256 按格自含(Windows 检出为 CRLF、macOS 为 LF,同内容不同字节摘要——逐格记录恰好如实反映"该格实际执行的字节");仓库内语料 blob 的规范 SHA 以 `git hash-object` 为准,跨格一致性由 git 内容寻址保证。

**基础设施排队失败的诚实记录(全部为 runner 接管失败,非测试失败;被取消实例均为零步骤执行)**:Run A 的 macOS Release 首跑与 Run B 的 macOS Debug 第 1/2 次尝试均因 GitHub hosted arm64 runner 容量约束未获 runner 接管(等待 15 分钟后取消;GitHub 注解原文 "The job was not acquired by Runner of type hosted even after multiple attempts"/"Due to capacity constraints, jobs targeting macOS arm64 runners may experience longer queue times")。均以 `gh run rerun --failed` 在同 run 内重跑成功。macOS Debug 与 Release 的验证步骤在实际获得 runner 的运行中各自完整通过(含匹配 configuration 二进制的负向自检与工件上传)。

- 每格 `summary.json` 记录:commit SHA、runner OS、平台/架构(macOS 为 arm64)、.NET SDK/runtime(`dotnet --info` 全文)、Python 版本、configuration、两语料 SHA-256、两套件 pass/fail 计数;并附全部机器可读 results JSON 与人读日志(构建/运行/交叉验证/负向自检)。
- 审查者核对基准:~~最终 head `0e40d9008d394186f285f1597a78830996ed0f5b`~~(已过期)~~复审基线 `69fdacc…`(run 46482458178,修复前语义)~~ → **FIX1 后:`cf262bf22eded0ea121ab876de397cdcebfcef44`(run 46542402380,四格工件已核对 71/71 + 41/41)+ 本报告所在最终提交(权威 = checks 页该 SHA 的绿 run,见上)**;语料 SHA-256:`derivation-fixtures.json` = `4920b11283673b954f4f71a04e3f075e8108f83a768a491a9fc99e8c1ab3d2ab`(FIX1 未改动),`product-signoff-fixtures.json` @0e40d90 = `0a19d5be4440effa48ef1e6b209da06a0ad9de60445cde352a962bae6ce8b69f`(历史值;FIX1 后语料 41 fixtures,规范 blob SHA 以 `git hash-object` 为准,逐格 working-copy SHA 见各 `summary.json` 工件)。
- OD-N3-4 保持 Open,直至四格工件被查验并接受(工件已齐全可查验)。

## 7. 已知限制与说明

1. **研究工具 ≠ 生产实现**:本包实现的是"产品决策应然行为"的研究验证器边界;生产 `MapSpatialReferenceService`/Profile Adoption 实现不在范围内(§9)。
2. Gate Q2 拒绝对产品路径输入按定理不可达,工具内保留为防御分支;语料以 token 上限 + 边界 fixture 钉定(§2)。
3. ~~Extent 有效性(inverted/degenerate)的 typed 拒绝路径在处理器内存在但未单独 fixture~~ **此描述不实,已在 SIGNOFF-01-FIX1 修正**:修复前处理器内**不存在**任何矩形有效性检查(仅 §2 词表占位),反向/零宽矩形被按四边绝对值接受;FIX1 已实际实现该路径并在 M/能力门之前强制,新增 SIGN-EXT-R01…R04 专项 fixture 与 R05…R08 合法矩形 fixture(见 §2 FIX1 小节)。
4. CI Python 钉 3.13,本地实证记录 3.15.2;两实现仅用 stdlib(json/re/sys/math.gcd),≥3.9 兼容。
5. macos-latest runner 的 .NET 11.0.100 SDK 由 setup-dotnet 下载安装;若上游发布渠道变动导致不可用,workflow 会显式失败(不静默换版),届时须在任务书范围内另行处理。
6. 本报告的 CI 四格表在首次推送后回填;两次推送均为文档级差异,验证矩阵对两者执行相同步骤。

## 8. 提交与 diff 纪律

- 分支基线:`6165df453b719cd7f8c3e72234981df2ea181e40`;实现分支:`research/extent-n2-n3-signoff-01`。
- 变更文件(FIX1 提交):`fixtures/product-signoff-fixtures.json`(29→41,schema v2;12 个 FIX1 fixture + TIE/TOKEN/ROUND 补 Extent)、`fixtures/product-signoff-results.json`(41/41 快照)、`tools/extent-n2-n3-research/Program.cs`(product-signoff 处理器:Extent 必填+矩形有效性+typed codes;OD-N3-3 注释更正;研究路径零改动)、`tools/cross-check-python/product_cross_check.py`(同语义独立实现)、`tools/product-negative-selftest.py`(10→13 变异)、`fixtures/README.md`、`tools/README.md`、本报告。
- 变更文件(实现提交,历史):`fixtures/product-signoff-fixtures.json`(新增)、`fixtures/product-signoff-results.json`(新增,快照)、`tools/extent-n2-n3-research/Program.cs`(扩展:新 kind + 可选结果文件名参数;研究语料路径零改动)、`tools/cross-check-python/product_cross_check.py`(新增)、`tools/product-negative-selftest.py`(新增)、`tools/ci-evidence-summary.py`(新增)、`.github/workflows/extent-n2-n3-signoff-ci.yml`(新增)、`EXTENT-N2-N3-OPEN-DECISIONS.md`(OD-N3-2/4 状态与修订记录)、`fixtures/README.md`、`tools/README.md`、本报告。
- 未触及(禁止范围确认,FIX1 后复核):`master` 分支、任何 PR 合并、`DESIGN-EXTENT-contract-v0.1.md` 与 Spatial Reference 所有权契约、全部生产代码/生产数据库/迁移、`MapSpatialReferenceService`、WP-40-B1、71 个研究 Fixture 及其预期语义(快照与 `69fdacc` 提交版逐字节一致)、既有研究工具的既有行为(研究语料运行输出逐字节不变)、`plan.md`。

## 9. 验收标准对照(任务书 §10)

- [x] 原研究语料语义不变且通过(71/71;快照逐字节一致)
- [x] 每个产品 fixture 有独立手推预期值(`hand_derivation`;编码前完成,未回填)
- [x] C# 与 Python 各自独立推导全链,0 分歧
- [x] Extent 门精确等号接受、一步之外拒绝(EXT-001/002/003/008)
- [x] 精确半值、Gate Q1、Gate Q2、System.Decimal 载体失败全部 typed 且 fail-closed
- [x] Extent 与几何内容合法性分离(SIGN-GEO-001:extent 外 B3/B4′ 内坐标不被本门拒绝)
- [x] 每个负向变异在预期 fixture 上检出且非零退出;纯净语料不变且全过
- [x] Windows/macOS × Debug/Release 矩阵全绿且工件保留(run 46473249362 @ 72d2cf6 与 run 46476436127 @ 0e40d90,四格 summary/日志/results JSON 已归档)
- [x] 报告记录精确源 SHA 与可复现命令
- [x] 无生产源码/schema/正式契约/WP-40-B1 代码变更
