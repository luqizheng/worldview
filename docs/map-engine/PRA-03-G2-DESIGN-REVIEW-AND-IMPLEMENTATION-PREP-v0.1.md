# PRA-03 G2 — Design Review and Implementation Preparation V0.1

- Date: 2026-12-06
- Status: **DESIGN REVIEW COMPLETE; G2 PRODUCTION IMPLEMENTATION AUTHORIZED BY PRODUCT OWNER (2026-12-06); G3–G5 NOT AUTHORIZED**
- Repository: https://github.com/luqizheng/worldview
- Exact source baseline: `master` @ `9f540ed7a8df7704eb5ed2e7f044841c442d5b48`
- Governing documents: root `plan.md`; `docs/map-engine/PRA-03-IMPLEMENTATION-TASKBOOK-v0.5.md` §§2, 4–7
- Authorization: product-owner authorization on 2026-12-06 is limited to G2 design review and implementation preparation. It does not authorize G3–G5 or production implementation.

---

## 1. Decision summary

The independent-review follow-ups and Taskbook V0.5 clarification are now incorporated. G2 is ready for a separately authorized bounded implementation package.

The implementation should add one concrete, immutable, snapshot-scoped spatial index in the existing Presentation project. It should use existing `SceneContentItem.RenderBounds`, preserve exact snapshot identity, provide deterministic rectangle queries and a conservative viewport query, and retain a linear-scan oracle.

Do not add a new project/assembly, third-party spatial package, persistent index, database/schema change, generic query framework, scheduler, event bus, worker pool or cross-viewport cache.

**Do not integrate culling into the production renderer in G2.** G2 produces and verifies the candidate query. G5 remains the production renderer integration gate and owns the final indexed-versus-unculled pixel-equivalence acceptance. This resolves the duplicated/overlapping acceptance wording between Taskbook V0.5 G2 and G5 without pulling G5 forward.

## 2. Baseline verification

The current default branch is `master`; its exact head is `9f540ed7a8df7704eb5ed2e7f044841c442d5b48`. No open pull requests were returned by the repository's open-PR query.

