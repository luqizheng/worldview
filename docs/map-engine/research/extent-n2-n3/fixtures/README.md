# WP-DESIGN-EXTENT-N2-N3-FIXTURE-RESEARCH — fixtures

`derivation-fixtures.json` 是本工作包的 Derivation Fixture 语料(**71 个**,FIX1 后),由 `tools/extent-n2-n3-research` 执行,逐 fixture 记录:fixture_id、输入(Extent/t/s/舍入模式)、输入单位(`world-unit`,抽象,不引入米制语义)、输入精度(精确十进制文本)、预期值(手推)、工具独立计算值、对比结果。

**RESEARCH ONLY** — 本目录任何数值都未被采纳进生产;等级标签与分带(`illustrative_bands_max_dim`)仅为研究示例,非任何契约内容。

**FIX1(schema v2,2026-11-30)**:① 舍入律修正为分段命题 R5-F1(Q ≥ 1 → 两模式 p* 恒 0;0 < Q < 1 → directed = nearest + [首位数字 ≥ 5]),新增边界 fixture N3-R-901…907,扫描从 990 例扩至 6930 例;② B3 探针/M_max 表不一致使 fixture 与进程退出状态失败,CV-13/14/15 钉定完整结果向量(`m_max_values`/`probe_results`/`probe_reasons`;非合法十进制探针 = reject + `parse_error:<code>` 理由);③ 每个双模式推导计算机检 `r5_relation` 分类。

## 文件

| 文件 | 内容 |
|---|---|
| `derivation-fixtures.json` | 语料本体(71 fixtures;含手推预期值、推导过程、不确定度、契约章节引用) |
| `verification-results.json` | C# 工具执行快照(逐 fixture 的 computed 值 + 对比结果;Windows/.NET 11.0.0 环境) |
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
