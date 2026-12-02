# DESIGN-SCENE Identity Model Amendment Proposal

- Version: 0.1
- Date: 2026-12-02
- Status: **ACCEPTED FOR CONTRACT INTEGRATION — MAIN CONTRACT REVIEW PENDING**
- Target: `docs/map-engine/DESIGN-SCENE-contract-v0.1.md`, current revision r12 draft
- Prerequisite: accepted taskbook `DESIGN-SCENE-IDENTITY-AMENDMENT-TASKBOOK.md` v0.2 (independent reviews 01 and 02)
- Governing contract: M1 Profile §3.2, integrated by PR #69
- Scope: design-contract amendment only; no production implementation

---

## 1. Purpose and normative effect

This proposal replaces the r10-era identity and scene-admission clauses retained in DESIGN-SCENE r12. It resolves the two original WP-40-B1 conflicts and the follow-up identity-completeness finding P1-03.

It does not change the meaning of `WorldStateRevision`, PRA-01 ContextFingerprint schema 1, the immutable Map Initial State revision model, Spatial Reference ownership, or Profile Adoption semantics.

If accepted, this proposal supersedes the following DESIGN-SCENE clauses:

- §5.3 provenance's comparison of `SceneItemSource.RevisionId` to `WorldStateRevision.Evaluated`;
- §5.4's statement that PresentationContext and revision provenance alone pin coordinate interpretation;
- §6.2 and §6.2.1's use of `MapInitialStateRevisionIdentity` as `WorldStateRevision.Evaluated`;
- §6.2.1's rejection of all non-blank scenes under `NotEvaluated`;
- §6.2.2 S1–S3 where freshness and assembly rely on ContextFingerprint plus the substituted WorldStateRevision;
- §6.2.3 SCID/1 as the active content-scene identity encoding;
- §8 rebuild/freshness rules, §9 identity failure rules, §10 test additions, §12 implementation dependencies, and §14.3–§14.5 sign-off/open-item statements that still require the prohibited M1 Profile amendment.

All historical review records and old SCID/1 vectors remain in the document as history. Their byte-level preservation does not authorize the old semantic identity substitution.

## 2. Normative identity vocabulary

The following are separate identities and must never be conflated:

| Identity | Meaning | Authority |
|---|---|---|
| `WorldStateRevision` | Whether an authoritative World State reconstruction has been evaluated | Core Domain/Application reconstruction read path; M1 remains `NotEvaluated` |
| `MapInitialStateContentIdentity` | Exact immutable time-zero Map Initial State revision used by the projection | Application, from Domain `MapInitialStateService.ReadActiveState` |
| `SpatialReferenceDefinitionIdentity` | Exact immutable Spatial Reference definition actively bound to the Map and used to interpret geometry | Application, from authoritative Map binding plus validated immutable Spatial Reference definition |
| `ContextFingerprint` | PRA-01 request-envelope identity, including ViewportGeneration | PresentationContext canonicalizer schema 1 |
| `SceneContentIdentity` | Identity of the inputs that determine one scene-content projection | DESIGN-SCENE SCID/2 |
| `SceneItem.ContentFingerprint` | Item's own geometry/style/provenance content equality contract | DESIGN-SCENE §5.6 |
| `SceneSnapshotVersion` | Publisher-assigned monotonic publication sequence | PRA-01 publisher |

A Map Initial State revision or Spatial Reference identity is never copied, wrapped, concatenated, hashed, or relabelled into `WorldStateRevision.Evaluated`.

## 3. Application-owned source identities

### 3.1 Map Initial State content identity

Introduce the immutable Application-owned result type:

```csharp
// Assembly: WorldView.Application
// Namespace: WorldView.Application.Abstractions
public sealed record MapInitialStateContentIdentity
{
    public Guid ProjectId { get; }
    public Guid MapId { get; }
    public Guid RevisionId { get; }

    // Private constructor; internal factory only.
    // Reject Guid.Empty for every field.
}
```

Its semantic identity is exactly `ProjectId + MapId + RevisionId`. The type has no public constructor, public factory or public init accessor; production creation is internal to the Application assembly.

The sole production creation path is Application code consuming the Domain authority:

1. Validate the requested Project and Map.
2. Call `MapInitialStateService.ReadActiveState(database, projectId, mapId)`.
3. Require the returned revision and cursor ProjectId/MapId to match the request.
4. Require `Snapshot.Revision.RevisionId == Cursor.ActiveRevisionId`.
5. Rely on the Domain read's fail-closed content-fingerprint and geometry-manifest verification.
6. Construct the typed identity from the returned immutable revision record.

The active cursor version is read-consistency evidence only. It is not part of the semantic identity and is not serialized into SCID/2. A cursor-version-only change that retains the same active revision does not change SceneContentIdentity.

Presentation receives the typed identity. It never queries persistence, creates GUIDs, derives identity from UI/cache state, or accepts arbitrary caller-supplied strings/GUIDs.

### 3.2 Active Spatial Reference definition identity

Introduce the immutable Application-owned result type:

```csharp
// Assembly: WorldView.Application
// Namespace: WorldView.Application.Abstractions
public sealed record SpatialReferenceDefinitionIdentity
{
    public Guid ProjectId { get; }
    public string SpatialReferenceId { get; }
    public int DefinitionVersion { get; }
    public string DefinitionFingerprint { get; }

    // Private constructor; internal factory only.
    // Reject empty ProjectId, blank SpatialReferenceId,
    // DefinitionVersion < 1, and non-canonical SHA-256 fingerprints.
}
```

Its semantic identity is exactly:

