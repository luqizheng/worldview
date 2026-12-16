# PRA-03 G4 Snap Policy and Proposal Contract V0.3

- Date: 2026-12-16
- Status: **DESIGN DRAFT — SOURCE-VERIFIED; REVIEW AMENDMENTS APPLIED; POLYGON PRODUCT DECISION OPEN**
- Work package: `WP-PRA03-G4-G5-DESIGN`
- Planning authority: repository-root `plan.md` §10.88; combined G4/G5 design work package V0.1
- Architectural references: `PRODUCTION_RENDERER_ARCHITECTURE_v0.2.md` §§3.3, 4.4, 5.2–5.5; `PRA-03-G3-HIT-TESTING-DESIGN-v0.3.md` §§5, 6, 8; post-G3 G4 preflight V0.1.
- Independent review: `PRA-03-G4-DESIGN-INDEPENDENT-REVIEW-v0.1.md` (conditional pass; required corrections G4-REV-01/02 incorporated; G4-REV-03 recorded as P3).\n- This is a design proposal only. It does not authorize implementation, UI wiring, Domain mutation or persistence.

## 1. Purpose and ownership

G4 defines deterministic geometric snap evaluation and an ephemeral proposal result for an interaction point captured against one immutable viewport frame.

G4 is owned by Spatial Presentation / Map Engine. It does not own:
- formal geometry, topology, object identity or command validation (Core Domain);
- pointer gesture routing, active tool policy, preview lifecycle or commit orchestration (interaction layer);
- rendering or renderer culling (G5).

A snap proposal is advisory. Any later formal command must be independently validated by the authoritative Domain Service against current state.

## 2. Normative boundaries

1. Input is a typed viewport-logical pointer position plus one captured immutable frame and an explicit snap policy.
2. The frame binds one exact scene snapshot/content identity, viewport generation, camera transform, viewport dimensions and RenderScaling.
3. All candidate acquisition, coordinate conversion, geometric evaluation and result identity use that same captured frame. No mixed-frame computation.
4. Tolerance is expressed in viewport logical pixels (DIP), never multiplied by RenderScaling. DPI conversion occurs only at the logical/device rendering boundary.
5. G3 hit testing is not a snap evaluator. Its 6-DIP default, footprint distance, candidate ranking and painted-footprint semantics are not inherited.
6. G2 spatial index is broad phase only. Exact candidate geometry is evaluated by the G4 narrow phase.
7. G4 is read-only and deterministic. It does not mutate geometry, create topology, persist previews or issue formal commands.
8. Invalid, stale or numerically indeterminate evaluation must not fabricate a coordinate or silently degrade to a successful NoCandidate result.

## 3. V1 candidate scope

### 3.1 Included baseline

- **Point target:** snap to the canonical coordinate of an eligible point geometry target.
- **Line nearest point:** snap to the nearest point on each eligible supported Line segment, including clamped endpoint projections.

For a segment A→B and pointer P, use the closed-segment projection:
- If A=B, the segment's nearest point is A.
- Otherwise compute t = dot(P−A, B−A) / dot(B−A, B−A), clamp t to [0,1], and target Q = A + t(B−A).
- The proposal records t so the consumer can identify the evaluated location on the source segment. Arithmetic must be overflow/underflow safe; non-finite or unprovable cases become Indeterminate, not a fabricated result.

### 3.2 Excluded pending product decision

Polygon vertex and Polygon boundary snapping are not included in the frozen baseline. They must not be implemented by treating polygon ring vertices as Point entities or by treating polygon edges as Line entities without a declared interaction policy. Their inclusion/exclusion is a product-visible semantic decision.

### 3.3 Explicitly out of scope for this gate

Grid, intersections, construction guides, Bézier curve snapping, raster snapping, topology-aware intersection creation and inferred geometric constraints. The production architecture lists broader future candidate families; this PRA-03 G4 V1 work package is intentionally narrower and does not silently activate them.

## 4. Query and result contract

The design uses a **single winning proposal** per query. This keeps the geometry evaluator deterministic and prevents an unapproved UI candidate chooser from leaking into the engine contract. If a future interaction design needs cycling or alternative candidates, that is a separate consumer policy and may request a bounded ranked-set extension without changing the meaning of one proposal.

Conceptual request fields:
- captured frame (immutable; exact snapshot reference and content identity);
- pointer position in viewport logical pixels;
- positive finite snap tolerance in logical pixels;
- enabled snap-kind set and explicit policy version.

