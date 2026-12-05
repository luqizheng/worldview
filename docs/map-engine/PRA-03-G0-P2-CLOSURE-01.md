# PRA-03-G0-P2-CLOSURE-01 — Dual P2 Fix Design and Documentation Specification Convergence

- Date: 2026-12-04 (R1 closure standard); **revised 2026-12-05** (R2/R3, R4-P3 and V0.5 independent-review follow-up corrections — revision records below)
- Work package: PRA-03 — Projection, Spatial Index and Geometry Interaction (documentation-only sub-stage)
- Task: close the two open P2 findings of the G0 independent source review R1 at the design-specification level; no G1 production implementation is performed or authorized by this document.
- R2 revision basis: technical audit of PR #94 at exact HEAD `56da3875ee598d9ba9946a2c40df7272be70abda` (audit note 2026-12-04T13:48:45Z, PR #94 comment) returning **R2-P2-01 / R2-P2-02 / R2-P3-01**; every affected source fact was re-verified against `master` @ `4c3b10ff21f2327730bfbd60d75e96998694ecbc` for this revision (§3.1, §3.5, §6).
- R3 revision basis: technical audit of PR #94 at exact HEAD `06f01de929c0690ba01f7e5f0af71c0ef3ae4947` (audit note 2026-12-04T17:00:21Z, PR #94 comment) returning **R3-P2-01** — Branch B does not validate the complete `BuildProvenance` structural generation contract; the Branch B standard is extended accordingly (§3.2 B14–B17, §3.3, §3.4 NB-19…NB-27), with source facts re-verified for this revision (§6).
- Input evidence:
  - G0 audit report: `docs/map-engine/PRA-03-G0-SOURCE-AUDIT-2026-12-04.md` (authored on PR #91 branch `audit/pra-03-g0-source-audit` @ `eeba5d85e08e7365267c152968aafa532819bc64`)
  - Independent review R1: `docs/map-engine/PRA-03-G0-INDEPENDENT-SOURCE-REVIEW-R1.md` (merged by PR #92 at `4c3b10ff21f2327730bfbd60d75e96998694ecbc`; reviewer-authored evidence — never modified)
  - Implementation taskbook: `docs/map-engine/PRA-03-IMPLEMENTATION-TASKBOOK-v0.3.md` → superseded by V0.4, then V0.5 in the R4 follow-up revision
- Source facts cited below were re-verified against `master` @ `4c3b10ff21f2327730bfbd60d75e96998694ecbc`.
- Status: **V0.5 independent-review F-1/F-2/F-3 corrections incorporated; READY_FOR_INDEPENDENT_REVIEW — R1-P2-01, R1-P2-02, R2-P2-01, R2-P2-02, R3-P2-01 all remain OPEN; nothing here is self-declared closed.** Closure requires implementation and independent confirmation of each finding separately (§7).

## 0. R2 revision record (2026-12-05)

The R2 technical audit of PR #94 (`56da3875`) returned two P2 specification gaps and one P3 consistency finding. This revision disposes of them as follows; each is a documentation-only correction (no production code, schema or migration change):

| Finding | Disposition in this revision |
|---|---|
| **R2-P2-01** — Branch B cannot obtain raw persisted `ProvenanceJson` bytes through the documented authoritative read path; B7's digest is unverifiable as specified | §3.1 records the decisive write-side fact the audit's read-path analysis implies: the digest input is the **pre-normalization `BuildProvenance` text**, while adoption persists the **RFC 8785 canonicalized** text (`SpatialReferenceRules.Create` at `SqliteCoreDomainDatabase.SpatialReferences.cs:201` → `NormalizeAndValidate` → `CanonicalObject` → `FieldManifestCanonicalizer.Canonicalize`); the digest input bytes are therefore **not persisted at all** under the current generation rule, and no read-path fix alone can make B7 verifiable. The fix standard is amended (§3.5): the **adoption generation rule is redefined to canonicalize-then-hash** (`digest16 = SHA256(UTF8(RFC8785-canonical(provenance)))[..16]`) so digest input ≡ persisted bytes ≡ the text delivered by the authoritative read (read-side normalization is byte-identical for canonical rows — fixed-point property, proven per-record by the mandated integration test); B7 is rewritten to hash **as-received** text only after the persisted-canonicality check B13; full data flow and fail-closed enumeration in §3.5; rejected alternatives in §3.5.3 |
| **R2-P2-02** — Branch B does not verify the adoption-generated profile identity/version pair | §3.2 adds **B11** (exact `ProfileId == $"profile-{mapId:N}-v{DefinitionVersion}"` and `Profile.Version == DefinitionVersion`, per `BuildCandidate` `ProfileAdoptionValidator.cs:425-429,448-458`) and **B12** (generation-rule consistency group: `NumericRepresentation`/`decimalPlaces`/`roundingMode`/T/Q/S bindings, all source-verified); §3.4 adds NB-14…NB-18; §3.3 boundary statement extended |
| **R2-P3-01** — stale PR lifecycle statements; competing draft unacknowledged | §6 item 2 and all documents corrected to the GitHub-verified timeline: **PR #91 CLOSED unmerged 2026-12-04T13:05:50Z** (before PR #94 creation 13:11:20Z; GitHub timestamps); **PR #93** (created 13:04:59Z, branch `pra-03-g0-p2-closure-01` @ `1398c459`) is a competing, non-identical documentation closure; integration order fixed in §6.2a: exactly one closure version integrates — this PR #94 revision is the normative continuation (sole carrier of the CLOSURE-01 design standard), and **#93 was subsequently closed unmerged as superseded; #93 must not be merged**; PR #91 stays closed and its branch-tip addendum commits (`ce2df170`/`35d24e6f`/`bdc89f85`, unintegrated) are superseded by this revision. Reviewer-authored evidence (R1 report, R2 audit comment) remains untouched |

The audit report amendments, Taskbook V0.4 (superseded by V0.5), the disposition record and plan.md §10.48 were revised in the same sense; plan.md remains the execution ledger and its gate/dependency statements match §7 of this document.

### 0.1 R3 revision record (2026-12-05)

The R3 technical audit of PR #94 at exact HEAD `06f01de929c0690ba01f7e5f0af71c0ef3ae4947` (audit note 2026-12-04T17:00:21Z) accepted the R2 corrections as materially improving the specification and returned one further P2 gap:

| Finding | Disposition in this revision |
|---|---|
| **R3-P2-01** — Branch B does not validate the complete structural shape `BuildProvenance` emits: B8 pins only the parse + `schema` token (not the exact member sets — unknown/missing members pass), B9 checks `source.mapId` but not the canonical `source.extentRevisionId` GUID form, and no check covers the canonical extent/`gateM.m` decimal text, `source.s.source`, `derivation.ruleId`, or the fixed `gateM` constants — so a record carrying additional or altered members that `BuildProvenance` never emits can pass B1–B13, weakening §3.3's exact-generated-shape claim | §3.2 adds the **structural generation contract B14–B17**, mirroring the generation-side structural validators (`RequireObject`/`RequireGuid`/`RequireDecimal`/`RequireToken`, `ProfileAdoptionValidator.cs:516-622,624-654,678-712`): B14 exact member sets at every level (missing/duplicate/unknown rejected), B15 canonical D-form revision GUID, B16 canonical exact-decimal extent/`gateM.m` text, B17 fixed generation tokens; the normative evaluation order is extended (B14–B17 evaluate between B9 and B13); §3.3 restates the boundary (generated-shape consistency and structural self-authentication — not legitimacy re-derivation; a fully self-consistent fabrication remains outside read-side detection); §3.4 adds **NB-19…NB-27** with the genuine one-hop/two-hop positive controls retained; Taskbook V0.5 §2.1 (V0.4 superseded) items 13–16 + §5 G1 sub-gate + §6, audit report §6 amendment block, disposition record and plan.md §10.48.2 synchronized |

The same pass corrected the line-level citations that the R2 revision had recorded imprecisely (Create call `:197` → `:201`; read-path `Validate` `:284` → `:283`; `FindCoordinateFrameMismatch` `:179-201` → `:179-195`; `BuildProvenance` mapId citation `:466-470` → `:481,492`; ranges normalized to `BuildProvenance` `:477-514` and the adoption transaction `:108-222`) — see §6 item 6.


### 0.2 R4 follow-up correction record (2026-12-05)

Independent review R4 of PR #94 at exact HEAD `9034031ed3b18da1d3008b00e7ac3be0e4ae980e` returned `APPROVED_WITH_FOLLOW_UP`, with no new P0/P1/P2 and four P3 findings. The report is `PRA-03-G0-R4`, commit `14b7c5d378bdcd693fef41dfb4f9f7809bc45223` (Draft PR #95; report integration is tracked separately). PR #94 was merged as `2e044024d4a73e773c3bba1d538775ba9a53071d`; PR #93 was closed unmerged as superseded.

This bounded follow-up resolves the normative/documentation P3 items:
- **R4-P3-01:** corrected the live read-path `SpatialReferenceRules.Validate` citation from `:284` to `:283` in §3.5.2.
- **R4-P3-02 (initial correction; final ordering further refined by V5-P3-02 below):** moved B8 (parse + schema) before every Branch B check that requires parsed provenance, including B11/B12. The subsequent V5-P3-02 correction inserts B14 exact-member-set validation immediately after B8 and before all provenance field-level checks. The final normative order is B1 → B2 → B3 → B4 → B5 → B6 → B8 → B14 → B9 → B11 → B12 → B15 → B16 → B17 → B13 → B7 → B10 (see §3.2). NB-13 and NB-17 assert B8 as their first failing check; NB-19/NB-20/NB-21 assert B14. B13 remains before B7 and therefore fails closed before digest computation. These ordering corrections do not change admission semantics.
- **R4-P3-04b:** corrected PR #93's audit-addendum delta from `+31` to `+49/-0` in §6.
- **R4-P3-04a:** recorded in `plan.md` §10.50 by correcting the historical Create-call reference to `:201`.

The revision remains documentation-only. It does not close R1-P2-01/R1-P2-02/R2-P2-01/R2-P2-02/R3-P2-01; all five remain OPEN pending implementation and independent re-verification at the G1 predicate sub-gate. **G1 remains NO-GO.**


### 0.3 V0.5 independent-review follow-up — token types and stale references (2026-12-05)

The independent fresh-clone review of PR #96 at exact HEAD `30d585679988c51a029e8434f170fca54b326338` was integrated in PR #97 (Squash merge `13670103c75ed570c040f0f7899bc16d0608c8ad`). Its verdict was **APPROVED_WITH_FOLLOW_UP**, with no new P0/P1/P2 and findings F-1/F-2/F-3 (P3) plus INFO-1…INFO-6. This bounded documentation-only revision resolves all three P3 findings before any NB fixture authoring:

- **F-1 — JSON token types:** Branch B now mirrors generation-side `RequireString` / `RequireNonNegativeInteger`. B8 pins `schema` as JSON String; B9 pins `source.mapId` as JSON String; B12 pins every string-valued member it reads as JSON String and `derivation.decimalPlaces` as JSON Number with canonical nonnegative base-10 integer spelling and Int32 range; B14 pins every nested structural node as JSON Object; B15 pins the revision GUID as JSON String; B16 pins extent and `gateM.m` as JSON String; B17 pins every fixed token as JSON String. NB-28 is the parameterized token-type regression matrix, including rejection of `"decimalPlaces":"28"`, rejection of string-valued fields substituted with JSON Number, and positive controls for numeric `decimalPlaces: 28`.
- **F-2 — stale V0.4 pointers:** all operative pointers in this specification now target Taskbook V0.5; historical V0.4 mentions identify it as superseded by V0.5. The V0.4 file remains untouched.
- **F-3 — PR #93 lifecycle:** PR #93 is recorded as CLOSED, unmerged, superseded; it is not an integration candidate.
- **INFO-1/2/3/5:** NB-09 pins canonical exact-shape provenance; NB-19's redundant canonicality rationale is removed; fail-closed enumeration follows normative order; the V0.5 historical note distinguishes B11 (profile-only) from B12 (provenance reads).
- **INFO-4:** reviewer-authored historical wording remains untouched. INFO-6 is recorded in plan.md §10.55 with exact-head CI run 47476819134 for the reviewed V0.5 HEAD.

The normative Branch B order is unchanged. NB-28 is evaluated at existing B8/B9/B12/B14/B15/B16/B17 gates according to the member under test; no new predicate stage is introduced. All five P2 findings remain OPEN pending implementation and independent per-finding re-verification. G1 remains NO-GO.

---

## 1. Purpose, scope and non-goals

The G0 independent source review R1 returned `APPROVED_WITH_FOLLOW_UP` with two blocking P2 findings:

- **R1-P2-01** — `ValidateDefaultLocalCartesian` accepts self-consistent records that are not the canonical built-in default (review counterexamples E1–E5); it cannot support G1 identity mapping.
- **R1-P2-02** — the audit report's §3.4 recommended identity predicate is single-branch; a literal "fingerprint == canonical default" predicate fail-closes identity mapping for every geometry-bearing map, because geometry content forces a precision profile, and profiles are installed only by Profile Adoption, which re-identifies the definition.

This stage:

1. defines the **fix standard** for both findings as machine-checkable specifications (§2, §3);
2. amends the audit report §3.4/§6 as the audit-author follow-up required by the review;
3. upgrades the implementation taskbook to V0.5 with the dual-branch admission predicate (V0.4 is superseded by V0.5);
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
2. The profile can only come from Profile Adoption, which mints a **new immutable definition** — ID `adopted-profile-{mapId:N}-v{version}-{digest16}`, `DefinitionVersion = current + 1`, provenance schema `profile-adoption/v1` — and switches the Map binding in one transaction (`ProfileAdoptionValidator.cs:426-441,477-514`; `SqliteCoreDomainDatabase.SpatialReferences.cs:108-222`).
3. **Digest-to-persistence byte relationship (source-verified 2026-12-05, decisive for B7):** `BuildCandidate` mints `digest16 = CanonicalJson.Sha256Hex(provenance)[..16]` over the **hand-built `BuildProvenance` text** (`ProfileAdoptionValidator.cs:426-428`), but the adoption transaction persists the definition only after `SpatialReferenceRules.Create(candidate.CreateDefinition(...))` (`SqliteCoreDomainDatabase.SpatialReferences.cs:201`), and `Create` → `NormalizeAndValidate` → `CanonicalObject` (`SpatialReferenceDefinition.cs:173-227`; provenance replacement at `:214`, transform at `:218-227`) replaces `ProvenanceJson` with its **RFC 8785 canonical form** via `FieldManifestCanonicalizer.Canonicalize` (`FieldManifestCanonicalizer.cs:24-44`), which re-orders object keys. The entity mapper persists `validated.ProvenanceJson` (`SqliteCoreDomainDatabase.SpatialReferences.cs:316`). Therefore, under the current generation rule, **the digest input bytes are not persisted anywhere**: hashing either the raw persisted text or any normalized form of it cannot reproduce the ID digest for a genuine adoption record. Any read-side digest verification is vacuous until the generation rule itself is amended (§3.5); this supersedes the earlier claim in this document that the digest was minted from the persisted text.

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
| B5 | Frame preservation | the record's coordinate frame equals the canonical Local Cartesian frame field set of A3 (Kind `LocalCartesian`, unit `world-unit`, axis `XY`, dimension `2`, wrap `None`, null vertical reference, valid domain `"{}"`, parameters `{"origin":"map-local"}`). Rationale: the only authoritative frame in the current model is the canonical Local Cartesian default, and `ProfileAdoptionValidator.FindCoordinateFrameMismatch` (`ProfileAdoptionValidator.cs:179-195`), enforced in `BuildCandidate` and again in the adoption transaction, guarantees every one of those fields is preserved across each hop; equality with the canonical set is the exact, chain-independent expression of "Adoption preserved the original coordinate frame semantics" |
| B6 | Adoption ID rule | `definition.SpatialReferenceId` matches `adopted-profile-{mapId:N}-v{V}-{D}` **exactly**: `{mapId:N}` is the current MapId in GUID "N" format (32 lowercase hex, no dashes); `V` is the decimal rendering of the record's own `DefinitionVersion` (no leading zeros); `D` is 16 lowercase hex characters |
| B7 | Digest binding over persisted bytes | `D == SHA256(UTF8(P))[..16]` where **`P` is the provenance text exactly as delivered by the authoritative read chain** — hashed as-received, with **no parse/canonicalize/re-serialize step before hashing**. Byte-transparency of `P` to the persisted row bytes is guaranteed by §3.5 (write-side canonicalize-then-hash generation rule + read-side fixed-point identity) and proven per-record by the mandated integration test (§3.4, IB-01/IB-02). Verification MUST NOT hash any re-canonicalized, re-serialized or separately-fetched representation; evaluation of B7 occurs **after** B13 (persisted-canonicality) — a non-canonical `P` fails closed without any digest computation |
| B8 | Provenance schema | `P` parses as a JSON object whose `schema` member has JSON token kind String and equals `"profile-adoption/v1"` (ordinal string comparison); a record whose provenance cannot be parsed, whose root is not an object, or whose `schema` is not a JSON string is rejected |
| B9 | Provenance source binding | the parsed provenance's `source.mapId` member has JSON token kind String and equals `mapId.ToString("D")` (GUID "D" format, invariant lowercase) — the current MapId, matching `BuildProvenance` (`ProfileAdoptionValidator.cs:477-514`; `mapId` minted at `:481`, emitted at `:492`) |
| B10 | Fail-closed otherwise | any definition matching neither Branch A nor Branch B — including any record failing one or more checks of its candidate branch — yields **no identity mapping**: no conversion is permitted, `ProjectionDefinition.NotConfigured` is returned unchanged, and no `Configured(id, version)` identity may be synthesized |
| B11 | Adoption-generated profile identity pair (R2-P2-02) | `definition.PrecisionProfile.ProfileId == $"profile-{mapId:N}-v{definition.DefinitionVersion}"` (ordinal) **and** `definition.PrecisionProfile.Version == definition.DefinitionVersion` — the exact identity pair minted by `BuildCandidate` (`ProfileAdoptionValidator.cs:425-429,448-458`: `version = DefinitionVersion + 1` at `:425`, `profileId = $"profile-{facts.MapId:N}-v{version}"` at `:429`, `ProfileId = profileId`/`Version = version` at `:450-451`). `NormalizeAndValidate` enforces neither equality today (it only requires identifier shape and `Version >= 1`, `SpatialReferenceDefinition.cs:193-194`), so both checks are required explicitly; an adoption-shaped record with an unrelated `ProfileId` or mismatched profile version is rejected |
| B12 | Generation-rule consistency and token types (R2-P2-02; F-1) | `derivation.decimalPlaces` MUST have JSON token kind Number and its raw token spelling MUST be a canonical nonnegative base-10 integer (ASCII digits only; no sign, leading zero except the single digit `0`, decimal point or exponent) within Int32 range; it is never accepted by coercing a JSON string such as `"28"` to a number. `PrecisionProfile.NumericRepresentation` MUST equal `"decimal-fixed/{N}"` where `N` is that parsed integer, and `derivation.numericRepresentation` MUST have JSON token kind String and equal the same value ordinally. `derivation.roundingMode`, `derivation.t`, `derivation.maximumAbsoluteQuantizationError`, and `source.s.value` MUST each be JSON String and ordinal-equal their generated values. No value conversion may erase token kind or lexical spelling before validation. Source basis: `ProfileAdoptionValidator.cs:448-458,477-514` |
| B13 | Persisted-canonicality and encoding integrity (R2-P2-01) | evaluated **before** B7, on the as-received text `P`: (a) `FieldManifestCanonicalizer.Canonicalize(P) == P` (ordinal) — `P` is already in the exact RFC 8785 canonical form the Domain persists, so read delivery is byte-transparent and any storage-form tampering (whitespace, key reordering, re-serialization) fails closed **without** a digest computation; (b) `P` is strict ASCII (every genuine `BuildProvenance` output is ASCII: fixed ASCII template, GUID "D"/hex, `ExactDecimalText.Format` digits/sign/dot), which makes UTF-8 string→bytes re-encoding byte-identical to the stored TEXT column; a non-ASCII `P` is not a Domain-v1 document and fails closed. Canonicalizer pinned for this check: `FieldManifestCanonicalizer` — the same canonicalizer that produced the persisted form (`NormalizeAndValidate` → `CanonicalObject`) |
| B14 | Exact structural member sets and object token kinds (R3-P2-01; F-1) | root and every nested structural node (`source`, `source.extent`, `source.s`, `derivation`, `gateM`) MUST have JSON token kind Object; arrays, scalars and null reject at B14. Exact member sets: root `{schema, source, derivation, gateM}`; `$.source` `{mapId, extentRevisionId, extent, s}`; `$.source.extent` `{minX, minY, maxX, maxY}`; `$.source.s` `{value, source}`; `$.derivation` `{ruleId, t, maximumAbsoluteQuantizationError, roundingMode, decimalPlaces, numericRepresentation}`; `$.gateM` `{m, uNumerator, uDenominator, multiplier, comparison, result}`. A missing, duplicate or unknown member at any level rejects — the read-side mirror of generation-side `RequireObject` (`ProfileAdoptionValidator.cs:624-654`) |
| B15 | Canonical revision GUID and token kind (R3-P2-01; F-1) | `source.extentRevisionId` MUST have JSON token kind String; `Guid.TryParseExact(text, "D")` succeeds and `value.ToString("D")` equals the text ordinally — exact generation-side `RequireGuid` (`ProfileAdoptionValidator.cs:678-687`). Cross-field equality to the transaction-reread active revision is not re-derived at read time (§3.3) |
| B16 | Canonical extent and gate-M decimal text and token kinds (R3-P2-01; F-1) | each of `source.extent.minX/minY/maxX/maxY` and `gateM.m` MUST have JSON token kind String and be canonical invariant fixed-point decimal text: `ExactDecimalText.Parse(text)` succeeds and `ExactDecimalText.Format(Parse(text)) == text` ordinally, mirroring generation-side `RequireDecimal` (`ProfileAdoptionValidator.cs:689-712`). Underlying authoritative facts are not re-derived at read time (§3.3) |
| B17 | Fixed generation tokens and token kinds (R3-P2-01; F-1) | every listed token MUST have JSON token kind String and match ordinally: `source.s.source == "user_input"` (`:499`; constant `SourceUserInput` `:133`), `derivation.ruleId == "local-cartesian-l0/v1"` (`:501`; constant `RuleId` `:132`), `gateM.uNumerator == "1"` (`:509`), `uDenominator == "9007199254740992"` (`:510`), `multiplier == "10"` (`:511`), `comparison == "greater_than_or_equal"` (`:512`), `result == "accepted"` (`:513`). `schema` is String under B8; `roundingMode`/`numericRepresentation` are String under B12; `decimalPlaces` is canonical JSON Number under B12 |

**Evaluation order (normative, for exact negative-test attribution):** B1 → B2 → B3 → B4 → B5 → B6 (ID pattern) → B8 (parse + schema) → B14 (exact member sets) → B9 → B11 → B12 → B15 (revision GUID form) → B16 (extent/`gateM.m` decimal canonicality) → B17 (fixed tokens) → B13 (canonicality/ASCII; fail closed before any hashing) → B7 (digest) → B10 (fail-closed catch-all). Each negative fixture asserts the first check it trips.

### 3.3 What Branch B proves — and what it does not (boundary statement, binding language for G1 docs)

Branch B is **structural self-authentication**: the ID-embedded digest binds the identity to the exact persisted provenance content (B6+B7+B13), the schema and source binding restrict what that provenance can say (B8+B9), the frame/capability/profile checks restrict what kind of definition can carry it (B2–B5), the profile identity pair plus generation-rule consistency group (B11+B12) bind the profile, provenance and identity into the shape the sole authorized adoption path mints, and the structural generation contract (B14–B17, R3-P2-01) makes "exact generated shape" concrete: the provenance document must carry exactly the members, GUID/decimal spellings and fixed tokens that `BuildProvenance` emits — no additional, missing, duplicated or altered members. A record that passes B1–B17 is a well-formed Profile Adoption descendant in the exact generated shape — not merely an adoption-shaped ID with internally consistent provenance (R2-P2-02: that alone is insufficient), and not merely a canonical document with a re-minted digest (R3-P2-01: neither suffices without the full generated shape).

These checks establish **generated-shape consistency and structural self-authentication** — nothing more. Branch B does **not** re-derive the adoption inputs (extent facts, S, T/Q/M gates) and therefore does not re-prove that the derivation values were legitimately computed; B15/B16 deliberately pin only the *form* of `source.extentRevisionId` and the extent/`gateM.m` decimals, not their agreement with the project's authoritative rows. That legitimacy is established once, at adoption time, by the Domain adoption transaction (`ProfileAdoptionValidator.ValidateProvenance` → transactional insert + binding switch), and is preserved afterwards by definition immutability (insert-only identity uniqueness; no update path). A hypothetical fabrication that re-mints the digest over altered content and reproduces every B1–B17-consistent field — including the exact generated shape — remains outside the detection power of any read-side predicate — the checks raise the fabrication bar but cannot substitute for the Domain adoption authority — and the boundary must be stated verbatim in G1 documentation; it must not claim more than structural authenticity.

### 3.4 Branch B negative test requirements (R1-P2-02, extended by R2-P2-02 and R3-P2-01)

The task, the reviews and the technical audits require the following rejection classes — NB-01…NB-18 from R1-P2-02/R2-P2-02, NB-19…NB-27 from R3-P2-01 (structural generation contract), and NB-28 for F-1 token-kind/lexical enforcement. Each must have at least one deterministic fixture that is **rejected**:

| ID | Rejection class | Fixture sketch | Checks tripped |
|---|---|---|---|
| NB-01 | wrong digest | genuine-shaped record whose ID digest differs by one hex char from `SHA256(UTF8(P))[..16]` over the as-received text; the ID still satisfies B6's exact shape | B7 (B6 passes) |
| NB-02 | storage-form tampering — non-canonical persisted provenance | genuine record's provenance text re-serialized with whitespace and/or key-order changes (content-preserving), persisted/seeded as the row text | B13 (canonicality — fail closed **before** digest; content is unchanged, so this class is distinguished from NB-01 by the tripped check) |
| NB-03 | wrong MapId in provenance | `source.mapId` = another Map's "D" string | B9 |
| NB-04 | wrong MapId in identity | ID embeds another Map's "N" string | B6 |
| NB-05 | wrong version — regressed | `DefinitionVersion = 1` carrying an adoption ID (adoption never produces v1) | B3 |
| NB-06 | wrong version — ID/record mismatch | ID embeds `v{V-1}` or `v{V+1}` while the record's version is `V` | B6 |
| NB-07 | illegal provenance schema | `schema = "profile-adoption/v2"`, foreign schema value, or missing `schema` member | B8 |
| NB-08 | tampered measurement capabilities | capabilities `{"area":true}` or any non-empty document | B4 |
| NB-09 | fabricated descendant — stale digest | hand-built "adopted" record whose provenance satisfies B8/B9/B12/B14–B17 and B13 (canonical, schema-valid, exact-shape and profile-consistent), but whose ID digest alone is stale; all earlier checks pass so B7 is the first failure | B7 |
| NB-10 | fabricated descendant — mixed state | adoption-shaped ID with `PrecisionProfile == null` | B2 |
| NB-11 | fabricated descendant — re-minted digest, tampered frame | provenance altered and ID digest re-minted to match, but a frame field (e.g. `AxisOrder=YX`) deviates from the canonical frame set | B5 |
| NB-12 | frame-preservation violation | each frame field of A3 deviated individually from the canonical set | B5 |
| NB-13 | unparseable provenance | provenance text that is not valid JSON | B8 |
| NB-14 | fabricated profile identity — unrelated ProfileId (R2-P2-02) | otherwise self-consistent adoption-shaped record with `ProfileId = "profile-{mapId:N}-v99"` or a foreign-format ID | B11 |
| NB-15 | fabricated profile identity — profile version mismatch (R2-P2-02) | `PrecisionProfile.Version = V-1` or `V+1` while `DefinitionVersion = V` | B11 |
| NB-16 | generation-rule inconsistency (R2-P2-02) | for each B12 clause: `NumericRepresentation` not `decimal-fixed/{decimalPlaces}`; `derivation.roundingMode` ≠ `ToEven` / profile `RoundingMode` ≠ ToEven; `derivation.t` / `maximumAbsoluteQuantizationError` / `source.s.value` disagreeing with the profile's T/Q/S under `ExactDecimalText.Format` | B12 |
| NB-17 | missing provenance | null/empty/whitespace `ProvenanceJson` on an otherwise adoption-shaped record | B8 (parse + schema fails before provenance-dependent checks or hashing) |
| NB-18 | fabricated-but-internally-consistent descendant violating the profile identity pair (R2-P2-02) | fabricated record with re-minted digest and fully consistent provenance/profile content, but the profile identity pair of B11 violated | B11 (the class the pre-R2 B2/B3-only rule admitted) |
| NB-19 | unknown provenance member (R3-P2-01) | genuine provenance document with one extra root member (e.g. `"note":"x"`); sub-fixtures add one unknown member at each nested object level (`$.source`, `$.source.extent`, `$.source.s`, `$.derivation`, `$.gateM`) | B14 |
| NB-20 | missing provenance member (R3-P2-01) | genuine canonical document with one required member removed at each object level (e.g. `$.derivation.ruleId`, `$.source.extent.maxY`, `$.gateM.result`); B14 runs immediately after B8 and rejects every missing member before any field-level check dereferences it | B14 |
| NB-21 | duplicate provenance member (R3-P2-01) | one member duplicated at a level (e.g. two `"m"` members in `$.gateM`; duplicate `schema` at root) — parses as JSON but violates the exact member-set rule, mirroring the generation-side duplicate-key rejection | B14 |
| NB-22 | malformed revision GUID (R3-P2-01) | `source.extentRevisionId` uppercased ("D"-form casing violated), dashed "B"-form spelling, or a non-GUID string | B15 |
| NB-23 | non-canonical extent decimal (R3-P2-01) | one extent member re-spelled (`"1.50"` trailing zero, `"+1.5"`, `"1e2"`, leading zeros), replayed per member; the text remains canonical JSON (decimals are JSON strings, invisible to B13's canonicalization), so only B16 catches it | B16 |
| NB-24 | non-canonical gate-M decimal (R3-P2-01) | `gateM.m` re-spelled non-canonically as in NB-23 | B16 |
| NB-25 | changed source token (R3-P2-01) | `source.s.source = "derived"` (any value other than `"user_input"`) | B17 |
| NB-26 | changed rule ID (R3-P2-01) | `derivation.ruleId = "local-cartesian-l0/v2"` (any value other than `"local-cartesian-l0/v1"`) | B17 |
| NB-27 | altered gate-M constants (R3-P2-01) | each `gateM` token changed individually, one sub-fixture per token: `uNumerator = "2"`, `uDenominator = "4503599627370496"`, `multiplier = "100"`, `comparison = "greater_than"`, `result = "rejected"` | B17 |
| NB-28 | provenance JSON token-kind / lexical-spelling mismatch (F-1) | parameterized over every string-valued member pinned by B8/B9/B12/B15/B16/B17: replace its JSON String token with JSON Number and assert rejection at its owning check; include representative Boolean/null/object/array substitutions. Replace `derivation.decimalPlaces` numeric token `28` with JSON string `"28"` and assert B12 rejects without coercion; reject Number spellings `28.0`, `2.8e1`, negative values including `-0`, and Int32 overflow at B12; positive controls retain all genuine string tokens and accept numeric `decimalPlaces: 28` | B8/B9/B12/B14/B15/B16/B17 as applicable; B12 first fails for decimalPlaces string/lexical variants |

Required positive controls:

- **IB-01 (mandatory integration control — R2-P2-01):** a record produced by the **real adoption path** (`ProfileAdoptionValidator.ValidateProvenance` → `AdoptMapSpatialReference` transaction on a real SQLite fixture) is read back through the **actual authoritative chain** (`FindSpatialReferenceDefinition` / `SpatialReferenceService.FindDefinition`) and **accepted by the full Branch B check order (B1–B17)** with the digest verified over the as-received text; the test independently reads the raw SQLite `provenance_json` TEXT column and proves the as-received text is **byte-identical** to the persisted bytes. Hand-built records are admissible only as negative fixtures; at least one positive control must come from the real path (R2-P2-01 test requirement 5). IB-01 doubles as the R3-P2-01 positive control: the genuine record passes B14–B17 (the exact generated shape) by construction.
- **IB-02 (generation-rule proof — R2-P2-01):** the test proves the digest is computed over the persisted canonical text, not over any pre-normalization or re-canonicalized representation — e.g., asserting `digest == SHA256(UTF8(rawColumnText))[..16]` and `FieldManifestCanonicalizer.Canonicalize(rawColumnText) == rawColumnText` on the same fixture.
- The genuine v2 adoption output shape **accepted**; a genuine two-hop chain (v3, frame/capabilities invariant held) **accepted**; a Branch A record must be **rejected by Branch B** and admitted by Branch A, and vice versa (mutual exclusion); a `NotConfigured`-producing record (fails both branches) produces no identity mapping and raises no synthesized identity.

**Generation-rule transition (binding):** records created under the **pre-amendment** generation rule (digest over the hand-built pre-canonicalization text) can never satisfy B7 and fail closed by design. The project is unreleased with no production data (plan.md §2.3): no dual-rule compatibility support is added; disposable development/test databases are re-created or re-adopted after the sub-gate implements the amended rule, and fixtures minted under the old rule are updated in the same slice.

### 3.5 Authoritative read path and digest byte-transparency (R2-P2-01 design)

#### 3.5.1 The design decision

The R2 audit offered two shapes: (i) a validated read value carrying both the normalized definition **and** the raw persisted provenance text, or (ii) adjusting the authoritative read boundary so validation does not discard the original value. This standard adopts **shape (ii), strengthened at the generation side**: the adoption generation rule is amended to **canonicalize-then-hash**, and read-side delivery is proven byte-transparent, so no separate raw-byte carrier is needed.

**Amended generation rule (normative for the predicate sub-gate implementation; docs-only now):** `BuildCandidate` computes

```
digest16 = SHA256( UTF8( FieldManifestCanonicalizer.Canonicalize(provenance) ) )[..16]
```

i.e., hash **exactly the text that will be persisted** (the RFC 8785 canonical form that `SpatialReferenceRules.Create` → `CanonicalObject` writes — idempotent on already-canonical input). One-line change in `ProfileAdoptionValidator` (:427) using two existing Domain functions; no schema, port or infrastructure change. After the amendment: **digest input ≡ persisted row bytes**, by construction.

**Read-side byte-transparency (provable from existing source):** the authoritative read (`FindSpatialReferenceDefinition` → `MapSpatialReference` → `SpatialReferenceRules.Validate`, `SqliteCoreDomainDatabase.SpatialReferences.cs:14-20,239-285`; `SpatialReferenceServices.cs:37-41`) re-canonicalizes `ProvenanceJson` via `CanonicalObject`. For every genuine row this is the **identity transform**: the persisted text is already RFC 8785 canonical (both under the pre-amendment rule, `:201`, and the amended rule), and canonicalization of a canonical form is that form (fixed-point property of a deterministic canonicalizer). Hence `Validate` does **not** alter the persisted bytes of any genuine record, and the text the predicate receives from the validated record **is** the raw persisted text. R2's harm scenario — "hashing the normalized string silently" — is excluded structurally: normalization is byte-preserving for genuine rows, and B13 rejects any non-canonical delivery outright, so B7 only ever hashes proven-identical bytes. This is not an assumption: **IB-01/IB-02 prove it per-record** against the raw SQLite column.

#### 3.5.2 Full data flow (DB → predicate)

1. **SQLite row:** `CoreSpatialReferenceEntity.ProvenanceJson` TEXT column holds the canonical adoption provenance text (written by the adoption transaction; never updated — insert-only identity uniqueness).
2. **Persistence read:** `FindSpatialReferenceDefinition(projectId, spatialReferenceId)` reads the entity (EF, `AsNoTracking`) and maps it via `MapSpatialReference` (`:239-285`): column → record, then `SpatialReferenceRules.Validate` (`:283`) — self-fingerprint check; a broken fingerprint throws `CoreDomainDataException` at this boundary and the record never reaches the predicate (fail-closed path 1).
3. **Domain service:** `SpatialReferenceService.FindDefinition` (`SpatialReferenceServices.cs:37-41`) validates again (idempotent) and returns the validated record; `ReadMapSceneProjectionSourceUseCase` (`:44-57`) resolves the **bound** definition by the Map's binding, re-checks ProjectId/ID, and constructs `SpatialReferenceDefinitionIdentity` from version+fingerprint (fail-closed paths 2–3: missing definition/binding → exception; ProjectId/ID mismatch → exception).
4. **G1 admission predicate:** consumes the validated record plus the read context `(projectId, mapId)`; Branch B evaluates **B7 over `record.ProvenanceJson` as-received** — the byte-identical persisted text per §3.5.1 — after B14–B17 have validated the generated structural contract and B13 has verified canonicality and ASCII confinement (fail-closed paths 4–7: structural mismatch, non-canonical or non-ASCII delivery → reject without hashing).
5. **No second read, no parallel channel:** the predicate takes no separate raw-provenance fetch; any additional read would be redundant under the fixed-point identity and would create a second authority surface.

**Fail-closed enumeration (R2-P2-01 requirement, extended by R3-P2-01 and F-1):** raw bytes unobtainable — missing row or null/empty column → no admission; failed fingerprint validation throws at the authoritative read boundary. For a present record, checks fail closed in normative order: B8 parse/schema and `schema` String token kind; B14 exact member sets and JSON Object token kinds; B9 `source.mapId` String/binding; B11 profile identity pair; B12 profile/provenance consistency and `decimalPlaces` Number token kind, canonical lexical form and Int32 range; B15 revision GUID String/canonical D-form; B16 extent and `gateM.m` String/canonical decimal form; B17 fixed-token String kinds and values; B13 persisted canonicality/ASCII; B7 digest over as-received persisted bytes; B10 catch-all. Any failure yields no identity mapping, leaves `NotConfigured` unchanged and synthesizes no `Configured` identity.

#### 3.5.3 Rejected alternatives (with source-based reasons)

1. **Dual-carrier raw read alone (R2 example shape (i), generation unchanged):** rejected as insufficient — the digest input (hand-built `BuildProvenance` text, `:426-428`) is **not persisted anywhere** (`Create` normalizes before the entity is written, `:201,316`), so the carrier would faithfully transmit bytes that cannot verify anything; every genuine record would still fail B7. It also adds a new port/carrier surface the fixed-point identity makes unnecessary once generation is corrected.
2. **Rebuild the hand-built text from persisted content by re-templating:** rejected — it would duplicate `BuildProvenance` at a second site (a second adoption authority, forbidden by Taskbook V0.4 (superseded by V0.5) §3.13) and couple the verifier to the template byte-for-byte.
3. **Persist the hand-built text verbatim (skip canonicalization for provenance):** rejected — `NormalizeAndValidate` unconditionally canonicalizes **all four** JSON fields (`SpatialReferenceDefinition.cs:209-215`); bypassing it for one field breaks the uniform validated-record invariant, and every subsequent `Validate` on the read path would re-normalize and discard the raw bytes again — reintroducing the very gap, at more call sites.
4. **Hash via a different canonicalizer at verification:** rejected — the canonicality check and generation hash pin `FieldManifestCanonicalizer` (the exact transform that produces the persisted form); mixing canonicalizers is unnecessary and invites divergence.

## 4. Cross-reference matrix — findings → fix standard → amended documents → verification

| Finding | Fix standard | Amended document(s) | Independent verification condition (summary; full list in §7) |
|---|---|---|---|
| R1-P2-01 | §2 (Branch A predicate A1–A10; self-integrity vs canonical-identity distinction; E1–E5 mapping; NA-01…08 negative tests) | G0 audit report §3.4 + §6 (amendment blocks); Taskbook V0.5 §2.1 + §5 G1 + §6 (V0.4 superseded) test matrix | strengthened validator + negative tests implemented at the G1 predicate sub-gate and independently re-verified |
| R1-P2-02 | §3 (dual-branch predicate; Branch B checks B1–B9 + B11–B17, fail-closed B10, evaluation order normative; boundary statement; NB-01…NB-28 negative tests + IB-01/IB-02 integration controls; §3.5 byte-transparency design) | G0 audit report §3.4 + §6 (amendment blocks); Taskbook V0.5 §2.1 + §5 G1 + §6 (V0.4 superseded) test matrix | dual-branch predicate, amended generation rule and negative/integration tests implemented at the G1 predicate sub-gate and independently re-verified |
| R2-P2-01 (raw provenance bytes) | §3.5 (canonicalize-then-hash generation rule; read-side fixed-point byte-transparency; data flow; fail-closed enumeration; rejected alternatives) + §3.2 B7/B13 | CLOSURE-01 §3.5; Taskbook V0.5 §2.1 (B7/B13) + §5 G1 sub-gate + §6 (V0.4 superseded); disposition record | amended generation rule + B13 + IB-01/IB-02 implemented and independently re-verified (genuine record through the real read chain accepted; digest proven over persisted bytes) |
| R2-P2-02 (profile identity pair) | §3.2 B11/B12 + §3.3 boundary extension | CLOSURE-01 §3.2/§3.3; Taskbook V0.5 §2.1 + §6 (V0.4 superseded); disposition record | B11/B12 + NB-14…NB-18 implemented and independently re-verified |
| R3-P2-01 (provenance structural generation contract) | §3.2 B14–B17 + extended evaluation order + §3.3 boundary restatement; §3.4 NB-19…NB-27 | CLOSURE-01 §3.2/§3.3/§3.4; Taskbook V0.5 §2.1 + §5 G1 + §6 (V0.4 superseded); audit report §6 amendment block; disposition record; plan.md §10.48.2 | B14–B17 + NB-19…NB-27 implemented at the G1 predicate sub-gate and independently re-verified; genuine one-hop/two-hop positive controls retained |
| R2-P3-01 (PR lifecycle statements) | §6.2a integration order; corrected provenance/timeline in all five documents | CLOSURE-01 §6; audit report provenance note; disposition record; plan.md §10.48; PR #94 body | corrected statements match GitHub state at revision time; #93 closed as superseded only after this revision is reviewed and integrated |
| R1-P3-01 (helper takes no ProjectId) | absorbed into A1 | audit report §3.4 amendment; Taskbook V0.5 §2.1 (V0.4 superseded) | A1 present in the implemented predicate |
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
| Branch B positive | genuine adoption v2 shape accepted; two-hop v3 chain accepted; mutual exclusion vs Branch A proven both directions; **IB-01**: genuine record through the real `AdoptMapSpatialReference` → authoritative read chain accepted, as-received provenance text proven byte-identical to the raw SQLite column; **IB-02**: digest proven over persisted canonical bytes (`SHA256(UTF8(raw))[..16]` matches the ID; `Canonicalize(raw) == raw`) |
| Branch B negative | NB-01…NB-28 all rejected, each with the specific tripped check asserted per the normative evaluation order |
| Provenance structural generation contract (R3-P2-01) | B14–B17 negative classes NB-19…NB-27 (unknown/missing/duplicate members; malformed revision GUID; non-canonical extent/`gateM.m` decimals; altered `s.source`, `ruleId`, each `gateM` token) each asserting the tripped check; genuine one-hop/two-hop adoption positive controls retained and passing under the extended order |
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

This stage specifies; it does not implement. Taskbook V0.5 (§5 G1; V0.4 is superseded) makes the following a **mandatory first sub-gate of G1**, before any coordinate-type or adapter code is written:

1. strengthen `ValidateDefaultLocalCartesian` (A2–A9, with project context per A1) and add NA-01…NA-08 + positive controls;
2. amend the adoption generation rule to canonicalize-then-hash (§3.5.1, `ProfileAdoptionValidator` :427) and update adoption fixtures accordingly;
3. implement the dual-branch admission predicate (A1–A10 / B1–B17, fail-closed B10, normative evaluation order) and add NB-01…NB-28 + IB-01/IB-02 integration controls;
4. all of the above must pass Windows Debug/Release CI and independent re-verification **before** the G1 identity adapter consumes the predicate, and before G1 is declared passed.

Only the independent re-verification of that implemented slice closes R1-P2-01 and R1-P2-02 (§7).

## 6. Document consistency check results

Checks performed on this change (docs-only branch `docs/pra-03-g0-p2-closure`, base `master` @ `4c3b10ff21f2327730bfbd60d75e96998694ecbc`):

1. **Reviewer-authored evidence untouched:** `docs/map-engine/PRA-03-G0-INDEPENDENT-SOURCE-REVIEW-R1.md` is byte-identical to `origin/master` @ `4c3b10ff21f2327730bfbd60d75e96998694ecbc` (verified: `git diff 4c3b10ff -- <path>` empty). Taskbook V0.1/V0.2/V0.3, the taskbook review reports and the V0.1 disposition record are likewise untouched; V0.3 is superseded by a new V0.4 file, not edited.
2. **Audit report provenance (corrected 2026-12-05 per R2-P3-01; GitHub state re-verified 2026-12-05 in the R3 revision):** the amended `PRA-03-G0-SOURCE-AUDIT-2026-12-04.md` enters the repository through this branch. GitHub-verified facts (re-checked at revision time: PR #91 CLOSED unmerged, closedAt 2026-12-04T13:05:50Z, head `bdc89f85`; PR #93 was OPEN/Draft at the time of the original audit snapshot (createdAt 2026-12-04T13:04:59Z) and was subsequently CLOSED unmerged as superseded, head `1398c459`; PR #94 OPEN/Draft, createdAt 2026-12-04T13:11:20Z; `master` still at `4c3b10ff`): PR #91 (created 2026-12-04T12:24:52Z, head `eeba5d85` — the R1-reviewed report) was **CLOSED unmerged at 2026-12-04T13:05:50Z**, i.e. **before** PR #94 was created (2026-12-04T13:11:20Z). The audit branch tip later moved to `bdc89f85` with three additional documentation-only commits (`ce2df170`/`35d24e6f`/`bdc89f85`, authored 2026-12-04 21:04+0800) that are **unintegrated** on the closed branch and superseded by this revision. The original audited text is preserved in this branch's copy and every amendment is an explicitly dated, marked block; the R1 review's reviewed object (`eeba5d85`) remains identifiable.
3. **Cross-references:** finding IDs (R1-P2-01, R1-P2-02, R2-P2-01, R2-P2-02, R2-P3-01, R3-P2-01, R1-P3-01, R1-P3-02, G0-P2-01, G0-P3-01/02/03), branch names, file paths, SHA references, canonical string literals and GUID formats were cross-checked for identical spelling across this document, the audit report amendments, the disposition record, Taskbook V0.4 (superseded by V0.5) and the plan.md addendum.
4. **Gate statements agree:** all four documents state the same gate condition — G0 = `APPROVED_WITH_FOLLOW_UP`; G1 = `NO-GO` until both P2 findings are independently confirmed closed; this change is not a production implementation authorization.
5. **No production scope:** `git diff origin/master --stat` touches only `plan.md` and `docs/map-engine/` documents; no source, test, schema, migration or configuration file is modified.
6. **Source-fact audit (re-verified 2026-12-05, extended by the R3 revision):** every line reference in §2–§3 and §3.5 (`SpatialReferenceDefinition.cs:89-127,163-171,193-194,209-227,245-272,264-267`; `ProfileAdoptionValidator.cs:132-139,179-195,425-429,448-458,477-514,516-622,624-654,678-687,689-712`; `CanonicalJson.cs:54-72,86`; `FieldManifestCanonicalizer.cs:24-44`; `SpatialReferenceServices.cs:37-41`; `ReadMapSceneProjectionSourceUseCase.cs:37-57,92-96,132-133,249`; `SqliteCoreDomainDatabase.cs:231-233`; `SqliteCoreDomainDatabase.SpatialReferences.cs:14-20,108-222,201,239-285,283,316`) was re-verified against the current `master` tree during this revision, including the write-side generation/persistence chain, the generation-side structural validators mirrored by B14–B17, and the read-side normalization behavior. The R3 pass also corrected imprecise line citations left by the R2 revision (listed in §0.1). No claim rests on the old audit text alone.
7. **Competing-version disposition (R2-P3-01):** PR #93 (`pra-03-g0-p2-closure-01` @ `1398c459`, CLOSED unmerged as superseded) carried overlapping but non-identical closure documents: its own audit-report addendum (+49/−0 lines vs the R1-reviewed `eeba5d85` original), its own Taskbook V0.4 (superseded by V0.5) variant (294 lines) and a plan.md §10.49 record; it does not carry the CLOSURE-01 design standard or per-finding verification conditions, and its Branch B wording shares both R2-P2 specification gaps.

### 6.2a Integration order for the competing closure versions (binding, R2-P3-01)

Exactly **one** closure version may integrate. This PR #94 revision is the **selected normative continuation**: it is the only version carrying the complete CLOSURE-01 design standard (per-branch check lists, NA/NB matrices, integration controls, per-finding verification conditions) and the only one revised for the R2-P2-01/P2-02 corrections. Therefore:

1. PR #93 is already **CLOSED unmerged as superseded**; it must not be merged or reopened as an integration candidate. Its closure is recorded in §0.2/§10.50.
2. PR #91 remains CLOSED/unmerged; its branch-tip addendum commits are unintegrated parallel documentation, superseded by this revision; the branch is not a vehicle for further closure work.
3. The merged reviewer-authored evidence (R1 review report via PR #92; the R2 audit note on PR #94) is preserved untouched in both orders.

## 7. Gate statement and per-finding independent verification conditions

**G0 = APPROVED_WITH_FOLLOW_UP (unchanged). G1 = NO-GO.** This document defines closure standards; it does not close the findings and does not authorize production implementation. PR containing this change must be marked `READY_FOR_INDEPENDENT_REVIEW`.

The G1 blocking condition from the R1 review is satisfied only when an independent reviewer confirms, **separately for each finding**:

**R1-P2-01 confirmed closed iff:**
1. the normative documents (audit §3.4/§6 amendments; Taskbook V0.5, superseding V0.4) require the Branch A predicate A1–A9 plus the Project/binding context, and explicitly distinguish fingerprint self-integrity from canonical-default identity;
2. the strengthened validator implementation and NA-01…NA-08 + positive controls exist, pass on Windows Debug/Release CI at the reviewed exact HEAD, and each negative fixture asserts the specific tripped check;
3. `NotConfigured` semantics and reviewer-authored evidence are untouched;
4. the E1–E4 classes are reproducible as automated rejections; the E5/E6/E7 semantics match §2.2.

**R1-P2-02 confirmed closed iff:**
1. the normative documents define exactly two admission branches with the B1–B9 checks, the profile identity pair (B11), the generation-rule consistency group (B12), persisted-canonicality (B13), the structural generation contract (B14–B17), the fail-closed rule (B10) and the normative evaluation order, plus the §3.3 boundary statement (structural authenticity, not derivation legitimacy);
2. the dual-branch predicate implementation, the amended generation rule (§3.5.1) and NB-01…NB-28 + IB-01/IB-02 exist, pass on Windows Debug/Release CI at the reviewed exact HEAD, and mutual exclusion between branches is proven;
3. literal single-branch wording ("fingerprint == canonical default" as the sole test) no longer exists in any normative G1 text;
4. `ProjectionDefinition.NotConfigured` semantics are unchanged and no synthesized `Configured` identity is possible.

**R2-P2-01 confirmed closed iff:** the §3.5 design is adopted verbatim in the implementation — the amended canonicalize-then-hash generation rule; B7 hashing only the as-received, B13-verified text; the IB-01/IB-02 integration proofs (genuine record through the real authoritative read chain accepted; as-received text byte-identical to the raw SQLite column; digest computed over persisted canonical bytes); and the fail-closed enumeration of §3.5.2 — with no separate raw-byte carrier, no second adoption authority, and no hashing of any re-canonicalized representation.

**R2-P2-02 confirmed closed iff:** B11 and B12 are implemented exactly as specified (source-cited), NB-14…NB-18 reject each violation class with the specific tripped check asserted, a genuine adoption positive control passes, and the §3.3 boundary statement (structural authenticity, not derivation legitimacy; fully self-consistent fabrication undetectable at read side) is retained verbatim in G1 documentation.

**R3-P2-01 confirmed closed iff:** B14–B17 are implemented exactly as specified — exact member sets at every provenance document level (missing/duplicate/unknown rejected), canonical D-form `source.extentRevisionId`, canonical exact-decimal extent/`gateM.m` text, and the fixed generation tokens (`user_input`, `local-cartesian-l0/v1`, the five `gateM` constants) — NB-19…NB-27 reject each violation class with the tripped check asserted under the normative evaluation order, the genuine one-hop/two-hop adoption positive controls still pass, and the §3.3 boundary statement is retained verbatim: the checks establish generated-shape consistency and structural self-authentication, not that extent/S/T/Q/M were legitimately derived, and a fully self-consistent fabrication reproducing every generated-shape invariant remains outside read-side detection.

**R2-P3-01 confirmed closed iff:** all five documents state the GitHub-verified PR timeline (§6 item 2), acknowledge PR #93 as the competing superseded draft, define the §6.2a integration order (one version integrates; #93 closed as superseded after review/integration; #91 stays closed), and no reviewer-authored evidence is modified.

Until all confirmations exist, G1 remains blocked; G0-P3-01/02/03 retain their original non-blocking timing.
