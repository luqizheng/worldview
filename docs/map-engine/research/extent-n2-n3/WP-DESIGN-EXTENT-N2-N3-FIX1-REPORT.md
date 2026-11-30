# WP-DESIGN-EXTENT-N2-N3-FIX1 — 交付报告(N2/N3 研究缺陷修复)

- Work package: `WP-DESIGN-EXTENT-N2-N3-FIX1`(基线:`WP-DESIGN-EXTENT-N2-N3-FIXTURE-RESEARCH` 第一轮独立复审结论)
- 状态:**READY FOR INDEPENDENT REVIEW**
- 性质:**只修复研究材料、研究工具与验证体系**。生产代码、正式 EXTENT/SCENE 契约、数据库 Schema/迁移、Profile Adoption 生产行为**零改动**(§14 实证);不采纳任何候选生产参数;八项 Open Decision 维持 Open;WP-40-B1 维持冻结。
- 日期:2026-11-30

---

## 1. 修复前完整 HEAD SHA

`0ce37003044f1eef842e901b8792d2b961878342`(远端 `origin/research/extent-n2-n3-fixtures` 最新完整 HEAD,执行前已 fetch 核对一致;亦为本地同名分支 HEAD)。

## 2. 修复后完整 HEAD SHA

本报告为分支末提交,不含自身 SHA;以本文件所在提交为准(提交信息:`docs(map-engine): FIX1 — segmented R5 law, B3 failure propagation, OD-N2-4 semantics`)。推送后可用 `git ls-remote origin refs/heads/research/extent-n2-n3-fix1` 核对。

## 3. 分支名称和推送状态

- 分支:`research/extent-n2-n3-fix1`,自远端 `research/extent-n2-n3-fixtures` HEAD `0ce3700` 建立(§2 执行前检查通过:基线、工作区、4 个未跟踪用户文件与预期一致,原样保留、未提交、未清理)。
- 推送:已推送至 `origin/research/extent-n2-n3-fix1`(独立分支;不合并 PR、不动 master)。
- 工作区既有未跟踪文件(`.workbuddy/`、`crash-stderr.log`、`desktop-run-stderr.log`、`docs/map-engine/DESIGN-EXTENT-DECISIONS-01-DELIVERY.md`)零改动。

## 4. 完整变更文件清单

| 文件 | 变更 | 内容 |
|---|---|---|
| `tools/extent-n2-n3-research/Program.cs` | 修改 | 修复二主体:`RunB3Probe`/`RunB4Probe` 探针与 M_max 不一致进入 fixture 失败列表并传播到退出状态;探针结果词表统一(`accept`/`reject` + `parse_error:<code>` 理由);输出 `m_max_values`/`probe_results`/`probe_reasons` 结果向量;修复一主体:`RunLeadingDigitLaw` 重写为分段律 6930 例全扫(横跨 Q ≥ 1 与 Q < 1);`FinishFromQ` 输出机检 `r5_relation` 分类(`ClassifyR5`,越界 = `R5_LAW_VIOLATION`);`JsonEq` 支持数组比较 |
| `tools/cross-check-python/cross_check.py` | 修改 | Python 独立验证扩展(§10 详述):B3/B4/M_max 全结果向量独立复算、分段律 6930 例独立复扫、`r5_relation` 独立复分类、`--negative-b3` 负向模式;Python 不读取 C# 结果作为自己的预期答案 |
| `tools/negative-selftest.py` | 新增 | §4.4 负向自检驱动(临时目录复制语料 + 故意变异 + 子进程真实 exit code + results JSON 归因断言;官方 fixture 全程只读) |
| `fixtures/derivation-fixtures.json` | 修改 | schema v1 → v2;CV-10 修订(反例 A 定版 + r5_relation);CV-13/14/15 钉定完整结果向量;N3-M-803 扩展为分段律(6930 例 + 三段计数);新增 N3-R-901…907 |
| `fixtures/verification-results.json` | 重新生成 | 71 fixtures 全过快照(含新结果向量与 r5_relation) |
| `fixtures/VERIFICATION-REPORT.md` | 重新生成 | 71/71 汇总 + 复现证据摘录 |
| `fixtures/README.md` | 修改 | 71-fixture 覆盖矩阵(+`rounding-law-boundary` 行)、FIX1 执行结果、schema v2 说明 |
| `EXTENT-N2-N3-FIXTURE-RESEARCH.md` | 修改 | §5.1 重写为 R5-F1 分段命题+完整证明;§4.2 增补 OD-N2-4 语义边界(A/B);§6 计数表;§7 增 FIX1 发现 5–7;§11 交付物清单;头部修订说明 |
| `EXTENT-N2-N3-OPEN-DECISIONS.md` | 修改 | OD-N2-4 增补"语义边界"块(A 不意味着 B;保持 Open);OD-N3-1 现有证据更新为分段律;头部修订说明 |
| `tools/README.md` | 修改 | 三工具说明 + 新运行命令(含负向自检)+ 新实现约束 6/7(探针词表、失败传播) |
| `docs/map-engine/WP-DESIGN-EXTENT-N2-N3-FIXTURE-RESEARCH-DELIVERY.md` | 修改 | 顶部增 FIX1 修订注记(正文原样保留为历史记录;点名受影响结论以注记为准) |
| `research/extent-n2-n3/WP-DESIGN-EXTENT-N2-N3-FIX1-REPORT.md` | 新增 | 本报告 |

