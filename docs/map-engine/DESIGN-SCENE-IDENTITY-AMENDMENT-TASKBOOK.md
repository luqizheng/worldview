# DESIGN-SCENE Identity Model Amendment — Source Audit and Contract Amendment Taskbook

- Version: 0.2 (review 02 amendment)
- Date: 2026-12-02
- Status: **AMENDED — READY FOR INDEPENDENT REVIEW 02**
- Repository: https://github.com/luqizheng/worldview
- Baseline: WP-40-B1 admission branch `docs/wp-40-b1-admission-audit`, HEAD `4e9edbd2ecddd5b59ac4735e4f956dfaf425566e`
- Predecessor: PR #70 (WP-40-B1 source audit / contract conflict record; not yet merged)
- Target contract: `docs/map-engine/DESIGN-SCENE-contract-v0.1.md` (current r12 draft; r11–r12 explicitly leave scene identity and lifecycle semantics unchanged; combined Extent/Scene/Ownership acceptance remains pending)
- Governing amendment: `docs/map-engine/PRA-01_M1_IMPLEMENTATION_PROFILE_v1.md` §3.2, integrated by PR #69
- Execution: serial, single-machine; Windows Debug/Release mandatory for later implementation; macOS informational/non-blocking

---

## 1. Objective

Resolve the two P1 contract conflicts recorded by WP-40-B1 source audit without weakening the accepted M1 Profile §3.2 semantics, and ensure the replacement scene identity covers every mutable authoritative input that affects geometry interpretation. The source-audit record calls the conflicting DESIGN-SCENE clauses “accepted r10”; that acceptance label is not supported by the current contract header and is corrected here: the relevant clauses persist in the current r12 draft, while combined Extent/Scene/Ownership acceptance remains pending.

The amendment must distinguish:

1. **World State evaluation identity** — represented only by `WorldStateRevision`; and
2. **Map Initial State content revision identity** — the authoritative revision of the Map Initial State snapshot from which the M1 scene content is projected.

A Map Initial State revision is authoritative Map content, but it is not an evaluated World State. The design must not solve the conflict by renaming, wrapping, hashing, concatenating or relocating the Map revision identity into `WorldStateRevision.Evaluated`.

This is a design-contract task only. It does not authorize WP-40-B1 production implementation.

## 2. Authority and dependency order

Normative authority, in descending order for this subject:

1. Core Domain contracts own Map Initial State revision/cursor semantics and the authoritative `MapInitialStateService.ReadActiveState` read.
2. The integrated M1 Profile §3.2 amendment owns the meaning and admission of `WorldStateRevision`.
3. PRA-01 owns `PresentationContext`, ContextFingerprint schema 1 and immutable snapshot/publication invariants.
4. DESIGN-SCENE owns scene-content projection identity, scene assembly admission, content freshness and scene-specific encoding.

The amendment must preserve the M1 Profile §3.2 amendment as accepted in PR #69. It must also be reviewed against the current DESIGN-SCENE r12 draft, not an assumed accepted r10 contract; the amendment may be used to resolve the identity clauses before the combined Extent/Scene/Ownership contract is accepted. DESIGN-SCENE may specialize scene-content identity but may not redefine World State identity or alter PRA-01's generic request-envelope semantics.

PR #70 is the source-audit predecessor and is currently an open Draft PR. This taskbook branch is intentionally based on its branch, not on `master`, so the dependency is explicit and the PR can be reviewed as a stacked change. Do not merge either PR without the product owner's explicit authorization.

## 3. Source and contract baseline — verified

### 3.1 Conflicting DESIGN-SCENE draft rules (r10-era identity clauses, retained in r12)

The following current r12 draft rules are the amendment target. They originated in the r10-era identity contract and remain present because r11–r12 did not change identity semantics. They are not described as an independently accepted DESIGN-SCENE contract: the contract header records that combined Extent/Scene/Ownership acceptance is still pending.

