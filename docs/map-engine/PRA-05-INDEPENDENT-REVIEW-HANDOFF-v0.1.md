# PRA-05 独立第三方审查交接说明 v0.1（2026-12-30）

状态：**READY FOR INDEPENDENT READ-ONLY REVIEW / 不构成审查通过、参数冻结或生产验收**

本说明供独立第三方审查者只读核验 PRA-05 当前成果使用。维护者已完成实现、自审（COMMENTED）与一次维护者只读复核（`PRA-05-MAINTAINER-REVIEW-v0.1.md`），并处理了复核发现的 3 项 P3；独立审查尚未执行。

## 1. 审查对象与钉定 Git 对象

| 项 | 值 |
|---|---|
| 仓库 | `luqizheng/worldview`（本地 `C:\projects\worldview`） |
| 分支 / 远端 | `master` / `git@github.com:luqizheng/worldview.git` |
| 审查钉定对象 | `c714d7e2cf9d143c660012d6594b7e1eb1d02982`（在复核报告钉定 P3 修复提交；本交接说明在其后单独加入，不改变被审内容） |
| 被审代码提交 | `67cc1e2f9ce90f625d6791baa561212973e78c7a`（`fix(pra-05): resolve review P3 follow-ups for budget policy`） |
| 维护者复核钉定对象 | `eb9a288c`（报告 `c1c55d06`；其 3 项 P3 已在 `67cc1e2f` 修复） |
| 工作区 | 干净；审查期间不应修改生产代码、测试或文档 |

要求：独立审查必须以钉定的 Git 对象为准只读核验（建议 `git checkout --detach c714d7e2` 或在独立 clone 中检查），不得改生产代码/测试、不得合并 PR 或直接改 `master`。CI/测试通过不等于审查通过。审查结论不构成 Owner 最终验收。

## 2. 关键提交链（`master`）

- `b3d8307a` feat(pra-05): add low-zoom performance mode to Settings
- `a37fb27d` test(pra-05): cover settings page controls and persistence bindings
- `98e89b42` docs(pra-05): record real-window settings smoke verification
- `0e5447b5` fix(pra-05): filter labels to visible draw set and stabilize runtime test wait
- `a4522c33` test(pra-05): record visible-set label filter metrics in sweep evidence
- `6c0cba14` feat(pra-05): reserve visible-set budget quota for labeled objects
- `eb9a288c` perf(pra-05): speed up visible-set selection and under-budget chunks
- `c1c55d06` docs(pra-05): add maintainer read-only review of eb9a288c
- `67cc1e2f` fix(pra-05): resolve review P3 follow-ups for budget policy
- `c714d7e2` docs(pra-05): pin P3 follow-up commit in maintainer review

## 3. 审查范围与契约/设计材料

建议按以下顺序阅读：

1. `docs/map-engine/PRA-05-IMPLEMENTATION-DESIGN-v0.1.md`（总体设计、Gate/契约）
2. `docs/map-engine/PRA-05-IMPLEMENTATION-REPORT-v0.1.md`（§1–§28 实现、测试、性能证据；§28 为 P3 修复）
3. `docs/map-engine/PRA-05-OVERVIEW-VISIBLE-SET-DESIGN-v0.1.md`（opt-in 低缩放可见集策略、标签预留/过滤、缓存身份）
4. `docs/map-engine/PRA-05-PARAMETER-DECISION-v0.1.md`（明确标注参数未冻结）
5. `docs/map-engine/PRA-05-MAINTAINER-REVIEW-v0.1.md`（维护者只读复核，非独立审查；§6 为 P3 处理状态）
6. `docs/map-engine/PRA-05-SELF-REVIEW-v0.1.md`（单维护者自审 COMMENTED）
7. `plan.md` §10.148–§10.150（最近三轮工作记录）

核心实现位置：

- `WorldView/src/WorldView.Presentation/Scene/Preparation/PreparedSceneContent.cs`：`OverviewVisibleSetPolicy`（`ReservedLabelBudgetFraction`、`IdentityKey`）、`ApplyOverviewVisibleSet`、`SelectTopK` / `MedianOfThree` / `Swap`、under-budget `SelectedNonLargeQuery` 分支。
- `WorldView/src/WorldView.Presentation/Scene/Preparation/ChunkGridCandidateQuery.cs`：visible-set 线性/全量查询、`CreateSelectedNonLargeQuery`、Large Feature 策略。
- `WorldView/src/WorldView.Presentation/Labels/MapLabelRenderPipeline.cs`、`LabelLayoutEngine.cs`：`VisibleLabelSourceIds` 过滤与 `ViewportLayoutCacheKey` 末位 `LabelFilterIdentity`。
- `WorldView/src/WorldView.Desktop/Rendering/PreparedViewportRuntimeConfig.cs`：`OverviewVisibleSetPolicyVersion = "pra05-overview-visible-set-v2"`、推荐预算 `50_000`、环境变量解析。
- `WorldView/src/WorldView.Desktop/Settings/AppSettingsService.cs`、`JsonAppSettingsStore.cs`：应用级设置持久化、预算选项 `50,000`/`20,000`、非法/不支持值规范化与校验。
- `WorldView/src/WorldView.Desktop/Program.cs`、`ViewModels/ProjectWorkspaceViewModel.cs`、`Views/ProjectWindow.axaml`：设置页、DI 注册、环境变量优先级（合法 `WV_PRA05_VISIBLE_SET_BUDGET` 优先于设置；`WV_PRA05_PREPARED_RUNTIME=0` 回退 legacy）。
- 基准与证据：`WorldView/tests/WorldView.Desktop.Tests/Benchmarks/Pra05BaselineHarnessTests.cs`、`WorldView/tests/WorldView.Presentation.Tests/Scene/Pra05CoreContractTests.cs`、`WorldView/tests/WorldView.Desktop.Tests/Settings/AppSettingsTests.cs`。

