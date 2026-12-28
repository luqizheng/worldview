# PRA-05 Implementation Design Mapping v0.1

- Date: 2026-12-28
- Branch/Base: `master` @ `83edb2fe`
- Status: **DESIGN DELIVERED / PENDING DESIGN ACCEPTANCE — PRA-05 IMPLEMENTATION NOT AUTHORIZED**
- Design authority: `docs/map-engine/world-view-render-spatial-chunk-and-lod-contract-v0.1.md` (contract)
- Inputs: `docs/map-engine/PRA-05-ADMISSION-AUDIT-v0.1.md`, `docs/map-engine/PRA-05-FIXTURES-01-FIXTURE-AND-BENCHMARK-PLAN-v0.1.md`, `docs/map-engine/PRA-05-FIXTURES-01-BASELINE-EVIDENCE-v0.1.json`

## 1. Purpose and boundaries

This document maps every PRA-05 contract obligation onto the current WorldView types and defines the implementation shape for a minimal, correctness-first V1 fixed-grid chunk + LOD + bounded-cache pipeline. It deliberately does **not** freeze numeric chunk sizes, LOD thresholds, hysteresis bands, simplification tolerances, cache budgets, frame-time targets or hardware minimums.

Product-owner decisions recorded for this design (2026-12-28):

1. **Mixed vector + Field raster**: adopt **Option A** — the PRA-05 mixed fixture uses the contract-level raster stand-in descriptor (`Pra05RasterStandInDefinition`) to exercise coexistence metadata/cache boundaries only. PRA-05 does **not** implement Field Package decode, display sampling, colorization, raster display cache or raster rendering. Real Field raster presentation is PRA-07 scope; once PRA-07 has a minimal presentation surface, `mixed-vector-raster-25k` must be re-run with real raster content as an integration follow-up before that capability is claimed.
2. **Workflow**: subsequent changes are made directly on `master`, without PRs; isolated experiments may use branches.
3. **Platform**: Windows-only V1; macOS gates are waived for V1, never reported as passed.
4. **Authored dense-city fixture**: `PRA-05-FIXTURES-01` delivered only the recipe; real `.wvproject` materialization is a taskbook prerequisite (`P05-00`) before final benchmark sign-off.

Proposed design decisions (accepted into this design pending design review):

- **No lossy geometry simplification in the first PRA-05 implementation.** First implementation uses identity simplification (`simplification-algorithm-v1 = identity`) and keeps full source geometry; LOD selection still drives versioned visibility/symbol/representation policies and cache partitioning. Lossy simplification is deferred until topology-aware shared-boundary support and fixture measurements exist; it must not be guessed or hidden inside renderer draw.
- **No label scale suppression/declutter thresholds in PRA-05.** PRA-04 remains the sole viewport-wide label layout/shaping/raster pipeline. PRA-05 keeps full-source `MapLabelContent` on the snapshot and does not emit labels per chunk. Scale-based label suppression remains a separate label-policy decision.
- **Centralized seam-aware draw for V1.** Prepared chunks/fragments organize candidate selection, LOD representation and static caching, while the V1 Skia draw pass deduplicates by source identity and draws each source feature **at most once** from source-continuous geometry. This avoids cross-chunk polygon fill seams and double-painted strokes without inventing a new stroke-overlap heuristic. Fragment clipping remains deterministic and tested for cache/bounds/future backends.

## 2. Contract-to-current-code mapping

