# PRA-03 G4 Snap Policy — Design Independent Review V0.1

- Date: 2026-12-16
- Review target: `PRA-03-G4-SNAP-POLICY-PROPOSAL-CONTRACT-v0.2.md`
- Source baseline: `e3f6c7bcaf3481e1812dc93756f77f955a040f5f` as recorded by the G4 source-validation addendum; source seams rechecked against current master.
- Review type: design/source review; no implementation or tests were run.
- Result: **CONDITIONAL PASS — core ownership and proposal semantics are sound; two P2 design corrections required; Polygon product decision remains open.**
- Authority: root `plan.md` and combined G4/G5 design work package V0.1.

## 1. Summary

The G4 boundary is correctly separated from G3 hit testing, G5 renderer culling, UI gesture lifecycle and Core Domain mutation. The proposed single-winner result, Point/Line V1 target families, logical-pixel tolerance, stale-frame rejection and Indeterminate failure semantics are coherent.

The review found two P2 omissions that must be corrected before G4 design acceptance:

1. The contract does not define the broad-phase query rectangle for a pointer-centered snap tolerance. A viewport-visible-region query is not sufficient: an eligible snap target may be outside the viewport yet still lie within the pointer tolerance near a viewport edge. G4 must define a pointer-centered conservative map-space query region derived from the same captured frame and logical tolerance, or explicitly use full eligible enumeration.
2. The ranking section delegates the numerical comparison contract to “implementation design”. That leaves a design-level ambiguity in a capability whose central promise is one deterministic winner. The design must choose a deterministic comparison strategy and define how rounded/equal computed distances, overflow, underflow and unprovable ordering resolve. It must not use an arbitrary epsilon.

Polygon eligibility is a separate explicit product decision. The review does not silently choose exclusion or inclusion.

## 2. Verified source facts

- G2 `SnapshotSpatialIndex.Query` accepts a map-space `SceneBounds`, checks exact snapshot identity, and tests inclusive overlap against `RenderBounds`.
- `SceneContentItem.RenderBounds` is a conservative superset of geometry bounds, including Point marker/stroke and Line stroke margins. This is suitable for broad-phase snap candidate acquisition, but narrow-phase snap geometry must use canonical Point positions and actual Line segments, not the visual footprint.
- `ViewportFrameInput` captures one snapshot reference, logical dimensions, RenderScaling, camera and viewport generation. `ViewportTransform` uses logical pixels; RenderScaling is excluded from pointer/tolerance geometry.
- G3 `ViewportHitTest` already constructs a pointer-centered map-space query rectangle from its tolerance and uses fail-safe numeric checks. It also has additional hit-test-specific painted-footprint and displacement semantics. G4 may learn from the broad-phase completeness pattern but must not reuse G3's 6-DIP default, ranking or evaluator.
- The current scene layer model has no visible/hidden flag. G4 V1 eligibility must remain MapGeometry formal content filtered to the selected target families; no new visibility model is implied.
- `SceneContentItem` overrides equality by type, ItemId and ContentFingerprint. If G4 uses sets or deduplication for candidate membership, exact source-reference identity must be explicit rather than relying on default equality.

## 3. Findings

### G4-REV-01 — Pointer-tolerance broad-phase region is underspecified

- Severity: **P2 — required design correction**
- Evidence: contract §§2, 5 and 8 require G2 broad phase and a pointer tolerance, but do not specify the query bounds that guarantee every in-tolerance Point/Line target is retrieved.
- Risk: using the viewport-visible map AABB alone can omit a target that lies just outside the viewport but within tolerance of a pointer near the viewport edge. A false negative can produce an incorrect NoCandidate or wrong winner.
- Required correction:
  - Transform the pointer to map coordinates using the exact captured frame.
  - Convert logical tolerance to map units using the captured zoom only (`toleranceMap = toleranceLogical / zoom`; RenderScaling must not participate).
  - Query a pointer-centered conservative AABB that encloses the tolerance circle. Outward rounding must be conservative; if the rectangle cannot be represented safely, use all eligible candidates or return Indeterminate.
  - G2 RenderBounds remains the broad-phase bound; actual Point/Line geometry is evaluated in the narrow phase.
  - The contract must state whether full eligible enumeration is an allowed fallback and preserve candidate-completeness proof.
- Required oracle: for every analytic in-tolerance target, assert it is present in the broad-phase candidate set, including targets just outside all four viewport edges.

### G4-REV-02 — Winner comparison needs a selected numerical contract

- Severity: **P2 — required design correction**
- Evidence: contract §5 says the exact numerical contract will be chosen during implementation design; §8 requires scale-safe arithmetic and Indeterminate for unprovable ordering.
- Risk: different implementations can produce different winners for near-equal distances, endpoint projections, subnormal values or overflow boundaries while each appears deterministic locally.
- Required correction:
  - Select the comparison domain (logical-pixel distance or an exactly equivalent map-space distance under uniform zoom).
  - Define the arithmetic/comparison strategy used to compare candidates and detect when the result is not provable.
  - Define exact tie behavior only for values proven equal by that strategy; no epsilon bucket.
  - Define treatment of -0/+0, subnormal values, overflow, underflow and a candidate whose comparison cannot be established.
  - If the comparison strategy cannot prove the winner, return Indeterminate rather than fall back to enumeration order.
- Required oracle: independently compare production winners against exact-rational or independently higher-precision Point and closed-segment distances across the required numeric extremes and adversarial near-ties.

### G4-REV-03 — Proposal identity canonicalization needs a deterministic encoding

- Severity: **P3 — non-blocking clarification**
- Evidence: contract §4 derives proposal identity from target coordinate and segment parameter but does not define their canonical representation.
- Risk: different encodings of negative zero, floating-point bits or concatenated identity fields can make the same evaluated proposal receive different identities.
- Recommended clarification: encode stable source fields with unambiguous length/fixed-width boundaries; encode binary64 target coordinates and segment parameter by their IEEE-754 bit patterns with a documented -0 normalization rule. The identity remains ephemeral and must not be persisted or treated as a Domain ID.

## 4. Accepted design properties

- G4 is a read-only Spatial Presentation / Map Engine query and returns an advisory proposal only.
- G3 painted-footprint hit testing and its default tolerance are not reused.
- G5 renderer culling is not a dependency and receives no G4 proposal.
- Input uses one captured immutable frame; snapshot reference/content identity and viewport generation are echoed for staleness checks.
- Point target means canonical Point position; Line target means nearest point on a concrete existing Line segment with stable part/segment identity.
- Logical-pixel tolerance is explicit and independent of RenderScaling.
- Single-winner semantics are acceptable provided ranking is fully specified.
- Indeterminate is the correct outcome when a relevant candidate prevents proving the winner.
- Tool/session cancellation remains consumer-owned; G4 has no UI lifecycle or persistent history.

## 5. Exit status

- G4 ownership boundaries: **PASS**.
- Point/Line geometry scope and proposal-only behavior: **PASS**.
- G4-REV-01 broad-phase completeness: **AMENDMENT REQUIRED**.
- G4-REV-02 deterministic numerical ranking: **AMENDMENT REQUIRED**.
- G4-REV-03 proposal identity encoding: **P3 clarification recommended**.
- Polygon eligibility: **PRODUCT OWNER DECISION OPEN**.
- G4 design acceptance: **NOT YET ACCEPTED**.
- G4/G5 joint boundary review: **PENDING**.
- G4/G5 implementation: **NOT AUTHORIZED**.

---
*End of PRA-03 G4 Snap Policy Design Independent Review V0.1.*