- ProjectId;
- SpatialReferenceId;
- DefinitionVersion;
- DefinitionFingerprint.

The type has no public constructor, public factory or public init accessor. The sole production creation path is Application code consuming authoritative Map and Spatial Reference facts:

1. Read the Map record for the requested ProjectId/MapId.
2. Require Map.ProjectId and Map.MapId to match the validated request.
3. Require a non-empty active Map.SpatialReferenceId for a content-scene request.
4. Read the immutable Spatial Reference definition identified by that active binding.
5. Require definition.ProjectId to equal the Map.ProjectId and definition.SpatialReferenceId to equal Map.SpatialReferenceId.
6. Validate the definition and its DefinitionFingerprint through the Domain Spatial Reference rules.
7. Copy the validated immutable identity fields into the Application-owned result type.

A missing active binding, missing definition, cross-Project definition, or invalid definition fingerprint is a fail-closed content-projection failure. A profile-free Spatial Reference is valid for an empty content projection; when any first-slice geometry manifest is present, the active definition must carry a non-null precision profile and that profile must match every manifest. The background-only blank-scene path does not require this identity.

Profile Adoption may install a new immutable definition and change the active Map binding. Such a change changes SceneContentIdentity even when the active Map Initial State revision remains unchanged.

### 3.3 Dependency direction and ownership

Both identity result types live in the existing `WorldView.Application.Abstractions` namespace inside the `WorldView.Application` assembly. The existing dependency direction remains:

`WorldView.Domain ← WorldView.Application ← WorldView.Presentation`

Application owns the authority/read composition. Domain owns the underlying records and validation. Presentation only receives and validates the immutable result types. The Map record, active Initial State snapshot/cursor and Spatial Reference definition are gathered sequentially within one Application scene-input read. After a successful source-changing Application command, the Desktop host/orchestrator immediately invokes that read use case, passes the validated identity results to Presentation, and updates the latest desired SceneContentIdentity before returning to the UI event loop or scheduling background projection work. Application never references or calls Presentation; the existing dependency direction remains one-way. There is no asynchronous gap between the successful mutation and the host's refresh/invalidation. No generic event bus, polling service, distributed coordination or multi-user concurrency infrastructure is introduced. No new assembly or project-reference cycle is introduced.

The current Map Space contract establishes one immutable MapSpaceId per Map, with MapSpaceId not independently mutable or shareable between Maps. Therefore MapId is the scene identity anchor; SCID/2 does not duplicate MapSpaceId. The amendment does not redefine Map Space ownership.

### 3.4 Projection input closure

For the WP-40-B1 first slice, the content projection input set is:

- the immutable active Map Initial State revision and its member payloads;
- the geometry-component manifests embedded in those immutable member payloads;
- the referenced immutable content-addressed Asset bytes, verified against the manifest content hashes;
- the active immutable Spatial Reference definition, including its coordinate interpretation and precision profile;
- the pinned Object Type semantics/schema and the DESIGN-SCENE assembler version;
- the semantic PresentationContext fields and style/font tokens.

The Map Initial State member's ObjectIdentityId resolves to an ObjectRecord whose ObjectTypeSemanticsId and ObjectTypeSchemaVersion are pinned at Bound; the ObjectTypeRecord.TypeKey is stable. These pins are transitively anchored by the ObjectIdentityId in the immutable Map Initial State revision, and any code-level descriptor change must bump SceneAssemblerVersion. Mutable ObjectTypeRecord.DisplayName and mutable current ObjectDefinitionRecord payload/hash are not projection inputs. The WP-40-B1 adapter must not use them to derive geometry content. If source inspection finds that any mutable Object Definition or other mutable external fact affects projected output, its validated identity/hash must be added to SceneContentIdentity before implementation; otherwise that dependency must be excluded from the projection. No untracked mutable input is permitted.

The Asset content hashes are already embedded in the immutable Initial State membership manifests; the Asset bytes are content-addressed and immutable. They therefore remain covered by the Map Initial State revision identity, with byte integrity re-verified before use.

## 4. WorldStateRevision and NotEvaluated admission

### 4.1 Current M1 state

For the current M1 time-zero content path:

- `PresentationContext.WorldStateRevision` remains `NotEvaluated`.
- The r8 DESIGN-SCENE proposal to change `WorldStateRevision.Evaluated` from `string` to `MapInitialStateRevisionIdentity` is withdrawn. This amendment does not change the `WorldStateRevision` API/type. A future Application-owned `WorldStateEvaluationIdentity` may be designed only with a separate accepted contract amendment.
- No Map Initial State revision or Spatial Reference identity is wrapped into `Evaluated`.
- No World State reconstruction is claimed.
- `HistoricalTime` must equal `HistoricalTime.Epoch`; a non-zero time remains `Unsupported` for this first-slice projection.

A future `Evaluated` state is allowed only when the authoritative Core Domain/Application World State reconstruction read path exists and produces stable identity semantics tied to Map, Branch and HistoricalTime. This proposal does not define or authorize a future Evaluated identity type or any arbitrary string input; a separate accepted contract amendment must define that typed authority before such content is implemented.

### 4.2 Component authority matrix

| Current component | Source | Requires reconstructed World State? | Admission while NotEvaluated |
|---|---|---:|---|
| `BlankBackgroundItem` | Presentation-only neutral background token | No | Allowed; unchanged blank-scene path |
| `ScenePointItem` for POI `location` | Active Initial State member + its immutable geometry manifest/Asset | No | Allowed |
| `SceneLineItem` for River `centerline` | Active Initial State member + its immutable geometry manifest/Asset | No | Allowed |
| `ScenePolygonItem` for Landmass `extent` | Active Initial State member + its immutable geometry manifest/Asset | No | Allowed |
| Any post-zero dynamic state, Event/Command-derived state, reconstructed world-state fact, or component whose meaning requires evaluated World State | Future World State reconstruction | Yes | Rejected |
| Unknown Object Type, unknown geometry role/family, mixed-authority or unclassified component | Unknown | Unknown | Rejected |