## 4. 现有验证与证据快照

| 项目 | 结果 / 证据 |
|---|---|
| 全量 Debug | `2,502` 通过 / 0 失败（Desktop `588`、Presentation `508`、Domain `784`、Infrastructure `422`、Application `200`） |
| 全量 Release | `2,498` 通过 / 0 失败（Desktop `584`、Presentation `508`、Domain `784`、Infrastructure `422`、Application `200`） |
| 可见集 sweep | `docs/map-engine/PRA-05-OVERVIEW-VISIBLE-SET-EVIDENCE-v0.1.json`，`generatedAtUtc = 2026-12-29T15:48:03.1638500+00:00`，全 8 夹具 × 4 预算；policyKey `pra05-overview-visible-set-v2:max=<budget>:labelReserve=0.10` |
| 500k sweep 关键指标 | 被抑制帧标签候选 `500/1000/2000/5000`、最多绘制 `162/209/243/266`；prepMax `146.2/182.5/242.7/418.9 ms`；selectionMax `113.0/116.0/107.2/168.5 ms`；renderMax `256.2/381.1/458.9/844.1 ms`（Debug 单次运行，负载敏感，仅同版本对照，不冻结） |
| identity 基线 | `docs/map-engine/PRA-05-BASELINE-EVIDENCE-v0.1.json`，`generatedAtUtc = 2026-12-29T12:05:00.8264579+00:00`，500k 缩放总/最大 `2,852.82 / 1,428.14 ms`、renderMax `2,135.46 ms`、maxFragments `515,442`、maxDrawItems `500,000` |
| headless 500k 画面复核 | `docs/map-engine/PRA-05-OVERVIEW-VISIBLE-SET-REVIEW-v0.1/README.md` 与 `artifacts/` 4 张 PNG（identity/5k/20k/50k）；与 identity 任意 RGB 不同像素占比 `61.87% / 27.28% / 10.01%`；**非真实窗口截图** |
| 真实窗口设置页冒烟 | `docs/map-engine/PRA-05-SETTINGS-SMOKE-v0.1/README.md`（小场景 I7 项目 + 设置持久化；无二进制截图；未覆盖 500k 低缩放） |
| 早期真实窗口冒烟 | `docs/map-engine/PRA-05-WINDOWS-REAL-WINDOW-SMOKE-v0.1/README.md` 及 2 张 PNG（identity 小场景） |

## 5. 独立核验命令（只读；输出写到仓库外临时目录）

在 `C:\projects\worldview\WorldView` 下：

```powershell
# 先关闭可能占用 DLL 的 WorldView.Desktop 进程
Get-Process -Name WorldView.Desktop -ErrorAction SilentlyContinue | Stop-Process -Force

# 全量 Debug / Release
dotnet build WorldView.sln -c Debug --nologo -v q
dotnet test WorldView.sln -c Debug --no-build --output minimal
dotnet build WorldView.sln -c Release --nologo -v q
dotnet test WorldView.sln -c Release --no-build --output minimal

# 关键测试类/方法
dotnet test tests\WorldView.Presentation.Tests\WorldView.Presentation.Tests.csproj -c Debug --no-build --filter-class "*Pra05CoreContractTests*" --nologo --output minimal
dotnet test tests\WorldView.Desktop.Tests\WorldView.Desktop.Tests.csproj -c Debug --no-build --filter-class "*AppSettingsTests*" --nologo --output minimal
dotnet test tests\WorldView.Desktop.Tests\WorldView.Desktop.Tests.csproj -c Debug --no-build --filter-method "*VisibleSetSweep_WhenEnabled_WritesSeparateEvidenceJson" --nologo --output minimal

# sweep 复现（不要把 OUT/IMAGE_DIR 指向已跟踪证据文件，避免污染审查对象）
$tmp = Join-Path $env:TEMP "pra05-review-$(Get-Random)"
New-Item -ItemType Directory -Path $tmp | Out-Null
$env:WV_PRA05_VISIBLE_SET_OUT = Join-Path $tmp "visible-set-evidence.json"
$env:WV_PRA05_VISIBLE_SET_IMAGE_DIR = Join-Path $tmp "images"
Remove-Item Env:WV_PRA05_VISIBLE_SET_FIXTURES -ErrorAction SilentlyContinue
Remove-Item Env:WV_PRA05_VISIBLE_SET_BUDGETS -ErrorAction SilentlyContinue
dotnet test tests\WorldView.Desktop.Tests\WorldView.Desktop.Tests.csproj -c Debug --no-build --filter-method "*VisibleSetSweep_WhenEnabled_WritesSeparateEvidenceJson" --nologo --output minimal
```

