# PRA-03 G4 Snap Proposal — Post-G3 Integration Preflight V0.1

- Date: 2026-12-16
- Status: **READ-ONLY PREFLIGHT COMPLETE; G4 DESIGN NOT AUTHORIZED; NO IMPLEMENTATION AUTHORIZED**
- Source baseline: G3 merge commit `c37f5cbedf9c8160a3b24f707519de1a163ba810`; subsequent master commits through `3cd7c9415d664d1b16a5b7477d7fe34f1ecd1571` are documentation-only (compare confirms 3 changed documentation files, zero production/test source changes).
- Planning authority: repository-root `plan.md` §§10.77, 10.86 and PRA-03 route review V0.1.
- This report is a source-backed preflight only. It is not a G4 design contract and does not authorize implementation.

## 1. Verified current state

1. G3 is integrated by PR #128 at merge commit `c37f5cbedf9c8160a3b24f707519de1a163ba810`. PR-head CI run `49750673519` passed both Windows Debug and Release on exact head `b224db2d8e9bbe618c8f02010df883e2249d308f`.
2. G3 provides a deterministic hit-test query and typed result/candidate/evidence model. `SceneHitCandidate` identifies the source item and preserves geometry-family evidence, element/part index, representative evidence and stable rank. `SceneHitTestResult` echoes snapshot reference, content identity and viewport generation.
3. Desktop `ViewportHitTest` remains internal and is not wired to user-facing selection or snapping. Its entry can capture one immutable `ViewportFrameInput`; the result is tied to that captured frame.
4. `MapViewportBinding.CaptureFrame` captures snapshot, viewport dimensions, RenderScaling, camera and viewport generation. Viewport changes advance the generation.
5. `MapViewportControl` currently handles right-button pan and pointer-world-position reporting. It has no G3 selection or G4 snap gesture wiring; ordinary left-button pointer events continue through the existing event route.
6. ME-06 Shared Interaction & Tool Contracts V0.3 remains the higher-level interaction authority for active context, finite built-in tools, gesture lifecycle, query freshness, typed intent routing, cancellation/recovery and keyboard/pointer accessibility. It explicitly separates transient interaction from formal Domain mutation.
7. Existing spatial interaction contracts discuss broader snap kinds (including Bézier and construction guides), but the PRA-03 route review's bounded G4 baseline is narrower: Point snapping and nearest point-on-Line segment. Broader legacy proposals are not silently imported into G4 scope.

## 2. G4 design questions that remain open

The route review requires a single deterministic proposal contract to define:

- Supported snap kinds and source geometry identities.
- Whether Polygon vertices and/or boundaries are eligible. This is an explicit product interaction decision; no default is inferred.
- Priority and tie-breaking when multiple targets are within tolerance.
- Snap tolerance in logical pixels, independent of G3 hit tolerance and numerical robustness guards.
- Whether the query returns one winner or a ranked proposal set; no-candidate and Indeterminate behavior.
- Proposal identity, source snapshot/content identity, viewport generation, policy version and logical-pixel distance.
- Stale proposal invalidation and re-resolution before any later formal apply.
- Ephemeral-only behavior: no formal geometry/topology mutation, persistence or Domain write.

## 3. Important G3/G4 boundary

G3 hit candidates are not themselves snap proposals. A hit candidate describes a painted footprint match and its hit evidence; it does not by itself provide a nearest snap target coordinate, line-segment parameter, snap-kind priority or proposal identity. In particular, a G3 hit-radius query must not be treated as a complete snap-radius query.

G4 should define a dedicated proposal result and narrow-phase operation. It may reuse proven frame capture, snapshot identity, coordinate transform and G2 broad-phase seams where their contracts fit, but must not assume that G3 candidate ranking or its 6-logical-pixel default is the snap policy.

## 4. Recommended next package

**WP-PRA03-G4-DESIGN — Snap policy and proposal contract**, design-only, after explicit product-owner authorization.

Recommended bounded V1 design baseline:
- Point target candidates.
- Nearest point on existing Line segments.
- Proposal-only output; no geometry/topology mutation or persistence.
- Explicit policy for Polygon vertex/boundary inclusion before it can be implemented.
- Dedicated deterministic proposal model and independent analytic oracle.
- Exact frame/source identity and stale-result rejection.
- Separate snap tolerance and priority policy; do not inherit G3 hit tolerance/ranking implicitly.
- No Bézier support unless a current accepted V1 geometry contract and source implementation prove it is in scope.

## 5. Stop boundary

- This preflight does not start G4 design authoring or implementation.
- G4 design and implementation remain NOT AUTHORIZED under the current route record.
- G5 remains NOT AUTHORIZED and must not start in parallel.
- No UI wiring, Core Domain changes, persistence/schema, new GIS dependency or generalized concurrency infrastructure is proposed.
- The post-merge master Windows CI run `49751945250` was still in progress at the time of this preflight; exact PR-head CI is green, but the post-merge master run is a separate check.

---
*End of G4 post-G3 integration preflight V0.1.*
