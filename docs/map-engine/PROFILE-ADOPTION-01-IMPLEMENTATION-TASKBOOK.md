# PROFILE-ADOPTION-01 — Production Profile Adoption Implementation Taskbook

- Version: 0.1
- Date: 2026-12-01
- Status: **ACCEPTED — taskbook review completed 2026-12-01; production implementation authorized**
- Repository: `https://github.com/luqizheng/worldview`
- Active branch: `docs/profile-adoption-01-taskbook`
- Master baseline: `2282b6372e5721a2f07656f7890d5edc3e8d07ad` (includes MAP-EXTENT-01 corrective merge and this package's admission update)
- MAP-EXTENT-01 corrective merge: `26d2cf4694862fa3b7b3a6e33d0079c5535b3c49`
- Accepted normative design baseline:
  - DESIGN-EXTENT r12: `docs/map-engine/DESIGN-EXTENT-contract-v0.1.md`
  - Spatial Reference Ownership V1: `docs/architecture/core-domain/map-spatial-reference-ownership-contract-v1.md`
  - Independent design review 03: `docs/map-engine/DESIGN-EXTENT-SCENE-R10-INDEPENDENT-REVIEW-03.md`
  - M1 implementation profile: `docs/map-engine/PRA-01_M1_IMPLEMENTATION_PROFILE_v1.md`
- Research evidence reference: branch `research/extent-n2-n3-signoff-01`, HEAD `1e046ead3af09187ef7d5c2325eab3f3fdb95499`, merged research PR #59 into the old design branch. Research fixtures are evidence only, not production code.
- Execution policy: one work package at a time; local-first single-user desktop application; Windows Debug and Release are mandatory CI gates; macOS CI results are informational and non-blocking per product-owner decision dated 2026-12-01.

---

## 1. Objective

Implement the only production path that may install a coordinate precision profile on a Map: **atomic, Map-specific Profile Adoption**.

The package must turn the accepted DESIGN-EXTENT r12 and Spatial Reference Ownership V1 contracts into production Domain and SQLite behavior. It must not merely port the earlier r9 implementation. The implementation must enforce the complete r10 numeric derivation, exact decimal representation, immutable provenance, fingerprint semantics, transaction-time active-Extent recheck, coordinate-frame equivalence and empty-Map predicate.

The work package also closes the precision path needed before formal geometry can be published: exact decimal coordinate serialization/parsing and the per-coordinate B3/B4′ checks described in DESIGN-EXTENT §8.3. No UI authoring workflow or renderer implementation is included.

## 2. Admission and dependency status

MAP-EXTENT-01 is accepted and integrated:
- PR #65 integrated revision-backed Map Extent and active/historical read projection.
- Corrective PR #66 was merged at `26d2cf4694862fa3b7b3a6e33d0079c5535b3c49`.
- Corrective CI run `46652468472` passed Windows Debug, Windows Release, macOS Debug and macOS Release on exact PR HEAD `66dbce066bdbb5598b9b6c977d3fac7a302290a5`.
- New writes are restricted to v2/null-Extent or v3/declared-Extent; legacy v1 read/fingerprint paths remain available.

PROFILE-ADOPTION-01 is now the sole active work package. WP-40-B1 remains blocked until:
1. this package is implemented, independently reviewed and integrated;
2. the separately required M1 Profile §3.2 amendment is applied and independently reviewed.

PRA-03 remains downstream. Theme System remains deferred.

## 3. Source audit — master baseline

### 3.1 Existing Domain model and gaps

| Area | Current source fact | Required work |
|---|---|---|
| Spatial Reference value | `WorldView/src/WorldView.Domain/Maps/SpatialReferenceDefinition.cs` defines immutable `SpatialReferenceDefinitionRecord` and `CoordinatePrecisionProfileRecord`. Generic normalization checks profile positivity, unit and axis only. | Add the single deterministic r10 Profile Adoption validator; generic shape validation must not authorize profile installation. |
| Fingerprint | `SpatialReferenceRules.ComputeFingerprint` currently serializes the three profile decimals as JSON numbers before JCS. | Encode all three profile decimals as canonical decimal JSON strings; include the complete validated provenance object. No legacy profile-bearing fingerprint compatibility is needed because production profile installation has remained fail-closed. |
| Decimal formatting | `MapExtentRules` has an Extent-specific invariant formatter. Spatial Reference persistence currently uses its own `FormatDecimal` helper. Neither is yet the required shared profile/provenance canonical formatter. | Add one exact sign/coefficient/scale formatter and use it for Provenance, fingerprint payloads and SQLite TEXT values. |
| Domain services | `SpatialReferenceServices.cs` exposes Register/Find and `BindInitial`; no production `AdoptDefinition` exists on master. | Add a request-based adoption service that accepts author input `s`, not caller-authored profile/provenance JSON. |
| Persistence port | `ICoreDomainDatabase` exposes `InsertSpatialReferenceDefinition` and `BindMapSpatialReference`; no adoption plan/operation exists. | Add `AdoptMapSpatialReference` with an explicit plan and commit-time state recheck. |
| Active Extent | `MapInitialStateService.ReadActiveState` and `ICoreDomainDatabase.FindMapInitialStateRevisionState` return the active immutable revision snapshot and cursor; `Snapshot.Extent` is derived from the revision. | Use the active revision identity, cursor version and exact four edges as adoption inputs; re-read them inside the SQLite transaction. |
| SQLite | `SqliteCoreDomainDatabase.SpatialReferences.cs` currently allows generic profile-bearing insertion and has pre-r10 binding behavior. | Enforce profile-free registration, NULL-only/profile-free initial binding and the only-profile-installation adoption transaction. |
| Geometry coordinates | `GeometryAssetEnvelope.ValidatePosition` currently converts JSON numbers through `GetDouble()`; the envelope validator is structural and has no B3/B4′ checks. No production exact-decimal geometry writer was found in the master tree. | Add an exact-decimal geometry serialization/validation boundary and enforce B3/B4′ per coordinate without binary64 arithmetic. |

### 3.2 Existing research implementation — reuse limits

The old branch `design/extent-n2-n3-product-decisions` is at `967866162f7cf3c72fe53f6f7d9d0b40f7133254`. It contains an r9-era `AdoptDefinition`, `SpatialReferenceAdoptionPlan`, SQLite transaction and initial adoption tests. Its compare against the current master is **38 commits ahead and 59 behind**; it is divergent and predates the accepted r10 persistence-port amendments.

That branch is a read-only reference only:
- Do not merge it, rebase it wholesale, or cherry-pick its mixed history.
- Its adoption implementation does not contain the r10 exact numeric/provenance validator or the accepted direct-port transaction enforcement.
- Its empty-Map predicate and atomic insert/rebind structure may be inspected and selectively re-expressed against current master.
- Existing old-branch tests are not acceptance evidence for r10.

The research evidence branch `research/extent-n2-n3-signoff-01` and PR #59 are also not production implementation. Preserve their evidence and do not add the research tools to the production build graph.

## 4. Normative behavior to implement

The following accepted contracts are binding. Where an earlier paragraph differs, DESIGN-EXTENT §§23–24 and Ownership V1 §§10–12 take precedence.

### 4.1 Registration and initial binding remain fail-closed

1. Normal Map creation continues to atomically create and bind its built-in Map-specific LocalCartesian / XY / world-unit definition with no profile.
2. Production `RegisterDefinition` and direct persistence `InsertSpatialReferenceDefinition` always reject a candidate with a non-null precision profile, including after adoption is enabled.
3. `BindInitial` and direct `BindMapSpatialReference` are strictly NULL-binding-only and accept only a profile-free target. An already-bound Map is rejected even when the requested ID equals its current ID.
4. These restrictions are enforced both in the Domain service and in the committing SQLite transaction. No public alternate path may install a profile.
5. Profile-bearing fixture setup, if needed, is an internal test-only helper scoped to an isolated test database; it must not be added to `ICoreDomainDatabase` or any runtime service.

### 4.2 Adoption API and immutable identity

1. Add a single `MapSpatialReferenceService.AdoptDefinition` path and a matching `ICoreDomainDatabase.AdoptMapSpatialReference` port operation.
2. The caller supplies only the positive author input `s` (smallest meaningful feature size) plus the target Map identity. It must not be able to author `t`, Q, p*, the profile record or raw Provenance JSON. Do not add a runtime feature flag or staged bypass: the pre-implementation behavior remains fail-closed, and the integrated implementation accepts only requests that pass the complete validator.
3. The Domain service reads the Map's current binding and active Extent state, validates early, and builds an adoption plan containing the expected current Spatial Reference ID, active Extent revision ID/cursor version and all four exact Extent edges, `s`, candidate identity/version and timestamp.
4. The SQLite transaction re-reads the Map, current binding, active cursor and active revision/Extent facts. It rejects if the binding, active revision, cursor version or any of the four Extent edges differs from the expected plan.
5. The same pure Domain validator is invoked with transaction-read facts. Persistence must not implement a second arithmetic/provenance algorithm.
6. The transaction independently enforces candidate identity uniqueness, coordinate-frame equivalence and the empty-Map predicate before it inserts the new immutable definition and updates the Map binding in the same transaction.
7. Candidate identity is Map-specific and versioned. Each successful re-adoption creates a new immutable definition identity/version; prior definitions are retained unchanged. The implementation must define deterministic version progression and prove that repeated adoption cannot collide with a prior identity.
8. Only identity, definition version, Profile, Provenance and creation time may differ from the currently bound definition. Kind, unit, axis order, dimension, wrap behavior, vertical-reference identity, valid domain, definition parameters and measurement capabilities must be exactly frame-equivalent.

### 4.3 Required empty-Map predicate

Adoption is permitted only while the Map has no coordinate-bearing formal content. The committing transaction checks persisted state, not caller assertions:
- no `MapObjectRefs` rows for the Map;
- no `MapInitialStateRevisionAssets` rows for the Map (including references retained by inactive/undone immutable revisions);
- no Field Dataset rows for the Map.

A declared Extent is not geometry-bearing content and does not itself block adoption. It is an interpretation fact and must be preserved exactly by frame-equivalent adoption. Do not replace this predicate with a broad “any Initial State member” check unless the accepted contract is amended.

### 4.4 Exact numeric derivation

Implement the exact algorithm from DESIGN-EXTENT §§5.7 and 8.3 using integer/rational arithmetic (e.g. `BigInteger`); floating point, `Math.Log10`, approximate Decimal division and rounded intermediates are forbidden in every decision.

Given positive author-supplied System.Decimal `s`:
1. Derive `t = s/2` exactly. Reject if not exactly representable as a positive System.Decimal or if normalized scale exceeds 27 (`t_half_not_decimal_representable`). Never round or clamp.
2. Derive `Q = t/10 = s/20` exactly. Gate Q1 requires normalized scale ≤28 and coefficient magnitude ≤ `2^96−1`; otherwise reject with `gate_q1_q_not_representable`.
3. Use nearest / ties-to-even only. Derive `p* = min{p ≥ 0 : (2·nQ)·10^p ≥ 10^sQ}` using exact integers. Require `p* ≤ 28` (Gate Q2).
4. Set `NumericRepresentation = decimal-fixed/<p*>`, `RoundingMode = ToEven`, `MinimumAuthoringTolerance = t`, `MaximumAbsoluteQuantizationError = Q`, and `SmallestMeaningfulFeatureSize = s`.
5. Compute `M = max(abs(MinX), abs(MinY), abs(MaxX), abs(MaxY)) from the exact active Extent. Gate M accepts iff `t ≥ 10·(1/2^53)·M`; equality is accepted. Use the exact integer comparison in DESIGN-EXTENT §8.3, not Decimal multiplication or binary64.
6. Keep B3 and B4′ separate from Gate M. Gate M is an adoption coverage precondition only; it does not make Extent a geometry legal domain.

Typed rejection outcomes must be stable and testable. At minimum distinguish missing/invalid Extent, invalid s, half-not-representable t, Q1/Q2 failure, Gate M failure, stale active revision, non-empty Map and frame mismatch. No failed outcome may persist a definition or alter the binding.

### 4.5 Canonical decimal text and Provenance V1

Create one canonical formatter from the exact Decimal sign/coefficient/scale tuple:
- invariant ASCII digits, optional minus only for nonzero negative values;
- fixed-point notation only; no exponent, whitespace, plus sign or separators;
- no redundant integer leading zeros or fractional trailing zeros;
- zero and negative zero emit exactly `"0"`;
- no rounding or precision reduction.

Use the same formatter for:
1. SQLite invariant TEXT persistence of all three Profile decimals and all four Map Extent edges;
2. all decimal strings in Provenance V1;
3. the three decimal fields in the DefinitionFingerprint JSON payload;
4. canonical coordinate number tokens emitted by the geometry writer.

Refactor `MapExtentRules.FormatCoordinate` / `ParseCoordinate` to delegate to this shared exact formatter/parser. Existing Extent text must remain byte-identical for every existing decimal value; add cross-vectors proving the shared helper preserves current canonical Extent output.

Persist exactly the `profile-adoption/v1` object from DESIGN-EXTENT §23.3. Reject duplicate, missing, null, unknown or wrongly typed keys; noncanonical GUIDs/decimal strings; unsupported source/rule/rounding tokens; and every cross-field mismatch. Recompute t, Q, p*, M and Gate M from the supplied source facts. Provenance records only successful adoption (`gateM.result = accepted`).

### 4.6 Definition fingerprint

Change the Spatial Reference fingerprint payload so:
- `MaximumAbsoluteQuantizationError`, `MinimumAuthoringTolerance` and `SmallestMeaningfulFeatureSize` are canonical decimal JSON strings, never JSON numbers;
- the complete validated `profile-adoption/v1` Provenance object is included;
- JCS canonicalizes the surrounding JSON structure and SHA-256 covers canonical UTF-8 bytes.

Required vectors:
- distinct Decimal values that collapse to one binary64 value (e.g. `1` and `1.0000000000000001`) produce different canonical strings and fingerprints;
- equivalent decimal lexemes (e.g. `1.2300` and `1.23`) produce the same canonical text and fingerprint;
- mutation of any profile decimal or provenance fact changes the fingerprint;
- profile-free built-in default fingerprints remain stable unless a deliberate contract-level reason requires otherwise.

No legacy fingerprint compatibility layer or migration is justified for profile-bearing production data because the installation gate has prevented such data from being created. Protect active developer/test fixtures and update their expectations deliberately.

### 4.7 Exact geometry coordinate serialization and B3/B4′

The current envelope parser converts every coordinate through binary64 and the repository has no production exact-decimal geometry writer. Before formal geometry publication is enabled:
1. Add a typed/canonical geometry-envelope writer that emits coordinate values from exact Decimal values as canonical JSON number tokens without routing through `double` or a generic floating-point serializer.
2. Parse coordinate number tokens from their exact raw JSON text into the Decimal/rational model. Reject exponent/unsupported lexical forms if they cannot be represented exactly under the V1 contract; never silently coerce through `GetDouble()`. Polygon ring closure and any coordinate equality checks must compare exact decimal values, not binary64 values.
3. Enforce B3 for every coordinate: it must lie on the `p*` decimal grid and its scaled integer coefficient must be within `2^96−1`.
4. Enforce B4′ for every coordinate individually using the exact integer comparison in DESIGN-EXTENT §8.3. Equality accepts; one quantum beyond rejects.
5. Coordinates outside the declared Extent remain valid when they pass B3/B4′; Extent is not a geometry fence.
6. Bind validation evidence to the exact Asset content hash, envelope schema and validator version. A validator semantic change must invalidate prior evidence and require revalidation; do not silently trust evidence generated by the prior structural-only validator. **The current evidence table is write-once with primary key `(project_id, asset_id)`**, and `AssetService.RegisterAsset` is content-addressed/idempotent, so creating another Asset row for identical bytes is not a valid revalidation strategy. Change the evidence identity to `(project_id, asset_id, validator_version)` (or an equivalently explicit immutable evidence-version key), retain old rows as historical non-authorizing evidence, and make reads select only the currently supported validator version. This requires a forward SQLite migration that rebuilds the evidence table while preserving existing rows and immutable triggers; do not update/delete old evidence.

Keep the existing file-read/hash/JSON work outside the short SQLite transaction. The committing publication transaction must continue to recheck the immutable evidence against the Asset row and active Spatial Reference identity/profile.

## 5. Implementation work breakdown

Execute serially within this one package; no parallel branches/worktrees.

### PA-01 — Exact decimal primitives and canonicalization
- Add a reusable Domain exact-decimal helper for sign/coefficient/scale extraction, normalization, canonical fixed-point formatting/parsing, exact half/ten division and rational comparison.
- Make `MapExtentRules.FormatCoordinate` and `ParseCoordinate` use the shared helper, so Extent TEXT, Profile TEXT, Provenance, fingerprints and geometry tokens have one decimal-text authority.
- Prove all arithmetic boundaries with table-driven tests, including Decimal min/max, scale 0/27/28, trailing zeros, negative zero, overflow and non-exact half cases.
- Keep Map Extent's existing rules authoritative; avoid duplicating subtly different formatting algorithms.

### PA-02 — Profile Adoption validator and provenance
- Add a pure `ProfileAdoptionValidator` (or equivalent single Domain owner) that accepts persisted Map/current-definition/active-Extent facts and `s`, and returns a fully derived immutable definition or a typed rejection.
- Implement Gate Q1, p*, Gate Q2, Gate M and exact provenance validation.
- Define deterministic Map-specific definition/profile identity progression for first adoption and repeated empty-Map re-adoption.
- Add exact coordinate-frame equivalence validation.

### PA-03 — Domain service and persistence-port contract
- Add the adoption request/plan types and `AdoptDefinition` service.
- Add `AdoptMapSpatialReference` to `ICoreDomainDatabase`.
- Make `RegisterDefinition` / `InsertSpatialReferenceDefinition` profile-free-only.
- Make `BindInitial` / `BindMapSpatialReference` NULL-only and profile-free-only, including direct-port same-ID rejection for already-bound Maps.

### PA-04 — SQLite transaction and rollback
- Implement `AdoptMapSpatialReference` in `SqliteCoreDomainDatabase.SpatialReferences.cs`.
- Re-read Map, current binding, active cursor/revision/Extent edges, and empty-Map facts inside one SQLite transaction.
- Invoke the same Domain validator using transaction-read facts; do not trust caller-supplied Extent/provenance/candidate profile.
- Insert the new immutable definition and update the Map binding atomically.
- Prove rollback for failures at candidate insertion and binding update; prove no orphan definition, no binding change and no fingerprint mutation.
- Add direct persistence-port tests for all three public entry points.

### PA-05 — Exact geometry serialization and publication checks
- Add the canonical decimal geometry writer and exact raw-token reader.
- In `ValidateGeometryAssetEnvelopeUseCase`, after the Asset bytes are hash-verified, parse the envelope's structural identity facts, resolve its Map-specific Spatial Reference within the same Project, require a non-null immutable profile and exact profile-ID match, then pass that profile into the trusted byte validator. The validator traverses every coordinate token and applies exact B3/B4′ checks before producing evidence.
- Add B3/B4′ validation to the trusted envelope-validation path; the existing Domain and SQLite publication gates then require current validator-version evidence and matching immutable profile/SR identities.
- Bump `AssetEnvelopeValidationRules.ValidatorVersion` (v2). The current evidence table is write-once with primary key `(project_id, asset_id)`; `AssetService.RegisterAsset` is content-addressed/idempotent, so a duplicate Asset cannot refresh evidence for the same bytes. Re-key immutable evidence by `(project_id, asset_id, validator_version)` with a forward SQLite migration. Preserve old v1 rows as historical/non-authorizing evidence, allow one immutable v2 row for the same Asset, and have current reads select only the supported v2 record.
- Add exact coordinate boundary, round-trip, out-of-Extent and mutation tests.

### PA-06 — Integration, independent review and cross-platform acceptance
- Run all five test projects and the full solution in Debug and Release.
- Verify no coverage loss and no unrelated test/fixture deletion.
- Run Windows Debug and Windows Release CI on the exact final PR HEAD. macOS jobs may run, but their status is informational and must not block acceptance.
- Perform a second-pass source review against DESIGN-EXTENT §§23–24 and Ownership V1 §§10–12.
- Obtain independent review acceptance (unless the product owner explicitly authorizes a documented alternative for this package).
- Update `plan.md` with exact SHA, PR, CI run and review disposition only after evidence exists.

## 6. Required acceptance matrix

### Domain numeric and provenance
- valid baseline and worked fixture cases; B1/B2 boundaries; p* transitions around 0.0499 / 0.05 / 0.0501; p*=28 boundary;
- s zero/negative/out-of-range; if an Application DTO accepts nullable or untyped input, null/wrong JSON types reject before the Domain call;
- t exact half success, non-exact/scale-28 half rejection;
- Q1 scale/coefficient boundaries and Q2 defensive rejection;
- Gate M equality accepted, one rational step below rejected, zero-M Extent and very large M;
- malformed Provenance: duplicate/missing/unknown keys, nulls, wrong JSON types, invalid GUID, noncanonical decimal, wrong source/rule/rounding token;
- every cross-field mismatch for Map ID, Extent revision/edges, s/t/Q/p*, numeric representation, M and Gate M operands/result;
- candidate frame mismatch in each owned frame field.

### Domain service and persistence ports
- Register/Insert rejects profile-bearing candidates regardless of generic validity;
- BindInitial/Bind rejects an already-bound Map, same-ID attempt, and profile-bearing target;
- no runtime bypass/feature flag exists: before this package is integrated, production remains fail-closed; after integration, only a valid r10 request succeeds;
- direct persistence calls and service-mediated calls have identical outcomes;
- stale active revision, changed cursor version, changed Extent edge, changed binding and duplicate candidate identity all reject atomically;
- Map with any coordinate-bearing content rejects, including an inactive/undone revision's geometry Asset reference;
- Extent-only empty Map can adopt; Extent remains byte/value identical and keeps the same interpretation;
- repeated adoption creates a new immutable version and leaves all prior definitions unchanged.

### SQLite and failure injection
- real SQLite, not mocked persistence;
- rollback after failure between candidate insert and binding update;
- no orphan candidate, no partial binding, no changed old fingerprint;
- re-open database and verify the committed candidate/binding or the complete rollback state;
- direct port calls cannot bypass the Domain gate;
- fixture seeding is internal-only and isolated.

### Geometry numeric boundary
- exact writer→reader round-trip for scale 0 through p*=28;
- off-grid coordinate rejection; p-grid boundary acceptance;
- coefficient `2^96−1` accepted and `2^96` rejected;
- B4′ equality accepted and one quantum beyond rejected;
- large positive/negative coordinate, negative zero and canonical formatting;
- coordinates outside Extent accepted when B3/B4′ pass;
- decimal values that collide after binary64 conversion remain distinct in serialized bytes and validation;
- migration preserves old validator-v1 evidence without authorizing it; a new validator-v2 evidence row for the same Asset is insertable, immutable and selected by current reads; old v1 evidence remains unchanged;
- stale validator-version evidence cannot authorize publication.

## 7. Expected file ownership (initial; refresh after implementation baseline)

**Domain**
- `WorldView/src/WorldView.Domain/Maps/SpatialReferenceDefinition.cs`
- `WorldView/src/WorldView.Domain/Maps/MapExtent.cs` — delegate Extent formatting/parsing to the shared exact decimal helper
- `WorldView/src/WorldView.Domain/Maps/SpatialReferenceServices.cs`
- new exact decimal / Profile Adoption validator source under `WorldView.Domain/Maps` or a clearly owned Numeric subfolder
- `WorldView/src/WorldView.Domain/Geometry/GeometryAssetEnvelope.cs`
- new exact geometry writer source under `WorldView.Domain/Geometry`
- `WorldView/src/WorldView.Domain/Persistence/ICoreDomainDatabase.cs`
- adoption plan/request records, preferably beside Spatial Reference Domain types

**Infrastructure**
- `WorldView/src/WorldView.Infrastructure/Persistence/CoreDomain/SqliteCoreDomainDatabase.SpatialReferences.cs`
- `WorldView/src/WorldView.Infrastructure/Persistence/CoreDomain/SqliteCoreDomainDatabase.Objects.cs` only if a narrowly justified shared transaction read helper is required
- `WorldView/src/WorldView.Infrastructure/Persistence/CoreDomain/EfCore/CoreDomainInitialSql.cs` — update the fresh-install evidence-table key to include validator version;
- `WorldView/src/WorldView.Infrastructure/Persistence/CoreDomain/SqliteCoreDomainDatabase.Assets.cs` — version-aware immutable evidence insert/read and current-version selection;
- Core Asset Geometry Validation entity / DbContext mapping, `CoreDomainDbContextModelSnapshot.cs`, and a forward SQLite migration that rebuilds the existing write-once evidence table, preserves old rows, adds validator-version identity and recreates immutable triggers/indexes.

**Application**
- `WorldView/src/WorldView.Application/UseCases/ValidateGeometryAssetEnvelopeUseCase.cs` — resolve the envelope Spatial Reference and pass its immutable profile into exact coordinate validation before recording evidence
- Add an adoption use case only if the existing Application boundary requires it; do not create redundant service layers

**Tests**
- `WorldView/tests/WorldView.Domain.Tests/Maps/SpatialReferenceRulesTests.cs`
- `WorldView/tests/WorldView.Domain.Tests/Maps/SpatialReferenceServiceTests.cs`
- new Domain tests for exact decimal, Profile Adoption and geometry coordinate validation
- `WorldView/tests/WorldView.Infrastructure.Tests/Persistence/CoreDomain` new real-SQLite adoption/rollback/direct-port tests
- `WorldView/tests/WorldView.Domain.Tests/Geometry/AssetEnvelopeValidationTests.cs` and related geometry tests

No UI, renderer, Theme or compatibility layer is in scope. The only planned schema migration is the required versioned immutable geometry-evidence migration described in PA-05; no Spatial Reference/Profile columns or legacy Profile-bearing data migration is planned.

## 8. Explicit non-goals

- No geographic/angular precision policy; DESIGN-EXTENT §20.4 defers it.
- No profile tiers, automatic `s`, implicit default profile or Extent-derived `s/t/Q/p*`.
- No post-content coordinate-frame conversion workflow.
- No geometry editing UI, WP-40-B1 scene projection, Skia rendering, PRA-03 spatial index or Theme System.
- No multi-user, distributed or generalized concurrency infrastructure.
- No legacy Profile-bearing fingerprint compatibility, dual write or generic historical-data backfill. The one evidence-table migration is required to retain existing development evidence while allowing a new immutable validator-version record for the same content-addressed Asset.
- No merging the divergent r9 implementation branch or adding research tools to the production solution.

## 9. Exit criteria

PROFILE-ADOPTION-01 is **ACCEPTED / INTEGRATED** only when:
1. all normative Domain and SQLite gates are implemented;
2. exact numeric/provenance/fingerprint tests pass;
3. exact geometry serialization and B3/B4′ publication checks pass;
4. real-SQLite rollback and direct-port bypass tests pass;
5. full solution Windows Debug and Windows Release CI are green on the exact PR HEAD; macOS results are non-blocking;
6. the final implementation diff passes the documented technical review (the product owner has authorized this conversation's technical review as the review gate);
7. the final delivery report and `plan.md` record exact evidence.

Only then may the separate M1 Profile §3.2 amendment package begin. Apply the exact proposed Note 1 from DESIGN-SCENE §14.3: add the new rule authorizing the content-projection package to construct `WorldStateRevision.Evaluated` only from the `MapInitialStateRevisionIdentity` minted by the Application boundary from authoritative `MapInitialStateService.ReadActiveState`; Presentation may only wrap that supplied identity and must never create/query/infer it. Keep `NotEvaluated` for the M1 blank-scene path. Independently review and integrate that amendment before admitting WP-40-B1.
