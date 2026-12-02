# WP-40-B1 — Source Audit and Contract Reconciliation Taskbook

- Version: 0.1
- Date: 2026-12-02
- Status: **SOURCE AUDIT ACCEPTED — IMPLEMENTATION BLOCKED BY CONTRACT CONFLICT**
- Repository: https://github.com/luqizheng/worldview
- Baseline: `master` / `5a6f26e80068a46a983b495955763719fa695700` (PR #69 merge)
- Predecessors: DESIGN-EXTENT / DESIGN-SCENE / Spatial Reference Ownership; MAP-EXTENT-01; PROFILE-ADOPTION-01; M1 Profile §3.2 amendment
- Execution: one work package at a time; Windows Debug and Release mandatory; macOS informational/non-blocking

---

## 1. Objective and intended scope

WP-40-B1 is the first production content-projection slice that replaces the diagnostic-only in-memory Demo fixture with real, authoritative Map content in the map viewport.

The accepted DESIGN-SCENE contract describes this package as including:
- Presentation scene value types and immutable content projection;
- an Application boundary that reads the authoritative active Map Initial State;
- construction and transport of a typed revision identity;
- scene assembly and content-identity checks;
- the `MapSceneRenderer` content path through the existing camera transform and Skia backend;
- the SCN-001…056 verification corpus, including pinned identity vectors and Windows/macOS validation.

This taskbook begins with a source audit and contract reconciliation. It does **not** authorize production implementation until the conflict in §4 is resolved and the revised design is independently accepted.

## 2. Admission prerequisites — verified

1. DESIGN-EXTENT, DESIGN-SCENE and Spatial Reference Ownership contracts are integrated (PR #60).
2. MAP-EXTENT-01 is integrated, including corrective PR #66; revision-backed Extent, active-state projection and the v1 write guard are present.
3. PROFILE-ADOPTION-01 is integrated by PR #68 at `b3afbae793191f137480bd6dbce0b9412e652e15`; FIX1 technical review was accepted.
4. M1 Profile §3.2 amendment is integrated by PR #69 at `5a6f26e80068a46a983b495955763719fa695700`; technical review 02 accepted with no P0/P1/P2 findings.
5. Windows Debug and Windows Release are the mandatory project CI gates; macOS is informational/non-blocking.
6. Project execution is serial and single-machine. No distributed/concurrent-worker infrastructure is in scope.

The former dependency gate is therefore satisfied. However, satisfaction of the predecessor list does not waive a semantic conflict between two accepted documents.

## 3. Source audit — current master

### 3.1 Presentation identity implementation

- `WorldView/src/WorldView.Presentation/Identity/WorldStateRevision.cs` (blob `197ebe8af4357939f49bd9d85411e375ffe93847`) defines `NotEvaluated` and `Evaluated`. The current `Evaluated` constructor accepts a non-whitespace string; it does not yet accept a typed Application-owned identity.
- `PresentationContextFactory.cs` (blob `811ed0f648581e87eee36f0587c239037f42d678`) always supplies `WorldStateRevision.NotEvaluated.Instance` for the current M1 workspace path.
- `PresentationContextCanonicalizer.cs` (blob `80fe74116ea2e646a4fa3bc3039a8752cad04bba`) serializes the category byte and, for `Evaluated`, the supplied string. The current schema therefore does not itself prove that the string came from an authoritative source.
- `PRA-01_M1_IMPLEMENTATION_PROFILE_v1.md` §3.2 now normatively states that `WorldStateRevision` identifies an authoritatively evaluated World State and explicitly excludes Map Initial State revision IDs, active cursor/version, Extent, Spatial Reference/Profile identities, Profile Adoption provenance, ContextFingerprint and Scene Snapshot version. It reserves `Evaluated` for an authoritative Core Domain/Application World State reconstruction read path tied to Map, Branch and HistoricalTime.

### 3.2 Domain active-revision authority

- `WorldView/src/WorldView.Domain/Objects/MapInitialStateService.cs` (blob `20607abf187e0dd66af3ac2c3045eb2580e4bdb3`) exposes `ReadActiveState`; the authoritative active revision is represented by the returned snapshot/cursor, including `Snapshot.Revision.RevisionId`.
- `WorldView/src/WorldView.Application/UseCases/AuthorFirstSliceGeometryUseCase.cs` (blob `52a2c2f61e8960a793df3855efbcdd71c7cbac92`) already reads this active state for first-slice authoring. This proves an Application use case can consume the Domain authority; it does not turn the Initial State revision into a reconstructed World State revision.
- Project references remain acyclic: Presentation → Application → Domain; Application → Domain; Domain has no project reference. The proposed Application-owned identity type can be placed without introducing a project cycle, but type placement alone does not resolve the semantic issue.

### 3.3 Existing product/presentation state

- The integrated map viewport currently has a deterministic in-memory Demo fixture for interaction/manual acceptance. It is not persisted formal geometry and must not be treated as the real content projection.
- The renderer pipeline and immutable snapshot foundation are already integrated; WP-40-B1 must extend those seams rather than bypass them.
- No current M1 World State reconstruction read model was identified in the accepted §3.2 amendment audit. No new such read model is claimed by MAP-EXTENT-01 or PROFILE-ADOPTION-01.

## 4. Blocking contract conflict — P1

Two current normative sources prescribe incompatible meanings for the same identity: the M1 Profile §3.2 amendment is accepted and integrated, while the conflicting DESIGN-SCENE identity clauses remain in the r12 draft. DESIGN-SCENE r12 is marked READY FOR THIRD INDEPENDENT DESIGN REVIEW; combined Extent/Scene/Ownership acceptance is still pending.

### 4.1 DESIGN-SCENE r10-era identity clauses (retained in current r12 draft)

- §6.2 / §6.2.3 defines `SceneContentIdentity` from the PresentationContext fields, including `WorldStateRevision`.
- §12 item 1 and §14.3 Note 1 require WP-40-B1 to mint `MapInitialStateRevisionIdentity` in Application from `MapInitialStateService.ReadActiveState`, then wrap it as `WorldStateRevision.Evaluated` in Presentation.
- §14.3 calls this a hard precondition and says `NotEvaluated` is restricted to the blank-scene path.

### 4.2 Integrated M1 Profile §3.2 amendment

- §3.2 defines `WorldStateRevision` as an authoritative evaluated World State, not a generic Map revision.
- It explicitly states that Map Initial State revision ID and active Initial State cursor/version must never be used, copied, concatenated, hashed or relabelled as `WorldStateRevision.Evaluated`.
- It requires a future `Evaluated` identity to come from an authoritative Core Domain/Application World State reconstruction read path, with semantics tied to the evaluated Map, Branch and HistoricalTime.
- It permits M1 to publish scene content that does not claim to represent reconstructed World State; only scene components that require evaluated World State are barred while the state is `NotEvaluated`. The amendment does not limit `NotEvaluated` to blank scenes.

### 4.3 Consequence

Implementing DESIGN-SCENE §6.2.1 literally would violate the newly integrated M1 Profile §3.2. Treating the Initial State revision ID as an evaluated World State identity is prohibited. DESIGN-SCENE's additional rule that `NotEvaluated` is restricted to the blank-scene path is also narrower than the amended profile, which permits non-blank scene content provided it does not claim to represent reconstructed World State. These are contract-level conflicts, not code-level ambiguities that can be solved by naming, wrapping, hashing or moving the type into Application.

**Disposition: WP-40-B1 production implementation is blocked until DESIGN-SCENE's identity model is reconciled with the accepted M1 Profile amendment.** Do not implement the proposed `MapInitialStateRevisionIdentity → WorldStateRevision.Evaluated` flow.

## 5. Recommended reconciliation direction

Preserve the accepted M1 Profile §3.2 semantics. Revise DESIGN-SCENE so that:

1. `WorldStateRevision` remains `NotEvaluated` for the current M1 time-zero Map Initial State projection. Do not manufacture `Evaluated`.
2. The authoritative Map Initial State revision/cursor identity remains a separate, typed Map-content projection identity owned by the Application boundary.
3. Scene-content freshness/identity is derived from that separate Map Initial State identity plus the other relevant scene inputs. It must not be relabelled as WorldStateRevision.
4. Reconcile the exact encoding and pinned-vector consequences: DESIGN-SCENE §6.2.3 currently derives SCID/1 from PresentationContext and includes WorldStateRevision. Any new independent content-identity field or envelope must be explicitly specified, versioned and tested; do not silently change SCID/1 bytes or ContextFingerprint schema 1.
5. Keep PRA-01 ContextFingerprint semantics unchanged unless a separately reviewed contract amendment proves a necessary change. Prefer a separate scene-content identity rather than changing the generic M1 PresentationContext identity.
6. Preserve the existing Application → Domain read authority and immutable publication lifecycle. Presentation may consume a validated typed identity but must not query persistence or mint it.

This is a recommended technical direction, not yet an accepted amendment. The revised contract must decide how the separate revision identity participates in scene request identity, scene snapshot equality, cache/rebuild decisions and stale-result rejection.

## 6. Required work before production implementation

1. Amend DESIGN-SCENE §§5–6, §12 and §14.3–14.5 as necessary to remove the prohibited identity flow and define the separate Map-content identity.
2. Reconcile the current SCID/1 definition and all pinned SCID/SCN vectors. Version any changed encoding; do not overwrite historical vectors or silently retain a misleading schema label.
3. Define the Application boundary result shape and the typed Map Initial State identity's ownership/construction rule.
4. Define how a time-zero Initial State scene remains distinct from a future reconstructed World State scene.
5. Verify the M1 blank-scene path remains valid and uses `NotEvaluated`.
6. Produce a source-backed implementation taskbook only after the revised design is independently accepted.
7. Then implement WP-40-B1 serially, with real Domain content projection, immutable snapshot assembly, renderer integration, tests and platform evidence.

## 7. Explicit non-goals

- No change to Map Initial State, Map Extent or Profile Adoption semantics.
- No use of Initial State revision/cursor identity as WorldStateRevision.
- No World State reconstruction read model unless separately designed and authorized.
- No schema/migration changes unless the accepted revised contract proves they are required.
- No PRA-03 spatial index, hit testing, snapping or geometry editing UI.
- No Theme System work; it remains deferred.
- No multi-user, distributed, server-side or generalized concurrency infrastructure.
- No rewrite of the existing renderer/viewport lifecycle already integrated by PRA-02/WP-30C.

## 8. Acceptance and evidence

This admission/audit task is complete only when:
- the conflict in §4 is recorded against exact accepted contract sections and current source;
- the recommended reconciliation is reviewed and either accepted or replaced by an explicit product-owner decision;
- DESIGN-SCENE has a coherent, independently accepted identity model;
- a new implementation taskbook is source-backed against the then-current master.

WP-40-B1 production implementation is complete only after its later implementation taskbook is accepted, the full SCN acceptance corpus passes, Windows Debug/Release CI is green on the exact PR HEAD, the documented technical review accepts the diff, and the delivery report/plan record exact evidence. macOS remains informational/non-blocking under the current project decision.
