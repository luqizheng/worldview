# DESIGN-EXTENT — Map Extent Design Contract V0.1

- Version: 0.1 (revision **r3**, 2026-11-30 — revised per the independent design review of r2: EXT-R3-01…05, dispositions in §16.1)
- Date: 2026-11-30 (r1 2026-11-29; r2 2026-11-30)
- Status: READY FOR INDEPENDENT DESIGN REVIEW (resubmitted after r3) — decisions proposed, not implemented; numeric gates remain closed until product-owner sign-off
- Work package: DESIGN-EXTENT + DESIGN-SCENE (plan.md §10 execution queue, order #10)
- Baseline: master `be78741f29e7c46ddca1fdc1a19d4ea7b47bb08b` (PR #58 merged at `20d6c81`, head `4d36eea`); r2 is committed at `c15fac2` on `design/extent-scene-contracts`. All §2 code facts were re-verified at this SHA for r3.
- Depends on: ME-01-04 V0.1; ME-05-04 V0.1; P2-09-25 V0.1; Map Space and Spatial Reference Ownership Contract V1; FOUNDATION-01 time-zero contract V1.0; FOUNDATION-01A/B/C (implemented); ADR-002/003/004/005; ARCH-01 decisions accepted v1.0
- Companion contract: [DESIGN-SCENE-contract-v0.1.md](DESIGN-SCENE-contract-v0.1.md) — Geometry/Render Bounds and scene-side consumption of Map Extent are defined there by reference to this document

## 1. Problem statement

The product needs an authoritative, formal notion of "how much of the world this Map covers":

1. WP-30C shipped fit-to-window only for the transient demo fixture; formal maps have no authoritative extent, so the status bar states honestly that map size is unavailable. A formal source of "default view" and "map size" is missing.
2. PRODUCT-01 E2E-02 requires the canvas to render "its defined background and map extent/state"; the smallest correct map extent contract is PRODUCT-01 open question #3.
3. FOUNDATION-01A deliberately shipped a coordinate frame **without** a precision profile and **without** a finite valid extent, and gated both numeric decisions on this work package. The first-slice geometry insertion gate (`FirstSliceGeometryInsertionGate`) requires a precision profile, so formal POI/River/Landmass publication currently fails closed.
4. ME-05-04 §5.1 and P2-09-25 §5 derive the LocalCartesian precision profile **from the declared world extent and smallest meaningful feature size** — the extent and a correct numeric model must exist before precision values can be justified.
5. Map creation and content editing are already formal, revision-tracked operations; an extent design that bypasses that history model would create a second, contradictory edit authority.

This contract defines what Map Extent **is**, where it **lives**, how it is **created, inherited, changed, cleared and validated**, the **numeric model of precision** it feeds, and which numeric decisions remain open.

## 2. Existing code facts (re-verified at master `be78741`)

1. `MapRecord` (`WorldView.Domain/Maps/MapRecords.cs`; table `core_map`) carries `MapId`, `ProjectId`, `MapSpaceId` (immutable string identity), `SpatialReferenceId` (nullable one-time binding), `MapName`, `LifecycleStatus`, timestamps. **No extent/bounds field exists anywhere in Core Domain.**
2. `SpatialReferenceDefinitionRecord` (`MapSpatialReferenceOwnership` migration, table `core_spatial_reference`) is an immutable, project-scoped definition with `ValidDomainJson` (currently forced to `"{}"` for the built-in default), `WrapBehavior`, optional `CoordinatePrecisionProfileRecord`. Its fingerprint covers the whole definition.
3. `SpatialReferenceRules.ValidateDefaultLocalCartesian` **rejects** any default definition that carries a precision profile or a non-empty valid domain: Map creation requires the canonical 2D Local Cartesian / XY / `world-unit` frame "without an invented precision profile or finite extent".
4. The Spatial Reference ownership contract V1 §2 rule 4 states explicitly: "A Map Space is not a viewport, working scope, Map Extent, zoom level, tile set, or renderer coordinate cache." §3 rule 4 allows **multiple Maps to share one immutable definition** — therefore a per-Map extent cannot be stored inside the shared definition.
5. Map creation (`MapRules.CreateMap`) atomically produces Map + default Spatial Reference + root History + default Calendar + day-zero Configuration + Initial State baseline identity + empty revision zero + active cursor. The revision-zero fingerprint (`MapInitialStateService.EmptySnapshotFingerprint`) is the v2 empty-snapshot constant and is deterministic over an empty member set.
6. The formal content edit paths are in `MapInitialStateService`: `AppendRevision` (replace the member set) and `BuildInsertObjectAppend` (Object insertion with an Initial State membership). Each appends an immutable child revision behind expected active-revision/cursor CAS; both build the child from (parent members, new members) and neither carries any extent-like state today. Undo/Redo are cursor moves over the revision tree (ADR-003/004; FOUNDATION-01B).
7. **The Initial State baseline is Map-owned.** One baseline, one revision tree and one cursor exist per Map; Branches resolve the same Map time-zero baseline through Map lineage and no row is copied at fork (time-zero contract §10; `MapInitialStateService` documentation).
8. **One operation kind exists.** Every non-root revision has `operation_kind = 'snapshot_replace'`; `operation_payload_json` is a canonical, descriptive diff (`added`/`removed`/`updated` + parent/child fingerprints) that is "never replay input" (FOUNDATION-01B §4; `InitialStateRevisionRules`). Empty-diff edits are not specially rejected by the Domain service (the caller decides).
9. **Fingerprint composition dispatch** (`InitialStateFingerprint.Compute`) is by the revision's own persisted `baseline_schema_version`: `1` → v1 composition, `2` → v2 composition (`InitialStateFingerprintV2`), anything else → `CoreDomainDataException`. All revisions written by current code are v2 (`StructuralBaselineSchemaVersion = 2`), including revision zero and children of v1 parents. Committed revision rows are protected by UPDATE/DELETE triggers.
10. `FirstSliceGeometryInsertionGate` (FOUNDATION-01C-R1/R2) requires, at `ObjectCreationService.InsertObject`: Map registration + complete required-geometry membership + Map Spatial Reference **with precision profile** + verified same-Project Asset + persisted envelope evidence whose `axis_order`/`unit` equal the Map Spatial Reference's. Without an adopted profile this gate rejects every first-slice insertion — by design.
11. **Precision profile record.** `CoordinatePrecisionProfileRecord` holds `ProfileId`, `Version`, `CoordinateUnit`, `AxisOrder`, `NumericRepresentation` (a free identifier of ≤ 64 characters), `MaximumAbsoluteQuantizationError` (`decimal`), `RoundingMode` (`System.MidpointRounding`), `MinimumAuthoringTolerance` (`decimal`), `SmallestMeaningfulFeatureSize` (`decimal`). The decimals are persisted as invariant **TEXT** columns with an all-or-none CHECK. Today's validation checks presence, unit/axis match and positivity only: no relation among the values is enforced and `NumericRepresentation` has no defined semantics. **The record stores no decimal-place count.**
12. **Geometry numbers.** Envelope coordinates are validated as finite values via `JsonElement.GetDouble()`; no quantization, decimal-place rule or domain check is applied (`GeometryAssetEnvelope`: "精度量化 … 待 spatial-reference 契约关门（P2-09-25 §5）"). Asset bytes are supplied by the caller and hashed as-is; no production geometry writer exists yet (the gate is closed). The Domain canonical JSON writer re-emits non-integer numbers through `double` (`WriteNumberValue(value.GetDouble())`), so it is **not** decimal-preserving.
13. Geometry families are closed to `point`, `line_string`, `polygon`, `multi_point`, `multi_line_string`, `multi_polygon`, `curve`; unit `world-unit` only; axis order `XY`/`YX`.
14. The identifier `extent` already exists in the Domain as a **Landmass geometry role** (`location`/`centerline`/`extent` CHECK vocabulary in `core_map_initial_state_revision_asset`). This is unrelated to Map Extent; naming in this contract is chosen to avoid collision (§5.9).
15. Presentation: `SceneSnapshot` carries no map bounds/extent; `ViewportCamera`/`ViewportTransform` (Desktop, internal) are world/logical-pixel presentation state, never persisted; `ViewportDemoScene` carries fixed demo-extent constants used only by `FitCamera` for the demo fixture. The demo renderer converts **world** coordinates to `float` before the canvas matrix (§8.2, quantity 4).
16. Time zero is `HistoricalTime.Epoch`: a null time input resolves to the epoch, and the day-zero Calendar Configuration is created with `EffectiveFrom = HistoricalTime.Epoch`.
17. Ten EF migrations exist on master; `CoreDomainPersistenceTests` asserts `10` rows in `__EFMigrationsHistory`.

## 3. Dependency contracts

| Contract | What it fixes for this design |
|---|---|
| ME-01-04 V0.1 §3.2, §17 | Four-way separation: **Map Extent** (formal spatial coverage of the Map) vs Working Scope vs Canvas View vs Export Area; "Extending Map Extent is a formal authoring operation"; analysis must never silently expand it; boundary assumptions are marked, not silently enforced. §17 leaves "maps with intentionally incomplete or unknown outer boundaries" open. |
| ME-05-04 V0.1 §5.1, §5.3 | Precision is per-reference; the LocalCartesian profile is derived from declared world extent + smallest supported feature size; quantization error ≤ 1/10 minimum authoring tolerance; precision categories must remain separate. |
| P2-09-25 V0.1 §5, §7 | Coordinates are stored as canonical decimal numbers with a declared **maximum absolute** quantization error, rounding mode and domain validation; serializer changes that alter bytes require a format version change or an explicit canonicalization migration. |
| Spatial Reference Ownership Contract V1 | Map Space identity ≠ Map Extent; valid domain belongs to the immutable Spatial Reference definition; definitions are shareable and immutable; binding is one-time. |
| FOUNDATION-01 time-zero contract V1.0 | Invariant 7: "A revision is a complete, deterministic representation of the Map's time-zero state"; §10: Branches resolve the same Map time-zero baseline; no copy per Branch. |
| FOUNDATION-01B §4, §7, §9 | One edit = one revision = one descriptor, `operation_kind = 'snapshot_replace'`; the fingerprint composition "must version deliberately; it must not silently reinterpret an existing fingerprint"; schema migration may replace the storage shape; useful development state is preserved rather than silently dropped. |
| FOUNDATION-01A | Coordinate frame separated from precision policy; profile adoption path = "appropriate design and migration" once DESIGN-EXTENT/PRA-03 accepted. |
| ADR-003 (command playback) | 修改三维独立：execute / existence / warning are independent dimensions. |
| ADR-004 | Undo/Redo = operation records on strict stack semantics; the revision chain is the authoritative recovery model. |
| ADR-005 | A Branch forks world history at `parent_at`; it does not copy ancestors; a fork is another history, not a version. |
| Renderer Contract & Scene Model V0.1 §4.1/4.3 | `DomainEnvelope`/`MapEnvelope` conceptual wrappers; SceneBounds belongs to the scene snapshot, not to Map Extent. |

## 4. Ownership decisions

### 4.1 What Map Extent is

**Map Extent is the formal, rectangular spatial coverage of one Map in Map Space** — a closed axis-aligned bound `[MinX, MaxX] × [MinY, MaxY]` expressed in the Map's active Spatial Reference (unit, axis order). It answers "what part of the world does this Map formally cover" and is the anchor for default viewport framing, extent-aware diagnostics, and (later) export defaults.

### 4.2 Where it lives (decision)

**Map Extent is time-zero Initial State: a historical fact owned by the Map's root History, carried as complete state by every Initial State revision, and changed only by appending an immutable revision behind the active-revision/cursor CAS.**

Concretely:

- **Every revision carries its complete extent state** — a rectangle, or "undeclared" (NULL). A revision is a complete representation of the time-zero state (time-zero contract invariant 7); there is no "extent unchanged, look at the parent" rule.
- Revision zero is **undeclared**. Map creation invents nothing (FOUNDATION-01A / M1-Profile §5.2 constraint preserved).
- Edits that do not touch the extent **inherit the parent's extent unchanged** (§5.3, rule E2).
- Declaring, changing or clearing the extent is a formal Domain operation that appends a child revision; a declared extent is bound into the revision content fingerprint (composition v3, §6.2).
- The active extent is read by resolving the active revision — the same authoritative read path as members, never a second read model.
- Undo/Redo and redo-branch selection apply to extent changes exactly as to member changes.
- Branches own no extent of their own: the baseline is Map-owned and every Branch resolves the same active revision (§5.8).

### 4.3 What it is not

- **Not Map Space** (ownership contract V1 rule 4): Map Space is the unbounded continuous domain with stable identity `map_space_id`; the Extent is a formal fact *inside* it and can be absent.
- **Not the Spatial Reference `valid_domain`**: the definition is immutable and shareable across Maps; a per-Map fact would break sharing or force definition-version churn per Map. `valid_domain` remains the reference's own declared interpretation domain and stays `"{}"` in V1.
- **Not a `core_map` column**: a mutable map-level bound outside the revision chain would be a formal fact that Undo cannot revert — a second edit authority contradicting ADR-003/004 (rejected; §7).
- **Not Scene Bounds**: Geometry Bounds and Render Bounds are derived presentation data (companion DESIGN-SCENE contract §5.5); they may exceed a declared extent (content outside a declared extent still renders) and are never written back as formal extent.
- **Not camera/zoom state**: `ViewportCamera` stays Desktop presentation state (WP-30C); extent influences only default framing, never formal geometry.
- **Not the Landmass `extent` geometry role**: same word, different concept; no schema or vocabulary coupling (§5.9).

### 4.4 Relation to Working Scope / Canvas View / Export Area (ME-01-04 §3.2)

| Concept | Nature | Persisted? | Changed by |
|---|---|---|---|
| Map Extent | formal Initial State fact, complete per revision | yes — per revision | Domain extent operation (declare / clear) |
| Working Scope | authoring/analysis context | no (V1: ephemeral) | user navigation/analysis |
| Canvas View | camera + viewport rect | no (Desktop session state) | pan/zoom/resize |
| Export Area | output selection | deferred to Phase 11 layout contract | export workflow |

## 5. Design

### 5.1 Extent value model

```
MapExtent (Domain, immutable value):
  decimal MinX, MinY, MaxX, MaxY     // exact decimal; never binary floating-point
```

- Axis order is **not re-stated**: the extent is interpreted under the Map's bound Spatial Reference (`XY` in V1; a `YX` conversion workflow would re-declare the extent as part of that formal conversion).
- `decimal` is chosen to match the precision-profile storage rule ("Decimal values are used so the profile itself never passes through binary floating-point during validation or persistence") and because an extent is a hand-declared bound, not computed geometry.
- **Persistence is four invariant-decimal TEXT columns, not a JSON document** (r3 change). The Domain canonical JSON writer is not decimal-preserving: it re-emits every non-integer through `double` (`WriteNumberValue(value.GetDouble())`), so a `map_extent_json` column built with `CanonicalJson.Canonicalize` would silently route the extent through binary floating point. Four TEXT columns (`extent_min_x` … `extent_max_y`) mirror the profile discipline exactly and are trivially CHECK-able (§6.2).
- Extent values are **not quantized to the precision-profile grid** in V1: they are exact decimals within `System.Decimal` range. Requiring grid alignment is not needed by any consumer and would add a rejection rule without a product reason (revisit if diagnostics show noise).
- `MinX < MaxX` and `MinY < MaxY` (non-degenerate rectangles). No zero-width/zero-height extents in V1.
- No wrapping semantics in V1 (`WrapBehavior.None` is forced on the built-in reference); a wrap-aware extent needs a separate design and is rejected here.

### 5.2 Initialization

- Revision zero: extent **undeclared**.
- The first extent declaration is an explicit authoring operation (typically the creator's first action after creating a map, or a guided-initialization step — Phase 6/10 workflows may propose a candidate extent, but adoption goes through the same formal operation).
- Until declared: map size is "not declared" — the UI says so (current WP-30C status-bar honesty), and fit-to-window falls back to scene content bounds (companion contract §5.5) or the neutral default camera.

### 5.3 Revision extent semantics (r3 — EXT-R3-02)

**Rule E1 — complete state.** Each revision stores the complete extent state of that revision: a rectangle or undeclared. It is never derived from "this operation's diff".

**Rule E2 — inheritance on member edits.** The two member-edit entry points — `AppendRevision` (replace the member set) and the Object-insertion append (`BuildInsertObjectAppend`) — take the extent from the parent (active) revision and write it unchanged into the child. Neither accepts an extent argument, so a member edit **cannot** reset, alter or clear the extent. Adding, modifying or deleting objects after a declaration therefore yields children that still carry the declared extent.

**Rule E3 — extent edits are single-purpose.** Two Domain operations change only the extent and copy the parent's member set unchanged:

```
DeclareMapExtent(projectId, mapId, expectedActiveRevisionId, expectedCursorVersion, extent, nowUtcMs)
  → declare (from undeclared) or change (from declared) a rectangle
ClearMapExtent(projectId, mapId, expectedActiveRevisionId, expectedCursorVersion, nowUtcMs)
  → return to undeclared
```

Neither accepts a member argument, so an extent edit cannot change content. An edit that changes both is not offered in V1.

**Rule E4 — one edit, one revision, one descriptor.** All four paths produce one child revision with `operation_kind = 'snapshot_replace'`. FOUNDATION-01B §4 closes the operation vocabulary to this single kind; **no new operation kinds are introduced** (r2's `map-extent-declared`/`map-extent-changed` kinds are withdrawn). The canonical operation payload keeps `added`, `removed`, `updated`, `parentFingerprint` and `childFingerprint`, and gains an optional `extent` member:

- absent ⇒ the child inherits the parent's extent unchanged;
- present as `{ "from": <rectangle-or-null>, "to": <rectangle-or-null> }` for declare, change and clear.

As today, the payload is descriptive metadata, never replay input, and is not part of the content fingerprint.

**Rule E5 — empty diff.** An edit whose child content equals its parent follows the existing 01B rule: the Domain service does not specially reject empty-diff edits. The Application use case therefore treats an identical re-declaration as a no-op *before* calling Domain. `ClearMapExtent` on an already-undeclared extent is rejected as a typed conflict (there is nothing to clear).

**Explicit clearing in V1: supported** (Rule E3). "Undeclared" is a meaningful state — ME-01-04 §17 explicitly anticipates maps with unknown or incomplete outer boundaries — and without a clear operation it would be reachable only through Undo. Once later edits exist, a mistaken declaration could never be fully retracted, only replaced by another rectangle; and the undeclared fallback for fit-to-window would be lost permanently. The cost is one service entry point and no schema. Whether the UI exposes it is a separate product decision; the Domain operation exists either way. Follow-up constraint: a future bulk "reset map" or guided re-initialization must go through the same operation, never through a direct write.

### 5.4 Validation rules

1. Finite, `MinX < MaxX`, `MinY < MaxY` (§5.1); each value is representable as an exact invariant decimal and round-trips text → value → text identically.
2. The Map has a bound Spatial Reference (fail-closed otherwise — a Map cannot declare an extent with no coordinate interpretation).
3. Unit/axis compatibility: in V1 the closed envelope vocabulary restricts the default reference to `world-unit`/`XY`; the extent is declared in exactly that unit and axis order. No unit conversion is performed implicitly.
4. **No minimum or maximum map size is adopted by this contract.** Numeric limits are product decisions (§9, open item N1) and remain ungated until sign-off; the validator is structured so a future adopted limit is one bounded rule addition, not a schema change.
5. The target revision's persisted composition version must match its extent shape (§6.2).

### 5.5 Objects outside a declared extent (r3 — EXT-R3-03)

Per ADR-003's independent dimensions (execution / existence / warning):

- **Existence is independent of extent.** Formal objects outside a declared extent are valid formal content; they render (scene bounds are content-derived, companion contract §5.5). Shrinking or clearing the extent never deletes, clips or rejects existing objects, and no migration- or cascade-style reconciliation runs.
- **Warning dimension.** An object whose content envelope (the geometry bounds of its components — formal coordinates only, no ink) lies **entirely outside** the declared extent produces a structured, non-blocking diagnostic at the application boundary; partial overlap produces none. The warning is advisory state — not a Domain rejection and not persisted as formal history.
- **Classification.** The envelope is entirely outside when it is disjoint from the closed extent rectangle on at least one axis. Let `d` be the gap beyond the boundary along that separating axis. The diagnostic is reported iff `d > σ`, where `σ` is the **advisory comparison slack** defined in §8.5. `σ` is a classification threshold, not an error, and it is not part of the formal geometry error budget.
- **Where the arithmetic lives.** The comparison is performed only in the application layer (insert confirmation and read time). The formal Domain layer performs no extent comparison at all.
- Rationale: ME-01-04 requires boundary assumptions to be *marked*, not enforced silently; hard rejection would make the extent a precondition for content and would convert an advisory world-model fact into an edit blocker. The alternative (hard reject) is recorded in §7 as the rejected option.
- Insertion while **undeclared**: no extent diagnostic is produced (there is nothing to compare against); declaring an extent later that leaves existing content outside surfaces the warning at declaration review time, never retroactively against past operations.

### 5.6 Camera navigation impact

- **No hard clamping in V1.** Panning/zooming beyond the extent is not blocked; the camera remains free presentation state. Clamping policy belongs to ME-06/PRA-03 interaction design and is explicitly deferred.
- **Defaults only, not freedom:** when an extent is declared, "fit to map" centers on the extent rectangle with a margin and derives zoom from it (replacing the current demo-only `FitCamera` for formal maps); when undeclared, the existing fallbacks apply (scene content bounds → neutral default camera).
- The renderer may optionally draw an extent frame later as a **presentation-only overlay** (explicit `presentation:` provenance per Renderer Contract §4.2); V1 scene content does not include it.

### 5.7 Precision profile adoption path (the fail-closed gate)

This contract fixes the **mechanism, ownership and numeric model** of the precision profile but does **not** adopt numeric values (§9, open items N1–N6; model in §8):

1. Ownership stays where FOUNDATION-01A put it: an immutable, versioned `CoordinatePrecisionProfileRecord` attached to the Spatial Reference definition; all-or-none persistence; fingerprint-covered.
2. Adoption is a formal, provenance-recorded act: a new immutable definition **version** bound to the Map via the existing conversion workflow — never an in-place mutation of a referenced definition (ownership contract V1 §3 rule 6).
3. Derivation input order is fixed: **declared extent first, then smallest meaningful feature size, then quantization error ≤ 1/10 tolerance** (ME-05-04 §5.1 + P2-09-25). Declaring the extent is therefore the prerequisite for a *justified* profile on a LocalCartesian map; adopting a profile without a declared extent requires the product owner to justify a default extent-independent profile explicitly (recorded as open item **N4**).
4. Until adoption, `FirstSliceGeometryInsertionGate` keeps failing closed, and Field Revision publication keeps requiring the profile — unchanged behavior, unchanged tests.
5. Numeric profile values are **not set by this document**: they must come from representative World/Region/Locality/Site fixtures and platform tests (ME-05-04 §11 gate 1). Only test-local DB fixtures may install a test profile (plan.md §12), unchanged.

### 5.8 Interaction with map creation and branches

- `MapRules.CreateMap` is **unchanged**: the built-in reference still ships with `ValidDomainJson = "{}"` and no profile; revision zero is still the undeclared v2 empty snapshot with the same constant fingerprint. `ValidateDefaultLocalCartesian` keeps rejecting invented profiles/extents **at creation**. This rejection targets creation-time invention, not later formal declaration through §5.3 — no conflict.
- **Branches (corrected in r3).** The Initial State baseline is Map-owned: a Branch forked at any history boundary resolves the same Map baseline and the same active revision, whatever extent that revision carries. Time-zero extent is therefore identical across all Branches of a Map; a later time-zero extent edit is visible through every Branch's time-zero resolution; and no row is ever copied at fork (ADR-005 closed-boundary inheritance; time-zero contract §10). r2's statement that "extent changes after the fork are branch-local history" described post-zero Commands, which are out of V1 scope and are not modelled here.
- Checkpoint/reconstruction semantics are inherited from the revision model; no extent-specific replay rule is introduced.

### 5.9 Naming

The Domain-side type is `MapExtent`; persistence columns are `extent_min_x`, `extent_min_y`, `extent_max_x`, `extent_max_y` on the revision table. The existing `geometry_role = 'extent'` CHECK vocabulary is **not** renamed (it is asset-envelope vocabulary frozen by FOUNDATION-01C-R2.2) — the collision is documentation-managed: "Map Extent" always means this contract's concept; bare "extent" in geometry contexts continues to mean the Landmass role.

## 6. Data structures and interfaces

### 6.1 Domain

```csharp
public sealed record MapExtent(decimal MinX, decimal MinY, decimal MaxX, decimal MaxY);   // validated value
public static class MapExtentRules          // Validate; FormatInvariant; Parse (exact round-trip)

// MapInitialStateService — all behind expected active-revision/cursor CAS:
//   AppendRevision(...)                 unchanged signature; child extent = parent's extent (rule E2)
//   BuildInsertObjectAppend(...)        unchanged signature; child extent = parent's extent (rule E2)
//   DeclareMapExtent(projectId, mapId, expectedActiveRevisionId, expectedCursorVersion, extent, nowUtcMs)
//   ClearMapExtent(projectId, mapId, expectedActiveRevisionId, expectedCursorVersion, nowUtcMs)

// MapInitialStateRevisionRecord / MapInitialStateRevisionSnapshot gain:
public MapExtent? Extent { get; init; }     // null = undeclared; complete state of this revision

// AppendMapInitialStateRevisionPlan and ObjectInsertInitialRevisionAppend gain:
public MapExtent? Extent { get; init; }     // the child's complete extent state (shape decides the version)
```

### 6.2 Persistence and fingerprint versioning (r3 — EXT-R3-05)

**Storage.** Four nullable TEXT columns `extent_min_x`, `extent_min_y`, `extent_max_x`, `extent_max_y` on `core_map_initial_state_revision`, with two CHECK constraints: all-or-none (all four NULL or all four non-NULL) and version/shape consistency (below). One forward migration plus the regenerated model snapshot (EF rule: model change ⇒ migration + snapshot together); the migration-count assertion moves from 10 to 11. No backfill: existing rows are all extent-less and stay valid as they are. No changes to `core_map`, `core_spatial_reference` or any asset table.

**Fingerprint v3.** A declared extent must be covered by the read-path verification (a tampered extent that no fingerprint covers would be served as truth). FOUNDATION-01B §7 forbids silently reinterpreting an existing composition, so the extent gets a deliberate new composition:

```
initial-state-fingerprint-v3
  = the v2 body (composition marker replaced, same member / manifest / link sections)
  + one extent line:  "extent" TAB minX TAB minY TAB maxX TAB maxY NEWLINE   (invariant decimal text)
```

**Version is determined by content shape, never by write time:**

| Persisted `baseline_schema_version` | Extent shape | Written by | Read path |
|---|---|---|---|
| 1 | none (column did not exist) | legacy builds only — never by current code | v1 composition (pre-existing arm, untouched by this contract) |
| 2 | undeclared (all four NULL) | every extent-less revision, before **and after** this change — including every revision zero and every child of a `ClearMapExtent` | v2 composition (live, not legacy) |
| 3 | declared | every revision that carries a rectangle | v2 composition + extent line |

The rule is enforced as a storage invariant: `CHECK ((baseline_schema_version >= 3 AND extent declared) OR (baseline_schema_version < 3 AND extent undeclared))`, and the read path additionally treats a shape mismatch as committed-data corruption (`CoreDomainDataException`). `MapInitialStateService.EmptySnapshotFingerprint`, Map creation and the migration's treatment of revision zero are therefore **unchanged**, and mixed chains (v2 → v3 on declaration, v3 → v2 on clear, v3 → v3 on inherited edits) follow lineage by parent ID exactly as v1 → v2 chains do today.

**Evaluation requested by EXT-R3-05** — "is there still a need to keep a v2 read branch?" — is recorded with its data inventory and rejected alternatives in §16.3. In short: v2 is not a historical version under the shape rule; it is the live composition of every extent-less revision, so this contract adds exactly one read arm (`3`) and **no compatibility layer, no legacy branch, no backfill and no dual-read**.

### 6.3 Application / read projection

- The map read model (used by the workspace UI) gains `MapExtent? DeclaredExtent` resolved from the active revision; "undeclared" is a distinct state, not null-as-zero.
- Extent diagnostics (§5.5) are application-layer evaluation over (declared extent, object envelope) — computed at insert-confirmation/read time, never persisted as formal history.

### 6.4 Presentation consumption

Defined by the companion contract (DESIGN-SCENE §5.5, §8): the Application supplies the declared extent (or its absence) from the active-revision read as a default-framing input; Geometry/Render Bounds remain independent.

## 7. Alternatives considered and rejected

| Option | Why rejected |
|---|---|
| **A. `core_map` extent columns (map-level metadata)** | A formal authoring fact outside the revision chain: Undo cannot revert it; needs its own concurrency mechanism; creates a second content-edit authority contradicting FOUNDATION-01B/ADR-003/004. |
| **B. Spatial Reference `valid_domain`** | Definitions are immutable and shared across Maps (ownership contract V1 §3 rule 4); per-Map extent would force definition-version churn and break sharing. `valid_domain` semantically means "where this reference's interpretation is valid", not "what this Map covers". |
| **C. Default extent at creation (e.g. fixed rectangle)** | Violates FOUNDATION-01A/M1-Profile: "do not invent a frame rectangle"; invents a world fact no creator stated; would also pre-empt the extent→precision derivation with an arbitrary number. |
| **D. Hard-reject objects outside a declared extent** | Converts an advisory boundary into an edit blocker; makes extent a precondition for content; conflicts with ADR-003's independent existence dimension and ME-01-04's mark-don't-silently-enforce philosophy. Kept as a future policy option only if product evidence demands it (N6). |
| **E. Presentation-owned extent (viewport fixture like the demo constants)** | A derived cache would own a formal world fact; renderer reading/writing formal truth violates the architecture boundary (plan.md §2.2). |
| **F. Extent only on the revision that declares it; other revisions NULL** (r2 wording) | A member edit would silently reset the extent to undeclared, contradicting time-zero invariant 7 (a revision is a complete representation) and rule E1. |
| **G. Extent-less children written as "extent unchanged" deltas** | Requires parent traversal to resolve state, breaks "each revision verifies independently" and adds a resolution rule for no benefit; complete state costs four nullable columns. |
| **H. Single `map_extent_json` column via `CanonicalJson.Canonicalize`** | The canonicalizer re-emits non-integer numbers through `double`; the extent would pass through binary floating point, contradicting §5.1 and the profile discipline. |
| **I. New operation kinds (`map-extent-declared` / `-changed` / `-cleared`)** | Amends the closed FOUNDATION-01B §4 vocabulary and the one-operation-per-revision invariant for no gain; `snapshot_replace` plus an `extent` member in the descriptive payload expresses the same transition. |
| **J. All new revisions written as v3, v2 retained as a legacy read arm** (r2 wording) | Turns a live composition into a legacy one, needs a new v3 empty-snapshot constant, changes Map creation and makes every chain mixed — more concepts for no benefit (§16.3). |
| **K. Retire the v1/v2 read arms (unsupported ⇒ fail closed)** | Every existing developer map has a v1 or v2 revision zero; retiring the arms makes every existing project unreadable. It buys nothing over the shape rule (same number of arms) and contradicts 01B §9 ("preserves useful development state"). |

## 8. Numeric model of the precision profile (r3 — EXT-R3-01 and EXT-R3-03)

Numeric decisions N1–N5 may only be adopted from measured evidence, never invented. This section fixes the **model** (what each quantity means and how it is derived) and the **fixture plan** that must produce the evidence. It adopts **no numeric values**; every number below is a derivation demonstration.

### 8.1 What the profile record holds

`CoordinatePrecisionProfileRecord` is the existing, implemented home of the policy (§2 item 11). r3 closes its semantics without adding fields:

- `NumericRepresentation` gets a **closed V1 vocabulary** for LocalCartesian: `decimal-fixed/<p>` with integer `p ≥ 0` — coordinates are stored as exact decimal numbers with at most `p` fractional digits. Any other token is rejected until a later design adds a representation.
- `Q = MaximumAbsoluteQuantizationError`, `t = MinimumAuthoringTolerance` and `s = SmallestMeaningfulFeatureSize` are absolute lengths in the coordinate unit, and must satisfy the sourced relation `Q ≤ t / 10` (P2-09-25 §5). Today's validator enforces no relation; adding it belongs to the profile-adoption package.
- The profile does not store `p`; `p` is carried by the representation token and must be consistent with `Q` (§8.3, step 2).

### 8.2 The four quantities

P2-09-25 §5 recommends storing coordinates as canonical decimal numbers with a declared maximum absolute quantization error. r2 conflated this with a magnitude-dependent step. The corrected model has four distinct quantities:

| # | Quantity | Symbol and definition | Arises at |
|---|---|---|---|
| 1 | Decimal quantum | `q = 10^-p`: the smallest difference between two stored coordinate values. **Uniform over the whole domain — it does not depend on coordinate magnitude.** | storage representation |
| 2 | Maximum rounding error | `e_q`: bound on `abs(stored − authored)`. `q / 2` for round-to-nearest modes (`ToEven`, `AwayFromZero`); `q` for directed modes (`ToZero`, `ToPositiveInfinity`, `ToNegativeInfinity`). The profile must deliver `e_q ≤ Q`. | authoring → storage |
| 3 | Decimal → Double conversion error | `e_c(x) ≤ ½ ulp(x) ≤ u · abs(x)` with `u = 2^-53 ≈ 1.1102 × 10^-16`, for a correctly rounded conversion of the stored decimal text to IEEE-754 binary64. Over a domain bounded by `M` (largest coordinate magnitude): `e_c ≤ u · M`. | storage → any binary64 consumer: scene projection, and the advisory comparison's own operands |
| 4 | Render approximation error | `e_r`: deviation, measured in **logical pixels**, between the transformed scene coordinate and what the backend rasterizes — camera-transform arithmetic (binary64) plus conversion to the backend numeric format (binary32 for Skia path coordinates: ≤ `2^-24 · abs(pixel)`). | renderer |

Corrections to r2:

- `10^-p · abs(E)` is **not** a quantum. Under fixed decimal places the quantum is `10^-p` at every magnitude. A magnitude-dependent step describes *significant-digit* representations, which are not used: their absolute error grows with the coordinate and cannot honour one absolute bound.
- "Render approximation error is zero" was wrong in general. It is a pixel-space quantity; the map-space scene path is exact only because V1 has no flattening or simplification.
- The existing demo renderer converts **world** coordinates to binary32 *before* the canvas matrix. That quantizes in map space (≤ `2^-24 · abs(world coordinate)`), an error that grows with zoom. The formal content path must transform in binary64 and convert to the backend format **in pixel space**; the demo path is diagnostic-only and is not a precedent.

### 8.3 Derivation

Inputs per fixture: `M` (largest coordinate magnitude of the declared extent), `s` (smallest meaningful feature size) and `t` (minimum authoring tolerance). How `t` is chosen from `s` is the fixture's product decision and is not fixed here.

1. **Bound** (P2-09-25 §5): take `Q = t / 10` (the largest admissible bound).
2. **Decimal places**: require `e_q ≤ Q`.
   - round-to-nearest modes: `10^-p / 2 ≤ Q` ⇒ `p* = max(0, ceil(log10(1 / (2 · Q))))`
   - directed modes: `10^-p ≤ Q` ⇒ `p* = max(0, ceil(log10(1 / Q)))`
3. **Magnitude boundary conditions** (where `M` enters — and the only place it enters):
   - **B3 — decimal range.** `System.Decimal` holds at most 28–29 significant digits: `digits(M) + p ≤ 28`, with `digits(M) = floor(log10(M)) + 1`.
   - **B4 — conversion budget** (proposed rule, needs sign-off together with N2/N3): the derived binary64 representation must not be coarser than the formal one: `u · M ≤ Q`, i.e. `M ≤ Q · 2^53`.
4. **Verify** on the fixture corpus (§8.6) on both platforms.

Arithmetic boundary conditions of step 2:

- **B1 — exact power of ten.** When `1 / (2 · Q)` is exactly a power of ten, `log10` is an integer and `p*` is that integer with `e_q = Q` exactly (no margin). A `Q` infinitesimally smaller moves to `p* + 1`.
- **B2 — floor at zero.** `Q ≥ 0.5` gives `p* = 0`: integer coordinates already satisfy the bound.

**Worked examples — derivation demonstrations only, NOT adopted values:**

| Case | `t` | `Q = t/10` | `log10(1/(2Q))` | `p*` | `q = 10^-p*` | `e_q` | Note |
|---|---|---|---|---|---|---|---|
| X1 | 1 | 0.1 | 0.69897 | 1 | 0.1 | 0.05 (`q/2`) | one fewer place gives `e_q = 0.5 > Q` |
| X2 | 0.5 | 0.05 | 1.00000 | 1 | 0.1 | 0.05 (`q/2`) | **B1**: exact power of ten, `e_q = Q` with no margin |
| X3 | 0.49 | 0.049 | 1.00877 | 2 | 0.01 | 0.005 (`q/2`) | just past the boundary ⇒ one more place |
| X4 | 5 | 0.5 | 0.00000 | 0 | 1 | 0.5 (`q/2`) | **B2**: integer coordinates suffice |
| X5 | 0.5 | 0.05 | — | 2 | 0.01 | 0.01 (`q`) | directed rounding (`log10(1/Q) = 1.301`): costs one place for the same bound |

Magnitude examples (demonstrations only): with `M = 10^9`, `e_c ≤ u · M ≈ 1.11 × 10^-7`, so B4 requires `Q ≥ 1.11 × 10^-7`, i.e. `t ≥ 1.11 × 10^-6`: a world whose coordinates reach `10^9` units cannot promise an authoring tolerance finer than about `1.11 × 10^-6` units while relying on binary64. With `M = 10^15` and `p = 10`, B3 gives `16 + 10 = 26 ≤ 28` (feasible); with `M = 10^20` it gives `31 > 28` (infeasible).

### 8.4 Error budget (map space) — each error counted exactly once

| Stage | Error | Bound | Space |
|---|---|---|---|
| authored → stored (quantization) | `e_q` | `≤ Q ≤ t / 10` | map units |
| Domain → Map (projection) | none | identity under the bound LocalCartesian reference | — |
| stored decimal → scene binary64 | `e_c` | `≤ u · M ≤ Q` (proposed B4) | map units |
| **total, authored → scene** | `e_q + e_c` | `≤ 2 · Q ≤ t / 5` | map units |
| scene → raster | `e_r` | `≤ 4 · 2^-24 · P`, `P` = largest logical-pixel coordinate magnitude (`≤ 0.0078 px` for `P ≤ 32768`), provided the backend conversion happens in pixel space | logical pixels |

- The advisory comparison slack is **not** an error and does not appear here (it appeared in r2's budget, which double-counted the quantization error: once as an error and once as a slack).
- `e_c` is counted once per conversion site and per operand: the scene budget counts the conversion of scene coordinates; §8.5 counts the conversion of the diagnostic's own operands. They are different conversions of different operands, not a repetition.
- `e_r` lives in pixel space and is never converted into the map-space budget.

### 8.5 Advisory comparison slack (separate from quantization error)

The comparison of §5.5 is done in binary64: the extent edges are converted from decimal through their invariant text with the correctly rounded parser, the envelope edges are the already-parsed coordinates. Its slack has two components with distinct causes:

```
σ = σ_q + σ_c
σ_q = q                       one decimal quantum — the resolution of stored coordinates (NOT e_q = q/2, NOT Q)
σ_c = 4 · u · B               conversion-error bound of the comparison's own arithmetic
u   = 2^-53
B   = max(abs(extent edge), abs(envelope edge)) on the separating axis
```

- `σ_q` exists because stored coordinates are quantized: an authored position within one quantum of the boundary is indistinguishable from boundary contact at the storage resolution, so it is not reported.
- `σ_c` covers the conversion of both operands (each `≤ u · abs(value)`) and the rounding of the comparison's own addition (`≤ u · abs(edge + σ)`); their sum is `≤ u · (3B + σ) < 4 · u · B`.
- **Validity precondition.** The classification is meaningful only while `σ_c ≤ q`. If the coordinates are so large relative to the quantum that conversion error exceeds one quantum (`4 · u · B > q`), the diagnostic returns `Indeterminate` (ME-05-04 §8 vocabulary) instead of a possibly wrong classification.
- No profile adopted ⇒ no formal geometry exists (the gate is closed) ⇒ the diagnostic is not evaluated.

Classification fixtures (expected results under "report iff `d > σ`"; values are demonstrations only, `q = 10^-6`):

| ID | Case | Setup | `d` | Expected |
|---|---|---|---|---|
| DIAG-1 | exact boundary | envelope edge equals extent edge (stored decimals equal) | 0 | no warning |
| DIAG-2 | just outside, minimal step | extent on-grid; envelope one quantum beyond | `q` | no warning (`d ≤ σ`: boundary contact at storage resolution) |
| DIAG-3 | within a quantum | extent edge off-grid (`edge + q/2`); envelope at the next grid point | `q / 2` | no warning |
| DIAG-4 | beyond a quantum | envelope two quanta beyond (on-grid), and `1.5 · q` (off-grid) | `2q`, `1.5q` | warning |
| DIAG-5 | magnitude sweep | `B` ∈ {10^0, 10^3, 10^6, 10^9}; `σ_c` ∈ {4.4e-16 … 4.4e-7} | as DIAG-1…4 | identical classification at every magnitude |
| DIAG-6 | precondition | `B = 10^12` with `q = 10^-6`: `σ_c = 4.4e-4 > q` | any | `Indeterminate`, never a classification |
| DIAG-7 | partial overlap | envelope straddles one edge | 0 | no warning |

### 8.6 Fixture set (aligned with ME-01-04 working scopes and ME-05-04 §11 gate 1)

| Fixture | Coverage | Smallest meaningful feature | Why it exists |
|---|---|---|---|
| F-WORLD | continental / world map | coastline detail / smallest named island | largest `M`: exercises B3 and B4 |
| F-REGION | one region | minor tributary / smallest administrative polygon | mid magnitude |
| F-LOCALITY | settlement scale | block / building group | dense vertex spacing |
| F-SITE | site / building surroundings | doorway / furniture-scale feature | smallest `s`: drives the tightest `p` |

Each fixture pins and records: exact `decimal` extent values (`M`), `s`, `t`, the derived `Q`, `p*`, rounding mode, vertex-spacing distribution (minimum/median) and canonical serialized payload size.

Model fixtures (independent of the four fixtures above):

| ID | Verifies |
|---|---|
| NUM-1 | `p*` at boundary B1 (exact power of ten) and just past it; at boundary B2 (`p* = 0`) |
| NUM-2 | Directed rounding costs exactly one place relative to nearest for the same `Q` |
| NUM-3 | B3 decimal range: accept at `digits(M) + p ≤ 28`, reject above |
| NUM-4 | B4 conversion budget: accept while `u · M ≤ Q`, reject above |
| NUM-5 | Conversion bound on both platforms: `abs(fl(x) − x) ≤ ½ ulp(x)` for boundary decimals of each fixture |
| NUM-6 | Quantum is magnitude-invariant: the same `p` yields `q` at `M = 10^0 … 10^9` |

### 8.7 Platform evidence and adoption gate

- Run all fixtures on Windows and macOS, Debug and Release: canonical decimal text byte equality (CRS-011), fingerprint stability, decimal → binary64 bound (NUM-5), diagnostic classification (DIAG-1…7).
- The production geometry writer (not yet implemented — no formal geometry can be published before a profile exists) must emit coordinates as exact decimal text with at most `p` fractional digits and a unique canonical text per value. Whether that writer changes any bytes relative to the current binary64 round-trip writer — and therefore whether `format_version` must move from 1 to 2 (P2-09-25 §7) — is decided by fixture evidence in the adoption package.
- N2/N3 are submitted for product-owner sign-off **only** with this evidence attached. Test-local profile fixtures continue to follow the existing rule: test databases only, never a production code path (FOUNDATION-01C §4; plan.md §12).

## 9. Open numeric decisions requiring product-owner sign-off (N1–N6)

| ID | Decision | Constraint/basis |
|---|---|---|
| N1 | Maximum and minimum map size (extent magnitude `M` limits), if any | Must come from representative world-size fixtures; no value is invented here. B3 and B4 constrain it once N2/N3 are known. |
| N2 | Precision profile numeric values (`Q`, `t`, `s`) | ME-05-04 §11 gate 1: derived from World/Region/Locality/Site fixtures + platform tests (§8.6) |
| N3 | Rounding mode and numeric representation | `decimal-fixed/<p>` is the proposed V1 vocabulary (§8.1); the rounding mode and `p` come from fixture evidence (§8.3) |
| N4 | Whether the first adopted profile is extent-derived per Map or one project-level default profile | §5.7 rule 3; an extent-independent default needs explicit justification |
| N5 | Geographic-reference angular ground-error policy | ME-05-04 §5.1; only relevant if non-LocalCartesian references are adopted (not in V1) |
| N6 | Whether the extent diagnostic (§5.5) should additionally block first-slice publication (advisory-only in V1) | Product call after the first authoring slices |

Cross-reference check (r3, EXT-R3-04): N1 → §5.4 rule 4, §8.3 B3/B4; N2 → §5.7, §8.3, §8.7; N3 → §5.7, §8.1, §8.3, §8.7; N4 → §5.7 rule 3, §9; N5 → §9 only (V1 is LocalCartesian); N6 → §5.5, §7 option D, §10 D6.

## 10. Task design decision records (D1, D2, D3, D6)

The work-package task statement requires decision records D1–D6. D4 and D5 live in the companion scene contract §13; this section records the four extent-side decisions in the required shape.

### D1 — Does Map Extent belong to the Initial State revision history?

- **Problem & impact:** a formal "what does this Map cover" fact is required (default framing, map-size status, PRODUCT-01 E2E-02). Placing it outside the revision chain would create a second edit authority that Undo cannot revert, contradicting FOUNDATION-01B/ADR-003/004/005.
- **Options:** (A) `core_map` columns; (B) Spatial Reference `valid_domain`; (C) default extent invented at creation; (D) presentation-owned extent; (E) per-revision Initial State complete state. A–D are rejected in §7.
- **Recommendation:** **E** (§4.2, §5.3): every revision carries its complete extent (rectangle or undeclared); revision zero is undeclared; member edits inherit the parent's extent; declare and clear append immutable children behind the existing CAS; a declared extent is bound into fingerprint composition v3.
- **Rationale:** reuses the member-revision machinery (CAS, fingerprints, Undo/Redo cursor moves) with zero new mechanisms; preserves the constraint that creation invents nothing; honours time-zero invariant 7 (complete state per revision); gives ME-01-04 §3.2's "extending Map Extent is a formal authoring operation" its single authoritative home.
- **Impact:** Domain — `MapExtent`, `MapExtentRules`, `DeclareMapExtent`, `ClearMapExtent`, inherited extent on the two member-edit paths (§6.1); DB — one forward migration adding four nullable TEXT columns and two CHECKs (§6.2); Renderer — none; no changes to `core_map`, `core_spatial_reference` or asset tables.
- **Acceptance:** EXT-001…EXT-014, EXT-017…EXT-027 (§13).

### D2 — How is the precision profile defined and validated?

- **Problem & impact:** `FirstSliceGeometryInsertionGate` fails closed for all formal geometry until a profile exists; inventing decimal places or tolerances would be un-justified policy.
- **Options:** (A) one global decimal-place count (forbidden by ME-05-04 §5.1); (B) hard-coded per-Map values; (C) fix the mechanism and the numeric model, adopt values only from representative fixture evidence via product sign-off.
- **Recommendation:** **C** (§5.7, §8): mechanism stays where FOUNDATION-01A put it (immutable, versioned `CoordinatePrecisionProfileRecord` on the Spatial Reference definition, all-or-none, fingerprint-covered); `NumericRepresentation` closed to `decimal-fixed/<p>`; derivation extent → `s` → `t` → `Q ≤ t/10` → `p*` with boundary conditions B1–B4; adoption via a new immutable definition version through the existing one-time binding replacement rule.
- **Rationale:** separation of frame from policy is the implemented FOUNDATION-01A design; ME-05-04 §5.1 mandates per-reference profiles derived from extent and feature size; with the gate already coded against the profile, adoption is a data-level act that needs no change to the gate.
- **Impact:** no schema change to adopt (profile columns already exist); the gates are untouched; the profile validator gains the relational rules (`Q ≤ t/10`, `e_q ≤ Q`, token vocabulary, B3/B4); fixture plan §8.6–§8.7 produces the evidence.
- **Acceptance:** NUM-1…NUM-6, DIAG-1…7, ME-05-04 §11 gate 1; until N2/N3 sign-off the gate keeps failing closed (unchanged behavior and tests).

### D3 — How do coordinate quantization and tolerance coordinate?

- **Problem & impact:** mixing quantization, authoring tolerance, hit-test, snap and render tolerances corrupts each other's semantics (ME-05-04 §5.3 forbids reuse).
- **Options:** (A) one global epsilon; (B) per-purpose taxonomy in which each quantity has one definition and is counted once.
- **Recommendation:** **B** (§8.2–§8.5): four separately defined quantities — decimal quantum `q`, maximum rounding error `e_q`, decimal → binary64 conversion error `e_c`, render approximation error `e_r`; the map-space budget counts `e_q` and `e_c` once each; `e_r` stays in pixel space; the advisory comparison slack `σ = σ_q + σ_c` is a classification threshold outside the budget; the tolerance categories of ME-05-04 §5.3 stay separate (hit/snap remain logical-pixel quantities).
- **Rationale:** a quantum is a storage-resolution concept, a rounding error is an authoring-to-storage concept, a conversion error belongs to a specific consumer's operands, and a render error belongs to another space — none can stand in for another; the 1/10 rule (P2-09-25) keeps storage noise an order below the smallest distinction authoring can express.
- **Impact:** no schema effect; gives PRA-03 its tolerance boundary; one advisory comparison site in the application layer; WP-40-B1 inherits the pixel-space backend-conversion rule.
- **Acceptance:** §8.4 budget, NUM-1…6, DIAG-1…7, CRS-010, CRS-011.

### D6 — Are out-of-extent objects warned or blocked by default?

- **Problem & impact:** once an extent is declared, the system must decide whether outside content is rejected, silently allowed, or allowed with a warning; this decides whether the extent becomes a precondition for content.
- **Options:** (A) hard reject / invalidate outside content; (B) no diagnostic at all; (C) structured advisory warning, non-blocking, not persisted as formal history.
- **Recommendation:** **C** (§5.5): existence is independent of extent; outside objects remain valid formal content and render; shrinking or clearing the extent never deletes or clips; an envelope entirely outside produces a structured non-blocking diagnostic with the slack of §8.5; partial overlap and undeclared extent produce none; `Indeterminate` when the slack precondition fails.
- **Rationale:** ME-01-04 requires boundary assumptions to be *marked*, not silently enforced; hard rejection would convert an advisory world-model fact into an edit blocker (§7 option D); whether to additionally block publication is deferred as N6 with a product-evidence gate.
- **Impact:** no Domain rejection path; diagnostics computed at the application boundary; Renderer unchanged.
- **Acceptance:** EXT-008, EXT-009, DIAG-1…7; SCN-014 on the scene side.

## 11. Invariants

1. Map Extent exists only as a per-revision Initial State fact; no authoritative extent lives outside the revision chain.
2. Revision zero is undeclared; nothing invents one at creation.
3. Every revision carries its complete extent state; a member edit writes the parent's extent unchanged.
4. Every extent change is an immutable `snapshot_replace` revision behind CAS; Undo/Redo/branch semantics are exactly the member semantics.
5. A declared extent is covered by the revision content fingerprint (composition v3); the persisted composition version matches the extent shape.
6. Extent interpretation is bound to the Map's active Spatial Reference (unit/axis); no implicit conversion.
7. Geometry/Render Bounds are never written back as Map Extent; camera state is never persisted as extent.
8. Numeric limits (N1) and precision values (N2–N5) remain unset until product-owner adoption; the gate stays fail-closed.
9. Declaring, changing or clearing an extent never mutates, deletes or clips existing formal content.

## 12. Error handling

| Condition | Outcome |
|---|---|
| CAS mismatch (stale expected revision/cursor) | typed conflict rejection; caller refreshes and retries — identical to member appends |
| Non-finite / degenerate extent | argument rejection before any write |
| Extent declaration on a Map without Spatial Reference | conflict rejection (fail-closed) |
| Identical-extent re-declaration reaching Domain | follows the existing empty-diff rule (a child with identical content); the use case is expected to short-circuit before Domain (rule E5) |
| `ClearMapExtent` while undeclared | typed conflict rejection (nothing to clear) |
| Extent text that does not parse/round-trip exactly | `CoreDomainDataException` on read; argument rejection on write |
| Persisted version/shape mismatch (v3 without extent, < v3 with extent) | `CoreDomainDataException` (fail-closed read); CHECK rejects the write |
| Fingerprint mismatch involving extent | read path rejects (fail-closed) — no silent tolerance |
| Advisory diagnostic with `σ_c > q` | `Indeterminate`; no classification reported |

## 13. Test scenarios (acceptance matrix)

| ID | Scenario | Expected |
|---|---|---|
| EXT-001 | Revision zero of a new Map | extent undeclared; composition v2; read model reports "not declared" |
| EXT-002 | Declare extent on an empty Map | child revision, composition v3, fingerprint covers the extent; member set empty; cursor advanced |
| EXT-003 | Undo after declaration | active revision is the parent; extent undeclared again |
| EXT-004 | Redo / explicit redo-branch selection across extent revisions | deterministic selection identical to member revisions |
| EXT-005 | CAS conflict (stale expected cursor) on an extent operation | typed rejection; no revision appended |
| EXT-006 | Degenerate / unparseable extent | argument rejection, no write |
| EXT-007 | Extent declaration without a bound Spatial Reference | conflict rejection |
| EXT-008 | Object entirely outside a declared extent | insertion succeeds; advisory diagnostic available at the application layer; nothing recorded in formal history |
| EXT-009 | Shrink or clear the extent past existing objects | objects untouched; diagnostics recomputed at read time |
| EXT-010 | Branches forked at different history boundaries | every Branch resolves the same Map active revision and the same extent; no row copied; a later extent edit is visible through each Branch's time-zero resolution |
| EXT-011 | Extent-less revision written after the change | composition v2; verifies under the v2 composition; `EmptySnapshotFingerprint` unchanged |
| EXT-012 | Identical-extent re-declaration | use case does not call Domain; a direct Domain call yields an empty-diff child with identical content (rule E5) |
| EXT-013 | Migration | forward-only; four nullable columns + two CHECKs; existing rows untouched; model snapshot regenerated; migration-count assertion 10 → 11 |
| EXT-014 | Camera pan/zoom beyond a declared extent | free navigation unchanged; only default framing uses the extent |
| **EXT-017** | Declare extent, then **add** an object (Object insertion path) | child carries the same extent; composition v3; fingerprint covers it |
| **EXT-018** | Declare extent, then **modify** an object (`AppendRevision`) | extent inherited unchanged |
| **EXT-019** | Declare extent, then **remove** an object | extent inherited unchanged; member set shrinks |
| **EXT-020** | Several consecutive ordinary revisions after a declaration | every revision carries the identical extent; all composition v3 |
| **EXT-021** | Mixed sequence: declare → edit → clear → edit, with Undo/Redo at each step | the active revision's extent matches the expected state at every step; no mixed frame |
| **EXT-022** | `ClearMapExtent` on a declared extent | child with undeclared extent, composition v2; member set unchanged; operation payload records `from`/`to` |
| **EXT-023** | `ClearMapExtent` while undeclared | typed conflict rejection; no revision |
| **EXT-024** | Undo a clear, then redo among sibling children (declare-A vs edit-B) | extent follows the selected child |
| **EXT-025** | Persisted version/shape mismatch injected (v3 without extent; v2 with extent) | `CoreDomainDataException` on read; CHECK rejects the write |
| **EXT-026** | Extent text altered on a v3 row (triggers disabled in the test) | fingerprint mismatch; fail-closed read |
| **EXT-027** | Close/reopen across an extent chain (v2 → v3 → v3 → v2) | every revision resolves and verifies under its own persisted version |
| **DIAG-1…7** | Advisory classification fixtures (§8.5) | as tabulated |
| **NUM-1…6** | Numeric-model fixtures (§8.6) | as tabulated |

EXT-015/016 of r2 are superseded: their content is covered by DIAG-1…7 and by the single comparison site defined in §5.5.

## 14. Non-goals

- No wrap/periodic extents; no multi-polygon or non-rectangular extents.
- No Working Scope, Export Area, or extent-frame overlay persistence.
- No precision-profile numeric adoption; no max/min size adoption; no change to the profile record's fields.
- No extent-based insertion blocking (§7 option D).
- No changes to `valid_domain` semantics or the built-in reference; no Spatial Reference conversion workflow.
- No new operation kinds; no combined "extent + members" edit.
- No retirement of the pre-existing v1 read arm (out of scope; inventory recorded in §16.3).
- No PRA-03 projection/culling work and no camera clamping.

## 15. Downstream implementation dependencies

1. **WP-40-B1** consumes: the read projection's declared/undeclared extent (default framing) and scene Geometry/Render Bounds; map-size status uses the extent when declared, content bounds otherwise.
2. **Profile-adoption package** (first-slice authoring prerequisite): profile validator rules (§8.1), numeric fixtures (§8.6–§8.7), production geometry writer rule, advisory diagnostic (§5.5, §8.5).
3. **First-slice authoring** stays blocked until N2–N4 adopt a profile via a new definition version; test fixtures may install test-local profiles (unchanged rule).
4. **PRA-03** may later use the extent for culling policy and inherits the pixel-space backend-conversion rule (§8.2); no dependency is created here.
5. **Phase 11 (Export)** will define Export Area; it must reference this contract's Map Extent, not redefine it.
6. Implementation of this contract (migration §6.2, Domain operations §6.1, read model §6.3) is its own follow-up work package after sign-off. The extent schema and operations do **not** depend on N1–N6 and may be implemented independently of profile adoption; **WP-40-B1's real-content path** still depends on both this contract's implementation and the N2–N4 adoption, because no formal content can exist while the insertion gate fails closed (companion contract §12).

## 16. Revision history and review response

### 16.1 r3 response to the independent review of r2

| Review item | Finding | Disposition |
|---|---|---|
| **EXT-R3-01** | The quantization formula used `10^-p · abs(E)` as the step; decimal quantum, maximum rounding error, decimal → double conversion error and render approximation error were not separated. | §8 rewritten: four quantities defined (§8.2), derivation `p* = max(0, ceil(log10(1/(2·Q))))` with boundary conditions B1–B4 and worked examples X1–X5 (§8.3), budget with each error counted once (§8.4). `NumericRepresentation` closed to `decimal-fixed/<p>` (§8.1). All examples are labelled derivation demonstrations. |
| **EXT-R3-02** | Revision extent inheritance was unspecified; a plain object edit could have reset the extent to NULL; explicit clearing was undefined. | Rules E1–E5 (§5.3): complete state per revision, inheritance on both member-edit paths, single-purpose `DeclareMapExtent`/`ClearMapExtent`, `snapshot_replace` only, empty-diff rule aligned with 01B. Clearing is supported in V1. Tests EXT-017…027 (§13). |
| **EXT-R3-03** | Quantization error and advisory slack were conflated; decimal → double conversion was unaccounted; the slack was listed inside the formal error budget. | §8.5 defines `σ = σ_q + σ_c` separately from `e_q`; §8.4 budget no longer contains the slack; conversion error defined (§8.2 quantity 3) with its bound and where it is counted; fixtures DIAG-1…7 cover exact boundary, minimal step, within a quantum, beyond a quantum and a magnitude sweep. |
| **EXT-R3-04** | §5.7 cited N6 for the extent-independent profile decision; the correct item is N4. | Fixed (§5.7 rule 3); all N1–N6 cross-references listed in §9. |
| **EXT-R3-05** | The need to retain a v2 read branch was assumed, not evaluated, against the project's unreleased state. | Evaluated with a data inventory (§16.3). Outcome: version-by-shape rule (§6.2) — v2 stays the live composition of extent-less revisions; one new read arm; no legacy branch, compatibility layer, backfill or dual-read. |

### 16.2 Changes from r2 to r3

| Area | r2 | r3 |
|---|---|---|
| Revision extent | optional extent per revision; inheritance unspecified | complete state per revision; inheritance rules E1–E5 |
| Extent operations | `DeclareMapExtent`; new operation kinds proposed; identical re-declaration rejected | `DeclareMapExtent` + `ClearMapExtent`; `snapshot_replace` only with an `extent` payload member; empty-diff rule per 01B |
| Storage | `map_extent_json TEXT NULL` | four invariant-decimal TEXT columns + two CHECKs |
| Fingerprint | v2 → v3 for all new writes; v2 kept as historical | v3 only for declared extents (version by shape); v2 live; `EmptySnapshotFingerprint` and Map creation unchanged |
| Branches | "extent changes after the fork are branch-local history" | Map-owned baseline: all Branches resolve the same active revision; no branch-local time-zero extent |
| Numeric model | `10^-p · abs(E)` step | four quantities; corrected derivation with B1–B4 |
| Error budget | slack listed as a budget component | slack removed from the budget; defined separately in §8.5 |
| Render error | "zero for V1" | pixel-space quantity; backend conversion must happen in pixel space |
| Migration count | "updated" | 10 → 11 |
| Tests | EXT-001…016 | EXT-001…014, EXT-017…027, DIAG-1…7, NUM-1…6 |

Additional corrections found while verifying r3 facts (not raised by the review): §2 facts 7–12, 15–17 added; §5.8 branch statement corrected; §5.1 storage changed to TEXT columns (the canonicalizer is not decimal-preserving); §5.9 column names; §13 EXT-010/011/012 rewritten.

### 16.3 Data inventory for EXT-R3-05

Question: does any data exist that would require a compatibility branch?

Inventory performed 2026-11-30, read-only (`mode=ro&immutable=1`), on the Windows development machine:

| Item | Result |
|---|---|
| Project packages registered in `recent-projects.json` and found under Documents / Desktop / the repositories root | **1** package |
| Maps in it | 5 |
| Initial State revisions | 5, **all revision zero** (3 with `baseline_schema_version = 1`, 2 with `= 2`) |
| Non-zero revisions / members / revision Assets / Assets / objects | 0 / 0 / 0 / 0 / 0 |
| Distinct fingerprints | the v1 empty constant (×3) and the v2 empty constant (×2) |
| Applied migrations | all 10 of master |
| Test assets that depend on the read arms | 6 test files exercise the v1 arm; pinned constants are referenced symbolically |

Conclusions:

1. **No geometry-bearing or non-zero v2 revision exists anywhere in the development environment.** The only v1/v2 rows are empty revision-zero rows of five content-less Maps.
2. Under the r2 design this would still have forced a choice between a legacy v2 arm and making the only developer project unreadable. The shape rule removes the dilemma: those rows are valid under the composition they were written with, and v2 continues to be written for every extent-less revision.
3. Retiring the pre-existing **v1** arm is a separate FOUNDATION-01B/01C decision and is not made here; this inventory is recorded as its input.
4. The macOS development environment was not inventoried (not reachable from this session). The shape rule does not depend on the inventory's outcome, so this gap carries no risk.

### 16.4 Unresolved issues

| Issue | Why unresolved | Owner / next gate |
|---|---|---|
| N1–N6 numeric values | Require fixture evidence that does not exist yet | Product owner, after §8.6–§8.7 evidence |
| Rule B4 (`u · M ≤ Q`) | A proposed budget allocation, not sourced from an existing contract | Sign-off together with N2/N3 |
| Relation between `t` and `s` | A per-fixture product decision | Fixture design |
| Whether extent edges should be grid-aligned | No consumer needs it; revisit only if diagnostics show noise | After first authoring slices |
| `format_version` 1 → 2 for the decimal-exact geometry writer | Depends on byte-level fixture evidence | Profile-adoption package |
| v1 read-arm retirement | Out of scope; needs its own decision | FOUNDATION-01B/01C owners, with §16.3 as input |
