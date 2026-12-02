# DESIGN-SCENE r13 — Independent Contract Review 01

- Date: 2026-12-02
- Reviewed artifact: docs/map-engine/DESIGN-SCENE-contract-v0.1.md revision r13
- Review baseline: cd4c5269eec20d519634f9e25de00903a81565a3
- Amendment source: DESIGN-SCENE-IDENTITY-AMENDMENT-PROPOSAL.md
- Proposal reviews: 01–04 (accepted for integration)
- Disposition: **ACCEPTED — r13 identity amendment**

This review accepts the integrated dual-source identity/admission amendment only. It does not complete the broader DESIGN-EXTENT / DESIGN-SCENE / Ownership combined acceptance, and it does not authorize WP-40-B1 production implementation.

---

## 1. Review scope

Reviewed the integrated r13 contract against the accepted proposal and the governing M1 Profile §3.2 amendment:

- WorldStateRevision authority and current M1 NotEvaluated semantics;
- Map Initial State and active Spatial Reference source identity types, validation and dependency direction;
- SCID/1 source-free blank-scene scope versus SCID/2 content-projection scope;
- content assembler v3 / content-result schema 2 and background subsystem result schema v1 under the same content-request ContextFingerprint;
- ContextFingerprint schema 1 preservation and SCID2-V1…V8 byte streams/digests;
- empty content versus source-free blank-scene semantics;
- source refresh, request freshness, item/manifest provenance and stale-result rejection;
- existing SCN matrix revisions and SCN-057…071;
- downstream implementation gates and historical r5–r8 records.

## 2. Findings and dispositions

| ID | Severity | Finding | Disposition |
|---|---|---|---|
| R13-01 | P1 | The first integrated r13 text had a stale SCID2-V1 digest in §6.2.5.3 (59d47…, from the assembler-v2 draft) and stale ContextFingerprint schema-1 generation-7/8 digests (16de… / 851b…, also from assembler v2). These contradicted the actual SCID2-V1 stream, which encodes SceneAssemblerVersion 3, and the corrected review-02 vectors. | Fixed: SCID2-V1's 208-byte stream independently hashes to 913be55b7f42a68aeaeeaab72f7de70c383569131074f4d2d0f8c22ce1e6c1ea. The ContextFingerprint schema-1 115-byte streams for SceneAssemblerVersion 3 independently hash to d6125f3019d4520d7a232de6c2591abc7d0690250bc87e41e7973becb33e02b7 (generation 7) and 342cc12fc3c9fee8d6b1d49407a57c2bc58158d0a5729044365a724d0bbf0749 (generation 8). The same corrected values are now present in the proposal and integrated contract. SCID2-V1…V8 lengths/digests match the accepted review-02 table. |
| R13-02 | P2 | SCN-041/SCN-042 still referred to the removed r10 §6.2.2 numbered case table. | Fixed: SCN-041 now references §6.2.6 viewport-only behavior and §6.2.7 publication gate; SCN-042 references §6.2.7 stale-result and last-known-good rules. |
| R13-03 | P2 | Historical §15.4/§15.5 records could be read as current guidance: §15.4 described the withdrawn MapInitialStateRevisionIdentity proposal as current, and §15.5 said the M1 Profile amendment was still unapplied. | Fixed: both sections are explicitly labeled historical; §15.4 states the r8 identity type/use is withdrawn by r13 and points to the current types; §15.5 states PR #69 integrated the M1 Profile amendment and that the old row is a superseded status snapshot. |
| R13-04 | P2 | The contract header and §14.5 still said r13 was merely ready for review after the independent review disposition had been reached. | Fixed: the header and sign-off table now record acceptance by independent contract review 01 while preserving the broader combined-acceptance pending status. |

## 3. Independent vector checks

- Recomputed SCID1-BLANK-V1 from its published 111-byte stream: SHA-256 4e7c99ebd2dc17b8201a868ffbe0151c57dc8249fd486260a3dcdcb34350d8e0.
- Recomputed SCID2-V1 from its published 208-byte stream: SHA-256 913be55b7f42a68aeaeeaab72f7de70c383569131074f4d2d0f8c22ce1e6c1ea.
- Recomputed ContextFingerprint schema-1 generation-7 and generation-8 streams using SceneAssemblerVersion 3: 115 bytes each, with the corrected digests recorded in R13-01.
- Confirmed the integrated SCID2-V1…V8 digest list matches the accepted proposal review-02 vector table.
- Confirmed legacy SCID-V1…V4 remain under the historical serializer section and are not active content-projection identities.
- Confirmed the active SCID/1 path is source-free blank-only; every content projection, including zero-item content, uses SCID/2.

## 4. Contract consistency verdict

- M1 Profile §3.2 remains authoritative. Current M1 content is NotEvaluated; Map Initial State and Spatial Reference identities are never converted into WorldStateRevision.Evaluated.
- The two source identities have distinct Application-owned authority and are both validated against the active Project/Map/definition binding.
- SCID/2 includes both source identities and all semantic PresentationContext fields except ViewportGeneration; ContextFingerprint schema 1 remains unchanged.
- Content assembler v3 and content-result schema 2 advance together under §8 rule 4.
- A background subsystem result inside content assembly carries the same ContextFingerprint as the content result, retains its own result schema v1, and has no standalone SCID/1 identity.
- Source-free blank scene and empty content projection are distinct, with separate schemas and identities.
- SceneContentIdentity alone governs content freshness. The coordinator rejects stale source identities even when ContextFingerprint is unchanged; the PRA-01 atomic publication and last-known-good behavior remain intact.
- The revised SCN matrix no longer contains the old blanket NotEvaluated rejection or the withdrawn single-identity construction path.
- No P0/P1/P2 finding remains after R13-01…R13-04.

## 5. Acceptance boundary

**ACCEPTED — DESIGN-SCENE r13 identity amendment.**

The accepted scope is the r13 dual-source identity/admission amendment and its associated scene-content identity, versioning, provenance, freshness and test-contract updates.

The broader DESIGN-EXTENT / DESIGN-SCENE / Ownership combined acceptance remains pending. WP-40-B1 production implementation remains BLOCKED until:

1. current source is re-audited against r13;
2. a new source-backed WP-40-B1 implementation taskbook is produced and independently accepted; and
3. the product owner explicitly authorizes implementation.

No production source, tests, project files, database, migrations, scripts or CI were changed or run in this review.
