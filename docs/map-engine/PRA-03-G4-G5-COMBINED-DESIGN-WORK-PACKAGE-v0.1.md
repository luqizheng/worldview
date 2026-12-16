# PRA-03 G4 + G5 Combined Design Work Package V0.1

- Date: 2026-12-16
- Status: **AUTHORIZED DESIGN WORK PACKAGE; DESIGN DRAFT / SOURCE VALIDATION IN PROGRESS; NO IMPLEMENTATION AUTHORIZED**
- Baseline: G3 merge commit `c37f5cbedf9c8160a3b24f707519de1a163ba810`; latest verified documentation-ledger head at authorization `c372b81696b4aa52e6d17b2bb1c4d7b2ba9b2173`
- Planning authority: repository-root `plan.md`; PRA-03 G3–G5 Route and Dependency Review V0.1; ME-06 Shared Interaction & Tool Contracts V0.3
- Scope: one combined design package with two independently owned contracts. G4 and G5 remain separate runtime capabilities and separate implementation gates.

## 1. Authorization and boundaries

The product owner authorized combining G4 and G5 **design work only** into `WP-PRA03-G4-G5-DESIGN`.

Included:
- G4 Snap Policy and Proposal Contract.
- G5 Renderer Culling Contract.
- Shared dependency/source audit, test-oracle planning and cross-contract review.
- A focused product decision record for Polygon snapping eligibility.

Not authorized:
- G4 or G5 implementation.
- UI gesture wiring, selection workflow or snapping preview integration.
- Production renderer changes or culling activation.
- Domain geometry/topology mutation, persistence, schema/migration or project-format changes.
- New package/GIS dependency or generalized concurrency infrastructure.
- Merging G4 and G5 runtime APIs or collapsing their independent acceptance gates.

The package is executed serially: G4 design first, then G5 design, then joint review. No parallel work-package lanes.

## 2. Shared architectural invariants

1. Core Domain remains the sole authority for formal geometry, identity, topology, commands and persisted state.
2. Map Engine spatial queries operate against immutable, exact-snapshot-bound inputs; query results must carry enough source identity to reject stale results.
3. Renderer consumes immutable presentation snapshots and does not mutate formal map state.
4. G4 produces transient proposals only. A proposal is not a command, mutation, topology operation or persistence record.
5. G5 changes candidate enumeration only. For identical frame inputs, culling must preserve the uncullled renderer's pixels, draw order and style semantics.
6. Broad-phase spatial-index results are candidates, never proof of a geometric hit or snap.
7. Any uncertain, invalid or failed culling query must fail open to the uncullled path; it must never silently omit drawable content.
8. The app remains local-first, single-user and single-machine. Runtime async lifecycle correctness is required where real UI/background work interleaves, but no generalized concurrency framework is introduced.
9. V1 implementation/acceptance target remains Windows Debug and Release. macOS remains deferred until after V1.0.

## 3. G4 — Snap Policy and Proposal Contract

### 3.1 Bounded V1 candidate families

The design baseline covers:
- Point targets.
- Nearest point on each supported existing Line segment, with a well-defined segment parameter and endpoint behavior.

Polygon vertex and/or boundary snapping is **not assumed**. It remains a product decision and must be explicitly resolved before the G4 contract is frozen. Bézier, construction guides and other legacy snap families are excluded unless accepted current V1 geometry contracts and source prove they are required.

### 3.2 Required contract decisions

