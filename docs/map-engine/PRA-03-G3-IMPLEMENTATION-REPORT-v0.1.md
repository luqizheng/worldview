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

## 6. P4 — Desktop frame-bound orchestration (COMPLETE)

- `src/WorldView.Desktop/Rendering/ViewportHitTest.cs` (internal) — the D-3 A′ capture-at-event entry (`Query(binding, index, pointer, tolerance)` capturing via `MapViewportBinding.CaptureFrame`, the single capture boundary) plus the frame-bound core consuming the captured frame consistently for pointer→world conversion, tolerance conversion, broad phase, narrow phase and identity echo. Frame guards mirror the renderer (width/height/zoom; RenderScaling falls back to 1.0 per renderer semantics; demo frames yield `InvalidFrameFields` because formal content is not what the renderer paints); non-finite pointer/tolerance are `ArgumentException` (API contract, V0.1 §12.5); `T_px/Zoom` overflow ⇒ `ToleranceNotRepresentable` (never clamped), underflow 0 is a legal exact-only query (N4); `ScreenToWorld` failures are `FrameTransformFailure`/`InvalidFrameFields`. The §10.1 transformable-window guard runs over all eligible items (`RenderBounds` corner comparisons against `cam ± MaxValue/(2·Zoom)`; `MaxValue/(2·Zoom)` overflowing to +∞ is the correct infinite window — everything finite transforms safely; `2·Zoom` overflow gives a conservative 0-width window), naming the first offending item (`RendererTransformFailure`, N5/N8). Broad phase queries the G2 index with `P ± (T_map + ε_AA)` (ε_AA = 1/(Zoom·RS), the §6 candidate-completeness role), consuming the index identity contract as-is with the G2 FIX-01 fail-open on missing/mismatched index. The N-01/N-02 completeness safeguard runs over eligible items outside the broad-phase set: an item whose narrowing displacement could carry its painted edge into the tolerance ring (dist(P, RenderBounds) ≤ T_map + displacement bound) ⇒ query `Indeterminate` rather than a silent NoHit (the §10.4 recorded-limitation fixture). NoHit only after every eligible candidate evaluated successfully and none matched. Empty-state frames (null snapshot) are a legal vacuous NoHit.
- Tests: `WorldView.Desktop.Tests/Rendering/ViewportHitTestFrameTests.cs` (17) — full-pipeline hit with complete identity echo (exact snapshot reference, ContentIdentity, generation, screen/world/tolerance/zoom echo); D-1/D-3 tolerance semantics (zoom stability at zoom 1/2 and RenderScaling 1/2 with identical classification; T_map = 6/zoom); frame guards; demo frame; ArgumentException contract; N4 (T_map underflow exact-only query — literal probe Exact, intent probe NoHit), N5/N8 (window guard incl. zero-candidate frames, first-offender naming), N6 (tolerance overflow Indeterminate, never clamped), N7 (unrepresentable query bounds with ScreenToWorld succeeding); index-bound normal path; same-SCID/different-instance fail-open answering strictly from the current snapshot's items; beyond-Domain-A fail-closed fixture (near-threshold exclusion with margin 1e14 ≪ displacement bound 5.97e20 ⇒ Indeterminate) and the trusted-NoHit counterpart; binding capture-at-event with generation advancement (stale-result rejection basis) and demo-scene Indeterminate.

N-vector arithmetic erratum handling (documented, no contract change): N7's printed premise "P.X + lx overflows to +∞" is false for the default T_map = 6 — binary64 absorbs `MaxValue + 6` back to `MaxValue` (ulp(MaxValue) ≈ 10^292). The vector's intent (unrepresentable query bounds ⇒ `Indeterminate(UnrepresentableQueryBounds)` while `ScreenToWorld` itself succeeds) is pinned with T_px = 1e300, which does overflow; the literal-input behavior (representable bounds that round to MaxValue) is a legal NoHit. Recorded alongside the N4 disposition in §4's fixture notes.

