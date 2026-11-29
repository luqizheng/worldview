# FOUNDATION-01C Geometry Asset Publication — Implementation Report v0.1

- Date: 2026-11-29 (FOUNDATION-01C-R1, R2, R2.1 inserted after independent review; §20 records R2.2; §21 records CLOSURE-R1)
- Status: implementation complete; R1, R2, R2.1, R2.2 and CLOSURE-R1 remediation complete; awaiting independent re-review
- Scope: FOUNDATION-01C only
- Contract: `docs/architecture/FOUNDATION-01C-geometry-asset-publication-design-v0.1.md`
- Design source: PR #55, merge commit `2b80132ed4129e2165d4ade21ecfedabda4a7cf6`

This report records implementation facts. The final PR head SHA and PR URL are supplied in the delivery response and PR metadata because this document is committed as part of that same head.

## 1. Master baseline SHA

`2b80132ed4129e2165d4ade21ecfedabda4a7cf6`

## 2. PR #55 merge SHA

`2b80132ed4129e2165d4ade21ecfedabda4a7cf6`

## 3. Implementation branch

`foundation-01c-geometry-asset-publication`

## 4. Final HEAD SHA

See the final PR head / delivery response. No files are committed directly to `master`.

## 5. PR URL and status

Draft PR created from the implementation branch into `master`; exact URL and current status are in the delivery response. The PR is not merged.

## 6. plan.md version and status

- Version: 2.3
- Phase 3 status: `FOUNDATION-01A COMPLETE; FOUNDATION-01B COMPLETE; FOUNDATION-01C IMPLEMENTATION COMPLETE / R2.1 IMPLEMENTED / READY FOR INDEPENDENT RE-REVIEW`
- None of R1, R2 or R2.1 marks FOUNDATION-01C `VERIFIED`, `ACCEPTED` or `COMPLETE`; the ledger still requires independent re-review and final PR head CI.

## 7. Modified files and purpose

### Domain

| File | Purpose |
|---|---|
| `WorldView/src/WorldView.Domain/Geometry/GeometryPublicationRules.cs` | New authority for required-roles-only projection, typed manifest parsing, precision gate, link projection, component no-reuse and fingerprint V2. |
| `WorldView/src/WorldView.Domain/Geometry/GeometryAssetEnvelope.cs` | Typed read of `coordinate_precision_profile_id`; R2: `ValidateAndDescribe` returns the facts the bytes actually declare, and only supported schema versions are accepted. R2.1: closed `axis_order` (`XY`/`YX`) and `unit` (`world-unit`) vocabularies are enforced and reported. |
| `WorldView/src/WorldView.Domain/Geometry/AssetEnvelopeValidation.cs` | R2: immutable evidence record, opaque `EnvelopeValidationProof`, the trusted `GeometryEnvelopeValidator` byte→facts generator, and `AssetEnvelopeValidationRules` publication authorization shared by Domain and SQLite. R2.1: `AxisOrder` and `Unit` are part of the record, the proof and the authorization rules. |
| `WorldView/src/WorldView.Domain/Objects/FirstSliceGeometryInsertionGate.cs` | R1: formal insertion boundary gate for POI/River/Landmass — Map registration, complete required geometry, SR precision profile, verified same-Project Asset and hash. R2: additionally requires persisted envelope evidence bound to the Asset content hash, family, dimension and precision profile. R2.1: the evidence's axis order and unit must equal the Map Spatial Reference's. |
| `WorldView/src/WorldView.Domain/Objects/ObjectCreationService.cs` | R1: calls the first-slice gate before any formal insertion plan is built. |
| `WorldView/src/WorldView.Domain/Objects/CanonicalJson.cs` | Explicit V1/V2 dispatch by persisted baseline schema version; V1 algorithm preserved. |
| `WorldView/src/WorldView.Domain/Objects/MapInitialStateService.cs` | New revision threshold V2, V2 empty snapshot, V2 child composition. |
| `WorldView/src/WorldView.Domain/Objects/MapInitialStateRevisions.cs` | Carries `BaselineSchemaVersion` in append plans. |
| `WorldView/src/WorldView.Domain/Objects/ObjectPlans.cs` | Carries `BaselineSchemaVersion` in object insertion plans. |

### Persistence

| File | Purpose |
|---|---|
| `WorldView/src/WorldView.Infrastructure/Persistence/CoreDomain/EfCore/CoreDomainAggregateEntities.cs` | New `CoreMapInitialStateRevisionAssetEntity`; R2: `CoreAssetEnvelopeValidationEntity`; R2.1: `axis_order` / `unit` columns. |
| `WorldView/src/WorldView.Infrastructure/Persistence/CoreDomain/EfCore/CoreDomainDbContext.cs` | New `MapInitialStateRevisionAssets` DbSet; R2: `AssetEnvelopeValidations` DbSet. |
| `WorldView/src/WorldView.Infrastructure/Persistence/CoreDomain/EfCore/CoreDomainV1AggregateModelConfiguration.cs` | Exact alternate key, table, role check, composite FKs, uniqueness and indexes for revision Asset links; R2: evidence table PK/FK/CHECKs/index; R2.1: `axis_order IN ('XY','YX')` and `unit = 'world-unit'` CHECKs. |
| `WorldView/src/WorldView.Infrastructure/Persistence/CoreDomain/EfCore/CoreDomainInitialSql.cs` | Raw SQLite DDL for the new table, indexes and immutability triggers; R2/R2.1: evidence DDL with axis-order/unit CHECKs and UPDATE/DELETE triggers. |
| `WorldView/src/WorldView.Infrastructure/Persistence/CoreDomain/EfCore/Migrations/20261128172603_CoreMapInitialStateRevisionAssets.cs` | Additive forward-only migration. |
| `WorldView/src/WorldView.Infrastructure/Persistence/CoreDomain/EfCore/Migrations/20261129014816_CoreAssetGeometryValidation.cs` | R2/R2.1 additive forward-only evidence migration (no backfill); the R2.1 columns are folded into it because the PR is unmerged. |
| `...Designer.cs` / `CoreDomainDbContextModelSnapshot.cs` | EF migration metadata updated. |
| `WorldView/src/WorldView.Infrastructure/Persistence/CoreDomain/SqliteCoreDomainDatabase.Objects.cs` | Transaction-time link derivation, no-reuse, revalidation, stored-set verification, read-path fail-closed projection; R2: in-transaction evidence re-read and the same publication rules. |
| `WorldView/src/WorldView.Infrastructure/Persistence/CoreDomain/SqliteCoreDomainDatabase.Assets.cs` | Revision-link-aware orphan scan; R2: evidence read, write-once recording with Asset re-read, and mapping/validation of persisted evidence. R2.1: axis order / unit are written, replayed-identically and validated on read. |

### Application

