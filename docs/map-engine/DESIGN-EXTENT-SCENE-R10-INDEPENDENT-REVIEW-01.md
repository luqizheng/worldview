# DESIGN-EXTENT / DESIGN-SCENE r10 — Independent Review 01

**Review result: CHANGES REQUESTED**  
**Review baseline:** `master` = `be78741f29e7c46ddca1fdc1a19d4ea7b47bb08b`  
**Reviewed contract branch:** `docs/extent-n2-n3-contracts-consolidated`  
**Reviewed HEAD:** `4145e24e4bc94e79608d495bf4891c00d26fab75`  
**Review date:** 2026-12-01

## 1. Scope and method

Reviewed the consolidated DESIGN-EXTENT r10, DESIGN-SCENE r10, Map Space / Spatial Reference Ownership V1, the N2/N3 contract-sync taskbook and delivery report. Cross-checked the normative dependencies ME-01-04, ME-05-04, P2-09-25, FOUNDATION-01B, PRA-01 M1 Profile and Renderer Contract. Re-read the Map creation and Spatial Reference binding/adoption source on the stated baseline and the r9 adoption implementation on `design/extent-n2-n3-product-decisions`.

The consolidated branch is design-only relative to master: five normative contract/taskbook/report files plus `plan.md` (the sign-off workflow is excluded). No production code or migrations are included.

## 2. Blocking findings

### RV-01 — Initial Map Spatial Reference state contradicts the Extent contract

**Severity: P1 — contract contradiction**

- Ownership V1 §7 says a newly created Map is initially unconfigured with `spatial_reference_id = NULL`.
- DESIGN-EXTENT r10 §5.8 says Map creation is unchanged and the built-in LocalCartesian reference remains bound, with no precision profile.
- The implementation at the declared master baseline confirms the latter: `MapRules.CreateMap` calls `SpatialReferenceRules.CreateDefaultLocalCartesian`, puts that definition in `MapCreationPlan.DefaultSpatialReference`, and sets `Map.SpatialReferenceId = spatialReference.SpatialReferenceId`.

These cannot all be normative. This affects whether a new Map can declare Extent immediately and which path is responsible for initial configuration.

**Required correction:** make Ownership V1 §7 explicit that normal Map creation atomically creates and binds its built-in LocalCartesian / XY / world-unit definition with no precision profile. Reserve NULL only for a deliberately unconfigured state if such a state is actually supported. Clarify that `BindInitial` is not the normal Map-creation path.

### RV-02 — BindInitial can bypass coordinate-frame invariance and reinterpret a declared Extent

**Severity: P1 — coordinate interpretation can silently change**

The r9 ownership text and implementation leave `BindInitial` able to replace a built-in-default binding with any already-registered definition. The persistence path checks that the current definition is the built-in default and that its existing content predicate is empty, but it does not compare the candidate's coordinate frame with the current frame.

DESIGN-EXTENT §5.4 and invariant 6 say Extent is interpreted under the active Spatial Reference and no implicit conversion occurs. Ownership V1 §7 excludes a declared Extent from the coordinate-bearing-content predicate. Consequently, after MAP-EXTENT-01 adds Extent state, a Map with a declared Extent but no Objects / geometry Assets / Field Datasets can still pass the current `BindInitial` replacement path and reinterpret those four historical decimal edges under a different unit or axis.

The contract already records the missing BindInitial frame check as an open residual in DESIGN-EXTENT §16.5; r10 does not close it.

**Required correction:** make the binding lifecycle fail-closed. Prefer restricting `BindInitial` to a genuinely unbound Map only. Any replacement of an existing binding must use the atomic adoption/conversion path and enforce coordinate-frame equivalence; if a frame-changing initial setup is intentionally supported, it must be prohibited once an Extent exists or explicitly convert/re-declare that Extent. Add Domain and real-SQLite tests for a declared-Extent-only Map.

### RV-03 — The implemented AdoptDefinition entry point is not yet the r10 Profile Adoption gate

**Severity: P1 — invalid precision profiles can be bound**

On `design/extent-n2-n3-product-decisions`, `MapSpatialReferenceService.AdoptDefinition` currently normalizes the candidate with `SpatialReferenceRules.Create` and then calls the atomic persistence operation. `SpatialReferenceRules.NormalizeAndValidate` checks only generic profile presence, identifier, matching unit/axis, enum validity and positivity. It does not enforce the r10 derivation, ToEven-only policy, `decimal-fixed/<p*>`, Gates Q1/Q2/M, Extent snapshot, structured adoption provenance or decimal-string fingerprint encoding.

