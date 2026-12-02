# M1 Profile §3.2 Amendment — Source Audit and Implementation Taskbook

- Version: 0.1
- Date: 2026-12-02
- Status: ACCEPTED — taskbook independent technical review completed 2026-12-02
- Repository: https://github.com/luqizheng/worldview
- Baseline: master / `b3afbae793191f137480bd6dbce0b9412e652e15`
- Target contract: `docs/map-engine/PRA-01_M1_IMPLEMENTATION_PROFILE_v1.md`, §3.2
- Predecessor: PROFILE-ADOPTION-01, integrated by PR #68
- Execution: one work package at a time; Windows Debug/Release mandatory; macOS informational/non-blocking

---

## 1. Objective

Amend M1 Profile §3.2 so its `WorldStateRevision` semantics remain unambiguous after the introduction of durable Map Initial State revisions and Profile Adoption.

The amendment is deliberately semantic and documentation-first. It must not invent a World State read model, reinterpret Map Initial State revisions as World State revisions, or change the current M1 runtime behavior: M1 continues to use the explicit typed `WorldStateRevision.NotEvaluated` state.

## 2. Dependency and authority

PROFILE-ADOPTION-01 is integrated in PR #68:
- PR: https://github.com/luqizheng/worldview/pull/68
- Merge commit: `b3afbae793191f137480bd6dbce0b9412e652e15`
- Source branch HEAD accepted before merge: `7ff4a3483b7e4231a0ecc9a087e09299026e0f65`
- FIX1 independent technical review: ACCEPTED; no remaining P0/P1/P2 findings.
- Windows Debug and Windows Release are the mandatory CI gates; macOS results are informational.

WP-40-B1 remains blocked until this amendment is independently accepted and integrated. Theme System remains deferred.

Authority order:
1. Core Domain contracts define Map, History, Map Initial State revisions/cursors, Spatial Reference and Profile Adoption.
2. PRA-01 defines presentation identity and immutable scene consistency.
3. M1 Profile specializes PRA-01 for the M1 product slice.
4. This amendment clarifies §3.2 only; it does not supersede any Domain contract.

## 3. Source audit — verified facts

### 3.1 M1 Profile §3.2 and runtime

Current §3.2 in `PRA-01_M1_IMPLEMENTATION_PROFILE_v1.md` says:
- M1 has no authoritative World State reconstruction read model.
- M1 uses `NotEvaluated`.
- `Evaluated(revision identity)` is reserved for a future authoritative read model.
- MapId, BranchId, RootHistoryId and typed HistoricalTime remain independently present.
- Scene components requiring evaluated World State cannot be emitted in the `NotEvaluated` state.

Current implementation matches this behavior:
- `WorldView.Presentation.Identity.WorldStateRevision` is a typed discriminated hierarchy with `NotEvaluated` and `Evaluated`.
- `PresentationContextFactory.FromValidatedWorkspace` always supplies `NotEvaluated.Instance`.
- `PresentationContextCanonicalizer` serializes distinct category bytes for NotEvaluated and Evaluated.
- `PresentationContext` retains MapId, BranchId, RootHistoryId and typed HistoricalTime independently.
- Presentation identity tests cover the typed state and canonical fingerprint distinction.

No source evidence indicates that a World State reconstruction read model has been added by PROFILE-ADOPTION-01.

### 3.2 New authoritative Map state is a different concept

The current Domain has durable Map Initial State revision/cursor semantics:
- Map creation establishes an immutable baseline revision and active cursor.
- Map Extent is an Initial State revision fact and is projected from the active revision.
- Profile Adoption consumes the active Initial State revision identity, cursor version and exact Extent facts, then atomically installs a Map-specific immutable Spatial Reference definition/profile.
- Profile Adoption provenance records the validated precision derivation and its source facts.

These are authoritative Map configuration/initial-state facts. They are not a reconstructed World State revision:
- An Initial State revision does not represent event/history evaluation at a HistoricalTime.
- A cursor version is a persistence lineage token, not a World State revision identity.
- A Spatial Reference definition/profile identity and its adoption provenance describe coordinate interpretation/precision policy, not evaluated World State.
- None of these facts may be concatenated, hashed or relabelled to manufacture `WorldStateRevision.Evaluated`.

