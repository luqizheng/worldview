# DESIGN-SCENE Identity Model Amendment Taskbook — Independent Review 02

- Date: 2026-12-02
- Repository: `luqizheng/worldview`
- PR: #71
- Reviewed taskbook: Version 0.2
- Reviewed branch: `docs/design-scene-identity-amendment`
- Review scope: follow-up source audit for completeness of all mutable authoritative scene-projection inputs
- Disposition: **ACCEPTED AFTER P1-03 CORRECTION — DESIGN TASKBOOK ONLY**
- Review route: product-owner-authorized technical review in this conversation; not a GitHub reviewer identity approval

---

## 1. Conclusion

The v0.1 taskbook correctly separated WorldStateRevision from Map Initial State revision identity, but its proposed replacement SceneContentIdentity was still incomplete. A follow-up source audit identified a third independent scene-content input: the Map's active immutable Spatial Reference definition.

The active Spatial Reference binding can change through Profile Adoption while the active Map Initial State revision remains the same. DESIGN-SCENE §5.4 states that geometry coordinates are interpreted under the Map's bound Spatial Reference, but the current PresentationContext and ContextFingerprint schema 1 do not carry that identity. A content identity containing only PresentationContext fields and Map Initial State RevisionId would therefore fail to invalidate when the active Spatial Reference definition changes.

This P1-03 finding has been incorporated into taskbook v0.2. The revised requirements now carry two distinct source identities in addition to the existing PresentationContext:
- Map Initial State identity: ProjectId + MapId + immutable RevisionId.
- Active Spatial Reference identity: ProjectId + SpatialReferenceId + DefinitionVersion + DefinitionFingerprint.

The taskbook requires Application-owned authoritative reads, Map/Project binding checks, fail-closed behavior for missing or invalid Spatial Reference definitions, and explicit SCID/2/vector coverage for both identities. No production implementation is authorized.

## 2. Source evidence verified

1. `MapInitialStateRevisionRecord` defines ProjectId, MapId, immutable RevisionId, revision number, and content fingerprint. The active cursor is a separate record with ActiveRevisionId and CursorVersion.
   - Source: `WorldView/src/WorldView.Domain/Objects/MapInitialStateRevisions.cs`, blob `fd0b1cc36aa0e02b698b16705d45b4d4c7684899`.
2. `MapInitialStateService.ReadActiveState(projectId, mapId)` validates Map ownership and returns the active snapshot/cursor pair through the Domain persistence port.
   - Source: `WorldView/src/WorldView.Domain/Objects/MapInitialStateService.cs`, blob `20607abf187e0dd66af3ac2c3045eb2580e4bdb3`.
3. `MapRecord` contains ProjectId, MapId, stable MapSpaceId and active SpatialReferenceId.
   - Source: `WorldView/src/WorldView.Domain/Maps/MapRecords.cs`, blob `3155e93e54503a130dba5426a34eae9177cedf53`.
4. `SpatialReferenceDefinitionRecord` is an immutable definition carrying ProjectId, SpatialReferenceId, DefinitionVersion and DefinitionFingerprint, together with coordinate interpretation and precision-profile fields.
   - Source: `WorldView/src/WorldView.Domain/Maps/SpatialReferenceDefinition.cs`, blob `2ae62f99de06ca43a38bf5f8c435f8ff41a21fab`.
5. `MapSpatialReferenceService.AdoptDefinition` is the formal adoption path for changing an existing Map binding; the adoption plan records the expected prior binding and installs a candidate immutable definition through the persistence operation.
   - Source: `WorldView/src/WorldView.Domain/Maps/SpatialReferenceAdoption.cs`, blob `9ffffea05c3e07d05f446c4b169bdef07a63cb06`.
