# PRA-03 G4 V1 Implementation — Independent Review V0.1

- Date: 2026-12-16
- Review status: **CHANGES REQUIRED — NOT ACCEPTED**
- Reviewed branch: `impl/pra-03-g4-snap-policy-v0.1`
- Base: `b5759e915f522f54ac0b090f61f0950363b5a19a`
- Exact production/test implementation HEAD: `4d1f5982b2e36b9632e1c0472fc9265dfaf1d4d3`
- Records-only branch tip: `41b4d249e4da6160160a646ef4f60b8a241fcc8c`
- Design authority: G4 contract V0.4; accepted resolution V0.2; G4/G5 joint boundary review V0.1.
- Review method: independent source and test inspection through the exact Git object contents. No source files were modified. This review did not execute .NET tests; the implementer's Windows Debug/Release results are recorded as reported evidence, not independently reproduced evidence.
- PR/CI: no PR exists at review time; no `pull_request` workflow run was found for the exact implementation HEAD.

## 1. Executive result

The delivery is well-bounded structurally: 23 files are additions, with no existing files modified; the new engine is placed in Presentation with a thin Desktop frame adapter; no project/dependency, Domain, persistence, UI gesture, or G5 changes were found in the compared file set. The Point/Line-only scope and Polygon exclusion are consistently represented.

However, the implementation is **not accepted** because the independent review found two P1 correctness/contract blockers and three P2 issues. In particular, the candidate-exclusion proof contains a signed-camera error that can understate its error bound, and the required high-precision-vs-binary64 disagreement behavior is neither implemented nor tested. These must be resolved before G4 integration.

## 2. Findings

### G4-IR-01 — P1: displacement bound uses signed camera value instead of its magnitude

**Location:** `WorldView/src/WorldView.Presentation/Scene/Snapping/SceneSnapCompleteness.cs`, lines 59–68 and 89–106.

The proof comment and report formula require the relative-rounding term to bound:

`4u · (|c|_bound + |camera|) · zoom`.

The caller passes `scalars.CameraX` / `scalars.CameraY` directly (lines 61 and 67). `BuildAxisBound` then computes `max(targetAbsBound, camera)` and `min(targetAbsBound, camera)` (lines 93–94), and scales those signed operands (lines 97–103). For a negative camera whose magnitude exceeds the target bound, the second operand is negative; the two terms can cancel or become negative instead of bounding the sum of magnitudes.

This value participates in the proof that an out-of-box item is farther than tolerance (lines 76–80). An underestimated bound can make the proof return true for a candidate that should be evaluated, violating the central no-false-NoCandidate guarantee.

**Required correction:**
- Construct the relative-rounding bound from non-negative magnitudes, including `abs(camera)`, without forming an overflow-prone sum.
- Re-check the complete derivation, not only the argument substitution.
- Add adversarial exact-oracle tests with negative and positive large cameras, asymmetric target/camera magnitudes, and candidates close to the tolerance boundary. Include mirrored-sign cases and assert the proof never excludes an analytically in-tolerance target.
- Preserve fail-open behavior whenever the bound cannot be established.

**Acceptance:** independent mathematical review of the corrected bound plus focused tests and full Debug/Release runs on the resulting exact HEAD.

### G4-IR-02 — P1: required high-precision disagreement → Indeterminate behavior is not implemented or covered

**Location:** G4 contract V0.4 §§5 and 9; `SceneSnapGeometry.TryMapToLogical`; `SceneSnapEvaluator.Compare`; `SceneSnapRandomizedOracleTests.cs` lines 16–18 and 30–72; implementation report §5.2 and §5.4.

The contract's required matrix explicitly includes cases where higher-precision oracle ordering differs from binary64 ordering, with the required outcome **Indeterminate**. The production evaluator currently computes ordinary binary64 transformed coordinates/distances and ranks them directly; there is no uncertainty/error interval or other mechanism to detect a higher-precision winner reversal. The randomized corpus deliberately uses small integer coordinates, integer zooms and integer pointers so that binary64 and exact-rational ordering agree. The report acknowledges that sub-ULP divergences are structurally possible, but does not exercise a constructed disagreement case.

A concrete Point-only adversarial shape is available: with width 800, camera 0, zoom 1 and pointer X=400, compare map X=1 with map X=`Math.BitIncrement(1.0)`. The binary64 transform `400 + x` can round both targets to the same logical coordinate, while the independent exact-rational transform distinguishes their distances. If the stable identity tie-break favors the farther point, the current evaluator returns that point as Proposed; the contract requires Indeterminate for this oracle disagreement.

**Required correction:**
- Add an independent exact-oracle fixture that proves a binary64/exact ordering disagreement and a separate tolerance-boundary misclassification case.
- Implement a conservative production uncertainty test (for example, bounded error intervals around transformed coordinates/distances) that returns Indeterminate whenever the correct winner or tolerance classification cannot be established under the contract.
- Do not silently treat a binary64 tie as a proven exact tie when the higher-precision ordering is unresolved.
- Add tests proving normal, well-separated cases still return Proposed and ambiguous cases return Indeterminate.

