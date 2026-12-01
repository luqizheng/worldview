# WP-DESIGN-EXTENT-N2-N3-FIXTURE-RESEARCH + WP-DESIGN-EXTENT-N2-N3-SIGNOFF-01 — tools

研究执行工具。**隔离纪律(工作包 §6 / SIGNOFF-01 §7):全部工具都不进入 WorldView 解决方案、不引用任何生产项目、不被生产构建/测试/生产 CI 发现;研究/签核数值不进任何生产路径。SIGNOFF-01 只增加一个聚焦的 GitHub Actions 研究证据 workflow(`.github/workflows/extent-n2-n3-signoff-ci.yml`),不改动生产 `dotnet-ci.yml`。**

| 工具 | 语言 | 作用 |
|---|---|---|
| `extent-n2-n3-research/` | C# / .NET 11(独立 console 工程) | 实现 DESIGN-EXTENT r9 §8.3 精确推导模型(BigInteger 整数,决策路径零浮点;System.Decimal 仅作交叉验证 oracle),执行 `fixtures/derivation-fixtures.json` 全语料,先复现全部契约锚定向量(X1–X6、NUM-1/3/4、Gate Q1/Q2、B1/B2),再校验全部研究 fixtures,输出 `verification-results.json`(可选第 3 参指定结果文件名,避免两语料互相覆盖)。**FIX1**:B3 探针/M_max 表任何不一致使当前 fixture 失败并传播到进程退出状态;每个双模式推导计算机检 `r5_relation` 分类;分段律扫描 6930 例。**SIGNOFF-01 新增 `product-signoff` kind**:执行 `fixtures/product-signoff-fixtures.json` 产品决策语料,实现作者输入链 s → 精确半值 t=s/2(载体检查)→ Q=t/10(Gate Q1)→ p*(nearest/ToEven,Gate Q2)→ token `decimal-fixed/<p*>`,Extent 采纳米门 `t ≥ 10·u·M`(等号接受,fail-closed,精确整数交叉相乘),ToEven 坐标量化器、token/舍入词表、B3/B4′ 发布探针;输出 `product-signoff-results.json`。**SIGNOFF-01-FIX1**:Extent 对成功 Adoption **必填**(缺失 `extent_missing`、null/非对象/边值类型错误 `extent_invalid` —— 修复前缺失会静默跳过能力门、null 会使进程崩溃),矩形有效性(契约 §5.1:MinX < MaxX、MinY < MaxY;反向 `extent_inverted`、零宽/零高 `extent_degenerate`)在 M 与能力门**之前**强制;OD-N3-3 注释更正为登记簿语义(t 规范化 scale ≤ 27,载体 scale ≤ 28 不充分)。**SIGNOFF-01-FIX2 R1**:product-signoff 路径五处 JSON 值类型守卫(先查类型再取字符串)——`s` 主输入/`s_variants` 变体非字符串 → `s_invalid`,`rounding_mode_token` 非字符串 → `rounding_mode_invalid`(显式 null ≠ 属性缺失,缺失走默认 ToEven),token/rounding 探针值非字符串 → reject;修复前这些输入使进程未处理异常崩溃(NullReferenceException/InvalidOperationException);研究语料路径零改动。**R2**:token 词法严格 ASCII `[0-9]`(C# 原实现已严格,注释补依据;Python 侧 `str.isdigit()`/`int()` 接受 Unicode 十进制数字的缺陷已按同一规则修复) |
| `cross-check-python/cross_check.py` | Python 3(纯整数) | 研究语料**第二独立实现**:从头重算全部可推导 p*(含单调性扫描与分段律 6930 例全扫)、B3/B4 探针与 M_max 表全结果向量、`r5_relation` 分类,与 C# 工具的 `verification-results.json` 逐值比对;**不读取 C# 结果作为自己的预期答案**。`--negative-b3`:内存中故意破坏 B3 预期值并验证本比较器检测到 |
| `cross-check-python/product_cross_check.py` | Python 3(纯整数) | **SIGNOFF-01 产品语料第二独立实现**:从原始 fixture 输入独立重导 s→t→Q→p*→token→Extent 门→量化/词表/发布探针全链,先逐字段比对 fixture 手推预期值,再与 C# 工具的 `product-signoff-results.json` 逐字段交叉比对;**不读取 C# 结果作为自己的预期答案**。`--negative`:内存中破坏 8 类预期值(t/token/extent 门/rejection code/FIX1 删除 Extent/**FIX2 s=null/rounding=null/Unicode token 探针**)并验证检测 |
| `negative-selftest.py` | Python 3 驱动 | 研究语料负向自检(FIX1 §4.4):临时副本变异(CV-14/CV-15),子进程运行真实二进制,要求 exit ≠ 0、FAIL 归因到被变异 fixture、纯净语料 exit 0 全过;官方 fixture 全程只读 |
| `product-negative-selftest.py` | Python 3 驱动 | **SIGNOFF-01 §6 产品语料负向自检**:23 个真实变异(改 t / 改 Q / 改 p* / 改 token / Extent 等号 accept→reject / 拒绝 reject→accept / 改 typed rejection code / 改 Extent 源边使门翻转 / 破坏 ToEven tie 预期×2 / **FIX1:删除 Extent / Extent 改 inverted / Extent 改 degenerate** / **FIX2:s 改 null·number·boolean·object·array / rounding_mode_token 改 null·number·object / Unicode 数字 token 探针追加与源改**)+ 1 个控制变异(信息字段,必须保持全绿),要求每次真实变异 exit ≠ 0 且 FAIL 归因到被变异 fixture;两语料纯净运行 exit 0;SHA-256 验证官方语料逐字节未变 |
| `ci-evidence-summary.py` | Python 3 | CI 单元证据汇总:环境(OS/arch/SDK/Python/configuration)、commit SHA、语料 SHA-256、两套件 pass/fail 计数 → `evidence/summary.json` |

