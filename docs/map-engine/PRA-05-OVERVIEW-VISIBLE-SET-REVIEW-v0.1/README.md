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

## 观察结果（2026-12-29 v2 标签预留额度修订后重采）

1. **有预算抑制时标签跟随可见集，且保留标签对象额度**：identity 帧仍显示完整 PRA-04 全局标签；只要预算实际抑制了候选，画面只绘制被选中 draw item 的源对象标签（`PreparedSceneContent.VisibleLabelSourceIds` 在渲染管线过滤，标签内容指纹仍保留全局源指纹）。v2 策略先为带标签候选保留至多 `max(1, floor(budget × 10%))` 个槽位，再按非点/尺寸/ordinal 顺序填充剩余预算。重采后 5k/20k/50k PNG 字节已更新，identity PNG 未变化。
   - 量化证据（`PRA-05-OVERVIEW-VISIBLE-SET-EVIDENCE-v0.1.json`，`generatedAtUtc = 2026-12-29T15:48:03.1638500+00:00`，policyKey `pra05-overview-visible-set-v2:max=...:labelReserve=0.10`）：500k 的 5000 条标签全部位于点对象，被抑制帧标签候选数在 5k/10k/20k/50k 预算下分别为 `500 / 1000 / 2000 / 5000`（布局最多绘制 `162 / 209 / 243 / 266` 条），不再为 0；100k（1000 条标签）分别为 `500 / 1000 / 1000 / 1000`（最多绘制 `145 / 205 / 205 / 205`）；300k（3000 条标签）分别为 `500 / 1000 / 2000 / 3000`（最多绘制 `147 / 207 / 248 / 268`）；`dense-urban-20k`（500 条标签）在 5k/10k 被抑制帧保留 `500 / 500` 条候选（最多绘制 `7` 条），20k/50k 候选未超预算仍为全局 `500` 条；`multilingual-labels-2k` 候选未超预算，保持 `2048` 条标签不变。最新 500k prepMax 为 `146.2 / 182.5 / 242.7 / 418.9 ms`（部分选择 + 可见集 under-budget 子集查询优化后，见实现报告 §27；`15:48:03` 证据同时反映 `IdentityKey` 加入 `labelReserve=0.10`，渲染与选择集合未变）；复核 PNG 的 selected 集合未变，4 张 PNG SHA-256 与前一版字节一致。
   - 500k 按预算实际出现的标签：5k 约 500 个标签候选、20k 约 2000、50k 约 5000；画面中可见标签分布在整幅地图范围，5k 帧虽仍有大量底图细节被抑制，但不再出现“完整画面完全没有标签”的情况。
2. **几何差异主要是底层填充/细线纹理**：并排查看时四张图整体布局保持稳定；放大中心区域可见 identity/20k/50k 有较连续的淡绿色 `landmass` 多边形填充，5k 帧部分填充缺失，长线走廊纹理也有差异。5k/10k 全部进入 Large Feature 路径、`maxFragmentCount = 0` 的现象在画面上表现为普通小几何与点符号被抑制，而不是整屏纯色或明显空白。
3. **与 identity 的逐像素差异（任意 RGB 不同的像素占比）**：budget 5k `61.87%`、20k `27.28%`、50k `10.01%`（v2 重采前分别为 `61.86%`、`26.00%`、`15.57%`；50k 差异下降来自 5000 条标签全部恢复，20k 略升来自保留 2000 条标签而底层仍抑制原有点/几何）。该指标包含底层不同导致文字抗锯齿混色差异，不等于语义/视觉严重度。
4. **结论倾向**：在 `formal-vectors-500k` 这个合成夹具的最低缩放帧上，5k/20k/50k 的可见集画面没有出现明显的布局崩坏；v2 后预算帧保留标签与对应点符号，未选中要素的标签与几何不再显示，与“所见即可点”的可见集语义一致。但非标签点符号、小面/细线被抑制及预算数值仍需产品确认，不能据此冻结预算或接入默认运行时。
5. **限制**：仅 1 个夹具、1 个缩放帧、headless 输出；未覆盖平移、中高缩放、其它 5 个夹具；未覆盖真实桌面窗口、DPI 差异和命中交互；未替代独立审查。真实窗口现有证据仍为 `PRA-05-WINDOWS-REAL-WINDOW-SMOKE-v0.1`（默认 identity 小场景；本轮代码未改变默认运行时，但本轮未重新采集窗口截图）。