| File | Purpose |
|---|---|
| `WorldView/src/WorldView.Application/UseCases/AuthorFirstSliceGeometryUseCase.cs` | New one-step orchestration: validate Map/SR/precision/roles, validate the envelope before publishing, publish bytes, measure digest, register/resolve Core Asset, mark Verified, record envelope evidence, call Domain insertion. No direct SQL/Core table write. |
| `WorldView/src/WorldView.Application/UseCases/ValidateGeometryAssetEnvelopeUseCase.cs` | R2: the formal evidence generation flow for already-published Assets — read real bytes outside any transaction, verify hash/length, mark Verified, validate the envelope, persist evidence. R2.1: the result also reports the axis order and unit read from the bytes. |

### Tests and ledger

| File | Purpose |
|---|---|
| `WorldView/tests/WorldView.Domain.Tests/Geometry/Foundation01CPublicationRulesTests.cs` | Pure Domain rules: roles, manifest reader, precision, no-reuse, projection, V1/V2. |
| `WorldView/tests/WorldView.Domain.Tests/Objects/FirstSliceGeometryInsertionGateTests.cs` | R1 Domain matrix: three first-slice types reject missing membership/registration/empty manifest; River `reach` rejection; correct geometry accepted; non-first-slice no-membership preserved. R2: verified-but-not-envelope-validated, precision mismatch, family mismatch and hash-bound evidence rejection. |
| `WorldView/tests/WorldView.Domain.Tests/Geometry/AssetEnvelopeValidationTests.cs` | R2 pure Domain: byte→facts generator (non-JSON, invalid UTF-8, unsupported version, unsupported dimension, family/body mismatch) and every publication-authorization rule. R2.1: axis-order/unit vocabulary, non-coercion, and the four new authorization rejections. |
| `WorldView/tests/WorldView.Infrastructure.Tests/Persistence/CoreDomain/Foundation01CEnvelopeIntegrityTests.cs` | R2 real SQLite: R2-NEG-01…10 through the low-level `InsertObject`, success matrix for all three types, reopen without re-parsing bytes, evidence immutability and replay rules, and the Application evidence generation flow. R2.1: R2.1-NEG-01…04 plus axis-order/unit assertions after reopen. |
| `WorldView/tests/WorldView.Infrastructure.Tests/Persistence/CoreDomain/Foundation01CRevisionAssetMigrationTests.cs` | Real SQLite schema/migration invariants and V1 preservation. |
| `WorldView/tests/WorldView.Infrastructure.Tests/Persistence/CoreDomain/Foundation01CRevisionPublicationTests.cs` | Real SQLite one-step POI/River/Landmass writes, rejections, no-reuse and failure injection. |
| `WorldView/tests/WorldView.Infrastructure.Tests/Persistence/CoreDomain/Foundation01CReadIntegrityTests.cs` | SQL tamper negative tests for fail-closed reads. |
| `WorldView/tests/WorldView.Infrastructure.Tests/Persistence/CoreDomain/Foundation01CApplicationOrchestrationTests.cs` | Real file Asset Store + real SQLite Application flow and byte-integrity failures. |
| `WorldView/tests/WorldView.Infrastructure.Tests/Persistence/CoreDomain/Foundation01CReconciliationTests.cs` | Active/old/abandoned/closed/definition-only/orphan reconciliation matrix. |
| `WorldView/tests/WorldView.Infrastructure.Tests/Persistence/CoreDomain/Foundation01CLineageIntegrationTests.cs` | V1→V2, Undo/Redo, branch selection and reopen. |
| `WorldView/tests/WorldView.Infrastructure.Tests/Persistence/CoreDomain/Foundation01CInsertionBoundaryTests.cs` | R1 real SQLite direct low-level `InsertObject` negatives; proves no active object, registration, definition, revision, member, link or cursor advance and preserves Bound reservation. |
| Existing Domain/Infrastructure tests updated | Generic non-first-slice fixtures migrated from `river` to `road`, `settlement` or `lake`; Definition Asset link fixtures use settlement roles; migration count and trigger assertions updated. |
| `plan.md` | Version 2.3; 01C status remains implementation complete / R2.1 implemented / ready for independent re-review. |
| This report | Implementation evidence summary. |

## 8. Migration content

`20261128172603_CoreMapInitialStateRevisionAssets`:

- creates `core_map_initial_state_revision_asset`;
- one row per Geometry Component per immutable revision;
- composite FK to exact revision member `(project_id, map_id, initial_state_id, revision_id, object_identity_id)`;
- same-Project FK to `core_asset(project_id, asset_id)`;
- unique `(revision_id, object_identity_id, geometry_component_id)`;
- `CHECK (geometry_role IN ('location','centerline','extent'))`;
- indexes for revision resolution and Asset reconciliation;
- `BEFORE UPDATE` / `BEFORE DELETE` immutability triggers;
- `Down` is intentionally unsupported: unreleased development schema is forward-only.

No existing V1 revision, member, fingerprint, operation payload, Asset row or definition link is rewritten.

`20261129014816_CoreAssetGeometryValidation` (R2 / R2.1):

- creates `core_asset_geometry_validation` with primary key `(project_id, asset_id)`;
- composite FK to `core_asset(project_id, asset_id)`, so evidence can never cross Projects or point at a non-existent Asset;
- binds `content_hash` (64 lowercase hex CHECK) and `byte_length`, so evidence is inseparable from the exact immutable bytes it was produced from;
- constrains `envelope_schema_id = 'worldview.geometry-json'`, `envelope_schema_version IN (1)`, the V1 family vocabulary, `dimension = 2`, and non-empty precision profile / Spatial Reference / validator version;
- (R2.1) carries `axis_order` (CHECK `IN ('XY','YX')`) and `unit` (CHECK `= 'world-unit'`), so the coordinate interpretation is part of the persisted fact set rather than something derived later;
- index `(project_id, content_hash)` for lookup and audit;
- `BEFORE UPDATE` / `BEFORE DELETE` triggers: evidence is write-once and cannot be edited to follow a changed hash;
- no backfill: an Asset published before R2 simply has no evidence and stays closed to geometry publication until re-validated;
- `Down` is intentionally unsupported (forward-only unreleased schema).

## 9. Domain / Application / Persistence completion

| Layer | Status | Evidence |
|---|---|---|
| Domain | ✅ | required-roles-only, typed manifest parsing, precision gate, V1/V2 dispatch, V2 composition, complete link projection, no-reuse, first-slice enforcement at the formal `InsertObject` boundary, R2 envelope evidence authorization, and R2.1 axis-order/unit binding to the Map Spatial Reference. |
| Persistence | ✅ | additive migrations, composite FKs, transaction-time revalidation (including persisted envelope evidence), atomic revision/member/link/cursor commit, fail-closed reads. |
| Application | ✅ | `AuthorFirstSliceGeometryUseCase` performs byte publication, hash confirmation, envelope validation/evidence, Core Asset registration/verification and Domain publication; `ValidateGeometryAssetEnvelopeUseCase` is the standalone evidence generation flow. No direct Core table writes. |

