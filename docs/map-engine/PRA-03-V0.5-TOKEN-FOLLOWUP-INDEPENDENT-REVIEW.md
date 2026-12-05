# PRA-03 V0.5 Token-Type Follow-up (PR #98) — Independent Review (Fresh Clone)

**Review result: APPROVED_WITH_FOLLOW_UP**
**Review ID:** PRA-03-PR98-R1
**Review date:** 2026-12-05
**Reviewed object:** PR #98 — `docs/pra-03-v0.5-token-type-followup` @ `fb9fb6115fd70fec9c80f8f706ce17e5f930fdf1` (fixed review HEAD; also the live PR head at the start and at the end of the review), base `82e4fdab672b387eaf874167ef38947a150e3d7a` (PR #96 squash merge; equals current `master`), covering:

- `docs/map-engine/PRA-03-G0-P2-CLOSURE-01.md` (+47/−33)
- `docs/map-engine/PRA-03-IMPLEMENTATION-TASKBOOK-v0.5.md` (+33/−19)
- `plan.md` (+8/−0; new §10.55)

**Reviewer independence:** fresh clone of `git@ssh.github.com:luqizheng/worldview.git` into a dedicated directory; no reuse of the author's working tree, build output or unlisted local file; `plan.md` (1,308 lines) read first and in full; every conclusion re-derived from the fixed-HEAD checkout. The PR #97 review report was read only as the object of disposition, never as a premise. This report supersedes an initial pass that was delivered in conversation only; §10 lists what the second pass changed.

---

## 1. Review object and fixed SHA

| Item | Value | Verified |
|---|---|---|
| Fixed review HEAD | `fb9fb6115fd70fec9c80f8f706ce17e5f930fdf1` | `git checkout` succeeded; `git rev-parse HEAD` exact match; working tree clean |
| PR #98 live head | `fb9fb6115fd70fec9c80f8f706ce17e5f930fdf1` | `gh pr view 98`: OPEN / Draft / MERGEABLE; head and base exact — no drift |
| Base | `82e4fdab672b387eaf874167ef38947a150e3d7a` | ancestor of HEAD; equals `origin/master` |
| Branch commits | 9 (`9ae1a00`…`fb9fb61`), linear, one parent each | each commit touches only the three listed `.md` files |
| Exact-head CI | run `47532887229` | §9 |
| Lineage cited by §10.55 | PR #97 `2031b21f` → `13670103` (14:41:25Z); PR #96 `30d58567` → `82e4fdab` (14:41:45Z) | both GitHub-confirmed MERGED; "PR #97 first" is accurate |

## 2. What was executed

Executed at the fixed HEAD:

1. Full read of `plan.md`, of the complete PR diff (374 lines) and of both changed documents in full (CLOSURE-01 360 lines, Taskbook V0.5 399 lines).
2. Source verification of every operative statement the PR adds, against the fixed-HEAD tree: `ProfileAdoptionValidator.cs` (`:75`, `:132-139`, `:425-429`, `:448-460`, `:477-514`, `:516-622`, `:624-737`), `SpatialReferenceDefinition.cs` (`:75-80`, `:163-227`, `:242-275`), `SqliteCoreDomainDatabase.SpatialReferences.cs` (`:239-285`), `FieldManifestCanonicalizer.cs` (`:24-44`).
3. **One read-only probe program**, built against `WorldView.Domain` from the fixed-HEAD tree and run once (§8; source in Appendix A). The probe project and all build artifacts live outside the clone (`--artifacts-path`); `git status --short` in the clone was empty after the build.
4. Blob-identity and GitHub-state queries (§6, §7).

Not executed: the solution test suite (the reviewed change is documentation-only and CI covers it); the A/B predicate, NA/NB/IB fixtures and the canonicalize-then-hash generation rule do not exist as code at this HEAD, so every attribution in §5 is a logical derivation from the specified checks and order, not an executed test.

## 3. Requested checks