| Contract area | Current implementation (mapped) | PRA-05 change / boundary |
|---|---|---|
| §3 authority / renderer purity | `MapSceneRenderer.Draw` consumes immutable `ViewportFrameInput` + `SceneSnapshot`; no Domain/IO in draw; existing `ViewportQueryRegion` only broad-phase culling | Keep draw callback discovery-free. Preparation runs in Presentation/Scene Builder layer, not in renderer. |
| §4 fixed grid / chunk address | No partition exists. `SceneBounds` is immutable binary64 map-space AABB; `ViewportTransform` is Desktop internal (logical px/world units) | Add renderer-neutral `ChunkGridSpec` + `ChunkAddress` in `WorldView.Presentation`; inject spec by versioned configuration; no hardcoded dimensions. |
| §4.5 spatial index relationship | `SnapshotSpatialIndex` (eager immutable linear index over `SceneContentItem.RenderBounds`, bound by object reference/SCID) and `ViewportQueryRegion.SelectVisibleCandidates` (Desktop conservative viewport AABB + inclusive `SceneBounds.Overlaps`, fail-open) | Wrap behind a renderer-neutral `ISceneCandidateQuery` boundary (`SnapshotSpatialIndexCandidateQuery` adapter). It is the scoped interim query only; future Map Engine Spatial Index replaces the adapter, not contract semantics. No second spatial index. |
| §5 fragments / Large Feature | `SceneContentItem` (point/line/polygon) has immutable geometry, `SceneItemSource` provenance, stable `ItemId`, `GeometryBounds`, `RenderBounds` with style margin, `ContentFingerprint` | Add immutable `RenderFragment` model + deterministic fragment IDs referencing source provenance; do not change `SceneContentItem` identity/fingerprint or mutate source geometry. Large Feature path uses a dedicated candidate list and viewport-scoped preparation. |
| §6 viewport query / preparation | `MapSceneRenderer.DrawSnapshotContent` currently enumerates all `SceneSnapshot.Layers` three times per frame and culls with `ViewportQueryRegion`; `PresentationRequestCoordinator` + `SceneSnapshotPublisher` publish immutable snapshots atomically | New chunk preparation pipeline produces immutable `PreparedSceneContent` attached to a frame `SceneSnapshot`; renderer consumes prepared content and never enumerates all source items per frame nor discovers missing chunks. |
| §7 LOD | No LOD exists; `ViewportFrameInput.Zoom` = logical px/world-unit; PRA-04 label pipeline independent of chunks | Add pure `LodPolicy` + `LodSelector` with previous-state hysteresis and policy-version reset; no numeric defaults. Transitional production policy = single full-detail level (preserves current output) until benchmark decision record freezes thresholds. |
| §8 labels | PRA-04 full `MapLabelContent` (`Sources`, `Candidates`, `LabelSourceFingerprint`, `LayoutInputsFingerprint`) attached to `SceneSnapshot`; `MapLabelRenderPipeline` viewport-wide shaping/layout/raster with bounded caches | Keep snapshot `Labels` global and unchanged; never attach labels per chunk; label candidates remain viewport-wide; PRA-05 does not alter PRA-04 layout algorithm/style. |
| §9 raster/Field | No Desktop raster presentation; fixtures provide `Pra05RasterStandInDefinition` descriptors only | **Deferred to PRA-07** per Option A. PRA-05 documents cache/context key extension boundary (`FieldRevisionFingerprint`) without implementing raster storage/decode/display/cache. |
| §10 caches | PRA-04 already has bounded shaped/layout/raster caches; no chunk/fragment cache exists | Add bounded immutable chunk/fragment caches keyed without viewport identity/generation/DPI; rebuildable, injectable caps; eviction never mutates published snapshots. |
| §11 consistency / async | `PresentationRequestCoordinator`, `ViewportGenerationTracker`, `SceneSnapshotPublisher` validate Context/SCID/`LabelSourceFingerprint` and atomically publish; stale results rejected | Chunk preparation requests carry context + viewport generation + policy versions; workers never publish; stale/cancelled results discarded; incomplete/failed prep retains previous snapshot. |
| §12 benchmarks / §15 deferred parameters | `PRA-05-FIXTURES-01` catalog, scripts and baseline JSON exist; no PRA-05 production metrics yet | Extend harness with PRA-05 metrics after each phase; numeric parameters only frozen in a separate benchmark decision record after P05-07. |

## 3. Proposed component layout and dependency direction

All new core types live in `WorldView.Presentation` under renderer-neutral namespaces (suggested: `Scene.Chunking`, `Scene.Preparation`, `Scene.Lod`, `Scene.Caching`); Desktop only adapts frame capture and Skia drawing.