The exact master commit has successful Windows CI workflow run [47638569679](https://github.com/luqizheng/worldview/actions/runs/47638569679):
- `windows-latest / Debug`: Restore, Build and Test succeeded.
- `windows-latest / Release`: Restore, Build and Test succeeded.

This is the baseline verification only. It is not G2 implementation evidence. macOS remains deferred until after V1.0 under the current product decision.

## 3. Source-backed findings

### 3.1 Immutable scene and identity

- `WorldView.Presentation.Scene.SceneSnapshot` owns immutable layer collections and exposes `ContentIdentity`, `SnapshotVersion`, `GeometryBounds` and `RenderBounds`.
- `SceneLayer` owns an immutable item array.
- `SceneContentItem` is immutable and exposes stable `ItemId`, `ContentFingerprint`, `GeometryBounds` and `RenderBounds`.
- The integrated formal content families are Point, Line and Polygon.
- `SceneAssembler.AssembleContent` validates canonical item IDs, rejects duplicate IDs, validates item provenance/style and enforces deterministic Polygon → Line → Point / ObjectId / ComponentId source order.
- SCID/2 is the authoritative content identity for formal content snapshots. SCID/1 is the source-free blank-scene identity.
- `SceneSnapshot.SnapshotVersion` is allocated by the per-viewport publisher and is a publisher-lifecycle counter, **not** a content version. There is no separate content-version property. The index must not invent one or use SnapshotVersion as a content-identity tuple member.

### 3.2 Bounds

- `SceneContentItem.RenderBounds` is already conservative relative to the formal geometry bounds and the current STYLE-01 marker/stroke footprint.
- `SceneBounds` is immutable and finite; it provides Empty, construction, Expand and Union. It currently has no rectangle-intersection operation.
- The index should use RenderBounds, not GeometryBounds. False positives are acceptable; false negatives are not.
- Rectangle intersection must be inclusive at touching edges.
- Empty bounds are skipped explicitly. Empty scenes produce an empty index and empty query result.

### 3.3 Renderer behavior

- `MapSceneRenderer.DrawSnapshotContent` currently traverses the Map Geometry layer, sorts layers by explicit Order, then draws Polygon → Line → Point.
- G2 must not change production rendering or draw order.
- G5 must filter the existing ordered traversal using the G2 candidate set, rather than draw in index traversal order.

### 3.4 Ownership and lifecycle

- `MapViewportBinding` is the existing per-viewport owner of `ViewportPresentationRuntime` (Publisher + Coordinator), frame capture and the stateless renderer.
- `ViewportFrameInput` captures one immutable snapshot reference, viewport dimensions, render scaling, camera values and viewport generation.
- `SceneSnapshotPublisher.Current` is an atomic snapshot reference. Published snapshot logical data remains valid while referenced, even after publisher disposal.
- Binding Detach is temporary and does not close the runtime. RequestClose is terminal and closes the coordinator, publisher and renderer.
- The content preparation path includes asynchronous Asset loading and uses `ConfigureAwait(false)`; the continuation must not be assumed to be the UI thread. The coordinator currently performs assembly and final publication under its per-viewport gate, so an expensive index build must not be inserted into that critical section.
- No spatial index or viewport culling implementation exists in the production tree at this baseline.

## 4. G2 implementation decisions

### 4.1 Index ownership and scope

- Add one concrete snapshot index in the existing `WorldView.Presentation` project; do not add a new assembly.
- Index only formal `SceneContentItem` entries in `SceneLayerIds.MapGeometry`. Do not index the background or unrelated presentation-only layers.
- Each entry retains the original immutable item reference, stable ItemId, ContentFingerprint and RenderBounds.
- The index is derived, immutable and disposable by dropping references. It owns no native resources and does not require an IDisposable lifecycle.
- Do not add a global cache or cross-snapshot cache framework. G2 exposes an immutable index bound to its source snapshot; any later owner integration remains a G5 concern.

### 4.2 Exact snapshot binding

The index is bound to the exact source `SceneSnapshot` object and its `ContentIdentity`. Query use must verify the exact snapshot reference as well as the content identity. This prevents accidental reuse for a separately published snapshot that happens to carry the same SCID.

Do not use `SnapshotVersion` as a content version. It may be included in diagnostics only. Do not create a synthetic content-version field.

### 4.3 Deterministic query contract

- Provide map-space rectangle query using each entry's RenderBounds.
- Use inclusive overlap comparisons so edge-touching bounds are retained.
- Return each candidate once.
- Query results must have deterministic ordering independent of dictionary/hash/tree traversal. Use stable ItemId ordinal ordering for the query result; production rendering must separately preserve its existing layer/type draw ordering.
- The deterministic linear query is the G2 implementation and is compared against an independent test-side oracle.
- A query against an empty scene or empty rectangle returns no candidates.
- If the viewport rectangle cannot be safely derived (invalid dimensions, camera, zoom, scaling or numeric overflow), fail open by returning all indexed content candidates; never turn a numeric edge case into a false negative.

### 4.4 Viewport query

Derive the visible map-space rectangle from the captured `ViewportFrameInput` and its camera transform, not from mutable ViewModel state. Transform all four viewport corners through the inverse camera transform and form their conservative map-space AABB. The current `ViewportTransform` is axis-aligned with pan and uniform zoom and exposes no rotation input; do not add a synthetic rotation parameter or runtime rotation assertion. Four-corner derivation is a conservative helper shape that remains suitable if rotation is introduced in a separately reviewed future change.

RenderBounds already includes the current marker/stroke footprint. Add a small conservative antialiasing guard in device-pixel space, converted through the captured zoom and render scaling, and pin the guard with edge-pixel tests. If the guard cannot be represented safely, fall back to all candidates.

### 4.5 Index algorithm and measurement

G2 implements a deterministic linear scan over immutable entries. This is the production G2 query implementation and the correctness oracle; it is not merely a temporary placeholder for a tree.

Measure build time, query latency, candidate count and allocated memory at 1k, 10k and 100k items. Include uniform, clustered/dense and long-extent distributions, plus a deterministic dense fixture built from the production Point/Line/Polygon scene-item types. Keep the existing real-content Desktop E2E fixture as a correctness integration control; it is not a representative dense workload.

Do not implement Sorted-X, BVH, R-tree or another spatial structure in G2. If measurements later show that the linear implementation misses a justified frame/query budget, propose the simplest alternative in a separately reviewed follow-up, including build cost and memory. If no material problem is demonstrated, retain linear scanning. Do not add a third-party package.

Performance measurements are diagnostic evidence, not brittle timing-based CI pass/fail tests.

### 4.6 Minimal snapshot ownership and query lifecycle

The index is immutable, map-space and bound to one exact `SceneSnapshot` object plus its `ContentIdentity`. It owns no native resources; its lifetime is ordinary managed-object reachability. A caller must verify `ReferenceEquals(frame.Snapshot, index.SourceSnapshot)` and matching ContentIdentity at the query/draw entry point. `SnapshotVersion` and `ViewportGeneration` are not index identity fields and are not copied into query results.

G2 builds the index synchronously from the already-published immutable snapshot, outside any coordinator publication gate. It introduces no background task, cancellation token, in-flight-build state, install race, scheduler or extra cache framework. G2 does not specify a Binding cache or installation point. A future G5 integration may let the existing viewport owner retain one reference to the index for its current snapshot; replacing that reference naturally releases the previous derived index. A missing or mismatched index uses the single fail-open path: return all content candidates.

If later measurements demonstrate that synchronous construction exceeds a justified UI budget, asynchronous construction may be proposed as a separate, evidence-backed follow-up before renderer integration. Cancellation/supersession/close-install tests are deferred with that proposal.

## 5. G2 implementation sequence

1. Reconfirm exact master HEAD and the source facts above at implementation start.
2. Add one immutable snapshot-scoped index in the existing Presentation project, with deterministic linear inclusive-AABB query over RenderBounds.
3. Add an independent test-side linear oracle and deterministic candidate ordering checks.
4. Add exact-snapshot reference + ContentIdentity validation; do not use SnapshotVersion or ViewportGeneration as index/query identity.
5. Add viewport-to-map conservative query region, numeric fail-open behavior and the single device-pixel antialias guard.
6. Add empty-scene, empty-bounds, edge-touch, identity-mismatch and numeric-boundary tests. No async build/cancel/install lifecycle tests in G2.
7. Run the 1k/10k/100k measurement matrix (diagnostic only) and record that G2 retains linear scanning; any alternative requires a separate evidence-backed review.
8. Run full Windows Debug/Release Restore, Build and Test on the exact implementation HEAD; obtain independent technical review before integration.

## 6. Required tests and acceptance

- Empty SCID/1 blank snapshot and empty SCID/2 content snapshot.
- Point, Line and Polygon RenderBounds, including long line and large polygon extents.
- Inclusive edge-touch, containment, disjoint and overlapping rectangles.
- Indexed query set equals the linear oracle for deterministic randomized fixtures.
- Deterministic query order across repeated builds and independent collection/dictionary insertion order.
- Exact snapshot reference mismatch is rejected even if SCID is equal; SnapshotVersion is not treated as content identity.
- Viewport pan/zoom/resize/DPI, all four inverse-transformed corners, antialias margin and invalid numeric inputs.
- No false negatives at viewport edges; unsafe query construction falls back to all candidates.
- Build/query/memory measurements at 1k/10k/100k plus dense/clustered and long-extent distributions; measurements do not impose timing-based CI thresholds.

**G2 exit:** immutable exact-snapshot linear index/query is correct, deterministic, conservative and independently reviewed. The production renderer remains uncullled. No async build lifecycle or alternative tree structure is required for G2.

**G5 exit:** production renderer consumes the G2 query while preserving layer and Polygon → Line → Point order, and indexed output is pixel-identical to the uncullled reference path.

## 7. Explicit non-goals

- G3 hit testing, G4 snap proposals, G5 production renderer integration.
- Curve projection/indexing; PRA-03 V1 remains limited to integrated Point/Line/Polygon scene items.
- Domain/Core Domain changes, formal geometry edits, persistence, schema, migrations or project-format changes.
- Persistent SQLite R*Tree, cross-session/global cache, GIS/CRS catalog, third-party spatial dependency.
- LOD, batching, tiles, terrain, GPU hit testing or generic cache framework.
- macOS work before V1.0.
- Generalized scheduler, event bus, worker pool, distributed coordination or multi-user locking.

## 8. Independent review disposition and remaining gate

The independent fresh-clone review returned **APPROVED_WITH_FOLLOW_UP**. Its follow-ups have been incorporated into this revision and Taskbook V0.5:
- G2 owns linear rectangle/viewport query correctness, deterministic ordering, conservative candidate completeness and exact-snapshot binding.
- G5 owns production renderer integration, preservation of existing draw order and indexed-versus-unculled pixel equivalence.
- G2 uses synchronous construction and a single fail-open path. Async build/cancellation/install lifecycle, ViewportGeneration query-result checks, Sorted-X and BVH are excluded unless a later measurement-backed review admits them.
- The current transform exposes no rotation input; no runtime rotation assertion or synthetic rotation input is added.

The baseline note that no open PRs were returned refers only to the audit instant before PR #118 was opened.

**Remaining gate:** this is still design and implementation preparation only. It does not authorize production source changes, G3–G5, or merge of an implementation. A separate explicit product-owner authorization is required before G2 production implementation begins.


## 9. Product-owner authorization update — 2026-12-06

The product owner has now explicitly authorized G2 production implementation. This authorization supersedes the former “production implementation not authorized” statements in this preparation record, but does not change its technical design or independent review verdict.

Implementation branch: `feat/pra-03-g2-spatial-index`, created from master `57736812060fffbeddf49f5c953bbe3f9ab43df0`. Master baseline CI run `47646199498` completed successfully.

Proceed only with the minimum G2 design in §§4–6. G3–G5 remain blocked and unauthorized. Production Renderer integration remains G5-only.
