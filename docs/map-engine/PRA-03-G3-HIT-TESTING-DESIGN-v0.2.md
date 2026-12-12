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

D-2's recommended policy is **Exact-first + Visual Stack**, with the complete deterministic ordering above (decision state: pending product-owner confirmation, §8). The interaction result is a ranked list; cycling/chooser UI remains out of scope.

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

D-3's recommended policy (decision state: pending product-owner confirmation, §8) carries the following exact scope:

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

## 8. Product decisions — pending product-owner confirmation

**Decision state (normative): D-1/D-2/D-3 are carried as recommendations pending explicit product-owner confirmation.** The current review-fix instruction requires that recommendations must not be presented as approved decisions in this contract. For the record: an earlier delivery on this branch (commit `8f94fa09`, 2026-12-12) recorded D-1/D-2/D-3 as approved "in the project conversation"; that claim is retained here as historical context only and does not make the decisions binding — the product owner must confirm (or correct) the record before or during the second design review. Safe behavior while unconfirmed is unchanged and defined per row:

| ID | Recommended decision (pending confirmation) | Contract effect |
|---|---|---|
| D-1 | Default hit tolerance = **6 logical pixels (DIP)** | Query may expose an override later, but the V1 default is 6 logical px. It is not multiplied by RenderScaling. Until confirmed, tolerance remains an explicit required query parameter with no implicit default. |
| D-2 | **Exact-first + Visual Stack** | Exact candidates precede Near; then topmost family/draw-order rules in §3. Safe while unconfirmed: Exact-first (deterministic; matches screen stacking). |
| D-3 | **Accept A′ event-time latest-frame approximation** | Capture the latest complete immutable frame at pointer-event time; use it consistently; reject stale identity. No presented-frame or one-render-tick guarantee. Safe while unconfirmed: A′ — the only source-supported well-defined binding. |

The recommendation scope is limited to these product interaction policies. Neither approval nor rejection authorizes implementation, alters G4/G5, or waives independent design review.

## 9. Implementation gate and remaining decisions

G3 implementation remains **NOT AUTHORIZED** until:
1. independent second design review accepts V0.2;
2. all blocking review findings are closed;
3. the product owner separately authorizes G3 implementation.

D-1/D-2/D-3 remain pending product-owner confirmation (§8) and must be confirmed (or corrected) alongside the second design review; no other product-owner decision is required for the design itself. The exact numerical algorithm details and ambiguity policy remain engineering obligations to be resolved in implementation design/code review, not product choices.

G4 and G5 remain **NOT AUTHORIZED**. No production or test code is part of this review-fix task.

## 10. Review-fix enrichment: paintability mirroring, concrete numeric instantiation, ranking proof, quantified AA bounds and extreme-value vectors

Appended by the review-fix continuation session (2026-12-12) to satisfy the review-fix acceptance requirements ("provide concrete extreme-value test inputs and expected results", "prove the candidate ranking is a deterministic total order") and to close one whole-frame failure mode that §§4/6 do not yet cover. Sections 1–9 above remain authoritative; this section extends them without contradicting them.

### 10.1 Whole-frame paintability mirroring (extends §4.3 propagation rules)

Source fact (verified at `fdb4d6bc`, `MapSceneRenderer.cs:16–38`): the renderer's `Draw` catches `ArgumentOutOfRangeException` at the whole-frame boundary and **clears the entire background** — one untransformable vertex anywhere in the snapshot blanks the whole frame. A query that evaluated only its own candidates could then return `NoHit` (or candidates) against a blank frame. Rule added:

- `WorldToScreen(v)` raises AOORE iff `|(v.x − cam.x)·Zoom + W/2| > double.MaxValue` (y analogue symmetric; formula verified `ViewportTransform.cs:49–57, 103–110`). Since `W/2 ≤ MaxValue/4` for any representable control size, any vertex with `|v.x − cam.x| > MaxValue/(2·Zoom)` forces overflow, and every vertex inside `cam ± MaxValue/(2·Zoom)` per axis transforms safely.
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