- §6.2 defines `SceneContentIdentity` as a digest of PresentationContext fields other than `ViewportGeneration`; it includes `WorldStateRevision`.
- §6.2.3 defines SCID/1 by reusing the PresentationContext canonical field encodings, with the `SCID` domain header and `ViewportGeneration` omitted.
- §6.2.1 defines a proposed `MapInitialStateRevisionIdentity`, then requires it to be wrapped by `WorldStateRevision.Evaluated`.
- §6.2.1's assembly table rejects a non-blank content scene when `WorldStateRevision.NotEvaluated`.
- §12 item 1 and §14.3 Note 1 prescribe minting the Map Initial State revision identity from `MapInitialStateService.ReadActiveState` and wrapping it as `Evaluated`; they restrict `NotEvaluated` to the blank-scene path.
- §6.2.2 S1–S3, §8 and the SCN tests use SceneContentIdentity for request triggering, freshness, assembly validation and stale-result rejection.

### 3.2 Governing M1 Profile §3.2 rules

The integrated amendment establishes:

- `WorldStateRevision` means the identity of an authoritatively evaluated World State, not any generic Map-associated revision.
- Map Initial State revision ID and active cursor/version must not be used, copied, concatenated, hashed or relabelled as `WorldStateRevision.Evaluated`.
- Extent, Spatial Reference, Coordinate Precision Profile, Profile Adoption provenance, ContextFingerprint and Scene Snapshot identities are also not WorldStateRevision.
- M1 remains `NotEvaluated` until an authoritative Core Domain/Application World State reconstruction read path exists, with stable semantics tied to Map, Branch and HistoricalTime.
- A scene may contain content that does not claim to represent reconstructed World State while `NotEvaluated`; only components that require evaluated World State are prohibited in that state.

### 3.3 Current source facts from WP-40-B1 audit

At the PR #69 merge baseline (source-audit baseline `5a6f26e80068a46a983b495955763719fa695700`):

- `WorldStateRevision` is a Presentation type with `NotEvaluated` and `Evaluated(string)`; the latter currently accepts any non-whitespace string.
- The current M1 PresentationContext factory supplies `NotEvaluated`.
- `PresentationContextCanonicalizer` schema 1 serializes the category and the Evaluated string; it does not establish the authority of that string.
- Domain's `MapInitialStateService.ReadActiveState` returns the authoritative active snapshot/cursor; `Snapshot.Revision.RevisionId` identifies the immutable active revision.
- Application use cases already consume that Domain authority.
- No authoritative World State reconstruction read model was identified.
- Project dependency direction is Domain ← Application ← Presentation; Application does not reference Presentation.

The exact source paths and blob identities are recorded in the predecessor WP-40-B1 audit taskbook. Reconfirm them against the then-current source before implementation; this design taskbook does not treat a historical blob as proof of future source state.


### 3.4 Additional source facts: Spatial Reference is a separate scene-content input

The follow-up source audit found a third identity-completeness issue that was not included in the original two WP-40-B1 P1 findings:

- `MapInitialStateRevisionRecord` carries `ProjectId`, `MapId`, immutable `RevisionId`, and the complete revision content/fingerprint. `MapInitialStateCursorRecord` separately carries the mutable active-revision pointer and `CursorVersion`.
- `MapRecord` carries `ProjectId`, `MapId`, stable `MapSpaceId`, and the active `SpatialReferenceId` binding.
- `SpatialReferenceDefinitionRecord` is immutable and carries `ProjectId`, `SpatialReferenceId`, `DefinitionVersion`, and `DefinitionFingerprint`; the fingerprint covers the definition's typed interpretation and precision-profile content.
- `MapSpatialReferenceService.AdoptDefinition` is an explicit path that installs a new immutable Spatial Reference definition and rebinds the Map. Therefore the active Spatial Reference identity can change while the Map Initial State revision remains unchanged.
- DESIGN-SCENE §5.4 defines scene coordinates in the Map's bound Spatial Reference and states that context/revision provenance pins their interpretation. However, current `PresentationContext` contains MapId but no ProjectId or Spatial Reference identity; ContextFingerprint schema 1 likewise contains no Spatial Reference fields.
- First-slice geometry manifests bind `spatial_reference_id`, axis order, unit and precision-profile identity; their Asset content hashes are embedded in the immutable Initial State membership payload. Asset bytes are content-addressed and immutable. The current source path stores the manifests in `InitialObjectRecord.MembershipPayloadJson`, not in the active cursor.

