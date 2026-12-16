# PRA-03 G3 Implementation Task V0.1 — Narrow-Phase Hit Testing

- Date: 2026-12-16
- Status: **READY FOR PRODUCT-OWNER AUTHORIZATION — NOT AUTHORIZED**
- Repository: `luqizheng/worldview`
- Preparation baseline: `master` @ `8aae8dbf43b75d0d5bd617f14da4abfb43c4fa86`
- Accepted design authority: `docs/map-engine/PRA-03-G3-HIT-TESTING-DESIGN-v0.3.md`
- Design acceptance: PR #125 merged by `8aae8dbf43b75d0d5bd617f14da4abfb43c4fa86`
- Review evidence: `docs/map-engine/PRA-03-G3-HIT-TESTING-V0.3-TARGETED-INDEPENDENT-REVIEW-RESULT.md` (PASS)
- Planning authority: `plan.md`; detailed ledger: PRA-03 Taskbook V1.0

## 1. Purpose

Implement the accepted G3 narrow-phase hit-testing capability: given a pointer position and one immutable viewport frame, determine which indexed map items are geometrically hit, classify exact versus near hits, return deterministic candidates, and reject stale or unsafe queries.

G2 already provides the immutable snapshot-scoped broad-phase index. G3 adds geometry-aware narrow-phase evaluation and frame-bound orchestration. It does not change formal geometry truth.

**This document prepares the implementation task only. It does not authorize source changes.** Work may begin only after a separate explicit product-owner authorization naming this task/version.

## 2. Exact baseline and preflight

Preparation baseline is the PR #125 merge commit:

`8aae8dbf43b75d0d5bd617f14da4abfb43c4fa86`

Before any separately authorized implementation begins, the implementer must:
1. Fetch current `origin/master` and record its exact SHA; do not assume this preparation SHA is still current.
2. Confirm no intervening source changes affect the listed G2, Renderer, geometry, frame or transform seams.
3. Re-read `plan.md`, Taskbook V1.0, this task and G3 design V0.3.
4. Inspect the current source and tests directly; prior review line numbers are evidence pointers, not substitutes for current source.
5. Confirm clean worktree and current Windows Debug/Release baseline.
6. Stop and report if the current source invalidates a normative V0.3 assumption or requires modifying a prohibited seam.

No code may be changed during this preflight unless the product owner has separately authorized implementation.

## 3. Normative behavior

V0.3 is the sole current G3 design authority. This section summarizes its implementation obligations; it does not replace its equations or detailed fixtures.

### 3.1 Typed result and evidence model

Implement the V0.3 result envelope with typed states:
- `Candidates`: one or more ordered SceneContentItem candidates, each classified Exact or Near and carrying source identity, geometry family, footprint/distance facts and all matching element/part evidence.
- `NoHit`: successful evaluation with no candidate.
- `Indeterminate`: query cannot safely produce a selectable answer; includes diagnostic reason(s), and never exposes a partial selectable result.

Keep one candidate per `SceneContentItem`. Preserve all matching polygon elements/line parts as evidence; choose representative evidence deterministically. Do not silently merge distinct items.

Finalize the result's screen-position value without widening the existing Desktop-internal `ViewportLogicalPixel` API into Presentation. Prefer the Presentation-owned screen-position value described in V0.1 §4.3, unless current source or V0.3 explicitly requires another ownership-safe shape. Record this mechanical choice in the implementation report.

### 3.2 Point

- Use the actually-painted footprint, not style-field presence.
- Fill disc exists iff fill is painted.
- Stroke annulus exists iff width conversion succeeds; Exact uses the painted annulus, not its unpainted inner disk.
- Fill+stroke uses the union, with the outer radius defined by the V0.3 contract.
- Width-conversion failure mirrors Renderer fallback exactly.
- Handle zero/tiny radius, zero/large width, `w ≥ 2r`, width conversion failure, stroke hairline and fill-radius underflow.
- Near distance is measured from the actual painted footprint with closed interval semantics.

### 3.3 Line

- Evaluate each supported segment as a round-capped/round-joined capsule footprint.
- Handle zero-length, near-zero, collinear, very long, extreme and subnormal segment cases per V0.3.
- Near distance is measured from the stroke-extended footprint, not the centerline alone.
- Renderer-mirroring skip behavior must match actual stroke conversion behavior.

### 3.4 Polygon

- Evaluate EvenOdd fill parity independently per polygon element.
- Do not infer exterior/hole roles from ring order or winding.
- Evaluate boundary stroke separately from fill.
- Preserve nested-ring parity, winding/order invariance, boundary inclusion and degenerate-ring behavior exactly as specified in V0.3.
- Use robust, scale-normalized predicates and the specified filtered exact-orientation strategy; use BCL `System.Numerics.BigInteger` fallback as designed. No third-party geometry/numerics package.

