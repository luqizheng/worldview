# PRA-03 — Projection, Spatial Index and Geometry Interaction Implementation Taskbook V0.4

- Date: 2026-12-04
- Status: **P2-CLOSURE TASKBOOK — G0 APPROVED_WITH_FOLLOW_UP; G1 NO-GO**
- Supersedes: V0.3, V0.2 and V0.1
- Review basis: PRA-03 G0 Independent Source Review R1, PR #92, verdict APPROVED_WITH_FOLLOW_UP. R1-P2-01 and R1-P2-02 remain mandatory blockers before G1.
- Review basis: R1 findings F1–F8 were reverified and closed by independent R2 review of V0.2 at exact HEAD `f255a4ab21a9f9216d5bf9da80f90d7b06abe0e1`; report: `docs/map-engine/PRA-03-INDEPENDENT-TASKBOOK-REVIEW-R2.md` on branch `review/pra-03-taskbook-r2`, report commit `62d461f2aa2cab6012667ca52934d7f6c6409b51`. R2 verdict: `APPROVED_WITH_FOLLOW_UP`, no P0/P1/P2; five P3 wording/documentation follow-ups N1–N5 are dispositioned in this version.
- Repository: https://github.com/luqizheng/worldview
- Source baseline: `master` merge commit `3c4720820657ab735fd5561efb6a68896178ec68` (WP-40-B1 I7 / PR #86)
- Governing plan: root `plan.md`, especially §§2, 7, 8, 9, 10.49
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

**Identity-mapping admission predicate (binding; two branches only):** the actual ProjectId and MapId must be supplied by the authoritative context, the bound definition must have `definition.ProjectId == actualProjectId`, and the Map's authoritative Spatial Reference binding must resolve to that exact definition identity. The record's own fingerprint must validate. Common frame requirements for both branches are LocalCartesian, `world-unit`, XY, Dimension=2, WrapBehavior=None, null vertical reference, canonical valid-domain and map-local definition parameters. No custom/non-canonical definition is admitted merely because it shares these frame values.

**Branch A — bare canonical default:** require the complete Domain factory shape: canonical `local-cartesian-2d-world-unit-{mapId:N}` ID, DefinitionVersion=1, PrecisionProfile=null, canonical empty measurement capabilities, exact built-in provenance, and fingerprint equality with `CreateDefaultLocalCartesian(actualProjectId, actualMapId, actualCreatedAtUtcMs)`. `ValidateDefaultLocalCartesian` must enforce this full canonical comparison, not merely self-fingerprint and selected fields. Project binding remains an explicit caller check if the helper signature does not accept ProjectId.

**Branch B — Profile Adoption descendant:** require PrecisionProfile!=null, DefinitionVersion>=2, canonical empty measurement capabilities, preserved common frame semantics, and exact ID `adopted-profile-{mapId:N}-v{version}-{digest16}`. Recompute digest16 as the first 16 lowercase hexadecimal characters of SHA-256 over the exact stored ProvenanceJson using the Domain canonical encoding. Parse ProvenanceJson and require schema `profile-adoption/v1` and `source.mapId` equal to the current MapId in lowercase GUID “D” format. Reject malformed/foreign schema, wrong MapId/version/digest, changed capabilities or frame semantics. This is structural/integrity verification of the persisted adoption shape, not a secret-key signature.

All other records fail closed. `ProjectionDefinition.NotConfigured` remains `NotConfigured`: the identity adapter implements already-authoritative local coordinate semantics and MUST NOT mint or synthesize `Configured(id, version)`. No guessed fallback is permitted.

## 3. Product and architecture decisions

The following constraints are binding for this taskbook:

1. Core Domain remains the sole authority for formal geometry, topology, identity and edits.
2. Presentation owns disposable spatial indexes, query results, hit candidates and snap proposals.
3. The renderer consumes the same immutable SceneSnapshot contract; it does not query Domain, SQLite, AssetStore or files.
4. A spatial index is derived from one exact SceneSnapshot and cannot be reused across another snapshot unless a future explicit identity-safe cache design is separately reviewed. G0 must inspect the actual snapshot contract and bind to its authoritative content identity. If the contract exposes a distinct content-version member, use the exact identity/version tuple. If it exposes only one immutable SCID identity, bind to that exact SCID and document the absence of a separate content-version member; do not invent one. In particular, `SceneSnapshot.SnapshotVersion` is a publisher-lifecycle counter, not a content version: it MUST NOT be substituted as a second content-identity tuple member.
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
- Curve geometry is **explicitly deferred for PRA-03 V1**, even though Domain vocabulary includes `curve` / `cubic_bezier`. The current Scene projection path does not support curve content (G0 must re-verify the current projector and record exact evidence). PRA-03 therefore handles only the integrated Point, Line and Polygon SceneContentItem families. Do not flatten curves, approximate them as lines, or silently omit them from a claimed supported interaction path. Curve projection, conservative bounds, rendering, hit testing and snapping require a separately scoped and reviewed work package.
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
- `SceneSnapshot.SnapshotVersion` semantics; explicitly distinguish publisher-lifecycle counters from content identity/version;
- the `ScenePolygonRings` source comment and `MapSceneRenderer` fill rule; record the stale comment discrepancy and schedule a separate documentation-only correction before G3 implementation;
- `SpatialReferenceDefinition.CreateDefaultLocalCartesian` and `ValidateDefaultLocalCartesian`, including canonical id/fingerprint and dimension rules;
- `ViewportTransform`, `ViewportFrameInput`, `MapViewportBinding`, `MapViewportControl`; record exact camera support (pan + uniform zoom, axis-aligned in the current baseline; no non-uniform scale or rotation unless source has changed);
- `MapSceneRenderer` and its CPU pixel tests;
- Spatial Reference and precision-profile semantics;
- existing Domain geometry validators and ME-05/ME-06/ME-08 interaction contracts.

Deliver a gap matrix that distinguishes implemented behavior, contract-only behavior, obsolete recommendations and genuine missing capabilities. Do not infer missing behavior from old audit reports without checking current source.

### G1 — Coordinate pipeline and projection boundary

Define distinct, non-interchangeable coordinate types at compile time for:
- authoritative Domain coordinates with their declared Spatial Reference;
- map/presentation coordinates;
- viewport logical pixels;
- device pixels.

Requirements:
- Keep camera transform and projection transform separate.
- Reuse `ViewportTransform` for pan/zoom and inverse camera mapping.
- Define forward/inverse projection contracts, validity result, units and failure semantics.
- Implement identity mapping only when the authoritative Spatial Reference satisfies exactly one of the two branches in §2.1: (A) the complete bare canonical default, or (B) a structurally verified Profile Adoption descendant. Enforce ProjectId and authoritative Map binding, the common 2D Local Cartesian frame, and each branch's version/metadata/fingerprint or adopted-ID/provenance/schema/digest requirements. All other, custom/non-canonical, malformed or unresolved definitions fail closed. This adapter does not change `ProjectionDefinition.NotConfigured` and does not create a Configured identity.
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
- G0 must record the actual camera capability from `ViewportTransform`. The current source baseline supports pan + uniform zoom with an axis-aligned transform; it has no non-uniform scale or rotation. If the current transform still lacks rotation, explicitly assert/reject any non-zero rotation input rather than pretending an axis-aligned inverse is rotation-safe. If rotation is added in a future reviewed change, derive the conservative map-space query from all inverse-transformed viewport corners (and expand for render margin); never use only two opposite corners under rotation.
- derive the visible map-space region from the captured camera/viewport transform;
- include render margins and conservative numeric expansion;
- return every item whose RenderBounds can affect the viewport;
- preserve the existing draw-layer and geometry ordering after filtering.

Gate: indexed candidate sets are a superset of the exact visible/hit set; renderer pixels match the uncullled reference renderer for identical frames.

### G3 — Narrow-phase hit testing

**Polygon fill truth:** hit testing MUST reproduce the renderer's actual fill rule, which is EvenOdd (`MapSceneRenderer` currently uses EvenOdd). Do not substitute a ring-index interpretation such as “ring 0 is shell and every later ring is a hole” when it differs from EvenOdd parity. Nested rings therefore alternate filled/unfilled regions by parity (including island–lake–land nesting). Boundary stroke distance is evaluated separately from fill containment. G0 must re-verify the renderer's current fill rule; if it changes, the hit-test contract and pixel/analytic fixtures must change in the same reviewed slice.

Implement geometry-specific screen-space tests for:
- Point: marker fill/stroke footprint and logical-pixel tolerance;
- Line: each segment, nearest point and stroke footprint;
- Polygon: fill containment with EvenOdd parity semantics (nested rings alternate filled/unfilled regions by parity) plus separately evaluated boundary stroke distance.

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

V0.4 is the current predicate/taskbook specification following the fresh G0 audit and independent R1 review. G0 report acceptance is satisfied, but this does **not** admit G1. Do not begin G1 production implementation, schema changes or scope expansion until:
1. R1-P2-01 is implemented: the Domain canonical-default validator proves the complete bare built-in record and has the required negative tests;
2. R1-P2-02 is implemented: the G1 admission predicate supports exactly Branch A and Branch B in §2.1, with the required positive/negative tests;
3. both findings are independently reviewed and explicitly closed against the exact implementation/test HEAD;
4. V0.4 is integrated into master.

Until then, G1 is **NO-GO**. Once these gates are satisfied, execute G1 → G2 → G3 → G4 → G5 serially, with review/verification gates between stages. Do not parallelize work packages.

### Independent review follow-up closure (V0.3)

The independent V0.1 review returned `APPROVED_WITH_FOLLOW_UP` with no P0/P1 and three P2 findings plus five P3 findings. V0.2 dispositions:

- **F1 / P2 — curves:** explicitly deferred from PRA-03 V1 because Domain vocabulary support is not equivalent to Scene projection/render support. Current Scene projector rejection must be reconfirmed in G0; no curve flattening or false claim of support.
- **F2 / P2 — identity mapping:** replaced the ambiguous “source semantics permit it” language with one machine-checkable authoritative-reference predicate in §2.1 and G1. `NotConfigured` remains unchanged and no fake `Configured` identity is minted.
- **F3 / P2 — polygon fill:** hit-test fill semantics are bound to the renderer's EvenOdd rule; nested-ring fixtures are mandatory.
- **F4 / P3 — snapshot key:** closed by R2. V0.3 clarifies that `SnapshotVersion` is a publisher-lifecycle counter, not content version; G0 must use exact SCID/content identity and only a real content-version member if the contract exposes one.
- **F5 / P3 — camera rotation:** closed by R2. G0 must record the actual capability precisely: current baseline is pan + uniform zoom, axis-aligned, with no non-uniform scale or rotation; future rotation requires all inverse viewport corners.
- **F6 / P3 — index build context:** build from an immutable captured snapshot on the existing in-process lifecycle; no new worker infrastructure. G0 must identify the actual calling/thread-affinity boundary and document it.
- **F7 / P3 — contract references:** G0 must cite exact ME-05, ME-06 and ME-08 document paths/revisions and distinguish normative requirements from recommendations.
- **F8 / P3 — compile-time boundary wording:** closed by R2. G1 now requires distinct, compile-time non-interchangeable coordinate types, aligned with plan.md; no weaker alternative is admitted.

### R2 follow-up findings N1–N5 disposition

- **N1 / P3 — snapshot version naming:** closed in §§3.4/G0. `SnapshotVersion` is explicitly a publisher-lifecycle counter and MUST NOT be used as content version. The exact SCID/content identity is authoritative; no synthetic second version is permitted.
- **N2 / P3 — polygon terminology:** closed in G3. The implementation bullet now states EvenOdd parity explicitly; ring-index shell/hole interpretation is forbidden when it differs from renderer behavior.
- **N3 / P3 — stale `ScenePolygonRings` comment:** G0 MUST record the exact source comment and renderer fill-rule evidence, then correct the stale source documentation in a separate documentation-only reviewed change before G3 implementation. This is a comment/documentation correction only; no geometry behavior change is authorized by this disposition.
- **N4 / P3 — canonical built-in identity predicate:** closed in §§2.1/G1. Admission is tied to the Domain canonical 2D Local Cartesian default creation/validation rule, including canonical map-bound identity and Dimension=2, not merely four matching semantic values.
- **N5 / P3 — camera capability wording:** closed in G2. G0 records the current exact capability as pan + uniform zoom, axis-aligned, without non-uniform scale or rotation.

R2 report editorial erratum: the report's overview says "Four new P3-level ... (N1–N4)" but the detailed findings and verdict contain five findings (N1–N5). This is a count/label typo only; the five detailed findings are all dispositioned above and the R2 verdict is unchanged. The report itself is retained unchanged to preserve reviewer-authored evidence.

R2 found F1–F8 closed and returned `APPROVED_WITH_FOLLOW_UP`, with no P0/P1/P2. This V0.3 revision incorporates the five non-blocking P3 follow-ups. The work package must execute serially: G1 → G2 → G3 → G4 → G5, with review/verification gates between stages. G0 remains mandatory against then-current master before G1 begins.


## V0.4 P2 closure amendment — 2026-12-04

V0.4 incorporates independent G0 R1 findings R1-P2-01 and R1-P2-02. The prior single-branch “canonical default only” wording is superseded by the exact two-branch admission predicate in §2.1: (A) bare canonical default; or (B) structurally verified Profile Adoption descendant. It also makes ProjectId and Map binding explicit and distinguishes a self-consistent fingerprint from canonical identity.

Before G1, the implementation of the Domain canonical-default validator and the G1 admission predicate must satisfy the Branch A / Branch B negative-test matrix in the G0 audit-author addendum. The digest is an integrity linkage, not a signature. `ProjectionDefinition.NotConfigured` semantics remain unchanged. No production implementation is authorized by this documentation amendment; G1 remains NO-GO pending independent closure review of both P2 findings.
