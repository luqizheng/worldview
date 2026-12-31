# PRA-05 500k 低缩放真实窗口证据与预算默认策略决策 v0.1

日期：2026-12-31
基线：`master` @ `8cb15b7e01e33d2a94e38abfe439d2c0b0e6b3ec`（本证据与真实窗口探针新增提交的父提交）

## 1. 结论与决策

**结论：保留“低缩放大图性能模式”默认关闭（运行时默认 identity full-detail）；用户显式开启时，冻结推荐默认预算为 50,000，保留 20,000 作为“更省性能”备选；策略版本 `pra05-overview-visible-set-v2` 与标签预留比例 10% 冻结。**

本次真实顶层窗口截图补上了 `docs/map-engine/PRA-05-500K-REAL-WINDOW-v0.1/artifacts/` 下 `formal-vectors-500k`、`zoom=0.05`、identity / 5,000 / 20,000 / 50,000 四组证据，但**不改变以下事实**：

- 500k 低缩放真实窗口路径仍不是实时（目标帧 16.7 ms 未达到；低缩放切换约 0.41–0.61 s，首次 Prepared 帧约 2.4–3.5 s）。
- 默认开启 50,000 的收益不足：尽管 50,000 相对 identity 只改变约 10.60% 客户端像素，视觉最接近 identity，但本组真实窗口测量中低缩放切换 612.7 ms 相比 identity 606.9 ms 几乎无优势，且原始候选从 275,738 抑制到 50,000 属于有损模式，因此继续 opt-in。
- 5,000 仅适合压力测试（与 identity 客户端像素差异 92.74%），不作为设置页选项。
- 本次仅冻结低缩放可见集策略/默认预算；`ChunkWidth`、缓存、Debounce 等其余 PRA-05 运行参数不在此决策中冻结。
- 真实窗口探针验证的是真实顶层 OS 窗口内的 `MapViewportControl → MapViewportBinding → ViewportPresentationRuntime` 渲染链路与系统截屏；它使用冻结的 `formal-vectors-500k` 内存夹具直接注入真实运行时，**不等同于完整 WorldView.Desktop 产品壳 + 设置页 + 500k `.wvproject` 磁盘包打开链路**。完整产品壳真实窗口打开与独立审查仍为后续事项。

## 2. 环境与真实窗口方法

| 项目 | 值 |
|---|---|
| 机器 | Intel Core i9-13900H，31.7 GB RAM，Windows NT 10.0.26300.0 |
| 显示 | 1536×960 桌面，系统缩放 125% |
| 构建 | Debug，Avalonia 12.1.6，Skia |
| 测试夹具 | `formal-vectors-500k`（500,000 对象，5,000 个标签来源/候选） |
| 相机 | center `(0, 0)`，`zoom = 0.05` |
| 窗口 | `MapViewportControl` 顶层 `Window`，逻辑 1120×640，125% 下客户端物理 1400×800；系统截图 1418×847（含标题栏/边框） |
| 运行时配置 | `PreparedViewportRuntimeConfig.BenchmarkCandidate`（512 chunk、4096 entries / 128 MiB cache、75 ms debounce、`pra05-overview-visible-set-v2`、10% 标签预留） |
| 截屏方式 | Windows DPI-aware `GetWindowRect` + `CopyFromScreen`，探针窗口置顶后截取完整窗口 |

探针入口：`WorldView/tests/WorldView.Pra05RealWindowProbe/Program.cs`。它直接将冻结夹具的 `SceneSnapshot` 作为内容源装配到真实 `ViewportPresentationRuntime`，再由真实 `MapViewportBinding` 和 `MapViewportControl` 在真实桌面窗口渲染；等待 Prepared 帧发布后执行系统级截屏。

## 3. 真实窗口测量结果

原始 JSON 在 `artifacts/probe-result-*.json`，日志在 `artifacts/probe-*.log`。

| 预算策略 | 源请求 `RequestScene` (ms) | 首 Prepared 帧累计 (ms) | 低缩放切换至 Prepared 帧 (ms) | `preparationMs` | `candidateQueryMs` | `drawBatchMs` | `selectionMs` | 绘制对象数 | Fragments | 候选 / 选中 / 抑制 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---|
| identity | 1884.4 | 3496.0 | 606.9 | 368.1 | 77.3 | 287.7 | 0 | 275,738 | 283,221 | 275,738 / 275,738 / 0 |
| 5,000 | 2085.0 | 2529.8 | 406.2 | 133.3 | 19.4 | 28.1 | 79.4 | 5,000 | 280 | 275,738 / 5,000 / 270,738 |
| 20,000 | 1878.8 | 2411.3 | 482.0 | 216.2 | 25.5 | 117.5 | 50.3 | 20,000 | 3,066 | 275,738 / 20,000 / 255,738 |
| 50,000 | 1903.0 | 2648.7 | 612.7 | 297.1 | 27.3 | 157.0 | 54.5 | 50,000 | 32,129 | 275,738 / 50,000 / 225,738 |

