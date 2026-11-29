# FOUNDATION-01C Geometry Asset Publication — Implementation Report v0.1

- Date: 2026-11-29 (FOUNDATION-01C-R1 and R2 inserted after independent review)
- Status: implementation complete; R1 and R2 remediation complete; awaiting independent re-review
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

- Version: 2.2
- Phase 3 status: `FOUNDATION-01A COMPLETE; FOUNDATION-01B COMPLETE; FOUNDATION-01C IMPLEMENTATION COMPLETE / R2 IMPLEMENTED / READY FOR INDEPENDENT RE-REVIEW`
- Neither R1 nor R2 marks FOUNDATION-01C `VERIFIED`, `ACCEPTED` or `COMPLETE`; the ledger still requires independent re-review and final PR head CI.

## 7. Modified files and purpose

### Domain

| File | Purpose |
|---|---|
| `WorldView/src/WorldView.Domain/Geometry/GeometryPublicationRules.cs` | New authority for required-roles-only projection, typed manifest parsing, precision gate, link projection, component no-reuse and fingerprint V2. |
| `WorldView/src/WorldView.Domain/Geometry/GeometryAssetEnvelope.cs` | Typed read of `coordinate_precision_profile_id`; R2: `ValidateAndDescribe` returns the facts the bytes actually declare, and only supported schema versions are accepted. |
| `WorldView/src/WorldView.Domain/Geometry/AssetEnvelopeValidation.cs` | R2: immutable evidence record, opaque `EnvelopeValidationProof`, the trusted `GeometryEnvelopeValidator` byte→facts generator, and `AssetEnvelopeValidationRules` publication authorization shared by Domain and SQLite. |
| `WorldView/src/WorldView.Domain/Objects/FirstSliceGeometryInsertionGate.cs` | R1: formal insertion boundary gate for POI/River/Landmass — Map registration, complete required geometry, SR precision profile, verified same-Project Asset and hash. R2: additionally requires persisted envelope evidence bound to the Asset content hash, family, dimension and precision profile. |
| `WorldView/src/WorldView.Domain/Objects/ObjectCreationService.cs` | R1: calls the first-slice gate before any formal insertion plan is built. |
| `WorldView/src/WorldView.Domain/Objects/CanonicalJson.cs` | Explicit V1/V2 dispatch by persisted baseline schema version; V1 algorithm preserved. |
| `WorldView/src/WorldView.Domain/Objects/MapInitialStateService.cs` | New revision threshold V2, V2 empty snapshot, V2 child composition. |
| `WorldView/src/WorldView.Domain/Objects/MapInitialStateRevisions.cs` | Carries `BaselineSchemaVersion` in append plans. |
| `WorldView/src/WorldView.Domain/Objects/ObjectPlans.cs` | Carries `BaselineSchemaVersion` in object insertion plans. |

### Persistence

| File | Purpose |
|---|---|
| `WorldView/src/WorldView.Infrastructure/Persistence/CoreDomain/EfCore/CoreDomainAggregateEntities.cs` | New `CoreMapInitialStateRevisionAssetEntity`; R2: `CoreAssetEnvelopeValidationEntity`. |
| `WorldView/src/WorldView.Infrastructure/Persistence/CoreDomain/EfCore/CoreDomainDbContext.cs` | New `MapInitialStateRevisionAssets` DbSet; R2: `AssetEnvelopeValidations` DbSet. |
| `WorldView/src/WorldView.Infrastructure/Persistence/CoreDomain/EfCore/CoreDomainV1AggregateModelConfiguration.cs` | Exact alternate key, table, role check, composite FKs, uniqueness and indexes for revision Asset links; R2: evidence table PK/FK/CHECKs/index. |
| `WorldView/src/WorldView.Infrastructure/Persistence/CoreDomain/EfCore/CoreDomainInitialSql.cs` | Raw SQLite DDL for the new table, indexes and immutability triggers; R2: evidence DDL with CHECKs and UPDATE/DELETE triggers. |
| `WorldView/src/WorldView.Infrastructure/Persistence/CoreDomain/EfCore/Migrations/20261128172603_CoreMapInitialStateRevisionAssets.cs` | Additive forward-only migration. |
| `WorldView/src/WorldView.Infrastructure/Persistence/CoreDomain/EfCore/Migrations/20261129012212_CoreAssetGeometryValidation.cs` | R2 additive forward-only evidence migration (no backfill). |
| `...Designer.cs` / `CoreDomainDbContextModelSnapshot.cs` | EF migration metadata updated. |
| `WorldView/src/WorldView.Infrastructure/Persistence/CoreDomain/SqliteCoreDomainDatabase.Objects.cs` | Transaction-time link derivation, no-reuse, revalidation, stored-set verification, read-path fail-closed projection; R2: in-transaction evidence re-read and the same publication rules. |
| `WorldView/src/WorldView.Infrastructure/Persistence/CoreDomain/SqliteCoreDomainDatabase.Assets.cs` | Revision-link-aware orphan scan; R2: evidence read, write-once recording with Asset re-read, and mapping/validation of persisted evidence. |

### Application

| File | Purpose |
|---|---|
| `WorldView/src/WorldView.Application/UseCases/AuthorFirstSliceGeometryUseCase.cs` | New one-step orchestration: validate Map/SR/precision/roles, validate the envelope before publishing, publish bytes, measure digest, register/resolve Core Asset, mark Verified, record envelope evidence, call Domain insertion. No direct SQL/Core table write. |
| `WorldView/src/WorldView.Application/UseCases/ValidateGeometryAssetEnvelopeUseCase.cs` | R2: the formal evidence generation flow for already-published Assets — read real bytes outside any transaction, verify hash/length, mark Verified, validate the envelope, persist evidence. |