`plan.md` 零改动(§10 #10 已为 In Progress,不重复修改,不动其他工作包状态)。

## 5. R5 反例复现结果(修复前工具,证据保留)

复现方式:临时语料(系统临时目录,不入库)+ 修复前二进制(`0ce3700` 构建产物)独立运行,工具 exit 0:

| 反例 | 输入 | Q | Q 首位数字 | nearest p* | directed p* | 旧命题预测 | 结果 |
|---|---|---|---|---|---|---|---|
| **A(CV-10 族)** | t = decimal.MaxValue = 79228162514264337593543950335 | 7922816251426433759354395033.5 = decimal.MaxValue/10 | **7** | 0 | 0 | directed = 0 + 1 = 1 | **命题为假** |
| **B** | t = 50 | 5 | **5** | 0 | 0 | directed = 0 + 1 = 1 | **命题为假** |

根因:旧命题的推导与 990 例扫描全部位于 0 < Q < 1 段(Q = d·10^-3 ∈ [0.01, 0.999));该段内 p ≥ 0 下确界不触底,而 Q ≥ 1 时两模式同时触底 p* = 0,首数字不再起作用。修复前已提交快照中 CV-10 本身就是活的反例(其 hand_derivation 里"consistent"的论证引用的正是被否证的旧命题,已随 §4 修订更正)。

## 6. 修正后的数学命题和证明摘要(R5-F1)

**分段命题**(研究报告 §5.1 全文):

| Q 范围 | nearest 与 directed 的关系 |
|---|---|
| Q ≥ 1 | 两者恒为 0(与 d 无关) |
| 0 < Q < 1,d ≥ 5 | directed = nearest + 1 |
| 0 < Q < 1,d ≤ 4 | directed = nearest |

另:B1 ⇔ Q = 5·10^−j(**j ≥ 1**;Q = 5·10^0 = 5 属 Q ≥ 1 段,B1 恒假——旧表述的隐含 j ≥ 1 已显式化)。

**证明摘要**(完整推导见研究报告 §5.1):
1. **Q ≥ 1 段**:Q ≥ 1 ⇔ nQ ≥ 10^sQ;directed 在 p=0 即满足 → p*_d = 0;nearest:2nQ ≥ 2·10^sQ > 10^sQ → p*_n = 0。两模式同时触及 p ≥ 0 下确界。
2. **0 < Q < 1 段**:写 Q = m·10^−j(m ∈ [1,10),j ≥ 1)。directed p*_d = j(p=j−1 需 m ≥ 10,假);nearest:2m·10^p ≥ 10^j 在 p = j−1 处成立 ⇔ m ≥ 5 ⇔ d ≥ 5(p = j−2 需 2m ≥ 100,假;j=1 时 p=−1 低于下确界),故 p*_n = j−1(d ≥ 5)或 j(d ≤ 4)。
3. **前提/域/边界**:t 为合法正 decimal;Q 过 Gate Q1(sQ ≤ 28、|nQ| ≤ 2^96−1);p ≥ 0 下确界;§17.2.2 定理(p* ≤ 28)保证终止;合法 t 值域(R7)两端均入证(10^-27 ↔ decimal.MaxValue)。
4. **Decimal 边界**:Q 最大合法值 = decimal.MaxValue/10(Gate Q1 系数恰在上界,CV-10/N3-R-904);溢出/超尺度输入在推导前被拒;全程精确整数算术,无 Decimal/浮点参与决策。
5. **机器校验**:工具对每个双模式推导输出 `r5_relation`(`both_zero_q_ge_1` / `directed_plus_1_q_below_1_d_ge_5` / `equal_q_below_1_d_le_4`;越界 = `R5_LAW_VIOLATION` → fixture 失败);分段律扫描 6930 例 + 7 个边界 fixture + Python 独立复扫。
6. **未通过缩小输入域维持旧结论**:合法 t 值域零改动;证据反而**扩入**此前未覆盖的 Q ≥ 1 区(5850 例 + 边界 fixture)。

## 7. 新增 Fixture 数量及覆盖范围(§3.4 清单对账)

新增 7 个(`rounding-law-boundary`,N3-R-901…907),语料 64 → **71**:

| §3.4 要求项 | Fixture | 内容 |
|---|---|---|
| Q = 1(t = 10) | N3-R-901 | 两 p* = 0;directed 侧精确等式 |
| Q = 5(t = 50) | N3-R-902 | 反例 B 定版(d=5,两 0) |
| Q > 1 | N3-R-903 | Q = 7.5(d=7,两 0;反例 A 族) |
| Q 接近 Decimal 最大可表示范围合法边界 | N3-R-904 | t = decimal.MaxValue/10(载体 (2^96−1,1))→ Q = decimal.MaxValue/100 = (2^96−1,2),Gate Q1 系数恰在上界,两 0 |
| Q = decimal.MaxValue/10 对应的最大合法 t 边界 | **CV-10(补齐)** | t = decimal.MaxValue → Q = decimal.MaxValue/10;d=7 两 0;expected 增钉 `r5_relation`,hand_derivation 更正为分段律论证 |
| 0 < Q < 1 且首位有效数字为 4 | N3-R-905 | Q = 0.04,两模式 p* = 2 相等 |
| 0 < Q < 1 且首位有效数字为 5 | N3-R-906 | Q = 0.051,directed = nearest + 1 |
| (加铺)Q=0.999 高尾数 | N3-R-907 | nearest 已触底 0、directed = 1,段内 j−1 行为 |

每个新 fixture 明确记录:输入、Q(q_text)、nearest p*、directed p*、B1/directed 边界旗标、首位数字、`r5_relation` 预期关系。C# 与 Python 双侧均覆盖(工具执行 + Python 独立复算逐 fixture 比对),非仅改 JSON。

## 8. C# 全量测试结果

```
命令 1:dotnet build(-v q,TreatWarningsAsErrors)
        → 0 警告 0 错误,exit 0
命令 2:dotnet exec …/ExtentN2N3Research.dll <绝对路径>/fixtures/derivation-fixtures.json <绝对路径>/fixtures
        → total: 71  pass: 71  fail: 0  contract-vector failures: 0,exit 0
```

复现对照组(修复前二进制):REPRO-A/B/FP-PROBE/FP-MMAX 4/4 PASS 且 **exit 0**(假阳性实证);同一复现语料在修复后二进制上:FP 两项 **FAIL、exit 1**,REPRO-A/B 数学结果不变(仍 PASS——推导计算本就正确,错的是命题与验证器)。

## 9. Python 全量测试结果

```
命令 3:python -I tools/cross-check-python/cross_check.py fixtures/derivation-fixtures.json fixtures/verification-results.json
        → 89 comparisons, 0 disagreements(law sweep: 6930 cases, 0 violations,
          segments Q>=1=5850 Q<1/d>=5=600 Q<1/d<=4=480),exit 0
命令 4:同上 + --negative-b3
        → 两处故意破坏的 B3 预期值均被检出,exit 0
```

Python 独立验证内容(§4.5 对账):B3 边界探针(独立 `b3_check`,含 parse-error ⇒ reject 词表)、M_max 表(独立十进制格式化)、CV-14、CV-15、B4 探针(CV-13,独立精确整数 B4′)、故意破坏 B3 预期值时的失败行为。**Python 不读取 C# 计算结果作为预期答案**:预期来自语料手推值,比对在"Python 独立计算 ↔ 手推值"与"Python 独立计算 ↔ C# 快照"两条链上分别进行。

## 10. 两套实现的交叉比较结果

- p* 双模式逐 fixture(CV-01…12、N2-*/N3-* 全部可推导项)+ 56 点单调性扫描 + `r5_relation` 逐 fixture 复分类:**89 项比较,0 分歧**。
- 分段律:两实现独立扫同一 6930 例域,**0 违反且三段计数逐项相等**(5850/600/480)。
- B3/B4/M_max 结果向量:`m_max_values`/`probe_results`/`probe_reasons` 三向量逐项相等(0 分歧)。

## 11. B3 缺陷复现证据(§4.1 对账)

缺陷机制(修复前 `RunB3Probe`):探针不一致只写旁路标志 `computed["probe_mismatch"] = true`、M_max 不一致只写 `m_max_mismatch = true`,`outcome` 保持 `derive`,而通用比较器只比较 expected 中存在的键 → fixture PASS、进程 exit 0。

三重证据:
1. **已提交快照中的活实例**(`verification-results.json` @`0ce3700`):CV-14 与 CV-15 均带 `probe_mismatch = true` 且 `pass = true`(探针 2 计算为 `parse_error:coefficient_overflow` / `parse_error:scale_exceeds_28`,与预期 `reject` 字符串不一致——正是被忽略的真实不一致)。
2. **独立复现**(修复前二进制,REPRO-FP-PROBE/FP-MMAX):故意写错的探针预期与 M_max 表行 → 两者 PASS、exit 0。
3. **修复后对照**:同一复现语料 → 两 fixture FAIL、exit 1,失败明细逐项输出。

## 12. B3 负向自检结果和非零退出码(§4.4 对账)

```
命令 5:python -I tools/negative-selftest.py …/ExtentN2N3Research.dll
        [cv14-mmax-row]       validator exit=2  FAILed fixtures=['CV-14']  attributed=True
        [cv14-probe-expected] validator exit=2  FAILed fixtures=['CV-14']  attributed=True
        [cv15-probe-expected] validator exit=2  FAILed fixtures=['CV-15']  attributed=True
        [pristine]            validator exit=0  pass=71/71
        SELFTEST-EXIT: 0(驱动自身);每次变异的验证器退出码均为非零(exit 2,契约向量致命码)
```

满足项:语料复制到临时目录(官方 fixture **全程未被修改**,强于"改后恢复");失败判定解析 results JSON 断言(`FAILed fixtures` 归因到被变异 fixture),**不依赖人工观察日志**;"再次运行确认正常通过"以纯净官方语料的 pristine 运行为对照(exit 0,71/71)。

## 13. OD-N2-4 语义澄清内容(§5 对账)

研究报告 §4.2 与 OPEN-DECISIONS OD-N2-4 同步增补**语义边界**块:
- **A. 数值覆盖能力保证**:`t ≥ 10·u·M` 可作为 Profile Adoption 的额外可行性检查,保证声明 Extent 矩形范围内坐标的数值表示能力。
- **B. 几何内容合法域(否定)**:Extent 不是几何内容的合法范围;现行契约明确允许几何对象位于 Extent 之外(§8.3 "never as a bound on content";R1 §7 option L 维持拒绝);内容发布仍由独立 B3/B4′ 逐坐标约束。
- **A 不意味着 B** 显式成立;不得借研究文档把 Extent 变成几何硬边界或引入与现行契约冲突的限制;**OD-N2-4 保持 Open**,A/B/C 候选的裁决权在产品负责人,本研究不替用户选择。

## 14. 生产代码、正式契约、Schema 是否保持零改动

- 生产代码(WorldView/ 各项目):**零改动**(本分支变更清单 §4 全部位于 `docs/map-engine/` 研究材料内)。
- 正式 EXTENT/SCENE 契约(r9/r*):**零改动**;grep 核对契约不含旧 R5 命题表述(NUM-2 的措辞与分段律不冲突),无需亦不允许修订。
- Schema、迁移脚本、Profile Adoption 生产行为:**零改动**;无任何候选数值/参数被采纳。
- 八项 Open Decision 维持 Open;WP-40-B1 维持冻结;plan.md 零改动。

## 15. macOS 验证情况 / GitHub CI 状态

- **macOS:未验证**(本会话执行环境为 Windows 10.0.26300 x64,macOS 不可达)。此为 OD-N3-4 既有登记的平台证据缺口,本轮未改变该状态;工具为自包含 console(零第三方依赖),跨平台成本 ≈ 0,留待下一 macOS 验证轮或临时 CI PR 惯例执行。**本报告不声称跨平台通过。**
- **GitHub CI:无**。本分支为研究分支,工具按隔离纪律不入解决方案、不被 CI 发现,本轮未创建 PR、未触发 CI;上述全部结果为本机 Windows 实测(命令与退出码见 §8/§9/§12),**不作为 CI 结果描述**。

## 16. 其他引用旧 R5 命题文档的核查(§7 项 7)

grep 全量核查后仅两处残留引用,均为有意保留:
1. 原始交付报告 `WP-DESIGN-EXTENT-N2-N3-FIXTURE-RESEARCH-DELIVERY.md` 第 88 行(历史记录,正文不回写;顶部 FIX1 修订注记已点名该条以注记为准并给出修正出处);
2. `Program.cs` 内新注释对 0 < Q < 1 段的局部陈述(与分段律一致,限定域正确)。
研究报告、OPEN-DECISIONS、fixtures、README、tools/README 内旧表述已全部修正或显式标注适用范围;无相互矛盾的活结论。

## 17. 遗留风险和后续建议

1. **macOS 证据(OD-N3-4,继承)**:下一 macOS 验证轮跑同一命令组(§8/§9/§12),归档输出。
2. **CV-10 族 hand_derivation 的历史性**:CV-04/06 等旧 fixture 的 hand_derivation 沿用旧命题措辞("Leading 5 → +1"等)——这些案例全部位于 0 < Q < 1 段,结论在修正律下不变,故未逐条改写;若复审要求全文统一措辞,可在下一轮批量更新(纯注释性,零数值变化)。
3. **`r5_relation` 的耦合面**:工具与 Python 各有一份 `ClassifyR5` 镜像实现,两实现将来若任一修改须同步(与 p* 循环同等的双实现维护义务)。
4. **后续裁决顺序不变**:独立复审本 FIX1 → OD-N2-1 → OD-N2-4(含 §13 语义边界一并裁决)→ OD-N2-3/OD-N3-1 → OD-N3-2;OD-N3-4 随平台验证轮关闭。
5. WP-40-B1 维持冻结;本研究不解冻任何门。

## 18. 验证命令与退出码总表(全部为本机 Windows 实测)

| # | 命令 | 退出码 | 结果 |
|---|---|---|---|
| 1 | `dotnet build`(研究工具) | 0 | 0 警告 0 错误 |
| 2 | `dotnet exec …ExtentN2N3Research.dll <fixtures> <out>` | 0 | 71/71 PASS,契约向量失败 0 |
| 3 | `python -I cross_check.py <fixtures> <results>` | 0 | 89 比较 0 分歧;6930 例分段律 0 违反 |
| 4 | 同 3 + `--negative-b3` | 0 | 两处故意破坏均被检出 |
| 5 | `python -I negative-selftest.py <dll>` | 0 | 3 处变异 → 验证器 exit 2 且归因正确;pristine exit 0(71/71) |
| 6 | 复现对照组(修复前二进制 × REPRO 语料) | 0 | 假阳性实证(§5/§11);修复后同语料 exit 1 |

---

**最终状态:READY FOR INDEPENDENT REVIEW**(全部强制验证通过;若复审否决任何一项,按流程回至 BLOCKED 并说明)。
