# PRA-03 G3 Design V0.3 Correction — Delivery Report

- Date: 2026-12-16
- Task: docs-only V0.3 amendment closing the second independent review findings R2-01…R2-07 (`docs/map-engine/PRA-03-G3-HIT-TESTING-V0.2-INDEPENDENT-REVIEW-RESULT.md`, verdict FAIL)
- Branch: `design/pra-03-g3-hit-testing-contract` (PR #125, base `master` @ `fdb4d6bc…`, unchanged)
- HEAD before the delivery: `9f27289b08ca2f48f7460f6a17fe7f9b209feeca` (second-review report commit)
- **Docs delivery commit: `da3f2dfb1abebbb1fb5ef38a5e329ddaf1b8987b`** (parent `9f27289b`; 4 files, +594/−0)
- Report commit: the commit carrying this file (immediately follows the docs delivery commit; both pushed together)
- Gate after delivery: **READY FOR TARGETED RE-REVIEW of the corrections only** — G3 implementation, G4, G5 remain **NOT AUTHORIZED**; PR #125 remains OPEN.

---

## 1. File manifest

| File | Change | Content |
|---|---|---|
| `docs/map-engine/PRA-03-G3-HIT-TESTING-DESIGN-v0.3.md` | new (373 lines) | Complete normative V0.3 contract = V0.2 text + corrections; §1 Tables 1–2 define supersession; §11 is the amendment record / re-review entry point. **V0.2 itself is untouched** (verified: not in the commit diff). |
| `docs/map-engine/PRA-03-IMPLEMENTATION-TASKBOOK-v0.9.md` | new (155 lines) | Gate ledger (V0.2 review FAIL; V0.3 targeted re-review pending), §4.1 D-1/D-2/D-3 binding normalization, §4.3 second-round dispositions, §4.4 corrected normative summary, §5.2 targeted re-review scope. **V0.8 untouched.** |
| `docs/map-engine/PRA-03-G3-HIT-TESTING-V0.1-FIRST-REVIEW-SUMMARY.md` | new (45 lines) | R2-05 archival: canonical summary of the first-round review (CHANGES REQUIRED, FIX-01…FIX-06, reviewed HEAD `995427f8`), provenance-stated. |
| `plan.md` | appended §10.81 (+21/−0, verified `--numstat 21 0`) | Ledger entry: delivery record, decision-state normalization, gate status, docs-only boundary. |
| `docs/map-engine/PRA-03-G3-V0.3-CORRECTION-REPORT.md` | new (this file) | Expert-facing entry point for the targeted re-review. |

## 2. R2-01 fix evidence (P2 — point footprint keyed to actually-rendered paint)

V0.2 defect: §2.1 classified `d ≤ r+w/2` as Exact unconditionally, including the unpainted inner disk of stroke-only markers, and kept `R = r+w/2` when the width conversion failed. V0.3 §2.1 replaces this with **review option 1 (mirror semantics), chosen explicitly**:

1. **Actually-rendered basis:** the section opens with the verified renderer facts (`MapSceneRenderer.cs:144–172` at `fdb4d6bc`): whole-item skip on radius-conversion failure (`:151–152`); fill disc radius r iff `FillColor` present (`:155–164`); stroke circle radius r (painted annulus [r−w/2, r+w/2]) iff `StrokeColor` present **and** width converts (`:166–171`, `:174–197`). Normative rule stated: "Style-field presence alone must never be treated as paint."
2. **All publicly constructible combinations enumerated** (verified in source): `SceneStyle` requires only "stroke present ⇔ width positive" (`SceneContentModel.cs:216–228`), `ScenePointItem` requires only a positive radius (`SceneItems.cs:86–109`) — so fill-only, stroke-only, fill+stroke, and no-paint are all legal; the M1 projector emits only fill+stroke (`BuiltinNeutralSceneStyles.cs:11–17`), and §2.1 is declared normative for every public style, not only M1-reachable ones (per the review's reachability caveat).
3. **Per-combination painted-set table** with classification radii (R = r / r+w/2; annulus a = max(0, r−w/2), b = r+w/2; width-failure fallback = fill-only r or nothing; no-paint = no candidate).
4. **Explicit annulus semantics:** Exact ⇔ a ≤ d ≤ b (closed, both edges); inner disk d < a **not Exact**; Near iff 0 < a−d ≤ T (inner side, `FootprintDistance = a−d`) or 0 < d−b ≤ T (outer side); full-disc degenerate case w ≥ 2r (a = 0, center Exact by the closed-interval convention).
5. **Width-conversion fallback mirrored** ("mirrored, not idealized"): footprint equals what the renderer paints under the same frame; declared the point-family analogue of the polygon family's "actually rendered" qualifier (§2.3).
6. **Hairline fenced:** a width narrowed to device 0.0 paints a hairline ring, not the analytic annulus; §6 item 4 / §10.4 item 4 exclusion and the V0.1 §5.5 fixture-pinned model apply.
7. **Region semantics:** `MarkerStrokeBand` for *all* stroke-only evidence (including d < r); V0.1 §4.3 enum comments declared non-authoritative for the region-to-geometry mapping; both the V0.1 style-field rule and the V0.2 unconditional R rule explicitly removed. No distance or ranking change (region stays informative).
8. **Independent fixtures (V0.3 §7 new bullet):** fill-only; fill+stroke; stroke-only (inner edge, mid-band, outer edge, **inner hole** with `FootprintDistance = 1.0 − d`, outer side); stroke-only w ≥ 2r; width normal conversion; width-conversion fallback (fill+stroke ⇒ footprint r; stroke-only ⇒ no candidate); hairline narrowing (pixel cross-check only). All expectations are **derived by the §12.1 independent exact-geometry oracles**; the bullet normatively forbids generating any expectation by calling the production evaluator. Fixture values are dyadic (r = 1.25, w = 0.5 ⇒ annulus [1.0, 1.5], hole probe d = 0.75 ⇒ distance 0.25), so oracle arithmetic is exact.

## 3. R2-02 fix evidence (P2 — binary32 narrowing and corrected domain)

V0.2 defect: §10.4(2) counted only binary64 steps ("≤ 2⁻¹¹ device px for device coordinates < 2⁴⁰"), omitting `DevicePixel.FromLogical`'s `(float)` narrowing. V0.3 §10.4 replaces the item with the full derivation:

1. **Source-verified path:** `WorldToScreen` = `W/2 + (v−cam)·Zoom`, three correctly-rounded binary64 steps (`ViewportTransform.cs:52–55`); `FromLogical` multiplies by `renderScaling` in binary64 (4th step) then **narrows to binary32** (`DevicePixel.cs:14–18`; float-based `DevicePixel`/`SKPoint`). The task-required comparison against `DevicePixel.cs:14–18` is satisfied verbatim.
2. **Error sources separated** (task requirement): binary64 steps contribute ≤ u₆₄ = 2⁻⁵³ relative each, composed ≤ 4u₆₄ + O(u₆₄²); the binary32 narrowing contributes ≤ u₃₂ = 2⁻²⁴ relative. **Total ≤ (4u₆₄ + 2⁻²⁴)·|device coordinate| ≈ 2⁻²⁴·|c|** (binary32-dominated; each step correctly rounded, so relative errors compose without cancellation blow-up).
3. **Old claim explicitly withdrawn with its refutation:** at |c| = 2⁴⁰ the binary32 term alone is 2⁻²⁴·2⁴⁰ = 2¹⁶ ≈ 6.5×10⁴ device px ≫ 1 px — the 2⁴⁰-domain proof is retracted, not re-indexed.
4. **General budget (all numbers derived, units device px):** displacement ≤ `√2/2 + (4u₆₄ + 2⁻²⁴)·|c| + 2⁻²⁴·w` (AA + coordinate + width), with the width path (`DevicePixel.TryFromMapLength:53–75`: two binary64 multiplications + one binary32 narrowing) restated as ≤ 2⁻²⁴·w (replacing V0.2's domain-inheriting "≤ 2⁻¹³ device px").
5. **Domain A (unqualified):** requiring `2⁻²⁴·|c| < 1 − √2/2 − 2⁻²⁴·2¹¹ = 0.292771` ⇒ `|c| < 0.292771×2²⁴ ≈ 4.91×10⁶ ≈ 2²²·²` device px (with w ≤ 2¹¹; binary64 term < 2⁻³⁰ there). Matches the review's corrected "≈ 0.29·2²⁴ ≈ 2²²".
6. **Domain B (viewport-bounded candidates):** |c|, w ≤ 2¹⁷ ⇒ total ≤ 0.70711 + 2⁻⁷ + 2⁻⁷ + 2⁻³⁴ ≈ **0.723 < 1 device px** — the ε_AA = 1/(Zoom×RenderScaling) guard is proved sufficient there with margin.
7. **Honest domain limitation (task requirement: "无法证明必须明确缩小该域或改变结论"):** legal content can own candidate vertices projecting beyond Domain A (no extent bound on `SceneRing`/`ScenePolyline`; `RenderBounds` overlap does not bound vertex distance). V0.3 records this explicitly: the 1-px proof does **not** extend there; §6's fail-closed rule governs (no silent drop; Indeterminate rather than false NoHit), and a beyond-Domain-A candidate fixture is mandated.
8. Hairline stays excluded as before (item 4 unchanged); AA item 1 unchanged; the guard's broad-phase-only role unchanged.

## 4. P3 fix evidence

- **R2-03 (V0.1 §4.3 record supersession):** §1 Table 1 adds the §4.3 row ("single-fact `SceneHitCandidate` superseded by §2.4's one-candidate-per-item record with the complete evidence list plus representative accessors; `SceneHitTestResult` envelope unchanged"); restated normatively at the end of §2.4. Version/deprecation relations are defined by §1 Tables 1–2 + §11 ("V0.2 preserved byte-for-byte; V0.3 sole re-review target").
- **R2-04 (equal-`Order` tie-break):** §3 states the rule matching the renderer's actual stable-sort semantics (`Layers.Where(MapGeometry).OrderBy(l => l).SelectMany(Items)`, `MapSceneRenderer.cs:60–63`): equal-`Order` layers in snapshot collection order, later-collected = topmost = higher rank; noted as normative for multi-layer snapshots although M1 has one layer (`SceneLayer` publicly constructible, `SceneLayers.cs:27–56`). §10.3's draw-order component now cites the same rule for determinism of the ℤ² read.
- **R2-05 (first-round archival):** `PRA-03-G3-HIT-TESTING-V0.1-FIRST-REVIEW-SUMMARY.md` archives the canonical summary. Honest provenance: the original reviewer-authored text was never committed (verified via `git log --all` file search at archival time; RV2 records the same fact), so the summary is compiled from and linked to the authoritative dispositions (Taskbook V0.8 §4.2, plan.md §10.79, FIX-01 report §2), labeled as not-the-reviewer's-text, with the RV2 cross-mapping FIX-01…FIX-06 ↔ P1-01…P2-03 and a supersession rule if the original ever surfaces.
- **R2-06 (§10.1 wording):** "any vertex with |v.x − cam.x| > MaxValue/(2·Zoom) **forces** overflow" → "**may** overflow … offsets up to ≈ MaxValue/Zoom can still transform successfully … the window is a conservative fail-closed superset, not an equivalence (spurious Indeterminate possible; nothing missed)"; "`W/2 ≤ MaxValue/4` for any representable control size" → "`W` is finite, so `W/2 ≤ MaxValue/2`" with the correct safety chain (`|screen.x| ≤ MaxValue/2 + W/2 ≤ MaxValue`). No behavioral change — the fail-closed *use* was already declared conservative.
- **Additional §10.5 errata** (found during the task's number-verification pass; printed intermediates only, **all expected results unchanged**, each flagged inline): **N2** mechanism corrected to NaN propagation (`t = ∞/∞ = NaN`; comparisons false ⇒ false NoHit) instead of "t = dot/Inf = 0"; **N5** window constant corrected to `MaxValue/(2×1e300) ≈ ±9×10⁷` (was ±9e5, 100× too small — item B at 1e9 escapes either way); **N9** scaled distance corrected to `d′ ≈ 1.89` (scaled coordinates ±0.9456, e = 1024) — with V0.2's "d′ = 0.94" the rescale 0.94×2¹⁰²⁴ ≈ 1.69e308 would *not* overflow, so the correction is required for the vector to demonstrate its own rule.

## 5. D-1/D-2/D-3 normalization evidence (R2-07)

- **Primary evidence verified from source:** PR #125 issue comment id `7647949620`, author `luqizheng`, `2026-12-12T08:11:11Z`, fetched via the GitHub API during this task. Exact content: D-1 = 6 logical px; D-2 = Exact-first + Visual Stack; D-3 = capture the latest complete immutable frame at pointer-event time, no guarantee it is the last-presented frame; "These are approved and binding product decisions, not pending recommendations. This confirmation changes decision status only; it does not authorize G3 implementation. G3 implementation remains NOT AUTHORIZED pending independent second design review and a separate explicit implementation authorization. G4 and G5 remain NOT AUTHORIZED."
- **Normalized locations:** V0.3 §8 (title "Product decisions — confirmed binding"; decision-state paragraph with the comment citation and the verbatim quote; historical record of `8f94fa09` → V0.2/V0.8 pending → confirmation retained; table rows carry the same decision values as V0.2 §8 with pending-qualification wording removed); V0.3 §3 and §5 status phrases ("confirmed binding by the product owner, 2026-12-12, §8"); V0.3 §9 (gate unchanged: targeted re-review acceptance + separate authorization); Taskbook V0.9 §4.1 (same normalization + citation); plan.md §10.81 (authoritative ledger entry declaring binding state, superseding §10.80's pending state per the newest-entry convention).
- **Content discipline:** no decision value, scope wording, or non-authorization clause was altered; only the status moved pending → binding. Conflicting pending wording in *live* documents is rewritten; V0.2/V0.8/§10.79/§10.80 are preserved verbatim as history (repo append-only convention, explicitly stated in §10.80 itself and now in §10.81).

## 6. Verification results (task section 七)

1. **R2-01/R2-02 closure:** proven item-by-item in §§2–3 above; §11 of the V0.3 contract carries the same mapping for the reviewer.
2. **R2-03/04/06/07 (+05):** proven in §4–5 above; RV2 finding texts were read in full from the report before fixing (no fixing from IDs).
3. **D consistency check:** V0.3 §8, Taskbook V0.9 §4.1, plan.md §10.81 all cite the same comment id/timestamp and identical decision values; no live document still carries pending state.
4. **Version relations:** V0.1 and V0.2 byte-identical to their previous commits (not touched by either commit; `git diff 9f27289b..da3f2dfb --stat` shows only the four new/plan files); V0.3 §1 defines precedence in both directions (Table 1: V0.1→V0.2 carried forward incl. the new §4.3 row; Table 2: V0.2→V0.3 amendments); Taskbook V0.8 preserved, V0.9 supersedes for current planning.
5. **Math check:** every changed number re-derived (§3 above): 4u₆₄ composition, 2⁻²⁴ binary32 bound, Domain A inequality 0.292771×2²⁴ ≈ 4.91e6, Domain B ≈ 0.723 total, N5 window 8.99×10⁷, N9 d′ = 2×1.7e308/2¹⁰²⁴ ≈ 1.891. Units are stated (device px / map units / relative); preconditions stated (w bounds per domain, closed-interval convention).
6. **No new ambiguity:** the previously under-specified points now each have exactly one normative answer (annulus semantics incl. w ≥ 2r; fallback mirror; region mapping for stroke-only; equal-Order order; beyond-domain behavior — the one place where V0.2 over-claimed is now an explicit recorded limitation with §6 as the governing rule).
7. **Production code unchanged:** commits touch only `docs/map-engine/*` and `plan.md`; `git log --name-only` confirms; no `src/`/`tests/` file appears in either commit.
8. **Git state:** docs commit `da3f2dfb1abebbb1fb5ef38a5e329ddaf1b8987b` (parent `9f27289b`, the pre-delivery HEAD); report commit = this commit; both pushed to `origin/design/pra-03-g3-hit-testing-contract` (push result recorded in the final delivery message; no force-push, no other branch touched).

## 7. Open items

- **Targeted re-review** of the corrections is the remaining gate (scope fixed in Taskbook V0.9 §5.2); acceptance + separate product-owner authorization are both required before any G3 implementation. G4/G5 remain NOT AUTHORIZED.
- PR #125 remains OPEN; this task does not merge it.
- Unchanged prior open items (hairline fixture pinning, multi-layer ranking fixtures, result-type placement mechanics) remain implementation-time obligations, recorded in V0.1 §15 and carried by the contract.

---

*End of V0.3 correction delivery report. This report is documentation; it authorizes no implementation and no merge.*
