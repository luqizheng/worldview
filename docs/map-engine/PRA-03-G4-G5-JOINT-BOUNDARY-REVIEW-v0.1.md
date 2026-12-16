# PRA-03 G4/G5 Joint Boundary Review V0.1

- Date: 2026-12-16
- Review scope: cross-contract boundaries, shared source identity, G2 index reuse, runtime dependency direction and product scope.
- G4 target: `PRA-03-G4-SNAP-POLICY-PROPOSAL-CONTRACT-v0.4.md`
- G5 target: `PRA-03-G5-RENDERER-CULLING-CONTRACT-v0.3.md`
- Product decision: Polygon vertices and boundaries excluded from G4 V1.
- Result: **PASS — NO CROSS-CAPABILITY COUPLING; NO UNRESOLVED JOINT P0/P1/P2 FINDINGS.**
- This is a design review only; no production source or tests were changed or run.

## 1. Boundary matrix

| Concern | G4 Snap | G5 Renderer Culling | Joint disposition |
|---|---|---|---|
| Primary question | Which eligible geometric target can an interaction propose snapping to? | Which scene items must be submitted to the renderer without changing pixels? | Distinct capabilities and outputs. |
| Consumer | Future interaction/tool layer | Existing production renderer | Neither capability calls the other. |
| Snapshot | One exact captured immutable frame/snapshot | One exact captured immutable frame/snapshot | Shared identity facts only; no shared mutable state. |
| G2 index | Pointer-centered tolerance AABB; broad phase for Point/Line snap candidates | Viewport-derived visible map bounds plus AA guard; broad phase for all renderable formal items | Same snapshot-owned index can serve both independent queries; query regions and candidate filters remain separate. |
| Geometry semantics | Canonical Point coordinate and actual Line segment nearest point | Existing renderer geometry/style/raster behavior | Snap target evaluation never alters render geometry or paint. |
| Tolerance | Explicit logical-pixel snap tolerance; proposed 8 DIP default remains interaction policy, not engine constant | No snap tolerance; viewport visibility plus one-device-pixel AA guard | No shared tolerance or unit conversion policy. |
| Ranking/order | One deterministic winning proposal, Point before Line on exact computed-distance tie, then stable identity/index | Existing layer order and Polygon → Line → Point type-major draw passes | Snap ranking never controls render order; index order never controls either result or drawing. |
| Polygon | Polygon vertices and boundaries excluded from G4 V1 | Polygon remains fully included in normal rendering and culling | G4 exclusion does not remove Polygon from G5. |
| Failure | InvalidRequest / NoCandidate / Indeterminate; no false NoCandidate | Fail open to uncullled rendering on unsafe query/index conditions | Capability-specific failure semantics; no shared status type. |
| Mutation/persistence | Read-only ephemeral proposal | Read-only candidate filtering during draw | Neither mutates Domain or persists interaction state. |

## 2. Shared G2 index does not create runtime coupling

Both capabilities may read the same immutable `SnapshotSpatialIndex` owned by the exact `SceneSnapshot`:

- G4 forms a pointer-centered map-space query rectangle from the captured pointer and explicit logical tolerance divided by captured zoom. It filters eligible Point/Line geometry and performs its own narrow-phase geometric evaluation.
- G5 forms a viewport-visible map-space query region with the existing antialiasing guard. It selects render candidates and filters the original ordered item stream inside each existing renderer pass.
- Neither passes query results, proposal objects, tolerance values, ranking results or lifecycle state to the other.
- Neither may trigger an index rebuild during a query or render callback. The snapshot-owned index is constructed once before publication; build/memory/publication measurements remain a G5 implementation acceptance gate.

This is reuse of a read-only snapshot-derived data structure, not a dependency between G4 and G5.

## 3. Polygon scope disposition

The product owner selected A on 2026-12-16:

- G4 V1 excludes Polygon vertices and Polygon boundaries.
- Polygon must not be decomposed into synthetic Point or Line snap targets.
- G5 continues to render and cull Polygon items exactly as before; the G4 product decision has no effect on Polygon renderer eligibility or pixel output.
- Any future Polygon snapping requires a separately reviewed G4 contract revision.

## 4. Review findings

- No shared result/proposal type: **PASS**.
- No shared tolerance or ranking policy: **PASS**.
- No G4 proposal consumed by G5: **PASS**.
- No G5 culling output consumed by G4: **PASS**.
- Shared exact snapshot identity and immutable G2 index ownership: **PASS**, with G5 empirical cost evidence retained as an implementation acceptance gate.
- G4 Point/Line-only snap scope and G5 full geometry rendering scope: **PASS**.
- No joint P0/P1/P2 findings remain.

## 5. Overall disposition and gates

- G4 V1 design: **ACCEPTED AT DESIGN LEVEL**, subject to its independent numerical/oracle tests during implementation.
- G5 design: **ACCEPTED AT DESIGN LEVEL**, subject to exact CPU pixel equivalence and index build/memory/publication evidence during implementation.
- Combined G4/G5 design package: **COMPLETE / ACCEPTED**.
- G4 implementation: **NOT AUTHORIZED**; requires a separate explicit authorization.
- G5 implementation: **NOT AUTHORIZED**; requires a separate explicit authorization.
- Serial implementation order remains G4 implementation and review before G5 implementation.
- No production source, tests, UI, Domain, persistence, schema or dependency files changed.

---
*End of PRA-03 G4/G5 Joint Boundary Review V0.1.*
