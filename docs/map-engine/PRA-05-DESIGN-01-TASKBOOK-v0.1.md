# PRA-05-DESIGN-01 Taskbook v0.1

- Date: 2026-12-28
- Branch/Base: `master` @ `83edb2fe`
- Companion design: `docs/map-engine/PRA-05-IMPLEMENTATION-DESIGN-v0.1.md`
- Status: **TASKBOOK DELIVERED / PENDING PRODUCT-OWNER ACCEPTANCE — NO PRA-05 PRODUCTION CODE AUTHORIZED BY THIS DOCUMENT**
- Platform: Windows-only V1 (macOS gates waived, recorded as WAIVED, never claimed PASS)

## 1. Objective

Deliver an implementation-ready, test-gated plan for PRA-05 V1: fixed render chunks, immutable fragments (including Large Feature path), deterministic LOD selection with hysteresis and policy invalidation, viewport-scoped preparation, bounded rebuildable caches, global viewport-wide labels, and snapshot-consistent asynchronous publication. This taskbook lists the mandatory acceptance test gates (including the 10th admission-audit item) and the delivery order.

Prerequisite product-owner decisions already recorded/assumed in design:

- Mixed vector + Field raster uses **Option A** contract-level stand-in for PRA-05; real Field raster presentation/validation is PRA-07 follow-up.
- No lossy geometry simplification in first implementation (identity simplification); no label scale suppression/declutter thresholds in PRA-05.
- Direct `master` workflow; experiments may branch; no PR required.
- No numeric chunk/LOD/cache/frame parameters frozen here; P05-07 produces a separate benchmark decision record.

## 2. Ownership and constraints

- Allowed implementation targets after explicit authorization: `WorldView/src/WorldView.Presentation/**`, `WorldView/src/WorldView.Desktop/Rendering/**` (renderer adapter only), `WorldView/src/WorldView.Application/**` only if coordinator wiring requires it; tests under corresponding `WorldView/tests/**`; docs under `docs/map-engine/**`; `plan.md` ledger.
- Prohibited in PRA-05 implementation: Domain/schema changes for building/road formal types; Field Package decode/render/cache (PRA-07); backend/GPU tile renderer; database/plugin/network work; freezing numeric parameters without benchmark decision record; changing PRA-04 label semantics/fingerprint contract silently; mutating source `SceneContentItem` geometry; renderer-side discovery/preparation/cache mutation.
- Existing full-snapshot legacy renderer path and PRA-04 tests must remain green; Windows-only solutions only; no macOS claims.
- Product-owner gate: before coding starts, owner accepts design + taskbook (or records requested revisions). Self-review by sole maintainer is `COMMENTED`, not independent reviewer approval.

## 3. Work breakdown (ordered phases)

### P05-00 — Authored dense-city materialization prerequisite

Deliverable: minimal test-only harness that materializes `authored-dense-city-1200` recipe into a deterministic real `.wvproject` package (or approved minimal authored package format consistent with repository conventions), validates fixture catalog invariants/digests, and feeds existing authored-package loading path if available; does not add production map features.

Exit gate: materialized fixture loads deterministically; verification test asserts object counts/identity/types/labels counts matching catalog recipe; if the repository cannot support materialization without new product capability, stop and report blocker to product owner rather than inventing production format.

### P05-01 — Partition and chunk address primitives

Deliverables: `ChunkGridSpec`, `ChunkAddress`, pure cell math, half-open point ownership, closed extended-envelope candidacy, inclusive visible-chunk range, overflow/finite guards, deterministic ordering/canonical strings; unit tests.

Exit gate: addressing/boundary/negative-coordinate/overflow tests pass; no production grid dimensions hardcoded.

### P05-02 — Candidate query boundary, fragments, chunk products, Large Feature path

Deliverables: `ISceneCandidateQuery` + `SnapshotSpatialIndexCandidateQuery` adapter; `RenderFragment` immutable model + deterministic fragment ID; `pra05-clip-v1` deterministic polygon/polyline/point fragment clipping; lazy per-chunk preparation plan/product; configurable Large Feature classifier/candidate path; source order rank helper; deterministic tests across arbitrary chunk boundaries.

