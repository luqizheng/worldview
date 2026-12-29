# PRA-05 低缩放可见集画面复核记录 v0.1（headless，2026-12-29）

状态：**HEADLESS REVIEW / 非真实窗口 / 不构成产品验收或参数冻结**

本目录记录对 opt-in 低缩放可见集策略（提交 `00b4b22b`）的首轮画面复核。复核使用现有基准 harness 对 `formal-vectors-500k` 的首个连续缩放采样帧（`zoom = 0.05`、`1600×1000`、`renderScaling = 1`、视口中心为地图范围中心）直接 Prepared 渲染到 PNG；**不是真实桌面窗口截图**，也没有经过 Windows UI Automation。低缩放真实窗口复核仍待后续接入运行时策略开关后执行。

## 复现方式

```powershell
$env:WV_PRA05_VISIBLE_SET_OUT = "WorldView\TestResults\visible-set-review-scratch.json"
$env:WV_PRA05_VISIBLE_SET_FIXTURES = "formal-vectors-500k"
$env:WV_PRA05_VISIBLE_SET_BUDGETS = "5000,20000,50000"
$env:WV_PRA05_VISIBLE_SET_IMAGE_DIR = "docs\map-engine\PRA-05-OVERVIEW-VISIBLE-SET-REVIEW-v0.1\artifacts"
dotnet test tests\WorldView.Desktop.Tests\WorldView.Desktop.Tests.csproj --filter-class "*Pra05BaselineHarnessTests" --output normal
```

`Pra05BaselineHarnessTests` 在 `WV_PRA05_VISIBLE_SET_IMAGE_DIR` 设置时，额外对每个匹配夹具渲染 `identity` 与各预算帧；`WV_PRA05_VISIBLE_SET_OUT` 本次指向临时 scratch，未覆盖正式 sweep 证据 `PRA-05-OVERVIEW-VISIBLE-SET-EVIDENCE-v0.1.json`。

## 产物

- `artifacts/formal-vectors-500k-identity.png`
- `artifacts/formal-vectors-500k-budget-5000.png`
- `artifacts/formal-vectors-500k-budget-20000.png`
- `artifacts/formal-vectors-500k-budget-50000.png`

四个 PNG 均为 harness 直接输出的 1600×1000 画面，无人工编辑。

## 观察结果（2026-12-29 标签一致性修订后重采）

1. **有预算抑制时标签跟随可见集**：identity 帧仍显示完整 PRA-04 全局标签；只要预算实际抑制了候选，画面只绘制被选中 draw item 的源对象标签（`PreparedSceneContent.VisibleLabelSourceIds` 在渲染管线过滤，标签内容指纹仍保留全局源指纹）。重采后 5k/20k/50k PNG 字节已更新，identity PNG 未变化。
   - 量化证据（`PRA-05-OVERVIEW-VISIBLE-SET-EVIDENCE-v0.1.json`，`generatedAtUtc = 2026-12-29T13:15:07.8088241+00:00`）：500k 的 5000 条标签全部位于点对象，而预算按“非点优先”选中非点对象（200k 个非点 > 全部预算），因此在 5k/10k/20k/50k 下被抑制帧的标签候选数均为 `0`（原全局 5000）；100k 在 50k 预算下被抑制帧仍有 `180` 条标签候选、最多绘制 `91` 条（60k 点 + 40k 非点，预算先取 40k 非点后取点）；`multilingual-labels-2k` 候选未超预算，保持 `2048` 条标签不变。500k budget 帧无标签是当前选择策略与夹具标签分布的结果，不是过滤失效；是否需要为标签/点保留预算比例待产品决定。
2. **几何差异主要是底层填充/细线纹理**：并排查看时四张图整体布局保持稳定；放大中心区域可见 identity/20k/50k 有较连续的淡绿色 `landmass` 多边形填充，5k 帧部分填充缺失，长线走廊纹理也有差异。5k/10k 全部进入 Large Feature 路径、`maxFragmentCount = 0` 的现象在画面上表现为普通小几何与点符号被抑制，而不是整屏纯色或明显空白。
3. **与 identity 的逐像素差异（任意 RGB 不同的像素占比）**：budget 5k `61.86%`、20k `26.00%`、50k `15.57%`（修订前分别为 `60.39%`、`20.75%`、`9.46%`；差异上升来自标签同步过滤）。该指标包含底层不同导致文字抗锯齿混色差异，不等于语义/视觉严重度。
4. **结论倾向**：在 `formal-vectors-500k` 这个合成夹具的最低缩放帧上，5k/20k/50k 的可见集画面没有出现明显的布局崩坏；未选中要素的标签与几何都不再显示，与“所见即可点”的可见集语义一致。但点符号、小面/细线被抑制及预算数值仍需产品确认，不能据此冻结预算或接入默认运行时。
5. **限制**：仅 1 个夹具、1 个缩放帧、headless 输出；未覆盖平移、中高缩放、其它 5 个夹具；未覆盖真实桌面窗口、DPI 差异和命中交互；未替代独立审查。真实窗口现有证据仍为 `PRA-05-WINDOWS-REAL-WINDOW-SMOKE-v0.1`（默认 identity 小场景；本轮代码未改变默认运行时，但本轮未重新采集窗口截图）。