Conceptual result statuses:
- `Proposed`: exactly one valid proposal is returned.
- `NoCandidate`: evaluation completed successfully and no eligible target lies within tolerance.
- `Indeterminate`: at least one relevant candidate/query condition prevents proving the correct winner.
- `InvalidRequest`: caller supplied an invalid tolerance or coordinate. API may throw for programmer-contract violations only if consistently documented; malformed frame/query state is represented explicitly.

A proposal contains:
- stable proposal identity derived from policy version + source snapshot/content identity + viewport generation + source target identity + snap kind + canonical target coordinate/segment parameter;
- snap kind;
- source item/object/component identity and element/segment index;
- proposed map coordinate;
- segment parameter t for Line proposals (null for Point);
- pointer-to-target distance in logical pixels;
- configured tolerance in logical pixels;
- exact source snapshot reference/content identity and viewport generation;
- policy version and evaluation diagnostics sufficient to reject stale use.

The proposal identity is an interaction-scoped deterministic identity, not a Domain identity and not a persistent identifier.

## 5. Candidate eligibility and ranking

Eligibility must be explicit and derived from the captured immutable scene snapshot. Only supported, valid geometry targets represented by that snapshot may participate. Hidden/inactive-layer eligibility is not inferred here; it must follow the existing accepted interaction/layer visibility policy once that source contract is verified.

Candidate ranking proposal:
1. Smaller pointer-to-target distance in logical pixels wins.
2. At equal distance, Point target wins over Line nearest point.
3. Remaining ties use stable source identity in ordinal order, then stable element/segment index.
4. Candidate enumeration order, index traversal order, hash iteration order and object allocation order must never affect the result.

Distance comparison and tie equality must be specified using the exact numerical contract chosen by implementation design; do not use an arbitrary epsilon to collapse distinct distances. If the arithmetic cannot prove ordering, return Indeterminate.

The query returns NoCandidate only if all eligible candidates were evaluated successfully and none was within tolerance. A relevant candidate evaluation failure must not be hidden by another candidate's success unless the design proves that candidate cannot outrank the current winner (the implementation contract must state and test the proof rule).

## 6. Tolerance policy

The API accepts tolerance explicitly; callers cannot rely on an implicit inherited G3 default.

**Recommendation for the initial product default: 8 logical pixels (DIP).** This is a proposed usability default, not an accepted product decision and not a hard-coded engine constant. Keep it in an interaction policy/configuration layer, versioned with the policy. Tests must cover just-inside, exactly-on and just-outside boundaries. The geometry engine must accept an explicit positive finite tolerance so a later user preference does not change geometric semantics.

RenderScaling does not multiply the tolerance. Zoom affects map-space search bounds and coordinate conversion, but final inclusion is measured in logical pixels using the captured transform.

## 7. Staleness and consumption

A proposal is consumable only while all captured identity fields still match the active interaction context:
- exact snapshot reference;
- snapshot content identity;
- viewport generation;
- snap policy version;
- active interaction/tool identity (consumer-side lifecycle token).

Any mismatch invalidates the proposal. The consumer must re-query against a fresh captured frame before presenting or applying a later operation. A successful query is an event-time latest-frame approximation; it is not proof that the frame has already been compositor-presented.

Before a future formal apply, the application/domain boundary must revalidate the command against current authoritative state. A proposal never grants commit authority.

Cancellation, tool/context change, pointer capture loss, source snapshot change, viewport resize/transform change and policy change clear the transient proposal. No history is retained by G4.

## 8. Numerical and failure contract

- Reject NaN, ±Infinity, non-positive tolerance and non-finite pointer coordinates as InvalidRequest.
- Preserve exact endpoint behavior for t=0 and t=1; clamp only the mathematical projection parameter, not arbitrary coordinates.
- Handle zero-length Line segments as Point-like targets only if the product's snap-kind policy explicitly allows them; recommendation: treat them as Line-segment candidates with t=0 and normal Line priority, avoiding a hidden kind conversion.
- Use scale-safe arithmetic for dot products, squared lengths, projection and distance comparisons. Do not square unbounded values naïvely.
- Map→viewport logical conversion and inverse conversion use the same captured transform.
- Query-bound overflow, non-representable conversion, missing/mismatched index, stale snapshot, or unprovable candidate ordering must return Indeterminate or trigger a proven conservative fallback; never return a false NoCandidate.
- No arbitrary epsilon may be introduced for tie handling or tolerance expansion without a derivation and boundary tests.

## 9. Independent analytic oracle and test matrix

The oracle must live in tests and must not call production G4 evaluators, broad-phase query code or shared production numerical helpers. It should use an independently structured exact-rational or higher-precision formulation.