## 10. Test commands and results

Commands were run from `WorldView/` so `global.json` selects the repository test platform.

```bash
dotnet test WorldView.sln -c Debug --nologo
dotnet test WorldView.sln -c Release --nologo
```

Final local results:

| Configuration | Result |
|---|---|
| Debug | 1162/1162 passed, 0 failed |
| Release | 1158/1158 passed, 0 failed |

Release has four fewer tests than Debug because existing configuration-gated Desktop tests do not run in Release. No tests were skipped or removed to obtain a green run.

## 11. Windows/macOS Debug/Release CI evidence

- Local Windows Debug and Release: both pass, counts above.
- GitHub Actions Windows/macOS Debug/Release: verified against the final PR head in the delivery response.
- Older CI on the design merge commit is not treated as implementation evidence.

## 12. Failure injection results

Real SQLite `BEFORE INSERT` failure injection on the revision Asset link write causes the entire formal write to roll back: no revision, member, link or cursor advance survives, and retry with the same reservation succeeds. Application-level tests additionally prove that hash mismatch, missing bytes and corrupt bytes fail before Core Asset registration or any revision write.

## 13. V1/V2 fingerprint verification

| Check | Result |
|---|---|
| Committed V1 algorithm unchanged | ✅ `ComputeV1` preserved; V1 fixture fingerprint asserted. |
| New revisions use V2 | ✅ baseline schema version 2; deterministic composition. |
| Mixed V1 parent → V2 child | ✅ dedicated lineage integration test. |
| Undo / Redo / branch selection / reopen | ✅ link sets and V1 fingerprint preserved. |
| Empty snapshot and manifest-less member | ✅ Domain unit coverage plus V1 parent fixture. |

## 14. Reconciliation verification

`FindOrphanAssetIds` now treats Definition links and **all** committed revision links as references. Real SQLite test covers:

- active revision;
- old revision;
- abandoned branch after Undo + edit;
- closed Map historical revision;
- Definition-only Asset;
- one true orphan.

Only the true orphan is returned. Repeated scans are read-only and stable.

## 15. Unresolved items and risks

| Severity | Item | Disposition |
|---|---|---|
| ✅ P1 resolved | R1 independent review found that low-level `ObjectCreationService.InsertObject` still permitted geometry-less POI/River/Landmass. The Domain gate now enforces registration, complete required manifest, SR precision profile, verified same-Project Asset and hash; all generic fixtures were migrated off River. | ✅ Resolved by FOUNDATION-01C-R1; see §17. |
| ✅ P1 resolved | R2 independent review found that `Verified` only proved byte/hash agreement: arbitrary bytes, a malformed envelope, or an envelope whose family/dimension/precision profile disagreed with the manifest and Map Spatial Reference could still be published. Envelope semantic validation is now a separate persisted fact bound to the content hash and enforced both in the Domain gate and inside the SQLite transaction. | ✅ Resolved by FOUNDATION-01C-R2; see §18. |
| ✅ P1 resolved | R2.1 independent review found that `axis_order` and `unit` were parsed but never entered the proof, the persisted evidence or the publication rules, so a structurally valid envelope could be published with a coordinate interpretation that disagreed with the Map Spatial Reference. Both facts are now evidence fields and authorization inputs. | ✅ Resolved by FOUNDATION-01C-R2.1; see §19. |
| 🟡 P2 | No production precision profile exists by design. Formal publication fails closed until DESIGN-EXTENT / PRA-03 adopts one; tests use test-local DB fixtures only. | ✅ Expected design behavior. |
| 🟡 P2 | Application use case is not yet wired to a UI command; this package does not implement UI authoring. | ✅ In scope boundary; UI integration follows separately. |
| 🟡 P2 | Core Asset orphan identification is implemented, but no byte-deletion/collector command was added in this work package. | ✅ Safe boundary: referenced bytes are never collected. |
| 🟡 P2 | The V1 envelope unit vocabulary is exactly `world-unit`. A Map whose Spatial Reference declares a physical unit (`m`, `meters`, `feet`) can therefore not publish geometry in V1, because no unit-conversion contract exists. | ✅ Deliberate fail-closed behavior; widening the set requires a new envelope schema version plus an evidence-table migration. |
| 🟡 P2 | Evidence produced before R2.1 has no `axis_order` / `unit` and cannot exist in the new schema; the table was folded into the unmerged R2 migration instead of being backfilled. | ✅ No production data exists; pre-R2.1 Assets are re-validated through `ValidateGeometryAssetEnvelopeUseCase`. |

## 16. READY FOR INDEPENDENT REVIEW

READY FOR INDEPENDENT RE-REVIEW, conditional on the final PR head passing Windows/macOS Debug/Release CI. All FOUNDATION-01C contract paths (through R2.1) are implemented and locally verified; the residual risks above are disclosed rather than hidden. No independent sign-off is claimed by this report.

## 17. FOUNDATION-01C-R1 remediation

Independent review of PR #56 raised a P1: the formal Application authoring use case required one-step geometry, but legacy code could call `ObjectCreationService.InsertObject` directly and create an active POI/River/Landmass without an Initial State geometry membership.

R1 changes:

- added `FirstSliceGeometryInsertionGate` as a Core Domain rule invoked by `ObjectCreationService.InsertObject`;
- required Map registration, Initial Membership, complete required-role manifest, bound Map Spatial Reference with a precision profile, verified same-Project Core Asset and exact manifest/Asset hash;
- kept the SQLite adapter's independent in-transaction re-read and validation, so the Domain pre-check is never trusted as authoritative;
- migrated generic non-first-slice fixtures from `river` to `road`, `settlement` or `lake` instead of weakening assertions or adding test-only bypasses;
- added 14 Domain matrix tests and 6 real SQLite insertion-boundary tests.

Verification after R1:

- Domain insertion matrix: 14/14 passed;
- real SQLite insertion boundary: 6/6 passed;
- full Debug: 1083/1083 passed; full Release: 1079/1079 passed;
- final PR head Windows/macOS Debug/Release CI is checked after the R1 commit.

The corrected formal insertion path commits revision, member, link and cursor in the existing single SQLite transaction. The residual risks in §15 no longer include the geometry-less first-slice insertion defect.

## 18. FOUNDATION-01C-R2 remediation — envelope integrity at the insertion boundary

### 18.1 Problem exposed by R1 review

R1 closed the "no geometry at all" hole, but the gate still only proved:

- the Asset row says `verified`;
- the Asset `content_hash` equals the manifest `content_hash`.

