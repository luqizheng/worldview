# WP-DESIGN-EXTENT-N2-N3-FIXTURE-RESEARCH — 交付报告

**状态:READY FOR INDEPENDENT REVIEW**(本报告为 `research/extent-n2-n3-fixtures` 分支的历史交付记录)

> **FIX1 修订注记(2026-11-30,`research/extent-n2-n3-fix1` 分支)。**本报告正文按第一轮复审时的状态原样保留(历史记录,不回写)。其中受后续修订影响的结论以本注记为准:① §"关键研究发现"第 5 条的 **R5 舍入律命题已被分段修正**——"directed p* = nearest p* + [首位有效数字 ≥ 5]"仅在 0 < Q < 1 段成立,Q ≥ 1 时两模式 p* 恒为 0(反例:t = decimal.MaxValue、t = 50),见修正版研究总报告 §5.1(R5-F1)与 fixtures N3-R-901…907;② 其所引"990 例扫描"的适用范围限于 0 < Q < 1 段(该段内旧命题与修正律重合);③ B3 验证器假阳性已修复:探针/M_max 表不一致现在使 fixture 与进程退出状态失败。详细变更、复现证据与验证结果见 `docs/map-engine/research/extent-n2-n3/WP-DESIGN-EXTENT-N2-N3-FIX1-REPORT.md`。本文件其余部分不受影响。

(本报告不自行宣布复审通过;关闭确认权在独立复审与产品负责人。)

## 1. 工作包编号及目标

