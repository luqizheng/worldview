# PRA-03 G0 — Current-Master Source Audit

- Date: 2026-12-04
- Work package: PRA-03 — Projection, Spatial Index and Geometry Interaction
- Audit baseline: master at 012f0b75e3a8dc5304c605ab1af733bcbbe61e49
- Taskbook: docs/map-engine/PRA-03-IMPLEMENTATION-TASKBOOK-v0.3.md (blob 9a3cc7dceba655b51494f390af945432b8f6a6c3)
- Governing plan: plan.md (blob d0510269e3a1aff8b6a0d071f9d6cef54edf8a90)
- Audit type: source/document/test inspection; no production files changed and no local build/test execution is claimed.
- Result: **G0 SOURCE INSPECTION COMPLETE — READY FOR INDEPENDENT REVIEW WITH FOLLOW-UP**
- Implementation gate: **G1 NOT AUTHORIZED** until this report is independently reviewed/accepted and G0-P2-01 is dispositioned.

## 1. Executive result

The V0.3 taskbook is substantially aligned with the current integrated source. The audit confirms:

1. Scene content identity is represented by SCID/2 and authoritative source identities. SceneSnapshot.SnapshotVersion is a publisher-lifecycle counter, not a content version.
2. The renderer uses Skia EvenOdd polygon fill. The ScenePolygonRings XML comment is stale and contradicts nested-ring parity semantics.
3. The current camera is axis-aligned pan plus one uniform zoom value. It has no rotation or non-uniform scale.
4. The formal scene projector supports only the integrated Point, Line and Polygon content cases. Domain geometry vocabulary includes curve, but the projector rejects unsupported type/role/family combinations. Curve deferral is correct.
5. No production spatial index, viewport culling, geometry hit-test or snap-proposal implementation exists in the current tree. The renderer still traverses all map-geometry items.
6. The current Local Cartesian default helper checks important semantic fields, but its validation does not prove the entire record is the canonical built-in definition. This is a concrete pre-G1 follow-up.

The audit does not authorize production implementation. The next required action is independent review of this report. The canonical Spatial Reference predicate must be made exact before G1 implements identity mapping; the stale polygon comment must be corrected in a separate documentation-only reviewed change before G3.

## 2. Source baseline and evidence inventory

All source references below were fetched from exact audit baseline 012f0b75e3a8dc5304c605ab1af733bcbbe61e49. Blob SHAs are recorded for independent re-verification.

| Area | Source path | Blob SHA | Key lines |
|---|---|---|---|
| Snapshot identity/version | WorldView/src/WorldView.Presentation/Scene/SceneSnapshot.cs | ecfeb0ce570e0e1b1423e4decd777b50cb96277a | 51–65, 98–126, 160–161 |
| Polygon ring model | WorldView/src/WorldView.Presentation/Scene/SceneContentModel.cs | 49fb6178b4655417c1e957dc9dc57504b79f055e | 158–180 |
| Content projection | WorldView/src/WorldView.Presentation/Projection/MapSceneContentProjector.cs | 943f1a27579d2f0310f7c6b75e7ca12c129216cf | 289–335 |
| Snapshot publisher | WorldView/src/WorldView.Presentation/Publication/SceneSnapshotPublisher.cs | 0885d8cd536c72bfbfbf129e194b6b00c35253a2 | 10–18, 28–39, 125–145, 261–325 |
| Request lifecycle | WorldView/src/WorldView.Presentation/Publication/PresentationRequestCoordinator.cs | 71b9ddb9417d132c6b5e6ab64f39d7d04cdbb5e2 | 153–216, 425–546 |
| Source capture | WorldView/src/WorldView.Application/UseCases/ReadMapSceneProjectionSourceUseCase.cs | bd82ff7e570624d388b9ec221ebbf9ffd3dd9149 | 36–58, 135–164 |
| Spatial Reference rules | WorldView/src/WorldView.Domain/Maps/SpatialReferenceDefinition.cs | 2ae62f99de06ca43a38bf5f8c435f8ff41a21fab | 73–127, 163–215, 242–274 |
| Spatial Reference service | WorldView/src/WorldView.Domain/Maps/SpatialReferenceServices.cs | 5f1bac1a29f104e00c11ad6d40ad9332d7fd64d0 | 12–41 |
| Projection source DTOs | WorldView/src/WorldView.Application/Abstractions/MapSceneProjectionSource.cs | 2c5263bf78a27d4d2fe669e7c0b8d1340a857128 | 38–80, 118–160, 245–277 |
| Geometry vocabulary | WorldView/src/WorldView.Domain/Geometry/GeometryRules.cs | 9cf3cfba5e85f7e547257773eeaa3b5dc2822583 | 23–26, 59–64 |
| Renderer | WorldView/src/WorldView.Desktop/Rendering/MapSceneRenderer.cs | aef3057bf5192a0d2ada60447864cb5726a70d51 | 35–75 |
| Camera transform | WorldView/src/WorldView.Desktop/Rendering/ViewportTransform.cs | 49459fcec7b17e7c1e5a2e7a48530a45f24f81b9 | 10–17, 26–60, 62–98 |
| Frame capture value | WorldView/src/WorldView.Desktop/Rendering/ViewportFrameInput.cs | c060d0f8b4510fbf2fb07fc26e11a2b917764761 | 13–32 |
| Viewport lifecycle | WorldView/src/WorldView.Desktop/Rendering/MapViewportBinding.cs | b2ebef0f7a902c425010f1deb77c298da2a5a393 | 1–80, 811–830 |
| Projector tests | WorldView/tests/WorldView.Presentation.Tests/Projection/MapSceneContentProjectorTests.cs | 14766244dee26764dd3c81f30585cbf202fbf2fd | 55–180 |
| Renderer pixel tests | WorldView/tests/WorldView.Desktop.Tests/Presentation/MapSceneRendererPixelTests.cs | 5bf42603180650906860c0d49f8aa9c6a6140281 | 185–260 |
| Publisher tests | WorldView/tests/WorldView.Presentation.Tests/Publication/SceneSnapshotPublisherTests.cs | 458a568fa2185061120998ea8aa5108daca9ee93 | 1–80 |
| Spatial Reference rule tests | WorldView/tests/WorldView.Domain.Tests/Maps/SpatialReferenceRulesTests.cs | cafd7da044f571c13d938bf6e3c32280ac088486 | 150–185 |