The Point/Line/Polygon components are projections of the formal Map Initial State, not reconstructions of the world's state at a later HistoricalTime. Their source revision is the Map Initial State revision. The component set is closed and versioned; unknown or mixed-authority inputs fail closed.

## 5. SceneContentIdentity and request freshness

### 5.1 Two active identity forms

- **SCID/1** remains the exact context-only identity for the background-only M1 blank-scene assembler v1, when no Map Initial State or Spatial Reference source is consumed. Existing SCID-V1…V4 byte streams and digests remain unchanged as historical regression vectors; the active blank-scene vector is SCID1-BLANK-V1 (§7.2).
- **SCID/2** is mandatory for every WP-40-B1 content-projection request/result, including a projection that yields zero content items, and any later content scene using this source-identity contract. SCID/1 must never identify a content-projection result because it lacks the Map Initial State and active Spatial Reference identities.

SceneContentIdentity equality is the pair `(IdentitySchemaVersion, SHA-256 digest)`. Identities from different schema versions are never compared as equal.

Within a content-scene assembly, the background subsystem result is not a standalone blank-scene identity. It is produced under the same content-request `PresentationContext` (`SceneAssemblerVersion = 3`), carries the exact same request `ContextFingerprint` as the content result, and contributes the background layer. Its subsystem result schema remains the blank/background schema v1. It does not carry or compare a separate SCID/1 identity. SCID/1 is used only when the published snapshot itself is a source-free background-only blank scene with `PresentationContext.SceneAssemblerVersion = 1` and no content-projection request.

The first content assembler uses `SceneAssemblerVersion = 3` and content-result schema version 2. The r12 draft's proposed content assembler v2 is superseded before implementation; §8 requires the assembler and result-schema versions to advance together when identity semantics change. This is a new, unreleased capability; no compatibility adapter for a previously released content schema is required.

### 5.2 SceneContentIdentity inputs

SCID/2 covers:

1. ProjectId;
2. all semantic PresentationContext fields used by SCID/1, with ViewportGeneration omitted;
3. Map Initial State RevisionId (with MapId binding checked against PresentationContext.MapId);
4. active SpatialReferenceId, DefinitionVersion and DefinitionFingerprint;
5. the existing style/font tokens and SceneAssemblerVersion.

ProjectId is encoded once. The Map Initial State identity and Spatial Reference identity must both carry that same ProjectId. MapId is encoded once from PresentationContext and must equal MapInitialStateContentIdentity.MapId. The active Spatial Reference definition must be the one bound to that same Map.

No cursor version, wall-clock timestamp, SnapshotVersion, worker/task identity, thread/process ID, UI state, cache state, or viewport generation participates in SCID/2.

### 5.3 Request identity and PRA-01 boundary

PRA-01 ContextFingerprint schema 1 is unchanged. It continues to stamp each subsystem result with the exact PresentationContext of the request that produced it; no result is relabelled.

For the content-projection subsystem, the scene-specific desired freshness key is **SceneContentIdentity alone**. ContextFingerprint remains the exact stamp of the request that produced the result; it is not part of the content-rebuild key because it includes ViewportGeneration.

- A Map Initial State revision change may leave ContextFingerprint unchanged but changes SCID/2 and issues a new content projection request.
- An active Spatial Reference definition change may leave ContextFingerprint unchanged but changes SCID/2 and issues a new content projection request.
- A semantic PresentationContext change changes SCID/2 and issues a new request.
- A ViewportGeneration-only change changes ContextFingerprint but not SCID/2 and does not issue a content projection request; the already-published snapshot remains usable by later frames under the existing viewport/frame contract.
- A cursor-version-only change that retains the active revision and active Spatial Reference definition changes neither identity and does not issue a content projection request.

The content coordinator must compare a completed candidate's SceneContentIdentity to the latest desired SceneContentIdentity immediately before assembly and again immediately before publication. A result with an old SceneContentIdentity is rejected even if its ContextFingerprint equals the current request's fingerprint. The result must also retain the exact ContextFingerprint of the request that produced it; it is never re-stamped. The final identity check and the PRA-01 publisher call occur synchronously in the same serialized coordinator turn, with no asynchronous yield between them. Likewise, the Desktop host/orchestrator must obtain and pass the post-command source identities to Presentation before any prior background result can be published; Application remains unaware of Presentation. This is the scene-specific stale-result gate; it does not alter PRA-01's generic result envelope, canonicalizer or ContextFingerprint schema.

A content result carries:
- the exact ContextFingerprint of the request that produced it;
- the SCID/2 SceneContentIdentity;
- the MapInitialStateContentIdentity actually read/projected;
- the SpatialReferenceDefinitionIdentity actually used;
- the immutable projected items.

The assembler requires all four identities to match the expected request and requires every SceneItemSource.MapId/RevisionId to match the Map Initial State identity. The assembled SceneSnapshot retains the SceneContentIdentity as immutable snapshot metadata.

### 5.4 Publication and stale-result behavior

