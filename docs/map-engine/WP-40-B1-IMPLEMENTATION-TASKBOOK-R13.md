# WP-40-B1 — R13 Implementation Taskbook

- Version: 1.0
- Date: 2026-12-02
- Status: **TASKBOOK ACCEPTED; G0–G3 SATISFIED; I1–I6 COMPLETE AND INTEGRATED; I7 ADMITTED FOR WINDOWS V1.0 END-TO-END ACCEPTANCE**
- Repository: https://github.com/luqizheng/worldview
- Source baseline: master `5a6f26e80068a46a983b495955763719fa695700`
- Design baseline: DESIGN-SCENE r13 identity amendment, accepted by independent contract review 01 on PR #72 branch
- Source audit: `docs/map-engine/WP-40-B1-SOURCE-REAUDIT-R13.md`
- Predecessor audit: WP-40-B1 source audit / contract conflict record in PR #70
- Execution model: single-machine desktop application; serial source mutations; reuse existing per-viewport request lifecycle; no distributed or multi-user concurrency architecture
- V1.0 platform: Windows desktop only. Windows Debug and Release are the mandatory CI gates. macOS implementation, CI, testing, packaging and acceptance are explicitly deferred until after V1.0 by product-owner decision.

---

## 1. Objective

Implement the first real Map Initial State content projection and rendering path under DESIGN-SCENE r13.

The first slice is deliberately closed:

- POI `location` → Point;
- River `centerline` → Line;
- Landmass `extent` → Polygon.

The scene is a projection of authoritative time-zero Map Initial State content. It does not claim reconstructed World State. The current M1 PresentationContext therefore remains `WorldStateRevision.NotEvaluated`.

This taskbook is implementation planning only. It does not authorize production code changes, test changes, database changes or implementation start.

## 2. Governing contracts and authority

1. **M1 Profile §3.2** owns the meaning of `WorldStateRevision`. Map Initial State revision/cursor, active Spatial Reference, Map Extent, profile provenance, ContextFingerprint and SceneSnapshot identities are not WorldStateRevision.
2. **DESIGN-SCENE r13 §6.2** owns the dual-source identity model, SCID/1 vs SCID/2, content assembler v3/result schema 2, source provenance, freshness and stale-result rules.
3. **PRA-01 V0.1** owns ContextFingerprint schema 1, request/result envelope stamping, immutable snapshot publication, latest-request-wins and last-known-good behavior. No schema-1 byte or never-relabel rule changes are permitted.
4. **Core Domain** owns Map Initial State revisions/cursors, Map active Spatial Reference binding, immutable Spatial Reference definitions, Object Type pins and Asset integrity facts.
5. **Application** composes authoritative reads and returns immutable DTOs. Presentation must not query persistence or mint source identities.
6. **Desktop** orchestrates source mutation invalidation/refresh and viewport requests. No event bus or distributed worker layer is introduced.

Do not reintroduce the withdrawn r8 design that wraps Map Initial State RevisionId in `WorldStateRevision.Evaluated`.

## 3. Source-backed baseline and constraints

The full source re-audit is in `WP-40-B1-SOURCE-REAUDIT-R13.md`. The critical findings are:

- `MapInitialStateService.ReadActiveState` returns the authoritative active revision snapshot/cursor and validates revision/member/geometry-link integrity, but does not compose the active Spatial Reference definition or verify actual Asset bytes.
- The active Map Spatial Reference identity can change while Map Initial State RevisionId remains unchanged. Both identities are required in SCID/2.
- `ObjectRecord` pins ObjectTypeSemanticsId and ObjectTypeSchemaVersion. `ObjectRules.ValidateKnownPin` exists, but the active Initial State read path does not invoke it as part of the returned snapshot. The new content-source read must validate the pin before using the registry descriptor.
- The active Spatial Reference definition fingerprint includes semantic coordinate and precision-profile facts. Its DefinitionVersion is an integer; its DefinitionFingerprint is canonical SHA-256.
- The existing GeometryAssetEnvelope validation uses exact decimal parsing and precision-profile validation, but does not expose a typed geometry-coordinate payload for SceneItem construction.
- The AssetStore read is content-addressed but does not itself prove the bytes still match the manifest hash. Existing asset verification use cases persist integrity/evidence state and are not suitable as side-effecting calls from a scene read.
- Presentation and Desktop currently implement only the blank-scene path. There is no SCID/2, content result schema 2, content assembler v3, SceneContentIdentity publication gate, real Point/Line/Polygon SceneItems, or real content rendering.
- The existing SceneSnapshotPublisher has a serialized publication gate, request sequence and ContextFingerprint checks. Extend it with SceneContentIdentity rather than replacing it with a new coordination framework.
- The existing MapSceneRenderer renders background and a separate Desktop demo fixture; it does not render real SceneSnapshot content.
- The V1 content palette was not numerically pinned in the original r13 contract; the product decision is now closed by STYLE-01 and DESIGN-SCENE r14 §5.7/§21.2. This taskbook amendment records the approved values and retains G3 as the separate implementation-authorization gate.

## 4. Scope

### Included

- Application-owned source identity types and an immutable source snapshot DTO.
- A read-only source composition path for Map Initial State + active Spatial Reference.
- Read-only Asset byte/hash/envelope validation and exact geometry payload extraction.
- SCID/2 identity canonicalization and content context creation.
- SceneItem content model, per-item ContentFingerprint, provenance and bounds.
- First-slice Point/Line/Polygon content projection.
- Content result schema 2 and content assembler v3.
- SceneContentIdentity-aware request freshness and final publication gate.
- Desktop source-mutation invalidation and content refresh orchestration.
- Rendering the real content items from SceneSnapshot.
- Tests for SCN-001…071 and SCID2-V1…V8, with the additional source/renderer tests below.

### Explicitly excluded

- No database schema/table/column changes or migrations.
- No scene persistence or export format.
- No ObjectDefinition-driven geometry projection.
- No labels/text, symbols/decorations, raster/field tiles or other geometry families.
- No curve/Bézier projection or silent linearization.
- No chunking, LOD, batching, spatial index, hit testing, snapping or editing UI.
- No Theme System or user-configurable style editor.
- No cache/result reuse across ContextFingerprints.
- No multi-user, distributed, generalized concurrency or worker-pool architecture.
- V1.0 is Windows-only. Do not add macOS-specific implementation or compatibility work before V1.0; reassess macOS separately after V1.0.

## 5. Required architecture

### 5.1 Application-owned identities

Add both immutable identity types under `WorldView.Application.Abstractions` inside the existing `WorldView.Application` assembly.

**MapInitialStateContentIdentity**

- Fields: ProjectId, MapId, RevisionId.
- Sealed immutable record reference type.
- Private constructor; internal Application-assembly factory only.
- Reject empty GUIDs.
- Mint only from the authoritative `MapInitialStateService.ReadActiveState` result after verifying snapshot/cursor ProjectId, MapId and active RevisionId consistency.
- CursorVersion is read-consistency evidence only; it is not part of the identity.

**SpatialReferenceDefinitionIdentity**

