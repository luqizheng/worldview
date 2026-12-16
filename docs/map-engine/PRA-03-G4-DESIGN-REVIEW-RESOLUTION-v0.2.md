# PRA-03 G4 Design Review Resolution V0.2

- Date: 2026-12-16
- Supersedes: V0.1 for current G4 V1 scope and design acceptance; V0.1 remains unchanged as the initial independent-review disposition.
- Current contract: `PRA-03-G4-SNAP-POLICY-PROPOSAL-CONTRACT-v0.4.md`
- Independent review: `PRA-03-G4-DESIGN-INDEPENDENT-REVIEW-v0.1.md`
- Joint review: `PRA-03-G4-G5-JOINT-BOUNDARY-REVIEW-v0.1.md`
- Status: **G4 V1 DESIGN ACCEPTED — POINT/LINE ONLY; POLYGON EXCLUDED**

## 1. Product scope

The product owner explicitly selected A on 2026-12-16: G4 V1 supports canonical Point targets and nearest points on existing Line segments only. Polygon vertices and Polygon boundaries are excluded. Polygon remains part of normal rendering and G5 culling.

## 2. Independent review corrections

V0.3 did not fully contain the required corrections despite the earlier resolution text. V0.4 is the authoritative corrected contract and now explicitly includes:

- Pointer-centered broad-phase AABB from the exact captured pointer, with map half-extent `toleranceLogicalPixels / frame.Zoom`, RenderScaling excluded, conservative outward rounding and all-eligible-target fallback if bounds cannot be represented safely.
- Explicit finite binary64 logical-pixel distance ranking, numeric comparison, deterministic tie-breakers, no epsilon, and independent higher-precision oracle fixtures to characterize numeric error.
- Canonical proposal identity encoding and negative-zero normalization retained from the prior amendment.
- Required broad-phase completeness fixtures, including targets just outside each viewport edge but within tolerance.
- Polygon exclusion as a binding V1 product decision.

## 3. Finding disposition

| Finding | Disposition |
|---|---|
| G4-REV-01 pointer-centered broad phase | **RESOLVED IN V0.4** |
| G4-REV-02 deterministic numeric ranking | **RESOLVED IN V0.4** |
| G4-REV-03 proposal identity canonical encoding | **RECORDED IN V0.4** |

## 4. Acceptance

- G4 independent review P0/P1/P2: **0 unresolved**.
- Joint G4/G5 boundary review: **PASS**; no runtime coupling or shared policy leakage.
- G4 V1 scope: **Point + Line only; Polygon excluded**.
- G4 design: **ACCEPTED**.
- G4 implementation: **NOT AUTHORIZED**; a separate explicit product-owner authorization is required.

---
*End of PRA-03 G4 Design Review Resolution V0.2.*
