# PRA-03 — Projection, Spatial Index and Geometry Interaction Implementation Taskbook V1.16

- Date: 2026-12-16
- Status: **G1/G2 APPROVED AND INTEGRATED; G3 DESIGN V0.3 ACCEPTED AND INTEGRATED; G3 IMPLEMENTATION INTEGRATED / COMPLETE (INDEPENDENT REVIEW PASS-with-notes; exact PR-head Windows Debug/Release CI success; PR #128 merged); FINAL IMPLEMENTATION TREE `14c73543` — LOCAL FULL SUITES DEBUG 2235/2235, RELEASE 2231/2231, EXIT 0; G4 DESIGN V0.4 ACCEPTED / POINT+LINE ONLY; G5 DESIGN V0.3 ACCEPTED / JOINT REVIEW PASS; IMPLEMENTATION NOT AUTHORIZED**
- Supersedes: V1.14 for the final G5 contract metadata reference correction; V1.14 and earlier remain unchanged as historical records.
- Planning authority: repository-root `plan.md` §10.95 (current G4/G5 joint design acceptance); this Taskbook owns PRA-03 work-package detail.
- Implementation record: `docs/map-engine/PRA-03-G3-IMPLEMENTATION-REPORT-v0.1.md` (final closure state in report §10/§10.1/§11)
- Independent review: `docs/map-engine/PRA-03-G3-IMPLEMENTATION-INDEPENDENT-REVIEW-v0.1.md` (PASS-with-notes; 13/13 acceptance criteria satisfied; no P1/P2 blocking findings) — review evidence bound to its original head `dc220fd411e0418130ac2c2b7c04bf97524bb7b9`
- Execution: branch `impl/pra-03-g3-hit-testing-v0.1` from `master` @ `f00fc9cbedf2eb1d879a0aa218f784285ceb08f3`; serial phases P0–P6; commit chain `32e4b08a` (P0/P1) → `4ee2f9d3` (P2/P3) → `73ea65c0` (P4) → `dc220fd4` (P5) → `eb847d21` (P6 review fixes + records) → `7feeaf46` (CI-constraint record) → **`14c73543` (final implementation tree)** → `0bceff3c` + closure records (docs-only; code tree unchanged)

## 1. Final gate ledger

| Gate | Status | Evidence |
|---|---|---|
| G1 coordinate/projection foundation | APPROVED / ACCEPTED / INTEGRATED | `plan.md` historical G1 entries |
| G2 immutable snapshot spatial index | APPROVED / ACCEPTED / INTEGRATED | `plan.md` §10.76; PR #119/#120 |
| G3 design V0.3 | ACCEPTED / INTEGRATED | PR #125 (`8aae8dbf`); targeted review PASS |
| **G3 implementation** | **EXECUTED / PASS** | implementation report V0.1 (final tree `14c73543`, §10/§10.1); final local full suites Debug **2235/2235**, Release **2231/2231**, both exit 0 |
| **G3 independent review** | **PASS-with-notes — COMPLETE** | review V0.1 on `dc220fd4`; post-fix delta `7feeaf46`→`14c73543` re-verified as one numeric test file + four docs — **zero production code**, so no production-code re-review is restarted; fix delta independently re-reviewed by a second fresh-eyes reviewer **PASS-with-notes** (review report §5; two P3 comment errata accepted-as-recorded) |
| **Pull request** | **NOT CREATED — product-owner action** | no PR exists for the branch (read API checked 2026-12-16); PR creation access-gated for the workspace token (GraphQL `createPullRequest` / REST `POST /repos/…/pulls` / `workflow_dispatch` all HTTP 403, verified live 2026-12-16; push works); compare URL + prepared description delivered (`docs/map-engine/PRA-03-G3-PR-DESCRIPTION-v0.1.md`, final delivery report) |
| **PR CI (Windows Debug/Release)** | **PASS** | exact-head workflow run `49750673519`; Windows Debug and Release both completed successfully on `b224db2d8e9bbe618c8f02010df883e2249d308f` |
| **Integration (merge)** | **INTEGRATED** | PR #128 merged; merge commit `c37f5cbedf9c8160a3b24f707519de1a163ba810`; post-merge master CI run `49751945250` was still in progress at ledger update time |
| G4 design | **AUTHORIZED — combined design package** | `PRA-03-G4-G5-COMBINED-DESIGN-WORK-PACKAGE-v0.1.md`; implementation remains not authorized |
| G5 design | **AUTHORIZED — combined design package** | `PRA-03-G4-G5-COMBINED-DESIGN-WORK-PACKAGE-v0.1.md`; implementation remains not authorized |

## 2. Final implementation tree and evidence

- **Final implementation tree:** `14c73543347e7727f95acf1c61cbfe753f7549d5` (short `14c73543`); baseline `f00fc9cbedf2eb1d879a0aa218f784285ceb08f3`. `git diff --name-status f00fc9cb 14c73543` = **23 files: 22 added (7 Presentation/Desktop production files — 6 new `Scene/HitTesting/` files + internal `Rendering/ViewportHitTest.cs`; 12 test files; 3 new docs) + 1 modified (`plan.md`)**. Prohibited seams (`MapSceneRenderer`, `MapViewportBinding`, `MapViewportControl`, `SnapshotSpatialIndex`, `ViewportQueryRegion`, formal geometry types, Domain/Application code, persistence) are **zero-change**, verified from the diff name list.
- **Commits after the final tree are docs-only** (`0bceff3c` CI/PR backfill; this closure record): the production/test code tree is byte-identical to `14c73543`.
- **Windows evidence on the final tree (local, implementer-run):** Debug 2235/2235, Release 2231/2231, both exit 0. The reviewer-side independent re-run remains bound to `dc220fd4` (Debug 2232/2232, Release 2228/2228, exit 0). These are distinct evidence classes; neither substitutes the other.
- **Local verification vs GitHub CI:** the local full suites above are the recorded correctness evidence. GitHub PR CI has not run (PR not created; access-gated) and is tracked as **PENDING**.

## 3. Recorded design-text errata (unchanged from V1.1)

N4 and N7 design-text errata remain recorded for a product-owner disposition (recommended versioned V0.3 errata pass; no contract change made by the implementation). See implementation report §11 items 2–3.

## 4. Next actions and stop boundary

- G3 is integrated by PR #128; no further G3 implementation work is pending.
- The G3 PR-head Windows Debug/Release CI passed on exact head `b224db2d8e9bbe618c8f02010df883e2249d308f` (workflow run `49750673519`). Merge commit: `c37f5cbedf9c8160a3b24f707519de1a163ba810`.
- Post-merge master CI run `49751945250` was still in progress at this revision; check it separately before declaring the master push workflow green.
- Read-only next-work preflight: `docs/map-engine/PRA-03-G4-SNAP-PROPOSAL-PREFLIGHT-v0.1.md`. Recommended next package is G4 design only; design authoring remains unauthorized pending explicit product-owner approval.
- G4 (snapping) and G5 (production-renderer culling) remain **NOT AUTHORIZED** for design/implementation under the existing route record. No G4/G5 implementation, UI wiring, Domain/persistence/schema change, new GIS dependency or generalized concurrency facility may begin without the relevant separate authorization.

---
*End of Taskbook V1.3. This revision records G3 implementation PASS and integration by PR #128; exact PR-head Windows Debug/Release CI passed; post-merge master CI was pending at revision time; G4/G5 remain unauthorized.*


## 5. Post-V1.3 authorization update — 2026-12-16

This V1.4 revision supersedes V1.3 only for the current G4/G5 design authorization state. V1.3 remains unchanged as the prior G3 integration snapshot.

- Product owner authorized `WP-PRA03-G4-G5-DESIGN` as one combined **design-only** package.
- Design sequence is serial: G4 Snap Policy and Proposal Contract → G5 Renderer Culling Contract → joint review.
- Package definition: `docs/map-engine/PRA-03-G4-G5-COMBINED-DESIGN-WORK-PACKAGE-v0.1.md`.
- G4/G5 implementation, UI wiring, Domain/persistence/schema changes and new dependencies remain **NOT AUTHORIZED**.
- G4 implementation requires separate authorization after G4 design acceptance; G5 implementation requires separate authorization after G5 design acceptance and after G4 implementation/review in the serial route.
- Current master CI run `49752410948` for `c372b81696b4aa52e6d17b2bb1c4d7b2ba9b2173` completed successfully.

---
*End of Taskbook V1.4 authorization update.*


## 6. Post-V1.4 execution update — 2026-12-16

- Combined design authorization remains active.
- G4 draft contract created: `docs/map-engine/PRA-03-G4-SNAP-POLICY-PROPOSAL-CONTRACT-v0.1.md` (commit `57b03c3b566cf5ecde0e3d00445b4407b18a2257`).
- G4 design is not accepted: Polygon snapping eligibility requires product-owner decision; source verification requires the live implementation repository/path/commit because this repository is the documentation baseline.
- G5 design has not started; serial order remains G4 → G5 → joint review.
- Both implementation gates remain NOT AUTHORIZED.
- No production source, tests, UI, Domain or persistence files changed.

---
*End of Taskbook V1.5 execution update.*


## 7. Post-V1.5 source-validation correction — 2026-12-16

This V1.6 revision supersedes V1.5 only for G4 source-validation status. V1.5 remains unchanged as the earlier draft-stage snapshot.

- The implementation source was found in the same repository under `WorldView/src/`; the prior claim that the repository was documentation-only and that source was unavailable was incorrect.
- Audited master baseline: `e3f6c7bcaf3481e1812dc93756f77f955a040f5f`.
- Source audit: `docs/map-engine/PRA-03-G4-SOURCE-VALIDATION-ADDENDUM-v0.1.md` (commit `ea983ca9b4a7e10f055a5542f7cbee039bba5454`).
- G4 source-verified draft: `docs/map-engine/PRA-03-G4-SNAP-POLICY-PROPOSAL-CONTRACT-v0.2.md` (commit `057a8efab960851ff28a4beb200d20b3984361e4`); V0.1 is retained unchanged as the earlier blocked draft.
- Verified G2 exact snapshot binding and inclusive RenderBounds query; actual Point/Line source geometry and stable item/segment identity; immutable frame capture and logical-pixel transform; current MapGeometry eligibility boundary.
- ME-06 defines active tool/session and cancellation semantics, but the current viewport control only implements right-button pan. G4 remains engine-level; the future interaction consumer owns session identity and cancellation.
- G4 design remains **DRAFT / NOT ACCEPTED** pending Polygon snapping decision and independent review.
- G5 design remains the next serial stage. G4/G5 implementation, UI wiring, Domain/persistence/schema changes and new dependencies remain **NOT AUTHORIZED**.
- No production source or tests were changed; this update is documentation-only.

---
*End of Taskbook V1.6 source-validation correction.*


## 8. Post-V1.6 G5 source audit and design draft — 2026-12-16

- G5 draft: `docs/map-engine/PRA-03-G5-RENDERER-CULLING-CONTRACT-v0.1.md` (commit `bc343dca58595ed22d70a45c6e74e226693f002f`).
- Audited source baseline: master `e3f6c7bcaf3481e1812dc93756f77f955a040f5f`; production/test source files were not changed by the documentation commits in this sequence.
- Production integration point is `MapSceneRenderer.DrawSnapshotContent`; existing G2 `ViewportQueryRegion.SelectVisibleCandidates` provides conservative candidate extraction and fail-open behavior but is not wired into the renderer.
- Draw order and style semantics are source-verified; culling must filter the original ordered item stream inside each Polygon/Line/Point pass.
- `RenderBounds` covers Point marker/stroke, Line stroke and Polygon stroke margins; exact CPU pixel equivalence remains the primary G5 oracle.
- G2 Entry public constructor is non-blocking P3 on current evidence.
- Snapshot-index ownership is open for independent review. Recommendation: one derived immutable index per SceneSnapshot, never a per-frame rebuild; review assembly-thread behavior, construction cost and retained memory.
- G5 design is DRAFT / NOT ACCEPTED. G4 remains DRAFT / NOT ACCEPTED pending Polygon snapping decision and independent review.
- Combined design remains serial; joint G4/G5 review follows. G4/G5 implementation, UI wiring, Domain/persistence/schema changes and new dependencies remain NOT AUTHORIZED.
- Documentation-only; no production source or tests changed.

---
*End of Taskbook V1.7 G5 design draft update.*


## 9. Post-V1.7 G5 independent design review — 2026-12-16

This V1.8 update supersedes V1.7 only for G5 review status. V1.7 remains unchanged as the initial G5 source-audit/draft record.

- Independent design review: `docs/map-engine/PRA-03-G5-DESIGN-INDEPENDENT-REVIEW-v0.1.md`, commit `3d13508434f2acd271ea0e8d21e04ae7027333dd`.
- Result: **CONDITIONAL PASS** for renderer integration, draw ordering, frame lifecycle and fail-open semantics; G5 is **NOT ACCEPTED**.
- G5-REV-01 corrected in V0.2: membership must use explicit reference equality because `SceneContentItem.Equals` is value-like (type + ItemId + ContentFingerprint).
- G5-REV-02 corrected in V0.2: exact pixel fixtures now explicitly cover large finite coordinates/camera cancellation, ULP boundaries, sub-ULP AA guard, extreme zoom/RenderScaling and edge-adjacent geometry.
- G5-REV-03 remains OPEN P2: actual SceneSnapshot assembly/publication execution context, one-build-per-snapshot ownership, construction cost and retained memory must be proven. No per-frame build or first-render lazy build.
- Amended contract: `PRA-03-G5-RENDERER-CULLING-CONTRACT-v0.2.md`, commit `95c7bd312de60d95c46d9285d6a2f840333feefe`; V0.1 remains unchanged.
- G4 Polygon snapping eligibility remains unresolved; joint G4/G5 boundary review has not occurred.
- Both G4 and G5 implementation remain **NOT AUTHORIZED**. No production source, tests, UI, Domain or persistence changes were made; no tests were run.

---
*End of Taskbook V1.8 G5 independent review update.*


## 10. Post-V1.8 G5 index ownership resolution — 2026-12-16

This V1.9 update supersedes V1.8 only for G5 index ownership and review status. V1.8 remains unchanged as the initial independent-review disposition.

- Source-path addendum: `PRA-03-G5-SNAPSHOT-INDEX-OWNERSHIP-ADDENDUM-v0.1.md`, commit `516f6856a9c095475b161855433d519c6143882b`.
- The production content path suspends at `Task.Yield()`; the coordinator awaits preparation with `ConfigureAwait(false)` and performs content assembly/snapshot construction on that continuation. The current synchronous blank path has no formal MapGeometry items.
- Selected owner: one eager immutable `SnapshotSpatialIndex` per `SceneSnapshot`, created exactly once before publication. No first-render lazy build, per-frame rebuild, global/per-viewport cache or persistence.
- G5 contract V0.3: `PRA-03-G5-RENDERER-CULLING-CONTRACT-v0.3.md`, commit `c73310460efa4d5b87495d474f77e3ce26384e5f`.
- Review resolution: `PRA-03-G5-DESIGN-REVIEW-RESOLUTION-v0.1.md`, commit `72948063c5c6d7883d980f876807e476b01f18b9`. G5-REV-01/02 and the G5-REV-03 source-path/owner question are dispositioned.
- No unresolved G5 design P0/P1/P2 findings remain. Empirical construction duration, allocation/memory and publication latency remain mandatory G5 implementation acceptance evidence; no such measurements are claimed here.
- G5 is ready for joint G4/G5 boundary review, not yet accepted. G4 Polygon eligibility remains a product-owner decision.
- G4/G5 implementation remains **NOT AUTHORIZED**. No production source or tests changed or ran.

---
*End of Taskbook V1.9 G5 index ownership resolution.*


## 11. Post-V1.9 G4 independent design review — 2026-12-16

This V1.10 update supersedes V1.9 only for the G4 review state. V1.9 remains unchanged as the G5 index ownership resolution.

- G4 independent review: `PRA-03-G4-DESIGN-INDEPENDENT-REVIEW-v0.1.md`, commit `00b9903114943c3be655b59f277f305e0784f7cd`.
- G4 contract V0.3: `PRA-03-G4-SNAP-POLICY-PROPOSAL-CONTRACT-v0.3.md`, commit `981e230ae55e312d3634995ec2106b4daae6dbf8`.
- Review resolution: `PRA-03-G4-DESIGN-REVIEW-RESOLUTION-v0.1.md`, commit `31bda0e7e6040fe7d03080e30844bfe0f7748e42`.
- G4-REV-01 pointer-centered broad-phase query and G4-REV-02 deterministic binary64 ranking corrections are incorporated; G4-REV-03 proposal identity canonicalization is recorded as P3.
- No unresolved G4 P0/P1/P2 design findings remain.
- Polygon eligibility remains an explicit product-owner decision; the contract does not silently assume exclusion.
- Joint G4/G5 boundary review remains pending. G5 contract V0.3 is design-ready after its independent review and ownership resolution.
- G4/G5 implementation remains **NOT AUTHORIZED**. No production source or tests changed or ran.

---
*End of Taskbook V1.10 G4 independent review update.*


## 12. Current contract commit-reference correction — 2026-12-16

The G4 and G5 V0.3 contract files received documentation-only formatting/planning-authority corrections after V1.10 was first written. The current commit references are:
- G4 V0.3: `981e230ae55e312d3634995ec2106b4daae6dbf8`.
- G5 V0.3: `e8c80bb3da5c7d2fa5c2d31166cd6cd1913f5483`.

No contract semantics changed in this correction. Root `plan.md` was synchronized.

---
*End of Taskbook V1.11 contract reference correction.*


## 13. G5 contract formatting-only commit correction — 2026-12-16

G5 V0.3's adversarial numeric fixture list received a formatting-only line-break correction. Current contract commit: `c73310460efa4d5b87495d474f77e3ce26384e5f`. No design semantics changed; root `plan.md` was synchronized.

---
*End of Taskbook V1.12 G5 contract reference correction.*


## 14. G4/G5 joint design acceptance — 2026-12-16

This V1.13 revision supersedes V1.12 for the current G4/G5 design acceptance state; all prior taskbook revisions remain unchanged as historical records.

- G4 product scope: Point and Line snap targets only. Polygon vertices and boundaries are excluded from G4 V1; Polygon remains rendered/cullable in G5.
- Accepted G4 contract V0.4: `PRA-03-G4-SNAP-POLICY-PROPOSAL-CONTRACT-v0.4.md`, commit `346e933273ccc320675203f1b89ca206c45d75d3`.
- G4 resolution V0.2: `PRA-03-G4-DESIGN-REVIEW-RESOLUTION-v0.2.md`, commit `57c6411116a2ba3d053bcbe81d7eabb79e84de6f`.
- Accepted G5 contract V0.3: `PRA-03-G5-RENDERER-CULLING-CONTRACT-v0.3.md`, commit `c2e2bf33dbc791eaa4e3313436494e9e9f502049`.
- G5 resolution V0.2: `PRA-03-G5-DESIGN-REVIEW-RESOLUTION-v0.2.md`, commit `e97ee04fcf6411b3aafd199e93869a44ea27759b`.
- Joint review: `PRA-03-G4-G5-JOINT-BOUNDARY-REVIEW-v0.1.md`, commit `79bd3a6b94b570320bf3f9fc0d62f8232783d516` — PASS; no runtime coupling or unresolved joint P0/P1/P2 findings.
- Combined design package is complete and accepted. G4/G5 remain separate capabilities.
- G5 implementation acceptance still requires index construction/memory/publication measurements, exactly one index build per snapshot, no render-callback build, exact CPU pixel equivalence and fail-open evidence.
- G4 implementation: **NOT AUTHORIZED**. G5 implementation: **NOT AUTHORIZED**. G4 implementation/review must precede G5 implementation.
- No production source or tests changed or ran in this design-only acceptance sequence.

---
*End of Taskbook V1.13 G4/G5 joint design acceptance.*


## 15. G5 accepted-contract metadata correction — 2026-12-16

G5 V0.3 received a formatting-only correction to remove a literal escaped newline from its review metadata. Current G5 contract commit: `027db2e658db75a0e803958315dcc6e0f9afd68b`. No design semantics changed. Root `plan.md` was synchronized.

---
*End of Taskbook V1.14 G5 contract metadata correction.*


## 16. Final G5 metadata line-break correction — 2026-12-16

The G5 V0.3 accepted-contract metadata line break is now normalized. Current G5 contract commit: `c2e2bf33dbc791eaa4e3313436494e9e9f502049`. Root `plan.md` was synchronized. No design semantics changed.

---
*End of Taskbook V1.15 final G5 metadata correction.*


## 17. G5 implementation task preparation — 2026-12-17

This V1.16 update supersedes V1.15 only for the G5 task-definition and authorization state. V1.15 and earlier remain unchanged as historical records.

- Product owner authorized **documentation preparation only**; no G5 implementation work was authorized.
- Formal task: `docs/map-engine/PRA-03-G5-IMPLEMENTATION-TASK-v0.1.md`.
- Design authority: accepted G5 Renderer Culling Contract V0.3, design resolution V0.2 and snapshot-index ownership addendum.
- Task phases: P0 current-source revalidation; P1 snapshot-owned eager index; P2 renderer candidate filtering; P3 exact CPU pixel-equivalence oracle; P4 build/memory/publication/render cost evidence; P5 independent review, CI and integration readiness.
- Mandatory boundaries: one index per exact snapshot; no build in render callback; preserve original type-major and layer/item order; exact full-surface pixel equality; fail open to the original uncullled stream on uncertainty; correctness before performance.
- Recorded G4-integrated target at preparation time: `impl/pra-03-g4-snap-policy-v0.1` @ `ef377a92a44c99e8866240ec03da0a4a1168b830`. The implementation work package must re-fetch the branch and revalidate the exact current baseline before code changes.
- This preparation is documentation-only. No implementation branch, production/test edits, implementation PR, UI/Domain/persistence/schema/dependency changes or merge were authorized.
- **G5 implementation remains NOT AUTHORIZED / NOT STARTED.** A separate explicit product-owner authorization is required before the implementation work package, including P0 source revalidation, begins.

---
*End of Taskbook V1.16 G5 implementation task preparation update.*
