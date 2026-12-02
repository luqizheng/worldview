# WP-40-B1 I2 — Independent Technical Review 01

- Date: 2026-12-02
- Repository: `luqizheng/worldview`
- PR: #79
- Reviewed implementation HEAD: `5fc18a06c7a0338be35fa04894b9330336cdd933`
- CI: run #917 / `46836180680`
- Scope: Application identities, immutable source snapshot, synchronous authoritative read and read-only Asset loader
- Disposition: **ACCEPTED — I2 ONLY**
- Review type: second-pass technical review; GitHub review is recorded as COMMENT, not APPROVE, because the authenticated account is the PR author

---

## 1. Findings

No P0/P1/P2 finding identified in the bounded I2 diff.

### 1.1 Identity separation

- `MapInitialStateContentIdentity` is a separate sealed immutable record containing ProjectId/MapId/RevisionId. It does not alias `WorldStateRevision` and has no CursorVersion input.
- `SpatialReferenceDefinitionIdentity` is separate and includes ProjectId/SpatialReferenceId/DefinitionVersion/DefinitionFingerprint.
- Both have private constructors and internal Application factories; the latter validates the fingerprint shape.
- Tests cover revision-based equality and Spatial Reference definition version/fingerprint equality.

### 1.2 Source snapshot authority and immutability

- The synchronous use case resolves the active Map, canonical MapSpaceId, active Initial State revision/cursor and immutable active Spatial Reference before minting either identity.
- It validates revision/cursor Project/Map/baseline/revision pairing and permits the valid initial cursor_version=0 state.
- It validates active Map lifecycle, member owner/revision, Object lifecycle and sharing scope, Map registration, Object Type pin and manifest descriptors.
- It does not consume mutable Object Definition payload/hash or Object Type display name.
- It validates the active Spatial Reference fingerprint and the manifest/Asset metadata binding; a profile-free Spatial Reference is accepted only when there are no geometry manifests.
- It copies the declared extent and all projection inputs into Application-owned immutable DTOs. Collections are copied into read-only wrappers; no persistence records or database handles escape.
- A final synchronous Map/state re-read rejects a torn source snapshot.

### 1.3 Asset loading and read-only boundary

- Asset bytes are opened by content hash through `IAssetStore`.
- The loader rejects missing, truncated and overlong streams, recomputes SHA-256 from actual bytes, compares actual byte length/hash, strictly decodes UTF-8 and revalidates the source identities/member pins.
- It reconstructs the immutable Spatial Reference and delegates envelope/profile/family/dimension/exact Decimal validation to I1's `ExactGeometryEnvelopeReader`.
- It returns a complete read-only collection only after all referenced geometry Assets pass; no partial result escapes.
- The read path does not call Asset integrity/evidence write use cases and does not mutate AssetIntegrityState.

### 1.4 Scope discipline

- No database/schema/migration changes.
- No new project/assembly, renderer, Presentation or Desktop changes.
- No worker pool, parallel implementation lane, distributed lock or multi-user architecture.
- I3/I4 scene identity, admission, assembly and publication behavior remain outside this PR.

## 2. CI evidence

Run #917 / `46836180680` passed all four required matrix jobs:

| Platform | Debug | Release |
|---|---|---|
| Windows | **success** | **success** |
| macOS | **success** | **success** |

Per-job test counts:

| Test assembly | Release | Debug |
|---|---:|---:|
| Application | 200 | 200 |
| Domain | 649 | 649 |
| Infrastructure | 422 | 422 |
| Presentation | 111 | 111 |
| Desktop | 178 | 182 |
| **Total** | **1,560** | **1,564** |

All tests passed; zero failed and zero skipped in each matrix job.

## 3. Final disposition

**I2 Application identities + source snapshot + read-only Asset loader: ACCEPTED.**

This review does not authorize merging PR #79. PR #79 remains open/Draft. I3 must not start until I2 is integrated into master through explicit merge authorization.
