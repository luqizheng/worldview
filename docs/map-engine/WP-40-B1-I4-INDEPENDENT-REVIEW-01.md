# WP-40-B1 I4 Independent Review 01

**Disposition: ACCEPTED**

| Field | Value |
|---|---|
| PR | [#81](https://github.com/luqizheng/worldview/pull/81) |
| Branch | \`feat/wp-40-b1-i4-content-projection-assembler-v3\` |
| Base | \`0d3b5d598e0f5857134e11df67ad8ea041d6eb78\` |
| Reviewed HEAD | \`0a0aead2f314ba2a1834bd538d47e8bfad23e4e2\` |
| CI | Windows Debug + Release, run #1012 (\`46872970443\`) |
| Findings | No P0 / P1 / P2 |

## Review scope

Second-pass review against:

- \`plan.md\` and WP-40-B1 implementation Taskbook R13 §§5.6, 5.8 and 9;
- DESIGN-SCENE r14 §§5.2–5.9, 6.1–6.2.8;
- DESIGN-EXTENT §§8.2–8.4 (exact decimal coordinate gate and B4′);
- the I2 Application immutable source/validated Asset boundary;
- the I3 SceneItem, SceneContentFingerprint, SceneContentIdentity/SCID2 and SceneSnapshot contracts.

## Verified

1. **Authority and dependency direction**
   - Projection consumes only the immutable Application source snapshot and already validated geometry payloads.
   - No database, mutable Object Definition, Object Type display name, reconstructed World State, or external mutable input is consulted.
   - The active Map Initial State identity and active Spatial Reference identity remain separate typed authorities.

2. **Closed M1 component set and fail-closed behavior**
   - Only POI \`location/point\`, River \`centerline/line_string|multi_line_string\`, and Landmass \`extent/polygon|multi_polygon\` are projected.
   - Unknown Object Types with geometry, unsupported role/family pairs, duplicate member/component identities, missing or unexpected loaded assets, mismatched manifest/envelope metadata, and invalid precision-profile admission reject the whole projection.
   - Non-Epoch HistoricalTime, WorldStateRevision other than NotEvaluated, configured projection, non-M1 coordinate semantics and unsupported style tokens are rejected.

3. **Geometry and numeric semantics**
   - Domain→Map remains identity under LocalCartesian / XY / world-unit.
   - Decimal coordinates are converted by correctly-rounded parsing of \`ExactDecimalText.Format\`; no float32 intermediate, snapping, sorting or coordinate normalization is introduced.
   - Domain remains responsible for B3/B4′ validation. Presentation rejects non-finite binary64 results.
   - Canonical multi-part and polygon order is preserved; explicit polygon closure is removed for SceneRing's implicit-closure model. No scene-level topology revalidation or curve linearization is introduced.

4. **Identity and assembly**
   - Content projection emits result schema 2 under assembler/context version 3 and carries SCID/2 plus both typed source identities; the outer result retains the exact request ContextFingerprint.
   - The assembler validates the same request fingerprint on background/content/optional results, schema, both source identities, SCID/2, item provenance, item IDs, per-item fingerprints, STYLE-01 values and deterministic Polygon→Line→Point order.
   - SceneSnapshot retains both typed source identities and independently verifies that they reproduce its SCID/2.
   - Empty content is assembled as SCID/2 with an empty geometry layer. Source-free blank-only SCID/1 remains separate.
   - Explicit optional layers follow the content layer and cannot reuse reserved layer IDs.

5. **Scope control**
   - No I5 publisher/coordinator/Desktop refresh, I6 renderer, database/schema/migration changes, new project/assembly, event bus, polling, worker pool, distributed coordination or generalized concurrency infrastructure was introduced.
   - The local single-user desktop product constraints remain intact.

## Regression coverage

The added tests cover:

- empty profile-free content projection and SCID/2 semantics;
- unsupported Object Type and missing-asset fail-closed behavior;
- exact POI Point / River Line / Landmass Polygon projection, style values, item IDs and ring closure;
- multi-line and multi-polygon canonical part/polygon order;
- successful content assembly, empty content, source identity mismatch, stale provenance, non-Epoch rejection, viewport-generation-only SCID/2 invariance, invalid schema, deterministic item ordering, optional-layer ordering and duplicate reserved layer IDs;
- retention of both source identities in assembled snapshots.

## Exact-head CI

Workflow run #1012 (\`46872970443\`) on reviewed HEAD \`0a0aead2f314ba2a1834bd538d47e8bfad23e4e2\`:

| Configuration | Restore | Build | Test |
|---|---|---|---|
| Windows Debug | PASS | PASS | PASS — 1,607 / 1,607 |
| Windows Release | PASS | PASS | PASS — 1,603 / 1,603 |

macOS CI remains temporarily disabled by explicit product-owner decision. macOS remains a supported target platform; this review does not claim macOS validation.

## Findings and disposition

No P0, P1 or P2 findings remain in the reviewed I4 scope. The initial CI-discovered test fixture/expectation defects were corrected before this reviewed HEAD and the exact-head Windows matrix passed.

**I4 implementation, regression tests, second-pass technical review and active Windows CI gates are ACCEPTED.** PR #81 remains unmerged pending explicit product-owner merge authorization. I5 remains blocked until I4 is integrated into master.
