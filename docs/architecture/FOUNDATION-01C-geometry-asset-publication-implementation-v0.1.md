# FOUNDATION-01C Geometry Asset Publication — Implementation Report v0.1

- Date: 2026-11-29
- Status: implementation complete; awaiting independent review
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

- Version: 2.0
- Phase 3 status: `FOUNDATION-01A COMPLETE; FOUNDATION-01B COMPLETE; FOUNDATION-01C IMPLEMENTATION COMPLETE / READY FOR INDEPENDENT REVIEW`
- Immediate next action updated to independent review and PR CI verification.

## 7. Modified files and purpose

### Domain

| File | Purpose |
|---|---|
| `WorldView/src/WorldView.Domain/Geometry/GeometryPublicationRules.cs` | New authority for required-roles-only projection, typed manifest parsing, precision gate, link projection, component no-reuse and fingerprint V2. |
| `WorldView/src/WorldView.Domain/Geometry/GeometryAssetEnvelope.cs` | Typed read of `coordinate_precision_profile_id`; malformed envelopes fail closed. |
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
| `WorldView/tests/WorldView.Infrastructure.Tests/Persistence/CoreDomain/Foundation01CRevisionAssetMigrationTests.cs` | Real SQLite schema/migration invariants and V1 preservation. |
| `WorldView/tests/WorldView.Infrastructure.Tests/Persistence/CoreDomain/Foundation01CRevisionPublicationTests.cs` | Real SQLite one-step POI/River/Landmass writes, rejections, no-reuse and failure injection. |
| `WorldView/tests/WorldView.Infrastructure.Tests/Persistence/CoreDomain/Foundation01CReadIntegrityTests.cs` | SQL tamper negative tests for fail-closed reads. |
| `WorldView/tests/WorldView.Infrastructure.Tests/Persistence/CoreDomain/Foundation01CApplicationOrchestrationTests.cs` | Real file Asset Store + real SQLite Application flow and byte-integrity failures. |
| `WorldView/tests/WorldView.Infrastructure.Tests/Persistence/CoreDomain/Foundation01CReconciliationTests.cs` | Active/old/abandoned/closed/definition-only/orphan reconciliation matrix. |
| `WorldView/tests/WorldView.Infrastructure.Tests/Persistence/CoreDomain/Foundation01CLineageIntegrationTests.cs` | V1→V2, Undo/Redo, branch selection and reopen. |
| Existing Domain/Infrastructure tests updated | Generic non-first-slice fixtures moved from `river` to `road`; migration count and trigger assertions updated. |
| `plan.md` | Version 2.0; 01C status changed to implementation complete / independent review. |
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
| Domain | ✅ | required-roles-only, typed manifest parsing, precision gate, V1/V2 dispatch, V2 composition, complete link projection, no-reuse. |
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
| Debug | 1063/1063 passed, 0 failed |
| Release | 1059/1059 passed, 0 failed |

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
| 🟡 P2 | Low-level `ObjectCreationService.InsertObject` still permits a geometry-less first-slice Object when called directly by legacy code. The formal Application authoring entry point requires one-step geometry, and `MapInitialStateService.ValidateMembers` rejects invalid first-slice manifests. A broad Domain-level ban would break 34 existing non-authoring tests that use River as a generic fixture; it was deliberately not forced into this work package. | ✅ Formal authoring path compliant; 🟡 lower-level entry should be tightened in a separate cleanup with fixture migration. |
| 🟡 P2 | No production precision profile exists by design. Formal publication fails closed until DESIGN-EXTENT / PRA-03 adopts one; tests use test-local DB fixtures only. | ✅ Expected design behavior. |
| 🟡 P2 | Application use case is not yet wired to a UI command; this package does not implement UI authoring. | ✅ In scope boundary; UI integration follows separately. |
| 🟡 P2 | Core Asset orphan identification is implemented, but no byte-deletion/collector command was added in this work package. | ✅ Safe boundary: referenced bytes are never collected. |

## 16. READY FOR INDEPENDENT REVIEW

Yes, conditional on the final PR head passing Windows/macOS Debug/Release CI. All FOUNDATION-01C contract paths are implemented and locally verified; the residual risks above are disclosed rather than hidden.