Consequently, `PresentationContext fields + Map Initial State RevisionId` alone are not a complete SceneContentIdentity. If the Map's active Spatial Reference definition is re-adopted, the scene's coordinate interpretation / validation context may change without changing the active Initial State RevisionId or ContextFingerprint. A cached/published scene identity could then be incorrectly treated as fresh.

## 4. Required semantic model

### 4.1 Preserve WorldStateRevision unchanged in meaning

1. The current M1 time-zero scene context carries `WorldStateRevision.NotEvaluated`.
2. The M1 content-scene path must not manufacture `Evaluated` from a Map Initial State revision.
3. A future `Evaluated` value remains reserved for an authoritative World State reconstruction read path, with explicit Map/Branch/HistoricalTime semantics.
4. The amendment must not weaken or bypass the M1 rule that components requiring evaluated World State are unavailable while `NotEvaluated`.

### 4.2 Introduce a separate Map Initial State content identity

Define a typed, Application-owned identity for the immutable Map Initial State revision used by content projection. Its semantic binding is `ProjectId + MapId + RevisionId` (MapId must equal the PresentationContext MapId); the encoder may avoid duplicating MapId because it is already encoded in the context, but the type and boundary validation must retain it. The design must normatively specify:

- the identity's semantic name and fields;
- explicit validation that the identity's MapId equals the MapId in the validated PresentationContext;
- that the immutable revision identity is sourced only from the authoritative `ReadActiveState` result;
- that the active cursor/version is a read-consistency token, not a World State revision and not automatically part of content identity;
- how the identity is carried from Application to Presentation without introducing a project-reference cycle;
- how a result proves which Map Initial State revision it projected.

Recommended and now required shape: the identity value contains ProjectId, MapId and the immutable Map Initial State RevisionId. The active cursor/version remains read-snapshot validation evidence, not scene identity. This avoids cross-Project/Map aliasing and avoids forcing a persistence cursor token into semantic content identity.

Presentation consumes the validated typed value. Presentation must not query persistence, mint the identity, infer it from UI/cache state, or accept a caller-supplied arbitrary string/GUID as authoritative.


### 4.3 Introduce a separate active Spatial Reference definition identity

The scene-content input set must also carry a typed Application-owned identity for the Spatial Reference definition actively bound to the Map. Its semantic fields are:

- `ProjectId`;
- `SpatialReferenceId`;
- `DefinitionVersion`;
- `DefinitionFingerprint`.

The Application boundary obtains the Map's current binding from the authoritative Map record, reads the matching immutable definition, validates its fingerprint and Project ownership, and constructs the typed identity. The identity must be rejected if the Map binding is absent, the definition is missing, the definition belongs to another Project, or its fingerprint fails validation. For the WP-40-B1 Point/Line/Polygon content path, a missing active Spatial Reference is a fail-closed projection failure; the blank-scene path remains unaffected.

The Spatial Reference identity is not a `WorldStateRevision` and must not be placed into that field. It is a separate scene-content input because DESIGN-SCENE §5.4's coordinate interpretation and the first-slice geometry manifests depend on it. The Map's stable `MapSpaceId` is already functionally bound one-to-one to MapId under the current Map Space contract and is not independently mutable; the amendment must cite that guarantee and may therefore use MapId as its scene identity anchor rather than duplicating MapSpaceId.

The identity must be carried Application → Presentation as validated immutable data. Presentation must not query the Map, Spatial Reference store or persistence. Profile Adoption changes the active immutable definition identity and therefore changes SceneContentIdentity even if the Map Initial State revision is unchanged.

### 4.4 Separate scene-content identity from ContextFingerprint

Keep PRA-01 `PresentationContext` and ContextFingerprint schema 1 unchanged.