### Tests and ledger

| File | Purpose |
|---|---|
| `WorldView/tests/WorldView.Domain.Tests/Geometry/Foundation01CPublicationRulesTests.cs` | Pure Domain rules: roles, manifest reader, precision, no-reuse, projection, V1/V2. |
| `WorldView/tests/WorldView.Domain.Tests/Objects/FirstSliceGeometryInsertionGateTests.cs` | R1 Domain matrix: three first-slice types reject missing membership/registration/empty manifest; River `reach` rejection; correct geometry accepted; non-first-slice no-membership preserved. R2: verified-but-not-envelope-validated, precision mismatch, family mismatch and hash-bound evidence rejection. |
| `WorldView/tests/WorldView.Domain.Tests/Geometry/AssetEnvelopeValidationTests.cs` | R2 pure Domain: byte→facts generator (non-JSON, invalid UTF-8, unsupported version, unsupported dimension, family/body mismatch) and every publication-authorization rule. |
| `WorldView/tests/WorldView.Infrastructure.Tests/Persistence/CoreDomain/Foundation01CEnvelopeIntegrityTests.cs` | R2 real SQLite: R2-NEG-01…10 through the low-level `InsertObject`, success matrix for all three types, reopen without re-parsing bytes, evidence immutability and replay rules, and the Application evidence generation flow. |
| `WorldView/tests/WorldView.Infrastructure.Tests/Persistence/CoreDomain/Foundation01CRevisionAssetMigrationTests.cs` | Real SQLite schema/migration invariants and V1 preservation. |
| `WorldView/tests/WorldView.Infrastructure.Tests/Persistence/CoreDomain/Foundation01CRevisionPublicationTests.cs` | Real SQLite one-step POI/River/Landmass writes, rejections, no-reuse and failure injection. |
| `WorldView/tests/WorldView.Infrastructure.Tests/Persistence/CoreDomain/Foundation01CReadIntegrityTests.cs` | SQL tamper negative tests for fail-closed reads. |
| `WorldView/tests/WorldView.Infrastructure.Tests/Persistence/CoreDomain/Foundation01CApplicationOrchestrationTests.cs` | Real file Asset Store + real SQLite Application flow and byte-integrity failures. |
| `WorldView/tests/WorldView.Infrastructure.Tests/Persistence/CoreDomain/Foundation01CReconciliationTests.cs` | Active/old/abandoned/closed/definition-only/orphan reconciliation matrix. |
| `WorldView/tests/WorldView.Infrastructure.Tests/Persistence/CoreDomain/Foundation01CLineageIntegrationTests.cs` | V1→V2, Undo/Redo, branch selection and reopen. |
| `WorldView/tests/WorldView.Infrastructure.Tests/Persistence/CoreDomain/Foundation01CInsertionBoundaryTests.cs` | R1 real SQLite direct low-level `InsertObject` negatives; proves no active object, registration, definition, revision, member, link or cursor advance and preserves Bound reservation. |
| Existing Domain/Infrastructure tests updated | Generic non-first-slice fixtures migrated from `river` to `road`, `settlement` or `lake`; Definition Asset link fixtures use settlement roles; migration count and trigger assertions updated. |
| `plan.md` | Version 2.2; 01C status remains implementation complete / R2 implemented / ready for independent re-review. |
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

`20261129012212_CoreAssetGeometryValidation` (R2):

- creates `core_asset_geometry_validation` with primary key `(project_id, asset_id)`;
- composite FK to `core_asset(project_id, asset_id)`, so evidence can never cross Projects or point at a non-existent Asset;
- binds `content_hash` (64 lowercase hex CHECK) and `byte_length`, so evidence is inseparable from the exact immutable bytes it was produced from;
- constrains `envelope_schema_id = 'worldview.geometry-json'`, `envelope_schema_version IN (1)`, the V1 family vocabulary, `dimension = 2`, and non-empty precision profile / Spatial Reference / validator version;
- index `(project_id, content_hash)` for lookup and audit;
- `BEFORE UPDATE` / `BEFORE DELETE` triggers: evidence is write-once and cannot be edited to follow a changed hash;
- no backfill: an Asset published before R2 simply has no evidence and stays closed to geometry publication until re-validated;
- `Down` is intentionally unsupported (forward-only unreleased schema).

## 9. Domain / Application / Persistence completion

| Layer | Status | Evidence |
|---|---|---|
| Domain | ✅ | required-roles-only, typed manifest parsing, precision gate, V1/V2 dispatch, V2 composition, complete link projection, no-reuse, first-slice enforcement at the formal `InsertObject` boundary, and R2 envelope evidence authorization. |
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
| Debug | 1132/1132 passed, 0 failed |
| Release | 1128/1128 passed, 0 failed |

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
| 🟡 P2 | No production precision profile exists by design. Formal publication fails closed until DESIGN-EXTENT / PRA-03 adopts one; tests use test-local DB fixtures only. | ✅ Expected design behavior. |
| 🟡 P2 | Application use case is not yet wired to a UI command; this package does not implement UI authoring. | ✅ In scope boundary; UI integration follows separately. |
| 🟡 P2 | Core Asset orphan identification is implemented, but no byte-deletion/collector command was added in this work package. | ✅ Safe boundary: referenced bytes are never collected. |

## 16. READY FOR INDEPENDENT REVIEW

READY FOR INDEPENDENT RE-REVIEW, conditional on the final PR head passing Windows/macOS Debug/Release CI. All FOUNDATION-01C contract paths are implemented and locally verified; the residual risks above are disclosed rather than hidden. No independent sign-off is claimed by this report.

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
