# WP-DESIGN-EXTENT-N2-N3-FIXTURE-RESEARCH + WP-DESIGN-EXTENT-N2-N3-SIGNOFF-01 — fixtures

`derivation-fixtures.json` 是 FIXTURE-RESEARCH 工作包的 Derivation Fixture 语料(**71 个**,FIX1 后),由 `tools/extent-n2-n3-research` 执行,逐 fixture 记录:fixture_id、输入(Extent/t/s/舍入模式)、输入单位(`world-unit`,抽象,不引入米制语义)、输入精度(精确十进制文本)、预期值(手推)、工具独立计算值、对比结果。

**RESEARCH ONLY** — 本目录任何数值都未被采纳进生产;等级标签与分带(`illustrative_bands_max_dim`)仅为研究示例,非任何契约内容。

**FIX1(schema v2,2026-11-30)**:① 舍入律修正为分段命题 R5-F1(Q ≥ 1 → 两模式 p* 恒 0;0 < Q < 1 → directed = nearest + [首位数字 ≥ 5]),新增边界 fixture N3-R-901…907,扫描从 990 例扩至 6930 例;② B3 探针/M_max 表不一致使 fixture 与进程退出状态失败,CV-13/14/15 钉定完整结果向量(`m_max_values`/`probe_results`/`probe_reasons`;非合法十进制探针 = reject + `parse_error:<code>` 理由);③ 每个双模式推导计算机检 `r5_relation` 分类。

## SIGNOFF-01 产品决策语料(`product-signoff-fixtures.json`,schema `extent-n2-n3-product-signoff-fixtures-v3`,46 fixtures)

