# M1 Profile §3.2 Amendment — Independent Technical Review 02

- Date: 2026-12-02
- Reviewed base: `b3afbae793191f137480bd6dbce0b9412e652e15`
- Reviewed HEAD: `4f5a027ce3df3185e786764ed820a00d36c54334`
- Reviewed change: `docs/map-engine/PRA-01_M1_IMPLEMENTATION_PROFILE_v1.md` §3.2
- Review disposition: **ACCEPTED**
- Scope: documentation semantics and repository diff; no production-code acceptance is implied

## 1. Conclusion

The §3.2 amendment is accepted. It correctly distinguishes an authoritative evaluated World State revision from other authoritative Map/configuration identities introduced by durable Map Initial State and PROFILE-ADOPTION-01.

The amendment preserves the existing M1 contract: `WorldStateRevision.NotEvaluated` remains the only state created by the M1 context factory. It does not authorize a World State reconstruction read model, a runtime type change, or any production implementation.

No P0, P1 or P2 finding remains.

## 2. Semantic verification

The amended text establishes that:

1. `WorldStateRevision` denotes an authoritatively evaluated World State, not an arbitrary Map revision.
2. Map Initial State revision IDs and active cursor/version are not World State revisions.
3. Map Extent facts, Spatial Reference definition/version, Coordinate Precision Profile identity/version and Profile Adoption provenance/candidate/fingerprint are not World State revisions.
4. Presentation Context fingerprints and Scene Snapshot versions are presentation identities, not World State revisions.
5. M1 remains `NotEvaluated`; durable Map configuration and precision-profile adoption do not change that.
6. A future `Evaluated` value requires an authoritative Core Domain/Application World State reconstruction read path whose identity semantics bind the evaluated Map, Branch and HistoricalTime.
7. Existing canonical serialization, fingerprint vectors, context equality and M1 blank-scene restrictions remain unchanged.

The exclusions preserve the authority of the excluded identities for their own purposes; they do not downgrade or discard Map Initial State, Extent, Spatial Reference or Profile Adoption facts.

## 3. Source and scope verification

The review checked the accepted taskbook and the following implementation facts at the reviewed baseline:

- `WorldView.Presentation/Identity/WorldStateRevision.cs` retains the typed `NotEvaluated` / `Evaluated` hierarchy.
- `PresentationContextFactory.FromValidatedWorkspace` supplies `NotEvaluated.Instance` for M1.
- `PresentationContext` independently retains MapId, BranchId, RootHistoryId and typed HistoricalTime.
- `PresentationContextCanonicalizer` distinguishes the typed World State states in canonical identity.
- Domain Map Initial State revision/cursor and Profile Adoption services represent durable Map/configuration facts, not an evaluated historical World State.
- The amended §3.2 does not require any runtime or schema change.

The diff from the PROFILE-ADOPTION-01 merge base contains only:
- the existing M1 §3.2 amendment taskbook;
- its taskbook review report;
- the narrow §3.2 edit in the M1 Profile;
- root `plan.md` execution bookkeeping.

No production source, tests, project files, migrations, database schema, CI workflows or scripts are changed. The §3.3 Spatial Reference/ProjectionDefinition wording observation remains deliberately out of scope, as required by the accepted taskbook.

## 4. Findings

- **P0:** none.
- **P1:** none.
- **P2:** none.
- **P3:** the previously recorded adjacent §3.3 documentation reconciliation remains open and separate. It does not block this §3.2 amendment.

## 5. Verification

This is a documentation-only change. No build or test run is claimed or required by this amendment. The Git diff and exact changed-file list were inspected against the merge base.

The mandatory Windows Debug/Release CI policy remains applicable if repository CI is triggered by the PR. macOS remains informational/non-blocking.

## 6. Final disposition

**M1 Profile §3.2 AMENDMENT ACCEPTED — documentation semantics only.**

This acceptance does not merge the PR and does not unblock WP-40-B1. WP-40-B1 remains blocked until this amendment is integrated. Theme System remains deferred.
