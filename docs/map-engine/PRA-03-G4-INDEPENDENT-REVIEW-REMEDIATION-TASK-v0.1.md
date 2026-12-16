# PRA-03 G4 V1 — Independent Review Remediation Task V0.1

- Status: **REMEDIATION AUTHORIZED / SOURCE FIXES PENDING**
- Review baseline: `impl/pra-03-g4-snap-policy-v0.1` at records-only tip `41b4d249e4da6160160a646ef4f60b8a241fcc8c`
- Exact reviewed implementation/test HEAD: `4d1f5982b2e36b9632e1c0472fc9265dfaf1d4d3`
- Independent review: `docs/map-engine/PRA-03-G4-IMPLEMENTATION-INDEPENDENT-REVIEW-v0.1.md` on `review/pra-03-g4-v1-independent-review`
- Design authority: `docs/map-engine/PRA-03-G4-SNAP-POLICY-PROPOSAL-CONTRACT-v0.4.md`
- Work branch: `fix/pra-03-g4-independent-review-remediation`
- Product decision: fix all findings in one batch, then run complete Windows Debug and Release suites. Do not run slow full suites between individual fixes.

## 1. Scope and execution order

Resolve all five findings G4-IR-01 through G4-IR-05 in this one remediation batch. P1 findings must be corrected first in code, but do not run the slow full solution test suite until all known fixes and focused tests are complete.

No G5 work is authorized. No merge is authorized.

## 2. Required remediation

### R1 — G4-IR-01 (P1): repair the broad-phase exclusion error bound

File: `WorldView/src/WorldView.Presentation/Scene/Snapping/SceneSnapCompleteness.cs`.

The reviewed implementation passes signed `CameraX/CameraY` to `BuildAxisBound`; the implementation uses signed max/min operands where the proof requires magnitude bounds. This can cancel terms and understate the conservative displacement bound.

Requirements:
- Re-derive the complete bound from the actual binary64 operation sequence in `TryPointerToMap`, `TryMapToLogical`, and query-box construction. Do not apply a superficial `Math.Abs(camera)` substitution without checking the remaining max/min, ulp and accumulation inequalities.
- Every term representing an operand magnitude must be non-negative.
- Never form overflow-prone magnitude sums directly; use rigorously conservative scaled/term-wise accumulation.
- Any NaN, overflow, underflow that invalidates the proof, or unestablished inequality must return “cannot prove outside” so the item is evaluated.
- Add independent exact-rational adversarial tests for positive/negative mirrored cameras, camera magnitude larger than target magnitude, target magnitude larger than camera magnitude, asymmetric signs, large finite magnitudes, and candidates exactly/just inside the tolerance boundary.
- Assert that no analytically in-tolerance candidate can be excluded by the proof.

Acceptance: documented derivation review plus all focused adversarial tests pass.

### R2 — G4-IR-02 (P1): detect binary64 uncertainty and return Indeterminate

Files:
- `SceneSnapGeometry.cs`
- `SceneSnapEvaluator.cs`
- `SceneSnapQuery.cs`
- `SceneSnapOracles.cs` and G4 snapping tests.

The contract requires Indeterminate where higher-precision oracle evidence shows that binary64 cannot establish the winner or tolerance classification. Current production evaluation ranks binary64 results without a conservative uncertainty test; existing randomized corpus deliberately avoids such cases.

Requirements:
- Add explicit independent exact-rational fixtures that demonstrate (a) a binary64 tie/order reversal against exact ordering and (b) a tolerance-boundary classification ambiguity.
- The exact oracle must remain test-only and must not be called by production.
- Implement a conservative production uncertainty/error-bound mechanism over the captured-frame transform, segment projection, logical distance, candidate ordering and tolerance comparison.
- Return Indeterminate whenever the production result cannot prove the winning candidate and inclusive tolerance classification under the contract. Do not convert an unresolved binary64 tie into a proven exact tie.
- Preserve Proposed for clearly separated, well-conditioned cases.
- Tests must first demonstrate the new adversarial fixtures fail against the reviewed implementation and then pass after the fix.
- Update the implementation report's oracle characterization. Do not continue to state that no unacceptable divergence was observed without recording the newly constructed cases and their outcomes.