**Proof.** (1) Each component is totally ordered: the class rank ∈ {0,1}; family priority ∈ {0,1,2}; reverse draw order = lexicographic ℤ² read from the frame's layers (finite by construction); footprint distance ∈ [0, +∞) finite — §10.2 guarantees candidates never carry NaN/±∞ (a rescale overflow produces *no fact*, not a fact with infinite distance); ItemId ordinal is the byte-wise string order (culture-invariant). (2) The lexicographic composition of total orders is a total order (standard; transitivity follows from the first differing component). (3) **Strictness:** take two distinct candidates; by §2.4 one `SceneContentItem` yields at most one candidate, so distinct candidates have distinct Item references and hence distinct ItemIds (ItemId embeds the MapId/ObjectIdentityId/GeometryComponentId identity triple; the projector emits one item per geometry component) — the final key differs, so exactly one of c₁ ≺ c₂, c₂ ≺ c₁ holds; irreflexivity is immediate. ∎ This is precisely where §2.4's granularity repair does the work: V0.1's per-element candidates could share ItemId and tie on all keys, so V0.1's key chain was a total preorder but not a strict order.

**Representative rule (§2.4) strictness.** The selection key (class rank, footprint distance, region ordinal, element index) is a lexicographic composition of total orders whose final component (element index) is unique across the item's evidence records ⇒ the representative exists and is unique; it is a pure function of (evidence values, indexes), never of evaluation order — reordering *evaluation* changes nothing; reordering *elements* changes indexes and is a content change covered by the ContentFingerprint.

### 10.4 Quantified AA-guard bounds (the "provable upper bounds" branch of the FIX-06 obligation)

§6 separates the obligations; this subsection states the bounds where proof is available:

1. **Antialias coverage:** blended pixels lie within the half-diagonal **√2/2 ≈ 0.707 device px** of the analytic boundary (a pixel square can only partially intersect the shape within that distance) — proved from the coverage model, conservative for coverage and analytic AA.
2. **Coordinate narrowing:** the renderer's vertex path is ≤ 4 correctly-rounded steps (`(v−cam)·Zoom`, `+W/2`, `×RenderScaling`), each ≤ u = 2^−53 relative ⇒ deviation ≤ ~4u·|device coordinate|. For device coordinates < 2^40 (≈ 10^12 px — beyond any physical display) the bound is ≤ **2^−11 ≈ 0.0005 device px**. Between 2^40 and MaxValue the bound degrades — outside the claimed domain (recorded limitation, not silently assumed).
3. **Stroke-width narrowing:** one binary32 narrowing ⇒ band-edge deviation ≤ 2^−24 relative ≤ **2^−13 device px** in the same domain. The underflow-to-zero hairline case is item 4.
4. **Hairline:** **not proved** — the raster footprint of a zero-width Skia stroke is fixture-pinned (§6 item 4); the 0.5/(Zoom×RenderScaling) model constant is an approximation verified by the mandatory pixel test.

Within the stated domain, effects 1–3 total **< 0.71 device px < 1 device px**: the existing ε_AA = 1/(Zoom×RenderScaling) guard is *proved* sufficient for broad-phase candidate completeness against effects 1–3, with hairline explicitly outside the proof. No universal claim beyond this domain is made (consistent with §6).

### 10.5 Extreme-value vectors N1–N9 (normative minimum; concrete inputs and expected results)

All vectors use `RenderScaling = 1`, `Width = Height = 800`, pointer at screen center unless stated (so `P_world = camera center` at Zoom 1 with camera (0,0)), and `T_px = 6` (`T_map = 6` at Zoom 1) unless stated. N1–N3 and N9 assume the §10.2 instantiation; N5/N8 assume §10.1 mirroring. Distances asserted as exact binary64 values.