## 3. G0 audit matrix

### 3.1 Coordinate spaces and projection boundary

**Observed implementation**

- Domain geometry is validated and represented through typed geometry payloads; the content projection source carries the full validated Spatial Reference snapshot, including ID, version, kind, unit, axis order, dimension, domain, wrap behavior, precision profile, parameters, measurement capabilities, provenance and fingerprint.
- MapSceneContentProjector converts supported exact geometry coordinates into presentation ScenePoint values (map-space binary64).
- ViewportTransform uses Avalonia Point for both its world/map argument and screen/logical-pixel argument. Its operations are direct pan/uniform-zoom camera transforms, not CRS projection.
- Render scaling is applied at the renderer/device boundary; the renderer documents binary64 preservation through map-to-logical conversion.

**Gap:** the current source does not provide the distinct compile-time non-interchangeable coordinate types required by G1. Domain/map/viewport-logical/device spaces are described in contracts, but the existing camera API still accepts the same Avalonia Point type for world and screen coordinates.

**Disposition:** G1 must introduce distinct coordinate types and one explicit projection adapter boundary. Do not implement a general CRS engine or infer Geographic/Projected semantics. Current authoritative data supports a narrow Local Cartesian path only.

### 3.2 Supported geometry families and curve deferral

- GeometryRules.KnownFamilies includes curve.
- MapSceneContentProjector.CreateItem has explicit branches for POI/Point, River/LineString and Landmass/Polygon/MultiPolygon. Its default branch rejects unsupported type/role/family combinations.
- No curve branch or flattening path exists in the projector.
- Existing projector tests cover the closed Point/Line/Polygon M1 set and unsupported Object Types failing closed.

**Disposition: PASS.** V0.3 correctly defers curves. Domain vocabulary acceptance is not equivalent to scene projection/render support. No curve flattening or silent omission may be added to PRA-03.

### 3.3 Snapshot identity and version semantics

- SceneSnapshot.SnapshotVersion is assigned by the per-viewport publisher. AllocateCandidateVersion increments a publisher-owned counter; TryPublish enforces monotonicity against the publisher's last published version.
- SceneSnapshot.ContentIdentity is a separate SCID value. SCID/2 is validated against the captured PresentationContext, MapInitialStateContentIdentity and SpatialReferenceDefinitionIdentity.
- MapInitialStateContentIdentity is Project + Map + active Initial State revision identity.
- SpatialReferenceDefinitionIdentity is Project + Spatial Reference ID + definition version + definition fingerprint.
- ReadMapSceneProjectionSourceUseCase explicitly documents CursorVersion as a coherence token only; it is not copied into semantic identity.
- ViewportFrameInput separately carries ViewportGeneration.

