# PRA-03 G1 Predicate Sub-gate Taskbook V0.5 — Independent Review (Fresh Clone)

**Review result: APPROVED_WITH_FOLLOW_UP**
**Review date:** 2026-12-05
**Reviewed object:** PR #96 — `docs/pra-03-r4-p3-g1-predicate-subgate` @ `30d585679988c51a029e8434f170fca54b326338` (fixed review HEAD; also the live PR head at review time), covering:

- `docs/map-engine/PRA-03-G0-P2-CLOSURE-01.md` (R4-P3 follow-up revision)
- `docs/map-engine/PRA-03-IMPLEMENTATION-TASKBOOK-v0.5.md` (new file, 385 lines)
- `plan.md` (§10.51–§10.54)

**Reviewer independence:** fresh clone of `git@github.com:luqizheng/worldview.git` into a dedicated temporary directory (2026-12-05, SSH); no reuse of any author working tree, build output or unlisted local file; `plan.md` read first as the project rules ledger; all conclusions re-derived from the fixed-HEAD checkout with file paths and line numbers. No build/test cycle was run because the reviewed PR is documentation-only; the executed checks are the source-level verifications listed in §3.

---

## 1. Review object and fixed SHA

| Item | Value | Verified |
|---|---|---|
| Fixed review HEAD | `30d585679988c51a029e8434f170fca54b326338` | `git checkout` succeeded; `git rev-parse HEAD` = exact match; working tree clean |
| PR #96 live head | `30d585679988c51a029e8434f170fca54b326338` | `gh pr view 96`: OPEN / Draft / base `master` / headRefOid exact match — the review covers the current PR head, no drift |
| PR #96 CI | run `47476819134` | `gh run view 47476819134`: `conclusion=success`, `status=completed`, `headSha` = exact fixed HEAD. Windows Debug/Release Restore/Build/Test passed (taskbook-stated; independently re-queried) |
| Merge base | `master` @ `3f22912c8c193fd37b99a367c739f71566fbfd5b` | PR diff vs master: 3 files, +463/−10 — docs-only; no source, test, schema, migration or configuration change (review-taskbook constraint honored) |
| Branch commits | 10 (`42c3903`…`30d5856`) | `git log master..30d58567` |

## 2. Independent clone and checkout evidence