Acceptance: explicit exact-oracle disagreement and tolerance-boundary fixtures return Indeterminate; well-separated controls remain Proposed; no contract amendment is made implicitly.

### R3 — G4-IR-03 (P2): validate policy before adapter early returns

File: `WorldView/src/WorldView.Desktop/Rendering/ViewportSnapQuery.cs`.

Requirements:
- Validate null policy, supported policy version, and enabled-kind validity before malformed-frame, demo-frame, and null-snapshot short-circuit branches.
- Prefer one shared validation routine so adapter and core cannot drift.
- Add unsupported-version tests for null snapshot, malformed frame, and demo frame; add enabled-kind invalidity equivalents if applicable under the existing contract.
- Preserve existing frame and empty-scene result semantics for valid policies.

Acceptance: invalid policy is always rejected consistently, independent of frame/snapshot branch.

### R4 — G4-IR-04 (P2): handle minimum-subnormal line coordinates safely

File: `WorldView/src/WorldView.Presentation/Scene/Snapping/SceneSnapGeometry.cs`.

Requirements:
- Remove dependence on constructing a finite scale factor that may require (2^{1073}) for subnormal inputs.
- Use an exponent-safe strategy that handles normal and subnormal operands without introducing NaN/Infinity from a non-representable scale factor.
- Retain exact endpoint behavior, zero-length Line identity and [0,1] segment parameter clamping.
- Add tests for `double.Epsilon`, a segment whose endpoints are minimum-subnormal values, mixed normal/subnormal coordinates, and pointer positions at/near each endpoint; compare outcomes with the independent exact oracle.
- If any such case is intentionally Indeterminate, prove that this follows from the contract rather than from an avoidable intermediate overflow.

Acceptance: focused subnormal-Line matrix passes and does not regress existing extreme-value tests.

### R5 — G4-IR-05 (P2): make G2 broad-phase result purposeful

File: `WorldView/src/WorldView.Presentation/Scene/Snapping/SceneSnapQuery.cs`.

The G2 `index.Query` result is currently assigned but unused; candidate membership is rebuilt by scanning all eligible entries.

Requirements:
- Preserve the completeness rule: every eligible item overlapping the query box is evaluated; an outside item is skipped only when the exclusion proof succeeds; otherwise it is evaluated.
- Make the G2 result participate in the candidate-set construction, with exact snapshot/item identity checks, and add the separately proven non-excludable omitted items; OR simplify/remove the redundant query only if the contract and design authority permit and document the revised interpretation explicitly.
- Do not claim the index reduces candidate enumeration unless it demonstrably does.
- Preserve deterministic result order semantics; the evaluator's strict comparator, not index enumeration order, chooses the winner.
- Add tests proving indexed and fail-open paths produce identical outcomes, including same-SCID/different-instance mismatch.

Acceptance: no unused broad-phase result; no false exclusion; deterministic equality between indexed and fail-open paths.

## 3. One-batch verification

After all five findings and all focused tests are addressed:

1. Build Windows Debug and Release.
2. Run the complete Windows Debug suite.
3. Run the complete Windows Release suite.
4. Record exact command lines, exit codes, totals, skipped/failed counts, environment and exact code/test HEAD.
5. Compare against baseline counts (Debug 2235, Release 2231) and reviewed implementation counts (Debug 2353, Release 2349); explain any delta.
6. Ensure every test result is from the exact code/test HEAD recorded in the report. Any code/test change after the run invalidates the evidence and requires rerun.
7. Update the implementation report with remediation mapping R1–R5 and evidence.
8. Update root `plan.md` only after actual remediation and test evidence exist; do not mark G4 accepted yet.

## 4. Required boundary checks

- G4 remains Point + Line only; Polygon vertices and boundaries remain excluded.
- No UI gesture wiring, Domain mutation, persistence/schema, project format or new dependencies.
- Presentation remains free of Avalonia/Skia dependencies.
- No G5 files or renderer-culling work.
- No merge or integration until a fresh independent review accepts the corrected exact HEAD.

## 5. Delivery state

Expected output is a corrected implementation branch with a precise HEAD, full Debug/Release evidence, updated implementation report and a fresh-review-ready diff. Stop at **DELIVERED / PENDING SECOND INDEPENDENT REVIEW**.
