# PRA-03 G4 V1 Remediation — Second Independent Review V0.1

- Date: 2026-12-17
- Review status: **PASS — REMEDIATION ACCEPTED**
- Reviewed work branch: `fix/pra-03-g4-independent-review-remediation`
- Exact production/test HEAD: `445d099e6fca80a4483a095cc7a445104f507428`
- Records-only branch tip reported by implementer: `8cc48a1f` (not used as the code-review target)
- Review base: `4d1f5982b2e36b9632e1c0472fc9265dfaf1d4d3`
- Design authority: `docs/map-engine/PRA-03-G4-SNAP-POLICY-PROPOSAL-CONTRACT-v0.4.md`
- Review method: direct read-only inspection of the exact GitHub file contents, compare metadata, implementation report, remediation task, accepted contract, previous independent review and new tests. No source files were modified on the work branch.
- Test execution: this review environment did not independently run .NET. Windows Debug/Release results are accepted as implementer-reported, exact-HEAD-bound evidence, not independently reproduced evidence.

## 1. Executive result

**PASS. All five findings G4-IR-01 through G4-IR-05 are adequately addressed in the reviewed source and focused tests.**

The remediation diff from the reviewed implementation HEAD contains the expected G4-only production and test changes, plus the implementation report, remediation task and plan ledger update. No G5, Domain, persistence, UI-gesture, project dependency or solution-file change appears in the compare result.

G4 remains Point + Line only. Polygon vertices and boundaries remain excluded. The result remains an ephemeral read-only proposal; no Domain mutation, persistence or UI gesture integration was introduced.

## 2. Finding-by-finding disposition

### R1 / G4-IR-01 — PASS

`SceneSnapCompleteness` now supplies non-negative magnitudes for both target bounds and camera operands. The relative term is accumulated term-wise rather than constructing an overflow-prone magnitude sum. ULP allowances include a subnormal floor; each conservative accumulation is rounded outward with `BitIncrement`. Any non-finite intermediate or unestablished finite bound returns “cannot prove outside”, causing evaluation rather than candidate exclusion.

The new adversarial suite covers mirrored positive/negative cameras at ordinary, large and extreme magnitudes; negative-camera dominance; target-magnitude dominance; asymmetric camera signs; overlapping and just-outside bounds; and full-query comparisons against the independently structured exact test oracle. The tests exercise both the direct exclusion proof and the end-to-end no-false-NoCandidate property.

The signed-camera cancellation defect from G4-IR-01 is removed. The revised bound is materially different from a superficial sign substitution: the implementation comment records the operation-level error inventory, term-wise scaling and fail-open rule.

### R2 / G4-IR-02 — PASS

`SceneSnapExact` is a production-internal certification mechanism based on exact dyadic values and BigInteger rational comparisons. It does not replace the normative binary64 candidate values or comparator. It verifies per-candidate tolerance classification and certifies that the binary64-selected winner is also an exact nearest candidate; it rejects a strict binary64 ordering when the exact distances are tied. Any contradiction returns `Indeterminate` with `NumericalDisagreement` / `NumericUncertainty`.

The new focused tests include:
- a binary64 tie whose stable identity key selects the exact-farther candidate;
- the same tie where the key selects the exact-nearer candidate;
- a binary64-inclusive / exact-outside tolerance-boundary disagreement;
- an exact-on-boundary inclusive control;
- well-separated Proposed and NoCandidate controls.

The test-side exact oracle remains separately implemented and does not call production snapping helpers. The production certification is therefore not being used as its own test oracle. This resolves the previous missing disagreement behavior without silently changing the contract's binary64 ranking semantics.

### R3 / G4-IR-03 — PASS

The Desktop adapter invokes the shared `SceneSnapPolicy.EnsureValidForEngine()` before malformed-frame, demo-frame and null-snapshot early returns. The Presentation core uses the same validation entry point. Focused tests verify unsupported versions throw on all three adapter branches and that valid-policy early-return semantics remain unchanged.

### R4 / G4-IR-04 — PASS

`TrySegmentProjection` now scales each operand with `Math.ScaleB` using the computed exponent, rather than constructing a scale factor that can overflow for minimum-subnormal inputs. The inverse scaling also uses `Math.ScaleB`. Endpoint identity, clamping and zero-length Line behavior remain explicit.

The new test matrix covers minimum-subnormal endpoints, interior projections with subnormal coordinates, all-subnormal coordinates, zero-length segments, mixed normal/subnormal values, endpoint clamps and full-query outcomes cross-checked against the independent exact test oracle. The intentionally Indeterminate deep-subnormal tolerance case is distinguished from the removed intermediate-scale overflow and is explained in the test.

### R5 / G4-IR-05 — PASS

The G2 query result now participates directly in evaluation-set construction. Returned entries are checked against the exact current snapshot's eligible item references and inclusive query-box overlap. An inconsistency discards the index result and falls back to the complete eligible set. Omitted entries are skipped only when the completeness proof establishes they are outside tolerance.

Focused tests compare indexed, missing-index fail-open and same-SCID/different-instance fail-open outcomes, including winner identity and geometry; an enumeration-order test confirms deterministic selection. The previously unused broad-phase result is now consumed.

## 3. Structural and scope verification

Compare `4d1f5982b2e36b9632e1c0472fc9265dfaf1d4d3...445d099e6fca80a4483a095cc7a445104f507428` reports 18 changed paths:
- 8 existing G4 production files modified;
- 1 G4 production file added (`SceneSnapExact.cs`);
- 5 focused G4 test files added;
- implementation report and remediation task added;
- `plan.md` updated.

No `.csproj`, `.sln`, dependency manifest, Domain, persistence, UI gesture, project-format or G5 renderer-culling path is present in the compare result.

The exact reviewed code/test HEAD is `445d099e6fca80a4483a095cc7a445104f507428`. The reported records-only tip does not change the code/test tree and is not substituted for the exact review target.

## 4. Verification evidence and limitations

The implementer reports, on Windows 10.0.26300 x64 with .NET SDK 11.0.100 and a clean tracked tree, against exact code/test HEAD `445d099e6fca80a4483a095cc7a445104f507428`:
- Debug: `dotnet test WorldView.sln -c Debug --no-build` — 2397/2397, exit 0.
- Release: `dotnet test WorldView.sln -c Release --no-build` — 2393/2393, exit 0.
- Delta from the reviewed implementation: +44/+44, matching the 44 new remediation tests.
- Debug/Release difference remains four Debug-only fault-injection tests.

These results are recorded as supplied evidence. This review did not independently execute the .NET build or test suites. No PR was present in the supplied delivery, so no PR-head CI evidence was assessed or required for this source-level remediation review.

## 5. Final disposition and integration gate

**Second independent review: PASS. G4 remediation accepted.**

This review accepts the corrected implementation for the next integration gate; it does not itself merge or integrate the branch. Product-owner integration remains a separate action.

- G4 implementation: **REMEDIATION ACCEPTED / READY FOR PRODUCT-OWNER INTEGRATION**.
- G4 Polygon scope: unchanged — excluded.
- G5: **NOT AUTHORIZED**. The serial plan remains G4 integration first; only after that may G5 implementation be separately authorized.
- No merge was performed by this review.
