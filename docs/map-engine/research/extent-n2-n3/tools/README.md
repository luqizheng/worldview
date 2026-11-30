# WP-DESIGN-EXTENT-N2-N3-FIXTURE-RESEARCH — tools

研究执行工具。**隔离纪律(工作包 §6):两个工具都不进入 WorldView 解决方案、不引用任何生产项目、不被生产构建/测试/CI 发现;研究数值不进任何生产路径。**

| 工具 | 语言 | 作用 |
|---|---|---|
| `extent-n2-n3-research/` | C# / .NET 11(独立 console 工程) | 实现 DESIGN-EXTENT r9 §8.3 精确推导模型(BigInteger 整数,决策路径零浮点;System.Decimal 仅作交叉验证 oracle),执行 `fixtures/derivation-fixtures.json` 全语料,先复现全部契约锚定向量(X1–X6、NUM-1/3/4、Gate Q1/Q2、B1/B2),再校验全部研究 fixtures,输出 `fixtures/verification-results.json` |
| `cross-check-python/cross_check.py` | Python 3(纯整数) | **第二独立实现**:从头重算全部可推导 p*(含单调性扫描与首数字律全扫描),与 C# 工具的 `verification-results.json` 逐值比对。两实现一致 = "公式可独立复算"证据 |

## 运行(Windows 实证环境;macOS 属 §8.7 后续门禁,本次未执行)

```bash
# 1) C# 主工具(exit 0 = 64/64 全过;契约向量失败时 exit 2 并拒绝继续)
cd docs/map-engine/research/extent-n2-n3/tools/extent-n2-n3-research
dotnet run -- <绝对路径>/fixtures/derivation-fixtures.json <绝对路径>/fixtures

# 2) Python 交叉验证(exit 0 = 0 分歧)
cd docs/map-engine/research/extent-n2-n3
python -I tools/cross-check-python/cross_check.py \
  fixtures/derivation-fixtures.json fixtures/verification-results.json
```

## 环境(本次实证记录)

- Windows 10.0.26300 x64,.NET SDK 11.0.100(runtime .NET 11.0.0),`TreatWarningsAsErrors` 构建零警告
- Python 3.15.2(`-I` isolated 模式)
- 结果快照已提交:`fixtures/verification-results.json`(64 fixtures,PASS 64 / FAIL 0 / 契约向量失败 0)

## 关键实现约束(与契约一致)

1. 决策路径只有 `System.Numerics.BigInteger` 整数运算;无 `Math.Log10`、无任何浮点(契约 §11 不变量 11)。
2. `Q = t/10` 按精确有理数处理,规范化后才做 Gate Q1(尺度 ≤ 28、系数 ≤ 2^96−1),无截断/饱和。
3. `p*` 为精确整数循环 `min{p ≥ 0 : c·10^p ≥ 10^sQ}`(nearest:c=2nQ;directed:c=nQ);Gate Q2 防御性拒绝 p* > 28(仅合成用例可达,定理 §17.2.2)。
4. System.Decimal 交叉验证:每个可解析输入 `decimal.Parse`(NumberStyles.Float, InvariantCulture)必须与本地解析器**接受性一致且值相等**,任何分歧立即失败。
5. B3/B4′/可行域比较全部为精确整数形式(见主报告 §5.4/§5.5),`Q·2^53` 从不物化为值。