## 运行(Windows 实证;macOS 由 SIGNOFF-01 CI 矩阵执行,见下)

```bash
# 0) 构建(0 警告;csproj TreatWarningsAsErrors)
cd docs/map-engine/research/extent-n2-n3/tools/extent-n2-n3-research
dotnet build
# Release 版(负向自检须按 configuration 用匹配二进制)
dotnet build -c Release

# 1) C# 主工具 — 研究语料(exit 0 = 71/71;契约向量失败 exit 2;其余失败 exit 1)
cd docs/map-engine/research/extent-n2-n3
dotnet exec tools/extent-n2-n3-research/bin/Debug/net11.0/ExtentN2N3Research.dll \
  fixtures/derivation-fixtures.json <输出目录>

# 2) C# 主工具 — 产品决策语料(SIGNOFF-01;exit 0 = 46/46,FIX2 后)
dotnet exec tools/extent-n2-n3-research/bin/Debug/net11.0/ExtentN2N3Research.dll \
  fixtures/product-signoff-fixtures.json <输出目录> product-signoff-results.json

# 3) Python 交叉验证(exit 0 = 0 分歧)
python -I tools/cross-check-python/cross_check.py \
  fixtures/derivation-fixtures.json fixtures/verification-results.json
python -I tools/cross-check-python/product_cross_check.py \
  fixtures/product-signoff-fixtures.json fixtures/product-signoff-results.json
# 可选:--negative-b3 / --negative 追加内存破坏自检

# 4) 负向自检(exit 0 = 全部变异被检出且纯净运行全绿;按 configuration 换 DLL 路径)
python -I tools/negative-selftest.py \
  tools/extent-n2-n3-research/bin/Debug/net11.0/ExtentN2N3Research.dll
python -I tools/product-negative-selftest.py \
  tools/extent-n2-n3-research/bin/Debug/net11.0/ExtentN2N3Research.dll Debug
```

## CI(SIGNOFF-01 §7)

`.github/workflows/extent-n2-n3-signoff-ci.yml`:矩阵 `windows-latest` / `macos-latest` × `Debug` / `Release`,每格执行:钉版 .NET SDK(global.json 的 11.0.100)+ 钉版 Python(3.13)→ 警告即错构建 → 研究语料 71 fixtures → 产品语料 46 fixtures(FIX2 后;FIX1 后 41)→ 两个 Python 独立交叉验证 → 两个负向自检(匹配 configuration 的二进制)→ 上传工件(机器可读 results JSON、人读日志、`summary.json` 环境/SHA/计数)。触发:push 到 `design/extent-n2-n3-product-decisions` / `research/extent-n2-n3-signoff-01`、指向 product-decisions 分支的 PR、手动 dispatch。

## 环境(本次实证记录)

- Windows 10.0.26300 x64,.NET SDK 11.0.100(runtime .NET 11.0.0),`TreatWarningsAsErrors` 构建零警告
- Python 3.15.2(`-I` isolated 模式;CI 钉 3.13,两实现仅用 stdlib,≥3.9 兼容)
- 研究快照:`fixtures/verification-results.json`(71 fixtures,PASS 71 / FAIL 0 / 契约向量失败 0;扩展后逐字节不变——已 diff 验证)
- 产品快照:`fixtures/product-signoff-results.json`(46 fixtures,PASS 46 / FAIL 0,FIX2 后;Windows Debug;跨平台 Debug/Release 证据见 CI 工件)

## 关键实现约束(与契约一致)

1. 决策路径只有 `System.Numerics.BigInteger` 整数运算;无 `Math.Log10`、无任何浮点(契约 §11 不变量 11)。
2. `Q = t/10` 按精确有理数处理,规范化后才做 Gate Q1(尺度 ≤ 28、系数 ≤ 2^96−1),无截断/饱和。
3. `p*` 为精确整数循环 `min{p ≥ 0 : c·10^p ≥ 10^sQ}`(nearest:c=2nQ;directed:c=nQ);Gate Q2 防御性拒绝 p* > 28(仅合成用例可达,定理 §17.2.2)。
4. System.Decimal 交叉验证:每个可解析输入 `decimal.Parse`(NumberStyles.Float, InvariantCulture)必须与本地解析器**接受性一致且值相等**,任何分歧立即失败。
5. B3/B4′/可行域比较全部为精确整数形式(见主报告 §5.4/§5.5),`Q·2^53` 从不物化为值。
6. **FIX1 探针结果词表**:probe 结果只有 `accept` / `reject`;不是合法十进制的探针输入在任何 p 下都不可表示 → `reject`,原因记 `parse_error:<code>`(理由保留在 `probe_reasons` 向量中,预期可钉定到理由级)。
7. **FIX1 失败传播**:B3 探针不一致、M_max 表行不一致、B4 探针不一致一律写入 fixture 失败列表 → fixture FAIL → 进程 exit 1(契约向量 exit 2)。不允许"只记标志不改失败状态"。