| Component (proposed) | Responsibility | Must not do |
|---|---|---|
| `ChunkGridSpec` / `ChunkAddress` | Versioned partition config + deterministic cell math/address | Contain viewport, zoom, DPI, style, selected object or backend identity |
| `ISceneCandidateQuery` + `SnapshotSpatialIndexCandidateQuery` | Broad-phase source candidate query over immutable snapshot bounds | Perform exact geometry clipping, hit testing or snapping |
| `ChunkPreparationPlan` / `ChunkSceneProduct` | Per-address visible/missing chunk set, LOD/representation identity, cached/reused/built accounting | Mutate source snapshot or publish itself |
| `RenderFragment` / `FragmentId` | Immutable derived local representation with full source provenance and deterministic ID | Receive Domain Object IDs or replace formal geometry |
| `LargeFeature` classifier/candidate query | Dedicated bounded path for high-chunk-span features | Duplicate full geometry into every intersecting chunk |
| `LodPolicy` / `LodSelector` / `LodScaleState` | Pure deterministic scale selection with hysteresis and policy-version reset | Read mutable UI state, dictionaries order, time or renderer state |
| `ChunkSceneCache` / `FragmentCache` | Bounded LRU caches of immutable products with byte/item accounting | Own published snapshot refs or mutate cached objects |
| `ChunkPreparationCoordinator` | Request capture, generation/cancellation, background build, validation, atomic publish request | Publish directly from worker; leave partial frames visible |
| `PreparedSceneContent` (on frame `SceneSnapshot`) | Immutable visible chunk products + deduplicated draw batches + diagnostics | Carry labels per chunk or hide missing-chunk discovery in renderer |
| `MapSceneRenderer` (Desktop) | Draw background, prepared draw batches, then PRA-04 labels | Query Domain/Field, build chunks, allocate cache entries or discover missing chunks during `Draw` |

Dependency direction: `Desktop -> Presentation (Scene/Text/Publication)`; `Application -> Presentation`; no Presentation reference to Avalonia/Skia/Desktop. New diagnostic counters/JSON fields are additive, non-identity-bearing (like existing `SceneSnapshotDiagnostics`).

## 4. Spatial partition, addressing and boundary rules

### 4.1 Partition scheme

`ChunkGridSpec` fields (all part of partition identity/version):

- `MapSpaceId` / Spatial Reference identity fingerprint (existing `SpatialReferenceIdentity` retained on SCID/2 snapshot);
- `PartitionSchemeId = "pra05-fixed-grid"`;
- `PartitionSchemeVersion` (integer; bumped whenever grid math/rounding semantics change);
- `PartitionLevel = 0` (reserved for future hierarchy, never LOD);
- `OriginX`, `OriginY` (binary64 map-space origin);
- `ChunkWidth`, `ChunkHeight` (binary64 positive map-space extents).

No values for origin/width/height are frozen in this document. They are supplied through versioned configuration and selected by the P05-07 benchmark decision record after comparing candidate fixed-grid sizes and origins on the PRA-05 fixtures. Tests supply explicit test grids and must not bake in production numbers.

### 4.2 Chunk address

```text
ChunkAddress {
  MapSpaceId, PartitionSchemeId, PartitionSchemeVersion, PartitionLevel=0, ChunkX: int64, ChunkY: int64
}
```

Address equality/ordering is structural; canonical string form for IDs/diagnostics is invariant-culture ordinal. Address never includes viewport, zoom, DPI, style, selection, cache path or memory address (§4.3).

### 4.3 Half-open ownership and closed extended-envelope candidacy

- **Point assignment** uses half-open cells `[originX + x*w, originX + (x+1)*w) × [originY + y*h, originY + (y+1)*h)`:
  - `ChunkX = checked((long)Math.Floor((p.X - OriginX) / ChunkWidth))` and similarly Y.
  - Negative coordinates use mathematical floor, never truncation toward zero.
  - A point exactly on a shared grid line belongs to the cell starting at that line (positive side).
- **Extended geometry candidacy** uses conservative closed bounds intersect closed cell extent:
  - `minChunkX = Floor((bounds.MinX - OriginX) / ChunkWidth)`, `maxChunkX = Floor((bounds.MaxX - OriginX) / ChunkWidth)` (and Y similarly).
  - If `bounds.MaxX` lies exactly on a shared line, both adjacent cells are conservative candidates; exact clipping/topology remains geometry-service responsibility. This is a candidate superset, never object ownership.
- **Numeric policy**: binary64 arithmetic with `Math.Floor`; no locale, no screen-space rounding, no epsilon snapping. All inputs must be finite and positive grid dimensions; invalid/finite-range overflow throws or returns explicit `InvalidPartitionGeometry` diagnostic and fails closed (never mis-addresses). Cell index iteration is bounded by viewport/preparation limits; a feature spanning an extreme number of cells is classified as Large Feature rather than looping unbounded.

### 4.4 Chunk set for a viewport