Neither fact says anything about **what the bytes are**. A caller could therefore reach
`ObjectCreationService.InsertObject` with bytes that were fully consistent with their own hash
while being arbitrary text, a malformed envelope, or an envelope describing a different family,
dimension, Spatial Reference or precision profile than the manifest claimed.

### 18.2 Root cause

`Verified` conflated two independent facts. `AssetIntegrityState.Verified` is produced by
`MarkAssetVerified` from an `AssetByteDigest` and means exactly "these bytes hash to this
content hash". `GeometryAssetEnvelope.Validate` existed, but it was only called from the
Application use case — the Core Domain insertion boundary had no persisted proof that it had ever
run, and its result was not tied to the Asset identity.

### 18.3 Evidence model

Three facts are now modelled separately:

| Fact | Where it lives | What it proves |
|---|---|---|
| Asset integrity | `core_asset.integrity_state = 'verified'` | The stored bytes hash to the declared content hash / length. |
| Envelope semantic validation | `core_asset_geometry_validation` | The bytes were parsed by the trusted validator as `worldview.geometry-json`, and describe a specific schema version, family, dimension, precision profile and Spatial Reference. |
| Publication authorization | `AssetEnvelopeValidationRules` | The persisted evidence matches this Asset's immutable content hash and matches the manifest and the Map's immutable Spatial Reference. |

Evidence fields and their role:

- immutable Asset facts (bound, never updated): `content_hash`, `byte_length`;
- envelope facts read from the bytes: `envelope_schema_id`, `envelope_schema_version`,
  `geometry_family`, `dimension`, `coordinate_precision_profile_id`, `spatial_reference_id`;
- process metadata: `validator_version`, `validated_at_utc_ms`;
- identity: `(project_id, asset_id)` is the primary key, with a composite FK to `core_asset`.

Database constraints: schema id literal, schema version allow-list, family vocabulary,
`dimension = 2`, 64-hex content hash, non-empty profile/SR/validator, and `BEFORE UPDATE` /
`BEFORE DELETE` triggers. A changed Asset content hash produces a new `core_asset` row (and a new
evidence row); evidence can never be edited to follow a change, and a validator-version bump
invalidates prior evidence by rule rather than by silent acceptance.

A separate table was chosen over extra `core_asset` columns because `core_asset` is a generic
content-addressed metadata row shared by non-geometry payloads (fields, documents), its
`integrity_state` must stay mutable while evidence must be immutable, and the evidence needs its
own composite FK, CHECK vocabulary and write-once triggers. The Asset identity itself is reused,
so no second Asset identity system is introduced.

### 18.4 Trusted generation

`GeometryEnvelopeValidator.Validate(byte[])` is the only producer of `EnvelopeValidationProof`:
strict UTF-8 decode, `GeometryAssetEnvelope.ValidateAndDescribe`, then the content hash and byte
length measured from the same bytes. The proof constructor is private; there is no public factory
and no boolean flag. `ICoreDomainDatabase.RecordAssetEnvelopeValidation` accepts only a proof, and
its SQLite implementation re-reads the Asset row inside the write transaction and requires
`verified` plus exact `content_hash` / `byte_length` equality before inserting a write-once row.

Application flows: `AuthorFirstSliceGeometryUseCase` validates the input envelope before
publishing anything, then re-validates the read-back published bytes and records the evidence;
`ValidateGeometryAssetEnvelopeUseCase` does the same for an already-published Asset.

### 18.5 Domain boundary

`FirstSliceGeometryInsertionGate` now reads the persisted evidence and applies
`AssetEnvelopeValidationRules.RequirePublicationReady`, which requires:

1. Map registration, Initial Membership and complete required-role manifests (R1);
2. manifest Spatial Reference equal to the Map Spatial Reference (R1);
3. Map Spatial Reference with a precision profile (R1);
4. same-Project Asset, `verified` integrity, manifest/Asset hash equality (R1);
5. persisted evidence exists for this Asset;
6. evidence owner equals this Project + Asset;
7. evidence `content_hash` and `byte_length` equal the current Asset values;
8. evidence schema id and version are supported;
9. evidence validator version is the supported one;
10. evidence family and dimension equal the manifest (and the V1 supported dimension);
11. evidence precision profile equals the Map Spatial Reference profile;
12. evidence Spatial Reference equals both the Map Spatial Reference and the manifest.

No caller-supplied assertion participates: the gate never accepts a proof or an evidence object as
input, and `ObjectInsertPlan` carries no evidence field to forge.

### 18.6 SQLite transaction revalidation

Inside `InsertObject`'s single transaction, the adapter re-reads Object identity, Object Type, Map
registration, Map Spatial Reference, precision profile, membership manifests, Asset rows and
evidence rows, then applies the same `RequirePublicationReady` rules. It performs no file I/O and
no Asset-byte hashing or envelope parsing: those happen outside the transaction in the Application
flow. (The transaction still parses canonical membership payloads, because §3.3 requires the link
set to be derived from them rather than trusted from the caller.) The transaction still commits
Object state, registration, definition, revision, members, links, cursor and reservation
`Bound → Inserted` atomically, and any failure rolls all of them back.

### 18.7 Boundary between file I/O and the database transaction

| Step | Location | Transaction |
|---|---|---|
| Read published bytes | Application | none |
| UTF-8 decode, JSON parse, structural validation | Domain validator | none |
| SHA-256 / length measurement | Domain digest | none |
| `MarkAssetVerified` | SQLite | short write transaction |
| `RecordAssetEnvelopeValidation` | SQLite | short write transaction |
| `InsertObject` formal publication | SQLite | one short write transaction |

### 18.8 R2 test matrix

Real SQLite, direct `ObjectCreationService.InsertObject` (`Foundation01CEnvelopeIntegrityTests`):

| Case | Scenario | Result |
|---|---|---|
| R2-NEG-01 | Arbitrary non-envelope bytes, correctly Verified, no evidence (all three types) | rejected; no evidence row |
| R2-NEG-02 | Valid envelope with a different precision profile | rejected; evidence records the actual profile |
| R2-NEG-03 | Valid `multi_line_string` envelope vs `line_string` manifest | rejected |
| R2-NEG-04 | 3D envelope | validator refuses; raw forged `dimension = 3` blocked by CHECK |
| R2-NEG-05 | Evidence row bound to another content hash | rejected |
| R2-NEG-06 | Evidence of another Asset; evidence across Projects | rejected / FK violation |
| R2-NEG-07 | `format_version = 2` | validator refuses; raw `schema_version = 2` blocked by CHECK |
| R2-NEG-08 | Valid envelope, Verified, no evidence | rejected |
| R2-NEG-09 | Evidence bound to a Spatial Reference the Map no longer uses | rejected inside the transaction |
| R2-NEG-10 | Complete evidence, injected link-write failure | full rollback; retry succeeds |
| Success | POI `location`, River `centerline`, Landmass `extent` | atomic revision/member/link/cursor |
| Success | Reopen database | evidence and links readable without re-parsing bytes |
| Invariants | UPDATE/DELETE evidence; record on unverified Asset; identical replay | blocked / rejected / idempotent |

