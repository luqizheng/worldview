# PRA-03 G3 Narrow-Phase Hit-Testing Design Contract V0.2

- Date: 2026-12-12
- Status: **READY FOR SECOND DESIGN REVIEW** — design-only; G3 implementation remains **NOT AUTHORIZED**
- Supersedes: V0.1 for normative design decisions; V0.1 is preserved unchanged as historical review baseline.
- Review-fix task: `WP-PRA03-G3-DESIGN-REVIEW-FIX-01`
- Reviewed V0.1 HEAD: `995427f8f4b5c839bfa195b7080d15b5e4385fd0`
- Repository/master baseline: `fdb4d6bc12141d3ac15066f2e250c644952748aa`
- Branch: `design/pra-03-g3-hit-testing-contract`
- Authority: `plan.md` §§10.76–10.78; PRA-03 Taskbook V0.7; G3–G5 Route Review V0.1; Post-G2 Baseline Audit V0.1.
- Change boundary: design documents only. No production/test code, dependency, project, Renderer, Binding, Coordinator, persistence or schema changes.

---

## 1. Normative precedence and disposition

This V0.2 is a complete normative correction layer over V0.1. Read V0.1 for the unchanged architecture, renderer facts, API shape, broad-phase contract, fixture inventory and implementation boundary. Where V0.1 conflicts with this document, **V0.2 wins**. The following V0.1 sections are explicitly superseded:

| V0.1 section | V0.2 disposition |
|---|---|
| §5.2 Point Near classification | Replaced by §2.1 below: distance is measured from the true rendered footprint edge. |
| §5.3 Line distance formula | Replaced by §2.2 and §4: overflow-safe scaled evaluation; failure propagates as Indeterminate. |
| §§5.4.1–5.4.3 Polygon Near and per-element candidates | Replaced by §§2.3–2.4: stroke-extended footprint distance and one candidate per SceneContentItem. |
| §8.3–§8.5 candidate granularity and tie-break | Replaced by §3: item-level candidate, element evidence, deterministic representative selection and total ordering. |
| §9.3 timing claim | Replaced by §5: no compositor-presented-frame or one-render-tick guarantee. |
| §10 numerical totality and frame-only Indeterminate claims | Replaced by §4: candidate-level failures make the query Indeterminate. |
| §5.5 / §7.2 one-device-pixel AA guard completeness claim | Qualified by §6: AA coverage, float narrowing and hairline behavior are distinct; no blanket proof is claimed. |
| §12 numeric and renderer cross-check requirements | Extended by §7. |

All other V0.1 provisions remain applicable only when they do not conflict with these corrections.

## 2. Correct footprint-distance semantics

All thresholds remain closed/inclusive. Let:
- (P) be the query point in map coordinates;
- (T) be the non-negative map-space interaction tolerance;
- (d) be the minimum Euclidean distance from (P) to the relevant geometric centerline/boundary;
- (h=w/2) be the centered stroke half-width;
- (r) be the Point marker fill radius.

The classification must use distance to the **true rendered footprint**, not distance to its centerline or fill boundary alone. For every Near candidate, `FootprintDistanceMapUnits` is the positive distance from the query point to the actual footprint boundary and must be `<= T`.

### 2.1 Point

The true point footprint radius is:
- stroked marker: (R=r+w/2);
- fill-only marker: (R=r).

Let (d=|P-C|). Then:
- (dle R): Exact; `FootprintDistance=0`.
- (R<dle R+T): Near; `FootprintDistance=d-R`.
- otherwise: no candidate.

Region remains informative about the painted component (fill or stroke band), but it must not change distance or ranking. The previous V0.1 rule that could report the fill region merely because (dle r+T), while measuring distance from the wrong boundary, is removed.

### 2.2 Line

For a line part, the footprint is the union of radius-(h) capsules around every segment, including round caps and joins. Let (d) be the minimum distance to the closed segment set. Then:
- (dle h): Exact;
- (h<dle h+T): Near with `FootprintDistance=d-h`;
- otherwise: no candidate.

Zero-length segments remain valid point-discs of radius (h). The nearest part is chosen by smallest centerline distance, ties by lowest part index. The distance calculation must use the safe numerical policy in §4; the V0.1 direct dot-product formula is not normative.

### 2.3 Polygon fill and boundary stroke

