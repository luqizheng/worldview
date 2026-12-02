# WP-40-B1 I2 — Application Source Snapshot and Asset Loader

- Date: 2026-12-02
- Repository: `luqizheng/worldview`
- PR: #79 — https://github.com/luqizheng/worldview/pull/79
- Branch: `feat/wp-40-b1-i2-application-source-loader`
- Reviewed implementation/CI HEAD: `5fc18a06c7a0338be35fa04894b9330336cdd933`
- Base: I1 merge commit `076d85014e6c955a0a3a84e886d1244216123a41`
- Status: **IMPLEMENTATION COMPLETE — SECOND-PASS TECHNICAL REVIEW ACCEPTED — INTEGRATION PENDING**
- Merge status: **NOT MERGED**

---

## 1. Delivered scope

### 1.1 Application-owned identities

Added two distinct sealed immutable record reference types in `WorldView.Application.Abstractions`:

- `MapInitialStateContentIdentity`: ProjectId, MapId and active Initial State RevisionId. It is not a `WorldStateRevision` alias. CursorVersion is deliberately excluded.
- `SpatialReferenceDefinitionIdentity`: ProjectId, SpatialReferenceId, DefinitionVersion and DefinitionFingerprint.

Both have private constructors and internal Application-assembly factories. The Spatial Reference identity factory rejects an empty ProjectId, blank SpatialReferenceId, DefinitionVersion below 1 and non-lowercase/non-64-character SHA-256 fingerprints.

### 1.2 Immutable source snapshot

Added Application-owned immutable DTOs for:
- active Map/MapSpace and cursor coherence token;
- active Map Initial State and Spatial Reference identities;
- validated active Spatial Reference definition and precision profile;
- declared/undeclared Map Extent;
- Initial State member Object identity and stable Object Type pin;
- geometry manifest facts and content-addressed Asset metadata.

DTO constructors are internal; collection inputs are copied into read-only wrappers. Presentation receives no persistence record, database handle or mutable Object Definition payload.

### 1.3 Synchronous authoritative source read

Added `ReadMapSceneProjectionSourceUseCase.Execute` with no await or Asset I/O. It:
- validates ProjectId/MapId, active Map lifecycle and canonical immutable MapSpaceId;
- reads the active Initial State revision/cursor pair and validates owner/baseline/revision consistency (including the valid initial cursor_version=0 state);
- resolves the active immutable Spatial Reference from the Map binding and validates its canonical fingerprint;
- validates member owner/revision, Object lifecycle/sharing scope, Map registration and stored Object Type semantics/schema pin before descriptor use;
- reads only immutable membership/manifests and required Object identity/type facts; it does not consume current Object Definition payload/hash or Object Type display name;
- validates manifest role/family/dimension/schema structure, active SpatialReferenceId, precision-profile requirement and content-addressed Asset metadata;
- validates a declared extent and carries its exact decimal bounds as an Application DTO;
- re-reads Map and active state at the end and rejects a source mutation/torn snapshot.

### 1.4 Read-only actual Asset loader

Added `LoadMapSceneGeometryAssetsUseCase.ExecuteAsync`. For every referenced component it:
- opens bytes through `IAssetStore.OpenReadAsync`;
- checks the declared byte length while reading and rejects short/overlong streams;
- recomputes SHA-256 from the actual bytes and compares actual length/hash to the immutable Asset descriptor (the source read already proved AssetRecord and manifest content hashes agree);
- strictly decodes UTF-8;
- revalidates member type pins and manifest/SR identities;
- delegates envelope, precision profile, family, dimension and exact Decimal coordinate parsing to I1's `ExactGeometryEnvelopeReader.ReadFirstSlice`;
- returns a complete read-only list only after every referenced Asset succeeds; failures never return partial geometry.

The loader does not call `VerifyAssetIntegrityUseCase` or `ValidateGeometryAssetEnvelopeUseCase`; it does not mutate AssetIntegrityState or persist envelope evidence.

---

## 2. Tests added

- Application loader: valid Point payload preserves exact Decimal coordinates after actual-byte hash/length verification.
- Application loader: rejects actual-byte SHA-256 mismatch, truncated Asset stream, missing Asset stream, malformed envelope, invalid UTF-8 and an envelope bound to a different Spatial Reference.
- Identity tests: Map Initial State identity changes with active RevisionId but has no CursorVersion input; Spatial Reference identity includes DefinitionVersion and DefinitionFingerprint.
- Source snapshot boundary: rejects a Spatial Reference identity owned by another Project.
- SQLite-backed source read: empty Map accepts profile-free Spatial Reference and returns distinct Map Initial State and Spatial Reference identities.
- SQLite-backed source read: unknown Map and empty ProjectId fail closed.

No database schema, migration, new project/assembly, renderer, Presentation, Desktop or CI workflow changes were made.

---

## 3. CI evidence

Implementation CI: run `46836180680` (#917), exact code HEAD `5fc18a06c7a0338be35fa04894b9330336cdd933`. Final branch-head documentation CI: run `46836869389` (#918), exact HEAD `4950dcef9af8a90a5baf49642f6aadca39062181`.

| Platform | Debug | Release |
|---|---|---|
| Windows | **success** | **success** |
| macOS | **success** | **success** |

Each matrix job passed all test assemblies:

| Test assembly | Release | Debug |
|---|---:|---:|
| Application | 200 | 200 |
| Domain | 649 | 649 |
| Infrastructure | 422 | 422 |
| Presentation | 111 | 111 |
| Desktop | 178 | 182 |
| **Total per matrix job** | **1,560** | **1,564** |

Remediation history is retained for traceability:
1. Initial run exposed a missing `WorldView.Domain.Persistence` test namespace import; fixed.
2. Follow-up run exposed the mistaken assumption that the initial Map cursor version must be >=1. The authoritative Map creation contract initializes it to 0; validation now accepts non-negative versions and keeps CursorVersion out of semantic identity.
3. Final implementation run #917 is green on the exact implementation HEAD; Windows Debug/Release and macOS Debug/Release all passed (Application 200, Domain 649, Infrastructure 422, Presentation 111; Desktop 182 Debug / 178 Release).
4. The subsequent documentation-only branch-head commit `4950dcef9af8a90a5baf49642f6aadca39062181` passed run #918 on all four matrix jobs. It contains no production-code changes.

---

## 4. Review boundary

**I2 implementation is complete and CI-verified. A second-pass technical review accepted the bounded I2 scope with no P0/P1/P2 findings.** Review record: `docs/map-engine/WP-40-B1-I2-INDEPENDENT-REVIEW-01.md`.

PR #79 remains open/Draft and unmerged. This report does not authorize merging PR #79 or starting I3. I3 remains blocked until I2 is integrated.