Every negative assertion checks: no active Object, no registration, no definition, no new
revision, no new member, no new link, unchanged cursor, reservation still `Bound`.

Domain-level coverage (`FirstSliceGeometryInsertionGateTests`, `AssetEnvelopeValidationTests`)
adds the pure rule matrix and the byte→facts generator cases (non-JSON, invalid UTF-8, empty
bytes, unsupported version, unsupported dimension, family/body mismatch, foreign format id).

### 18.9 Verification results

- Domain: 349/349 passed.
- R2 dedicated SQLite suite: 19/19 passed.
- Full Debug: 1132/1132 passed, 0 failed.
- Full Release: 1128/1128 passed, 0 failed.
- No tests skipped, removed or relaxed; fixtures that previously used arbitrary bytes for
  geometry publication now use real envelopes, and ordinary binary/definition-only fixtures were
  given an explicit integrity-only helper instead of a geometry bypass.

### 18.10 Final head and CI

The R2 commit SHA and the Windows/macOS Debug/Release workflow results for that exact head are
reported in the delivery response and PR #56 metadata. CI from the pre-R2 head is not treated as
R2 evidence.

## 19. FOUNDATION-01C-R2.1 remediation — axis order and unit bound to the Spatial Reference

### 19.1 Problem exposed by R2 review

R2 made envelope semantic validation a persisted fact, but that fact set stopped at
schema/family/dimension/precision profile/Spatial Reference identity. `ValidateAndDescribe` already
read `axis_order` and `unit` — and then dropped them at the `GeometryEnvelopeFacts` →
`EnvelopeValidationProof` boundary. The consequence:

- the proof carried no coordinate interpretation;
- `core_asset_geometry_validation` carried no coordinate interpretation;
- `AssetEnvelopeValidationRules.RequirePublicationReady` therefore could not compare either value
  with the Map Spatial Reference.

A structurally valid envelope declaring `YX`, or a unit the Map frame does not use, could reach
`ObjectCreationService.InsertObject` and be published.

### 19.2 Why these two values are envelope semantic facts

They decide what a coordinate tuple *means*, not how it is displayed:

- `(1, 2)` under `XY` and under `YX` are two different points;
- `(1, 2)` in `world-unit` and in `m` are two different geometries.

Both are declared by the immutable bytes, so they belong to the evidence — the record of "what
these bytes actually describe" — and they must be compared before authorization, not defaulted,
normalized or inferred from the manifest.

### 19.3 Supported vocabulary

| Fact | Closed set | Rationale |
|---|---|---|
| `axis_order` | `XY`, `YX` | Mirrors `SpatialAxisOrder` exactly; the envelope cannot express an axis order the Spatial Reference model cannot. |
| `unit` | `world-unit` | V1 geometry is authored in the Map-local abstract unit only. No unit-conversion contract exists, so physical units are rejected instead of compared. |

Both sets live in `GeometryAssetEnvelope` (`SupportedAxisOrders`, `SupportedUnits`, `WorldUnit`) and
are mirrored by the evidence-table CHECKs. Widening either requires a new envelope schema version
plus a migration — they advance together, exactly like `SupportedFormatVersions`.

Comparison is ordinal (case-sensitive): `xy`, `XY `, `World-Unit` and `meters` are all unsupported,
never repaired. Missing, blank or non-string values are rejected by the existing required-string
reader before the vocabulary check runs.

### 19.4 Evidence binding

`axis_order` and `unit` now travel the full chain without loss:

| Stage | Carrier |
|---|---|
| Parse | `GeometryEnvelopeFacts.AxisOrder` / `.Unit` |
| Trusted generator | `EnvelopeValidationProof` private constructor parameters (no public setter, no default) |
| Persistence | `core_asset_geometry_validation.axis_order` / `.unit` |
| Read model | `AssetEnvelopeValidationRecord.AxisOrder` / `.Unit` |
| Authorization | `AssetEnvelopeValidationRules.RequirePublicationReady` |
| Replay check | `EnvelopeEvidenceMatches` compares both, so a re-recorded proof differing only in axis order or unit is a conflict, not an idempotent replay |

The values are read from the bytes. The authoring caller never supplies them, and the Application
flow re-derives them from the read-back published bytes rather than from its input buffer.

### 19.5 Domain boundary

`RequirePublicationReady` gained two ordered steps (13 → 15 checks):

1. evidence `axis_order` parses to a defined `SpatialAxisOrder` **and** is in the supported
   vocabulary — otherwise `CoreDomainDataException` ("data corruption / stale validator");
2. evidence `axis_order` equals `spatialReference.AxisOrder`;
3. evidence `unit` is in the supported vocabulary — otherwise `CoreDomainDataException`;
4. evidence `unit` equals `spatialReference.CoordinateUnit`.

Step 1 runs before step 2 so a stored value like `ZYX` is reported as damaged evidence rather than
as a Map mismatch. The gate still runs inside `ObjectCreationService.InsertObject`; the Application
layer additionally fails early with a friendly message before publishing bytes whose interpretation
disagrees with the Map, but that early check is not the authority.

### 19.6 SQLite transaction revalidation

`ValidateAndStageGeometryLinksInDbContext` already re-read the Map Spatial Reference and the evidence
row and called the same rules function, so R2.1 needed no new plumbing — it inherited the two new
comparisons. The I/O boundary is unchanged: no Asset file read, no JSON parse and no SHA-256 inside
the transaction; only persisted-record comparison. `MapEnvelopeValidation` additionally refuses to
materialize a record whose `axis_order` is outside the vocabulary.

### 19.7 Migration and constraints

`20261129014816_CoreAssetGeometryValidation` (regenerated; the PR is unmerged, so the R2.1 columns
are folded into the existing migration rather than stacked behind a second one):

- `axis_order TEXT NOT NULL CHECK (axis_order IN ('XY','YX'))`
- `unit TEXT NOT NULL CHECK (unit = 'world-unit')`
- primary key `(project_id, asset_id)`, composite FK to `core_asset`, and both immutability triggers
  are unchanged;
- migration count stays 10; trigger count stays 13;
- `Designer.cs` and `CoreDomainDbContextModelSnapshot.cs` were regenerated so the design-time relational model and
  the snapshot agree (verified by `CoreDomainModelSnapshotDiagnosticsTests`).

### 19.8 R2.1 test matrix

Real SQLite, direct low-level `ObjectCreationService.InsertObject`
(`Foundation01CEnvelopeIntegrityTests`, 23/23 in the class):

