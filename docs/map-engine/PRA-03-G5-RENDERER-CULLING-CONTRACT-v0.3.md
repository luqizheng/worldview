# PRA-03 G5 Production Renderer Culling Contract V0.3

- Date: 2026-12-16
- Status: **DESIGN ACCEPTED — SNAPSHOT-OWNED INDEX; IMPLEMENTATION COST AND PIXEL GATES RETAINED**
- Work package: `WP-PRA03-G4-G5-DESIGN`
- Planning authority: repository-root `plan.md` §10.95; combined G4/G5 design work package V0.1
- Audited source baseline: `e3f6c7bcaf3481e1812dc93756f77f955a040f5f` (master; later work in this sequence is documentation-only)
- Independent review: `PRA-03-G5-DESIGN-INDEPENDENT-REVIEW-v0.1.md`; resolution V0.2 records the joint design acceptance.
- Ownership source-path addendum: `PRA-03-G5-SNAPSHOT-INDEX-OWNERSHIP-ADDENDUM-v0.1.md` (G5-REV-03 source-path resolved; empirical cost/memory evidence is an implementation acceptance gate).
- Joint boundary review: `PRA-03-G4-G5-JOINT-BOUNDARY-REVIEW-v0.1.md` (PASS).\n- Design acceptance: `PRA-03-G5-DESIGN-REVIEW-RESOLUTION-v0.2.md`. Implementation, UI wiring and Domain/persistence changes remain separately gated.

## 1. Responsibility and integration point

G5 reduces the set of formal scene items submitted to the existing production renderer. It must not change the renderer's geometry, style, clipping, draw order or raster semantics.

**Verified production entry point:**

- `WorldView/src/WorldView.Desktop/Rendering/MapSceneRenderer.cs`
  - `Draw(SKCanvas, ViewportFrameInput)` is the renderer entry (lines 16–38).
  - `DrawSnapshotContent` validates frame dimensions/zoom, normalizes invalid RenderScaling to 1.0, creates the existing `ViewportTransform`, and enumerates formal MapGeometry items (lines 45–73).
  - The exact insertion point is after frame guards/transform creation and before the three existing type-specific draw passes.
- `WorldView/src/WorldView.Desktop/Rendering/MapDrawOperation.cs`
  - The draw operation receives the immutable `ViewportFrameInput` and renderer (lines 18–31), leases Skia only inside the render callback (lines 36–50), and retains the existing viewport `Bounds`.
- `WorldView/src/WorldView.Desktop/Rendering/MapViewportControl.cs`
  - The control captures one frame and passes it to `MapDrawOperation` (lines 179–200). G5 must not introduce another mutable-state read or a second frame capture.

G5 applies only to the formal snapshot path. The separate demo-scene branch in `MapSceneRenderer.Draw` remains unchanged and uncullled.

## 2. Verified draw semantics — immutable invariants

Current source draws:

1. Formal items only from `SceneLayerIds.MapGeometry`.
2. Layers ordered by ascending `SceneLayer.Order` using LINQ `OrderBy` (stable); items within each layer retain their original immutable collection order.
3. Three type-major passes over that same ordered item stream: Polygon, then Line, then Point.
4. Each Polygon item draws each polygon as one EvenOdd path; fill is drawn before stroke; antialiasing is enabled.
5. Each Line item draws each part as a path with round caps and round joins; antialiasing is enabled.
6. Each Point item draws a circle; fill is drawn before stroke; antialiasing is enabled.
7. Map-to-logical transform remains binary64; coordinates and lengths narrow to device float only at `DevicePixel`.

Exact source anchors:
- `MapSceneRenderer.cs` lines 45–73: frame guards, normalized scaling, ordered item stream and Polygon → Line → Point passes.
- `MapSceneRenderer.cs` lines 75–115: Polygon EvenOdd/fill/stroke.
- `MapSceneRenderer.cs` lines 117–142: Line parts and stroke.
- `MapSceneRenderer.cs` lines 144–197: Point marker and stroke paint.
- `MapSceneRenderer.cs` lines 199–205 and `DevicePixel.cs` lines 9–19, 53–75: transform and device-pixel narrowing.
- `MapDrawOperation.cs` lines 23–34, 40–50: unchanged viewport bounds and Skia callback boundary.

**Normative rule:** culling may change only which items are visited by the draw loops. It must filter the existing ordered item stream, independently in each existing type pass. It must never draw in index-query order, ItemId order, hash-set order or a newly invented sort order.

