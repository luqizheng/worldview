# PRA-03 — Projection, Spatial Index and Geometry Interaction Implementation Taskbook V1.0

- Date: 2026-12-16
- Status: **G1/G2 APPROVED AND INTEGRATED; G3 DESIGN V0.3 ACCEPTED AND INTEGRATED; G3 IMPLEMENTATION PREPARED / NOT AUTHORIZED; G4/G5 NOT AUTHORIZED**
- Planning authority: repository-root `plan.md`; this Taskbook owns PRA-03 work-package detail.
- Accepted G3 design: `docs/map-engine/PRA-03-G3-HIT-TESTING-DESIGN-v0.3.md`
- G3 design review: `docs/map-engine/PRA-03-G3-HIT-TESTING-V0.3-TARGETED-INDEPENDENT-REVIEW-RESULT.md`
- G3 implementation preparation: `docs/map-engine/PRA-03-G3-IMPLEMENTATION-TASK-v0.1.md`
- Integrated baseline: `master` @ `8aae8dbf43b75d0d5bd617f14da4abfb43c4fa86` (PR #125 merge)
- Execution model: Windows-only before V1.0; local-first single-machine desktop; one work package at a time; serial G3 → G4 → G5.

## 1. Purpose and authority

PRA-03 provides map-presentation spatial capabilities without creating a second geometry authority. Core Domain remains the sole owner of formal geometry and persisted map truth. Presentation owns immutable snapshot-scoped spatial indexes, hit-test evaluation and ephemeral interaction proposals. Desktop owns frame capture, viewport conversion and UI orchestration.

This Taskbook V1.0 supersedes V0.9 for current gate status and future execution planning. V0.9 and earlier taskbooks remain unchanged as historical records. The latest accepted entry in `plan.md` is authoritative for project-level status.

## 2. Integrated gate ledger

| Gate | Status | Evidence |
|---|---|---|
| G1 coordinate/projection foundation | **APPROVED / ACCEPTED / INTEGRATED** | `plan.md` historical G1 acceptance entries |
| G2 immutable snapshot spatial index | **APPROVED / ACCEPTED / INTEGRATED** | `plan.md §10.76`; PR #119/#120 |
| Post-G2 source/documentation baseline | COMPLETE for G3 design baseline | `plan.md §10.78`; route review and source audit |
| G3 design V0.3 | **ACCEPTED / INTEGRATED** | PR #125; merge commit `8aae8dbf43b75d0d5bd617f14da4abfb43c4fa86`; targeted review PASS |
| G3 implementation | **PREPARED / NOT AUTHORIZED** | Implementation task V0.1; requires separate explicit product-owner authorization |
| G4 design/implementation | **NOT AUTHORIZED** | Depends on accepted G3 implementation and its own design/authorization gates |
| G5 design/implementation | **NOT AUTHORIZED** | Separate production-renderer/culling design and authorization gates |

PR #125 was merged after the product owner explicitly approved design acceptance and merge. Its merge authorizes the V0.3 design contract only. It does not authorize production code changes.

## 3. Binding product decisions

The product owner confirmed D-1/D-2/D-3 as binding in PR #125 comment `7647949620` (2026-12-12T08:11:11Z). The decisions are unchanged:

| ID | Binding decision | Implementation consequence |
|---|---|---|
| D-1 | Default tolerance = **6 logical pixels (DIP)** | Do not multiply the default by RenderScaling; any later override must remain explicit and validated |
| D-2 | **Exact-first + Visual Stack** | Then deterministic draw order, equal-Order stable collection order, footprint distance and ItemId ordinal |
| D-3 | **A′ event-time latest complete immutable frame approximation** | Capture at the hit-test entry point; reject stale identity; do not claim a compositor-presented-frame guarantee |

These are product policy decisions, not implementation authorization.

## 4. Accepted G3 semantics

The normative contract is V0.3. This section is a concise implementation index, not a competing specification.

- **Result model:** typed Exact/Near candidate classification, NoHit and Indeterminate outcomes; frame identity includes exact Snapshot reference, ContentIdentity and ViewportGeneration.
- **Point:** footprint is the union of actually painted components. Fill disc exists iff fill is painted. Stroke annulus exists iff stroke width converts; stroke-only inner disk is not Exact. Fill+stroke forms the disc through the outer radius. Width-conversion failure mirrors the renderer fallback. Hairline and radius-underflow raster behavior are fixture-pinned.
- **Line:** round-cap/round-join stroke footprint, represented by segment capsules; degenerate segments are handled explicitly.
- **Polygon:** EvenOdd fill evaluated per polygon element; ring order/winding has no exterior/hole role; boundary stroke evaluated separately.
- **Tolerance:** logical-pixel tolerance converted through the captured frame; D-1 default is 6 DIP; DPI/RenderScaling is applied only at the device boundary.
- **Candidates:** exactly one candidate per SceneContentItem, retaining all matching element/part evidence and one deterministic representative.
- **Ranking:** Exact before Near; family Visual Stack Point > Line > Polygon; reverse draw order within family; equal-Order layers follow renderer stable-sort collection order; then footprint distance and ItemId ordinal.
- **Failure:** any potentially relevant unsafe/ambiguous candidate evaluation makes the entire query Indeterminate. Failed candidates must not be dropped or converted to NoHit; partial selectable results are forbidden.
- **Frame:** A′ capture-at-event uses one latest complete immutable frame consistently; it does not guarantee compositor presentation or a fixed temporal bound.
- **Numerics:** use the V0.3 numerical policy and fail closed when the required error/completeness bound cannot be established. No epsilon inflation of closed interval semantics.

## 5. V0.3 targeted-review follow-ups — non-blocking P3

The targeted independent review passed and recorded four P3 precision findings. They do not reopen design acceptance, but must be carried into implementation and any later documentation correction:

| ID | Finding | Required handling in G3 implementation preparation/implementation |
|---|---|---|
| N-01 | Domain A's `|c|`-only bound omits catastrophic-cancellation cases where large operands produce small final coordinates | Do not rely on final `|c|` alone. Bound the magnitudes of the actual transform operands/intermediates used by the implementation; if the applicable bound cannot be proven, fail closed as Indeterminate. Domain B remains valid under its bounded-operand premise. |
| N-02 | Error budget names stroke width but omits Point marker radius, which uses the same length conversion path | Treat every converted length independently, including both marker radius `r` and stroke width `w`; include `r` in Domain B constraints and in the numerical/fixture matrix. |
| N-03 | Printed inequality `4u64·2^22.2 < 2^-30` is false | Do not copy this inequality into implementation comments/tests. The recomputed contribution is approximately `2.18×10^-9 ≈ 2^-28.8`; it remains negligible relative to the stated slack. Any documentation correction must use the corrected value. |
| N-04 | Fill-disc radius narrowing to device 0.0 is not explicitly fenced like stroke hairline | Add a radius-underflow fixture and renderer pixel cross-check. Keep analytic map-space classification separate from the raster-only zero-radius behavior; do not invent a new query semantic. |

These are implementation safeguards/fixture obligations, not permission to change the accepted V0.3 contract silently. If implementation evidence shows a normative semantic change is needed, stop and propose a versioned design amendment before coding beyond that point.

## 6. G3 implementation work package

The prepared task is `docs/map-engine/PRA-03-G3-IMPLEMENTATION-TASK-v0.1.md`.

### 6.1 Scope

- Add Presentation map-space geometry evaluators, typed result/evidence types and deterministic ranking primitives.
- Add Desktop-internal frame-bound orchestration that consumes the existing G2 index and frame inputs.
- Add independent Presentation.Tests mathematical oracles and family/ranking/staleness/randomized fixtures.
- Add Desktop.Tests frame/tolerance and Renderer pixel cross-check fixtures.
- Reuse existing projects, dependencies, Renderer, Binding, Coordinator and G2 APIs as read-only authorities/seams.

### 6.2 Explicit exclusions

- No edits to existing production source files unless the implementation task is amended and separately reviewed; expected production changes are new files only.
- No changes to `MapSceneRenderer`, `MapViewportBinding`, `MapViewportControl`, `SnapshotSpatialIndex` or `ViewportQueryRegion`.
- No UI gesture wiring, selection UX, cycling UI or editor command.
- No geometry mutation, topology operation, persistence, schema or Domain/Application changes.
- No snapping (G4), production renderer culling (G5), GIS dependency, new infrastructure or generalized concurrency.
- No macOS implementation/CI/acceptance before V1.0; Windows Debug/Release are mandatory.

### 6.3 Serial implementation sequence

1. Reconfirm exact source baseline and project/test conventions.
2. Implement independent test-side oracles and adversarial numeric fixtures.
3. Implement pure Presentation geometry primitives and Point/Line/Polygon evaluators.
4. Implement deterministic item candidate assembly and ranking.
5. Implement Desktop frame capture, transform/tolerance conversion, G2 candidate retrieval and stale-result rejection.
6. Complete renderer pixel cross-checks, fixed-seed randomized tests and full Windows Debug/Release validation.
7. Run fresh-clone independent code review and close all findings.

Do not start a later step while the preceding step has unresolved correctness failures.

## 7. Implementation acceptance gate

G3 implementation can be accepted only when all conditions in the implementation task are met, including:

- exact V0.3 semantics for Point/Line/Polygon;
- complete Exact/Near/NoHit/Indeterminate propagation;
- exact Snapshot reference + ContentIdentity + ViewportGeneration validation;
- D-1/D-2/D-3 behavior;
- independent oracle isolation and zero divergence on deterministic fixtures/randomized corpus;
- Renderer pixel cross-checks including hairline and radius underflow;
- N-01/N-02 numerical operand/length bounds and fail-closed behavior;
- no prohibited production seams or scope expansion;
- full Windows Debug and Release suites green on exact implementation HEAD;
- independent fresh-clone review PASS.

## 8. Authorization status

**G3 implementation remains NOT AUTHORIZED.** This Taskbook and the implementation task are preparation artifacts only. A separate explicit product-owner authorization is required before any production or test source change for G3.

G4 and G5 remain **NOT AUTHORIZED** and must not begin in parallel or as incidental scope.

---

*End of Taskbook V1.0. This revision records PR #125 design acceptance/integration, the G3 implementation preparation boundary and non-blocking N-01…N-04 handling. It does not authorize implementation.*