| # | Input | Expected result |
|---|---|---|
| **N1** | Polygon ring `[(-1.5e308, -1.0e308), (1.5e308, -1.0e308), (0, 1.0e308)]`, fill-only; `P_world = (0, 0)` | `Exact` fill, `FootprintDistance = 0` — parity decided by the §10.2 exact predicate at near-MaxValue coordinates; the huge ring distance is computed harmlessly (fill facts need no small distance). Not Indeterminate, not a silent NoHit. |
| **N2** | Line part `[(-1.5e308, 0), (1.5e308, 0)]`, `w = 4`; `P_world = (0, 5)`; `T_map = 10` | `Near`, `FootprintDistance = 5 − 2 = 3`, boundary distance 5 — the coordinate difference `B.X − A.X = 3e308` overflows to +∞ in raw binary64, and V0.1's squared-length math would compute `t = dot/Inf = 0`, `d ≈ 1.5e308` ⇒ **silent false NoHit**; the §10.2 core decides correctly. This vector is the FIX-03 regression pin. |
| **N3** | Line part `[(5, 5), (5 + 2^−1070, 5)]`, `w = 0.5`; `P_world = (5, 6)`; `T_map = 2` | `Near`, `FootprintDistance = 1 − 0.25 = 0.75` — the segment collapses in scaled space (`L′ == 0` branch); true closest point is `(5, 5)`; collapse error bounded by the segment length (§10.2 item 2). |
| **N4** | `Zoom = 1e20`, `T_px = 1e-320` ⇒ `T_map` underflows to 0; unstroked marker `r = 1.25` at camera center; `P_world = (1e-10, 0)` | `NoHit` — exact-only query (`T_map = 0` is legal, §10.2 item 4); `d = 1e-10 > r`. Companion probe at exactly the camera center ⇒ `Exact`. |
| **N5** | `Zoom = 1e300`; point item A at `(0, 0)`; point item B at `(1e9, 0)`; pointer at center | `Indeterminate` (`RendererTransformFailure`), diagnostic names item B — B's RenderBounds escapes the transformable window `± MaxValue/(2·Zoom) ≈ ±9e5` (§10.1), so the renderer's Draw would AOORE and blank the frame. Item A's own fact exists but is **never returned** (§4.3 rule 2: no partial results). |
| **N6** | `T_px = 1e308`, `Zoom = 1e-100` ⇒ `T_map = 1e408 → +∞` | `Indeterminate` (`ToleranceNotRepresentable`) — never clamped, never treated as "everything is Near" (§10.2 item 4). |
| **N7** | `CameraX = double.MaxValue`, `Zoom = 1`; pointer at center ⇒ `P_world = (double.MaxValue, 0)` | `Indeterminate` (unrepresentable query bounds) — `P.X + lx` overflows to +∞ and `SceneBounds.FromCorners` throws (verified: `SceneContentModel.cs:36–45, 71–86`). `ScreenToWorld` itself succeeds (its output `MaxValue` is finite), isolating the region path. |
| **N8** | Same frame as N5 but pointer at `(0, 5e8)` — no broad-phase candidates at all | `Indeterminate` (`RendererTransformFailure`) — the §10.1 guard is frame-level over eligible items, so it fires even when the narrow phase would have produced nothing; a blank frame can never yield a misleading `NoHit`. |
| **N9** | Point marker `C = (1.7e308, 0)`, `r = 1.25`, stroked `w = 0.3`; `P_world = (-1.7e308, 0)` | `NoHit` — the scaled core computes `d′ = 0.94`; the rescale `d = d′·2^e` overflows to +∞, which provably means "beyond every finite threshold" (§10.2 item 3) — correct NoHit, **not** Indeterminate. Companion probe `P_world = (1.7e308 − 1e300, 0)` ⇒ `d = 1e300` finite ⇒ `NoHit` with no failure (near-extreme coordinates evaluate normally). |

Additional required properties across N1–N9: no `SceneHitCandidate` field may carry NaN/±∞; every `Indeterminate` carries its diagnostic collection; N2/N5/N8 fail loudly under any regression toward unscaled or candidates-only mirroring.

---

*End of V0.2 normative correction contract. V0.1 is preserved unchanged as historical evidence.*
