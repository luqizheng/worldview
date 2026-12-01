# DESIGN-SCENE — Immutable SceneItem and Style Contract V0.1

- Version: 0.1 (revision **r10**, 2026-12-01 — clarifies the Map Extent → Profile Adoption → WP-40-B1 dependency chain and corrects the cross-platform Guid verification status; no SceneItem schema, identity, fingerprint vector, rendering or lifecycle semantics changed; §3 and dependency references remain aligned with DESIGN-EXTENT r10; §20 added)
- Date: 2026-12-01 (r1 2026-11-29; r2–r8 2026-11-30; r9 2026-12-01)
- Status: READY FOR INDEPENDENT DESIGN REVIEW (r10 dependency/evidence clarification) — scene decisions remain design-only; WP-40-B1 is gated by Map Extent implementation, Profile Adoption and the M1 Profile §3.2 amendment
- Work package: DESIGN-EXTENT + DESIGN-SCENE (plan.md §10 execution queue, order #10)
- Baseline: master `be78741f29e7c46ddca1fdc1a19d4ea7b47bb08b` (PR #58 merged at `20d6c81`, head `4d36eea`); R7 design HEAD `bafbcfbe90199d0de0a51f6c7207f8158bc02b50`; review history on `design/extent-scene-contracts` (r2 `c15fac2`, r3 `f1437f8`, r4 `4b5a886`, r5 `1fbc3ce`, r6 `96b83f6`, r7 `bafbcfb`; r8 is delivered on top of `bafbcfb`). All §2 code facts were re-verified at this SHA for r3, again for r6 (§16.4), again for r7 (§17.3) and again for r8 (§18.3); r4–r8 changes are design-only.
- Depends on: PRA-01 Presentation Context & Immutable Scene Snapshot Contract V0.1; PRA-01 M1 Implementation Profile V1; Renderer Contract & Scene Model V0.1; PRODUCTION_RENDERER_ARCHITECTURE V0.2; Spatial Reference Ownership Contract V1; ME-05-04 V0.1; FOUNDATION-01 time-zero contract V1.0; DESIGN-EXTENT contract V0.1 (r10)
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
| DESIGN-EXTENT V0.1 r10 | Map Extent is complete state per revision (declared / undeclared); scene bounds ≠ Map Extent; the numeric model (quantum as p-grid spacing with an on-grid-only adjacent-coordinate rule and explicit off-grid-boundary handling, rounding error, per-coordinate decimal → binary64 conversion error, render approximation error) is defined there in §8. |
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

Every collection is length-prefixed by its count, so the byte stream is unambiguous under concatenation — no separators or escaping are needed. Every `u32` field in this table encodes a non-negative value below 2^31 as 4-byte little-endian — the same convention as SCID/1's length rule (§6.2.3) — so signed and unsigned 32-bit decoders read every legal stream identically. The digest is `SHA-256` over exactly this byte stream.

**What is excluded.** `ItemId`, `MapId`, `ObjectIdentityId`, `GeometryComponentId`, `RevisionId`, layer/order keys and bounds are identity, provenance, placement or derived data — not content — and are not encoded. The style block covers every `SceneStyle` field, so any style change that affects rendering changes the fingerprint. Two Assets differing only in envelope metadata but carrying the same geometry body project to items with the same fingerprint — correct, because their renderable content is the same.

**Pinned test vectors (r4).** The following byte streams and digests are part of this contract; the fixture corpus must reproduce them exactly (SCN-019/040) on Windows and macOS, Debug and Release:

| ID | Item | Byte stream (hex) | SHA-256 |
|---|---|---|---|
| SCN-V1 | point at (1.5, −2.0); fill none; stroke RGBA(48, 96, 144, 255) (r6 correction: r5's prose said RGBA(30, 60, 90, 255); the pinned stream's stroke bytes are `306090ff` = 48/96/144/255 — stream and digest unchanged, §16.2); width 0.25; radius 1.5 | `0101000000000000000000f83f00000000000000c00001306090ff000000000000d03f000000000000f83f` (43 bytes) | `f966da7501344f8a0bc93e74d14cf42383a0dc0a9793ecff6853fdb904af4070` |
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

**Derivation rule.** `SceneContentIdentity = SHA-256(EncodeIdentity(context))`, where `EncodeIdentity` writes **exactly the same fields, in the same order, with the same per-field encodings** as `PresentationContextCanonicalizer` schema 1, with exactly two differences: (a) the stream is prefixed by the domain-separation header `[ASCII "SCID" (4 bytes)][i32 LE identity schema version = 1]` (the canonicalizer instead begins with its `[i32 LE context schema = 1]`); (b) the `ViewportGeneration` field is **omitted**. Because every field encoding is fixed-width or self-delimiting (length-prefixed strings) and independent of stream position, removing one field shortens the stream without changing any other field's bytes — exclusion cannot corrupt the remaining encodings. No string concatenation, no `ToString`-of-objects, no JSON and no undefined serialization participates.

| Field (in stream order) | Encoding |
|---|---|
| header | ASCII `S`,`C`,`I`,`D` (4 bytes) + `i32 LE` identity schema version (= 1) |
| MapId | 16 bytes — `Guid.ToByteArray()`: for the textual form `d1-d2-d3-d4-d5` (8-4-4-4-12 hex digits) the byte sequence is LE(`d1`) ‖ LE(`d2`) ‖ LE(`d3`) ‖ bytes(`d4`) ‖ bytes(`d5`) — the exact mixed-endian form the existing canonicalizer pins. The encoding is deterministic and must be identical on Windows/macOS; actual cross-platform verification remains an explicit gate under SCN-019/040/043 and is not claimed complete by this design-only revision. Implementations in other languages must reproduce exactly this order, not their platform's native GUID serialization; any other byte order changes the digest and is a contract violation |
| BranchId | `u8` flag `0x00` = absent (root history) / `0x01` = present + 16 bytes as MapId |
| RootHistoryId | 16 bytes as MapId |
| HistoricalTime | `i64 LE` `DayNumber` + `i32 LE` `OffsetSeconds` (canonical domain precision; null never occurs — resolution guarantees a value) |
| WorldStateRevision | `u8` category `0x01` = `NotEvaluated` (no payload) / `0x02` = `Evaluated` + string = UTF-8 of `RevisionIdentity.ToString()` (§6.2.1) — the identity's one text form `Guid.ToString("D")`: **exactly 36 ASCII characters** (32 lowercase hex digits + 4 fixed hyphens), UTF-8 → **exactly 36 bytes**, length prefix **36** (r6 correction of r5's "32 lowercase hyphenated hex chars"; the pinned vectors' streams already carry the 36-byte form and prefix `0x24` — streams and digests unchanged) |
| Projection | `u8` category `0x01` = `NotConfigured` (no payload) / `0x02` = `Configured` + string DefinitionId + string DefinitionVersion |
| StyleToken | string |
| FontToken | string |
| SceneAssemblerVersion | `i32 LE` |

**Identity admission at the SCID/1 entry (r8 — R8-02/R8-04).** The `WorldStateRevision` row above consumes **only** the `MapInitialStateRevisionIdentity` held by `Evaluated`; the encoder never accepts a raw `Guid`, a string, or a UI/cache value as the authority. A null identity is rejected with a typed failure before any byte is emitted (SCN-045, SCN-055). Because the identity's construction entry is non-public (§6.2.1), there is no path from Presentation to a fabricated authoritative identity reaching the encoder. The `0x02` category byte, the `i32 LE` length prefix `0x24` and the 36-byte lowercase D-form text are **unchanged**: r8 moves no encoding byte and introduces no new GUID text format (SCN-056).

**Integer and string conventions (r6 — SCN-R6-01).** All multi-byte integers in this schema are **signed two's-complement little-endian** (`i32` = 4 bytes, `i64` = 8 bytes); the flag/category fields are single raw bytes (`u8`, values `0x00`–`0x02`). The `string` rule is normative: `string` = `[i32 LE byte length][raw UTF-8 bytes]`, where

- the length is the **UTF-8 byte count**, never a character (UTF-16 code unit or code point) count;
- the length is **non-negative** and, in SCID/1, **bounded by the SCID/1 encoder's own input validation**: a string whose strict UTF-8 encoding is 0 bytes, or more than **65,535 bytes**, is rejected with a typed failure **before any byte is emitted** (rules below). r6 described the bound as a property of the fields; that was imprecise — the bound is **not** inherited from the canonicalizer (whose `WriteString` writes `[int32 LE][UTF-8 bytes]` with no limit, verified at master `be78741`) and is **not** proven by the token constructors; it is enforced by the SCID/1 encoding entry point itself (r7 — SCN-R6-F02). The V1 strings (the 36-byte identity form, `Configured`'s DefinitionId/DefinitionVersion, StyleToken, FontToken) are all far below the bound — the pinned vectors' longest string is 36 bytes — but that is an observed property of V1's actual values, never an assumption the encoder may rely on;
- because every legal length is non-negative and below 2^31, **the signed (`i32`) and unsigned (`u32`) readings of the length field coincide on every legal stream** — a decoder in another language may read the field either way and accept identical bytes; encoders must emit 4 little-endian bytes of the non-negative count. This is exactly the existing canonicalizer's `int32 LE` prefix; r5's `u32 LE` described the same bytes with a differently typed reading — clarified in r6, **not changed**;
- **no Unicode normalization** (no NFC/NFD/NFKC/NFKD) and **no case folding** is applied by any encoder or decoder; identity tokens are compared byte-exact, so two visually equal strings with different encodings are different identities by contract;
- **null, empty and default:** a `null` and an "absent/default" state never reach the string rule — field presence is carried by the flag/category bytes, so a null and a value can never share an encoding. The strings that do reach it (`Evaluated`'s 36-byte identity form, `Configured`'s DefinitionId/DefinitionVersion, StyleToken, FontToken) are non-empty by their construction rules, and the SCID/1 encoder rejects an empty string independently (rules below); a zero-length string is therefore produced by no V1 encoder, and an implementation that encounters one in a stream must **fail closed** (treat it as a defect), not decode it silently;
- the same byte-level convention (non-negative values below 2^31, 4-byte little-endian, signed and unsigned readings coincide) governs the `u32` count/length fields of the scene-content encoding (§5.6); the SCID/1-specific 65,535-byte bound is **not** carried over to those count fields (boundary statement below).

**SCID/1 string input-validation rules (r7 — SCN-R6-F02).** The SCID/1 encoding entry point validates every string it is given, before encoding, and fails closed on invalid input. These rules belong to **SCID/1 alone**:

1. **Strict UTF-8 encoding.** The string is encoded with **strict**, error-checking UTF-8. Unpaired high or low surrogates are invalid input: they are rejected with a typed failure before any byte is emitted. The runtime's lossy default must not be relied upon — .NET's default `Encoding.UTF8` silently substitutes the replacement character `U+FFFD` for an unpaired surrogate (verified on Windows .NET: `[char]0xD800` encodes as `EF BF BD`), which would silently change the identity; Python's lenient mode substitutes `?`. Substitution, truncation and re-encoding after the fact are forbidden; `U+FFFD` is never treated as a repair. Implementations in other languages must reject the same inputs — a lone surrogate is not valid text to encode, whatever the platform's fallback does.
2. **Byte-count length.** The length prefix is the count of the strictly encoded UTF-8 bytes — never a UTF-16 code-unit count and never a code-point count.
3. **Legal length range 1…65,535 bytes.** Zero bytes (empty string) and more than 65,535 bytes are both rejected with a typed failure — no truncation, no silent clamp, no substitution. Absence of an optional field is expressed only by the presence/category flag bytes, never by an empty-string encoding.
4. **Validation precedes encoding.** The validating pass (strict encoding + length check) produces exactly the bytes that are emitted; no second, different encoding may follow a successful validation.
5. **No normalization, no case folding** (the r6 rule, unchanged): strings differing only in Unicode normalization form or case are different bytes and different identities.
6. **Cross-language determinism.** Every conforming implementation produces identical UTF-8 bytes for the same input and rejects the same invalid inputs (empty, oversized, surrogate-bearing).

**Boundary with `PresentationContextCanonicalizer` / ContextFingerprint schema 1 (r7 — SCN-R6-F02).** The rules above are SCID/1's own input contract: they are **not** retro-injected into ContextFingerprint schema 1. The canonicalizer's schema stays 1; its `WriteString`, its byte streams, its ContextFingerprint vectors and the legality rules of its existing inputs remain exactly as shipped. If implementations share field-encoding code between SCID/1 and the canonicalizer, the shared logic must leave the canonicalizer's behavior untouched — the strict validation exists only as a precondition at SCID/1 call sites — and any future change to a shared field's encoding must bump the identity schema version and the content assembler version together (§8 rule 4). The 65,535-byte bound is likewise SCID/1-specific and does not apply to §5.6's count fields. Every existing legal input produces identical bytes under both contracts; the pinned vectors of §5.6 and §15.2 are unchanged by r7 (re-verified, §17.2).

SHA-256 is computed over the entire stream including the header. This encoding is independent of the Domain's `CanonicalJson` (which is JSON-shaped); the identity is a binary digest contract of its own, defined only by this table. **Reuse boundary (r6):** the identity owns its own schema (`SCID`) but reuses the canonicalizer's per-field encodings field-for-field; it neither invokes nor modifies `PresentationContextCanonicalizer`, whose schema stays 1 and whose ContextFingerprint keeps including `ViewportGeneration`. Any future change to a shared field's encoding must bump the identity schema version and the content assembler version together (§8 rule 4), so two encodings of different schema versions can never meet in a comparison.

**Version and unknown-schema handling.** The identity is never persisted; it exists only to be compared within one process by the coordinator and assembler. The identity schema version is bound to the content assembler version: any change to the field set or encodings bumps both together (§8 rule 4), so two encodings of different schema versions can never meet in a comparison. If an implementation ever holds an identity whose header version it did not emit, that is a defect: fail closed — treat it as a mismatch and reject the assembly; comparing byte streams across schema versions is forbidden.

#### 6.2.1 Evaluated: authorization, type and consistency (SCN-R4-02)

**Authorization source (r8 — R8-04).** The authoritative revision identity for the content projection is obtained **only** from the Application's authoritative, fail-closed read path: `MapInitialStateService.ReadActiveState(projectId, mapId)` → `Snapshot.Revision.RevisionId`; the Application boundary mints a `MapInitialStateRevisionIdentity` from that result through the non-public entry defined below (R8-02). Presentation receives that identity and wraps it into `WorldStateRevision.Evaluated` **as presentation state only** (R8-03); it never creates a GUID, generates a RevisionId, queries persistence, infers a revision, converts an arbitrary string into an authoritative identity, or constructs one from a UI selection or cache (the existing "Presentation must not become the authority" rule, unchanged in substance).

**R8-01 — assembly ownership, verified from the project files.** `WorldView.Application.Abstractions` is **a namespace inside the `WorldView.Application` assembly**, not an independent assembly: `WorldView/src/WorldView.Application/Abstractions/*.cs` all declare `namespace WorldView.Application.Abstractions;` and there is no `WorldView.Application.Abstractions.csproj` in the solution (§18.3). The identity type is therefore held by the Application assembly that also owns the authoritative read path. `WorldView.Presentation.csproj` references `WorldView.Application.csproj`; `WorldView.Application.csproj` references only `WorldView.Domain.csproj`; `WorldView.Domain.csproj` references no project. No new dependency is introduced: the existing `Presentation → Application` direction is used as-is and no `Application → Presentation` reference is added; the identity stays in the Application-owned namespace, so the strict chain `Domain → Application → Presentation` is preserved (§18.3).

**Typed identity — no strings, and no public construction (r6 — EXT-R6-01; r7 — SCN-R6-F01; r8 — R8-02).** A new Application-owned type replaces the raw string; its shape remains the r7 **sealed `record` reference type** (R7 conclusion 5), and r8 only moves its construction entry behind a non-public boundary. The type is a public result type for Presentation to **read and pass**, never to mint:

```csharp
// Assembly: WorldView.Application
// Namespace: WorldView.Application.Abstractions
public sealed record MapInitialStateRevisionIdentity
{
    public Guid Value { get; }

    // private: no outside caller, including any Presentation caller, can mint an identity.
    private MapInitialStateRevisionIdentity(Guid value)
    {
        if (value == Guid.Empty)
            throw new ArgumentException(
                "Revision identity cannot be empty.",
                nameof(value));

        Value = value;
    }

    // internal, NOT public: the sole construction entry, callable only from the
    // WorldView.Application assembly (and explicitly declared test friend assemblies).
    internal static MapInitialStateRevisionIdentity FromAuthoritativeRevision(Guid revisionId)
        => new(revisionId);

    public override string ToString() => Value.ToString("D");
}
```

**Why this closes the R7 gap.** R7 fixed the *source* of the revision id in prose but exposed a `public` constructor, so any Presentation caller could call `new MapInitialStateRevisionIdentity(guid)` and the authority boundary existed only by convention. In r8 the constructor is `private` and the single factory is `internal`: CLR accessibility — not documentation — rejects Presentation callers. No public static factory is introduced (an `internal` factory is not a public API). There is no public constructor, no public static factory and no public `init` accessor on `Value`; a `with` expression can therefore never change the identity value, and cloning an already-received identity cannot introduce a different authoritative RevisionId. `internal` visibility is also granted to `WorldView.Application.Tests` and `WorldView.Desktop.Tests` by `WorldView.Application.csproj`; these are test-only friend grants, never a production Presentation path, and `WorldView.Presentation` is not a friend.

**Type shape — why a sealed reference type (r7 — SCN-R6-F01; construction restricted in r8 — R8-02).** r6's `readonly record struct` rejected `Guid.Empty` in its constructor — but a C# struct's `default` value never runs a user-defined constructor: `default(MapInitialStateRevisionIdentity)` would be an instance carrying `Guid.Empty`, indistinguishable at the type level from a legal value, whose `ToString()` is the perfectly formed 36-character text `"00000000-0000-0000-0000-000000000000"` — encoding silently, without any error, into a plausible-looking digest (the exact corruption this contract must make unreachable; verified: the struct's validating constructor really is bypassed by `default`, and `Guid.Empty.ToString("D")` really is that 36-character text). Both candidate shapes were evaluated:

| | Option B — r6's `readonly record struct` + `IsValid` + site checks | Option A — sealed `record` class (**chosen**) |
|---|---|---|
| invalid states | a `default` instance exists **inside** the type's value set; validity is not a property of the type, so every consumption site (Evaluated minting, SCID encoding, per-item cross-checks, any future consumer) must remember to reject it | the only absent state is `null` — distinguishable by reference comparison and naturally rejected at each boundary; **every constructed instance is valid** (constructor is the single validation point) |
| validation lifetime | constructor check + `IsValid` protocol repeated at every entry point, held up by discipline | one constructor check; no protocol to enforce; no legal/illegal ambiguity inside one value type |
| complexity | more moving parts (`IsValid`, "must check" contracts at N sites) | simplest shape that makes the invalid state unrepresentable |
| value semantics | built-in | preserved by `record` value equality; the identity is minted once per authoritative read (not per frame, not per item), so allocation cost is irrelevant |
| dependency direction | unchanged (`WorldView.Application.Abstractions`; §15.4 evidence) | unchanged — same assembly home, same direction, no new project or abstraction |

The sealed reference type is chosen: it is the simpler long-term shape and it removes, rather than manages, the coexistence of a legal value and an indistinguishable illegal one inside the same value type. (The struct + `IsValid` pattern remains correct elsewhere in the scene schema where a high-volume payload favors a struct — `SceneContentFingerprint`, §5.6 — and stays exactly as defined there.) **r8 does not change the adopted shape**: the sealed `record` reference type, its record value equality and its D-format `ToString()` are retained (R7 conclusion 5); only the construction entry is restricted.

**Admission rules — fail-closed at every entry (r7 — SCN-R6-F01).**

- **Only the Application authority can mint (r8 — R8-02):** the constructor is `private` and the sole entry is `internal static FromAuthoritativeRevision`; Presentation has no accessible creation path. `Guid.Empty` is rejected at that entry (typed argument exception): an empty identity can never be held by the type.
- `null` is not a valid instance: `WorldStateRevision.Evaluated`'s constructor takes a **non-null** identity and rejects `null` with a typed argument exception; the SCID encoding entry point likewise rejects a null identity and never encodes one — a null and a value never share an encoding.
- No `default` instance can exist (the default of a reference type is `null`); the all-zero identity text `"00000000-0000-0000-0000-000000000000"` is unreachable from this type — there is no code path from the type to that encoding.
- **Evaluated revisions never contain an invalid identity**: the `Evaluated` state holds only the constructor-validated, non-null type.
- **The SCID canonicalizer never serializes an invalid identity**: the encoding consumes only the typed value — never a raw `Guid` or a string — so it cannot receive a value the type has not already validated; a null identity reaching the encoding entry is a typed failure, not an empty-string encoding.

**R8-03 — `Evaluated` is a presentation-state wrapper, not an authority (r8).** `WorldStateRevision.Evaluated` stays in the Presentation assembly (`WorldView/src/WorldView.Presentation/Identity/WorldStateRevision.cs`) and remains part of the Presentation presentation-state model. Its complete responsibility set is:

| `Evaluated` does | `Evaluated` does not |
|---|---|
| receive a valid `MapInitialStateRevisionIdentity` returned by the Application authority | create a GUID or generate a RevisionId |
| reject `null` with a typed argument exception | query a database or any persistence API |
| hold that identity for the lifetime of the presentation state | infer, guess or patch an authoritative revision |
| provide the existing normalized identity text (`ToString()` → D form) to SCID/1 | convert an arbitrary string (UI selection, cache, user input) into an authoritative identity |

**Creating the authoritative identity and wrapping presentation state are two different responsibilities.** The first happens once, in Application, from the authoritative read; the second happens in Presentation, from the already-validated object it received. The constructor signature change from `string RevisionIdentity` to `MapInitialStateRevisionIdentity RevisionIdentity` expresses exactly this split; it does not make Presentation an authority.

**R8-04 — complete data flow (r8).** The contract fixes the following flow; every arrow is a constraint, not a suggestion:

```text
Application
    |
    v
MapInitialStateService
    |
    v
ReadActiveState(projectId, mapId)
    |
    v
Snapshot.Revision.RevisionId
    |
    v
MapInitialStateRevisionIdentity
    |
    | Application 创建（internal FromAuthoritativeRevision；非 public 入口）
    v
返回权威身份对象
    |
    v
Presentation
    |
    v
WorldStateRevision.Evaluated
    |
    v
SCID/1 Canonicalizer
    |
    v
Scene Assembly
```

- The sole authority for `RevisionId` is the Application's formal read result; Application mints the typed identity once from it (no `Guid.NewGuid()` anywhere in this flow).
- Presentation must not create an identity from a UI selection, a cache, or any arbitrary string; it may only wrap the received object into `Evaluated`.
- SCID/1 consumes only the validated identity carried by `Evaluated`; a null identity is a typed failure before any byte is emitted (SCN-045, SCN-055).
- Record value equality of the identity is unchanged: two mintings of the same authoritative `RevisionId` compare equal (SCN-053).

**Serialization form.** The type defines exactly one text form — the parameterless `ToString()`, which returns `Guid.ToString("D")`. Canonical serialization calls exactly that:

```csharp
WriteString(buffer, evaluated.RevisionIdentity.ToString());
```

The D-format text has these normative properties (r6 correction: r5's prose said "32 lowercase hyphenated hex chars" — the D format is 32 hexadecimal digits **plus** 4 hyphens):

- **exactly 36 ASCII characters**: 32 hexadecimal digits in the fixed 8-4-4-4-12 groups, separated by exactly 4 hyphens at fixed positions;
- the hexadecimal digits are **lowercase**;
- UTF-8 encoding of that text is **exactly 36 bytes** (ASCII), so the string's length prefix in any §6.2.3-family encoding is **36** for every revision identity;
- implementations in other languages **must not** substitute a different GUID textual form (uppercase, `"N"`/`"B"`/`"P"` formats, or any locale variant) and **must not** change the 16-byte GUID byte order (§6.2.3) — either deviation changes the canonical bytes and therefore the fingerprints, and is a contract violation, not an alternative encoding.

`WorldStateRevision.Evaluated`'s constructor changes from `string RevisionIdentity` to `MapInitialStateRevisionIdentity RevisionIdentity`, rejecting both `null` and an identity the type has already rejected (`null` is a typed argument exception at this entry too — r7 — SCN-R6-F01). The canonical encoding is **unchanged** — the canonicalizer writes the same UTF-8 `"D"`-format text (§2 item 5) — so `PresentationContextCanonicalizer` keeps schema version 1 and existing context-fingerprint vectors stay valid. The pinned SCID vectors already carry the 36-byte `"D"`-form with length prefix `0x24` (§15.2), which is exactly what this section pins; the r5 streams and digests are unaffected, r7's type-shape change moves no byte (§17.2), and r8's construction-boundary change likewise moves no byte (§18.3): the `Evaluated` constructor only wraps the Application-supplied identity, it does not mint one. The change is a constructor-signature change in unreleased code, permitted under plan.md §2.3.

**Consistency verification.** The content projection result carries the identity it was computed for; the assembler validates (rule S3) that (a) the result's identity equals the expected context identity and (b) **every content item's `SceneItemSource.RevisionId` equals `identity.Value`** — a per-item cross-check, not just an envelope check. An invalid identity (null or empty) can reach none of these checkpoints: it is rejected at the Application boundary's minting entry, at `Evaluated`'s constructor and at the SCID encoding entry (§6.2.1 admission rules) — fail-closed, never silently encoded as the all-zero GUID.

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
| **SCN-044** | Revision identity admission matrix (r7 — SCN-R6-F01) | valid non-empty GUID through the constructor; `Guid.Empty` through the constructor; `null` | valid accepted; `Guid.Empty` rejected by the constructor (typed argument exception); `null` rejected — no `default` instance exists (reference type), so the all-zero text `"00000000-0000-0000-0000-000000000000"` is unreachable from the type |
| **SCN-045** | Invalid identity cannot reach `Evaluated` or the SCID encoding (r7 — SCN-R6-F01) | attempts to construct `Evaluated` with `null`; attempts to hand a null identity to the SCID encoding entry | typed rejection at both entries; no context carries an invalid identity; no partial snapshot; the all-zero GUID text is never emitted |
| **SCN-046** | Identity type change moves no byte (r7 — SCN-R6-F01) | a valid GUID through the sealed record type → `ToString()`; SCID-V1…V4 re-encoded with the typed identity | D-format = 36 lowercase ASCII characters (UTF-8 = exactly 36 bytes); SCID-V1…V4 byte streams and SHA-256 identical to §15.2 (struct → class changes no encoding byte) |
| **SCN-047** | SCID/1 string encoding basics (r7 — SCN-R6-F02) | 1-byte ASCII; `U+4E2D`; `U+00E9`; `U+1F600`; valid surrogate pair `U+10437` | byte-count lengths 1 / 3 / 2 / 4 / 4; each prefix = `i32 LE` of the UTF-8 byte count; the pair encodes as `F0 90 90 B7` |
| **SCN-048** | SCID/1 length bounds (r7 — SCN-R6-F02) | 65,535 UTF-8 bytes; 65,536 bytes; empty string; an absent optional field | 65,535 accepted; 65,536 rejected with a typed failure (no truncation, no clamp); empty string rejected (absence is expressed only by presence flags); absent fields never encode an empty string |
| **SCN-049** | SCID/1 strict encoding (r7 — SCN-R6-F02) | unpaired high surrogate `U+D800`; unpaired low surrogate `U+DC00` | both rejected with a typed failure before any byte is emitted; no `U+FFFD` substitution (the lossy default fallback is not used); the emitted stream never contains `EF BF BD` from substitution |
| **SCN-050** | SCID/1 normalization / case neutrality (r7 — SCN-R6-F02) | NFC `U+00E9` vs NFD `e`+`U+0301`; `A` vs `a` | no normalization, no folding: 2 bytes vs 3 bytes, different streams, different digests; different identities by contract |
| **SCN-051** | SCID/1 boundary with ContextFingerprint schema 1 (r7 — SCN-R6-F02) | existing canonicalizer streams re-encoded through the shared field conventions; §5.6 content encoding exercised | ContextFingerprint streams and digests unchanged (including SCID-V1's gen-7/gen-8 relation, §15.2); canonicalizer schema stays 1; the 65,535-byte bound is not applied to §5.6 count fields |
| **SCN-052** | Identity construction authority (r8 — R8-01/R8-02; test contract A) | reflection/compile probes from a Presentation caller: `new MapInitialStateRevisionIdentity(guid)`, any public static factory, any public `init` accessor; inspect the type's declaring `Assembly` | no public constructor and no public static factory exist on the identity type; construction from Presentation fails to compile; `Value` has no public `init`; the type's assembly is `WorldView.Application` while `WorldStateRevision` is in `WorldView.Presentation` |
| **SCN-053** | Application authoritative minting (r8 — R8-02/R8-04; test contract A) | drive the Application authority path for a known active state: `ReadActiveState(...)` → `Snapshot.Revision.RevisionId` → `FromAuthoritativeRevision`; mint twice for the same revision | the returned identity's `Value` equals the authoritative `RevisionId` exactly; the two mintings are value-equal (record equality); no GUID is generated by Presentation; no other production call site of the internal factory exists (§6.2.1) |
| **SCN-054** | Dependency direction and assembly ownership (r8 — R8-01; test contract D) | architecture test over csproj ProjectReferences and compiled assembly references | `Domain → Application → Presentation` holds; no `Application → Presentation` reference exists; the identity's namespace is `WorldView.Application.Abstractions` inside the `WorldView.Application` assembly — not Presentation, not a separate Abstractions assembly |
| **SCN-055** | No empty/forged identity can reach a legal SCID (r8 — R8-02/R8-03; test contract B) | `Guid.Empty` through the internal factory; `Evaluated(null)`; a null identity to the SCID entry; an arbitrary string/GUID from a UI selection offered to `Evaluated` | typed rejection at every attempt; the text `"00000000-0000-0000-0000-000000000000"` reaches no stream; no public API converts an arbitrary string into an authoritative identity; complements SCN-044/045 |
| **SCN-056** | Encoding compatibility after the boundary change (r8 — R8-02; test contract C) | re-encode SCID-V1…V4 and recompute digests; re-check the ContextFingerprint schema 1 vectors and SCN-V1…V3; reflect `ToString()` | SCID-V1…V4 byte streams and SHA-256 digests byte-identical to §15.2 (151/151/111/186 bytes); ContextFingerprint schema 1 streams/digests unchanged; SCN-V1…V3 unchanged; `ToString()` remains the lowercase 36-character D form; no new GUID text format is introduced |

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

1. **WP-40-B1** implements this schema: Presentation value types (§5), the content projection subsystem fed by the active-revision read path, the **Application boundary extension that mints `MapInitialStateRevisionIdentity` from `ReadActiveState` through the non-public Application-assembly entry fixed in §6.2.1 (r8)** and passes it into the context (§6.2.1), the assembler extension with the content-identity checks (§6.1–§6.2), and the renderer content path in `MapSceneRenderer` (binary64 camera transform → pixel-space backend conversion → Skia), plus SCN-001…056 evidence and Windows/macOS runs — including the pinned-vector fixtures SCN-019/040 and SCID-V1…4 (§15.2). **Hard precondition (r5 — SCN-R5-02): WP-40-B1 must not start until the M1 Profile §3.2 minimal amendment (§14.3 Note 1) has been applied to the M1 Profile and passed independent review.** That amendment is PROPOSED — NOT APPLIED as of this revision.
2. **PRA-03** consumes both bounds per item (culling/pick → `RenderBounds`; snap/geometry/measurement → `GeometryBounds`) and stable IDs; hit-test results map back through `SceneItemSource` to Domain identities.
3. **PRA-04** consumes item layer/order for label-pass integration and is the first likely viewport-dependent subsystem (rule S5 + §14.4 amendment).
4. **PRA-05** consumes (layer, kind, style) grouping keys, bounds and `ContentFingerprint` for batching/chunks/resource caches; logical order remains authoritative.
5. **DESIGN-EXTENT** supplies declared/undeclared extent for default framing; the two contracts share the definitions in DESIGN-EXTENT §4 and §8 and this contract's §5.4–§5.6.
6. **Sequencing dependency:** real formal content can only exist once a precision profile is adopted (the `FirstSliceGeometryInsertionGate` fails closed until then). The Map Extent schema/operations and active-state read projection defined by DESIGN-EXTENT §§6.1–6.3 must be implemented first, because the current code baseline has no authoritative Extent revision fact for Gate M. Next, the production Profile Adoption implementation must complete the exact `s→t→Q→p*` rules, Gates Q1/Q2/M, immutable provenance and decimal-string fingerprint encoding. N2/N3 numeric policy and N4 per-Map ownership decisions are signed off in DESIGN-EXTENT r10; these implementation packages are still prerequisites, not open product decisions. WP-40-B1's real-content path depends on both packages and the M1 Profile §3.2 amendment being applied and independently reviewed.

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

> **Hard precondition (r5 — SCN-R5-02):** Note 1 below is a **blocking upstream dependency of WP-40-B1**. WP-40-B1 must not start until the M1 Profile carries this amendment and it has passed independent review. Its presence in this contract does not make it applied; the M1 Profile itself remains the evidence of application. The amendment text must establish, at minimum: `NotEvaluated` remains restricted to the blank-scene path; the authoritative identity is minted only by Application from the authoritative `MapInitialStateService.ReadActiveState` result and is wrapped into `Evaluated` as Presentation presentation state (r8 — R8-03); the typed revision identity's assembly home and non-public construction entry (evidence in §15.4 and §6.2.1: `WorldView.Application.Abstractions` inside `WorldView.Application`); Presentation never creates or mints the authoritative identity; and the content-scene assembler's admission rules (§6.2.1's table).

**Note 1 — M1 Profile §3.2 (WorldStateRevision).** Proposed addition at the end of §3.2, as a new numbered rule after rule 6:

> 7. The content-projection work package (DESIGN-SCENE §6.2) is authorized to construct `Evaluated` for time-zero content scenes. The authorization source is the Application boundary only: it mints a `MapInitialStateRevisionIdentity` from the authoritative `MapInitialStateService.ReadActiveState` result through the identity's non-public Application-assembly entry (DESIGN-SCENE §6.2.1, r8) and passes it into the Presentation context. Presentation may only **wrap** that Application-supplied identity into the `Evaluated` presentation-state model; it never creates a GUID, generates a RevisionId, queries persistence, infers a revision, or converts an arbitrary string into an authoritative identity. M1's blank-scene path continues to use `NotEvaluated` and is unchanged; rule 2's serialization distinctions continue to apply (`Evaluated` remains distinguishable from `NotEvaluated` in the canonical encoding, whose schema stays 1).

**Note 2 — PRA-01 V0.1.** No text change is required in V1: the context field semantics (§2.1), the never-relabel rule (§3.2), fail-closed assembly (§5.2) and atomic publication (§6.2) all remain exactly as written; this contract only adds assembly-time validity checks and defines when requests are issued. The following minimal amendment is **drafted for the future package that first introduces viewport-dependent subsystem outputs** (PRA-04 or PRA-05), to be applied there, not now — proposed addition to PRA-01 §5.2:

> A coordinator may satisfy part of one assembly from a previously computed subsystem result, provided the result is re-stamped at request time: the new envelope is created for, and stamped with, the fingerprint of the request that assembles it, and the coordinator records the original computation identity in the result's diagnostics. Silent relabelling (PRA-01 §3.2) remains forbidden; a re-stamp without the recorded provenance is a contract violation. The key for deciding whether recomputation can be skipped is documented by the owning subsystem contract (for the map content scene: DESIGN-SCENE `SceneContentIdentity`).

### 14.4 Unresolved issues

| Issue | Why unresolved | Owner / next gate |
|---|---|---|
| Result reuse across generations (rule S5 mechanism + Note 2) | No viewport-dependent subsystem exists yet; building the mechanism now would be speculative | The first such package (PRA-04 or PRA-05), applying the §14.3 amendment |
| Per-item degradation policy for invalid items | Needs evidence from real content after WP-40-B1 | After WP-40-B1 |
| Application boundary shape around `MapInitialStateRevisionIdentity` | **Narrowed in r8 (R8-01/R8-02):** the assembly home, the non-public creation entry and the authoritative read path are now fixed here (§6.2.1, §18); only the surrounding use-case plumbing (which use case calls the authority, how the result travels in the context) is left open | WP-40-B1 (plumbing only) |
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

All digests were computed with an independent SHA-256 implementation over the published hex byte streams and re-verified after the tables were written; the fixture corpus must reproduce them on Windows and macOS, Debug and Release (SCN-019/040 extended to the identity vectors). **r6 re-verification (SCN-R6-02, §16.2):** all four byte streams were re-derived field-by-field from the §6.2.3 rules by a second independent implementation (encodings mirrored from the canonicalizer source, including the mixed-endian Guid form cross-checked against real `System.Guid.ToByteArray()` on Windows) and byte-compared against this table — all four match exactly (lengths 151/151/111/186), all four digests re-computed and equal, and the gen-7/gen-8 ContextFingerprint digests of SCID-V1's required relation re-derived from the canonicalizer's schema-1 stream (with the `i64 LE` generation) and equal. The Evaluated string in every stream is 36 bytes with length prefix `0x24`, consistent with the corrected D-format statement of §6.2.1/§6.2.3 — the streams and digests are unchanged by r6.

### 15.3 FNV-1a fold pin (closes the §14.4 item)

`SceneContentFingerprint.GetHashCode` = FNV-1a 64-bit (offset basis `0xCBF29CE484222325`, prime `0x100000001B3`) over the 32 digest bytes, folded by `u32(h ^ (h >> 32))`, then read as int32. Pinned vector: over SCN-V1's digest `f966da7501344f8a0bc93e74d14cf42383a0dc0a9793ecff6853fdb904af4070` — FNV-64 = `0x8CD347210527CC3D`; folded u32 = `0x89F48B1C`; int32 = `-1980462308`.

### 15.4 Dependency evidence (SCN-R5-02; re-verified for r6 — SCN-R6-03, §16.4)

Verified from the repository's project files and type definitions — not inferred from namespaces:

| Question | Evidence |
|---|---|
| Where is `WorldStateRevision` defined? | `WorldView/src/WorldView.Presentation/Identity/WorldStateRevision.cs` — assembly **WorldView.Presentation**; referenced only by Presentation files (`PresentationContext.cs`, `PresentationContextCanonicalizer.cs`, `PresentationContextFactory.cs`). Today (master `be78741`) `Evaluated` still carries `string RevisionIdentity`; the typed identity is this contract's proposal (§6.2.1), not existing code. |
| Where is `PresentationContext` defined? | `WorldView/src/WorldView.Presentation/Identity/PresentationContext.cs` — same assembly. |
| Where is `PresentationContextCanonicalizer` defined, and what does it write? | `WorldView/src/WorldView.Presentation/Identity/PresentationContextCanonicalizer.cs` — same assembly, `internal static`, schema `SchemaVersion = 1`. Its `WriteString` writes `[int32 LE byte length][UTF-8 bytes]`; integers are written as `int32`/`int64` LE via explicit byte loops; Guids via `Guid.ToByteArray()`. These are the encodings §6.2.3 reuses field-for-field. |
| Where do `WorldView.Application.Abstractions` types physically live? | In the **WorldView.Application** project: `WorldView/src/WorldView.Application/Abstractions/*.cs` (`IAssetStore.cs`, `IPackageDatabaseFactory.cs`, `IRecentProjectsStore.cs`, `IMapQueryService.cs` — which defines `ValidatedWorkspaceContext` —, …). `PresentationContextFactory` already consumes `ValidatedWorkspaceContext` from that namespace (`using WorldView.Application.Abstractions;`), so the Presentation → Application.Abstractions direction is exercised by shipped code today. |
| Where does `MapInitialStateRevisionIdentity` live today? | **Nowhere** — a full-source search at master `be78741` finds no such type. It is introduced by this contract (§6.2.1) as a design proposal, to be added under `WorldView/src/WorldView.Application/Abstractions/`. r8 keeps this home and fixes the construction entry as non-public (§6.2.1). |
| Who is the revision-identity authority? | `MapInitialStateService.ReadActiveState(database, projectId, mapId)` is **Domain** code (`WorldView/src/WorldView.Domain/Objects/MapInitialStateService.cs`), fail-closed and fingerprint-verified, returning the active revision's identity (`Snapshot.Revision.RevisionId`). Application use cases already call it (e.g. `WorldView/src/WorldView.Application/UseCases/AuthorFirstSliceGeometryUseCase.cs`). The Application boundary therefore mints the typed identity from the Domain's authoritative read; Presentation never constructs, guesses or infers one — it only receives it through the context (§6.2.1). |
| Project references | `WorldView/src/WorldView.Presentation/WorldView.Presentation.csproj`: `<ProjectReference Include="..\WorldView.Application\WorldView.Application.csproj" />` (its header comment states Presentation consumes only Application-provided, Domain-validated context). `WorldView/src/WorldView.Application/WorldView.Application.csproj`: only `<ProjectReference Include="..\WorldView.Domain\WorldView.Domain.csproj" />` (plus NuGet packages; no Presentation reference). `WorldView/src/WorldView.Domain/WorldView.Domain.csproj`: no ProjectReference at all. |
| Reverse dependency / cycle? | None: Application's csproj contains no reference to Presentation; Domain references no project. The graph is the strict chain `Domain ← Application ← Presentation` (with Presentation's consumers in Desktop, outside these three). Adding `MapInitialStateRevisionIdentity` to `WorldView.Application.Abstractions` keeps the graph acyclic. |
| Verdict | r4's placement is **legal with zero new projects or abstraction layers**: `WorldStateRevision.Evaluated` (Presentation) can take the typed parameter; the identity authority stays in Application; Presentation only receives it. No change to r4 was needed; this section is the evidence. |

### 15.5 r5 open items

| Issue | Why unresolved | Owner / next gate |
|---|---|---|
| M1 Profile §3.2 amendment application | PROPOSED — NOT APPLIED (§14.3); **hard precondition for WP-40-B1** | Product owner → M1 Profile amendment → independent review |
| Cross-platform `Guid.ToByteArray()` stability | The mixed-endian encoding is pinned by the existing canonicalizer and Windows .NET ground truth; Windows/macOS Debug/Release confirmation remains outstanding | WP-40-B1 fixture corpus (SCN-019/040/043) |
| Carried from §14.4 | Result-reuse mechanism (rule S5 + Note 2, first viewport-dependent package); per-item degradation policy; WP-40-B1 application plumbing for the identity type | As listed in §14.4 |

### 15.6 Changes from r4 to r5

| Area | r4 | r5 |
|---|---|---|
| SceneContentIdentity | prose sketch | byte-exact `SCID/1` encoding + header/version/null rules + SCID-V1…4 pinned vectors (§6.2.3, §15.2) |
| Typed identity placement | asserted | ProjectReference-level evidence recorded; legal, unchanged (§15.4) |
| M1 Profile amendment | soft draft note | WP-40-B1 **hard precondition**, PROPOSED — NOT APPLIED (§12 item 1, §14.3, §15.1/§15.5) |
| FNV fold | open item | pinned vector; §14.4 row closed (§15.3) |
| Sections revised under rule 二.8 | — | header, §6.2 (intro + new §6.2.3), §12 (item 1), §14.3, §14.4 (two rows), §14.5 (one row), new §15 — each directly required by SCN-R5-01/02; all other r4 content, including §14 history, untouched |

## 16. r6 revision history and review response

### 16.1 Response to the fourth independent review of r5 (EXT-R6-01, SCN-R6-01…03)

| Review item | Finding | Disposition |
|---|---|---|
| **EXT-R6-01** | Three GUID-encoding inconsistencies: the §6.2.1 type defined only a parameterless `ToString()` while §6.2.3 called `ToString("D")`; the documented D-format length was wrong ("32 lowercase hyphenated hex chars" — the D format is 32 hex digits **plus** 4 hyphens = 36 ASCII characters); the cross-language rules for string form and byte order were unstated. | §6.2.1 rewritten to the exact type contract (empty-Guid rejection with typed argument exception; `ToString()` ⇒ `Value.ToString("D")` as the single text form) and to the exact serialization call `WriteString(buffer, evaluated.RevisionIdentity.ToString())`; the D-format facts are stated normatively (36 ASCII characters = 32 lowercase hex digits in fixed 8-4-4-4-12 groups + 4 hyphens; UTF-8 = 36 bytes; length prefix 36; no uppercase, no alternative Guid formats, no byte-order changes by other-language implementations). §6.2.3's WorldStateRevision row corrected to the same facts. **SCID-V1…V4 re-checked against the actual encoding:** every stream already carries the 36-byte `"D"`-form with prefix `0x24`, so no byte changed and all four SHA-256 digests are retained (rule: byte stream unchanged ⇒ digest unchanged). |
| **SCN-R6-01** | The SCID table said `u32 LE` string lengths while the canonicalizer writes `int32 LE`; length computation, bounds, null/empty handling and Unicode-normalization behavior needed explicit cross-language rules. | §6.2.3 gains a normative "Integer and string conventions" block: multi-byte integers are signed two's-complement LE (`i32`/`i64`); string length = UTF-8 **byte count**, non-negative, bounded (≤ 65,535 bytes in SCID/1), written as 4 LE bytes, with the signed/unsigned readings proven to coincide on every legal stream (identical bytes — r5's `u32` wording described the same bytes and is corrected, **not** an encoding change); no Unicode normalization or case folding anywhere; presence flags distinguish null/absent from values, constructor validation makes V1 strings non-empty, zero-length is a fail-closed decoder defect, and a null can never share an encoding with a value; the same convention is stated for §5.6's `u32` count fields. The reuse boundary is explicit: SCID owns its schema but reuses the canonicalizer's per-field encodings, does not invoke or modify the canonicalizer (schema stays 1), and any shared-field change bumps both schema versions together. **No ContextFingerprint byte changed.** |
| **SCN-R6-02** | The identity encoding and fixed vectors required full re-verification: field order, Guid byte order, HistoricalTime/WorldStateRevision/Projection encodings, length prefixes, and the four pinned vectors with complete inputs and independent recomputation. | All four SCID streams re-derived field-by-field from §6.2.3 by an independent implementation and byte-compared: **all match exactly** (151/151/111/186 bytes); all four SHA-256 digests re-computed and **equal** to the published values (§15.2 note, §16.2); SCID-V1's required relation re-proven — identity(gen 7) = identity(gen 8) = `239e8413…` while the ContextFingerprints re-derived from the canonicalizer's schema-1 stream (including `i64 LE` generation) equal `9363eb9a…` (gen 7) and `06198519…` (gen 8). The SCN-V1/V2/V3 content vectors were also re-derived: SCN-V2/V3 match exactly; **SCN-V1 exposed a prose defect** — its pinned stream encodes stroke RGBA(48, 96, 144, 255) (`306090ff`), not the documented RGBA(30, 60, 90, 255) (`1e3c5aff`). The stream is self-consistent (its SHA-256 matches) and is the normative artifact, so r6 corrects the prose, keeps the stream and digest, and the §15.3 FNV fold pin (computed over the same digest) remains valid — all three re-verified. Every vector publishes complete inputs (field values + full byte stream + length + digest). |
| **SCN-R6-03** | Assembly ownership and dependency claims had to be re-verified from the real code, not namespaces; the M1 Profile precondition must stay unapplied. | §15.4 refreshed and extended with the actual paths and facts (§16.4): `WorldStateRevision` and `PresentationContext`/`PresentationContextCanonicalizer` in **WorldView.Presentation** (`src/WorldView.Presentation/Identity/…`); `MapInitialStateRevisionIdentity` **does not exist yet** (full-source search) — it is §6.2.1's proposal, to live in `WorldView/src/WorldView.Application/Abstractions/`; the revision authority is Domain's `MapInitialStateService.ReadActiveState` (`src/WorldView.Domain/Objects/MapInitialStateService.cs`), already called by Application use cases (`AuthorFirstSliceGeometryUseCase`), so Application mints and Presentation only receives; csproj chain re-read — Presentation → Application → Domain, Domain has no ProjectReference, **no cycle and no reverse dependency**. Presentation constructs no revision identity. The M1 Profile §3.2 amendment remains **PROPOSED — NOT APPLIED** and stays a WP-40-B1 hard precondition (§12 item 1, §14.3, §15.5 — unchanged this revision). |

### 16.2 Verification evidence added in r6

Performed for this revision by two independent computations outside the fixture corpus (design-time evidence, not a platform test run):

1. **Exact-integer re-derivation** of every SCID/SCN stream: field encodings mirrored from the canonicalizer source (`i32`/`i64` LE byte loops, `Guid.ToByteArray()` mixed-endian, `int32 LE` UTF-8 length prefixes, category/flag bytes), byte-compared against the published hex tables — SCID-V1…V4, SCN-V1…V3 all match; SHA-256 recomputed and equal; lengths re-measured (151/151/111/186 and 43/38/67).
2. **Real .NET ground truth on Windows** (`System.Guid`, `System.Decimal`): `[guid]'aabbccdd-eeff-0011-2233-445566778899'.ToString("D")` = the same 36-character lowercase text; UTF-8 byte count 36; `ToByteArray()` of the vectors' MapId/RootHistoryId produces exactly the stream bytes `030201000504070608090a0b0c0d0e0f` / `0c0d0e0f0a0b08090706050403020100` (mixed-endian confirmed); `decimal.MaxValue` = `79228162514264337593543950335` (feeds the companion contract's §18 evidence).
3. **FNV-1a fold** recomputed over SCN-V1's digest: FNV-64 `0x8CD347210527CC3D`, folded u32 `0x89F48B1C`, int32 `-1980462308` — equal to the §15.3 pin.

**Platform scope:** the byte-stream rules and vector equality are platform-independent by construction (pure integer/byte operations); item 2 used real Windows .NET. The Windows/macOS Debug/Release fixture runs (SCN-019/040/043) remain the contract's platform gate and have not been executed in this design-only revision; nothing in r6 should be read as claiming a completed dual-platform run.

### 16.3 Changes from r5 to r6

| Area | r5 | r6 |
|---|---|---|
| Identity type contract | parameterless `ToString()` sketched; `ToString("D")` called elsewhere; D-format length wrong ("32 … chars") | exact type contract + exact serialization call; D-format normative facts (36 ASCII chars / 36 UTF-8 bytes / prefix 36; lowercase; fixed hyphens; no cross-language deviations) (§6.2.1, §6.2.3 — EXT-R6-01) |
| Length/encoding conventions | `u32 LE` string lengths; normalization/bounds implicit | normative i32/u32-coincidence rule, UTF-8 byte-count lengths, ≤ 65,535 bound, null/empty/zero-length rules, no-Unicode-normalization rule, §5.6 count-field convention, explicit canonicalizer reuse boundary (§6.2.3, §5.6 — SCN-R6-01) |
| SCID-V1…4 | computed once | byte streams re-derived independently and matched; digests re-computed and equal; **no byte changed** (§15.2, §16.2 — SCN-R6-02) |
| SCN-V1 | prose RGBA(30, 60, 90, 255) contradicting its stream | prose corrected to RGBA(48, 96, 144, 255); stream + digest retained (§5.6 — SCN-R6-02) |
| Dependency evidence | r5 snapshot | re-verified at master `be78741`; extended (canonicalizer internals, typed identity's absence, authority chain, csproj paths) (§15.4 — SCN-R6-03) |
| Sections revised | — | header, §3 (one row), §5.6 (two places), §6.2.1, §6.2.3, §15.2 (one note), §15.4, new §16 — each directly required by EXT-R6-01/SCN-R6-01…03; all other r5 content, including §14/§15 history, untouched |

### 16.4 r6 open items

Carried unchanged from §15.5: the M1 Profile §3.2 amendment (PROPOSED — NOT APPLIED; WP-40-B1 hard precondition), cross-platform `Guid.ToByteArray()` stability (mechanically re-verified by the SCN-019/040/SCID fixture runs when they execute), result reuse across generations (rule S5 + Note 2), per-item degradation policy, and WP-40-B1's application plumbing for the identity type. Nothing new is opened by r6; no parent-contract text is modified by this revision.

## 17. r7 revision history and review response

### 17.1 Response to the fifth independent design review of r6 (SCN-R6-F01, SCN-R6-F02; companion EXT-R6-F01)

| Review item | Finding | Disposition |
|---|---|---|
| **SCN-R6-F01** | r6's proposed `readonly record struct MapInitialStateRevisionIdentity` rejects `Guid.Empty` only in its constructor, but a C# struct's `default` value never runs a user-defined constructor: `default(MapInitialStateRevisionIdentity)` would be an instance carrying `Guid.Empty` whose `ToString()` is the well-formed 36-character all-zero text — silently encodable into a plausible digest. | Both candidate shapes evaluated (§6.2.1 table: complexity, type semantics, dependency direction). **Option A — a sealed `record` reference type — is adopted** (§6.2.1): `Guid.Empty` rejected by the constructor; the only absent state is `null`, rejected with typed argument exceptions at the `Evaluated` minting entry and at the SCID encoding entry; no `default` instance exists; the all-zero identity text is unreachable from the type; value semantics preserved by record equality (allocation irrelevant — the identity is minted once per authoritative read); assembly home and dependency direction unchanged (`WorldView.Application.Abstractions`). Evaluated revisions can never contain an invalid identity; the SCID canonicalizer never serializes one (§6.2.1 admission rules). The struct + `IsValid` pattern stays where it is the right tool (`SceneContentFingerprint`, §5.6) — unchanged there. **No encoding byte changes**: `ToString()` remains `Guid.ToString("D")`; SCID-V1…V4 streams, digests and the gen-7/gen-8 relation re-verified unchanged (§17.2). Test requirements added: SCN-044…046. |
| **SCN-R6-F02** | r6 presented the 65,535-byte string bound as if it were an established property of the fields, but the canonicalizer's `WriteString` (verified at master `be78741`) writes only `[int32 LE][UTF-8 bytes]` with no bound, and no token constructor proves the bound; strict-encoding, unpaired-surrogate and normalization behavior lacked executable fail-closed rules. | SCID/1 gains its own input-validation rules (§6.2.3): **strict UTF-8** (unpaired high/low surrogates rejected with a typed failure before any byte is emitted; lossy defaults must not be relied on — .NET's default `Encoding.UTF8` substitutes `U+FFFD` (`EF BF BD`) for `U+D800`, verified on Windows .NET, while Python's lenient mode substitutes `?` — substitution is forbidden and `U+FFFD` is never a repair); length = **UTF-8 byte count**; legal range **1…65,535 bytes** with empty and oversized both rejected (no truncation, no clamp; absence only via presence flags); validation precedes encoding; no normalization or case folding; cross-language determinism. r6's imprecise "bounded" wording is corrected: the bound is enforced by the **SCID/1 encoding entry point itself** — not inherited from the canonicalizer, not proven by constructors. **Boundary:** the rules are SCID/1-specific — ContextFingerprint schema 1, its canonicalizer, its vectors and its legality rules are untouched; §5.6's count fields do not inherit the bound (§6.2.3 boundary statement). **No existing vector changes** (§17.2). Test requirements added: SCN-047…051. |
| **EXT-R6-F01** (companion) | The r6 EXTENT contract described `E ± q` as "the next representable p-grid coordinate" without the qualification that this holds only when the boundary is itself on-grid. | Dispositioned in the companion contract (§19 there): the adjacent-coordinate rule is on-grid-only; Extent boundaries remain arbitrary legal decimals — no grid-alignment requirement introduced; the advisory classification depends only on the exact distance `s*`, so the `s* > q` predicate is valid for off-grid boundaries; new EXT-R7-01…04 fixtures. **No scene-side impact**: scene bounds are content-derived and the SCID encoding carries no extent data; the SCENE contract is revised only where the review directly concerns it (SCN-R6-F01/F02). |

### 17.2 Verification evidence added in r7

Performed for this revision by independent computations outside the fixture corpus (design-time evidence, not a platform test run):

1. **Byte-stream re-derivation and digests.** Every SCID/SCN/ContextFingerprint stream was re-derived field-by-field from the encoding rules (encodings mirrored from the canonicalizer source: `i32`/`i64` LE byte loops, `Guid.ToByteArray()` mixed-endian, `int32 LE` UTF-8 length prefixes, category/flag bytes; the canonicalizer's schema-1 field order includes the `i64 LE` `ViewportGeneration` between FontToken and SceneAssemblerVersion) and byte-compared against the published tables: **SCID-V1…V4 match exactly (151/151/111/186 bytes); SCN-V1…V3 match exactly (43/38/67 bytes)**; all SHA-256 digests re-computed and equal; SCID-V1's required relation re-proven (identity(gen 7) = identity(gen 8) = `239e8413…`; ContextFingerprints `9363eb9a…` gen 7 / `06198519…` gen 8); the FNV-1a fold over SCN-V1's digest re-computed (`0x8CD347210527CC3D` → folded `0x89F48B1C` → int32 `-1980462308`). **No byte changed in r7.**
2. **Real .NET ground truth on Windows** (`System.Guid`, `System.Text.Encoding`, `System.Decimal`): the Evaluated GUID's `ToString("D")` is the 36-character lowercase text (UTF-8 = exactly 36 bytes); `Guid.ToByteArray()` of the vectors' MapId/RootHistoryId produces exactly the stream bytes (`030201000504070608090a0b0c0d0e0f` / `131211101514171618191a1b1c1d1e1f`, mixed-endian confirmed); `Guid.Empty.ToString("D")` is the 36-character all-zero text — the exact string a defaulted struct identity would have produced; **compiled probes**: a struct with a validating constructor really does return `Guid.Empty` under `default()` (the constructor never ran), while a sealed class's empty state is `null` and every non-null instance is constructor-validated — the SCN-R6-F01 mechanism, demonstrated; default `Encoding.UTF8.GetBytes` substitutes `EF BF BD` for an unpaired high surrogate while the strict `EncoderExceptionFallback` throws — the SCN-R6-F02 mechanism; `decimal.MaxValue` and the exact `decimal` round-trip of `1.0000005` (feeding the companion contract's off-grid fixture).
3. **UTF-8 boundary computations** (exact byte arithmetic): byte counts for 1-byte ASCII, 2/3/4-byte characters, a valid surrogate pair (`F0 90 90 B7`); the 65,535/65,536 boundary (legal at 65,535 bytes, rejected at 65,536, including mixed multi-byte constructions); empty string = 0 bytes; NFC (2 bytes) vs NFD (3 bytes) of the same visible text — different legal streams; `i32 LE` and `u32 LE` length-prefix bytes coincide for every length 1…65,535 (exhaustively checked).

**Platform scope:** the byte-stream rules and vector equality are platform-independent by construction (pure integer/byte operations); item 2 used real Windows .NET. The Windows/macOS Debug/Release fixture runs (SCN-019/040/043 and the r7 additions SCN-044…051) remain the contract's platform gate and have **not** been executed in this design-only revision; nothing in r7 claims a completed dual-platform test run.

### 17.3 Dependency evidence re-verification (r7)

Re-read from the repository's project files and type definitions at the r7 working tree (same master baseline `be78741`):

- `WorldStateRevision` — `WorldView/src/WorldView.Presentation/Identity/WorldStateRevision.cs` (assembly WorldView.Presentation): `Evaluated` still carries `string RevisionIdentity` with a `IsNullOrWhiteSpace` rejection; the typed identity remains this contract's proposal (§6.2.1), now shaped as a sealed record class.
- `MapInitialStateRevisionIdentity` — still absent from the entire source tree (full-source search); to be added under `WorldView/src/WorldView.Application/Abstractions/` (unchanged home; the struct → class change does not move the assembly). r8 restricts the creation entry to the Application assembly (§6.2.1) without moving the type.
- `PresentationContextCanonicalizer` — `WorldView/src/WorldView.Presentation/Identity/PresentationContextCanonicalizer.cs`, `internal static`, `SchemaVersion = 1`; `WriteString` writes `[int32 LE byte length][UTF-8 bytes]` via `Encoding.UTF8.GetBytes` (the default, non-strict encoding instance — the exact fact SCN-R6-F02 addresses); integers via explicit `int32`/`int64` LE byte loops; Guids via `Guid.ToByteArray()`.
- Project references: `WorldView.Presentation.csproj` → `WorldView.Application.csproj` (single ProjectReference); `WorldView.Application.csproj` → `WorldView.Domain.csproj` only (plus NuGet packages); `WorldView.Domain.csproj` — no ProjectReference at all. The chain is the strict `Domain ← Application ← Presentation`; Application is the revision-identity authority boundary (minting from Domain's `MapInitialStateService.ReadActiveState`, `WorldView/src/WorldView.Domain/Objects/MapInitialStateService.cs`); Presentation only receives. **No new project, no abstraction layer, no cycle, no reverse dependency** — unchanged by r7.

### 17.4 Changes from r6 to r7

| Area | r6 | r7 |
|---|---|---|
| Identity type shape | `readonly record struct`, constructor rejects `Guid.Empty`; `default` bypass unaddressed | sealed `record` class with the options evaluation recorded; `Guid.Empty` and `null` admission rules at the `Evaluated` and SCID entries; all-zero text unreachable; vectors unchanged (§6.2.1 — SCN-R6-F01) |
| SCID/1 string rules | bound stated as a property of the fields; strict-encoding behavior implicit | SCID/1 input-validation rules: strict UTF-8 with surrogate rejection, byte-count lengths, 1…65,535 bytes fail-closed, validation-precedes-encoding, no normalization/folding, cross-language determinism; explicit canonicalizer/ContextFingerprint boundary (§6.2.3 — SCN-R6-F02) |
| Tests | SCN-001…043 | + SCN-044…051 (identity admission, bytes-unchanged guard, SCID/1 string rules, ContextFingerprint boundary) |
| Dependency evidence | r6 snapshot (§15.4, §16.4) | re-verified for r7 including the canonicalizer's non-strict `Encoding.UTF8` fact (§17.3) |
| Sections revised | — | header, §3 (one row), §6.2.1, §6.2.3, §10 (eight rows), new §17 — each directly required by SCN-R6-F01/F02 (EXT-R6-F01 dispositioned in the companion contract); all other r6 content, including §14–§16 history, untouched |

### 17.5 r7 open items

Carried unchanged from §16.4: the M1 Profile §3.2 amendment (PROPOSED — NOT APPLIED; WP-40-B1 hard precondition — unchanged by r7 and still unapplied), cross-platform `Guid.ToByteArray()` stability, result reuse across generations (rule S5 + Note 2), per-item degradation policy, and WP-40-B1's application plumbing for the identity type (whose proposed shape is now the sealed record class of §6.2.1). Nothing new is opened by r7; no parent-contract text is modified by this revision; no ContextFingerprint or SCID vector changes.

## 18. r8 revision history and review response

### 18.1 Response to the R7 independent design review (R8-01…R8-04)

| Review item | Finding | Disposition |
|---|---|---|
| **R8-01** | R7 asserted the identity type's home and dependency direction without establishing that the creation right belongs to the Application assembly; if `WorldView.Application.Abstractions` were a separate assembly, a non-public construction entry in Application could be inaccessible. | Verified from the actual project files: `WorldView.Application.Abstractions` is a **namespace inside the `WorldView.Application` assembly** (no separate csproj; every file under `Abstractions/` declares that namespace). The identity type stays public in that assembly; its construction entry is non-public, so the Application assembly owns creation. ProjectReferences are `Presentation → Application → Domain`, Domain has none; no `Application → Presentation` reference is introduced (§6.2.1, §18.3). |
| **R8-02** | R7's `public MapInitialStateRevisionIdentity(Guid value)` let any Presentation caller fabricate an authoritative identity; the "Application authority" was only a documentation convention. | The constructor becomes `private` and the single entry `internal static FromAuthoritativeRevision(Guid)` (§6.2.1). CLR accessibility rejects Presentation callers; no public factory is introduced; `Guid.Empty` is still rejected at the entry, `null` is rejected at `Evaluated` and SCID entries, record value equality and the D-format `ToString()` are unchanged. SCN-052/053/055 added. |
| **R8-03** | R7 did not separate "create the authoritative identity" from "wrap presentation state", leaving `Evaluated`'s responsibilities ambiguous (and Note 1 appeared to forbid Presentation from constructing `Evaluated` at all). | §6.2.1 now states the complete responsibility table: `Evaluated` is a Presentation presentation-state wrapper — receives the Application identity, rejects `null`, holds it, supplies the existing text to SCID/1; it creates no GUID, generates no RevisionId, queries no persistence, infers no revision and converts no arbitrary string. §14.3 Note 1 is corrected to the same split. |
| **R8-04** | R7 named the authority but did not fix the end-to-end flow from the authoritative read to scene assembly. | §6.2.1 pins the complete `Application → MapInitialStateService → ReadActiveState → Snapshot.Revision.RevisionId → identity → Presentation → Evaluated → SCID/1 → Scene Assembly` flow with normative bullets; SCN-053/054/056 verify it. |

### 18.2 Permission matrix and preserved R7 conclusions

| Capability | Application authoritative path | Other Application code | Presentation | Outside caller |
|---|---|---|---|---|
| Mint a new identity from a `Guid` | ✅ sole production call site via `internal FromAuthoritativeRevision` | technically inside the same assembly; constrained by the architecture test (SCN-053) | ❌ no accessible constructor or factory | ❌ |
| Read `Value` / `ToString()` | ✅ | ✅ | ✅ public result type | ✅ |
| Wrap into `WorldStateRevision.Evaluated` | n/a | n/a | ✅ only from an Application-supplied identity | ❌ |
| Convert an arbitrary string into an authoritative identity | ❌ | ❌ | ❌ | ❌ |
| Feed SCID/1 | ✅ through the context | ✅ through the context | ✅ through a validated `Evaluated` identity only | ❌ |

The CLR-enforced boundary is the `WorldView.Application` assembly; a stricter per-method boundary would require a new assembly, which the verified single-assembly structure makes unnecessary. Within that assembly the sole production minting site is the authoritative read path, locked by SCN-053. All ten R7 conclusions of the work package are preserved: no p-grid requirement on Extent boundaries; `s* = q` NoWarning; `s* > q` Warning; exact integer/rational advisory arithmetic; sealed record reference identity; strict UTF-8; 1…65,535-byte SCID length; no normalization/case folding; the 65,535-byte bound not touching ContextFingerprint schema 1; and unchanged SCID/SCN vectors and digests. R8 changes none of them.

### 18.3 Verification evidence added in r8

1. **Git baseline (re-verified at start, not assumed):** `git fetch origin --prune`; design branch `HEAD` = `origin/design/extent-scene-contracts` = `bafbcfbe90199d0de0a51f6c7207f8158bc02b50` (R7); local and remote `master` = `be78741f29e7c46ddca1fdc1a19d4ea7b47bb08b`; `git merge-base HEAD master` = `be78741…`, so master has not moved since the branch point; `git diff master..HEAD` contains only the two design documents; `git diff HEAD` for tracked files is empty; `plan.md` is unchanged from master and from R7. The only untracked items are `.workbuddy/`, `crash-stderr.log` and `desktop-run-stderr.log` — untouched by this work package.
2. **Assembly facts (read from project files, not namespace inference):** `WorldView/src/WorldView.Application/WorldView.Application.csproj` references only `..\WorldView.Domain\WorldView.Domain.csproj` and declares `InternalsVisibleTo` for `WorldView.Application.Tests` and `WorldView.Desktop.Tests` only; `WorldView/src/WorldView.Presentation/WorldView.Presentation.csproj` references only `..\WorldView.Application\WorldView.Application.csproj` and declares `InternalsVisibleTo` for `WorldView.Presentation.Tests`; `WorldView/src/WorldView.Domain/WorldView.Domain.csproj` has no ProjectReference. All 12 files in `WorldView/src/WorldView.Application/Abstractions/` declare `namespace WorldView.Application.Abstractions;`; no `WorldView.Application.Abstractions.csproj` exists. `WorldStateRevision.cs` is in `WorldView/src/WorldView.Presentation/Identity/` and still carries `string RevisionIdentity` with a whitespace check at master. `MapInitialStateService.ReadActiveState` is in `WorldView/src/WorldView.Domain/Objects/MapInitialStateService.cs`, returning `MapInitialStateRevisionState` whose `Snapshot.Revision.RevisionId` is the authority; no `MapInitialStateRevisionIdentity` exists anywhere in the source tree.
3. **Vector preservation:** the four published SCID hex streams were parsed from §15.2 and independently hashed (SHA-256) outside the fixture corpus: lengths 151/151/111/186 and digests `239e8413…`, `a11b2982…`, `d9f3b305…`, `0908b9d3…` all match (full values in the delivery report). SCID-V1 contains the `0x02` Evaluated category, `i32 LE` prefix `0x24` and the 36-byte ASCII payload `aabbccdd-eeff-0011-2233-445566778899`. No line of §15.2 (SCID vectors) or §5.6/§15.3 (SCN vectors) is edited by r8; §6.2.3's field encodings are untouched, so the gen-7/gen-8 ContextFingerprint relation of schema 1 is unchanged.
4. **No production code was modified:** the r8 diff lists only `DESIGN-SCENE-contract-v0.1.md` plus the delivery report; the Windows/macOS Debug/Release fixture runs remain WP-40-B1's platform gate and were not executed in this design-only revision.

### 18.4 Changes from r7 to r8

| Area | r7 | r8 |
|---|---|---|
| Identity type shape | sealed `record` reference type, `Guid.Empty` rejected by a **public** constructor | same shape and validation; constructor `private`, single `internal static FromAuthoritativeRevision` entry (§6.2.1) |
| Creation authority | stated in prose as "Application boundary" | enforced by CLR accessibility at the `WorldView.Application` assembly boundary + SCN-052/053 (§6.2.1) |
| `Evaluated` responsibility | implicit; Note 1 said Presentation "never constructs an `Evaluated` state itself" | explicit responsibility table: wrap only, never mint (§6.2.1, §14.3) |
| Authority-to-scene flow | named source only | full pinned flow with four normative bullets (§6.2.1) |
| Test contract | SCN-001…051 | + SCN-052…056 (creation permission, minting path, dependency direction, no empty/forged identity, encoding compatibility) |
| Vectors / encodings | unchanged | unchanged; independently re-hashed (§18.3) |
| Sections revised | — | header, §6.2.1, §6.2.3, §10, §12 item 1, §14.3, §14.4, §15.4, §17.3, new §18 — each directly required by R8-01…R8-04; the EXTENT contract is untouched |

### 18.5 r8 open items and sign-off

Carried unchanged: the M1 Profile §3.2 amendment remains **PROPOSED — NOT APPLIED** and a WP-40-B1 hard precondition; cross-platform `Guid.ToByteArray()` stability awaits the fixture runs; result reuse across generations (rule S5 + §14.3 Note 2) belongs to the first viewport-dependent package; per-item degradation policy awaits real content. Narrowed, not newly opened: WP-40-B1's "application plumbing" item now covers only use-case wiring — the identity's home, creation entry and authority path are fixed by r8. No parent contract is modified; no new contradiction is introduced; the modification scope is limited to the SCENE contract plus the required delivery report.

**r8 status: READY FOR INDEPENDENT REVIEW.** WP-40-B1 remains unapproved.


## 19. r9 — DESIGN-EXTENT dependency alignment

- Updated the companion dependency from DESIGN-EXTENT V0.1 r7 to r10, which now normatively closes N2/N3 and defines the V1 precision policy and Extent capability-coverage adoption gate.
- DESIGN-SCENE continues to consume Map Extent and the numeric model by reference; it does not duplicate or redefine `s`, `t`, `Q`, rounding, `p*`, Gate M, B3 or B4′.
- No SceneItem schema, source/provenance rule, SCID/SCN/ContextFingerprint byte stream, digest, vector, rendering behavior or lifecycle rule changed. All existing vectors remain byte-identical.
- The implementation dependency is now explicit: Map Extent schema/operations and active read projection → Profile Adoption → WP-40-B1; the M1 Profile §3.2 amendment remains an additional hard precondition. This dependency-only revision changes no SceneItem schema, identity encoding or lifecycle semantics and does not authorize WP-40-B1.

## 20. r10 — dependency sequence and verification-state clarification

- The implementation dependency is explicit and sequential: Map Extent persistence/schema, Domain operations and active-state read projection → Profile Adoption → WP-40-B1. The M1 Profile §3.2 amendment remains an additional hard precondition to WP-40-B1; its position relative to Profile Adoption is a roadmap sequencing decision.
- The Guid.ToByteArray mixed-endian byte encoding remains unchanged. Its deterministic cross-platform requirement is normative, but Windows/macOS Debug/Release execution of SCN-019/040/043 remains outstanding; this document does not claim that those platform runs have already passed.
- No SceneItem schema, ItemId semantics, SceneStyle, SceneBounds, SCID/SCN/ContextFingerprint byte stream, digest, pinned vector, rendering behavior or lifecycle rule changed.
- Theme coordination C-13 remains OPEN: this revision does not ratify scene.item.background.neutral.v1 as a theme-agnostic Item type identity and does not declare DESIGN-THEME V0.3 accepted.
- This dependency/evidence clarification does not authorize WP-40-B1.


## 21. R10-FIX-01 neutral content style baseline (2026-12-01)

This section resolves RV-05. It is a normative completion of §5.7. It does not change SceneItem shape, style encoding, SCID/SCN identity, layer ordering, renderer ownership or Theme integration.

### 21.1 Color encoding and dimensions

- Colors are opaque sRGB RGBA byte tuples; alpha is always `255` in this baseline.
- Widths and radii are map-space `double` values. Every numeric constant below is exactly representable in IEEE-754 binary64.
- Stroke joins and caps remain round as specified in §5.5.
- No style value is inferred from ObjectTypeKey, user theme, map name, geography, zoom or viewport. The mapping is solely by Scene item kind.

### 21.2 Built-in neutral palette

| Scene item kind | FillColor (RGBA) | StrokeColor (RGBA) | StrokeWidth (map units) | MarkerRadius (map units) |
|---|---:|---:|---:|---:|
| Point | (226, 232, 240, 255) | (51, 65, 85, 255) | 0.25 | 1.0 |
| Line | null | (71, 85, 105, 255) | 0.25 | 0 |
| Polygon | (226, 232, 240, 255) | (100, 116, 139, 255) | 0.20 | 0 |

The tuples are literal channel values, not CSS colors or platform-native color objects.

### 21.3 Construction rules

1. Every Point item receives the Point row exactly: fill and stroke are present, width is 0.25 and marker radius is 1.0.
2. Every Line item receives the Line row exactly: no fill, stroke is present, width is 0.25 and marker radius is 0.
3. Every Polygon item receives the Polygon row exactly: fill and stroke are present, width is 0.20 and marker radius is 0.
4. These are the complete V1 content style defaults. A projection implementation may not substitute its own palette or use an unspecified platform default.
5. The values are supplied to the existing `SceneStyle` fields and all four fields continue to be encoded in the style block under §5.6. Consequently, the neutral baseline is fingerprint-deterministic.
6. `BlankBackgroundItem` remains governed by its existing background token and SCN-V2 fingerprint vector. This section does not assign it a `SceneStyle`.

### 21.4 Theme boundary

The neutral palette is the fallback style source for V1, not a Theme schema. A future accepted Theme contract may supply different per-kind SceneStyle values through the existing projection boundary. It must not alter SceneItem schema, SceneContentFingerprint encoding, bounds semantics or style-field meaning. If a Theme is absent, unavailable or invalid, the exact neutral values in §21.2 are used. Theme V0.3 remains unaccepted and does not override this baseline.
