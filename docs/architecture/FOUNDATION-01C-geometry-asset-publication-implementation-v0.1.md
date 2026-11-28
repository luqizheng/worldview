# FOUNDATION-01C Geometry Asset Publication — Implementation Report v0.1

- Date: 2026-11-29 (FOUNDATION-01C-R1 inserted after independent review)
- Status: implementation complete; R1 P1 remediation complete; awaiting independent re-review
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

- Version: 2.1
- Phase 3 status: `FOUNDATION-01A COMPLETE; FOUNDATION-01B COMPLETE; FOUNDATION-01C IMPLEMENTATION COMPLETE / READY FOR INDEPENDENT REVIEW`
- R1 does not mark FOUNDATION-01C `VERIFIED` or `COMPLETE`; the ledger still requires independent re-review and final PR head CI.

## 7. Modified files and purpose

### Domain

| File | Purpose |
|---|---|
| `WorldView/src/WorldView.Domain/Geometry/GeometryPublicationRules.cs` | New authority for required-roles-only projection, typed manifest parsing, precision gate, link projection, component no-reuse and fingerprint V2. |
| `WorldView/src/WorldView.Domain/Geometry/GeometryAssetEnvelope.cs` | Typed read of `coordinate_precision_profile_id`; malformed envelopes fail closed. |
| `WorldView/src/WorldView.Domain/Objects/FirstSliceGeometryInsertionGate.cs` | R1: formal insertion boundary gate for POI/River/Landmass — Map registration, complete required geometry, SR precision profile, verified same-Project Asset and hash. |
| `WorldView/src/WorldView.Domain/Objects/ObjectCreationService.cs` | R1: calls the first-slice gate before any formal insertion plan is built. |
| `WorldView/src/WorldView.Domain/Objects/CanonicalJson.cs` | Explicit V1/V2 dispatch by persisted baseline schema version; V1 algorithm preserved. |
| `WorldView/src/WorldView.Domain/Objects/MapInitialStateService.cs` | New revision threshold V2, V2 empty snapshot, V2 child composition. |
| `WorldView/src/WorldView.Domain/Objects/MapInitialStateRevisions.cs` | Carries `BaselineSchemaVersion` in append plans. |
| `WorldView/src/WorldView.Domain/Objects/ObjectPlans.cs` | Carries `BaselineSchemaVersion` in object insertion plans. |

### Persistence

| File | Purpose |
|---|---|
| `WorldView/src/WorldView.Infrastructure/Persistence/CoreDomain/EfCore/CoreDomainAggregateEntities.cs` | New `CoreMapInitialStateRevisionAssetEntity`. |
| `WorldView/src/WorldView.Infrastructure/Persistence/CoreDomain/EfCore/CoreDomainDbContext.cs` | New `MapInitialStateRevisionAssets` DbSet. |
| `WorldView/src/WorldView.Infrastructure/Persistence/CoreDomain/EfCore/CoreDomainV1AggregateModelConfiguration.cs` | Exact alternate key, table, role check, composite FKs, uniqueness and indexes for revision Asset links. |
| `WorldView/src/WorldView.Infrastructure/Persistence/CoreDomain/EfCore/CoreDomainInitialSql.cs` | Raw SQLite DDL for the new table, indexes and immutability triggers. |
| `WorldView/src/WorldView.Infrastructure/Persistence/CoreDomain/EfCore/Migrations/20261128172603_CoreMapInitialStateRevisionAssets.cs` | Additive forward-only migration. |
| `...Designer.cs` / `CoreDomainDbContextModelSnapshot.cs` | EF migration metadata updated. |
| `WorldView/src/WorldView.Infrastructure/Persistence/CoreDomain/SqliteCoreDomainDatabase.Objects.cs` | Transaction-time link derivation, no-reuse, revalidation, stored-set verification, read-path fail-closed projection. |
| `WorldView/src/WorldView.Infrastructure/Persistence/CoreDomain/SqliteCoreDomainDatabase.Assets.cs` | Revision-link-aware orphan scan. |

### Application

| File | Purpose |
|---|---|
| `WorldView/src/WorldView.Application/UseCases/AuthorFirstSliceGeometryUseCase.cs` | New one-step orchestration: validate Map/SR/precision/roles, publish bytes, measure digest, register/resolve Core Asset, mark Verified, call Domain insertion. No direct SQL/Core table write. |

