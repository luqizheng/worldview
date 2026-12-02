# WP-40-B1 I3 Independent Technical Review 01

- Date: 2026-12-02
- Repository: https://github.com/luqizheng/worldview
- PR: #80 — https://github.com/luqizheng/worldview/pull/80
- Reviewed branch: `feat/wp-40-b1-i3-presentation-scid2-scene-model`
- Exact reviewed HEAD: `14485074deb869e6bc6b62ff606fb751380ccdda`
- Base: `acfda8617623034a095da7a5943acf51f14893ae`
- Design authority: `DESIGN-SCENE-contract-v0.1.md` revision r14; WP-40-B1 R13 Implementation Taskbook
- CI: workflow run #979 (`46851159818`), exact HEAD above; Windows Debug and Windows Release both SUCCESS, including Restore, Build and Test. macOS matrix is temporarily disabled by explicit product-owner decision and is not a current gate.

## Review scope

Reviewed the complete PR diff (17 files): Presentation SCID/2 canonicalization and context factory; immutable scene geometry/style/fingerprint/item models; snapshot identity/bounds/diagnostics; the existing blank-scene assembler boundary; corresponding Presentation tests; the temporary Windows-only CI matrix; and the plan/taskbook/PR policy updates.

No I4 content projection assembler, I5 publisher/coordinator or Desktop refresh, I6 renderer, database/schema/migration, new project/assembly, or concurrency infrastructure was introduced.

## Contract checks

1. **SCID/2 identity** — schema version participates in equality; canonical bytes use the required field order, `Guid.ToByteArray()` representation, explicit little-endian integers, strict UTF-8 with 1..65,535-byte limits and no Unicode normalization, raw lowercase SHA-256 Spatial Reference fingerprint bytes, and exclude ViewportGeneration. Project/Map and Project/SR ownership checks are performed before encoding. Current content context remains `WorldStateRevision.NotEvaluated`; assembler version 3 is explicit.
2. **SCID/1 preservation** — production SCID/1 remains restricted to the source-free blank-scene assembler-v1 path. The active blank vector and historical SCID-V1..V4 fixtures are retained as tests; historical Evaluated vectors are test-only reference encoders.
3. **Context fingerprint** — schema-1 canonicalization is not changed. Generation 7/8 pinned vectors are retained and remain viewport-sensitive while SCID/2 is viewport-generation independent.
4. **Per-item fingerprint** — the existing byte format and SCN-V1/V2/V3 vectors remain unchanged. SHA-256 canonical encoding covers the required geometry/style fields, strict background token encoding, little-endian fields and negative-zero normalization. FNV-1a 64-bit folding is applied to all 32 digest bytes.
5. **Scene model immutability and equality** — geometry collections are defensively copied into immutable arrays; public collection surfaces are read-only; geometry container classes retain reference equality; SceneContentItem equality is runtime type + ItemId + ContentFingerprint; BlankBackgroundItem record value semantics are preserved. Item IDs follow the required deterministic provenance composite format.
6. **Style and fail-closed validation** — STYLE-01 RGBA values and map-space dimensions match r14. Point requires positive marker radius and visible fill/stroke; Line requires stroke and rejects fill/marker radius; Polygon requires visible fill or stroke and no marker radius. The P2 no-visible-ink cases identified in the earlier review are rejected and have negative tests.
7. **Bounds** — GeometryBounds are coordinate-derived; RenderBounds expand by the correct per-kind ink margin; `Expand(0)` is exact identity; positive expansion uses outward rounding; negative/non-finite margins and invalid bounds reject; Empty/Union and snapshot aggregation follow the contract.
8. **Snapshot boundary** — snapshot requires a valid identity and matching schema for assembler v1/v3, computes content-only bounds and per-kind diagnostics, and keeps presentation-only background items out of content bounds. The existing SceneAssembler remains blank-only v1; content assembly is correctly deferred to I4.
9. **Scope and platform policy** — the diff does not add persistence, schema changes, renderer or Desktop orchestration, or distributed/multi-user concurrency. The workflow matrix now runs Windows Debug and Release only; macOS remains a supported product target but its CI is explicitly deferred.

## Findings

- P0: None.
- P1: None.
- P2: None.

The prior P2 finding (invisible Point/Line styles could produce valid fingerprints and render bounds) is fixed in commit `4a179782acc5290bfc534ebe10ca91fcb77c2cd4`; regression tests are present in the reviewed HEAD.

## Disposition

**ACCEPTED — I3 implementation and technical review are complete for the bounded I3 scope.**

Windows Debug/Release CI is green on the exact reviewed HEAD. macOS CI is not a blocking gate under the current product-owner policy and remains a deferred platform-validation item.

I3 is not merged by this review. PR #80 remains open/Draft pending explicit product-owner merge authorization. I4 remains blocked until I3 is integrated into master.
