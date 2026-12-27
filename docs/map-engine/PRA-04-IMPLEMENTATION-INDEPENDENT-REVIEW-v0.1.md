# PRA-04 Implementation Independent Review v0.1 — Fresh-Clone Review of PR #135

- Date: 2026-12-27
- Repository: `luqizheng/worldview`
- Branch under review: `impl/pra-04-p3-text-labels-v0.1` (PR #135, Draft, base `docs/pra-04-p2-shaped-run-contract-v0.1` at `ad83cc30`)
- Reviewed head: `cc80432309c14471223984dedbc1fbaafc78d13d` (10 commits, 37 files, +4464/−26 vs `ad83cc30`)
- Method: fresh `git clone --branch impl/pra-04-p3-text-labels-v0.1 --single-branch git@github.com:luqizheng/worldview.git` into a clean temporary directory (outside the working repo), static diff review of the Application/Presentation/Desktop changes, and two executable diagnostic probes (added only in the throwaway clone, never committed) against the rendering pipeline.
- Reviewer: the assistant (self-conducted review at the product owner's "go"); this is an independent-environment check, not an external human review. Acceptance and merge remain the product owner's decision.
- Design references: `docs/map-engine/PRA-04-TEXT-SHAPING-LABEL-LAYOUT-CONTRACT-v0.1.md`, `PRA-04-P2-SHAPED-RUN-MODEL-CONTRACT-v0.1.md`, `PRA-04-IMPLEMENTATION-REPORT-v0.1.md`.

## 1. Verdict

| Stage | Head | Verdict |
|---|---|---|
| Initial review | `cc804323` | **REJECTED** — two critical correctness defects in the label render pipeline (F1, F2), plus F3/F4; all four reproducible or directly observable |
| Fix commit | `0386138a` | Fixes F1–F4 with regression tests; local Debug 2434 / Release 2430 pass; GitHub Actions CI run `52020948724` Debug + Release `success` |
| Re-review after fixes | `0386138a` | **APPROVED_WITH_FOLLOW_UP** — no critical/major findings remain; residuals are F5 and already-recorded scope gaps (real-window compositor E2E, label–geometry avoidance, product label styling) |
| Follow-up fix | `c93f2af1` | F5 fixed: `MapSceneRenderer.DrawLabels` now catches any non-OOM exception from the label pipeline, disposes/forgets the failed pipeline and keeps geometry visible; local Debug 2434 / Release 2430 pass; CI run `52047625689` Debug + Release `success`. Residuals are now the scope gaps only (compositor E2E NOT-VERIFIED, label–geometry avoidance, neutral V1 styling) |

## 2. Findings

### F1 — CRITICAL (fixed in `0386138a`): cached label raster was baked with the frame's screen position

- Location (at `cc804323`): `WorldView/src/WorldView.Desktop/Rendering/Text/SkiaMapLabelBackend.cs` — `Rasterize` computed `devTextOriginX = placed.TextOriginX * renderScaling` and stored `drawX[r] = devTextOriginX + run.LayoutBaselineOriginX * scale`; `Draw(canvas, raster)` drew at the stored `DrawXAt/DrawYAt`. `RasterCacheKey` (`MapLabelRenderPipeline.cs`) contains `ShapedResultFingerprint`, font/raster policy versions, `RenderScaling`, `GlyphScale`, colour — no position.
- Trigger: any frame where the label stays on screen but its screen position changes while the shaped result, scale and colour are unchanged — e.g. dragging/panning the map, or a placement alternative change that keeps the same text.
- Impact: on a raster cache hit the label is redrawn at the previous frame's device coordinates (labels lag/stick at old positions during panning until a cache miss or eviction). Because the pipeline deliberately keeps the raster key independent of position, cache hits are the normal path.
- Evidence (executable probe on `cc804323`, fresh clone): 400×300 surface, label anchor at map (0,0) → screen (200,150); frame 1 camera x = 0 gave mean ink X = **201.96**; frame 2 camera x = −60 (anchor should move +60 px to screen x = 260) with raster cache hit gave mean ink X = **201.96** (`rasterHits=1 rasterMisses=0`), expected ≈262.
- Fix: `RasterizedLabel` stores blob draw offsets relative to the label text origin only; `SkiaMapLabelBackend.Draw(canvas, raster, deviceOriginX, deviceOriginY)` applies the current device origin; `MapLabelRenderPipeline.Draw` passes `placed.TextOriginX/Y * effectiveScaling`. The cached raster is now position-independent.
- Regression tests: `Pra04TextRenderingTests.Pipeline_PanKeepsLabelOnScreen_DrawsCachedRasterAtCurrentAnchor` (asserts layout miss, shaped hit, raster hit, and ink mean shift in [55, 65] px).

### F2 — CRITICAL (fixed in `0386138a`): layout cache key ignored label anchors and ordering inputs

- Location (at `cc804323`): `WorldView/src/WorldView.Presentation/Text/LabelLayoutEngine.cs` — `ViewportLayoutCacheKey` = `LabelSourceFingerprint` + `FontSetVersion` + viewport (width/height/camera/zoom) + style/layout versions. `LabelSourceFingerprint` is computed from `LabelSourceEntry { SourceId, Text }` only (`MapLabelModel.cs`), while layout depends on `LabelCandidate.AnchorX/AnchorY`, `PriorityClass`, `SourcePriority`, `ScaleSuitability`.
- Trigger: the same viewport and the same label text/identity but a changed candidate anchor — e.g. the user moves/rescales an object (geometry change without `canonical_name` rename), or the anchor policy picks a different part after geometry edit.
- Impact: `MapLabelRenderPipeline` keeps one layout cache across frames and snapshots; key collision returns the stale `LabelLayoutResult`, drawing labels at the old anchor and colliding against old boxes. `MapSceneRenderer` does not clear the label cache on snapshot change.
- Evidence (executable probe on `cc804323`, fresh clone): viewport 400×300 camera (0,0); frame 1 candidate `Spring` anchor (0,0) → mean ink X **201.96**; frame 2 new snapshot with same `SourceId`/text but anchor (−60,0) → mean ink X **201.96**, `layoutHit=True placed=1`, expected ≈142.
- Fix: `MapLabelContent.LayoutInputsFingerprint` (`pra04.layout-inputs.v1` + anchor policy version; deterministic over candidates sorted by stable identity: SourceId, exact text, AnchorX/Y in round-trip form, PriorityClass, SourcePriority, ScaleSuitability) is added to `ViewportLayoutCacheKey` alongside `LabelSourceFingerprint`; `MapLabelRenderPipeline.Draw` builds the key with `labels.LayoutInputsFingerprint`.
- Regression tests: `Pra04TextRenderingTests.Pipeline_AnchorMovesOnSameViewport_RecomputesLayoutInsteadOfReusingStalePlacement` (layout miss, shaped hit, ink mean shift in [−65, −55] px) and `Pra04LabelPresentationTests.LayoutInputsFingerprint_IsOrderIndependent_AndChangesWithAnchorOrOrderingKeys` (also asserts the source fingerprint stays unchanged across an anchor move).

### F3 — MEDIUM (fixed in `0386138a`): shaping-failure count reset on layout cache hits

- Location (at `cc804323`): `MapLabelRenderPipeline.Draw` — `shapingFailures` was a local reset to 0 each call and only incremented while computing a layout on cache miss; a cache hit reported `ShapingFailureCount = 0` even though the cached layout had dropped unshapeable candidates.
- Impact: per-frame diagnostics (`LastLabelRenderStats`) under-report failures after the first frame (test-visible and misleading for the fail-closed claim).
- Fix: layout cache value is `LayoutCacheEntry { Layout, ShapingFailureCount }`; stats read the cached count. Test: `Pipeline_ShapingFailure_IsIsolatedAndReported` now draws a second, layout-cached frame and asserts `ShapingFailureCount == 1`.

### F4 — LOW (fixed in `0386138a`): bypassed rasters were never disposed

- Location (at `cc804323`): `MapLabelRenderPipeline.Draw` ignored the `bool` from `_rasterCache.TryAdd(rasterKey, raster)`; `BoundedLruCache.TryAdd` returns `false` without taking ownership for entries larger than the byte budget or overflowing accounting, so the `SKTextBlob`s in `RasterizedLabel` would leak native memory each frame in that case.
- Fix: an uncached raster is disposed after drawing; cached rasters remain disposed on eviction by the cache's `onEvicted`.

### F5 — LOW (fixed in `c93f2af1`): renderer fail-closed catch filter is enumerated, not total

- Location: `WorldView/src/WorldView.Desktop/Rendering/MapSceneRenderer.cs` — at `cc804323` `DrawLabels` caught only `InvalidOperationException`, `ArgumentException`, `OverflowException`, `TypeInitializationException`, `NotSupportedException`, `IOException`. Unexpected exception types from a future defect (e.g. `NullReferenceException`, `KeyNotFoundException`) propagated out of rendering instead of disabling labels.
- Fix (`c93f2af1`): `DrawLabels` catches any `Exception` except `OutOfMemoryException`, sets `_labelPipelineFailed = true`, clears `LastLabelRenderStats`, and disposes/forgets the failed pipeline so geometry already drawn stays visible and labels never partially render or fall back to system fonts.

## 3. Verified after fixes (heads `0386138a` / `c93f2af1`)

- Local, fresh build of the working branch: Debug full solution **2434 passed / 0 failed**; Release build exit 0 and Release full solution **2430 passed / 0 failed**.
- Focused PRA-04 runs: Presentation 18 tests pass; Desktop PRA-04 + real-map E2E tests pass (the two new regressions fail on `cc804323` and pass on `0386138a`).
- Performance probe (Release) re-run on `0386138a` and recorded in the implementation report §1.1: warm shaping avg 0.116 ms/label; 500-label layout avg 2.44 ms; 200-label pipeline cold 79.6 ms, warm cached frame avg 0.68 ms, panned frame avg 1.53 ms, `RenderScaling=2` frame 3.70 ms.
- GitHub Actions PR #135: run `52020948724` on `0386138a` and run `52047625689` on `c93f2af1` — `windows-latest / Debug` and `windows-latest / Release` both `success`.

## 4. Residual open items (carried, not blockers for the candidate)

1. Real-window compositor E2E remains NOT-VERIFIED (local Skia-headless `CaptureRenderedFrame` attempt hung the test host and was discarded); rendered evidence is CPU Skia surfaces through the pipeline and the real E2E renderer in the headless Avalonia session.
2. Label boxes avoid label–label overlap only, not geometry/POI marker shapes.
3. Product-level label styling (selection colour, zoom-based fade/declutter thresholds) is intentionally neutral V1.
4. PR #135 remains Draft on the stacked base; PR #133/#134 disposition and merge are the product owner's decision. macOS is out of scope (Windows-only V1 by product-owner decision 2026-12-26); embedded fonts are kept complete without subsetting (product-owner decision 2026-12-26).