- A result is assembled only when ContextFingerprint, SceneContentIdentity, Map Initial State identity, Spatial Reference identity, schema and every item provenance field match.
- Before publication, the content coordinator rechecks that the candidate SceneContentIdentity is still the latest desired identity.
- A superseded candidate is rejected as a whole. The previously published complete snapshot remains available until a valid replacement is ready.
- The existing PRA-01 atomic snapshot reference exchange and last-known-good behavior remain unchanged.
- No result is re-stamped or relabelled with a different ContextFingerprint. A published immutable snapshot may remain in use across viewport-only changes as existing DESIGN-SCENE §6.2.2 S4 permits; its original ContextFingerprint remains attached. No cache/reuse mechanism is introduced by this amendment.
- The design remains local single-user desktop software; this amendment adds no distributed, multi-user or generalized concurrency architecture.

## 6. SCID/2 canonical binary encoding

### 6.1 Domain header and field order

The canonical byte stream is:

| Order | Field | Encoding |
|---:|---|---|
| 1 | Domain header | ASCII `SCID` (4 bytes) + `i32 LE` identity schema version = 2 |
| 2 | ProjectId | 16 bytes using .NET `Guid.ToByteArray()` fixed mixed-endian form |
| 3 | MapId | 16 bytes using the same Guid form; must equal MapInitialStateContentIdentity.MapId |
| 4 | MapInitialStateRevisionId | 16 bytes using the same Guid form |
| 5 | BranchId | `u8 0x00` absent, or `u8 0x01` + 16-byte Guid |
| 6 | RootHistoryId | 16-byte Guid |
| 7 | HistoricalTime | `i64 LE DayNumber` + `i32 LE OffsetSeconds` |
| 8 | WorldStateRevision | `u8 0x01` = NotEvaluated; or reserved `u8 0x02` + strict SCID string (not admitted by current M1 content assembler v3) |
| 9 | Projection | `u8 0x01` = NotConfigured; or `u8 0x02` + two strict SCID strings (DefinitionId, DefinitionVersion) |
| 10 | SpatialReferenceId | strict SCID string |
| 11 | Spatial Reference DefinitionVersion | positive `i32 LE` |
| 12 | Spatial Reference DefinitionFingerprint | exactly 32 raw bytes decoded from the validated 64-character lowercase hexadecimal SHA-256 |
| 13 | StyleToken | strict SCID string |
| 14 | FontToken | strict SCID string |
| 15 | SceneAssemblerVersion | `i32 LE` (= 3 for the first content assembler) |

All Guid fields use the exact mixed-endian 16-byte representation already pinned by ContextFingerprint schema 1 and SCID/1. Every multi-byte integer is signed two's-complement little-endian. The stream excludes ViewportGeneration.

### 6.2 String rules

SCID/2 reuses the strict string rules already established for SCID/1:

- `string = [i32 LE UTF-8 byte length][strict UTF-8 bytes]`;
- legal byte length is 1…65,535;
- empty strings, oversized strings, invalid Unicode/unpaired surrogates are rejected before any byte is emitted;
- no Unicode normalization and no case folding;
- absent optional fields are represented only by their explicit presence/category byte, never by an empty string.

The SpatialReferenceId, StyleToken, FontToken and any Configured projection strings use this rule.

### 6.3 Fingerprint rules

Spatial Reference DefinitionFingerprint is validated as exactly 64 lowercase hexadecimal characters before encoding, then decoded to exactly 32 bytes. Uppercase, malformed, truncated or non-hex forms fail closed. The raw 32 bytes are written without a length prefix.

The SHA-256 digest is computed over the entire SCID/2 stream, including the domain header. No JSON serialization, concatenation of textual objects, timestamps, cursor tokens or runtime identity values participate.

### 6.4 Admission and version rules

Before emitting any byte, the encoder requires:

- ProjectId, MapId, Map Initial State RevisionId and RootHistoryId are non-empty; if BranchId is present, it is non-empty;
- MapInitialStateContentIdentity.ProjectId equals SpatialReferenceDefinitionIdentity.ProjectId;
- MapInitialStateContentIdentity.MapId equals PresentationContext.MapId;
- the Spatial Reference identity belongs to the same Project and matches the active Map binding;
- DefinitionVersion is positive;
- DefinitionFingerprint is canonical lowercase SHA-256;
- WorldStateRevision and Projection are recognized closed types; for the current M1 content assembler v3, WorldStateRevision must specifically be NotEvaluated (the reserved Evaluated wire branch is rejected);
- SceneAssemblerVersion is supported by the SCID/2 content assembler.

Any failure is a typed rejection before a partial stream or digest is returned. Unknown schema versions are rejected; cross-schema digest comparison is forbidden.

## 7. Pinned SCID/2 vectors

### 7.1 Base fixture

All vectors below use these values unless a row states otherwise:

| Field | Value |
|---|---|
| ProjectId | `20212223-2425-2627-2829-2a2b2c2d2e2f` |
| MapId | `00010203-0405-0607-0809-0a0b0c0d0e0f` |
| MapInitialStateRevisionId | `30313233-3435-3637-3839-3a3b3c3d3e3f` |
| BranchId | absent |
| RootHistoryId | `10111213-1415-1617-1819-1a1b1c1d1e1f` |
| HistoricalTime | Epoch: DayNumber 0, OffsetSeconds 0 |
| WorldStateRevision | NotEvaluated |
| Projection | NotConfigured |
| SpatialReferenceId | `test.spatial-reference/v2` |
| Spatial Reference DefinitionVersion | 2 |
| Spatial Reference DefinitionFingerprint bytes | `aabbccddeeff00112233445566778899aabbccddeeff00112233445566778899` |
| StyleToken / FontToken | `BuiltinNeutralStyle/v1` / `BuiltinFontBaseline/v1` |
| SceneAssemblerVersion | 3 |

