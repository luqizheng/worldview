# WP-40-B1 I7 独立技术复审报告（正式）

> 本报告按任务追加要求「八、独立技术复审输出规范（强制）」编写。凡无法取得证据的项目一律标记 `BLOCKED`，不标记为 `PASS`。

## 1. 报告基本信息

| 字段 | 内容 |
|---|---|
| Review ID | I7-RV-2026-12-03-001 |
| PR | [#86](https://github.com/luqizheng/worldview/pull/86) — `feat: add WP-40-B1 I7 real-content Desktop end-to-end test` |
| Reviewed HEAD | `dae860dde93a1cf13fdd1841e5eea49082f4ddde` |
| Base SHA | `af622d1e1843d1bece66467d9de5d7e383a7a277` |
| Reviewer | WorkBuddy 执行体（同一执行者同时实施修复与复审）— **SELF_REVIEW** |
| Review Date | 2026-12-03 |
| Review Type | Independent Technical Review（实际执行模式：`SELF_REVIEW`，见 §7） |
| Scope | `af622d1e..dae860dd` 增量：生产内容准备工厂、Desktop 调用点、真实内容 E2E 测试、验收报告/任务书/plan.md；R-01～R-15 全部强制检查项 |
| Exclusions | I1–I6 既有实现；非 Windows 平台；macOS 兼容；性能基准测试；任何需要屏幕像素捕获的视觉确认（本会话不可用）；PR 合并决策（由产品负责人保留） |

**HEAD 锁定说明：** 审查对象为完整 SHA `dae860dde93a1cf13fdd1841e5eea49082f4ddde`，即 P1 修复后的代码承载提交。若 PR HEAD 继续变化，本报告结论**不自动继承**新 HEAD；新增差异必须重新复审。若本报告随后以文档专用提交交付，应视该提交为文档增量并在交付说明中列明。

## 2. 总体裁决

**CHANGES_REQUIRED**

理由：R-14（物理 GUI 视觉验收）为 `BLOCKED`，独立复审独立性门槛未满足（`SELF_REVIEW`），且存在 OPEN 的 P1 问题（I7-RV-005、I7-RV-006）。按 §8.5，「存在 OPEN 的 P0 或 P1」与「强制验收证据不完整，但仍可通过修复或补测完成」均指向 `CHANGES_REQUIRED`。本轮环境确实无法取得 GUI 像素证据，但审查对象可访问、可构建、代码与 CI 可审查，缺口可由具备截屏能力的后续 GUI 会话与真正独立的复审者补足，因此不选择 `BLOCKED` 作为最终裁决；R-14 状态保留 `BLOCKED`，绝不被当作通过。

## 3. 强制复审检查矩阵

| ID | 检查领域 | 状态 | 证据来源 | 具体分析 |
|---|---|---|---|---|
| R-01 | 生产路径 | PASS | `WorldView/src/WorldView.Desktop/DesktopContentScenePreparationFactory.cs:20-62`；`Program.cs:129`；E2E 测试 `:144,152-189` | Desktop 宿主与 E2E 共用同一 `DesktopContentScenePreparationFactory.Create(session)`。测试包装器仅延后第 2/3 次准备的 `PrepareAsync` 调度，内部仍调用生产 plan（`plan.PrepareAsync`），未复制源读取或 Asset 加载管线。 |
| R-02 | 持久化真实性 | PASS | E2E 测试 `:62-90,353` | 使用 `SqlitePackageDatabaseFactory`、`FileAssetStoreFactory`、`CreateProjectUseCase`、`OpenProjectUseCase` 创建并打开磁盘包；测试末尾通过删除包目录反证 SQLite 与所有 Asset 文件句柄已释放。无内存库/假存储。 |
| R-03 | 正式业务入口 | PASS | E2E 测试 `:91-134` | 通过 `MapService.CreateMap`、`MapInitialStateService.DeclareMapExtent`、`MapSpatialReferenceService.AdoptDefinition` 建立范围与空间参考，再由 `AuthorFirstSliceGeometryUseCase` 创建 POI/River/Landmass，并断言 `AssetIds` 非空。未使用原始 SQL 伪造内容。 |
| R-04 | 内容完整性 | PASS | E2E 测试 `:209-233,285-311` | 断言 `IdentitySchemaVersion=2`、`SceneAssemblerVersion=3`、SCID/2 的 revision/spatial-reference 身份、Point/Line/Polygon 计数、几何坐标 `(40,40)` 与三个 `ObjectIdentityId`+`ObjectTypeKey` 映射；变更后刷新再次断言全部身份与新增点。 |
| R-05 | 渲染真实性 | PASS | E2E 测试 `:207,239-247` | `binding.CaptureFrame()` 产出真实 `SceneSnapshot`，并调用 `binding.Renderer.Draw(surface.Canvas, initialFrame)` 在真实 `SKSurface(800×600, Bgra8888)` 上执行 `MapSceneRenderer`。非仅检查模型。 |
| R-06 | 像素语义 | PASS | E2E 测试 `:237-247`；`BuiltinNeutralSceneStyles.cs` | 三个内部采样点断言精确颜色：陆地 `#D5DEC8`、河流 `#568CAF`、POI `#E7B85B`；在 `(40,40)`（河流终点与 POI 重合）断言 POI 色，验证 Point 覆盖 River 的顺序。存在弱项 I7-RV-004（端点亚像素余量），已作为 P3 记录，不掩盖为无风险。 |
| R-07 | 数据更新 | PASS | E2E 测试 `:254-289` | 真实 Domain 变更产生新 revision；断言刷新快照的身份已变化、Point 计数 1→2、新旧点几何与身份同时存在，旧 revision 不再出现在当前快照。 |
| R-08 | 过期请求 | PASS | E2E 测试 `:249-252,313-320` | 旧源候选在 Asset I/O 前被门控；域变更后释放，断言其终态为 `Superseded` 或 `RejectedStale`，且 `Publisher.Current` 仍为新快照。 |
| R-09 | Last-Known-Good | PASS（有限范围） | E2E 测试 `:254-279`；`MapViewportBinding.cs:476-527` | 已验证「变更待执行」与「刷新准备中」两个中间态均保持旧完整快照。未验证刷新抛异常时的 LKG 行为（`MapViewportBinding.cs:495-514`），记为 P3 的 I7-RV-003；核心「更新过程中不出现无效中间态」有直接证据。 |
| R-10 | 生命周期 | PASS | E2E 测试 `:322-327,353,364-376` | `CloseTabAsync` 后 `binding.IsClosed/IsCloseSucceeded` 为真、工作区清空；`session.CloseAsync()` 后状态为 `Closed`；包目录可删除证明文件句柄释放；finally 释放所有门控任务，无悬挂任务。 |
| R-11 | 测试有效性 | PASS（含 P3） | E2E 测试 `:43-44,146-189,237-247,403-406` | 断言针对真实快照、真实像素与真实 revision；门控为调度控制而非生产逻辑替换；新增 `GuiFixtureOutput_CarriesPackageSuffix` theory 覆盖三类后缀输入。弱项 I7-RV-004 为 P3 测试质量问题，已记录。 |
| R-12 | 变更范围 | PASS | `git diff --stat af622d1e..dae860dd` | 代码增量仅 3 个文件：共享生产工厂、Desktop 调用点、E2E 测试；其余为验收文档/任务书/plan.md。未引入 I7 外功能或新抽象。 |
| R-13 | Windows CI | PASS | GitHub Actions run `47063118507`；jobs `144103271259` / `144103270838` | 最终 HEAD `dae860dd`：Debug 1,631 passed / 0 failed（Desktop 199），Release 1,627 passed / 0 failed（Desktop 195）。两个 job 均 `success`，详见 §4。 |
| R-14 | 物理 GUI | BLOCKED | 验收报告 §11.1–11.4；UIA 运行记录 | 进程级/UIA 证据真实存在：应用启动、真实项目打开、"I7 populated map" 打开并发布快照、缩放控件状态变化、干净退出（exit 0、无 stderr）。但所有截屏路径（`CopyFromScreen`、PrintScreen 剪贴板、`mss`/BitBlt、`PrintWindow`）均失败，POI/River/Landmass 的屏幕像素视觉确认、滚轮/拖拽平移、缩放视觉、GUI 刷新与关闭重开循环均无法验证。**不得推断为 PASS。** |
| R-15 | 文档一致性 | PASS | 验收报告 §11–12；任务书 Update 段；plan.md §10.39；本报告 | 文档已改为如实记录：CI 对应真实 PR HEAD、GUI 为 BLOCKED、复审为 `SELF_REVIEW` 且裁决 `CHANGES_REQUIRED`、P1 修复与其验证方式。未发现"基本通过/原则上通过"等模糊措辞。 |

## 4. Windows CI 复核（R-13）

审查期间对最终 HEAD `dae860dde93a1cf13fdd1841e5eea49082f4ddde` 重新查询了 GitHub Actions：

| 项目 | 结果 |
|---|---|
| Workflow run | `47063118507` |
| 触发 commit | `dae860dde93a1cf13fdd1841e5eea49082f4ddde` |
| windows-latest / Debug | `success` — job `144103271259` |
| windows-latest / Release | `success` — job `144103270838` |

### 4.1 最终 CI 结论（已锁定）

| 配置 | 总通过 | 失败 | Desktop 套件 | 来源 |
|---|---|---|---|---|
| Debug | 1,631（Domain 649 + Application 200 + Presentation 161 + Desktop 199 + Infrastructure 422） | 0 | 199 passed | job `144103271259` 日志 `Test run summary: Passed!` |
| Release | 1,627（Domain 649 + Application 200 + Presentation 161 + Desktop 195 + Infrastructure 422） | 0 | 195 passed | job `144103270838` 日志 `Test run summary: Passed!` |

相对先前 HEAD `28588f7`（Debug 1,628 / Release 1,624）各增加的 3 项为本次新增的 `GuiFixtureOutput_CarriesPackageSuffix` theory 用例。R-13 判定为 PASS。

## 5. 问题清单

| ID | Severity | Location | Evidence | Finding | Impact | Required Action | Verification | Status |
|---|---|---|---|---|---|---|---|---|
| I7-RV-001 | P1 | `DesktopRealMapContentEndToEndTests.cs:332-335`（修复前）；`:389-406`（修复后） | GUI 状态文本 `包校验失败：路径不是 .wvproject 包目录。`；`ProjectPackageFormat.PackageSuffix` | 文档所述 `WV_I7_GUI_FIXTURE_OUT` 路径无 `.wvproject` 后缀，导出的真实包被 `ProjectPackageValidator` 拒绝 | 物理 GUI 验收无法按任务书步骤启动，核心验收条件不满足 | 用 `NormalizeGuiFixtureOutputPath` 规范化导出路径，并加 `GuiFixtureOutput_CarriesPackageSuffix` theory | 4 个聚焦测试全通过；修正后的 `i7-real-content.wvproject` 在真实 GUI 打开并发布场景 | FIXED |
| I7-RV-002 | P2 | 验收报告与 plan.md（修复前） | PR body/文档引用 `b7a44746`，GitHub 实际 HEAD 为 `28588f7` | CI 证据 SHA 归属错误 | 证据链不可追溯，无法证明"最终 HEAD CI 通过" | 以 GitHub 实查 HEAD 重新绑定 CI run `47051594309` 及 `47063118507` | 文档与本报告 SHA 一致；CI 链接可复核 | FIXED |
| I7-RV-003 | P3 | `MapViewportBinding.cs:495-514` | 该分支无测试覆盖 | 域变更失败后"未变源刷新也失败"时的 LKG 行为未被自动化验证 | 低概率异常路径证据不足，不影响已验证的主路径 | 后续补一个刷新抛异常时 `Publisher.Current` 不变的测试 | 新测试通过且当前快照未被替换 | OPEN |
| I7-RV-004 | P3 | `DesktopRealMapContentEndToEndTests.cs:245-246` | `(40,40)` 为河流终点与 POI 中心重合点 | 重叠绘制顺序探针位于共享端点，缺少内部多点采样，抗锯齿下可能不够稳健 | 像素语义结论的稳健性下降，但不改变已观察到的颜色结果 | 改用相交几何并在多个内部点采样 | 多点颜色断言稳定通过 | OPEN |
| I7-RV-005 | P1 | 验收报告 §11.4 | `CopyFromScreen` 返回"句柄无效"、PrintScreen 剪贴板为空、`mss`/BitBlt 失败、`PrintWindow` 全黑 | R-14 要求的屏幕像素视觉确认与真实滚轮/平移/缩放渲染无法取得 | 强制验收条件不满足；不得宣称物理 GUI PASS | 在具备可用桌面捕获能力的 Windows 会话中由人按 §5.3 重做，并留存截图/编号 | 验收报告补入可复核截图与逐项 PASS 记录 | OPEN |
| I7-RV-006 | P1 | 本报告 §1 Reviewer 字段 | 同一执行者完成实现修复与复审 | 复审独立性门槛未满足，按 §8.6 必须标记 `SELF_REVIEW` | I7 不得最终关闭 | 由未参与实现者基于本 SHA 重新独立复审 | 独立复审者署名的新报告，裁决为 APPROVED / APPROVED_WITH_FOLLOW_UP | OPEN |

## 6. 裁决门槛对照

| 门槛 | 要求 | 本次状态 |
|---|---|---|
| APPROVED | R-01～R-15 全 PASS；无 OPEN P0/P1/P2；审查 SHA = 交付 SHA；证据可复核 | 不满足（R-14 BLOCKED；OPEN P1） |
| APPROVED_WITH_FOLLOW_UP | 强制项全 PASS；无 OPEN P0/P1；仅 P2/P3 且经风险接受 | 不满足（R-14 BLOCKED；OPEN P1） |
| CHANGES_REQUIRED | 存在 OPEN P0/P1；或强制证据不完整但可补测完成 | **满足** |
| BLOCKED | 无法访问/构建对象；缺 Windows 环境；无法取得必要 GUI 证据 | 部分触发（GUI 证据本轮不可得），但对象可审查且缺口可补，故作为 R-14 状态保留，不作为最终裁决 |
| REJECTED | 根本性架构/模型错误 | 不满足；未发现根本性错误 |

## 7. 独立性声明（§8.6）

本轮复审由**同一执行者**完成：该执行者实施了 P1 修复、运行了自动化测试、执行了物理 GUI 过程级交互，并撰写本报告。因此：

- 本报告明确标记 `SELF_REVIEW`，**不声称已完成独立技术复审**。
- 已独立阅读实现代码、测试与设计约束，未直接复制实现者的自我检查结论；关键生产路径与核心异步生命周期均有代码/运行证据。
- 已区分静态代码审查、自动化测试与物理 GUI 验收；未将 CI 通过等同于完整验收通过。
- 按 §8.6，R-15 之外的复审独立性门槛仍未满足，**I7 不得最终关闭**。

## 8. 裁决摘要（固定格式）

| 项目 | 结论 |
|---|---|
| Reviewed HEAD | `dae860dde93a1cf13fdd1841e5eea49082f4ddde` |
| Production Path | PASS |
| Persistence | PASS |
| Rendering | PASS |
| Async Lifecycle | PASS |
| Windows CI | PASS |
| Physical GUI | BLOCKED |
| Independent Review | BLOCKED（SELF_REVIEW） |
| Open P0 | 0 |
| Open P1 | 3 |
| Open P2 | 0 |
| Open P3 | 2 |
| Final Verdict | CHANGES_REQUIRED |
| I7 Completion | INCOMPLETE |
| PR Merge Recommendation | NO |


## 9. Final PR HEAD and exact-head CI addendum — 2026-12-03

The review above remains locked to **Reviewed Code HEAD** `dae860dde93a1cf13fdd1841e5eea49082f4ddde`. GitHub now reports the PR's **Final PR HEAD** as `6f9be6d9037d3739822ebfa04e15e6c4bcb7316c`. The intervening commits are documentation-only; the implementation/test source reviewed above is unchanged. This distinction does not upgrade the review verdict or close any finding.

Exact Final PR HEAD Windows CI: [workflow 47063953358](https://github.com/luqizheng/worldview/actions/runs/47063953358). GitHub reports both `windows-latest / Debug` and `windows-latest / Release` jobs completed successfully; each completed Restore, Build and Test successfully. This confirms the exact final PR HEAD CI gate, but does not substitute for physical GUI acceptance.

The PR body, taskbook and roadmap previously retained stale HEAD/CI references. They are being synchronized to distinguish:
- Reviewed Code HEAD: `dae860dde93a1cf13fdd1841e5eea49082f4ddde`;
- Final PR HEAD: `6f9be6d9037d3739822ebfa04e15e6c4bcb7316c`;
- Final PR HEAD CI: workflow `47063953358`, Debug and Release successful.

**Disposition remains CHANGES_REQUIRED.** R-14 physical GUI evidence remains BLOCKED; the original review remains SELF_REVIEW and does not satisfy the independent-review gate. No P0 was identified. Do not merge or declare I7 complete on the basis of the CI revalidation.


## 10. Fix evidence addendum for I7-RV-003 — 2026-12-03

The original review above is retained unchanged as the historical record: Review ID `I7-RV-2026-12-03-001`, Reviewed Code HEAD `dae860dde93a1cf13fdd1841e5eea49082f4ddde`, verdict `CHANGES_REQUIRED`, reviewer designation `SELF_REVIEW`. The table in §5 still records I7-RV-003 as `OPEN` **at that reviewed HEAD**. This addendum does not rewrite that fact; it records later, separately verifiable evidence.

| Field | Value |
|---|---|
| Fix HEAD | `a9bb383fdf20ba18c8f5a986b6b70be65a712493` |
| Fix scope | Test-only: `WorldView/tests/WorldView.Desktop.Tests/Presentation/DesktopRealMapContentEndToEndTests.cs` |
| Production code changed | No |
| New test | `RefreshPreparationFailure_PreservesLastKnownGoodSnapshot_AfterRealSourceMutation` |
| Exact-head CI | [workflow 47111629382](https://github.com/luqizheng/worldview/actions/runs/47111629382): Debug 1,632 / Release 1,628 passed, 0 failed |

**Root cause re-check:** `PresentationRequestCoordinator.PrepareAndPublishContentAsync` returns `State=Failed` on preparation failure before candidate assembly, version allocation and `SceneSnapshotPublisher.TryPublish` (`PresentationRequestCoordinator.cs:514-563`, `:630-721`). `SceneSnapshotPublisher.InvalidateForSourceMutation` and `ActivateRequest` do not clear `_current` for a same-semantic refresh (`:151-177`, `:240-251`). No production defect was found; rewriting the refresh architecture would have exceeded the authorized scope.

**Evidence added:** the real SQLite + file-backed AssetStore E2E fixture publishes an initial SCID/2 snapshot, performs a real POI mutation, then deterministically throws inside the second preparation body after the production synchronous source capture. The test asserts the visible `Failed` outcome and diagnostic, then proves the same snapshot object and its version, SCID/2 identity, Map Initial State revision, Spatial Reference identity, geometry signature, item counts and publication counters are unchanged. The mutated POI is not present, and no candidate version is allocated. Cleanup deletes the package and temporary root. Ten consecutive Debug runs and both Debug/Release focused runs passed.

**Disposition of I7-RV-003 at the later HEAD:** automated refresh-failure LKG evidence is now present and CI-green. R-09 is no longer limited to pending/stale refreshes **at fix HEAD `a9bb383f`**. This does **not** change the original SELF_REVIEW verdict, does not close I7-RV-004/005/006, and does not substitute for R-14 physical GUI evidence. **I7 remains IN PROGRESS; do not merge PR #86 without explicit product-owner authorization.**


## 11. Product-owner manual GUI acceptance disposition — 2026-12-03

After the historical review and its GUI-capture limitation, the product owner explicitly confirmed in the project conversation that the requested Windows desktop GUI checks had already been manually performed and passed. The confirmed scope is startup/open real populated map, visual POI/River/Landmass display, wheel zoom, drag-pan, window resize, content refresh, and close/reopen.

| Finding / gate | Updated disposition | Basis | Limitation |
|---|---|---|---|
| I7-RV-005 / R-14 Physical Windows GUI | **CLOSED — PASS (product-owner-confirmed manual acceptance)** | Explicit product-owner confirmation on 2026-12-03 that the requested manual GUI verification was completed and passed | No new screenshot files, capture logs or machine/display metadata were supplied in this confirmation. This is an owner attestation, not independent screenshot-level evidence. |

The earlier BLOCKED / NOT RUN observations in the original report remain accurate for the earlier automation session and are not rewritten. The later owner confirmation is a distinct acceptance event and supersedes that session's incomplete status for the product acceptance decision.

**The overall review verdict is not upgraded by this addendum.** The original report remains SELF_REVIEW at its original reviewed HEAD. I7-RV-006 (independent reviewer) remains OPEN / P1 until a reviewer who did not implement or modify the reviewed change records an exact-HEAD review. At the time this addendum was written, I7-RV-004 remained subject to the exact-head pixel-probe CI result; the later closure at code/test HEAD 067ab198 is recorded in §12. PR #86 remains OPEN / DRAFT and unmerged.

## 12. I7-RV-004 overlap pixel-probe hardening closure — 2026-12-03

The original finding I7-RV-004 remains preserved as OPEN at the historical reviewed HEAD in §5. The later test-only fix is recorded separately here.

| Field | Value |
|---|---|
| Fix / code-test HEAD | 067ab198d270f66e3af4b0dcfdf79c5f2138cc7c |
| Scope | Test-only changes in DesktopRealMapContentEndToEndTests.cs; no production renderer change |
| Geometry | River polyline (-20,10) → (0,10) → (40,40) → (100,40); POI center (40,40) is an interior polyline vertex, not a line endpoint |
| Samples | River sampled on both sides of the POI; far-side sample searches a bounded 7×7 pixel neighborhood with per-channel tolerance to account for anti-aliasing; POI center remains exact-color asserted |
| Exact-head CI | [workflow 47122116681](https://github.com/luqizheng/worldview/actions/runs/47122116681) — Debug 1,632 / Release 1,628 passed, 0 failed |

The first hardening attempt at 80e7c2c and the intermediate attempt at 0c0aee9 failed their exact pixel assertions in both configurations; those attempts are superseded by 067ab198. The successful exact-head CI above closes the robustness finding without relaxing the semantic check to a broad background-tolerant assertion.

**Disposition: I7-RV-004 CLOSED at code/test HEAD 067ab198.** I7-RV-003 has separate later automated evidence at a9bb383f; I7-RV-005 is closed by the product-owner manual GUI acceptance recorded in §11. I7-RV-006 remains OPEN / P1 because the formal review still needs an exact-head reviewer who did not implement or modify the reviewed changes. Overall verdict remains CHANGES_REQUIRED and I7 remains IN PROGRESS.