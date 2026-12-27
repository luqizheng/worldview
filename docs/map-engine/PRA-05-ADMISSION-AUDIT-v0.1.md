# PRA-05 Admission Audit V0.1 — Read-Only Gate Review

- Date: 2026-12-27
- Baseline: `master` @ `3a060ed0` (`C:\projects\worldview`)
- Type: read-only documentary audit — no production/test source change, no PRA-05 implementation authorization.
- Design authority: `docs/map-engine/world-view-render-spatial-chunk-and-lod-contract-v0.1.md` (PR #41, merge `73da06f0`).
- Checklist source: `docs/baseline/BASELINE-01_POST_MERGE_UPDATE.md` §5; `plan.md` Phase 6 PRA-05 gate and execution queue row 16.

## 1. Decision

**PRA-05 remains NOT ADMITTED / IMPLEMENTATION BLOCKED.**

- PRA-02 and PRA-03 correctness now have integrated evidence, and PRA-04 label shaping/layout is merged and real-window verified.
- The **blocking unmet gate is representative map fixtures**: no deterministic 100k/300k/500k formal-vector fixtures, dense urban building/road fixture, authored dense-map fixture, or mixed vector + Field raster benchmark fixture exists. Existing scale probes are Presentation-index diagnostics (1k/10k/100k) or tiny renderer benchmarks (64/512 items), not representative render workloads.
- The PRA-05 implementation-level contract mapping/taskbook (BASELINE-01 step 7) has not been written yet. Per BASELINE-01 §5, until admission gates pass only contract review, implementation mapping and fixture planning are allowed — **no Render Chunk/LOD production code, cache abstractions or guessed numeric thresholds**.

## 2. Admission checklist (BASELINE-01 §5)

| # | Gate | Status | Evidence / gap |
|---:|---|---|---|
| 1 | PRA-02 viewport host lifecycle and resource disposal verified on Windows and macOS | **PASS (Windows) / WAIVED (macOS)** | Windows: PR #58 merged (`20d6c81e`, 2026-11-30) with lifecycle/input/headless evidence and product-owner manual GUI acceptance; later real-window PRA-04 verification (`docs/map-engine/PRA-04-WINDOWS-REAL-WINDOW-LABEL-EVIDENCE-v0.1/`) exercised the production host again. macOS is out of scope for V1 by product-owner decision 2026-12-26 (Windows-only). |
| 2 | WP-30C camera, pan/zoom, resize and DPI transform behavior implemented and tested | **PASS** | PR #58 (`20d6c81e`): camera transforms, right-button pan with 5 DIP threshold, pointer-anchored wheel zoom, resize/DPI, focus-loss/detach capture cleanup; `MapViewportControlInputTests` (14 tests), `ProjectWindowLayoutTests`; real-window zoom/relayout PASS in PRA-04 evidence. |
| 3 | Map extent/bounds and Map Space coordinate semantics accepted | **PASS** | DESIGN-EXTENT + DESIGN-SCENE accepted and integrated by PR #60 (`4ef8d1e`); MAP-EXTENT-01 by PR #65 (`51552f3`) + corrective PR #66 (`26d2cf4`); PROFILE-ADOPTION-01 by PR #68 (`b3afbae`). |
| 4 | Real map-content projection exists; scene is no longer blank-only | **PASS** | WP-40-B1 I1–I7 integrated by PR #86 (merge `3c472082`): real active-Initial-State content projection, immutable `SceneSnapshot`, real Point/Line/Polygon rendering and Windows real-content Desktop E2E (`DesktopRealMapContentEndToEndTests`). |
| 5 | Immutable scene item geometry and stable source identity/provenance frozen | **PASS** | SCID/2 source identities and immutable `SceneSnapshot` used by WP-40-B1; PRA-03 G4/G5 verify identity/overlap invariants; PRA-04 adds only additive `LabelSourceFingerprint` / `MapLabelContent` without changing SCID/2 or geometry fingerprints. |
| 6 | Basic vector geometry drawing and clipping are correct | **PASS (current whole-snapshot viewport scope)** | WP-40-B1 real geometry rendering + PR #131 (G5, merge `81d02b57`) production renderer culling with pixel-equivalence and fail-open tests (`MapSceneRendererPixelTests`: `Draw_CullingIsPixelEquivalentAtViewportEdges_ForAllGeometryFamilies`, `Draw_CullingIsPixelEquivalentAtBinary64AndExtremeScaleBoundaries`, `Draw_CullingFailsOpenAndRemainsPixelEquivalentForFiniteScaleProductUnderflowAndOverflow`). Cross-chunk seam/clipping correctness is PRA-05 implementation scope and not yet evidenced. |
| 7 | PRA-03 spatial candidate query and precise geometry correctness implemented | **PASS** | G1 predicate PR #102 (`7e7673af`) + G1 Identity Adapter integrated (§§10.64–10.68); G2 spatial index PR #119 (`0aff7e62`) + PR #120 (`97ef1689`) with independent fresh-clone APPROVED; G3 hit testing PR #128 (`c37f5cbe`); G4 Point/Line snap policy PR #130 (`753c9ab0`); G5 renderer culling PR #131 (`81d02b57`). **Caveats:** G5 review is maintainer self-review under an explicit product-owner single-maintainer waiver (no independent implementation approval claimed); G3 N4/N7 design-text errata remain recorded for product-owner disposition and do not block G3 integration. |
| 8 | Deterministic representative map fixtures exist, including dense and mixed workloads | **NOT MET (blocking)** | See §3. No 100k/300k/500k formal-vector fixtures, no authored dense building/road map, no mixed vector + Field raster fixture, no multilingual high-label-density / LOD-transition / edit-boundary / overlay benchmark fixtures exist. |
| 9 | PRA-04 label shaping/layout integration available for any label-bearing Chunk/LOD path | **PASS** | PRA-04 design #133, P2 contract #134, implementation #135 merged (`1bce92ea`, `37c09bbd`, `8afc20f5`); snapshot-wide `MapLabelContent`, shaped-run DTO, pinned fonts, deterministic layout and bounded caches; `DesktopRealMapContentEndToEndTests` + `Pra04TextRenderingTests` + real-window PASS (`3a060ed0`). Labels remain viewport-wide; PRA-05 must only organize/cache candidates and must not lay out labels per chunk. Scale-based suppression/declutter thresholds and label–geometry avoidance remain open product decisions for the PRA-05 taskbook. |
| 10 | Contract-specific tests cover deterministic LOD state, policy invalidation, fragment identity, chunk seam behavior and bounded cache invalidation | **NOT YET APPLICABLE / MUST BE SPECIFIED** | No Render Chunk, fragment, LOD policy, chunk seam or chunk-cache production code exists by design. These tests are PRA-05 implementation acceptance gates and must be enumerated as mandatory gates in the PRA-05 taskbook before implementation authorization; they are not pre-existing evidence gaps that can be satisfied without doing PRA-05 design. |

## 3. Representative fixture gap detail (blocking gate #8)

Contract §12.1 requires deterministic synthetic and authored fixtures covering at least:

- 100,000 / 300,000 / 500,000 formal vector objects;
- dense urban building/road networks;
- long rivers/roads crossing many chunks;
- large polygons and sparse large features;
- high label density and multilingual labels;
- mixed vector and Field Package raster content;
- multiple LOD transitions during continuous zoom;
- repeated pan across unseen and cached regions;
- geometry edits near chunk boundaries;
- animation and selection overlays over a dense static map.

What actually exists at `3a060ed0`:

| Existing asset | Scale / scope | Why it does not satisfy gate #8 |
|---|---|---|
| `DesktopRealMapContentEndToEndTests` (`WV_I7_GUI_FIXTURE_OUT`) | 1 map, 4 real objects (`Spring`, `River`, `Island`, `Second spring`) | Correctness fixture only; not dense/mixed and carries no large counts. No `.wvproject` sample is checked in. |
| `tests/WorldView.Presentation.Tests/.../SnapshotSpatialIndexDiagnosticsTests.cs` | 1k / 10k / 100k synthetic `SceneItem`s across uniform / clustered / long-extent distributions | Presentation spatial-index scan diagnostics only (no rendering, labels, chunks, Field raster, authored map). Contract counts are formal vector objects rendered/prepared, not linear-scan query probes. |
| `tests/WorldView.Desktop.Tests/Presentation/MapSceneRendererPixelTests.cs` `CreateG5BenchmarkItems` | `sparse` 64 items, `dense` 512 items | Tiny culling/renderer benchmark; far below 100k/300k/500k and lacks mixed/multilingual/Field/LOD scenarios. |
| `tests/WorldView.Desktop.Tests/Rendering/Text/Pra04LabelPerformanceTests.cs` | Synthetic 200-label mixed-script corpus | Text/label pipeline microbenchmark only; not a real map fixture and has no high-density scene/LOD transitions. |
| Field storage/export infrastructure | Field Payload / Field Package export-import tests exist | There is no Desktop Field Package raster presentation yet (PRA-07 is a later phase); no mixed vector + raster fixture can be rendered through production paths today. |

Additional fixture-planning consequence: the mixed vector + Field raster scenario from contract §12.1 cannot be built as a production-path fixture until a minimal Field raster presentation surface exists (PRA-07) or the product owner explicitly allows a contract-level raster stand-in for PRA-05 benchmarking. This scope decision belongs in the fixture plan, not in unilateral PRA-05 code.

## 4. Other findings

1. **Design input is older than the implemented upstream types.** Contract V0.1 (`73da06f`, 2026-11-27) predates the actual G2 `SnapshotSpatialIndex` / `ViewportQueryRegion`, G3 hit testing, G4 Point/Line snap policy, G5 renderer culling and PRA-04 label pipeline. BASELINE-01 step 7 (implementation-level contract mapping + independent design review) is still required before PRA-05 implementation.
2. **Windows-only V1.** Contract §12.3/§16 and BASELINE-01 mention macOS parity/benchmarks; the product owner decided on 2026-12-26 that V1 is Windows-only. The PRA-05 taskbook must record that macOS gates are waived for V1 rather than silently claiming them.
3. **Label policy decisions open for PRA-05 design.** Contract §8 allows label suppression at smaller scales and requires viewport-wide final layout with stable identity and bounded caches; PRA-04 currently ships neutral V1 style with no scale fade/declutter thresholds and label–label collision only. PRA-05's taskbook must state whether scale thresholds are introduced in PRA-05 or remain a separate PRA-04 follow-up.
4. **G5 review classification.** PRA-03 G5 was integrated under the product owner's single-maintainer waiver; maintainer self-reviews remain classified as `COMMENTED`, not independent approval. This does not block PRA-05 admission, but the PRA-05 review plan should state the expected review classification up front.
5. **No numeric budgets may be invented.** Contract §7.4/§12 deliberately defers chunk sizes, LOD thresholds, simplification tolerances, cache budgets and frame-time targets to measurements from representative fixtures; none can be frozen before gate #8 is closed.

## 5. Recommended next steps (serial; no PRA-05 production code yet)

1. **PRA-05 fixture and benchmark plan / harness** (`PRA-05-FIXTURES-01`, planning + deterministic fixture-support code only):
   - map every contract §12.1 scenario to a deterministic fixture definition (seed, generator, counts, distributions, zoom/pan script);
   - define the authored dense-map `.wvproject` fixture (buildings/roads/river/labels at scale) and the count sweep 100k → 300k → 500k;
   - resolve the mixed vector + Field raster fixture scope with the product owner (minimal raster surface vs contract-level stand-in);
   - specify the §12.3 measurement record format and Windows-only platform statement;
   - deliver taskbook/design note and run baseline measurements (no PRA-05 chunk/LOD/cache production code).
2. **PRA-05 implementation design mapping / taskbook** (`PRA-05-DESIGN-01`):
   - map contract clauses onto current types (`SceneSnapshot`, `SnapshotSpatialIndex`, `ViewportQueryRegion`, hit-test query, G4 snap contract, `MapSceneRenderer.DrawSnapshotContent`, PRA-04 label pipeline);
   - define concrete fixed-grid chunk address/membership, fragment identity/clipping, LOD policy + hysteresis, cache layers/invalidation/budgets, label candidate participation (viewport-wide layout only), diagnostics and failure modes;
   - enumerate mandatory test gates for checklist item #10 (deterministic LOD, policy invalidation, fragment identity, seam behavior, bounded cache invalidation) and the performance-correctness order (correctness first, no numeric tuning before measurements);
   - obtain design review/acceptance.
3. **Only then request explicit product-owner authorization for PRA-05 implementation** (fixed-grid chunks, LOD, batching, caches, benchmark sweep and decision record).

## 6. Audit verification record

- Audited working tree at `master` @ `3a060ed0`; no tracked modifications were made by this audit besides adding this report and the `plan.md` ledger entry.
- Evidence references were read directly from `plan.md` §§10.63–10.109, `docs/baseline/BASELINE-01_POST_MERGE_UPDATE.md`, `docs/map-engine/world-view-render-spatial-chunk-and-lod-contract-v0.1.md`, `docs/map-engine/PRA-03-*`, `docs/map-engine/PRA-04-IMPLEMENTATION-REPORT-v0.1.md`, and the named test sources. A repository search found no checked-in `*.wvproject` fixture and no 100k/300k/500k renderer fixture.
- This audit is documentary only; it does not re-run tests, assert new CI results, or authorize PRA-05 implementation.