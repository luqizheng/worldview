# WP-DESIGN-EXTENT-N2-N3-CONTRACT-SYNC-01 — Delivery Report

**Status: READY FOR INDEPENDENT DESIGN REVIEW**

## 1. Objective and boundary

Promote the accepted N2/N3 product decisions and SIGNOFF-01 evidence into the normative DESIGN-EXTENT contract, align Spatial Reference ownership and DESIGN-SCENE dependencies, and make the remaining production Profile Adoption prerequisite explicit.

PR #59 was merged into `design/extent-n2-n3-product-decisions` at merge commit `967866162f7cf3c72fe53f6f7d9d0b40f7133254`. This package is based on that branch and targets the same branch, not `master`.

The taskbook explicitly prohibits creating a PR, merging, changing `master`, or modifying `plan.md`. Those boundaries were followed. The roadmap remains unchanged and must be reconciled in a separate step after independent acceptance.

## 2. Baseline and delivery

| Item | Value |
|---|---|
| Base branch | `design/extent-n2-n3-product-decisions` |
| Base SHA | `967866162f7cf3c72fe53f6f7d9d0b40f7133254` |
| Work branch | `docs/extent-n2-n3-contract-sync-r1` |
| Final content HEAD before report finalization | `1c912b0b07a4d800734622470d97d562b1e17f68` (this report-only update follows; the containing commit is the branch HEAD at handoff) |
| Scope | Three normative design contracts, taskbook and this report |
| PR | Not created, as required by taskbook §8 |

## 3. Normative decisions synchronized

### N2 — precision policy

- V1 LocalCartesian adopts L0: no World/Region/Locality/Site scale tiers and no implicit default profile.
- The author supplies positive `s` per Map.
- Derive `t=s/2` exactly. The result must be a positive `System.Decimal` whose normalized scale is at most 27.
- Derive `Q=t/10=s/20` exactly. Gate Q1 requires a representable Decimal value (normalized scale ≤28 and coefficient magnitude ≤ `2^96−1`).
- The Extent does not derive `s`, `t`, `Q` or `p*`; it is required for Adoption, supplies Gate M and is captured in immutable provenance.
- No rounding, truncation, saturation or automatic correction is permitted during profile derivation.

### N3 — rounding and numeric representation

- V1 uses `.NET MidpointRounding.ToEven` only.
- `q=10^-p`, `e_q=q/2`, and `p*=min{p∈[0,28] : 2·Q·10^p≥1}`, evaluated using exact integer arithmetic.
- The representation token is exactly `decimal-fixed/<p*>`; Gate Q2 requires `p*≤28`.
- Other rounding modes are not valid V1 profile choices.

### Extent capability coverage

- Profile Adoption requires a declared, valid Extent.
- Let `M=max(|MinX|,|MinY|,|MaxX|,|MaxY|)` and `u=2^-53`. Gate M accepts iff `t≥10·u·M`; equality accepts.
- The comparison is exact rational/integer arithmetic. Failure rejects before a new definition is inserted or a Map binding is changed.
- Gate M guarantees that every coordinate within the declared Extent satisfies B4′. It does **not** make Extent a geometry legal domain; coordinates outside it remain subject to independent B3/B4′ checks.

## 4. Files changed

| File | Change |
|---|---|
| `docs/map-engine/DESIGN-EXTENT-contract-v0.1.md` | r10: adopted L0, exact `s→t→Q→p*`, ToEven, Gates Q1/Q2/M; corrected N4's Extent role; clarified upstream supersession, normative status, error handling and downstream implementation gates. |
| `docs/architecture/core-domain/map-spatial-reference-ownership-contract-v1.md` | Recorded r10 alignment; clarified Map-specific immutable provenance, Gate M and canonical decimal-string fingerprint requirements; explicitly made Map Extent state/schema/operations a prerequisite to Profile Adoption. Existing empty-Map adoption/readoption lifecycle remains unchanged. |
| `docs/map-engine/DESIGN-SCENE-contract-v0.1.md` | r10 dependency/evidence clarification: references DESIGN-EXTENT r10, adds Map Extent → Profile Adoption → WP-40-B1 sequencing, and accurately records that Windows/macOS `Guid.ToByteArray()` verification remains outstanding. Scene schema, identity encodings and vectors unchanged. |
| `docs/map-engine/WP-DESIGN-EXTENT-N2-N3-CONTRACT-SYNC-01.md` | Governing execution taskbook. |
| `docs/map-engine/WP-DESIGN-EXTENT-N2-N3-CONTRACT-SYNC-01-REPORT.md` | This delivery report. |