- Fields: ProjectId, SpatialReferenceId, DefinitionVersion, DefinitionFingerprint.
- Sealed immutable record reference type.
- Private constructor; internal Application-assembly factory only.
- Reject empty ProjectId, blank SpatialReferenceId, DefinitionVersion below 1, and fingerprints not exactly 64 lowercase hexadecimal SHA-256 characters.
- Mint only from the active Map.SpatialReferenceId binding plus the validated immutable Domain definition.
- Require the Map and definition ProjectId/SpatialReferenceId to match.

Do not add a new project/assembly. Do not expose public factories, public constructors or public init setters. Presentation receives these values; it never creates them.

### 5.2 Application source snapshot and projection DTO

Add a synchronous Application read use case, e.g. `ReadMapSceneProjectionSourceUseCase`, that:

1. Validates ProjectId and MapId.
2. Reads the Map record and its active SpatialReferenceId/MapSpaceId.
3. Calls `MapInitialStateService.ReadActiveState`.
4. Requires snapshot/cursor ProjectId and MapId to match and Snapshot.Revision.RevisionId to equal Cursor.ActiveRevisionId.
5. Reads the immutable active Spatial Reference definition selected by Map.SpatialReferenceId and validates its canonical fingerprint.
6. Validates every member's ObjectRecord lifecycle and `ObjectRules.ValidateKnownPin` using the stored ObjectTypeSemanticsId/ObjectTypeSchemaVersion and stable TypeKey.
7. Reads only the immutable membership payload/manifests and required ObjectRecord pins. It must not read current ObjectDefinitionRecord payload/hash or ObjectTypeRecord.DisplayName.
8. Validates any declared Map Extent from the active revision against the active SpatialReferenceId and the Domain extent rules; carries the declared/undeclared extent state as a Map-space DTO for camera framing. A mismatched extent fails closed.
9. Validates every first-slice manifest against the active Spatial Reference id, geometry family/dimension/schema and precision-profile identity.
10. Returns an immutable Application.Abstractions DTO containing both typed identities, the validated active Spatial Reference/precision descriptor, the declared/undeclared Map Extent, member/type-pin data, geometry manifest descriptors and content-addressed Asset descriptors.

The DTO must not expose persistence handles or mutable Domain records to Presentation. Use dedicated immutable DTOs in Application.Abstractions.

The source read is synchronous and contains no await. This allows the Desktop host to compute/activate the new SCID/2 identity before asynchronous Asset loading begins. CursorVersion may be retained as a source-read consistency token but must not enter SCID/2.

### 5.3 Read-only Asset validation and exact geometry payload

Add an asynchronous Application loader that consumes the immutable source snapshot and loads the referenced content-addressed Assets.

Requirements:

- Read through IAssetStore.OpenReadAsync.
- Verify actual byte length and recompute SHA-256 from the bytes; require equality with both AssetRecord.ContentHash and manifest ContentHash.
- Parse and validate the envelope against the active Spatial Reference definition and precision profile.
- Require envelope SpatialReferenceId, axis/unit, family, dimension, geometry schema and precision-profile identity to match the manifest and active definition.
- Fail the whole content projection if an Asset is missing, corrupt, malformed or incompatible. Never publish partial content.
- Do not call VerifyAssetIntegrityUseCase or ValidateGeometryAssetEnvelopeUseCase as side-effecting read operations; those persist integrity/evidence state.
- Factor/reuse pure Domain validation helpers and add a typed validated geometry reader that returns exact decimal coordinate values in a Domain/Application DTO. Do not reparse JSON numbers through double.TryParse or a lossy decimal conversion path.
- Presentation receives validated immutable geometry data/bytes; it does not open AssetStore or query persistence.

The Presentation projection boundary converts validated exact coordinates to finite binary64 values using one deterministic conversion helper and tests its rounding/boundary behavior. No geometry coordinate may be cast to float before the map-to-viewport transform.

### 5.4 Presentation context and SCID/2

- Keep `PresentationContext` fields and `PresentationContextCanonicalizer` schema 1 unchanged.
- Keep current content `WorldStateRevision.NotEvaluated`.
- Add an explicit content-context factory path with `SceneAssemblerVersion = 3`; retain source-free blank-only context version 1.
- Implement `SceneContentIdentity` as (identity schema version, SHA-256 digest).
- Implement SCID/2 exactly as DESIGN-SCENE r13 §6.2.4 specifies, including ProjectId, MapId, Map Initial State RevisionId, active SpatialReferenceId/DefinitionVersion/DefinitionFingerprint and all semantic PresentationContext fields except ViewportGeneration.
- Validate the ProjectId/MapId and active binding relationships before encoding.
- Reject invalid/mismatched identities before emitting bytes.
- Keep SCID/1 only for a source-free blank-only published snapshot. In a content assembly, the background subsystem result is stamped with the same content-request ContextFingerprint and context version 3, retains background-result schema v1, and has no separate SCID/1 identity.
- Content projection uses result schema 2 and assembler v3.
- Preserve every existing ContextFingerprint schema-1 vector, SceneItem ContentFingerprint vector and historical SCID/1 vector byte-for-byte.

### 5.5 Scene item model, content fingerprints and bounds

Implement the types and semantics defined by DESIGN-SCENE §5:

- ScenePointItem for POI location.
- SceneLineItem for River centerline.
- ScenePolygonItem for Landmass extent.
- SceneItemSource with MapId, RevisionId, ObjectIdentityId, GeometryComponentId and stable ObjectTypeKey provenance.
- SceneStyle and geometry payloads with immutable values.
- SceneContentFingerprint using the existing §5.6 byte-exact encoding; do not change its schema.
- SceneBounds with the contract's Empty/Expand/Union semantics.
- SceneSnapshot.GeometryBounds and SceneSnapshot.RenderBounds, computed from all content items; presentation-only background contributes Empty.
- SceneSnapshotDiagnostics content-item counts (Point, Line, Polygon and total) as defined by §6.3; diagnostic counts do not enter any fingerprint.
- Stable ItemId format and deterministic item ordering from §5.
- Equality: same runtime content-item type, ItemId and ContentFingerprint; hash code from stable ItemId as specified.
- Every item's SceneItemSource.MapId and RevisionId must equal the MapInitialStateContentIdentity used for the projection.
- Item ContentFingerprint is content equality, not source lineage; SceneContentIdentity is source/context freshness. Do not conflate them.

### 5.6 Content projection and assembler

Add a content projection subsystem and content assembler v3:

- Input: PresentationContext version 3 + immutable Application source snapshot + loaded/validated geometry payloads.
- Output: content result schema 2 stamped with the exact request ContextFingerprint, SceneContentIdentity, MapInitialStateContentIdentity and SpatialReferenceDefinitionIdentity.
- Only the closed Point/Line/Polygon component set is accepted.
- Current M1 content remains NotEvaluated; reject any component that requires reconstructed World State, any unknown Object Type/geometry role/family, and any mixed-authority component.
- Non-Epoch HistoricalTime remains Unsupported.
- Deterministic layer/order and SceneItemId generation must follow DESIGN-SCENE §5.
- Content assembler validates the content result envelope, SCID/2, both source identities, result schema, every item provenance field and all per-item content fingerprints before constructing a complete snapshot.
- The background subsystem result in a content assembly is result schema v1 under the same content request ContextFingerprint. The source-free blank-only path remains a separate assembler v1 / SCID/1 request.
- Empty content is still a content projection and uses SCID/2 + assembler v3 + result schema 2.

