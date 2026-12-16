# PRA-03 — Projection, Spatial Index and Geometry Interaction Implementation Taskbook V1.2

- Date: 2026-12-16
- Status: **G1/G2 APPROVED AND INTEGRATED; G3 DESIGN V0.3 ACCEPTED AND INTEGRATED; G3 IMPLEMENTATION EXECUTED / PASS (INDEPENDENT REVIEW PASS-with-notes, COMPLETE); FINAL IMPLEMENTATION TREE `14c73543` — LOCAL FULL SUITES DEBUG 2235/2235, RELEASE 2231/2231, EXIT 0; PR NOT CREATED — AWAITING PRODUCT OWNER; FINAL PR CI PENDING; INTEGRATION PENDING PRODUCT-OWNER DECISION; G4/G5 NOT AUTHORIZED**
- Supersedes: V1.1 for the G3 final-closure ledger only. V1.1 and earlier remain unchanged as historical records.
- Planning authority: repository-root `plan.md` §10.85 (final delivery state; §10.84 remains the execution-period record); this Taskbook owns PRA-03 work-package detail.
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
| **PR CI (Windows Debug/Release)** | **FINAL PR CI PENDING** | the `pull_request` workflow (base `master` in trigger list) runs after the product owner creates the PR; run ID / job results then appended to implementation report §10 |
| **Integration (merge)** | **PENDING PRODUCT-OWNER DECISION** | the implementer does not merge |
| G4 design/implementation | **NOT AUTHORIZED** | unchanged |
| G5 design/implementation | **NOT AUTHORIZED** | unchanged |

## 2. Final implementation tree and evidence

- **Final implementation tree:** `14c73543347e7727f95acf1c61cbfe753f7549d5` (short `14c73543`); baseline `f00fc9cbedf2eb1d879a0aa218f784285ceb08f3`. `git diff --name-status f00fc9cb 14c73543` = **23 files: 22 added (7 Presentation/Desktop production files — 6 new `Scene/HitTesting/` files + internal `Rendering/ViewportHitTest.cs`; 12 test files; 3 new docs) + 1 modified (`plan.md`)**. Prohibited seams (`MapSceneRenderer`, `MapViewportBinding`, `MapViewportControl`, `SnapshotSpatialIndex`, `ViewportQueryRegion`, formal geometry types, Domain/Application code, persistence) are **zero-change**, verified from the diff name list.
- **Commits after the final tree are docs-only** (`0bceff3c` CI/PR backfill; this closure record): the production/test code tree is byte-identical to `14c73543`.
- **Windows evidence on the final tree (local, implementer-run):** Debug 2235/2235, Release 2231/2231, both exit 0. The reviewer-side independent re-run remains bound to `dc220fd4` (Debug 2232/2232, Release 2228/2228, exit 0). These are distinct evidence classes; neither substitutes the other.
- **Local verification vs GitHub CI:** the local full suites above are the recorded correctness evidence. GitHub PR CI has not run (PR not created; access-gated) and is tracked as **PENDING**.

## 3. Recorded design-text errata (unchanged from V1.1)

N4 and N7 design-text errata remain recorded for a product-owner disposition (recommended versioned V0.3 errata pass; no contract change made by the implementation). See implementation report §11 items 2–3.

## 4. Next actions and stop boundary

- **Product owner:** open the PR from `https://github.com/luqizheng/worldview/compare/master...impl/pra-03-g3-hit-testing-v0.1` (browser session), let the `pull_request` CI run on the PR head (production/test code identical to `14c73543`), and decide whether to merge.
- **Implementer/pipeline after PR creation:** confirm the PR head, append the CI run ID / job results to implementation report §10.
- **G4 (snapping) and G5 (production-renderer culling) remain NOT AUTHORIZED** and must not begin as incidental scope. No G3 design-semantics change, no unrelated refactor, no new dependency or concurrency facility.

---
*End of Taskbook V1.2. This revision records the G3 final delivery state: implementation PASS on tree `14c73543`, PR and CI pending product-owner creation, integration decision reserved to the product owner; G4/G5 and the merge remain unauthorized.*
