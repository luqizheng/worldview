# PRA-03 G3 — Final Delivery Report V0.1 (Ledger Closure and PR Handoff)

- Date: 2026-12-16
- Branch: `impl/pra-03-g3-hit-testing-v0.1`
- Status: **G3 CLOSURE COMPLETE — implementation PASS on final tree `14c73543`; PR NOT CREATED (access-gated) — handed to the product owner with compare URL + prepared description; FINAL PR CI PENDING; integration PENDING PRODUCT-OWNER DECISION; G4/G5 NOT AUTHORIZED**
- Scope: final delivery records, PR handoff and CI status only — no feature development, no production-code change.

## 1. Authoritative baseline (read before closure)

1. Repository-root `plan.md` (master baseline + branch execution records §10.80–§10.84).
2. G3 Implementation Task V0.1 — `docs/map-engine/PRA-03-G3-IMPLEMENTATION-TASK-v0.1.md` (scope §4–8, prohibited seams §4.1, acceptance §7).
3. G3 Implementation Report V0.1 — `docs/map-engine/PRA-03-G3-IMPLEMENTATION-REPORT-v0.1.md` (final closure state §10/§10.1, limitations §11).
4. G3 Independent Review V0.1 — `docs/map-engine/PRA-03-G3-IMPLEMENTATION-INDEPENDENT-REVIEW-v0.1.md` (PASS-with-notes; evidence bound to `dc220fd4`).
5. PRA-03 Taskbook V1.1 — `docs/map-engine/PRA-03-IMPLEMENTATION-TASKBOOK-v1.1.md` (retained unchanged; superseded for the closure ledger by V1.2).

## 2. Final diff verification (Git is authoritative)

`git diff --name-status f00fc9cbedf2eb1d879a0aa218f784285ceb08f3 14c73543347e7727f95acf1c61cbfe753f7549d5` — actual result **matches the expected breakdown exactly**:

| Expected | Actual | Detail |
|---|---|---|
| 23 files total | ✅ 23 | 22 `A` + 1 `M` |
| 22 added | ✅ 22 | — |
| 7 Presentation/Desktop production files | ✅ 7 | 1 Desktop: `Rendering/ViewportHitTest.cs` (internal); 6 Presentation: `Scene/HitTesting/{SceneHitCandidate, SceneHitEvaluator, SceneHitGeometry, SceneHitRanking, SceneHitTestResult, SceneHitTestStatus}.cs` |
| 12 test files | ✅ 12 | 2 Desktop.Tests (`MapSceneRendererHitPixelCrossCheckTests`, `ViewportHitTestFrameTests`); 10 Presentation.Tests (`ExactDouble`, `SceneHitFixtures`, `SceneHitOracleSelfTests`, `SceneHitOracles`, `SceneHitTestLineTests`, `SceneHitTestNumericExtremeTests`, `SceneHitTestPointTests`, `SceneHitTestPolygonTests`, `SceneHitTestRandomizedTests`, `SceneHitTestRankingAndTieTests`) |
| 3 new docs | ✅ 3 | implementation report V0.1, independent review V0.1, Taskbook V1.1 |
| 1 modified: `plan.md` | ✅ 1 | the §10.84 execution record |

**Prohibited-boundary check — zero change:** the diff name list contains no `MapSceneRenderer`, `MapViewportBinding`, `MapViewportControl`, `SnapshotSpatialIndex` (G2 index), `ViewportQueryRegion` (query region), formal geometry type, Domain/Application file, or persistence/schema file. All production additions are new files within the authorized G3 boundary.

## 3. Final test evidence (confirmed in the records)