Viewport preparation derives map-space visible bounds using the existing conservative rule (four inverse-transformed viewport corners + AA guard `1 / (Zoom * RenderScaling)`, fail-open when not representable — same semantics as `ViewportQueryRegion.TryComputeVisibleMapBounds`). The pure math is extracted/shared so Desktop and Presentation use one transform policy (no second camera transform). The visible chunk rectangle is computed from those conservative bounds (inclusive conservative range). Deduplication and ordering of chunk addresses is deterministic (`ChunkY`, then `ChunkX`, ordinal structural comparison).

## 5. Candidate query, chunk products and fragments

### 5.1 Candidate query boundary

`ISceneCandidateQuery.Query(SceneSnapshot sourceSnapshot, SceneBounds queryBounds)` returns immutable `SnapshotSpatialIndexEntry`-equivalent source references ordered deterministically (ItemId ordinal as existing index). V1 default adapter wraps `SnapshotSpatialIndex.Query` (inclusive `SceneBounds.Overlaps` on conservative `RenderBounds`, which already includes style render margins). Missing/mismatched index uses existing fail-open semantics (`GetEligibleEntries`); completeness is never sacrificed for speed. This boundary is the only place a future Map Engine Spatial Index replaces the current linear index.

### 5.2 Lazy per-chunk preparation

1. Compute visible chunk rectangle from viewport bounds (§4.4).
2. For each visible chunk address in deterministic order:
   - compute cache lookup key (§10); reuse compatible chunk product if present;
   - on miss, query source candidates intersecting the chunk's **closed** cell bounds via `ISceneCandidateQuery`;
   - split candidates into ordinary features and Large Feature candidates (§5.4);
   - build ordinary `RenderFragment`s for that chunk (source provenance retained; source geometry untouched);
   - cache product keyed by chunk key; record built/reused diagnostics.
3. Query Large Feature path for the viewport/document region once per preparation request; deduplicate by source identity.
4. Assemble immutable `PreparedSceneContent` for the request; all products bound to one context/identity/generation.

No eager whole-map chunk membership or fragmentation at startup is required. A compact chunk-to-feature lookup may be added behind `ISceneCandidateQuery` later only if measurements justify it; it must remain rebuildable from source geometry + partition config.

### 5.3 Render fragment model and deterministic identity

`RenderFragment` (Presentation immutable value/record) carries at least:

- `FragmentId` (stable string, deterministic); `ChunkAddress`; `LayerId`; `SourceItemId` / `Source.ObjectIdentityId` / `GeometryComponentId` / `MapId`;
- source `ContentFingerprint` / geometry revision (existing `SceneContentFingerprint`) and Presentation Context fingerprint (or a reference to the bound snapshot/identity);
- `RenderItemKind` (Point/Line/Polygon); source `SceneStyle` reference; representation/LOD identity;
- derived geometry (conservatively clipped to the chunk for V1 fragment cache/bounds/diagnostics);
- conservative `GeometryBounds`/`RenderBounds`.

**Fragment ID formula (versioned):** SHA-256 hex over canonical UTF-8 fields `pra05-fragment-v1`, source ItemId, source ContentFingerprint, MapSpace/partition scheme version, chunk address, LOD policy version + representation level, clipping algorithm version, and fragment ordinal. It never uses memory address, hash-map iteration order, random IDs, or time. Equal inputs produce identical fragment IDs across builds/processes; changing any dependency changes the ID. Fragments never get Domain Object IDs.

**V1 fragment clipping (`pra05-clip-v1`):**

- Polygon rings clipped conservatively to chunk cell using deterministic binary64 polygon clipping with shared intersection coordinates on chunk edges; rings that disappear produce no fragment; source ring order/topology is not mutated.
- Polylines split at cell boundary crossings with deterministic intersection points and shared cut vertices; segment pieces owned by chunk address by deterministic half-open rule for metadata; source polyline remains authoritative.
- Points belong to exactly one owning chunk by half-open point address (§4.3); no duplicate point fragments.
- Clipping applies to a copy; source item vertices/control points are never modified. Bézier curves are not flattened in V1 identity simplification; if future flattening is introduced, it is a new clipping/simplification version.
- Fragment clipping is used for chunk membership/bounds/cache/future backends. V1 final rasterization uses the centralized source-continuous draw rule (§7) to guarantee seam-free output.

