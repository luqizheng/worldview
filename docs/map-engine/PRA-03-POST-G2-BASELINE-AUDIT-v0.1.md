# PRA-03 Post-G2 Source Baseline Audit V0.1

- Date: 2026-12-09
- Task: `WP-PRA03-POST-G2-BASELINE` (route item 1 of `docs/map-engine/PRA-03-G3-G5-ROUTE-REVIEW-v0.1.md` §3)
- Authority: `plan.md` (§10.76/§10.77); PRA-03 Taskbook V0.5; G3–G5 Route Review V0.1
- Gate context: **G2 = APPROVED / ACCEPTED / INTEGRATED** (`plan.md §10.76`); **G3/G4/G5 remain NOT AUTHORIZED**. This audit authorizes no implementation beyond the two explicitly scoped documentation corrections it records.

## A. Repository Baseline

| Item | Value |
|---|---|
| `master` HEAD at audit | `65317d75ca181b1499876af028b43f9c097c8ba2` ("docs(pra-03): define G3-G5 route and dependency gates") |
| PR #123 (route review) | MERGED 2026-12-09T03:51:24Z; merge commit = the master HEAD above |
| G2 final accepted candidate | `66f5e1919d63798e9ae6f80b15f31711c61c4beb`, integrated by merge commits `0aff7e62d840f8de71761cc59b64ed127bde92ad` (PR #119) and `97ef1689bb825d4573fb9be1d94456b460fba04a` (PR #120) — both contained in current master |
| Master CI at HEAD | run on `65317d75`: `.NET CI` success (Debug + Release) |
| Open PRs at audit time | none (`gh pr list --state open` returned empty) |
| Audit branch | `docs/pra-03-post-g2-baseline-audit`, created from `origin/master` @ `65317d75` |
| Working tree at baseline | no tracked modifications; pre-existing untracked local scratch/log files only (`.artifacts/`, `crash-stderr.log`, `desktop-*.log`, `docs/map-engine/DESIGN-EXTENT-DECISIONS-01-DELIVERY.md`, `docs/map-engine/research/`, `scratch/` — none referenced by this audit) |
| Audit time | 2026-12-09 |

Source state inference rule honored: every statement below was verified against the current checkout; none is inferred from the G2 reports.

## B. Source Inventory

### B.1 G2 Spatial Index (Presentation)

| File | Contents |
|---|---|
| `WorldView/src/WorldView.Presentation/Scene/SnapshotSpatialIndex.cs` | `SnapshotSpatialIndexEntry` (public sealed, ctor :15–21; Item/ItemId/ContentFingerprint/RenderBounds :24–33); `SnapshotSpatialIndex` (public sealed :55; ctor :61–69; `GetEligibleEntries` :82–86; `BuildEligibleEntries` :89–110 — MapGeometry layer filter :94 ordinal, `is not SceneContentItem` :98, empty-RenderBounds filter :101–102, ItemId ordinal sort :108; `ContentIdentity` :113; `Count` :116; `Entries` :119; `Query` :126–141 inclusive AABB linear scan, empty-bounds guard :129–130; `QueryAll` :147–151; `ValidateBinding` :153–163 — `ReferenceEquals` first :157, ContentIdentity second :160) |
| `WorldView/src/WorldView.Presentation/Scene/SceneContentModel.cs` | `SceneBounds.Overlaps` :91–99 (inclusive closed-interval, Empty never overlaps) — the only overlap-semantics entry point |
| `WorldView/src/WorldView.Desktop/Rendering/ViewportQueryRegion.cs` | internal helper: `TryComputeVisibleMapBounds` :34–116 (frame-field validation :38–47; `Zoom × RenderScaling` product check :50–52; AA guard ε = 1/(Zoom×RenderScaling) :55–57; transform built from frame :59–62; four-corner `ScreenToWorld` :66–102; `Expand` :104–112); `SelectVisibleCandidates` :129–148 (null snapshot → empty :132–134; bound-index normal path :136–143; missing/mismatched index → `GetEligibleEntries(currentSnapshot)` :145–147) |

Production consumers of `SnapshotSpatialIndex`: **only** `ViewportQueryRegion` (verified by repository-wide grep). No renderer, Binding, Coordinator or ViewModel consumes the index; `SelectVisibleCandidates` has zero production callers (only `ViewportQueryRegionTests` and `SnapshotSpatialIndexEligibleEntriesTests`). G2 is integrated but not wired into the render path — G5 owns that integration.

### B.2 Renderer (Desktop)

`WorldView/src/WorldView.Desktop/Rendering/MapSceneRenderer.cs` (internal, stateless, `IDisposable` no-op):

- `Draw` :16–38 — background resolve :19; demo fixture branch :22–26; `ArgumentOutOfRangeException` boundary :32–37 (clears background; frame data invalid, not renderer failure).
- `DrawSnapshotContent` :45–73 — frame guards :47–50 (Width/Height finite >0, Zoom finite >0); RenderScaling fallback 1.0 :52–54; `ViewportTransform` from frame :55–58; MapGeometry layers ordered by `layer.Order` then item collection order :60–63; **type-major draw passes: all Polygons → all Lines → all Points** :65–72.
- `DrawPolygonItem` :75–115 — per `item.Polygons` entry :83; **one `SKPath` per polygon with `FillType = SKPathFillType.EvenOdd` :85**; ALL rings of the polygon added to that one path :86–95 (ring <3 vertices skipped :88–89 — defensive, unreachable through public construction, see D-F-8); fill `DrawPath` :97–106 only if `style.FillColor` set (`SKPaintStyle.Fill`, antialias); **boundary stroke drawn separately on the same path** :108–113 only if `style.StrokeColor` set and width converts (`TryCreateStrokePaint`).
- `DrawLineItem` :117–142 — **stroke-only** :125–129 (early return without StrokeColor; `SceneLineItem` also rejects fill/marker at construction, `SceneItems.cs:145–151`); per `item.Parts` polyline :132–141 (<2 vertices skipped :134–135 — defensive, `ScenePolyline` requires ≥2 at construction, `SceneContentModel.cs:130–131`); no `Close()`.
- `DrawPointItem` :144–172 — marker radius map→device via `TryToDeviceLength` :151 (item skipped on failure); center transformed :154; fill circle :155–164; **stroke circle at the same radius** :166–171 — stroke is centered, so the final footprint extends to radius + strokeWidth/2.
- `TryCreateStrokePaint` :174–197 — **`StrokeCap.Round`, `StrokeJoin.Round` :192–193**; width = map length × Zoom × RenderScaling narrowed to float (`DevicePixel.TryFromMapLength`).
- `TransformToDevice` :199–203 / `TryToDeviceLength` :205–206 — DPI applied only here (`DevicePixel.FromLogical` / `TryFromMapLength`, `DevicePixel.cs:9–19, 53–75`).

Supporting: `MapDrawOperation.cs` (frame-holding custom draw operation :18–63; Avalonia `HitTest(Point)` returns false :34; equality = frame value equality :61–62); `MapViewportControl.cs` (Render entry :179–201 — closed check :181–185, transparent hit-geometry fill :193, **`CaptureFrame` :196** is the only frame assembly; pointer→world status-bar path :236–242; wheel/pinch zoom :336–350).

### B.3 Scene Geometry (Presentation)

| File | Contents |
|---|---|
| `SceneContentModel.cs` | `ScenePoint` binary64 :9; `SceneBounds` :17–117 (`FromCorners` finite+ordered :38–45; `Expand` 1-ULP outward only :71–83; `Overlaps` :91–99; `Union` :101–110); `ScenePolyline` :120–144 (≥2 vertices :130); `SceneRing` :147–172 (≥3 vertices :157, ≥3 distinct :164, **implicit closure, first vertex not repeated** :166–167); `ScenePolygonRings` :175–200 (≥1 non-null ring :185; **no nesting/containment enforcement of any ring order**); `SceneStyle` :203–223 (stroke↔positive-width binding :216–217); `SceneItemSource` :226–246 (MapId/ObjectIdentityId/GeometryComponentId/RevisionId/ObjectTypeKey) |
| `SceneItems.cs` | `SceneContentItem` :35–83 — `ItemId = "scene.item.{kind}.v1/{MapId:D}/{ObjectIdentityId:D}/{GeometryComponentId:D}"` :81–82; `RenderBounds = GeometryBounds.Expand(renderMargin)` computed once :69; kind↔ObjectTypeKey binding :58–66. `ScenePointItem` :86–109 (margin = MarkerRadius + StrokeWidth/2 if stroked :102–108). `SceneLineItem` :112–152 (one item per component regardless of part count :111; margin = StrokeWidth/2 :145–151; fill/marker rejected :148–149). `ScenePolygonItem` :155–197 (one item per component regardless of polygon count :154; margin = StrokeWidth/2 :190–196; fill or stroke required :168–169) |
| `SceneLayers.cs` | `SceneLayer` (explicit Order) :14–47; `SceneLayerIds.MapGeometry = "scene.layer.map.geometry.v1"` :91 |
| `SceneSnapshot.cs` | immutable snapshot :41–162 (`SnapshotVersion` publisher-lifecycle counter :52; SCID binding to assembler version :104–125; union bounds :129–148) |
| `BuiltinNeutralSceneStyles.cs` | STYLE-01: PoiPoint strokeWidth 0.30 / markerRadius 1.25 :9–13; RiverLine strokeWidth 0.55 :15–19; LandmassPolygon strokeWidth 0.35 :21–25 |
| `Projection/MapSceneContentProjector.cs` | M1 projection :54–360 — duplicate/manifest validation :97–152; deterministic item ordering KindOrder(polygon 0, line 1, point 2) → ObjectId ordinal → ComponentId ordinal :167–174, 183–188; SCID/2 compute :190–191; provenance creation :296–301; ring closure drop (Domain explicit closure → SceneRing implicit) :343–349; `IdentityProjectionAdapter.Forward` per vertex :351–359 |

### B.4 Camera / Frame Capture (Desktop + Presentation)

| File | Contents |
|---|---|
| `ViewportTransform.cs` | pure pan + uniform-zoom transform :27–133 — no rotation input, no non-uniform scale; `WorldToScreen` :49–57 and `ScreenToWorld` :59–67 both binary64 with finiteness guards; **DIP deliberately excluded** (:22–26); `Pan` :70–80; `ZoomAt` :83–99 |
| `ViewportFrameInput.cs` | immutable `readonly record struct` :22–31 — Snapshot reference, Width/Height/RenderScaling/CameraX/CameraY/Zoom (capture-time value copies), ViewportGeneration :30, optional DemoScene |
| `MapViewportBinding.cs` | **`CaptureFrame` :811–827 — the single capture point (ADR-11)**: one atomic read of `Publisher.Current` :815 + extent-first default framing :816 (`ApplyDefaultCamera` :750–783: declared extent → published RenderBounds → neutral) + cached viewport scalars :96–98 + ViewState camera + current generation → one immutable frame value. `OnViewportChanged` :643–650 and `SetCamera` :659–672 advance ViewportGeneration |
| `MapDrawOperation.cs` | holds only the immutable frame + stateless renderer :20–21; Render leases Skia canvas :40–50; `Equals` = frame value equality :61–62 |
| `DevicePixel.cs` | `FromLogical` :9–19; `FromMapLength` :25–46; `TryFromMapLength` :53–75 — logical→device and map→device conversions with checked float narrowing; the only DPI application points |

### B.5 Existing tests relevant to G3

| File | Count | Coverage |
|---|---|---|
| `WorldView/tests/WorldView.Presentation.Tests/Scene/SceneBoundsOverlapsTests.cs` | 6 | inclusive overlap semantics |
| `WorldView/tests/WorldView.Presentation.Tests/Scene/SnapshotSpatialIndexTests.cs` | 15 | index build/query, oracle equivalence (fixed seed), ordering, identity rejection, SnapshotVersion exclusion |
| `WorldView/tests/WorldView.Presentation.Tests/Scene/SnapshotSpatialIndexEligibleEntriesTests.cs` | 10 | eligibility rules + reference identity (F-1) |
| `WorldView/tests/WorldView.Presentation.Tests/Scene/SnapshotSpatialIndexDiagnosticsTests.cs` | 1 | 1k/10k/100k measurement, no thresholds |
| `WorldView/tests/WorldView.Desktop.Tests/Rendering/ViewportQueryRegionTests.cs` | 17 | four-corner AABB, AA guard, pan/zoom/resize, fail-open matrix, FIX-01 regressions |
| `WorldView/tests/WorldView.Desktop.Tests/Presentation/MapSceneRendererPixelTests.cs` | 8 | CPU pixel fixtures: empty state, STYLE-01 POI/river/landmass, overlap draw order, binary64 camera, more |

G2-related test total at current master: **49** (= 6 + 15 + 1 + 10 + 17), matching the G2 independent review's count. No hit-testing, narrow-phase, distance, winding or point-in-polygon code or test exists anywhere in `src/` or `tests/` (repository-wide grep).

## C. Capability Matrix

Statuses: IMPLEMENTED / PARTIALLY_IMPLEMENTED / CONTRACT_ONLY / MISSING / OBSOLETE / DEFERRED.

### C.1 G2 Spatial Index

| Capability | Status | Evidence |
|---|---|---|
| Immutable snapshot-scoped linear AABB index | IMPLEMENTED | `SnapshotSpatialIndex.cs:55–151` |
| Inclusive `RenderBounds` overlap (edge touch = hit) | IMPLEMENTED | `SceneContentModel.cs:91–99` + tests |
| Stable ItemId-ordinal query ordering | IMPLEMENTED | `SnapshotSpatialIndex.cs:108, 134–140` + tests |
| Exact snapshot binding (reference + ContentIdentity) | IMPLEMENTED | `SnapshotSpatialIndex.cs:153–163` + tests |
| Fail-open fallback (missing/mismatched index) | IMPLEMENTED | `SnapshotSpatialIndex.cs:82–86`; `ViewportQueryRegion.cs:129–148` + tests |
| Viewport region derivation (four-corner + AA guard) | IMPLEMENTED | `ViewportQueryRegion.cs:34–116` + tests |
| Independent test oracle coverage | IMPLEMENTED | `SnapshotSpatialIndexTests` (15, test-side oracle), `SnapshotSpatialIndexEligibleEntriesTests` (10) |
| Diagnostics (1k/10k/100k, no thresholds) | IMPLEMENTED | `SnapshotSpatialIndexDiagnosticsTests` |
| Production render-path consumption of the index | MISSING | zero production callers of `SelectVisibleCandidates` — **by design**, G5 owns integration |
| Alternative structures (Sorted-X/BVH/R-tree) | DEFERRED | G2 authorization §10.72; requires measured, separately reviewed follow-up |

### C.2 G3 Narrow-phase Hit Testing

| Capability | Status | Evidence |
|---|---|---|
| Point marker fill/stroke footprint evaluation | MISSING | no code |
| Line segment nearest-point / stroke footprint evaluation | MISSING | no code |
| Polygon EvenOdd fill containment (nested-ring parity) | MISSING | no code (renderer implements EvenOdd; hit-test side absent) |
| Separately evaluated boundary stroke distance | MISSING | no code |
| Typed exact/near/indeterminate result model | MISSING | no code |
| Logical-pixel tolerance conversion | CONTRACT_ONLY | Taskbook V0.5 §5 G3; `world-view-spatial-presentation-and-geometry-interaction-contract-v0.1.md` |
| Deterministic ranking / tie-break across candidates | CONTRACT_ONLY | Taskbook V0.5 §5 G3 requirement; policy not defined |
| Snapshot/frame staleness rejection for interactions | CONTRACT_ONLY | binding machinery exists (G2 identity validation, ViewportGeneration tracking) but no interaction-level contract |
| Independent analytic oracles and fixtures | MISSING | G0 disposition requires nested-ring (3-level) fixtures in G3 |
| Curve families | DEFERRED | Taskbook V0.5 §4 explicit exclusion (projector rejects unsupported families, `MapSceneContentProjector.cs:106–112`) |

### C.3 Renderer

| Capability | Status | Evidence |
|---|---|---|
| Polygon EvenOdd fill (all rings, one path) | IMPLEMENTED | `MapSceneRenderer.cs:85–106` |
| Polygon boundary stroke drawn separately | IMPLEMENTED | `MapSceneRenderer.cs:108–113` (same path, independent paint; centered stroke) |
| Point fill + stroke circle (footprint radius + strokeWidth/2) | IMPLEMENTED | `MapSceneRenderer.cs:151–171`; consistent with `SceneItems.cs:102–108` |
| Line stroke with Round cap/join | IMPLEMENTED | `MapSceneRenderer.cs:128–141, 192–193`; consistent with `SceneItems.cs:145–151` |
| Draw order Polygon → Line → Point, layer Order then item order | IMPLEMENTED | `MapSceneRenderer.cs:60–72` (type-major passes) |
| STYLE-01 neutral palette | IMPLEMENTED | `BuiltinNeutralSceneStyles.cs`; pixel tests |
| Viewport culling in production renderer | MISSING | G5 scope; renderer traverses all items :60–72 |
| Indexed-vs-unculled pixel equivalence proof | MISSING | G5 scope |
| CPU pixel test infrastructure for fixtures | IMPLEMENTED | `MapSceneRendererPixelTests.cs` (8 tests) — reusable oracle base for G3 parity fixtures |

### C.4 Scene Geometry

| Capability | Status | Evidence |
|---|---|---|
| Typed Point/Line/Polygon scene items with binary64 geometry | IMPLEMENTED | `SceneItems.cs`; `SceneContentModel.cs` |
| Geometry↔identity correspondence (ItemId + SceneItemSource + SCID/2) | IMPLEMENTED | `SceneItems.cs:81–82`; `SceneItemSource` :226–246; `MapSceneContentProjector.cs:190–191, 296–301` |
| Deterministic projection ordering | IMPLEMENTED | `MapSceneContentProjector.cs:167–174, 183–188` |
| RenderBounds with per-family style footprints | IMPLEMENTED | `SceneItems.cs:69, 102–108, 145–151, 190–196` |
| Direct G3 consumption of scene geometry (typed accessors, identity, style on one object) | IMPLEMENTED | `SceneContentItem` carries geometry + identity + style together; no transformation needed beyond evaluator logic |
| Curve projection / interaction | DEFERRED | Taskbook V0.5 §4; projector fails closed on non-M1 families |

### C.5 Camera / Frame Capture

| Capability | Status | Evidence |
|---|---|---|
| Pan + uniform zoom camera, binary64, inverse | IMPLEMENTED | `ViewportTransform.cs:27–133` |
| Immutable single-point frame capture | IMPLEMENTED | `MapViewportBinding.CaptureFrame :811–827`; `ViewportFrameInput` readonly record struct |
| Frame immutability through draw operation | IMPLEMENTED | `MapDrawOperation.cs:18–63` (value-copied scalars + immutable snapshot reference; `Equals` = frame equality) |
| DPI applied only at device boundary | IMPLEMENTED | `DevicePixel.cs`; renderer conversion points :199–206 |
| Same-frame consistency (render and query from one capture) | IMPLEMENTED (mechanism) | frame is one immutable value; `ViewportQueryRegion` already builds its transform from the captured frame :59–62 |
| Interaction bound to captured frame (hit-test contract) | CONTRACT_ONLY | G3 design requirement; pointer events currently build transforms from live camera state — see D-F-6 |
| Rotation / non-uniform scale | DEFERRED | no input exists; four-corner derivation remains conservative if added |

## D. Findings

| ID | Severity | Location | Finding | Impact | Recommendation | Blocks G3 design? |
|---|---|---|---|---|---|---|
| D-F-1 | INFO (P3, closed by this audit) | `SceneContentModel.cs:174` | The `ScenePolygonRings` summary still said "ring zero is exterior and remaining rings are holes", contradicting the renderer's EvenOdd parity fill (`MapSceneRenderer.cs:85`) for ≥3-level nesting. G0 finding N3, route review §3 task. | Documentation-only divergence risk for G3 implementers. | **Corrected by this audit** (comment-only diff; no behavior change). Nested-ring parity fixtures remain a G3 obligation. | No — now closed |
| D-F-2 | INFO (P3-2, reconciled) | Taskbook V0.5 "G2 implementation record" | Test-count transcription: recorded "33 new tests / SnapshotSpatialIndexTests (13)"; actual at delivery was 35 new (index 15); current G2-related total is 49 = 6+15+1+10+17 (incl. FIX-01 +4 → ViewportQueryRegionTests 17, F-1 +10). Tests only exceed the recorded counts; all pass. | Historical record inaccuracy; no correctness impact. | V0.5 preserved unchanged as historical evidence (supersede rule); correct counts recorded in Taskbook V0.6 §G2 status. | No |
| D-F-3 | INFO (P3-3, closed by this audit) | `plan.md §10.74` | Label transcription: "Presentation 416/422" and "Desktop 199/199" should read Infrastructure 416/422 and Presentation 199/199 (Taskbook record was correct). | Historical ledger inaccuracy. | **Corrected by this audit** with an in-place correction note; Taskbook V0.5 untouched. | No |
| D-F-4 | INFO (P3-4, recorded only) | Taskbook V0.5 G2 diagnostics paragraph | Diagnostic timing varies by environment: review fresh-clone measured Release 100k queries at 0.30–0.36 ms vs recorded 4.3–13.7 ms; memory consistent (~109 B/entry). No thresholds exist; directional conclusions unaffected. | Performance conclusions are environment-relative. | No performance claim is made here. Re-sample in a fixed reference environment only if/when G5 performance decisions require it (route review §3 G5). | No |
| D-F-5 | INFO (G2 P3-1, independently re-verified) | `SnapshotSpatialIndex.cs:13–34, 61–69, 89–110, 126–151` | **Entry public construction surface: no real invariant leak.** The public constructor permits detached entries whose `RenderBounds`/`ContentFingerprint` disagree with `item`'s own fields, but: (a) the entry type declares no invariant it can violate; (b) `BuildEligibleEntries` (:89–110) is the **only** producer of entries consumed by the index (ctor :68) and by `GetEligibleEntries` (:85); (c) `Query`/`QueryAll` return only internally built `_entries`; (d) no external code constructs entries (grep: only tests). External entries cannot enter any index or query result, so index behavior and candidate correctness cannot be corrupted. | Capability-surface question only; zero correctness effect. | Keep the G2 review's disposition: revisit tightening (constructor/type → internal, or factory semantics) in **G5 design** when index ownership/installation is decided (route review §3 G5 design explicitly owns this). No change now; do not refactor mechanically. | No |
| D-F-6 | LOW (design input) | `MapViewportControl.cs:236–242`; `ViewportFrameInput.cs` | Pointer position is not part of `ViewportFrameInput`; the existing pointer→world path builds a `ViewportTransform` from **live** camera state (`binding.Camera`, `Bounds`), not from a captured frame. A future G3 hit test invoked from a pointer event therefore needs an explicit frame-acquisition policy (capture at event time vs reuse the last rendered frame) plus staleness rejection (snapshot identity + ViewportGeneration) so hit results never mix timeslices. | Without a policy, a hit result could be evaluated against a different snapshot/camera than the user sees. | Resolve inside **G3 design** (frame acquisition + staleness contract). Not a defect today: no hit-testing exists. | No — it is a G3 design input, not a prerequisite |
| D-F-7 | INFO (design input) | `MapSceneRenderer.cs:60–72` | Draw passes are **type-major across all layers** (every polygon from every layer, then every line, then every point), and within a pass, layer `Order` then item insertion order. The projection's deterministic KindOrder (polygon 0/line 1/point 2, `MapSceneContentProjector.cs:167–174`) mirrors this, but hit-ranking across overlapping items of different families is a separate policy that G3 must define and document explicitly. | Under-defined overlap behavior would make hit results nondeterministic across candidates. | G3 design: define ranking order (distance, exact/near classification, geometry priority, stable identity) independent of draw order, and document any intended relationship to draw order. | No |
| D-F-8 | INFO (design input) | `MapSceneRenderer.cs:88–89, 134–135` | The renderer's ring (<3 vertices) and part (<2 vertices) guards are defensive: `SceneRing` requires ≥3 distinct vertices (`SceneContentModel.cs:157–165`) and `ScenePolyline` requires ≥2 (:130–131), so they are unreachable through public construction. Degenerate geometry as such cannot reach the renderer from projected content. | G3 can rely on constructor invariants for "degenerate ring/segment" fixtures — those cases can only arise from direct type construction, and the taskbook's degenerate-segment requirement translates to *collinear/zero-length segments with ≥2 distinct vertices* plus constructed-ring cases, not sub-minimum vertex counts. | Record this reliance explicitly in the G3 design test matrix so fixtures target reachable degeneracies. | No |
| D-F-9 | INFO (design input) | `MapSceneRenderer.cs:85–113, 151–171, 192–193` | Footprint geometry for G3, verified from source: polygon fill boundary = path; polygon stroke is centered on the boundary (extends strokeWidth/2 out **and** in); line footprint = polyline ± strokeWidth/2 with Round caps extending strokeWidth/2 beyond endpoints and Round joins at vertices; point footprint = circle of radius r (fill) whose stroke extends the total footprint to r + strokeWidth/2. All consistent with `RenderBounds` margins (`SceneItems.cs:107, 150, 195`). Tolerance conversion: logical-pixel footprint = mapLength × Zoom (device = ×RenderScaling); the AA guard ε = 1/(Zoom×RenderScaling) map units = 1 device px. | G3 fill/stroke evaluators must reproduce exactly these footprints. | Normative input to G3 design; verify with pixel fixtures (incl. 3-level nested rings and round-cap line ends). | No |

## E. G3 Design Inputs

### E.1 Reusable as-is (do not re-implement)

1. **Broad phase**: `SnapshotSpatialIndex.Query` / `QueryAll` / `GetEligibleEntries` (candidates + stable order + exact snapshot binding). G3 takes candidates from here; it must not infer hits from AABB overlap (Taskbook G3 gate).
2. **Camera math**: `ViewportTransform.WorldToScreen` / `ScreenToWorld` (binary64, pan + uniform zoom). G3 builds the transform from the captured frame exactly as `MapSceneRenderer.cs:55–58` and `ViewportQueryRegion.cs:59–62` do.
3. **Footprint length conversion**: `DevicePixel.TryFromMapLength` (checked map→logical→device); logical footprint = mapLength × Zoom.
4. **Conservative viewport region**: `ViewportQueryRegion.TryComputeVisibleMapBounds` — both as an optional pre-filter above the index query and as the pattern for frame-derived geometry.
5. **Geometry + identity + style in one object**: `SceneContentItem` subtypes (typed `Polygons`/`Parts`/`Position`, `ItemId`, `SceneItemSource` provenance incl. ObjectIdentityId/GeometryComponentId/RevisionId, `ContentFingerprint`, `RenderBounds`). No new identity plumbing is needed for hit-result source identity.
6. **Pixel-oracle infrastructure**: `MapSceneRendererPixelTests` fixtures for cross-checking analytic EvenOdd parity against rendered pixels (including the mandated 3-level nested-ring fixture and round-cap line ends).
7. **Existing determinism primitives**: ItemId ordinal comparisons, projection KindOrder, `SceneBounds` closed-interval comparisons.

### E.2 Must be added by G3 (design, then implementation)

1. Public typed result model: exact hit / near-hit candidate / no hit / indeterminate, carrying source item + geometry-family + component identity + snapshot/content identity + distance/tolerance facts + deterministic rank.
2. Narrow-phase evaluators: point-in-polygon EvenOdd parity (multi-ring, per-polygon paths mirroring `DrawPolygonItem`), point-to-segment distance (per polyline part, per line item), circular footprint test (fill radius and stroke-extended radius).
3. Boundary stroke evaluation as a separately reported fact (fill containment ≠ stroke proximity; Taskbook G3).
4. Logical-pixel tolerance conversion through the captured transform, with the D-F-9 footprint facts as normative semantics.
5. Deterministic ranking / tie-break policy (distance → exact/near class → geometry priority → stable identity order, exact order to be fixed by design review; D-F-7).
6. Frame-acquisition + staleness contract for pointer-initiated queries (D-F-6): which frame a query binds to, and rejection on snapshot identity / ViewportGeneration mismatch.
7. Test matrix: independent analytic oracles (ring parity, segment distance, circle footprint), randomized deterministic cross-checks over the G2 candidate set, boundary/vertex/hole/island/lake/land fixtures, degenerate-but-constructible segment fixtures (D-F-8), zoom-stability tolerance fixtures, and renderer pixel cross-checks.

### E.3 Not to be duplicated

Camera/projection math, broad-phase indexing, bounds overlap semantics, RenderBounds margin derivation, SCID/content-identity machinery, publication/coordinator lifecycle — all exist, are reviewed and integrated; G3 consumes them.

### E.4 Open semantic questions for G3 design (product-owner touchpoints flagged)

1. Default interaction tolerance magnitude in logical pixels (product-visible default; policy may make it configurable later).
2. Boundary/vertex inclusivity: exact hit vs near-hit classification exactly at the fill boundary, on vertices, and exactly at tolerance distance.
3. Whether ranking across families is derived (e.g., distance-first) or must mirror a product interaction policy; anything user-visible beyond determinism goes to the product owner (route review §5 "stop at the decision").
4. Indeterminate outcomes: whether numeric-edge cases report a typed indeterminate result or fail closed, and how they surface.
5. Frame-acquisition policy (D-F-6) — technical, but the observable behavior (hit-what-you-see vs hit-what-is-current) should be confirmed with the product owner if they diverge under refresh lag.

## F. Conclusion

1. **Is G3 design ready to start?** Yes. Every normative G3 input is now source-verified at the current master: G2 index + identity binding (integrated, 49 tests), immutable frame capture (ADR-11 single capture point), renderer fill/stroke/footprint semantics (§B.2), scene geometry accessors and identity chain (§B.3), and the interaction-contract baseline. No gap found that blocks authoring the G3 design contract.
2. **Must any architectural issue be resolved first?** No. D-F-5 (P3-1) is confirmed as a non-leaking capability-surface question deferred to G5 design; D-F-1/2/3 documentation reconciliations are closed by this audit; D-F-4 requires no action. D-F-6/D-F-7/D-F-8/D-F-9 are G3-design-internal decisions, not prerequisites.
3. **G3 minimal implementation scope** (after its own design gate and authorization): candidate retrieval via G2 bound to the exact captured frame; Point/Line/Polygon narrow-phase evaluators; typed exact/near/no-hit/indeterminate results; deterministic ranking; logical-pixel tolerance; snapshot/frame staleness rejection; independent analytic oracles + fixtures. No renderer integration, no UI workflow, no editing commands, no snapping, no persistence.
4. **Independent test oracles required**: analytic EvenOdd ring-parity oracle; analytic point-to-segment distance oracle; analytic circle-footprint oracle; deterministic randomized cross-checks against a test-side candidate enumeration; pixel cross-check fixtures against the current renderer (3-level nested rings, round caps, stroke-extended points); boundary/vertex/tolerance-edge and constructible-degeneracy fixtures.
5. **Product-owner decisions**: the §E.4 items — default tolerance magnitude and any user-visible overlap/ranking policy preference; everything else in G3 design is technical and resolves through the design review.

## G. Audit Actions Taken (change boundary)

1. `WorldView/src/WorldView.Presentation/Scene/SceneContentModel.cs` — comment-only correction of the stale `ScenePolygonRings` summary (D-F-1). No code, no signature, no behavior change.
2. `plan.md §10.74` — two project labels corrected with an in-place correction note (D-F-3).
3. New: this audit report; new: `docs/map-engine/PRA-03-IMPLEMENTATION-TASKBOOK-v0.6.md` (V0.5 preserved byte-for-byte).

Verification: full Windows Debug + Release build (0 errors each) and full direct-run test suites on the audit HEAD — Debug 1,846/1,846 and Release 1,842/1,842 passed, 0 failed (both equal the G2 fresh-clone review's counts); details in Taskbook V0.6 §4. No test was reported as passed without being executed.