The G4 design must define:
- Snap-kind vocabulary and source geometry/component/element identity.
- Whether the query returns one winning proposal or a deterministically ranked proposal set. Recommendation to evaluate: return a ranked bounded set internally, with a separately specified UI selection policy; do not silently encode UI policy into geometry evaluation.
- Logical-pixel tolerance and its conversion using the captured viewport transform. This tolerance is independent of G3's hit tolerance and numerical robustness guards.
- Deterministic priority and tie-breaking across snap kind, distance and stable source identity.
- Point equality, line projection, clamping to segment endpoints, degenerate segment and non-finite input behavior.
- No-candidate and Indeterminate outcomes; no fallback may fabricate a snap coordinate.
- Proposal identity and provenance: source snapshot/content identity, viewport generation, policy version, source geometry identity, target coordinate, segment parameter (where applicable), logical-pixel distance and evaluation status.
- Staleness rules: reject proposals when source snapshot/content identity, viewport generation or policy version no longer matches; re-query before any later formal apply.
- Ephemeral lifecycle: proposals exist only for the active interaction; cancellation, tool/context change or frame invalidation clears them.

### 3.3 G4 oracle and test plan

Independent analytic oracles must not call production snap evaluators. Fixtures must cover:
- Exact Point match, just-inside/on/just-outside tolerance.
- Line interior projection, both endpoints, before/after segment clamping and zero-length segment.
- Competing Point/Line candidates, equal-distance ties and stable identity ordering.
- Coordinate transforms, zoom and RenderScaling invariance in logical pixels.
- Empty candidate set, malformed/non-finite input, numeric extremes and Indeterminate handling.
- Snapshot/content mismatch, viewport-generation mismatch, policy-version mismatch and cancellation.
- Repeated evaluation determinism and candidate-order independence.

Polygon fixtures are included only after the product decision chooses vertex and/or boundary eligibility.

## 4. G5 — Renderer Culling Contract

### 4.1 Responsibility and integration boundary

G5 alone owns production renderer culling. It may use the accepted G2 immutable snapshot spatial index to reduce the set of render candidates, but the index is only a conservative broad phase.

The design must identify the exact production renderer entry point and exact frame inputs from source. It must not assume that G3's internal hit-test query is a renderer API or that G4 proposal types belong in the render path.

### 4.2 Required correctness invariants

- The indexed and uncullled paths receive identical immutable snapshot, camera, viewport dimensions, RenderScaling and relevant style/frame state.
- Candidate enumeration may differ; final raster output must not.
- Existing draw order is preserved (the route baseline identifies Polygon → Line → Point); source audit must confirm the current production ordering before freezing this statement.
- Existing fill rules, ring/hole semantics, stroke widths, marker footprint, clipping, antialiasing and all style behavior remain unchanged.
- Bounds used for culling must be conservative for the actual rendered footprint. If current RenderBounds omit stroke/marker expansion or another visible extent, the design must document the required conservative expansion or fail-open rule rather than assume the bounds are sufficient.
- Empty viewport, extreme camera/zoom, invalid numeric values, missing index entries, stale/mismatched snapshot and query failure must fall back to uncullled rendering.
- Culling must not reorder drawing, mutate scene/domain state, access persistence or perform I/O in draw callbacks.

### 4.3 G5 oracle and test plan

The primary oracle is CPU pixel equivalence between indexed and uncullled rendering using identical frame inputs.

Required fixture families:
- Empty scene and empty viewport.
- Sparse and dense/clustered scenes.
- Long-extent Lines crossing the viewport with endpoints outside it.
- Polygons whose bounds overlap the viewport while geometry does not, plus holes/islands and boundary-touching cases.
- Point markers and thick strokes near viewport edges.
- Overlapping mixed geometry to expose draw-order changes.
- Extreme camera/zoom, non-finite/invalid query inputs and index/query failure.
- Snapshot mismatch and invalidation.

Acceptance requires exact pixel equality unless the source renderer/test harness proves a deterministic, documented platform-specific tolerance is unavoidable. Any tolerance must be justified and fixed before implementation, not relaxed after failures.

Performance sampling is secondary to correctness. Use fixed representative scenes, warm-up, repeatable measurements and compare indexed versus uncullled candidate/draw cost. Do not create benchmark infrastructure unless a concrete performance decision requires it.

### 4.4 G2 Entry invariant follow-up

