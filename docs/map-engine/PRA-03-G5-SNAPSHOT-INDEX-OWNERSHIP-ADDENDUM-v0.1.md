# PRA-03 G5 Snapshot Index Ownership Source-Path Addendum V0.1

- Date: 2026-12-16
- Status: **SOURCE-PATH VERIFIED; SNAPSHOT-SCOPED EAGER OWNERSHIP RECOMMENDED; EMPIRICAL COST GATE RESERVED FOR IMPLEMENTATION**
- Related review: `PRA-03-G5-DESIGN-INDEPENDENT-REVIEW-v0.1.md`, finding G5-REV-03.
- Source baseline: current `master`; paths below are verified against the current repository source.

## 1. Actual production content preparation and assembly path

1. `WorldView/src/WorldView.Desktop/DesktopContentScenePreparationFactory.cs` creates the production content preparation plan. Its `PrepareAsync` delegate executes `await Task.Yield()` before asset loading and projection.
2. `WorldView/src/WorldView.Presentation/Publication/PresentationRequestCoordinator.cs` awaits the content preparation task with `ConfigureAwait(false)` (around lines 532–536).
3. After that await completes, the coordinator validates freshness, enters its final publication gate, and calls `SceneAssembler.AssembleContent` (around lines 664–676).
4. `SceneAssembler.AssembleContent` constructs the immutable `SceneSnapshot` (around lines 306–308).
5. `SceneSnapshot` has an internal synchronous constructor that copies immutable layers, validates identity, and aggregates bounds/diagnostics.

Because the production content preparation task necessarily suspends at `Task.Yield()`, the coordinator's await is incomplete. Its `ConfigureAwait(false)` continuation performs final assembly without recapturing the caller's UI synchronization context. Therefore the production SCID/2 content snapshot constructor is reached from the background continuation, not the UI thread. The inner preparation delegate's own continuation context does not change this outer continuation rule.

The blank-scene path can complete synchronously, but its current production payload has no formal MapGeometry items (and no optional layers). Its snapshot-scoped index would be empty and construction is constant-size apart from the existing snapshot scan. This statement is limited to the current production path; future additions of substantial formal content to a synchronous blank path must revisit this assumption.

## 2. Ownership decision

Recommend one eagerly constructed `SnapshotSpatialIndex` owned by each `SceneSnapshot`:

- Add a read-only `SceneSnapshot.SpatialIndex` property.
- Construct it exactly once after `ContentIdentity` and the immutable layer array have been assigned in the `SceneSnapshot` constructor.
- The index retains its exact `SourceSnapshot` reference as it does today.
- The snapshot/index pair is immutable before publication and becomes reachable by the renderer through the frame's exact snapshot.
- Do not put the index in `ViewportFrameInput`, `MapViewportBinding`, a global cache, a per-viewport cache, or persistent storage.
- Do not build lazily in the first render and never rebuild per frame.
- The snapshot publisher remains the lifecycle owner indirectly: replacing the current snapshot releases the old snapshot/index pair when no frame or other reader retains it.

This is the narrowest owner that matches G2's exact-snapshot identity and avoids cross-viewport sharing. The repository already creates one publisher/snapshot stream per viewport; no new cache or generalized concurrency mechanism is needed.

## 3. Cost and acceptance evidence

The current G2 index is a linear AABB query structure whose build sorts eligible entries by ItemId. Eager construction therefore adds O(N log N) build work and O(N) retained entry storage per snapshot. The index lifetime is bounded by the snapshot lifetime.

No empirical build-time or retained-memory measurements were run in this design-only review. Those measurements are an explicit G5 implementation acceptance gate, to be recorded before culling is considered shippable:

- fixed representative scene sizes, including empty, sparse, dense and large content snapshots;
- index construction duration and retained allocation/memory;
- snapshot publication latency with and without index construction;
- indexed vs uncullled rendering timing after exact pixel equality passes;
- verify exactly one build per snapshot and zero builds in the render callback.

If measured cost is not acceptable, revisit the owner before implementation is accepted; do not silently add a global cache or per-frame rebuild.

## 4. Disposition

- G5-REV-03 source-path question: **RESOLVED**.
- Snapshot-scoped eager ownership: **RECOMMENDED / DESIGN SELECTED**, subject to the implementation cost gate above.
- Empirical build/memory evidence: **PENDING IMPLEMENTATION**; it is not claimed as completed by this addendum.
- G5 implementation: **NOT AUTHORIZED**.

---
*End of PRA-03 G5 Snapshot Index Ownership Source-Path Addendum V0.1.*
