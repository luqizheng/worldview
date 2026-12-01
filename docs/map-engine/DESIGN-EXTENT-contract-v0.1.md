# DESIGN-EXTENT — Map Extent Design Contract V0.1

- Version: 0.1 (revision **r12**, 2026-12-01 — DESIGN-EXTENT-SCENE-R10-FIX-02: closes persistence-port profile bypass, makes the Provenance Q field unambiguous and refreshes review metadata; retains r10 numeric decisions; documentation-only)
- Date: 2026-12-01 (r1 2026-11-29; r2–r9 2026-11-30; r10–r12 2026-12-01)
- Status: READY FOR THIRD INDEPENDENT DESIGN REVIEW — FIX-02 closes the 1 P1 + 3 P2 findings from review 02; N2/N3 product decisions and four-platform evidence remain accepted; independent acceptance is still pending and no implementation is authorized
- Work package: DESIGN-EXTENT + DESIGN-SCENE (plan.md §10 execution queue, order #10; current review branch `docs/extent-n2-n3-contracts-consolidated`; r10 sign-off synchronization originated in WP-DESIGN-EXTENT-N2-N3-CONTRACT-SYNC-01)
- Baseline: master `be78741f29e7c46ddca1fdc1a19d4ea7b47bb08b` (PR #58 merged at `20d6c81`, head `4d36eea`); review history on `design/extent-scene-contracts` (r2 `c15fac2`, r3 `f1437f8`, r4 `4b5a886`, r5 `1fbc3ce`, r6 `96b83f6`, r7 `bafbcfb`, r8+R1 `2641264`, R1 review report at `d969854`). All §2 code facts were re-verified at master `be78741` for r3 and remained valid through r8 (design-only revisions); **r9 changes Core Domain code** — §2 binding-related phrasing reflects the pre-r9 state, and §21 records the post-r9 code facts. The companion R8 work package (HEAD `ba8c8e6`) changed only DESIGN-SCENE; its numbering is a separate document series — this contract's r7→r8 is the DECISIONS-01 revision.
- Depends on: ME-01-04 V0.1; ME-05-04 V0.1; P2-09-25 V0.1; Map Space and Spatial Reference Ownership Contract V1; FOUNDATION-01 time-zero contract V1.0; FOUNDATION-01A/B/C (implemented); ADR-002/003/004/005; ARCH-01 decisions accepted v1.0
- Companion contract: [DESIGN-SCENE-contract-v0.1.md](DESIGN-SCENE-contract-v0.1.md) — Geometry/Render Bounds and scene-side consumption of Map Extent are defined there by reference to this document

## 1. Problem statement

The product needs an authoritative, formal notion of "how much of the world this Map covers":

1. WP-30C shipped fit-to-window only for the transient demo fixture; formal maps have no authoritative extent, so the status bar states honestly that map size is unavailable. A formal source of "default view" and "map size" is missing.
2. PRODUCT-01 E2E-02 requires the canvas to render "its defined background and map extent/state"; the smallest correct map extent contract is PRODUCT-01 open question #3.
3. FOUNDATION-01A deliberately shipped a coordinate frame **without** a precision profile and **without** a finite valid extent, and gated both numeric decisions on this work package. The first-slice geometry insertion gate (`FirstSliceGeometryInsertionGate`) requires a precision profile, so formal POI/River/Landmass publication currently fails closed.
4. ME-05-04 §5.1 and P2-09-25 §5 require a LocalCartesian precision profile grounded in the declared world extent and smallest meaningful feature size. V1 adopts the L0 model: Extent is an adoption precondition and provenance snapshot; the author supplies `s`, and the profile values follow the fixed rules in §5.7 and §8.
5. Map creation and content editing are already formal, revision-tracked operations; an extent design that bypasses that history model would create a second, contradictory edit authority.

This contract defines what Map Extent **is**, where it **lives**, how it is **created, inherited, changed, cleared and validated**, and the **numeric model and adopted V1 precision policy** it feeds (including the separate capability bounds on coordinate values).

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
| ME-05-04 V0.1 §5.1, §5.3, §8 | Per-reference precision profiles, separate error categories and measurement result vocabulary. Its earlier recommendation to derive the LocalCartesian profile from Extent + smallest feature size is **superseded for V1 LocalCartesian** by the signed L0 specialization in §5.7/§8.3/§22: author supplies `s`; Extent is prerequisite, Gate M input and immutable provenance only. The remaining ownership/error-budget/measurement principles continue to apply. |
| P2-09-25 V0.1 §5, §7 | Coordinates are stored as canonical decimal numbers with a declared **maximum absolute** quantization error, rounding mode and domain validation; serializer changes that alter bytes require a format version change or an explicit canonicalization migration. |
| Spatial Reference Ownership Contract V1 | Map Space identity ≠ Map Extent; valid domain belongs to the immutable Spatial Reference definition; definitions are shareable and immutable; binding lifecycle per §7 there (r9: initial configuration via `BindInitial`; empty-Map adoption/readoption via the atomic `AdoptDefinition` operation; direct replacement prohibited once coordinate-bearing content exists). |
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
4. **No minimum or maximum map size is adopted in V1 — N1 CLOSED (§20.2).** Every rectangular bound whose four values are legal `System.Decimal` values and satisfy rule 1 is an admissible extent; there is no additional Map-level magnitude fence. This is *not* "unbounded numerically": `System.Decimal` representability (B3, §8.3) still bounds each stored value, and the profile's per-coordinate capability bound (B4′, §8.3) still bounds every publishable coordinate — both are fail-closed and neither is a Map-level rule. The extent is the Map's formal coverage, **not** the legal domain of geometry and **not** an object-existence boundary (§4.3, §5.5). A future product decision to show "suggested map size" hints is an independent UX policy; it must not be expressed as a coordinate-legality or publication rule. The validator remains structured so that a future adopted limit would be one bounded rule addition, not a schema change.
5. The target revision's persisted composition version must match its extent shape (§6.2).

### 5.5 Objects outside a declared extent (r3 — EXT-R3-03; behavior clarified r4 — EXT-R4-01)

Per ADR-003's independent dimensions (execution / existence / warning):

- **Existence is independent of extent.** Formal objects outside a declared extent are valid formal content; they render (scene bounds are content-derived, companion contract §5.5). Shrinking or clearing the extent never deletes, clips or rejects existing objects, and no migration- or cascade-style reconciliation runs.
- **Warning dimension.** An object whose content envelope (the geometry bounds of its components — formal coordinates only, no ink) lies **entirely outside** the declared extent produces a structured, non-blocking diagnostic at the application boundary; partial overlap produces none. The warning is advisory state — not a Domain rejection and not persisted as formal history.
- **Classification.** For each axis, the separation between the envelope and the extent is decided by the **exact rational classification** of §8.5 (r5), with the semantic threshold "more than one decimal quantum beyond the boundary". The outcome per object is: warning (some axis separates beyond one quantum), no warning (every axis overlaps or lies within one quantum), or `Indeterminate` (defined defensively; no reachable trigger through gate-published data — see §8.5). The comparison consumes **exact decimal text** (extent TEXT columns and canonical Asset coordinates), never binary64 values; the formal Domain layer performs no extent comparison at all; the arithmetic lives only in the application layer (insert confirmation and read time).
- **Two independent boundaries — behavior table (r4):**

| Situation | Formal validity | Rendering | Extent diagnostic |
|---|---|---|---|
| Object outside the declared extent, coordinates within the numeric capability bound (§8.3 B4′) | **valid** — inserted, never deleted or clipped | renders | advisory warning if entirely beyond one quantum (§8.5); none for partial overlap or undeclared extent |
| Coordinate beyond the numeric capability bound (§8.3 B4′) | **cannot be published** — typed rejection at the publication boundary (profile-adoption package, §8.7); existing content is untouched | — | not reached (no publication) |
| Value violating `System.Decimal` representability (§8.3 B3) | argument rejection on write; `CoreDomainDataException` on read (cannot occur through the gate) | — | — |
| Advisory input not available as exact decimal text (sourcing-rule violation, §8.5) | object remains valid | renders | diagnostic fails — never falls back to binary64 values, never guesses |

- The capability bound is **per coordinate** and belongs to the precision profile's representation semantics; it is not stored or enforced as a Map-level rectangle, and it does not make the extent a valid domain (§4.3, §7 option L).
- Rationale: ME-01-04 requires boundary assumptions to be *marked*, not enforced silently; hard rejection would make the extent a precondition for content and would convert an advisory world-model fact into an edit blocker. The alternative (hard reject) is recorded in §7 as the rejected option.
- **V1 decision — N6 CLOSED (§20.5): Advisory-only.** The boundary classification above remains an application-layer diagnostic: it never becomes a Domain rejection and is never written into formal Initial State history (ADR-003's warning dimension stays independent of existence and execution). The three outcomes are strictly separated: (i) extent out-of-bounds → object remains valid and renderable, publish proceeds, an advisory warning may be raised; (ii) B3 `System.Decimal` representability failure → rejection on write (read: `CoreDomainDataException`); (iii) B4′ per-coordinate capability failure → typed rejection at the publication boundary. N6 does **not** weaken the B3/B4′ fail-closed gate; §7 option D stays rejected.
- Insertion while **undeclared**: no extent diagnostic is produced (there is nothing to compare against); declaring an extent later that leaves existing content outside surfaces the warning at declaration review time, never retroactively against past operations.

### 5.6 Camera navigation impact

- **No hard clamping in V1.** Panning/zooming beyond the extent is not blocked; the camera remains free presentation state. Clamping policy belongs to ME-06/PRA-03 interaction design and is explicitly deferred.
- **Defaults only, not freedom:** when an extent is declared, "fit to map" centers on the extent rectangle with a margin and derives zoom from it (replacing the current demo-only `FitCamera` for formal maps); when undeclared, the existing fallbacks apply (scene content bounds → neutral default camera).
- The renderer may optionally draw an extent frame later as a **presentation-only overlay** (explicit `presentation:` provenance per Renderer Contract §4.2); V1 scene content does not include it.

### 5.7 Precision profile adoption path (the fail-closed gate)

This contract fixes the **mechanism, ownership, derivation scope, numeric model and V1 numeric policy** of the precision profile. N2/N3 are closed by the product-owner decisions and accepted evidence recorded in `EXTENT-N2-N3-OPEN-DECISIONS.md` and the SIGNOFF-01 report; this section is the normative contract expression of those decisions (§9, §22).

1. Ownership stays where FOUNDATION-01A put it: an immutable, versioned `CoordinatePrecisionProfileRecord` attached to the Spatial Reference definition; all-or-none persistence; fingerprint-covered.
2. Adoption is a formal, provenance-recorded act: a new immutable definition **version** bound to the Map — never an in-place mutation of a referenced definition (ownership contract V1 §3 rule 6). There are two distinct paths: (a) **first adoption and any re-adoption before coordinate-bearing content exists** go through the atomic empty-Map adoption operation (`MapSpatialReferenceService.AdoptDefinition` / `ICoreDomainDatabase.AdoptMapSpatialReference`, ownership contract V1 §7; r9 — WP-DESIGN-EXTENT-R1-EMPTY-MAP-READOPTION-CLOSURE): one transaction creates the new immutable Map-specific definition and updates the binding; no geometry conversion is required; (b) **definition change after coordinate-bearing content exists** requires a separate conversion workflow. The latter is not implemented today and remains a dependency only for that post-content case (§15 item 7, §20.3).
3. **V1 uses L0 — no scale tiers and no Extent-to-level mapping.** This is the signed-off LocalCartesian specialization and supersedes the earlier profile-selection source wording in ME-05-04 §5.1 and P2-09-25 §5: Extent magnitude does not choose the precision values. P2-09-25's error-budget requirement `Q ≤ t/10` remains in force and is made exact as `Q=t/10` below. Geographic references retain their separate angular/ground-error policy and are not decided here. The Map must first have a declared, valid Extent; that Extent is captured as immutable adoption provenance and supplies `M = max(|MinX|, |MinY|, |MaxX|, |MaxY|)`. The author then supplies a positive `s` (smallest meaningful feature size). The system derives `t = s / 2` and `Q = t / 10 = s / 20` exactly; it does not infer `s`, `t`, `Q` or `p*` from the Extent magnitude. The profile is admissible only if the exact Extent capability-coverage gate `t ≥ 10·u·M` holds, where `u = 2^-53` (§8.3). This gate proves that every coordinate within the declared Extent is representable under the selected profile; it does **not** make the Extent a geometry legal domain or prohibit content outside it (§4.3, §5.5, §8.3 B4′).
4. **N4 CLOSED (§20.3) — per-Map immutable ownership is retained, with an explicit lifecycle (r9: readoption enabled).** The Profile remains owned by the immutable Spatial Reference definition (Option C rejected) and is not a project-level default (Option A rejected). Each Map adopts a Map-specific immutable definition version whose Profile is derived from that Map's author-supplied s under the fixed V1 rules. The Map's declared Extent is required for Adoption, supplies the exact capability gate and is captured in provenance; its magnitude does not derive the Profile values. While the Map has no coordinate-bearing formal content, adoption may be repeated (Built-in Default → V1 → V2 → V3 …): every adoption atomically creates a new immutable definition and rebinds only that Map, requires the candidate's **coordinate frame to be equivalent to the current binding** (kind, unit, axis order, dimension, wrap behavior, vertical reference, valid domain, definition parameters, measurement capabilities — only identity, version, Profile, provenance and creation time may differ), and is rejected if frame equivalence cannot be proven (fail-closed; a frame change always requires the conversion workflow). A Map that already has coordinate-bearing content may change its definition only through the separate post-content conversion workflow. After adoption, the Profile and its derivation provenance are frozen in that immutable definition version: later Extent edits or clearing do not mutate, replace, or invalidate the bound definition automatically. A later Extent may motivate an explicit new Profile adoption, but that is a separate operation; if coordinate-bearing content exists, it requires conversion. Deriving a Map-specific Profile inside a definition shared by Maps is prohibited; adoption **creates only** a new definition version whose complete coordinate interpretation and Profile are appropriate for the target Map (r9 wording fix: "creates/reuses" withdrawn — reuse of a version derived from another Map would contradict the single-source provenance rule). B3/B4′ remain the independent fail-closed publication bounds.
5. Until first adoption succeeds, `FirstSliceGeometryInsertionGate` keeps failing closed, and Field Revision publication keeps requiring the profile — unchanged behavior, unchanged tests.
6. **Adopted V1 profile policy (N2/N3 closed).** The author supplies `s`; it must be a positive `System.Decimal`. `t = s/2` must be exactly representable as a positive `System.Decimal` and, after normalization, have scale ≤ 27. `Q = t/10 = s/20` is exact and must pass Gate Q1 (`System.Decimal` representability); no rounding, truncation, saturation or automatic correction is allowed. V1 uses `MidpointRounding.ToEven` only, with `e_q = q/2`, `q = 10^-p`, and `p* = min{p ≥ 0 : 2·Q·10^p ≥ 1}` by exact integer arithmetic. The stored token is exactly `decimal-fixed/<p*>` (`p* ≤ 28`, Gate Q2). There is no World/Region/Locality/Site tier table and no implicit default `s`. The profile is still installed only through the Map-specific immutable Spatial Reference adoption lifecycle; test-local DB fixtures remain test-only (plan.md §12).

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
| **D. Hard-reject objects outside a declared extent** | Converts an advisory boundary into an edit blocker; makes extent a precondition for content; conflicts with ADR-003's independent existence dimension and ME-01-04's mark-don't-silently-enforce philosophy. **Rejected for V1 by N6 (§20.5): Advisory-only.** Kept as a future policy option only if product evidence demands it; its adoption would be a new decision, not an N6 reopening. |
| **E. Presentation-owned extent (viewport fixture like the demo constants)** | A derived cache would own a formal world fact; renderer reading/writing formal truth violates the architecture boundary (plan.md §2.2). |
| **F. Extent only on the revision that declares it; other revisions NULL** (r2 wording) | A member edit would silently reset the extent to undeclared, contradicting time-zero invariant 7 (a revision is a complete representation) and rule E1. |
| **G. Extent-less children written as "extent unchanged" deltas** | Requires parent traversal to resolve state, breaks "each revision verifies independently" and adds a resolution rule for no benefit; complete state costs four nullable columns. |
| **H. Single `map_extent_json` column via `CanonicalJson.Canonicalize`** | The canonicalizer re-emits non-integer numbers through `double`; the extent would pass through binary floating point, contradicting §5.1 and the profile discipline. |
| **I. New operation kinds (`map-extent-declared` / `-changed` / `-cleared`)** | Amends the closed FOUNDATION-01B §4 vocabulary and the one-operation-per-revision invariant for no gain; `snapshot_replace` plus an `extent` member in the descriptive payload expresses the same transition. |
| **J. All new revisions written as v3, v2 retained as a legacy read arm** (r2 wording) | Turns a live composition into a legacy one, needs a new v3 empty-snapshot constant, changes Map creation and makes every chain mixed — more concepts for no benefit (§16.3). |
| **K. Retire the v1/v2 read arms (unsupported ⇒ fail closed)** | Every existing developer map has a v1 or v2 revision zero; retiring the arms makes every existing project unreadable. It buys nothing over the shape rule (same number of arms) and contradicts 01B §9 ("preserves useful development state"). |
| **L. Map-level numeric coordinate range as a separate authority** (EXT-R4-01 option) | `System.Decimal`'s representability (B3) and the profile's per-coordinate capability bound (B4′) already bound coordinates exactly where they act — at representation and publication. A new Map-level numeric fence would duplicate those bounds, need its own schema/governance, and — being a rectangle-shaped number pair — invites exactly the misuse EXT-R4-01 forbids: being read as a semantic coverage boundary. The extent must not become a geometry valid domain through the back door. **Confirmed by N1 (§20.2): no V1 Map size limit; this option remains rejected.** |

## 8. Numeric model of the precision profile (r3 — EXT-R3-01/03; r4 — EXT-R4-01/02/05)

N2/N3 policy is adopted and closed by the signed product decision and SIGNOFF-01 evidence (§22). This section fixes the **model and normative V1 values** (what each quantity means and how it is derived, in exact arithmetic), the **Extent Adoption capability gate**, the **per-coordinate publication bound** B4′, and the **rigorous classification algorithm** for the advisory diagnostic. Worked examples remain derivation demonstrations, not implicit author defaults.

### 8.1 What the profile record holds

CoordinatePrecisionProfileRecord remains the implemented owner of the immutable precision policy (§2 item 11). Its existing fields carry the selected policy; no new database column is required.

- NumericRepresentation is exactly decimal-fixed/<p*> for V1 LocalCartesian, where 0 ≤ p* ≤ 28. Coordinates are stored as exact decimal values with at most p* fractional digits.
- Q = MaximumAbsoluteQuantizationError, t = MinimumAuthoringTolerance and s = SmallestMeaningfulFeatureSize are positive absolute lengths in the coordinate unit. V1 fixes t=s/2 and Q=t/10=s/20. The author supplies s; the Extent is not an input to this derivation.
- The profile does not store p* separately; p* is carried by the representation token and must equal the exact derivation in §8.3.
- **Canonical decimal text (normative).** Every System.Decimal value placed in ProvenanceJson, a fingerprint payload or invariant TEXT persistence is rendered from its exact sign/coefficient/scale tuple as follows: remove trailing zeros from the coefficient while scale > 0; if the coefficient is zero, emit exactly "0"; otherwise render fixed-point base-10 digits with the decimal point inserted according to scale (prefix "0." and required zeros when digit count ≤ scale). Emit one leading "-" only for a negative nonzero value. Never emit exponent notation, leading "+", redundant integer leading zeros or trailing fractional zeros. Thus equivalent values such as 1.2300 and 1.23 have the same canonical text "1.23"; negative zero is "0". Do not rely on a platform-default Decimal.ToString format. The current SQLite adapter helper `FormatDecimal` uses `decimal.ToString("G29", CultureInfo.InvariantCulture)`; that existing formatter is not the normative algorithm. Before Profile Adoption, the adapter must use a dedicated exact formatter implementing this fixed-point rule for invariant TEXT persistence, with vectors for minimum/maximum Decimal, scale 0/28, trailing-zero equivalence, negative zero and values that would otherwise be rendered in exponent notation.
- **DefinitionFingerprint exactness (mandatory implementation gate).** Current SpatialReferenceRules.ComputeFingerprint serializes the three Profile Decimal members as JSON numbers before RFC 8785 JCS canonicalization. RFC 8785 JSON numbers use the IEEE-754 binary64 number model and cannot preserve every System.Decimal identity. For V1, the fingerprint payload must encode MaximumAbsoluteQuantizationError, MinimumAuthoringTolerance and SmallestMeaningfulFeatureSize as canonical decimal JSON strings, not JSON numbers. ProvenanceJson decimal values are also JSON strings. JCS canonicalizes object keys and strings; SHA-256 covers the canonical UTF-8 JSON bytes. A change to any exact decimal value must change DefinitionFingerprint; equivalent decimal lexemes must canonicalize to the same fingerprint.
- **Required fingerprint vectors.** Include (a) distinct System.Decimal values such as 1 and 1.0000000000000001 that collapse to the same binary64 value but must produce different canonical strings and different fingerprints; and (b) equivalent lexemes such as 1.2300 and 1.23 that must produce the same canonical string and fingerprint. Current production code does not yet satisfy the string-encoding requirement; Profile Adoption must not ship until the implementation and these vectors pass. There is no legacy fingerprint compatibility path because no production Profile-bearing data exists.

### 8.2 The four quantities

P2-09-25 §5 recommends storing coordinates as canonical decimal numbers with a declared maximum absolute quantization error. r2 conflated this with a magnitude-dependent step. The model has four distinct quantities:

| # | Quantity | Symbol and definition | Arises at |
|---|---|---|---|
| 1 | Decimal quantum | `q = 10^-p`: the spacing of the profile's **p-grid** — the set of representable coordinates `{k · 10^-p : k ∈ ℤ, \|k\| ≤ 2^96 − 1}` (B3) — i.e. the minimum distance between two **distinct p-grid coordinates**. **Uniform over the whole grid: it does not depend on coordinate magnitude.** Distances between coordinates in the model's decisions are exact rational distances between exact decimal values — never distances measured on arbitrary reals or binary64 approximations. The adjacent-coordinate rule — the p-grid coordinate adjacent to `x` on the positive side is exactly `x + q` — holds **when `x` is itself on the p-grid** (on-grid addition). An Extent boundary (§5.1) is an arbitrary legal decimal and is **not guaranteed on-grid**: for an off-grid boundary `E`, `E + q` is **not** "the next p-grid coordinate" — it is the exact decimal at exact rational distance `q` from `E`, carrying `E`'s off-grid offset (r7 — EXT-R6-F01; the on-grid/off-grid case split is §8.5). Boundary equality (`d = q` exactly) belongs to the classification categories of §8.5. | storage representation |
| 2 | Maximum rounding error | `e_q`: bound on `abs(stored − authored)`. V1 uses round-to-nearest, ties-to-even (`MidpointRounding.ToEven`), so `e_q = q / 2`. Other rounding modes are not valid V1 profile values. The profile must deliver `e_q ≤ Q`. | authoring → storage |
| 3 | Decimal → Double conversion error | `e_c(x) ≤ ½ ulp(x) ≤ u · abs(x)` with `u = 2^-53 ≈ 1.1102 × 10^-16`, for a correctly rounded conversion of the stored decimal text to IEEE-754 binary64. **Per coordinate** — bounded by that coordinate's own magnitude, not by the extent's (§8.3, B4′). | storage → binary64 consumers: the scene path only (the advisory classification performs no binary64 conversion since r5 — §8.5) |
| 4 | Render approximation error | `e_r`: deviation, measured in **logical pixels**, between the transformed scene coordinate and what the backend rasterizes — camera-transform arithmetic (binary64) plus conversion to the backend numeric format (binary32 for Skia path coordinates: ≤ `2^-24 · abs(pixel)`). | renderer |

Corrections to r2 that remain in force: `10^-p · abs(E)` is not a quantum; "render approximation error is zero" was wrong in general; the demo renderer's pre-matrix binary32 cast is diagnostic-only and not a precedent.

### 8.3 Derivation (exact arithmetic; no floating point in any decision)

**V1 input and derivation rules (N2/N3 adopted).** The author supplies `s` as a positive `System.Decimal`. Normalize its exact coefficient/scale pair. Derive `t = s/2` exactly; reject if the result is not exactly representable as a positive `System.Decimal` or its normalized scale exceeds 27 (`t_half_not_decimal_representable`). Do not round or clamp. Derive `Q = t/10 = s/20` exactly. Gate Q1 requires normalized `Q` scale ≤ 28 and `|nQ| ≤ 2^96−1`; violation rejects adoption with a typed `gate_q1_q_not_representable` outcome. The legal Q domain is the image of legal `t` values under ÷10; `Q` = max Decimal is not legal because no legal `t` can produce it. Normalize coefficient/scale pairs by stripping trailing zeros while scale > 0. Values outside the legal domain may appear only in clearly marked synthetic BigInteger comparator-stress tests, never as profile inputs or publishable coordinates. `M` is the largest absolute coordinate among the four declared Extent edges. It is **not** an input to `s`, `t`, `Q` or `p*`; it is used only by the separate fail-closed Extent capability-coverage gate below. The Extent remains arbitrary legal decimals and does not become a content boundary.

**Step 1 — derive Q and enforce Gate Q1 (exact arithmetic).** `t` is a positive `System.Decimal` with normalized scale `sT ≤ 27`. Given its exact coefficient/scale pair `(nT,sT)`, derive `Q = t/10 = (nT,sT+1)` exactly and normalize by removing trailing coefficient zeros. Under the adopted V1 `t` domain, `Q` has normalized scale ≤28 and coefficient magnitude ≤`2^96−1`; Gate Q1 nevertheless explicitly checks both conditions and rejects if either fails. `Q` is not an author input and is not an arbitrary decimal: it is exactly the image of a legal `t` under division by ten. `Q` = max Decimal is not a legal profile value because no legal `t` can produce it. Values outside this legal domain may appear only in clearly marked synthetic BigInteger comparator-stress tests, never as profile inputs or publishable coordinates.

**Step 2 — choose the V1 decimal grid exactly (nearest / ToEven only; exact integer arithmetic).** Since `e_q = q/2` and `q = 10^-p`, the minimum admissible decimal-place count is:

```
Gate Q1 (Q representable, r5):  after normalization, require  sQ ≤ 28  AND  |nQ| ≤ 2^96 − 1
    → violated ⇒ REJECT the profile adoption ("maximum absolute quantization error is not
      representable as System.Decimal"). No truncation, saturation or silent precision loss.

nearest / ToEven:  e_q = 10^-p / 2
        ⇒ p* = min{ p ≥ 0 : (2·nQ) · 10^p ≥ 10^sQ }

Gate Q2 (implementable): p* ≤ 28; otherwise reject adoption (`gate_q2_p_star_exceeds_decimal_scale`). Under Gate Q1, p* ≤ 28 follows from nQ ≥ 1 and sQ ≤ 28; Gate Q2 remains an explicit defensive assertion. `Math.Log10` and every floating-point helper are forbidden in the decision path.
```

**V1 Extent capability-coverage gate (OD-N2-4; separate from p* derivation).** Let `M = max(|MinX|, |MinY|, |MaxX|, |MaxY|)` from the declared Extent and `u = 2^-53`. Profile Adoption succeeds only if `t ≥ 10·u·M` (equivalently `u·M ≤ Q`, because V1 fixes `Q=t/10`). Equality is accepted. This is an exact rational/integer comparison, not a floating-point or rounded Decimal multiplication. For normalized decimal pairs `t = (nT,sT)` and `M = (nM,sM)`, accept exactly when:

```
nT · 2^53 · 10^sM  ≥  10 · nM · 10^sT
```

Failure returns a typed `extent_capability_exceeded` rejection and must not create a definition or change the Map binding. This adoption gate guarantees that every coordinate within the declared Extent satisfies the profile's B4′ per-coordinate capability bound. It does **not** prohibit coordinates outside the Extent: every published coordinate, inside or outside, is independently checked by B3/B4′ at publication. The Extent remains formal coverage, not a geometry legal domain.

- **B1 — exact power of ten (nearest).** If `(2·Q)·10^k = 1` exactly for some integer k, then `p* = k` and `e_q = 10^-k/2 = Q` **exactly — allowed** (the requirement is ≤, not <), with zero margin: any smaller Q at the same scale moves `p*` to `k + 1`. Example: Q = 0.05 → 2Q = 0.1 → p* = 1.
- **B2 — floor at zero (nearest).** `Q ≥ 0.5` ⇔ `2Q ≥ 1` ⇔ `p* = 0`: integer coordinates already satisfy the bound. Example: Q = 0.5 → p* = 0, `e_q = 0.5 = Q` exactly.

Worked examples — derivation demonstrations only, NOT fixed author defaults (all computed by the exact algorithm above; verified programmatically). The directed-rounding column is retained solely as historical comparison evidence; directed modes are not valid V1 profile choices:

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
- **B4′ — per-coordinate conversion budget (comparison algorithm r5 — EXT-R5-03).** A binary64 consumer is not coarser than the formal representation iff, for **each published coordinate individually**, `u · |x| ≤ Q` — evaluated by the **exact integer comparison** below, never by Decimal arithmetic:
  ```
  x = (nX, sX) on the p-grid (sX ≤ p; publication guarantees this); Q = (nQ, sQ) from Gate Q1
  accept  ⇔  |nX| · 10^(p − sX) · 10^sQ  ≤  nQ · 2^53 · 10^p      (exact BigInteger compare)
  ```
  **`Q · 2^53` is never materialized as a value** — with `Q` at the Decimal maximum it is ≈ 7.14 × 10^44, far outside Decimal; only the two integer products above are formed (bounded in §17.3; no overflow, no rounding). Equality accepts (at the bound `u·|x| = Q` exactly); one quantum beyond rejects (monotonicity). Demonstrations: `Q = 0.1` → `|x| ≤ 900719925474099.2` (accepted at the bound, `900719925474099.3` rejected).
  - **Why per coordinate:** the Extent does not bound content — §5.5 explicitly allows objects outside it — so `u·M ≤ Q` cannot replace B4′ as the publication check; that was the defect in r3 (EXT-R4-01). N2-4 adopts the exact same comparison only as a separate **pre-adoption capability-coverage gate**: successful adoption guarantees every coordinate inside the declared Extent satisfies B4′. The bound that acts on each published coordinate remains its own magnitude, `u·|x| ≤ Q`, enforced at publication; content outside the Extent remains valid when it passes B3/B4′ and may receive the §5.5 advisory warning.
  - **The Extent is not promoted to a valid domain.** There is no Map-level numeric fence on geometry content. Gate M is only a Profile Adoption capability check; the only per-coordinate publication bounds are Decimal representability (B3) and the profile's capability (B4′). A Map-level content range remains rejected (§7 option L).

**Step 4 — verify** on the fixture corpus (§8.6) on both platforms.

### 8.4 Error budget (map space) — each error counted exactly once, per published coordinate

For every published coordinate `x` (which by B4′ satisfies `u·|x| ≤ Q`):

| Stage | Error | Bound | Space |
|---|---|---|---|
| authored → stored (quantization) | `e_q` | `≤ Q ≤ t / 10` | map units |
| Domain → Map (projection) | none | identity under the bound LocalCartesian reference | — |
| stored decimal → scene binary64 | `e_c(x)` | `≤ u·\|x\| ≤ Q` (B4′) | map units |
| **total, authored → scene, for this coordinate** | `e_q + e_c` | `≤ 2·Q ≤ t / 5 = s / 10` | map units |
| scene → raster | `e_r` | `≤ 4 · 2^-24 · P`, `P` = largest logical-pixel coordinate magnitude (`≤ 0.0078 px` for `P ≤ 32768`), provided the backend conversion happens in pixel space | logical pixels |

- The bound holds **for every published coordinate regardless of where it lies relative to the extent** — inside, outside, or far outside — because it is a property of the coordinate, not of the extent.
- The advisory comparison is **not** an error and does not appear here; since r5 it is an exact rational decision (§8.5) that performs no binary64 conversion of its own operands and therefore contributes no `e_c` term.
- `e_r` lives in pixel space and is never converted into the map-space budget.

### 8.5 Advisory classification — exact rational decision (r5 — EXT-R5-01; supersedes the r4 interval algorithm)

**Why r4's interval is withdrawn.** r4 derived `[L, U] = [t/(1+u) − uS,  t/(1−u) + uS]` with `S = |De′| + |Dx′|`, resting on the claim `u·(|D_e| + |D_x|) ≤ u·S`. That claim is unprovable, for exactly the reasons the review names: a correctly rounded Decimal→binary64 conversion may round **toward zero**, so `|D′|` can be smaller than `|D|` (only `|D| ≤ |D′|/(1−u)` holds, making the input-error term `u·|D′|/(1−u)`, not `u·|D′|`); and the binary64 addition producing `S` can itself round **down**. No constant repair fixes this: a correct binary64 interval requires per-operation directed rounding — which .NET's binary64 hardware cannot express portably — or error-free transformations at every step. The alternative the review authorizes — exact integer/rational arithmetic — is not merely a patch: at this advisory site **both operands exist exactly as decimal text**, so binary64 was never necessary.

**Sourcing rule (load-bearing, not stylistic).** The diagnostic MUST parse both operands into exact (signed integer coefficient, scale) pairs — the extent edge from the invariant TEXT column, the envelope edge from the canonical decimal Asset text produced by the adoption package's decimal-exact geometry writer — using arbitrary-precision integers. It MUST NOT consume binary64 values from the scene, the camera path or any `double`-typed read model. §8.6's FLIP-A/FLIP-B fixtures prove the rule is load-bearing: a binary64-sourced classification both **clears real violations** (round-down) and **invents false ones** (round-up).

**The decision (exact integers; no rounding; no overflow).** All values are `BigInteger` (coefficient, scale) pairs. Per axis with extent `[E0, E1]` and envelope `[x0, x1]` (each edge exact), the envelope can only be outside on this axis if it is disjoint from the extent: `x1 < E0` (left side) or `x0 > E1` (right side). Define the two signed gaps `d_left = E0 − x1` and `d_right = x0 − E1`; at most one is positive (both positive would imply `x0 > x1`, an empty envelope). The axis separation is `s* = max(d_left, d_right)`; the envelope is outside on this axis iff `s* > 0`. Semantic threshold: warn iff `s* > q` (strict), with `q = 10^-p` the profile quantum:

```
d  = (nx·10^sE − nE·10^sx)  with scale sx + sE         (exact integer numerator num, scale s)
s* > q  ⇔  num·10^p > 10^s                              (exact BigInteger comparison)
```

`num ≤ 0` ⇒ the axis is overlap ⇒ decided NoWarning. **Size bounds (overflow proof, §17.2.1):** `|num| ≤ 2·(2^96 − 1)·10^28 < 2^97·10^28 ≈ 1.59×10^57` (bit length ≤ 191; r5's "≈188 bits" corrected in r6) and `num·10^p < 2^97·10^56 ≈ 1.59×10^85` (bit length ≤ 284; r5's "≈283 bits" corrected in r6) — far within `BigInteger`'s range; no intermediate can overflow and none is rounded. Negative and zero coordinates need no special case (signed integers throughout).

**Classification categories and quantum semantics (r6 — EXT-R6-05; boundary grid alignment r7 — EXT-R6-F01).** The threshold object is the profile quantum `q = 10^-p` (§8.2, quantity 1): the uniform spacing of the p-grid. The separation `s*` is an exact rational distance between **exact decimal values** — in V1 the envelope edge is a published p-grid coordinate, while the Extent boundary is an arbitrary legal decimal and need not lie on the p-grid (§5.1); the classification never measures binary64 distances and never rounds `s*` onto the grid. The complete category set, decided by the exact predicate above, is:

| `s*` (exact) | Category | Outcome |
|---|---|---|
| `s* = 0` | exactly at the boundary (boundary contact; envelope edge equals extent edge) | `NoWarning` |
| `0 < s* ≤ q` | within one quantum, including the **exactly-one-quantum** case `s* = q` | `NoWarning` (strict `>`) |
| `q < s* < 2q` | just over one quantum | `Warning` |
| `s* ≥ 2q` | two or more quanta beyond | `Warning` |

"One quantum beyond" therefore always means the exact predicate `s* > q` — never a loosely described real-valued gap — and `s* = q` exactly is `NoWarning`, `s* > q` is `Warning`, in every category row above. The predicate is a function of the exact distance `s*` only: it is correct whether or not the Extent boundary lies on the p-grid, and no rule of this contract requires boundary grid alignment (§5.1; open question in §16.5).

**Grid alignment of the boundary — the two geometric meanings (r7 — EXT-R6-F01).** r6 described the coordinate one quantum beyond a boundary edge as "the next representable p-grid coordinate"; that identification holds **only when the boundary is itself on-grid** and must not be stated generally. The two cases are:

- **On-grid boundary** (`E·10^p` is an integer): the adjacent p-grid coordinate in the positive direction is exactly `E + q` (at exact distance `q`), and `E + 2q` the next. DIAG-8's edge is of this kind (`E = (2^96−3)·10^-6`, an integer coefficient at `p = 6`), so its "adjacent grid coordinate" wording remains correct.
- **Off-grid boundary** (the general case for Extent boundaries): `E ± q` is **not** a p-grid coordinate at all and must not be described as "the next p-grid coordinate"; it is the exact decimal at exact rational distance `q` from `E`, carrying `E`'s off-grid offset. The p-grid coordinates bracketing `E` lie at strictly smaller, nonzero distances (example: `p = 6`, `E = 1.0000005`: the bracketing grid points are at `q/2`, and the first grid point beyond the adjacent one is at `1.5q` — fixtures EXT-R7-01…04, §8.6).

Fixtures are therefore pinned to the **exact-distance meaning**, never a grid-membership meaning: "one full quantum beyond the boundary" = the exact decimal at exact distance `q` from the boundary edge (`s* = q` ⇒ `NoWarning`, strict `>`); "two quanta beyond" = exact distance `2q` (`s* = 2q` ⇒ `Warning`). DIAG-2/DIAG-4/DIAG-8 and the EXT-R7 fixtures all use this distance meaning; for on-grid boundaries it coincides with the adjacent-p-grid-coordinate meaning, for off-grid boundaries it does not — and the classification is unaffected either way. **Negative zero:** the integer parse gives zero a single representation — the decimal text `−0`, `−0.0` and `0` all parse to the integer pair `(0, scale)` — so `−0` and `+0` classify identically and no sign-of-zero case exists; the canonical decimal text published by the adoption package's writer never carries a negative zero (writer rule, §8.7).

**Per-axis and object outcome.** Per axis: `Warning_axis` iff `s* > q`; otherwise the axis is decided `NoWarning_axis`. Object: any `Warning_axis` ⇒ **`Warning`**; else **`NoWarning`**.

**The three outcomes preserved (review §3.3).**

| Outcome | Definition |
|---|---|
| `Warning` | proven: entirely beyond one quantum |
| `NoWarning` | proven: not entirely beyond one quantum (overlap or within `q`) |
| `Indeterminate` | the numeric evidence cannot decide — **never guessed into either decided outcome** |

Under exact arithmetic on gate-published data every comparison decides, so `Indeterminate` has **no reachable trigger in V1**; it remains a defined defensive outcome (e.g., a future non-exact representation). The required behavior on a sourcing-rule violation is to fail the diagnostic — never to fall back to binary64 values and never to guess.

**Answers to the review's seven points (§3.2).**

1. **`u` defined:** `u = 2^-53`, the unit roundoff of IEEE-754 binary64 round-to-nearest-ties-even. Since r5 it no longer participates in the classification; it remains the conversion-error unit of §8.2 quantity 3 and of the B4′/scene budget (§8.4).
2.–4., 6. **Conversion rounding model / per-operation directions / strict upward bounds / interval construction:** not applicable — the classification performs **no floating-point operation**; every intermediate is an exact integer, so there is no interval to construct and no rounding direction to fix.
5. **Combining two coordinates' errors:** no error exists to combine; per-axis exact decisions compose by the object rule above.
7. **Deterministic boundary classification:** strict `>` decides every value — `s* = 0` exactly ⇒ NoWarning, `s* = q` exactly ⇒ NoWarning (the policy is "beyond one quantum"), `s*` infinitesimally larger ⇒ Warning. This resolves r4's DIAG-2, whose `Indeterminate` existed only because binary64 could not decide (change recorded in §17.4).

**Preserved decisions.** Advisory and non-blocking; objects are never deleted or clipped; the extent is not a geometry valid domain; no Map-level numeric fence — all unchanged. (Historical note: r4's predecessor σ analysis remains in the r4 revision record; σ no longer exists in any form.) No profile adopted ⇒ no formal geometry exists (the gate is closed) ⇒ the diagnostic is not evaluated at all.

### 8.6 Fixture set (aligned with ME-01-04 working scopes and ME-05-04 §11 gate 1)

The following `F-WORLD` / `F-REGION` / `F-LOCALITY` / `F-SITE` labels identify representative evidence scenarios only. They are **not** V1 Profile tiers, do not classify an Extent, and do not supply or recommend `s`; every fixture's `s` is an explicit test input. V1 remains L0 with no scale-tier model (§5.7 and §22).

| Fixture | Coverage scenario | Smallest meaningful feature in the scenario | Why it exists |
|---|---|---|---|
| F-WORLD | continental / world map | coastline detail / smallest named island | largest `M`: exercises B3 and B4′ at magnitudes near the capability bound |
| F-REGION | one region | minor tributary / smallest administrative polygon | mid magnitude |
| F-LOCALITY | settlement scale | block / building group | dense vertex spacing |
| F-SITE | site / building surroundings | doorway / furniture-scale feature | smallest `s`: drives the tightest `p` |

Each fixture pins and records: exact `decimal` extent values (`M`), `s`, `t`, the derived `Q`, `p*` (by the exact algorithm), rounding mode, vertex-spacing distribution (minimum/median) and canonical serialized payload size.

Model fixtures (independent of the four fixtures above; all comparisons exact-decimal unless stated):

| ID | Verifies |
|---|---|
| NUM-1 | Exact `p*` algorithm **with gates (r5)**: boundary cases (`0.05`, `0.5`) and ±ε brackets (`0.0499`/`0.499`, `0.0501`/`0.501`); `p* = 0` floor; **Gate Q1 rejects** `t = 10^-28` (Q scale 29, the reviewer's counterexample) and `t = 79228162514264337593543950335×10^-28` (Q scale 29); `t = 10^-27` → `p* = 28` (max implementable, both modes); `t = 10^-26` → 27; `t` = max Decimal → 0; **Gate Q2 defensively rejects** the hypothetical direct input `Q = 10^-29` (`p* = 29`: `2·10^-29·10^28 = 0.2 < 1`, `2·10^-29·10^29 = 2 ≥ 1`) — unreachable through Gate Q1, proven in §17.2.2 |
| NUM-2 | Rounding-mode difference: directed `p*` equals nearest `p*` except at/below B1-boundaries; r5 additions: `t = 0.5` → nearest `p* = 1` / directed `p* = 2`; `ToZero`, `ToPositiveInfinity` and `ToNegativeInfinity` share one `p*` (their absolute-error bound is `q`, direction-independent) |
| NUM-3 | Exact Decimal representability (r4): max positive/negative at `p ∈ {0, 6, 28}` equal to `±M_max(p)`; zero; smallest positive quantum `10^-p`; `k = 2^96 − 1` accepted, `k = 2^96` rejected; just-above-`M_max(p)` rejected; `p = 29` rejected by token validation; **r5**: minimum nonzero Decimal `1×10^-28` and maximum Decimal accepted as `t` but `t = 1×10^-28` rejected at Gate Q1 |
| NUM-4 | Per-coordinate capability bound B4′ as **exact integer comparison (r5)**, split by legal input domain **(r6 — EXT-R6-03)**. **A — legal profile inputs:** `t` = max Decimal → `Q = t/10 = (2^96−1, 1)` = `7922816251426433759354395033.5` (exact rational; Gate Q1 passes: coefficient `2^96−1`, scale 1; `p* = 0` nearest and directed); every representable coordinate sits far inside the bound — `±M_max(0)`, `±M_max(6)` accepted; zero accepted; sign symmetric; scale variants equal (`1.5` as `(15,1)` vs `(15·10^18, 19)`); independent of the extent (a coordinate within the bound but outside a declared extent is accepted); legal boundary fixture `Q = 0.1` → `\|x\| = Q·2^53 = 900719925474099.2` accepted (representable), one quantum above `900719925474099.3` rejected. **B — comparator stress, `SYNTHETIC MATHEMATICAL TEST — NOT A VALID PUBLISHED COORDINATE`:** the comparison's own exact boundary at magnitudes no Decimal can hold is exercised only synthetically: for `Q = t_max/10` the bound numerator is `713623846352979940529142984715740368936632320` at scale 1 (`\|x\| ≤ 7.1362384635297994052914298471574036893663232×10^43` — `floor(bound)` accepted / `floor(bound)+1` rejected by the pure integer algorithm; neither coordinate is a legal Decimal); the r5 case "`Q` = max Decimal" moves here unchanged in substance — `Q` = max Decimal is **not** a legal profile input (`t = 10·Q` would need coefficient `792281625142643375935439503350 > 2^96−1`), `Q·2^53 = 713623846352979940529142984715740368936632320 ≈ 7.14×10^44` is never materialized as a value, and `floor`/`floor+1` are decided exactly. Synthetic tests verify only BigInteger comparator correctness (cross products beyond `2^96`, no fixed-width overflow, equality accepts, beyond rejects, no Decimal intermediate multiplication) and are never presented as publishable coordinates or profile inputs |
| NUM-5 | Conversion bound on both platforms: `abs(fl(x) − x) ≤ ½ ulp(x)` for boundary decimals of each fixture (float comparison, tolerance assertion) — scene path only since r5 |
| NUM-6 | Quantum is magnitude-invariant: the same `p` yields `q` at `M = 10^0 … 10^9` |

Diagnostic fixtures (per §8.5 exact classification; `q = 10^-6` unless stated; every expected result is re-computable by the integer algorithm):

| ID | Case | Setup | Expected |
|---|---|---|---|
| DIAG-1 | exact boundary | envelope edge equals extent edge (`s* = 0`) | NoWarning |
| DIAG-2 | exactly one quantum | envelope exactly `q` beyond (`s* = q`) | NoWarning (strict `>`; r4 returned `Indeterminate` — change recorded in §17.4) |
| DIAG-3 | within half a quantum | `s* = q/2` | NoWarning |
| DIAG-4 | beyond a quantum | `s* = 1.5q` and `s* = 2q` | Warning (both) |
| DIAG-5 | near zero | extent edge `0`; envelope `3q` / `q` | Warning / NoWarning |
| DIAG-6 | opposite signs | extent `[−10, −5]`, envelope `[5, 10]`: `d_right = 5 − (−5) = 10` | Warning |
| DIAG-7 | negative coordinates, beyond the left edge | extent `[−10, −5]`, envelope `[−12, −11]`: `d_left = −10 − (−11) = 1` | Warning |
| DIAG-8 | huge magnitudes, both directions **(r6 — EXT-R6-02 redesign; r5's edge violated B3, see §18)** | extent edge `E = (2^96−3)·10^-6` = `79228162514264337593543.950333` (coefficient `2^96−3`; **on-grid** at `p = 6`, so `E + q` / `E + 2q` are genuinely the adjacent p-grid coordinates — §8.5); envelope points: equal (`E`, coefficient `2^96−3`), `E + q` = `79228162514264337593543.950334` (coefficient `2^96−2`), `E + 2q` = `79228162514264337593543.950335` (coefficient `2^96−1` — `System.Decimal`'s **largest representable magnitude at scale 6**, `M_max(6)`); negative mirror: extent edge `−E`, envelope `−E − q` / `−E − 2q`; every operand B3-representable | equal → NoWarning; `+q` / `−q` → NoWarning; `+2q` / `−2q` → Warning — exactness is magnitude-invariant and holds at the representable maximum; positive and negative directions classify identically (sign symmetry) |
| DIAG-9 | scale-variant equality | the same separation expressed as `(1, 0)`, `(10, 1)`, `(1000000, 6)` | identical classification |
| DIAG-10 | grid padding | envelope stored with fewer digits than `p` (e.g. `2` against `p = 6`) | aligned exactly; unchanged classification |
| DIAG-11 (FLIP-A) | binary64 rounds **down** | envelope `1.00000000000000002`, extent edge `1`, `q = 10^-17` | exact: **Warning** (`s* = 2×10^-17 > q`); a double-sourced variant would clear it (`fl(1.00000000000000002) = 1.0`) — the sourcing rule is proven load-bearing |
| DIAG-12 (FLIP-B) | binary64 rounds **up** **(r6 redesign — r5's `q = 1.25×10^-16` is not expressible as `10^-p` with integral `p` and was not a legal profile quantum; §18)** | envelope `10.00000000000000095` (B3-representable: coefficient `1000000000000000095`, scale 17), extent edge `10`, `q = 10^-15` (`p = 15`) | exact: **NoWarning** (`s* = 9.5×10^-16 ≤ q`); a double-sourced variant would warn (`fl → 10.000000000000002`, gap `1.777×10^-15 > q`) — the sourcing rule is proven load-bearing |

**R7 boundary fixtures (r7 — EXT-R6-F01).** Non-grid vs on-grid Extent boundary at the `q` threshold; `p = 6`, `q = 10^-6` throughout; every operand is an actually-representable `System.Decimal` value (B3: coefficient ≤ `2^96 − 1`, scale ≤ 28); every classification is the exact integer algorithm of §8.5 — no floating point anywhere. Fixtures are pinned to the exact-distance meaning of §8.5, not to grid membership:

| ID | Case | Setup (exact operands and arithmetic) | Expected |
|---|---|---|---|
| EXT-R7-01 | non-grid Extent boundary | `E = 1.0000005` (coefficient `10000005`, scale `7`; off the p-grid because `E·10^6 = 1000000.5` is not an integer); the smallest p-grid coordinate strictly greater than `E` is `1.000001` (coefficient `1000001`), at exact distance `1.000001 − 1.0000005 = 0.0000005 = q/2` — **not** `q`; classification of extent edge `E` vs envelope edge `1.000001` gives `s* = q/2` | the "next p-grid coordinate lies one quantum away" identification fails here and must not be stated (§8.5); the pairing classifies **NoWarning** (`0 < s* ≤ q`) |
| EXT-R7-02 | `q` threshold at the non-grid boundary | same `E = 1.0000005`; **sub-case A**: envelope edge `E + q = 1.0000015` (coefficient `10000015`, scale `7` — a legal `System.Decimal` but **not** a p-grid point; the exact predicate consumes exact decimal text and does not require grid membership of either operand): `s* = q` exactly; **sub-case B** (production-reachable — on-grid envelope edge): envelope edge `1.000002` (coefficient `1000002`): `s* = 1.5q` | sub-case A **NoWarning** (`s* = q`, strict `>`); sub-case B **Warning** (`s* > q`) — the threshold is the distance `q`, independent of the boundary's grid alignment |
| EXT-R7-03 | on-grid boundary (control) | `E = 1.000000` (coefficient `1000000` — on-grid); the adjacent p-grid coordinate in the positive direction is `1.000001 = E + q` at exact distance `q`; envelope edge `1.000001` | `s* = q` exactly ⇒ **NoWarning** — here, and only here, `E + q` is genuinely the adjacent p-grid coordinate and the distance equals one full quantum |
| EXT-R7-04 | negative-direction symmetry | `E₀ = −1.0000005` (off-grid, left side of the extent); the largest p-grid coordinate strictly below `E₀` is `−1.000001`, at exact distance `q/2` (mirror of EXT-R7-01); left-side classification (`d_left = E₀ − x1`): envelope edge `−1.0000015` (coefficient `−10000015`, scale `7` — legal Decimal, off-grid) gives `s* = q`; envelope edge `−1.000002` (on-grid) gives `s* = 1.5q` | `s* = q` ⇒ **NoWarning**; `s* = 1.5q` ⇒ **Warning**; the signed-integer algorithm returns exactly the mirrored results of EXT-R7-02 with no sign-dependent code path — the exact distance arithmetic is symmetric in the coordinate sign and introduces no floating point |

Reachability note: in gate-published operation the envelope side is on-grid, so with the off-grid `E` of EXT-R7-01/02 the separations realized by published envelope edges are `{q/2, 1.5q, 2.5q, …}` (covered by EXT-R7-01 and EXT-R7-02 sub-case B); `s* = q` against an on-grid envelope edge occurs when the boundary itself is on-grid (EXT-R7-03). Sub-case A exercises the threshold predicate itself on legal-Decimal operands — the algorithm is total over exact decimal text and never requires grid membership of either operand.

### 8.7 Platform evidence and adoption gate

- Run all fixtures on Windows and macOS, Debug and Release: canonical decimal text byte equality (CRS-011), fingerprint stability, decimal → binary64 bound (NUM-5), diagnostic classification (DIAG-1…12, EXT-R7-01…04).
- The profile-adoption package enforces the adopted V1 rules: positive author-supplied `s`; exact `t=s/2` with normalized scale ≤27; exact `Q=t/10=s/20` and Gate Q1; `MidpointRounding.ToEven`; exact `p*` and `decimal-fixed/<p*>` with Gate Q2; the exact Extent capability-coverage adoption gate `t≥10·u·M`; B3 representability and B4′ per-coordinate capability checks at publication (typed rejection; never a silent clamp).
- The production geometry writer (not yet implemented — no formal geometry can be published before a profile exists) must emit coordinates as exact decimal text with at most `p` fractional digits and a unique canonical text per value. Whether that writer changes any bytes relative to the current binary64 round-trip writer — and therefore whether `format_version` must move from 1 to 2 (P2-09-25 §7) — is decided by fixture evidence in the adoption package.
- N2/N3 product-owner sign-off is **complete**: the SIGNOFF-01 research corpus contains 46 product fixtures, independently re-derived by C# and Python with zero disagreements, 23 real negative mutations all detected, and Windows/macOS × Debug/Release evidence accepted (run `46560692847` at the final reviewed sign-off head; the source research ledger records the detailed evidence). This evidence validates the policy; it does not implement Profile Adoption. Test-local profile fixtures remain test-database-only (FOUNDATION-01C §4; plan.md §12).

## 9. Product decisions N1–N6 — status and sign-off scope

**N1, N2, N3, N4 and N6 are closed; N5 is deferred (V1 not applicable).** N2/N3 are closed by the SIGNOFF-01 product decision and accepted evidence (PR #59 merged into `design/extent-n2-n3-product-decisions`); §22 records the formal-contract synchronization. Closure is a design decision, not implementation authorization: Profile Adoption and WP-40-B1 remain separate, unapproved work packages.

| ID | Decision | Status (r8) | Final disposition / constraint/basis |
|---|---|---|---|
| N1 | Maximum and minimum map size (extent magnitude limits), if any | **CLOSED — V1: no limit** | §20.2; §5.4 rule 4. Any legal `System.Decimal` rectangle is admissible. B3/B4′ still bound representation and publication per coordinate; the extent is neither a geometry legal domain nor an object-existence boundary. Future size hints are a separate UX policy. |
| N2 | Precision profile numeric policy (`s`, `t`, `Q`) | **CLOSED — L0 author input** | Author supplies positive `s`; exact `t=s/2`, `Q=t/10=s/20`; no scale tiers or Extent-derived values. Gate M verifies the whole declared Extent is covered by the profile capability (§5.7, §8.3, §22). |
| N3 | Rounding mode and numeric representation | **CLOSED — nearest / ToEven** | `MidpointRounding.ToEven`; `e_q=q/2`; exact `p*=min{p≥0:2Q·10^p≥1}`; representation token exactly `decimal-fixed/<p*>`, with `p*≤28` (§8.2, §8.3, §22). |
| N4 | Precision Profile ownership and derivation scope | **CLOSED — V1: Option B** | §20.3; §5.7 rule 4; §21 (r9). Profile remains inside a Map-specific immutable Spatial Reference Definition version; its numeric values derive from author-supplied s under the signed V1 rules. The declared Extent is an Adoption prerequisite, capability-gate input and provenance snapshot, not a source of s/t/Q/p*. No project-default Profile (A rejected); no split of Profile out of the Spatial Reference definition (C rejected). Adoption rebinds only the target Map; post-content conversion remains a separate dependency. |
| N5 | Geographic-reference angular ground-error policy | **DEFERRED — not applicable to V1** | §20.4. V1 supports only LocalCartesian with `world-unit`. No angular error, ground-distance conversion or CRS error model is introduced; the `world-unit` rules are not generalized to Geographic. Explicit design gate recorded before Geographic may be adopted. |
| N6 | Whether the extent diagnostic (§5.5) blocks publication | **CLOSED — V1: Advisory-only** | §20.5; §5.5, §7 option D, §10 D6. Out-of-extent objects remain valid and renderable; the diagnostic is an application-layer warning, not a Domain rejection and not formal history. B3/B4′ rejections remain fail-closed. |

Cross-reference check (r10): N1 → §5.4 rule 4, §7 option L, §9, §11 invariant 9, §20.2; N2 → §5.7 rule 3/6, §8.3, §8.7, §9, §22; N3 → §5.7 rule 6, §8.2/§8.3/§8.7, §9, §22; N4 → §5.7 rule 4, §9, §15, §20.3, §21; N5 → §9, §20.4 (V1 is LocalCartesian); N6 → §5.5, §7 option D, §9, §10 D6, §20.5.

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
- **Recommendation:** **C** (§5.7, §8): mechanism stays where FOUNDATION-01A put it (immutable, versioned CoordinatePrecisionProfileRecord on the Spatial Reference definition, all-or-none, fingerprint-covered); NumericRepresentation is exactly decimal-fixed/<p*> with p* ≤ 28; author-supplied s is transformed by fixed t=s/2, Q=t/10=s/20, nearest/ToEven and exact p*; Gate M checks the declared Extent's numeric coverage; B3/B4′ remain per-coordinate publication bounds. **N4 closure (§20.3) refines ownership:** each new definition version is Map-specific and rebinds only the target Map; it is never a shared project-default Profile and never an in-place mutation. **r9 (§21):** adoption uses the atomic empty-Map adoption operation (AdoptDefinition / AdoptMapSpatialReference, ownership contract V1 §7 revised), with coordinate-frame equivalence enforced.
- **Rationale:** separation of frame from policy is the implemented FOUNDATION-01A design; ME-05-04 §5.1's earlier derivation phrase is specialized by the signed V1 L0 decision in §5.7: author supplies s, while Extent is the Adoption precondition, capability input and provenance. The existing publication gate still fails closed until the separate Profile Adoption implementation exists. All formal comparisons are exact integer/rational operations; fingerprint decimal values must also remain exact strings rather than pass through JCS binary64 numbers.
- **Impact:** no database schema change is required; existing Profile columns and ProvenanceJson can carry the signed policy. The fingerprint payload's three Profile Decimal fields must change from JSON numbers to canonical decimal strings (no production Profile rows exist, so no dual compatibility is required). The future Profile Adoption implementation must enforce the signed derivation, Gate M, Q1/Q2, B3/B4′ and provenance validation.
- **Acceptance:** NUM-1…NUM-6, DIAG-1…12, EXT-R7-01…04, the 46 product-signoff fixtures and their independent C#/Python cross-check, 23 mutation probes, and four-platform evidence in the SIGNOFF-01 report. Until the separate Profile Adoption implementation exists, the production publication gate continues to fail closed.

### D3 — How do coordinate quantization and tolerance coordinate?

- **Problem & impact:** mixing quantization, authoring tolerance, hit-test, snap and render tolerances corrupts each other's semantics (ME-05-04 §5.3 forbids reuse); the advisory diagnostic must not guess when its arithmetic cannot decide.
- **Options:** (A) one global epsilon / one fixed slack constant; (B) per-purpose taxonomy in which each quantity has one definition, is counted once, and an undecidable comparison says so.
- **Recommendation:** **B** (§8.2–§8.5): four separately defined quantities — decimal quantum `q`, maximum rounding error `e_q`, per-coordinate decimal → binary64 conversion error `e_c`, render approximation error `e_r`; the map-space budget counts `e_q` and `e_c` once each per coordinate; `e_r` stays in pixel space; the advisory diagnostic is an **exact rational classification** against the semantic threshold `q` (§8.5, r5) — it performs no binary64 conversion and `Indeterminate` remains a defined defensive outcome that is never guessed; the tolerance categories of ME-05-04 §5.3 stay separate (hit/snap remain logical-pixel quantities).
- **Rationale:** a quantum is storage resolution, a rounding error is authoring-to-storage, a conversion error belongs to a specific operand, and a render error belongs to another space; r3's single slack constant could not be proven for all inputs (§8.5), and a classification that cannot decide must say so rather than guess — ME-05-04 §8 provides exactly that outcome.
- **Impact:** no schema effect; gives PRA-03 its tolerance boundary; one advisory comparison site in the application layer (exact integer classification over decimal text); WP-40-B1 inherits the pixel-space backend-conversion rule.
- **Acceptance:** §8.4 budget, §8.5 derivation, NUM-1…6, DIAG-1…12, EXT-R7-01…04, CRS-010, CRS-011.

### D6 — Are out-of-extent objects warned or blocked by default?

- **Problem & impact:** once an extent is declared, the system must decide whether outside content is rejected, silently allowed, or allowed with a warning; this decides whether the extent becomes a precondition for content.
- **Options:** (A) hard reject / invalidate outside content; (B) no diagnostic at all; (C) structured advisory warning, non-blocking, not persisted as formal history.
- **Recommendation:** **C** (§5.5): existence is independent of extent; outside objects within the numeric capability bound remain valid formal content and render; shrinking or clearing the extent never deletes or clips; an object entirely beyond one quantum produces a structured non-blocking warning via the exact classification; within one quantum, partial overlap and undeclared extent produce none; `Indeterminate` remains a defined defensive outcome that is never guessed; coordinates beyond the capability bound are a publication-boundary rejection, not an extent effect.
- **Rationale:** ME-01-04 requires boundary assumptions to be *marked*, not silently enforced; hard rejection would convert an advisory world-model fact into an edit blocker (§7 option D). **N6 is CLOSED for V1 as Advisory-only (§20.5):** the diagnostic stays an application-layer warning, never a Domain rejection or formal history; B3/B4′ rejections are separate and remain fail-closed. Hard rejection remains a future policy option requiring a new product decision, not an N6 reopening.
- **Impact:** no Domain rejection path; diagnostics computed at the application boundary; Renderer unchanged.
- **Acceptance:** EXT-008, EXT-009, DIAG-1…12, EXT-R7-01…04; SCN-014 on the scene side.

## 11. Invariants

1. Map Extent exists only as a per-revision Initial State fact; no authoritative extent lives outside the revision chain.
2. Revision zero is undeclared; nothing invents one at creation.
3. Every revision carries its complete extent state; a member edit writes the parent's extent unchanged.
4. Every extent change is an immutable `snapshot_replace` revision behind CAS; Undo/Redo/branch semantics are exactly the member semantics.
5. A declared extent is covered by the revision content fingerprint (composition v3); the persisted composition version matches the extent shape; the version set is exactly `{1, 2, 3}` in both CHECK and dispatch.
6. Extent interpretation is bound to the Map's active Spatial Reference (unit/axis); no implicit conversion.
7. Geometry/Render Bounds are never written back as Map Extent; camera state is never persisted as extent.
8. The extent is never a coordinate capability bound or a geometry valid domain; coordinate capability is per coordinate, from the profile (B4′) and `System.Decimal` (B3).
9. N1/N2/N3/N4/N6 are closed scope/policy decisions and N5 is deferred (V1 N/A). N2/N3 define a deterministic author-input policy but do not authorize production Profile Adoption; the B3/B4′ fail-closed publication gate remains unchanged until that separate implementation is delivered.
10. Declaring, changing or clearing an extent never mutates, deletes or clips existing formal content.
11. No floating-point arithmetic participates in any formal numeric adoption decision (p*, Gates Q1/Q2, B3, B4′) or in the advisory classification (exact integers over decimal text, r5); `Indeterminate` is a defined outcome that is never guessed.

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
| Coordinate beyond the B4′ capability bound at publication | typed rejection at the publication boundary (profile-adoption package, exact integer check); existing content untouched |
| Advisory input that is not exact decimal text (sourcing-rule violation) | the diagnostic fails; no binary64 fallback, no guess |
| Invalid or missing author input / Extent, `t=s/2` is not exactly representable, Gate Q1/Q2 fails, or Gate M fails during Profile Adoption | adoption rejects with the fixture-pinned typed reason (`s_missing`, `s_invalid`, `s_not_positive`, `rounding_mode_invalid`, `t_half_not_decimal_representable`, `gate_q1_q_not_representable`, `gate_q2_p_star_exceeds_decimal_scale`, `extent_missing`, `extent_invalid`, `extent_edge_missing`, `extent_degenerate`, `extent_inverted`, or `extent_capability_exceeded`); no definition is inserted or bound; no rounding, truncation or saturation |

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
| **DIAG-1…12** | Exact classification fixtures incl. FLIP-A/B (§8.5, §8.6; r5 redefinition supersedes the r4 DIAG-1…9; DIAG-8 and DIAG-12 redefined in r6 — §18) | as tabulated |
| **EXT-R7-01…04** | Non-grid / on-grid Extent boundary classification fixtures (§8.6; r7 — EXT-R6-F01) | as tabulated |
| **NUM-1…6** | Numeric-model fixtures (§8.6) | as tabulated |
| **SIGNOFF-001…046** | Author-input derivation, exact representability, Gate M boundaries, ToEven / `p*`, token and negative-mutation corpus (research fixture IDs are `SIGN-*`) | all expected values match the independent derivation; 46/46 C# and Python cross-checks agree; 23/23 real mutations are detected |
| **SIGNOFF-PLATFORM-01** | Windows/macOS × Debug/Release research fixture matrix | all four platform/configuration jobs pass; evidence is recorded in the SIGNOFF-01 report and research ledger |

EXT-015/016 of r2 are superseded: their content is covered by DIAG-1…12 and EXT-R7-01…04 and by the single comparison site defined in §5.5.

## 14. Non-goals

- No wrap/periodic extents; no multi-polygon or non-rectangular extents.
- No Working Scope, Export Area, or extent-frame overlay persistence.
- No global fixed `s` value or World/Region/Locality/Site tier table; the author supplies `s` per Map. No Geographic precision policy (N5 deferred). The Profile record's existing fields remain unchanged.
- No Map-level numeric coordinate range (§7 option L); no extent-based insertion blocking (§7 option D).
- No changes to `valid_domain` semantics or the built-in reference; no Spatial Reference conversion workflow.
- No new operation kinds; no combined "extent + members" edit.
- No retirement of the pre-existing v1 read arm (out of scope; inventory recorded in §16.3).
- No PRA-03 projection/culling work and no camera clamping.

## 15. Downstream implementation dependencies

The implementation order is strictly sequential. The design contracts and research fixtures do not themselves create an authoritative Extent, adopt a production Profile or open the geometry-publication gate.

1. **Map Extent implementation package — required first.** Implement the authoritative Extent state described by this contract: persistence/schema (§6.2), Domain declare/change/clear operations and revision semantics (§6.1), and active-state read projection (§6.3), including exact decimal TEXT round-trip and Undo/Redo behavior. This is a separate follow-up work package. The current code baseline has no Map Extent revision fact or read model, so Profile Adoption cannot be implemented or exercised against production state until this package is complete.
2. **Profile Adoption implementation package — depends on step 1.** Implement the signed-off V1 validator rules (§5.7, §8.3): exact `t=s/2`, `Q=s/20`, Gate Q1/Q2, ToEven and `decimal-fixed/<p*>`, exact Gate M (`t≥10·u·M`), B3/B4′ checks, immutable Map-specific provenance, canonical decimal-string DefinitionFingerprint, the exact advisory diagnostic and sourcing rule (§5.5, §8.5), and the decimal-exact production geometry writer. Research fixtures/evidence are accepted inputs, not production implementation.
3. **WP-40-B1 — depends on steps 1 and 2.** It may project real Domain content into SceneItems and Skia geometry only after Map Extent state/read projection exists, a valid V1 Profile has been adopted through a Map-specific immutable Spatial Reference definition version (N4, §20.3), and decimal-exact geometry writing/publication checks are implemented. N2/N3 product decisions and research evidence are complete; they do not themselves open the publication gate. Test fixtures may install test-local profiles (unchanged rule).
4. **PRA-03** may later use the extent for culling policy and inherits the tolerance taxonomy (§8.2); no dependency is created here.
5. **Phase 11 (Export)** will define Export Area; it must reference this contract's Map Extent, not redefine it.
6. **Post-content Spatial Reference conversion** remains a separate, later capability. Once coordinate-bearing content exists, changing the definition requires a conversion workflow that transforms/re-publishes affected immutable Assets; the empty-Map adoption path does not authorize a post-content rebind.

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

*Statuses below are refreshed at r10; §20 records N1/N4/N5/N6 and §22 records N2/N3. The earlier "open" mentions in r4–r9 review history are historical snapshots, not current status.*

| Closed / ready (design-level; N2/N3 policy adopted; production adoption remains separate) | Still requires product decision / implementation evidence |
|---|---|
| D1 extent model: complete per-revision state, rules E1–E5, `DeclareMapExtent`/`ClearMapExtent`, `snapshot_replace` only; N2/N3 L0 author-input and ToEven policy accepted (§22) | Profile Adoption implementation and decimal-exact geometry writer; post-content Spatial Reference conversion workflow remains deferred |
| Storage: four invariant-decimal TEXT columns; exact version set `{1, 2, 3}`; fingerprint v3 shape rule; migration 10 → 11 | Whether the UI exposes Clear Extent (Domain operation exists regardless) · `format_version` 1 → 2 for the decimal-exact writer (fixture evidence) |
| Numeric model: four-quantity taxonomy; exact `p*` algorithm; B3 exact Decimal rules; B4′ per-coordinate bound; N2/N3 author-input policy and Gate M (numeric rules are signed off; production adoption remains separate) | Post-content conversion workflow for N4 adoption (profile-adoption package dependency, §20.3) |
| Advisory exact rational classification (fully specified with proofs and fixtures; runs only after profile adoption) | — |
| **N1 (§20.2): no V1 Map size limit** · **N2/N3 (§22): L0 author-input policy + nearest/ToEven** · **N4 (§20.3): Option B, Map-specific immutable definition version** · **N5 (§20.4): deferred, not applicable to V1** · **N6 (§20.5): Advisory-only** | — |
| **r9 (§21): P1-1 closed** — empty-Map adoption/readoption implemented and tested (atomic operation, frame equivalence, content predicate); ownership contract V1 §7 revised | — |
| Scene-side definitions consumed by reference (companion §5.4–§5.6) | — |

### 16.5 Unresolved issues

| Issue | Why unresolved | Owner / next gate |
|---|---|---|
| N2/N3 numeric values and policy | Closed by SIGNOFF-01 product decision and accepted four-platform evidence; normative contract sync recorded in §22 | CLOSED — no longer an unresolved issue |
| B4′ enforcement placement (envelope evidence vs gate transaction) | Exact split remains implementation design; both checks must be inside the adoption/publication package's authoritative validation path | Profile-adoption package |
| Relation between `t` and `s` | Closed: V1 `t=s/2`; exact representability and normalized scale ≤27 are normative (§5.7, §8.3, §22) | CLOSED |
| Whether extent edges should be grid-aligned | No consumer needs it; revisit only if diagnostics show noise | After first authoring slices |
| `format_version` 1 → 2 for the decimal-exact geometry writer | Still depends on byte-level writer evidence; SIGNOFF-01 numeric fixtures do not decide the production Asset byte format | Profile-adoption package |
| v1 read-arm retirement | Out of scope; needs its own decision | FOUNDATION-01B/01C owners, with §16.3 as input |
| macOS-side data inventory | Not reachable from this session; the version-shape rule does not depend on it | Next macOS validation pass |
| r9 — `BindInitial` initial-configuration path has no frame check (R1 P2-2 residual) | The atomic adoption operation enforces frame equivalence, but `BindInitial` (unbound Map, or built-in-default replacement by an already-registered definition) keeps its FOUNDATION-01A behavior of accepting any registered definition; the ownership contract's initial-configuration path is out of the P1-1 closure scope | Profile-adoption package / ownership-contract owner |
| r9 — geometry-less Object registration blocks readoption (deliberate, contract rule 1 "no Map Objects") | Kept the implemented predicate (any `core_map_object_ref` row blocks); a finer "only coordinate-bearing objects block" granularity would be a contract change, not a bug fix | Profile-adoption package, with product evidence |
| r9 — Initial State member `initial_placement` payload as potential coordinate-bearing content | No V1 builtin Object Type declares `initial_placement`, so no reachable state carries placement-only members; the content predicate reads geometry evidence rows (revision asset rows), not arbitrary member payloads | Registry owner if `initial_placement` is ever enabled |
| r9 — "member references a coordinate-bearing Asset" is evidenced by revision asset rows (`geometry_role` ∈ location/centerline/extent), not parsed per-member | All three roles carry Map-Space coordinates; a role-based exclusion would be a new semantic rule with no current consumer | Adoption package if a role ever becomes coordinate-free |

## 17. r5 revision history and review response

### 17.1 Response to the third independent review of r4 (EXT-R5-01…03)

| Review item | Finding | Disposition |
|---|---|---|
| **EXT-R5-01** | The r4 interval algorithm's step `u·(\|D_e\| + \|D_x\|) ≤ u·S` is unprovable: Decimal→binary64 rounding can be toward zero (so `\|D′\| < \|D\|`), and the binary64 addition producing `S` can round down; a fixed constant cannot repair it. | §8.5 replaced with the **exact rational classification**: both operands parsed from exact decimal text into BigInteger coefficient/scale pairs (sourcing rule); per-axis separation and threshold comparison are exact integer operations with overflow bounds proven (§17.2.1); three outcomes preserved; `Indeterminate` retained as a defined defensive outcome with no reachable V1 trigger; the reviewer's seven points answered in §8.5; DIAG fixtures redefined (§8.6) including FLIP-A/FLIP-B proving a binary64-sourced variant can both clear and invent violations. |
| **EXT-R5-02** | `p* ≤ 28` was claimed from "Q is a decimal, scale ≤ 28" — false: `t = 10^-28` gives `Q = 10^-29`, which `System.Decimal` cannot store, and `p* = 29` (nearest). | §8.3 Steps 1–2 revised: `Q = t/10` is an **exact rational** (nQ, sQ), never assumed Decimal-representable; **Gate Q1** rejects non-representable Q before `p*` is computed; under Gate Q1, `p* ≤ 28` is a **theorem** (§17.2.2); **Gate Q2** defensively rejects any `p* > 28` as not implementable — no truncation, saturation or silent precision loss; directed modes share one `p*` (absolute-error bound is mode-independent). Fixtures in NUM-1/NUM-3; `Math.Log10` remains forbidden (invariant 11). |
| **EXT-R5-03** | `\|x\| ≤ Q·2^53` treated the right side as an exact decimal; Decimal multiplication can overflow the coefficient or range. | §8.3 B4′ comparison replaced by the **exact BigInteger algorithm** (pseudocode + proof in §17.2.3): `\|nX\|·10^(p−sX)·10^sQ ≤ nQ·2^53·10^p`; `Q·2^53` is never materialized as a value (fixture: `Q` = max Decimal → bound ≈ 7.14×10^44, far beyond Decimal, yet floor/floor+1 are decided exactly); sign symmetry via `\|nX\|`; equality accepts; no System.Decimal arithmetic, no overflow, no rounding; independent of N1–N6 and of any Map-level limit. |

### 17.2 Mathematical evidence (r5)

#### 17.2.1 Classification exactness and overflow proof (EXT-R5-01)

Every quantity in §8.5 is an integer pair (num, scale): extent edges and envelope edges have coefficient magnitude ≤ `2^96 − 1` and scale ≤ 28 (the former by Gate Q1/B3 discipline, the latter because both arrive as decimal text on the profile grid). Each gap numerator is a difference of two scaled coefficients: `|num| ≤ 2·(2^96 − 1)·10^28 < 2^97·10^28 ≈ 1.59×10^57` (bit length ≤ 191 — computed exactly; r5's "≈188 bits" and "≈1.9×10^57" corrected in r6). The threshold comparison multiplies `num` by `10^p` (p ≤ 28): `|num|·10^p < 2^97·10^56 ≈ 1.59×10^85` (bit length ≤ 284; r5's "≈283 bits" corrected in r6). `BigInteger` is unbounded, so no intermediate can overflow a fixed-width type; multiplication by `10^k` and comparison are exact by definition. Therefore the classification's verdict equals the exact rational truth for every input — no rounding, no interval, no slack. The claim's scope (bounded inputs, derivable intermediate sizes, no Decimal intermediate multiplication, environment-bounded resources) is stated in §17.2.3. ∎

#### 17.2.2 The `p* ≤ 28` theorem under Gate Q1 (EXT-R5-02)

Gate Q1 admits only `Q = (nQ, sQ)` with `nQ ≥ 1` (positive) and `sQ ≤ 28`. Hence `Q = nQ·10^−sQ ≥ 10^−28`. Directed modes require `Q·10^p ≥ 1`: at `p = 28`, `Q·10^28 ≥ 1` — so `p* ≤ 28`. Nearest modes require `2Q·10^p ≥ 1`: at `p = 28`, `2Q·10^28 ≥ 2 ≥ 1` — so `p* ≤ 28`. ∎ The loop therefore always terminates inside the implementable range **when Gate Q1 holds**. The reviewer's counterexample is rejected by Gate Q1 itself: `t = 10^-28` → `Q_exact = 10^-29`, normalized `(1, 29)` → scale 29 > 28 → adoption rejected ("Q not representable as System.Decimal"). Bypassing Gate Q1 (hypothetical direct input `Q = 10^-29`, which no Decimal can hold): nearest `p*` = 29 because `2·10^-29·10^28 = 0.2 < 1` and `2·10^-29·10^29 = 2 ≥ 1` — Gate Q2 then rejects `decimal-fixed/29` as not implementable. Gate Q2 exists solely as defense in depth for a future representation that relaxes Gate Q1; its rejection must be a typed adoption failure, never truncation, saturation or silent precision reduction.

#### 17.2.3 B4′ exact comparison — pseudocode and proof (EXT-R5-03)

```
Function B4Accept(x, p, Q) -> bool
    // x = published coordinate on the p-grid: (nX signed BigInteger, sX ∈ [0, p])
    // p = profile decimal places (0..28);  Q = (nQ BigInteger ≥ 1, sQ ∈ [0, 28]) from Gate Q1
    n ← |nX|                                    // sign symmetry: only magnitude matters
    n ← n · 10^(p − sX)                         // align x to the p-grid (exact; sX ≤ p guaranteed)
    lhs ← n · 10^sQ                             // ≤ (2^96−1)·10^56    (bit length ≤ 283; r5's "~375 bits" corrected in r6)
    rhs ← nQ · 2^53 · 10^p                      // ≤ (2^96−1)·2^53·10^28   (bit length ≤ 243; r5's "~408 bits" corrected in r6)
    return lhs ≤ rhs                            // exact; equality accepts
```

Proofs: (i) **no overflow** — lhs ≤ (2^96−1)·10^56 (bit length ≤ 283) and rhs ≤ (2^96−1)·2^53·10^28 (bit length ≤ 243; note the rhs bound is the *smaller* of the two), both derived exactly from the B3/Gate-Q1 input bounds, and `BigInteger` is unbounded regardless; (ii) **no rounding** — every operation is exact integer multiplication or comparison; (iii) **no System.Decimal arithmetic** — r4's `Q·2^53` "exact decimal" is never computed (it can exceed Decimal: the SYNTHETIC `Q` = max-Decimal stress case of NUM-4 B gives ≈ 7.14×10^44); only the two integer products exist; (iv) **sign symmetry** — via `|nX|`; (v) **equality accepts** — at `|x| = Q·2^53`, `u·|x| = Q` exactly, and the integer comparison is an equality; (vi) **beyond rejects** — `lhs` is strictly monotonic in `nX`, so one quantum beyond the bound flips the comparison (verified numerically for `Q = 0.1` — a legal profile input — and, SYNTHETICALLY, for `Q` = max Decimal, NUM-4 B); (vii) **no Map-level limit** participates; (viii) **independent of N1–N6** — the algorithm is fixed; only its numeric consequences activate with N2/N3. ∎

**Scope of the no-overflow claim (r6 — EXT-R6-04).** "No fixed-width overflow" means: no intermediate is ever confined to 64-bit, 128-bit or any other fixed-width integer type, so no overflow exception or silent wrap can occur. It is **not** a claim of unbounded memory or unbounded inputs: every input is bounded by B3/Gate Q1 (coefficients ≤ `2^96 − 1`, scales ≤ 28, `p ≤ 28`), the maximum bit length of every intermediate is derivable exactly as above (191/284/283/243 bits across §17.2.1/§17.2.3), the algorithm performs no `System.Decimal` (and no binary64) intermediate multiplication, and resource consumption remains bounded by the input sizes and the runtime environment, as for any computation on unbounded-precision integers.

### 17.3 Changes from r4 to r5

| Area | r4 | r5 |
|---|---|---|
| Advisory classification | binary64 interval `[L, U]` with outward rounding | exact BigInteger classification from decimal text; sourcing rule; FLIP-A/B fixtures (§8.5) |
| DIAG-2 (exactly one quantum) | `Indeterminate` | NoWarning (strict `>`; exactness decides) — §17.4 |
| Q derivation | "Q is an exact decimal" | exact rational + Gate Q1 representability rejection (§8.3 step 1) |
| `p* ≤ 28` | claimed from "c has scale ≤ 28" (unsound) | theorem under Gate Q1 + defensive Gate Q2 rejection (§17.2.2) |
| B4′ comparison | `\|x\| ≤ Q·2^53` as "exact decimal" | exact BigInteger algorithm; bound never materialized (§17.2.3) |
| Fixtures | DIAG-1…9 (interval-based); NUM-1…4 (r4) | DIAG-1…12 (incl. FLIP-A/B); NUM-1…4 extended with gates and overflow cases |
| Sections revised under rule 二.8 | — | §5.5 (classification + behavior row), §8.2 (one row), §8.3 (steps 1–2, B4′), §8.4 (one bullet), §8.5 (replaced), §8.6 (NUM/DIAG tables), §8.7 (IDs), §10 (D3, D6), §11 (invariant 11), §12 (three rows), §13 (one row), §15 (item 2), §16.4 (one row) — each revised only where EXT-R5-01…03 directly conflict; all other r4 content, including §16 history, untouched |

### 17.4 r5 open items

| Issue | Why unresolved | Owner / next gate |
|---|---|---|
| Decimal-exact geometry writer | The sourcing rule's envelope side needs the adoption package's writer; not implementable until a profile exists | Profile-adoption package |
| Sourcing-rule enforcement | The rule is contractual; its mechanical enforcement (e.g., typing the diagnostic input as a decimal-text reader rather than a double provider) is implementation design | WP-40-B1 / adoption package |
| `Indeterminate` reachability | Defined but unreachable in V1 by design; revisit only if a non-exact representation is ever adopted | Future representation design |
| macOS data inventory; N1–N6; B4′ enforcement placement; `format_version`; v1-arm retirement; extent grid alignment; `t`–`s` relation | Carried unchanged from §16.5 | As listed there |

## 18. r6 revision history and review response

### 18.1 Response to the fourth independent review of r5 (EXT-R6-02…05)

| Review item | Finding | Disposition |
|---|---|---|
| **EXT-R6-02** | DIAG-8 used the `System.Decimal` maximum (`79228162514264337593543950335`) as the extent edge; adding a positive `q` or `2q` yields values whose coefficient exceeds `2^96 − 1` — not representable as Decimal, contradicting the B3 input constraint on gate-published data. | DIAG-8 redesigned (§8.6): extent edge `E = (2^96−3)·10^-6` = `79228162514264337593543.950333`; envelope points `E` / `E + q` (coefficient `2^96−2`) / `E + 2q` (coefficient `2^96−1` — exactly `M_max(6)`, Decimal's largest representable magnitude at scale 6); negative mirror added (`−E − q` / `−E − 2q`), covering both directions and sign symmetry. Every operand is B3-representable (verified by exact integer computation, §18.2); the boundary / one-quantum / two-quantum categories are all still exercised and DIAG-8's original purpose — exactness is magnitude-invariant, including at the representable maximum — is preserved, not weakened. All other DIAG fixtures re-checked for B3 legality: DIAG-1…7, 9, 10, 11 operate on representable values; DIAG-11's operands (`1.00000000000000002`, coefficient `100000000000000002` at scale 17) are representable. |
| **EXT-R6-03** | NUM-4 fed `Q` = max Decimal into the B4′ comparison although `Q = t/10` with legal Decimal `t` can never produce it (`t = 10·Q` would need coefficient `792281625142643375935439503350 > 2^96 − 1`). | §8.3 Step 1 now fixes the **legal input domain of Q** (image of stored decimals under ÷10) and NUM-4 is split (§8.6): **A — legal profile inputs** uses `t` = max Decimal → `Q = (2^96−1, 1)` = `7922816251426433759354395033.5`, Gate Q1 passes, `p* = 0` (both modes), and exercises B4′ only with representable coordinates (`±M_max(0)/±M_max(6)` accepted, zero, sign symmetry, scale variants; `Q = 0.1` boundary `900719925474099.2`/`.3` stays a legal fixture). **B — comparator stress** is explicitly marked `SYNTHETIC MATHEMATICAL TEST — NOT A VALID PUBLISHED COORDINATE`: the r5 max-Decimal case (bound `713623846352979940529142984715740368936632320 ≈ 7.14×10^44`, never materialized; floor/floor+1 decided exactly) and the equally unrepresentable `t_max/10` boundary (bound ≈ `7.136…×10^43`) verify only BigInteger comparator correctness. All precision principles preserved: Q need not fit Decimal, no `double`, no `Math.Log10`, no truncation/saturation, `p* > 28` still rejected (Gate Q2), no floating-point derivation of Q. NUM-1…6 re-checked: inputs, conclusions and fixtures consistent (§18.2). |
| **EXT-R6-04** | Several BigInteger bit-length estimates in §17.2.1/§17.2.3 were wrong (e.g. `2^97·10^28` stated as ≈188 bits — actually 191; B4′ lhs "~375 bits" — actually ≤ 283; rhs "~408 bits" — actually ≤ 243). | All bit lengths recomputed by exact integer arithmetic (§18.2) and corrected in place: §8.5 size bounds (191 / 284), §17.2.1 (191 / 284 + decimal magnitudes ≈1.59×10^57 / ≈1.59×10^85), §17.2.3 pseudocode comments (lhs ≤ 283, rhs ≤ 243 — the rhs bound is the smaller) and proof (i). §17.2.3 gains a "Scope of the no-overflow claim" paragraph distinguishing fixed-width-overflow freedom from unbounded-memory claims: inputs bounded by B3/Gate Q1, intermediate sizes derivable, no Decimal intermediate multiplication, no fixed 64/128-bit arithmetic, resources bounded by input size and environment. No conclusion changed — only the numbers and their scope statement; every "maximum" is now an exact computed bound. |
| **EXT-R6-05** | The quantum needed a more precise definition (p-grid spacing vs arbitrary-real distance), explicit category treatment of boundary equality / one-quantum / two-quantum cases in both directions, and negative-zero normalization. | §8.2 quantity 1 redefined as the exact spacing of the profile's p-grid `{k·10^-p}` with the adjacent-coordinate rule `x ± q`; §8.5 gains a "Classification categories and quantum semantics" block with the complete category table (`s* = 0` boundary contact; `0 < s* ≤ q` including exact-one-quantum; `q < s* < 2q`; `s* ≥ 2q`; positive and negative directions identical), the rule that "one quantum beyond" is always the exact predicate `s* > q`, the next-p-grid-coordinate meaning used by DIAG-2/4/8, and the negative-zero rule (integer parse gives zero one representation; `−0` and `+0` classify identically; canonical published text never carries `−0`). The exact integer algorithm is unchanged — no return to binary64 intervals. |

### 18.2 Mathematical evidence added in r6 (all values computed exactly with arbitrary-precision integers; every claim below was re-derived programmatically and re-checked against `System.Decimal` ground truth on Windows)

| Claim | Exact value / result |
|---|---|
| Legal-Q domain boundary | `t` = max Decimal (`2^96−1`, scale 0) → `Q = (2^96−1, 1)` = `7922816251426433759354395033.5`; Gate Q1 passes (coefficient = `2^96−1`, scale 1 ≤ 28); `p* = 0` nearest and directed |
| `Q` = max Decimal is not a legal Q | `10·Q` has coefficient `792281625142643375935439503350 > 2^96−1` → no legal `t` produces it |
| B4′ bound, `Q = t_max/10` (legal) | rhs − lhs form: bound numerator `713623846352979940529142984715740368936632320` at scale 1 → `\|x\| ≤ 71362384635297994052914298471574036893663232 ≈ 7.136×10^43`; `floor` accepted / `floor+1` rejected (SYNTHETIC — both coordinates exceed `M_max(0)`) |
| B4′ bound, `Q` = max Decimal (SYNTHETIC) | `Q·2^53 = 713623846352979940529142984715740368936632320 ≈ 7.136×10^44` (r5's "≈7.14×10^44" confirmed); `floor` accepted / `floor+1` rejected |
| B4′ legal boundary (`Q = 0.1`) | `900719925474099.2` accepted (exact equality), `900719925474099.3` rejected; negative and zero symmetric; `(15,1)` vs `(15·10^18, 19)` identical |
| bit lengths (exact) | `2^97·10^28` = **191** bits (≈1.5846×10^57); `2·(2^96−1)·10^28` = **191**; `2^97·10^56` = **284** (≈1.5846×10^85); `2·(2^96−1)·10^56` = **284**; B4′ lhs max `(2^96−1)·10^56` = **283** (≈7.9228×10^84); B4′ rhs max `(2^96−1)·2^53·10^28` = **243** (≈7.1362×10^72) |
| DIAG-8 (new operands) | `E` coefficient `79228162514264337593543950333 = 2^96−3`; `E+q` → `2^96−2`; `E+2q` → `2^96−1` = `M_max(6)`; all representable; classifications equal→NoWarning, `±q`→NoWarning, `±2q`→Warning; negative mirror identical |
| DIAG-11 (unchanged) | exact `s* = 2×10^-17 > q = 10^-17` → Warning; `fl(1.00000000000000002) = 1.0` → double-sourced gap 0 → would clear; FLIP-A holds |
| DIAG-12 (new operands) | exact `s* = 9.5×10^-16 ≤ q = 10^-15` → NoWarning; `fl(10.00000000000000095) = 10.000000000000002`, gap `1.7763568394002505×10^-15 > q` → double-sourced would warn; FLIP-B holds with a legal quantum |
| X1–X6, B1/B2, NUM-1/2/3 | re-verified: `p*` values (1/1, 1/2, 2/2, 0/1, 2/2, 1/2); `t = 10^-28` and `t = M_max(28)` → Gate Q1 reject (Q scale 29); `t = 10^-27` → `p* = 28` both; `t = 10^-26` → 27; hypothetical `Q = 10^-29` → `p* = 29` both modes, Gate Q2 rejects; `k = 2^96−1` accepted / `2^96` rejected; scale 29 rejected; `1×10^-28` representable, `1×10^-29` not |

**Platform scope of this evidence:** the exact-integer results are platform-independent by construction (arbitrary-precision integer arithmetic, no floating point in any decision); the `System.Decimal` ground-truth checks (`decimal.MaxValue`, D-format Guid text, `Guid.ToByteArray()` byte order) were executed with real .NET on Windows. The double-precision observations in DIAG-11/12 are IEEE-754 binary64 semantics shared by both target platforms, but the Windows/macOS Debug/Release fixture runs remain the §8.7 gate — this section's computations are design-time evidence, not a substitute for them.

### 18.3 Changes from r5 to r6

| Area | r5 | r6 |
|---|---|---|
| Legal Q input domain | implicit | explicit in §8.3 Step 1; `Q` = max Decimal excluded (EXT-R6-03) |
| NUM-4 | `Q` = max Decimal presented as an input | split A (legal inputs) / B (SYNTHETIC comparator stress) (§8.6) |
| DIAG-8 | edge = Decimal max; `+q`/`+2q` not B3-representable | edge `(2^96−3)·10^-6`; envelope at `E`/`E+q`/`E+2q = M_max(6)`; negative mirror added (§8.6) |
| DIAG-12 | `q = 1.25×10^-16` (not a legal `10^-p` quantum) | envelope near `10`, `q = 10^-15` (`p = 15`); FLIP-B preserved (§8.6) |
| Quantum definition | "smallest difference between two stored coordinate values" | p-grid spacing with adjacent-coordinate rule; category table incl. boundary equality and ±0 normalization (§8.2, §8.5) |
| Bit-length bounds | ≈188 / ≈283 (§17.2.1); ~375 / ~408 (§17.2.3) — wrong | exact: 191 / 284 / 283 / 243, decimal magnitudes corrected; no-overflow scope statement added (§17.2.1, §17.2.3, §18.2) |
| Sections revised | — | header, §8.2 (quantity 1), §8.3 (Step 1), §8.5 (size bounds + new category block), §8.6 (NUM-4, DIAG-8, DIAG-12), §13 (one row), §17.2.1, §17.2.3, new §18 — each directly required by EXT-R6-02…05; all other r5 content, including §16/§17 history, untouched |

### 18.4 r6 open items

Carried unchanged from §17.4 (decimal-exact geometry writer; sourcing-rule enforcement; `Indeterminate` reachability; macOS data inventory; N1–N6; B4′ enforcement placement; `format_version`; v1-arm retirement; extent grid alignment; `t`–`s` relation). Nothing new is opened by r6; no numeric value is adopted; the N1–N6 sign-off gates are unchanged.

## 19. r7 revision history and review response

### 19.1 Response to the fifth independent design review of r6 (EXT-R6-F01)

| Review item | Finding | Disposition |
|---|---|---|
| **EXT-R6-F01** | r6 stated generally that "the next representable p-grid coordinate beyond a boundary edge `E` is exactly `E ± q`" (§8.5) and described the adjacent-coordinate rule `x + q` (§8.2, quantity 1) without the qualification that it holds only when `x` itself lies on the p-grid. Extent boundaries are arbitrary legal decimals (§5.1) and are not guaranteed grid-aligned, so the general statement is false: for an off-grid `E`, `E + q` is not "the next p-grid coordinate" — it is merely the exact decimal one quantum away from `E`, sharing `E`'s off-grid offset. | **No design decision changed; no algorithm changed; no existing fixture expectation changed.** Preserved: extents remain arbitrary legal decimals — no grid-alignment requirement is introduced (§16.5/§19.4 keep "whether extent edges should be grid-aligned" open, unanswered by this revision); `q = 10^-p` remains the fixed p-grid spacing; exact rational distance computation and the `s* > q` threshold are untouched. Revised: §8.2 quantity 1 now qualifies the adjacent-coordinate rule as on-grid-only; §8.5 replaces the incorrect sentence with an explicit on-grid/off-grid case split, re-states that the classification depends only on the exact distance `s*` (hence valid for off-grid boundaries), re-pins "one quantum beyond" / "two quanta beyond" to the exact-distance meaning (`s* = q` ⇒ NoWarning; `s* > q` ⇒ Warning), and marks DIAG-8's edge as an on-grid case where the adjacent-grid-coordinate wording is genuinely correct. New fixtures EXT-R7-01…04 (§8.6, §13) demonstrate the non-grid boundary, the `q` threshold on both grid states, and negative-direction symmetry — every operand an actually-representable `System.Decimal` value, every result re-computed by exact integer arithmetic (§19.2). Cross-reference correction (consistency pass): the D2/D3/D6 acceptance rows and the §13 supersession note still cited the r5-superseded fixture set "DIAG-1…9"; they now cite DIAG-1…12 and EXT-R7-01…04 (§10, §13). The R6 numeric evidence (X1–X6, Gates Q1/Q2, B3/B4′, DIAG-1…12, NUM-1…6, bit lengths 191/284/283/243) was independently re-verified for r7 and is unchanged (§19.2). |

### 19.2 Mathematical evidence added in r7 (all values computed by exact integer/rational arithmetic; every claim below was re-derived programmatically and cross-checked against `System.Decimal` ground truth on Windows)

| Claim | Exact value / result |
|---|---|
| EXT-R7-01 boundary state | `E = 1.0000005` (coefficient `10000005`, scale `7`; B3-legal); `E·10^6 = 1000000.5 ∉ ℤ` ⇒ off-grid; smallest p-grid coordinate `> E` is `1000001·10^-6 = 1.000001`; exact distance `5×10^-7 = q/2 ≠ q`; classification `E` vs envelope edge `1.000001`: `num·10^p ≤ 10^s` ⇒ **NoWarning** |
| EXT-R7-02 sub-case A | envelope edge `1.0000015` (coefficient `10000015`, scale `7`; B3-legal; **not** a p-grid point — documented): `s* = 100000000·10^-14 = 10^-6 = q` exactly ⇒ **NoWarning** (strict `>`) |
| EXT-R7-02 sub-case B | envelope edge `1.000002` (coefficient `1000002`, scale `6`; on-grid, B3-legal): `s* = 15000000·10^-13 = 1.5×10^-6 = 1.5q` ⇒ **Warning** |
| EXT-R7-03 (control) | `E = 1.000000` normalizes to coefficient `1000000` (on-grid); `E + q = 1.000001` is the adjacent p-grid coordinate at exact distance `q`; classification `s* = q` ⇒ **NoWarning** |
| EXT-R7-04 (negative mirror) | `E₀ = −1.0000005` off-grid, B3-legal; largest p-grid coordinate `< E₀` is `−1.000001`, distance `q/2` (mirror of EXT-R7-01); left-side `d_left = E₀ − x1`: `x1 = −1.0000015` (coefficient `−10000015`, scale `7`, B3-legal) gives `s* = q` ⇒ **NoWarning**; `x1 = −1.000002` (on-grid) gives `s* = 1.5q` ⇒ **Warning** — exactly the mirrored results of EXT-R7-02; no sign-dependent code path, no floating point |
| r6 evidence re-verification | X1–X6 `p*` pairs `(1,1)/(1,2)/(2,2)/(0,1)/(2,2)/(1,2)`; Gate Q1 rejects `t = 10^-28` and `t = M_max(0)×10^-28` (Q scale 29); `t = 10^-27` ⇒ `p* = 28` both modes; `t = 10^-26` ⇒ 27; `t` = max Decimal ⇒ 0; DIAG-8 coefficients `2^96−3/−2/−1` with equal→NW, `±q`→NW, `±2q`→W (positive and negative mirrors); DIAG-11 exact Warning + `fl = 1.0` would clear; DIAG-12 exact NoWarning (`num = 95`, scale 17) + `fl → 10.000000000000002`, gap `1.7763568394002505×10^-15 > q` would warn; B4′ `Q = 0.1`: `900719925474099.2` accepted / `.3` rejected; bit lengths 191/284/283/243; `M_max(0)`/`M_max(6)` exact values — **all unchanged from r6** |

**Platform scope of this evidence:** the exact-integer results are platform-independent by construction (arbitrary-precision integer arithmetic, no floating point in any decision); the `System.Decimal` ground-truth checks (`decimal` exact round-trip of `1.0000005` — an off-grid extent edge is a legal Decimal — and `decimal.MaxValue`) were executed with real .NET on Windows. The Windows/macOS Debug/Release fixture runs remain the §8.7 gate — this section is design-time evidence, not a substitute for them.

### 19.3 Changes from r6 to r7

| Area | r6 | r7 |
|---|---|---|
| Adjacent-coordinate rule | "the next representable p-grid coordinate beyond `E` is exactly `E ± q`" — unqualified | on-grid-only rule; explicit off-grid case (`E ± q` is not a p-grid statement); distance-based fixture pinning (§8.2, §8.5 — EXT-R6-F01) |
| Boundary alignment statement | implicit (readable as requiring alignment) | explicit: boundaries may be any legal decimal; classification depends only on `s*`; alignment remains an open question, unanswered (§5.1, §8.5, §16.5, §19.4) |
| Fixtures | DIAG-1…12 | + EXT-R7-01…04 non-grid boundary / threshold / control / symmetry fixtures (§8.6, §13) |
| Stale cross-references | D2/D3/D6 acceptance and §13 note cited "DIAG-1…9" (superseded by r5) | cite DIAG-1…12 and EXT-R7-01…04 (consistency correction, §10, §13) |
| Sections revised | — | header, §8.2 (quantity 1), §8.5 (quantum-semantics block + DIAG-8 marker), §8.6 (new fixture table), §10 (D2/D3/D6 acceptance), §13 (two rows), new §19 — each directly required by EXT-R6-F01 or by the consistency pass; all other r6 content, including §16–§18 history, untouched |

### 19.4 r7 open items

Carried unchanged from §18.4 (decimal-exact geometry writer; sourcing-rule enforcement; `Indeterminate` reachability; macOS data inventory; N1–N6; B4′ enforcement placement; `format_version`; v1-arm retirement; extent grid alignment; `t`–`s` relation). Nothing new is opened by r7: no numeric value is adopted, no grid-alignment requirement is introduced, the N1–N6 sign-off gates are unchanged.

## 20. Decision closure: N1 / N4 / N5 / N6 (r8 — WP-DESIGN-EXTENT-DECISIONS-01)

This section records the four decisions closed by WP-DESIGN-EXTENT-DECISIONS-01. It adopts **no** numeric value and changes **no** exact-arithmetic rule, algorithm, fixture or test vector in §8/§13. N2/N3 remain open (§9); WP-40-B1 remains frozen; this is design-only — no production code, database, migration, PR or merge is part of this work package.

### 20.1 Final dispositions

| ID | Final decision | Basis | Status |
|---|---|---|---|
| N1 | No V1 maximum/minimum Map Extent size limit. | B3/B4′ already bound representation and publication per coordinate (§7 option L). | **CLOSED** |
| N4 | Option B: per-Map derivation realized as a Map-specific immutable Spatial Reference Definition version carrying the Profile; no project default, no Profile split. | FOUNDATION-01A already creates one distinct definition per Map; existing ownership/fingerprint/manifest semantics stay authoritative. | **CLOSED** |
| N5 | Deferred: V1 is LocalCartesian `world-unit` only; Geographic angular ground-error policy is out of V1 scope. | No Geographic reference is adopted in V1; no ground-error model may be invented now. | **DEFERRED (V1 N/A)** |
| N6 | Advisory-only: the extent diagnostic never blocks V1 publication; B3/B4′ rejections remain fail-closed. | ADR-003's independent warning dimension; ME-01-04's mark-don't-silently-enforce rule. | **CLOSED** |

### 20.2 N1 — Map Extent size limits (closed)

**Decision.** V1 adopts **no** independent maximum or minimum Map Extent size limit. Any closed axis-aligned rectangle whose four values are legal exact decimals and satisfy `MinX < MaxX`, `MinY < MaxY` (§5.1) is an admissible extent.

**Why no further Map-level numeric fence is needed.**
1. Extent is the Map's **formal coverage** — a world fact inside Map Space (§4.1). It is not the legal domain of geometry, nor an object-existence boundary (§4.3, §5.5).
2. `System.Decimal` representability (B3, §8.3) is a **representation constraint**: each stored extent value and each authored coordinate must be representable; out-of-range is a write rejection / read failure.
3. The Profile's B4′ (§8.3) is a **per-coordinate publication capability constraint**: each coordinate must satisfy the exact-integer comparison `|x| ≤ Q·2^53`; failure is a typed publication rejection.
4. Both act exactly where they apply and are already fail-closed. A third, rectangle-shaped Map-level fence would duplicate them, need its own schema/governance, and invite the misuse EXT-R4-01 forbids — reading a numeric range as a semantic coverage boundary (§7 option L).

**Constraints preserved.** "No extra size limit" is **not** "no numeric capability limit": B3 and B4′ are unchanged and are not relaxed. Boundaries remain arbitrary legal decimals — r7 introduced no grid-alignment requirement (§19.4). Non-degenerate rectangles and `WrapBehavior.None` remain (§5.1).

**Future product policy.** A future "suggested map size" hint is a separate product strategy: a presentation/authoring hint, never a coordinate-legality rule, never a publication gate, never a redefinition of what an extent means. It needs its own product decision and must not be silently added as a validator rule.

**Test requirements (N1).**
- EXT-001/EXT-002 and EXT-R7-01…04 remain the legal-boundary evidence; N1 adds no max/min fixture.
- A negative check must still show B3 rejection on write for unrepresentable values while the extent rectangle is legal, and B4′ rejection as per-coordinate and independent of the rectangle (NUM-3/NUM-4 semantics).
- A documentation regression check must assert §5.4 rule 4 contains no magnitude predicate and §7 option L stays rejected.

### 20.3 N4 — Precision Profile ownership and derivation scope (closed)

**Decision (unique recommendation): Option B.** Each Map uses its own immutable Spatial Reference Definition version, and that version's Profile is derived from the Map author's explicit `s` under §5.7. A declared, valid Map Extent is a prerequisite to Adoption, supplies the exact Gate M capability-coverage input, and is captured in immutable provenance; its magnitude does not derive `s`, `t`, `Q` or `p*`. Adoption creates a new immutable definition version and rebinds **only the target Map**. Neither a project-level shared default Profile (Option A) nor a split of the Profile out of the Spatial Reference definition (Option C) is adopted. This V1 LocalCartesian specialization supersedes the earlier profile-selection wording in ME-05-04 §5.1 and P2-09-25 §5; P2-09-25's quantitative requirement `Q ≤ t/10` is preserved exactly by the adopted `Q=t/10` rule. Geographic precision/ground-error guidance remains deferred under N5.

**Verification answers (required before deciding).**

| # | Question | Answer (source-backed) |
|---|---|---|
| 1 | Does a Spatial Reference Definition allow multiple Maps to share? | **Yes, by contract and schema.** Ownership contract V1 §3 rule 4 and §8; `core_map.spatial_reference_id` is a same-Project FK to `core_spatial_reference`. But FOUNDATION-01A §2 creates a **distinct** built-in definition per Map (`local-cartesian-2d-world-unit-{mapId:N}`); sharing applies to explicitly authored definitions and is not the default LocalCartesian path. |
| 2 | Is the Profile Spatial Reference semantics or Map authoring policy? | **Both, in the current authority split.** The immutable definition owns the Profile; the Map-specific adoption supplies author input s and snapshots the Map Extent for the capability gate and provenance. Extent magnitude does not derive s/t/Q/p*. The signed V1 specialization in §5.7 supersedes the earlier ME-05-04 §5.1 derivation wording for LocalCartesian. |
| 3 | Can one Map's adopted Profile change another Map sharing the definition? | **Not by mutation.** Definitions have no edit/delete API; SpatialReferenceRules.Validate rejects fingerprint mismatch; ownership contract V1 §3 rule 7 retires rather than mutates. A different Profile requires a new Map-specific definition version and a per-Map rebind. If a shared definition is left in place, both Maps necessarily keep the same Profile — precisely why Option A is rejected. |
| 4 | What happens when adopting a Profile on an empty Map versus changing a definition after content exists? | **These are different lifecycle paths.** A Map must have a declared, valid Extent and no coordinate-bearing content. The candidate Profile is derived from author-supplied s under §5.7 and must pass Gate M; the Extent snapshot, s, t, Q, rounding, p* and result are immutable provenance in ProvenanceJson. Adoption uses the atomic empty-Map operation; post-content change requires conversion. |
| 5 | Split the Profile out, or use a Map-local immutable binding? | **Neither is necessary for V1.** A Map-specific definition version already yields a Map-local immutable binding while keeping the Profile inside the definition. Option C would change the ownership contract, FOUNDATION-01A/01C, DB schema, fingerprint composition, field-manifest schema and the insertion gate — a cross-cutting rewrite with no V1 benefit. Revisit only if shared Geographic/Projected references become real. |

**Option comparison.**

| Dimension | A — shared definition, shared Profile | B — per-Map immutable definition version (recommended) | C — Profile split into Map-owned immutable policy |
|---|---|---|---|
| Domain authority | Profile is effectively project-level across sharers; Map-local derivation unavailable without version churn | Single authority retained: Profile owned by the definition; per-Map because the definition is per-Map | Authority moved to Map; semantically "authoring policy", but breaks the implemented owner |
| Definition immutability / sharing | Shared definition stays immutable; changing Profile forces all referrers toward the new version | New version rebinds only the target Map; other Maps keep their version; genuine sharing still possible where interpretation *and* Profile coincide | Definition becomes simpler/more shareable; a new Map-owned immutable entity must be introduced |
| Profile lifecycle after Extent change | Requires a change to a shared definition → version spreads to unrelated Maps, or the change is refused | Extent change does not mutate the adopted Profile; provenance remains the adoption-time Extent snapshot. The author explicitly requests a new Profile with a new s or Extent; the new Extent must pass Gate M. With no coordinate-bearing content, use the atomic adoption operation (r9); post-content requires conversion | Map emits a new Profile version; its binding to historical revisions must be newly defined |
| Historical Revision / Undo-Redo | Profile ID is snapshotted into Assets/Revisions; a shared-version change cannot be scoped to one Map | Extent history and Spatial Reference/Profile identity are separate: Undo/Redo of Extent never changes the bound Profile. Any explicit post-content re-adoption is a conversion, not an Extent undo side effect | Requires new revision/asset binding fields and new historical semantics |
| Definition conversion workflow | Maps follow a shared version indiscriminately; no per-Map isolation | Reuses ownership contract V1 §3 rule 6 / §7; post-content workflow is the adoption dependency (not implemented today) | Needs an entirely new binding/conversion flow |
| FOUNDATION-01A / 01C impact | Contradicts 01A's distinct-definition-per-Map fact; the 01C gate still reads the bound Profile but per-Map derivation is lost | **No document change**: 01A's distinct definitions and nullable all-or-none Profile are the substrate; 01C gate reads it unchanged | Must amend 01A §3/§5, 01C profile gate and envelope-evidence provenance — outside this task's scope |
| Database / fingerprint | No schema change; Profile stays in definition fingerprint | No schema change; Profile stays in definition fingerprint; adoption adds one immutable definition row, not a column | New table/column + fingerprint composition change + historical evidence semantics change |
| Complexity / future Geographic | Lowest complexity but wrong product semantics; the flaw grows when references are shared | Medium: needs the adoption/conversion package; Geographic can add a per-Map version carrying angular policy, extension path clear | Highest: large structural change; more flexible for shared Geographic references in theory, but no V1 need |

**Correction to the initial proposal.** The preliminary "derive the Profile per Map instead of a project-wide default" is **correct in outcome, insufficient as stated**. It must not be read as "mutate or bypass a shared definition" and must not be taken as an argument for removing the Profile from the Spatial Reference definition. The corrected statement is Option B above.

**Dependency impacts (recorded, not changed by this task).**
- FOUNDATION-01A §3/§5 — unchanged: nullable all-or-none Profile columns and the distinct-per-Map definition are exactly what Option B needs.
- FOUNDATION-01C and `FirstSliceGeometryInsertionGate` — unchanged: the gate continues to read the Profile from the Map's bound definition.
- Ownership contract V1 §4.2/§5 and Field manifest schema — unchanged: `spatial.coordinate_precision_profile_id` snapshot semantics stay authoritative.
- Database schema — unchanged: no new column or table. Fingerprint remains SHA-256 over canonical JSON, but Profile Decimal values must be encoded as canonical decimal strings rather than JCS JSON numbers; this is a deliberate pre-adoption implementation correction. No legacy fingerprint compatibility is required because no production Profile-bearing data exists.
- Companion DESIGN-SCENE dependency is aligned to DESIGN-EXTENT r10 in its r9 revision; no scene schema or identity semantics change.
- `plan.md` queue item #10 stays PENDING; WP-40-B1 stays frozen — no implementation is authorized by this decision closure.
- Profile-adoption package may adopt a Profile on a Map with a declared Extent and no coordinate-bearing formal content through the atomic empty-Map adoption operation (**r9 — WP-DESIGN-EXTENT-R1-EMPTY-MAP-READOPTION-CLOSURE**: `MapSpatialReferenceService.AdoptDefinition` / `ICoreDomainDatabase.AdoptMapSpatialReference`; the r8 wording pointing at the FOUNDATION-01A pre-content `BindInitial` path was wrong — `BindInitial` cannot replace a non-default binding, which is exactly R1 review P1-1; ownership contract V1 §7 has been revised accordingly, and the former one-time/no-rebind rule there is superseded by the §7 binding lifecycle). The post-content conversion workflow (§15 item 7) is required only to change the definition after coordinate-bearing content exists; until first adoption is completed, the existing insertion/publication gate continues to fail closed.

**Lifecycle rules (normative; r9).**

1. **Adoption and re-adoption (no coordinate-bearing content).** The Map must have a declared, valid Extent (for a *justified* Profile, §5.7 rule 3) and no coordinate-bearing formal content — the same predicate in contract, implementation and tests: no Map Object registration row, no Initial State revision member that references a coordinate-bearing geometry Asset (persisted evidence: `core_map_initial_state_revision_asset` rows; the retained rows of revisions that are no longer active after Undo still count — the revision tree is immutable and Undo is a cursor move), and no Field Dataset row. The declared Extent revision itself is not coordinate-bearing content. The adoption goes through the atomic empty-Map adoption operation (`MapSpatialReferenceService.AdoptDefinition` / `ICoreDomainDatabase.AdoptMapSpatialReference`; ownership contract V1 §7): **one transaction** creates a new immutable, Map-specific Spatial Reference definition containing the adopted Profile and updates the binding — Built-in Default → V1 → V2 → V3 …; any precondition or write failure rolls back completely (no orphan definition; previous binding and fingerprint unchanged). The candidate's **coordinate frame must be equivalent to the current binding** — kind, coordinate unit, axis order, dimension, wrap behavior, vertical reference identity, valid domain, definition parameters and measurement capabilities (only identity, definition version, Profile, provenance and creation time may differ); a frame change is rejected here (fail-closed) and requires the conversion workflow of rule 2. No geometry conversion, Asset rewrite or content-history rewrite is performed.
2. **Definition change after content.** If any coordinate-bearing formal content exists (rule 1 predicate), neither the adoption operation nor `BindInitial` is eligible: any direct binding replacement is rejected (fail-closed). A new definition version may be bound only through a separately designed and verified conversion workflow. That workflow must define how every affected immutable Asset is transformed/re-published, how revision and manifest provenance is preserved, and how partial failure is recovered. Until that workflow exists, post-content Profile re-adoption is unavailable and fails closed; do not pretend that a Map FK rebind alone is a conversion.
3. **Extent changes after adoption.** The adopted Profile is a snapshot of its adoption inputs at that time: the exact Extent revision and four edges, author-supplied s (source = explicit author input), derived t and Q, ToEven rounding mode, p*, NumericRepresentation, derivation-rule ID and Gate M inputs/result. Store this immutable snapshot in the existing SpatialReferenceDefinitionRecord.ProvenanceJson, bound to the new definition identity; no separate table is required by this design. All decimal quantities in provenance are canonical decimal JSON strings under §8.1. ProvenanceJson is included in DefinitionFingerprint together with the Profile's three canonical decimal string values. A later Extent revision must never be mistaken for the original adoption input. Extent declare/change/clear operations affect only the Map's Initial State revision chain. They do not mutate the Spatial Reference definition, its fingerprint, its Profile, any Asset or any historical revision. The Profile remains the active coordinate policy after Extent change or clear; clearing Extent does not clear the Profile. No automatic re-derivation or implicit rebind occurs.
4. **Explicit re-adoption.** If a changed Extent or changed feature-size requirement warrants a different Profile, the user must explicitly request a new adoption. With no coordinate-bearing content this follows rule 1 through the atomic adoption operation (r9: no longer "follows rule 1 via `BindInitial`" — that mechanism could not replace a non-default binding, R1 P1-1); with coordinate-bearing content it follows rule 2. A Profile cannot be re-derived from an undeclared Extent; the Map must first declare a new Extent revision.
5. **No retroactive coupling.** Undo/Redo of Extent revisions never rolls the Spatial Reference binding or Profile backward/forward. Conversely, changing the binding through a valid adoption/conversion operation does not rewrite the Map Extent history. Undo/Redo likewise never unlocks readoption: retained geometry-bearing members of non-active revisions still block it (rule 1 predicate).

**Test requirements (N4).**
- Pre-content adoption: declared Extent + empty Map permits a new Map-specific definition with Profile through the atomic adoption operation; verify atomicity and that no geometry conversion or Initial State content rewrite occurs.
- Pre-content rejection: no declared Extent, or any Object / coordinate-bearing member / Field Dataset exists, rejects the adoption path as appropriate.
- **Readoption chain (r9):** Built-in Default → V1, V1 → V2, V2 → V3 all succeed on a Map with no coordinate-bearing content; every generation's definition remains immutable and readable; the binding points at the newest generation.
- **Readoption rejection (r9):** with a Map Object registration, a geometry-bearing member (including one in a retained non-active revision after Undo), or a Field Dataset present, V1 → V2 is rejected with the previous binding and its fingerprint unchanged; a candidate that differs from the current binding in any coordinate-frame property (unit, kind, axis order, dimension, wrap behavior, vertical reference, valid domain, parameters, measurement capabilities) is rejected; a failure of the definition insert or of the binding update rolls back the whole transaction with no orphan definition (real-SQLite failure injection).
- Post-content fail-closed: a Map with coordinate-bearing content cannot change definition through the adoption operation or `BindInitial`; until the conversion package exists, re-adoption is rejected without changing binding, Assets or revisions.
- Extent lifecycle: after adoption, change and clear Extent; assert definition ID, Profile ID, fingerprint and provenance remain byte-identical; clearing Extent does not clear Profile.
- Undo/Redo: undo/redo Extent revisions never changes the Spatial Reference binding or Profile.
- Isolation: adopting a Profile for Map A leaves Map B's binding, Profile ID, definition fingerprint and publication behavior byte-identical.
- Immutability: mutating a referenced definition is rejected by fingerprint validation; a shared definition is never modified to carry one Map's derived Profile.
- N4 tests fix no `Q`/`t`/`s`/`p` value; only test-local fixtures may install a Profile (plan.md §12).

### 20.4 N5 — Geographic angular ground-error policy (deferred)

**Decision.** N5 is **not applicable to V1** and is recorded as a **deferred decision**, not an omission. V1 supports only the LocalCartesian coordinate model with `world-unit`, `XY`, map-local origin and `WrapBehavior.None` (FOUNDATION-01A §2). No angular error rule, ground-distance conversion or CRS error model is introduced.

**Constraints.**
- No latitude/longitude accuracy claim, no metres-per-degree constant, no datum/ellipsoid error model may be added to V1 fixtures, validators or diagnostics.
- The LocalCartesian `world-unit` rules (§5.4 rule 3, §8) are **not** generalized into Geographic rules. They do not define what a degree means.
- A future request to consume a `Geographic` Spatial Reference must not be satisfied by reusing the LocalCartesian Profile token `decimal-fixed/<p>` as if it carried metric meaning.

**Gate that must be completed before Geographic is enabled (independent design).**
1. An angular precision profile declaring maximum ground error over a stated latitude/domain, not a fixed decimal-place count (ME-05-04 §5.1; P2-09-25 §5).
2. A declared geodesic measurement implementation with stated accuracy and `Unsupported`/`Indeterminate` fallbacks; raw angular Euclidean distance/area stays prohibited (ME-05-04 §7.2).
3. Valid domain, wrap/discontinuity and antimeridian handling rules (ME-05-04 §4.1).
4. A formal LocalCartesian→Geographic conversion workflow creating a new definition identity and new immutable Assets (ownership contract V1 §3 rule 6; ME-05-04 §4 rules 5–6).
5. Representative fixture evidence and product-owner sign-off for the angular policy, as a new design work package.

**Test requirements (N5).**
- No V1 test introduces angular, ground-error or CRS-error rules; built-in Map creation must still produce only the canonical LocalCartesian definition (existing `SpatialReferenceRulesTests` semantics).
- No equivalence test may map `world-unit` to degrees or metres; no test vector may assert a ground-distance error bound.
- The gate list above is recorded as a design-review checklist item for the future Geographic package.

### 20.5 N6 — Extent diagnostic and publication (closed)

**Decision.** V1 remains **Advisory-only**. An object whose content envelope lies entirely beyond one quantum of the declared extent (§5.5, §8.5) produces an application-layer advisory warning and nothing more. Publication proceeds; the object remains valid formal content and renders (§5.5). The warning is not a Domain rejection, is not persisted as formal Initial State history, and does not participate in Undo/Redo (ADR-003's independent warning dimension).

**Strict three-way separation.**

| Situation | Outcome | Layer |
|---|---|---|
| Formal object outside the declared Extent, coordinates within B4′ | **Valid and publishable**; renders; advisory warning when entirely beyond one quantum (§8.5); none for partial overlap or undeclared extent | Application-layer diagnostic only |
| Value violating B3 `System.Decimal` representability | **Rejected** on write (`CoreDomainDataException` on read; cannot occur through the gate) | Domain / representation — fail-closed |
| Coordinate beyond the B4′ capability bound | **Rejected** at the publication boundary (typed rejection; never a silent clamp); existing content untouched | Profile adoption / publication gate — fail-closed |

N6 does **not** weaken B3/B4′: those rejections are independent of any extent comparison and remain fail-closed (§20.2, §8.3). §7 option D (hard reject outside content) stays rejected; revisiting it requires a new product decision with evidence, not an N6 reopening. The exact rational classification and its "one quantum beyond" semantics (`s* > q`, r6/r7) are unchanged by N6.

**Test requirements (N6).**
- EXT-008/EXT-009, DIAG-1…12 and EXT-R7-01…04 remain the classification evidence; no expectation changes.
- A gate test must show an advisory warning raised while the object is still published and rendered, and that no revision/history row is written by the diagnostic.
- Negative tests must show B3 and B4′ rejections still fire with an undeclared or wide extent — i.e., the advisory path never substitutes for either gate.
- A shrink/clear test must confirm no object deletion, clipping or migration (§5.5).

### 20.6 r8 revision history and cross-reference closure

| Area | r7 | r8 (this revision) |
|---|---|---|
| N1 | Open item; "no limit" already implemented in §5.4 rule 4 / §7 option L | **CLOSED**: §5.4 rule 4 expanded; §7 option L confirmed; §9 status table; §11 invariant 9; §20.2 |
| N4 | Open item; §5.7 rule 3 said a project-default Profile needs justification; "per Map" not reconciled with shared-definition ownership | **CLOSED**: §5.7 new rule 4; full verification/option analysis and dependency impacts in §20.3; no ownership code/schema change |
| N5 | Open item "only relevant if non-LocalCartesian adopted" | **DEFERRED (V1 N/A)**: explicit gate recorded in §20.4; not forgotten |
| N6 | Open item; §7 option D "kept as future option"; D6 rationale deferred the call | **CLOSED (Advisory-only)**: §5.5 decision bullet, §7 option D, §9, §10 D6, §20.5 |
| §9 | Six open decisions | N1/N4/N5/N6 closed; only N2/N3 open; cross-reference list updated |
| §16.4/§16.5 | Status tables listing N1–N6 as unresolved | Refreshed to r8 status; historical r4–r7 "open" mentions preserved as review history |
| Math / fixtures | §8 exact rules, §8.6 fixtures, §13 vectors | **Unchanged** — r8 adds decisions and test requirements only |

**Open items after r8:** N2 and N3 numeric values (§9) plus the carried non-decision items of §19.4. Nothing in r8 authorizes WP-40-B1, a PR, a master merge, a schema change or any production code change.

## 21. r9 revision history — WP-DESIGN-EXTENT-R1-EMPTY-MAP-READOPTION-CLOSURE (P1-1 closure)

- Revision: **r9** (2026-11-30), branch `fix/extent-empty-map-readoption` (based on `design/extent-scene-contracts` at `d969854`), status **READY FOR INDEPENDENT REVIEW**.
- Closes: **P1-1** of the independent review report `docs/map-engine/WP-DESIGN-EXTENT-DECISIONS-01-R1-REVIEW.md` (CHANGES REQUESTED, 2026-11-30), per the product owner's **Plan B** decision: a Map without coordinate-bearing content may replace its current Spatial Reference Definition through explicit re-adoption.
- Mechanism (normative statement unchanged in intent, corrected in mechanism): adoption — first or repeated — goes through the **atomic empty-Map adoption operation** `MapSpatialReferenceService.AdoptDefinition` / `ICoreDomainDatabase.AdoptMapSpatialReference` (plan record `SpatialReferenceAdoptionPlan`). One transaction: re-read Map and current binding, validate candidate fingerprint and identity, enforce **coordinate-frame equivalence** (`SpatialReferenceRules.ValidateCoordinateFrameEquivalence`), enforce the **coordinate-bearing-content predicate** (no Map Object registration row, no revision member referencing a coordinate-bearing geometry Asset — retained non-active revisions after Undo still count, no Field Dataset row), insert the new immutable definition, update the binding, commit; any failure rolls back completely.
- Post-r9 code facts (superseding §2's pre-r9 binding phrasing): `ICoreDomainDatabase` exposes the new port operation; `SqliteCoreDomainDatabase` implements it with the in-transaction check sequence above; `BindMapSpatialReference`/`BindInitial` are unchanged in behavior and remain only the FOUNDATION-01A initial-configuration path (unbound Map, or built-in-default replacement by an already-registered definition; cannot replace a non-default binding); no schema change and no migration (`core_spatial_reference` insert and `core_map.spatial_reference_id` update are composed inside one transaction).
- Ownership contract V1 revised: header note, §3 rule 6, §7 (binding lifecycle supersedes the one-time/no-rebind rule), §8 acceptance tests, §9 implementation order — recorded there as revised 2026-11-30.
- Contract sections amended: header (r9), §3 dependency row, §5.7 rules 2/4 (mechanism + lifecycle + "creates/reuses" withdrawn), §9 N4 row and cross-reference check, §10 D2, §15 item 7, §16.4/§16.5 (status refresh + four new open items), §20.3 (verification answer 4, option table, dependency impacts, lifecycle rules 1/2/4/5, test requirements).
- Tests added: 21 Domain tests (`WorldView.Domain.Tests/Maps/MapSpatialReferenceAdoptionTests.cs`) and 8 real-SQLite integration tests (`WorldView.Infrastructure.Tests/Persistence/CoreDomain/MapSpatialReferenceAdoptionPersistenceTests.cs`, including real failure injection for insert-failure and binding-update-failure rollback with orphan checks); full regression 1308/1308 green on the work branch (Domain 410, Infrastructure 415, Application 190, Presentation 111, Desktop 182).
- Unchanged by r9: §8 numeric model, §8.5 classification, §8.6 fixtures, §13 vectors, §5.1–§5.6 extent rules, N1/N5/N6 decisions, `plan.md` (§10 #10 stays PENDING), WP-40-B1 (frozen), N2/N3 (open, no numeric value adopted).
- Out of r9 scope and registered as open items (§16.5): `BindInitial` frame-check residual (R1 P2-2 on the initial-configuration path), geometry-less Object registration blocking readoption (kept deliberately), `initial_placement` payload as potential coordinate-bearing content, and revision-asset-role semantics.
- Next gate: independent review must confirm P1-1 closed before N2/N3 Fixture Research starts (R1 §7 condition 3); this revision does not start it and adopts no fixture value.

## 22. r10 — N2/N3 product sign-off and formal contract synchronization

### 22.1 Accepted product decisions

N2 and N3 are **CLOSED** for V1. The authoritative product decision register and evidence are `docs/map-engine/research/extent-n2-n3/EXTENT-N2-N3-OPEN-DECISIONS.md` and `WP-DESIGN-EXTENT-N2-N3-SIGNOFF-01-REPORT.md`; this section promotes those accepted decisions into normative contract rules.

| Item | Normative V1 decision |
|---|---|
| Scale model | **L0 — no scale tiers.** No World/Region/Locality/Site profile table and no implicit default `s`. The author supplies `s` for each Map. |
| Extent's role | A declared valid Extent is required before Profile Adoption and is captured as immutable derivation provenance. Its magnitude does not derive `s`, `t`, `Q` or `p*`. |
| Feature-size / tolerance | `s` is a positive author-supplied `System.Decimal`; `t=s/2` must be exact, positive, representable as `System.Decimal`, and have normalized scale ≤27. |
| Quantization error | `Q=t/10=s/20`, derived exactly; Gate Q1 requires a representable `System.Decimal` value (normalized scale ≤28 and coefficient ≤`2^96−1`). No rounding, truncation or saturation. |
| Rounding / grid | `MidpointRounding.ToEven` only; `q=10^-p`; `e_q=q/2`; `p*=min{p≥0 : 2·Q·10^p≥1}` by exact integer arithmetic; token exactly `decimal-fixed/<p*>`; `p*≤28` (Gate Q2). |
| Extent capability coverage | Gate M: `t≥10·u·M`, `u=2^-53`, `M=max(|MinX|,|MinY|,|MaxX|,|MaxY|)`. Exact rational comparison; equality accepts; failure rejects adoption before definition insert/binding. |
| Content outside Extent | Extent is not a geometry legal domain. Outside content remains subject only to the independent per-coordinate B3/B4′ checks; the Gate M guarantee is not a containment rule. |

### 22.2 Evidence accepted

- Product sign-off corpus: 46 product fixtures; C# 46/46; independent Python derivation and cross-check 46/46 with zero disagreements; 23/23 real negative mutations detected; strict ASCII token probes and official fixture bytes unchanged.
- Research corpus: 71/71 research fixtures.
- Platform evidence: Windows Debug, Windows Release, macOS Debug and macOS Release all passed. The final reviewed sign-off evidence is run `46560692847` at head `1e046ead3af09187ef7d5c2325eab3f3fdb95499`; detailed artifact IDs and merge-preview evidence remain in the SIGNOFF-01 report and decision ledger.
- Evidence proves the derivation and policy rules. It does not claim that the production Profile Adoption service or decimal-exact geometry writer has been implemented.

### 22.3 Scope and implementation boundary

- This revision changes design authority only. It does not change the Domain model, database schema, migrations, production geometry writer, Asset format version or publication gate implementation.
- The existing immutable, Map-specific Spatial Reference definition ownership and empty-Map adoption/readoption lifecycle remain governed by Spatial Reference Ownership Contract V1 §3/§7 and this contract §5.7/§20.3/§21.
- The adoption operation must validate Extent validity and presence, exact `s→t→Q→p*` derivation, Gates Q1/Q2 and M, coordinate-frame equivalence, and the existing empty-Map content predicate within the authoritative transaction. Failure must leave the current binding and definitions unchanged.
- After a Profile is adopted, every published coordinate is independently checked under B3/B4′. The Extent capability-coverage gate does not make the Extent a coordinate domain and does not suppress outside-Extent content.
- WP-40-B1 remains frozen. Profile Adoption / decimal-exact geometry writing is a separate implementation package; this design synchronization does not authorize either package.

### 22.4 Changes from r9 to r10

| Area | r9 | r10 |
|---|---|---|
| N2 | Open; no author-input policy adopted | Closed: L0, author supplies `s`; exact `t=s/2`, `Q=s/20`; no scale tiers |
| N3 | Open; rounding and `p*` not adopted | Closed: nearest / ToEven, exact `p*`, `decimal-fixed/<p*>` |
| Extent adoption capability | No pre-adoption whole-Extent capability check | Gate M `t≥10·u·M`, exact, equality accepted, fail-closed |
| §5.7 / §8.3 | `t` relation and numeric choices unresolved | Exact author-input derivation, representability and adoption gates normative |
| Ownership contract | Profile values still described as fixture-pending | Updated to reference this accepted V1 policy; ownership and binding lifecycle unchanged |
| Scene companion | Referred to DESIGN-EXTENT r7 | Dependency reference advanced to r10; scene schema, vectors and behavior unchanged |
| Implementation | WP-40-B1 frozen | WP-40-B1 remains frozen; no production code/schema/migration changes |

**r10 status: READY FOR INDEPENDENT DESIGN REVIEW.** This is formal contract synchronization only; it is not implementation authorization.

## 23. R10-FIX-01 Profile Adoption gate and provenance schema amendment (2026-12-01)

This section is normative for production Profile Adoption and resolves RV-03/RV-04 from the independent R10 review. It supplements §§8.1, 8.3, 9, 10, 15 and 16. The companion Spatial Reference Ownership Contract V1 §§10–12 defines binding ownership and public-path restrictions; this section owns numeric and provenance semantics.

### 23.1 Profile-bearing definitions remain fail-closed

Until the complete validator and transaction gate in this section are implemented and independently accepted:

- Normal Map creation binds only the built-in LocalCartesian / XY / world-unit definition with no precision profile.
- Production `RegisterDefinition` and the public persistence operation `InsertSpatialReferenceDefinition` reject definitions with a non-null precision profile.
- `BindInitial` / `BindMapSpatialReference` are NULL-binding-only and reject profile-bearing target definitions, including when called directly through the persistence port.
- `AdoptDefinition` / `AdoptMapSpatialReference` reject every profile-bearing candidate. Generic profile presence, positivity, enum, unit and axis validation is insufficient. The SQLite committing transaction repeats the rejection independently.
- No other public operation may install a profile. Test-local fixtures may seed profiles only through an internal test-only helper against isolated test databases; no production persistence-port or runtime API exposes this bypass.
- A failed attempt inserts no candidate definition, changes no Map binding and leaves all existing fingerprints unchanged.

After implementation, the only production profile-installation path is the atomic Map-specific Profile Adoption operation. The Domain service performs early validation; the SQLite committing transaction re-reads the owning Map and active Extent revision/edges and invokes the same deterministic Domain validator against those persisted facts. It then re-enforces coordinate-frame equivalence, the empty-Map predicate and candidate identity uniqueness before inserting the new immutable definition and rebinding the Map. Direct calls to `InsertSpatialReferenceDefinition`, `BindMapSpatialReference` or `AdoptMapSpatialReference` cannot bypass these rules.

### 23.2 Canonical decimal text

Every System.Decimal value represented in adoption provenance or the DefinitionFingerprint payload uses a canonical decimal **JSON string**, never a JSON number. The same canonical value is used for SQLite invariant TEXT persistence.

Canonical decimal text is derived from the exact Decimal sign/coefficient/scale tuple and follows these rules:

1. invariant ASCII digits and optional leading minus only;
2. no leading plus, exponent notation, whitespace or digit separators;
3. no redundant leading integer zeros (except the single integer digit `0`);
4. no redundant trailing fractional zeros; omit the decimal point when the fractional part is empty;
5. negative zero canonicalizes to `"0"`;
6. no rounding or precision reduction occurs during canonicalization.

Examples: `1.2300` → `"1.23"`; `-0.000` → `"0"`; `100.000` → `"100"`. Parsing and re-encoding must round-trip the exact numeric value. JCS canonicalizes object keys and string structure only; it does not canonicalize profile decimals as JSON numbers.

### 23.3 Versioned provenance schema: `profile-adoption/v1`

The provenance JSON is one object with exactly the following shape. All keys shown are required; additional/unknown keys are rejected in V1. No key may be omitted or represented as null.

```json
{
  "schema": "profile-adoption/v1",
  "source": {
    "mapId": "<lowercase-guid-D>",
    "extentRevisionId": "<lowercase-guid-D>",
    "extent": {
      "minX": "<canonical-decimal>",
      "minY": "<canonical-decimal>",
      "maxX": "<canonical-decimal>",
      "maxY": "<canonical-decimal>"
    },
    "s": {
      "value": "<canonical-decimal>",
      "source": "user_input"
    }
  },
  "derivation": {
    "ruleId": "local-cartesian-l0/v1",
    "t": "<canonical-decimal>",
    "maximumAbsoluteQuantizationError": "<canonical-decimal>",
    "roundingMode": "ToEven",
    "decimalPlaces": 0,
    "numericRepresentation": "decimal-fixed/0"
  },
  "gateM": {
    "m": "<canonical-decimal>",
    "uNumerator": "1",
    "uDenominator": "9007199254740992",
    "multiplier": "10",
    "comparison": "greater_than_or_equal",
    "result": "accepted"
  }
}
```

The example's `decimalPlaces` and `numericRepresentation` are illustrative values; the actual integer `decimalPlaces` is the computed `p*` in [0,28], and `numericRepresentation` must equal exactly `decimal-fixed/<p*>`.

**Field semantics and closed vocabularies**

- `schema`: exact token `profile-adoption/v1`.
- `source.mapId`: the owning Map identity, lowercase canonical GUID D form.
- `source.extentRevisionId`: identity of the exact active Initial State revision from which the four edges were read, lowercase canonical GUID D form.
- `source.extent`: the exact active revision's four edges; each is a canonical decimal string and the rectangle must be valid/non-degenerate under §5.1.
- `source.s.value`: positive author-supplied `s`, canonical decimal string.
- `source.s.source`: V1 closed enum containing only `user_input`. Imported/derived/defaulted sources are not accepted by this V1 schema.
- `derivation.ruleId`: exact token `local-cartesian-l0/v1`.
- `derivation.t`: exact result of `s/2`; no rounding, truncation or correction.
- `derivation.maximumAbsoluteQuantizationError`: exact result of `t/10`; it must pass Gate Q1 representability before the profile can be adopted.
- `derivation.roundingMode`: exact token `ToEven`.
- `derivation.decimalPlaces`: JSON integer (not a string), equal to the exact computed `p*` in [0,28].
- `derivation.numericRepresentation`: exact token `decimal-fixed/<p*>`.
- `gateM.m`: `max(abs(minX), abs(minY), abs(maxX), abs(maxY))`, canonical decimal string.
- `gateM.uNumerator` / `uDenominator`: exact rational binary64 unit roundoff `1/2^53`, encoded as canonical positive base-10 integer strings; the values are fixed to `"1"` and `"9007199254740992"`.
- `gateM.multiplier`: exact integer multiplier `"10"`.
- `gateM.comparison`: exact token `greater_than_or_equal`.
- `gateM.result`: exact token `accepted`; rejected candidates never produce an adopted definition or persisted adoption provenance.

**Cross-field validation (all mandatory)**

1. All four Extent edges equal the exact values in the active revision identified by `extentRevisionId`; the Map ID equals the owner Map; the revision identity is re-read and compared inside the committing transaction.
2. The Extent is finite, non-degenerate and valid under §5.1. Extent edges are provenance/Gate M inputs, not a geometry legal domain.
3. `s` is positive. Recompute `t=s/2` exactly and require byte-equivalent canonical decimal output to `derivation.t`.
4. Recompute `Q=t/10` exactly and require byte-equivalent canonical decimal output to `derivation.maximumAbsoluteQuantizationError`; enforce Gate Q1 before computing/accepting `p*`. Lowercase `q` remains exclusively the grid quantum `10^-p*` and is derived from `decimalPlaces`, not stored as the profile error bound.
5. Recompute `p*` with the exact integer algorithm in §8.3 and require both `decimalPlaces` and `numericRepresentation` to match.
6. Require `ToEven` and the fixed `local-cartesian-l0/v1` rule; no other rounding or derivation rule is accepted.
7. Recompute `m` from the four Extent edges. Re-evaluate Gate M exactly as `t ≥ 10 × (1/2^53) × m` using integer/rational arithmetic; require the recorded operands and `accepted` result to match. No binary64 or rounded intermediate is allowed.
8. Reject duplicate JSON keys, missing keys, nulls, wrong JSON types, unknown keys, non-canonical GUIDs, non-canonical decimal strings, unrecognized enum values and any inconsistent cross-field values.
9. The provenance is immutable after adoption. Later Extent changes/clear and Undo/Redo never rewrite it.

### 23.4 DefinitionFingerprint payload requirements

- The fingerprint payload includes all three profile Decimal values as canonical decimal JSON strings and includes the complete validated `profile-adoption/v1` provenance object.
- The profile's three Decimal values and every decimal in provenance use the same canonical formatter as SQLite invariant TEXT persistence.
- JCS is applied to the surrounding JSON object and strings; no decimal-bearing field is represented as a JSON number.
- Any change to any profile decimal or any provenance decimal/string fact changes the fingerprint. Two distinct System.Decimal values that collapse to the same binary64 value must produce different canonical payloads and fingerprints; equivalent numeric lexemes such as `1.2300` and `1.23` must canonicalize to the same text and fingerprint.
- The adoption implementation must add collision and equivalent-lexeme vectors before the production gate can be enabled.

### 23.5 Required fail-closed tests

In addition to the existing §8/§9 numeric fixtures, the implementation package must prove:

- all public Domain and persistence-port paths reject before enablement: RegisterDefinition / InsertSpatialReferenceDefinition, RegisterDefinition + BindInitial / BindMapSpatialReference, direct BindInitial / BindMapSpatialReference, AdoptDefinition and direct AdoptMapSpatialReference;
- malformed provenance rejects for duplicate/missing/unknown keys, wrong types, nulls, invalid GUIDs, unsupported source enum, invalid decimal lexical forms and every cross-field mismatch;
- Extent revision identity or any of its four edges changing between validation and commit rejects atomically;
- a valid schema object with a stale revision, mismatched Map ID, mismatched `s/t/Q/p*` or `s/t/maximumAbsoluteQuantizationError/p*`, wrong Gate M operands or rejected Gate M result cannot be adopted;
- distinct Decimal values with equal binary64 conversions produce different fingerprints; equivalent decimal lexemes produce identical canonical strings and fingerprints;
- Domain and real-SQLite paths agree on every accept/reject case; direct calls to every public persistence-port method are included, and test fixture seeding is isolated behind a non-production helper.

The existing SIGNOFF-01 fixture/mutation/platform evidence remains inherited evidence; this amendment does not claim to rerun it.

### 23.6 Ownership boundary

This section owns the numeric derivation, exact canonical decimal representation, provenance schema and fingerprint requirements. The Spatial Reference Ownership Contract V1 owns which Domain operations may create/bind definitions, the NULL-only BindInitial precondition, coordinate-frame equivalence, the empty-Map predicate and transaction ownership. DESIGN-SCENE consumes the resulting profile/coordinate semantics by reference and defines no duplicate numeric authority.


## 24. R10-FIX-02 persistence-port enforcement amendment (2026-12-01)

This section is normative and supplements §23.1/§23.5 and Ownership V1 §§11–12. It closes RV2-01 from Independent Review 02.

1. **Registration is never an adoption path.** Production `RegisterDefinition` and `InsertSpatialReferenceDefinition` reject every candidate with a non-null precision profile, even after Profile Adoption is enabled. Profile-free definitions may be registered normally. The only operation allowed to insert a profile-bearing definition is the atomic `AdoptMapSpatialReference` transaction after it has run the complete r10 validator successfully.
2. **Initial binding is always profile-free and NULL-only.** `BindInitial` and `BindMapSpatialReference` accept only a Map whose persisted current `spatial_reference_id` is NULL and a persisted profile-free target definition. The transaction rejects an already-bound Map even when the requested definition ID equals the current ID. It rejects profile-bearing targets regardless of whether they were seeded by tests or inserted by any other route.
3. **Adoption is the only profile installation operation.** Before the r10 gate is enabled, Domain `AdoptDefinition` and persistence `AdoptMapSpatialReference` reject every profile-bearing candidate. After enablement, the SQLite transaction re-reads the owner Map, current binding and exact active Extent revision/edges; it invokes the same deterministic Domain validator with those transaction-read facts; then it independently re-enforces coordinate-frame equivalence, empty-Map predicate and candidate identity uniqueness before inserting the definition and changing the binding.
4. **No bypass through public ports.** The public `ICoreDomainDatabase` operations are not trusted substitutes for Domain services. Direct calls to `InsertSpatialReferenceDefinition`, `BindMapSpatialReference` or `AdoptMapSpatialReference` must have the same accept/reject result as the normal service path. The transaction must reject invalid input before any durable write, or roll back the entire operation.
5. **Test fixture exception.** Tests may seed profile-bearing records only through a test-assembly-internal helper against an isolated SQLite database. No fixture bypass is added to the production persistence interface or runtime application surface. Even fixture-seeded records cannot be bound through `BindMapSpatialReference`.
6. **Required direct-port tests.** Prove: (a) direct Insert rejects a profile-bearing definition; (b) direct Bind rejects both a NULL-bound Map with a profile-bearing target and every already-bound Map; (c) direct Adopt rejects profile-bearing candidates while disabled; (d) when enabled, direct Adopt rejects malformed provenance, stale active Extent revision, Gate M mismatch and frame/content mismatch before any durable change; (e) successful adoption writes the candidate and binding atomically; and (f) direct and service-mediated calls have identical outcomes.

The validator remains single-sourced in Domain. Persistence does not reimplement the numeric algorithm; it supplies transaction-read facts to the same pure validator and owns the commit-time recheck/atomicity boundary.
