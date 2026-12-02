# WP-40-B1 STYLE-01 Neutral Palette Amendment — Independent Review 01

- Date: 2026-12-02
- Reviewed branch: `docs/wp-40-b1-style-01-neutral-palette`
- Base: PR #73 head `a885d59767d0e708ac419f9fa7b8301f8b7c3aa7`
- Scope: DESIGN-SCENE r14 §5.7, R13 implementation taskbook STYLE-01/G2/test updates, and `plan.md` status alignment.
- Review type: focused independent technical review of the product-approved style decision and its contract/taskbook integration; not a review of the full DESIGN-EXTENT / DESIGN-SCENE / Ownership contract set.

## 1. Decision under review

The product owner approved the recommended `BuiltinNeutralStyle/v1` neutral palette. The amendment must turn the approval into exact, renderer-independent normative values without changing r13 identity semantics, SceneItem schema, content fingerprints, SCID vectors or assembler/result versions.

## 2. Verified contract values

| Content item | Fill RGBA | Stroke RGBA | Stroke width | Marker radius |
|---|---|---|---:|---:|
| POI Point | (231, 184, 91, 255) | (70, 82, 94, 255) | 0.30 map units | 1.25 map units |
| River Line | none | (86, 140, 175, 255) | 0.55 map units | 0 |
| Landmass Polygon | (213, 222, 208, 255) | (122, 135, 116, 255) | 0.35 map units | 0 |

All colors are opaque sRGB byte tuples; dimensions use Map-space units. River has no fill. Non-point marker radius is zero. The style table is mapped to the corresponding stable content type/role. V1 explicitly excludes labels, textures, patterns, shadows, interaction variants and zoom-dependent style changes.

## 3. Review checks

- [x] Exact values are present as both hex and RGBA in DESIGN-SCENE r14 §5.7; the legacy compact table and construction rules in §21.2/§21.3 are reconciled to the same values.
- [x] Alpha behavior is explicit (A=255 for every specified color).
- [x] Null fill and zero non-point marker radius are explicit and consistent with SceneStyle's existing value shape.
- [x] Stroke widths and marker radius are explicitly Map-space units, consistent with §5.7's existing zoom-scaling rule.
- [x] The table covers all three first-slice item types and does not borrow demo fixture colors.
- [x] No new style authority, registry, schema field, project/assembly, persistence, or runtime dependency is introduced.
- [x] No changes are made to SCID/1, SCID/2, ContextFingerprint schema 1, SceneItem content fingerprint schema, content assembler v3 or content result schema 2.
- [x] Taskbook G2 and required palette tests now reference the exact contract values.
- [x] G3 remains an independent explicit implementation-authorization gate; approving the palette does not authorize production code.
- [x] The prior §21.2 palette conflict and stale r13 contract footer status are corrected; the contract header/footer, taskbook and `plan.md` consistently keep only G3 as the remaining implementation blocker.

## 4. Findings

No P0, P1 or P2 findings.

No P3 finding requiring a change was identified within this focused amendment scope.

## 5. Disposition

**ACCEPTED — STYLE-01 PALETTE AMENDMENT.**

This acceptance covers only the exact V1 style palette and its taskbook/roadmap integration. It does not constitute combined DESIGN-EXTENT / DESIGN-SCENE / Ownership acceptance, production implementation authorization, PR merge authorization, or a claim that code/tests/CI have run.

## 6. Next gate

G0 (source re-audit), G1 (implementation taskbook review) and G2 (STYLE-01) are satisfied. WP-40-B1 production implementation remains **BLOCKED pending explicit G3 product-owner authorization**. Once authorized, implementation must follow the accepted taskbook serially from I1 through I7.