**Disposition: PASS.** A future snapshot-derived index must bind to exact SceneSnapshot.ContentIdentity (SCID), not SnapshotVersion, publisher object identity or source CursorVersion. Interactive query results must additionally capture the viewport generation relevant to the request. No synthetic content-version member is justified by current source.

### 3.4 Spatial Reference canonical-default predicate

**Canonical factory facts**

SpatialReferenceRules.CreateDefaultLocalCartesian(projectId, mapId, nowUtcMs) creates:
- ID local-cartesian-2d-world-unit-{mapId:N};
- definition version 1;
- kind LocalCartesian;
- unit world-unit;
- axis order XY;
- dimension 2;
- valid domain {};
- wrap behavior None;
- no vertical reference and no precision profile;
- definition parameters {"origin":"map-local"};
- empty measurement capabilities;
- built-in provenance {"kind":"builtin","name":"WorldView default"}.

The fingerprint payload includes project ID, Spatial Reference ID, definition version, kind, unit, axis, dimension, valid domain, wrap behavior, vertical reference, precision profile, definition parameters, measurement capabilities and provenance. It does not include CreatedAtUtcMs, so a canonical expected fingerprint can be recomputed for the same Project/Map without timestamp ambiguity.

**Current validation gap — G0-P2-01**

SpatialReferenceRules.ValidateDefaultLocalCartesian(definition, mapId) first calls Validate(definition), which verifies that the fingerprint matches the record's own contents. It then checks the expected map-bound ID and selected semantic fields (kind, unit, XY, dimension 2, wrap None, null vertical reference/profile, empty valid domain and map-local parameters).

It does **not** compare the record fingerprint with the fingerprint of a freshly constructed canonical default. It also does not require definition version 1, empty measurement capabilities or canonical built-in provenance. Therefore, a self-consistent record with the expected map-bound ID and checked semantic fields but altered unchecked canonical fields can pass this helper. This is a validation-completeness gap, not evidence that the current immutable Map-creation path routinely produces such a record.

The current scene source-capture path calls SpatialReferenceService.FindDefinition, which calls SpatialReferenceRules.Validate (self-fingerprint validation); it does not call ValidateDefaultLocalCartesian. Existing SpatialReferenceRulesTests cover canonical factory output and generic self-fingerprint validation, but contain no direct test that ValidateDefaultLocalCartesian rejects altered definition version, measurement capabilities or provenance.

**Required disposition before G1 identity mapping**

Use a strict canonical predicate. Recommended exact check: construct the expected default with CreateDefaultLocalCartesian(actualProjectId, actualMapId, actualCreatedAtUtcMs) and require the authoritative definition fingerprint to equal that canonical fingerprint, in addition to verifying the Map binding and identity tuple. Alternatively strengthen ValidateDefaultLocalCartesian to perform that comparison and add negative tests for changed definition version, measurement capabilities and provenance. Keep NotConfigured unchanged and never synthesize a Configured identity.

**Severity: P2.** G0 may proceed to independent review, but G1 identity mapping must not rely on the current helper alone until this is closed.

### 3.5 Polygon fill semantics and stale comment

- MapSceneRenderer.DrawPolygonItem creates each polygon path with SKPathFillType.EvenOdd.
- ScenePolygonRings.cs still says “ring zero is exterior and remaining rings are holes.”
- Under EvenOdd, nested rings alternate fill state by parity; a third nested ring is filled again. The comment's fixed shell/hole description is therefore not generally true.
- Current renderer pixel tests prove the basic one-ring filled polygon path. The inspected tests do not yet include a three-level nested-ring parity fixture.

**Disposition**
- N2 is reflected correctly in the V0.3 G3 wording.
- N3 remains an outstanding documentation-only correction. Correct the XML comment in a separate reviewed documentation-only change before G3 implementation; do not change geometry behavior in that correction.
- G3 must add nested-ring fixtures (including three levels) that compare analytic EvenOdd parity with renderer pixels. Stroke-boundary distance remains separate from fill containment.

### 3.6 Camera and frame capture

- ViewportCamera contains only CenterX, CenterY and one Zoom.
- ViewportTransform.WorldToScreen/ScreenToWorld are axis-aligned formulas; Pan and ZoomAt update only center and the one zoom scalar.
- There is no rotation or non-uniform scale field or transform path in the current camera model.
- ViewportFrameInput captures snapshot reference, viewport width/height, render scaling, camera X/Y, zoom and viewport generation.
- MapViewportBinding.CaptureFrame documents that Avalonia invokes Render on the UI thread and performs one synchronous frame-value capture there.