Exit gate: fragment identity/determinism tests; geometry clipping invariants; Large Feature bounded query tests; no second spatial index; no source mutation.

### P05-03 — LOD policy and pure selector

Deliverables: `LodPolicy` schema/validation/version identity, `LodSelection`, `LodScaleState`, pure `LodSelector` (initial direct selection, hysteresis hold, direct multi-level jump, policy-version reset), identity full-detail default policy, synthetic test policy fixtures; diagnostics reason fields.

Exit gate: deterministic selector, boundary/hysteresis/policy invalidation tests; no numeric thresholds in production defaults beyond identity full-detail.

### P05-04 — Bounded caches and invalidation

Deliverables: `FragmentCache`, `ChunkSceneCache` with immutable entries, injectable entry/byte caps, strict LRU accounting/eviction, deterministic accounting/diagnostics; key builders excluding viewport/DPI/generation but including source/partition/style/LOD/clip versions; invalidation behavior for edit/style/layer/partition/LOD/pan/zoom; optional FieldRevision key slot reserved only (unused runtime).

Exit gate: bounded-growth/eviction/retention/lifetime tests; snapshot-retained entries remain usable after cache eviction; invalidation matrix tests; no unbounded retained bytes over repeated pan/zoom.

### P05-05 — Prepared frame content, coordinator, renderer integration

Deliverables: additive `PreparedSceneContent` on frame `SceneSnapshot`; `ChunkPreparationCoordinator` with captured request/generation, background chunk builds, stale/cancel rejection, atomic publish request, completeness checks, failure retention of previous snapshot; `MapSceneRenderer` branch drawing deduplicated source-continuous draw batches in legacy-equivalent order + existing labels; `MapViewportBinding`/frame request capture adapter; optional fallback initial legacy snapshot same context. No per-chunk labels.

Exit gate: all snapshot/async/atomicity/stale/close-generation tests; seam pixel-equivalence oracle vs legacy renderer; renderer draw purity tests; existing renderer/PRA-04 tests green.

### P05-06 — Hit testing/selection identity integration

Deliverables: `ViewportHitTest` path for prepared frame candidates deduped by source identity before exact hit test; conservative preparation margin includes hit tolerance + AA guard; outside-coverage fail-safe indeterminate; source identity preserved (no fragment IDs selectable); existing hit-test tests unchanged for legacy path and new parity tests for prepared path.

Exit gate: dedup/no stale identity/hit parity tests; selection candidate script (descriptor-only) remains unmodified runtime wiring.

### P05-07 — Benchmark harness extension and calibration decision record

Deliverables: extend `Pra05BaselineHarnessTests` (env-gated) to run prepared/chunk/LOD/cache pipeline on fixture catalog and record contract §12.3 metrics + chunk/fragment/cache/LOD diagnostics; targeted correctness/perf smoke across 100k/300k/500k, dense-urban, long-corridors, large-polygons, multilingual, mixed stand-in, authored dense-city; produce `docs/map-engine/PRA-05-BASELINE-EVIDENCE-v0.1.json` (schema new version) and a **separate decision record** `docs/map-engine/PRA-05-PARAMETER-DECISION-v0.1.md` with measured comparison of candidate grids/origin, Large Feature threshold, LOD/hysteresis values, cache caps and rationale; update fixture plan doc if needed. No numeric default changes without decision record.

Exit gate: evidence JSON generated and reviewed; decision record accepted by product owner before numeric defaults are set; no CI timing assertion; Windows-only measurement block accurate.

### P05-08 — Documentation, ledger, verification and Windows smoke

Deliverables: final implementation report (branch/base SHA/HEAD; changed files; API semantics; Windows build/test results Debug+Release; CI exact-head if applicable; Windows real-window smoke evidence similar to PRA-04 if runtime behavior changes; risks/limitations; docs updates including `plan.md` ledger); cleanup dead temporary helpers; ensure legacy snapshot path remains supported.

Exit gate: Debug and Release builds/tests green (record counts); self-review report with file/line findings and verdicts as appropriate; product-owner acceptance; no macOS claims.

## 4. Mandatory acceptance test gates (including admission audit item 10)

These gates are mandatory regardless of phase ordering; every gate maps to executable tests. No correctness gate may be waived for performance.

