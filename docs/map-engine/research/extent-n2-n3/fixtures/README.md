# WP-DESIGN-EXTENT-N2-N3-FIXTURE-RESEARCH — fixtures

`derivation-fixtures.json` 是本工作包的 Derivation Fixture 语料(64 个),由 `tools/extent-n2-n3-research` 执行,逐 fixture 记录:fixture_id、输入(Extent/t/s/舍入模式)、输入单位(`world-unit`,抽象,不引入米制语义)、输入精度(精确十进制文本)、预期值(手推)、工具独立计算值、对比结果。

**RESEARCH ONLY** — 本目录任何数值都未被采纳进生产;等级标签与分带(`illustrative_bands_max_dim`)仅为研究示例,非任何契约内容。

## 文件

| 文件 | 内容 |
|---|---|
| `derivation-fixtures.json` | 语料本体(64 fixtures;含手推预期值、推导过程、不确定度、契约章节引用) |
| `verification-results.json` | C# 工具执行快照(逐 fixture 的 computed 值 + 对比结果;Windows/.NET 11.0.0 环境) |
| `VERIFICATION-REPORT.md` | 人读验证报告(汇总 + 失败详述;本次为全绿) |

## 覆盖矩阵(工作包 §5 十类全覆盖)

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
| 单调性 | `monotonicity` | 2 | N3-M-802(56 点 t 扫描 + 6 锚点)、N3-M-803(990 例首数字律) |
| 契约锚定向量(自检) | `contract-vector`(+synthetic) | 15 | CV-01…15(X1–X6、NUM-1/3/4、B1/B2、Gate Q1/Q2、B4′ 边界 900719925474099.2/.3、M_max 表) |
| 等级候选分类 | `level-candidate` | 6 | N2-L-901…906(示例分带 + 阈值两侧夹逼 + 无契约依据记录) |

## 执行结果(2026-11-30,Windows)

- C# 工具:**64/64 PASS,契约向量 0 失败**(任何 CV 失败都会使工具以 exit 2 拒绝继续)
- Python 独立第二实现:**39 项比较,0 分歧**(全部 p*、56 点扫描、990 例首数字律)
- 详见 `VERIFICATION-REPORT.md` 与主报告 §6

## 不确定度标注惯例

- `uncertainty: "none — contract-pinned"`:预期值由契约原样钉定(CV 组)
- `uncertainty: "illustrative s; derivation exact"`:s/等级标签为示例,但 Q/p*/可行域推导为精确数学事实
- `candidate: true`(等级组):分带本身为研究示例,结论是"无契约依据"而非分带数值