Fill parity remains per polygon element and EvenOdd across all rings in that element. Ring order/winding has no role; no ring is presumed to be the exterior. Fill and boundary stroke remain independent renderer operations.

For one element, let (d_r) be the minimum distance to the complete ring boundary set (including implicit closing segments). Let (h=w/2) when a stroke is actually rendered, otherwise (h=0).

- A point in the EvenOdd fill interior is Exact through fill.
- A point in the centered boundary stroke band is Exact whenever a stroke is rendered and (d_rle h), including the outer side of the outer ring and the inner side of hole boundaries.
- For a point outside the fill and outside the stroke band, the distance to the actual stroked footprint is (max(0,d_r-h)) when stroke exists, or (d_r) for fill-only.
- Such an outside point is Near iff its footprint distance is positive and (le T).
- A point in a hole is not a fill hit for that element; its boundary stroke can still be an Exact hit, and a separate polygon element/item may independently fill the same location.

The implementation must compute fill membership and stroke distance independently. It must not infer stroke from fill membership or treat a hole as an unconditional no-hit zone.

### 2.4 One candidate per SceneContentItem

The result granularity is **one `SceneHitCandidate` per `SceneContentItem`**, never one candidate per polygon element, line part or fill/stroke sub-operation.

A candidate contains one or more immutable hit-evidence records identifying:
- geometry family and region;
- `GeometryElementIndex` (polygon element index / line part index; point uses -1);
- Exact or Near classification;
- footprint distance and relevant boundary/centerline distance;
- the evidence source (fill, stroke, or line capsule).

All matching elements/parts are evaluated. Evidence is collected under the owning item candidate. For a single item, the candidate's representative evidence is selected deterministically:
1. Exact evidence outranks Near evidence.
2. Within the same class, choose the smallest `FootprintDistanceMapUnits`.
3. Then choose region by a fixed enum ordinal (documented in code and tests).
4. Then choose the lowest `GeometryElementIndex` (point -1).

The candidate exposes the representative evidence directly for simple consumers and retains the complete evidence list for diagnostics/future interaction. Different SceneContentItems remain different candidates even if geometrically coincident. A future requirement to select a sub-element is a separate interaction-model change, not an implicit G3 behavior.

## 3. Deterministic ranking

The result contains no duplicate candidate for the same Item reference/ItemId. The ranking key is a strict total order over item candidates:

1. Exact before Near.
2. Visual stack priority: Point, then Line, then Polygon (reverse of renderer type-major paint order).
3. Within a family, later draw order first: higher layer Order, then later item index in that layer.
4. Smaller footprint distance.
5. ItemId ordinal ascending.

The element/part index is **not** a cross-item ranking key. It only selects the representative evidence within one item (§2.4). This removes the V0.1 ambiguity where two element candidates from the same item shared ItemId and could tie without a total order.

D-2 is approved as **Exact-first + Visual Stack**, with the complete deterministic ordering above. The interaction result is a ranked list; cycling/chooser UI remains out of scope.

## 4. Numerical safety and Indeterminate propagation

### 4.1 Finite inputs are not sufficient

Finite coordinates and finite style values do not guarantee finite intermediate arithmetic. Direct subtraction can overflow for opposite-sign large coordinates; squaring large deltas can overflow; very small deltas can underflow; ray-intersection products and orientation determinants can overflow, underflow or lose sign through cancellation. Therefore V0.1's claim that each per-item evaluation is total for finite inputs is withdrawn.

### 4.2 Required safe evaluation strategy

The implementation must use a documented, testable scale-normalized strategy for distance and predicates:

- Never square an unscaled coordinate delta or form an unscaled dot-product denominator.
- Determine a finite local scale from the magnitudes of the coordinates involved; normalize coordinates before subtraction, products, squared norms and determinant-like operations.
- Use a scaled-hypot / normalized-distance method for point-point and point-segment distances. Avoid reconstructing an unrepresentable absolute distance when a normalized comparison against the threshold can decide the outcome.
- Compare distances against (h), (h+T), and other thresholds in a common normalized scale; do not allow threshold addition or map/logical conversion to overflow silently.
- For polygon ray crossing, use a scale-normalized orientation/intersection comparison that avoids direct unscaled (x)-intersection multiplication/division. Half-open vertex handling remains deterministic.
- Detect non-finite intermediate values, destructive underflow where sign/order is required, and numerically ambiguous predicate outcomes. Do not reinterpret them as zero, parity-even, outside, or NoHit.
- No third-party numerical/GIS dependency is introduced.

