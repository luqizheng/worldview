# PRA-03 G5 Renderer Culling — Design Independent Review V0.1

- Date: 2026-12-16
- Review scope: G5 contract V0.1 against the current C# source and the recorded source baseline `e3f6c7bcaf3481e1812dc93756f77f955a040f5f`.
- Review type: design/source review; no implementation or tests were run.
- Result: **CONDITIONAL PASS — two design corrections required; snapshot-index ownership/performance remains an acceptance blocker.**
- Authority: `plan.md` and `PRA-03-G4-G5-COMBINED-DESIGN-WORK-PACKAGE-v0.1.md`.

## 1. Summary

The renderer integration point and the core ordering-preservation rule are sound. The G5 design correctly treats culling as a broad-phase optimization, preserves the demo-scene path, retains the captured frame, and requires exact CPU pixel equality against the uncullled renderer.

The review found two concrete design gaps that must be corrected before acceptance:

1. The contract promises exact object-reference membership, but `SceneContentItem` overrides `Equals`/`GetHashCode` using type, stable `ItemId`, and `ContentFingerprint`. A default `HashSet<SceneContentItem>` therefore does not mean reference identity. The contract must require an explicit reference comparer and a regression case with equal-but-distinct item instances.
2. The numeric fixture matrix does not explicitly pin large finite coordinates, camera subtraction/cancellation, adjacent-ULP boundaries, or cases where the one-device-pixel guard is smaller than the representable spacing of map coordinates. Exact pixel equality is mandatory, but these cases need to be named as required fixtures, with fail-open behavior where a conservative query region cannot be established.

The snapshot-scoped index recommendation is semantically attractive, but it is not yet proven safe as a production ownership decision. `SceneSnapshot` is currently constructed synchronously and its constructor performs full snapshot aggregation. Constructing and sorting the G2 index there would add O(N log N) work to that synchronous path. The actual scene-assembly call path and its UI-thread behavior must be traced before selecting eager snapshot ownership. A first-render lazy build is not an acceptable substitute because it can move the cost into the render callback. A per-frame rebuild is explicitly rejected.

## 2. Verified source facts

- `SceneContentItem.Equals` compares runtime type, `ItemId`, and `ContentFingerprint`; `GetHashCode` uses `ItemId`. Source: `WorldView/src/WorldView.Presentation/Scene/SceneItems.cs`, common base class.
- `SceneSnapshot` owns immutable layer copies and is constructed through an internal synchronous constructor. Its constructor aggregates geometry/render bounds and item diagnostics. Source: `WorldView/src/WorldView.Presentation/Scene/SceneSnapshot.cs`.
- `MapSceneRenderer.DrawSnapshotContent` currently creates one ordered MapGeometry stream, then enumerates it in three type-major passes: Polygon, Line, Point. Layer ordering is stable through `OrderBy`; item order within each layer is preserved. Source: `WorldView/src/WorldView.Desktop/Rendering/MapSceneRenderer.cs`.
- The demo-scene branch is separate and returns before formal snapshot drawing. G5 can preserve it unchanged.
- `ViewportQueryRegion` derives a map-space AABB from the four captured logical viewport corners and adds a one-device-pixel map-space guard. Unsafe derivation returns false, and candidate selection fails open.
- `ViewportTransform.WorldToScreen` and `ScreenToWorld` use binary64 operations. `DevicePixel` narrows only at the Skia device boundary. The exact pixel oracle is therefore necessary; the review does not accept a mathematical bounds argument as a substitute.

## 3. Findings

### G5-REV-01 — Membership set must use reference equality

- Severity: **P2 — required design correction**
- Evidence: `SceneItems.cs` overrides equality by value-like content identity, while G5 §6 requires exact `SceneContentItem` reference membership.
- Risk: default equality can treat two distinct item objects with the same type, ItemId, and fingerprint as the same member. This contradicts the exact-reference contract and weakens the stated snapshot-identity boundary.
- Required correction: construct the membership set with `ReferenceEqualityComparer.Instance` (or an equivalent comparer that uses `ReferenceEquals` and `RuntimeHelpers.GetHashCode`). Do not rely on current snapshot construction invariants to make default equality accidentally equivalent.
- Required test: two distinct `SceneContentItem` instances that compare equal by the current override must not be interchangeable in the candidate membership test.