| # | Check | Result | Evidence |
|---|---|---|---|
| 1 | Fresh clone; `plan.md` read first | PASS | §2, independence statement |
| 2 | Fixed HEAD verified; no author workspace or prior conclusions reused | PASS | §1 |
| 3 | Token-type requirements of B8/B9/B12/B14/B15/B16/B17 independently derived | PASS — exact mirror of the generation side; one **value** clause was dropped from B12 (P3-01) | §4 |
| 4 | `decimalPlaces`: JSON Number, raw-token lexical form, Int32 range | PASS | §4.2 |
| 5 | NB-28 coverage and first-failing-check attribution | PASS at the predicate boundary; the evaluation surface of the lexical sub-fixtures needs pinning (P3-02) | §5 |
| 6 | NB-09 trips only B7; NB-19 trips only B14 | PASS | §5 |
| 7 | Final 17-step order | PASS — identical at all seven locations | §5.3 |
| 8 | F-2 (V0.4/V0.5 pointers) and F-3 (PR #93 lifecycle) | PASS — two non-operative historical mentions lack the supersession note (INFO-1) | §6 |
| 9 | INFO-1/2/3/5 corrected; INFO-4 history untouched | PASS — five files blob-identical to base | §7 |
| 10 | Documentation only | PASS — three `.md` files; zero non-markdown paths | §1, §7 |
| 11 | Windows Debug/Release CI on the fixed HEAD | PASS — run `47532887229`, exact `headSha` | §9 |

## 4. Token-type requirements — independent derivation

### 4.1 Generation side (source of truth) → read-side pins

`BuildProvenance` (`ProfileAdoptionValidator.cs:490-513`) emits 21 leaf members and 6 object nodes. **Exactly one leaf is a bare JSON number** — `derivation.decimalPlaces` (`:505`, `prepared.PStar.ToString(CultureInfo.InvariantCulture)`, `PStar` is `int` at `:75`). The other 20 leaves are quoted strings. Generation-side validation enforces the same kinds: `RequireString` (`ValueKind == String`, null rejected first, `:656-668`) for all 20 string leaves — directly or through `RequireGuid` (`:678-687`) and `RequireDecimal` (`:689-712`) — `RequireNonNegativeInteger` (`ValueKind == Number`, `:714-737`) for `decimalPlaces` (`:586`), and `RequireObject` (`ValueKind == Object`, `:624-654`) for the six nodes (`:538-556`).

| Check | Members pinned at HEAD | Emission | Generation-side mirror | Verdict |
|---|---|---|---|---|
| B8 | `schema` — String, `"profile-adoption/v1"`; root not an object → reject | `:491` | `RequireObject(root)` `:538`, `RequireString` `:541` | exact |
| B9 | `source.mapId` — String, `mapId` "D" form | `:481`, `:492` | `RequireGuid` `:558` | exact |
| B12 | `derivation.decimalPlaces` — **Number**; `numericRepresentation`, `roundingMode`, `t`, `maximumAbsoluteQuantizationError`, `source.s.value` — String | `:499`, `:502-506` | `:574`, `:580-584`, `:586`, `:592` | kinds exact; value clauses narrowed (P3-01) |
| B14 | root, `source`, `source.extent`, `source.s`, `derivation`, `gateM` — Object; exact member sets; missing/duplicate/unknown → reject | `:490-513` | `RequireObject` ×6 `:538-556` | exact |
| B15 | `source.extentRevisionId` — String, canonical "D" form | `:482`, `:493` | `RequireGuid` `:563` | exact |
| B16 | `source.extent.minX/minY/maxX/maxY`, `gateM.m` — String, canonical fixed-point text | `:483-486`, `:508` | `RequireDecimal` `:569-572`, `:598` | exact |
| B17 | `source.s.source`, `derivation.ruleId`, five `gateM` constants — String, ordinal-equal | `:499`, `:501`, `:509-513` | `RequireString` + `RequireToken` `:575-576`, `:578-579`, `:599-608` | exact |

Count: 1 + 1 + 6 + 6 + 1 + 5 + 7 = 27 = 21 leaves + 6 nodes. Every leaf and node has exactly one owning check; nothing is over-pinned or left unpinned. **F-1 is closed.**

### 4.2 `decimalPlaces` — three constraints

B12 (CLOSURE-01 `:171`, Taskbook `:82`) requires JSON token kind Number; a raw token that is a canonical nonnegative base-10 integer (ASCII digits only, no sign, no leading zero except the single digit `0`, no decimal point, no exponent); and Int32 range. Against `RequireNonNegativeInteger`: kind `:722`; raw text `:725`; sign and leading zero `:726`; digit-only `:728-732`; `TryGetInt32` `:734-735`. The document's wording is equivalent. `"28"` is never coerced; `28.0`, `2.8e1`, `-0` and other negatives, and Int32 overflow all reject at B12; numeric `28` is accepted.

## 5. Negative-test attribution

### 5.1 Method
For each fixture: take the sketch, assume every earlier check passes, derive the first failing check from the definitions at CLOSURE-01 `:167-176` and the order at `:178`.

### 5.2 Results

| Fixtures | First failing check | Derivation |
|---|---|---|
| NB-09 (`:200`) | **B7 only** | Genuine one-hop record, one digest hex character changed in the ID. B1–B5 unchanged; B6 still matches (16 lowercase hex); provenance untouched, so B8, B14, B9, B11, B12, B15, B16, B17 and B13 all pass; B7 is the sole failure |
| NB-19 (`:210`) | **B14 only** | Unknown member at root or any nested level. B8 passes (valid JSON, `schema` intact); B14 runs immediately after B8, before every field-level check and before B13 |
| NB-28 (`:219`) | owning check per member | `schema` → B8; `mapId` → B9; `t`, Q, S, `roundingMode`, `numericRepresentation` → B12; `extentRevisionId` → B15; extent and `gateM.m` → B16; `s.source`, `ruleId`, five `gateM` tokens → B17; node replaced by array/scalar/null → B14; `decimalPlaces` string/lexical/range variants → B12. A String→Number swap of a leaf leaves the member set intact, so B14 passes and the owning check is first |
| NB-01 → B7; NB-02 → B13; NB-03 → B9; NB-04, NB-06 → B6; NB-05 → B3; NB-07, NB-13, NB-17 → B8; NB-08 → B4; NB-10 → B2; NB-11, NB-12 → B5; NB-14, NB-15, NB-18 → B11; NB-16 → B12; NB-20, NB-21 → B14; NB-22 → B15; NB-23, NB-24 → B16; NB-25…NB-27 → B17 | as listed | re-derived; consistent with the order |

Two qualifications, both findings below: the NB-16 sub-fixture "profile `RoundingMode` ≠ ToEven" is not rejected by the operative B12 text (P3-01); NB-02 and NB-28's lexical sub-fixtures are satisfiable only as constructed records delivered directly to the predicate (P3-02).

### 5.3 Final order

`B1 → B2 → B3 → B4 → B5 → B6 → B8 → B14 → B9 → B11 → B12 → B15 → B16 → B17 → B13 → B7 → B10`

Identical at: CLOSURE-01 `:44` and `:178`; Taskbook `:88` (item mapping 1→2→3→4→5→6→8→13→9→11→12→14→15→16→10→7; 7 = B7, 8 = B8, 10 = B13, 13 = B14), `:170`, `:385`; `plan.md:1273` (§10.52) and `:1298` (§10.54). Dependency sound: B1–B6 need no provenance; B8 precedes every provenance-dependent check; B14 precedes every field-level dereference; B13 precedes B7. A sweep for superseded order strings outside the historical V0.4 file found only the PR #97 report's own description of its sweep.

## 6. F-2 and F-3

**F-2 (V0.4 pointers) — PASS.** All operative pointers in CLOSURE-01 now target Taskbook V0.5; the historical V0.4 mentions carry a supersession note (`:11`, `:25`, `:33`, `:76`, `:258`, `:266-270`, `:272`, `:305`, `:320`, `:324`, `:341`). The V0.4 file is untouched (blob `6eda8653…` identical at base and HEAD) and still carries the superseded order at its `:88`, as the convention requires. Two unannotated historical mentions remain; neither is an operative pointer — INFO-1.

**F-3 (PR #93 lifecycle) — PASS.** GitHub: PR #93 is CLOSED, `closedAt` 2026-12-04T22:42:40Z, `mergedAt` null, head `1398c459ef0c720cc6a18dc68702ae02f26af72e`. The documents record exactly this (CLOSURE-01 `:23`, `:40`, `:319`, `:324`, `:330`; Taskbook `:9`, `:354`, `:374`), and §6 item 2 keeps the correct historical qualifier ("was OPEN/Draft at the time of the original audit snapshot"). PR #91: CLOSED, `closedAt` 2026-12-04T13:05:50Z, unmerged — also as documented.

## 7. INFO-1/2/3/5 and untouched evidence

- INFO-1 — NB-09 now starts from a genuine one-hop fixture with canonical, exact-shape provenance (CLOSURE-01 `:200`).
- INFO-2 — NB-19 no longer argues from canonicality (CLOSURE-01 `:210`).
- INFO-3 — the fail-closed enumeration follows the normative order (CLOSURE-01 `:253`).
- INFO-5 — "B12 reads parsed provenance, while B11 reads only the profile record" (Taskbook `:385`).
- INFO-4 — blob-identical between base and HEAD: `PRA-03-G1-V0.5-INDEPENDENT-REVIEW.md` (`25d7354b…`), `PRA-03-IMPLEMENTATION-TASKBOOK-v0.4.md` (`6eda8653…`), `PRA-03-G0-INDEPENDENT-SOURCE-REVIEW-R1.md` (`85047de8…`), the R1 disposition record (`761f2947…`) and the G0 audit report (`91fc03ff…`). `git diff --name-only base HEAD` lists exactly three `.md` files; no source, test, schema, migration, project or configuration file changed.

## 8. Executed probe — what the authoritative read boundary actually delivers

### 8.1 Why it matters
B12's raw-token clause, B13 and the NB-02/NB-28 fixture sketches all reason about the provenance text "as delivered". Source: `MapSpatialReference` builds the record from the row (`ProvenanceJson = entity.ProvenanceJson`, `SqliteCoreDomainDatabase.SpatialReferences.cs:281`) and returns `SpatialReferenceRules.Validate(definition)` (`:283`). `Validate` returns the **normalized** record (`SpatialReferenceDefinition.cs:166`, `:170`), whose `ProvenanceJson` is `CanonicalObject(raw)` (`:214`, `:218-227`); the fingerprint is computed over the normalized content, including the parsed provenance (`:167`, `:271`). So the text the predicate receives is always RFC 8785 canonical, whatever the row holds.

The probe's genuine record uses the amended canonicalize-then-hash digest (Appendix A, `Sha16(canonical)`), so it models the record shape the G1 sub-gate will produce; the normalization behaviour under test does not depend on that choice.

### 8.2 Output (verbatim)

```
== 1. Generation-rule premise (R2-P2-01) ==
raw (BuildProvenance order) == canonical: False
D_raw    (current rule: hash of pre-canonicalization text) = 8d611dbe0c446a0e
D_canon  (amended rule: canonicalize-then-hash)            = 7ef587beb481e6f4
digests differ: True
canonical derivation object: "derivation":{"decimalPlaces":28,"maximumAbsoluteQuantizationError":"0.001","numericRepresentation":"decimal-fixed/28","roundingMode":"ToEven","ruleId":"local-cartesian-l0/v1","t":"0.01"}

== 2. Row-level provenance tampering through the authoritative read boundary ==
G  genuine canonical row                 [text unchanged] -> no throw; delivered == genuine canonical P: True; B13(a) on delivered text: PASS; B13(a) had the raw row text reached the predicate: PASS
   -- JCS-equivalent storage-form tampering --
T1 whitespace added                     [text changed] -> no throw; delivered == genuine canonical P: True; B13(a) on delivered text: PASS; B13(a) had the raw row text reached the predicate: FAIL
T2 key order = BuildProvenance order    [text changed] -> no throw; delivered == genuine canonical P: True; B13(a) on delivered text: PASS; B13(a) had the raw row text reached the predicate: FAIL
T3 decimalPlaces 28 -> 28.0             [text changed] -> no throw; delivered == genuine canonical P: True; B13(a) on delivered text: PASS; B13(a) had the raw row text reached the predicate: FAIL
T4 decimalPlaces 28 -> 2.8e1            [text changed] -> no throw; delivered == genuine canonical P: True; B13(a) on delivered text: PASS; B13(a) had the raw row text reached the predicate: FAIL
T5 escape variant \u0070rofile         [text changed] -> no throw; delivered == genuine canonical P: True; B13(a) on delivered text: PASS; B13(a) had the raw row text reached the predicate: FAIL
   -- content-changing tampering --
T6 decimalPlaces 28 -> "28" (string)   [text changed] -> THROWS at read boundary: ArgumentException: Spatial Reference definition fingerprint does not match its immutable content. (Parameter 'definition')
T7 fixed token result -> "rejected"   [text changed] -> THROWS at read boundary: ArgumentException: Spatial Reference definition fingerprint does not match its immutable content. (Parameter 'definition')
T8 unknown root member "note":"x"    [text changed] -> THROWS at read boundary: ArgumentException: Spatial Reference definition fingerprint does not match its immutable content. (Parameter 'definition')

== 3. ExactDecimalText.Parse canonical strictness (B16 / NB-23) ==
Parse("1.5") -> ok; Format(Parse(text)) == text: True
Parse("1.50") -> throws FormatException
Parse("+1.5") -> throws FormatException
Parse("1e2") -> throws FormatException
Parse("01") -> throws FormatException
Parse("0") -> ok; Format(Parse(text)) == text: True
Parse("-0") -> throws FormatException
Parse(" 1.5") -> throws FormatException
Parse("1.5 ") -> throws FormatException
Parse(".5") -> throws FormatException
Parse("1.") -> throws FormatException
Parse("-2.25") -> ok; Format(Parse(text)) == text: True
```

### 8.3 Reading

- **Section 1** confirms the R2-P2-01 premise by execution: the digest input under the current rule is not the persisted text.
- **G**: for a genuine row the read boundary is byte-transparent and the canonicalizer is a fixed point on this document — the assumption IB-01/IB-02 will prove per record.
- **T1–T5**: a persisted row whose provenance differs from the genuine text only in storage form is **not** rejected. It is delivered as the genuine canonical text; B13(a) passes on the delivered text and B7 would pass; the record is admitted. B13(a) fails only when the raw tampered text is handed straight to the predicate.
- **T6–T8**: content-changing tampering without a fingerprint update is rejected at the read boundary, before any B check runs.
- **Section 3**: `ExactDecimalText.Parse` is canonicality-strict by construction, so B16 and NB-23 are well-defined (one fixture document only).

## 9. Exact-head CI

Workflow run `47532887229` (`.NET CI`, event `pull_request`, created 2026-12-05T14:51:40Z): `headSha` = `fb9fb6115fd70fec9c80f8f706ce17e5f930fdf1`, status completed, conclusion success. Jobs `windows-latest / Debug` (145713785630) and `windows-latest / Release` (145713785836): Restore, Build and Test all success. No older head's run was used. The other runs on the branch belong to earlier heads (`a23f861`, `ba14329`, `39476a6`) and are not evidence for this HEAD.

## 10. Findings

No P0, P1 or P2.

| ID | Severity | Finding |
|---|---|---|
| P3-01 | **P3** | **The F-1 rewrite of B12 dropped the profile-side value clauses; the operative text now contradicts NB-16 and the Taskbook.** Introduced by this PR |
| P3-02 | **P3** | **B13's fail-closed claim and the NB-02 / NB-28 lexical fixture sketches do not match the authoritative read boundary.** Root predates this PR (R2 revision, PR #94); this PR's NB-28 lexical cases inherit it. Executed evidence |
| INFO-1 | INFO | Two historical V0.4 mentions without the supersession note (F-2 residual, non-operative) |
| INFO-2 | INFO | Cross-document asymmetry in the R3 rows |
| INFO-3 | INFO | "items 8–16 now explicitly pin JSON token kinds" is imprecise |
| INFO-4 | INFO | NB-09 and NB-01 now describe the same fixture |
| INFO-5 | INFO | Pre-existing editorial staleness, not introduced by this PR |

### P3-01 — B12 lost its profile-side clauses

**Before** (base `:158`): B12 (b) `PrecisionProfile.RoundingMode == MidpointRounding.ToEven` and `derivation.roundingMode == "ToEven"`; (c) `ExactDecimalText.Format(PrecisionProfile.MinimumAuthoringTolerance)` equals `derivation.t`, likewise for `maximumAbsoluteQuantizationError` and `source.s.value`. Taskbook item 12 carried the same (base `:82`), and B16 stated that these members "need no separate check: B12c pins them to the profile's T/Q/S".

**After** (HEAD): CLOSURE-01 B12 (`:171`) requires only that `derivation.roundingMode`, `derivation.t`, `derivation.maximumAbsoluteQuantizationError` and `source.s.value` "are JSON String and ordinal-equal their generated values". `PrecisionProfile.RoundingMode` no longer appears in any operative check; the only mention left in CLOSURE-01 is the NB-16 fixture row (`:207`, "profile `RoundingMode` ≠ ToEven → B12"). The B16 parenthetical that documented the anchoring was deleted. Taskbook item 12 (`:82`) keeps "then apply the existing ordinal profile/provenance comparisons for NumericRepresentation, RoundingMode and T/Q/S" — a reference to comparisons this PR deleted from both documents — while the Taskbook declares CLOSURE-01 §2–§3 normative for the complete check lists (`:90`).

**Consequences**

- Under the literal operative B12, a record whose profile carries `RoundingMode = AwayFromZero` or any other defined member (`NormalizeAndValidate` checks only `Enum.IsDefined`, `SpatialReferenceDefinition.cs:201-202`) while its provenance still says `"ToEven"` passes B1–B17. Provenance and ID digest are untouched; only the definition fingerprint needs recomputing. The profile-to-provenance anchoring that R2-P2-02 introduced is no longer stated.
- NB-16 still mandates that fixture and attributes it to B12, and the §7 R2-P2-02 closure condition requires B12 "implemented exactly as specified" **and** "NB-14…NB-18 reject each violation class" (`:354`). For this sub-fixture the two halves cannot both hold.
- The T/Q/S anchoring survives only implicitly; the Taskbook's by-reference phrase is the last explicit "profile/provenance" wording.

**Severity.** P3 by the calibration used for specification and test-attribution defects (R4-P3-02, PR #97 F-1): genuine records always pass and the NB-16 matrix row still demands the check.

**Disposition.** Restore the explicit clauses in CLOSURE-01 B12 — profile `RoundingMode == ToEven`; `Format(PrecisionProfile.T / Q / S)` equals `derivation.t` / `derivation.maximumAbsoluteQuantizationError` / `source.s.value` — and make Taskbook item 12 self-contained. Mandatory before the predicate is implemented and before NB-16 is authored. Recommended: fix inside this PR before it leaves Draft, so that `master` never carries the regression.

### P3-02 — the read boundary normalizes provenance before the predicate sees it

§8.2 T1–T5 and T6–T8, together with the source in §8.1, give four consequences.

1. CLOSURE-01 B13 (`:172`) — "any storage-form tampering (whitespace, key reordering, re-serialization) fails closed **without** a digest computation" — and §3.5.1 (`:243`) — "B13 rejects any non-canonical delivery outright" — hold at the predicate boundary only. Records delivered by the authoritative read chain are always canonical; storage-form tampering of a persisted row is normalized and the record is admitted.
2. NB-02 (`:193`) sketches its fixture as "persisted/seeded as the row text" with expected check B13. Taken literally as a row-level test it is unsatisfiable. It is satisfiable only as a constructed record delivered directly to the predicate — which is what §5.3 (`:299`) prescribes and what the sketch contradicts.
3. NB-28's `28.0` / `2.8e1` sub-fixtures and B12's raw-token clause carry the same condition. Through the read chain the delivered token is always the canonical `28`; the lexical clause is a predicate-boundary invariant, not an integrity control on persisted bytes.
4. Every NB fixture whose provenance content differs from the genuine document is necessarily a constructed record, or a row whose fingerprint is recomputed. Otherwise it stops at the read boundary with a fingerprint error instead of the attributed check.

**Impact.** No admission-correctness defect: genuine rows are admitted (G); equivalent storage differences are benign; content tampering is stopped at the boundary or by B8–B17. The defect is the accuracy of a fail-closed claim inside an OPEN P2 fix standard (R2-P2-01), and the precision of two fixture sketches. The PR #97 report's "NB-02 → B13 — verified" (`PRA-03-G1-V0.5-INDEPENDENT-REVIEW.md:84`) was derived on the assumption that the tampered text reaches the predicate; that assumption does not hold for the authoritative chain. It is recorded here, and the reviewer-authored report is left untouched.

**Disposition** (mandatory before NB-02 and NB-28 are authored): state the evaluation surface for each fixture class, and choose between:

- **(A)** accept normalize-and-admit for JCS-equivalent storage-form differences and reword B13, §3.5.1 and NB-02 accordingly, so that B13(a) and B12's lexical clause are described as predicate-boundary invariants. Documentation-only; consistent with the adopted shape and with IB-01/IB-02, which prove byte identity for genuine rows. **Recommended.**
- **(B)** require true fail-closed on storage-form tampering. This needs the read boundary to expose the raw persisted text (the shapes CLOSURE-01 §3.5.1 and §3.5.3 discuss). Not documentation-only; a G1 sub-gate scope change.

The choice is the product owner's.

### INFO notes

- **INFO-1 (F-2 residual).** CLOSURE-01 §6 item 1 (`:318`, not modified by this PR) still reads "V0.3 is superseded by a new V0.4 file, not edited". This is the location PR #97's F-2 cited as `:304`. Taskbook `:8` likewise says "V0.4 is the documentation-only amendment that incorporates…" in a review-basis bullet. Both are lineage history, not operative pointers — CLOSURE-01 `:11` gives the full chain and Taskbook `:5` states the supersession — so F-2's intent is met; the §0.3 sentence "historical V0.4 mentions identify it as superseded by V0.5" is off by these two.
- **INFO-2 (cross-document asymmetry).** CLOSURE-01 §5.2's R3 row (`:290`) still lists NB-19…NB-27 while Taskbook §6 (`:262`) lists NB-19…NB-28. The CLOSURE-01 §4 R3 row (`:270`) and the §7 R3-P2-01 condition (`:356`) do not mention F-1 or NB-28, although F-1 is what makes R3's "exact generated shape" enforceable. Nothing is uncovered: NB-28 is mandatory through the R1-P2-02 condition (`:348`).
- **INFO-3 (wording).** Taskbook `:372`: "items 8–16 now explicitly pin JSON token kinds". Items 10 (persisted-canonicality) and 11 (profile identity pair) pin none. CLOSURE-01 §0.3 lists the precise set.
- **INFO-4 (redundancy).** After the INFO-1 correction, NB-09 (`:200`) and NB-01 (`:192`) describe the same fixture with the same expected check. Harmless.
- **INFO-5 (pre-existing).** Taskbook `:13` cites `plan.md` §§10.46–10.50 although V0.5's own ledger entries are §10.51–§10.55; the new V0.5 follow-up section (`:368`) sits before the R4 disposition section (`:381`) it refers to as history; CLOSURE-01's R2-P3-01 rows (`:271`, `:358`) keep the pre-closure conditional wording while §6.2a item 1 (`:330`) records the completed closure.

## 11. What the second pass changed

The initial pass (conversation only) reached the same verdict with one P3 and three INFO notes. The second pass:

- confirmed every requested check and the verdict independently;
- refined the B12 finding into P3-01 with the cross-document evidence (Taskbook dangling reference, deleted B16 parenthetical, §7 unsatisfiability);
- added P3-02, which the first pass had not examined: the first pass accepted read-chain behaviour from source reading and from the PR #97 report. Executing the probe is what showed the fail-closed claim does not hold for the authoritative chain;
- added INFO-1 and INFO-2;
- replaced two "accepted on faith" items with executed evidence (read-boundary behaviour; `ExactDecimalText.Parse` strictness).

## 12. Final verdict and gates

**APPROVED_WITH_FOLLOW_UP.** All eleven requested checks pass. F-1, F-2 and F-3 are genuinely closed, with the token-kind pins an exact mirror of the generation side; INFO-1/2/3/5 are corrected and the reviewer-authored history is untouched; the change is documentation-only and its exact head has green Windows Debug/Release CI.

Follow-ups, in order:

1. **P3-01** — restore the B12 profile-side clauses. Before the predicate is implemented and before NB-16 is authored; preferably inside this PR.
2. **P3-02** — pin the evaluation surface of the predicate-level fixtures and decide (A) or (B). Before NB-02 and NB-28 are authored.
3. INFO-1…INFO-5 — same bounded documentation touch, or opportunistic.

Until both P3 items are resolved in a reviewed revision, NB authoring stays blocked, as `plan.md` §10.55 already requires.

**Gates unchanged: G0 = `APPROVED_WITH_FOLLOW_UP`; R1-P2-01, R1-P2-02, R2-P2-01, R2-P2-02 and R3-P2-01 all remain OPEN; G1 = NO-GO.** This report closes none of them. It does not merge PR #98, does not convert it from Draft, and authorizes no production implementation.

---

## Appendix A — probe source

`Program.cs` (verbatim). The project is a `net11.0` console application outside the clone with a `ProjectReference` to `WorldView/src/WorldView.Domain/WorldView.Domain.csproj`, built with `dotnet build <probe>.csproj --artifacts-path <dir>` and run with `dotnet <dir>/bin/<probe>/debug/<probe>.dll`.

```csharp
using System.Security.Cryptography;
using System.Text;
using WorldView.Domain.Fields;
using WorldView.Domain.Maps;

static string Sha16(string text) =>
    Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16].ToLowerInvariant();

var projectId = Guid.Parse("0f0f0f0f-1111-2222-3333-444444444444");
var mapId = Guid.Parse("11111111-2222-3333-4444-555555555555");
var revisionId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");

// Emission order of BuildProvenance (ProfileAdoptionValidator.cs:490-513): NOT JCS-canonical key order.
var raw = "{\"schema\":\"profile-adoption/v1\",\"source\":{\"mapId\":\"" + mapId.ToString("D")
    + "\",\"extentRevisionId\":\"" + revisionId.ToString("D")
    + "\",\"extent\":{\"minX\":\"-10\",\"minY\":\"-10\",\"maxX\":\"10\",\"maxY\":\"10\"},"
    + "\"s\":{\"value\":\"0.5\",\"source\":\"user_input\"}},"
    + "\"derivation\":{\"ruleId\":\"local-cartesian-l0/v1\",\"t\":\"0.01\","
    + "\"maximumAbsoluteQuantizationError\":\"0.001\",\"roundingMode\":\"ToEven\","
    + "\"decimalPlaces\":28,\"numericRepresentation\":\"decimal-fixed/28\"},"
    + "\"gateM\":{\"m\":\"1\",\"uNumerator\":\"1\",\"uDenominator\":\"9007199254740992\","
    + "\"multiplier\":\"10\",\"comparison\":\"greater_than_or_equal\",\"result\":\"accepted\"}}";

var canonical = FieldManifestCanonicalizer.Canonicalize(raw);

Console.WriteLine("== 1. Generation-rule premise (R2-P2-01) ==");
Console.WriteLine($"raw (BuildProvenance order) == canonical: {raw == canonical}");
Console.WriteLine($"D_raw    (current rule: hash of pre-canonicalization text) = {Sha16(raw)}");
Console.WriteLine($"D_canon  (amended rule: canonicalize-then-hash)            = {Sha16(canonical)}");
Console.WriteLine($"digests differ: {Sha16(raw) != Sha16(canonical)}");
Console.WriteLine($"canonical derivation object: {canonical[(canonical.IndexOf("\"derivation\"", StringComparison.Ordinal))..(canonical.IndexOf("\"gateM\"", StringComparison.Ordinal) - 1)]}");

var profile = new CoordinatePrecisionProfileRecord
{
    ProfileId = $"profile-{mapId:N}-v2",
    Version = 2,
    CoordinateUnit = "world-unit",
    AxisOrder = SpatialAxisOrder.XY,
    NumericRepresentation = "decimal-fixed/28",
    MaximumAbsoluteQuantizationError = 0.001m,
    RoundingMode = MidpointRounding.ToEven,
    MinimumAuthoringTolerance = 0.01m,
    SmallestMeaningfulFeatureSize = 0.5m,
};

// What the adoption transaction persists (Create mints the fingerprint over normalized content).
var genuine = SpatialReferenceRules.Create(SpatialReferenceRules.CreateDefaultLocalCartesian(projectId, mapId, 0) with
{
    SpatialReferenceId = $"adopted-profile-{mapId:N}-v2-{Sha16(canonical)}",
    DefinitionVersion = 2,
    PrecisionProfile = profile,
    ProvenanceJson = canonical,
});

void ThroughReadBoundary(string label, string rowText)
{
    // Row-level tamper: only provenance_json differs; the fingerprint column is untouched.
    var row = genuine with { ProvenanceJson = rowText };
    var changed = rowText != canonical ? "text changed" : "text unchanged";
    try
    {
        // Exactly the call made by MapSpatialReference (SqliteCoreDomainDatabase.SpatialReferences.cs:283).
        var delivered = SpatialReferenceRules.Validate(row);
        var erased = delivered.ProvenanceJson == canonical;
        var b13OnDelivered = FieldManifestCanonicalizer.Canonicalize(delivered.ProvenanceJson) == delivered.ProvenanceJson;
        var b13OnRaw = FieldManifestCanonicalizer.Canonicalize(rowText) == rowText;
        Console.WriteLine($"{label} [{changed}] -> no throw; delivered == genuine canonical P: {erased}; "
            + $"B13(a) on delivered text: {(b13OnDelivered ? "PASS" : "FAIL")}; "
            + $"B13(a) had the raw row text reached the predicate: {(b13OnRaw ? "PASS" : "FAIL")}");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"{label} [{changed}] -> THROWS at read boundary: {ex.GetType().Name}: {ex.Message.Split('\n')[0]}");
    }
}

Console.WriteLine();
Console.WriteLine("== 2. Row-level provenance tampering through the authoritative read boundary ==");
ThroughReadBoundary("G  genuine canonical row                ", canonical);
Console.WriteLine("   -- JCS-equivalent storage-form tampering --");
ThroughReadBoundary("T1 whitespace added                    ", canonical.Replace("{", "{ ").Replace(",", ", "));
ThroughReadBoundary("T2 key order = BuildProvenance order   ", raw);
ThroughReadBoundary("T3 decimalPlaces 28 -> 28.0            ", canonical.Replace("\"decimalPlaces\":28,", "\"decimalPlaces\":28.0,"));
ThroughReadBoundary("T4 decimalPlaces 28 -> 2.8e1           ", canonical.Replace("\"decimalPlaces\":28,", "\"decimalPlaces\":2.8e1,"));
ThroughReadBoundary("T5 escape variant \\u0070rofile         ", canonical.Replace("\"schema\":\"profile-adoption/v1\"", "\"schema\":\"\\u0070rofile-adoption/v1\""));
Console.WriteLine("   -- content-changing tampering --");
ThroughReadBoundary("T6 decimalPlaces 28 -> \"28\" (string)  ", canonical.Replace("\"decimalPlaces\":28,", "\"decimalPlaces\":\"28\","));
ThroughReadBoundary("T7 fixed token result -> \"rejected\"   ", canonical.Replace("\"result\":\"accepted\"", "\"result\":\"rejected\""));
ThroughReadBoundary("T8 unknown root member \"note\":\"x\"   ", "{\"note\":\"x\"," + canonical[1..]);

Console.WriteLine();
Console.WriteLine("== 3. ExactDecimalText.Parse canonical strictness (B16 / NB-23) ==");
foreach (var sample in new[] { "1.5", "1.50", "+1.5", "1e2", "01", "0", "-0", " 1.5", "1.5 ", ".5", "1.", "-2.25" })
{
    try
    {
        var roundTrip = ExactDecimalText.Format(ExactDecimalText.Parse(sample)) == sample;
        Console.WriteLine($"Parse(\"{sample}\") -> ok; Format(Parse(text)) == text: {roundTrip}");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Parse(\"{sample}\") -> throws {ex.GetType().Name}");
    }
}
```

Scope of the evidence: one hand-built adoption-shaped document, one call path (`SpatialReferenceRules.Validate`, the call `MapSpatialReference` makes at `:283`). It does not exercise SQLite, `FindSpatialReferenceDefinition` or the Domain service; those add no further transformation of `ProvenanceJson` on the cited lines.