说明：`RequestScene` 是源场景装配+发布耗时；首 Prepared 帧累计包含源请求和首次后台 Prepared 准备；低缩放切换计时为 `SetCamera` 到下一 Prepared 快照发布，包含 75 ms debounce、后台准备和 UI 线程调度，因此大于 `preparationMs`。四组均真实发布 3 个快照版本并稳定停留在 `zoom=0.05`。

### 真实窗口截图与像素差异

客户端区域（裁剪窗口 chrome 后 1400×800）相对 identity 的任意 RGB 不同像素占比：

| 预算 | 相对 identity 不同像素占比 | 截图 |
|---|---:|---|
| identity | 0% | `artifacts/real-window-identity.png` |
| 5,000 | 92.74% | `artifacts/real-window-5000.png` |
| 20,000 | 27.17% | `artifacts/real-window-20000.png` |
| 50,000 | 10.60% | `artifacts/real-window-50000.png` |

观察：50,000 保留了接近 identity 的点密度与整体分布，仅约一成客户端像素不同；20,000 可见稀疏但仍保持布局；5,000 明显变稀且标签重排导致大面积像素差异（含标签位置变化），只可作为压力测试档。所有四组标签过滤均已生效，被抑制帧只绘制选中可见集的标签来源。

## 4. 预算默认策略决定

| 决策项 | 决定 |
|---|---|
| 运行时默认模式 | 保持 identity full-detail（低缩放大图性能模式默认关闭） |
| 用户开启性能模式后的推荐默认预算 | 冻结为 `50,000` |
| 备选预算 | 保留 `20,000`（设置页文案“更省性能”） |
| 策略版本 / 标签预留 | 冻结 `pra05-overview-visible-set-v2` + `ReservedLabelBudgetFraction = 0.10` |
| 5,000 / 10,000 | 不暴露为设置选项，仅保留测试/基准使用 |
| 其他 PRA-05 参数 | 不随本次冻结 |

理由：50,000 在真实窗口下视觉退化最小（10.60% 像素差异）且提供候选查询/绘制批次收益（prep 297 ms vs identity 368 ms），但当前 500k 低缩放延迟仍远高于实时目标，若改为默认开启会在用户不知情时引入有损显示，却无法给出稳定实时体验；因此维持 opt-in，并把开启后的默认值固定为 50,000，避免用户面对未冻结参数。

## 5. 复现方式

```powershell
cd C:\projects\worldview\WorldView
dotnet build tests\WorldView.Pra05RealWindowProbe\WorldView.Pra05RealWindowProbe.csproj -c Debug --nologo
$exe = "tests\WorldView.Pra05RealWindowProbe\bin\Debug\net11.0\WorldView.Pra05RealWindowProbe.exe"
& $exe --out C:\temp\wv-probe-50k --fixture formal-vectors-500k --budget 50000 --zoom 0.05 --width 1120 --height 640 --hold-ms 12000
```

探针在 12 秒 hold 期间写出 `probe-ready.json`；`capture-window.ps1` 用 `probe-ready.json` 中进程句柄对应的真实窗口执行 DPI-aware 截屏。可复跑命令：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\capture-window.ps1 -ProcessId <pid> -OutputPath .\real-window-50000.png
```

## 6. 未验证 / 限制

- 未生成或打开 500k 规模的正式 `.wvproject` 磁盘包；500k 夹具仅作为内存冻结夹具注入真实窗口运行时。
- 未在完整 `WorldView.Desktop` 产品窗口内通过设置页开关 + 重开项目路径验证 500k 低缩放（设置页默认/持久化/重开流程此前仅在小地图项目上冒烟）。
- 低缩放平移/缩放连续交互帧耗时、GPU 路径、macOS 仍未验证；GPU 按既有决定暂缓到 chunk 问题解决后。
- 本证据为开发者真实窗口证据，不是独立审查结论；PRA-05 独立审查仍不因此升级为 APPROVED。
