# DESIGN-SCENE — Immutable SceneItem and Style Contract V0.1

- Version: 0.1 (revision r2, 2026-11-30 — rebaselined at merged master; **schema fix: Line/Polygon items now carry multi-part geometry** so the `multi_line_string`/`multi_polygon` families permitted by the first-slice descriptors are representable; decision records D4/D5 added in §13)
- Date: 2026-11-30 (r1: 2026-11-29)
- Status: READY FOR INDEPENDENT DESIGN REVIEW — decisions proposed, not yet implemented; implementation belongs to WP-40-B1
- Work package: DESIGN-EXTENT + DESIGN-SCENE (plan.md §10 execution queue, order #10)
- Baseline: master `be78741f29e7c46ddca1fdc1a19d4ea7b47bb08b` (PR #58 merged at `20d6c81`, head `4d36eea`); all §2 code facts re-verified at this SHA (post-review commits touched Desktop orchestration/input only, not Domain/Presentation)
- Depends on: PRA-01 Presentation Context & Immutable Scene Snapshot Contract V0.1; PRA-01 M1 Implementation Profile V1; Renderer Contract & Scene Model V0.1; PRODUCTION_RENDERER_ARCHITECTURE V0.2; Spatial Reference Ownership Contract V1; ME-05-04 V0.1; DESIGN-EXTENT contract V0.1
- Companion contract: [DESIGN-EXTENT-contract-v0.1.md](DESIGN-EXTENT-contract-v0.1.md) — Map Space, Map Extent, and the declared/undeclared extent state are defined there and only referenced here

## 1. Problem statement

The Presentation scene model is the M1 blank scene: `SceneItem` has exactly one subclass (`BlankBackgroundItem`), one layer (`scene.layer.background.v1`), and the production renderer clears a neutral background. WP-30C's viewport interaction is accepted, but it was exercised through a transient Desktop demo fixture — not through formal map content. The missing piece between "camera works" and "map content is visible" is a **minimal, immutable, renderer-neutral scene schema** that WP-40-B1 can populate from real Domain state.

This contract defines that schema for the first content slice only: **Point, Line, Polygon** — with stable identity, domain provenance, map-space coordinate constraints, bounds, layer/order, style, invalid-item handling, and rebuild rules.

## 2. Existing code facts (re-verified at master `be78741`)

1. `WorldView.Presentation/Scene/SceneItems.cs`: abstract `record SceneItem` with stable `ItemId`; sole subclass `BlankBackgroundItem` (neutral background token `builtin-neutral-background/v1`).
2. `SceneLayers.cs`: `SceneLayer` (LayerId + assembler-assigned explicit `Order` + privately owned `ImmutableArray<SceneItem>`); `SceneLayerDescriptor` (assembly input, no order); `SceneLayerIds.Background`.
3. `SceneSnapshot.cs`: fingerprint + immutable `PresentationContext` + publisher-assigned monotonic `SnapshotVersion` + `SceneAssemblerVersion` + privately owned layer array + diagnostics. Explicitly documents: no Avalonia/Skia resources, no DB handles, no map bounds/extent.
4. `SceneAssembler.cs`: fail-closed whole-rejection assembly; required blank-scene result + explicit optional layers; ordering authority is the assembler (background = 0, optional layers enumerated in request order); version-gated by `PresentationAssemblerVersions.BlankScene` (= 1) and `PresentationResultSchemas`.
5. `PresentationContext`: MapId/BranchId/RootHistoryId/HistoricalTime/WorldStateRevision(NotEvaluated)/Projection(NotConfigured)/StyleToken/FontToken/ViewportGeneration/SceneAssemblerVersion + deterministic fingerprint.
6. `WorldView.Desktop/Rendering/MapSceneRenderer.cs`: stateless Skia renderer; formal snapshots draw the neutral background only; the demo fixture bypasses snapshots entirely and is drawn through the same camera transform.
7. `ViewportDemoScene.cs`: Desktop-internal, deterministic, never persisted; uses `Avalonia.Point` and fixed extent constants (`MinX…MaxY`) with `FitCamera` — **legitimate at the Desktop layer, forbidden in the Presentation contract**.
8. `ViewportTransform.cs` (Desktop, internal): `ViewportCamera(CenterX, CenterY, Zoom)` world/logical-pixel transform; DPI applied only at the Skia boundary; non-finite rejection.
9. Domain sources for projection (WP-40-B1 inputs): `InitialObjectRecord` (ObjectIdentityId + membership/placement canonical JSON payloads), Geometry Component manifests (`GeometryComponentId`, family, asset hashes), verified Asset bytes with envelope facts (unit `world-unit`, axis `XY`/`YX`, finite `double` positions), required-roles-only projection (POI→`location`, River→`centerline`, Landmass→`extent`), and the active Initial State revision resolved through the cursor.

## 3. Dependency contracts

| Contract | What it fixes |
|---|---|
| PRA-01 §4.2 | Scene content may be renderer-neutral draw descriptions with stable provenance; must never contain Avalonia/Skia types, DB handles, ViewModels, or backend resources. |
| PRA-01 §4.3 | Explicit stable ordering; equal context inputs produce identical logical scene ordering and stable IDs; worker completion order must not influence order. |
| PRA-01 §5 | Fail-closed assembly; a rejected assembly produces no partial snapshot; optionality must be explicit. |
| Renderer Contract §4.1 | Typed coordinate wrappers (`DomainPoint`/`MapPoint`/`ViewportPoint`/`DevicePoint`, `MapEnvelope`); no implicit interchange. |
| Renderer Contract §4.2 | Every render item: stable ID, kind, optional ObjectId/GeometryComponentId refs, layer/order key, declared coordinate space, bounds in that space, content fingerprint; presentation-only items carry an explicit provenance category; render item ID ≠ domain Object ID. |
| Renderer Contract §4.4 | Batches are optimization boundaries (PRA-05), not semantic groups — out of scope here. |
| DESIGN-EXTENT V0.1 | Map Extent is a per-revision Initial State fact (declared/undeclared); Scene Bounds ≠ Map Extent; default framing consumes the extent read projection. |
| ADR-003 | Content state is command-driven single-line playback; the scene is a projection of resolved state. |

## 4. Design principles

1. **Derived, never authoritative.** SceneItems are presentation projections of resolved Domain state. They are never persisted, never written back, and never treated as formal geometry.
2. **Renderer-neutral.** The Presentation assembly declares *what* to draw; the Desktop renderer decides *how* (Skia). No `Avalonia.Point`, `SKPath`, `SKPaint`, or any platform type enters the scene contract. The demo fixture's use of `Avalonia.Point` stays Desktop-internal and never migrates upward.
3. **Fail-closed assembly.** Item-level corruption rejects the projection subsystem result (PRA-01 §5.2/§5.4); there is no silent skip-and-continue in V1 (§9).
4. **Deterministic identity and ordering.** Same context + same revision inputs ⇒ byte-identical logical scene (IDs, order, bounds), independent of worker completion order.
5. **Minimal schema, versioned evolution.** Three item kinds, one style record, bounds; scene-schema growth bumps assembler/schema versions rather than mutating v1 semantics.

## 5. Scene schema

### 5.1 SceneItem identity (task item 1)

`ItemId` remains the single stable identity carried by every item. For content items it is a **deterministic composite string** derived from provenance, so identical domain inputs yield identical IDs without a registry:

```
scene.item.<kind>.<schema-version>/<mapId:D>/<objectIdentityId:D>/<geometryComponentId:D>
```

- Content items are 1:1 with (Object, Geometry Component) projections; an object with several components produces several items, each with its own ID. This holds **regardless of part count** (r2): a `multi_polygon` or `multi_line_string` component is still exactly one item — multiplicity lives inside the item's geometry payload, not in extra items.
- Presentation-only items (background, future overlays) keep explicit hand-assigned constant IDs with the existing `scene.item.*.v1` form.
- The item ID is **not** a domain Object ID and must never be written back (Renderer Contract §4.2).

### 5.2 Item types (task items 2, 6)

```csharp
public sealed record ScenePointItem  : SceneItem   // single position + marker style (point family)
public sealed record SceneLineItem   : SceneItem   // one or more polylines (line_string / multi_line_string)
public sealed record ScenePolygonItem: SceneItem   // one or more polygons, each exterior ring + optional holes (polygon / multi_polygon)
// BlankBackgroundItem unchanged — the background authority stays single (M1 Profile §5.1)
```

Geometry expressions (renderer-neutral, Presentation-owned value types):

```csharp
public readonly record struct ScenePoint(double X, double Y);          // map-space
public sealed class ScenePolyline     { ImmutableArray<ScenePoint> Vertices; }   // ≥ 2, order preserved
public sealed class ScenePolygonRings { ImmutableArray<SceneRing> Rings; }       // [0]=exterior, rest=holes
public sealed class SceneRing         { ImmutableArray<ScenePoint> Vertices; }   // ≥ 3 distinct; closure implicit — renderer closes the ring; no repeated closing vertex is stored
```

**Multiplicity (r2 — schema fix).** The first-slice descriptors permit the `multi_*` families (river: `multi_line_string`; landmass: `multi_polygon`), so line and polygon items carry a **part array** with ≥ 1 element:

```
SceneLineItem.Parts    : ImmutableArray<ScenePolyline>      // ≥ 1; line_string ⇒ exactly the one polyline
ScenePolygonItem.Polygons : ImmutableArray<ScenePolygonRings>  // ≥ 1; polygon ⇒ exactly the one ring group
```

- A `multi_*` Asset body maps 1:1 onto the part array **in canonical envelope body order** — the body array is business-ordered and its order is preserved by canonicalization (FOUNDATION-01C CLOSURE-02), so the projection performs no sorting and the part order is as authored.
- `ScenePointItem` stays single-position: the only first-slice point role is POI `location`, whose permitted family is `point` (single). A `multi_point` component cannot satisfy any first-slice required role and never reaches projection in V1.
- Per-part minima are validated exactly like single-part minima (§5.9); an empty part array is invalid.

- Coordinates are **map-space doubles** (`ScenePoint`), converted from domain values at projection time. Per ME-05-04 §3 the domain→map step is the **identity** in V1: the Map's bound reference is LocalCartesian/XY/`world-unit`, so no geographic projection is configured or required (`ProjectionDefinition.NotConfigured` remains the honest context state per M1 Profile §3.3); a future configured projection changes this step, not the scene schema. The typed wrapper keeps the typed-space discipline (Renderer Contract §4.1) without introducing a second numeric interpretation.
- All coordinate values must be finite; NaN/±∞ reject the item (§9).
- Curves: out of scope for the first slice. A `curve`-family component is projected only if it was flattened by a declared, versioned derivation; otherwise the projection subsystem rejects (no silent linearization — ME-05-04 §6).
- Polygon validity (self-intersection, ring orientation, hole containment) is **not** re-checked at scene level: scene geometry is a projection of already gate-validated formal content; re-validation would duplicate Domain authority.

### 5.3 Provenance (task item 3)

```csharp
public sealed record SceneItemSource(
    Guid ObjectIdentityId,
    Guid GeometryComponentId,
    Guid MapId,
    Guid RevisionId,          // active Initial State revision the projection resolved
    string ObjectTypeKey);    // point_of_interest | river | landmass (V1)
```

- Carried by every content item; `null` for presentation-only items, which instead declare an explicit presentation-only provenance category when such items are introduced (Renderer Contract §4.2).
- `RevisionId` (not a wall clock) is the freshness token: a cursor move or new revision produces a new context/assembly input and therefore a rebuilt scene (§8).

### 5.4 Coordinate constraints (task item 4)

- Declared space: **map space** under the Map's bound Spatial Reference (`world-unit`/`XY` in V1). The scene snapshot does not restate unit/axis; the context + revision provenance pin the interpretation (immutability by snapshot identity, not by copied metadata).
- The renderer consumes map-space coordinates only through the existing camera transform; it never interprets them as pixels or applies its own unit logic.

### 5.5 Bounds (task item 5)

```csharp
public readonly record struct SceneBounds(double MinX, double MinY, double MaxX, double MaxY)
{
    public bool IsEmpty { get; }   // min > max sentinel for "no content"
}
```

- **Per-item bounds** computed at projection time (marker radius included for points; union over all parts/polygons of the item, r2) in the same declared space — satisfies Renderer Contract §4.2 and gives PRA-03 its future broad-phase input without recomputation.
- **Snapshot-level bounds** = union of all item bounds across all layers, computed by the assembler and exposed on `SceneSnapshot`.
- **Scene Bounds ≠ Map Extent** (DESIGN-EXTENT §4.3): bounds are content-derived and may exceed a declared extent; an undeclared extent yields bounds from content alone; bounds are never persisted nor fed back into Domain.
- Empty scene ⇒ `SceneBounds.IsEmpty` (§7); never a fabricated zero-rect with real meaning.

### 5.6 Immutability (task item 7)

- All item/geometry/style types are sealed records/classes with privately owned `ImmutableArray` fields (the established `SceneLayer` ownership pattern — interface-read-only is insufficient, M1 Profile §5.3).
- No mutable collections, no callbacks, no backend resources, no session/ViewModel references.
- Geometry arrays are built once at projection; no incremental mutation path exists.

### 5.7 Layers and draw order (task item 8)

- Layer ownership stays with the existing `SceneLayerDescriptor` → assembler mechanism; the assembler remains the sole ordering authority (PRA-01 §4.3).
- Built-in content layer vocabulary (added; background unchanged):

```
scene.layer.map.geometry.v1     // all content items of this contract
```

- One content layer in V1. Within it, draw order is **deterministic and content-meaningful**, assigned at projection: polygons first, then lines, then points — each group ordered by `ObjectIdentityId` ordinal, then `GeometryComponentId` ordinal. This is a presentation convention (painters' algorithm baseline: areas under lines under markers), not a domain layer fact; the future workspace layer panel (Phase 7) will own user-visible layer semantics and must not be conflated with this draw-order grouping.
- Per-item explicit order keys are avoided in V1: the deterministic sort *is* the order; PRA-05 batching will consume (layer, kind, style-compatibility) without changing logical order.

### 5.8 Style (task items 9–10)

```csharp
public readonly record struct SceneColor(byte R, byte G, byte B, byte A);   // sRGB byte tuple — renderer-neutral

public sealed record SceneStyle
{
    public SceneColor? FillColor;        // polygon fill; null = no fill
    public SceneColor? StrokeColor;      // line stroke / polygon outline / marker ring
    public double StrokeWidth;           // map-space units, > 0, required when StrokeColor set
    public double MarkerRadius;          // point marker radius, map-space units, > 0 (points only)
}
```

- **Association:** each content item carries its own immutable `SceneStyle` **value** (record equality; copies are safe and cheap). No style registry, no style IDs, no shared-mutable style graph in V1 — a per-item value is the minimal association that satisfies "Style 与 SceneItem 关联" without inventing a style subsystem. A future style-sheet contract can replace values with references via a schema bump.
- **Units:** dimensions are map-space units, so symbols scale with zoom (consistent with the accepted demo rendering and map-rendering convention). Constant-screen-size symbol sizing is deferred (PRA-04/08 territory).
- **Defaults:** the projection subsystem assigns the built-in neutral style baseline (extending `PresentationTokens.BuiltinNeutralStyle/v1` semantics with a documented v1 content palette) when no per-object style exists. There is no Domain style authority yet; colors are presentation decisions, not world facts.
- `SceneColor` byte-tuple is chosen over string tokens for per-item values (tokens remain appropriate for singleton descriptions like the background) — deterministic, cheap, and unambiguous; backend maps it to `SKColor` at the boundary.

### 5.9 Invalid items (task item 11)

A scene item is invalid when: non-finite coordinates; an empty part array or vertex counts below the §5.2 minima (per part); style violations (`StrokeWidth`/`MarkerRadius` ≤ 0 or non-finite); provenance referencing a revision other than the one being projected.

Handling: **the projection subsystem result fails as a whole** (PRA-01 `PresentationResultStatus` failure with diagnostic identifying the offending object/component); the assembler then rejects; the previously published snapshot stays live; no partial scene, no silent skip, no "best effort" rendering of corrupt items.

Rationale: scene content is a projection of Domain-validated, gate-proven formal data. An invalid item therefore indicates a projection bug or a Domain/projection version skew — both are defects to surface, not noise to tolerate. (Domain-side data damage is already caught earlier by fail-closed revision reads.) Per-item degradation policies can be revisited with evidence after WP-40-B1; recorded as deferred, not decided.

## 6. Snapshot integration

### 6.1 Assembly inputs and versions

- New required subsystem result kind: content projection (`PresentationSubsystems` gains e.g. `scene.content`; new `PresentationResultSchemas.ContentScene = 1`).
- `PresentationAssemblerVersions` gains a content-scene assembler version (v2); the blank-scene assembler/version remains for empty workspaces. Context factory versions follow the existing token discipline.
- The assembler validates the content result against the context fingerprint (same mechanism as today) and composes layers: background (0) + content layer (1); explicit optional layers keep enumerating after.

### 6.2 Snapshot-level bounds and diagnostics

- `SceneSnapshot` gains `SceneBounds Bounds` (assembler-computed union; `IsEmpty` for blank scenes) and the existing `SceneSnapshotDiagnostics` gains content counts. Both are derived at assembly; neither enters the context fingerprint.
- **Contract-revision note (r2):** adding `Bounds` revises the current implementation documentation of `SceneSnapshot` ("no map bounds/extent") and aligns it with the Renderer Contract V0.1 §4.3 conceptual shape, which already includes `SceneBounds Bounds` on the snapshot. The distinction that makes this safe: Scene Bounds are **content-derived** (union of item bounds), never a restatement or write-back of Map Extent (companion §4.3); the M1 Profile §5.1 invariant "no fabricated bounds for the blank scene" is preserved by the `IsEmpty` sentinel — an empty scene fabricates nothing.
- Everything else about the snapshot (ownership, atomic publication, version monotonicity) is unchanged — this contract adds content, not a new publication mechanism.

## 7. Empty vs non-empty scenes (task item 13)

- Empty (no content items): schema-identical snapshot — background layer only, `Bounds.IsEmpty`, zero content diagnostics. It is a *complete* snapshot subject to all publication guarantees (M1 Profile §5.3), not a special case.
- Non-empty: background + content layer(s); renderer draws background then content; no assumption that a non-empty scene has any particular minimum content.
- The demo fixture (`ViewportDemoScene`) is **never** converted into scene items and never enters Presentation; it remains a Desktop-internal acceptance fixture scheduled for retirement once WP-40-B1 real-content acceptance exists.

## 8. Scene rebuild and version-change rules (task items 12, 14)

1. **Rebuild triggers** (content identity inputs): active-revision change (append, undo, redo, redo-branch selection), Map/Branch/time semantic change (context fingerprint), assembler/style-token version change. Camera pan/zoom/resize/DPI never rebuild the scene — only the transform changes (ME-05-04 §9; WP-30C).
2. **Freshness token:** `SceneItemSource.RevisionId` + context fingerprint; a rebuild supersedes the previous snapshot through the existing atomic publication (one frame = one complete snapshot).
3. **Schema evolution:** any change to item/style/bounds semantics bumps the result schema and assembler versions together; older assemblers reject newer results and vice versa (fail-closed compatibility, PRA-01 §5.2). No in-place semantic mutation of v1.
4. **No caching contract in V1:** PRA-05 will layer chunk/LOD caches on top of stable item IDs + bounds; nothing here pre-implements chunks, LOD, or batching (plan.md Phase 6 constraints).

## 9. Error handling

| Condition | Outcome |
|---|---|
| Projection input revision unreadable/fingerprint mismatch | projection subsystem fails; assembler rejects; previous snapshot stays published |
| Invalid item (§5.9 conditions) | whole-projection failure with object/component diagnostic; no partial scene |
| `curve`-family component without declared flattening derivation | projection failure (no silent linearization) |
| Undeclared extent during default framing | framing falls back to content bounds → neutral default camera; not an error (DESIGN-EXTENT §5.2) |
| Renderer receives empty scene | draws background only — normal path |
| Assembler version/schema mismatch | typed rejection (existing behavior) |

## 10. Test scenarios

| ID | Scenario | Expected |
|---|---|---|
| SCN-001 | Project a POI/River/Landmass set from an active revision | one item per (object, component); IDs deterministic across two assemblies of identical inputs |
| SCN-002 | Same inputs, shuffled member iteration order | identical scene ordering (deterministic sort proof) |
| SCN-003 | Point marker bounds / line bounds / polygon (with hole) bounds | per-item bounds correct in map space; snapshot bounds = union |
| SCN-004 | Empty revision (blank map) | background-only snapshot; `Bounds.IsEmpty`; renderer draws background |
| SCN-005 | Object with multi-component geometry | N items, shared `ObjectIdentityId`, distinct `GeometryComponentId`, distinct ItemIds |
| SCN-006 | Non-finite coordinate injected at projection input | whole-projection failure; diagnostic names object/component; no snapshot published |
| SCN-007 | Polygon ring with < 3 distinct vertices | projection failure |
| SCN-008 | Line with 1 vertex | projection failure |
| SCN-009 | Style violation (≤ 0 width/radius) | projection failure |
| SCN-010 | Undo moves cursor to parent revision | rebuilt scene reflects parent content; freshness token changes; atomic replacement (no mixed frame) |
| SCN-011 | Snapshot immutability probe | mutation attempts on exposed collections fail/are impossible; retained snapshot unaffected by next assembly |
| SCN-012 | No platform types leak | Presentation scene types reference no Avalonia/Skia namespaces (architecture test) |
| SCN-013 | Demo fixture isolation | `ViewportDemoScene` unreferenced from Presentation assembly |
| SCN-014 | Declared vs undeclared extent framing | declared extent drives default camera; undeclared falls back to content bounds/neutral camera; Scene Bounds never equal written-back extent |
| SCN-015 | Schema/assembler version mismatch | typed rejection, no partial snapshot |
| SCN-016 | River component with `multi_line_string` body (N parts) | exactly one `SceneLineItem` with N parts in canonical body order; bounds = union over parts |
| SCN-017 | Landmass component with `multi_polygon` body (holes included) | exactly one `ScenePolygonItem` with N ring groups; per-group exterior/holes intact; bounds = union |
| SCN-018 | Same multi-part input, parts reordered in the Asset body | part order follows the (new) canonical body order — reordered body is different formal content and yields correspondingly reordered parts; reordering is never silently normalized at scene level |

## 11. Non-goals

- No text/labels, no symbols/decorations, no raster/Field tiles, no selection/highlight/interaction-feedback items (PRA-03/04/07/08).
- No curves/Bézier projection (deferred until a declared flattening derivation exists).
- No chunking, LOD, batching, caches (PRA-05); no spatial index/hit-testing (PRA-03).
- No style sheets, per-layer visibility, opacity/blend modes, or user-facing layer semantics (Phase 7 workspace panel).
- No scene persistence, no scene-as-export format (Phase 11 exports from stable snapshots, defined later).
- No changes to the publication/coordinator machinery (WP-30B/PRA-01 semantics stand).

## 12. Downstream implementation dependencies

1. **WP-40-B1** implements this schema: Presentation value types (§5), projection subsystem from the active revision read path (Domain → scene, using `InitialObjectRecord` membership/placement payloads + verified Asset geometry), assembler extension (§6.1), renderer content path in `MapSceneRenderer` (map-space → camera transform → Skia), plus SCN-001…015 evidence and Windows/macOS runs.
2. **PRA-03** consumes per-item bounds and stable IDs for spatial indexing/hit-testing; hit-test results must map back through `SceneItemSource` to domain identities.
3. **PRA-04** consumes item layer/order for label pass integration.
4. **PRA-05** consumes (layer, kind, style) grouping keys and bounds for batching/chunks; logical order remains authoritative.
5. **DESIGN-EXTENT** supplies declared/undeclared extent for default framing (§5.5/§9); the two contracts share the definitions in DESIGN-EXTENT §4 and this contract's §5.5.
6. **Sequencing dependency (r2):** real formal content can only exist once a precision profile is adopted (the `FirstSliceGeometryInsertionGate` fails closed until then), so WP-40-B1 depends on the extent contract's implementation package **and** the N2–N4 adoption (companion §15 item 5), not on this contract alone.

## 13. Task design decision records (D4, D5)

The work-package task statement requires decision records D1–D6. D1, D2, D3 and D6 are recorded in the companion extent contract §10; this section records the two scene-side decisions in the required shape.

### D4 — At what granularity is the Scene derived (Map / Revision / other)?

- **Problem & impact:** the derivation granularity decides both correctness (a frame mixing two revisions is a defect) and cost (rebuilding per camera move would be wasted work; caching across revisions would be stale).
- **Options:** (A) one persistent per-Map scene cache; (B) rebuild every frame; (C) derive per **resolved active revision + context fingerprint**, publish atomically, never rebuild on camera change.
- **Recommendation:** **C** (§8): rebuild triggers are exactly the content-identity inputs — active-revision change (append, undo, redo, redo-branch selection), Map/Branch/time semantic context change, assembler/style-token version change. The freshness token is `SceneItemSource.RevisionId` + context fingerprint.
- **Rationale:** the scene is a projection of resolved state, so the revision resolution *is* its identity (ADR-003: command-driven playback, scene = projection of resolved state); camera/viewport changes are pure transform state (Renderer Contract §6.3; verified in WP-30C) and must not rebuild; a per-Map persistent cache would need its own invalidation authority — PRA-01's context fingerprint already provides it.
- **Impact:** no persistence; no change to the PRA-01 publication machinery (§6 adds a subsystem result kind and assembler version only); PRA-05 later layers chunk/LOD caches on top of stable ItemIds + bounds without changing logical order (§8.4).
- **Acceptance:** SCN-010 (undo rebuild), SCN-011 (immutability), SCN-015 (version mismatch), plus the existing PRA-01 atomic publication tests; camera non-rebuild is already proven by the WP-30C transform tests and re-proven by SCN-014's framing path.

### D5 — How are geographic and local coordinates isolated?

- **Problem & impact:** a fictional world must never be silently given Earth longitude/latitude semantics (geometry baseline §4; ME-05-04 §2.1); conversely, real-geography maps must not get planar formulas applied to angular coordinates (ME-05-04 §7.2).
- **Options:** (A) one global coordinate interpretation (lat/lon everywhere); (B) typed coordinate spaces + immutable Spatial Reference binding, V1 LocalCartesian only.
- **Recommendation:** **B** (§5.2, §5.4): the four-space typed pipeline (Domain / Map / Viewport / Device — Renderer Contract §4.1, ME-05-04 §3); the scene declares map space and does not restate unit/axis — interpretation is pinned by the snapshot's context + revision provenance; the domain→map step is the identity in V1 because the bound reference is LocalCartesian/XY/`world-unit`; `Geographic`/`Projected` references are out of V1 — adopting one requires the formal conversion workflow (ownership contract §3 rule 6) and the angular ground-error policy (companion N5) before any scene consumption.
- **Rationale:** isolation by binding beats isolation by copied metadata — the immutable definition cannot drift from the coordinates that cite it; `NotConfigured` projection stays honest (M1 Profile §3.3) because the identity transform is not a geographic projection; scene-level re-validation of axis/unit would duplicate Domain authority.
- **Impact:** Presentation references no platform or geo types (SCN-012 architecture test); the renderer consumes map-space coordinates only through the camera transform; measurement/measurement-model questions stay in ME-05-04 §7, out of the scene contract entirely.
- **Acceptance:** SCN-012 (no platform-type leak), SCN-014 (declared/undeclared framing), CRS-001/002/013 on the Domain side.