The existing adoption tests demonstrate the gap: they use `NumericRepresentation = "decimal"` and arbitrary provenance such as `{"source":"test-fixture"}`, and adoption succeeds. Once bound, a non-null profile can satisfy the current first-slice profile-presence gate. This is not the production Profile Adoption defined by r10.

The documents say full Profile Adoption is a future package, but the existing method name and callable code path already perform a profile-bearing adoption without that gate.

**Required correction:** before the r9 source branch is integrated, make the existing entry point fail closed for profile-bearing candidates unless the complete r10 validator and Extent revision recheck are present. Do not allow `RegisterDefinition` + `BindInitial` to become an alternate route for installing a production profile. Keep test-local profiles confined to test databases. Add negative tests proving every public binding path rejects an invalid or unvalidated profile.

## 3. Non-blocking design gaps

### RV-04 — Adoption provenance has required contents but no pinned schema

**Severity: P2**

DESIGN-EXTENT §8.1 and Ownership V1 §4.2 enumerate the provenance facts, but do not define a versioned JSON schema with exact keys/types, the allowed representation of the author-input source, Gate M evidence fields, unknown-field policy, or cross-field validation rules. “Structured provenance validation” cannot be implemented deterministically from a list of semantic contents alone.

**Recommended correction:** define a versioned `profile-adoption/v1` provenance object before PROFILE-ADOPTION-01. Pin required keys, types, allowed source vocabulary, canonical decimal-string fields, derivation-rule identifier, Extent revision identity, Gate M operands/result, unknown-key handling and cross-field consistency. Do not infer these as existing fields; add them as a new normative schema.

### RV-05 — The neutral content-style baseline is not concretely specified

**Severity: P2**

DESIGN-SCENE §5.7 says the projection assigns a built-in neutral style baseline with a “documented v1 content palette”, but the Scene contract does not pin the actual per-kind colors, stroke widths, marker radii or defaults. SceneContentFingerprint includes the style block, so different reasonable implementations can produce different scene output and fingerprints for identical Domain inputs.

Theme V0.3 cannot silently fill this gap: it is based on older Scene r8, is not accepted, and its C-13 background ItemId coordination remains OPEN. Theme is also deliberately deferred in the current plan.

**Recommended correction:** pin a minimal theme-independent neutral style mapping in DESIGN-SCENE before WP-40-B1. Keep Theme free to replace the style source later without changing the Scene schema.

## 4. Checks that passed

The following parts were internally consistent in the reviewed text:

1. N2/N3 supersession is correctly scoped to V1 LocalCartesian: author supplies (s); (t=s/2); (Q=t/10=s/20); ToEven and exact (p^*). The earlier Extent-derived selection wording in ME-05-04 §5.1 / P2-09-25 §5 is explicitly superseded for this specialization; the (Q le t/10) error-budget constraint is preserved as equality. Geographic angular/ground-error policy remains deferred.
2. Gate M (t ge 10uM) is equivalent to (uM le Q) under (Q=t/10), and the integer/rational comparison form is consistent. Equality acceptance is explicit.
3. B3 Decimal coefficient/scale representability, B4′ per-coordinate publication checks and Gate M are kept distinct. Extent is not made a geometry valid domain; N6 remains advisory-only.
4. Extent as complete per-revision Initial State, the v1/v2/v3 closed composition set, v3 extent fingerprint coverage, and v2 extent-less revision semantics are coherent in the current contract text.
5. DESIGN-SCENE consumes the numeric model by reference, keeps GeometryBounds/RenderBounds distinct from Map Extent, and separates SceneContentIdentity from viewport generation. No conflicting SceneItem/SCID/SCN byte changes were introduced by r10.
6. The M1 Profile §3.2 amendment, Windows/macOS Guid byte verification and Theme C-13 are accurately recorded as outstanding gates rather than claimed complete.

## 5. Required disposition and next sequence

This review does **not** accept the r10 design baseline. Do not merge the consolidated branch into master and do not start MAP-EXTENT-01 yet.

Resolve in this order, as one serial design-fix package:

1. Correct the initial Spatial Reference binding statement (RV-01).
2. Close the BindInitial frame/Extent bypass (RV-02) and pin tests.
3. Explicitly keep the r9 Profile-bearing adoption route fail-closed until r10 validation exists (RV-03).
4. Pin the structured provenance schema (RV-04).
5. Pin the neutral Scene style baseline (RV-05).

Then run a second independent review against the revised contract and exact source head. Only after acceptance may MAP-EXTENT-01 begin. Theme remains deferred; C-13 and macOS verification are separate Theme admission gates.

**Final disposition: CHANGES REQUESTED — 3 P1, 2 P2. No merge authorized by this review.**
