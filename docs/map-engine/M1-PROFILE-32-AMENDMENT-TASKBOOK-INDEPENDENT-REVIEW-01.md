# M1 Profile §3.2 Amendment Taskbook — Independent Technical Review 01

- Date: 2026-12-02
- Reviewed baseline: `b3afbae793191f137480bd6dbce0b9412e652e15`
- Reviewed taskbook: `docs/map-engine/M1-PROFILE-32-AMENDMENT-TASKBOOK.md`
- Review disposition: **ACCEPTED**
- Scope: taskbook and plan-only diff in PR #69; not the future §3.2 amendment implementation

## 1. Review conclusion

The taskbook is accepted as a bounded, source-backed documentation amendment. Its central distinction is correct: Map Initial State revision/cursor identity and Spatial Reference/Profile Adoption identity are authoritative Map configuration facts, but they are not an evaluated World State revision.

No P0, P1 or P2 issue was found in the taskbook or its proposed scope. The amendment should proceed as a separate, narrow documentation change. This acceptance does not itself amend M1 Profile §3.2, implement a World State read model, or unblock WP-40-B1.

## 2. Evidence checked

1. `docs/map-engine/PRA-01_M1_IMPLEMENTATION_PROFILE_v1.md` §3.2 currently defines M1's `WorldStateRevision.NotEvaluated` state and reserves `Evaluated(revision identity)` for a future authoritative World State read model.
2. `WorldView/src/WorldView.Presentation/Identity/WorldStateRevision.cs` implements the typed `NotEvaluated` / `Evaluated` distinction.
3. `WorldView/src/WorldView.Presentation/Identity/PresentationContextFactory.cs` always constructs M1 contexts with `NotEvaluated.Instance`.
4. `WorldView/src/WorldView.Presentation/Identity/PresentationContextCanonicalizer.cs` uses distinct category bytes for `NotEvaluated` and `Evaluated`; the typed state participates in the context fingerprint.
5. `WorldView/tests/WorldView.Presentation.Tests/Identity/ContextFingerprintTests.cs` includes `NotEvaluated_Vs_Evaluated_AreDistinguishable` and `CanonicalSerialization_TypedStateKindsAreDistinct`.
6. `WorldView/tests/WorldView.Presentation.Tests/Mapping/PresentationContextFactoryTests.cs` includes `Mapping_WorldStateRevision_IsNotEvaluated_NeverFabricated`.
7. `WorldView/src/WorldView.Domain/Maps/MapRecords.cs` models Map identity and Spatial Reference binding separately from presentation World State identity.
8. `WorldView/src/WorldView.Domain/Maps/SpatialReferenceDefinition.cs` models immutable Spatial Reference definitions and precision profiles; these are coordinate interpretation/policy facts.
9. `WorldView/src/WorldView.Domain/Maps/ProfileAdoptionValidator.cs` consumes active revision/cursor/Extent facts and derives a precision profile/provenance candidate; it does not create or provide a World State revision.
10. The accepted Profile Adoption taskbook defines adoption as an atomic immutable Spatial Reference/profile operation and keeps it distinct from world-state reconstruction.

## 3. Findings

### P0 / P1 / P2

None.

### P3 — adjacent documentation reconciliation (non-blocking)

M1 Profile §3.3's explanatory text says `MapRecord.SpatialReferenceId` may be null. FOUNDATION-01A's normal Map creation path establishes a built-in Map-specific Local Cartesian Spatial Reference. This is not a reason to broaden the current §3.2 taskbook: Spatial Reference and ProjectionDefinition are different concepts, and §3.3 should be reconciled separately with its owning contract. The taskbook records this boundary and correctly avoids silently changing §3.3.

## 4. Required implementation constraints

When implementing the accepted amendment:
- Explicitly state that Map Initial State revisions/cursors, Extent facts, Spatial Reference/Profile identities, adoption provenance/fingerprints, Presentation Context fingerprints and Scene Snapshot versions are not `WorldStateRevision`.
- Preserve M1's `NotEvaluated` behavior and all existing canonical serialization/test vectors.
- Do not add production code, fields, migrations, or a World State reconstruction provider.
- Require a real authoritative Core Domain/Application reconstruction read path before any future `Evaluated` value can be created.
- Keep WP-40-B1 blocked until the amendment is integrated.

## 5. Acceptance statement

**M1 Profile §3.2 Amendment Taskbook ACCEPTED.** This is the documented technical review gate authorized by the product owner in this conversation. It is not represented as a GitHub reviewer identity approval.