### 5.7 Publication freshness and source mutation barrier

Extend the existing per-viewport coordinator/publisher; do not introduce a new generic concurrency subsystem.

**Required publication state**

- Desired ContextFingerprint.
- Desired SceneContentIdentity.
- Active request sequence.
- Workspace semantic identity.
- Last-known-good published snapshot.

**Required checks**

- Before assembly: result ContextFingerprint, SceneContentIdentity and both typed source identities match the request.
- Every item source MapId/RevisionId matches the Map Initial State identity.
- Immediately before publication: candidate SceneContentIdentity equals the publisher's latest desired identity; request sequence and ContextFingerprint remain current; snapshot version is newer.
- The final identity check and publisher call are serialized in the existing publication gate. No asynchronous yield may occur between them.
- A stale candidate is rejected atomically; last-known-good complete snapshot remains published.

**Source mutation orchestration**

- Add a Desktop per-Map source-mutation invalidation entry point using the existing request sequence/publisher gate.
- Before starting any asynchronous command that can change active Map Initial State or active Spatial Reference, synchronously invalidate/cancel the current in-flight request. The already published complete snapshot remains visible.
- On command success, synchronously read the new source snapshot, create the content context, compute/activate the new SceneContentIdentity and request sequence before the first asynchronous Asset load/projection await.
- On command failure, re-read the unchanged authoritative source and reissue its content request if needed; do not leave a pending candidate permanently invalidated.
- Wire the currently exposed source-changing commands (including first-slice geometry and Map Extent declaration) through this host orchestration wherever they are invoked.
- Any future append/undo/redo/redo-child selection or Spatial Reference adoption command must use the same entry point.
- Context/Branch/HistoricalTime switches trigger a content request with the new semantic context.
- Viewport-only changes do not issue a content projection request.
- No event bus, polling, distributed lock or worker pool is added.

### 5.8 Desktop renderer

- Extend MapSceneRenderer to draw real SceneSnapshot content items from the content layer.
- Draw in the contract's deterministic layer/item order: Landmass polygons, River lines, then POI points.
- Use the existing camera/viewport pipeline: map space → logical viewport → device pixels.
- Keep map coordinates as binary64 through the camera transform; do not narrow to float before transformation.
- Use the declared Map Extent from the active Map Initial State revision for default framing when present; otherwise use SceneSnapshot.RenderBounds; otherwise use the neutral default camera. Validate the extent's SpatialReferenceId against the active Spatial Reference identity before use.
- Preserve the ViewportDemoScene as a separate Desktop-only acceptance fixture until real-content acceptance; never convert it into Presentation SceneItems.
- Do not add hit testing, selection, editing, labels, culling, spatial index or LOD in this work package.

## 6. STYLE-01 product decision — APPROVED

The product owner approved the recommended neutral palette on 2026-12-02. DESIGN-SCENE r14 §5.7 is the normative source for the exact values and semantics:

| Content item | Fill RGBA | Stroke RGBA | Stroke width | Marker radius |
|---|---|---|---:|---:|
| POI Point | (231, 184, 91, 255) | (70, 82, 94, 255) | 0.30 map units | 1.25 map units |
| River Line | none | (86, 140, 175, 255) | 0.55 map units | 0 |
| Landmass Polygon | (213, 222, 208, 255) | (122, 135, 116, 255) | 0.35 map units | 0 |

All specified colors are opaque sRGB; dimensions are Map-space units. River has no fill. Non-point marker radius is zero. The projection assigns these values by stable content type/role. No labels, textures, patterns, shadows, interaction variants or zoom-dependent style changes are included in V1. Demo fixture colors remain non-normative.

STYLE-01 is **CLOSED / G2 SATISFIED**. The product owner subsequently granted explicit G3 implementation authorization on 2026-12-02; implementation is now proceeding serially from I1.

## 7. Implementation sequence and gates

| Gate | Work | Exit condition |
|---|---|---|
| G0 | Source re-audit | Complete; report WP-40-B1-SOURCE-REAUDIT-R13.md |
| G1 | Implementation taskbook review | Independent review ACCEPTED; scope and source paths fixed |
| G2 | STYLE-01 | **SATISFIED** — product owner approved neutral palette; DESIGN-SCENE r14 §5.7 pins exact values |
| G3 | Implementation authorization | **SATISFIED** — explicit product-owner authorization received 2026-12-02 |
| I1 | Domain geometry reader + pin/manifest validation | **COMPLETE** — independent technical review accepted; run #902 passed Windows Debug/Release and macOS Debug/Release on byte-identical source/test blobs (verification mirror PR #78, now closed) |
| I2 | Application identity + source snapshot + asset loader | **COMPLETE** — immutable Application DTOs, synchronous authoritative source read, read-only actual Asset SHA-256/length/UTF-8/envelope validation; CI run #917 4/4 green; second-pass technical review accepted with no P0/P1/P2 findings |
| I3 | Presentation SCID/2 + context + scene model | **COMPLETE for implementation/review** — SCID2-V1…V8, SCID1-BLANK-V1, item fingerprint and bounds vectors pass; Windows Debug/Release green; independent review ACCEPTED. PR #80 integration pending explicit authorization |
| I4 | Content projection + assembler v3 | Content result schema 2, NotEvaluated capability matrix and empty-content cases pass |
| I5 | Publisher/coordinator + Desktop source refresh | Same-ContextFingerprint stale-source interleavings reject old results and preserve last-known-good snapshot |
| I6 | Renderer | POI/River/Landmass render from real SceneSnapshot content using approved STYLE-01 palette |
| I7 | Windows V1.0 end-to-end acceptance | Complete solution Windows Debug/Release CI green on exact candidate HEAD; real Domain-backed map content verified through the Desktop rendering and lifecycle path; independent review accepted. macOS is out of scope until after V1.0 |

No implementation work may start before G1, G2 and G3. Gates I1–I7 are serial and may not be silently parallelized.

## 8. Required tests

### 8.1 Domain/Application source tests