### 5.4 Large Feature path

- A source feature whose conservative closed bounds intersect a chunk count greater than a **configurable** `LargeFeatureChunkSpanThreshold` (or whose span prevents bounded chunk duplication) is classified as Large Feature; threshold is an injected policy parameter, never a hardcoded rule until benchmark calibration.
- Large Features are retained once in the source snapshot/interim query, queried through a dedicated candidate list for the visible viewport/region, and prepared as a **single viewport-scoped representation per source** (clipped only to the viewport/preparation query bounds if a clipping representation is needed). They are not duplicated into every intersecting chunk product.
- Large Feature fragments/cache entries carry the same provenance, context, partition/LOD/cache rules; diagnostics record `LargeFeatureCandidateCount` and preparation time separately.
- The V1 centralized draw still draws each Large Feature once; no seams or per-chunk duplication.

## 6. LOD policy and selection

### 6.1 Levels and representation policy

`LodLevel` is ordered `0=World`, `1=Region`, `2=Settlement`, `3=LocalDetail`; building interiors are never LOD-4 and never enter world-map coordinates. A versioned `LodPolicy` (version string, e.g. `pra05-lod-policy-vN`, plus policy data) contains:

- ordered level boundaries with explicit enter/exit thresholds (hysteresis band) — schema validation requires ordered positive finite thresholds and `exit <= enter`;
- per-level `FeatureRepresentationRule`s keyed by stable feature class (V1 object type keys: `landmass`, `river`, `point_of_interest`, plus style/rule revision), defining visibility, symbol scale, label eligibility (if/when label scale policy is separately approved), and simplification reference;
- `SimplificationAlgorithmVersion` (V1: `identity`), `LodPolicyVersion`.

Numeric thresholds are **not** defined in this document. Production configuration starts with a single-level full-detail policy (no visible behavior change from current app) until P05-07 calibration produces a decision record; tests inject explicit synthetic policy values to verify selection/hysteresis semantics.

### 6.2 Pure selector

`LodSelector.Select(PresentationContext context, double viewScale, LodScaleState? previous, LodPolicy policy) -> LodSelection`.

- `viewScale` is effective map-to-viewport scale in logical pixels per world unit (`ViewportFrameInput.Zoom`); `RenderScaling`/DPI is never an input.
- **No valid previous state** (new viewport, missing state, previous policy version != current policy version) ⇒ direct initial selection at current scale, no hysteresis.
- **Valid previous state with same policy version** ⇒ stay on previous level while scale remains within its exit/enter band; transition only when scale crosses the configured hysteresis boundary. Jumps across multiple levels may select the target level directly without visiting intermediate levels.
- Pure deterministic function: same complete inputs ⇒ same output; no set/dictionary enumeration order, wall clock, thread completion order, renderer state, or mutable UI reads.
- `LodScaleState` is viewport presentation state (never formal map data, never persisted as Domain state). On policy version change all previous states are discarded/reinitialized through initial selection.
- The selector exposes diagnostics: selected level, policy version, viewScale, previous level, `InitialSelection`/`HysteresisHold`/`Transitioned`/`PolicyReset` reason.

### 6.3 LOD representation and transitions

- V1 first implementation uses identity geometry simplification; full source geometry is retained. LOD may select visibility/symbol-scale/label-eligibility from `FeatureRepresentationRule`s; identity default policy shows all current content with current neutral styles.
- A representation switch must not duplicate labels/symbols/features: prepared frame dedups by source identity + representation; old and new representations are never mixed in one frame.
- No cross-fade in V1; hysteresis is the anti-flicker mechanism. Previous complete snapshot remains visible until the new LOD snapshot is published atomically; failure keeps previous snapshot and reports diagnostics; no partial scene publication.
- Lossy simplification (topology-aware shared-boundary generalization, error metrics, tolerances) is a future versioned extension and out of first-implementation scope; no tolerance is guessed in this design.

## 7. Prepared frame content and seam-safe rendering

### 7.1 PreparedSceneContent on frame snapshot

Add an optional immutable `PreparedSceneContent` to frame-level `SceneSnapshot` (additive):

