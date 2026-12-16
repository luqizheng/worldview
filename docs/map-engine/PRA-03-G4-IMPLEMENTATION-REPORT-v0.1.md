# PRA-03 G4 Implementation Report V0.1 — Snap Policy and Proposal (Point/Line V1)

- Date: 2026-12-16 (living report, updated per serial phase)
- Task: PRA-03 G4 V1 implementation (product-owner authorization stated in the work order: "已获得产品负责人对 G4 V1 实现的明确授权")
- Design authority: `docs/map-engine/PRA-03-G4-SNAP-POLICY-PROPOSAL-CONTRACT-v0.4.md` (DESIGN ACCEPTED, plan.md §10.95); review resolution V0.2; G4/G5 joint boundary review V0.1 (PASS)
- Implementation branch: `impl/pra-03-g4-snap-policy-v0.1`
- Base: `origin/master` @ `b5759e915f522f54ac0b090f61f0950363b5a19a` (fetched and confirmed 2026-12-16; G3 PR #128 merge `c37f5cbedf9c8160a3b24f707519de1a163ba810` verified ancestor)

## 1. Authorization and scope

G4 V1 only. Scope, prohibitions and acceptance follow the work order exactly: Point (canonical coordinates) and Line (nearest point per existing segment, clamped endpoints) candidates; Polygon vertices/boundaries excluded (contract §10 binding product decision); proposal-only ephemeral results; no UI gesture wiring, no Domain mutation, no persistence/schema, no new dependencies, no generalized concurrency, no G5.

## 2. P0 — Preflight (COMPLETE)

| Item | Evidence |
|---|---|
| Worktree | tracked files clean; pre-existing untracked scratch/log/doc files untouched |
| Remote master | `b5759e91` after `git fetch origin master`; G3 merge confirmed in history via `git merge-base --is-ancestor` |
| G3 PR #128 | **MERGED** 2026-12-16T08:18:32Z, merge commit `c37f5cbe` (verified live via `gh pr view 128`) |
| Branch | `impl/pra-03-g4-snap-policy-v0.1` created from `origin/master` @ `b5759e91` |
| Windows Debug baseline | `dotnet test WorldView.sln -c Debug` → **2235 / 2235 passed, exit 0** (43.4 s) |
| Windows Release baseline | `dotnet test WorldView.sln -c Release` → **2231 / 2231 passed, exit 0** (45.6 s) |
| Source seams re-read | `SceneItems.cs`, `SceneContentModel.cs` (`SceneBounds` inclusive `Overlaps`, `Expand` outward bit-rounding), `SceneSnapshot.cs`, `SceneLayers.cs`, `SnapshotSpatialIndex.cs` (exact-reference binding, ItemId-ordinal order, inclusive AABB query, FIX-01 fail-open), `ViewportFrameInput.cs`, `ViewportTransform.cs`, `MapViewportBinding.CaptureFrame` (:811, single capture point), `ViewportGenerationTracker.cs`, G3 `ViewportHitTest.cs` orchestration pattern, G3 test oracle/fixture patterns |
| Contract conflicts | none found — current source state (G3-integrated master) matches every V0.4 assumption (§11 source-seam audit still accurate; `SceneLayer` still has no visibility flag ⇒ V1 eligibility = MapGeometry formal content filtered to Point/Line) |

## 3. P1–P4 — Production implementation (COMPLETE; two commits)

Commit chain: `4c0deebc` (P1–P4 production core, 12 files, +1196 lines) → `4d1f5982` (P5 test suite + two production refinements made during test bring-up — see §5.3: the scale-safe displacement-bound rewrite in `SceneSnapCompleteness` and the evaluation-set rule restructure in `SceneSnapQuery`; 13 files, +2430/−33). **Net diff vs the baseline `b5759e91`: 23 files, all new (`A`); zero modifications to pre-existing files** — verified via `git diff --name-status b5759e91 HEAD` (no `M` entries ⇒ zero prohibited-seam changes, no csproj/dependency changes, no Domain/Infrastructure/UI/persistence files touched, no G5 files touched).

### 3.1 Presentation engine — `src/WorldView.Presentation/Scene/Snapping/` (12 new files)

G4 is owned by Spatial Presentation / Map Engine (contract §1): the entire engine lives in Presentation with no Avalonia/Skia/Desktop types. `PresentationBoundaryTests` (existing) pins the dependency direction; new public surface only adds Presentation-scoped `SceneSnap*` types.

| File | Content |
|---|---|
| `SceneSnapKinds.cs` | flags enum `Point/Line/All`; no enumeration slot for unapproved candidate families |
| `SceneSnapPolicy.cs` | versioned policy record; `V1Version = "pra-03.g4.snap-policy.v1"`; `V1RecommendedDefaultToleranceLogicalPixels = 8.0` carried as an interaction-policy-layer candidate default (contract §6 — explicitly not an engine constant, engine always takes explicit tolerance); constructor rejects empty/out-of-range kind sets; `EnsureSupportedByEngine` rejects non-V1 versions as InvalidRequest |
| `SceneSnapFrameScalars.cs` | pure-data captured-frame scalars (zoom/camera/width/height), constructor-validated finite/positive. **RenderScaling deliberately absent** (contract §2.4: DPI never enters G4 math) |
| `SceneSnapCandidate.cs` | candidate record: kind, source item, part index, segment-start vertex index, `double?` segment parameter (null for Point), target map position, logical-pixel distance |
| `SceneSnapFailure.cs` | candidate failure diagnostics (`UnrepresentableProjection` / `UnrepresentableSegmentParameter`) |
| `SceneSnapProposal.cs` | ephemeral proposal carrying every §4 field: canonical identity, kind, ItemId + full `SceneItemSource`, part/segment indices, t (null for Point), target map coordinate, logical distance, tolerance, exact snapshot reference, ContentIdentity, ViewportGeneration, policy version |
| `SceneSnapQueryResult.cs` | envelope: `Proposed/NoCandidate/Indeterminate` + proposal + full identity echo (snapshot ref, SCID, generation, policy version, enabled kinds, pointer logical, pointer map (null when unresolvable), tolerance, zoom) + reason + failure list. No fabricated placeholder coordinates |
| `SceneSnapGeometry.cs` (public — mirror surface) | map↔logical transforms **operation-order mirrors** of `ViewportTransform.WorldToScreen/ScreenToWorld` (equivalence pinned by the Desktop 10890-case matrix); normalized scale-safe hypot `max·√(1+(min/max)²)` (no naïve squaring, §8); power-of-two prescaled closed-segment projection: exact `t=0 ⇒ Q=A`, `t=1 ⇒ Q=B` endpoint behavior (§8), interior Q assembled in scaled space (|Q| bounded by segment hull ⇒ unscale cannot overflow), zero-length ⇒ t=0/Q=A as a **Line** candidate (§8, never reclassified as Point) |
| `SceneSnapEvaluator.cs` | per-item narrow phase (Point canonical coordinate; Line per part × per segment), eligibility filtering by enabled kinds, **Polygon and unknown families produce no candidates ever** (§10), strict-total-order comparator (§5.3–5.5): binary64 logical distance ascending → exact tie: Point before Line → ItemId ordinal ascending → part index → segment-start index; `SelectWinner` = enumeration-order-independent strict-min scan |
| `SceneSnapCompleteness.cs` (internal) | broad-phase exclusion proof (see §4.2) |
| `SceneSnapQuery.cs` | engine core orchestration (see §4.1) |

### 3.2 Desktop adapter — `src/WorldView.Desktop/Rendering/ViewportSnapQuery.cs` (1 new file)

Thin frame-bound adapter only: D-3 A′ capture-at-event entry over `MapViewportBinding.CaptureFrame` (the single capture boundary), renderer-mirroring frame guards (width/height/zoom/camera non-finite or non-positive ⇒ `Indeterminate(InvalidFrameFields)`; demo frame ⇒ `InvalidFrameFields` — formal-content queries cannot answer on transient fixture content), null-snapshot vacuous NoCandidate (§9 empty-scene case), then delegation to `SceneSnapQuery`. RenderScaling is never read. No UI gesture wiring; results carry the full freshness identity for consumer-side validation (§7).

## 4. Contract semantics — implementation decisions and recorded interpretations

### 4.1 Ranking value and distance space

Per contract §5.1–5.2 the ranking value is the pointer-to-target Euclidean distance **in viewport logical pixels** through the exact captured frame: targets are evaluated in map space, transformed with the mirror of `WorldToScreen`, and measured against the exact logical pointer. Segment projection parameter t and target Q are computed in **map space** (the space where the segment is defined; §3.1 formula); t is affine-invariant, so the logical-space measurement is consistent. The inclusion test is `distance ≤ tolerance` under plain binary64 numeric order — inclusive, no epsilon, no bucketing (§5.3, §6 boundary tests).

### 4.2 Broad phase, completeness, and the evaluation-set rule (contract §8.4–8.5)

The pointer-centered map AABB is formed with half-extent `toleranceLogicalPixels / frame.Zoom` (RenderScaling excluded) and **outward bit-rounded corners** (`BitDecrement/BitIncrement`); unrepresentable corners (overflow/NaN) make the box unavailable ⇒ all-eligible fallback (§8.5 — an overflowing toleranceMap is not a failure: inclusion is measured in logical pixels, independent of the box). The contract-mandated G2 inclusive `RenderBounds` query is always executed when the box exists and the index is bound (exact-reference binding, FIX-01 fail-open on missing/mismatched index, same-SCID-different-instance refused).

**Recorded implementation decision (narrower than "broad phase truncates, completeness checked separately"):** binary64 conversion rounding makes pure AABB truncation unsound at the ulp level, and the work order forbids "因为截断候选集而返回错误的 NoCandidate". The evaluation set is therefore defined by one uniform sound rule: *every eligible candidate whose RenderBounds inclusively overlaps the query box is evaluated; every candidate outside the box is evaluated unless its exclusion is provable* (`SceneSnapCompleteness`). This is a superset of the broad-phase result set in every case (index results overlap the box by construction), it makes the fail-open path (missing/mismatched index) provably complete rather than merely exhaustive, and it cannot produce a false NoCandidate by truncation. The broad-phase query itself remains contract-mandated and is verified for completeness by the randomized corpus (§5.4).

**Exclusion proof (G3 N-01 discipline, RenderBounds-level — no vertex scans needed):** the algebraic identity `screen(c) − pointer = zoom·(c − Pmap) + E` bounds every rounding contribution: |E| ≤ B with B = Σ over axes of `4u·(|c.轴|界 + |cam轴|)·zoom + ½ulp(半宽) + ½ulp(|p轴 − 半宽|) + ½ulp(|Pmap轴|)·zoom + 2·(½ulp(|c.轴|界) + ½ulp(|cam轴|))`, where |c|界 comes from RenderBounds (narrow-phase targets lie inside). The map lower bound is the axis excess of RenderBounds from the box (conservative BitDecrement); exclusion is asserted only when `BitDecrement(zoom·excess) − B > tolerance`. `zoom·excess` overflow uses the `BitDecrement(MaxValue)` stand-in (sound because B bounds all displacement). Any unestablishable bound ⇒ no exclusion ⇒ the candidate is evaluated. Operand sums at ±MaxValue scale are never formed (scale-safe term-wise accumulation).

### 4.3 Failure semantics (§4/§5.6/§8)

`InvalidRequest` = `ArgumentException` for: non-finite pointer, non-finite or ≤ 0 tolerance (contract §6 requires *positive*; G3's ≥ 0 was a hit-test contract), null policy, unsupported policy version, empty/out-of-range enabled kinds — consistently documented API-contract violations. `Indeterminate` is returned (never a fabricated coordinate, never a silent NoCandidate) when: frame guards fail; pointer→map conversion overflows; a narrow-phase candidate evaluation cannot establish a finite projection/parameter **and** the candidate was not provably outside tolerance (all candidates entering narrow phase already passed the completeness proof, so any evaluation failure is genuinely winner-decisive ⇒ failure propagation beats an otherwise-valid winner — pinned by test). A computed distance that overflows to +∞ is *not* a failure: it is the IEEE result of the contract formula and proves exclusion against any finite tolerance. Zero-length segments are Line candidates with t=0 (§8). Subnormal-span segments may collapse to the endpoint branch with error ≤ |AB| (G3 §10.2-item-2 precedent, pinned by test).

### 4.4 Proposal identity (G4-REV-03)

`BuildIdentity` = `policyVersion|SCID|g<generation>|<ItemId>|point|…` / `…|line|part:<p>|seg:<s>|…` + `|x:<bits16>|y:<bits16>|t:<bits16>`, with bit-level `DoubleToUInt64Bits` encoding and −0 normalized to +0 before encoding. Interaction-scoped deterministic identity; not a Domain identity, not persistent. All §7 freshness fields are carried on both the proposal and the result envelope for consumer-side validation.

## 5. P5 — Independent test evidence (COMPLETE; commit `4d1f5982`)

### 5.1 Oracle independence

`tests/WorldView.Presentation.Tests/Scene/Snapping/SceneSnapOracles.cs` calls **no production snap evaluator, broad-phase query, or shared production numeric helper**. Arithmetic is the test-assembly's exact binary-rational engine (`ExactDouble`, BigInteger mantissa·2^exponent — G3's test infrastructure, itself independent of production). The G4 oracle formulation is independently structured: exact logical transform, **division-free** segment branch/t decisions in logical space (t is affine-invariant; dot/len² expressed as exact dyadic ratios), cross-multiplied exact squared-distance ordering, contract tie rules, analytic winner, and its own inclusive-overlap predicate. `SceneSnapOracleSelfTests` (8 tests) validated the oracle **before** any production evaluator test (G3 P1 discipline), including hand-computed interior/endpoint/zero-length/non-dyadic projections and exact tie constructions.

### 5.2 Required matrix coverage (contract §9 → test files)

| Contract §9 requirement | Tests |
|---|---|
| Point exact/inside/on/outside boundary | `SceneSnapPointTests` — exact hit d=0; inclusive exactly-on (d = T); 1-ulp inside/outside at T=512 (ulp-scale constructions immune to coordinate-absorption); multi-point competition; zoom variation {1,2,0.5,4} |
| Line interior/endpoint clamps/outside/zero-length | `SceneSnapLineTests` — interior t=0.5 exact; non-dyadic t = 120/225 with exact d²=36; clamped t=0/t=1 with exact endpoint targets; pointer exactly at A/B; zero-length-as-Line; subnormal-span collapse error ≤ \|AB\| pinned against the exact oracle |
| Multi-candidate + exact ties + stable identity | `SceneSnapCompetitionAndTieTests` — Point-beats-Line exact tie; two-point ItemId-ordinal tie under controlled identities (shared fixed MapId so ordinal is deterministic) regardless of insertion order; same-item segment-index tie; permutation invariance; repeated-run determinism (identity + values) |
| Enumeration permutation + repeated determinism | same file + corpus permutation test (60 reversed-rebuild cases, winner-field comparison) |
| Zoom and RenderScaling variation | Point zoom theory; Desktop `RenderScalingNeverEntersSnapMath` (1.0/1.5/2.0 identical results); Desktop `ToleranceFollowsLogicalPixelsNotMapUnits` |
| Empty scene / no eligible / all outside | null-snapshot vacuous NoCandidate; Line-only/Point-only gating; all-outside NoCandidate |
| Large/small magnitudes, subnormal, overflow, non-finite, adversarial near-ties, signed zero | `SceneSnapNumericExtremeTests` — camera cancellation at 2^52; provable exclusion vs Indeterminate at ±1e308 (zoom 1 vs 1e16); failure-propagation-beats-valid-winner; MaxValue tolerance; −0 identity canonicalization (byte-equal coordinate segment); 1-ulp coordinate change alters identity bits; toleranceMap underflow (degenerate box) and overflow (all-eligible fallback with correct winner); subnormal pointer offset. Adversarial near-equal distances are covered by the corpus's exact-tie health assertions and the oracle characterization notes below |
| Broad-phase completeness incl. outside-edge targets, corners, rounding, fallback | `ViewportSnapQueryFrameTests` — candidates at logical (−4,400)/(796,400)/(400,−4)/(400,796) outside each viewport edge but d=8 ⇒ Proposed; corner sweep; `ToleranceMapOverflow_AllEligibleFallback`; corpus broad-phase completeness (every analytically in-tolerance candidate — including all ties — must be returned by the pointer-centered G2 query, with the **test constructing the §8 box independently** and using its own overlap predicate) |
| Snapshot/ContentIdentity/ViewportGeneration/PolicyVersion mismatch | `SceneSnapFreshnessTests` (exact-reference echo, same-SCID-different-instance ⇒ stale, generation advance, unsupported version throws) + Desktop identity-echo/stale-generation tests |
| Failure propagation | one undecidable candidate forces Indeterminate even with a valid nearer winner (`FailurePropagation_BeatsValidWinner`) |
| Polygon never candidates | vertex-exactly-at-pointer with a d=7 legal Point ⇒ Proposed(Point); edge through pointer with no other target ⇒ NoCandidate; multi-vertex ring within tolerance ⇒ NoCandidate (no synthetic decomposition) |
| Independent high-precision oracle challenge | the corpus (240 cases, seed 20261216001) requires production = analytic oracle on status, winner item/kind/part/segment and distance (≤1e-12 relative), with corpus-health assertions (≥60 Proposed, ≥10 NoCandidate, ≥1 exact tie exercised). Corpus discipline: integer coordinates ≤ ~40 map units, integer zoom ∈ {1..4}, integer pointer ⇒ distance² integers and binary64 ordering provably equals analytic ordering at these magnitudes (√ monotonicity; separations ≫ ulp for coordinates ≪ 2^51) |

### 5.3 Bring-up record (test-side defects found and fixed during fixture bring-up; no production defects)

1. Oracle `ExactLogical` used `Width` instead of `Width/2` — found by oracle self-checks against hand-computed transforms (the exact engine itself was correct; the oracle formulation was wrong).
2. Line fixtures initially carried logical-pixel coordinates in map slots (map origin = logical viewport center) — a systematic fixture error the oracle disagreement exposed; all fixtures re-derived in map coordinates with hand recomputation.
3. Self-test ratio assertions initially compared raw numerators/denominators against the final ratio values (e.g. d²=16 asserted against the pre-division numerator 2,560,000) — oracle values were exact; assertions corrected to ratio semantics with cross-multiplied final-value checks.
4. Exact-engine self-check: "2^53+1 equals 2^53" asserted Equal — inverted; the exact engine must (and does) distinguish them; binary64 absorption pinned with the rounded decomposition instead.
5. `SameIdentityDifferentInstances` fixture regenerated context per instance (different SCIDs) — fixed to share all context inputs; controlled-identity sources now share a fixed MapId so ItemId-ordinal ties are deterministic.
6. ULP-boundary fixtures at T=8 were absorbed by the w/2 addition (ulp(392) > the 1-ulp step); re-constructed at T=512 where the coordinate ulp is far below the tested step. Camera-cancellation fixture used 2^500 whose ulp (2^448) absorbs −4; moved to 2^52 (ulp = 1).

### 5.4 Oracle characterization notes (for the reviewer)

- Binary64 ranking is the normative V1 semantics (§5). On the well-conditioned corpus and all deterministic fixtures the production binary64 answer equals the analytic answer exactly. Sub-ulp divergences are structurally possible at extreme magnitudes; the suite pins the two behaviors the contract mandates for those regimes: provable map-space exclusion keeps far candidates out of Indeterminate (zoom·excess overflow stand-in path), and unprovable-exclusion + failed evaluation yields Indeterminate rather than a guessed winner. **No unacceptable winner reversal or tolerance misclassification was observed**; no contract amendment trigger fired.
- `ScaledDistance` overflow returns +∞ (IEEE formula evaluation), which proves exclusion against every finite tolerance; it is never saturated to a fabricated finite value (§8).
- Zero-length segments remain Line candidates; subnormal-span collapse error is bounded by |AB| and pinned by test.

## 6. P6 — Final verification (COMPLETE — see §7 table for exact numbers)

All known defects were batch-fixed before the slow full runs (§5.3 items were all fixed before the final full-suite execution). The final suites ran on the exact implementation HEAD with a clean tracked tree.

## 7. Full-solution verification (final tree)

| Suite | Command | Result |
|---|---|---|
| Windows Debug build | `dotnet build WorldView.sln -c Debug` | success (0 errors) |
| Windows Debug tests | `dotnet test WorldView.sln -c Debug --no-build` | **总计 2353 / 失败 0 / 成功 2353 / 已跳过 0** (exit 0) |
| Windows Release build | `dotnet build WorldView.sln -c Release` | success (0 errors) |
| Windows Release tests | `dotnet test WorldView.sln -c Release --no-build` | **总计 2349 / 失败 0 / 成功 2349 / 已跳过 0** (exit 0) |

Baseline deltas: Debug 2353 − 2235 = **+118**; Release 2349 − 2231 = **+118**. Release runs exactly the 4 Debug-only fault-injection tests fewer — same delta as the G3 baseline, consistent with `plan.md` §6.

Commit chain: `4c0deebc` (P1–P4 production core) → `4d1f5982` (P5 tests + the §5.3 production refinements) → records-only commits (this report + plan.md ledger). **Exact implementation HEAD at final-suite execution: `4d1f5982b2e36b9632e1c0472fc9265dfaf1d4d3`** — every commit after it is records-only; the production/test code tree stays byte-identical to `4d1f5982`.

## 8. Recorded deviations, interpretations and errata (for the product owner / reviewer)

1. **Evaluation-set rule** (§4.2): the narrow-phase set is defined by "box-overlap ⇒ evaluate; outside box ⇒ evaluate unless provably excluded", uniformly across bound-index, missing-index and mismatched-index paths. This is a deliberate strengthening of the contract's broad-phase language to make "never a false NoCandidate" *provable* rather than exhaustive; the mandated G2 query is still executed and separately completeness-tested. Recorded as an implementation interpretation — no contract sentence is violated, and the interpretation is stricter than the contract's minimum.
2. **`InvalidRequest` as `ArgumentException`** follows the §4 allowance ("API may throw for programmer-contract violations only if consistently documented") and the G3 precedent. Tolerance must be **positive** (G4 §6) vs G3's non-negative — documented difference, tested.
3. **toleranceMap overflow ⇒ all-eligible fallback, not Indeterminate** (§8.5 wording followed literally; differs from G3's `ToleranceNotRepresentable` because G4's inclusion does not depend on the map tolerance).
4. **Distance measured in logical pixels after map-space geometry** (§4.1) — the contract's §3.1 formula and §5.1 ranking read together; recorded as the implemented interpretation.
5. **t computed in map space** (affine-invariant; identical rational value as the logical-space formulation) — recorded for the oracle's cross-check.
6. **+∞ distance = provable exclusion**, not a failure (§4.3).
7. **8 DIP default** is exposed as `SceneSnapPolicy.V1RecommendedDefaultToleranceLogicalPixels` (policy-layer constant per §6), never read by the engine.
8. **Mirror surface**: `SceneSnapGeometry` transform helpers are public so the Desktop matrix can pin equivalence to `ViewportTransform` (10890 map→logical assertions + roundtrips); G4 adds no new project references.
9. **Zero-length segments** stay Line-kind with t=0 (§8); zero-length-at-point ties resolve by the Point-before-Line rule.
10. **File-plan**: all G4 engine files live under `Scene/Snapping/` (Presentation) — the task's "合理的程序集归属" (Presentation engine + Desktop frame adapter; no Desktop types reverse-imported into Presentation; no Avalonia/Skia in Presentation, pinned by the existing boundary tests).
11. **PR/CI access constraint** (standing, verified live in G3 and unchanged): the workspace token cannot create PRs or dispatch workflows (403). The branch is pushed; the product owner opens the PR via the compare URL and the `pull_request` CI runs on this exact HEAD. **PR: NOT CREATED by the implementer; merge NOT performed** — final state is G4 implementation branch delivered, evidence complete, awaiting independent review.

## 9. Zero-boundary-crossing verification (task P6 差异核查)

`git diff --name-status b5759e91 <final HEAD>`: **23 files, all `A` (new), zero `M`** — no modifications to: any existing source file; any `.csproj`/`.sln` (no dependency changes); Domain/Infrastructure/Application (no Domain mutation or persistence); Desktop UI/controls/gestures (`MapViewportControl` untouched; no gesture wiring); G5 files (renderer culling untouched); project file formats; docs outside this delivery record. `PresentationBoundaryTests` and all pre-existing suites pass unchanged in both configurations.

---
*End of PRA-03 G4 Implementation Report V0.1.*
