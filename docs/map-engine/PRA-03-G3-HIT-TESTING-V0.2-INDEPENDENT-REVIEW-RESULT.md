# PRA-03 G3 Hit-Testing Design V0.2 — Second Independent Design Review Result

- Review ID: `PRA-03-G3-V0.2-DESIGN-RV2`
- Date: 2026-12-16
- Reviewer: independent second design reviewer; no participation in the V0.1/V0.2 authoring (`WP-PRA03-G3-DESIGN`, `WP-PRA03-G3-DESIGN-REVIEW-FIX-01`) or in the first-round review
- Reviewed object: PR [#125](https://github.com/luqizheng/worldview/pull/125) `PRA-03 G3 hit-testing design V0.2 — review corrections`
- **Base SHA: `fdb4d6bc12141d3ac15066f2e250c644952748aa`** (`master`, verified via GitHub API `baseRefOid`)
- **Head SHA: `eba78b5ceedc41e91d073332e2f49ef3cb7991a5`** (`design/pra-03-g3-hit-testing-contract`, verified via GitHub API `headRefOid`; local checkout HEAD verified identical)
- CI on exact head: workflow run [48950434900](https://github.com/luqizheng/worldview/actions/runs/48950434900), `windows-latest` Debug ✅ / Release ✅ (`head_sha` verified = `eba78b5c…` via API). PR state OPEN, MERGEABLE, no submitted GitHub reviews, no open review threads at audit time.
- **Verdict: FAIL (design closure not yet reached)** — V0.2 verifiably closes all six first-round findings (P1-01…P1-04, P2-01…P2-03); two **new P2 findings** (R2-01, R2-02 below) must be corrected by a documentation-only V0.3 amendment before the design can be recommended for acceptance. No P0/P1 finding. PR #125 remains OPEN. **This review does not authorize G3 implementation; G3 implementation, G4 and G5 remain NOT AUTHORIZED.**

---

## 1. Independence and method

1. This review was executed against a working tree at exactly the PR head SHA; `git diff fdb4d6bc..eba78b5c --stat` confirms the PR is **docs-only** (6 files, +1398/−0): V0.2 contract, V0.1 contract (historical), Taskbook V0.7/V0.8, FIX-01 report, `plan.md` (additions-only, 0 deleted lines — §§10.79–10.80 appended).
2. Because the diff is docs-only, the production source at the PR head is byte-identical to `master @ fdb4d6bc` for `src/` and `tests/`. Every load-bearing design claim was therefore re-verified against the **actual source files at the reviewed head**, not against the design documents' self-description. The first review's finding list was reconstructed from Taskbook V0.8 §4.2, plan.md §10.79 and the FIX-01 report (see §3 note on archival).
3. The repository-wide absence check was re-run: no hit-testing, narrow-phase, point-in-polygon, distance-to-segment or ranking code exists in `src/` or `tests/` (the only `HitTest` occurrence remains Avalonia's `MapDrawOperation.HitTest(Point) => false`, `MapDrawOperation.cs:34`). **No G3 implementation has begun.**
4. Consistent with the repo's docs-only review precedent, no build/test execution was performed; all numeric claims (N1–N9, bounds, the crossing rule) were re-derived by hand from the source and binary64 semantics, not executed.

## 2. Evidence classification used in this report

- **[V]** = verified fact — read directly from source/config/API at the reviewed head, with file:line.
- **[D]** = design-document claim (V0.1/V0.2 text), quoted or located by section.
- **[J]** = reviewer judgment (derivation, severity assessment, recommendation).
- **[U]** = unverified assumption (cannot be confirmed without execution or future source).

## 3. First-round findings — disposition re-verification

The first-round review (head `995427f8`) returned CHANGES REQUIRED with six findings. Note [V]/[J]: the first-round report itself was **not archived as a repository artifact** (unlike G2's `PRA-03-G2-INDEPENDENT-REVIEW.md`); its content is available only through Taskbook V0.8 §4.2, plan.md §10.79 and the FIX-01 delivery report. This is recorded as follow-up R2-05 (P3). Each disposition was re-verified against V0.2 text and source:

| Finding | First-round requirement | V0.2 disposition | Re-verification result |
|---|---|---|---|
| P1-01 Polygon Near distance | Distance from true stroke-extended footprint; `max(0, d_ring − w/2)`; Near iff ≤ tolerance | §2.3 | **CLOSED — PASS.** Formula verified against renderer facts: centered boundary stroke drawn on the *same* EvenOdd path as fill (`MapSceneRenderer.cs:97–113`), so the painted footprint extends w/2 beyond every ring, including the inner side of hole boundaries. Hole semantics explicit (§2.3: hole stroke band is Exact; stroke-only interiors empty); fill-only uses `d_ring`; closed intervals throughout. |
| P1-02 Candidate granularity | One candidate per `SceneContentItem`; per-element evidence retained; deterministic representative; item-level strict total order | §§2.4, 3; proof §10.3 | **CLOSED — PASS.** One-item-one-candidate plus deterministic representative selection (class → smallest footprint distance → fixed region ordinal → lowest element index; the final component is unique per evidence record within one item — for a fixed element index each region occurs at most once, so ties are impossible by construction). The §10.3 strictness argument was checked: distinct candidates ⇒ distinct Item references ⇒ distinct ItemIds (ItemId embeds the MapId/ObjectIdentityId/GeometryComponentId triple, `SceneItems.cs:81–82`; projector emits one item per geometry component, kind-major order verified `MapSceneContentProjector.cs:167–188`). Hand-constructed duplicate-ItemId snapshots are excluded by V0.1 §8.3 key 6 (contract-violation assertion), which is an acceptable documented boundary. |
| P1-03 Numerical stability | Scale-normalized evaluation; ambiguous/unrepresentable → Indeterminate; no third-party dependency | §4; instantiation §10.2 | **CLOSED — PASS.** §10.2's power-of-two pre-scaling instantiation was checked numerically: scaled coordinates ∈ [−1,1]; intermediates bounded; thresholds compared only in original map units; rescale-overflow-to-+∞ ⇒ provable "beyond every finite tolerance" ⇒ correct NoHit (T_map is guaranteed finite whenever a query runs, since +∞ tolerance is Indeterminate per §10.2 item 4 — the inference is sound). The filtered orientation predicate (2⁻⁴⁷ certified bound with ≥8× margin) is conservative, and the `BigInteger` exact fallback is BCL-only — no third-party dependency [V]. The crossing rule `sign(cross) == sign(Δy) ∧ cross ≠ 0` was re-derived independently: for Δy > 0 it is exactly `P.X < x*`; for Δy < 0 the inequality flips; `cross = 0` ⇒ not counted (strict convention). Both quoted examples (P=(3,5) counted, P=(7,5) not) verify. |
| P1-04 Frame timing claim | Withdraw the "one render tick" bound; no compositor-presentation guarantee | §5 | **CLOSED — PASS.** The withdrawn claim survives nowhere as an affirmation: §5 states the negative in every relevant clause, and the only remaining "render tick" occurrences in V0.1/V0.2 are negations or the D-3 option table. Staleness validation is correctly restated as an *identity* bound, not a temporal one. CaptureFrame is a synchronous UI-thread value copy callable from pointer events (`MapViewportBinding.cs:806–827` [V]; pointer events run on the UI thread), so A′ is implementable in the single-machine synchronous model without new machinery. |
| P2-01 Point Near distance | Measure from radius `r+w/2` when stroked, otherwise `r` | §2.1 | **CLOSED — PASS for the Near question.** `FootprintDistance = d − R` with `R = r + w/2` / `r` is measured from the true outer edge, not the center or the `RenderBounds` (RenderBounds is broad-phase-only, V0.1 §5.2 final paragraph; point margin verified `SceneItems.cs:102–108`). A **new adjacent finding R2-01** concerns the *Exact* classification inside stroke-only markers — see §4/§7; it does not reopen FIX-05's Near-distance rule. |
| P2-02 Indeterminate propagation | Any potentially relevant candidate failure ⇒ whole query Indeterminate; no masking, no partial results, no false NoHit | §4.3; §10.1 | **CLOSED — PASS.** Propagation rules 1–7 are complete and mutually consistent; `NoHit` is reachable only after every eligible candidate evaluated successfully (rule 7). The whole-frame paintability mirroring (§10.1) closes the one remaining false-NoHit channel: the renderer's whole-`Draw` AOORE catch blanks the entire frame (`MapSceneRenderer.cs:20–37` [V] — try wraps snapshot drawing; catch clears background). N5/N8 pin the rule. The window-safety direction used by the guard is exact: a box inside `cam ± MaxValue/(2·Zoom)` implies all its vertices transform without overflow because `RenderBounds ⊇` vertex AABB (margin construction `SceneItems.cs:69`) and `|(v−cam)·Zoom| ≤ MaxValue/2 ⇒ |screen| ≤ MaxValue/2 + W/2 ≤ MaxValue` (finite). Wording imprecision is recorded as R2-06 (P3) — the conservative fail-closed *use* is sound regardless. |
| P2-03 AA guard / float narrowing | Separate AA coverage, coordinate narrowing, width narrowing, hairline; remove the universal 1 px claim | §6; bounds §10.4 | **CLOSED — PASS for separation.** The four obligations are distinct in §6; the 1-px guard is scoped to broad-phase candidate-superset allowance only; hairline is explicitly outside the proof and fixture-pinned. A **new finding R2-02** corrects the *quantified* coordinate-narrowing bound in §10.4(2) — see §7. |

## 4. P1-01 … P1-04 detailed results

### P1-01 Polygon Near distance — **PASS**

- Geometric definition [D/V]: Near distance is the distance to the actual painted footprint = fill ∪ centered stroke band; outside a stroked footprint `max(0, d_ring − w/2)`; fill-only `d_ring`; inclusive threshold. This matches the renderer's actual paint (`MapSceneRenderer.cs:83–113`: one EvenOdd path per polygon element, fill `DrawPath`, then boundary stroke `DrawPath` on the same path with round-join centered stroke `:187–195`).
- Concave polygons / boundary points / degenerate geometry [V/D]: concavity needs no special rule (distance to the closed segment set + EvenOdd parity handle it); exactly-on-boundary points resolve via the boundary rule (`d_ring == 0` ⇒ Exact; V0.1 §5.4.4); rings require ≥3 distinct vertices by constructor (`SceneContentModel.cs:153–168`), the renderer's <3-vertex skip is defensive and unreachable via public construction [V, `MapSceneRenderer.cs:88–89`]; self-intersecting rings handled by parity (bowtie fixture P10 mandated); implicit closing segment included (renderer `path.Close()`, `:94`).
- Semantic ambiguity: none found. Hole-side stroke paints *into* holes [V: same path stroked], and §2.3 encodes exactly that.

### P1-02 Same-item multi-element determinism — **PASS**

- Selection rule [D]: representative evidence chain (Exact > Near → smallest distance → fixed region ordinal → lowest element index) is total and strict within one item; element/part index is excluded from cross-item ranking keys.
- Independence from traversal/hash order [V]: candidates arrive in ItemId-ordinal order from the index (`SnapshotSpatialIndex.cs:107–109`, `ImmutableArray` + `CompareOrdinal` sort — no Dictionary/HashSet ordering in the pipeline); the ranking key is a pure function; §10.3 proves reordering *evaluation* changes nothing.
- Same input + same snapshot ⇒ identical ranked result [J]: yes — every key component is a deterministic function of immutable snapshot data; fixtures mandated (V0.2 §7: two matching elements ⇒ one candidate with two evidence records; permutation invariance; equal-evidence representative selection).

### P1-03 Coordinate scale normalization and Indeterminate — **PASS**

- Spaces and units [D/V]: map space binary64 is the normative comparison space (V0.1 §5.1); Logical Pixel ↔ World Coordinate conversion is exact for the pan+uniform-zoom camera (`ViewportTransform.cs:27–99` — no rotation input exists [V]); `T_map = T_px / Zoom` with overflow ⇒ `Indeterminate (ToleranceNotRepresentable)` and underflow-to-0 ⇒ legal exact-only query (§10.2 item 4).
- Illegal/degenerate inputs [D/V]: invalid frame fields, invalid query point, transform AOORE, unsafe tolerance conversion, unsafe query bounds, candidate evaluation failure — all route to Indeterminate (§4.3 rule 6). Nothing routes an undecidable case to Miss or Near: the only "decided-as-NoHit despite overflow" path is the §10.2 item 3 rescale-overflow rule, which is *proven* (true distance > `double.MaxValue` ≥ every finite tolerance), not guessed.
- Extreme vectors N1–N9 [J]: all nine re-derived by hand — N1 (exact parity at near-MaxValue coordinates: (0,0) is inside the huge triangle), N2 (raw `B.X−A.X = 3e308` overflows ⇒ V0.1 squared-length math silently false-NoHit; scaled core computes d=5, fd=3 — the regression pin is real), N3 (scaled collapse ⇒ endpoint distance 1, fd 0.75), N4 (T_map underflow ⇒ exact-only), N5/N8 (Zoom=1e300 window ≈ ±9e5 ⇒ item B at 1e9 escapes ⇒ renderer would AOORE-blank [verified arithmetic against `ViewportTransform.cs:52–55`] ⇒ query Indeterminate, no partial results), N6 (T_map → +∞ ⇒ Indeterminate, never clamped), N7 (`BitIncrement(±MaxValue) → +∞` ⇒ `SceneBounds.FromCorners` throws [V, `SceneContentModel.cs:78–83, 38–45`]; `ScreenToWorld` itself succeeds [V]), N9 (rescale overflow ⇒ proven NoHit, companion probe finite ⇒ normal evaluation). All consistent with source and binary64 semantics.

### P1-04 Render-frame timing — **PASS**

- Snapshot identity [D/V]: one latest complete immutable `ViewportFrameInput` captured at pointer-event time via the existing single capture boundary [V, `MapViewportBinding.cs:811–827` — one atomic `Publisher.Current` read, no retention]; frame identity = (Snapshot reference, ContentIdentity, ViewportGeneration) [V: fields exist in `ViewportFrameInput.cs:22–31`; tracker monotonic from 1, `ViewportGenerationTracker.cs:11–20`].
- No unsupported assumptions [V/D]: no presented-frame guarantee, no temporal bound, anywhere. The audited absence facts hold: `Render` consumes the frame and drops it (`MapViewportControl.cs:~196–200`); the pointer readout and pan/wheel use **live** camera state (`:~236–242`, `:~288–289`); there is no frame history or present-completion callback in control/binding/draw-operation/renderer [V]; `MapDrawOperation` holds the frame only inside the compositor's draw list with no retrieval API and equality = frame value equality (`MapDrawOperation.cs:61–62`).
- Single-machine synchronous implementability [J]: yes — A′ needs no new Binding/Control state; stale-result rejection covers deferred consumption. D-3 is a confirmed binding product decision (see §8).

## 5. P2-01 … P2-03 detailed results

### P2-01 Point Near vs actual outer contour — **PASS** (new adjacent finding R2-01)

- Near distance measured from the true outer radius `R = r + w/2` / `r` [D/V]; never from the center line alone and never from `RenderBounds` (broad-phase prefilter only) [V].
- Stroke width boundary conditions: stroke present ⇔ width positive, enforced by `SceneStyle` [V, `SceneContentModel.cs:222–223`]; renderer-mirroring skip on radius conversion failure [V, `MapSceneRenderer.cs:151–152`; D, V0.1 §5.2].
- Hairline: the zero-device-width stroke model is explicitly an approximation pinned by a mandatory pixel fixture, not assumed [D, V0.1 §5.5 + V0.2 §6 item 4].
- **Adjacent gap R2-01 (new, P2):** the *Exact* footprint of a **stroke-only** point marker is misclassified; see §7.

### P2-02 Candidate failure and Indeterminate propagation — **PASS**

- A failed candidate cannot become Miss [D]: rule 3 (no silent drop → NoHit) + rule 7 (NoHit only after all successful evaluations).
- Aggregation rule [D]: any potentially relevant candidate failure ⇒ whole-query Indeterminate; successful candidates never mask; no partial selectable results (rule 2); N5 pins "A's fact exists but is never returned".
- Whole-frame channel [V/D]: the §10.1 guard mirrors the renderer's whole-frame AOORE blank [V, `MapSceneRenderer.cs:20–37`], and fires even with zero broad-phase candidates (N8) — a blank frame can never surface as NoHit.

### P2-03 AA / floating point / stroke width / hairline — **PASS on separation** (new bound correction R2-02)

- Anti-aliasing: modeled as partial pixel coverage within √2/2 device px of the analytic boundary [J: the half-diagonal argument is sound for a coverage-based blend]; used only as broad-phase allowance.
- Floating point: scale-normalized evaluation + explicit ambiguity → Indeterminate (§4.2/§10.2); ULP-scale threshold disagreements accepted as definitional closed-comparison semantics, consistent with the G2 closed-interval precedent [V, `SceneContentModel.cs:91–99`].
- Stroke width semantics: centered stroke, half-width h = w/2, round caps/joins [V, `:187–195`]; width conversion failure = renderer-mirroring skip [V, `:108–113, 125–129`].
- Hairline: `TryFromMapLength` legitimately accepts narrowed 0.0 [V, `DevicePixel.cs:69–74`] ⇒ hairline semantics explicitly outside the analytic proof and fixture-pinned [D].
- The design does **not** conflate visual pixel coverage with geometric hit semantics: pixel cross-checks verify renderer fidelity, analytic oracles verify math, neither is the other's basis [D, V0.1 §12.6].
- **R2-02 (new, P2):** §10.4(2)'s quantified coordinate-narrowing bound omits the binary32 narrowing of the coordinate path; see §7.

## 6. G3 eight design-closure requirements

| # | Requirement | Definition location | Source correspondence | Status |
|---|---|---|---|---|
| 1 | Typed Exact/Near outcomes (+ NoHit/Indeterminate) | V0.1 §4 (enums/records), V0.2 §2/§4.3 | Presentation `Scene*` conventions; no existing type conflicts [V] | **PASS** |
| 2 | Point/Line/Polygon narrow-phase semantics | V0.1 §5 + V0.2 §2 | Renderer-mirroring verified per family (`MapSceneRenderer.cs:75–172`); polygon precise; line precise; **point family has the R2-01 style-vs-rendered gap** | **PASS with R2-01 correction required** |
| 3 | Polygon EvenOdd fill rule | V0.1 §5.4.1 + V0.2 §2.3 | Per-element EvenOdd path, all rings incl. closing segment, no ring-role assumptions [V, `:83–95`; corrected ring comment `SceneContentModel.cs:174–180`] | **PASS** |
| 4 | Boundary stroke independent evaluation | V0.1 §5.4.2/§5.4.3 + V0.2 §2.3 | Fill and stroke are separate `DrawPath` calls conditioned independently [V, `:97–113`] | **PASS** |
| 5 | Logical-pixel tolerance | V0.1 §6 + V0.2 §10.2(4) | `T_map = T_px/Zoom` through the captured frame; DPI only at device boundary [V, `ViewportTransform.cs:22–26`, `DevicePixel.cs`]; D-1 = 6 logical px confirmed binding (§8 below) | **PASS** |
| 6 | Deterministic ranking | V0.2 §3 + proof §10.3 | Draw-order facts verified [V, `:60–72` projector order]; strict total order proven; equal-`Order` layer tie-break underspecified (R2-04, P3) | **PASS with R2-04 clarification** |
| 7 | Snapshot identity | V0.1 §9.5 + V0.2 §5 | Identity triple fields exist and are validated; reference-equality rule matches the accepted G2 identity semantics [V, `SnapshotSpatialIndex.cs:153–163`] | **PASS** |
| 8 | Independent analytic test oracles | V0.1 §12.1 + §11.2 isolation rule | Oracles test-side only, different crossing convention, exact dyadic arithmetic, brute-force enumeration oracle ignores the broad phase; "oracles must not call production evaluators" is explicit [D] — satisfies the requirement that oracles be independent of the implementation under test | **PASS** |

## 7. New findings (this review), by severity

### R2-01 (P2) — Point-family footprint is keyed to *style presence* rather than *actually rendered paint*

**Kind:** design defect against the contract's own normative standard (document-claim vs source-semantics conflict). **Evidence:**

- V0.2 §2.1 defines the stroked-marker footprint radius as `R = r + w/2` unconditionally and classifies `d ≤ R` as Exact.
- The renderer paints a point as: fill disk radius r iff `FillColor` present (`MapSceneRenderer.cs:155–164`); stroke circle **of the same radius r** iff `StrokeColor` present **and** `TryCreateStrokePaint` converts the width (`:166–171`, `:174–197`). For a **stroke-only** marker (fill absent — legal via public constructors: `SceneStyle(fillColor: null, …)` requires nothing more, `SceneContentModel.cs:216–228`; `ScenePointItem` requires only a positive radius, `SceneItems.cs:86–109`), the painted footprint is an **annulus [r − w/2, r + w/2]**; the inner disk `d < r − w/2` (for w < 2r) is unpainted background, yet §2.1 classifies it Exact.
- This is inconsistent with the polygon family's own treatment: V0.2 §2.3 explicitly states "stroke-only polygon interiors are empty (deep interior ⇒ no fact)" and qualifies polygon h by "**when a stroke is actually rendered**, otherwise h = 0". The point family has neither the carve-out nor the actually-rendered qualifier.
- Reachability today [V]: the M1 projector emits only the STYLE-01 palette, where `PoiPoint` is always fill+stroke (w=0.30, r=1.25 — `BuiltinNeutralSceneStyles.cs:11–17`), so **no production-reachable V1 content is affected**; width-conversion failure likewise requires extreme zoom. The defect matters because §2.1 is normative for the future implementation and the contract's stated core is mirroring the "true rendered footprint" (V0.2 §2 preamble, V0.1 §4.2).

**Impact:** an implementation faithful to §2.1 would report Exact (and region `MarkerFill`/`MarkerStrokeBand`) for unpainted interior points of stroke-only markers, and would keep `R = r + w/2` when the width conversion fails (renderer paints only the fill disk r, or nothing). No Near-distance or ranking consequence.

**Fix (documentation-only, choose one explicitly):**
1. Mirror semantics: define the stroked-marker footprint as fill disk (iff rendered) ∪ stroke annulus [r − w/2, r + w/2] (iff the width actually converts); a point inside a fill-less marker's inner hole (w < 2r) gets no Exact fact and its Near distance is measured to the annulus; or
2. Deliberate interaction-model divergence: keep the full disk `R = r + w/2` but state explicitly (as the hairline rule does) that this is an intentional interaction choice that over-covers unpainted stroke-only-marker interiors, and that `h`/`R` degrade to the fill-only value when the stroke width conversion fails (mirroring the polygon "actually rendered" qualifier).

Either way, add fixtures: stroke-only marker (hole interior, hole edge, band), and stroked-marker-with-failed-width-conversion (footprint = r). V0.1's Pt7 covers only the unstroked case.

### R2-02 (P2) — §10.4(2) coordinate-narrowing bound omits the binary32 narrowing; stated proof domain (device coordinates < 2⁴⁰) is incorrect

**Kind:** quantitative error inside a normative "proved bounds" section (V0.2 enrichment §10.4). **Evidence:**

- The renderer's vertex path is `WorldToScreen` (≤3 binary64 roundings [V, `ViewportTransform.cs:52–55`]) followed by `DevicePixel.FromLogical`: `var x = (float)(logical.X * renderScaling)` — the multiplication is binary64 but the result is **narrowed to binary32** [V, `DevicePixel.cs:14–18`; `SKPoint` is float-based]. §10.4(2) counts "≤ 4 correctly-rounded steps, each ≤ u = 2⁻⁵³ relative" and concludes deviation ≤ 2⁻¹¹ device px for device coordinates < 2⁴⁰. The binary32 step contributes up to **2⁻²⁴ relative** error, which at the stated 2⁴⁰ domain is up to **2¹⁶ ≈ 65,536 device px** — the "total < 1 device px within the stated domain" claim is false as written.
- **The operative conclusion survives** [J]: broad-phase candidate completeness only needs the bound for *candidates*, and candidates are exactly items whose `RenderBounds` overlaps the viewport tolerance region, so their vertices project to device coordinates bounded by a few × viewport size (≲ 2¹⁷ device px for any realistic surface). At 2¹⁷ the binary32 term is ≤ 2⁻⁷ ≈ 0.008 device px, so AA (√2/2) + binary64 steps + binary32 narrowing + width narrowing remain well under 1 device px. The corrected no-false-negative domain is ≈ |device coordinate| ≲ 0.29·2²⁴ ≈ 2²² device px — still far beyond any physical display.

**Impact:** none on the design decisions (the 1-device-px guard's role, the hairline exclusion, the fail-closed rule are all unaffected); but §10.4 is normative and self-describes as proved bounds — an incorrect bound cannot ship as the completeness proof's basis for the implementer.

**Fix (documentation-only):** include the binary32 coordinate-narrowing term in §10.4(2); restate the domain (e.g., "for candidate vertices, device coordinates are viewport-bounded ≲ 2¹⁷ device px, giving ≤ 2⁻⁷ device px narrowing error; the unqualified domain is ≲ 2²² device px"); keep hairline excluded as today.

### R2-03 (P3) — V0.1 §4.3 `SceneHitCandidate` record shape is not explicitly amended by V0.2 §2.4

V0.2 §1's supersession table lists §§5.2–5.5, 8.3–8.5, 9.3, 10, 12 — but not §4.3, whose single-fact record (one `Region`/`Class`/`GeometryElementIndex`) conflicts with §2.4's "candidate contains one or more immutable hit-evidence records … retains the complete evidence list". Fix: one line in V0.2 §1 (or §2.4) stating that V0.1 §4.3's candidate record is amended to carry the evidence list plus the representative evidence accessors.

### R2-04 (P3) — Equal-`Order` layer tie-break in the draw-order traversal is underspecified

The renderer's enumeration is `Layers.Where(MapGeometry).OrderBy(l => l).SelectMany(Items)` (`MapSceneRenderer.cs:60–63`) — LINQ `OrderBy` is **stable**, so equal-`Order` layers paint in snapshot layer-collection order. V0.2 §3 key 3 / V0.1 §8.2 say "higher layer.Order, then later item index in that layer" without defining inter-layer ties for equal `Order`. M1 projects a single MapGeometry layer today, and `SceneLayer` is publicly constructible (`SceneLayers.cs:27–56`). Fix: state that the ranking traversal mirrors the renderer's stable-sort enumeration (equal-`Order` layers in snapshot collection order).

### R2-05 (P3) — First-round review report is not archived as a repository artifact

The V0.1 CHANGES REQUIRED review exists only as dispositions (Taskbook V0.8 §4.2, plan.md §10.79, FIX-01 report). For audit symmetry with every prior gate (e.g., `PRA-03-G2-INDEPENDENT-REVIEW.md`), archive the first-round report (or its canonical summary) in `docs/map-engine/`. This review therefore verified the six findings through their authoritative dispositions plus the review-request text, not through the original report.

### R2-06 (P3) — §10.1 wording overstates two auxiliary claims

(a) "any vertex with |v.x − cam.x| > MaxValue/(2·Zoom) **forces** overflow" — vertices between MaxValue/(2·Zoom) and ≈ MaxValue/Zoom may still transform successfully; the guard is conservative in that direction (it treats may-fail as failed), which the same section explicitly declares ("a conservative fail-closed superset"), so the semantics are sound; the cost is possible spurious `Indeterminate` for extreme-but-renderable frames. (b) "W/2 ≤ MaxValue/4 for any representable control size" is not a true bound for W near MaxValue; the safe direction needs only W/2 ≤ MaxValue/2 (see §3 P2-02 row). Reword to "may overflow" and correct the W bound. No behavioral change.

### R2-07 (P3) — D-1/D-2/D-3 decision-state documents are now stale relative to the product owner's confirmation

V0.2 §8, Taskbook V0.8 §4.1 and plan.md §10.80 carry the three decisions as "pending product-owner confirmation". The product owner has since **explicitly confirmed them as binding** in a PR #125 comment (comment id `7647949620`, 2026-12-12T08:11:11Z): D-1 = 6 logical px; D-2 = Exact-first + Visual Stack; D-3 = A′ event-time latest-frame with no presented-frame guarantee; "This confirmation changes decision status only; it does not authorize G3 implementation." This review treats them as **approved and binding** [V]. Per document discipline (task §9), this review does not edit `plan.md` or the contract; normalization (recording the confirmation with the comment reference in V0.2 §8 / Taskbook §4.1 / a future plan.md entry) should ride the same V0.3 docs amendment as R2-01/R2-02. The contract semantics are identical either way, so this is not blocking.

## 8. G2 behavior and interface compatibility — **PASS**

- G3 consumes `SnapshotSpatialIndex` (`Query`/`QueryAll`/`GetEligibleEntries`), `SceneBounds.Overlaps` closed semantics, `ViewportQueryRegion`'s AA-guard pattern and the identity rules **as-is**; V0.1 §11.1 fixes the implementation to add new files only, with `SnapshotSpatialIndex`/`ViewportQueryRegion`/`MapSceneRenderer`/`MapViewportBinding`/`MapViewportControl` explicitly untouched. No G2-accepted behavior or interface semantics are altered by the design [V/D].
- The G2 fail-open completeness philosophy and closed-interval threshold precedent are reused, not redefined [V, `ViewportQueryRegion.cs:129–148`; `SceneContentModel.cs:91–99`].
- The §10.1 whole-frame guard is a new query-side check and does not modify index construction, eligibility rules or identity validation [D].

## 9. Scope and architecture boundaries — **PASS**

- Docs-only diff verified [V]; no production/test source, dependency, project, Renderer/Binding/Coordinator, persistence or schema change.
- No GIS dependency: the exact-arithmetic fallback uses `System.Numerics.BigInteger` (BCL) [D; third-party-free verified by the docs-only diff].
- No generalized concurrency: the design is explicitly single-machine synchronous (capture-at-event on the UI thread; §4.3 rule 3 relies on snapshot immutability + single-threaded UI); no async build/cancellation machinery [D].
- No G4 snapping, no G5 culling/renderer integration: culling absence is *mirrored* (§10.1), not introduced; sub-element selection explicitly deferred; chooser/cycling UI out of scope [D].
- The design remains a design: green-field absence of hit-testing code re-verified [V].

## 10. Consolidated finding list

| ID | Severity | Area | Status |
|---|---|---|---|
| R2-01 | **P2** | Point footprint keyed to style presence, not actually-rendered paint (stroke-only hole; width-conversion fallback) | Must fix (docs) before acceptance |
| R2-02 | **P2** | §10.4(2) narrowing bound omits binary32 term; 2⁴⁰ domain incorrect | Must fix (docs) before acceptance |
| R2-03 | P3 | V0.1 §4.3 record shape supersession not listed | Should fix in V0.3 |
| R2-04 | P3 | Equal-`Order` layer tie-break underspecified | Should fix in V0.3 |
| R2-05 | P3 | First-round report not archived | Should fix (process) |
| R2-06 | P3 | §10.1 auxiliary wording overstates ("forces overflow", "W/2 ≤ MaxValue/4") | Should fix in V0.3 |
| R2-07 | P3 | D-1/D-2/D-3 decision-state staleness vs PR-comment confirmation | Normalize in V0.3 |

No P0 or P1 finding. All seven first-round findings are verifiably closed.

## 11. Reviewer status vs. evidence

- **Verified facts [V]:** every renderer/geometry/index/frame/camera fact cited in §3–§9, the docs-only diff, CI on the exact head, the green-field absence check, the production palette, and the product-owner confirmation comment.
- **Design claims [D]:** all V0.1/V0.2/Taskbook statements quoted above; where a [D] claim depends on rasterization behavior (hairline footprint, AA coverage model), the design itself mandates fixture-pinning and this review did not execute Skia — those remain **[U]** by construction and are properly fenced by the design (§6, §12.6).
- **Reviewer derivations [J]:** N1–N9 hand-derivations, the crossing-rule derivation, the §10.3 strictness check, the R2-02 numeric analysis, severity assessments. None were machine-executed in this review.
- **Unverified assumptions [U]:** actual Skia raster behavior (deliberately fixture-pinned by the design); reachability of stroke-only point styles through *future* projectors (only the M1 projector was audited); the binary64 edge behavior of the §10.2 instantiation under an actual implementation (design-level proof only — implementation review will re-verify).

## 12. Final conclusion

**FAIL — design closure not yet reached.** V0.2 is substantially sound: all six first-round findings are genuinely closed, the renderer-mirroring core (EvenOdd per element, independent boundary stroke, capsule lines, stroke-extended points, whole-frame paintability mirroring) matches the actual source, the numerical strategy is concrete and fail-closed, the frame-timing contract makes no unsupported promise, and the scope/architecture boundaries are respected. What blocks closure is narrow and documentation-only: **R2-01** (the point family must define its footprint against actually-rendered paint, exactly as the polygon family already does) and **R2-02** (the normative §10.4 bound must include the binary32 narrowing and a corrected domain). Both fixes are small, unambiguous, and require no contract restructuring; R2-03/04/06/07 should ride the same V0.3 docs amendment.

## 13. Recommendations to the product owner

1. **Do not accept the design yet.** Request a V0.3 documentation-only correction closing R2-01 and R2-02 (and ideally R2-03/04/06/07) on this branch; a targeted re-review of just the corrections is sufficient — the rest of this review's verification carries over.
2. **PR #125 remains OPEN** and unmerged; nothing in this review authorizes merging it.
3. **D-1/D-2/D-3 are binding** per the product owner's PR comment (`7647949620`); normalization is documentation work only (R2-07).
4. **G3 implementation remains NOT AUTHORIZED**, as does G4/G5. Even after acceptance, implementation requires a separate explicit product-owner authorization per plan.md §10.77/§10.79 and Taskbook V0.8 §6.

---

*End of second independent design review result. This report changes no authoritative document; conflicts with plan.md are recorded in R2-07/R2-05 with normalization proposals, and plan.md was not modified by this review.*