- Map Initial State active revision/cursor match; empty/invalid identity rejection.
- CursorVersion-only change with same active RevisionId does not change MapInitialStateContentIdentity.
- Active RevisionId change changes MapInitialStateContentIdentity.
- Active SpatialReferenceId/DefinitionVersion/DefinitionFingerprint change changes SpatialReferenceDefinitionIdentity while InitialState RevisionId may remain unchanged.
- Missing, cross-Project or cross-Map Spatial Reference definition fails closed.
- Map/definition ProjectId and active SpatialReferenceId binding mismatch fails closed.
- Unknown ObjectTypeSemanticsId or unsupported ObjectTypeSchemaVersion fails closed through ValidateKnownPin.
- Current mutable ObjectDefinitionRecord payload and ObjectTypeRecord.DisplayName are not read as projection inputs.
- Profile-free Spatial Reference + zero geometry manifests is accepted; any first-slice geometry manifest requires the active profile and exact manifest/profile/definition agreement.
- Declared Map Extent is returned from the active revision snapshot and must match the active SpatialReferenceId; missing extent uses SceneSnapshot.RenderBounds, then neutral default framing.
- Asset bytes: correct hash/length, wrong hash, truncated stream, missing file, malformed envelope, wrong SpatialReferenceId, wrong axis/unit, wrong family/dimension/schema, wrong precision profile.
- Asset validation from the scene read path performs no database writes and does not mutate AssetIntegrityState or envelope evidence.
- Exact decimal coordinate parsing and decimal→binary64 boundary/rounding tests; reject non-finite or out-of-budget values.

### 8.2 Presentation identity/model tests

- SCID1-BLANK-V1 and historical SCID-V1…V4 remain byte-identical.
- SCID2-V1…V8 byte streams and SHA-256 match §6.2.5.
- ContextFingerprint schema-1 streams/digests remain unchanged, including generation 7/8 relation with SceneAssemblerVersion 3.
- Invalid ProjectId/MapId/revision/SR identity pairs fail before encoding.
- SceneContentIdentity equality includes schema version and digest; SCID/1 and SCID/2 never compare equal.
- SceneItemId, equality, GetHashCode and per-item ContentFingerprint vectors match §5.
- GeometryBounds/RenderBounds Empty/Expand/Union and snapshot aggregation vectors pass; SceneSnapshotDiagnostics item counts match the assembled layer contents and do not affect fingerprints.
- Item provenance mismatch rejects the entire content assembly.

### 8.3 Coordinator/publication tests

- Content request uses context version 3, content result schema 2, and background result schema 1 under the same ContextFingerprint.
- Background result inside content assembly has no separate SCID/1 identity.
- Source-free blank-only request uses context version 1 / SCID/1.
- NotEvaluated admits only the closed POI/River/Landmass set; World-State-required and unknown/mixed-authority components reject.
- Empty content projection publishes under SCID/2; it is not treated as source-free blank.
- Map Initial State revision change with unchanged ContextFingerprint supersedes an older candidate.
- Active Spatial Reference identity change with unchanged ContextFingerprint supersedes an older candidate.
- ViewportGeneration-only change does not trigger content projection and does not change SceneContentIdentity.
- CursorVersion-only change with unchanged active RevisionId does not trigger content rebuild.
- Source mutation begins while a candidate is in flight: old candidate cannot publish; last-known-good remains.
- Mutation success activates new identity before async Asset loading; only new candidate may publish.
- Mutation failure reissues the unchanged source request if necessary.
- Superseded candidate rejected atomically; no partial scene and no blank interval.

### 8.4 Desktop/rendering tests

- Opening/creating a Map loads the active source snapshot and requests content projection, including empty content.
- Branch/HistoricalTime context switch issues the correct content request.
- Source-changing commands use the mutation invalidation/refresh entry point.
- Viewport pan/zoom/resize/DPI updates frame camera without content rebuild.
- MapSceneRenderer draws Point, Line and Polygon items from SceneSnapshot with correct deterministic order.
- No demo fixture enters Presentation or SceneSnapshot.
- Renderer uses binary64 camera transform and only narrows to device coordinates after transformation.
- Default camera framing uses declared Map Extent first, then SceneSnapshot.RenderBounds, then neutral default; source refresh after an extent revision change updates the default framing without overwriting an explicitly user-adjusted camera.
- STYLE-01 exact RGBA values, null-fill behavior, alpha=255, map-space stroke widths and marker radii are pinned in tests against DESIGN-SCENE r14 §5.7.

## 9. Acceptance criteria

This implementation package is complete only when:

1. Both Application-owned identities are minted exclusively from authoritative Domain source reads.
2. The Application source DTO is immutable and Presentation receives no persistence handles or mutable Domain records.
3. Object Type pins, active Spatial Reference binding, manifest/profile compatibility and actual Asset bytes are validated fail-closed.
4. Asset validation on the read path is side-effect-free.
5. SCID/2 and content result/assembler versions match r13; ContextFingerprint schema 1 and SceneItem ContentFingerprint remain unchanged.
6. Current M1 content remains NotEvaluated and only the closed first-slice component set is admitted.
7. SceneContentIdentity is checked before assembly and atomically at publication; stale candidates cannot publish when ContextFingerprint is unchanged.
8. The last-known-good snapshot is retained across stale/failing requests.
9. Real SceneItems are produced and rendered; the demo fixture remains outside Presentation.
10. STYLE-01 is approved and pinned.
11. All required tests pass; Windows Debug and Release CI are green. macOS CI is temporarily disabled and is not a current completion gate.
12. No database/migration/schema changes, no new project/assembly, no distributed concurrency architecture and no out-of-scope subsystem are introduced.

## 10. Authorization boundary

Current status: **TASKBOOK ACCEPTED; STYLE-01 APPROVED; G3 AUTHORIZED — I1 INTEGRATED; I2 IMPLEMENTATION AND TECHNICAL REVIEW ACCEPTED; INTEGRATION PENDING**.

The source re-audit and this taskbook defined the implementation boundary. The required gates were:

- independent acceptance of this taskbook;
- product-owner decision on STYLE-01 (satisfied by the approved r14 palette);
- explicit product-owner authorization to begin implementation — **received 2026-12-02**.

PRs #70–#75 were merged sequentially into `master` on 2026-12-02 after explicit product-owner authorization. I1 is integrated by PR #75 merge commit `076d85014e6c955a0a3a84e886d1244216123a41`; its technical review is recorded in `WP-40-B1-I1-INDEPENDENT-REVIEW-01.md`. I2 is now proceeding serially on branch `feat/wp-40-b1-i2-application-source-loader`, based on that master commit. No database/schema/migration changes, new project/assembly or distributed/concurrent architecture are authorized by this taskbook.


## 10.1 I2 implementation and review status — 2026-12-02

I2 implementation is complete on `feat/wp-40-b1-i2-application-source-loader`, based on I1 merge commit `076d85014e6c955a0a3a84e886d1244216123a41`. The MapSpace identity hardening in commit `99f3610c28078ea8748cb697755a0441d1af19ef` requires a canonical non-empty GUID and rechecks Spatial Reference ProjectId ownership in the Asset loader; the following test commit `5fc18a06c7a0338be35fa04894b9330336cdd933` updates the source DTO fixture to use that canonical MapSpace identity.

CI run #917 (`46836180680`) passed Windows Debug/Release and macOS Debug/Release on exact implementation HEAD `5fc18a06c7a0338be35fa04894b9330336cdd933`. All five test assemblies passed in each matrix job: Release total 1,560 (Desktop 178); Debug total 1,564 (Desktop 182); Application 200, Domain 649, Infrastructure 422 and Presentation 111 in both configurations. The subsequent documentation-only branch HEAD `4950dcef9af8a90a5baf49642f6aadca39062181` passed all four matrix jobs in CI run #918 (`46836869389`).