### 3.3 Scope boundary and adjacent documentation observation

The amendment target is §3.2 only. The source audit also noticed that M1 Profile §3.3's explanatory comment says `MapRecord.SpatialReferenceId` may be null, while FOUNDATION-01A establishes a Map-specific built-in Local Cartesian Spatial Reference during Map creation. This does not make a Spatial Reference a ProjectionDefinition and does not change the §3.2 conclusion. Record this as a separate documentation reconciliation item; do not silently expand this taskbook into a §3.3 rewrite.

## 4. Required amendment

Revise §3.2 to state explicitly:

1. `WorldStateRevision` means the identity of an authoritative evaluated World State, not any generic revision associated with a Map.
2. The following identities are explicitly not WorldStateRevision:
   - Map Initial State revision ID;
   - active Initial State cursor/version;
   - Map Extent revision/fact;
   - Spatial Reference definition ID/version;
   - Coordinate Precision Profile ID/version;
   - Profile Adoption provenance or fingerprint;
   - Presentation Context fingerprint or Scene Snapshot version.
3. M1 continues to use `NotEvaluated`; no migration to `Evaluated` is implied by Profile Adoption or durable Map Initial State support.
4. A future `Evaluated` value may be constructed only from an authoritative Core Domain/Application World State reconstruction read path, with a stable revision identity and explicit semantics for the Map/Branch/HistoricalTime being evaluated.
5. The canonical serialization distinction and existing M1 scene restrictions remain unchanged.
6. Keep the distinction concise and normative; do not duplicate the full Map Initial State or Profile Adoption contracts.

## 5. Explicit non-goals

- No production code changes.
- No PresentationContext field additions or fingerprint schema changes.
- No changes to `WorldStateRevision` runtime types or factory behavior.
- No Map Initial State schema/service changes.
- No Spatial Reference or Profile Adoption behavior changes.
- No projection/CRS conflation.
- No renderer, UI, or database changes.
- No compatibility layer or historical data migration.

## 6. Verification and acceptance

Documentation verification:
- The amendment is confined to §3.2 of the M1 Profile, except taskbook/report and root plan status bookkeeping.
- Every newly stated exclusion is supported by current Domain/Application/Presentation source and accepted contracts.
- The amendment does not imply that Map Initial State revisions are disposable or non-authoritative; it states only that they are not World State revisions.
- Existing M1 runtime behavior remains `NotEvaluated`.

Source/test verification:
- Re-read `WorldStateRevision.cs`, `PresentationContextFactory.cs`, `PresentationContextCanonicalizer.cs`, and relevant Presentation identity tests at the implementation baseline.
- Confirm no World State reconstruction read model or authoritative revision provider has appeared since the audit baseline.
- No test or production code changes are expected. If source changes are found that invalidate this assumption, stop and revise the taskbook before implementation.

Review/integration:
- Independent technical review must accept the semantic distinction and exact diff.
- Product-owner-authorized conversation review may be used as the review gate; do not represent it as a GitHub reviewer identity approval.
- Merge only after the amendment PR's Windows Debug and Windows Release CI checks pass if CI is triggered. macOS is informational/non-blocking.
- WP-40-B1 remains blocked until the amendment is accepted and integrated.

## 7. Deliverables

1. This source-backed taskbook.
2. Independent review report with findings and exact source evidence.
3. A separate, narrowly scoped amendment to `PRA-01_M1_IMPLEMENTATION_PROFILE_v1.md` §3.2.
4. Amendment implementation/review report and integration evidence.

## 8. Open question deliberately not resolved here

M1 Profile §3.3 contains the adjacent stale statement recorded in §3.3 above. Keep it out of this amendment unless the product owner explicitly expands the scope. It should be reconciled in a separate contract amendment so that Spatial Reference and ProjectionDefinition retain distinct meanings.
