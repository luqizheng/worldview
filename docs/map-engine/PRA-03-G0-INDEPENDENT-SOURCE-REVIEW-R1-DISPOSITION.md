# PRA-03 G0 Independent Source Review R1 — Disposition Record

- Review target: PR #91 `audit/pra-03-g0-source-audit` @ `eeba5d85e08e7365267c152968aafa532819bc64`, report `docs/map-engine/PRA-03-G0-SOURCE-AUDIT-2026-12-04.md`, against G0 source baseline `master` @ `012f0b75e3a8dc5304c605ab1af733bcbbe61e49`. **PR #91 status (GitHub-verified, corrected 2026-12-05): CLOSED unmerged at 2026-12-04T13:05:50Z — before PR #94 was created (13:11:20Z).**
- Reviewer report: `docs/map-engine/PRA-03-G0-INDEPENDENT-SOURCE-REVIEW-R1.md`, merged by PR #92 (merge commit `4c3b10ff21f2327730bfbd60d75e96998694ecbc`, 2026-12-04). **Reviewer-authored evidence; never modified.**
- Reviewer conclusion: **APPROVED_WITH_FOLLOW_UP** — G0 audit accepted; two blocking P2 findings (R1-P2-01, R1-P2-02); two non-blocking P3 findings (R1-P3-01, R1-P3-02); G0-P3-01/02/03 confirmed as non-blocking follow-ups.
- Disposition record: task **PRA-03-G0-P2-CLOSURE-01** (2026-12-04), revised by **PRA-03-G0-P2-CLOSURE-02** (2026-12-05, R2 and R3 corrections), documentation-only branch `docs/pra-03-g0-p2-closure` (PR #94).
- Normative fix standard: `docs/map-engine/PRA-03-G0-P2-CLOSURE-01.md` (incl. §3.2 B14–B17, §3.5 and §6.2a as revised); audit-author amendments in the audit report §3.4/§6/§7; taskbook `PRA-03-IMPLEMENTATION-TASKBOOK-v0.4.md` (R2/R3-revised).

## Finding dispositions

| Finding | Severity | Disposition | Status |
|---|---:|---|---|
| R1-P2-01 — `ValidateDefaultLocalCartesian` accepts self-consistent non-canonical records (E1–E5); zero helper test coverage; write boundary relies on it as only structural defense | P2, G1-blocking | Fix standard specified: strengthened Branch A predicate A1–A10 (explicit `DefinitionVersion == 1`, canonical capabilities/provenance, canonical-factory fingerprint equivalence, ProjectId/binding, retained self-fingerprint integrity), explicit self-integrity vs canonical-identity distinction, negative tests NA-01…NA-08 + positive controls. Audit report §3.4/§6 amended; Taskbook V0.4 §2.1/G1/§6 updated. Implementation happens at the mandatory G1 predicate sub-gate. | **SPECIFIED — not closed.** Requires implementation + independent confirmation per CLOSURE-01 §7. |
| R1-P2-02 — audit §3.4 recommended predicate is single-branch; Profile Adoption chain makes literal canonical-fingerprint equality fail-closed for every geometry-bearing map | P2, G1-blocking | Fix standard specified: dual-branch admission predicate — Branch A (§ above) or Branch B (profile present, version ≥ 2, capabilities invariant, canonical frame set preserved, adoption ID rule with recomputed digest over raw recorded provenance bytes, `schema == "profile-adoption/v1"`, `source.mapId == mapId`), fail-closed otherwise; boundary statement (structural authenticity, not derivation legitimacy); negative tests NB-01…NB-13 + positive controls. Audit-author amendment written into audit report §3.4/§6 as the review required; Taskbook V0.4 §2.1/G1/§6 updated. (Digest binding and test matrix superseded 2026-12-05 — see the R2/R3 disposition sections below: digest over persisted canonical bytes under the amended generation rule; Branch B extended to B14–B17; NB-01…NB-27.) | **SPECIFIED — not closed.** Requires implementation + independent confirmation per CLOSURE-01 §7. |
| R1-P3-01 — helper takes/checks no ProjectId | P3 | Absorbed into Branch A check A1 (and B1); audit §3.4 amendment records it. No separate action. | Absorbed |
| R1-P3-02 — audit §3.3/§3.4 omitted the precision-gate lines behind P2-02 | P3 | Covered by the R1-P2-02 disposition amendment; the §3.4 amendment cites `ReadMapSceneProjectionSourceUseCase.cs:92-96,132-133` explicitly. No separate action. | Covered |
| G0-P3-01 — stale polygon ring comment | P3, confirmed | Unchanged: separate documentation-only reviewed change before G3. | Open (original timing) |
| G0-P3-02 — no nested-ring parity fixtures | P3, confirmed | Unchanged: G3 adds three-level analytic + pixel fixtures; stroke containment separate. | Open (original timing) |
| G0-P3-03 — index build lifecycle decision | P3, confirmed | Unchanged: G2 records the bounded in-process build boundary before index choice. | Open (original timing) |

## Dispositions on the audit report's own findings (as ruled by the review)

- G0-P2-01: **confirmed** (executed counterexamples + path analysis); severity P2, G1-blocking retained.
- G0-P3-01/02/03: **confirmed**; non-blocking with original timing.

## R2 technical audit disposition (2026-12-05, PRA-03-G0-P2-CLOSURE-02)

The R2 technical audit of PR #94 at exact HEAD `56da3875` (audit note 2026-12-04T13:48:45Z) returned two P2 specification gaps and one P3 consistency finding; dispositions in the 2026-12-05 revision:

| Finding | Disposition | Status |
|---|---|---|
| R2-P2-01 — Branch B cannot obtain raw persisted `ProvenanceJson` bytes through the documented read path | Source re-verification proved the deeper write-side fact: the digest input is the pre-canonicalization `BuildProvenance` text (`ProfileAdoptionValidator.cs:426-428`) while persistence stores the RFC 8785 canonicalized text (`SqliteCoreDomainDatabase.SpatialReferences.cs:201,316`) — the digest input is not persisted anywhere. Fix standard amended (CLOSURE-01 §3.5): generation rule redefined to canonicalize-then-hash (digest input ≡ persisted bytes ≡ read-delivered text via the fixed-point identity); B7 hashes as-received text only after the persisted-canonicality check B13; IB-01/IB-02 integration controls prove byte-transparency per-record; full data flow, fail-closed enumeration and rejected alternatives specified. | **SPECIFIED — OPEN.** Implementation at the G1 predicate sub-gate + independent confirmation. |
| R2-P2-02 — Branch B does not verify the adoption-generated profile identity/version pair | CLOSURE-01 §3.2 adds B11 (`ProfileId == $"profile-{mapId:N}-v{DefinitionVersion}"`, `Profile.Version == DefinitionVersion`; source `ProfileAdoptionValidator.cs:425-429,448-458`) and B12 (generation-rule consistency group: NumericRepresentation/decimalPlaces, ToEven, T/Q/S ↔ provenance values); NB-14…NB-18; §3.3 boundary statement extended (structural authenticity, not derivation legitimacy). | **SPECIFIED — OPEN.** Implementation at the G1 predicate sub-gate + independent confirmation. |
| R2-P3-01 — stale PR lifecycle statements; competing draft unacknowledged | All documents corrected to the GitHub-verified timeline (see header). **PR #93** (`pra-03-g0-p2-closure-01` @ `1398c459`, OPEN/Draft, created 2026-12-04T13:04:59Z) is a competing, non-identical closure draft (own audit addendum variant, own V0.4 variant, plan.md §10.49 record; no CLOSURE-01 design standard; shares both R2-P2 gaps). Integration order (CLOSURE-01 §6.2a): exactly one closure version integrates — this PR #94 revision is the normative continuation; **#93 must not be merged** and is to be closed as superseded after this revision passes independent review and integrates. PR #91 stays closed/unmerged; its branch-tip addendum commits (`ce2df170`/`35d24e6f`/`bdc89f85`) are unintegrated parallel documentation, superseded. | **CORRECTED** (final #93 closure awaits review/integration of this revision) |

## R3 technical audit disposition (2026-12-05, PRA-03-G0-P2-CLOSURE-02)

The R3 technical audit of PR #94 at exact HEAD `06f01de` (audit note 2026-12-04T17:00:21Z) accepted the R2 corrections as materially improving the specification and returned one further P2 finding:

| Finding | Disposition | Status |
|---|---|---|
| R3-P2-01 — Branch B provenance shape not fully constrained (B8 member-set exactness, B9 revision-GUID form, extent/`gateM.m` decimal canonicality and the fixed generation tokens unvalidated — extra/altered provenance members could pass) | CLOSURE-01 §3.2 adds the structural generation contract **B14–B17**: exact member sets at every document level (the read-side mirror of the generation-side `RequireObject`, `ProfileAdoptionValidator.cs:624-654`), canonical D-form `source.extentRevisionId` (`RequireGuid`, `:678-687`), canonical exact-decimal extent/`gateM.m` text (`RequireDecimal`, `:689-712`), fixed tokens `user_input`/`local-cartesian-l0/v1` and the five `gateM` constants (`:132-139,499,501,509-513`); normative evaluation order extended (B14–B17 between B9 and B13); §3.3 boundary restated (generated-shape consistency and structural self-authentication, not legitimacy re-derivation; a fully self-consistent fabrication remains undetectable at read side). Taskbook V0.4 §2.1 items 13–16 + §6; negative tests **NB-19…NB-27**; genuine one-hop/two-hop adoption positive controls retained. | **SPECIFIED — OPEN.** Implementation at the G1 predicate sub-gate + independent confirmation. |

## Gate

This record documents dispositions; it does not close any finding and authorizes no production implementation.

- **G0 = APPROVED_WITH_FOLLOW_UP** (review R1 verdict, unchanged).
- **R1-P2-01 = OPEN; R1-P2-02 = OPEN; R2-P2-01/R2-P2-02/R3-P2-01 dispositioned at spec level, OPEN pending implementation.**
- **G1 = NO-GO** until a fresh independent review confirms, **separately**, R1-P2-01 and R1-P2-02 (including the R2 and R3 corrections) closed on the implemented predicate sub-gate (Taskbook V0.4 G1), with CI evidence at the reviewed exact HEAD.
- Reviewer-authored evidence (R1 report; the R2/R3 audit notes on PR #94) is untouched; taskbook V0.1–V0.3 are untouched (V0.3 superseded by V0.4 as a new file); PR #93 is not merged.