### Gate 1 — Deterministic LOD state (audit item 10)

- Same complete inputs `(context, viewScale, previous state, policy)` always select the same level across runs/processes/order variants.
- No previous state / new viewport ⇒ direct current-scale selection without hysteresis.
- Valid previous state within enter/exit band ⇒ no flicker/level hold.
- Crossing configured hysteresis boundary ⇒ transition deterministically; multi-level jump selects target directly.
- Policy version change ⇒ previous state discarded, initial selection; no stale level carried.

### Gate 2 — Policy invalidation (audit item 10)

- Changing LOD policy id/version or representation rule revision changes prepared frame/cache keys and discards incompatible cached chunk/simplified products + prior LOD state.
- Style/rule revision invalidates style-dependent chunk scene products while style-independent fragments remain reusable.
- Partition scheme version change invalidates chunk/fragment caches and re-addresses.
- MapSpace/SpatialReference change invalidates all spatial derived products.
- Layer visibility/order change re-composes chunk products without mutating fragments.
- No stale mixed-policy snapshot ever published.

### Gate 3 — Fragment identity (audit item 10)

- Fragment ID is deterministic for same source item/fingerprint, partition scheme/version, chunk address, LOD/representation, clipping algorithm version, ordinal — identical after rebuild and across independent instances/processes.
- Changing source content fingerprint, chunk address, partition version, clip version, LOD policy/representation, or ordinal changes the corresponding ID.
- Source provenance fields exactly match source item; source `SceneContentItem` geometry/ContentFingerprint unchanged after fragment creation (no mutation).
- Fragment generation is independent of input dictionary order/enumeration order/parallel scheduling; same fragment set regardless of chunk preparation order.

### Gate 4 — Chunk seam behavior and no duplication (audit item 10)

- Fixture geometry deliberately crossing vertical/horizontal chunk boundaries (points/lines/polygons, including closed rings/holes/caps near seam) produces no missing geometry at fragment/bounds level.
- **Visual seam oracle**: prepared renderer pixel output equals legacy whole-snapshot renderer for identity LOD policy on test frames covering chunk boundaries, pan positions and zoom levels (no hairline fill gaps, no doubled alpha/thicker strokes, no clipped caps/joins, no missing/duplicate symbols).
- Chunk member candidates touching boundaries are conservatively present; exact point ownership belongs to one chunk only; dedup by source identity across visible chunks yields each feature drawn once (`DrawnFeatureCount == unique visible feature count`).
- No overlap double-paint stubs.

### Gate 5 — Large Feature path

- Feature exceeding configured chunk-span threshold classified as Large Feature and appears once in dedicated candidate list/draw batch; not duplicated per intersecting chunk.
- Bounds/point/line/polygon large-feature fixture (`large-polygons-sparse-2144`) renders and hits correctly; diagnostics report Large Feature counts/time separately.
- Threshold change via policy config deterministically reclassifies; threshold not hardcoded in production.

### Gate 6 — Bounded cache invalidation (audit item 10)

- Injectable caps enforced by entries and logical bytes; LRU eviction deterministic; cache size/retained bytes never exceed cap under adversarial repeated pan/zoom/visit scripts (fixture `repeated pan` 50-step + extended loop).
- Snapshot-referenced products survive cache eviction until snapshot lifetime ends (no use-after-dispose/corruption; published frame still renders identically after eviction/clear).
- Invalidation matrix tests: geometry edit old+new bounds (union conservative footprint), add/delete/move/resize, style change vs fragment reuse, layer visibility/order, projection/MapSpace, partition scheme, LOD policy, pan (no static clear), zoom (compatible reuse), dynamic/selection/edit-preview isolation (descriptor-level boundary).
- Cache keys contain no viewport position/generation/DPI; same source content across pans reuses compatible entries; repeated pan/zoom retains bounded entries.
- Field Revision fingerprint slot reserved; no raster cache behavior claimed in PRA-05.

### Gate 7 — Prepared snapshot consistency and asynchronous publication

