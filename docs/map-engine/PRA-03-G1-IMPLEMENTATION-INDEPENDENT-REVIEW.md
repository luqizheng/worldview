# PRA-03 G1 Predicate Implementation — Independent Fresh-Clone Review

**Review artefact status:** reviewer-authored, independent, evidence-backed
**Review date:** 2026-12-06 (Asia/Shanghai)
**Reviewed PR:** [#102](https://github.com/luqizheng/worldview/pull/102) — `feat/pra-03-g1-predicate-subgate`
**Fixed review HEAD:** `e747837b9878e8c445656a2219a497a1d299ae31`
**Fixed base:** `master` @ `02574fd5bf176fc25eb8ac5b1b09917726decf91`
**Exact-head CI:** [run 47560220620](https://github.com/luqizheng/worldview/actions/runs/47560220620)

---

## 1. Review identity and independence declaration

| Item | Value |
|---|---|
| GitHub identity used | `luqizheng` (`gh auth status` = authenticated as `luqizheng`) |
| Role | Independent reviewer; **not** the PR #102 implementation agent |
| Clone | Fresh `git clone https://github.com/luqizheng/worldview.git` into a newly created temp dir |
| Reused artefacts | **None.** No implementation-agent checkout, worktree, build output, test log or conclusion was reused |
| PR modification | None. No production/test file of PR #102 was modified; PR #102 was not merged, closed or force-pushed |
| Reviewer-authored evidence | This file only; no prior reviewer report was edited |

**Independence caveat, stated honestly:** the reviewer operates through the repository owner's authenticated
GitHub account because that is the only credential available in this environment. Independence here is
**procedural** (separate machine directory, fresh clone, independent spec reading, independent test execution,
independently derived conclusions) and **not** a separate human/account identity. The reviewer did not author
PR #102 and did not read or reuse the implementation agent's local evidence.

**Local shell note:** the environment is Windows and has no `bash`; the mandatory clone protocol was executed
with the exact PowerShell equivalents (`New-Item` temp dir, `git clone`, `git fetch origin pull/102/head`,
`git checkout --detach`, `git rev-parse`, `git status --porcelain`). All SHA/worktree assertions below are real.

---

## 2. Environment

| Item | Value |
|---|---|
| OS | Microsoft Windows 11 企业版 (Windows 11 Enterprise), x64 |
| Shell | PowerShell 7.6.4 (pwsh) |
| Git | `git version 2.55.0.windows.2` |
| .NET SDK | `11.0.100` (matches `dotnet-ci.yml` `dotnet-version: 11.0.x`) |
| Test runner | Microsoft.Testing.Platform (`global.json` `test.runner`) |
| Clone path | `C:\Users\leo\AppData\Local\Temp\pra03-review-20261206-100109\worldview` |
| Network note | a configured local HTTP proxy (`127.0.0.1:10808`) was dead; git/gh were run with direct connectivity. No effect on fetch results |

---

## 3. Fixed-object lock and fresh-clone evidence

```
git clone https://github.com/luqizheng/worldview.git
git fetch origin pull/102/head:review/pr-102
git rev-parse review/pr-102
  -> e747837b9878e8c445656a2219a497a1d299ae31   (expected: e747837b...; MATCH)
git checkout --detach e747837b9878e8c445656a2219a497a1d299ae31
git rev-parse HEAD
  -> e747837b9878e8c445656a2219a497a1d299ae31
git status --porcelain
  -> (empty; clean)
git branch --show-current
  -> (empty; detached)
git merge-base --is-ancestor 02574fd5bf176fc25eb8ac5b1b09917726decf91 HEAD
  -> exit 0 (fixed base is an ancestor of the reviewed HEAD)
```

- Clone directory was created by this reviewer in this session; it is not the implementation agent's tree.
- Working tree was clean at the reviewed SHA **before** review, and was restored to clean after the temporary
  reviewer probe (see §9). `git status --short` = empty at the moment of branching for the report.
- `origin/master` had advanced to `cc11aa7a52e0e62a30bf53c0d3b47f1e2beb2b17`
  (“docs(pra-03): prepare independent G1 implementation review”), which only adds
  `PRA-03-G1-IMPLEMENTATION-INDEPENDENT-REVIEW-TASK.md` (+279) and `plan.md` (+16). The PR’s own base remains
  `02574fd`. The report was therefore authored on a branch cut from current `origin/master` so it does not
  carry any PR #102 commit.

**PR live state, checked before and after review (`gh pr view 102`):**

| Field | Before | After |
|---|---|---|
| state | OPEN | OPEN |
| headRefOid | `e747837b9878e8c445656a2219a497a1d299ae31` | `e747837b9878e8c445656a2219a497a1d299ae31` |
| baseRefOid | `02574fd5bf176fc25eb8ac5b1b09917726decf91` | `02574fd5bf176fc25eb8ac5b1b09917726decf91` |
| mergedAt | null | null |

No SHA drift. The task-instruction document
`docs/map-engine/PRA-03-G1-IMPLEMENTATION-INDEPENDENT-REVIEW-TASK.md` does not exist at the reviewed HEAD
(it was added to master afterwards in `cc11aa7`); it was read from current `origin/master` and used as the
review brief. The normative content was re-derived from `plan.md`, `PRA-03-G0-P2-CLOSURE-01.md` and
`PRA-03-IMPLEMENTATION-TASKBOOK-v0.5.md` **at the reviewed HEAD**, not taken from the PR body.

`plan.md` was read first (§10.55–§10.60 and the G1 predicate sub-gate authorization), then CLOSURE-01 in full,
then Taskbook V0.5, then the complete PR diff and the surrounding call graph.

---

## 4. Actual diff inventory (reviewed SHA vs fixed base)

`git diff --stat 02574fd e747837` → **13 files, +1417 / −16**, exactly matching the task’s expected file list
(no extra file, no missing file):

| File | +/− |
|---|---|
| `WorldView/src/WorldView.Application/UseCases/ReadMapSceneProjectionSourceUseCase.cs` | +4 / −0 |
| `WorldView/src/WorldView.Domain/Maps/ProfileAdoptionValidator.cs` | +3 / −1 |
| `WorldView/src/WorldView.Domain/Maps/SpatialReferenceAdmissionPredicate.cs` | +310 / −0 (new) |
| `WorldView/src/WorldView.Domain/Maps/SpatialReferenceDefinition.cs` | +61 / −6 |
| `WorldView/src/WorldView.Infrastructure/Persistence/CoreDomain/SqliteCoreDomainDatabase.cs` | +1 / −1 |
| `WorldView/tests/WorldView.Domain.Tests/Maps/ProfileAdoptionValidatorTests.cs` | +21 / −7 |
| `WorldView/tests/WorldView.Domain.Tests/Maps/SpatialReferenceAdmissionPredicateMatrixTests.cs` | +462 / −0 (new) |
| `WorldView/tests/WorldView.Domain.Tests/Maps/SpatialReferenceAdmissionPredicateTests.cs` | +239 / −0 (new) |
| `WorldView/tests/WorldView.Domain.Tests/Maps/SpatialReferenceRulesTests.cs` | +188 / −0 |
| `WorldView/tests/WorldView.Domain.Tests/TestDoubles/FakeCoreDomainDatabase.cs` | +1 / −1 |
| `WorldView/tests/WorldView.Infrastructure.Tests/Persistence/CoreDomain/ProfileAdoptionPersistenceTests.cs` | +25 / −0 |
| `docs/map-engine/PRA-03-IMPLEMENTATION-TASKBOOK-v0.5.md` | +39 / −0 |
| `plan.md` | +63 / −0 |

No schema/migration change, no macOS/workflow change, no G2–G5 code.

---

## 5. Production call-chain analysis (not only changed files)

| Step | Evidence |
|---|---|
| Authoritative scene read | `ReadMapSceneProjectionSourceUseCase.cs:40-55` — `FindMap(projectId,mapId)` → `FindDefinition(projectId, map.SpatialReferenceId)` → ProjectId/ID re-check → `SpatialReferenceAdmissionPredicate.Require(map, spatialReference)` **before** `SpatialReferenceDefinitionIdentity.FromValidatedDefinition` (`:57`) |
| Validating definition read | `SpatialReferenceServices.cs:32-41` — `FindDefinition` calls `FindSpatialReferenceDefinition` then `SpatialReferenceRules.Validate` (normalizes JSON, verifies fingerprint) |
| Write boundary | `SqliteCoreDomainDatabase.cs:231` (adoption install) calls `ValidateDefaultLocalCartesian(plan.DefaultSpatialReference, plan.Map.ProjectId, plan.Map.MapId)` — explicit Project + Map |
| Predicate entry points | exactly one production call: `ReadMapSceneProjectionSourceUseCase.cs:53` (`Require`). No other caller of `Evaluate`/`Require` in `src` (verified by full-tree grep) |
| Old two-arg overload `(definition, mapId)` | **removed**. Remaining overloads are `(definition, MapRecord map)` (`SpatialReferenceDefinition.cs:120-130`) and `(definition, Guid projectId, Guid mapId)` (`:132-182`); no overload can infer ProjectId from the definition |
| Identity minting | only `ProfileAdoptionValidator.cs:429-430` (`adopted-profile-{mapId:N}-v{version}-{digest16}`); full-tree grep found no second mint |
| `ProjectionDefinition.NotConfigured` | unchanged; no adapter consumes the predicate (taskbook §5 step 8 boundary respected). `SceneAssembler`/`SceneContentIdentity`/`MapSceneContentProjector` still require `NotConfigured` |

**Other `FindSpatialReferenceDefinition` users** (`AuthorFirstSliceGeometryUseCase.cs:92`,
`ValidateGeometryAssetEnvelopeUseCase.cs:126`, `FieldPackageOwnerContextValidator.cs:133`,
`SpatialReferenceAdoption.cs:107,141`, `FieldDatasetService.cs:53`) consume the definition for profile/proof
validation or adoption, and none of them mints or admits an identity. They are not predicate bypasses for G1.
(Informational: some of these use the raw port without `Validate`; pre-existing and outside this PR.)

---

## 6. Per-finding verdicts

| Finding | Verdict | Original counterexample | Implementation evidence | Test evidence | Residual risk |
|---|---|---|---|---|---|
| R1-P2-01 | **PASS** | E1–E4 self-fingerprinted non-default records admitted; E5/E6/E7 semantics; project/binding not checked | `ValidateDefaultLocalCartesian` A1–A10 (`SpatialReferenceDefinition.cs:120-182`); A9 payload excludes `CreatedAtUtcMs` (`:297-330`); A10 requires `map.SpatialReferenceId` equality (`:126-128`); old `(definition, mapId)` overload removed; all call sites pass Project+Map (`SqliteCoreDomainDatabase.cs:231`, predicate `:75`) | `SpatialReferenceRulesTests.cs:230-410` — NA-01…NA-08 each assert the specific A-check; positive controls E7/E6/E5 at `:254-283`; A10 test `:230-251` | `AuthorFirstSliceGeometryUseCase` etc. use the raw definition port (no `Validate`) for non-identity work — pre-existing, not an identity admission |
| R1-P2-02 | **FAIL** | Single-branch predicate; failed A-candidate short-circuits B; no mutual exclusivity / fail-closed B10 | Branches and order are correct (`SpatialReferenceAdmissionPredicate.cs:63-92,102-261`), order exactly B1→B2→B3→B4→B5→B6→B8→B14→B9→B11→B12→B15→B16→B17→B13→B7. **B10 is absent**: no catch-all stage and no `B10` string anywhere in `src`; `Evaluate` can terminate with an unhandled non-Domain exception instead of a deterministic rejection (see F-1) | Genuine one-hop/two-hop accepted (`SpatialReferenceAdmissionPredicateTests.cs:77-94`); NB matrix present; **no B10 fixture and no direct “Branch A rejected by Branch B” assertion** | A record that triggers an unexpected exception is not admitted, but the mandated fail-closed *rejection* with first-failure attribution does not happen; non-deterministic failure surface at the production read path |
| R2-P2-01 | **PASS** | Digest minted over pre-canonical hand-built text while persistence stores canonicalized text → B7 vacuous | Single mint over canonical bytes: `ProfileAdoptionValidator.cs:425-430`; persistence stores `validated.ProvenanceJson` (`SqliteCoreDomainDatabase.SpatialReferences.cs:292-319`); canonicalizer is the same Domain `FieldManifestCanonicalizer` (`SpatialReferenceDefinition.cs:264-282`) which is idempotent | IB-01 `ProfileAdoptionPersistenceTests.cs:120-165` (real `MapSpatialReferenceService.AdoptDefinition` → real SQLite in-memory engine → raw `SELECT provenance_json` → authoritative `FindDefinition` → full `Evaluate` accepted → scene source returns adopted ID); IB-02 `:141-143` (`Canonicalize(raw)==raw`, `Sha256Hex(raw)[..16]` equals ID digest); two-hop `:168-194` | IB-01 line 141 compares the raw column with the **raw port** read (`FindSpatialReferenceDefinition`, which does not normalize), so “authoritative read byte-identical” is proven by fixed-point + B7 rather than asserted directly (see F-4) |
| R2-P2-02 | **PASS** | B11 only one side, B12 only token shape | B11 both clauses (`:189-191`); B12 all seven clauses + `decimalPlaces` Number/lexical/Int32 (`:194-214`); token kind checked before string comparison | NB-16 seven sub-fixtures (`SpatialReferenceAdmissionPredicateMatrixTests.cs:212-255`); NB-15/NB-18 both B11 clauses (`:195-210`); genuine controls; numeric `decimalPlaces: 28` positive control (`:66-84`) | No dedicated NB-14 fixture name (covered by NB-18 / `Evaluate_RejectsProfileIdentityMismatchAtB11`); boundary statement lives in CLOSURE-01 §3.3 and is unchanged |
| R3-P2-01 | **FAIL** | B14–B17 not pinned to generated shape; token kinds/lexical forms unenforced | B14 exact member sets + duplicates (`:169-175,263-270`); B15 `TryParseExact "D"` + lowercase round-trip (`:217-220`); B17 fixed tokens with String kind (`:230-244`). **B16 is not total**: for a String whose text is empty/whitespace, `IsCanonicalDecimalString` calls `ExactDecimalText.Parse`, which throws `ArgumentException` (`ExactDecimalText.cs:127`) that the helper does not catch (only `FormatException`, predicate `:280-285`) — the exception escapes `Evaluate` instead of returning `B16` | NB-19…NB-27/NB-28 pass, including duplicate/missing/unknown members, malformed GUIDs, `1.0` decimals, wrong token kinds; genuine one-hop/two-hop pass | A non-canonical decimal class (empty/whitespace String) is not rejected at B16 as specified; see F-1 for the reproducible counterexample |

**Overall verdict: `CHANGES_REQUIRED`.**

---

## 7. Detailed evidence for the two FAILs

### F-1 (blocking; affects R1-P2-02 and R3-P2-01) — empty/whitespace decimal String escapes the predicate

- **File/line:** `WorldView/src/WorldView.Domain/Maps/SpatialReferenceAdmissionPredicate.cs:280-285`
  (`IsCanonicalDecimalString`, `catch (FormatException)` only), called from `:223-227` (B16);
  `WorldView/src/WorldView.Domain/Maps/ExactDecimalText.cs:125-131` (`Parse` →
  `ArgumentException.ThrowIfNullOrWhiteSpace(text)`).
- **Trigger:** an adoption-shaped definition whose `source.extent.minX|minY|maxX|maxY` or `gateM.m` is the
  JSON String `""` (or `" "`), with the identity digest recomputed over the modified canonical text.
- **Expected:** deterministic `Reject("B16", ...)` per CLOSURE-01 §3.2 B16 (“Parse succeeds and
  `Format(Parse(text)) == text`; else reject”) and, at worst, `Reject("B10", ...)` per the mandated
  fail-closed catch-all.
- **Actual:** `System.ArgumentException: The value cannot be an empty string or composed entirely of
  whitespace. (Parameter 'text')` thrown out of `SpatialReferenceAdmissionPredicate.Evaluate`, i.e. not a
  `SpatialReferenceAdmissionResult` at all, and not a `CoreDomainConflictException` at the production
  `Require` boundary.
- **Reproduction (independent, reviewer-authored, run in the fresh clone and then deleted):**

```csharp
// genuine adoption record from ProfileAdoptionValidator (extent -1..1, S=1)
var json = d.ProvenanceJson.Replace("\"m\":\"1\"", "\"m\":\"\"", StringComparison.Ordinal);
SpatialReferenceAdmissionPredicate.Evaluate(Map(d), d with { ProvenanceJson = json });
// xUnit: FAIL — System.ArgumentException ... ExactDecimalText.Parse(String text)
//   at SpatialReferenceAdmissionPredicate.IsCanonicalDecimalString(JsonElement value):283
//   at SpatialReferenceAdmissionPredicate.EvaluateBranchB(...):226
//   at SpatialReferenceAdmissionPredicate.Evaluate(...):91
```

Same result for `"m":" "`. Two probe cases, both failed with the same stack.
- **Why it is reachable in production:** a persisted row with such provenance and a recomputed
  self-fingerprint passes `SpatialReferenceRules.Validate` (it canonicalizes JSON and checks the fingerprint
  but does not semantically inspect decimal members), so the record is delivered to the predicate through the
  authoritative read chain.
- **Related deficiency:** B10 exists normatively as the last evaluation stage
  (CLOSURE-01 §3.2 evaluation order, Taskbook V0.5 §5 G1 step 4 “B10 fail-closed behavior”); the
  implementation has no B10 stage at all (`grep B10 WorldView/src` → 0 hits). `plan.md` §10.58 claims
  “fail-closed rejection”, which this counterexample contradicts.
- **Minimal fix:** catch `ArgumentException` as well as `FormatException` in `IsCanonicalDecimalString`
  (or in `ExactDecimalText.Parse` contract), and add a top-level `try/catch` in `Evaluate`/`Require` that maps
  any unexpected exception to a `B10` rejection. Add NB fixtures for empty and whitespace decimal Strings and a
  B10 fixture.

### F-4 (informational, test strength) — IB-01 byte-identity assertion

- `ProfileAdoptionPersistenceTests.cs:131-141` reads the raw column and compares it to
  `core.FindSpatialReferenceDefinition(...)` output, which does **not** normalize; the comment
  “authoritative read result is byte-identical” is therefore stronger than the assertion.
- The genuinely meaningful facts are proven (`Canonicalize(raw)==raw`, digest over raw, and the
  authoritative-chain record accepted by full B7): byte identity of the authoritative record follows from
  the fixed-point property plus B7. Recommend asserting
  `authoritativeDefinition.ProvenanceJson == rawProvenance` directly.
- Not a gate blocker on its own.

### F-5 (informational) — coverage/robustness notes

- `SpatialReferenceAdmissionPredicate.cs:303-309` `FindCheck` is dead code (unused private method).
- `SpatialReferenceDefinition.cs:108-119` carries two consecutive `<summary>` blocks on one method.
- NB-28 has boolean (`schema`) and array (`extent`) substitutions but no `null`/object substitution for a
  String member, although CLOSURE-01 §3.4 asks for representative Boolean/null/object/array substitutions.
- No test directly proves “a Branch A record is rejected by Branch B”; it is implied by branch labelling and
  by `Evaluate_RejectsProfileFreeNonDefaultAtB2RatherThanInventingBranchA`, but a direct assertion would close
  the mutual-exclusion criterion explicitly.
- `e747837` is `e9c6262` + docs only (+32 lines in two docs); the CI evidence at `e9c6262` therefore transfers
  to the reviewed SHA only because the delta is documentation-only, which was verified with `git diff --stat`.

---

## 8. Independent test execution (this reviewer, not the implementation agent)

All commands run from the fresh clone’s `WorldView/` directory, at the reviewed SHA.

### 8.1 Focused tests

```
dotnet test tests\WorldView.Domain.Tests\WorldView.Domain.Tests.csproj --configuration Debug --no-build --no-restore `
  --filter "FullyQualifiedName~SpatialReferenceAdmissionPredicate|FullyQualifiedName~SpatialReferenceRulesTests|FullyQualifiedName~ProfileAdoptionValidatorTests"
  -> 总计 182, 失败 0, 成功 182, 跳过 0  (1.7s)

dotnet test tests\WorldView.Infrastructure.Tests\WorldView.Infrastructure.Tests.csproj --configuration Debug --no-build --no-restore `
  --filter "FullyQualifiedName~ProfileAdoptionPersistenceTests"
  -> 总计 16, 失败 0, 成功 16, 跳过 0  (11.7s)
```

### 8.2 Full suite, Debug

```
dotnet restore WorldView.sln                              -> exit 0 (4m27s; internal NuGet feeds unreachable, nuget.org used; warnings NU1900 only)
dotnet build WorldView.sln --configuration Debug --no-restore -> exit 0, 0 errors / 995 warnings (pre-existing analyzer warnings)
dotnet test  WorldView.sln --configuration Debug --no-build --no-restore -- --show-slowest-tests 20
  -> exit 0
     Domain.Tests          +768 / x0 / ?0
     Infrastructure.Tests  +422 / x0 / ?0
     Application.Tests     +200 / x0 / ?0
     Presentation.Tests    +161 / x0 / ?0
     Desktop.Tests         +200 / x0 / ?0
     total 1,751 passed, 0 failed, 0 skipped
```

### 8.3 Full suite, Release

```
dotnet build WorldView.sln --configuration Release --no-restore -> exit 0, 0 errors / 980 warnings
dotnet test  WorldView.sln --configuration Release --no-build --no-restore -- --show-slowest-tests 20
  -> exit 0
     Domain.Tests 768 + Infrastructure 422 + Application 200 + Presentation 161 + Desktop 196
     total 1,747 passed, 0 failed, 0 skipped
```

Counts match the figures quoted in Taskbook V0.5 and `plan.md` §10.60 for the code HEAD
(`1,751 / 1,747`), independently reproduced on Windows at `e747837`.

---

## 9. Exact-head CI verification (independently queried)

`gh run view 47560220620 --repo luqizheng/worldview --json headSha,status,conclusion,jobs`:

- `headSha` = `e747837b9878e8c445656a2219a497a1d299ae31` — **matches** the fixed review HEAD.
- `status` = completed, `conclusion` = success.
- `windows-latest / Debug` — success (Restore/Build/Test steps all success).
- `windows-latest / Release` — success (Restore/Build/Test steps all success).

CI success corroborates the local runs but does not override the two implementation defects above.

---

## 10. Cross-cutting checks performed

| Check | Result |
|---|---|
| Integer overflow / `decimalPlaces` | `int.TryParse(..., NumberStyles.None, InvariantCulture)` + lexical round-trip; `2147483648`, `-1`, `"1"`, `1.0`, `2.8e1`, `-0` all rejected at B12 (tests + code) |
| Culture dependence | all numeric parsing/formatting uses `CultureInfo.InvariantCulture`; GUID uses `"D"`/`"N"`; no current-culture use in the predicate |
| Floating point in decimal decisions | none; `ExactDecimalText` is BigInteger/decimal-based |
| Ordinal vs case-insensitive | all comparisons `StringComparison.Ordinal` |
| JSON token kind / raw spelling | `JsonElement.ValueKind` + `GetRawText()` used; no coercion from String to Number |
| Canonicalizer identity | generation, persistence normalization and predicate B13 all use `FieldManifestCanonicalizer` |
| Duplicate digest authority | none (single mint at `ProfileAdoptionValidator.cs:429-430`) |
| Synthetic `Configured` | none; `ProjectionDefinition.NotConfigured` untouched |
| Project/Map scope binding | B1 + A1/A10 + read-path re-check |
| Exception fail-closed | **defect found for empty/whitespace decimal String** (F-1); malformed JSON, unknown members, wrong token kinds all return `Reject` |

---

## 11. Uncovered risks

1. `ProjectionDefinition.NotConfigured`’s “no synthesized Configured identity” cannot be exercised end-to-end
   because the identity adapter is intentionally not wired yet; only absence of synthesizing code can be
   verified at this slice.
2. Branch B deliberately does not re-derive adoption inputs (CLOSURE-01 §3.3 boundary) — a fully
   self-consistent fabrication remains undetectable; this is documented and accepted.
3. Persisted rows whose provenance disagrees with their fingerprint but match a re-minted digest are outside
   read-side detection by design.
4. `FindSpatialReferenceDefinition` (raw port) is used without `Validate` by several non-identity consumers;
   not a G1 bypass, but a latent inconsistency worth a later audit.

---

## 12. Gate recommendation

- R1-P2-01 **PASS**, R2-P2-01 **PASS**, R2-P2-02 **PASS**.
- R1-P2-02 **FAIL**, R3-P2-01 **FAIL** — both trace to the single defect F-1 (missing B10 fail-closed catch-all;
  `IsCanonicalDecimalString` not catching `ArgumentException` from `ExactDecimalText.Parse`).

Therefore:

1. **PR #102 must remain unmerged.** G1 remains **NO-GO**; all five P2 findings remain OPEN for ledger purposes
   (three have reviewer evidence to support closure, but closure is a separate decision).
2. **Required fix:** make B16 total (reject empty/whitespace and any unparseable decimal String) and implement
   B10 as an explicit catch-all that converts any unexpected exception into `Reject("B10", …)`; add
   empty/whitespace decimal fixtures and a B10 fixture; add the direct “Branch A rejected by Branch B”
   assertion and strengthen IB-01’s byte-identity assertion (F-4).
3. After the fix: rerun focused + full Windows Debug/Release, produce exact-head CI at the new fixed SHA,
   then obtain a new independent fresh-clone review of **that** SHA. No evidence transfers across SHAs.

This report does not merge, approve or close anything by itself.
