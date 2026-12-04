# WP-40-B1 I7 — PR #86 独立技术复审报告（R2）

> 本报告由未参与 PR #86 实现的独立技术复审执行体产出，审查对象以精确 SHA 锁定。
> 报告基于精确 HEAD `b3bd243f` 提交落盘于复审分支 `review/wp-40-b1-i7-independent-review`。

| 项 | 值 |
|---|---|
| 复审日期 | 2026-12-04 |
| PR | [#86 feat: add WP-40-B1 I7 real-content Desktop end-to-end test](https://github.com/luqizheng/worldview/pull/86) |
| Reviewed HEAD | `b3bd243ffa8b709452f70d3e3e773d1db1702495` |
| Base | `af622d1e1843d1bece66467d9de5d7e383a7a277` |
| 复审时 PR 状态 | OPEN / DRAFT / 未合并；GitHub API `head.sha` 与任务书一致 |
| CI 证据 | [run 47145754654](https://github.com/luqizheng/worldview/actions/runs/47145754654)，`head_sha=b3bd243…`，Debug/Release 均 success |
| 最终裁决 | **APPROVED_WITH_FOLLOW_UP** |

---

## 1. Reviewer 身份与独立性声明

- **执行身份**：当前会话的独立技术复审执行体（WorkBuddy）。
- **是否参与实现**：本执行体未参与 PR #86 的实现、修复或历史 `SELF_REVIEW` 撰写；相关提交作者为 `leo.lu` / `luqizheng`。
- **独立性依据**：直接以精确 SHA 的 git 对象快照、GitHub API 和仓库源码为证据重新审查，未沿用历史 SELF_REVIEW 结论；历史 Finding 全部逐项回归代码与测试证据。
- **仓库修改**：静态复审期间未修改任何 tracked 文件（`git status --untracked-files=no` 为空）；仅在仓库外临时目录导出只读快照用于审查。
- **边界说明**：若需要"不同自然人/账号"层面的独立性，本声明仅覆盖"当前执行体未参与实现、未沿用旧结论"的层面。

## 2. Reviewed HEAD / Base

| 项 | 值 |
|---|---|
| Base | `af622d1e1843d1bece66467d9de5d7e383a7a277` |
| HEAD | `b3bd243ffa8b709452f70d3e3e773d1db1702495` |
| HEAD 核对 | GitHub PR 页面与 API `head.sha` 均为 `b3bd243…`，与任务书一致；不匹配时本报告不适用 |
| 差异规模 | 8 文件，+1343 / −37；生产代码仅 2 文件改动 |

## 3. 实际审查文件及范围

- 差异：`git diff af622d1...b3bd243`，8 文件；并通读完整相关实现，不只看 diff。
- 规则/文档：`plan.md`、`WP-40-B1-I7-REAL-CONTENT-DESKTOP-E2E-TASK.md`、`WP-40-B1-I7-WINDOWS-E2E-ACCEPTANCE-REPORT.md`、`WP-40-B1-I7-INDEPENDENT-REVIEW.md`；任务书实际文件名为 `WP-40-B1-IMPLEMENTATION-TASKBOOK-R13.md`（无 I7 前缀），已按实际路径读取。
- 生产/测试源码：`DesktopContentScenePreparationFactory.cs`、`Program.cs`、`DesktopRealMapContentEndToEndTests.cs`，并通读 `PresentationRequestCoordinator`、`SceneSnapshotPublisher`、`ViewportPresentationRuntime`、`MapViewportBinding`、`ProjectWorkspaceViewModel`、`MapSceneRenderer`、`ViewportTransform`、`AuthorFirstSliceGeometryUseCase`、`LoadMapSceneGeometryAssetsUseCase`、`ProjectSession`、`OpenProjectUseCase`、`SqliteCoreDomainDatabase` 与 CI workflow（`.github/workflows/dotnet-ci.yml`）。

## 4. 强制审查矩阵

| 项 | 结论 | 关键证据 |
|---|---|---|
| A 生产路径真实性 | PASS | `Program.cs:129` 与测试 `DesktopRealMapContentEndToEndTests.cs:144` 共用 `DesktopContentScenePreparationFactory.Create(session)`；测试包装器仅门控调度，仍委托 `plan.PrepareAsync`；无复制管线。 |
| B SQLite / Asset 生命周期 | PASS | 使用 `CreateProjectUseCase`、`OpenProjectUseCase`、`SqlitePackageDatabaseFactory`、`FileAssetStoreFactory`；无内存库/fake store；关闭走正常 ViewModel/Session 路径；成功删除包目录反证句柄释放；`finally` 释放门并观察已启动任务。 |
| C Domain / Application 权威边界 | PASS | `MapService.CreateMap`、`MapInitialStateService.DeclareMapExtent`、`MapSpatialReferenceService.AdoptDefinition`、`AuthorFirstSliceGeometryUseCase`；Asset 登记、SHA-256、envelope 验证证据均由正式路径产生；未发现 raw SQL 或伪造可信证据。 |
| D SCID/2 与内容完整性 | PASS | 断言 schema version 2、assembler 3、Revision/SR 身份、三类 item 计数、坐标 `(40,40)`、ObjectIdentity/TypeKey provenance；刷新后 revision 与几何同步变化。 |
| E Skia 实际渲染 | PASS | `binding.Renderer.Draw(surface.Canvas, initialFrame)` 真实绘制到 `SKSurface`；陆地/河流/POI 精确色值；POI 位于河流折线内部顶点，中心精确色验证绘制顺序；容差只用于抗锯齿远端采样。 |
| F 刷新状态机与 LKG | PASS | 正常刷新、mutation 期间旧快照保留、refreshed 后新 revision、旧候选 `Superseded/RejectedStale`、准备失败后 `Failed` + 原快照引用/版本/身份/计数不变均有证据。 |
| G 异步任务与生命周期 | PASS | 生产工厂正确传递 `CancellationToken`；测试用 `TaskCompletionSource` 而非 sleep；所有网关/任务在 `finally` 释放并观察；Close/Dispose 顺序符合既有生命周期。 |
| H 测试质量与变更范围 | PASS | 断言真实快照、像素、身份与文件清理；生产改动仅为工厂抽取，无 schema、渲染特性或通用并发基础设施；确定性来自显式 gate。 |

## 5. 历史 Finding 逐项复核

| Finding | 历史状态 | 本次复核 |
|---|---|---|
| I7-RV-001 | FIXED | ✅ `NormalizeGuiFixtureOutputPath`（`:659-665`）与 theory（`:667-675`）确认存在，路径后缀修复成立。 |
| I7-RV-002 | FIXED | ✅ 历史 SHA 归属修复成立；但精确 HEAD 文档仍有一处 CI 状态陈旧，见新 Finding I7-RV-007。 |
| I7-RV-003 | CLOSED | ✅ `RefreshPreparationFailure_PreservesLastKnownGoodSnapshot_AfterRealSourceMutation`（`:395-637`）覆盖失败后 LKG、诊断与无部分发布。 |
| I7-RV-004 | CLOSED | ✅ 河流折线含内部顶点（`:125`），远端采样用有界 7×7 + 容差（`:743-763`），POI 中心仍精确断言。 |
| I7-RV-005 | 产品负责人确认 PASS | ✅ 记录于 `plan.md §10.42`、验收报告 §15 与历史报告 §11；本次未重做 GUI，仅核对记录为负责人确认。 |
| I7-RV-006 | OPEN / P1 | ✅ 本次由未参与实现、未沿用旧结论的执行体基于精确 HEAD 完成，关闭。 |

## 6. 新发现的问题

| 字段 | 内容 |
|---|---|
| Finding ID | I7-RV-007（本次新增） |
| Severity | P3 |
| 位置 | `plan.md:1104-1108`；PR description "Source and CI evidence" 段 |
| 具体问题 | 精确 HEAD 的文档仍写 `b3bd243` 自身 CI "must complete / not yet confirmed"，但 workflow `47145754654` 已证明该 SHA 的 Debug/Release 均 success。 |
| 为什么是问题 | 证据链指向陈旧状态，读者可能误判精确 HEAD 未验证。 |
| 实际后果 | 仅文档追溯性/可读性下降；不影响代码、测试、CI 结论。 |
| 证据 | GitHub API run `47145754654` 的 `head_sha=b3bd243...`、`conclusion=success`；`plan.md:1108`。 |
| 建议修复 | 将 `plan.md §10.44` 和 PR 描述更新为引用 `47145754654` 作为 `b3bd243` 的精确-head CI 证据。 |
| 是否阻止 I7 | 否；可作为合并准备阶段的文档收尾。 |

未发现需标记为 `UNCONFIRMED` 的疑似缺陷；未发现 P0 / P1 / P2。

## 7. CI 证据

| 项 | 结果 |
|---|---|
| Workflow | `.NET CI` run [47145754654](https://github.com/luqizheng/worldview/actions/runs/47145754654)，触发事件 `pull_request` |
| Commit | `head_sha=b3bd243ffa8b709452f70d3e3e773d1db1702495`，与审查对象一致 |
| 总体 | `status=completed`，`conclusion=success` |
| Debug | job `144393194701`，`windows-latest / Debug`，`conclusion=success`；Restore/Build/Test 步骤均 success |
| Release | job `144393195277`，`windows-latest / Release`，`conclusion=success`；Restore/Build/Test 步骤均 success |
| 测试命令 | workflow 指向完整解决方案：`dotnet test WorldView.sln --configuration Debug/Release --no-build --no-restore` |

数值计数说明：GitHub 未授权日志接口返回 403，check-run summary 为空，因此 **1,632 / 1,628** 来自仓库记录而非本次独立日志提取；本次独立确认到的是两个 job 与 Test 步骤均成功。

## 8. 风险与未覆盖范围

- 本次为静态复审 + CI 证据核对，未在仓库内重跑构建/测试，以避免修改工作区。
- Windows GUI 验收为产品负责人确认的 PASS，无新截图/环境元数据；本次未重做 GUI，也不把 CI 当作 GUI 证据。
- macOS 按 V1.0 范围明确排除。
- 15 秒 gate timeout 在极慢 runner 上有理论脆弱性，但当前精确 HEAD 两个配置均通过，不构成 Finding。

## 9. 最终裁决

**APPROVED_WITH_FOLLOW_UP**

三类结论明确区分，不混同：

| 结论类别 | 结果 |
|---|---|
| 代码审查结论 | 通过；强制项全部 PASS，无 P0/P1/P2，无未解决架构或数据正确性问题。 |
| 自动化测试结论 | 通过；精确 HEAD 的 Windows Debug/Release job 与 Test 步骤成功。 |
| Windows GUI 产品负责人验收结论 | PASS（负责人确认）；与代码审查、自动化测试分开记录。 |

唯一未收尾项为 P3 文档 CI 状态陈旧（I7-RV-007）。

## 10. 是否建议 PR #86 进入合并准备阶段

**建议进入合并准备阶段。** 建议在合并前或合并准备过程中同步修正 P3 文档证据；合并授权仍由产品负责人保留。若 HEAD 在文档修正后发生变化，只需针对新增文档差异做轻量复核，本技术结论不自动扩展到新 HEAD。
