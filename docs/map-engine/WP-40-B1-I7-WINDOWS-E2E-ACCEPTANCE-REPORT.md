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