The design does not claim exact arithmetic for every possible binary64 input. If a predicate cannot be decided reliably with the selected binary64 strategy, the result is Indeterminate, not a guessed geometric classification. The implementation task must document the precise ambiguity-detection rules and prove them with independent tests before code is accepted.

### 4.3 Query-level and candidate-level failure propagation

Add candidate-level diagnostics, for example:
- `CandidateEvaluationFailure` (candidate identity / ItemId and failure category);
- failure categories for distance evaluation, polygon parity/orientation, threshold conversion, and unrepresentable bounds.

Propagation rules:
1. If any broad-phase candidate that could affect the query cannot be evaluated reliably, the overall query status is `Indeterminate`.
2. A successful candidate must never mask a failed candidate. Do not return a partial `Candidates` result as if complete.
3. Do not silently drop a failed candidate and return `NoHit`.
4. On Indeterminate, return no selectable ranked candidates; retain the frame identity and diagnostic failure collection for troubleshooting.
5. Renderer-mirroring skips remain skips only when the renderer itself deterministically skips that item under the same captured frame/style conversion. A numeric failure in the hit evaluator that is not the same renderer skip is not a skip.
6. Invalid frame, invalid query point, failed transform, unsafe tolerance conversion, unsafe query bounds, or any candidate evaluation failure yields Indeterminate.
7. `NoHit` is allowed only after every eligible candidate has been evaluated successfully and none matched.

This replaces V0.1's frame-only Indeterminate model and its reserved/unreachable `FootprintNotRepresentable` rationale.

### 4.4 Required numeric fixtures

The implementation fixture matrix must include:
- coordinates near (10^{200}) and near the largest finite binary64 magnitudes;
- opposite-sign coordinates whose direct subtraction overflows;
- coordinate differences near subnormal range;
- very short and very long segments, including zero-length segments;
- zoom values near representable extremes;
- logical-pixel-to-map tolerance conversion overflow and underflow;
- (h+T) overflow;
- query AABB expansion overflow / non-representability;
- normalized-distance comparisons where the absolute distance itself is not representable;
- polygon orientation/ray cases with large offsets, thin features and near-collinear edges;
- explicit assertions that uncertain cases become Indeterminate rather than NoHit.

No arbitrary epsilon may be added to widen hit regions or force a predicate result.

## 5. Frame acquisition: capture-at-event, without presentation-time guarantees

D-3 is approved with the following exact scope:

- At pointer-event handling time, capture one latest complete immutable `ViewportFrameInput` using the existing capture boundary.
- Use that same captured frame for pointer-to-world conversion, broad-phase candidate acquisition, narrow-phase evaluation, ranking and result identity.
- Validate Snapshot reference, ContentIdentity and ViewportGeneration before consuming the result; reject stale results.
- This is an **event-time latest-frame approximation**. It is not a guarantee that the captured frame has already been presented by the compositor.
- The system does not retain a last-presented-frame reference and has no compositor present-completion callback in the audited architecture.
- Therefore no maximum time difference, no “one render tick” bound, and no exact correspondence to the pixels most recently seen by the user may be claimed.
- Stale rejection does not upgrade the guarantee; it only prevents a result from being used after the relevant frame identity changes.

A true presented-frame contract would require separately designed frame retention/presentation signaling and is explicitly deferred. It is not part of G3.

## 6. Antialiasing guard and float narrowing: separate proof obligations

V0.1's statement that a single 1-device-pixel AA guard covers every difference between analytic geometry and rendered pixels is withdrawn.

The following mechanisms are distinct and must be analyzed independently:

1. **Antialias coverage:** Skia may produce partial pixel coverage around ideal geometric edges. The existing G2 guard (epsilon_{AA}=1/(Zoom\times RenderScaling)) is a broad-phase candidate-superset allowance only; it is not a claim that the analytic hit footprint equals all non-zero raster coverage.
2. **Coordinate narrowing:** renderer paths/circles transform binary64 map coordinates to float/device coordinates. Rounding error depends on magnitude and transform; it is not universally bounded by one device pixel for all finite inputs.
3. **Stroke-width narrowing:** map length conversion narrows to float. A positive width may underflow to zero; zero-width Skia stroke can have hairline semantics. This is not ordinary centered-width geometry.
4. **Hairline behavior:** the actual raster footprint of a zero-width Skia stroke must be pinned by targeted pixel tests on the supported renderer/platform baseline. Do not assume its map-space half-width is universally exactly (0.5/(Zoom\times RenderScaling)) without evidence.

