# WP-DESIGN-EXTENT-N2-N3-FIXTURE-RESEARCH — tools

研究执行工具。**隔离纪律(工作包 §6):三个工具都不进入 WorldView 解决方案、不引用任何生产项目、不被生产构建/测试/CI 发现;研究数值不进任何生产路径。**

| 工具 | 语言 | 作用 |
|---|---|---|
| `extent-n2-n3-research/` | C# / .NET 11(独立 console 工程) | 实现 DESIGN-EXTENT r9 §8.3 精确推导模型(BigInteger 整数,决策路径零浮点;System.Decimal 仅作交叉验证 oracle),执行 `fixtures/derivation-fixtures.json` 全语料,先复现全部契约锚定向量(X1–X6、NUM-1/3/4、Gate Q1/Q2、B1/B2),再校验全部研究 fixtures,输出 `fixtures/verification-results.json`。**FIX1**:B3 探针/M_max 表任何不一致使当前 fixture 失败并传播到进程退出状态;每个双模式推导计算机检 `r5_relation` 分类(FIX1 分段律,越界 = `R5_LAW_VIOLATION`);分段律扫描扩至 6930 例(Q ≥ 1 与 Q < 1 两段) |
| `cross-check-python/cross_check.py` | Python 3(纯整数) | **第二独立实现**:从头重算全部可推导 p*(含单调性扫描与 FIX1 分段律 6930 例全扫)、B3/B4 探针与 M_max 表全结果向量、`r5_relation` 分类,与 C# 工具的 `verification-results.json` 逐值比对;**不读取 C# 结果作为自己的预期答案**(两实现独立计算后再比较)。`--negative-b3`:内存中故意破坏 B3 预期值并验证本比较器检测到(失败行为证据) |
| `negative-selftest.py` | Python 3 驱动 | **FIX1 §4.4 负向自检**:把官方语料**复制到临时目录**后故意破坏(CV-14 M_max 行 / CV-14 探针预期 / CV-15 探针预期),以子进程运行真实工具二进制,要求:每次变异 exit ≠ 0(契约向量变异 exit 2)、FAIL 归因到被变异的 fixture(解析 results JSON 断言,不靠日志观察)、纯净官方语料 exit 0 全过。官方 fixture 全程只读 |

## 运行(Windows 实证环境;macOS 属 §8.7 后续门禁,本次未执行)

```bash
# 0) 构建
cd docs/map-engine/research/extent-n2-n3/tools/extent-n2-n3-research
dotnet build

# 1) C# 主工具(exit 0 = 71/71 全过;任一契约向量失败 exit 2;其余失败 exit 1)
dotnet exec bin/Debug/net11.0/ExtentN2N3Research.dll \
  <绝对路径>/fixtures/derivation-fixtures.json <绝对路径>/fixtures

# 2) Python 交叉验证(exit 0 = 0 分歧;--negative-b3 追加 B3 负向自检)
cd docs/map-engine/research/extent-n2-n3
python -I tools/cross-check-python/cross_check.py \
  fixtures/derivation-fixtures.json fixtures/verification-results.json

# 3) B3 验证器负向自检(exit 0 = 全部变异被检出且纯净运行全绿)
python -I tools/negative-selftest.py \
  tools/extent-n2-n3-research/bin/Debug/net11.0/ExtentN2N3Research.dll
```

## 环境(本次实证记录)

- Windows 10.0.26300 x64,.NET SDK 11.0.100(runtime .NET 11.0.0),`TreatWarningsAsErrors` 构建零警告
- Python 3.15.2(`-I` isolated 模式)
- 结果快照已提交:`fixtures/verification-results.json`(71 fixtures,PASS 71 / FAIL 0 / 契约向量失败 0;FIX1 快照含 `r5_relation`、`m_max_values`、`probe_results`、`probe_reasons`)

## 关键实现约束(与契约一致)

1. 决策路径只有 `System.Numerics.BigInteger` 整数运算;无 `Math.Log10`、无任何浮点(契约 §11 不变量 11)。
2. `Q = t/10` 按精确有理数处理,规范化后才做 Gate Q1(尺度 ≤ 28、系数 ≤ 2^96−1),无截断/饱和。
3. `p*` 为精确整数循环 `min{p ≥ 0 : c·10^p ≥ 10^sQ}`(nearest:c=2nQ;directed:c=nQ);Gate Q2 防御性拒绝 p* > 28(仅合成用例可达,定理 §17.2.2)。
4. System.Decimal 交叉验证:每个可解析输入 `decimal.Parse`(NumberStyles.Float, InvariantCulture)必须与本地解析器**接受性一致且值相等**,任何分歧立即失败。
5. B3/B4′/可行域比较全部为精确整数形式(见主报告 §5.4/§5.5),`Q·2^53` 从不物化为值。
6. **FIX1 探针结果词表**:probe 结果只有 `accept` / `reject`;不是合法十进制的探针输入在任何 p 下都不可表示 → `reject`,原因记 `parse_error:<code>`(理由保留在 `probe_reasons` 向量中,预期可钉定到理由级)。
7. **FIX1 失败传播**:B3 探针不一致、M_max 表行不一致、B4 探针不一致一律写入 fixture 失败列表 → fixture FAIL → 进程 exit 1(契约向量 exit 2)。不允许"只记标志不改失败状态"。