The amended DESIGN-SCENE contract must define SceneContentIdentity as a scene-specific identity over:

- the semantic PresentationContext fields currently used by SCID, excluding `ViewportGeneration`; and
- the separate typed Map Initial State content identity; and
- the separate typed active Spatial Reference definition identity.

The encoding must retain the WorldStateRevision category/value as a distinct field. For the current M1 path that field is `NotEvaluated`. It must not replace that field with the Map Initial State identity.

The content projection result must carry enough typed evidence to bind:
- the request's unchanged ContextFingerprint;
- the expected SceneContentIdentity;
- the Map Initial State content identity actually read/projected;
- the active Spatial Reference identity actually used to interpret and validate the geometry.

Assembly must reject a mismatch between any of those values and the expected request. Each projected item's source/provenance revision must match the Map Initial State revision from which it was projected; it must not be compared to a fabricated WorldStateRevision value.

### 4.5 Versioned encoding and vector migration

SCID/1 currently encodes PresentationContext only and has four pinned vectors SCID-V1…V4. Do not silently change its bytes or redefine its meaning under the same schema label.

The amendment must choose and fully specify an explicit new identity schema (recommended: **SCID/2**) whose domain header/version and field table include the separate Map Initial State identity. It must specify:

- exact field order, byte widths, byte order, null/presence rules and string rules;
- ProjectId + MapId + Map Initial State RevisionId identity encoding and cursor-token exclusion;
- active Spatial Reference identity encoding (ProjectId, SpatialReferenceId, DefinitionVersion, DefinitionFingerprint); MapId must match the identity's Map binding;
- explicit validation that the active Spatial Reference identity and Map Initial State identity belong to the same Project/Map;
- hash algorithm and complete byte-exact examples;
- unknown-schema and invalid-identity fail-closed behavior;
- whether old SCID/1 remains as a context-only historical encoding or is retired from active V1 use;
- new pinned vectors proving that changing the active Map Initial State revision changes SceneContentIdentity; changing the active Spatial Reference identity changes SceneContentIdentity; changing only ViewportGeneration or cursor version while the active revision and Spatial Reference definition remain unchanged does not;
- preservation of all existing SCID/1 and ContextFingerprint schema-1 vectors as historical regression evidence;
- the required scene-content assembler/result-schema version bump and compatibility rejection rules.

Do not change ContextFingerprint schema 1, its canonicalizer, its byte streams or its pinned vectors. Do not change the independent §5.6 SceneItem ContentFingerprint encoding unless a separate finding proves it is necessary; scene-level freshness and item-content equality are different identities.

### 4.6 Request, cache, publication and stale-result rules

Reconcile §6.2.2 S1–S5 and §8 against the new identity:

1. A change to the active Map Initial State content identity or active Spatial Reference definition identity triggers a new scene-content projection even when the PresentationContext and ContextFingerprint are unchanged.
2. Viewport-only changes still do not trigger scene-content projection.
3. The latest desired SceneContentIdentity, not ContextFingerprint alone, governs whether a result is stale.
4. A result may publish only if its ContextFingerprint matches the request envelope, its SceneContentIdentity matches the latest desired content identity, its typed Map Initial State identity and Spatial Reference identity match the identities actually used for projection, and the request is still the latest issued request under PRA-01 publication rules.
5. A superseded candidate is rejected atomically; the previously published complete snapshot remains live until a valid replacement is ready.
6. Do not add cross-fingerprint result reuse or caching beyond existing DESIGN-SCENE rules. Any future viewport-dependent reuse remains a separate PRA-01 amendment.
7. Cursor-version changes that leave the immutable active revision unchanged must not cause a content rebuild solely because a persistence cursor token changed, unless the source audit proves that the cursor change changes the projected content. A Spatial Reference binding/definition change must cause a rebuild. The implementation must use authoritative Map/Spatial Reference reads plus the snapshot/cursor read to establish a coherent source input set.

### 4.7 NotEvaluated scene admission

Replace the blanket rule “NotEvaluated permits only blank-scene assembly” with an explicit content-capability admission model:

- Blank background-only scene with `NotEvaluated`: legal, unchanged.
- M1 time-zero Map Initial State content projection with `NotEvaluated`: legal when every included component is derived solely from the authoritative Map Initial State snapshot and does not claim reconstructed World State.
- Any component whose semantics require evaluated World State: rejected while `NotEvaluated`.
- Future reconstructed World State content: requires a real authoritative World State reconstruction read path and `Evaluated`; it is not enabled by this amendment.

The contract must identify the current WP-40-B1 component set and classify each component's authority requirement. Unknown or mixed-authority components fail closed rather than being silently admitted.

## 5. Required DESIGN-SCENE sections to amend

At minimum, reconcile:

- §3 overview / identity vocabulary if it currently implies a single generic revision;
- §5.2 source/provenance identity fields and their Map Initial State semantics;
- §6.1–§6.2.3 content result envelope, identity definition, canonical encoding and assembly admission;
- the Application read boundary for the active immutable Spatial Reference definition and its typed identity;
- §6.2.2 request/publication rules;
- §8 rebuild/freshness/version rules;
- §9 failure handling;
- §10 SCN-001…056 test corpus, adding cases for the separate Map revision and Spatial Reference identities, NotEvaluated content admission, active revision or Spatial Reference change with unchanged ContextFingerprint, cursor-version-only invariance, viewport-generation invariance, stale-result rejection and vector/version guards;
- §12 downstream implementation dependencies;
- §14.3–§14.5 historical notes/sign-off/open items so they no longer direct the reader to apply the prohibited Note 1;
- §15.2 and later revision-history sections, preserving prior vectors and historical review records.

Do not rewrite unrelated geometry, style, bounds, renderer, PRA-05, Theme or spatial-reference contracts.

## 6. Explicit non-goals

- No production code, tests, project files, database schema, migrations, scripts or CI changes.
- No World State reconstruction read model.
- No change to Map Initial State, Map Extent, Spatial Reference or Profile Adoption domain semantics.
- No ContextFingerprint schema-1 change.
- No silent mutation of SCID/1 or the existing SCN/SCID pinned vectors.
- No scene persistence or cache infrastructure.
- No PRA-03 spatial index, hit testing, snapping or editing UI.
- No Theme System work.
- No distributed, multi-user or generalized concurrency architecture.
- No change to the Windows/macOS desktop product scope.

## 7. Required deliverables and sequence

1. Independently review this taskbook for semantic correctness, source grounding, identity separation, encoding completeness and scope.
2. Resolve review findings; record exact dispositions.
3. Produce the DESIGN-SCENE contract amendment as a separate, narrowly scoped documentation change.
4. Independently review the amended contract and all affected vectors/test requirements.
5. Only after the amended DESIGN-SCENE contract is accepted, re-audit current source and produce a new source-backed WP-40-B1 implementation taskbook.
6. WP-40-B1 implementation remains blocked until the new implementation taskbook is independently accepted and the product owner authorizes implementation.

A taskbook review is not approval of the eventual contract amendment. Contract acceptance is not implementation authorization.

## 8. Acceptance criteria

This taskbook is accepted only when an independent technical review confirms:

- no path remains that treats Map Initial State revision/cursor identity as `WorldStateRevision.Evaluated`;
- the M1 `NotEvaluated` semantics are preserved while non-World-State content is explicitly admitted;
- the separate Map-content and active Spatial Reference identities each have a single authoritative source and a non-cyclic Application → Presentation flow;
- SCID/2 (or an explicitly justified alternative) is byte-exact, versioned and testable;
- ContextFingerprint schema 1 and all existing pinned vectors remain unchanged;
- scene request freshness, assembly and stale-result rejection use the request envelope plus both separate source identities correctly;
- current scene components are classified by authority requirement;
- implementation, tests, database and CI remain out of scope.

**Current disposition: AMENDED — READY FOR INDEPENDENT REVIEW 02. No DESIGN-SCENE amendment or production implementation is authorized by this taskbook alone.**