### Tests and ledger

| File | Purpose |
|---|---|
| `WorldView/tests/WorldView.Domain.Tests/Geometry/Foundation01CPublicationRulesTests.cs` | Pure Domain rules: roles, manifest reader, precision, no-reuse, projection, V1/V2. |
| `WorldView/tests/WorldView.Domain.Tests/Objects/FirstSliceGeometryInsertionGateTests.cs` | R1 Domain matrix: three first-slice types reject missing membership/registration/empty manifest; River `reach` rejection; correct geometry accepted; non-first-slice no-membership preserved. |
| `WorldView/tests/WorldView.Infrastructure.Tests/Persistence/CoreDomain/Foundation01CRevisionAssetMigrationTests.cs` | Real SQLite schema/migration invariants and V1 preservation. |
| `WorldView/tests/WorldView.Infrastructure.Tests/Persistence/CoreDomain/Foundation01CRevisionPublicationTests.cs` | Real SQLite one-step POI/River/Landmass writes, rejections, no-reuse and failure injection. |
| `WorldView/tests/WorldView.Infrastructure.Tests/Persistence/CoreDomain/Foundation01CReadIntegrityTests.cs` | SQL tamper negative tests for fail-closed reads. |
| `WorldView/tests/WorldView.Infrastructure.Tests/Persistence/CoreDomain/Foundation01CApplicationOrchestrationTests.cs` | Real file Asset Store + real SQLite Application flow and byte-integrity failures. |
| `WorldView/tests/WorldView.Infrastructure.Tests/Persistence/CoreDomain/Foundation01CReconciliationTests.cs` | Active/old/abandoned/closed/definition-only/orphan reconciliation matrix. |
| `WorldView/tests/WorldView.Infrastructure.Tests/Persistence/CoreDomain/Foundation01CLineageIntegrationTests.cs` | V1→V2, Undo/Redo, branch selection and reopen. |
| `WorldView/tests/WorldView.Infrastructure.Tests/Persistence/CoreDomain/Foundation01CInsertionBoundaryTests.cs` | R1 real SQLite direct low-level `InsertObject` negatives; proves no active object, registration, definition, revision, member, link or cursor advance and preserves Bound reservation. |
| Existing Domain/Infrastructure tests updated | Generic non-first-slice fixtures migrated from `river` to `road`, `settlement` or `lake`; Definition Asset link fixtures use settlement roles; migration count and trigger assertions updated. |
| `plan.md` | Version 2.1; 01C status remains implementation complete / ready for independent re-review. |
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

## 9. Domain / Application / Persistence completion

| Layer | Status | Evidence |
|---|---|---|
| Domain | ✅ | required-roles-only, typed manifest parsing, precision gate, V1/V2 dispatch, V2 composition, complete link projection, no-reuse, and first-slice enforcement at the formal `InsertObject` boundary. |
| Persistence | ✅ | additive migration, composite FKs, transaction-time revalidation, atomic revision/member/link/cursor commit, fail-closed reads. |
| Application | ✅ | `AuthorFirstSliceGeometryUseCase` performs byte publication, hash confirmation, Core Asset registration/verification and Domain publication; no direct Core table writes. |

## 10. Test commands and results

Commands were run from `WorldView/` so `global.json` selects the repository test platform.

```bash
dotnet test WorldView.sln -c Debug --nologo
dotnet test WorldView.sln -c Release --nologo
```

Final local results:

| Configuration | Result |
|---|---|
| Debug | 1083/1083 passed, 0 failed |
| Release | 1079/1079 passed, 0 failed |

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
| 🟡 P2 | No production precision profile exists by design. Formal publication fails closed until DESIGN-EXTENT / PRA-03 adopts one; tests use test-local DB fixtures only. | ✅ Expected design behavior. |
| 🟡 P2 | Application use case is not yet wired to a UI command; this package does not implement UI authoring. | ✅ In scope boundary; UI integration follows separately. |
| 🟡 P2 | Core Asset orphan identification is implemented, but no byte-deletion/collector command was added in this work package. | ✅ Safe boundary: referenced bytes are never collected. |

## 16. READY FOR INDEPENDENT REVIEW

Yes, conditional on the final PR head passing Windows/macOS Debug/Release CI. All FOUNDATION-01C contract paths are implemented and locally verified; the residual risks above are disclosed rather than hidden.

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
