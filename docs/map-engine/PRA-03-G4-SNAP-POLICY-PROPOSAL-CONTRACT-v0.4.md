# PRA-03 G4 Snap Policy and Proposal Contract V0.4

- Date: 2026-12-16
- Status: **DESIGN DRAFT — SOURCE-VERIFIED; POINT/LINE ONLY; POLYGON EXCLUDED; JOINT REVIEW PENDING**
- Work package: `WP-PRA03-G4-G5-DESIGN`
- Planning authority: repository-root `plan.md` §10.94; combined G4/G5 design work package V0.1
- Architectural references: `PRODUCTION_RENDERER_ARCHITECTURE_v0.2.md` §§3.3, 4.4, 5.2–5.5; `PRA-03-G3-HIT-TESTING-DESIGN-v0.3.md` §§5, 6, 8; post-G3 G4 preflight V0.1.
- Independent review: `PRA-03-G4-DESIGN-INDEPENDENT-REVIEW-v0.1.md` (V0.3 was found not to fully contain the required amendments; V0.4 now incorporates them explicitly).
- Product decision: Polygon vertices and boundaries are excluded from G4 V1 by explicit owner decision on 2026-12-16.
- This is a design proposal only. It does not authorize implementation, UI wiring, Domain mutation or persistence.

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

### 3.2 Excluded by V1 product decision

Polygon vertices and Polygon boundaries are explicitly excluded from G4 V1. Polygon ring vertices are not Point targets, and Polygon edges are not Line targets. This is a frozen product scope decision, not an unresolved eligibility question.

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

**V1 eligibility is frozen to formal Point and Line geometry only:**

- Point: canonical Point position.
- Line: nearest point on each existing Line segment, identified by source item + Polyline part index + segment-start vertex index.
- Polygon: both vertices and boundaries are excluded. Polygon ring vertices must not be reclassified as Point targets; Polygon edges must not be reclassified as Line targets.
- Other geometry families remain excluded.

Eligibility is derived from the exact captured immutable snapshot and the current G4 V1 policy. The current source has no layer visibility flag; therefore the V1 eligible set is formal content in `SceneLayerIds.MapGeometry`, filtered to Point and Line. No new visibility model is introduced.

**Ranking uses the following deterministic V1 contract:**

1. Evaluate the target coordinate in map space, then transform it through the exact captured frame into viewport logical pixels.
2. Compute the pointer-to-target Euclidean distance in logical pixels using scale-safe arithmetic. The finite, non-negative IEEE-754 binary64 result is the V1 ranking value.
3. Smaller binary64 distance wins. Compare using ordinary numeric order. Values equal under binary64 numeric equality (including signed zero after canonicalization) are ties. No epsilon, tolerance bucket or approximate tie grouping is allowed.
4. At equal computed distance, Point wins over Line.
5. Remaining ties use stable source identity in ordinal order, then stable element/segment index. Candidate enumeration, index order, hash iteration and allocation order must never affect the result.
6. If any relevant candidate cannot be evaluated as a finite value, return Indeterminate. NoCandidate is valid only after every eligible candidate has been evaluated successfully and none is within tolerance. The binary64 distance value and numeric ordering are the normative V1 computational semantics; the independent higher-precision oracle must characterize their error and test all required adversarial cases. If the oracle exposes an unacceptable winner reversal or tolerance-boundary misclassification, the numerical contract must be amended before implementation acceptance.

The test oracle must use an independently structured exact-rational or higher-precision calculation. Binary64 ranking is deterministic and normative for V1, but is not claimed to be exact-real ordering for every representable input; the oracle must quantify and challenge that approximation.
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
- Treat zero-length Line segments as Line-segment candidates with t=0 and normal Line priority; do not silently convert them to Point targets.
- Use scale-safe arithmetic for dot products, squared lengths, projection and distance comparisons. Do not square unbounded values naïvely.
- Map→viewport logical conversion and inverse conversion use the same captured transform.
- **Pointer-centered broad phase is mandatory; viewport-visible bounds alone are insufficient.**
  1. Transform the logical pointer through the exact captured frame to its map-space coordinate.
  2. Compute `toleranceMap = toleranceLogicalPixels / frame.Zoom`; RenderScaling is excluded.
  3. Construct an outward-rounded map-space AABB centered on that pointer with half-extent `toleranceMap` on both axes. This rectangle conservatively encloses the tolerance circle.
  4. Query the G2 index using inclusive overlap against candidate `RenderBounds`. The index is broad phase only; narrow phase evaluates canonical Point coordinates and actual Line segments.
  5. If pointer conversion, tolerance conversion or any AABB edge cannot be represented conservatively, enumerate all eligible Point/Line targets from the exact current snapshot. If safe evaluation still cannot establish a result, return Indeterminate. Never return NoCandidate from a truncated candidate set.
