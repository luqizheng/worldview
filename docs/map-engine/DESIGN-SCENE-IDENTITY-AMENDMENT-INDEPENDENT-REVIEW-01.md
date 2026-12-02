# DESIGN-SCENE Identity Model Amendment Taskbook — Independent Review 01

- Date: 2026-12-02
- Repository: `luqizheng/worldview`
- PR: #71
- Reviewed branch: `docs/design-scene-identity-amendment`
- Review baseline: PR #71 initial taskbook commit `89f27944c5baef28c4fd23f80c13ae9fb8bd5cdc`
- Final reviewed head: `730747ad26fe6fb6b253c74c9f3476352e7642d7`
- Review scope: taskbook semantic correctness, authority separation, encoding/versioning requirements, source and contract status, dependency chain, and scope boundaries
- Disposition: **ACCEPTED AFTER STATUS-LABEL CORRECTION — DESIGN TASKBOOK ONLY**
- Review route: product-owner-authorized technical review in this conversation; not a GitHub reviewer identity approval

---

## 1. Conclusion

The taskbook's proposed direction is technically coherent and correctly preserves the integrated M1 Profile §3.2 semantics. It establishes the necessary distinction between:

- `WorldStateRevision`, which represents authoritative reconstructed World State evaluation; and
- a separate Map Initial State revision identity used to establish the source revision of M1 scene content.

It correctly requires the Map-content identity to originate from the Application boundary's authoritative Domain read, keeps Presentation non-authoritative, separates scene-content freshness from ContextFingerprint, protects ContextFingerprint schema 1 and existing SCID/1 bytes, and admits only content that does not claim reconstructed World State while `NotEvaluated`.

One P1 documentation-status defect was found and corrected before acceptance: the taskbook initially described DESIGN-SCENE r10 as accepted. The current source contract is r12 and its header says READY FOR THIRD INDEPENDENT DESIGN REVIEW, with combined Extent/Scene/Ownership acceptance pending. The identity clauses at issue originated in r10 and remain unchanged through r12, but they are not an accepted DESIGN-SCENE contract. The taskbook, roadmap blocking statement, and WP-40-B1 source-audit records now state this accurately.

No remaining P0/P1/P2 taskbook defect was identified after that correction.

## 2. Verified contract and source findings

1. The current DESIGN-SCENE contract on the reviewed branch is revision r12. Its header records pending combined Extent/Scene/Ownership acceptance.
2. r12 explicitly says SceneItem schema, identity, fingerprint encoding and lifecycle remain unchanged by the r12 numeric-style correction.
3. The r10-era §6.2 / §6.2.1 / §6.2.3 clauses therefore remain present in r12: they include Map Initial State revision identity under `WorldStateRevision.Evaluated`, define SCID/1 from PresentationContext, and reject non-blank content assembly when `NotEvaluated`.
4. Integrated M1 Profile §3.2, merged by PR #69, forbids treating Map Initial State revision/cursor identity as `WorldStateRevision.Evaluated` and permits non-World-State scene content under `NotEvaluated`.
5. The predecessor WP-40-B1 source audit identifies the correct two semantic conflicts. The review found no reason to weaken or reopen those findings.
6. The taskbook's proposed separate identity and SCID/2 direction is consistent with the above contracts, subject to the detailed encoding and vector design being completed and independently reviewed in the subsequent DESIGN-SCENE amendment.

## 3. Findings and dispositions

### REV-01 — P1: DESIGN-SCENE acceptance state was mislabelled

**Initial finding:** The taskbook called the conflicting DESIGN-SCENE r10 rules “accepted”. The actual current contract is r12 and is marked READY FOR THIRD INDEPENDENT DESIGN REVIEW; combined Extent/Scene/Ownership acceptance remains pending.

**Correction applied:**
- Taskbook now identifies the target as the current r12 draft and explains that the identity clauses originated in r10 and remain unchanged through r12.
- `plan.md` no longer calls the conflicting clauses an accepted r10 contract; it records the current r12 review state.
- The WP-40-B1 source-audit taskbook and its review record now distinguish the accepted M1 Profile amendment from the still-pending DESIGN-SCENE draft.
- No technical contract semantics were changed by this status correction.

**Disposition:** CLOSED.

### REV-02 — P2: Map identity shape must not be prematurely frozen

The taskbook correctly treats MapId inclusion as a design decision to settle from source semantics, recommends a MapId + immutable RevisionId pair, and requires explicit Map binding even if source evidence supports a globally unique revision ID. It correctly excludes cursor-version from semantic content identity by default while retaining it as coherent-read evidence.

**Disposition:** No change required. The contract amendment must make the final choice normative and prove it against Domain identity guarantees.

### REV-03 — P2: Encoding and vector requirements must be complete in the amendment, not merely name SCID/2

The taskbook requires exact field order, widths, byte order, presence/null rules, strict string behavior, digest scope, invalid/unknown-version rejection, assembler/result-schema bump, and vectors that demonstrate active-revision sensitivity and viewport-generation invariance. It also protects the old SCID/1 and ContextFingerprint schema-1 vectors.

**Disposition:** No change required. These are acceptance gates for the next contract amendment, not omissions in this taskbook.

## 4. Semantic review

### 4.1 Identity separation

Accepted. The taskbook prohibits relabelling, wrapping, hashing or otherwise transforming a Map Initial State revision into `WorldStateRevision.Evaluated`. The separate Map-content identity has one authority source and a one-way Application → Presentation flow.

### 4.2 Scene admission while NotEvaluated

Accepted. It distinguishes content projected solely from authoritative Map Initial State from components that require reconstructed World State. Unknown or mixed-authority components fail closed.

### 4.3 Request freshness and publication

Accepted. ContextFingerprint remains the request-envelope identity; SceneContentIdentity additionally tracks Map-content revision changes that do not alter PresentationContext. Assembly checks both, plus the actual source identity and per-item provenance. Existing immutable publication rules remain in force.

### 4.4 Scope and project constraints

Accepted. The taskbook authorizes documentation/design work only. It does not authorize production code, tests, database/migrations, CI or WP-40-B1 implementation. It remains consistent with a local single-user Windows/macOS desktop product and does not introduce distributed or multi-user architecture.

## 5. Required next gates

1. Complete the DESIGN-SCENE identity amendment against the current r12 draft and its still-pending combined contract review state.
2. Independently review the amended DESIGN-SCENE contract, including every new encoding/vector and authority-admission rule.
3. Only after contract acceptance, re-audit current source and produce a new source-backed WP-40-B1 implementation taskbook.
4. Keep WP-40-B1 production implementation blocked until that taskbook is accepted and the product owner authorizes implementation.

Acceptance of this taskbook is not acceptance of the future DESIGN-SCENE amendment and is not implementation authorization.

## 6. Final disposition

**DESIGN-SCENE identity amendment taskbook: ACCEPTED.**

**DESIGN-SCENE contract amendment: NOT YET ACCEPTED / NOT YET WRITTEN.**

**WP-40-B1 production implementation: BLOCKED.**