### 3.5 Ranking and candidate aggregation

- Exact before Near.
- Visual Stack family priority: Point > Line > Polygon.
- Reverse draw order within family.
- Equal-Order layers follow the Renderer stable-sort collection order (later-collected is topmost).
- Then footprint distance and ItemId ordinal.
- The ordering must be a strict deterministic total order for all valid candidates.
- Any potentially relevant candidate failure makes the whole query Indeterminate; no successful candidate may mask a failure.

### 3.6 Frame and viewport orchestration

- Capture one latest complete immutable frame at pointer-event time (A′) inside the hit-test entry point.
- Validate exact Snapshot reference, ContentIdentity and ViewportGeneration.
- Convert pointer position and tolerance using that same captured frame.
- Default tolerance is 6 logical pixels; do not multiply by RenderScaling.
- Query the existing G2 index against the exact captured snapshot; validate the index's identity contract and consume it as-is.
- Reject stale/mismatched frame/index identity.
- Do not claim last-compositor-presented-frame semantics or a fixed temporal upper bound.
- Keep the API Desktop-internal; no UI gesture wiring is part of G3.

## 4. Architecture and file boundary

Expected production additions follow V0.1 design §11.1, subject to a fresh source check:

**WorldView.Presentation**
- `Scene/HitTesting/SceneHitTestStatus.cs` (and associated enums)
- `Scene/HitTesting/SceneHitCandidate.cs`
- `Scene/HitTesting/SceneHitTestResult.cs`
- `Scene/HitTesting/SceneHitGeometry.cs` (internal pure geometry/numeric helpers)
- `Scene/HitTesting/SceneHitEvaluator.cs`
- `Scene/HitTesting/SceneHitRanking.cs`

**WorldView.Desktop**
- `Rendering/ViewportHitTest.cs` (internal frame-bound orchestration)

**Tests**
- Presentation.Tests: independent oracles; Point, Line, Polygon, ranking/tie, snapshot-staleness and fixed-seed randomized tests.
- Desktop.Tests: frame/tolerance conversion tests and Renderer pixel cross-check tests.

Expected test paths are detailed in V0.1 §11.2. Existing project files should be reused. Add files to projects only through their existing project conventions.

### 4.1 Prohibited existing seams

Unless a separate design amendment and authorization explicitly changes this boundary, do not modify:
- `MapSceneRenderer`
- `MapViewportBinding`
- `MapViewportControl`
- `SnapshotSpatialIndex`
- `ViewportQueryRegion`
- existing formal geometry types or Domain/Application code
- database/schema/migrations/project persistence

No UI wiring, snapping, culling, selection cycling, editing commands, or new dependencies.

## 5. Independent test and verification requirements

### 5.1 Oracle isolation

Test-side oracles must be independent of production evaluators. They may share public data types but must not call production distance, containment, parity, ranking or classification methods to generate expected values.

Use exact/dyadic fixtures where specified. Keep randomized tests deterministic with fixed, recorded seeds. Random tests supplement but never replace boundary/equality/extreme fixtures.

### 5.2 Required fixture families

At minimum, implement the full V0.3 design matrix:
- Point fill-only, stroke-only, fill+stroke, stroke-only inner hole/band/outer edge, (w ≥ 2r), conversion fallback, zero/tiny radius, hairline and radius-underflow.
- Line zero-length, near-zero, collinear, endpoint/cap, exact threshold, huge finite coordinates, overflow-prone raw intermediates and subnormal/collapsed scaled segments.
- Polygon EvenOdd nested parity, three-level nesting, ring order/winding permutation, fill-only, stroke-only, fill+stroke, boundary/vertex, degenerate and extreme-coordinate cases.
- Candidate aggregation, one candidate per item, representative evidence, strict total ordering, equal-Order stable ordering and repeated-run determinism.
- Snapshot reference mismatch, ContentIdentity mismatch, ViewportGeneration staleness, frame capture consistency and invalid query bounds.
- N1–N9 extreme-value vectors with the corrected V0.3 intermediates and expected outcomes.
- Renderer pixel cross-checks against the actual renderer, including Skia hairline and zero-device-radius fill behavior.
- Fixed-seed randomized production-vs-oracle comparisons.

### 5.3 P3 follow-ups N-01…N-04 become explicit implementation safeguards

These findings are non-blocking for design acceptance but must not be lost:

- **N-01 catastrophic cancellation:** the Domain A proof cannot key only on the final projected coordinate `|c|` when large operands can cancel. Bound the actual operand magnitudes/intermediate steps (including viewport origin/camera offset and scaled vertex displacement). If the applicable bound cannot be established, fail closed as Indeterminate. Do not silently rely on Domain A outside its proven premise. Domain B is usable only when every stated operand is within its bounded domain.
- **N-02 marker radius:** include each converted length in the error budget. Point radius `r` and stroke width `w` both pass through length narrowing. Domain B must constrain `r` as well as `w`; a conservative combined budget must account for radius and width contributions without omission or double counting. Add a beyond-magnitude radius fixture.
- **N-03 corrected arithmetic:** use the corrected binary64 contribution `4u64 × 2^22.2 ≈ 2.18×10^-9 ≈ 2^-28.8`; never reproduce the false `< 2^-30` inequality.
- **N-04 radius underflow:** add a renderer pixel fixture for a positive map-space fill radius that narrows to device radius 0.0. This is a raster cross-check obligation; do not silently redefine map-space Exact/Near semantics based on Skia's zero-radius rasterization.

If these safeguards require a change to V0.3's normative result semantics, numerical guarantee or API boundary, stop and request a versioned design amendment before proceeding.

## 6. Serial execution phases

Execute strictly in this order; do not run multiple phases or work packages concurrently.

1. **P0 — Baseline/preflight:** exact master SHA, clean tree, current source seam verification, Windows Debug/Release baseline.
2. **P1 — Test oracle foundation:** implement independent oracles and core fixture definitions; demonstrate oracle self-checks before production evaluator tests.
3. **P2 — Presentation geometry core:** stable numeric primitives, Point/Line/Polygon evaluators and typed evidence.
4. **P3 — Candidate aggregation/ranking:** one candidate per item, deterministic representative evidence and strict total order.
5. **P4 — Desktop orchestration:** capture-at-event, frame identity validation, pointer/tolerance conversion, G2 broad phase and fail-closed propagation.
6. **P5 — Integration verification:** Renderer pixel cross-checks, fixed-seed randomized corpus, complete Debug/Release test suites.
7. **P6 — Independent review:** fresh clone, exact implementation HEAD, full diff/source review, findings closed before acceptance.

A phase cannot be declared complete from code compilation alone. Each phase requires its listed tests/evidence and an updated task report.

## 7. Acceptance criteria

G3 implementation is complete only when all are true:

1. Point/Line/Polygon footprints match V0.3 and actual Renderer semantics.
2. Exact/Near/NoHit/Indeterminate are unambiguous; no failed evaluation is converted to NoHit.
3. One candidate per SceneContentItem; all evidence retained; representative selection and global ranking are deterministic.
4. Snapshot reference + ContentIdentity + ViewportGeneration are validated consistently.
5. D-1/D-2/D-3 are implemented exactly.
6. Tolerance remains logical-pixel based and zoom-stable.
7. Independent oracles have zero divergence across all required fixtures and fixed-seed randomized cases.
8. Renderer pixel cross-checks pass, including hairline and radius-underflow behavior.
9. N-01/N-02 operand and length bounds are enforced or fail closed.
10. No prohibited existing seam, dependency, persistence, UI, G4 or G5 scope is introduced.
11. Windows Debug and Release full suites pass on the exact implementation HEAD.
12. A fresh-clone independent code review returns PASS and all blocking findings are closed.
13. The implementation report records exact base/head SHA, file list, test counts, CI run IDs, limitations and independent-review evidence.

## 8. Stop conditions

Stop without broadening scope if:
- current source contradicts V0.3;
- a correct implementation requires modifying a prohibited seam;
- N-01/N-02 cannot be enforced without changing accepted semantics;
- independent oracles cannot be kept independent;
- Skia pixel behavior contradicts the accepted analytic contract;
- any P0/P1/P2 defect appears;
- the implementation requires a new dependency, persistence, schema, Domain/Application operation, UI flow or concurrency infrastructure.

Report the smallest evidence-backed decision needed from the product owner. Do not work around a design conflict by silently changing the contract.

## 9. Authorization gate

**NOT AUTHORIZED.**

This task is prepared and ready for a separate product-owner decision. Until explicit authorization is recorded:
- do not edit production source;
- do not edit test source;
- do not create implementation commits;
- do not start implementation phases P0–P6 as an execution task;
- do not start G4 or G5.

An explicit authorization should identify this exact task (`PRA-03 G3 Implementation Task V0.1`) and permit G3 source/test changes within §§4–8. Any scope expansion remains separately gated.

---

*End of G3 Implementation Task V0.1 — prepared only; no implementation authorization is granted.*