- Query-bound overflow, non-representable conversion, missing/mismatched index, stale snapshot or unprovable candidate ordering must return Indeterminate or trigger the proven all-eligible-candidate fallback; never return a false NoCandidate.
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
- Pointer-centered broad-phase candidates just outside left/right/top/bottom viewport edges but within logical tolerance; pointer near all four corners; zoom/RenderScaling combinations; tolerance-map underflow/overflow and outward-rounding boundaries.
- Empty scene, no eligible target, all candidates outside tolerance.
- Snapshot reference/content identity mismatch; viewport generation mismatch; policy-version mismatch; interaction cancellation.
- Broad-phase completeness: every analytic in-tolerance Point/Line candidate must be included by the pointer-centered G2 query, including targets just outside each viewport edge; use independent brute-force enumeration as oracle. Verify outward rounding, inclusive RenderBounds overlap, and all-candidate fallback for unrepresentable query bounds.
- Failure propagation: one candidate Indeterminate cannot silently become NoCandidate or a wrong winner.

## 10. Frozen product scope — Polygon excluded

The product owner explicitly selected **A: exclude Polygon vertices and Polygon boundaries from G4 V1** on 2026-12-16.

This is a binding V1 scope decision:
- Polygon rings, vertices, holes, islands and boundaries do not produce G4 snap candidates.
- Polygon geometry remains fully supported by the renderer and G5 culling; this decision affects only G4 snap eligibility.
- Polygon must not be decomposed into synthetic Point or Line snap candidates.
- Adding Polygon snapping later requires a separately reviewed contract revision with explicit ring/element identity, hole/island behavior, boundary projection semantics, degenerate-ring behavior, deterministic priority against Point/Line and independent oracle fixtures.

V1 snap target families are therefore exactly Point and Line.
## 11. Source validation and acceptance gate

The live implementation source was located and audited in the same repository under `WorldView/src/`; the earlier V0.1 statement that the implementation source was unavailable was incorrect. The read-only source audit is recorded in [PRA-03 G4 Source Validation Addendum V0.1](PRA-03-G4-SOURCE-VALIDATION-ADDENDUM-v0.1.md) and is bound to master commit `e3f6c7bcaf3481e1812dc93756f77f955a040f5f`.

Verified source seams:
- G2: `WorldView/src/WorldView.Presentation/Scene/SnapshotSpatialIndex.cs` — exact snapshot-reference binding, `ContentIdentity` check, MapGeometry formal-content eligibility, non-empty `RenderBounds`, ItemId ordinal ordering, inclusive AABB query and current-snapshot fail-open candidate extraction.
- Geometry: `WorldView/src/WorldView.Presentation/Scene/SceneItems.cs` and `SceneContentModel.cs` — one canonical Point position; Line items contain immutable Polyline parts; each Line segment is identified by part index + segment index; item identity derives from kind + MapId + ObjectIdentityId + GeometryComponentId.
- Frame: `WorldView/src/WorldView.Desktop/Rendering/MapViewportBinding.cs`, `ViewportFrameInput.cs`, `ViewportTransform.cs` and `WorldView/src/WorldView.Presentation/Publication/ViewportGenerationTracker.cs` — one immutable capture of snapshot reference, logical dimensions, RenderScaling, camera and viewport generation; transform coordinates are logical pixels and DPI is excluded.
- Eligibility: `SceneLayer` currently has no visible/hidden flag. G4 V1 eligibility is therefore formal content in `SceneLayerIds.MapGeometry`, filtered to supported Point/Line target families. Do not invent a runtime layer-visibility system.
- Interaction: ME-06 V0.3 defines future active-tool/session identity and cancellation/freshness rules, but the current `MapViewportControl` only implements right-button pan. G4 remains an engine-level proposal query; the eventual interaction consumer owns the session token and cancellation lifecycle.

G3 `ViewportHitTest` remains a separate internal hit-test API. Its 6-DIP default, painted-footprint semantics and ranking are not inherited by G4. G4 uses its own explicit logical-pixel tolerance and geometric distance/ranking contract.

Acceptance requires the joint G4/G5 boundary review to confirm no runtime coupling and no unresolved P0/P1/P2 findings, followed by synchronization into the combined package, review resolution, root plan and Taskbook. The Polygon scope decision is already frozen as Point/Line only. No implementation is authorized by this document.

---
*End of PRA-03 G4 Snap Policy and Proposal Contract V0.4.*


---
*V0.4 supersedes V0.3 as the current design draft. V0.1–V0.3 are retained unchanged as prior records.*
