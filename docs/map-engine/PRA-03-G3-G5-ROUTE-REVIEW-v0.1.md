# PRA-03 G3–G5 Route and Dependency Review V0.1

- Date: 2026-12-09
- Status: Planning baseline; **does not authorize G3, G4 or G5 implementation**
- Repository baseline: `master` @ `82fd8861c922c8e8882270426c3d3ead2cc27c36`
- Authority: `plan.md`; PRA-03 Taskbook V0.5; accepted G2 review and product-owner acceptance in `plan.md §10.76`

## 1. Purpose

Convert the accepted G2 result into one serial, evidence-driven route for the remaining PRA-03 capabilities. This document resolves sequencing and known dependency boundaries; it is not implementation authorization.

G2 is complete and integrated. It provides an immutable, exact-snapshot, deterministic linear broad-phase index over eligible MapGeometry RenderBounds. The production renderer remains uncullled. G3, G4 and G5 remain separately gated.

## 2. Current verified planning facts

1. `plan.md §10.76` records G2 as APPROVED, ACCEPTED AND INTEGRATED. Its accepted final candidate is `66f5e1919d63798e9ae6f80b15f31711c61c4beb`; PR #119 and #120 are integrated by merge commits `0aff7e62d840f8de71761cc59b64ed127bde92ad` and `97ef1689bb825d4573fb9be1d94456b460fba04a`.
2. The G2 review found no P0/P1/P2. Four P3 informational follow-ups remain: Entry public construction surface; Taskbook test-count transcription; pre-existing plan §10.74 label transcription; diagnostic timing variance.
3. The Taskbook V0.5 header is a historical delivery snapshot and still says G2 implementation in progress / G3–G5 blocked. Its later G2 acceptance subsection and plan §10.76 supersede that header for current status. Do not silently rewrite the historical Taskbook version; a future versioned Taskbook should reconcile the header.
4. G3 normative requirements in Taskbook V0.5 include Point marker fill/stroke footprint, Line segment/stroke footprint, Polygon EvenOdd fill parity and separately evaluated boundary stroke, logical-pixel tolerance, captured immutable snapshot/camera, stable typed results, deterministic ranking and independent analytic oracles.
5. G4 is proposal-only. It must not mutate geometry, create topology, persist previews or bypass Application/Domain validation. Polygon vertex/boundary snapping is explicitly conditional on a separately accepted interaction policy.
6. G5 alone owns production renderer culling, preservation of existing draw order/style semantics and indexed-versus-unculled pixel equivalence.
7. V1.0 verification remains Windows Debug/Release. macOS is deferred until after V1.0.

## 3. Required serial work-package sequence

### WP-PRA03-POST-G2-BASELINE — Current-source and documentation reconciliation

**Purpose:** establish the exact post-G2 source baseline before any G3 implementation task is issued.

Tasks:
- Freshly inspect current `master`, open PRs, CI, and exact source files; do not infer source state from the G2 report.
- Verify G2 index API, Entry construction surface, RenderBounds and Snapshot identity behavior as consumed by future callers.
- Re-verify `MapSceneRenderer` fill rule, Polygon ring representation, marker/stroke rendering footprint, Line rendering footprint, camera transform and `ViewportFrameInput` capture.
- Locate the stale `ScenePolygonRings` source comment identified by the Taskbook G0 notes. Correct it as a documentation-only change if still stale; add/adjust a focused test only if necessary to prevent the comment from diverging again.
- Reconcile the G2 P3 test-count and plan §10.74 label transcription issues in the next appropriate documentation update. Do not reopen accepted G2 implementation.
- Produce a source-backed gap matrix: implemented, contract-only, missing, obsolete, and deferred.
- Draft Taskbook V0.6 (or a dedicated G3 taskbook) with current status: G2 integrated; G3/G4/G5 separately gated. Preserve V0.5 as historical evidence.

Exit:
- Exact master SHA and clean source baseline recorded.
- Stale source comment corrected and independently checked, or evidence recorded that it is already correct.
- G3 implementation files, APIs, dependencies and tests identified.
- No implementation change beyond the explicitly scoped comment correction.

### WP-PRA03-G3-DESIGN — Narrow-phase hit-test contract closure

**Purpose:** turn existing G3 requirements into implementable, testable semantics before code.

Must specify:
- Public result model: exact hit vs near-hit candidate; source object/component/item identity; geometry family; snapshot/content identity; distance and tolerance facts; diagnostics/indeterminate outcomes.
- Point hit footprint from actual marker fill/stroke rendering.
- Line distance to each supported segment, degenerate segment handling and stroke footprint.
- Polygon EvenOdd fill containment, nested-ring parity, boundary stroke evaluated separately, holes/islands, vertices and degenerate rings.
- Logical-pixel tolerance conversion through the captured viewport transform; DPI is applied only at the device boundary.
- Deterministic ordering and tie-break policy across distance, exact/near classification, geometry priority and stable identity.
- Overlap behavior, boundary inclusivity and numerical-indeterminate handling.
- Snapshot staleness and exact identity rejection.
- Independent analytic oracle and property/boundary fixtures.

Non-goals:
- No editing commands, geometry mutation, topology changes or persistence.
- No snapping or snap preview.
- No renderer culling or production Renderer integration.
- No curve support expansion beyond the currently integrated Point/Line/Polygon families unless a separate dependency is proven.