**Acceptance:** explicit disagreement fixtures must fail against the current implementation and pass after correction; update the implementation report's oracle characterization to state the demonstrated cases and outcomes.

### G4-IR-03 — P2: unsupported policy versions bypass validation on adapter early-return paths

**Location:** `WorldView/src/WorldView.Desktop/Rendering/ViewportSnapQuery.cs`, lines 55–61 and 67–90.

The adapter says policy-version validation is delegated to the core (line 61). However, malformed-frame and demo-frame paths return Indeterminate before entering the core (lines 69–81), and the null-snapshot path returns NoCandidate before entering the core (lines 85–88). Therefore an unsupported `SceneSnapPolicy.Version` can produce a successful NoCandidate or a frame Indeterminate instead of the contract's InvalidRequest/ArgumentException.

The existing unsupported-version test exercises a normal non-null valid frame, so it reaches the core and does not cover these short-circuits.

**Required correction:** validate policy version and enabled kinds at the adapter boundary before any frame/demo/null-snapshot early return (prefer a shared validation method to avoid divergent rules). Add tests for unsupported versions on null snapshot, malformed frame and demo frame.

### G4-IR-04 — P2: subnormal line coordinates overflow the scale factor

**Location:** `WorldView/src/WorldView.Presentation/Scene/Snapping/SceneSnapGeometry.cs`, lines 90–108.

The code computes a floating scale factor as `Math.ScaleB(1.0, -(Math.ILogB(m) + 1))`. For a subnormal maximum magnitude (for example `double.Epsilon`), `Math.ILogB(m)` is -1074 and the requested scale is (2^{1073}), which is not representable as a finite `double`. The scale becomes infinity; multiplying zero or subnormal coordinates by it can produce NaN/Infinity and force an Indeterminate result even for a simple finite segment whose nearest point is readily representable.

The current subnormal test exercises a tiny pointer offset against a Point, not a subnormal Line segment. The report's subnormal-span Line fixture covers collapse-to-endpoint behavior but does not establish this minimum-subnormal scaling path.

**Required correction:** use exponent-scaled operands and inverse scaling without requiring the scale factor itself to be representable, or explicitly document and prove why this input must be Indeterminate under the contract. Add minimum-subnormal and mixed-normal/subnormal Line tests against the exact oracle.

### G4-IR-05 — P2: G2 query result is computed but never consumed

**Location:** `WorldView/src/WorldView.Presentation/Scene/Snapping/SceneSnapQuery.cs`, lines 74–105.

The result of `index.Query` is assigned to `broadPhase` (lines 75–87), but that value is never read. The evaluation set is built by scanning `eligibleEntries` and independently testing `RenderBounds.Overlaps(queryBox)` (lines 94–105). Consequently the G2 query is currently a redundant scan; it does not determine candidate membership. The report describes this as a deliberate stronger completeness rule, but the implementation should make the relationship explicit and avoid carrying an unused broad-phase result.

**Required correction:** either construct the evaluation set from the G2 result plus a separately verified set of not-provably-excluded omitted entries, or simplify the code and document why the G2 query is only a diagnostic/completeness check and what measurable purpose it serves. Do not claim that the index reduces narrow-phase candidate enumeration unless the result is actually used.

This is a P2 efficiency/clarity issue, not by itself a demonstrated result-correctness defect.

## 3. Positive observations

- The compared implementation diff contains 23 added files and no modifications to pre-existing files.
- Presentation owns the geometric evaluator; the Desktop adapter does not introduce reverse dependencies into Presentation.
- Polygon candidates are excluded; Point and Line candidate identity, segment indexing, endpoint behavior, and Point-before-Line tie policy are represented.
- Proposal results carry snapshot reference, content identity, viewport generation and policy version.
- No G5, UI gesture, Domain mutation, persistence/schema or dependency changes were found in the compared file list.
- The implementer's reported Windows Debug 2353/2353 and Release 2349/2349 results are bound to the stated exact implementation HEAD in the report. They were not independently rerun in this review environment.

## 4. Required next step

Return the implementation to the author for G4-IR-01 and G4-IR-02 correction, plus the P2 fixes/tests above. Keep the implementation branch unmerged. After a corrected exact HEAD is pushed:
1. Re-run the complete Windows Debug and Release suites after batching known fixes.
2. Update the implementation report with exact HEAD-bound evidence.
3. Open the PR and obtain its exact-head CI evidence.
4. Request a fresh independent review against the corrected diff.

**Final disposition: BLOCKED / CHANGES REQUIRED. G4 is not accepted for integration. G5 remains NOT AUTHORIZED and must not start.**