**SIGNOFF-01-FIX1(v2,2026-12-01,PR #59 独立复审)**:① **Extent 对成功 Adoption 变为必填**——缺失(`extent_missing`)、null/非对象/边值类型错误(`extent_invalid`)均为 typed rejection,不再静默跳过能力门(`extent:null` 在修复前还会使进程未处理异常崩溃);② **矩形有效性在 M 与能力门之前强制**(契约 §5.1:MinX < MaxX、MinY < MaxY):反向 `extent_inverted`、零宽/零高 `extent_degenerate`;负坐标/混合符号/含零边的合法矩形不误判(新增 R05–R08 正向 fixture);③ 新增 12 个 fixture:SIGN-EXT-M01…M04(缺失族)+ SIGN-EXT-R01…R08(矩形有效性族);④ SIGN-TIE/TOKEN/ROUND-001 补合法 Extent(成功 Adoption 必须提供 Extent);⑤ OD-N3-3 注释修正:合法 t 值域是**规范化 scale ≤ 27**(登记簿原文),载体 scale ≤ 28 不充分(Q=t/10 须过 Gate Q1);⑥ 产品负向自检新增 3 类变异(删 Extent / 改 inverted / 改 degenerate),13 项真实变异全检出。

**SIGNOFF-01-FIX2(v3,2026-12-01,PR #59 第二轮独立复审)**:① **R1 JSON 类型防御**——非字符串 `s`(null/number/boolean/object/array,主输入与 s_variants 变体同码)→ typed rejection `s_invalid`,非字符串 `rounding_mode_token` → `rounding_mode_invalid`;修复前 C# 对多数类型输入未处理异常崩溃(SIGSEGV/InvalidOperationException)、Python 把**显式 null** 静默当成属性缺失;新增 SIGN-NEG-008(s 类型全谱)、SIGN-NEG-009/010/011(rounding null/number/object)、SIGN-ROUND-002(属性**缺失** → 默认 ToEven adopt,与显式 null 严格区分);token/rounding 探针值加同型值类型防御;② **R2 token 词法严格 ASCII `[0-9]`**——SIGN-TOKEN-001 新增 6 个 Unicode 数字负向探针(١ U+0661 / １ U+FF11 / २ U+0968 / ๓ U+0E53 / ০ U+09E6 / 𝟏 U+1D7CF,全为 Nd 类;修复前 Python `str.isdigit()`/`int()` 会接受,与 C# 分歧),探针 45 → 51;③ 产品负向自检新增 10 类变异(5 类 s 类型 / 3 类 rounding 类型 / 2 类 Unicode token),23 项真实变异全检出;语料计数 41 → 46。

**独立产品 Fixture 路径**(工作包 §3/§4)——与 71 个研究 Fixture **完全分离**:独立文件、独立 schema、独立 kind(`product-signoff`),研究语料的任何预期值未被改动。它把已记录的 N2/N3 产品决策(`EXTENT-N2-N3-OPEN-DECISIONS.md` 修订 PRODUCT-DECISIONS-01)固化为可测试行为:

- 作者输入链 `s → t=s/2(精确) → Q=t/10(Gate Q1) → p*(nearest/ToEven,Gate Q2) → token decimal-fixed/<p*>`;
- Extent 采纳米能力门 `M=max(|MinX|,|MaxX|,|MinY|,|MaxY|)`、`t ≥ 10·u·M`(`u=2^-53`,等号接受,fail-closed,全整数交叉相乘);
- ToEven 坐标量化器、`decimal-fixed/0..28` token 词表、仅 `ToEven` 的舍入模式词表、B3/B4′ 发布探针(Extent 非几何域)。

全部预期值均为**独立手推**(fixture 内 `hand_derivation` 记录精确整数推导链),工具输出未回填;C# 与 Python 两套实现各自从原始输入推导后,先对手推值、再互相交叉验证。

| 覆盖组(工作包 §4) | fixtures | 说明 |
|---|---|---|
| §4.1 正向推导 | SIGN-001…006 | 任务书表格全表;SIGN-003 链结果与研究 CV-02 精确一致 |
| §4.2 半量子/载体拒绝 | SIGN-NEG-001…007 | s≤0 / s=1e-28 半值 scale 29 / decimal.MaxValue 半值系数溢出 / 1e-27、3e-27 Gate Q1 / malformed·nonfinite·missing 词表 |
| §4.3 最小合法边界 | SIGN-006 + SIGN-BND-001…003 | 两侧相邻拒绝(2e-28 载体一步之下;1e-27、3e-27 幅值剃刀;2.1e-27 幅值更大却在 t 载体更早被拒)+ 上侧接受(2e-26 → p*=27) |
| §4.4 Extent 采纳米门 | SIGN-EXT-001…008、SIGN-GEO-001 | 精确等号 .2 接受 / 一步之外 .3 拒绝 / 一步之内 .1 接受 / .4 拒绝 / 10^15 大幅值拒绝 / 非对称(宽≠M 判别) / 全负 / 混合符号含零边 / SIGN-GEO-001 发布探针证明 Extent 非几何域 |
| §4.5 舍入与表示边界 | SIGN-TIE-001、SIGN-TOKEN-001、SIGN-ROUND-001、SIGN-ROUND-002、SIGN-LINK-001 | ToEven 实际坐标量化边界(13 探针,含保留整数 0/1/2/3 四种奇偶、负数、tie 归零、on-grid);token 词表 29 接受 + 22 拒绝(FIX2 后含 6 个 Unicode 数字后缀);舍入模式仅 ToEven;ROUND-002 缺失 → 默认 ToEven;研究锚点链复用(已补合法 Extent) |
| FIX1 Extent 存在性与矩形有效性 | SIGN-EXT-M01…M04、SIGN-EXT-R01…R08 | M01 缺 extent 属性 → `extent_missing`;M02 extent=null → `extent_invalid`;M03 缺 max_y → `extent_edge_missing`;M04 边为 JSON 数值 → `extent_invalid`;R01/R02 X/Y 轴反向 → `extent_inverted`;R03/R04 X 轴零宽/Y 轴零高 → `extent_degenerate`;R05 非对称 / R06 全负 / R07 混合符号 / R08 含零边 —— 合法矩形全部 adopt(M/gate 前先验证矩形;拒绝组全部钉定完整有效推导链,证明拒绝恰好发生在 Extent 校验处) |
| FIX2 JSON 类型防御与 ASCII token | SIGN-NEG-008…011、SIGN-ROUND-002、SIGN-TOKEN-001(扩展) | NEG-008 `s: null` → `s_invalid` + 变体 number/boolean/object/array 各 `s_invalid`(+ valid 对照);NEG-009/010/011 `rounding_mode_token` 显式 null/number/object → `rounding_mode_invalid`;ROUND-002 属性缺失 → 默认 ToEven adopt;SIGN-TOKEN-001 六个 Unicode 数字后缀 → reject(严格 ASCII) |

## 文件

| 文件 | 内容 |
|---|---|
| `derivation-fixtures.json` | 研究语料本体(71 fixtures;含手推预期值、推导过程、不确定度、契约章节引用) |
| `product-signoff-fixtures.json` | SIGNOFF-01 产品决策语料(46 fixtures;独立 schema `…-v3`;含手推 `hand_derivation`、决策引用、覆盖映射) |
| `verification-results.json` | 研究语料 C# 工具执行快照(逐 fixture 的 computed 值 + 对比结果;Windows/.NET 11.0.0 环境) |
| `product-signoff-results.json` | 产品语料 C# 工具执行快照(SIGNOFF-01;Windows/.NET 11.0.0/Debug 环境;跨平台证据见 CI 工件) |
| `VERIFICATION-REPORT.md` | 人读验证报告(汇总 + 失败详述;本次为全绿) |

## 覆盖矩阵(工作包 §5 十类全覆盖 + FIX1 新增)

| 工作包要求类别 | fixture 类别(category) | 数量 | 代表 fixtures |
|---|---|---|---|
| 正常输入 | `normal-input` | 6 | N2-G-101…106(四等级 × 两种 t–s 关系) |
| 极小输入 | `minimal-input` | 4 | N2-M-201…204(单量子宽度 / scale-29 边 / 不可行组合 / 可行角隅) |
| 极大输入 | `maximal-input` | 3 | N2-X-301…303(±M_max(0) 边界等式 / 宽度超 DecimalMax / 系数溢出) |
| 临界输入(舍入) | `threshold-bracket` | 5 | N2-B-401…405(B1/B2 两侧夹逼、B1 零边际剃刀) |
| 非正方形 | `non-square` | 1 | N2-R-501(1E9×1E4) |
| 极端比例 | `extreme-ratio` | 4 | N2-R-502…505(比例 1E12 的两轴服务、B4′ 冲突、度量分歧) |
| 精度边界 | `precision-boundary` | 7 | N2-P-601…607(合法 t 值域下界 10^-27 的载体判定、Gate Q1 拒绝、尺度变体等价、28 位小数 Extent) |
| 退化输入 | `degenerate` | 10 | N2-D-701…710(零宽/倒置/NaN/±∞/t≤0/s≤0/缺字段/未知舍入词) |
| 稳定性 | `stability` | 1 | N3-S-801(1000 次重复逐位一致) |
| 单调性 | `monotonicity` | 2 | N3-M-802(56 点 t 扫描 + 6 锚点)、N3-M-803(FIX1 分段律 6930 例:Q ≥ 1 段 5850 + Q<1/d≥5 段 600 + Q<1/d≤4 段 480) |
| 契约锚定向量(自检) | `contract-vector`(+synthetic) | 15 | CV-01…15(X1–X6、NUM-1/3/4、B1/B2、Gate Q1/Q2、B4′ 边界 900719925474099.2/.3、M_max 表;FIX1 后含完整结果向量强断言) |
| 舍入律边界(FIX1 新增) | `rounding-law-boundary` | 7 | N3-R-901…907(Q=1 / Q=5(反例 B) / Q=7.5(反例 A 族) / Q=decimal.MaxValue/100 载体上界 / d=4 / d=5 / Q=0.999) |
| 等级候选分类 | `level-candidate` | 6 | N2-L-901…906(示例分带 + 阈值两侧夹逼 + 无契约依据记录) |

## 执行结果(FIX1,2026-11-30,Windows)

- C# 工具:**71/71 PASS,契约向量 0 失败,exit 0**(任何 CV 失败都会使工具以 exit 2 拒绝继续;其余失败 exit 1)
- Python 独立第二实现:**89 项比较 + 6930 例分段律全扫,0 分歧**(全部 p*、56 点扫描、r5_relation 分类、B3/B4 探针与 M_max 全结果向量)
- 负向自检(独立于正式语料):3 处故意变异(CV-14 M_max 行 / CV-14 探针预期 / CV-15 探针预期)全部使验证器 exit 2 且 FAIL 归因正确;纯净语料 exit 0 全过;官方 fixture 全程未被修改(`tools/negative-selftest.py`)
- 详见 `VERIFICATION-REPORT.md`、主报告 §6 与 `WP-DESIGN-EXTENT-N2-N3-FIX1-REPORT.md`

## 不确定度标注惯例

- `uncertainty: "none — contract-pinned"`:预期值由契约原样钉定(CV 组)
- `uncertainty: "illustrative s; derivation exact"`:s/等级标签为示例,但 Q/p*/可行域推导为精确数学事实
- `candidate: true`(等级组):分带本身为研究示例,结论是"无契约依据"而非分带数值
