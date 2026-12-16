# PRA-03 G3 Narrow-Phase Hit Testing — Implementation V0.1 (P0–P6 complete)

> Prepared PR description for the product owner to paste when opening the PR from
> https://github.com/luqizheng/worldview/compare/master...impl/pra-03-g3-hit-testing-v0.1
> (PR creation is access-gated for the workspace token; the merge decision belongs to the product owner.)

Implements the accepted design `PRA-03-G3-HIT-TESTING-DESIGN-v0.3` (PR #125) per `PRA-03-G3-IMPLEMENTATION-TASK-v0.1`. **Integration decision belongs to the product owner — do not merge from the implementer side. G4/G5 remain NOT AUTHORIZED.**

## Scope delivered (new files only; zero prohibited-seam changes)

- Presentation `Scene/HitTesting/` (6 files): typed result/evidence envelope, per-item candidate aggregation with deterministic representative, §10.2 scale-normalized numeric core with filtered exact parity (BigInteger fallback), §2.1–§2.3 footprint evaluators mirroring the real renderer, §3 strict-total-order ranking, N-01/N-02 fail-closed safeguards.
- Desktop `Rendering/ViewportHitTest.cs` (internal): D-3 capture-at-event via `CaptureFrame`, renderer-mirroring frame guards (incl. demo frames), D-1 logical-px tolerance (zoom-stable), §10.1 whole-frame transformable-window guard, G2 index consumed as-is with FIX-01 fail-open, candidate-completeness safeguard, full identity echo. No UI wiring (prohibited by task §4.1).
- Tests: independent exact-arithmetic oracles (BigInteger rationals, different parity formulation) + 20 self-checks, full §7/§12 fixture families, N1–N9 numeric vectors, 900-case fixed-seed production-vs-oracle corpora (zero divergence), renderer pixel cross-checks (incl. Skia hairline, N-04 radius underflow, three-level nest, boundary stroke band, cap disc), 252-case DevicePixel↔mirror equivalence matrix, Oracle-4 full-enumeration ranking check, frame/identity/staleness tests.
- **Prohibited boundaries (`MapSceneRenderer`, `MapViewportBinding`, `MapViewportControl`, `SnapshotSpatialIndex`, `ViewportQueryRegion`, formal geometry/Domain/Application, persistence): zero change** — verified from `git diff --name-status f00fc9cb 14c73543` (23 files: 22 added — 7 production, 12 test, 3 docs — + 1 modified `plan.md`).

## Commits

`32e4b08a` (P0/P1 oracles) → `4ee2f9d3` (P2/P3 evaluators+ranking) → `73ea65c0` (P4 frame orchestration) → `dc220fd4` (P5 N-vectors/randomized/pixel) → `eb847d21` (P6 review fixes) → `7feeaf46` (CI-constraint record) → **`14c73543` (final implementation tree)**. Commits after `14c73543` (`0bceff3c` CI/PR record backfill + ledger-closure docs) are **docs-only** — the production/test code of the PR head is byte-identical to the final tree.

## Verification evidence

| Tree | Debug | Release |
|---|---|---|
| implementation HEAD `dc220fd4` | 2232/2232 (exit 0) | 2228/2228 (exit 0) |
| **final tree `14c73543`** | **2235/2235 (exit 0)** | **2231/2231 (exit 0)** |

Both suites on the final tree were run locally on that exact tree (implementer-side; not an older HEAD). The implementation-head suites were also independently re-run by the fresh-eyes reviewer on `dc220fd4` with matching results. The post-review fix delta `7feeaf46`→`14c73543` is numeric tests + docs only (no production code). Two production defects were caught by the regression pins and fixed during P5 (subnormal underflow in the scaled distance; NaN propagation through projection clamp + min accumulation) — both fail closed per design §4.2.

## Independent review

Fresh-eyes review: **PASS-with-notes** — zero P1/P2 findings; 8 P3 notes (F-01…F-08) all dispositioned (fixes verified by the implementer; one analytic-bound correction applied on top; two factual slips in the review record corrected). 13/13 acceptance criteria satisfied. Full report: `docs/map-engine/PRA-03-G3-IMPLEMENTATION-INDEPENDENT-REVIEW-v0.1.md`; dispositions + process note: implementation report §9/§10/§11.

## Known records for the product owner

- Design-text errata (no contract change made): **N4** (printed "d = 1e-10 > r" is arithmetically false) and **N7** ("P.X + lx overflows" is false at default tolerance) — implementation report §11 items 2–3. A versioned V0.3 errata pass is recommended (product-owner authority).
- **PR CI:** the `pull_request` workflow (base `master` in trigger list) runs on this PR's head once opened; append its run ID / job results to implementation report §10 (currently recorded as FINAL PR CI PENDING — local suites above are the correctness evidence of record).
- Final ledger: Taskbook V1.2, `plan.md` §10.85; closure report `docs/map-engine/PRA-03-G3-FINAL-DELIVERY-REPORT-v0.1.md`.
