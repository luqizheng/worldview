# PRA-03 — Projection, Spatial Index and Geometry Interaction Implementation Taskbook V0.8

- Date: 2026-12-12
- Status: **G1 APPROVED AND INTEGRATED; G2 APPROVED, ACCEPTED AND INTEGRATED; POST-G2 BASELINE COMPLETE; G3 DESIGN V0.2 READY FOR SECOND DESIGN REVIEW; G3 IMPLEMENTATION AND G4–G5 NOT AUTHORIZED**
- Supersedes: V0.7 for current planning; V0.1–V0.7 remain unchanged historical records.
- Source baseline: master @ `fdb4d6bc12141d3ac15066f2e250c644952748aa`
- Design branch: `design/pra-03-g3-hit-testing-contract`
- Repository: https://github.com/luqizheng/worldview
- Current design: `docs/map-engine/PRA-03-G3-HIT-TESTING-DESIGN-v0.2.md`
- Review-fix baseline: V0.1 review HEAD `995427f8f4b5c839bfa195b7080d15b5e4385fd0`
- Execution model: local-first single-machine desktop; serial work packages; Windows Debug/Release mandatory under the current roadmap; macOS platform work remains governed by plan.md §10.36.

---

## 1. Objective and authority

PRA-03 adds the minimum correct spatial-presentation capability needed to make the map renderer interactive while retaining Core Domain as the sole geometry authority.

- G1 identity adapter: approved and integrated.
- G2 spatial index: approved, accepted and integrated.
- G3 hit testing: design only; implementation awaits independent design acceptance and separate explicit product-owner authorization.
- G4 snap proposals: blocked.
- G5 production renderer integration: blocked.

The V0.2 design contract is normative for G3. Where it corrects V0.1, V0.2 takes precedence. V0.1, V0.6 and V0.7 are preserved unchanged.

## 2. Gate ledger

| Gate | Status | Evidence |
|---|---|---|
| G0 baseline source audit | APPROVED_WITH_FOLLOW_UP; P2 closure recorded | Taskbook V0.5; G0 closure record |
| G1 predicate and identity adapter | APPROVED / INTEGRATED | plan.md §§10.62–10.69 |
| G2 spatial index | APPROVED, ACCEPTED AND INTEGRATED | plan.md §10.76; PR #119/#120 |
| Post-G2 baseline | COMPLETE | PR #124; master baseline `fdb4d6bc` |
| G3 design V0.1 | Superseded historical review candidate; review returned CHANGES REQUIRED | review HEAD `995427f8` |
| **G3 design V0.2** | **DELIVERED — READY FOR SECOND DESIGN REVIEW** | this revision; V0.2 contract |
| G3 implementation | **BLOCKED / NOT AUTHORIZED** | requires second review acceptance and separate explicit authorization |
| G4 snap proposals | **BLOCKED / NOT AUTHORIZED** | depends on accepted G3 and its own gate |
| G5 renderer integration | **BLOCKED / NOT AUTHORIZED** | separate design/implementation gates |

## 3. Baseline and retained architecture

The post-G2 baseline and V0.1 source audit remain applicable where not amended by V0.2:

- `SnapshotSpatialIndex` is an immutable snapshot-scoped broad-phase index; identity validation uses exact Snapshot reference plus ContentIdentity.
- The index is not a narrow-phase hit test and does not own geometry truth.
- Presentation owns pure map-space geometry evaluation and result types.
- Desktop owns frame capture, pointer conversion, tolerance conversion and orchestration.
- Renderer semantics remain the source of footprint truth: Point marker fill/stroke, Line round-cap/round-join stroke, Polygon per-element EvenOdd fill and separately drawn centered boundary stroke.
- Polygon ring order/winding has no exterior/hole role.
- Frame identity includes Snapshot reference, ContentIdentity and ViewportGeneration.
- No new project, package, GIS dependency, persistence schema or generalized concurrency framework is admitted.

See V0.6 §§3–4 and V0.1 design §3 for the detailed source audit.

## 4. G3 design V0.2 delivery and review-fix closure

### 4.1 Product decisions — pending product-owner confirmation (corrected)

**Correction (review-fix continuation, 2026-12-12):** the review-fix instruction requires the contract to carry D-1/D-2/D-3 as **recommendations pending explicit product-owner confirmation**, not as approved decisions. An earlier delivery on this branch (commit `8f94fa09`) recorded them as approved on 2026-12-12; that claim is retained as historical context only. The recommended values and their safe-while-unconfirmed behaviors:

| ID | Decision | Recommended contract (pending confirmation) |
|---|---|---|
| D-1 | Default tolerance | **6 logical pixels (DIP)**; RenderScaling does not multiply it; explicit required query parameter until confirmed |
| D-2 | Overlap policy | **Exact-first + Visual Stack**, followed by deterministic draw-order/distance/ItemId tie-breaks; safe while unconfirmed (deterministic; matches screen stacking) |
| D-3 | Frame policy | **A′ event-time latest complete frame approximation**; stale identity is rejected; no presented-frame guarantee; safe while unconfirmed (only source-supported well-defined binding) |

These decisions remain recommendations pending confirmation; neither approval nor rejection authorizes implementation.

### 4.2 Review findings and dispositions

