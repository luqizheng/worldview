# PRA-03 — Projection, Spatial Index and Geometry Interaction Implementation Taskbook V0.7

- Date: 2026-12-12
- Status: **G1 APPROVED AND INTEGRATED; G2 APPROVED, ACCEPTED AND INTEGRATED; POST-G2 BASELINE AUDIT COMPLETE; G3 DESIGN CONTRACT DELIVERED — READY FOR DESIGN REVIEW; G3 IMPLEMENTATION AND G4–G5 BLOCKED / NOT AUTHORIZED**
- Supersedes: V0.6, V0.5, V0.4, V0.3, V0.2 and V0.1 (V0.5 and V0.6 are preserved unchanged as historical delivery evidence; this file does not modify them)
- Source baseline for this revision: `master` @ `fdb4d6bc12141d3ac15066f2e250c644952748aa` (PR #124 merge commit, 2026-12-09)
- Design branch for this revision's delivery: `design/pra-03-g3-hit-testing-contract` (created from the baseline above; docs-only)
- Basis documents: `plan.md` (§§10.62–10.78); `docs/map-engine/PRA-03-G3-G5-ROUTE-REVIEW-v0.1.md`; `docs/map-engine/PRA-03-POST-G2-BASELINE-AUDIT-v0.1.md`; **`docs/map-engine/PRA-03-G3-HIT-TESTING-DESIGN-v0.1.md` (this revision's new delivery)**; G2 acceptance ledger in Taskbook V0.5 §"Product-owner acceptance and integration — PRA-03 G2 overall (2026-12-09)"
- Repository: https://github.com/luqizheng/worldview
- Execution model: Windows-only before V1.0; local-first single-machine desktop; one work package at a time; serial G3 → G4 → G5

---

## 1. Objective (unchanged from V0.5 §1)

Add the minimum correct spatial-presentation capability needed to make the real map renderer interactive and avoid unnecessary work as maps grow: explicit coordinate-space boundaries and a replaceable projection adapter (done — G1); snapshot-scoped spatial querying and viewport culling (index done — G2; production culling remains G5); deterministic geometry hit testing and snap proposals (G3 design done, implementation not started; G4, not started).

PRA-03 remains a presentation capability. It does not create a second geometry authority and does not write formal map data.

## 2. Current gate ledger (authoritative at this revision)

| Gate | Status | Evidence |
|---|---|---|
| G0 Baseline source audit | APPROVED_WITH_FOLLOW_UP; P2 findings closed via G1 predicate sub-gate | Taskbook V0.5 §5 G0 record; `PRA-03-G0-P2-CLOSURE-01.md`; plan §10.62+ |
| G1 Predicate sub-gate | APPROVED (all five P2 findings PASS/CLOSED) and integrated (PR #102, merge `7e7673af`) | plan §10.62–10.63; Taskbook V0.5 G1 records |
| G1 Identity Adapter | APPROVED_WITH_FOLLOW_UP; A-2/A-3 renderer follow-ups CLOSED; integrated (PR #109 `7bf976f8`, PR #113 `e5984826`, PR #117) | plan §10.64–10.69; Taskbook V0.5 G1 records |
| G2 Spatial index | **APPROVED, ACCEPTED AND INTEGRATED** — final candidate `66f5e1919d63798e9ae6f80b15f31711c61c4beb`; PR #119 merge `0aff7e62`; PR #120 merge `97ef1689`; independent review APPROVED (report `docs/map-engine/PRA-03-G2-INDEPENDENT-REVIEW.md` @ `04ad03be`, review branch `review/pra-03-g2-independent-review`); 17/17 design-contract checks PASS; fresh Windows clone Debug 1,846/1,846, Release 1,842/1,842; 0 P0/P1/P2 | plan §10.76; Taskbook V0.5 acceptance record |
| Post-G2 baseline audit | COMPLETE — `PRA-03-POST-G2-BASELINE-AUDIT-v0.1.md`; integrated as PR #124 (merge `fdb4d6bc`) | plan §10.76–10.77; V0.6 §3–§4 |
| **G3 Hit-testing design** | **DELIVERED — READY FOR DESIGN REVIEW (this revision)**: `docs/map-engine/PRA-03-G3-HIT-TESTING-DESIGN-v0.1.md` on branch `design/pra-03-g3-hit-testing-contract`; design authoring only, no production/test code | plan §10.78; §5 of this revision |
| G3 Hit-testing implementation | **BLOCKED / NOT AUTHORIZED** (requires design review acceptance + separate explicit product-owner authorization) | route review §6; plan §10.78 |
| G4 Snap proposals | **BLOCKED / NOT AUTHORIZED** | route review §6 |
| G5 Renderer integration | **BLOCKED / NOT AUTHORIZED** | route review §6 |

Four G2 P3 informational follow-ups remain non-blocking (never reopen G2); their disposition is unchanged from V0.6 §2 (Entry construction surface → G5 design; test-count transcription → reconciled in V0.6 §3.2; §10.74 label correction → done; diagnostic timing variance → recorded only).

## 3. Post-G2 source baseline audit — verified facts (unchanged from V0.6)

Full evidence with file/line citations: `docs/map-engine/PRA-03-POST-G2-BASELINE-AUDIT-v0.1.md`; the G3 design contract independently re-verified every load-bearing claim against `fdb4d6bc` (design contract §3) and found **no drift**: renderer EvenOdd/centered-stroke/round-cap/point-footprint semantics, RenderBounds margin containment, G2 index identity rules, frame capture and the live-camera pointer path (D-F-6) all confirmed at the current master.

### 3.1 G2 index as delivered (unchanged)

- `SnapshotSpatialIndex` (Presentation): immutable, snapshot-scoped linear AABB index over `SceneLayerIds.MapGeometry` formal `SceneContentItem`s with non-empty `RenderBounds`; entries sorted by ItemId ordinal; queries inclusive; binding validated by exact object reference + ContentIdentity at every query; `SnapshotVersion`/`ViewportGeneration` excluded from identity.
- `SceneBounds.Overlaps` is the sole overlap-semantics entry point (closed interval; Empty never overlaps).
- `ViewportQueryRegion` (Desktop, internal) derives the conservative visible map region from the captured `ViewportFrameInput` (four-corner inverse transform + single AA guard ε = 1/(Zoom × RenderScaling)) and fails open to all current-snapshot candidates on any unsafe derivation or missing/mismatched index.
- Production consumers of the index: none by design — production culling is G5-only.

### 3.2 Corrected G2 test accounting (unchanged from V0.6 §3.2)

G2-related test total at current master = **49** (= 6 + 15 + 1 + 17 + 10: `SceneBoundsOverlapsTests` 6, `SnapshotSpatialIndexTests` 15, `SnapshotSpatialIndexDiagnosticsTests` 1, `ViewportQueryRegionTests` 17, `SnapshotSpatialIndexEligibleEntriesTests` 10); V0.5's "33/13" transcription undercount is reconciled here and in the audit report (D-F-2).

### 3.3 Renderer geometry semantics (normative input to G3; re-verified by the design contract §3.1)

- **Polygon**: one `SKPath` per polygon element with `SKPathFillType.EvenOdd`; ALL rings of that element in one path; fill only if `FillColor`; boundary stroke as a separate `DrawPath` only if `StrokeColor`; centered stroke (half in, half out). Ring <3-vertex guard is defensive and unreachable through public construction.
- **Line**: stroke-only; per-part polylines; `StrokeCap.Round` + `StrokeJoin.Round`; footprint = polyline ± strokeWidth/2 with round caps/joins.
- **Point**: marker radius converted; fill circle plus optional stroke circle **at the same radius** — total footprint radius + strokeWidth/2.
- **Draw order**: type-major across all layers — all polygons → all lines → all points, each pass ordered by layer `Order` then item order.
- **Footprint conversion**: device footprint = mapLength × Zoom × RenderScaling; logical footprint = mapLength × Zoom; DPI only at `DevicePixel` boundaries.
- STYLE-01 palette: POI marker radius 1.25 / stroke 0.30; river stroke 0.55; landmass stroke 0.35 (map units).

### 3.4 Scene geometry and identity (unchanged)

- `SceneContentItem` subtypes carry typed geometry, `ItemId` (`scene.item.{kind}.v1/{MapId:D}/{ObjectIdentityId:D}/{GeometryComponentId:D}`), full `SceneItemSource` provenance, `ContentFingerprint`, `GeometryBounds`, and `RenderBounds = GeometryBounds.Expand(margin)` — G3 consumes this directly.
- `ScenePolygonRings` enforces ≥1 ring but no ring-order/nesting semantics (stale comment corrected by the audit).
- Projection is deterministic: KindOrder polygon(0) → line(1) → point(2), then ObjectId ordinal, then ComponentId ordinal; SCID/2 binds content identity.

### 3.5 Camera and frame capture (unchanged; D-F-6 resolved at design level)

- `ViewportTransform`: pure pan + uniform-zoom binary64 transform; DPI deliberately excluded.
- `MapViewportBinding.CaptureFrame` is the single capture point (ADR-11) and retains no frame state; pointer events today build transforms from live camera state; pointer position is not part of `ViewportFrameInput`.
- **Resolution recorded in this revision**: the G3 design contract §9 selects capture-at-event (A′) as the frame-acquisition policy with explicit frame validity and staleness-rejection rules; "hit exactly the presented frame" is not implementable without new machinery and is not pretended otherwise. Observable-behavior acceptance is product-owner decision D-3.

### 3.6 G3 gap summary (updated by this revision)

IMPLEMENTED and reusable: broad phase, camera math, footprint length conversion, conservative region helper, scene geometry + identity + style on one object, pixel-test infrastructure, deterministic ordering primitives.
**DESIGNED (this revision; implementation not authorized): all narrow-phase evaluators, typed hit result model, ranking/tie-break policy, logical-pixel tolerance contract, frame acquisition + staleness contract, analytic oracles and the full fixture matrix (§5).**
CONTRACT_ONLY → now DESIGNED: tolerance, ranking, staleness (previously Taskbook G3 + interaction contract §7; now normatively specified in the design contract §§4–10).
MISSING (awaiting G3 implementation authorization): all of the designed surface, as code and tests.
DEFERRED: curve families (explicit PRA-03 V1 exclusion; projector fails closed).

## 4. Post-G2 baseline verification (unchanged from V0.6 §4; recorded at `65317d75`, integrated as `fdb4d6bc`)

- Build: Debug and Release, 0 errors each; direct-run suites: Debug **1,846/1,846**, Release **1,842/1,842**, both equal to the G2 fresh-clone review's counts. Exact-head CI on PR #124 provides independent full-solution verification.
- No production code changes exist between the audit HEAD and `fdb4d6bc` (docs-only integration).

## 5. G3 design contract delivery — this revision's new evidence

- **Deliverable**: `docs/map-engine/PRA-03-G3-HIT-TESTING-DESIGN-v0.1.md` (branch `design/pra-03-g3-hit-testing-contract`, baseline `fdb4d6bc`). Docs-only; no production or test source changed; V0.6 preserved unchanged.
- **Content normative for the future G3 implement task**:
  - Typed result model: `SceneHitTestResult` / `SceneHitCandidate` / `SceneHitTestStatus` (`Candidates`/`NoHit`/`Indeterminate`) / `SceneHitClass` (`Exact`/`Near`) / `SceneHitRegion`; query-level vs candidate-level field ownership; results permanently bound to their frame identity (design contract §4).
  - Narrow-phase semantics mirroring the renderer: Point circle footprint (fill + centered stroke to r + w/2), Line capsule footprint (per part, per segment, round caps/joins, zero-length segments constructible), Polygon **per-element EvenOdd parity** (no ring-role assumptions, 3-level nesting by parity, winding-invariant, self-intersecting legal) with **separately evaluated boundary stroke**, combined fill+stroke outcome table, boundary/vertex/tolerance-edge closed-interval rules (design contract §5).
  - Logical-pixel tolerance: DIP-space user tolerance, exact conversion `T_map = T_px / Zoom` through the captured frame, DPI only at the device boundary, exact footprint vs tolerance ring strictly separated; recommended default 6 px **flagged `PRODUCT_OWNER_DECISION_REQUIRED`** (D-1) (design contract §6).
  - Broad-phase integration: candidates only from `SnapshotSpatialIndex` (FIX-01 fail-open completeness preserved); conservative query region `P ± (T_map + ε_AA)`; completeness argument proving no false negatives (design contract §7).
  - Deterministic ranking: Exact → family visual-stack priority (Point > Line > Polygon, inverse of the type-major paint order) → draw-order inverse within family (layer `Order`, per-layer index) → footprint distance → ItemId ordinal total tie-break; overlap policy flagged `PRODUCT_OWNER_DECISION_REQUIRED` (D-2) (design contract §8).
  - Frame acquisition and staleness (D-F-6 resolution): capture-at-event (A′) recommended; presented-frame option honestly recorded as unsupported by current source; frame validity predicate mirroring renderer guards; frame identity = (Snapshot reference, ContentIdentity, ViewportGeneration); stale results discarded, never converted to `NoHit`; observable-principle acceptance flagged `PRODUCT_OWNER_DECISION_REQUIRED` (D-3) (design contract §9).
  - Numerical stability: finite-input guarantees from constructor enforcement; closed-interval threshold policy with **no epsilon inflation**; Sterbenz exactness for on-boundary detection; overflow-to-Inf analysis; renderer-mirroring skip semantics; `Indeterminate` reachable only at frame level for V1 families (design contract §10).
  - Test specification: four independent oracles (EvenOdd parity, segment distance, circle footprint, enumeration+ranking), fixture matrices for polygons (14 sets incl. the G0-mandated three-level nest, winding/ring-order permutations, holes/islands, bowtie), lines (10 sets incl. zero-length, collinear, caps/joins, stroke edges), points (8 sets incl. zoom/DPI invariance), determinism + staleness suites, renderer pixel cross-checks (incl. hairline pinning), and seeded randomized corpora with an explicit list of what randomization cannot replace (design contract §12).
- **Change boundary of this delivery**: `docs/map-engine/PRA-03-G3-HIT-TESTING-DESIGN-v0.1.md` (new), this Taskbook V0.7 (new; V0.6 untouched), `plan.md` §10.78 (appended). Nothing else.

## 6. Standing constraints (carried from V0.5 §3 / V0.6 §6, unchanged)

Core Domain remains the sole geometry authority; Presentation owns indexes/candidates/proposals; renderer consumes only the immutable SceneSnapshot; index bound to one exact snapshot; broad phase conservative; narrow phase evaluates actual geometry; tolerance in logical pixels via the captured transform; snap is proposal-only; deterministic ordering; small in-process mechanisms only; Windows Debug/Release mandatory.

## 7. Serial route from here (updated)

1. ~~Post-G2 source/doc baseline~~ — **complete** (V0.6 + audit report; integrated as PR #124 / `fdb4d6bc`).
2. ~~G3 design~~ — **delivered** (design contract V0.1; this revision). Next step: **independent design review** of the design contract against actual source, plus product-owner decisions D-1/D-2/D-3.
3. G3 implementation — **only after** design review acceptance and separate explicit authorization.
4. G4 design → G4 implementation (depends on accepted G3).
5. G5 design → G5 implementation (owns production culling, Entry-ownership decision P3-1, indexed-vs-unculled pixel equivalence, and any fixed-reference performance re-sampling).

Windows Debug/Release are mandatory per gate; macOS stays deferred until after V1.0. No new infrastructure, GIS dependency, schema/persistence work, generalized concurrency, or broad UI work is admitted.

## 8. Historical note

All delivery-time gate statements, review records and dispositions from V0.1–V0.6 remain in those files and are incorporated by reference; where a later gate entry supersedes an earlier statement, the latest accepted entry in `plan.md` is authoritative. V0.6's header ("G3–G5 blocked / not authorized") remains accurate for *implementation*; this revision records that G3 *design authoring* (the route's step 2) is now delivered and awaiting design review, which V0.6 anticipated as "the next planned route step".
