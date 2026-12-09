# PRA-03 — Projection, Spatial Index and Geometry Interaction Implementation Taskbook V0.5

- Date: 2026-12-04; **revised 2026-12-06** (G1 Predicate Sub-gate approval/integration and G1 Identity Adapter implementation integration record — see §5)
- Status: **G1 APPROVED_WITH_FOLLOW_UP; G2 PRODUCTION IMPLEMENTATION EXPLICITLY AUTHORIZED / IN PROGRESS; G3–G5 BLOCKED / NOT AUTHORIZED**
- Supersedes: V0.4, V0.3, V0.2 and V0.1
- Review basis:
  - R1 findings F1–F8 were reverified and closed by independent R2 review of V0.2 at exact HEAD `f255a4ab21a9f9216d5bf9da80f90d7b06abe0e1`; report: `docs/map-engine/PRA-03-INDEPENDENT-TASKBOOK-REVIEW-R2.md` on branch `review/pra-03-taskbook-r2`, report commit `62d461f2aa2cab6012667ca52934d7f6c6409b51`. R2 verdict: `APPROVED_WITH_FOLLOW_UP`, no P0/P1/P2; five P3 wording/documentation follow-ups N1–N5 were dispositioned in V0.3.
  - The G0 source audit (`docs/map-engine/PRA-03-G0-SOURCE-AUDIT-2026-12-04.md`) was independently reviewed (report `docs/map-engine/PRA-03-G0-INDEPENDENT-SOURCE-REVIEW-R1.md`, merged by PR #92 at `4c3b10ff21f2327730bfbd60d75e96998694ecbc`): verdict `APPROVED_WITH_FOLLOW_UP` with **two blocking P2 findings R1-P2-01/R1-P2-02** against the canonical Spatial Reference identity predicate. V0.4 is the documentation-only amendment that incorporates the required dual-branch predicate and the strengthened canonical-default validation standard (task `PRA-03-G0-P2-CLOSURE-01`; normative fix standard `docs/map-engine/PRA-03-G0-P2-CLOSURE-01.md`).
  - **2026-12-05:** the R2 technical audit of PR #94 (`56da3875`) returned **R2-P2-01 / R2-P2-02 / R2-P3-01**; this revision incorporates their corrections (Branch B digest byte-transparency via the amended generation rule, profile identity pair and consistency checks, PR-lifecycle corrections). Note: **PR #93** (`pra-03-g0-p2-closure-01`, CLOSED unmerged as superseded after PR #94 integration) was a competing, non-identical closure draft and is not an approved source; PR #94 is the sole normative closure-specification integration. PR #91 remains CLOSED/unmerged (closed 2026-12-04T13:05:50Z, before PR #94 creation; its branch-tip addendum commits are unintegrated).
  - **2026-12-05 (R3):** the R3 technical audit of PR #94 at exact HEAD `06f01de` (audit note 2026-12-04T17:00:21Z) accepted the R2 corrections and returned **R3-P2-01** — Branch B did not yet validate the complete `BuildProvenance` structural generation contract (exact member sets, canonical revision GUID, canonical extent/`gateM.m` decimals, fixed generation tokens). This revision adds §2.1 Branch B items 13–16, extends the normative evaluation order, and mandates negative tests NB-19…NB-27 (§5/§6).
  - **2026-12-05 (token-follow-up review):** the independent fresh-clone review of PR #98 at exact HEAD `fb9fb611` (report `docs/map-engine/PRA-03-V0.5-TOKEN-FOLLOWUP-INDEPENDENT-REVIEW.md`, Draft PR #99; verdict `APPROVED_WITH_FOLLOW_UP`, no new P0/P1/P2) returned **P3-01** (B12 lost its profile-side value clauses) and **P3-02** (B13's fail-closed claim and NB-02/NB-28 fixture sketches did not match the authoritative read boundary). This revision disposes of both: item 12 is rewritten self-contained with the seven profile↔provenance clauses restored; item 10 and item 7 are restated with the P3-02 evaluation-surface semantics (product-owner decision, option A — the authoritative read chain keeps its normalization behavior; JCS-equivalent storage-form differences are normalized before delivery and admitted). Normative source: CLOSURE-01 §0.4, §3.2, §3.4, §3.5.1.
- Repository: https://github.com/luqizheng/worldview
- Source baseline: `master` merge commit `3c4720820657ab735fd5561efb6a68896178ec68` (WP-40-B1 I7 / PR #86); G0 audit/review baseline `012f0b75e3a8dc5304c605ab1af733bcbbe61e49`; review integration `4c3b10ff21f2327730bfbd60d75e96998694ecbc`
- Governing plan: root `plan.md`, especially §§2, 7, 8, 9, 10.46–10.50
- Execution model: Windows-only before V1.0; local-first single-machine desktop; one work package at a time
- Depends on: PRA-01 immutable SceneSnapshot; PRA-02/WP-30C viewport lifecycle and camera transform; WP-40-B1 I1–I7 real content projection and rendering; DESIGN-EXTENT r10; DESIGN-SCENE r14; Spatial Reference Ownership V1; Profile Adoption (PROFILE-ADOPTION-01) as the only precision-profile installation path

---

## 1. Objective

Add the minimum correct spatial-presentation capability needed to make the real map renderer interactive and avoid unnecessary work as maps grow:

1. explicit coordinate-space boundaries and a replaceable projection adapter;
2. snapshot-scoped spatial querying and viewport culling;
3. deterministic geometry hit testing and snap proposals.

PRA-03 is a presentation capability. It does not create a second geometry authority and does not write formal map data. All accepted edits remain Application/Core Domain operations.

## 2. Source-backed baseline audit

The following facts were verified against the integrated master tree at the source baseline above:

| Area | Existing implementation | Consequence |
|---|---|---|
| Projection identity | `WorldView.Presentation.Identity.ProjectionDefinition` has `NotConfigured` and a reserved `Configured(id, version)` state | Identity state exists; no executable projection implementation or configured CRS authority is implied |
| Camera transform | `WorldView.Desktop.Rendering.ViewportTransform` maps map/world coordinates to Avalonia logical pixels; supports inverse, pan and pointer-anchored zoom | Reuse it. Do not duplicate camera math or mislabel camera transforms as map projections |
| Scene coordinates | `ScenePoint` stores binary64 map-space coordinates; `SceneBounds` is immutable and supports construction, union and conservative expansion | Reuse these primitives; add explicit coordinate types at subsystem boundaries where required |
| Scene geometry | `SceneContentItem` exposes immutable `GeometryBounds` and `RenderBounds`; Point, Line and Polygon items expose typed geometry | These are the index inputs and narrow-phase geometry sources |
| Snapshot | `SceneSnapshot` owns immutable layers/items, SCID identity and union bounds | Any derived index must be immutable/disposable and scoped to this exact snapshot identity |
| Renderer | `MapSceneRenderer` traverses the full formal content collection and draws Polygon → Line → Point | Add conservative culling only after indexed-vs-reference pixel equivalence tests |
| Viewport lifecycle | `MapViewportBinding` owns frame capture, camera and existing per-viewport runtime lifecycle | Integrate queries through this owner; do not introduce a second coordinator |
| Existing interaction contract | `world-view-spatial-presentation-and-geometry-interaction-contract-v0.1.md` defines typed coordinate spaces, two-stage query, logical-pixel tolerances, deterministic ranking and proposal-only snapping | Use as a baseline; resolve stale/underspecified details before freezing implementation decisions |

### 2.1 Important semantic distinction

`ProjectionDefinition.NotConfigured` means there is no authoritative configured projection definition. The current Spatial Reference baseline is Local Cartesian / XY / `world-unit`. The current camera transform is a local map-plane-to-screen transform. These are not interchangeable concepts.

PRA-03 must not:
- invent EPSG identifiers or a geographic CRS;
- silently treat longitude/latitude as Cartesian metres;
- create a fake `Configured` projection identity;
- claim general CRS transformation support without an authoritative definition and explicit validity/unit/wrap semantics.

**Identity-mapping admission predicate (binding, dual-branch — V0.5; V0.4 superseded):** identity mapping is permitted **only** for the bound authoritative Spatial Reference definition when it exactly matches **Branch A or Branch B** below. Both branches are machine-evaluable from the authoritative definition record plus the ProjectId/MapId of the authoritative read context. The four semantic values (Dimension = 2, `axis_order = XY`, `coordinate_unit = world-unit`, `wrap_behavior = None`) alone are insufficient in **both** branches: a custom or non-canonical Spatial Reference that happens to share them is not admitted. All required facts must be read from the bound authoritative definition and validated by the checks below; callers may not infer them from coordinate magnitudes, labels, defaults, or the absence of a projection. `ProjectionDefinition.NotConfigured` remains `NotConfigured`: the identity adapter implements already-authoritative local coordinate semantics, is not a configured projection, and MUST NOT mint or synthesize `Configured(id, version)`. Any definition matching neither branch — or failing any check of its candidate branch — fails closed.

**Branch A — bare canonical built-in default.** All of:
1. `ProjectId` equals the read context's ProjectId (non-empty GUIDs);
2. fingerprint self-integrity passes (`SpatialReferenceRules.Validate`);
3. canonical frame fields exactly: `Kind == LocalCartesian`; `CoordinateUnit == "world-unit"` (ordinal); `AxisOrder == XY`; `Dimension == 2`; `WrapBehavior == None`; `VerticalReferenceId == null`; canonicalized `ValidDomainJson == "{}"`; canonicalized `DefinitionParametersJson == '{"origin":"map-local"}'`;
4. `SpatialReferenceId == $"local-cartesian-2d-world-unit-{mapId:N}"` (GUID "N" format);
5. `DefinitionVersion == 1`;
6. `PrecisionProfile == null`;
7. canonicalized `MeasurementCapabilitiesJson == "{}"`;
8. canonicalized `ProvenanceJson == '{"kind":"builtin","name":"WorldView default"}'`;
9. `DefinitionFingerprint` equals the fingerprint of a freshly constructed `CreateDefaultLocalCartesian(projectId, mapId, ·)` output (timestamp-independent: the fingerprint payload excludes `CreatedAtUtcMs`);
10. the evaluated record is exactly the definition bound to `mapId` on the authoritative read path.

Items 5, 7, 8 and 9 are the strengthening of `ValidateDefaultLocalCartesian` required by review finding R1-P2-01 (the current helper accepts self-consistent records with non-canonical version/capabilities/provenance — executed counterexamples E1–E5); item 1 supplies the Project binding the helper never took (R1-P3-01). JSON field comparisons are canonicalized (semantic) comparisons, so whitespace-only variants of the canonical documents are accepted by design.

**Branch B — Profile Adoption descendant.** All of:
1. `ProjectId` equals the read context's ProjectId, and the evaluated record is the definition bound to `mapId` on the authoritative read path;
2. `PrecisionProfile != null`;
3. `DefinitionVersion >= 2`;
4. canonicalized `MeasurementCapabilitiesJson == "{}"` (capabilities start at `"{}"` on the canonical default and are preserved through every adoption hop by `FindCoordinateFrameMismatch` — invariant holds inductively over the chain);
5. the coordinate frame field set of Branch A item 3 is preserved (the only authoritative frame is the canonical Local Cartesian default; `ProfileAdoptionValidator.FindCoordinateFrameMismatch`, enforced in `BuildCandidate` and in the adoption transaction, preserves every one of these fields across each hop — equality with the canonical set is the chain-independent expression of frame preservation);
6. `SpatialReferenceId` matches `adopted-profile-{mapId:N}-v{V}-{D}` exactly, where `{mapId:N}` is the current MapId in GUID "N" format, `V` is the decimal rendering of the record's own `DefinitionVersion` (no leading zeros) and `D` is 16 lowercase hex characters;
7. **digest binding over as-delivered provenance text (R2-P2-01 amended; P3-02 evaluation-surface correction):** the generation rule is amended to **canonicalize-then-hash** — `BuildCandidate` computes `D = SHA256(UTF8(FieldManifestCanonicalizer.Canonicalize(provenance)))[..16]`, hashing exactly the RFC 8785 canonical text that the adoption transaction persists (`SpatialReferenceRules.Create` → `CanonicalObject`, `SqliteCoreDomainDatabase.SpatialReferences.cs:201,316`). At verification, `D == SHA256(UTF8(P))[..16]` where `P` is the provenance text **as delivered to the predicate**, hashed as-received with no parse/canonicalize/re-serialize step. For genuine records delivery is byte-identical to the persisted bytes (read-side normalization is the identity transform on already-canonical text — fixed-point property — proven per-record by the mandated IB-01/IB-02 integration tests). JCS-equivalent storage-form differences in a persisted row (whitespace, key order, numeric spellings such as `28.0`/`2.8e1`) are normalized by the authoritative read boundary before delivery and **admitted** — normalize-and-admit by design (P3-02 product-owner decision, option A; CLOSURE-01 §3.5.1); they are not claimed to fail anywhere. Content-changing tampering without a fingerprint update is rejected at the read boundary before any Branch B check. B7 is evaluated only **after** the predicate-input canonicality check (item 10) passes — non-canonical text as delivered to the predicate fails closed without hashing. Rationale: under the current pre-amendment rule the digest is minted over the pre-canonicalization `BuildProvenance` text (`ProfileAdoptionValidator.cs:426-428`), which is **not persisted anywhere**, so no read-side verification could ever succeed; full design, read-boundary delivery semantics and rejected alternatives: CLOSURE-01 §3.5;
8. the provenance parses as a JSON Object whose `schema` member has JSON token kind String and equals `"profile-adoption/v1"`;
9. the provenance's `source.mapId` member has JSON token kind String and equals `mapId.ToString("D")` (GUID "D" format, invariant lowercase);
10. **predicate-input canonicality and encoding integrity (R2-P2-01; P3-02 evaluation-surface correction):** the provenance text `P` **as delivered to the predicate** satisfies `FieldManifestCanonicalizer.Canonicalize(P) == P` (ordinal) and is strict ASCII (every genuine `BuildProvenance` output is ASCII; UTF-8 string→bytes re-encoding is byte-identical). These are **predicate-input invariants**: they validate the text the predicate receives — never the raw SQLite TEXT bytes. Through the authoritative read chain the delivered text is always canonical (JCS-equivalent storage-form differences are normalized at the read boundary and admitted — CLOSURE-01 §3.5.1), so item 10 can only fail when a constructed record hands non-canonical or non-ASCII text directly to the predicate (the NB-02 fixture class). Evaluation remains before item 7; failure fails closed without a digest computation;
11. **adoption-generated profile identity pair (R2-P2-02):** `PrecisionProfile.ProfileId == $"profile-{mapId:N}-v{DefinitionVersion}"` (ordinal) and `PrecisionProfile.Version == DefinitionVersion` — minted exactly so by `BuildCandidate` (`ProfileAdoptionValidator.cs:425-429,448-458`); `NormalizeAndValidate` enforces neither equality today, so both checks are explicit;
12. **generation-rule consistency and JSON token kinds (R2-P2-02; F-1; P3-01 profile-side clauses restored):** `derivation.decimalPlaces` MUST be a JSON Number whose raw token is a canonical nonnegative base-10 integer (ASCII digits only; no sign, leading zeros except `0`, decimal point or exponent) within Int32 range; JSON strings such as `"28"` MUST reject without coercion. The seven profile↔provenance consistency clauses are explicit read-side requirements — the generation side emits exactly these bindings (`ProfileAdoptionValidator.cs:448-458,477-514`) but `NormalizeAndValidate` enforces none of them (`SpatialReferenceDefinition.cs:190-207`): (1) `PrecisionProfile.NumericRepresentation` MUST equal `"decimal-fixed/{N}"` (ordinal), where `N` is the parsed `derivation.decimalPlaces`; (2) `derivation.numericRepresentation` MUST be a JSON String ordinal-equal to that same value; (3) `PrecisionProfile.RoundingMode` MUST equal `MidpointRounding.ToEven` (generation-side validation checks only `Enum.IsDefined`, so any other defined member rejects here); (4) `derivation.roundingMode` MUST be a JSON String ordinal-equal to `"ToEven"`; (5) `ExactDecimalText.Format(PrecisionProfile.MinimumAuthoringTolerance)` MUST ordinal-equal `derivation.t`; (6) `Format(PrecisionProfile.MaximumAbsoluteQuantizationError)` MUST ordinal-equal `derivation.maximumAbsoluteQuantizationError`; (7) `Format(PrecisionProfile.SmallestMeaningfulFeatureSize)` MUST ordinal-equal `source.s.value`. `derivation.numericRepresentation`, `derivation.roundingMode`, `derivation.t`, `derivation.maximumAbsoluteQuantizationError` and `source.s.value` MUST each be JSON String, checked before their value comparisons. No value conversion may erase token kind or lexical spelling before validation; item 12 binds the profile record to the provenance document and does not re-derive the authoritative T/Q/S facts. Identical semantics: CLOSURE-01 §3.2 B12;
13. **exact structural member sets and JSON object token kinds (R3-P2-01; F-1):** root and each nested structural node (`source`, `source.extent`, `source.s`, `derivation`, `gateM`) MUST be JSON Object; arrays/scalars/null reject. Exact member sets: root `{schema, source, derivation, gateM}`; `$.source` `{mapId, extentRevisionId, extent, s}`; `$.source.extent` `{minX, minY, maxX, maxY}`; `$.source.s` `{value, source}`; `$.derivation` `{ruleId, t, maximumAbsoluteQuantizationError, roundingMode, decimalPlaces, numericRepresentation}`; `$.gateM` `{m, uNumerator, uDenominator, multiplier, comparison, result}`; any missing, duplicate or unknown member rejects.
14. **canonical revision GUID and token kind (R3-P2-01; F-1):** `source.extentRevisionId` MUST be JSON String; `Guid.TryParseExact(text, "D")` succeeds and `value.ToString("D")` equals the text ordinally (`RequireGuid`, `ProfileAdoptionValidator.cs:678-687`); cross-field equality to the transaction-reread active revision is not re-derived at read time (boundary below).
15. **canonical extent / gate-M decimal text and token kinds (R3-P2-01; F-1):** `source.extent.minX/minY/maxX/maxY` and `gateM.m` MUST be JSON String; `ExactDecimalText.Parse` succeeds and `ExactDecimalText.Format(Parse(text)) == text` ordinally (`RequireDecimal`, `ProfileAdoptionValidator.cs:689-712`); underlying authoritative facts are not re-derived at read time (boundary below).
16. **fixed generation tokens and token kinds (R3-P2-01; F-1):** `source.s.source`, `derivation.ruleId` and all five `gateM` constants MUST be JSON String; values are `"user_input"`, `"local-cartesian-l0/v1"`, `"1"`, `"9007199254740992"`, `"10"`, `"greater_than_or_equal"`, `"accepted"` respectively (source `ProfileAdoptionValidator.cs:499,501,509-513`).

Evaluation order (normative): 1 → 2 → 3 → 4 → 5 → 6 → 8 → 13 (B14 exact member sets) → 9 → 11 → 12 → 14 → 15 → 16 → 10 → 7, fail-closed otherwise. **Branch B proves structural self-authentication (the ID–provenance–profile digest/consistency binding, the schema/source/frame/profile/version restrictions, and the exact generated provenance shape — items 13–16: member sets, GUID/decimal spellings, fixed tokens), not derivation legitimacy.** Derivation legitimacy (extent facts, S, T/Q/M gates) is established once by the Domain adoption transaction and preserved by definition immutability; G1 documentation must state this boundary and must not claim more — a fabrication that re-mints the digest over altered content and reproduces every consistency and generated-shape field remains undetectable at read side.

Rationale (review R1 §6.3): geometry content forces a precision profile (`ReadMapSceneProjectionSourceUseCase.cs:92-96,132-133`), and profiles are installed only by Profile Adoption, which re-identifies the definition. A literal Branch A-only fingerprint test would fail-closed identity mapping for every geometry-bearing map — the exact population PRA-03 G2–G5 serve; the bare canonical default only ever backs empty scenes. The complete check lists, negative-test matrices (NA-01…NA-08, NB-01…NB-28, IB-01/IB-02), the read-boundary delivery semantics and verification conditions are normative in `docs/map-engine/PRA-03-G0-P2-CLOSURE-01.md` §2–§3 (incl. §3.5) and §6–§7 of this taskbook. Records created under the pre-amendment generation rule fail B7 by design and get no compatibility support (unreleased project, plan.md §2.3).

## 3. Product and architecture decisions

The following constraints are binding for this taskbook:

1. Core Domain remains the sole authority for formal geometry, topology, identity and edits.
2. Presentation owns disposable spatial indexes, query results, hit candidates and snap proposals.
3. The renderer consumes the same immutable SceneSnapshot contract; it does not query Domain, SQLite, AssetStore or files.
4. A spatial index is derived from one exact SceneSnapshot and cannot be reused across another snapshot unless a future explicit identity-safe cache design is separately reviewed. G0 must inspect the actual snapshot contract and bind to its authoritative content identity. If the contract exposes a distinct content-version member, use the exact identity/version tuple. If it exposes only one immutable SCID identity, bind to that exact SCID and document the absence of a separate content-version member; do not invent one. In particular, `SceneSnapshot.SnapshotVersion` is a publisher-lifecycle counter, not a content version: it MUST NOT be substituted as a second content-identity tuple member.
5. Query results carry the snapshot/content identity and viewport generation needed to reject stale interaction results.
6. Broad phase is conservative: it may return false positives but must not omit any true hit or visible item.
7. Narrow phase evaluates actual Point/Line/Polygon geometry. Bounds alone are never reported as an exact hit.
8. Interaction tolerance is expressed in Avalonia logical pixels, not persisted world units. Conversion must use the captured transform.
9. Snapping returns a typed proposal with candidate identity, target location, distance and reason/policy. It does not alter geometry, create shared topology or merge object identities.
10. Candidate ordering and tie-breaking are deterministic for the same snapshot, transform, pointer and policy.
11. Use small in-process lifecycle mechanisms only. No generalized scheduler, event bus, worker pool, distributed lock or multi-user concurrency.
12. Windows Debug and Release are the mandatory pre-V1.0 build/test gates. macOS remains deferred until after V1.0.
13. (V0.4) The dual-branch identity predicate creates no second adoption authority: it re-derives checks from the immutable record; Domain ownership of adoption semantics (`ProfileAdoptionValidator`, adoption transaction) is unchanged.

## 4. Scope

### Included

- Source audit of the integrated code and tests, with exact paths and line-level evidence.
- Coordinate-space type inventory and transform ownership.
- Projection adapter contract and explicit Local Cartesian behavior only where authoritative.
- Immutable snapshot-scoped spatial index.
- Broad-phase query by map-space bounds and viewport region.
- Conservative viewport culling integrated with the real SceneSnapshot renderer.
- Narrow-phase hit tests for the currently integrated Point, Line and Polygon scene items.
- Stable hit candidate ordering and logical-pixel tolerance behavior.
- Snap candidate/proposal generation for currently supported geometry primitives.
- Freshness checks against snapshot/content identity and viewport generation.
- Deterministic fixtures, correctness oracle tests, pixel-equivalence tests and representative performance measurements.
- Windows Debug/Release CI and independent technical review.

### Explicitly excluded

- Formal geometry editing, Domain commands, undo/redo or persistence changes.
- Creating or mutating topology, shared boundaries or object identity through snapping.
- Curve geometry is **explicitly deferred for PRA-03 V1**, even though Domain vocabulary includes `curve` / `cubic_bezier`. The current Scene projection path does not support curve content (G0 must re-verify the current projector and record exact evidence). PRA-03 therefore handles only the integrated Point, Line and Polygon SceneContentItem families. Do not flatten curves, approximate them as lines, or silently omit them from a claimed supported interaction path. Curve projection, conservative bounds, rendering, hit testing and snapping require a separately scoped and reviewed work package.
- Labels, text shaping, glyph placement, decorations or style editor.
- LOD, batching, tile/raster/terrain rendering and cache frameworks (PRA-04/PRA-05 or later).
- New database tables, schema migrations, serialized project-format changes.
- A general GIS/CRS catalogue or speculative external GIS framework.
- macOS implementation, CI, testing or acceptance before V1.0.

## 5. Sequential implementation gates

### G0 — Baseline source audit (required before implementation)

Re-fetch current master and record its exact SHA. Inspect:
- Presentation project structure and dependency direction;
- `SceneSnapshot`, `SceneContentItem`, all Point/Line/Polygon geometry accessors and bounds;
- `SceneSnapshot.SnapshotVersion` semantics; explicitly distinguish publisher-lifecycle counters from content identity/version;
- the `ScenePolygonRings` source comment and `MapSceneRenderer` fill rule; record the stale comment discrepancy and schedule a separate documentation-only correction before G3 implementation;
- `SpatialReferenceDefinition.CreateDefaultLocalCartesian` and `ValidateDefaultLocalCartesian`, including canonical id/fingerprint and dimension rules;
- `ViewportTransform`, `ViewportFrameInput`, `MapViewportBinding`, `MapViewportControl`; record exact camera support (pan + uniform zoom, axis-aligned in the current baseline; no non-uniform scale or rotation unless source has changed);
- `MapSceneRenderer` and its CPU pixel tests;
- Spatial Reference and precision-profile semantics, **including the Profile Adoption chain (V0.4: the admission predicate is dual-branch per §2.1)**;
- existing Domain geometry validators and ME-05/ME-06/ME-08 interaction contracts.

Deliver a gap matrix that distinguishes implemented behavior, contract-only behavior, obsolete recommendations and genuine missing capabilities. Do not infer missing behavior from old audit reports without checking current source.

**G0 completion record (V0.4):** G0 was executed against `master` @ `012f0b75e3a8dc5304c605ab1af733bcbbe61e49` (`docs/map-engine/PRA-03-G0-SOURCE-AUDIT-2026-12-04.md`) and independently reviewed (report `docs/map-engine/PRA-03-G0-INDEPENDENT-SOURCE-REVIEW-R1.md`, PR #92, verdict `APPROVED_WITH_FOLLOW_UP`). G0 verdict: **APPROVED_WITH_FOLLOW_UP**, with blocking findings R1-P2-01/R1-P2-02 (identity predicate) and non-blocking G0-P3-01/02/03. The documentation-only closure standard is `docs/map-engine/PRA-03-G0-P2-CLOSURE-01.md`; audit report §3.4/§6/§7 carry the audit-author amendments. **G1 remains NO-GO until the P2 closure is independently confirmed (§5 G1 predicate sub-gate).** G0-P3-01/02/03 keep their original non-blocking timing (comment-only change before G3; nested-ring fixtures in G3; lifecycle record before the G2 index choice).

### G1 — Coordinate pipeline and projection boundary

Define distinct, non-interchangeable coordinate types at compile time for:
- authoritative Domain coordinates with their declared Spatial Reference;
- map/presentation coordinates;
- viewport logical pixels;
- device pixels.

Requirements:
- Keep camera transform and projection transform separate.
- Reuse `ViewportTransform` for pan/zoom and inverse camera mapping.
- Define forward/inverse projection contracts, validity result, units and failure semantics.
- **G1 predicate sub-gate (V0.5, mandatory first — before any coordinate-type or adapter code):**
  0. **Specification-order gate (R4-P3-02, resolved in V0.5):** before authoring NB-13/NB-17 or implementing the predicate, preserve the corrected evaluation order in §2.1: B8 parse + schema MUST execute before B14 exact-member-set validation; B14 MUST execute before B9/B11/B12/B15–B17, because those field-level checks depend on members whose presence and uniqueness B14 establishes. NB-13 and NB-17 both assert B8 as the first failing check. NB-19/NB-20/NB-21 assert B14 as the first failing check; B14 runs before all field-level provenance checks. NB-01 asserts B7 only (B6 validates ID shape and passes). B13 predicate-input canonicality/ASCII remains before B7 digest computation. The matching CLOSURE-01 §3.2 order and §3.4 rows are normative; do not reintroduce the superseded V0.4 order.
  1. strengthen `ValidateDefaultLocalCartesian` to the Branch A checks of §2.1 (explicit `DefinitionVersion == 1`, canonical capabilities/provenance, canonical-factory fingerprint equivalence, Project/binding context) and add the negative tests NA-01…NA-08 plus positive controls (E6/E7/E5 semantics) of `PRA-03-G0-P2-CLOSURE-01.md` §2.3;
  2. amend the adoption generation rule to canonicalize-then-hash (`BuildCandidate` :427; CLOSURE-01 §3.5.1) and update adoption fixtures (pre-amendment records fail B7 by design; no dual-rule support);
  3. implement the dual-branch admission predicate (§2.1 Branch A/B, normative evaluation order, including the structural generation contract items 13–16) and add the negative tests NB-01…NB-28 plus the IB-01/IB-02 integration controls of CLOSURE-01 §3.4 (IB-01: genuine `AdoptMapSpatialReference` record through the real authoritative read chain accepted by the full B1–B17 order, as-received provenance text proven byte-identical to the raw SQLite column; IB-02: digest proven computed over persisted canonical bytes), proving mutual exclusion between branches and fail-closed behavior for non-matching definitions;
  4. all of the above must pass Windows Debug/Release CI and independent re-verification **before** the identity adapter consumes the predicate. This sub-gate is the closure vehicle for review findings R1-P2-01, R1-P2-02 and the R2 corrections; until its independent re-verification, G1 is not passed and G1 identity mapping remains blocked.
- Implement identity mapping only when the authoritative Spatial Reference satisfies the complete dual-branch canonical predicate in §2.1 (Branch A bare canonical default or Branch B machine-authentic Profile Adoption descendant), verified through the Domain rules, Local Cartesian, XY axis order, `world-unit`, and `WrapBehavior.None`. This adapter does not change `ProjectionDefinition.NotConfigured` and does not create a Configured identity. All other, custom/non-canonical or unresolved definitions fail closed.
- Preserve exact binary64 values through map-to-logical conversion; narrow only at the renderer/device boundary.
- Reject non-finite values, invalid domains and overflow deterministically.
- Round-trip tests must include large coordinates, small deltas, negative coordinates, viewport resize, non-unit render scaling and boundary values.

Gate: no consumer may implement its own projection math; all conversion paths use the single approved adapter.

### G2 — Snapshot-scoped broad-phase index and viewport culling

Build a derived index from immutable `SceneSnapshot` content:
- index entries reference stable SceneItem identity and use conservative `RenderBounds`;
- query order is deterministic and independent of hash/dictionary iteration;
- empty bounds and empty scenes are handled explicitly;
- index lifetime is tied to its source snapshot/content identity;
- no formal geometry or snapshot mutation is permitted.

Algorithm choice:
- First implement a simple deterministic baseline and measure representative datasets.
- Implement the deterministic linear scan as the G2 query implementation and correctness oracle. Measure 1k, 10k and 100k synthetic items plus authored dense-map fixtures.
- Do not add Sorted-X, BVH, R-tree or another spatial structure in G2. Reconsider an alternative only in a separately reviewed follow-up if measurements show the linear implementation misses a justified frame/query budget after build cost and memory are included.
- Avoid adding third-party packages unless measurements demonstrate a material benefit and the dependency is reviewed.

Viewport query:
- The current `ViewportTransform` has pan + uniform zoom and exposes no rotation input; do not add a synthetic rotation parameter or runtime rotation assertion. Derive the visible map-space region from the captured frame by inverse-transforming all four viewport corners (a conservative form that remains valid if rotation is added later);
- include render margins and conservative numeric expansion;
- return every item whose RenderBounds can affect the viewport;
- G2 query results use stable ItemId ordering; G5 must preserve the existing renderer layer/type draw ordering when it filters the traversal.

**G2 Gate:** rectangle and viewport candidate queries match an independent linear oracle, are deterministic and conservative (no false negatives), and are bound to the exact source snapshot. G2 does not change or invoke the production renderer. **G5 Gate:** production renderer integration preserves existing draw order and indexed output is pixel-identical to the uncullled reference renderer for identical frames.

### G3 — Narrow-phase hit testing

**Polygon fill truth:** hit testing MUST reproduce the renderer's actual fill rule, which is EvenOdd (`MapSceneRenderer` currently uses EvenOdd). Do not substitute a ring-index interpretation such as “ring 0 is shell and every later ring is a hole” when it differs from EvenOdd parity. Nested rings therefore alternate filled/unfilled regions by parity (including island–lake–land nesting). Boundary stroke distance is evaluated separately from fill containment. G0 must re-verify the renderer's current fill rule; if it changes, the hit-test contract and pixel/analytic fixtures must change in the same reviewed slice.

Implement geometry-specific screen-space tests for:
- Point: marker fill/stroke footprint and logical-pixel tolerance;
- Line: each segment, nearest point and stroke footprint;
- Polygon: fill containment with EvenOdd parity semantics (nested rings alternate filled/unfilled regions by parity) plus separately evaluated boundary stroke distance.

Requirements:
- use the captured immutable snapshot and camera transform;
- measure interaction tolerance in logical pixels;
- distinguish exact hit from near-hit candidate;
- define behavior on boundaries, vertices, holes, overlapping items and degenerate/near-degenerate segments;
- return stable typed results with source object/component identity and snapshot identity;
- use deterministic tie-break rules (distance, geometry priority/policy, stable item identity) and document the exact order.

Gate: compare narrow-phase results with independent analytic fixtures and a simple test oracle; no hit result may be based solely on AABB overlap.

### G4 — Snap proposals

Provide proposal-only snapping for currently supported geometry:
- nearest eligible Point position;
- nearest eligible Line segment point;
- Polygon vertices/boundaries only if the contract and user interaction policy explicitly admit them.

Each proposal includes candidate identity, snapped coordinate, logical-pixel distance, snap kind and policy/version. If no candidate falls within tolerance, return no proposal.

Do not:
- alter source geometry;
- create topology;
- merge objects or components;
- persist a preview;
- bypass Application/Domain validation.

Gate: deterministic candidate selection under ties and overlap; stale proposals are rejected after snapshot or viewport generation changes.

### G5 — Renderer and viewport integration

Integrate broad-phase culling into the real renderer only after G2 correctness:
- keep one captured SceneSnapshot per frame;
- keep frame inputs immutable;
- culling must not change draw order or style semantics;
- do not create one Avalonia control per map item;
- no database, Domain or file access in draw callbacks;
- preserve existing Demo fixture as an isolated diagnostic path.

Gate: CPU pixel output of indexed and uncullled reference paths is identical across boundary/overlap fixtures; empty viewport and extreme camera cases are safe.

## 6. Required test matrix

| Area | Required evidence |
|---|---|
| Identity predicate — Branch A | strengthened `ValidateDefaultLocalCartesian`: negative NA-01…NA-08 (version, capabilities, provenance, combined, broken self-fingerprint, project mismatch, map mismatch, frame deviations) each asserting the tripped check; positive canonical/timestamp-variance/whitespace-variant controls |
| Identity predicate — Branch B | dual-branch predicate, normative order: negative NB-01…NB-28 (including token-kind and invalid decimalPlaces lexical/range cases), each asserting the first failing check; positive genuine one-hop/two-hop controls; mutual exclusion vs Branch A; fail-closed for non-matching definitions |
| JSON token-kind and lexical contract (F-1) | NB-28 parameterized substitutions: every string-valued provenance member changed to JSON Number rejects at its owning check; nested object replaced with array/scalar rejects at B14; `decimalPlaces: "28"`, `28.0`, `2.8e1`, negative values including `-0`, and Int32-overflow forms reject at B12; genuine string tokens and numeric `decimalPlaces: 28` remain accepted. The `28.0`/`2.8e1` lexical sub-fixtures are predicate-level constructed-record fixtures (see the evaluation-surface note below the matrix) |
| Provenance structural generation contract (R3-P2-01; F-1) | exact JSON Object/member sets; canonical D-form revision GUID String; canonical decimal String tokens; fixed generation String tokens; `decimalPlaces` canonical JSON Number — NB-19…NB-28; genuine one-hop/two-hop controls |
| Digest byte-transparency for genuine records (R2-P2-01) | IB-01: genuine `AdoptMapSpatialReference` record read through the real authoritative chain accepted by Branch B; as-received provenance text byte-identical to the raw SQLite `provenance_json` column. IB-02: `SHA256(UTF8(raw))[..16]` equals the ID digest and `FieldManifestCanonicalizer.Canonicalize(raw) == raw` on the same fixture. JCS-equivalent storage-form differences are normalize-and-admit at the read boundary (P3-02, CLOSURE-01 §3.5.1) and are not claimed to fail closed |
| `NotConfigured` semantics | unchanged behavior; no synthesized `Configured` identity; explicit fail-closed diagnostics |
| Coordinate spaces | compile-time separation; forward/inverse round trip; invalid projection fail-closed |
| Numeric safety | NaN/infinity/overflow; very large and very small coordinates; exact edge boundaries |
| Bounds | empty, point-sized, touching, containment, expanded render margins |
| Index correctness | deterministic build/query; indexed results vs linear oracle; no false negatives |
| Viewport culling | camera pan/zoom/resize/DPI; viewport edge and antialiasing margin cases |
| Hit testing | Point/Line/Polygon, holes, vertices, overlapping geometry, logical-pixel tolerance at several zooms |
| Snapping | nearest point/segment, tie-break, tolerance boundary, no-candidate, stale snapshot |
| G2 identity/freshness | exact source-snapshot reference + ContentIdentity binding; same-SCID/different-reference rejection; SnapshotVersion excluded from content identity |
| G2 lifecycle | immutable index is snapshot-scoped; no asynchronous build/cancellation lifecycle in G2 |
| G5 freshness | captured frame uses its exact snapshot; interaction-result generation rules remain owned by G3/G4 where applicable |
| G5 rendering | production renderer integration, unchanged draw order, indexed vs uncullled pixel equivalence |
| Performance | index build/query/memory at 1k/10k/100k plus authored dense fixture; record hardware/runtime/configuration |

Tests must use deterministic gates and fixtures; do not use timing sleeps. Performance tests are measurements, not brittle pass/fail microbenchmarks unless a stable budget is justified by evidence.

**Predicate-level fixture evaluation surface (P3-02; binding on NB test authoring):** NB-02 (non-canonical provenance text), NB-28's `28.0`/`2.8e1` lexical sub-fixtures, NB-16's profile↔provenance consistency sub-fixtures, and every NB fixture whose provenance content differs from the genuine document are **predicate-level constructed-record fixtures**: the test hands the constructed text or record directly to the admission predicate. Through the real authoritative read chain, JCS-equivalent storage-form differences are normalized before delivery and content-changing rows are rejected at the read boundary by the fingerprint check — such rows never reach the Branch B checks as tampered text. Only IB-01/IB-02 exercise real SQLite persistence and the authoritative read chain (byte-identity proofs for genuine records); hand-built fixtures MUST NOT be described as having passed that chain. NB-16 covers all seven B12 clauses — including profile `RoundingMode` ≠ ToEven, provenance `derivation.roundingMode` ≠ `"ToEven"`, and the three T/Q/S profile↔provenance mismatches — each attributed to B12 as the first failing check.

## 7. Risks and decision gates

- **Projection overreach:** current data is Local Cartesian. Keep a narrow adapter and avoid fake geodetic support.
- **Identity predicate over-claim (V0.4):** Branch B establishes structural self-authentication only, not derivation legitimacy; do not present the predicate as re-validating adoption inputs, and do not create a second adoption authority. The exact generated provenance shape (items 13–16: member sets, GUID/decimal spellings, fixed tokens) is part of the binding — omitting it recreates the R3-P2-01 gap (extra/altered provenance members passing as "generated shape").
- **Digest representation drift (V0.4 R2 revision):** generation must hash exactly the text persistence stores (`FieldManifestCanonicalizer.Canonicalize` first, then hash); verification must hash as-delivered text only after the predicate-input canonicality check passes. Hashing any other representation (pre-canonicalization text, re-canonicalized delivery, separate fetch) rejects genuine records or silently weakens the binding; IB-01/IB-02 exist to catch it. (P3-02) Conversely, the read boundary's normalization must not be presented as a storage-integrity control: JCS-equivalent storage-form differences are normalized and admitted by design; only content-changing tampering is rejected at the boundary.
- **Single-branch regression (V0.4):** any reintroduction of a canonical-fingerprint-only admission test silently breaks every geometry-bearing map; the mutual-exclusion and NB negative tests exist to catch it.
- **Index premature optimization:** G2 ships the linear query implementation. Alternative structures are not admitted without measured evidence and a separately reviewed scope change.
- **Render/hit bound mismatch:** use RenderBounds for broad phase and exact geometry/style footprints for narrow phase.
- **Coordinate precision loss:** preserve binary64 until device conversion; test large-coordinate/small-delta cases.
- **Stale interaction:** bind results to exact snapshot/content identity and viewport generation.
- **False topology assumptions:** snap is only a proposal; Core Domain remains authority.
- **Overlapping geometry ambiguity:** define stable ranking and explainable hit results.

## 8. Required delivery report

- Baseline SHA and final HEAD SHA.
- Branch and PR.
- Source-audit evidence and updated gap matrix.
- Coordinate/projection decisions and supported semantics.
- Dual-branch predicate implementation and test evidence (G1 predicate sub-gate closure record).
- Index algorithm, benchmark data and correctness oracle results.
- Hit-test and snap proposal semantics.
- Files changed and dependency direction.
- Exact Windows Debug/Release commands and results.
- Exact-head GitHub CI run.
- Independent review report and finding closure (including separate confirmation of R1-P2-01 and R1-P2-02).
- Explicit deferred capabilities and deviations.

## 9. Admission and implementation rule

This taskbook is accepted for implementation planning after the independent R2 review, subject to the mandatory fresh G0 gate. Do not begin production implementation, create schema changes, or expand scope until:
1. G0 source audit is complete against the latest master and its report is reviewed/accepted;
2. the final taskbook is integrated into master;
3. algorithm and projection decisions are grounded in current source and representative fixtures.

The work package must then execute serially: G1 → G2 → G3 → G4 → G5, with review/verification gates between stages. Do not parallelize work packages. **G1 additionally requires the §5 predicate sub-gate (R1-P2-01/R1-P2-02 closure) and its independent re-verification before G1 is passed.**

### Independent review follow-up closure (V0.3)

The independent V0.1 review returned `APPROVED_WITH_FOLLOW_UP` with no P0/P1 and three P2 findings plus five P3 findings. V0.2 dispositions:

- **F1 / P2 — curves:** explicitly deferred from PRA-03 V1 because Domain vocabulary support is not equivalent to Scene projection/render support. Current Scene projector rejection must be reconfirmed in G0; no curve flattening or false claim of support.
- **F2 / P2 — identity mapping:** replaced the ambiguous “source semantics permit it” language with one machine-checkable authoritative-reference predicate in §2.1 and G1. `NotConfigured` remains unchanged and no fake `Configured` identity is minted. *(V0.4: the single machine-checkable predicate is superseded by the dual-branch predicate of §2.1; F2's invariants — no fake `Configured` identity, fail-closed otherwise — are unchanged.)*
- **F3 / P2 — polygon fill:** hit-test fill semantics are bound to the renderer's EvenOdd rule; nested-ring fixtures are mandatory.
- **F4 / P3 — snapshot key:** closed by R2. V0.3 clarifies that `SnapshotVersion` is a publisher-lifecycle counter, not content version; G0 must use exact SCID/content identity and only a real content-version member if the contract exposes one.
- **F5 / P3 — camera rotation:** closed by R2. G0 must record the actual capability precisely: current baseline is pan + uniform zoom, axis-aligned, with no non-uniform scale or rotation; future rotation requires all inverse viewport corners.
- **F6 / P3 — index build context:** build from an immutable captured snapshot on the existing in-process lifecycle; no new worker infrastructure. G0 must identify the actual calling/thread-affinity boundary and document it.
- **F7 / P3 — contract references:** G0 must cite exact ME-05, ME-06 and ME-08 document paths/revisions and distinguish normative requirements from recommendations.
- **F8 / P3 — compile-time boundary wording:** closed by R2. G1 now requires distinct, compile-time non-interchangeable coordinate types, aligned with plan.md; no weaker alternative is admitted.

### R2 follow-up findings N1–N5 disposition

- **N1 / P3 — snapshot version naming:** closed in §§3.4/G0. `SnapshotVersion` is explicitly a publisher-lifecycle counter and MUST NOT be used as content version. The exact SCID/content identity is authoritative; no synthetic second version is permitted.
- **N2 / P3 — polygon terminology:** closed in G3. The implementation bullet now states EvenOdd parity explicitly; ring-index shell/hole interpretation is forbidden when it differs from renderer behavior.
- **N3 / P3 — stale `ScenePolygonRings` comment:** G0 MUST record the exact source comment and renderer fill-rule evidence, then correct the stale source documentation in a separate documentation-only reviewed change before G3 implementation. This is a comment/documentation correction only; no geometry behavior change is authorized by this disposition.
- **N4 / P3 — canonical built-in identity predicate:** closed in §§2.1/G1. Admission is tied to the Domain canonical 2D Local Cartesian default creation/validation rule, including canonical map-bound identity and Dimension=2, not merely four matching semantic values. *(V0.4: extended by the G0 independent review into the dual-branch form — N4's "not merely four matching semantic values" invariant is preserved and strengthened in both branches.)*
- **N5 / P3 — camera capability wording:** closed in G2. G0 records the current exact capability as pan + uniform zoom, axis-aligned, without non-uniform scale or rotation.

R2 report editorial erratum: the report's overview says "Four new P3-level ... (N1–N4)" but the detailed findings and verdict contain five findings (N1–N5). This is a count/label typo only; the five detailed findings are all dispositioned above and the R2 verdict is unchanged. The report itself is retained unchanged to preserve reviewer-authored evidence.

### G0 independent source review R1 findings disposition (V0.4)

The G0 audit and its independent review R1 (`APPROVED_WITH_FOLLOW_UP`, PR #92) returned two blocking P2 findings against the identity predicate and two non-blocking P3 findings. Dispositions, executed by the documentation-only task `PRA-03-G0-P2-CLOSURE-01`:

- **R1-P2-01 / P2 — G0-P2-01 confirmed: canonical-default validation incomplete (E1–E5).** Disposition: §2.1 Branch A defines the strengthened validation (explicit `DefinitionVersion == 1`, canonical capabilities/provenance, canonical-factory fingerprint equivalence, Project/binding context, retained self-fingerprint integrity); the explicit distinction between fingerprint self-integrity and canonical-default identity is normative; negative tests NA-01…NA-08 plus positive controls are mandatory (§6). Implementation is the G1 predicate sub-gate. **Not closed by this taskbook — requires implementation and independent confirmation.**
- **R1-P2-02 / P2 — audit §3.4 recommended predicate single-branch; Profile Adoption chain makes it fail-closed for geometry-bearing maps.** Disposition (revised 2026-12-05): §2.1/G1 amended to the dual-branch predicate (Branch A or Branch B machine-authentic adoption descendant; Branch B = B1–B9 plus the R2 additions persisted-canonicality B13 (item 10), identity pair B11 (item 11) and generation-rule consistency B12 (item 12), and the R3 additions structural generation contract B14–B17 (items 13–16); normative evaluation order; `NotConfigured` untouched, no synthesized `Configured`); boundary statement (structural authenticity, not derivation legitimacy) is normative; negative tests NB-01…NB-28 plus IB-01/IB-02 integration controls are mandatory (§6). Implementation is the G1 predicate sub-gate. **Not closed by this taskbook — requires implementation and independent confirmation.**
- **R1-P3-01 / P3 — helper takes no ProjectId:** absorbed into Branch A item 1 / Branch B item 1.
- **R1-P3-02 / P3 — audit omitted precision-gate citations:** covered by the audit report §3.4 amendment (audit-author follow-up), which cites the gate lines explicitly.
- G0-P3-01/02/03 (comment correction, nested-ring fixtures, index lifecycle record): confirmed non-blocking; original timing preserved (before G3 / in G3 / before the G2 index choice).

### R2 technical audit disposition (2026-12-05, PR #94 `56da3875` audit note)

The R2 technical audit returned two P2 specification gaps and one P3 consistency finding; this revision disposes of them documentation-only:

- **R2-P2-01 / P2 — Branch B cannot obtain raw persisted provenance bytes through the documented read path.** Source re-verification proved the deeper write-side fact: the digest is minted over the pre-canonicalization `BuildProvenance` text (`ProfileAdoptionValidator.cs:426-428`) while persistence stores the RFC 8785 canonicalized text (`SqliteCoreDomainDatabase.SpatialReferences.cs:201,316`) — the digest input is not persisted anywhere, so no read-path fix alone suffices. Disposition: §2.1 item 7 rewritten to the amended **canonicalize-then-hash** generation rule (digest input ≡ persisted bytes ≡ read-delivered text, via the fixed-point identity, proven by IB-01/IB-02); new item 10 persisted-canonicality/ASCII check (fail closed before hashing); full data flow, fail-closed enumeration and rejected alternatives in CLOSURE-01 §3.5. Implementation is the G1 predicate sub-gate. **Not closed by this taskbook — requires implementation and independent confirmation.**
- **R2-P2-02 / P2 — Branch B does not verify the adoption-generated profile identity/version pair.** Disposition: §2.1 items 11–12 (exact `ProfileId`/`Version == DefinitionVersion` pair; generation-rule consistency group), negative tests NB-14…NB-18, boundary statement extended. Implementation is the G1 predicate sub-gate. **Not closed by this taskbook — requires implementation and independent confirmation.**
- **R2-P3-01 / P3 — stale PR lifecycle statements; competing draft unacknowledged.** Disposition: all documents corrected to the GitHub-verified timeline — PR #91 CLOSED unmerged 2026-12-04T13:05:50Z (before PR #94 creation 13:11:20Z); PR #93 (`pra-03-g0-p2-closure-01` @ `1398c459`) is CLOSED unmerged as superseded; it was a competing non-identical closure draft sharing both R2-P2 gaps. PR #94 is the sole normative closure-specification integration; **#93 is not an integration candidate** (CLOSURE-01 §6.2a). PR #91's branch-tip addendum commits (`ce2df170`/`35d24e6f`/`bdc89f85`) are unintegrated and superseded. Reviewer-authored evidence (R1 report, R2 audit note) is untouched.

Gate (unchanged): **G0 = APPROVED_WITH_FOLLOW_UP; R1-P2-01 OPEN; R1-P2-02 OPEN; R2-P2-01/R2-P2-02/R3-P2-01 dispositioned at spec level, OPEN pending implementation; G1 Identity Mapping = NO-GO** until a fresh independent review, at an exact reviewed HEAD, confirms the P2 spec gaps closed on the implemented predicate sub-gate. This revision authorizes no production implementation.

### R3 technical audit disposition (2026-12-05, PR #94 `06f01de` audit note)

The R3 technical audit accepted the R2 corrections as materially improving the specification and returned one further P2 finding; this revision disposes of it documentation-only:

- **R3-P2-01 / P2 — Branch B provenance shape not fully constrained (incomplete validation of the `BuildProvenance` structure).** The audit showed B8 pins only parse + `schema` (an extra root/nested member passes), B9 omits the canonical `source.extentRevisionId` form, and no check covers `source.s.source`, `derivation.ruleId`, the five `gateM` constants, or the canonical extent/`gateM.m` decimal text — so a record carrying additional or altered members that `BuildProvenance` never emits could pass while §2.1 claimed the exact generated shape. Disposition: §2.1 Branch B adds items 13–16 (exact member sets at every level — the read-side mirror of the generation-side `RequireObject` `ProfileAdoptionValidator.cs:624-654`; canonical D-form revision GUID per `RequireGuid` `:678-687`; canonical exact-decimal extent/`gateM.m` text per `RequireDecimal` `:689-712`; fixed generation tokens, constants at `:132-139`), the normative evaluation order is extended (items 13–16 evaluate between 9 and 10), the boundary statement is extended (generated-shape consistency and structural self-authentication, not legitimacy re-derivation), and negative tests NB-19…NB-27 are mandatory (§6) with the genuine one-hop/two-hop positive controls retained. Implementation is the G1 predicate sub-gate. **Not closed by this taskbook — requires implementation and independent confirmation.**

The audit report's §3.4/§6/§7 carry the audit-author amendment blocks (revised 2026-12-05 for the R2 corrections and the R3 extension); the R1 review report and the R2/R3 audit notes are reviewer-authored evidence and are untouched. Per-finding independent verification conditions — now including R2-P2-01/R2-P2-02/R2-P3-01/R3-P2-01 — are normative in `docs/map-engine/PRA-03-G0-P2-CLOSURE-01.md` §7. **Until all P2 findings are independently confirmed closed on the implemented predicate sub-gate: G0 = APPROVED_WITH_FOLLOW_UP; R1-P2-01/R1-P2-02 OPEN; G1 = NO-GO.** This historical V0.4 revision (superseded by V0.5) was documentation-only and authorized no production implementation.

Execute serially: G1 → G2 → G3 → G4 → G5, with review/verification gates between stages. G0 remains recorded as complete per §5 G0 completion record.

### V0.5 independent-review follow-up (F-1/F-2/F-3; 2026-12-05)

The fresh-clone independent review report `docs/map-engine/PRA-03-G1-V0.5-INDEPENDENT-REVIEW.md` was integrated by PR #97 (Squash merge `13670103c75ed570c040f0f7899bc16d0608c8ad`). Its verdict was `APPROVED_WITH_FOLLOW_UP`: no new P0/P1/P2; F-1/F-2/F-3 are P3 follow-ups. This revision closes those documentation gaps before any NB fixture authoring:

- **F-1 — token-kind mirror:** items 8–16 now explicitly pin JSON token kinds and, for `decimalPlaces`, canonical raw-number spelling and Int32 range. All string-valued provenance members are JSON String; `decimalPlaces` alone is JSON Number with canonical nonnegative base-10 integer spelling; root/source/extent/s/derivation/gateM are JSON Object. No string/number coercion is allowed. NB-28 adds parameterized wrong-token-kind cases for each string member, `"decimalPlaces":"28"` rejection, invalid numeric lexical/range cases, and positive controls for numeric `decimalPlaces: 28`.
- **F-2 — stale normative pointers:** CLOSURE-01 operative pointers now reference V0.5; remaining historical V0.4 references explicitly say V0.4 is superseded. The V0.4 file itself is not modified.
- **F-3 — PR lifecycle:** PR #93 is recorded as CLOSED unmerged and superseded, not OPEN/Draft.
- **INFO-1/2/3/5:** NB-09 pins canonical exact-shape provenance; NB-19 rationale no longer depends on B13 ordering; fail-closed enumeration follows normative order; the historical note correctly says B11 is profile-only and B12 reads provenance.
- INFO-4 reviewer-authored historical evidence is unchanged. INFO-6 is recorded in plan.md §10.55 with exact-head CI run 47476819134 for the reviewed V0.5 HEAD.

The normative Branch B evaluation order is unchanged. NB-28 asserts the first failing existing check for each token substitution; no new predicate stage is introduced. **All five P2 findings remain OPEN and G1 remains NO-GO.** This document remains a taskbook/specification only; it does not authorize production implementation.

### Token-follow-up P3 closure (P3-01/P3-02; 2026-12-05)

The independent fresh-clone review of PR #98 at exact HEAD `fb9fb611` (report `docs/map-engine/PRA-03-V0.5-TOKEN-FOLLOWUP-INDEPENDENT-REVIEW.md`, Draft PR #99) returned `APPROVED_WITH_FOLLOW_UP` with no new P0/P1/P2 and two P3 findings; this revision disposes of both, documentation-only:

- **P3-01 — B12 lost its profile-side clauses (F-1 rewrite regression).** Item 12 is rewritten self-contained with all seven profile↔provenance clauses restored: profile `NumericRepresentation == "decimal-fixed/{N}"`; `derivation.numericRepresentation` String ordinal-equal; **profile `RoundingMode == ToEven`**; `derivation.roundingMode` String ordinal-equal `"ToEven"`; and the three `ExactDecimalText.Format` bindings of the profile's T/Q/S to `derivation.t` / `derivation.maximumAbsoluteQuantizationError` / `source.s.value`. The dangling reference to "the existing ordinal profile/provenance comparisons" (deleted by the F-1 rewrite) is removed. Token-kind, decimalPlaces lexical and Int32-range requirements are unchanged. Semantics identical to CLOSURE-01 §3.2 B12; NB-16 (CLOSURE-01 §3.4) is expanded to one sub-fixture per clause, first failing check B12.
- **P3-02 — read-boundary vs predicate-boundary evaluation surfaces (product-owner decision: option A).** The authoritative read chain keeps its normalization behavior unchanged; the read boundary is not required to expose raw SQLite TEXT bytes; no production code change. Item 7 is retitled "digest binding over as-delivered provenance text" (byte-transparency scoped to genuine records; JCS-equivalent storage-form differences normalized and admitted); item 10 is retitled "predicate-input canonicality and encoding integrity" (predicate-input invariants — never a claim over raw SQLite stored bytes; still before item 7). NB-02 and NB-28's `28.0`/`2.8e1` sub-fixtures are pinned as predicate-level constructed-record fixtures (§6 evaluation-surface note); the JSON String `"28"` vs Number `28` token-kind distinction is retained at the predicate boundary. The review probe's evidence boundary (direct `SpatialReferenceRules.Validate` call, no real SQLite) is recorded in CLOSURE-01 §3.5.1 and must not be described as a SQLite integration test; IB-01/IB-02's real-SQLite integration requirements are retained unchanged.

The normative Branch B evaluation order is unchanged by this closure. **All five P2 findings remain OPEN; G0 = `APPROVED_WITH_FOLLOW_UP`; G1 = NO-GO.** This revision authorizes no production implementation.


### R4 independent review disposition and G1 predicate sub-gate preparation (V0.5)

Independent review R4 (`PRA-03-G0-R4`, reviewed PR #94 at exact HEAD `9034031ed3b18da1d3008b00e7ac3be0e4ae980e`) returned `APPROVED_WITH_FOLLOW_UP`: no new P0/P1/P2, four P3 and three INFO. Report commit `14b7c5d378bdcd693fef41dfb4f9f7809bc45223` is in Draft PR #95 pending report integration. PR #94 is integrated at `2e044024d4a73e773c3bba1d538775ba9a53071d`; PR #93 is closed unmerged as superseded. The R4 reviewer disclosed that E1–E8 were logically re-derived rather than re-executed and that no build/test cycle was run for the docs-only review.

**R4-P3-02 disposition (mandatory test-authoring constraint; final order includes V5-P3-02):** V0.4 (superseded by V0.5) placed B11/B12 before B8; B12 reads parsed provenance, while B11 reads only the profile record. V0.5 first moved B8 parse + schema ahead of provenance-dependent checks. The subsequent V5-P3-02 correction inserts B14 exact-member-set validation immediately after B8 and before B9/B11/B12/B15–B17, so missing/duplicate/unknown members are rejected before field-level dereferences. The final normative order in §2.1 and CLOSURE-01 §3.2 is B1 → B2 → B3 → B4 → B5 → B6 → B8 → B14 → B9 → B11 → B12 → B15 → B16 → B17 → B13 → B7 → B10. NB-13/NB-17 assert B8; NB-19/NB-20/NB-21 assert B14; NB-01 asserts B7 only (B6 passes). B13 canonicality/ASCII remains before B7 digest. Test authors MUST use this final order exactly.

R4-P3-01, R4-P3-04a and R4-P3-04b are corrected in the normative specification and execution ledger: the live read-path citation is `:283`, the Create call is `:201`, and the PR #93 audit-addendum delta is `+49/-0`. R4-INFO-01…03 remain informational only.

**G1 predicate sub-gate execution order (no production work starts until the taskbook is independently accepted):**
1. Re-fetch master and record the exact implementation baseline; confirm the accepted V0.5 taskbook and CLOSURE-01 order.
2. Implement Branch A's complete canonical-default validator and explicit Project/Map binding; add NA-01…NA-08 plus genuine positive controls.
3. Change the single Profile Adoption digest minting rule to canonicalize-then-hash; update genuine adoption fixtures and prove digest input equals persisted canonical bytes.
4. Implement the dual-branch Branch A/Branch B predicate, preserving `ProjectionDefinition.NotConfigured`; enforce B1–B17 in the exact normative order and B10 fail-closed behavior.
5. Add NB-01…NB-28 with per-fixture first-failing-check assertions; add IB-01/IB-02 using genuine one-hop/two-hop Profile Adoption through the real SQLite persistence and authoritative read chain, including raw-column byte identity.
6. Run focused tests, then full Windows Debug and Release suites; capture exact commands, counts and exact-head CI.
7. Obtain a fresh independent review of the exact implementation/test HEAD. The reviewer must close R1-P2-01, R1-P2-02, R2-P2-01, R2-P2-02 and R3-P2-01 separately, with no inherited/self-review closure.
8. Only after all five findings are independently closed may the identity adapter consume the predicate and G1 proceed to its next reviewed stage.

**Current gate:** G0 = `APPROVED_WITH_FOLLOW_UP`; all five P2 findings remain OPEN pending implementation and independent re-verification; **G1 = NO-GO**. This V0.5 taskbook is a documentation/specification artifact only and authorizes no production implementation.

### Product-owner authorization — G1 predicate sub-gate commencement (2026-12-06)

The product owner has explicitly authorized commencement of the G1 predicate sub-gate after integration of the V0.5 specification and the final independent fresh-clone review.

This authorization is limited to the ordered work in §5 G1 predicate sub-gate and §6:
- Refresh and record the exact current-master baseline and re-verify source facts.
- Implement Branch A's strengthened canonical-default validator, Project/Map binding checks, NA-01…NA-08 and genuine positive controls.
- Change the single Profile Adoption digest generation rule to canonicalize-then-hash and update genuine adoption fixtures.
- Implement the dual-branch Branch A/Branch B predicate in the exact B1–B17 order, preserving `ProjectionDefinition.NotConfigured` and B10 fail-closed behavior.
- Implement NB-01…NB-28 with first-failing-check assertions, and IB-01/IB-02 using genuine one-hop/two-hop adoption through real SQLite persistence and the authoritative read chain.
- Run focused tests and full Windows Debug/Release CI, then request a fresh independent review of the exact implementation/test HEAD.

This is authorization to begin the sub-gate, **not** a finding-closure decision. R1-P2-01, R1-P2-02, R2-P2-01, R2-P2-02 and R3-P2-01 all remain OPEN; G0 remains `APPROVED_WITH_FOLLOW_UP`; G1 remains **NO-GO** until all five findings are independently re-verified as closed. The identity adapter must not consume the predicate before that gate passes. No G2–G5 work, schema/persistence redesign, macOS expansion, or generalized concurrency work is authorized here.


### G1 predicate implementation progress — PR #102 (2026-12-06)

Implementation is underway on `feat/pra-03-g1-predicate-subgate`, based on integrated master `02574fd5bf176fc25eb8ac5b1b09917726decf91`. Draft PR #102 currently targets HEAD `30b4aa820ef382debfcf6aece99399bd78b3aea0`.

Current code slice includes Branch A A1–A10, canonicalize-then-hash Profile Adoption identity generation, the dual-branch predicate with normative B1–B17 order, NA-01…NA-08, NB-01…NB-28 first-failure fixtures, genuine one-hop/two-hop Branch B controls, and real SQLite/authoritative-read integration checks for IB-01/IB-02. The authoritative scene-source read invokes the predicate only after resolving the definition from the Map's stored binding. `ProjectionDefinition.NotConfigured` remains unchanged; no identity adapter or synthesized Configured identity has been introduced.

Exact-head Windows Debug/Release CI run `47558165722` is still in progress at this entry; no CI success is claimed here. PR #102 remains Draft/unmerged and has not received a new independent fresh-clone review.

**Gate remains unchanged:** all five P2 findings remain OPEN, G0 remains `APPROVED_WITH_FOLLOW_UP`, G1 remains **NO-GO**, and the identity adapter remains blocked. This progress entry records implementation status only; it is not a closure or approval decision.


### Exact-head Windows CI result for implementation HEAD (2026-12-06)

Implementation/test HEAD `30b4aa820ef382debfcf6aece99399bd78b3aea0` passed exact-head Windows Debug and Release CI, workflow run `47558165722`:

- Debug: `dotnet restore WorldView.sln`; `dotnet build WorldView.sln --configuration Debug --no-restore`; `dotnet test WorldView.sln --configuration Debug --no-build --no-restore -- --show-slowest-tests 20`; 1,743 passed, 0 failed, 0 skipped.
- Release: corresponding commands with `--configuration Release`; 1,739 passed, 0 failed, 0 skipped.

This evidence applies to exact HEAD `30b4aa820ef382debfcf6aece99399bd78b3aea0`. The subsequent documentation-only progress update moved PR #102 to `6e072ab3280e0ce34acddf8c1690406eea167239`; exact-head CI run `47558460042` is pending at this entry. No result is transferred across HEADs.

The five P2 findings remain OPEN and G1 remains NO-GO. A fresh independent review of the final implementation/test HEAD is still mandatory before the identity adapter may consume the predicate.


### Final implementation/test HEAD exact-head CI (2026-12-06)

Final implementation/test HEAD `e9c6262a87fabf9d274739bac365fb9cd5b27474` passed Windows Debug and Release, exact workflow run `47559359777`:

| Configuration | Build | Test result |
|---|---|---|
| Debug | PASS | 1,751 passed; 0 failed; 0 skipped |
| Release | PASS | 1,747 passed; 0 failed; 0 skipped |

The workflow uses `dotnet restore WorldView.sln`, `dotnet build WorldView.sln --configuration Debug|Release --no-restore`, and `dotnet test WorldView.sln --configuration Debug|Release --no-build --no-restore -- --show-slowest-tests 20`.

The obsolete two-argument `ValidateDefaultLocalCartesian(definition, mapId)` overload has been removed rather than retained as a compatibility path that infers ProjectId from the definition. All callers now supply explicit ProjectId + MapId or an authoritative MapRecord; the fake map writer was updated to pass explicit ProjectId.

**Independent review remains mandatory.** PR #102 is marked Ready for review and remains unmerged; the five P2 findings remain OPEN; G1 remains NO-GO; no identity adapter may consume the predicate until a fresh independent reviewer has separately verified R1-P2-01, R1-P2-02, R2-P2-01, R2-P2-02 and R3-P2-01.


### G1 review-repair FIX1 — review PR #105 findings closed in code — 2026-12-06

The independent fresh-clone review of PR #102 at fixed HEAD `e747837b` (report `docs/map-engine/PRA-03-G1-IMPLEMENTATION-INDEPENDENT-REVIEW.md`, Draft PR #105) returned **CHANGES_REQUIRED**: R1-P2-02 FAIL (no B10 fail-closed catch-all, no direct branch-exclusivity assertion) and R3-P2-01 FAIL (B16 not total — empty/whitespace decimal Strings escaped as `ArgumentException`), both traced to the single defect F-1, with F-4/F-5 informational follow-ups.

Repair commit `e9bd07c347526476b9ee8b9c476a5c1348dae52d` (same branch/PR, base unchanged `02574fd5`):

- B16 is total: `IsCanonicalDecimalString` catches the full `ExactDecimalText.Parse` contract (`FormatException` + `ArgumentException` for empty/all-whitespace text); every unparseable or non-canonical decimal String returns `Reject("B16", …)`.
- B10 is implemented as the normative final fail-closed catch-all: any unexpected exception in the dual-branch evaluation becomes a deterministic `Reject("B10", …)` (exception type full name only); the filter excludes `OutOfMemoryException`/`StackOverflowException`/`AccessViolationException`; specific B1–B17 rejections are returns and are never overridden; the normative order is unchanged.
- Genuine B10 fixtures use a minimal internal test seam (internal `Evaluate` overload with an optional `branchBFault` action — no public API, no production-configurable switch), including a fatal-exception pass-through case; direct branch-exclusivity assertions cover both directions (Branch A record rejected by `EvaluateBranchB` at B2; Branch B record throws from `ValidateDefaultLocalCartesian`).
- IB-01 now directly asserts the authoritative service read (`SpatialReferenceService.FindDefinition`) is byte-identical to the raw persisted `provenance_json` TEXT column (F-4).
- F-5 cleanups: `FindCheck` dead code removed, duplicate `<summary>` merged, NB-28 null/object substitutions added; new B16 fixtures cover empty/whitespace/illegal/exponent decimal Strings.

Evidence: Domain focused 198 passed (+16); full Windows Debug 1,767 / Release 1,763, 0 failed, 0 skipped; exact-head CI run `47602787056` at `e9bd07c3` (dispatched via `workflow_dispatch --ref` because the `pull_request` synchronize event did not fire for this push).

**PR #102 is marked READY FOR INDEPENDENT REVIEW.** The prior PASS results at `e747837b` do not transfer across SHAs; a fresh independent fresh-clone review of `e9bd07c3` must re-close each of the five P2 findings separately. All five findings remain OPEN; G0 remains `APPROVED_WITH_FOLLOW_UP`; **G1 remains NO-GO**; the identity adapter remains blocked; G2–G5 remain unstarted.


### Product-owner acceptance — G1 Predicate Sub-gate FIX1 independent review (2026-12-06)

Reviewer report: `docs/map-engine/PRA-03-G1-FIX1-INDEPENDENT-REVIEW.md` (originally delivered by Draft PR #106; preserved byte-for-byte in the review-acceptance documentation change).

Exact reviewed implementation: PR #102 @ `9f930e25cb06e9c6aa6c8627f9a893aae09e88a9`; base `02574fd5bf176fc25eb8ac5b1b09917726decf91`; repair commit `e9bd07c347526476b9ee8b9c476a5c1348dae52d`.

The product owner accepts the independent report's **APPROVED** recommendation. The reviewer independently re-verified all five findings as PASS: R1-P2-01, R1-P2-02, R2-P2-01, R2-P2-02 and R3-P2-01. All five are **CLOSED** in the G1 finding ledger for this exact reviewed SHA. Windows Debug 1,767/1,767 and Release 1,763/1,763 passed locally; exact-head CI run `47603195655` matched the target SHA and both jobs succeeded.

Independence qualification: procedural independence is accepted; identity independence is not claimed because GitHub operations used the same `luqizheng` account as the implementation author. This limitation is disclosed in the report and does not invalidate the distinct fresh-clone review process. Three P3/information notes remain non-blocking follow-ups.

**Gate result:** G1 Predicate Sub-gate = **APPROVED**. This is not approval of G2–G5 and does not by itself integrate the implementation. PR #102 must be merged separately after resolving its current base/mergeability state. The Identity Adapter may consume the predicate only after the approved implementation is integrated into master. Until then, no adapter consumption or downstream Gate work is authorized.

### G1 predicate implementation integration — PR #102 merged (2026-12-06)

The approved G1 predicate implementation is now integrated into master.

- Reviewed implementation HEAD: `9f930e25cb06e9c6aa6c8627f9a893aae09e88a9`.
- Synchronized PR HEAD: `855ce4d10015c92d1836214cda5de2c5899d9975`.
- Master synchronization commit on the implementation branch: `855ce4d1`, with parents `9f930e25` and `7cffb7ef`; no rebase or force-push was used.
- The six-commit delta from the reviewed HEAD contains only four documentation files. `WorldView/src` and `WorldView/tests` are unchanged from the exact independently reviewed implementation.
- Exact synchronized-HEAD CI: [47612846877](https://github.com/luqizheng/worldview/actions/runs/47612846877), Windows Debug **1,767 passed**, Windows Release **1,763 passed**; both builds and test jobs succeeded, with zero failures and zero skips.
- PR #102 merged with merge commit `7e7673afe6aa8d28b1b341fc0407b94f8cd4176a` using the merge method; GitHub confirms `merged=true`.

**Integration gate: PASS.** G1 remains **APPROVED**; R1-P2-01, R1-P2-02, R2-P2-01, R2-P2-02 and R3-P2-01 remain **PASS/CLOSED**. The Identity Adapter's prerequisite to consume the approved predicate is now satisfied. This does not authorize unrelated G2–G5 work or waive their own design/review gates.

This entry supersedes the preceding acceptance text's statement that PR #102 still needed to be merged. The historical review findings and three non-blocking P3/information notes are unchanged.

### G1 Identity Adapter implementation integration — PR #109 merged (2026-12-06)

**Product-owner authorization:** the G1 Identity Adapter implementation was explicitly authorized after the G1 Predicate Sub-gate was approved and PR #102 was integrated.

**Implementation delivery:**
- PR: [#109](https://github.com/luqizheng/worldview/pull/109), branch `feat/pra-03-g1-identity-adapter`.
- Exact PR HEAD: `ceca0781edc6b375b6d7c68e9103a6218036cf4b`.
- Master base: `db934e0d18a5e2b97ea20164e39a7affc46083bd`.
- Squash merge commit: `7bf976f83a9200d792672e22425b42f07325b994`.
- CI: [workflow run 47618205842](https://github.com/luqizheng/worldview/actions/runs/47618205842), exact PR HEAD, completed success.

**Implemented contract:**
1. `ReadMapSceneProjectionSourceUseCase` evaluates the existing Domain dual-branch predicate against the definition resolved from the authoritative Map binding, then carries the accepted Branch A/B enum into the immutable Application source snapshot. Presentation consumes this evidence; it does not duplicate the predicate.
2. `DomainCoordinate` retains exact Decimal X/Y and the declared Spatial Reference identity. `IdentityProjectionAdapter` is the single forward/inverse Domain↔Map conversion path, with explicit validity, unit and failure result.
3. `MapSceneContentProjector` delegates all exact geometry coordinate conversion to the adapter.
4. Compile-time coordinate types distinguish Domain coordinates, Map/presentation `ScenePoint`, viewport logical pixel position, viewport logical pixel delta and device pixels.
5. Existing `ViewportTransform` remains the sole pan/zoom camera transform. Camera math is not folded into projection math.
6. Map→logical conversion retains binary64. Device float narrowing occurs only through `DevicePixel.FromLogical` at the Skia boundary.
7. `ProjectionDefinition.NotConfigured` remains unchanged; no configured projection identity is synthesized.

**Exact-head verification:**
- Windows Debug: Restore/Build/Test PASS — Domain 784, Infrastructure 422, Application 200, Presentation 175, Desktop 209; **1,790 passed / 0 failed / 0 skipped**.
- Windows Release: Restore/Build/Test PASS — Domain 784, Infrastructure 422, Application 200, Presentation 175, Desktop 205; **1,786 passed / 0 failed / 0 skipped**.
- Added/updated tests cover adapter forward/inverse semantics, Spatial Reference mismatch and unsupported frames, binary64 inverse→forward round-trip, large/negative coordinates, viewport resize, non-unit render scaling, non-finite values and overflow.

**Gate status:**
- G1 Predicate Sub-gate remains **APPROVED** and integrated; all five P2 findings remain PASS/CLOSED.
- G1 Identity Adapter implementation is **integrated and CI-passing**. Overall G1 remains **pending independent fresh-clone review and product-owner acceptance**; CI alone does not close the gate.
- G2–G5 remain **BLOCKED / NOT AUTHORIZED**. No index, hit-test, snap, culling, schema or database work is included in PR #109.
- G0 remains `APPROVED_WITH_FOLLOW_UP`; the existing non-blocking follow-ups and their timing are unchanged.


### G1 Identity Adapter FIX1 — historical pre-sync status (superseded by the following integration entry) — 2026-12-06

Implementation PR #111 remains open and unmerged at exact HEAD `b4a1fd4ae11e27550da255e0eba12bb1d8bb4f97`, based on `c6a161c476be3aec41f80e1953b28fece1d23667`.

Exact-head Windows CI Run [47620601431](https://github.com/luqizheng/worldview/actions/runs/47620601431) completed successfully:
- Debug: **1,796 passed / 0 failed / 0 skipped**.
- Release: **1,792 passed / 0 failed / 0 skipped**.
- Restore, Build and Test steps passed in both configurations.

The independent fresh-clone review task is `docs/map-engine/PRA-03-G1-IDENTITY-ADAPTER-FIX1-INDEPENDENT-REVIEW-TASK.md`. It requires exact-SHA checkout, read-first normative review, call-graph and alternate-path inspection, focused/full Debug+Release execution, separate F1/F2 verdicts, and independence disclosure. The original PR #111 was later closed unmerged because its base became stale. The same five implementation/test file changes were carried unchanged onto current master in PR #113; see the following entry for the authoritative integrated status and exact review target.

**Historical gate status at that time:** F1/F2 remained OPEN pending independent review; overall G1 remained pending independent review and product-owner acceptance; G2–G5 remained BLOCKED / NOT AUTHORIZED.


### G1 Identity Adapter FIX1 synchronized implementation merged — historical pre-acceptance status (superseded by the following product-owner acceptance) — 2026-12-06

- PR #111 was closed unmerged after its base became stale; the FIX1 source/test changes were carried unchanged onto current master in PR [#113](https://github.com/luqizheng/worldview/pull/113).
- Exact implementation/test HEAD: `d59167d1586d9f828a7b8ce143f7edce4430ff2e`; base: `792423c558dd95106b7fdff2a2655c84b5867844`; squash merge commit: `e59848269d107eff25e5fd7ab93f5ccf69b33ff9`.
- PR #113 changed exactly the five intended implementation/test files; no scope expansion.
- Exact-head Windows CI [47624653816](https://github.com/luqizheng/worldview/actions/runs/47624653816): Debug **1,796 passed / 0 failed / 0 skipped**; Release **1,792 passed / 0 failed / 0 skipped**. Restore, Build and Test passed in both configurations.
- F1 (lossless inverse Decimal round-trip) and F2 (checked map-length/device-float conversion) are implemented and integrated. CI is verification evidence only; both findings remain **OPEN** pending independent fresh-clone review.
- Review instructions are retargeted in `docs/map-engine/PRA-03-G1-IDENTITY-ADAPTER-FIX1-INDEPENDENT-REVIEW-TASK.md` to exact HEAD `d59167d1586d9f828a7b8ce143f7edce4430ff2e`, with the integrated master commit recorded.
- Historical status at the time of this entry: F1/F2 were OPEN pending independent review and G1 remained pending product-owner acceptance. This is superseded by the following product-owner acceptance entry. G2–G5 remain **BLOCKED / NOT AUTHORIZED**.


### Product-owner acceptance — G1 Identity Adapter FIX1 independent review (2026-12-06)

The product owner explicitly accepts the independent fresh-clone review recommendation **APPROVED_WITH_FOLLOW_UP** for implementation/test HEAD `d59167d1586d9f828a7b8ce143f7edce4430ff2e` (PR #113; integrated master commit `e59848269d107eff25e5fd7ab93f5ccf69b33ff9`).

- F1 (inverse Decimal exact representability / bitwise round-trip): **PASS / CLOSED**.
- F2 (checked map-length conversion / device-float overflow boundary): **PASS / CLOSED**.
- No new P0/P1/P2 finding was reported.
- Reported fresh-clone Windows tests: Debug **1,796 passed / 0 failed**; Release **1,792 passed / 0 failed**. The report's executive summary has a conflicting Release count (1783); the detailed count is retained here with the discrepancy disclosed rather than silently reconciled.
- macOS build/test was not run. Exact-head CI run [47624653816](https://github.com/luqizheng/worldview/actions/runs/47624653816) remains the previously recorded PR #113 evidence; the review session did not re-query it.
- Independence: procedural/fresh-clone independence is claimed; identity independence from the implementation author is not claimed (same LLM product family disclosed).

Three P3 follow-ups remain non-blocking:
1. Signed negative zero is rejected by the strict bitwise contract; accepted as current behavior, no immediate code change.
2. Extreme render-length failure may propagate through Avalonia's render path; track a small bounded lifecycle-safety follow-up.
3. Demo-only rendering path does not use the checked map-length helper; clean up if it remains active, without expanding the production G1 scope.

**Gate decision:** G1 Identity Adapter = **APPROVED_WITH_FOLLOW_UP**; F1/F2 are closed. This does not complete or authorize G2–G5, which remain **BLOCKED / NOT AUTHORIZED**. G0 status is unchanged. See `plan.md §10.68` for the consolidated acceptance ledger.


### G1 renderer P3 follow-ups — bounded implementation (2026-12-06)

Implementation branch: `fix/pra-03-g1-renderer-p3-followups`.

This implementation is limited to the two actionable P3 notes accepted in `plan.md §10.68`:

- **A-2 — Renderer exception boundary:** `MapSceneRenderer.Draw` catches only `ArgumentOutOfRangeException` from invalid frame coordinate/camera conversion, clears the frame background after a partial draw, and does not let that expected invalid-input exception escape the Avalonia draw callback. Invalid map marker/stroke lengths are handled without throwing and the affected primitive is skipped/omitted. Other exception types are not caught.
- **A-3 — Demo path:** the active transient demo renderer checks finite/range-safe frame transforms and coordinate narrowing; point-of-interest radius conversion uses `DevicePixel.TryFromMapLength`. Invalid demo points are skipped rather than narrowed to invalid float values.
- A follow-up source-review pass additionally checks the combined `zoom × renderScaling` device scale (including underflow to zero) before applying the separate Skia transforms; individual finite-float checks alone did not bound their product.
- **Tests added:** non-throwing map-length conversion accepts a valid combination and rejects NaN, invalid zoom and float/double overflow. The existing strict throwing conversion remains covered.
- **Verification and status:** final PR HEAD `bc096077ef6423d379f91305499e7b35fa55142c` passed exact-head Windows Debug and Release CI in workflow run [47634028159](https://github.com/luqizheng/worldview/actions/runs/47634028159); both Build and Test jobs succeeded. A-2 and A-3 are **PASS / CLOSED** after source review and exact-head CI. No separate independent fresh-clone review is claimed.
- **A-1:** signed negative zero remains unchanged as the accepted strict bitwise precision contract.


### G2 production implementation authorization — 2026-12-06

The product owner explicitly authorizes PRA-03 G2 production implementation, strictly within the independently reviewed and reduced design recorded in `PRA-03-G2-DESIGN-REVIEW-AND-IMPLEMENTATION-PREP-v0.1.md` and Taskbook §7. G3–G5 remain unauthorized.

Implementation branch: `feat/pra-03-g2-spatial-index`, based on master `57736812060fffbeddf49f5c953bbe3f9ab43df0`. The exact master baseline CI run `47646199498` completed successfully.

The implementation must remain a single immutable linear index over Map Geometry RenderBounds in the existing Presentation project, with inclusive overlap, stable ItemId ordering, exact snapshot reference + ContentIdentity validation, conservative viewport query, one minimal device-pixel antialias guard, numeric fail-open, independent linear test oracle, and diagnostic measurements. G2 must not integrate the production Renderer or alter Binding/Coordinator behavior. No async build/cancellation/install-race machinery, alternate tree structure, new project/package, persistence/schema work, or G3–G5 implementation is in scope.

G2 exit requires exact-head Windows Debug and Release Restore/Build/Test, implementation source review and independent fresh-clone review. macOS remains deferred until after V1.0.

### G2 implementation record — linear snapshot spatial index delivered for review — 2026-12-06

Implementation completed on `feat/pra-03-g2-spatial-index` per the authorized minimal design. Scope: index + bounds overlap + viewport helper + tests + diagnostics only. `MapSceneRenderer`, `MapViewportBinding`, Publisher/Coordinator behavior are untouched (verified by diff inspection: no changes outside `SceneContentModel.cs` plus new files).

**Implementation:**
- `WorldView/src/WorldView.Presentation/Scene/SnapshotSpatialIndex.cs` (new): immutable snapshot-scoped linear index. Indexes only `SceneLayerIds.MapGeometry` formal `SceneContentItem`s with non-empty `RenderBounds`; each entry retains the original item reference, ItemId, ContentFingerprint and RenderBounds; entries sorted by ItemId ordinal at build; queries are inclusive AABB linear scans returning stable ItemId order; binding validated at every query via `ReferenceEquals(requestSnapshot, SourceSnapshot)` + ContentIdentity equality (reference mismatch rejected even with equal SCID); `SnapshotVersion`/`ViewportGeneration` are not part of index identity or results; There are two distinct conservative fallback cases: unsafe viewport-bound derivation with a correctly bound index uses `QueryAll(currentSnapshot)`; a missing or Snapshot-mismatched index uses `GetEligibleEntries(currentSnapshot)` to extract candidates from the current Snapshot. Neither path may weaken `Query` / `QueryAll` exact-snapshot binding validation.
- `SceneContentModel.cs`: added `SceneBounds.Overlaps(SceneBounds)` — inclusive (edge touch = hit), false when either side is Empty. This is the only overlap-semantics entry point.
- `WorldView/src/WorldView.Desktop/Rendering/ViewportQueryRegion.cs` (new, internal): `TryComputeVisibleMapBounds(ViewportFrameInput, out SceneBounds)` inverse-transforms all four viewport corners through `ViewportTransform.ScreenToWorld` from the captured frame (no ViewModel reads, no synthetic rotation) and expands by the single AA guard `ε = 1/(Zoom × RenderScaling)`. All inputs (Width/Height, CameraX/Y, Zoom, RenderScaling, product, corner results, expansion) are validated; any unsafe value returns false. `SelectVisibleCandidates(index, frame)` returns the inclusive query on success, or `QueryAll` (all candidates) as the single fail-open path.

**Tests (33 new, no new projects/packages):** `SceneBoundsOverlapsTests` (6), `SnapshotSpatialIndexTests` (13, incl. fixed-seed randomized oracle-equivalence with a test-side independent linear oracle scanning `RenderBounds` directly, deterministic ordering across rebuilds/insertion orders, SCID-equal/different-reference rejection, SnapshotVersion exclusion), `ViewportQueryRegionTests` (13, incl. four-corner AABB, pan/zoom/resize, AA guard at multiple RenderScaling, viewport-edge no-false-negative, NaN/Infinity/zoom=0/scaling overflow/underflow/corner-transform overflow fail-open, identity rejection), `SnapshotSpatialIndexDiagnosticsTests` (1 diagnostic measurement, no timing thresholds).

**Full Windows verification (exact HEAD):** Debug restore/build/test 1832/1832 passed; Release build/test 1828/1828 passed.

**Diagnostics (fixed seed 20261206, diagnostic only):** linear scan is O(n) per query. Representative local Windows measurements: 1k items ≈ 0.06–0.07 ms/query, 10k ≈ 0.26–0.68 ms, 100k ≈ 4.3–13.7 ms/query depending on distribution; build ≈ 0.7–5 ms (1k), 5–12 ms (10k), 100–256 ms (100k); index allocation ≈ 105 bytes/entry (~10.9 MB at 100k). At 100k items a single viewport query can consume most of a 16 ms frame budget; per the authorization, linear scanning is retained and any alternative (Sorted-X/BVH/R-tree) requires a separate measured, reviewed follow-up. No renderer integration evidence exists in G2.

**Limitations:** linear query cost at large item counts; index is not owned/installed anywhere (G5 concern); diagnostics run on developer hardware and are not CI thresholds.

**Gate:** G2 IMPLEMENTATION COMPLETE — awaiting independent fresh-clone review. CI success alone does not approve G2. G3–G5 remain BLOCKED / NOT AUTHORIZED.


### G2-FIX-01 — current-Snapshot fail-open correction — 2026-12-07

**Implementation PR:** [#119](https://github.com/luqizheng/worldview/pull/119)  
**Branch:** `feat/pra-03-g2-spatial-index`  
**Exact implementation HEAD:** `6a607e3e9a13613b305e864bf703169a263f86b9`

**Defect corrected:** the original viewport selection path could lose eligible candidates when the index was missing or did not belong to the current frame Snapshot. A mismatched index must never serve entries from its own older/different Snapshot, but the absence of a usable index must not make valid current-Snapshot content disappear.

**Corrected selection contract:**
1. A null frame Snapshot returns an empty candidate set.
2. If an index exists and `ReferenceEquals(index.SourceSnapshot, currentSnapshot)`, use the normal indexed query when viewport bounds are safe; if bounds cannot be safely derived, use `QueryAll(currentSnapshot)`.
3. If the index is null or its source Snapshot is not the current Snapshot object (including equal ContentIdentity / SCID on a different object instance), use `SnapshotSpatialIndex.GetEligibleEntries(currentSnapshot)`.
4. `GetEligibleEntries` and index construction share one eligibility implementation: MapGeometry formal SceneContentItems, non-empty RenderBounds and ItemId ordinal ordering. Fallback entries reference the current Snapshot's own items.
5. `Query`, `QueryAll` and `ValidateBinding` retain strict exact-object-reference plus ContentIdentity validation. The fallback does not relax index binding.

**Regression evidence:** tests cover missing/mismatched index, same-SCID but different Snapshot instances, and `Assert.Same` / `Assert.NotSame` checks proving returned entries reference the current Snapshot rather than the stale index Snapshot.

**Verification reported for exact HEAD:** CI run [47672202694](https://github.com/luqizheng/worldview/actions/runs/47672202694) passed Windows Debug and Release. Reported local Windows tests: Domain 784/784; Infrastructure 416/422 and Application 190/200, with 6 and 10 `FieldPackageValidationException` failures respectively reported as pre-existing and reproduced against baseline `bdc8773` **in the implementer's reporting environment**; Presentation 199/199; Desktop Debug 231/231 and Release 227/227. macOS was not run (deferred by `plan.md §10.36`).

**F-2 environment qualification (follow-up 2026-12-07, after independent fresh-clone review):** the 16 reported `FieldPackageValidationException` failures (Infrastructure 6, Application 10) did **not** reproduce in the independent fresh-clone environment: at both baseline `bdc8773` and implementation HEAD `6a607e3e`, Infrastructure and Application passed **422/422 and 200/200** (see `PRA-03-G2-FIX-01-INDEPENDENT-REVIEW.md` §5). These failures are therefore a machine-specific phenomenon of the implementer's reporting environment only (e.g. local database/environment configuration). They must not be described as pre-existing failures verified as general facts, and the root cause has **not** been determined. Suggest the implementer investigate local environment differences. The original reporting sentence above is retained as historical record.

**Review/gate:** source inspection did not identify an obvious defect, but an independent fresh-clone execution has not been completed because the review environment could not resolve `github.com`. Do not describe this as a fresh-clone review or claim G2 approval. PR #119 remains Draft/unmerged; independent fresh-clone review and product-owner acceptance are still required. G3–G5 remain **BLOCKED / NOT AUTHORIZED**.

**Review status supplement (follow-up 2026-12-07):** the sentence above reflects the status at delivery time and is retained as historical record. The independent fresh-clone review has since been completed at exact SHA `6a607e3e9a13613b305e864bf703169a263f86b9` with verdict **APPROVED_WITH_FOLLOW_UP** (`PRA-03-G2-FIX-01-INDEPENDENT-REVIEW.md`, branch `review/pra-03-g2-fix01-independent-review`). The two P3 follow-ups (F-1 direct Presentation tests for `GetEligibleEntries`; F-2 this environment-qualification correction) are addressed on branch `fix/pra-03-g2-review-followups`. G2 gate approval still requires product-owner acceptance; PR #119 remains unmerged and G3–G5 remain **BLOCKED / NOT AUTHORIZED**.


### Product-owner acceptance and integration — PRA-03 G2 overall (2026-12-09)

**G2 overall = APPROVED, ACCEPTED AND INTEGRATED** for the final independently reviewed candidate `66f5e1919d63798e9ae6f80b15f31711c61c4beb`.

- Independent review report: `docs/map-engine/PRA-03-G2-INDEPENDENT-REVIEW.md`, report commit `04ad03be8320bbc34936b40f39b735b1f3425cb5`; product-owner acceptance recorded 2026-12-09.
- Review evidence: 17/17 design-contract checks PASS; 49 tests reviewed; fresh Windows clone Debug 1,846/1,846 and Release 1,842/1,842 passed; no P0/P1/P2 findings.
- Exact-head Windows CI: #119 base HEAD `85ec6240`, run [47672992961](https://github.com/luqizheng/worldview/actions/runs/47672992961); final combined HEAD `66f5e191`, run [47718924354](https://github.com/luqizheng/worldview/actions/runs/47718924354); both Debug and Release jobs succeeded. macOS was not tested and remains deferred.
- PR #119 merged with merge commit `0aff7e62d840f8de71761cc59b64ed127bde92ad`.
- PR #120 was retargeted to master after #119; its post-retarget diff contained only the accepted test/documentation follow-up, then merged with merge commit `97ef1689bb825d4573fb9be1d94456b460fba04a`.

Four P3 informational follow-ups remain non-blocking: (1) public Entry construction surface for consideration in G5 ownership design; (2) Taskbook test-count transcription; (3) pre-existing plan §10.74 label transcription; (4) diagnostic timing environment variance, to be re-sampled only if needed for G5 performance decisions.

G3, G4 and G5 remain **BLOCKED / NOT AUTHORIZED**. No production renderer integration, hit-testing, or snapping work is authorized by this G2 acceptance.

See `plan.md §10.76` for the authoritative consolidated acceptance and integration ledger. Earlier pending gate statements in the historical Taskbook sections are delivery-time snapshots, not current status.