- **Final SHA `14c73543347e7727f95acf1c61cbfe753f7549d5`** is named explicitly in implementation report §10 (this closure) and Taskbook V1.2 §2.
- **Debug 2235/2235, exit 0; Release 2231/2231, exit 0** — implementation report §10; run **locally on the final tree itself, not an older HEAD**.
- **Independent review evidence remains marked at its original head `dc220fd411e0418130ac2c2b7c04bf97524bb7b9`** (reviewer's own re-run: Debug 2232/2232, Release 2228/2228, exit 0) — review report header + implementation report §9. The implementer's final-tree runs do not impersonate the reviewer's evidence.
- **Post-review fix delta** (`7feeaf46` → `14c73543`): `git diff --name-status` = `SceneHitTestNumericExtremeTests.cs` (F-07 analytic bound) + 4 doc files — **numeric tests and docs only; zero production code**. Recorded in implementation report §10 and plan.md §10.85; **no full production-code independent review is restarted** (the PASS-with-notes verdict stands).
- **Fix-delta independent re-review (2026-12-16): PASS-with-notes** — a second fresh-eyes reviewer (explicitly read-only) re-derived R-1…R-5: F-01 deletion safe, all three pixel fixtures correct against the production transform, the F-07 analytic bound sound, cross-document consistency pass, no weakening, zero production code; two P3 comment errata accepted-as-recorded (assertions unaffected). Full record: review report §5; also in implementation report §10.1.
- **Branch tip vs final tree:** `0bceff3c` (and this closure commit) are docs-only after `14c73543` — the production/test code tree of the PR head is byte-identical to the final tree (`git diff --name-status 14c73543 0bceff3c` = 2 doc files).
- **Local vs GitHub CI distinction** is explicit in implementation report §10.1 and Taskbook V1.2 §2: local full suites are the correctness evidence of record; GitHub PR CI is a distinct evidence class and is **PENDING**.

## 4. Ledger revisions (this closure)

- **Taskbook V1.2 created** — `docs/map-engine/PRA-03-IMPLEMENTATION-TASKBOOK-v1.2.md` (V1.1 not overwritten): G3 implementation **EXECUTED / PASS**; independent review **PASS-with-notes (COMPLETE)**; final tree **`14c73543`**; final Debug/Release **2235/2231** on the final SHA; **PR NOT CREATED**; **FINAL PR CI PENDING**; **integration PENDING PRODUCT-OWNER DECISION**; **G4/G5 NOT AUTHORIZED**.
- **plan.md §10.85 appended** — final delivery state; §10.84 retained verbatim as the execution-period record; §10.85 states PR **not created**, CI **not passed**, and the full final SHA.
- **Implementation report §10/§10.1 updated** — final SHA pinned; final-suite provenance (local, on the final tree) and the local-vs-GitHub-CI distinction recorded.

## 5. Pull request status

- **Existence check (2026-12-16):** `gh pr list --head impl/pra-03-g3-hit-testing-v0.1 --state all` → **no PR exists**.
- **Create attempt:** PR creation remains access-gated for the workspace's fine-grained PAT — GraphQL `createPullRequest`, REST `POST /repos/…/pulls`, `workflow_dispatch` all return **HTTP 403** (verified live 2026-12-16, consistent with the P6 record; push works). Per the closure instruction, no repeated attempts are made against the gated API.
- **Product-owner handoff (one step):**
  - Compare URL: **https://github.com/luqizheng/worldview/compare/master...impl/pra-03-g3-hit-testing-v0.1**
  - Full prepared description: `docs/map-engine/PRA-03-G3-PR-DESCRIPTION-v0.1.md` (covers: accepted design V0.3; P0–P6 scope; final SHA `14c73543`; Debug 2235/2235; Release 2231/2231; independent review PASS-with-notes; N4/N7 design-text errata; zero prohibited-boundary change; G4/G5 not authorized; merge decision reserved to the product owner).
  - Suggested title: `PRA-03 G3: narrow-phase hit testing implementation`; Base `master`, Head `impl/pra-03-g3-hit-testing-v0.1`.

## 6. PR CI status

- **FINAL PR CI: PENDING.** The `pull_request` workflow (base `master` in its trigger list) runs on the PR head immediately after the product owner opens the PR; its workflow run ID and job results are then appended to implementation report §10 (recorded as the standing follow-up in Taskbook V1.2 §4).
- The PR head's production/test code is byte-identical to the final tree `14c73543` (docs-only commits after it), so the local Debug 2235/2235 and Release 2231/2231 results are the expected CI outcome.
- No implementation-HEAD CI run exists yet (branch name not in the push-trigger list; `workflow_dispatch` 403) — recorded as-is, per the as-found constraint.

## 7. Stop-boundary compliance

- No PR merged; **G4 snapping and G5 culling not started**; no G3 accepted-design semantics changed (N4/N7 errata remain recorded, disposition reserved to the product owner); no unrelated refactor; no new dependency or concurrency facility. This closure changed **records only** (2 new docs + 2 doc revisions + `plan.md` §10.85).

## 8. Awaiting product owner

1. Open the PR from the compare URL (browser session) and let the `pull_request` CI run.
2. Dispose of the N4/N7 design-text errata (versioned V0.3 errata pass recommended).
3. Decide integration (merge) of the PR.

---
*End of Final Delivery Report V0.1 — G3 implementation closure is complete; PR creation, CI observation and the merge decision are product-owner steps.*
