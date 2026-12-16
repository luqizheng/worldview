# PRA-03 G3 Design V0.3 — Targeted Independent Re-Review Result (corrections only)

- Review ID: `PRA-03-G3-V0.3-DESIGN-RV3-TARGETED`
- Date: 2026-12-16
- Reviewer: independent targeted re-reviewer; no participation in the V0.1/V0.2/V0.3 authoring, in the first/second-round reviews, or in the V0.3 correction delivery
- Scope: exactly the V0.3 corrections, per the second review's §13 recommendation and Taskbook V0.9 §5.2. The second review's verification of the uncorrected remainder carries over and was not re-litigated.
- Reviewed object: PR [#125](https://github.com/luqizheng/worldview/pull/125) at its current head — the V0.3 design contract, the V0.3 correction report, Taskbook V0.9, plan.md §10.81, and the renderer/geometry/device-pixel production source the corrections cite.
- **Verdict: PASS — targeted re-review ACCEPTED.** Both blocking P2 corrections (R2-01, R2-02) are independently verified closed; the N2/N5/N9 errata are independently recomputed and correct; all five P3 items are closed; D-1/D-2/D-3 normalization is faithful. Four **new P3 findings** (N-01…N-04, §8 below) are recorded — none is blocking, none affects any query-level behavior. **This review does not authorize G3 implementation, G4, G5, or merging PR #125** (see §10).

---

## 1. Review baseline (all values re-fetched from the remote at audit time; none taken from the task description)

| Item | Verified value | Evidence |
|---|---|---|
| PR #125 state | OPEN, MERGEABLE, title "PRA-03 G3 hit-testing design V0.2 — review corrections" | GitHub API `pr view 125` |
| PR #125 head SHA | **`0af02c8b942e5c92b79fb11c0c8ced1e92f2a35b`** | GitHub API `headRefOid`; local branch in sync (`origin/design/pra-03-g3-hit-testing-contract`) |
| PR #125 base SHA | **`fdb4d6bc12141d3ac15066f2e250c644952748aa`** (`master`) | GitHub API `baseRefOid` |
| Branch | `design/pra-03-g3-hit-testing-contract` → `master` | GitHub API + local `git status -sb` |
| Commits after the V0.3 delivery | **None.** PR head = report commit `0af02c8b` (parent `da3f2dfb`, the V0.3 docs delivery; grandparent `9f27289b`, the RV2 report). The review object is exactly the two V0.3 commits. | `git log` of the PR commits |
| CI on the exact head | **pass** — workflow run [49712811551](https://github.com/luqizheng/worldview/actions/runs/49712811551), `.NET CI`, `windows-latest` Debug ✅ / Release ✅; run `head_sha` verified = `0af02c8b…` via API | GitHub API `actions/runs/49712811551` |
| V0.3 design document | `docs/map-engine/PRA-03-G3-HIT-TESTING-DESIGN-v0.3.md` — status "READY FOR TARGETED RE-REVIEW (V0.3 corrections only)", 373 lines, head `0af02c8b` | file read at head |
| Taskbook version | `PRA-03-IMPLEMENTATION-TASKBOOK-v0.9.md` (155 lines) — V0.8 preserved | file read at head |
| V0.3 correction report | `PRA-03-G3-V0.3-CORRECTION-REPORT.md` committed as **`0af02c8b`**; docs delivery commit **`da3f2dfb`** (4 files, +594/−0: V0.3 contract 373, Taskbook V0.9 155, first-review summary 45, plan.md +21) | `git diff --stat 9f27289b..da3f2dfb`; `git diff --name-only da3f2dfb..0af02c8b` |
| Docs-only boundary | **Verified.** `git diff fdb4d6bc..0af02c8b -- WorldView/` is empty — no `src/`/`tests/` change anywhere on the PR; `git diff eba78b5c..0af02c8b` on V0.1/V0.2/V0.8 is empty — all three preserved byte-for-byte, as claimed | git |
| Production source audited | `MapSceneRenderer.cs`, `DevicePixel.cs`, `ViewportTransform.cs`, `SceneContentModel.cs`, `SceneItems.cs`, `SceneLayers.cs`, `BuiltinNeutralSceneStyles.cs`, `SnapshotSpatialIndex.cs`, `ViewportQueryRegion.cs` — byte-identical to `master @ fdb4d6bc` (docs-only PR) | git + file reads |

Evidence classification (same convention as RV2): **[V]** verified from source/API/file at the audited head with file:line; **[D]** design-document claim; **[J]** reviewer derivation/computation; **[U]** unverified without execution. All numeric claims below were recomputed independently (IEEE-754 binary64/binary32 semantics; derivations shown); none was copied from the V0.3 text.

---

## 2. R2-01 — Point footprint keyed to actually-rendered paint — **PASS**

### 2.1 Renderer facts re-verified from source (independent of the design text)

[V] `MapSceneRenderer.cs:144–172` (`DrawPointItem`), at the audited head:

- **151–152:** `if (!TryToDeviceLength(item.Style.MarkerRadius, …)) return;` — radius conversion failure skips the **whole item** (no paint at all).
- **155–164:** fill disc `canvas.DrawCircle(center, radius, fill)` iff `item.Style.FillColor is { }` — `radius` is the converted marker radius; the fill has no width path.
- **166–171:** stroke circle `canvas.DrawCircle(center, radius, stroke)` iff `StrokeColor is { }` **and** `TryCreateStrokePaint(strokeColor, item.Style.StrokeWidth, …)` succeeds (174–197; the width conversion is `:181–185`). Same center, same radius r ⇒ painted stroke footprint = annulus **[r − w/2, r + w/2]**; round cap/join do not affect a full circle.
- **205–206:** `TryToDeviceLength` = `DevicePixel.TryFromMapLength` [V, `DevicePixel.cs:53–75`] — accepts a narrowed 0.0 (`:69–73`; 0.0 is finite), rejects non-finite/overflowing values.

[V] Style reachability, re-derived from the public constructors:

- `SceneStyle` ctor (`SceneContentModel.cs:216–228`) enforces exactly: `strokeWidth` finite ≥ 0, `markerRadius` finite ≥ 0, and `(strokeColor is null) != (strokeWidth == 0)` — i.e. **stroke present ⇔ width positive**. `FillColor` is unconstrained. Legal field combinations: fill-only, stroke-only, fill+stroke, no-paint.
- `ScenePointItem` (`SceneItems.cs:86–109`) requires only `MarkerRadius > 0` (`:105–106`); it imposes **no** fill/stroke requirement. So all four field combinations are publicly constructible for points; the M1 projector emits only fill+stroke (`BuiltinNeutralSceneStyles.cs:10–17`, PoiPoint w = 0.30, r = 1.25) [V], and V0.3 §2.1 is correctly declared normative for every publicly constructible style, not only M1-reachable ones.

### 2.2 The eight required questions

1. **fill-only vs actual painted area — PASS.** Painted set = disc of radius r; V0.3 §2.1 row 1 (R = r) matches `:155–164` exactly. The renderer's fill is a single `DrawCircle` — no other paint exists for a fill-only point.
2. **stroke-only uses the actual annulus — PASS.** V0.3 §2.1 row 2: annulus [max(0, r−w/2), r+w/2]. A centered stroke of width w on a circle of radius r covers radii [r − w/2, r + w/2] (Skia centered stroke; verified model, `:187–195` StrokeWidth + centered semantics). The analytic footprint uses **map-space** r and w — the device-narrowing deviation is a separate, quantified concern (§10.4 / R2-02, §3 below), not a footprint-definition concern.
3. **stroke-only inner disk non-Exact — PASS.** V0.3 §2.1: Exact ⇔ a ≤ d ≤ b (closed); the unpainted inner disk d < a is explicitly **not Exact**; inner-side Near iff 0 < a − d ≤ T with `FootprintDistance = a − d`. This is the exact fix RV2 required (option 1, mirror semantics, chosen explicitly — V0.3 §11).
4. **fill+stroke union — PASS.** Fill disc r ∪ annulus [r−w/2, r+w/2]: the annulus inner edge r−w/2 < r (w > 0), so the union is the closed disc of radius max(r, r+w/2) = **r+w/2** — V0.3 §2.1 row 3. Correct set union; no gap between fill disc and annulus.
5. **w ≥ 2r — PASS.** a = max(0, r−w/2) = 0 ⇒ the annulus degenerates to the closed disc [0, r+w/2]; V0.3 §2.1 states the center (d = 0) is Exact by the closed-interval convention, consistent with the contract's closed-comparison precedent [V, `SceneContentModel.cs:91–99`]. Also the correct Skia model: an inward offset beyond the center collapses the inner contour, painting a full disc.
6. **width-conversion failure mirrors the renderer fallback — PASS.** Rows 4–5 of V0.3 §2.1: fill+stroke with failed width ⇒ footprint = fill disc r (renderer skips only the stroke paint, `:166–171` guarded by `TryCreateStrokePaint`); stroke-only with failed width ⇒ nothing painted ⇒ **no candidate**. The radius-conversion precondition row (whole-item skip ⇒ no candidate, `:151–152`) is also stated. All fallbacks are mirrored, not idealized, exactly as the fix requires.
7. **No missing legal style combination — PASS.** Exhaustive enumeration [J]: the `SceneStyle` invariant (stroke ⇔ w > 0) makes zero-width-with-stroke impossible, leaving exactly six reachable point paint states: fill-only / stroke-only converted / fill+stroke converted / fill+stroke width-failed / stroke-only width-failed / no-paint — precisely V0.3 §2.1's six rows (with the w ≥ 2r degenerate case handled inside row 2's classification). I found no reachable combination the table misses.
8. **Style field present but area not painted — PASS.** Two such cases exist and both are handled: stroke field present + width conversion fails (row 5 ⇒ no candidate, matching `:166–171`), and the hairline narrowing (width converts to device 0.0 — the renderer *does* paint a hairline ring; V0.3 §2.1 fences it to the §6 item 4 / §10.4 item 4 fixture-pinned model, correctly not treating it as the analytic annulus). Fill presence never paints nothing except through the whole-item radius skip, which the precondition row covers.

### 2.3 Edge cases and closed-interval consistency

- **Zero radius:** not constructible for points (`SceneItems.cs:105–106` requires > 0) — N/A; the precondition row's radius-conversion language remains correct for the conversion of any legal radius.
- **Tiny positive radius / radius narrowing to device 0.0:** `TryFromMapLength` legitimately accepts narrowed 0.0 (`DevicePixel.cs:69–73`), so a legal tiny-radius point paints a degenerate disc. The analytic footprint stays the map-space disc of radius r; the device-space deviation is ≤ the true device radius itself (< 2⁻¹⁴⁹ device px before underflow) — quantitatively negligible against the √2/2 allowance, but note V0.3 §2.1 fences **stroke-width** underflow (hairline) explicitly while the analogous **radius** underflow is not named. Recorded as new finding **N-04** (P3, §8); no classification is affected.
- **Zero width:** stroke absent by the `SceneStyle` invariant (w = 0 ⇔ no stroke color) ⇒ row 1/row 6 semantics — consistent.
- **Huge stroke width:** if `TryFromMapLength` fails (e.g. w = 1e300 ⇒ scaledLength > float.MaxValue, `DevicePixel.cs:66–67`) ⇒ fallback rows; if it converts, the band/disc classification follows b = r + w/2 — consistent with a genuinely huge painted disc; `RenderBounds` margin = r + w/2 (`SceneItems.cs:107`) keeps the broad phase aligned.
- **Closed intervals:** Exact edges inclusive on both annulus edges and both disc edges; Near windows (R, R+T], (a−T, a), (b, b+T] exclude the Exact boundary by the strict `0 <` conditions — no double classification at d = a or d = b; consistent with the G2 closed-interval precedent [V, `SceneContentModel.cs:91–99`].
- **Fixture arithmetic re-derived [J]:** r = 1.25, w = 0.5 ⇒ annulus [1.25−0.25, 1.25+0.25] = [1.0, 1.5]; hole probe d = 0.75 ⇒ inner distance 1.0 − 0.75 = 0.25; stroke-only w = 3 ⇒ a = max(0, 1.25−1.5) = 0, b = 2.75 ⇒ disc [0, 2.75]. All match V0.3 §7. The fixture bullet's independence requirement (expectations from §12.1 exact-geometry oracles, never from the production evaluator) is normative in V0.3 §7 [D], satisfying the oracle-independence obligation for the new fixtures.
- **Region semantics:** `MarkerStrokeBand` for all stroke-only evidence (including d < r) with V0.1 §4.3's enum comments declared non-authoritative — verified against V0.1 §4.3's comments ("MarkerStrokeBand, // Point: r < d <= r + strokeWidth/2"), which indeed describe the fill+stroke geometry only; the override is explicit and does not change distance or ranking.

**R2-01 conclusion: CLOSED — PASS.** Every claim was re-derived from the renderer/geometry source at the audited head; none relies on the correction report's self-description.

---

## 3. R2-02 — binary32 error budget and corrected domains — **PASS** (two new P3 notes, §8)

### 3.1 Source-verified error path

[V] The vertex path is exactly as V0.3 §10.4 states:

- `WorldToScreen` (`ViewportTransform.cs:52–55`): `(W/2) + (world.X − cam.X) × Zoom` — one subtraction, one multiplication, one addition. `W/2` is a power-of-two division (exact in binary64 for all normal W) ⇒ **three** correctly-rounded binary64 steps, each with relative error ≤ u₆₄ = 2⁻⁵³. The result is checked finite (`:55`, `EnsureFinite` ⇒ AOORE).
- `DevicePixel.FromLogical` (`DevicePixel.cs:14–15`): `(float)(logical.X * renderScaling)` — a **fourth** correctly-rounded binary64 multiplication followed by a **binary32 narrowing** (relative error ≤ u₃₂ = 2⁻²⁴ for normal-range results); non-finite float results throw AOORE (`:16–17`).

### 3.2 Independent recomputation of the budget [J]

- Composed binary64 relative error over 4 correctly-rounded steps: (1+u₆₄)⁴ − 1 ≈ 4u₆₄ + O(u₆₄²) with 4u₆₄ = 2⁻⁵¹ ≈ 4.4409×10⁻¹⁶ — verified.
- Total coordinate relative error ≤ 4u₆₄ + u₃₂ (+ a cross term 4u₆₄·u₃₂ ≈ 2⁻⁷⁵, negligible); 4u₆₄/u₃₂ = 2⁻²⁷ ≈ 7.45×10⁻⁹ ⇒ the bound is **binary32-dominated**, total ≈ 2⁻²⁴·|c| — verified.
- **Width path** (`DevicePixel.TryFromMapLength:53–75`): two binary64 multiplications (u₆₄ each) + one binary32 narrowing (2⁻²⁴) ⇒ ≤ 2⁻²⁴·w device px — verified. Note [J]: each painted band edge moves by only **half** the width error (edges at r̃ ∓ w̃/2), so the budget's 2⁻²⁴·w term is conservative by ~2× for the polygon/line families. For the **point** family the same path converts the **marker radius**, contributing an analogous ≤ 2⁻²⁴·r disc-edge term that the budget line does not name — new finding **N-02** (P3, §8).
- **Domain A arithmetic:** slack = 1 − √2/2 − 2⁻²⁴·2¹¹ = 1 − 0.70710678118654752 − 0.0001220703125 = **0.2927711485009524** (document prints 0.292771 — the √2/2 and 2⁻¹³ substitutes are rounded in the conservative directions) ⇒ |c| < 0.2927711485 × 2²⁴ = **4,911,884.8 ≈ 4.91×10⁶ ≈ 2^22.23 device px** — matches V0.3 §10.4 Domain A exactly.
- **Domain B arithmetic:** total = √2/2 + 2⁻²⁴·2¹⁷ + 2⁻²⁴·2¹⁷ + 4u₆₄·2¹⁷ = 0.70710678119 + 0.0078125 + 0.0078125 + 5.8208×10⁻¹¹ = **0.72273178 < 1 device px** — matches V0.3's "≈ 0.723 < 1". 2⁻²⁴·2¹⁷ = 2⁻⁷ and 4u₆₄·2¹⁷ = 2⁻³⁴ both verified exact.
- **2⁻²⁴ applicability:** holds for binary32 normal-range values; subnormal outputs carry absolute error ≤ 2⁻¹⁴⁹ (negligible); values beyond float range raise AOORE (`DevicePixel.cs:16–17`) — §10.1 territory. Within Domains A/B all budget participants are normal-range. Units: |c| and w are both device px — consistent.

### 3.3 Domain soundness — one hidden premise found (new finding N-01)

[J] Per-step IEEE-754 correct rounding bounds each step's error **relative to that step's own exact result**; it does **not** prevent propagation of a large absolute error through a later cancellation. In `W/2 + (v−cam)·Zoom`, the multiplication step's absolute error is ≤ u₆₄·|δ·Zoom|, and if the addition cancels catastrophically (operands ≫ result), the coordinate error is proportional to the **operand magnitude**, not to |c|.

- **Domain B is robust:** |c| ≤ 2¹⁷ and a ≤ 2¹⁵-device-px surface at RenderScaling ≤ 4 ⇒ logical W ≤ 2¹³ ⇒ operands |δ·Zoom| ≤ |c| + W/2 ≲ 2¹⁸, so the propagated absolute error is ≤ 4u₆₄·2¹⁸ = 2⁻³³ ≈ 1.2×10⁻¹⁰ device px — negligible; the budget and its < 1 px conclusion hold **without** any extra premise. Domain B PASS.
- **Domain A carries a hidden premise:** it constrains only |c| ≤ 2²² and w ≤ 2¹¹, and its derivation treats the binary64 contribution as 4u₆₄·|c|. Counterexample [J]: W = 1e308 (legal — `frame.Width` is validated only finite > 0, `MapSceneRenderer.cs:47–49`), cam = 0, Zoom = 1, vertex x = −5e307 ⇒ δ·Zoom ≈ −5e307, exact screen |c| ≈ 0 (inside Domain A by the |c| criterion), yet the multiplication step's absolute error alone is ≤ 2⁻⁵³ × 5e307 ≈ **5.55×10²⁹¹ device px** — the stated budget `(4u₆₄+2⁻²⁴)·|c|` is not an upper bound there. Recorded as **N-01** (P3, §8). No query-level consequence (see §3.4); the recorded limitation's trigger ("vertices projecting beyond Domain A", keyed on |c|) does not catch this small-|c| huge-operand regime.
- **Printed-inequality erratum:** §10.4's "the binary64 contribution at this magnitude is 4u₆₄·2²²·² < 2⁻³⁰" is false — 4u₆₄ × 4.91×10⁶ = **2.18×10⁻⁹ = 2⁻²⁸·⁸** > 2⁻³⁰ = 9.31×10⁻¹⁰. The negligibility conclusion is unaffected (2.18×10⁻⁹ ≪ 0.2928 slack). Recorded as **N-03** (P3, §8).

### 3.4 Operational consequence analysis (why N-01/N-02 are not blocking)

[J] The hit semantics are **analytic and map-space** (V0.3 §2/§4): Exact/Near/Miss are decided from map-space geometry; device values never gate a classification. The broad phase is map-space-exact: any Exact/Near point lies within footprint + T ⊆ `RenderBounds` + T (`RenderBounds ⊇` geometry bounds + stroke margin, `SceneItems.cs:69` with `BitIncrement` margins, `SceneContentModel.cs:71–83`), so the candidate set cannot produce a false NoHit regardless of device-space deviation. §10.4's quantitative role is to justify the ε_AA guard's adequacy for the raster-vs-analytic correspondence — a fidelity property, explicitly not a claim that analytic footprint = raster coverage (V0.3 §6 item 1). Consequently the Domain A cancellation gap and the radius-term omission cannot produce a wrong Exact/Near/Miss/NoHit; they only narrow where the §10.4 *proof* is valid. §6's generic fail-closed rule ("if float narrowing error cannot be bounded for an input … never silently return NoHit") governs both regimes normatively. Both findings are documentation-precision items (P3), matching the repo's precedent that P3s do not block.

**R2-02 conclusion: CLOSED — PASS.** The binary32 omission (the actual R2-02 defect) is correctly fixed with a verified derivation; the 2⁴⁰ claim is withdrawn with its refutation stated; both domains' arithmetic verified; the beyond-Domain-A fail-closed limitation and mandated fixture are present. N-01/N-02/N-03 are recorded as P3 follow-ups.

---

## 4. N2/N5/N9 errata — independent recomputation — **PASS** (all three)

### 4.1 N2 — mechanism correction (NaN propagation) — verified

[J] Raw binary64, line part A = (−1.5e308, 0), B = (1.5e308, 0), P = (0, 5), w = 4, T = 10:

- `B.X − A.X` = 3×10³⁰⁸ > double.MaxValue = 1.7976931348623157×10³⁰⁸ ⇒ **+∞** (recomputed).
- `dot(P−A, B−A)` = 1.5e308 × (+∞) + 5 × 0 = **+∞** — the dot product itself overflows; it is *not* a finite dividend.
- denominator = (+∞)² = +∞ ⇒ `t = +∞/+∞ = ` **NaN**. (V0.2's "t = dot/Inf = 0, d ≈ 1.5e308" is indeed wrong: the numerator is not finite, so the quotient is NaN, not 0. The former explanation is unsalvageable; the erratum is correct.)
- Every threshold comparison against NaN is false ⇒ V0.1's raw math yields a **silent false NoHit** — the NaN-propagation mechanism V0.3 now prints. Confirmed.
- Scaled core (§10.2): M = 1.5e308 ⇒ e = Ilogb(1.5e308)+1 = **1024**; scaled A′ = (−0.83460, 0), B′ = (0.83460, 0), P′ = (0, 2.7813×10⁻³⁰⁸); t = clamp(0.5) = **0.5**; d′ = 2.7813423231340017×10⁻³⁰⁸; rescale d = d′·2¹⁰²⁴ = **5.0** (exact) ⇒ FootprintDistance = 5 − 2 = **3.0** ≤ T = 10 ⇒ `Near`, boundary distance 5. **Matches V0.3 §10.5 N2 exactly; expected result unchanged.** ✓

### 4.2 N5 — window constant correction — verified

[J] Transformable window = MaxValue/(2·Zoom) = 1.7976931348623157e308 / (2×1e300) = **8.988466×10⁷ ≈ 8.99×10⁷** (V0.2's "≈ ±9e5" was 100× too small — recomputed). Item B at 1e9 > 8.99e7 ⇒ `RenderBounds` escapes the window ⇒ §10.1 guard fires ⇒ `Indeterminate (RendererTransformFailure)` naming B; item A at (0,0) transforms fine (screen 400), so its fact exists but must never be returned (§4.3 rule 2). Renderer AOORE confirmed independently: B's screen.x = 400 + 1e9×1e300 = 400 + 1e1309 ≫ MaxValue ⇒ `WorldToScreen` `EnsureFinite` throws ⇒ `Draw`'s catch blanks the frame (`MapSceneRenderer.cs:32–37`). Even under the old wrong 9e5 constant, 1e9 > 9e5 ⇒ same outcome — **expected result unchanged**, exactly as the erratum states. Cross-check for other dependencies of the window constant [V]: the only other statements of the window are symbolic (`cam ± MaxValue/(2·Zoom)` in §10.1) or by reference (N8 = "same frame as N5"); no other printed constant depends on it. ✓

### 4.3 N9 — scaled-distance correction — verified

[J] C = (1.7e308, 0), r = 1.25, w = 0.3 (footprint radius 1.4), P = (−1.7e308, 0):

- M = 1.7e308; 2¹⁰²³ ≈ 8.988×10³⁰⁷ ≤ M < 2¹⁰²⁴ ⇒ Ilogb = 1023 ⇒ **e = 1024** (recomputed).
- Scaled coordinates: ±ldexp(1.7e308, −1024) = **±0.9456563898655606** (V0.3 prints "±0.9456" ✓).
- Scaled distance d′ = 2 × 0.9456563898655606 = **1.891312779731121 ≈ 1.89** (V0.2's "d′ = 0.94" was one scaled coordinate magnitude, not the distance — erratum correct).
- Rescale: true map distance = 3.4e308 > MaxValue ⇒ **unrepresentable**; ldexp(1.8913, 1024) exceeds the binary64 range (raises the overflow condition ⇒ +∞) — **overflow confirmed by execution of the scaling itself**. §10.2 item 3: rescale overflow ⇒ true distance exceeds double.MaxValue ≥ every finite tolerance ⇒ "no fact" ⇒ **NoHit, not Indeterminate** — the vector's intended rule.
- Refutation of the old value confirmed: ldexp(0.94, 1024) = **1.689832×10³⁰⁸ < MaxValue** — with d′ = 0.94 the rescale would **not** overflow, so the vector would no longer exercise its own overflow rule (it would classify by ordinary threshold comparison, d = 1.69e308 > 7.4 ⇒ NoHit by a different path). The erratum is **required** for the vector to demonstrate the rule it pins; the final expected result (NoHit) is unchanged either way. ✓
- Companion probe: P = (1.7e308 − 1e300, 0) ⇒ d = 1e300 finite; scaled d′ = ldexp(1e300, −1024) = 5.562685×10⁻⁹, rescale back = 1e300 exactly (finite, no overflow) ⇒ ordinary evaluation ⇒ NoHit with no failure. **Matches V0.3 §10.5 N9.** ✓

**Errata conclusion:** all three corrections are mathematically right; all three only fix printed intermediates; every §10.5 expected result is unchanged and independently re-derived. ✓

---

## 5. P3 items R2-03…R2-07 — disposition verification — **all PASS**

| Item | Verification (independent) | Result |
|---|---|---|
| **R2-03** — V0.1 §4.3 record-shape supersession | [V] V0.1 §4.3 does define the single-fact `SceneHitCandidate` (one Region/Class/GeometryElementIndex; region enum comments describe fill+stroke geometry only — lines 177–207 of the V0.1 contract). V0.3 §1 Table 1 adds the §4.3 row (single-fact record superseded by §2.4's one-candidate-per-item record with the complete evidence list plus representative accessors; `SceneHitTestResult` envelope unchanged), and V0.3 §2.4 restates it normatively ("Record-shape amendment (R2-03)"). Version relations are defined bidirectionally (§1 Tables 1–2 + §11). | **PASS** |
| **R2-04** — equal-`Order` tie-break | [V] Renderer enumeration `Layers.Where(MapGeometry).OrderBy(l => l).SelectMany(Items)` (`MapSceneRenderer.cs:60–63`); LINQ `OrderBy` is a stable sort ⇒ equal-`Order` layers paint in snapshot collection order. [J] Sequential `foreach` painting ⇒ later-collected paints later ⇒ topmost ⇒ ranks higher under §3 key 3 — consistent with D-2's reverse-paint-order principle. V0.3 §3 states exactly this rule and marks it normative for multi-layer snapshots (M1 has one layer; `SceneLayer` publicly constructible — verified, `SceneLayers.cs:27–51`). §10.3's ℤ² determinism now cites the same rule. | **PASS** |
| **R2-05** — first-round archival | [V] `PRA-03-G3-HIT-TESTING-V0.1-FIRST-REVIEW-SUMMARY.md` exists (45 lines, committed in `da3f2dfb`); it explicitly states the original reviewer-authored text was never committed (provenance section), labels itself "not the reviewer's original text", lists the authoritative disposition sources in order (Taskbook V0.8 §4.2, plan §10.79, FIX-01 report §2), preserves the FIX-01…FIX-06 ↔ P1-01…P2-03 cross-mapping, and defines the supersession rule if the original ever surfaces. Provenance is honest and complete; RV2 records the same absence fact. | **PASS** |
| **R2-06** — §10.1 wording | [V] V0.3 §10.1 now reads "may overflow", states offsets up to ≈ MaxValue/Zoom can still transform successfully, declares the window a "conservative fail-closed superset, not an equivalence (spurious Indeterminate possible; nothing missed)", and states "W is finite, so W/2 ≤ MaxValue/2" with the chain \|screen.x\| ≤ MaxValue/2 + W/2 ≤ MaxValue. [J] Math verified: W finite ⇒ W ≤ MaxValue ⇒ W/2 ≤ MaxValue/2; the safety chain is correct; a vertex at \|v.x−cam.x\| ≤ MaxValue/(2·Zoom) indeed always transforms (|offset·Zoom| ≤ MaxValue/2, and the sum with +W/2 stays ≤ MaxValue); vertices outside the window may still transform (e.g. offset·Zoom = −(MaxValue − W/2)) — "may, not forces" is the correct direction. No live document retains the old wording outside the errata tables describing the correction. | **PASS** |
| **R2-07** — decision-state normalization | Verified in §6 below (fetched from the GitHub API, compared word-for-word). | **PASS** |

---

## 6. D-1/D-2/D-3 consistency — **PASS**

[V] The confirming record was fetched fresh from the GitHub API during this review: **issue comment id `7647949620`, author `luqizheng`, created 2026-12-12T08:11:11Z**, on PR #125. Exact content: D-1 = **6 logical px**; D-2 = **Exact-first + Visual Stack**; D-3 = capture the latest complete immutable frame at pointer-event time, **no guarantee** it is the frame last presented by the compositor; verbatim: *"These are approved and binding product decisions, not pending recommendations. This confirmation changes decision status only; it does not authorize G3 implementation. G3 implementation remains NOT AUTHORIZED pending independent second design review and a separate explicit implementation authorization. G4 and G5 remain NOT AUTHORIZED."*

Cross-document consistency, all verified at head `0af02c8b`:

| Location | Comment cited | Decision values | Status | Content altered? |
|---|---|---|---|---|
| V0.3 §8 (lines 259–271) | `7647949620`, 2026-12-12T08:11:11Z; quote **word-for-word identical** to the API body | D-1 = 6 logical px, not multiplied by RenderScaling, override may come later; D-2 = Exact-first + Visual Stack with §3 ordering; D-3 = A′ event-time, no presented-frame guarantee | **confirmed binding** (normative) | No — table values match V0.2 §8's recommendation values exactly |
| Taskbook V0.9 §4.1 (lines 59–69) | same id/timestamp; same verbatim quote | same three values | **confirmed binding** | No |
| plan.md §10.81 (line 1846 ff.) | same id/timestamp; same values; same quoted clauses | same three values | **binding**, superseding §10.80's pending state per the newest-entry ledger convention; §10.79/§10.80 retained verbatim | No |
| V0.2 §8 / Taskbook V0.8 §4.1 / §10.80 | historical | same values | pending (preserved verbatim as history) | n/a |

Additional checks [V/J]:

- The only remaining "pending" occurrences in the live normative documents are inside the verbatim comment quote ("not pending recommendations") and the historical notes describing what was superseded — no live normative text carries the pending state.
- §3/§5/§9 status phrases in V0.3 ("confirmed binding by the product owner, 2026-12-12, §8") are consistent; V0.3 §9's gate list (targeted re-review acceptance + separate product-owner authorization) matches Taskbook V0.9 §5.2/§6/§7 and plan §10.81's gate status.
- The decision **content** is byte-equal across V0.2 §8's recommendation table and V0.3 §8's binding table (same six logical px / Exact-first + Visual Stack / A′ semantics and scope limitations) — only the status moved pending → binding, exactly as the comment permits ("changes decision status only").

**D-1/D-2/D-3 conclusion: consistent and faithful; binding state correctly normalized; no decision content modified.** ✓

---

## 7. Overall design consistency — **PASS**

| Check | Result |
|---|---|
| G2 interface compatibility | **PASS** [V]. V0.3 changes no G2-accepted semantics: `SnapshotSpatialIndex` binding/identity rules (`SnapshotSpatialIndex.cs:150–166` — reference equality + ContentIdentity, throw on mismatch) and `SceneBounds.Overlaps` closed-interval semantics (`SceneContentModel.cs:91–99`) are consumed as-is; the §10.1 guard is a new query-side check over eligible items and does not touch index construction or eligibility. The PR is docs-only — no source anywhere is modified. |
| Exact/Near/Miss/Indeterminate definitions | **PASS** [J]. Closed intervals everywhere (§2 preamble; §2.1 annulus/disc edges; §2.2/§2.3 unchanged); Indeterminate remains the only failure outcome (§4.3 rules 1–7 unchanged by V0.3); NoHit reachable only after all eligible candidates evaluate successfully. The new annulus semantics introduce no new status and no new ambiguity. |
| Ranking determinism | **PASS** [V/J]. §3 keys unchanged except the equal-`Order` rule (R2-04, verified against the stable sort); §10.3's strict-total-order proof extends: the ℤ² draw-order component is deterministic under the stated collection-order rule; the ItemId final-key strictness argument is unchanged and matches the source (`ItemId` embeds the identity triple, `SceneItems.cs:81–82`; ordinal sort in the index, `SnapshotSpatialIndex.cs:107–109`). |
| Snapshot identity semantics | **PASS** [V]. V0.3 changes nothing in §5/§9.5/§10.3's identity treatment; frame identity triple fields and stale rejection are as verified by RV2. |
| Test-oracle independence | **PASS** [D]. The new §7 fixtures carry the explicit normative rule "every expectation is computed by the §12.1 independent exact-geometry oracles — never by calling the production hit evaluator"; consistent with V0.1 §11.2/§12.1's isolation rule. |
| Version relations V0.1/V0.2/V0.3 | **PASS** [V]. V0.1, V0.2 and Taskbook V0.8 are byte-identical to their pre-V0.3 state (`git diff eba78b5c..0af02c8b` on those files empty); §1 Tables 1–2 + §11 define precedence unambiguously in both directions; Taskbook V0.9 §1 states V0.9 supersedes V0.8 for current planning only. No ambiguity found. |
| Design-stage vs implementation authorization | **PASS** [V]. V0.3 §9, Taskbook V0.9 §§2/6/7 and plan §10.81 all state G3 implementation, G4 and G5 remain NOT AUTHORIZED pending targeted re-review acceptance **and** a separate explicit product-owner authorization; the V0.3 text nowhere grants implementation authority. The binding decision state is explicitly scoped as not authorizing implementation (V0.3 §8 final paragraph). |
| Errata scope discipline | **PASS** [J]. The N2/N5/N9 changes touch printed intermediates only; every expected result re-derived unchanged (§4 above). |

---

## 8. New findings (this review) — all P3, none blocking

### N-01 (P3) — §10.4 Domain A carries a hidden no-catastrophic-cancellation premise

**Kind:** normative-precision gap in a "proved bounds" section. **Evidence [J]:** §3.3 above. The budget `√2/2 + (4u₆₄+2⁻²⁴)·|c| + 2⁻²⁴·w` is a valid |c|-proportional bound only when the operands of the final addition are of magnitude comparable to |c|; with contract-legal huge W (validated only finite > 0, `MapSceneRenderer.cs:47–49`) and huge world offsets cancelling into a small |c|, the multiplication step's absolute error (≤ u₆₄·|δ·Zoom|) can be arbitrarily large while |c| stays inside Domain A. Counterexample: W = 1e308, cam = 0, Zoom = 1, vertex x = −5e307 ⇒ |c| ≈ 0, multiplication-step error ≈ 5.55×10²⁹¹ device px. The recorded limitation (§10.4 closing paragraph) keys its trigger on vertices projecting *beyond* Domain A by |c| and therefore does not catch this regime.

**Impact:** none on query results — classification is analytic and map-space; the broad phase is map-space-exact (`RenderBounds` margins, `SceneItems.cs:69`/`SceneContentModel.cs:71–83`), so no false NoHit/false hit is possible from device-space deviation; only the §10.4 *proof's* validity domain is overstated. Domain B is unaffected (operands bounded ⇒ propagated error ≤ 4u₆₄·2¹⁸ = 2⁻³³).

**Recommendation:** one-sentence hardening in a future docs pass — either state the operand-magnitude premise of Domain A explicitly (e.g. "for |c| ≤ 2²² with |W/2| and |(v−cam)·Zoom| of comparable magnitude; under catastrophic cancellation with operands ≫ |c| the binary64 error is operand-proportional and §6's fail-closed rule governs"), or extend the recorded limitation's trigger to cover the small-|c| huge-operand regime. No behavioral change; rides any future docs amendment.

### N-02 (P3) — §10.4 budget/Domain B wording omits the point-marker **radius** narrowing term

**Kind:** same family as the fixed R2-02, one path not named. **Evidence [V/J]:** the marker radius goes through the identical `TryFromMapLength` path as the stroke width (`MapSceneRenderer.cs:151` → `DevicePixel.cs:53–75`); the painted disc edge sits at r̃ ± w̃/2, so its displacement is ≤ 2⁻²⁴·r + 2⁻²⁵·w device px. §10.4's width term is stated "for device stroke width w" and Domain B constrains "w ≤ 2¹⁷" — the radius r is not named in either. A legal huge-radius marker (radius converts, device ≤ float.MaxValue) can place its painted edge far beyond the budget's coverage even with the center inside Domain B.

**Impact:** none on query results (same reasoning as N-01 — analytic classification, map-space-complete broad phase); with r ≤ 2¹⁷ device px added to Domain B the total becomes 0.7071 + 3×2⁻⁷ ≈ 0.7305 < 1, so Domain B survives with the term included under the same magnitude assumption. §6's generic fail-closed rule governs the beyond-magnitude cases normatively.

**Recommendation:** in a future docs pass, state the budget's length term generically ("each converted length — stroke width and marker radius alike — contributes ≤ 2⁻²⁴·length") and include r in Domain B's magnitude constraint; consider a beyond-magnitude radius fixture alongside the mandated beyond-Domain-A vertex fixture.

### N-03 (P3) — printed inequality "4u₆₄·2²²·² < 2⁻³⁰" is false

**Evidence [J]:** 4u₆₄ × 4.91×10⁶ = 2.18×10⁻⁹ = 2⁻²⁸·⁸, which is **greater** than 2⁻³⁰ = 9.31×10⁻¹⁰ (recomputed). The intended conclusion (binary64 contribution negligible against the 0.2928 slack) holds — 2.18×10⁻⁹ is ~1.3×10⁸× smaller than the slack. **Recommendation:** correct the printed constant to "≈ 2⁻²⁸·⁸" (or "< 2⁻²⁸") in a future docs pass. Cosmetic; no derivation depends on it.

### N-04 (P3, observation) — fill-disc **radius** underflow to device 0.0 is not explicitly fenced

**Evidence [V/J]:** `TryFromMapLength` legitimately accepts a narrowed 0.0 (`DevicePixel.cs:69–73`), so a legal tiny-radius point (e.g. r·zoom·scaling < 2⁻¹⁴⁹) paints a degenerate `DrawCircle` of device radius 0 while the analytic footprint remains the map-space disc of radius r. V0.3 §2.1 fences the analogous **stroke-width** underflow (hairline) explicitly but does not name the radius-underflow case. The deviation is ≤ the true device radius itself (< 2⁻¹⁴⁹ device px) — quantitatively negligible under the √2/2 allowance, and no classification changes. **Recommendation:** when the implementation fixture matrix is written, mention radius underflow alongside the hairline fixture (pixel cross-check only), mirroring the stroke-width fencing. Documentation hygiene only.

**Severity summary:** four P3 findings; zero P0/P1/P2; no behavioral defect; all are documentation-precision items in normative sections whose operative conclusions are unaffected and whose edge regimes are already governed by §6's fail-closed rule.

---

## 9. Final conclusion

**PASS — targeted re-review ACCEPTED; design closure reached at the V0.3 level.**

- **R2-01 (P2): PASS** — the point footprint is now keyed to actually-rendered paint with exhaustive, source-verified style-combination semantics, mirrored width-conversion fallbacks, correct annulus/disc degenerate handling, closed-interval consistency and independent-oracle fixtures (§2).
- **R2-02 (P2): PASS** — the binary32 narrowing term is correctly included with a verified derivation; the 2⁴⁰ claim is withdrawn with its refutation; both domains' arithmetic verified independently; the beyond-domain fail-closed limitation is recorded with a mandated fixture (§3). Two P3 precision notes (N-01/N-02) and one cosmetic erratum (N-03) are recorded; none affects the operative Domain B proof or any query-level behavior.
- **N2/N5/N9 errata: PASS** — all three independently recomputed; corrections mathematically right; expected results unchanged (§4).
- **R2-03…R2-07: PASS** — all closed as claimed, verified against source, API and files (§5, §6).
- **D-1/D-2/D-3: consistent** — binding normalization faithful to the product owner's comment `7647949620`; decision content unchanged (§6).
- **Overall consistency: PASS** — no conflict with G2 semantics, no definition drift, no ranking/identity/oracle/version ambiguities, no unauthorized implementation scope (§7).
- **New findings: N-01…N-04, all P3, non-blocking** (§8).

The conditions set for this re-review are met: all key P2 corrections PASS, the mathematical derivations hold (with the P3 caveats recorded), and no blocking new problem exists.

## 10. Recommendation to the product owner

1. **The product owner may accept the G3 V0.3 design.** Per this review's mandate, acceptance of the *design* is recommended; this is not an implementation authorization.
2. **G3 implementation remains NOT AUTHORIZED** until a separate, explicit product-owner authorization is recorded (V0.3 §9; Taskbook V0.9 §6; plan §10.81). Same for **G4 and G5**.
3. **PR #125 remains OPEN**; nothing in this review authorizes merging it. The merge decision follows the project's own gate conventions.
4. The four new P3 findings (N-01…N-04) should be folded into a future docs pass (they can ride the implementation-preparation documentation work); none requires reopening the V0.3 contract now.
5. Carried-over implementation-time obligations remain as recorded in V0.1 §15 and the contract: hairline fixture pinning, multi-layer ranking fixtures, result-type placement mechanics, the beyond-Domain-A (and, per N-02, beyond-magnitude-radius) fixtures.

---

*End of targeted independent re-review result. This report changes no authoritative document; plan.md, the V0.3 contract, Taskbook V0.9 and all prior records were not modified by this review. It authorizes no implementation, no merge, and no further gate movement beyond the acceptance recommendation above.*
