# DESIGN-SCENE Identity Amendment Proposal — Independent Technical Review 01

- Date: 2026-12-02
- Reviewed artifact: `docs/map-engine/DESIGN-SCENE-IDENTITY-AMENDMENT-PROPOSAL.md`
- Proposal branch: `docs/design-scene-identity-contract-amendment`
- Reviewed baseline HEAD: `14c78343486275e56921643ce13fa54ec8d97b90`
- Predecessor taskbook: `DESIGN-SCENE-IDENTITY-AMENDMENT-TASKBOOK.md` v0.2
- Disposition: **ACCEPTED FOR CONTRACT INTEGRATION — MAIN CONTRACT REVIEW PENDING**

This is a separate technical review pass over the proposed amendment. It is not a GitHub formal reviewer approval, does not accept the complete DESIGN-SCENE contract, and does not authorize WP-40-B1 implementation.

---

## 1. Review scope

Reviewed:

- semantic separation of WorldStateRevision, Map Initial State identity and active Spatial Reference identity;
- Application authority and dependency direction;
- NotEvaluated admission and current M1 component closure;
- complete projection input closure;
- SCID/1 / SCID/2 split and exact canonical byte format;
- SCID2-V1…V8 and SCID1-BLANK-V1 vectors;
- ContextFingerprint schema-1 invariance;
- request freshness, refresh triggers, stale-result rejection and publication ordering;
- source-free blank scene versus empty content projection;
- test matrix and implementation boundaries.

No production source, tests, database, migrations or CI were changed or executed.

## 2. Findings and dispositions

| ID | Severity | Finding | Disposition |
|---|---|---|---|
| R1-01 | P1 | A request key containing both ContextFingerprint and SceneContentIdentity would change on ViewportGeneration-only updates, contradicting the no-content-rebuild rule. | Fixed: SceneContentIdentity alone is the scene-content freshness key. ContextFingerprint remains the immutable stamp of the request that produced a result. |
| R1-02 | P1 | Having Application call Presentation would violate the established Domain ← Application ← Presentation dependency direction. | Fixed: Desktop host/orchestrator obtains post-command identities from the Application read use case and passes them to Presentation. Application never references Presentation. |
| R1-03 | P1 | Empty content projections and source-free blank scenes were not distinguished; a profile-free default Spatial Reference would otherwise block an empty Map. | Fixed: SCID/1 is source-free background-only; SCID/2 is used for every content projection, including zero items. A profile-free active Spatial Reference is allowed only when no geometry manifests are present. |
| R1-04 | P1 | Source identity changes could be committed without promptly updating the latest desired scene identity, allowing an old result to publish during an asynchronous gap. | Fixed: Desktop host refreshes synchronously after successful source-changing Application commands; final identity check and publisher call are in one serialized coordinator turn with no await between them. |
| R1-05 | P1 | The old r8 proposal changed Evaluated to carry a Map Initial State identity, directly contradicting M1 Profile §3.2. | Fixed: that constructor change is explicitly withdrawn. Current M1 content assembler v2 requires NotEvaluated; future Evaluated authority needs a separate accepted amendment. |
| R1-06 | P1 | Active Spatial Reference identity was missing from the scene-content input closure even though it can change independently of the Map Initial State revision and determines coordinate interpretation. | Fixed: Application-owned SpatialReferenceDefinitionIdentity is added and encoded in SCID/2; active binding and immutable definition are validated. |
| R1-07 | P1 | Mutable Object Definition or Object Type presentation fields could become untracked projection inputs. | Fixed: the proposal excludes mutable definition/display fields from the first-slice geometry projection, records the immutable Object Type semantics/schema pin, and adds SCN-069. |
| R1-08 | P1 | A source identity could be valid individually but belong to a different Project or Map than the other identity/context. | Fixed: ProjectId equality, MapId equality, active Map binding, revision/cursor equality and manifest-to-Spatial-Reference checks are explicit fail-closed admissions. |
| R1-09 | P2 | The SCID2 wire format needed byte-exact widths, byte order, field order, strict string rules, fingerprint encoding and version rejection. | Fixed: §6 defines the complete SCID/2 format, including the i32 LE schema header, Guid.ToByteArray form, raw 32-byte fingerprint and strict UTF-8. |
| R1-10 | P2 | Vector fixtures needed to distinguish serializer verification from source-authority verification. | Fixed: all vector identities are explicitly synthetic serializer fixtures; test-only internal/friend access is permitted, no public factory is allowed, and separate Domain/Application tests prove production minting authority. |
| R1-11 | P2 | SCID/1 needed a pinned vector for its new, narrow active role as the source-free blank-scene identity. | Fixed: SCID1-BLANK-V1 is added with assembler version 1; legacy SCID-V1…V4 remain test-only historical references. |
| R1-12 | P2 | A content projection yielding zero items needed a deterministic identity and publication path. | Fixed: SCID/2 applies to every content-projection request/result, including an empty result; SCN-070 covers the profile-free empty-map case. |
| R1-13 | P2 | The proposed SCID/2 header initially said unsigned while the existing SCID/1 contract and canonicalizer use a signed i32 LE version field. | Fixed: SCID/2 now uses i32 LE for its schema version as well. Positive version bytes and all pinned streams/digests are unchanged; the type semantics now match the established canonicalizer contract. |