Required cases:
- Point exact match and tolerance inside/on/outside.
- Line interior projection, both endpoint clamps, outside-segment projection, zero-length segment.
- Multiple Points/Lines; exact-distance tie; Point-vs-Line tie; stable identity tie.
- Candidate enumeration permutation and repeated-run determinism.
- Zoom and RenderScaling variation with equal logical-pixel tolerance.
- Large/small finite magnitudes, subnormal/underflow, overflow and non-finite inputs; adversarial near-equal Point/Line distances; binary64 equal-distance ties; signed-zero normalization; and cases where higher-precision oracle ordering differs from binary64 ordering (must be Indeterminate).
- Empty scene, no eligible target, all candidates outside tolerance.
- Snapshot reference/content identity mismatch; viewport generation mismatch; policy-version mismatch; interaction cancellation.
- Broad-phase completeness: every analytic in-tolerance candidate must be included by broad phase, with independent brute-force enumeration as oracle.
- Failure propagation: one candidate Indeterminate cannot silently become NoCandidate or a wrong winner.

## 10. Product decision required before freezing V1 scope

**Polygon snapping eligibility** remains open. Recommendation: exclude Polygon vertices and boundaries from G4 V1, keeping the initial tool predictable and bounded to explicit Point and Line target families. This is the safest narrow contract and avoids silently turning polygon topology/rings into snap targets.

The product owner must explicitly choose one:
- A. Exclude Polygon vertices and boundaries from G4 V1 (recommended).
- B. Include Polygon vertices only.
- C. Include Polygon boundaries only.
- D. Include both Polygon vertices and boundaries.

If B/C/D is selected, the design must add Polygon ring/element identity, hole/island behavior, boundary projection semantics, degenerate-ring behavior, deterministic priority against Point/Line, and independent oracle fixtures before acceptance.

## 11. Source validation and acceptance gate

The live implementation source was located and audited in the same repository under `WorldView/src/`; the earlier V0.1 statement that the implementation source was unavailable was incorrect. The read-only source audit is recorded in [PRA-03 G4 Source Validation Addendum V0.1](PRA-03-G4-SOURCE-VALIDATION-ADDENDUM-v0.1.md) and is bound to master commit `e3f6c7bcaf3481e1812dc93756f77f955a040f5f`.

Verified source seams:
- G2: `WorldView/src/WorldView.Presentation/Scene/SnapshotSpatialIndex.cs` — exact snapshot-reference binding, `ContentIdentity` check, MapGeometry formal-content eligibility, non-empty `RenderBounds`, ItemId ordinal ordering, inclusive AABB query and current-snapshot fail-open candidate extraction.
- Geometry: `WorldView/src/WorldView.Presentation/Scene/SceneItems.cs` and `SceneContentModel.cs` — one canonical Point position; Line items contain immutable Polyline parts; each Line segment is identified by part index + segment index; item identity derives from kind + MapId + ObjectIdentityId + GeometryComponentId.
- Frame: `WorldView/src/WorldView.Desktop/Rendering/MapViewportBinding.cs`, `ViewportFrameInput.cs`, `ViewportTransform.cs` and `WorldView/src/WorldView.Presentation/Publication/ViewportGenerationTracker.cs` — one immutable capture of snapshot reference, logical dimensions, RenderScaling, camera and viewport generation; transform coordinates are logical pixels and DPI is excluded.
- Eligibility: `SceneLayer` currently has no visible/hidden flag. G4 V1 eligibility is therefore formal content in `SceneLayerIds.MapGeometry`, filtered to supported Point/Line target families. Do not invent a runtime layer-visibility system.
- Interaction: ME-06 V0.3 defines future active-tool/session identity and cancellation/freshness rules, but the current `MapViewportControl` only implements right-button pan. G4 remains an engine-level proposal query; the eventual interaction consumer owns the session token and cancellation lifecycle.

G3 `ViewportHitTest` remains a separate internal hit-test API. Its 6-DIP default, painted-footprint semantics and ranking are not inherited by G4. G4 uses its own explicit logical-pixel tolerance and geometric distance/ranking contract.

Acceptance still requires an explicit Polygon snapping decision and independent design review with no unresolved P0/P1/P2 findings, followed by the joint G4/G5 boundary review and synchronization into the combined package and Taskbook. No implementation is authorized by this document.

---
*End of PRA-03 G4 Snap Policy and Proposal Contract V0.3.*


---
*V0.2 supersedes V0.1 as the current source-verified design draft. V0.1 is retained unchanged as the earlier source-validation-blocked draft.*
\n\n---\n*V0.3 supersedes V0.2 as the current source-verified design draft. V0.1 and V0.2 are retained unchanged as prior design records.*\n