| Case | Scenario | Result |
|---|---|---|
| R2.1-NEG-01 | Envelope declares `axis_order = YX` (validator accepts the vocabulary), Map frame is `XY`, every other field legal and matching | rejected by authorization with an `axis_order` conflict |
| R2.1-NEG-02 | Envelope declares `unit = meters` | validator refuses; raw forged `unit = 'meters'` blocked by CHECK; zero evidence rows; insertion rejected |
| R2.1-NEG-03 | Genuine evidence (`XY`) produced by the validator, Map Spatial Reference declares `YX` | rejected by authorization with an `axis_order` conflict |
| R2.1-NEG-04 | Genuine evidence (`world-unit`), Map Spatial Reference declares `m` | rejected by authorization with a `unit` conflict |
| Success | POI `location`, River `centerline`, Landmass `extent` with `XY` / `world-unit` | atomic revision/member/link/cursor commit |
| Reopen | Close and reopen the package | evidence readable with its axis order and unit; no Asset bytes re-parsed |

Each negative asserts the full atomicity set: reservation still `Bound`, identity still `Draft`, no
definition, no map registration, no revision, no member, no link, cursor not advanced, and — for
NEG-02 — no evidence row either.

Domain-level additions (`AssetEnvelopeValidationTests`, `FirstSliceGeometryInsertionGateTests`):
unsupported axis orders and units, missing facts, non-coercion of `YX`, acceptance when the Map frame
itself is `YX`, rejection of evidence whose axis order or unit disagrees with the frame, and
rejection of tampered evidence values outside the vocabulary.

### 19.9 Verification results

| Check | Result |
|---|---|
| Domain tests | 375/375 |
| `Foundation01CEnvelopeIntegrityTests` | 23/23 |
| Full Debug | 1162/1162, 0 failed |
| Full Release | 1158/1158, 0 failed |
| Migration/trigger invariants | 10 migrations, 13 triggers, model snapshot matches design-time relational model |

No test was skipped, removed or relaxed. Fixtures that previously used placeholder `axis_order` /
`unit` values were migrated to the supported vocabulary; the Spatial Reference fixtures now take the
coordinate unit and axis order as parameters so the two mismatch cases can be constructed without a
test-only bypass.

The R2.1 commit SHA and the Windows/macOS Debug/Release workflow results for that exact head are
reported in the delivery response and PR #56 metadata.

### 19.10 Status

`IMPLEMENTATION COMPLETE / R2.1 IMPLEMENTED / READY FOR INDEPENDENT RE-REVIEW`.

FOUNDATION-01C is not marked `VERIFIED`, `ACCEPTED` or `COMPLETE` by this report.


---

## 20. FOUNDATION-01C-R2.2 — Geometry vocabulary immutability and schema consistency

### 20.1 Problem and scope

R2.1 correctly defined the closed envelope vocabularies, but the original IReadOnlyList declarations were backed by mutable collection instances, and the validator, EF CHECK expressions and executable SQLite DDL repeated the same literals independently. This left room for accidental mutation or drift during a future vocabulary change.

R2.2 hardens only this maintenance boundary. It does not change geometry semantics, evidence fields, authorization ordering, publication transactions, migration count or the accepted V1 vocabulary.

### 20.2 Immutable vocabulary source

GeometryAssetEnvelope now exposes FrozenSet<T> vocabularies:

- SupportedFormatVersions
- SupportedAxisOrders
- SupportedUnits

The sets are initialized once and cannot be modified through a cast or retained backing collection. Axis-order membership remains ordinal and case-sensitive. The axis-order vocabulary is tested against the exact SpatialAxisOrder enum names, so adding an enum value without an explicit envelope/schema decision fails the test.

### 20.3 Shared SQL projection

New infrastructure helper GeometryEnvelopeVocabularySql projects the Domain vocabularies into deterministic SQLite CHECK expressions:

- multiple values become a sorted IN (...) expression;
- a single value becomes an equality expression;
- SQL literals are escaped centrally;
- an empty vocabulary fails closed.

Both CoreDomainV1AggregateModelConfiguration and the executable CoreDomainInitialSql.CoreAssetGeometryValidationTableSql now call this same helper. The evidence-table axis-order and unit constraints therefore cannot silently diverge between the EF design-time model and the actual migration DDL.

The generated migration snapshot remains a historical, fixed representation. The existing CoreDomainModelSnapshotDiagnosticsTests compares it against the EF design-time relational model and will fail if a vocabulary change alters the persisted CHECK without a corresponding migration/snapshot update.

### 20.4 Added consistency tests

GeometryEnvelopeVocabularySchemaConsistencyTests covers:

1. vocabulary instances are FrozenSet<T>;
2. supported axis orders exactly mirror SpatialAxisOrder;
3. the EF design-time model's CHECK expressions equal the shared vocabulary projection;
4. real SQLite executes the migration DDL and accepts every validator-supported axis/unit value;
5. real SQLite rejects every unsupported value at the database boundary (`xy`, `ZYX`, `meters`, `World-Unit`), independently of the Domain validator.

No migration was added. The existing R2/R2.1 evidence migration remains the sole schema migration for this table.

### 20.5 CI failure and correction (R2.2-FIX)

The first R2.2 CI run (`46215025105`, head `34b31be`) failed on all four jobs — Windows/macOS ×
Debug/Release — with **no compile error** and exactly **one** failing test in each:

```
GeometryEnvelopeVocabularySchemaConsistencyTests
    .EfRuntimeModel_CheckConstraints_AreProjectedFromTheValidatorVocabulary

System.InvalidOperationException : The requested configuration is not stored in the read-optimized
model, please use 'DbContext.GetService<IDesignTimeModel>().Model'.
```

Totals were Debug 1165 (1 failed) and Release 1161 (1 failed); everything else passed, so the
failure was isolated to this single assertion.

**Root cause.** EF Core compiles a read-optimized runtime model. Check constraints are DDL-only
metadata, so they are deliberately **not** stored there and `context.Model` (the runtime model)
cannot report them. The test asked the runtime model for `GetCheckConstraints()`, which throws
before any assertion runs. This is a test-side modelling error, not a vocabulary, EF configuration
or DDL defect: the shipped CHECK SQL was already correct and the real-SQLite test in the same class
passed on every job.

**Correction.** The test now reads `context.GetService<IDesignTimeModel>().Model` — the model that
migrations and `CREATE TABLE` generation actually consume, and the same access pattern already used
by `CoreDomainModelSnapshotDiagnosticsTests`. Every assertion was kept: the axis-order and unit
CHECK SQL must still equal `GeometryEnvelopeVocabularySql.AxisOrderCheck("axis_order")` and
`.UnitCheck("unit")`, so the EF model and the executable DDL are still proven to share one
vocabulary source. The test was renamed `EfModel_CheckConstraints_AreProjectedFromTheValidatorVocabulary`
because the design-time model, not the runtime model, is the authority for persisted schema shape.
No test was deleted, skipped, weakened or replaced with a fake.