**Disposition: PASS.** V0.3 accurately describes the current pan + uniform zoom, axis-aligned camera. A future rotation feature requires a separately reviewed change and conservative bounds from all inverse-transformed viewport corners.

### 3.7 Renderer, index, culling, hit testing and snapping

- The renderer filters the Map Geometry layer, orders layers by Order, then draws all polygons, all lines and all points in separate passes.
- Polygon, Line and Point ordering is therefore part of the current renderer behavior and must be preserved by culling.
- No spatial index, viewport culling service, narrow-phase geometry hit-test service or snap-proposal service was found in the current production source tree.
- Current tests provide renderer pixel baselines, including basic polygon rendering, overlap ordering and large-coordinate binary64 transform behavior. They do not yet provide index/oracle, nested-ring, hit-test or snap-proposal evidence.

**Disposition: PASS as an implementation gap.** These are PRA-03 deliverables, not regressions in the admitted baseline. The first index remains derived/disposable and snapshot-scoped. Keep a deterministic linear-scan oracle; do not choose a complex index before measurement. Culling must preserve existing layer and Polygon → Line → Point draw ordering and achieve pixel equivalence.

### 3.8 In-process lifecycle and thread boundary

- The publisher is per viewport; its source comments specify a serialized single-writer publication path and lock-free atomic snapshot reads.
- The coordinator performs source capture synchronously before starting the asynchronous Asset preparation task. The preparation path awaits with ConfigureAwait(false); therefore its continuation is not guaranteed to return to the UI synchronization context.
- The renderer frame is captured synchronously by MapViewportBinding.CaptureFrame on Avalonia's UI render path.
- The current snapshot and its scene content are immutable after publication.
- No index implementation exists, so there is no current index-build thread to report.

**Disposition: PASS_WITH_FOLLOW_UP.** G2 must choose and document one bounded in-process index-build lifecycle using immutable captured snapshots, cancellation/close semantics and freshness checks. Do not assume the async preparation continuation is the UI thread. Do not introduce a scheduler, worker pool, event bus or generalized concurrency infrastructure. Benchmark before deciding whether index construction can remain synchronous at the chosen boundary.

## 4. Contract reference and authority map

The following documents are the exact current repository references inspected for PRA-03. A working/recommended contract is not an adopted Domain descriptor or proof of runtime implementation.

| Contract | Exact repository path / version | Current status and authority |
|---|---|---|
| Coordinate reference, precision and measurement | docs/map-editor/world-view-me-05-04-coordinate-reference-precision-and-measurement-contract-v0.1.md | V0.1, Recommended V1 contract; useful coordinate/measurement guidance, not a GIS-library mandate |
| ME-05 cross-architecture integration | docs/map-editor/world-view-me-05-06-cross-architecture-integration-review-v0.5.md | V0.5, design review baseline; formal spatial authority is Core Domain, deterministic derived computation is Map Engine |
| Query freshness | docs/map-editor/world-view-me-06-c-spatial-query-freshness-v0.1.md | V0.1 working baseline; defines query-context/request freshness but explicitly does not freeze an index implementation |
| Candidate review | docs/map-editor/world-view-me-06-e-candidate-review-and-selection-contract-v0.1.md | V0.1 working baseline; review/selection/authorization lifecycle, not an index or renderer contract |
| Shared interaction/tool plan | docs/map-editor/world-view-me-06-shared-interaction-and-tool-contracts-v0.3.md | V0.3 specialist workstream scope/design plan; does not authorize Domain descriptors, Commands, schemas, APIs or renderer contracts |
| Unified spatial operations | docs/map-editor/world-view-me-08-06-unified-spatial-operations-model-v0.1.md | V0.1 product/editor integration working baseline; explicitly does not register Domain types, Commands, schemas or APIs |
| ME-08 cross-architecture handoff | docs/map-editor/world-view-me-08-08-cross-architecture-integration-review-and-implementation-handoff-v0.1.md | V0.1 integration review/implementation handoff; not a Domain adoption artifact |

Authority precedence:
1. Adopted Core Domain descriptors, validators, Commands and persistence contracts decide formal capability.
2. Current Domain/Presentation source and tests decide what is implemented.
3. ME-05/Map Engine contracts govern spatial computation and derived evidence.
4. ME-01/ME-06 govern shared interaction, query freshness and proposal/review lifecycle.
5. ME-08 composes those capabilities into editor workflows; it cannot broaden Domain authority.

