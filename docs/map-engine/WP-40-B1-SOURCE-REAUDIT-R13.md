# WP-40-B1 — R13 Source Re-Audit Report

- Date: 2026-12-02
- Repository: https://github.com/luqizheng/worldview
- Source baseline: master `5a6f26e80068a46a983b495955763719fa695700`
- Governing design: DESIGN-SCENE r13 identity amendment, accepted by independent contract review 01 on PR #72 branch
- Predecessor: WP-40-B1 source audit / contract conflict record in PR #70
- Disposition: **SOURCE RE-AUDIT COMPLETE — IMPLEMENTATION TASKBOOK MAY PROCEED; IMPLEMENTATION NOT AUTHORIZED**

This is a read-only source audit. It does not change production code, tests, project files, database schema, migrations, scripts or CI.

---

## 1. Baseline and repository state

- master is at `5a6f26e80068a46a983b495955763719fa695700`, the PR #69 merge baseline.
- PR #70 (source audit), PR #71 (identity amendment taskbook), and PR #72 (DESIGN-SCENE r13 integration) remain open, Draft and unmerged. The implementation taskbook is stacked on PR #72's branch so its design dependency remains explicit.
- The source code baseline has not changed as a consequence of PRs #70–#72; those branches are documentation-only.
- No historical-data or production compatibility obligations apply. This audit does not introduce migration or compatibility work.

## 2. Domain source authority — verified

### 2.1 Map Initial State

Relevant source:

- `WorldView/src/WorldView.Domain/Objects/MapInitialStateService.cs`
- `WorldView/src/WorldView.Domain/Objects/MapInitialStateRevisions.cs`
- `WorldView/src/WorldView.Domain/Persistence/ICoreDomainDatabase.cs`
- `WorldView/src/WorldView.Infrastructure/Persistence/CoreDomain/SqliteCoreDomainDatabase.Objects.cs`

Verified behavior:

1. `MapInitialStateService.ReadActiveState(database, projectId, mapId)` validates the Map and reads the active revision state through `FindMapInitialStateRevisionState`.
2. The database port documents that active revision, cursor and redo-child state are returned as one logical read. The SQLite implementation verifies the active revision snapshot and its content fingerprint, and verifies the revision's geometry-link set against the member manifests.
3. The returned source contains the immutable active revision identity, the active cursor identity/version, extent, and member snapshots. Member snapshots carry membership and placement payloads; geometry component manifests are embedded in the membership payload.
4. A cursor-version change can occur without changing the active revision. CursorVersion is therefore useful for read-consistency checks but is not a semantic content identity; SCID/2 correctly excludes it.
5. A new Map Initial State revision changes RevisionId and therefore changes MapInitialStateContentIdentity, even when the visible geometry happens to be identical.

Important boundary:

- `ReadActiveState` does not compose the active Map Spatial Reference definition.
- It does not read or hash the actual Asset bytes.
- The read path does not itself establish that every manifest is compatible with the Map's currently active Spatial Reference definition.
- The content-source read use case must perform these additional checks before returning a projection input.

### 2.2 Spatial Reference and Map binding

Relevant source:

- `WorldView/src/WorldView.Domain/Maps/MapRecords.cs`
- `WorldView/src/WorldView.Domain/Maps/SpatialReferenceDefinition.cs`
- `WorldView/src/WorldView.Domain/Maps/SpatialReferenceServices.cs`
- `WorldView/src/WorldView.Domain/Maps/SpatialReferenceAdoption.cs`
- `WorldView/src/WorldView.Infrastructure/Persistence/CoreDomain/SqliteCoreDomainDatabase.SpatialReferences.cs`

Verified behavior:

1. The Map record carries its active SpatialReferenceId and MapSpaceId. MapSpaceId is established as a Map-owned immutable identity; the r13 identity contract uses MapId as the scene anchor and does not duplicate MapSpaceId in SCID/2.
2. SpatialReferenceDefinition is an immutable definition record with an integer DefinitionVersion and a canonical SHA-256 DefinitionFingerprint.
3. The definition fingerprint covers semantic definition fields, including coordinate kind/unit/axis/dimension, valid domain/wrap and precision-profile identity/values, plus the other canonical definition parameters. It excludes incidental creation timestamp data.
4. Domain validation recomputes/checks the definition fingerprint and validates the immutable definition.
5. Map Spatial Reference adoption is a dedicated Domain workflow. Its persistence transaction re-reads and validates the expected Map binding, active Initial State revision/cursor, and related source facts before atomically inserting the adopted definition and changing the Map's active binding.
6. A successful adoption can change the active Spatial Reference identity while leaving the Map Initial State RevisionId unchanged. SCID/2 must therefore include the active SpatialReferenceId, DefinitionVersion and DefinitionFingerprint separately from the Map Initial State revision identity.
7. The default local Cartesian definition may be profile-free. A content projection with zero geometry manifests may use it; first-slice geometry requires an active precision profile and manifest/profile agreement.

### 2.3 Geometry manifests, Object Type pins and assets

Relevant source:

- `WorldView/src/WorldView.Domain/Objects/FirstSliceGeometryInsertionGate.cs`
- `WorldView/src/WorldView.Domain/Objects/ObjectRecords.cs`
- `WorldView/src/WorldView.Domain/Objects/ObjectRules.cs`
- `WorldView/src/WorldView.Domain/Geometry/GeometryAssetEnvelope.cs`
- `WorldView/src/WorldView.Domain/Geometry/GeometryPublicationRules.cs`
- `WorldView/src/WorldView.Domain/Registry/ObjectTypeRegistry.cs`
- `WorldView/src/WorldView.Domain/Assets/AssetRecords.cs`
- `WorldView/src/WorldView.Application/Abstractions/IAssetStore.cs`
- `WorldView/src/WorldView.Infrastructure/Assets/FileAssetStore.cs`

Verified behavior and implementation implications:

1. The first-slice insertion gate requires a registered Map object, valid membership, active Spatial Reference, a precision profile, and geometry manifests compatible with the active Spatial Reference and profile.
2. The Map Initial State read validates the revision/member and geometry-link integrity, but the content-source read must independently re-check each manifest against the active Spatial Reference identity and profile. Do not assume the revision read alone proves active-SR compatibility.
3. ObjectRecord pins ObjectTypeSemanticsId and ObjectTypeSchemaVersion at Bound. ObjectRules exposes ValidateKnownPin/registry validation. The active Map Initial State read does not call that pin validation as part of its normal snapshot return; the new content-source read must validate the stored pin before using a current ObjectTypeRegistry descriptor.
4. ObjectTypeRecord.TypeKey is the stable semantic key. DisplayName is mutable presentation metadata and is not a geometry projection input.
5. ObjectDefinitionRecord is a mutable current-definition row, not an immutable versioned source snapshot. Its current payload/hash must not be used to reconstruct first-slice scene geometry. Geometry comes from the immutable Map Initial State membership payload's component manifests and their referenced assets.
6. GeometryAssetEnvelope validates the envelope and exact coordinate tokens using the existing exact-decimal rules and precision profile, but its current public validation result is a facts/description result; it does not expose a typed coordinate payload for SceneItem construction. The implementation needs a reusable typed geometry reader that returns exact validated coordinate values, rather than reparsing JSON numbers through binary64 or a lossy decimal path.
7. IAssetStore.OpenReadAsync returns the content-addressed asset stream; the store read itself is not proof that the bytes still match the manifest hash.
8. VerifyAssetIntegrityUseCase and ValidateGeometryAssetEnvelopeUseCase perform persistence updates (integrity state / envelope validation evidence). They must not be called as side-effecting operations from a scene read/projection query. Extract or reuse pure validation helpers so the content read can hash the actual bytes, validate byte length and envelope/profile/manifest agreement, and fail closed without writing asset state.
9. The geometry manifest and asset content hash are part of the immutable Initial State revision source. The actual bytes must still be verified when loaded for projection; a missing/corrupt asset yields no partial scene.

## 3. Application and Desktop source state — verified

Relevant source:

- `WorldView/src/WorldView.Application/UseCases/AuthorFirstSliceGeometryUseCase.cs`
- `WorldView/src/WorldView.Application/UseCases/DeclareMapExtentUseCase.cs`
- `WorldView/src/WorldView.Application/Sessions/MapWorkspaceSession.cs`
- `WorldView/src/WorldView.Desktop/ViewModels/ProjectWorkspaceViewModel.cs`
- `WorldView/src/WorldView.Desktop/Rendering/MapViewportBinding.cs`

Verified behavior:

1. Current Application use cases include first-slice geometry authoring and Map Extent declaration; these can create a new active Map Initial State revision.
2. MapWorkspaceSession exposes a ContextSwitched lifecycle event for branch/time semantic changes. It does not expose a Map Initial State / active Spatial Reference source-change event.
3. No Application use case currently returns the r13 dual-source scene-content source snapshot. No Application-owned MapInitialStateContentIdentity or SpatialReferenceDefinitionIdentity exists in source.
4. No Application scene-content projection DTO or read-only asset-payload loader exists.
5. The Desktop workspace reacts to context changes and requests the current Presentation scene. It does not read active Map Initial State / Spatial Reference identities or refresh content after source-changing commands.
6. The current viewport request binding carries PresentationContext and viewport state; it has no SceneContentIdentity/source-snapshot input.
7. The r13 source freshness contract requires the Desktop host to synchronously invalidate old requests before a source-changing async command can allow an old candidate to publish, then read the new source identity and activate the new request immediately after a successful mutation. If a mutation fails after pre-invalidation, re-request the unchanged source so an uncommitted candidate is not lost. This can reuse the existing per-viewport request sequence and publisher gate; it does not require a general event bus or distributed concurrency framework.

## 4. Presentation and renderer source state — verified

Relevant source:

- `WorldView/src/WorldView.Presentation/Identity/WorldStateRevision.cs`
- `WorldView/src/WorldView.Presentation/Identity/PresentationContext.cs`
- `WorldView/src/WorldView.Presentation/Identity/PresentationContextFactory.cs`
- `WorldView/src/WorldView.Presentation/Identity/PresentationContextCanonicalizer.cs`
- `WorldView/src/WorldView.Presentation/Publication/PresentationRequestCoordinator.cs`
- `WorldView/src/WorldView.Presentation/Publication/SceneSnapshotPublisher.cs`
- `WorldView/src/WorldView.Presentation/Assembly/SceneAssembler.cs`
- `WorldView/src/WorldView.Presentation/Scene/SceneSnapshot.cs`
- `WorldView/src/WorldView.Presentation/Scene/SceneItems.cs`
- `WorldView/src/WorldView.Desktop/Rendering/MapSceneRenderer.cs`

Verified behavior and gaps:

1. WorldStateRevision currently has NotEvaluated and Evaluated(string). PresentationContextFactory supplies NotEvaluated and SceneAssemblerVersion 1 for the current M1 path. PresentationContextCanonicalizer schema 1 includes ViewportGeneration and must remain byte-identical.
2. No SceneContentIdentity/SCID2 implementation or Application-owned dual source identity types exist.
3. PresentationRequestCoordinator currently has one blank-scene preparation/assembler path. SceneAssembler supports the blank-scene v1 path; there is no content assembler v3 or content result schema 2.
4. SceneSnapshotPublisher tracks request sequence, ContextFingerprint and workspace semantic identity. It has no desired SceneContentIdentity gate. A source revision can change while ContextFingerprint remains the same, so the final publisher gate must also compare the candidate SceneContentIdentity.
5. SceneSnapshot currently carries context/fingerprint/version/layers/diagnostics; it does not carry SceneContentIdentity, GeometryBounds or RenderBounds.
6. SceneItems currently contains the base SceneItem shape and BlankBackgroundItem only. Point/Line/Polygon content item types, SceneItemSource provenance, per-item ContentFingerprint, style and bounds types are not implemented.
7. MapSceneRenderer currently renders the background and a separate Desktop ViewportDemoScene fixture. It does not render real SceneSnapshot content items. The demo fixture is not a substitute for the Presentation content pipeline and must remain separate until real-content acceptance.
8. The r13 content assembly must use context SceneAssemblerVersion 3. Its background subsystem result has result schema v1 and shares the content request's exact ContextFingerprint; it is not a standalone SCID/1 identity. The content result uses schema v2 / SCID/2.
9. The existing PresentationRequestCoordinator and SceneSnapshotPublisher already provide a per-viewport request sequence, cancellation and serialized publication gate. Extend these rather than adding a generic worker pool, event bus or multi-user concurrency subsystem.

## 5. Existing test coverage and gaps

Relevant existing test families include:

- Map Initial State revision/fingerprint/member/geometry-link rules;
- FirstSliceGeometryInsertionGate and geometry/asset envelope validation;
- Spatial Reference definition/rules/adoption transaction;
- asset integrity and geometry publication;
- ObjectRules and ObjectTypeRegistry pin validation;
- PresentationContext and ContextFingerprint schema-1 vectors;
- blank SceneAssembler, PresentationRequestCoordinator and SceneSnapshotPublisher;
- MapViewportBinding and MapWorkspaceSession lifecycle.

No existing tests cover the r13 Application scene-source snapshot, the two new Application identity types, read-only actual asset-byte projection loading, SCID/2, SceneContentIdentity publication gating, real Point/Line/Polygon SceneItems, content assembler v3, content rendering, or the source-mutation invalidation boundary. These are new required tests in the implementation taskbook.

## 6. Open implementation gate: concrete V1 content palette

DESIGN-SCENE §5.7 defines the SceneStyle value shape and the BuiltinNeutralStyle/v1 token, but the current contract/source does not pin exact RGBA, stroke-width and marker-radius values for the first-slice POI Point, River Line and Landmass Polygon styles. PresentationTokens currently supplies token identifiers, not the concrete content palette. The demo fixture's colors are not normative style values.

Do not silently copy demo colors or invent a palette in production code. The implementation taskbook records STYLE-01 as a product-owner decision gate: approve a deterministic V1 table of fill/stroke RGBA, stroke widths and marker radii (or authorize a separate style-contract amendment) before renderer implementation.

## 7. Source re-audit conclusion

The r13 source authority model is implementable without a new project or persistence schema, but it requires new Application, Presentation and Desktop code:

- Application owns both source identities and the validated immutable projection-input snapshot.
- The source reader must validate Object Type pins, active Spatial Reference binding, manifest/profile compatibility and actual asset bytes using a read-only path.
- Presentation owns SCID/2, content projection, SceneItems, content assembler v3, SceneSnapshot identity/bounds and the final SceneContentIdentity publication gate.
- Desktop owns the synchronous source-mutation invalidation / refresh orchestration and uses the existing per-viewport request lifecycle.
- Renderer implementation adds real Point/Line/Polygon snapshot drawing; the demo fixture remains separate until acceptance.

No source edits, test edits, database changes, migrations, scripts, CI changes, builds or tests were performed. The new implementation taskbook may now be prepared for independent review. Production implementation remains unauthorized.
