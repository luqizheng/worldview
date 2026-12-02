# WP-40-B1 Source Audit — Independent Technical Review 01

- Date: 2026-12-02
- Baseline: `master` / `5a6f26e80068a46a983b495955763719fa695700`
- Reviewed taskbook: `docs/map-engine/WP-40-B1-SOURCE-AUDIT-AND-CONTRACT-RECONCILIATION-TASKBOOK.md`
- Review scope: predecessor admission, source facts, accepted-contract consistency and proposed reconciliation direction
- Disposition: **AUDIT ACCEPTED — PRODUCTION IMPLEMENTATION BLOCKED**
- Review route: product-owner-authorized technical review in this conversation; this is not a GitHub reviewer identity approval

## 1. Conclusion

The source audit is accurate and the WP-40-B1 admission record is accepted for its stated scope. The predecessor packages are integrated, so WP-40-B1 may proceed through source audit and contract reconciliation.

Production implementation is **not accepted to start**. The DESIGN-SCENE r10-era identity/admission clauses, retained in the current r12 draft, conflict with the newly integrated M1 Profile §3.2 amendment. The DESIGN-SCENE header marks r12 READY FOR THIRD INDEPENDENT DESIGN REVIEW and says combined Extent/Scene/Ownership acceptance remains pending; these clauses must be reconciled before the combined contract can be accepted or code can be written. This is a P1 contract conflict.

## 2. Verified source facts

1. `WorldStateRevision.cs` at blob `197ebe8af4357939f49bd9d85411e375ffe93847` exposes `NotEvaluated` and `Evaluated(string)`; the latter currently accepts any non-whitespace string.
2. `PresentationContextFactory.cs` at blob `811ed0f648581e87eee36f0587c239037f42d678` supplies `NotEvaluated.Instance` on the current M1 path.
3. `PresentationContextCanonicalizer.cs` at blob `80fe74116ea2e646a4fa3bc3039a8752cad04bba` writes the state category and the `Evaluated` string; it does not establish the string's authority.
4. `MapInitialStateService.ReadActiveState` exists in Domain at blob `20607abf187e0dd66af3ac2c3045eb2580e4bdb3`; its active revision identity is an Initial State revision fact.
5. Application already consumes that authority in `AuthorFirstSliceGeometryUseCase` at blob `52a2c2f61e8960a793df3855efbcdd71c7cbac92`.
6. Project references are acyclic: Presentation → Application → Domain; Application → Domain; Domain has no project reference.
7. The accepted M1 Profile §3.2 amendment explicitly excludes Map Initial State revision ID and active cursor/version from `WorldStateRevision.Evaluated`, and requires an authoritative World State reconstruction read path for any future `Evaluated` value.

## 3. Findings

### P1-01 — DESIGN-SCENE identity authority contradicts M1 Profile §3.2

DESIGN-SCENE §6.2.1 / §12 / §14.3 directs WP-40-B1 to mint `MapInitialStateRevisionIdentity` from `ReadActiveState` and wrap it as `WorldStateRevision.Evaluated`. The integrated M1 Profile §3.2 explicitly forbids using that Map Initial State identity as a World State revision.

This cannot be resolved by merely implementing the proposed typed identity. The type's assembly home and non-public factory solve authority/accessibility, not semantic meaning.

**Required closure:** revise DESIGN-SCENE's identity model so the Map-content revision identity remains separate from `WorldStateRevision`; preserve the accepted M1 §3.2 semantics. Reconcile SCID/1, SCN vectors, scene freshness and publication rules explicitly.

### P1-02 — DESIGN-SCENE blank-scene-only restriction conflicts with amended M1 eligibility

DESIGN-SCENE §14.3 says `NotEvaluated` is restricted to the blank-scene path. Amended M1 Profile §3.2 permits scene content that does not claim to represent reconstructed World State and only prohibits scene components that require evaluated World State while `NotEvaluated`.

**Required closure:** align DESIGN-SCENE's scene-admission rules with the amended profile. A time-zero Initial State projection may use `NotEvaluated` if its content is explicitly not represented as reconstructed World State; its Map-content freshness must be tracked by a separate identity.

## 4. Review of the recommended direction

The taskbook's recommendation is technically coherent:
- preserve the accepted M1 Profile §3.2;
- keep `WorldStateRevision.NotEvaluated` for the current time-zero Map Initial State scene;
- carry a separate Application-owned Map-content revision identity;
- define a separate scene-content identity/freshness contract and version any changed encoding;
- do not silently alter ContextFingerprint schema 1 or SCID/1 pinned bytes.

This direction still requires a revised DESIGN-SCENE contract and its independent acceptance. It is not production implementation authorization.

## 5. Verification boundary

- Documentation/source inspection only.
- No production code, tests, project files, migrations, database schema, CI or scripts changed.
- No build or test execution is claimed.
- Windows Debug and Release remain mandatory when implementation begins; macOS remains informational/non-blocking.

## 6. Final disposition

**WP-40-B1 source audit: ACCEPTED.**

**WP-40-B1 production implementation: BLOCKED** pending closure of P1-01 and P1-02 through a reviewed DESIGN-SCENE amendment and a subsequent source-backed implementation taskbook.

The PR may be merged as an audit/plan update only after the product owner authorizes that integration; it must not be interpreted as approval to begin production implementation.


## 7. Status-label correction (2026-12-02)

A follow-up check against the current DESIGN-SCENE contract header found that the r12 document is **not an accepted r10 contract**: it is marked READY FOR THIRD INDEPENDENT DESIGN REVIEW, with combined Extent/Scene/Ownership acceptance pending. The conflicting identity/admission clauses originated in the r10-era text and remain unchanged through r12. The roadmap and source-audit taskbook now describe the current status accurately. This correction does not alter the two P1 technical findings or their implementation-blocking disposition.
