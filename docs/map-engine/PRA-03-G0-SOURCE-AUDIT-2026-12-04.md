# PRA-03 G0 — Current-Master Source Audit

- Date: 2026-12-04
- Work package: PRA-03 — Projection, Spatial Index and Geometry Interaction
- Audit baseline: master at 012f0b75e3a8dc5304c605ab1af733bcbbe61e49
- Taskbook: docs/map-engine/PRA-03-IMPLEMENTATION-TASKBOOK-v0.3.md (blob 9a3cc7dceba655b51494f390af945432b8f6a6c3)
- Governing plan: plan.md (blob d0510269e3a1aff8b6a0d071f9d6cef54edf8a90)
- Audit type: source/document/test inspection; no production files changed and no local build/test execution is claimed.
- Result: **G0 SOURCE INSPECTION COMPLETE — READY FOR INDEPENDENT REVIEW WITH FOLLOW-UP**
- Implementation gate: **G1 NOT AUTHORIZED** until this report is independently reviewed/accepted and G0-P2-01 is dispositioned.
- Provenance note (added 2026-12-04, P2-CLOSURE-01; **corrected 2026-12-05, P2-CLOSURE-02 / R2-P3-01**): this report was authored on branch `audit/pra-03-g0-source-audit` @ `eeba5d85e08e7365267c152968aafa532819bc64` and was independently reviewed there by R1. **PR #91 was CLOSED unmerged at 2026-12-04T13:05:50Z — before PR #94 was created (2026-12-04T13:11:20Z; GitHub timestamps).** The audit branch tip subsequently moved to `bdc89f85` with three additional documentation-only commits (`ce2df170`/`35d24e6f`/`bdc89f85`) that are unintegrated on the closed branch. The report enters `master` through the P2-closure documentation branch (PR #94) with the audit-author amendment blocks required by review finding R1-P2-02; the independently reviewed text is preserved and every amendment is an explicitly dated, marked block below.

## Amendment record (audit-author follow-up, 2026-12-04, task PRA-03-G0-P2-CLOSURE-01; revised 2026-12-05, P2-CLOSURE-02 — R2 and R3 technical audit revisions)