6. First-slice geometry manifests contain SpatialReferenceId, geometry family, axis/unit/profile facts and Asset content hash; the Application authoring path writes the canonical manifest set into Initial State membership payload. Asset bytes are content-addressed.
   - Sources: `WorldView/src/WorldView.Application/UseCases/AuthorFirstSliceGeometryUseCase.cs`, blob `52a2c2f61e8960a793df3855efbcdd71c7cbac92`; `WorldView/src/WorldView.Domain/Assets/AssetRecords.cs`, blob `27b07303dbbc7971f6b89c7e2e103226cad2e6af`.
7. DESIGN-SCENE §5.4 declares coordinates to be interpreted under the Map's bound Spatial Reference. Current `PresentationContext` has MapId but no ProjectId or Spatial Reference identity; its schema-1 canonicalizer likewise has no Spatial Reference fields.
   - Sources: `PresentationContext.cs`, blob `ab6563e66b9e20e2b1f5d7760422e09195ea4ff4`; `PresentationContextCanonicalizer.cs`, blob `80fe74116ea2e646a4fa3bc3039a8752cad04bba`.

## 3. Findings and dispositions

### P1-03 — SceneContentIdentity omits active Spatial Reference identity

**Finding:** The Map's active Spatial Reference definition can change independently of the active Map Initial State revision. Because geometry interpretation and validation depend on the bound Spatial Reference, a scene identity based only on PresentationContext plus Map Initial State RevisionId can remain unchanged while the scene's authoritative coordinate interpretation input changes.

**Required correction:** Include a separate, typed active Spatial Reference definition identity in the scene-content identity. It must be Application-owned, validated against the Map's active binding and Project, and include the immutable definition fingerprint. Do not place it in WorldStateRevision or mutate ContextFingerprint schema 1.

**Disposition:** CLOSED by taskbook v0.2 sections 3.4, 4.3–4.6, 5 and 8.

## 4. Review of v0.2 correction

Accepted:

- Map Initial State identity is bound to ProjectId + MapId + RevisionId; active cursor version remains read-consistency evidence, not semantic content identity.
- Spatial Reference identity is bound to ProjectId + SpatialReferenceId + DefinitionVersion + DefinitionFingerprint.
- The MapId in the identity must match PresentationContext.MapId; both identities must belong to the same Project/Map.
- The content path fails closed when no valid active Spatial Reference is available; the blank-scene path remains unchanged.
- A change to either source identity changes SceneContentIdentity even when ContextFingerprint schema 1 remains unchanged.
- Cursor-version-only and ViewportGeneration-only changes do not change SceneContentIdentity when all semantic source identities remain unchanged.
- SCID/2 must encode both identities with byte-exact field rules and pinned vectors; SCID/1 and ContextFingerprint schema 1 remain unchanged.
- The stable MapSpaceId is not duplicated in SCID/2 only if the amendment cites the current contract guarantee that MapSpaceId is immutable and one-to-one with MapId.
- The implementation audit must confirm that the first-slice projection consumes only revision-bound membership manifests and immutable content-addressed Assets; if any mutable Object Definition or other external source affects projection, its identity must also be added to the content identity or excluded from the projection.

No additional P0/P1/P2 taskbook finding remains.

## 5. Required next gates

1. Write the DESIGN-SCENE contract amendment against the current r12 draft, incorporating both source identities and the corrected NotEvaluated admission rules.
2. Make SCID/2 byte-exact and provide complete pinned vectors for Map revision changes, Spatial Reference changes, viewport-generation invariance, and cursor-version-only invariance.
3. Independently review the amended DESIGN-SCENE contract and all affected test vectors.
4. Only after contract acceptance, re-audit source and produce a new WP-40-B1 implementation taskbook.
5. Keep WP-40-B1 production implementation blocked until that taskbook is accepted and the product owner authorizes implementation.

## 6. Final disposition

**DESIGN-SCENE identity amendment taskbook v0.2: ACCEPTED.**

**DESIGN-SCENE contract amendment: NOT YET ACCEPTED / NOT YET WRITTEN.**

**WP-40-B1 production implementation: BLOCKED.**