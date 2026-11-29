# DESIGN-SCENE — Immutable SceneItem and Style Contract V0.1

- Version: 0.1 (revision **r3**, 2026-11-30 — revised per the independent design review of r2: SCN-R3-01…05, dispositions in §14.1)
- Date: 2026-11-30 (r1 2026-11-29; r2 2026-11-30)
- Status: READY FOR INDEPENDENT DESIGN REVIEW (resubmitted after r3) — decisions proposed, not yet implemented; implementation belongs to WP-40-B1
- Work package: DESIGN-EXTENT + DESIGN-SCENE (plan.md §10 execution queue, order #10)
- Baseline: master `be78741f29e7c46ddca1fdc1a19d4ea7b47bb08b` (PR #58 merged at `20d6c81`, head `4d36eea`); r2 is committed at `c15fac2` on `design/extent-scene-contracts`. All §2 code facts were re-verified at this SHA for r3.
- Depends on: PRA-01 Presentation Context & Immutable Scene Snapshot Contract V0.1; PRA-01 M1 Implementation Profile V1; Renderer Contract & Scene Model V0.1; PRODUCTION_RENDERER_ARCHITECTURE V0.2; Spatial Reference Ownership Contract V1; ME-05-04 V0.1; FOUNDATION-01 time-zero contract V1.0; DESIGN-EXTENT contract V0.1 (r3)
- Companion contract: [DESIGN-EXTENT-contract-v0.1.md](DESIGN-EXTENT-contract-v0.1.md) — Map Space, Map Extent, the declared/undeclared extent state and the numeric model of precision are defined there and only referenced here

## 1. Problem statement

The Presentation scene model is the M1 blank scene: `SceneItem` has exactly one subclass (`BlankBackgroundItem`), one layer (`scene.layer.background.v1`), and the production renderer clears a neutral background. WP-30C's viewport interaction is accepted, but it was exercised through a transient Desktop demo fixture — not through formal map content. The missing piece between "camera works" and "map content is visible" is a **minimal, immutable, renderer-neutral scene schema** that WP-40-B1 can populate from real Domain state.

This contract defines that schema for the first content slice only: **Point, Line, Polygon** — with stable identity, content fingerprint, domain provenance, map-space coordinate constraints, two kinds of bounds, layer/order, style, invalid-item handling, the separation of scene content identity from viewport state, and rebuild rules.

## 2. Existing code facts (re-verified at master `be78741`)

1. `WorldView.Presentation/Scene/SceneItems.cs`: `abstract record SceneItem` with a get-only `ItemId` and a validating protected constructor; sole subclass `BlankBackgroundItem` (neutral background token `builtin-neutral-background/v1`) with a get-only property.
2. `SceneLayers.cs`: `SceneLayer` — `sealed class`, get-only `LayerId`/`Order`, a **private** `ImmutableArray<SceneItem>` field exposed as `IReadOnlyList<SceneItem>`, constructed by copying the input with `ToImmutableArray()`. `SceneLayerDescriptor` (assembly input, no order) uses the same pattern. `SceneLayerIds.Background`.
3. `SceneSnapshot.cs`: fingerprint + immutable `PresentationContext` + publisher-assigned monotonic `SnapshotVersion` + `SceneAssemblerVersion` + privately owned layer array + diagnostics. Explicitly documents: no Avalonia/Skia resources, no DB handles, no map bounds/extent.
4. `SceneAssembler.cs`: fail-closed whole-rejection assembly; a required result must match the expected **ContextFingerprint exactly**, be `Completed`, carry a supported schema version and the expected subsystem name; the same for every explicitly optional layer. Version-gated by `PresentationAssemblerVersions.BlankScene` (= 1) and `PresentationResultSchemas`.
5. `PresentationContext`: MapId / BranchId / RootHistoryId / HistoricalTime / WorldStateRevision / Projection / StyleToken / FontToken / ViewportGeneration / SceneAssemblerVersion. **The canonical serialization (`PresentationContextCanonicalizer`, schema 1) includes `ViewportGeneration`, so the ContextFingerprint changes on every viewport-generation advance.** `SemanticIdentity` (MapId + BranchId + RootHistoryId + HistoricalTime) already excludes viewport and style inputs. `WorldStateRevision.Evaluated(RevisionIdentity)` exists but is reserved ("M1 不得构造本状态"); M1 uses `NotEvaluated`.
6. **Viewport changes do not request scenes today.** `MapViewportBinding.OnViewportChanged` (size/DPI) and `SetCamera` advance `ViewportGeneration` only; the published snapshot stays and each frame captures (snapshot reference, camera scalars, current generation) separately in `ViewportFrameInput`. The binding documents this as contract R1-P2-02 and requires that future viewport-dependent content add an explicit dependency-based refresh path rather than unconditional requests. Tests: `R1P2_02_RepeatedViewportNotifications_DoNotGenerateRequests`, `R1P2_02_InitialRequestBeforeBind_GenerationAdvanceIsNotSceneInvalidation`.
7. `WorldView.Desktop/Rendering/MapSceneRenderer.cs`: stateless Skia renderer; formal snapshots draw the neutral background only; the demo fixture bypasses snapshots and is drawn through the same camera transform. **The demo path converts world coordinates to `float` before the canvas matrix** (binary32 quantization in map space).
8. `ViewportDemoScene.cs`: Desktop-internal, deterministic, never persisted; uses `Avalonia.Point` and fixed extent constants with `FitCamera` — legitimate at the Desktop layer, forbidden in the Presentation contract.
9. `ViewportTransform.cs` (Desktop, internal): `ViewportCamera(CenterX, CenterY, Zoom)` binary64 world/logical-pixel transform; DPI applied only at the Skia boundary; non-finite rejection.
10. Domain sources for projection (WP-40-B1 inputs): `InitialObjectRecord` (ObjectIdentityId + membership/placement canonical JSON payloads), Geometry Component manifests (`GeometryComponentId`, family, asset hashes), verified Asset bytes with envelope facts (unit `world-unit`, axis `XY`/`YX`), required-roles-only projection (POI → `location`, River → `centerline`, Landmass → `extent`), and the active Initial State revision resolved through the cursor by `MapInitialStateService.ReadActiveState` — a fail-closed, fingerprint-verified read that returns a stable revision identity.
11. Geometry envelope numbers are validated as finite values via `GetDouble()`; no quantization or decimal-place rule is applied yet (companion contract §8).
12. Time zero is `HistoricalTime.Epoch`; a null time input resolves to it.

## 3. Dependency contracts

| Contract | What it fixes |
|---|---|
| PRA-01 §2.3, §2.4 | `ViewportGeneration` is a context field and participates in the ContextFingerprint; it advances when viewport-dependent inputs change. |
| PRA-01 §3.2 | Every subsystem output is stamped with the ContextFingerprint of the request that produced it and is never relabelled. |
| PRA-01 §4.2 | Scene content may be renderer-neutral draw descriptions with stable provenance; it must never contain Avalonia/Skia types, DB handles, ViewModels or backend resources. |
| PRA-01 §4.3 | Explicit stable ordering; equal context inputs produce identical logical scene ordering and stable IDs; worker completion order must not influence order. |
| PRA-01 §5, §6.4 | Fail-closed assembly (fingerprint match, completeness, schema); a rejected assembly produces no partial snapshot; a reader captures one snapshot reference and may keep using it while a newer one is prepared. |
| M1 Profile §3.2 | `WorldStateRevision.Evaluated` is reserved for an authoritative read model; content that requires evaluated state must not be emitted while `NotEvaluated`. |
| M1 Profile §3.5, §6.4 | Viewport generation is process-local state; a semantic context switch clears or replaces the whole snapshot atomically. |
| Renderer Contract §4.1 | Typed coordinate wrappers (`DomainPoint`/`MapPoint`/`ViewportPoint`/`DevicePoint`, `MapEnvelope`); no implicit interchange. |
| Renderer Contract §4.2 | Every render item: stable ID, kind, optional ObjectId/GeometryComponentId refs, layer/order key, declared coordinate space, bounds in that space, **a content fingerprint sufficient for cache invalidation**; presentation-only items carry an explicit provenance category; a render item ID is not a domain Object ID. |
| Renderer Contract §5.3, §6.3 | Tolerances are named per space and purpose; camera changes do not rebuild projected geometry but may invalidate screen-space products. |
| Renderer Contract §4.4 | Batches are optimization boundaries (PRA-05), not semantic groups. |
| DESIGN-EXTENT V0.1 r3 | Map Extent is complete state per revision (declared / undeclared); scene bounds ≠ Map Extent; the numeric model (quantum, rounding error, decimal → binary64 conversion error, render approximation error) is defined there in §8. |
| ADR-003 | Content state is command-driven single-line playback; the scene is a projection of resolved state. |

## 4. Design principles

1. **Derived, never authoritative.** SceneItems are presentation projections of resolved Domain state. They are never persisted, never written back and never treated as formal geometry.
2. **Renderer-neutral.** The Presentation assembly declares *what* to draw; the Desktop renderer decides *how* (Skia). No `Avalonia.Point`, `SKPath`, `SKPaint` or any platform type enters the scene contract. The demo fixture's use of `Avalonia.Point` stays Desktop-internal.
3. **Immutable by ownership and by construction.** No public fields, no settable properties, no exposed mutable builder, no exposed `ImmutableArray<T>` default hazard (M1 Profile §5.3; the `SceneLayer` pattern).
4. **Fail-closed assembly.** Item-level corruption rejects the projection result; there is no silent skip-and-continue in V1 (§5.9).
5. **Deterministic identity, ordering and content fingerprint.** Same revision inputs ⇒ identical IDs, order, bounds and content fingerprints, independent of worker completion order.
6. **Content identity is separate from viewport state.** What the scene contains is determined by the resolved revision and the semantic/presentation context — never by the camera, viewport size or DPI (§6.2).
7. **Minimal schema, versioned evolution.** Three item kinds, one style record, two bounds, one content fingerprint; growth bumps assembler/schema versions rather than mutating v1 semantics.

## 5. Scene schema

### 5.1 SceneItem identity

`ItemId` remains the single stable identity carried by every item. For content items it is a **deterministic composite string** derived from provenance, so identical domain inputs yield identical IDs without a registry:

```
scene.item.<kind>.<schema-version>/<mapId:D>/<objectIdentityId:D>/<geometryComponentId:D>
```

- Content items are 1:1 with (Object, Geometry Component) projections; an object with several components produces several items, each with its own ID. This holds **regardless of part count**: a `multi_polygon` or `multi_line_string` component is still exactly one item — multiplicity lives inside the item's geometry payload.
- Presentation-only items (the background, future overlays) keep explicit hand-assigned constant IDs with the existing `scene.item.*.v1` form.
- The item ID is **not** a domain Object ID and is never written back (Renderer Contract §4.2). It is not a content fingerprint (§5.6).

### 5.2 Item types and geometry expressions (r3 — SCN-R3-03)

All types below follow the ownership pattern already used by `SceneItem` and `SceneLayer`: sealed, get-only properties, constructor validation, collections held privately and exposed read-only. **No public fields and no `set`/`init` accessors.**

```csharp
// Value types — immutable by construction.
public readonly record struct ScenePoint(double X, double Y);        // map space; finiteness is enforced by the owning container
public readonly record struct SceneColor(byte R, byte G, byte B, byte A);   // sRGB byte tuple, renderer-neutral

// Geometry containers — the SceneLayer ownership pattern.
public sealed class SceneRing
{
    private readonly ImmutableArray<ScenePoint> _vertices;
    public IReadOnlyList<ScenePoint> Vertices => _vertices;          // ≥ 3 distinct vertices; closure implicit
    public SceneRing(IEnumerable<ScenePoint> vertices) { /* copy via ToImmutableArray(); validate count/finiteness/distinctness */ }
}

public sealed class ScenePolyline
{
    private readonly ImmutableArray<ScenePoint> _vertices;
    public IReadOnlyList<ScenePoint> Vertices => _vertices;          // ≥ 2 vertices; order preserved
    public ScenePolyline(IEnumerable<ScenePoint> vertices) { /* copy; validate */ }
}

public sealed class ScenePolygonRings
{
    private readonly ImmutableArray<SceneRing> _rings;
    public IReadOnlyList<SceneRing> Rings => _rings;                 // [0] = exterior, rest = holes
    public ScenePolygonRings(IEnumerable<SceneRing> rings) { /* copy; validate ≥ 1 and no null element */ }
}

// Style — value semantics, validated at construction.
public sealed record SceneStyle
{
    public SceneColor? FillColor { get; }        // polygons: null = no fill
    public SceneColor? StrokeColor { get; }      // lines / polygon outlines / marker rings: null = no stroke
    public double StrokeWidth { get; }           // map-space units; > 0 iff StrokeColor is set, otherwise 0
    public double MarkerRadius { get; }          // map-space units; > 0 for point items, otherwise 0
    public SceneStyle(SceneColor? fillColor, SceneColor? strokeColor, double strokeWidth, double markerRadius) { /* validate */ }
}

// Items — records deriving from the existing abstract record SceneItem (ItemId { get; }).
public abstract record SceneContentItem : SceneItem
{
    public SceneItemSource Source { get; }               // §5.3
    public SceneContentFingerprint ContentFingerprint { get; }   // §5.6
    public SceneStyle Style { get; }                     // §5.7
    public SceneBounds GeometryBounds { get; }           // §5.5
    public SceneBounds RenderBounds { get; }             // §5.5
    /* protected constructor: validates every argument, computes bounds and the content fingerprint once */
}

public sealed record ScenePointItem   : SceneContentItem { public ScenePoint Position { get; } }                       // point
public sealed record SceneLineItem    : SceneContentItem { public IReadOnlyList<ScenePolyline> Parts { get; } }        // ≥ 1
public sealed record ScenePolygonItem : SceneContentItem { public IReadOnlyList<ScenePolygonRings> Polygons { get; } } // ≥ 1
// BlankBackgroundItem unchanged — the background authority stays single (M1 Profile §5.1); it gains a ContentFingerprint (§5.6).
```

**Ownership rules.**

- Collections are always held in a **private** `ImmutableArray<T>` field assigned from `ToImmutableArray()` in a validating constructor and exposed only as `IReadOnlyList<T>`. The caller's buffer is never retained, so later caller mutation cannot reach the item, and a `default(ImmutableArray<T>)` (whose underlying array is null) can never leak.
- There is no positional or public constructor on `SceneBounds`; its only sources are validated factories (§5.5). Geometry containers and items have no writable surface at all: a different shape, style or bound is a different item.
- Equality: `ScenePoint`, `SceneColor` and `SceneStyle` have value equality. Items and geometry containers are compared by identity (`ItemId`) and content (`ContentFingerprint`), never by record equality over collection properties.
- No callbacks, no backend resources, no session/ViewModel references, no incremental mutation path.

**Geometry semantics (unchanged from r2).**

- A `multi_*` Asset body maps 1:1 onto the part collection **in canonical envelope body order** (business-ordered; preserved by canonicalization — FOUNDATION-01C CLOSURE-02); the projection performs no sorting.
- `ScenePointItem` stays single-position: the only first-slice point role is POI `location`, whose permitted family is `point`.
- Rings store no repeated closing vertex — the renderer closes the ring.
- Per-part minima (≥ 2 vertices per polyline, ≥ 3 distinct vertices per ring, ≥ 1 part) are validated at construction; an empty part collection is invalid.

### 5.3 Provenance

```csharp
public sealed record SceneItemSource
{
    public Guid MapId { get; }
    public Guid ObjectIdentityId { get; }
    public Guid GeometryComponentId { get; }
    public Guid RevisionId { get; }           // the active Initial State revision that was projected
    public string ObjectTypeKey { get; }      // point_of_interest | river | landmass (V1)
    public SceneItemSource(Guid mapId, Guid objectIdentityId, Guid geometryComponentId, Guid revisionId, string objectTypeKey) { /* validate non-empty */ }
}
```

- Carried by every content item. Presentation-only items carry no `SceneItemSource` and instead declare an explicit presentation-only provenance category when such items are introduced (Renderer Contract §4.2).
- `RevisionId` is provenance for hit-test → Domain mapping and an assembly consistency check (§6.2). It is a **freshness/lineage token, not a content fingerprint** and not the scene identity.

### 5.4 Coordinate constraints and numeric conversion

- Coordinates are **map-space binary64** values (`ScenePoint`). Per ME-05-04 §3 the Domain → Map step is the **identity** in V1 (the Map's bound reference is LocalCartesian / XY / `world-unit`; `ProjectionDefinition.NotConfigured` remains the honest context state per M1 Profile §3.3). A future configured projection changes this step, not the scene schema.
- Stored coordinates are canonical decimals; the scene obtains them by a **correctly rounded** parse of that text. The resulting conversion error `e_c`, its bound and its place in the error budget are defined in the companion contract §8.2–§8.4; the scene adds no rounding, snapping or normalization of its own (the single encoding rule of §5.6 is not a coordinate change).
- All coordinate values must be finite; NaN / ±∞ reject the item (§5.9).
- Declared space: **map space** under the Map's bound Spatial Reference. The snapshot does not restate unit/axis; the context and revision provenance pin the interpretation.
- The renderer consumes map-space coordinates only through the camera transform and converts to the backend numeric format **in logical-pixel space, after the transform** (companion contract §8.2, quantity 4). The demo renderer's "cast world coordinates to `float` first" is diagnostic-only and is not a precedent.
- Curves are out of scope for the first slice: a `curve`-family component is projected only if it was flattened by a declared, versioned derivation; otherwise the projection rejects (no silent linearization — ME-05-04 §6).
- Polygon validity (self-intersection, ring orientation, hole containment) is **not** re-checked at scene level: scene geometry is a projection of already gate-validated formal content.

### 5.5 Bounds: GeometryBounds and RenderBounds (r3 — SCN-R3-02, SCN-R3-05)

**The type.**

```csharp
public readonly record struct SceneBounds
{
    public static SceneBounds Empty => default;     // the unique Empty; equals default(SceneBounds)
    public bool HasContent { get; }                 // false ⇔ Empty
    public double MinX { get; }
    public double MinY { get; }
    public double MaxX { get; }
    public double MaxY { get; }
    public bool IsEmpty => !HasContent;

    private SceneBounds(bool hasContent, double minX, double minY, double maxX, double maxY) { /* assign */ }

    public static SceneBounds FromCorners(double minX, double minY, double maxX, double maxY);  // rejects non-finite or inverted input
    public static SceneBounds FromPoints(IReadOnlyList<ScenePoint> points);                     // ≥ 1 finite point
    public SceneBounds Expand(double margin);                 // margin ≥ 0 and finite; outward-rounded; Empty stays Empty
    public static SceneBounds Union(SceneBounds a, SceneBounds b);   // Empty is the identity element
}
```

- **Unique Empty.** `Empty` is the single representation of "no bounds". `default(SceneBounds)` equals `Empty`: an uninitialized value can never masquerade as content at the origin.
- **Validity.** A value is valid iff it is `Empty`, or `HasContent` with four finite values and `MinX ≤ MaxX`, `MinY ≤ MaxY`. Degenerate boxes (a point; an axis-aligned line) are valid non-empty bounds. Because the constructor is private and every factory validates, **every constructible value is valid**.
- **Union never throws.** `Union(Empty, x) = x`; folding over zero items yields `Empty`. Presentation-only items contribute `Empty`.

**Two kinds of bounds per content item.**

| Kind | Definition | Depends on | Depends on style |
|---|---|---|---|
| `GeometryBounds` (GB) | exact min/max of the item's coordinate content over all parts / polygons / rings | coordinates only | no |
| `RenderBounds` (RB) | the area the item's ink can cover: `GB.Expand(m)` with the item's ink margin `m` | coordinates + style | yes |

| Item kind | `GeometryBounds` | Ink margin `m` (map units) |
|---|---|---|
| Point | degenerate box at `Position` | `MarkerRadius`, plus `StrokeWidth / 2` when the marker ring is stroked |
| Line | min/max over all parts' vertices | `StrokeWidth / 2` when stroked; `0` when not stroked |
| Polygon | min/max over all polygons' rings' vertices | `StrokeWidth / 2` when outlined; `0` for a fill-only polygon |
| Multi-part | union over all parts | as the kind |
| Presentation-only (background) | `Empty` | — |

Rules:

- `RB ⊇ GB` always. `Expand` rounds outward (`double.BitDecrement(min − m)`, `double.BitIncrement(max + m)`), so the containment holds exactly after binary64 rounding.
- Both bounds are in **map space** and zoom-independent, because V1 dimensions are map-space units. (Constant-screen-size symbols would introduce a viewport-dependent third kind; deferred to PRA-04/08.)
- **V1 stroke contract:** round joins and round caps, so stroke ink never exceeds the half-width offset of its geometry. Any future stroke style whose ink exceeds that offset (miter joins, halos) must extend the `RenderBounds` rule in the same schema version.
- Invalid input to any bounds factory (non-finite or inverted corners, an empty point list) is a projection failure (§5.9); no NaN or infinity can be present in a bounds value.

**Which bounds each consumer uses.**

| Consumer | Bounds | Why |
|---|---|---|
| PRA-03 viewport culling | `RenderBounds` | ink must be visible even when the geometry itself is off-screen |
| PRA-03 pointer hit / pick broad phase | `RenderBounds` | users click what they see |
| PRA-03 snap, geometry and measurement queries | `GeometryBounds` | the targets are formal coordinates, not ink |
| Fit-to-content framing | snapshot `RenderBounds` (§6.3), then a margin | markers and strokes are not clipped |
| Status-bar "content bounds" | snapshot `GeometryBounds` | formal content extent |
| Extent advisory diagnostic | none of these — the application layer computes the object's own content envelope from the formal coordinates (companion contract §5.5) | not a scene concern |

Both bounds are exposed on every item without recomputation; a PRA-03 index entry stores both and selects per query type.

**Scene bounds are never Map Extent** (companion contract §4.3): they are content-derived, may exceed a declared extent, are never persisted and are never fed back into Domain.

### 5.6 ContentFingerprint (r3 — SCN-R3-01)

Every formal content item carries a **content fingerprint**: a SHA-256 digest over a canonical, versioned encoding of exactly the item's renderable content.

```csharp
public readonly record struct SceneContentFingerprint;   // 32-byte SHA-256 value; lowercase hex form for diagnostics
```

**Input — schema `scene.item-content/1`:**

```
[u8]      kind tag: 1 = point, 2 = line, 3 = polygon, 16 = presentation-only background
[u32 LE]  schema version (1)
[geom]    point:   x, y
          line:    part count; per part: vertex count; per vertex: x, y
          polygon: polygon count; per polygon: ring count; per ring: vertex count; per vertex: x, y
          background: UTF-8 bytes of the background token
[style]   fill flag (+ RGBA bytes); stroke flag (+ RGBA bytes); stroke width; marker radius
→ SHA-256
```

- Every coordinate is encoded as its **IEEE-754 binary64 bit pattern** (8 bytes, little-endian), never as text, so the digest cannot differ across platforms, cultures or runtimes.
- `ItemId`, `MapId`, `ObjectIdentityId`, `GeometryComponentId`, `RevisionId`, layer/order and bounds are **excluded**: they are identity, provenance, placement or derived data, not content.
- The style section covers every field of `SceneStyle`, so any style change that affects rendering changes the fingerprint.
- **Negative zero** is mapped to positive zero by the encoder before hashing. This is an encoding rule, not a coordinate change (`−0.0 == 0.0`), and exists so that equal content always yields an equal digest. NaN and infinity never reach the encoder (§5.9).

**Determinism requirements.**

1. Equal content ⇒ equal fingerprint on Windows and macOS, Debug and Release, on any thread, in any input enumeration order.
2. Any change to a vertex, a part order, a ring order or a style field changes the fingerprint.
3. Moving the same content to another layer/order key, or to another revision, leaves the fingerprint unchanged.

**What it is not.** It does not replace `ItemId` (identity), `RevisionId` (lineage/freshness of the whole snapshot) or the Domain Asset content hash (which covers whole Asset bytes including envelope metadata). Two Assets that differ only in envelope metadata but carry the same geometry body project to items with the same `ContentFingerprint` — correct, because their renderable content is the same.

**Computation boundary.** Computed once, at projection time, by the projection subsystem from the item's own immutable content — the single place where content is created. It is never recomputed by the renderer and never persisted.

**Consumers.** PRA-05 backend-resource caches keyed by (kind, `ContentFingerprint`); snapshot-to-snapshot diffing (an item whose `ItemId` **and** `ContentFingerprint` are unchanged keeps its derived resources); diagnostics. It takes no part in publication decisions, which use the context fingerprint and the request sequence.

`BlankBackgroundItem` carries a `ContentFingerprint` too, computed over its token, so that every `SceneItem` exposes one uniformly.

### 5.7 Style

- **Association:** each content item carries its own immutable `SceneStyle` **value** (§5.2). No style registry, style IDs or shared-mutable style graph in V1. A future style-sheet contract can replace values with references via a schema bump.
- **Units:** dimensions are map-space units, so symbols scale with zoom. Constant-screen-size sizing is deferred (PRA-04/08).
- **Defaults:** the projection subsystem assigns the built-in neutral style baseline (extending `PresentationTokens.BuiltinNeutralStyle/v1` semantics with a documented v1 content palette). There is no Domain style authority; colors are presentation decisions, not world facts.
- `SceneColor` is a byte tuple rather than a string token: deterministic and unambiguous for per-item values; the backend maps it to `SKColor` at the boundary.

### 5.8 Layers and draw order

- Layer ownership stays with the existing `SceneLayerDescriptor` → assembler mechanism; the assembler remains the sole ordering authority (PRA-01 §4.3).
- Built-in content layer vocabulary (added; background unchanged): `scene.layer.map.geometry.v1`.
- One content layer in V1. Within it, draw order is **deterministic and content-meaningful**, assigned at projection: polygons first, then lines, then points — each group ordered by `ObjectIdentityId` ordinal, then `GeometryComponentId` ordinal. This is a presentation convention (areas under lines under markers), not a domain layer fact; the future workspace layer panel (Phase 7) owns user-visible layer semantics.
- No per-item order keys in V1: the deterministic sort *is* the order; PRA-05 batching consumes (layer, kind, style-compatibility) without changing logical order.

### 5.9 Invalid items

A scene item is invalid when: a coordinate is non-finite; a part collection is empty or a vertex count is below the §5.2 minima; a style value violates its rule (`StrokeWidth`/`MarkerRadius` non-finite, ≤ 0 where required, or set without its color); a bounds factory rejects its input; provenance references a revision other than the one being projected.

Handling: **the projection subsystem result fails as a whole** (`PresentationResultStatus.Failed` with a diagnostic naming the offending object/component); the assembler then rejects; the previously published snapshot stays live; no partial scene, no silent skip.

Rationale: scene content is a projection of Domain-validated, gate-proven formal data. An invalid item therefore indicates a projection bug or a Domain/projection version skew — defects to surface, not noise to tolerate. Per-item degradation may be revisited with evidence after WP-40-B1; recorded as deferred, not decided.

## 6. Snapshot integration

### 6.1 Assembly inputs and versions

- New required subsystem result kind: content projection (`PresentationSubsystems` gains `scene.content`; `PresentationResultSchemas.ContentScene = 1`).
- `PresentationAssemblerVersions` gains a content-scene assembler version (v2); the blank-scene assembler/version (v1) remains for `NotEvaluated` contexts. Context factory versions follow the existing token discipline.
- A content-scene assembly requires two results — the blank-scene result (background) and the content projection result. Each must match the expected ContextFingerprint exactly, be `Completed` and carry a supported schema version (existing PRA-01 §5.2 rule, unchanged), **and** satisfy the content-identity checks of §6.2. Layers compose as background (0) + content layer (1); explicit optional layers keep enumerating after.

### 6.2 Scene content identity and viewport isolation (r3 — SCN-R3-04)

**Fact.** `ViewportGeneration` participates in the **ContextFingerprint** today (§2 item 5) and continues to do so: the ContextFingerprint is the frame-level request identity of PRA-01. It does **not** participate in scene content identity.

**SceneContentIdentity** is a new derived value of `PresentationContext`: a SHA-256 digest over a canonical serialization (`scene-content-identity/1`) of every context field **except** `ViewportGeneration` — MapId, BranchId, RootHistoryId, HistoricalTime, WorldStateRevision, Projection, StyleToken, FontToken, SceneAssemblerVersion.

**Binding to the revision.** The time-zero content projection requires an evaluated state: the Application supplies `WorldStateRevision = Evaluated("map-initial-state-revision:{revision-id:D}")`, where the revision is the active Initial State revision from the authoritative read (`ReadActiveState`). With `NotEvaluated`, a content-scene assembly is **rejected** — a required input may never be read as an empty success (PRA-01 §5.3; M1 Profile §3.2 rule 5). The projection is defined for time zero only: a context whose `HistoricalTime` is not `HistoricalTime.Epoch` yields an `Unsupported` projection result and no content snapshot.

**Rules.**

| Rule | Statement |
|---|---|
| **S1 — request** | A scene request is issued iff the desired `SceneContentIdentity` differs from that of the published snapshot or the latest in-flight request. Viewport-only changes — pan, zoom, resize, DPI, visible region — advance `ViewportGeneration` and **never** issue a scene request. This states as a contract what `MapViewportBinding` already implements (R1-P2-02). |
| **S2 — stamp** | The content projection result carries (a) the ContextFingerprint of the request that produced it — the unchanged PRA-01 §3.2 envelope, never relabelled — and (b) the `SceneContentIdentity` and the revision identity it was computed for. Every item's `SceneItemSource.RevisionId` equals that revision. |
| **S3 — assemble** | The assembler accepts the content result iff its ContextFingerprint equals the expected one (existing rule) **and** its `SceneContentIdentity` and revision identity equal the expected ones. A mismatch of either rejects the whole assembly. |
| **S4 — frame** | A frame is one captured snapshot reference plus the frame's own camera/viewport scalars and `ViewportGeneration`. The frame's generation may be newer than the snapshot's context generation; this is not a mixed frame, because viewport-independent content is by construction independent of the generation. This is how `ViewportFrameInput` already works. |
| **S5 — future viewport-dependent content** | When a subsystem's output depends on viewport inputs (labels, LOD, screen-space tessellation — PRA-04/05), a generation change must issue a request for **that subsystem**, while the content projection result is reused, never recomputed, keyed by `SceneContentIdentity`. Reusing a result across different ContextFingerprints refines PRA-01 §5.2 and needs its own amendment in that package. This contract fixes only the key and the prohibition. |

No PRA-01 invariant is lowered: one frame still consumes exactly one complete snapshot whose parts were produced for one ContextFingerprint; the refinement is that *whether a new snapshot is needed at all* is decided by content identity.

### 6.3 Snapshot-level bounds and diagnostics

- `SceneSnapshot` gains two assembler-computed bounds: `GeometryBounds` (fold of `Union` over every content item's `GeometryBounds` across all layers) and `RenderBounds` (same over `RenderBounds`). Presentation-only items contribute `Empty`; an empty scene yields `Empty` for both. `SceneSnapshotDiagnostics` gains content-item counts. None of these enter any fingerprint.
- **Contract-revision note:** this revises the current implementation comment of `SceneSnapshot` ("no map bounds/extent") and aligns it with the Renderer Contract V0.1 §4.3 conceptual shape. It is safe because both bounds are content-derived — never a restatement of Map Extent (companion contract §4.3) — and because the M1 Profile §5.1 invariant "no fabricated bounds for the blank scene" is preserved by `Empty`.
- Everything else about the snapshot (ownership, atomic publication, version monotonicity) is unchanged.

## 7. Empty vs non-empty scenes

- Empty (no content items): schema-identical snapshot — background layer only, both bounds `Empty`, zero content counts. It is a *complete* snapshot subject to all publication guarantees (M1 Profile §5.3), not a special case.
- Non-empty: background + content layer; the renderer draws background then content; no assumption about any minimum content.
- The demo fixture (`ViewportDemoScene`) is **never** converted into scene items and never enters Presentation; it remains a Desktop-internal acceptance fixture scheduled for retirement once WP-40-B1 real-content acceptance exists.

## 8. Scene rebuild and version-change rules

**Definition.** A *scene rebuild* is running the content projection (Domain state → items) and assembling a new snapshot.

1. **Rebuild triggers — content identity only.** Active-revision change (append, undo, redo, redo-branch selection); Map / Branch / HistoricalTime semantic change; style-token, font-token, projection-state or assembler-version change. Each changes `SceneContentIdentity`.
2. **Never triggers.** Pan, zoom, resize, DPI change, visible-region change, pointer movement. These change the frame's camera/viewport scalars only (rule S1).
3. **Freshness.** A rebuild supersedes the previous snapshot through the existing atomic publication (one frame = one complete snapshot); a late result for an older `SceneContentIdentity` is rejected at assembly (rule S3) and by latest-request-wins.
4. **Schema evolution.** Any change to item, style, bounds or fingerprint semantics bumps the result schema and the assembler version together; older assemblers reject newer results and vice versa (PRA-01 §5.2). No in-place semantic mutation of v1.
5. **No caching contract in V1.** PRA-05 will layer chunk/LOD caches on top of stable item IDs, content fingerprints and bounds; nothing here pre-implements chunks, LOD or batching.

## 9. Error handling

| Condition | Outcome |
|---|---|
| Projection input revision unreadable / fingerprint mismatch | the Domain read fails closed before projection; no request is issued for that state |
| Invalid item (§5.9) | whole-projection failure with an object/component diagnostic; no partial scene |
| `curve`-family component without a declared flattening derivation | projection failure (no silent linearization) |
| `HistoricalTime` ≠ time zero | projection result `Unsupported`; no content snapshot published |
| `NotEvaluated` with the content assembler version | assembly rejected (required input cannot be empty) |
| Content result whose `SceneContentIdentity` or revision identity differs from the expected | assembly rejected; the previous snapshot stays published |
| Viewport-only change | no request, no rebuild, no error; the next frame carries the new generation and camera |
| Undeclared extent during default framing | framing falls back to scene `RenderBounds` → neutral default camera; not an error (companion contract §5.2) |
| Bounds factory rejects input | projection failure (as an invalid item) |
| Renderer receives an empty scene | draws background only — normal path |
| Assembler version / schema mismatch | typed rejection (existing behavior) |

## 10. Test scenarios (acceptance matrix)

| ID | Scenario | Setup | Expected |
|---|---|---|---|
| SCN-001 | Projection of a first-slice set | POI / River / Landmass members of an active revision | one item per (object, component); IDs deterministic across two assemblies of identical inputs |
| SCN-002 | Enumeration-order independence | same inputs, shuffled member iteration order | identical scene ordering and identical content fingerprints |
| SCN-003 | Bounds of the three kinds | point, line, polygon with a hole | `GeometryBounds` exact; `RenderBounds` = GB expanded by the kind's ink margin; snapshot bounds = unions |
| SCN-004 | Empty revision | blank map | background-only snapshot; both snapshot bounds `Empty`; renderer draws background |
| SCN-005 | Multi-component object | one object with several geometry components | N items, shared `ObjectIdentityId`, distinct `GeometryComponentId`, distinct ItemIds |
| SCN-006 | Non-finite coordinate | NaN/∞ injected at projection input | whole-projection failure; diagnostic names object/component; no snapshot published |
| SCN-007 | Short ring | polygon ring with < 3 distinct vertices | projection failure |
| SCN-008 | Short line | line with 1 vertex | projection failure |
| SCN-009 | Style violation | ≤ 0 or non-finite width/radius | projection failure |
| SCN-010 | Undo | cursor moved to the parent revision | rebuilt scene reflects parent content; `SceneContentIdentity` changes; atomic replacement |
| SCN-011 | Snapshot immutability | mutation attempts on exposed collections | they fail or are impossible; a retained snapshot is unaffected by the next assembly |
| SCN-012 | No platform types leak | architecture test over Presentation scene types | no Avalonia/Skia namespace referenced |
| SCN-013 | Demo fixture isolation | dependency scan of the Presentation assembly | `ViewportDemoScene` unreferenced |
| SCN-014 | Declared vs undeclared extent framing | extent declared; extent undeclared | declared drives the default camera; undeclared falls back to `RenderBounds` / neutral camera; scene bounds are never written back as extent |
| SCN-015 | Schema / assembler version mismatch | result or context with an unsupported version | typed rejection, no partial snapshot |
| SCN-016 | Multi-line river | `multi_line_string` body with N parts | exactly one `SceneLineItem` with N parts in canonical body order; bounds = union over parts |
| SCN-017 | Multi-polygon landmass | `multi_polygon` body with holes | exactly one `ScenePolygonItem` with N ring groups; per-group exterior/holes intact; bounds = union |
| SCN-018 | Part order | same multi-part input with parts reordered in the Asset body | part order follows the new canonical body order; reordering is never normalized at scene level |
| **SCN-019** | ContentFingerprint determinism | same content projected twice with shuffled inputs, on Windows and macOS | equal fingerprints; pinned vectors |
| **SCN-020** | ContentFingerprint sensitivity | one vertex, part order, ring order, fill, stroke color or stroke width changed | the fingerprint changes |
| **SCN-021** | ContentFingerprint is not ItemId or RevisionId | two items with different ItemIds but identical geometry + style; one item across two revisions with unchanged geometry | equal fingerprints in the first case; unchanged fingerprint with a changed `RevisionId` in the second |
| **SCN-022** | Fingerprint input encoding | −0.0 vs +0.0 | equal fingerprints; NaN/∞ rejected before encoding |
| **SCN-023** | Bounds kinds with strokes | point with ring, stroked line, outlined polygon, fill-only polygon | GB ignores style; RB = GB ⊕ margin; `RB ⊇ GB` holds exactly |
| **SCN-024** | Multi-part and degenerate bounds | multi-line / multi-polygon union; point; axis-aligned line | union over parts; degenerate boxes valid and non-empty |
| **SCN-025** | Empty and default | `default(SceneBounds)`, `Union(Empty, x)`, background-only snapshot, presentation-only items | `default == Empty`; union identity; snapshot bounds `Empty`; no exception |
| **SCN-026** | Invalid bounds input | non-finite corners, inverted corners, empty point list | factory rejection → projection failure; no invalid value in any snapshot |
| **SCN-027** | Pan does not rebuild | drag-pan the viewport | content projection invocation count unchanged; published snapshot reference and item fingerprints unchanged; frame carries the new camera and generation |
| **SCN-028** | Zoom does not rebuild | wheel zoom at several anchors | as SCN-027 |
| **SCN-029** | Resize does not rebuild | logical size change | as SCN-027 (extends `R1P2_02_RepeatedViewportNotifications_DoNotGenerateRequests`) |
| **SCN-030** | DPI change does not rebuild | render-scaling change | as SCN-027 |
| **SCN-031** | Revision change rebuilds | append / undo / redo | projection invoked again; new `SceneContentIdentity`; atomic replacement, no mixed frame |
| **SCN-032** | Semantic context change rebuilds | Branch, HistoricalTime, style token, assembler version each changed | new `SceneContentIdentity` each time |
| **SCN-033** | Identity composition pinned | same context with a different `ViewportGeneration` | `ContextFingerprint` differs; `SceneContentIdentity` is identical |
| **SCN-034** | Stale content result | a content result for revision A offered to an assembly expecting revision B | assembly rejected; previous snapshot stays published |
| **SCN-035** | Unevaluated or non-time-zero state | `NotEvaluated` with the content assembler; `HistoricalTime` ≠ Epoch | assembly rejected / projection `Unsupported`; no content snapshot |
| **SCN-036** | Type-contract immutability | reflection/architecture test; caller's buffer mutated after construction | no public fields and no `set`/`init` accessors on scene geometry, style, bounds or item types; the item is unaffected; no exposed `ImmutableArray<T>` |
| **SCN-037** | Pixel-space backend conversion | vertices at magnitudes 10^3 / 10^6 / 10^9 and several zoom levels | drawn position within `4 · 2^-24 · P` logical pixels of the binary64 transform result (companion contract §8.4) |

## 11. Non-goals

- No text/labels, symbols/decorations, raster/Field tiles, selection/highlight/interaction-feedback items (PRA-03/04/07/08).
- No curves/Bézier projection (deferred until a declared flattening derivation exists).
- No chunking, LOD, batching, caches (PRA-05); no spatial index/hit-testing (PRA-03).
- No constant-screen-size symbols and therefore no viewport-dependent bounds kind.
- No style sheets, per-layer visibility, opacity/blend modes or user-facing layer semantics (Phase 7 workspace panel).
- No result-reuse-across-generations mechanism (rule S5 fixes the key only; the mechanism belongs to the first viewport-dependent subsystem).
- No scene persistence, no scene-as-export format (Phase 11).
- No change to the publication/coordinator machinery (WP-30B/PRA-01 semantics stand); no change to `PresentationContextCanonicalizer`.

## 12. Downstream implementation dependencies

1. **WP-40-B1** implements this schema: Presentation value types (§5), the content projection subsystem fed by the active-revision read path (Domain → scene, using `InitialObjectRecord` membership/placement payloads + verified Asset geometry), the Application boundary extension that supplies `WorldStateRevision.Evaluated` with the active revision identity, the assembler extension with the content-identity checks (§6.1–§6.2), and the renderer content path in `MapSceneRenderer` (binary64 camera transform → pixel-space backend conversion → Skia), plus SCN-001…037 evidence and Windows/macOS runs.
2. **PRA-03** consumes both bounds per item (culling/pick → `RenderBounds`; snap/geometry/measurement → `GeometryBounds`) and stable IDs; hit-test results map back through `SceneItemSource` to Domain identities.
3. **PRA-04** consumes item layer/order for label-pass integration and is the first likely viewport-dependent subsystem (rule S5).
4. **PRA-05** consumes (layer, kind, style) grouping keys, bounds and `ContentFingerprint` for batching/chunks/resource caches; logical order remains authoritative.
5. **DESIGN-EXTENT** supplies declared/undeclared extent for default framing; the two contracts share the definitions in DESIGN-EXTENT §4 and §8 and this contract's §5.4–§5.5.
6. **Sequencing dependency:** real formal content can only exist once a precision profile is adopted (the `FirstSliceGeometryInsertionGate` fails closed until then), so WP-40-B1's real-content path depends on the extent contract's implementation package **and** the N2–N4 adoption (companion contract §15 item 6).

## 13. Task design decision records (D4, D5)

The work-package task statement requires decision records D1–D6. D1, D2, D3 and D6 are recorded in the companion extent contract §10; this section records the two scene-side decisions.

### D4 — At what granularity is the Scene derived (Map / Revision / other)?

- **Problem & impact:** the derivation granularity decides both correctness (a frame mixing two revisions is a defect) and cost (rebuilding per camera move would be wasted work; caching across revisions would be stale).
- **Options:** (A) one persistent per-Map scene cache; (B) rebuild every frame; (C) derive per **resolved active revision + scene content identity**, publish atomically, never rebuild on a viewport change.
- **Recommendation:** **C** (§6.2, §8): the scene is keyed by `SceneContentIdentity` = semantic context + `WorldStateRevision.Evaluated(active revision)` + projection state + style/font tokens + assembler version, **excluding** `ViewportGeneration`. Rebuild triggers are exactly the inputs of that identity; pan, zoom, resize and DPI never trigger one (rule S1).
- **Rationale:** the scene is a projection of resolved state, so the revision is its identity (ADR-003); viewport state is pure transform state captured per frame (Renderer Contract §6.3) and is already excluded from scene requests by the implemented R1-P2-02 rule — r3 makes that implicit rule an explicit identity; a per-Map persistent cache would need its own invalidation authority, which `SceneContentIdentity` already provides.
- **Impact:** no persistence; no change to the PRA-01 publication machinery or to `PresentationContextCanonicalizer` (the ContextFingerprint keeps including the generation); one new derived identity value; an Application boundary extension that supplies the evaluated revision identity.
- **Acceptance:** SCN-027…034; existing `R1P2_02_*` viewport-generation tests remain valid.

### D5 — How are geographic and local coordinates isolated?

- **Problem & impact:** a fictional world must never be silently given Earth longitude/latitude semantics (geometry baseline §4; ME-05-04 §2.1); conversely, real-geography maps must not get planar formulas applied to angular coordinates (ME-05-04 §7.2).
- **Options:** (A) one global coordinate interpretation (lat/lon everywhere); (B) typed coordinate spaces + immutable Spatial Reference binding, V1 LocalCartesian only.
- **Recommendation:** **B** (§5.4): the four-space typed pipeline (Domain / Map / Viewport / Device — Renderer Contract §4.1, ME-05-04 §3); the scene declares map space and does not restate unit/axis — interpretation is pinned by the snapshot's context and revision provenance; the Domain → Map step is the identity in V1; `Geographic` / `Projected` references are out of V1 and require the formal conversion workflow (ownership contract §3 rule 6) and the angular ground-error policy (companion N5) before any scene consumption.
- **Rationale:** isolation by binding beats isolation by copied metadata — the immutable definition cannot drift from the coordinates that cite it; `NotConfigured` projection stays honest (M1 Profile §3.3) because the identity transform is not a geographic projection; scene-level re-validation of axis/unit would duplicate Domain authority.
- **Impact:** Presentation references no platform or geo types (SCN-012); the renderer consumes map-space coordinates only through the camera transform, converting to the backend format in pixel space; the numeric conversion from stored decimals is governed by the companion contract §8.
- **Acceptance:** SCN-012, SCN-014, SCN-037; CRS-001/002/013 on the Domain side.

## 14. Revision history and review response

### 14.1 r3 response to the independent review of r2

| Review item | Finding | Disposition |
|---|---|---|
| **SCN-R3-01** | Formal content items had no content fingerprint; the brief's "content fingerprint sufficient for cache invalidation" (Renderer Contract §4.2) was unmet, and identity/freshness tokens could have been mistaken for one. | §5.6: `ContentFingerprint` on every item — inputs (geometry + style), canonical binary encoding, computation boundary (projection time, once), determinism requirements, explicit non-substitution for `ItemId`/`RevisionId`/Asset hash. Tests SCN-019…022. |
| **SCN-R3-02** | Only one bounds notion existed; marker radius and stroke width were not systematically handled; it was unclear which bounds PRA-03 uses. | §5.5: `GeometryBounds` vs `RenderBounds` with a per-kind ink-margin table, multi-part union, empty scene and invalid-bounds handling, and a consumer table (PRA-03: culling/pick → RB; snap/geometry/measurement → GB). Tests SCN-023…024, SCN-026. |
| **SCN-R3-03** | Example types exposed public fields (`SceneStyle`, `ScenePolyline`, `ScenePolygonRings`, `SceneRing`) and did not define `ImmutableArray` ownership. | §5.2 rewritten after the existing `SceneItem`/`SceneLayer` pattern: sealed types, get-only properties, validating constructors, private `ImmutableArray<T>` exposed as `IReadOnlyList<T>`; ownership rules listed. Test SCN-036. |
| **SCN-R3-04** | The relationship between `ViewportGeneration`, the ContextFingerprint and scene identity was undefined, so pan/zoom/resize/DPI could have been read as rebuild triggers. | §6.2: `ViewportGeneration` stays in the ContextFingerprint and is excluded from the new `SceneContentIdentity`; rules S1–S5; `WorldStateRevision.Evaluated` binds the scene to the active revision. Tests SCN-027…035. |
| **SCN-R3-05** | `SceneBounds` had no unique Empty, an undefined `default` behavior and no statement about presentation-only items in the union. | §5.5: `Empty` is unique and equals `default`; validity defined; every constructible value is valid (private constructor + validated factories); union is total and never throws; background contributes `Empty`; snapshot statistics scope in §6.3. Tests SCN-025…026. |

### 14.2 Changes from r2 to r3

| Area | r2 | r3 |
|---|---|---|
| Content fingerprint | absent | `ContentFingerprint` on every item (§5.6) |
| Bounds | one `SceneBounds` ("marker radius included") | `SceneBounds` type with unique Empty; `GeometryBounds` + `RenderBounds` per item and per snapshot; consumer mapping |
| Type definitions | public-field examples | get-only, constructor-validated, privately owned collections |
| Scene identity | "active revision + context fingerprint" | `SceneContentIdentity` excluding `ViewportGeneration`; rules S1–S5; revision binding via `WorldStateRevision.Evaluated` |
| Applicability | unstated | content projection is time-zero only; `NotEvaluated` rejected under the content assembler |
| Numeric conversion | "converted from domain values" | correctly rounded parse; error governed by the companion contract §8; pixel-space backend conversion rule |
| Snapshot bounds | `Bounds` | `GeometryBounds` and `RenderBounds` |
| Tests | SCN-001…018 | SCN-001…037 |

### 14.3 Unresolved issues

| Issue | Why unresolved | Owner / next gate |
|---|---|---|
| Result reuse across generations (rule S5 mechanism) | No viewport-dependent subsystem exists yet; building the mechanism now would be speculative | The first such package (PRA-04 or PRA-05), with a PRA-01 §5.2 amendment |
| Per-item degradation policy for invalid items | Needs evidence from real content after WP-40-B1 | After WP-40-B1 |
| Application boundary shape for the evaluated revision identity | `ValidatedWorkspaceContext` carries no revision identity today; the extension belongs to WP-40-B1's design | WP-40-B1 |
| PRA-01 V0.1 / M1 Profile text alignment | §6.2 refines how "a new snapshot is needed" is decided and uses the reserved `Evaluated` state; both parent documents should carry a short amendment note | This review |