The G0 independent source review R1 (`docs/map-engine/PRA-03-G0-INDEPENDENT-SOURCE-REVIEW-R1.md`, merged by PR #92) confirmed G0-P2-01 and returned two blocking P2 findings against this report: **R1-P2-01** (the canonical-default validation gap — the report's own finding, confirmed empirically) and **R1-P2-02** (the §3.4 "Required disposition" recommended predicate is single-branch and incomplete: it omits the Profile Adoption chain, so a literal implementation fail-closes identity mapping for every geometry-bearing map). Per the review's required action ("Amend the audit disposition (audit-author follow-up)"), this record amends §3.4 and §6. The amendments do not alter any audit observation — all re-verified observations stand — they supersede only the disposition/predicate text identified below. Normative fix standard: `docs/map-engine/PRA-03-G0-P2-CLOSURE-01.md` (§2/§3). Taskbook V0.4 §2.1 carries the same dual-branch admission predicate.

**R2 revision (2026-12-05):** the R2 technical audit of PR #94 (`56da3875`) returned R2-P2-01 / R2-P2-02 / R2-P3-01. Source re-verification established that the adoption digest is minted over the **pre-canonicalization** `BuildProvenance` text while persistence stores the **RFC 8785 canonicalized** text (`SqliteCoreDomainDatabase.SpatialReferences.cs:201,316`), so the amended fix standard redefines the generation rule to canonicalize-then-hash (CLOSURE-01 §3.5) and adds the profile identity pair (B11), generation-rule consistency (B12) and persisted-canonicality (B13) checks; the R2-P3-01 PR-status corrections are applied to this provenance note and to the PR-lifecycle statements below. PR #93 (`pra-03-g0-p2-closure-01`, OPEN/Draft) is a competing, non-identical closure draft: only one closure version integrates — this PR #94 revision is normative, and #93 is to be closed as superseded after this revision passes independent review and integrates (CLOSURE-01 §6.2a).

**R3 revision (2026-12-05):** the R3 technical audit of PR #94 at exact HEAD `06f01de` (audit note 2026-12-04T17:00:21Z) accepted the R2 corrections as materially improving the specification and returned **R3-P2-01**: Branch B checks B1–B13 did not yet validate the complete structural shape `BuildProvenance` emits — exact root/nested member sets (unknown/missing members passed B8), the canonical D-form `source.extentRevisionId`, the canonical extent/`gateM.m` decimal text, and the fixed `source.s.source`, `derivation.ruleId` and `gateM` constant tokens — so a record carrying additional or altered members could pass while the §6 amendment claimed the exact generated shape. The Branch B standard is extended with the structural generation contract (CLOSURE-01 §3.2 B14–B17; Taskbook V0.4 §2.1 items 13–16) and negative tests NB-19…NB-27, with the boundary statement retained: these checks establish generated-shape consistency and structural self-authentication, not derivation legitimacy.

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

#### §3.4 Amendment (2026-12-04, R1-P2-01/R1-P2-02 closure standard — supersedes the "Recommended exact check" sentence above)

The paragraph above recommending *"construct the expected default with CreateDefaultLocalCartesian(actualProjectId, actualMapId, actualCreatedAtUtcMs) and require the authoritative definition fingerprint to equal that canonical fingerprint"* as the sole strict predicate is **superseded**. The independent review proved (executed counterexamples E6/E7) that this predicate is exact and timestamp-independent **for the bare canonical default only** — but it is incomplete as a G1 admission rule, because geometry content forces a precision profile (`ReadMapSceneProjectionSourceUseCase.cs:92-96,132-133` — lines this section originally omitted, R1-P3-02) and profiles are installed only by Profile Adoption, which re-identifies the definition (`adopted-profile-{mapId:N}-v{version}-{digest16}`, version+1, adoption provenance; `ProfileAdoptionValidator.cs:425-429,477-514`). Every geometry-bearing map would fail a literal fingerprint-equality predicate; the bare canonical default only ever backs empty scenes.

The disposition is replaced by the **dual-branch identity predicate** normative in `docs/map-engine/PRA-03-G0-P2-CLOSURE-01.md` and Taskbook V0.4 §2.1:

- **Branch A — bare canonical built-in default:** all of ProjectId equality, self-fingerprint integrity (`Validate`), the exact canonical frame field set, map-bound ID, `DefinitionVersion == 1`, `PrecisionProfile == null`, canonical `MeasurementCapabilitiesJson == "{}"`, canonical `ProvenanceJson == '{"kind":"builtin","name":"WorldView default"}'`, and fingerprint equality with a freshly constructed `CreateDefaultLocalCartesian(projectId, mapId, ·)` output (timestamp-independent). This **strengthens `ValidateDefaultLocalCartesian`** with the explicit `DefinitionVersion`, capabilities and provenance checks the audit found missing (G0-P2-01/R1-P2-01 fix), plus the Project binding the helper never took (R1-P3-01).
- **Branch B — Profile Adoption descendant (revised 2026-12-05):** profile present, `DefinitionVersion >= 2`, capabilities invariant `"{}"`, canonical frame field set preserved (via `FindCoordinateFrameMismatch`, inductively over the chain), ID matching `adopted-profile-{mapId:N}-v{DefinitionVersion}-{digest16}`, the **adoption-generated profile identity pair** (`ProfileId == $"profile-{mapId:N}-v{DefinitionVersion}"`, `Profile.Version == DefinitionVersion`), the **generation-rule consistency group** (NumericRepresentation/decimalPlaces, ToEven, T/Q/S ↔ provenance values), provenance `schema == "profile-adoption/v1"` and `source.mapId == mapId`, **persisted-canonicality** of the provenance text, and the digest binding of the amended generation rule below.
- Otherwise: fail closed; `NotConfigured` unchanged; no synthesized `Configured` identity.

Two properties remain distinct and must be validated separately: (1) the record's fingerprint is self-consistent, and (2) the record actually **is** the canonical built-in default (Branch A) or a machine-authentic adoption descendant (Branch B). Self-fingerprint checking alone establishes neither.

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

#### Amendment (2026-12-04, R1-P2-01 — closure standard, refining the "Required" text above)

Confirmed empirically by the independent review (counterexamples E1–E5; negative controls N1–N8) and kept at severity P2, G1-blocking. The closure standard is now fixed as follows, normative in `docs/map-engine/PRA-03-G0-P2-CLOSURE-01.md` §2:

1. **Strengthen `ValidateDefaultLocalCartesian`** to perform, in addition to its existing checks: explicit `DefinitionVersion == 1`; canonicalized `MeasurementCapabilitiesJson == "{}"`; canonicalized `ProvenanceJson == '{"kind":"builtin","name":"WorldView default"}'`; and fingerprint equality with a freshly constructed `CreateDefaultLocalCartesian(projectId, mapId, ·)` output (timestamp-independent — the fingerprint payload excludes `CreatedAtUtcMs`). The ProjectId binding (which the helper does not take today, R1-P3-01) must be validated in the same predicate via its callers' project context.
2. **Explicitly separate the two properties:** fingerprint self-integrity (`Validate`) and canonical built-in default identity are independent; self-fingerprint correctness alone (E1–E5 all had it) is not evidence of canonical identity. No implementation may rely on self-fingerprint validation alone.
3. **Negative tests are mandatory** (today `SpatialReferenceRulesTests.cs` has zero coverage of this helper): at minimum E1 (version), E2 (capabilities), E3 (provenance), E4 (combined), broken self-fingerprint, project mismatch, map mismatch, and the N1–N7 frame-field deviations, each asserting the specific tripped check (CLOSURE-01 §2.3 NA-01…NA-08). E5-class JSON whitespace variants are accepted by design under canonicalized (semantic) comparison; the required rejection classes are the semantic differences.
4. `NotConfigured` semantics unchanged; no synthesized `Configured` identity; the strengthened validation applies at the DB write boundary and at every canonical-default consumption site.

### R1-P2-02 — §3.4 recommended identity predicate is single-branch (added 2026-12-04)

**Finding (review R1 §6.3, against this report's disposition text — not against the G0-P2-01 core claim):** the §3.4 recommended predicate omitted the Profile Adoption chain. Geometry content forces a precision profile at `ReadMapSceneProjectionSourceUseCase.cs:92-96,132-133` (lines this report's §3.3/§3.4 citations omitted) and profiles are installed only by Profile Adoption, which re-identifies the definition (adoption ID, version+1, adoption provenance, binding switch). A literal "fingerprint == canonical default" predicate therefore fail-closes identity mapping for the entire geometry-bearing population PRA-03 G2–G5 serve.

**Required (closure standard, normative in CLOSURE-01 §3 and Taskbook V0.4 §2.1; revised 2026-12-05):** the G1 identity admission rule is the **dual-branch predicate** — Branch A (bare canonical default, per the G0-P2-01 amendment above) or Branch B (machine-authentic Profile Adoption descendant: profile present, `DefinitionVersion >= 2`, capabilities invariant `"{}"`, canonical frame field set preserved, ID matching `adopted-profile-{mapId:N}-v{DefinitionVersion}-{digest16}`, the adoption-generated profile identity pair and generation-rule consistency group, provenance `schema == "profile-adoption/v1"`, `source.mapId == mapId`, persisted-canonicality, and `digest16` bound to the **persisted canonical provenance bytes** under the amended canonicalize-then-hash generation rule — CLOSURE-01 §3.2/§3.5) — with negative tests for wrong digest, non-canonical persisted provenance, wrong MapId (identity and provenance), wrong version, illegal provenance schema, tampered measurement capabilities, fabricated descendants, profile identity/consistency violations, and frame-preservation violations (CLOSURE-01 §3.4 NB-01…NB-18 plus the IB-01/IB-02 integration controls proving a genuine record through the real read chain with the digest computed over persisted bytes). All other cases fail closed; `NotConfigured` semantics are untouched and no `Configured` identity is synthesized. Branch B proves structural self-authentication, not derivation legitimacy (CLOSURE-01 §3.3 boundary). **(Extended 2026-12-05, R3-P2-01):** Branch B additionally validates the **complete structural generation contract** of `BuildProvenance` — exact member sets at every document level (missing/duplicate/unknown rejected), canonical D-form `source.extentRevisionId`, canonical exact-decimal extent/`gateM.m` text, and the fixed generation tokens (`source.s.source == "user_input"`, `derivation.ruleId == "local-cartesian-l0/v1"`, the five `gateM` constants `uNumerator`/`uDenominator`/`multiplier`/`comparison`/`result`) — CLOSURE-01 §3.2 B14–B17, with negative tests NB-19…NB-27; the claim is exact **generated-shape** recognition and structural self-authentication, not legitimacy re-derivation — a fully self-consistent fabrication reproducing every generated-shape invariant remains outside read-side detection.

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
- Amendment (2026-12-04, P2-CLOSURE-01): the blocking condition is now explicit — **G1 = NO-GO until both R1-P2-01 (strengthened canonical-default validation with negative tests) and R1-P2-02 (dual-branch identity predicate with negative tests) are separately confirmed closed by independent review of their implemented predicate sub-gate**, normative in `docs/map-engine/PRA-03-G0-P2-CLOSURE-01.md` §7 and Taskbook V0.4. The documentation-only closure (this amendment set) specifies the standards; it does not itself close the findings and does not authorize production implementation. G0's verdict stands at `APPROVED_WITH_FOLLOW_UP` as returned by independent review R1.
- G2 must record the in-process index construction boundary before choosing an index.
- The stale polygon comment must be corrected in a separate reviewed documentation-only change before G3.
- No production implementation, schema change, macOS work, generalized concurrency infrastructure or scope expansion is authorized by this audit.
