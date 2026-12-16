# PRA-03 G4 Source Validation Addendum V0.1

- Date: 2026-12-16
- Status: **SOURCE AUDIT COMPLETE AGAINST CURRENT MASTER; G4 DESIGN STILL DRAFT**
- Repository: `luqizheng/worldview`
- Audited commit: `e3f6c7bcaf3481e1812dc93756f77f955a040f5f`
- Scope: read-only source verification for PRA-03 G4 Snap Policy and Proposal Contract V0.1.
- Important correction: implementation source is present under the repository's `WorldView/` subdirectory. The earlier claim that the repository was documentation-only was incorrect. Root README describes the repository's documentation baseline, but the same repository also contains the C# solution and source under `WorldView/src/`.

## 1. G2 spatial-index contract — verified

Source: `WorldView/src/WorldView.Presentation/Scene/SnapshotSpatialIndex.cs`.

- `SnapshotSpatialIndexEntry` retains the exact `SceneContentItem` reference, stable `ItemId`, `ContentFingerprint` and `RenderBounds` (lines 10–31).
- Index construction uses only formal `SceneContentItem` instances in `SceneLayerIds.MapGeometry`; empty `RenderBounds` entries are excluded; entries are sorted by `ItemId` ordinal (lines 75–105).
- `Query(SceneSnapshot, SceneBounds)` validates exact source snapshot reference and content identity, then performs inclusive AABB overlap against `RenderBounds` (lines 117–141).
- `QueryAll` validates the same exact snapshot binding (lines 143–151).
- `GetEligibleEntries(snapshot)` is the documented fail-open path and rebuilds the same eligible candidate set from the supplied current snapshot (lines 52–73).

G4 consequence: use G2 only to acquire a conservative candidate superset. Filter candidates to the accepted G4 target families, then evaluate their actual geometry. Do not use `GeometryBounds` in place of `RenderBounds` for broad-phase acquisition. Exact-reference mismatch must never cause old-snapshot entries to leak into a result.

## 2. Actual Point and Line geometry — verified

Sources:
- `WorldView/src/WorldView.Presentation/Scene/SceneItems.cs`
- `WorldView/src/WorldView.Presentation/Scene/SceneContentModel.cs`

Facts:

- A `SceneContentItem` exposes `ItemId`, `Source`, `Style`, `GeometryBounds`, `RenderBounds` and `ContentFingerprint` (SceneItems.cs lines 34–42).
- Stable scene item identity is derived from item kind plus `Source.MapId`, `Source.ObjectIdentityId` and `Source.GeometryComponentId` (SceneItems.cs lines 61–82). This is the item-level source identity; it is not a Domain command identity.
- `ScenePointItem` contains one canonical `Position` (SceneItems.cs lines 85–100).
- `SceneLineItem` contains one or more immutable `ScenePolyline` parts (SceneItems.cs lines 111–135); its style is stroke-only and its render margin is half the stroke width (lines 145–151).
- Each `ScenePolyline` owns an immutable vertex array and requires at least two finite vertices (SceneContentModel.cs lines 119–144). Segment identity can therefore be expressed as the source item identity + part index + segment-start vertex index.
- Point marker radius must be positive. Its `RenderBounds` margin is marker radius plus half stroke width when stroked (SceneItems.cs lines 85–108).
- `SceneBounds.Expand` conservatively expands bounds using `BitDecrement`/`BitIncrement`; bounds overlap is inclusive (SceneContentModel.cs lines 71–99).

G4 consequence: the bounded V1 geometry scope is implementable directly from the current scene model. A Point proposal references the `ScenePointItem` identity and its `Position`. A Line proposal references `SceneLineItem` identity, part index and segment index; the proposal coordinate and segment parameter are derived values, not persisted geometry. Polygon remains a separate product decision.

## 3. Frame capture and transform — verified

Sources:
- `WorldView/src/WorldView.Desktop/Rendering/MapViewportBinding.cs`
- `WorldView/src/WorldView.Desktop/Rendering/ViewportFrameInput.cs`
- `WorldView/src/WorldView.Desktop/Rendering/ViewportTransform.cs`
- `WorldView/src/WorldView.Presentation/Publication/ViewportGenerationTracker.cs`

Facts:

- `CaptureFrame` is the single capture point. It reads the publisher's current snapshot once, applies default camera framing on the UI thread, and copies snapshot reference, logical width/height, RenderScaling, camera center, zoom and viewport generation into one immutable `ViewportFrameInput` (MapViewportBinding.cs lines 806–827; ViewportFrameInput.cs lines 5–31).
- `ViewportTransform` maps between world coordinates and viewport-relative logical pixels. DPI is deliberately excluded; RenderScaling is applied only at the Skia device-pixel boundary (ViewportTransform.cs lines 22–26, 49–67).
- `ViewportGenerationTracker` is a per-viewport monotonic counter (lines 5–20). Binding advances it on viewport size/scaling changes and camera changes (MapViewportBinding.cs lines 643–672).
- G3's `ViewportHitTest` captures once through `CaptureFrame`, then uses the captured frame consistently for transform, candidate acquisition, evaluation and identity echo. It is internal and remains a hit-test API, not a Snap API (ViewportHitTest.cs lines 9–60 and the remaining frame-bound query implementation).

G4 consequence: capture once at the event/query boundary. Evaluate and echo the exact captured snapshot reference, content identity and viewport generation. Compute tolerance in logical pixels; do not multiply by RenderScaling. A proposal must be rejected if the active frame identity changes before consumption.

## 4. Eligibility and interaction lifecycle — verified

Sources:
- `WorldView/src/WorldView.Presentation/Scene/SceneLayers.cs`
- `WorldView/src/WorldView.Desktop/Rendering/MapViewportControl.cs`
- `docs/map-editor/world-view-me-06-shared-interaction-and-tool-contracts-v0.3.md`

Facts:

- Current `SceneLayer` contains only `LayerId`, `Order` and immutable `Items`; it has no visible/hidden or editable flag (SceneLayers.cs lines 12–48). The current formal geometry layer is `SceneLayerIds.MapGeometry` (lines 87–99).
- The G2 eligibility rule is therefore the current implemented visibility/eligibility boundary: formal `SceneContentItem` instances in `MapGeometry`. There is no current runtime hidden-layer state to consult. Do not invent one for G4.
- ME-06 V0.3 defines a future shared Active Interaction Context including active mode/tool, relevant layer visibility/editability, immutable scene generation and interaction/session identity (ME-06 lines 70–85). It also requires capture-loss/focus/window-deactivation cancellation and stale-result suppression (lines 137–158, 181–188).
- The current `MapViewportControl` implements only right-button pan, with pointer capture; it terminates the gesture on release, focus loss, capture loss and detach (MapViewportControl.cs lines 203–229, 295–334, 352–363). There is no active Snap tool or shared interaction runtime wired into this control.
- `MapViewportBinding` is the per-viewport owner of the presentation runtime and frame capture boundary; it is not a tool/session authority (MapViewportBinding.cs lines 35–49).

G4 consequence: the geometry query may accept an explicit policy and captured frame, but it must not invent or own active-tool/session lifecycle. The future interaction consumer supplies an interaction identity/token and clears the ephemeral proposal on cancellation or context change. Until a runtime exists, G4 tests the engine-level identity contract independently.

## 5. G4 design corrections required

1. Replace the previous “source unavailable” blocker with this addendum and the exact audited commit.
2. Make the supported Line segment identity explicit: item source identity + part index + segment index.
3. State the current eligibility boundary precisely: MapGeometry formal content; G4 V1 then filters to Point/Line; no runtime layer visibility flag currently exists.
4. Keep active-tool/session identity consumer-owned because ME-06 is a design contract and no runtime implementation is currently wired.
5. Keep G3's 6-DIP hit-test default and painted-footprint ranking separate from G4 snap tolerance and geometric target ranking.
6. Keep G4 proposal-only. No UI wiring, formal Domain mutation, persistence or schema change is implied.

## 6. Disposition

- G2 index API and exact snapshot binding: **VERIFIED**.
- Point/Line geometry and stable item identity: **VERIFIED**.
- Frame capture, transform and viewport generation: **VERIFIED**.
- Current layer eligibility boundary: **VERIFIED**.
- ME-06 active-tool/session semantics: **DESIGN-CONTRACT VERIFIED; RUNTIME NOT IMPLEMENTED**.
- G4 source validation: **PASS WITH IMPLEMENTATION BOUNDARIES RECORDED**.
- G4 design acceptance: **PENDING** Polygon product decision and independent design review.
- G4 implementation: **NOT AUTHORIZED**.
- G5 design: remains next serial stage in the combined package; implementation remains **NOT AUTHORIZED**.

---
*End of PRA-03 G4 Source Validation Addendum V0.1.*
