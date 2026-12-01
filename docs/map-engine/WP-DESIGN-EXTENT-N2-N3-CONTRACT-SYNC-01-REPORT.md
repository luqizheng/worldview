# WP-DESIGN-EXTENT-N2-N3-CONTRACT-SYNC-01 — Delivery Report

**Status: READY FOR INDEPENDENT DESIGN REVIEW**

## 1. Objective

Promote the accepted N2/N3 product decisions and SIGNOFF-01 evidence into the normative DESIGN-EXTENT contract, align the Spatial Reference ownership and DESIGN-SCENE references, and update the execution plan so implementation cannot bypass the newly confirmed Profile Adoption dependency.

PR #59 was merged into `design/extent-n2-n3-product-decisions`. This package is intentionally based on that branch and targets the same branch; it does not target or modify `master`.

## 2. Baseline and delivery

| Item | Value |
|---|---|
| Base branch | `design/extent-n2-n3-product-decisions` (includes merged PR #59) |
| Work branch | `docs/extent-n2-n3-contract-sync-r1` |
| Last contract edit before this report | `f8feb47ba97bd9318a91b75460cbec17eb8269bd` |
| Scope | Design contracts and `plan.md` only |
| PR target | `design/extent-n2-n3-product-decisions` |
| PR state | To be opened for independent review |

## 3. Normative decisions synchronized

### N2 — precision policy

- V1 adopts **L0**: no World/Region/Locality/Site tier table and no implicit default profile.
- The author supplies positive `s` per Map.
- Derive `t=s/2` exactly. The result must be a positive `System.Decimal` whose normalized scale is at most 27.
- Derive `Q=t/10=s/20) exactly. Gate Q1 requires a representable Decimal value (normalized scale ≤28 and coefficient magnitude ≤ `2^96−1`).
- No rounding, truncation, saturation or automatic correction is permitted during profile derivation.

### N3 — rounding and numeric representation

- V1 uses `MidpointRounding.ToEven` only.
- `q=10^-p`, `e_q=q/2), and `p*=min{p≥0 : 2·Q·10^p≥1}), evaluated using exact integer arithmetic.
- The representation token is exactly `decimal-fixed/<p*>`; Gate Q2 requires `p*≤28).
- Other rounding modes are not valid V1 profile values.

### Extent capability coverage

- Profile Adoption requires a declared, valid Extent and uses it as immutable provenance.
- Let `M=max(|MinX|,|MinY|,|MaxX|,|MaxY|)` and `u=2^-53). Gate M accepts iff `t≥10·u·M`; equality accepts.
- The comparison is exact rational/integer arithmetic. Failure rejects before a new definition is inserted or a Map binding is changed.
- Gate M guarantees that every coordinate within the declared Extent satisfies B4′. It does **not** make Extent a geometry legal domain; coordinates outside it remain subject to independent B3/B4′ checks.

## 4. Files changed

| File | Change |
|---|---|
| `docs/map-engine/DESIGN-EXTENT-contract-v0.1.md` | Bumped to r10; made L0, exact s→t→Q→p*, ToEven, Gate Q1/Q2 and Gate M normative; synchronized status, acceptance, error handling, downstream dependencies and revision history. |
| `docs/architecture/core-domain/map-spatial-reference-ownership-contract-v1.md` | Replaced stale “fixture-pending / scale-tier” language with a reference to DESIGN-EXTENT r10; retained Spatial Reference ownership and binding lifecycle. |
| `docs/map-engine/DESIGN-SCENE-contract-v0.1.md` | Bumped to r9; advanced the dependency reference to DESIGN-EXTENT r10; no SceneItem schema, identity, fingerprint vector or behavior changes. |
| `plan.md` | Marked the design contract synchronization In Review; inserted PROFILE-ADOPTION-01 before WP-40-B1 and marked WP-40-B1 blocked until it is complete. |
| This report | Records scope, evidence, dependencies and non-goals. |

## 5. Research and platform evidence reused

The product decisions are supported by the already accepted SIGNOFF-01 evidence:

- 46/46 product fixtures pass in the C# implementation.
- Independent Python derivation and cross-check: 46/46, zero disagreements.
- 23/23 real negative mutations detected; control cases remain green.
- 71/71 research fixtures pass.
- Windows Debug, Windows Release, macOS Debug and macOS Release all pass.
- Final reviewed sign-off run: `46560692847`, head `1e046ead3af09187ef7d5c2325eab3f3fdb95499`.

The evidence validates the policy and derivation. It does not establish that production Profile Adoption or the decimal-exact geometry writer has been implemented.

## 6. Dependency correction

The contract and plan now make the implementation order explicit:

1. Independently review and accept this design-only synchronization.
2. Execute **PROFILE-ADOPTION-01**: implement exact profile derivation, Gates Q1/Q2/M, Map-specific immutable Spatial Reference adoption/provenance, decimal-exact Asset writing and B3/B4′ publication validation.
3. Only after PROFILE-ADOPTION-01 is verified may **WP-40-B1** project real Domain content into immutable SceneItems and Skia geometry.

This dependency is necessary because the current first-slice insertion/publication gate remains fail-closed until a valid profile is adopted. SIGNOFF-01 research fixtures are acceptance evidence, not a production adoption implementation.

## 7. Verification and limitations

- Source-backed review performed against the merged PR #59 research ledger, SIGNOFF-01 report, fixture results and C# research implementation.
- Cross-document references checked: DESIGN-EXTENT r10, Spatial Reference Ownership Contract V1 §4.2/§9, DESIGN-SCENE r9 and `plan.md`.
- Documentation-only changes; no application build or production test suite was run for this package.
- PR CI and contract validation are pending and must pass before integration.
- No changes to production C# code, SQLite schema, migrations, formal geometry writer or Asset format.

## 8. Explicit non-goals

- Do not implement Profile Adoption in this package.
- Do not start or merge WP-40-B1.
- Do not change the SceneItem schema or fingerprint vectors.
- Do not change the Spatial Reference ownership model or empty-Map adoption/readoption lifecycle.
- Do not modify `master` or merge the 38-commit design branch into `master`.
- Do not add compatibility paths for unreleased implementations.

**Final status: READY FOR INDEPENDENT DESIGN REVIEW.** PR integration is the only remaining step for this package; implementation remains gated by the review and subsequent PROFILE-ADOPTION-01 work package.