All GUIDs and the SpatialReferenceId in this vector table are synthetic serializer-fixture inputs. The fingerprint is opaque, format-valid input for SCID/2 byte testing; it is not a claim that those bytes are the result of computing SpatialReferenceRules over the illustrative identifier. These vectors test only the Presentation canonical byte encoder. Their identity objects may be constructed through a test-only internal/friend-assembly fixture path; no public factory is permitted. Separate Application/Domain tests must prove that production identities can be minted only from actual source records validated by Domain rules. The field-isolation vectors deliberately bypass source-record validation and are never admissible production identities.

### 7.2 Pinned streams

Each stream is hexadecimal bytes, wrapped only for display. Concatenate its lines before decoding.

**SCID1-BLANK-V1 — active M1 background-only blank-scene identity**

- Inputs: MapId `00010203-0405-0607-0809-0a0b0c0d0e0f`, BranchId absent, RootHistoryId `10111213-1415-1617-1819-1a1b1c1d1e1f`, HistoricalTime Epoch, WorldStateRevision NotEvaluated, Projection NotConfigured, the baseline StyleToken/FontToken, SceneAssemblerVersion 1.
- Length: 111 bytes
- SHA-256: `4e7c99ebd2dc17b8201a868ffbe0151c57dc8249fd486260a3dcdcb34350d8e0`

```text
5343494401000000030201000504070608090a0b0c0d0e0f00131211101514171618191a1b1c1d1e1f0000000000000000000000000101160000004275696c74696e4e65757472616c5374796c652f7631160000004275696c74696e466f6e74426173656c696e652f763101000000
```


**SCID2-V1 — base identity**

- Length: 208 bytes
- SHA-256: `913be55b7f42a68aeaeeaab72f7de70c383569131074f4d2d0f8c22ce1e6c1ea`

```text
5343494402000000232221202524272628292a2b2c2d2e2f030201000504070608090a0b0c0d0e0f3332313035343736
38393a3b3c3d3e3f00131211101514171618191a1b1c1d1e1f000000000000000000000000010119000000746573742e
7370617469616c2d7265666572656e63652f763202000000aabbccddeeff00112233445566778899aabbccddeeff0011
2233445566778899160000004275696c74696e4e65757472616c5374796c652f7631160000004275696c74696e466f6e
74426173656c696e652f763103000000
```

**SCID2-V2 — active Map Initial State revision changes**

- Variation: MapInitialStateRevisionId = `40414243-4445-4647-4849-4a4b4c4d4e4f`
- Length: 208 bytes
- SHA-256: `af06bc760b27a23fd6120cb2c9caf2490ef08299bda72272b06abd0af1f286af`

```text
5343494402000000232221202524272628292a2b2c2d2e2f030201000504070608090a0b0c0d0e0f4342414045444746
48494a4b4c4d4e4f00131211101514171618191a1b1c1d1e1f000000000000000000000000010119000000746573742e
7370617469616c2d7265666572656e63652f763202000000aabbccddeeff00112233445566778899aabbccddeeff0011
2233445566778899160000004275696c74696e4e65757472616c5374796c652f7631160000004275696c74696e466f6e
74426173656c696e652f763103000000
```

**SCID2-V3 — Spatial Reference DefinitionFingerprint changes**

- Variation: DefinitionFingerprint bytes = `bbccddeeff00112233445566778899aabbccddeeff00112233445566778899aa`
- Length: 208 bytes
- SHA-256: `e90b3852ad8381dddbca10dd68674bdaf577ddeeabd25d7ec65eed28c05dae3d`

```text
5343494402000000232221202524272628292a2b2c2d2e2f030201000504070608090a0b0c0d0e0f3332313035343736
38393a3b3c3d3e3f00131211101514171618191a1b1c1d1e1f000000000000000000000000010119000000746573742e
7370617469616c2d7265666572656e63652f763202000000bbccddeeff00112233445566778899aabbccddeeff001122
33445566778899aa160000004275696c74696e4e65757472616c5374796c652f7631160000004275696c74696e466f6e
74426173656c696e652f763103000000
```

**SCID2-V4 — Spatial Reference DefinitionVersion changes**

- Variation: DefinitionVersion = 3; the fingerprint remains the same synthetic serializer input to isolate the encoded version field (not a valid source-definition tuple)
- Length: 208 bytes
- SHA-256: `a812e9a58d2cab16f384b3cc23f4535af6f77ed63e27590eeab2ded1c1f3ae38`

```text
5343494402000000232221202524272628292a2b2c2d2e2f030201000504070608090a0b0c0d0e0f3332313035343736
38393a3b3c3d3e3f00131211101514171618191a1b1c1d1e1f000000000000000000000000010119000000746573742e
7370617469616c2d7265666572656e63652f763203000000aabbccddeeff00112233445566778899aabbccddeeff0011
2233445566778899160000004275696c74696e4e65757472616c5374796c652f7631160000004275696c74696e466f6e
74426173656c696e652f763103000000
```

**SCID2-V5 — SpatialReferenceId changes**

- Variation: SpatialReferenceId = `test.spatial-reference/adopted`; the fingerprint remains the same synthetic serializer input to isolate the encoded identifier field (not a valid source-definition tuple)
- Length: 213 bytes
- SHA-256: `b47a3d5a7946d5727a0c21ce60182779825643a768c475f3e6f9f899ec290562`

