# PRA-03 G3 Design Review FIX-01 — Delivery Report

- Date: 2026-12-12
- Task: `WP-PRA03-G3-DESIGN-REVIEW-FIX-01`
- Repository: https://github.com/luqizheng/worldview
- Branch: `design/pra-03-g3-hit-testing-contract` (docs-only, off `master` @ `fdb4d6bc`)
- Final state: **READY FOR SECOND DESIGN REVIEW** — G3 implementation remains **NOT AUTHORIZED**
- This report is the expert-facing entry point for the second design review of the G3 narrow-phase hit-testing design contract V0.2.

---

## 1. Verdict flow and branch state

| Step | Commit | Content |
|---|---|---|
| V0.1 delivered (first review base) | `995427f8` | `PRA-03-G3-HIT-TESTING-DESIGN-v0.1.md`, Taskbook V0.7, plan §10.78 |
| First design review | — | **CHANGES REQUIRED** — six findings FIX-01…FIX-06 |
| V0.2 correction layer delivered | `8f94fa09` | `PRA-03-G3-HIT-TESTING-DESIGN-v0.2.md` (normative correction layer over V0.1; §1 lists the superseded V0.1 sections) |
| Taskbook V0.8 | `c980fa9a` | gate ledger, finding dispositions, second-review checklist |
| Plan record | `16454293` | plan.md §10.79 |
| **Enrichment + decision-state correction** | `ec9f7daa` | V0.2 §10 appended (extreme vectors, ranking proof, paintability mirroring, quantified AA bounds, numeric instantiation); D-1/D-2/D-3 decision state corrected to *pending confirmation* (see §5 below); Taskbook §4.1/§4.3/§5 and plan §10.80 |
| **This report** | *(this commit)* | expert-facing entry point |

Files delivered (whole-branch diff vs `master`, docs-only): `docs/map-engine/PRA-03-G3-HIT-TESTING-DESIGN-v0.2.md`, `docs/map-engine/PRA-03-IMPLEMENTATION-TASKBOOK-v0.8.md`, `docs/map-engine/PRA-03-G3-DESIGN-REVIEW-FIX-01-REPORT.md`, `plan.md` (§§10.79–10.80 appended). **V0.1, Taskbook V0.6 and V0.7 are preserved byte-for-byte unchanged** (SHA-256-verified via git object hashes: `5f8f3391…` / `7efd72c9…` / `cbb87bda…` identical before and after the whole delivery). No production source, no test source, no dependencies, no project files, no Renderer/Binding/Coordinator changes. Nothing is merged to `master`.

## 2. Per-finding disposition (FIX-01 … FIX-06)

### FIX-01 — Polygon Near distance (V0.2 §2.3; enrichment §10.5 fixtures)

The Near distance is measured from the **true rendered footprint edge** = fill ∪ stroke-band. For a stroked element, the centered stroke extends w/2 beyond every ring, so an outside point at ring distance `d_ring` stands `max(0, d_ring − w/2)` from the painted footprint; Near iff that distance ≤ tolerance. Fill-only polygons measure `d_ring` directly. Hole/inner-boundary semantics are explicit: the centered stroke paints w/2 *into* holes (a hole point with `d ≤ w/2` is Exact stroke band; hole Near uses the same `d_ring − w/2` rule), and stroke-only polygon interiors are empty (deep interior ⇒ no fact). Fill parity and stroke distance stay independent facts; one element ⇒ at most one fact; all facts aggregate into the item's single candidate (FIX-02).

### FIX-02 — Candidate granularity and total order (V0.2 §2.4, §3; proof in enrichment §10.3)

One `SceneContentItem` ⇒ **at most one `SceneHitCandidate`**, carrying all per-element/per-part hit evidence; the representative evidence is selected deterministically (Exact > Near → smallest footprint distance → fixed region ordinal → lowest element index; the final component is unique per evidence record ⇒ the selection is strict and unique). This granularity repair is exactly what makes the ranking key a **strict total order**:

> Each key component is totally ordered (class rank; family priority; reverse draw order as ℤ²; footprint distance — NaN/±∞ excluded because a rescale overflow produces *no fact*; ItemId byte-wise ordinal). Lexicographic composition of total orders is a total order. **Strictness:** distinct candidates have distinct `Item` references and hence distinct ItemIds (ItemId embeds the MapId/ObjectIdentityId/GeometryComponentId triple; the projector emits one item per geometry component), so the final key differs and exactly one of c₁ ≺ c₂ / c₂ ≺ c₁ holds. ∎