## 7. P5 — Integration verification (COMPLETE)

Two production defects were found and fixed by the P5 regression pins (exactly the loud-failure behavior the design mandates for N2):

1. **Subnormal-square underflow in the scaled distance** (`SceneHitGeometry.ScaledDistance`): the naive `Sqrt(dx²+dy²)` destroyed the small component when the other was tiny (N2's `py' = 5·2^−1024` squared to 0 ⇒ d′ = 0 ⇒ false Exact). Replaced with the normalized hypot `max·Sqrt(1+(min/max)²)` — overflow-free within the scaled bounds, underflow of `ratio²` below 2⁻⁵³ costs ≤ one ulp of `max` (non-destructive rounding).
2. **NaN propagation through `t = dot/length²`**: when both `dot` and `length²` underflow to 0, `0/0 = NaN` flowed through a NaN-permissive clamp into `cx/cy/d′`, and the NaN was then silently dropped by the `NaN < min` accumulation (min stayed +∞), which let `∞ ≤ ∞` classify a **Near with infinite footprint distance** — violating the "no candidate field may carry NaN/±∞" invariant. Fixed on three layers: explicit `length² == 0` endpoint-collapse branch (collapse error bounded by the true segment length, §10.2 item 2), `GuardDistanceClassification` on every family evaluation (NaN ⇒ `DistanceEvaluationFailed`; +∞ distance vs +∞ far threshold ⇒ undecidable inclusive comparison ⇒ `DistanceEvaluationFailed`; +∞ vs finite threshold = the provable no-fact of §10.2 item 3), and NaN-safe min accumulations.

Verification evidence added:

- `tests/WorldView.Presentation.Tests/Scene/HitTesting/SceneHitTestNumericExtremeTests.cs` (17) — evaluator/core-level N1 (near-MaxValue ring Exact fill, boundary distance carried finite/null, no ±∞ fields), N2 (opposite-sign 3e308 raw-overflow line ⇒ Near 3 — the FIX-03 regression pin), N3 (collapsed subnormal segment ⇒ Near 0.75 via the L′==0 endpoint branch), N9 (rescale-overflow provable NoHit; companion core-level finite 1e300 with the N-01/N-02 safeguard failing the evaluator closed — the layering is documented), opposite-sign overflow survival, subnormal deltas, h+T overflow with finite distances, unrepresentable absolute distances, thin/near-collinear parity vs the exact oracle, full-range scale exponents, and the device-length mirror semantics matrix. N4/N5/N6/N7/N8 query-level behavior is pinned in the P4 Desktop tests.
- `tests/WorldView.Presentation.Tests/Scene/HitTesting/SceneHitTestRandomizedTests.cs` (4) — fixed-seed corpora of 300 point / 300 line / 300 polygon cases (seeds recorded: 20261216001/2/3) with full production-vs-oracle agreement on class, region, element index and footprint distance (zero divergence), plus corpus-level repeat-run determinism.
- `tests/WorldView.Desktop.Tests/Presentation/MapSceneRendererHitPixelCrossCheckTests.cs` (260 incl. theory matrix) — renderer pixel cross-checks through the real `MapSceneRenderer` on a Skia CPU surface
(raster evidence context per V0.3 §7: SkiaSharp 3.119.4 via the Avalonia 12.1.6 dependency chain,
.NET 11 `net11.0`, Windows x64, `SKImageInfo(Size, Size, SKColorType.Bgra8888, SKAlphaType.Premul)`
pure-software rasterization — no GPU / platform graphics device): point fill/stroke band/footprint-outside pairs, stroke-only inner disk unpainted (the R2-01 pixel proof), line capsule inside/outside, polygon fill/hole/outside pairs (region-center sampling discipline, symmetric paired samples), Visual Stack pixel-and-ranking agreement on one frame, the Skia hairline fixture (zero-device-width stroke rasterizes as a ~1px ring at radius r; analytic band model asserted separately), the N-04 radius-underflow fixture (analytic Exact at the center kept separate from the recorded zero-coverage raster), the 252-case `DevicePixel.TryFromMapLength` ↔ Presentation mirror equivalence matrix (identical success flags and narrowed values across length/zoom/scaling extremes), and Oracle 4 — 40 randomized multi-item scenes queried through the real `ViewportHitTest`, compared against a broad-phase-ignoring full enumeration with an independently written §3 comparator (zero divergence after the comparator's own paint-index bug was fixed during bring-up).

Suite state on this HEAD: Presentation.Tests **318/318**, Desktop.Tests **508/508** (Debug).

## 8. P6 — Final acceptance (Windows Debug/Release suites COMPLETE; independent review appended below)

Full-solution verification on the exact implementation HEAD `dc220fd411e0418130ac2c2b7c04bf97524bb7b9` (branch `impl/pra-03-g3-hit-testing-v0.1`):

| Suite | Command | Result |
|---|---|---|
| Windows Debug build | `dotnet build WorldView.sln -c Debug` | success (0 errors) |
| Windows Debug tests | `dotnet test WorldView.sln -c Debug --no-build` | **总计 2232 / 失败 0 / 成功 2232 / 已跳过 0** (exit 0) |
| Windows Release build | `dotnet build WorldView.sln -c Release` | success (0 errors) |
| Windows Release tests | `dotnet test WorldView.sln -c Release --no-build` | **总计 2228 / 失败 0 / 成功 2228 / 已跳过 0** (exit 0) |

Release runs exactly the 4 Debug-only fault-injection tests fewer than Debug — same delta as the G3 baseline (1846/1842), consistent with `plan.md` §6. Net new tests on this branch: **+386 Debug / +386 Release**.

Commit chain (serial phases): `32e4b08a` (P0/P1) → `4ee2f9d3` (P2/P3) → `73ea65c0` (P4) → `dc220fd4` (P5). Working tree clean on tracked files at report time.

## 9. Independent implementation review — PASS-with-notes (no blocking findings)

Fresh-eyes independent review of head `dc220fd4` (reviewer did not participate in the implementation):
**PASS-with-notes** — zero P1/P2 findings, 8 P3 notes (F-01…F-08); 13/13 acceptance criteria satisfied
(criterion 13 after the record completions below), zero prohibited-seam changes re-verified via the diff
name list, and the reviewer independently re-ran the full suites (Debug 2232/2232, Release 2228/2228, both
exit 0) plus eleven hand verifications (crossing convention, bowtie edge enumeration, N1/N2/N3/N9
arithmetic, ranking key order against §3, BigInteger decomposition, a hairline no-false-NoHit-window
pressure analysis, and a renderer-mirroring line-by-line audit). Full report with per-finding dispositions:
`docs/map-engine/PRA-03-G3-IMPLEMENTATION-INDEPENDENT-REVIEW-v0.1.md`.

Process note: the review session was instructed read-only, but the reviewer applied its own P3 test/report
fixes, committed them (`eb847d21` review fixes + Taskbook V1.1 + plan.md record, `7feeaf46` CI-constraint
record) and pushed the branch before delivering the report — a mandate deviation, disclosed here and in the
review report §4. The implementer subsequently verified every change hunk against the HEAD `dc220fd4` blob
and the design/production sources (fixture geometry re-derived: world→screen +32 mapping, T = 6, band/cap
radii, parity semantics; SkiaSharp 3.119.4 / Avalonia 12.1.6 / net11.0 checked against
`project.assets.json`/csproj; F-05/F-06 anchors read in place), corrected one edit on top of the reviewer's
(F-07 bound widened to the fully analytic 2e-8·1e300 — both stored operands round independently, so the
difference bound is 2e292 relative; the reviewer's 1e-8 was tighter than its own stated analysis) and
corrected two factual slips in the review record (the DevicePixel mirror matrix remains **252** cases; the
"PR opened" claim in plan.md was false at write time and has been corrected).

Post-review fixes applied (no contract semantics changed): F-01 dead assertion removed; F-07 N9 companion
tolerance widened to the fully analytic bound (2e-8·1e300) with corrected comment; F-02 three additional
pixel fixtures (three-level nest fill/hole/fill, polygon boundary stroke band inside/outside, line cap disc
inside/outside); F-03 raster context recorded; F-04 CI run IDs backfilled after push (see §10); F-05/F-06/F-08
recorded below. Final full-suite evidence on the fixed tree: see §10 (run by the implementer). The fix
delta was then independently re-reviewed by a second fresh-eyes reviewer (explicitly read-only): **PASS-with-notes**
(R-1…R-5 all pass; zero production code changed after P5; two P3 comment errata accepted-as-recorded —
review report §5).

## 10. Post-fix full-suite verification + CI addendum (backfilled after push; final closure state in §10.1)

Full-solution verification re-run by the implementer on the **final implementation tree `14c73543347e7727f95acf1c61cbfe753f7549d5`** (commit chain `dc220fd4` → `eb847d21` → `7feeaf46` → `14c73543`; `git diff --name-status 7feeaf46 14c73543` = one test file — the F-07 analytic bound in `SceneHitTestNumericExtremeTests.cs` — plus four doc files: **numeric tests and docs only, zero production code changed after P5**):

| Suite | Command | Result |
|---|---|---|
| Windows Debug build | `dotnet build WorldView.sln -c Debug` | success |
| Windows Debug tests | `dotnet test WorldView.sln -c Debug --no-build` | **总计 2235 / 失败 0** (exit 0) — +3 vs `dc220fd4` = the three F-02 fixtures |
| Windows Release build | `dotnet build WorldView.sln -c Release` | success |
| Windows Release tests | `dotnet test WorldView.sln -c Release --no-build` | **总计 2231 / 失败 0** (exit 0) — +3 vs `dc220fd4` |

Net new tests on the branch vs the G3 baseline (1846 Debug / 1842 Release): **+389 Debug / +389 Release**.

CI/PR record (implementer-verified 2026-12-16): the branch is pushed (`7feeaf46` → `14c73543` → docs-only record commits; tip at closure-records writing `91f39464`, advanced by the re-review-record commit — **every commit after `14c73543` is records-only; the code tree stays byte-identical to the final implementation tree**). PR creation and CI triggering are **access-gated** for the workspace's fine-grained PAT — verified live by the implementer, not assumed: GraphQL `createPullRequest` → HTTP 403, REST `POST /repos/…/pulls` → HTTP 403, `workflow_dispatch` on `dotnet-ci.yml` → HTTP 403 (same restricted token as prior sessions). The CI push-trigger list does not include this branch name, so no implementation-HEAD CI run exists yet. **Product-owner action (one step):** open the PR via https://github.com/luqizheng/worldview/compare/master...impl/pra-03-g3-hit-testing-v0.1 (browser session, not the PAT) — prepared PR text committed at `docs/map-engine/PRA-03-G3-PR-DESCRIPTION-v0.1.md` (earlier draft in untracked `scratch/g3-impl-pr-body.md`); the `pull_request` CI (base `master` is in the trigger list) then runs on this exact HEAD and its run ID should be appended here. This is a record-completeness gap only — correctness evidence is unaffected (local Debug/Release full suites above, independently reproduced by the reviewer on `dc220fd4`).

### 10.1 Final ledger closure (Taskbook V1.2 / plan.md §10.85)

- **Final implementation tree:** `14c73543347e7727f95acf1c61cbfe753f7549d5` (short `14c73543`). The branch tip at closure (`0bceff3c` plus the closure-record commits) is **docs-only** after it — the production/test code tree is byte-identical to the final tree.
- **Final suites are local, on the final tree itself (not an older HEAD):** Windows Debug **2235/2235** and Windows Release **2231/2231**, both exit 0 (table above). The independent review's own test evidence remains bound to its original head `dc220fd4` (Debug 2232/2232, Release 2228/2228, exit 0) and is **not** substituted by the implementer's post-fix runs.
- **Post-review fix delta re-verified:** `7feeaf46` → `14c73543` touches one numeric test file + four docs; **no production code** — the PASS-with-notes review therefore stands without a production-code re-review.
- **Local verification vs GitHub CI:** the suites above are the recorded correctness evidence (local full-suite runs). GitHub PR CI is a distinct, still-missing evidence class — **FINAL PR CI PENDING**, access-gated until the product owner creates the PR; its run ID is appended here after creation.
- **PR: NOT CREATED** (no PR exists for this branch — checked via the read API on 2026-12-16); integration is **PENDING PRODUCT-OWNER DECISION**. G4/G5 remain NOT AUTHORIZED.
- **Fix-delta independent re-review — PASS-with-notes (COMPLETE, 2026-12-16).** A second fresh-eyes reviewer (explicitly read-only) re-reviewed the post-review fix delta: R-1 F-01 deletion safe with zero assertion loss; R-2 all three pixel fixtures re-derived correct from the production transform (two P3 comment errata found — cap-tip screen 61, not 59; band-center wording — accepted-as-recorded, assertions unaffected); R-3 the F-07 `2e-8·1e300` bound sound under the conservative independent-rounding model (cannot flake); R-4 cross-document consistency pass; R-5 no weakening, zero production code. Full record: review report §5.

## 11. Recorded limitations, errata dispositions and deviations (for the product owner / reviewer)

1. **N-vector layering.** N1/N2/N3/N9 are pinned at the Presentation evaluator/core level (pure map-space semantics); at the full-query level the §10.1 transformable-window guard legitimately pre-empts them with `Indeterminate(RendererTransformFailure)` (their coordinates escape the conservative window). Both layers are tested; the composition is faithful to §10.1 + §10.5 read together.
2. **N4 erratum (design text).** The literal inputs (d = 1e-10 < r = 1.25) classify **Exact** under V0.3 §2.1's closed-interval rule; the printed "NoHit; d = 1e-10 > r" is arithmetically false. The vector's intent (T_map underflow to 0 is a legal exact-only query) is preserved: the literal probe asserts Exact, a far probe asserts NoHit under the same T_map = 0 frame. **A versioned design errata pass is recommended (product-owner authority); the implementation did not change any contract semantics.**
3. **N7 erratum (design text).** binary64 absorbs `MaxValue + 6` back to `MaxValue` (ulp ≈ 1e292), so the printed "P.X + lx overflows to +∞" is false for the default tolerance. The intent (unrepresentable query bounds ⇒ `Indeterminate(UnrepresentableQueryBounds)` while `ScreenToWorld` succeeds) is pinned with T_px = 1e300, which genuinely overflows. Same recommended errata pass.
4. **Ranking keys 4/5 reachability.** Snapshot-backed distinct items always own distinct paint slots, so the footprint-distance and ItemId-ordinal keys (§3 keys 4/5) can never decide between snapshot-backed candidates; they are pinned directly on the public `SceneHitRanking.Compare` with synthetic equal keys. The implemented key ORDER is exactly §3's (paint index before distance), test-pinned.
5. **Point style row "no fill + no stroke"** is unreachable through public constructors (`SceneContentFingerprint.ComputePoint` gate); the evaluator implements the row defensively.
6. **Hairline analytic model** (band half-width 0.5/(Zoom·RenderScaling)) is implemented per V0.3 §2.1/§6 item 4 as the normative analytic semantic; the actual Skia raster footprint is pinned separately by the pixel fixture (one-pixel ring observation). The reviewer's pressure analysis found no false-NoHit window (ε_AA broad-phase coverage or `NumericallyUnsafe` fail-closed in every reachable branch).
7. **Broad-phase completeness safeguard cost.** The N-01/N-02 completeness check scans every eligible item outside the broad-phase set (vertex scans for operand bounds) per query — O(eligible items × vertices), correctness-first for V1's linear index. Caching keyed by the exact frame tuple is the §10.1-sanctioned future optimization.
8. **Fixture notes.** The stroke-only inner-hole "no candidate when 1.0 − d > T" case requires a narrowed tolerance at the design's own radii (T = 6 admits the whole inner disk as Near); the tolerance-edge 1-ULP-outside exclusions become `NarrowingMarginUnprovable` at query level by design (§4.4 uncertain cases ⇒ Indeterminate, not NoHit) and are pinned analytically at evaluator level.
9. **Demo-frame reason choice.** Demo frames yield `Indeterminate(InvalidFrameFields)` (implementation-side extension; the renderer draws demo content instead of formal snapshot content, so a formal-content query cannot answer safely). Recorded per review note F-06; a future contract note may add a dedicated reason value (product-owner authority).
10. **CI run IDs.** PR creation and workflow dispatch are access-gated for the implementer's PAT (verified live, three paths → HTTP 403; see §10). The product owner opens the PR from the pushed branch; the `pull_request` CI run ID is then appended in §10.
11. **File-plan deviation.** V0.1 §11.2's `SceneHitTestSnapshotStalenessTests.cs` has no dedicated file: snapshot-reference/ContentIdentity/ViewportGeneration staleness semantics are covered in `ViewportHitTestFrameTests.cs` (exact-reference echo, generation advancement, same-SCID/different-instance fail-open). With A′ synchronous capture, §9.5's consumer-side validation holds by construction; the result envelope carries the full identity triple for consumers. Deviation recorded per review note F-05.
12. **Final state: PASS (G3 Implementation Task V0.1 acceptance, evidence-determined).** Implementation faithful to V0.3 (fresh-eyes review PASS-with-notes, 13/13 acceptance criteria, zero P1/P2 findings); post-review fixes implementer-verified and independently re-reviewed (fix-delta re-review PASS-with-notes, review report §5); final local full suites on the final implementation tree `14c73543`: Windows Debug **2235/2235**, Windows Release **2231/2231**, both exit 0 (+389/+389 vs the G3 baseline). Pending product-owner steps (handoff, not implementation defects): PR creation (access-gated for the workspace token — compare URL + prepared description delivered, §10), PR CI run ID backfill into §10, N4/N7 design-text errata disposition, and the merge decision. G4/G5 remain NOT AUTHORIZED and were not started.


## 10.2 PR #128 integration and exact-head CI — 2026-12-16

- **PR:** [#128](https://github.com/luqizheng/worldview/pull/128), merged and closed.
- **PR head:** `b224db2d8e9bbe618c8f02010df883e2249d308f` (the PR head advanced from the initially opened commit before CI completed; acceptance is bound to this final head).
- **Exact-head GitHub Actions:** [run 49750673519](https://github.com/luqizheng/worldview/actions/runs/49750673519); `windows-latest / Debug` and `windows-latest / Release` both completed with conclusion `success` on that exact SHA.
- **Merge:** `c37f5cbedf9c8160a3b24f707519de1a163ba810`; GitHub confirms `merged=true`, closed at `2026-12-16T08:18:32Z`.
- **Disposition:** G3 implementation is **INTEGRATED / COMPLETE**. This supersedes the pre-merge pending statements in §10 and Taskbook V1.2; those historical records are not rewritten.
- **Post-merge master CI:** run `49751945250` was in progress immediately after merge and must be checked separately; it is not represented as passed here.
- **G4/G5:** remain **NOT AUTHORIZED**.