No unresolved P0, P1 or P2 findings remain in the proposal.

## 3. Binary vector verification

The reviewer independently parsed the published hexadecimal streams and recomputed SHA-256 over the exact bytes.

| Vector | Declared bytes | Parsed bytes | SHA-256 |
|---|---:|---:|---|
| SCID1-BLANK-V1 | 111 | 111 | Match |
| SCID2-V1 | 208 | 208 | Match |
| SCID2-V2 | 208 | 208 | Match |
| SCID2-V3 | 208 | 208 | Match |
| SCID2-V4 | 208 | 208 | Match |
| SCID2-V5 | 213 | 213 | Match |
| SCID2-V6 | 208 | 208 | Match |
| SCID2-V7 | 208 | 208 | Match |
| SCID2-V8 | 224 | 224 | Match |

The ContextFingerprint schema-1 generation-7 and generation-8 vectors were also independently recomputed: both are 115 bytes, their digests match the proposal, and they differ while SCID2-V1 remains invariant across the two viewport generations.

The V3–V6 field-isolation tuples are explicitly test-only raw serializer fixtures, not admissible production source identities. The Application/Domain authority tests remain a separate required gate.

## 4. Contract consistency verdict

The proposal preserves the governing M1 Profile §3.2 semantics:

- Map Initial State RevisionId and Spatial Reference identity never become WorldStateRevision.Evaluated.
- Current M1 content scenes remain NotEvaluated.
- Only the closed Point/Line/Polygon Map Initial State component set is admitted under NotEvaluated.
- ContextFingerprint schema 1, its canonicalizer and existing vectors are unchanged.
- SceneItem ContentFingerprint schema and vectors are unchanged.
- SceneContentIdentity includes both source identities and all semantic context inputs except ViewportGeneration.
- A viewport-only change does not trigger content projection.
- A Map revision or Spatial Reference identity change does trigger projection even if ContextFingerprint is unchanged.
- Stale candidates are rejected before assembly and again immediately before atomic publication.
- Application remains independent of Presentation; Desktop orchestrates the one-way handoff.
- No database migration, production code, test implementation, event bus, polling service or distributed concurrency mechanism is introduced.

## 5. Acceptance boundary

**Accepted for integration into DESIGN-SCENE r13.**

The next artifact must apply this proposal to the main DESIGN-SCENE contract, update the affected historical/sign-off sections, and then undergo a separate independent review of the integrated r13 contract. The overall DESIGN-SCENE Extent/Scene/Ownership acceptance remains pending.

WP-40-B1 production implementation remains BLOCKED until the integrated contract is independently accepted, a new source-backed implementation taskbook is accepted, and the product owner authorizes implementation.