The route review identifies a G2 P3 question about public Entry construction/invariants. G5 source audit must determine whether arbitrary Entry construction can cause false negatives or only diagnostic/encapsulation concerns. Tighten visibility or construction only if a real correctness/invariant leak is demonstrated; otherwise record it as non-blocking and do not expand scope.

## 5. Joint boundary review

G4 and G5 may share:
- immutable snapshot identity concepts;
- frame capture and viewport generation facts;
- G2 broad-phase candidate retrieval, where its query contract is appropriate.

They must not share:
- one result/proposal type;
- one tolerance or ranking policy;
- a UI gesture lifecycle as a renderer dependency;
- mutation or persistence behavior.

G4 answers: “Which geometric target could this interaction propose snapping to?”
G5 answers: “Which scene items must be submitted to the existing renderer without changing its output?”

No G4 proposal is consumed by G5. G5 does not depend on snap policy. The work-package ordering is for evidence reuse and review efficiency, not a runtime dependency.

## 6. Source-validation tasks before design acceptance

The current route record establishes architectural intent but is not a substitute for current-source verification. Before either contract is accepted, the design review must inspect and record exact source paths/lines for:
- G2 index API, query bounds semantics, Entry construction and snapshot identity.
- G3 result/query ownership and confirmation that it remains separate from snap proposals.
- Frame capture inputs, viewport generation lifecycle and coordinate conversion.
- Production renderer draw entry, current geometry draw order, fill/stroke/marker expansion, clipping and CPU testability.
- Whether the renderer's current RenderBounds conservatively cover painted footprints.
- Existing ME-06 interaction lifecycle semantics relevant to proposal cancellation/staleness.

If source evidence contradicts any assumption in this draft, update the contract before acceptance. Do not begin implementation to discover the answer.

## 7. Exit criteria

The combined design package is complete only when all are true:
1. G4 contract has deterministic result, tolerance, ranking, staleness and ephemeral-lifecycle semantics.
2. Polygon snap eligibility is explicitly decided by the product owner or explicitly excluded from G4 V1.
3. G4 independent analytic oracle and complete boundary/failure matrix are specified.
4. G5 source-backed integration point and conservative bounds behavior are verified.
5. G5 indexed-versus-uncullled pixel oracle and representative fixture matrix are specified.
6. G2 Entry invariant follow-up is dispositioned with source evidence.
7. Joint review confirms there is no accidental G4/G5 runtime coupling.
8. Independent design review reports no unresolved P0/P1/P2 findings; any P3 notes are dispositioned.
9. Root `plan.md` and a new PRA-03 Taskbook revision record the accepted design state and preserve earlier historical revisions unchanged.

## 8. Separate implementation gates

- G4 implementation: **NOT AUTHORIZED**. Requires accepted G4 design and a separate explicit product-owner authorization.
- G5 implementation: **NOT AUTHORIZED**. Requires accepted G5 design and a separate explicit product-owner authorization.
- G4 implementation and review must complete before G5 implementation begins, consistent with the serial PRA-03 route.
- No implementation work is implied by approval of this combined design package.

---
*End of PRA-03 G4 + G5 Combined Design Work Package V0.1.*


## 9. Execution update — G4 design draft created

- G4 draft contract: `PRA-03-G4-SNAP-POLICY-PROPOSAL-CONTRACT-v0.1.md` (commit `57b03c3b566cf5ecde0e3d00445b4407b18a2257`).
- G4 is **DRAFT / NOT ACCEPTED**. Polygon snapping eligibility remains a product decision; source validation is blocked because this repository is documentation-only and the live implementation source repository/path/commit has not been identified.
- G5 design has not started; the serial package order remains G4 design → G5 design → joint review.
- No implementation or UI wiring was performed or authorized.


## 10. Source-validation correction and G4 source audit — 2026-12-16

The earlier execution update in §9 incorrectly stated that this repository was documentation-only and that the implementation source was unavailable. The live C# source is in this same repository under `WorldView/src/`. This correction supersedes only that source-availability statement; historical entries are retained unchanged.