No cited working contract overrides current source or creates missing runtime capabilities.

## 5. Gap and gate matrix

| Gate area | Current evidence | G0 disposition | Required before/within implementation |
|---|---|---|---|
| Typed coordinate spaces | Scene map-space double + Avalonia Point reused for world/screen | Gap confirmed | G1 distinct compile-time coordinate types |
| Local Cartesian identity | Canonical factory exists; validator does not compare complete canonical fingerprint | **P2 follow-up** | Strict canonical fingerprint predicate before G1 identity mapping |
| Other CRS/projection | No executable general projection path | Correctly unsupported | Fail closed; no invented CRS |
| Curve | Domain vocabulary includes curve; projector rejects it | Correctly deferred | Separate work package |
| Snapshot identity | SCID/2 plus authoritative source identities | Pass | Bind index to SCID |
| Snapshot version | Per-publisher lifecycle counter | Pass | Never use as content version |
| Camera | Pan + uniform zoom, axis-aligned | Pass | No rotation assumption |
| Polygon fill | Renderer EvenOdd; stale ring comment | P3 documentation follow-up | Separate comment-only reviewed change before G3 |
| Nested polygon fixtures | No 3-ring parity fixture found | Missing planned evidence | Add G3 analytic + pixel fixtures |
| Spatial index/culling | Not present | Planned implementation gap | G2 index + linear oracle + pixel equivalence |
| Hit test/snap | Not present | Planned implementation gap | G3/G4 typed results/proposals |
| Thread/lifecycle | Per-viewport publisher, async preparation, UI frame capture | Pass with G2 follow-up | Choose bounded in-process build lifecycle; no new infrastructure |
| ME-05/06/08 authority | Exact versions and status recorded above | Pass | Respect normative vs recommended/working status |

## 6. Required finding dispositions

### G0-P2-01 — Canonical Local Cartesian validation is not complete

**Finding:** ValidateDefaultLocalCartesian validates a self-consistent fingerprint and selected semantic fields, but does not compare the full fingerprint to the canonical default record. It omits explicit checks for definition version, measurement capabilities and built-in provenance. The active scene source-capture path validates the record's own fingerprint but does not call the canonical-default validator.

**Required:** before G1 identity mapping, compare against the canonical default fingerprint for the exact Project/Map or strengthen the Domain validator and add negative tests. Verify the Map binding and SCID source identity remain consistent. No guessed fallback.

### G0-P3-01 — Stale polygon XML comment

**Finding:** source comment at SceneContentModel.cs:158 says ring zero is exterior and remaining rings are holes, while renderer at MapSceneRenderer.cs:75 uses EvenOdd.

**Required:** separate documentation-only reviewed change before G3. No geometry behavior change.

### G0-P3-02 — Nested-ring test coverage

**Finding:** existing pixel tests cover basic single-ring polygons but no three-level nested EvenOdd parity.

**Required:** G3 adds three-level nested-ring analytic and pixel fixtures, and tests boundary stroke separately.

### G0-P3-03 — Index build lifecycle decision

**Finding:** no index exists. Current source preparation may resume after ConfigureAwait(false); frame capture is UI-thread-bound.

**Required:** G2 explicitly selects a bounded in-process build point and records cancellation, close, snapshot freshness and thread assumptions. Do not build assumptions around a UI synchronization context that the async continuation does not guarantee.

## 7. Final gate statement

**G0 source inspection is complete for exact master baseline 012f0b75e3a8dc5304c605ab1af733bcbbe61e49.**

Status is **READY FOR INDEPENDENT REVIEW WITH FOLLOW-UP**, not independently accepted. The reviewer should specifically challenge G0-P2-01 against actual Domain creation, validation and persistence paths.

- G1 remains blocked until this G0 report is independently reviewed/accepted and the canonical identity predicate is closed.
- G2 must record the in-process index construction boundary before choosing an index.
- The stale polygon comment must be corrected in a separate reviewed documentation-only change before G3.
- No production implementation, schema change, macOS work, generalized concurrency infrastructure or scope expansion is authorized by this audit.


## 8. Audit-author disposition addendum — R1-P2-01 / R1-P2-02 (2026-12-04)

This addendum supersedes the single-branch wording in §3.4's “Required disposition” and clarifies the admission predicate for G1. The original source-audit observations and evidence inventory above remain unchanged.

### 8.1 R1-P2-01 — strengthen the bare canonical-default validator