### G5-REV-02 — Numerical boundary fixtures need explicit coverage

- Severity: **P2 — required design correction**
- Evidence: viewport bounds are produced by inverse binary64 transforms; renderer coordinates are subsequently narrowed to Skia floats; the one-device-pixel guard is a conservative design claim that has not yet been established at extreme representable scales.
- Risk: a false-negative candidate at a viewport edge changes pixels even if ordinary scenes pass. The risk is concentrated where camera magnitude, coordinate ULP, zoom, RenderScaling, and float narrowing interact.
- Required correction: extend the mandatory pixel-equivalence matrix with:
  - large finite positive and negative world coordinates;
  - large camera centers with small viewport extents and camera/world subtraction near representational precision limits;
  - viewport corners on and immediately adjacent to representable ULP boundaries;
  - cases where the one-device-pixel map-space guard is smaller than one map-coordinate ULP;
  - very small/large finite zoom and RenderScaling combinations, including product underflow/overflow;
  - geometry just outside, exactly on, and just inside every viewport edge.
- Required behavior: if the implementation cannot prove a conservative query region for a case, it must use the full eligible candidate set. No tolerance may be added to the pixel comparison.

### G5-REV-03 — Snapshot index ownership is not yet proven

- Severity: **P2 — acceptance blocker pending source-path/performance evidence**
- Evidence: `SceneSnapshot` is synchronously constructed and currently performs immutable copies plus bounds/diagnostic aggregation. A new G2 index construction sorts eligible entries by ItemId, adding O(N log N) work.
- Risk: eagerly building the index in the snapshot constructor may move expensive work onto the UI thread; lazily building it on first draw may block rendering. Per-frame construction is unacceptable.
- Required disposition:
  1. Trace the actual scene assembly/publication call path and identify its execution context.
  2. Choose one owner that builds at most once per snapshot, before the renderer needs it.
  3. If snapshot ownership is selected, prove construction occurs in the existing background preparation path before publication, or otherwise keep index construction out of the UI/render callback.
  4. Measure build cost and retained memory on representative sparse, dense, and large scenes.
  5. Verify that a snapshot/index pair becomes immutable together and that no global or persistent cache is introduced.
- The review does not prescribe a generalized concurrency facility. A simple existing preparation-stage handoff is preferred if the source architecture supports it.

## 4. Accepted design properties

The following V0.1 properties are accepted by this review and should remain unchanged:

- Integration stays inside formal `MapSceneRenderer.DrawSnapshotContent`, after existing frame guards/transform setup and before the existing type passes.
- The captured `ViewportFrameInput` is the sole frame input; no second capture or mutable ViewModel read.
- The demo-scene branch remains untouched and uncullled.
- Culling filters the original ordered stream independently within Polygon, Line, and Point passes. No index order or set iteration order reaches drawing.
- The G2 index remains a broad phase; no geometry, paint, style, clipping, or Domain semantics change.
- Invalid/missing/mismatched index or unsafe query derivation fails open to the current snapshot's complete eligible candidate set.
- Exact full-surface CPU pixel equality is the primary correctness oracle; performance is measured only after it passes.
- The G2 public Entry constructor remains a non-blocking P3 on current evidence; no G2 API change is required by this review.

## 5. Exit status

- Renderer integration and draw-order design: **PASS**.
- Fail-open and frame lifecycle design: **PASS**.
- Reference identity contract: **AMENDMENT REQUIRED** (G5-REV-01).
- Numerical pixel-equivalence matrix: **AMENDMENT REQUIRED** (G5-REV-02).
- Snapshot index owner/build timing/cost: **OPEN P2 — NOT DISPOSITIONED** (G5-REV-03).
- G5 design acceptance: **NOT YET ACCEPTED**.
- G4/G5 joint boundary review: **NOT YET PERFORMED**; G4 Polygon eligibility remains a separate product decision.
- G4/G5 implementation: **NOT AUTHORIZED**.

---
*End of PRA-03 G5 Renderer Culling Design Independent Review V0.1.*
