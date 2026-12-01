# MAP-EXTENT-01 — Implementation Taskbook

- **Work package:** MAP-EXTENT-01
- **Status:** TASKBOOK ACCEPTED — INDEPENDENT REVIEW 01 PASSED
- **Date:** 2026-12-01
- **Repository:** `luqizheng/worldview`
- **Base branch:** `master`
- **Baseline SHA:** `41b2385dad1d91dc7d25ba3288ce7125d1692002` (PR #61 squash merge; original source audit baseline was `98163279265d7d9ed8d508fbb7fdd75d773a3e94`)
- **Active branch:** `work/map-extent-01-implementation`
- **Accepted design authority:** `docs/map-engine/DESIGN-EXTENT-contract-v0.1.md` r12; `docs/map-engine/DESIGN-SCENE-contract-v0.1.md`; Spatial Reference Ownership V1; `docs/core-domain/FOUNDATION-01-time-zero-baseline-contract-v1.0.md`
- **Predecessor:** DESIGN-EXTENT / DESIGN-SCENE / Spatial Reference Ownership baseline, integrated by PR #60 at `4ef8d1e00799286dc9ec326c36baa0afb4fe712f`
- **Next dependent package:** PROFILE-ADOPTION-01 (must not start until this package is independently accepted, implemented, verified and integrated)

---

## 1. Objective

Implement Map Extent as authoritative, per-Map time-zero Initial State content. Every immutable Initial State revision must carry its complete extent state (a declared rectangle or undeclared/null), and the extent must participate in the revision's content fingerprint. Extent declaration, change and clearing must use the existing revision-tree/CAS/Undo/Redo authority. The active extent is obtained from the same active revision snapshot as Initial State members.

This package includes Domain, persistence, migration, application read projection, and automated verification required to make the capability real. It does **not** implement Profile Adoption, extent diagnostics, viewport camera behavior, or Scene rendering changes.

## 2. Baseline source audit

The following facts were checked against the merged master tree at baseline SHA `98163279265d7d9ed8d508fbb7fdd75d773a3e94` (after PR #60 and the plan update):

| Area | Current source fact | Consequence |
|---|---|---|
| Map identity | `WorldView.Domain/Maps/MapRecords.cs` exposes Map identity, Map Space and nullable Spatial Reference ID; no Map Extent exists on `MapRecord`. | Do not add a mutable extent column to `core_map`. |
| Map creation | `WorldView.Domain/Maps/MapCreation.cs` creates an empty revision-zero baseline with `StructuralBaselineSchemaVersion` and `EmptySnapshotFingerprint`. `SqliteCoreDomainDatabase.CreateMapStructure` writes Map, default profile-free Spatial Reference, root History, Calendar, baseline, revision zero and cursor in one transaction. | Keep revision zero undeclared and preserve the current v2 empty fingerprint. Do not invent an extent during Map creation. |
| Revision model | `Objects/MapInitialStateRevisions.cs`: `MapInitialStateRevisionRecord` has schema version/fingerprint; `MapInitialStateRevisionSnapshot` contains only `Revision` and `Members`; `AppendMapInitialStateRevisionPlan` carries only `Members`. | Add complete extent state to the revision record/snapshot and both child-append plans. |
| Domain edit paths | `Objects/MapInitialStateService.cs`: `AppendRevision`, `BuildInsertObjectAppend`, `Undo`, `Redo`, and `SelectRedoChild` already centralize revision-tree behavior. Member edits currently compute a v2 fingerprint over members only. | Preserve existing public edit semantics; member edits must inherit the parent's extent and use the composition version dictated by the resulting complete state. |
| Persistence boundary | `Persistence/ICoreDomainDatabase.cs` exposes active-state/snapshot reads, append, cursor move and redo selection. SQLite implementations are in `SqliteCoreDomainDatabase.Objects.cs`. | Extend the existing atomic append transaction; do not add a second mutable extent port or cursor. |
| SQLite model | `CoreDomainEntities.cs` defines `CoreMapInitialStateRevisionEntity`; `CoreDomainV1AggregateModelConfiguration.cs` configures revision keys/FKs/checks and immutability triggers. | Add four nullable TEXT columns and closed version/shape checks to the existing revision table. |
| Fingerprints | `Objects/CanonicalJson.cs` defines `InitialStateFingerprint`; v1 and v2 are selected by the persisted revision schema version and unsupported versions fail closed. | Add exact v3 composition while preserving v1/v2 byte-for-byte. Do not change the empty v2 fingerprint. |
| Migration/test baseline | There are 10 EF Core migrations. `CoreDomainPersistenceTests` and `CoreDomainInitialMigrationTests` assert 10. Real SQLite persistence, migration, revision and convergence tests already exist. | Add one forward migration (11 total), update exact count assertions, and add real-SQLite migration/rollback/integrity tests. |
| Application projection | `IMapQueryService.MapSummary` currently exposes only Map ID and display name; its interface comments say no production implementation is registered. | Add the declared-extent projection contract without inventing a parallel read model or building an unrelated map-query subsystem. |

### Existing storage paths that must all be covered

1. `SqliteCoreDomainDatabase.CreateMapStructure`: revision zero remains v2 + null extent.
2. `SqliteCoreDomainDatabase.Objects.AppendMapInitialStateRevision`: Domain and transaction both recompute the child fingerprint and operation descriptor; both must include the complete child extent.
3. The Object insertion transaction path in `SqliteCoreDomainDatabase.Objects.cs` (the `AppendInsertObjectRevisionInDbContext` path): it must copy the parent extent unchanged and persist it atomically with the new member/revision/cursor.
4. `FindMapInitialStateRevisionSnapshot` and `FindMapInitialStateRevisionState`: parse and validate the extent from the exact revision row before returning it.
5. `ListMapInitialStateRevisions`: expose the extent value carried by each revision record.
6. Undo/Redo/redo-child selection remain cursor-only operations; they must return the extent of the newly active immutable revision and must never mutate extent rows.

No Profile Adoption implementation is present in this baseline. This work package must not relax the existing fail-closed geometry publication gate.

## 3. Normative behavior to implement

The accepted design contract is normative. The following is the implementation checklist:

### 3.1 Value and validation

- Add immutable Domain value `MapExtent(decimal MinX, decimal MinY, decimal MaxX, decimal MaxY)`.
- Add `MapExtentRules` for validation, invariant fixed-point formatting and exact parsing/round-trip validation.
- Require `MinX < MaxX` and `MinY < MaxY`; decimal values are exact and must never pass through `double`.
- Require the owning Map to have a bound Spatial Reference. V1 accepts only the supported `world-unit` / `XY` interpretation; no implicit conversion or wrap semantics.
- Do not impose a minimum/maximum Map size, coordinate capability fence, geometry validity domain or camera clamp.

### 3.2 Complete revision state and fingerprint

- Add `MapExtent? Extent` to `MapInitialStateRevisionRecord` and `MapInitialStateRevisionSnapshot`. The snapshot's extent must be the same value as `Snapshot.Revision.Extent` (prefer a derived/read-only projection or construct both from the same validated row; never maintain two independently mutable facts).
- Add `MapExtent? Extent` to `AppendMapInitialStateRevisionPlan` and `ObjectInsertInitialRevisionAppend`.
- Exact persisted schema-version/shape matrix:
  - v1 + null extent: existing v1 composition, immutable read-only lineage.
  - v2 + null extent: existing v2 composition, including revision zero and every extent-cleared child.
  - v3 + declared rectangle: v3 composition.
  - all other versions or shape combinations: reject at SQLite CHECK and fail closed on read.
- Preserve v1 and v2 composition output byte-for-byte. v3 is the v2 body with composition marker `initial-state-fingerprint-v3` and one final canonical line: `extent\tminX\tminY\tmaxX\tmaxY\n`.
- The canonical extent text must be invariant, fixed-point (no exponent), normalized and exactly round-trippable. Never serialize the decimal values through JSON or binary floating point.
- Revision zero remains v2/null and `EmptySnapshotFingerprint` remains unchanged. Keep `MapInitialStateService.StructuralBaselineSchemaVersion` at v2 for empty/extent-less snapshots; introduce a separate explicit v3 constant for declared-extent snapshots. Do not globally switch Map creation or all child revisions to v3.
- A revision with a declared extent uses v3. A child after Clear uses v2. Member edits after a declaration inherit the rectangle and use v3; member edits while undeclared use v2.
- Extend the canonical `snapshot_replace` operation descriptor with optional `extent: { from, to }` only when the extent changes. Absence means inherited unchanged. This payload remains descriptive audit metadata, never replay input and never part of the content fingerprint.
- **Exact descriptor encoding:** `from` and `to` are either `null` or objects whose `minX`, `minY`, `maxX`, `maxY` values are canonical invariant decimal **strings**, not JSON numeric tokens. The current `CanonicalJson.Canonicalize` path routes JSON numbers through `double`; serializing extent coordinates as JSON numbers would reintroduce precision loss even though the descriptor is non-authoritative. Pin this with a high-precision descriptor golden test.

### 3.3 Domain operations

Add to `MapInitialStateService`:

```csharp
DeclareMapExtent(
    ICoreDomainDatabase database,
    Guid projectId,
    Guid mapId,
    Guid expectedActiveRevisionId,
    long expectedCursorVersion,
    MapExtent extent,
    long nowUtcMs)

ClearMapExtent(
    ICoreDomainDatabase database,
    Guid projectId,
    Guid mapId,
    Guid expectedActiveRevisionId,
    long expectedCursorVersion,
    long nowUtcMs)
```

- Both operations are single-purpose: copy the parent member set unchanged, append one immutable child revision and advance the existing cursor using expected active revision + cursor version.
- Declare supports first declaration and changing an existing rectangle.
- Clear returns a declared extent to null. Clearing an undeclared extent is a typed conflict.
- A stale cursor is a typed conflict and writes nothing.
- A direct Domain call for an identical rectangle follows the existing empty-diff behavior; the Application use case must short-circuit an identical re-declaration as a no-op.
- Existing `AppendRevision` and Object insertion paths inherit the active parent's extent without accepting an extent override.
- Undo/Redo and selected redo branches restore the extent naturally by switching the active revision; no special extent cursor logic.

### 3.4 Persistence and migration

- Add four nullable TEXT columns to `core_map_initial_state_revision`: `extent_min_x`, `extent_min_y`, `extent_max_x`, `extent_max_y`.
- Add an all-or-none CHECK and an exact version/shape CHECK for the closed set {1, 2, 3}.
- Add one forward EF migration and update the EF model snapshot in the same change. Because SQLite may rebuild the revision table when adding CHECK constraints, explicitly verify and preserve/recreate `trg_core_map_initial_state_revision_no_update` and `trg_core_map_initial_state_revision_no_delete` after migration; do not silently lose revision immutability triggers during table rebuild.
- Do not modify old migration files or rewrite the initial-schema SQL. Do not add a second extent table, JSON column, Map-level mutable column, sidecar cursor or backfill.
- Existing v1/v2 rows remain null-extent and their fingerprints remain valid. Migration must preserve all current development data and fail/rollback atomically if schema constraints cannot be installed.
- The SQLite append transaction must re-read the active cursor and parent revision, re-read/canonicalize parent members, validate the child extent/version shape, recompute fingerprint and operation payload, insert revision + members + geometry links, advance cursor, validate persisted links, then commit as one transaction. It must also invoke the shared pure `MapExtentRules` validation on transaction-read facts and re-read the owning Map's Spatial Reference binding/definition when the extent changes; public persistence-port calls must not bypass rectangle, unit/axis or bound-reference invariants.
- Test-only malformed rows may be injected only into isolated SQLite fixtures to prove read fail-closed behavior; do not expose production bypasses.

## 4. Implementation sequence (serial)

1. **Domain value + fingerprint:** implement `MapExtent`, `MapExtentRules`, exact v3 fingerprint dispatch/composition and unit tests. Keep v1/v2 golden fixtures unchanged.
2. **Revision model + operation descriptor:** extend record/snapshot/append plans and canonical operation payload. Update Domain member edit and Object insertion append construction to inherit extent.
3. **Domain operations:** implement Declare/Change/Clear with existing cursor CAS and member-copy semantics; add unit tests for validation, no-op boundary, missing Spatial Reference, and stale cursor.
4. **Persistence model:** add EF entity fields, model configuration constraints and generated model snapshot update.
5. **Migration:** add the single forward migration; prove empty-database creation and migration from the current 10-migration schema. Preserve existing rows and fingerprints unchanged.
6. **SQLite transaction paths:** update append, Object insertion append, revision reads and map creation validation. Verify transaction-time recomputation and rollback.
7. **Application projection:** expose `DeclaredExtent` in the existing Map summary/read projection boundary where consumed; do not create an independent extent cache/read model. Keep diagnostics and camera work out of scope.
8. **Integration tests:** run the complete acceptance matrix below against real SQLite and existing Domain/Application test suites.
9. **Independent code review:** review source diff and evidence against this taskbook and the accepted contract; fix all blocking findings before integration.
10. **Platform CI + integration:** Windows/macOS × Debug/Release must pass; merge only after independent acceptance and CI.

## 5. Required tests and acceptance matrix

| ID | Test | Required evidence |
|---|---|---|
| ME-001 | Map creation | revision zero has null extent, schema v2, unchanged empty fingerprint |
| ME-002 | Value validation | degenerate rectangle rejected; valid negative/positive decimal values accepted |
| ME-003 | Decimal canonicalization | fixed-point invariant format; parse/format round trip exact; no double/JSON path |
| ME-004 | Declare | child revision v3, extent persisted, fingerprint includes all four exact values, members unchanged |
| ME-005 | Change | second declared rectangle appends a v3 child and records from/to descriptor |
| ME-006 | Clear | child revision v2/null, members unchanged, from/to descriptor present |
| ME-007 | Clear while undeclared | typed conflict and no durable change |
| ME-008 | Same extent | Application no-op; direct Domain call follows empty-diff revision semantics |
| ME-009 | Member replacement after declaration | child inherits extent and uses v3 |
| ME-010 | Object insertion after declaration | atomic child inherits extent and uses v3 |
| ME-011 | Member replacement while undeclared | child remains null and uses v2 |
| ME-012 | Undo/Redo | extent follows active revision through declare/change/clear and branch selection |
| ME-013 | Stale CAS | no revision/member/cursor mutation |
| ME-014 | Missing Spatial Reference | declaration rejected; no write |
| ME-015 | Frame compatibility | non-V1 unit/axis or missing reference rejected; no implicit conversion |
| ME-016 | Migration from current schema | four columns + both CHECKs; existing v1/v2 rows remain null and fingerprints unchanged; revision immutability triggers still exist and reject UPDATE/DELETE |
| ME-017 | Fresh database | all 11 migrations apply; EF runtime model equals snapshot; no pending model changes |
| ME-018 | Version/shape matrix | v1/v2 + null and v3 + rectangle accepted; v1/v2 + rectangle and v3 + null rejected; unknown versions rejected |
| ME-019 | Read corruption | invalid decimal text, partial extent, unsupported version, version/shape mismatch and fingerprint mismatch fail closed |
| ME-020 | Transaction rollback | injected failure after revision/member/link staging leaves no child revision, members, links or cursor advance |
| ME-020A | Direct persistence-port validation | invalid rectangle, missing/unbound Spatial Reference, unsupported unit/axis and invalid version/shape are rejected even when the caller bypasses `MapInitialStateService` |
| ME-021 | Existing invariants | geometry link integrity, immutable revision triggers, branch Map-owned baseline semantics and all existing migration tests remain green | Include a migration-from-pre-extent database fixture that proves trigger preservation after the migration's actual SQLite DDL path.
| ME-022 | Cross-platform | Windows Debug/Release and macOS Debug/Release build/test matrix passes |
| ME-023 | Snapshot consistency | active and historical snapshots expose `Extent` identical to their embedded revision record; revision listing reports the same persisted value |

No test may assert that content outside the declared extent is invalid, clipped, deleted or excluded from rendering; that behavior is explicitly rejected by the accepted contract.

## 6. Explicit non-goals

- Profile derivation/adoption, provenance schema, Gate M/Q/B3/B4′ implementation (PROFILE-ADOPTION-01).
- Out-of-extent diagnostics and exact advisory classification (separate application diagnostic scope).
- Camera fit, pan/zoom clamping, renderer/Scene changes or SceneBounds persistence.
- Extent as Map Space, Spatial Reference valid_domain, geometry publication bound or Map-level column.
- Theme System, WP-40-B1, PRA-03 or PRA-05.
- Distributed locking, multi-user collaboration, generic concurrency infrastructure or dual-write compatibility paths.

## 7. Risks and review focus

1. **Composition dispatch drift:** schema CHECK and Domain dispatch must use the exact same closed version set; no `>= 2` shortcut may accidentally interpret v3 as v2.
2. **Forgotten child path:** both generic member replacement and Object insertion must inherit extent; missing either would silently clear it.
3. **Read-path incompleteness:** active state, historical snapshot and revision listing must all expose/validate extent; no second read is allowed.
4. **Decimal precision loss:** any JSON, `double`, culture-dependent or exponent-format round trip is a correctness defect.
5. **Atomicity:** extent, revision, members, geometry links and cursor must commit or roll back together.
6. **Migration drift:** generated EF model snapshot, migration, SQLite CHECKs and fresh-bootstrap tests must agree.
7. **Scope creep:** do not implement profile adoption or renderer/diagnostic consumers in this package.

## 8. Delivery report requirements

Record exact baseline/final SHAs, branch/PR, changed files, migration ID, all commands, per-suite test counts/results, Windows/macOS CI run and jobs, independent review findings/disposition, transaction rollback evidence, known limitations, and the exact next package gate.

**Exit state:** MAP-EXTENT-01 is complete only after Domain + persistence + migration + projection + tests are implemented, independent code review accepts the exact HEAD, Windows/macOS Debug/Release CI passes, and the PR is merged. Until then PROFILE-ADOPTION-01 and WP-40-B1 remain blocked.