- Each published frame captures one immutable `SceneSnapshot`; never mixes contexts/identities/LOD policies or legacy layers with prepared fragments.
- Stale preparation result (old viewport generation/context/policy) is discarded and never published; late result after viewport close cannot resurrect state.
- Incomplete visibility set or failed chunk build keeps previous complete snapshot (last-known-good); no partial frame drawn.
- Single atomic publish boundary; workers never publish; draw callback never resolves missing chunks or starts prep.
- Viewport generation/cancellation tests deterministic with injected delays/fakes, no timing sleeps required for correctness.

### Gate 8 — Labels global/viewport-wide/no chunk duplication

- Prepared chunk products never contain label content; frame snapshot carries exactly the source snapshot's global `MapLabelContent` and unchanged `LabelSourceFingerprint` for same authoritative content.
- Labels are shaped/layout once viewport-wide via PRA-04 pipeline; no per-chunk label placement/styling/caching; no duplicate label from chunk overlap; label layout/hit identity unchanged.
- Gate 8 is regression against PRA-04 label tests plus prepared-path parity snapshots.

### Gate 9 — Renderer purity and failure diagnostics

- `MapSceneRenderer.Draw` consumes only immutable prepared frame snapshot/frame input; no Domain, file/network, cache creation, candidate query, or chunk discovery calls (verifiable by architecture/unit seams/injected fakes).
- Non-finite/invalid frame fields keep existing background-only behavior; prepared label failure keeps existing fail-closed label behavior while geometry displays.
- Diagnostics counters correct for hit/miss/built/reused/evicted/stale/failure categories.

### Gate 10 — Hit-test/selection identity parity

- Prepared path hit-test dedups overlapping chunk/Large Feature candidates by source identity before exact geometry test; results equal legacy path on parity fixtures; returned identity is formal source identity (ItemId/ObjectId/geometry component), never fragment ID.
- Pointer near viewport edge within default 6 logical px tolerance has all conservative candidates; outside prepared coverage fails safe indeterminate rather than stale partial hit.
- No stale selection/hit identity after pan/zoom/new snapshot.

### Gate 11 — Fixture and benchmark coverage

- All 9 catalog fixtures supported by preparation/renderer path; `mixed-vector-raster-25k` validates stand-in descriptor metadata/cache key boundary only (no raster rendering claim); `authored-dense-city-1200` runs after P05-00 materialization.
- Continuous zoom (162 steps) and repeated pan (50 steps) scripts run through prepared path with determinism and bounded cache checks.
- Harness records contract §12.3 metrics and diagnostics; no numeric performance pass/fail thresholds asserted in CI; Windows-only metadata accurately recorded.

### Gate 12 — Existing regression and build gates

- Debug and Release solution builds succeed with 0 errors; Debug and Release full test suites pass (record counts; existing `#if DEBUG` differences expected).
- Existing PRA-03/PRA-04 tests, legacy full-snapshot renderer path and label pipeline tests pass unchanged.
- Windows real-window smoke evidence produced when runtime rendering behavior changes (manual/scripted screenshot like PRA-04 evidence), with Windows-only limitation stated honestly.

## 5. Test and verification strategy

- Unit tests renderer-neutral presentation types in `WorldView.Presentation.Tests`; Desktop renderer/hit-test integration in `WorldView.Desktop.Tests`; fixture harness under existing env-gated `Pra05BaselineHarnessTests`.
- Use synthetic tiny chunk grids/policies/caps injected into tests; never assert production numeric defaults.
- Seam oracle renders legacy vs prepared SKSurface on same fixture/viewport/platform with deterministic surface settings; compare pixels exactly (or documented tolerance only if Skia raster nondeterminism proven, with evidence; default exact).
- Async tests inject fake scheduler/build completion; no wall-clock sleeps for correctness.
- Benchmark evidence produced via explicit env var invocation; not part of standard CI unit suite.

## 6. Completion criteria / delivery report

Taskbook complete only when:

1. product-owner accepted design/taskbook (and later authorized implementation);
2. P05-00..P05-08 delivered with gates 1–12 passing or explicit product-owner accepted limitation;
3. implementation report records base/head SHA, changed files, API semantics, test evidence, Windows-only limitations, unresolved items and follow-ups (real Field raster PRA-07, label policy, lossy simplification, formal building/road types);
4. no frozen numeric chunk/LOD/cache values remain in production without benchmark decision record;
5. single-maintainer self-review reported honestly (`COMMENTED`, not independent approval).