- Audited master source baseline: `e3f6c7bcaf3481e1812dc93756f77f955a040f5f`.
- G4 source audit: `PRA-03-G4-SOURCE-VALIDATION-ADDENDUM-v0.1.md`, commit `ea983ca9b4a7e10f055a5542f7cbee039bba5454`.
- Current G4 source-verified draft: `PRA-03-G4-SNAP-POLICY-PROPOSAL-CONTRACT-v0.2.md`, commit `057a8efab960851ff28a4beb200d20b3984361e4`. V0.1 remains unchanged as the earlier source-validation-blocked draft.
- Verified: G2 index exact snapshot binding, candidate eligibility and inclusive RenderBounds query; Point/Line scene geometry and stable source identity; immutable frame capture, viewport generation and logical-pixel transform; current MapGeometry-only eligibility boundary.
- Runtime boundary: ME-06 V0.3 specifies active tool/session identity and cancellation, but the current MapViewportControl only implements right-button pan. G4 must remain an engine-level query; the future interaction consumer owns session identity and cancellation.
- G4 remains DRAFT / NOT ACCEPTED pending Polygon snapping decision and independent review.
- G5 design is the next serial stage. G4/G5 implementation remains NOT AUTHORIZED.
- Documentation-only change; no production source, tests, UI, Domain or persistence files changed.


## 11. G5 source audit and design draft — 2026-12-16

- G5 source baseline: master `e3f6c7bcaf3481e1812dc93756f77f955a040f5f` (the audited production/test source paths remain unchanged by the subsequent documentation-only commits).
- G5 contract draft: `PRA-03-G5-RENDERER-CULLING-CONTRACT-v0.1.md`, commit `bc343dca58595ed22d70a45c6e74e226693f002f`.
- Verified production integration point: `MapSceneRenderer.DrawSnapshotContent` after existing frame guards/transform and before the Polygon → Line → Point passes.
- Verified existing G2 `ViewportQueryRegion.SelectVisibleCandidates` already provides four-corner inverse viewport bounds, one-device-pixel AA guard, inclusive RenderBounds candidate selection and fail-open behavior, but is explicitly not wired to the production renderer.
- Verified `RenderBounds` includes Point marker/stroke, Line stroke and Polygon stroke margins; exact pixel equivalence remains mandatory because raster AA/device float conversion cannot be proven by bounds arithmetic alone.
- Draw order must remain the original ordered MapGeometry stream filtered independently inside each existing type-major draw pass; never draw in index-query/ItemId/hash order.
- G2 Entry public-constructor concern disposition: non-blocking P3 on current evidence; constructed external entries cannot be injected into the index's private immutable array.
- **Open G5 design decision for independent review:** the production frame currently carries no index and Binding/Renderer do not own one. The draft recommends one derived immutable index per SceneSnapshot, built once per snapshot and never per frame; review must assess assembly-thread behavior, retained memory and construction cost. No global cache is proposed.
- G5 remains DRAFT / NOT ACCEPTED pending independent review and index-ownership/performance disposition.
- G4 remains DRAFT / NOT ACCEPTED pending Polygon eligibility decision and independent review.
- Combined package remains in serial design phase; joint G4/G5 review follows. Both implementation gates remain NOT AUTHORIZED.
- No production source, tests, UI, Domain or persistence files changed.


## 12. G5 independent design review update — 2026-12-16

- G5 review record: `PRA-03-G5-DESIGN-INDEPENDENT-REVIEW-v0.1.md` (conditional pass; no implementation authorization).
- G5 contract V0.2: `PRA-03-G5-RENDERER-CULLING-CONTRACT-v0.2.md` incorporates explicit reference-equality membership and adversarial numeric pixel fixtures.
- Remaining acceptance blocker: G5-REV-03, snapshot-index owner/build timing/construction cost/retained memory. Trace the actual assembly/publication path and measure representative scenes before selecting the owner.
- The joint G4/G5 boundary review remains pending. G4 Polygon eligibility remains a product-owner decision.
- G4/G5 implementation remains separately gated and **NOT AUTHORIZED**.

