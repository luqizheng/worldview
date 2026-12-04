# WP-40-B1 I7 Windows V1.0 End-to-End Acceptance — Master Baseline Audit

Date: 2026-12-03  
Repository: https://github.com/luqizheng/worldview  
Baseline: `master` / merge commit `461aa8e62548fc7cf5ebdf88a3a70071d1e363be` (PR #84)  
Governing plan: `plan.md` §§2.3–2.4, 3, 10.36  
Governing taskbook: `WP-40-B1-IMPLEMENTATION-TASKBOOK-R13.md` §§8–9, 10.35  
Disposition: **BASELINE AUDIT COMPLETE — I7 ACCEPTANCE EVIDENCE NOT YET COMPLETE**

## 1. Baseline confirmation

The current master tree contains the integrated I1–I6 implementation and the Windows-only V1.0 policy. The PR #84 merge commit is `461aa8e62548fc7cf5ebdf88a3a70071d1e363be`.

The product remains a single-machine desktop application. I7 is an acceptance/evidence slice, not authorization to add renderer features, persistence schema, migrations, generalized concurrency, or new subsystems.

## 2. Production path verified by source inspection

The actual desktop composition root is wired to the real content pipeline:

1. `WorldView/src/WorldView.Desktop/Program.cs` constructs a session-bound `SqliteCoreDomainDatabase`.
2. Its `ContentScenePreparationFactory` synchronously calls `ReadMapSceneProjectionSourceUseCase.Execute` before asynchronous preparation begins.
3. The immutable preparation plan captures both authoritative identities: Map Initial State revision identity and active Spatial Reference definition identity. It also carries the declared extent from that same source read.
4. The asynchronous preparation loads actual content-addressed bytes from `session.AssetStore` through `LoadMapSceneGeometryAssetsUseCase.ExecuteAsync`, validates byte length/SHA-256/UTF-8/envelope/profile constraints, and projects the loaded geometry through `MapSceneContentProjector.Project`.
5. The factory is injected into `ProjectWorkspaceViewModel`; opening a new map creates a `MapViewportBinding` with content projection enabled and requests the initial scene.
6. `MapViewportBinding` routes the request through the existing per-viewport coordinator/publisher. `CaptureFrame` supplies the published immutable `SceneSnapshot` to the Desktop renderer.

The source path is therefore present in production composition; this finding is based on source inspection, not a claim that a real populated map has already been executed end to end.

## 3. Existing evidence inventory

The following focused tests exist on the audited master baseline:

| Layer | Existing evidence | Limitation for I7 |
|---|---|---|
| Infrastructure source read | `MapSceneProjectionSourceTests` | Covers empty-map identities and invalid/cross-project map rejection; does not build a populated geometry map |
| Application Asset loader | `MapSceneGeometryAssetLoaderTests` | Verifies actual bytes/hash/length/UTF-8/envelope with test Asset Store; does not start from persisted Domain map membership |
| Presentation projection | `MapSceneContentProjectorTests` | Covers empty source, exact Point/Line/Polygon projection, fail-closed cases and ordering; fixtures are prepared test inputs |
| Presentation assembly/publication | `ContentSceneAssemblerTests`, `ContentPublicationFreshnessTests` | Covers SCID/2, source identities, stale candidate rejection and last-known-good behavior; does not include the real Desktop composition root |
| Desktop source mutation | `MapViewportBindingSourceMutationTests` | Uses controlled preparation/test source; does not mutate a real SQLite-backed map and reload its Assets |
| Desktop rendering | `MapSceneRendererPixelTests`, `MapViewportBindingDefaultCameraFallbackTests` | Verifies real content SceneItems and pixels, order, STYLE-01, binary64 transform and camera fallback; snapshots are assembled directly by tests |
| Desktop pipeline/lifecycle | `DesktopPresentationPipelineIntegrationTests` A01–A10 and workspace lifecycle tests | Uses `TestSessions.CreateReadySession`, stub database/Asset Store, fake map query and scripted blank-scene preparation; proves VM/Binding/Runtime/Publisher/Renderer lifecycle, not real Domain-backed geometry |
| Viewport input | `MapViewportControlInputTests` | Covers pan, wheel zoom, resize, render-scaling changes, focus loss and detach/reattach in headless UI; not physical Windows monitor/DPI GUI acceptance |

## 4. Acceptance gap — do not overstate completion

No single existing test was found that executes the full populated-map chain:

**real SQLite Core Domain state → real File Asset Store bytes → production content preparation factory → Desktop map workspace open → SCID/2 SceneSnapshot publication → captured frame → actual Skia pixel rendering → workspace/tab close and resource disposal.**

The current evidence is strong at individual layer boundaries, but it does not yet prove the above end-to-end chain. This is the primary automated I7 gap.

Physical Windows GUI evidence is also not present in the inspected test suite. Headless tests cover input and render-scaling logic, but do not prove actual desktop-window behavior on a Windows machine with a recorded display scaling configuration.

No defect in the production path is asserted by this audit. These are evidence gaps, not proven implementation defects.

## 5. Required bounded I7 work

### 5.1 Add one real-content Desktop integration test

Add a focused integration test under `WorldView/tests/WorldView.Desktop.Tests/Presentation/` (name may be `DesktopRealMapContentEndToEndTests`) that:

1. Uses a temporary, real SQLite Core Domain database and a real file-backed Asset Store; do not use `StubPackageDatabase`, `StubAssetStore`, fake map membership, or preassembled SceneSnapshots for the central path.
2. Creates a valid project/map and authoritative active Map Initial State with a valid precision-profile Spatial Reference.
3. Publishes actual content-addressed geometry Assets and creates the corresponding authoritative POI, River and Landmass membership/manifests through supported Domain/Application operations.
4. Builds the same production content preparation factory used by `Program.CreateProjectWorkspaceViewModel`. Prefer extracting a small internal composition helper from `Program` if necessary, so the test invokes production wiring instead of copying its logic. Do not add a new runtime subsystem.
5. Opens the map through `ProjectWorkspaceViewModel.OpenMapAsync`, waits for the actual SCID/2 request to publish, and asserts the snapshot carries both expected source identities and the expected real Point/Line/Polygon SceneItems.
6. Captures a frame from the real `MapViewportBinding` and renders it through the actual `MapSceneRenderer` to an `SKSurface`; assert representative pixels/ordering using approved STYLE-01 semantics.
7. Exercises a source-changing Domain operation through `ExecuteMapSourceMutationAsync`, then proves the old candidate cannot publish and the refreshed snapshot reflects the new authoritative revision/geometry.
8. Closes the workspace through the normal ViewModel lifecycle and proves Binding/Coordinator/Publisher/Renderer and session-owned resources are disposed in the defined order.

The test must be deterministic, use explicit async gates rather than sleeps for interleavings, and clean up its temporary project/database/Asset files even on failure. If a supported Domain operation cannot create the required fixture, document the exact blocker before proposing any production change.

### 5.2 Complete exact-head Windows CI

Run complete solution Restore/Build/Test in Windows Debug and Release on the exact I7 candidate HEAD. Preserve the full run URLs, commit SHA, and test counts. macOS is not a gate.

### 5.3 Record manual Windows GUI acceptance

Use a real Windows desktop build and a populated test project/map containing POI, River and Landmass. Record exact Windows version/build, app configuration/commit, display scaling and monitor resolution. Verify:

- map opens and real content appears (not the demo fixture);
- pan and wheel zoom;
- window resize and display scaling behavior;
- initial loading and visible failure/retry behavior where reproducible;
- close map tab/workspace and reopen it;
- no stale content remains after a source-changing edit;
- close the project/application without resource or file-lock failures.

A check not executed must be marked NOT RUN with its reason; do not infer GUI success from headless tests.

## 6. Non-goals and review gate

- No macOS work before V1.0.
- No new map features, selection/editing UI, labels, culling, spatial index, LOD or performance subsystem.
- No schema/migration changes unless a proven current implementation defect makes them strictly necessary; first inspect dependencies and prefer no schema changes.
- No generalized concurrency, event bus, worker pool, distributed coordination or multi-user architecture.
- No use of the demo fixture as real-content evidence.

I7 can be declared complete only after the real-content integration test, exact-head Windows Debug/Release CI, recorded Windows GUI checks (or explicit NOT RUN disposition accepted by product owner), and independent technical review with no unresolved P0/P1/P2 findings.

## 7. Current disposition

**I7 is IN PROGRESS — BASELINE AUDIT COMPLETE; END-TO-END AUTOMATED AND GUI ACCEPTANCE EVIDENCE PENDING.**

The production composition root is wired to the real content path. Existing component tests pass through prior exact-head evidence, but this audit does not claim that the new I7 integration test, current master CI, or physical Windows GUI acceptance has passed.


## 8. Detailed implementation contract

The follow-on implementation task is `WP-40-B1-I7-REAL-CONTENT-DESKTOP-E2E-TASK.md`. It now specifies the supported fixture path in greater detail: real SQLite file, real FileAssetStore, profile installation through Map Profile Adoption (not direct profile insertion), persisted geometry-envelope validation evidence, formal POI/River/Landmass insertion, production composition reuse, actual Skia pixel rendering, source mutation freshness, and normal workspace/session disposal.

The task explicitly prohibits raw SQL fabrication of trusted envelope evidence, fake stores on the central path, preassembled SceneSnapshots, and sleep-based synchronization. If the existing supported services do not expose a viable fixture seam, implementation must stop and report the exact missing seam rather than bypassing Domain rules.

## 9. I7 implementation and automated evidence update — 2026-12-03

The real-content Desktop end-to-end test is implemented in PR #86, based on the integrated I7 audit baseline `af622d1e1843d1bece66467d9de5d7e383a7a277` (PR #85 merge).

Implementation:
- Production content preparation wiring was extracted to `WorldView/src/WorldView.Desktop/DesktopContentScenePreparationFactory.cs`. Both `Program` and the test invoke this same internal factory.
- `DesktopRealMapContentEndToEndTests.RealPopulatedMap_ProjectsPublishesRendersMutatesAndCloses` creates a real on-disk project/SQLite database and file-backed `FileAssetStore`.
- It creates a Map Extent, adopts the active Spatial Reference/precision profile through `MapSpatialReferenceService.AdoptDefinition`, and authors POI, River and Landmass through `AuthorFirstSliceGeometryUseCase`; no raw SQL, memory database or fake central-path store is used.
- It verifies SCID/2 and both authoritative source identities, exact object provenance, Point/Line/Polygon SceneItems and coordinates, actual `MapSceneRenderer` output on `SKSurface`, STYLE-01 pixel values and Point-over-River overlap order.
- It gates an old-source candidate across a real mutation, holds the new-source refresh to verify last-known-good retention, checks the refreshed geometry/revision, and requires the old request to finish as `Superseded` or `RejectedStale`.
- It closes the workspace/session and deletes the package root; failure cleanup releases gates and drains started work before closing the owning session.
- For physical GUI acceptance, `WV_I7_GUI_FIXTURE_OUT` optionally exports a separate copy of the populated package after session closure; the test's own temporary package is still deleted.

Exact-head automated validation:
- Commit: `b7a44746dc022462f824413de295d6a5bb2b54f7`
- Workflow: [47051000482](https://github.com/luqizheng/worldview/actions/runs/47051000482) — Windows Debug and Release Restore/Build/Test all succeeded.
- Debug: 1,628 passed, 0 failed.
- Release: 1,624 passed, 0 failed. The four-test difference is the repository's existing DEBUG-only test coverage.
- The focused Desktop test is included in both full-suite runs: 196 Debug tests and 192 Release tests, all passed.

## 10. Remaining acceptance gates

- Physical Windows GUI acceptance: **NOT RUN**. CI/headless tests are not physical GUI evidence. The required Windows version/build, app commit/configuration, monitor resolution and display scaling have not been recorded.
- Independent technical review of PR #86: **PENDING**. This implementation pass's source inspection is not represented as an independent reviewer approval.
- PR #86 remains OPEN / DRAFT and unmerged.

**Current disposition: I7 remains IN PROGRESS.** The real-content automated end-to-end path and exact-head Windows Debug/Release CI are complete for the current implementation HEAD; physical Windows GUI acceptance and independent technical review remain open.


## 11. Physical Windows GUI acceptance — 2026-12-03

This section records real observations from a Windows desktop session. It deliberately separates what was actually observed through the running application from what could not be verified. Headless CI is not substituted for GUI evidence.

### 11.1 Recorded environment

| Item | Observed value |
|---|---|
| OS | Microsoft Windows 11 专业版 (Professional) |
| Version / build | 10.0.26300 / 26300.9974 (DisplayVersion 26H2) |
| Session | Interactive, SessionId 1, `Environment.UserInteractive = true` |
| Display adapter | Microsoft Remote Display Adapter (primary) + AMD Radeon(TM) Graphics |
| Primary monitor bounds | 1536 × 960 (WinDisc), working area 1536 × 912 |
| Display scaling | 100% (DPI 96 × 96) — measured in-process from the Win32 desktop session |
| Secondary adapter resolution | 1024 × 768 (AMD Radeon) |
| App commit | `28588f756d294d98bd26feb223f7a7eee22695ab` (PR #86 HEAD at time of GUI run) |
| App configuration | Debug (`dotnet run --project WorldView.Desktop.csproj --configuration Debug --no-build`) |
| .NET SDK | 11.0.100 |

### 11.2 Fixture preparation

The focused real-content test was run with `WV_I7_GUI_FIXTURE_OUT` set and exported a populated package containing `manifest.json`, `project.sqlite` (573,440 bytes) and four content-addressed files under `Assets/sha256/`. The test itself passed (1 test, 0 failed) and deleted its own temporary package.

**P1 defect found and fixed during GUI acceptance:** the originally documented output path `...\.artifacts\i7-real-content` has no `.wvproject` suffix. Opening it in the real Desktop app failed with the status text `包校验失败：路径不是 .wvproject 包目录。` (`ProjectPackageValidator.ValidateAsync`, `ProjectPackageFormat.PackageSuffix`). The test's fixture export now normalizes the output path to carry the `.wvproject` suffix via `NormalizeGuiFixtureOutputPath`, with a focused `GuiFixtureOutput_CarriesPackageSuffix` theory. After the fix, running the same command produced `i7-real-content.wvproject`, which opened successfully in the real GUI and published the scene (see 11.3). All 4 focused tests pass after the fix.

### 11.3 GUI operations actually performed and observed

The Desktop app was launched as a real process (`WorldView.Desktop.exe`), created a `StartWindow` ("World View"), and its live control tree was inspected via Windows UI Automation. The exported fixture project was opened through the recent-project entry; the map was opened through the normal "打开地图" dialog.

| Check | Method | Observed result |
|---|---|---|
| App launches and shows Start window | Process + Win32 window enumeration | PASS — `WorldView.Desktop.exe` running; `StartWindow` hwnd present; UIA tree shows project-center controls |
| Real project opens from fixture | UIA select recent entry + "打开所选项目" | PASS — `ProjectWindow` "World View — 项目工作区" created; title shows `I7 real content` |
| Map dialog lists the real map | UIA "⌕ 打开地图 ^P" → dialog | PASS — `MapSummary { DisplayName = I7 populated map, DeclaredExtent = MapExtent { MinX=-100, MinY=-100, MaxX=100, MaxY=100 } }`, "共 1 个地图" |
| Real map opens and scene publishes | UIA select map + "打开" | PASS — status `工作区「I7 populated map」(...) 已打开。场景已发布（快照 v1）。`, `已打开 1 个工作区`, `缩放 100%` |
| Zoom controls respond | UIA invoke ＋ / − / 适应窗口 | PASS (control state) — zoom changed from 100% to 225%; "适应窗口" showed `适应窗口当前仅对已生成的 Demo 诊断地图可用（正式地图尚无权威显示范围）。` (existing product limitation, not I7 regression) |
| Mouse wheel zoom / drag pan | Win32 `mouse_event` wheel + left-drag over map | INCONCLUSIVE — zoom/coordinate text did not change; pointer-coordinate readout stayed `X —  Y —`. No visual confirmation possible (see 11.4). Not marked PASS. |
| Window resize rendering | Win32 `SetWindowPos` to 1100×700 | INCONCLUSIVE — window remained alive and responsive, no crash, but pixels could not be inspected. Not marked PASS. |
| Refresh / stale-content after edit | GUI edit path | NOT RUN — the current UI exposes no map-source editing control; cannot be exercised through the GUI. Headless E2E covers this separately. |
| Close workspace / reopen | UIA | PARTIAL — one workspace opened and reported `已打开 1 个工作区`; a dedicated close-then-reopen GUI cycle was not completed. Not marked PASS. |
| Clean exit | UIA `WindowPattern.Close()` on StartWindow | PASS — window removed, `WorldView.Desktop.exe` no longer in process list, exit code 0, no stderr output |
| Exceptions / resource release | stderr + process lifetime | PASS (observable) — no stderr output, no unhandled-exception log, process exited cleanly and the exported package directory remained usable/deletable |

### 11.4 GUI evidence limitation — stated honestly

Genuine pixel/screenshot evidence could **not** be captured in this session. All three available capture mechanisms failed at the OS level: `Graphics.CopyFromScreen` returned `句柄无效` (invalid handle), PrintScreen placed no image on the clipboard, and `mss`/GDI `BitBlt` failed. `PrintWindow` returned false and produced an all-black bitmap. The foreground window handle was 0 throughout. Therefore **visual confirmation of POI/River/Landmass colours and shapes on the physical desktop is NOT RUN**. The content path is proven by the automated Skia-pixel assertions in the E2E test, and the physical app demonstrably opened the real map and published a scene, but no claim is made that the on-screen pixels were visually inspected. Items marked INCONCLUSIVE or NOT RUN above remain open; nothing is inferred from headless tests.


## 12. Independent technical review and PR #86 final HEAD — 2026-12-03

### 12.1 CI at the actual PR HEAD

The PR body and prior sections cited implementation HEAD `b7a44746` ([workflow 47051000482](https://github.com/luqizheng/worldview/actions/runs/47051000482)). GitHub was re-queried: PR #86 HEAD was `28588f756d294d98bd26feb223f7a7eee22695ab` (three docs-only commits after `b7a44746`). CI at that HEAD: [workflow 47051594309](https://github.com/luqizheng/worldview/actions/runs/47051594309), Debug and Release both `success` (1,628 / 1,624 passed, 0 failed).

After the P1 fixture-path fix was pushed, the final PR HEAD became `dae860dde93a1cf13fdd1841e5eea49082f4ddde`. Full Windows Debug/Release CI was re-run at that exact HEAD: [workflow 47063118507](https://github.com/luqizheng/worldview/actions/runs/47063118507), both jobs `success`.
- Debug: 1,631 passed / 0 failed (Desktop suite 199).
- Release: 1,627 passed / 0 failed (Desktop suite 195; four DEBUG-only tests excluded).
- The +3 tests in each configuration are the newly added `GuiFixtureOutput_CarriesPackageSuffix` theory cases.

### 12.2 Technical review — SELF_REVIEW, not an independent approval

The 12 I7 criteria were examined against the incremental diff `af622d1e..dae860dd` (production factory, E2E test, Program call site; docs). **The same executor performed both the implementation fix and this review**, so per §8.6 of the mandatory review spec this is recorded as `SELF_REVIEW` and is **not** an independent technical review. The formal report is `docs/map-engine/WP-40-B1-I7-INDEPENDENT-REVIEW.md`; its verdict is **CHANGES_REQUIRED** with R-14 `BLOCKED` (GUI evidence unavailable; independence gate unmet). Do not treat this section as an independent approval.

Findings: no P0; the P1 fixture-path defect (§12.3) was fixed; one P2 (docs attributed CI to `b7a44746` instead of PR HEAD `28588f7`) was fixed; two P3 evidence-hardening suggestions remain open —
- last-known-good is verified only while a refresh is pending, not on the refresh-failure path (`MapViewportBinding.cs:495-514`);
- the Point-over-River overlap pixel probe sits at a shared endpoint with sub-pixel margin; a crossing geometry with interior samples is preferable.

### 12.3 P1 found during GUI acceptance (fixed)

- **I7-RV-001 / P1 (FIXED)** — documented GUI fixture export path had no `.wvproject` suffix; the real app rejected the package before loading content with `包校验失败：路径不是 .wvproject 包目录。`. Fixed by normalizing `WV_I7_GUI_FIXTURE_OUT` in `DesktopRealMapContentEndToEndTests.NormalizeGuiFixtureOutputPath` plus the `GuiFixtureOutput_CarriesPackageSuffix` theory. Verified: the corrected fixture opened in the real GUI, published the scene, and all 4 focused tests pass.

### 12.4 Current disposition

Gates reported honestly: real-content automated chain PASS; final-HEAD Windows Debug/Release CI PASS; physical GUI acceptance BLOCKED for visual confirmation (process/UIA evidence recorded, but all screen-capture APIs failed and the refresh/close-reopen cycle was not completed); independent review **NOT SATISFIED** (`SELF_REVIEW`, formal verdict `CHANGES_REQUIRED`, R-14 `BLOCKED`). The formal report is `docs/map-engine/WP-40-B1-I7-INDEPENDENT-REVIEW.md` (Review ID I7-RV-2026-12-03-001). **I7 is NOT complete.** PR #86 remains OPEN / DRAFT and unmerged, pending product-owner authorization. A genuinely independent reviewer and a GUI session with working screen capture are still required.


## 13. Final PR HEAD CI revalidation — 2026-12-03

The implementation and test source reviewed in §12 remains at **Reviewed Code HEAD** `dae860dde93a1cf13fdd1841e5eea49082f4ddde`. The current **Final PR HEAD** is `6f9be6d9037d3739822ebfa04e15e6c4bcb7316c`; the commits after the reviewed code HEAD are documentation-only, with no implementation/test source changes.

Exact Final PR HEAD CI: [workflow 47063953358](https://github.com/luqizheng/worldview/actions/runs/47063953358).
- Windows Debug: Restore PASS, Build PASS, Test PASS; job conclusion `success`.
- Windows Release: Restore PASS, Build PASS, Test PASS; job conclusion `success`.

The workflow job evidence confirms success for the full solution validation jobs. This addendum does not claim new test-count totals because the retrieved job summary did not expose test totals. CI does not close the physical GUI evidence gap.

**Current status is unchanged:** automated real-content chain PASS; exact Final PR HEAD CI PASS; physical GUI visual confirmation and GUI refresh/close-reopen remain BLOCKED or NOT RUN; independent technical review remains unsatisfied under the existing SELF_REVIEW report. I7 remains IN PROGRESS and PR #86 remains unmerged.


## 14. Refresh-failure LKG automated evidence — 2026-12-03

This section records **automated** evidence only. Nothing here upgrades the physical GUI observations in §11.

| Gate | Status at fix HEAD `a9bb383f` |
|---|---|
| Real on-disk project / SQLite / FileAssetStore / production preparation factory | PASS |
| Initial SCID/2 snapshot publication | PASS |
| Real source mutation (POI added, revision advanced) | PASS |
| Post-mutation refresh fails deterministically in content preparation before publication | PASS |
| Failure observable to caller (`State=Failed` + injected reason in `Diagnostic`) | PASS |
| Previously published snapshot still published | PASS |
| Snapshot revision, SCID/2 identity, geometry signature and item counts unchanged | PASS |
| No partial candidate publication or pollution of the old snapshot | PASS |
| Workspace/session close and temporary package deletion | PASS |

The new test is `DesktopRealMapContentEndToEndTests.RefreshPreparationFailure_PreservesLastKnownGoodSnapshot_AfterRealSourceMutation` in `WorldView/tests/WorldView.Desktop.Tests/Presentation/DesktopRealMapContentEndToEndTests.cs`. It reuses the existing `contentPreparationFactory` seam and the production `DesktopContentScenePreparationFactory`; the fault is raised in the test wrapper's `PrepareAsync` body after the real synchronous source capture, before the production plan loads Assets or a candidate is assembled. No production implementation, database schema or general-purpose fault-injection framework was introduced.

Focused runs: Debug 1/1 and Release 1/1 passed; ten consecutive Debug runs passed with explicit task gates and no sleeps. Full local Windows suites: Debug 1,632 / 0 failed (Desktop 200), Release 1,628 / 0 failed (Desktop 196). Local `TMP`/`TEMP` were redirected to a workspace directory because this sandbox denies system-temp `.spool` creation used by unrelated Field Package writer tests; CI ran with standard runner temp. Debug/Release builds had 0 errors and the modified file passed `dotnet format whitespace --verify-no-changes`.

Exact implementation HEAD `a9bb383fdf20ba18c8f5a986b6b70be65a712493` Windows CI: [workflow 47111629382](https://github.com/luqizheng/worldview/actions/runs/47111629382) — Debug and Release jobs both `success` (Restore, Build and Test).

Physical GUI refresh/close-reopen and visual pixel confirmation remain NOT RUN / BLOCKED for the reasons in §11.4. The formal review remains `SELF_REVIEW` with verdict `CHANGES_REQUIRED`; its addendum records the new automated evidence for I7-RV-003 only. **I7 remains IN PROGRESS; PR #86 remains OPEN / DRAFT and unmerged.**


## 15. Product-owner-confirmed manual Windows GUI acceptance — 2026-12-03

The product owner explicitly confirmed in the project conversation on 2026-12-03 that the Windows desktop GUI acceptance had already been manually performed and passed. This confirmation supersedes the earlier NOT RUN / INCONCLUSIVE GUI status recorded in §§11–14 for the acceptance decision; those earlier observations remain intact as historical evidence of the separate automation/capture session.

The owner confirmed the requested physical GUI acceptance scope:

- application startup and opening the real populated project/map;
- visual display of POI, River and Landmass content;
- mouse-wheel zoom and drag-pan;
- window resize and rendering response;
- content refresh;
- close and reopen behavior.

**Manual GUI acceptance: PASS — product-owner-confirmed.** This is an explicit product-owner attestation of completed manual verification, not a claim that the earlier AI automation session captured screenshots or independently observed those actions. No new screenshots, capture logs, Windows build, monitor resolution or display-scaling metadata were supplied with this confirmation; none are fabricated or inferred here.

This closes the product GUI acceptance decision for I7. It does not close the separate independent technical review requirement, does not upgrade the historical SELF_REVIEW report, and does not by itself declare I7 complete.

## 16. Overlap pixel-probe hardening and exact code-head CI — 2026-12-03

The initial overlap-probe hardening attempt at HEAD 80e7c2c changed the River to a horizontal segment through the POI, but its new sample coordinates did not correspond to rendered River pixels; exact-head CI failed in both configurations. A follow-up at 0c0aee9 moved the POI to an interior polyline vertex and sampled both sides, but the far-side exact pixel sample remained sensitive to rasterization. The final test-only correction at code/test HEAD 067ab198 uses the polyline (-20,10) → (0,10) → (40,40) → (100,40), places the POI at the interior vertex (40,40), keeps the previously stable near-side sample, and uses a bounded 7×7 pixel neighborhood with per-channel tolerance for the far-side anti-aliased stroke. The POI center remains an exact-color assertion.

Exact code/test HEAD Windows CI: [workflow 47122116681](https://github.com/luqizheng/worldview/actions/runs/47122116681) — Debug and Release both PASS.
- Debug: 1,632 passed / 0 failed; Desktop 200 passed.
- Release: 1,628 passed / 0 failed; Desktop 196 passed.

**I7-RV-004 is CLOSED at code/test HEAD 067ab198.** This is test-only assertion hardening; no production renderer behavior changed. The current final PR tree contains documentation-only commits after this code/test HEAD.