- 工作包:`WP-DESIGN-EXTENT-N2-N3-FIXTURE-RESEARCH`(plan.md §10 #10)
- 目标:建立可复现的 N2/N3 Fixture 研究证据;解释 Extent 在 Profile 推导中的实际作用(R1 §7 条件 2);研究舍入模式与精度边界;识别现有契约未定义的数学规则与表达不一致并登记 Open Decision。
- 性质:**只研究,不采纳**。无数值进入生产路径;契约零修改。

## 2. 基线 SHA

- 基线分支:`design/extent-scene-contracts` @ `d969854`(R1 复审目标 HEAD,与 `origin` 一致)
- P1-1 修复:`fix/extent-empty-map-readoption` @ `7058005`(修复)+ `5722443`(关闭交付报告);P1-1 独立复审已关闭(任务书确认)
- **研究基线 HEAD:`572244319ce2d4a0f87dad3e1031d85cff4db01c`**(`5722443`,即 P1-1 关闭交付报告提交)
- 执行前已 fetch 并核对远端;工作区 4 个既有未跟踪用户文件(`.workbuddy/`、`crash-stderr.log`、`desktop-run-stderr.log`、`DESIGN-EXTENT-DECISIONS-01-DELIVERY.md`)原样保留、未提交

## 3. 最终 HEAD

- 分支:`research/extent-n2-n3-fixtures`(自 `5722443` 建立)
- 提交序列:`4df3a83`(plan.md §10 #10 → In Progress)→ `5efc113`→amend(fixtures + tools)→ 本交付报告为分支末提交(报告自身不含自身 SHA)
- master 未动;未创建/合并任何 PR;无 force push

## 4. 文件变更清单

| 文件 | 变更 | 说明 |
|---|---|---|
| `plan.md` | §10 #10 状态 `PENDING` → `In Progress`(含工作包 ID/分支/日期/范围/非目标/门禁) | R1 §7 条件 4;仅此一行,其他计划项零改动 |
| `docs/map-engine/research/extent-n2-n3/EXTENT-N2-N3-FIXTURE-RESEARCH.md` | 新增 | 研究总报告(N2/N3 结论、5 项命题/定理、候选模型比较、反例、建议) |
| `docs/map-engine/research/extent-n2-n3/EXTENT-N2-N3-OPEN-DECISIONS.md` | 新增 | 8 项 Open Decision(OD-N2-1…4、OD-N3-1…4) |
| `docs/map-engine/research/extent-n2-n3/fixtures/derivation-fixtures.json` | 新增 | 64-fixture 语料(手推预期 + 推导过程 + 不确定度 + 契约章节引用) |
| `docs/map-engine/research/extent-n2-n3/fixtures/verification-results.json` | 新增 | C# 工具执行快照(逐 fixture computed + 对比) |
| `docs/map-engine/research/extent-n2-n3/fixtures/VERIFICATION-REPORT.md` | 新增 | 人读验证报告(64/64) |
| `docs/map-engine/research/extent-n2-n3/fixtures/README.md` | 新增 | 覆盖矩阵(工作包 §5 十类对照)与执行说明 |
| `docs/map-engine/research/extent-n2-n3/tools/extent-n2-n3-research/{Program.cs,.csproj}` + `tools/.gitignore` | 新增 | C# 精确推导工具(BigInteger,决策路径零浮点;独立 console 工程,**不入解决方案、无生产引用**;契约向量失败 exit 2) |
| `docs/map-engine/research/extent-n2-n3/tools/cross-check-python/cross_check.py` | 新增 | Python 第二独立实现(纯整数交叉验证) |
| `docs/map-engine/research/extent-n2-n3/tools/README.md` | 新增 | 运行说明、环境记录、实现约束 |

**未触碰**:`WorldView/` 全部生产代码与测试、`DESIGN-EXTENT-contract-v0.1.md`、`DESIGN-SCENE-contract-v0.1.md`、`docs/architecture/**`(实证:`git diff 5722443..HEAD --stat -- WorldView/ docs/architecture/ docs/map-engine/DESIGN-EXTENT-contract-v0.1.md docs/map-engine/DESIGN-SCENE-contract-v0.1.md` 为空)。

## 5. Fixture 数量与覆盖类别

- **64 个** fixtures;执行 **64/64 PASS,契约锚定向量 0 失败**。
- 覆盖工作包 §5 十类全部:正常 6、极小 4、极大 3、临界(舍入剃刀)5、非正方形 1、极端比例 4、精度边界 7、退化 10、稳定性 1、单调性 2;另含契约锚定向量 15(X1–X6、NUM-1/3/4、Gate Q1/Q2、B1/B2、B4′ 边界、M_max 表)与等级候选分类 6(含阈值两侧夹逼与"无契约依据"记录)。
- 每 fixture 记录:fixture_id、输入 Extent、输入单位(world-unit 抽象)、输入精度(精确十进制文本)、预期值、候选 s/t、舍入模式、推导过程、验证结果、不确定度、契约章节。

## 6. 执行命令与结果

执行目录与命令(Windows 10.0.26300 x64;.NET SDK 11.0.100;Python 3.15.2):

```
cd docs/map-engine/research/extent-n2-n3/tools/extent-n2-n3-research
dotnet run -- <repo>/docs/map-engine/research/extent-n2-n3/fixtures/derivation-fixtures.json \
              <repo>/docs/map-engine/research/extent-n2-n3/fixtures
# → total: 64  pass: 64  fail: 0  contract-vector failures: 0(exit 0)

cd docs/map-engine/research/extent-n2-n3
python -I tools/cross-check-python/cross_check.py \
  fixtures/derivation-fixtures.json fixtures/verification-results.json
# → python cross-check: 39 comparisons, 0 disagreements(exit 0)
```

- 构建零警告(`TreatWarningsAsErrors=true`)。
- 双实现一致:C#(System.Decimal 仅作 oracle)与 Python(纯整数)对全部可推导 p*(含 56 点单调性扫描、990 例首数字律)逐值一致。
- **macOS 未执行**(本会话不可达)——契约 §8.7 双平台门的缺口,登记为 OD-N3-4。

## 7. 数值是否进入生产路径

**否。** 三重证明:
1. `git diff 5722443..HEAD -- WorldView/` 为空(生产代码与测试零字节变化);
2. 研究工具为独立 console 工程,不在 `WorldView` 解决方案内、零工程引用、不被 CI 发现;
3. 契约文件零改动(见 §8)。

## 8. 契约是否被修改

**否(连非规范性说明也未写入)。** `DESIGN-EXTENT-contract-v0.1.md` 保持 r9 原文(blob `20dda76` / SHA-256 `14c822e0…7015` 不变)。所有对契约的修订建议(§5.7 规则 3 措辞、验证器规则、可行性门)全部以 Open Decision 形式登记于 `EXTENT-N2-N3-OPEN-DECISIONS.md`,等独立复审与产品裁决。

## 9. 核心研究结论(详情见总报告 §4–§5)

1. **R1-A 独立性定理**:p* 及全部 Profile 数值字段由 `(t, 舍入模式组)` 唯一决定;Extent 幅值不进入推导(R1 §7 条件 2 的正式回答)。
2. **R2 可行域**:Extent 幅值的真实入口是可行性下界 `t ≥ 10·u·M`(精确整数形式);违反则"采纳成功、声明范围内合法内容发布被拒"(fixtures N2-M-203/N2-R-504);该检查现契约未规定 → OD-N2-4。
3. **R3 B3 从属定理**:可行性下界成立时 B3 自动成立(裕度 ≈1.76×10^12)→ 一项检查覆盖两个界。
4. **R4 等级映射**:契约中不存在(四档是 ME-01-04 工作范围非地图类型);候选模型 L0/L1/L2/L3 全部比较在案(N2-L-905 剃刀、N2-R-505 度量分歧)→ OD-N2-1/2。
5. **R5 舍入律**:directed p* = nearest p* + [首位有效数字 ≥ 5](990 载体零违反);B1 ⇔ Q=5·10^-j;nearest 组恒不劣 → OD-N3-1。
6. **R7 t 值域完整特征化**:合法 t = {sT ≤ 27} ∪ {sT=28 ∧ 10|nT};最小可实现 t = 10^-27(p*=28);下界是载体约束非幅值阈值 → OD-N3-3。
7. **R6**:p* 对 t 单调不增、载体/顺序无关、纯函数确定(56 点扫描 + 1000 次稳定性)。

## 10. Open Decisions

8 项,见 `EXTENT-N2-N3-OPEN-DECISIONS.md`:OD-N2-1(等级模型)、OD-N2-2(分类度量,条件性)、OD-N2-3(t–s 关系)、OD-N2-4(可行性门 + §5.7 措辞协调)、OD-N3-1(舍入模式与 tie-break)、OD-N3-2(每等级数值表 = sign-off 形态)、OD-N3-3(t 下界表述)、OD-N3-4(macOS 证据)。

## 11. 开发过程失败与修正(如实记录)

首轮执行 6 处 FAIL,全部定位并闭环:10 个 fixture 的 B1 预期基于错误直觉(工具按契约定义拒绝后,重推沉淀为 R5 定律)、CV-09/CV-12 的十进制文本尾零计数笔误、N2-P-604 拒绝原因名、N2-P-606 的 Q 值笔误、N3-M-802 锚点笔误(1E-1→p*=2,被扫描序列否证)、工具侧 2 处缺陷(sweep 锚点读取位置、合成 Q 合法性旁路)。修正后 64/64 + Python 0 分歧。过程证明"预期与计算分离"的校验闭环有效。

## 12. 已知限制与风险

- macOS 证据缺失(OD-N3-4);数学结论平台无关(精确整数),但 §8.7 门在采纳前仍需双平台执行。
- 等级分带与 t–s 关系数值均为示例;任何被采纳的数值都须经 OD 裁决 + 产品 sign-off。
- 本机 MTP 管道既有故障不影响本研究(研究工具为普通 console,不经 MTP);生产测试套件未运行(生产代码零改动,以 git diff 为证)。

## 13. 后续建议

1. 独立复审本研究(对账 R1 §7 四条件;复核 §4/§5 命题与 fixture 一致性)。
2. 复审通过后按 OD-N2-1 → OD-N2-4 → OD-N2-3 → OD-N3-1 → OD-N3-2 顺序裁决;OD-N2-2 条件触发;OD-N3-3 随 profile-adoption 包落地。
3. 下一 macOS 验证轮执行同一语料(工具自包含,成本≈0)。
4. WP-40-B1 维持冻结;profile-adoption 包的启动以 OD 裁决 + N2/N3 sign-off 为前置。

---

**最终状态:`READY FOR INDEPENDENT REVIEW`**