---
*End of combined design package review update.*


## 13. G5 snapshot-index ownership resolution — 2026-12-16

- Source-path addendum: `PRA-03-G5-SNAPSHOT-INDEX-OWNERSHIP-ADDENDUM-v0.1.md`.
- The production SCID/2 preparation path suspends before the coordinator's `ConfigureAwait(false)` continuation assembles and constructs the snapshot. The current synchronous blank path has no formal MapGeometry items.
- Selected design: one eager immutable G2 index owned by each `SceneSnapshot`, created exactly once before publication and retrieved from the captured snapshot. No render-callback build, per-frame rebuild, cache or persistence.
- Contract V0.3 records the selected owner and retains empirical construction/memory/publication measurements as mandatory implementation acceptance evidence.
- Review resolution: `PRA-03-G5-DESIGN-REVIEW-RESOLUTION-v0.1.md`; G5-REV-01/02/03 are dispositioned at design level.
- G5 is ready for the joint G4/G5 boundary review. G4 Polygon eligibility remains a product-owner decision; joint review is pending.
- G4/G5 implementation remains separately gated and **NOT AUTHORIZED**.

---
*End of combined design package ownership resolution.*


## 14. G4 independent design review — 2026-12-16

- G4 review: `PRA-03-G4-DESIGN-INDEPENDENT-REVIEW-v0.1.md`; resolution: `PRA-03-G4-DESIGN-REVIEW-RESOLUTION-v0.1.md`.
- G4 contract V0.3: `PRA-03-G4-SNAP-POLICY-PROPOSAL-CONTRACT-v0.3.md` incorporates the pointer-centered broad-phase region, deterministic binary64 ranking, adversarial oracle cases and canonical proposal identity encoding.
- No unresolved G4 design P0/P1/P2 findings remain.
- Polygon vertices/boundaries remain an explicit product-owner decision. The combined package cannot complete joint boundary review until this decision is recorded.
- G5 contract V0.3 and its design review resolution are ready for joint review.
- G4/G5 implementation remains separately gated and **NOT AUTHORIZED**.

---
*End of combined design package G4 review update.*


## 15. G4/G5 joint design acceptance — 2026-12-16

- Product owner selected **A**: G4 V1 supports Point and Line only; Polygon vertices and boundaries are excluded. Polygon remains fully rendered and culled by G5.
- G4 accepted contract: `PRA-03-G4-SNAP-POLICY-PROPOSAL-CONTRACT-v0.4.md`; resolution: `PRA-03-G4-DESIGN-REVIEW-RESOLUTION-v0.2.md`.
- G4 V0.4 explicitly corrects the incomplete V0.3 body: pointer-centered broad phase, captured-zoom tolerance conversion excluding RenderScaling, conservative outward rounding and fallback, binary64 ranking/tie semantics and independent oracle requirements.
- G5 accepted contract: `PRA-03-G5-RENDERER-CULLING-CONTRACT-v0.3.md`; resolution: `PRA-03-G5-DESIGN-REVIEW-RESOLUTION-v0.2.md`.
- Joint review: `PRA-03-G4-G5-JOINT-BOUNDARY-REVIEW-v0.1.md` — **PASS**. The capabilities share immutable snapshot identity and the snapshot-owned G2 index only; no runtime coupling, shared tolerance/ranking/result type, or cross-consumption exists.
- Combined design package: **COMPLETE / ACCEPTED**.
- G4 implementation and G5 implementation remain separately gated and **NOT AUTHORIZED**. G4 implementation/review precedes G5 implementation.
- No production source or tests changed or ran in this design-only acceptance sequence.

---
*End of combined design package joint acceptance update.*
