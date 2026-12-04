# PRA-03 — Projection, Spatial Index and Geometry Interaction Implementation Taskbook V0.1

- Date: 2026-12-04
- Status: **DRAFT FOR INDEPENDENT TASKBOOK REVIEW — NOT YET AUTHORIZED FOR PRODUCTION IMPLEMENTATION**
- Repository: https://github.com/luqizheng/worldview
- Source baseline: `master` merge commit `3c4720820657ab735fd5561efb6a68896178ec68` (WP-40-B1 I7 / PR #86)
- Governing plan: root `plan.md`, especially §§2, 7, 8, 9, 10.46
- Execution model: Windows-only before V1.0; local-first single-machine desktop; one work package at a time
- Depends on: PRA-01 immutable SceneSnapshot; PRA-02/WP-30C viewport lifecycle and camera transform; WP-40-B1 I1–I7 real content projection and rendering; DESIGN-EXTENT r10; DESIGN-SCENE r14; Spatial Reference Ownership V1

---

## 1. Objective

Add the minimum correct spatial-presentation capability needed to make the real map renderer interactive and avoid unnecessary work as maps grow:

1. explicit coordinate-space boundaries and a replaceable projection adapter;
2. snapshot-scoped spatial querying and viewport culling;
3. deterministic geometry hit testing and snap proposals.

PRA-03 is a presentation capability. It does not create a second geometry authority and does not write formal map data. All accepted edits remain Application/Core Domain operations.

## 2. Source-backed baseline audit

The following facts were verified against the integrated master tree at the source baseline above:

| Area | Existing implementation | Consequence |
|---|---|---|
| Projection identity | `WorldView.Presentation.Identity.ProjectionDefinition` has `NotConfigured` and a reserved `Configured(id, version)` state | Identity state exists; no executable projection implementation or configured CRS authority is implied |
| Camera transform | `WorldView.Desktop.Rendering.ViewportTransform` maps map/world coordinates to Avalonia logical pixels; supports inverse, pan and pointer-anchored zoom | Reuse it. Do not duplicate camera math or mislabel camera transforms as map projections |
| Scene coordinates | `ScenePoint` stores binary64 map-space coordinates; `SceneBounds` is immutable and supports construction, union and conservative expansion | Reuse these primitives; add explicit coordinate types at subsystem boundaries where required |
| Scene geometry | `SceneContentItem` exposes immutable `GeometryBounds` and `RenderBounds`; Point, Line and Polygon items expose typed geometry | These are the index inputs and narrow-phase geometry sources |
| Snapshot | `SceneSnapshot` owns immutable layers/items, SCID identity and union bounds | Any derived index must be immutable/disposable and scoped to this exact snapshot identity |
| Renderer | `MapSceneRenderer` traverses the full formal content collection and draws Polygon → Line → Point | Add conservative culling only after indexed-vs-reference pixel equivalence tests |
| Viewport lifecycle | `MapViewportBinding` owns frame capture, camera and existing per-viewport runtime lifecycle | Integrate queries through this owner; do not introduce a second coordinator |
| Existing interaction contract | `world-view-spatial-presentation-and-geometry-interaction-contract-v0.1.md` defines typed coordinate spaces, two-stage query, logical-pixel tolerances, deterministic ranking and proposal-only snapping | Use as a baseline; resolve stale/underspecified details before freezing implementation decisions |

### 2.1 Important semantic distinction

`ProjectionDefinition.NotConfigured` means there is no authoritative configured projection definition. The current Spatial Reference baseline is Local Cartesian / XY / `world-unit`. The current camera transform is a local map-plane-to-screen transform. These are not interchangeable concepts.

PRA-03 must not:
- invent EPSG identifiers or a geographic CRS;
- silently treat longitude/latitude as Cartesian metres;
- create a fake `Configured` projection identity;
- claim general CRS transformation support without an authoritative definition and explicit validity/unit/wrap semantics.

The first implementation may use an explicit Local Cartesian identity mapping where the source semantics permit it. Other projection definitions remain unsupported and fail closed.

## 3. Product and architecture decisions

The following constraints are binding for this taskbook:

1. Core Domain remains the sole authority for formal geometry, topology, identity and edits.
2. Presentation owns disposable spatial indexes, query results, hit candidates and snap proposals.
3. The renderer consumes the same immutable SceneSnapshot contract; it does not query Domain, SQLite, AssetStore or files.
4. A spatial index is derived from one exact SceneSnapshot and cannot be reused across another snapshot unless a future explicit identity-safe cache design is separately reviewed.
5. Query results carry the snapshot/content identity and viewport generation needed to reject stale interaction results.
6. Broad phase is conservative: it may return false positives but must not omit any true hit or visible item.
7. Narrow phase evaluates actual Point/Line/Polygon geometry. Bounds alone are never reported as an exact hit.
8. Interaction tolerance is expressed in Avalonia logical pixels, not persisted world units. Conversion must use the captured transform.
9. Snapping returns a typed proposal with candidate identity, target location, distance and reason/policy. It does not alter geometry, create shared topology or merge object identities.
10. Candidate ordering and tie-breaking are deterministic for the same snapshot, transform, pointer and policy.
11. Use small in-process lifecycle mechanisms only. No generalized scheduler, event bus, worker pool, distributed lock or multi-user concurrency.
12. Windows Debug and Release are the mandatory pre-V1.0 build/test gates. macOS remains deferred until after V1.0.

## 4. Scope

### Included

- Source audit of the integrated code and tests, with exact paths and line-level evidence.
- Coordinate-space type inventory and transform ownership.
- Projection adapter contract and explicit Local Cartesian behavior only where authoritative.
- Immutable snapshot-scoped spatial index.
- Broad-phase query by map-space bounds and viewport region.
- Conservative viewport culling integrated with the real SceneSnapshot renderer.
- Narrow-phase hit tests for the currently integrated Point, Line and Polygon scene items.
- Stable hit candidate ordering and logical-pixel tolerance behavior.
- Snap candidate/proposal generation for currently supported geometry primitives.
- Freshness checks against snapshot/content identity and viewport generation.
- Deterministic fixtures, correctness oracle tests, pixel-equivalence tests and representative performance measurements.
- Windows Debug/Release CI and independent technical review.

### Explicitly excluded

- Formal geometry editing, Domain commands, undo/redo or persistence changes.
- Creating or mutating topology, shared boundaries or object identity through snapping.
- Bézier/curve geometry implementation unless the integrated Domain/Scene model already contains a supported curve type; do not flatten or invent one.
- Labels, text shaping, glyph placement, decorations or style editor.
- LOD, batching, tile/raster/terrain rendering and cache frameworks (PRA-04/PRA-05 or later).
- New database tables, schema migrations, serialized project-format changes.
- A general GIS/CRS catalogue or speculative external GIS framework.
- macOS implementation, CI, testing or acceptance before V1.0.

## 5. Sequential implementation gates

### G0 — Baseline source audit (required before implementation)

Re-fetch current master and record its exact SHA. Inspect:
- Presentation project structure and dependency direction;
- `SceneSnapshot`, `SceneContentItem`, all Point/Line/Polygon geometry accessors and bounds;
- `ViewportTransform`, `ViewportFrameInput`, `MapViewportBinding`, `MapViewportControl`;
- `MapSceneRenderer` and its CPU pixel tests;
- Spatial Reference and precision-profile semantics;
- existing Domain geometry validators and ME-05/ME-06/ME-08 interaction contracts.

Deliver a gap matrix that distinguishes implemented behavior, contract-only behavior, obsolete recommendations and genuine missing capabilities. Do not infer missing behavior from old audit reports without checking current source.

### G1 — Coordinate pipeline and projection boundary

Define explicit types or equally strong compile-time boundaries for:
- authoritative Domain coordinates with their declared Spatial Reference;
- map/presentation coordinates;
- viewport logical pixels;
- device pixels.

Requirements:
- Keep camera transform and projection transform separate.
- Reuse `ViewportTransform` for pan/zoom and inverse camera mapping.
- Define forward/inverse projection contracts, validity result, units and failure semantics.
- Implement only the current Local Cartesian mapping that is justified by the authoritative Spatial Reference.
- Preserve exact binary64 values through map-to-logical conversion; narrow only at the renderer/device boundary.
- Reject non-finite values, invalid domains and overflow deterministically.
- Round-trip tests must include large coordinates, small deltas, negative coordinates, viewport resize, non-unit render scaling and boundary values.

Gate: no consumer may implement its own projection math; all conversion paths use the single approved adapter.

### G2 — Snapshot-scoped broad-phase index and viewport culling

Build a derived index from immutable `SceneSnapshot` content:
- index entries reference stable SceneItem identity and use conservative `RenderBounds`;
- query order is deterministic and independent of hash/dictionary iteration;
- empty bounds and empty scenes are handled explicitly;
- index lifetime is tied to its source snapshot/content identity;
- no formal geometry or snapshot mutation is permitted.

Algorithm choice:
- First implement a simple deterministic baseline and measure representative datasets.
- Compare a linear-scan oracle with candidate index options using 1k, 10k and 100k synthetic items plus authored dense-map fixtures.
- Choose the simplest structure that meets measured query/build/memory targets. A packed immutable R-tree or sorted interval structure may be evaluated; do not choose one merely because it is familiar.
- Avoid adding third-party packages unless measurements demonstrate a material benefit and the dependency is reviewed.

Viewport query:
- derive the visible map-space region from the captured camera/viewport transform;
- include render margins and conservative numeric expansion;
- return every item whose RenderBounds can affect the viewport;
- preserve the existing draw-layer and geometry ordering after filtering.

Gate: indexed candidate sets are a superset of the exact visible/hit set; renderer pixels match the uncullled reference renderer for identical frames.

### G3 — Narrow-phase hit testing

Implement geometry-specific screen-space tests for:
- Point: marker fill/stroke footprint and logical-pixel tolerance;
- Line: each segment, nearest point and stroke footprint;
- Polygon: fill containment with ring/hole semantics plus boundary stroke distance.

Requirements:
- use the captured immutable snapshot and camera transform;
- measure interaction tolerance in logical pixels;
- distinguish exact hit from near-hit candidate;
- define behavior on boundaries, vertices, holes, overlapping items and degenerate/near-degenerate segments;
- return stable typed results with source object/component identity and snapshot identity;
- use deterministic tie-break rules (distance, geometry priority/policy, stable item identity) and document the exact order.

Gate: compare narrow-phase results with independent analytic fixtures and a simple test oracle; no hit result may be based solely on AABB overlap.

### G4 — Snap proposals

Provide proposal-only snapping for currently supported geometry:
- nearest eligible Point position;
- nearest eligible Line segment point;
- Polygon vertices/boundaries only if the contract and user interaction policy explicitly admit them.

Each proposal includes candidate identity, snapped coordinate, logical-pixel distance, snap kind and policy/version. If no candidate falls within tolerance, return no proposal.

Do not:
- alter source geometry;
- create topology;
- merge objects or components;
- persist a preview;
- bypass Application/Domain validation.

Gate: deterministic candidate selection under ties and overlap; stale proposals are rejected after snapshot or viewport generation changes.

### G5 — Renderer and viewport integration

Integrate broad-phase culling into the real renderer only after G2 correctness:
- keep one captured SceneSnapshot per frame;
- keep frame inputs immutable;
- culling must not change draw order or style semantics;
- do not create one Avalonia control per map item;
- no database, Domain or file access in draw callbacks;
- preserve existing Demo fixture as an isolated diagnostic path.

Gate: CPU pixel output of indexed and uncullled reference paths is identical across boundary/overlap fixtures; empty viewport and extreme camera cases are safe.

## 6. Required test matrix

| Area | Required evidence |
|---|---|
| Coordinate spaces | compile-time separation; forward/inverse round trip; invalid projection fail-closed |
| Numeric safety | NaN/infinity/overflow; very large and very small coordinates; exact edge boundaries |
| Bounds | empty, point-sized, touching, containment, expanded render margins |
| Index correctness | deterministic build/query; indexed results vs linear oracle; no false negatives |
| Viewport culling | camera pan/zoom/resize/DPI; viewport edge and antialiasing margin cases |
| Hit testing | Point/Line/Polygon, holes, vertices, overlapping geometry, logical-pixel tolerance at several zooms |
| Snapping | nearest point/segment, tie-break, tolerance boundary, no-candidate, stale snapshot |
| Freshness | snapshot/content identity change; viewport generation change; close/cancel behavior |
| Rendering | indexed vs uncullled pixel equivalence and unchanged draw order |
| Performance | index build/query/memory at 1k/10k/100k plus authored dense fixture; record hardware/runtime/configuration |

Tests must use deterministic gates and fixtures; do not use timing sleeps. Performance tests are measurements, not brittle pass/fail microbenchmarks unless a stable budget is justified by evidence.

## 7. Risks and decision gates

- **Projection overreach:** current data is Local Cartesian. Keep a narrow adapter and avoid fake geodetic support.
- **Index premature optimization:** benchmark before selecting a complex structure; maintain a linear oracle.
- **Render/hit bound mismatch:** use RenderBounds for broad phase and exact geometry/style footprints for narrow phase.
- **Coordinate precision loss:** preserve binary64 until device conversion; test large-coordinate/small-delta cases.
- **Stale interaction:** bind results to exact snapshot/content identity and viewport generation.
- **False topology assumptions:** snap is only a proposal; Core Domain remains authority.
- **Overlapping geometry ambiguity:** define stable ranking and explainable hit results.

## 8. Required delivery report

- Baseline SHA and final HEAD SHA.
- Branch and PR.
- Source-audit evidence and updated gap matrix.
- Coordinate/projection decisions and supported semantics.
- Index algorithm, benchmark data and correctness oracle results.
- Hit-test and snap proposal semantics.
- Files changed and dependency direction.
- Exact Windows Debug/Release commands and results.
- Exact-head GitHub CI run.
- Independent review report and finding closure.
- Explicit deferred capabilities and deviations.

## 9. Admission and implementation rule

This taskbook is a draft for independent review. Do not begin production implementation, create schema changes, or expand scope until:
1. G0 source audit is complete against the latest master;
2. this taskbook is independently reviewed and accepted;
3. algorithm and projection decisions are grounded in current source and representative fixtures.

The work package must then execute serially: G1 → G2 → G3 → G4 → G5, with review/verification gates between stages. Do not parallelize work packages.