- `SourceSnapshot` reference to the full immutable content snapshot (same `PresentationContext`/`ContentIdentity`/`Labels`/`LabelSourceFingerprint`/SpatialReference);
- `PartitionSchemeId/Version`, `LodSelection`, `Policies` versions, viewport generation;
- ordered visible `ChunkSceneProduct` references (reused or newly built);
- ordered **deduplicated draw batches** derived from visible fragments/chunk products + Large Features; each batch entry references source item once and its chosen LOD representation;
- diagnostics counters (chunk/fragment/large-feature/cache/stale/failure counts and timing).

Existing `SceneSnapshot` constructor/layers path remains unchanged for legacy full snapshots and tests. A chunked frame snapshot keeps `Layers` free of duplicate chunk fragments; `PreparedSceneContent` is the sole geometry draw source when present. `SceneSnapshot.Labels` remains the full global `MapLabelContent` from the source content projection (no per-chunk label content, no label fingerprint change).

### 7.2 Centralized seam-aware draw rule

When `PreparedSceneContent` is present, `MapSceneRenderer.DrawSnapshotContent`:

1. draws background as today;
2. iterates deduplicated draw batches (never `Layers` of all source items);
3. draws each source feature **once** per frame using source-continuous geometry (identity simplification in V1; source item geometry is complete and unclipped), in deterministic draw order: `(SourceLayerOrder, FamilyOrder polygon→line→point, SourceOrderWithinLayer)` matching existing whole-snapshot draw order;
4. draws labels after geometry through the existing PRA-04 `MapLabelRenderPipeline` using the snapshot's global label content and viewport.

Consequences:

- No polygon fill seam or overlap at chunk boundaries; no double-painted stroke alpha/caps/joins; no duplicate point symbols; source geometry authoritative and unmutated.
- `MapSceneRenderer.Draw` never discovers missing chunks, starts preparation, queries Domain/Field or mutates caches/published snapshots. Missing/incomplete prepared content never reaches the renderer because coordinator publishes only complete frames.
- For identity LOD policy, prepared output must be **pixel-equivalent** to the legacy whole-snapshot renderer on fixture frames (mandatory oracle test), including frames with items straddling chunk boundaries and pan/zoom positions.
- Fragment clipping remains validated at geometry level for membership/cache and future backends; any future backend that paints clipped fragments directly must pass the seam oracle before being enabled.

### 7.3 Draw order / source order

At full content snapshot construction (not per frame), maintain a deterministic source order rank for each `SceneContentItem` (`layer order`, existing family order, existing item order). Prepared dedup batches use this rank; sorting is O(visible log visible) and does not scan all source items per frame. Fragment identity does not depend on this transient preparation order.

## 8. Labels, hit testing and overlays

- **Labels (§8)**: snapshot carries the full global `MapLabelContent`; no chunk emits labels. PRA-04 remains viewport-wide shaping/layout/raster with existing bounded caches. PRA-05 does not add label scale thresholds or label–geometry avoidance. If future scale-based label visibility is approved, it must be a versioned `LodPolicy`/label policy input with deterministic candidate filtering before PRA-04 layout, never per-chunk placement.
- **Hit testing**: frame-bound hit testing uses the immutable frame snapshot's prepared content. Candidates from adjacent chunks/large-feature entries are deduplicated by source identity `(ObjectIdentityId, GeometryComponentId)` before exact geometry hit testing; exact predicates remain the existing Presentation hit-testing implementation on immutable source items, never fragment aggregates. Prepared frame retains immutable source item references for visible candidates so exact tests return formal source identity. Viewport preparation margin includes the hit-test tolerance (default 6 logical px) + AA guard so pointer queries inside the viewport have candidates; if a query reaches outside prepared coverage, fail-safe behavior reports indeterminate rather than stale/partial hits. Selection/overlay identities remain source identities; no synthetic fragment IDs are selectable.
- **Overlays/edit/dynamic**: existing scene scopes remain separate; PRA-05 only prepares static geometry/LOD/chunk products in this taskbook; selection/overlay scripts in fixtures remain descriptor-only until an overlay runtime task is authorized. Geometry edits invalidate affected chunk keys via content revision/old+new bounds per §10.

## 9. Field/raster boundary (Option A)