## 3. Verified G2 broad phase and viewport query

Sources:
- `WorldView/src/WorldView.Presentation/Scene/SnapshotSpatialIndex.cs`
- `WorldView/src/WorldView.Desktop/Rendering/ViewportQueryRegion.cs`
- `WorldView/src/WorldView.Presentation/Scene/SceneContentModel.cs`

Facts:
- G2 entries retain exact `SceneContentItem` references and conservative `RenderBounds`.
- G2 indexes formal MapGeometry content with non-empty RenderBounds and sorts entries by ItemId ordinal.
- `Query` uses inclusive AABB overlap and validates exact snapshot reference plus `ContentIdentity`.
- `ViewportQueryRegion.TryComputeVisibleMapBounds` inverse-transforms all four logical viewport corners using the captured frame, derives a map-space AABB, then expands it by one device-pixel AA guard: `1 / (Zoom × RenderScaling)`.
- If viewport values, device-pixel scale, inverse transform or expanded bounds cannot be represented safely, the query-region helper returns false. The adversarial pixel fixtures must verify that the one-device-pixel guard plus outward representable expansion remains conservative; if it cannot be established for a numeric case, the query must fail open.
- `SelectVisibleCandidates` returns indexed candidates when the index is bound and the region is safe; otherwise it returns all index entries or all eligible entries from the current snapshot (G2 FIX-01 fail-open).
- The helper's source comment explicitly says it is not integrated into the production Renderer/Binding; that is G5's responsibility.

The renderer normalizes invalid RenderScaling to 1.0. The query helper currently rejects invalid RenderScaling and therefore takes the all-candidates fail-open path. This is conservative and safe; do not change renderer semantics merely to make the query succeed.

## 4. Verified RenderBounds coverage

`SceneContentItem.RenderBounds` is derived from `GeometryBounds` expanded by the item-family paint margin:

- Point: marker radius + half stroke width when a stroke exists (`SceneItems.cs` lines 85–108).
- Line: half stroke width (`SceneItems.cs` lines 111–151).
- Polygon: half stroke width (`SceneItems.cs` lines 154–196).

`SceneBounds.Expand` uses `BitDecrement`/`BitIncrement` around expanded coordinates, and AABB overlap is inclusive (`SceneContentModel.cs` lines 71–99).

Renderer paint semantics match these family margins: circle marker radius, round Line stroke, and Polygon stroke. The viewport query adds the one-device-pixel guard to cover antialiasing and the device-pixel boundary. Any unrepresentable query region must fail open, never shrink the region.

The G5 pixel oracle remains mandatory because mathematical RenderBounds coverage alone is not proof of Skia raster equivalence at viewport edges, float-narrowing extremes, zero-width/hairline strokes or antialiasing boundaries.

## 5. G2 index ownership and lifecycle — selected design

The current source does **not** wire a `SnapshotSpatialIndex` into `ViewportFrameInput`, `MapViewportBinding` or `MapSceneRenderer`. `ViewportQueryRegion.SelectVisibleCandidates` accepts an index as an argument, but no production frame path supplies one today.

**Selected owner:** one eagerly constructed immutable `SnapshotSpatialIndex` owned by each `SceneSnapshot`.

- Add a read-only `SceneSnapshot.SpatialIndex` property.
- Construct the index exactly once in the `SceneSnapshot` constructor, after the immutable layer array and `ContentIdentity` are assigned.
- The index retains its exact `SourceSnapshot` reference; it is never shared across snapshots or viewports.
- The renderer obtains the index from the exact `frame.Snapshot`; no second frame capture or mutable-state read is introduced.
- The snapshot publisher indirectly owns the snapshot/index lifetime. Replacing the current snapshot releases the pair when no frame or other reader retains it.
- No global cache, per-viewport cache, persistent index, first-render lazy build or per-frame rebuild is permitted.

**Source-path evidence:** `PRA-03-G5-SNAPSHOT-INDEX-OWNERSHIP-ADDENDUM-v0.1.md` traces the current production SCID/2 path. The Desktop content preparation delegate necessarily suspends at `Task.Yield()`; the coordinator awaits that task with `ConfigureAwait(false)` and then performs `SceneAssembler.AssembleContent` and snapshot construction on the continuation without recapturing the caller's UI synchronization context. The current synchronous blank-scene path carries no formal MapGeometry items, so its index is empty. This is a statement about the current production path; future synchronous content paths must re-evaluate it.