```text
5343494402000000232221202524272628292a2b2c2d2e2f030201000504070608090a0b0c0d0e0f3332313035343736
38393a3b3c3d3e3f00131211101514171618191a1b1c1d1e1f00000000000000000000000001011e000000746573742e
7370617469616c2d7265666572656e63652f61646f7074656402000000aabbccddeeff00112233445566778899aabbcc
ddeeff00112233445566778899160000004275696c74696e4e65757472616c5374796c652f7631160000004275696c74
696e466f6e74426173656c696e652f763103000000
```

**SCID2-V6 — ProjectId changes**

- Variation: ProjectId = `50515253-5455-5657-5859-5a5b5c5d5e5f` in both typed source identities; the fingerprint remains the same synthetic serializer input to isolate the encoded ProjectId field (not a valid source-definition tuple).
- Length: 208 bytes
- SHA-256: `cf906f0fd6b1c92d5ce9489357a2dcd45bade6cea3eff67f4df2f270f73adce4`

```text
5343494402000000535251505554575658595a5b5c5d5e5f030201000504070608090a0b0c0d0e0f3332313035343736
38393a3b3c3d3e3f00131211101514171618191a1b1c1d1e1f000000000000000000000000010119000000746573742e
7370617469616c2d7265666572656e63652f763202000000aabbccddeeff00112233445566778899aabbccddeeff0011
2233445566778899160000004275696c74696e4e65757472616c5374796c652f7631160000004275696c74696e466f6e
74426173656c696e652f763103000000
```

**SCID2-V7 — MapId changes**

- Variation: MapId = `60616263-6465-6667-6869-6a6b6c6d6e6f`; the same value is supplied by PresentationContext and MapInitialStateContentIdentity.
- Length: 208 bytes
- SHA-256: `f2f695e38b25a746da54bee1f8695106235d15539812be5e155671ebac6dc1c2`

```text
5343494402000000232221202524272628292a2b2c2d2e2f636261606564676668696a6b6c6d6e6f3332313035343736
38393a3b3c3d3e3f00131211101514171618191a1b1c1d1e1f000000000000000000000000010119000000746573742e
7370617469616c2d7265666572656e63652f763202000000aabbccddeeff00112233445566778899aabbccddeeff0011
2233445566778899160000004275696c74696e4e65757472616c5374796c652f7631160000004275696c74696e466f6e
74426173656c696e652f763103000000
```

**SCID2-V8 — BranchId presence and value**

- Variation: BranchId = `70717273-7475-7677-7879-7a7b7c7d7e7f`.
- Length: 224 bytes
- SHA-256: `6dc01bb732891f12c35828a8733cbc01c4977be03d08ee4a62ce928f019675ce`

```text
5343494402000000232221202524272628292a2b2c2d2e2f030201000504070608090a0b0c0d0e0f3332313035343736
38393a3b3c3d3e3f01737271707574777678797a7b7c7d7e7f131211101514171618191a1b1c1d1e1f00000000000000
0000000000010119000000746573742e7370617469616c2d7265666572656e63652f763202000000aabbccddeeff0011
2233445566778899aabbccddeeff00112233445566778899160000004275696c74696e4e65757472616c5374796c652f
7631160000004275696c74696e466f6e74426173656c696e652f763103000000
```

### 7.3 Required invariance relations

For the SCID2-V1 fixture:

- ViewportGeneration 7 and 8 produce the same SCID/2 byte stream and digest:
  `59d47babe87b3cc91fe79dfb6f5a1da4347bef37a904318234010231d93d8580`.
- ContextFingerprint schema 1 remains different because it includes ViewportGeneration:
  - generation 7: 115-byte context stream; SHA-256 `16de2ece76477c6bfa3b9e7f158c4a7977ab5537ed2403c48310cbe4b15c4720`;
  - generation 8: 115-byte context stream; SHA-256 `851b42584b399321207040c9ec17b05cdcabbc71035a1b8b715ac9bc465d867a`.
- CursorVersion 1 and 2 produce the same SCID/2 bytes and digest when active revision and active Spatial Reference identity are unchanged; cursor version is not a field.
- Changing Map Initial State RevisionId changes the digest (SCID2-V2).
- Changing SpatialReferenceId, DefinitionVersion or DefinitionFingerprint changes the digest (SCID2-V3/V4/V5). Changing ProjectId and MapId changes the digest (SCID2-V6/V7). V3–V6 are raw serializer-field isolation fixtures; they are deliberately not admissible source-definition tuples. Production identity minting still requires a fingerprint validated against the complete immutable Domain definition.

### 7.4 Invalid identity vectors

The following are typed rejection tests; no byte stream or digest may be returned:

- MapInitialStateContentIdentity.MapId differs from PresentationContext.MapId.
- The Map Initial State revision ProjectId differs from the active Spatial Reference identity ProjectId.
- The Spatial Reference identity's ProjectId or SpatialReferenceId differs from the authoritative Map binding.
- DefinitionVersion is less than 1.
- DefinitionFingerprint is not exactly 64 lowercase hexadecimal characters.
- Domain SpatialReferenceRules rejects the source definition or its fingerprint.
- The Map Initial State snapshot's revision ID differs from Cursor.ActiveRevisionId.
- Any identity GUID is Guid.Empty or any required string is blank/invalid.

## 8. Scene provenance and assembly consistency

Replace the current §5.3 comparison rule:

- Every content item continues to carry `SceneItemSource.MapId`, `ObjectIdentityId`, `GeometryComponentId`, `RevisionId` and `ObjectTypeKey`.
- `SceneItemSource.MapId` must equal both PresentationContext.MapId and MapInitialStateContentIdentity.MapId.
- `SceneItemSource.RevisionId` must equal MapInitialStateContentIdentity.RevisionId.
- It must not be compared with `WorldStateRevision.Evaluated`; the current M1 content path is `NotEvaluated`.
- Every manifest's SpatialReferenceId, axis order, unit and precision-profile identity must match the validated active Spatial Reference definition used by the projection.
- The content result and assembled snapshot carry both typed source identities and SCID/2.