| Finding | Severity | Required correction | V0.2 disposition |
|---|---|---|---|
| P1-01 Polygon Near distance | P1 | Measure distance from true stroke-extended footprint; for stroke use `max(0,d_ring-w/2)`; Near iff that distance ≤ tolerance | §2.3 |
| P1-02 Candidate granularity | P1 | One candidate per SceneContentItem; collect per-element evidence; deterministic representative evidence; unique item-level total ordering | §§2.4–3 |
| P1-03 Numerical stability | P1 | Scale-normalized distance/predicate operations; detect ambiguous/unsafe arithmetic; candidate-level failure propagation to query Indeterminate | §4 |
| P1-04 Frame timing claim | P1 | Remove “one render tick” bound; event-time capture does not prove compositor presentation | §5 |
| P2-01 Point Near distance | P2 | Measure from radius `r+w/2` when stroked, otherwise `r` | §2.1 |
| P2-02 Indeterminate propagation | P2 | Any potentially relevant candidate evaluation failure makes the whole query Indeterminate; no partial selectable result or false NoHit | §4.3 |
| P2-03 AA guard / float narrowing | P2 | Separate AA coverage, coordinate narrowing, stroke-width narrowing and hairline behavior; remove universal 1px claim | §6 |

### 4.3 Normative G3 semantics after correction

- Point footprint radius: `r+w/2` if stroked, otherwise `r`; Near distance is measured from this outer radius.
- Line footprint: union of round-capped radius-`w/2` segment capsules; Near distance is `d_centerline-w/2`.
- Polygon: fill parity and boundary stroke are independent; Near distance outside a stroked footprint is `max(0,d_ring-w/2)`; fill-only uses `d_ring`.
- One SceneHitCandidate per SceneContentItem. Candidate retains all matching element/part evidence and chooses one deterministic representative.
- Cross-item ranking is Exact → family visual stack (Point > Line > Polygon) → reverse draw order within family → footprint distance → ItemId ordinal.
- Any unsafe/ambiguous candidate evaluation makes the complete query Indeterminate. No failed candidate may be silently dropped.
- Whole-frame paintability mirroring (V0.2 §10.1): if any eligible item's RenderBounds escapes the transformable world window `cam ± MaxValue/(2·Zoom)`, the whole query is Indeterminate (`RendererTransformFailure`) — a renderer blank frame (whole-Draw AOORE catch, verified `MapSceneRenderer.cs:16–38`) can never surface as a misleading NoHit.
- Capture one latest complete immutable frame at pointer-event time. This is not a presented-frame guarantee and has no fixed temporal upper bound.
- The one-device-pixel AA guard is not a universal bound for float coordinate/stroke narrowing or hairline rasterization.

Full normative details, equations, failure categories and required fixtures are in the V0.2 design contract.

## 5. Required second independent design review

The second reviewer must verify:

1. Every V0.1 conflict listed in V0.2 §1 is superseded unambiguously.
2. Point/Line/Polygon Near distances are measured from true rendered footprint edges.
3. One item yields at most one candidate, all matching geometry evidence is retained, and ranking is a strict total order.
4. Scale-normalized arithmetic avoids direct overflow-prone products; all ambiguous/unrepresentable cases fail closed as Indeterminate.
5. Candidate-level failure cannot be hidden by a successful candidate and cannot produce partial selectable results.
6. Event-time frame semantics contain no compositor-presented or one-render-tick promise.
7. AA coverage, coordinate narrowing, stroke narrowing and hairline behavior are distinct proof obligations.
8. D-1/D-2/D-3 are recorded with the corrected decision state of §4.1 (pending product-owner confirmation; historical approval claim retained as context) without implying implementation authorization.
9. V0.1, V0.6 and V0.7 are unchanged; diff contains documentation only.
10. No G3 implementation, G4 or G5 work has begun.
11. The enrichment section (V0.2 §10) is consistent with §§1–9: the whole-frame paintability mirroring (§10.1), the concrete numeric instantiation (§10.2), the strict-total-order proof (§10.3), the quantified AA bounds (§10.4) and the extreme-value vectors N1–N9 (§10.5) hold against the actual renderer source and are executable as written.

The review must inspect the actual current source baseline and V0.2 text, not rely only on this summary.

## 6. G3 implementation remains a separate future work package

Only after the second review returns APPROVED (or all required follow-ups are closed) may a separate implementation task be prepared for product-owner authorization.

Expected implementation boundaries, subject to that future authorization:
- Presentation: map-space narrow-phase evaluators, typed result/evidence/failure model and deterministic item ranking primitives.
- Desktop: capture-at-event orchestration, transform/tolerance/query bounds, broad-phase acquisition and stale-result rejection.
- Tests: independent mathematical oracles, numeric adversarial fixtures, candidate-failure propagation, deterministic ranking and renderer pixel cross-checks.
- No changes to formal geometry authority, persistence, schema, Renderer production drawing, Binding/Coordinator lifecycle, G4 snapping or G5 culling unless separately designed and authorized.

## 7. Serial route

1. ~~G1~~ — complete.
2. ~~G2~~ — approved, accepted and integrated.
3. ~~Post-G2 baseline~~ — complete.
4. **G3 design second review** — current next step.
5. G3 implementation — not authorized.
6. G4 design/implementation — blocked.
7. G5 design/implementation — blocked.

Windows Debug/Release verification is mandatory for implementation gates. Platform scope remains as recorded in the current project roadmap; no macOS validation claim is made by this design-only delivery.

---

*End of Taskbook V0.8. This revision records design corrections and product decisions only; it does not authorize code implementation.*