No `plan.md`, production source, test source, database, migration, research fixture, verifier or CI workflow was modified.

## 5. Upstream contract conflict review

The previous LocalCartesian profile-selection wording in ME-05-04 §5.1 and P2-09-25 §5 described choosing the profile from the declared world Extent and smallest meaningful feature size. That source-of-selection wording conflicts with the signed L0 decision.

DESIGN-EXTENT r10 §5.7 and §20.3 explicitly supersede that selection-source wording for V1 LocalCartesian:

- The author supplies `s`; the Extent does not choose precision values.
- The Extent is an Adoption precondition, Gate M input and provenance snapshot.
- P2-09-25's quantitative error-budget requirement `Q≤t/10` is preserved exactly as `Q=t/10`.
- Geographic angular precision and ground-error guidance remain separate and deferred under N5.

The upstream documents were not modified. Taskbook §5 requires product-owner approval before expanding the task scope to edit them.

## 6. Provenance and fingerprint exactness

The normative contract requires the existing `SpatialReferenceDefinitionRecord.ProvenanceJson` to carry the source Map identity, source Extent revision and exact four edges, author-supplied `s`, derived `t/Q`, rounding mode, `p*`, NumericRepresentation, derivation-rule identity and Gate M inputs/result. It is immutable and bound to the new Map-specific definition identity.

All System.Decimal values in provenance, fingerprint payloads and invariant TEXT persistence must use canonical decimal JSON strings / canonical fixed-point text, not JSON numbers or runtime-dependent numeric formatting. The canonical form is derived from the exact sign/coefficient/scale tuple, with redundant zeros removed, no exponent, no leading plus and negative zero represented as `"0"`. JCS canonicalizes the surrounding JSON structure; SHA-256 covers the canonical UTF-8 bytes.

**Important implementation gaps remain open:** source review of master confirms that `SpatialReferenceRules.ComputeFingerprint` already includes the complete `ProvenanceJson` object in the fingerprint payload, but serializes the three Profile Decimal members as JSON numbers before JCS. The SQLite adapter's current `FormatDecimal` helper uses `decimal.ToString("G29", CultureInfo.InvariantCulture)`, not the explicit fixed-point canonical formatter required by DESIGN-EXTENT §8.1. Profile Adoption must remain blocked until:

1. The three Profile Decimal values are encoded as canonical decimal JSON strings.
2. Every decimal-bearing provenance value is validated and encoded as a canonical decimal JSON string (the complete ProvenanceJson remains included in the fingerprint; it is not a missing payload member).
3. SQLite invariant TEXT persistence uses the same dedicated exact fixed-point formatter defined in DESIGN-EXTENT §8.1.
4. Distinct Decimal values that collapse to the same binary64 value produce different fingerprints.
5. Equivalent decimal lexemes (for example `1.2300` and `1.23`) normalize to the same fingerprint and persisted text.

No code was changed in this package and no claim is made that these implementation gaps have already been fixed. There is no legacy fingerprint compatibility path because the project has no production Profile-bearing data.

## 7. Spatial Reference ownership and Scene alignment