注意：sweep 为 Debug 单次运行，完整 sweep 约 50 秒；耗时会随机器负载波动，不应以单次数值作参数冻结依据。`WV_I7_GUI_FIXTURE_OUT` 仅用于导出临时 I7 `.wvproject`，仓库不包含样本项目。

## 6. 重点审查问题

1. **架构边界**：`SceneSnapshotPublisher` 仍是源快照唯一发布权威；Prepared 帧是 `PreparedViewportSession` 的视口覆盖层，版本由 `AllocateCandidateVersion()` 分配但不改写 `Publisher.Current`。请核验该“源快照权威 + 视口 Prepared 覆盖层”是否符合原契约意图（实现报告 §23 相关测试）。
2. **可见集策略与缓存身份**：`OverviewVisibleSetPolicy.IdentityKey` 为 `{PolicyVersion}:max={MaxDrawItems}:labelReserve={ReservedLabelBudgetFraction:0.00}`；请核验 `ChunkSceneCacheKey`、`VisibleLabelFilterIdentity`、`ViewportLayoutCacheKey` 与 `FragmentCacheKey` 的隔离/共享是否安全，是否还有遗漏的策略维度。
3. **选择语义与确定性**：`SelectTopK`（median-of-three + Lomuto 分区、`<32` 排序回退、最坏深度回退、`k==1` 最小值）在 80 候选精确对照测试与 500k 证据下的等价性；标签 10% 预留额度是保底不是硬上限；点/非点顺序、ordinal 归位是否满足设计 §3.2。
4. **标签一致性**：仅在 `VisibleSetSuppressedCount > 0` 时按选中源对象过滤标签；帧快照保留全局标签指纹；标签布局缓存是否可能串用；未选中对象不可命中/不可绘制是否与 draw items 一致。
5. **under-budget 子集查询**：可见集策略启用且候选未超预算（画面等同 identity）时使用 `CreateSelectedNonLargeQuery` 构建当前子集索引，不再构建全快照 non-Large 网格索引；Large Feature 仍单独收集并在 draw batch 处理。请核验正确性与默认 identity 路径不变（`OverviewVisibleSet_UnderBudget_DoesNotBuildFullGridIndex`）。
6. **设置与环境变量语义**：设置页开关默认关闭；预算选项 50,000/20,000；持久化到 `%LOCALAPPDATA%\WorldView\preferences\app-settings.json`；不支持预算加载时规范化为默认 50,000，服务拒绝不受支持值；合法 `WV_PRA05_VISIBLE_SET_BUDGET` 优先于设置页；`WV_PRA05_PREPARED_RUNTIME=0` 回退 legacy；设置仅在新 binding/重新打开地图后生效（文案已说明）。
7. **性能与产品边界**：500k 低缩放仍非实时；GPU 未启用，LOD 未启用；预算数值未冻结；默认运行时仍 identity。请勿将单次 Debug sweep 数值视为冻结或生产验收依据。

## 7. 已知限制与未完成项（不隐藏）

- **独立第三方审查尚未执行**：维护者复核 `PRA-05-MAINTAINER-REVIEW-v0.1.md` 明确不是独立审查；自审 `PRA-05-SELF-REVIEW-v0.1.md` 为 COMMENTED。
- **500k 真实窗口低缩放截图未完成**：合成 500k 夹具无 `.wvproject` 导出路径；已有真实窗口冒烟仅覆盖小场景 I7 项目 + 设置页持久化。headless PNG 不能替代真实窗口验证。
- **authored dense-city-1200 延后**：首批作者化契约拒绝 `terrain_region`/`road`，逐对象修订在 1,200 对象上超过 7 分钟；未扩展作者化契约或伪造包。
- **GPU 暂缓**：用户决定待 chunk 问题解决后再评估；当前仅 CPU 渲染路径。
- **预算未冻结 / 默认 identity**：低缩放性能模式默认关闭；5k/10k/20k/50k 仅 sweep 候选值；默认运行时保持 identity full-detail。macOS 按既定产品决策不做。
- **P3 修复范围**：`67cc1e2f` 仅处理复核 P3-01～P3-03，不构成独立复审或 Owner 验收。

## 8. 期望的独立审查交付格式

- 结论：`APPROVED` / `APPROVED_WITH_FOLLOW_UP` / `REJECTED` / `INCOMPLETE`（明确不是 Owner 最终验收、不授权默认开启或参数冻结）。
- 每个发现给出：严重级别（P0/P1/P2/P3）、文件路径与行号/代码位置、触发条件、影响、修复建议、是否有测试覆盖。
- 明确列出实际执行过的核验命令、基线与被审 SHA、通过/失败计数、未执行/未覆盖项。
- 独立审查应基于钉定 Git 对象只读核验；审查者不得修改生产代码、测试或直接合并 PR。