- Clone: fresh temp directory, `git clone git@github.com:luqizheng/worldview.git` (SSH); clone-time `master` = `3f22912c`.
- `git fetch origin pull/96/head:pr-96` → `30d585679988c51a029e8434f170fca54b326338` (matches fixed HEAD; PR head re-confirmed via `gh`).
- Checkout of the fixed SHA verified by `git cat-file -t` (`commit`) and `git rev-parse HEAD`; `git status --short` empty.
- `plan.md` (1,301 lines at the fixed HEAD) was read in full before the PR diff, per the review discipline.
- Reviewer-authored evidence integrity re-verified: `git diff 4c3b10ff HEAD -- docs/map-engine/PRA-03-G0-INDEPENDENT-SOURCE-REVIEW-R1.md` is empty (R1 report byte-identical to the PR #92 merge state, as CLOSURE-01 §6 item 1 claims). PR #96's diff touches only the three listed files; V0.3/V0.4 taskbooks and the R1 report are untouched.

## 3. Scope and what was actually executed

Executed (source-level, at the fixed HEAD):

1. Full read of `plan.md`, the PR #96 diff (all three files), the complete CLOSURE-01 (346 lines) and Taskbook V0.5 (385 lines), plus the V0.4 order line and the R1-disposition R3 section for residual-order sweep.
2. Independent re-derivation of NB-01…NB-27 first-failing-check attributions against the final normative order (§5/B below) — logical derivation from the check definitions, **not** executed tests.
3. Source-fact verification of every load-bearing citation in the canonicalize-then-hash chain and the B14–B17 generation-side mirror, against the fixed-HEAD tree (source identical to the CLOSURE-01 audit baseline `4c3b10ff`, which is docs-only downstream of it):
   - `ProfileAdoptionValidator.cs`: constants `:132-139`; digest minted over pre-canonicalization `BuildProvenance` text `:426-428` (`digest = CanonicalJson.Sha256Hex(provenance)[..16]`, `provenance = BuildProvenance(...)`); profile identity mint `:425-429,448-458`; `BuildProvenance` `:477-514` incl. `decimalPlaces` emitted as a **bare JSON number** at `:505` and all other values as quoted strings; `ValidateProvenanceDocument` `:516-622`; `RequireObject` `:624-654` (duplicate `:636-640`, missing `:643-647`, unknown `:649-653`); `RequireString` `:646-653` (ValueKind == String enforced); `RequireGuid` `:678-687` (TryParseExact "D" + ordinal round-trip); `RequireDecimal` `:689-712` (RequireString → strict Parse → Format compare); `RequireNonNegativeInteger` `:714-732` (**ValueKind == Number** + canonical base-10 spelling, no sign/leading zeros, Int32 range); `RequireToken` call sites `:542,576,579,584,593,600-608`.
   - `SqliteCoreDomainDatabase.SpatialReferences.cs`: adoption `Create` call `:201`; read-path `Validate` `:283` (R4-P3-01 corrected citation confirmed exact); persisted `validated.ProvenanceJson` `:316`.
   - `SpatialReferenceDefinition.cs`: all four JSON fields canonicalized in `NormalizeAndValidate` `:209-215` with provenance replacement at `:214`; `CanonicalObject` `:218+`; profile identifier-shape/`Version >= 1` only at `:193-194` (B11's "neither equality enforced today" claim verified); fingerprint payload `:245-272` excludes `CreatedAtUtcMs` (A9 timestamp-independence verified) and uses `ExactDecimalText.Format` for T/Q/S.
   - `ReadMapSceneProjectionSourceUseCase.cs`: geometry-forces-profile gates `:92-96` and `:132-133`.
   - `FieldManifestCanonicalizer.cs:24-44` (RFC 8785 wrapper) and `CanonicalJson.cs:54-64` (`Sha256Hex`, lowercase `x2` hex), key sort at `CanonicalJson.cs:86-88`.
   - `ExactDecimalText.cs:125-133` — `Parse` is canonicality-strict by construction (Format round-trip; rejects leading zeros/plus, trailing fraction zeros, "-0", exponent, whitespace), making B16 well-defined under either Parse behavior.
4. GitHub-state checks: PR #96 head/base/state via `gh pr view`; fixed-HEAD CI run via `gh run view`.
5. Residual-order sweep: grep across `plan.md` + `docs/` for superseded order strings (`B8 → B9 → B14`, `→ 11 → 12 → 4`, etc.).

Not executed (see §9): no build, no test run, no fixture execution, no implementation of any A/B check. CI run `47476819134` is accepted as completed evidence for the docs-only HEAD and does not substitute for this review.

## 4. Scope A — Branch B order consistency

**Conclusion: PASS.** The final normative order

`B1 → B2 → B3 → B4 → B5 → B6 → B8 → B14 → B9 → B11 → B12 → B15 → B16 → B17 → B13 → B7 → B10`

is present, identical, and mutually consistent at all five locations that assert it:

| Location | Evidence |
|---|---|
| CLOSURE-01 §3.2 evaluation order | `PRA-03-G0-P2-CLOSURE-01.md:165` (annotated; B10 as fail-closed catch-all) |
| CLOSURE-01 §0.2 R4 record | `:44` (states final order explicitly; V5-P3-03 correction applied) |
| Taskbook V0.5 §2.1 | `PRA-03-IMPLEMENTATION-TASKBOOK-v0.5.md:88` — item mapping 1→2→3→4→5→6→8→13→9→11→12→14→15→16→10→7 (items: 7=B7, 8=B8, 10=B13, 13=B14) ≡ the B-order, fail-closed otherwise |
| Taskbook V0.5 §5 G1 sub-gate + R4 disposition | `:170` (order gate) and `:371` (V5-P3-03-corrected paragraph) |
| plan.md §10.52 / §10.54 | `plan.md:1273` and `:1298` |

Specific required relations verified:
- **B8 before B14** (parse + schema before member sets): `:165`, `:88`, `:170` ✓ — and B8's definition (`:154`) fails on missing `schema`, so NB-07's "missing `schema` member" correctly trips B8 before B14 would.
- **B14 before B9/B11/B12/B15–B17**: `:165` ✓; B14's own text (`:160`) explicitly states B8 alone does not provide member exactness; V0.5 sub-gate item 0 (`:170`) forbids reintroducing the superseded V0.4 order.
- **B13 before B7** (canonicality/ASCII fail-closed before digest): `:165`, B7's definition (`:153` "evaluation of B7 occurs after B13"), B13's definition (`:159` "evaluated before B7"), §3.5.2 item 4 (`:236` "after B14–B17 … and B13") ✓.
- Dependency soundness: every provenance-dependent check (B8/B9/B12/B13/B14/B15/B16/B17) executes at or after B8; B1–B6 (binding/profile/version/capabilities/frame/ID shape) need no provenance and correctly precede it. No R4-P3-02-type unsatisfiability remains.

Residual order-related notes (graded in §8): the superseded V0.4 file still carries the intermediate order (`PRA-03-IMPLEMENTATION-TASKBOOK-v0.4.md:88`) without a superseded marker, and CLOSURE-01 §3.5.2's fail-closed enumeration (`:239`) lists B12 after B17 as a by-category list; neither is a normative order statement, but both are recorded as findings/INFO.

## 5. Scope B — NB-01…NB-27 first-failing-check attribution

**Conclusion: PASS — all 27 attributions independently re-derived and consistent with the final order.** Method: for each row of CLOSURE-01 §3.4 (`:177-205`), take the fixture sketch, assume all earlier checks pass, and derive the first check that fails.

Key items re-derived in detail:

- **NB-01 → B7 (B6 passes)** — verified. B6 (`:152`) pins only the ID pattern `adopted-profile-{mapId:N}-v{V}-{D}` with `D` = 16 lowercase hex; a one-hex-character digest substitution preserves that shape, so B6 passes and B7 (`D == SHA256(UTF8(P))[..16]`) is the first and only failure. Matches the corrected `:179` ("B7 (B6 passes)").
- **NB-13 / NB-17 → B8** — verified. Unparseable text (`:191`) and null/empty/whitespace (`:195`) both fail B8's parse (`:154`) before any provenance-dependent check or hashing. Consistent with R4-P3-02's resolution.
- **NB-19 / NB-20 / NB-21 → B14** — verified. Unknown (`:197`), missing (`:198`), duplicate (`:199`) members are all B14 classes; with B14 immediately after B8, missing members are rejected before B9/B12/B15–B17 dereference them (NB-20's updated fixture text states exactly this). NB-19's note that the fixture "stays otherwise byte-canonical" is redundant under the final order (B14 precedes B13 regardless) but harmless — see INFO-2.
- **NB-02 → B13** — verified: content-preserving re-serialization passes B14/B9/B12 value checks and fails B13's `Canonicalize(P) == P` before B7; this is also what distinguishes NB-02 from NB-01.
- **NB-03→B9, NB-04→B6, NB-05→B3, NB-06→B6, NB-07→B8, NB-08→B4, NB-10→B2, NB-11→B5, NB-12→B5, NB-14/15/18→B11, NB-16→B12, NB-22→B15, NB-23/24→B16, NB-25/26/27→B17** — each re-derived; all consistent. Notably NB-23 correctly observes that decimal re-spellings are JSON strings invisible to B13's canonicalization, and B16 is the only catcher (B12 does not pin extent decimals); NB-25–27 tokens are not pinned by B12/B8 except as noted in B17 (`:163`), whose delegations (schema→B8, roundingMode/numericRepresentation/decimalPlaces→B12) match the check definitions.
- **NB-09 → B7** — attribution correct for a canonical arbitrary provenance with unrecomputed digest; the fixture sketch does not explicitly pin canonicality of the "arbitrary provenance" (non-canonical text would trip B13 first, since B13 precedes B7). Fixture-precision note — INFO-1.

No attribution contradicts the final order. The review taskbook's spot-check list (NB-01, NB-13/17, NB-19/20/21) is fully confirmed.

## 6. Scope C — B14–B17 structural constraints

**Conclusion: PASS with one P3 specification gap (F-1, token types).**

Verified complete and unambiguous:

- **B14 exact member sets** (`:160` / V0.5 `:83`): the six-level enumeration (root `{schema, source, derivation, gateM}`; `$.source` `{mapId, extentRevisionId, extent, s}`; `$.source.extent` `{minX,minY,maxX,maxY}`; `$.source.s` `{value, source}`; `$.derivation` `{ruleId, t, maximumAbsoluteQuantizationError, roundingMode, decimalPlaces, numericRepresentation}`; `$.gateM` `{m, uNumerator, uDenominator, multiplier, comparison, result}`) matches the genuine `BuildProvenance` emission (`ProfileAdoptionValidator.cs:490-514`) level-for-level and member-for-member. Missing/duplicate/unknown all rejected, mirroring `RequireObject` (`:636-653`); the note that today these run only generation-side (`:516-622`) is accurate.
- **B15** (`:161`) is executable: `Guid.TryParseExact(text, "D")` + ordinal round-trip — the exact `RequireGuid` rule (`:678-687`); the deliberate omission of the cross-field revision-ID re-derivation is covered by §3.3.
- **B16** (`:162`) is executable and deterministic: `ExactDecimalText.Parse` + `Format(Parse(text)) == text`; I verified `Parse` itself is canonicality-strict (`ExactDecimalText.cs:125-133,136+`), so the rule is well-defined and the "text remains canonical JSON" reasoning in NB-23 (`:201`) holds. The delegation of `derivation.t`/`maximumAbsoluteQuantizationError`/`source.s.value` to B12 is correctly argued (B12c pins them under the same formatter).
- **B17** (`:163`) enumerates all eight fixed tokens with emission and constant citations that I verified line-exactly (`:499` s.source; `:501` ruleId; `:509-513` gateM; constants `:132-139`; enforcement call sites `:575-576,578-579,599-608`).
- **Ordering guarantee**: with the final order, no field-dependent logic executes before B14 establishes member presence/uniqueness; B11 (profile-only reads) sits after B14 without unsatisfiability.

**F-1 (P3) — JSON token types are not pinned at the read side.** The generation side pins member *types*: `RequireString` enforces `ValueKind == String` (`:646-653`) for every string member, and `RequireNonNegativeInteger` enforces `ValueKind == Number` plus canonical base-10 spelling (no sign, no leading zeros) and Int32 range for `decimalPlaces` (`:714-732`). The genuine document emits `decimalPlaces` as a bare JSON number (`:505`) and everything else as quoted strings (`:490-514`). The read-side standard does not mirror this:

- B12 (`:158`) says "`N` is the integer value of the provenance `derivation.decimalPlaces` member" and B17 (`:163`) says "a non-integer `decimalPlaces` member fails B12" — under either strict or loose reading, a **string-form** `"decimalPlaces":"28"` (which passes B13, since JCS leaves string contents untouched, and B14, since the member set is unchanged) satisfies the literal wording; spelling variants such as `"028"` are not excluded either.
- For the string-valued members, a string→number token substitution can pass B12's ordinal comparisons if the implementation extracts the member via raw text.
- The NB matrix (`:177-205`) contains no token-type fixture (NB-16 covers value-clause violations only).

Impact is bounded: genuine records always pass; a confused fabrication remains digest-bound to its own re-minted content; the §3.3 boundary statement already scopes the claim. But the R3-P2-01 closure standard's claim — "exact generated shape … no fewer and no more" (`:160`) — is not fully machine-enforced without ValueKind/spelling pins. Since the review-track constraint forbids NB authoring before this revision's order correction is merged, the cleanest disposition is to fold the one-sentence ValueKind pins (mirroring `RequireString`/`RequireNonNegativeInteger`) into B12/B15/B16/B17 — or a B14 subtype note — plus one NB fixture, in the same next bounded documentation touch. Graded P3 with a "resolve before NB test authoring" recommendation.

## 7. Scope D — canonicalize-then-hash end-to-end chain

**Conclusion: PASS.** Independently verified at source level:

1. **Problem premise (write side, current code)** — confirmed: the digest is minted over the pre-canonicalization hand-built text (`ProfileAdoptionValidator.cs:426-428`), while persistence stores the RFC 8785 canonicalized form (`Create` at `SqliteCoreDomainDatabase.SpatialReferences.cs:201` → `NormalizeAndValidate` → `CanonicalObject` `:218+` → `FieldManifestCanonicalizer.Canonicalize`; persisted value `validated.ProvenanceJson` at `:316`). The digest input is indeed not persisted under the current rule — the R2-P2-01 premise holds.
2. **Amended generation rule** (`:223-227` / V0.5 `:77`): `digest16 = SHA256(UTF8(Canonicalize(provenance)))[..16]` — canonicalization occurs **before** hashing; the cited one-line change site (`ProfileAdoptionValidator` `:427`) is exact; the rule uses two existing Domain functions; no schema/port/infrastructure change. After the amendment digest input ≡ persisted bytes by construction.
3. **Read-side byte transparency**: read path (`:283` `Validate` via `MapSpatialReference`) re-canonicalizes; for genuine rows the persisted text is already canonical, and canonicalization of a canonical form is that form (deterministic canonicalizer fixed point) — the delivered text is the persisted text. B13 (`:159`) guards exactly this assumption (`Canonicalize(P) == P` + strict ASCII) before B7; the ASCII claim is sound because every emitted part (template, GUID "D"/hex, `ExactDecimalText.Format` digits/sign/dot, fixed tokens) is ASCII by construction (`:477-514`).
4. **No hash-then-canonicalize inversion**: B7 is defined over as-received text after B13; §3.5.2 (`:231-239`) enumerates the fail-closed paths; §3.5.3 (`:241-246`) rejects the dual-carrier, re-templating, skip-canonicalization and alternate-canonicalizer alternatives with source-based reasons that I verified (e.g., `NormalizeAndValidate` unconditionally canonicalizes all four JSON fields, `:209-215`).
5. **Re-serialized equivalence cannot masquerade as byte identity**: B13 rejects non-canonical delivery outright, and IB-01/IB-02 (`:209-210` / V0.5 §6 `:262`) prove per-record that the as-received text is byte-identical to the raw SQLite column and the ID digest equals `SHA256(UTF8(raw))[..16]`.
6. **Genuine fixtures**: IB-01 mandates a record produced by the real adoption path through the real read chain, accepted by the full B1–B17 order; hand-built records are restricted to negative fixtures. NA positive controls (E6/E7/E5 semantics, `:126`) are appropriate for the deterministic Branch A factory.

The chain input → canonicalize → hash → persist → read → verify is closed and identity-consistent; no stage hashes a re-serialized representation.

## 8. Scope E — status of the five P2 closure standards

**Conclusion: all five remain OPEN; specification-level standards are satisfied in the reviewed text; none is closed by this PR.** Per-finding:

| Finding | Spec-level standard present? | Implementation required by taskbook? | Status |
|---|---|---|---|
| R1-P2-01 | YES — CLOSURE-01 §2 (A1–A10, self-integrity vs canonical-identity distinction, E1–E5 mapping, NA-01…08 + positive controls `:111-126`) | YES — V0.5 §5 G1 step 2 (`:171`); per-finding conditions CLOSURE-01 §7 (`:326-330`) | **OPEN** — requires implemented validator + tests + Windows Debug/Release CI at exact HEAD + independent per-finding confirmation |
| R1-P2-02 | YES — §3 dual-branch (B1–B17 + B10 + normative order + §3.3 boundary + NB-01…27 + IB-01/02) | YES — V0.5 §5 G1 steps 3–4 (`:173-174`); conditions `:332-336` | **OPEN** |
| R2-P2-01 | YES — §3.5 canonicalize-then-hash + B13 + IB-01/02 + fail-closed enumeration + rejected alternatives | YES — V0.5 §5 G1 steps 3–5 (`:172-173`, `:380`); condition `:338` | **OPEN** |
| R2-P2-02 | YES — B11/B12 + NB-14…18 + boundary extension (`:157-158`) | YES — V0.5 §5 G1 step 3–4; condition `:340` | **OPEN** |
| R3-P2-01 | YES — B14–B17 + NB-19…27 + retained one-hop/two-hop controls (`:160-163`, `:197-205`); subject to the F-1 token-type refinement above | YES — V0.5 §5 G1 steps 4–5 (`:173`, `:380`); condition `:342` | **OPEN** (spec-level pass recorded with F-1 refinement note) |

Consistently stated in CLOSURE-01 §0.2 (`:48` "all five remain OPEN"), §7 (`:322`), Taskbook V0.5 (`:355`, `:363`, `:385` "all five P2 findings remain OPEN … G1 = NO-GO") and plan.md §10.51–§10.54. **No document claims implementation, closure, or production authorization.** This review does not close any P2.

## 9. Scope F — Taskbook V0.5 executability

**Conclusion: executable by a developer without author oral explanation**, with the F-1 refinement recommended before NB authoring. The review taskbook's ten required capabilities map as follows:

1. Fixed baseline and accepted docs — V0.5 header (`:11-15`) + §9 step 1 (`:376`).
2. Branch A canonical default validator + explicit Project/Map binding — §2.1 items 1–10 (`:56-66`) + CLOSURE-01 §2.2 (`:89-109`) + step 2 (`:377`).
3. NA-01…08 + positive controls — CLOSURE-01 §2.3 (`:111-126`) + §6 row (`:259`).
4. canonicalize-then-hash generation rule + genuine adoption fixtures — §5 G1 step 3 (`:172`, `:378`), CLOSURE-01 §3.5; genuine-fixture constraint IB-01 (`:209`).
5. Branch A/B predicate + B1–B17 exact order — §2.1 (`:88`) + sub-gate item 0 (`:170`) + step 4 (`:379`).
6. NB-01…27 first-failing-check assertions — §5 G1 step 5 (`:380`) + CLOSURE-01 §3.4 matrix.
7. IB-01/02 genuine one-hop/two-hop SQLite persistence/read chain — step 5 (`:380`) + CLOSURE-01 §3.4 (`:209-210`).
8. Raw-column byte identity — IB-01 (`:209`) + IB-02 (`:210`), explicit.
9. Focused tests, Windows Debug/Release, exact-head CI — step 6 (`:381`) + sub-gate item 4 (`:174`).
10. Independent review closing the five P2s separately — step 7 (`:382`) + CLOSURE-01 §7 per-finding conditions; step 8 (`:383`) gates the adapter.

Inputs, outputs, assertions, boundary conditions and completion criteria are specified; the placement row (CLOSURE-01 §5.2 `:281`) and the delivery-report requirements (V0.5 §8) are adequate. Gaps: F-1 (token types) should be resolved before NB test authoring; NB-09's fixture should pin canonical provenance (INFO-1). Product-owner authorization for the sub-gate is correctly retained in plan.md §10.51.

## 10. Scope G — plan.md consistency

**Conclusion: PASS.**

- **R4-P3-02 final correction**: §10.51 (`:1257-1261`) records the initial correction; §10.52 (`:1268-1276`) records V5-P3-02 and the final order; the live documents carry the final order (§4 above). Consistent.
- **V5-P3-01/02/03**: §10.52 (`:1270-1274`) and §10.53 (`:1279-1289`) record all three with dispositions; the corrected paragraphs were verified in both files (CLOSURE-01 `:44`; V0.5 `:371`).
- **Exact-head CI records**: §10.53 records run `47467077426` @ `1d81d19`; §10.54 records run `47475168939` @ `a91757ea`. The fixed HEAD `30d58567`'s own CI (run `47476819134`, `success`) is verified by this review via `gh run view` but is not yet recorded in plan.md — the documented chicken-and-egg convention (§10.44 precedent: a commit cannot cite its own future CI) applies; ledger entry expected to follow. INFO-6.
- **Fresh-clone vs source-level distinction**: §10.53 explicitly states the V0.5 consistency review was *not* a fresh-clone review (DNS failure) and §10.54 requires "a genuine independent fresh-clone review" — this report is that review.
- **Five P2 OPEN / G1 NO-GO**: stated in §10.51–§10.54 identically to the normative documents; no entry implies production implementation is allowed. §10.51 explicitly requires product-owner authorization for the G1 predicate sub-gate.
- **R4-P3-04a**: plan.md §10.48.1 Create-call citation corrected to `:201` (verified in the diff; matches the source file). CLOSURE-01 §0.2 attributes it to §10.50/§10.48.1 — the correction itself is in §10.48.1 and the disposition in §10.50; wording acceptable.

## 11. Findings

No P0/P1/P2 findings.

| ID | Severity | Finding | Evidence |
|---|---|---|---|
| F-1 | **P3** | Branch B does not pin JSON token types for provenance members, mirroring the generation side's `RequireString` (`ValueKind == String`, `ProfileAdoptionValidator.cs:646-653`) and `RequireNonNegativeInteger` (`ValueKind == Number` + canonical base-10 spelling + Int32, `:714-732`). Genuine `decimalPlaces` is a bare JSON number (`:505`); a string-form `"decimalPlaces":"28"` (or `"028"`) passes the literal B12/B17 wording ("integer value of the member"; "a non-integer decimalPlaces member fails B12") under any reading, passes B13 (JCS leaves strings untouched) and B14 (member set unchanged); string→number confusion on string-valued members can pass B12/B15/B16/B17 under raw-text extraction. No NB fixture covers token types. The R3-P2-01 "exact generated shape" claim is therefore not fully machine-enforced. **Disposition: add the ValueKind/spelling pins to B12/B15/B16/B17 (or a B14 subtype note) plus one token-type NB fixture, before NB test authoring; can ride the same next bounded documentation touch.** Genuine-record admission and the digest binding are unaffected; this does not reopen R3-P2-01's spec-level disposition. | CLOSURE-01 `:158,160-163,177-205`; V0.5 `:82-86` |
| F-2 | **P3** | Stale normative pointers to Taskbook V0.4 in CLOSURE-01: §1 item 3 (`:63` "upgrades the implementation taskbook to V0.4"), §4 matrix rows (`:252-256` "Taskbook V0.4 §2.1 + §5 G1 + §6"), §5.4 (`:291` "The Taskbook V0.4 (§5 G) makes the following a mandatory first sub-gate"), §6 item 1 (`:304`) and item 3 (`:306`). Only the header input-evidence line (`:11`) mentions V0.5. V0.4 remains in-repo with status "AWAITING INDEPENDENT REVIEW" and carries the R4-P3-02-declared unsatisfiable order (`PRA-03-IMPLEMENTATION-TASKBOOK-v0.4.md:88`). An implementer following §4/§5.4 into V0.4 would land on the superseded order. Mitigations already present (V0.5 `:5` supersedes; V0.5 `:170` warns; plan §10.51), but the pointers should be swept/annotated in the next bounded touch, consistent with the superseded-file convention (untouched files cannot self-annotate, so the pointers should say "V0.4, superseded by V0.5"). | CLOSURE-01 `:11,63,252-256,291,304,306`; V0.4 `:88` |
| F-3 | **P3** | CLOSURE-01 §6 item 7 (`:310`) still labels PR #93 "OPEN/Draft", while §0.2 (`:40`) and plan.md §10.50 record it CLOSED unmerged as superseded. R4-P3-04b fixed only the +31→+49/−0 delta in that item. §6 item 2 carries the "re-checked at revision time" qualifier; item 7 does not. Add the qualifier or the closed status to prevent a contradictory reading of the integration-order section. | CLOSURE-01 `:40,305,310` |
| INFO-1 | INFO | NB-09's fixture sketch should pin the "arbitrary provenance" to a canonical form; otherwise a non-canonical arbitrary text trips B13 before B7 under the final order. | CLOSURE-01 `:187` |
| INFO-2 | INFO | NB-19's rationale ("stays otherwise byte-canonical, so … B14, not B13") is redundant under the final order — B14 precedes B13 regardless of canonicality; reword opportunistically. | CLOSURE-01 `:197` |
| INFO-3 | INFO | CLOSURE-01 §3.5.2's fail-closed enumeration (`:239`) lists B12 after B17 as a by-category list, out of normative position; §3.2 is explicit and normative, so this is a readability note only. | CLOSURE-01 `:239` |
| INFO-4 | INFO | Historical revision records retain R3-era order phrasing as dated audit trail: CLOSURE-01 §0.1 (`:33` "B14–B17 evaluate between B9 and B13"), the R1-disposition R3 section (`PRA-03-G0-INDEPENDENT-SOURCE-REVIEW-R1-DISPOSITION.md:42`), plan.md §10.48.2. Supersession is recorded in §0.2/§10.52–54; acceptable as history, do not edit reviewer-era records. | as cited |
| INFO-5 | INFO | V0.5 `:371` says "V0.4 placed B11/B12 before B8 even though those checks read parsed provenance" — B11 reads only the profile record, not parsed provenance; the rationale is precise for B12 only. Harmless in a historical disposition sentence. | V0.5 `:371` |
| INFO-6 | INFO | plan.md does not yet record the exact-head CI for the reviewed final HEAD `30d58567` (run `47476819134`, verified `success` by this review); consistent with the documented convention that a commit cannot cite its own future CI. | plan.md `:1291-1300`; `gh run view 47476819134` |

## 12. Not executed / not verifiable by this review

- No build, test execution, fixture authoring or predicate implementation was performed — the reviewed PR is documentation-only, and the A/B checks, NA/NB/IB fixtures and the amended generation rule do not exist as code at the reviewed HEAD. All check-attribution conclusions in §5 are logical derivations from the specified check definitions and order, explicitly **not** executed tests.
- The RFC 8785 canonicalizer's fixed-point/idempotence property is accepted from the specification design and is mandated to be proven per-record by IB-01/IB-02 at implementation time; it was not experimentally re-executed here.
- GitHub CI run `47476819134` was re-queried (conclusion `success`, exact head SHA) but its job logs were not re-parsed line-by-line.
- PR #95 (R4 reviewer report) is not part of the reviewed object; its integration remains separately tracked per plan §10.50.

## 13. Final verdict and blocking conditions

**Verdict: APPROVED_WITH_FOLLOW_UP.**

The R4-P3-02 evaluation-order correction and the V5-P3-01/02/03 follow-ups are correctly and consistently integrated across CLOSURE-01, Taskbook V0.5 and plan.md; the final order and all NB-01…27 first-failing-check attributions are mutually consistent and dependency-sound; the canonicalize-then-hash chain is closed at specification level with verified source citations; the taskbook is executable; and the gate discipline is intact everywhere.

Follow-ups (non-blocking for this PR's integration decision, blocking where stated):

1. **F-1 (P3) — resolve before any NB test authoring**: add the read-side token-type/spelling pins and one token-type NB fixture (same bounded documentation touch as any other correction, or at the latest in the G1 predicate sub-gate implementation slice's spec).
2. **F-2 / F-3 (P3)** — sweep the stale V0.4 pointers and the PR #93 status label in CLOSURE-01 in the next bounded documentation touch.
3. INFO-1…INFO-6 — opportunistic, no semantic change required.

Unchanged gates (re-confirmed by this review): **G0 = APPROVED_WITH_FOLLOW_UP; R1-P2-01, R1-P2-02, R2-P2-01, R2-P2-02, R3-P2-01 all OPEN; G1 Identity Mapping = NO-GO.** G1 is unblocked only when the implemented G1 predicate sub-gate (Branch A validator + NA-01…08, canonicalize-then-hash generation amendment + genuine fixtures, dual-branch predicate B1–B17 in the exact normative order + NB-01…27 first-failing-check assertions + IB-01/02 raw-column byte identity) passes Windows Debug/Release exact-head CI and a fresh independent review confirms the five findings closed **separately** per CLOSURE-01 §7. This report closes none of them and authorizes no production implementation, merge, or readiness conversion of PR #96.
