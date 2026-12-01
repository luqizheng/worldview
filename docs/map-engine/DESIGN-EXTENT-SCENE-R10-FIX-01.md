# DESIGN-EXTENT-SCENE-R10-FIX-01 — Contract Closure Taskbook

**Status:** READY FOR SECOND INDEPENDENT DESIGN REVIEW  
**Branch:** `docs/extent-n2-n3-contracts-consolidated`  
**Scope:** Documentation-only closure of RV-01…RV-05 from Independent Review 01  
**Execution rule:** one serial work package; no parallel implementation lanes

## 1. Governing baseline

- Project execution authority: root `plan.md`.
- Review 01: `DESIGN-EXTENT-SCENE-R10-INDEPENDENT-REVIEW-01.md`, result CHANGES REQUESTED (3 P1 + 2 P2).
- Contract baseline: DESIGN-EXTENT r10, DESIGN-SCENE r10 and Map Space / Spatial Reference Ownership V1 at the consolidated branch before this fix.
- No production implementation is authorized by this taskbook.

## 2. Required dispositions

| Finding | Required normative correction | Delivery location | Status |
|---|---|---|---|
| RV-01 P1 | Normal Map creation atomically binds built-in LocalCartesian / XY / world-unit with no profile; NULL is only a deliberate unconfigured state; BindInitial is not creation | Ownership V1 §10.1 | CLOSED IN DESIGN |
| RV-02 P1 | BindInitial is NULL-only; it cannot replace built-in default or any binding. Existing binding changes require atomic frame-equivalent adoption; Extent-only state cannot be reinterpreted | Ownership V1 §§10.2–10.3, §12 | CLOSED IN DESIGN |
| RV-03 P1 | All production profile-bearing registration/binding paths fail closed until full r10 validator and active-Extent revision recheck exist | Ownership V1 §11–12; DESIGN-EXTENT §23.1/§23.5 | CLOSED IN DESIGN |
| RV-04 P2 | Pin exact versioned `profile-adoption/v1` JSON shape, required keys/types, enums, canonical decimals, unknown-key policy, cross-field validation and Gate M evidence | DESIGN-EXTENT §23.2–§23.4 | CLOSED IN DESIGN |
| RV-05 P2 | Pin theme-independent per-kind neutral style values used by projection and SceneContentFingerprint | DESIGN-SCENE §21 | CLOSED IN DESIGN |

## 3. Decisions and rationale

### 3.1 Binding lifecycle

- FOUNDATION-01A normal creation is the authoritative behavior and binds the profile-free built-in default in the Map creation transaction.
- `BindInitial` now means only NULL → bound; it never replaces an existing binding.
- Existing-binding adoption is a distinct atomic operation. Coordinate-frame equivalence is mandatory, including when the only coordinate interpretation fact is a declared Map Extent.
- Profile-bearing definitions cannot enter through registration, initial binding or adoption until the complete Profile Adoption gate is enabled.
- No compatibility route is retained for the interim r9 implementation because the project has no released users or historical business data.

### 3.2 Provenance

- V1 source vocabulary is closed to `user_input`.
- Exact decimal values are strings, never JSON numbers.
- GUID identities use lowercase canonical D form.
- The provenance object rejects unknown and duplicate keys, missing/null fields, wrong types and cross-field inconsistency.
- Gate M evidence pins M, exact unit-roundoff rational, multiplier, comparison and accepted result; validator recomputes rather than trusting recorded evidence.

### 3.3 Neutral style

- The baseline is deterministic, theme-independent and uses only the existing SceneStyle scalar fields.
- Point, Line and Polygon each have fixed RGBA values and dimensions in map units.
- Theme can replace the style source later but cannot change Scene schema or fingerprint encoding.

## 4. Verification and limitations

This is a documentation-only contract correction. The following checks are required in independent review:

1. Verify the normal Map creation path against FOUNDATION-01A and current master source.
2. Verify every binding API and persistence entry point is covered by the NULL-only / profile-free restrictions.
3. Verify the provenance shape against the r10 numeric algorithm and all current Profile/Definition record fields.
4. Verify canonical decimal rules are consistent with SQLite TEXT and fingerprint payload requirements.
5. Verify neutral style values satisfy SceneStyle validation and are all exactly representable binary64 values.
6. Verify SceneContentFingerprint continues to encode all style fields and the existing SCN-V1…V3 vectors are not changed.
7. Verify the amendment does not alter SceneItem schema, identity encoding, bounds, layer order or Theme C-13.
8. Verify `plan.md` still has one active work package and Theme remains deferred.
9. Run `git diff --check` in a local checkout if available. This remote GitHub-only authoring session cannot truthfully claim a local git command was executed.
10. Verify changed paths are limited to the three contracts, plan, this taskbook and the delivery report. No source, tests, migrations, database, fixture, verifier or workflow changes.

Inherited SIGNOFF-01 fixtures, mutations and Windows/macOS Debug/Release run are not rerun or re-certified by this documentation package.

## 5. Explicit non-goals

- No production code or tests are changed.
- No database schema or migration is changed.
- No Profile Adoption implementation begins.
- No MAP-EXTENT-01 implementation begins.
- No WP-40-B1 implementation begins.
- No Theme work begins; Theme C-13 remains a separate admission gate.
- No branch is merged or deleted.