- PRA-05 implementation has **no** Field Package decode, sampling, colorization, raster display cache or GPU texture code.
- `mixed-vector-raster-25k` fixture's `Pra05RasterStandInDefinition` (16×16 tiles, `Valid`/`ValidZero`/`NoData`, fixed revision fingerprint placeholder, simulated tile bytes) is used only to validate that PRA-05 cache/snapshot context key schemas reserve an optional `FieldRevisionFingerprints` slot and do not conflate Field tile addresses with Render Chunk addresses. No runtime raster behavior is claimed.
- PRA-07 will implement ME-05 governed raster presentation; then `mixed-vector-raster-25k` must be re-run with real Field Package content and the baseline updated before mixed raster rendering coverage is claimed.

## 10. Cache architecture and invalidation

### 10.1 V1 layers

| Layer | V1 implementation | Key core fields | Notes |
|---|---|---|---|
| Projected Geometry Cache | **Not required** (Map Space coordinates already presentation-ready); no-op boundary retained | SpatialReference/MapSpace identity | No projection work invented |
| Simplified Geometry Cache | **No-op identity** in first implementation; hook defined behind `ISimplifiedGeometryProvider` | Source content fingerprint + simplification algorithm version | Lossy simplification deferred |
| Fragment Cache | Implement `FragmentCache` for immutable fragments | source ItemId + ContentFingerprint + MapSpace/partition scheme version + chunk address + clip algorithm version + LOD level/representation version + fragment ordinal | style-independent; immutable values |
| Chunk Scene Cache | Implement `ChunkSceneCache` for composed immutable chunk products | source ContentIdentity + partition scheme version + chunk address + LOD policy/representation version + style/rule revision | excludes viewport position/generation/DPI for cross-viewport reuse |
| Raster Display Cache | **Deferred to PRA-07** | Field Revision fingerprint + tile address + display/sampling policy (schema reserved only) | Option A stand-in only |
| Label Layout/Shaped/Raster Caches | Existing PRA-04 bounded caches unchanged | existing PRA-04 keys | No per-chunk label cache |
| Symbol/Font Resource Cache | Existing PRA-04 pinned fonts; no new symbol resource cache in V1 | existing font identity | No new resource infrastructure |

### 10.2 Boundedness and lifetimes

- Every cache is an explicit LRU with injectable `(maxEntries, maxLogicalBytes)` caps; accounting includes retained immutable geometry arrays/items/fragments and cached metadata. Caps are **not** frozen here; taskbook tests use small injected caps to prove behavior; P05-07 measures realistic caps before a decision record.
- Entries are immutable; eviction removes cache references only. Published snapshots keep their own strong references to used chunk/fragment products, so eviction never mutates or invalidates a published frame; managed objects are released when both cache and snapshots release them (no native/GPU resources in V1 chunk cache).
- Cache instances are owned by a viewport/engine lifetime and disposed with it; eviction and clear are deterministic; repeated pan/zoom across the map must retain bounded entries/bytes and never grow unbounded.
- Cache keys exclude viewport identity/position/generation and DPI, proving compatibility across pans for identical source content/partition/LOD/style versions.

### 10.3 Invalidation rules

Keys are content/version based, so correctness is automatic; prepared request generation handles frame freshness. Required matrix:

| Change | Effect |
|---|---|
| Add/delete/move/resize feature | Source content revision/fingerprint changes → old/new affected chunk keys miss; invalidate old+new conservative bounds/intersecting chunks; index entries recomputed in new source snapshot |
| Geometry component edit | Same as above for component old+new bounds expanded by visual footprint |
| Style/rule revision change | Chunk scene products using style/rule revision miss; geometry fragments (style-independent) remain reusable |
| Layer visibility/order | Chunk scene composition/order keys miss; fragments/geometry reusable |
| Projection/MapSpace change | SpatialReference/MapSpace identity in keys invalidates all projected/chunk/fragment products |
| Partition scheme change | Partition id/version in keys invalidates chunk membership/fragments/chunk caches |
| LOD policy change | LOD policy version in keys invalidates simplified/chunk products + `LodScaleState` reset; source item caches reusable |
| Pan | Visible chunk set changes; compatible cached chunks reused; static source caches untouched |
| Zoom | New LOD selection/scale bucket; LOD-dependent products differ; unrelated source caches reused |
| Selection/hover / edit preview / animation | Separate Overlay/Edit/Dynamic scopes; static chunk cache untouched |
| Field Revision change | PRA-07 scope; reserved context field must invalidate dependent raster products only, unrelated vector chunks remain reusable |

## 11. Consistency, asynchronous preparation and failure diagnostics

