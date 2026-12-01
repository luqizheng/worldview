# MAP-EXTENT-01 Taskbook — Independent Review 01

- **Review result:** ACCEPTED — no blocking findings
- **Review date:** 2026-12-01
- **Target taskbook HEAD:** f1d6cd16b7869748b5a2a37b45c14861d4e452ef
- **Target branch:** work/map-extent-01
- **Base master:** 98163279265d7d9ed8d508fbb7fdd75d773a3e94
- **Review scope:** design/taskbook only; no production code review or implementation claim

## 1. Review conclusion

The MAP-EXTENT-01 taskbook is accepted as a sufficient implementation contract for the next serial work package. It is consistent with the accepted DESIGN-EXTENT r12 / DESIGN-SCENE and Spatial Reference Ownership baseline and correctly maps the new behavior onto the existing Map-owned Initial State revision tree.

No unresolved blocking or non-blocking taskbook findings remain. Implementation may begin only after this taskbook PR is integrated and the branch is refreshed from the resulting master.

## 2. Source-backed checks

| Check | Evidence | Result |
|---|---|---|
| Extent ownership | DESIGN-EXTENT §§4.1–4.3; Map Extent is per-Map Initial State content, not a core_map column, Map Space, Spatial Reference valid_domain, Scene Bounds or camera state. | ACCEPTED |
| Map creation baseline | MapCreation.cs and SqliteCoreDomainDatabase.CreateMapStructure: Map creation atomically creates the profile-free LocalCartesian binding, root History, baseline identity, revision zero and cursor. Revision zero is empty v2. | ACCEPTED |
| Revision model | MapInitialStateRevisions.cs currently carries members but no extent; taskbook adds complete extent state to revision record/snapshot and both append plans. | ACCEPTED |
| Both child paths | MapInitialStateService.AppendRevision and BuildInsertObjectAppend are distinct Domain paths; SQLite uses AppendMapInitialStateRevision and AppendInsertObjectRevisionInDbContext. Both are explicitly covered for parent-extent inheritance. | ACCEPTED |
| Fingerprint versioning | CanonicalJson.cs owns v1/v2 dispatch; persisted schema version controls composition and unknown versions fail closed. Taskbook preserves v1/v2 and adds exact v3 for declared extent. | ACCEPTED |
| Exact decimal behavior | CanonicalJson.Canonicalize routes non-integer JSON numbers through double; taskbook therefore requires invariant decimal TEXT for storage/fingerprint and decimal strings in the optional audit descriptor. | ACCEPTED |
| Persistence authority | ICoreDomainDatabase exposes append operations; SQLite transaction recomputes child fingerprint and operation payload. Taskbook adds transaction-time Map/Spatial Reference and MapExtent validation, so direct port calls cannot bypass the new invariants. | ACCEPTED |
| Schema/migration | Revision entity/model configuration and current migration snapshot are explicit. Taskbook adds four nullable TEXT fields, all-or-none and exact version/shape checks, one forward migration and updated snapshot. | ACCEPTED |
| Trigger preservation | Existing revision immutability is enforced by SQLite UPDATE/DELETE triggers in the revision table. SQLite CHECK-constraint migration may rebuild the table; taskbook explicitly requires trigger preservation/recreation and a migration test. | ACCEPTED |
| Migration baseline | Current master has 10 migrations; both CoreDomainPersistenceTests and CoreDomainInitialMigrationTests assert 10. Taskbook advances to 11 and requires both test paths to be updated. | ACCEPTED |
| Read/Undo/Redo semantics | Existing cursor operations are revision-tree based. Taskbook requires active/historical reads to validate extent and Undo/Redo to resolve it from the selected immutable revision without a second cursor. | ACCEPTED |
| Scope control | Profile Adoption, diagnostics, renderer/camera changes, Theme, WP-40-B1, PRA-03 and PRA-05 are excluded and retain their dependency gates. | ACCEPTED |

## 3. Review observations closed before acceptance

The review pass identified several implementation hazards. They were made explicit in the taskbook before this acceptance:

1. **Audit payload decimal loss:** the canonical JSON writer uses double for non-integer JSON numbers. Extent values in snapshot_replace.extent.from/to are therefore encoded as canonical decimal strings, not JSON numbers.
2. **SQLite trigger loss:** adding CHECK constraints may rebuild the revision table. The migration must preserve/recreate the revision immutability triggers and prove they still reject UPDATE/DELETE.
3. **Persistence-port bypass:** direct AppendMapInitialStateRevision calls must run the same pure extent and Spatial Reference checks against transaction-read facts; service-only validation is insufficient.
4. **Duplicate snapshot property:** MapInitialStateRevisionSnapshot.Extent must be identical to its embedded Revision.Extent, preferably as a derived/read-only projection or from one validated row.
5. **Revision-zero version stability:** StructuralBaselineSchemaVersion remains v2 for empty/extent-less snapshots; v3 is selected only for a declared rectangle. Map creation and EmptySnapshotFingerprint remain unchanged.

## 4. Required implementation boundary

The taskbook's acceptance does not approve Profile Adoption. After MAP-EXTENT-01 implementation, independent code review and Windows/macOS Debug/Release CI must pass before integration. PROFILE-ADOPTION-01 remains the next dependent package; the M1 Profile §3.2 amendment follows it. WP-40-B1 remains gated by both. Theme System remains deferred.

## 5. Limitations of this review

- This is acceptance of the implementation taskbook only.
- No production source, EF migration, SQLite schema, tests or runtime behavior has been changed or verified by this review.
- No build/test claim is made for MAP-EXTENT-01 implementation because implementation has not started.