G2 index construction sorts eligible entries by ItemId and is O(N log N), with O(N) retained entry storage. No empirical cost/memory measurement was run during design review. G5 implementation acceptance must measure build duration, retained allocation/memory and snapshot publication latency on fixed empty, sparse, dense and large scenes, and prove exactly one build per snapshot with zero build work in the render callback. Exact pixel equality must pass before indexed-vs-uncullled timing is considered.

If the measured cost is unacceptable, revisit this ownership decision before G5 is accepted for shipping. Do not introduce a cache or per-frame rebuild as an unreviewed workaround.
## 6. Culling algorithm contract

For one captured frame:

1. Preserve all existing renderer frame guards and the demo-scene bypass.
2. If there is no formal snapshot, draw the same background-only frame.
3. Obtain `frame.Snapshot.SpatialIndex`, which is constructed exactly once with that snapshot. A missing or mismatched index is not fatal: use the current snapshot's full eligible candidate set.
4. Call `ViewportQueryRegion.SelectVisibleCandidates(index, frame)`. If it cannot safely derive bounds, use all eligible entries.
5. Build a membership set using exact `SceneContentItem` reference identity from the returned entries.
6. Re-enumerate the original ordered MapGeometry item stream and filter by membership in each existing Polygon, Line and Point pass. Preserve all three passes and all original relative ordering.
7. If candidate selection or membership preparation fails for a recognized recoverable query/index condition, fall back to the original uncullled ordered stream. Never return an empty candidate set as a substitute for a failed query.
8. Once drawing begins, retain the existing renderer behavior and failure handling. G5 must not hide genuine renderer exceptions or alter the existing whole-frame clear behavior.

The index is a broad phase only. It never changes geometry or paint evaluation. No G4 Snap proposal or G3 hit-test result enters the renderer.

## 7. Failure and lifecycle contract

Fail open to uncullled rendering when:
- index is absent or not bound to the exact captured snapshot;
- viewport bounds cannot be safely derived;
- RenderScaling is invalid (existing helper already returns all candidates);
- query bounds overflow, underflow or are otherwise unrepresentable;
- an index/query exception indicates the broad phase cannot be trusted;
- the candidate membership set cannot be constructed safely.

Never:
- use entries from a different snapshot, even with matching ContentIdentity;
- treat an empty query result caused by failure as a valid “nothing visible” result;
- cull demo-scene content through the formal snapshot index;
- mutate snapshots, Domain data, styles, layers or geometry;
- perform I/O, persistence, domain calls or blocking work in the draw callback;
- add generalized concurrency, global caching or a third-party spatial index.

Frame identity is inherited from the single `ViewportFrameInput`; G5 must not recapture the frame. A new snapshot has a different snapshot-bound index. Viewport resize/camera/DPI changes affect query bounds through the captured frame and existing viewport generation, not index identity.

## 8. Independent CPU pixel-equivalence oracle

Primary acceptance oracle: **exact full-surface pixel equality** between:
- baseline: existing uncullled renderer path;
- candidate: indexed/culling renderer path;

using the same exact `ViewportFrameInput`, same immutable snapshot, same Skia version, same `SKImageInfo` (`Bgra8888`, `Premul`), same CPU `SKSurface` dimensions and same initial canvas state.

Compare every output pixel/channel exactly. Do not introduce a color tolerance to excuse culling differences. If a platform/backend makes deterministic exact equality impossible, that must be demonstrated independently before changing the oracle; it is not a post-failure relaxation.

Existing test infrastructure:
- `WorldView/tests/WorldView.Desktop.Tests/Presentation/MapSceneRendererPixelTests.cs` renders the real production renderer on a CPU `SKSurface`.
- `MapSceneRendererHitPixelCrossCheckTests.cs` uses the real renderer and CPU `SKSurface` for paired geometry/pixel fixtures, including mixed-family visual stack and viewport-edge behavior. Its current color-class tolerance is for analytic-vs-raster classification, not a G5 equivalence oracle.