Exit:
- Design contract reviewed against actual Renderer and scene geometry source.
- Test matrix and public API ownership approved.
- Any product-visible selection policy ambiguity is raised to the product owner before implementation.

### WP-PRA03-G3-IMPLEMENT — Narrow-phase hit testing

Implement only after G3 design is reviewed and separately authorized.

Expected vertical slice:
1. Candidate retrieval through G2 index, bound to exact immutable snapshot.
2. Geometry-specific narrow-phase evaluators for Point, Line and Polygon.
3. Typed exact-hit / near-hit / no-hit / indeterminate outcomes.
4. Deterministic stable ordering.
5. Independent analytic tests, randomized deterministic tests and edge fixtures.
6. Debug/Release full Windows verification and fresh-clone independent review.

Exit:
- No hit is inferred solely from AABB overlap.
- EvenOdd fill behavior matches Renderer semantics.
- Logical-pixel tolerance is zoom-stable.
- Results are deterministic and exact-snapshot-bound.
- No formal geometry mutation or UI workflow has been introduced.

### WP-PRA03-G4-DESIGN — Snap policy and proposal contract

**Depends on accepted G3 implementation.**

Before implementation, close the policy choices:
- Point snapping and nearest point-on-Line segment are the baseline candidates.
- Whether Polygon vertices and/or boundaries are eligible is a product interaction decision, not an implementation default.
- Define enabled snap kinds, priority, tie-breaking, tolerance, no-candidate behavior, and whether multiple proposals are returned or one winner.
- Define proposal identity, source snapshot identity, viewport generation, policy/version and logical-pixel distance.
- Define stale proposal invalidation and revalidation before any later formal apply.
- Confirm proposals remain ephemeral and do not write to Domain or persistence.

Exit:
- A single deterministic proposal contract and test oracle are accepted.
- Polygon snap inclusion is explicitly decided by the product owner if it affects UX.

### WP-PRA03-G4-IMPLEMENT — Proposal-only snapping

Implement only after G4 design acceptance and explicit authorization.

Exit:
- Point and Line candidates are correct and deterministic.
- Tie/overlap cases have stable outcomes.
- Tolerance is measured in logical pixels.
- Stale snapshot/viewport proposals are rejected.
- No geometry, topology, persistence or formal command mutation occurs.

### WP-PRA03-G5-DESIGN — Renderer integration and correctness proof

**Depends on accepted G2 and representative G3/G4 contracts as needed; production integration remains G5-only.**

Must specify:
- Exact frame snapshot and immutable frame inputs.
- G2 query integration point and conservative fail-open behavior.
- Preservation of Polygon → Line → Point draw order and all style semantics.
- Empty viewport, extreme camera, invalid numeric and query-failure behavior.
- Public Entry ownership/invariant tightening decision (G2 P3-1); change only if source audit demonstrates a real invariant leak.
- CPU pixel comparison methodology: indexed path vs uncullled reference path using identical frame inputs.
- Dense/clustered/long-extent fixtures and fixed-reference performance sampling only where performance decisions require it.
- No per-item Avalonia controls, no database/Domain/file access in draw callbacks, no async scheduler or generalized concurrency infrastructure.

Exit:
- Design, pixel oracle, fixtures and performance method reviewed before implementation.

### WP-PRA03-G5-IMPLEMENT — Production renderer culling

Implement only after G5 design acceptance and explicit authorization.

Exit:
- Indexed and uncullled CPU pixel output is identical for the same snapshot/camera/viewport.
- Existing draw order and style semantics are preserved.
- Fail-open remains conservative.
- Full Windows Debug/Release tests and independent fresh-clone review pass.

## 4. Dependency graph

```text
G2 ACCEPTED + INTEGRATED
          |
          v
POST-G2 SOURCE / DOC BASELINE
          |
          v
G3 DESIGN -> G3 IMPLEMENT -> G3 REVIEW / ACCEPT
                                  |
                                  v
                         G4 DESIGN -> G4 IMPLEMENT
                                          |
                                          v
                              G5 DESIGN -> G5 IMPLEMENT
```

G4 and G5 are sequential in this programme. G5 design may reuse G3/G4 evidence, but production renderer integration does not begin until its own design gate and authorization. No parallel work-package lanes.

## 5. Cross-cutting constraints

- Read `plan.md` first; it is the top-level execution ledger.
- One work package at a time; no concurrent implementation branches.
- Windows Debug and Release are mandatory. macOS remains deferred until after V1.0.
- Single-user, single-machine, in-process architecture. Runtime async lifecycle correctness is still required where actual UI/background operations interleave; do not add generalized concurrency infrastructure.
- No new NuGet/GIS dependency without evidence and an explicit design review.
- No schema, migration, persistence or project-format work in G3–G5 absent a separately proven requirement.
- No broad UI implementation in these packages. If a real UX/product decision is needed, stop only at that decision and present a focused choice with consequences.
- G2 P3 items remain non-blocking and are addressed only in the package that owns the relevant concern.

## 6. Authorization status

This route review authorizes planning and source/documentation reconciliation only.

- WP-PRA03-POST-G2-BASELINE: planning admitted; source execution task to be issued after this route is integrated.
- G3 design: not yet authorized for implementation.
- G3 implementation: NOT AUTHORIZED.
- G4 design/implementation: NOT AUTHORIZED.
- G5 design/implementation: NOT AUTHORIZED.

A later explicit product-owner authorization is required for each implementation gate. Approval of this route document does not itself authorize code implementation.
