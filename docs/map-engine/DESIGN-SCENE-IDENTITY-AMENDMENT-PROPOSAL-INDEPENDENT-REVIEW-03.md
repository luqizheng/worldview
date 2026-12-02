# DESIGN-SCENE Identity Amendment Proposal — Independent Technical Review 03

- Date: 2026-12-02
- Reviewed artifact: `docs/map-engine/DESIGN-SCENE-IDENTITY-AMENDMENT-PROPOSAL.md`
- Proposal branch: `docs/design-scene-identity-contract-amendment`
- Reviewed baseline: `a8e0f00f26de65ec68e11edaf92e0f01ee6d0974`
- Prior reviews: proposal independent reviews 01 and 02
- Disposition: **ACCEPTED FOR CONTRACT INTEGRATION — MAIN CONTRACT REVIEW PENDING**

This third review checks that the proposal's new semantics are reflected throughout the existing acceptance matrix, not only in newly appended test cases. It does not accept the integrated DESIGN-SCENE contract or authorize WP-40-B1 implementation.

---

## 1. Review scope

Cross-checked the accepted proposal against current DESIGN-SCENE r12:

- source-free blank scene versus an empty authoritative Map Initial State content projection;
- NotEvaluated admission for the closed Map Initial State Point/Line/Polygon component set;
- withdrawal of the old MapInitialStateRevisionIdentity → WorldStateRevision.Evaluated design;
- existing SCN-001…056 expectations, especially SCN-004, SCN-035, SCN-043…046 and SCN-052…056;
- newly appended SCN-057…070;
- assembler v3 / result schema 2 versioning from review 02.

## 2. Finding and correction

| ID | Severity | Finding | Disposition |
|---|---|---|---|
| R3-01 | P1 | The proposal said to append SCN-057…070 without revising SCN-001…056. That leaves contradictory active acceptance criteria: SCN-004 could treat an empty Initial State revision as a source-free blank scene; SCN-035 rejects every NotEvaluated content scene; SCN-043 and SCN-044…046 still compare or construct the old single revision identity; SCN-052…056 still test the withdrawn MapInitialStateRevisionIdentity → Evaluated boundary. A new test cannot override an older contradictory test implicitly. | Fixed: proposal §10 now explicitly revises the affected existing scenario IDs while preserving their identifiers. SCN-004 is source-free blank-scene only; SCN-035 uses the closed NotEvaluated capability matrix; SCN-043…046 test Map-content provenance and dual typed identities; SCN-052…056 test both Application-owned identities, dependency direction and SCID/1/SCID/2 versioned behavior. Other existing scenarios remain unchanged; SCN-057…070 are appended. |

## 3. Semantic consistency checks

- A source-free blank scene uses assembler v1 and SCID/1; it consumes neither Map Initial State nor Spatial Reference identity.
- An empty but authoritative Map Initial State revision is still a content projection; it uses assembler v3, result schema 2 and SCID/2, even when the projected item count is zero.
- Current M1 content remains WorldStateRevision.NotEvaluated.
- The closed POI Point / River Line / Landmass Polygon Map Initial State set is admitted under NotEvaluated; components requiring reconstructed World State and unknown/mixed-authority components are rejected.
- SceneItemSource.MapId/RevisionId is checked against MapInitialStateContentIdentity, not WorldStateRevision.
- Spatial Reference identity is validated against the active Map binding and every geometry manifest's SR ID/axis/unit/precision-profile identity.
- The prior typed MapInitialStateRevisionIdentity → Evaluated construction path is withdrawn.
- SCN-001…056 identifiers remain stable; only the conflicting cases are explicitly revised. The new cases are SCN-057…070.
- The assembler/result schema correction from review 02 remains intact: SceneAssemblerVersion 3 and content-result schema version 2.

No additional P0/P1/P2 finding remains in the proposal.

## 4. Acceptance boundary

**Accepted for contract integration into DESIGN-SCENE r13.**

The next artifact is the integrated r13 contract. It must apply the corrected test matrix and all accepted proposal semantics, preserve the old SCID/1 vectors as historical serializer evidence, and undergo a separate independent review of the complete contract.

The overall DESIGN-SCENE Extent/Scene/Ownership acceptance remains pending. WP-40-B1 production implementation remains BLOCKED until the integrated contract is independently accepted, a new source-backed implementation taskbook is accepted, and the product owner authorizes implementation.