Required G5 fixture matrix:
- empty snapshot and zero/invalid viewport dimensions;
- sparse and dense/clustered scenes;
- Point marker radius and stroke touching/crossing every viewport edge;
- thick Line crossing the viewport with endpoints outside it; round caps/joins near edges;
- Polygon partially visible, bounds overlapping while geometry is outside, holes/islands and boundary-touching;
- mixed overlapping Polygon/Line/Point items that expose any paint-order change;
- multiple layers with equal and differing Order values and deliberately non-ItemId insertion order;
- invalid RenderScaling, extreme camera/zoom and unrepresentable inverse viewport bounds (must fail open);
- null/mismatched index and exact-reference mismatch, including same ContentIdentity on a different snapshot instance;
- demo-scene bypass remains pixel-identical to current behavior;
- randomized fixed-seed scenes compared across the full raster surface;
- large finite positive/negative world coordinates and camera centers with small viewport extents;
- camera/world subtraction near binary64 representational precision limits, including adjacent-ULP viewport corners;
- cases where the one-device-pixel map-space guard is smaller than one map-coordinate ULP;
- very small and very large finite zoom/RenderScaling combinations, including product underflow/overflow;
- geometry just outside, exactly on, and just inside each viewport edge under those numeric conditions.

The uncullled baseline must be callable in tests without relying on a production feature flag that can accidentally ship enabled. The test harness may expose an internal explicit strategy parameter or internal helper; no public user setting is required.

## 9. Performance evidence

Correctness is the gate; performance is measured only after pixel equivalence passes.

- Use fixed representative scenes, warm-up and repeated local runs.
- Record total item count, returned candidate count, number of draw-family submissions, index construction cost and indexed/uncullled render time.
- Measure sparse, dense and viewport-spanning geometries separately.
- G2 is currently a linear AABB scan, not a tree; do not claim asymptotic sublinear query behavior.
- Do not introduce a benchmark framework unless measurements demonstrate it is necessary to decide whether culling should ship.

## 10. G2 Entry-construction invariant disposition

`SnapshotSpatialIndexEntry` has a public constructor, but the index owns a private immutable array populated only by its own `BuildEligibleEntries` method. `Query` and `QueryAll` return entries from that private array; callers cannot inject a separately constructed Entry into an existing index. On current source evidence this is an API-encapsulation concern, not a demonstrated false-negative or renderer-correctness defect.

Disposition: **non-blocking P3 / no G2 change required for G5**. Do not expand scope to change constructor visibility unless a concrete path to corrupting the index is demonstrated.

## 11. Source-validation anchors

Audited at `e3f6c7bcaf3481e1812dc93756f77f955a040f5f`:

- `WorldView/src/WorldView.Desktop/Rendering/MapSceneRenderer.cs` lines 16–73, 75–197, 199–205.
- `WorldView/src/WorldView.Desktop/Rendering/MapDrawOperation.cs` lines 18–50.
- `WorldView/src/WorldView.Desktop/Rendering/MapViewportControl.cs` lines 179–200.
- `WorldView/src/WorldView.Desktop/Rendering/ViewportQueryRegion.cs` lines 7–27, 34–115, 118–148.
- `WorldView/src/WorldView.Presentation/Scene/SnapshotSpatialIndex.cs` lines 10–31, 52–105, 117–151.
- `WorldView/src/WorldView.Presentation/Scene/SceneItems.cs` lines 34–108, 111–151, 154–196.
- `WorldView/src/WorldView.Presentation/Scene/SceneContentModel.cs` lines 71–99.
- `WorldView/src/WorldView.Desktop/Rendering/DevicePixel.cs` lines 9–19, 53–75.
- `WorldView/tests/WorldView.Desktop.Tests/Presentation/MapSceneRendererPixelTests.cs` and `MapSceneRendererHitPixelCrossCheckTests.cs`.

## 12. Acceptance gate

G5 design acceptance requires:
1. Independent review of the exact renderer integration and ordering rules.
2. Snapshot-owned eager index is constructed exactly once before publication; implementation evidence proves no per-frame or render-callback build.
3. RenderBounds/AA guard assumptions checked against the exact pixel-equivalence oracle.
4. G2 Entry-construction P3 note recorded as non-blocking or revised with concrete evidence.
5. No unresolved P0/P1/P2 design findings. G5-REV-03 source-path/owner is dispositioned by the ownership addendum; empirical build/memory evidence remains a mandatory implementation acceptance gate.
6. Joint G4/G5 review confirms no shared tolerance, proposal type or runtime dependency.
7. Root `plan.md` and Taskbook record the accepted design state.

G5 implementation remains **NOT AUTHORIZED** and requires a separate explicit product-owner authorization.

---
*End of PRA-03 G5 Production Renderer Culling Contract V0.3.*