V0.1's per-element candidates could share ItemId and tie on all keys — a total preorder, not a strict order. V0.2 closes that by construction.

### FIX-03 — Numerical stability (V0.2 §4; concrete instantiation in enrichment §10.2; whole-frame mirroring in §10.1)

- **Scale-normalized evaluation (normative instantiation):** per-fact power-of-two pre-scaling (`e = Ilogb(M)+1`; scaled coordinates ∈ [−1,1]; all intermediates bounded ≤ 6 ⇒ no overflow/±∞/NaN for any finite input; explicit `L′ == 0` degenerate branch). **Thresholds are compared only in original map units** — never scaled (a tiny tolerance beside huge coordinates would underflow a scaled threshold to 0 and flip classifications). Rescale overflow to +∞ provably means "beyond every finite tolerance" ⇒ correct NoHit, not a failure.
- **Polygon parity:** filtered exact orientation predicate — binary64 fast path with the certified bound `|det| > 2⁻⁴⁷·(|p₁|+|p₂|)` (≤ 8 roundings × 2⁻⁵³ relative ⇒ error ≤ 2⁻⁵⁰·(|p₁|+|p₂|); ≥ 8× margin; zero-safe product rule justified because an exactly-zero factor makes the true product exactly zero), with `System.Numerics.BigInteger` exact fallback (BCL — no third-party dependency) whenever the filter is inconclusive or any NaN/∞ appeared. Parity has **no numeric ambiguity for any finite input**; crossing rule: count iff `(V[i].Y > P.Y) ≠ (V[i+1].Y > P.Y)` and `sign(cross) == sign(Δy)` with `cross = (V[i+1].X−V[i].X)(P.Y−V[i].Y) − (V[i+1].Y−V[i].Y)(P.X−V[i].X)` (verified: A=(0,0), B=(10,10), P=(3,5) ⇒ counted; P=(7,5) ⇒ not counted; `cross = 0` ⇒ not counted).
- **Failure propagation:** any unevaluable fact poisons the whole query ⇒ `Indeterminate` with mandatory diagnostics; never NoHit, never silently dropped, never masked by successful candidates, never a partial result.
- **Whole-frame paintability mirroring (§10.1):** verified renderer fact — the whole-`Draw` AOORE catch **blanks the entire frame** (`MapSceneRenderer.cs:16–38`). Any eligible item whose `RenderBounds` escapes the transformable world window `cam ± MaxValue/(2·Zoom)` (derivation from `WorldToScreen` overflow condition, verified `ViewportTransform.cs:49–57,103–110`) ⇒ query `Indeterminate` (`RendererTransformFailure`), even when no candidates exist — a blank frame can never surface as a misleading NoHit.
- **Tolerance/region representability:** `T_px/Zoom` overflow ⇒ `Indeterminate` (`ToleranceNotRepresentable`, never clamped); underflow to 0 ⇒ legal exact-only query; query-region expansion overflow ⇒ `Indeterminate`.

### FIX-04 — Frame timing (V0.2 §5)

The unsupported "one render tick" bound is **withdrawn**. A′ semantics: capture the latest complete immutable frame at pointer-event time; the entire query uses exactly that frame; **no guarantee the frame was ever presented by the compositor; no fixed upper bound of any kind on divergence from last-presented pixels**. Staleness validation (Snapshot reference + ContentIdentity + ViewportGeneration) remains the only enforced bound — it bounds *identity*, not *presentation timing*. Option B (presented-frame machinery) is a possible future independent design direction, out of G3 scope.

### FIX-05 — Point Near distance (V0.2 §2.1)

Footprint radius `R = r + w/2` (stroked) or `r`; Near distance `max(0, d − R)` measured from the painted footprint's outer edge. Region (`MarkerFill`/`MarkerStrokeBand`) is diagnostic-only and appears in **no** ranking key — it can neither change a distance nor influence ranking.

### FIX-06 — AA guard and float narrowing (V0.2 §6; quantified bounds in enrichment §10.4)

Four effects are separated, with proved bounds where proof is available: **AA coverage** ≤ √2/2 device px (half-diagonal of a partially covered pixel square); **vertex coordinate narrowing** ≤ ~2⁻¹¹ device px (≤ 4 roundings × 2⁻⁵³ relative; domain: device coordinates < 2⁴⁰ — beyond any physical display; outside the domain the bound degrades and is *recorded as a limitation*, not assumed); **stroke-width narrowing** ≤ ~2⁻¹³ device px (one binary32 narrowing, same domain). Within the domain, effects 1–3 total **< 0.71 device px < 1 device px**: the 1-device-px guard is *proved* sufficient for broad-phase completeness against them. **Hairline raster geometry is explicitly outside the proof** and fixture-pinned by a mandatory pixel test. No universal one-px claim is made.

