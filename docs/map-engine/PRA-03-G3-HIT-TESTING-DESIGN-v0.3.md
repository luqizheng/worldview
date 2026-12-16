# PRA-03 G3 Narrow-Phase Hit-Testing Design Contract V0.3

- Date: 2026-12-16
- Status: **READY FOR TARGETED RE-REVIEW (V0.3 corrections only)** — docs-only correction; G3 implementation remains **NOT AUTHORIZED**
- Supersedes: V0.2 for the provisions listed in §1 Table 2. **V0.2 is preserved byte-for-byte unchanged** as the second-review baseline (reviewed head `eba78b5c…`); V0.1 is preserved unchanged as the first-review baseline and historical evidence.
- Corrects: second independent design review `docs/map-engine/PRA-03-G3-HIT-TESTING-V0.2-INDEPENDENT-REVIEW-RESULT.md` (verdict **FAIL** — R2-01/R2-02 P2 blocking; R2-03/04/05/06/07 P3), PR [#125](https://github.com/luqizheng/worldview/pull/125). §11 is the amendment record and the targeted re-review entry point.
- Review-fix task: continuation of `WP-PRA03-G3-DESIGN-REVIEW-FIX-01` (V0.3 docs-only amendment)
- Repository/master baseline: `fdb4d6bc12141d3ac15066f2e250c644952748aa` (unchanged)
- Branch: `design/pra-03-g3-hit-testing-contract`
- Authority: `plan.md` §§10.76–10.81; PRA-03 Taskbook V0.9; G3–G5 Route Review V0.1; Post-G2 Baseline Audit V0.1.
- Change boundary: design documents only. No production/test code, dependency, project, Renderer, Binding, Coordinator, persistence or schema changes.

---

## 1. Normative precedence and disposition

This V0.3 is a complete normative correction layer. Read V0.2 for the architecture, renderer facts, API shape, broad-phase contract, fixture inventory and implementation boundary it corrected from V0.1; read V0.1 for the unchanged original. Where an earlier version conflicts with this document, **V0.3 wins** within the provisions listed below; everything else carries forward.

**Table 1 — V0.1 sections superseded by the V0.2 correction layer** (unchanged from V0.2 §1, plus the R2-03 record-shape row):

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
| **§4.3 candidate/result record shape** | **Amended (R2-03): the single-fact `SceneHitCandidate` (one `Region`/`Class`/`GeometryElementIndex` per candidate) is superseded by §2.4's one-candidate-per-item record carrying the complete immutable evidence list plus representative-evidence accessors; the query-level `SceneHitTestResult` envelope fields are unchanged.** |

**Table 2 — V0.2 provisions amended by V0.3** (this revision's corrections; each traced in §11):

| V0.2 provision | V0.3 disposition |
|---|---|
| §2.1 Point footprint | Replaced by §2.1: footprint keyed to **actually-rendered paint**; stroke-only inner disk not Exact; width-conversion fallback mirrored (R2-01). |
| §3 ranking key 3 | Extended by §3: equal-`Order` layers rank in the renderer's stable-sort collection order (R2-04). |
| §3 / §5 / §8 / §9 decision state | Normalized by §8: D-1/D-2/D-3 **confirmed binding** per the product owner's 2026-12-12 PR #125 comment (R2-07). |
| §10.1 whole-frame guard wording | Corrected in §10.1: "may overflow" replaces "forces overflow"; `W/2 ≤ MaxValue/2` replaces `W/2 ≤ MaxValue/4`; superset-not-equivalence recorded (R2-06). |
| §10.4 items (2)–(3) and closing budget | Replaced by §10.4: binary32 coordinate-narrowing term included; the 2⁴⁰-domain claim withdrawn; corrected domains and budget; beyond-domain candidates fail closed per §6 (R2-02). |
| §10.5 N2/N5/N9 intermediate values | Errata corrected in §10.5 (NaN mechanism; ±9×10⁷ window; d′ ≈ 1.89) — **all expected results unchanged**. |

All other V0.1/V0.2 provisions remain applicable only when they do not conflict with these corrections.

## 2. Correct footprint-distance semantics

All thresholds remain closed/inclusive. Let:
- (P) be the query point in map coordinates;
- (T) be the non-negative map-space interaction tolerance;
- (d) be the minimum Euclidean distance from (P) to the relevant geometric centerline/boundary;
- (h=w/2) be the centered stroke half-width;
- (r) be the Point marker fill radius.

The classification must use distance to the **true rendered footprint**, not distance to its centerline or fill boundary alone. For every family, the footprint is keyed to **actually rendered paint**: each painted component (fill, stroke) enters the footprint only when the renderer actually draws it under the captured frame (§2.1, §2.3) — never from style-field presence alone. For every Near candidate, `FootprintDistanceMapUnits` is the positive distance from the query point to the actual footprint boundary and must be `<= T`.

### 2.1 Point

**The point footprint is defined by what the renderer actually paints, not by which style fields are present.** Verified renderer facts (baseline `fdb4d6bc`, `MapSceneRenderer.cs:144–172`):

- The item paints only if the marker radius converts; `TryFromMapLength` failure skips the whole item (`:151–152`) ⇒ renderer-mirroring skip ⇒ no candidate (unchanged).
- The fill disc of radius (r) is painted iff `FillColor` is present (`:155–164`).
- The centered stroke circle of radius (r) — painted footprint = annulus **[r−w/2, r+w/2]** — is painted iff `StrokeColor` is present **and** the stroke width converts (`:166–171`; `TryCreateStrokePaint :174–197`).

Style-field presence alone must never be treated as paint. All combinations below are reachable through the public constructors (`SceneStyle` enforces only "stroke present ⇔ width positive", `SceneContentModel.cs:216–228`; `ScenePointItem` requires only a positive marker radius, `SceneItems.cs:86–109`). The M1 projector currently emits only the fill+stroke STYLE-01 point palette (`BuiltinNeutralSceneStyles.cs:11–17`), but §2.1 is normative for **every publicly constructible style**, not only M1-reachable ones.

Let (d = |P − C|), and define the painted set per style combination (radius conversion is a precondition for every row; a radius-conversion failure paints nothing and yields no candidate):

| Style actually painted | Painted set | Classification radii |
|---|---|---|
| fill-only | disc of radius (r) | (R = r) |
| stroke-only, width converts | annulus [max(0, r−w/2), r+w/2] | inner (a = max(0, r−w/2)), outer (b = r+w/2) |
| fill + stroke, width converts | disc of radius (r+w/2) (fill disc ∪ annulus) | (R = r+w/2) |
| fill + stroke, **width conversion fails** | disc of radius (r) — the renderer skips the stroke paint and draws only the fill | (R = r) |
| stroke-only, **width conversion fails** | **nothing painted** | no candidate |
| no fill color, no stroke color | **nothing painted** | no candidate |

Classification (closed intervals everywhere):

- **Disc footprints** (fill-only; fill+stroke converted; fill+stroke with failed width; stroke-only with (w ≥ 2r), where (a = 0) degenerates the annulus to the closed disc of radius (b) and the center (d = 0) is Exact by the closed-interval convention): Exact iff (d ≤ R), `FootprintDistance = 0`; Near iff (R < d ≤ R + T), `FootprintDistance = d − R`; otherwise no candidate.
- **Stroke-only annulus** (width converted, (w < 2r), so the unpainted inner hole exists): Exact iff (a ≤ d ≤ b), covering the band and both edges inclusively; `FootprintDistance = 0`. The unpainted inner disk (**d < a**) is **not Exact** — the renderer paints no fill there. Near iff (0 < a − d ≤ T) on the inner side (`FootprintDistance = a − d`) or (0 < d − b ≤ T) on the outer side (`FootprintDistance = d − b`). Otherwise no candidate.
- **Width-conversion fallback is mirrored, not idealized:** when the stroke width fails to convert, the hit footprint must equal what the renderer actually paints under the same frame — the fill disc (r) when fill is present, or nothing at all (renderer-mirroring skip) when it is not. This is the point-family analogue of the polygon family's "when a stroke is actually rendered, otherwise (h = 0)" qualifier (§2.3).
- **Hairline narrowing:** a stroke width that converts to device 0.0 (`TryFromMapLength` legitimately accepts a narrowed 0.0) paints a Skia hairline ring at radius (r), not an analytic annulus. Per §6 item 4 and §10.4 item 4 the hairline raster footprint is explicitly outside the analytic proof and fixture-pinned; the analytic model treats such a stroke as a band of map half-width (0.5/(Zoom × RenderScaling)) (V0.1 §5.5 model constant, pinned by the mandatory pixel test), never as the map-space (w/2) annulus.

Region remains informative about the painted component and must not change distance or ranking: evidence from the fill disc carries `MarkerFill`; evidence from the stroke annulus carries `MarkerStrokeBand`. A stroke-only marker therefore carries `MarkerStrokeBand` for **all** of its evidence — including inner-edge and inner-hole Near facts where (d < r) — because no fill is painted. The V0.1 §4.3 region-enum comments describe the fill+stroke geometry; §2.1 is authoritative for the region-to-geometry mapping. The V0.1 rule that reported `MarkerFill` from style fields alone, and the V0.2 rule that classified the inner disk of a stroke-only marker as Exact via an unconditional (R = r+w/2), are both removed.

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

**Record-shape amendment (R2-03):** V0.1 §4.3's single-fact `SceneHitCandidate` is amended to the record shape defined here — one candidate per item, complete immutable evidence list, representative-evidence accessors. The query-level `SceneHitTestResult` envelope fields of V0.1 §4.3 are unchanged. (See also §1 Table 1.)

## 3. Deterministic ranking

The result contains no duplicate candidate for the same Item reference/ItemId. The ranking key is a strict total order over item candidates:

1. Exact before Near.
2. Visual stack priority: Point, then Line, then Polygon (reverse of renderer type-major paint order).
3. Within a family, later draw order first: higher layer Order, then later item index in that layer.
4. Smaller footprint distance.
5. ItemId ordinal ascending.

**Equal-`Order` layer tie-break (R2-04):** the renderer enumerates `Layers.Where(MapGeometry).OrderBy(l => l).SelectMany(Items)` (`MapSceneRenderer.cs:60–63`); LINQ `OrderBy` is a **stable** sort, so layers with equal `Order` paint in the snapshot layer-collection order. The ranking traversal mirrors this exactly: equal-`Order` layers are read in collection order, and the layer collected later is drawn later (topmost) and therefore ranks higher under key 3, before descending to the per-layer item index. (`SceneLayer` is publicly constructible, `SceneLayers.cs:27–56`; M1 projects a single MapGeometry layer today, but this rule is normative for multi-layer snapshots.)

The element/part index is **not** a cross-item ranking key. It only selects the representative evidence within one item (§2.4). This removes the V0.1 ambiguity where two element candidates from the same item shared ItemId and could tie without a total order.

D-2's policy is **Exact-first + Visual Stack** (decision state: **confirmed binding** by the product owner, 2026-12-12, §8), with the complete deterministic ordering above. The interaction result is a ranked list; cycling/chooser UI remains out of scope.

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

D-3's policy (decision state: **confirmed binding** by the product owner, 2026-12-12, §8) carries the following exact scope:

- At pointer-event handling time, capture one latest complete immutable `ViewportFrameInput` using the existing capture boundary.
- Use that same captured frame for pointer-to-world conversion, broad-phase candidate acquisition, narrow-phase evaluation, ranking and result identity.
- Validate Snapshot reference, ContentIdentity and ViewportGeneration before consuming the result; reject stale results.
- This is an **event-time latest-frame approximation**. It is not a guarantee that the captured frame has already been presented by the compositor.
- The system does not retain a last-presented-frame reference and has no compositor present-completion callback in the audited architecture.
- Therefore no maximum time difference, no "one render tick" bound, and no exact correspondence to the pixels most recently seen by the user may be claimed.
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
- Point Near tests: outside the actual painted footprint radius (§2.1: `r+w/2` when fill+stroke is painted; `r` for fill-only and for the width-conversion-failure fallback), exact tolerance edge, stroke-only band, fill-only marker; verify distance from the true outer edge.
- **Point footprint style-combination fixtures (R2-01; every expectation is computed by the §12.1 independent exact-geometry oracles — never by calling the production hit evaluator):**
  - **fill-only** (dyadic, e.g. (r = 1.25)): center and interior `Exact`/`MarkerFill`; (d == r) Exact (inclusive); (r < d ≤ r + T) Near with `FootprintDistance = d − r`; beyond, no candidate.
  - **fill+stroke** ((r = 1.25), (w = 0.5)): painted footprint = disc of radius (1.5); interior Exact; (d == 1.5) Exact/`MarkerStrokeBand` (inclusive outer edge); Near measured from (1.5).
  - **stroke-only** ((r = 1.25), (w = 0.5) ⇒ annulus [1.0, 1.5]): inner edge (d == 1.0) Exact; mid-band (d = 1.25) Exact/`MarkerStrokeBand`; outer edge (d == 1.5) Exact; **inner hole** (d < 1.0, e.g. (d = 0.75)) **not Exact** — Near iff (0 < 1.0 − d ≤ T) with `FootprintDistance = 1.0 − d` and region `MarkerStrokeBand`; no candidate when (1.0 − d > T); outer side Near with `FootprintDistance = d − 1.5`.
  - **stroke-only with (w ≥ 2r)** ((r = 1.25), (w = 3) ⇒ annulus [0, 2.75] = full disc): center (d = 0) Exact (closed-interval convention); classification as a disc of radius (2.75).
  - **width normal conversion:** the stroked footprint extends to (r + w/2) (asserts the stroked classification radius).
  - **width conversion failure with renderer fallback:** fill+stroke whose width fails conversion at the fixture zoom ⇒ footprint = fill disc (r) (Near measured from (r); stroke band unreachable); stroke-only whose width fails ⇒ nothing painted ⇒ **no candidate** (renderer-mirroring skip).
  - **hairline narrowing** (device width underflows to 0.0): §6 item 4 / §10.4 item 4 — pixel cross-check fixture only, outside the analytic proof.
- Candidate granularity: two polygon elements on one item both match ⇒ exactly one item candidate with two evidence records; two different items match ⇒ two candidates; same-item equal evidence ⇒ representative selection follows §2.4.
- Ranking: same ItemId never appears twice; total order for equal distance and full overlap; permutation of source enumeration does not change the result where draw order is unchanged; equal-`Order` layers follow the §3 stable-sort collection order (multi-layer constructed snapshots).
- Numeric safety: all §4.4 cases, including explicit expected Indeterminate cases and successful scale-normalized cases.
- Failure propagation: one successful candidate plus one numerically ambiguous candidate ⇒ query Indeterminate with no selectable candidates; no silent omission; no false NoHit.
- Frame timing: tests assert single-frame capture per event and stale-result rejection only. No test or documentation may assert presented-frame identity or a one-render-tick upper bound.
- Renderer pixel tests: separate analytic oracle assertions from Skia raster assertions; include coordinate narrowing, stroke-width narrowing, underflow-to-hairline and representative subpixel positions. Record platform/runtime/Skia context for raster evidence.
- AA guard: test its specific candidate-completeness role and explicitly do not infer a universal one-pixel bound for float narrowing.

Acceptance is not met merely by passing ordinary geometry fixtures. Every failure path above must have an explicit expected status and diagnostic.

## 8. Product decisions — confirmed binding

**Decision state (normative): D-1/D-2/D-3 are confirmed binding product decisions.** The product owner explicitly confirmed them in a PR #125 comment (comment id `7647949620`, 2026-12-12T08:11:11Z), stating: *"These are approved and binding product decisions, not pending recommendations. This confirmation changes decision status only; it does not authorize G3 implementation. G3 implementation remains NOT AUTHORIZED pending independent second design review and a separate explicit implementation authorization. G4 and G5 remain NOT AUTHORIZED."*

Historical record (retained verbatim in prior revisions; status superseded by the confirmation above, content unchanged): commit `8f94fa09` (2026-12-12) first recorded the decisions as approved "in the project conversation"; the V0.2 review-fix correction (V0.2 §8, Taskbook V0.8 §4.1, plan.md §10.80) then carried them as **pending** because no confirming record existed outside that claim, and requested product-owner confirmation during the second design review. The PR comment cited above is that confirming record; the pending state is superseded and the decisions are binding.

| ID | Binding decision | Contract effect |
|---|---|---|
| D-1 | Default hit tolerance = **6 logical pixels (DIP)** | The V1 default is 6 logical px; it is **not** multiplied by RenderScaling. A query-level override may be exposed later. |
| D-2 | **Exact-first + Visual Stack** | Exact candidates precede Near; then the complete deterministic ordering of §3 (visual-stack family priority, reverse draw order with the equal-`Order` rule, footprint distance, ItemId ordinal). |
| D-3 | **A′ event-time latest-frame approximation** | Capture the latest complete immutable frame at pointer-event time; use it consistently for the whole query; reject stale frame identity. **No** presented-frame or one-render-tick guarantee (§5). |

The scope of these decisions is limited to the product interaction policies named above. Binding status does not authorize implementation, does not alter G4/G5, and does not waive independent design review.

## 9. Implementation gate and remaining decisions

G3 implementation remains **NOT AUTHORIZED** until:
1. the targeted independent re-review accepts the V0.3 corrections (per the second review's §13 recommendation, re-review of just the corrections is sufficient — the second review's verification of the uncorrected remainder carries over);
2. all blocking review findings are closed (R2-01 and R2-02 are closed by this amendment, §11);
3. the product owner separately authorizes G3 implementation.

D-1/D-2/D-3 were confirmed binding by the product owner on 2026-12-12 (PR #125 comment `7647949620`, §8); no further product-owner decision is required for the design itself. The exact numerical algorithm details and ambiguity policy remain engineering obligations to be resolved in implementation design/code review, not product choices.

G4 and G5 remain **NOT AUTHORIZED**. No production or test code is part of this correction task.

## 10. Enrichment: paintability mirroring, concrete numeric instantiation, ranking proof, quantified AA bounds and extreme-value vectors

Appended by the review-fix continuation session (2026-12-12) to satisfy the review-fix acceptance requirements and to close one whole-frame failure mode that §§4/6 do not cover. Carried into V0.3 with §10.1 wording corrected (R2-06), §10.4 bounds corrected (R2-02) and §10.5 numeric errata corrected; §§10.2–10.3 unchanged. Sections 1–9 remain authoritative; this section extends them without contradicting them.

### 10.1 Whole-frame paintability mirroring (extends §4.3 propagation rules; wording corrected by V0.3, R2-06)

Source fact (verified at `fdb4d6bc`, `MapSceneRenderer.cs:16–38`): the renderer's `Draw` catches `ArgumentOutOfRangeException` at the whole-frame boundary and **clears the entire background** — one untransformable vertex anywhere in the snapshot blanks the whole frame. A query that evaluated only its own candidates could then return `NoHit` (or candidates) against a blank frame. Rule added:

- `WorldToScreen(v)` raises AOORE iff `|(v.x − cam.x)·Zoom + W/2| > double.MaxValue` (y analogue symmetric; formula verified `ViewportTransform.cs:49–57, 103–110`). `W` is finite, so `W/2 ≤ MaxValue/2`, and every vertex with `|v.x − cam.x| ≤ MaxValue/(2·Zoom)` per axis transforms safely (`|screen.x| ≤ MaxValue/2 + W/2 ≤ MaxValue`, finite). A vertex with `|v.x − cam.x| > MaxValue/(2·Zoom)` **may overflow** — it is not guaranteed to: offsets up to ≈ `MaxValue/Zoom` per axis can still transform successfully when the `+ W/2` term does not push the sum past `MaxValue` (the AOORE condition is sign-sensitive). The transformable window is therefore a **conservative fail-closed superset, not an equivalence**: extreme-but-renderable vertices outside the window may produce spurious `Indeterminate`; no vertex inside the window is missed.
- Define the **transformable world window** `cam ± MaxValue/(2·Zoom)` per axis. Before the narrow phase, for every eligible item (the renderer draws all of them; there is no culling), check whether `RenderBounds` lies inside the window (four box-corner comparisons — vertices lie inside `RenderBounds`, so a box inside the window implies all vertices transform safely; a box escaping it is a conservative fail-closed superset).
- If any eligible item's `RenderBounds` escapes the window ⇒ the whole query is `Indeterminate` with a new failure category **`RendererTransformFailure`** and a diagnostic naming the first offending item — regardless of whether the narrow phase would have found candidates (a blank frame must never surface as a misleading `NoHit`). This is the whole-frame analogue of §4.3 rule 5's per-item skip mirroring: *per-item* renderer skips mirror as "no candidate"; *whole-frame* renderer failures mirror as query `Indeterminate`.
- The guard is O(eligible items) box comparisons per distinct frame-value tuple; caching the verdict keyed by the exact frame tuple is permitted and must not weaken completeness.

### 10.2 Concrete recommended numeric instantiation (satisfies §4.2's "documented, testable scale-normalized strategy")

§4.2 mandates the strategy class; this subsection specifies one concrete instantiation normatively so the implementation task has no degrees of freedom left on the load-bearing parts, while §4.2's ambiguity→`Indeterminate` stance remains the failure semantics (the instantiation makes ambiguity unreachable for V1 families):

1. **Power-of-two pre-scaling.** Per fact evaluation, let `M = max(|x|, |y|)` over the query point and all item vertices involved; `e = Ilogb(M) + 1` (`M = 0 ⇒ e = 0`); every coordinate enters the math as `v·2^(−e)` ∈ `[−1, 1]` — a power-of-two multiplication, exact unless underflowing (absolute error ≤ `M·2^−1074`, a ≤ 2^−1074 relative error against M).
2. **Bounded intermediates.** Scaled differences ≤ 2, products ≤ 4, sums ≤ 8, hypots ≤ 2√2, unit directions ≤ 1, clamped projections ∈ [0, L′], final distances ≤ 6. No overflow, ±∞ or NaN is possible for any finite input; division occurs only by `L′ > 0` (explicit `L′ == 0` degenerate branch: distance to the endpoint; collapse error bounded by the true segment length).
3. **Rescale, then compare.** Distances rescale via exact `d′·2^e`; **all threshold comparisons happen in original map units** — thresholds are never scaled (a tiny tolerance next to huge coordinates would underflow a scaled threshold to 0 and flip classifications). Rescale overflow to +∞ means the true distance exceeds `double.MaxValue` ≥ every finite tolerance ⇒ "no fact" is provably correct (never a failure, never Indeterminate).
4. **Tolerance conversion semantics.** `T_px` must be finite and ≥ 0 (else `ArgumentException`). `T_px/Zoom` overflowing to +∞ ⇒ `Indeterminate` (`ToleranceNotRepresentable`; never clamped — an infinite tolerance would classify everything Near). Underflow to 0 ⇒ legal exact-only query (`T_map = 0`); the Near class is simply unreachable for that query.
5. **Exact orientation fallback for polygon parity.** The §4.2 scale-normalized crossing comparison is instantiated as a **filtered exact predicate**: binary64 fast path with the certified bound `|det| > 2^−47·(|p₁| + |p₂|)` (each of ≤ 8 roundings contributes ≤ 2^−53 relative error ⇒ `|fl(det) − det| ≤ 2^−50·(|p₁|+|p₂|)`; the constant carries a ≥ 8× margin; the zero-safe product rule `a·b ↦ 0` when either factor is exactly 0 is justified because an exactly-zero factor makes the true product exactly zero even against a rounded ±∞); whenever the filter is inconclusive or any NaN/∞ appeared, recompute the sign **exactly** via `System.Numerics.BigInteger` on the exact rational values of the coordinate doubles (BCL — no third-party dependency). Parity thereby has **no numeric ambiguity and no defined-failure path for any finite input** — parity flips are categorical, so no rounding policy may absorb them. The crossing rule itself: count edge (V[i]→V[i+1]) iff `(V[i].Y > P.Y) ≠ (V[i+1].Y > P.Y)` **and** `sign(cross) == sign(V[i+1].Y − V[i].Y)` where `cross = (V[i+1].X − V[i].X)·(P.Y − V[i].Y) − (V[i+1].Y − V[i].Y)·(P.X − V[i].X)` (derivation: `x* > P.X ⇔ sign(cross) = sign(Δy)`; `cross = 0` ⇒ not counted — the strict `P.X < x*` convention). Verified: A=(0,0), B=(10,10), P=(3,5) ⇒ cross=20, Δy=10, same sign ⇒ counted (x*=5 > 3 ✓); P=(7,5) ⇒ cross=−20 ⇒ not counted ✓.

### 10.3 Proof: the §3 ranking is a strict total order (and the §2.4 representative rule is strict)

**Claim.** On the candidate set of any one query result, the §3 key relation (Exact-before-Near, family priority, reverse draw order, footprint distance, ItemId ordinal — lexicographic) is a strict total order.

**Proof.** (1) Each component is totally ordered: the class rank ∈ {0,1}; family priority ∈ {0,1,2}; reverse draw order = lexicographic ℤ² read from the frame's layers (finite by construction; equal-`Order` layers resolve by the §3 stable-sort collection order, so the ℤ² read is deterministic); footprint distance ∈ [0, +∞) finite — §10.2 guarantees candidates never carry NaN/±∞ (a rescale overflow produces *no fact*, not a fact with infinite distance); ItemId ordinal is the byte-wise string order (culture-invariant). (2) The lexicographic composition of total orders is a total order (standard; transitivity follows from the first differing component). (3) **Strictness:** take two distinct candidates; by §2.4 one `SceneContentItem` yields at most one candidate, so distinct candidates have distinct Item references and hence distinct ItemIds (ItemId embeds the MapId/ObjectIdentityId/GeometryComponentId identity triple; the projector emits one item per geometry component) — the final key differs, so exactly one of c₁ ≺ c₂, c₂ ≺ c₁ holds; irreflexivity is immediate. ∎ This is precisely where §2.4's granularity repair does the work: V0.1's per-element candidates could share ItemId and tie on all keys, so V0.1's key chain was a total preorder but not a strict order.

**Representative rule (§2.4) strictness.** The selection key (class rank, footprint distance, region ordinal, element index) is a lexicographic composition of total orders whose final component (element index) is unique across the item's evidence records ⇒ the representative exists and is unique; it is a pure function of (evidence values, indexes), never of evaluation order — reordering *evaluation* changes nothing; reordering *elements* changes indexes and is a content change covered by the ContentFingerprint.

### 10.4 Quantified AA-guard bounds (corrected by V0.3, R2-02)

§6 separates the obligations; this subsection states the bounds where proof is available. **V0.3 correction:** the former item 2 counted only the binary64 steps and concluded "deviation ≤ 2⁻¹¹ device px for device coordinates < 2⁴⁰". That claim **omitted the binary32 narrowing of the coordinate path** and is false as stated — at |coordinate| = 2⁴⁰ the binary32 term alone reaches 2⁻²⁴·2⁴⁰ = 2¹⁶ ≈ 6.5×10⁴ device px. The claim is withdrawn and replaced by the derivation below.

Source-verified vertex path (baseline `fdb4d6bc`): `WorldToScreen` computes `W/2 + (v − cam)·Zoom` in binary64 — three correctly-rounded steps (`ViewportTransform.cs:52–55`); `DevicePixel.FromLogical` then multiplies by `renderScaling` in binary64 (fourth correctly-rounded step) and **narrows the product to binary32** (`(float)(logical.X * renderScaling)`, `DevicePixel.cs:14–18`; `DevicePixel`/`SKPoint` are float-based). Each correctly-rounded binary64 step contributes ≤ u₆₄ = 2⁻⁵³ relative error, composed over 4 steps ≤ 4u₆₄ + O(u₆₄²); the binary32 narrowing contributes ≤ u₃₂ = 2⁻²⁴ relative. **Total coordinate deviation ≤ (4u₆₄ + 2⁻²⁴)·|device coordinate| ≈ 2⁻²⁴·|device coordinate|** (binary32-dominated; each step is correctly rounded, so relative errors compose multiplicatively without cancellation blow-up).

1. **Antialias coverage:** blended pixels lie within the half-diagonal **√2/2 ≈ 0.707 device px** of the analytic boundary (a pixel square can only partially intersect the shape within that distance) — proved from the coverage model, conservative for coverage and analytic AA.
2. **Coordinate narrowing:** as derived above — absolute deviation ≤ (4u₆₄ + 2⁻²⁴)·|c| device px for vertex device-coordinate magnitude |c|.
3. **Stroke-width narrowing:** the width path (`DevicePixel.TryFromMapLength:53–75`) is two binary64 multiplications followed by one binary32 narrowing ⇒ band-edge deviation ≤ (2u₆₄ + 2⁻²⁴)·w ≈ **2⁻²⁴·w device px** for device stroke width w. The underflow-to-zero hairline case is item 4.
4. **Hairline:** **not proved** — the raster footprint of a zero-width Skia stroke is fixture-pinned (§6 item 4); the 0.5/(Zoom×RenderScaling) model constant is an approximation verified by the mandatory pixel test.

**Combined budget.** Painted-edge displacement from effects 1–3 is bounded by

> `√2/2 + (4u₆₄ + 2⁻²⁴)·|c| + 2⁻²⁴·w`  device px.

Two proven domains:

- **Domain A (unqualified):** for |c| ≤ ≈ **2²² device px** and w ≤ 2¹¹ device px the total is < 1 device px. Derivation: the budget requires `2⁻²⁴·|c| < 1 − √2/2 − 2⁻²⁴·2¹¹ = 1 − 0.707107 − 0.000122 = 0.292771`, hence `|c| < 0.292771×2²⁴ ≈ 4.91×10⁶ ≈ 2²²·²` device px (≈ 4.9 million device px — beyond any physical display; the binary64 contribution at this magnitude is 4u₆₄·2²²·² < 2⁻³⁰, negligible).
- **Domain B (viewport-bounded candidates):** for vertices on any realistic rendered surface, |c| ≲ 2¹⁷ device px (a 2¹⁵-device-px surface at RenderScaling ≤ 4, with margin; every physical display is far smaller) and w ≤ 2¹⁷ device px: total ≤ 0.70711 + 2⁻²⁴·2¹⁷ + 2⁻²⁴·2¹⁷ + 4u₆₄·2¹⁷ = 0.70711 + 2⁻⁷ + 2⁻⁷ + 2⁻³⁴ ≈ **0.723 < 1 device px** (each binary32 term ≤ 2⁻⁷ ≈ 0.0078; the binary64 term 2⁻³⁴ is negligible).

**Recorded limitation (explicit, not silently assumed):** legal scene content can place candidate vertices far outside any rendered surface — `SceneRing`/`ScenePolyline` impose no extent bound, so an item whose `RenderBounds` merely overlaps the tolerance region may own vertices projecting **beyond Domain A**. For such inputs the 2⁻²⁴-relative narrowing error grows with |c| and the 1-device-px completeness proof does **not** extend; §6's fail-closed rule governs: such candidates must not be silently dropped, and if the narrowing error at the actual magnitude is not bounded below the tolerance scale, the query is `Indeterminate` rather than a silent `NoHit`. The implementation fixture matrix must include a candidate whose vertices project beyond Domain A, asserting the fail-closed behavior. Within Domains A and B the ε_AA = 1/(Zoom×RenderScaling) guard is *proved* sufficient for broad-phase candidate completeness against effects 1–3, with hairline explicitly outside the proof. No universal claim beyond the stated domains is made (consistent with §6).

### 10.5 Extreme-value vectors N1–N9 (normative minimum; concrete inputs and expected results; V0.3 numeric errata applied)

All vectors use `RenderScaling = 1`, `Width = Height = 800`, pointer at screen center unless stated (so `P_world = camera center` at Zoom 1 with camera (0,0)), and `T_px = 6` (`T_map = 6` at Zoom 1) unless stated. N1–N3 and N9 assume the §10.2 instantiation; N5/N8 assume §10.1 mirroring. Distances asserted as exact binary64 values. **V0.3 errata (N2/N5/N9):** three printed intermediate values are corrected below; every expected result is unchanged (§11).

| # | Input | Expected result |
|---|---|---|
| **N1** | Polygon ring `[(-1.5e308, -1.0e308), (1.5e308, -1.0e308), (0, 1.0e308)]`, fill-only; `P_world = (0, 0)` | `Exact` fill, `FootprintDistance = 0` — parity decided by the §10.2 exact predicate at near-MaxValue coordinates (at y = 0 the triangle spans x ∈ [−0.75e308, +0.75e308], so (0,0) is inside); the huge ring distance is computed harmlessly (fill facts need no small distance). Not Indeterminate, not a silent NoHit. |
| **N2** | Line part `[(-1.5e308, 0), (1.5e308, 0)]`, `w = 4`; `P_world = (0, 5)`; `T_map = 10` | `Near`, `FootprintDistance = 5 − 2 = 3`, boundary distance 5 — the coordinate difference `B.X − A.X = 3e308` overflows to +∞ in raw binary64, and V0.1's squared-length math degenerates on it (`denominator → ∞`, `t = dot/denominator = ∞/∞ = NaN`; every threshold comparison against NaN is false) ⇒ **silent false NoHit**. *(V0.3 erratum: the former "t = dot/Inf = 0, d ≈ 1.5e308" printed the mechanism imprecisely; the failure is NaN propagation — expected result unchanged.)* The §10.2 core decides correctly. This vector is the FIX-03 regression pin. |
| **N3** | Line part `[(5, 5), (5 + 2^−1070, 5)]`, `w = 0.5`; `P_world = (5, 6)`; `T_map = 2` | `Near`, `FootprintDistance = 1 − 0.25 = 0.75` — the segment collapses in scaled space (`L′ == 0` branch); true closest point is `(5, 5)`; collapse error bounded by the segment length (§10.2 item 2). |
| **N4** | `Zoom = 1e20`, `T_px = 1e-320` ⇒ `T_map` underflows to 0; fill-only marker `r = 1.25` at camera center; `P_world = (1e-10, 0)` | `NoHit` — exact-only query (`T_map = 0` is legal, §10.2 item 4); `d = 1e-10 > r`. Companion probe at exactly the camera center ⇒ `Exact`. |
| **N5** | `Zoom = 1e300`; point item A at `(0, 0)`; point item B at `(1e9, 0)`; pointer at center | `Indeterminate` (`RendererTransformFailure`), diagnostic names item B — B's RenderBounds escapes the transformable window `± MaxValue/(2·Zoom) ≈ ±9×10⁷` (§10.1; `1.7977e308/(2×1e300) = 8.99e7`), so the renderer's Draw would AOORE and blank the frame. Item A's own fact exists but is **never returned** (§4.3 rule 2: no partial results). *(V0.3 erratum: the former "≈ ±9e5" printed the window 100× too small; item B at 1e9 escapes either way — expected result unchanged.)* |
| **N6** | `T_px = 1e308`, `Zoom = 1e-100` ⇒ `T_map = 1e408 → +∞` | `Indeterminate` (`ToleranceNotRepresentable`) — never clamped, never treated as "everything is Near" (§10.2 item 4). |
| **N7** | `CameraX = double.MaxValue`, `Zoom = 1`; pointer at center ⇒ `P_world = (double.MaxValue, 0)` | `Indeterminate` (unrepresentable query bounds) — `P.X + lx` overflows to +∞ and `SceneBounds.FromCorners` throws (verified: `SceneContentModel.cs:36–45, 71–86`). `ScreenToWorld` itself succeeds (its output `MaxValue` is finite), isolating the region path. |
| **N8** | Same frame as N5 but pointer at `(0, 5e8)` — no broad-phase candidates at all | `Indeterminate` (`RendererTransformFailure`) — the §10.1 guard is frame-level over eligible items, so it fires even when the narrow phase would have produced nothing; a blank frame can never yield a misleading `NoHit`. |
| **N9** | Point marker `C = (1.7e308, 0)`, `r = 1.25`, stroked `w = 0.3`; `P_world = (-1.7e308, 0)` | `NoHit` — the scaled core computes `d′ ≈ 1.89` (scaled coordinates ±0.9456, `e = 1024`); the rescale `d = d′·2^e` overflows to +∞, which provably means "beyond every finite threshold" (§10.2 item 3) — correct NoHit, **not** Indeterminate. *(V0.3 erratum: the former "d′ = 0.94" printed one scaled coordinate magnitude, not the scaled distance — 0.94×2¹⁰²⁴ ≈ 1.69e308 would **not** overflow; the conclusion requires d′ ≈ 1.89 and the expected result is unchanged.)* Companion probe `P_world = (1.7e308 − 1e300, 0)` ⇒ `d = 1e300` finite ⇒ `NoHit` with no failure (near-extreme coordinates evaluate normally). |

Additional required properties across N1–N9: no `SceneHitCandidate` field may carry NaN/±∞; every `Indeterminate` carries its diagnostic collection; N2/N5/N8 fail loudly under any regression toward unscaled or candidates-only mirroring.

## 11. V0.3 amendment record — second-review findings R2-01…R2-07 (targeted re-review entry point)

| Finding | Severity | V0.3 disposition |
|---|---|---|
| R2-01 — Point footprint keyed to *style presence* rather than actually rendered paint | **P2** | **Closed.** §2.1 redefined against actually-rendered paint (fill disc iff painted; stroke annulus [max(0, r−w/2), r+w/2] iff the width converts; fill+stroke ⇒ disc r+w/2); stroke-only inner disk explicitly **not Exact** with annulus Exact/Near/Miss semantics; width-conversion fallback mirrored (fill-only r, or nothing); no-paint style yields no candidate; hairline narrowing fenced. Style-combination fixtures added to §7 (fill-only, fill+stroke, stroke-only band/inner hole/outer edge, w ≥ 2r, width normal conversion, width-conversion fallback) with independent-oracle expectations; the fix chose review option 1 (mirror semantics) explicitly. |
| R2-02 — §10.4(2) omitted the binary32 narrowing; 2⁴⁰ domain incorrect | **P2** | **Closed.** §10.4 includes the binary32 term (≤ 2⁻²⁴ relative, `DevicePixel.cs:14–18` verified), withdraws the 2⁴⁰ claim, states the general budget `√2/2 + (4u₆₄+2⁻²⁴)·|c| + 2⁻²⁴·w`, and proves two domains: |c| ≲ 2²² device px unqualified (with w ≤ 2¹¹) and |c|, w ≲ 2¹⁷ viewport-bounded ⇒ total ≈ 0.723 < 1 device px; beyond-Domain-A candidates are explicitly recorded as unproven and governed by §6's fail-closed rule, with a mandated fixture. Hairline stays excluded as before. |
| R2-03 — V0.1 §4.3 record-shape supersession unlisted | P3 | **Closed.** §1 Table 1 row added; the record-shape amendment is also stated normatively in §2.4 (evidence list + representative accessors; `SceneHitTestResult` envelope unchanged). |
| R2-04 — Equal-`Order` layer tie-break underspecified | P3 | **Closed.** §3 states the stable-sort rule mirroring `MapSceneRenderer.cs:60–63`: equal-`Order` layers rank in snapshot collection order (later-collected = topmost = higher rank). |
| R2-05 — First-round review report not archived | P3 | **Closed (process).** Canonical archival summary committed: `docs/map-engine/PRA-03-G3-HIT-TESTING-V0.1-FIRST-REVIEW-SUMMARY.md` — the original reviewer-authored text was never committed to the repository (verified against branch history at archival time; the second review records the same fact), so the summary is compiled from and linked to the authoritative disposition records (Taskbook V0.8 §4.2, plan.md §10.79, FIX-01 report §2) with provenance stated. |
| R2-06 — §10.1 wording overstates ("forces overflow", "W/2 ≤ MaxValue/4") | P3 | **Closed.** §10.1: "may overflow" replaces "forces overflow"; `W/2 ≤ MaxValue/2` replaces `W/2 ≤ MaxValue/4`; the window is declared a conservative fail-closed superset (spurious `Indeterminate` possible, nothing missed). No behavioral change. |
| R2-07 — D-1/D-2/D-3 decision state stale vs the product owner's confirmation | P3 | **Closed.** §8 (and the §3/§5/§9 status phrases) normalized to **confirmed binding**, citing PR #125 comment `7647949620` (2026-12-12T08:11:11Z); decision content unchanged; pending-confirmation wording removed from the normative text (prior versions preserved unchanged as history). |

Additional V0.3 errata (from the correction task's verification of every number in the document): **N5** window constant (±9e5 → ±9×10⁷), **N9** scaled distance (d′ = 0.94 → ≈ 1.89, without which the vector's rescale would not overflow), **N2** degenerate mechanism (t = 0 → NaN propagation). All three correct printed intermediate values only; every §10.5 expected result is unchanged and remains independently derivable from the stated inputs.

V0.2 remains byte-for-byte unchanged as the reviewed baseline. This document is the sole re-review target for the corrections; per the second review's §13 recommendation, its verification of the uncorrected remainder carries over.

---

*End of V0.3 normative correction contract. V0.2 and V0.1 are preserved unchanged as historical review baselines. G3 implementation remains NOT AUTHORIZED until its own explicit product-owner authorization; G4/G5 remain out of scope.*