The second-pass technical review accepted I2 with no P0/P1/P2 findings; see `WP-40-B1-I2-INDEPENDENT-REVIEW-01.md`. **I2 implementation, cross-platform CI and technical review are COMPLETE; PR #79 integration remains PENDING.** PR #79 is open/Draft and unmerged. I3 remains blocked until I2 is integrated through explicit merge authorization.


## Integration addendum — I2 (2026-12-02)

The pre-integration status above is superseded. PR #79 was marked ready for review and merged into `master` after explicit product-owner authorization.

- PR #79: https://github.com/luqizheng/worldview/pull/79
- Exact reviewed branch HEAD: `432da92c14b7e5987fec24ee96760b4bc0f69eb2`
- Merge commit / `master` HEAD at integration: `672f1d0efc132366f1a779b6bd45c26515dbbc44`
- Final exact-head CI run #920 (`46839164914`): Windows Debug/Release and macOS Debug/Release all passed.
- Independent second-pass review: ACCEPTED, no P0/P1/P2 findings.
- I2 implementation, verification and review are COMPLETE; I2 is INTEGRATED.

**I3 is now dependency-unblocked, but has not been started by this addendum.** It remains the next serial slice and must follow the I3 scope, vectors and acceptance gates already defined in this taskbook. Do not start I4 or any later slice in parallel. No implementation authorization beyond the already completed I2 merge is inferred here.


## 10.25 Temporary CI matrix policy (2026-12-02)

By product-owner decision, the GitHub Actions matrix temporarily runs only `windows-latest` with both `Debug` and `Release` configurations. The `macos-latest` matrix entry is commented out in the workflow configuration and is not a blocking CI gate during current development. macOS remains a supported target platform; its CI validation will be reconsidered separately. Historical four-platform CI evidence above remains historical evidence and is not rewritten.


## 10.26 I3 implementation, independent review and Windows CI acceptance — 2026-12-02

I3 is implemented on PR #80: https://github.com/luqizheng/worldview/pull/80

- Branch: `feat/wp-40-b1-i3-presentation-scid2-scene-model`
- Exact independently reviewed HEAD: `14485074deb869e6bc6b62ff606fb751380ccdda`
- Base: `acfda8617623034a095da7a5943acf51f14893ae`
- Review report: `docs/map-engine/WP-40-B1-I3-INDEPENDENT-REVIEW-01.md`
- Review disposition: **ACCEPTED**, no P0/P1/P2 findings.
- CI run #979 (`46851159818`) on the exact reviewed HEAD: Windows Debug and Windows Release both SUCCESS, including Restore, Build and Test.
- By product-owner decision, macOS CI is temporarily disabled and is not a current blocking gate. macOS remains a supported target platform; its CI validation is deferred for later re-evaluation.
- The prior P2 invisible Point/Line style finding was fixed and regression-tested before the reviewed HEAD.

**I3 implementation, Windows CI and independent technical review are COMPLETE. I3 is not yet integrated: PR #80 remains Open/Draft pending explicit product-owner merge authorization. I4 and later slices remain blocked until I3 is integrated into master.**


## 10.27 I3 integration and I4 start (2026-12-02)

The pre-integration status in §10.26 is superseded. After explicit product-owner authorization, PR #80 was merged into `master` using a regular merge commit.

- PR #80: https://github.com/luqizheng/worldview/pull/80
- Reviewed branch HEAD: `4b8c5c234927978188e792a5ec515ccf144a2fb1`
- Merge commit / `master` HEAD at integration: `0d3b5d598e0f5857134e11df67ad8ea041d6eb78`
- Windows Debug and Release passed Restore, Build and Test on the exact reviewed HEAD in run #979 (`46851159818`).
- Independent review ACCEPTED with no P0/P1/P2 findings; see `WP-40-B1-I3-INDEPENDENT-REVIEW-01.md`.
- macOS CI is temporarily disabled by product-owner decision; macOS remains a supported target platform and will be revisited separately.

**I3 is COMPLETE and INTEGRATED. I4 is admitted and has started serially** on branch `feat/wp-40-b1-i4-content-projection-assembler-v3`, based on merge commit `0d3b5d598e0f5857134e11df67ad8ea041d6eb78`.

I4 scope is strictly content projection + assembler v3:
- consume the immutable I2 Application source snapshot and already validated geometry payloads;
- use I3 Presentation item models, SceneContentIdentity/SCID2 and SceneSnapshot;
- emit content result schema 2 under PresentationContext version 3;
- admit only the closed M1 NotEvaluated POI Point / River Line / Landmass Polygon component set;
- validate request/context identity, both typed source identities, provenance and per-item fingerprints before constructing a complete snapshot;
- treat zero-item content as a real SCID/2 content projection, distinct from source-free blank-only SCID/1;
- preserve deterministic layer/item ordering and fail closed for unsupported, unknown, mixed-authority or World-State-required input.

I4 does not include I5 publisher/coordinator or Desktop source refresh, I6 renderer integration, database/schema/migration changes, new projects/assemblies, event buses, polling, worker pools or distributed concurrency infrastructure. I5 and later slices remain blocked until I4 is implemented, tested and independently reviewed. Current mandatory CI remains Windows Debug and Release; macOS is deferred.


## 10.28 I4 implementation, second-pass review and exact-head CI acceptance — 2026-12-02

I4 is implemented on PR #81: https://github.com/luqizheng/worldview/pull/81

- Branch: `feat/wp-40-b1-i4-content-projection-assembler-v3`
- Base: I3 merge commit `0d3b5d598e0f5857134e11df67ad8ea041d6eb78`
- Reviewed implementation HEAD: `0a0aead2f314ba2a1834bd538d47e8bfad23e4e2`
- Review report: `docs/map-engine/WP-40-B1-I4-INDEPENDENT-REVIEW-01.md`
- Review disposition: **ACCEPTED**, no P0/P1/P2 findings.
- Exact reviewed HEAD CI run #1012 (`46872970443`): Windows Debug and Windows Release both PASS Restore, Build and Test. Debug: 1,607/1,607; Release: 1,603/1,603.
- macOS CI remains temporarily disabled by explicit product-owner decision. macOS remains a supported target platform; this I4 review does not claim macOS validation.

I4 implementation provides:
- immutable projection from the I2 Application source snapshot and validated geometry payloads, with no database/persistence access in Presentation;
- schema-v2 content result stamped with the exact request ContextFingerprint, SCID/2, MapInitialStateContentIdentity and SpatialReferenceDefinitionIdentity;
- closed M1 NotEvaluated POI Point / River Line / Landmass Polygon projection, including multi-line and multi-polygon families;
- exact canonical-decimal to binary64 conversion, with B3/B4′ validation remaining in Domain;
- complete manifest/envelope/source identity checks, fail-closed unknown/missing/unexpected/mixed-authority input handling and component-specific diagnostics;
- deterministic Polygon → Line → Point item ordering, stable item identities, per-item content fingerprints and exact STYLE-01 values;
- assembler v3 validation of request fingerprint, both typed source identities, SCID/2, schema, provenance, item identity/fingerprint/order, background result and optional-layer order;
- SceneSnapshot retention and independent verification of both typed source identities;
- valid zero-item SCID/2 content projection, distinct from source-free blank-only SCID/1.

