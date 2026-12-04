# PRA-03 G0 Source Audit — Independent Source Review R1

**Review result: APPROVED_WITH_FOLLOW_UP**
**Review date:** 2026-12-04
**Reviewed object:** PR #91 — `audit/pra-03-g0-source-audit` @ `eeba5d85e08e7365267c152968aafa532819bc64`, report `docs/map-engine/PRA-03-G0-SOURCE-AUDIT-2026-12-04.md`
**G0 source baseline:** `master` @ `012f0b75e3a8dc5304c605ab1af733bcbbe61e49` (re-fetched and verified byte-identical at review time)
**Taskbook:** `docs/map-engine/PRA-03-IMPLEMENTATION-TASKBOOK-v0.3.md` (blob `9a3cc7dceba655b51494f390af945432b8f6a6c3`)
**Reviewer independence:** fresh clone in a dedicated directory; no reuse of the audit author's working tree, build outputs or unlisted local files; all conclusions below re-derived from the baseline checkout with paths, line numbers and one executed experiment.

## 1. Review environment and checkouts

| Item | Value |
|---|---|
| Clone | `git@github.com:luqizheng/worldview.git` → fresh directory (SSH, 2026-12-04) |
| Baseline checkout | `master` @ `012f0b75e3a8dc5304c605ab1af733bcbbe61e49` — `git log -1` = "docs: integrate PRA-03 taskbook V0.3"; SHA matches the taskbook §1 fixed value exactly |
| Report checkout | worktree at `eeba5d85e08e7365267c152968aafa532819bc64` (PR #91 head) |
| Executed experiment | standalone scratch console project referencing `WorldView.Domain.csproj` at the baseline checkout; run with `dotnet run`; project deleted after the experiment, never committed |
| Local verification runs | counterexample experiment only; no full build/test cycle claimed by this review |

## 2. PR #91 and master actual state (re-fetched at review time)

- PR #91: `OPEN`, **Draft**, base `master` @ `012f0b75e3a8dc5304c605ab1af733bcbbe61e49`, head `eeba5d85e08e7365267c152968aafa532819bc64`, `MERGEABLE`. Both values match the review taskbook's fixed baseline exactly; no re-baselining was needed.
- PR diff vs master: 2 files, +258/−0 — the audit report (236 lines) and `plan.md` updates. Docs-only; no production code in the PR.
- Commits on the branch: `a4fdba0` (audit), `d884d4d` (plan.md), `eeba5d8` (canonical reference validator test evidence).
- CI for PR #91 head: `.NET CI` runs triggered on the pull_request event; Windows Debug passed, Windows Release and remaining jobs were still running at review start (runs `47334020775`, `47334097300`, both `docs: PRA-03 G0 source audit against current master`). Final state re-checked at publication (§15 note).

## 3. Scope and non-coverage

Covered: taskbook §5/G0 items — snapshot identity/version; Spatial Reference canonical identity (deep review + executed counterexamples); coordinate types; geometry vocabulary vs scene support; polygon fill semantics; camera/frame capture; renderer/index/lifecycle/thread boundaries; ME-05/06/08 authority mapping; audit evidence integrity (all 18 blob SHAs + line spot-checks).

Not covered: full solution build/test matrix (not required for a docs-only audit review; one targeted experiment was executed); macOS; performance measurements; the correctness of ME-05/06/08 document contents beyond their authority/status claims; the audit author's plan.md edits beyond confirming they only record audit status.

## 4. A — Audit baseline and evidence integrity: PASS

1. All 18 blob SHAs in audit §2 were re-resolved with `git rev-parse 012f0b7:<path>`; **18/18 match** exactly. Evidence table is faithful to the baseline.
2. Taskbook and plan blobs match: `PRA-03-IMPLEMENTATION-TASKBOOK-v0.3.md` = `9a3cc7dceba655b51494f390af945432b8f6a6c3`, `plan.md` = `d0510269e3a1aff8b6a0d071f9d6cef54edf8a90` — identical to the values the report declares in its header.
3. Line-number spot-checks against the baseline all resolve: `SceneSnapshot.cs:51-65/98-126/160-161`, `SceneContentModel.cs:158`, `MapSceneContentProjector.cs:289-335`, `SceneSnapshotPublisher.cs:125-145/316-325`, `ReadMapSceneProjectionSourceUseCase.cs:36-58/135-164`, `SpatialReferenceDefinition.cs:73-127/163-215/242-274`, `SpatialReferenceServices.cs:12-41`, `MapSceneProjectionSource.cs:38-80/118-160/245-277`, `GeometryRules.cs:23-26/59-64`, `MapSceneRenderer.cs:35-75`, `ViewportTransform.cs:10-17/26-60/62-98`, `ViewportFrameInput.cs:13-32`, `MapViewportBinding.cs:1-80`, projector/renderer/publisher/rules test line ranges — all verified.
4. No design document or recommendation is presented as an implemented capability: audit §4 explicitly labels every ME contract as recommended/working baseline and states "No cited working contract overrides current source". Verified against the actual documents (see §12, item I).
5. No important implementation that would change conclusions was found omitted — with one partial-coverage exception in audit §3.4 itself (the Profile Adoption chain), which is the subject of finding **R1-P2-02** below; it does not invalidate any audit conclusion but changes the required G1 predicate shape.

## 5. B — Snapshot identity and version: PASS (audit conclusion confirmed)

| Audit claim | Independent verification |
|---|---|
| `SceneSnapshot.SnapshotVersion` is a publisher-lifecycle counter, not content version | Confirmed. `SceneSnapshot.cs:51-52` ("发布器分配的单调快照版本（发布器生命周期内严格递增）"); `SceneSnapshotPublisher.cs:125-145` `AllocateCandidateVersion` mutates publisher-owned `_lastAssignedVersion` under `_gate`; `SceneSnapshotPublisher.cs:317-325` rejects `candidate.SnapshotVersion <= _publishedVersion` ("non_monotonic_version") then `Interlocked.Exchange` publishes. Nothing content-derived enters this number. |
| `SceneSnapshot.ContentIdentity` is SCID/2, validated against captured identities | Confirmed. `SceneSnapshot.cs:60-67,104-125`: constructor rejects invalid identity, mismatches `IdentitySchemaVersion` against assembler version, and **recomputes** `SceneContentIdentity.Compute(context, mapInitialStateIdentity, spatialReferenceIdentity)` at :118-121; SCID/1 blank snapshots must not carry source identities (:123-125). |
| `MapInitialStateContentIdentity` = Project + Map + active revision | Confirmed (`MapSceneProjectionSource.cs:10-22`). |
| `SpatialReferenceDefinitionIdentity` = Project + SpatialReferenceId + DefinitionVersion + DefinitionFingerprint | Confirmed (`MapSceneProjectionSource.cs:38-50`, private ctor — no public minting path). |
| `CursorVersion` is a coherence token only, never copied into semantic identity | Confirmed. `MapSceneProjectionSource.cs:245-247,256` (doc: "CursorVersion is retained only as coherent-read evidence and is never part of MapInitialStateContentIdentity or SCID/2"); `ReadMapSceneProjectionSourceUseCase.cs:143-154` double-read mutation detection; `grep CursorVersion src/WorldView.Presentation/` returns **zero** hits. |
| `ViewportFrameInput` carries `ViewportGeneration` separately | Confirmed (`ViewportFrameInput.cs:21,30`). |

Disposition: a future index must bind to `SceneSnapshot.ContentIdentity` (SCID) and carry viewport generation for interactive results; `SnapshotVersion` must never be used as a content-version tuple member. Audit §3.3 disposition **accepted unchanged**.

## 6. C — Spatial Reference canonical identity (highest priority)

### 6.1 G0-P2-01 is CONFIRMED by executed counterexample

`SpatialReferenceRules.ValidateDefaultLocalCartesian` (`SpatialReferenceDefinition.cs:108-127`) first calls `Validate` (:163-171), which only recomputes the fingerprint from the record's own content ("self-fingerprint"), then checks: map-bound ID (:113-115), Kind, CoordinateUnit, AxisOrder, Dimension, WrapBehavior, null VerticalReferenceId, null PrecisionProfile, `ValidDomainJson == "{}"`, `DefinitionParametersJson == '{"origin":"map-local"}'` (:116-124). **`DefinitionVersion`, `MeasurementCapabilitiesJson`, `ProvenanceJson` and `CreatedAtUtcMs` are not compared to the canonical defaults.**

Experiment (standalone scratch project at the baseline checkout; `SpatialReferenceRules.Create` used to mint self-consistent fingerprints for tampered records; map-bound ID retained; all other frame fields identical to canonical):

```text
canonical: id=local-cartesian-2d-world-unit-dc2dc596fccd40618930b3d97d5b646a
canonical: version=1 fp=aaf2166cef435651…

=== G0-P2-01 counterexamples (ACCEPTED = gap proven) ===
E1 version=7:                                 ACCEPTED — version=7
E2 capabilities={"area":true,"length":true}:  ACCEPTED
E3 provenance={"kind":"custom","name":"…"}:   ACCEPTED
E4 version=999 + caps + provenance combined:  ACCEPTED
E5 non-canonical JSON whitespace formatting:  ACCEPTED (canonicalized by NormalizeAndValidate :209-215)

=== negative controls (REJECTED = checked fields are controlled) ===
N1 kind=Projected / N2 unit=metre / N3 axis=YX / N4 dimension=3 /
N5 wrap=WrapX / N6 foreign parameters / N7 non-empty validDomain: REJECTED (CoreDomainConflictException)
N8 broken self-fingerprint: REJECTED (ArgumentException)

=== audit's recommended-predicate core (canonical fingerprint identity) ===
E6 canonical fingerprint recomputed with different CreatedAtUtcMs == original: True
   (fingerprint payload :245-272 indeed excludes CreatedAtUtcMs — no timestamp ambiguity)
E7 untampered re-mint fingerprint == canonical fingerprint: True
```

All five counterexamples pass; all eight negative controls are correctly rejected. **Answers to the review taskbook's six questions:** (1) yes — the helper verifies only the record's own fingerprint, never the full canonical fingerprint; (2) yes — `DefinitionVersion` may be any value ≥ 1 (E1/E4); (3) yes — measurement capabilities may be arbitrary canonical JSON objects (E2/E5); (4) yes — provenance may be arbitrary canonical JSON objects (E3); (5) canonical ID / Dimension=2 / XY / LocalCartesian / world-unit / WrapBehavior.None are all correctly constrained inside the helper (N1–N7), while **ProjectId is not checked inside the helper at all** — the helper does not take a projectId parameter; Project binding is enforced only by the production write path (`SqliteCoreDomainDatabase.cs:232-233`) and by the capture path (`ReadMapSceneProjectionSourceUseCase.cs:47-49`); (6) the actual creation path cannot exclude the anomalies by construction — see 6.2.

### 6.2 Path analysis: where the gap is and is not reachable

- **Creation:** `MapRules.CreateMap` → `CreateDefaultLocalCartesian` (`MapCreation.cs:89`) is the only Domain production plan builder, and it always mints the canonical default. `MapService.CreateMap` (`MapBranchServices.cs:38`) is the only Domain caller of `database.CreateMapStructure(plan)`. So shipped flows produce canonical defaults — exactly as the audit characterizes ("validation-completeness gap, not evidence that the current immutable Map-creation path routinely produces such a record"). However, `MapCreationPlan` is a public record; any Application-layer caller that builds a plan directly reaches the write boundary, where `ValidateDefaultLocalCartesian` (`SqliteCoreDomainDatabase.cs:231`) is the **only** structural defense, and it accepts the tampered record by construction (E1–E5 satisfy the ProjectId/binding cross-checks at :232-233). The gap is therefore real at the DB write boundary, reachable by convention violation rather than by shipped flow.
- **Persistence read-back:** `MapSpatialReference` (`SqliteCoreDomainDatabase.SpatialReferences.cs:239-285`) validates self-fingerprint only (:283) — tamper-with-recomputed-fingerprint is indistinguishable from legitimate data at read time.
- **Registration cannot shadow the default:** `InsertSpatialReferenceDefinition` rejects profile-bearing candidates (:27-29) and enforces identity uniqueness (:37-39, "Spatial Reference identity 已存在且不可覆盖"), so `RegisterDefinition`/`BindInitial` cannot insert a second, non-canonical definition under the map-bound ID; `BindMapSpatialReference` is NULL-binding-only (:76-78).
- **Scene capture:** `ReadMapSceneProjectionSourceUseCase` uses `SpatialReferenceService.FindDefinition` → `SpatialReferenceRules.Validate` (self-fingerprint only, `SpatialReferenceServices.cs:39-41`); it does **not** call `ValidateDefaultLocalCartesian`. The same self-fingerprint-only pattern applies at all other Spatial Reference consumption sites: `AuthorFirstSliceGeometryUseCase.cs:92`, `ValidateGeometryAssetEnvelopeUseCase.cs:126`, `FirstSliceGeometryInsertionGate.cs:61`, `MapInitialStateService.cs:716`.
- **Tests:** `SpatialReferenceRulesTests.cs` contains **zero** references to `ValidateDefaultLocalCartesian` (no positive and no negative tests of the helper). Audit claim confirmed.

### 6.3 New finding R1-P2-02 — the audit's §3.4 recommended predicate is incomplete: the Profile Adoption chain

The audit's §3.4 "Required disposition" recommends: *"construct the expected default with CreateDefaultLocalCartesian(actualProjectId, actualMapId, actualCreatedAtUtcMs) and require the authoritative definition fingerprint to equal that canonical fingerprint"*. E6/E7 confirm this predicate is exact and timestamp-independent **for the bare default**. What the audit does not say — and what changes the required predicate shape — is:

1. **Any rendered scene content forces a precision profile.** `ReadMapSceneProjectionSourceUseCase.cs:92-96` throws `GeometryPublicationPrecisionGate.MissingProfileMessage` per geometry manifest, and :132-133 throws for `geometryCount > 0`, when `PrecisionProfile` is null. The gate is additionally enforced at `AuthorFirstSliceGeometryUseCase.cs:95,275`, `FirstSliceGeometryInsertionGate.cs:64`, `AssetEnvelopeValidation.cs:360`, `ExactGeometryEnvelopeReader.cs:77`, `SqliteCoreDomainDatabase.Objects.cs:1507`. Even a single POI location is a geometry manifest, so **every non-empty scene implies a profile-bearing definition**.
2. **The profile can only come from Profile Adoption**, which creates a **new definition**: candidate ID `adopted-profile-{mapId:N}-v{version}-{digest16}` where `digest16 = SHA256(provenance)[..16]` (`ProfileAdoptionValidator.cs:428-441`), `DefinitionVersion = current + 1` (:426-428; transaction re-check `SqliteCoreDomainDatabase.SpatialReferences.cs:187-188`), provenance `{"schema":"profile-adoption/v1",…}` (:477-510), then inserts the new immutable definition and switches the Map binding in one transaction (:200-208). `FindCoordinateFrameMismatch` (:179-195) guarantees the frame fields (Kind/Unit/Axis/Dimension/Wrap/VerticalReference/ValidDomain/Parameters/MeasurementCapabilities) are preserved through every adoption hop.

**Consequence:** for every map with actual content, the bound definition's fingerprint is **never** equal to the canonical default fingerprint. If G1 identity mapping implements the audit's recommended predicate literally, projection fails closed for **every geometry-bearing map** — i.e., for the exact population PRA-03 G2–G5 are supposed to serve. Conversely, the bare canonical default (Branch A) only ever backs empty scenes, because content requires adoption.

This is a review finding against the **audit report's disposition text** (not against its G0-P2-01 core claim, which stands). The taskbook §2.1 binding predicate has the same one-branch wording and needs the same clarification at the G1 slice; that amendment follows the plan/taskbook review discipline and is not something this review can effect.

### 6.4 Machine-checkable canonical identity predicate (recommendation)

Define `CanonicalLocalCartesianIdentity(definition, projectId, mapId)` — all checks machine-evaluable, no guessing, no fallback, `NotConfigured` semantics untouched:

1. `definition.ProjectId == projectId` (the helper alone cannot check this; E-series note 6.1(5)).
2. `SpatialReferenceRules.Validate(definition)` passes (self-fingerprint integrity).
3. **Frame fields exactly:** `Kind == LocalCartesian`; `CoordinateUnit == "world-unit"`; `AxisOrder == XY`; `Dimension == 2`; `WrapBehavior == None`; `VerticalReferenceId == null`; canonical `ValidDomainJson == "{}"`; canonical `DefinitionParametersJson == '{"origin":"map-local"}'` — the same set the current helper already checks (N1–N7).
4. **Branch A — bare canonical default:** `SpatialReferenceId == $"local-cartesian-2d-world-unit-{mapId:N}"` AND `DefinitionVersion == 1` AND `PrecisionProfile == null` AND canonical `MeasurementCapabilitiesJson == "{}"` AND canonical `ProvenanceJson == '{"kind":"builtin","name":"WorldView default"}'` AND `DefinitionFingerprint == CreateDefaultLocalCartesian(projectId, mapId, anyTimestamp).DefinitionFingerprint` (timestamp-independence proven by E6).
5. **Branch B — adoption descendant:** `PrecisionProfile != null` AND `DefinitionVersion >= 2` AND `MeasurementCapabilitiesJson == "{}"` (invariant: adoption preserves capabilities through `FindCoordinateFrameMismatch`, and capabilities start at `"{}"` — inductive over the chain) AND `SpatialReferenceId` matches `adopted-profile-{mapId:N}-v{version}-{digest16}` with `digest16` **recomputed** as `SHA256(provenance)[..16]` from the record's own `ProvenanceJson` AND the provenance JSON parses with `schema == "profile-adoption/v1"` and `source.mapId == mapId` (lowercase "D" format). The digest re-computation makes Branch B self-authenticating: a fabricated provenance cannot match the ID without also matching the Domain's provenance shape.
6. Otherwise: fail closed (no identity mapping; no synthesized `Configured` identity).

Strengthening `ValidateDefaultLocalCartesian` (Branch A comparison) plus negative tests for version/capabilities/provenance (as the audit requires) remains necessary; Branch B belongs in the G1 admission predicate with its own negative tests (wrong digest, wrong mapId, version regress, foreign provenance schema).

## 7. D — Coordinate types and projection boundary: audit conclusion CONFIRMED

- `ScenePoint` is an independent `readonly record struct (double X, double Y)` (`SceneContentModel.cs:9`), but map-space, viewport logical and device pixels share `double`/`Avalonia.Point` at boundaries: `ViewportTransform.WorldToScreen/ScreenToWorld` take and return `Avalonia.Point` for **both** world and screen arguments (`ViewportTransform.cs:42-60`); the renderer's device conversion narrows via `(float)(logical.X * scaling)` (`MapSceneRenderer.cs:168-172`). No compile-time non-interchangeable coordinate types exist.
- The projector performs no CRS transformation — it parses exact decimal coordinates to binary64 (`MapSceneContentProjector.cs:349-359`, "no snapping, quantization, axis swap or binary32 intermediate") and camera math is pan/uniform-zoom only.
- Disposition: G1 must introduce distinct compile-time coordinate types and a single projection adapter boundary; no general CRS/GIS engine is justified by the source. Audit §3.1 **accepted unchanged**.

## 8. E — Geometry support scope: audit conclusion CONFIRMED

- Domain vocabulary includes `"curve"` (`GeometryRules.cs:59-64`).
- `MapSceneContentProjector.CreateItem` (`MapSceneContentProjector.cs:289-334`) has exactly: POI/`location`/`point`; River/`centerline`/`line_string` and `multi_line_string`; Landmass/`extent`/`polygon` and `multi_polygon`. Default branch throws `InvalidOperationException` (:333-335) — fail closed; no curve branch, no flattening, no silent omission. Unsupported geometry on members with geometry components also fails closed earlier (:108-110).
- `ConvertRing` requires explicit closure and ≥ 4 coordinates (:338-348).
- Disposition: curve deferral is correct; Domain vocabulary acceptance ≠ scene support. Audit §3.2 **accepted unchanged**.

## 9. F — Polygon EvenOdd semantics: audit conclusion CONFIRMED

- `MapSceneRenderer.DrawPolygonItem` uses `SKPathFillType.EvenOdd` (`MapSceneRenderer.cs:75`) for every polygon path, applying fill and stroke to the same path (:87-102).
- `ScenePolygonRings` XML comment at `SceneContentModel.cs:158` still reads: *"One polygon: ring zero is exterior and remaining rings are holes."* — stale and contradicted by EvenOdd parity semantics for ≥ 3 nested rings.
- Pixel tests cover single-ring polygon fill (`MapSceneRendererPixelTests.cs:203-222`), overlap ordering (:224-248), and large-coordinate binary64 behavior (:250+); **no nested-ring parity fixture exists** (grep for nested/hole fixtures returns nothing).
- Disposition: audit findings G0-P3-01 (stale comment) and G0-P3-02 (missing 3-level parity fixtures) **confirmed**; the comment correction must be a separate documentation-only reviewed change before G3, and G3 must add three-level nested-ring analytic + pixel fixtures with stroke containment verified separately. Audit §3.5 **accepted unchanged**.

## 10. G — Camera and frame capture: audit conclusion CONFIRMED

- `ViewportCamera(CenterX, CenterY, Zoom)` (`ViewportTransform.cs:10-13`) — one uniform zoom scalar; no rotation, skew or non-uniform scale field exists anywhere in the camera model.
- `WorldToScreen`/`ScreenToWorld` are axis-aligned translation+scale formulas (:42-60); `Pan` and `ZoomAt` update center and zoom only (:63-92).
- All input entry points go through this transform: wheel zoom at pointer (`MapViewportControl.cs:333-343`), center-anchored zoom (`MapViewportControl.cs:104-113`), pan drag (:286). No rotation input path exists.
- `ViewportFrameInput` is an immutable captured value (snapshot reference, width/height, render scaling, camera X/Y, zoom, viewport generation — `ViewportFrameInput.cs:22-31`); `CaptureFrame` is a synchronous UI-thread value copy (`MapViewportBinding.cs:39,95`).
- Disposition: audit §3.6 **accepted unchanged**. Future rotation requires a separately reviewed change with conservative bounds from all inverse-transformed viewport corners.

## 11. H — Renderer, index and lifecycle: audit conclusion CONFIRMED

- **No spatial index / culling / geometry hit-test / snap proposal exists in production.** Search over `src/` for `SpatialIndex|RTree|QuadTree|HitTest|SnapProposal|BroadPhase|NarrowPhase|Culling` yields two hits, both framework noise: `MapDrawOperation.cs:34` (`public bool HitTest(Point p) => false;` — the Avalonia `CustomDrawOperation` hit-test stub that always reports a miss, direct evidence that no geometry hit-test exists) and an `IsHitTestVisible` attribute in `LoadingSpinner.axaml`. No test evidence either.
- The renderer traverses all Map Geometry layers ordered by `Order`, then draws **all polygons, then all lines, then all points** in three separate passes (`MapSceneRenderer.cs:50-62`); this Polygon → Line → Point ordering is renderer behavior that culling must preserve.
- Thread boundaries: publication is per-viewport single-writer with `Interlocked.Exchange` + `Volatile.Read` (`SceneSnapshotPublisher.cs:316-325`); the coordinator awaits preparation with `ConfigureAwait(false)` (`PresentationRequestCoordinator.cs:216,278,286,535,782`) so continuations are not guaranteed on the UI context; frame capture is a synchronous UI-thread copy (`MapViewportBinding.cs:95`).
- Disposition: audit §3.7/§3.8 **accepted unchanged**. G2 must record a bounded in-process index-build lifecycle (immutable snapshot scoping, cancellation/close, freshness) before choosing an index; no scheduler/worker pool/event bus. G0-P3-03 **confirmed**.

## 12. I — ME-05 / ME-06 / ME-08 authority boundaries: audit conclusion CONFIRMED

All seven documents cited in audit §4 exist at the exact stated paths/versions: `world-view-me-05-04-…-v0.1.md`, `world-view-me-05-06-…-v0.5.md`, `world-view-me-06-c-…-v0.1.md`, `world-view-me-06-e-…-v0.1.md`, `world-view-me-06-shared-…-v0.3.md`, `world-view-me-08-06-…-v0.1.md`, `world-view-me-08-08-…-v0.1.md`. Status headers verified in-document: ME-06-C — *"Spatial-query consistency working baseline… does not freeze a spatial-index implementation, geometry library, database schema, renderer API or Core Domain descriptor"*; ME-08-06 — *"Product / Editor integration contract. This document does not register Core Domain Object Types, Relationship Types, Command Types, persistence tables, APIs or executable schemas"* and *"It is not a frozen Core Domain contract or implementation authorization"* (:313). The audit's authority map (adopted Domain descriptors > current source/tests > ME-05 computation > ME-01/06 interaction > ME-08 composition) is consistent with the documents' own authority statements; no working document is treated as an adopted capability. Audit §4 **accepted unchanged**.

## 13. Finding register and dispositions

Review findings:

| ID | Severity | Finding | Evidence | Impact | Required action | Blocks gate? |
|---|---|---|---|---|---|---|
| R1-P2-01 | P2 | **G0-P2-01 confirmed.** `ValidateDefaultLocalCartesian` accepts self-consistent records with non-canonical `DefinitionVersion`/`MeasurementCapabilitiesJson`/`ProvenanceJson` (E1–E5); helper has zero test coverage; scene-capture and 4 other consumption sites validate self-fingerprint only; the DB write boundary relies on this helper as its only structural defense for plan-supplied defaults. | `SpatialReferenceDefinition.cs:108-127,163-171`; executed experiment (§6.1); `SqliteCoreDomainDatabase.cs:231-233`; `SpatialReferenceServices.cs:39-41`; `ReadMapSceneProjectionSourceUseCase.cs:44-49`; test grep (§6.2) | A convention-violating Application caller could persist a non-canonical map-bound default; G1 identity mapping cannot rely on the current helper. | Before G1 identity mapping: strengthen the canonical check (§6.4 Branch A) + negative tests for version/capabilities/provenance. No guessed fallback; `NotConfigured` unchanged. | **Yes — G1 identity mapping remains blocked** until closed and independently re-verified. |
| R1-P2-02 | P2 | **Audit §3.4 recommended predicate is incomplete.** Geometry content forces `PrecisionProfile` (6 enforcement sites), and profiles are installed only by Profile Adoption, which re-identifies the definition (`adopted-profile-{mapId}-v{n+1}-{digest}`, version+1, adoption provenance) and switches the binding. Every geometry-bearing map therefore fails a literal "fingerprint == canonical default" predicate; the bare canonical default only ever backs empty scenes. | `ReadMapSceneProjectionSourceUseCase.cs:92-96,132-133`; `GeometryPublicationRules.cs:230-254`; `AuthorFirstSliceGeometryUseCase.cs:95,275`; `FirstSliceGeometryInsertionGate.cs:64`; `AssetEnvelopeValidation.cs:360`; `ExactGeometryEnvelopeReader.cs:77`; `SqliteCoreDomainDatabase.Objects.cs:1507`; `ProfileAdoptionValidator.cs:179-195,426-441,477-510`; `SqliteCoreDomainDatabase.SpatialReferences.cs:184-208` | Literal implementation would fail closed identity mapping for the entire real-content population PRA-03 targets; audit's disposition would mislead G1. | Amend the audit disposition (audit-author follow-up) and the G1 predicate to the two-branch form of §6.4 (canonical default OR machine-authentic adoption descendant); taskbook §2.1 wording needs the same clarification at the G1 slice. | **Yes — G1 predicate definition blocked** until the two-branch predicate is specified, tested and reviewed. |
| R1-P3-01 | P3 | The helper does not take or check `ProjectId`; Project binding is enforced only by the production caller (`SqliteCoreDomainDatabase.cs:232-233`) and capture (`ReadMapSceneProjectionSourceUseCase.cs:47-49`). The audit implies but never states this. | §6.1 answer (5) | A predicate reusing the helper outside the creation path would silently omit the Project binding. | Include explicit `ProjectId` equality in the G1 predicate (§6.4 step 1). | No (absorbed by R1-P2-01/R1-P2-02 work). |
| R1-P3-02 | P3 | Audit §3.3/§3.4 cite `ReadMapSceneProjectionSourceUseCase` lines 36–58/135–164 but omit :92-96/:132-133 (precision gate) — the exact lines that establish the adoption chain behind R1-P2-02. | §6.3 | Context for the canonical predicate was incomplete in the audit report. | Covered by the R1-P2-02 disposition amendment; no separate action. | No. |

Dispositions on the audit report's own findings:

| Audit finding | Disposition |
|---|---|
| G0-P2-01 (canonical validation incomplete, P2) | **Confirmed** — empirically, by counterexample execution, and by path analysis (§6.1–6.2). Keep severity P2; keep G1 blocking. |
| G0-P3-01 (stale polygon ring comment, P3) | **Confirmed** — `SceneContentModel.cs:158` vs `MapSceneRenderer.cs:75` EvenOdd (§9). Separate documentation-only reviewed change before G3. |
| G0-P3-02 (no nested-ring parity fixtures, P3) | **Confirmed** — no nested/hole fixture in pixel tests (§9). G3 adds three-level analytic + pixel fixtures, stroke containment separate. |
| G0-P3-03 (index build lifecycle decision, P3) | **Confirmed** — no index exists; `ConfigureAwait(false)` continuations are context-free; frame capture is UI-thread-bound (§11). G2 records the bounded in-process build boundary first. |

## 14. Audit report omissions / over-inference assessment

- **Omission (material, one):** the Profile Adoption chain and precision gate relative to the §3.4 predicate — R1-P2-02/R1-P3-02. This narrows the audit's recommended disposition but does not contradict any audit conclusion.
- **Omission (minor):** the helper's missing `ProjectId` check — R1-P3-01.
- **Over-inference:** none found. Every audited claim re-verified true; the audit consistently declines to claim runtime capabilities from design documents; its "validation-completeness gap, not routine production of non-canonical records" characterization is exactly right.
- The audit's own gate statement correctly anticipates this review's focus: "The reviewer should specifically challenge G0-P2-01 against actual Domain creation, validation and persistence paths" — done, with execution.

## 15. Final gate statement

**G0 verdict: APPROVED_WITH_FOLLOW_UP.**

1. The G0 audit report is accepted as an accurate source audit for baseline `012f0b75e3a8dc5304c605ab1af733bcbbe61e49`. Its evidence inventory is verifiable (18/18 blob SHAs), its nine matrix conclusions all re-verify, and it makes no unsupported capability claims.
2. **G1 Identity Mapping remains blocked** until both: (a) R1-P2-01 — the canonical-default predicate is strengthened with negative tests and independently re-verified; and (b) R1-P2-02 — the predicate is extended to the two-branch form (canonical default OR machine-authentic Profile-Adoption descendant, §6.4) with the audit disposition and taskbook §2.1 wording amended accordingly. `NotConfigured` semantics must remain untouched; no synthesized `Configured` identity.
3. G0-P3-01/02/03 stand as non-blocking follow-ups with their original timing (comment-only change before G3; fixtures in G3; lifecycle record before G2 index choice).
4. No production implementation, schema change, generalized concurrency infrastructure or scope expansion is authorized by this review. This review itself changes no production code; its scratch experiment directory was deleted and never committed.

— Independent Review R1, 2026-12-04
