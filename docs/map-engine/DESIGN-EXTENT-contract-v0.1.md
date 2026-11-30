# DESIGN-EXTENT — Map Extent Design Contract V0.1

- Version: 0.1 (revision **r4**, 2026-11-30 — revised per the second independent design review of r3: EXT-R4-01…05, dispositions in §16.1)
- Date: 2026-11-30 (r1 2026-11-29; r2, r3, r4 2026-11-30)
- Status: READY FOR INDEPENDENT DESIGN REVIEW (resubmitted after r4) — decisions proposed, not implemented; numeric gates remain closed until product-owner sign-off
- Work package: DESIGN-EXTENT + DESIGN-SCENE (plan.md §10 execution queue, order #10)
- Baseline: master `be78741f29e7c46ddca1fdc1a19d4ea7b47bb08b` (PR #58 merged at `20d6c81`, head `4d36eea`); review history on `design/extent-scene-contracts` (r2 `c15fac2`, r3 `f1437f8`). All §2 code facts were re-verified at this SHA for r3 and remain valid for r4; r4 changes are design-only.
- Depends on: ME-01-04 V0.1; ME-05-04 V0.1; P2-09-25 V0.1; Map Space and Spatial Reference Ownership Contract V1; FOUNDATION-01 time-zero contract V1.0; FOUNDATION-01A/B/C (implemented); ADR-002/003/004/005; ARCH-01 decisions accepted v1.0
- Companion contract: [DESIGN-SCENE-contract-v0.1.md](DESIGN-SCENE-contract-v0.1.md) — Geometry/Render Bounds and scene-side consumption of Map Extent are defined there by reference to this document

## 1. Problem statement

The product needs an authoritative, formal notion of "how much of the world this Map covers":

1. WP-30C shipped fit-to-window only for the transient demo fixture; formal maps have no authoritative extent, so the status bar states honestly that map size is unavailable. A formal source of "default view" and "map size" is missing.
2. PRODUCT-01 E2E-02 requires the canvas to render "its defined background and map extent/state"; the smallest correct map extent contract is PRODUCT-01 open question #3.
3. FOUNDATION-01A deliberately shipped a coordinate frame **without** a precision profile and **without** a finite valid extent, and gated both numeric decisions on this work package. The first-slice geometry insertion gate (`FirstSliceGeometryInsertionGate`) requires a precision profile, so formal POI/River/Landmass publication currently fails closed.
4. ME-05-04 §5.1 and P2-09-25 §5 derive the LocalCartesian precision profile **from the declared world extent and smallest meaningful feature size** — the extent and a correct numeric model must exist before precision values can be justified.
5. Map creation and content editing are already formal, revision-tracked operations; an extent design that bypasses that history model would create a second, contradictory edit authority.

This contract defines what Map Extent **is**, where it **lives**, how it is **created, inherited, changed, cleared and validated**, the **numeric model of precision** it feeds (including what bounds the coordinate values themselves), and which numeric decisions remain open.

## 2. Existing code facts (re-verified at master `be78741`)

1. `MapRecord` (`WorldView.Domain/Maps/MapRecords.cs`; table `core_map`) carries `MapId`, `ProjectId`, `MapSpaceId` (immutable string identity), `SpatialReferenceId` (nullable one-time binding), `MapName`, `LifecycleStatus`, timestamps. **No extent/bounds field exists anywhere in Core Domain.**
2. `SpatialReferenceDefinitionRecord` (`MapSpatialReferenceOwnership` migration, table `core_spatial_reference`) is an immutable, project-scoped definition with `ValidDomainJson` (currently forced to `"{}"` for the built-in default), `WrapBehavior`, optional `CoordinatePrecisionProfileRecord`. Its fingerprint covers the whole definition.
3. `SpatialReferenceRules.ValidateDefaultLocalCartesian` **rejects** any default definition that carries a precision profile or a non-empty valid domain: Map creation requires the canonical 2D Local Cartesian / XY / `world-unit` frame "without an invented precision profile or finite extent".
4. The Spatial Reference ownership contract V1 §2 rule 4 states explicitly: "A Map Space is not a viewport, working scope, Map Extent, zoom level, tile set, or renderer coordinate cache." §3 rule 4 allows **multiple Maps to share one immutable definition** — therefore a per-Map extent cannot be stored inside the shared definition.
5. Map creation (`MapRules.CreateMap`) atomically produces Map + default Spatial Reference + root History + default Calendar + day-zero Configuration + Initial State baseline identity + empty revision zero + active cursor. The revision-zero fingerprint (`MapInitialStateService.EmptySnapshotFingerprint`) is the v2 empty-snapshot constant and is deterministic over an empty member set.
6. The formal content edit paths are in `MapInitialStateService`: `AppendRevision` (replace the member set) and `BuildInsertObjectAppend` (Object insertion with an Initial State membership). Each appends an immutable child revision behind expected active-revision/cursor CAS; both build the child from (parent members, new members) and neither carries any extent-like state today. Undo/Redo are cursor moves over the revision tree (ADR-003/004; FOUNDATION-01B).
7. **The Initial State baseline is Map-owned.** One baseline, one revision tree and one cursor exist per Map; Branches resolve the same Map time-zero baseline through Map lineage and no row is copied at fork (time-zero contract §10; `MapInitialStateService` documentation).
8. **One operation kind exists.** Every non-root revision has `operation_kind = 'snapshot_replace'`; `operation_payload_json` is a canonical, descriptive diff (`added`/`removed`/`updated` + parent/child fingerprints) that is "never replay input" (FOUNDATION-01B §4; `InitialStateRevisionRules`). Empty-diff edits are not specially rejected by the Domain service (the caller decides).
9. **Fingerprint composition dispatch** (`InitialStateFingerprint.Compute`) is by the revision's own persisted `baseline_schema_version`: the C# switch matches **exact values** `1` → v1 composition, `2` → v2 composition (`InitialStateFingerprintV2`), any other value → `CoreDomainDataException`. All revisions written by current code are v2 (`StructuralBaselineSchemaVersion = 2`), including revision zero and children of v1 parents. Committed revision rows are protected by UPDATE/DELETE triggers.
10. `FirstSliceGeometryInsertionGate` (FOUNDATION-01C-R1/R2) requires, at `ObjectCreationService.InsertObject`: Map registration + complete required-geometry membership + Map Spatial Reference **with precision profile** + verified same-Project Asset + persisted envelope evidence whose `axis_order`/`unit` equal the Map Spatial Reference's. Without an adopted profile this gate rejects every first-slice insertion — by design.
11. **Precision profile record.** `CoordinatePrecisionProfileRecord` holds `ProfileId`, `Version`, `CoordinateUnit`, `AxisOrder`, `NumericRepresentation` (a free identifier of ≤ 64 characters), `MaximumAbsoluteQuantizationError` (`decimal`), `RoundingMode` (`System.MidpointRounding`), `MinimumAuthoringTolerance` (`decimal`), `SmallestMeaningfulFeatureSize` (`decimal`). The decimals are persisted as invariant **TEXT** columns with an all-or-none CHECK. Today's validation checks presence, unit/axis match and positivity only: no relation among the values is enforced and `NumericRepresentation` has no defined semantics. **The record stores no decimal-place count.**
12. **Geometry numbers.** Envelope coordinates are validated as finite values via `JsonElement.GetDouble()`; no quantization, decimal-place rule or domain check is applied (`GeometryAssetEnvelope`: "精度量化 … 待 spatial-reference 契约关门（P2-09-25 §5）"). Asset bytes are supplied by the caller and hashed as-is; no production geometry writer exists yet (the gate is closed). The Domain canonical JSON writer re-emits non-integer numbers through `double` (`WriteNumberValue(value.GetDouble())`), so it is **not** decimal-preserving.
13. Geometry families are closed to `point`, `line_string`, `polygon`, `multi_point`, `multi_line_string`, `multi_polygon`, `curve`; unit `world-unit` only; axis order `XY`/`YX`.
14. The identifier `extent` already exists in the Domain as a **Landmass geometry role** (`location`/`centerline`/`extent` CHECK vocabulary in `core_map_initial_state_revision_asset`). This is unrelated to Map Extent; naming in this contract is chosen to avoid collision (§5.9).
15. Presentation: `SceneSnapshot` carries no map bounds/extent; `ViewportCamera`/`ViewportTransform` (Desktop, internal) are world/logical-pixel presentation state, never persisted; `ViewportDemoScene` carries fixed demo-extent constants used only by `FitCamera` for the demo fixture. The demo renderer converts **world** coordinates to `float` before the canvas matrix (§8.2, quantity 4).
16. Time zero is `HistoricalTime.Epoch`: a null time input resolves to the epoch, and the day-zero Calendar Configuration is created with `EffectiveFrom = HistoricalTime.Epoch`.
17. Ten EF migrations exist on master; `CoreDomainPersistenceTests` asserts `10` rows in `__EFMigrationsHistory`.
18. **The extent and the profile live in different tables.** `core_spatial_reference` (with its profile columns) and `core_map_initial_state_revision` are joined only through the Map's binding; there is no storage-level coupling that could turn the extent into a property of the reference definition.

## 3. Dependency contracts

| Contract | What it fixes for this design |
|---|---|
| ME-01-04 V0.1 §3.2, §17 | Four-way separation: **Map Extent** (formal spatial coverage of the Map) vs Working Scope vs Canvas View vs Export Area; "Extending Map Extent is a formal authoring operation"; analysis must never silently expand it; boundary assumptions are marked, not silently enforced. §17 leaves "maps with intentionally incomplete or unknown outer boundaries" open. |
| ME-05-04 V0.1 §5.1, §5.3, §8 | Precision is per-reference; the LocalCartesian profile is derived from declared world extent + smallest supported feature size; quantization error ≤ 1/10 minimum authoring tolerance; precision categories must remain separate; result vocabulary includes `Indeterminate` and `OutsideDomain`. |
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
- **Not a coordinate capability bound** (r4): the numeric range a coordinate must satisfy to be storable/convertible is a **per-coordinate property of the precision profile and of `System.Decimal`** (§8.3, B3/B4′), never a Map-level rectangle. The extent does not become a geometry valid domain, and no extent-like numeric fence is introduced at Map level (rejected, §7 option L).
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

### 5.5 Objects outside a declared extent (r3 — EXT-R3-03; behavior clarified r4 — EXT-R4-01)

Per ADR-003's independent dimensions (execution / existence / warning):

- **Existence is independent of extent.** Formal objects outside a declared extent are valid formal content; they render (scene bounds are content-derived, companion contract §5.5). Shrinking or clearing the extent never deletes, clips or rejects existing objects, and no migration- or cascade-style reconciliation runs.
- **Warning dimension.** An object whose content envelope (the geometry bounds of its components — formal coordinates only, no ink) lies **entirely outside** the declared extent produces a structured, non-blocking diagnostic at the application boundary; partial overlap produces none. The warning is advisory state — not a Domain rejection and not persisted as formal history.
- **Classification.** For each axis, the signed separation between the envelope edge and the nearest extent edge is classified by the **interval algorithm** of §8.5, with the semantic threshold "more than one decimal quantum beyond the boundary". The outcome per object is: warning (some axis certainly separates beyond one quantum), no warning (every axis certainly overlaps or lies within one quantum), or `Indeterminate` (some axis is undecidable and no other axis warns). The formal Domain layer performs no extent comparison at all; the arithmetic lives only in the application layer (insert confirmation and read time).
- **Two independent boundaries — behavior table (r4):**

| Situation | Formal validity | Rendering | Extent diagnostic |
|---|---|---|---|
| Object outside the declared extent, coordinates within the numeric capability bound (§8.3 B4′) | **valid** — inserted, never deleted or clipped | renders | advisory warning if entirely beyond one quantum (§8.5); none for partial overlap or undeclared extent |
| Coordinate beyond the numeric capability bound (§8.3 B4′) | **cannot be published** — typed rejection at the publication boundary (profile-adoption package, §8.7); existing content is untouched | — | not reached (no publication) |
| Value violating `System.Decimal` representability (§8.3 B3) | argument rejection on write; `CoreDomainDataException` on read (cannot occur through the gate) | — | — |
| Advisory classification undecidable (interval does not decide, §8.5) | object remains valid | renders | `Indeterminate` — never a guess |

- The capability bound is **per coordinate** and belongs to the precision profile's representation semantics; it is not stored or enforced as a Map-level rectangle, and it does not make the extent a valid domain (§4.3, §7 option L).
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

### 6.2 Persistence and fingerprint versioning (r3 — EXT-R3-05; exact version set r4 — EXT-R4-04)

**Storage.** Four nullable TEXT columns `extent_min_x`, `extent_min_y`, `extent_max_x`, `extent_max_y` on `core_map_initial_state_revision`, with two CHECK constraints:

```
CK_extent_all_or_none:
  (extent_min_x IS NULL AND extent_min_y IS NULL AND extent_max_x IS NULL AND extent_max_y IS NULL)
  OR (extent_min_x IS NOT NULL AND extent_min_y IS NOT NULL AND extent_max_x IS NOT NULL AND extent_max_y IS NOT NULL)

CK_extent_version_shape:          -- exact enumeration, no open ranges
  (baseline_schema_version = 3 AND extent_min_x IS NOT NULL)
  OR (baseline_schema_version IN (1, 2) AND extent_min_x IS NULL)
```

One forward migration plus the regenerated model snapshot (EF rule: model change ⇒ migration + snapshot together); the migration-count assertion moves from 10 to 11. No backfill: existing rows are all extent-less and stay valid as they are. No changes to `core_map`, `core_spatial_reference` or any asset table.

**Version set — exact, closed for this build.** The CHECK and the Domain dispatch enumerate the same set:

| Persisted `baseline_schema_version` | Extent shape | Written by | Read path (`InitialStateFingerprint.Compute`) |
|---|---|---|---|
| 1 | none (NULL) | legacy builds only — never by current code | v1 composition (pre-existing arm, untouched by this contract) |
| 2 | none (NULL) | every extent-less revision, before **and after** this change — including every revision zero and every child of a `ClearMapExtent` | v2 composition (live, not legacy) |
| 3 | declared (four values) | every revision that carries a rectangle | v3 composition = v2 body + extent line |
| anything else | — | never written (CHECK rejects; no write path produces it) | `CoreDomainDataException` — fail-closed (existing `_ =>` throw, extended to cover post-v3 values) |

The Domain constants and the CHECK derive from one shared closed set (`{1, 2, 3}` with the shape mapping above) so they cannot drift; a future composition is added by a new migration that rewrites the CHECK and extends the dispatch together. **No open `>=` range appears in either place** (r3's `baseline_schema_version >= 3` is corrected to the exact enumeration; versions outside `{1, 2, 3}` are rejected at the storage boundary by CHECK and at the read boundary by the dispatch's typed exception).

**Fingerprint v3.** A declared extent must be covered by the read-path verification (a tampered extent that no fingerprint covers would be served as truth). FOUNDATION-01B §7 forbids silently reinterpreting an existing composition, so the extent gets a deliberate new composition:

```
initial-state-fingerprint-v3
  = the v2 body (composition marker replaced, same member / manifest / link sections)
  + one extent line:  "extent" TAB minX TAB minY TAB maxX TAB maxY NEWLINE   (invariant decimal text)
```

`MapInitialStateService.EmptySnapshotFingerprint`, Map creation and the migration's treatment of revision zero are therefore **unchanged**, and mixed chains (v2 → v3 on declaration, v3 → v2 on clear, v3 → v3 on inherited edits) follow lineage by parent ID exactly as v1 → v2 chains do today.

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
| **L. Map-level numeric coordinate range as a separate authority** (EXT-R4-01 option) | `System.Decimal`'s representability (B3) and the profile's per-coordinate capability bound (B4′) already bound coordinates exactly where they act — at representation and publication. A new Map-level numeric fence would duplicate those bounds, need its own schema/governance, and — being a rectangle-shaped number pair — invites exactly the misuse EXT-R4-01 forbids: being read as a semantic coverage boundary. The extent must not become a geometry valid domain through the back door. |

## 8. Numeric model of the precision profile (r3 — EXT-R3-01/03; r4 — EXT-R4-01/02/05)

Numeric decisions N1–N5 may only be adopted from measured evidence, never invented. This section fixes the **model** (what each quantity means and how it is derived, in exact arithmetic), the **per-coordinate capability bound** that replaces the r3 extent-derived B4, and the **rigorous classification algorithm** for the advisory diagnostic. It adopts **no numeric values**; every number below is a derivation demonstration.

### 8.1 What the profile record holds

`CoordinatePrecisionProfileRecord` is the existing, implemented home of the policy (§2 item 11). r4 closes its semantics without adding fields:

- `NumericRepresentation` gets a **closed V1 vocabulary** for LocalCartesian: `decimal-fixed/<p>` with integer `0 ≤ p ≤ 28` — coordinates are stored as exact decimal numbers with at most `p` fractional digits. Any other token is rejected until a later design adds a representation. `p = 28` is the ceiling because it equals `System.Decimal`'s maximum scale (§8.3, B3).
- `Q = MaximumAbsoluteQuantizationError`, `t = MinimumAuthoringTolerance` and `s = SmallestMeaningfulFeatureSize` are absolute lengths in the coordinate unit, and must satisfy the sourced relation `Q ≤ t / 10` (P2-09-25 §5). Today's validator enforces no relation; adding it belongs to the profile-adoption package.
- The profile does not store `p`; `p` is carried by the representation token and must be consistent with `Q` (§8.3, step 2).

### 8.2 The four quantities

P2-09-25 §5 recommends storing coordinates as canonical decimal numbers with a declared maximum absolute quantization error. r2 conflated this with a magnitude-dependent step. The model has four distinct quantities:

| # | Quantity | Symbol and definition | Arises at |
|---|---|---|---|
| 1 | Decimal quantum | `q = 10^-p`: the smallest difference between two stored coordinate values. **Uniform over the whole domain — it does not depend on coordinate magnitude.** | storage representation |
| 2 | Maximum rounding error | `e_q`: bound on `abs(stored − authored)`. `q / 2` for round-to-nearest modes (`ToEven`, `AwayFromZero`); `q` for directed modes (`ToZero`, `ToPositiveInfinity`, `ToNegativeInfinity`). The profile must deliver `e_q ≤ Q`. | authoring → storage |
| 3 | Decimal → Double conversion error | `e_c(x) ≤ ½ ulp(x) ≤ u · abs(x)` with `u = 2^-53 ≈ 1.1102 × 10^-16`, for a correctly rounded conversion of the stored decimal text to IEEE-754 binary64. **Per coordinate** — bounded by that coordinate's own magnitude, not by the extent's (§8.3, B4′). | storage → any binary64 consumer: scene projection, and the advisory comparison's own operands |
| 4 | Render approximation error | `e_r`: deviation, measured in **logical pixels**, between the transformed scene coordinate and what the backend rasterizes — camera-transform arithmetic (binary64) plus conversion to the backend numeric format (binary32 for Skia path coordinates: ≤ `2^-24 · abs(pixel)`). | renderer |

Corrections to r2 that remain in force: `10^-p · abs(E)` is not a quantum; "render approximation error is zero" was wrong in general; the demo renderer's pre-matrix binary32 cast is diagnostic-only and not a precedent.

### 8.3 Derivation (exact arithmetic; no floating point in any decision)

Inputs per fixture: `M` (largest coordinate magnitude of the declared extent — used **only** to size the extent and to exercise B3/B4′ in fixtures, never as a bound on content), `s` (smallest meaningful feature size) and `t` (minimum authoring tolerance). How `t` is chosen from `s` is the fixture's product decision and is not fixed here.

**Step 1 — bound** (P2-09-25 §5): take `Q = t / 10` (the largest admissible bound). `Q` is an exact decimal (t has a finite decimal representation; division by 10 shifts the scale).

**Step 2 — decimal places, solved exactly (r4 — EXT-R4-05).** The requirement `e_q ≤ Q` translates into an exact decimal comparison; **`Math.Log10` or any floating-point helper is forbidden in the decision path**:

```
nearest rounding (ToEven, AwayFromZero):  e_q = 10^-p / 2
        ⇒ p* = min{ p ≥ 0 : (2·Q) · 10^p ≥ 1 }      -- exact decimal multiply-and-compare
directed rounding (ToZero, ToPositiveInfinity, ToNegativeInfinity):  e_q = 10^-p
        ⇒ p* = min{ p ≥ 0 : Q · 10^p ≥ 1 }
```

`Q` is a decimal, so `c·10^p` (c = 2·Q or Q) is a pure scale shift — exact; the comparison against 1 is exact integer comparison of coefficients after scale alignment. The loop terminates with `p* ≤ 28` (c has scale ≤ 28 and a nonzero coefficient, so `c·10^28 ≥ 10^(28−28)·coeff ≥ 1`). Boundary conditions, all in exact form:

- **B1 — exact power of ten (nearest).** If `(2·Q)·10^k = 1` exactly for some integer k, then `p* = k` and `e_q = 10^-k/2 = Q` **exactly — allowed** (the requirement is ≤, not <), with zero margin: any smaller Q at the same scale moves `p*` to `k + 1`. Example: Q = 0.05 → 2Q = 0.1 → p* = 1.
- **B2 — floor at zero (nearest).** `Q ≥ 0.5` ⇔ `2Q ≥ 1` ⇔ `p* = 0`: integer coordinates already satisfy the bound. Example: Q = 0.5 → p* = 0, `e_q = 0.5 = Q` exactly.
- **Directed boundary.** `Q·10^k = 1` exactly gives `p* = k` with `e_q = Q` exactly; e.g. Q = 0.5 directed → p* = 1 (`e_q = 0.1 ≤ 0.5`), one place more than nearest at the same Q.

Worked examples — derivation demonstrations only, NOT adopted values (all computed by the exact algorithm above; verified programmatically):

| Case | `t` | `Q = t/10` | `2Q` | `p*` (nearest) | `e_q` | `p*` (directed) | `e_q` (directed) |
|---|---|---|---|---|---|---|---|
| X1 | 1 | 0.1 | 0.2 | 1 | 0.05 | 1 | 0.1 |
| X2 (**B1**) | 0.5 | 0.05 | 0.1 = 10^-1 | 1 | 0.05 = Q exactly | 2 | 0.01 |
| X3 | 0.49 | 0.049 | 0.098 | 2 | 0.005 | 2 | 0.01 |
| X4 (**B2**) | 5 | 0.5 | 1 | 0 | 0.5 = Q exactly | 1 | 0.1 |
| X5 | 0.499 | 0.0499 | 0.0998 | 2 | 0.005 | 2 | 0.01 |
| X6 | 0.501 | 0.0501 | 0.1002 | 1 | 0.05 | 2 | 0.01 |

X5/X6 bracket X2: a hair smaller (0.0499) costs one place; a hair larger (0.0501) keeps the cheaper place — decided exactly, with no `log10` involved.

**Step 3 — coordinate representation and conversion bounds, per coordinate (r4 — EXT-R4-01/02).**

- **B3 — `System.Decimal` representability (exact).** A `decimal` is `sign × coefficient × 10^-scale` with a 96-bit unsigned coefficient (`0 ≤ k ≤ 2^96 − 1 = 79,228,162,514,264,337,593,543,950,335`) and `scale ∈ [0, 28]`. A coordinate `x` is representable in `decimal-fixed/p` **iff**, computed exactly in integers:
  ```
  k = |x| · 10^p is an integer   (x is on the p-grid)
  0 ≤ k ≤ 2^96 − 1               (coefficient bound)
  p ≤ 28                         (scale bound ⇒ p_max = 28)
  ```
  The relation between the largest magnitude and p is therefore exactly `M_max(p) = (2^96 − 1) · 10^-p` (sign-symmetric; `k/10^p` never has more than p fractional digits). Demonstrations: `M_max(0) = 79228162514264337593543950335`; `M_max(6) = 79228162514264337593543.950335`; `M_max(28) = 7.9228162514264337593543950335`. `M = 10^15` with `p = 10`: `k = 10^25 ≤ 2^96−1` → representable; `M = 10^20` with `p = 10`: `k = 10^30 > 2^96−1` → not representable. Boundary: `k = 2^96 − 1` is the largest representable; `k = 2^96` is not.
  - **Out-of-range behavior:** argument/typed rejection on write; on read, a stored value that cannot satisfy B3 is committed-data corruption (`CoreDomainDataException`) — it cannot occur through the gate.
  - This **replaces** r3's `digits(M) + p ≤ 28`, which conflated significant digits with the coefficient/scale model and could not express the exact boundary.
- **B4′ — per-coordinate conversion budget (replaces r3's extent-derived B4).** A binary64 consumer is not coarser than the formal representation iff, for **each published coordinate individually**:
  ```
  u · |x| ≤ Q     ⇔     |x| ≤ Q · 2^53        (exact decimal comparison; Q·2^53 is an exact decimal)
  ```
  Equality is allowed (at `|x| = Q·2^53`, `u·|x| = Q` exactly). One quantum beyond the bound, `u·|x| > Q` (verified: `u·(Q·2^53 + q) > Q`). Demonstrations: `Q = 0.1` → `|x| ≤ 900719925474099.2`; `Q = 0.001` → `|x| ≤ 9007199254740.992`.
  - **Why per coordinate:** the extent does not bound content — §5.5 explicitly allows objects outside it — so r3's `u·M ≤ Q` with `M` from the extent was unsound (EXT-R4-01). The bound that actually acts is the coordinate's own magnitude, checked where the coordinate enters the system: **enforced at the publication boundary** (envelope evidence + first-slice gate) by the profile-adoption package; a coordinate beyond `Q·2^53` cannot be published (typed rejection). Behavior for objects outside the extent but within the bound is unchanged — valid, rendered, advisory warning only (§5.5 table).
  - **The extent is not promoted to a valid domain.** No Map-level numeric fence exists; the only bounds are Decimal's own representability (B3) and the profile's per-coordinate capability (B4′). A Map-level range was evaluated and rejected (§7 option L).

**Step 4 — verify** on the fixture corpus (§8.6) on both platforms.

### 8.4 Error budget (map space) — each error counted exactly once, per published coordinate

For every published coordinate `x` (which by B4′ satisfies `u·|x| ≤ Q`):

| Stage | Error | Bound | Space |
|---|---|---|---|
| authored → stored (quantization) | `e_q` | `≤ Q ≤ t / 10` | map units |
| Domain → Map (projection) | none | identity under the bound LocalCartesian reference | — |
| stored decimal → scene binary64 | `e_c(x)` | `≤ u·\|x\| ≤ Q` (B4′) | map units |
| **total, authored → scene, for this coordinate** | `e_q + e_c` | `≤ 2·Q ≤ t / 5` | map units |
| scene → raster | `e_r` | `≤ 4 · 2^-24 · P`, `P` = largest logical-pixel coordinate magnitude (`≤ 0.0078 px` for `P ≤ 32768`), provided the backend conversion happens in pixel space | logical pixels |

- The bound holds **for every published coordinate regardless of where it lies relative to the extent** — inside, outside, or far outside — because it is a property of the coordinate, not of the extent.
- The advisory comparison is **not** an error and does not appear here; §8.5 defines it as a classification with its own derived bounds.
- `e_r` lives in pixel space and is never converted into the map-space budget.

### 8.5 Advisory classification — the interval algorithm (r4 — EXT-R4-03; replaces σ = q + 4uB)

**Why r3's fixed formula is withdrawn.** `σ = q + 4uB` had two defects that cannot be repaired by prose: (a) it mixed the *semantic threshold* (`q`, "one quantum beyond the boundary counts as outside") with the *arithmetic error slack* into one addend, so the decision rule could not be stated separately from its own error; (b) the `4uB` slack is exactly tight at the worst case and therefore unprovable for all inputs — with both operands of magnitude `B` and a computed gap `|t| = 2B`, the required slack is `u·(|D_e| + |D_x|) + u·|t| = 2uB + 2uB = 4uB` with **zero margin left** for the `(1 ± u)` division factors of the subtraction rounding and for the outward rounding of the slack computation itself. A bound that is met with equality at an interior worst case is not a bound. Per the review's authorization, the fixed formula is replaced by a **classification algorithm whose error interval is derived per operand**, which is provable for all inputs.

**Algorithm (binary64 throughout; one axis at a time).** Let `D_e` be the exact decimal extent edge and `D_x` the exact decimal envelope edge on that axis (signs arbitrary; "separation" `s* = D_e − D_x` is positive when the envelope lies beyond the edge):

```
De' ← RoundToBinary64(D_e)      correctly rounded parse; |De' − D_e| ≤ u·|D_e|
Dx' ← RoundToBinary64(D_x)      correctly rounded parse; |Dx' − D_x| ≤ u·|D_x|
t   ← Fl(De' − Dx')             correctly rounded subtraction
S   ← |De'| + |Dx'|             exact (magnitude additions of binary64 values, then one rounding)
L   ← RoundDown( t/(1+u) − RoundUp(u·S) )
U   ← RoundUp  ( t/(1−u) + RoundUp(u·S) )
```

**Derivation (proof).** Write `De' = D_e + ε₁`, `Dx' = D_x + ε₂` with `|ε₁| ≤ u|D_e|`, `|ε₂| ≤ u|D_x|`, so `De' − Dx' = s* + (ε₁ − ε₂)` and `|ε₁ − ε₂| ≤ u·(|D_e| + |D_x|) ≤ u·S` (S computed from rounded values upper-bounds the exact sum after one outward-rounded addition). The subtraction gives `t = (De' − Dx')(1 + δ)` with `|δ| ≤ u`, hence `De' − Dx' ∈ [t/(1+u), t/(1−u)]`. Combining:

```
s* ∈ [ t/(1+u) − u·S ,  t/(1−u) + u·S ]  =  [L, U]      ∎
```

Every step of the L computation is rounded toward −∞ and every step of U toward +∞ (at most three roundings each), so the computed `[L, U]` contains the exact interval — the guarantees survive binary64 evaluation of the bounds themselves.

**Decision rule (semantic threshold = one decimal quantum `q`).** Exactly one outcome per axis:

| Condition | Meaning | Outcome |
|---|---|---|
| `L > q` | the true separation certainly exceeds one quantum | **warning** |
| `U ≤ q` | the true separation is certainly within one quantum — or the envelope overlaps the extent (negative separations satisfy this trivially) | **no warning** |
| otherwise (`L ≤ q < U`) | both sides of the threshold are possible | **`Indeterminate`** |

Object-level decision: if any axis yields warning → **warning** (sound: one axis certainly beyond one quantum ⇒ certainly entirely outside); else if any axis is `Indeterminate` → **`Indeterminate`**; else **no warning**.

**Coverage of the cases the review named** (all verified programmatically with `q = 10^-6`; expected outcomes are part of the fixture matrix §8.6):

- **Near zero / `q` dominating `B`:** `t = 10^-9, B ≈ 10^-9` → `U = tiny ≤ q` → no warning. The interval shrinks with the operands; no fixed floor.
- **Exactly one quantum (`t = q`):** `L ≈ q(1−u) − uS < q` and `U ≈ q(1+u) + uS > q` → `Indeterminate`. Honest: the true value sits on the threshold and binary64 cannot decide which side; the advisory surface shows undetermined, never a wrong classification. (r3's formula silently cleared this case by construction of σ — that silent clearance was part of the conflation.)
- **Large magnitudes:** at `B = 10^9` with `q = 10^-6`, `u·S ≈ 2.2×10^-7`: `t = q` → `Indeterminate`; `t = 2q` → `L ≈ 1.78×10^-6 > q` → warning; `t = 0` → `U ≈ 2.2×10^-7 ≤ q` → no warning. Well-separated gaps still classify; only the band around the threshold degrades to `Indeterminate`.
- **Very large magnitudes (`u·S > q`):** every outcome in that band is `Indeterminate` — including exact overlap — which is the honest state of an advisory comparison whose operands are coarser than its threshold. No separate precondition rule is needed; the degradation is emergent from the interval.
- **Negative coordinates:** the derivation is sign-uniform (`s*` signed; `L, U` signed; overlap = `U ≤ 0 ≤ q`); verified: `t = 2q` with edges at `−5×10^6` → warning.
- **Partial overlap (straddle):** the crossing axis has negative separation (`t = −500`) → `U ≈ −500 ≤ q` → no warning from that axis ✓.

**What was removed.** There is no σ constant, no `B`-based slack, and no separate validity precondition: an undecidable comparison returns `Indeterminate` (ME-05-04 §8 vocabulary) instead of a possibly wrong classification. No profile adopted ⇒ no formal geometry exists (the gate is closed) ⇒ the diagnostic is not evaluated at all.

### 8.6 Fixture set (aligned with ME-01-04 working scopes and ME-05-04 §11 gate 1)

| Fixture | Coverage | Smallest meaningful feature | Why it exists |
|---|---|---|---|
| F-WORLD | continental / world map | coastline detail / smallest named island | largest `M`: exercises B3 and B4′ at magnitudes near the capability bound |
| F-REGION | one region | minor tributary / smallest administrative polygon | mid magnitude |
| F-LOCALITY | settlement scale | block / building group | dense vertex spacing |
| F-SITE | site / building surroundings | doorway / furniture-scale feature | smallest `s`: drives the tightest `p` |

Each fixture pins and records: exact `decimal` extent values (`M`), `s`, `t`, the derived `Q`, `p*` (by the exact algorithm), rounding mode, vertex-spacing distribution (minimum/median) and canonical serialized payload size.

Model fixtures (independent of the four fixtures above; all comparisons exact-decimal unless stated):

| ID | Verifies |
|---|---|
| NUM-1 | Exact `p*` algorithm: `Q` exactly at a power-of-ten boundary (`0.05`, `0.5`), one hair below (`0.0499`, `0.499`), one hair above (`0.0501`, `0.501`); `p* = 0` floor; result equals the tabulated X1–X6 |
| NUM-2 | Rounding-mode difference: for the same `Q`, directed `p*` equals nearest `p*` except at and below B1-boundaries (`0.05`, `0.5`); directed `e_q = q` vs nearest `e_q = q/2` both ≤ Q |
| NUM-3 | Exact Decimal representability (r4): max positive/negative at `p ∈ {0, 6, 28}` equal to `±M_max(p)`; zero; smallest positive quantum `10^-p`; `k = 2^96 − 1` accepted, `k = 2^96` rejected; just-above-`M_max(p)` rejected; `p = 29` rejected by token validation |
| NUM-4 | Per-coordinate capability bound B4′ (r4): `\|x\| = Q·2^53` accepted (equality), one quantum above rejected; negative symmetric; independent of the extent — a coordinate within the bound but outside a declared extent is accepted |
| NUM-5 | Conversion bound on both platforms: `abs(fl(x) − x) ≤ ½ ulp(x)` for boundary decimals of each fixture (float comparison, tolerance assertion) |
| NUM-6 | Quantum is magnitude-invariant: the same `p` yields `q` at `M = 10^0 … 10^9` |

Diagnostic fixtures (per §8.5; `q = 10^-6` in all setups — values are demonstrations):

| ID | Case | Setup (computed `t`, `S`) | Expected |
|---|---|---|---|
| DIAG-1 | exact boundary | `t = 0`, `B = 100` | no warning |
| DIAG-2 | exactly one quantum | `t = q`, `B = 100` | `Indeterminate` (razor edge; changed from r3's silent clear) |
| DIAG-3 | within a quantum | `t = q/2`, `B = 100` | no warning |
| DIAG-4 | beyond a quantum | `t = 1.5q` and `t = 2q`, `B = 100` | warning (both) |
| DIAG-5 | magnitude sweep | `B ∈ {10^0, 10^3, 10^6, 10^9}` × `t ∈ {0, q, 2q}` | `t=0` → no warning at every B; `t=q` → no warning at `B=1`, `Indeterminate` from `B ≥ 10^3`; `t=2q` → warning at every B |
| DIAG-6 | operands coarser than threshold | `B = 10^12` (so `u·S ≈ 2.2×10^-4 ≫ q`), `t ∈ {0, q}` | `Indeterminate` for both |
| DIAG-7 | partial overlap (straddle) | `t = −500`, `B ≈ 10^3` | no warning from that axis |
| DIAG-8 | negative coordinates | edges at `−5×10^6`, `t = 2q` | warning |
| DIAG-9 | near zero | `t = 10^-9`, `B ≈ 10^-9` | no warning |

### 8.7 Platform evidence and adoption gate

- Run all fixtures on Windows and macOS, Debug and Release: canonical decimal text byte equality (CRS-011), fingerprint stability, decimal → binary64 bound (NUM-5), diagnostic classification (DIAG-1…9).
- The profile-adoption package enforces, inside the existing validation points: the `decimal-fixed/<p>` token vocabulary, the relations `e_q ≤ Q` and `Q ≤ t/10`, B3 representability of every authored coordinate, and the B4′ per-coordinate capability bound as a publication-gate check (typed rejection; never a silent clamp).
- The production geometry writer (not yet implemented — no formal geometry can be published before a profile exists) must emit coordinates as exact decimal text with at most `p` fractional digits and a unique canonical text per value. Whether that writer changes any bytes relative to the current binary64 round-trip writer — and therefore whether `format_version` must move from 1 to 2 (P2-09-25 §7) — is decided by fixture evidence in the adoption package.
- N2/N3 are submitted for product-owner sign-off **only** with this evidence attached. Test-local profile fixtures continue to follow the existing rule: test databases only, never a production code path (FOUNDATION-01C §4; plan.md §12).

## 9. Open numeric decisions requiring product-owner sign-off (N1–N6)

| ID | Decision | Constraint/basis |
|---|---|---|
| N1 | Maximum and minimum map size (extent magnitude limits), if any | Purely a product convenience/policy limit on the extent rectangle; **decoupled from numeric capability in r4** — storage is exact decimal (B3) and the content capability bound is per coordinate (B4′), so N1 neither enables nor restricts what content can publish. Must come from representative world-size fixtures. |
| N2 | Precision profile numeric values (`Q`, `t`, `s`) | ME-05-04 §11 gate 1: derived from World/Region/Locality/Site fixtures + platform tests (§8.6) |
| N3 | Rounding mode and numeric representation | `decimal-fixed/<p>` is the proposed V1 vocabulary (§8.1); the rounding mode and `p` come from fixture evidence (§8.3 step 2) |
| N4 | Whether the first adopted profile is extent-derived per Map or one project-level default profile | §5.7 rule 3; an extent-independent default needs explicit justification |
| N5 | Geographic-reference angular ground-error policy | ME-05-04 §5.1; only relevant if non-LocalCartesian references are adopted (not in V1) |
| N6 | Whether the extent diagnostic (§5.5) should additionally block first-slice publication (advisory-only in V1) | Product call after the first authoring slices |

Cross-reference check (r4): N1 → §5.4 rule 4, §9; N2 → §5.7, §8.3, §8.7; N3 → §5.7, §8.1, §8.3, §8.7; N4 → §5.7 rule 3, §9; N5 → §9 only (V1 is LocalCartesian); N6 → §5.5, §7 option D, §10 D6.

## 10. Task design decision records (D1, D2, D3, D6)

The work-package task statement requires decision records D1–D6. D4 and D5 live in the companion scene contract §13; this section records the four extent-side decisions in the required shape.

### D1 — Does Map Extent belong to the Initial State revision history?

- **Problem & impact:** a formal "what does this Map cover" fact is required (default framing, map-size status, PRODUCT-01 E2E-02). Placing it outside the revision chain would create a second edit authority that Undo cannot revert, contradicting FOUNDATION-01B/ADR-003/004/005.
- **Options:** (A) `core_map` columns; (B) Spatial Reference `valid_domain`; (C) default extent invented at creation; (D) presentation-owned extent; (E) per-revision Initial State complete state. A–D are rejected in §7.
- **Recommendation:** **E** (§4.2, §5.3): every revision carries its complete extent (rectangle or undeclared); revision zero is undeclared; member edits inherit the parent's extent; declare and clear append immutable children behind the existing CAS; a declared extent is bound into fingerprint composition v3.
- **Rationale:** reuses the member-revision machinery (CAS, fingerprints, Undo/Redo cursor moves) with zero new mechanisms; preserves the constraint that creation invents nothing; honours time-zero invariant 7 (complete state per revision); gives ME-01-04 §3.2's "extending Map Extent is a formal authoring operation" its single authoritative home.
- **Impact:** Domain — `MapExtent`, `MapExtentRules`, `DeclareMapExtent`, `ClearMapExtent`, inherited extent on the two member-edit paths (§6.1); DB — one forward migration adding four nullable TEXT columns and two CHECKs (§6.2); Renderer — none; no changes to `core_map`, `core_spatial_reference` or asset tables.
- **Acceptance:** EXT-001…EXT-014, EXT-017…EXT-028 (§13).

### D2 — How is the precision profile defined and validated?

- **Problem & impact:** `FirstSliceGeometryInsertionGate` fails closed for all formal geometry until a profile exists; inventing decimal places or tolerances would be un-justified policy.
- **Options:** (A) one global decimal-place count (forbidden by ME-05-04 §5.1); (B) hard-coded per-Map values; (C) fix the mechanism and the numeric model, adopt values only from representative fixture evidence via product sign-off.
- **Recommendation:** **C** (§5.7, §8): mechanism stays where FOUNDATION-01A put it (immutable, versioned `CoordinatePrecisionProfileRecord` on the Spatial Reference definition, all-or-none, fingerprint-covered); `NumericRepresentation` closed to `decimal-fixed/<p>` with `p ≤ 28`; derivation extent → `s` → `t` → `Q ≤ t/10` → exact `p*` (B1/B2 boundaries); representation bounded by exact Decimal rules (B3) and the per-coordinate capability bound (B4′); adoption via a new immutable definition version through the existing one-time binding replacement rule.
- **Rationale:** separation of frame from policy is the implemented FOUNDATION-01A design; ME-05-04 §5.1 mandates per-reference profiles derived from extent and feature size; with the gate already coded against the profile, adoption is a data-level act that needs no change to the gate; all boundary decisions are exact-decimal, so no floating-point artifact can flip an adoption decision.
- **Impact:** no schema change to adopt (profile columns already exist); the gates are untouched; the profile validator gains the relational rules (`Q ≤ t/10`, `e_q ≤ Q`, token vocabulary, B3/B4′ publication checks); fixture plan §8.6–§8.7 produces the evidence.
- **Acceptance:** NUM-1…NUM-6, DIAG-1…9, ME-05-04 §11 gate 1; until N2/N3 sign-off the gate keeps failing closed (unchanged behavior and tests).

### D3 — How do coordinate quantization and tolerance coordinate?

- **Problem & impact:** mixing quantization, authoring tolerance, hit-test, snap and render tolerances corrupts each other's semantics (ME-05-04 §5.3 forbids reuse); the advisory diagnostic must not guess when its arithmetic cannot decide.
- **Options:** (A) one global epsilon / one fixed slack constant; (B) per-purpose taxonomy in which each quantity has one definition, is counted once, and an undecidable comparison says so.
- **Recommendation:** **B** (§8.2–§8.5): four separately defined quantities — decimal quantum `q`, maximum rounding error `e_q`, per-coordinate decimal → binary64 conversion error `e_c`, render approximation error `e_r`; the map-space budget counts `e_q` and `e_c` once each per coordinate; `e_r` stays in pixel space; the advisory diagnostic is an **interval classification** against the semantic threshold `q` (§8.5), returning `Indeterminate` when the interval straddles the threshold; the tolerance categories of ME-05-04 §5.3 stay separate (hit/snap remain logical-pixel quantities).
- **Rationale:** a quantum is storage resolution, a rounding error is authoring-to-storage, a conversion error belongs to a specific operand, and a render error belongs to another space; r3's single slack constant could not be proven for all inputs (§8.5), and a classification that cannot decide must say so rather than guess — ME-05-04 §8 provides exactly that outcome.
- **Impact:** no schema effect; gives PRA-03 its tolerance boundary; one advisory comparison site in the application layer (the interval algorithm); WP-40-B1 inherits the pixel-space backend-conversion rule.
- **Acceptance:** §8.4 budget, §8.5 derivation, NUM-1…6, DIAG-1…9, CRS-010, CRS-011.

### D6 — Are out-of-extent objects warned or blocked by default?

- **Problem & impact:** once an extent is declared, the system must decide whether outside content is rejected, silently allowed, or allowed with a warning; this decides whether the extent becomes a precondition for content.
- **Options:** (A) hard reject / invalidate outside content; (B) no diagnostic at all; (C) structured advisory warning, non-blocking, not persisted as formal history.
- **Recommendation:** **C** (§5.5): existence is independent of extent; outside objects within the numeric capability bound remain valid formal content and render; shrinking or clearing the extent never deletes or clips; an object entirely beyond one quantum produces a structured non-blocking warning via the interval classification; within one quantum, partial overlap and undeclared extent produce none; undecidable comparisons return `Indeterminate`; coordinates beyond the capability bound are a publication-boundary rejection, not an extent effect.
- **Rationale:** ME-01-04 requires boundary assumptions to be *marked*, not silently enforced; hard rejection would convert an advisory world-model fact into an edit blocker (§7 option D); whether to additionally block publication is deferred as N6 with a product-evidence gate.
- **Impact:** no Domain rejection path; diagnostics computed at the application boundary; Renderer unchanged.
- **Acceptance:** EXT-008, EXT-009, DIAG-1…9; SCN-014 on the scene side.

## 11. Invariants

1. Map Extent exists only as a per-revision Initial State fact; no authoritative extent lives outside the revision chain.
2. Revision zero is undeclared; nothing invents one at creation.
3. Every revision carries its complete extent state; a member edit writes the parent's extent unchanged.
4. Every extent change is an immutable `snapshot_replace` revision behind CAS; Undo/Redo/branch semantics are exactly the member semantics.
5. A declared extent is covered by the revision content fingerprint (composition v3); the persisted composition version matches the extent shape; the version set is exactly `{1, 2, 3}` in both CHECK and dispatch.
6. Extent interpretation is bound to the Map's active Spatial Reference (unit/axis); no implicit conversion.
7. Geometry/Render Bounds are never written back as Map Extent; camera state is never persisted as extent.
8. The extent is never a coordinate capability bound or a geometry valid domain; coordinate capability is per coordinate, from the profile (B4′) and `System.Decimal` (B3).
9. Numeric limits (N1) and precision values (N2–N5) remain unset until product-owner adoption; the gate stays fail-closed.
10. Declaring, changing or clearing an extent never mutates, deletes or clips existing formal content.
11. No floating-point arithmetic participates in any formal numeric adoption decision (p*, B1–B4′); the advisory diagnostic returns `Indeterminate` rather than guess.

## 12. Error handling

| Condition | Outcome |
|---|---|
| CAS mismatch (stale expected revision/cursor) | typed conflict rejection; caller refreshes and retries — identical to member appends |
| Non-finite / degenerate extent | argument rejection before any write |
| Extent value outside `System.Decimal` representability (B3) | argument rejection on write; `CoreDomainDataException` on read |
| Extent declaration on a Map without Spatial Reference | conflict rejection (fail-closed) |
| Identical-extent re-declaration reaching Domain | follows the existing empty-diff rule (a child with identical content); the use case is expected to short-circuit before Domain (rule E5) |
| `ClearMapExtent` while undeclared | typed conflict rejection (nothing to clear) |
| Persisted version outside `{1, 2, 3}` | CHECK rejects the write; `CoreDomainDataException` on read (fail-closed) |
| Persisted version/shape mismatch (v3 without extent; v1/v2 with extent) | CHECK rejects the write; `CoreDomainDataException` on read |
| Extent text that does not parse/round-trip exactly | `CoreDomainDataException` on read; argument rejection on write |
| Fingerprint mismatch involving extent | read path rejects (fail-closed) — no silent tolerance |
| Coordinate beyond the B4′ capability bound at publication | typed rejection at the publication boundary (profile-adoption package); existing content untouched |
| Advisory axis undecided (`L ≤ q < U`) | `Indeterminate`; no classification reported |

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
| EXT-008 | Object entirely outside a declared extent (within B4′) | insertion succeeds; advisory warning per §8.5; nothing recorded in formal history |
| EXT-009 | Shrink or clear the extent past existing objects | objects untouched; diagnostics recomputed at read time |
| EXT-010 | Branches forked at different history boundaries | every Branch resolves the same Map active revision and the same extent; no row copied; a later extent edit is visible through each Branch's time-zero resolution |
| EXT-011 | Extent-less revision written after the change | composition v2; verifies under the v2 composition; `EmptySnapshotFingerprint` unchanged |
| EXT-012 | Identical-extent re-declaration | use case does not call Domain; a direct Domain call yields an empty-diff child with identical content (rule E5) |
| EXT-013 | Migration | forward-only; four nullable columns + two CHECKs; existing rows untouched; model snapshot regenerated; migration-count assertion 10 → 11 |
| EXT-014 | Camera pan/zoom beyond a declared extent | free navigation unchanged; only default framing uses the extent |
| EXT-017 | Declare extent, then **add** an object (Object insertion path) | child carries the same extent; composition v3; fingerprint covers it |
| EXT-018 | Declare extent, then **modify** an object (`AppendRevision`) | extent inherited unchanged |
| EXT-019 | Declare extent, then **remove** an object | extent inherited unchanged; member set shrinks |
| EXT-020 | Several consecutive ordinary revisions after a declaration | every revision carries the identical extent; all composition v3 |
| EXT-021 | Mixed sequence: declare → edit → clear → edit, with Undo/Redo at each step | the active revision's extent matches the expected state at every step; no mixed frame |
| EXT-022 | `ClearMapExtent` on a declared extent | child with undeclared extent, composition v2; member set unchanged; operation payload records `from`/`to` |
| EXT-023 | `ClearMapExtent` while undeclared | typed conflict rejection; no revision |
| EXT-024 | Undo a clear, then redo among sibling children (declare-A vs edit-B) | extent follows the selected child |
| **EXT-025** | Version/shape matrix (exact set, r4) | every row of the §6.2 version table accepted/rejected as stated: v1/v2 + NULL ok; v3 + rectangle ok; v1/v2 + rectangle rejected by CHECK; v3 + NULL rejected by CHECK; read of any injected mismatch → `CoreDomainDataException` |
| **EXT-026** | Extent text altered on a v3 row (triggers disabled in the test) | fingerprint mismatch; fail-closed read |
| **EXT-027** | Close/reopen across an extent chain (v2 → v3 → v3 → v2) | every revision resolves and verifies under its own persisted version |
| **EXT-028** | Undefined versions (r4) | write with `baseline_schema_version ∈ {0, 4, −1}` rejected by CHECK; read of an injected such row → `CoreDomainDataException`; CHECK and dispatch derive from one shared constant set (consistency test) |
| **DIAG-1…9** | Interval classification fixtures (§8.5, §8.6) | as tabulated |
| **NUM-1…6** | Numeric-model fixtures (§8.6) | as tabulated |

EXT-015/016 of r2 are superseded: their content is covered by DIAG-1…9 and by the single comparison site defined in §5.5.

## 14. Non-goals

- No wrap/periodic extents; no multi-polygon or non-rectangular extents.
- No Working Scope, Export Area, or extent-frame overlay persistence.
- No precision-profile numeric adoption; no max/min size adoption; no change to the profile record's fields.
- No Map-level numeric coordinate range (§7 option L); no extent-based insertion blocking (§7 option D).
- No changes to `valid_domain` semantics or the built-in reference; no Spatial Reference conversion workflow.
- No new operation kinds; no combined "extent + members" edit.
- No retirement of the pre-existing v1 read arm (out of scope; inventory recorded in §16.3).
- No PRA-03 projection/culling work and no camera clamping.

## 15. Downstream implementation dependencies

1. **WP-40-B1** consumes: the read projection's declared/undeclared extent (default framing) and scene Geometry/Render Bounds; map-size status uses the extent when declared, content bounds otherwise; the renderer content path inherits the pixel-space backend-conversion rule (§8.2 quantity 4).
2. **Profile-adoption package** (first-slice authoring prerequisite): profile validator rules (§8.1), exact `p*` and B1–B4′ checks (§8.3), the interval diagnostic (§5.5, §8.5), numeric fixtures (§8.6–§8.7), production geometry writer rule.
3. **First-slice authoring** stays blocked until N2–N4 adopt a profile via a new definition version; test fixtures may install test-local profiles (unchanged rule).
4. **PRA-03** may later use the extent for culling policy and inherits the tolerance taxonomy (§8.2); no dependency is created here.
5. **Phase 11 (Export)** will define Export Area; it must reference this contract's Map Extent, not redefine it.
6. Implementation of this contract (migration §6.2, Domain operations §6.1, read model §6.3) is its own follow-up work package after sign-off. The extent schema and operations do **not** depend on N1–N6 and may be implemented independently of profile adoption; **WP-40-B1's real-content path** still depends on both this contract's implementation and the N2–N4 adoption, because no formal content can exist while the insertion gate fails closed (companion contract §12).

## 16. Revision history and review response

### 16.1 r4 response to the second independent review of r3

| Review item | Finding | Disposition |
|---|---|---|
| **EXT-R4-01** | B4 used the extent's M as the content magnitude bound, contradicting §5.5 (objects may lie outside the extent). | §8.3 B4′: per-coordinate bound `u·\|x\| ≤ Q ⇔ \|x\| ≤ Q·2^53` (exact decimal), enforced at the publication boundary by the adoption package; the extent-derived form withdrawn. Map-level numeric range evaluated and rejected (§7 option L) so the extent never becomes a valid domain. §5.5 behavior table added (outside-extent-but-within-bound vs beyond-bound); budget §8.4 now per coordinate; N1 decoupled from capability (§9); NUM-4 rewritten. "No auto-delete/clip" unchanged. |
| **EXT-R4-02** | `digits(M) + p ≤ 28` is not the Decimal constraint. | §8.3 B3 rewritten to the exact coefficient/scale model: `k = \|x\|·10^p ∈ ℤ`, `0 ≤ k ≤ 2^96 − 1`, `p ≤ 28` (`p_max = 28`); exact `M_max(p) = (2^96−1)·10^-p` with worked values; sign symmetry; out-of-range = write rejection / read corruption; NUM-3 covers max/min, ±, max scale, `k = 2^96−1` vs `k = 2^96`, just-over-bound. All arithmetic exact integer/decimal. |
| **EXT-R4-03** | `σ = q + 4uB` was asserted, not proven; the required slack is exactly `4uB` at the worst case (zero margin), so it cannot hold for all inputs. | §8.5 replaced with the interval classification algorithm: per-axis signed separation `t`, derived bounds `L = t/(1+u) − uS`, `U = t/(1−u) + uS` with a two-line proof and outward rounding; decision rule warn / no-warning / `Indeterminate` against the threshold `q`; fixed σ removed; verified numerically across near-zero, `q > B`, huge magnitudes and negative coordinates; DIAG-1…9 rewritten (DIAG-2's expected outcome changes from silent clear to `Indeterminate` at the exact-quantum razor edge). |
| **EXT-R4-04** | The CHECK used an open `>= 3` range; undefined versions needed explicit rejection aligned with the dispatch. | §6.2: CHECK enumerates exactly `{1, 2, 3}` with the shape mapping; the Domain dispatch's switch is exact-match on the same set with one shared constant set so they cannot drift; undefined versions are rejected by CHECK on write and by the dispatch's typed exception on read; EXT-025 rewritten as a version/shape matrix and EXT-028 added. v1/v2 read capability retained; no new compatibility layer. |
| **EXT-R4-05** | `Math.Log10` must not decide precision boundaries. | §8.3 step 2: `p*` is the exact decimal loop `min{ p ≥ 0 : c·10^p ≥ 1 }` (scale shift + integer comparison); B1/B2 restated in exact form with the at-boundary / ±ε cases (X1–X6, all computed by the exact algorithm and verified programmatically); floating-point helpers forbidden in the decision path (invariant 11); NUM-1/NUM-2 updated. |

### 16.2 Changes from r3 to r4

| Area | r3 | r4 |
|---|---|---|
| Capability bound | B4 `u·M ≤ Q` with M from the extent | B4′ per coordinate `\|x\| ≤ Q·2^53`, publication-boundary enforcement; extent decoupled (§7 option L rejected) |
| Decimal bound | `digits(M) + p ≤ 28` | exact coefficient/scale model; `p_max = 28`; exact `M_max(p)` |
| p* derivation | `ceil(log10(1/(2Q)))` (float) | exact decimal loop; B1/B2 exact; X1–X6 examples |
| Advisory comparison | fixed `σ = q + 4uB` | interval algorithm with proof; `Indeterminate` outcomes; no σ constant |
| Version CHECK | `>= 3` open range | exact `{1, 2, 3}` enumeration; shared constant set with dispatch; EXT-025/028 |
| Error budget | `e_c ≤ u·M` extent-based | per-coordinate `e_c ≤ u·\|x\| ≤ Q` |
| Behavior table | — | §5.5 table for outside-extent/beyond-capability/undecidable |
| Tests | EXT-001…027, DIAG-1…7, NUM-1…6 | EXT-001…014, 017…028; DIAG-1…9; NUM-1…6 rewritten |

### 16.3 Data inventory for EXT-R3-05 (unchanged, still valid)

Inventory performed 2026-11-30, read-only (`mode=ro&immutable=1`), on the Windows development machine: **1** registered project package; 5 Maps; 5 Initial State revisions, **all revision zero** (3 × v1, 2 × v2); 0 non-zero revisions, members, revision Assets, Assets or objects; fingerprints are exactly the v1/v2 empty constants; all 10 master migrations applied; 6 test files exercise the v1 arm. Conclusions unchanged: v2 is live (written for every extent-less revision); no compatibility layer, backfill or dual-read; v1-arm retirement remains a separate decision with this inventory as input; macOS not inventoried (the shape rule does not depend on it).

### 16.4 Sign-off readiness

| Ready to sign now (design-level; no numeric adoption) | Still requires product decision / evidence |
|---|---|
| D1 extent model: complete per-revision state, rules E1–E5, `DeclareMapExtent`/`ClearMapExtent`, `snapshot_replace` only | N1 extent size limits (policy; decoupled from capability) |
| Storage: four invariant-decimal TEXT columns; exact version set `{1, 2, 3}`; fingerprint v3 shape rule; migration 10 → 11 | N2/N3 profile values (`Q`, `t`, `s`, rounding, `p`) — awaits §8.6–§8.7 fixture evidence |
| Numeric model: four-quantity taxonomy; exact `p*` algorithm; B3 exact Decimal rules; B4′ per-coordinate bound (as a *rule*; its numeric consequences activate only with N2/N3) | N4 profile adoption shape (per-Map vs project-level) |
| Advisory interval classification with `Indeterminate` (algorithm is fully specified; runs only after profile adoption) | N5 angular policy (out of V1) · N6 warning escalation |
| Scene-side definitions consumed by reference (companion §5.4–§5.6) | Whether the UI exposes Clear Extent (Domain operation exists regardless) · threshold semantics "one quantum = boundary contact" as the advisory policy constant (recommended; confirm at N6 review) · `format_version` 1 → 2 for the decimal-exact writer (fixture evidence) |

### 16.5 Unresolved issues

| Issue | Why unresolved | Owner / next gate |
|---|---|---|
| N1–N6 numeric values | Require fixture evidence that does not exist yet | Product owner, after §8.6–§8.7 evidence |
| B4′ enforcement placement (envelope evidence vs gate transaction) | Both are inside the adoption package's scope; exact split is implementation design | Profile-adoption package |
| Relation between `t` and `s` | A per-fixture product decision | Fixture design |
| Whether extent edges should be grid-aligned | No consumer needs it; revisit only if diagnostics show noise | After first authoring slices |
| `format_version` 1 → 2 for the decimal-exact geometry writer | Depends on byte-level fixture evidence | Profile-adoption package |
| v1 read-arm retirement | Out of scope; needs its own decision | FOUNDATION-01B/01C owners, with §16.3 as input |
| macOS-side data inventory | Not reachable from this session; the version-shape rule does not depend on it | Next macOS validation pass |