- Spatial Reference ownership remains with the immutable definition; each adoption creates a new Map-specific immutable definition version.
- `BindInitial` remains the initial-configuration path. First adoption and empty-Map readoption use the existing atomic `AdoptDefinition` / `AdoptMapSpatialReference` lifecycle.
- Coordinate-frame equivalence, the coordinate-bearing-content predicate, transaction atomicity, immutable historical definitions and post-content conversion fail-closed behavior remain unchanged.
- Later Extent edits, clearing and Undo/Redo do not rewrite adopted provenance or the definition fingerprint.
- DESIGN-SCENE consumes the numeric model by reference and does not duplicate `s/t/Q/p*`, rounding, Gate M, B3 or B4′.
- The implementation sequence is Map Extent schema/operations/read model → Profile Adoption → WP-40-B1. The M1 Profile §3.2 amendment remains PROPOSED — NOT APPLIED and is an additional WP-40-B1 hard precondition.
- SCID/SCN identity encodings and vectors are unchanged; Windows/macOS Debug/Release verification under SCN-019/040/043 remains outstanding and is not claimed complete by this design-only revision.
- Theme contract C-13 (ratification that `scene.item.background.neutral.v1` is a theme-agnostic background Item type identity) remains OPEN. This package deliberately does not change SceneItem identity semantics or claim Theme V0.3 acceptance.

## 8. Verification and inherited evidence

SIGNOFF-01 evidence is reused, not rerun by this contract-sync package:

- Product fixtures: 46/46.
- Independent Python derivation/cross-check: 46/46, zero disagreements.
- Real negative mutations: 23/23 detected; controls remain green.
- Research fixtures: 71/71.
- Windows Debug, Windows Release, macOS Debug and macOS Release all passed.
- Final reviewed SIGNOFF-01 run: [46560692847](https://github.com/luqizheng/worldview/actions/runs/46560692847), head `1e046ead3af09187ef7d5c2325eab3f3fdb95499`.

No new CI run was triggered for this package because taskbook §8 explicitly prohibits creating a PR. This is a documentation-only delivery; no application build or production test suite was run.

Static source review checked the N2/N3 decision ledger, SIGNOFF-01 report and fixture results, DESIGN-EXTENT r10, Spatial Reference Ownership V1 §§3/4.2/7/8/9, DESIGN-SCENE r10, the M1 Profile §3.2 precondition, Theme V0.3 C-13 status, ME-05-04 §5.1/§11 and P2-09-25 §§5/7/8/9. GitHub compare against the base branch confirms exactly five changed paths: the three named contracts, this taskbook and this report; no `plan.md`, production source, test source, database, migration, research fixture, verifier or workflow changes. A full-file scan of all five paths found no trailing whitespace or conflict markers, and all Markdown code fences are balanced. A local `git diff --check` command was not run in this remote-only workflow; this limitation is recorded rather than claiming that command ran.

## 9. Explicit non-goals and next gates

- Do not implement Profile Adoption in this package.
- Do not start or merge WP-40-B1.
- Do not change the SceneItem schema or fingerprint vectors.
- Do not change the Spatial Reference ownership model or empty-Map adoption/readoption lifecycle.
- Do not modify `master`, `plan.md`, production code, database, migrations, research fixtures, verifiers or CI workflows.
- Do not add compatibility paths for unreleased implementations.

After independent acceptance, reconcile `plan.md` in a separately scoped plan update. The implementation sequence must then be: (1) complete the separate Map Extent persistence/schema, Domain declare/change/clear operations and active-state read projection package; (2) define and execute PROFILE-ADOPTION-01, which depends on the completed Extent state and must include the decimal-string fingerprint and canonical TEXT formatter fixes with their required vectors; (3) apply and independently review the M1 Profile §3.2 amendment; (4) only after all three prerequisites are independently verified may WP-40-B1 be considered. The M1 amendment's position relative to Profile Adoption may be set in the roadmap; it must simply precede WP-40-B1. The current `plan.md` does not yet schedule the first two packages. Theme C-13 requires a separate DESIGN-SCENE owner coordination decision before Theme V0.3 can be formally accepted; it is not closed by this contract-sync package.

**Final status: READY FOR INDEPENDENT DESIGN REVIEW.** No PR or merge is part of this taskbook. WP-40-B1 remains unauthorized.
