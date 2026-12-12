# PRA-03 G3 Narrow-Phase Hit-Testing Design Contract V0.1

- Date: 2026-12-12
- Status: **READY FOR DESIGN REVIEW** — design authoring only; **G3 implementation is NOT authorized** by this document
- Task: `WP-PRA03-G3-DESIGN` (route item 2 of `docs/map-engine/PRA-03-G3-G5-ROUTE-REVIEW-v0.1.md` §3)
- Repository baseline: `master` @ `fdb4d6bc12141d3ac15066f2e250c644952748aa` (PR #124 merge commit, 2026-12-09)
- Design branch: `design/pra-03-g3-hit-testing-contract` (created from the baseline above)
- Authority: `plan.md` (§§10.76–10.77); PRA-03 Taskbook V0.6; G3–G5 Route Review V0.1; Post-G2 Baseline Audit V0.1; interaction-contract baseline `docs/map-engine/world-view-spatial-presentation-and-editing-interaction-contract-v0.1.md` §7
- Scope discipline: this task changes design documents only. No production code, no test code, no dependencies, no Renderer/Binding/Coordinator changes.

---

## 1. Purpose, Goals and Non-Goals

### 1.1 Purpose

Turn the accepted G2 broad-phase result and the renderer's verified draw semantics into a complete, implementable, independently testable narrow-phase hit-testing contract. G2 answers "which items could the pointer be near"; G3 answers "which item is the pointer actually on, how confidently, and in what deterministic order". This document is the normative input for the separately authorized G3 implementation task.

### 1.2 Goals

1. A typed public result model distinguishing `ExactHit` / `NearHit` / `NoHit` / `Indeterminate`, carrying full source identity and never detaching from its snapshot.
2. Narrow-phase footprints that mirror the actual renderer semantics (EvenOdd polygon fill, centered boundary stroke, round cap/join line strokes, stroke-extended point markers), verified against `MapSceneRenderer` source at the baseline.
3. Logical-pixel user tolerance converted through the captured frame transform; DPI applied only at the device boundary.
4. A fully deterministic ranking and tie-break policy across families, layers and equal-distance candidates.
5. A frame-acquisition and staleness contract resolving audit finding D-F-6, with explicit rejection semantics.
6. An explicit numerical-stability policy: what is safely decidable, what is `Indeterminate`, and a prohibition on masking numeric problems by widening tolerance.
7. Independent mathematical oracles, a complete fixture matrix, renderer pixel cross-checks and deterministic randomized tests, specified to be directly executable by the G3 implementation task.

### 1.3 Non-Goals

- No editing commands, geometry mutation, topology construction, persistence or Domain/Application changes.
- No snapping or snap proposals (G4). No renderer culling or production renderer integration (G5).
- No curve families beyond Point/Line/Polygon (PRA-03 V1 exclusion; the projector fails closed on unsupported families, `MapSceneContentProjector.cs` request validation).
- No new UI workflow: G3 delivers a query contract; how the UI consumes ranked candidates (cycling/chooser) is a later interaction-design concern.
- No new NuGet/GIS dependency; no new project; no generalized concurrency infrastructure.
- No changes to `SnapshotSpatialIndex`, `ViewportQueryRegion`, `MapSceneRenderer`, `MapViewportBinding` or `MapViewportControl` as part of G3 design; §11 identifies the only integration seam a future implementation may use.

---

## 2. Architecture Boundary

### 2.1 What G3 consumes (exists, reviewed, integrated — do not duplicate)

| Capability | Source | Contract |
|---|---|---|
| Broad-phase candidates, stable ItemId-ordinal order, exact snapshot binding | `SnapshotSpatialIndex` (`SnapshotSpatialIndex.cs:55–163`); fail-open fallback `GetEligibleEntries` (`:82–86`) | G2 accepted; candidates only from here |
| Camera math, binary64, pan + uniform zoom, no rotation input | `ViewportTransform` (`ViewportTransform.cs:27–133`) | Built from the captured frame exactly as the renderer does (`MapSceneRenderer.cs:55–58`) |
| Immutable single-point frame capture (ADR-11) | `MapViewportBinding.CaptureFrame` (`MapViewportBinding.cs:811–827`); `ViewportFrameInput` (`ViewportFrameInput.cs:22–31`) | The only permitted frame source for a G3 query |
| Footprint length conversion with checked float narrowing | `DevicePixel.TryFromMapLength` (`DevicePixel.cs:53–75`) | Renderer-mirroring skip semantics (§5.5) |
| Scene geometry + identity + style on one immutable object | `SceneContentItem` subtypes (`SceneItems.cs:35–197`); `SceneItemSource` (`SceneContentModel.cs:232–252`) | No new identity plumbing |
| Deterministic projection order | KindOrder(polygon 0 / line 1 / point 2) → ObjectId ordinal → ComponentId ordinal (`MapSceneContentProjector.cs:167–188`) | Input to the ranking draw-order key (§8) |
| Viewport generation lifecycle | `ViewportGenerationTracker` (`ViewportGenerationTracker.cs:11–20`); advanced by `OnViewportChanged`/`SetCamera`/`SetDemoScene`/`ClearDemoScene` (`MapViewportBinding.cs:648, 671, 691, 703`) | Staleness validation input (§9) |
| Pixel-test infrastructure | `MapSceneRendererPixelTests` (8 tests, `MapSceneRendererPixelTests.cs`) | Base for §12.6 cross-checks |

### 2.2 What G3 adds (design here; implementation only after separate authorization)

1. Map-space narrow-phase evaluators (Point circle footprint, Line capsule footprint, Polygon EvenOdd parity + boundary stroke distance) as pure geometry over `SceneContentItem` + `ScenePoint` + binary64 tolerance — **Presentation**, camera-free.
2. A typed result model (`SceneHitTestResult` / `SceneHitCandidate` / enums) — **Presentation**, public.
3. A frame-bound query orchestrator (frame validation, pointer→world conversion, tolerance conversion, broad-phase acquisition, candidate assembly, ranking) — **Desktop internal**, mirroring the `ViewportQueryRegion` placement precedent.
4. Test-side independent oracles — **test assemblies only**, never referenced by production code.

### 2.3 Dependency evidence (project-reference graph, unchanged by G3)

`WorldView.Desktop` → `WorldView.Presentation` (existing). The split in §2.2 keeps `ViewportTransform`/`ViewportFrameInput` (Desktop-internal types) out of Presentation; Presentation evaluators see only map-space values. No new project, no new package, no assembly boundary change.

---

## 3. Source Evidence (freshly verified at `fdb4d6bc`)

Every statement below was re-verified against the current checkout on the design branch. Line numbers are from this baseline. Where the Post-G2 audit (V0.1) cites the same facts, this table confirms it; no drift was found.

### 3.1 Renderer draw semantics — `WorldView/src/WorldView.Desktop/Rendering/MapSceneRenderer.cs`

| Fact | Lines | G3 consequence |
|---|---|---|
| `Draw` boundary: only `ArgumentOutOfRangeException` is caught; frame data errors clear the background (`:32–37`) | 16–38 | Transform AOORE inside a hit query is an error path, not a NoHit (§10) |
| Frame guards: Width/Height finite > 0, Zoom finite > 0; otherwise nothing is drawn (`:47–50`) | 45–73 | Same-guard failure at query time ⇒ `Indeterminate` (cannot establish what the user sees) |
| `RenderScaling` fallback 1.0 when non-finite/≤0 (`:52–54`) | 45–73 | Query must apply the identical fallback or reject; §9.4 |
| Transform built from frame camera + size (`:55–58`) | 45–73 | Normative construction for the query transform |
| Layer order: `MapGeometry` layers, `OrderBy(Order)`, `SelectMany(Items)` (`:60–63`) | 60–72 | Draw-order key input (§8.3) |
| **Type-major passes: all Polygons → all Lines → all Points, across all layers** (`:65–72`) | 65–72 | Visual stacking is family-major *across* layers: a polygon in layer Order=10 draws before a line in layer Order=1 (§8.3) |
| Polygon: **one `SKPath` per polygon element**, `FillType = EvenOdd` (`:83–85`); ALL rings of that element go into that one path (`:86–95`); ring <3 vertices skipped — defensive, unreachable via public construction (`:88–89`) | 75–115 | EvenOdd parity is **per polygon element**, never across elements of one item (§5.4) |
| Polygon fill drawn only when `FillColor` set (`:97–106`); boundary stroke drawn as a separate `DrawPath` on the same path only when `StrokeColor` set and width converts (`:108–113`) | 75–115 | Fill containment and boundary stroke are independent footprint facts (§5.4.3) |
| Line: stroke-only; early return without `StrokeColor` (`:125–129`); per-part polyline (`:132–141`); part <2 vertices skipped — defensive (`:134–135`); path not closed | 117–142 | Line footprint = open polyline capsule (§5.3) |
| Point: marker radius converted, item skipped on conversion failure (`:151–152`); center transformed (`:154`); fill circle (`:155–164`); **stroke circle at the same radius** (`:166–171`) | 144–172 | Total point footprint radius = r + strokeWidth/2 (§5.2) |
| Stroke paint: `StrokeCap.Round`, `StrokeJoin.Round`, `IsAntialias` (`:187–195`) | 174–197 | Capsule/join footprint model is exact for Round ends (§5.3) |
| `TransformToDevice` / `TryToDeviceLength`: DPI applied only here (`:199–206`) | 199–206 | Query distances stay in map space; device only at cross-check boundaries (§5.1) |

### 3.2 Scene geometry — `WorldView/src/WorldView.Presentation/Scene/`

- `ScenePoint` binary64, finiteness enforced by owning containers (`SceneContentModel.cs:9`).
- `SceneBounds.Overlaps`: inclusive closed interval, Empty never overlaps (`SceneContentModel.cs:91–99`) — the G2 closed-comparison precedent G3 reuses for threshold semantics (§10.4).
- `SceneBounds.Expand`: 1-ULP outward via `BitDecrement`/`BitIncrement` (`SceneContentModel.cs:71–83`) — part of the candidate-completeness argument (§7.2).
- `ScenePolyline`: ≥2 vertices, all finite; **no distinctness requirement** — consecutive duplicate vertices (zero-length segments) are constructible (`SceneContentModel.cs:126–135`).
- `SceneRing`: ≥3 vertices, ≥3 distinct, closure implicit, first vertex not repeated (`SceneContentModel.cs:153–168`).
- `ScenePolygonRings`: ≥1 non-null ring; **no nesting/containment/order semantics** (`SceneContentModel.cs:187–194`; corrected summary comment `:174–180`).
- `SceneStyle`: finite ≥0 stroke width and marker radius; stroke present ⇔ width positive (`SceneContentModel.cs:216–223`).
- `SceneContentItem`: `ItemId = "scene.item.{kind}.v1/{MapId:D}/{ObjectIdentityId:D}/{GeometryComponentId:D}"` (`SceneItems.cs:81–82`); `RenderBounds = GeometryBounds.Expand(renderMargin)` computed once (`:69`); kind↔ObjectTypeKey binding (`:58–66`).
- Margins: point `MarkerRadius + strokeWidth/2 if stroked` (`SceneItems.cs:102–108`; marker radius must be positive for points `:105–106`); line `strokeWidth/2` (`:150`, fill/marker rejected `:148–149`); polygon `strokeWidth/2` (`:195`, fill-or-stroke required `:168–169`).
- Consequence: **the true rendered footprint of every item is contained in its `RenderBounds`** (within 1 ULP outward) — the broad-phase completeness argument of §7.2.

### 3.3 Camera / frame capture — Desktop

- `ViewportTransform.WorldToScreen` (`ViewportTransform.cs:49–57`) and `ScreenToWorld` (`:59–67`) are binary64, pan + uniform zoom, and throw `ArgumentOutOfRangeException` on non-finite input or output. DPI is deliberately excluded (`:22–26`).
- `ViewportFrameInput` is an immutable `readonly record struct` carrying Snapshot reference, Width/Height/RenderScaling/CameraX/CameraY/Zoom value copies, `ViewportGeneration` (`ViewportFrameInput.cs:22–31`).
- `MapViewportBinding.CaptureFrame` (`MapViewportBinding.cs:811–827`) is the single capture point (ADR-11): one atomic `Publisher.Current` read (`:815`), default-camera resolution (`:816`), then one immutable frame value (`:817–826`). It **does not retain any "current frame" state** — its contract comment states this explicitly (`:806–810`).
- Generation advances on `OnViewportChanged` (`:648`), `SetCamera` (`:671`), `SetDemoScene` (`:691`), `ClearDemoScene` (`:703`); tracker starts at 1 (`ViewportGenerationTracker.cs:13`).
- `ViewportQueryRegion.TryComputeVisibleMapBounds` already builds the transform from the captured frame and defines the AA guard ε = 1/(Zoom × RenderScaling) (`ViewportQueryRegion.cs:50–62`) — the pattern G3's tolerance conversion reuses.
- `MapDrawOperation` holds only the frame + stateless renderer; `HitTest(Point)` returns false (`MapDrawOperation.cs:34`); equality = frame value equality (`:61–62`).

### 3.4 Pointer path (D-F-6 verified) — `WorldView/src/WorldView.Desktop/Rendering/MapViewportControl.cs`

- Pointer→world status readout builds a transform from **live** camera state and current `Bounds`, not from any captured frame (`:236–242`).
- Wheel zoom and pan use live camera state (`:288–289`, `:345–346`).
- `Render` calls `CaptureFrame` on every render pass (`:196`) and hands it to a new `MapDrawOperation` (`:197–200`); the control keeps **no reference** to the frame afterwards.
- There is **no** frame history, no "last presented frame" retrieval, and no present-completion callback anywhere in the control, binding, draw operation or renderer. Pointer position is not part of `ViewportFrameInput`.
- Existing DIP-space interaction constant for comparison: right-button pan activation threshold = 5 DIP (`:30`).

### 3.5 Absence verification

Repository-wide search at the baseline confirms: no hit-testing, narrow-phase, point-in-polygon, distance-to-segment or ranking code exists anywhere in `src/` or `tests/` (the only `HitTest` occurrence is the Avalonia `MapDrawOperation.HitTest` returning false). G3 has a green field.

---

## 4. Unified Hit-Test Result Model

### 4.1 Outcome statuses (query level)

| Status | Meaning | Candidates list |
|---|---|---|
| `Candidates` | At least one candidate classified; ranking defined | Ranked, non-empty |
| `NoHit` | Every evaluated item produced no candidate; evaluation completed | Empty |
| `Indeterminate` | The query could not be reliably evaluated (frame invalid, see §10); **must never be collapsed into `NoHit`** | Empty; `IndeterminateReason` set |

`NoHit` is a *positive* result: the query ran to completion against a valid frame and nothing matched. `Indeterminate` means the query result cannot be trusted at all — a caller must treat it as "unknown", not "empty".

### 4.2 Candidate classification (candidate level)

| Class | Meaning |
|---|---|
| `Exact` | The query point lies on the true rendered footprint of the item (fill, stroke band, capsule or stroke-extended marker). |
| `Near` | The query point is outside the true footprint but within the interaction tolerance of it. |
| (`NoHit` / `Indeterminate` are query-level statuses; a non-candidate item contributes no entry.) |

### 4.3 Public types (Presentation; names follow the `Scene*` convention)

```csharp
namespace WorldView.Presentation.Scene.HitTesting;

/// <summary>Query-level outcome.</summary>
public enum SceneHitTestStatus { Candidates, NoHit, Indeterminate }

/// <summary>Why a query could not be reliably evaluated (§10).</summary>
public enum SceneHitIndeterminateReason
{
    InvalidFrameFields,        // renderer frame guards would fail (§9.4)
    InvalidQueryPoint,         // non-finite pointer/world coordinate (API contract violation path)
    FrameTransformFailure,     // ScreenToWorld / WorldToScreen raised ArgumentOutOfRangeException
    FootprintNotRepresentable  // item footprint conversion failed in a way the renderer
                               // does NOT mirror-skip (reserved; unreachable for V1 families, §10.5)
}

/// <summary>Which part of the true rendered footprint matched.</summary>
public enum SceneHitRegion
{
    MarkerFill,          // Point: inside fill radius r
    MarkerStrokeBand,    // Point: r < d <= r + strokeWidth/2
    PolygonFill,         // Polygon: EvenOdd interior of one polygon element
    PolygonBoundaryStrokeBand, // Polygon: d(ring boundary) <= strokeWidth/2
    LineStrokeBand       // Line: capsule distance <= strokeWidth/2 (body, caps, joins)
}

/// <summary>Exact-vs-near classification.</summary>
public enum SceneHitClass { Exact, Near }

/// <summary>One ranked candidate. Identity lives on Item; indexes locate the geometry within the item.</summary>
public sealed record SceneHitCandidate(
    SceneContentItem Item,               // never null; reference into the frame's snapshot
    SceneHitRegion Region,
    SceneHitClass Class,
    double FootprintDistanceMapUnits,    // 0 for Exact; map distance from query point to the
                                         // true footprint edge for Near (> 0, <= tolerance)
    double BoundaryDistanceMapUnits,     // informative: distance to stroke centerline / fill
                                         // boundary / marker centerline (exact-footprint boundary)
    int GeometryElementIndex,            // polygon element index into Item.Polygons (>= 0),
                                         // polyline part index into Item.Parts (>= 0), -1 for points
    int Rank)                            // 1-based deterministic rank in this result
{
    // Convenience identity accessors (query-level candidates always derive these from Item.Source):
    // ItemId, ContentFingerprint, ObjectIdentityId, GeometryComponentId, RevisionId, ObjectTypeKey.
}
```

```csharp
/// <summary>Query-level result envelope. Carries the full frame identity it was computed from.</summary>
public sealed record SceneHitTestResult(
    SceneHitTestStatus Status,
    SceneHitIndeterminateReason? IndeterminateReason, // null unless Indeterminate
    SceneSnapshot? Snapshot,                // exact reference the query was evaluated against
    SceneContentIdentity ContentIdentity,   // snapshot content identity (valid when Snapshot != null)
    long ViewportGeneration,                // frame generation echo
    ViewportLogicalPixel QueryScreenPosition,    // Desktop boundary value, echoed for diagnostics
    ScenePoint QueryWorldPosition,               // resolved through the captured frame transform
    double ToleranceLogicalPixels,               // query parameter echo (value pending §6 product decision)
    double ToleranceMapUnits,                    // resolved through the captured frame Zoom
    double Zoom,                                 // frame zoom echo (screen-distance derivation)
    IReadOnlyList<SceneHitCandidate> Candidates) // ranked ascending by Rank; empty unless Candidates
```

> `ViewportLogicalPixel` is a Desktop-internal type today. The G3 implementation must either move the result envelope to Desktop, or (recommended) introduce a Presentation-side `SceneHitScreenPosition(double X, double Y)` value so the public result model stays Presentation-owned without widening `ViewportLogicalPixel`. This is a mechanical naming decision for implementation; §11 fixes the ownership boundary.

### 4.4 Query-level vs candidate-level fields

| Level | Fields |
|---|---|
| Query | Status, IndeterminateReason, Snapshot reference, ContentIdentity, ViewportGeneration, query screen/world position, tolerance (logical + map), Zoom echo |
| Candidate | Item reference (⇒ ItemId, ContentFingerprint, Source ⇒ MapId/ObjectIdentityId/GeometryComponentId/RevisionId/ObjectTypeKey), Region, Class, FootprintDistance, BoundaryDistance, GeometryElementIndex, Rank |

Rules:

1. A result must never be consumed without validating its frame identity against the consumer's current state (§9.5); the identity triple (Snapshot reference, ContentIdentity, ViewportGeneration) is therefore mandatory on the result, not optional diagnostics.
2. Candidates hold the item **reference from the evaluated snapshot**, never a copy, so `ReferenceEquals` against the current snapshot's items stays meaningful.
3. Ranking is materialized into `Rank` so the deterministic order survives any later re-sorting by a consumer.

---

## 5. Narrow-Phase Footprint Semantics

### 5.1 Coordinate spaces and the distance-space decision

**Decision: all footprint distances are computed in map space, binary64.** Screen/logical-pixel distances are *derived* (`mapDistance × Zoom`) and reported, never used as the comparison basis.

Rationale:

1. The renderer's geometry is defined analytically in map space; float narrowing happens only at the Skia boundary (`MapSceneRenderer.cs:199–206`). Evaluating in map space avoids a second rounding step through screen space.
2. The camera is pan + uniform zoom with no rotation (`ViewportTransform.cs:22–26`), so map distance and screen distance are related by the single isotropic factor `Zoom`. Ordering by map distance ≡ ordering by screen distance.
3. Tolerance converts once per query: `toleranceMapUnits = toleranceLogicalPixels / Zoom` (§6). `d_map ≤ toleranceMapUnits ⇔ d_map × Zoom ≤ toleranceLogicalPixels` exactly, so no classification set is distorted by the choice of space.
4. Presentation evaluators stay camera-free (§2.3 dependency evidence).

The uniform-zoom assumption is load-bearing. If rotation or non-uniform scale is ever introduced (currently impossible — no input exists), the tolerance conversion and screen-distance derivation must be re-derived through the inverse transform (interaction contract §7.2 already notes this); G3 V1 documents the dependency and does not pre-build it.

### 5.2 Point hit (mirror of `DrawPointItem`, `MapSceneRenderer.cs:144–172`)

Given point item with `Position` C, `MarkerRadius` r > 0 (constructor-enforced, `SceneItems.cs:105–106`), optional stroke (width w > 0 ⇔ StrokeColor present):

- Let `d = ‖P − C‖₂` (map space, binary64; `Math.Hypot`).
- The renderer draws the fill circle of radius r and the **stroke circle at the same radius**; a centered stroke extends the painted footprint to radius `r + w/2`.
- Classification:
  - `d ≤ r` → `Exact`, region `MarkerFill`, `FootprintDistance = 0`, `BoundaryDistance = d` (distance to the marker centerline circle... precisely: to the fill boundary).
  - `r < d ≤ r + w/2` → `Exact`, region `MarkerStrokeBand`, `FootprintDistance = 0`, `BoundaryDistance = d` (informative).
  - `r + w/2 < d ≤ r + w/2 + toleranceMapUnits` → `Near` (region by the side that bounds d: `MarkerFill` if `d ≤ r + toleranceMapUnits` else `MarkerStrokeBand`; when unstroked, region is always `MarkerFill` and the footprint radius is r).
  - `d > r + w/2 + toleranceMapUnits` → no candidate.
- All comparisons are inclusive (closed intervals), mirroring the G2 `SceneBounds.Overlaps` closed-interval precedent (§10.4).
- Renderer-mirroring skip: if `TryFromMapLength(r, zoom, scaling)` fails, the renderer skips the item entirely (`:151–152`) — the item paints nothing, so the query must produce **no candidate** for it (faithful to the screen; not `Indeterminate`, §10.5).

`RenderBounds` must not be used as the hit boundary (taskbook requirement): it is a broad-phase prefilter only; classification always evaluates the analytic circle.

### 5.3 Line hit (mirror of `DrawLineItem` + `TryCreateStrokePaint`, `MapSceneRenderer.cs:117–142, 174–197`)

Given line item with parts `Parts[i]` (each ≥2 vertices, duplicates allowed), stroke width w > 0 (stroke-only family; without `StrokeColor` the item paints nothing and yields no candidates):

For each part, for each consecutive vertex pair (A, B) — including degenerate pairs A == B, which are constructible (§3.2):

- **Capped point-to-segment distance**: let t = clamp(((P−A)·(B−A)) / ((B−A)·(B−A)), 0, 1); `d_seg = ‖P − (A + t(B−A))‖₂`. For A == B the dot product is 0, t = 0, and `d_seg = ‖P − A‖` — the formula handles the zero-length case without a special branch; it must still be pinned by fixtures (§12.3).
- Round caps: `d_seg ≤ w/2` for the *end segments* is exactly the round-cap footprint (a disc of radius w/2 at the endpoint) — the clamp term realizes the cap analytically.
- Round joins: every interior vertex is the endpoint of two segments; `min over segments` therefore realizes each round join as the disc of radius w/2 at the vertex.
- Part distance: `d_part = min over its segments`; item distance: `d_item = min over parts`.
- Classification (stroke width w): `d_item ≤ w/2` → `Exact`, region `LineStrokeBand`, `FootprintDistance = 0`, `GeometryElementIndex` = index of the **nearest part** (ties → lowest part index, §8.5); `w/2 < d_item ≤ w/2 + toleranceMapUnits` → `Near` (same index rule); else no candidate.
- `BoundaryDistance = d_item` (distance to the centerline polyline — the exact footprint boundary of the stroke).
- Zero-length and collinear overlapping segments inside one part need no special handling beyond the formula: the minimum over segments is well-defined; fixtures pin both (§12.3).
- Renderer-mirroring skip: if `TryCreateStrokePaint` fails (width conversion), the renderer early-returns (`:125–129`) — no candidates from that item.

### 5.4 Polygon hit (mirror of `DrawPolygonItem`, `MapSceneRenderer.cs:75–115`)

**This is the core of G3.** All rules below are per `ScenePolygonRings` element (`item.Polygons[k]`); a polygon item may contain several elements, and the renderer builds **one EvenOdd path per element** (`:83–85`) — rings of different elements must never be mixed into one parity computation.

#### 5.4.1 Fill containment (EvenOdd parity)

1. **Candidate rays**: cast one ray from the query point in the +X direction. The production evaluator uses the classic half-open crossing rule: an edge (V[i] → V[i+1]) crosses the ray iff `(V[i].Y > P.Y) != (V[i+1].Y > P.Y)`; when it crosses, compare the x-intersection `x = V[i].X + (P.Y − V[i].Y) · (V[i+1].X − V[i].X) / (V[i+1].Y − V[i].Y)` with `P.X` (`P.X < x` counts). Horizontal edges never cross. The vertex-on-ray case is resolved deterministically by the half-open (`>`) comparison.
2. **Parity scope**: the crossing count runs over **all rings of the one polygon element** (a ring's closing segment — last vertex → first vertex — is included, because the renderer closes the path, `:94`). Interior = odd crossing count.
3. **No ring-role assumptions**: ring order carries no exterior/hole meaning (constructor enforces nothing, `SceneContentModel.cs:187–194`; corrected comment `:174–180`). A 3-level nest (outer → middle → inner) must evaluate fill → hole → fill by parity. Winding direction is irrelevant (EvenOdd ignores orientation); fixtures must prove CW and CCW variants classify identically.
4. **Per-element independence**: each element produces at most one fill fact. Two overlapping elements of the same item do not merge parity; two elements covering the query point yield **two independent fill candidates** (both exact), ranked by §8.
5. **Self-intersecting rings** (constructible — no simplicity requirement) are handled by parity naturally; a bowtie fixture is mandatory (§12.2).

#### 5.4.2 Boundary stroke distance

Independently of fill parity, for every ring of the element (including the implicit closing segment):

- `d_ring = min over ring segments of cappedPointToSegmentDistance(P, segment)` (same formula as §5.3; a ring is a closed polyline — the closing segment is mandatory here, unlike Line parts).
- Stroke band: `d_ring ≤ w/2` (only when the item's `StrokeColor` is present; renderer `:108–113`) → `Exact`, region `PolygonBoundaryStrokeBand` — **even when the point is outside the fill** (the outer half of the centered stroke is real painted area) and **even when the point is inside a hole** (the inner half paints inside holes too — a hole crossing stroke band is painted stroke, not background).
- `BoundaryDistance = d_ring` for stroke candidates.

The boundary stroke must never be inferred from fill containment ("inside ⇒ must have hit the boundary") nor reduced to it; they are separate facts combined per §5.4.3.

#### 5.4.3 Combined per-element outcome

For one polygon element, evaluate fill and stroke independently and combine:

| Fill interior (parity) | Stroke band | Result |
|---|---|---|
| yes | yes | `Exact`, `PolygonFill` (fill reported; boundary fact recorded in `BoundaryDistance`) |
| yes | no | `Exact`, `PolygonFill` |
| no | yes | `Exact`, `PolygonBoundaryStrokeBand` |
| no | no | candidate only if within tolerance of the footprint: `Near`, region by the nearer of fill boundary / stroke band (see below) |

Near-hit rule for polygons: let `d_fillEdge = d_ring` (distance to the element's boundary set, since the fill's footprint edge *is* the ring boundary); the element's footprint distance is `d_fillEdge` when outside. `d_fillEdge ≤ toleranceMapUnits` → `Near` with region `PolygonFill` if `FillColor` present (the near surface is the fill) else `PolygonBoundaryStrokeBand` if only stroked. Note: with a centered stroke present, points within `w/2` are already Exact via §5.4.2, so polygon Near hits only arise for `d > w/2` when stroked, or for unstroked fills (fill-only style is legal, `SceneItems.cs:168–169`).

Hole semantics (parity consequences, all fixture-mandated, §12.2): a point in a hole of element E is **not** an E fill candidate; if another element (or another item's polygon) covers that hole, its own parity decides independently — this is how island / lake / land cases work with no special-casing beyond per-element parity.

#### 5.4.4 Boundary, vertex and tolerance-edge classification

- A query point exactly on a ring boundary (binary64 equality, `d_ring == 0` exactly achievable when P equals a segment point — subtraction of nearby values is exact, §10.3):
  - With stroke: `d_ring = 0 ≤ w/2` → `Exact` via `PolygonBoundaryStrokeBand`.
  - Fill-only: parity at an exactly-on-edge point is a measure-zero ambiguity of the ray rule; the contract resolves it **as `Exact` fill** (region `PolygonFill`, `BoundaryDistance = 0`) — boundary points belong to the closed region, consistent with the closed-interval family precedent. The parity result itself is not relied upon in this case: when `d_ring == 0`, the boundary rule decides.
  - Near-zero numerical uncertainty around "exactly on the edge" is handled by §10.4's closed-comparison policy, not by an epsilon.
- Vertices: covered by the segment endpoints of the closing-inclusive ring segment list; no special vertex rule for hit-testing (vertices become *snap* concerns in G4).
- Tolerance edge: `d ≤ footprint + tolerance` is inclusive on both sides (§10.4).

### 5.5 Renderer-mirroring rules (normative summary)

| Renderer fact | Hit-test obligation |
|---|---|
| `TryToDeviceLength` failure skips the point item (`:151–152`) | Point item with unconvertible radius ⇒ no candidate (not Indeterminate) |
| `TryCreateStrokePaint` failure skips polygon stroke (`:108–113`) / early-returns line item (`:125–129`) | Stroke band absent; fill-only polygon keeps fill candidates; unstroked line yields nothing |
| `TryFromMapLength` may legitimately narrow to **0.0** (sub-underflow; `DevicePixel.cs:69–74` accepts 0) → `SKPaint.StrokeWidth = 0` → Skia renders a 1-device-pixel hairline | The analytic model treats a zero device stroke as a **hairline** whose map-space half-width is `0.5 / (Zoom × RenderScaling)`; a mandatory pixel fixture pins Skia's actual hairline geometry (§12.6). This is the one place the analytic footprint intentionally models Skia paint behavior rather than pure style math. |
| `ArgumentOutOfRangeException` inside `Draw` clears the background (`:32–37`) | The equivalent condition at query time is `Indeterminate` (§10) — the renderer's "paint nothing" is safe for pixels but is not a trustworthy answer for interactions |
| EvenOdd path fill (`:85`), centered boundary stroke (`:108–113`), round caps/joins (`:192–193`), stroke-extended point (`:166–171`) | The four analytic footprint models of §§5.2–5.4 |

---

## 6. Logical-Pixel Tolerance

### 6.1 Definitions

- **User tolerance** `T_px` is expressed in Avalonia logical pixels (DIP) — the same space as pointer positions and the existing `PanActivationThresholdDips = 5` constant (`MapViewportControl.cs:30`). Users perceive selection difficulty in pixels, not map units (interaction contract §7.2).
- **Conversion** through the *captured frame*: `T_map = T_px / Zoom` where `Zoom` is the frame's zoom. Because the transform is pan + uniform zoom (§5.1), the tolerance region is a map-space disc of radius `T_map` around the pointer's world position — exact, not an approximation, for this camera model.
- **Zoom stability**: at any zoom, `T_map × Zoom = T_px` is constant, so the perceived tolerance ring around a shape is a constant screen-width band. Resizing the window or changing DPI does not affect `T_px` (logical space); changing DPI scales device pixels only (`ViewportTransform.cs:22–26`, `DevicePixel.cs:9–19`).
- **DPI boundary**: `T_px` never multiplies by `RenderScaling`. Device pixels appear only (a) in the AA guard ε = 1/(Zoom × RenderScaling) used by candidate-region derivation (`ViewportQueryRegion.cs:55–57`, reused in §7.2), and (b) in the hairline rule (§5.5).
- **Exact footprint vs tolerance are separate facts**: `Class = Exact ⇔ FootprintDistance == 0`; the tolerance ring only admits `Near` candidates. Tolerance never widens an `Exact` footprint and never promotes a `Near` miss to `Exact` (§10.6 prohibits epsilon inflation).

### 6.2 Default value — `PRODUCT_OWNER_DECISION_REQUIRED`

`PRODUCT_OWNER_DECISION_REQUIRED`: **the default hit tolerance is a product-perceivable interaction parameter.** No default is baked into the contract; until the product owner decides, the implementation must take tolerance as an explicit required query parameter (nothing user-visible ships implicitly).

| Option | Precision editing | Map browsing | Risk profile |
|---|---|---|---|
| 4 px | Tight; favors dense overlapping content; misses slightly-off clicks on thin lines | Frequent near-misses; frustrating for touch | Under-selection |
| **6 px (recommended)** | Comfortable for mouse-driven editing; matches the existing 5 DIP pan-activation threshold magnitude | Acceptable | Balanced; consistent with in-code DIP precedent |
| 8 px | Overlapping POIs at high density start competing | Comfortable; accessibility-friendlier | More tie/cycling cases |
| 10–12 px | Poor for precise editing | Best for touch-first use | Far misses become "hits"; ranking ambiguity rises |

Interaction-contract §7.2 already suggests "6–8 logical pixels, adjustable for accessibility and tool type" as an initial UX default and explicitly not a frozen constant. Recommendation: **6 px**, configurable per tool later; alternatives 4/8/12 above. Safe behavior if undecided: required explicit parameter (no implicit default).

---

## 7. Candidate Acquisition (Broad-Phase Integration)

### 7.1 Pipeline

1. Validate the captured frame (§9.4). Invalid ⇒ `Indeterminate`.
2. Build the query transform from the frame (`MapSceneRenderer.cs:55–58` construction) and convert the pointer: `WorldToScreen` inverse — `ScreenToWorld(pointer)`; AOORE ⇒ `Indeterminate` (§10.2).
3. Compute the conservative query region: `SceneBounds.FromCorners(...)` over `P ± (T_map + ε_AA)` where `ε_AA = 1/(Zoom × RenderScaling)` (the single AA guard, same derivation as `ViewportQueryRegion.cs:55–57`). `Expand` AOORE ⇒ `Indeterminate`.
4. Acquire candidates: if a `SnapshotSpatialIndex` bound to the frame's snapshot (exact reference) is available, `index.Query(snapshot, region)`; otherwise `SnapshotSpatialIndex.GetEligibleEntries(snapshot)` followed by a local inclusive `RenderBounds.Overlaps(region)` filter — the same fail-open completeness philosophy as G2 FIX-01 (`ViewportQueryRegion.cs:129–148`): index absence degrades efficiency, never candidate completeness.
5. Narrow phase: evaluate §§5.2–5.4 per candidate in ItemId-ordinal order; discard non-candidates.
6. Rank (§8), materialize `Rank`, and return the envelope.

### 7.2 Candidate completeness (no false negatives)

Claim: every item whose true rendered footprint intersects the tolerance disc appears in step 4's candidate set.

- Footprint ⊆ `RenderBounds`: by the margin construction (`SceneItems.cs:69, 107, 150, 195`) + 1-ULP outward `Expand` (`SceneContentModel.cs:78–81`).
- Footprint ∩ disc(P, T_map) ≠ ∅ ⇒ `RenderBounds.Overlaps(P ± T_map)` (closed intervals, `SceneContentModel.cs:91–99`).
- The analytic footprint may deviate from the *painted* footprint by float narrowing (≤ ~1 device px) and the hairline rule (§5.5); `ε_AA` (1 device px in map units) covers exactly this band.
- Therefore the query region `P ± (T_map + ε_AA)` admits a superset of all decidable candidates; the narrow phase makes the final decision. Broad-phase AABB overlap alone never infers a hit (route-review G3 gate).

### 7.3 What the broad phase must not do

- Must not filter by `GeometryBounds` (RenderBounds is the only bounds authority, `SnapshotSpatialIndex.cs:9–12`).
- Must not treat index absence as empty results (FIX-01 semantics).
- Must not include non-MapGeometry or presentation-only items (index eligibility already excludes them, `:94–102`).

---

## 8. Deterministic Ranking and Overlap Behavior

### 8.1 Requirements

A query result must be byte-for-byte reproducible: same frame + same pointer + same tolerance ⇒ identical candidate set and identical ranks. This includes fully overlapping items and exactly equal distances.

### 8.2 Draw-order facts (verified, §3.1)

- Painter order across the whole frame: **all polygons (every MapGeometry layer, ascending `layer.Order`, then per-layer item collection order) → all lines (same rule) → all points (same rule)** (`MapSceneRenderer.cs:60–72`). Family-major *across* layers.
- Within one layer, per-family item order equals the projection order (KindOrder → ObjectId "D" ordinal → ComponentId "D" ordinal, `MapSceneContentProjector.cs:167–188`), which for a single map equals the ItemId ordinal within that family (`SceneItems.cs:81–82`).
- Later-drawn paints on top ⇒ within a family, the topmost item at a point is the one drawn last (highest `(layer.Order, per-layer index)`); across families, points cover lines, lines cover polygons.

### 8.3 Recommended ranking (deterministic total order)

Sort key, ascending `Rank`, compared lexicographically:

1. **Class**: `Exact` before `Near`. (An object actually under the cursor outranks an object merely close to it.)
2. **Visual stack priority**: family priority `Point > Line > Polygon` — the reverse of the paint pass order, so ranking agrees with what covers what on screen.
3. **Draw-order inverse (within a family)**: higher `layer.Order` first; equal Order ⇒ *later* per-layer item index first. This is exactly "topmost drawn wins" within the family. The (Order, index) pair is read from the frame snapshot's MapGeometry layers during ranking (a per-query traversal, same cost class as index construction). *Note: in M1 single-MapGeometry-layer snapshots this reduces to the reverse ItemId ordinal; the contract uses the explicit traversal so multi-layer snapshots remain correct (SceneLayer is publicly constructible, `SceneLayers.cs:27`).*
4. **Footprint distance**: shorter first (this only discriminates among `Near` candidates, all Exact being 0).
5. **ItemId ordinal ascending**: final total-order tie-break — stable under any insertion order, identical for identical content (the G2 stable-order primitive, `SnapshotSpatialIndex.cs:108`).
6. Equal ItemId (impossible within one snapshot — ItemId embeds the identity triple) is treated as a contract violation detected by implementation assertions, not silently merged.

Why this policy for a map editor: users click what they see. The object visibly on top (the POI marker covering a river) is the object the click "means"; distance-first would sometimes select a hidden centerline lying marginally closer to the cursor, which reads as a mis-selection. Exact-before-Near prevents a huge polygon's *tolerance ring* from out-ranking a marker that genuinely covers the cursor. And the residual ambiguity (exact fill under a near marker) is a genuine product trade-off — flagged below.

### 8.4 `PRODUCT_OWNER_DECISION_REQUIRED`: overlap selection priority

`PRODUCT_OWNER_DECISION_REQUIRED`: the cross-candidate selection priority when an exact hit and a near hit (or two exact hits of different families) overlap. Two coherent policies:

- **Policy A (recommended): exact-first, then visual stack** (§8.3). Clicks mean "what I see"; tolerance serves reachability, not priority. UX: clicking on a polygon's fill next to a slightly-off-cursor marker selects the polygon — the marker must be clicked (nearly) directly.
- **Policy B: distance-first across classes**. UX: a near miss on a small marker (0.5 px off) beats an exact hit on a large polygon beneath — "the user was aiming at the marker". Risk: large shapes become hard to select near any small symbol.
- Safe behavior while undecided: Policy A (deterministic; matches screen stacking; both policies are pure ranking changes with no API impact).

Within-policy details that are *not* product decisions (determinism obligations): the full key order of §8.3, the nearest-part index rule (§5.3), the lowest-index rule for element ties (§8.5), and the ItemId final tie-break.

### 8.5 Equal-distance and full-overlap ties

- Two candidates of the same family with identical footprint distance: rank by draw-order inverse (§8.3 key 3), then ItemId ordinal (§8.3 key 5).
- Fully coincident geometry (two items at the same position): keys 3–5 decide; the result is stable across runs and machines.
- Multiple polygon elements of one item covering the point: lowest element index reported for each fact; if fill (element i) and stroke band (element j) both match, fill wins the region (`PolygonFill`) with element index i, `BoundaryDistance` = min(d_ring over the stroke-matching element) — recorded as one candidate per item, not per element, unless elements produce different regions (a point in element i's fill and element j's stroke band yields one candidate: fill of i; a point near two elements' boundaries yields two `Near` candidates ranked independently).

---

## 9. Frame Acquisition and Staleness (audit D-F-6)

### 9.1 The problem, from source

- `CaptureFrame` is the only frame assembly point and retains nothing (`MapViewportBinding.cs:806–827`); `Render` consumes it (`MapViewportControl.cs:196–200`) and drops it.
- Pointer events have no frame: pointer→world today uses **live** camera state (`:236–242`); pointer position is not in `ViewportFrameInput` (`ViewportFrameInput.cs:22–31`).
- There is no present-completion callback and no retained "last presented frame" anywhere in the render path.

### 9.2 Options

**Option A — capture a frame at pointer-event time.** Directly supported: `CaptureFrame` is a UI-thread synchronous value copy callable from any UI-thread context, and pointer events run on the UI thread. The query is then evaluated against that exact immutable frame. *Variants: (A′, recommended) capture inside the hit-test entry point itself, so the frame identity and the query are atomic within one UI-thread call; (A″) caller supplies a previously captured frame — permitted by the same API shape but staleness then depends on the caller (§9.5).*

**Option B — use the last frame actually presented to the user.** **Not supported by current source, and this contract will not pretend otherwise**: no mechanism retains the presented frame (`CaptureFrame` keeps no state; `MapDrawOperation` holds a frame only inside the compositor's draw-operation list with no retrieval API; there is no present-completion hook). Building it would require new Binding/Control state and a presentation-lifecycle notion — production surface changes outside G3's authorized scope, needing its own design task.

**Option C — evaluate against live camera state** (today's pointer→world pattern). Rejected for hit-testing: it is exactly the "different timeslice" hazard D-F-6 names — a query could mix a current camera with a snapshot the user no longer sees, or vice versa, and the result would have no well-defined frame identity to validate later.

### 9.3 Recommendation and the six questions

**Recommended: A′ — capture at query time, evaluate bound to that frame.** The interaction principle "the user hits what they see" is approximated with a bounded, explicit divergence window: when a snapshot publication or camera change has occurred but the compositor has not yet presented the new frame, A′ evaluates against the *new* state while the user still sees the *old* pixels. The window is one render tick; clicks during an active right-button pan are consumed by the pan gesture (`MapViewportControl.cs:214–229, 248–293`), and wheel-zoom-then-click races are transient. Strict "hit exactly the presented pixels" (Option B) is unavailable without new machinery (§9.2).

1. *What should a click hit — what is on screen, or the latest state?* Under A′: the latest state, with the divergence window above. `PRODUCT_OWNER_DECISION_REQUIRED`: accepting the A′ approximation as the interaction principle (vs mandating a presented-frame mechanism as future work). Safe default while undecided: A′ — it is the only implementable option that still yields a well-defined, validatable frame identity.
2. *Camera changes between the pointer event and query execution:* under A′ (capture and evaluation in one synchronous UI-thread call) this cannot interleave; under A″/deferred consumption the generation check of §9.5 rejects.
3. *Snapshot changes during the query:* impossible for the synchronous query — snapshots are immutable, `Publisher.Current` is read once (`:815`), and the UI thread is single-threaded. A publication swaps `Publisher.Current` atomically; a synchronous query never observes two snapshots.
4. *ViewportGeneration mismatch:* covered by §9.5 rejection — a result whose generation differs from the consumer's current generation describes a viewport the user has moved past.
5. *Frame acquisition failure / incomplete data:* `CaptureFrame` cannot partially fail (one value copy). Null snapshot ⇒ nothing is rendered ⇒ `NoHit` (honest, evaluation completed). Non-finite frame scalars ⇒ the renderer would paint nothing (`:47–54` fallback) ⇒ the query returns `Indeterminate` (`InvalidFrameFields`) — for interactions, fail-closed beats mirroring the renderer's silent blank (§10.2).
6. *Snapshot changes after the result is produced, before consumption:* §9.5 — the result carries its identity triple; the consumer validates before acting; a stale result is discarded (interaction no-ops), never downgraded to `NoHit`.

### 9.4 Frame validity predicate (normative)

A frame is queryable iff, mirroring the renderer guards:

- `frame.Snapshot is null` → queryable, `NoHit` guaranteed (empty state);
- `Width`, `Height` finite > 0; `Zoom` finite > 0 (renderer `:47–50`) — **else `Indeterminate`**;
- `RenderScaling` non-finite or ≤ 0 → apply the renderer's identical fallback to 1.0 (`:52–54`) (queryable; echo the effective value in results);
- `CameraX`, `CameraY` finite (else the transform constructor throws — surfaced as `Indeterminate`, `FrameTransformFailure`).

### 9.5 Staleness rejection rules (normative)

**Frame identity** = (SceneSnapshot object reference, SceneContentIdentity, ViewportGeneration). A hit result is *fresh* for a consumer iff:

1. `ReferenceEquals(result.Snapshot, currentPublisher.Current)` — reference equality, matching the G2 identity rule (same-SCID different-instance is stale, `SnapshotSpatialIndex.cs:156–159`);
2. `result.ContentIdentity == currentPublisher.Current.ContentIdentity`;
3. `result.ViewportGeneration == currentGeneration`.

A result failing any check is **stale**: consumers must discard it without acting (no selection, no highlight, no downstream command). A stale result is never converted to `NoHit` and never re-validated leniently. For the recommended synchronous use (query inside the pointer handler, consume before returning), checks 1–3 pass by construction; the rules exist to make *deferred* consumption (async continuations, queued commands, chooser UI surfaced later) contractually safe.

### 9.6 Pointer coordinate binding

- Pointer positions are control-relative logical pixels (`e.GetPosition(this)`); frame `Width`/`Height` are cached from the same control bounds (`MapViewportBinding.OnViewportChanged`, `MapViewportControl.cs:380–389`), and both update synchronously on the UI thread (`OnSizeChanged` → `PushViewportSize` before any subsequent pointer event can be processed). A′ capture at event time therefore reads size/DPI consistent with the event's coordinate space. The contract records this as a UI-thread-ordering fact the implementation must not weaken (no off-thread pointer-position reads).

---

## 10. Numerical Stability

### 10.1 Input guarantees

Scene coordinates and style scalars are finite by constructor enforcement (`SceneContentModel.cs:40–44, 112–116, 130–133, 159–163, 218–221`). NaN/Infinity can therefore enter a query only through (a) the frame scalars, (b) the pointer coordinate, (c) derived transform overflow — all covered below. Content-driven NaN is impossible for V1 families.

### 10.2 Classification of numeric failure modes

| Condition | Source | Outcome |
|---|---|---|
| Non-finite frame Width/Height/Zoom | queryability predicate (§9.4) | `Indeterminate` (`InvalidFrameFields`) |
| Non-finite `RenderScaling` | renderer fallback `:52–54` | Use fallback 1.0; queryable |
| Non-finite pointer coordinate | API contract | `ArgumentException` (mirrors `ViewportTransform` input guards) — caller bug, not an answer |
| `ScreenToWorld`/`WorldToScreen` AOORE (overflow to non-finite) | `ViewportTransform.cs:101–132` | `Indeterminate` (`FrameTransformFailure`) |
| Query region `Expand` AOORE | `SceneContentModel.cs:71–83` | `Indeterminate` (region not safely representable) |
| Very large coordinates (finite but ~1e300) | dx = P−A may overflow to ±Inf | `Math.Hypot` propagates to `d = Inf`; comparisons remain monotone; `Inf > any finite threshold` ⇒ correctly no candidate. Ranking never sees `Inf` candidates (all `NoHit`). |
| Extremely zoomed-in (`Zoom` huge ⇒ `T_map` sub-normal) | tolerance conversion | Closed comparisons still total; the §10.4 policy applies unchanged |
| Tiny stroke ⇒ device length underflows to 0 | `DevicePixel.cs:69–74` | Hairline model (§5.5); pixel fixture pins Skia behavior |
| `d` within ~1 ULP of a threshold | binary64 rounding | §10.4 closed-comparison policy — deterministic, accepted |

### 10.3 Subtraction exactness (why on-boundary detection is reliable)

For finite binary64 operands, `dx = P.X − A.X` is *exactly rounded*; when the operands are close, Sterbenz's lemma makes the subtraction exact. A query point exactly equal (binary64) to a vertex or computed segment point therefore yields `d == 0` exactly, so the §5.4.4 boundary rule and all `d ≤ threshold` closed comparisons execute on exact zeros where geometry actually coincides.

### 10.4 Threshold and epsilon policy

1. **Closed intervals everywhere**: `d ≤ r`, `d ≤ r + w/2`, `d ≤ footprint + T_map`, and the retained `SceneBounds.Overlaps` closed semantics — one inclusive convention across G2/G3, so edge-touch behaves the same at every boundary in the pipeline.
2. **No epsilon widening**: tolerance is never inflated to mask rounding; the only numeric margin in the pipeline is the AA guard (1 device px), which models a *physical* rendering uncertainty (AA + float narrowing), not a fudge factor.
3. **ULP-scale disagreements at exact thresholds are accepted as definitional**: when a true distance equals a threshold to within rounding of the binary64 inputs, the closed comparison picks a deterministic side. This is the same convention as G2 inclusive AABB semantics and is not "masking": the inputs themselves are binary64 and the painted footprint already carries ≥ this uncertainty (float narrowing).
4. **Parity edge robustness**: the §5.4.1 crossing rule is exact in its vertex/ray comparisons (`>` half-open rule); the x-intersection division can overflow only for crossing edges whose intersection is genuinely huge (sign preserved ⇒ crossing decision still correct); near-edge points are decided by the stroke/boundary rule (`d_ring` small ⇒ boundary/inclusion rules dominate before parity matters).

### 10.5 Where `Indeterminate` can and cannot arise

With finite content and finite query inputs, per-item evaluation is *total*: every distance is a finite-or-Inf binary64 value and every parity count is well-defined. For V1 families, `Indeterminate` is therefore reachable **only at the frame level** (§9.4, §10.2 rows 1/4/5) — plus the reserved `FootprintNotRepresentable` reason, which exists for future families whose footprint conversion can fail *without* the renderer skipping the item (unreachable today; kept so future extensions cannot silently reinterpret failures as NoHit). This is a deliberate, testable claim: the contract forbids per-item numeric uncertainty from being reported as `Indeterminate` (it is either a candidate, or — via renderer-mirroring skip — nothing).

### 10.6 Prohibited practices

- Widening tolerance or footprints to "absorb" numeric edge cases.
- Reporting an unevaluated item as `NoHit` when the reason was a failure (skip rules must trace to a renderer-mirroring fact, §5.5).
- Collapsing `Indeterminate` into `NoHit` at any layer (§4.1).
- Comparing distances with an epsilon (tie-breaking uses exact keys of §8.3 only).

---

## 11. Public API Surface and Implementation File Plan (for the future authorized G3 implement task)

### 11.1 Production files to be added (no existing file modified except the two seams below)

| File (proposed) | Project | Visibility | Contents |
|---|---|---|---|
| `Scene/HitTesting/SceneHitTestStatus.cs` (+ enums: `SceneHitClass`, `SceneHitRegion`, `SceneHitIndeterminateReason`) | Presentation | public | §4 enums |
| `Scene/HitTesting/SceneHitCandidate.cs` | Presentation | public | §4.3 candidate record |
| `Scene/HitTesting/SceneHitTestResult.cs` | Presentation | public | §4.3 result envelope |
| `Scene/HitTesting/SceneHitGeometry.cs` | Presentation | internal | capped point-to-segment distance, circle footprint, EvenOdd parity — pure map-space math |
| `Scene/HitTesting/SceneHitEvaluator.cs` | Presentation | public (entry), internals otherwise | per-family classification (§§5.2–5.4) over `SceneContentItem` + `ScenePoint` + tolerance map units |
| `Scene/HitTesting/SceneHitRanking.cs` | Presentation | public | §8 ranking keys (draw-order inverse + ItemId ordinal) over snapshot layers |
| `Rendering/ViewportHitTest.cs` | Desktop | internal | frame validation (§9.4), pointer→world, tolerance conversion (§6.1), broad-phase acquisition (§7), assembly + staleness plumbing (§9.5) |

Integration seams deliberately *not* touched: `MapViewportControl` (a future UI gesture will call `ViewportHitTest` — that wiring belongs to whichever later task introduces the interaction, not to G3 implement), `MapViewportBinding` (no state added), `MapSceneRenderer` (read-only semantics authority), `SnapshotSpatialIndex`/`ViewportQueryRegion` (consumed as-is).

### 11.2 Test files to be added

| File | Project | Contents |
|---|---|---|
| `Scene/HitTesting/SceneHitOracles.cs` | Presentation.Tests | §12.1 independent oracles (test-side only) |
| `Scene/HitTesting/SceneHitTestPointTests.cs` | Presentation.Tests | §12.4 |
| `Scene/HitTesting/SceneHitTestLineTests.cs` | Presentation.Tests | §12.3 |
| `Scene/HitTesting/SceneHitTestPolygonTests.cs` | Presentation.Tests | §12.2 |
| `Scene/HitTesting/SceneHitTestRankingAndTieTests.cs` | Presentation.Tests | §12.5 (determinism part) |
| `Scene/HitTesting/SceneHitTestSnapshotStalenessTests.cs` | Presentation.Tests | §12.5 (identity part) |
| `Scene/HitTesting/SceneHitTestRandomizedTests.cs` | Presentation.Tests | §12.7 |
| `Rendering/ViewportHitTestFrameTests.cs` | Desktop.Tests | §9.4/§6 frame + tolerance conversion |
| `Rendering/MapSceneRendererHitPixelCrossCheckTests.cs` | Desktop.Tests | §12.6 |

Oracle isolation rule: `SceneHitOracles` lives only in test assemblies; production code must not reference oracles, and oracles must not call production evaluators (they may share *types*).

### 11.3 Explicit non-goals restated for the implementer

No HitTest UI wiring, no snapping, no culling, no persistence, no new dependency, no Domain/Application changes, no macOS work (Windows Debug/Release only, per route review §5).

---

## 12. Test Specification

### 12.1 Independent mathematical oracles

All oracles are test-side (§11.2). Fixture coordinates are dyadic rationals (integers and halves) so binary64 represents them exactly and oracle arithmetic is exact — production float behavior is then validated against exact expectations, and any disagreement is a production defect, not noise.

1. **EvenOdd containment oracle** — independent formulation, not a copy of the production evaluator: winding-agnostic ray parity computed with exact rational/integer arithmetic on dyadic fixture coordinates (multiply by a power of two to work in integers), using a *different* crossing convention (e.g., ≥ on the lower edge and explicit x-intersection comparison) so a shared coding mistake cannot pass. Handles self-intersecting rings and per-element scoping.
2. **Point-to-segment distance oracle** — closed-form exact computation per segment (clamp term, hypot), evaluated in exact arithmetic on dyadic inputs; plus a brute-force alternative (dense sampling along the segment with interval bounding) used as a sanity cross-check on a fixture subset.
3. **Circle footprint oracle** — direct `‖P − C‖` vs radius comparisons in exact arithmetic (trivially independent).
4. **Candidate enumeration & ranking oracle** — enumerates **all** eligible items of the snapshot ignoring the broad phase entirely, classifies with oracles 1–3, applies the §8 key with an independently written comparator, and compares the full ranked candidate list against the production result. This single oracle catches both false negatives (broad-phase losses) and ranking drift.

### 12.2 Polygon fixtures (minimum set)

| # | Fixture | Asserts |
|---|---|---|
| P1 | Single ring (simple quad), fill-only | interior Exact/fill; exterior NoHit; on-edge Exact (§5.4.4) |
| P2 | Two-level nest (ring + inner ring) | inner region hole (NoHit for that element), band between filled |
| P3 | **Three-level nest** (outer → middle → inner) | fill → hole → fill parity; G0-mandated |
| P4 | Ring order permutations of P3 | identical classification for every permutation |
| P5 | Winding variants of P3 (all CW; all CCW; mixed) | identical classification (EvenOdd ignores orientation) |
| P6 | Hole case (touching a hole's stroke band, stroked style) | hole interior near boundary → stroke-band Exact, not fill |
| P7 | Island (element A's hole covered by element B of the same item) | B fill Exact; A hole not fill |
| P8 | Lake/land composite (3 elements) | per-element independence; two fill candidates → both ranked |
| P9 | Boundary point, vertex, exactly-on-closing-segment point | Exact; with stroke → boundary band; fill-only → fill |
| P10 | Self-intersecting bowtie ring | parity regions per oracle |
| P11 | Two independent polygon elements overlapping | two independent candidates, per-element parity |
| P12 | Fill vs stroke separated: fill-only vs stroke-only vs both styles on same rings | region/`BoundaryDistance` facts per §5.4.3 table |
| P13 | Tolerance-edge points (d == footprint + T_map exactly; 1 ULP inside/outside) | inclusive classification per §10.4 |
| P14 | Multi-element item with mixed outcomes | element index facts, nearest rules |

### 12.3 Line fixtures (minimum set)

| # | Fixture | Asserts |
|---|---|---|
| L1 | Single segment | capsule body exact; outside tolerance NoHit |
| L2 | Multi-vertex polyline | per-segment min; join discs at vertices |
| L3 | Multi-part item | nearest-part index rule; parts independent |
| L4 | Round cap endpoints | point beyond endpoint at d ≤ w/2 Exact (cap disc) |
| L5 | Round join at reflex vertex | vertex-neighborhood Exact |
| L6 | Zero-length segment (A,A) | d = ‖P−A‖; cap-disc footprint |
| L7 | Collinear overlapping segments (A,B + B,A within one part) | min over segments; no double-count anomalies |
| L8 | Vertex-proximate query points (±1 ULP around the joint) | deterministic side per §10.4 |
| L9 | Endpoint-beyond queries (extension of the segment line) | clamp realizes cap; beyond-cap → distance to endpoint |
| L10 | Stroke edge (d == w/2; d == w/2 + T_map) | inclusive Exact / Near boundaries |

### 12.4 Point fixtures (minimum set)

| # | Fixture | Asserts |
|---|---|---|
| Pt1 | Marker center | Exact/MarkerFill, BoundaryDistance = 0 |
| Pt2 | Fill edge (d == r) | inclusive Exact |
| Pt3 | Stroke outer edge (d == r + w/2) | inclusive Exact/MarkerStrokeBand |
| Pt4 | Tolerance edge (d == r + w/2 + T_map) | inclusive Near boundary |
| Pt5 | Different zooms (same screen ring, T_px constant) | zoom-stable classification; T_map rescales |
| Pt6 | Different RenderScaling (1.0 / 1.5 / 2.0) | classification unchanged (logical-space invariance) |
| Pt7 | Unstroked marker | footprint = r only; stroke band region unreachable |
| Pt8 | Conversion-failure radius (huge marker at extreme zoom) | renderer-mirroring skip ⇒ no candidate (§5.2) |

### 12.5 Determinism and snapshot tests (minimum set)

- Same query repeated N times ⇒ identical ranked list (deep equality including Rank).
- Fully overlapping items (two points at the same position; coincident segments) ⇒ stable ranks across runs.
- Exact-distance ties across families ⇒ §8.3 keys decide; fixture pins the winner.
- Cross-family overlap (point over line over polygon at one point) ⇒ all three candidates present, ranked Point > Line > Polygon.
- Layer Order permutations ⇒ draw-order-inverse ranking follows `layer.Order`.
- Snapshot identity mismatch: result from snapshot S₁ consumed with S₂ (equal ContentIdentity, different instance) ⇒ stale per §9.5 (reference check).
- ContentIdentity mismatch ⇒ stale.
- ViewportGeneration mismatch ⇒ stale.
- Frame expiry (generation advanced by SetCamera after capture) ⇒ stale.
- Invalid query coordinates ⇒ `ArgumentException`; invalid frame fields ⇒ `Indeterminate`; `Indeterminate` propagation: no candidate list, reason set, never `NoHit`.

### 12.6 Renderer pixel cross-check (Desktop.Tests, reusing `MapSceneRendererPixelTests` infrastructure)

Method: render the fixture through the real `MapSceneRenderer` into a CPU surface, then sample pixels at query points the analytic model classified. Sampling discipline: sample at region **centers** (≥ 1 device px from any region boundary) where AA blending cannot perturb the color class; boundary geometry itself is verified by symmetric paired samples just inside/outside.

| Fixture (maps to §12.2/§12.3/§12.4) | Pixel expectation |
|---|---|
| P3 three-level nest | center of each level shows fill color / background / fill color respectively |
| Polygon boundary stroke (P6/P12) | stroke color at band center, fill color just inside, background just outside the outer half |
| L4/L5 round cap and join | stroke color at cap/join disc center; background beyond radius w/2 + 1 px |
| Pt3 point stroke-extended footprint | marker stroke color at d ∈ (r, r + w/2); background beyond |
| Hairline rule (§5.5) | render a stroke whose device width underflows to 0 and pin Skia's actual painted geometry (drives the hairline model constant) |

Cross-validation rule: pixel classification and oracle classification must agree on every sample point; neither is the implementation basis of the other (pixels verify the *renderer-fidelity* claim; oracles verify the *math* claim; the production evaluator satisfies both independently).

### 12.7 Deterministic randomized tests

- Fixed seed constants (recorded in the test source); a failing seed reproduces exactly.
- Generate random legal Point/Line/Polygon items (dyadic coordinates in a bounded range, legal styles), random query points, random zoom/scaling in a legal band; compute expectations with §12.1 oracles; compare the full ranked result.
- Cross-check the broad-phase candidate set: production candidates must equal the oracle's brute-force eligible-item classification restricted to non-empty results (completeness + no spurious candidates).
- Include randomized degenerate constructs legal per §3.2: zero-length segments, duplicate vertices, self-intersecting rings, coincident multi-item overlaps.
- What randomized tests **cannot** replace (mandated deterministic fixtures stay): exact threshold/equality edges (measure-zero cases random sampling never lands on), the three-level parity lattice (P3), winding/permutation invariance (P4/P5), hairline pinning, `Indeterminate` frame paths, and staleness rejections — these require deliberately constructed boundaries.

---

## 13. Product-Owner Decision List

| # | Decision | Recommendation | Alternatives | UX difference | Technical impact | Safe behavior if undecided |
|---|---|---|---|---|---|---|
| D-1 | Default hit tolerance (§6.2) | 6 logical px | 4 / 8 / 12 px, per-tool values | Reachability vs precision vs touch comfort | None (explicit parameter); ranking tie frequency scales with value | Explicit required parameter; no implicit default ships |
| D-2 | Overlap selection priority (§8.4) | Policy A: exact-first then visual stack | Policy B: distance-first | A = "click what you see"; B = "aiming correction" favors small symbols near big shapes | Pure ranking-key change | Policy A (deterministic; matches screen stacking) |
| D-3 | Interaction principle: hit what the user sees via capture-at-event approximation (§9.3 Q1) | Accept A′ | Mandate a presented-frame mechanism as future work | Divergence only during compositor lag (one render tick); B would freeze clicks to stale pixels under load | B needs new Binding/Control state + present-lifecycle machinery (separate task) | A′ — the only source-supported well-defined binding |

Technical conventions explicitly **not** requiring a product decision (engineering-owned): closed-interval boundary semantics (§10.4); `Indeterminate` vs skip semantics (§5.5, §10.5); ranking tie-break keys (§8.3 keys 3–6); nearest-part/lowest-element index rules (§8.5); result-type placement mechanics (§4.3 note).

---

## 14. Acceptance Criteria and Implementation Boundary for the Future G3 Implement Task

An authorized G3 implementation is complete only when:

1. Every evaluation path mirrors the renderer facts of §3.1/§5.5 (fill/stroke/footprint semantics verified by the §12.6 pixel cross-checks).
2. Point/Line/Polygon semantics are complete per §§5.2–5.4, with fill and boundary stroke as separate facts.
3. `Exact`/`Near`/`NoHit`/`Indeterminate` are unambiguous per §§4.1–4.2 and §10; no failure is ever reported as `NoHit`.
4. Tolerance is logical-pixel based, converted through the captured frame (§6); zoom-stability fixtures pass.
5. Ranking is fully deterministic (§8); repetition and tie fixtures pass.
6. Frame acquisition + staleness follow §9; all rejection fixtures pass.
7. All four oracles (§12.1) run production-vs-oracle with zero divergence on fixtures and seeded random corpora.
8. No production source outside §11.1's new files changes; no dependency; no G4/G5 work; Windows Debug/Release full suites green on the exact implementation HEAD; fresh-clone independent review follows.

Design-review exit criteria for *this* document: every renderer/identity/frame claim traced to §3 source evidence; every product-visible policy flagged in §13; test matrix judged executable as written.

---

## 15. Open Items and Risks

1. **Hairline semantics** (§5.5): the analytic hairline half-width model must be confirmed by the §12.6 pixel fixture before implementation trusts it; if Skia's actual behavior differs, the model constant is corrected as a design amendment (small, bounded).
2. **Multi-layer snapshots** (§8.3): M1 projects a single MapGeometry layer today; the ranking traversal is specified to remain correct for multi-layer snapshots that `SceneLayer`'s public constructor already permits, but no M1 fixture can exercise cross-layer family ordering end-to-end — the pixel cross-check covers single-layer only, and cross-layer ranking is pinned by unit-level ranking tests on constructed snapshots.
3. **Result-type placement** (§4.3 note): `ViewportLogicalPixel` is Desktop-internal; the recommended Presentation-side screen-position value is a naming-level decision to finalize at implementation.
4. **Deferred interaction-contract items**: hidden/locked-layer filtering (interaction contract §7.1/§7.5) has no corresponding field in the M1 scene model; G3 V1 exposes no filter and records this as a future contract extension when the scene model grows eligibility state.

---

*End of contract. Status: READY FOR DESIGN REVIEW. G3 implementation remains NOT AUTHORIZED until its own explicit product-owner authorization; G4/G5 remain out of scope.*