The review also verified that no I5 publisher/coordinator/Desktop refresh, I6 renderer, database/schema/migration changes, new project/assembly, event bus, polling, worker pool, distributed coordination or generalized concurrency infrastructure entered I4.

**I4 implementation, regression tests, second-pass technical review and active Windows CI gates are COMPLETE/ACCEPTED. PR #81 remains Open/Draft and unmerged pending explicit product-owner merge authorization. I5 remains blocked until I4 is integrated into master.** Do not infer merge authorization from the request to continue implementation/review.


## 10.29 I4 PR review handoff (2026-12-02)

PR #81 was marked **Ready for review** after the implementation review and exact-head verification.

- PR: https://github.com/luqizheng/worldview/pull/81
- Current branch HEAD: `3f387e612c67a72572c9574a49c51944f79f0312`
- This HEAD contains only the implementation/review record and plan/taskbook documentation; the reviewed implementation HEAD remains `0a0aead2f314ba2a1834bd538d47e8bfad23e4e2`.
- Exact current-HEAD Windows Debug/Release CI: run #1014 (`46873801570`), both PASS Restore, Build and Test.
- PR is open, Ready for review, mergeable and unmerged.

**I4 is review-accepted and ready for integration. It must not be merged without explicit product-owner authorization. I5 remains blocked until the merge commit is present on master.**


## 10.30 I4 integration and I5 admission — 2026-12-02

PR #81 was merged into master using a regular merge commit after explicit product-owner authorization.

- PR: https://github.com/luqizheng/worldview/pull/81
- Reviewed PR HEAD: `7929db8a30bdc580afeac9e189c990d96bc903ad`
- Merge commit / verified master HEAD: `be0383c37a55e0a9d2af1fb8b05de5a248b3fd37`
- I4 independent review: ACCEPTED, no P0/P1/P2 findings.
- Exact current-head Windows Debug/Release CI run #1015 (`46874416551`): both PASS Restore, Build and Test.
- macOS remains a supported target platform; macOS CI remains temporarily disabled by product-owner decision.

**I4 is COMPLETE and INTEGRATED. I5 is now admitted as the sole active implementation slice**, on branch `feat/wp-40-b1-i5-publication-source-refresh`, based on merge commit `be0383c37a55e0a9d2af1fb8b05de5a248b3fd37`.

I5 implements R13 §5.7 against the existing per-viewport coordinator/publisher:
1. capture authoritative Map Initial State + Spatial Reference source identities synchronously;
2. activate desired SCID/2, request sequence and ContextFingerprint before the first asynchronous Asset load;
3. require the candidate snapshot's SCID/2 and both typed source identities to match the latest desired values immediately at atomic publication;
4. expose a Desktop source-mutation invalidation entry point that synchronously supersedes/cancels the active candidate before the mutation starts;
5. on mutation success, synchronously re-read and activate the new source identity before async Asset loading; on mutation failure, re-read and re-request the unchanged authoritative source;
6. preserve the last-known-good complete snapshot across same-semantic source mutation and refresh; semantic context switches retain the existing clear/replace behavior.

The existing publisher lock remains the final publication gate. No event bus, polling, worker pool, distributed lock, generalized concurrency service, new project/assembly, database/schema/migration change or I6 renderer work is admitted. The I5 exit gates remain §8.3 tests and §9 acceptance; I6 must not begin until I5 is implemented, reviewed and integrated.


## 10.31 WP-40-B1 I5 implementation, review and CI acceptance — 2026-12-02

I5 is implemented and technically accepted on PR #82: https://github.com/luqizheng/worldview/pull/82

- Branch: `feat/wp-40-b1-i5-publication-source-refresh`
- Base: I4 merge commit `be0383c37a55e0a9d2af1fb8b05de5a248b3fd37`
- Reviewed implementation HEAD: `108417fd28328022795b3760f75b51746658a221`
- Review report: `docs/map-engine/WP-40-B1-I5-INDEPENDENT-REVIEW-01.md`
- Independent technical review: **ACCEPTED**, no P0/P1/P2 findings.
- Exact reviewed-head Windows CI run #1043 (`46882502069`): Debug PASS (1,617/1,617); Release PASS (1,613/1,613).
- macOS CI remains temporarily disabled by product-owner decision; macOS remains a supported target platform and is not claimed validated by I5.

I5 delivers:
1. The real Desktop map-workspace composition path now captures the authoritative Map Initial State and Spatial Reference source snapshot synchronously, computes SCID/2, and activates it with the exact request ContextFingerprint and request sequence before asynchronous Asset loading begins.
2. The coordinator validates both required result envelopes, exact ContextFingerprint, result schema/subsystem, SCID/2 and both typed source identities before assembly. It checks the desired SCID/2 again immediately before assembly.
3. Assembly and the final publisher call are serialized in the existing per-viewport coordinator gate. The publisher's atomic final gate independently checks request sequence, ContextFingerprint, SCID/2, both typed source identities and monotonically increasing snapshot version.
4. The Desktop host exposes one source-mutation entry point. It invalidates/cancels the active candidate before invoking a source-changing command, blocks new refresh requests while the command is active, and retains the last-known-good complete snapshot.
5. After success or failure, the host re-reads through the latest workspace semantic context and reissues the content request. A failed command is propagated after the unchanged authoritative source refresh has been attempted.
6. Viewport-only generation changes do not request content projection. Semantic Branch changes and Map Initial State / Spatial Reference identity changes produce new content identities. Empty content is published as SCID/2; source-free blank-only SCID/1 remains separate.

Regression coverage includes empty SCID/2 publication, identity activation before preparation, same-ContextFingerprint Map Initial State revision and Spatial Reference changes, semantic Branch switching, synchronous-source-capture invalidation races, stale-source publisher rejection, last-known-good retention, Desktop source-mutation success/failure refresh and viewport-resize no-refresh behavior.

**Desktop scope note:** the current Desktop UI has no invocation sites for `AuthorFirstSliceGeometryUseCase` or `DeclareMapExtentUseCase`; these Application use cases are not currently exposed as Desktop commands. The new ViewModel host entry point is the required route for any future command call sites. No existing Desktop source-changing command was left bypassing the barrier.

No I6 renderer work, database/schema/migration changes, new project/assembly, event bus, polling, worker pool, distributed lock or generalized concurrency service was introduced.

**I5 implementation, regression tests, independent review and active Windows CI gates are COMPLETE/ACCEPTED. PR #82 is ready for integration but remains unmerged pending explicit product-owner authorization. I6 remains blocked until I5 is integrated into master.**

## 10.32 I5 integration and I6 admission — 2026-12-02

