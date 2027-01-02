# World View — Product Development Roadmap

- Version: 2.5
- Date: 2026-12-02
- Status: Project-level execution baseline; phase details are refined through versioned design contracts before implementation
- Product: World View — local-first desktop software for creating, editing, reconstructing and presenting fictional or historical worlds and maps
- Target platforms: Windows for V1.0; macOS is deferred until after V1.0 and is not part of current implementation or acceptance.
- Application direction: C# / Avalonia desktop application; local project data
- Planning authority: This file is the top-level development sequence. Domain-specific contracts remain authoritative for their own semantics.
- Scope: Product design, architecture, implementation, verification, integration and release preparation

---

## 1. Purpose

The repository has accumulated substantial domain, application, map-editor, interaction, terrain, map-generation and rendering design documents. Those documents describe important parts of the product, but they do not by themselves provide one end-to-end development sequence.

This roadmap connects them into a product delivery plan. It defines:
- what must be designed before code is written;
- the order in which software capabilities are implemented;
- the sequential order in which work packages are designed, implemented, reviewed and integrated;
- the dependencies and integration gates between work packages;
- what evidence is required before a phase is considered complete.

This is a living execution plan. A phase is not complete merely because its design document or developer prompt exists.

## 2. Product and engineering principles

### 2.1 Product shape

World View is a local-first desktop application for a single primary user. It is not a SaaS platform and does not require a server-side multi-tenant architecture or real-time multi-user collaboration.

The product should allow a creator to:
1. create and manage a local world/map project;
2. create, edit, organize and inspect map content;
3. work with geography, terrain, natural features, settlements, buildings and interiors at appropriate scopes;
4. preserve formal data, history and project files reliably;
5. view maps at multiple scales with useful visual styles;
6. generate or transform content with optional AI assistance;
7. export useful map and layout outputs.

Manual/core map creation must remain usable without an LLM, external Agent, MCP, Codex or Claude Code.

### 2.2 Authority and architecture

- Core Domain owns formal map identity, geometry, relationships, commands, history and authoritative state.
- Application services coordinate use cases and persistence; UI code must not write database records directly.
- Map Engine owns spatial calculations, coordinate transforms, geometry operations and derived spatial indexes.
- Presentation/Renderer consumes immutable, versioned presentation snapshots; it never owns formal map truth.
- Field Packages and other assets have explicit immutable/versioned ownership and integrity rules.
- AI proposes or requests controlled operations through application/domain interfaces. It does not directly mutate authoritative storage.
- Avalonia is the desktop shell/viewport host. Skia is the leading V1 2D rendering candidate behind a replaceable boundary, subject to platform proof.

### 2.3 Project stage constraints

This project is still under development and has not been formally released. There are no production customers, formal users or historical business datasets that require compatibility guarantees.

Therefore:
- prefer the best coherent architecture over preserving unused interim implementations;
- remove or reshape unused tables, APIs and migrations when a better design is justified;
- do not introduce dual-write, dual-schema, complex backfills or compatibility layers without a real need;
- still protect active developer/test assets, build infrastructure and external dependencies;
- destructive changes require dependency checks and tests, not assumptions.

### 2.4 Single-machine execution and runtime asynchrony

Development and integration work is executed sequentially. Do not plan concurrent multi-agent work, simultaneous implementation branches or parallel work-package lanes as a project requirement. Complete, review and integrate one work package before starting the next dependent package.

The application is single-user/single-machine. Runtime asynchronous operations still interleave: UI events, background preparation, cancellation, file operations and window lifecycle can race. Handle those lifecycle and thread-safety cases correctly, but do not introduce distributed, multi-user or generalized concurrency infrastructure.

## 3. Delivery strategy

Use a design-first, vertical-slice delivery strategy:

1. Establish product behavior and acceptance scenarios.
2. Confirm the owning architecture and contracts for each capability.
3. Implement the smallest end-to-end slice through UI → Application → Domain → persistence/read model → presentation where applicable.
4. Add automated tests and failure-path evidence with the implementation, not afterward.
5. For V1.0, run mandatory CI on Windows Debug and Windows Release. macOS implementation, CI and acceptance are deferred until after V1.0; see §10.36.
6. Expand capability only after the vertical slice is stable.

Avoid two extremes:
- do not attempt to implement every domain subsystem before a usable application exists;
- do not build UI prototypes that bypass domain authority and later require a rewrite.

Each work package must contain both a design output and an implementation/verification output, unless it is explicitly an architecture-only or research spike.

## 4. Current baseline and in-flight work

The following is the planning baseline inferred from the repository documentation and known current work. It is not a substitute for reviewing current source code and PRs before starting each task.

| Area | Existing baseline | Roadmap treatment |
|---|---|---|
| Core Domain CD-01/CD-02 | Persistence, object/type authority, geometry/asset foundation and Building/Cave descriptor adoption are documented as implemented; CD-02 final report records 381/381 tests with conditions | Do not restart. Audit remaining gaps and close only the dependencies needed by the next vertical slice |
| Application Foundation AF-01/AF-02 | Project package, application/session lifecycle and Asset Store foundation are documented as implemented, with platform and integration conditions | Reuse; verify current code and close real gaps |
| ME-01 through ME-06 | Broad map-editor, terrain, geometry, interaction, Building/Cave and acceptance contracts exist | Reconcile into a product capability sequence; do not blindly re-author |
| ME-07 / PRA | Rendering architecture and implementation sequencing exist; PRA-01 is the snapshot foundation; PRA-02 onward require evidence and dependency gates | Execute in the order defined below |
| Spatial Chunk & LOD | Contract V0.1 merged by PR #41 at `73da06f0ef143c9a2df9a690aaed0acf1268e6e6`; it is a presentation design contract, not an implementation | Use as PRA-05 design authority; implementation remains gated by PRA-02/03 correctness and representative fixtures |
| WP-RA-02-A | Desktop presentation integration merged by PR #40 at `6ec34ea`; BASELINE-01 source audit verified the integrated pipeline and test evidence | Reuse the existing implementation; do not reimplement PRA-01/viewport plumbing |
| macOS | Deferred until after V1.0 by product-owner decision | No macOS implementation, CI, testing, packaging or acceptance before V1.0; reassess separately post-V1.0 |

At the start of each phase, verify the actual default-branch code, open PRs, CI and relevant implementation reports. Never infer implementation completion from a document's existence.

## 5. Product milestones

| Milestone | Product outcome | Exit condition |
|---|---|---|
| M0 — Executable roadmap | One approved project sequence, ownership and task rules | This plan reviewed and merged; in-flight work reconciled |
| M1 — Reliable project foundation | Create/open/save/close a local project and map without bypassing Core Domain | V1.0 lifecycle acceptance passes on Windows; macOS is deferred until after V1.0 |
| M2 — Usable map workspace | Open a map, navigate, inspect layers/objects and perform basic manual edits | A user can create, edit, save, close and reopen a basic map |
| M3 — Production map viewport | Correct, responsive multi-scale 2D renderer with vector and raster presentation | Renderer correctness, lifecycle and benchmark gates pass |
| M4 — Geography authoring | Create and edit land/water, elevation, terrain, rivers and other natural geography | Terrain/field authoring vertical slices pass and persist correctly |
| M5 — Settlement and built environment | Create settlements, roads, buildings, interiors and caves | Exterior/interior authoring flows pass through Domain Services |
| M6 — World creation workflow | Guided initialization, map generation and optional AI assistance | Generated proposals can be reviewed, validated and applied safely |
| M7 — Authoring and export workflow | Layout, annotation, print/export and project interchange | Reproducible exports and project recovery pass |
| M8 — V1 release candidate | Stable Windows application with documented limitations | Windows V1.0 release acceptance matrix passes; macOS is a separate post-V1.0 evaluation |

Milestones are capability outcomes, not calendar promises. A milestone may contain several design and implementation packages.

## 6. Phased development roadmap

### Phase 0 — Establish the project execution baseline

**Status: COMPLETE — PR #44 merged at `89fb266` (2026-11-27).**

**Goal:** turn the existing design documents and implementation history into one controlled development programme.

**Completed outputs**
- Root `plan.md` established as the top-level sequence (PR #42).
- WP-RA-02-A / desktop presentation integration reconciled as complete (PR #40).
- Spatial Chunk & LOD Contract V0.1 reviewed and merged as design authority (PR #41).
- BASELINE-01 source audit and capability/dependency/gap evidence produced against `6ec34ea`.
- Post-PR #41 baseline and PRA-05 admission gates recorded in this PR.
- Execution policy corrected to one work package at a time, retaining required runtime async/lifecycle correctness.

**Exit criteria**
- The baseline synchronization in PR #44 is merged to the default branch.
- PRODUCT-01 is the next work package and its prerequisites are explicit.


### Phase 1 — Product requirements and end-to-end UX design

**Status: PRODUCT-01 COMPLETE — PR #45 merged at `edb978ee12e8401a92eb5108b91b33224e3a23b5` (2026-11-27).**

The approved M1/V1 scope and E2E-01..09 acceptance baseline is `docs/product/PRODUCT-01-v1-scope-and-acceptance.md`.

**Product decision:** deliver M1 — Basic Map Application as an internal usable gate, then V1 — Basic Map Editor with a minimum complete manual authoring loop. V1 is not satisfied by a map-management shell or blank viewport. See `docs/product/PRODUCT-01-v1-scope-and-acceptance.md` for scope, non-goals and E2E-01 through E2E-09.

**Goal:** define the first usable product, not just subsystem APIs.

**Design work**
1. Define the V1 user journeys:
   - create a project;
   - create/open a world map;
   - navigate and change map scale;
   - create and edit basic map objects/geometries;
   - organize layers and inspect object properties;
   - save, close and reopen;
   - recover from invalid input or interrupted operations.
2. Define the initial map-authoring capability set and explicitly defer advanced features.
3. Define the main desktop shell and map workspace information architecture.
4. Define empty, loading, error, read-only, editing, saving and recovery states.
5. Define keyboard, pointer, accessibility and high-DPI behavior.
6. Produce low-fidelity interaction flows/wireframes before detailed visual polish.

**Implementation work**
- No broad UI implementation before the main flows and interaction contracts are approved.
- A small disposable UI spike is allowed only to validate a risky Avalonia interaction or rendering assumption.

**Exit criteria**
- A testable V1 scope and acceptance scenario set exists.
- The basic map workspace and object-editing flows are unambiguous.
- Product-critical unknowns are recorded with owners and resolution gates.

### Phase 2 — Architecture reconciliation and technical foundation audit

**Status: ARCH-01 AUDIT AND PRODUCT DECISIONS COMPLETE — audit PR #46 merged; accepted decisions recorded in `docs/architecture/ARCH-01-decisions-accepted-v1.0.md` (2026-11-27).**

Audit: `docs/architecture/ARCH-01-cross-domain-dependency-and-reconciliation-v0.1.md`. Product-owner decisions are accepted and binding: `docs/architecture/ARCH-01-decisions-accepted-v1.0.md`. The prior decision-gate proposal remains as historical decision context.

**Goal:** verify that the existing architecture can support the Phase 1 journeys without contradictory ownership or missing formal operations.

**Design work**
- Map each user journey to Application Services, Domain Services, persistence, spatial services and presentation.
- Reconcile ME-01/02/03/04/05/06/07 with Core Domain and AF-01/02.
- Identify required formal operations and their atomicity/history semantics.
- Verify project package, Asset Store, database, migrations and recovery boundaries.
- Verify target framework, SDK, Avalonia and Skia package matrix from the actual repository. Resolve the recorded framework mismatch at repository level before renderer integration.
- Identify which existing design contracts are Accepted/Frozen versus working proposals.

**Implementation work**
- Close only proven foundational defects and missing ports required by the first vertical slice.
- Add architecture-level integration tests for Project → Map → Domain read/write → persisted state → reopen.
- Do not add new infrastructure or services where in-process modules suffice.

**Exit criteria**
- No unresolved ownership conflict blocks the first vertical slice.
- Repository build/test baseline is reproducible.
- Windows and macOS validation environments are identified.
- Required missing Domain operations are prioritized and bounded.

### Phase 3 — Core Domain and persistence completion for map authoring

**Status: FOUNDATION-01A COMPLETE; FOUNDATION-01B COMPLETE; FOUNDATION-01C COMPLETE — PR #56 merged at `f9a1c961277f16096bdce79b190712e10374c19c` (2026-11-29).** The 01C design was merged by PR #55 at `2b80132` (2026-11-28) with review amendments 01C-REVIEW-01…08 incorporated. Default Spatial Reference and durable baseline revision foundations are integrated. Geometry Asset publication is implemented on branch `foundation-01c-geometry-asset-publication`; implementation evidence is in `docs/architecture/FOUNDATION-01C-geometry-asset-publication-implementation-v0.1.md`. Independent review found a P1 geometry-less first-slice insertion gap; FOUNDATION-01C-R1 moved the required-geometry gate into the Core Domain formal insertion boundary. A second P1 found that Verified only proved byte/hash agreement; FOUNDATION-01C-R2 separated Asset integrity from geometry envelope semantic validation, persisted immutable envelope evidence bound to the Asset content hash, and made both the Domain gate and the SQLite transaction require it. A third P1 found that the envelope's `axis_order` and `unit` were parsed but never carried into the proof, the evidence or the authorization rules; FOUNDATION-01C-R2.1 adds both as evidence facts and requires them to equal the Map Spatial Reference's axis order and coordinate unit, with closed vocabularies (`XY`/`YX`, `world-unit`) enforced by the validator and by the evidence-table CHECKs. Independent final review passed; all closure findings are resolved and the work package is integrated.

**Current work package: PRA-02 / WP-30C**

- Source audit and gap matrix: `docs/architecture/FOUNDATION-01-source-audit-and-gap-matrix-v0.1.md`.
- FOUNDATION-01A implementation contract: `docs/architecture/FOUNDATION-01A-default-spatial-reference-implementation-v0.1.md`.
- FOUNDATION-01B revision/cursor design: `docs/architecture/FOUNDATION-01B-durable-baseline-revision-design-v0.1.md`.
- FOUNDATION-01B implementation report: `docs/architecture/FOUNDATION-01B-durable-baseline-revision-implementation-v0.1.md`.
- FOUNDATION-01C source audit and geometry publication design: `docs/architecture/FOUNDATION-01C-geometry-asset-publication-design-v0.1.md`.
- FOUNDATION-01C implementation report: `docs/architecture/FOUNDATION-01C-geometry-asset-publication-implementation-v0.1.md`.
- Authoritative time-zero baseline and geometry publication contract: `docs/core-domain/FOUNDATION-01-time-zero-baseline-contract-v1.0.md`.
- Binding product decisions remain in `docs/architecture/ARCH-01-decisions-accepted-v1.0.md`.

**Goal:** implement the accepted Map creation, Spatial Reference, durable time-zero baseline revision, Undo/Redo and immutable geometry publication foundations required by the first manual authoring slice.

**Sequential implementation gates**
1. **FOUNDATION-01A — Default Spatial Reference:** COMPLETE — merged in PR #50 (`02adf552`). Create and bind the immutable 2D Local Cartesian / XY / `world-unit` Map-local definition in the same transaction as Map, root History, Calendar and day-zero configuration. Precision policy remains unspecified; Field Revision publication that requires it must fail closed.
2. **FOUNDATION-01B — Durable baseline revisions:** COMPLETE — PR #54 merged at `671cd862`. Map creation atomically establishes the baseline identity, empty revision zero and active cursor; mutable baseline/member storage is retired by the convergence migration; authoritative reads resolve through immutable revision snapshots and edits append immutable revisions behind expected active-revision/cursor CAS checks with deterministic Core Domain Undo/Redo/redo-branch selection.
3. **FOUNDATION-01C — Geometry Asset publication:** COMPLETE — PR #56 merged at `f9a1c961277f16096bdce79b190712e10374c19c` after independent closure review — authoritative contract `docs/architecture/FOUNDATION-01C-geometry-asset-publication-design-v0.1.md` merged by PR #55 at `2b80132` (review amendments 01C-REVIEW-01…08 incorporated). Scope: revision-scoped typed Asset references (`core_map_initial_state_revision_asset`), Geometry Component manifests under `geometry_components`, required-roles-only projection, precision-profile fail-closed gate, component identity no-reuse, read-path re-projection, v2 fingerprint composition, atomic publication for POI/River/Landmass membership and Object insertion, and Asset orphan reconciliation. Implementation, real-SQLite tests, failure injection and local Windows Debug/Release evidence are on branch `foundation-01c-geometry-asset-publication`; see `docs/architecture/FOUNDATION-01C-geometry-asset-publication-implementation-v0.1.md`. FOUNDATION-01C-R1 additionally enforces first-slice registration, complete required geometry, precision profile and Verified Asset at the Core Domain `InsertObject` boundary, with 14 Domain and 6 real-SQLite insertion-boundary tests. FOUNDATION-01C-R2 adds immutable `core_asset_geometry_validation` evidence bound to the Asset content hash, requires it in both the Domain gate and the SQLite transaction, and proves the R2-NEG-01…10 matrix plus reopen and evidence-immutability cases through the low-level `InsertObject` API. FOUNDATION-01C-R2.1 additionally records the envelope `axis_order` and `unit` in the immutable evidence, compares them with the Map Spatial Reference in both the Domain gate and the SQLite transaction, and proves the R2.1-NEG-01…04 matrix through the same low-level API. R2.2 makes the validator vocabularies immutable (`FrozenSet`), projects them into the EF CHECK expressions and the executable SQLite evidence-table DDL through one shared helper, and proves enum-mirror, EF-model and real-SQLite accept/reject consistency with tests. Not marked VERIFIED or COMPLETE until PR CI and independent re-review pass.

**Design constraints**
- Use the accepted descriptor types and only their required geometry roles.
- Workspace layer/group/order/visibility/expanded/active-layer state remains presentation state, not Core Domain data.
- Precision profile numeric values, tolerances and valid extent remain gated by DESIGN-EXTENT / PRA-03; do not invent them here. FOUNDATION-01A separates the coordinate frame from its optional precision policy.
- No Command/Event is created for time-zero baseline edits.
- Keep file publication outside short SQLite write transactions; all formal metadata, revision, links and cursor changes commit atomically.
- This is a single-machine application; do not add distributed or multi-user concurrency infrastructure.
- The project is unreleased and has no historical customer data; reshape unused schema and migrations directly after dependency/test checks.

**Phase 3 overall goal:** provide complete authoritative operations needed by the initial map editor. FOUNDATION-01 is a prerequisite, not the entirety of Phase 3.

**Remaining Phase 3 design work**
- Review outstanding commands/events/state changes, relationships, checkpoints and field dataset authority where required by the actual source baseline.
- Define validation/error contracts and stable identity rules for each subsequent vertical slice.
- Reassess interim schema/API that is unused and can be simplified before release.

**Exit criteria**
- All operations required by basic manual map-authoring scenarios have formal Domain Services.
- Formal writes are atomic and history behavior is deterministic.
- No UI-direct persistence path exists.
- Tests prove success, rejection, rollback, retry and recovery behavior.

### Phase 4 — Desktop application shell and project lifecycle

**Goal:** make the application reliably usable as a Windows/macOS desktop program.

**Design work**
- Confirm AF-01/AF-02 lifecycle contracts and project package format.
- Define startup, project selection, create/open/close, session ownership, unsaved changes and shutdown.
- Define error reporting, diagnostics and local file recovery behavior.

**Implementation work**
- Verify and complete the existing Application Foundation rather than rebuilding it.
- Complete project create/open/save/close and map workspace session wiring.
- Integrate real Core Domain services with project package and Asset Store.
- Add UI shell, navigation, project/map workspace and basic inspector surfaces.
- Validate clean install/build/startup and project round-trip on Windows and macOS.

**Exit criteria**
- A project can be created, closed, reopened and validated without manual database intervention.
- Session shutdown/cancellation does not leak resources or publish late results.
- Platform-specific packaging and file-system behavior are documented.

### Phase 5 — Map Engine spatial and geometry foundation

**Goal:** make spatial behavior correct and reusable independently of UI and renderer backend.

**Design work**
- Reconcile CRS/Map Space, precision, coordinate transforms and geometry contracts.
- Define geometry service APIs for predicates, measurement, clipping, simplification, hit testing and snapping.
- Define spatial-index lifecycle and invalidation.
- Define source geometry versus derived geometry rules, including Bézier handling and topology preservation.
- Define deterministic interaction result ordering and query freshness.

**Implementation work**
- Implement/verify typed coordinate spaces and transform pipeline.
- Implement geometry operations and validation required by the editor.
- Implement spatial index adapters and broad-phase/narrow-phase query path.
- Implement hit-test/snap candidate evaluation through spatial services.
- Add property-based, boundary, precision, topology and deterministic tests.

**Exit criteria**
- Geometry semantics do not depend on Avalonia or Skia.
- Queries return stable source identities and are revalidated before formal apply.
- Boundary, precision and topology tests pass.

### Phase 6 — Production map rendering

**Goal:** deliver a correct, multi-scale, high-density 2D viewport.

**Design sequence**
1. Review and close PRA-01 Presentation Context & Immutable Scene Snapshot implementation.
2. Complete the Avalonia viewport host and Skia lifecycle spike (PRA-02).
3. Integrate projection, spatial culling and geometry interaction (PRA-03).
4. Implement text shaping and viewport-wide label layout (PRA-04).
5. Implement batching, Spatial Chunks, LOD, cache and performance work (PRA-05).
6. Integrate animation presentation (PRA-06) when timeline/domain movement inputs are ready.
7. Integrate Field Package raster presentation (PRA-07) when Field read contracts are ready.
8. Complete symbols, decorations and scene composition (PRA-08).

**Post-PR #41 implementation checkpoint (2026-11-27; source audit @ `6ec34ea`, current master @ `73da06f`)**

- PRA-01: IMPLEMENTED and connected to the production workspace path (PR #40); snapshot/publication/lifecycle tests exist.
- PRA-02 / WP-30B: Avalonia custom viewport host, immutable frame capture, Skia draw-operation entry and attach/detach/close lifecycle are implemented and integrated.
- PRA-02 / WP-30C: implementation in PR #58 adds pure world/logical-pixel camera transforms, right-button drag pan, pointer-anchored wheel zoom, camera values in immutable frame capture, generation advancement, and pointer-capture cleanup on detach/close. Mathematical and binding-capture tests are included. **Input-level GUI acceptance (2026-11-29)**: fixed two production defects found during headless acceptance — (1) `OnLostFocus(RoutedEventArgs)` no longer compiles against Avalonia 12.1.6 (signature changed to `FocusChangedEventArgs`; PR #58 never built), and (2) the bare `Control` had no hit-test geometry, so middle-drag/wheel input never reached the viewport in a real window (events landed on the host Border). Fix: transparent fill-rectangle hit-test base in `Render()`. Added 9 Avalonia Headless input tests (`MapViewportControlInputTests`, via `HeadlessUnitTestSession` — the xunit integration package is incompatible with xunit.v3 4.x) covering middle-drag pan, pointer-anchored wheel zoom (before/after pan), window resize, render-scaling (DPI) change, focus-loss cancel, detach-release, left-button non-pan, and pre-press non-pan. Local Windows run: 119/119 Desktop tests pass. macOS evidence pending CI. OS-level behaviors outside headless reach (real hardware middle button, Alt-Tab, workspace switching, system DPI) remain manual acceptance items. The formal map-content renderer still draws the neutral background; WP-30C now provides a separate deterministic in-memory Demo map (3 landmasses, river, POIs, grid and axes) through the same camera transform for manual GUI acceptance. The fixture is not persisted and does not replace WP-40-B1 real Domain content projection. **Project-window layout fix (2026-11-29, WP-30C-UI-LAYOUT-FIX-01)**: the workspace card declared only 4 grid rows while the close-actions row referenced `Grid.Row=4` (out-of-range child overlapped the viewport row), and the open-workspace list occupied the `*` row, squeezing the map viewport into a `MinHeight=220` Auto strip. The card is now an explicit 5-row grid (header / workspace list capped at `MaxHeight=200` with internal scrolling / demo actions / viewport `*` row taking all remaining space with `MinHeight=180` / close actions below the viewport); `ClipToBounds` is scoped to the viewport border itself. Headless layout tests (`ProjectWindowLayoutTests`, 8 tests) assert: declared-row/child-row consistency (regression guard for the original out-of-range bug), viewport-as-star-row, action rows never intersecting the viewport rect (window-relative coordinates), viewport height tracking window resize (Δviewport = Δwindow), status bar non-overlap, and MinWidth non-overflow, across 1446×958 / 1280×800 / 1024×768 / 1600×1000 / 1040×680. Real-theme GUI verification at these sizes remains a manual acceptance item. **Tab workspace and open-loading states (2026-11-29, WP-30C-UI-TABS-01)**: the project window editor area is now a tab workspace — each open map owns one `MapWorkspaceSession` and one tab in a single-line horizontal tab bar (Auto row, internal horizontal overflow scrolling, never compresses the viewport); active-tab identity is desktop Presentation state (`SelectedWorkspace`), not Core Domain; closing a tab closes only that map's session (project and map data untouched) with neighbor activation (right, then left) and an explicit empty-workspace state when the last tab closes. Opening a project (Start window) and opening a map (Project window) now run through an explicit Presentation-layer loading state machine (`OpenLoadingState`: Idle / OpeningProject / OpeningMap / Failed — never in Core Domain): the state engages before the first await; a lightweight rotating `LoadingSpinner` (pure-vector arc, compositor `RotateTransform.Angle` animation, font-independent, no modal overlay) with 「正在打开项目……」/「正在打开地图……」 text appears next to the corresponding action and disappears on completion, cancellation or failure; all open/browse/create entries are disabled while loading; and the authoritative duplicate-prevention is the guard at each command entry, not button visuals — ten consecutive clicks during an open (same target or different target) produce exactly one effective open, one `ProjectSession`/`MapWorkspaceSession` and one tab (gated-fake tests assert the use case/resolver is entered exactly once). An already-mirrored Ready workspace is activated via a fast path with no loading and no session round-trip (session-level same-map dedup remains authoritative: CloseFailed workspaces still surface the session rejection and never get silently reactivated). Loading always exits via method-level try/catch/finally: success → project UI / active tab, cancellation → Idle with 可重试, exception → Failed (Failed disables nothing, immediate retry allowed; buttons can never stay permanently disabled). Window close cancels the in-flight project open (`StartViewModel.CancelPendingOpenProject`, linked token; the use case releases acquired resources in reverse order on cancel) and C2's P1-01 interception covers in-flight map opens (workspace is discarded in place; no half-initialized sessions). Tests: 6 map-open loading tests, 5 project-open loading tests, 2 headless indicator tests (visible while loading, hidden at idle and without DataContext, never intersects the viewport rect), plus wording-contract updates in existing workspace/close tests; the `ProjectWindowLayoutTests` contract was rewritten to the tab layout (5-row editor grid: header / tab bar / demo actions / viewport `*` / close actions; the old `OpenWorkspaceList` must no longer exist; tab bar stays single-line under 6 tabs with long names; viewport keeps its space) while retaining the out-of-range-row regression guard from WP-30C-UI-LAYOUT-FIX-01, whose workspace-list layout is thereby superseded. Full solution 1249 tests green on Windows (Debug; Release 148/152 Desktop — the 4 Debug-only fault-injection tests are excluded by design). macOS CI evidence and real-theme/OS-level manual acceptance remain open items for PR #58. **Map-first workspace layout (2026-11-29, WP-30C-UI-LAYOUT-02)**: the project window was restructured around the map canvas per the confirmed second-edition wireframe, without touching Map Session lifecycle, camera math or coordinate transforms: the window root is now a collapsible app-navigation rail (default collapsed to icons at 48px, expandable to 176px with labels; never squeezes the canvas by default) beside a main area of four rows — compact project identity header, a compact project tab strip (Overview / Project Content / Map Editor / Tasks / Risks / Settings; active page is desktop Presentation state `SelectedProjectTabIndex`, default Map Editor), the page area (`*` row) and a compact bottom status bar (status text + live zoom readout + open-workspace count). Project Content is a standalone page (no longer a persistent 280px column inside the editor): single click selects a map entry, double click opens it through the single `OpenMapAsync(MapSummary)` orchestration — fast-path session reuse, authoritative loading guard and anti-duplicate semantics are fully inherited — and successful opens (new or activated) auto-focus the Map Editor page. The Map Editor page stacks Map Session Tabs → a single-line compact toolbar (map selector + open button with the existing loading indicator, center-anchored zoom in/out via the same `ZoomAt` math as the wheel, a live zoom percentage, fit-to-window for the in-memory demo fixture only — formal maps have no authoritative extent until DESIGN-EXTENT, stated honestly in the status bar — and a 更多操作 menu holding demo-map generation and close-workspace) → the viewport canvas (`*` row, all remaining space). Tasks/Risks/Settings/Overview are honest placeholder pages using only existing data (no invented features, no fake KPIs). The toolbar uses only existing capabilities; selection/editing tools, save and map-size display are not fabricated (Phase 7 / WP-40-B1 / DESIGN-EXTENT own them). Headless evidence: `ProjectWindowLayoutTests` rewritten to the new contract (structure guard incl. the out-of-range-row regression guard, per-size canvas minimums and no-overlap/single-line-chrome assertions, canvas ≥60% client height at 1440×900 / 1920×1080 / 2560×1440, exact resize tracking, rail collapse/expand bounds and label toggling, page switching, 6-tab long-name single-line behavior, MinWidth overflow) and a new input-level double-click test (`ProjectWindowContentInteractionTests`: single click selects only, double click opens and focuses the editor, second double click reuses the session) plus 7 VM tab tests (`ProjectWorkspaceViewModelProjectTabsTests` incl. the MapSummary-overload guard against in-flight opens). Full solution 1262 tests green on Windows (Debug; Release 161/165 Desktop — the 4 Debug-only fault-injection tests are excluded by design). macOS CI evidence and real-theme manual acceptance remain open items for PR #58. **Map-first workspace layout v2 (2026-11-29, WP-30C-UI-LAYOUT-03)**: a second layout iteration applying the reviewed wireframe proposal (industry-standard structure after QGIS/Figma/VS Code), again without touching Map Session lifecycle, camera math or coordinate transforms: (1) the LAYOUT-02 collapsible left app-navigation rail was **removed** — it duplicated the project tab destinations (repeated navigation); app-level entries (project center = close project, the existing C2 orchestration) now live in a project menu at the top-left; (2) project name, the six project tabs and a quick-open control are merged into one compact 40px project bar; (3) a new `OpenMapDialog` (name filter + select + confirm; Enter/double-click) is the single open picker behind four entry points — Ctrl/Cmd+P, the Session-tab-bar `+` button, the empty-state button and the project-bar quick-open — and it only produces the selected `MapSummary`; the actual open still goes through the single `OpenMapAsync(MapSummary)` orchestration; (4) the invisible-loading defect found in LAYOUT-02 is fixed: `OpenMapAsync` now focuses the Map Editor page, sets `OpeningMapName`, and writes status text at engage (before the first await), so a canvas-center loading overlay, the toolbar indicator and the status bar are all visible immediately during any open (ten-click anti-duplicate semantics unchanged); (5) a canvas failure overlay shows the diagnostic with a Retry button (`RetryLastOpenMapAsync`, same single orchestration; fast-path activation clears a stale overlay); (6) the empty-workspace state gained action buttons (open/create); (7) the status bar gained a state dot (ok/opening/failed) and live pointer world coordinates (`MapViewportControl.PointerWorldPositionChanged` via the same `ViewportTransform.ScreenToWorld` math — no transform change); (8) the toolbar was trimmed to existing capabilities only (zoom out/level/in, fit-to-demo-window, more-actions menu with demo generation and close-workspace) and is disabled as a whole while loading; map size, unit/axis and save-state status items wait for DESIGN-EXTENT / WP-40-B1 / the editing chain; (9) keyboard navigation: Ctrl/Cmd+P, Ctrl+W (close current map session only), Ctrl+Tab[/Shift+Tab] cycle, Ctrl+1…9 jump, Ctrl+=/- zoom. Deferred honestly: content-page search box and per-row "opened" markers (need an item-level presentation VM), canvas breadcrumb overlay (later phase). Tests: layout contract updated (structure guard, per-size chrome bounds incl. project bar ≤48px and canvas-left-edge ≤30px, loading-overlay-at-engage test, error-overlay+retry test), VM tab/open-state tests updated (+engage feedback, +failure/retry, +cancel-no-op coverage via existing gated fakes), new `OpenMapDialogViewModelTests` (filter semantics); 171 Desktop Debug / 167 Release (4 DEBUG-only excluded). Full solution 1268 tests green on Windows (Debug). macOS CI evidence and real-theme manual acceptance remain open items for PR #58. **Right-button pan gesture (2026-11-29, WP-30C-INPUT-PAN-RIGHT-01)**: the map pan gesture was switched from middle-button drag to right-button drag — `MapViewportControl` starts panning on right-button press and ends on pointer release; the middle button no longer pans (left stays non-pan); wheel zoom and the mouse world-coordinate anchoring math are untouched. The pointer-capture lifecycle is unchanged, so drag state cannot survive focus loss, mouse release, tab switching (detach) or binding close; capture-lost also clears it. To prevent an accidental context menu during right-pan, the control marks right-button press and release as handled — Avalonia's `Control.OnPointerReleased` synthesizes `ContextRequested` (the context-menu entry point) only from an unhandled right-button release, so no context menu can be raised from viewport right-drag; the viewport itself has no context-menu feature today (future ME-06 context tool menus must negotiate through `ContextRequested`). Two deliberate non-changes, both verified against Avalonia 12.1.6 source: (a) end-of-drag does NOT check `InitialPressMouseButton == Right` (it records the last pressed button and is unreliable in mixed-button sequences) nor re-check pressed state in `PointerMoved` (headless `MouseMove` carries no pressed-button modifiers) — the input pipeline guarantees mouse `PointerReleased` is raised only when the last held button is released, so ending on any captured-pointer release is exact; (b) no dependency or new input subsystem was introduced. Tests: `MapViewportControlInputTests` updated to the right-button gesture and extended to 11 tests (right-drag pan + release-ends-drag, middle-drag no-pan, left-drag no-pan, pre-press no-pan, wheel anchor before/after pan, window resize, DPI change, focus-loss cancel, detach-release, and a `ContextRequested` suppression test with a negative control proving a plain right-click on an unhandled host button does raise the request). Demo-map status text updated from 中键 to 右键. Windows evidence: full solution build and tests green (Debug + Release); macOS CI and OS-level manual acceptance (real right-button, Alt-Tab) remain open for PR #58. **Right-drag threshold and mixed-button clarification (2026-11-29, WP-30C-INPUT-PAN-RIGHT-02)**: two review fixes on top of the right-button pan, still without new input frameworks or camera/state changes. (P2-01) A 5 DIP drag threshold: right-press only registers the gesture (records the start point and captures the pointer); the camera stays unchanged while movement is below 5 DIP (Euclidean), the pan state activates at exactly ≥5 DIP, and the increment anchor resets to the current point at activation so the dead-zone displacement is discarded — panning starts continuously from the activation point with no first-trigger jump; a right-click (press+release inside the dead zone) leaves the camera untouched, and `ContextRequested` stays blocked across the whole gesture (press and release are handled regardless of activation). (P2-02) Mixed-button behavior is now verified against the actual Avalonia 12.1.6 pipeline rather than assumed: `MouseDevice` routes button transitions by `ButtonCount(PointerPointProperties)` — a press with more than one button held and a release with any button still held go down the Move path and produce **no** `PointerPressed`/`PointerReleased`; consequently, during right-button pan, pressing the left button does not disturb the gesture, releasing the right button while the left is still held produces no release event and panning continues, and the gesture ends only when the last held button is released (the single emitted `PointerReleased`, already marked handled, cannot synthesize `ContextRequested`). The existing "end on any released captured pointer" rule is exactly equivalent to "end when all buttons are released" under this pipeline; `InitialPressMouseButton` remains unusable as an end condition (`_lastMouseDownButton` is only updated on the single-button MouseDown path). The mixed-button test reproduces real multi-button modifiers with explicit `RawInputModifiers` (headless defaults `modifiers=None`, which would treat buttons as independent). Tests: `MapViewportControlInputTests` extended to 14 (added: exact-5-DIP activation without jump, below-threshold click leaves camera unchanged, mixed-button sequence right→left→right-release→left-release with pan continuity and context-request suppression); threshold-aware values updated in the pan/wheel-anchor/focus-loss/detach tests. Windows evidence: full solution build and tests green (Debug + Release); macOS CI and OS-level manual acceptance (real right-button incl. mixed-button sequences, Alt-Tab) remain open for PR #58. **Final acceptance (2026-11-29, WP-30C-FINAL-ACCEPTANCE)**: the remaining WP-30C acceptance items above are closed. Four-platform CI — windows-latest / macos-latest × Debug / Release — all SUCCESS on Run `46266098722` (attempt 2, head SHA `e399f20d1a82c03da7490512e3d41840f581b13c`); the 14-test input acceptance suite, full solution Debug and Release tests are green; and the user performed real-desktop manual testing and confirmed correct behavior, discharging the OS-level manual acceptance items (real right-button drag pan with the 5 DIP threshold and no-jump start, pointer-anchored wheel zoom, mixed-button sequences, no accidental context menu, and the loading flows under real animation). PR #58 stays Open/Draft awaiting the later overall review and merge decision; this acceptance does not merge it.
- PRA-03: NOT READY / NOT IMPLEMENTED as a complete capability. Projection integration, spatial index, geometry hit testing and snapping are absent; the base world/logical-pixel viewport transform is implemented in WP-30C.
- PRA-04: DESIGN DRAFT V0.1 prepared; P0 semantic source authority is now resolved to current Object Definition `canonical_name` (Application projection currently omits it); P1 Windows executable shaping/font proof EXECUTED PASS 2026-12-17 (Avalonia TextLayout/GlyphRun candidate validated; direct SkiaSharp.HarfBuzz rejected for the current baseline; archived at `docs/map-engine/PRA-04-P1-WINDOWS-SPIKE-RESULT-v0.1.md`); design acceptance review EXECUTED 2026-12-17 with recommendation ACCEPT WITH CONDITIONS (`docs/map-engine/PRA-04-DESIGN-ACCEPTANCE-REVIEW-v0.1.md`, PR #133 head `774e9190`, CI Windows Debug/Release SUCCESS); final acceptance and P2 remain pending product-owner confirmation. No shaping/glyph/layout implementation exists.
- PRA-05: DESIGN INPUT READY (Spatial Chunk & LOD Contract V0.1 merged in PR #41); IMPLEMENTATION BLOCKED until PRA-02/03 correctness and representative map fixtures are demonstrated. PRA-04 label-shaping outputs must be integrated where labels participate in chunk/LOD presentation.

The renderer currently publishes and draws a real immutable snapshot, but the snapshot is a blank-scene presentation and the renderer clears the background only. Do not interpret PRA-01/PRA-02 integration as map-content rendering completion. Close viewport interaction/coordinate and content-pipeline prerequisites before Chunk/LOD implementation.

**Design constraints**
- Follow the merged Spatial Chunk & LOD Contract V0.1 (`73da06f`); it is a presentation contract, not Domain storage.
- Keep Field Package Tiles, Spatial Index entries, Render Chunks and LOD representations separate.
- Use a fixed-grid Render Chunk baseline first; defer numeric sizes to benchmarks.
- Use four conceptual display levels: World, Region, Settlement and Local Detail.
- Building interiors remain separate local scenes, not another world-map zoom level.
- No per-object Avalonia Control/Visual.
- No dedicated GPU API stack unless measured evidence proves the default path insufficient.

**Implementation and test sequence**
- Immutable snapshot and stale-result tests first.
- Viewport lifecycle, resize, DPI, resource disposal and device-loss tests.
- Correct vector drawing, clipping, seam handling and label uniqueness.
- Pan/zoom and LOD transitions.
- Raster/Field integration.
- 100k/300k/500k synthetic feature fixtures and authored dense-map fixtures.
- Windows and macOS performance/correctness evidence.

**Exit criteria**
- One frame consumes one complete immutable snapshot.
- No stale snapshot publication or mixed-context frame.
- No geometry/identity mutation by rendering.
- Cross-chunk seams and labels are correct.
- Performance targets are based on measurements on both platforms.

### Phase 7 — Map Editor UX and manual authoring vertical slices

**Goal:** connect the map viewport to real user operations.

**Design work**
- Finalize ME-06 tool, gesture, typed-intent, freshness and recovery contracts.
- Define layer panel, object selection, property inspector, context actions and editing modes.
- Define each tool's preview, validation, cancellation, apply and recovery flow.
- Define the smallest useful set of tools for the first usable map editor.

**Implementation work**
Deliver in thin vertical slices, each including UI + Application + Domain + tests:
1. viewport navigation and layer visibility;
2. select/inspect object and show properties;
3. create basic point/line/polygon geometry;
4. edit vertices/segments and validate geometry;
5. delete/restore or otherwise formally remove objects according to Domain history rules;
6. undo/redo or historical recovery only through the approved command/history model;
7. save/reopen and verify the same formal state.

**Exit criteria**
- Basic manual authoring works without AI or external services.
- Every formal edit passes through Domain Services.
- Cancellation, stale spatial query, failed apply and retry are observable and safe.

### Phase 8 — Terrain and natural geography authoring

**Goal:** deliver terrain and natural-world authoring using the existing ME-02/ME-05 contracts.

**Design work**
- Reconcile ME-02 terrain, land/water, hydrology, climate/ecology and calculation contracts.
- Confirm Field Dataset/Revision authority, Field Package format, tiling and no-data semantics.
- Define terrain editing workflows, previews, validation and provenance.
- Define how raster fields and vector features compose visually.

**Implementation work**
- Complete Field Dataset/Revision Domain and Asset integration where still missing.
- Implement Field Package read/write/validation and deterministic tiling.
- Implement land/water and elevation authoring vertical slices.
- Add terrain visualization, contours/hillshade/biome or other derived displays as separate presentation products.
- Add hydrology and further natural features in dependency order.
- Test large rasters, boundary halos, package corruption and interrupted writes.

**Exit criteria**
- Field source truth is versioned and integrity-checked.
- Editing and visualization do not confuse source fields with derived display caches.
- Large Field Packages can be read and rendered by viewport demand.

### Phase 9 — Settlements, buildings, interiors and caves

**Goal:** deliver built-environment authoring on top of the stable map and geometry foundation.

**Design work**
- Use ME-03 and ME-04 domain/UX contracts as the baseline.
- Confirm settlement/road/building relationship semantics and ownership.
- Confirm Building, Level, Space, Entrance, Opening, Cave and Subsurface Network boundaries.
- Define world-map exterior versus Building-local interior scene navigation.

**Implementation work**
- Implement settlement and road authoring.
- Implement Building footprint and exterior authoring.
- Implement Building-local levels, rooms/spaces, shared boundaries and access connections.
- Implement cave survey and underground-space workflows.
- Integrate selection/navigation between world map and separate interior scenes.
- Add consistency validation across map and building/cave aggregates.

**Exit criteria**
- Formal Building/Cave operations remain Core Domain-owned.
- Interior geometry remains in its declared local coordinate frame.
- Exterior/interior relationships are navigable and validated.

### Phase 10 — Guided initialization, map generation and AI Assistant

**Goal:** make complex map creation faster without making AI a dependency of core authoring.

**Design work**
- Reconcile Guided Initialization and Map Generation specification/workflow/session lifecycle.
- Define generation inputs, constraints, provenance, candidate review, validation and application.
- Reconcile AI Assistant context, provider, tool catalog, authorization, cancellation and recovery.
- Define offline/manual fallback behavior and user-configured provider boundaries.

**Implementation work**
- Implement guided map initialization.
- Implement generation task/session lifecycle and candidate isolation.
- Implement generation adapters/algorithms incrementally, each with deterministic fixtures and quality validation.
- Integrate optional user-configured LLM providers through Provider Adapters.
- Route all formal changes through the same Domain/Application write paths as manual editing.
- Add cancellation, retry, budget, provenance and stale-base tests.

**Exit criteria**
- AI and generation can propose but cannot bypass formal validation or authorization.
- Manual map creation remains fully usable without a configured model.
- Generated results are reproducible or carry explicit algorithm/seed/version provenance.

### Phase 11 — Layout, export, import and project interchange

**Goal:** turn editable maps into dependable outputs and portable local projects.

**Design work**
- Define Layout Workspace, page sizes, map frames, legends, scale bars, north arrows, typography and annotations.
- Define export snapshot semantics and raster/vector/PDF output scope.
- Define project backup/recovery and interchange format requirements.
- Define import validation, coordinate reference handling and unsupported-data reporting.

**Implementation work**
- Implement layout composition independent of interactive viewport screenshot capture.
- Implement high-resolution raster and PDF export from stable presentation snapshots.
- Implement project archive validation, backup/recovery and supported import/export formats.
- Test large export, cancellation, partial file cleanup and reproducibility.

**Exit criteria**
- Exports are based on a stable source snapshot and are reproducible for pinned inputs.
- Project recovery and interchange do not bypass Domain validation.
- Unsupported import content is reported rather than silently discarded.

### Phase 12 — Stabilization and V1 release candidate

**Goal:** prove the complete product is reliable on Windows and macOS.

**Design and release work**
- Freeze the V1 scope and list explicit deferred features.
- Define supported OS versions, minimum hardware, project format version and backup policy.
- Define diagnostics, crash recovery, logging/privacy and support bundle behavior.
- Review licensing, third-party notices, packaging and update strategy.

**Implementation and verification**
- Run clean Windows and macOS build/install/startup tests.
- Run complete project create/edit/save/reopen/export workflows.
- Run persistence integrity, migration, crash/interruption and recovery tests.
- Run renderer correctness and performance suites.
- Run accessibility, keyboard, high-DPI, localization and large-project tests.
- Fix all release-blocking defects; do not hide failures behind retries or skipped tests.

**Exit criteria**
- No unresolved P0/P1 defect.
- Required Windows/macOS acceptance matrix passes independently.
- All shipped capabilities have user-facing behavior, automated tests and recovery/error paths.
- Release notes clearly state supported features and limitations.

## 7. Single-work-package execution and runtime lifecycle

### 7.1 Development execution

- Execute one work package at a time. Finish its design, implementation, tests, independent review and integration before starting the next dependent package.
- Do not create parallel agent/worktree lanes as a project requirement. A short-lived branch is permitted for the active work package and its review; merge it before the next package.
- Keep file ownership and scope explicit so the active change remains reviewable.
- The project is a local-first, single-user desktop application. Do not add distributed coordination, multi-user collaboration or concurrency infrastructure without a separately approved product need.

### 7.2 Runtime asynchronous correctness

Single-user does not mean that the UI runtime is synchronous. UI events, background scene preparation, cancellation, file operations, window close and renderer resource disposal can interleave. The application must still prove:

- stale or cancelled work cannot publish after a newer request or after close;
- one frame consumes one complete immutable snapshot;
- UI/render thread affinity is respected;
- cancellation and disposal are deterministic and do not leak resources;
- file writes and project lifecycle transitions remain atomic and recoverable.

Use the smallest in-process mechanisms that satisfy these guarantees. Do not introduce a generalized scheduler, distributed queue, event bus or multi-user locking model.

### 7.3 Integration cadence

- Each work package is based on the latest integrated default-branch SHA.
- Run package-specific tests, then the full solution build/test matrix before merge.
- Review the diff and verify that unrelated working-tree content is untouched.
- Update this plan and the relevant contract only when a decision or dependency changes.

## 8. Standard work-package lifecycle

Every implementation package follows this lifecycle:

1. **Baseline audit** — inspect current code, docs, tests, PRs and actual branch SHA.
2. **Design** — state the problem, ownership, contracts, alternatives, decision and non-goals.
3. **Dependency review** — list prerequisites, consumers, owned files and integration order.
4. **Implementation plan** — split into small independently testable changes.
5. **Implementation** — use isolated branch/worktree; do not expand scope silently.
6. **Verification** — unit, integration, failure-injection, platform and performance tests appropriate to the change.
7. **Independent review** — inspect code and evidence, not only the delivery report.
8. **Integration** — merge only after review and CI; resolve branch drift.
9. **Documentation update** — record accepted decisions, actual implementation state and known limitations.
10. **Next package** — start only after dependencies and baseline are refreshed.

### Required delivery report

- work package ID and objective;
- baseline SHA and final HEAD SHA;
- branch/PR;
- files changed and design decisions;
- tests executed with exact commands and results;
- CI/platform evidence;
- failure-path and concurrency evidence where applicable;
- deviations, limitations and deferred items;
- known risks and suggested next package.

## 9. Quality gates applying to every phase

### Architecture
- one authoritative owner for each formal datum and operation;
- no renderer/UI direct persistence;
- no duplicate domain/history authority;
- no hidden cross-layer dependency;
- no unnecessary compatibility scaffolding for unreleased implementations.

### Correctness
- explicit validation and error outcomes;
- atomicity and rollback for formal writes;
- deterministic identity and historical behavior;
- boundary, precision and topology tests for spatial operations;
- stale/cancelled asynchronous work cannot publish or overwrite newer state.

### Performance and reliability
- measure representative workloads instead of promising unmeasured frame rates;
- bound memory, caches and background work;
- test large maps and large Field Packages;
- prove recovery from interrupted writes and failed exports.

### Platform
- Windows and macOS are independent acceptance targets;
- a build on one platform does not prove the other;
- verify file paths, permissions, DPI, input, fonts, native dependencies, packaging and resource disposal on both.

## 10. First execution queue

This queue is the current execution sequence. Historical entries below are retained as an audit trail; the latest integration addenda at the end of this file are authoritative where earlier statuses conflict. Continue sequentially; refresh the default-branch SHA before each work package.

| Order | Work package | Status | Deliverable / gate |
|---:|---|---|---|
| 1 | ROADMAP-01 — Review and merge this plan | COMPLETE — PR #42 | Root `plan.md` is the project execution baseline |
| 2 | BASELINE-01 — Audit master, open PRs, CI, code and docs | COMPLETE — source audit @ `6ec34ea` | Capability/dependency/gap evidence; post-merge addendum tracks PR #41 |
| 3 | WP-RA-02-A — Desktop presentation integration | COMPLETE — PR #40 | PRA-01 production pipeline connected; implementation evidence audited |
| 4 | WP-RA-03 — Spatial Chunk & LOD Contract V0.1 | COMPLETE — PR #41, merge `73da06f` | Contract is authoritative design input for PRA-05; no implementation implied |
| 5 | PRODUCT-01 — V1 product scope and end-to-end acceptance scenarios | COMPLETE — PR #45, merge `edb978e` | Approved M1/V1 boundary, explicit non-goals and E2E-01 through E2E-09 |
| 6 | ARCH-01 — Cross-domain dependency and architecture reconciliation | COMPLETE — audit PR #46 merged; decisions accepted 2026-11-27 | Source-backed E2E ownership map and four binding product decisions recorded |
| 7 | FOUNDATION-01 — Close only blocking Core Domain/Application gaps | IN REVIEW — 01A/01B integrated; 01C implementation complete on `foundation-01c-geometry-asset-publication`, ready for independent review | Complete revision-scoped Geometry Asset publication and required verification before moving to dependent authoring slices |
| 8 | PRA-01 — Immutable Presentation Context and Scene Snapshot | COMPLETE — verified by BASELINE-01 | Snapshot, freshness, cancellation and publication tests pass |
| 9 | PRA-02 / WP-30C — Viewport lifecycle, interaction and camera transforms | COMPLETE — PR #58 merged (`20d6c81`, 2026-11-30) | Camera transforms, right-button pan (5 DIP threshold, no-jump activation), pointer-anchored wheel zoom, camera frame capture/generation invalidation, lifecycle-safe pointer capture, tab workspace and Presentation loading state machine integrated. Deterministic in-memory Demo fixture remains diagnostic-only and is not formal Domain geometry. WP-30C-REVIEW-FIX-01 closed both independent-review findings: project creation→open is one non-reentrant in-flight operation; rejected `OpenMapAsync(MapSummary)` requests do not mutate `SelectedMap`. Added deterministic TaskCompletionSource-gated regression tests A–F. Windows/macOS × Debug/Release CI passed on head `4d36eea`; user manual GUI acceptance passed. Merge commit: `20d6c81e5feba004ff7d879ebed8e7c698b71c3c` |
| 10 | DESIGN-EXTENT + DESIGN-SCENE — Map Extent / Scene contracts incl. N2/N3 | COMPLETE — PR #60 merged (`4ef8d1e`, 2026-12-01) | Accepted Extent/Scene/Ownership contracts integrated; independent review 03 accepted; Windows/macOS × Debug/Release CI passed |
| 11 | MAP-EXTENT-01 — Authoritative Initial State Extent persistence and Domain operations | ACCEPTED / INTEGRATED — PR #65 (`51552f3`) plus corrective PR #66 (`26d2cf4`); four-platform CI passed on both exact PR heads; user-authorized technical review acceptance | Revision-backed Extent, v3 fingerprint, SQLite persistence/migration, Domain operations, Undo/Redo, active/historical reads, P2-1 projection and v1 write guard integrated |
| 12 | PROFILE-ADOPTION-01 — Production precision-profile adoption and exact geometry numeric gate | ACCEPTED / INTEGRATED — PR #68 merged at `b3afbae793191f137480bd6dbce0b9412e652e15`; FIX1 technical review accepted; exact-head CI run `46789366900` passed | Exact r10 derivation, provenance/fingerprint, persistence-port transaction enforcement, immutable evidence versioning and decimal-exact geometry B3/B4′ validation |
| 13 | WP-40-B1 — Real Domain Map content projection and scene rendering | COMPLETE — I1–I7 integrated by PR #86, merge `3c4720820657ab735fd5561efb6a68896178ec68` | Real active-Initial-State content projection, immutable scene assembly, SCID/2, real Point/Line/Polygon SceneSnapshot rendering, Windows Debug/Release real-content Desktop E2E and independent R2 review |
| 14 | PRA-03 — Projection, spatial index and geometry interaction | ADMITTED — V0.3 taskbook candidate incorporates R2 `APPROVED_WITH_FOLLOW_UP`; awaiting final taskbook integration and fresh G0 | Typed compile-time-separated coordinate pipeline with canonical-default Local Cartesian admission, snapshot-scoped spatial queries/culling, EvenOdd-consistent hit testing and proposal-only snapping; no production implementation before V0.3 is integrated and G0 is reviewed/accepted |
| 15 | PRA-04 — Text shaping, glyph drawing and viewport-wide labels | DESIGN DRAFT V0.1 PREPARED; P0 RESOLVED; P1 WINDOWS SPIKE EXECUTED PASS; DESIGN ACCEPTANCE REVIEW EXECUTED — RECOMMENDATION ACCEPT WITH CONDITIONS (2026-12-17); FINAL ACCEPTANCE PENDING PRODUCT-OWNER CONFIRMATION | Product-owner final acceptance decision, then P2+ label model, shaping and deterministic viewport layout |
| 16 | PRA-05 — Batching, Spatial Chunks, LOD, caches and performance | DESIGN READY / IMPLEMENTATION BLOCKED | Implement only after PRA-02/03 correctness and representative fixtures; consume PRA-04 label capabilities where applicable |
| 17 | TERRAIN-01 — Field and natural geography vertical slices | PENDING | Versioned field authoring and viewport presentation |
| 18 | BUILT-01 — Settlement, road, Building and interior slices | PENDING | Exterior/interior authoring flows |
| 19 | GENERATION-01 / AI-01 / OUTPUT-01 / RELEASE-01 | PENDING | Guided generation, optional AI, export/recovery and Windows V1.0 release acceptance; macOS deferred until after V1.0 |


No work package may bypass a failed prerequisite. PR #41 being merged closes only the PRA-05 design-input gate; it does not authorize PRA-05 implementation.

## 10.1 Extent and Theme execution queue update (2026-12-01)

Extent/N2/N3 work accumulated across multiple branches and is now treated as one sequential dependency chain. The consolidated branch is based on the current master baseline and contains the five normative contract/taskbook/report files plus the isolated sign-off evidence workflow. It deliberately excludes the unreviewed Spatial Reference Adoption production implementation.

**Required sequential order:**

1. Complete independent review and acceptance of DESIGN-EXTENT r10, DESIGN-SCENE r10 and Spatial Reference Ownership alignment. Design readiness alone does not authorize implementation or WP-40-B1.
2. **MAP-EXTENT-01** — implement authoritative Map Extent state in Initial State revisions: schema/persistence, declare/change/clear Domain operations, active-revision read projection, Undo/Redo and failure/atomicity tests. This is a mandatory predecessor to Profile Adoption.
3. **PROFILE-ADOPTION-01** — implement the r10 adoption validator and transaction gate: exact s→t→Q→p* derivation, Gate M, canonical decimal text for SQLite, canonical decimal JSON strings in fingerprints/provenance, structured provenance validation, active Extent revision recheck and real-SQLite rollback tests. Adoption remains fail-closed until all gates pass.
4. Apply and independently review the M1 Profile §3.2 amendment required by the design contract.
5. Only after steps 1–4 are independently accepted and integrated may WP-40-B1 be admitted.
6. Continue PRA-03 only after the accepted Extent/precision/Scene contracts and WP-40-B1 dependencies are satisfied.

**Theme System queue:** design/theme-system-contract is deferred. Do not continue its implementation or create a parallel worktree/PR. Re-admit it as one future work package only after the Extent/Scene contracts are accepted and the WP-40-B1/PRA-03 scene-consumption boundary is stable. Before admission, isolate Theme-specific files from its stale bundled Extent/Scene R8 copies, resolve Theme↔Scene owner decision C-13, and obtain Windows + macOS verification. Theme is not a dependency that may delay or run concurrently with MAP-EXTENT-01, PROFILE-ADOPTION-01 or WP-40-B1.

**Branch policy:** keep research branches read-only until the consolidated contract review and source-code audit are complete. Do not merge the old 72-commit mixed branch into master. Do not delete a branch merely to reduce branch count; deletion is permitted only after its unique commits and artifacts are proven preserved in the consolidated record.

## 10.2 Independent review 01 disposition (2026-12-01)

The consolidated r10 contracts were independently reviewed against the master source baseline and the r9 adoption implementation branch. Review 01 returned **CHANGES REQUESTED — 3 P1, 2 P2**. The serial documentation fix package `DESIGN-EXTENT-SCENE-R10-FIX-01` has now amended Ownership V1 §§10–12, DESIGN-EXTENT §23 and DESIGN-SCENE §21. All five findings are closed at the contract level and the branch is **READY FOR SECOND INDEPENDENT DESIGN REVIEW**; this is not independent acceptance.

Second independent review 02 is recorded in `docs/map-engine/DESIGN-EXTENT-SCENE-R10-INDEPENDENT-REVIEW-02.md` and returned **CHANGES REQUESTED — 1 P1 + 3 P2**. RV2-01 found that public persistence-port / SQLite paths can bypass the Domain-level profile gate; RV2-02 found Polygon width 0.20 is not exactly binary64-representable; RV2-03 found the `derivation.q` key conflates Q with the grid quantum q; RV2-04 found stale r11 header metadata. The serial documentation package `DESIGN-EXTENT-SCENE-R10-FIX-02` has amended Ownership V1 §§11–12, DESIGN-EXTENT §§23–24 and DESIGN-SCENE §21. It is recorded in `docs/map-engine/DESIGN-EXTENT-SCENE-R10-FIX-02.md`; all four review-02 findings are closed in design text, pending independent verification. The branch is READY FOR THIRD INDEPENDENT DESIGN REVIEW. No PR/merge to master and no MAP-EXTENT-01 implementation is authorized until review 03 accepts the revised design. The mixed 72-commit branch remains unmerged. Theme System remains deferred.

## 10.6 Contract baseline integration and MAP-EXTENT-01 admission (2026-12-01)

PR #60 is merged to `master` at squash commit `4ef8d1e00799286dc9ec326c36baa0afb4fe712f`. The PR head was `0ee3b7097193cd4e8f085968d8d0e36d559ae337`; GitHub Actions run #793 passed all four required jobs: Windows Debug, Windows Release, macOS Debug and macOS Release. The merged scope is documentation and planning only. No production implementation, schema change, migration or Profile Adoption code was included.

**Active work package: MAP-EXTENT-01.** Refresh the merged source baseline and implement authoritative Map Extent state in Initial State revisions, including persistence, Domain operations, active-revision projection, Undo/Redo and atomicity/failure tests. Keep execution serial. PROFILE-ADOPTION-01, the M1 Profile §3.2 amendment, WP-40-B1 and Theme System retain their stated dependency gates; Theme remains deferred.

## 10.7 MAP-EXTENT-01 source audit and taskbook admission (2026-12-01)

The merged master baseline `98163279265d7d9ed8d508fbb7fdd75d773a3e94` was inspected after PR #60. The audit confirms that Map Extent is absent from `MapRecord`, `MapInitialStateRevisionRecord`, `MapInitialStateRevisionSnapshot`, the append plans, SQLite revision entities and active read path. Map creation already creates revision zero atomically with a profile-free LocalCartesian reference and an empty v2 fingerprint. Generic member replacement and Object insertion each append immutable revisions through separate persistence paths; both must inherit the parent extent. Current persistence has 10 EF migrations and count assertions in both `CoreDomainPersistenceTests` and `CoreDomainInitialMigrationTests`. The v1/v2 fingerprint dispatch is in `WorldView.Domain/Objects/CanonicalJson.cs`; the active-state and append logic is in `MapInitialStateService.cs` and `SqliteCoreDomainDatabase.Objects.cs`.

The implementation taskbook is `docs/map-engine/MAP-EXTENT-01-IMPLEMENTATION-TASKBOOK.md`, accepted by independent review 01 (report: `docs/map-engine/MAP-EXTENT-01-TASKBOOK-INDEPENDENT-REVIEW-01.md`). PR #61 was squash-merged as `41b2385dad1d91dc7d25ba3288ce7125d1692002`; GitHub Actions run #802 passed Windows Debug, Windows Release, macOS Debug and macOS Release. The implementation branch was synchronized with the WP-TEST-ARCHITECTURE-01 master baseline through PR #64 (sync merge commit `04aa905b1145a072c37f937ba2abd30f64717320`, targeting `work/map-extent-01-implementation`; this did not integrate MAP-EXTENT-01 into master). The recovered implementation is now complete on `fix/map-extent-p21-summary-projection` at `568114ac8ee25b0e7f7aeae1da1fd7792fa31622`, based on recovery HEAD `11f925ffca164b04c9e526b0cae0a7e7b781065d`. It includes the Domain value/operations, v3 fingerprint, SQLite persistence/migration, active revision projection and P2-1 summary projection fix. Windows/macOS Debug/Release CI and local verification are reported green. **Historical implementation status:** IMPLEMENTED / IN REVIEW before PR #65. PR #65 subsequently integrated the complete package; see §10.9 for merge and CI evidence. The PR review record contains a maintainer `COMMENTED` review but no formal independent `APPROVED` review. Therefore integration is complete, but the independent code-review acceptance gate remains open; do not admit PROFILE-ADOPTION-01 or WP-40-B1 until that review is recorded.

## 10.8 WP-TEST-ARCHITECTURE-01 admission and MAP-EXTENT-01 pause (2026-12-01)

The user has reprioritized test performance and architecture ahead of further MAP-EXTENT-01 testing. MAP-EXTENT-01 implementation is paused on branch `work/map-extent-01-implementation`; its Draft PR #62 is closed and unmerged, and the branch is retained. Do not add commits or run tests for MAP-EXTENT-01 until WP-TEST-ARCHITECTURE-01 is integrated. When resuming, refresh the retained branch against the then-current master and reopen or replace its PR as appropriate. The latest 100 Actions runs associated with that branch were checked and all are completed/cancelled; no queued or in-progress runs remained at the time of this update.

**WP-TEST-ARCHITECTURE-01 — Test Layering and Infrastructure.Tests Acceleration: implementation and verification complete; independent review accepted; PR #63 integration is the remaining gate.**

- Baseline audit and class-level migration inventory: docs/testing/WP-TEST-ARCHITECTURE-01-BASELINE-AUDIT.md.
- Implementation progress on the same branch: shared SQLite :memory: fixture now uses the production SqliteConnectionAccess directly (no fake IPackageDatabase); initial migration, SQL-integrity, geometry/revision, map/branch persistence, asset and package metadata tests have been moved to memory while genuine file stores remain real. Aggregate conformance vectors and four pure FieldManifestCanonicalizer tests (61 test cases total) were moved to Domain.Tests. Added two fixture assertions for connection defaults and isolation; blob-only tests now inject a rejecting file-store fake, and real Field Payload / Asset stores are lazy-created only by file-behavior test methods. CoreDomainPersistence, ObjectPersistence, EnvelopeIntegrity and FingerprintReadIntegrity mixed classes have been split so their SQL-only cases use memory SQLite and only explicit package/file/reopen cases remain file-backed.
- First full test pass executed (2026-12-01): the branch's previously never-built changes compile; the last mixed class `Foundation01CLineageIntegrationTests` is split into a memory SQL class plus a file-reopen class; a silently dropped six-case field/spatial semantics theory was found by test-discovery reconciliation against master and restored verbatim. Product-owner decision: service mocks use Moq 4.21.0 (`devlooped/moq`); the orchestration `StubAssetStore` was converted to `Mock<IAssetStore>` with equivalent verification. SQLite :memory: stays real (never mocked); fail-closed guard fixtures and decorators stay hand-written. Exact counts after the async API contract regression test: solution 1,283 = baseline 1,279 + 2 fixture tests + 1 lineage split + 1 async-contract test; Infrastructure 350, Domain 450, Application 190, Presentation 111, Desktop 182 — zero coverage loss. Measured local Windows: Infrastructure.Tests 27.8 s Debug / 29.4 s Release (349/349 green) against the ~44.4 s local baseline; the §5 local target of ≤ 20 s is not yet met and the remaining cost is the intentionally-real file/locking classes. Details and exact reconciliation: docs/testing/WP-TEST-ARCHITECTURE-01-BASELINE-AUDIT.md §7.
- Four-platform CI evidence (2026-12-01): implementation commit `e0fa99a` run 46591169605 recorded the timing comparison; the latest PR #63 head `9785bdb` also passed Windows Debug, Windows Release, macOS Debug and macOS Release in run 46592059111 (all checks completed/success on the exact PR HEAD). Solution count was 1,282/1,282 on run #46592059111. Final four-platform run #46608479265 passed on exact HEAD `d669800312a8767490ebdfee59c9f21e029baf14`. Infrastructure.Tests passed 350/350 in every configuration. Debug solution total: 1,283; Release total: 1,279 because the unchanged Desktop.Tests project reports 178 Release cases versus 182 Debug cases. No Desktop test source was changed by this package. Infrastructure.Tests Windows Debug was **1m 29.912 s** on the implementation run versus the 6m 47.423 s master baseline (−78%, within the §5 CI target); macOS Debug was 1m 02.663 s. The new slowest-20 is entirely the intentionally-real L3 file/locking/reopen classes; the former top costs (46.9 s migration, 41.7 s read-integrity, 28.9 s FK violation, 18.0 s schema violations) are now memory SQLite or re-classed. Independent review is accepted; after PR #63 integration, resume MAP-EXTENT-01 from its retained, closed/unmerged PR #62 branch.
- Baseline master: 41b2385dad1d91dc7d25ba3288ce7125d1692002.
- Latest successful master Windows Debug CI: run #46577061572. Solution total: 1,279 tests. Infrastructure.Tests: 407 tests, 6m 47.423s. Application: 190 / 5.000s; Desktop: 182 / 6.688s; Domain: 389 / 5.136s; Presentation: 111 / 1.465s. User-provided local Infrastructure baseline is approximately 44.4s and requires same-machine remeasurement.
- Initial source scan found disk-backed temp roots/file SQLite setup in approximately 30 of 33 Infrastructure test files. The audit classifies pure conformance tests for Layer 1, real SQL/migrations/constraints for Layer 2 in isolated SQLite :memory: fixtures, and actual file/package/reopen/recovery/locking behavior for Layer 3. Mixed classes must be split by test method; do not mechanically move whole classes.
- Preserve all scenarios/assertions, real SQLite FK/CHECK/UNIQUE/trigger/transaction semantics, and genuine filesystem behavior. Do not change production SQLite settings, enable WAL or synchronous=OFF, skip tests, or introduce broad mock interfaces.
- Execute serially in branch refactor/test-architecture-layering with one PR. First finish the per-test migration map and fixture design, then implement and measure. Acceptance requires all five test projects, Windows/macOS Debug/Release CI, unchanged/equivalent solution-wide test coverage, independent diff review, and measured speedup.

**Required sequence after this package:** integrate PR #63, then resume MAP-EXTENT-01 from retained branch `work/map-extent-01-implementation` (PR #62 is closed and unmerged). Refresh against the then-current master and complete implementation tests, independent review and four-platform CI. Do not start Profile Adoption, WP-40-B1 or Theme work ahead of the existing dependency gates.

## 11. Change control and status reporting

- This file controls the overall sequence; domain contracts control detailed semantics within their scope.
- If a phase reveals a missing dependency, update this plan before starting work that relies on the new assumption.
- Changes to product scope or milestone order must include the reason, affected packages and dependency impact.
- Mark a task Complete only after code, tests, independent review and integration evidence exist.
- Keep statuses factual: Proposed, Designed, In Progress, In Review, Implemented, Verified, Blocked or Deferred.
- Do not mark a proposal as implemented or a platform as supported without evidence.
- Historical documents remain for traceability, but current accepted contracts and current code are the execution authority.

## 12. Immediate next action

PR #56 completed FOUNDATION-01C and is integrated at `f9a1c961277f16096bdce79b190712e10374c19c`. Its closure resolved CLOSURE-01 through CLOSURE-04, corrected the convergence-migration defect, and passed independent final acceptance without adding a compatibility migration.

PRA-02 / WP-30C is now fully integrated by PR #58 (merge commit `20d6c81e5feba004ff7d879ebed8e7c698b71c3c`, 2026-11-30). The final merged head is `4d36eea69e0da893442836703a99711548d3e98b`. This includes the independent-review fixes for the create-project→open lifecycle and MapSummary selection consistency. Windows/macOS × Debug/Release CI passed, and user manual GUI acceptance passed. The merged deterministic Demo fixture remains transient presentation-only data; it is not formal map geometry and does not advance WP-40-B1.

**WP-40-B1 is in serial implementation; I1 is integrated and I2 implementation and second-pass technical review are complete; integration is pending.** G0 source re-audit, G1 taskbook acceptance, G2 STYLE-01 palette approval and G3 product-owner implementation authorization are satisfied. PRs #70–#75 were merged into `master` in dependency order on 2026-12-02 after separate explicit merge authorization. I1 is integrated by PR #75 merge commit `076d85014e6c955a0a3a84e886d1244216123a41`; its exact source/test blobs were verified byte-identical to four-platform CI mirror run #902 and technically accepted. I2 is implemented on `feat/wp-40-b1-i2-application-source-loader`: Application-owned Map Initial State and Spatial Reference identities, immutable source snapshot DTO, synchronous authoritative source read, and side-effect-free actual Asset byte/hash/UTF-8/envelope validation. PR #79 is open/Draft; CI run #917 passed Windows Debug/Release and macOS Debug/Release. A second-pass technical review accepted I2 with no P0/P1/P2 findings. It is not merged, and I3 has not started. The broader DESIGN-EXTENT / DESIGN-SCENE / Ownership combined acceptance remains pending; accepted r13/r14 identity/style amendments remain the WP-40-B1 implementation baseline. Theme System remains deferred. Execution remains serial; Windows Debug/Release are mandatory, macOS is informational/non-blocking.


## 10.9 MAP-EXTENT-01 integration (2026-12-01)

PR #65 (`feat(map-extent): complete revision-backed Map Extent and projection`) was merged to `master` using GitHub's normal merge operation. Merge commit: `51552f3f7d51fea5e2cb7ee464154611566d310a`; PR head: `199a5a1b494f29088e535dd9599e9109096c27b6`; pre-merge base: `d6099854c4093955e5abe02234c7df4b31be3e5e`. GitHub compare confirms `master` and the merge commit are identical. PR CI run `46647254867` completed successfully on the exact PR head with all four jobs green: Windows Debug, Windows Release, macOS Debug and macOS Release. The implementation report records 17 added P2-1 projection tests (9 Moq + 8 SQLite :memory:), and solution test totals of 1,326 Debug / 1,322 Release. No separate post-merge CI run was returned by the available PR-run query; the verified evidence is the four-job PR run on the exact merged PR head.

**Retrospective independent review (2026-12-01; merge commit `51552f3f7d51fea5e2cb7ee464154611566d310a`): CHANGES REQUIRED — 1 P2, 2 P3 observations.** P2-01: `SqliteCoreDomainDatabase.Objects.cs` `ValidateExtentVersionShape` accepts `(schemaVersion=1, extent=null)` on both public revision append and Object insertion append paths. This allows a new v1 child to be persisted even though v1 is legacy read-only lineage; new extent-less children must use v2 and declared-extent children v3. Fix by rejecting v1 in append-plan validation while retaining v1 read/fingerprint support, and add a direct persistence-port regression test. P3-01: duplicate `using System;` directive in `SqliteCoreDomainDatabase.Objects.cs`. P3-02: `AppendMapInitialStateRevisionPlan.BaselineSchemaVersion` XML documentation still says all new writes are v2, which is now inaccurate because declared-extent writes use v3. No additional P0/P1/P2 finding was identified in the reviewed Domain, Application, SQLite persistence, migration/model, projection and test diff. **Disposition: NOT ACCEPTED / BLOCKED pending independent review.** Corrective PR #66 (`fix/map-extent-v1-write-guard`) is open at head `3907a82828dc3c11c79501663e81633056e40341`; it restricts new writes to v2/null or v3/declared extent, adds a real-SQLite direct-port regression test, and closes P3-01/P3-02. Corrective CI run `46650340473` (run #844) passed all four Windows/macOS Debug/Release jobs on that exact head. Second-pass inspection verified the shared guard covers both revision append and Object insertion paths, with v1 reads retained. No independent review has been submitted or requested yet; the second-pass inspection is not an independent approval. Do not merge until an independent reviewer accepts the corrective diff. The prior PR CI run `46647254867` remains evidence for the original PR head only. PROFILE-ADOPTION-01 and WP-40-B1 remain gated. Keep execution serial; Theme System remains deferred.

## 10.10 MAP-EXTENT-01 corrective closure and PROFILE-ADOPTION-01 admission (2026-12-01)

Corrective PR #66 (`fix(map-extent-v1-write-guard`) was merged after explicit user authorization to use the documented technical review in place of a separate GitHub-account review. GitHub merge commit: `26d2cf4694862fa3b7b3a6e33d0079c5535b3c49`; exact PR head: `66dbce066bdbb5598b9b6c977d3fac7a302290a5`. GitHub Actions run `46652468472` (run #848) completed successfully on that exact head with Windows Debug, Windows Release, macOS Debug and macOS Release all green. The corrective change rejects newly appended schema-v1/null-extent revisions at the shared persistence append validation boundary, while retaining legacy v1 reads/fingerprint verification; it adds a real-SQLite direct-port regression proving failed append leaves revision count and cursor unchanged, and closes the two P3 cleanup observations. The prior self-review was not represented as a separate GitHub reviewer approval; the user explicitly authorized the alternate acceptance route. MAP-EXTENT-01 is therefore ACCEPTED / INTEGRATED. The PR-triggered four-platform CI is the verified evidence; no separate post-merge workflow run was returned for merge commit `26d2cf4`.

**Next active work package: PROFILE-ADOPTION-01.** Refresh the source baseline from merge commit `26d2cf4694862fa3b7b3a6e33d0079c5535b3c49` / current `master`. First audit the accepted r10 contracts, current Profile/Spatial Reference source code, existing research branch and all adoption-related docs/tests. Produce a bounded, source-backed implementation taskbook and independent review. Only then implement the validator and transaction gate: exact s→t→Q→p* derivation, Gate M, canonical decimal text for SQLite, canonical decimal JSON strings in fingerprints/provenance, structured provenance validation, active Extent revision recheck and real-SQLite rollback tests. Keep adoption fail-closed until all gates pass. Next, apply and independently review the required M1 Profile §3.2 amendment. WP-40-B1 remains blocked until both are accepted and integrated. Theme System remains deferred; no parallel work package is authorized.

## 10.11 PROFILE-ADOPTION-01 taskbook acceptance (2026-12-01)

PR #67 was merged as `d9bba4eee989bf460c2556ab5f5bf8dcdd36335e`. The source-backed taskbook passed the documented technical review and is accepted as the production implementation baseline. The review confirmed the missing r10 adoption validator/service/port, binary64 geometry path, canonical decimal/fingerprint gaps, transaction-time active Extent recheck and the required validator-versioned immutable evidence migration. The product owner authorized this conversation's technical review as the review gate; no GitHub reviewer identity or approval is represented.

CI run `46657417405` was attached to exact PR #67 HEAD `f72c9b63e2abbf1a9a232df07df8ba72b771d363`. Windows Debug and Windows Release passed. Per product-owner decision, Windows Debug + Windows Release are the complete CI success criteria for this project; macOS jobs are informational and non-blocking.

## 10.12 PROFILE-ADOPTION-01 implementation progress (2026-12-01)

Production implementation is active on `feat/profile-adoption-01`, based on PR #67 merge commit `d9bba4eee989bf460c2556ab5f5bf8dcdd36335e`. PR #68 is the implementation checkpoint: https://github.com/luqizheng/worldview/pull/68 (Draft; not mergeable as a completed work package yet).

PA-01 work currently present:
- Added `ExactDecimalText` in Domain for exact Decimal sign/coefficient/scale extraction, normalization, canonical invariant fixed-point formatting/parsing, exact divide-by-two and divide-by-ten, and exact rational comparison by BigInteger cross multiplication.
- Routed `MapExtentRules.FormatCoordinate` / `ParseCoordinate` through the shared helper, preserving the existing Extent canonical-text contract.
- Reconstructed Decimal coefficient words using explicit little-endian reads, avoiding host-endian assumptions.
- Added Domain tests for canonical spellings, negative zero, Decimal magnitude boundaries, exact division including scale-27/28 limits, rational ordering and invalid denominators.
- No PA-02 adoption validator, provenance authority, persistence port or SQLite transaction behavior is claimed complete yet.

Latest recorded implementation HEAD: `4901eb61b6a2451ba902fe580399d4a0395f38b2`. CI run `46663524704` is attached to this exact HEAD. At the time of this update, Windows Debug and Windows Release are both in progress; macOS Debug/Release are queued and non-blocking. Do not mark the implementation package complete or merge PR #68 until all PA-01..PA-06 requirements are met and the Windows Debug/Release checks pass on the final PR HEAD.

Next action: finish PA-01 boundary/cross-vector validation, then proceed serially to PA-02 Profile Adoption validator and provenance. Keep WP-40-B1 blocked until PROFILE-ADOPTION-01 is integrated and the separate M1 Profile §3.2 amendment is accepted and integrated. Theme System remains deferred.


## 10.13 PROFILE-ADOPTION-01 integration and M1 Profile §3.2 amendment admission (2026-12-02)

PR #68 was squash-merged to `master` at `b3afbae793191f137480bd6dbce0b9412e652e15`. The accepted source branch HEAD was `7ff4a3483b7e4231a0ecc9a087e09299026e0f65`; FIX1 independent technical review was ACCEPTED with no remaining P0/P1/P2 findings. The exact PR HEAD CI run `46789366900` passed all four jobs; Windows Debug and Windows Release are the mandatory project gates, while macOS results are informational/non-blocking. PR #68 is closed and merged.

**Next active work package: M1 Profile §3.2 amendment.** The source-backed audit/taskbook is `docs/map-engine/M1-PROFILE-32-AMENDMENT-TASKBOOK.md` on branch `docs/m1-profile-32-amendment-taskbook`, based on this master commit. Its narrow purpose is to make explicit that durable Map Initial State revision/cursor identities and Spatial Reference/Profile Adoption identities are not `WorldStateRevision`; M1 remains `NotEvaluated` until an authoritative World State reconstruction read path exists. The taskbook passed independent technical review 01 (ACCEPTED; report: `docs/map-engine/M1-PROFILE-32-AMENDMENT-TASKBOOK-INDEPENDENT-REVIEW-01.md`). No production code change is authorized or required by the taskbook. WP-40-B1 remains blocked until the amendment is accepted and integrated. Theme System remains deferred; execution remains serial.


## 10.14 M1 Profile §3.2 integration and WP-40-B1 admission audit (2026-12-02)

PR #69 (`docs: amend M1 Profile §3.2 WorldStateRevision identity`) was squash-merged after explicit product-owner authorization. Merge commit: `5a6f26e80068a46a983b495955763719fa695700`; exact PR HEAD: `fe1b2420fc5d8e9bc486955889367acebc94cf2f`; PR is closed and merged. The amendment's independent technical review 02 is ACCEPTED with no P0/P1/P2 findings. The amendment preserves M1 `WorldStateRevision.NotEvaluated` and explicitly excludes Map Initial State revision/cursor, Extent, Spatial Reference/Profile Adoption and presentation identities from `WorldStateRevision.Evaluated`.

Both predecessor packages are now integrated: PROFILE-ADOPTION-01 (PR #68) and the M1 Profile §3.2 amendment (PR #69). WP-40-B1 has therefore been admitted for its source audit and contract-reconciliation phase.

**Blocking finding:** DESIGN-SCENE's r10-era identity/admission clauses, retained unchanged in the current r12 draft (§6.2/§6.2.3, §12 and §14.3), still require WP-40-B1 to mint `MapInitialStateRevisionIdentity` from `MapInitialStateService.ReadActiveState` and wrap it as `WorldStateRevision.Evaluated`. The newly integrated M1 Profile §3.2 explicitly prohibits that identity substitution. The current DESIGN-SCENE header identifies r12 as READY FOR THIRD INDEPENDENT DESIGN REVIEW and says combined Extent/Scene/Ownership acceptance remains pending; it must not be described as an accepted r10 contract. The current Presentation implementation also still accepts a string in `WorldStateRevision.Evaluated` and the M1 factory supplies `NotEvaluated`; the proposed typed Application identity is not implemented. Implementing the DESIGN-SCENE flow literally would violate the accepted M1 Profile.

The source audit/taskbook is `docs/map-engine/WP-40-B1-SOURCE-AUDIT-AND-CONTRACT-RECONCILIATION-TASKBOOK.md` on branch `docs/wp-40-b1-admission-audit`. Recommended direction: preserve M1 §3.2; keep `WorldStateRevision.NotEvaluated` for time-zero Initial State scenes that do not claim reconstructed World State; define a separate Application-owned Map-content revision identity and revise DESIGN-SCENE content identity/encoding and pinned vectors accordingly. This is a recommendation pending independent contract review, not implementation authorization. No production code, tests, migrations or schema were changed in this admission audit. Theme System remains deferred; execution remains serial.


## 10.15 DESIGN-SCENE identity amendment taskbook and proposal (2026-12-02)

PR #71 (`docs/design-scene-identity-amendment`) adds `DESIGN-SCENE-IDENTITY-AMENDMENT-TASKBOOK.md` v0.2 and its independent review reports 01 and 02. The taskbook is ACCEPTED for design work only; PR #71 remains open/Draft and is stacked on PR #70. Review 01 corrected the status label: the current DESIGN-SCENE contract is r12 and its combined Extent/Scene/Ownership acceptance is pending; the conflicting identity/admission clauses originated in r10 and remain unchanged through r12. Review 02 added P1-03: the active immutable Spatial Reference definition is a separate scene-content input because the Map binding/definition identity can change without changing the active Map Initial State revision or ContextFingerprint schema 1.

PR #72 (`docs/design-scene-identity-contract-amendment`) contains `DESIGN-SCENE-IDENTITY-AMENDMENT-PROPOSAL.md`, accepted for contract integration by `DESIGN-SCENE-IDENTITY-AMENDMENT-PROPOSAL-INDEPENDENT-REVIEW-01.md`. It defines separate Application-owned Map Initial State and Spatial Reference identities, preserves M1 `WorldStateRevision.NotEvaluated`, admits only the closed Map Initial State Point/Line/Polygon component set under NotEvaluated, separates SCID/1 blank-scene identity from SCID/2 content-projection identity, and pins byte-level SCID/2 vectors. The proposal defines the scene-specific freshness key as SceneContentIdentity alone, retains the exact ContextFingerprint stamp, and prevents stale publication when source identity changes without a ContextFingerprint change. This paragraph records the pre-integration state; the subsequent r13 integration is recorded in §10.16.

## 10.16 DESIGN-SCENE r13 identity amendment integration (2026-12-02)

PR #72 (`docs/design-scene-identity-contract-amendment`) integrates DESIGN-SCENE revision r13 in `docs/map-engine/DESIGN-SCENE-contract-v0.1.md`. The identity proposal passed independent proposal reviews 01–04; the integrated r13 contract then passed independent contract review 01 (report: `docs/map-engine/DESIGN-SCENE-R13-INDEPENDENT-REVIEW-01.md`). The contract review corrected the SCID2-V1 invariance digest and the ContextFingerprint schema-1 generation-7/8 digests for assembler v3, repaired stale SCN-041/042 references, and clarified historical r8/r5 records. r13 distinguishes source-free blank-only SCID/1 from all content projections (including empty content) using SCID/2; keeps M1 `WorldStateRevision.NotEvaluated`; uses separate Application-owned Map Initial State and active Spatial Reference identities; and defines freshness/stale-result rules independent of ContextFingerprint schema 1. SCN-057–071 and SCID2-V1…V8 are included. The r13 identity amendment is ACCEPTED; the broader Extent/Scene/Ownership combined acceptance remains pending. PR #72 remains open/Draft. No production source, tests, project files, database, migrations, scripts or CI were changed or run. WP-40-B1 implementation remains BLOCKED until a new source-backed implementation taskbook is accepted and the product owner explicitly authorizes implementation.

## 10.17 WP-40-B1 R13 source re-audit and implementation taskbook (2026-12-02)

PR #73 (`docs/wp-40-b1-r13-implementation-taskbook`) is stacked on PR #72 and adds `WP-40-B1-SOURCE-REAUDIT-R13.md`, `WP-40-B1-IMPLEMENTATION-TASKBOOK-R13.md`, and its independent review report 01. The source re-audit is anchored to master `5a6f26e80068a46a983b495955763719fa695700`. It confirms the authoritative Map Initial State read, active Spatial Reference adoption/binding, Object Type pins, geometry manifests and Asset integrity paths, and identifies the missing Application source DTO/read-only asset loader, SCID/2 content projection, content assembler v3/result schema 2, SceneItem/Bounds/Diagnostics model, SceneContentIdentity publication gate, Desktop source-mutation invalidation and real renderer work. It also records that current Asset verification use cases persist state and must not be called as side effects from scene reads; the content reader needs pure read-only byte/hash/envelope verification and exact coordinate payloads. The new taskbook is ACCEPTED by independent implementation-taskbook review 01. It requires STYLE-01 (exact V1 POI/River/Landmass fill/stroke RGBA, stroke widths and marker radii) and explicit product-owner authorization before implementation. No production source, tests, project files, database, migrations, scripts, CI or builds were changed/run. PR #73 remains open/Draft; implementation remains BLOCKED.


## 10.18 WP-40-B1 STYLE-01 neutral palette approval (2026-12-02)

PR #74 (`docs/wp-40-b1-style-01-neutral-palette`) records the product-owner approval of the recommended `BuiltinNeutralStyle/v1` palette and integrates the exact values into DESIGN-SCENE revision r14 §5.7. POI Point uses fill RGBA(231,184,91,255), stroke RGBA(70,82,94,255), stroke width 0.30 and marker radius 1.25 Map-space units. River Line has no fill, stroke RGBA(86,140,175,255), width 0.55 and marker radius 0. Landmass Polygon uses fill RGBA(213,222,208,255), stroke RGBA(122,135,116,255), width 0.35 and marker radius 0. All colors are opaque sRGB. V1 excludes labels, textures, patterns, shadows, interaction variants and zoom-dependent style changes. The R13 implementation taskbook is updated to mark G2 satisfied and to pin exact palette tests. Independent style-amendment review 01 accepts the amendment with no P0/P1/P2 findings. **G0/G1/G2 are satisfied; production implementation remains blocked pending separate explicit G3 product-owner authorization.** PR #74 is stacked on PR #73 and remains Draft; no merge is implied or authorized. No production code/tests/database/migrations/scripts/CI or builds were changed/run. The broader DESIGN-EXTENT / DESIGN-SCENE / Ownership combined acceptance remains pending.


## 10.19 WP-40-B1 production implementation authorization and I1 start (2026-12-02)

The product owner explicitly authorized WP-40-B1 production implementation on 2026-12-02 after G0 source re-audit, G1 taskbook acceptance and G2 STYLE-01 approval. G3 is satisfied. Implementation is serial and begins at I1; no PR merge was authorized by this implementation go-ahead.

I1 branch: `feat/wp-40-b1-i1-domain-geometry-reader`, stacked on PR #74 head `acf2484428799807681f27fa710c1aece8d89f2c`. The first implementation slice adds `WorldView.Domain.Geometry.ExactGeometryEnvelopeReader` with immutable typed Point/LineString/MultiLineString/Polygon/MultiPolygon payloads using exact Decimal coordinates, validates manifest role/family/schema and the active Spatial Reference/precision profile, and adds `InitialStateGeometryMemberValidator` to enforce active Object lifecycle, stable type-key descriptor pin, and required-role-only manifest validation. Tests cover exact Decimal retention, all five admitted geometry shapes, missing/mismatched precision/SR, unsupported envelope format, distinct manifest/envelope version domains, unsupported family/role, noncanonical type key, malformed membership, unknown type/pin and non-active identity. Existing Domain exact-token, envelope and descriptor rules remain the authorities; no mutable Object Definition payload or display name is consumed.

At initial submission, I1's CI verification was pending. That interim status was superseded by §10.20: the verification mirror passed all four jobs, the exact source/test blobs were confirmed identical, the independent technical review accepted I1, and PR #78 was closed. No database/schema/migration changes, no new project/assembly, no renderer or Presentation changes, and no distributed/concurrent architecture were introduced. PRs #70–#75 remain open/Draft and unmerged.


## 10.20 WP-40-B1 I1 Domain reader completion (2026-12-02)

I1 on PR #75 was independently reviewed and accepted for its bounded Domain-reader scope. Review report: `docs/map-engine/WP-40-B1-I1-INDEPENDENT-REVIEW-01.md`. No P0/P1/P2 findings were identified. The implementation retains exact Decimal coordinates from raw JSON number tokens, reuses the authoritative Domain envelope/precision/descriptor validators, validates active Object lifecycle and Object Type pins, and performs no persistence/evidence writes.

The repository's existing branch filters do not run CI on the stacked PR #75 branch. Verification-only PR #78 therefore tested the exact three source/test file blobs from PR #75 against the master baseline. Workflow run `46826547084` / run #902 passed Windows Debug, Windows Release, macOS Debug and macOS Release. All three source/test blob SHAs were compared and matched byte-for-byte. PR #78 was closed after recording evidence and is not to be merged.

**I1 is COMPLETE. I2 has not started.** PR #75 remains open/Draft and unmerged. The dependency chain PR #70 → #71 → #72 → #73 → #74 → #75 remains unmerged. No merge authorization is inferred from the G3 implementation authorization. Under the serial work-package rule, I2 remains blocked until I1 is integrated through the explicitly authorized dependency chain.


## 10.21 WP-40-B1 dependency integration and I2 start (2026-12-02)

After explicit product-owner authorization, PRs #70–#75 were merged into `master` in dependency order using merge commits (not squash), preserving the stacked history:

| PR | Scope | Merge commit |
|---|---|---|
| #70 | WP-40-B1 source audit admission | `6d596ef46fc6b3b5a7d56f22711018b51f85c592` |
| #71 | DESIGN-SCENE identity amendment taskbook | `2ff141690b4e5b2eb84576b7f4c03f47f7f8bf02` |
| #72 | DESIGN-SCENE r13/r14 contract amendment | `bd3f6529b56bee49e86d8b0de76fb8d2563ba76f` |
| #73 | WP-40-B1 R13 implementation taskbook | `5efad7f74d579221b62c37a83576ebfbcc11f5f2` |
| #74 | STYLE-01 neutral palette | `cf48790d5592df8e0cf25e8649912b740b83200f` |
| #75 | I1 exact Domain geometry reader | `076d85014e6c955a0a3a84e886d1244216123a41` |

Each PR was confirmed closed with `merged=true`. The stacked PRs were retargeted to `master` one at a time after the preceding merge; each exact head SHA was supplied to GitHub's merge operation. No unrelated PR or temporary verification PR was merged. PR #78 remains closed and verification-only.

I1 is now integrated. Its bounded Domain reader review was accepted with no P0/P1/P2 findings. Workflow run `46826547084` / #902 passed Windows Debug, Windows Release, macOS Debug and macOS Release against source/test blobs verified byte-identical to PR #75. No new database/schema/migration/project/assembly or concurrency infrastructure was introduced.

**I2 started serially** on branch `feat/wp-40-b1-i2-application-source-loader`, based on I1 merge commit `076d85014e6c955a0a3a84e886d1244216123a41`. Scope: Application-owned immutable `MapInitialStateContentIdentity` and `SpatialReferenceDefinitionIdentity`; authoritative synchronous source snapshot read with Project/Map/revision/cursor/SR binding checks, Object lifecycle/type-pin and manifest validation, active extent handling and Asset metadata closure; asynchronous read-only Asset loader that verifies actual byte length and SHA-256, parses strict UTF-8, and reuses the I1 exact typed geometry reader without integrity/evidence writes. I2 remains in progress pending implementation tests and independent review. No I3 work starts before I2 is complete and integrated.


## 10.22 WP-40-B1 I2 implementation and CI verification (2026-12-02)

I2 implementation is complete on `feat/wp-40-b1-i2-application-source-loader`, based on I1 merge commit `076d85014e6c955a0a3a84e886d1244216123a41`. Implementation report: `docs/map-engine/WP-40-B1-I2-APPLICATION-SOURCE-LOADER-REPORT.md`.

The Application layer now owns separate immutable `MapInitialStateContentIdentity` (ProjectId/MapId/RevisionId) and `SpatialReferenceDefinitionIdentity` (ProjectId/SpatialReferenceId/DefinitionVersion/DefinitionFingerprint). CursorVersion is retained only as source-read coherence evidence and is excluded from both semantic identities. The synchronous source use case validates active Map/MapSpace, active revision/cursor ownership, immutable active Spatial Reference, member ownership/lifecycle/type pins, Map registration, manifest/Asset metadata and declared extent. It performs a final Map/state re-read to reject a torn source snapshot. Presentation-facing DTOs do not expose persistence records or database handles.

The asynchronous Asset loader reads through `IAssetStore.OpenReadAsync`, bounds the read by declared byte length, verifies actual byte length and recomputed SHA-256, decodes strict UTF-8 and delegates envelope/profile/family/dimension/typed exact-Decimal validation to I1's `ExactGeometryEnvelopeReader`. It performs no Asset integrity-state mutation and writes no envelope validation evidence. No database/schema/migration/project/assembly or concurrency infrastructure changed.

CI run `46836180680` / #917 passed all four jobs on exact I2 implementation HEAD `5fc18a06c7a0338be35fa04894b9330336cdd933`: Windows Debug, Windows Release, macOS Debug and macOS Release. All five test assemblies passed in each matrix job. Release: Application 200, Domain 649, Infrastructure 422, Presentation 111, Desktop 178 (1,560 total). Debug: Application 200, Domain 649, Infrastructure 422, Presentation 111, Desktop 182 (1,564 total). The two earlier failed attempts exposed and corrected (1) a missing test namespace import and (2) the incorrect assumption that the initial Map cursor version must be >=1; Map creation intentionally initializes cursor_version=0. The final run is fully green.

A second-pass technical review accepted I2 with no P0/P1/P2 findings. Review record: `docs/map-engine/WP-40-B1-I2-INDEPENDENT-REVIEW-01.md`. **I2 implementation and technical review: COMPLETE; integration: PENDING.** PR #79 remains open/Draft and unmerged. I3 must not start until I2 is integrated.

## 10.23 WP-40-B1 I2 macOS remediation and final branch verification (2026-12-02)

The final I2 branch was rechecked after the macOS-related correction was pushed. Commit `99f3610c28078ea8748cb697755a0441d1af19ef` hardens the Asset loader to require canonical non-empty GUID MapSpace identity and to revalidate Spatial Reference ProjectId ownership. Commit `5fc18a06c7a0338be35fa04894b9330336cdd933` updates the source DTO test fixture to use a canonical GUID MapSpace identity. The latter is the exact implementation HEAD used by CI run #917 (`46836180680`), which passed Windows Debug/Release and macOS Debug/Release; all five test assemblies passed in each matrix job.

The branch tip is `4950dcef9af8a90a5baf49642f6aadca39062181`. Its only change after the reviewed implementation HEAD is documentation (commit `docs: record WP-40-B1 I2 review and final CI evidence`). CI run #918 (`46836869389`) passed all four Windows/macOS Debug/Release jobs on that exact branch tip. The implementation review remains ACCEPTED with no P0/P1/P2 findings.

**I2 implementation, review and cross-platform CI are complete. PR #79 remains open/Draft and unmerged; I2 integration and I3 remain blocked pending explicit product-owner merge authorization.**


## 10.24 WP-40-B1 I2 integration (2026-12-02)

PR #79 (`feat: implement WP-40-B1 I2 scene source snapshot and Asset loader`) was marked ready for review after the final branch-tip verification, then merged into `master` with a regular merge commit after explicit product-owner authorization.

- PR: https://github.com/luqizheng/worldview/pull/79
- Reviewed PR head: `432da92c14b7e5987fec24ee96760b4bc0f69eb2`
- Merge commit / new `master` HEAD: `672f1d0efc132366f1a779b6bd45c26515dbbc44`
- Final exact-head CI: run #920 (`46839164914`), all four Windows/macOS Debug/Release jobs passed.
- Independent second-pass review: ACCEPTED, with no P0/P1/P2 findings.
- The PR includes the I2 implementation, MapSpace canonical GUID and Spatial Reference ownership hardening, test fixture correction, implementation report, review record and updated taskbook.

**I2 is COMPLETE and INTEGRATED.** This supersedes the pre-merge status in §10.22 and §10.23 that PR #79 was still open/Draft and integration was pending.

The next serial implementation slice is I3, as defined by the current WP-40-B1 implementation taskbook. I3 may now be admitted for its prescribed source/contract checks; do not expand its scope or start later slices in parallel. Preserve the project constraints: local-first single-user Windows/macOS desktop application, no multi-user/concurrency infrastructure, and no unnecessary compatibility work for nonexistent production data.


## 10.26 WP-40-B1 I3 implementation and review acceptance (2026-12-02)

I3 is implemented on PR #80 (`feat/wp-40-b1-i3-presentation-scid2-scene-model`), exact reviewed HEAD `14485074deb869e6bc6b62ff606fb751380ccdda`, based on master `acfda8617623034a095da7a5943acf51f14893ae`. Independent technical review 01 ACCEPTED the bounded I3 scope with no P0/P1/P2 findings; report: `docs/map-engine/WP-40-B1-I3-INDEPENDENT-REVIEW-01.md`. Windows Debug and Release both passed Restore, Build and Test on exact HEAD in workflow run #979 (`46851159818`). The P2 no-visible-ink Point/Line style defect identified in the earlier review was fixed and regression-tested. The temporary CI policy is Windows Debug/Release only; macOS remains a supported target platform but its CI is deferred and is not a current blocking gate.

**I3 implementation, Windows CI and technical review are COMPLETE; integration is PENDING explicit product-owner authorization. PR #80 remains Open/Draft and unmerged. I4 remains blocked until I3 is integrated into master.** Do not infer merge authorization from the request to continue implementation/review.


## 10.27 WP-40-B1 I3 integration and I4 admission (2026-12-02)

The prior §10.26 pre-integration status is superseded. After explicit product-owner authorization, PR #80 was merged into `master` using a regular merge commit.

- PR #80: https://github.com/luqizheng/worldview/pull/80
- Reviewed branch HEAD: `4b8c5c234927978188e792a5ec515ccf144a2fb1`
- Merge commit / `master` HEAD at integration: `0d3b5d598e0f5857134e11df67ad8ea041d6eb78`
- Exact reviewed HEAD Windows Debug and Release CI: run #979 (`46851159818`), both passed Restore, Build and Test.
- Independent review: ACCEPTED; no P0/P1/P2 findings; report `docs/map-engine/WP-40-B1-I3-INDEPENDENT-REVIEW-01.md`.
- macOS remains a supported target, but its CI is temporarily disabled by product-owner decision and is not a current gate.

**I3 is COMPLETE and INTEGRATED. I4 is now the sole active implementation slice.** I4 must implement content projection and assembler v3 per R13 §§5.6, 8.2 and 9. It must consume the immutable I2 source snapshot/validated geometry payloads and I3 scene models/SCID2 identity. Keep the closed M1 NotEvaluated capability set (POI Point, River Line, Landmass Polygon), content result schema 2, context version 3, and correct empty-content semantics. Source-free blank-only SCID/1 remains a separate path. Do not start I5, publication coordination, Desktop refresh or renderer integration in this slice.


## 10.28 WP-40-B1 I4 implementation, review and CI acceptance (2026-12-02)

I4 implementation is complete on PR #81: https://github.com/luqizheng/worldview/pull/81

- Branch: `feat/wp-40-b1-i4-content-projection-assembler-v3`
- Base: `0d3b5d598e0f5857134e11df67ad8ea041d6eb78`
- Reviewed implementation HEAD: `0a0aead2f314ba2a1834bd538d47e8bfad23e4e2`
- Review report: `docs/map-engine/WP-40-B1-I4-INDEPENDENT-REVIEW-01.md`
- Second-pass technical review: **ACCEPTED**, no P0/P1/P2 findings.
- Exact-head Windows CI run #1012 (`46872970443`): Debug PASS (1,607/1,607 tests); Release PASS (1,603/1,603 tests).
- macOS CI remains temporarily disabled by product-owner decision; macOS remains a supported target platform and is not claimed validated by this I4 gate.

I4 delivers the immutable M1 content projector, result schema 2, assembler v3, SCID/2 source identity retention, deterministic Polygon→Line→Point ordering, exact decimal-to-binary64 conversion, closed POI/River/Landmass geometry handling (including multi-part families), fail-closed validation, SCID/2 empty-content semantics, and optional-layer ordering after the content layer. Source-free blank-only SCID/1 remains separate.

**I4 implementation, regression tests, review and active Windows CI are COMPLETE/ACCEPTED. PR #81 remains unmerged pending explicit product-owner merge authorization. I5 is blocked until I4 is integrated into master.** No I5 publisher/coordinator/Desktop refresh or I6 renderer work has been started.


## 10.29 I4 PR review handoff (2026-12-02)

PR #81 was marked **Ready for review** after the implementation review and exact-head verification.

- PR: https://github.com/luqizheng/worldview/pull/81
- Current branch HEAD: `3f387e612c67a72572c9574a49c51944f79f0312`
- This HEAD contains only the implementation/review record and plan/taskbook documentation; the reviewed implementation HEAD remains `0a0aead2f314ba2a1834bd538d47e8bfad23e4e2`.
- Exact current-HEAD Windows Debug/Release CI: run #1014 (`46873801570`), both PASS Restore, Build and Test.
- PR is open, Ready for review, mergeable and unmerged.

**I4 is review-accepted and ready for integration. It must not be merged without explicit product-owner authorization. I5 remains blocked until the merge commit is present on master.**


## 10.30 WP-40-B1 I4 integration and I5 admission — 2026-12-02

PR #81 was merged into master using a regular merge commit after explicit product-owner authorization.

- PR: https://github.com/luqizheng/worldview/pull/81
- Reviewed PR HEAD: 7929db8a30bdc580afeac9e189c990d96bc903ad
- Merge commit and verified master HEAD: be0383c37a55e0a9d2af1fb8b05de5a248b3fd37
- I4 review: ACCEPTED, no P0/P1/P2 findings.
- Exact current-head Windows Debug/Release CI run #1015 (46874416551): both PASS Restore, Build and Test.
- macOS remains a supported target; macOS CI remains temporarily disabled by product-owner decision.

**I4 is COMPLETE and INTEGRATED. I5 is now the sole active WP-40-B1 implementation slice**, on branch `feat/wp-40-b1-i5-publication-source-refresh`, based on merge commit `be0383c37a55e0a9d2af1fb8b05de5a248b3fd37`.

I5 extends the existing per-viewport coordinator/publisher and Desktop host path only. It must activate the authoritative SCID/2 source identity synchronously before the first asynchronous Asset load, invalidate in-flight candidates before any source-changing command, preserve the last-known-good snapshot across same-semantic source refresh, and reissue from the unchanged authoritative source after a failed mutation. The existing publication gate remains the single atomic publication authority. No event bus, polling, worker pool, distributed lock, generalized concurrency service, new project/assembly, database/schema/migration change or I6 renderer work is admitted.


## 10.31 WP-40-B1 I5 implementation, review and CI acceptance — 2026-12-02

I5 is implemented and technically accepted on PR #82: https://github.com/luqizheng/worldview/pull/82

- Branch: `feat/wp-40-b1-i5-publication-source-refresh`
- Base: I4 merge commit `be0383c37a55e0a9d2af1fb8b05de5a248b3fd37`
- Reviewed implementation HEAD: `108417fd28328022795b3760f75b51746658a221`
- Review report: `docs/map-engine/WP-40-B1-I5-INDEPENDENT-REVIEW-01.md`
- Independent technical review: **ACCEPTED**, no P0/P1/P2 findings.
- Exact reviewed-head Windows CI run #1043 (`46882502069`): Debug PASS (1,617/1,617); Release PASS (1,613/1,613).
- macOS CI remains temporarily disabled by product-owner decision; macOS remains a supported target platform and is not claimed validated by I5.

I5 delivers:
1. The real Desktop map-workspace composition path now captures the authoritative Map Initial State and Spatial Reference source snapshot synchronously, computes SCID/2, and activates it with the exact request ContextFingerprint and request sequence before asynchronous Asset loading begins.
2. The coordinator validates both required result envelopes, exact ContextFingerprint, result schema/subsystem, SCID/2 and both typed source identities before assembly. It checks the desired SCID/2 again immediately before assembly.
3. Assembly and the final publisher call are serialized in the existing per-viewport coordinator gate. The publisher's atomic final gate independently checks request sequence, ContextFingerprint, SCID/2, both typed source identities and monotonically increasing snapshot version.
4. The Desktop host exposes one source-mutation entry point. It invalidates/cancels the active candidate before invoking a source-changing command, blocks new refresh requests while the command is active, and retains the last-known-good complete snapshot.
5. After success or failure, the host re-reads through the latest workspace semantic context and reissues the content request. A failed command is propagated after the unchanged authoritative source refresh has been attempted.
6. Viewport-only generation changes do not request content projection. Semantic Branch changes and Map Initial State / Spatial Reference identity changes produce new content identities. Empty content is published as SCID/2; source-free blank-only SCID/1 remains separate.

Regression coverage includes empty SCID/2 publication, identity activation before preparation, same-ContextFingerprint Map Initial State revision and Spatial Reference changes, semantic Branch switching, synchronous-source-capture invalidation races, stale-source publisher rejection, last-known-good retention, Desktop source-mutation success/failure refresh and viewport-resize no-refresh behavior.

**Desktop scope note:** the current Desktop UI has no invocation sites for `AuthorFirstSliceGeometryUseCase` or `DeclareMapExtentUseCase`; these Application use cases are not currently exposed as Desktop commands. The new ViewModel host entry point is the required route for any future command call sites. No existing Desktop source-changing command was left bypassing the barrier.

No I6 renderer work, database/schema/migration changes, new project/assembly, event bus, polling, worker pool, distributed lock or generalized concurrency service was introduced.

**I5 implementation, regression tests, independent review and active Windows CI gates are COMPLETE/ACCEPTED. PR #82 is ready for integration but remains unmerged pending explicit product-owner authorization. I6 remains blocked until I5 is integrated into master.**

## 10.32 WP-40-B1 I5 integration and I6 admission — 2026-12-02

PR #82 was merged into `master` after explicit product-owner authorization.

- PR: https://github.com/luqizheng/worldview/pull/82
- Branch: `feat/wp-40-b1-i5-publication-source-refresh`
- Merged PR HEAD: `a49b0ffc2d0100f5a7929c2bacbb1f884834f84d`
- Merge commit: `9ef9e166a97e17e86675512a205d0bff75660481`
- GitHub confirms PR #82 is CLOSED / MERGED.
- Exact current PR-head Windows CI run #1045 (`46883549910`): Debug and Release passed; the reviewed implementation-head run #1043 also passed.
- Independent technical review: ACCEPTED, no P0/P1/P2 findings.
- macOS remains a supported target; its CI is temporarily disabled by product-owner decision and is not claimed validated by I5.

**I5 is COMPLETE and INTEGRATED. I6 Desktop Renderer is now the sole admitted active implementation slice** under WP-40-B1 Taskbook R13 §5.8. I6 is limited to rendering real Point/Line/Polygon SceneSnapshot content in deterministic Landmass → River → POI order, using the existing camera/viewport transform and approved STYLE-01 values, with binary64 map coordinates retained through camera transformation and default framing resolved from validated Map Extent → RenderBounds → neutral default. Keep ViewportDemoScene as a separate Desktop-only acceptance fixture.

I6 must not add hit testing, selection, editing, labels, culling, spatial indexes, LOD, database/schema/migration changes, new projects/assemblies, distributed or generalized concurrency infrastructure, or other out-of-scope subsystems. Proceed serially: inspect current master and existing renderer/tests first, implement the bounded slice, run Windows Debug/Release CI, then request independent review. Do not claim macOS validation while its CI matrix remains disabled.

## 10.33 WP-40-B1 I6 implementation and second-pass review — 2026-12-02

I6 Desktop Renderer is implemented on PR #83: https://github.com/luqizheng/worldview/pull/83

- Branch: `feat/wp-40-b1-i6-desktop-renderer`
- Reviewed implementation HEAD: `eca2e8cf59354673ac542216ddae50bbbc808aac`
- Review report: `docs/map-engine/WP-40-B1-I6-INDEPENDENT-REVIEW-01.md`
- Second-pass technical review: **ACCEPTED**, no P0/P1/P2 findings.
- Exact reviewed implementation-head Windows CI run #1063 (`46890116571`): Debug PASS (Desktop.Tests 192/192); Release PASS (Desktop.Tests 188/188); complete solution tests passed in both configurations.
- macOS CI remains temporarily disabled by product-owner decision; macOS remains a supported platform and is not claimed validated.

I6 delivers:
1. Formal SceneSnapshot rendering from `SceneLayerIds.MapGeometry` only.
2. Deterministic Landmass polygon → River line → POI point draw order.
3. Approved STYLE-01 colors, map-space stroke widths and marker radii.
4. Binary64 map-to-logical-viewport transformation; DPI scaling is applied before narrowing to Skia device coordinates.
5. Default framing from the authoritative declared Map Extent only when its Map Initial State and Spatial Reference identities match the published snapshot; otherwise the last-known-good snapshot RenderBounds is used. Empty bounds fall back to the neutral default camera.
6. The declared extent stays outside SceneSnapshot and is carried from the same authoritative source capture. Camera state is applied on the UI thread, and frame capture retains the single atomic snapshot read.
7. Explicit user camera changes are preserved across source refreshes; ViewportDemoScene remains a separate Desktop-only fixture.

No hit testing, selection, editing, labels, culling, spatial indexes, LOD, database/schema/migration changes, new projects/assemblies, or generalized/distributed concurrency infrastructure were introduced.

**I6 implementation and second-pass technical review are COMPLETE/ACCEPTED. PR #83 remains open pending integration authorization. I7 remains the next serial slice after I6 is integrated.**


## 10.34 WP-40-B1 I6 corrected review, fallback regression coverage and exact-head verification — 2026-12-02

This entry supersedes the I6 review disposition recorded in §10.33. The earlier review at `eca2e8cf59354673ac542216ddae50bbbc808aac` incorrectly claimed that focused tests existed for each identity mismatch and the neutral fallback. Those tests were absent at that revision, so its ACCEPTED disposition is withdrawn and must not be treated as acceptance evidence.

The defect in review evidence was corrected on PR #83:

- PR: https://github.com/luqizheng/worldview/pull/83
- Branch: `feat/wp-40-b1-i6-desktop-renderer`
- Corrected implementation/test HEAD: `e26c9ab6f5497636c66236d44c2011864a0036a9`
- New isolated identity cases: Map Initial State mismatch with Spatial Reference matching; Spatial Reference mismatch with Map Initial State matching. Each proves the stale extent is ignored and the current snapshot RenderBounds is used.
- Empty-bounds fallback case: publishes a real SCID/2 snapshot with empty content bounds and asserts exact `ViewportCamera.Default` values.
- Corrected review report: `docs/map-engine/WP-40-B1-I6-INDEPENDENT-REVIEW-01.md`.
- Exact-head Windows CI run #1070 (`46914780485`): Debug PASS, Desktop.Tests 195/195; Release PASS, Desktop.Tests 191/191. Both new mismatch cases and the empty-bounds test executed successfully.
- The implementation's numeric fit guard rejects non-finite/non-positive dimensions and zoom; a dedicated invalid-bounds fixture is not included, and the review records this distinction rather than overstating test coverage.
- macOS remains a supported target, but its CI matrix is temporarily disabled and this work has not been validated on macOS.

The corrected review found no remaining P0/P1/P2 findings in the I6 scope. I6 implementation, focused fallback tests, corrected independent review and active Windows Debug/Release CI are **ACCEPTED at the corrected HEAD**.

PR #83 was merged into `master` after explicit product-owner authorization; see §10.35. I6 is integrated. I7 may now be admitted as the next serial work package after reviewing the integrated master baseline. Continue to honor the single-machine Windows/macOS desktop boundary; do not introduce distributed or generalized concurrency infrastructure.


## 10.35 WP-40-B1 I6 integration — 2026-12-02

The product owner explicitly authorized integration of I6. PR #83 was successfully merged into `master`.

- PR: https://github.com/luqizheng/worldview/pull/83
- Branch: `feat/wp-40-b1-i6-desktop-renderer`
- Final PR HEAD: `691bd10a3ebcc680034c1508dc11d89800c54db8`
- Merge commit: `8ff698abc9aa58647d3c903612e05ce9a8968767`
- GitHub confirms PR #83 is CLOSED / MERGED.
- Exact implementation/test HEAD CI run #1070 (`46914780485`): Windows Debug PASS (Desktop.Tests 195/195); Windows Release PASS (Desktop.Tests 191/191).
- Exact documentation HEAD CI run #1073 (`46915886260`): Windows Debug and Release PASS.
- macOS remains a supported platform; CI was disabled and no macOS validation is claimed.
- Corrected review report: `docs/map-engine/WP-40-B1-I6-INDEPENDENT-REVIEW-01.md`; the earlier inaccurate ACCEPTED disposition at `eca2e8c` is superseded.

**I6 is COMPLETE and INTEGRATED into master. I7 is eligible to begin as the next serial slice, subject to reading the current plan/taskbook and checking the integrated master baseline.**


## 10.36 V1.0 platform scope and I7 admission — 2026-12-02

The product owner has explicitly decided that **macOS is out of scope until after V1.0**. This supersedes earlier planning language that treated Windows and macOS as simultaneous V1.0 targets.

### Binding platform policy

1. Windows is the only implementation, CI, test, desktop-runtime and release-acceptance platform before V1.0.
2. Keep the existing GitHub Actions matrix at `windows-latest` × `Debug/Release`. Do not re-enable macOS CI before V1.0.
3. Do not schedule macOS builds, tests, packaging, GUI acceptance or platform-specific fixes before V1.0.
4. Do not add macOS-only abstractions, compatibility branches or dependencies before V1.0. Keep architecture clean and avoid gratuitous Windows coupling, but do not spend V1.0 effort validating or adapting macOS.
5. macOS support is deferred, not cancelled. Reassess it as a separate post-V1.0 work package.
6. Historical four-platform CI results remain historical evidence only; they do not create a current macOS acceptance obligation.

### I7 redefinition

I7 is renamed **Windows V1.0 End-to-End Acceptance**. It is not cross-platform acceptance.

I7 must verify the integrated WP-40-B1 path on Windows:
- Restore, build and test the complete solution in Debug and Release on the exact candidate HEAD.
- Exercise real Domain-backed map content through source capture, Asset validation, SCID/2 assembly, publication and Desktop rendering; do not substitute the demo fixture.
- Verify deterministic Landmass → River → POI rendering, declared-extent identity matching and RenderBounds/default-camera fallback behavior.
- Verify viewport interaction and lifecycle: resize/DPI behavior on Windows, pan/zoom, loading/cancellation/failure recovery, workspace/tab close and resource disposal.
- Run the available end-to-end and regression suites; record any remaining manual GUI acceptance explicitly.
- Obtain independent technical review of the I7 evidence and close findings before declaring I7 complete.

I7 does not add new rendering features, macOS work, database/schema/migration changes, generalized concurrency infrastructure, or new subsystems. It is an acceptance/evidence slice, not permission to expand product scope.

**Current admission:** I6 is COMPLETE and INTEGRATED by PR #83. I7 is the next serial slice and may proceed against the current master baseline under this Windows-only V1.0 policy. No macOS validation is required or implied.


## 10.37 WP-40-B1 I7 Windows V1.0 acceptance baseline audit — 2026-12-03

PR #84 is integrated at merge commit `461aa8e62548fc7cf5ebdf88a3a70071d1e363be`. The current I7 baseline audit is `docs/map-engine/WP-40-B1-I7-WINDOWS-E2E-ACCEPTANCE-REPORT.md`.

The production Desktop composition root is wired to the real SQLite/Asset/SCID2/SceneSnapshot content path. Existing tests cover each major layer, including renderer pixels and Desktop lifecycle. However, the inspected tests do not yet prove one populated real Domain-backed map from persisted SQLite state and actual Asset bytes through the production Desktop preparation factory and Skia rendering. Physical Windows GUI evidence is also not present in the inspected automated suite.

I7 therefore remains **IN PROGRESS**. The bounded next work is a real-content Desktop integration test using temporary SQLite and file-backed Assets, exact-head Windows Debug/Release solution CI, recorded Windows GUI acceptance, and independent review. Do not treat component-level tests or the demo fixture as end-to-end evidence. No new feature scope, schema/migration, macOS work or generalized concurrency infrastructure is authorized.


I7 的具体实施任务已细化到 `docs/map-engine/WP-40-B1-I7-REAL-CONTENT-DESKTOP-E2E-TASK.md`：要求使用真实 SQLite 文件、FileAssetStore、Profile Adoption、正式 Geometry Asset envelope validation、POI/River/Landmass membership，以及生产 Desktop 组合入口；禁止 fake store、预组装 SceneSnapshot 和 raw SQL 伪造可信验证证据。该任务仅是实施约束，不代表代码或验收已完成。


## 10.38 WP-40-B1 I7 real-content Desktop E2E implementation and exact-head CI — 2026-12-03

PR #86 implements the missing populated-map Desktop end-to-end path on branch `feat/wp-40-b1-i7-real-content-desktop-e2e`, based on the I7 audit integration commit `af622d1e1843d1bece66467d9de5d7e383a7a277`.

The production content preparation factory is extracted into an internal Desktop helper used by both `Program` and the real-content E2E test. The test creates a real on-disk SQLite project and file-backed Asset Store, establishes Map Extent and Spatial Reference through supported services, authors POI/River/Landmass through the formal Application use case, and exercises SCID/2 identities, SceneItems, actual Skia pixel rendering, STYLE-01 overlap order, source mutation, last-known-good refresh behavior, stale candidate rejection and resource cleanup. No raw SQL, fake central-path store, memory database, schema or migration change is introduced. The test can optionally export a separate populated project copy via `WV_I7_GUI_FIXTURE_OUT` for physical Windows GUI acceptance while still deleting its own temporary package.

Exact implementation HEAD `b7a44746dc022462f824413de295d6a5bb2b54f7` passed full Windows Debug/Release Restore, Build and Test in [workflow 47051000482](https://github.com/luqizheng/worldview/actions/runs/47051000482):
- Debug: 1,628 passed, 0 failed (Desktop: 196 passed).
- Release: 1,624 passed, 0 failed (Desktop: 192 passed; four existing DEBUG-only tests are excluded).

**I7 remains IN PROGRESS.** Physical Windows GUI acceptance is NOT RUN and still requires recorded Windows version/build, application commit/configuration, monitor resolution and display scaling. Independent technical review of PR #86 is also PENDING. PR #86 remains OPEN/DRAFT and unmerged. Do not infer GUI acceptance from CI and do not declare I7 complete until the remaining gates are resolved.


## 10.39 WP-40-B1 I7 CI revalidation, physical GUI evidence and independent review — 2026-12-03

PR #86 HEAD was re-verified from GitHub: `28588f756d294d98bd26feb223f7a7eee22695ab` (three docs-only commits after implementation HEAD `b7a44746`), with CI in [workflow 47051594309](https://github.com/luqizheng/worldview/actions/runs/47051594309): Debug 1,628 / Release 1,624 passed, 0 failed. After the P1 fixture-path fix, the final PR HEAD is `dae860dde93a1cf13fdd1841e5eea49082f4ddde`; full Windows Debug/Release CI was re-run at that exact HEAD in [workflow 47063118507](https://github.com/luqizheng/worldview/actions/runs/47063118507): Debug 1,631 passed / 0 failed (Desktop 199), Release 1,627 passed / 0 failed (Desktop 195; four DEBUG-only tests excluded). The earlier `47051000482` evidence belongs to `b7a44746`.

Physical Windows GUI acceptance was performed and recorded in `docs/map-engine/WP-40-B1-I7-WINDOWS-E2E-ACCEPTANCE-REPORT.md` §11: Windows 11 Pro 26H2 build 26300.9974, interactive session, 1536×960 display, 100% scaling, Debug app at the HEAD above. Observed: app launches; real fixture project opens; the real "I7 populated map" opens from the normal map dialog and publishes `场景已发布（快照 v1）`; zoom control state changes; window resize does not crash; clean exit with no stderr output. Not verifiable in this session: on-screen pixels (all screen-capture APIs failed), mouse wheel/pan state changes, resize visuals, GUI refresh and a dedicated close-reopen cycle; these are recorded as INCONCLUSIVE/NOT RUN, not as passes.

A P1 defect was found through the GUI run: the documented `WV_I7_GUI_FIXTURE_OUT` path had no `.wvproject` suffix, so `ProjectPackageValidator` rejected the exported package. Fixed in the E2E test by `NormalizeGuiFixtureOutputPath` plus the `GuiFixtureOutput_CarriesPackageSuffix` theory; all 4 focused tests pass and the corrected fixture opened and published a scene in the real app.

A formal review report exists at `docs/map-engine/WP-40-B1-I7-INDEPENDENT-REVIEW.md` (Review ID `I7-RV-2026-12-03-001`, Reviewed HEAD `dae860dde93a1cf13fdd1841e5eea49082f4ddde`). Because the same executor performed both the implementation fix and the review, the review is `SELF_REVIEW`, not an independent approval; its verdict is **CHANGES_REQUIRED** with R-14 `BLOCKED`. No P0; P1: I7-RV-001 fixed, I7-RV-005 (GUI evidence) and I7-RV-006 (independence) open; P2 I7-RV-002 fixed; P3 I7-RV-003/004 open (refresh-failure LKG path; overlap pixel margin).

**I7 is still NOT complete.** The automated real-content chain and exact-head CI pass, but visual pixel confirmation and the GUI refresh/close-reopen cycle remain unverified, and the independent-review gate is unsatisfied (`SELF_REVIEW`). Per §9, `I7 Completion = INCOMPLETE`; PR #86 remains OPEN/DRAFT and unmerged, pending explicit product-owner authorization.


## 10.40 WP-40-B1 I7 final PR HEAD CI synchronization — 2026-12-03

The current PR #86 state was re-queried from GitHub:

- PR: https://github.com/luqizheng/worldview/pull/86
- State: OPEN / DRAFT / unmerged.
- Reviewed Code HEAD: `dae860dde93a1cf13fdd1841e5eea49082f4ddde`.
- Final PR HEAD: `6f9be6d9037d3739822ebfa04e15e6c4bcb7316c`.
- The commits between those SHAs are documentation-only; implementation and test source are unchanged.
- Exact Final PR HEAD Windows CI: [workflow 47063953358](https://github.com/luqizheng/worldview/actions/runs/47063953358). Windows Debug and Release jobs both completed Restore, Build and Test successfully.

This corrects the stale final-HEAD/CI references in §10.39 and the PR description. It does not upgrade the formal review verdict: the review remains CHANGES_REQUIRED, its original reviewer designation is SELF_REVIEW, and physical GUI visual confirmation plus GUI refresh/close-reopen remain incomplete.

**I7 remains IN PROGRESS and PR #86 must remain unmerged.** The next required work is to obtain physical Windows GUI evidence in a session with functioning screen capture and a genuinely independent technical review. The refresh-failure LKG test and overlap-probe hardening remain review follow-ups; do not represent them as completed by this documentation/CI synchronization.


## 10.41 WP-40-B1 I7 refresh-failure LKG regression evidence — 2026-12-03

Independent-review finding I7-RV-003 (P3) required automated evidence that a failed post-mutation refresh preserves the last-known-good snapshot. Source inspection of `PresentationRequestCoordinator` and `SceneSnapshotPublisher` found no production defect: preparation failures return `State=Failed` before candidate assembly and publication, and source-mutation invalidation deliberately retains `Publisher.Current`. Only the test was changed.

Implementation/test HEAD: `a9bb383fdf20ba18c8f5a986b6b70be65a712493`. PR #86 test-only change: `DesktopRealMapContentEndToEndTests.RefreshPreparationFailure_PreservesLastKnownGoodSnapshot_AfterRealSourceMutation`. It uses the real on-disk SQLite project and file-backed AssetStore, the production `DesktopContentScenePreparationFactory`, a real POI mutation, and a deterministic preparation-time exception injected through the existing test seam after authoritative source capture and before Asset loading/publication. It asserts the caller-visible `Failed` outcome and diagnostic, then proves the previously published snapshot is unchanged by reference, version, revision, SCID/2 identity, geometry signature, item counts and publisher counters; no partial candidate appears, and the package/temporary files are deleted.

Focused Debug/Release runs passed; ten repeated Debug runs passed with explicit gates and no sleeps. Full local Windows suites: Debug 1,632 / Release 1,628 passed, 0 failed. Exact-head Windows CI: [workflow 47111629382](https://github.com/luqizheng/worldview/actions/runs/47111629382), Debug 1,632 and Release 1,628 passed, 0 failed. The historical review report keeps its `CHANGES_REQUIRED` / `SELF_REVIEW` verdict and records this as a later fix-evidence addendum for I7-RV-003 only.

**Refresh-failure LKG now has automated regression evidence at HEAD `a9bb383f`.** This does not complete I7: physical Windows GUI visual confirmation, GUI refresh/close-reopen and a genuinely independent review remain open. I7-RV-004 (overlap pixel margin) remains open. PR #86 remains OPEN / DRAFT and unmerged.


## 10.42 WP-40-B1 I7 product-owner manual GUI acceptance — 2026-12-03

The product owner explicitly confirmed that the requested Windows physical GUI acceptance has already been manually performed and passed. The confirmed scope includes application startup, opening the real populated map, visual POI/River/Landmass verification, wheel zoom, drag-pan, window resize, content refresh, and close/reopen.

- Physical Windows GUI acceptance: **PASS — product-owner-confirmed manual acceptance**.
- Evidence qualification: this is an explicit owner attestation. No new screenshot files, capture logs, Windows build, monitor resolution or display-scaling metadata were supplied with the confirmation. Do not describe the earlier failed screen-capture automation as successful or invent artifacts.
- The prior NOT RUN / INCONCLUSIVE observations remain valid historical records of the earlier automation session; the later owner confirmation supersedes them for the product acceptance decision.
- Refresh-failure LKG automated coverage is recorded in §10.41.
- At the time this section was written, overlap pixel-probe CI was pending. It subsequently passed at code/test HEAD 067ab198 (Debug/Release) and I7-RV-004 was closed; see §10.43.
- The historical review remains SELF_REVIEW; independent review finding I7-RV-006 is still OPEN / P1. No independent approval is inferred from this owner acceptance.

**I7 remains IN PROGRESS pending a genuinely independent technical review.** The exact final PR HEAD CI subsequently passed on 2026-12-03; see §10.44. PR #86 remains OPEN / DRAFT and unmerged.

## 10.43 WP-40-B1 I7 overlap-probe closure and Windows CI — 2026-12-03

The final test-only overlap-probe correction is at code/test HEAD 067ab198d270f66e3af4b0dcfdf79c5f2138cc7c. The River polyline now passes through the POI center as an interior vertex, samples both sides of the crossing, and uses a bounded neighborhood with channel tolerance for the far-side anti-aliased stroke; the POI center remains an exact-color assertion. No production renderer code changed.

Exact code/test HEAD Windows CI [workflow 47122116681](https://github.com/luqizheng/worldview/actions/runs/47122116681) passed both configurations:
- Debug: 1,632 passed, 0 failed (Desktop 200).
- Release: 1,628 passed, 0 failed (Desktop 196).

I7-RV-004 is CLOSED at code/test HEAD 067ab198. The earlier failing probe attempts at 80e7c2c and 0c0aee9 are superseded. Product-owner manual GUI acceptance is PASS per §10.42; refresh-failure LKG evidence is recorded in §10.41.

The remaining open P1 gate is I7-RV-006: a genuinely independent technical review of the exact final source tree. The historical review remains SELF_REVIEW and is not promoted to independent approval. **I7 remains IN PROGRESS; PR #86 remains OPEN / DRAFT and unmerged.**

## 10.44 WP-40-B1 I7 exact final documentation HEAD CI — 2026-12-03

The documentation-only finalization HEAD before this addendum, 1a2cdfb59a8e45c753588ae32029ec7d52290611, received exact-head Windows CI [workflow 47123400635](https://github.com/luqizheng/worldview/actions/runs/47123400635): Debug PASS and Release PASS. No implementation or test source changed after code/test HEAD 067ab198d270f66e3af4b0dcfdf79c5f2138cc7c, whose exact-head CI [workflow 47122116681](https://github.com/luqizheng/worldview/actions/runs/47122116681) also passed (Debug 1,632 / Release 1,628; zero failures).

This addendum itself is documentation-only and therefore creates a newer PR HEAD; its own CI must complete before describing the newest PR HEAD as CI-verified. The only remaining I7 P1 gate is I7-RV-006: a genuinely independent technical review of the exact final source tree. The historical review remains SELF_REVIEW. **I7 remains IN PROGRESS; PR #86 remains OPEN / DRAFT and unmerged.**


## 10.45 WP-40-B1 I7 independent technical review R2 — 2026-12-04

A second, genuinely separate review execution completed against exact PR #86 HEAD `b3bd243ffa8b709452f70d3e3e773d1db1702495` (Base `af622d1e1843d1bece66467d9de5d7e383a7a277`). The reviewer reports no participation in implementation, fixes, or the historical SELF_REVIEW; it independently inspected the source tree, tests, project rules, and exact-head CI.

Formal report: [WP-40-B1-I7-INDEPENDENT-REVIEW-R2.md](docs/map-engine/WP-40-B1-I7-INDEPENDENT-REVIEW-R2.md), committed separately on review branch `review/wp-40-b1-i7-independent-review` at `cccb93f2a0b700fb580f74eb38b75dbfbf6abe68`. The report is based on the exact PR source HEAD and is not part of the PR implementation branch.

R2 verdict: **APPROVED_WITH_FOLLOW_UP**.
- Mandatory review matrix A–H: PASS.
- Historical I7-RV-001 through I7-RV-006: rechecked; I7-RV-006 is CLOSED by this independent review.
- No P0/P1/P2 findings.
- New I7-RV-007: P3 documentation-only stale CI status in this roadmap section and the PR description.
- Exact reviewed HEAD CI: [workflow 47145754654](https://github.com/luqizheng/worldview/actions/runs/47145754654), Debug and Release both successful.
- Windows GUI acceptance remains separately classified as product-owner-confirmed manual PASS; it is not inferred from CI.

The historical statements in §10.44 accurately describe the state at the time they were written. This §10.45 addendum supersedes their then-open I7-RV-006 status. The P3 documentation discrepancy is being reconciled separately. The review conclusion applies to source HEAD `b3bd243`; any later source changes require appropriate review, and any new documentation-only PR HEAD must receive its own exact-head CI.

**I7 technical review gate: SATISFIED. I7 is APPROVED_WITH_FOLLOW_UP, with only I7-RV-007 (P3 documentation synchronization) outstanding. PR #86 remains OPEN / DRAFT and unmerged; merge authorization remains with the product owner.**


## 10.46 WP-40-B1 I7 integration and PRA-03 admission — 2026-12-04

PR #86 has been successfully integrated into `master` after explicit product-owner authorization.

- PR: https://github.com/luqizheng/worldview/pull/86
- Final PR HEAD: `e7d08eb19428bfe9da48d5db91963f15a1f32abe`.
- Merge method: Squash.
- Merge commit: `3c4720820657ab735fd5561efb6a68896178ec68`.
- GitHub confirms PR #86 is CLOSED / MERGED.
- Exact final PR HEAD Windows CI: [workflow 47267937040](https://github.com/luqizheng/worldview/actions/runs/47267937040), Windows Debug and Release both succeeded.
- Independent review R2: `APPROVED_WITH_FOLLOW_UP`; mandatory matrix A–H passed; no P0/P1/P2; only P3 documentation synchronization.
- Physical Windows GUI acceptance remains classified as product-owner-confirmed manual PASS, not as CI evidence.

**WP-40-B1 I1–I7 is COMPLETE and INTEGRATED. PRA-03 is admitted as the next serial work package.**

### PRA-03 admission constraints

The source baseline is merge commit `3c4720820657ab735fd5561efb6a68896178ec68`. The initial source audit confirms:

1. `ProjectionDefinition` currently exposes `NotConfigured` and a future `Configured` identity state; it is not an executable projection engine.
2. `ViewportTransform` is an existing pure camera transform between map/world units and Avalonia logical pixels. It implements round-trip, pan and pointer-anchored zoom; it is not a CRS/projection transform.
3. `SceneSnapshot` and its `SceneContentItem` descendants are immutable and already expose geometry/render bounds. Point, Line and Polygon content are the only currently integrated formal geometry families.
4. `MapSceneRenderer` currently traverses all formal content items and draws them in deterministic Polygon → Line → Point passes. No snapshot-scoped spatial index, viewport culling, geometry hit-test or snap proposal service was found in the inspected production tree.
5. The existing interaction contract is a recommended V1 baseline, not a frozen implementation mandate. It requires typed coordinate spaces, a two-stage broad/narrow query, logical-screen-pixel interaction tolerances, first-class curve semantics, deterministic ranking and proposal-only snapping.
6. The current authoritative spatial-reference model is Local Cartesian / XY / `world-unit`. Do not invent geographic CRS/EPSG semantics or claim general projection support while no such authoritative definitions exist.

### PRA-03 initial execution boundary

The admitted work package must begin with a source-backed audit and a reviewed implementation taskbook. Implementation should proceed in narrow sequential gates:

- **PRA-03A — Coordinate pipeline:** define distinct domain/map/viewport-logical/device coordinate types and an explicit projection adapter boundary. Implement only the transformation justified by current authoritative Local Cartesian semantics; preserve `ProjectionDefinition.NotConfigured` semantics where no authoritative projection exists. No guessed CRS or geodetic library.
- **PRA-03B — Spatial query and viewport culling:** build a disposable, immutable index derived from one `SceneSnapshot`; use conservative RenderBounds for broad-phase viewport/query filtering. Compare indexed results with a deterministic linear-scan oracle. Select an index structure only after representative fixture measurements; do not introduce an external GIS framework by default.
- **PRA-03C — Geometry hit testing and snap proposals:** implement narrow-phase Point/Line/Polygon hit tests and nearest candidates using logical-pixel tolerances and the captured viewport transform. Return stable, typed candidates/proposals; never mutate Domain geometry or create topology implicitly.
- All index/query outputs must be bound to the exact immutable snapshot/content identity and viewport generation used to compute them. Stale results must be rejected by the existing in-process lifecycle; do not add a generalized scheduler, worker pool, event bus or distributed coordination.
- Rendering culling must be correctness-preserving: indexed rendering must produce the same visible output as the uncullled reference path for the same snapshot, camera and viewport.
- Keep labels, text shaping, LOD, batching, raster/terrain, formal editing commands/UI, topology mutation, persistence/schema/migrations and macOS work out of PRA-03 unless a separately reviewed dependency requires a bounded contract change.

The detailed acceptance matrix, algorithm decision gates, test fixtures and file ownership are recorded in `docs/map-engine/PRA-03-IMPLEMENTATION-TASKBOOK-v0.2.md` (supersedes V0.1). Independent V0.1 review returned APPROVED_WITH_FOLLOW_UP with three P2 and five P3 findings; V0.2 records explicit dispositions for all eight. The independent report was authored on local branch `review/pra-03-taskbook-r1` at `30f4c670c874971f139b0e3075c61603462c4fec`, but could not be pushed due to remote HTTP 403; do not treat the report as repository-integrated evidence. No production implementation is authorized until V0.2 passes follow-up independent review and G0 is refreshed against current master.


## 10.47 PRA-03 taskbook V0.3 — R2 follow-up closure — 2026-12-04

The independent V0.2 follow-up review is available in the repository at [PRA-03-INDEPENDENT-TASKBOOK-REVIEW-R2.md](docs/map-engine/PRA-03-INDEPENDENT-TASKBOOK-REVIEW-R2.md), branch `review/pra-03-taskbook-r2`, exact reviewed taskbook HEAD `f255a4ab21a9f9216d5bf9da80f90d7b06abe0e1`, reviewer report commit `62d461f2aa2cab6012667ca52934d7f6c6409b51`. R2 independently verified R1 findings F1–F8 as closed and returned **APPROVED_WITH_FOLLOW_UP**, with no P0/P1/P2 and five non-blocking P3 follow-ups N1–N5.

V0.3 taskbook: `docs/map-engine/PRA-03-IMPLEMENTATION-TASKBOOK-v0.3.md`. It resolves N1, N2, N4 and N5 in the normative taskbook text, strengthens G0 to inspect the exact snapshot counter semantics, canonical Spatial Reference creation/validation rules, polygon comment/renderer divergence and actual camera capability, and requires the stale `ScenePolygonRings` source comment to be corrected in a separate documentation-only reviewed change before G3 implementation (N3). The R2 report's overview contains a minor count typo (“Four ... N1–N4”) while its detailed findings/verdict correctly enumerate N1–N5; this is recorded as an editorial erratum, without modifying reviewer-authored evidence or changing the verdict.

**V0.3 is the final taskbook candidate, not production implementation authorization.** After the V0.3 documentation PR is independently checked and integrated into master, perform a fresh G0 against then-current master, including the N3 documentation-only correction and all source evidence. G0 itself must be reviewed/accepted before G1 begins. Execute G1→G5 serially, Windows Debug/Release only before V1.0, single-machine/in-process, and no macOS, schema, persistence, or generalized concurrency expansion.

## 10.48 PRA-03 G0 review R1 dual-P2 closure — documentation specification convergence — 2026-12-04

The G0 source audit (`docs/map-engine/PRA-03-G0-SOURCE-AUDIT-2026-12-04.md`, PR #91 branch, baseline `012f0b75`) was independently reviewed; the report `docs/map-engine/PRA-03-G0-INDEPENDENT-SOURCE-REVIEW-R1.md` was merged by PR #92 (merge commit `4c3b10ff21f2327730bfbd60d75e96998694ecbc`). Verdict: **APPROVED_WITH_FOLLOW_UP** — the G0 audit is accepted, with two blocking P2 findings:

- **R1-P2-01** — `ValidateDefaultLocalCartesian` accepts self-consistent records that are not the canonical built-in default (executed counterexamples E1–E5); self-fingerprint integrity is not evidence of canonical identity; the helper has zero test coverage.
- **R1-P2-02** — the audit §3.4 recommended identity predicate is single-branch; geometry content forces a precision profile, profiles are installed only by Profile Adoption (which re-identifies the definition), so a literal canonical-fingerprint-equality predicate fail-closes identity mapping for every geometry-bearing map.

Task **PRA-03-G0-P2-CLOSURE-01** (documentation-only, branch `docs/pra-03-g0-p2-closure`) closes the design-specification gap for both findings:

1. Normative fix standard: `docs/map-engine/PRA-03-G0-P2-CLOSURE-01.md` (revised 2026-12-05, see 10.48.1–10.48.2) — strengthened Branch A canonical-default predicate (A1–A10), dual-branch admission predicate (Branch A bare canonical default / Branch B machine-authentic Profile Adoption descendant, B1–B9 plus B11–B17 and fail-closed B10 with a normative evaluation order), the explicit self-integrity vs canonical-identity distinction, the Branch B boundary statement (structural self-authentication, not derivation legitimacy), negative-test matrices NA-01…NA-08 / NB-01…NB-27 with positive controls and the IB-01/IB-02 integration controls, the cross-reference matrix, and per-finding independent verification conditions.
2. Audit report amended as the audit-author follow-up the review required: dated amendment blocks in §3.4, §6 (G0-P2-01 closure standard + new R1-P2-02 section) and §7; the independently reviewed text is preserved; the file enters master through the closure branch. (PR-status corrected 2026-12-05: PR #91 was CLOSED unmerged at 2026-12-04T13:05:50Z, before PR #94 was created at 13:11:20Z — see 10.48.1.)
3. Taskbook upgraded to `docs/map-engine/PRA-03-IMPLEMENTATION-TASKBOOK-v0.4.md` (supersedes V0.3 as a new file; V0.3 untouched): §2.1 now carries the binding dual-branch identity-mapping admission predicate; §5 G0 records G0 completion; §5 G1 adds the mandatory predicate sub-gate (strengthened validator + dual-branch predicate + NA/NB negative tests) that must pass CI and independent re-verification before any coordinate-type/adapter code; §6 adds the identity-predicate test rows; §7 adds over-claim and single-branch-regression risks.
4. Disposition record: `docs/map-engine/PRA-03-G0-INDEPENDENT-SOURCE-REVIEW-R1-DISPOSITION.md` — R1-P3-01 absorbed into A1/B1; R1-P3-02 covered by the §3.4 amendment; G0-P3-01/02/03 confirmed non-blocking with original timing.

Constraints honored: no production code, schema, migration or configuration change; no GIS framework; no generalized concurrency infrastructure; reviewer-authored evidence untouched (R1 report byte-identical to master; taskbook V0.1–V0.3 untouched); serial single-work-package execution.

**Gate status (unchanged by this closure): G0 = APPROVED_WITH_FOLLOW_UP; G1 = NO-GO.** The closure documents specify the standards; they do not close the findings. G1 identity mapping is unblocked only when an independent reviewer confirms R1-P2-01 and R1-P2-02 closed **separately**, on the implemented G1 predicate sub-gate with Windows Debug/Release CI evidence at the reviewed exact HEAD. This task is not a production implementation authorization; G1–G5 remain unstarted.

### 10.48.1 PRA-03 G0 P2 closure — R2 technical audit revision — 2026-12-05

The R2 technical audit of PR #94 at exact HEAD `56da3875` (audit note 2026-12-04T13:48:45Z) returned two P2 specification gaps and one P3 consistency finding; task **PRA-03-G0-P2-CLOSURE-02** (documentation-only, same branch/PR) revises the closure standard accordingly:

1. **R2-P2-01 (raw provenance bytes) — OPEN, spec revised.** Source re-verification proved the deeper write-side fact: the adoption digest is minted over the pre-canonicalization `BuildProvenance` text (`ProfileAdoptionValidator.cs:426-428`) while persistence stores the RFC 8785 canonicalized text (`SqliteCoreDomainDatabase.SpatialReferences.cs:201,316`) — the digest input is not persisted anywhere, so no read-path fix alone could make the digest verifiable. The fix standard (CLOSURE-01 §3.5) now redefines the generation rule to **canonicalize-then-hash** (digest input ≡ persisted bytes ≡ the text delivered by the authoritative read chain, via the fixed-point identity, proven per-record by the mandated IB-01/IB-02 integration tests); Branch B item 7 hashes as-received text only after the new persisted-canonicality/ASCII check (item 10); full data flow, fail-closed enumeration and rejected alternatives are specified. Pre-amendment records fail by design; no dual-rule compatibility (unreleased project, plan.md §2.3).
2. **R2-P2-02 (profile identity pair) — OPEN, spec revised.** Branch B adds the adoption-generated profile identity pair (`ProfileId == $"profile-{mapId:N}-v{DefinitionVersion}"`, `Profile.Version == DefinitionVersion`; `ProfileAdoptionValidator.cs:425-429,448-458`) and the generation-rule consistency group (NumericRepresentation/decimalPlaces, ToEven, T/Q/S ↔ provenance values), with negative tests NB-14…NB-18; the §3.3 boundary statement is retained verbatim (structural authenticity, not derivation legitimacy; a fully self-consistent fabrication remains undetectable at read side).
3. **R2-P3-01 (PR lifecycle) — corrected.** GitHub-verified facts: PR #91 CLOSED unmerged 2026-12-04T13:05:50Z (before PR #94 creation 13:11:20Z; its branch tip later moved to `bdc89f85` with three unintegrated documentation commits); **PR #93** (`pra-03-g0-p2-closure-01` @ `1398c459`, OPEN/Draft, created 13:04:59Z) is a competing, non-identical closure draft (own audit addendum variant, own V0.4 variant, plan.md §10.49 record; no CLOSURE-01 design standard; shares both R2-P2 gaps). Integration order (CLOSURE-01 §6.2a): exactly one closure version integrates — **PR #94 (this revision) is the normative continuation; PR #93 must not be merged** and is to be closed as superseded after this revision passes independent review and integrates. The stale "PR #91 remains OPEN/Draft" statements in the original §10.48 above are corrected by this subsection.
4. Documents synchronized: CLOSURE-01 (§0 revision record, §3.1–§3.5, §4–§7), audit report (provenance note + amendment record + §3.4/§6 amendment blocks), Taskbook V0.4 (header, §2.1 Branch B items 7/10–12 + evaluation order, §5 G1 sub-gate, §6 test matrix, R1/R2 disposition sections), disposition record (R2 disposition section + corrected header). Reviewer-authored evidence (R1 report; the R2 audit note on PR #94) remains untouched.

**Gate status (unchanged): G0 = APPROVED_WITH_FOLLOW_UP; R1-P2-01 = OPEN; R1-P2-02 = OPEN; G1 = NO-GO.** The revision specifies; it does not implement or close. G1 is unblocked only when a fresh independent review confirms both P2s — including the R2 corrections — closed on the implemented G1 predicate sub-gate with CI evidence at the reviewed exact HEAD.

### 10.48.2 PRA-03 G0 P2 closure — R3 technical audit revision — 2026-12-05

The R3 technical audit of PR #94 at exact HEAD `06f01de` (audit note 2026-12-04T17:00:21Z) accepted the R2 corrections (§10.48.1) as materially improving the specification and returned one further P2 gap; task **PRA-03-G0-P2-CLOSURE-02** (documentation-only, same branch/PR) revises the closure standard accordingly:

1. **R3-P2-01 (provenance structural generation contract) — OPEN, spec revised.** Branch B (CLOSURE-01 §3.2) is extended with **B14–B17**: exact structural member sets at every document level — missing/duplicate/unknown members rejected, the read-side mirror of the generation-side `RequireObject` checks (`ProfileAdoptionValidator.cs:624-654`, document shape per `BuildProvenance` `:477-514`); canonical D-form `source.extentRevisionId` (`RequireGuid`, `:678-687`); canonical exact-decimal `source.extent.{minX,minY,maxX,maxY}` and `gateM.m` text (`RequireDecimal` canonicality, `:689-712`); the fixed generation tokens `source.s.source == "user_input"`, `derivation.ruleId == "local-cartesian-l0/v1"` and the five `gateM` constants (constants `:132-139`, emitted `:499,501,509-513`). The normative evaluation order is extended (B14–B17 evaluate between B9 and B13). The claim is exact **generated-shape** recognition; §3.3's boundary (generated-shape consistency and structural self-authentication, not derivation legitimacy; a fully self-consistent fabrication reproducing every generated-shape invariant remains undetectable at read side) is retained verbatim. Negative tests **NB-19…NB-27** are mandatory; the genuine one-hop/two-hop adoption positive controls are retained (IB-01 acceptance now covers the full B1–B17 order).
2. Citation corrections (same pass, recorded in CLOSURE-01 §0.1/§6): the R2-era line references `SqliteCoreDomainDatabase.SpatialReferences.cs:197` (adoption `Create` call) corrected to **:201**, read-path `Validate` `:284`→**:283**, `FindCoordinateFrameMismatch` `:179-201`→**:179-195**, `BuildProvenance` mapId citation `:466-470`→**:481,492**; ranges normalized (`BuildProvenance` `:477-514`, adoption transaction `:108-222`).
3. Documents synchronized: CLOSURE-01 (header/R3 basis, §0.1 R3 revision record, §3.2 B14–B17 + evaluation order, §3.3 boundary, §3.4 NB-19…NB-27 + IB-01, §3.5.2, §4 matrix, §5 test matrix + G1 sub-gate, §6, §7 verification conditions incl. the new R3-P2-01 condition), audit report (amendment record R3 paragraph; §6 R1-P2-02 block dated R3 extension), Taskbook V0.4 (header/R3 basis bullet, §2.1 Branch B items 13–16 + evaluation order, §5 G1 sub-gate, §6 test matrix, §7 risk, R1-P2-02 disposition correction, new R3 disposition section, gate), disposition record (header, R1-P2-02 supersession pointer, new R3 disposition section, gate). Reviewer-authored evidence (the R1 report; the R2/R3 audit notes on PR #94) remains untouched.

**Gate status (unchanged): G0 = APPROVED_WITH_FOLLOW_UP; R1-P2-01 = OPEN; R1-P2-02 = OPEN; R2-P2-01/R2-P2-02/R3-P2-01 SPECIFIED at spec level, OPEN pending implementation; G1 = NO-GO.** The revision specifies; it does not implement or close. G1 is unblocked only when a fresh independent review confirms the P2 findings — including the R2 and R3 corrections — closed on the implemented G1 predicate sub-gate with CI evidence at the reviewed exact HEAD.

## 10.50 PRA-03 G0 P2 closure — R4 independent review and integration status — 2026-12-05

PR #94 was integrated after explicit product-owner authorization:
- PR: https://github.com/luqizheng/worldview/pull/94
- Reviewed source HEAD: `9034031ed3b18da1d3008b00e7ac3be0e4ae980e`.
- Exact-head Windows Debug/Release CI: workflow `47394474578`, completed successfully.
- Merge method: Squash.
- Merge commit: `2e044024d4a73e773c3bba1d538775ba9a53071d`.
- The merge is documentation/specification-only. It does not implement or close any P2 finding and does not authorize G1 production implementation.

Independent review R4:
- Review ID: `PRA-03-G0-R4`; report commit `14b7c5d378bdcd693fef41dfb4f9f7809bc45223`, branch `review/pra-03-g0-r4-independent-review`, Draft PR #95 (report integration remains pending).
- Exact reviewed PR #94 HEAD and fresh-clone independence were verified. The reviewer re-derived source claims and logically re-derived E1–E8 counterexamples; no experiments/build/tests were rerun because the reviewed PR was docs-only. This limitation is explicitly disclosed in the report.
- Verdict: **APPROVED_WITH_FOLLOW_UP**; 0 new P0/P1/P2, four P3 findings and three INFO notes. The five prior P2 fix standards (R1-P2-01, R1-P2-02, R2-P2-01, R2-P2-02, R3-P2-01) pass specification-level re-verification only. They remain OPEN pending implementation and independent re-verification.
- G0 remains **APPROVED_WITH_FOLLOW_UP**. G1 Identity Mapping remains **NO-GO**.

R4 follow-ups and required disposition:
1. **R4-P3-01:** correct CLOSURE-01 §3.5.2 stale `:284` citation to `:283`.
2. **R4-P3-02 — mandatory before NB-13/NB-17 test authoring:** the normative evaluation order currently evaluates B11/B12 before B8, although B11/B12 require a successfully parsed provenance document and B8 performs parse + schema validation. This makes the specified "first failing check" attribution for NB-13/NB-17 unsatisfiable. The next reviewed specification/taskbook revision MUST place B8 before B11/B12 in both CLOSURE-01 §3.2 and Taskbook V0.4 §2.1, then reconcile the NB-13/NB-17 expected-check attribution with the resulting exact order. Do not author these tests until this correction is merged. This is a test-attribution/specification defect, not an admission-correctness defect.
3. **R4-P3-04a:** correct this historical plan entry's `:197` Create-call citation to `:201`.
4. **R4-P3-04b:** correct CLOSURE-01 §6's PR #93 audit-addendum count from `+31` to the verified `+49/-0` (or remove the count).
5. **R4-INFO-01…03:** retain as non-blocking historical/context notes; no semantic change required.

Competing PR disposition:
- PR #93 was closed unmerged as **superseded** after PR #94 integrated, with a closing comment recording the normative integration order in CLOSURE-01 §6.2a.
- PR #93 is not an approved source and must not be merged.
- PR #95 contains the R4 reviewer report and remains a separate Draft PR pending report integration; its existence does not change the gate.

**Next authorized work is documentation/taskbook preparation only:** prepare a reviewed follow-up revision that resolves R4-P3-02 before any NB-13/NB-17 test authoring, and correct R4-P3-01/R4-P3-04a/R4-P3-04b at the same bounded documentation touch. Then prepare the G1 Predicate Sub-gate execution taskbook/checklist covering A1–A10, B1–B17, NA-01…08, NB-01…27, IB-01/02, Windows Debug/Release exact-head CI and independent finding-by-finding closure review. No production implementation, schema/persistence change, macOS expansion or generalized concurrency work is authorized by this section. G1 remains **NO-GO** until the specified predicate sub-gate is implemented, tested, CI-verified and independently reviewed.


## 10.51 PRA-03 G1 Predicate Sub-gate taskbook V0.5 — R4 follow-up specification correction — 2026-12-05

A documentation-only follow-up is proposed in PR #96:
- PR: https://github.com/luqizheng/worldview/pull/96
- Branch: `docs/pra-03-r4-p3-g1-predicate-subgate`
- Taskbook: `docs/map-engine/PRA-03-IMPLEMENTATION-TASKBOOK-v0.5.md` (supersedes V0.4 after independent review and integration).
- Normative standard: `docs/map-engine/PRA-03-G0-P2-CLOSURE-01.md`, with the R4-P3-02 evaluation-order correction.
- This branch also corrects the historical R2 Create-call citation in §10.48.1 from `:197` to `:201` (R4-P3-04a).

R4-P3-02 correction proposed:
- B8 (provenance parse + schema) now precedes B9/B11/B12/B14–B17, all of which depend on parsed provenance.
- NB-13 (unparseable provenance) and NB-17 (null/empty/whitespace provenance) both attribute the first failing check to B8.
- B13 persisted-canonicality/ASCII remains before B7 digest computation.
- The order and attribution must remain identical across CLOSURE-01 §3.2 and Taskbook V0.5 §2.1. Do not author NB-13/NB-17 tests against V0.4's superseded order.

Taskbook V0.5 consolidates the serial predicate sub-gate: canonical-default validator + NA-01…08; canonicalize-then-hash generation change; dual-branch predicate B1–B17 + NB-01…27; genuine SQLite one-hop/two-hop IB-01/02 controls; Windows Debug/Release and exact-head CI; fresh independent review closing each of the five P2 findings separately.

**Current gate:** PR #96 is Draft / awaiting independent review. Its specification corrections are proposed, not yet integrated. G0 remains `APPROVED_WITH_FOLLOW_UP`; all five P2 findings remain OPEN; **G1 remains NO-GO**. No production implementation is authorized until V0.5 is independently accepted and integrated, and no implementation may begin until the product owner authorizes the G1 predicate sub-gate.


## 10.52 PRA-03 V0.5 predicate-order follow-up — NB-01 / NB-20 attribution — 2026-12-05

A bounded documentation correction was identified on PR #96 after review of exact HEAD `39e7b08ac4542b35a4fd56b1f1f814730b8aac7c`; the corrections are now present at the later PR HEAD recorded in §10.53:

- **V5-P3-01 / NB-01:** a one-hex-character digest substitution still satisfies B6's ID syntax (16 lowercase hex characters). B6 therefore passes; B7 is the first and only failing check. The matrix now attributes NB-01 to B7 only.
- **V5-P3-02 / NB-20:** B14 exact member-set validation must run immediately after B8 parse/schema and before B9/B11/B12/B15–B17 field-level reads. This guarantees missing, duplicate and unknown member fixtures are rejected by B14 before a dependent field-level check can dereference a missing member. The normative order is now B1 → B2 → B3 → B4 → B5 → B6 → B8 → B14 → B9 → B11 → B12 → B15 → B16 → B17 → B13 → B7 → B10. NB-19/NB-20/NB-21 attribute their first failure to B14; NB-13/NB-17 remain B8; NB-01 is B7.
- The same final order and first-failing-check attribution are synchronized between CLOSURE-01 §3.2/§3.4 and Taskbook V0.5 §2.1/G1. This is a specification/test-attribution correction only; it does not change product architecture or admission semantics.

**Gate unchanged:** PR #96 remains Draft pending exact-head CI and review. G0 remains `APPROVED_WITH_FOLLOW_UP`; all five P2 findings remain OPEN; G1 remains **NO-GO**. No production implementation is authorized by this correction.


## 10.53 PRA-03 V0.5 final-order consistency review — 2026-12-05

A bounded source-level consistency review was performed against PR #96 exact HEAD `1d81d19e05f88a3d5a7740ac01e4a67e586744a4` using GitHub-fetched file contents and the full PR patch. A fresh local clone could not be obtained in this execution environment because DNS resolution for `github.com` failed; therefore this is not represented as a fresh-clone independent review, and no local tests were run in this review.

Findings and disposition:
- **V5-P3-03 — stale normative-order prose:** CLOSURE-01 §0.2 and Taskbook V0.5's R4 disposition paragraph still described the intermediate B8 → B9/B11/B12 → B14 sequence, while §3.2/§2.1 and §10.52 already specified B8 → B14 → B9/B11/B12. Corrected both paragraphs to identify the earlier sequence as intermediate and state the final order explicitly.
- Rechecked the final normative sequence: B8 parse/schema → B14 exact member sets → B9/B11/B12/B15/B16/B17 field checks → B13 persisted canonicality/ASCII → B7 digest → B10 fail-closed catch-all.
- Rechecked first-failure attribution: NB-01 → B7 (B6 shape passes); NB-13/NB-17 → B8; NB-19/NB-20/NB-21 → B14.
- PR #96 exact HEAD `1d81d19e05f88a3d5a7740ac01e4a67e586744a4` has Windows Debug and Release CI green (workflow run `47467077426`). The subsequent documentation correction commits require a new exact-head CI run before any readiness decision.

**Gate unchanged:** PR #96 remains Draft; all five P2 findings remain OPEN; G1 remains NO-GO. No production implementation or merge is authorized by this review.

## 10.54 PRA-03 V0.5 latest exact-head CI confirmation — 2026-12-05

This entry supersedes the pending-CI status recorded in §10.53 for the then-current PR #96 revision:
- PR: https://github.com/luqizheng/worldview/pull/96 (still Open / Draft; not merged).
- Exact documentation HEAD at CI completion: a91757ea6fc82914a6fc8cac828b1c74d008b405.
- Exact-head GitHub Actions workflow run: 47475168939, completed with conclusion success; both windows-latest / Debug and windows-latest / Release completed Restore, Build and Test successfully.
- The run is associated with the exact commit via the pull_request event for that head SHA. This is CI verification, not a fresh-clone independent review.
- The final normative Branch B order remains B1 → B2 → B3 → B4 → B5 → B6 → B8 → B14 → B9 → B11 → B12 → B15 → B16 → B17 → B13 → B7 → B10. First-failure attribution remains NB-01 → B7; NB-13/NB-17 → B8; NB-19/NB-20/NB-21 → B14.

**Current gate:** G0 = APPROVED_WITH_FOLLOW_UP; all five P2 findings remain OPEN; G1 remains NO-GO. PR #96 remains Draft pending a genuine independent fresh-clone review of this specification revision. No production implementation, readiness conversion, or merge is authorized by this entry. Any subsequent commit must receive its own exact-head Debug/Release CI.

## 10.55 PRA-03 V0.5 integration and independent-review follow-up — 2026-12-05

- PR #97 (independent fresh-clone review report) was Squash-merged first: reviewed report HEAD `2031b21fa3efc3c08909d3a673b795a0bc61a924` → merge commit `13670103c75ed570c040f0f7899bc16d0608c8ad`. Verdict: **APPROVED_WITH_FOLLOW_UP**; no new P0/P1/P2; F-1/F-2/F-3 are P3 and INFO-1…INFO-6 are recorded in the report. The review covered PR #96 at exact HEAD `30d585679988c51a029e8434f170fca54b326338`; it was a fresh-clone source review and did not run build/tests because the reviewed change was documentation-only.
- PR #96 (V0.5 specification/taskbook) was then marked Ready and Squash-merged: exact reviewed HEAD `30d585679988c51a029e8434f170fca54b326338` → merge commit `82e4fdab672b387eaf874167ef38947a150e3d7a`. Exact-head Windows Debug/Release CI run `47476819134` completed successfully on that HEAD. The reviewer's exact-head CI re-verification and original workflow result agree.
- PR #97's F-1/F-2/F-3 follow-ups are isolated in branch `docs/pra-03-v0.5-token-type-followup`: explicit JSON token-kind and lexical pins; NB-28 token-type fixtures; operative V0.4 pointers marked superseded by V0.5; PR #93 lifecycle corrected to CLOSED/unmerged/superseded; INFO-1/2/3/5 editorial clarifications. Documentation-only; no production source, tests, schema, migration or configuration changes.

**Gate unchanged:** G0 = `APPROVED_WITH_FOLLOW_UP`; R1-P2-01, R1-P2-02, R2-P2-01, R2-P2-02 and R3-P2-01 all remain OPEN; **G1 = NO-GO**. This follow-up authorizes no production implementation. NB test authoring must wait until this follow-up is independently reviewed and integrated.

## 10.56 PRA-03 V0.5 token-follow-up independent review and P3 closure — 2026-12-05

Independent fresh-clone review of PR #98:
- Report: `docs/map-engine/PRA-03-V0.5-TOKEN-FOLLOWUP-INDEPENDENT-REVIEW.md`; reviewer-authored, carried on branch `review/pra-03-v0.5-token-followup-independent-review` @ `e51949d91b9628263f693ba158c6e3d357faa5b5`, Draft PR #99. The report reviews PR #98 at exact HEAD `fb9fb6115fd70fec9c80f8f706ce17e5f930fdf1` (then the live PR head) and is preserved unmodified; it is not a review of any later HEAD.
- Verdict: **APPROVED_WITH_FOLLOW_UP**; no new P0/P1/P2; two P3 findings (P3-01, P3-02) plus INFO-1…INFO-5. F-1/F-2/F-3 from the PR #97 review were confirmed genuinely closed. Exact-head Windows Debug/Release CI run `47532887229` (headSha = `fb9fb611…`) completed successfully; the reviewer executed one read-only probe program against `WorldView.Domain` showing the authoritative read boundary (`SpatialReferenceRules.Validate`) normalizes provenance before delivery.
- **P3-01:** the F-1 rewrite of B12 dropped the profile-side value clauses — profile `RoundingMode == ToEven` and the three `ExactDecimalText.Format` bindings of the profile's T/Q/S to `derivation.t` / `derivation.maximumAbsoluteQuantizationError` / `source.s.value` no longer appeared in any operative check, contradicting NB-16 and the Taskbook's dangling reference to deleted comparisons.
- **P3-02:** B13's fail-closed claim ("any storage-form tampering … fails closed") and the NB-02/NB-28 lexical fixture sketches did not match the authoritative read boundary: JCS-equivalent storage-form differences in a persisted row are normalized before delivery and admitted; only content-changing tampering without a fingerprint update is rejected at the read boundary.

Product-owner decision on P3-02: **option A** — keep the authoritative read chain's normalization behavior unchanged; the read boundary is not required to expose raw SQLite TEXT bytes; no production code change. B13(a)/(b) and B12's lexical clause are predicate-boundary invariants, not storage-byte forensics.

Documentation-only closure revision on PR #98's branch `docs/pra-03-v0.5-token-type-followup` (appended commits; existing history not rewritten):
- Files changed: `docs/map-engine/PRA-03-G0-P2-CLOSURE-01.md`, `docs/map-engine/PRA-03-IMPLEMENTATION-TASKBOOK-v0.5.md`, `plan.md` (this entry). No production code, tests, schema, migration or configuration change; the reviewer-authored PR #99 report is not modified.
- **P3-01 disposition:** CLOSURE-01 §3.2 B12 restores all seven explicit profile↔provenance clauses (NumericRepresentation pair; `PrecisionProfile.RoundingMode == MidpointRounding.ToEven`; `derivation.roundingMode == "ToEven"`; the three `ExactDecimalText.Format` bindings of profile T/Q/S), retaining the F-1 token-kind, decimalPlaces canonical lexical form, Int32-range and no-coercion requirements. NB-16 is expanded to one sub-fixture per clause with first failing check B12. Taskbook V0.5 item 12 is rewritten self-contained with identical semantics; the dangling reference to deleted comparisons is removed.
- **P3-02 disposition:** CLOSURE-01 §3.5.1 states the read-boundary delivery semantics in three bands — genuine rows delivered byte-identically (fixed-point identity, IB-01/IB-02 per record); JCS-equivalent storage-form differences normalized and admitted (MUST NOT be claimed to fail closed); content-changing tampering rejected at the read boundary. B13 is retitled "predicate-input canonicality and encoding integrity" and B7 "digest binding over as-delivered provenance text"; both retain their positions (B13 before B7). NB-02 and NB-28's `28.0`/`2.8e1` sub-fixtures are pinned as predicate-level constructed-record fixtures; the JSON String `"28"` vs Number `28` token-kind distinction is retained at the predicate boundary. An evidence-boundary paragraph records that the review probe called `SpatialReferenceRules.Validate` directly without real SQLite and must not be described as a SQLite integration test; IB-01/IB-02's real-SQLite integration requirements are retained unchanged. Taskbook items 7/10/12, §5 G1, §6 evaluation-surface note and the risks section are synchronized; §3.5.2 and §7 verification conditions are updated in the same sense. The normative Branch B evaluation order is unchanged.
- Revision record: CLOSURE-01 §0.4; Taskbook V0.5 "Token-follow-up P3 closure" disposition section.

P3 revision and independent-review status: the P3-01/P3-02 corrections are committed and CI-verified on PR #98, which remains **Draft / not merged**. A new independent fresh-clone review targeting the final fixed HEAD has been requested and must confirm both P3 findings are genuinely closed; no closure is self-declared. Until that review, NB test authoring remains blocked.

**Gate unchanged:** G0 = `APPROVED_WITH_FOLLOW_UP`; R1-P2-01, R1-P2-02, R2-P2-01, R2-P2-02 and R3-P2-01 all remain **OPEN**; **G1 = NO-GO**. This entry and the revision it records authorize no production implementation, no predicate implementation, and no merge of PR #98 or PR #99.

## 10.57 PRA-03 V0.5 integration complete; G1 predicate sub-gate authorized — 2026-12-06

### Integration and evidence

- PR #95 (reviewer-authored PRA-03-G0-R4 report) was marked Ready and Squash-merged: report HEAD `14b7c5d378bdcd693fef41dfb4f9f7809bc45223` → merge commit `5ad823d8d336317fdbd924747659b7c63f49bf49`. Exact-head docs CI run `47439253852` succeeded. The report remains historical evidence for PR #94's reviewed specification; its R4-P3-02 test-order issue was subsequently corrected in V0.5 and independently reviewed.
- PR #100 (independent fresh-clone report for PR #98) was Squash-merged first: report HEAD `ef819cc04128a815a59be88d2a67002be73f86e1` → merge commit `bd0200222efe70350f464cf315eaa8537def32ab`. Exact-head docs CI run `47552176009` succeeded. Verdict **APPROVED**; P3-01/P3-02 both PASS; no new findings.
- PR #98 (V0.5 token-follow-up P3 closure) was then Squash-merged: exact independently reviewed HEAD `7b307b16c00cbcb0a5ebedcdce68aaf62fc40443` → merge commit `53649a44856ccf35302459901cfb1d357b44f873`. Exact-head Windows Debug/Release CI run `47549389732` succeeded. GitHub reported the PR clean/mergeable before merge.
- PR #99, which reviews only the superseded PR #98 HEAD `fb9fb611…`, was closed unmerged as superseded; its historical report remains available on the PR. It was not used as the final verdict.
- PR #100's report is now the authoritative independent fresh-clone verdict for PR #98's final HEAD. The report confirms P3-01/P3-02 PASS and confirms the exact reviewed SHA, base, clean clone and exact-head CI.
- The R4 report PR #95 is integrated. The R4-P3-02 ordering correction is incorporated into V0.5: B8 → B14 → field-level checks; NB-13/NB-17 → B8; NB-19/NB-20/NB-21 → B14; NB-01 → B7.

### Product-owner authorization

The product owner has explicitly authorized commencement of the **PRA-03 G1 Predicate Sub-gate** under the integrated V0.5 Taskbook and CLOSURE-01. This authorization covers the sub-gate's baseline refresh, required NA/NB/IB test authoring, Branch A/Branch B predicate and generation-rule implementation, focused/full test execution, and exact-head Windows Debug/Release CI.

Execution MUST follow Taskbook V0.5 §5 G1 predicate sub-gate and §6, with no reordering:
1. Re-fetch current master and record the exact baseline; re-verify the integrated V0.5 taskbook, CLOSURE-01, final B1–B17 order and source facts.
2. Strengthen Branch A's canonical-default validator and explicit Project/Map binding; implement NA-01…NA-08 and genuine positive controls.
3. Change the single Profile Adoption digest minting rule to canonicalize-then-hash; update genuine adoption fixtures and prove digest input equals persisted canonical bytes.
4. Implement the dual-branch Branch A/Branch B predicate, preserve `ProjectionDefinition.NotConfigured`, enforce B1–B17 in the exact normative order, and fail closed at B10.
5. Implement NB-01…NB-28 with per-fixture first-failing-check assertions, plus IB-01/IB-02 through genuine one-hop/two-hop Profile Adoption using real SQLite persistence and the authoritative read chain. Predicate-level constructed-record fixtures MUST NOT be described as SQLite integration tests.
6. Run focused tests, then full Windows Debug and Release suites; record commands, counts, exact HEAD and exact-head CI.
7. Obtain a new independent fresh-clone review of the exact implementation/test HEAD. The reviewer must verify R1-P2-01, R1-P2-02, R2-P2-01, R2-P2-02 and R3-P2-01 separately.

**Authorization boundary:** this is authorization to START the G1 predicate sub-gate, not a declaration that any P2 finding is closed or that G1 has passed. All five P2 findings remain OPEN; G0 remains `APPROVED_WITH_FOLLOW_UP`; G1 remains **NO-GO** until implementation, all required tests, exact-head CI and independent per-finding re-verification succeed. The identity adapter MUST NOT consume the predicate before that gate passes. G2–G5 remain out of scope until the preceding gates pass. No schema/persistence redesign, macOS expansion, generalized concurrency work, or unrelated map-engine work is authorized by this record.


## 10.58 PRA-03 G1 dual-branch predicate implementation in progress — 2026-12-06

### Implementation branch and scope

- Integrated baseline: `02574fd5bf176fc25eb8ac5b1b09917726decf91` (PR #101 merge).
- Implementation branch: `feat/pra-03-g1-predicate-subgate`.
- Implementation PR: #102 — [dual-branch identity admission predicate](https://github.com/luqizheng/worldview/pull/102).
- Current implementation HEAD at this ledger update: `30b4aa820ef382debfcf6aece99399bd78b3aea0`.
- Scope follows §10.57 authorization and Taskbook V0.5 §5 G1 predicate sub-gate only.

### Implemented in the current PR

- Branch A A1–A10: explicit Project context; fingerprint/self-integrity; canonical frame; map-scoped ID; version 1; profile absence; canonical capabilities/provenance; timestamp-independent canonical factory fingerprint; and A10 against the authoritative Map binding.
- The authoritative scene-source read resolves the definition through the Map's stored binding and applies the dual-branch Domain predicate before constructing the scene source snapshot.
- Profile Adoption now canonicalizes provenance with the same RFC 8785 `FieldManifestCanonicalizer` used by persistence and hashes that exact canonical text.
- Branch B predicate implements B1–B17 in the normative order, including B8 before B14, B14 before field-level checks, B13 before B7, and fail-closed rejection.
- Tests cover NA-01…NA-08, NB-01…NB-28 first-failure attribution, genuine one-hop/two-hop Branch B controls, and real SQLite adoption/read-chain controls proving persisted provenance byte identity and digest equality.

### Verification and gate status

- Exact-head Windows Debug/Release CI for HEAD `30b4aa820ef382debfcf6aece99399bd78b3aea0` is running: workflow run `47558165722`.
- Build and test conclusions have not yet been accepted as final evidence at this ledger update.
- PR #102 remains Draft and unmerged.
- No independent fresh-clone review of this implementation HEAD has been completed.
- **No P2 finding is declared closed.** R1-P2-01, R1-P2-02, R2-P2-01, R2-P2-02 and R3-P2-01 remain OPEN; G0 remains `APPROVED_WITH_FOLLOW_UP`; G1 remains **NO-GO**. The identity adapter remains blocked until exact-head CI and independent per-finding review succeed.


## 10.59 PRA-03 G1 predicate first exact-head CI pass — 2026-12-06

The implementation/test HEAD `30b4aa820ef382debfcf6aece99399bd78b3aea0` passed the required Windows CI:

| Configuration | Build | Tests | Result |
|---|---:|---:|---|
| Windows Debug | PASS | 1,743 passed, 0 failed, 0 skipped | PASS |
| Windows Release | PASS | 1,739 passed, 0 failed, 0 skipped | PASS |

Exact workflow run: [47558165722](https://github.com/luqizheng/worldview/actions/runs/47558165722). Workflow commands from `.github/workflows/dotnet-ci.yml`:
- `dotnet restore WorldView.sln`
- `dotnet build WorldView.sln --configuration Debug --no-restore`
- `dotnet test WorldView.sln --configuration Debug --no-build --no-restore -- --show-slowest-tests 20`
- Corresponding Release build/test commands with `--configuration Release`.

The two configurations were run on the same exact source HEAD. A subsequent documentation-only update added this ledger entry and the taskbook progress note; current PR #102 HEAD is `6e072ab3280e0ce34acddf8c1690406eea167239`, with exact-head workflow run `47558460042` pending. Therefore the earlier code HEAD has passed full CI, but the current PR HEAD is not yet claimed CI-green.

**Gate remains open:** PR #102 remains Draft/unmerged; no independent fresh-clone implementation review has been completed; all five P2 findings remain OPEN; G1 remains **NO-GO** and the identity adapter remains blocked.


## 10.60 PRA-03 G1 dual-branch predicate exact-head CI verified — 2026-12-06

### Final implementation/test HEAD and CI

- PR #102 implementation HEAD: `e9c6262a87fabf9d274739bac365fb9cd5b27474`.
- Exact-head workflow: [47559359777](https://github.com/luqizheng/worldview/actions/runs/47559359777) — completed **success**.
- Windows Debug: Build PASS; **1,751 passed, 0 failed, 0 skipped**.
- Windows Release: Build PASS; **1,747 passed, 0 failed, 0 skipped**.
- Commands are those in `.github/workflows/dotnet-ci.yml`: restore `WorldView.sln`; build with `--configuration Debug|Release --no-restore`; test with `--configuration Debug|Release --no-build --no-restore -- --show-slowest-tests 20`.
- The final source HEAD also removes the old helper overload that inferred ProjectId from the definition. Every remaining caller must supply explicit ProjectId + MapId or an authoritative MapRecord; the fake Map writer was updated accordingly.

### Current gate

PR #102 is marked Ready for review and remains unmerged. The five P2 findings remain OPEN until a new independent fresh-clone review of this exact implementation/test HEAD verifies each finding separately. G0 remains `APPROVED_WITH_FOLLOW_UP`; G1 remains **NO-GO**; the identity adapter remains blocked. No P2 closure is inferred from CI success.


## 10.60.1 PRA-03 G1 implementation independent review task prepared — 2026-12-06

A dedicated independent-review task has been prepared at:
`docs/map-engine/PRA-03-G1-IMPLEMENTATION-INDEPENDENT-REVIEW-TASK.md`.

Fixed review target:
- PR #102: https://github.com/luqizheng/worldview/pull/102
- Exact implementation/test HEAD: `e747837b9878e8c445656a2219a497a1d299ae31`
- Base master: `02574fd5bf176fc25eb8ac5b1b09917726decf91`
- Exact-head Windows Debug/Release workflow: `47560220620`, success; Debug 1,751 passed / Release 1,747 passed.

The task requires a genuinely independent reviewer, a new clean clone, fixed-SHA checkout, read-first `plan.md`, complete CLOSURE-01/V0.5 re-derivation, source/call-graph review, focused and full Debug/Release test execution, exact-head CI re-query, and separate PASS/FAIL/BLOCKED decisions for R1-P2-01, R1-P2-02, R2-P2-01, R2-P2-02 and R3-P2-01. It explicitly prohibits self-review, PR #102 merge, P2 closure by CI inference, and identity-adapter consumption before the gate decision.

This is a review-task preparation only. No independent review has been executed or commissioned by this commit; no finding is closed. PR #102 remains open/unmerged; all five P2 findings remain OPEN; G1 remains **NO-GO**.


## 10.61 PRA-03 G1 review-repair FIX1 (review F-1/F-4/F-5) — pushed, READY FOR INDEPENDENT REVIEW — 2026-12-06

### Review basis and repair HEAD

- The independent fresh-clone review of PR #102 at fixed HEAD `e747837b9878e8c445656a2219a497a1d299ae31` (report `docs/map-engine/PRA-03-G1-IMPLEMENTATION-INDEPENDENT-REVIEW.md`, Draft PR #105) returned **CHANGES_REQUIRED**: R1-P2-02 **FAIL** (B10 fail-closed catch-all absent; no direct branch-exclusivity assertion) and R3-P2-01 **FAIL** (B16 not total — empty/whitespace decimal Strings escape as `ArgumentException`); R1-P2-01/R2-P2-01/R2-P2-02 **PASS** at that SHA. Both FAILs trace to the single defect F-1; F-4 (IB-01 byte-identity assertion strength) and F-5 (dead code, duplicate summary, NB-28 null/object substitutions) are informational.
- Repair commit: `e9bd07c347526476b9ee8b9c476a5c1348dae52d` on `feat/pra-03-g1-predicate-subgate` (PR #102). Base unchanged: `02574fd5bf176fc25eb8ac5b1b09917726decf91`.

### Code changes in the repair commit

- **B16 total (R3-P2-01/F-1):** `IsCanonicalDecimalString` now catches the full `ExactDecimalText.Parse` exception contract — `FormatException` plus `ArgumentException` (empty or all-whitespace String tokens; `ArgumentNullException` is unreachable because a JSON String token never yields null). Empty, whitespace, illegal and non-canonical decimal text all return a deterministic `Reject("B16", …)`. B16 semantics, token-kind constraints and canonicalization rules are unchanged.
- **B10 implemented (R1-P2-02/F-1):** the normative final fail-closed catch-all is a top-level `try/catch` around the whole dual-branch evaluation; any unexpected exception becomes a deterministic `Reject("B10", …)` whose detail carries only the exception type's full name (no message, random value, timestamp or unstable `ToString()`). The filter excludes `OutOfMemoryException`, `StackOverflowException` and `AccessViolationException`. Specific rejections are returns (not throws), so B1–B17 first-failure attribution and the normative evaluation order are unchanged, and B16-identifiable inputs still reject at B16 before any B10 generalization.
- **Test seam:** a minimal internal `Evaluate` overload accepts an optional `branchBFault` action (invoked after Branch A declines, inside the B10-protected region). No public API, no production-configurable fault switch; production callers are unchanged.
- **Branch exclusivity (direct):** a Branch A record admitted by A is handed directly to `EvaluateBranchB` and rejected at B2; a Branch B record admitted by B throws `CoreDomainConflictException` from `ValidateDefaultLocalCartesian`. `EvaluateBranchB` is `internal` for this direct assertion; `Evaluate` remains the only production entry point.
- **IB-01 strengthened (F-4):** the real-SQLite integration test now directly asserts the authoritative service read (`SpatialReferenceService.FindDefinition`, post-`Validate`) is byte-identical to the raw persisted `provenance_json` TEXT column.
- **F-5 cleanups:** `FindCheck` dead code removed; the duplicate `<summary>` on `ValidateDefaultLocalCartesian(definition, map)` merged; NB-28 gains null/object substitutions for String members (schema→B8, `gateM.m`→B16, `ruleId`→B17) completing the Boolean/null/object/array substitution matrix.
- New B16 regression fixtures cover empty (`""`), whitespace (`" "`, `"\\t"`), illegal (`"abc"`) and exponent (`"1e2"`) decimal Strings on `gateM.m` and `source.extent.maxX`, all attributed to B16.

### Verification evidence

- Focused tests (direct `dotnet exec`): predicate/rules/validator classes **198 passed, 0 failed** (was 182; +16 new cases); `ProfileAdoptionPersistenceTests` **16 passed, 0 failed**.
- Full suite, Windows Debug: Domain 784 + Infrastructure 422 + Application 200 + Presentation 161 + Desktop 200 = **1,767 passed, 0 failed, 0 skipped**.
- Full suite, Windows Release: Domain 784 + Infrastructure 422 + Application 200 + Presentation 161 + Desktop 196 = **1,763 passed, 0 failed, 0 skipped** (the 4 Debug-only fault-injection tests are excluded by design).
- Exact-head CI for `e9bd07c347526476b9ee8b9c476a5c1348dae52d`: workflow run [47602787056](https://github.com/luqizheng/worldview/actions/runs/47602787056), dispatched via `workflow_dispatch --ref feat/pra-03-g1-predicate-subgate` because the `pull_request` synchronize event did not fire for this push (recorded honestly; no result is claimed from the prior runs at earlier SHAs).

### Gate status — READY FOR INDEPENDENT REVIEW, nothing closed

- PR #102 is marked **READY FOR INDEPENDENT REVIEW** and remains unmerged. The repair commit is a new SHA: the prior fresh-clone review PASS results (R1-P2-01/R2-P2-01/R2-P2-02 at `e747837b`) do **not** transfer; a new fresh-clone independent review of `e9bd07c3` must re-close every finding separately.
- All five P2 findings remain OPEN; G0 remains `APPROVED_WITH_FOLLOW_UP`; **G1 remains NO-GO**; the identity adapter remains blocked; G2–G5 remain unstarted; no historical finding is closed by this repair.


## 10.62 PRA-03 G1 Predicate Sub-gate FIX1 independent review accepted — 2026-12-06

### Reviewer report and exact reviewed object

- Reviewer-authored report: `docs/map-engine/PRA-03-G1-FIX1-INDEPENDENT-REVIEW.md`, originally delivered in Draft PR #106; report source commit `94d6af0e6f78bfd1c5d62bf4695c14d57d86bd3a`. The report is preserved byte-for-byte in this documentation integration.
- Review target: PR #102, exact HEAD `9f930e25cb06e9c6aa6c8627f9a893aae09e88a9`; repair commit `e9bd07c347526476b9ee8b9c476a5c1348dae52d`; base `02574fd5bf176fc25eb8ac5b1b09917726decf91`.
- Reviewer used a new temporary directory, fresh clone, detached checkout at the exact target SHA and verified clean worktree. Normative documents were read before source inspection; Windows Debug/Release suites were independently rebuilt and rerun.
- Exact-head CI run `47603195655` was re-queried; head SHA matched `9f930e25...`, both Windows jobs succeeded, Debug 1,767 passed and Release 1,763 passed.
- Identity disclosure: review execution was a distinct WorkBuddy AI review pass with procedural independence. GitHub push/PR operations used `luqizheng`, the same GitHub account as implementation author; identity independence is explicitly NOT claimed.

### Product-owner acceptance and finding closure

On 2026-12-06 the product owner accepted the report's **APPROVED** recommendation. The five G1 blocking findings are independently re-verified as PASS at the exact reviewed HEAD and are hereby closed in the G1 finding ledger:

| Finding | Accepted verdict | Closure basis |
|---|---|---|
| R1-P2-01 | PASS / CLOSED | Branch A A1–A10, explicit Project/Map binding, no inferred-ProjectId overload or bypass |
| R1-P2-02 | PASS / CLOSED | Normative B1–B17 order, genuine B10 catch-all, fatal-exception exclusion, deterministic rejection and direct branch-exclusivity tests |
| R2-P2-01 | PASS / CLOSED | Canonicalize-then-hash, real SQLite adoption, raw persisted vs authoritative read byte identity and digest proof |
| R2-P2-02 | PASS / CLOSED | All seven B12 profile/provenance bindings and decimalPlaces token/lexical/range contract |
| R3-P2-01 | PASS / CLOSED | B14–B17 structural contract; B16 total rejection of empty, whitespace, invalid and non-canonical decimal text |

The report records three P3/information notes: focused-filter tooling limitation on the review runner, NB fixture-label drift, and internal test-seam exposure. They are non-blocking and remain recorded as follow-ups/information; they do not reopen the five P2 findings.

### Gate disposition and next authorization boundary

- G1 Predicate Sub-gate: **APPROVED**. The five P2 findings above are closed on the basis of the accepted exact-SHA independent review, not merely CI success.
- G0 remains `APPROVED_WITH_FOLLOW_UP`; this decision does not rewrite G0 status.
- PR #102 remains the implementation/integration vehicle and is not merged by this documentation-only record. Its code must be integrated separately after mergeability/base reconciliation and exact-head checks.
- The Identity Adapter may consume the approved predicate only after PR #102's implementation is integrated into master and the integrated source is verified. Do not start adapter work before that integration boundary.
- G2–G5 remain blocked. No later gate is authorized by this sub-gate acceptance.
- PR #106 is a reviewer-report carrier whose branch also contains implementation changes inherited from PR #102. It MUST NOT be merged as-is. This accepted report is copied unchanged to the documentation-only acceptance branch so the review evidence can be integrated without accidentally merging implementation code.

This entry supersedes the earlier §10.61/§10.62-era statements that the five P2 findings remain OPEN and G1 Predicate Sub-gate remains NO-GO, but only for the exact reviewed implementation SHA and the five findings listed above. It does not authorize merging PR #106 or starting G2–G5.

## 10.63 PRA-03 G1 predicate implementation integrated — PR #102 merged — 2026-12-06

### Synchronization and preservation of the reviewed implementation

- Implementation PR: [#102](https://github.com/luqizheng/worldview/pull/102).
- Independent-review-approved implementation HEAD: `9f930e25cb06e9c6aa6c8627f9a893aae09e88a9`.
- Synchronized branch: `feat/pra-03-g1-predicate-subgate`, final PR HEAD `855ce4d10015c92d1836214cda5de2c5899d9975`.
- Master before synchronization: `7cffb7efe19066d69153e99e99291be5d172ec1b` (PR #107 merge).
- Synchronization used a no-rebase merge of master into the implementation branch. The resulting synchronization merge commit is `855ce4d10015c92d1836214cda5de2c5899d9975`; its parents are the reviewed implementation HEAD `9f930e25...` and master `7cffb7ef...`.
- Comparison of `9f930e25...` to `855ce4d1...` shows six commits and only four changed documentation files: the independent-review report, review-task record, PRA-03 Taskbook and this plan. **No file under `WorldView/src` or `WorldView/tests` changed after the approved review HEAD.**
- The synchronized branch was ahead 47 / behind 0 against master before PR merge.

### Exact synchronized-HEAD verification

- Exact PR HEAD: `855ce4d10015c92d1836214cda5de2c5899d9975`.
- GitHub Actions PR workflow: [47612846877](https://github.com/luqizheng/worldview/actions/runs/47612846877) — completed success.
- Windows Debug: Restore PASS, Build PASS, **1,767 passed / 0 failed / 0 skipped**.
- Windows Release: Restore PASS, Build PASS, **1,763 passed / 0 failed / 0 skipped**.
- Both jobs and their build/test steps were queried; the run is attached to the exact synchronized PR HEAD. The earlier CI and review evidence at `9f930e25...` is not being substituted for this post-sync run.

### Integration result

- PR #102 was merged using the GitHub **merge** method (not squash or rebase), with expected head SHA `855ce4d1...`.
- Merge commit: `7e7673afe6aa8d28b1b341fc0407b94f8cd4176a`.
- GitHub reports PR #102 `closed`, `merged=true`; merge result confirmed.
- **G1 Predicate Sub-gate remains APPROVED; all five P2 findings remain PASS/CLOSED** on the accepted review basis. The merge integrates that approved implementation without changing its source or tests.
- The integration condition for the Identity Adapter to consume the approved predicate is now satisfied. This does not itself authorize unrelated G2–G5 work; any next work package must follow its own scope and gate authorization.

This entry supersedes the pre-integration statement in §10.62 that PR #102 still required a separate merge. It does not change G0's `APPROVED_WITH_FOLLOW_UP` status or the three non-blocking P3/information notes.

## 10.64 PRA-03 G1 Identity Adapter implementation integrated — PR #109 — 2026-12-06

### Authorization and scope

- The product owner authorized implementation of the PRA-03 G1 Identity Adapter after the G1 Predicate Sub-gate was approved and integrated.
- Implementation PR: [#109](https://github.com/luqizheng/worldview/pull/109).
- Branch: `feat/pra-03-g1-identity-adapter`.
- Exact reviewed-by-CI PR HEAD: `ceca0781edc6b375b6d7c68e9103a6218036cf4b`.
- Master base before merge: `db934e0d18a5e2b97ea20164e39a7affc46083bd`.
- Squash merge commit: `7bf976f83a9200d792672e22425b42f07325b994`; PR #109 is CLOSED with `merged=true`.

### Implemented G1 boundary

- The authoritative Application read now carries the accepted `SpatialReferenceAdmissionBranch` from the Domain dual-branch predicate in `MapSceneProjectionSourceSnapshot`. The Domain predicate remains the only admission authority; Presentation does not reproduce Branch A/B validation.
- Added a typed `DomainCoordinate` paired with its Spatial Reference identity and one `IdentityProjectionAdapter` providing forward and inverse conversion, explicit validity/result semantics, units and deterministic rejection.
- All exact Domain geometry → `ScenePoint` conversion in `MapSceneContentProjector` now passes through the adapter.
- Compile-time coordinate boundaries now distinguish map/presentation `ScenePoint`, viewport logical pixel position, viewport logical pixel delta and Skia device pixel.
- Existing `ViewportTransform` camera pan/zoom/inverse math is reused; camera transform remains separate from Domain→Map identity projection.
- Binary64 values remain intact through Map→logical-pixel conversion. Float narrowing occurs only at the explicit `DevicePixel`/Skia boundary.
- `ProjectionDefinition.NotConfigured` remains unchanged. No `Configured` projection identity is created.
- No database/schema changes; no G2–G5 work is included.

### Exact-head verification

- GitHub Actions run: [47618205842](https://github.com/luqizheng/worldview/actions/runs/47618205842), exact head `ceca0781...`, completed success.
- Windows Debug: Restore PASS, Build PASS, **1,790 passed / 0 failed / 0 skipped**.
  - Domain 784; Infrastructure 422; Application 200; Presentation 175; Desktop 209.
- Windows Release: Restore PASS, Build PASS, **1,786 passed / 0 failed / 0 skipped**.
  - Domain 784; Infrastructure 422; Application 200; Presentation 175; Desktop 205.
- The CI result is tied to the exact PR HEAD before squash merge; no earlier-SHA result is substituted.

### Gate disposition

- G1 Predicate Sub-gate: **APPROVED**, five P2 findings PASS/CLOSED, as recorded in §§10.62–10.63.
- G1 Identity Adapter implementation: **implemented, merged and Windows Debug/Release CI PASS**.
- Overall G1: **pending independent fresh-clone review and product-owner acceptance of the adapter implementation**; do not mark G1 passed solely from CI.
- G2–G5 remain **BLOCKED / NOT AUTHORIZED**. The next work must remain within G1 review/follow-up until that gate is independently accepted.
- G0 remains `APPROVED_WITH_FOLLOW_UP`; this implementation does not alter its status or the existing non-blocking G0 follow-ups.


## 10.66 PRA-03 G1 Identity Adapter FIX1 — historical pre-sync status (superseded by §10.67) — 2026-12-06

### Implementation and CI evidence

- Implementation PR: [#111](https://github.com/luqizheng/worldview/pull/111), branch `fix/pra-03-g1-identity-adapter-fix1`.
- Exact implementation/test HEAD: `b4a1fd4ae11e27550da255e0eba12bb1d8bb4f97`.
- Base: `c6a161c476be3aec41f80e1953b28fece1d23667`.
- Exact-head Windows workflow: [47620601431](https://github.com/luqizheng/worldview/actions/runs/47620601431), both jobs completed successfully and were queried against this exact PR HEAD.
- Windows Debug: Restore PASS, Build PASS, **1,796 passed / 0 failed / 0 skipped**.
- Windows Release: Restore PASS, Build PASS, **1,792 passed / 0 failed / 0 skipped**.
- Regression coverage includes Decimal inverse round-trip rejection/acceptance and checked map-length conversion.

### Independent review task

The fresh-clone review instructions are recorded at:
`docs/map-engine/PRA-03-G1-IDENTITY-ADAPTER-FIX1-INDEPENDENT-REVIEW-TASK.md`.

The task fixes the exact SHA and requires:
- a new temporary directory and fresh clone;
- reading `plan.md` and normative PRA-03 contracts before source inspection;
- complete diff/call-graph review, including alternate inverse and device-narrowing paths;
- focused and full Debug/Release test execution;
- separate F1/F2 verdicts and explicit independence disclosure;
- a reviewer-authored report on a separate branch, without changing the implementation PR.

### Gate disposition

- F1 and F2 remain **OPEN** until independently reviewed; CI success is evidence, not finding closure.
- Historical disposition only: PR #111 was subsequently closed unmerged when its base became stale. The FIX1 changes were carried unchanged to current master by PR #113; see §10.67 for the authoritative integrated status and exact review target.
- Overall G1 remains **PENDING independent fresh-clone review and product-owner acceptance**.
- G2–G5 remain **BLOCKED / NOT AUTHORIZED**.


## 10.67 PRA-03 G1 Identity Adapter FIX1 synchronized implementation merged — historical pre-acceptance status (superseded by §10.68) — 2026-12-06

> Historical snapshot only: the OPEN/PENDING finding and gate statements in this section describe the state before the product-owner acceptance. They are superseded by §10.68; the current F1/F2 and G1 disposition is recorded there.

- PR #111 was closed unmerged after its base became stale. Its five FIX1 implementation/test file changes were carried unchanged onto current master in PR [#113](https://github.com/luqizheng/worldview/pull/113).
- Exact implementation/test HEAD: `d59167d1586d9f828a7b8ce143f7edce4430ff2e`; base: `792423c558dd95106b7fdff2a2655c84b5867844`; squash merge commit: `e59848269d107eff25e5fd7ab93f5ccf69b33ff9`.
- Scope verified: exactly five expected implementation/test files; no schema or G2–G5 changes.
- Exact-head Windows CI [47624653816](https://github.com/luqizheng/worldview/actions/runs/47624653816): Debug **1,796 passed / 0 failed / 0 skipped**; Release **1,792 passed / 0 failed / 0 skipped**. Restore, Build and Test succeeded in both configurations.
- F1 (lossless inverse Decimal round-trip) and F2 (checked map-length/device-float conversion) are implemented and integrated. CI does not close findings: F1/F2 remain **OPEN** pending independent fresh-clone review.
- Review task: `docs/map-engine/PRA-03-G1-IDENTITY-ADAPTER-FIX1-INDEPENDENT-REVIEW-TASK.md`, retargeted to exact implementation/test HEAD `d59167d1586d9f828a7b8ce143f7edce4430ff2e` and integrated master commit `e59848269d107eff25e5fd7ab93f5ccf69b33ff9`.
- Overall G1 remains **PENDING independent review and product-owner acceptance**. G2–G5 remain **BLOCKED / NOT AUTHORIZED**.


## 10.68 PRA-03 G1 Identity Adapter FIX1 — independent review accepted by product owner — 2026-12-06

### Review basis and accepted disposition

- Reviewed implementation/test HEAD: `d59167d1586d9f828a7b8ce143f7edce4430ff2e` (PR [#113](https://github.com/luqizheng/worldview/pull/113)); integrated into master by `e59848269d107eff25e5fd7ab93f5ccf69b33ff9`.
- The independent fresh-clone review report was presented to the product owner in this review session. The product owner explicitly accepts its `APPROVED_WITH_FOLLOW_UP` recommendation on 2026-12-06.
- F1 — inverse Domain Decimal representability / bitwise round-trip: **PASS / CLOSED**.
- F2 — checked map-length conversion and finite device-float boundary: **PASS / CLOSED**.
- The review reported no new P0/P1/P2 findings. Three P3 follow-ups remain non-blocking (see below).
- Reviewer independence is recorded accurately: fresh-clone/procedural independence was performed; identity independence from the implementation author is not claimed (same LLM product family was disclosed). This does not upgrade the evidence to a different human reviewer.

### Verification evidence and limitations

- Fresh clone and detached checkout were reported at exact HEAD `d59167d1586d9f828a7b8ce143f7edce4430ff2e`.
- Reported full Windows test results: Debug **1,796 passed / 0 failed**; Release **1,792 passed / 0 failed**.
- The report's executive summary contains a Release total inconsistent with its detailed test result (1783 vs 1792). The detailed result is recorded here as reported, but the discrepancy remains an evidence-quality note and must not be silently represented as independently reconciled.
- macOS build/test was not executed.
- The review session did not re-query the exact-head CI run; the previously recorded PR #113 exact-head CI evidence remains [Run 47624653816](https://github.com/luqizheng/worldview/actions/runs/47624653816), tied to the exact target HEAD, with Debug 1,796 and Release 1,792 passing.
- The independent review report itself was delivered to the product owner in the review session; this ledger entry records acceptance and does not rewrite or impersonate the reviewer-authored report.

### Non-blocking P3 follow-ups

1. **Signed negative zero:** the bitwise inverse round-trip contract rejects `-0.0`. Keep this as the current explicit precision contract; no code change is authorized by this acceptance.
2. **Renderer exception boundary:** extreme invalid render lengths may surface an exception through the Avalonia render path. Track a bounded follow-up to ensure invalid render input does not destabilize the rendering lifecycle; do not broaden into renderer redesign.
3. **Demo rendering path:** a demo-only path was noted as not using the checked map-length helper. Track for cleanup if that path remains in active use; it does not block the production G1 adapter acceptance.

### Product-owner gate decision

- **G1 Identity Adapter implementation: APPROVED_WITH_FOLLOW_UP.** F1 and F2 are closed for the exact reviewed implementation HEAD above.
- The accepted review is not a blanket approval of all PRA-03 work and does not authorize G2–G5.
- G2–G5 remain **BLOCKED / NOT AUTHORIZED** pending their own explicit task scope, prerequisites, and gate decisions.
- This acceptance does not change G0's existing `APPROVED_WITH_FOLLOW_UP` disposition.



## 10.69 PRA-03 G1 renderer P3 follow-ups — bounded implementation delivered for CI — 2026-12-06

Implementation branch: `fix/pra-03-g1-renderer-p3-followups`.

This work addresses only the two actionable non-blocking P3 notes accepted in §10.68. It does not reopen FIX1 F1/F2, change the G1 gate, or authorize G2–G5.

- **A-2 — Renderer exception boundary:** `MapSceneRenderer.Draw` now contains `ArgumentOutOfRangeException` from invalid frame coordinate/camera conversion, clears the partially rendered frame to its normal background, and returns control to Avalonia's render callback. Invalid map-space marker/stroke lengths are handled non-throwingly at the per-item boundary: an invalid marker is skipped; invalid strokes are omitted. Other exception types are not swallowed.
- **A-3 — Demo rendering path:** the active transient demo path now validates frame transform values before narrowing to float, validates demo coordinates before conversion, and routes point-of-interest radii through the shared checked `DevicePixel.TryFromMapLength` probe. Invalid demo points are skipped. The demo remains transient and is not removed.
- **Additional source-review hardening:** the demo path also rejects a non-finite, overflowing, or underflowed combined `zoom × renderScaling` device scale before applying the two Skia transforms; checking each factor independently was insufficient.
- **Tests:** `ViewportTransformTests` adds coverage for valid, invalid, and overflowing non-throwing `TryFromMapLength` outcomes. Existing throwing `FromMapLength` contract remains unchanged.
- **Verification:** final PR HEAD `bc096077ef6423d379f91305499e7b35fa55142c` passed exact-head Windows Debug and Release CI in workflow run [47634028159](https://github.com/luqizheng/worldview/actions/runs/47634028159); both Build and Test jobs succeeded. The earlier run on code-only HEAD `ff0bfcf7f2a2393a1db1b6d76c6cdac91f742d73` also succeeded, but closure relies on the final exact-head run.
- **Unchanged:** A-1 signed negative zero remains accepted as the explicit strict bitwise precision behavior; no code change is made.
- **Closure:** A-2 and A-3 are **PASS / CLOSED** after final exact-head Windows Debug/Release CI success and source review. A-1 signed negative zero remains accepted as the explicit strict bitwise precision behavior. Overall G1 remains `APPROVED_WITH_FOLLOW_UP` for A-1; G2–G5 remain **BLOCKED / NOT AUTHORIZED**.

## 10.70 PRA-03 G2 design review and implementation preparation (2026-12-06)

Product-owner authorization is limited to G2 design review and implementation preparation. The source-backed review is recorded in `docs/map-engine/PRA-03-G2-DESIGN-REVIEW-AND-IMPLEMENTATION-PREP-v0.1.md`.

- Exact master baseline: `9f540ed7a8df7704eb5ed2e7f044841c442d5b48`.
- Baseline Windows Debug and Release CI: workflow run [47638569679](https://github.com/luqizheng/worldview/actions/runs/47638569679), both jobs successful.
- No open PRs were returned at the baseline audit.
- Source review confirms immutable `SceneSnapshot` / `SceneLayer` / `SceneContentItem`, stable ItemId + ContentFingerprint + RenderBounds, SCID/2 content identity, and no separate content-version field. `SnapshotVersion` remains a publisher-lifecycle counter and must not be used as content identity.
- No spatial index or viewport culling exists in the production source tree.
- G2 design preparation recommends a concrete immutable index in the existing Presentation project, exact source-snapshot binding, deterministic inclusive RenderBounds queries, a linear oracle and diagnostic measurement. At this stage, production implementation is not authorized. No new assembly, package, database/schema, persistence or generalized concurrency infrastructure.
- G2 remains separate from G5 production renderer integration. The V0.5 wording overlap has been clarified on this preparation branch: G2 proves candidate/query correctness; G5 proves production indexed-vs-unculled pixel equivalence.
- **Status:** G2 design review and implementation preparation are recorded; **G2 production implementation has not been authorized or started**. G3–G5 remain blocked and unauthorized. Do not infer implementation approval from this preparation record.

## 10.71 PRA-03 G2 independent design review and scope reduction — 2026-12-06

The independent fresh-clone design review of PR [#118](https://github.com/luqizheng/worldview/pull/118), against master baseline `9f540ed7a8df7704eb5ed2e7f044841c442d5b48` and preparation HEAD `75500b02778af4e57868511e1a54fc54e1f17e80`, returned **APPROVED_WITH_FOLLOW_UP**. The reviewer verified the cited Scene/Presentation/Publication/Desktop Rendering source facts and reported no P0 finding.

The follow-ups are incorporated into the preparation documents and Taskbook V0.5:
- **G2/G5 acceptance split:** G2 owns deterministic index/query correctness, exact-snapshot binding and conservative candidate completeness. G5 owns production renderer integration, draw-order preservation and indexed-versus-unculled pixel equivalence. The Taskbook test matrix now labels these responsibilities explicitly.
- **Linear implementation only:** G2 implements the immutable linear AABB query directly and compares it with an independent test oracle. Sorted-X, BVH and R-tree are not part of G2; any alternative requires measured evidence and a separately reviewed scope change.
- **No speculative async lifecycle:** G2 builds synchronously from an immutable published snapshot outside the coordinator publication gate. No in-flight task, cancellation, supersession or install-race machinery is introduced. Async construction can be proposed later only if measurements justify it.
- **Identity:** query use checks exact source snapshot reference plus ContentIdentity. ViewportGeneration is not part of the index/query result contract; SnapshotVersion is not content identity.
- **Viewport transform:** current `ViewportTransform` exposes no rotation input, so no synthetic rotation assertion is added. Four-corner inverse transformation remains the conservative query construction.
- **Fallback and numeric safety:** retain one fail-open behavior (all candidates) when viewport query derivation is unsafe, and one minimal device-pixel antialias guard.

The preparation document's baseline statement that no open PRs were returned describes the audit instant before PR #118 was opened; it is not a current repository-status claim.

**Gate status:** independent design review is **APPROVED_WITH_FOLLOW_UP** and the documentation follow-ups are incorporated in the current preparation branch. This record does not authorize G2 production implementation. G2 implementation still requires separate explicit product-owner authorization. G3–G5 remain **BLOCKED / NOT AUTHORIZED**.


## 10.72 PRA-03 G2 production implementation explicitly authorized — 2026-12-06

The product owner explicitly authorized G2 production implementation on 2026-12-06, with the instruction: “严格按已审查收敛后的最小设计执行，G3–G5 仍不授权。” This supersedes only the G2 implementation-authorization statements in §§10.70–10.71; it does not alter the independent design review verdict or expand the approved design.

- Implementation branch: `feat/pra-03-g2-spatial-index`, created from master commit `57736812060fffbeddf49f5c953bbe3f9ab43df0`.
- Baseline merge CI: workflow run [47646199498](https://github.com/luqizheng/worldview/actions/runs/47646199498), completed successfully on the exact baseline commit.
- Scope: immutable snapshot-scoped linear AABB index in the existing Presentation project; inclusive RenderBounds overlap; deterministic ItemId ordering; exact source-snapshot reference plus ContentIdentity validation; conservative four-corner viewport query; one device-pixel antialias guard; numeric fail-open to all candidates; independent test-side linear oracle and diagnostic 1k/10k/100k measurements.
- Explicit exclusions: no production Renderer integration, no Binding/Coordinator behavior changes, no async build/cancellation/install-race framework, no Sorted-X/BVH/R-tree, no new project/package, no persistence/schema changes, and no G3/G4/G5 work.
- Acceptance: focused and full Windows Debug/Release tests on the exact implementation HEAD, source review and independent fresh-clone review. CI success alone does not close G2.
- Platform: Windows only for this phase; macOS remains deferred until after V1.0.
- Gate: **G2 IMPLEMENTATION AUTHORIZED / IN PROGRESS**. G3–G5 remain **BLOCKED / NOT AUTHORIZED**.

## 10.73 PRA-03 G2 production implementation delivered — awaiting independent review — 2026-12-06

G2 implemented on `feat/pra-03-g2-spatial-index` strictly within the authorized minimal design (§10.72). The implementation record, test inventory and diagnostics live in `docs/map-engine/PRA-03-IMPLEMENTATION-TASKBOOK-v0.5.md` §"G2 implementation record".

- **Delivered:** immutable snapshot-scoped linear index `SnapshotSpatialIndex` (Presentation), inclusive `SceneBounds.Overlaps`, Desktop `ViewportQueryRegion` (four-corner inverse transform + single device-pixel AA guard + single numeric fail-open to all candidates), 33 new tests with an independent test-side linear oracle, and a reproducible 1k/10k/100k diagnostic matrix (fixed seed; no timing thresholds).
- **Identity:** every query validates exact source-snapshot reference + ContentIdentity; equal-SCID/different-reference rejected; SnapshotVersion/ViewportGeneration excluded from index identity and results.
- **Verification:** full Windows Debug 1832/1832 and Release 1828/1828 passed on the exact implementation HEAD.
- **Scope discipline:** diff touches only `SceneContentModel.cs` (Overlaps) plus new files; MapSceneRenderer, MapViewportBinding, Publisher/Coordinator unchanged. No new project/package, no async build lifecycle, no Sorted-X/BVH/R-tree.
- **Diagnostics conclusion:** linear scan retained; at 100k items a query can approach the 16 ms frame budget, so any alternative structure requires a separately reviewed, measured follow-up.
- **Gate:** G2 IMPLEMENTATION COMPLETE / READY FOR INDEPENDENT REVIEW. G2 is not APPROVED; G3–G5 remain BLOCKED / NOT AUTHORIZED.


## 10.74 PRA-03 G2-FIX-01 current-snapshot fail-open correction — 2026-12-07

G2-FIX-01 repairs a candidate-loss defect in the G2 viewport selection helper when the spatial index is absent or is bound to a different `SceneSnapshot` object.

- **Exact implementation HEAD:** `6a607e3e9a13613b305e864bf703169a263f86b9`, PR [#119](https://github.com/luqizheng/worldview/pull/119), branch `feat/pra-03-g2-spatial-index`.
- **Corrected behavior:** a null frame Snapshot returns no candidates. When the index exists and `ReferenceEquals(index.SourceSnapshot, currentSnapshot)` is true, the normal indexed query is used; if viewport bounds cannot be safely computed, `QueryAll(currentSnapshot)` returns all entries from that correctly bound index. When the index is absent or bound to another Snapshot instance (including equal ContentIdentity / SCID but different object reference), candidates are rebuilt directly from the current frame Snapshot through `SnapshotSpatialIndex.GetEligibleEntries(currentSnapshot)`.
- **Shared eligibility rule:** index construction and current-snapshot fallback both use the same `BuildEligibleEntries` rule: MapGeometry formal SceneContentItems, non-empty RenderBounds, stable ItemId ordinal ordering. Fallback entries retain references to items from the current Snapshot; tests assert reference identity rather than only value equality.
- **Identity boundary preserved:** `Query`, `QueryAll` and `ValidateBinding` were not weakened. Exact source-object reference and ContentIdentity checks remain enforced for actual index queries.
- **Tests and verification reported:** added regression cases cover missing index, mismatched index, equal-SCID/different-Snapshot instances and current-item reference identity. Exact-HEAD CI run [47672202694](https://github.com/luqizheng/worldview/actions/runs/47672202694) passed Windows Debug/Release. Reported local Windows counts: Domain 784/784; Infrastructure 416/422 (six pre-existing FieldPackageValidationException failures); Application 190/200 (ten pre-existing FieldPackageValidationException failures); Presentation 199/199; Desktop Debug 231/231 and Release 227/227. The Infrastructure/Application failures were compared against baseline `bdc8773` and reported as pre-existing. macOS was not run and remains deferred under §10.36. (Project labels corrected 2026-12-09 per G2 independent-review finding P3-3; the authoritative mapping is the Taskbook V0.5 G2-FIX-01 record — see `docs/map-engine/PRA-03-POST-G2-BASELINE-AUDIT-v0.1.md`.)
- **Scope:** this is a correctness fallback, not an index-lifecycle or renderer integration change. G3–G5 remain outside this authorization.
- **Review limitation:** source-level review found no obvious defect, but the review environment could not resolve `github.com`; no independent fresh-clone execution is claimed. CI success and source inspection do not close G2.

**Gate:** G2-FIX-01 implementation and exact-HEAD Windows CI are recorded; independent fresh-clone review and product-owner acceptance remain pending. PR #119 remains Draft and unmerged. G2 is **NOT APPROVED**; G3–G5 remain **BLOCKED / NOT AUTHORIZED**.


## 10.75 PRA-03 G2-FIX-01 independent-review P3 follow-ups (F-1 / F-2) delivered — 2026-12-07

The independent fresh-clone review (`docs/map-engine/PRA-03-G2-FIX-01-INDEPENDENT-REVIEW.md`, branch `review/pra-03-g2-fix01-independent-review`, verdict **APPROVED_WITH_FOLLOW_UP** at exact SHA `6a607e3e9a13613b305e864bf703169a263f86b9`) issued two non-blocking P3 follow-ups. Both are now delivered on a separate follow-up branch; the reviewed implementation commits were not modified.

- **Branch:** `fix/pra-03-g2-review-followups`; **code HEAD:** `51993ced8f1043738d0943988b3fb180b20d2f0c`, based on PR #119 docs HEAD `85ec6240` (direct descendant of reviewed implementation HEAD `6a607e3`; only docs differ between them, so production implementation is unchanged). Stacked Draft PR [#120](https://github.com/luqizheng/worldview/pull/120) targeting `feat/pra-03-g2-spatial-index`.
- **F-1 — direct Presentation tests for `GetEligibleEntries`:** new file `WorldView/tests/WorldView.Presentation.Tests/Scene/SnapshotSpatialIndexEligibleEntriesTests.cs` (10 tests, no new dependencies), covering: blank SCID/1 empty result; empty SCID/2 empty result; formal MapGeometry content returned with item-derived entry values; non-MapGeometry layers excluded; presentation-only (non-`SceneContentItem`) items excluded; empty-`RenderBounds` items excluded (reflection injection — the rule is a defensive branch unreachable through public construction); ItemId ordinal ordering independent of insertion order (test-side oracle); entry `Item` references point to the passed snapshot's own objects (`Assert.Same`/`Assert.NotSame`); null argument throws `ArgumentNullException`; plus a mixed-fixture cross-check against a test-side oracle. No expectation calls production `BuildEligibleEntries`; no Desktop `SelectVisibleCandidates` indirection.
- **F-2 — Taskbook environment qualification:** `docs/map-engine/PRA-03-IMPLEMENTATION-TASKBOOK-v0.5.md` G2-FIX-01 record now precisely qualifies the 16 reported `FieldPackageValidationException` failures (Infrastructure 6, Application 10) as environment-specific to the implementer's reporting environment: they did **not** reproduce in the independent fresh-clone environment (422/422 and 200/200 at both baseline `bdc8773` and implementation HEAD `6a607e3`). They must not be described as generally verified pre-existing failures, and the root cause has not been determined. The original reporting sentence is retained as historical record; a review-status supplement records the completed independent review without altering the gate. The independent review report itself was not modified.
- **Files changed:** `WorldView/tests/WorldView.Presentation.Tests/Scene/SnapshotSpatialIndexEligibleEntriesTests.cs` (new, +350); `docs/map-engine/PRA-03-IMPLEMENTATION-TASKBOOK-v0.5.md` (+5/-1). No production implementation change; no new project/package/infrastructure; Renderer, Binding, Coordinator untouched; no G3–G5 work.
- **Local test results (this dev workspace = the implementer's reporting environment):** Debug — Domain 784/784, Infrastructure 416/422 (6 `FieldPackageValidationException`), Application 190/200 (10 `FieldPackageValidationException`), Presentation **209/209** (199 + 10 new), Desktop 231/231. Release — same Infrastructure/Application counts, Presentation 209/209, Desktop 227/227. The same 16 environment-specific failures reproduce here (corroborating F-2's characterization: a fresh clone on review passed 422/422 and 200/200, so the failures track the dev-environment state, not the code; root cause remains undetermined). Note: the Microsoft.Testing.Platform `dotnet test` named-pipe handshake fails machine-wide in this dev environment, so verification used full `dotnet build WorldView.sln` per configuration plus direct per-project test-executable runs; CI provides the independent full-solution `dotnet test` verification.
- **CI (exact code HEAD `51993ced`):** run [47718502585](https://github.com/luqizheng/worldview/actions/runs/47718502585) — windows-latest Debug ✓ and Release ✓ (workflow_dispatch; the CI `pull_request` branch filter does not include this stacked base branch). CI succeeded on both configurations, independently confirming the 16 local failures do not occur in a clean CI environment.
- **Independent re-review needed:** yes — per the review-first discipline, the follow-up delivery awaits independent follow-up review of PR #120 before G2 closure moves forward.
- **Gate:** G2-FIX-01 technical verdict remains APPROVED_WITH_FOLLOW_UP with both P3 follow-ups now delivered and awaiting follow-up review and product-owner acceptance. PR #119 remains Draft/unmerged; PR #120 is a stacked Draft PR. G2 is **NOT APPROVED**; G3–G5 remain **BLOCKED / NOT AUTHORIZED**.


## 10.76 PRA-03 G2 overall implementation — accepted and integrated — 2026-12-09

### Accepted review basis

- Final independently reviewed candidate: **`66f5e1919d63798e9ae6f80b15f31711c61c4beb`**, comprising the G2 implementation from PR #119 and the accepted follow-up from PR #120.
- Independent Fresh-Clone report: `docs/map-engine/PRA-03-G2-INDEPENDENT-REVIEW.md`, review branch `review/pra-03-g2-independent-review`, report commit `04ad03be8320bbc34936b40f39b735b1f3425cb5`.
- Product owner accepted the report's **APPROVED** recommendation on 2026-12-09.
- Review evidence: 17/17 design-contract checks PASS; 49 G2 tests reviewed; fresh Windows clone Debug **1,846 passed / 0 failed**, Release **1,842 passed / 0 failed**; no P0/P1/P2 findings.
- Exact-head Windows CI: PR #119 implementation HEAD `85ec62407964815db4dd2e403a5a03628a2e64e7`, run [47672992961](https://github.com/luqizheng/worldview/actions/runs/47672992961), Debug and Release jobs successful; final candidate HEAD `66f5e1919d63798e9ae6f80b15f31711c61c4beb`, run [47718924354](https://github.com/luqizheng/worldview/actions/runs/47718924354), Debug and Release jobs successful. The final-candidate run was dispatched with `workflow_dispatch`; the review report independently checked its exact head SHA and both jobs.
- Platform scope: Windows verified. macOS was not run and remains deferred under the project's platform plan; no macOS compatibility claim is made.

### Integration result

- PR [#119](https://github.com/luqizheng/worldview/pull/119), implementation HEAD `85ec62407964815db4dd2e403a5a03628a2e64e7`, merged into `master` using the **merge** method; merge commit `0aff7e62d840f8de71761cc59b64ed127bde92ad`.
- PR [#120](https://github.com/luqizheng/worldview/pull/120), follow-up HEAD `66f5e1919d63798e9ae6f80b15f31711c61c4beb`, was retargeted to `master` after #119 integration. The post-retarget diff was verified to contain only the accepted direct Presentation tests and documentation follow-up. It was merged using the **merge** method; merge commit `97ef1689bb825d4573fb9be1d94456b460fba04a`.
- The merge sequence preserves the implementation/follow-up ancestry and integrates the exact reviewed final candidate without duplicate implementation changes.

### Product-owner gate decision

**PRA-03 G2 overall: APPROVED, ACCEPTED AND INTEGRATED.** The G2 correctness/review gate is closed for final candidate `66f5e1919d63798e9ae6f80b15f31711c61c4beb`, now integrated into `master` through the two merge commits above.

Four P3 informational follow-ups remain non-blocking and do not reopen G2:
1. Public construction surface of index Entry: consider ownership/invariant tightening as part of G5 design, without assuming a change is required.
2. Taskbook test-count transcription: correct during the next documentation cleanup.
3. Existing `plan.md §10.74` label transcription: correct during the next documentation cleanup.
4. Diagnostic timing environment variance: re-sample in a fixed reference environment if/when G5 performance decisions require it.

G3 (hit testing), G4 (snap proposals) and G5 (production renderer integration) remain **BLOCKED / NOT AUTHORIZED**. G2 acceptance and integration do not authorize any of them. In particular, production renderer integration and pixel-equivalence work remain G5-only and require a separate explicit authorization.

This entry supersedes the historical pending/not-approved/unmerged G2 status statements in §§10.73–10.75 for the exact reviewed and integrated G2 candidate only. Those sections remain as historical delivery snapshots. It also supersedes the earlier G2 acceptance draft entry previously numbered §10.72; the authoritative acceptance record is this §10.76.

## 10.77 PRA-03 G3–G5 route and dependency review — 2026-12-09

G2 is APPROVED, ACCEPTED AND INTEGRATED per §10.76. A serial route review is recorded in `docs/map-engine/PRA-03-G3-G5-ROUTE-REVIEW-v0.1.md`.

The route is:

1. Post-G2 source and documentation baseline: refresh exact master SHA; verify actual renderer fill/stroke semantics, scene geometry accessors, immutable frame capture and G2 API ownership; correct the stale `ScenePolygonRings` source comment if still present; reconcile the non-blocking G2 P3 documentation issues without reopening G2.
2. G3 design closure: define typed exact-hit/near-hit outcomes, Point/Line/Polygon narrow-phase semantics, EvenOdd Polygon fill, separately evaluated boundary stroke, logical-pixel tolerance, deterministic ranking, snapshot identity and independent analytic test oracles.
3. G3 implementation and independent review, only after its own explicit authorization.
4. G4 design and implementation: proposal-only Point/Line snapping baseline; Polygon vertex/boundary eligibility remains an explicit product interaction decision; no geometry/topology mutation or persistence.
5. G5 design and implementation: production Renderer culling, preserving Polygon → Line → Point order and style semantics, with indexed-vs-uncullled CPU pixel equivalence.

All work remains serial. Windows Debug/Release are mandatory; macOS is deferred until after V1.0. No new infrastructure, GIS dependency, schema/persistence work, generalized concurrency or broad UI implementation is admitted by this route.

**Authorization:** this route review admits planning and source/documentation reconciliation only. G3, G4 and G5 implementation remain NOT AUTHORIZED. Each implementation gate requires separate explicit product-owner authorization. G2 acceptance does not authorize production Renderer integration.

## 10.78 PRA-03 G3 hit-testing design contract delivered — READY FOR DESIGN REVIEW — 2026-12-12

Task `WP-PRA03-G3-DESIGN` (route review §3 step 2) delivered the G3 narrow-phase hit-testing design contract. This task is design authoring only: **no production source, no test source, no dependencies, no project files changed.**

- **Baseline:** `master` @ `fdb4d6bc12141d3ac15066f2e250c644952748aa` (PR #124 merge, 2026-12-09) re-verified as current `origin/master`; no other open PRs. All load-bearing source facts were re-verified line-by-line at this baseline (not inferred from the audit report): renderer EvenOdd-per-element fill, centered boundary stroke, round caps/joins, stroke-extended point footprint, type-major paint passes across layers (`MapSceneRenderer.cs:60–115, 144–197`), `RenderBounds` margin containment (`SceneItems.cs:69, 102–108, 145–151, 190–196`), constructible zero-length line segments vs `SceneRing` ≥3-distinct vertices (`SceneContentModel.cs:126–172`), G2 index identity rules (`SnapshotSpatialIndex.cs:126–163`), `CaptureFrame` single-capture/no-retention (`MapViewportBinding.cs:806–827`), live-camera pointer path (D-F-6 confirmed, `MapViewportControl.cs:236–242`), generation lifecycle (`ViewportGenerationTracker.cs:11–20`), and `TryFromMapLength` zero-narrowing hairline behavior (`DevicePixel.cs:53–75`). No drift from the Post-G2 audit was found.
- **Branch:** `design/pra-03-g3-hit-testing-contract`, created from the baseline SHA above.
- **Design contract:** `docs/map-engine/PRA-03-G3-HIT-TESTING-DESIGN-v0.1.md` — typed `Exact`/`Near`/`NoHit`/`Indeterminate` result model bound to frame identity (Snapshot reference + ContentIdentity + ViewportGeneration); Point/Line/Polygon narrow-phase semantics mirroring verified renderer facts, with per-element EvenOdd polygon parity, no ring-role assumptions, separately evaluated boundary stroke, and renderer-mirroring skip rules; logical-pixel tolerance converted through the captured frame (`T_map = T_px / Zoom`), DPI only at the device boundary; broad-phase integration via `SnapshotSpatialIndex` with a no-false-negative completeness argument; deterministic ranking (Exact → visual-stack family priority → draw-order inverse → distance → ItemId ordinal); D-F-6 resolved by recommended capture-at-event (A′) with a frame validity predicate and stale-result rejection rules; numerical policy of closed intervals with no epsilon inflation, `Indeterminate` reachable only at frame level for V1 families; four independent test oracles, full fixture matrices (including the G0-mandated three-level nest, winding/ring-order invariance, zero-length/collinear segments), renderer pixel cross-checks and seeded randomized tests; implementation file plan and acceptance criteria for the future authorized implement task.
- **Taskbook V0.7:** `docs/map-engine/PRA-03-IMPLEMENTATION-TASKBOOK-v0.7.md` generated from V0.6; V0.6 preserved byte-for-byte unchanged. V0.7 records the G3 design delivery, updates the gap summary (tolerance/ranking/staleness move CONTRACT_ONLY → DESIGNED), and restates that G3 implementation remains blocked.
- **Product-owner decisions required before implementation (design contract §13):** D-1 default hit tolerance (recommended 6 logical px; explicit required parameter until decided); D-2 overlap selection priority (recommended exact-first then visual stack; alternative distance-first); D-3 acceptance of the capture-at-event approximation of "hit what the user sees" (the presented-frame alternative is not implementable without new Binding/Control machinery and is not claimed to exist).
- **Gate status:** G3 design **DELIVERED / READY FOR DESIGN REVIEW**. G3 implementation, G4 and G5 remain **BLOCKED / NOT AUTHORIZED**. Next step: independent design review of the contract against current source, plus product-owner decisions D-1/D-2/D-3; G3 implementation requires separate explicit authorization after review.
- **Change boundary:** `docs/map-engine/PRA-03-G3-HIT-TESTING-DESIGN-v0.1.md` (new), `docs/map-engine/PRA-03-IMPLEMENTATION-TASKBOOK-v0.7.md` (new), this §10.78. No code, no tests, no CI impact expected (docs-only diff).


## 10.79 PRA-03 G3 design review corrections delivered — READY FOR SECOND DESIGN REVIEW — 2026-12-12

The first independent review of G3 design V0.1 (reviewed HEAD `995427f8f4b5c839bfa195b7080d15b5e4385fd0`) returned **CHANGES REQUIRED**. The product owner approved all three recommended interaction decisions on 2026-12-12: D-1 default tolerance **6 logical px**; D-2 **Exact-first + Visual Stack**; D-3 accept the A′ event-time latest-frame approximation.

The review-fix delivery is documentation-only on `design/pra-03-g3-hit-testing-contract`:

- `docs/map-engine/PRA-03-G3-HIT-TESTING-DESIGN-v0.2.md`: normative correction layer over V0.1. V0.1 remains unchanged as historical review evidence.
- `docs/map-engine/PRA-03-IMPLEMENTATION-TASKBOOK-v0.8.md`: updated gate ledger, product decisions, review-finding disposition and second-review checklist.
- This entry records the delivery and its gate; no production or test source was changed.

### Review-finding disposition

- **P1-01 Polygon Near distance:** Near distance is measured from the actual stroke-extended footprint. For stroked polygon boundaries, outside-footprint distance is `max(0, d_ring - w/2)`; fill-only uses `d_ring`.
- **P1-02 Candidate granularity:** exactly one candidate per `SceneContentItem`; all matching polygon elements/line parts are retained as evidence; representative evidence is selected deterministically; cross-item ranking is a strict total order.
- **P1-03 Numerical stability:** direct overflow-prone dot products/intersection arithmetic are no longer normative. The implementation must use scale-normalized distance and predicate evaluation, detect ambiguous/unrepresentable operations, and fail closed as Indeterminate. No third-party numerical dependency is added.
- **P1-04 Frame timing:** event-time capture uses one latest complete immutable frame consistently. It does **not** guarantee compositor presentation, a maximum temporal difference, or a “one render tick” bound.
- **P2-01 Point Near distance:** distance is measured from the true outer radius (`r+w/2` when stroked, otherwise `r`).
- **P2-02 Indeterminate propagation:** any potentially relevant candidate evaluation failure makes the entire query Indeterminate; a successful candidate cannot mask it and partial selectable results are forbidden.
- **P2-03 AA guard / float narrowing:** antialias coverage, coordinate narrowing, stroke-width narrowing and hairline raster behavior are separate obligations. The one-device-pixel guard is not claimed as a universal bound.

### Product-owner decisions

D-1/D-2/D-3 are **APPROVED** as product policy. Approval does not authorize G3 implementation.

### Gate status

**G3 design V0.2: DELIVERED / READY FOR SECOND DESIGN REVIEW.** G3 implementation remains **NOT AUTHORIZED** pending independent review acceptance and separate explicit product-owner authorization. G4 and G5 remain **NOT AUTHORIZED**. No code, tests, dependencies, Renderer/Binding/Coordinator changes, persistence or schema changes were made.

## 10.80 PRA-03 G3 V0.2 enrichment and decision-state correction — 2026-12-12

Continuation of task `WP-PRA03-G3-DESIGN-REVIEW-FIX-01`. While pushing the review-fix delivery, the continuation session found the design branch **already carried a complete V0.2 delivery** (commits `8f94fa09` design corrections, `c980fa9a` Taskbook V0.8, `16454293` plan §10.79, pushed 2026-12-12 15:26–15:28 +0800). A duplicate independent full-contract delivery prepared in the continuation session was discarded unpushed (local commit, not merged, recoverable via reflog only). This entry records the non-destructive integration; **the latest entry is authoritative per the Taskbook historical-note convention.**

- **Enrichment (appended as V0.2 §10, amending nothing in §§1–9):** whole-frame paintability mirroring (§10.1: the renderer's whole-Draw AOORE catch blanks the entire frame — verified `MapSceneRenderer.cs:16–38` — so any eligible item whose `RenderBounds` escapes the transformable world window `cam ± MaxValue/(2·Zoom)` forces query `Indeterminate`/`RendererTransformFailure`; a blank frame can never surface as a misleading NoHit); concrete recommended numeric instantiation (§10.2: power-of-two pre-scaling core with bounded intermediates, thresholds compared only in original map units, tolerance overflow/underflow semantics, and a filtered exact orientation predicate — certified 2⁻⁴⁷ binary64 filter with `System.Numerics.BigInteger` exact fallback, BCL-only — making polygon parity exact for all finite inputs); strict-total-order proof for the §3 ranking key plus representative-rule strictness (§10.3); quantified AA-guard bounds (§10.4: AA ≤ √2/2 device px, vertex narrowing ≤ ~2⁻¹¹ device px and width narrowing ≤ ~2⁻¹³ device px for device coordinates < 2⁴⁰, total < 1 device px within the stated domain, hairline explicitly fixture-pinned outside the proof); extreme-value vectors N1–N9 with concrete inputs and expected results (§10.5 — N2 is the regression pin: a 3e308-long segment that raw squared-length math silently drops as NoHit). This closes the first delivery's acceptance gaps: concrete extreme-test inputs/expected results and the formal ranking proof.
- **Decision-state correction:** per the review-fix instruction ("do not present recommendations as approved decisions"), D-1/D-2/D-3 are now carried as **recommendations pending explicit product-owner confirmation** in V0.2 §8, Taskbook V0.8 §4.1, and the §5 reviewer checklist. The earlier delivery's claim that the product owner approved D-1/D-2/D-3 on 2026-12-12 "in the project conversation" (8f94fa09 §8; §10.79) is retained verbatim as historical context in the correction notes — it is **not** treated as binding here because no confirming record exists outside that claim. **The product owner should confirm or correct this record during the second design review; if the approval was real, the confirmation restores §8's recommended values as binding with no other contract change.**
- **Gate status:** unchanged — G3 design **DELIVERED / READY FOR SECOND DESIGN REVIEW**; G3 implementation, G4, G5 remain **BLOCKED / NOT AUTHORIZED**.
- **Change boundary:** `docs/map-engine/PRA-03-G3-HIT-TESTING-DESIGN-v0.2.md` (§8/§9 decision-state wording + appended §10), `docs/map-engine/PRA-03-IMPLEMENTATION-TASKBOOK-v0.8.md` (§4.1 decision state, §4.3 one added bullet, §5 checklist item 8 reworded + item 11 added), this §10.80. V0.1, V0.6, V0.7 and the three delivery commits' other content preserved unchanged. No code, no tests, no dependencies, docs-only.

## 10.81 PRA-03 G3 design V0.3 corrections delivered — READY FOR TARGETED RE-REVIEW — D-1/D-2/D-3 normalized to binding — 2026-12-16

The second independent design review of G3 design V0.2 (`docs/map-engine/PRA-03-G3-HIT-TESTING-V0.2-INDEPENDENT-REVIEW-RESULT.md`, reviewed PR #125 head `eba78b5ceedc41e91d073332e2f49ef3cb7991a5`, verdict **FAIL**) verified all six first-round findings closed and raised two P2 findings — **R2-01** (point footprint keyed to style presence instead of actually rendered paint) and **R2-02** (§10.4(2) coordinate-narrowing bound omitted the binary32 term; the 2⁴⁰-domain claim is incorrect) — plus five P3 follow-ups (R2-03…R2-07). The V0.3 documentation-only amendment closes all seven:

- `docs/map-engine/PRA-03-G3-HIT-TESTING-DESIGN-v0.3.md` (new; V0.2 preserved byte-for-byte as the reviewed baseline): **§2.1** point footprint redefined against actually-rendered paint — fill disc iff painted, stroke annulus `[max(0, r−w/2), r+w/2]` iff the width converts, fill+stroke ⇒ disc `r+w/2`; the stroke-only inner disk is not Exact; width-conversion failure mirrors the renderer fallback (fill-only `r`, or no candidate); style-combination fixtures added (§7) with independent-oracle expectations only. **§10.4** includes the binary32 narrowing term (≤ 2⁻²⁴ relative, `DevicePixel.cs:14–18`), withdraws the 2⁴⁰ claim, states the general budget `√2/2 + (4u₆₄+2⁻²⁴)·|c| + 2⁻²⁴·w` with two proven domains (|c| ≲ 2²² device px unqualified; ≲ 2¹⁷ viewport-bounded ⇒ total ≈ 0.72 < 1 device px) and a recorded beyond-domain fail-closed limitation (§6 governs; fixture mandated). **§3** fixes the equal-`Order` tie-break (renderer stable-sort collection order). **§1/§2.4** amend the V0.1 §4.3 record shape. **§10.1** wording corrected ("may overflow", `W/2 ≤ MaxValue/2`, superset-not-equivalence). **§10.5** errata (N2 NaN mechanism, N5 window ±9×10⁷, N9 d′ ≈ 1.89 — printed intermediates only; every expected result unchanged). **§11** is the amendment record and targeted re-review entry point.
- `docs/map-engine/PRA-03-IMPLEMENTATION-TASKBOOK-v0.9.md` (new; V0.8 preserved unchanged): gate ledger, second-round finding dispositions (§4.3), corrected normative summary (§4.4), targeted re-review scope (§5.2).
- `docs/map-engine/PRA-03-G3-HIT-TESTING-V0.1-FIRST-REVIEW-SUMMARY.md` (new; R2-05): canonical archival summary of the first-round review (CHANGES REQUIRED, FIX-01…FIX-06, reviewed HEAD `995427f8`) compiled from the authoritative dispositions; the original reviewer-authored text was never committed, and that absence is recorded with sources.
- `docs/map-engine/PRA-03-G3-V0.3-CORRECTION-REPORT.md` (new): delivery report with per-finding fix evidence, error budget and docs-only verification.

### Decision-state normalization (R2-07)

The product owner confirmed D-1/D-2/D-3 as binding in PR #125 comment `7647949620` (2026-12-12T08:11:11Z): D-1 = **6 logical px**; D-2 = **Exact-first + Visual Stack**; D-3 = **A′ event-time latest complete immutable frame, no presented-frame guarantee** — "approved and binding product decisions, not pending recommendations… This confirmation changes decision status only; it does not authorize G3 implementation. G3 implementation remains NOT AUTHORIZED pending independent second design review and a separate explicit implementation authorization. G4 and G5 remain NOT AUTHORIZED." The authoritative decision state is hereby normalized to **binding**: this supersedes §10.80's pending-state correction — the confirming record §10.80 requested now exists — and is consistent with §10.79's original approval record. Decision content is unchanged everywhere. Normalized in V0.3 §8 (plus the §3/§5/§9 status phrases), Taskbook V0.9 §4.1, and this ledger; §10.79/§10.80 are retained verbatim as history, with this latest entry authoritative per the ledger convention.

### Gate status

G3 design V0.3 **DELIVERED / READY FOR TARGETED RE-REVIEW of the corrections only** (per the second review's §13 recommendation; the second review's verification of the uncorrected remainder carries over). G3 implementation, G4 and G5 remain **NOT AUTHORIZED**. PR #125 remains OPEN; nothing authorizes merging it.

### Change boundary

Docs-only: the four new `docs/map-engine/` files above plus this §10.81. V0.1, V0.2, Taskbook V0.8 and all prior entries preserved byte-for-byte. No production or test source, dependency, project, Renderer/Binding/Coordinator, persistence or schema change.


## 10.82 PRA-03 G3 V0.3 design accepted and integrated; implementation task prepared — 2026-12-16

The product owner explicitly approved acceptance of G3 Hit-Testing Design V0.3 and authorized merging PR #125. PR #125 was marked Ready for review and merged into `master` using the merge method.

- **Accepted design:** `docs/map-engine/PRA-03-G3-HIT-TESTING-DESIGN-v0.3.md`.
- **Independent review:** `docs/map-engine/PRA-03-G3-HIT-TESTING-V0.3-TARGETED-INDEPENDENT-REVIEW-RESULT.md` — PASS. R2-01/R2-02 and N2/N5/N9 arithmetic corrections were independently verified; D-1/D-2/D-3 were confirmed consistent with the product-owner decision record.
- **PR:** [#125](https://github.com/luqizheng/worldview/pull/125), reviewed head `4075e11f707cbbd9e1fa517617733eaff0834402`; merged commit **`8aae8dbf43b75d0d5bd617f14da4abfb43c4fa86`**. Post-merge API verification confirmed `closed` and `merged=true`.
- **Exact-head CI:** run `49716951485` on reviewed head `4075e11f`; Windows Debug and Release both succeeded. No macOS claim is made; macOS remains deferred until after V1.0.

### Non-blocking review follow-ups

The targeted review recorded four P3 precision findings. They do not reopen design acceptance and are carried into the implementation task:

1. **N-01 — catastrophic cancellation:** Domain A must not rely on final projected `|c|` alone; implementation must bound actual transform operands/intermediates and fail closed when the applicable bound cannot be established.
2. **N-02 — marker radius:** include both Point radius `r` and stroke width `w` in converted-length error accounting and Domain B constraints.
3. **N-03 — printed inequality:** use the corrected binary64 contribution `4u64 × 2^22.2 ≈ 2.18×10^-9 ≈ 2^-28.8`; the earlier printed `< 2^-30` is false.
4. **N-04 — radius underflow:** include a renderer pixel fixture for positive map-space fill radius narrowing to device radius 0.0; this does not redefine map-space hit semantics.

### Current gate and next work

**G3 design V0.3: APPROVED / ACCEPTED / INTEGRATED.** This acceptance and merge do not authorize implementation.

A docs-only preparation branch records:
- `docs/map-engine/PRA-03-IMPLEMENTATION-TASKBOOK-v1.0.md`: current gate ledger, accepted semantics and N-01…N-04 handling.
- `docs/map-engine/PRA-03-G3-IMPLEMENTATION-TASK-v0.1.md`: implementation scope, serial phases, API/file boundary, independent-oracle/test requirements, acceptance criteria and stop conditions.

**G3 implementation: PREPARED / NOT AUTHORIZED.** The implementation task requires a separate explicit product-owner authorization naming `PRA-03 G3 Implementation Task V0.1` before any production or test source change. G4 and G5 remain **NOT AUTHORIZED**.

All PRA-03 work remains serial. Windows Debug/Release are mandatory for implementation; macOS remains deferred until after V1.0. No new GIS/dependency/infrastructure, persistence/schema, generalized concurrency, broad UI, G4 snapping or G5 renderer culling is admitted.

### Change boundary

The follow-up preparation changes documentation only: this §10.82 plus Taskbook V1.0 and G3 Implementation Task V0.1. No production or test source is changed. The preparation branch is not merged by this ledger entry; its PR must be reviewed and integrated separately.


## 10.83 PRA-03 G3 implementation preparation integrated — 2026-12-16

PR #126 has been reviewed, marked Ready for review, and merged into `master`. This integrates the documentation-only G3 implementation preparation; it does **not** authorize implementation.

- **PR:** [#126](https://github.com/luqizheng/worldview/pull/126)
- **Reviewed head:** `cd42f95eeb4fe2e4b0f82a6ea93fc12b5b8dbf13`
- **Merge commit:** **`ee7e04f8dd4db823c38e9a6ec532f92dea773166`**
- **Post-merge verification:** GitHub reports PR #126 `closed`, `merged=true`, merged at `2026-12-16T05:13:52Z`.
- **Exact-head CI:** workflow run `49722643034` on the reviewed head completed successfully; both Windows Debug and Release jobs succeeded.
- **Diff:** 3 documentation files; 385 additions, 0 deletions. No production source, test source, dependency, project, schema or migration changes.

### Integrated artifacts

- `docs/map-engine/PRA-03-IMPLEMENTATION-TASKBOOK-v1.0.md` — current PRA-03 gate ledger and accepted G3 design semantics.
- `docs/map-engine/PRA-03-G3-IMPLEMENTATION-TASK-v0.1.md` — prepared G3 implementation scope, serial phases, file boundary, numerical safeguards, test obligations, stop conditions and acceptance criteria.
- `plan.md §10.82` — G3 V0.3 design acceptance and PR #125 merge record.

This §10.83 supersedes the delivery-time statement in §10.82 that the preparation PR was still unmerged. §10.82 is retained as the accurate record of the state when it was authored.

### Current authorization gate

- **G3 design V0.3:** APPROVED / ACCEPTED / INTEGRATED (PR #125).
- **G3 implementation task V0.1:** PREPARED / INTEGRATED / **NOT AUTHORIZED** (PR #126).
- **G4 and G5:** **NOT AUTHORIZED**.

The product owner must separately and explicitly authorize `PRA-03 G3 Implementation Task V0.1` before any production or test source changes. PR #126's merge only integrates the plan and task definition; it is not implementation authorization. The implementation task must first revalidate the then-current master source baseline, even though its preparation baseline is PR #125's merge SHA.


## 10.84 PRA-03 G3 Implementation Task V0.1 — authorized and executing on `impl/pra-03-g3-hit-testing-v0.1` — 2026-12-16

The product owner explicitly authorized execution of **PRA-03 G3 Implementation Task V0.1** (G3 only; G4/G5 remain NOT AUTHORIZED). Implementation branch `impl/pra-03-g3-hit-testing-v0.1` was created from `origin/master` @ `f00fc9cbedf2eb1d879a0aa218f784285ceb08f3` (re-fetched and confirmed; CI run `49724760509` on that exact head completed with conclusion `success` before implementation began). Living implementation report: `docs/map-engine/PRA-03-G3-IMPLEMENTATION-REPORT-v0.1.md`.

### Phase status (serial, per implementation task §6)

- **P0 baseline/preflight — COMPLETE.** Remote master re-fetched and recorded (`f00fc9cb`); pre-CI verified final-success; worktree clean on tracked files; Windows Debug baseline 1846/1846 pass and Windows Release baseline 1842/1842 pass run locally (exit 0); every G3-relevant seam (`MapSceneRenderer`, `ViewportTransform`, `DevicePixel`, `SceneContentModel`, `SceneItems`, `SceneLayers`, `SceneSnapshot`, `SnapshotSpatialIndex`, `ViewportQueryRegion`, `MapViewportBinding.CaptureFrame`) re-read from current source and confirmed consistent with V0.3's normative facts. No prohibited seam requires modification.
- **P1 independent test oracle — COMPLETE.** Test-side exact-arithmetic engine (`ExactDouble`, BigInteger binary rationals) and the four §12.1 oracles (exact-rational EvenOdd parity with the different lower-inclusive/explicit-x-intersection formulation; exact clamp point–segment distance with brute-force sampling cross-check; exact circle footprint; broad-phase-ignoring enumeration + renderer-paint-order keys) plus shared fixtures and **20 oracle self-check tests, all passing** (Presentation.Tests: 229/229 green including the new files). No production source touched. Oracle self-checks demonstrated before production evaluator tests, per the task's serial-phase requirement.
- **P2 Presentation geometry core — COMPLETE.** Five production files under `Scene/HitTesting/` (enums/result envelope/evidence+candidate/§10.2 numeric core/evaluator) implementing V0.3 §2 footprints and §4 numerical safety; `SceneHitScreenPosition` is the Presentation-owned screen-position value (V0.1 §4.3 recommendation; `ViewportLogicalPixel` not widened); 54 evaluator tests green with all expectations computed by the P1 oracles. N-03 discipline held (no false inequality reproduced).
- **P3 candidate aggregation and deterministic ranking — COMPLETE.** `SceneHitRanking` (§4.3 propagation + §3 strict total order with R2-04 stable-sort rule, materialized Rank); 13 ranking/aggregation tests green; keys 4/5 (footprint distance, ItemId ordinal) are pinned at comparator level because snapshot-backed distinct items always own distinct paint slots — recorded in the implementation report.
- **P4 Desktop frame-bound orchestration — COMPLETE.** `Rendering/ViewportHitTest` (internal): D-3 A′ capture-at-event entry through `CaptureFrame`; renderer-mirroring frame guards (incl. demo-frame `InvalidFrameFields`); D-1 logical-pixel tolerance (zoom-stable, never multiplied by RenderScaling); §10.1 transformable-window guard over all eligible items (N5/N8, first-offender diagnostic); G2 index consumed as-is with FIX-01 fail-open; N-01/N-02 candidate-completeness safeguard over items outside the broad-phase set (beyond-Domain-A fixture fail-closed); 17 frame tests green (Desktop.Tests 248/248, Presentation.Tests 297/297). N7 erratum disposition recorded (binary64 absorbs MaxValue+6; intent pinned with an overflowing tolerance).
- **P5 integration verification — COMPLETE.** N1–N9 vectors (evaluator/core level; query level in P4 tests), 900-case fixed-seed production-vs-oracle corpora (zero divergence), renderer pixel cross-checks incl. the Skia hairline fixture and the N-04 radius-underflow fixture, the 252-case DevicePixel ↔ Presentation-mirror equivalence matrix, and Oracle-4 full-enumeration ranking integration through the real ViewportHitTest. Two production defects were caught by the regression pins and fixed (subnormal-square underflow in the scaled distance; NaN propagation through the projection clamp and the min accumulation — both now fail closed per §4.2). Suites on this HEAD: Presentation.Tests 318/318, Desktop.Tests 508/508 (Debug).
- **P6 final acceptance — COMPLETE.** Full-solution Windows suites green on the exact implementation HEAD (Debug 2232/2232, Release 2228/2228, exit 0) and re-run green on the post-review-fix tree (Debug 2235/2235, Release 2231/2231, exit 0 — +3 = the F-02 pixel fixtures); fresh-eyes independent review **PASS-with-notes** (13/13 acceptance criteria, zero blocking findings; F-01…F-08 all dispositioned — fixes applied and implementer-verified, records completed; the review session's read-only mandate deviation, its two factual slips, and the F-07 analytic-bound correction are documented in the implementation report §9 process note). Records: implementation report `PRA-03-G3-IMPLEMENTATION-REPORT-v0.1.md` (§8 suites, §9 review + process note, §10 post-fix verification + CI/PR record, §11 limitations/errata), independent review `PRA-03-G3-IMPLEMENTATION-INDEPENDENT-REVIEW-v0.1.md`, Taskbook V1.1 (gate ledger: G3 implementation EXECUTED / PENDING PRODUCT-OWNER INTEGRATION). Design-text errata (N4/N7) recorded for a product-owner errata pass — no contract semantics changed. Branch pushed; the integration PR is recorded in the implementation report §10; the implementer does not merge. **G4 and G5 remain NOT AUTHORIZED.**

### Authorization gate (current)

- **G3 design V0.3:** APPROVED / ACCEPTED / INTEGRATED (PR #125).
- **G3 implementation task V0.1:** **AUTHORIZED / EXECUTING** on `impl/pra-03-g3-hit-testing-v0.1` (serial P0–P6; prohibited seams unchanged).
- **G4 and G5:** **NOT AUTHORIZED.**

## 10.85 PRA-03 G3 implementation — final delivery state — 2026-12-16

This section is the **final delivery record**. §10.84 above remains the execution-period (phase-by-phase) record and is not rewritten. Taskbook revision: `docs/map-engine/PRA-03-IMPLEMENTATION-TASKBOOK-v1.2.md` (V1.1 retained unchanged as the execution-period ledger).

- **Final implementation tree:** `14c73543347e7727f95acf1c61cbfe753f7549d5` (short `14c73543`) on `impl/pra-03-g3-hit-testing-v0.1`, base `master` @ `f00fc9cbedf2eb1d879a0aa218f784285ceb08f3`. `git diff --name-status f00fc9cb 14c73543` = **23 files: 22 added (7 Presentation/Desktop production files — 6 new `Presentation/Scene/HitTesting/` files + internal `Desktop/Rendering/ViewportHitTest.cs`; 12 test files; 3 new docs) + 1 modified (`plan.md`)**. Prohibited seams (`MapSceneRenderer`, `MapViewportBinding`, `MapViewportControl`, `SnapshotSpatialIndex`, `ViewportQueryRegion`, formal geometry types, Domain/Application code, persistence/schema) are **zero-change**, verified from the diff name list.
- **Final local verification (on the final tree itself, not an older HEAD):** Windows Debug **2235/2235** and Windows Release **2231/2231**, both exit 0. The independent review's own test evidence remains bound to its original head `dc220fd411e0418130ac2c2b7c04bf97524bb7b9` (Debug 2232/2232, Release 2228/2228, exit 0) — the implementer's final-tree runs do not substitute it.
- **Post-review fix delta:** `git diff --name-status 7feeaf46 14c73543` = one numeric test file (F-07 analytic bound, `SceneHitTestNumericExtremeTests.cs`) + four doc files — **numeric tests and docs only, zero production code**. The PASS-with-notes review stands; a full production-code re-review is not restarted. **Fix-delta independent re-review (2026-12-16): PASS-with-notes** — second fresh-eyes reviewer (read-only) re-derived R-1…R-5, zero production code, two P3 comment errata accepted-as-recorded (review report §5; implementation report §10.1).
- **Branch tip at closure:** `0bceff3c` plus the docs-only closure-record commit — **docs-only after `14c73543`**; the production/test code tree is byte-identical to the final tree.
- **PR: NOT CREATED.** No PR exists for the branch (checked via the read API, 2026-12-16). PR creation and CI triggering are access-gated for the workspace's fine-grained PAT (GraphQL `createPullRequest`, REST `POST /repos/…/pulls`, `workflow_dispatch` — all HTTP 403, verified live 2026-12-16; push works). **Product-owner action:** open the PR from `https://github.com/luqizheng/worldview/compare/master...impl/pra-03-g3-hit-testing-v0.1` (browser session); prepared description committed at `docs/map-engine/PRA-03-G3-PR-DESCRIPTION-v0.1.md`.
- **Final PR CI: PENDING.** The `pull_request` workflow (base `master` is in its trigger list) runs on the PR head once the product owner creates the PR; its run ID / job results are appended to the implementation report §10 at that point. The local full suites above are the recorded correctness evidence; local verification and GitHub CI are recorded as distinct evidence classes.
- **Integration (merge): PENDING PRODUCT-OWNER DECISION.** The implementer does not merge.
- **G4 (snapping) and G5 (production-renderer culling): NOT AUTHORIZED** and not started. No G3 design-semantics change, unrelated refactor, new dependency or concurrency facility is introduced by this closure (records only).


## 10.86 PRA-03 G3 implementation integrated — PR #128 merged — 2026-12-16

PR #128 has been merged into `master` after exact-head Windows CI verification. This entry supersedes the pending PR/CI/integration statements in §10.85 and Taskbook V1.2; those records are retained unchanged as the accurate pre-merge delivery snapshot.

- **PR:** [#128](https://github.com/luqizheng/worldview/pull/128), title `feat(map-engine): implement PRA-03 G3 hit testing`.
- **Reviewed/CI head:** `b224db2d8e9bbe618c8f02010df883e2249d308f`.
- **Exact-head GitHub Actions:** run [49750673519](https://github.com/luqizheng/worldview/actions/runs/49750673519); `windows-latest / Debug` **completed / success**, `windows-latest / Release` **completed / success**. Both check runs reference the exact PR head above.
- **Merge commit:** `c37f5cbedf9c8160a3b24f707519de1a163ba810`; GitHub post-merge API confirms PR state `closed`, `merged=true`, merged at `2026-12-16T08:18:32Z`.
- **Master post-merge CI:** workflow run [49751945250](https://github.com/luqizheng/worldview/actions/runs/49751945250) was observed in progress immediately after merge; its final result must be checked before treating the post-merge master run as green.
- **G3 implementation:** **INTEGRATED / COMPLETE**. Final implementation tree and local evidence remain as recorded in §10.85 (Debug 2235/2235; Release 2231/2231).
- **G4 snapping and G5 renderer culling:** **NOT AUTHORIZED**; no work on either gate is started by this merge.
- **Open product-owner follow-up:** N4/N7 design-text errata remain recorded in the implementation report §11; they do not alter accepted V0.3 semantics or block G3 integration.

### Next-work gate

Before authorizing G4 or G5, perform a fresh read-only route/dependency audit against this merged master, including the PRA-03 route record (§10.77), current implementation seams, remaining renderer/interaction prerequisites, and the N4/N7 errata disposition. Recommend one next package and its exact scope; do not begin G4/G5 implementation until the product owner explicitly authorizes it.


## 10.87 PRA-03 post-G3 route audit — G4 design recommended, authorization pending — 2026-12-16

A read-only preflight was completed against the G3-integrated source baseline. Detailed evidence and the bounded recommendation are recorded in `docs/map-engine/PRA-03-G4-SNAP-PROPOSAL-PREFLIGHT-v0.1.md`.

- **Audited source baseline:** G3 merge commit `c37f5cbedf9c8160a3b24f707519de1a163ba810`. The subsequent master documentation commits through `3cd7c9415d664d1b16a5b7477d7fe34f1ecd1571` were verified by compare to change only documentation files; no production/test source drift was introduced by the ledger updates.
- **G3/GitHub CI:** PR #128 is merged. Exact PR-head run `49750673519` passed Windows Debug and Release on `b224db2d8e9bbe618c8f02010df883e2249d308f`. Post-merge master run `49751945250` was still in progress at preflight time and remains a separate verification gate.
- **Current UI boundary:** `ViewportHitTest` is internal and not wired to selection/snapping. `MapViewportControl` currently supports right-button pan and pointer-world-position reporting; G3/G4 gestures are not connected. `MapViewportBinding.CaptureFrame` supplies the immutable snapshot, viewport dimensions, RenderScaling, camera and generation required for frame-bound query work.
- **Contract boundary:** ME-06 Shared Interaction & Tool Contracts V0.3 governs active context, finite built-in tools, gesture lifecycle, query freshness, typed-intent routing, cancellation/recovery and keyboard/pointer accessibility. G4 must remain transient/proposal-only and cannot bypass formal Domain operations.
- **G3 is not G4:** G3 hit candidates describe painted-footprint hits and evidence; they do not by themselves encode nearest snap coordinates, segment parameters, snap-kind priority or proposal identity. G4 needs a dedicated proposal result/query and must not inherit G3's 6-logical-pixel hit tolerance/ranking as snap policy.
- **Recommended next package:** `WP-PRA03-G4-DESIGN` — design-only Snap Policy and Proposal Contract. Bounded initial candidate set: Point targets and nearest points on existing Line segments. Polygon vertex/boundary inclusion remains an explicit product decision; Bézier and other broader legacy snap proposals are excluded unless separately proven in-scope. Define snap kinds, priority/ties, separate logical-pixel tolerance, one-winner versus ranked-set behavior, no-candidate/Indeterminate behavior, proposal identity, source snapshot/content identity, viewport generation, policy version, staleness and ephemeral-only semantics, with independent analytic oracles.
- **Authorization:** G4 design and implementation remain **NOT AUTHORIZED** under the existing route record. G5 remains **NOT AUTHORIZED** and must not run in parallel. This audit authorizes no design authoring, implementation, UI wiring, Domain/persistence/schema change, new GIS dependency or generalized concurrency infrastructure.
- **Product-owner decision required:** explicitly authorize the G4 design work package before design authoring begins. G4 implementation will still require a separate authorization after design acceptance.


## 10.88 PRA-03 G4 + G5 combined design work package authorized — 2026-12-16

The product owner explicitly authorized one combined **design-only** work package, `WP-PRA03-G4-G5-DESIGN`. The package definition is `docs/map-engine/PRA-03-G4-G5-COMBINED-DESIGN-WORK-PACKAGE-v0.1.md` (commit `631811ea09a2f437e15b303bfbc9d594418f8b7c`).

- **Authorization:** G4 Snap Policy/Proposal design and G5 Renderer Culling design are both authorized within this single package. Work is serial: G4 design → G5 design → joint review. No concurrent work-package lanes.
- **G4 scope:** Point targets and nearest points on existing Line segments as the bounded baseline; Polygon vertex/boundary eligibility remains an explicit product-owner decision; no Bézier/legacy snap expansion by assumption. Define independent proposal model, logical-pixel tolerance, deterministic priority/ties, stale-frame rejection, ephemeral lifecycle and analytic oracle.
- **G5 scope:** source-verified production renderer integration point; G2 broad-phase use; conservative fail-open behavior; preservation of draw order/style/render semantics; indexed-versus-uncullled CPU pixel-equivalence oracle; representative fixtures and bounded performance method.
- **Joint boundary:** G4 proposal types/policies are not consumed by G5. G5 culling does not depend on snap policy. Shared immutable frame/snapshot identity may be reused only where source contracts prove equivalence.
- **Current master CI:** run `49752410948` for commit `c372b81696b4aa52e6d17b2bb1c4d7b2ba9b2173` completed with conclusion **success**.
- **Implementation:** G4 and G5 implementation remain **NOT AUTHORIZED** and require separate explicit authorization after design acceptance. No UI wiring, Domain/persistence/schema changes, new GIS dependency or generalized concurrency infrastructure is authorized.
- **Source validation:** the combined design document is a bounded design baseline. Exact current source paths/lines for renderer integration, painted-footprint bounds, G2 Entry invariants and ME-06 lifecycle must be recorded before design acceptance; assumptions are not treated as verified facts.



### 10.88 execution record — authorization documents committed

- Combined design work package: `docs/map-engine/PRA-03-G4-G5-COMBINED-DESIGN-WORK-PACKAGE-v0.1.md`, commit `631811ea09a2f437e15b303bfbc9d594418f8b7c`.
- Taskbook V1.4 authorization update: `docs/map-engine/PRA-03-IMPLEMENTATION-TASKBOOK-v1.4.md`, commit `8dedf7e86411dfec8513f1a53f18fc0f7ba6b445`. V1.3 remains unchanged as the previous historical snapshot.
- Root plan authorization ledger commit: `5f24d4cb9dfa4e338e0895a25cce43aade322ef2`.
- These are documentation-only changes. No source code, tests, renderer, interaction, Domain or persistence files were changed.
- The current design package is admitted but **not yet design-accepted**. Exact source validation and independent review remain required before closing the design package.


## 10.89 PRA-03 G4 design draft V0.1 — 2026-12-16

Under the authorized combined design package, the G4 Snap Policy and Proposal Contract V0.1 draft has been created:
- `docs/map-engine/PRA-03-G4-SNAP-POLICY-PROPOSAL-CONTRACT-v0.1.md`, commit `57b03c3b566cf5ecde0e3d00445b4407b18a2257`.
- Draft baseline: Point targets + nearest points on existing Line segments; dedicated proposal result; one deterministic winner; exact-frame/source identity; logical-pixel tolerance; deterministic distance/kind/identity ranking; stale rejection; ephemeral-only lifecycle; independent analytic oracle.
- Proposed product default is 8 logical pixels, explicitly **not accepted** and not hard-coded. The design recommends Point over Line only as an equal-distance tie-break; distance remains primary.
- **Product decision pending:** Polygon snapping (exclude / vertices / boundaries / both). Recommendation is exclude Polygon snapping from G4 V1.
- **Source validation blocked:** this repository's README describes it as the documentation baseline, and implementation source paths referenced by the G3 report are not available at the expected root paths. The draft therefore does not claim live-source verification. Exact implementation repository/path/commit must be identified before G4 design acceptance.
- G4 design is **DRAFT / NOT ACCEPTED**. G5 design has not started; the combined package remains in serial order. G4/G5 implementation remain **NOT AUTHORIZED**.


### 10.89 execution record — G4 draft and Taskbook V1.5

- Combined work-package execution update: `PRA-03-G4-G5-COMBINED-DESIGN-WORK-PACKAGE-v0.1.md` updated, commit `af2abb43835c1b3575e9c5ce3933a7465bb6689c`.
- Taskbook V1.5 created: `PRA-03-IMPLEMENTATION-TASKBOOK-v1.5.md`, commit `890db20a41c20b148ad9acd680b2ae6cd5b9470f`; V1.4 retained unchanged.
- All changes are documentation-only. No implementation, tests, UI wiring, Domain or persistence changes.



## 10.90 PRA-03 G4 live-source validation correction — 2026-12-16

The source-validation blocker recorded in §10.89 is resolved. The earlier conclusion that `luqizheng/worldview` contained only documentation was incorrect: the root README describes the documentation baseline, while the C# solution and implementation source are present under the `WorldView/` subdirectory. This entry supersedes only the source-unavailable statement in §10.89; the historical draft record remains unchanged.

- **Audited source baseline:** master `e3f6c7bcaf3481e1812dc93756f77f955a040f5f`.
- **G4 source audit:** `docs/map-engine/PRA-03-G4-SOURCE-VALIDATION-ADDENDUM-v0.1.md`, commit `ea983ca9b4a7e10f055a5542f7cbee039bba5454`.
- **G4 source-verified draft:** `docs/map-engine/PRA-03-G4-SNAP-POLICY-PROPOSAL-CONTRACT-v0.2.md`, commit `057a8efab960851ff28a4beb200d20b3984361e4`. V0.1 remains unchanged as the earlier blocked draft.
- Verified G2 `SnapshotSpatialIndex` exact snapshot-reference binding, `ContentIdentity` validation, MapGeometry formal-content eligibility, non-empty `RenderBounds`, inclusive AABB query and current-snapshot fail-open extraction.
- Verified actual `ScenePointItem` and `SceneLineItem` geometry representation, immutable Polyline parts, stable item identity and segment identity as part index + segment index.
- Verified `MapViewportBinding.CaptureFrame` captures snapshot reference, logical dimensions, RenderScaling, camera and viewport generation together; `ViewportTransform` uses logical pixels and excludes DPI.
- Current `SceneLayer` has no visibility/editability flag. G4 V1 eligibility is therefore MapGeometry formal content filtered to Point/Line; no unimplemented visibility system is assumed.
- ME-06 V0.3 defines active tool/session identity and cancellation/freshness rules, but the current `MapViewportControl` only implements right-button pan. G4 remains an engine-level proposal query; the future interaction consumer owns the session token and cancellation lifecycle.
- **G4 status:** source validation PASS with boundaries recorded; design remains DRAFT / NOT ACCEPTED pending Polygon snapping decision and independent review.
- **Next serial step:** proceed to G5 renderer-culling design after G4 source validation. Joint review follows G5. G4/G5 implementation remains NOT AUTHORIZED and requires separate explicit authorization.
- **Taskbook:** V1.6 records this correction; V1.5 and earlier snapshots remain unchanged.
- **Scope:** documentation-only. No production source, tests, UI wiring, Domain, persistence or schema changes.



## 10.91 PRA-03 G5 renderer-culling design draft — 2026-12-16

Under the authorized combined design-only package, G5 source inspection and the V0.1 Renderer Culling Contract draft are complete.

- **G5 draft:** `docs/map-engine/PRA-03-G5-RENDERER-CULLING-CONTRACT-v0.1.md`, commit `bc343dca58595ed22d70a45c6e74e226693f002f`.
- **Audited source baseline:** `e3f6c7bcaf3481e1812dc93756f77f955a040f5f`; source paths are in the same repository under `WorldView/src/`.
- **Integration point:** `WorldView/src/WorldView.Desktop/Rendering/MapSceneRenderer.cs`, `DrawSnapshotContent` after existing frame guards/transform and before existing type-major draw passes.
- **G2 reuse:** `ViewportQueryRegion.SelectVisibleCandidates` already implements conservative four-corner map bounds, one-device-pixel AA guard, inclusive RenderBounds query and fail-open candidate extraction. It is not currently connected to production rendering.
- **Render semantics:** existing Polygon → Line → Point type-major draw passes, layer/order/item traversal, fill rules, stroke caps/joins, marker geometry, AA and device-pixel conversion are source-verified. Culling must filter the existing ordered stream and never draw in index order.
- **Bounds:** current RenderBounds includes Point marker/stroke, Line stroke and Polygon stroke margins; the exact CPU pixel-equivalence oracle remains mandatory.
- **G2 Entry invariant:** public Entry constructor cannot inject entries into the index's private immutable array; disposition is non-blocking P3.
- **Open G5 design review:** no index is currently carried by ViewportFrameInput or owned by MapViewportBinding/Renderer. The draft recommends one derived immutable SnapshotSpatialIndex per SceneSnapshot, built once and reused, not rebuilt per frame. Independent review must assess assembly-thread behavior, construction cost and retained memory.
- **G5 status:** DRAFT / NOT ACCEPTED pending independent review and index-ownership/performance disposition.
- **G4 status:** source-verified DRAFT / NOT ACCEPTED pending Polygon snapping eligibility decision and independent review.
- **Next:** joint G4/G5 design review, after resolving the G4 product decision and G5 index-ownership question. G4/G5 implementation remains NOT AUTHORIZED and requires separate explicit authorizations.
- **Taskbook:** V1.7 records G5 draft state; V1.6 and earlier snapshots remain unchanged.
- **Scope:** documentation-only. No production source, tests, UI, Domain, persistence or schema changes.


## 10.92 G5 independent design review — 2026-12-16

- G5 independent design review: `docs/map-engine/PRA-03-G5-DESIGN-INDEPENDENT-REVIEW-v0.1.md`, commit `3d13508434f2acd271ea0e8d21e04ae7027333dd`.
- Review result: **CONDITIONAL PASS** for renderer integration, draw-order preservation, frame lifecycle and fail-open semantics; G5 design is **NOT ACCEPTED**.
- Required amendment G5-REV-01: `SceneContentItem` overrides equality by type + ItemId + ContentFingerprint. The culling membership set must therefore use explicit reference equality (`ReferenceEqualityComparer.Instance` or equivalent), never default equality.
- Required amendment G5-REV-02: expand exact-pixel fixtures to large finite coordinates/camera cancellation, adjacent ULP boundaries, guard smaller than coordinate ULP, extreme finite zoom/RenderScaling and geometry immediately around viewport edges. Unsafe numeric cases must fail open.
- Open P2 G5-REV-03: snapshot-scoped index ownership is not proven. `SceneSnapshot` currently has a synchronous internal constructor that performs copying and aggregation; eager index construction there may add O(N log N) work to a synchronous/UI path. Trace actual assembly/publication execution context and measure index build cost/retained memory before selecting ownership. No per-frame build, first-render lazy build, global cache or persistent index.
- Amended G5 draft: `PRA-03-G5-RENDERER-CULLING-CONTRACT-v0.2.md`, commit `95c7bd312de60d95c46d9285d6a2f840333feefe`. V0.1 remains unchanged as review history.
- G2 Entry-construction note remains non-blocking P3.
- G4 Polygon snapping eligibility remains a product-owner decision. Joint G4/G5 boundary review is not yet complete.
- G4/G5 implementation, UI wiring, Domain/persistence/schema changes and new dependencies remain **NOT AUTHORIZED**.
- This review/update is documentation-only. No production source or tests were changed or run.


## 10.93 G5 index ownership resolution — 2026-12-16

- Source-path addendum: `PRA-03-G5-SNAPSHOT-INDEX-OWNERSHIP-ADDENDUM-v0.1.md`, commit `516f6856a9c095475b161855433d519c6143882b`.
- Traced the production SCID/2 path: Desktop preparation suspends at `Task.Yield()`; the coordinator awaits with `ConfigureAwait(false)`; final assembly and `SceneSnapshot` construction occur on that continuation. The current synchronous blank-scene path contains no formal MapGeometry items.
- Selected G5 design owner: one eager immutable `SnapshotSpatialIndex` per `SceneSnapshot`, constructed once after snapshot identity/layers are assigned and before publication. Renderer reads it from the exact captured snapshot. No lazy first-render build, per-frame rebuild, global/per-viewport cache or persistence.
- G5 contract V0.3: `PRA-03-G5-RENDERER-CULLING-CONTRACT-v0.3.md`, commit `c73310460efa4d5b87495d474f77e3ce26384e5f`.
- Review resolution: `PRA-03-G5-DESIGN-REVIEW-RESOLUTION-v0.1.md`, commit `72948063c5c6d7883d980f876807e476b01f18b9`. G5-REV-01/02 corrections and G5-REV-03 source-path/owner are dispositioned; no unresolved P0/P1/P2 design findings remain.
- Empirical index construction duration, allocation/memory and publication latency were not measured. These are mandatory G5 implementation acceptance evidence, before the feature is shippable.
- G5 is ready for the combined G4/G5 boundary review, but is not independently accepted until that joint gate completes. G4 Polygon eligibility remains a product-owner decision.
- G4/G5 implementation remains **NOT AUTHORIZED**. Documentation-only; no production source or tests changed or ran.


## 10.94 G4 independent design review — 2026-12-16

- G4 independent review: `PRA-03-G4-DESIGN-INDEPENDENT-REVIEW-v0.1.md`, commit `00b9903114943c3be655b59f277f305e0784f7cd`.
- Review result: conditional pass; two P2 corrections were required:
  - G4-REV-01: specify a pointer-centered broad-phase query region, not only the viewport-visible region.
  - G4-REV-02: select a deterministic numerical ranking contract, including exact computed-value tie behavior and no epsilon.
  - G4-REV-03: proposal identity canonical encoding was a P3 clarification.
- G4 contract V0.3: `PRA-03-G4-SNAP-POLICY-PROPOSAL-CONTRACT-v0.3.md`, commit `981e230ae55e312d3634995ec2106b4daae6dbf8`. It defines pointer-centered map-space bounds using logical tolerance / captured zoom, outward rounding/fail-open, binary64 ranking semantics, adversarial oracle fixtures and canonical ephemeral identity encoding.
- Review resolution: `PRA-03-G4-DESIGN-REVIEW-RESOLUTION-v0.1.md`, commit `31bda0e7e6040fe7d03080e30844bfe0f7748e42`. No unresolved G4 P0/P1/P2 design findings remain.
- **Polygon snapping remains a product-owner decision**: exclude both, include vertices only, include boundaries only, or include both. No option has been assumed or implemented in the contract.
- G5 contract V0.3 is design-ready; joint G4/G5 boundary review is pending until Polygon scope is decided.
- G4/G5 implementation remains **NOT AUTHORIZED**. Documentation-only; no production source or tests changed or ran.


## 10.95 G4/G5 joint design acceptance — 2026-12-16

- Product decision: **G4 V1 supports Point and Line snap targets only; Polygon vertices and Polygon boundaries are excluded.** Polygon remains fully rendered and included in G5 culling.
- G4 contract V0.4: `docs/map-engine/PRA-03-G4-SNAP-POLICY-PROPOSAL-CONTRACT-v0.4.md`, current commit `346e933273ccc320675203f1b89ca206c45d75d3`. This supersedes V0.3; the corrected contract explicitly specifies the pointer-centered broad-phase AABB, `toleranceLogicalPixels / frame.Zoom` conversion (RenderScaling excluded), conservative outward rounding/all-eligible fallback, deterministic binary64 logical-pixel ranking, tie rules, independent high-precision oracle requirements and the frozen Point/Line-only scope. V0.3 did not fully contain the prior review amendments and remains historical.
- G4 review resolution V0.2: `PRA-03-G4-DESIGN-REVIEW-RESOLUTION-v0.2.md`, commit `57c6411116a2ba3d053bcbe81d7eabb79e84de6f`. G4-REV-01/02 are resolved in V0.4; G4-REV-03 canonical identity is recorded.
- G5 contract V0.3: `docs/map-engine/PRA-03-G5-RENDERER-CULLING-CONTRACT-v0.3.md`, current commit `c2e2bf33dbc791eaa4e3313436494e9e9f502049`.
- G5 review resolution V0.2: `PRA-03-G5-DESIGN-REVIEW-RESOLUTION-v0.2.md`, commit `e97ee04fcf6411b3aafd199e93869a44ea27759b`. Snapshot-owned eager index is the selected design; empirical construction duration, retained memory/allocation and publication latency remain mandatory implementation acceptance evidence, as does exact full-surface CPU pixel equivalence and fail-open verification.
- Joint boundary review: `PRA-03-G4-G5-JOINT-BOUNDARY-REVIEW-v0.1.md`, commit `79bd3a6b94b570320bf3f9fc0d62f8232783d516` — **PASS**. G4 and G5 share only immutable snapshot identity and the snapshot-owned G2 index. Their query regions, candidate filters, result types, tolerances, ranking/failure semantics and consumers remain independent. No G4 proposal is consumed by G5; no G5 culling output is consumed by G4.
- Combined G4/G5 design package: **COMPLETE / ACCEPTED**. G4 and G5 are accepted at design level.
- Implementation gates remain separate: **G4 implementation NOT AUTHORIZED; G5 implementation NOT AUTHORIZED**. Serial implementation order remains G4 implementation/review before G5 implementation. No production source or tests changed or ran in this design-acceptance sequence.


## 10.96 PRA-03 G4 V1 implementation delivered — 2026-12-16

The product owner's G4 V1 implementation authorization (work order citing "已获得产品负责人对 G4 V1 实现的明确授权") was executed serially through P0–P6. Living implementation report: `docs/map-engine/PRA-03-G4-IMPLEMENTATION-REPORT-v0.1.md`.

- **Preflight:** branch `impl/pra-03-g4-snap-policy-v0.1` created from `origin/master` @ `b5759e915f522f54ac0b090f61f0950363b5a19a` (G3 PR #128 merge `c37f5cbe` verified ancestor). Baselines on the exact base: Windows Debug **2235/2235** and Release **2231/2231**, both exit 0. Source seams re-read directly; no conflict with contract V0.4.
- **Implementation (commits `4c0deebc` production core → `4d1f5982` tests + two test-brought-up production refinements):** 23 files, **all new — zero modifications to pre-existing files** (`git diff --name-status b5759e91 4d1f5982`: no `M`). Engine fully in Presentation `Scene/Snapping/` (12 files: kinds/policy/scalars/candidate/failure/proposal/result/geometry-mirrors/evaluator/completeness-proof/query core) + Desktop frame adapter `ViewportSnapQuery` (D-3 A′ capture, renderer-mirroring guards, RenderScaling never read). No csproj/dependency change; no Domain/persistence/UI-gesture/G5 files touched.
- **Contract semantics:** binary64 logical-pixel distance ranking (§5), no epsilon, Point-before-Line then ItemId-ordinal then part/segment tiebreaks; canonical identity encoding with −0 normalization (G4-REV-03); full §7 freshness fields on proposal + envelope; Polygon never a candidate (§10); zero-length segments stay Line candidates with exact t=0/t=1 endpoint behavior; `InvalidRequest` as documented `ArgumentException`; toleranceMap overflow ⇒ all-eligible fallback (§8.5), not Indeterminate. Recorded implementation interpretation (report §4.2/§8.1): narrow-phase evaluation set = box-overlap ∪ not-provably-excluded — a provably complete superset of the broad-phase result set, making "never a false NoCandidate from truncation" constructive; the mandated G2 pointer-centered inclusive query is still executed and separately completeness-tested.
- **Independent oracle:** exact-rational test oracle (no production evaluator/broad-phase/numeric-helper calls; division-free dyadic-ratio segment ordering; own inclusive-overlap predicate), self-checked before any production test; full §9 matrix incl. fixed-seed corpus (240 cases, seed 20261216001) with production=analytic agreement, permutation invariance, and broad-phase completeness against a test-locally constructed §8 box. **No unacceptable winner reversal or tolerance misclassification observed; no contract amendment trigger fired.**
- **Final full suites on the exact implementation HEAD `4d1f5982b2e36b9632e1c0472fc9265dfaf1d4d3`:** Windows Debug **2353/2353** and Release **2349/2349**, both exit 0 (+118/+118 vs the G4 baseline; 4 Debug-only fault-injection delta unchanged). Branch pushed; **PR not created** (workspace token access-gated, 403 verified in G3); the product owner opens the PR via the compare URL `https://github.com/luqizheng/worldview/compare/master...impl/pra-03-g4-snap-policy-v0.1`, and the `pull_request` CI run ID should be appended to the implementation report afterwards.
- **Gate status:** G4 implementation **DELIVERED / PENDING INDEPENDENT REVIEW AND PRODUCT-OWNER INTEGRATION**. The implementer does not merge. **G5 remains NOT AUTHORIZED** (serial order: G4 review/integration precedes G5 implementation).

## 10.97 PRA-03 G4 V1 independent-review remediation and integration — 2026-12-16

The independent G4 implementation review (`docs/map-engine/PRA-03-G4-IMPLEMENTATION-INDEPENDENT-REVIEW-v0.1.md`, branch `review/pra-03-g4-v1-independent-review`, findings G4-IR-01…05, disposition **BLOCKED / CHANGES REQUIRED**) was remediated in one authorized batch per `docs/map-engine/PRA-03-G4-INDEPENDENT-REVIEW-REMEDIATION-TASK-v0.1.md`. Living implementation report §10 carries the full R1–R5 mapping.

- **Remediation code/test HEAD:** `445d099e6fca80a4483a095cc7a445104f507428`; one code+test commit: 8 G4 production files modified, 1 new production file (`SceneSnapExact.cs`), 5 new test files; no files outside the G4 file plan; no `.csproj`/`.sln`, dependency, Domain, persistence, UI-gesture or G5 change.
- **R1–R5:** signed-camera cancellation removed from the completeness bound with fail-open behavior; exact dyadic certification returns Indeterminate on binary64/exact disagreement; policy validation precedes all Desktop adapter early returns; subnormal line projection is exponent-safe; G2 broad-phase results participate in evaluation-set construction with identity/overlap checks and fail-open fallback.
- **Verification reported by implementer:** exact HEAD `445d099e`, Windows Debug **2397/2397** and Release **2393/2393**, both exit 0. Red-first remediation evidence: 15 expected failures against the reviewed code, all green after fixes.
- **Second independent source review:** `docs/map-engine/PRA-03-G4-REMEDIATION-SECOND-INDEPENDENT-REVIEW-v0.1.md`, branch `review/pra-03-g4-v1-second-independent-review`, commit `fa453f63933dabf4730467a1aac14e1052bd8a65` — **PASS**, no remaining P0/P1/P2 findings. Reviewer did not independently execute .NET tests; implementer-reported Windows test evidence was accepted as reported.
- **Integration:** PR [#130](https://github.com/luqizheng/worldview/pull/130) merged to master using merge commit `753c9ab05c67317355f54c0b6b9d4f73db28d194`. Windows Debug and Release PR CI run `49842654827` completed successfully. The product owner explicitly waived the additional GitHub review-submission requirement; the independent source review PASS remains recorded above.
- **Gate status:** G4 V1 implementation and remediation are **INTEGRATED**. Scope remains Point + Line snap targets only; Polygon excluded. No UI gesture integration, Domain mutation or persistence was introduced. **G5 implementation remains NOT AUTHORIZED** and must not begin without separate explicit product-owner authorization. Serial order remains G4 integration before any G5 implementation.

## 10.98 PRA-03 G5 V1 implementation authorization — 2026-12-17

The product owner explicitly authorized G5 V1 implementation after G4 V1 remediation and integration. This authorization satisfies the separate G5 implementation gate recorded in §10.95 and supersedes the G5 NOT AUTHORIZED status in the historical §10.97 entry.

- **Authorization:** G5 V1 Renderer Culling implementation is authorized, using docs/map-engine/PRA-03-G5-RENDERER-CULLING-CONTRACT-v0.3.md and its review resolution as the binding design authority.
- **Sequence:** G4 is integrated first (PR #130; merge commit 753c9ab05c67317355f54c0b6b9d4f73db28d194); G5 may now proceed as the next serial work package.
- **Scope:** one eager immutable SnapshotSpatialIndex owned by each SceneSnapshot; renderer reads the index from the exact captured frame snapshot; culling filters the original ordered MapGeometry stream independently within the existing Polygon → Line → Point passes. Demo-scene rendering remains unchanged.
- **Hard constraints:** no per-frame or lazy index build, no global/per-viewport cache, no draw-order change, no G4/G3 coupling, no Domain mutation, persistence/schema work, UI gesture integration, new spatial-index dependency or generalized concurrency infrastructure.
- **Acceptance gates:** exact full-surface CPU pixel equality against the uncullled baseline; fail-open behavior for unsafe/missing/mismatched index/query states; exactly one index build per snapshot and zero build work in the render callback; measured index build duration, retained allocation/memory and snapshot publication latency on fixed empty/sparse/dense/large scenes. Performance comparisons follow pixel-equivalence success.
- **Platform:** Windows V1.0 only. macOS remains deferred until after V1.0.
- **Pre-implementation CI preflight:** G4 merge commit CI run 49845332761 and subsequent master documentation commit CI run 49845389245 both completed successfully on Windows Debug and Release (all jobs green; rechecked 2026-12-17).
- **Execution state:** AUTHORIZED / PREFLIGHT IN PROGRESS. This entry records authorization only; it does not claim source changes, test execution or G5 implementation completion.

## 10.99 PRA-03 G5 V1 implementation progress — 2026-12-17

- **Implementation branch:** impl/pra-03-g5-renderer-culling-v0.1.
- **Pull request:** PR #131, ready for review but not merged: https://github.com/luqizheng/worldview/pull/131.
- **Current implementation scope:** SceneSnapshot eagerly owns exactly one SnapshotSpatialIndex; index construction duration and per-thread allocated bytes are recorded in snapshot diagnostics; MapSceneRenderer filters by reference identity while retaining the original ordered stream and Polygon → Line → Point passes; demo-scene rendering remains unchanged.
- **Tests added:** fixed-seed full-surface CPU pixel equality, viewport-edge geometry fixtures, missing/mismatched/unsafe query fail-open checks, snapshot index ownership checks, and warmed repeated performance evidence for empty/sparse/dense/viewport-spanning scenes plus content publication latency.
- **Observed iteration fixes:** an initial xUnit v3 output-helper namespace compile error was corrected; the publication benchmark initially exercised the blank-scene request path and was corrected to use MapViewportBinding's real content-preparation path with deterministic, contract-ordered source identities. These were test-harness corrections; no G5 production behavior was relaxed.
- **Latest CI at this ledger update:** workflow run 49945857724 (run #1357) for implementation commit 8240f9d7a1d4840e180cb2ad550c7c0bdb779f40; Windows Debug and Release builds were still in progress, with tests pending.
- **Acceptance status:** IMPLEMENTATION IN PROGRESS / CI AND INDEPENDENT REVIEW PENDING. No test pass, independent review pass, merge or integration is claimed. G5 remains unaccepted until exact pixel-equivalence tests and the measured index/memory/publication evidence pass review.
- **Scope confirmation:** no Domain, persistence, schema, UI gesture, G3/G4 contract, macOS V1.0 or new dependency changes.


## 10.100 PRA-03 G5 V1 CI evidence visibility — 2026-12-17

- **Windows CI:** latest implementation commit `796e19c9` completed Windows Debug and Release successfully in run #1358. The preceding code commit `8240f9d7` also passed Windows Debug and Release in run #1357.
- **Evidence limitation discovered:** the performance tests write measurements through xUnit `ITestOutputHelper`, but the existing CI console logger did not expose captured test output in the workflow logs. Therefore the successful test exit alone did not provide inspectable build/memory/publication/render timing values for the mandatory G5 performance acceptance gate.
- **Instrumentation adjustment:** `.github/workflows/dotnet-ci.yml` now invokes `dotnet test` with `--logger "console;verbosity=detailed"` so the existing G5 test output can be inspected in CI. No production behavior, test assertions, dependencies or scope were changed by this logging adjustment.
- **Current exact HEAD:** `7dc431dbcbf49cef2b805f2797e356629351f4e6` (CI re-run pending at this ledger update).
- **Acceptance status:** Windows CI for the prior implementation head is green; performance values have not yet been inspected; independent source review remains pending. G5 is not accepted or integrated. PR #131 remains open and unmerged.


## 10.101 PRA-03 G5 retained-memory measurement correction — 2026-12-17

- **Review observation:** the retained-heap measurement forced a full GC after constructing the measured snapshot, but the snapshot's last ordinary use preceded that collection. The JIT could therefore consider the snapshot/index dead and collect it before the heap measurement, making the reported retained delta unreliable.
- **Correction:** the performance test now calls `GC.KeepAlive(snapshot)` after the forced collection/heap read, ensuring the measured snapshot and its owned index remain live through the measurement point.
- **Scope:** test-measurement correctness only; no production behavior or acceptance assertions were relaxed.
- **Validation:** exact updated test HEAD `4bf9d5c1e3e7892f564c9990af0056f1df0fdbfb`; Windows Debug/Release CI pending. Performance output remains pending capture under the detailed console logger. Independent source review remains pending; PR #131 is open and unmerged.


## 10.102 PRA-03 G5 V1 CI output argument correction — 2026-12-17

- **Root cause:** Windows workflow runs #1360–#1362 failed before test discovery because `dotnet test` was invoked with VSTest-only `--logger "console;verbosity=detailed"`, while this solution uses Microsoft.Testing.Platform. The failure is a test-runner CLI incompatibility, not a reported G5 assertion failure; those runs did not execute the test suite.
- **Correction:** replaced the unsupported logger argument with Microsoft.Testing.Platform's `--output detailed`. The existing `-- --show-slowest-tests 20` test-application argument is retained. No production code, test assertions, dependencies or acceptance criteria changed.
- **Workflow correction commit:** `21f32df4e8bc78174bd04a015d5652c1cfebb1c7`.
- **Validation:** Windows Debug/Release rerun is pending on this exact workflow correction. Detailed test output and G5 performance measurements must be inspected after successful test execution.
- **Acceptance status:** NOT ACCEPTED. Exact pixel-equivalence and measured build/allocation/retained-memory/publication/render evidence remain to be verified; independent source review remains pending. PR #131 remains open and unmerged.


## 10.103 PRA-03 G5 V1 Windows CI results — 2026-12-17

- **Exact validation HEAD:** `578359f20d40f52a278bd22c99bf2d0da47a6897`; Windows workflow run #1363 (`49956725171`) completed successfully in both configurations.
- **Test results:** Debug **2403/2403**, Release **2399/2399**; both builds succeeded, failed=0, skipped=0. The four-test Debug/Release delta is consistent with the existing configuration-specific test set; no G5 failure occurred.
- **Pixel oracle:** fixed-seed full-surface CPU pixel equality and viewport-edge all-family pixel equivalence passed in both configurations. G5 renderer performance and build/memory/publication evidence tests also passed in both configurations.
- **Renderer timing evidence (Debug):** empty 0/0 items candidates, uncullled/indexed median 1.811/1.853 ms; sparse 64/0, 9.622/10.762 ms; dense 512/512, 8.394/5.377 ms; spanning 2048/195, 36.945/4.136 ms.
- **Renderer timing evidence (Release):** empty 0/0, 1.347/1.346 ms; sparse 64/0, 1.502/2.161 ms; dense 512/512, 5.746/6.008 ms; spanning 2048/195, 13.202/3.811 ms. These are test-run medians on the CI host, not universal performance guarantees. The expected tradeoff is visible: culling overhead can dominate when scenes are sparse/small or all items are visible; the viewport-spanning case substantially reduces submitted draw items and render time.
- **Index memory/build diagnostics:** for 1,024-item snapshots, index allocated bytes were **106,792**, snapshot construction allocated bytes **121,608**; median index build was **0.528 ms Debug / 1.847 ms Release**. For 256 items, index allocated bytes were **26,872** and for 32 items **3,504**. Large synthetic 100,000-entry G2 diagnostics reported build allocation **10,897,720 bytes**, with build times varying by fixture and run (roughly 184–535 ms Debug; 184–436 ms Release in the emitted cases).
- **Retained heap caveat:** the forced-GC retained-heap delta samples remain noisy (including negative/zero values), so they are not reliable standalone retained-memory measurements. The deterministic index allocated-byte and snapshot construction allocated-byte diagnostics are available; the heap-delta output is recorded as diagnostic only, not a precise retained-size claim.
- **Publication latency:** content publication completed for 1, 32, 256 and 1,024-item fixtures in both configurations; the 1,024-item samples were about 8.2–8.7 ms Debug and 8.6–43.9 ms Release (one Release sample is an outlier). Index construction is included in the publication path.
- **Gate status:** CI and pixel-equivalence gates PASS. The empirical cost evidence is now inspectable; review must assess the observed overhead/tradeoff and noisy retained-heap diagnostic against the shipping decision. Independent implementation source review remains pending. PR #131 remains open and unmerged.


## 10.104 PRA-03 G5 retained-index memory isolation — 2026-12-17

- **Motivation:** the prior forced-GC delta compared a newly constructed whole snapshot against process heap noise. Even with GC.KeepAlive, that was not a sufficiently isolated estimate of the index-owned retained graph.
- **Measurement method:** the performance test creates a fixed source SceneSnapshot, allocates one holder array before sampling, then retains two successive batches of 64 additional SnapshotSpatialIndex instances, all referencing that same source snapshot. It forces full collections after each batch and divides the incremental live-heap delta by 64. The source snapshot/content graph and holder array are common to both samples; the reported per-instance delta estimates the retained graph owned by each index (index object, immutable entry array and entry objects), excluding the shared source snapshot and content objects.
- **Interpretation boundary:** this is a repeated-batch retained-heap estimate, not a runtime-independent exact object-layout calculation. Signed deltas are preserved (not clamped). The empty-index estimate has a small fixed baseline; non-empty estimates scale with entry count and are consistent across Debug/Release. This supports a useful runtime estimate but should not be represented as exact object-layout accounting.
- **Publication cost decomposition:** each real content-publication sample reports total publication latency, the index's directly measured construction duration, and their arithmetic residual (nonIndexPublicationMs). The latter is a decomposition of the same measured sample, not a separately executed no-index control run.
- **Code commit under validation:** ae791d224f3507997da240cc36bbbb85323846c5 (test-only measurement refinement; production renderer code unchanged from the previously validated implementation).
- **Windows CI:** run #1367 (49965415592) for the exact code commit completed successfully. Both Windows Debug and Release jobs completed restore, build and test; each reports Test run summary: Passed!. No test failure was reported.
- **Retained index estimate (bytes per instance, median of 3 samples):**

| Scene items | Debug | Release |
|---:|---:|---:|
| 0 | 64 | 64 |
| 32 | 2,903 | 2,904 |
| 256 | 22,611 | 22,597 |
| 1,024 | 90,203 | 89,671 |

- **Index build cost (median of 3 samples):**

| Scene items | Debug ms | Release ms | Index allocated bytes |
|---:|---:|---:|---:|
| 0 | 0.004 | 0.005 | 200 |
| 32 | 0.011 | 0.031 | 3,504 |
| 256 | 0.070 | 0.203 | 26,872 |
| 1,024 | 0.325 | 1.073 | 106,792 |

- **Real content-publication latency (median of 3 samples):**

| Published items | Debug ms | Release ms |
|---:|---:|---:|
| 1 | 0.045 | 0.118 |
| 32 | 0.140 | 0.354 |
| 256 | 0.863 | 2.096 |
| 1,024 | 3.901 | 8.121 |

  The 1,024-item Release samples include one 27.606 ms outlier; the median is 8.121 ms. The index-build component is reported separately by the test; the residual is not a control-run measurement.

- **Renderer benchmark (median of 3 samples; indexed vs unculled):**

| Scenario | Items / candidates | Debug ms | Release ms |
|---|---:|---:|---:|
| Empty | 0 / 0 | 1.263 / 1.278 | 1.310 / 1.667 |
| Sparse | 64 / 0 | 1.321 / 27.404 | 1.329 / 1.302 |
| Dense | 512 / 512 | 2.941 / 3.199 | 4.758 / 5.317 |
| Viewport-spanning | 2,048 / 195 | 10.491 / 2.179 | 15.555 / 3.497 |

  The sparse Debug indexed sample is a pronounced outlier and the three-sample microbenchmark is noisy. The consistent signal is the viewport-spanning case, where candidate reduction is 2,048 to 195 and indexed rendering is materially faster. Empty/dense cases show fixed overhead with no benefit; these results must be considered in the independent review rather than treated as a universal speedup claim. Index construction is a snapshot-publication cost, not part of the timed per-frame draw interval.

- **Acceptance status:** CI and pixel-equivalence gates PASS. The retained-memory estimate is now inspectable and scales consistently for non-empty indexes. Performance tradeoffs remain scenario-dependent and are explicitly recorded above. Independent implementation source review remains pending; therefore G5 is NOT ACCEPTED. PR #131 remains open and unmerged.

## 10.105 PRA-03 G5 maintainer self-review — 2026-12-17

- **Review identity:** the repository has a single maintainer/PR author. At the owner's direction, the repository owner's connected GitHub account was used to submit a formal `COMMENT` review on PR #131; GitHub review ID `6384538674`, anchored to code commit `ae791d224f3507997da240cc36bbbb85323846c5`.
- **Review classification:** maintainer self-review, explicitly **not** an independent reviewer approval and not a GitHub `APPROVE` event.
- **Source review result:** PASS for the inspected production paths: snapshot-owned eager index construction; exact snapshot binding; reference-equality membership; original ordered-stream filtering; Polygon → Line → Point pass preservation; demo-scene bypass; recognized-query-failure fail-open behavior; and separation from G3/G4 and persistence. No source-level P0/P1/P2 defect was found in those inspected paths.
- **G5-REV-04 — required adversarial pixel fixtures incomplete (P2):** Contract V0.3 §8 requires exact full-surface pixel-oracle cases for large finite positive/negative coordinates, large camera centers with small viewport extents, adjacent-ULP viewport boundaries, a one-device-pixel guard smaller than coordinate ULP, extreme finite zoom/RenderScaling including product underflow/overflow, and geometry just outside/on/inside each edge under those numeric conditions. The current G5 additions provide 24 fixed-seed scenes with coordinates roughly bounded to ±180, camera centers at most 1,000,000 and zooms 0.05–20, one ordinary viewport-edge fixture, and a NaN RenderScaling fail-open check. The existing 16,777,216 coordinate test is not a culling-vs-unculled adversarial pixel fixture. Explicit pixel-oracle coverage for the listed ULP and extreme zoom/scaling cases is missing.
- **Disposition:** add the missing deterministic adversarial pixel-equivalence fixtures, preserving exact pixel equality and fail-open semantics where query bounds cannot be safely represented; then rerun Windows Debug/Release. The current source integration review and CI #1367 pass do not waive this contract requirement.
- **Acceptance:** G5 remains **NOT ACCEPTED** pending G5-REV-04 remediation and validation. PR #131 remains open and unmerged. No merge authorization is implied.

## 10.106 PRA-03 G5-REV-04 adversarial pixel fixture remediation — 2026-12-17

- **Finding:** maintainer self-review G5-REV-04 identified missing exact full-surface pixel-oracle fixtures for binary64 ULP boundaries and extreme finite zoom/RenderScaling products, as required by G5 Contract V0.3 §8.
- **Test change:** commit `b190908b452052ce70540dc3909f4f30c8dbefb0` adds deterministic CPU pixel-oracle coverage at large positive and negative camera/world coordinates (±1e16), with a 64×64 viewport, adjacent representable doubles immediately outside/on/inside all four viewport edges, and a one-device-pixel query guard smaller than the coordinate ULP. The fixture asserts exact full-surface equality and that the baseline contains rendered content.
- **Extreme scale cases:** finite positive zoom and RenderScaling pairs whose product underflows to zero or overflows to infinity explicitly assert that viewport-bound computation fails open, all eligible candidates are retained, and indexed output exactly equals the uncullled CPU pixel baseline. These cases also exercise the renderer's existing invalid-float-scale guard; they are not claimed to demonstrate visible geometry at those unrepresentable device scales.
- **Scope:** test-only change; no production renderer, index, transform, Domain, persistence, dependency or UI behavior changed.
- **Validation status:** local .NET execution is unavailable. No Windows Debug/Release workflow run or test pass has yet been observed for this commit; CI is **PENDING**. The prior CI #1367 evidence applies to the previous code/test head only.
- **Acceptance:** G5-REV-04 remediation is implemented but **NOT YET VALIDATED**. PR #131 remains open and unmerged. Do not treat this entry as G5 acceptance or merge authorization.

## 10.107 PRA-03 G5-REV-04 maintainer remediation review — 2026-12-17

- **Review:** maintainer self-review submitted on PR #131, GitHub review ID `6384684449`, anchored to test commit `b190908b452052ce70540dc3909f4f30c8dbefb0`, action `COMMENT`.
- **Source/test assessment:** the visible-scale fixture covers positive and negative 1e16 camera centers, adjacent representable geometry just outside/on/inside all four viewport edges, exact full-surface indexed/uncullled equality, and a non-background pixel assertion. At this scale the one-device-pixel map guard is smaller than one coordinate ULP. The finite extreme scale-product cases verify query failure-open and retention of all eligible candidates, with exact pixel equality; the renderer's existing float-scale rejection path means these cases are not claimed as visible-geometry fixtures.
- **Review classification:** maintainer self-review only; not independent approval and not a GitHub `APPROVE` event.
- **Validation limitation:** the connected GitHub integration exposes workflow-run reads but no workflow-dispatch action. The commits made through the connected GitHub API have not produced a discoverable Actions run; local .NET SDK execution is unavailable. Therefore Windows Debug/Release validation remains outstanding and no pass is claimed.
- **Disposition:** source/test review of the remediation is acceptable subject to exact-head Windows Debug/Release execution. G5 remains **NOT ACCEPTED** until that validation is observed. PR #131 remains open and unmerged.

## 10.108 PRA-03 G5 V1 final validation and product-owner integration authorization — 2026-12-17

- **Exact implementation/test HEAD validated:** `ca83a5a6cc5d89f948d4b328b39947ee5c7bd3e7`. The Windows client validation report confirms the checked-out branch and exact HEAD, with no tracked working-tree modifications.
- **Windows client validation:** Windows 10.0.26300 x64, .NET SDK 11.0.100. Full solution tests completed in both configurations: Debug **2405 passed / 0 failed / 0 skipped** (43.022 s); Release **2401 passed / 0 failed / 0 skipped** (42.014 s). Both commands used Microsoft.Testing.Platform's supported `--output detailed` option from the `WorldView/` directory. The initial VSTest `--logger` attempts were rejected by MTP and are recorded as invocation syntax incompatibilities, not test failures.
- **G5-REV-04 adversarial tests:** `Draw_CullingIsPixelEquivalentAtBinary64AndExtremeScaleBoundaries` and `Draw_CullingFailsOpenAndRemainsPixelEquivalentForFiniteScaleProductUnderflowAndOverflow` were confirmed in the detailed logs and passed in both Debug and Release.
- **Exact-head GitHub CI:** workflow run #1373, run ID `49969614081`, on exact HEAD `ca83a5a6cc5d89f948d4b328b39947ee5c7bd3e7`, completed successfully. Both `windows-latest / Debug` and `windows-latest / Release` jobs passed Restore, Build and Test.
- **Review record:** GitHub reviews `6384538674` and `6384684449` are maintainer self-reviews submitted as `COMMENTED`; neither is an independent review or GitHub `APPROVE`. The source/test self-review found no unresolved P0/P1/P2 implementation defect after G5-REV-04 remediation. Performance remains scenario-dependent: viewport-spanning scenes show material candidate/render reduction, while empty/dense or sparse scenes may incur culling overhead; no universal speedup is claimed.
- **Single-maintainer exception:** the repository has one maintainer. By the product owner's explicit authorization in this conversation, the implementation proceeds to integration without a second independent implementation reviewer. This is recorded as a product-owner waiver of that review step for this PR, **not** as an independent review PASS. The two maintainer self-reviews remain accurately classified.
- **Acceptance:** G5 V1 implementation, adversarial pixel-equivalence, fail-open and Windows Debug/Release validation gates are **PASS**. The independent implementation review step is waived by the product owner for this single-maintainer project; this exception does not alter the review record or claim independent approval.
- **Final PR head:** `55b05ed94a096660853eea89d9898025fffb5ff9` adds only this `plan.md` evidence entry; commit diff inspection confirms no source, test, project, dependency or workflow file changed. No separate workflow run was returned for this documentation-only commit. The exact implementation/test parent HEAD `ca83a5a6cc5d89f948d4b328b39947ee5c7bd3e7` remains the validated code state covered by successful Windows CI run #1373 and the client Debug/Release runs above.


## 10.109 PRA-03 G5 V1 final-head CI and merge completion — 2026-12-17

- **Final PR head:** `40b60e785d4467e33bf78026a1addc2e0321d4cb`. This head adds only the final validation/acceptance clarification in `plan.md`; implementation and test code remain at the previously validated code/test commit `ca83a5a6cc5d89f948d4b328b39947ee5c7bd3e7`.
- **Exact final-head CI:** GitHub Actions run #1375, run ID `50004455759`, completed successfully on the exact final PR head. Both `windows-latest / Debug` and `windows-latest / Release` jobs completed Setup .NET, Restore, Build and Test successfully.
- **PR integration:** PR #131 (https://github.com/luqizheng/worldview/pull/131) was merged using a merge commit after final-head CI passed and after the product owner's previously recorded explicit single-maintainer review waiver.
- **Merge commit:** `81d02b57f79fc15877fcca828e03f87df6ec3873`. GitHub confirms PR #131 is `closed`, `merged=true`, with `merged_at=2026-12-17T08:20:20Z`; `master` points to the same merge commit.
- **Review classification:** maintainer self-reviews remain `COMMENTED`; no independent implementation review or independent approval is claimed. The product-owner waiver is the basis for proceeding in this single-maintainer repository.
- **Acceptance:** PRA-03 G5 V1 implementation, adversarial pixel-equivalence/fail-open coverage, Windows Debug/Release validation, exact final-head CI, and authorized integration are complete. Historical entries above describe the state at their respective timestamps; this entry records the final disposition.


## 10.110 PRA-04 text shaping and viewport-wide label layout — source audit and design draft — 2026-12-17

- Baseline audited: `master` @ `dd958a1979887854a981c62e468e606fe49d104d` after PRA-03 G5 V1 merge.
- Source audit: `docs/map-engine/PRA-04-TEXT-SHAPING-SOURCE-AUDIT-v0.1.md`.
- Design proposal: `docs/map-engine/PRA-04-TEXT-SHAPING-LABEL-LAYOUT-CONTRACT-v0.1.md`.
- Proposed implementation boundary: `docs/map-engine/PRA-04-IMPLEMENTATION-BOUNDARY-v0.1.md`.
- Verified gap: formal scene projection carries geometry but no semantic label text; formal renderer has no label pass. Demo-only `SKCanvas.DrawText` is not accepted as a production text pipeline.
- Proposed architecture separates semantic label source, immutable Presentation candidates, Unicode shaped runs, viewport-wide logical-pixel placement/collision, and Desktop glyph backend.
- P0 semantic source authority is resolved: use current Domain `ObjectDefinitionRecord.canonical_name` through `ICoreDomainDatabase.ReadObjectDefinition`. All ten base descriptors declare the field (required except optional for `terrain_region` and `road`); adopted Building/Cave schemas also define root `canonical_name`. `ObjectTypeRecord.DisplayName` is a type-category name, not an individual object's label.
- Current Application scene projection does not yet include this Definition value. Missing/blank optional names produce no label; no ID/type/geometry fallback. Localization is deferred because no authoritative localized-name model exists. The source is current-definition state, not historical/time-zero text.
- P1 remains open. No shaping/font package selected. Avalonia text layout versus SkiaSharp.HarfBuzz/HarfBuzzSharp requires a Windows technology spike proving CJK, Latin, Arabic bidi, fallback, glyph metrics, native packaging, licensing and pixel output.
- PRA-04 remains design draft / not accepted. Design review and P1 technology proof remain pending.
- Production implementation, package/font assets, Domain/persistence/schema changes, UI and PRA-05 implementation remain unauthorized.
- Documentation-only changes; no production source, tests, dependencies or assets changed.

## 10.111 PRA-04 P0 semantic label source resolution — 2026-12-17

- **P0: RESOLVED.** The authoritative V1 label text is the current Object Definition's `canonical_name`, read via Domain port `ICoreDomainDatabase.ReadObjectDefinition(projectId, objectIdentityId)`.
- Registry evidence: all ten base Object Type descriptors declare `canonical_name` (required for eight; optional for `terrain_region` and `road`); adopted Building/Cave typed aggregate schemas define root `canonical_name` as well.
- `ObjectTypeRecord.DisplayName` is only the Object Type category display name and must not be used as an individual Object label.
- Exact implementation gap: `ReadMapSceneProjectionSourceUseCase` currently does not read Definition rows and `MapSceneProjectionMemberSnapshot` carries no canonical name. When implementation is authorized, Application should add the validated current canonical name to its immutable projection snapshot; no Domain schema or duplicate name store is required.
- Missing Definition or absent/blank optional canonical name means no label plus a diagnostic. V1 localization is deferred. Since Definition is current/shared state, edits refresh the semantic source snapshot and invalidate dependent label layout; the name is not a historical/time-zero fact. Existing SCID/2 and geometry fingerprints omit current Definition, so PRA-04 must add a separate label-source fingerprint to scene/label publication identity and layout cache keys, and verify Definition-hash coherence across the source read.
- **Remaining gates:** P1 shaping/font technology spike and design acceptance remain open. No production implementation is authorized or started.

## 10.112 PRA-04 P1 preliminary text technology spike — 2026-12-17

- Preliminary source-based report: `docs/map-engine/PRA-04-TEXT-SHAPING-TECHNOLOGY-SPIKE-v0.1.md`.
- Repository baseline: Desktop targets `net11.0`, references Avalonia/Avalonia.Desktop/Avalonia.Fonts.Inter `12.1.6`, and renders the map through `MapDrawOperation` on a leased `SKCanvas`. No package lock file or direct SkiaSharp/HarfBuzz package reference is present.
- Public package/API evidence indicates Avalonia.Skia `12.1.6` declares minimum HarfBuzzSharp `8.3.1.3` and SkiaSharp `3.119.4` dependencies; Avalonia exposes `TextLayout` and `DrawGlyphRun`, and its Skia backend renders glyph runs through Skia. Therefore a HarfBuzz-backed text stack is likely already transitive even though Desktop has no direct reference.
- **Preferred first executable candidate:** Avalonia TextLayout/GlyphRun, subject to proof that it exports neutral glyph metrics and can render in the same frame through the existing raw-SKCanvas path or a deterministic overlay.
- Direct `SkiaSharp.HarfBuzz 4.151.1` currently declares HarfBuzzSharp `14.2.1.1+` and SkiaSharp `4.151.1+`, a different major-version line from Avalonia.Skia 12.1.6's minimum dependency line. Do not add it without resolving an exact compatible package set.
- HarfBuzz does not perform paragraph bidi; any direct-HarfBuzz path needs an explicit Unicode bidi implementation and script/run segmentation.
- **P1 remains OPEN.** No Windows restore, compile, native load, glyph golden, pixel, fallback, license/payload or benchmark test was executed. Exact resolved package graph is unknown. No production dependency or implementation is authorized or started.
- Windows executable validation requirements are specified in the spike report and implementation boundary.

## 10.113 PRA-04 label identity and source-read coherence refinement — 2026-12-17

- **Finding:** the existing Presentation `SceneContentIdentity` SCID/2 binds Map Initial State revision and Spatial Reference identity but does not bind current Object Definition. `SceneContentFingerprint` hashes geometry/style only. Therefore changing `canonical_name` does not change existing geometry identity/fingerprint.
- **Required design response:** introduce a separate deterministic label-source/content fingerprint over stable Object identity, exact canonical label text and label-affecting policy/version. Include it in the published scene/label snapshot identity and label/layout cache key. Do not silently redefine SCID/2 or overload geometry fingerprints.
- **Source coherence:** Application projection must carry each validated current Definition hash and verify the captured set remained stable for the complete source read (coherent read transaction or deterministic final re-read). Existing Map/Initial State cursor recheck alone is insufficient.
- **Authority:** this is an Application/Presentation projection and cache-identity concern. No Domain schema, persistence or migration change is indicated.
- **Gate status:** P0 field authority remains RESOLVED; its projection/fingerprint/coherence implementation is still unauthorized. P1 Windows executable technology proof remains OPEN.

## 10.114 PRA-04 P1 Windows text shaping spike taskbook — 2026-12-17

- Local execution taskbook: `docs/map-engine/PRA-04-P1-WINDOWS-TEXT-SHAPING-SPIKE-TASKBOOK-v0.1.md`.
- Purpose: validate the existing Avalonia 12.1.6 TextLayout/GlyphRun path on Windows before selecting any production shaping dependency.
- Scope is disposable research only, outside the repository working tree. The taskbook forbids tracked-file edits, production package/font/source/test changes, Git/PR actions, PRA-04 implementation and PRA-05.
- Required evidence: exact Windows restore graph/native assets; public GlyphRun data capability; CJK, Latin diacritics, Arabic bidi/mixed scripts, combining marks and deterministic fallback; same-frame viewport rendering and logical/device scaling; CPU pixel repeatability; packaging/licenses; performance.
- **P1 remains OPEN.** The taskbook is ready for local Codex execution but no Windows executable spike has been run by this documentation update. No production implementation is authorized.

*End of PRA-04 V0.1 source-audit and design-draft admission.*

## 10.115 PRA-04 P1 Windows text shaping spike executed — PASS — 2026-12-17

- Executed on this Windows 11 x64 machine (.NET SDK 11.0.100) per `docs/map-engine/PRA-04-P1-WINDOWS-TEXT-SHAPING-SPIKE-TASKBOOK-v0.1.md`, disposable research only, outside the repository working tree; repository HEAD `ca83a5a6cc5d89f948d4b328b39947ee5c7bd3e7` before and after, tracked tree untouched by the spike.
- Archived report: `docs/map-engine/PRA-04-P1-WINDOWS-SPIKE-RESULT-v0.1.md` — byte-identical copy of the local spike report, SHA-256 `5477bbaa6750724da6a00bca1b5c86161e037df11d07af38f505ee3294150b57` verified equal on both sides. Evidence archive: `docs/map-engine/PRA-04-P1-WINDOWS-SPIKE-EVIDENCE-v0.1/` with `EVIDENCE-INDEX-v0.1.md` (selection policy + SHA-256 manifest of all 49 archived files: all 26 spike evidence records, 20 curated PNG witnesses, 3 font license texts). Font binaries and throwaway spike sources are deliberately not archived; font identity is preserved as SHA-256/version/license records.
- Disposition: **P1 PASS — candidate validated; ready for design acceptance review.**
- Exact resolved Windows graph captured (restore as authority): Avalonia 12.1.6 + `Avalonia.Skia`/`Avalonia.HarfBuzz` 12.1.6, `HarfBuzzSharp` 8.3.1.3, `SkiaSharp` 3.119.4 + Win32 natives — already shipped by the baseline graph; Candidate A adds zero new binaries. `WorldView.Presentation` verified free of Avalonia/Skia dependencies.
- Candidate A (Avalonia `TextLayout` → `GlyphRun` → renderer-neutral immutable glyph DTO) validated: all nine corpus cases (ZH-01/02, LA-01/02, AR-01, MIX-01, CM-01, PU-01, FB-01) shape correctly through public APIs with stable glyph IDs/clusters/advances/offsets and content-hash-verified pinned font identity; deterministic across 3 in-process repeats and independent processes; CJK glyph IDs cross-checked against the font cmap; the FB-01 fallback boundary is cmap-proven (Inter genuinely lacks U+9EC4/U+0645).
- Same-frame map integration proven for both integration options (`DrawGlyphRun` overlay and shaped-DTO → public `SKTextBlobBuilder` on the leased `SKCanvas`): shared camera/clip/frame, zero per-label visuals, `RenderScaling` 1.0/1.25/1.5/2.0 applied exactly once at the device boundary; CPU pixel output deterministic per path.
- Candidate B (direct `SkiaSharp.HarfBuzz 3.119.4` + `HarfBuzzSharp 8.3.1.5` patch bump) was executed, is dependency-resolvable and shaping-identical to Avalonia's engine, but is **REJECTED FOR CURRENT BASELINE** (new production dependency, no paragraph bidi, no capability gain).
- Performance recorded honestly: warm shaping 0.010–0.079 ms/label; the no-cache reshape model costs ~18–19.7 ms/label and ~10.7 GB allocations per 1000 labels — confirming the contract's shaped-run cache requirement as mandatory; retained shaped-DTO cache ≈ 4 KB/entry; cold font init is a one-time cost (~153 ms first text in process).
- NOT-VERIFIED/open items preserved (report §12): real-window compositor E2E (implementation-phase acceptance), explicit ligature feature toggling, A/B rasterization standardization (recommend Option B on the leased canvas), per-label culture policy, single-line V1 scope, `TextStart` run-range propagation, disposal ownership, CJK font subset/size strategy (16.6 MB if pinned), macOS deferred.
- Technology choice remains subject to design acceptance review. The Label Layout Contract stays DESIGN DRAFT / NOT ACCEPTED. P2 and all PRA-04/PRA-05 production implementation remain unauthorized. The spike made no production code, package, font, schema, UI or Git-state change; this entry and the archival commit record documentation/evidence only.

## 10.116 PRA-04 V0.1 design acceptance review executed — recommendation ACCEPT WITH CONDITIONS — 2026-12-17

- Executed on explicit product-owner instruction (Candidate A review) against PR #133; baseline re-verified fresh, not from prior records: remote branch HEAD `774e9190adcaabb88bb0948ee9f3f223ba7de019` (exact PR headRefOid match), PR #133 OPEN/Draft/MERGEABLE, CI windows-latest Debug + Release both SUCCESS, archived spike report SHA-256 `5477bbaa6750724da6a00bca1b5c86161e037df11d07af38f505ee3294150b57` recomputed and matched, evidence archive 50 physical files = 49 manifest entries + index (consistent).
- Review report: `docs/map-engine/PRA-04-DESIGN-ACCEPTANCE-REVIEW-v0.1.md`.
- All eight product-owner review directions verified as ACCEPT: Candidate A preferred for Windows V1 (all nine corpus cases + same-frame 22/22 checks + exactly-once scaling evidence); Presentation renderer-neutrality (static project-reference audit + DTO purity audit PASS); shaped-run cache mandatory (no-cache model measured ~18–19.7 ms/label and ~10.7 GB allocations per 1000 labels — categorically unviable); deterministic pinned-font fallback (SHA-256-verified resolved font bytes, zero non-pinned resolutions, cmap-proven FB-01 boundary); 16.4 MB font payload independently evaluated (Contract selects no production font; subset/tiering explicitly open); Candidate B rejected for the current baseline (executed, glyph-identical, but new dependency + no paragraph bidi + no capability gain); NOT-VERIFIED items honestly preserved everywhere (real-window compositor, liga toggle, font subsetting); macOS deferred with DTO portability retained.
- Contract checklist consistent on all review points: font identity/version/hash/fallback strategy, renderer-neutral Glyph DTO, glyph ID/cluster/direction/advance/offset/extent completeness, shaped-run cache key/invalidation, logical-vs-device pixel boundary, HarfBuzz-vs-paragraph-bidi responsibility split, LabelSourceFingerprint isolation from geometry fingerprints, Definition-read coherence, viewport collision determinism, and honest P1 unverified-item records.
- Findings: no REJECT findings. Conditions recorded for P2+: (C1) shaped-run contract must explicitly carry script/language fields and layout-stage run source ranges (spike DTO carried bidi/culture/`TextStart` but not script/language — the one contract §3.3 gap found); (C2) explicit cache capacity/eviction policy in P2 with §11.4 boundedness proof in P6; (C3) one production glyph rasterization path standardized (spike recommends Option B on the leased `SKCanvas`); (C4) production font set (full ~16.6 MB vs subset vs alternative) selected with size/coverage/license justification before P3; (C5) carried unverified items close in their phases (real-window compositor E2E at P5/P7, liga probe at P3 if needed, culture policy, disposal ownership, Definition-read coherence mechanism); (C6) authorization gate unchanged — this review does not authorize P2 or any production change.
- **Disposition: recommendation ACCEPT WITH CONDITIONS. The Label Layout Contract remains DESIGN DRAFT / NOT ACCEPTED in its own document; final acceptance, P2 authorization and all implementation decisions rest with the product owner.** PR #133 stays OPEN/Draft; no merge and no Draft→Ready transition performed. This review changed documentation only.

## 10.117 PRA-04 V0.1 accepted with conditions; P2 design authorized and delivered for review — 2026-12-17

The product owner explicitly accepts `PRA-04-TEXT-SHAPING-LABEL-LAYOUT-CONTRACT-v0.1.md` **ACCEPT WITH CONDITIONS** and authorizes **P2 — Shaped-run Model & Contract design only**. This supersedes the pending-owner-acceptance and P2-not-authorized statements in §10.116; §10.116 remains the accurate review-time snapshot.

- **Accepted design:** `docs/map-engine/PRA-04-TEXT-SHAPING-LABEL-LAYOUT-CONTRACT-v0.1.md`, acceptance is conditional on C1–C6 below. The parent contract status is synchronized to ACCEPTED WITH CONDITIONS; the conditions remain binding and are not waived by P2 delivery.
- **P2 authorization:** renderer-neutral immutable shaped-run model, exact source mapping, script/language carriage, bounded cache/lifetime policy, unique glyph path decision, and future acceptance-test specification. No production implementation or test-source change is authorized.
- **P2 branch:** `docs/pra-04-p2-shaped-run-contract-v0.1`, based on PR #133 reviewed head `378784fd3914524c95823bf94dc13462f3ead0da`.
- **P2 artifacts:** `docs/map-engine/PRA-04-P2-SHAPED-RUN-MODEL-CONTRACT-v0.1.md`; `docs/map-engine/PRA-04-P2-TASKBOOK-v0.1.md`.
- **C1 — script/language/source ranges:** every run explicitly carries ISO 15924 script, BCP 47 language and exact half-open UTF-16 source range propagated from segmentation/layout input. `IndexOf` or cluster heuristics may not reconstruct ranges.
- **C2 — bounded caches:** proposed explicit caps and LRU policy: shaped runs 4,096 entries / 16 MiB; viewport layouts 8 entries / 8 MiB; glyph rasters 8,192 entries / 32 MiB. Oversized entries bypass insertion; P6 must prove accounting, eviction, disposal and boundedness.
- **C3 — glyph path:** Option B is selected for the design: renderer-neutral DTO → public `SKTextBlobBuilder` → leased `SKCanvas`. The CPU pixel oracle must exercise this one production path; Option A remains spike evidence only.
- **C4 — production fonts:** OPEN. Select full/subset/tiered/alternative production font set with exact identity, version, SHA-256, license/redistribution, coverage and payload size before P3.
- **C5 — unverified carry-over:** real-window compositor E2E remains NOT-VERIFIED and must close at P5/P7; liga toggle remains NOT-VERIFIED unless explicit control is required (then probe at P3); InvariantCulture is selected for Windows V1; disposal/cache ownership is specified; Definition-read coherence remains an Application implementation decision.
- **C6 — authority:** this acceptance authorizes P2 design only. It does not authorize production/test source, package/native dependency, font asset, Domain/Application projection, persistence/schema/migration, UI/editor, PRA-05 or merge of PR #133.
- **Current gate:** P2 design **DELIVERED / READY FOR REVIEW**; P2 implementation **NOT AUTHORIZED**; P3–P7 blocked pending their own gates and C4 before P3. PRA-05 remains NOT AUTHORIZED. Windows is the V1 validation platform; macOS remains deferred until after V1.0.
- **Change boundary:** documentation-only on the P2 branch. No production/test source, package, font asset, Domain/Application implementation, UI, persistence or schema change.



## 10.118 PRA-04 P2 shaped-run design review remediation — 2026-12-18

- This entry supersedes the initial P2 readiness/current-gate statements in §10.117. PR #134 (docs/pra-04-p2-shaped-run-contract-v0.1) remains OPEN / DRAFT. The first technical review found unresolved C1/C2 contract gaps; no P2 acceptance or implementation authorization was given.
- P2 contract §13 addendum and synchronized Taskbook, parent contract, and implementation boundary revise the design: Avalonia 12.1.6 has no public Script/LanguageTag TextShaperOptions inputs; Script is versioned segmentation metadata, V1 LanguageTag is "und" absent authoritative source, InvariantCulture is the actual shaping culture, and Avalonia owns paragraph bidi. Source ranges use captured segmentation provenance and the public TextLine/TextRunBounds source-position seam; ambiguous fallback association fails closed. Cluster coordinates are pinned to Avalonia 12.1.6 run-relative UTF-16 offsets. DTO metrics are horizontal-only and explicit. Raster cache keys include em/device size, subpixel origin, transform and raster flags.
- C2 limits are explicitly hard entry caps plus logical payload-byte caps; this is not represented as a total retained-memory guarantee. P6 must measure and report managed/native overhead and prove all indexes/LRU structures are bounded by entry counts.
- **Current disposition:** P2 design **REVISED / REVIEW PENDING; NOT ACCEPTED**. C1 source-range/fallback association and cluster semantics, C2 accounting, and C3 Option B remain subject to review. C4 production font selection remains OPEN before P3. C5 NOT-VERIFIED items and C6 authority restrictions remain unchanged.
- **Authorization:** P2 remains docs-only. No production/test source, dependency, font, Domain/Application implementation, persistence/schema, UI, PRA-05, PR #133 merge, PR #134 merge or P3–P7 implementation is authorized. Parent PR #133 remains OPEN/DRAFT.


## 10.119 PRA-04 V0.1 implementation candidate delivered — 2026-12-26

- Executed on the user's direct instruction ("阅读文档以及 github 上的 PR。我想几乎完成它") to implement PRA-04 from the PR #133/#134 design documents. PR #133 and PR #134 remain OPEN / DRAFT; this entry does not claim product-owner acceptance of P2 or a merge of either PR. The authorization statements in §10.118 describe the earlier docs-only gate; implementation was carried out here because the user explicitly directed it.
- Branch: `impl/pra-04-p3-text-labels-v0.1`, based on `origin/docs/pra-04-p2-shaped-run-contract-v0.1` (`ad83cc30`, PR #134 head); master baseline `dd958a19`.
- Report: `docs/map-engine/PRA-04-IMPLEMENTATION-REPORT-v0.1.md`.
- Implemented: P0 label-source projection (`canonical_name` + `DefinitionHash`, `MapSceneLabelSourceStatus`, Definition-read coherence re-read, independent `LabelSourceFingerprint`); P3 renderer-neutral shaped-run DTO (`pra04-shaping-model-v1`) and Avalonia 12.1.6 `TextLayout` shaper with pinned font set `pra04-fontset-v1` (Inter from `Avalonia.Fonts.Inter` 12.1.6, embedded Noto Sans CJK SC Regular SHA-256 `2c76254f…5b74b` 16.4 MB, embedded Noto Sans Arabic variable SHA-256 `63111b5b…e869e` 845 KB, OFL texts, fail-closed on any unpinned face); P4 deterministic logical-pixel label layout (priority/identity ordering, Top/Right/Bottom/Left alternatives, touching-collision, viewport clipping, duplicate-source drop, no placeholder text); P5 Option B `SKTextBlobBuilder` positioned-run backend (`pra04-raster-skia-v1`); P6 bounded LRU caches (shaped 4096/16 MiB, layout 8/8 MiB, raster 8192/32 MiB) and per-frame render stats; P7 snapshot/preparation-plan/publisher integration of `LabelSourceFingerprint` (stale label text rejected even when geometry identity is unchanged) and renderer label drawing after geometry with fail-closed label disable.
- Contract deviations decided during implementation: layout and presentation stay free of DPI/RenderScaling (scaling applied once in the Skia backend); script is versioned segmentation metadata (`pra04-script-v1`), language tag `und`, culture policy invariant; paragraph direction from first strong character; cache byte caps are deterministic logical-payload estimates, not a total managed/native memory guarantee; embedded Noto Arabic is the upstream variable TTF (default instance used).
- Tests: 17 new Presentation tests, 7 new Desktop shaping/pixel/cache tests in the headless Avalonia session, E2E extended with label source/candidate/stats/ink-pixel assertions including the `Second spring` mutation (`LabelSourceFingerprint` changes, 3 → 4 sources).
- Verification: Debug full solution **2429 passed / 0 failed**; Release build exit 0 and Release full solution **2425 passed / 0 failed** (4-test delta = pre-existing `#if DEBUG` tests). Two defects found and fixed while testing: order-insensitive canonical sorting in `MapLabelContent.ComputeFingerprint`; per-`FontManager`-instance font-collection registration in `PinnedMapFonts.EnsureCollectionsRegistered` (headless sessions rebuild the font manager).
- NOT-VERIFIED / open: independent review; real-window compositor E2E; dedicated performance measurement; explicit ligature toggling; macOS; label–geometry collision (labels avoid only label overlap); product label styling; +17.3 MB embedded font payload / subsetting decision.
- Delivery follow-up: Draft PR #135 opened (base `docs/pra-04-p2-shaped-run-contract-v0.1`, head `impl/pra-04-p3-text-labels-v0.1`); commit `1f32f919` adds the PRA-04 stacked base branch to the `.NET CI` `pull_request` trigger list (repo convention for stacked PRs); GitHub Actions run `51941428384` on exact head `1f32f919`: windows-latest Debug and Release both SUCCESS.
- Perf & font follow-up (commits `aac7b3a4` + docs): added diagnostic `Pra04LabelPerformanceTests` (warm shaping 10-label mixed corpus avg 0.090 ms / p50 0.079 / p95 0.205 ms; layout 500 labels 1600x1000 avg 2.26 ms; pipeline 200 labels: cold 49.3 ms, warm cached frame avg 0.53 ms, panned frame avg 1.35 ms, RenderScaling 2 frame 3.98 ms; shaped/layout/raster cache entries 200/8/285). Probe exposed that `PinnedMapFonts.Identify` re-hashed the full font file per run (~26 ms for the 16.4 MB CJK face); fixed with a per-`GlyphTypeface` ConditionalWeakTable identity cache. Debug full solution 2430 passed / 0 failed; Release full solution 2426 passed / 0 failed. Product-owner decision 2026-12-26: embedded full Noto CJK + Arabic fonts accepted, no subsetting (C4 closed). Real-window compositor E2E remains NOT-VERIFIED (a local Skia-headless `CaptureRenderedFrame` experiment hung and was not committed).
- Exact-head CI for the perf+docs commits: run `51943945146` on head `9c104bc4` (code head `aac7b3a4`) — `windows-latest / Debug` and `windows-latest / Release` both success. PR #135 remains Draft on stacked base `docs/pra-04-p2-shaped-run-contract-v0.1`.
- Decision follow-up (commit `e20c5712` test + docs): product-owner scope decisions 2026-12-26 — macOS out of scope (Windows-only V1), full embedded fonts accepted without subsetting; feature policy closed: labels use engine default OpenType features with no explicit FontFeature toggles, pinned by `Shaper_DefaultFeatures_FormNoLigatures_AndKeepOneSourceCharacter` test (Inter `office affinity`/`fi fl ffi` = one glyph per char; Arabic `لا`/`الله` = separate contextual glyphs, reversed visual clusters). Local full verification after the test: Debug 2431 passed / 0 failed; Release build exit 0, 2427 passed / 0 failed. Real-window compositor E2E remains NOT-VERIFIED; PR #135 stays Draft pending independent review and #133/#134 disposition (nothing merged).
- Scope/feature-policy head CI: run `51956532866` on head `c0d9d085` (test head `e20c5712`) — `windows-latest / Debug` and `windows-latest / Release` both success.
- Independent fresh-clone review of PR #135 (report: `docs/map-engine/PRA-04-IMPLEMENTATION-INDEPENDENT-REVIEW-v0.1.md`): head `cc804323` REJECTED on two critical render-pipeline defects — F1 cached raster baked device text origin (pan kept labels at old screen position; probe mean ink X 201.96 before/after), F2 layout cache key omitted anchors/ordering inputs (anchor move on same viewport reused stale placement; probe layoutHit=True, ink X 201.96). F3 shaping-failure stats reset on layout cache hit; F4 bypassed oversize rasters leaked. Fixed in `0386138a` (raster offsets relative to text origin + device origin at draw time; `MapLabelContent.LayoutInputsFingerprint` in layout key; cached layout carries shaping-failure count; uncached rasters disposed) with regression tests. Re-review verdict APPROVED_WITH_FOLLOW_UP (residual F5 enumerated catch filter; compositor E2E NOT-VERIFIED). Post-fix local: Debug 2434 passed / 0 failed; Release 2430 passed / 0 failed; CI run `52020948724` on `0386138a` Debug+Release success; perf refreshed (warm shaping avg 0.116 ms, warm frame 0.68 ms, pan 1.53 ms). PR #135 remains Draft; #133/#134 untouched; nothing merged.
- Review follow-up F5 fixed in `c93f2af1`: `MapSceneRenderer.DrawLabels` now catches any non-OOM exception from the label pipeline, sets `_labelPipelineFailed`, clears `LastLabelRenderStats` and disposes/forgets the failed pipeline (geometry stays visible; no system-font fallback). Local Debug 2434 / Release 2430 pass; CI run `52047625689` on `c93f2af1` Debug+Release success. No open review findings remain; residual scope gaps: real-window compositor E2E NOT-VERIFIED, labels avoid label–label overlap only, neutral V1 styling, PR #135 Draft / #133-#134 disposition open.
- PRA-04 集成完成（2026-12-27）：PR #133（设计文档）合并 `1bce92ea`；PR #134（P2 shaped-run 契约，改 base=master 后）合并 `37c09bbd`；PR #135（实现，改 base=master、Ready 后）合并 `8afc20f5`。合并后 master 树与 PR #135 已验证 head `b15d1886` 完全一致（`git diff --stat b15d1886 origin/master` 为空），exact-head CI run `52048157460` Debug/Release success。残留仅范围项：真实窗口合成器 E2E NOT-VERIFIED、标签只做标签间避让、中性 V1 标签样式。
- 真实窗口标签目视验证（2026-12-27，master `54f21533`）：用既有 E2E 钩子 `WV_I7_GUI_FIXTURE_OUT` 导出 4 个 `canonical_name` 候选（Spring/River/Island/Second spring）的真实 `.wvproject` 包，在隔离 Windows 虚拟桌面启动 Debug `WorldView.Desktop.exe`，经真实窗口打开项目和地图（`场景已发布（快照 v1）`），由控制台会话 `CopyFromScreen` 抓取窗口并裁剪为证据。初始/放大到 267% 时真实窗口显示 Island、Spring、Second spring 三个标签（River 因弧长中点 (36,37) 与 Spring (40,40) 仅距 5 世界单位、各方位均与已放置的 Spring 标签框碰撞而被布局按规则丢弃）；点一次 `−` 到 222% 后 River 出现在 Spring 下方、4 个候选全部绘制（河流中心线穿过 River 文本框，符合“标签只避让标签、不避让几何”的已记录范围项）；再点 `+` 回 267% 后 River 再次消失，其余三个不变，证明真实窗口内视口键重排且无陈旧 raster/layout。证据与步骤：`docs/map-engine/PRA-04-WINDOWS-REAL-WINDOW-LABEL-EVIDENCE-v0.1/`；报告 §5 已更新。结论：此前唯一 NOT-VERIFIED 的真实桌面进程/真实窗口人工目视核对项 PASS；自动化真实窗口 CI 测试仍未实现，鼠标滚轮缩放/拖拽平移未在 GUI 中演练（平移有 F1 回归测试覆盖），标签–几何避让、中性 V1 样式与 macOS 仍属范围外/后续项。
- PRA-05 准入审计（只读，2026-12-27，master `3a060ed0`）：报告 `docs/map-engine/PRA-05-ADMISSION-AUDIT-v0.1.md`。结论 **NOT ADMITTED / IMPLEMENTATION BLOCKED**。PRA-02（PR #58 Windows 生命周期/输入测试+人工 GUI 接受；macOS 按 2026-12-26 产品决定 V1 仅 Windows 而豁免）、PRA-03 G1–G5（G1 PR #102；G2 PR #119/#120；G3 PR #128；G4 PR #130；G5 PR #131 在单维护者豁免下合并）、WP-40-B1 真实内容与 PRA-04 标签能力（#133/#134/#135 + 真实窗口验证）均已具备证据；唯一阻塞项是 BASELINE-01 §5 第 8 条“确定性代表性地图夹具（含 dense/mixed workloads）”未满足：仓库仅有 4 对象 E2E 夹具、1k/10k/100k Presentation 索引诊断、64/512 项 G5 小型渲染基准、200 标签合成探针，且尚无 Field 栅格呈现路径。PRA-05 契约仍是 2026-11-27 的 V0.1，需按 BASELINE-01 步骤 7 做实现级映射与审查，并把 chunk/LOD/fragment/seam/有界缓存失效测试列为强制验收门。建议串行下一步：`PRA-05-FIXTURES-01`（夹具与基准计划/确定性夹具支持代码，回答 mixed Field 栅格范围）→ `PRA-05-DESIGN-01`（实现设计与任务书评审）→ 再请求 PRA-05 实现授权；在此之前不写 Render Chunk/LOD/cache 生产代码、不冻结未测量的数值阈值。

## 10.120 缩放读数同步修复（PR #136）— 2026-12-27

- 合并：PR #136 `fix(desktop): 地图打开后同步缩放读数（默认取景）` 已合并（merge `6bd5f879`；分支 `fix/map-zoom-readout-after-open`，修复提交 `95f2ca23`）。
- 问题与根因：PRA-04 真实窗口验证发现打开地图后相机自动适应到约 267%，但工具栏/状态栏停在 100%。`MapViewportBinding.ApplyDefaultCamera` 在 `OnViewportChanged`（尺寸/DPI）和 `Render -> CaptureFrame`（声明 extent/快照到达）路径修改相机时，`MapViewportControl` 未触发 `CameraChanged`，`ProjectWindow.UpdateZoomReadout` 因而收不到通知。
- 修改：`MapViewportControl.Render` 比较 `CaptureFrame()` 前后相机，变化时经 `Dispatcher.UIThread.Post` 触发 `CameraChanged`（不在渲染中同步改 TextBlock）；`PushViewportSize` 比较 `OnViewportChanged` 前后相机，变化时同步触发 `CameraChanged`；更新事件注释说明默认取景/尺寸变化也会触发。新增 `WorldView/tests/WorldView.Desktop.Tests/Presentation/ProjectWindowZoomReadoutTests.cs` 2 条回归测试（打开带声明 extent 地图后工具栏/状态栏显示 fitted zoom；Render→CaptureFrame 默认取景触发 `CameraChanged`）。
- 验证：新测试修复前先红（`Expected: "280%" Actual: "100%"`，zoom=2.8），修复后绿；Debug 全量 2436 通过 / 0 失败；Release 构建 exit 0、Release 全量 2432 通过 / 0 失败（Desktop 565，较 Debug 少 4 条既有 `#if DEBUG` 测试）。真实 Windows 桌面窗口复验（Debug 构建打开既有临时 fixture 地图）：打开后工具栏与状态栏直接显示 `267%`，点 `−` 后同步为 `222%`，点 `+` 回到 `267%`。
- 范围：仅修复缩放读数同步；不涉及 PRA-05 实现、标签布局或地图渲染行为，PRA-05 准入结论仍为 NOT ADMITTED / IMPLEMENTATION BLOCKED（见 §10.119 上方 PRA-05 审计条目）。

## 10.121 PRA-05-FIXTURES-01 夹具与基准计划、确定性夹具支持代码与 Windows 基线证据 — 2026-12-28

- 根据用户对 `PRA-05-FIXTURES-01` 的授权（`docs/map-engine/PRA-05-ADMISSION-AUDIT-v0.1.md` 建议串行路径第一步）实施；分支 `feat/pra-05-fixtures-01`（基线 `master @ 702c3e42`）。本包不写 PRA-05 Render Chunk/LOD/cache 生产代码、不冻结任何数值阈值，PRA-05 准入结论仍为 NOT ADMITTED / IMPLEMENTATION BLOCKED。
- 计划与文档：新增 `docs/map-engine/PRA-05-FIXTURES-01-FIXTURE-AND-BENCHMARK-PLAN-v0.1.md`（§12.1 覆盖矩阵、9 个夹具定义/种子/计数/分布、确定性契约与 SHA-256 摘要、连续缩放/重复平移/编辑探针/overlay 脚本规格、authored dense-city 配方与后续物化要求、基线测量方法/结果、`pra05-baseline-v1` 记录格式、mixed raster 待决范围）。
- 夹具支持库：新增 `WorldView/tests/WorldView.TestFixtures`（`net11.0`，不引用 Avalonia/Skia/数据库/PRA-05 生产实现），含 `Pra05FixtureModel/Catalog/DeterministicRng(SplitMix64)/DeterministicIds/DeterministicDigest/RasterStandIn/FixtureScripts/FixtureFactory`；已加入 `WorldView.sln`；`WorldView.Application.csproj` 与 `WorldView.Presentation.csproj` 各加 `InternalsVisibleTo WorldView.TestFixtures`；`WorldView.Presentation.Tests.csproj` 与 `WorldView.Desktop.Tests.csproj` 添加项目引用。
- 冻结目录 `pra05-fixtures-v1`（`CanonicalExtent=(-10000,-10000)-(10000,10000)`）：`formal-vectors-100k/300k/500k`（不重复同生成器计数扫描；每 20 对象 12 点/5 线/3 面、标签=1% 点；70% 城市簇/22% 乡村散布/8% 长线大面）；`dense-urban-20k`（500 点 + 3,500 道路 river 线段替身 + 16,000 建筑 landmass 矩形替身 + 500 标签，160×100 pitch 12）；`long-corridors-1152`（1,024 稀疏点 + 64 条 33 顶点长河 + 64 条 9 顶点长路 + 128 标签）；`large-polygons-sparse-2144`（2,048 点 + 64 长线 + 32 个 8–16 顶点、半径 700–1,200 星形大面 + 32 标签）；`multilingual-labels-2k`（2,048 带标签 POI 64×32 抖动网格 + 256 线 + 256 面，拉丁/简体中文/阿拉伯语/混排）；`mixed-vector-raster-25k`（15,000 点 + 6,250 线 + 3,750 面 + 250 标签 + 16×16 raster stand-in 描述符）；`authored-dense-city-1200`（1,000 建筑 landmass + 120 道路 river + 3 河流 river + 60 带 `canonical_name` POI + 17 带名大 landmass = 1,200 对象/77 标签，配方摘要 `96f6cc4c…c0485f75`，`Build` 明确抛 `NotSupportedException` 待 authored-package harness 物化）。
- 脚本：`CreateContinuousZoomScript`（81 zoom-in + 81 zoom-out = 162 步，zoom 0.05→16.0→0.05，1600×1000 logical px，中心在 extent 中心，无 LOD 阈值）；`CreateRepeatedPanScript`（12 列 × 4 行中心网，视野世界宽度=extent.Width/12；24 unseen + 11 cached-return + 12 new-region + 3 revisit-old = 50 步）；`CreateEditBoundaryProbes`（调用方传入候选 chunkWidth/Height/origin，不冻结 chunk 尺寸；2 x 线 + 2 y 线各 on/before/after ±1e-6×size + 2 角点 = 14 探针）；`CreateOverlayScript`（64 唯一选中索引 + 120 帧位姿描述符；本包无生产 overlay 渲染路径，不伪造耗时）。
- 确定性/测试：新增 `tests/WorldView.Presentation.Tests/Scene/Pra05FixtureSupportTests.cs` 12 条，覆盖目录完整性、计数精确、几何/标签锚点均位于 extent 内、重复构建 `ContentIdentity/LabelSourceFingerprint/LayoutInputsFingerprint/内容 SHA-256` 一致并钉住 5 个小夹具 + 100k 内容摘要（`pra05-fixture-content-v1`）、脚本步数/阶段/边界、raster stand-in 覆盖模式（Valid 236 / NoData 11 / ValidZero 9）、authored 配方计数与 `NotSupportedException`、SplitMix64/GUID 纯函数稳定性。
- 基线 harness 与证据：新增 `tests/WorldView.Desktop.Tests/Benchmarks/Pra05BaselineHarnessTests.cs`（默认 no-op；仅 `WV_PRA05_BASELINE_OUT` 设置时在 Headless Avalonia 会话内测量既有 `SnapshotSpatialIndex` / `ViewportQueryRegion.SelectVisibleCandidates` / `MapSceneRenderer.Draw` / PRA-04 label pipeline，记录构建耗时/分配/诊断、完整 zoom/pan 查询逐步候选数与耗时、渲染帧耗时/分配/标签统计；≤25k 夹具 full 模式执行 212 帧，100k/300k/500k 采样 5 zoom + 2 pan = 7 帧；`WV_PRA05_BASELINE_FIXTURES` 可筛夹具，`WV_PRA05_BASELINE_RENDER_MODE=compact` 可缩帧）。以 full 模式生成并提交 `docs/map-engine/PRA-05-FIXTURES-01-BASELINE-EVIDENCE-v0.1.json`（Windows 10.0.26300 x64 / .NET 11.0.1 / 20 逻辑处理器 / Debug；`generatedAtUtc=2026-12-28T09:34:24Z`，记录 9 个夹具：8 合成已测 + 1 authored 配方未物化）。
- 基线诊断摘要（单次测量，非阈值）：构建中位耗时 100k/300k/500k = 747.0/1,607.1/2,805.2 ms，索引构建 149.0/393.5/796.5 ms；连续缩放 162 步查询总耗时 = 1,127.6/2,978.2/5,864.2 ms（最大候选 100k/300k/500k 整幅 extent），重复平移 50 步 = 237.4/840.6/1,417.6 ms；渲染采样 7 帧总耗时 = 1,404.5/3,803.2/6,877.3 ms（p95 = 787.9/1,907.5/2,565.1 ms，帧总分配 204.7/408.7/946.8 MB）；≤25k 夹具全部 212 帧基线已记录（如 dense-urban-20k 7,713.3 ms / p95 100.3 ms，multilingual-labels-2k 3,111.5 ms / p95 38.2 ms，mixed-vector-raster-25k 6,117.7 ms / p95 115.1 ms）；所有已执行帧标签塑形失败数 0。`measurementPolicy.pendingPra05Metrics` 明确列出 chunk/fragment/Large Feature/LOD/cache/编辑失效/overdraw/macOS 尚未测量。
- 修复/对齐记录：初版 `large-polygons-sparse-2144` 大面半径 700–1,500 在 8 列网格下会越出规范 extent，已收窄到 700–1,200 并把顶点数改为 `rng.NextInt(8,17)` 与目录说明的 8–16 顶点一致（内容摘要更新为 `187ef251…1c0878`，specDigest `1577c716…c1450a8`）；同步修正测试中期发现的大面边界、编辑探针数量（14）与脚本返回计数（50 步）。
- 验证：夹具支持单测 12/12 通过；Debug 全量 `dotnet test WorldView.sln -c Debug` **2449 通过 / 0 失败**（新增 Presentation 12 条 + Desktop 1 条 env-gated harness no-op）；`scripts/build.ps1 -c Release` exit 0（0 错误），`scripts/test.ps1 -c Release --no-build` **2445 通过 / 0 失败**（4 条差异为既有 `#if DEBUG` 测试）。
- 待决事项：mixed vector + Field raster 范围需产品负责人选择方案 A（contract-level raster stand-in 描述符，当前实现，推荐用于本包）或方案 B（阻塞到 PRA-07 最小 Field 栅格呈现面）；authored dense-city `.wvproject` 实际物化 harness 待后续实现；V1 类型替身（建筑=landmass/道路=river）是否作为长期口径待确认。下一步为独立审查本包，随后 `PRA-05-DESIGN-01`，再请求 PRA-05 实现授权。
- 合并与工作方式（2026-12-28）：PR #137（`test(pra-05): add deterministic fixture catalog and baseline plan`，base `master`，head `feat/pra-05-fixtures-01`，提交 `aec84531`）exact-head CI run `52203935026` 的 `windows-latest / Debug` 与 `windows-latest / Release` 均成功；经用户提交 Ready 表单后合并，merge commit `84980652`，本地 `master` 已快进同步。按用户最新指示，后续工作直接在 `master` 上修改与提交，不再新建 PR（仅需要隔离实验时才建分支）。

## 10.122 PRA-05-DESIGN-01 实现级设计与任务书 — 2026-12-28

- 根据用户授权按 `PRA-05-ADMISSION-AUDIT-v0.1.md` 建议路径完成设计包；直接基于 `master @ 83edb2fe`，仅新增文档，不写 PRA-05 生产代码、不写测试代码、不冻结未测量的数值参数。
- 新增 `docs/map-engine/PRA-05-IMPLEMENTATION-DESIGN-v0.1.md`：逐条映射契约 §3–§16 到现有 `SceneSnapshot` / `SnapshotSpatialIndex` / `ViewportTransform` / `ViewportFrameInput` / `ViewportQueryRegion` / `MapSceneRenderer` / PRA-04 标签管线 / `PresentationRequestCoordinator` / `SceneSnapshotPublisher`；定义 V1 固定网格 `ChunkGridSpec`/`ChunkAddress`（半开点归属、闭包扩展几何候选、binary64 floor 语义、数值范围与溢出 fail-closed）、`ISceneCandidateQuery` 临时边界（包装现有 `SnapshotSpatialIndex`，不引入第二套空间索引）、确定性 `RenderFragment` 身份与 `pra05-clip-v1` 几何裁剪、可配置 Large Feature 路径、纯函数 `LodSelector`（初始直接选择/hysteresis/直接跨级/policy version 清空状态）、`PreparedSceneContent` 帧快照与 V1 集中源连续绘制规则（按源身份去重每要素最多画一次，避免跨 chunk 缝隙/双描；保留旧全量快照路径为回退与像素等价 oracle）、标签保持 PRA-04 全局 viewport-wide 且不每 chunk 生成、有界 `FragmentCache`/`ChunkSceneCache` 键与失效矩阵、异步准备代次/取消/原子发布/失败保留上一完整快照、诊断类别及 §12 参数待基准决定。设计记录不引入有损几何简化（V1 identity）与标签缩放阈值。
- 混合矢量+Field 栅格范围：采用用户接受的 **方案 A**（`mixed-vector-raster-25k` 仅用契约级 16×16 raster stand-in 描述符验证元数据/缓存键边界，不宣称真实 Field 栅格呈现）；真实栅格呈现、解码、采样、显示缓存留给 PRA-07，落地后必须用真实 Field 内容重跑该夹具并更新基线作为集成验收项。
- 新增 `docs/map-engine/PRA-05-DESIGN-01-TASKBOOK-v0.1.md`：P05-00 authored dense-city `.wvproject` 物化前置、P05-01 分区/地址、P05-02 候选查询边界/片段/Large Feature、P05-03 LOD 策略与选择器、P05-04 有界缓存、P05-05 准备协调器/快照/渲染器集成、P05-06 命中测试身份、P05-07 基准扩展与独立参数决策记录、P05-08 文档/验证/Windows 冒烟；列出 12 组强制验收测试门，显式覆盖准入审计第 10 项要求的确定性 LOD 状态、policy invalidation、fragment identity、chunk seam、有界缓存失效，并含 authored 夹具、标签全局性、异步 stale/原子发布、渲染器纯度和命中身份等价门。
- 状态：设计/任务书 **DELIVERED / PENDING PRODUCT-OWNER ACCEPTANCE**；PRA-05 仍为 **NOT ADMITTED / IMPLEMENTATION BLOCKED**，本包不构成设计通过或实现授权。单维护者自审记录为 `COMMENTED`，不是独立批准；Windows-only V1，macOS 门记录为 WAIVED。
- 验证：仅文档新增与 `plan.md` 更新，无生产/测试代码变更，无需运行构建/测试。

## 10.123 PRA-05 V1 Prepared 分块/LOD/缓存实现与基准证据（部分 gate，待独立审查）— 2026-12-28

- 按用户对 `PRA-05-DESIGN-01` 的 `go` 授权直接在 `master` 上实现（不建 PR）：基线 `7ac1ae46`，实现提交 `29e63abb`；报告 `docs/map-engine/PRA-05-IMPLEMENTATION-REPORT-v0.1.md`。
- 已交付 P05-01~P05-07：固定 `ChunkGridSpec`（半开点归属、负坐标 floor、闭包候选、上限/failure 类别）、`RenderFragment` 确定性身份与 `pra05-clip-v1` 裁剪、`LargeFeaturePolicy` 视口专用路径、纯函数 `LodSelector`（identity 策略）、条目+逻辑字节双上限 `FragmentCache`/`ChunkSceneCache`、`PreparedSceneContentBuilder` 与源顺序去重集中绘制、`ChunkPreparationCoordinator`（最新请求/generation 丢弃/失败保留/关闭取消）、`SceneSnapshot` Prepared 帧与 source rank、`MapSceneRenderer` 仅消费 DrawItems 的 Prepared 分支、`ViewportHitTest` Prepared eligible/覆盖范围外 Indeterminate 与 `SceneHitRanking` 源 rank。
- 测试：新增 Presentation `Pra05CoreContractTests` 18 条、Desktop `Pra05PreparedRenderingTests` 5 条（跨 chunk 像素等价去重、Large Feature 一次绘制、全局标签、命中等价与越界 fail-safe、renderer 纯消费）。Presentation 全量 491 通过；Debug 全解决方案 2472 通过 / 0 失败；Release 构建 0 错误、Release 全量 2468 通过 / 0 失败（少 4 条既有 `#if DEBUG`）。
- 基准：`Pra05BaselineHarnessTests` 升级 `pra05-baseline-v2`，注入基准专用配置（512 网格、span>4、4096 项/128 MiB 缓存，未冻结为生产默认），5 个 ≤25k 代表夹具全脚本（162 缩放 + 50 平移）生成 `docs/map-engine/PRA-05-BASELINE-EVIDENCE-v0.1.json`；参数候选/未决见 `docs/map-engine/PRA-05-PARAMETER-DECISION-v0.1.md`。
- 关键发现/阻塞：热平移 Prepared P95 约 0.5–35 ms，但最低缩放全图视角因逐 chunk 调用线性 `SnapshotSpatialIndex` 扫描，dense-urban-20k 最大单帧 33.5 s、mixed-25k 45.6 s；100k/300k/500k Prepared 基准尝试 >10 分钟被终止。P05-00 authored dense-city 尝试物化时被 `landmass` 强制非空 `canonical_name` 与"1,000 无标签建筑 + 77 标签源"配方冲突、且正式 building/road 类型未进入 V1 投影阻断，按任务书不发明格式而停止。Prepared 协调器未接入默认 `MapViewportBinding`/窗口运行时，默认仍走 legacy 路径；真实窗口行为未改变。
- 状态：**IMPLEMENTATION DELIVERED — PARTIAL GATES / PENDING INDEPENDENT REVIEW**；未完成项需产品决策（P05-00 配方/领域类型）、候选查询扩展性改造与后续复测；Field 栅格真实呈现留 PRA-07，macOS WAIVED。

## 10.124 PRA-05 候选查询扩展性修复与 8 合成夹具复测（c951b188）— 2026-12-28

- 按用户对上一轮建议的 `go` 授权，在 `master` 直接提交 `c951b188 perf(pra-05): use chunk-grid candidate index for prepared frames`，基于 `29e63abb`。
- 新增 `ChunkGridCandidateQuery`：每个源快照经 `ConditionalWeakTable` 懒构建一次网格桶候选索引（桶内按 ItemId ordinal 排序），多 cell 查询去重并保持 ItemId ordinal 排序，与线性 `SnapshotSpatialIndex.Query` 等价；`ChunkPreparationOptions.Query` 默认改用该查询，显式 `CandidateQuery` 仍可覆盖。新增 1 条等价性/单次构建 Presentation 测试（核心契约测试 19 条）。
- 重新生成 `docs/map-engine/PRA-05-BASELINE-EVIDENCE-v0.1.json`（`generatedAtUtc=2026-12-28T16:30:24Z`）：8 个合成夹具全部完成，包含 `formal-vectors-100k/300k/500k` 的 5 zoom + 2 pan Prepared 采样；`authored-dense-city-1200` 仍因 P05-00 阻塞不在其中。参数记录 `PRA-05-PARAMETER-DECISION-v0.1.md` 与实现报告 §6 已更新。
- 复测：dense-urban-20k 最大单帧准备 33,479.5 → 265.4 ms、缩放 162 步总 39,432.1 → 5,689.8 ms（平移总 654.7 → 32.9 ms）；mixed-vector-raster-25k 最大单帧 45,625.7 → 519.7 ms、缩放总 49,837.6 → 2,690.3 ms（平移总 891.0 → 48.7 ms）；100k/300k/500k Prepared 基准由 >10 分钟终止变为全部完成（8 夹具总运行 2m21s）。500k 最大单帧仍 28.7 s，主因变为恒等全细节下约 515k fragment/500k draw item 的构建与缓存驱逐，不再是候选扫描。
- 测试：Debug 全解决方案 **2473 通过 / 0 失败**（Presentation 492）；Release 构建 0 错误、Release 全量 **2469 通过 / 0 失败**（较 Debug 少 4 条既有 `#if DEBUG` 测试）。
- 状态：候选查询阻塞已解除；参数仍未冻结、Prepared 协调器仍未接入默认窗口运行时、P05-00 仍待产品决定；大夹具低缩放 fragment 生成成本列为下一性能评估项，整体仍待独立审查。

## 10.125 P05-00 authored dense-city 复查与取舍：延后补证 — 2026-12-28

- 按用户授权（"我没有这个能力决定，你来吧"）复查 P05-00 真实 `.wvproject` 物化路径并做端到端试验；探索代码与临时产物均未提交、已回滚，仓库生产代码保持 `9a78640c` 状态。
- 三项实测结论：① `AuthorFirstSliceGeometryUseCase` 与 `SqliteCoreDomainDatabase` 的 `FirstSliceGeometryRoles` 均按首批 required-roles-only 拒绝 `terrain_region`/`road` 几何组件，即使扩展 `MapSceneContentProjector` 也不可达，需改 FOUNDATION-01C 作者化与持久化契约；② 首批仅 `point_of_interest`/`river`/`landmass` 可作者化且三者 `canonical_name` 必填非空白，无法构造 1,000 个无标签几何建筑替身（会得到 1,200 个标签源而非 77）；③ 逐对象生产 authoring 每个对象追加完整 Map Initial State revision，1,200 对象实测运行超过 7 分钟未完成且中途 `project.sqlite` 已达 215 MB，属于 O(N²) 历史/存储膨胀，不适合作为仓库夹具或 CI 生成路径。
- 决定：P05-00 authored dense-city 包在 PRA-05 V1 延后，不宣称完成；不扩展作者化门禁、不提交伪造包或静默改标签计数。PRA-05 V1 证据由 8 个合成夹具 + Desktop Prepared 集成测试承担；重开需产品提供批量初始内容导入路径（多对象一次修订）或明确授权扩展首批作者化类型并通过契约评审。实现报告新增 §7，参数记录第 2.2 节/第 3 节同步；该取舍不降低运行时验收，500k fragment 成本、默认运行时接入与独立审查仍是后续阻塞项。

## 10.126 PRA-05 500k low-zoom Prepared fragment cost optimization — 2026-12-28

- 直接基于 `master @ 501c6918` 优化 Prepared 路径（不建 PR），保持 identity full-detail 语义、`pra05.fragment.v1/<sha256>` Fragment ID 规范、分块/裁剪语义、缓存容量与失效边界不变：`BuildDrawItems` 预解析源顺序整数 rank + `Array.Sort` 去重；`FragmentCacheKey` 改 `readonly record struct`、`FragmentCache.Set(key, fragment)` 复用 key；可见候选数超 `FragmentCache.MaxEntries` 的帧绕过 fragment 缓存；`ChunkGridCandidateQuery` cell 改存 ordinal 数组并排序去重；`RenderFragmentFactory` 对完全落入 clip 矩形的 line/polygon 走无裁剪快路径；`RenderFragment` 派生集合改 `IReadOnlyList` 去掉 `ToImmutableArray()` 拷贝；Fragment ID 改 `ArrayPool<byte>` UTF-8 canonical 字段 + `SHA256.HashData`（修正 header 为无前缀原始字节，新增 contained/clipped 精确 SHA-256 回归测试）。新增阶段计时 `CandidateQueryMilliseconds`/`ChunkBuildMilliseconds`/`DrawBatchMilliseconds` 及基准对应最大值字段。
- 复测（Debug 单次运行，同基准配置）：`formal-vectors-500k` 连续缩放 5 步总准备 49,457.5 → **12,354.2 ms**，最大单帧 28,700.83 → **6,781.87 ms**（约 4.0×/4.2× 降低），分阶段最大 candidate/chunk/drawBatch = 839.98/5,464.82/536.49 ms，renderMax 2,427.19 ms；fragment 缓存 miss/evict 1,041,469/1,027,026 → **1,820/0**（超 cap 帧绕过），chunk 缓存统计保持 52/5,128/2,881、peak 134,217,728；`dense-urban-20k` 总/最大 5,689.8/265.38 → 2,747.3/116.15 ms，`mixed-vector-raster-25k` 2,690.3/519.72 → 1,242.9/307.61 ms，100k/300k 总/最大 3,244.3/2,639.19 → 1,516.6/1,358.42 ms、9,360.1/7,096.88 → 4,441.6/3,968.98 ms。
- 重新生成 `docs/map-engine/PRA-05-BASELINE-EVIDENCE-v0.1.json`（`pra05-baseline-v2`，`generatedAtUtc=2026-12-28T18:28:18.0670566+08:00`）：8 合成夹具全部完成，总运行 1m19s；`authoredDenseCity` 说明同步为 `DEFERRED at P05-00 (2026-12-28 product decision)`。实现报告新增 §8，参数决策 §2 表/§2.2/§2.3/§3 同步。
- 验证：Presentation 493 通过；Desktop `Pra05PreparedRenderingTests` 5 通过；Debug 全解决方案 **2,474 通过 / 0 失败**；Release 构建 0 错误、Release 全量 **2,470 通过 / 0 失败**（少 4 条既有 `#if DEBUG` 测试）。
- 未决：500k 最大单帧 6.78 s 仍非可交互低缩放全图预算，剩余主因是 identity full-detail 下约 515k fragment/draw item 的 chunk 构建（5.46 s）；进一步降低需产品决定 LOD 简化/可见集策略/分批预算。默认运行时仍未接入 Prepared 路径、参数未冻结、独立审查未进行、authored 包延后未变；本记录不构成独立审查或生产验收。

## 10.127 PRA-05 lazy FragmentId — 2026-12-28

- 继续在 `master` 优化（不建 PR）：`RenderFragment.FragmentId` 从构造时预计算 SHA-256/hex 字符串改为基于不可变字段的懒计算 getter；`ComputeFragmentId` 调整为 `RenderFragmentFactory` internal 供 getter 使用。缓存旁路帧不再为 515k fragment 逐个计算 Fragment ID；任何读取身份的调用方仍得到相同 `pra05.fragment.v1/<sha256>`（精确 SHA-256 回归测试通过），identity full-detail 语义、分块/裁剪、缓存容量与失效边界不变。
- 复测（同配置 Debug 单次运行）：`formal-vectors-500k` 缩放总/最大 12,354.2/6,781.87 → **11,109.2/5,572.92 ms**（相对 `9a78640c` 的 49,457.5/28,700.83 ms 约 4.45×/5.15× 降低），分阶段最大 candidate/chunk/drawBatch 888.51/4,668.54/563.93 ms；`formal-vectors-100k` 总/最大 1,247.3/1,115.42 ms，`300k` 3,510.2/3,070.88 ms，`dense-urban-20k` 2,184.1/77.63 ms，`mixed-vector-raster-25k` 1,005.7/230.80 ms。
- 重新生成 `docs/map-engine/PRA-05-BASELINE-EVIDENCE-v0.1.json`（`generatedAtUtc=2026-12-28T19:06:58.0798251+08:00`，8 合成夹具，总运行约 1m14s）；实现报告新增 §9，参数决策 §2/§2.2/§2.3/§3 同步。
- 验证：Presentation 493 通过；Desktop `Pra05PreparedRenderingTests` 5 通过；Debug 全解决方案 **2,474 通过 / 0 失败**；Release 构建 0 错误、Release 全量 **2,470 通过 / 0 失败**（少 4 条既有 `#if DEBUG` 测试）。
- 未决：500k 最大单帧 5.57 s 仍非可交互低缩放全图预算，剩余主因是 identity full-detail 下约 515k fragment/draw item 的 chunk 构建（4.67 s）；进一步降低需产品决定 LOD 简化/可见集策略/分批预算。默认运行时仍未接入 Prepared 路径、参数未冻结、独立审查未进行、authored 包延后未变；本记录不构成独立审查或生产验收。

## 10.128 PRA-05 chunk candidate Large Feature exclusion + unindexed spans — 2026-12-28

- 基于 `master @ 3f6e13ad` 继续优化 chunk 构建（不建 PR）：定位到 500k 的 chunk build 主因是每个 chunk 重复遍历/分类跨越整图的 Large Feature（约 37,957 个 Large Feature 候选按 cell 重复出现）以及 cell 索引对大跨度条目的重复 ordinal；fragment 裁剪本身仅约 0.2 s。
- 实现：`ChunkGridCandidateQuery` 新增 internal `QueryNonLarge(snapshot, bounds, policy)` 与 `NonLargeChunkCandidateQuery`，按 `(snapshot, LargeFeaturePolicy)` 缓存非 Large Feature cell 索引，跳过 Large Feature（保留点永不分类为 Large Feature），并用已解析 `ChunkRange` 的 `LargeFeaturePolicy.IsLargeFeatureRange`；`SceneChunkBuilder.BuildChunk` 增加可选 `largeFeaturesAlreadyFiltered = false`（默认行为不变，Prepared 路径传 true，顶层仍统一收集去重并按 ItemId 排序生成 large fragments）；`GridCellIndex.Build` 将网格跨度 >256 cell 的条目放入 `unindexed` 重叠过滤列表，查询结果仍与线性索引逐项一致。
- 回归：新增 `ChunkGridCandidateQuery_HugeUnindexedBounds_StillMatchLinearIndex`；既有 Large Feature 去重测试验证点对象不被误分类且 chunk/draw 集合不变。
- 复测（Debug 单次运行，新证据）：`formal-vectors-500k` 缩放总/最大 11,109.2/5,572.92 → **5,746.7/3,575.07 ms**（初始 `9a78640c` 为 49,457.5/28,700.83 ms，约 8.6×/8.0× 降低），最大阶段 candidate/chunk/drawBatch = 1,079.92/2,026.79/472.33 ms；最大 fragment 515,442、Large Feature 37,957、chunk/fragment 缓存 hit/miss/evict/peak 完全不变。`100k` 728.4/593.91 ms，`300k` 2,211.5/1,665.55 ms，`dense-urban-20k` 2,321.6/88.69 ms，`mixed-25k` 1,176.8/132.88 ms。
- 重新生成 `docs/map-engine/PRA-05-BASELINE-EVIDENCE-v0.1.json`（`generatedAtUtc=2026-12-28T23:32:48.1645060+08:00`，8 合成夹具，约 1m18s）；实现报告新增 §10，参数决策 §2/§2.2/§2.3/§3 同步。
- 验证：Presentation 全量 **494 通过 / 0 失败**；Desktop `Pra05PreparedRenderingTests` **5 通过 / 0 失败**；Debug 全解决方案 **2,475 通过 / 0 失败**；Release 构建 0 错误、Release 全量 **2,471 通过 / 0 失败**（少 4 条既有 `#if DEBUG` 测试）。
- 未决：500k 最大单帧 3.58 s/总 5.75 s 仍非可交互低缩放全图预算，剩余为首次索引构建、identity full-detail 下 515k fragment 构建/内存压力与 CPU 软件光栅 ~3.18 s；进一步需 LOD 简化/可见集/缓存分批或渲染批处理决定。默认运行时接入 Prepared 路径、参数冻结、独立审查、authored 包延后均未变；本记录不构成独立审查或生产验收。

## 10.129 PRA-05 大帧 chunk 并行预构建与索引单飞 — 2026-12-29

- 基于 `master @ 6154fca0` 继续优化（不建 PR）：非 Large 索引缓存改 `Lazy<GridCellIndex>` 单飞并在 chunk 构建前预建；`BoundedLruCache`/`ChunkSceneCache` 新增 internal `TryPeek` 只读规划；无 fragment 缓存且可见 chunk ≥64、候选数 ≥20,000 的大帧先并行（最多 8 worker）预构建未命中 chunk，再按原顺序回放权威 `TryGet`/`Set`，保持 LRU 顺序/驱逐/统计/异常语义；`BuildChunk` fragment 列表按候选数预分配。
- 复测（新证据）：`formal-vectors-500k` 缩放总/最大 5,746.7/3,575.07 → **4,447.1/2,307.77 ms**（累计相对 `9a78640c` 49,457.5/28,700.83 ms 约 11.1×/12.4×），最大阶段 candidate/chunk/drawBatch = 900.39/1,211.31/553.15 ms；fragment 515,442、Large Feature 37,957 与 chunk/fragment 缓存 hit/miss/evict/peak 完全不变。`300k` 1,911.0/1,355.62 ms，`100k` 771.9/532.81 ms，`dense-20k` 2,380.1/74.10 ms，`mixed-25k` 999.5/96.61 ms；小夹具恢复串行后 long-corridors/large-polygons 最大 14.77/19.72 ms。
- 重新生成 `docs/map-engine/PRA-05-BASELINE-EVIDENCE-v0.1.json`（`generatedAtUtc=2026-12-29T01:46:17.5719248+08:00`，8 合成夹具，约 1m13s）；实现报告新增 §11，参数决策 §2/§2.2/§2.3/§3 同步。
- 验证：Presentation 全量 **494 通过 / 0 失败**；Desktop `Pra05PreparedRenderingTests` **5 通过 / 0 失败**；Debug 全解决方案 **2,475 通过 / 0 失败**；Release 构建 0 错误、Release 全量 **2,471 通过 / 0 失败**（少 4 条既有 `#if DEBUG` 测试）。
- 未决：500k 最大单帧 2.31 s/总 4.45 s 仍非可交互低缩放全图预算，剩余 candidate 0.90 s/chunk 1.21 s/CPU 软件光栅 2.38 s；并行受分配/GC 与 128 MiB 缓存保留限制收益中等；进一步需 LOD 简化/可见集/缓存分批/渲染批处理或 GPU 决策。默认运行时接入、参数冻结、独立审查、authored 包延后均未变；本记录不构成独立审查或生产验收。

## 10.130 PRA-05 渲染器 paint 缓存与 path 复用 — 2026-12-29

- 决策：保持 identity full-detail 语义，暂不引入有损 LOD/可见集简化，也不在未验证前切换默认 Prepared 运行时；先消除渲染阶段每要素重复创建 `SKPaint`/`SKPath` 的确定性分配，对 CPU/GPU 后端都有效。
- 实现：`MapSceneRenderer` 在 `DrawSnapshotContent` 单帧创建 `FramePaintCache`（按颜色缓存填充 paint、按颜色+设备线宽缓存描边 paint，帧末释放）；polygon/line 的 `SKPath` 提升到要素级并在每个 polygon/part `Reset()`（恢复 EvenOdd）；legacy 与 Prepared 共用。
- 复测（新证据）：`formal-vectors-500k` 缩放总/最大 **4,266.6 / 2,337.50 ms**（累计相对 `9a78640c` 49,457.5/28,700.83 ms 约 11.6×/12.3×），candidate/chunk/drawBatch 最大 907.56/1,025.79/543.63 ms；fragment 515,442、Large Feature 37,957、缓存 hit/miss/evict/peak 完全不变。定向 500k 渲染 renderMax 2,376→2,172 ms；全量证据因 CPU 软件光栅单次波动 renderMax 2,686.5 ms，不宣称稳定渲染收益。`dense-20k` renderMax 142.48→117.76 ms、`mixed-25k` 163.88→155.63 ms；`300k` 1,823.1/1,357.87 ms、`100k` 851.9/633.21 ms。
- 重新生成 `docs/map-engine/PRA-05-BASELINE-EVIDENCE-v0.1.json`（`generatedAtUtc=2026-12-29T01:54:45.2122837+08:00`，8 合成夹具，约 1m09s）；实现报告新增 §12，参数决策 §2/§2.2/§2.3/§3 同步。
- 验证：Presentation 全量 **494 通过 / 0 失败**；Desktop 全量 **575 通过 / 0 失败**；Debug 全解决方案 **2,475 通过 / 0 失败**；Release 构建 0 错误、Release 全量 **2,471 通过 / 0 失败**。
- 未决：500k 最大单帧约 2.34 s/总 4.27 s 仍非实时；后续需在 GPU 渲染后端、LOD/可见集简化、缓存/分批预算与默认运行时接入之间做产品/架构决定。默认运行时接入、参数冻结、独立审查、authored 包延后均未变；本记录不构成独立审查或生产验收。

## 10.131 PRA-05 Prepared 运行时接入 — 2026-12-29

- 基于 `master @ 79d61fae` 接入（不建 PR）：新增 `PreparedViewportSession` 管理每视口 Prepared 调度（相同 source/request 去重、latest-request-wins、发布器 `AllocateCandidateVersion` 单调版本、源/请求匹配才返回 Prepared 帧否则回退 base、失败保留上一帧、Reset/Dispose 失效）；`ChunkPreparationCoordinator` 增加可选版本提供器参数；新增可注入 `PreparedViewportRuntimeConfig`（`BenchmarkCandidate` 仍为候选值 + 75 ms 防抖）。
- `MapViewportBinding` 在 `RequestSceneAsync` 当前请求完成、`OnViewportChanged`、`SetCamera`、`ClearDemoScene`、`CaptureFrame` 默认相机后调度 Prepared，`CaptureFrame` 消费匹配请求的 Prepared 帧；`FramePublished` 经 `MapViewportControl.NotifyPreparedFrameAvailable` 投递 UI 重绘；关闭阶段先释放 Prepared 会话且不新增 `CloseStageLog` 项；`ProjectWorkspaceViewModel`/`Program` 在真实内容准备工厂下显式注入候选配置，无配置构造保持 legacy。
- 验证：Presentation 全量 **497 通过**；Desktop 全量 **577 通过**；Debug 全解决方案 0 错误、**2,480 通过 / 0 失败**；Release 0 错误、**2,476 通过 / 0 失败**（少 4 条既有 `#if DEBUG` 测试）。Windows 真实窗口冒烟 PASS：导出真实 `I7 populated map` 包，Debug 窗口打开地图显示 267%、场景已发布快照 v1、几何与标签正常；`−`→222%、`+`→267% 画面与读数同步重绘无异常。
- 文档：实现报告新增 §13，参数决策 §3 更新运行时注入与未冻结说明。
- 未决：参数未冻结、500k 最大单帧约 2.34 s 仍非实时、LOD/GPU 未启用、Prepared 延迟/内存待后续观测、独立审查未进行、authored 包延后；本记录不构成独立审查或生产验收。

## 10.132 PRA-05 渲染器帧级 SKPath 复用 — 2026-12-29

- 基于 `master @ 50c6e699`：`MapSceneRenderer.DrawSnapshotContent` 单帧 `using var scratchPath`，polygon/line 的 `DrawPolygonItem`/`DrawLineItem` 改用共享 scratch path 并在每个 polygon/part 前 `Reset()`（恢复 EvenOdd），消除每要素 `new SKPath()` 原生分配；绘制顺序与像素路径不变。
- 重生成 8 夹具证据（`generatedAtUtc=2026-12-29T01:45:22.2861962+00:00`）：500k 缩放总/最大 4,402.5/2,493.77 ms，Prepared 采样 renderMax 2,328.23 ms（上轮 2,686.53 ms），全帧 renderMax 2,507.05 ms；定向采样分配首帧 323.6→308.4 MB、末帧 120.0→104.0 MB；最大 fragment 515,442、Large Feature 37,957、chunk/fragment 缓存统计完全不变。
- 验证：Presentation 497；Desktop 577；Debug 全解决方案 2,480 通过 / 0 失败；Release 0 错误、2,476 通过 / 0 失败。实现报告新增 §14，参数决策 §2 证据时间/说明同步。
- 未决：500k 最大单帧约 2.3–2.5 s 非实时；参数未冻结、GPU/LOD 未启用、独立审查未进行、authored 包延后均未变。

## 10.133 PRA-05 真实窗口冒烟截图证据归档 — 2026-12-29

- 在 `master @ 4c70e207` 上复跑真实窗口冒烟并用 UI Automation + `Graphics.CopyFromScreen` 捕获真实窗口截图：`docs/map-engine/PRA-05-WINDOWS-REAL-WINDOW-SMOKE-v0.1/README.md` + `artifacts/real-window-zoom267-runtime.png`（实际读数 269%，初始取景）、`artifacts/real-window-zoomout-runtime.png`（224%，一次 `−`）。真实验证 `I7 populated map` 经 Prepared 运行时渲染、场景快照 v1 发布、缩放读数与画面同步重绘；同时记录当前窗口尺寸/DPI 下四标签可见，与 PRA-04 小窗口三标签差异来自视口/DPI 布局而非 PRA-05 标签语义变化。Gate 12 真实窗口截图证据补齐。

## 10.134 PRA-05 单维护者自审与 Gate 核对 — 2026-12-29

- 基于 `master @ de0b416e` 新增 `docs/map-engine/PRA-05-SELF-REVIEW-v0.1.md`：逐项核对 Gate 1–12 的测试/证据映射，记录 6 条自审评论（Publisher/Prepared 覆盖层权威、运行时参数未冻结、500k 非实时、authored dense-city 按 P05-00 延后、PRA-04 小窗口标签差异说明、测试补强）。
- 在 `Pra05PreparedRuntimeIntegrationTests` 增加 Prepared 渲染消费后 `Publisher.Current` 仍为源快照的断言（生产代码无改动）；定向 2 条集成测试通过。
- 状态明确为 **COMMENTED（单维护者自审）**，不构成独立审查、参数冻结或生产验收；独立审查仍待执行。

## 10.135 PRA-05 网格候选查询大结果 bitset 物化 — 2026-12-29

- 基于 `master @ 0024fdf5`：`ChunkGridCandidateQuery.GridCellIndex.Query` 多 cell 查询的 ordinal 收集量超过 4096 时，用 bitset 标记后按 ordinal 升序扫描物化，替代排序+去重；保持与线性索引一致的 ItemId ordinal 顺序与无重复语义，单 cell/小结果路径不变。
- 新增 `ChunkGridCandidateQuery_LargeMultiCellResult_UsesBitsetPathAndMatchesLinearIndex`（4,200 点 + 跨 cell 多边形去重）。评估过双遍 CSR cell 构建但 candidate 回退，未保留；最终保留 bitset 物化。
- 重生成 8 夹具证据（`generatedAtUtc=2026-12-29T07:07:18.9049599+00:00`）：500k 缩放总/最大 `3,960.14/2,151.78 ms`（上轮 4,402.5/2,493.77），candidate 最大 `798.42 ms`（上轮 1,011.37），chunk `1,142.31 ms`（单次波动），drawBatch `451.21 ms`，Prepared renderMax `2,033.25 ms`，全帧 renderMax `2,092.05 ms`；fragment/draw/LargeFeature/缓存统计不变。100k `599.33/475.70 ms`，300k `1,650.23/1,234.38 ms`。
- 验证：Presentation 498、Desktop 577、Debug 全解决方案 2,481 通过 / 0 失败；Release 2,477 通过 / 0 失败。实现报告新增 §15，参数决策 §2 表格/证据时间/候选查询修订同步，自审报告追加本轮更新说明。

## 10.136 PRA-05 低缩放可见集预算设计提案 — 2026-12-29

- 新增 `docs/map-engine/PRA-05-OVERVIEW-VISIBLE-SET-DESIGN-v0.1.md`（PROPOSAL / 未冻结 / 未实现）：针对 500k 低缩放下 515k fragment / 500k draw item 的 CPU 准备与渲染成本，比较继续 CPU 微优化、渐进部分帧、低缩放确定性可见集预算、GPU 四个方向，推荐 opt-in 的确定性可见集预算。
- 建议语义：仅当 `visibleCandidates.Count > MaxDrawItems` 时触发；静态世界空间排序（非点优先、RenderBounds 最大边长降序、ItemId ordinal 升序），候选 ≤ 预算时与 identity full-detail 逐项一致；预算候选值仅 5k/10k/20k/50k sweep，不冻结；选中集合同时作为 chunk 构建、绘制与命中权威；策略 key 进入 chunk 缓存键；标签保持 PRA-04 全局语义并记录待决项。
- 列出实现触点、V1–V7 验收门、预期与风险（点要素抽样分布、标签一致性、命中语义、候选查询 0.8s 仍可能为主瓶颈）。实现前默认运行时保持 identity；本记录不构成独立审查或生产验收。

## 10.137 PRA-05 低缩放可见集预算 opt-in 实现与 sweep — 2026-12-29

- 基于 `master @ 4bb446d3` 实现 `OverviewVisibleSetPolicy(PolicyVersion, MaxDrawItems)`、`ChunkPreparationOptions.OverviewVisibleSetPolicy?`、`PreparedSceneDiagnostics` 可见集字段（PolicyKey/Candidate/Selected/Suppressed/Selection ms）、`SelectedCandidateQuery` 与 `PreparedSceneContentBuilder.ApplyOverviewVisibleSet`：仅当候选超过预算时按“非点优先 → RenderBounds 最大边长降序 → ItemId ordinal 升序”选前 N 并按源顺序输出；候选 ≤ 预算直接返回原引用与 identity 一致。
- `ChunkSceneCacheKey` / `ChunkSceneProduct` / `SceneChunkBuilder.BuildChunk` 增加 `VisibleSetPolicyKey`（默认 `identity`）；选中集合同时作为 chunk 构建、Large Feature 收集、BuildDrawItems 与 Prepared 命中权威（`ViewportHitTest` 只枚举 DrawItems）；`PreparedViewportRuntimeConfig` 可注入但默认 `BenchmarkCandidate` / `Program` 仍 null = identity。
- 测试 +5：`Pra05CoreContractTests` 3 条（identity 等价与校验、确定性选择/仅选中 fragment、缓存按预算隔离）、`Pra05PreparedRenderingTests` 1 条（仅选中要素可命中、抑制要素 NoHit）、`Pra05BaselineHarnessTests` 1 条 env-gated sweep。验证：Presentation 501、Desktop 579；Debug 全解决方案 2,486 通过 / 0 失败；Release 2,482 通过 / 0 失败。
- 证据：`docs/map-engine/PRA-05-OVERVIEW-VISIBLE-SET-EVIDENCE-v0.1.json`（`generatedAtUtc = 2026-12-29T10:33:25.1034269+00:00`，3 夹具 × 4 预算，identity 基线未覆盖）。500k 预算 5k：缩放总/最大 `1,966.01/1,633.92 ms`（identity `3,960.14/2,151.78`），Prepared renderMax `366.09 ms`（identity `2,033.25`），maxFragments `0`、maxDraw `5,000`；预算 50k：renderMax `707.01 ms`、maxFragments `50,127`。候选查询仍约 `0.75–0.78 s` 为主瓶颈；chunkMax 5k/10k 仍 `230–246 ms`（构建 2,560 个空 chunk）。
- 风险/未决：5k/10k 在 300k/500k 选中的全部大形状走 Large Feature，点与细部被完全抑制、标签仍按全局源布局的视觉与产品语义未确认；点按 ordinal 补入分布不均；预算未冻结、默认运行时 identity；V7 真实窗口截图本轮未重采（默认 identity 由像素等价与全量回归覆盖）；独立审查未进行，本记录不构成独立审查或生产验收。
- 文档：实现报告新增 §16；参数决策新增 §2.4 并更新 §2.3/§3；自审报告 §5 追加更新说明（结论仍 COMMENTED）；设计文档状态更新为 IMPLEMENTED (opt-in candidate)/未冻结/默认 identity。

## 10.138 PRA-05 低缩放可见集 headless 画面复核 — 2026-12-29

- 基于 `master @ 00b4b22b`：基准 harness 的 `VisibleSetSweep_WhenEnabled_WritesSeparateEvidenceJson` 增加可选 `WV_PRA05_VISIBLE_SET_IMAGE_DIR`，对匹配夹具额外渲染 identity 与各预算首帧 PNG；不改变测试数量（仍 2 条 harness 定向测试）与默认证据 JSON 输出。
- 新增 `docs/map-engine/PRA-05-OVERVIEW-VISIBLE-SET-REVIEW-v0.1/README.md` 与 4 张 `formal-vectors-500k` headless PNG（`zoom=0.05`、`1600×1000`、identity/5k/20k/50k）。观察：四帧共享 5,000 条 PRA-04 全局标签并主导画面；5k 缺少部分淡绿色 `landmass` 填充、点与小几何被抑制，但无明显布局崩坏/空白；与 identity 任意 RGB 不同像素占比 5k `60.39%`、20k `20.75%`、50k `9.46%`（含底层差异导致的文字抗锯齿混色影响）。
- 该复核明确标注为 headless 单夹具单帧，不是真实窗口截图；未改变默认运行时 identity 与未冻结预算，未替代独立审查/产品验收。下一步可做：接入可配置运行时预算开关后做真实窗口低缩放验证，或继续优化候选查询（约 0.78 s 主瓶颈）/空 chunk 构建（5k 约 230 ms）。

## 10.139 PRA-05 候选查询全域跳过与可见集子集 chunk 查询优化 — 2026-12-29

- `SnapshotSpatialIndex` 新增 `GeometryBounds` 聚合属性（由 eligible 条目几何包围盒并集计算）；`ChunkGridCandidateQuery.Query` 在 `queryBounds` 完全包含 `GeometryBounds` 时直接 `QueryAll`，跳过网格索引并保持 ordinal 顺序。
- `GridCellIndex` 抽出 `BuildFromEntries`；`ChunkGridCandidateQuery` 新增 `CreateSelectedNonLargeQuery`/`SelectedNonLargeQuery`，仅对 visible-set 选中子集构建 non-Large 索引；`PreparedSceneContentBuilder.Build` 在可见集实际缩减候选时改用该查询，不再构建全量 non-Large 索引；identity 路径保持 `NonLargeChunkCandidateQuery` + 全量索引。
- 测试 +2（均在 `Pra05CoreContractTests`）：全域 GeometryBounds 跳过索引且结果顺序与线性一致；预算 1 选中 Large Feature 时仅选中项参与绘制且 `IndexBuildCount == 0`。定向测试 core 30 通过、harness 2 通过。
- 重生成证据：identity `generatedAtUtc = 2026-12-29T11:08:03.6629400+00:00`（`appliedRenderMode = full`），500k 缩放总/最大 `3,126.19 / 1,296.60 ms`（上轮 `3,960.14 / 2,151.78`），renderTotal/Max `4,812.64 / 1,826.21 ms`，candidateMax `540.59 ms`，chunkMax `841.93 ms`，maxFragments `515,442`；sweep `generatedAtUtc = 2026-12-29T11:05:15.7895337+00:00`，500k 预算 5k 缩放总/最大 `1,351.8 / 1,054.9 ms`、renderMax `423.8 ms`、chunkMax `6.5 ms`（上轮 `230.32 ms`），50k renderMax `708.5 ms`、maxFragments `50,127`、chunkMax `217.5 ms`；candidateMax 500k 约 `545–591 ms`（连续缩放非全域帧仍会构建一次网格索引）。
- 用当前代码重跑 headless 画面复核：已提交 4 张 `formal-vectors-500k` PNG 字节未变化，说明查询优化未改变首帧像素；该复核仍为 headless 单夹具单帧，非真实窗口截图。
- 验证：Presentation 503、Desktop 579；Debug 全解决方案 `2,488` 通过 / 0 失败；Release `2,484` 通过 / 0 失败。默认运行时仍 identity，预算未冻结；5k/10k 全部走 Large Feature、点与细部被抑制及标签/命中产品语义仍待确认；未进行独立审查。

## 10.140 PRA-05 运行时可见集预算开关与产品取舍 — 2026-12-29

- 产品取舍由实现方代为确定：默认运行时保持 identity full-detail；`WV_PRA05_VISIBLE_SET_BUDGET=<正整数>` 显式 opt-in 低缩放预算，首选评估值为 `50,000`（5k/10k 仅压力测试，20k 作为性能备选）；命中语义沿用“所见即可点”，PRA-04 全局标签与可见集一致性仍为待实现项。
- `PreparedViewportRuntimeConfig` 新增 `ParseVisibleSetBudget`、`OverviewVisibleSetPolicyVersion = pra05-overview-visible-set-v1`、`RecommendedOverviewVisibleSetBudget = 50_000`；`Program` 在 Prepared 运行时启用时读取该环境变量并注入 `BenchmarkCandidate with { OverviewVisibleSetPolicy = ... }`；`WV_PRA05_PREPARED_RUNTIME=0` 仍回退 legacy。
- 新增 `PreparedViewportRuntimeConfigTests.RuntimeConfig_VisibleSetBudget_IsOptInAndParsedDefensively`（默认 null、非法/零/负数回退、`" 50000 "` 解析）与 `Pra05PreparedRuntimeIntegrationTests.Binding_WithRuntimeVisibleSetBudget_PublishesReducedDrawItems`（预算 1、2 点仅绘制 1 点，诊断 selected=1/suppressed=1）。全量验证：Presentation 503、Desktop 581（Debug）/577（Release）；Debug `2,490` 通过 / 0 失败；Release `2,486` 通过 / 0 失败。
- 文档：实现报告新增 §18 并补集成测试说明；参数决策 §3 更新运行时注入方式；设计文档状态引用 §16–§18。限制：尚未用该开关做 500k 真实窗口截图，预算未冻结，独立审查未进行。

## 10.141 PRA-05 候选查询复用 non-Large 索引 — 2026-12-29

- `ChunkGridCandidateQuery.GridCellIndex` 记录 large 策略排除的 ordinal，新增 `QueryIncludingExcludedLarge` 按 ItemId ordinal 归并 non-Large 索引结果与 excluded Large 条目；`ChunkGridCandidateQuery.QueryWithLargeFeaturesForPolicy` 在全域捷径之外复用 `GetOrCreateNonLargeIndex`；`PreparedSceneContentBuilder.Build` 对 grid query 使用该组合查询。identity 后续非全域帧不再重建完整网格索引。
- 新增 1 条 `Pra05CoreContractTests`：`PreparedScene_WithGridQuery_ReusesNonLargeIndexForInteriorFrame`（全域帧后内部视口帧仍绘制 2 项、LargeFeatureFragment 1、`IndexBuildCount == 0`）。
- 证据：identity `generatedAtUtc = 2026-12-29T12:05:00.8264579+00:00`（full），500k prepTotal/Max `2,852.82 / 1,428.14 ms`、candidateMax `2.47 ms`（上轮 `540.59 ms`）、chunkMax `937.79 ms`、renderTotal/Max `5,548.68 / 2,135.46 ms`；sweep `generatedAtUtc = 2026-12-29T12:05:39.9558709+00:00`，500k 5k `838.7 / 541.3 ms`、renderMax `415.2 ms`、candidateMax `530.1 ms`、chunkMax `7.4 ms`；50k `1,141.9 / 502.5 ms`、renderMax `692.9 ms`、fragments `50,127`。visible-set 非全域候选查询仍需首次构建 nonLarge 索引（约 0.49–0.53 s）；渲染耗时受当前机器负载影响偏高。
- 验证：`Pra05CoreContractTests` 31；Presentation 504、Desktop 581（Debug）/577（Release）；Debug 全解决方案 `2,491` 通过 / 0 失败；Release `2,487` 通过 / 0 失败（首次运行有 1 条未复现失败，原样重跑全量通过）。默认运行时 identity、预算未冻结与未独立审查状态不变。

## 10.142 PRA-05 visible-set 候选查询改用线性源索引 — 2026-12-29

- `ChunkGridCandidateQuery` 新增 `QueryLinearOrAll`；`PreparedSceneContentBuilder.Build` 在 `OverviewVisibleSetPolicy is not null` 时走该单次候选查询（全域 `QueryAll`、否则 `SnapshotSpatialIndex.Query` 线性扫描），避免为不会被选中子集 chunk 复用的全量网格索引付费；identity 仍走 §19 的 nonLarge 索引复用。
- 扩展现有 `OverviewVisibleSet_WithLargeFeature_BuildsSelectedSubsetOnly_WithoutFullGridIndex`：增加内部视口帧断言，仍只绘制 Large Feature 且 `IndexBuildCount == 0`（测试数量不变，core 31）。
- 重生成 sweep：`generatedAtUtc = 2026-12-29T12:15:45.4244177+00:00`；500k candidateMax 从 `491.9–530.1 ms` 降至 `33.4–38.2 ms`（100k `5.9–9.9 ms`、300k `19.6–24.0 ms`）；500k 5k prepTotal/Max `1,236.0 / 701.5 ms`、renderMax `662.2 ms`、chunkMax `12.5 ms`；50k `1,532.3 / 578.1 ms`、renderMax `1,080.3 ms`、chunkMax `101.6 ms`。本轮绝对渲染耗时受机器负载影响偏高，未作为回归依据。
- 验证：Debug 全解决方案 `2,491` 通过 / 0 失败；Release `2,487` 通过 / 0 失败（Presentation 504、Desktop 581/577）。默认 identity、预算未冻结、独立审查未进行。

## 10.143 PRA-05 低缩放性能模式加入设置页并持久化 — 2026-12-29

- 新增应用级设置存储 `WorldView.Desktop.Settings`：`JsonAppSettingsStore` 将偏好保存到 `%LOCALAPPDATA%/WorldView/preferences/app-settings.json`（与最近项目同一应用级根目录，损坏/不可用时静默回退默认值）；`AppSettingsService` 提供默认关闭的低缩放大图性能模式开关、50000/20000 预算选项与 `EffectiveVisibleSetPolicy`。
- 设置页 `ProjectWindow.axaml` 替换占位卡片：加入“低缩放大图性能模式”开关、最大绘制要素数下拉（50,000 推荐 / 20,000 更省性能）与“设置已保存在本机；重新打开地图后生效。”说明；ViewModel 暴露双向绑定属性并同步持久化。
- `Program` 注册 `JsonAppSettingsStore`/`AppSettingsService` 并传入 `ProjectWorkspaceViewModel`；每次创建新地图视口 Binding 时按当前设置生成 Prepared 运行时配置。显式有效的 `WV_PRA05_VISIBLE_SET_BUDGET` 仍优先于设置页偏好（开发/测试覆盖），`WV_PRA05_PREPARED_RUNTIME=0` 仍回退 legacy。
- 新增 3 条 Desktop 测试（`AppSettingsTests`）：JSON 默认值与损坏文件回退；服务持久化往返与策略开关；设置页 ViewModel 更改持久化并驱动新地图配置，且环境变量覆盖优先。验证：Debug 全解决方案 `2,494` 通过 / 0 失败（Desktop `584`，首次全量有一条既有运行时集成测试发布超时，定向重跑通过后全量通过）；Release 全解决方案 `2,490` 通过 / 0 失败（Desktop `580`）。提交推送 master（不建 PR）。

## 10.144 PRA-05 可见集预算下标签与绘制集合一致 — 2026-12-29

- `PreparedSceneContent` 新增 `VisibleLabelSourceIds` 与 `VisibleLabelFilterIdentity`：仅当预算实际抑制候选时，由选中 draw item 源对象的 `ObjectIdentityId` 生成不可变过滤集合与布局缓存判别；identity/未超预算保持 null/`global` 与全局标签像素等价。`SceneSnapshot` 继续保留全局 `Labels` 与 `LabelSourceFingerprint` 不变式。
- `MapLabelRenderPipeline.Draw` 在渲染消费边界按可见集源 ID 过滤标签候选；`ViewportLayoutCacheKey` 增加 `LabelFilterIdentity` 避免缓存串用。重采 500k headless 复核图（identity 字节未变，5k/20k/50k 更新），与 identity 任意 RGB 差异 5k `61.86%`、20k `26.00%`、50k `15.57%`（标签过滤后差异上升）；文档同步复核 README、设计 §8、参数决策、自审、实现报告 §22。
- 新增核心与桌面测试各 1 条：预算抑制时只保留选中源对象标签、identity 仍为全局；预算 1 时 2 条标签仅布局绘制 1 条。另将 `Pra05PreparedRuntimeIntegrationTests` Prepared 帧等待截止时间 10 s 放宽为 30 s（此前全量并行高负载下反复偶发超时）。验证：Debug 全解决方案 `2,496` 通过 / 0 失败（Presentation `505`、Desktop `585`）；Release 全解决方案 `2,492` 通过 / 0 失败（Presentation `505`、Desktop `581`）。

## 10.145 PRA-05 设置页真实控件绑定验证 — 2026-12-29

- 设置页控件补充 `x:Name`：`LowZoomPerformanceModeCheckBox`、`LowZoomBudgetComboBox`、`SettingsStatusText`，视觉与行为不变。
- 新增 `ProjectWindowLayoutTests.SettingsPage_BindsLowZoomControls_AndPersistsChanges`：在 headless 真实 `ProjectWindow` 中切到 Settings 页，验证控件可见、默认关闭时预算下拉 `IsEffectivelyEnabled=false`、通过真实 CheckBox/ComboBox 修改后 ViewModel 状态与 JSON 偏好持久化同步，状态文案包含“重新打开地图后生效”。验证：Debug 全解决方案 `2,497` 通过 / 0 失败（Desktop `586`、Presentation `505`）；Release 全解决方案 `2,493` 通过 / 0 失败（Desktop `582`、Presentation `505`）。真实桌面窗口截图仍未执行。

## 10.146 PRA-05 设置页真实桌面窗口验证 — 2026-12-29

- 在真实 Debug `WorldView.Desktop.exe`（Windows 11）通过 UI Automation + 截图观察完成冒烟：Settings 页默认关闭时开关 false、预算下拉禁用显示 50,000、状态文案正确；真实切换开启并选择 20,000 后 AX 与磁盘 `%LOCALAPPDATA%\WorldView\preferences\app-settings.json` 同步为 true/20000；关闭重启重开项目后设置恢复；在开启状态下打开 `I7 populated map` 成功发布场景（快照 v1、267%）无异常。测试后将本机偏好文件删除恢复默认关闭。
- 记录 `docs/map-engine/PRA-05-SETTINGS-SMOKE-v0.1/README.md`（无二进制截图；验证真实窗口控件/持久化/重启恢复/带设置打开地图，不代表 500k 真实窗口低缩放截图或独立审查）。

## 10.147 PRA-05 sweep 证据补充标签过滤统计 — 2026-12-29

- `Pra05BaselineHarnessTests` 的 Prepared 脚本测量补充标签统计字段（标签渲染帧数、抑制帧标签候选 min/max、最大绘制数、可见集抑制数/标签源数/期望可见标签候选数），并重跑全量可见集 sweep 写入 `PRA-05-OVERVIEW-VISIBLE-SET-EVIDENCE-v0.1.json`（`generatedAtUtc = 2026-12-29T13:15:07.8088241+00:00`）。
- 关键发现：500k 夹具 5000 条标签全在点对象，预算非点优先导致 5k/10k/20k/50k 被抑制帧标签候选均为 0；100k 预算 50k 时被抑制帧仍有 180 条标签候选、最多绘制 91 条；`multilingual-labels-2k` 未超预算保持 2048 条不变。该结果显示标签过滤真实生效，同时暴露 500k 合成夹具低缩放无标签的产品取舍（是否给标签/点保留预算比例待决定）；预算仍未冻结、默认 identity、独立审查未进行。同步更新复核 README、实现报告 §25。验证：Debug 全解决方案 `2,497` 通过 / 0 失败（Desktop `586`、Presentation `505`）；Release 全解决方案 `2,493` 通过 / 0 失败（Desktop `582`、Presentation `505`）。

## 10.148 PRA-05 可见集策略 v2 为带标签对象预留 10% 预算额度 — 2026-12-29

- `OverviewVisibleSetPolicy` 新增 `ReservedLabelBudgetFraction = 0.10`，策略版本升为 `pra05-overview-visible-set-v2`（`PreparedViewportRuntimeConfig` 与 harness 同步）；候选超预算时先按原排序键为带 PRA-04 标签候选的对象保留至多 `max(1, floor(MaxDrawItems × 10%))` 个槽位，再按非点/最大边长/ordinal 填满预算。10% 为保底额度，标签对象在原排序中靠前时仍可额外入选。
- 新增 `Pra05CoreContractTests.OverviewVisibleSet_ReservesLabelQuota_ForLabeledPoints`：100 个无标签非点 + 20 个带标签点、预算 50，选中 50 项中恰保留 5 个带标签点且其标签源进入可见集。
- 重跑全 8 夹具 × 4 预算 sweep 并更新证据 `PRA-05-OVERVIEW-VISIBLE-SET-EVIDENCE-v0.1.json`（`generatedAtUtc = 2026-12-29T15:16:02.0558000+00:00`）：500k 被抑制帧标签候选数 5k/10k/20k/50k 恢复为 `500/1000/2000/5000`（最多绘制 `162/209/243/266`）；100k `500/1000/1000/1000`；300k `500/1000/2000/3000`；`multilingual-labels-2k` 未超预算保持 2048。500k renderMax `368.6/353.8/481.2/951.1 ms`、prepMax `542.7/554.9/540.4/545.8 ms`。重采 500k headless 复核图（identity 字节未变，5k/20k/50k 更新），与 identity 像素差异 5k `61.87%`、20k `27.28%`、50k `10.01%`。
- 同步更新复核 README、设计 §3.2、参数决策、自审与实现报告 §26。验证：Debug 全解决方案 `2,498` 通过 / 0 失败（Presentation `506`、Desktop `586`）；Release 全解决方案 `2,494` 通过 / 0 失败（Presentation `506`、Desktop `582`）。预算仍未冻结、默认 identity、真实窗口低缩放截图与独立审查未进行。

## 10.149 PRA-05 可见集 v2 部分选择与 under-budget 子集查询优化 — 2026-12-29

- `PreparedSceneContentBuilder.ApplyOverviewVisibleSet` 用确定性原地部分选择 `SelectTopK`（median-of-three + 深度回退排序 + `k==1` 最小值）替代全量 `Array.Sort(keys)`：先选带标签前 `quota`，再压缩未选键选剩余槽位，最终按 ordinal 归位；选择集合语义不变。
- 可见集策略启用（含候选未超预算/画面等同 identity 的帧）时，chunk 路径使用 `ChunkGridCandidateQuery.CreateSelectedNonLargeQuery(selectedCandidates, ...)` 构建当前可见子集网格索引，不再经 `NonLargeChunkCandidateQuery` 调用 `GetOrCreateNonLargeIndex` 构建全快照 non-Large 索引；默认 identity 路径不变。基准记录新增 `maxVisibleSetSelectionMs`；新增 `OverviewVisibleSet_UnderBudget_DoesNotBuildFullGridIndex`（6 点、预算 100，断言 `IndexBuildCount == 0`）。
- 重跑全 8 夹具 × 4 预算 sweep 更新 `PRA-05-OVERVIEW-VISIBLE-SET-EVIDENCE-v0.1.json`（`generatedAtUtc = 2026-12-29T15:33:26.4952127+00:00`）：500k prepMax 5k/10k/20k/50k 降至 `147.1/150.8/251.7/425.4 ms`（此前 `542.7/554.9/540.4/545.8 ms`），选择最大 `112.2/97.5/112.8/100.5 ms`；标签候选/绘制统计保持 `500/1000/2000/5000`、`162/209/243/266`；renderMax `365.1/324.8/556.1/699.7 ms`（渲染未变）。重生成 500k 复核图到临时目录，4 张 PNG SHA-256 与已提交图完全一致。
- 同步更新设计 §3.2、复核 README、参数决策、自审与实现报告 §27。验证：Debug 全解决方案 `2,499` 通过 / 0 失败（Presentation `507`、Desktop `586`）；Release 全解决方案 `2,495` 通过 / 0 失败（Presentation `507`、Desktop `582`）。预算仍未冻结、默认 identity、真实窗口低缩放截图与独立审查未进行。

## 10.150 PRA-05 复核 P3 修复：预算规范化、部分选择精确对照与策略缓存身份 — 2026-12-29

- P3-01：`AppSettingsService` 新增 `IsSupportedBudget`；`JsonAppSettingsStore.Load` 将不在 `BudgetOptions` 中的预算规范化为默认 `50,000`，`SetLowZoomMaxDrawItems` 拒绝不受支持值并抛 `ArgumentOutOfRangeException`；`AppSettingsTests` 新增 `JsonStore_NormalizesUnsupportedBudgetToDefault`、`Service_RejectsUnsupportedBudget`（5 条通过），消除手工编辑 JSON 时设置页显示与实际预算不一致。
- P3-02：`Pra05CoreContractTests` 新增 `OverviewVisibleSet_PartialSelection_MatchesFullSortReference_ForLargeCandidateSet`（80 候选/60 带标签源，预算 `1/5/25/50`），覆盖 `SelectTopK` 分区路径，与完整排序参考实现精确断言 `DrawItems` 的 `ItemId` 序列和 `VisibleLabelSourceIds` 一致（Core 35 条通过）。
- P3-03：`OverviewVisibleSetPolicy.IdentityKey` 改为 `{PolicyVersion}:max={MaxDrawItems}:labelReserve={ReservedLabelBudgetFraction:0.00}`，当前 `pra05-overview-visible-set-v2:max=<budget>:labelReserve=0.10`；同步设计 §3.1/§3.4、复核 README、参数决策、自审与实现报告 §28，复核报告追加 §6 处理状态。
- 重跑全 8 夹具 × 4 预算 sweep 更新证据 `PRA-05-OVERVIEW-VISIBLE-SET-EVIDENCE-v0.1.json`（`generatedAtUtc = 2026-12-29T15:48:03.1638500+00:00`）：500k 标签候选/最多绘制 `500/1000/2000/5000`、`162/209/243/266` 不变；prepMax `146.2/182.5/242.7/418.9 ms`，选择最大 `113.0/116.0/107.2/168.5 ms`，renderMax `256.2/381.1/458.9/844.1 ms`。验证：全量 Debug `2,502` 通过 / 0 失败（Desktop 588、Presentation 508）；Release `2,498` 通过 / 0 失败（Desktop 584、Presentation 508）。预算仍未冻结、默认 identity、500k 真实窗口低缩放截图与独立审查仍未进行。
## 10.151 PRA-05 独立第三方审查交接说明 — 2026-12-30

- 新增 `docs/map-engine/PRA-05-INDEPENDENT-REVIEW-HANDOFF-v0.1.md`：钉定审查对象 `c714d7e2`（被审代码 `67cc1e2f`），汇总审查范围、核心实现位置、现有验证/证据快照、只读核验命令（sweep 输出到仓库外临时目录）、重点审查问题、已知限制（独立审查未执行、500k 真实窗口低缩放截图未做、authored dense-city 延后、GPU 暂缓、预算未冻结/默认 identity）与期望交付格式。
- 用途：交给独立第三方审查者执行只读审查；本交接说明不构成审查通过、参数冻结或生产验收，工作区干净，提交推送 `master`。

## 10.152 最小地图编辑垂直切片：选择/检查、创建点、移动、删除与 Undo/Redo — 2026-12-30

- 新增 Application 用例 `MapEditingUseCase`：显式初始化空白地图（声明默认范围 `-1000..1000` 并安装最小要素 `1` 的精度配置）、创建点（自动命名 `Point N`）、移动点（复用几何组件身份发布新的不可变几何 Asset 并追加完整 Initial State revision）、删除对象（从 active revision 移除成员）、Undo/Redo；所有写入均经 Domain 服务与正式 revision/Asset 校验，不直接写表，坐标按精度 profile 的 decimal 网格量化。
- Desktop 编辑器：`MapViewportControl` 新增左键命中选择、创建点工具标记/预览、点拖动预览与释放提交；`ProjectWorkspaceViewModel` 接入编辑就绪状态、对象 Inspector（名称/类型/坐标）、创建/移动/删除/撤销/重做与状态提示；`ProjectWindow` 增加工具按钮、右侧 Inspector 与空白地图“初始化编辑”入口，支持 Ctrl+Z/Ctrl+Y 与 Delete。
- 新增 `MapEditingEndToEndTests`（用例级创建/移动/删除/Undo/Redo/关闭重开，以及 Desktop ViewModel/真实快照/命中链路）与 2 条 `MapViewportControlInputTests`（创建点工具左键请求且不平移、选择工具空白点击清除选择）；Debug 全解决方案 `2,506` 通过 / 0 失败（Desktop 592），Release `2,502` 通过 / 0 失败（Desktop 588）。
- 范围限制：最小切片仅支持点对象移动，创建/移动仅作用于可编辑地图（已有内容但无编辑精度的地图会提示无法初始化）；暂未加入属性编辑、线/面创建、真实窗口 GUI 冒烟与独立审查；初始化会产生正式范围 revision，因此可被 Undo 撤销。提交推送 `master`（不建 PR）。

## 10.153 最小地图编辑器：对象名称属性编辑 — 2026-12-30

- `MapEditingUseCase` 新增 `RenameObjectAsync`：仅重写当前 Object Definition 的 `canonical_name`（trim 后禁止空名），保留其余 descriptor 字段，经 `ObjectDefinitionService.EditDefinition` 的 expected-hash CAS 正式写入；不直接改表。定义编辑属于 retroactive current-definition，不进入 Initial State revision Undo/Redo 历史。
- Inspector 增加可编辑名称文本框、`保存名称` 按钮与 Enter 提交；`ProjectWorkspaceViewModel.SaveSelectedObjectNameAsync` 校验空名/未变化，保存后刷新 Inspector、场景快照与地图标签，并在失败时恢复权威名称。
- 扩展 `MapEditingEndToEndTests`：用例级验证重命名、CAS 前空名校验、其他定义字段保留与关闭重开后的名称持久化；Desktop 验证名称保存驱动场景标签更新（`Point 1` → `Spring`）且点位不变。验证：Debug 全解决方案 `2,506` 通过 / 0 失败（Desktop 592），Release `2,502` 通过 / 0 失败（Desktop 588）。限制：名称编辑不进入 Undo/Redo 栈；其他属性字段与线/面创建仍待后续切片。

## 10.154 最小地图编辑器 M1：线/面创建闭环与初始化基线保护 — 2026-12-30

- `MapEditingUseCase` 新增 `CreateLineAsync`（`river` / `line_string`，至少 2 个不同顶点，自动命名 `River N`）与 `CreateLandmassAsync`（`landmass` / `polygon`，至少 3 个不同顶点并自动追加首点闭合环，自动命名 `Island N`）；顶点按精度 profile 量化、校验范围并按连续重复顶点归类，统一经 `AuthorFirstSliceGeometryUseCase` 正式路径发布不可变 Asset 与 Initial State revision。初始化后的 extent 基线 revision 通过 `IsAuthoringBaselineRevision` 识别：`CanUndo=false`，`UndoAsync` 拒绝撤回到未初始化状态，空地图初始化为不可被编辑器 Undo 撤销的基线。
- `MapViewportControl` 扩展 `MapEditTool` 为 `Select / CreatePoint / CreateLine / CreatePolygon`：线与面工具左键单击追加顶点、鼠标移动显示橡皮筋预览（面额外显示闭合预览线）、`Backspace` 删除上一顶点、`Enter` 或双击提交、`Esc` 取消草稿，提交/取消后清空草稿；右键平移与现有选择/点拖动路径保持不变。`ProjectWorkspaceViewModel` 增加 `CreateLineAsync/CreatePolygonAsync`，选中线/面时 Inspector 显示类型（`线（river）`/`面（landmass）`）与坐标 `—`，支持选择后改名、删除、Undo/Redo 与关闭重开；`ProjectWindow` 工具栏增加 `＋ 线`、`＋ 面` 按钮并绑定草稿事件与状态提示。
- 测试：`MapEditingEndToEndTests` 更新初始化基线断言并新增 `ApplicationWorkflow_CreatesLineAndLandmass_AndKeepsInitializationAsBaseline`（线/面 envelope body、无效顶点/越界拒绝、删除/Undo 回到基线后不可再撤销、Redo 恢复）；Desktop ViewModel 流程补充线/面创建、快照条目与标签、改名、删除、Undo 恢复；`MapViewportControlInputTests` 新增 3 条草稿输入测试（线：加顶点/Backspace/Enter 提交；面：不足 3 点不提交/Esc 取消/3 点提交；双击提交且不重复末顶点）。验证：Debug 全解决方案 `2,510` 通过 / 0 失败（Desktop 596），Release `2,506` 通过 / 0 失败（Desktop 592）。
- 范围限制：线/面暂不支持移动或顶点编辑（M4）；名称编辑仍不进入 Undo/Redo 栈；未做真实窗口 GUI 冒烟与独立审查；GPU 继续后置。提交推送 `master`（不建 PR）。

## 10.155 最小地图编辑器 M2：内容列表导航、Inspector 完善与 ProjectWindow 交互测试 — 2026-12-30

- `MapEditingUseCase` 新增 `ReadActiveObjects(projectId, mapId)`，按 active revision 成员顺序返回 `IReadOnlyList<MapObjectEditInfo>`（抽出 `ReadObjectInfoCore` 供单对象查询与列表查询复用）。Desktop 新增 `MapObjectListItem` 记录，`ProjectWorkspaceViewModel` 增加 `MapObjects`/`HasMapObjects`/`MapObjectSummaryText`（`0 个对象` 或 `共 N 个对象：点 X · 线 Y · 面 Z`，其他类型追加 `· 其他 K`）/`SelectedMapObjectListItem`/`SelectedObjectHint`；列表在 `RefreshEditingState` 中先于 Inspector 重建，列表选中与 `SelectObject` 双向同步（防递归保护，列表重建导致的空选中不误清当前选中），并在选中点/线/面时给出对应操作提示。
- `ProjectWindow` Inspector 增加“内容”面板（摘要、带类型徽标的 `MapObjectList`、空态提示），对象属性区使用动态 `SelectedObjectHint`，新增 `InspectorDeleteButton`（复用 `OnDeleteSelectedClick`）与空态文案；未改变 `EditorPage` 网格与 `ViewportBorder` 直接子元素关系。
- 测试：`MapEditingEndToEndTests` 的 Desktop VM 流程补充列表空态、类型徽标/摘要、列表选中同步、改名刷新、删除/Undo/Redo 与列表切换断言；新增 `MapEditorWindowInteractionTests` 一条真实 SQLite + 真实 VM + `ProjectWindow` headless 交互流程：初始化编辑 → `＋ 线` 画布左键加点/Backspace/Enter 提交 → `＋ 面` 提交 → 内容列表选中 → Inspector 改名保存 → Inspector 删除 → 工具栏 Undo，并断言状态、快照与列表。测试宿主无主题/控件模板，按钮通过 `Button.ClickEvent` 触发生产 XAML Click handler、列表在无 `ListBoxItem` 视觉容器时通过 `SelectedItem` 走双向绑定与 VM 选中路径，画布与键盘输入使用真实 headless 指针/键盘事件。验证：Debug 全解决方案 `2,511` 通过 / 0 失败（Desktop `597`），Release 全解决方案 `2,507` 通过 / 0 失败（Desktop `593`）。
- 范围限制：内容列表暂无分组/搜索/过滤，多选与批量操作未做；线/面移动与顶点编辑仍在 M4；未做真实窗口 GUI 冒烟与独立审查；GPU 继续后置。提交推送 `master`（不建 PR）。

## 10.156 最小地图编辑器 M3（一）：当前视口导出 PNG — 2026-12-30

- 新增 `MapViewportPngExporter`：在 UI 线程经 `MapViewportBinding.CaptureFrame` 捕获当前视口帧，使用离屏 Skia 表面按逻辑尺寸 × `RenderScaling` 绘制（复用 `MapSceneRenderer`，包含几何与标签，不含选择环/草稿等编辑叠加），编码为 PNG 并先写临时文件再原子替换目标，返回像素尺寸与字节数；绑定已关闭或没有可绘制画面时明确报错。
- `ProjectWorkspaceViewModel.ExportSelectedViewportPng(path)` 复用当前选中工作区的存活 Binding 导出并更新状态栏；`ProjectWindow` 工具栏新增 `导出 PNG` 按钮（`ExportViewportButton`），经系统保存对话框选择本地路径（建议文件名取地图名并清理非法文件名），取消不写文件，失败在状态栏提示，成功提示文件名与像素尺寸。
- `MapEditorWindowInteractionTests` 扩展：在完成线/面创建、改名、删除与 Undo 后导出当前视口，验证 PNG 签名、解码像素尺寸与导出结果一致且图像包含非背景地图内容，并验证状态提示。验证：Debug 全解决方案 `2,511` 通过 / 0 失败（Desktop `597`），Release 全解决方案 `2,507` 通过 / 0 失败（Desktop `593`）。
- 范围限制：M3 剩余项（生成可导出的大型 `.wvproject` 夹具、500k 低缩放真实窗口验收与基于证据的预算默认策略决策）尚未完成；真实保存对话框与真实窗口导出未做 GUI 冒烟；预算仍未冻结、默认 identity。

## 10.157 最小地图编辑器 M4（一）：线/面整体平移 — 2026-12-30

- `MapEditingUseCase.TranslateGeometryAsync(projectId, mapId, objectIdentityId, deltaX, deltaY)`：仅接受 River（line_string）与 Landmass（polygon）；读取当前几何 Asset 的 envelope body，对每个顶点按 Map 精度配置量化并校验仍在声明范围内，保持线/面顶点数与面闭合环，发布新不可变几何 Asset 并在同一组件身份下重写 membership 后追加一次完整 Initial State revision；平移后无实际变化返回 false 且不写 revision；越界或量化后顶点塌缩抛出冲突错误。`RewritePointMembership` 更名为 `RewriteMembershipGeometryComponent` 复用于点/线/面。
- `MapViewportControl`：选择工具下命中线/面并左键拖动超过既有死区阈值后，在释放时发出 `TranslateGeometryRequested(objectId, worldDeltaX, worldDeltaY)`（未拖动仍走原选择路径）；点的拖动逻辑不变。当前为释放后提交，不提供拖动过程实时预览。`ProjectWindow` 接线到 `ProjectWorkspaceViewModel.TranslateSelectedGeometryAsync`，平移成功保持选中并提示“已平移线/面「名称」（已保存）”，失败或无可撤销变化在状态栏提示；Inspector 选中线/面提示与选择工具提示更新为可拖动整体平移、顶点编辑暂未支持。
- 测试：`MapEditingEndToEndTests` 新增 `ApplicationWorkflow_TranslatesLineAndLandmass_AndRejectsOutOfExtent`，覆盖线/面平移后的 exact Decimal 顶点与闭合环、零位移 no-op 不增加 revision、越界拒绝、Undo/Redo 恢复；Desktop VM 流程补充 `TranslateSelectedGeometryAsync` 后快照顶点与状态断言；`MapEditorWindowInteractionTests` 在真实 `ProjectWindow` 上对新建线执行真实指针左键拖动并验证场景顶点平移与状态提示。验证：Debug 全解决方案 `2,512` 通过 / 0 失败（Desktop `598`），Release 全解决方案 `2,508` 通过 / 0 失败（Desktop `594`）。
- 范围限制：线/面顶点级编辑（增删/移动单个顶点）未做；拖动无实时预览；M3 剩余项（大型 `.wvproject` 夹具、500k 低缩放真实窗口验收与预算默认策略决策）仍待完成。

## 10.158 最小地图编辑器 M4（二）：线/面顶点编辑（拖动顶点手柄） — 2026-12-30

- `MapEditingUseCase.UpdateGeometryVerticesAsync(projectId, mapId, objectIdentityId, vertices)`：仅接受 River（line_string）与 Landmass（polygon）；按 Map 精度配置量化、相邻去重、面闭环去尾重复点并校验最小顶点数（线 2、面 3）与全部顶点位于声明范围内；与当前 envelope body 比较，无变化返回 false 不写 revision；否则发布新不可变几何 Asset、重写同一组件 membership 并追加一次完整 Initial State revision（可 Undo/Redo），越界或顶点塌缩抛出冲突错误且不改状态。
- `MapViewportControl`：新增 `SetSelectedGeometry(objectId, vertices, isClosed)` 与 `MoveVertexRequested(objectId, vertexIndex, worldPoint)`；选择工具下对选中线/面绘制连线及白色顶点手柄（半径 4 DIP，命中半径 8 DIP），按住手柄拖动超过既有死区阈值后在释放时提交顶点新位置，拖动中绘制顶点预览手柄；未拖动仍走选择路径，原整体平移（拖线/面主体，非手柄）与点拖动保持不变。`ProjectWindow` 通过 `TryGetSelectedGeometryOverlay` 从当前场景快照同步选中线/面顶点，并接线到 `ProjectWorkspaceViewModel.MoveSelectedVertexAsync`（替换单个顶点后调用 `UpdateGeometryVerticesAsync`，成功保持选中并提示“已移动线/面顶点（已保存）”，无变化/越界等错误在状态栏提示）；Inspector 提示与选择工具提示更新为可拖动顶点手柄。
- 测试：`MapEditingEndToEndTests` 新增 `ApplicationWorkflow_UpdatesGeometryVertices_WithNormalizationAndUndo`，覆盖线/面顶点更新、面闭合环去重、非法顶点/越界拒绝、Undo/Redo；Desktop VM 流程补充 `TryGetSelectedGeometryOverlay` 与 `MoveSelectedVertexAsync` 后快照顶点断言；`MapEditorWindowInteractionTests` 在真实 `ProjectWindow` 上对选中线的第二个顶点手柄执行真实指针拖动并验证场景顶点变化与状态提示。验证：Debug 全解决方案 `2,513` 通过 / 0 失败（Desktop `599`），Release 全解决方案 `2,509` 通过 / 0 失败（Desktop `595`）。
- 范围限制：暂不支持增删顶点、顶点拖动过程无整条几何实时预览、拖动顶点未单独节流（释放后一次提交）；M3 剩余项（大型 `.wvproject` 夹具、500k 低缩放真实窗口验收与预算默认策略决策）仍待完成。

## 10.159 最小地图编辑器 M4（三）：类型属性字段编辑 — 2026-12-30

- `MapEditingUseCase` 新增 `MapObjectEditInfo.EditableAttributeKey/Label/Value/Options`、`UpdatedMapObjectAttribute`、`GetEditableAttribute(typeKey)` 与 `UpdateObjectAttributeAsync(projectId, mapId, objectId, attributeKey, value)`：按对象类型映射单一类型专属 definition 字段（point `poi_category`（POI 类别）、river `river_class`（河流类型）、landmass `landform_class`（地貌类型）），只允许该类型匹配字段并按 Registry 声明枚举白名单校验值（去空白、非空、≤64 字符）；通过 `ObjectDefinitionService.EditDefinition` CAS 更新 definition，不改 canonical_name 或其他字段，不进入 revision Undo/Redo 栈；非法 key/值或对象不可编辑明确报冲突。
- Inspector 新增属性编辑区（`HasEditableAttribute`）：`SelectedAttributeLabel`、`EditableObjectAttributeValue`、`SaveAttributeButton`、`InspectorAttributeTextBox` 及只读可选值提示 `InspectorAttributeOptionsText`（可选值由 Application 从 Registry 同源枚举提供）；支持 Enter 提交与“保存属性”按钮，状态栏提示已更新属性并持久化。
- 测试：`MapEditingEndToEndTests` 新增 `ApplicationWorkflow_UpdatesTypeSpecificAttributes_AndPreservesOtherFields`，覆盖 river/landmass/point 属性更新、保留 canonical_name、无多余字段、cursor/revision 不变、非法 key/非法枚举/超长值拒绝；Desktop VM 与 `ProjectWindow` 真实交互测试补充属性编辑 UI 流程及持久化断言。验证：Debug 全解决方案 `2,514` 通过 / 0 失败（Desktop `600`），Release 全解决方案 `2,510` 通过 / 0 失败（Desktop `596`）；说明：一次全量 Debug 运行出现 1 个未复现失败，随后重跑与 Release 全量均 0 失败。
- 范围限制：当前每个类型仅暴露一个枚举属性字段，仍为文本框输入加可选值提示，未做下拉选择控件；属性编辑不进入 Undo/Redo；M3 剩余项（大型 `.wvproject` 夹具、500k 低缩放真实窗口验收与预算默认策略决策）仍待完成；未做真实窗口 GUI 冒烟与独立审查。

## 10.160 最小地图编辑器 M4（四）：属性下拉选择与线/面顶点增删 — 2026-12-30

- Inspector 类型属性编辑由文本框改为下拉选择框 `InspectorAttributeComboBox`：`EditableAttributeOptions` 绑定 Application 提供的 Registry 同源枚举白名单，`SelectedItem` 双向绑定待保存属性值，仍由“保存属性”按钮提交并保留原白名单校验与不可变定义更新语义。
- `MapViewportControl` 选择工具支持选中线/面后双击边线插入顶点（按最近线段投影到屏幕位置并换算世界坐标，返回插入下标）、双击顶点手柄删除顶点；仅当对象在该次双击前已处于选中状态时触发，避免把“双击选择未选中对象”误判为编辑。`MapEditingUseCase` 未新增写入路径，新增/删除仍复用 `UpdateGeometryVerticesAsync`（量化、去重、闭环归一化、最小顶点数与越界校验、发布新几何 Asset、追加 revision，可 Undo/Redo）。
- `ProjectWorkspaceViewModel` 新增 `InsertSelectedVertexAsync`、`DeleteSelectedVertexAsync` 与共用 `PersistSelectedGeometryVerticesAsync`，按线/面在 UI 层提示最少顶点数限制（线 2、面 3），状态栏提示“已添加/删除线/面顶点（已保存）”；`ProjectWindow` 接线 `InsertVertexRequested`、`DeleteVertexRequested` 并更新选择工具提示。
- 测试：`MapEditingEndToEndTests` Desktop VM 流程补充线与面的顶点插入、删除、最小顶点数拒绝与快照几何断言；`MapEditorWindowInteractionTests` 在真实 `ProjectWindow` + 真实 SQLite 流程中对选中线执行真实指针双击边线加点、双击顶点手柄删点并验证状态与场景几何；属性编辑改为真实 ComboBox 选择与保存。验证：Debug 全解决方案 `2,514` 通过 / 0 失败，Release 全解决方案 `2,510` 通过 / 0 失败。
- 范围限制：顶点插入位置由双击边线的投影决定，暂不支持键盘 Delete 删除选中顶点，也不支持多顶点批量编辑；拖动/提交过程仍无整条几何实时预览；M3 剩余项（大型 `.wvproject` 夹具、500k 低缩放真实窗口验收与预算默认策略决策）仍待完成；未做真实窗口 GUI 冒烟与独立审查。

## 10.161 M3 收尾项：PRA-05 authored dense-city `.wvproject` 夹具生成 — 2026-12-31

- 新增测试夹具 `Pra05AuthoredPackageFixture`：按冻结配方 `authored-dense-city-1200` 生成真实 `.wvproject` 包，包含 1,000 个建筑矩形面（`landmass`）、60 个地标点（`point_of_interest`）、120 条道路线（`river`）、3 条河流线与 17 个大型面（`landmass`），共 1,200 对象，extent `(-600,-400)-(600,400)`，几何全部按声明 precision profile 量化并通过 `ValidateGeometryAssetEnvelopeUseCase` 的正式信封语义验证与 Asset 证据登记。
- 性能修正：原先通过 `MapEditingUseCase` 逐对象创建会让每个对象追加完整 Initial State revision 快照，1,200 对象产生 O(n²) 成员/Asset 链接写入（初测 5 分钟仅完成 326 个对象、数据库已 121MB）；改为在测试夹具中暂存对象定义与 Map 注册（不逐对象追加 revision），最后调用一次 `MapInitialStateService.AppendRevision` 原子发布全部 1,200 成员，完整 revision 与几何链接校验仍由 Domain/持久化正式路径执行，单次夹具物化耗时约 3 分 30 秒。
- 口径说明：V1 Registry 对 `point_of_interest` / `river` / `landmass` 均要求非空 `canonical_name`，因此正式物化的 1,200 个对象全部具备标签来源，而非冻结配方估算的 77 个标签；测试中已明确断言 1,200 个 `MapSceneLabelSourceStatus.Available` 并注释该 Registry 约束，不伪造 77 标签口径。
- 新增 `Pra05AuthoredPackageFixtureTests.AuthoredDenseCity_MaterializesFormalProjectPackage_AndProjectsAllObjects`：断言包后缀 `.wvproject`、对象数（1,200 总计 / 1,017 landmass / 123 river / 60 point）、extent，关闭并重新打开包后用 `ReadMapSceneProjectionSourceUseCase` 断言投影对象类型、名称非空与标签来源；支持在设置 `WV_PRA05_AUTHORED_FIXTURE_OUT` 时把生成的夹具复制到仓库外指定路径，未设置时仅在临时目录运行并在 finally 清理，不默认向仓库写入夹具。
- 验证：Debug 全解决方案 `2,515` 通过 / 0 失败（Desktop `601`），Release 全解决方案 `2,511` 通过 / 0 失败（Desktop `597`）。范围限制：夹具仅用于 PRA-05 性能/真实窗口验证，不改变默认 identity 运行时、不冻结预算；500k 低缩放真实窗口验收与后续默认策略决策仍待完成。

## 10.162 PRA-05 500k 低缩放真实窗口证据与预算默认策略决策 — 2026-12-31

- 新增真实顶层窗口探针 `WorldView/tests/WorldView.Pra05RealWindowProbe`（独立 Exe 项目，不加入解决方案测试项目；Desktop/Presentation 通过 `InternalsVisibleTo` 仅供探针访问内部运行时类型）：将冻结夹具 `formal-vectors-500k` 的 `SceneSnapshot` 装配进真实 `ViewportPresentationRuntime` + `MapViewportBinding` + `MapViewportControl`，在 Windows 顶层 Avalonia 窗口中发布 Prepared 帧，使用 DPI-aware 系统截屏取证。它验证真实窗口渲染/合成路径，但直接注入内存夹具，不等同于完整产品壳 + `.wvproject` 打开链路。
- 环境：Windows NT 10.0.26300.0，Intel i9-13900H / 31.7 GB RAM，桌面 1536×960 / 125% 缩放，Debug Avalonia 12.1.6，`zoom=0.05`、center `(0,0)`、`BenchmarkCandidate`（512 chunk、75ms debounce、v2 策略 + 10% 标签预留）。
- 真实窗口测量（`docs/map-engine/PRA-05-500K-REAL-WINDOW-v0.1/artifacts/probe-result-*.json`）：identity 源请求 1884.4 ms、首 Prepared 帧累计 3496.0 ms、低缩放切换至 Prepared 帧 606.9 ms、prep 368.1 ms、绘制 275,738；5,000 为 2085.0 / 2529.8 / 406.2 ms，prep 133.3 ms，绘制 5,000（抑制 270,738）；20,000 为 1878.8 / 2411.3 / 482.0 ms，prep 216.2 ms，绘制 20,000（抑制 255,738）；50,000 为 1903.0 / 2648.7 / 612.7 ms，prep 297.1 ms，绘制 50,000（抑制 225,738）。四组均发布 snapshotVersion=3，标签过滤在预算路径生效。
- 真实窗口截屏（1418×847 含窗口 chrome，客户端 1400×800）相对 identity 客户端像素差异：5,000 `92.74%`、20,000 `27.17%`、50,000 `10.60%`；四张 PNG 与 JSON 证据保存于 `docs/map-engine/PRA-05-500K-REAL-WINDOW-v0.1/artifacts/`，README 记录完整方法与复现命令，`capture-window.ps1` 为 DPI-aware 截屏脚本。
- 产品决策（实现方按既有授权代定）：运行时默认保持 identity full-detail，低缩放大图性能模式继续默认关闭；用户显式开启时冻结推荐默认预算 `50,000`，保留 `20,000` 作为“更省性能”备选；冻结 `pra05-overview-visible-set-v2` 与 `ReservedLabelBudgetFraction=0.10`；5,000/10,000 仅用于测试/基准，不暴露为设置选项；其余 chunk/cache 等参数不冻结。理由：50,000 视觉退化最小且 prep 优于 identity，但真实窗口低缩放切换约 0.61 s，仍未达到实时目标且相比 identity 无稳定低缩放总延迟优势，不应默认启用有损模式；5,000 像素差异 92.74% 不可作为正常默认档。
- 限制：未生成/打开 500k 正式 `.wvproject`，未在完整 `WorldView.Desktop` 产品壳通过设置页 + 重开项目路径验证 500k；连续平移/缩放帧耗时、GPU、macOS 未验证；本证据不替代 PRA-05 独立审查（独立审查仍未通过/未完成，结论不升级为 APPROVED）。

验证：Debug 全解决方案 2,515 通过 / 0 失败（Desktop 601），Release 全解决方案 2,511 通过 / 0 失败（Desktop 597）；真实窗口探针独立项目 Debug 构建与四组运行全部退出码 0，四张真实窗口 PNG 与 JSON/日志证据均已生成。

## 10.163 最小地图编辑器 M4（五）：顶点拖动实时预览与键盘 Delete 删除选中顶点 — 2026-12-31

- `MapViewportControl` 新增选中几何顶点语义：`SelectedGeometryVertexIndex` 记录当前选中的顶点（对象切换、工具切换、重新按下、顶点越界时清空），单击顶点手柄时设置并在释放后保留；选择工具下按键盘 `Delete` 会清空选中索引并触发既有 `DeleteVertexRequested(objectId, vertexIndex)`，复用 `ProjectWorkspaceViewModel.DeleteSelectedVertexAsync` 的持久化、最小顶点数（线 2、面 3）与 Undo/Redo 路径。
- 顶点拖动实时整条几何预览：新增只读 `GeometryPreviewVertices`，拖动期间把被拖顶点替换为指针世界坐标预览值，`DrawEditingOverlay` 用该预览绘制整条线/面（拖动时线宽 2）、高亮选中/拖动顶点手柄（半径 5），不改变权威快照；指针释放后才经既有 `MoveVertexRequested` 提交持久化。双击删点/插点触发前清空选中顶点索引，避免删除后旧索引残留。
- 测试：`MapEditorWindowInteractionTests.ProjectWindow_ClickFlow_CreatesLineAndPolygon_SelectsRenamesDeletesAndUndoes` 在真实 `ProjectWindow` 上补充拖动中 `SelectedGeometryVertexIndex == 1`、`GeometryPreviewVertices[1]` 已移动而权威快照仍保持原坐标的断言；补充单击选中残留顶点后真实键盘 `Delete` 删除并等待快照顶点数从 3 变 2、新顶点数与选中索引清空断言。修正键盘删除等待条件：原等待 `WorkspaceStatusText.Contains("已删除线顶点")` 会被前序双击删点遗留的同文案立即满足，改为等待权威快照顶点数实际变为 2。
- 验证：Debug 全解决方案 2,515 通过 / 0 失败（Desktop 601），Release 全解决方案 2,511 通过 / 0 失败（Desktop 597）。
- 范围限制：仍为单顶点编辑，未支持多顶点批量编辑；拖动过程仅渲染预览，释放后一次提交且未单独节流；完整 `WorldView.Desktop` 产品壳（设置页 + authored/500k `.wvproject` 打开链路）GUI 冒烟未完成；PRA-05 独立审查仍未完成/未 APPROVED。

## 10.164 最小地图编辑器 M4（六）：多边形顶点拖动预览与键盘 Delete 下限的真实窗口覆盖 — 2026-12-31

- 扩展 `MapEditorWindowInteractionTests.ProjectWindow_ClickFlow_CreatesLineAndPolygon_SelectsRenamesDeletesAndUndoes`，在真实 `ProjectWindow` 新建面后补测：拖动选中面顶点时 `SelectedGeometryVertexIndex == 0`、`GeometryPreviewVertices[0].Y` 已按指针上移且保持 3 个闭环顶点，权威 `ScenePolygonItem` 快照在释放前仍为原坐标；释放后快照面顶点更新并提示“已移动面顶点”。
- 补测面顶点数已到下限 3 时：单击选中另一顶点按键盘 `Delete`，状态栏提示“面至少保留 3 个顶点”，权威快照仍保持 3 个顶点，选中索引清空，覆盖闭环几何的最小顶点保护与键盘删除路径。
- 测试访问器按 `ScenePolygonItem.Polygons[0].Rings[0].Vertices` 读取闭环顶点。
- 验证：Debug 全解决方案 2,515 通过 / 0 失败（Desktop 601），Release 重跑全解决方案 2,511 通过 / 0 失败（Desktop 597）。说明：首次 Release 全量出现 1 个既有 `Pra05PreparedRuntimeIntegrationTests.Binding_WithRuntimeVisibleSetBudget_PublishesReducedDrawItems` 等待 Prepared 帧 30 秒超时，随后该测试类 Release 定向连跑 3 次与 Release 全量重跑均通过 0 失败，属未复现的既有异步时序抖动；本次仅改测试，未改生产代码。

## 10.165 PRA-05 PreparedViewportSession 失败尝试不缓存并允许同请求重试 — 2026-12-31

- 现象：Release 全量测试中 `Pra05PreparedRuntimeIntegrationTests.Binding_WithRuntimeVisibleSetBudget_PublishesReducedDrawItems` 偶发等待 Prepared 帧 30 秒超时（此前 10.164 已记录一次，后续全量再次复现）。排查发现 `PreparedViewportSession.ScheduleAsync` 对相同 `(source, request)` 只要 `_activeTask` 非空就永久复用已完成任务；若该次准备以 `Failed`/`Cancelled`/`StaleDiscarded` 等非 `Published` 结果结束，后续同一视口请求会反复拿到同一个失败任务，永不重试，导致轮询等待超时。
- 修复：新增 `ClearCompletedAttempt`，在 `RunAsync` 以非 `Published` 结果返回（包括普通异常/取消路径）时，仅当 `scheduleId`、`_activeKeySource`、`_activeKeyRequest` 仍属于当前尝试才清空去重键与 `_activeTask`，允许下一次同请求重新调度；成功 `Published` 的尝试仍保留去重语义。更新 `ScheduleAsync` 文档说明失败的尝试不缓存。
- 测试：`Pra05CoreContractTests` 新增 `PreparedSession_FailedAttemptIsNotCached_SameRequestRetriesAndPublishes`，模拟首次构建失败后以完全相同 `(source, request)` 再次调度，断言第二次发布成功并触发 `FramePublished`（修复前会复用失败任务并失败）。
- 验证：Debug 全解决方案 2,517 通过 / 0 失败（Desktop 602，Presentation 509），Release 全解决方案 2,513 通过 / 0 失败（Desktop 598，Presentation 509）；含同批提交的产品壳设置持久化冒烟测试。

## 10.166 产品壳设置页持久化到磁盘 `.wvproject` 重开链路冒烟 — 2026-12-31

- 新增 `ProductShellSettingsPersistenceTests.ProductWindow_SettingsToggleOnDiskPackage_AppliesPersistedBudgetOnReopen`：在临时目录通过真实 `CreateProjectUseCase` 创建并打开磁盘 `.wvproject` 包，按生产装配方式构造真实 `ProjectWorkspaceViewModel`（真实 `CoreDomainMapQueryService`、`DesktopContentScenePreparationFactory`、`PreparedViewportRuntimeConfig.BenchmarkCandidate`、`AppSettingsService`）和真实 `ProjectWindow`。
- 测试在设置页通过真实控件 `LowZoomPerformanceModeCheckBox`、`LowZoomBudgetComboBox` 开启低缩放大图性能模式并选择 `20,000` 预算，断言默认时 `CreateEffectivePreparedConfig().OverviewVisibleSetPolicy` 为 null（identity full-detail）、开启后设置文件 `preferences/app-settings.json` 落盘且状态提示“重新打开地图后生效”；随后关闭窗口与项目会话，重新从同一磁盘包打开并创建全新的 `AppSettingsService` 与 `ProjectWorkspaceViewModel`，断言持久化开关与预算被恢复、新地图绑定拥有 `PreparedSession` 且有效策略为 `pra05-overview-visible-set-v2` + `MaxDrawItems=20,000`，设置页真实控件也回显开启状态与 `20,000` 选项。
- 验证：Debug 全解决方案 2,517 通过 / 0 失败（Desktop 602，Presentation 509），Release 全解决方案 2,513 通过 / 0 失败（Desktop 598，Presentation 509）。
- 限制：仍为 headless `ProjectWindow` + 真实 SQLite 包链路冒烟，不是 Windows 桌面真实 OS 顶级窗口（StartWindow → ProjectWindow）的人工/GUI 自动化冒烟；500k 正式 `.wvproject` 仍未生成/打开，PRA-05 独立审查仍未完成。

## 10.167 启动面 StartViewModel 打开真实磁盘 `.wvproject` 包链路测试 — 2026-12-31

- 新增 `StartViewModelRealPackageTests.StartViewModel_OpensRealDiskPackage_RaisesProjectOpened_AndReusesDuplicateSession`：通过真实 `CreateProjectUseCase` 在临时目录创建磁盘 `.wvproject` 包，注入真实 `OpenProjectUseCase`（FileSystem、SqlitePackageDatabaseFactory、ApplicationBootstrapper、FileAssetStoreFactory、ProjectSessionRegistry、CoreDomainProjectIdentityReader）与记录型 `IRecentProjectsStore`，调用产品启动面同一个 `StartViewModel.OpenProjectPackageAsync`。
- 断言：打开完成后 `OpenLoadingState == Idle`、非在途、`ProjectOpened` 收到唯一就绪会话（项目显示名 `Startup smoke`）、状态文本以“已打开：”开头、最近项目记录收到规范化包路径；再次打开同一包走 `DuplicateOpen` 分支，`ProjectOpened` 收到同一个既有会话而不创建第二个 `ProjectSession`。
- 验证：Debug 全解决方案 2,518 通过 / 0 失败（Desktop 603，Presentation 509），Release 全解决方案 2,514 通过 / 0 失败（Desktop 599，Presentation 509）。
- 限制：覆盖启动面 ViewModel 的真实包打开与 `ProjectOpened` 事件语义；未创建真实 `StartWindow` OS 顶级窗口或执行 Windows GUI 自动化点击（测试应用明确不实例化生产 `StartWindow`），500k 正式 `.wvproject` 仍未生成/打开，PRA-05 独立审查仍未完成。

## 10.168 真实桌面 GUI 冒烟：StartWindow → ProjectWindow → 打开地图与设置页 — 2026-12-31

- 基线：`master` 与 `origin/master` 均为 `b6e39c0934adf0dfcaac09a99d530affe70bba22`，工作区干净；`dotnet build WorldView.sln --configuration Debug --no-restore -v:minimal` 0 错误（本地时间 15:42 生成最新 `WorldView.Desktop.exe`）。
- 在 LEO-003 通过 GCU 桌面自动化（PIP）启动最新 Debug `WorldView.Desktop.exe`：`StartWindow` 显示“项目中心”，在最近项目列表选择磁盘包 `C:\Users\luqiz\AppData\Local\Temp\pra04-labels-gui\pra04-labels.wvproject`，点击“打开所选项目”后真实进入 `World View — 项目工作区`（项目 `I7 real content`）。
- 通过“打开地图 ^P”选择包内唯一地图 `I7 populated map`：编辑器显示缩放 267%，状态栏提示“工作区「I7 populated map」… 已打开。场景已发布（快照 v1）。”；Inspector 显示“共 4 个对象：点 2 · 线 1 · 面 1”，视口真实绘制 Island / River / Spring / Second spring。
- 在 Inspector 内容列表选择 `Island`：视口显示选中面与顶点手柄，Inspector 显示名称 `Island`、地貌类型下拉 `island`、类型“面（landmass）”、坐标等字段，Delete 按钮与撤销按钮可用；未改动名称/属性/几何。
- 切换 Settings 页：真实控件显示“低缩放大图性能模式”复选框默认未勾选，“最大绘制要素数”下拉框默认禁用并回显 `50,000（推荐，保留细节最多）`，状态文本“设置已保存在本机；重新打开地图后生效。”；未修改设置。
- 测试结束后关闭 ProjectWindow 与 StartWindow 并释放桌面控制；本次未修改代码或新增自动化测试，未生成截图证据文件。
- 限制：仅验证小型 4 对象真实 `.wvproject` 包的 `StartWindow → ProjectWindow → 打开地图 → 选择对象 → 设置页显示` 真实桌面链路；不等同于 500k 正式包打开/性能验收，不替代全量测试与 PRA-05 独立审查（仍未完成/未 APPROVED）。

## 10.169 真实桌面 GUI 冒烟：产品壳打开 authored dense-city `.wvproject` — 2026-12-31

- 在 LEO-003 通过 GCU 桌面自动化（PIP）启动最新 Debug `WorldView.Desktop.exe`：`StartWindow` 点击“浏览项目包…”，在原生文件夹选择对话框中选中 `C:\projects\worldview-fixtures\pra05-authored-dense-city.wvproject`，点击“打开项目”后进入 `World View — 项目工作区`（项目 `PRA-05 Authored Dense City`，`project.sqlite` 6,946,816 字节）。
- 通过“打开地图 ^P”打开包内唯一地图 `PRA-05 Authored Dense City`：编辑器以 67% 显示，状态栏提示“工作区「PRA-05 Authored Dense City」… 已打开。场景已发布（快照 v1）。”；Inspector 显示“共 1200 个对象：点 60 · 线 123 · 面 1017”，与夹具配方一致；真实视口绘制了全部建筑/河流/道路/点及可见标签。
- 在 Inspector 内容列表选择 `River 6`：Inspector 显示名称 `River 6`、河流类型下拉 `perennial`、类型“线（river）”；未修改名称、属性或几何。
- 切换 Settings 页：真实控件显示“低缩放大图性能模式”默认未勾选，“最大绘制要素数”下拉框默认禁用并回显 `50,000（推荐，保留细节最多）`，状态文本“设置已保存在本机；重新打开地图后生效。”；未修改设置。
- 测试结束后关闭 ProjectWindow 与 StartWindow 并释放桌面控制；本次未修改代码或新增自动化测试，未生成截图/耗时证据文件，不做性能数值声明。
- 限制：验证的是 1,200 对象 authored 配方真实 `.wvproject` 的产品壳打开、渲染、选择与设置页链路；不是 500k 正式包，也不替代 PRA-05 独立审查（仍未完成/未 APPROVED）。

## 10.170 地图编辑器：Inspector 内容列表按名称/类型筛选 — 2026-12-31

- 背景：真实桌面冒烟在 1,200 对象的 authored dense-city 地图上确认内容列表可打开，但缺少快速定位对象的方式；此前 10.169 记录中“M2 内容列表暂无搜索/过滤”仍成立。
- 变更：
  - `ProjectWorkspaceViewModel` 保留完整 `_allMapObjects` 后备列表，`MapObjects` 作为筛选后的可见集合；新增 `MapObjectFilterText`、`HasFilteredMapObjects`、`HasMapObjectFilterNoMatches`。
  - 筛选按去除首尾空白后的文本做大小写不敏感匹配，覆盖对象名称、类型键（如 `river` / `landmass`）、类型徽标（点/线/面）和类型标签。
  - 筛选生效时摘要显示 `显示 X / 共 Y 个对象`，无匹配时显示“没有匹配的对象，调整筛选条件或清空筛选。”；清空筛选恢复原有分类统计。
  - 筛选仅为视图过滤：不改变权威 `SelectedObjectId`、Inspector 属性内容或地图数据；被筛掉的已选对象保持选中，重新匹配时列表重新同步选中行；切换地图工作区或关闭地图时重置筛选。
  - `ProjectWindow.axaml` 在内容列表上方新增 `MapObjectFilterTextBox`（`Watermark=按名称或类型筛选…`），无匹配时显示 `MapObjectFilterNoMatchesText`；列表可见性改绑 `HasFilteredMapObjects`。
- 测试与验证：
  - `MapEditingEndToEndTests` 新增筛选断言：按 `river` 隐藏已选面时不丢 `SelectedObjectId`/`SelectedObjectName`，按 `LANDMASS` 重新匹配同一列表项，`missing` 显示 0/2 与无匹配状态，清空后恢复 2 项与分类摘要并保持选中。
  - `MapEditorWindowInteractionTests` 通过真实 `MapObjectFilterTextBox` 输入文本，验证 `island`、`river`、`no-such-object`、清空四种状态及摘要、无匹配提示和 Inspector 选中保持。
  - 定向测试：`MapEditingEndToEndTests` 6/6 通过，`MapEditorWindowInteractionTests` 1/1 通过（首次运行 E2E 因测试对 `LANDMASS` 与已选对象匹配预期写反失败，修正测试后通过；产品代码未因该失败改动）。
  - 全量测试：Debug 2,518 通过 / 0 失败，Release 2,514 通过 / 0 失败；`dotnet build ... Debug --no-restore` 0 错误。
  - 真实桌面 GUI 冒烟（LEO-003，PIP）：启动最新 Debug 版，从 `pra05-authored-dense-city.wvproject` 打开地图；在 Inspector 筛选框输入 `river` 后摘要为 `显示 123 / 共 1200 个对象` 并只显示 River 对象；改为 `zzz` 后显示 `显示 0 / 共 1200 个对象` 与无匹配提示；清空后恢复 `共 1200 个对象：点 60 · 线 123 · 面 1017`。测试后关闭窗口并释放桌面控制；未修改地图数据或设置。
- 限制：筛选是当前会话的视图状态，不持久化；无拼音/模糊搜索；`RefreshMapObjects` 仍会先构建全部对象列表项，筛选不等于 500k 列表虚拟化或性能优化；不替代 PRA-05 独立审查。

## 10.171 广东省地图手动演示样例（China-GeoData 派生 `.wvproject`）— 2027-01-01

- 数据源：用户提供的 `https://github.com/Supeset/China-GeoData`（MIT，`Copyright (c) 2025 圈集`），本地浅克隆至 `C:\projects\worldview-fixtures\third-party\China-GeoData`，HEAD `5822c4c0a0bdfd73327f9454976c8661bfd6ad9f`。从 `geojson/china_province_full.geojson` 取 `广东省`（`adcode=440000`）的 `MultiPolygon`（1 个主轮廓 + 22 个岛屿环），从 `geojson/china_province_city_full.geojson` 取 `parent.adcode=440000` 的 21 个地级市中心 `center`；上游无河流图层，因此本示例不含河流对象。
- 数据派生：新增 Python 标准库脚本 `examples/guangdong/extract_guangdong.py`，把经纬度按示例性局部 equirectangular 投影映射到当前本地笛卡尔模型（以广东 bounds 中点为中心、按 `cos(center_lat)` 补偿横向比例、目标跨度 1,800、Y 轴取反使北方朝上、保留 100 单位边距在默认 extent `-1000..1000` 内），输出 `examples/guangdong/guangdong-demo.json`（23 个 landmass：`广东省轮廓` + `广东岛屿 01..22`；21 个 city point，`poi_category=landmark`；合计 44 对象）。同目录新增 `README.md`（来源/提交号/许可、非权威测绘声明、投影与重生成命令）并复制上游许可证为 `THIRD_PARTY_LICENSE-China-GeoData.txt`。重复执行脚本到临时文件与已提交 JSON 的 SHA-256 完全一致（`A12A4363CFAEE120427150264E7D497060B77BB448526EE558F025BFCFCFFB58`）。
- `.wvproject` 物化：新增 `GuangdongExamplePackageFixture`（按正式 `CreateProjectUseCase` → `MapService.CreateMap` → `MapEditingUseCase.InitializeForAuthoringAsync` → 逐对象几何信封验证与 Asset 登记 → 单次 `MapInitialStateService.AppendRevision` 发布路径构建包）及 `GuangdongExamplePackageFixtureTests`；`WorldView.Desktop.Tests.csproj` 以 Content link 把 `examples/guangdong/guangdong-demo.json` 复制到 `TestData\guangdong-demo.json`。测试断言包后缀 `.wvproject`、显示名 `广东省示意地图`、44 对象（23 landmass / 21 point）、默认 extent，重新打开后投影 44 成员全部标签可用且包含省轮廓、岛屿与广州/深圳/珠海/湛江等名称；支持 `WV_GUANGDONG_EXAMPLE_OUT` 一次性复制持久包（目标已存在则拒绝覆盖），未设置时仅临时目录运行并清理。已物化持久样例包 `C:\projects\worldview-fixtures\guangdong-demo.wvproject`（`project.sqlite` 774,144 字节）。
- 测试与验证：
  - 定向 `GuangdongExamplePackageFixtureTests` Debug 1/1 通过；首次编译因夹具内 `points` 局部变量命名冲突（CS0136）失败，改名 `ringPoints` 后通过。
  - Debug 全解决方案 `2,519` 通过 / 0 失败，Release 全解决方案 `2,515` 通过 / 0 失败。
  - 真实桌面 GUI 冒烟（LEO-003，GCU PIP，最新 Debug `WorldView.Desktop.exe`）：`StartWindow` 通过“浏览项目包…”选择 `C:\projects\worldview-fixtures\guangdong-demo.wvproject`，进入 `World View — 项目工作区`（标题 `广东省示意地图`）；通过“打开地图 ^P”打开包内唯一地图，编辑器以 27% 显示并状态栏提示场景已发布（快照 v1），Inspector 显示“共 44 个对象：点 21 · 线 0 · 面 23”，真实视口绘制广东省轮廓、岛屿与城市标签；在内容筛选框输入 `广州` 显示 `显示 1 / 共 44 个对象`，选中 `广州市` 后 Inspector 显示名称、POI 类别 `landmark`、类型“点（point_of_interest）”与坐标（`X -34.3 Y -68.0`）。未修改名称、属性或几何；测试后关闭 ProjectWindow 与 StartWindow 并释放桌面控制。
- 范围限制：该示例是产品壳与地图编辑器的手动演示/冒烟样例，不加入核心自动化测试的数据基线；WorldView 仍只支持本地笛卡尔平面坐标，示例投影是演示性转换，不代表具备真实 CRS/GIS 投影能力；数据仅作演示，不是测绘、导航或行政边界权威数据；无河流对象；不涉及 PRA-05 预算/运行时默认策略，也不替代 PRA-05 独立审查。

## 10.172 将手动调试用 `.wvproject` 夹具纳入仓库 — 2027-01-01

- 背景：用户建议把 `C:\projects\worldview-fixtures` 中的调试夹具提交进源码，方便团队成员直接打开调试；原夹具散落在仓库外，新环境需要重新用测试环境变量物化。
- 变更：在仓库根新增 `fixtures/wvproject/`，原样复制两个已生成且可打开的正式包：`guangdong-demo.wvproject`（46 文件 / 800,280 字节，44 对象：23 landmass + 21 point）与 `pra05-authored-dense-city.wvproject`（1,085 文件 / 7,370,228 字节，1,200 对象：1,017 landmass + 123 river + 60 point）。新增 `fixtures/README.md` 说明用途、打开方式、编辑前先复制到临时目录、包来源与再生成命令；`examples/guangdong/README.md` 补充仓库内夹具路径。两个包已逐文件 SHA-256 对比确认与仓库外原包一致；已检查 `project.sqlite` 不含本机绝对路径或 `worldview-fixtures` 路径，`manifest.json` 仅包含包格式版本、数据库相对路径与创建时间。Git 按二进制文件处理（`.gitignore` 无需改动）。
- 刻意不提交：`third-party/China-GeoData` 是第三方 Git 浅克隆（约 13 MB，含 `.git`），仅作为 `extract_guangdong.py` 的输入源；仓库已保留派生 JSON、MIT 许可证与重新拉取命令，避免把上游完整历史和重复数据塞进本项目。
- 约定：这些二进制包仅作本地手动调试与产品壳/渲染器冒烟夹具，自动化测试仍使用确定性代码夹具，不把仓库内包作为测试基线；打开查看不会修改地图内容，但桌面应用可能触碰 `project.sqlite` 元数据，若要编辑保存应先复制到仓库外临时目录，遇脏工作区可恢复包文件。本次未修改产品代码与测试代码，既有 Debug `2,519` / Release `2,515` 结果保持有效。

## 10.173 地图编辑器：正式地图「适应窗口」可用 — 2027-01-01

- 背景：工具栏「适应窗口」此前仅通过 `MapViewportBinding.TryFitDemoScene()` 适配内存 Demo 诊断地图，正式 `.wvproject` 地图点击后返回失败并提示“仅对已生成的 Demo 诊断地图可用”，尽管实际打开地图时已有默认取景逻辑（权威 Map Extent 优先、其次已发布内容 RenderBounds）。
- 变更：
  - `MapViewportBinding` 新增 `TryFitFormalMap()`：非 Demo 场景且视口尺寸有效时，优先使用与当前已发布快照同源的权威 `MapSceneExtentSnapshot`，来源身份不匹配或缺失时回退到已发布快照的 `RenderBounds`（`HasContent` 时），经标准 `SetCamera` 路径提交相机（推进视口代并触发 Prepared 重排），不修改 `SceneSnapshot`，也不改变未来默认取景规则。
  - 抽取 `DeclaredExtentMatchesPublishedSnapshot` 与 `TryComputeFitCamera` 共用默认取景计算（36 逻辑像素边距、保持方面比取较小缩放、居中范围），`ApplyDefaultCamera` 行为保持不变。
  - `MapViewportControl.ZoomToFit()` 先尝试 Demo 场景，再尝试正式地图范围；`ProjectWindow` 更新“适应窗口”提示为“当前地图暂无可适配的显示范围（请先打开地图并等待场景发布）”，并给工具栏按钮补 `x:Name="ZoomToFitButton"`、更新 ToolTip。
- 测试：
  - `MapViewportBindingDefaultCameraFallbackTests` 新增 3 个用例：匹配声明范围时在手动相机变更后仍能按声明范围适配（居中 `(0,0)`、缩放 `3.64`）；声明范围来源身份过期时回退已发布内容 `RenderBounds`；既无范围也无内容时返回 false 且保持相机不变。
  - `ProjectWindowZoomReadoutTests` 扩展真实 `ProjectWindow` + headless 控件流程：地图打开后手动设相机到 `(40,30,0.5)`，触发真实 `ZoomToFitButton` 点击，断言恢复权威范围居中与适配缩放、状态栏文案刷新且工具栏/状态栏缩放读数一致。
  - 定向测试：`MapViewportBindingDefaultCameraFallbackTests` 6/6 通过，`ProjectWindowZoomReadoutTests` 2/2 通过。全量测试：Debug `2,522` 通过 / 0 失败，Release `2,518` 通过 / 0 失败。
  - 真实桌面 GUI 冒烟（LEO-003，GCU PIP，最新 Debug `WorldView.Desktop.exe`）：打开仓库内 `fixtures\wvproject\guangdong-demo.wvproject`，初始工具栏/状态栏为 27%；点击工具栏放大 4 次到 55%；点击“适应窗口”后恢复 27%，状态栏显示“已按当前视口适配显示范围。”，视口重新完整显示广东省轮廓、岛屿与城市标签。测试后关闭窗口并释放桌面控制。冒烟发现桌面应用打开包会触碰 `project.sqlite` 元数据（内容不变但工作区变脏），已 `git checkout` 恢复夹具，并在 `fixtures/README.md` 补充打开后如遇脏工作区应恢复包或使用临时副本的说明。
- 范围限制：无任何范围与已发布内容的空白地图仍无法适配，按提示等待场景发布或先初始化范围；不改变默认取景、不做选中对象自动居中/缩放；不改 PRA-05 预算与运行时默认策略；不替代 PRA-05 独立审查。

## 10.174 地图编辑器：内容列表双击对象将视口居中到对象 — 2027-01-01

- 背景：内容列表（含名称/类型筛选）可用于找到对象，但放大画布后从列表选中位于视口外的对象不会移动相机，用户仍要手动平移寻找；补齐筛选 → 定位 → 检查属性的手动调试闭环。
- 变更：
  - `ProjectWorkspaceViewModel` 新增 `TryGetSelectedObjectFocusPoint(out ScenePoint)`：从当前工作区已发布 `SceneSnapshot` 中读取选中对象——点为自身位置；线为全部 part 顶点范围包围盒中心；面为各 polygon 外环顶点范围包围盒中心（孔洞不参与）；使用有限值过滤，无选择/无快照/无几何时返回 false。不修改对象内容、持久化或场景快照。
  - `MapViewportControl` 新增 `CenterOnWorldPoint(ScenePoint)`：经标准 `binding.SetCamera(new ViewportCamera(world.X, world.Y, current.Zoom))` 提交相机并保持当前缩放，随后 `InvalidateVisual` 并触发 `CameraChanged` 刷新工具栏/状态栏缩放读数；拒绝 NaN/Infinity；不改变选中态与场景快照。
  - `ProjectWindow` 的 `MapObjectList` 增加 `DoubleTapped="OnMapObjectListDoubleTapped"` 与 ToolTip 提示；处理器仅响应真实 `ListBoxItem` 后代上的双击（忽略滚动条/空白），必要时先选中该行对象，再调用 `TryGetSelectedObjectFocusPoint` + `CenterOnWorldPoint`，状态栏显示 `已将视口居中到「对象名」（保持当前缩放）。`；定位失败时提示“当前场景尚未发布或对象缺少可定位几何”。
- 测试：
  - `MapEditingEndToEndTests` 扩展桌面 ViewModel 垂直切片：点定位 `(25,30)`；新建线定位 `(30,5)`；整体平移 `(5,2)` 后定位 `(35,7)`；新建面定位 `(-30,-30)`。
  - `ProjectWindowZoomReadoutTests` 新增 headless 控件用例：相机 `(1,2,3)` 调用 `CenterOnWorldPoint(123.5,-45.25)` 后中心变为 `(123.5,-45.25)`、缩放保持 `3`、触发 `CameraChanged`，非法 NaN 输入返回 false 且不改变相机。
  - 定向测试：`MapEditingEndToEndTests` 6/6 通过、`ProjectWindowZoomReadoutTests` 3/3 通过。全量：Debug `2,523` 通过 / 0 失败，Release `2,519` 通过 / 0 失败。
  - 真实桌面 GUI 冒烟（LEO-003，GCU PIP，最新 Debug `WorldView.Desktop.exe`）：为避免打开包触碰仓库夹具，先复制到临时目录 `%TEMP%\wv-focus-smoke\guangdong-demo.wvproject`；打开地图初始 27%，点击放大 4 次到 56%，内容筛选输入 `广州` 得到 `显示 1 / 共 44 个对象`；双击列表项 `广州市` 后对象被选中并出现 Inspector 属性（`landmark`、`X -34.3 Y -68.0`），画布视口居中显示蓝色选中环，工具栏/状态栏缩放仍为 56%，状态栏显示“已将视口居中到「广州市」（保持当前缩放）。”；测试后关闭窗口、释放桌面控制并删除临时副本，仓库内夹具保持未修改。
- 范围限制：只居中不平移缩放（不自动改变 zoom）；定位中心对线/面取整体包围盒中心，不针对单个 part/孔洞调整；从画布点击对象不会自动居中，仅内容列表双击触发；不改 PRA-05 预算与运行时默认策略；不替代 PRA-05 独立审查。

## 10.175 地图编辑器：方向键微调选中对象（Shift 加速） — 2027-01-02

- 背景：选中点或线/面后精确移动只能依靠鼠标拖动，鼠标拖动受像素换算与命中容差影响，难以做稳定的小步微调；复用现有可撤销的点移动与几何整体平移路径补齐键盘微调。
- 变更：
  - `ProjectWorkspaceViewModel` 新增 `NudgeSelectedObjectAsync(double deltaX, double deltaY, CancellationToken = default)`：按当前选择分支——选中点为 `MoveSelectedPointAsync`，选中线/面为 `TranslateSelectedGeometryAsync`；带 `IsEditingBusy` 保护，不改可撤销语义、不直接落库，沿用既有编辑保存与 Undo/Redo。
  - `MapViewportControl` 新增 `NudgeSelectedObjectRequested` 事件；`OnKeyDown` 仅在 `MapEditTool.Select` 且有点或线/面选中时消费方向键：Left/Right 映射 `dx = ∓step`，Up/Down 按世界坐标 Y 向下增大映射 `dy = ∓step`；默认步长 `1`，按住 Shift 为 `10`；方向键事件标记已处理，无选中时不消费。最终选择后可继续用方向键连续微调。
  - `ProjectWindow` 在 `RebuildViewportView` 中订阅/退订该事件，处理器调用 `NudgeSelectedObjectAsync` 后刷新 `UpdateViewportSelection()`，保持画布选中叠加与 Inspector 坐标同步；选择工具 ToolTip 与 Inspector 选中提示补充“方向键微调（Shift 加速）”。
- 测试：
  - `MapViewportControlInputTests` 新增 `SelectTool_ArrowKeys_RequestSelectedObjectNudge_WithShiftMultiplier`：断言 Right/Shift+Down/Left/Down 分别产生 `(1,0)`、`(0,-10)`、`(-1,0)`、`(0,1)`，且无选中时方向键不再触发事件；该测试类 20/20 通过。
  - `MapEditingEndToEndTests` 新增垂直切片断言：点 `(25,30)` 经 `NudgeSelectedObjectAsync(2,-3)` 到 `(27,27)` 并反向恢复；线整体平移后经 `NudgeSelectedObjectAsync(0,4)` 顶点 y 从 2 变为 6 并反向恢复；该测试类 6/6 通过。
  - 全量测试：Debug `2,524` 通过 / 0 失败，Release `2,520` 通过 / 0 失败（`dotnet test WorldView.sln --configuration Debug/Release --no-restore --output detailed`）。
  - 真实桌面 GUI 冒烟（LEO-003，GCU PIP，最新 Debug `WorldView.Desktop.exe`）：将 `fixtures\wvproject\guangdong-demo.wvproject` 复制到临时目录 `%TEMP%\wv-nudge-smoke\guangdong-demo.wvproject` 打开并进入地图；筛选 `广州`、双击 `广州市` 选中并居中，Inspector 初始坐标 `X -34.3 Y -68.0`；在视口按 `Right` 后坐标变为 `X -33.3 Y -68.0`，状态栏显示“已移动点「广州市」（已保存）。”；再按 `shift+Down` 后坐标 `X -33.3 Y -67.0`，状态栏仍为已保存。测试后关闭 ProjectWindow 与 StartWindow、释放桌面控制并删除临时副本，仓库内夹具保持未修改。
- 范围限制：仅 Select 工具且选中点或线/面时响应方向键，纯键盘选中列表不触发微调；每次按键一次可撤销编辑并保存，不自动居中视口；不扩展到顶点级独立方向键微调或吸附；真实 GUI 冒烟中 GCU 的 `shift+Down` 未体现 Shift 加速（仅观察到步长 1），Shift×10 由 headless 测试覆盖，需在真实键盘或改用等价自动化输入复验；不改 PRA-05 预算与运行时默认策略；不替代 PRA-05 独立审查。

## 10.176 地图编辑器：Inspector 数值输入精确坐标 — 2027-01-02

- 背景：选中点后此前只能通过鼠标拖动或方向键微调移动；拖动受像素换算与命中容差影响，方向键则依赖基准点反复递增，缺少直接输入目标坐标并复用撤销历史的精确编辑入口。
- 变更：
  - `ProjectWorkspaceViewModel` 新增 `EditablePointXText`、`EditablePointYText`、`CanSavePointCoordinates` 与 `SaveSelectedPointCoordinatesAsync`：仅点对象启用；按不依赖区域设置的十进制格式解析两个坐标（`NumberStyles.Float` / `InvariantCulture`，要求有限数）；格式非法时保留输入并提示“坐标格式无效：请输入十进制数字，例如 -34.3 或 120。”，不修改地图；解析成功后调用现有 `MoveSelectedPointAsync`，复用正式 `MovePointAsync` 的空间精度量化、地图范围校验、场景快照刷新与 Initial State revision 撤销/重做路径，不新增持久化或领域接口。
  - `RefreshSelectedObject` 从已发布快照同步选中点坐标到两个输入框（`0.###` 格式），并仅在有快照点时启用；清除选中或快照缺失时禁用并清空字段。`ClearSelectedObjectFields` 同步清理新增字段。
  - `ProjectWindow.axaml` Inspector 在只读坐标下方增加“精确坐标（小数）”输入区：`InspectorPointXTextBox`、`InspectorPointYTextBox` 与 `SavePointCoordinatesButton`（“应用坐标”），仅在 `IsSelectedPoint` 时显示；`ProjectWindow.axaml.cs` 增加按钮 Click 与两个输入框 Enter 键处理，统一调用 `SaveSelectedPointCoordinatesAsync` 并刷新视口选中叠加；选中点提示补充“可在下方输入精确坐标”。
- 测试：
  - `MapEditingEndToEndTests` 扩展桌面 ViewModel 垂直切片：点选中后输入 `12.5` / `-8.5` 应用成功并刷新场景位置与输入框；输入 `abc` 被拒绝且持久快照保持 `(12.5,-8.5)`；输入超出地图范围的 `5000` 返回“移动点失败”并回填当前实际坐标 `12.5` / `-8.5`；恢复 `(25,30)` 验证后续删除/撤销语义不变；选中线时 `CanSavePointCoordinates` 为 false、字段为空且调用返回“仅点对象支持直接输入坐标”。
  - `MapEditorWindowInteractionTests` 新增 `ProjectWindow_PointCoordinateInspector_AppliesValidatesAndRejectsInvalidInput`：真实 `ProjectWindow` + headless 流程点击 `＋ 点` 创建点，通过 Inspector 文本框与“应用坐标”按钮应用 `15.5` / `-25.5`，断言场景点与输入框同步；非法文本 `not-a-number` 保留输入且场景不变；越界 `5000` 显示移动失败并回填实际坐标。定向运行 `MapEditingEndToEndTests` 6/6 通过、`MapEditorWindowInteractionTests` 2/2 通过。
  - 全量测试：Debug `2,525` 通过 / 0 失败，Release `2,521` 通过 / 0 失败（`dotnet test WorldView.sln --configuration Debug/Release --no-restore --output detailed`）。
  - 真实桌面 GUI 冒烟（LEO-003，GCU PIP，最新 Debug `WorldView.Desktop.exe`）：复制 `fixtures\wvproject\guangdong-demo.wvproject` 到临时目录 `%TEMP%\wv-coord-smoke\guangdong-demo.wvproject`，打开地图并筛选 `广州`、双击 `广州市`；Inspector 显示只读 `X -34.3 Y -68.0` 及可编辑输入框 `-34.3` / `-68`。将 X 改为 `-30`、Y 改为 `-64.5` 后点击“应用坐标”，Inspector 变为 `X -30.0 Y -64.5`，状态栏显示“已移动点「广州市」（已保存）。”，画布蓝色选中环同步移动。再将 X 改为 `abc` 点击“应用坐标”，状态栏显示格式错误提示且只读坐标保持 `X -30.0 Y -64.5`。点击工具栏“撤销”后，Inspector 与输入框恢复 `-34.3` / `-68`，状态栏显示“已撤销上一步编辑。”。测试后关闭 ProjectWindow 与 StartWindow、释放桌面控制并删除临时副本，仓库内夹具保持未修改。
- 范围限制：仅点对象支持直接输入 X/Y；线/面仍通过整体平移、方向键微调与顶点手柄编辑，不提供多顶点坐标表格；输入坐标仍受空间精度配置量化（例如 `-8.25` 可能被量化为 `-8.2`）和地图声明范围约束；非法格式不自动恢复输入框便于用户修正，越界失败会回填实际坐标；坐标编辑走地图几何 revision 可撤销，不改变名称/属性定义编辑不进入撤销栈的既有边界；不改 PRA-05 预算与运行时默认策略；不替代 PRA-05 独立审查。

## 10.177 地图编辑器：线/面 Inspector 几何摘要与数值整体平移 — 2027-01-02

- 背景：点对象已可在 Inspector 直接输入精确坐标，但选中线或面时“坐标”仍显示 `—`，且整体移动只能依靠鼠标拖动或方向键逐格微调；为线/面补齐可读的几何范围摘要与可撤销的数值整体平移入口，形成点/线/面一致的精确编辑闭环。
- 变更：
  - `ProjectWorkspaceViewModel` 重构 `TryGetSelectedObjectFocusPoint` 背后的私有几何扫描，新增 `TryGetSelectedObjectBounds(out SceneBounds)`：点返回零尺寸范围，线返回全部 part 顶点包围盒，面返回各 polygon 外环（不含孔洞）顶点包围盒；不可用/非有限坐标返回 false。定位中心继续由同一包围盒中心计算，保持既有双击居中语义。
  - Inspector 选中线/面且快照可读时：`SelectedObjectCoordinatesText` 显示“包围盒中心 X … Y …”，新增 `SelectedObjectGeometrySummaryText` 显示“范围 宽 × 高”；新增 `EditableGeometryDeltaXText` / `EditableGeometryDeltaYText` / `CanTranslateSelectedGeometry`，选中线/面时默认填 `0`，点或快照缺失时隐藏/清空。选中提示补充“可在下方输入整体平移量”。
  - 新增 `TranslateSelectedObjectByInputAsync`：仅线/面可用，点对象提示改用精确坐标或方向键；解析两个增量（`NumberStyles.Float` / `InvariantCulture`，有限数）；非法格式提示“平移量格式无效：请输入十进制数字，例如 5 或 -2.5。”并保留输入；`(0,0)` 提示“平移量为 0，未移动对象。”且不产生修订；非零值调用现有 `TranslateSelectedGeometryAsync`，复用正式 `TranslateGeometryAsync` 的范围/精度/持久化与 Undo/Redo 路径，成功后输入框重置为 `0` 并刷新包围盒摘要，越界失败由既有捕获路径提示“平移对象失败”并回填实际状态。
  - `ProjectWindow.axaml` Inspector 坐标下方新增 `InspectorGeometrySummaryText` 及“整体平移（增量 ΔX / ΔY）”输入区（`InspectorGeometryDeltaXTextBox`、`InspectorGeometryDeltaYTextBox`、`TranslateGeometryButton`“应用平移”），仅当 `CanTranslateSelectedGeometry` 为 true 时显示；`ProjectWindow.axaml.cs` 增加按钮 Click 与输入框 Enter 键处理，调用 `TranslateSelectedObjectByInputAsync` 并刷新视口选中叠加。
- 测试：
  - `MapEditingEndToEndTests` 扩展桌面 ViewModel 垂直切片：创建线后断言包围盒中心 `30.0 / 5.0`、范围 `60.0 × 10.0` 与默认增量 `0`；整体平移后断言中心 `35.0 / 7.0` 及 `TryGetSelectedObjectBounds` 四角；输入增量 `1.5 / -2.5` 应用并断言顶点移动且输入框重置；`abc` 被拒绝并保留输入、`0 / 0` 不移动、越界 `5000` 提示“平移对象失败”并回填 `0`；反向 `-1.5 / 2.5` 恢复线位置；创建面后断言包围盒中心 `-30.0 / -30.0`、范围 `40.0 × 40.0`；选中点时断言几何平移不可用且调用提示改用精确坐标或方向键。
  - `MapEditorWindowInteractionTests` 扩展现有真实 `ProjectWindow` + headless 流程：创建线后断言 `InspectorCoordinatesText` 显示包围盒中心、`InspectorGeometrySummaryText` 可见且以“范围 ”开头、“应用平移”按钮可见可用；通过 Inspector 增量 TextBox 输入 `2 / -1` 应用并断言线顶点位移与输入框重置；输入 `bad` 断言“平移量格式无效”且几何不变；输入 `-2 / 1` 反向恢复原位置后再继续既有拖拽/顶点编辑流程。定向运行 `MapEditingEndToEndTests` 6/6 通过、`MapEditorWindowInteractionTests` 2/2 通过。
  - 全量测试：Debug `2,525` 通过 / 0 失败，Release `2,521` 通过 / 0 失败（扩展既有测试，未新增 Fact；`dotnet test WorldView.sln --configuration Debug/Release --no-restore --output detailed`）。
  - 真实桌面 GUI 冒烟（LEO-003，GCU PIP，最新 Debug `WorldView.Desktop.exe`）：复制 `fixtures\wvproject\guangdong-demo.wvproject` 到临时目录 `%TEMP%\wv-geom-smoke\guangdong-demo.wvproject`，打开地图并筛选 `轮廓`、双击选中 `广东省轮廓`；Inspector 显示“包围盒中心 X 0.0 Y 0.0”“范围 1800.0 × 1374.2”，整体平移输入框为 `0 / 0`。将 ΔX 改为 `50`、ΔY 改为 `-25` 后点击“应用平移”，Inspector 变为“包围盒中心 X 50.0 Y -25.0”，范围保持 `1800.0 × 1374.2`，输入框重置为 `0 / 0`，状态栏显示“已平移面「广东省轮廓」（已保存）。”。再将 ΔX 改为 `bad` 点击“应用平移”，状态栏显示“平移量格式无效：请输入十进制数字，例如 5 或 -2.5。”且几何中心保持 `50.0 / -25.0`。点击工具栏“撤销”后，中心恢复 `0.0 / 0.0`、范围不变、输入框为 `0 / 0`，状态栏显示“已撤销上一步编辑。”。测试后关闭 ProjectWindow 与 StartWindow、释放桌面控制并删除临时副本，仓库内夹具保持未修改。
- 范围限制：数值平移只支持线/面整体平移，不支持旋转、缩放、镜像或单顶点坐标表格；包围盒按线全部顶点或面外环计算，孔洞不参与中心/范围；增量与平移后坐标仍受空间精度量化（如 0.1 步长）与地图声明范围约束；非法输入保留文本框便于修正，越界失败回填当前状态；线/面几何平移走地图几何 revision 可撤销，不改变名称/属性定义编辑不进入撤销栈的既有边界；不改 PRA-05 预算与运行时默认策略；不替代 PRA-05 独立审查。

## 10.178 地图编辑器：工具栏「聚焦选中」按对象范围取景 — 2027-01-02

- 背景：内容列表双击定位保持当前缩放，适合保持上下文但难以看清密集地图中的小对象；“适应窗口”又总是回到全图。工具栏新增按选中对象几何范围取景的入口，并自然复用上一项 `TryGetSelectedObjectBounds` 的线/面外环包围盒与中心语义。
- 变更：
  - `MapViewportBinding` 新增 `TryFocusBounds(SceneBounds)` 与纯函数 `TryComputeFocusCamera(width, height, bounds, currentZoom, out camera)`：零尺寸点范围保持当前缩放仅居中；线/面按包围盒适配视口并保留 36 像素边距，水平/垂直退化线仅用非零轴计算适配缩放；极小对象或二次聚焦最多放大到 `max(当前缩放, 2.0)`，避免极端缩放，同时不会把已高于 200% 的当前视野反向拉远；空范围、非法尺寸、非有限坐标或诊断 Demo 场景返回 false。
  - `MapViewportControl` 新增 `FocusOnBounds(SceneBounds)`：调用 `TryFocusBounds`，通过标准 `SetCamera` 提交相机，执行 `InvalidateVisual` 并触发 `CameraChanged` 刷新工具栏/状态栏缩放读数；不改变场景快照、选中态或撤销历史。
  - `ProjectWindow.axaml` 工具栏“适应窗口”后新增 `FocusSelectionButton`（“聚焦选中”），仅当 `HasSelectedObject` 为 true 时启用；`ProjectWindow.axaml.cs` 新增 `OnFocusSelectionClick`：调用 `TryGetSelectedObjectBounds` 与 `FocusOnBounds`，点状态提示“已将视口居中到「名称」（点保持当前缩放）。”，线/面提示“已按选中对象范围聚焦「名称」。”，失败如实提示并保持视口不动；成功后把焦点交还视口便于继续方向键微调。
- 测试：
  - `ProjectWindowZoomReadoutTests` 新增 `FocusOnBounds_FitsObjects_ClampsTinyShapes_AndKeepsPointZoom`：断言大范围适配缩放/中心计算、极小对象夹到 `max(currentZoom,2)`、当前缩放高于 2 时不被拉远、水平退化线按宽度适配缩放并保留 Y 中心、空范围/零宽视口拒绝；并通过真实 `MapViewportControl` + `MapViewportBinding` 验证点聚焦保持当前缩放并居中、线/面聚焦更新相机/中心并触发 `CameraChanged`、空范围失败不改变相机。定向该类 4/4 通过。
  - `MapEditorWindowInteractionTests` 扩展现有真实 `ProjectWindow` + headless 流程：创建线后断言 `FocusSelectionButton` 可用，点击后相机中心/缩放等于 `TryComputeFocusCamera` 预期且放大、状态提示“已按选中对象范围聚焦”；点坐标测试中点击聚焦按钮断言点居中、缩放不变且状态提示“点保持当前缩放”。定向该类 2/2 通过。
  - 全量测试：Debug `2,526` 通过 / 0 失败，Release `2,522` 通过 / 0 失败（新增 1 个 Fact；`dotnet test WorldView.sln --configuration Debug/Release --no-restore --output detailed`）。
  - 真实桌面 GUI 冒烟（LEO-003，GCU PIP，最新 Debug `WorldView.Desktop.exe`）：复制 `fixtures\wvproject\guangdong-demo.wvproject` 到临时目录 `%TEMP%\wv-focus-sel-smoke\guangdong-demo.wvproject`；打开地图后“聚焦选中”按钮在无选择时为禁用；筛选 `岛屿 14` 选中面对象后按钮启用，Inspector 显示中心 `816.2 / 565.4`、范围 `44.1 × 51.3`，点击“聚焦选中”后工具栏/状态栏缩放从 `27%` 变为 `200%`，状态提示“已按选中对象范围聚焦「广东岛屿 14」。”。再筛选并选中 `广州市` 点对象（Inspector `X -34.3 Y -68.0`），点击“聚焦选中”后缩放保持 `200%`，状态提示“已将视口居中到「广州市」（点保持当前缩放）。”。测试后关闭 ProjectWindow 与 StartWindow、释放桌面控制并删除临时副本，仓库内夹具保持未修改。说明：本次 GCU 会话窗口焦点标记异常，改用已公开的 AX `invoke`/`select` 操作真实 UI 控件完成冒烟，未绕过权限或注入外部输入。
- 范围限制：只改变瞬态视口相机，不修改几何、属性、撤销历史或持久化；点仅居中保持缩放，不对点自动放大；线/面按外环/全部顶点包围盒取景，孔洞不参与；极小对象最大放大到“当前缩放或 200%”中较大者，超过 200% 的当前缩放不会被拉低；不提供滚动动画/过渡；不改 PRA-05 预算与运行时默认策略；不替代 PRA-05 独立审查。

## 10.179 地图编辑器：内容列表按对象类型筛选 — 2027-01-02

- 背景：内容列表此前只有名称/类型文本筛选；在广东省 44 对象或 1200 对象密集地图中查看某类对象（如只看面岛屿或只看点城市）需要构造特定关键字或逐个滚动。增加明确的点/线/面类型下拉筛选，并与既有文本筛选按 AND 组合。
- 变更：
  - `ProjectWorkspaceViewModel` 新增 `MapObjectTypeFilterIndex`（0=全部类型、1=点、2=线、3=面，对应 Inspector 下拉索引；越界值按全部类型处理）及变更回调触发 `ApplyMapObjectFilter`。`ApplyMapObjectFilterCore` 同时应用文本筛选（名称/typeKey/TypeBadge/TypeLabel 不区分大小写包含）与类型筛选（精确匹配 point_of_interest / river / landmass）；任一筛选生效时摘要继续显示“显示 X / 共 N 个对象”，无筛选时保留“共 N 个对象：点 … · 线 … · 面 …”统计；无匹配标记“没有匹配的对象，调整筛选条件或清空筛选。”在组合筛选为空时生效。
  - 筛选仍是纯视图关注点：不会改变权威选中对象、持久化数据或已发布快照；被筛掉的当前选中对象保持 `SelectedObjectId` 与 Inspector 显示，`SelectedMapObjectListItem` 置空；切换工作区或清空工作区时重置文本与类型筛选为默认（全部类型）。
  - `ProjectWindow.axaml` 内容区摘要下方新增 `MapObjectTypeFilterComboBox`（项：全部类型 / 点 / 线 / 面），`SelectedIndex` 双向绑定 `MapObjectTypeFilterIndex`，跟随 `HasMapObjects` 启用；文本筛选框保持原样，位于下拉框下方。
- 测试：
  - `MapEditingEndToEndTests` 扩展内容列表筛选断言：1 线 + 1 面地图中切到线类型显示 1/2 且隐藏当前选中的面但保留选中/Inspector；线类型 + 文本 `landmass` 组合为 0 并置无匹配标记；线类型 + `river` 恢复 1 条；点类型无对象置无匹配；面类型显示 1 条并恢复 `SelectedMapObjectListItem`；越界索引 99 回退全部显示 2 条；索引 0 回到完整摘要。定向该类 6/6 通过。
  - `MapEditorWindowInteractionTests` 扩展现有真实 `ProjectWindow` + headless 流程：断言 `MapObjectTypeFilterComboBox` 初始索引 0；设置为 3（面）后仅显示 Island 1、隐藏的当前选中 Nile 保持 `SelectedObjectId`；叠加文本 `Nile` 组合为空并显示无匹配、摘要 0/2；切到线类型恢复 Nile；切到点类型并清空文本为空/无匹配；复原全部类型后恢复 2 对象与完整摘要。定向该类 2/2 通过。
  - 全量测试：Debug `2,526` 通过 / 0 失败，Release `2,522` 通过 / 0 失败（扩展既有测试，未新增 Fact；`dotnet test WorldView.sln --configuration Debug/Release --no-restore --output detailed`）。
  - 真实桌面 GUI 冒烟（LEO-003，GCU PIP，最新 Debug `WorldView.Desktop.exe`）：复制 `fixtures\wvproject\guangdong-demo.wvproject` 到临时目录 `%TEMP%\wv-type-smoke\guangdong-demo.wvproject` 并打开广东省示意地图；内容摘要初始为“共 44 个对象：点 21 · 线 0 · 面 23”，下拉框值为“全部类型”。展开下拉选择“点”后摘要变为“显示 21 / 共 44 个对象”；选择“面”后变为“显示 23 / 共 44 个对象”；保持“面”并在文本筛选输入 `广州` 后变为“显示 0 / 共 44 个对象”且显示“没有匹配的对象，调整筛选条件或清空筛选。”；清空文本并把下拉框恢复“全部类型”后摘要恢复“共 44 个对象：点 21 · 线 0 · 面 23”。测试后关闭 ProjectWindow 与 StartWindow、释放桌面控制并删除临时副本，仓库内夹具保持未修改。
- 范围限制：类型筛选只提供全部/点/线/面四档，未单列其他未知类型（仅在全部类型下可见）；与文本筛选为 AND 关系；摘要沿用“显示 X / 共 N 个对象”不显示分类型计数；筛选不改变权威选中、几何、属性、撤销历史或持久化；不提供多选类型或保存筛选偏好；不改 PRA-05 预算与运行时默认策略；不替代 PRA-05 独立审查。
