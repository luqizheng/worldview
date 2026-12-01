# DESIGN-EXTENT-SCENE-R10-FIX-01 — Independent Review 02

**Result: CHANGES REQUESTED — 1 P1 + 3 P2**  
**Reviewed branch:** `docs/extent-n2-n3-contracts-consolidated`  
**Reviewed HEAD:** `a413c521bc954f6d6a56816903a006ba66432d54`  
**Master baseline:** `be78741f29e7c46ddca1fdc1a19d4ea7b47bb08b`  
**Implementation comparison source:** `design/extent-n2-n3-product-decisions` (r9 implementation branch)

## 1. Review scope and method

This is the second independent design review after DESIGN-EXTENT-SCENE-R10-FIX-01. The review re-read the final Extent r11, Scene r11 and Ownership V1 amendments, the FIX-01 taskbook/report and plan.md. It also rechecked the source paths that implement Map creation, Spatial Reference registration/binding/adoption, the public Core Domain persistence port and the SQLite adapter.

The exact review baseline was fetched from the branch ref. GitHub compare reports the branch 15 commits ahead of master and 0 behind. The source audit used the current master baseline for normal Map creation and the r9 product implementation branch for the adoption implementation under review.

This review did not run a local build, unit tests, SQLite tests or platform CI. It is a source/document contract review, not implementation certification.

## 2. Finding summary

| ID | Severity | Finding | Required disposition |
|---|---:|---|---|
| RV2-01 | P1 | Profile fail-closed rules do not explicitly close every public persistence-port path; SQLite methods can still register/bind/adopt profile-bearing definitions outside the Domain service gate | Extend normative restrictions to the persistence port and committing SQLite transaction; test direct port calls |
| RV2-02 | P2 | Polygon neutral stroke width 0.20 is not exactly representable in binary64, contradicting §21.1 | Use an exactly representable dyadic constant (recommended 0.25), or pin its binary64 bit pattern and remove the exact-representability claim |
| RV2-03 | P2 | Provenance key `derivation.q` stores `Q=t/10`, but the numeric contract reserves lowercase `q` for quantum `10^-p` and uppercase `Q` for maximum quantization error | Rename the schema key to an unambiguous field such as `maximumAbsoluteQuantizationError`; align every semantic and cross-field reference |
| RV2-04 | P2 | DESIGN-EXTENT r11 header still advertises the r10 review status and the old work branch/package metadata | Correct the current revision/status/branch metadata while preserving §22 as historical r10 decision record |

**Disposition: do not merge; do not start MAP-EXTENT-01.** The next serial package is `DESIGN-EXTENT-SCENE-R10-FIX-02`, followed by another independent review.

## 3. Detailed findings

### RV2-01 — Public persistence entry points can bypass the profile gate (P1)

**Affected contract:** Ownership V1 §§11–12; DESIGN-EXTENT §§23.1 and 23.5.

**Source evidence**

On `design/extent-n2-n3-product-decisions`:

1. `WorldView/src/WorldView.Domain/Maps/SpatialReferenceServices.cs`
   - `SpatialReferenceService.RegisterDefinition` normalizes with `SpatialReferenceRules.Create` and calls `database.InsertSpatialReferenceDefinition`; no r10 Profile Adoption validator is invoked.
   - `MapSpatialReferenceService.BindInitial` resolves a definition through `FindDefinition` and delegates to `database.BindMapSpatialReference`.
   - `MapSpatialReferenceService.AdoptDefinition` calls only `SpatialReferenceRules.Create` before delegating to `database.AdoptMapSpatialReference`.
2. `WorldView/src/WorldView.Domain/Persistence/ICoreDomainDatabase.cs`
   exposes `InsertSpatialReferenceDefinition`, `BindMapSpatialReference` and `AdoptMapSpatialReference` as public persistence-port operations. Their XML contracts do not impose the new profile-bearing fail-closed rule.
3. `WorldView/src/WorldView.Infrastructure/Persistence/CoreDomain/SqliteCoreDomainDatabase.SpatialReferences.cs`
   - `InsertSpatialReferenceDefinition` performs generic `SpatialReferenceRules.Validate` and persists the definition.
   - `AdoptMapSpatialReference` performs generic `SpatialReferenceRules.Validate`, then inserts the candidate and changes the binding in the same transaction. It does not run the r10 derivation, provenance or active-Extent revision validator.
   - `BindMapSpatialReference` checks that the definition exists. For an unbound Map it can bind the registered definition; for a Map on the built-in default it can replace that binding after the old-default/content checks. It does not reject a profile-bearing candidate at the persistence boundary.

The current Domain-level text in FIX-01 says production `RegisterDefinition`, `BindInitial` and `AdoptDefinition` reject profile-bearing candidates. It does not explicitly require the three public persistence operations themselves to reject such calls and re-enforce the rule inside the committing transaction. That leaves an alternate call path around the intended gate.

**Required correction**

The normative contract must state all of the following:

- Production `InsertSpatialReferenceDefinition` rejects profile-bearing definitions until the adoption gate is enabled; any fixture-only seeding must use an internal test-only path unavailable to production callers.
- `BindMapSpatialReference` is NULL-binding-only under the amended lifecycle and the SQLite transaction rejects a profile-bearing target definition, even when called directly through the persistence port.
- `AdoptMapSpatialReference` rejects every profile-bearing candidate in the committing transaction until the full r10 gate is enabled. After enablement, that same transaction—not only the Domain service—must validate the complete profile, provenance, exact active-Extent revision, frame equivalence and empty-Map predicate before insert/rebind.
- The Domain service and SQLite transaction both enforce these restrictions. The database port cannot be treated as trusted merely because normal Application code is expected to call the Domain service.
- Tests cover direct persistence-port calls as well as Domain services: insert-only, direct BindMapSpatialReference, direct AdoptMapSpatialReference, service→port paths, and attempts to stage then bind a candidate. Verify rejection leaves no definition, binding or fingerprint mutation.