The pre-integration status in §10.31 is superseded. PR #82 was merged into `master` after explicit product-owner authorization.

- PR: https://github.com/luqizheng/worldview/pull/82
- Merged PR HEAD: `a49b0ffc2d0100f5a7929c2bacbb1f884834f84d`
- Merge commit: `9ef9e166a97e17e86675512a205d0bff75660481`
- GitHub confirms PR #82 is CLOSED / MERGED.
- Exact current PR-head Windows CI run #1045 (`46883549910`): Debug and Release passed; reviewed implementation-head run #1043 also passed.
- Independent technical review: ACCEPTED, no P0/P1/P2 findings.
- macOS remains a supported target platform; its CI is temporarily disabled by product-owner decision and I5 has not been validated on macOS.

**I5 is COMPLETE and INTEGRATED. I6 Desktop Renderer was admitted as the sole active serial slice.**

I6 scope is exactly §5.8:
1. Extend `MapSceneRenderer` to draw real `SceneSnapshot` content items from the content layer.
2. Preserve deterministic draw order: Landmass polygons → River lines → POI points.
3. Use the existing camera/viewport pipeline: map space → logical viewport → device pixels.
4. Retain map coordinates as binary64 through the camera transform; narrow only after transformation.
5. Resolve default framing from the active Map Initial State revision's declared Map Extent when present and Spatial Reference identity matches; otherwise use `SceneSnapshot.RenderBounds`; otherwise use the neutral default camera.
6. Keep `ViewportDemoScene` as a separate Desktop-only acceptance fixture; never convert demo fixtures into Presentation SceneItems.
7. Apply the already-approved STYLE-01 palette and semantics from DESIGN-SCENE r14 §5.7.

Explicit exclusions remain: hit testing, selection, editing, labels, culling, spatial indexes, LOD, database/schema/migration changes, new projects/assemblies, distributed coordination and generalized concurrency infrastructure. Preserve the single-machine desktop product boundary. V1.0 implementation and validation are Windows-only; macOS is deferred until after V1.0. Current blocking CI is Windows Debug and Release.

Before implementation, re-audit current `master`, renderer composition, camera/viewport code and existing tests. Implement only I6, add regression tests for real content rendering, deterministic order, style semantics, binary64 transform behavior and the three-level default-framing fallback. Then run exact-head Windows Debug/Release CI and obtain independent technical review. I7 Windows V1.0 end-to-end acceptance remains the next serial gate; do not start it in parallel.

## 10.33 I6 Desktop Renderer implementation, corrected independent review and exact-head CI — 2026-12-02

I6 Desktop Renderer is implemented on PR #83: https://github.com/luqizheng/worldview/pull/83

- Branch: `feat/wp-40-b1-i6-desktop-renderer`
- Corrected reviewed implementation/test HEAD: `e26c9ab6f5497636c66236d44c2011864a0036a9`
- Review report: `docs/map-engine/WP-40-B1-I6-INDEPENDENT-REVIEW-01.md`
- Exact-head Windows CI run #1070 (`46914780485`): Debug PASS (Desktop.Tests 195/195); Release PASS (Desktop.Tests 191/191).
- macOS remains a supported target; its CI matrix is temporarily disabled by explicit product-owner decision and is not claimed validated.

**Review-history correction:** the earlier ACCEPTED statement recorded against `eca2e8cf59354673ac542216ddae50bbbc808aac` is superseded and invalid as acceptance evidence. That revision's review report claimed focused identity-mismatch and neutral-camera fallback coverage which was not present in the test file at that HEAD. Do not use that earlier disposition as the I6 acceptance record. The replacement review evaluates the corrected code/test HEAD above.

I6 implementation evidence:
1. Only the authoritative `SceneLayerIds.MapGeometry` layer is rendered.
2. Geometry draw order is deterministic: Landmass polygons → River lines → POI points.
3. The renderer uses approved STYLE-01 fill/stroke colors, map-space stroke widths and marker radii.
4. Map coordinates remain binary64 through `ViewportTransform.WorldToScreen`; DPI scaling is applied before conversion to Skia float device coordinates.
5. Default camera priority is declared Map Extent → published `SceneSnapshot.RenderBounds` → neutral default camera. A declared extent is accepted with a published snapshot only when both Map Initial State and Spatial Reference identities match. A mismatch uses the published snapshot bounds; empty or non-fit-able bounds fall back to `ViewportCamera.Default`.
6. Focused tests independently mismatch Map Initial State and Spatial Reference identities. Both assert that the stale declared extent is ignored and the camera fits the current snapshot's RenderBounds. A separate test publishes a real SCID/2 snapshot with empty RenderBounds and asserts exact neutral-default camera values.
7. Declared extent metadata remains outside SceneSnapshot and is carried from the same authoritative source capture. Camera changes are applied on the UI thread, and frame capture reads the published snapshot once.
8. Explicit user camera changes are preserved across source refresh/viewport resize; `ViewportDemoScene` remains a separate Desktop-only fixture.

The focused invalid-numeric-bounds guard is present in `FitDefaultCamera` (finite positive dimensions and zoom required); the dedicated regression test exercises empty bounds rather than a separately constructed invalid-bounds fixture.

No hit testing, selection, editing, labels, culling, spatial indexes, LOD, database/schema/migration changes, new projects/assemblies, distributed coordination or generalized concurrency infrastructure were introduced.

**I6 implementation, focused fallback regression tests, corrected independent review and exact-head Windows Debug/Release CI are COMPLETE/ACCEPTED at `e26c9ab6f5497636c66236d44c2011864a0036a9`. PR #83 was merged into `master` after explicit product-owner authorization. See §10.34 for the integration record. I6 is COMPLETE and INTEGRATED; I7 may now proceed as the next serial slice after rechecking the integrated master baseline.**


## 10.34 I6 integration — 2026-12-02

The product owner explicitly authorized integration. PR #83 was successfully merged into `master`.

- PR: https://github.com/luqizheng/worldview/pull/83
- Final PR HEAD: `691bd10a3ebcc680034c1508dc11d89800c54db8`
- Merge commit: `8ff698abc9aa58647d3c903612e05ce9a8968767`
- GitHub state: CLOSED / MERGED.
- Exact implementation/test-head CI run #1070 (`46914780485`): Windows Debug PASS (Desktop.Tests 195/195); Release PASS (Desktop.Tests 191/191).
- Exact documentation-head CI run #1073 (`46915886260`): Windows Debug and Release PASS.
- macOS remains supported but was not validated in this work package because its CI matrix is disabled.

**I6 is COMPLETE and INTEGRATED. I7 is now eligible as the next serial work package; do not run it in parallel with other implementation slices.**


## 10.35 V1.0 platform policy and I7 admission — 2026-12-02

The product owner explicitly decided: **do not consider macOS before V1.0**. This is stronger than the previous temporary macOS-CI disablement and supersedes all earlier taskbook statements that treated macOS as an active V1.0 target or a future near-term validation item.

### Binding V1.0 platform scope