The Domain canonical-default validator must prove the complete bare built-in definition, not merely that a record is internally self-consistent:

- Validate the record's own fingerprint and require equality with a freshly constructed `CreateDefaultLocalCartesian(actualProjectId, actualMapId, actualCreatedAtUtcMs)` canonical fingerprint. The factory's fingerprint is timestamp-independent, as established in the audit.
- Require the canonical map-bound SpatialReferenceId, `DefinitionVersion == 1`, LocalCartesian, `world-unit`, XY, Dimension=2, WrapBehavior=None, null vertical reference and precision profile, canonical empty valid-domain/parameters values, empty `MeasurementCapabilitiesJson`, and exact built-in default `ProvenanceJson`.
- The caller must separately require `definition.ProjectId == actualProjectId` and that the authoritative Map binding resolves to this exact definition identity. A helper that does not accept ProjectId must not be treated as proving Project binding.
- Add direct positive and negative tests. Negative cases must include altered version, capabilities, provenance, ProjectId/MapId binding, precision profile and a self-consistent recomputed fingerprint over non-canonical fields. A correct self-fingerprint alone is not proof of canonicality.

### 8.2 R1-P2-02 — two admissible identity-mapping branches

The G1 identity adapter may admit exactly one of the following machine-verifiable forms. Both branches must also satisfy the common frame constraints: ProjectId equals the actual Project; the authoritative Map binding points to this exact definition; the record's own fingerprint validates; Kind=LocalCartesian; CoordinateUnit=`world-unit`; AxisOrder=XY; Dimension=2; WrapBehavior=None; VerticalReferenceId=null; canonical valid-domain and map-local definition parameters; and no frame-semantic mismatch.

**Branch A — bare canonical built-in default**

- The complete R1-P2-01 predicate passes.
- SpatialReferenceId is `local-cartesian-2d-world-unit-{mapId:N}`; DefinitionVersion=1; PrecisionProfile=null.
- Measurement capabilities and built-in provenance exactly match the Domain factory output.
- The definition fingerprint equals the canonical factory fingerprint for the actual Project/Map.

**Branch B — structurally verified Profile Adoption descendant**

- PrecisionProfile is non-null and DefinitionVersion >= 2.
- MeasurementCapabilitiesJson remains exactly the canonical empty capabilities value; adoption must preserve the coordinate-frame semantics.
- SpatialReferenceId exactly matches `adopted-profile-{mapId:N}-v{version}-{digest16}`, where `digest16` is recomputed as the first 16 hexadecimal characters of SHA-256 over the exact stored ProvenanceJson bytes/text using the Domain's canonical encoding.
- ProvenanceJson must parse as the expected `profile-adoption/v1` schema; `source.mapId` must equal the current MapId in the required lowercase GUID “D” format. Reject unknown/invalid schema, malformed source, wrong MapId, wrong version or digest mismatch.
- The adoption record must preserve the common frame fields listed above. No inference from the presence of a PrecisionProfile alone is allowed.

The digest is an integrity linkage between the stored provenance and the adopted identity, not a secret-key signature or proof against a malicious actor who can rewrite both values. “Machine-verifiable descendant” here means the persisted Domain adoption shape and invariants are checked; do not describe the digest as cryptographic authorization.

**All other records fail closed.** In particular, a custom definition that merely shares the four familiar semantic values is not admitted. No guessed fallback, no synthesized `Configured` identity, and no change to `ProjectionDefinition.NotConfigured` semantics.

### 8.3 Required regression matrix before G1

At minimum, tests must prove:
- Branch A accepts the factory-produced bare default and rejects altered version, capabilities, provenance, ProjectId, MapId, precision profile and a self-consistent but non-canonical fingerprint.
- Branch B accepts a valid Profile Adoption result and rejects wrong digest, wrong MapId, malformed/foreign provenance schema, version below 2, capabilities mutation, missing profile and frame-field mutation.
- Unknown/ambiguous definitions fail closed.
- `ProjectionDefinition.NotConfigured` remains `NotConfigured`; the identity adapter does not synthesize `Configured`.

### 8.4 Gate disposition

PR #92 merged the independent R1 report with verdict `APPROVED_WITH_FOLLOW_UP`. G0 report acceptance is satisfied. **G1 remains NO-GO** until R1-P2-01 and R1-P2-02 are implemented as a documented/tested predicate, then independently reviewed and explicitly closed. This addendum authorizes only the documentation/taskbook clarification and P2 closure work; it does not authorize production implementation or G1.
