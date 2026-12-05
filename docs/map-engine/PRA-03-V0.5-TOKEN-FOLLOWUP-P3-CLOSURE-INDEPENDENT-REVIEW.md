# PRA-03 V0.5 Token-Follow-up P3 Closure — Independent Fresh-Clone Review (P3-01 / P3-02 Verification)

- Review ID: `PRA-03-V0.5-P3CLOSURE-RV1`
- Date: 2026-12-06
- Reviewer: independent reviewer execution (fresh clone; no participation in PR #98 authorship or in the PR #99 report)
- Reviewed object: PR #98 `docs: PRA-03 V0.5 token-type and review follow-up`, branch `docs/pra-03-v0.5-token-type-followup`
- **Base SHA: `82e4fdab672b387eaf874167ef38947a150e3d7a`** (`master`; PR #98 `baseRefOid` verified via GitHub API)
- **Target HEAD SHA: `7b307b16c00cbcb0a5ebedcdce68aaf62fc40443`** (PR #98 `headRefOid` verified via GitHub API; exact match confirmed after checkout — see §1)
- Review request: PR #98 comment `7442484529` (2026-12-05)
- Historical report: PR #99 (`PRA-03-V0.5-TOKEN-FOLLOWUP-INDEPENDENT-REVIEW.md`) reviews `fb9fb6115fd70fec9c80f8f706ce17e5f930fdf1` only. **Its conclusions are not inherited by this review**; it is used solely as the record of the P3-01/P3-02 findings that this review verifies as closed.
- Verdict: **APPROVED** — P3-01 **PASS**, P3-02 **PASS**; no new P0/P1/P2/P3 findings. The condition stated in the PR #98 body for leaving Draft ("a new independent fresh-clone review of the exact final HEAD … must confirm P3-01/P3-02 are genuinely closed") is **met**. Gate ownership and the Ready conversion remain with the product owner (§12).

---

## 1. Review environment, independence and checkout verification

1. **Fresh clone.** The repository was cloned to a dedicated review directory (`C:\projects\review-pr98-freshclone`) over SSH (`git@github.com:luqizheng/worldview.git`, port 443 route). No developer working directory or existing worktree was used; the clone was created for this review and its working tree was clean throughout (`git status --porcelain` empty before checkout).
2. **Checkout.** `git checkout 7b307b16c00cbcb0a5ebedcdce68aaf62fc40443`; `git rev-parse HEAD` returned exactly `7b307b16c00cbcb0a5ebedcdce68aaf62fc40443`. The base commit `82e4fdab672b387eaf874167ef38947a150e3d7a` resolves in the clone and is the tip of the cloned default branch (i.e., the PR's base is current `master`).
3. **History integrity.** The branch carries 10 commits on top of the base; the final commit `7b307b16` ("docs(pra-03): close review P3-01/P3-02 …") is appended directly on top of the previously reviewed `fb9fb611` — linear history, **existing history not rewritten**, as claimed in the PR body and plan.md §10.56.
4. **Nature of this review.** The reviewed change is documentation-only (§8). No build, test execution or probe program was required or run; consistent with the precedent of the PR #97/R4 reviews of docs-only changes. The source-code claims newly introduced by the final commit were re-derived by **read-only inspection of the source files at the reviewed HEAD** (§9). The reviewer did not modify PR #98's documents, `plan.md`, PR #98's branch, PR #99, or any reviewer-authored evidence.
5. **Review-request requirements** (comment `7442484529`) were used as the verification checklist; every numbered item is addressed in §4–§10.

## 2. Scope of the diff

`git diff --name-only 82e4fdab..7b307b16` returns **exactly three files** (total +156/−69):

| File | Delta (base → HEAD) | Of which the P3-closure commit `7b307b16` (vs `fb9fb611`) |
|---|---|---|
| `docs/map-engine/PRA-03-G0-P2-CLOSURE-01.md` | +87/−36 (123 lines changed) | +~57/−29 |
| `docs/map-engine/PRA-03-IMPLEMENTATION-TASKBOOK-v0.5.md` | +~53/−21 (74 lines changed) | +~32/−19 |
| `plan.md` | +28/−0 | +20/−0 (new §10.56) |

No production source, test, schema, migration, configuration, project or CI file is touched. The delta of the appended commit matches the scope declared in the review request and PR body.

## 3. plan.md reading (review-request step 2)

`plan.md` (1,328 lines) was read in full. PRA-03-relevant phase records and the current gate were verified:

- §10.50 (R4 independent review): five P2 fix standards pass specification-level re-verification only; all five OPEN; R4-P3-02 mandates the B8-before-B11/B12 order correction before NB-13/NB-17 authoring.
- §10.51–§10.54 (V0.5 taskbook, V5-P3-01/02/03): final normative order fixed as **B1 → B2 → B3 → B4 → B5 → B6 → B8 → B14 → B9 → B11 → B12 → B15 → B16 → B17 → B13 → B7 → B10**; NB-01 → B7; NB-13/NB-17 → B8; NB-19/20/21 → B14.
- §10.55 (V0.5 integration): PR #97 report (`APPROVED_WITH_FOLLOW_UP`, F-1/F-2/F-3 P3) merged (`13670103`); PR #96 V0.5 merged at `82e4fdab` (= this PR's base) with exact-head CI run `47476819134`.
- §10.56 (new in this PR): PR #99 report record (reviews `fb9fb611`, preserved unmodified); P3-01/P3-02 findings; **product-owner decision on P3-02 = option A** (read chain keeps normalization; no production code change); closure revision scope; review request for the final HEAD; gate restated.
- **Gate at HEAD (consistent across plan.md §10.56, CLOSURE-01 header/§0.4/§7, Taskbook header/disposition sections, and the PR body):** G0 = `APPROVED_WITH_FOLLOW_UP`; R1-P2-01, R1-P2-02, R2-P2-01, R2-P2-02, R3-P2-01 **all OPEN**; **G1 = NO-GO**; PR #98 remains Draft; no production implementation or predicate implementation authorized; PR #98 / PR #99 must not be merged by this revision.

## 4. P3-01 verification — **PASS**

P3-01 (PR #99 finding): the F-1 rewrite of B12 dropped the profile-side value clauses; the operative B12 text at `fb9fb611` contained only profile `NumericRepresentation` (clause 1) and a dangling formulation ("ordinal-equal their generated values") for the remaining strings, with no `RoundingMode == ToEven` clause and no T/Q/S `ExactDecimalText.Format` bindings; NB-16 and Taskbook item 12 referenced comparisons that no longer existed in any operative check.

Verified at HEAD `7b307b16`:

| # | Requirement (review request) | Evidence at HEAD | Result |
|---|---|---|---|
| 1 | Clause (1): `PrecisionProfile.NumericRepresentation == "decimal-fixed/{N}"` (ordinal), `N` = parsed `decimalPlaces` | CLOSURE-01 §3.2 B12 (line 182), clause (1); Taskbook §2.1 item 12 (line 83), clause (1) | present |
| 2 | Clause (2): `derivation.numericRepresentation` JSON String, ordinal-equal to that value | CLOSURE-01 B12 clause (2); Taskbook item 12 clause (2); token-kind pre-check stated ("checked before their value comparisons") | present |
| 3 | Clause (3): `PrecisionProfile.RoundingMode == MidpointRounding.ToEven` | CLOSURE-01 B12 clause (3) with source basis ("generation-side validation checks only `Enum.IsDefined`, `SpatialReferenceDefinition.cs:201-202`, so any other defined member rejects here"); Taskbook item 12 clause (3); NB-16 sub-fixture (3) names `AwayFromZero` as the example only B12 rejects | present |
| 4 | Clause (4): `derivation.roundingMode` JSON String, ordinal-equal `"ToEven"` | CLOSURE-01 B12 clause (4); Taskbook item 12 clause (4); NB-16 sub-fixture (4) ("String token preserved") | present |
| 5 | Clauses (5)–(7): `ExactDecimalText.Format` of profile T/Q/S ordinal-equal to `derivation.t` / `derivation.maximumAbsoluteQuantizationError` / `source.s.value` | CLOSURE-01 B12 clauses (5)–(7); Taskbook item 12 clauses (5)–(7); NB-16 sub-fixtures (5)–(7) | present |
| 6 | F-1 token-kind / decimalPlaces canonical-lexical / Int32-range / no-coercion requirements retained | CLOSURE-01 B12 opening sentence (JSON Number token kind; ASCII digits only; no sign/leading zero/decimal point/exponent; Int32 range; `"28"` never coerced; "No value conversion may erase token kind or lexical spelling before validation") — **byte-for-byte the same requirements present at `fb9fb611`** (old row compared); Taskbook item 12 identical; NB-28 unchanged in these respects | retained |
| 7 | NB-16 covers each clause as a separate sub-fixture, first failing check B12 | CLOSURE-01 §3.4 NB-16 (line 218): "parameterized over the seven B12 consistency clauses, one sub-fixture per clause with all earlier checks passing: (1)…(7) … Each sub-fixture's first failing check is B12"; header annotated "(R2-P2-02; **P3-01 coverage completed**)" | satisfied |
| 8 | Taskbook item 12 self-contained, identical semantics, dangling reference removed | Taskbook item 12 (line 83) restates all seven clauses explicitly and closes with "Identical semantics: CLOSURE-01 §3.2 B12". The dangling phrase present at `fb9fb611` ("then apply the existing ordinal profile/provenance comparisons for NumericRepresentation, RoundingMode and T/Q/S") **no longer exists in any operative text**; it survives only inside the disposition section (line 387) as the *description of its own removal* | satisfied |
| 9 | Seven-clause restoration justified against the generation side | B12 records that the generation side emits exactly these bindings (`ProfileAdoptionValidator.cs:448-458,477-514`) while `NormalizeAndValidate` enforces none of them (`SpatialReferenceDefinition.cs:190-207`) — both citations re-derived against the actual source (§9) | verified |

**P3-01 disposition: genuinely closed at the operative-check level, at the NB-matrix level, and at the taskbook level; the three artifacts are semantically identical.**

## 5. P3-02 verification — **PASS**

P3-02 (PR #99 finding): B13's fail-closed claim ("any storage-form tampering … fails closed") and the NB-02/NB-28 lexical fixture sketches did not match the authoritative read boundary, which normalizes JCS-equivalent storage-form differences before delivery and admits them; only content-changing tampering without a fingerprint update is rejected at the read boundary. Product-owner decision: **option A** (recorded in CLOSURE-01 §0.4/§3.5.1, Taskbook item 7/10, plan.md §10.56).

Verified at HEAD `7b307b16`:

| # | Requirement (review request) | Evidence at HEAD | Result |
|---|---|---|---|
| 1 | Genuine rows: byte-identical delivery promise consistent with IB-01/IB-02 per-record SQLite integration verification | CLOSURE-01 §3.5.1 band 1 (line 256): delivery is the fixed-point identity, "not an assumption: IB-01/IB-02 prove it per-record against the raw SQLite column"; B7 (line 177) scopes byte-identity to genuine records "proven per-record by the mandated integration test, §3.4 IB-01/IB-02"; Taskbook item 7 identical | consistent |
| 2 | JCS-equivalent storage-form differences: normalize-and-admit, no fail-closed claim | CLOSURE-01 §3.5.1 band 2 (line 257): "**not** rejected … It MUST NOT be claimed that such rows fail closed at the read boundary or at B13"; B13 (line 183) "MUST NOT be claimed to fail closed anywhere"; B7 "not claimed to fail anywhere"; Taskbook items 7/10, §6 IB row (line 264), §7 risk (line 285) identical in sense | satisfied |
| 3 | Content-changing tampering without fingerprint update rejected at the read boundary | CLOSURE-01 §3.5.1 band 3 (line 258): fingerprint check throws before any Branch B check runs; B13 boundary-responsibilities clause (line 183); Taskbook item 7 last sentence | satisfied |
| 4 | B13/B7 titles, responsibilities and order consistent; B13 before B7 | CLOSURE-01 B13 = "Predicate-input canonicality and encoding integrity (R2-P2-01; P3-02 evaluation-surface correction)" (line 183); B7 = "Digest binding over as-delivered provenance text …" (line 177); B13 evaluated on the text **as delivered to the predicate**, "never the raw SQLite TEXT bytes"; normative order (line 189) — **byte-identical to the pre-closure order line** (diff-verified: no change to any "Evaluation order (normative)" line) — places B13 before B7; Taskbook item 10 (line 81) before item 7 (line 78), order line 89 identical in sense ("… → 10 → 7, fail-closed otherwise"); G1 sub-gate item 0 retitled wording only ("B13 predicate-input canonicality/ASCII") | consistent |
| 5 | NB-02 / NB-28 lexical fixtures pinned as predicate-level constructed-record fixtures | CLOSURE-01 NB-02 (line 204): "**Predicate-level constructed-record fixture** — NOT delivered through the SQLite authoritative read chain … handed directly to the admission predicate … the test does not persist it as a row" (old row claimed "persisted/seeded as the row text" — replaced); NB-28 (line 230): `28.0`/`2.8e1` sub-fixtures "**predicate-level constructed-record fixtures** … the authoritative read chain normalizes such numeric spellings before delivery and is NOT claimed to pass them through"; String `"28"` vs Number `28` token-kind distinction "remains a predicate-level requirement regardless of read-boundary normalization"; Taskbook §6 evaluation-surface note (line 279) makes this **binding on NB test authoring** | satisfied |
| 6 | Probe not described as a real SQLite integration test | CLOSURE-01 §3.5.1 "Evidence boundary of the read-boundary probe (P3-02)" (line 262): the probe "called `SpatialReferenceRules.Validate` directly … did **not** pass through real SQLite … MUST NOT be described as a SQLite integration test"; the genuine positive integration evidence remains IB-01/IB-02; Taskbook §6 note: "hand-built fixtures MUST NOT be described as having passed that chain. Only IB-01/IB-02 exercise real SQLite" | satisfied |
| 7 | IB-01/IB-02 real-SQLite integration requirements not weakened or deleted | The IB-01/IB-02 definition block (CLOSURE-01 §3.4, lines 234–235) is **byte-identical between `fb9fb611` and `7b307b16`** (extract-and-diff verified); §5.2 matrix rows retain the full IB wording; Taskbook §6 IB row strengthened ("for genuine records") with the normalize-and-admit note appended; §7 R2-P2-01 condition additionally requires the read-boundary delivery semantics | not weakened |
| 8 | No operative text still claims storage-form fail-closed at the read boundary | Full-document sweep: every operative occurrence of "storage-form" is paired with normalize-and-admit / "MUST NOT be claimed to fail closed"; the only unconditional "fails closed" claims remaining at B13 are for **as-delivered** non-canonical/non-ASCII text (predicate-input invariants), which is exactly the option-A semantics; §3.5.2 fail-closed enumeration (line 272) explicitly excludes band 2 from the enumeration | satisfied |

**P3-02 disposition: genuinely closed under option A at the CLOSURE-01, Taskbook and plan.md levels, with the evidence-boundary distinction between the review probe and real-SQLite integration recorded verbatim.**

## 6. Normative evaluation order and first-failure attribution

- The normative order at HEAD is unchanged by the closure revision: the CLOSURE-01 §3.2 order line and the Taskbook §2.1 order line contain **zero diff hunks** between `fb9fb611` and `7b307b16` (grep-verified), and equal the final order recorded in plan.md §10.52/§10.54 and the R4 disposition (Taskbook line 397).
- All NB first-failing-check attributions were re-checked against that order: NB-01/NB-09 → B7 (B6 shape passes); NB-02 → B13; NB-03 → B9; NB-04/NB-06 → B6; NB-05 → B3; NB-07/NB-13/NB-17 → B8; NB-08 → B4; NB-10 → B2; NB-11/NB-12 → B5; NB-14/NB-15/NB-18 → B11; NB-16 (1)–(7) → B12; NB-19/NB-20/NB-21 → B14; NB-22 → B15; NB-23/NB-24 → B16 (with the correct note that decimal re-spellings are JSON strings invisible to B13); NB-25/NB-26/NB-27 → B17; NB-28 → the owning check per member, B12 first-fails for `decimalPlaces` variants. **No attribution contradicts the normative order.**
- NB-09's enumeration of passing checks ("B8/B9/B11/B12/B14–B17 plus B13 all pass") is a membership statement, not an order statement; it is consistent with the normative order.
- Historical dated records (Taskbook §9 R3 disposition "items 13–16 evaluate between 9 and 10"; R2 disposition "persisted-canonicality") preserve the intermediate R3-era wording; the final order is restated at three operative locations (§2.1 line 89, §5 G1 item 0, R4 disposition line 397) and the superseded status is explicit. This is the documented historical-record convention (INFO-1 in §11).

## 7. Cross-document consistency

- **Titles/terminology:** "predicate-input canonicality and encoding integrity" (B13 / item 10) and "digest binding over as-delivered provenance text" (B7 / item 7) are used identically in CLOSURE-01 §0.4/§3.2/§3.5.1/§3.5.2/§4/§7, Taskbook header/item 7/item 10/G1 item 0/§6/§7/disposition, and plan.md §10.56.
- **Test numbering:** NB-01…NB-28, NA-01…NA-08, IB-01/IB-02 consistent across CLOSURE-01 §3.4/§5.2 and Taskbook §2.1/§5/§6.
- **Gate/status statements:** identical gate content in all three documents (G0 `APPROVED_WITH_FOLLOW_UP`; five P2 OPEN; G1 NO-GO; Draft; no production authorization); CLOSURE-01 header status "READY_FOR_INDEPENDENT_REVIEW" and Taskbook header "AWAITING TARGETED INDEPENDENT REVIEW" match the state this review answers.
- **F-2 compliance retained:** operative pointers target Taskbook V0.5; V0.4 mentions carry "(superseded by V0.5)"; the V0.4 file is not modified (not present on the branch — verified: only three files changed).
- **plan.md §10.56** accurately records the PR #99 report (branch `review/pra-03-v0.5-token-followup-independent-review` @ `e51949d9…`, Draft PR #99, reviews `fb9fb611`), the option-A decision, the revision scope and the review request.

## 8. Scope, documentation-only status and evidence preservation

1. Exactly three files changed (§2); all are Markdown; no code, tests, schema, migration, configuration or CI change — the "documentation-only" claim in the PR body and plan.md §10.56 is verified.
2. §3.5.3 "Rejected alternatives" is **byte-identical** between `fb9fb611` and `7b307b16` (extract-and-diff verified), as claimed in the review request.
3. The appended commit's declared scope (§0.4 revision record; B7/B12/B13 restatements; NB-02/NB-16/NB-28; §3.5.1 rewrite + evidence-boundary paragraph; §3.5.2 sync; §4/§7 sync; Taskbook header/basis/items 7/10/12/G1 item 0/§6 note/§7 risk/disposition section; plan.md §10.56) accounts for **all** diff hunks reviewed; no undeclared change was found.
4. The reviewer-authored PR #99 report is **not present** on the PR #98 branch (`git ls-files` negative) — references to it are by path + branch + commit, so "the reviewer-authored PR #99 report is not modified" holds literally.
5. Reviewer-authored evidence protected by prior tasks (`PRA-03-G0-INDEPENDENT-SOURCE-REVIEW-R1.md` etc.) is untouched by this branch's diff (only three files changed).

## 9. Source-claim re-derivation (read-only, at reviewed HEAD)

The closure revision introduces new source citations in B12/B13. These were re-derived against the actual source tree at the reviewed HEAD (source files are identical to base, since the PR is docs-only):

| Claim | Citation | Verified against |
|---|---|---|
| `NormalizeAndValidate` enforces none of the seven B12 clauses against the profile record; profile checks are shape/`Enum.IsDefined` only | `SpatialReferenceDefinition.cs:190-207` (`:193-194` ProfileId shape + `Version >= 1`; `:200` `RequireIdentifier(NumericRepresentation)`; `:201-202` `Enum.IsDefined(RoundingMode)`; `:203-206` positivity) | exact — no value-equality check exists for NumericRepresentation content, RoundingMode==ToEven, or T/Q/S↔provenance |
| Read boundary normalizes provenance and rejects content tampering via the fingerprint check | `SpatialReferenceDefinition.cs:163-171` (`Validate` → `NormalizeAndValidate` → `ComputeFingerprint` comparison → throw → return normalized) and `:209-215` (four `CanonicalObject` calls incl. `ProvenanceJson` at `:214`) | exact — matches §3.5.1 bands 2/3 and B13's boundary-responsibilities statement |
| Generation side emits exactly the seven bindings; profile identity pair minted as claimed | `ProfileAdoptionValidator.cs:425` (`version = DefinitionVersion + 1`), `:429` (`profileId = $"profile-{facts.MapId:N}-v{version}"`), `:450-451`, `:454` (`NumericRepresentation = $"decimal-fixed/{prepared.PStar}"`), `:456` (`RoundingMode = MidpointRounding.ToEven`), `:455/457/458` (Q/T/S) | exact |
| Digest minted over pre-canonicalization `BuildProvenance` text (R2-P2-01 basis, unchanged) | `ProfileAdoptionValidator.cs:426-428`; `BuildProvenance` `:477-514` (mapId "D" at `:481`, emitted `:492`) | exact |

Pre-existing citations (e.g., `SqliteCoreDomainDatabase.SpatialReferences.cs:201/283/316`) were verified in the R2/R3/R4 rounds against the same source content and are not re-litigated here; nothing in this diff altered them.

## 10. CI verification (review-request step 5)

GitHub Actions run **`47549389732`** (event `pull_request`): `headSha = 7b307b16c00cbcb0a5ebedcdce68aaf62fc40443` (exact match with the reviewed HEAD), conclusion **success**; both `windows-latest / Debug` and `windows-latest / Release` completed successfully. The superseded-head run `47532887229` (`fb9fb611…`) is correctly treated in the PR body as evidence for that earlier HEAD only.

## 11. Findings

**No new P0/P1/P2/P3 findings.** Two non-blocking observations are recorded for completeness:

- **INFO-1 (historical vocabulary in dated records):** the Taskbook's dated historical sections (§9 R2/R3/V0.4 dispositions) retain the pre-P3-02 labels "persisted-canonicality" (for B13/item 10) and "byte-transparency" (R2 review-basis entry), and the R3 disposition preserves the intermediate order sentence. This is the documented historical-record convention: CLOSURE-01 §0.4 explicitly annotates the retained label, and the Taskbook's own P3-closure disposition (line 388) documents the retitling. No operative text is affected; no action required.
- **INFO-2 (pre-existing, outside this PR's diff):** plan.md §10.48.1 references PR #93's "plan.md §10.49 record"; that record exists only on the superseded PR #93 branch's own ledger, never in `master`. The reference is present verbatim at the base commit and is a historical statement about the competing draft; no action required for this PR.

The prior P2 findings (R1-P2-01, R1-P2-02, R2-P2-01, R2-P2-02, R3-P2-01) remain **OPEN** by design: this documentation defines fix standards; closure requires implementation at the G1 predicate sub-gate and independent per-finding re-verification (CLOSURE-01 §7). Nothing in this review closes them.

## 12. Verdict

- **P3-01: PASS. P3-02: PASS.**
- **Verdict: APPROVED.** No new findings at any severity; the two INFO notes above require no action and do not condition acceptance.
- **Draft-eligibility condition: met.** The PR #98 body conditions leaving Draft on "a new independent fresh-clone review of the exact final HEAD [confirming] P3-01/P3-02 are genuinely closed". This review confirms both, at the exact HEAD `7b307b16c00cbcb0a5ebedcdce68aaf62fc40443`, from a fresh clone, with CI verified on the same SHA. Conversion of PR #98 to Ready, its integration, and all subsequent gate decisions (including NB test authoring) remain with the product owner per the standing gate discipline; this review authorizes no production implementation, no predicate implementation, no schema/persistence change, and no merge of PR #98 or PR #99.
- **Gate (restated, unchanged):** G0 = `APPROVED_WITH_FOLLOW_UP`; R1-P2-01, R1-P2-02, R2-P2-01, R2-P2-02, R3-P2-01 all OPEN; G1 Identity Mapping = **NO-GO** until the specified predicate sub-gate is implemented, CI-verified at its exact HEAD and independently reviewed finding-by-finding (CLOSURE-01 §7; Taskbook §5 G1, §9 execution order).

---

*Review method disclosure: docs-only review. Verification was performed by (a) exact-SHA checkout and SHA comparison, (b) full read of the three documents at the reviewed HEAD, (c) base-relative and `fb9fb611`-relative diff inspection including byte-identity extraction of unchanged sections, (d) read-only inspection of the five cited production source locations for the newly introduced claims, and (e) GitHub API verification of PR metadata, review comment `7442484529` and CI run `47549389732`. No tests, builds or probe programs were executed; none were required because no executable content changed.*