- Windows is the only platform for V1.0 implementation, mandatory CI, testing, desktop-runtime checks, GUI acceptance and release preparation.
- Keep the existing `windows-latest` × `Debug/Release` CI matrix unchanged. Do not enable `macos-latest`.
- Do not schedule macOS builds, tests, packaging or manual acceptance before V1.0.
- Do not add macOS-specific compatibility code or abstractions before V1.0. Avoid gratuitous Windows coupling, but keep engineering effort focused on Windows correctness.
- macOS is deferred, not cancelled; evaluate it in a distinct post-V1.0 work package.
- Historical macOS CI runs remain historical evidence and do not satisfy or create a current acceptance gate.

### I7 — Windows V1.0 End-to-End Acceptance

I7 is renamed from Cross-platform acceptance. Its completion gate is Windows-only and covers the integrated real-content path:

1. Exact candidate HEAD: complete solution Restore/Build/Test in Windows Debug and Release.
2. Real Domain-backed map: authoritative source capture → Asset validation → SCID/2 content assembly → atomic publication → Desktop SceneSnapshot rendering. The demo fixture is not acceptable as a substitute.
3. Rendering correctness: deterministic Landmass → River → POI order, approved STYLE-01 semantics, authoritative extent identity matching, RenderBounds fallback and neutral-camera fallback.
4. Desktop lifecycle: window/viewport resize, Windows DPI behavior, pan/zoom, loading/cancellation/failure recovery, workspace/tab close and resource disposal.
5. End-to-end/regression evidence: execute all relevant automated suites and document any GUI-only manual checks with exact environment and results.
6. Independent technical review: no unresolved P0/P1/P2 findings; acceptance claims must match exact tested HEAD and actual evidence.

I7 is an acceptance/evidence slice only. It does not add new renderer features, macOS work, database/schema/migration changes, generalized concurrency infrastructure or new subsystems.

**Admission:** I1–I6 are COMPLETE and INTEGRATED. I7 is admitted as the next serial slice on the current master baseline. macOS is explicitly not a V1.0 prerequisite and must not be used to block I7 or V1.0.


## 10.36 I7 integrated-master baseline audit — 2026-12-03

Baseline: master merge commit `461aa8e62548fc7cf5ebdf88a3a70071d1e363be`, after PR #84.

The detailed audit is `WP-40-B1-I7-WINDOWS-E2E-ACCEPTANCE-REPORT.md`. Source inspection confirms that `Program.CreateProjectWorkspaceViewModel` wires the production content preparation factory to the session's SQLite Core Domain database and file Asset Store. It synchronously captures the authoritative Map Initial State and Spatial Reference identities, then loads/verifies Asset bytes and projects content before SCID/2 assembly/publication. The Desktop workspace open path creates a content-enabled Binding and requests the initial scene.

Existing tests cover the Infrastructure source read (currently empty-map identity cases), Application Asset loading, Presentation projection/SCID2/freshness, Desktop rendering pixels, viewport input and Desktop lifecycle. The existing `DesktopPresentationPipelineIntegrationTests` A01–A10 use stub database/Asset Store and scripted blank-scene preparation; they do not exercise the real Domain-backed content factory. No single test currently proves a populated real SQLite map plus real file Assets through Desktop workspace open, SCID/2 publication, captured frame and Skia rendering.

Physical Windows GUI acceptance is likewise not evidenced by the headless suite. This is an evidence gap; this audit does not assert a production-path defect.

### I7 bounded next work

1. Add one deterministic Desktop integration test using a temporary real SQLite Core Domain database and file-backed Asset Store, with authoritative POI/River/Landmass geometry and real membership/manifests.
2. Exercise the production content preparation factory. Extract only a small internal composition helper if required to avoid copying Program's production wiring.
3. Open through the normal Desktop ViewModel, assert both SCID/2 source identities and real SceneItems, capture a frame and render through actual Skia surface; include one source-mutation refresh and normal workspace close/disposal.
4. Run full-solution Windows Debug and Release Restore/Build/Test on the exact candidate HEAD.
5. Record physical Windows GUI acceptance with OS/build, monitor resolution/display scaling, actual populated map, pan/zoom/resize, source refresh, workspace close/reopen and app shutdown. Mark anything not executed as NOT RUN.

No macOS work, new rendering features, database/schema/migration changes, generalized concurrency, demo-fixture substitution or unrelated subsystem work is in scope.

**Status: I7 IN PROGRESS — baseline audit complete; real-content automated integration, exact-head CI and Windows GUI evidence remain pending.**


### I7 implementation task detail

The executable implementation contract is `WP-40-B1-I7-REAL-CONTENT-DESKTOP-E2E-TASK.md`. It pins the real fixture construction path and acceptance assertions, including the mandatory Profile Adoption and persisted geometry-envelope validation steps for first-slice POI/River/Landmass Objects. It also requires a shared production composition helper rather than a copied test lambda, explicit async gates rather than sleeps, source mutation/freshness proof, and normal workspace/session resource disposal.

The detailed task is intentionally stricter than a conventional component integration test: the central happy path must use real SQLite and file-backed Assets, and it must render a published production SceneSnapshot through the actual Skia renderer. If a supported validation/fixture seam is missing, stop and report that boundary instead of bypassing Domain invariants.


### I7 manual Windows GUI acceptance — product-owner confirmation (2026-12-03)

The product owner explicitly confirmed that Windows physical GUI verification has already been completed manually and passed. Confirmed scope: launch and open the real populated project/map; visually inspect POI, River and Landmass; wheel zoom; drag-pan; resize; refresh content; close and reopen.

Disposition: **MANUAL WINDOWS GUI ACCEPTANCE = PASS (product-owner-confirmed).** This confirmation is an owner attestation. No additional screenshots, capture logs or environment metadata were supplied in the confirmation, so this taskbook does not claim such artifacts exist. The earlier automated GUI session's capture failures and NOT RUN / INCONCLUSIVE observations remain historical facts and are superseded only for the product-owner acceptance decision.

The remaining I7 gate is an exact-HEAD independent technical review and closure of any remaining P1 finding. Do not mark I7 complete or merge PR #86 solely on this GUI confirmation.

### I7 overlap pixel-probe follow-up — closed (2026-12-03)

The overlap probe was hardened in the Desktop real-content E2E test only. The River now passes through the POI center as an interior polyline vertex, with a stable sample on each side; the far-side sample searches a bounded 7×7 neighborhood with a per-channel tolerance for anti-aliasing, while the POI center remains an exact-color assertion.

Code/test HEAD: 067ab198d270f66e3af4b0dcfdf79c5f2138cc7c. Exact-head Windows CI [workflow 47122116681](https://github.com/luqizheng/worldview/actions/runs/47122116681) passed: Debug 1,632 / Release 1,628, 0 failures (Desktop 200 / 196). **I7-RV-004 CLOSED.** The intermediate failed attempts are historical and superseded.

Combined with the product-owner-confirmed manual Windows GUI acceptance above and refresh-failure LKG test evidence at a9bb383f, the remaining P1 gate is a genuinely independent technical review (I7-RV-006).