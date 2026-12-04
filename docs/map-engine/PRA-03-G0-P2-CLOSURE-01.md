# PRA-03-G0-P2-CLOSURE-01 — Dual P2 Fix Design and Documentation Specification Convergence

- Date: 2026-12-04
- Work package: PRA-03 — Projection, Spatial Index and Geometry Interaction (documentation-only sub-stage)
- Task: close the two open P2 findings of the G0 independent source review R1 at the design-specification level; no G1 production implementation is performed or authorized by this document.
- Input evidence:
  - G0 audit report: `docs/map-engine/PRA-03-G0-SOURCE-AUDIT-2026-12-04.md` (authored on PR #91 branch `audit/pra-03-g0-source-audit` @ `eeba5d85e08e7365267c152968aafa532819bc64`)
  - Independent review R1: `docs/map-engine/PRA-03-G0-INDEPENDENT-SOURCE-REVIEW-R1.md` (merged by PR #92 at `4c3b10ff21f2327730bfbd60d75e96998694ecbc`; reviewer-authored evidence — never modified)
  - Implementation taskbook: `docs/map-engine/PRA-03-IMPLEMENTATION-TASKBOOK-v0.3.md` → superseded by V0.4 in this change
- Source facts cited below were re-verified against `master` @ `4c3b10ff21f2327730bfbd60d75e96998694ecbc`.
- Status: **READY_FOR_INDEPENDENT_REVIEW — the two P2 findings are NOT self-declared closed.** Closure requires independent confirmation of each finding separately (§7).

---

## 1. Purpose, scope and non-goals

The G0 independent source review R1 returned `APPROVED_WITH_FOLLOW_UP` with two blocking P2 findings:

- **R1-P2-01** — `ValidateDefaultLocalCartesian` accepts self-consistent records that are not the canonical built-in default (review counterexamples E1–E5); it cannot support G1 identity mapping.
- **R1-P2-02** — the audit report's §3.4 recommended identity predicate is single-branch; a literal "fingerprint == canonical default" predicate fail-closes identity mapping for every geometry-bearing map, because geometry content forces a precision profile, and profiles are installed only by Profile Adoption, which re-identifies the definition.

This stage:

1. defines the **fix standard** for both findings as machine-checkable specifications (§2, §3);
2. amends the audit report §3.4/§6 as the audit-author follow-up required by the review;
3. upgrades the implementation taskbook to V0.4 with the dual-branch admission predicate;
4. defines the complete negative/positive test specification that the implementation must satisfy (§5);
5. records per-finding independent verification conditions (§7).

Non-goals (binding for this stage and restated in the gate statement):

- no production code, schema, migration or configuration change;
- no G1–G5 implementation; in particular no strengthened validator, no admission-predicate function and no tests are implemented here — they are specified and become mandatory G1 preconditions (§5.4);
- no modification of reviewer-authored evidence (`PRA-03-G0-INDEPENDENT-SOURCE-REVIEW-R1.md` remains byte-identical to master);
- no GIS framework, no generalized concurrency infrastructure, no macOS work.

## 2. R1-P2-01 fix standard — strengthened canonical default validation

### 2.1 The two properties that must not be confused

The review's executed experiment proved that the following two properties are **independent**:

| Property | Meaning | Verified by | Insufficient alone |
|---|---|---|---|
| Fingerprint self-integrity | the record's `DefinitionFingerprint` equals the fingerprint recomputed from the record's own content | `SpatialReferenceRules.Validate` (`SpatialReferenceDefinition.cs:163-171`) | E1–E5 all have correct self-fingerprints (review N8 shows only *broken* self-fingerprints are rejected today) |
| Canonical built-in default identity | the record **is** the definition that `CreateDefaultLocalCartesian(projectId, mapId, ·)` produces for this exact Project/Map | comparison against a freshly constructed canonical factory output | — |

**Rule (binding):** canonical default validation MUST establish the second property explicitly. Self-fingerprint validation is retained (property 1 is a necessary component), but it MUST NOT be treated as evidence of property 2. No implementation may rely on self-fingerprint checking alone for canonical-default admission.

### 2.2 Strengthened Branch A predicate — bare canonical built-in default

Define, at the G1 slice, an admission predicate equivalent to the review's `CanonicalLocalCartesianIdentity(definition, projectId, mapId)`. The predicate receives the definition **as resolved from the authoritative persistence/capture read path** (the definition bound to the Map) plus the ProjectId and MapId of the read context, and admits Branch A only if **all** of the following hold:

| # | Check | Exact requirement | Rejects (review evidence) |
|---|---|---|---|
| A1 | Project binding | `definition.ProjectId == projectId` (non-empty GUIDs) | cross-project transplant; review §6.1 answer (5) — the current helper takes no projectId and checks none (R1-P3-01) |
| A2 | Fingerprint self-integrity | `SpatialReferenceRules.Validate(definition)` passes | N8 broken self-fingerprint (preserved requirement) |
| A3 | Frame fields (exact) | `Kind == LocalCartesian`; `CoordinateUnit == "world-unit"` (ordinal); `AxisOrder == XY`; `Dimension == 2`; `WrapBehavior == None`; `VerticalReferenceId == null`; canonicalized `ValidDomainJson == "{}"`; canonicalized `DefinitionParametersJson == '{"origin":"map-local"}'` | N1–N7 (kind/unit/axis/dimension/wrap/parameters/valid-domain deviations) — identical to the field set the current helper already controls |
| A4 | Map-bound identity | `definition.SpatialReferenceId == $"local-cartesian-2d-world-unit-{mapId:N}"` (ordinal, `{mapId:N}` = GUID "N" format: 32 lowercase hex digits, no dashes) | foreign/renamed IDs |
| A5 | Definition version | `definition.DefinitionVersion == 1` | **E1** (`version=7`), E4 (`version=999`) |
| A6 | No precision profile | `definition.PrecisionProfile == null` | profile-bearing records (already checked today; retained) |
| A7 | Canonical measurement capabilities | canonicalized `definition.MeasurementCapabilitiesJson == "{}"` | **E2** (`{"area":true,"length":true}`) |
| A8 | Canonical built-in provenance | canonicalized `definition.ProvenanceJson == '{"kind":"builtin","name":"WorldView default"}'` | **E3** (`{"kind":"custom",…}`) |
| A9 | Canonical factory fingerprint equivalence | `definition.DefinitionFingerprint == CreateDefaultLocalCartesian(projectId, mapId, anyTimestampUtcMs).DefinitionFingerprint` | any single-field semantic tamper not individually enumerated above (defense in depth) |
| A10 | Binding relation | the evaluated record is exactly the definition bound to `mapId` as resolved by the authoritative read path (`ReadMapSceneProjectionSourceUseCase` / Domain read services); a record that is not the bound row is never evaluated | stale/foreign record evaluation |

Notes on exact semantics:

- **JSON comparisons are canonicalized (semantic) comparisons** — via the Domain's existing JSON canonicalization (`NormalizeAndValidate`, `SpatialReferenceDefinition.cs:209-215`). Consequently review counterexample **E5** (non-canonical JSON whitespace formatting) is **accepted by design after the fix**: a whitespace-variant but semantically identical document denotes the same canonical JSON value and produces the same fingerprint payload. E5 demonstrated that the old helper never compared these fields at all; it is not a required rejection class. The required rejection classes are the *semantic* differences E1–E4.
- **A9 is timestamp-independent**: the canonical fingerprint payload (`SpatialReferenceDefinition.cs:245-272`) excludes `CreatedAtUtcMs` — proven by review E6 (fingerprint invariance under timestamp change) and E7 (untampered re-mint equals canonical fingerprint). Implementations must NOT compare `CreatedAtUtcMs`.
- **Where the strengthened validation lives:** the Domain helper `ValidateDefaultLocalCartesian` MUST be strengthened to perform A2–A9 (the checks it can express given its `mapId` parameter; the A1/A10 Project/binding context is supplied by extending its signature or by its production callers, which already hold `projectId`). The DB write boundary (`SqliteCoreDomainDatabase.cs:231-233`) and every canonical-default consumer listed by the review (`AuthorFirstSliceGeometryUseCase.cs:92`, `ValidateGeometryAssetEnvelopeUseCase.cs:126`, `FirstSliceGeometryInsertionGate.cs:61`, `MapInitialStateService.cs:716`, and the scene capture path when it performs default admission) MUST use the strengthened validation. `NotConfigured` semantics are untouched; nothing here synthesizes a `Configured` identity.
- **Registration cannot shadow the default** (review §6.2): `InsertSpatialReferenceDefinition` rejects profile-bearing candidates and enforces identity uniqueness; Branch A therefore never competes with an inserted definition under the map-bound ID. This remains true and is relied upon.

### 2.3 Branch A negative test requirements (R1-P2-01)

The strengthened validation MUST ship with negative tests — today `SpatialReferenceRulesTests.cs` has zero coverage of `ValidateDefaultLocalCartesian` (review §6.2). Minimum required negative fixtures (each must be **rejected**):

| ID | Fixture | Checks tripped |
|---|---|---|
| NA-01 | self-consistent record, canonical frame fields, `DefinitionVersion = 7` (E1 replay) | A5, A9 |
| NA-02 | `MeasurementCapabilitiesJson = '{"area":true,"length":true}'` (E2 replay) | A7, A9 |
| NA-03 | `ProvenanceJson = '{"kind":"custom","name":"…"}'` (E3 replay) | A8, A9 |
| NA-04 | `version=999` + non-canonical capabilities + non-canonical provenance combined (E4 replay) | A5, A7, A8, A9 |
| NA-05 | broken self-fingerprint over an otherwise canonical record (N8 replay) | A2 |
| NA-06 | canonical record of Project P evaluated with Project Q's context (or caller omitting project binding) | A1 |
| NA-07 | map-bound ID of Map M2 evaluated for Map M1 | A4, A9 |
| NA-08 | each N1–N7 frame-field deviation replayed individually | A3 |

Required positive controls: the untampered canonical default **accepted** (E7 replay); canonical default re-minted at a different `CreatedAtUtcMs` **accepted** with identical fingerprint (E6 replay); E5-class whitespace-variant capabilities/provenance **accepted** as semantically canonical (per §2.2 note).

## 3. R1-P2-02 fix standard — dual-branch identity predicate

### 3.1 Why one branch cannot work (normative context, restated)

1. Every rendered scene with geometry content forces a precision profile: `ReadMapSceneProjectionSourceUseCase.cs:92-96,132-133` throws when `PrecisionProfile` is null for any geometry manifest — even a single POI location.
2. The profile can only come from Profile Adoption, which mints a **new immutable definition** — ID `adopted-profile-{mapId:N}-v{version}-{digest16}` with `digest16 = SHA256(provenance)[..16]`, `DefinitionVersion = current + 1`, provenance schema `profile-adoption/v1` — and switches the Map binding in one transaction (`ProfileAdoptionValidator.cs:426-441,477-510`; `SqliteCoreDomainDatabase.SpatialReferences.cs:184-208`).

**Consequence (binding):** for every map with geometry content, the bound definition's fingerprint is never equal to the canonical default fingerprint. The bare canonical default (Branch A) only ever backs empty scenes. G1 identity mapping is therefore defined over **exactly two admission branches**:

- **Branch A — bare canonical default** (§2.2);
- **Branch B — Profile Adoption descendant** (§3.2).

### 3.2 Branch B predicate — Profile Adoption descendant

Branch B admits the bound definition only if **all** of the following hold:

| # | Check | Exact requirement |
|---|---|---|
| B1 | Project/Map binding | `definition.ProjectId == projectId` (non-empty), and the evaluated record is the definition bound to `mapId` (same binding-relation rule as A10) |
| B2 | Profile present | `definition.PrecisionProfile != null` |
| B3 | Version progressed | `definition.DefinitionVersion >= 2` |
| B4 | Capabilities invariant | canonicalized `definition.MeasurementCapabilitiesJson == "{}"` — capabilities start at `"{}"` on the canonical default and `FindCoordinateFrameMismatch` preserves them through every adoption hop; the invariant therefore holds inductively over the whole chain |
| B5 | Frame preservation | the record's coordinate frame equals the canonical Local Cartesian frame field set of A3 (Kind `LocalCartesian`, unit `world-unit`, axis `XY`, dimension `2`, wrap `None`, null vertical reference, valid domain `"{}"`, parameters `{"origin":"map-local"}`). Rationale: the only authoritative frame in the current model is the canonical Local Cartesian default, and `ProfileAdoptionValidator.FindCoordinateFrameMismatch` (`ProfileAdoptionValidator.cs:179-201`), enforced in `BuildCandidate` and again in the adoption transaction, guarantees every one of those fields is preserved across each hop; equality with the canonical set is the exact, chain-independent expression of "Adoption preserved the original coordinate frame semantics" |
| B6 | Adoption ID rule | `definition.SpatialReferenceId` matches `adopted-profile-{mapId:N}-v{V}-{D}` **exactly**: `{mapId:N}` is the current MapId in GUID "N" format (32 lowercase hex, no dashes); `V` is the decimal rendering of the record's own `DefinitionVersion` (no leading zeros); `D` is 16 lowercase hex characters |
| B7 | Digest recomputation | `D == SHA256(UTF8(definition.ProvenanceJson))[..16]` — recomputed over the **raw recorded provenance text exactly as persisted** (byte-for-byte), reproducing `BuildCandidate` (`CanonicalJson.Sha256Hex(provenance)[..16]`, `ProfileAdoptionValidator.cs:430-431`). Do NOT canonicalize/re-serialize before hashing: `CanonicalJson.Canonicalize` re-sorts object keys, and the Domain-built provenance text is not in sorted-key form, so canonicalize-then-hash would reject every genuine adoption record |
| B8 | Provenance schema | the recorded `ProvenanceJson` parses as a JSON object whose `schema` member equals `"profile-adoption/v1"` (ordinal string comparison); a record whose provenance cannot be parsed is rejected |
| B9 | Provenance source binding | the parsed provenance's `source.mapId` member equals `mapId.ToString("D")` (GUID "D" format, invariant lowercase) — the current MapId, matching `BuildProvenance` (`ProfileAdoptionValidator.cs:466-470`) |
| B10 | Fail-closed otherwise | any definition matching neither Branch A nor Branch B — including any record failing one or more checks of its candidate branch — yields **no identity mapping**: no conversion is permitted, `ProjectionDefinition.NotConfigured` is returned unchanged, and no `Configured(id, version)` identity may be synthesized |

### 3.3 What Branch B proves — and what it does not (boundary statement, binding language for G1 docs)

Branch B is **structural self-authentication**: the ID-embedded digest binds the identity to the exact recorded provenance bytes (B6+B7), the schema and source binding restrict what that provenance can say (B8+B9), and the frame/capability/profile/version checks restrict what kind of definition can carry it (B2–B5). A record that passes B1–B9 is a well-formed Profile Adoption descendant.

Branch B does **not** re-derive the adoption inputs (extent facts, S, T/Q/M gates) and therefore does not re-prove that the derivation values were legitimately computed. That legitimacy is established once, at adoption time, by the Domain adoption transaction (`ProfileAdoptionValidator.ValidateProvenance` → transactional insert + binding switch), and is preserved afterwards by definition immutability (insert-only identity uniqueness; no update path). A hypothetical fully self-consistent fabrication — every B1–B9 check passing — is outside the detection power of any read-side predicate and remains the Domain adoption authority's concern. G1 documentation must state this boundary; it must not claim more than structural authenticity.

### 3.4 Branch B negative test requirements (R1-P2-02)

The task and the review require the following rejection classes. Each must have at least one deterministic fixture that is **rejected**:

| ID | Rejection class | Fixture sketch | Checks tripped |
|---|---|---|---|
| NB-01 | wrong digest | genuine-shaped record whose ID digest differs by one hex char from the recomputed `SHA256(ProvenanceJson)[..16]` | B6/B7 |
| NB-02 | whitespace-perturbed provenance | genuine provenance re-serialized with whitespace/ordering changes, digest **not** recomputed (realistic tamper) | B7 |
| NB-03 | wrong MapId in provenance | `source.mapId` = another Map's "D" string | B9 |
| NB-04 | wrong MapId in identity | ID embeds another Map's "N" string | B6 |
| NB-05 | wrong version — regressed | `DefinitionVersion = 1` carrying an adoption ID (adoption never produces v1) | B3 |
| NB-06 | wrong version — ID/record mismatch | ID embeds `v{V-1}` or `v{V+1}` while the record's version is `V` | B6 |
| NB-07 | illegal provenance schema | `schema = "profile-adoption/v2"`, foreign schema value, or missing `schema` member | B8 |
| NB-08 | tampered measurement capabilities | capabilities `{"area":true}` or any non-empty document | B4 |
| NB-09 | fabricated descendant — stale digest | hand-built "adopted" record with arbitrary provenance and the digest **not** recomputed into the ID | B7 |
| NB-10 | fabricated descendant — mixed state | adoption-shaped ID with `PrecisionProfile == null` | B2 |
| NB-11 | fabricated descendant — re-minted digest, tampered frame | provenance altered and ID digest re-minted to match, but a frame field (e.g. `AxisOrder=YX`) deviates from the canonical frame set | B5 |
| NB-12 | frame-preservation violation | each frame field of A3 deviated individually from the canonical set | B5 |
| NB-13 | unparseable provenance | provenance text that is not valid JSON | B8 |

Required positive controls: the genuine v2 adoption output shape **accepted**; a genuine two-hop chain (v3, frame/capabilities invariant held) **accepted**; a Branch A record must be **rejected by Branch B** and admitted by Branch A, and vice versa (mutual exclusion); a `NotConfigured`-producing record (fails both branches) produces no identity mapping and raises no synthesized identity.

## 4. Cross-reference matrix — findings → fix standard → amended documents → verification

| Finding | Fix standard | Amended document(s) | Independent verification condition (summary; full list in §7) |
|---|---|---|---|
| R1-P2-01 | §2 (Branch A predicate A1–A10; self-integrity vs canonical-identity distinction; E1–E5 mapping; NA-01…08 negative tests) | G0 audit report §3.4 + §6 (amendment blocks); Taskbook V0.4 §2.1 + §5 G1 + §6 test matrix | strengthened validator + negative tests implemented at the G1 predicate sub-gate and independently re-verified |
| R1-P2-02 | §3 (dual-branch predicate; Branch B checks B1–B9 plus fail-closed B10; boundary statement; NB-01…13 negative tests) | G0 audit report §3.4 + §6 (amendment blocks); Taskbook V0.4 §2.1 + §5 G1 + §6 test matrix | dual-branch predicate + negative tests implemented at the G1 predicate sub-gate and independently re-verified |
| R1-P3-01 (helper takes no ProjectId) | absorbed into A1 | audit report §3.4 amendment; Taskbook V0.4 §2.1 | A1 present in the implemented predicate |
| R1-P3-02 (audit omitted precision-gate lines behind P2-02) | covered by the P2-02 disposition amendment | audit report §3.4 amendment (cites the previously omitted gate evidence) | amendment text cites `ReadMapSceneProjectionSourceUseCase.cs:92-96,132-133` |
| G0-P3-01/02/03 (confirmed, non-blocking) | unchanged | none (original timing preserved: comment-only change before G3; fixtures in G3; lifecycle record before G2 index choice) | unchanged |

## 5. Design verification and test specification

### 5.1 Verification principle

Every check in §2.2 and §3.2 is machine-evaluable from (a) the authoritative definition record and (b) the ProjectId/MapId of the authoritative read context. No check may depend on coordinate magnitudes, labels, defaults, absence of a projection, wall-clock time, or environment. Fail-closed is the only fallback.

### 5.2 Test matrix (normative for the implementation slice)

| Area | Required evidence |
|---|---|
| Branch A positive | canonical default accepted (E7); timestamp variance accepted with equal fingerprint (E6); E5-class whitespace variants accepted as semantically canonical |
| Branch A negative | NA-01…NA-08 all rejected, each with the specific tripped check asserted |
| Branch B positive | genuine adoption v2 shape accepted; two-hop v3 chain accepted; mutual exclusion vs Branch A proven both directions |
| Branch B negative | NB-01…NB-13 all rejected, each with the specific tripped check asserted |
| Fail-closed behavior | record matching neither branch → no identity mapping, `NotConfigured` unchanged, no synthesized `Configured`; explicit error/diagnostic, no silent fallback |
| Binding | ProjectId mismatch, MapId mismatch (both branches), non-bound record never admitted (A10/B1) |
| Regression | the review's executed counterexample classes E1–E4 must be reproducible as automated rejections post-fix; N1–N8 negative controls must remain rejected |
| Immutability of semantics | `ProjectionDefinition.NotConfigured` behavior unchanged; no new public identity-minting API surface |
| Placement (suggested, binding on capability) | validator/predicate unit tests in `WorldView.Domain.Tests` (pure record-level logic); adapter-integration fail-closed tests in the G1 slice's Application/Presentation test projects |

### 5.3 Determinism requirements

- All fixtures are constructed records, not production database dumps; no timing sleeps; GUIDs fixed.
- Digest checks are exact byte operations (UTF-8, lowercase hex, `[..16]`).
- Test data must include the exact canonical strings `"{}"`, `'{"origin":"map-local"}'`, `'{"kind":"builtin","name":"WorldView default"}'`, `profile-adoption/v1`, and both GUID formats (`N` in IDs, `D` in provenance) — format confusion is itself a rejection class (NB-03/NB-04).

### 5.4 When this is implemented (G1 predicate sub-gate)

This stage specifies; it does not implement. The Taskbook V0.4 (§5 G1) makes the following a **mandatory first sub-gate of G1**, before any coordinate-type or adapter code is written:

1. strengthen `ValidateDefaultLocalCartesian` (A2–A9, with project context per A1) and add NA-01…NA-08 + positive controls;
2. implement the dual-branch admission predicate (A1–A10 / B1–B9 plus fail-closed B10) and add NB-01…NB-13 + positive controls;
3. both must pass Windows Debug/Release CI and independent re-verification **before** the G1 identity adapter consumes the predicate, and before G1 is declared passed.

Only the independent re-verification of that implemented slice closes R1-P2-01 and R1-P2-02 (§7).

## 6. Document consistency check results

Checks performed on this change (docs-only branch `docs/pra-03-g0-p2-closure`, base `master` @ `4c3b10ff21f2327730bfbd60d75e96998694ecbc`):

1. **Reviewer-authored evidence untouched:** `docs/map-engine/PRA-03-G0-INDEPENDENT-SOURCE-REVIEW-R1.md` is byte-identical to `origin/master` @ `4c3b10ff21f2327730bfbd60d75e96998694ecbc` (verified: `git diff 4c3b10ff -- <path>` empty). Taskbook V0.1/V0.2/V0.3, the taskbook review reports and the V0.1 disposition record are likewise untouched; V0.3 is superseded by a new V0.4 file, not edited.
2. **Audit report provenance:** the amended `PRA-03-G0-SOURCE-AUDIT-2026-12-04.md` enters the repository through this branch (its original integration vehicle, PR #91, remains OPEN/Draft at `eeba5d85`). The original audited text is preserved and every amendment is an explicitly dated, marked block; the R1 review's reviewed object (`eeba5d85`) remains identifiable. If PR #91 merges first, this branch's copy applies its amendments on top of identical base text.
3. **Cross-references:** finding IDs (R1-P2-01, R1-P2-02, R1-P3-01, R1-P3-02, G0-P2-01, G0-P3-01/02/03), branch names, file paths, SHA references, canonical string literals and GUID formats were cross-checked for identical spelling across this document, the audit report amendments, the disposition record, Taskbook V0.4 and the plan.md addendum.
4. **Gate statements agree:** all four documents state the same gate condition — G0 = `APPROVED_WITH_FOLLOW_UP`; G1 = `NO-GO` until both P2 findings are independently confirmed closed; this change is not a production implementation authorization.
5. **No production scope:** `git diff master --stat` touches only `plan.md` and `docs/map-engine/` documents; no source, test, schema, migration or configuration file is modified.
6. **Source-fact audit:** every line reference in §2–§3 (`SpatialReferenceDefinition.cs:89-127,163-171,209-215,245-272`; `ProfileAdoptionValidator.cs:426-441,466-470,477-510,179-201`; `CanonicalJson.cs:54-70,81-83`; `ReadMapSceneProjectionSourceUseCase.cs:92-96,132-133`; `SqliteCoreDomainDatabase.cs:231-233`) was re-verified against the current master tree during authoring.

## 7. Gate statement and per-finding independent verification conditions

**G0 = APPROVED_WITH_FOLLOW_UP (unchanged). G1 = NO-GO.** This document defines closure standards; it does not close the findings and does not authorize production implementation. PR containing this change must be marked `READY_FOR_INDEPENDENT_REVIEW`.

The G1 blocking condition from the R1 review is satisfied only when an independent reviewer confirms, **separately for each finding**:

**R1-P2-01 confirmed closed iff:**
1. the normative documents (audit §3.4/§6 amendments; Taskbook V0.4) require the Branch A predicate A1–A9 plus the Project/binding context, and explicitly distinguish fingerprint self-integrity from canonical-default identity;
2. the strengthened validator implementation and NA-01…NA-08 + positive controls exist, pass on Windows Debug/Release CI at the reviewed exact HEAD, and each negative fixture asserts the specific tripped check;
3. `NotConfigured` semantics and reviewer-authored evidence are untouched;
4. the E1–E4 classes are reproducible as automated rejections; the E5/E6/E7 semantics match §2.2.

**R1-P2-02 confirmed closed iff:**
1. the normative documents define exactly two admission branches with the B1–B9 checks plus the fail-closed rule (B10), and the §3.3 boundary statement (structural authenticity, not derivation legitimacy);
2. the dual-branch predicate implementation and NB-01…NB-13 + positive controls exist, pass on Windows Debug/Release CI at the reviewed exact HEAD, and mutual exclusion between branches is proven;
3. literal single-branch wording ("fingerprint == canonical default" as the sole test) no longer exists in any normative G1 text;
4. `ProjectionDefinition.NotConfigured` semantics are unchanged and no synthesized `Configured` identity is possible.

Until both confirmations exist, G1 remains blocked; G0-P3-01/02/03 retain their original non-blocking timing.
