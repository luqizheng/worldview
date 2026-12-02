# DESIGN-SCENE Identity Amendment Proposal — Independent Technical Review 02

- Date: 2026-12-02
- Reviewed artifact: `docs/map-engine/DESIGN-SCENE-IDENTITY-AMENDMENT-PROPOSAL.md`
- Proposal branch: `docs/design-scene-identity-contract-amendment`
- Reviewed baseline: `8e3d103d19ec8254c240245f305f6cb5fc012eae`
- Prior review: `DESIGN-SCENE-IDENTITY-AMENDMENT-PROPOSAL-INDEPENDENT-REVIEW-01.md`
- Disposition: **ACCEPTED FOR CONTRACT INTEGRATION — MAIN CONTRACT REVIEW PENDING**

This is a second independent technical review pass focused on the correction made after review 01. It does not constitute GitHub formal reviewer approval, acceptance of the integrated DESIGN-SCENE contract, or authorization for WP-40-B1 implementation.

---

## 1. Review scope

Rechecked:

- consistency with DESIGN-SCENE r12 §8 rule 4, which requires result-schema and assembler-version increments together when identity semantics change;
- active content assembler version and content-result schema version;
- all SCID2-V1…V8 byte streams and SHA-256 digests after the version correction;
- ContextFingerprint schema-1 generation-7/generation-8 vectors for the corrected assembler version;
- unchanged SCID1-BLANK-V1 vector and legacy SCID/1 historical vectors;
- no remaining references that describe the active M1 content assembler as v2.

No production source, tests, database, migrations or CI were changed or executed.

## 2. Finding and correction

| ID | Severity | Finding | Disposition |
|---|---|---|---|
| R2-01 | P1 | The proposal advanced content-result schema from 1 to 2 but retained `SceneAssemblerVersion = 2`, while current DESIGN-SCENE §8 rule 4 requires both versions to advance together when identity semantics change. The prior r12 proposal had already assigned assembler v2 to the content path; retaining v2 would leave the new SCID/2 identity semantics indistinguishable at the assembler-version boundary. | Fixed: the first M1 content assembler is now `SceneAssemblerVersion = 3`, content-result schema version remains 2, and SCID/2 vectors plus new ContextFingerprint schema-1 generation vectors were recomputed for assembler v3. SCID1 blank-scene remains assembler v1. |

This is a contract-level versioning correction before implementation. No compatibility adapter is needed: the project is unreleased and the prior content assembler v2 has not been implemented or shipped.

## 3. Recomputed SCID/2 vectors

The corrected canonical streams use the same field order and bytes as the prior proposal, except the final `SceneAssemblerVersion` field is now `i32 LE = 3`. The lengths remain unchanged. SHA-256 was recomputed over each full stream.

| Vector | Length | Corrected SHA-256 |
|---|---:|---|
| SCID2-V1 | 208 | `913be55b7f42a68aeaeeaab72f7de70c383569131074f4d2d0f8c22ce1e6c1ea` |
| SCID2-V2 | 208 | `af06bc760b27a23fd6120cb2c9caf2490ef08299bda72272b06abd0af1f286af` |
| SCID2-V3 | 208 | `e90b3852ad8381dddbca10dd68674bdaf577ddeeabd25d7ec65eed28c05dae3d` |
| SCID2-V4 | 208 | `a812e9a58d2cab16f384b3cc23f4535af6f77ed63e27590eeab2ded1c1f3ae38` |
| SCID2-V5 | 213 | `b47a3d5a7946d5727a0c21ce60182779825643a768c475f3e6f9f899ec290562` |
| SCID2-V6 | 208 | `cf906f0fd6b1c92d5ce9489357a2dcd45bade6cea3eff67f4df2f270f73adce4` |
| SCID2-V7 | 208 | `f2f695e38b25a746da54bee1f8695106235d15539812be5e155671ebac6dc1c2` |
| SCID2-V8 | 224 | `6dc01bb732891f12c35828a8733cbc01c4977be03d08ee4a62ce928f019675ce` |

The SCID/2 header remains schema version 2. This review's correction concerns the distinct SceneAssemblerVersion field; it does not conflate the identity encoding schema with the assembler algorithm version.

## 4. ContextFingerprint schema-1 vectors

The canonicalizer remains schema 1 and its field order/encoding is unchanged. For the SCID2-V1 base context with SceneAssemblerVersion 3:

| ViewportGeneration | Length | SHA-256 |
|---:|---:|---|
| 7 | 115 | `d6125f3019d4520d7a232de6c2591abc7d0690250bc87e41e7973becb33e02b7` |
| 8 | 115 | `342cc12fc3c9fee8d6b1d49407a57c2bc58158d0a5729044365a724d0bbf0749` |

The two ContextFingerprint values differ because schema 1 includes ViewportGeneration. SCID2-V1 remains identical because SCID/2 excludes ViewportGeneration. CursorVersion remains absent from both encodings.

Existing ContextFingerprint schema-1 vectors and historical SCID-V1…V4 bytes are not rewritten. The active source-free blank-scene vector SCID1-BLANK-V1 remains 111 bytes with SHA-256 `4e7c99ebd2dc17b8201a868ffbe0151c57dc8249fd486260a3dcdcb34350d8e0` and SceneAssemblerVersion 1.

## 5. Contract consistency verdict

- SceneAssemblerVersion 3 and content-result schema version 2 now advance together under §8 rule 4.
- SCID/2 remains schema version 2 and includes both source identities.
- The blank-scene assembler remains version 1 and uses source-free SCID/1.
- ContextFingerprint schema 1 remains unchanged; only the new content request's SceneAssemblerVersion value is 3.
- All prior proposal semantics remain unchanged: M1 content is NotEvaluated, the closed Map Initial State component set is admitted, active Spatial Reference identity participates in SCID/2, and SceneContentIdentity alone controls content freshness.
- No P0/P1/P2 findings remain after R2-01.

## 6. Acceptance boundary

**Accepted for integration into DESIGN-SCENE r13.**

The next artifact is the integrated DESIGN-SCENE r13 contract. It must apply the proposal, preserve prior review history and old vectors, update active version references to assembler v3/result schema 2, and undergo a separate independent review of the complete integrated contract.

The overall DESIGN-SCENE Extent/Scene/Ownership acceptance remains pending. WP-40-B1 production implementation remains BLOCKED until the integrated contract is independently accepted, a new source-backed implementation taskbook is accepted, and the product owner authorizes implementation.