This is P1 because it is a bypass of the primary safety gate for a formally invalid coordinate policy.

### RV2-02 — Neutral Scene Polygon stroke width is not exactly binary64-representable (P2)

**Affected contract:** DESIGN-SCENE §21.1–§21.2.

§21.1 claims every numeric constant in the palette is exactly representable in IEEE-754 binary64. The Polygon row specifies `StrokeWidth = 0.20`. The rational number 0.2 = 1/5 has no finite binary representation, so the binary64 value is an approximation. The Point and Line widths of 0.25 and the marker radius 1.0 are exactly representable.

**Required correction:** prefer changing Polygon StrokeWidth to 0.25 so all style dimensions remain exact dyadic values and the statement in §21.1 remains true. Alternatively, explicitly pin the IEEE-754 binary64 bit pattern for 0.20 and change the prose to say that it is the correctly rounded binary64 value, not exactly representable.

The style mapping otherwise aligns with the existing SceneStyle invariants: stroked items have positive width, Point has positive marker radius, and Line/Polygon marker radius is zero. Existing SceneContentFingerprint encodes all four style fields, so pinning the value is required for deterministic content identity.

### RV2-03 — Provenance field name conflates Q with q (P2)

**Affected contract:** DESIGN-EXTENT §8.1–§8.3 and §23.3–§23.5.

The numeric contract uses:
- uppercase `Q` = `MaximumAbsoluteQuantizationError = t/10 = s/20`;
- lowercase `q` = decimal grid quantum `10^-p*`.

The new schema names the derived maximum absolute quantization error `derivation.q`, and the prose defines it as `t/10`. Although the field prose explains the intended value, the key itself contradicts the established symbol vocabulary and can be read as the grid quantum. This is especially dangerous because `q` is also used in the advisory threshold and p-grid semantics.

**Required correction:** rename the JSON key to an unambiguous name, preferably `maximumAbsoluteQuantizationError`, and update the example, field semantics, cross-field validation, taskbook and report. The grid quantum remains derivable as `10^-decimalPlaces`; it need not be duplicated in provenance unless there is a separate explicit reason.

### RV2-04 — DESIGN-EXTENT revision header is stale (P2)

**Affected contract:** DESIGN-EXTENT header.

The first header line says revision r11, but its Status still says `READY FOR INDEPENDENT DESIGN REVIEW (r10)` and its Work package field points to the original r10 branch `docs/extent-n2-n3-contract-sync-r1`. The document is now being reviewed as part of the consolidated branch after FIX-01. This metadata is misleading and makes it difficult to identify the current review disposition.

**Required correction:** update the current header status and branch/work-package provenance to the consolidated branch and current review gate. Preserve §22 as the historical r10 sign-off record; do not rewrite its historical evidence.

## 4. Areas rechecked and accepted

1. **RV-01 closure:** master `MapRules.CreateMap` creates a Map-specific default LocalCartesian definition and assigns its ID to `MapRecord.SpatialReferenceId` in the creation plan. `CreateDefaultLocalCartesian` sets LocalCartesian, world-unit, XY, dimension 2, WrapBehavior.None, empty valid-domain object and no profile. The FIX-01 normal-creation amendment is consistent with this source.
2. **Coordinate-frame equivalence:** the r9 `ValidateCoordinateFrameEquivalence` compares kind, unit, axis, dimension, wrap, vertical reference, valid domain, definition parameters and measurement capabilities. FIX-01 preserves this frame boundary and correctly treats Extent as an interpretation fact even though it is not an Asset/content-predicate member.
3. **Extent numeric model:** the exact `s → t → Q → p*` derivation, Q1/Q2, Gate M rational comparison, B3 and B4′ remain internally consistent. RV2-03 is a schema naming defect, not a rejection of the numeric decisions.
4. **Provenance structure:** fixed object shape, closed source vocabulary, canonical decimal strings, duplicate/unknown-key rejection, active-revision snapshot and Gate M recomputation are useful and directionally correct once RV2-03 is corrected.
5. **Scene model:** the neutral palette is independent of Theme, uses existing SceneStyle fields, and preserves the current SceneItem/fingerprint schema. RV2-02 is limited to the Polygon width representation claim/value.

## 5. Verification limits

- Source review was performed by fetching the exact master and r9 branch files listed above.
- No local checkout was available in this review workflow; `git diff --check` is not claimed.
- No build, Domain test, real-SQLite test or Windows/macOS CI run was performed.
- Existing SIGNOFF-01 fixture/platform evidence is inherited and was not rerun.
- No repository files were modified by the review itself.

## 6. Required next action

Execute `DESIGN-EXTENT-SCENE-R10-FIX-02` serially on `docs/extent-n2-n3-contracts-consolidated`:

1. Close the persistence-port bypass with explicit Domain + SQLite transaction gates and direct-port acceptance tests.
2. Change the Polygon neutral stroke width to an exactly representable binary64 value (recommended 0.25).
3. Rename `derivation.q` to `derivation.maximumAbsoluteQuantizationError` throughout the schema and validation text.
4. Correct DESIGN-EXTENT r11 header metadata.
5. Update `plan.md` and produce a FIX-02 taskbook/report.
6. Repeat independent review against the exact resulting HEAD.

Until the next independent review accepts the contracts: no master merge, no MAP-EXTENT-01, no PROFILE-ADOPTION-01, and Theme remains deferred.

**Final result: CHANGES REQUESTED — 1 P1 + 3 P2.**
