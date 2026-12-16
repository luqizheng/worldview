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

## 4. P2+ — subsequent phases (in progress; appended below as they complete)

*(pending)*