The remaining checks in the class needed no change and continued to pass on all four jobs:
`FrozenSet` immutability plus enum mirroring, and the real-SQLite DDL test that accepts every
validator-supported axis order and unit. At that head, SQLite negative inserts covered `xy` and
`meters`; `ZYX` and `World-Unit` were only checked by the Domain validator. R2.2-FIX2 below closes
that test-evidence gap.

### 20.6 Verification status

| Check | Result |
|---|---|
| `GeometryEnvelopeVocabularySchemaConsistencyTests` | 3/3 |
| Full Debug (Windows, local) | 1165/1165, 0 failed, 0 skipped |
| Full Release (Windows, local) | 1161/1161, 0 failed, 0 skipped |
| Migrations | 10 (unchanged) |
| Triggers | 13 (unchanged) |
| Schema | unchanged — the helper emits exactly `axis_order IN ('XY', 'YX')` and `unit = 'world-unit'`, the same text already stored in the migration snapshot |

Windows/macOS × Debug/Release CI results for the exact R2.2-FIX head are recorded in the delivery
response and in PR #56.

Status: `IMPLEMENTATION COMPLETE / R2.2 IMPLEMENTED / READY FOR INDEPENDENT RE-REVIEW`, conditional
on the four CI jobs for this exact head passing.

FOUNDATION-01C remains unverified and unmerged pending final independent review.


### 20.7 R2.2-FIX2 — complete SQLite negative vocabulary coverage

Independent re-review found that the original real-SQLite test executed CHECK-rejection inserts for
only `xy` and `meters`; `ZYX` and `World-Unit` were checked by the Domain validator but had not
been submitted to SQLite. The test now attempts all four unsupported values against the executable
evidence-table DDL, using a distinct Asset identity for each attempt. The Asset parent row is inserted
successfully first, so the expected `SqliteException` is raised by the target evidence-table CHECK,
not by the composite foreign key.

The report's terminology is also corrected: CHECK constraints are read from the EF **design-time
model**, and snapshot diagnostics compare the migration snapshot with the design-time relational
model. No production code, migration, table shape, trigger, or accepted vocabulary changed.

R2.2-FIX2 is implementation-only until the updated Windows/macOS Debug/Release CI run for its exact
head is green. The PR remains Draft/Open/unmerged, and FOUNDATION-01C remains unverified.


---

## 21. FOUNDATION-01C-CLOSURE-R1 remediation — read fingerprint verification, array-set semantics, empty Multi geometry, component identity lifecycle

### 21.1 Scope

The full independent acceptance of PR #56 after R2.2-FIX2 confirmed the architecture and raised one P1 and three P2 findings. Task `FOUNDATION-01C-CLOSURE-R1` remediates all four, adds the mandated test evidence, updates the authoritative contract (§11 of the design document), and records one latent migration-tooling defect that the P1 fix exposed.

### 21.2 P1 (CLOSURE-01) — read paths now verify the content fingerprint

Root cause: `FindMapInitialStateRevisionSnapshot` and `FindMapInitialStateRevisionState` re-projected the Geometry link set (§3.3 read contract, 01C-REVIEW-04) but never recomputed `content_fingerprint`; the Domain `ReadRevisionSnapshot`/`ReadActiveState` delegate to those adapter methods and inherited the same gap. A tampered member row, a drifted fingerprint, or a fingerprint stored under a different composition version than the row's declared `baseline_schema_version` was returned as a verified snapshot.

Fix (one shared implementation, both read paths, no per-path rules):

- `SqliteCoreDomainDatabase.ValidateRevisionContentFingerprintInDbContext` recomputes the fingerprint from the committed member rows with `InitialStateFingerprint.Compute` and compares ordinal with the persisted value. `CoreDomainDataException` on mismatch, unsupported version, or un-normalizable payload — fail closed, never repaired.
- `InitialStateFingerprint.Compute` dispatch is now strict: stored version 1 → v1 composition, version 2 → v2 composition, anything else (0, negative, or a future unknown composition) throws `CoreDomainDataException` instead of silently hashing with the wrong algorithm.
- Mixed v1→v2 chains verify each revision independently by its own stored version; the parent's version, global configuration and sibling revisions are never substituted.
- Write-path fingerprint semantics are unchanged.

### 21.3 P2 (CLOSURE-02) — `geometry_components` is a set in the v2 composition

Root cause: `InitialStateFingerprintV2.Compute` hashed the plain canonical membership payload; `CanonicalJson` sorts object keys only, so the same component set in a different array order produced a different fingerprint. The existing order-independence test only re-sorted Object members, never the component array.

Fix: new Domain authority `GeometryComponentCollectionCanonicalization.CanonicalizeMembershipPayload` — identical to `CanonicalJson.Canonicalize` except that the top-level `geometry_components` array is written in stable component-identity order (ordinal GUID text of `geometry_component_id`, full canonical element text as deterministic tie-break). `InitialStateFingerprintV2.Compute` now uses it for the membership section. The normalization runs in production code on the write path and in the new read-path verification alike — not in tests. Fail-closed: non-object payloads, non-array components, or elements without a well-formed component identity throw `CoreDomainDataException`, matching the manifest reader. Every other array keeps order semantics. The v1 composition is byte-for-byte untouched. A consistency test pins the new writer to `CanonicalJson.Canonicalize` for payloads without `geometry_components` so the two cannot drift.

### 21.4 P2 (CLOSURE-03) — empty Multi geometry rejected at the body-validation stage

Root cause: `GeometryAssetEnvelope.ValidateBody` accepted `[]` for `multi_line_string`/`multi_polygon`, so River `centerline` and Landmass `extent` could be satisfied by manifest cardinality while the Asset bytes were an empty geometry.

Fix: `RequireMultiMembers` rejects an empty top-level array for every `multi_*` family — `multi_point` included, uniformly (an empty Multi collection is not a geometry, cannot satisfy a required role, and cannot be rendered; the family-level rule is stated in the contract, §6/§11). Consequence chain at every formal boundary: the trusted validator refuses → no envelope evidence row can exist → `AssetEnvelopeValidationRules.RequirePublicationReady` rejects in the Domain gate and again inside the SQLite transaction. Nothing is intercepted only in the UI or only via manifest cardinality.

### 21.5 P2 (CLOSURE-04) — one component identity lifecycle across contract, code comments and tests

Root cause: §3.3 item 7 wording ("different role/family/hash") contradicted §3.5 (retained components legitimately bind new immutable Assets); `GeometryLinkProjection.ValidateComponentIdentityNoReuse`'s XML summary echoed the stale hash-retention rule while the implementation already followed §3.5.

