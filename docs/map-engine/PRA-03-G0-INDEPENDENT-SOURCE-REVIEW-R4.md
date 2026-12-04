# PRA-03 G0 P2 Closure — Independent Source Review R4

**Review result: APPROVED_WITH_FOLLOW_UP**
**Review date:** 2026-12-05
**Reviewed object:** PR #94 — `docs/pra-03-g0-p2-closure` @ `9034031ed3b18da1d3008b00e7ac3be0e4ae980e` (P2-CLOSURE-01 fix standard, R2/R3-revised; P2-CLOSURE-02 task)
**Base:** `master` @ `4c3b10ff21f2327730bfbd60d75e96998694ecbc`
**Scope:** R1-P2-01, R1-P2-02, R2-P2-01, R2-P2-02, R3-P2-01 disposition verification at the specification level; this review does **not** close any finding (closure requires implementation + independent re-verification at the G1 predicate sub-gate) and authorizes no production implementation.

---

## 1. Review metadata

| Item | Value |
|---|---|
| Review ID | PRA-03-G0-R4 |
| PR under review | [#94](https://github.com/luqizheng/worldview/pull/94) — OPEN, Draft at review start |
| Reviewed HEAD | `9034031ed3b18da1d3008b00e7ac3be0e4ae980e` (commit "docs: PRA-03 G0 P2 closure R3 technical audit revision (P2-CLOSURE-02)") |
| Base | `master` @ `4c3b10ff21f2327730bfbd60d75e96998694ecbc` |
| PR diff | 5 files, +1060/−0, docs-only (verified: `git diff 4c3b10ff..HEAD --stat`) |
| Verdict | **APPROVED_WITH_FOLLOW_UP** — 0 new P0/P1/P2; 4 new P3; 3 INFO |
| Gate effect | G0 remains `APPROVED_WITH_FOLLOW_UP`; **G1 remains NO-GO** (all P2 findings stay OPEN pending implementation and independent re-verification) |

## 2. Independence statement

This review was performed in a dedicated fresh clone with no reliance on the author's working tree, build outputs, or prior audit conclusions:

1. Fresh clone of `https://github.com/luqizheng/worldview` into `C:\projects\worldview-r4-independent` (HTTPS, 2026-12-05); PR #94 head fetched via `git fetch origin pull/94/head:pr94-head`; `git rev-parse HEAD` = `9034031ed3b18da1d3008b00e7ac3be0e4ae980e` — **exact match** with the mandated review SHA.
2. All five normative documents (`plan.md` §10.48–§10.48.2, `PRA-03-G0-P2-CLOSURE-01.md`, `PRA-03-G0-SOURCE-AUDIT-2026-12-04.md`, `PRA-03-IMPLEMENTATION-TASKBOOK-v0.4.md`, `PRA-03-G0-INDEPENDENT-SOURCE-REVIEW-R1-DISPOSITION.md`) were read in full from this checkout.
3. Every load-bearing source fact was re-derived directly from the tree at the reviewed HEAD (source identical to `master` @ `4c3b10ff` since the PR is docs-only — verified by diff). No claim was accepted from R1/R2/R3 text alone; line-level citations were re-checked against the actual files, with the two residual-citation exceptions recorded as findings (§14, R4-P3-01/R4-P3-03).
4. The reviewer-authored R1 report was verified byte-identical to master, not used as evidence beyond its role as the finding source, and was not modified.
5. The R2/R3 technical-audit notes (PR #94 issue comments `7413407930` @ `2026-12-04T13:48:45Z`, `7418284474` @ `2026-12-04T17:00:21Z`) were fetched live from the GitHub API: author `luqizheng`, `created_at == updated_at` (unedited), timestamps exactly matching those cited in the revision records.
6. Limitations: this is a static specification/source review. No experiment execution was required — the R1 experiment results (E1–E8) were *re-derived logically* from the current source of `ValidateDefaultLocalCartesian` (§6.1 of R1; re-confirmed below at §6), not re-executed. No build/test cycle was run (docs-only PR; CI evidence at the exact HEAD exists, §13).

## 3. Reviewed scope

- `plan.md` (§10.48, §10.48.1, §10.48.2; §2.3 stage constraints)
- `docs/map-engine/PRA-03-G0-P2-CLOSURE-01.md` (normative fix standard, R2 §0 + R3 §0.1 revision records)
- `docs/map-engine/PRA-03-G0-SOURCE-AUDIT-2026-12-04.md` (audit-author amendment blocks)
- `docs/map-engine/PRA-03-IMPLEMENTATION-TASKBOOK-v0.4.md` (dual-branch predicate §2.1, G1 sub-gate §5, test matrix §6)
- `docs/map-engine/PRA-03-G0-INDEPENDENT-SOURCE-REVIEW-R1-DISPOSITION.md`
- `docs/map-engine/PRA-03-G0-INDEPENDENT-SOURCE-REVIEW-R1.md` (integrity check only)
- Source files: `WorldView/src/WorldView.Domain/Maps/SpatialReferenceDefinition.cs`, `Maps/ProfileAdoptionValidator.cs`, `Maps/SpatialReferenceServices.cs`, `Maps/ExactDecimalText.cs`, `Objects/CanonicalJson.cs`, `Fields/FieldManifestCanonicalizer.cs`, `WorldView/src/WorldView.Infrastructure/Persistence/CoreDomain/SqliteCoreDomainDatabase.cs`, `SqliteCoreDomainDatabase.SpatialReferences.cs`, `WorldView/src/WorldView.Application/UseCases/ReadMapSceneProjectionSourceUseCase.cs`

## 4. Verification method and executed commands

Static source-and-specification review; all commands run in the independent clone. Key verifications:

```text
gh pr view 94|93|91 --repo luqizheng/worldview --json ...        # state/head/base/timestamps/CI rollup
gh run view 47394474578 --repo luqizheng/worldview --json ...    # CI head SHA vs reviewed HEAD
git clone https://github.com/luqizheng/worldview C:\projects\worldview-r4-independent
git fetch origin pull/94/head:pr94-head && git checkout pr94-head && git rev-parse HEAD
git diff 4c3b10ff..HEAD --stat / --name-status                   # docs-only, +1060/−0
git diff 4c3b10ff..HEAD -- <R1 report> ; -- <taskbook v0.3>      # both empty (untouched)
git fetch origin audit/pra-03-g0-source-audit                    # tip bdc89f85 (matches records)
git diff eeba5d85..HEAD --numstat -- docs/map-engine/PRA-03-G0-SOURCE-AUDIT-2026-12-04.md   # +37/−0
git diff eeba5d85..HEAD -- <audit report> | grep -c "^-[^-]"     # 0 deletions
gh api repos/luqizheng/worldview/issues/94/comments              # R2/R3 notes unedited
git fetch origin pra-03-g0-p2-closure-01                         # 1398c459; #93 content characterization
sed -n / grep -n over the nine source files listed in §3         # line-level citation audit
```

## 5. R1-P2-01 re-verification — canonical built-in default (PASS)

**Original gap re-confirmed at source.** `SpatialReferenceRules.ValidateDefaultLocalCartesian` (`SpatialReferenceDefinition.cs:108-127`) calls `Validate` (:163-171 — self-fingerprint only), then checks: map-bound ID, Kind, `world-unit`, XY, Dimension 2, Wrap None, null vertical reference, null profile, `ValidDomainJson == "{}"`, `DefinitionParametersJson == '{"origin":"map-local"}'`. **It does not check `DefinitionVersion`, `MeasurementCapabilitiesJson`, `ProvenanceJson`** — exactly the E1–E4 counterexample classes; the helper takes no `projectId` (R1-P3-01). `CreateDefaultLocalCartesian` (:82-100) mints the canonical record with `DefinitionVersion = 1`, `"{}"` capabilities, `'{"kind":"builtin","name":"WorldView default"}'` provenance.

**The A1–A10 fix standard is correct and complete:**

1. **Distinguishing power (§4.2 item 2):** A5 (`DefinitionVersion == 1`), A7 (canonical capabilities), A8 (canonical provenance), A9 (fingerprint equality with a fresh `CreateDefaultLocalCartesian(projectId, mapId, ·)` output) reject every E1–E5 class. A9 alone is nearly decisive: the fingerprint payload (`ComputeFingerprint`, :242-274) covers project/id/version/kind/unit/axis/dimension/valid-domain/wrap/vertical-ref/profile/parameters/capabilities/**provenance** — every field A1–A8 constrains — and excludes `CreatedAtUtcMs` (verified: no timestamp member in the payload), so E6/E7 timestamp-independence holds and A9 cannot be forged by a record differing in any canonical field.
2. **Field coverage (§4.2 item 3):** A1–A9 enumerate the complete canonical field set; A10 pins the binding relation. No canonical field of the record is left unconstrained.
3. **No bypass (§4.2 item 4):** JSON comparisons are canonicalized (semantic) via `NormalizeAndValidate` → `CanonicalObject` (:209-215, :214, :218-227 — `FieldManifestCanonicalizer.Canonicalize`); whitespace-variant E5 is accepted **by design** and correctly documented as such (§2.2 note) — the fingerprint payload parses the four JSON fields, so formatting cannot alter it. Non-semantic tamper is caught by A5/A7/A8 individually and by A9 regardless.
4. **No over-rejection (§4.2 item 6):** a genuine factory default satisfies all ten checks (field-by-field verified against :82-100); E5-class variants pass canonicalized comparisons; timestamp variance is fingerprint-neutral.
5. **Test requirements (§4.2 item 5):** NA-01…NA-08 map 1:1 onto E1–E4/N8 replays plus A1/A4/A3 violations, each asserting the tripped check; positive controls E6/E7/E5-class acceptance are mandated (§2.3). Today's zero helper coverage is correctly cited as the reason negative tests are mandatory.
6. **Placement:** the strengthened checks A2–A9 live in the Domain helper with project/binding context from callers (A1/A10) — consistent with the write boundary (`SqliteCoreDomainDatabase.cs:231-233`, verified: helper call + ProjectId/binding cross-check) and the consumer sites listed.

## 6. R1-P2-02 re-verification — dual-branch predicate (PASS)

**Original gap re-confirmed.** `ReadMapSceneProjectionSourceUseCase.cs:94-96` (per-manifest gate) and :132-133 (`geometryCount > 0` gate) throw `GeometryPublicationPrecisionGate.MissingProfileMessage` when `PrecisionProfile` is null — geometry content forces a profile. Profiles are installed only by `AdoptMapSpatialReference` (transaction `SqliteCoreDomainDatabase.SpatialReferences.cs:108-222`: insert + binding switch at :202/:205, same transaction), which mints `adopted-profile-{mapId:N}-v{V}-{D}` with `DefinitionVersion = current + 1` (:425, transaction re-check :187-188). A literal fingerprint-equality predicate therefore fails closed for every geometry-bearing map — R1's finding stands, and the two-branch fix standard is the correct shape.

**Branch division correctness (§4.3 items 1–2):** Branch A (version 1, no profile) and Branch B (version ≥ 2, profile present) are disjoint by construction; the mutual-exclusion positive control is mandated in both documents. Legitimate adoption results are admitted via Branch B; everything else — including custom definitions sharing the four familiar semantic values — fails closed via B10 (Taskbook §2.1 binding preamble states this explicitly).

**No bad profile passes (§4.3 item 3):** the profile is constrained by B2, B11 (identity pair), B12 (generation-rule consistency), and the frame/capability invariants B4/B5. `NormalizeAndValidate` verified to enforce only identifier shape + `Version >= 1` (:193-194), confirming the spec's rationale that B11 must be explicit.

**Profile ID/version/DefinitionVersion association (§4.3 item 4):** B11 = `ProfileId == $"profile-{mapId:N}-v{DefinitionVersion}"` (ordinal) AND `Profile.Version == DefinitionVersion`. Source-verified: `version = DefinitionVersion + 1` (:425), `profileId = $"profile-{facts.MapId:N}-v{version}"` (:429), `ProfileId = profileId`/`Version = version` (:450-451), `DefinitionVersion = version` (:447) — the pair holds for every genuine record and the checks are exact.

**Generated fields vs provenance (§4.3 item 5):** B12 verified against source: `NumericRepresentation = $"decimal-fixed/{prepared.PStar}"` (:454) vs provenance `derivation.decimalPlaces` = `prepared.PStar` (invariant, :505) and `derivation.numericRepresentation` (:506); `RoundingMode = MidpointRounding.ToEven` (:456) vs `"ToEven"` (:504); T/Q/S via `ExactDecimalText.Format` (:455/:457/:458 = Q/T/S) vs `derivation.t`/`maximumAbsoluteQuantizationError`/`source.s.value` (:502/:503/:499) — all minted from the same `Prepared` values, so the comparisons are exact and complete.

**Canonicalization/missing-field/format bypasses (§4.3 item 6):** addressed by B13 (persisted-canonicality + ASCII, before hashing), B14 (member sets), B16 (decimal text), and B8 (parse + schema); see §8 below.

**All three populations covered (§4.3 item 7):** no-geometry → Branch A; adopted profile → Branch B; plain/custom/foreign definitions → B10 fail-closed with `NotConfigured` untouched (verified wording in CLOSURE-01 §3.2 B10 and Taskbook §2.1).

**Inductive invariants verified:** capabilities start at `"{}"` on the canonical default (factory, :93) and `FindCoordinateFrameMismatch` (:179-195) compares Kind/unit/axis/dimension/wrap/vertical-ref/valid-domain/parameters/**capabilities** — so B4's induction and B5's frame equality are sound. "Registration cannot shadow" re-verified: `InsertSpatialReferenceDefinition` rejects profile-bearing candidates (:25-29) and enforces identity uniqueness (:37-39); `BindMapSpatialReference` is NULL-binding-only and rejects profile-bearing targets (:76-78).

## 7. R2-P2-01 re-verification — canonicalize-then-hash (PASS)

**The decisive write-side fact independently re-proven at source:**

1. `BuildCandidate` mints `digest = CanonicalJson.Sha256Hex(provenance)[..16]` over the **hand-built `BuildProvenance` text** (`ProfileAdoptionValidator.cs:426-428`; `Sha256Hex` = SHA-256 over UTF-8, lowercase hex — `CanonicalJson.cs:54-61`).
2. The adoption transaction persists only after `SpatialReferenceRules.Create(candidate.CreateDefinition(...))` (`SqliteCoreDomainDatabase.SpatialReferences.cs:201`); `Create` → `NormalizeAndValidate` (:78) replaces `ProvenanceJson` via `CanonicalObject` (:214, :218-227) with the **RFC 8785 canonical form** (`FieldManifestCanonicalizer.cs:24-44`, JCS key ordering); the entity mapper persists `validated.ProvenanceJson` (:316).
3. The hand-built text emits root keys in the order `schema, source, derivation, gateM` (:491-513); RFC 8785 orders keys ordinally, so canonicalization **reorders** the document: **the digest input bytes are not persisted anywhere.** The audit trail verified this end-to-end; the R2 finding is real and the earlier "digest over persisted text" claim correctly superseded.

**The fix standard is correct and verifiable:**

4. **Rule direction (§4.4 item 6):** §3.5.1 redefines generation to `digest16 = SHA256(UTF8(FieldManifestCanonicalizer.Canonicalize(provenance)))[..16]` — hash exactly the text that will be persisted; one-line change at :427 using two existing Domain functions (both canonicalizer and hasher are in `WorldView.Domain` — dependency-safe).
5. **B7 hashes the as-received representation (§4.4 item 7):** B7 hashes `P` exactly as delivered by the authoritative read chain, only **after** B13; re-canonicalization before hashing is explicitly forbidden (§3.2 B7).
6. **Read-path identity re-proven:** the read path (`FindSpatialReferenceDefinition` :13-20 → `MapSpatialReference` :241-285 → `SpatialReferenceRules.Validate` at **:283** → `NormalizeAndValidate`) re-canonicalizes; for genuine rows the persisted text is already RFC 8785 canonical and the deterministic canonicalizer is idempotent on canonical input (fixed point), so read delivery is byte-identical to stored bytes — and the spec correctly refuses to rest on that argument alone, mandating IB-01/IB-02 to prove it **per record** against the raw SQLite column.
7. **Same canonicalizer both ends (§4.4 item 8):** generation hash, persisted-canonicality check (B13), and the persistence-time canonicalization all pin `FieldManifestCanonicalizer` — §3.5.3 alternative 4 explicitly rejects mixing canonicalizers. Determinism/idempotence verified from the JCS implementation.
8. **Bypass enumeration (§4.4 item 9):** invalid UTF-8 → `Canonicalize` throws (`CoreDomainDataException`, fail closed); non-ASCII → B13(b); duplicate/unknown/missing members → B14; non-canonical representation → B13(a). Whitespace/key-order storage tampering → B13(a) before any digest computation (NB-02).
9. **Consistency of digest and persisted content (decisive requirement):** after the amendment, digest input ≡ persisted bytes by construction (both are `Canonicalize(BuildProvenance(...))`), and read delivery ≡ persisted bytes by the fixed-point identity proven per-record by IB-01/IB-02. The "development-time string happened to match" assumption is not relied upon anywhere.
10. **Transition rule:** pre-amendment records fail B7 by design; no dual-rule compatibility (unreleased project, `plan.md` §2.3) — binding and correctly scoped. The single minting site (:427) means no second adoption authority is created; the transaction's candidate-vs-plan comparison (:174) re-derives both sides consistently.

## 8. R2-P2-02 re-verification — profile identity (PASS)

B11/B12 verified field-by-field against source (§6 above): `PrecisionProfile.ProfileId`, `PrecisionProfile.Version`, `DefinitionVersion`, `NumericRepresentation`, `decimalPlaces`, `roundingMode`, and ExactDecimalText T/Q/S are all bound to their provenance counterparts under exact ordinal comparisons; the spec's citation set (:425-429, :448-458, :477-514, :193-194) is accurate. The boundary extension in §3.3 (structural authenticity, not derivation legitimacy) is retained. NB-14…NB-18 cover the corresponding rejection classes with per-check attribution (§11 below).

## 9. R3-P2-01 re-verification — complete provenance structure (PASS)

**B14 (exact object structures, §4.6):** the member sets specified at every level — root `{schema, source, derivation, gateM}`; `$.source` `{mapId, extentRevisionId, extent, s}`; `$.source.extent` `{minX, minY, maxX, maxY}`; `$.source.s` `{value, source}`; `$.derivation` `{ruleId, t, maximumAbsoluteQuantizationError, roundingMode, decimalPlaces, numericRepresentation}`; `$.gateM` `{m, uNumerator, uDenominator, multiplier, comparison, result}` — match the actual `BuildProvenance` emission (:477-514) **exactly**. Missing/duplicate/unknown rejection mirrors the generation-side `RequireObject` (declared :624: duplicate :636-640, missing :643-647, unknown :649-653), which today runs only inside `ValidateProvenanceDocument` (:516-622) on the adoption path — the read-side gap R3 identified is real, and B8's parse + `schema` pin demonstrably does not cover it (extra members are valid canonical JSON). Loose JSON Schema alone is not relied upon: B14 requires exact member-set semantics with duplicate detection.

**B15 (GUID, §4.6):** `source.extentRevisionId` minted as `ActiveRevisionId.ToString("D").ToLowerInvariant()` (:482); B15's rule — `Guid.TryParseExact(text, "D")` plus ordinal `ToString("D")` round-trip — is the exact `RequireGuid` rule (:678-687); uppercase/B-form/non-GUID spellings all fail. The cross-field comparison against the transaction-reread revision is deliberately not re-derived at read time, and §3.3 states this boundary explicitly (§4.6 boundary requirement satisfied).

**B16 (exact decimal, §4.6):** extent members minted via `ExactDecimalText.Format` (:483-486), `gateM.m` likewise (:480/:508); `ExactDecimalText.Format` (:28-47) emits canonical invariant fixed-point ASCII text (digits/sign/dot, no exponent, no `+`, no redundant trailing zeros, `"0"` for zero), so `Format(Parse(text)) == text` holds for every genuine record and rejects `"1.50"`, `"+1.5"`, `"1e2"`, leading zeros (either at Parse or at round-trip). No binary64 conversion exists in the chain. `derivation.t`/`maximumAbsoluteQuantizationError`/`source.s.value` need no separate check because B12(c) pins them to the profile's T/Q/S under the same formatter — verified correct; and NB-23's reasoning that decimal re-spelling inside JSON strings is invisible to B13's canonicalization is technically sound, so B16 is the right (and necessary) check.

**B17 (fixed tokens, §4.6):** all fixed tokens verified verbatim in `BuildProvenance` and their constants at :132-139: `source.s.source == "user_input"` (:499, constant :133), `derivation.ruleId == "local-cartesian-l0/v1"` (:501, constant :132), `gateM.uNumerator == "1"` (:509), `uDenominator == "9007199254740992"` (:510), `multiplier == "10"` (:511), `comparison == "greater_than_or_equal"` (:512), `result == "accepted"` (:513); generation-side `RequireToken` enforcement at :575-576/:578-579/:599-608 confirmed. The division of labor is consistent: `schema` pinned by B8; `roundingMode`/`numericRepresentation`/`decimalPlaces` by B12 — no token is left unpinned (NB-27 mandates one sub-fixture per altered gateM token; NB-25/NB-26 cover the other two).

**Boundary statement (§4.6, decisive):** §3.3 explicitly separates *generated-shape consistency / structural self-authentication* (what B1–B17 prove) from *business-provenance legitimacy* (established once at adoption time by the Domain transaction and preserved by definition immutability), states that B15/B16 pin *form* only, and states verbatim that a fully self-consistent fabrication reproducing every generated-shape invariant remains outside read-side detection. The limitation is stated accurately and is mandated verbatim into G1 documentation (§3.3, Taskbook §2.1 evaluation-order paragraph, Taskbook §7 risk). **This is the correct epistemic framing — the document does not over-claim.**

**Normative evaluation order:** CLOSURE-01 §3.2 (B1→B2→B3→B11→B12→B4→B5→B6→B8→B9→B14→B15→B16→B17→B13→B7→B10) and Taskbook V0.4 §2.1 (items 1→2→3→11→12→4→5→6→8→9→13→14→15→16→10→7) are **consistent** under the documented item mapping (Taskbook item 10 = B13, items 11–16 = B11/B12/B14–B17). B13 before B7 and B14–B17 between B9 and B13, as R3 required.

## 10. Test coverage verification (NB-01…NB-27, NA, IB)

| Requirement (task §4.7) | Verification result |
|---|---|
| 1. Test ↔ rule mapping | Complete. NA-01…08 → A5/A7/A8/A9/A2/A1/A4/A3; NB-01…13 → B6/B7/B13/B9/B3/B8/B4/B2/B5; NB-14…18 → B11/B12/B13-B8; NB-19…27 → B14/B15/B16/B17 (per-level and per-token sub-fixtures mandated). |
| 2. Inputs trigger the failure condition | Yes — each fixture class was checked against the check definitions and the current source gaps; e.g., NB-19's "byte-canonical except one extra member" correctly fails B14 while passing B13 (extra members survive JCS canonicalization); NB-23's re-spelled decimal survives B13 and fails B16 only. |
| 3. No wrong positive assertions | None found; all positive controls are genuine-path records (factory default; real adoption output; two-hop chain). |
| 4. Legal one-hop positive control | Mandated and genuine-path only: IB-01 requires a record produced by the real `AdoptMapSpatialReference` on a real SQLite fixture, read through the actual authoritative chain, accepted by the full B1–B17 order. Hand-built records admissible **only as negatives**. |
| 5. Legal two-hop positive control | Mandated: genuine v3 chain with frame/capabilities invariant held, accepted under the extended order (CLOSURE-01 §3.4, Taskbook §6). |
| 6. Canonicalization pos/neg tests | Yes — negative NB-02 (storage-form tamper → B13 before digest), positive IB-02 (`Canonicalize(raw) == raw` + digest-over-raw-bytes on the same fixture); E5-class whitespace acceptance on Branch A. |
| 7. Parser-only vs full authority read path | Addressed: IB-01/IB-02 mandate the real SQLite persistence + real authoritative read chain with raw-column byte-identity proof — the exact "tests only the parser" pitfall is structurally excluded. |
| 8. Future-omission prevention | Normative evaluation order + per-fixture tripped-check assertion + fail-closed enumeration (§3.5.2) + regression row (E1–E4 must be automated rejections; N1–N8 stay rejected) + mutual exclusion + `NotConfigured` immutability. Residual ambiguity for NB-13/NB-17 attribution is finding R4-P3-02 below. |

## 11. Cross-file consistency check

- **B1–B17 execution order:** consistent across CLOSURE-01 §3.2 and Taskbook V0.4 §2.1 (mapping verified item-by-item; B10 fail-closed catch-all in both).
- **B14–B17 into the taskbook:** yes — Taskbook §2.1 items 13–16, G1 sub-gate item 3, §6 test-matrix row, §7 risk; disposition record R3 section; plan.md §10.48.2.
- **Test numbering:** NA-01…08 / NB-01…27 / IB-01/IB-02 consistent across CLOSURE-01 §2.3/§3.4/§5.2, Taskbook §2.1/§6, disposition record, plan.md.
- **R1 original findings preserved:** R1 report byte-identical to master (0-line diff); the disposition record quotes the findings with original meaning and marks superseded fragments explicitly.
- **R2/R3 revisions recorded:** §0/§0.1 revision records (CLOSURE-01), amendment record + §3.4/§6 blocks (audit report), R2/R3 disposition sections (Taskbook, disposition record), §10.48.1/§10.48.2 (plan.md) — all present and mutually consistent.
- **Gate statements:** identical in all five documents — G0 = APPROVED_WITH_FOLLOW_UP; R1-P2-01/R1-P2-02 OPEN; R2-P2-01/R2-P2-02/R3-P2-01 SPECIFIED at spec level, OPEN pending implementation; **G1 = NO-GO**. No document claims G1 approved, implementable-now, or any finding closed; all dispositions say "requires implementation + independent confirmation". plan.md records no §10.49 (that record exists only on the competing #93 branch).
- Residual inconsistencies found are recorded as findings R4-P3-01…04 (§14) — none changes any semantic claim.

## 12. GitHub PR / CI status (verified live 2026-12-05)

| Check | Result |
|---|---|
| PR #94 state | **OPEN, Draft**; base `master` @ `4c3b10ff`; head `9034031ed3b18…` = reviewed HEAD; `MERGEABLE`/`CLEAN`; title carries `READY_FOR_INDEPENDENT_REVIEW`; body states the unchanged gate and no-closure disclaimer |
| CI at reviewed HEAD | run `47394474578` (`pull_request`), `headSha` = `9034031e…`, completed `success` — windows-latest Debug + Release both SUCCESS (Windows-only CI is the mandatory pre-V1.0 gate per Taskbook §3.12; macOS out of scope pre-V1.0) |
| PR #93 | **OPEN, Draft**, head `1398c459` (unchanged); verified content: no CLOSURE-01 file, own 294-line V0.4 variant, own plan.md §10.49 record, audit addendum +49/−0 vs `eeba5d85`, and its Branch B wording shares the R2-P2-01 digest-input gap (digest "over the exact stored ProvenanceJson bytes" — an input not persisted under the current rule) — the CLOSURE-01 §6.7 characterization is otherwise accurate |
| PR #91 | **CLOSED, unmerged** (`mergedAt: null`, closedAt `2026-12-04T13:05:50Z`) — matches all corrected lifecycle statements |
| #93/#94 conflict risk | Both PRs add same-named files with different content → #93 cannot be integrated after #94 without conflict; the §6.2a integration order (exactly one closure version integrates; #93 closed as superseded **after** #94 passes review and integrates; #93 must not be merged) controls this risk. This review approves only #94 and does not approve #93. |

## 13. Findings list

Severity scale per the review contract. No P0/P1/P2 found.

| ID | Severity | Location | Finding | Evidence / reproduction | Impact | Fix recommendation | Blocks #94 merge? | G0/G1 effect |
|---|---|---|---|---|---|---|---|---|
| R4-P3-01 | P3 | `PRA-03-G0-P2-CLOSURE-01.md` §3.5.2 step 2 (line 221) | Stale citation `SpatialReferenceRules.Validate` **`:284`** retained, contradicting the document's own §0.1 correction record (":284 → :283") and §6 item 6's re-verified citation list (which includes `:283`). The actual call is `SqliteCoreDomainDatabase.SpatialReferences.cs:283`. | `grep -n ":284" docs/map-engine/PRA-03-G0-P2-CLOSURE-01.md` → line 221; actual: `grep -n "return SpatialReferenceRules.Validate(definition)" …/SqliteCoreDomainDatabase.SpatialReferences.cs` → :283 | Cosmetic citation drift inside the normative read-path description; same call site, no semantic ambiguity. | One-token edit: `:284` → `:283` in §3.5.2 step 2 (can ride along with any future docs commit or the G1 sub-gate docs). | No | None |
| R4-P3-02 | P3 | `PRA-03-G0-P2-CLOSURE-01.md` §3.2 evaluation order (line 152) + §3.4 NB-13/NB-17 rows; Taskbook V0.4 §2.1 order | The normative order places B11 and B12 — both of which require the **parsed** provenance document — **before** B8 (parse + schema). Consequently, for NB-13 (unparseable provenance) and NB-17 (null/empty provenance), the "first check tripped" under the written order is B12, while the NB matrix attributes NB-13 → B8 and NB-17 → "B13/B8". The binding rule "each negative fixture asserts the first check it trips" is unsatisfiable as written for these two fixtures. | Read §3.2 order: `… B3 → B11 → B12 → B4 → B5 → B6 → B8 …`; NB-13 row says B8; NB-17 row says B13/B8. B12's comparisons require `derivation.decimalPlaces`/`t`/`roundingMode` and `source.s.value` members that cannot exist without a successful parse. | No admission-correctness impact (both fixtures reject fail-closed under any evaluation order); ambiguity affects only negative-test attribution when NB-13/NB-17 are implemented at the G1 predicate sub-gate. | Either (a) move the parse + schema-token check (B8) ahead of B11/B12 in both normative orders and re-key the affected NB attributions, or (b) state explicitly that a provenance that cannot be parsed fails at the earliest provenance-dependent check (B12) and update the NB-13/NB-17 rows accordingly. **Must be resolved before the NB-13/NB-17 tests are written at the G1 sub-gate** (one-line normative amendment; can be folded into the sub-gate's implementation slice with independent review). | No | None at G0; prevents a G1 test-authoring discrepancy |
| R4-P3-04a | P3 | `plan.md` §10.48.1 item 1 (line 1200) | Stale citation `SqliteCoreDomainDatabase.SpatialReferences.cs:197,316` retained in the R2 revision record, while plan.md §10.48.2 item 2 itself records ":197 → :201" as corrected and every other document uses `:201` (actual Create call: `…/SqliteCoreDomainDatabase.SpatialReferences.cs:201`). | `grep -n ":197" plan.md` → line 1200; `grep -n "SpatialReferenceRules.Create(candidate.CreateDefinition" …` → :201 | plan.md is the execution ledger; a reader following §10.48.1 alone gets a wrong line reference. Self-documented correction in §10.48.2 mitigates. | Correct `:197` → `:201` in §10.48.1 (or annotate inline as corrected by §10.48.2), at the next plan.md touch. | No | None |
| R4-P3-04b | P3 | `PRA-03-G0-P2-CLOSURE-01.md` §6 item 7 (line 297) | Numeric inaccuracy: #93's audit-report addendum is stated as "**+31 lines** vs the R1-reviewed `eeba5d85` original"; the actual diff is **+49/−0** (236 → 285 lines; verified `git diff eeba5d85..1398c459 --numstat`). The competing-draft characterization itself (no CLOSURE-01; own 294-line V0.4 variant; plan.md §10.49; Branch B shares both R2-P2 gaps) verified **correct**. | `git diff eeba5d85..origin/pra-03-g0-p2-closure-01 --numstat -- docs/map-engine/PRA-03-G0-SOURCE-AUDIT-2026-12-04.md` → `49 0` | Wrong count in a consistency-check record; supersession/integration logic unaffected. | Correct "+31 lines" → "+49 lines" (or drop the count), at the next docs touch. | No | None |
| R4-INFO-01 | INFO | `PRA-03-G0-INDEPENDENT-SOURCE-REVIEW-R1-DISPOSITION.md` R1-P2-02 row | The row's original wording ("recomputed digest over raw recorded provenance bytes"; "NB-01…NB-13") reflects the pre-R2 rule. Acceptable: the row carries an explicit supersession note pointing to the R2/R3 sections (persisted-canonical-bytes digest; B14–B17; NB-01…NB-27). | In-file supersession note | None (historical record clearly marked). | None required. | No | None |
| R4-INFO-02 | INFO | CLOSURE-01 §3.5.2 / R1 §6.2 | `MapSpatialReference` cited as ":239-285"; declaration is at :241 (range start off by two; same convention as the R1 report; call site unambiguous). | `grep -n "private static SpatialReferenceDefinitionRecord MapSpatialReference" …` → :241 | None. | Optional normalization. | No | None |
| R4-INFO-03 | INFO | PR #94 CI | Two Windows jobs only. Consistent with Taskbook §3.12 (Windows Debug/Release are the mandatory pre-V1.0 gates; macOS deferred). | §13 table | None. | None required. | No | None |

## 14. Final review conclusion

**APPROVED_WITH_FOLLOW_UP.**

1. All five findings under disposition (R1-P2-01, R1-P2-02, R2-P2-01, R2-P2-02, R3-P2-01) have complete, correct, and executable fix standards whose every load-bearing source citation was independently re-verified at the reviewed HEAD (§5–§9). The R2-P2-01 decisive fact chain (digest minted over pre-canonicalization text at :427; RFC 8785 canonical text persisted via :201/:214/:316; digest input not persisted under the current rule) was re-proven end-to-end from source.
2. The specifications can guide a correct implementation: Branch A rejects all E1–E5 classes without rejecting genuine defaults; Branch B admits genuine adoption descendants (post-amendment generation) and rejects the NB-01…NB-27 classes; the digest input ≡ persisted bytes ≡ read-delivered text equivalence is established by construction plus per-record integration proof, not by assumption.
3. The §3.3 boundary statement correctly distinguishes generated-shape consistency/structural self-authentication from derivation legitimacy and forbids over-claiming in G1 documentation.
4. Reviewer-authored evidence is untouched: R1 report byte-identical to master; R2/R3 audit comments unedited on PR #94; audit report amendments are pure insertions (+37/−0) over the R1-reviewed `eeba5d85` text; taskbook V0.1–V0.3 untouched; PR diff is docs-only (+1060/−0).
5. Follow-ups (non-blocking): R4-P3-01…04b above. R4-P3-02 must be resolved before NB-13/NB-17 test authoring at the G1 predicate sub-gate; R4-P3-01/R4-P3-04a/R4-P3-04b are one-token citation/count corrections at the next docs touch.

## 15. G0 / G1 status recommendation

- **G0:** remains `APPROVED_WITH_FOLLOW_UP` (unchanged). With PR #94 merged, the G0 documentation follow-up (audit-disposition amendment + closure specification) is complete; the G0-P3-01/02/03 items keep their original non-blocking timing (comment-only change before G3; nested-ring fixtures in G3; lifecycle record before the G2 index choice).
- **G1:** remains **NO-GO**. R4 approving this specification does **not** close R1-P2-01/R1-P2-02 and does not authorize G1 implementation start beyond the mandated predicate sub-gate sequence: (1) strengthen `ValidateDefaultLocalCartesian` (A2–A9 + project/binding context) with NA-01…NA-08 and positive controls; (2) amend the generation rule to canonicalize-then-hash (:427) and update fixtures; (3) implement the dual-branch predicate (A1–A10 / B1–B17, normative order, B10 fail-closed) with NB-01…NB-27 + IB-01/IB-02, resolving R4-P3-02 first; (4) Windows Debug/Release CI at the exact implementation HEAD + a fresh independent review confirming **each** finding closed separately. Only then may the G1 identity adapter consume the predicate.

— Independent Review R4, 2026-12-05