- **Request capture**: `MapViewportBinding` captures viewport request values (logical width/height, CameraX/Y, Zoom, RenderScaling for margins only, ViewportGeneration) into an immutable renderer-neutral preparation request; desktop frame rendering continues to use captured `ViewportFrameInput`.
- **Preparation**: `ChunkPreparationCoordinator` evaluates visible chunks/LOD (pure selection), computes/caches reusable products, schedules missing chunk builds on background work (simple bounded worker, no general-purpose job scheduler); all work uses one immutable source snapshot + policy versions.
- **Freshness**: workers never publish directly. Results carry `(PresentationContext, ContentIdentity, ViewportGeneration, Partition/LOD/policy version, request id)`; coordinator/publisher validates against current desired state + generation and completeness before atomically publishing a new `SceneSnapshot` with `PreparedSceneContent`. Stale/cancelled results discarded; viewport close invalidates generation so late work cannot resurrect it; only one immutable snapshot per frame; never mix contexts in one frame.
- **Failure**: failed/cancelled/incomplete candidate leaves previous complete snapshot visible; report category diagnostics; do not show partial chunks or fallback silently to a different context. Initial load may display legacy full snapshot (same context/identity) while chunk preparation runs, then replace atomically; never combine legacy layers and prepared fragments in one frame.
- **Diagnostics** (additive, non-identity): selected LOD/policy version/scale, visible chunk count/addresses count, cache hit/miss/evict counts, fragment count/distribution, Large Feature query count/prep ms, chunk prep/publish latency, stale discards, failure category (`InvalidPartitionGeometry`, `FragmentGenerationFailed`, `MissingSource`, `LargeFeaturePreparationFailed`, `StaleResultDiscarded`, `CacheEntryEvicted`, `PolicyVersionReset`, etc.).
- **Windows-only**: no macOS claims; existing Windows-only platform scope applies.

## 12. Parameters, benchmark sweep and decision record

- This design freezes **no** numeric chunk width/height/origin, alternative grid sizes, Large Feature threshold, LOD thresholds/hysteresis, simplification tolerances, cache caps or frame targets.
- P05-07 executes `Pra05BaselineHarnessTests` (extended for chunk/LOD/cache metrics) on the full fixture catalog, including 100k→300k→500k count sweep, dense urban, long corridors, large polygons, multilingual labels, mixed stand-in, and authored dense-city after P05-00 materialization. Measurements follow contract §12.3 and fixture plan record format, adding chunk/fragment/cache/LOD columns.
- A separate **PRA-05 Benchmark Decision Record** must document measured trade-offs and selected values before any default numeric values ship; until then app configuration uses identity full-detail policy and injected configs (tests only).
- Performance-correctness order is mandatory: correctness gates (§13/taskbook) pass before tuning; CI asserts correctness/invariants only, not timing budgets; timing measurements are diagnostic evidence.

## 13. Mandatory design/acceptance gates summary

Implementation is blocked until design acceptance and explicit product-owner authorization. After authorization, the mandatory tests in `PRA-05-DESIGN-01-TASKBOOK-v0.1.md` §4 cover: deterministic partition/address/boundaries; deterministic LOD/hysteresis/policy invalidation; fragment identity/determinism; seam pixel-equivalence/no duplication; Large Feature bounded path; bounded cache/eviction/invalidation/lifetimes; snapshot atomic publication/stale rejection/viewport close; labels global/no per-chunk emission; renderer draw purity; fixture-based benchmark metadata; authored dense-city materialization; real-window/manual smoke on Windows.

## 14. Open items carried forward

1. Label scale suppression/declutter: deliberately **not** introduced in PRA-05; separate label policy decision if needed after measurements.
2. Lossy geometry simplification/topology-aware shared boundaries: deferred; V1 identity simplification; future versioned extension.
3. Authored dense-city `.wvproject` materialization harness: P05-00 prerequisite in taskbook.
4. V1 object-type stand-ins (building=`landmass`, road=`river`): accepted for fixtures in this packet; formal building/road Domain types remain a separate product/architecture decision.
5. Real Field raster presentation: PRA-07 follow-up (Option A decision); mixed fixture stand-in only.
6. macOS parity: waived for V1 (Windows-only), not reported as PASS.
7. Review classification: under the single-maintainer waiver, maintainer self-review is recorded as `COMMENTED`, not independent approval; design acceptance and implementation authorization belong to the product owner.