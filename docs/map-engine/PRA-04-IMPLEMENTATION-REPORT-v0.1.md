# PRA-04 V0.1 Implementation Report — Text Shaping, Label Layout, Pinned Fonts and Label Rendering

- Date: 2026-12-26 (post-merge real-window verification addendum: 2026-12-27, §5)
- Branch: `impl/pra-04-p3-text-labels-v0.1` (merged to `master` via PR #135, merge commit `8afc20f5`)
- Design base: `origin/docs/pra-04-p2-shaped-run-contract-v0.1` (`ad83cc30`, PR #134 head, itself based on PR #133 `docs/pra-04-text-label-design-v0.1`)
- Master baseline: `dd958a19`
- Implementation commit: `57bc2919` (`feat(pra-04): implement text-label source, shaping, layout, pinned fonts and rendering v0.1`); this report and the `plan.md` §10.119 ledger entry are in the follow-up `docs(pra-04)` commit on the same branch; `1f32f919` adds the PRA-04 stacked base branch to the `.NET CI` `pull_request` trigger list so PR #135 receives Windows CI.
- Pull request: #135 (merged to `master` 2026-12-27, merge commit `8afc20f5`), original head `impl/pra-04-p3-text-labels-v0.1`.
- Scope: implementation candidate of PRA-04 (P0 projection → P3 shaping DTO/shaper → P4 layout → P5 glyph backend → P6 caches → P7 renderer integration) with unit/pixel tests.
- Status note: PR #133, PR #134 and PR #135 were merged to `master` on 2026-12-27 (`1bce92ea`, `37c09bbd`, `8afc20f5`); merged tree equals verified PR #135 head `b15d1886` for implementation files. This report records implementation under the PR #133/#134 design documents; the post-merge real-window visual check is recorded in §5.

## 0. Final disposition

> **MERGED TO MASTER (2026-12-27) — builds, tests and CI passed in Debug and Release; independent fresh-clone review findings F1–F5 all fixed; real-window label rendering/compositing visually verified on a real Windows desktop process after merge (§5). Remaining scope items (not defects): labels avoid label–label overlap only (no geometry avoidance), neutral V1 styling, automated real-window CI test not implemented.**

- P0 label-source projection, P3 shaped-run value model + Avalonia shaper, P4 deterministic viewport label layout, P5 Option B `SKTextBlobBuilder` glyph backend, P6 bounded shaped/layout/raster caches, and P7 renderer integration are implemented and covered by tests.
- Three real defects were caught and fixed while writing tests and performance measurements:
  1. `MapLabelContent.ComputeFingerprint` was order-sensitive for callers that did not pre-sort; it now validates unique source identities and sorts by stable source identity internally.
  2. `PinnedMapFonts.EnsureCollectionsRegistered` used a process-wide `bool`; Avalonia headless test sessions rebuild the `FontManager` per test, so the registration is now keyed on the live `FontManager` instance.
  3. `PinnedMapFonts.Identify` content-hashed the whole font file on every shaped run (≈26 ms per CJK run for the 16.4 MB font), making warm shaping average ~7.6 ms/label. With the `GlyphTypeface` identity cached weakly per live face, warm shaping is ~0.09 ms/label (see §1.1).
- Four defects were found by the independent fresh-clone review (`PRA-04-IMPLEMENTATION-INDEPENDENT-REVIEW-v0.1.md`) and fixed in `0386138a`:
  4. **F1 (Critical)** `SkiaMapLabelBackend` baked the device text origin into cached `RasterizedLabel` draw offsets while the raster cache key omitted position, so a pan that kept a label on screen redrew it at the previous frame's coordinates. Fixed: blob offsets are stored relative to the text origin and the device origin is applied at draw time.
  5. **F2 (Critical)** The viewport layout cache key used only `LabelSourceFingerprint` (identity + text) and omitted anchors/ordering keys, so moving an object without renaming it reused the stale placement. Fixed: `MapLabelContent.LayoutInputsFingerprint` (deterministic over candidates: identity, text, anchors, priority, scale suitability) is part of `ViewportLayoutCacheKey`.
  6. **F3 (Medium)** `ShapingFailureCount` reset to 0 on a layout cache hit; cached layouts now carry their shaping-failure count.
  7. **F4 (Low)** Rasters bypassed by the bounded cache (oversize/overflow) were never disposed; uncached rasters are now disposed after drawing.
  8. **F5 (Low, fixed in `c93f2af1`)** `MapSceneRenderer.DrawLabels` enumerated only expected text-stack exception types for its fail-closed path; it now catches any non-`OutOfMemoryException` from the label pipeline, disposes/forgets the failed pipeline, keeps geometry visible, and never falls back to system fonts.

## 1. Verification evidence

| Gate | Command | Result |
|---|---|---|
| Debug full solution | `dotnet test WorldView.sln -c Debug -v q --nologo` | **PASS** — 2434 tests, 0 failed (Domain 784, Application 200, Presentation 461, Desktop 567, Infrastructure 422) |
| Release build | `scripts/build.ps1 -c Release -v q --nologo` | **PASS** — exit 0 |
| Release full solution | `scripts/test.ps1 -c Release --no-build -v q --nologo` | **PASS** — 2430 tests, 0 failed (Domain 784, Application 200, Presentation 461, Desktop 563, Infrastructure 422; the 4-test delta is the pre-existing `#if DEBUG` `DebugCloseFaultTests`) |
| GitHub Actions exact-head CI (PR #135) | run `52047625689` on head `c93f2af1` | **PASS** — `windows-latest / Debug` and `windows-latest / Release` both `success` (earlier runs `52021560504` on `5cd31fb8`, `52020948724` on `0386138a`, `51957102265` on `cc804323`, `51956532866` on `c0d9d085`, `51944384580` on `a3cc488b`, `51943945146` on `9c104bc4`, `51941938395` on `e485cb59`, `51941428384` on `1f32f919` also passed) |

New tests added in this branch:

- `tests/WorldView.Presentation.Tests/Text/Pra04LabelPresentationTests.cs` (18 tests): P0 member-snapshot validation, label candidate text rules, source fingerprint order-independence and text sensitivity, `MapLabelContent` duplicate/mismatch rejection, `ComputeSourceFingerprint` ignoring non-Available members, `LayoutInputsFingerprint` order-independence and sensitivity to anchors/ordering keys (review F2), anchor policy for point / line (longest part arc midpoint) / polygon (bounds centre), shaped DTO validation (RTL visual permutation, glyph order preservation, gap/overlap/out-of-range cluster/duplicate visual index/bidi parity rejection), layout placement geometry, touching-as-collision, viewport clipping and no-placement rejection, priority ordering and input-order determinism, duplicate source identity, bounded cache entry/byte LRU eviction, oversize/overflow bypass and dispose semantics.
- `tests/WorldView.Desktop.Tests/Rendering/Text/Pra04TextRenderingTests.cs` (10 tests, inside the shared Avalonia headless session): pinned font resolution with expected SHA-256 for Noto CJK/Arabic, Latin golden glyph IDs for `"hello world"` in Inter, mixed-script run segmentation `"北京 Riyadh القاهرة hello"` (4 runs: Hani/CJK → Latn/Inter → Arab/Noto Arabic bidi 1 → Latn/Inter), RTL paragraph `"القاهرة 123"` (logical run array, reversed visual order), default-feature ligature policy (`"office affinity"`, `"fi fl ffi"` in Inter stay one glyph per UTF-16 code unit; Arabic `"لا"`, `"الله"` keep separate contextual glyphs in reversed visual cluster order — no ligature formed), unpinned fallback face fails closed, pipeline shaping/layout/raster cache statistics across frames and pan, per-label shaping-failure isolation with truthful stats on layout cache hits (review F3), pan keeping a label on screen redraws at the current anchor (review F1 regression), anchor move on the same viewport recomputes the layout instead of reusing a stale placement (review F2 regression).
- `tests/WorldView.Desktop.Tests/Presentation/DesktopRealMapContentEndToEndTests.cs` extended: the real SQLite+Assets map now asserts 3 label sources/candidates (`Spring`, `River`, `Island`) from `canonical_name`, `LabelSourceFingerprint` equality, renderer stats (3 candidates → 3 placed, 0 shaping failures) and rasterized label ink pixels inside the headless Avalonia session; after the mutation adds `Second spring` it asserts 4 sources and a changed `LabelSourceFingerprint`.

- `tests/WorldView.Desktop.Tests/Rendering/Text/Pra04LabelPerformanceTests.cs` (1 diagnostic test, `WV_PRA04_PERF_OUT=<path>` writes the measurements to a file): warm shaping over a 10-label mixed-script corpus, 500-label layout, and full pipeline frames at 200 labels (cold, warm-cached, panned, `RenderScaling` 2). It asserts only sanity invariants, never timing budgets.

Not verified / out of scope (carried honestly):

- Real-window compositor end-to-end: no automated CI test — a local attempt with a second Skia-backed headless session (`UseHeadlessDrawing = false` + `UseSkia`, `Window.CaptureRenderedFrame`) hung the test host and was discarded. The required real desktop-process / manual visual check was completed after merge on 2026-12-27: **PASS** (real Windows app window, labels rendered and recomputed on zoom; see §5 and `PRA-04-WINDOWS-REAL-WINDOW-LABEL-EVIDENCE-v0.1/`). Headless CPU-Skia pixel assertions remain the automated evidence.
- Label boxes collide with other labels only, not with geometry/POI marker shapes.
- Feature policy (closed by decision 2026-12-26): labels use the engine's default OpenType features with no explicit `FontFeature` toggles; the pinned-font golden test confirms Inter ligature-capable sequences (`"office affinity"`, `"fi fl ffi"`) and Arabic lam-alef (`"لا"`, `"الله"`) produce one glyph per source character with cluster mapping intact. Explicit `liga`/`clig` toggling is therefore not a product requirement.
- macOS: **out of scope by product-owner decision 2026-12-26 — V1 targets Windows only** (the shaped-run DTO stays pure data, nothing Windows-bound).

### 1.1 Performance measurements (Release, Windows 11 x64, local developer machine, single thread)

Measured by `Pra04LabelPerformanceTests` after warming up the shaper (50 shapes), the pipeline and the font manager, re-run after the review fixes (`0386138a`, which made cached rasters position-independent and added `LayoutInputsFingerprint` to the layout key). These are indicative developer-machine numbers, not CI gates.

| Path | Result |
|---|---|
| Warm shaping, 10-label corpus incl. CJK/Arabic/mixed (500 samples) | avg **0.116 ms** / p50 **0.075 ms** / p95 **0.260 ms** per label |
| Same before the `GlyphTypeface` identity cache (500 samples; measured on earlier head) | avg 7.56 ms / p50 0.91 ms / p95 26.07 ms (CJK runs dominated by re-hashing the 16.4 MB font) |
| Layout of 500 shaped labels, 1600×1000 logical viewport, zoom 1 | avg **2.44 ms** / p50 **1.24 ms**; 261 placed, rest collision/no-placement |
| Pipeline cold frame, 200 labels, 1600×1000 surface | **79.6 ms** (200 shape + layout + 140 rasterized; 0 shaping failures, 60 without a free placement) |
| Pipeline warm frame, same viewport (layout + raster cache hits) | avg **0.68 ms** / p50 **0.64 ms** per frame; 140 raster hits, 0 misses |
| Pipeline panned frame (new layout key, shaped cache hits) | avg **1.53 ms**; shaped hits 200 / misses 0, 145 placed |
| Pipeline frame at `RenderScaling = 2` (new raster keys, shaped hits) | **3.70 ms** once; shaped hits 200 / misses 0 |
| Cache footprint after the probe | shaped 200 entries / 234,300 B (cap 16 MiB), layout 8 entries / 1,030,856 B (cap 8 MiB), raster 285 entries / 153,960 B (cap 32 MiB) |

## 2. Implemented behaviour

### P0 — Label source projection (Application)

- `WorldView.Application/Abstractions/MapSceneProjectionSource.cs`: `MapSceneLabelSourceStatus { Available, DefinitionMissing, CanonicalNameAbsentOrBlank, InvalidText }`; `MapSceneProjectionMemberSnapshot` carries optional `CanonicalName`, `DefinitionHash`, `LabelStatus` (Available requires non-blank text + 64-char lowercase SHA-256; non-Available must not carry text).
- `WorldView.Application/UseCases/ReadMapSceneProjectionSourceUseCase.cs`: reads `database.ReadObjectDefinition(projectId, id)` JSON and the top-level `canonical_name` string; validates definition project/identity/hash; unpaired UTF-16 surrogates → `InvalidText`; re-reads all definitions at the end of the member loop and raises `CoreDomainConflictException` on hash drift (Definition-read coherence).
- No ID / TypeKey / geometry / demo text is ever used to synthesize a label.

### P1/P2 contract artifacts used as-is

- `LabelSourceFingerprint` is a separate identity: `sha256("pra04.label-source.v1\n" + for each source sorted by stable Object identity: sourceId "D" + 0x1F + UTF-16 length + 0x1F + exact text + "\n")`.
- SCID/2 and geometry `SceneContentFingerprint` were not modified; labels are additive to the snapshot.
- Shaped-run DTO (`ShapedTextModel.cs`): builder-neutral immutable records with `TypefaceIdentity` (family, typographic family, weight, slant, width, content SHA-256, font version, resolver key), `ShapedGlyph` (glyph id, run-relative source cluster, finite advanceX/offsetX/offsetY), `ShapedRun` (ISO 15924 script, `und` language tag, direction derived from bidi parity, `VisualOrderIndex`, explicit 18-field metrics, layout baseline origin, glyphs in engine order that is never re-sorted), `ShapedLabel` (logical adjacent runs covering `[0, SourceTextLength)`, visual order permutation, `SourceContentFingerprint = sha256("pra04.source-content.v1\n" + exact text)`, `ResultFingerprint`, `ModelVersion = pra04-shaping-model-v1`, culture policy `invariant`).

### P3 — Shaper (Desktop)

- `WorldView.Desktop/Rendering/Text/PinnedMapFonts.cs` (font set `pra04-fontset-v1`): Inter from `Avalonia.Fonts.Inter` 12.1.6 (`fonts:Inter#Inter`), embedded `NotoSansCJKsc-Regular.otf` (16,437,364 bytes, SHA-256 `2c76254f6fc379fddfce0a7e84fb5385bb135d3e399294f6eeb6680d0365b74b`) and `NotoSansArabic-Variable.ttf` (844,676 bytes, SHA-256 `63111b5b2e074dd48cc67692e0a2726d86ee94c1c37fe8598257b7b4e87e869e`), OFL texts and `Assets/Fonts/README.md` (sources, hashes, licence) embedded in `WorldView.Desktop.csproj`. Any typeface whose content SHA-256 is not in the pinned set raises → fail closed, never an OS font fallback.
- `WorldView.Desktop/Rendering/Text/AvaloniaMapLabelShaper.cs`: Avalonia 12.1.6 `TextLayout` (no wrap/trim, invariant culture via explicit `TextRunProperties` override, paragraph flow direction from `MapLabelScriptPolicy.DetectParagraphDirection`), reads `TextLine.GetTextBounds` → `ShapedTextRun`/`ShapedBuffer`, maps `GlyphInfo` to `ShapedGlyph`, maps `GlyphRun` to metrics + baseline origin, resolves Script through the versioned `MapLabelScriptPolicy` (`pra04-script-v1`), sorts runs into logical source order and validates coverage. `MapLabelShapingException` is the only failure mode surfaced to the pipeline.
- `Program.cs` installs the same `FontManagerOptions` (default family `fonts:Inter#Inter`, fallbacks CJK then Arabic) and registers the embedded collection after setup; `tests/WorldView.Desktop.Tests/Testing/HeadlessTestAppBuilder.cs` mirrors it for tests.

### P4 — Viewport label layout (Presentation, DPI-independent)

- `MapLabelModel.cs`: `MapLabelPolicy` (`pra04-label-style-neutral/v1`, `pra04-label-layout-v1`, `pra04-label-anchor-v1`; 13 logical px em, 4 px anchor gap, 2 px padding, 0 edge margin; placement alternatives Top → Right → Bottom → Left).
- `MapLabelAnchorPolicy.cs`: point → position; line/multi-line → arc-length midpoint of the longest part (lowest part index breaks ties); polygon/multi-polygon → centre of the first polygon's outer ring bounds.
- `LabelLayoutEngine.cs`: viewport in logical px (`Width, Height, CameraX, CameraY, Zoom`; no `RenderScaling` anywhere), canonical order priorityClass asc → sourcePriority asc → scaleSuitability desc → stable identity, duplicate source identity counted and dropped, non-finite transforms rejected, alternatives tried in order with box-in-viewport clipping (edge margin), touching boxes count as collision (`LabelBox.Intersects` uses `<=`), no candidate → rejected (no placeholder text), deterministic `LayoutFingerprint`, `ViewportLayoutCacheKey` includes label source fingerprint, font set version, viewport, zoom, style version and layout algorithm version.

### P5 — Glyph backend (Desktop, Option B)

- `WorldView.Desktop/Rendering/Text/SkiaMapLabelBackend.cs` (`pra04-raster-skia-v1`): per placed label, converts each shaped run into a positioned run on the public `SKTextBlobBuilder` using the shaped glyph ids in engine order and skia glyph positions derived from `AdvanceX/OffsetX/OffsetY` scaled by `GlyphScale × RenderScaling`; draws with `SKCanvas.DrawText(blob, x, y, paint)` at `(TextOrigin + LayoutBaselineOrigin) × RenderScaling`. `SKTypeface` instances come only from the pinned faces' bytes.

### P6 — Bounded caches and pipeline

- `WorldView.Presentation/Text/BoundedLruCache.cs`: generic LRU with hard entry cap and hard logical payload-byte cap, oversize bypass, `OverflowException` bypass, replacement/eviction callbacks, `CacheStatistics`, disposal rejects further use.
- `WorldView.Desktop/Rendering/Text/MapLabelRenderPipeline.cs`: shaped cache 4096 entries / 16 MiB, layout cache 8 entries / 8 MiB, raster cache 8192 entries / 32 MiB (disposes evicted `SKTextBlob`s); per-frame `MapLabelRenderStats` (candidates, placed, shaping failures, duplicates, rejected, cache hits/misses). Shaping, layout and rasterization exceptions are caught per frame; failing labels are skipped, never rendered as substitute text.
- Accounting note: byte caps use deterministic per-entry estimates (`320 + textLength*2 + Σ(192 + glyphs*32)` for shaped, `EstimatedPayloadBytes` for layout, `96 + runs*64 + glyphs*24` for raster). They bound the logical payload, not total managed/native overhead.

### P7 — Snapshot, freshness and renderer integration

- `MapSceneContentProjector` builds `MapLabelContent` from the projection source members and snapshot items (`ContentSceneProjection.LabelContent`, `LabelSourceFingerprint`) and asserts the fingerprint equals `MapLabelContent.ComputeSourceFingerprint(source)`.
- `SceneSnapshot` carries `Labels` (default `Empty`) and `LabelSourceFingerprint`, with `Diagnostics.LabelSourceCount` / `LabelCandidateCount`. `SceneAssembler` rejects a payload whose label content is null, whose fingerprint differs from the recomputed one, or whose candidate anchors are non-finite.
- `ContentScenePreparationPlan` carries optional `LabelSourceFingerprint`; `PresentationRequestCoordinator` rejects a completed payload whose label fingerprint no longer matches the plan (`RejectedStale`); `SceneSnapshotPublisher` tracks `_desiredLabelSourceFingerprint` so `source_identity_mismatch` also fires when only label text changed (for example a rename with identical geometry).
- `DesktopContentScenePreparationFactory` forwards `MapLabelContent.ComputeSourceFingerprint(source)`.
- `MapSceneRenderer` keeps a lazily created `MapLabelRenderPipeline`, draws labels after map geometry for the `MapGeometry` layer, exposes `LastLabelRenderStats`, and is fail-closed: any pipeline construction/draw failure disables labels for that renderer instance (`_labelPipelineFailed`) while geometry rendering continues unchanged. Label ink color is `SKColor(0x26, 0x2F, 0x36)`.

## 3. Files changed

Modified (source): `WorldView.Application/Abstractions/MapSceneProjectionSource.cs`, `WorldView.Application/UseCases/ReadMapSceneProjectionSourceUseCase.cs`, `WorldView.Presentation/Projection/MapSceneContentProjector.cs`, `WorldView.Presentation/Scene/SceneSnapshot.cs`, `WorldView.Presentation/Assembly/SceneAssembler.cs`, `WorldView.Presentation/Publication/ContentScenePreparationContracts.cs`, `WorldView.Presentation/Publication/PresentationRequestCoordinator.cs`, `WorldView.Presentation/Publication/SceneSnapshotPublisher.cs`, `WorldView.Desktop/DesktopContentScenePreparationFactory.cs`, `WorldView.Desktop/Program.cs`, `WorldView.Desktop/Rendering/MapSceneRenderer.cs`, `WorldView.Desktop/WorldView.Desktop.csproj`.

New (source): `WorldView.Presentation/Text/{BoundedLruCache,ShapedTextModel,MapLabelModel,MapLabelAnchorPolicy,LabelLayoutEngine,MapLabelScriptPolicy,ShapedLabelCacheKey}.cs`; `WorldView.Desktop/Rendering/Text/{PinnedMapFonts,AvaloniaMapLabelShaper,SkiaMapLabelBackend,MapLabelRenderPipeline}.cs`; `WorldView.Desktop/Assets/Fonts/{NotoSansCJKsc-Regular.otf,NotoSansArabic-Variable.ttf,OFL-NotoSansCJK.txt,OFL-NotoSansArabic.txt,README.md}`.

Tests: new `tests/WorldView.Presentation.Tests/Text/Pra04LabelPresentationTests.cs`, `tests/WorldView.Desktop.Tests/Rendering/Text/Pra04TextRenderingTests.cs`; modified `tests/WorldView.Desktop.Tests/Presentation/DesktopRealMapContentEndToEndTests.cs`, `tests/WorldView.Desktop.Tests/Testing/HeadlessTestAppBuilder.cs`, `tests/WorldView.Presentation.Tests/Publication/ContentPublicationFreshnessTests.cs`.

Docs: this report; `plan.md` ledger entry §10.119.

## 4. Open items / recommended next steps

1. Independent fresh-clone review: completed (`PRA-04-IMPLEMENTATION-INDEPENDENT-REVIEW-v0.1.md`). Head `cc804323` was **REJECTED** on two critical findings (F1 cached raster position, F2 layout cache key missing anchors); F1–F4 were fixed in `0386138a` with regression tests (re-review verdict **APPROVED_WITH_FOLLOW_UP**), and F5 was fixed in `c93f2af1`; no open review findings remain. The review was performed by the same assistant in a fresh clone from GitHub, not by an external reviewer; the product owner accepted and merged all three PRs on 2026-12-27.
2. Closed: PR #133, PR #134 and PR #135 are merged to `master` (`1bce92ea`, `37c09bbd`, `8afc20f5`); merged implementation tree equals verified head `b15d1886`.
3. Closed items: performance measurement (see §1.1; the probe also exposed and fixed the per-run font hashing defect); font payload — **product owner decision 2026-12-26: the full embedded Noto Sans CJK SC + Noto Sans Arabic set is accepted, no subsetting** (C4 closed); feature policy — default OpenType features, no explicit toggles, pinned by test (`e20c5712`); macOS — out of scope, Windows-only V1 per product owner 2026-12-26.
4. Closed item: real-window compositor check — completed after merge on 2026-12-27 as a real desktop-process / real-window manual visual verification (**PASS**, see §5); an automated real-window CI test is still not implemented (headless `CaptureRenderedFrame` route hung locally).
5. Product-level label styling (selection colour, zoom-based fade/declutter thresholds) is intentionally left at the neutral V1 style (`pra04-label-style-neutral/v1`); layout currently avoids label–label overlap only.
6. Closed: PR #135 merged to `master` on 2026-12-27 (`8afc20f5`); the implementation and docs branches remain on the remote per repository convention.

## 5. Post-merge real-window label verification — 2026-12-27

- Revision: `master` @ `54f21533` (implementation files identical to verified PR #135 head `b15d1886`), Debug `WorldView.Desktop.exe`.
- Method: real desktop process launched on an isolated Windows virtual desktop and driven via Windows UI Automation; the console session captured the rendered window with `Graphics.CopyFromScreen` and cropped to the WorldView window (no synthetic pixels). Full procedure, fixture data and limitations: `PRA-04-WINDOWS-REAL-WINDOW-LABEL-EVIDENCE-v0.1/README.md`.
- Fixture: exported from the existing E2E hook `WV_I7_GUI_FIXTURE_OUT` (4 real `canonical_name` candidates: `Spring`, `River`, `Island`, `Second spring`); no sample `.wvproject` is checked into the repository.
- Observed:
  - Real window opened the project and map (`I7 populated map`), status `场景已发布（快照 v1）`; label glyphs rendered in the pinned Inter face at the neutral ink colour over map geometry.
  - At the initial scale (effective zoom `267%`; readout `100%` until first zoom action): labels `Island`, `Spring`, `Second spring` visible; `River` dropped by label–label collision because its line arc-length midpoint `(36, 37)` is 5 world units from `Spring` `(40, 40)` and no Top/Right/Bottom/Left alternative is free at that scale.
  - After one zoom-out (`−`, readout `222%`): `River` appears below `Spring`; all 4 candidates drawn. The river centreline crosses the `River` label box, consistent with the recorded label–geometry avoidance gap.
  - After zoom-in (`+`, readout `267%`): `River` disappears again while the other three remain, demonstrating viewport-key relayout and no stale raster/layout in the real window.
- Evidence: `PRA-04-WINDOWS-REAL-WINDOW-LABEL-EVIDENCE-v0.1/artifacts/real-window-zoom267-three-labels.png` (and `-2x`), `real-window-zoom222-four-labels.png` (and `-2x`).
- Remaining limits: manual real-window verification, not an automated CI test; mouse-wheel zoom/pan not exercised in the GUI (pan is covered by the F1 regression test); label–geometry avoidance and product V1 styling remain out of scope; macOS remains out of scope.