# WP-40-B1 I7 — Real-Content Desktop End-to-End Implementation Task

Date: 2026-12-03  
Base: master `af622d1e1843d1bece66467d9de5d7e383a7a277` (PR #85 merge; task originally audited against PR #84)  
Parent audit: `WP-40-B1-I7-WINDOWS-E2E-ACCEPTANCE-REPORT.md`  
Status: **IMPLEMENTED IN PR #86 — exact-head automated evidence recorded below; GUI acceptance and independent review remain open**

## 1. Objective

Add one deterministic Windows-runnable Desktop integration test proving the actual populated-map content path:

`real SQLite Core Domain` → `real file-backed FileAssetStore` → `Program production preparation composition` → `ProjectWorkspaceViewModel.OpenMapAsync` → `MapViewportBinding / SCID2 publication` → `SceneSnapshot` → `MapSceneRenderer / Skia pixels`.

This is a single-machine application. Use temporary isolated test directories and SQLite files. Do not add distributed coordination, generalized concurrency, background workers, or multi-user behavior.

## 2. Test location and production composition

Create:
`WorldView/tests/WorldView.Desktop.Tests/Presentation/DesktopRealMapContentEndToEndTests.cs`

Production composition currently lives in:
`WorldView/src/WorldView.Desktop/Program.cs` → `CreateProjectWorkspaceViewModel(IServiceProvider, ProjectSession)`.

The production factory is currently a local delegate inside this method. Extract only the content-preparation wiring into a small `internal` helper/factory in the Desktop assembly if needed, so both production and test call the exact same code. Keep ownership/session dependencies explicit. Do not copy the lambda into the test, use reflection, or make a second “test-only production-like” pipeline.

The helper must preserve the existing ordering:
1. synchronously call `ReadMapSceneProjectionSourceUseCase.Execute` against the session's `SqliteCoreDomainDatabase`;
2. capture Map Initial State and Spatial Reference identities plus declared extent into `ContentScenePreparationPlan`;
3. asynchronously load the referenced bytes through `session.AssetStore`;
4. call `MapSceneContentProjector.Project`;
5. return the existing background + content preparation output.
Do not move SQLite source capture behind the first Asset I/O await.

## 3. Real fixture construction

Use a temporary on-disk package root and database file, not `:memory:`, `StubPackageDatabase`, `StubAssetStore`, `MemoryAssetStore`, `FakeMapQueryService`, or scripted blank-scene preparation for the central test path.

Reuse established production services and proven fixture patterns rather than hand-writing SQL for normal domain facts:

- `SqliteConnectionAccess` + `SqliteCoreDomainDatabase` (internal visibility may require the existing test assembly friendship or a minimal internal test factory; do not make Infrastructure implementation public solely for the test).
- `ProjectRules.CreateProject` + `ProjectCreationPlan.Create` + `InsertProject`.
- `MapService.CreateMap` / `MapRules.CreateMap` + `CreateMapStructure`.
- Create and declare a valid Map Extent with `MapInitialStateService`.
- Install the map's coordinate precision profile using the only supported path, `MapSpatialReferenceService.AdoptDefinition`, after establishing a valid profile-free initial binding and an Extent. Do not insert a profile-bearing definition directly or bypass Profile Adoption.
- `FileAssetStore` for actual immutable content-addressed files.
- `AssetService.RegisterAsset`, actual byte digest verification, and the existing `ValidateGeometryAssetEnvelopeUseCase` / envelope evidence persistence path. The formal first-slice insertion gate requires both Verified Asset metadata and persisted envelope validation evidence; do not fake or skip this evidence.
- `ObjectIdReservationService.ReserveByTypeKey`, `Bind`, and `ObjectCreationService.InsertObject` for formal Object creation and same-Map registration + Initial State membership.

Populate all three accepted first-slice types in one map:
- `point_of_interest`: required role `location`, geometry family `point`;
- `river`: required role `centerline`, geometry family `line`;
- `landmass`: required role `extent`, geometry family `polygon`.

Each membership manifest must point to its registered Asset ID, exact content SHA-256, byte length, spatial-reference identity, and supported geometry schema. Use valid geometry JSON envelopes matching the active Spatial Reference and precision profile. Derive manifest and envelope shapes from existing tests and the Domain validators; do not invent alternate JSON fields.

If the existing application-level envelope validation path cannot be invoked in the Desktop test without a broad production refactor, stop and document the exact missing seam. Do not directly write trusted validation evidence with raw SQL to make the happy path pass.

## 4. Open and assert through the actual Desktop path

Construct a real `ProjectSession` using the same package/database/asset-store lifetime model as `OpenProjectUseCase`. Use a real `CoreDomainMapQueryService` and `CoreDomainWorkspaceContextResolver`. Call the real `ProjectWorkspaceViewModel.OpenMapAsync`.

Wait on explicit publication/task completion gates; do not use `Task.Delay`, sleeps, polling loops with timeouts as synchronization, or arbitrary dispatcher pumping.

Assert:
- workspace opens successfully and the normal ViewModel registers exactly one workspace/binding;
- the published result is SCID/2 and has the exact expected Map Initial State revision identity and Spatial Reference definition identity;
- the published `SceneSnapshot` contains the three expected object identities and Point/Line/Polygon geometry items;
- the content geometry is not the demo fixture and the test did not preassemble the SceneSnapshot;
- `MapViewportBinding.CaptureFrame` exposes the published snapshot and expected camera/transform state;
- the actual `MapSceneRenderer` draws to an `SKSurface`; assert representative non-background pixels for each geometry and a stable overlap/order assertion where geometry placement permits;
- use the approved STYLE-01 semantics; do not add new styling.

The assertions must fail if the production factory is replaced with blank-scene-only preparation, if the Asset Store returns missing or altered bytes, or if the source snapshot is stale.

## 5. Source mutation and freshness

Exercise one supported authoritative Domain operation that changes the active Map Initial State membership/revision after the initial render.

Use the normal `MapViewportBinding.ExecuteMapSourceMutationAsync` path and its established cancellation/invalidation contract. Gate the preparation candidate at a deterministic point (e.g. TaskCompletionSource with RunContinuationsAsynchronously), perform the mutation, then release the candidate.

Prove:
- a candidate based on the old source identities cannot become the current publication after mutation;
- the refreshed request captures the new revision identity;
- the new snapshot reflects the changed geometry/membership;
- last-known-good behavior remains as specified while refresh is pending/fails.

Do not introduce extra concurrency abstractions. The explicit gate exists only to make the lifecycle test deterministic.

## 6. Close and resource ownership

Close the map workspace using the normal `ProjectWorkspaceViewModel.CloseWorkspaceCommand` / `ProjectSession.CloseWorkspaceAsync` ownership path, then close the project/session. Verify:
- workspace and Binding lifecycle reach Closed/Disposed;
- request coordinator/publisher stop accepting work and release subscriptions/resources;
- SQLite connection is closed and temporary database can be deleted;
- Asset Store is disposed and temporary package root can be deleted;
- no manually duplicated Dispose calls are needed from the ViewModel/test.

Use `try/finally` / `await using` so cleanup happens after assertion failures too. Avoid asserting private implementation details when public lifecycle state or observable file deletion is sufficient.

## 7. Implementation boundaries

Allowed:
- one narrowly scoped internal production composition helper;
- one end-to-end integration test and minimal test fixture helpers;
- additional assertions required to expose a genuine defect in the existing content path.

Not allowed:
- changes to database schema or migrations;
- bypassing Profile Adoption or envelope validation;
- changing authoritative Domain ownership rules for test convenience;
- demo fixtures as real-content evidence;
- macOS support/CI/testing;
- new rendering features, selection/editing, labels, culling, spatial index, LOD;
- generalized concurrency or new runtime subsystems.

If the supported service path makes the fixture too expensive or impossible, report the precise boundary and propose the smallest architecture correction before coding around it.

## 8. Required validation and evidence

On the exact final PR HEAD:
1. Run focused Desktop test in Debug and Release.
2. Run full solution Restore/Build/Test in Windows Debug and Release.
3. Record exact commit SHA, workflow run URLs, result and test counts.
4. Ensure temporary SQLite and Asset files are removed after both success and injected failure.
5. Update the I7 report with exact automated evidence.

Physical Windows GUI acceptance is a separate required gate and must record Windows version/build, app commit/configuration, monitor resolution and display scaling. Headless CI cannot satisfy this gate.

## 9. Completion criteria

The task is not complete until the real populated-map test proves the complete path, exact-head Windows Debug/Release pass, Windows GUI evidence is recorded (or explicitly marked NOT RUN with product-owner disposition), and an independent review finds no unresolved P0/P1/P2.

Until then, I7 remains IN PROGRESS.

## 10. Implementation evidence and remaining gates — 2026-12-03

Implementation PR: [#86](https://github.com/luqizheng/worldview/pull/86), branch `feat/wp-40-b1-i7-real-content-desktop-e2e`.

Exact implementation HEAD: `b7a44746dc022462f824413de295d6a5bb2b54f7`.

Files:
- `WorldView/src/WorldView.Desktop/DesktopContentScenePreparationFactory.cs` — the internal production composition helper shared by `Program` and the integration test.
- `WorldView/src/WorldView.Desktop/Program.cs` — production composition now calls that helper.
- `WorldView/tests/WorldView.Desktop.Tests/Presentation/DesktopRealMapContentEndToEndTests.cs` — one full real-content Desktop E2E test.

Exact-head Windows CI: [Workflow 47051000482](https://github.com/luqizheng/worldview/actions/runs/47051000482) — Restore, Build and full solution Test passed in both configurations.
- Debug: 1,628 passed, 0 failed (Desktop suite: 196 passed).
- Release: 1,624 passed, 0 failed (Desktop suite: 192 passed; four existing DEBUG-only tests are excluded).

The E2E path uses a real on-disk SQLite package and file-backed Asset Store, supported Map Extent and Spatial Reference Profile Adoption services, and formal first-slice geometry authoring. Set `WV_I7_GUI_FIXTURE_OUT` to an unused path outside the test's temporary root to export a separate populated package copy for physical GUI acceptance; the test still deletes its own temporary package. The export path is normalized to carry the `.wvproject` directory suffix (`ProjectPackageFormat.PackageSuffix`), because the real Desktop app rejects any package directory without it. It exercises the shared production preparation factory, SCID/2 source identities, real SceneItems and Skia pixels, Point-over-River draw order, a source mutation, a gated refresh proving last-known-good retention, stale-request terminal state, and workspace/session/file cleanup.

Update — 2026-12-03 (see acceptance report §§11–12):
- The PR HEAD was `28588f756d294d98bd26feb223f7a7eee22695ab` (three docs-only commits after `b7a44746`); CI at that HEAD was [workflow 47051594309](https://github.com/luqizheng/worldview/actions/runs/47051594309), Debug/Release both success (1,628 / 1,624 passed, 0 failed). After the P1 fixture-path fix the final HEAD is `dae860dde93a1cf13fdd1841e5eea49082f4ddde`, with full CI re-run at that exact HEAD in [workflow 47063118507](https://github.com/luqizheng/worldview/actions/runs/47063118507): Debug 1,631 / Release 1,627 passed, 0 failed.
- A P1 fixture-path defect was found during physical GUI acceptance and fixed: without the `.wvproject` suffix the exported package was rejected by `ProjectPackageValidator`. Fixed by `NormalizeGuiFixtureOutputPath` plus the `GuiFixtureOutput_CarriesPackageSuffix` theory; all 4 focused tests pass and the corrected fixture opened and published a scene in the real app.
- Physical Windows GUI acceptance is **BLOCKED for visual confirmation**: environment recorded (Windows 11 26H2 build 26300.9974, 1536×960, 100% scaling, Debug, commit above); app launch, project open, map open/scene publish, zoom controls, clean exit and no-stderr observed through process/UIA evidence. Visual pixel confirmation of POI/River/Landmass, wheel/pan, resize rendering and GUI refresh/close-reopen are NOT RUN/INCONCLUSIVE because every screen-capture API failed in this session and the UI has no GUI edit control. No GUI result is inferred from CI.
- Independent technical review is **NOT SATISFIED**: the same executor performed the fix and the review, so it is `SELF_REVIEW`. The formal report `docs/map-engine/WP-40-B1-I7-INDEPENDENT-REVIEW.md` (I7-RV-2026-12-03-001) records verdict **CHANGES_REQUIRED** with R-14 `BLOCKED`. No P0; P1: I7-RV-001 fixed, I7-RV-005 and I7-RV-006 open; P2 I7-RV-002 fixed; P3 I7-RV-003/004 open.
- PR #86 remains OPEN / DRAFT and is not merged.

Therefore I7 remains **IN PROGRESS**, not complete.


## 11. Final PR HEAD and CI synchronization — 2026-12-03

The code reviewed by the current report is **Reviewed Code HEAD** `dae860dde93a1cf13fdd1841e5eea49082f4ddde`. The current **Final PR HEAD** is `6f9be6d9037d3739822ebfa04e15e6c4bcb7316c`; intervening commits changed documentation only, not the implementation/test source.

Exact Final PR HEAD Windows CI is [workflow 47063953358](https://github.com/luqizheng/worldview/actions/runs/47063953358): Debug and Release jobs both completed Restore, Build and Test successfully. The latest job summary did not expose test counts, so no new totals are asserted here.

This synchronization does not change acceptance criteria. Physical GUI visual confirmation and GUI refresh/close-reopen remain incomplete, and the existing SELF_REVIEW does not satisfy independent review. I7 remains IN PROGRESS.


## 12. Refresh-failure LKG regression fix — 2026-12-03

Independent-review finding I7-RV-003 (P3) identified that last-known-good retention was proven only while a refresh was pending or superseded, not when post-mutation content preparation fails. Source inspection confirmed the production path already returns `State=Failed` before assembly and `SceneSnapshotPublisher.TryPublish`, and that mutation invalidation retains `Publisher.Current`; therefore **no production implementation change was needed**. The gap was missing automated evidence.

Added to `WorldView/tests/WorldView.Desktop.Tests/Presentation/DesktopRealMapContentEndToEndTests.cs`:

- `RefreshPreparationFailure_PreservesLastKnownGoodSnapshot_AfterRealSourceMutation` — a second real-content Desktop E2E test using a real on-disk `.wvproject`, real SQLite Core Domain state, real `FileAssetStore`, supported Map Extent / Spatial Reference Adoption / first-slice authoring services, and the production `DesktopContentScenePreparationFactory`.
- The existing `contentPreparationFactory` delegate seam is reused. The first request publishes the real initial SCID/2 snapshot. After a real POI mutation advances the authoritative revision, the second request still performs the real synchronous source capture and SCID/2 activation, then fails deterministically inside `PrepareAsync` before the production plan loads Assets or assembles a candidate. No production API, schema, retry mechanism or generalized fault-injection framework was added.
- The caller observes `RefreshRequest.Outcome.State == Failed` with the injected reason in `Diagnostic`, and `MapViewportBinding.LastRequestOutcome` records the same failure. Nothing is silently swallowed.
- The previously published snapshot is asserted by reference identity, `SnapshotVersion`, SCID/2 content identity, Map Initial State revision, Spatial Reference identity, geometry/item signature, item counts, `Publisher.PublishedCount`, `Publisher.PublishedVersion`, `VersionsAllocated`, `RejectedPublicationCount` and `ContextSwitchClearCount`. The mutated POI is absent. A dedicated gate proves the old snapshot remains published while the failing preparation is pending.
- The workspace and session are closed through the normal lifecycle; the package directory and temporary root are deleted, demonstrating SQLite and Asset-store handles are released.

Verification:

- Focused test: Debug 1/1 passed; Release 1/1 passed. Ten consecutive Debug runs passed (2.4–3.0 s each), with no sleep-based or timing-dependent synchronization.
- Full local Windows suites: Debug 1,632 passed / 0 failed (Desktop 200); Release 1,628 passed / 0 failed (Desktop 196). Local runs redirected `TMP`/`TEMP` into the workspace because this sandbox denies system-temp `.spool` creation used by unrelated Field Package writer tests; CI uses the normal runner temp directory.
- Debug and Release solution builds: 0 errors. `dotnet format whitespace --verify-no-changes` on the modified test file: clean.
- Implementation/test HEAD: `a9bb383fdf20ba18c8f5a986b6b70be65a712493`.
- Exact-head Windows CI: [workflow 47111629382](https://github.com/luqizheng/worldview/actions/runs/47111629382), Debug 1,632 / Release 1,628 passed, 0 failed.

This closes the automated refresh-failure LKG evidence gap only. Physical Windows GUI visual confirmation, GUI refresh/close-reopen, and a genuinely independent review remain open; I7 is still IN PROGRESS and PR #86 remains OPEN / DRAFT and unmerged.
