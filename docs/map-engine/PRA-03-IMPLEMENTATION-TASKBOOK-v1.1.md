# PRA-03 — Projection, Spatial Index and Geometry Interaction Implementation Taskbook V1.1

- Date: 2026-12-16
- Status: **G1/G2 APPROVED AND INTEGRATED; G3 DESIGN V0.3 ACCEPTED AND INTEGRATED; G3 IMPLEMENTATION EXECUTED (ALL PHASES COMPLETE, INDEPENDENT REVIEW PASS-with-notes, AWAITING PRODUCT-OWNER INTEGRATION DECISION); G4/G5 NOT AUTHORIZED**
- Supersedes: V1.0 for the G3 implementation gate status only. V1.0 and earlier remain unchanged as historical records.
- Planning authority: repository-root `plan.md` §10.84; this Taskbook owns PRA-03 work-package detail.
- Implementation record: `docs/map-engine/PRA-03-G3-IMPLEMENTATION-REPORT-v0.1.md`
- Independent review: `docs/map-engine/PRA-03-G3-IMPLEMENTATION-INDEPENDENT-REVIEW-v0.1.md` (PASS-with-notes; 13/13 acceptance criteria satisfied; no blocking findings)
- Execution: branch `impl/pra-03-g3-hit-testing-v0.1` from `master` @ `f00fc9cbedf2eb1d879a0aa218f784285ceb08f3`; serial phases P0–P6; commits `32e4b08a` (P0/P1) → `4ee2f9d3` (P2/P3) → `73ea65c0` (P4) → `dc220fd4` (P5) → `eb847d21` (P6 review fixes + records) → `7feeaf46` (CI-constraint record) → implementer post-verification corrections (see implementation report §9 process note)
- Windows evidence on the exact implementation HEAD: Debug 2232/2232, Release 2228/2228 (exit 0; implemented-side and reviewer-side runs agree); post-fix full-suite re-run recorded in implementation report §10

## 1. Updated gate ledger

| Gate | Status | Evidence |
|---|---|---|
| G1 coordinate/projection foundation | APPROVED / ACCEPTED / INTEGRATED | `plan.md` historical G1 entries |
| G2 immutable snapshot spatial index | APPROVED / ACCEPTED / INTEGRATED | `plan.md` §10.76; PR #119/#120 |
| G3 design V0.3 | ACCEPTED / INTEGRATED | PR #125 (`8aae8dbf`); targeted review PASS |
| **G3 implementation** | **EXECUTED / REVIEW PASS-with-notes / PENDING PRODUCT-OWNER INTEGRATION** | implementation report V0.1; independent review V0.1; branch CI/PR record (see report §10) |
| G4 design/implementation | **NOT AUTHORIZED** | unchanged |
| G5 design/implementation | **NOT AUTHORIZED** | unchanged |

## 2. G3 implementation scope delivered (summary)

- Presentation (`WorldView.Presentation.Scene.HitTesting`, new files only): typed result/evidence model (status/class/region/evidence-source/failure categories), one candidate per `SceneContentItem` with complete evidence and deterministic representative, §10.2 scale-normalized numeric core with filtered exact parity (BigInteger fallback), §2.1/§2.2/§2.3 Point/Line/Polygon footprint evaluators with renderer-mirroring, §3 strict-total-order ranking with the equal-Order stable rule, N-01/N-02 narrowing safeguards.
- Desktop (`Rendering/ViewportHitTest.cs`, internal, new file): D-3 capture-at-event entry through `CaptureFrame`, renderer-mirroring frame guards, D-1 logical-pixel tolerance, §10.1 whole-frame transformable-window guard, G2 index consumed as-is with FIX-01 fail-open, candidate-completeness safeguard, fail-closed result assembly with full identity echo.
- Tests: independent exact-arithmetic oracles (BigInteger binary rationals; different parity formulation), 20 oracle self-checks, full §7/§12 fixture families (Point style combinations incl. hairline and width-failure fallback, Line L1–L10, Polygon P1–P14), N1–N9 vectors, 900-case fixed-seed production-vs-oracle corpora, renderer pixel cross-checks (incl. Skia hairline and N-04 radius-underflow fixtures), 252-case DevicePixel↔mirror equivalence matrix, Oracle-4 full-enumeration ranking integration, frame/staleness/identity tests.
- Two production defects found by the regression pins and fixed during P5 (subnormal-square underflow in the scaled distance; NaN propagation through the projection clamp and min accumulation) — both now fail closed per §4.2.

## 3. Recorded design-text errata (product-owner disposition recommended; no contract change made)

The implementation preserved vector intent via fixtures and documented every deviation; a versioned V0.3 errata pass is recommended for: **N4** (literal inputs classify Exact under the closed-interval rule; printed "d = 1e-10 > r" is false) and **N7** (binary64 absorbs MaxValue + 6; "P.X + lx overflows" is false for the default tolerance). See implementation report §11 items 2–3.

## 4. Next gates

- Product owner decides integration of PR (branch `impl/pra-03-g3-hit-testing-v0.1`). Merge is NOT performed by the implementer.
- G4 (snapping) and G5 (production-renderer/culling) remain **NOT AUTHORIZED** and must not begin as incidental scope.

---
*End of Taskbook V1.1. This revision records G3 implementation execution and independent review; it does not authorize G4/G5 or the PR merge.*