Required design/implementation rule:
- Keep the analytic mathematical footprint separate from rasterization tolerance/coverage.
- Keep renderer skip semantics separate from hit evaluator numeric failure.
- Prove candidate completeness for ordinary representable inputs and state the bounded domain of that proof.
- If float narrowing error cannot be bounded for an input, either conservatively include all possible candidates and mark the narrow-phase query Indeterminate, or reject the query as Indeterminate; never silently return NoHit.
- Pixel cross-checks validate renderer-specific raster behavior, not the mathematical oracle. Center-pixel tests can verify interior/exterior region behavior but do not prove all boundary or subpixel cases.

The 1-device-pixel guard may remain as a conservative baseline only where its limited purpose is explicitly stated and independently tested. It is not a universal numeric-safety proof.

## 7. Required test and acceptance amendments

Retain V0.1's independent parity, segment-distance, circle-footprint, enumeration/ranking oracles and fixture sets, with these mandatory additions:

- Polygon Near tests: stroke outer-side Near, exact tolerance edge, hole-interior stroke Near/Exact, fill-only Near, stroke-only Near; verify `FootprintDistance=max(0,d_ring-w/2)` for stroked footprints.
- Point Near tests: outside the actual radius (r+w/2), exact tolerance edge, stroke-only band, fill-only marker; verify distance from the true outer edge.
- Candidate granularity: two polygon elements on one item both match ⇒ exactly one item candidate with two evidence records; two different items match ⇒ two candidates; same-item equal evidence ⇒ representative selection follows §2.4.
- Ranking: same ItemId never appears twice; total order for equal distance and full overlap; permutation of source enumeration does not change the result where draw order is unchanged.
- Numeric safety: all §4.4 cases, including explicit expected Indeterminate cases and successful scale-normalized cases.
- Failure propagation: one successful candidate plus one numerically ambiguous candidate ⇒ query Indeterminate with no selectable candidates; no silent omission; no false NoHit.
- Frame timing: tests assert single-frame capture per event and stale-result rejection only. No test or documentation may assert presented-frame identity or a one-render-tick upper bound.
- Renderer pixel tests: separate analytic oracle assertions from Skia raster assertions; include coordinate narrowing, stroke-width narrowing, underflow-to-hairline and representative subpixel positions. Record platform/runtime/Skia context for raster evidence.
- AA guard: test its specific candidate-completeness role and explicitly do not infer a universal one-pixel bound for float narrowing.

Acceptance is not met merely by passing ordinary geometry fixtures. Every failure path above must have an explicit expected status and diagnostic.

## 8. Approved product decisions

The product owner approved all three recommendations on 2026-12-12 in the project conversation. These decisions are binding for the G3 design revision:

| ID | Approved decision | Contract effect |
|---|---|---|
| D-1 | Default hit tolerance = **6 logical pixels (DIP)** | Query may expose an override later, but the V1 default is 6 logical px. It is not multiplied by RenderScaling. |
| D-2 | **Exact-first + Visual Stack** | Exact candidates precede Near; then topmost family/draw-order rules in §3. |
| D-3 | **Accept A′ event-time latest-frame approximation** | Capture the latest complete immutable frame at pointer-event time; use it consistently; reject stale identity. No presented-frame or one-render-tick guarantee. |

Approval scope is limited to these product interaction policies. It does not authorize implementation, alter G4/G5, or waive independent design review.

## 9. Implementation gate and remaining decisions

G3 implementation remains **NOT AUTHORIZED** until:
1. independent second design review accepts V0.2;
2. all blocking review findings are closed;
3. the product owner separately authorizes G3 implementation.

No further product-owner decision is required for D-1/D-2/D-3. The exact numerical algorithm details and ambiguity policy remain engineering obligations to be resolved in implementation design/code review, not product choices.

G4 and G5 remain **NOT AUTHORIZED**. No production or test code is part of this review-fix task.

---

*End of V0.2 normative correction contract. V0.1 is preserved unchanged as historical evidence.*