Fix: the contract (§3.3 item 7, §3.5 lifecycle paragraph, §11 CLOSURE-04) and the XML summary now state one rule — retained components keep role and geometry family and may bind a new immutable Asset/hash; removed component IDs are never reused on any branch. Runtime behavior was already correct and is unchanged. Added tests prove the family-change rejection, the new-hash acceptance, and cross-branch no-reuse.

### 21.6 Latent defect exposed and fixed (convergence migration)

The new read-path verification exposed that the FOUNDATION-01B convergence migration backfilled baseline-less Maps with revision zero rows pairing `baseline_schema_version = 1` (SQL default) with the Domain empty-snapshot constant — which after 01C is the **v2** composition. Version and algorithm disagreed; the migration test fixture additionally computed a legacy row's fingerprint with the current structural version instead of the version its row declares. Neither was observable before because no read path re-derived fingerprints.

Fix: the migration backfill argument is now the **v1-composed** empty fingerprint (`InitialStateFingerprint.Compute(LegacyV1BaselineSchemaVersion, [])`), consistent with the SQL default; the convergence test fixture computes the carried legacy fingerprint with `Compute(1, …)` and asserts the backfilled revision zero is version 1 with the matching v1 fingerprint. No committed revision content changed; the pairing is now provable by the read path. The migration is code-level only (no schema change, no new migration; migration count stays 10, trigger count stays 13).

### 21.7 Files changed

| Layer | File | Change |
|---|---|---|
| Domain | `WorldView/src/WorldView.Domain/Objects/CanonicalJson.cs` | Strict v1/v2/unsupported version dispatch in `InitialStateFingerprint.Compute`. |
| Domain | `WorldView/src/WorldView.Domain/Geometry/GeometryPublicationRules.cs` | New `GeometryComponentCollectionCanonicalization`; `InitialStateFingerprintV2.Compute` canonicalizes the component array by identity; `ValidateComponentIdentityNoReuse` XML summary aligned with §3.5. |
| Domain | `WorldView/src/WorldView.Domain/Geometry/GeometryAssetEnvelope.cs` | `RequireMultiMembers`: empty top-level body rejected for `multi_point`/`multi_line_string`/`multi_polygon`. |
| Domain | `WorldView/src/WorldView.Domain/Objects/MapInitialStateService.cs` | `ReadActiveState`/`ReadRevisionSnapshot` XML summaries document the fail-closed read contract. |
| Persistence | `WorldView/src/WorldView.Infrastructure/Persistence/CoreDomain/SqliteCoreDomainDatabase.Objects.cs` | `ValidateRevisionContentFingerprintInDbContext` wired into both public read paths. |
| Persistence | `.../Migrations/20261128042050_CoreMapInitialStateConvergence.cs` | Backfill fingerprint argument now the v1-composed empty constant, matching the SQL default version. |
| Tests | `WorldView/tests/WorldView.Domain.Tests/Geometry/Foundation01CPublicationRulesTests.cs` | +9: component-array order independence, identity/content sensitivity, business-array order preservation, multi-component determinism, canonicalization↔CanonicalJson consistency pin, canonicalization fail-closed, unsupported version fail-closed, family-change rejection, new-hash acceptance, cross-branch no-reuse. |
| Tests | `WorldView/tests/WorldView.Domain.Tests/Geometry/AssetEnvelopeValidationTests.cs` | +4: empty `multi_point`/`multi_line_string`/`multi_polygon` rejected; non-empty Multi bodies accepted. |
| Tests | `WorldView/tests/WorldView.Infrastructure.Tests/Persistence/CoreDomain/Foundation01CFingerprintReadIntegrityTests.cs` | New class, 8 tests: mixed v1→v2 both ends readable (Domain + adapter entry points), v1 membership tamper, v2 membership tamper, v2 placement tamper, active-state tamper, fingerprint-only mismatch with intact links, unsupported stored version, corruption visible after reopen. |
| Tests | `WorldView/tests/WorldView.Infrastructure.Tests/Persistence/CoreDomain/Foundation01CEnvelopeIntegrityTests.cs` | +4: empty-Multi validator refusal + closed publication with full atomicity (River/Landmass); non-empty Multi publication success (River/Landmass). |
| Tests | `WorldView/tests/WorldView.Infrastructure.Tests/Persistence/CoreDomain/Foundation01CApplicationOrchestrationTests.cs` | +4: empty Multi rejected before any byte publication or Core write; non-empty Multi publishes and commits a v2 revision. |
| Tests | `WorldView/tests/WorldView.Infrastructure.Tests/Persistence/CoreDomain/Foundation01CRevisionPublicationTests.cs` | +2: retained-component family change rejected without partial state; removed component reuse from another branch rejected. |
| Tests | `WorldView/tests/WorldView.Infrastructure.Tests/Persistence/CoreDomain/CoreMapInitialStateConvergenceMigrationTests.cs` | Fixture computes the legacy fingerprint with the version the row declares; backfilled revision zero asserted v1-consistent. |
| Docs | `docs/architecture/FOUNDATION-01C-geometry-asset-publication-design-v0.1.md` | §3.3 item 7 / §3.5 / §3.6 amended; §6 verification list extended; new §11 closure amendments. |
| Docs | `plan.md` | §12 immediate-next-action updated for CLOSURE-R1. |
| Docs | This report | §21 added. |

### 21.8 Verification results

| Check | Result |
|---|---|
| Full Debug (Windows, local) | 1197/1197 passed, 0 failed (was 1165; +32 new tests) |
| `Foundation01CFingerprintReadIntegrityTests` | 8/8 |
| `Foundation01CPublicationRulesTests` | 25/25 (incl. all new array/identity/version tests) |
| `Foundation01CEnvelopeIntegrityTests` (incl. 4 new empty/non-empty Multi cases) | all passed |
| `Foundation01CApplicationOrchestrationTests` (incl. 4 new cases) | all passed |
| `Foundation01CRevisionPublicationTests` (incl. 2 new identity cases) | all passed |
| `AssetEnvelopeValidationTests` (incl. 4 new cases) | all passed |
| Convergence migration tests | all passed |
| Migrations / triggers | 10 / 13 (unchanged; no schema change) |

No test was skipped, removed, weakened or replaced with a fake; existing assertions were preserved. The one fixture change (`CoreMapInitialStateConvergenceMigrationTests`) strengthens the seed to be internally consistent with the version its row declares — the migration's carried-fingerprint guarantee is now additionally proven by the read path.

Full Release and the Windows/macOS Debug/Release CI runs for the exact final head are recorded in the delivery response and PR #56 metadata.

### 21.9 Status

`IMPLEMENTATION COMPLETE / CLOSURE-R1 IMPLEMENTED / READY FOR INDEPENDENT RE-REVIEW`, conditional on the four CI jobs for the exact final head passing.

FOUNDATION-01C remains unverified and unmerged pending final independent review. PR #56 stays Open / Draft.
