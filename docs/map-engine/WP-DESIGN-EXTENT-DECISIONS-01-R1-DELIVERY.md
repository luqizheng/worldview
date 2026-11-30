# WP-DESIGN-EXTENT-DECISIONS-01-R1 — Delivery Report

- Status: READY FOR INDEPENDENT REVIEW
- Date: 2026-11-30
- Branch: `design/extent-scene-contracts`
- Parent baseline: `bd2cd45d5fabf0eb01608f8cb9fb387bb06a4e8c`
- Contract revision commits: `61e07c42158823c5b3223f922120222385515b5f` (lifecycle) and `0184c037c367fa0e7b621a1ccf1db7a98327774a` (derivation provenance)
- Scope: N4 lifecycle clarification only; no production implementation.

## 1. Purpose

R1 resolves the lifecycle ambiguity identified in the independent review of N4 (Option B). It distinguishes first Profile adoption on a Map without coordinate-bearing formal content from a Spatial Reference definition change after such content exists, and defines the effect of later Extent changes/clearing on an already-adopted Profile.

## 2. Normative decisions added

### 2.1 First adoption before coordinate-bearing content

A Map with a declared valid Extent and no coordinate-bearing formal content may adopt its first precision Profile through the existing FOUNDATION-01A pre-content `MapSpatialReferenceService.BindInitial` path.

For this gate, coordinate-bearing formal content means Map Objects, Initial State members referencing coordinate-bearing Assets, or Field Datasets. The Extent revision itself is not coordinate-bearing content.

The operation creates a new immutable Map-specific Spatial Reference definition version containing the Profile and replaces the built-in default binding atomically. No geometry conversion, Asset rewrite or content-history rewrite is required.

### 2.2 Definition change after coordinate-bearing content

Once coordinate-bearing formal content exists, `BindInitial` is not eligible. Changing the definition/Profile requires a separate conversion workflow. That workflow must transform and re-publish affected immutable Assets, preserve revision/manifest provenance, and define partial-failure recovery.

That post-content conversion workflow is not implemented. Until it exists, post-content re-adoption remains unavailable and fails closed. A Map FK rebind alone is explicitly not a coordinate conversion.

### 2.3 Extent change or clear after adoption

The adopted Profile is an immutable snapshot of its derivation inputs at adoption time: the exact declared Extent and the selected smallest-meaningful-feature-size assumption.

Later Extent declare/change/clear operations affect only the Map Initial State revision chain. They do not mutate or automatically replace the Spatial Reference definition, fingerprint, Profile, Assets or historical revisions. Clearing Extent does not clear the adopted Profile. No automatic re-derivation or implicit rebind occurs.

If changed Extent/feature-size assumptions warrant a different Profile, the user must explicitly request re-adoption:
- before coordinate-bearing content: use the pre-content adoption path;
- after coordinate-bearing content: use the post-content conversion workflow;
- with no declared Extent: adoption is unavailable until an Extent is declared.

Extent Undo/Redo never changes the Spatial Reference binding/Profile. A valid binding change never rewrites Extent history.

## 3. Contract locations changed

Only `docs/map-engine/DESIGN-EXTENT-contract-v0.1.md` was changed in the contract revision.

- §5.7: split pre-content first adoption from post-content conversion; make Profile provenance immutable and Map-specific.
- §20.3: add explicit lifecycle rules and acceptance scenarios for first adoption, post-content fail-closed behavior, Extent change/clear, explicit re-adoption, Undo/Redo independence, and immutable derivation provenance.
- §15 item 7: correct the dependency statement so post-content conversion is not incorrectly required for first adoption.
- N1, N5 and N6 dispositions and all N2/N3 numeric gates remain unchanged.
- No arithmetic algorithm, fixture, numeric value, test vector or implementation contract outside the N4 lifecycle wording was changed.

## 4. Review finding disposition

| Prior finding | R1 disposition |
|---|---|
| Empty Map cannot adopt Profile without a conversion workflow | Resolved: declared Extent + no coordinate-bearing content uses existing pre-content `BindInitial`; no geometry conversion |
| Existing content requires conversion | Resolved: explicit post-content conversion gate; unavailable until separately implemented |
| Extent change/clear may silently invalidate or mutate Profile | Resolved: adopted Profile remains immutable with adoption-time provenance; Extent edits do not rebind |
| Re-adoption semantics unspecified | Resolved: explicit user-requested re-adoption, gated by content state |
| Extent Undo/Redo could be confused with Profile lifecycle | Resolved: independent histories/binding; no implicit coupling |

## 5. Files and implementation scope

- Modified: `docs/map-engine/DESIGN-EXTENT-contract-v0.1.md`
- Added: this delivery report
- Not modified: `plan.md`, DESIGN-SCENE, FOUNDATION contracts, source code, database schema, migrations, tests, project configuration.
- No PR created; no merge performed; master untouched.
- WP-40-B1 remains frozen.
- No N2/N3 numeric values adopted; no platform fixture runs are claimed by this design-only R1.

## 6. Required independent review

Review the actual branch diff and confirm:
1. First adoption path is consistent with FOUNDATION-01A §4 and is limited to pre-content binding.
2. Declared Extent is a derivation input, but the Extent revision itself is not coordinate-bearing content.
3. Post-content definition change cannot bypass the not-yet-implemented conversion workflow.
4. Extent mutation/clear and Undo/Redo do not implicitly mutate the immutable Profile/Spatial Reference binding.
5. N1/N5/N6 and N2/N3 gates remain unchanged.
6. The branch contains only the scoped contract clarification and this report.

R1 is a documentation/design correction only. It does not authorize implementation, adoption of numeric Profile values, WP-40-B1, PR creation or merge.
