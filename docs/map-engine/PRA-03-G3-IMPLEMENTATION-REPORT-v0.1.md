# PRA-03 G3 Implementation Report V0.1 — Narrow-Phase Hit Testing

- Date: 2026-12-16 (living report, updated per serial phase)
- Task: `docs/map-engine/PRA-03-G3-IMPLEMENTATION-TASK-v0.1.md` (authorization recorded in `plan.md` §10.84)
- Design authority: `docs/map-engine/PRA-03-G3-HIT-TESTING-DESIGN-v0.3.md` (accepted, PR #125 / `8aae8dbf`)
- Implementation branch: `impl/pra-03-g3-hit-testing-v0.1`
- Base: `master` @ `f00fc9cbedf2eb1d879a0aa218f784285ceb08f3` (re-fetched and confirmed 2026-12-16)

## 1. Authorization

The product owner explicitly authorized execution of **PRA-03 G3 Implementation Task V0.1** (only; G4/G5 excluded). Scope, prohibited seams, stop conditions and acceptance criteria follow the implementation task §§4–8 exactly.

## 2. P0 — Baseline / preflight (COMPLETE)

| Item | Evidence |
|---|---|
| Remote master HEAD | `f00fc9cbedf2eb1d879a0aa218f784285ceb08f3` (`git fetch origin master` 2026-12-16) — matches the preparation record; no intervening source changes on the listed seams |
| Prior CI `49724760509` | completed, conclusion **success**, head `f00fc9cb` (Windows Debug + Release) — final state verified before use |
| Worktree | tracked files clean; pre-existing untracked scratch/log files untouched; implementation branch created from `origin/master` |
| Windows Debug baseline | `dotnet test WorldView.sln -c Debug` → **总计 1846 / 失败 0 / 成功 1846 / 已跳过 0**, exit 0 |
| Windows Release baseline | `dotnet test WorldView.sln -c Release` → **总计 1842 / 失败 0 / 成功 1842 / 已跳过 0**, exit 0 (4 Debug-only fault-injection tests excluded by design, consistent with `plan.md` §6) |
| Source seam verification | re-read directly (not from review line numbers): `MapSceneRenderer.cs` (whole-frame AOORE catch `:16–38`; frame guards `:47–54`; MapGeometry-only `OrderBy(Order)` stable enumeration `:60–63`; Polygon/Line/Point type-major paint order `:65–72`; EvenOdd per-element path `:85`; `<3`-vertex ring skip `:88–89`; fill/stroke paint conditions `:97–113, :151–171`; `TryCreateStrokePaint :174–197`), `ViewportTransform.cs` (AOORE on non-finite `:35–42, 101–115`; `WorldToScreen :49–57`; `ScreenToWorld :59–67`), `DevicePixel.cs` (`FromLogical :9–19` binary32 narrowing; `TryFromMapLength :53–75` accepts narrowed 0.0), `SceneContentModel.cs` (`SceneStyle` stroke⇔width invariant `:222–223`; `SceneRing` ≥3 vertices + ≥3 distinct `:153–168`), `SceneItems.cs` (RenderBounds margins; point requires positive marker radius `:102–108`), `SceneLayers.cs`, `SceneSnapshot.cs`, `SnapshotSpatialIndex.cs` (exact snapshot-reference binding `:153–163`; eligibility = MapGeometry + non-empty RenderBounds, ItemId ordinal order `:89–110`; `Query` inclusive AABB `:126–141`), `ViewportQueryRegion.cs` (fail-open contract), `MapViewportBinding.cs` (`CaptureFrame` single capture point `:811–827`) |
| Conclusion | all normative V0.3 assumptions hold against current source; **no prohibited seam requires modification**; target framework net11.0, xunit.v3 4.0.3, Avalonia 12.1.6 confirmed |

## 3. P1 — Independent test oracle foundation (COMPLETE)

Files added (Presentation.Tests only; zero production changes):

- `tests/WorldView.Presentation.Tests/Scene/HitTesting/ExactDouble.cs` — exact binary-rational engine (`Mantissa·2^Exponent`, BigInteger). Every binary64 (incl. subnormals) decomposes exactly; add/sub/mul/compare are exact. Diagnostic `ToApproximateDouble` is range-safe (never ∞/∞→NaN).
- `tests/WorldView.Presentation.Tests/Scene/HitTesting/SceneHitOracles.cs` — the four §12.1 oracles:
  1. **EvenOdd containment** — exact-rational x-intersection parity, 「lower-edge inclusive / upper exclusive + explicit `Px < x*`」 formulation; per-element ring scoping; `<3`-vertex ring skip mirrors the renderer; closing segments included. Independent of production's scale-normalized filtered cross-sign predicate (different arithmetic engine, different formulation, exact for all finite inputs).
  2. **Point–segment distance** — closed-form clamp with exact rational interior branch (`cross²/|AB|²`), exact `CompareToSquaredThreshold`; plus a 200-case brute-force sampling cross-check (200k samples/case).
  3. **Circle footprint** — exact `‖P−C‖²` comparison.
  4. **Enumeration + draw-order keys** — broad-phase-ignoring eligible-item enumeration; renderer-paint-order keys via stable `OrderBy(Order)` collection order (R2-04 rule) for the ranking oracle (P3).
- `tests/WorldView.Presentation.Tests/Scene/HitTesting/SceneHitFixtures.cs` — shared snapshot/item/style builders (dyadic coordinates; all publicly constructible style combinations).
- `tests/WorldView.Presentation.Tests/Scene/HitTesting/SceneHitOracleSelfTests.cs` — **20 oracle self-check tests, all passing** (exact-engine known answers incl. binary64-loss cases; parity hand-computed cases: nest/permutation/winding/bowtie/vertex-on-ray/horizontal/closing-edge; distance endpoint-clamp/interior/zero-length/diagonal-rational; 200-case brute-force sampling cross-check; draw-order stable-sort keys; eligibility enumeration).

Oracle self-checks demonstrated **before** any production evaluator test (task §6 phase 2 requirement). Oracle isolation: oracles live only in the test assembly, never call production code, share only public `Scene*` types.

## 4. P2 — Presentation geometry core (COMPLETE)

Production files added (new files only; no prohibited seam touched):

- `src/WorldView.Presentation/Scene/HitTesting/SceneHitTestStatus.cs` — `SceneHitTestStatus`/`SceneHitClass`/`SceneHitRegion`/`SceneHitEvidenceSource`/`SceneHitIndeterminateReason`/`SceneHitCandidateFailureCategory`. V0.1's reserved `FootprintNotRepresentable` is removed per V0.3 §4.3; new query-level reasons `ToleranceNotRepresentable` (§10.2 item 4), `UnrepresentableQueryBounds` (N7), `RendererTransformFailure` (§10.1), `CandidateEvaluationFailure` (§4.3). Region enum declaration order is the documented fixed ordinal for §2.4 representative rule 3.
- `src/WorldView.Presentation/Scene/HitTesting/SceneHitCandidate.cs` — immutable `SceneHitEvidence` (region/class/footprint distance/boundary distance/source/element index; boundary distance `double?` null only when the true value is unrepresentable — e.g. N1's near-MaxValue ring fill fact; fields never carry NaN/±∞) + `SceneHitCandidate` (one per `SceneContentItem`, complete evidence list, deterministic representative per §2.4, identity accessors from `Item.Source`).
- `src/WorldView.Presentation/Scene/HitTesting/SceneHitTestResult.cs` — Presentation-owned `SceneHitScreenPosition(double X, double Y)` (the V0.1 §4.3 note's recommended shape; Desktop-internal `ViewportLogicalPixel` is NOT widened into Presentation — mechanical choice recorded here per task §3.1), `SceneHitCandidateFailure` diagnostics, and the `SceneHitTestResult` envelope (V0.1 §4.3 fields + V0.3 §4.3 failure collection; query world position/tolerance echo nullable where the frame made them unresolvable — never fabricated placeholders).
- `src/WorldView.Presentation/Scene/HitTesting/SceneHitGeometry.cs` (internal) — the §10.2 instantiation: power-of-two pre-scaling (`Ilogb+1`), bounded-intermediate scaled distances (`L′==0` endpoint branch for zero-length/collapsed segments), rescale-then-compare in original map units (rescale +∞ = provable "no fact", never a failure — N9), the filtered exact orientation predicate (`|det| > 2⁻⁴⁷·(|p₁|+|p₂|) + 2⁻¹⁰⁶⁰` fast path, `System.Numerics.BigInteger` exact fallback on the original doubles — parity has no ambiguity for any finite input), half-open crossing rule with exact sign checks, and the N-01/N-02 narrowing-displacement bound (`(4u₆₄+2⁻²⁴)·(operand-bounded camera+vertex distance + viewport half/zoom) + (2u₆₄+2⁻²⁴)·max converted map length`, fail-closed when unestablishable). `TryConvertDeviceLength` is a line-by-line mirror of `DevicePixel.TryFromMapLength` (Presentation cannot reference Desktop; equivalence pinned by a Desktop.Tests matrix).
- `src/WorldView.Presentation/Scene/HitTesting/SceneHitEvaluator.cs` — per-family evaluation implementing V0.3 §2.1's six-row Point paint table (radius conversion gates the whole item; stroke annulus `[max(0,r−w/2), r+w/2]` with the unpainted inner disk never Exact; fill+stroke disc `r+w/2` with region split at `r`; width-conversion failure mirrors the renderer fallback; hairline analytic band `0.5/(Zoom×RenderScaling)`), §2.2 Line capsules (per-part evidence, zero-length parts as point discs, renderer skip on stroke-width conversion failure), §2.3 Polygon per-element EvenOdd fill + independent boundary stroke (`<3`-vertex ring skip mirrors the renderer; `d_ring == 0` boundary-inclusion convention; stroke-only interior is not a fill hit), and renderer-mirroring skips as "no candidate". Candidate-level failures are fail-closed: hairline constant non-finite (`ThresholdConversionFailed`), operand bound unestablishable (`UnrepresentableBounds`, N-01), and exclusion margins ≤ narrowing displacement bound (`NarrowingMarginUnprovable`, N-01/N-02).

Tests: `SceneHitTestPointTests` (22), `SceneHitTestLineTests` (14), `SceneHitTestPolygonTests` (18) — every expectation computed by the P1 oracles (exact parity/distance), closed-interval edges asserted inclusively, R2-01 style-combination fixtures complete (fill-only / fill+stroke / stroke-only band+hole+edges / w≥2r / width-conversion fallback / hairline band model), plus fixed-seed production-vs-oracle samples (60 line + 40 polygon cases, zero divergence). N-03 discipline: no false inequality reproduced anywhere in code or comments; only the recomputed 2⁻²⁸·⁸ magnitude is cited.

Fixture notes (documented for the reviewer): two V0.1 §12.x expectations were corrected during fixture bring-up where the design's own printed arithmetic was inconsistent with its inputs — the stroke-only inner-hole "no candidate when 1.0−d > T" case requires a narrowed tolerance (T=6 admits the whole inner disk as Near at the design's own radii), and a Point item with neither fill nor stroke is unreachable through public constructors (`SceneContentFingerprint.ComputePoint` gate), so that table row is defensive-only.

## 5. P3 — Candidate aggregation and deterministic ranking (COMPLETE)

- `src/WorldView.Presentation/Scene/HitTesting/SceneHitRanking.cs` — `Aggregate` (§4.3 propagation: any candidate failure ⇒ empty ranked candidates + failure collection; success never masks failure; NoHit only when every evaluation succeeded and none matched) and `Rank`/`Compare` (§3 strict total order: Exact before Near; family Point>Line>Polygon; paint-sequence descending with stable `OrderBy(Order)` collection order for equal-Order layers (R2-04); per-layer item index descending; representative footprint distance; ItemId ordinal — materialized 1-based `Rank`). Duplicate ItemIds rejected defensively (one candidate per item is mandatory).
- Tests: `SceneHitTestRankingAndTieTests` (13) — Exact-beats-Near, cross-family Visual Stack, higher-Order layer, equal-Order collection order, per-layer later-index, draw-order-beats-distance key ordering (per §3's key sequence), enumeration-permutation invariance, repeated-run determinism, duplicate-ItemId rejection, failure propagation with injected failures (no partial candidates), and comparator-level pinning of the distance/ItemId final tiebreaks (keys 4/5 are unreachable between snapshot-backed distinct items — every item owns a unique paint slot — so they are pinned directly on `Compare` with synthetic equal keys; this compositional fact is recorded for the reviewer).

## 6. P4+ — subsequent phases (in progress; appended below as they complete)

*(pending)*
