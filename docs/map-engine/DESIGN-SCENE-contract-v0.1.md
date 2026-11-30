# DESIGN-SCENE — Immutable SceneItem and Style Contract V0.1

- Version: 0.1 (revision **r5**, 2026-11-30 — revised per the third independent review (of r4): SCN-R5-01…02, dispositions, identity vectors and dependency evidence in §15)
- Date: 2026-11-30 (r1 2026-11-29; r2, r3, r4, r5 2026-11-30)
- Status: READY FOR INDEPENDENT DESIGN REVIEW (resubmitted after r5) — decisions proposed, not yet implemented; implementation belongs to WP-40-B1
- Work package: DESIGN-EXTENT + DESIGN-SCENE (plan.md §10 execution queue, order #10)
- Baseline: master `be78741f29e7c46ddca1fdc1a19d4ea7b47bb08b` (PR #58 merged at `20d6c81`, head `4d36eea`); review history on `design/extent-scene-contracts` (r2 `c15fac2`, r3 `f1437f8`). All §2 code facts were re-verified at this SHA for r3 and remain valid for r4; r4 changes are design-only.
- Depends on: PRA-01 Presentation Context & Immutable Scene Snapshot Contract V0.1; PRA-01 M1 Implementation Profile V1; Renderer Contract & Scene Model V0.1; PRODUCTION_RENDERER_ARCHITECTURE V0.2; Spatial Reference Ownership Contract V1; ME-05-04 V0.1; FOUNDATION-01 time-zero contract V1.0; DESIGN-EXTENT contract V0.1 (r4)
- Companion contract: [DESIGN-EXTENT-contract-v0.1.md](DESIGN-EXTENT-contract-v0.1.md) — Map Space, Map Extent, the declared/undeclared extent state and the numeric model of precision are defined there and only referenced here

## 1. Problem statement

The Presentation scene model is the M1 blank scene: `SceneItem` has exactly one subclass (`BlankBackgroundItem`), one layer (`scene.layer.background.v1`), and the production renderer clears a neutral background. WP-30C's viewport interaction is accepted, but it was exercised through a transient Desktop demo fixture — not through formal map content. The missing piece between "camera works" and "map content is visible" is a **minimal, immutable, renderer-neutral scene schema** that WP-40-B1 can populate from real Domain state.

This contract defines that schema for the first content slice only: **Point, Line, Polygon** — with stable identity, a fully specified content fingerprint (byte-exact encoding and pinned vectors), domain provenance, map-space coordinate constraints, two kinds of bounds, layer/order, style, invalid-item handling, the separation of scene content identity from viewport state, and rebuild/publication rules.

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
13. `PresentationContextFactory` already takes its inputs from `WorldView.Application.Abstractions` (`ValidatedWorkspaceContext`) — the Application → Presentation direction needed for a typed revision identity exists.

## 3. Dependency contracts

| Contract | What it fixes |
|---|---|
| PRA-01 §2.3, §2.4 | `ViewportGeneration` is a context field and participates in the ContextFingerprint; it advances when viewport-dependent inputs change. |
| PRA-01 §3.2 | Every subsystem output is stamped with the ContextFingerprint of the request that produced it and is never relabelled. |
| PRA-01 §4.2 | Scene content may be renderer-neutral draw descriptions with stable provenance; it must never contain Avalonia/Skia types, DB handles, ViewModels or backend resources. |
| PRA-01 §4.3 | Explicit stable ordering; equal context inputs produce identical logical scene ordering and stable IDs; worker completion order must not influence order. |
| PRA-01 §5, §6, §7.2 | Fail-closed assembly (fingerprint match, completeness, schema); a rejected assembly produces no partial snapshot; publication is atomic, latest-request-wins, with "desired" = the latest issued request. |
| M1 Profile §3.2 | `WorldStateRevision.Evaluated` is reserved for an authoritative read model; content that requires evaluated state must not be emitted while `NotEvaluated`. |
| M1 Profile §3.5, §6.4 | Viewport generation is process-local state; a semantic context switch clears or replaces the whole snapshot atomically. |
| Renderer Contract §4.1 | Typed coordinate wrappers (`DomainPoint`/`MapPoint`/`ViewportPoint`/`DevicePoint`, `MapEnvelope`); no implicit interchange. |
| Renderer Contract §4.2 | Every render item: stable ID, kind, optional ObjectId/GeometryComponentId refs, layer/order key, declared coordinate space, bounds in that space, **a content fingerprint sufficient for cache invalidation**; presentation-only items carry an explicit provenance category; a render item ID is not a domain Object ID. |
| Renderer Contract §5.3, §6.3 | Tolerances are named per space and purpose; camera changes do not rebuild projected geometry but may invalidate screen-space products. |
| Renderer Contract §4.4 | Batches are optimization boundaries (PRA-05), not semantic groups. |
| DESIGN-EXTENT V0.1 r4 | Map Extent is complete state per revision (declared / undeclared); scene bounds ≠ Map Extent; the numeric model (quantum, rounding error, per-coordinate decimal → binary64 conversion error, render approximation error) is defined there in §8. |
| ADR-003 | Content state is command-driven single-line playback; the scene is a projection of resolved state. |

## 4. Design principles

1. **Derived, never authoritative.** SceneItems are presentation projections of resolved Domain state. They are never persisted, never written back and never treated as formal geometry.
2. **Renderer-neutral.** The Presentation assembly declares *what* to draw; the Desktop renderer decides *how* (Skia). No `Avalonia.Point`, `SKPath`, `SKPaint` or any platform type enters the scene contract. The demo fixture's use of `Avalonia.Point` stays Desktop-internal.
3. **Immutable by ownership and by construction.** No public fields, no settable properties, no exposed mutable builder, no exposed `ImmutableArray<T>` default hazard (M1 Profile §5.3; the `SceneLayer` pattern); equality semantics are chosen **per type by design**, never by compiler accident (§5.2 matrix).
4. **Fail-closed assembly.** Item-level corruption rejects the projection result; there is no silent skip-and-continue in V1 (§5.9).
5. **Deterministic identity, ordering and content fingerprint.** Same revision inputs ⇒ identical IDs, order, bounds and content fingerprints — byte-exact, pinned by test vectors — independent of worker completion order.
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

### 5.2 Item types, geometry expressions and equality (r3 — SCN-R3-03; r4 — SCN-R4-05)

**Type and equality matrix.** Every type states its kind and equality semantics by design; **no type in this schema relies on compiler-generated equality over collection-typed properties, and no "do not use ==" comment substitutes for a decision**:

| Type | Kind | Equality semantics |
|---|---|---|
| `ScenePoint`, `SceneColor` | `readonly record struct` | value equality (compiler-generated; all fields are scalars) — intended and correct |
| `SceneStyle` | `sealed record`, get-only **scalar** properties | record value equality over scalars — intended and correct |
| `SceneBounds` | `readonly record struct`, get-only properties + private validity flag | value equality over its fields — intended and correct |
| `SceneRing`, `ScenePolyline`, `ScenePolygonRings` | **`sealed class`** | **reference identity**, by explicit design (they are mutable-content-owning components inside one item; structural comparison, where a test needs it, walks the exposed `IReadOnlyList` element by element) |
| `SceneContentItem`, `ScenePointItem`, `SceneLineItem`, `ScenePolygonItem` | **`sealed class`** (abstract base + sealed leaves), base overrides `Equals`/`GetHashCode` | **explicit equality**: same runtime type ∧ same `ItemId` ∧ same `ContentFingerprint` (`ItemId` already encodes kind/map/object/component, so identity and content agree); `GetHashCode` derived from `ItemId` |
| `BlankBackgroundItem` | existing record — **unchanged** | record value equality over scalar properties — correct, untouched by this contract |

**Shapes** (ownership rules follow the existing `SceneItem`/`SceneLayer` pattern — sealed, get-only properties, validating constructors, collections held privately and exposed read-only; **no public fields and no `set`/`init` accessors anywhere**):

```csharp
// Value types — immutable by construction.
public readonly record struct ScenePoint(double X, double Y);        // map space; finiteness enforced by the owning container
public readonly record struct SceneColor(byte R, byte G, byte B, byte A);   // sRGB byte tuple, renderer-neutral

// Geometry containers — sealed classes, reference identity, the SceneLayer ownership pattern.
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

// Items — sealed classes deriving from the abstract base; equality defined once in the base.
public abstract class SceneContentItem : SceneItem
{
    public SceneItemSource Source { get; }                       // §5.3
    public SceneContentFingerprint ContentFingerprint { get; }   // §5.6 — must be IsValid, enforced here
    public SceneStyle Style { get; }                             // §5.7
    public SceneBounds GeometryBounds { get; }                   // §5.5
    public SceneBounds RenderBounds { get; }                     // §5.5
    /* protected constructor: validates every argument, computes bounds and the content fingerprint once */
    public override bool Equals(object? obj) { /* same runtime type ∧ ItemId ∧ ContentFingerprint */ }
    public override int GetHashCode() { /* from ItemId */ }
}

public sealed class ScenePointItem   : SceneContentItem { public ScenePoint Position { get; } }                       // point
public sealed class SceneLineItem    : SceneContentItem { public IReadOnlyList<ScenePolyline> Parts { get; } }        // ≥ 1
public sealed class ScenePolygonItem : SceneContentItem { public IReadOnlyList<ScenePolygonRings> Polygons { get; } } // ≥ 1
// BlankBackgroundItem unchanged — the background authority stays single (M1 Profile §5.1); it gains a ContentFingerprint (§5.6).
```

**Ownership rules.**

- Collections are always held in a **private** `ImmutableArray<T>` field assigned from `ToImmutableArray()` in a validating constructor and exposed only as `IReadOnlyList<T>`. The caller's buffer is never retained, so later caller mutation cannot reach the item, and a `default(ImmutableArray<T>)` can never leak.
- Geometry containers and items have no writable surface: a different shape, style or bound is a different item. `SceneBounds` has no public constructor; its only sources are validated factories (§5.5).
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
- `RevisionId` is provenance for hit-test → Domain mapping and an assembly consistency check (§6.2, rule S3). It must equal the revision identity carried by the context (typed, §6.2); it is a **freshness/lineage token, not a content fingerprint** and not the scene identity.

### 5.4 Coordinate constraints and numeric conversion

- Coordinates are **map-space binary64** values (`ScenePoint`). Per ME-05-04 §3 the Domain → Map step is the **identity** in V1 (the Map's bound reference is LocalCartesian / XY / `world-unit`; `ProjectionDefinition.NotConfigured` remains the honest context state per M1 Profile §3.3). A future configured projection changes this step, not the scene schema.
- Stored coordinates are canonical decimals; the scene obtains them by a **correctly rounded** parse of that text. The resulting conversion error `e_c` is **per coordinate** and its bound and budget are defined in the companion contract §8.2–§8.4 (B4′); the scene adds no rounding, snapping or normalization of its own (the −0 encoding rule of §5.6 is not a coordinate change).
- All coordinate values must be finite; NaN / ±∞ reject the item (§5.9).
- Declared space: **map space** under the Map's bound Spatial Reference. The snapshot does not restate unit/axis; the context and revision provenance pin the interpretation.
- The renderer consumes map-space coordinates only through the camera transform and converts to the backend numeric format **in logical-pixel space, after the transform** (companion contract §8.2, quantity 4). The demo renderer's "cast world coordinates to `float` first" is diagnostic-only and is not a precedent.
- Curves are out of scope for the first slice: a `curve`-family component is projected only if it was flattened by a declared, versioned derivation; otherwise the projection rejects (no silent linearization — ME-05-04 §6).
- Polygon validity (self-intersection, ring orientation, hole containment) is **not** re-checked at scene level: scene geometry is a projection of already gate-validated formal content.

### 5.5 Bounds: GeometryBounds and RenderBounds (r3 — SCN-R3-02/05; `Expand(0)` r4 — SCN-R4-04)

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
    public SceneBounds Expand(double margin);                 // see rules below
    public static SceneBounds Union(SceneBounds a, SceneBounds b);   // Empty is the identity element
}
```

**`Expand` rules (r4).**

- `Expand(0)` **returns the same value unchanged** — every field identical, no rounding operations performed. A zero margin must not perturb valid bounds through `BitDecrement`/`BitIncrement`.
- `Expand(m)` with `m > 0` expands by `m` on every side with outward rounding (`double.BitDecrement(min − m)`, `double.BitIncrement(max + m)`), so containment holds exactly after binary64 rounding.
- `Expand(m)` with `m < 0` is an argument rejection (shrink is not a V1 capability). `Expand(m)` on `Empty` returns `Empty` for any accepted `m`.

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
| Line | min/max over all parts' vertices | `StrokeWidth / 2` when stroked; `0` when not stroked (then `RB = GB` exactly, via `Expand(0)`) |
| Polygon | min/max over all polygons' rings' vertices | `StrokeWidth / 2` when outlined; `0` for a fill-only polygon (then `RB = GB` exactly) |
| Multi-part | union over all parts | as the kind |
| Presentation-only (background) | `Empty` | — |

Rules:

- `RB ⊇ GB` always. With `m = 0` the containment is trivially exact (`Expand(0)` is the identity); with `m > 0` it holds by outward rounding.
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
| Extent advisory diagnostic | none of these — the application layer computes the object's own content envelope from the formal coordinates and classifies by the companion contract §8.5 | not a scene concern |

Both bounds are exposed on every item without recomputation; a PRA-03 index entry stores both and selects per query type.

**Scene bounds are never Map Extent** (companion contract §4.3): they are content-derived, may exceed a declared extent, are never persisted and are never fed back into Domain.

### 5.6 SceneContentFingerprint (r3 — SCN-R3-01; full definition r4 — SCN-R4-01)

Every formal content item carries a **content fingerprint**: a SHA-256 digest over a canonical, versioned binary encoding of exactly the item's renderable content. This section is byte-exact: any conforming implementation on any platform, configuration or thread produces identical digests.

**The value type.**

```csharp
public readonly struct SceneContentFingerprint : IEquatable<SceneContentFingerprint>
{
    private readonly byte[] _bytes;                    // exactly 32 bytes when valid; null when default

    public bool IsValid => _bytes is not null;         // default(SceneContentFingerprint).IsValid == false
                                                       // → the default value is NOT a legal fingerprint;
                                                       //    items reject an invalid fingerprint at construction

    public bool Equals(SceneContentFingerprint other); // byte-wise, fixed length 32; two default values compare equal
                                                       // (both invalid) but can never occur inside an item or snapshot
    public override int GetHashCode();                 // FNV-1a 64-bit over all 32 bytes, folded to int; default → 0
    public override string ToString();                 // "contentfp:" + 64 lowercase hex chars; default → "contentfp:invalid"
    public bool TryCopyTo(Span<byte> destination);     // defensive copy of the 32 bytes; succeeds only when valid
                                                       // → the underlying array is NEVER exposed as byte[] or memory

    public static SceneContentFingerprint Compute(in SceneFingerprintInput input);
                                                       // canonical encoder (below) + SHA-256; never returns default
}
```

- **Default value:** exists structurally (it is a struct), is `IsValid == false`, is never carried by an item or snapshot (constructor-enforced), and never equals a valid fingerprint. Consumers that store fingerprints by value must treat `IsValid == false` as a defect, not as "no style" or "empty content".
- **No mutable exposure:** the 32 bytes leave the struct only as a copied `Span` (`TryCopyTo`) or as the `ToString` hex — there is no way to obtain or mutate the underlying array.

**The encoding — schema `scene.item-content/1` (little-endian throughout).**

| Field | Encoding |
|---|---|
| kind tag | `u8`: `1` = point, `2` = line, `3` = polygon, `16` = background |
| schema version | `u32` LE (= 1) |
| coordinate | IEEE-754 binary64 **bit pattern**, 8 bytes LE; **−0.0 is normalized to +0.0 before encoding** (an encoding rule so equal content always hashes equal; `−0.0 == 0.0` numerically); NaN/∞ cannot occur (rejected upstream, §5.9) |
| point body | `x`, `y` — two coordinates |
| line body | `u32` LE partCount; per part: `u32` LE vertexCount, then vertexCount × (x, y) |
| polygon body | `u32` LE polygonCount; per polygon: `u32` LE ringCount; per ring: `u32` LE vertexCount, then vertexCount × (x, y) |
| style block (kinds 1–3 only, after the body) | `u8` fillPresent (0/1) [+ 4 bytes RGBA if 1]; `u8` strokePresent (0/1) [+ 4 bytes RGBA if 1]; strokeWidth as coordinate encoding; markerRadius as coordinate encoding — **all four fields are always encoded** for every content kind; for lines/polygons markerRadius carries the item's stored value (0) |
| background body (kind 16) | `u32` LE byteLength + UTF-8 token bytes; **no style block** |

Every collection is length-prefixed by its count, so the byte stream is unambiguous under concatenation — no separators or escaping are needed. The digest is `SHA-256` over exactly this byte stream.

**What is excluded.** `ItemId`, `MapId`, `ObjectIdentityId`, `GeometryComponentId`, `RevisionId`, layer/order keys and bounds are identity, provenance, placement or derived data — not content — and are not encoded. The style block covers every `SceneStyle` field, so any style change that affects rendering changes the fingerprint. Two Assets differing only in envelope metadata but carrying the same geometry body project to items with the same fingerprint — correct, because their renderable content is the same.

**Pinned test vectors (r4).** The following byte streams and digests are part of this contract; the fixture corpus must reproduce them exactly (SCN-019/040) on Windows and macOS, Debug and Release:

| ID | Item | Byte stream (hex) | SHA-256 |
|---|---|---|---|
| SCN-V1 | point at (1.5, −2.0); fill none; stroke RGBA(30, 60, 90, 255); width 0.25; radius 1.5 | `0101000000000000000000f83f00000000000000c00001306090ff000000000000d03f000000000000f83f` (43 bytes) | `f966da7501344f8a0bc93e74d14cf42383a0dc0a9793ecff6853fdb904af4070` |
| SCN-V2 | background token `builtin-neutral-background/v1` | `10010000001d0000006275696c74696e2d6e65757472616c2d6261636b67726f756e642f7631` (38 bytes) | `e68464f8b7c1e92d92ef9971b9ab7fc899619d60a2228416acfabf0ec16a5d51` |
| SCN-V3 | line, 1 part, 2 vertices (0,0)→(1,1); fill none; stroke RGBA(0,0,0,255); width 1; radius 0 | `0201000000010000000200000000000000000000000000000000000000000000000000f03f000000000000f03f0001000000ff000000000000f03f0000000000000000` (67 bytes) | `cee855c391292ce5dcea96dbec8fa6b3d1b480187f61a2d1f1ed46e5f8ce8159` |

**What it is not.** It does not replace `ItemId` (identity), `RevisionId` (lineage/freshness of the whole snapshot) or the Domain Asset content hash (which covers whole Asset bytes including envelope metadata).

**Computation boundary.** Computed once, at projection time, by the projection subsystem from the item's own immutable content — the single place where content is created. Never recomputed by the renderer; never persisted; takes no part in publication decisions (those use the context fingerprint and the request sequence, §6.2).

`BlankBackgroundItem` carries a `ContentFingerprint` computed over its token (vector SCN-V2), so every `SceneItem` exposes one uniformly.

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

A scene item is invalid when: a coordinate is non-finite; a part collection is empty or a vertex count is below the §5.2 minima; a style value violates its rule (`StrokeWidth`/`MarkerRadius` non-finite, ≤ 0 where required, or set without its color); a bounds factory rejects its input; a `ContentFingerprint` is not `IsValid`; provenance references a revision other than the one being projected.

Handling: **the projection subsystem result fails as a whole** (`PresentationResultStatus.Failed` with a diagnostic naming the offending object/component); the assembler then rejects; the previously published snapshot stays live; no partial scene, no silent skip.

Rationale: scene content is a projection of Domain-validated, gate-proven formal data. An invalid item therefore indicates a projection bug or a Domain/projection version skew — defects to surface, not noise to tolerate. Per-item degradation may be revisited with evidence after WP-40-B1; recorded as deferred, not decided.

## 6. Snapshot integration

### 6.1 Assembly inputs and versions

- New required subsystem result kind: content projection (`PresentationSubsystems` gains `scene.content`; `PresentationResultSchemas.ContentScene = 1`).
- `PresentationAssemblerVersions` gains a content-scene assembler version (v2); the blank-scene assembler/version (v1) remains for `NotEvaluated` contexts. Context factory versions follow the existing token discipline.
- A content-scene assembly requires two results — the blank-scene result (background) and the content projection result. Each must match the expected ContextFingerprint exactly, be `Completed` and carry a supported schema version (existing PRA-01 §5.2 rule, unchanged), **and** satisfy the content-identity checks of §6.2. Layers compose as background (0) + content layer (1); explicit optional layers keep enumerating after.

### 6.2 Scene content identity, viewport isolation and publication (r3 — SCN-R3-04; convergence r4 — SCN-R4-02/03)

**Fact.** `ViewportGeneration` participates in the **ContextFingerprint** today (§2 item 5) and continues to do so: the ContextFingerprint is the frame-level request identity of PRA-01. It does **not** participate in scene content identity.

**SceneContentIdentity** is a derived value of `PresentationContext`: a SHA-256 digest over a canonical binary serialization of every context field **except** `ViewportGeneration` — MapId, BranchId, RootHistoryId, HistoricalTime, WorldStateRevision, Projection, StyleToken, FontToken, SceneAssemblerVersion. Because `WorldStateRevision` participates, a revision change changes the content identity. The complete, versioned, byte-exact encoding — including the domain-separation header, every field's width/byte order, the null/present encodings, the Guid form, and the pinned test vectors — is specified in **§6.2.3** (r5 — SCN-R5-01).

#### 6.2.3 SceneContentIdentity — canonical encoding, schema `SCID/1` (r5 — SCN-R5-01)

**Derivation rule.** `SceneContentIdentity = SHA-256(EncodeIdentity(context))`, where `EncodeIdentity` writes **exactly the same fields, in the same order, with the same per-field encodings** as `PresentationContextCanonicalizer` schema 1, with exactly two differences: (a) the stream is prefixed by the domain-separation header `[ASCII "SCID" (4 bytes)][u32 LE identity schema version = 1]` (the canonicalizer instead begins with its `[i32 LE context schema = 1]`); (b) the `ViewportGeneration` field is **omitted**. Because every field encoding is fixed-width or self-delimiting (length-prefixed strings) and independent of stream position, removing one field shortens the stream without changing any other field's bytes — exclusion cannot corrupt the remaining encodings. No string concatenation, no `ToString`-of-objects, no JSON and no undefined serialization participates.

| Field (in stream order) | Encoding |
|---|---|
| header | ASCII `S`,`C`,`I`,`D` (4 bytes) + `u32 LE` identity schema version (= 1) |
| MapId | 16 bytes — `Guid.ToByteArray()` (the exact mixed-endian form the existing canonicalizer pins; the same bytes on Windows/macOS, re-verified cross-platform by the SCN-019/040/043 runs) |
| BranchId | `u8` flag `0x00` = absent (root history) / `0x01` = present + 16 bytes as MapId |
| RootHistoryId | 16 bytes as MapId |
| HistoricalTime | `i64 LE` `DayNumber` + `i32 LE` `OffsetSeconds` (canonical domain precision; null never occurs — resolution guarantees a value) |
| WorldStateRevision | `u8` category `0x01` = `NotEvaluated` (no payload) / `0x02` = `Evaluated` + string = UTF-8 of `MapInitialStateRevisionIdentity.ToString("D")` (exactly 32 lowercase hyphenated hex chars) |
| Projection | `u8` category `0x01` = `NotConfigured` (no payload) / `0x02` = `Configured` + string DefinitionId + string DefinitionVersion |
| StyleToken | string |
| FontToken | string |
| SceneAssemblerVersion | `i32 LE` |

`string` = `[u32 LE byte length][raw UTF-8 bytes]` — no normalization, no case folding; identity tokens are compared byte-exact. Absent/present states are carried by the flag/category bytes, so a null and a default value can never share an encoding. SHA-256 is computed over the entire stream including the header. This encoding is independent of the Domain's `CanonicalJson` (which is JSON-shaped); the identity is a binary digest contract of its own, defined only by this table.

**Version and unknown-schema handling.** The identity is never persisted; it exists only to be compared within one process by the coordinator and assembler. The identity schema version is bound to the content assembler version: any change to the field set or encodings bumps both together (§8 rule 4), so two encodings of different schema versions can never meet in a comparison. If an implementation ever holds an identity whose header version it did not emit, that is a defect: fail closed — treat it as a mismatch and reject the assembly; comparing byte streams across schema versions is forbidden.

#### 6.2.1 Evaluated: authorization, type and consistency (SCN-R4-02)

**Authorization source.** The `Evaluated` state for the content projection is minted **only by the Application boundary**, sourced verbatim from the authoritative, fail-closed read: `MapInitialStateService.ReadActiveState(projectId, mapId)` → `Snapshot.Revision.RevisionId`. Presentation never constructs one from a string, a query of its own, or a UI selection (the existing "Presentation must not become the authority" rule, unchanged).

**Typed identity — no strings.** A new Application-owned type replaces the raw string:

```csharp
// WorldView.Application.Abstractions
public readonly record struct MapInitialStateRevisionIdentity
{
    public Guid Value { get; }                             // non-empty; validated in the constructor
    public MapInitialStateRevisionIdentity(Guid value) { /* value != Guid.Empty or throw */ }
    public override string ToString() => Value.ToString("D");
}
```

`WorldStateRevision.Evaluated`'s constructor changes from `string RevisionIdentity` to `MapInitialStateRevisionIdentity RevisionIdentity`. The canonical encoding is **unchanged** — the canonicalizer writes the same UTF-8 `"D"`-format text (§2 item 5) — so `PresentationContextCanonicalizer` keeps schema version 1 and existing context-fingerprint vectors stay valid. The change is a constructor-signature change in unreleased code, permitted under plan.md §2.3.

**Consistency verification.** The content projection result carries the identity it was computed for; the assembler validates (rule S3) that (a) the result's identity equals the expected context identity and (b) **every content item's `SceneItemSource.RevisionId` equals `identity.Value`** — a per-item cross-check, not just an envelope check.

**Both states' assembly behavior.**

| Context state | Assembler | Outcome |
|---|---|---|
| `NotEvaluated` | v1 (blank scene) | legal — the M1 blank-scene path, **unchanged** |
| `NotEvaluated` | v2 (content scene) | **assembly rejected** — a required input may never be read as an empty success (PRA-01 §5.3; M1 Profile §3.2 rule 5) |
| `Evaluated` | v2, `HistoricalTime = HistoricalTime.Epoch` | required state for the content projection |
| `Evaluated` | v2, `HistoricalTime ≠ Epoch` | projection result **`Unsupported`** — the content projection is defined for time zero only; no content snapshot is published |

#### 6.2.2 Rules: requests, refresh and publication (SCN-R4-03)

| Rule | Statement |
|---|---|
| **S1 — request** | A scene request is issued iff the desired `SceneContentIdentity` differs from that of the published snapshot or the latest in-flight request. Viewport-only changes — pan, zoom, resize, DPI, visible region — advance `ViewportGeneration` and **never** issue a scene request. This states as a contract what `MapViewportBinding` already implements (R1-P2-02). |
| **S2 — stamp** | The content projection result carries (a) the ContextFingerprint of the request that produced it — the unchanged PRA-01 §3.2 envelope, never relabelled — and (b) the `SceneContentIdentity` and the typed revision identity it was computed for. Every item's `SceneItemSource.RevisionId` equals that identity. |
| **S3 — assemble** | The assembler accepts the content result iff its ContextFingerprint equals the expected one (existing rule) **and** its `SceneContentIdentity` and revision identity equal the expected ones, and (per §6.2.1) every item's provenance revision matches. A mismatch of any of these rejects the whole assembly. |
| **S4 — frame** | A frame is one captured snapshot reference plus the frame's own camera/viewport scalars and `ViewportGeneration`. The frame's generation may be newer than the snapshot's context generation; this is not a mixed frame, because viewport-independent content is by construction independent of the generation. This is how `ViewportFrameInput` already works. |
| **S5 — future viewport-dependent content** | When a subsystem's output depends on viewport inputs (labels, LOD, screen-space tessellation — PRA-04/05), a generation change must issue a request for **that subsystem**, while the content projection result is reused as *input data*, never relabelled, keyed by `SceneContentIdentity`. Reusing a computed payload across different ContextFingerprints refines PRA-01 §5.2 and requires the amendment text of §14.4 in that future package. This contract fixes only the key and the prohibition. |

**Publication and refresh semantics — the cases the review named (PRA-01 §6 and §7.2 unchanged; "desired" = the latest issued request's context, as PRA-01 defines it):**

| Case | Resolution |
|---|---|
| Viewport generation changes, no content change | No new request (S1). The published snapshot stays; frames capture it with the new camera and generation (S4). Not a rebuild, not an error. |
| In-flight request from generation *G*, generation advances to *G′* before completion, **no new request issued** | The request is still the latest issued request, so its fingerprint still equals the desired one — **it completes and publishes normally** (PRA-01 §6.2 checks pass). A pan mid-flight does not invalidate in-flight work. (New: SCN-041.) |
| A newer request is issued (content identity changed) while an older one is in flight | Latest-request-wins: the older request is superseded; its candidate is rejected at publication; the **previous published snapshot is retained** until a candidate for the new desired fingerprint passes all checks. Nothing partial ever appears. (New: SCN-042.) |
| Can a result for an old ContextFingerprint still publish? | Yes — exactly while it remains the latest desired fingerprint (the previous case). Once a newer request exists, no (PRA-01 §7.2, unchanged). |
| Can results with the same content but different ContextFingerprints share computed payloads? | **Not in V1.** A new fingerprint means a new request, and every request re-runs the projection; envelope relabelling is forbidden (PRA-01 §3.2). `ContentFingerprint` exists for *future backend resource caches* (PRA-05), not for result reuse. The future reuse mechanism is rule S5 + the §14.4 amendment. |
| Atomic replacement conditions | Exactly PRA-01 §6.2: candidate assembled under fingerprint F; request still latest; F equals desired; candidate version newer than published ⇒ one atomic reference exchange. This contract adds assembly-time validity checks (S3) but no publication gate. |

**No PRA-01 invariant is lowered**: one frame still consumes exactly one complete snapshot whose parts were produced for one ContextFingerprint; §5.2 of PRA-01 is **not modified in V1** (the future refinement text is in §14.4, to be applied only by the first viewport-dependent subsystem package).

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
3. **Freshness.** A rebuild supersedes the previous snapshot through the existing atomic publication (one frame = one complete snapshot); publication semantics for the interleaving cases are tabulated in §6.2.2.
4. **Schema evolution.** Any change to item, style, bounds, fingerprint or identity semantics bumps the result schema and the assembler version together; older assemblers reject newer results and vice versa (PRA-01 §5.2). No in-place semantic mutation of v1.
5. **No caching contract in V1.** PRA-05 will layer chunk/LOD caches on top of stable item IDs, content fingerprints and bounds; nothing here pre-implements chunks, LOD or batching, and no cross-fingerprint result reuse exists (§6.2.2).

## 9. Error handling

| Condition | Outcome |
|---|---|
| Projection input revision unreadable / fingerprint mismatch | the Domain read fails closed before projection; no request is issued for that state |
| Invalid item (§5.9, including an invalid fingerprint value) | whole-projection failure with an object/component diagnostic; no partial scene |
| `curve`-family component without a declared flattening derivation | projection failure (no silent linearization) |
| `HistoricalTime` ≠ time zero | projection result `Unsupported`; no content snapshot published |
| `NotEvaluated` with the content assembler version | assembly rejected (required input cannot be empty) |
| Content result whose `SceneContentIdentity`, typed revision identity, or any item's provenance differs from the expected | assembly rejected; the previous snapshot stays published |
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
| **SCN-019** | Fingerprint cross-run determinism | SCN-V1/V2/V3 inputs projected on Windows and macOS, Debug and Release | identical digests across all runs (pinned vectors byte-exact) |
| **SCN-020** | ContentFingerprint sensitivity | one vertex, part order, ring order, fill, stroke color or stroke width changed | the fingerprint changes |
| **SCN-021** | Fingerprint is not ItemId or RevisionId | two items with different ItemIds but identical geometry + style; one item across two revisions with unchanged geometry | equal fingerprints in the first case; unchanged fingerprint with a changed `RevisionId` in the second |
| **SCN-022** | Fingerprint input encoding | −0.0 vs +0.0 | equal fingerprints; NaN/∞ rejected before encoding |
| **SCN-023** | Bounds kinds with strokes | point with ring, stroked line, outlined polygon, fill-only polygon | GB ignores style; RB = GB ⊕ margin; `RB ⊇ GB` holds exactly |
| **SCN-024** | Multi-part and degenerate bounds | multi-line / multi-polygon union; point; axis-aligned line | union over parts; degenerate boxes valid and non-empty |
| **SCN-025** | Empty and default | `default(SceneBounds)`, `Union(Empty, x)`, background-only snapshot, presentation-only items | `default == Empty`; union identity; snapshot bounds `Empty`; no exception |
| **SCN-026** | Invalid bounds input | non-finite corners, inverted corners, empty point list | factory rejection → projection failure; no invalid value in any snapshot |
| SCN-027 | Pan does not rebuild | drag-pan the viewport | content projection invocation count unchanged; published snapshot reference and item fingerprints unchanged; frame carries the new camera and generation |
| SCN-028 | Zoom does not rebuild | wheel zoom at several anchors | as SCN-027 |
| SCN-029 | Resize does not rebuild | logical size change | as SCN-027 (extends `R1P2_02_RepeatedViewportNotifications_DoNotGenerateRequests`) |
| SCN-030 | DPI change does not rebuild | render-scaling change | as SCN-027 |
| SCN-031 | Revision change rebuilds | append / undo / redo | projection invoked again; new `SceneContentIdentity`; atomic replacement, no mixed frame |
| SCN-032 | Semantic context change rebuilds | Branch, HistoricalTime, style token, assembler version each changed | new `SceneContentIdentity` each time |
| SCN-033 | Identity composition pinned | same context with a different `ViewportGeneration` | `ContextFingerprint` differs; `SceneContentIdentity` is identical |
| **SCN-034** | Stale content result | a content result for revision A offered to an assembly expecting revision B (typed identities differ) | assembly rejected; previous snapshot stays published |
| **SCN-035** | Unevaluated or non-time-zero state | `NotEvaluated` with the content assembler; `Evaluated` with `HistoricalTime ≠ Epoch` | assembly rejected / projection `Unsupported`; no content snapshot published |
| **SCN-036** | Type and equality contract | reflection/architecture test over the §5.2 matrix; caller's buffer mutated after construction; derived leaf compared via base Equals | no public fields and no `set`/`init` accessors; the item is unaffected; no exposed `ImmutableArray<T>`; equality follows the matrix (items: type+ItemId+fingerprint; containers: reference identity; value types: value equality) |
| SCN-037 | Pixel-space backend conversion | vertices at magnitudes 10^3 / 10^6 / 10^9 and several zoom levels | drawn position within `4 · 2^-24 · P` logical pixels of the binary64 transform result (companion contract §8.4) |
| **SCN-038** | `Expand` margin rules (r4) | `Expand(0)`; `Expand(m > 0)`; `Expand(m < 0)`; `Expand` on `Empty` | `Expand(0)` returns a value with every field identical (no rounding applied); `m > 0` outward-rounded; `m < 0` argument rejection; `Empty` stays `Empty` |
| **SCN-039** | Fingerprint value-type contract (r4) | `default(SceneContentFingerprint)`; `TryCopyTo`; mutation attempt on a copied span; `GetHashCode`/`ToString` of valid and default values | default is `IsValid == false`; an item constructor rejects it; no `byte[]`/memory reference escapes; copied spans are defensive; hash = FNV-1a over bytes (default → 0); `ToString` = `contentfp:` + 64 lowercase hex (default → `contentfp:invalid`) |
| **SCN-040** | Pinned vectors (r4) | encode SCN-V1/V2/V3 exactly as §5.6 tabulates and digest | byte stream and SHA-256 match the pinned hex values on Windows/macOS, Debug/Release |
| **SCN-041** | Mid-flight pan (r4) | issue a content request; advance the viewport generation (pan) **without** issuing a new request; let the request complete | the request is still latest ⇒ its fingerprint equals the desired one ⇒ it publishes atomically; no supersession, no blank period (rule §6.2.2, case 2) |
| **SCN-042** | Superseded candidate (r4) | issue request A; issue request B (content changed) while A is in flight; complete A then B | A's candidate rejected at publication (stale/superseded); the previous published snapshot is retained until B passes; B replaces atomically (rule §6.2.2, case 3) |
| **SCN-043** | Typed identity consistency (r4) | content result carrying identity X; an item whose `SceneItemSource.RevisionId` ≠ `X.Value` (injected) | assembly rejected (rule S3 per-item cross-check); previous snapshot stays published |

## 11. Non-goals

- No text/labels, symbols/decorations, raster/Field tiles, selection/highlight/interaction-feedback items (PRA-03/04/07/08).
- No curves/Bézier projection (deferred until a declared flattening derivation exists).
- No chunking, LOD, batching, caches (PRA-05); no spatial index/hit-testing (PRA-03).
- No constant-screen-size symbols and therefore no viewport-dependent bounds kind.
- No style sheets, per-layer visibility, opacity/blend modes or user-facing layer semantics (Phase 7 workspace panel).
- **No cross-fingerprint result reuse** (§6.2.2): every request re-runs the projection; the reuse mechanism belongs to the first viewport-dependent subsystem package with a PRA-01 §5.2 amendment.
- No scene persistence, no scene-as-export format (Phase 11).
- No change to the publication/coordinator machinery (WP-30B/PRA-01 semantics stand); no change to `PresentationContextCanonicalizer` encoding (schema 1 unchanged).

## 12. Downstream implementation dependencies

1. **WP-40-B1** implements this schema: Presentation value types (§5), the content projection subsystem fed by the active-revision read path, the **Application boundary extension that mints `MapInitialStateRevisionIdentity` from `ReadActiveState`** and passes it into the context (§6.2.1), the assembler extension with the content-identity checks (§6.1–§6.2), and the renderer content path in `MapSceneRenderer` (binary64 camera transform → pixel-space backend conversion → Skia), plus SCN-001…043 evidence and Windows/macOS runs — including the pinned-vector fixtures SCN-019/040 and SCID-V1…4 (§15.2). **Hard precondition (r5 — SCN-R5-02): WP-40-B1 must not start until the M1 Profile §3.2 minimal amendment (§14.3 Note 1) has been applied to the M1 Profile and passed independent review.** That amendment is PROPOSED — NOT APPLIED as of this revision.
2. **PRA-03** consumes both bounds per item (culling/pick → `RenderBounds`; snap/geometry/measurement → `GeometryBounds`) and stable IDs; hit-test results map back through `SceneItemSource` to Domain identities.
3. **PRA-04** consumes item layer/order for label-pass integration and is the first likely viewport-dependent subsystem (rule S5 + §14.4 amendment).
4. **PRA-05** consumes (layer, kind, style) grouping keys, bounds and `ContentFingerprint` for batching/chunks/resource caches; logical order remains authoritative.
5. **DESIGN-EXTENT** supplies declared/undeclared extent for default framing; the two contracts share the definitions in DESIGN-EXTENT §4 and §8 and this contract's §5.4–§5.6.
6. **Sequencing dependency:** real formal content can only exist once a precision profile is adopted (the `FirstSliceGeometryInsertionGate` fails closed until then), so WP-40-B1's real-content path depends on the extent contract's implementation package **and** the N2–N4 adoption (companion contract §15 item 6).

## 13. Task design decision records (D4, D5)

The work-package task statement requires decision records D1–D6. D1, D2, D3 and D6 are recorded in the companion extent contract §10; this section records the two scene-side decisions.

### D4 — At what granularity is the Scene derived (Map / Revision / other)?

- **Problem & impact:** the derivation granularity decides both correctness (a frame mixing two revisions is a defect) and cost (rebuilding per camera move would be wasted work; caching across revisions would be stale).
- **Options:** (A) one persistent per-Map scene cache; (B) rebuild every frame; (C) derive per **resolved active revision + scene content identity**, publish atomically, never rebuild on a viewport change.
- **Recommendation:** **C** (§6.2, §8): the scene is keyed by `SceneContentIdentity` = semantic context + `WorldStateRevision.Evaluated(typed active revision identity)` + projection state + style/font tokens + assembler version, **excluding** `ViewportGeneration`. Rebuild triggers are exactly the inputs of that identity; pan, zoom, resize and DPI never trigger one (rule S1). Publication of in-flight and superseded requests follows PRA-01 unchanged (§6.2.2 table).
- **Rationale:** the scene is a projection of resolved state, so the revision is its identity (ADR-003); viewport state is pure transform state captured per frame (Renderer Contract §6.3) and is already excluded from scene requests by the implemented R1-P2-02 rule — r3 made that implicit rule an explicit identity; a per-Map persistent cache would need its own invalidation authority, which `SceneContentIdentity` already provides; every request re-runs the projection, so no relabelling question ever arises.
- **Impact:** no persistence; no change to the PRA-01 publication machinery or to `PresentationContextCanonicalizer` (the ContextFingerprint keeps including the generation); one new derived identity value; an Application boundary extension that mints the typed revision identity.
- **Acceptance:** SCN-027…034, SCN-041…043; existing `R1P2_02_*` viewport-generation tests remain valid.

### D5 — How are geographic and local coordinates isolated?

- **Problem & impact:** a fictional world must never be silently given Earth longitude/latitude semantics (geometry baseline §4; ME-05-04 §2.1); conversely, real-geography maps must not get planar formulas applied to angular coordinates (ME-05-04 §7.2).
- **Options:** (A) one global coordinate interpretation (lat/lon everywhere); (B) typed coordinate spaces + immutable Spatial Reference binding, V1 LocalCartesian only.
- **Recommendation:** **B** (§5.4): the four-space typed pipeline (Domain / Map / Viewport / Device — Renderer Contract §4.1, ME-05-04 §3); the scene declares map space and does not restate unit/axis — interpretation is pinned by the snapshot's context and revision provenance; the Domain → Map step is the identity in V1; `Geographic` / `Projected` references are out of V1 and require the formal conversion workflow (ownership contract §3 rule 6) and the angular ground-error policy (companion N5) before any scene consumption.
- **Rationale:** isolation by binding beats isolation by copied metadata — the immutable definition cannot drift from the coordinates that cite it; `NotConfigured` projection stays honest (M1 Profile §3.3) because the identity transform is not a geographic projection; scene-level re-validation of axis/unit would duplicate Domain authority.
- **Impact:** Presentation references no platform or geo types (SCN-012); the renderer consumes map-space coordinates only through the camera transform, converting to the backend format in pixel space; the numeric conversion from stored decimals is governed by the companion contract §8.
- **Acceptance:** SCN-012, SCN-014, SCN-037; CRS-001/002/013 on the Domain side.

## 14. Revision history and review response

### 14.1 r4 response to the second independent review of r3

| Review item | Finding | Disposition |
|---|---|---|
| **SCN-R4-01** | `SceneContentFingerprint` was an empty struct; encoding of inputs was incomplete; no pinned vectors. | §5.6 fully defined: the value type (private 32-byte field, `IsValid`, byte-wise `Equals`, FNV-1a `GetHashCode`, hex `ToString`, defensive `TryCopyTo`, no array escape, default invalid and constructor-rejected); the byte-exact encoding table (kind tags, u32 LE schema and counts, binary64 LE coordinates with −0 normalization, flags, RGBA, widths/radius, length-prefixed background token); **three pinned vectors SCN-V1/V2/V3 with exact byte streams and SHA-256 digests** computed from the encoding (fixture requirements SCN-019/040). |
| **SCN-R4-02** | `Evaluated` was used while the M1 Profile reserves it; the identity was a string; consistency with `SceneItemSource.RevisionId` was undefined. | §6.2.1: authorization fixed to the Application boundary minting from `ReadActiveState`; new typed `MapInitialStateRevisionIdentity` (Application.Abstractions) replaces the string with the canonical encoding unchanged (canonicalizer schema stays 1); assembler cross-checks result identity **and every item's** provenance revision; both states' assembly behavior tabulated; minimal amendment text for the M1 Profile provided (§14.4). M1 blank-scene legality unchanged. |
| **SCN-R4-03** | The interaction of generation change, in-flight completion, stale publication and reuse with PRA-01 was underspecified. | §6.2.2: a case table resolving each named situation against unchanged PRA-01 §6/§7.2 semantics — mid-flight pan publishes (desired unchanged), newer request supersedes with retention of the published snapshot, old-fingerprint results publish only while desired, **cross-fingerprint payload reuse is forbidden in V1** (no relabelling; every request re-runs the projection). PRA-01 §5.2 is **not** modified in V1; the exact minimal amendment text for the future reuse case is provided in §14.4. New tests SCN-041/042/043. |
| **SCN-R4-04** | `Expand(0)` behavior was unspecified. | §5.5: `Expand(0)` returns the same value with every field identical (no rounding operations); `m > 0` outward-rounded; `m < 0` rejected; `Empty` stays `Empty`; fill-only/unstroked items get `RB = GB` exactly via the identity. New test SCN-038. |
| **SCN-R4-05** | Record equality over collection properties was a latent hazard left to comments. | §5.2: an explicit type/equality matrix — items are sealed classes with base-defined equality (runtime type ∧ `ItemId` ∧ `ContentFingerprint`); geometry containers are sealed classes with reference identity by design; `SceneStyle` keeps record equality legitimately (scalar-only); value types unchanged; no compiler-generated equality over collections remains anywhere. Test SCN-036 rewritten to verify the matrix. |

### 14.2 Changes from r3 to r4

| Area | r3 | r4 |
|---|---|---|
| Fingerprint type | empty `readonly record struct` placeholder | full value type with validity, equality, hash, hex form, defensive copy (§5.6) |
| Fingerprint encoding | prose sketch | byte-exact encoding table + three pinned SHA-256 vectors (SCN-V1/V2/V3) |
| `Evaluated` identity | plain string | typed `MapInitialStateRevisionIdentity` (Application.Abstractions); authorization and per-item consistency defined (§6.2.1) |
| Publication/refresh | rules S1–S5 without interleaving semantics | case table for generation changes, in-flight completion, supersession and reuse (§6.2.2); reuse forbidden in V1 |
| PRA-01 §5.2 | "refines" (unclear) | explicitly unmodified in V1; future amendment text drafted (§14.4) |
| Equality semantics | records with collection properties | explicit type/equality matrix (§5.2) |
| `Expand(0)` | unspecified | identity; negative rejected; `Empty` preserved (§5.5) |
| Tests | SCN-001…037 | SCN-001…043 (new: 038–043; updated: 019, 034–036) |

### 14.3 Parent-contract amendment notes (PROPOSED — NOT APPLIED)

> **Hard precondition (r5 — SCN-R5-02):** Note 1 below is a **blocking upstream dependency of WP-40-B1**. WP-40-B1 must not start until the M1 Profile carries this amendment and it has passed independent review. Its presence in this contract does not make it applied; the M1 Profile itself remains the evidence of application. The amendment text must establish, at minimum: `NotEvaluated` remains restricted to the blank-scene path; `Evaluated` is minted only by Application from the authoritative `MapInitialStateService.ReadActiveState` result; the typed revision identity's assembly home (evidence in §15.4: `WorldView.Application.Abstractions`); Presentation never constructs an `Evaluated` identity; and the content-scene assembler's admission rules (§6.2.1's table).

**Note 1 — M1 Profile §3.2 (WorldStateRevision).** Proposed addition at the end of §3.2, as a new numbered rule after rule 6:

> 7. The content-projection work package (DESIGN-SCENE §6.2) is authorized to construct `Evaluated` for time-zero content scenes. The authorization source is the Application boundary only: it mints a `MapInitialStateRevisionIdentity` from the authoritative `MapInitialStateService.ReadActiveState` result and passes it into the Presentation context. Presentation code never constructs an `Evaluated` state itself. M1's blank-scene path continues to use `NotEvaluated` and is unchanged; rule 2's serialization distinctions continue to apply (`Evaluated` remains distinguishable from `NotEvaluated` in the canonical encoding, whose schema stays 1).

**Note 2 — PRA-01 V0.1.** No text change is required in V1: the context field semantics (§2.1), the never-relabel rule (§3.2), fail-closed assembly (§5.2) and atomic publication (§6.2) all remain exactly as written; this contract only adds assembly-time validity checks and defines when requests are issued. The following minimal amendment is **drafted for the future package that first introduces viewport-dependent subsystem outputs** (PRA-04 or PRA-05), to be applied there, not now — proposed addition to PRA-01 §5.2:

> A coordinator may satisfy part of one assembly from a previously computed subsystem result, provided the result is re-stamped at request time: the new envelope is created for, and stamped with, the fingerprint of the request that assembles it, and the coordinator records the original computation identity in the result's diagnostics. Silent relabelling (PRA-01 §3.2) remains forbidden; a re-stamp without the recorded provenance is a contract violation. The key for deciding whether recomputation can be skipped is documented by the owning subsystem contract (for the map content scene: DESIGN-SCENE `SceneContentIdentity`).

### 14.4 Unresolved issues

| Issue | Why unresolved | Owner / next gate |
|---|---|---|
| Result reuse across generations (rule S5 mechanism + Note 2) | No viewport-dependent subsystem exists yet; building the mechanism now would be speculative | The first such package (PRA-04 or PRA-05), applying the §14.3 amendment |
| Per-item degradation policy for invalid items | Needs evidence from real content after WP-40-B1 | After WP-40-B1 |
| Application boundary shape around `MapInitialStateRevisionIdentity` | The type and minting source are fixed here; the exact use-case plumbing belongs to WP-40-B1's design | WP-40-B1 |
| Applying the parent-contract notes | **Note 1 is a WP-40-B1 hard precondition (r5)**: it must be applied to the M1 Profile and independently reviewed before WP-40-B1 starts; Note 2 only by the first viewport-dependent package | Product owner's go-ahead, then the M1 Profile amendment + review |
| FNV-1a hash constant/offset basis pinning | **Resolved in r5 (§15.3)**: FNV-1a 64 (offset `0xCBF29CE484222325`, prime `0x100000001B3`) over the 32-byte digest; fold = `u32(h ^ (h >> 32))`; pinned vector for SCN-V1's digest: FNV-64 = `0x8CD347210527CC3D`, folded u32 = `0x89F48B1C` (int32 `-1980462308`) | Closed; fixture corpus adopts the pinned values |

### 14.5 Sign-off readiness

| Ready to sign now (design-level; no implementation) | Still requires product decision / follow-up |
|---|---|
| Scene schema types + equality matrix (§5.2); bounds GB/RB with `Expand` rules (§5.5) | Per-item degradation policy (post-WP-40-B1 evidence) |
| Content fingerprint: type contract, byte-exact encoding, pinned vectors SCN-V1/V2/V3 (§5.6) | Applying Note 1 to the M1 Profile (at WP-40-B1 start, with product go-ahead) |
| Content identity vs viewport generation; request/publication case table; reuse prohibition (§6.2.2) | Rule S5 mechanism + PRA-01 §5.2 amendment (first viewport-dependent package) |
| Typed revision identity, authorization and consistency checks (§6.2.1) | WP-40-B1 application plumbing for the identity type |
| Empty/blank-scene semantics unchanged (M1 legality preserved) | Applying the M1 Profile amendment — now a WP-40-B1 hard precondition (§15.5) |

## 15. r5 revision history and review response

### 15.1 Response to the third independent review of r4 (SCN-R5-01…02)

| Review item | Finding | Disposition |
|---|---|---|
| **SCN-R5-01** | `SceneContentIdentity` was only a prose sketch ("SHA-256 over a canonical serialization of every context field except ViewportGeneration") — not independently implementable or verifiable. | §6.2.3 defines the complete byte-exact encoding `SCID/1`: the `SCID` domain-separation header with `u32 LE` schema version; field order identical to `PresentationContextCanonicalizer` schema 1 with `ViewportGeneration` omitted; every field's width, byte order and null/present encoding tabulated (including the Guid form and the typed `Evaluated` string form); SHA-256 scope; and fail-closed unknown-schema handling. **Four pinned vectors SCID-V1…4 with full canonical byte streams and SHA-256 digests** are fixed in §15.2, independently computed and re-verified (digest recomputed from the published hex strings), including SCID-V1's gen7/gen8 same-identity / different-ContextFingerprint relation. |
| **SCN-R5-02** | The typed identity's assembly home (`WorldView.Application.Abstractions`) was asserted without ProjectReference evidence; the M1 Profile amendment remained a soft draft. | §15.4 records the verified dependency graph from the actual project files: `WorldStateRevision` lives in WorldView.Presentation; Presentation → Application ProjectReference exists; Application references only Domain — **no cycle, no reverse dependency**; r4's placement is legal without new projects or abstractions. **The M1 Profile §3.2 amendment is now registered as a WP-40-B1 hard precondition** (§12 item 1, §14.3), marked PROPOSED — NOT APPLIED: WP-40-B1 must not start until the M1 Profile carries the amendment and it has passed independent review. |

### 15.2 Pinned SceneContentIdentity vectors (SCID-V1…4)

Base context (all vectors unless a row varies it):

| Field | Value |
|---|---|
| MapId | `00010203-0405-0607-0809-0a0b0c0d0e0f` |
| BranchId | absent (root history) |
| RootHistoryId | `10111213-1415-1617-1819-1a1b1c1d1e1f` |
| HistoricalTime | DayNumber 0, OffsetSeconds 0 (`HistoricalTime.Epoch`) |
| WorldStateRevision | `Evaluated(aabbccdd-eeff-0011-2233-445566778899)` |
| Projection | `NotConfigured` |
| StyleToken / FontToken | `BuiltinNeutralStyle/v1` / `BuiltinFontBaseline/v1` (the actual `PresentationTokens` constants) |
| SceneAssemblerVersion | 2 |
| ViewportGeneration | 7 and 8 (SCID-V1 only) — excluded from the identity by definition |

| ID | Variation vs base | Canonical byte stream (hex) | SHA-256 | Required relation |
|---|---|---|---|---|
| SCID-V1 | none (gens 7 vs 8) | `5343494401000000030201000504070608090a0b0c0d0e0f00131211101514171618191a1b1c1d1e1f000000000000000000000000022400000061616262636364642d656566662d303031312d323233332d34343535363637373838393901160000004275696c74696e4e65757472616c5374796c652f7631160000004275696c74696e466f6e74426173656c696e652f763102000000` (151 bytes) | `239e8413d27bc5bd048faa08e5ea43757c4f51d70be202d64389f09dad1c434c` | identity(gen 7) = identity(gen 8) = this digest; **ContextFingerprint differs**: gen 7 → `9363eb9a150f92c461bb7508d9217e389a5aa480da6be64878da247a39858808`, gen 8 → `061985195a686b1b1cc27c57a1bc403bd66fd9c0e42d8a51aa7a3ba349063e6f` (context streams per `PresentationContextCanonicalizer` schema 1, including the generation) |
| SCID-V2 | MapId → `0f0e0d0c-0b0a-0908-0706-050403020100` | `53434944010000000c0d0e0f0a0b0809070605040302010000131211101514171618191a1b1c1d1e1f000000000000000000000000022400000061616262636364642d656566662d303031312d323233332d34343535363637373838393901160000004275696c74696e4e65757472616c5374796c652f7631160000004275696c74696e466f6e74426173656c696e652f763102000000` (151 bytes) | `a11b298269392a15cf87c81fafb4cd6a59ca809c4c116ab9d39d058d68ebd1b3` | ≠ SCID-V1 |
| SCID-V3 | WorldStateRevision → `NotEvaluated` | `5343494401000000030201000504070608090a0b0c0d0e0f00131211101514171618191a1b1c1d1e1f0000000000000000000000000101160000004275696c74696e4e65757472616c5374796c652f7631160000004275696c74696e466f6e74426173656c696e652f763102000000` (111 bytes) | `d9f3b305579927b60d69ea70d8938f2c8f37e42191167175f89fa027f3852b22` | ≠ SCID-V1 |
| SCID-V4 | Projection → `Configured("map.projection.identity/v1", "1")` | `5343494401000000030201000504070608090a0b0c0d0e0f00131211101514171618191a1b1c1d1e1f000000000000000000000000022400000061616262636364642d656566662d303031312d323233332d343435353636373738383939021a0000006d61702e70726f6a656374696f6e2e6964656e746974792f76310100000031160000004275696c74696e4e65757472616c5374796c652f7631160000004275696c74696e466f6e74426173656c696e652f763102000000` (186 bytes) | `0908b9d31372dc7ad808d4cedaec1ef8cde08e9e897931c7dd078013f2bb62a1` | ≠ SCID-V1 |

All digests were computed with an independent SHA-256 implementation over the published hex byte streams and re-verified after the tables were written; the fixture corpus must reproduce them on Windows and macOS, Debug and Release (SCN-019/040 extended to the identity vectors).

### 15.3 FNV-1a fold pin (closes the §14.4 item)

`SceneContentFingerprint.GetHashCode` = FNV-1a 64-bit (offset basis `0xCBF29CE484222325`, prime `0x100000001B3`) over the 32 digest bytes, folded by `u32(h ^ (h >> 32))`, then read as int32. Pinned vector: over SCN-V1's digest `f966da7501344f8a0bc93e74d14cf42383a0dc0a9793ecff6853fdb904af4070` — FNV-64 = `0x8CD347210527CC3D`; folded u32 = `0x89F48B1C`; int32 = `-1980462308`.

### 15.4 Dependency evidence (SCN-R5-02)

Verified from the repository's project files and type definitions — not inferred from namespaces:

| Question | Evidence |
|---|---|
| Where is `WorldStateRevision` defined? | `WorldView/src/WorldView.Presentation/Identity/WorldStateRevision.cs` — assembly **WorldView.Presentation**; referenced only by Presentation files (`PresentationContext.cs`, `PresentationContextCanonicalizer.cs`, `PresentationContextFactory.cs`). |
| Where is `PresentationContext` defined? | `WorldView/src/WorldView.Presentation/Identity/PresentationContext.cs` — same assembly. |
| Where do `WorldView.Application.Abstractions` types physically live? | In the **WorldView.Application** project: `WorldView/src/WorldView.Application/Abstractions/*.cs` (`IAssetStore.cs`, `IPackageDatabaseFactory.cs`, `IRecentProjectsStore.cs`, …). `PresentationContextFactory` already consumes `ValidatedWorkspaceContext` from that namespace (`using WorldView.Application.Abstractions;`), so the Presentation → Application.Abstractions direction is exercised by shipped code today. |
| Project references | `WorldView.Presentation.csproj`: `<ProjectReference Include="..\WorldView.Application\WorldView.Application.csproj" />` (its header comment states Presentation consumes only Application-provided, Domain-validated context). `WorldView.Application.csproj`: only `<ProjectReference Include="..\WorldView.Domain\WorldView.Domain.csproj" />`. `WorldView.Domain.csproj`: no project references. |
| Reverse dependency / cycle? | None: Application's csproj contains no reference to Presentation; Domain references no project. Adding `MapInitialStateRevisionIdentity` to `WorldView.Application.Abstractions` keeps the graph `Domain ← Application ← Presentation` acyclic. |
| Verdict | r4's placement is **legal with zero new projects or abstraction layers**: `WorldStateRevision.Evaluated` (Presentation) can take the typed parameter; the identity authority stays in Application; Presentation only receives it. No change to r4 was needed; this section is the evidence. |

### 15.5 r5 open items

| Issue | Why unresolved | Owner / next gate |
|---|---|---|
| M1 Profile §3.2 amendment application | PROPOSED — NOT APPLIED (§14.3); **hard precondition for WP-40-B1** | Product owner → M1 Profile amendment → independent review |
| Cross-platform `Guid.ToByteArray()` stability | Relies on the existing canonicalizer precedent; mechanically re-verified by the SCN-019/040/SCID cross-platform runs | WP-40-B1 fixture corpus |
| Carried from §14.4 | Result-reuse mechanism (rule S5 + Note 2, first viewport-dependent package); per-item degradation policy; WP-40-B1 application plumbing for the identity type | As listed in §14.4 |

### 15.6 Changes from r4 to r5

| Area | r4 | r5 |
|---|---|---|
| SceneContentIdentity | prose sketch | byte-exact `SCID/1` encoding + header/version/null rules + SCID-V1…4 pinned vectors (§6.2.3, §15.2) |
| Typed identity placement | asserted | ProjectReference-level evidence recorded; legal, unchanged (§15.4) |
| M1 Profile amendment | soft draft note | WP-40-B1 **hard precondition**, PROPOSED — NOT APPLIED (§12 item 1, §14.3, §15.1/§15.5) |
| FNV fold | open item | pinned vector; §14.4 row closed (§15.3) |
| Sections revised under rule 二.8 | — | header, §6.2 (intro + new §6.2.3), §12 (item 1), §14.3, §14.4 (two rows), §14.5 (one row), new §15 — each directly required by SCN-R5-01/02; all other r4 content, including §14 history, untouched |