## 3. Extreme-value vectors N1–N9 (V0.2 §10.5 — concrete inputs and expected results)

| # | Input | Expected |
|---|---|---|
| N1 | ring `[(-1.5e308,-1.0e308),(1.5e308,-1.0e308),(0,1.0e308)]`, fill-only, P=(0,0) | Exact fill, fd=0 — exact parity at near-MaxValue coordinates; no Indeterminate, no silent NoHit |
| N2 | line `[(-1.5e308,0),(1.5e308,0)]` w=4, P=(0,5), T_map=10 | Near, **fd = 3** — raw `B.X−A.X = 3e308` overflows; V0.1 squared-length math ⇒ `t = dot/Inf = 0` ⇒ silent false NoHit; **regression pin** |
| N3 | line `[(5,5),(5+2⁻¹⁰⁷⁰,5)]` w=0.5, P=(5,6), T_map=2 | Near, fd = 0.75 (scaled-space collapse; error ≤ segment length) |
| N4 | Zoom=1e20, T_px=1e-320 ⇒ T_map→0; marker r=1.25; P=(1e-10,0) | NoHit (exact-only query); center probe ⇒ Exact |
| N5 | Zoom=1e300; item A at (0,0), item B at (1e9,0); pointer at center | Indeterminate (`RendererTransformFailure`) naming B — B escapes window ±MaxValue/(2·Zoom) ≈ ±9e5; A's fact exists but is never returned |
| N6 | T_px=1e308, Zoom=1e-100 ⇒ T_map=+∞ | Indeterminate (`ToleranceNotRepresentable`); never clamped |
| N7 | CameraX=double.MaxValue, Zoom=1 | Indeterminate (unrepresentable query region; `SceneBounds.FromCorners` throws — verified) |
| N8 | same frame as N5, pointer over empty map area | Indeterminate (`RendererTransformFailure`) — the guard is frame-level; a blank frame never yields a misleading NoHit |
| N9 | marker C=(1.7e308,0), P=(−1.7e308,0) | NoHit — rescale overflow to +∞ provably means beyond every threshold (not Indeterminate); companion probe d=1e300 ⇒ normal NoHit |

Additional invariant asserted across N1–N9: no candidate field may carry NaN/±∞; every Indeterminate carries diagnostics.

## 4. What the second reviewer should verify

Taskbook V0.8 §5 contains the full checklist (11 items). Highlights:

1. Every V0.1 conflict listed in V0.2 §1 is superseded unambiguously.
2. Point/Line/Polygon Near distances measured from true rendered footprint edges.
3. One item ⇒ at most one candidate; evidence retained; ranking a strict total order (proof: V0.2 §10.3).
4. Scale-normalized arithmetic; ambiguous/unrepresentable cases fail closed (instantiation: V0.2 §10.2; vectors: §10.5).
5. Candidate failure cannot be hidden, masked, or produce partial results.
6. No presented-frame or one-render-tick promise anywhere.
7. AA coverage / coordinate narrowing / width narrowing / hairline are distinct obligations (bounds: V0.2 §10.4).
8. D-1/D-2/D-3 decision state (see §5 below).
9. V0.1/V0.6/V0.7 unchanged; docs-only diff.
10. No G3/G4/G5 implementation has begun.
11. Enrichment §10 consistency with §§1–9 against actual renderer source.

Reviewer practice note (repo convention): formal verdicts are posted as PR comments; self-approvals are not used.

## 5. Decision-state item requiring product-owner attention

**D-1/D-2/D-3 are carried as recommendations pending explicit product-owner confirmation** (V0.2 §8; Taskbook V0.8 §4.1; plan §10.80). For the record: an earlier delivery on this branch (commit `8f94fa09`) recorded them as approved "in the project conversation" on 2026-12-12; the review-fix instruction requires recommendations not to be presented as approved decisions, so that claim is retained as historical context only. **The product owner should confirm or correct this record during the second review.** If the approval was real, confirming restores the recommended values (D-1 = 6 logical px; D-2 = Exact-first + Visual Stack; D-3 = A′ event-time latest-frame approximation) as binding with no other contract change — the contract semantics are identical either way.

## 6. Scope statement

Design documents only. No HitTest implementation, no Renderer/Binding/Coordinator change, no dependency, no G4/G5 work, nothing merged to master. G3 implementation remains **NOT AUTHORIZED** pending the second review's acceptance and separate explicit product-owner authorization.
