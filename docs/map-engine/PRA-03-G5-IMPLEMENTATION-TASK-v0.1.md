# PRA-03 G5 Production Renderer Culling — Implementation Task V0.1

- Date: 2026-12-17
- Status: **TASK DEFINED / DOCUMENTATION PREPARATION AUTHORIZED; G5 IMPLEMENTATION NOT AUTHORIZED**
- Work package: `WP-PRA03-G5-IMPLEMENTATION`
- Design authority: `docs/map-engine/PRA-03-G5-RENDERER-CULLING-CONTRACT-v0.3.md`
- Design resolution: `docs/map-engine/PRA-03-G5-DESIGN-REVIEW-RESOLUTION-v0.2.md`
- Ownership evidence: `docs/map-engine/PRA-03-G5-SNAPSHOT-INDEX-OWNERSHIP-ADDENDUM-v0.1.md`
- Current accepted predecessor: G4 V1 integrated on `impl/pra-03-g4-snap-policy-v0.1` at `ef377a92a44c99e8866240ec03da0a4a1168b830` (PR #129 merge commit `3295372455d6815ecea71e524c640c10fc5c2a82` is recorded in the branch ledger).
- This task is a bounded execution specification. It does not authorize production implementation, test changes, UI wiring, Domain/persistence changes, or merge.

## 1. Objective

Integrate the existing G2 snapshot spatial index into the formal production renderer so that only conservatively visible formal MapGeometry items are submitted to the existing draw passes.

The sole permitted runtime effect is reducing the items visited by the existing renderer. G5 must preserve the exact raster output of the uncullled renderer for the same captured frame and snapshot.

## 2. Frozen scope and non-goals

### In scope

- One eagerly constructed immutable `SnapshotSpatialIndex` owned by each `SceneSnapshot`.
- Safe viewport query using the existing `ViewportQueryRegion.SelectVisibleCandidates(index, frame)`.
- Exact snapshot-reference and content-identity checks.
- Candidate membership filtering of the existing ordered item stream.
- Fail-open to the original uncullled stream whenever culling cannot be proven safe.
- A test-only explicit uncullled baseline and indexed-vs-uncullled CPU pixel-equivalence oracle.
- Fixed representative build-cost, memory/allocation, snapshot-publication-latency and render-time measurements.

### Explicitly out of scope

- G4 snap behavior, snap proposals, hit testing, tolerances or shared G4/G5 policies.
- Polygon geometry/style/rendering changes; Polygon items remain part of the existing renderer and may be culled only by conservative item RenderBounds.
- UI gestures, viewport interaction, ViewModel or user-facing culling settings.
- Domain, Application, persistence, schema, serialization or authoritative map-extent changes.
- Global/per-viewport caches, lazy first-render builds, per-frame index rebuilds, third-party spatial-index dependencies, generalized concurrency, I/O or blocking work in the render callback.
- Changes to demo-scene behavior.
- Any renderer geometry, style, clipping, fill rule, paint order, stroke, antialiasing, transform or device-pixel semantics.

## 3. Baseline and mandatory P0 revalidation

The implementation branch must be created from the current G4-integrated target branch, not from the historical G5 design-audit commit.

At task preparation time, the recorded target branch was:
- Branch: `impl/pra-03-g4-snap-policy-v0.1`
- HEAD: `ef377a92a44c99e8866240ec03da0a4a1168b830`

Before changing code, P0 must:
1. Fetch the current target branch tip and verify whether it still equals the recorded HEAD. If it advanced, use the newer tip and record the delta.
2. Re-read the exact current versions of the G5 contract, design resolution, ownership addendum, `SceneSnapshot.cs`, `SnapshotSpatialIndex.cs`, `ViewportQueryRegion.cs`, `MapSceneRenderer.cs`, `MapDrawOperation.cs`, `MapViewportControl.cs`, `SceneContentModel.cs`, `SceneItems.cs`, and the existing CPU renderer pixel tests.
3. Record the exact source/test baseline commit and confirm that the G4 integration introduced no G5 contract dependency.
4. Verify current solution/test commands and available Windows CI workflow; do not infer them from historical reports.
5. Confirm that the proposed task still fits the accepted V0.3 contract. Any required contract change returns to design review; implementation must not silently reinterpret it.

No production/test edits occur in P0.

## 4. Required implementation phases (serial)

### P1 — Snapshot-owned eager index

- Add a read-only `SceneSnapshot.SpatialIndex` property.
- Construct exactly one index in the `SceneSnapshot` constructor after the immutable layer collection and `ContentIdentity` have been validated/assigned.
- The index must retain the exact owning snapshot reference and must never be shared across snapshot instances or viewports.
- Construction must finish before the snapshot can be published to a renderer.
- Preserve all existing snapshot identity, diagnostics, immutability and content-bound behavior.
- No lazy construction, global cache, viewport cache or render-time construction.

### P2 — Renderer candidate filtering

- Preserve existing frame guards, transform creation, background behavior and demo-scene bypass.
- For a formal snapshot, obtain the index from the exact `frame.Snapshot`.
- Call the existing viewport query helper using that same captured frame.
- Use exact `SceneContentItem` reference identity for candidate membership.
- Re-enumerate the original ordered MapGeometry stream and filter it independently inside each existing Polygon, Line and Point pass.
- Preserve ascending stable layer order and each layer's original immutable item order.
- Never enumerate or draw in index-query order, ItemId order, hash-set order or any new sort order.
- Missing/mismatched index, unsafe/unrepresentable query region, invalid RenderScaling, query/index inconsistency or membership-preparation failure must select the original full eligible stream.
- An empty result is valid only when it is a successful query result; failure must never be represented as “nothing visible”.
- Do not suppress genuine drawing exceptions or change existing whole-frame clear/failure behavior.

### P3 — Exact pixel-equivalence oracle

- Provide an internal/test-only way to invoke the uncullled baseline without a public runtime feature flag.
- Render the same `ViewportFrameInput` and exact `SceneSnapshot` through uncullled and indexed strategies.
- Use the same Skia version, CPU `SKSurface`, `SKImageInfo` (`Bgra8888`, `Premul`) and initial canvas state.
- Compare every pixel and every channel exactly. No color tolerance.
- If a backend makes exact comparison impossible, demonstrate that independently before proposing any oracle change; a failing G5 comparison is not grounds to weaken the oracle.

### P4 — Cost and performance evidence

After all pixel-equivalence gates pass:
- Measure index construction duration, retained allocation/memory and snapshot publication latency.
- Prove exactly one index build per snapshot and zero index-build work in the render callback.
- Measure uncullled and indexed render time after warm-up over repeated fixed runs.
- Record total eligible item count, returned candidate count, draw-family submissions and scene shape.
- Include empty, sparse, dense/clustered, viewport-spanning and large scenes.
- Treat G2 query as a linear AABB scan; do not claim sublinear query complexity.
- Do not add a benchmark framework unless measured evidence shows it is needed to make the ship/no-ship decision.
- If eager index cost is unacceptable, stop and return to the ownership decision; do not add an unreviewed cache or lazy build.

### P5 — Independent review and integration readiness

- Run the exact required local Debug/Release suites and record command, environment, exact HEAD, totals and exit codes.
- Obtain independent review against the complete contract and this task; resolve all P0/P1/P2 findings before acceptance.
- Verify the exact PR head's required CI separately from local test evidence.
- Update the implementation report, this task's execution record, Taskbook and root `plan.md`.
- Prepare a PR; do not merge without explicit product-owner authorization.
- G5 acceptance is not implied by implementation completion, local tests, review PASS, or PR CI alone.

## 5. Mandatory pixel fixture matrix

The indexed and uncullled full surfaces must be exactly equal for:
- Empty snapshot; zero/invalid viewport dimensions.
- Sparse, dense/clustered, viewport-spanning and fixed-seed randomized scenes.
- Point marker radius and stroke touching/crossing all four viewport edges.
- Thick Lines crossing the viewport with endpoints outside; round caps/joins near edges.
- Partially visible Polygons, bounds-overlap/geometry-outside cases, holes/islands and boundary-touching geometry.
- Mixed overlapping Polygon/Line/Point items exposing paint-order changes.
- Multiple layers with equal and differing `Order`, and deliberately non-ItemId insertion order.
- Invalid RenderScaling, extreme camera/zoom and unrepresentable inverse viewport bounds (must fail open).
- Null/mismatched index; exact-reference mismatch; same `ContentIdentity` on a different snapshot instance.
- Demo-scene bypass.
- Large finite positive/negative world coordinates and camera centers with small viewport extents.
- Camera/world subtraction near binary64 representational precision limits, including adjacent-ULP viewport corners.
- One-device-pixel guard smaller than one map-coordinate ULP.
- Very small/large finite zoom and RenderScaling combinations, including product underflow/overflow.
- Geometry just outside, exactly on and just inside every viewport edge under the numeric conditions above.

The pixel oracle is the correctness gate; bounds reasoning and candidate-count reduction are not substitutes.

## 6. Index lifecycle and failure invariants

- One index per snapshot; index lifetime is bounded by snapshot reachability.
- A frame uses only the index owned by its exact snapshot reference.
- A new snapshot gets a new index even if `ContentIdentity` matches.
- No second frame capture or mutable-state read.
- No I/O, persistence, Domain call, blocking work or index build in the draw callback.
- Any uncertainty in query derivation or candidate trust falls back to the full uncullled stream.
- No demo-scene culling.
- No G4 snap proposal, hit-test result or G4 tolerance enters G5.

## 7. Acceptance criteria

G5 may be proposed for acceptance only when all are true:

1. P0 source revalidation is complete and recorded against the actual implementation base.
2. Exactly one snapshot-owned eager index is built before publication; zero build work occurs in render callbacks.
3. Candidate filtering preserves the exact original type-major, layer and item ordering.
4. All failure and identity cases fail open to the full eligible stream.
5. The entire mandatory pixel fixture matrix passes exact full-surface equality.
6. Build duration, retained memory/allocation, snapshot publication latency and indexed/uncullled render measurements are recorded on representative fixed scenes.
7. No P0/P1/P2 independent-review findings remain open.
8. Exact-head local Debug/Release evidence and GitHub CI evidence are separately recorded.
9. Implementation report, Taskbook and root plan agree on the final state.
10. Product owner explicitly authorizes integration/merge.

If pixel equality fails, G5 is not accepted regardless of performance. If cost evidence is unacceptable, stop and revisit the accepted ownership design before shipping.

## 8. Authorization boundary

This task document was prepared under the product owner's explicit **documentation-preparation-only** authorization on 2026-12-17.

That authorization permits:
- Writing and committing this task specification and its planning-ledger references.
- Read-only inspection needed to define the task.

It does **not** permit:
- Creating a G5 implementation branch.
- Editing production source or tests.
- Running implementation phases P1–P5.
- Creating an implementation PR.
- UI, Domain, persistence, schema or dependency changes.
- Merging or declaring G5 implemented/accepted.

**G5 implementation remains NOT AUTHORIZED.** A separate explicit product-owner authorization is required before P0/P1 implementation execution begins. The P0 audit itself is part of the implementation work package and must not be started under this documentation-only authorization.

---

*End of PRA-03 G5 Production Renderer Culling Implementation Task V0.1.*
