# DESIGN-SCENE Identity Amendment Proposal — Independent Technical Review 04

- Date: 2026-12-02
- Reviewed artifact: \`docs/map-engine/DESIGN-SCENE-IDENTITY-AMENDMENT-PROPOSAL.md\`
- Proposal branch: \`docs/design-scene-identity-contract-amendment\`
- Reviewed baseline: \`e9febcc5b2957b6d7903669e7484416e28382df8\`
- Prior reviews: proposal independent reviews 01–03
- Disposition: **ACCEPTED FOR CONTRACT INTEGRATION — MAIN CONTRACT REVIEW PENDING**

This review resolves a composition/versioning ambiguity between the source-free blank-scene path and the background subsystem result used inside a content-scene assembly. It does not accept the integrated DESIGN-SCENE contract or authorize WP-40-B1 implementation.

---

## 1. Finding

| ID | Severity | Finding | Disposition |
|---|---|---|---|
| R4-01 | P1 | The proposal described the source-free blank scene as \`PresentationContext.SceneAssemblerVersion = 1\` / SCID/1 and content scenes as version 3 / SCID/2, while the existing §6.1 assembly contract requires the background subsystem result and content result to carry the exact same ContextFingerprint. Without distinguishing the background subsystem's result schema from the overall PresentationContext.SceneAssemblerVersion, the two-result content assembly could be read as requiring incompatible context versions or a standalone SCID/1 identity for its background layer. | Fixed: the proposal now distinguishes (a) a source-free background-only published snapshot, which uses context version 1 / SCID/1, from (b) the background subsystem result inside a content assembly, which is generated under the content request's context version 3, retains background-result schema v1, shares the exact ContextFingerprint with the content result, and carries no separate SCID/1 identity. SCN-071 pins this behavior. |

## 2. Composition consistency

- A source-free blank-only request has no Map Initial State or Spatial Reference identity, uses \`PresentationContext.SceneAssemblerVersion = 1\`, and publishes SCID/1.
- A content request uses \`PresentationContext.SceneAssemblerVersion = 3\` and SCID/2.
- Both subsystem results participating in one content assembly carry the exact same ContextFingerprint of the content request. The background subsystem result's own result schema remains v1; it is not a separate SceneContentIdentity.
- Content result schema v2 and content assembler v3 remain paired under DESIGN-SCENE §8 rule 4.
- The SCID/2 encoding continues to include SceneAssemblerVersion 3; the SCID1-BLANK-V1 vector remains context version 1 and is unchanged.
- ContextFingerprint schema 1 remains unchanged.

No additional P0/P1/P2 finding remains after R4-01.

## 3. Acceptance boundary

**Accepted for contract integration into DESIGN-SCENE r13.**

The integrated contract must explicitly carry the same distinction in §6.1, §6.2, §7 and the test matrix, including SCN-071. The complete integrated contract requires its own independent review.

The overall DESIGN-SCENE Extent/Scene/Ownership acceptance remains pending. WP-40-B1 production implementation remains BLOCKED until r13 is independently accepted, a new source-backed implementation taskbook is accepted, and the product owner authorizes implementation.
