# DESIGN-SCENE — Immutable SceneItem and Style Contract V0.1

- Version: 0.1 (revision **r13**, 2026-12-02 — integrates the accepted dual-source scene identity amendment; SceneItem schema, §5.6 ContentFingerprint and ContextFingerprint schema 1 remain unchanged)
- Date: 2026-12-02 (r1 2026-11-29; r2–r8 2026-11-30; r9–r12 2026-12-01; r13 2026-12-02)
- Status: READY FOR INDEPENDENT REVIEW — r13 identity amendment integrated; combined Extent/Scene/Ownership acceptance remains pending; WP-40-B1 remains blocked pending integrated-contract review and a new source-backed implementation taskbook
- Work package: DESIGN-EXTENT + DESIGN-SCENE (plan.md §10 execution queue, order #10)
- Baseline: source audit baseline master `5a6f26e80068a46a983b495955763719fa695700` (PR #69 merged); r12 design baseline carried through PR #70/#71; r13 identity amendment proposal and review are recorded in §22. Source facts in §2 were refreshed against the PR #69 source baseline; a new source re-audit remains mandatory before WP-40-B1 implementation.
- Depends on: PRA-01 Presentation Context & Immutable Scene Snapshot Contract V0.1; PRA-01 M1 Implementation Profile V1 (amended §3.2 integrated by PR #69); Renderer Contract & Scene Model V0.1; PRODUCTION_RENDERER_ARCHITECTURE V0.2; Spatial Reference Ownership Contract V1; ME-05-04 V0.1; FOUNDATION-01 time-zero contract V1.0; DESIGN-EXTENT contract V0.1 (r10)
- Companion contract: [DESIGN-EXTENT-contract-v0.1.md](DESIGN-EXTENT-contract-v0.1.md) — Map Space, Map Extent, the declared/undeclared extent state and the numeric model of precision are defined there and only referenced here

## 1. Problem statement

The Presentation scene model is the M1 blank scene: `SceneItem` has exactly one subclass (`BlankBackgroundItem`), one layer (`scene.layer.background.v1`), and the production renderer clears a neutral background. WP-30C's viewport interaction is accepted, but it was exercised through a transient Desktop demo fixture — not through formal map content. The missing piece between "camera works" and "map content is visible" is a **minimal, immutable, renderer-neutral scene schema** that WP-40-B1 can populate from real Domain state.

This contract defines that schema for the first content slice only: **Point, Line, Polygon** — with stable identity, a fully specified content fingerprint (byte-exact encoding and pinned vectors), domain provenance, map-space coordinate constraints, two kinds of bounds, layer/order, style, invalid-item handling, the separation of scene content identity from viewport state, and rebuild/publication rules.

## 2. Existing code facts (source baseline master `5a6f26e`)

1. `WorldView.Presentation/Scene/SceneItems.cs`: `SceneItem` is immutable; the current production subclass is `BlankBackgroundItem` with neutral background token `builtin-neutral-background/v1`.
2. `SceneLayers.cs`: layers own immutable item arrays; `SceneSnapshot` owns its context, publisher version, assembler version, layers and diagnostics. No DB handles, Avalonia/Skia resources or persisted scene state enter Presentation.
3. `SceneAssembler.cs`: assembly is fail-closed; required results must match the request's exact ContextFingerprint, completion state, subsystem and supported result schema.
4. `PresentationContext` includes MapId, BranchId, RootHistoryId, HistoricalTime, WorldStateRevision, Projection, StyleToken, FontToken, ViewportGeneration and SceneAssemblerVersion. `PresentationContextCanonicalizer` schema 1 includes ViewportGeneration. Its encoding and ContextFingerprint vectors are unchanged by r13.
5. `WorldStateRevision` currently exposes `NotEvaluated` and `Evaluated(string)`; the latter accepts a non-whitespace string but does not prove its authority. The current M1 `PresentationContextFactory` supplies `NotEvaluated`. No authoritative World State reconstruction read path was identified by the WP-40-B1 source audit.
6. `MapInitialStateService.ReadActiveState(projectId, mapId)` is the Domain authority for the active immutable Map Initial State snapshot/cursor. The returned `Snapshot.Revision.RevisionId` and `Cursor.ActiveRevisionId` are the source facts; the read is fail-closed and fingerprint-verified. Application use cases already consume this authority.
7. The Map has an active Spatial Reference binding. The immutable Spatial Reference definition is project-scoped and carries its own SpatialReferenceId, DefinitionVersion and DefinitionFingerprint. The binding/definition identity is independent of the Map Initial State RevisionId and must be read and validated separately.
8. Map Space ownership fixes one stable MapSpaceId per Map; MapSpaceId is not independently mutable or shared between Maps. MapId is therefore the stable scene identity anchor and MapSpaceId is not duplicated in SCID/2.
9. First-slice geometry manifests carry SpatialReferenceId and coordinate interpretation facts (axis order, unit and precision-profile identity); geometry assets are content-addressed and their bytes must be verified against manifest hashes before projection.
10. Object identity pins ObjectTypeSemanticsId and ObjectTypeSchemaVersion at Bound; ObjectTypeRecord.TypeKey is stable. ObjectTypeRecord.DisplayName and current ObjectDefinitionRecord payloads are mutable and are not first-slice geometry projection inputs.
11. Project references remain acyclic: Domain has no project reference; Application references Domain; Presentation references Application. Desktop is the host/orchestrator and may pass Application-owned identity result types to Presentation. Application must never reference Presentation.
12. Viewport changes advance ViewportGeneration and do not independently request viewport-independent scene content. The renderer remains Desktop-owned; no platform drawing types enter Presentation.
13. Time zero is `HistoricalTime.Epoch`; the current content projection is defined only for time zero.

## 3. Dependency contracts

| Contract | What it fixes |
|---|---|
| PRA-01 §2.3, §2.4 | `ViewportGeneration` is a context field and participates in the ContextFingerprint; it advances when viewport-dependent inputs change. |
| PRA-01 §3.2 | Every subsystem output is stamped with the ContextFingerprint of the request that produced it and is never relabelled. |
| PRA-01 §4.2 | Scene content may be renderer-neutral draw descriptions with stable provenance; it must never contain Avalonia/Skia types, DB handles, ViewModels or backend resources. |
| PRA-01 §4.3 | Explicit stable ordering; equal context inputs produce identical logical scene ordering and stable IDs; worker completion order must not influence order. |
| PRA-01 §5, §6, §7.2 | Fail-closed assembly (fingerprint match, completeness, schema); a rejected assembly produces no partial snapshot; publication is atomic, latest-request-wins, with "desired" = the latest issued request. |
| M1 Profile §3.2 (amended, PR #69) | Map Initial State revision, Spatial Reference identity and other map/configuration identities are not `WorldStateRevision`; M1 remains `NotEvaluated` until an authoritative World State reconstruction read path exists. Non-World-State Map Initial State content may be published under `NotEvaluated`; only components requiring evaluated World State are rejected. |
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
5. **Deterministic identity, ordering and content fingerprint.** Same Map Initial State revision, active Spatial Reference definition, semantic context and assembler version ⇒ identical scene-content identity, IDs, order, bounds and content fingerprints — byte-exact and pinned by vectors — independent of viewport generation.
6. **Content identity is separate from World State identity and viewport state.** Current M1 scene content is derived from Map Initial State and active Spatial Reference facts while `WorldStateRevision` remains `NotEvaluated`; neither camera, viewport size nor DPI participates in content identity (§6.2).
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

Every content item carries `SceneItemSource.MapId`, `ObjectIdentityId`, `GeometryComponentId`, `RevisionId` and `ObjectTypeKey`.

- `SceneItemSource.MapId` equals both `PresentationContext.MapId` and `MapInitialStateContentIdentity.MapId`.
- `SceneItemSource.RevisionId` equals `MapInitialStateContentIdentity.RevisionId`.
- It is never compared with `WorldStateRevision.Evaluated`; current M1 content is `NotEvaluated`.
- The content result and final snapshot carry the exact Map Initial State identity, active Spatial Reference identity and SceneContentIdentity used for projection.
- Every item provenance value is cross-checked during assembly; any mismatch rejects the entire candidate. No partial item set is assembled or published.

### 5.4 Coordinate constraints and numeric conversion

All geometry coordinates remain Map-space binary64 values until the Desktop renderer's declared conversion boundary. The active immutable `SpatialReferenceDefinitionIdentity` (SpatialReferenceId, DefinitionVersion and DefinitionFingerprint) is a separate authoritative scene-content input; it is not a WorldStateRevision.

For every geometry manifest, its SpatialReferenceId, axis order, coordinate unit and precision-profile identity must match the validated active Spatial Reference definition used by the projection. If geometry manifests exist, the active definition must carry a non-null precision profile and the profile must match each manifest. A profile-free Spatial Reference is permitted only for an empty content projection with zero geometry manifests. Missing, cross-Project, invalid or mismatched definitions fail closed; the source-free background-only blank-scene path does not require a Spatial Reference identity.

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

- The source-free background-only M1 blank-scene path remains assembler/result schema v1 and uses SCID/1.
- Every content-projection request/result uses SceneAssemblerVersion 2, content-result schema version 2 and SCID/2 — including a content projection that yields zero content items.
- A content-scene assembly may include the neutral background item, but the final snapshot identity is SCID/2 whenever Map Initial State or Spatial Reference source facts were consumed.
- ContextFingerprint remains the exact PRA-01 request-envelope stamp; it is not replaced by SceneContentIdentity.
- The result and final snapshot carry the original ContextFingerprint, SceneContentIdentity, MapInitialStateContentIdentity and SpatialReferenceDefinitionIdentity.
- Assembly remains immutable and fail-closed; any required input mismatch rejects the entire candidate.

### 6.2 Scene content identity, source authority, viewport isolation and publication (r13)

**Normative status.** This r13 section supersedes the r10-era MapInitialStateRevisionIdentity → WorldStateRevision.Evaluated design and the blanket NotEvaluated/blank-scene restriction. The governing M1 Profile §3.2 amendment is integrated by PR #69 and takes precedence. The current M1 content path remains NotEvaluated.

#### 6.2.1 Normative identity vocabulary

The following are separate identities and must never be conflated:

| Identity | Meaning | Authority |
|---|---|---|
| `WorldStateRevision` | Whether an authoritative World State reconstruction has been evaluated | Core Domain/Application reconstruction read path; M1 remains `NotEvaluated` |
| `MapInitialStateContentIdentity` | Exact immutable time-zero Map Initial State revision used by the projection | Application, from Domain `MapInitialStateService.ReadActiveState` |
| `SpatialReferenceDefinitionIdentity` | Exact immutable Spatial Reference definition actively bound to the Map and used to interpret geometry | Application, from authoritative Map binding plus validated immutable Spatial Reference definition |
| `ContextFingerprint` | PRA-01 request-envelope identity, including ViewportGeneration | PresentationContext canonicalizer schema 1 |
| `SceneContentIdentity` | Identity of the inputs that determine one scene-content projection | DESIGN-SCENE SCID/2 |
| `SceneItem.ContentFingerprint` | Item's own geometry/style/provenance content equality contract | DESIGN-SCENE §5.6 |
| `SceneSnapshotVersion` | Publisher-assigned monotonic publication sequence | PRA-01 publisher |

A Map Initial State revision or Spatial Reference identity is never copied, wrapped, concatenated, hashed, or relabelled into `WorldStateRevision.Evaluated`.

#### 6.2.2 Application-owned source identities

##### 6.2.2.1 Map Initial State content identity

Introduce the immutable Application-owned result type:

```csharp
// Assembly: WorldView.Application
// Namespace: WorldView.Application.Abstractions
public sealed record MapInitialStateContentIdentity
{
    public Guid ProjectId { get; }
    public Guid MapId { get; }
    public Guid RevisionId { get; }

    // Private constructor; internal factory only.
    // Reject Guid.Empty for every field.
}
```

Its semantic identity is exactly `ProjectId + MapId + RevisionId`. The type has no public constructor, public factory or public init accessor; production creation is internal to the Application assembly.

The sole production creation path is Application code consuming the Domain authority:

1. Validate the requested Project and Map.
2. Call `MapInitialStateService.ReadActiveState(database, projectId, mapId)`.
3. Require the returned revision and cursor ProjectId/MapId to match the request.
4. Require `Snapshot.Revision.RevisionId == Cursor.ActiveRevisionId`.
5. Rely on the Domain read's fail-closed content-fingerprint and geometry-manifest verification.
6. Construct the typed identity from the returned immutable revision record.

The active cursor version is read-consistency evidence only. It is not part of the semantic identity and is not serialized into SCID/2. A cursor-version-only change that retains the same active revision does not change SceneContentIdentity.

Presentation receives the typed identity. It never queries persistence, creates GUIDs, derives identity from UI/cache state, or accepts arbitrary caller-supplied strings/GUIDs.

##### 6.2.2.2 Active Spatial Reference definition identity

Introduce the immutable Application-owned result type:

```csharp
// Assembly: WorldView.Application
// Namespace: WorldView.Application.Abstractions
public sealed record SpatialReferenceDefinitionIdentity
{
    public Guid ProjectId { get; }
    public string SpatialReferenceId { get; }
    public int DefinitionVersion { get; }
    public string DefinitionFingerprint { get; }

    // Private constructor; internal factory only.
    // Reject empty ProjectId, blank SpatialReferenceId,
    // DefinitionVersion < 1, and non-canonical SHA-256 fingerprints.
}
```

Its semantic identity is exactly:

- ProjectId;
- SpatialReferenceId;
- DefinitionVersion;
- DefinitionFingerprint.

The type has no public constructor, public factory or public init accessor. The sole production creation path is Application code consuming authoritative Map and Spatial Reference facts:

1. Read the Map record for the requested ProjectId/MapId.
2. Require Map.ProjectId and Map.MapId to match the validated request.
3. Require a non-empty active Map.SpatialReferenceId for a content-scene request.
4. Read the immutable Spatial Reference definition identified by that active binding.
5. Require definition.ProjectId to equal the Map.ProjectId and definition.SpatialReferenceId to equal Map.SpatialReferenceId.
6. Validate the definition and its DefinitionFingerprint through the Domain Spatial Reference rules.
7. Copy the validated immutable identity fields into the Application-owned result type.

A missing active binding, missing definition, cross-Project definition, or invalid definition fingerprint is a fail-closed content-projection failure. A profile-free Spatial Reference is valid for an empty content projection; when any first-slice geometry manifest is present, the active definition must carry a non-null precision profile and that profile must match every manifest. The background-only blank-scene path does not require this identity.

Profile Adoption may install a new immutable definition and change the active Map binding. Such a change changes SceneContentIdentity even when the active Map Initial State revision remains unchanged.

##### 6.2.2.3 Dependency direction and ownership

Both identity result types live in the existing `WorldView.Application.Abstractions` namespace inside the `WorldView.Application` assembly. The existing dependency direction remains:

`WorldView.Domain ← WorldView.Application ← WorldView.Presentation`

Application owns the authority/read composition. Domain owns the underlying records and validation. Presentation only receives and validates the immutable result types. The Map record, active Initial State snapshot/cursor and Spatial Reference definition are gathered sequentially within one Application scene-input read. After a successful source-changing Application command, the Desktop host/orchestrator immediately invokes that read use case, passes the validated identity results to Presentation, and updates the latest desired SceneContentIdentity before returning to the UI event loop or scheduling background projection work. Application never references or calls Presentation; the existing dependency direction remains one-way. There is no asynchronous gap between the successful mutation and the host's refresh/invalidation. No generic event bus, polling service, distributed coordination or multi-user concurrency infrastructure is introduced. No new assembly or project-reference cycle is introduced.

The current Map Space contract establishes one immutable MapSpaceId per Map, with MapSpaceId not independently mutable or shareable between Maps. Therefore MapId is the scene identity anchor; SCID/2 does not duplicate MapSpaceId. The amendment does not redefine Map Space ownership.

##### 6.2.2.4 Projection input closure

For the WP-40-B1 first slice, the content projection input set is:

- the immutable active Map Initial State revision and its member payloads;
- the geometry-component manifests embedded in those immutable member payloads;
- the referenced immutable content-addressed Asset bytes, verified against the manifest content hashes;
- the active immutable Spatial Reference definition, including its coordinate interpretation and precision profile;
- the pinned Object Type semantics/schema and the DESIGN-SCENE assembler version;
- the semantic PresentationContext fields and style/font tokens.

The Map Initial State member's ObjectIdentityId resolves to an ObjectRecord whose ObjectTypeSemanticsId and ObjectTypeSchemaVersion are pinned at Bound; the ObjectTypeRecord.TypeKey is stable. These pins are transitively anchored by the ObjectIdentityId in the immutable Map Initial State revision, and any code-level descriptor change must bump SceneAssemblerVersion. Mutable ObjectTypeRecord.DisplayName and mutable current ObjectDefinitionRecord payload/hash are not projection inputs. The WP-40-B1 adapter must not use them to derive geometry content. If source inspection finds that any mutable Object Definition or other mutable external fact affects projected output, its validated identity/hash must be added to SceneContentIdentity before implementation; otherwise that dependency must be excluded from the projection. No untracked mutable input is permitted.

The Asset content hashes are already embedded in the immutable Initial State membership manifests; the Asset bytes are content-addressed and immutable. They therefore remain covered by the Map Initial State revision identity, with byte integrity re-verified before use.

#### 6.2.3 WorldStateRevision and NotEvaluated admission

##### 6.2.3.1 Current M1 state

For the current M1 time-zero content path:

- `PresentationContext.WorldStateRevision` remains `NotEvaluated`.
- The r8 DESIGN-SCENE proposal to change `WorldStateRevision.Evaluated` from `string` to `MapInitialStateRevisionIdentity` is withdrawn. This amendment does not change the `WorldStateRevision` API/type. A future Application-owned `WorldStateEvaluationIdentity` may be designed only with a separate accepted contract amendment.
- No Map Initial State revision or Spatial Reference identity is wrapped into `Evaluated`.
- No World State reconstruction is claimed.
- `HistoricalTime` must equal `HistoricalTime.Epoch`; a non-zero time remains `Unsupported` for this first-slice projection.

A future `Evaluated` state is allowed only when the authoritative Core Domain/Application World State reconstruction read path exists and produces stable identity semantics tied to Map, Branch and HistoricalTime. This proposal does not define or authorize a future Evaluated identity type or any arbitrary string input; a separate accepted contract amendment must define that typed authority before such content is implemented.

##### 6.2.3.2 Component authority matrix

| Current component | Source | Requires reconstructed World State? | Admission while NotEvaluated |
|---|---|---:|---|
| `BlankBackgroundItem` | Presentation-only neutral background token | No | Allowed; unchanged blank-scene path |
| `ScenePointItem` for POI `location` | Active Initial State member + its immutable geometry manifest/Asset | No | Allowed |
| `SceneLineItem` for River `centerline` | Active Initial State member + its immutable geometry manifest/Asset | No | Allowed |
| `ScenePolygonItem` for Landmass `extent` | Active Initial State member + its immutable geometry manifest/Asset | No | Allowed |
| Any post-zero dynamic state, Event/Command-derived state, reconstructed world-state fact, or component whose meaning requires evaluated World State | Future World State reconstruction | Yes | Rejected |
| Unknown Object Type, unknown geometry role/family, mixed-authority or unclassified component | Unknown | Unknown | Rejected |

The Point/Line/Polygon components are projections of the formal Map Initial State, not reconstructions of the world's state at a later HistoricalTime. Their source revision is the Map Initial State revision. The component set is closed and versioned; unknown or mixed-authority inputs fail closed.

#### 6.2.4 SceneContentIdentity and request freshness

##### 6.2.4.1 Two active identity forms

- **SCID/1** remains the exact context-only identity for the background-only M1 blank-scene assembler v1, when no Map Initial State or Spatial Reference source is consumed. Existing SCID-V1…V4 byte streams and digests remain unchanged as historical regression vectors; the active blank-scene vector is SCID1-BLANK-V1 (§22.1).
- **SCID/2** is mandatory for every WP-40-B1 content-projection request/result, including a projection that yields zero content items, and any later content scene using this source-identity contract. SCID/1 must never identify a content-projection result because it lacks the Map Initial State and active Spatial Reference identities.

SceneContentIdentity equality is the pair `(IdentitySchemaVersion, SHA-256 digest)`. Identities from different schema versions are never compared as equal.

The first content assembler uses `SceneAssemblerVersion = 2` and content-result schema version 2. This is a new, unreleased capability; no compatibility adapter for a previously released content schema is required.

##### 6.2.4.2 SceneContentIdentity inputs

SCID/2 covers:

1. ProjectId;
2. all semantic PresentationContext fields used by SCID/1, with ViewportGeneration omitted;
3. Map Initial State RevisionId (with MapId binding checked against PresentationContext.MapId);
4. active SpatialReferenceId, DefinitionVersion and DefinitionFingerprint;
5. the existing style/font tokens and SceneAssemblerVersion.

ProjectId is encoded once. The Map Initial State identity and Spatial Reference identity must both carry that same ProjectId. MapId is encoded once from PresentationContext and must equal MapInitialStateContentIdentity.MapId. The active Spatial Reference definition must be the one bound to that same Map.

No cursor version, wall-clock timestamp, SnapshotVersion, worker/task identity, thread/process ID, UI state, cache state, or viewport generation participates in SCID/2.

##### 6.2.4.3 Request identity and PRA-01 boundary

PRA-01 ContextFingerprint schema 1 is unchanged. It continues to stamp each subsystem result with the exact PresentationContext of the request that produced it; no result is relabelled.

For the content-projection subsystem, the scene-specific desired freshness key is **SceneContentIdentity alone**. ContextFingerprint remains the exact stamp of the request that produced the result; it is not part of the content-rebuild key because it includes ViewportGeneration.

- A Map Initial State revision change may leave ContextFingerprint unchanged but changes SCID/2 and issues a new content projection request.
- An active Spatial Reference definition change may leave ContextFingerprint unchanged but changes SCID/2 and issues a new content projection request.
- A semantic PresentationContext change changes SCID/2 and issues a new request.
- A ViewportGeneration-only change changes ContextFingerprint but not SCID/2 and does not issue a content projection request; the already-published snapshot remains usable by later frames under the existing viewport/frame contract.
- A cursor-version-only change that retains the active revision and active Spatial Reference definition changes neither identity and does not issue a content projection request.

The content coordinator must compare a completed candidate's SceneContentIdentity to the latest desired SceneContentIdentity immediately before assembly and again immediately before publication. A result with an old SceneContentIdentity is rejected even if its ContextFingerprint equals the current request's fingerprint. The result must also retain the exact ContextFingerprint of the request that produced it; it is never re-stamped. The final identity check and the PRA-01 publisher call occur synchronously in the same serialized coordinator turn, with no asynchronous yield between them. Likewise, the Desktop host/orchestrator must obtain and pass the post-command source identities to Presentation before any prior background result can be published; Application remains unaware of Presentation. This is the scene-specific stale-result gate; it does not alter PRA-01's generic result envelope, canonicalizer or ContextFingerprint schema.

A content result carries:
- the exact ContextFingerprint of the request that produced it;
- the SCID/2 SceneContentIdentity;
- the MapInitialStateContentIdentity actually read/projected;
- the SpatialReferenceDefinitionIdentity actually used;
- the immutable projected items.

The assembler requires all four identities to match the expected request and requires every SceneItemSource.MapId/RevisionId to match the Map Initial State identity. The assembled SceneSnapshot retains the SceneContentIdentity as immutable snapshot metadata.

##### 6.2.4.4 Publication and stale-result behavior

- A result is assembled only when ContextFingerprint, SceneContentIdentity, Map Initial State identity, Spatial Reference identity, schema and every item provenance field match.
- Before publication, the content coordinator rechecks that the candidate SceneContentIdentity is still the latest desired identity.
- A superseded candidate is rejected as a whole. The previously published complete snapshot remains available until a valid replacement is ready.
- The existing PRA-01 atomic snapshot reference exchange and last-known-good behavior remain unchanged.
- No result is re-stamped or relabelled with a different ContextFingerprint. A published immutable snapshot may remain in use across viewport-only changes under the frame rule in this section; its original ContextFingerprint remains attached. No cache/reuse mechanism is introduced by this amendment.
- The design remains local single-user desktop software; this amendment adds no distributed, multi-user or generalized concurrency architecture.

#### 6.2.5 SCID/1 and SCID/2 canonical binary encoding

##### 6.2.5.1 SCID/1 source-free blank-scene encoding

SCID/1 remains byte-for-byte unchanged from the r5–r8 schema. It is now restricted in production to the source-free M1 background-only blank-scene path: no Map Initial State revision or Spatial Reference definition is consumed, `WorldStateRevision` must be `NotEvaluated`, and `SceneAssemblerVersion` is 1. SCID/1 is never used for a content-projection request/result, including an empty content result.

The exact stream is the existing `PresentationContextCanonicalizer` schema-1 field sequence with `ViewportGeneration` omitted, prefixed by the domain header. Its field order and encodings are:

| Field | Encoding |
|---|---|
| Header | ASCII `SCID` (4 bytes) + `i32 LE` identity schema version = 1 |
| MapId | 16 bytes, .NET `Guid.ToByteArray()` mixed-endian form |
| BranchId | `u8` flag `0x00` absent / `0x01` + 16-byte Guid present |
| RootHistoryId | 16 bytes, same Guid form |
| HistoricalTime | `i64 LE` DayNumber + `i32 LE` OffsetSeconds |
| WorldStateRevision | `u8` `0x01` = NotEvaluated; `0x02` + strict string = Evaluated (historical serialization branch only; rejected by the current M1 blank-scene admission rule) |
| Projection | `u8` `0x01` = NotConfigured; `0x02` + DefinitionId string + DefinitionVersion string = Configured |
| StyleToken | strict string |
| FontToken | strict string |
| SceneAssemblerVersion | `i32 LE` |

`ViewportGeneration` is omitted. SHA-256 covers the entire stream, including the header. Guids use the exact `Guid.ToByteArray()` byte order; implementations in other languages must reproduce it exactly.

SCID/1 string fields use `[i32 LE UTF-8 byte length][strict UTF-8 bytes]`, with a legal length of 1…65,535 bytes. Reject empty strings, oversized strings and unpaired UTF-16 surrogates before emitting any byte. Do not normalize Unicode or fold case. Absence is represented only by the field/category flags, never by an empty string. These are SCID/1 rules and do not modify ContextFingerprint schema 1 or §5.6 content-count encodings.

The old SCID-V1…V4 streams remain historical test-only references (§15.2); the active blank-scene vector is SCID1-BLANK-V1 (§22.1).

##### 6.2.5.2 SCID/2 domain header and field order

The canonical byte stream is:

| Order | Field | Encoding |
|---:|---|---|
| 1 | Domain header | ASCII `SCID` (4 bytes) + `i32 LE` identity schema version = 2 |
| 2 | ProjectId | 16 bytes using .NET `Guid.ToByteArray()` fixed mixed-endian form |
| 3 | MapId | 16 bytes using the same Guid form; must equal MapInitialStateContentIdentity.MapId |
| 4 | MapInitialStateRevisionId | 16 bytes using the same Guid form |
| 5 | BranchId | `u8 0x00` absent, or `u8 0x01` + 16-byte Guid |
| 6 | RootHistoryId | 16-byte Guid |
| 7 | HistoricalTime | `i64 LE DayNumber` + `i32 LE OffsetSeconds` |
| 8 | WorldStateRevision | `u8 0x01` = NotEvaluated; or reserved `u8 0x02` + strict SCID string (not admitted by current M1 content assembler v2) |
| 9 | Projection | `u8 0x01` = NotConfigured; or `u8 0x02` + two strict SCID strings (DefinitionId, DefinitionVersion) |
| 10 | SpatialReferenceId | strict SCID string |
| 11 | Spatial Reference DefinitionVersion | positive `i32 LE` |
| 12 | Spatial Reference DefinitionFingerprint | exactly 32 raw bytes decoded from the validated 64-character lowercase hexadecimal SHA-256 |
| 13 | StyleToken | strict SCID string |
| 14 | FontToken | strict SCID string |
| 15 | SceneAssemblerVersion | `i32 LE` (= 2 for the first content assembler) |

All Guid fields use the exact mixed-endian 16-byte representation already pinned by ContextFingerprint schema 1 and SCID/1. Every multi-byte integer is signed two's-complement little-endian. The stream excludes ViewportGeneration.

##### 6.2.5.3 String rules

SCID/2 reuses the strict string rules already established for SCID/1:

- `string = [i32 LE UTF-8 byte length][strict UTF-8 bytes]`;
- legal byte length is 1…65,535;
- empty strings, oversized strings, invalid Unicode/unpaired surrogates are rejected before any byte is emitted;
- no Unicode normalization and no case folding;
- absent optional fields are represented only by their explicit presence/category byte, never by an empty string.

The SpatialReferenceId, StyleToken, FontToken and any Configured projection strings use this rule.

##### 6.2.5.4 Fingerprint rules

Spatial Reference DefinitionFingerprint is validated as exactly 64 lowercase hexadecimal characters before encoding, then decoded to exactly 32 bytes. Uppercase, malformed, truncated or non-hex forms fail closed. The raw 32 bytes are written without a length prefix.

The SHA-256 digest is computed over the entire SCID/2 stream, including the domain header. No JSON serialization, concatenation of textual objects, timestamps, cursor tokens or runtime identity values participate.

##### 6.2.5.5 Admission and version rules

Before emitting any byte, the encoder requires:

- ProjectId, MapId, Map Initial State RevisionId and RootHistoryId are non-empty; if BranchId is present, it is non-empty;
- MapInitialStateContentIdentity.ProjectId equals SpatialReferenceDefinitionIdentity.ProjectId;
- MapInitialStateContentIdentity.MapId equals PresentationContext.MapId;
- the Spatial Reference identity belongs to the same Project and matches the active Map binding;
- DefinitionVersion is positive;
- DefinitionFingerprint is canonical lowercase SHA-256;
- WorldStateRevision and Projection are recognized closed types; for the current M1 content assembler v2, WorldStateRevision must specifically be NotEvaluated (the reserved Evaluated wire branch is rejected);
- SceneAssemblerVersion is supported by the SCID/2 content assembler.

Any failure is a typed rejection before a partial stream or digest is returned. Unknown schema versions are rejected; cross-schema digest comparison is forbidden.

#### 6.2.6 Scene provenance and assembly consistency

The following provenance checks apply:

- Every content item continues to carry `SceneItemSource.MapId`, `ObjectIdentityId`, `GeometryComponentId`, `RevisionId` and `ObjectTypeKey`.
- `SceneItemSource.MapId` must equal both PresentationContext.MapId and MapInitialStateContentIdentity.MapId.
- `SceneItemSource.RevisionId` must equal MapInitialStateContentIdentity.RevisionId.
- It must not be compared with `WorldStateRevision.Evaluated`; the current M1 content path is `NotEvaluated`.
- Every manifest's SpatialReferenceId, axis order, unit and precision-profile identity must match the validated active Spatial Reference definition used by the projection.
- The content result and assembled snapshot carry both typed source identities and SCID/2.

Any mismatch rejects the entire projection/assembly. No item is silently skipped or partially published.

### 6.3 Snapshot-level bounds and diagnostics

- `SceneSnapshot` gains two assembler-computed bounds: `GeometryBounds` (fold of `Union` over every content item's `GeometryBounds` across all layers) and `RenderBounds` (same over `RenderBounds`). Presentation-only items contribute `Empty`; an empty scene yields `Empty` for both. `SceneSnapshotDiagnostics` gains content-item counts. None of these enter any fingerprint.
- **Contract-revision note:** this revises the current implementation comment of `SceneSnapshot` ("no map bounds/extent") and aligns it with the Renderer Contract V0.1 §4.3 conceptual shape. It is safe because both bounds are content-derived — never a restatement of Map Extent (companion contract §4.3) — and because the M1 Profile §5.1 invariant "no fabricated bounds for the blank scene" is preserved by `Empty`.
- Everything else about the snapshot (ownership, atomic publication, version monotonicity) is unchanged.

## 7. Empty vs non-empty scenes

- **Source-free blank scene:** background-only snapshot produced without consuming Map Initial State or Spatial Reference source facts; uses assembler v1 and SCID/1.
- **Empty content projection:** a content-projection request that reads an active Map Initial State revision and active Spatial Reference definition but yields zero content items; it is a complete snapshot under assembler/result schema v2 and SCID/2. A profile-free active Spatial Reference is valid for this case because no geometry manifest requires a precision profile.
- **Non-empty content projection:** background plus the admitted Point/Line/Polygon content layer; uses SCID/2 and all provenance/Spatial Reference admission checks.
- Empty snapshots remain complete snapshots subject to all publication guarantees. They are not a special partial-success case.

## 8. Scene rebuild and version-change rules

A scene rebuild is a content projection plus immutable snapshot assembly.

1. **Rebuild triggers.** Rebuild when ProjectId/MapId, BranchId/RootHistoryId/HistoricalTime, active Map Initial State RevisionId, active Spatial Reference definition identity (ID/version/fingerprint), semantic PresentationContext fields, Projection, StyleToken, FontToken or SceneAssemblerVersion changes. A future World State reconstruction identity may participate only after a separate accepted amendment.
2. **Trigger wiring.** After a successful source-changing Application command, the Desktop host/orchestrator immediately invokes the Application scene-input read use case, passes the validated identities to Presentation, and updates the latest desired SceneContentIdentity before returning to the UI event loop or scheduling background projection. No asynchronous gap, global event bus or polling service is introduced.
3. **Never triggers.** ViewportGeneration, pan, zoom, resize, DPI, clipping, visible-region changes, CursorVersion when active RevisionId is unchanged, redo-child selection when active revision is unchanged, publication SnapshotVersion, timestamps and runtime process state do not independently trigger content projection.
4. **Freshness.** SceneContentIdentity alone is the content freshness key. ContextFingerprint remains the exact immutable request stamp. A Map Initial State or Spatial Reference source change triggers projection and invalidates old candidates even if ContextFingerprint is unchanged.
5. **Versioning.** Any change to item, style, bounds, fingerprint or identity semantics bumps the result schema and assembler version together. SCID/2 is schema version 2; unknown versions fail closed.
6. **No cache contract in V1.** No cross-fingerprint result reuse, chunk cache, LOD cache or batching cache is introduced by this amendment.

## 9. Error handling

### 9.1 Identity and source failure behavior

| Condition | Outcome |
|---|---|
| WorldStateRevision is NotEvaluated and item is one of the closed Map Initial State Point/Line/Polygon components | Allowed |
| WorldStateRevision is NotEvaluated and component requires reconstructed World State | Rejected |
| HistoricalTime is not Epoch | Unsupported; no content snapshot |
| No active Map Initial State revision or snapshot/cursor mismatch | Domain read failure; no projection |
| No active Spatial Reference binding for content scene | Rejected |
| Missing/cross-Project/invalid Spatial Reference definition | Rejected |
| Manifest SpatialReferenceId/axis/unit/profile differs from active validated definition | Rejected |
| Result ContextFingerprint mismatch | Rejected |
| Result SCID/2 or either source identity differs from latest desired identity | Rejected as stale |
| Any item provenance MapId/RevisionId mismatch | Whole projection/assembly rejected |
| Unknown SCID schema, malformed fingerprint, invalid string or GUID | Typed rejection before encoding |
| Viewport-only change | No content rebuild; next frame uses current camera/generation |

Additional existing fail-closed rules remain:

| Condition | Outcome |
|---|---|
| Invalid item (§5.9, including invalid fingerprint) | Whole-projection failure with object/component diagnostic; no partial scene |
| `curve`-family component without declared flattening derivation | Projection failure; no silent linearization |
| Non-finite geometry or invalid bounds | Whole-projection failure |
| Renderer conversion overflow/non-finite value | Frame/render failure; no corrupted coordinate substitution |

## 10. Test scenarios (acceptance matrix)

| ID | Scenario | Setup | Expected |
|---|---|---|---|
| SCN-001 | Projection of a first-slice set | POI / River / Landmass members of an active revision | one item per (object, component); IDs deterministic across two assemblies of identical inputs |
| SCN-002 | Enumeration-order independence | same inputs, shuffled member iteration order | identical scene ordering and identical content fingerprints |
| SCN-003 | Bounds of the three kinds | point, line, polygon with a hole | `GeometryBounds` exact; `RenderBounds` = GB expanded by the kind's ink margin; snapshot bounds = unions |
| SCN-004 | Source-free blank scene | request a background-only scene without reading Map Initial State or Spatial Reference sources | SCID/1 background-only snapshot; both snapshot bounds `Empty`; renderer draws background |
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
| SCN-033 | Identity composition pinned | same semantic PresentationContext and same Map/SR source identities with a different `ViewportGeneration` | `ContextFingerprint` differs; `SceneContentIdentity` is identical |
| **SCN-034** | Stale content result | a content result carries an old Map Initial State or Spatial Reference identity while the latest desired ContextFingerprint is unchanged | SCID/2 differs; assembly/publication rejected; previous snapshot stays published |
| **SCN-035** | NotEvaluated admission and time-zero boundary | closed Map Initial State Point/Line/Polygon components under NotEvaluated; a World-State-required component; Evaluated or HistoricalTime ≠ Epoch | closed components admitted; World-State-required component rejected; current M1 Evaluated rejected; non-epoch projection Unsupported |
| **SCN-036** | Type and equality contract | reflection/architecture test over the §5.2 matrix; caller's buffer mutated after construction; derived leaf compared via base Equals | no public fields and no `set`/`init` accessors; the item is unaffected; no exposed `ImmutableArray<T>`; equality follows the matrix (items: type+ItemId+fingerprint; containers: reference identity; value types: value equality) |
| SCN-037 | Pixel-space backend conversion | vertices at magnitudes 10^3 / 10^6 / 10^9 and several zoom levels | drawn position within `4 · 2^-24 · P` logical pixels of the binary64 transform result (companion contract §8.4) |
| **SCN-038** | `Expand` margin rules (r4) | `Expand(0)`; `Expand(m > 0)`; `Expand(m < 0)`; `Expand` on `Empty` | `Expand(0)` returns a value with every field identical (no rounding applied); `m > 0` outward-rounded; `m < 0` argument rejection; `Empty` stays `Empty` |
| **SCN-039** | Fingerprint value-type contract (r4) | `default(SceneContentFingerprint)`; `TryCopyTo`; mutation attempt on a copied span; `GetHashCode`/`ToString` of valid and default values | default is `IsValid == false`; an item constructor rejects it; no `byte[]`/memory reference escapes; copied spans are defensive; hash = FNV-1a over bytes (default → 0); `ToString` = `contentfp:` + 64 lowercase hex (default → `contentfp:invalid`) |
| **SCN-040** | Pinned vectors (r4) | encode SCN-V1/V2/V3 exactly as §5.6 tabulates and digest | byte stream and SHA-256 match the pinned hex values on Windows/macOS, Debug/Release |
| **SCN-041** | Mid-flight pan | issue content request A; advance ViewportGeneration without issuing a new content request; complete A | SceneContentIdentity remains desired; A retains its original ContextFingerprint and publishes atomically; no supersession or blank period (§6.2.4.4) |
| **SCN-042** | Superseded candidate | issue request A; change Map Initial State or Spatial Reference identity and issue request B while A is in flight; complete A then B | A is rejected by SCID/2 mismatch even if ContextFingerprint is equal; previous snapshot is retained until B passes; B replaces atomically (§6.2.4.4) |
| **SCN-043** | Map Initial State provenance consistency | content result carries MapInitialStateContentIdentity X; an item whose SceneItemSource.RevisionId ≠ X.RevisionId or whose MapId differs | assembly rejected; previous snapshot remains published |
| **SCN-044** | Map Initial State identity admission | valid ProjectId/MapId/RevisionId; Guid.Empty in any field; null | valid identity accepted only from the internal Application factory; empty/null rejected; no default identity instance exists |
| **SCN-045** | No Map identity may become Evaluated | attempt to pass MapInitialStateContentIdentity into WorldStateRevision.Evaluated or encode an arbitrary string/GUID as authority | current M1 content remains NotEvaluated; Map identity cannot be wrapped into Evaluated; typed rejection and no SCID bytes |
| **SCN-046** | Historical SCID/1 Evaluated serialization | test-only serializer fixtures for old SCID-V1…V4 | exact historical bytes/digests remain unchanged; no production M1 path constructs Evaluated from a Map Initial State revision |
| **SCN-047** | SCID/1 and SCID/2 string encoding basics (r7 — SCN-R6-F02) | 1-byte ASCII; `U+4E2D`; `U+00E9`; `U+1F600`; valid surrogate pair `U+10437` | byte-count lengths 1 / 3 / 2 / 4 / 4; each prefix = `i32 LE` of the UTF-8 byte count; the pair encodes as `F0 90 90 B7` |
| **SCN-048** | SCID/1 and SCID/2 length bounds (r7 — SCN-R6-F02) | 65,535 UTF-8 bytes; 65,536 bytes; empty string; an absent optional field | 65,535 accepted; 65,536 rejected with a typed failure (no truncation, no clamp); empty string rejected (absence is expressed only by presence flags); absent fields never encode an empty string |
| **SCN-049** | SCID/1 and SCID/2 strict encoding (r7 — SCN-R6-F02) | unpaired high surrogate `U+D800`; unpaired low surrogate `U+DC00` | both rejected with a typed failure before any byte is emitted; no `U+FFFD` substitution (the lossy default fallback is not used); the emitted stream never contains `EF BF BD` from substitution |
| **SCN-050** | SCID/1 and SCID/2 normalization / case neutrality (r7 — SCN-R6-F02) | NFC `U+00E9` vs NFD `e`+`U+0301`; `A` vs `a` | no normalization, no folding: 2 bytes vs 3 bytes, different streams, different digests; different identities by contract |
| **SCN-051** | SCID/1 boundary with ContextFingerprint schema 1 (r7 — SCN-R6-F02) | existing canonicalizer streams re-encoded through the shared field conventions; §5.6 content encoding exercised | ContextFingerprint streams and digests unchanged (including SCID-V1's gen-7/gen-8 relation, §15.2); canonicalizer schema stays 1; the 65,535-byte bound is not applied to §5.6 count fields |
| **SCN-052** | Identity construction authority | reflection/compile probes from a Presentation caller for MapInitialStateContentIdentity and SpatialReferenceDefinitionIdentity; inspect public constructors/factories/init and declaring assembly | no public constructor, factory or init accessor; both types reside in WorldView.Application; Presentation can only receive values returned by Application |
| **SCN-053** | Application authoritative minting | Application read path obtains MapInitialStateService.ReadActiveState and the active Map Spatial Reference binding/definition; construct each identity twice | Map identity equals authoritative ProjectId/MapId/RevisionId; Spatial Reference identity equals the active validated definition fields; values compare equal; no public or Presentation minting path exists |
| **SCN-054** | Dependency direction and assembly ownership | architecture test over csproj ProjectReferences and compiled assembly references | `Domain → Application → Presentation` holds; no `Application → Presentation` reference exists; both identity types are in `WorldView.Application.Abstractions` inside `WorldView.Application` |
| **SCN-055** | No empty/forged identity reaches SCID/2 | Guid.Empty in ProjectId/MapId/RevisionId/RootHistoryId/BranchId; invalid SR id/version/fingerprint; arbitrary caller strings | typed rejection before bytes; current M1 remains NotEvaluated; no arbitrary caller value becomes an authoritative identity |
| **SCN-056** | Legacy encoding preservation | verify historical SCID-V1…V4 references; re-check ContextFingerprint schema 1; encode SCID1-BLANK-V1 and SCID2-V1…V8 | historical SCID/1 bytes/digests unchanged; ContextFingerprint schema 1 unchanged; active blank-scene and content identity vectors match §22.1 |
| SCN-057 | Map Initial State identity authority | ReadActiveState result with matching and mismatched ProjectId/MapId/RevisionId/Cursor.ActiveRevisionId | Only the exact authoritative snapshot/cursor pair yields the typed identity |
| SCN-058 | Spatial Reference identity authority | active Map binding, immutable definition, altered fingerprint, cross-Project definition | Only the validated active immutable definition yields the typed identity |
| SCN-059 | Map revision freshness | same ContextFingerprint and Spatial Reference identity; change only active RevisionId | SCID/2 changes; old result is rejected |
| SCN-060 | Spatial Reference freshness | same ContextFingerprint and Map Initial State RevisionId; change SR ID/version/fingerprint | SCID/2 changes; old result is rejected |
| SCN-061 | Cursor and viewport invariance | change CursorVersion only; change ViewportGeneration only | SCID/2 unchanged; ContextFingerprint changes only for viewport generation |
| SCN-062 | NotEvaluated content admission | background, POI point, River line, Landmass polygon | all closed Map Initial State components admitted under NotEvaluated |
| SCN-063 | World-State-required component | inject post-zero or reconstructed-state component under NotEvaluated | rejected before snapshot publication |
| SCN-064 | Dual-identity stale result | result has old Map identity or old SR identity while ContextFingerprint matches | whole candidate rejected; last-known-good snapshot retained |
| SCN-065 | SCID/2 pinned vectors | V1–V8 streams and digests | exact bytes/lengths/digests match §22.1.2 on Windows/macOS, Debug/Release |
| SCN-066 | SCID/1 preservation | verify legacy SCID-V1…V4 against test-only reference fixtures and encode active SCID1-BLANK-V1 | all historical bytes/digests remain unchanged; blank-scene vector matches §22.1.1; SCID/1 production encoding is used only for source-free blank scene; historical Evaluated vectors are test-only |
| SCN-067 | SCID/2 invalid inputs | Project/Map mismatch, invalid fingerprint, empty identity, unknown version | typed rejection before any byte is emitted |
| SCN-068 | Spatial Reference manifest binding | manifest SR ID/axis/unit/profile differs from active immutable definition | projection rejected; no partial content |
| SCN-069 | Mutable definition exclusion / type pin | change ObjectDefinitionRecord payload or ObjectTypeRecord.DisplayName without changing the Map Initial State revision; attempt to change the ObjectRecord's pinned ObjectTypeSemanticsId/schema | first-slice geometry output and SCID/2 remain unchanged for mutable display/definition data that is not a projection input; pinned type-semantics mutation is rejected; if a mutable definition is intentionally consumed, its immutable hash must be added to SCID/2 before acceptance |
| SCN-070 | Empty content projection identity | valid empty Map Initial State revision with active profile-free Spatial Reference and zero geometry manifests | content projection returns a complete empty snapshot under SCID/2; SCID/1 is reserved for the source-free background-only path |

## 11. Non-goals

- No text/labels, symbols/decorations, raster/Field tiles, selection/highlight/interaction-feedback items (PRA-03/04/07/08).
- No curves/Bézier projection (deferred until a declared flattening derivation exists).
- No chunking, LOD, batching, caches (PRA-05); no spatial index/hit-testing (PRA-03).
- No constant-screen-size symbols and therefore no viewport-dependent bounds kind.
- No style sheets, per-layer visibility, opacity/blend modes or user-facing layer semantics (Phase 7 workspace panel).
- **No cross-fingerprint result reuse** (§6.2.4.4): every content-projection request re-runs the projection; the reuse mechanism belongs to the first viewport-dependent subsystem package with a separate PRA-01 §5.2 amendment.
- No scene persistence, no scene-as-export format (Phase 11).
- No change to the publication/coordinator machinery (WP-30B/PRA-01 semantics stand); no change to `PresentationContextCanonicalizer` encoding (schema 1 unchanged).

## 12. Downstream implementation dependencies

1. **WP-40-B1 remains blocked** until this r13 contract passes independent review and a new source-backed implementation taskbook is independently accepted.
2. Application must expose the two immutable source identities through Application-owned result types: `MapInitialStateContentIdentity` from `MapInitialStateService.ReadActiveState`, and `SpatialReferenceDefinitionIdentity` from the authoritative Map binding plus validated immutable Spatial Reference definition.
3. The Desktop host/orchestrator obtains those identities after a successful source-changing Application command and passes them to Presentation. Application must not reference Presentation; no new project or assembly is introduced.
4. Presentation computes SCID/2 from the unchanged PresentationContext plus both source identities; it does not query persistence or mint identities.
5. The content result carries the original ContextFingerprint, SCID/2 and both typed source identities. Assembly validates all identities and every item's MapId/RevisionId provenance and manifest-to-Spatial-Reference binding.
6. The content coordinator uses SceneContentIdentity alone as the scene-content freshness key. It updates the latest desired identity synchronously after source changes and checks it immediately before assembly and again immediately before publication.
7. Required evidence includes SCN-057…070, all SCID1/SCID2 vectors in §22.1, Windows Debug/Release mandatory CI, and macOS Debug/Release informational parity evidence.
8. No database migration is required; identities are derived from existing immutable Domain records. No Map Initial State, Spatial Reference or Profile Adoption semantics are changed.
9. This amendment does not authorize implementation. The Theme System remains deferred; no cross-fingerprint cache/reuse, distributed coordination or generalized concurrency infrastructure is introduced.

## 13. Task design decision records (D4, D5)

The work-package task statement requires decision records D1–D6. D1, D2, D3 and D6 are recorded in the companion extent contract §10; this section records the two scene-side decisions.

### D4 — At what granularity is the Scene derived (Map / Revision / other)?

- **Problem & impact:** derivation granularity decides correctness (a frame mixing source identities is a defect) and cost (rebuilding on camera changes is wasted work; caching across source identities risks stale output).
- **Options:** (A) one persistent per-Map scene cache; (B) rebuild every frame; (C) derive per semantic context + Map Initial State content identity + active Spatial Reference definition identity, publish atomically, and never rebuild on a viewport-only change.
- **Recommendation:** **C** (§6.2, §8). The content freshness key is SceneContentIdentity, which includes ProjectId, MapId, active Map Initial State RevisionId, active Spatial Reference ID/version/fingerprint and all semantic PresentationContext fields except ViewportGeneration. Current M1 remains WorldStateRevision.NotEvaluated.
- **Rationale:** the scene is a projection of resolved Map Initial State and its active coordinate interpretation; Map revision and Spatial Reference identity are separate authorities. Viewport state is pure transform state captured per frame. The content coordinator rejects stale candidates even when ContextFingerprint is unchanged but a source identity changes.
- **Impact:** no persistence; no change to PRA-01 publication machinery or PresentationContextCanonicalizer schema 1; two Application-owned source identity types; Desktop host orchestration; no Application → Presentation dependency.
- **Acceptance:** SCN-027…034, SCN-041…043 and SCN-057…070; existing R1P2_02 viewport-generation tests remain valid.

### D5 — How are geographic and local coordinates isolated?

- **Problem & impact:** a fictional world must never be silently given Earth longitude/latitude semantics; conversely, real-geography maps must not get planar formulas applied to angular coordinates.
- **Options:** (A) one global coordinate interpretation; (B) typed coordinate spaces plus an immutable active Spatial Reference binding, V1 LocalCartesian only.
- **Recommendation:** **B** (§5.4, §6.2). The four-space typed pipeline (Domain / Map / Viewport / Device) remains. The active SpatialReferenceDefinitionIdentity pins the immutable definition used to interpret map-space coordinates; each geometry manifest must match its SpatialReferenceId, axis order, unit and precision profile. The Domain → Map step is the identity in V1; Geographic/Projected references remain out of V1.
- **Rationale:** isolation by binding beats copied metadata. The active immutable definition cannot silently drift from the coordinate manifests that cite it; its identity is part of SCID/2 and changes trigger a new projection.
- **Impact:** Presentation references no platform or geo types; the renderer consumes map-space coordinates only through the camera transform; the numeric conversion from stored decimals is governed by the companion contract §8.
- **Acceptance:** SCN-012, SCN-014, SCN-037, SCN-058, SCN-060 and SCN-068; CRS-001/002/013 on the Domain side.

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

### 14.3 Parent-contract amendment notes (r13)

- M1 Profile §3.2 was amended and integrated by PR #69. It explicitly forbids using Map Initial State revision/cursor identity as `WorldStateRevision.Evaluated`.
- The old r8 Note 1 proposing a Map Initial State → Evaluated exception is withdrawn and superseded by r13. It is not a WP-40-B1 precondition.
- The current M1 scene path remains `WorldStateRevision.NotEvaluated`; the closed Map Initial State Point/Line/Polygon component set may be published because it does not claim reconstructed World State.
- PRA-01 ContextFingerprint schema 1, its canonicalizer and request-envelope semantics remain unchanged.
- The old r8 Note 2 about future result reuse across viewport generations remains deferred to the first viewport-dependent subsystem package.

### 14.4 Unresolved issues

| Issue | Why unresolved | Owner / next gate |
|---|---|---|
| Result reuse across generations (PRA-01 §5.2 refinement) | No viewport-dependent subsystem exists yet; building reuse now would be speculative | First viewport-dependent package (PRA-04/PRA-05), with a separate PRA-01 amendment |
| Per-item degradation policy for invalid items | Requires evidence from real content after the first projection | After WP-40-B1 acceptance evidence |
| Application scene-input read plumbing | The identity authorities and dependency direction are fixed; exact use-case composition and Desktop orchestration remain implementation details | New source-backed WP-40-B1 taskbook after r13 acceptance |
| Cross-platform identity verification | SCID1/SCID2 vectors are pinned; Windows Debug/Release are mandatory and macOS is informational | WP-40-B1 implementation test gate |
| Full combined Extent/Scene/Ownership acceptance | r13 resolves identity/admission conflicts only; other combined review items remain | Independent review of r13, then overall contract acceptance |

### 14.5 Sign-off readiness

| Ready for independent review in r13 | Still requires a later gate |
|---|---|
| Separate Map Initial State and Spatial Reference identities with Application authority | Full combined Extent/Scene/Ownership contract acceptance |
| NotEvaluated component admission matrix and fail-closed behavior | New source-backed WP-40-B1 implementation taskbook |
| SCID/1 source-free blank-scene restriction and SCID/2 content identity | Windows Debug/Release implementation CI and macOS informational parity evidence |
| SceneContentIdentity-only freshness, direct refresh and stale-result publication checks | Per-item degradation policy after real content evidence |
| Byte-exact SCID1-BLANK-V1 and SCID2-V1…V8 vectors (§22.1) | Future viewport-dependent result reuse requires a separate PRA-01 amendment |

The r13 identity amendment is integrated, but the full contract is **READY FOR INDEPENDENT REVIEW**, not yet accepted. WP-40-B1 production implementation remains blocked.

## 15. r5 revision history and review response

### 15.1 Response to the third independent review of r4 (SCN-R5-01…02)

| Review item | Finding | Disposition |
|---|---|---|
| **SCN-R5-01** | `SceneContentIdentity` was only a prose sketch ("SHA-256 over a canonical serialization of every context field except ViewportGeneration") — not independently implementable or verifiable. | §6.2.3 defines the complete byte-exact encoding `SCID/1`: the `SCID` domain-separation header with `u32 LE` schema version; field order identical to `PresentationContextCanonicalizer` schema 1 with `ViewportGeneration` omitted; every field's width, byte order and null/present encoding tabulated (including the Guid form and the typed `Evaluated` string form); SHA-256 scope; and fail-closed unknown-schema handling. **Four pinned vectors SCID-V1…4 with full canonical byte streams and SHA-256 digests** are fixed in §15.2, independently computed and re-verified (digest recomputed from the published hex strings), including SCID-V1's gen7/gen8 same-identity / different-ContextFingerprint relation. |
| **SCN-R5-02** | The typed identity's assembly home (`WorldView.Application.Abstractions`) was asserted without ProjectReference evidence; the M1 Profile amendment remained a soft draft. | §15.4 records the verified dependency graph from the actual project files: `WorldStateRevision` lives in WorldView.Presentation; Presentation → Application ProjectReference exists; Application references only Domain — **no cycle, no reverse dependency**; r4's placement is legal without new projects or abstractions. **The M1 Profile §3.2 amendment is now registered as a WP-40-B1 hard precondition** (§12 item 1, §14.3), marked PROPOSED — NOT APPLIED: WP-40-B1 must not start until the M1 Profile carries the amendment and it has passed independent review. |

### 15.2 Historical SCID/1 vectors (SCID-V1…4)

> Historical r5 SCID/1 serialization fixtures only. These vectors are preserved byte-for-byte for regression; they are not active content-scene identities. Any Evaluated value in these vectors is test-only and does not authorize M1 to construct Evaluated from a Map Initial State revision.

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

### 15.5 r5 open items (historical status as of r5)

> The M1 Profile §3.2 amendment listed below as proposed was later integrated by PR #69; the r5 hard-precondition statement is superseded by r13 §14.3.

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

> Historical r8 proposal. Its MapInitialStateRevisionIdentity → WorldStateRevision.Evaluated construction/wrapping design is explicitly withdrawn by r13 §14.3 and must not be treated as current normative behavior.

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

### 18.5 r8 open items and sign-off (historical status as of r8)

At r8, the M1 Profile §3.2 amendment was still proposed and treated as a WP-40-B1 hard precondition; that item was closed by PR #69 and the r13 amendment. Cross-platform `Guid.ToByteArray()` stability remains an implementation test gate; result reuse across generations belongs to the first viewport-dependent package; per-item degradation policy awaits real content. The r8 Application plumbing boundary is superseded by r13's two source identities and Desktop-host orchestration. Current implementation gates are listed in r13 §12 and §14.4.

**r8 status: READY FOR INDEPENDENT REVIEW.** WP-40-B1 remains unapproved.


## 19. r9 — DESIGN-EXTENT dependency alignment

- Updated the companion dependency from DESIGN-EXTENT V0.1 r7 to r10, which now normatively closes N2/N3 and defines the V1 precision policy and Extent capability-coverage adoption gate.
- DESIGN-SCENE continues to consume Map Extent and the numeric model by reference; it does not duplicate or redefine `s`, `t`, `Q`, rounding, `p*`, Gate M, B3 or B4′.
- No SceneItem schema, source/provenance rule, SCID/SCN/ContextFingerprint byte stream, digest, vector, rendering behavior or lifecycle rule changed. All existing vectors remain byte-identical.
- Historical r9 status: the implementation dependency was recorded as Map Extent schema/operations and active read projection → Profile Adoption → WP-40-B1, with the M1 Profile §3.2 amendment still an additional hard precondition. PR #69 later integrated that amendment; r13 supersedes this historical precondition. This dependency-only revision did not authorize WP-40-B1.

## 20. r10 — dependency sequence and verification-state clarification

- Historical r10 status: the implementation dependency was explicit and sequential: Map Extent persistence/schema, Domain operations and active-state read projection → Profile Adoption → WP-40-B1. At r10 the M1 Profile §3.2 amendment remained a hard precondition; PR #69 later integrated it and r13 supersedes that historical gate.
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
| Polygon | (226, 232, 240, 255) | (100, 116, 139, 255) | 0.25 | 0 |

The tuples are literal channel values, not CSS colors or platform-native color objects.

### 21.3 Construction rules

1. Every Point item receives the Point row exactly: fill and stroke are present, width is 0.25 and marker radius is 1.0.
2. Every Line item receives the Line row exactly: no fill, stroke is present, width is 0.25 and marker radius is 0.
3. Every Polygon item receives the Polygon row exactly: fill and stroke are present, width is 0.25 and marker radius is 0.
4. These are the complete V1 content style defaults. A projection implementation may not substitute its own palette or use an unspecified platform default.
5. The values are supplied to the existing `SceneStyle` fields and all four fields continue to be encoded in the style block under §5.6. Consequently, the neutral baseline is fingerprint-deterministic.
6. `BlankBackgroundItem` remains governed by its existing background token and SCN-V2 fingerprint vector. This section does not assign it a `SceneStyle`.

### 21.4 Theme boundary

The neutral palette is the fallback style source for V1, not a Theme schema. A future accepted Theme contract may supply different per-kind SceneStyle values through the existing projection boundary. It must not alter SceneItem schema, SceneContentFingerprint encoding, bounds semantics or style-field meaning. If a Theme is absent, unavailable or invalid, the exact neutral values in §21.2 are used. Theme V0.3 remains unaccepted and does not override this baseline.

## 22. r13 — dual-source scene identity and NotEvaluated content admission (2026-12-02)

This revision integrates the proposal accepted by `DESIGN-SCENE-IDENTITY-AMENDMENT-PROPOSAL-INDEPENDENT-REVIEW-01.md` (technical review only; not a GitHub formal reviewer approval). The accepted proposal resolves WP-40-B1 P1-01/P1-02 and follow-up P1-03. The integrated r13 contract is now ready for a separate independent review; combined Extent/Scene/Ownership acceptance remains pending.

### 22.0 Normative change summary

- Withdraws the r8 MapInitialStateRevisionIdentity → WorldStateRevision.Evaluated proposal.
- Keeps current M1 WorldStateRevision.NotEvaluated.
- Adds Application-owned MapInitialStateContentIdentity and SpatialReferenceDefinitionIdentity.
- Makes SceneContentIdentity alone the content freshness key; ContextFingerprint remains the exact immutable request stamp.
- Preserves source-free SCID/1 blank-scene identity; adds SCID/2 for every content projection, including empty results.
- Adds direct Desktop-host refresh after source-changing Application commands and a final serialized stale-result check before publication.
- Preserves ContextFingerprint schema 1 and §5.6 SceneItem.ContentFingerprint encoding/vectors.
- No production code, tests, database/migrations, scripts or CI are changed by this design revision.

### 22.1 Pinned SCID/1 and SCID/2 vectors

#### 22.1.1 Base fixture

All vectors below use these values unless a row states otherwise:

| Field | Value |
|---|---|
| ProjectId | `20212223-2425-2627-2829-2a2b2c2d2e2f` |
| MapId | `00010203-0405-0607-0809-0a0b0c0d0e0f` |
| MapInitialStateRevisionId | `30313233-3435-3637-3839-3a3b3c3d3e3f` |
| BranchId | absent |
| RootHistoryId | `10111213-1415-1617-1819-1a1b1c1d1e1f` |
| HistoricalTime | Epoch: DayNumber 0, OffsetSeconds 0 |
| WorldStateRevision | NotEvaluated |
| Projection | NotConfigured |
| SpatialReferenceId | `test.spatial-reference/v2` |
| Spatial Reference DefinitionVersion | 2 |
| Spatial Reference DefinitionFingerprint bytes | `aabbccddeeff00112233445566778899aabbccddeeff00112233445566778899` |
| StyleToken / FontToken | `BuiltinNeutralStyle/v1` / `BuiltinFontBaseline/v1` |
| SceneAssemblerVersion | 2 |

All GUIDs and the SpatialReferenceId in this vector table are synthetic serializer-fixture inputs. The fingerprint is opaque, format-valid input for SCID/2 byte testing; it is not a claim that those bytes are the result of computing SpatialReferenceRules over the illustrative identifier. These vectors test only the Presentation canonical byte encoder. Their identity objects may be constructed through a test-only internal/friend-assembly fixture path; no public factory is permitted. Separate Application/Domain tests must prove that production identities can be minted only from actual source records validated by Domain rules. The field-isolation vectors deliberately bypass source-record validation and are never admissible production identities.

#### 22.1.2 Pinned streams

Each stream is hexadecimal bytes, wrapped only for display. Concatenate its lines before decoding.

**SCID1-BLANK-V1 — active M1 background-only blank-scene identity**

- Inputs: MapId `00010203-0405-0607-0809-0a0b0c0d0e0f`, BranchId absent, RootHistoryId `10111213-1415-1617-1819-1a1b1c1d1e1f`, HistoricalTime Epoch, WorldStateRevision NotEvaluated, Projection NotConfigured, the baseline StyleToken/FontToken, SceneAssemblerVersion 1.
- Length: 111 bytes
- SHA-256: `4e7c99ebd2dc17b8201a868ffbe0151c57dc8249fd486260a3dcdcb34350d8e0`

```text
5343494401000000030201000504070608090a0b0c0d0e0f00131211101514171618191a1b1c1d1e1f0000000000000000000000000101160000004275696c74696e4e65757472616c5374796c652f7631160000004275696c74696e466f6e74426173656c696e652f763101000000
```


**SCID2-V1 — base identity**

- Length: 208 bytes
- SHA-256: `59d47babe87b3cc91fe79dfb6f5a1da4347bef37a904318234010231d93d8580`

```text
5343494402000000232221202524272628292a2b2c2d2e2f030201000504070608090a0b0c0d0e0f3332313035343736
38393a3b3c3d3e3f00131211101514171618191a1b1c1d1e1f000000000000000000000000010119000000746573742e
7370617469616c2d7265666572656e63652f763202000000aabbccddeeff00112233445566778899aabbccddeeff0011
2233445566778899160000004275696c74696e4e65757472616c5374796c652f7631160000004275696c74696e466f6e
74426173656c696e652f763102000000
```

**SCID2-V2 — active Map Initial State revision changes**

- Variation: MapInitialStateRevisionId = `40414243-4445-4647-4849-4a4b4c4d4e4f`
- Length: 208 bytes
- SHA-256: `a0f782f486794758f0b8e46c96a68acac2f78dbfadff0e2758038f5813c435bb`

```text
5343494402000000232221202524272628292a2b2c2d2e2f030201000504070608090a0b0c0d0e0f4342414045444746
48494a4b4c4d4e4f00131211101514171618191a1b1c1d1e1f000000000000000000000000010119000000746573742e
7370617469616c2d7265666572656e63652f763202000000aabbccddeeff00112233445566778899aabbccddeeff0011
2233445566778899160000004275696c74696e4e65757472616c5374796c652f7631160000004275696c74696e466f6e
74426173656c696e652f763102000000
```

**SCID2-V3 — Spatial Reference DefinitionFingerprint changes**

- Variation: DefinitionFingerprint bytes = `bbccddeeff00112233445566778899aabbccddeeff00112233445566778899aa`
- Length: 208 bytes
- SHA-256: `ec8031b71c135c765344aa8745a941530196cf04d8aa48a33c56901d1c9ae73a`

```text
5343494402000000232221202524272628292a2b2c2d2e2f030201000504070608090a0b0c0d0e0f3332313035343736
38393a3b3c3d3e3f00131211101514171618191a1b1c1d1e1f000000000000000000000000010119000000746573742e
7370617469616c2d7265666572656e63652f763202000000bbccddeeff00112233445566778899aabbccddeeff001122
33445566778899aa160000004275696c74696e4e65757472616c5374796c652f7631160000004275696c74696e466f6e
74426173656c696e652f763102000000
```

**SCID2-V4 — Spatial Reference DefinitionVersion changes**

- Variation: DefinitionVersion = 3; the fingerprint remains the same synthetic serializer input to isolate the encoded version field (not a valid source-definition tuple)
- Length: 208 bytes
- SHA-256: `ce607544cf41050ca1ed971fa1ad8e2994406b5735936bb0284aa550dd858d86`

```text
5343494402000000232221202524272628292a2b2c2d2e2f030201000504070608090a0b0c0d0e0f3332313035343736
38393a3b3c3d3e3f00131211101514171618191a1b1c1d1e1f000000000000000000000000010119000000746573742e
7370617469616c2d7265666572656e63652f763203000000aabbccddeeff00112233445566778899aabbccddeeff0011
2233445566778899160000004275696c74696e4e65757472616c5374796c652f7631160000004275696c74696e466f6e
74426173656c696e652f763102000000
```

**SCID2-V5 — SpatialReferenceId changes**

- Variation: SpatialReferenceId = `test.spatial-reference/adopted`; the fingerprint remains the same synthetic serializer input to isolate the encoded identifier field (not a valid source-definition tuple)
- Length: 213 bytes
- SHA-256: `6d4184b085cc95fdb0a2dc499c31c101fd3329181e8db95dd7c189ef807bfd2c`

```text
5343494402000000232221202524272628292a2b2c2d2e2f030201000504070608090a0b0c0d0e0f3332313035343736
38393a3b3c3d3e3f00131211101514171618191a1b1c1d1e1f00000000000000000000000001011e000000746573742e
7370617469616c2d7265666572656e63652f61646f7074656402000000aabbccddeeff00112233445566778899aabbcc
ddeeff00112233445566778899160000004275696c74696e4e65757472616c5374796c652f7631160000004275696c74
696e466f6e74426173656c696e652f763102000000
```


**SCID2-V6 — ProjectId changes**

- Variation: ProjectId = `50515253-5455-5657-5859-5a5b5c5d5e5f` in both typed source identities; the fingerprint remains the same synthetic serializer input to isolate the encoded ProjectId field (not a valid source-definition tuple).
- Length: 208 bytes
- SHA-256: `8b6163b41e421a5082f2e043f97a096fd36fea89b858d947a730d6a07f9ad787`

```text
5343494402000000535251505554575658595a5b5c5d5e5f030201000504070608090a0b0c0d0e0f3332313035343736
38393a3b3c3d3e3f00131211101514171618191a1b1c1d1e1f000000000000000000000000010119000000746573742e
7370617469616c2d7265666572656e63652f763202000000aabbccddeeff00112233445566778899aabbccddeeff0011
2233445566778899160000004275696c74696e4e65757472616c5374796c652f7631160000004275696c74696e466f6e
74426173656c696e652f763102000000
```

**SCID2-V7 — MapId changes**

- Variation: MapId = `60616263-6465-6667-6869-6a6b6c6d6e6f`; the same value is supplied by PresentationContext and MapInitialStateContentIdentity.
- Length: 208 bytes
- SHA-256: `5b0f452bb824859ecb9cfe3799ea54854da01ccaa729ab3c497f2e65ff8b8ffd`

```text
5343494402000000232221202524272628292a2b2c2d2e2f636261606564676668696a6b6c6d6e6f3332313035343736
38393a3b3c3d3e3f00131211101514171618191a1b1c1d1e1f000000000000000000000000010119000000746573742e
7370617469616c2d7265666572656e63652f763202000000aabbccddeeff00112233445566778899aabbccddeeff0011
2233445566778899160000004275696c74696e4e65757472616c5374796c652f7631160000004275696c74696e466f6e
74426173656c696e652f763102000000
```


**SCID2-V8 — BranchId presence and value**

- Variation: BranchId = `70717273-7475-7677-7879-7a7b7c7d7e7f`.
- Length: 224 bytes
- SHA-256: `df1419b99ed708ea3d335206738461502f7354247079ceff707f6e966371414f`

```text
5343494402000000232221202524272628292a2b2c2d2e2f030201000504070608090a0b0c0d0e0f3332313035343736
38393a3b3c3d3e3f01737271707574777678797a7b7c7d7e7f131211101514171618191a1b1c1d1e1f00000000000000
0000000000010119000000746573742e7370617469616c2d7265666572656e63652f763202000000aabbccddeeff0011
2233445566778899aabbccddeeff00112233445566778899160000004275696c74696e4e65757472616c5374796c652f
7631160000004275696c74696e466f6e74426173656c696e652f763102000000
```

#### 22.1.3 Required invariance relations

For the SCID2-V1 fixture:

- ViewportGeneration 7 and 8 produce the same SCID/2 byte stream and digest:
  `59d47babe87b3cc91fe79dfb6f5a1da4347bef37a904318234010231d93d8580`.
- ContextFingerprint schema 1 remains different because it includes ViewportGeneration:
  - generation 7: 115-byte context stream; SHA-256 `16de2ece76477c6bfa3b9e7f158c4a7977ab5537ed2403c48310cbe4b15c4720`;
  - generation 8: 115-byte context stream; SHA-256 `851b42584b399321207040c9ec17b05cdcabbc71035a1b8b715ac9bc465d867a`.
- CursorVersion 1 and 2 produce the same SCID/2 bytes and digest when active revision and active Spatial Reference identity are unchanged; cursor version is not a field.
- Changing Map Initial State RevisionId changes the digest (SCID2-V2).
- Changing SpatialReferenceId, DefinitionVersion or DefinitionFingerprint changes the digest (SCID2-V3/V4/V5). Changing ProjectId and MapId changes the digest (SCID2-V6/V7). V3–V6 are raw serializer-field isolation fixtures; they are deliberately not admissible source-definition tuples. Production identity minting still requires a fingerprint validated against the complete immutable Domain definition.

#### 22.1.4 Invalid identity vectors

The following are typed rejection tests; no byte stream or digest may be returned:

- MapInitialStateContentIdentity.MapId differs from PresentationContext.MapId.
- The Map Initial State revision ProjectId differs from the active Spatial Reference identity ProjectId.
- The Spatial Reference identity's ProjectId or SpatialReferenceId differs from the authoritative Map binding.
- DefinitionVersion is less than 1.
- DefinitionFingerprint is not exactly 64 lowercase hexadecimal characters.
- Domain SpatialReferenceRules rejects the source definition or its fingerprint.
- The Map Initial State snapshot's revision ID differs from Cursor.ActiveRevisionId.
- Any identity GUID is Guid.Empty or any required string is blank/invalid.
