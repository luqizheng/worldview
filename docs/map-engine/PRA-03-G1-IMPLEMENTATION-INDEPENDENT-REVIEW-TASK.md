# PRA-03 G1 Predicate Implementation — Independent Fresh-Clone Review Task

**Task status:** READY FOR INDEPENDENT EXECUTION  
**Review target PR:** [#102](https://github.com/luqizheng/worldview/pull/102)  
**Fixed implementation/test HEAD:** `e747837b9878e8c445656a2219a497a1d299ae31`  
**Target base:** `master` @ `02574fd5bf176fc25eb8ac5b1b09917726decf91`  
**Exact-head Windows CI:** [run 47560220620](https://github.com/luqizheng/worldview/actions/runs/47560220620) — success  
**Review type:** independent source + test + fresh-clone verification; not implementation work.

---

## 1. Mission and independence boundary

Perform a new, independent review of the **implemented** PRA-03 G1 dual-branch identity admission predicate at the exact fixed HEAD above. The purpose is to determine whether the five previously open P2 findings are genuinely closed by the implementation and its tests, not merely whether the implementation matches its own PR description.

This review MUST be performed by an agent/reviewer who did not author PR #102 and who does not reuse the implementation agent's checkout, working tree, build output, test output, or conclusions. Use a new temporary directory and a fresh clone. Do not modify PR #102, its source branch, or production code during this review.

**Do not merge PR #102. Do not close any P2 finding by inference from green CI.** The reviewer may recommend PASS/FAIL/BLOCKED per finding, but only an evidence-backed independent report can support a subsequent gate decision.

The reviewer must treat the repository's `plan.md` as the rules ledger and read it first at the fixed checkout.

## 2. Fixed review object — no SHA drift

The review object is exactly:

- Repository: `https://github.com/luqizheng/worldview.git`
- PR: #102
- Head branch: `feat/pra-03-g1-predicate-subgate`
- Head SHA: `e747837b9878e8c445656a2219a497a1d299ae31`
- Base branch: `master`
- Base SHA: `02574fd5bf176fc25eb8ac5b1b09917726decf91`
- PR is open and marked Ready for review; it is not merged.

If PR #102's live head is not the fixed SHA at review start, STOP. Do not silently review a newer or older commit. Ask for a new fixed review target and CI evidence.

The PR changes these files (review the actual diff; this list is an initial inventory, not a substitute for `git diff`):

1. `WorldView/src/WorldView.Application/UseCases/ReadMapSceneProjectionSourceUseCase.cs`
2. `WorldView/src/WorldView.Domain/Maps/ProfileAdoptionValidator.cs`
3. `WorldView/src/WorldView.Domain/Maps/SpatialReferenceAdmissionPredicate.cs`
4. `WorldView/src/WorldView.Domain/Maps/SpatialReferenceDefinition.cs`
5. `WorldView/src/WorldView.Infrastructure/Persistence/CoreDomain/SqliteCoreDomainDatabase.cs`
6. `WorldView/tests/WorldView.Domain.Tests/Maps/ProfileAdoptionValidatorTests.cs`
7. `WorldView/tests/WorldView.Domain.Tests/Maps/SpatialReferenceAdmissionPredicateMatrixTests.cs`
8. `WorldView/tests/WorldView.Domain.Tests/Maps/SpatialReferenceAdmissionPredicateTests.cs`
9. `WorldView/tests/WorldView.Domain.Tests/Maps/SpatialReferenceRulesTests.cs`
10. `WorldView/tests/WorldView.Domain.Tests/TestDoubles/FakeCoreDomainDatabase.cs`
11. `WorldView/tests/WorldView.Infrastructure.Tests/Persistence/CoreDomain/ProfileAdoptionPersistenceTests.cs`
12. `docs/map-engine/PRA-03-IMPLEMENTATION-TASKBOOK-v0.5.md`
13. `plan.md`

Any additional changed file at the fixed SHA must be reviewed and explained. Any expected file missing from the actual diff must be called out.

## 3. Fresh-clone protocol (mandatory)

Use a clean environment and execute equivalent commands:

```bash
set -euo pipefail
tmp="$(mktemp -d)"
git clone https://github.com/luqizheng/worldview.git "$tmp/worldview"
cd "$tmp/worldview"
git fetch origin master
git fetch origin pull/102/head:refs/remotes/origin/pr-102
git checkout --detach e747837b9878e8c445656a2219a497a1d299ae31
test "$(git rev-parse HEAD)" = "e747837b9878e8c445656a2219a497a1d299ae31"
test -z "$(git status --porcelain)"
```

Record:
- clone timestamp and clone URL;
- `git rev-parse HEAD`, `git status --short`;
- `git merge-base HEAD origin/master` and verify it is the intended base;
- `git diff --stat origin/master...HEAD` and the full changed-file list;
- PR live head/base/state from GitHub, independently checked before and after review;
- exact-head workflow run state and head SHA.

Read the entire `plan.md` first. Then read, in full:
- `docs/map-engine/PRA-03-G0-P2-CLOSURE-01.md`;
- `docs/map-engine/PRA-03-IMPLEMENTATION-TASKBOOK-v0.5.md`;
- all PR #102 source and test diffs;
- relevant callers and authoritative persistence/read paths, not only changed files.

Re-derive the specification from CLOSURE-01 and the V0.5 taskbook. Do not take the PR body, implementation comments, test names, or this task's summaries as proof.

## 4. Required independent test execution

Run focused predicate/adoption tests first, then the complete solution suite in both configurations. At minimum execute the same commands used by `.github/workflows/dotnet-ci.yml`:

```bash
dotnet restore WorldView.sln
dotnet build WorldView.sln --configuration Debug --no-restore
dotnet test WorldView.sln --configuration Debug --no-build --no-restore -- --show-slowest-tests 20
dotnet build WorldView.sln --configuration Release --no-restore
dotnet test WorldView.sln --configuration Release --no-build --no-restore -- --show-slowest-tests 20
```

If the environment is not Windows, state that limitation and do not represent the local run as Windows verification. Re-query the GitHub Actions run for the exact fixed HEAD; report its jobs and conclusions. Record exact commands, SDK/runtime, OS, test counts, failures, skips, and logs/artifacts needed to reproduce. Do not transfer test evidence from a different SHA.

The existing CI evidence is:
- Debug: 1,751 passed, 0 failed, 0 skipped.
- Release: 1,747 passed, 0 failed, 0 skipped.
- Exact-head workflow: 47560220620, head SHA must be independently confirmed.

These are prior evidence to verify, not a substitute for the reviewer's own execution.

## 5. Per-finding independent verification — all five mandatory

For every finding, return exactly one verdict: **PASS**, **FAIL**, or **BLOCKED**. A PASS requires source evidence, the relevant test evidence, and a clear explanation of why the original counterexample is no longer possible. Cite exact file paths and line ranges at the reviewed SHA. Do not combine findings into one overall statement.

### 5.1 R1-P2-01 — canonical Branch A identity is fully constrained

Verify all A1–A10 requirements in CLOSURE-01 §2.1 against actual implementation and call graph:

- A1 explicit authoritative Project context; reject project mismatch.
- A2 definition self-fingerprint integrity is validated, and integrity is not confused with canonical-default identity.
- A3 exact canonical coordinate frame and all specified null/empty/default values.
- A4 map-scoped SpatialReferenceId is bound to the requested Map.
- A5 exact DefinitionVersion.
- A6 no PrecisionProfile.
- A7 canonical measurement-capabilities JSON.
- A8 canonical built-in provenance JSON.
- A9 fingerprint equivalence to the canonical factory output, including timestamp independence.
- A10 definition identity is the exact SpatialReferenceId bound by the authoritative Map record, not merely a caller-supplied MapId or a self-reported definition field.

Review the MapRecord overload and every call site. Confirm the real scene-projection source resolves the definition from the authoritative Map binding before the predicate is called. Confirm write-boundary callers pass explicit ProjectId and MapId. Search the entire repository for stale overloads, bypasses, or alternate paths.

Verify NA-01…NA-08 each asserts its expected first failing check and genuine positive controls cover canonical factory output, timestamp variance, semantic canonical JSON whitespace variants, and authoritative binding.

Re-derive the original R1 E1–E5 counterexamples and demonstrate each is rejected for the intended reason. A test that only asserts generic rejection is insufficient.

### 5.2 R1-P2-02 — dual-branch admission is complete, mutually exclusive, and fail-closed

Verify the predicate admits exactly:
- Branch A: canonical built-in default, with A1–A10 satisfied; OR
- Branch B: valid Profile Adoption descendant, with the complete B1–B17 checks satisfied.

The normative evaluation order is binding and MUST be exactly:

`B1 → B2 → B3 → B4 → B5 → B6 → B8 → B14 → B9 → B11 → B12 → B15 → B16 → B17 → B13 → B7 → B10`.

Verify B10 is the fail-closed catch-all, not a success path or permissive fallback. Verify all provenance-dependent member reads occur only after B8 and B14 have made parsing/member access safe. Verify B13 runs before B7. Verify Branch A and Branch B are mutually exclusive in both directions.

Verify:
- genuine one-hop v2 adoption accepted;
- genuine two-hop v3 adoption accepted;
- Branch A is rejected by Branch B and accepted by Branch A;
- Branch B is rejected by Branch A and accepted by Branch B;
- a record matching neither branch yields no identity mapping;
- `ProjectionDefinition.NotConfigured` remains unchanged and no synthetic `Configured` identity is created.

Review all callers and the projection source to ensure the predicate is used at the intended authoritative boundary, without bypasses or premature identity mapping.

### 5.3 R2-P2-01 — digest input, persisted canonical bytes, and delivered bytes agree

Independently trace the entire generation/write/read path:

1. Profile Adoption provenance construction.
2. Canonicalize-then-hash at the single authorized generation point.
3. Definition normalization and persistence.
4. SQLite `provenance_json` raw column.
5. Authoritative read mapping and validation/normalization.
6. Predicate receives the authoritative validated record and hashes its as-delivered `ProvenanceJson`.

Verify the digest is minted over exactly:
`SHA256(UTF8(FieldManifestCanonicalizer.Canonicalize(provenance)))[..16]`,
and the exact canonical text is the text persisted. Ensure there is no remaining pre-canonicalization hash, duplicate digest minting authority, or alternate verifier representation.

Verify IB-01/IB-02 are genuine integration tests that:
- call the real Profile Adoption use case/transaction;
- persist into real SQLite;
- re-read via the authoritative Map binding and definition read chain;
- pass the actual returned record to the predicate;
- compare the same record's raw SQLite `provenance_json` column with the delivered `ProvenanceJson` byte-for-byte;
- prove `FieldManifestCanonicalizer.Canonicalize(raw) == raw`;
- prove `SHA256(UTF8(raw))[..16]` equals the ID digest;
- prove Branch B admission succeeds for the genuine record.

Do not accept a predicate-only constructed record, fake database, direct call to `SpatialReferenceRules.Validate`, or separate unrelated fixtures as IB-01/IB-02. Confirm the test's raw query scopes to the correct project/SpatialReferenceId and cannot accidentally read a different row.

Respect the P3-02 boundary: JCS-equivalent persisted storage-form variants are normalized-and-admitted by the authoritative read boundary; they MUST NOT be claimed to fail closed. Content-changing tampering without a fingerprint update must fail at the read boundary before the predicate. B13 validates predicate-input canonicality/ASCII, not forensic raw SQLite bytes.

### 5.4 R2-P2-02 — profile identity/version pair and all generation consistency clauses

Verify B11 checks both:
- `PrecisionProfile.ProfileId == $"profile-{mapId:N}-v{DefinitionVersion}"` (ordinal);
- `PrecisionProfile.Version == DefinitionVersion`.

Verify B12 implements all seven profile/provenance consistency clauses, not just token shape:
1. profile NumericRepresentation equals `decimal-fixed/{N}`;
2. provenance `derivation.numericRepresentation` is a JSON String and ordinal-equal;
3. profile RoundingMode equals `MidpointRounding.ToEven`;
4. provenance `derivation.roundingMode` is JSON String and equals `ToEven`;
5. profile T formats exactly to `derivation.t`;
6. profile Q formats exactly to `derivation.maximumAbsoluteQuantizationError`;
7. profile S formats exactly to `source.s.value`.

Confirm token kind is checked before string value comparison. Confirm `decimalPlaces` is JSON Number only, canonical nonnegative base-10 integer raw spelling, no sign/leading zero/decimal/exponent, Int32 range; no coercion from JSON String or floating-point. Confirm the seven NB-16 subfixtures each isolate one clause and attribute first failure to B12; NB-14/15 exercise both B11 clauses.

### 5.5 R3-P2-01 — exact BuildProvenance structural generation contract

Verify B14–B17 mirror the actual generation-side `BuildProvenance` contract and are evaluated in the normative order:

- B14: Object token kinds and exact member sets for root, source, extent, s, derivation and gateM; missing, duplicate and unknown keys reject.
- B15: extentRevisionId JSON String, canonical GUID D-form, ordinal round-trip.
- B16: minX/minY/maxX/maxY and gateM.m JSON String, canonical exact decimal text; exact Parse/Format round-trip.
- B17: all fixed source/rule/gateM tokens JSON String and exact ordinal values.
- B8 owns schema token kind; B12 owns roundingMode, numericRepresentation, decimalPlaces token kinds and semantics. No duplicate/misordered ownership.

Independently compare every nested member and constant against the generation-side builder and helper validators. Ensure tests include each member-set class, each fixed token, malformed GUID, each decimal field, duplicate/missing/unknown cases, and wrong JSON token kinds. Verify NB-19…NB-28 first-failure attribution follows the exact B1–B17 order, especially B14 before field dereferences, B13 before B7, and NB-01 → B7 (B6 still passes).

## 6. Cross-cutting review requirements

- Check exception/fail-closed behavior: malformed JSON, null/empty values, invalid UTF-8/ASCII assumptions, overflow, duplicate keys, unknown keys, unexpected enum values and unexpected exceptions must not accidentally admit or synthesize identity.
- Check for integer overflow, culture-sensitive formatting/parsing, floating-point conversions, case-insensitive comparisons where ordinal equality is required, and JSON parser behavior that loses raw token spelling.
- Check test independence: each negative fixture must pass all earlier checks and fail first at its named check. Detect fixtures that accidentally fail earlier or do not mutate the intended field.
- Check the canonicalizer is the same Domain implementation on generation, persistence normalization and predicate validation.
- Check no second Profile Adoption generation path, no bypass of the authoritative binding, no stale two-argument validator overload, and no code that synthesizes `Configured`.
- Check the implementation scope did not introduce schema/migration, macOS expansion, generalized concurrency, or unrelated map-engine work.
- Review all code in the actual PR diff, not just the new predicate file.
- Any source/test discrepancy, missing mandatory case, unsafe admission path, or unverifiable integration claim is a finding. Do not downgrade a P2-level gate blocker to P3 merely to obtain approval.

## 7. Required report artifact and verdict format

Create a reviewer-authored report in a new file, for example:
`docs/map-engine/PRA-03-G1-IMPLEMENTATION-INDEPENDENT-REVIEW.md`.

The report MUST be written by the independent reviewer and include:

1. Review identity, date/time, tools/environment and independence declaration.
2. Fixed PR/head/base SHA; before/after PR head check; merge-base and clean worktree evidence.
3. Fresh clone transcript/evidence; `plan.md` read-first confirmation.
4. Actual changed-file inventory and diff summary.
5. Source verification matrix with exact file/line evidence.
6. Test commands, OS/SDK, focused and full Debug/Release results, counts, skips and failures.
7. Exact-head GitHub CI run and independently verified job/head conclusions.
8. Five separate finding verdicts using this template:

| Finding | Verdict (PASS/FAIL/BLOCKED) | Original counterexample | Implementation evidence | Test evidence | Residual risk |
|---|---|---|---|---|---|

9. New findings list with severity and evidence; distinguish defects from informational notes.
10. Overall verdict: APPROVED / APPROVED_WITH_FOLLOW_UP / CHANGES_REQUIRED / BLOCKED.
11. Explicit gate recommendation:
   - all five PASS: recommend (do not unilaterally declare) per-finding closure review and G1 gate reassessment;
   - any FAIL: CHANGES_REQUIRED; identify exact fix and retest scope;
   - any BLOCKED: no closure decision; explain missing evidence.
12. Preserve all existing reviewer-authored reports unchanged. Do not edit CLOSURE-01's historical source reviews or this task instruction to make the result look better.

A report that merely restates implementation intent, repeats the PR body, or says CI is green is not an independent review.

## 8. Decision boundary after review

- PR #102 stays unmerged until the review report is delivered and assessed.
- A report verdict does not itself merge PR #102.
- Only if all five P2 findings separately PASS with adequate evidence may a subsequent decision close them and reassess G1.
- If any finding FAILS or is BLOCKED, retain all affected P2 statuses as OPEN and G1 as NO-GO; fix in a new implementation revision, rerun exact-head CI, then obtain a new independent review at the new fixed SHA.
- No Identity Adapter consumption, G2–G5 work, or unrelated scope is permitted before the G1 gate decision.
- No self-review: the PR #102 author/implementation agent must not author the independent report or sign off its own findings.

## 9. Review completion checklist

- [ ] Fresh clone, fixed SHA and clean worktree proved.
- [ ] `plan.md` read first.
- [ ] CLOSURE-01 and V0.5 taskbook read in full.
- [ ] Actual PR diff and all relevant callers/read/write paths reviewed.
- [ ] Focused tests executed.
- [ ] Full Debug and Release tests executed; limitations reported honestly.
- [ ] Exact-head CI independently re-queried.
- [ ] R1-P2-01 verdict and evidence recorded.
- [ ] R1-P2-02 verdict and evidence recorded.
- [ ] R2-P2-01 verdict and evidence recorded.
- [ ] R2-P2-02 verdict and evidence recorded.
- [ ] R3-P2-01 verdict and evidence recorded.
- [ ] New findings and overall verdict recorded.
- [ ] PR head rechecked; no SHA drift.
- [ ] Reviewer-authored report committed without modifying prior reviewer evidence.

**Hard stop:** Until this checklist is completed by an independent reviewer, the five P2 findings remain OPEN, G1 remains NO-GO, and PR #102 remains unmerged.