Any mismatch rejects the entire projection/assembly. No item is silently skipped or partially published.

## 9. Request, rebuild and failure rules

### 9.1 Rebuild triggers

A content projection is required when any of these changes:

- MapId / ProjectId semantic owner;
- BranchId, RootHistoryId or HistoricalTime;
- active Map Initial State RevisionId;
- active Spatial Reference definition identity (ID, version or fingerprint);
- WorldStateRevision category/value when a future authoritative reconstruction path exists;
- Projection, StyleToken, FontToken or SceneAssemblerVersion.

Trigger wiring is direct: after a successful Application command that appends/undoes/redoes/selects a redo branch or changes the Map's active Spatial Reference definition identity/binding, invoke the existing scene refresh path so it recomputes the desired source identities. A CursorVersion-only change may refresh the desired identity but must not start a new content projection when SCID/2 is unchanged. No global event bus or polling is introduced.

The following do not independently trigger content projection:

- ViewportGeneration, pan, zoom, resize, DPI, clipping or visible-region changes;
- Map Initial State CursorVersion when the active RevisionId is unchanged;
- redo-child selection when the active revision remains unchanged;
- publication SnapshotVersion;
- request timestamps or runtime process state.

### 9.2 Failure behavior

| Condition | Outcome |
|---|---|
| WorldStateRevision is NotEvaluated and item is one of the closed Map Initial State Point/Line/Polygon components | Allowed |
| WorldStateRevision is NotEvaluated and component requires reconstructed World State | Rejected |
| HistoricalTime is not Epoch | Unsupported; no content snapshot |
| No active Map Initial State revision or snapshot/cursor mismatch | Domain read failure; no projection |
| No active Spatial Reference binding for content scene | Rejected |
| Missing/cross-Project/invalid Spatial Reference definition | Rejected |
| Manifest SpatialReferenceId/axis/unit/profile differs from active validated definition | Rejected |
| Result ContextFingerprint mismatch | Rejected |
| Result SCID/2 or either source identity differs from latest desired identity | Rejected as stale |
| Any item provenance MapId/RevisionId mismatch | Whole projection/assembly rejected |
| Unknown SCID schema, malformed fingerprint, invalid string or GUID | Typed rejection before encoding |
| Viewport-only change | No content rebuild; next frame uses current camera/generation |

## 10. Required SCN additions

The existing scenario identifiers remain stable, but the following r12 expectations must be revised because they encode the superseded single-identity / blank-only admission model. All other SCN-001…056 remain unchanged.

| Existing ID | r13 disposition |
|---|---|
| SCN-004 | Clarify as the **source-free blank-scene** case only: no Map Initial State revision or Spatial Reference source is read; background-only assembler v1 / SCID/1. An empty but authoritative Map Initial State revision is a content projection and is covered by SCN-070 / SCID/2. |
| SCN-035 | Replace the blanket NotEvaluated rejection: the closed Map Initial State Point/Line/Polygon set is admitted while NotEvaluated; components requiring reconstructed World State are rejected; non-Epoch remains Unsupported. |
| SCN-043 | Compare every item's MapId/RevisionId with MapInitialStateContentIdentity; never compare it with WorldStateRevision.Evaluated. |
| SCN-044 | Validate both typed identities: MapInitialStateContentIdentity (ProjectId/MapId/RevisionId) and SpatialReferenceDefinitionIdentity (ProjectId/SpatialReferenceId/DefinitionVersion/DefinitionFingerprint), including null/empty/invalid cases. |
| SCN-045 | Reject invalid or mismatched source identities before SCID/2 encoding; current content path remains NotEvaluated and no Map/SR identity is admitted into Evaluated. |
| SCN-046 | Verify SCID/1 historical vectors remain byte-identical and SCID/2 uses its own versioned encoding; no Map revision is serialized as Evaluated. |
| SCN-052 | Reflection/compile probes confirm both Application-owned identity types have private constructors, internal-only factories and no public init setters. |
| SCN-053 | Application minting tests prove Map Initial State identity comes from ReadActiveState and Spatial Reference identity from the active Map binding plus validated immutable definition. |
| SCN-054 | Architecture tests prove both identity types live in WorldView.Application and preserve Domain ← Application ← Presentation; Desktop orchestrates the handoff. |
| SCN-055 | No empty, cross-Project, cross-Map, stale, UI-supplied or otherwise forged source identity can reach SCID/2; Evaluated remains prohibited for the current M1 content path. |
| SCN-056 | Recheck historical SCID/1 vectors, active SCID1-BLANK-V1, SCID2-V1…V8 and ContextFingerprint schema-1 vectors; schema 1 and old bytes remain unchanged. |

Append the new SCN-057…070 cases below without renumbering any existing scenario identifier:

| ID | Test | Input | Expected |
|---|---|---|---|
| SCN-057 | Map Initial State identity authority | ReadActiveState result with matching and mismatched ProjectId/MapId/RevisionId/Cursor.ActiveRevisionId | Only the exact authoritative snapshot/cursor pair yields the typed identity |
| SCN-058 | Spatial Reference identity authority | active Map binding, immutable definition, altered fingerprint, cross-Project definition | Only the validated active immutable definition yields the typed identity |
| SCN-059 | Map revision freshness | same ContextFingerprint and Spatial Reference identity; change only active RevisionId | SCID/2 changes; old result is rejected |
| SCN-060 | Spatial Reference freshness | same ContextFingerprint and Map Initial State RevisionId; change SR ID/version/fingerprint | SCID/2 changes; old result is rejected |
| SCN-061 | Cursor and viewport invariance | change CursorVersion only; change ViewportGeneration only | SCID/2 unchanged; ContextFingerprint changes only for viewport generation |
| SCN-062 | NotEvaluated content admission | background, POI point, River line, Landmass polygon | all closed Map Initial State components admitted under NotEvaluated |
| SCN-063 | World-State-required component | inject post-zero or reconstructed-state component under NotEvaluated | rejected before snapshot publication |
| SCN-064 | Dual-identity stale result | result has old Map identity or old SR identity while ContextFingerprint matches | whole candidate rejected; last-known-good snapshot retained |
| SCN-065 | SCID/2 pinned vectors | V1–V8 streams and digests | exact bytes/lengths/digests match §7.2 on Windows/macOS, Debug/Release |
| SCN-066 | SCID/1 preservation | verify legacy SCID-V1…V4 against test-only reference fixtures and encode active SCID1-BLANK-V1 | all historical bytes/digests remain unchanged; the blank-scene vector matches §7.2; SCID/1 production encoding is used only for the blank-scene path; historical Evaluated vectors are test-only references |
| SCN-067 | SCID/2 invalid inputs | Project/Map mismatch, invalid fingerprint, empty identity, unknown version | typed rejection before any byte is emitted |
| SCN-068 | Spatial Reference manifest binding | manifest SR ID/axis/unit/profile differs from active immutable definition | projection rejected; no partial content |
| SCN-069 | Mutable definition exclusion / type pin | change ObjectDefinitionRecord payload or ObjectTypeRecord.DisplayName without changing the Map Initial State revision; attempt to change the ObjectRecord's pinned ObjectTypeSemanticsId/schema | first-slice geometry output and SCID/2 remain unchanged for mutable display/definition data that is not a projection input; pinned type-semantics mutation is rejected; if a mutable definition is intentionally consumed, its immutable hash must be added to SCID/2 before acceptance |
| SCN-070 | Empty content projection identity | valid empty Map Initial State revision with active profile-free Spatial Reference and zero geometry manifests | content projection returns a complete empty snapshot under SCID/2; SCID/1 is reserved for the source-free background-only path |
| SCN-071 | Background result context alignment | content request with SceneAssemblerVersion 3 requires both background subsystem result and content result | both results carry the exact same ContextFingerprint; background result schema remains v1 and is not assigned a standalone SCID/1 identity; standalone blank-only request uses context version 1 / SCID/1 |

## 11. Versioning and downstream dependencies

- A source-free background-only M1 blank-scene path, when no content projection is requested and no Map Initial State or Spatial Reference source is consumed, uses `PresentationContext.SceneAssemblerVersion = 1` and SCID/1.
- Within a content-scene assembly, the background subsystem result is produced under the same content-request context (`PresentationContext.SceneAssemblerVersion = 3`) and carries the same ContextFingerprint as the content result; its own background-result schema remains v1. It is a background layer result, not a separate SCID/1 scene identity.
- Every content-projection path, including an empty content result, uses `PresentationContext.SceneAssemblerVersion = 3`, content-result schema version 2 and SCID/2. The assembler-version increment and result-schema increment are paired as required by the existing §8 rule 4.
- No change to PRA-01 ContextFingerprint schema 1 or canonicalizer.
- No change to §5.6 SceneItem ContentFingerprint encoding or its pinned vectors.
- No database migration is required: both source identities are derived from existing immutable Domain records.
- No Map Initial State, Spatial Reference or Profile Adoption semantics are changed.
- WP-40-B1 implementation must be re-audited against the accepted amendment; its taskbook must cover both source identities, Application read plumbing, result stamping, assembly checks, SCN-057…070 and mandatory Windows Debug/Release CI.
- The amendment does not authorize WP-40-B1 implementation. SCID/2 is the M1 first-slice content identity; any future content family that introduces new authoritative input categories must re-evaluate the input closure and bump the identity schema/assembler version if the encoded input set changes.

## 12. Historical clauses and sign-off

The r8 Note 1 that proposed applying a M1 Profile §3.2 exception to wrap Map Initial State identity as `WorldStateRevision.Evaluated` is withdrawn and superseded. It must not remain listed as a WP-40-B1 hard precondition.

The r8 Note 2 concerning future reuse across viewport generations remains deferred to the first viewport-dependent subsystem package. It is not implemented here.

The existing SCID/1 byte streams, digests and review records remain historical regression evidence. The SCID-V1 vector that serializes an Evaluated category is only a serialization fixture; it does not authorize M1 to construct Evaluated from a Map revision.

The amendment may be marked accepted only after an independent technical review confirms:
- both source identities have a single authoritative Application boundary;
- WorldStateRevision remains NotEvaluated for the current content slice;
- NotEvaluated content admission is capability-based and fail-closed;
- SCID/2 vectors are byte-exact and independently recomputed;
- ContextFingerprint schema 1 and all SCID/1/ContentFingerprint vectors remain unchanged;
- the scene-specific request key prevents stale results when ContextFingerprint remains unchanged but either source identity changes;
- no mutable projection input is omitted from SceneContentIdentity.

**Current disposition: ACCEPTED FOR CONTRACT INTEGRATION. The main DESIGN-SCENE r12 file is not yet modified; the integrated r13 contract still requires a separate independent review. WP-40-B1 production implementation remains blocked.**
