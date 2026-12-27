# PRA-04 P1 — Windows Text Shaping Technology Spike Result V0.1

- Date: 2026-12-17
- Executor: local Codex agent (ZCode), single Windows machine, sequential execution
- Taskbook: `docs/map-engine/PRA-04-P1-WINDOWS-TEXT-SHAPING-SPIKE-TASKBOOK-v0.1.md` (commit `08543a4c`, branch `docs/pra-04-text-label-design-v0.1`)
- Spike root (all artifacts): `C:\Users\Administrator\AppData\Local\Temp\worldview-pra04-spike\`
- Work mode: research/spike only. **No production source, package, font, schema, UI or Git change was made.**

## 0. Final disposition

> **P1 PASS — candidate validated; ready for design acceptance review**

Candidate: **Avalonia `TextLayout` → `GlyphRun` → renderer-neutral immutable glyph DTO → same-frame rendering** (Option A `DrawingContext.DrawGlyphRun` overlay **and** Option B leased-`SKCanvas` via public SkiaSharp `SKTextBlob` rebuilt from the DTO). All taskbook §14 acceptance criteria are supported by executed evidence listed below. Direct `SkiaSharp.HarfBuzz` (Candidate B) was dependency-resolvable but is **rejected for the current baseline** (requires a production dependency addition + HarfBuzzSharp patch bump; adds no shaping capability Avalonia does not already provide; supplies no paragraph bidi).

## 1. Repository baseline before/after

| Item | Value |
|---|---|
| Checked-out branch at start | `impl/pra-03-g5-renderer-culling-v0.1` |
| `git rev-parse HEAD` before | `ca83a5a6cc5d89f948d4b328b39947ee5c7bd3e7` |
| `git status --short` before | only pre-existing untracked user files (`.artifacts/`, `.workbuddy/`, logs, `scratch/`, 2 docs/research files); **zero tracked modifications** |
| Taskbook baseline commit | `dd958a1979887854a981c62e468e606fe49d104d` (= origin/master after PR #131 merge) |
| Relationship | `ca83a5a6` is an ancestor of `dd958a19`; `git diff ca83a5a6 dd958a19 --stat` = **plan.md only (21 added documentation lines)**; `global.json`, `Directory.Build.props`, `WorldView.Desktop.csproj`, `WorldView.Presentation.csproj` **byte-identical** between the two commits |
| Working-tree execution note | No checkout/reset/stash/clean was performed. The taskbook and 4 related PRA-04 design docs are on the unmerged docs branch and were read via `git show origin/docs/pra-04-text-label-design-v0.1:<path>` |
| `git rev-parse HEAD` after | `ca83a5a6cc5d89f948d4b328b39947ee5c7bd3e7` (unchanged) |
| `git status --short` after | identical to before (same untracked user files; nothing added, modified or removed in tracked paths) |

Evidence: `evidence/00-git-baseline.txt`.

## 2. Environment

- Windows 11 x64 (build 10.0.26300), RID `win-x64`, Chinese (Simplified) system locale; probe pinned `CultureInfo.InvariantCulture` for shaping determinism.
- .NET SDK **11.0.100** (only SDK installed), runtime 11.0.0. Evidence: `evidence/01-dotnet-info.txt`.
- `dotnet restore WorldView.sln` exit 0 (`evidence/02-restore.log`); baseline builds `dotnet build WorldView.sln -c Debug --no-restore` exit 0 and `-c Release --no-restore` exit 0, 0 errors (`evidence/05-baseline-builds.log`).

## 3. Exact resolved dependency graph (restore is the authority)

Desktop direct: `Avalonia 12.1.6`, `Avalonia.Desktop 12.1.6`, `Avalonia.Themes.Fluent 12.1.6`, `Avalonia.Fonts.Inter 12.1.6`, `AvaloniaUI.DiagnosticsSupport 2.2.3`, `CommunityToolkit.Mvvm 8.4.2`, `Microsoft.Extensions.DependencyInjection 11.0.0`. No direct SkiaSharp/HarfBuzz reference.

Text-stack transitives actually resolved (`dotnet list package --include-transitive`, `evidence/03-desktop-packages.txt`):

| Package | Resolved |
|---|---|
| Avalonia.Skia | 12.1.6 |
| Avalonia.HarfBuzz | 12.1.6 |
| HarfBuzzSharp | 8.3.1.3 |
| HarfBuzzSharp.NativeAssets.Win32 | 8.3.1.3 |
| SkiaSharp | 3.119.4 |
| SkiaSharp.NativeAssets.Win32 | 3.119.4 |
| Avalonia.Angle.Windows.Natives | 2.1.27548.20260419 |

Windows x64 native assets in `project.assets.json` (`evidence/04-Desktop-project.assets.json`): `libSkiaSharp.dll` (SkiaSharp.NativeAssets.Win32/3.119.4), `libHarfBuzzSharp.dll` (HarfBuzzSharp.NativeAssets.Win32/8.3.1.3), `av_libglesv2.dll` (Angle), `e_sqlite3.dll` (SQLite/3.53.4). Publish output confirms these ship in `runtimes/win-x64/native/` (libSkiaSharp 11.6 MB, libHarfBuzzSharp 1.8 MB).

**Presentation dependency boundary (verified)**: `WorldView.Presentation.csproj` references only `WorldView.Application`; its transitive package list contains no Avalonia/SkiaSharp/HarfBuzzSharp (`Corvus.Regex.Ecma262`, `Corvus.Text.Json`, `MackySoft.Json.Canonicalization`, `Newtonsoft.Json`, `NodaTime` only); no `Avalonia*`/`SkiaSharp*` namespace appears in any Presentation `.cs` file.

## 4. Avalonia 12.1.6 API capability table

Full reflection+XML-docs dump: `evidence/10-api-capability.json` / `.md`; runtime probes in `evidence/probe-smoke.log`, `evidence/probe-fontprobe.log`. Key findings (all verified at runtime, not assumed):

| Capability | Status | Evidence |
|---|---|---|
| `TextLayout` full ctor with `letterSpacing`, `FontFeatureCollection`, `maxLines` | **available-public** | reflection dump §TextLayout ctors; used by corpus runner |
| Text line enumeration (`TextLayout.TextLines` → `TextLine.TextRuns`) | **available-public** | runtime smoke |
| Shaped run access — run element type is **`ShapedTextRun`** (public), exposes public `GlyphRun` property | **available-public** | runtime smoke (12.x renamed the 11.x `ShapedTextCharacters`) |
| `GlyphRun` glyph data | **available-public**: `GlyphInfos` (`GlyphInfo { GlyphIndex: ushort, GlyphCluster: int, GlyphAdvance: double, GlyphOffset: Vector }`), `Characters`, `BiDiLevel`, `IsLeftToRight`, `Bounds`, `InkBounds`, `BaselineOrigin`, `GlyphRunMetrics` (Baseline/Width/WidthInclTrailing/Height/TrailingWhitespaceLength/NewLineLength/FirstCluster/LastCluster), caret/cluster mapping (`FindGlyphIndex`, `FindNearestCharacterHit`, `GetDistanceFromCharacterHit`, …), `BuildGeometry()` | runtime smoke output |
| Resolved font identity | **available-public**: `GlyphRun.GlyphTypeface` (`FamilyName`, `TypographicFamilyName`, `Metrics`, `Weight/Style/Stretch`, `GlyphCount`, `CharacterToGlyphMap`, `PlatformTypeface.TryGetStream(out Stream)`) → font **bytes retrievable and hashable** (SHA-256 identity proof executed) | corpus DTO output; `evidence/21-glyph-dtos.md` |
| Per-run fallback resolution visibility | **available-public** — every run exposes its resolved `Typeface`/`GlyphTypeface` | corpus AR-01/FB-01 runs |
| Low-level deterministic shaping control | **available-public**: `TextShaper.ShapeText(text, TextShaperOptions { GlyphTypeface, FontRenderingEmSize, BidiLevel, Culture, LetterSpacing, FontFeatures })` → `ShapedBuffer` (public glyph list + `BidiLevel`) | reflection dump |
| Drawing via Avalonia | **available-public**: `DrawingContext.DrawGlyphRun(IBrush, GlyphRun)` | used in Option A |
| Drawing shaped glyphs on a **raw** SKCanvas | **public SkiaSharp path**: `SKTextBlobBuilder.AllocatePositionedRun(font, count, bounds)` → glyphs/positions spans → `SKTextBlob` → `SKCanvas.DrawText`. (Avalonia's internal `GlyphRunImpl.GetTextBlob` is **internal** — not required and not used.) | Option B executed |
| Custom font collection registration | **available-public**: `FontManager.AddFontCollection(EmbeddedFontCollection(key, source))`, keys **must** use the `fonts:` scheme; family address form is **`fonts:{key}#{FamilyName}`** (bare family names do NOT route to custom collections — verified empirically, `probe-fontprobe.log`) | font registration executed |
| Global fallback pinning | **available-public**: `FontManagerOptions { DefaultFamilyName, FontFallbacks: [{ FontFamily, UnicodeRange }] }` consumed at builder time | FB-01 fallback boundary |
| Pinned font collection (`PinnedFontCollection`) | **unavailable** in 12.1.6 (type not found) — `EmbeddedFontCollection` + `FontManager.AddFontCollection` is the public replacement | reflection dump |
| `Inter` production font payload | **available-public**: `Avalonia.Fonts.Inter.InterFontCollection` (parameterless, public) — reuses the exact package-embedded bytes | `evidence/probe-shape.log` |
| Lease feature under CPU raster targets | **available**: `ISkiaSharpApiLeaseFeature` obtainable inside `RenderTargetBitmap` rendering (checked at runtime, `evidence/35-lease-availability.txt`) | same-frame proof |
| Ligature feature toggle API | **available-public** `Avalonia.Media.FontFeature`/`FontFeatureCollection` (ctor params on `TextLayout`); **explicit toggle behavior NOT VERIFIED in this spike** (default-feature behavior recorded only) | §5 LA-02 |

**Core requirement check (taskbook §4)**: glyph IDs, source clusters, advances, offsets, run direction/bidi level, resolved font identity+bytes, and conservative extents are **all exposed through public API**. No reflection hack is needed for the proposed production design. (Reflection was used only to diagnose API shape and to read protected `Visual.VisualChildren` count as a test diagnostic.)

## 5. Candidate A prototype — corpus results (taskbook §7)

Harness: `avalonia-textlayout/` throwaway console project pinned to the exact baseline versions (Avalonia 12.1.6, Avalonia.Desktop 12.1.6, Avalonia.Fonts.Inter 12.1.6, SkiaSharp 3.119.4). Fonts pinned as files in `fonts/` (§8 below).

Shaping pipeline: `TextLayout(text, Typeface("fonts:Inter#Inter"), 20, …, FlowDirection, …)` → `TextLines` → `ShapedTextRun.GlyphRun` → neutral DTO.

| ID | Text (code points) | Runs | Resolved fonts (per run) | Direction | Result |
|---|---|---|---|---|---|
| ZH-01 | 黄河 U+9EC4 U+6CB3 | 1 | Noto Sans CJK SC (pinned sha 2C76254F…) | LTR | PASS — 2 glyphs, IDs [46987, …] ≠ Unicode (glyphId 46987 for U+9EC4; cross-checked against font cmap) |
| ZH-02 | 长安城 | 1 | Noto Sans CJK SC | LTR | PASS — 3 glyphs, conservative `InkBounds` captured |
| LA-01 | São Tomé (precomposed ã U+00E3, é U+00E9) | 1 | Inter | LTR | PASS — 8 glyphs, 1:1 clusters |
| LA-02 | `office affinity` | 1 | Inter | LTR | PASS (honest record) — 15 glyphs for 15 chars: **no ligature formed under default features**; `FontFeature` toggle API exists (explicit liga-off behavior NOT VERIFIED) |
| AR-01 | مرحبا بالعالم | 3 | Noto Sans Arabic + Inter(space) + Noto Sans Arabic | **bidi level 1 (RTL)** | PASS — contextual forms shaped; visual RTL order (PNG `A-AR-01-0.png`); glyph sequence [9,315,16,27,31,79] clusters [4,3,3,2,1,0] — **byte-identical to direct HarfBuzzSharp** (§10) |
| MIX-01 | مدينة Cairo 2026 | 2 | Noto Sans Arabic (bidi=1) + Inter (bidi=0) | LTR base | PASS — correct bidi segmentation and visual placement (Arabic segment left, Latin+digits right; PNG `A-MIX-01-0.png`) |
| CM-01 | école decomposed (e U+0065 + U+0301 c o l e) | 1 | Inter | LTR | PASS — 5 glyphs; mark attached via cluster mapping (first glyph = é-composed glyph id 616 = Inter cmap's é) |
| PU-01 | River — North (12) (em dash U+2014) | 1 | Inter | LTR | PASS |
| FB-01 | 黄河 Noto (CJK deliberately absent from primary font — **cmap-proven**: Inter cmap has no U+9EC4, `evidence/70-font-identity-cmap.txt`) | 2 | Noto Sans CJK SC (sha 2C76254F…) + Inter (sha 41AB0F70…) | LTR | PASS — deterministic fallback run split with resolved identities; PNG `A-FB-01-0.png` |

Determinism: each case re-shaped 3× within one process → content hashes identical (STABLE); additionally the **same hashes reproduced in an independent second process** (`probe-shape.log` vs `probe-render.log` cross-process check) → shaping is deterministic across process boundaries on the pinned environment.

DTO: full JSON `evidence/20-glyph-dtos.json`, human-readable per-glyph listing `evidence/21-glyph-dtos.md`. DTO structure: `LabelShapingDto → ShapedRunDto → GlyphMetricsDto[]` + `TypefaceIdentityDto` (+ SHA-256 of the resolved font bytes read back through `GlyphTypeface.PlatformTypeface.TryGetStream` — a stronger identity witness than file paths). **DTO purity audit PASS** (`DtoAudit` walks the entire reachable object graph; no Avalonia/SkiaSharp/HarfBuzzSharp types — recorded at the top of `21-glyph-dtos.md`).

Note: clusters emitted by `GlyphRun` are per-run relative; the DTO records `TextStart` so consumers can map to absolute source indices. `TextStart` is computed by `IndexOf` and recorded honestly (duplicate-run ambiguity is a production design concern, not a shaping gap — production should capture run source ranges from the layout stage directly).

## 6. Same-frame viewport integration proof (taskbook §6) — **PROVEN, both options**

Harness: `sameframe/` throwaway project replicating the production pattern outside the repo (`SameFrameHost.cs`): `Control.Render` captures an immutable frame record (logical W/H, RenderScaling, camera, zoom, generation, labels, geometry) → one `ICustomDrawOperation` → `ISkiaSharpApiLeaseFeature.Lease()` → draws geometry **and** shaped labels on the same `SKCanvas`. 22/22 checks PASS (`evidence/40-sameframe.log`):

**Option B (leased canvas — the production `MapDrawOperation` seam):**
- lease feature available in the CPU render target (`35-lease-availability.txt`);
- text anchor maps to expected logical coordinate (520 vs 520);
- label ink present at anchor region; labels drawn over shared-transform geometry (z-order: geometry first, labels later in the same operation);
- pan (camera +30 world) moves label ink by exactly −30 logical px (content follows the camera; captured immutable frames → no stale labels);
- zoom ×1.5 keeps the label anchored to the same world point (shared camera transform within the captured frame);
- edge label clipped deterministically by the logical-pixel `canvas.ClipRect`;
- frame generation advances per capture; **zero** per-label `Visual` children (checked 0).

**Option A (`context.DrawGlyphRun` in the same `DrawingContext` after the map operation):** all 10 checks PASS with identical anchor/camera behavior.

**RenderScaling (device boundary)**: with the op applying `frame.RenderScaling` itself — exactly what production `MapSceneRenderer` does (`TransformToDevice(transform, v, scaling)`; the leased canvas is raw device pixels) — output is 1200×600 for 800×400 logical at 1.5, and label ink lands at device anchor (780,450) = logical (520,300)×1.5: **scaling applied exactly once, by the draw operation, at the device-pixel boundary**. Boundary note recorded: `RenderTargetBitmap.Render(visual)` applies its own dpi vector when a dpi≠96 bitmap is used (harness artifact; production pipeline passes through the TopLevel device transform instead — the separate ScalingProbe with `CreateDrawingContext` + dpi vector independently confirmed exactly-once scaling at 1.0/1.25/1.5/2.0).

Required §6 properties not covered by this disposable harness are implementation-phase items (resize/window lifecycle), but the integration mechanism — same captured frame, same camera, same clip, same coordinate and DPI contract, no per-label visuals — is proven. **No blocker.**

## 7. Font fallback, identity and license inventory (taskbook §8, §11)

Primary Latin font = the production package's own payload (`InterFontCollection` from `Avalonia.Fonts.Inter 12.1.6`, family `Inter`, font version `3.019;git-0a5106e0b`, license **SIL OFL 1.1** embedded in the font name table; package license MIT). CJK/Arabic fonts are redistributable OFL fonts pinned as local files in the spike (`fonts/`, not added to the repository):

| Font | Version (name table) | SHA-256 | Size | License / source |
|---|---|---|---|---|
| Inter (from package, extracted via `PlatformTypeface.TryGetStream`) | 3.019 | `41ab0f707a2bfab8133ccdfcdab52282f5f79e5751f43a264805451c7bb95fb8` | 309,828 B | SIL OFL 1.1 — Avalonia.Fonts.Inter 12.1.6 (production payload) |
| Noto Sans CJK SC Regular | 2.004 | `2c76254f6fc379fddfce0a7e84fb5385bb135d3e399294f6eeb6680d0365b74b` | 16,437,364 B | SIL OFL 1.1 — `notofonts/noto-cjk` (Sans/LICENSE copied: `fonts/LICENSE-noto-cjk.txt`) |
| Noto Sans Arabic Regular | 2.012 | `252629ca0e87b6233851249b8cbf7b43445211a8caf199f1b306a19202251508` | 194,176 B | SIL OFL 1.1 — built TTF via npm `@expo-google-fonts/noto-sans-arabic` 0.4.3 (`LICENSE_FONT`: `fonts/LICENSE-noto-arabic.txt`; package license "MIT AND OFL-1.1") |

Coverage proof (cmap parse, `evidence/70-font-identity-cmap.txt`):
- Inter: `a`→504, `é`→616, **`黄`(U+9EC4)→ABSENT**, **`م`(U+0645)→ABSENT** — the primary font genuinely lacks CJK/Arabic (FB-01 boundary legitimately forced);
- Noto Sans CJK SC: `黄`→46987 — **identical to the GlyphRun glyph ID** Avalonia produced (ZH-01);
- Noto Sans Arabic: `م`→74 (isolated form present; shaped forms via HarfBuzz).

Deterministic fallback execution: `FontManagerOptions.FontFallbacks` pinned per Unicode range (`0x2E80–0x9FFF` → `fonts:spike-cjk#Noto Sans CJK SC`; `0x0600–0x06FF` + `0xFB50–0xFEFF` → `fonts:spike-arabic#Noto Sans Arabic`); every run's resolved font bytes were hashed and matched the pinned file SHA-256 (any non-pinned resolution would have been recorded as `NON-PINNED-RESOLUTION` — none occurred in the corpus). Bare family names do not silently route to machine fonts in the pinned configuration; OS implicit fallback was **not used** as acceptance evidence. (The default-font smoke run before pinning did resolve CJK via OS `Microsoft YaHei UI` — recorded as the contrast case the contract forbids relying on.)

## 8. CPU pixel / RenderScaling / repeatability (taskbook §10)

- **Option A** (Avalonia `DrawGlyphRun` → `RenderTargetBitmap` CPU): 9 corpus cases × 3 repeats — raw BGRA pixel hashes (via public `CopyPixels`) identical per case (`probe-render.log`): **DETERMINISTIC**. PNGs: `artifacts/A-*.png` (visually verified: Arabic RTL contextual forms, bidi mix, combining mark, CJK fallback split all correct).
- **Option B** (DTO → public `SKTextBlobBuilder` → raw `SKCanvas`): 9 × 3 identical — **DETERMINISTIC**. PNGs: `artifacts/B-*.png`.
- Option A vs Option B outputs differ pixel-wise (different text rasterization settings on the two paths; both individually deterministic). Not an acceptance item; production must standardize on one glyph path (recommend B for the leased canvas; the same DTO feeds measurement and drawing so consistency is preserved).
- **RenderScaling 1.0 / 1.25 / 1.5 / 2.0** (`evidence/30-scaling.log`, PNGs `S-scale-*.png`): device dimensions exactly logical×scaling (300×60 / 375×75 / 450×90 / 600×120); ink width in device px 89→112→135→180 (logical ≈ 89.6–90 constant); logical run widths fixed by a single logical shaping; per-scaling pixel determinism TRUE.
- Cross-process shaping stability: 8/8 corpus cases produced identical content hashes in independent processes.
- Pixel-hash equality across operating systems is out of scope (Windows-only spike, per taskbook).

## 9. Performance and memory (taskbook §12) — `evidence/probe-perf.log`

Repeatable harness; medians/p95 over n=200; batch sizes 100/1000/5000 across a ZH/LA/AR/MIX corpus mix. No pass thresholds invented; raw numbers:

- **Cold shaping** (first use per text, includes font/shaper init): first text in process ≈ **153 ms**; subsequent cold texts 1.7–9.8 ms (median 4.4 ms).
- **Warm shaping-only** (layout + run walk, no identity hashing): ZH **0.079 ms**, LA **0.010 ms**, AR **0.045 ms**, MIX **0.039 ms**, LAT **0.021 ms** per label (p95 ≤ 0.21 ms).
- **Full DTO + font-bytes identity hashing** adds 1.3–77 ms per shape — dominated by hashing the 16 MB CJK OTF; this is the spike's *evidence* cost. Production should fingerprint font files once at font-set load, never per label.
- **DTO extraction vs layout**: `TextLayout` alone ≈ 0.035 ms; full `ShapeCase` ≈ 3.6 ms (again identity-hash dominated in the harness).
- **Batches, shaped-run cache model** (shape once per distinct text): 100 labels draw 39 ms (0.39 ms/label incl. first-pass warmup), 1000 → 55 ms (**0.055 ms/label**), 5000 → 53 ms (**0.011 ms/label**); allocations ≈ 53–57 MiB per batch (harness allocates paints/blobs per label; a production backend pools these).
- **No-cache reshape model**: ~18–19.7 ms/label and **10.7 GB allocations for 1000 labels** — reshaping per frame is categorically unacceptable, confirming the contract's shaped-run cache requirement.
- **Retained memory**: 1000 shaped-DTO entries ≈ 3.0 MB GC-retained / 3.9 MB serialized (~4 KB/entry upper bound) — bounded and small.
- Dominant costs ranked: glyph rasterization + per-label harness allocations ≫ shaping (warm) ≫ extraction; font initialization is a one-time cold cost.

## 10. Candidate B — direct SkiaSharp.HarfBuzz (taskbook §9) — **REJECTED FOR CURRENT BASELINE**

Executed (not inferred) in `candidate-b/`:
1. **An exact compatible set exists and restores with zero conflicts**: `Avalonia 12.1.6` + `Avalonia.Desktop 12.1.6` + `SkiaSharp.HarfBuzz 3.119.4` + `SkiaSharp 3.119.4` + `HarfBuzzSharp 8.3.1.5` (resolved graph `evidence/61-candidate-b-assets.json`; note SkiaSharp.HarfBuzz 3.119.4 requires `HarfBuzzSharp >= 8.3.1.5`, a **patch bump** of the baseline's 8.3.1.3; latest 4.x line — SkiaSharp.HarfBuzz 4.151.1+ / HarfBuzzSharp 14/15 — is a different major line and remains incompatible, as the source audit predicted).
2. **One coherent shaping engine proven by cross-engine glyph equality**: HarfBuzzSharp 8.3.1.5 shaping `مرحبا` on the pinned Noto Sans Arabic produced **exactly** the glyph sequence and clusters Avalonia produced: `glyphIds=[9,315,16,27,31,79]`, `clusters=[4,3,3,2,1,0]`, direction RTL, script Arab (`evidence/60-candidate-b.log`). Native `libHarfBuzzSharp.dll` (win-x64, from the 8.3.1.5 graph) loaded and shaped successfully.
3. **Paragraph bidi**: `HarfBuzzSharp.Buffer` exposes **no bidi API** (checked by reflection; HarfBuzz upstream documents that it does not perform paragraph bidi). Candidate B therefore needs an explicit UAX#9 implementation + script/language segmentation + a font resolver/fallback policy — all things Avalonia's text stack already performs.
4. **Rejection rationale**: adopting Candidate B adds a new direct production dependency (+ HarfBuzzSharp patch bump) while duplicating shaping Avalonia already provides; it was not needed because Candidate A passed every gate.

## 11. Packaging, size (taskbook §11)

- `dotnet publish src/WorldView.Desktop -c Release` → output ≈ 626 MB total (incl. EF Core, Avalonia, all RID natives), `runtimes/win-x64/native/`: libSkiaSharp.dll 11.6 MB, libHarfBuzzSharp.dll 1.8 MB, av_libglesv2.dll 5.4 MB, e_sqlite3.dll 1.9 MB.
- **Candidate A adds zero new managed or native binaries** — the entire text stack (Avalonia.HarfBuzz, HarfBuzzSharp, SkiaSharp) is already resolved and shipped by the baseline graph.
- Inter is already in the production payload (`Avalonia.Fonts.Inter.dll` 1.9 MB, all weights embedded).
- **New payload if PRA-04 pins the spike's fonts**: Noto Sans CJK SC 16.4 MB + Noto Sans Arabic 0.19 MB ≈ **16.6 MB** of font assets (subset/tiering is a separate design decision, out of spike scope).
- No dependency introduces a new native DLL, platform restriction or maintenance burden for Candidate A.

## 12. Risks, unresolved questions, NOT-VERIFIED items

1. **Real-window (compositor) frame not exercised**: the same-frame proof runs on CPU raster targets (`RenderTargetBitmap`, direct `SKSurface`), which is also how the repository's existing pixel-oracle suite works. A real-window E2E with the production pipeline remains an implementation-phase acceptance item (repo already has Desktop E2E infrastructure). Not a blocker for the technology gate.
2. **Ligature feature toggling NOT VERIFIED**: `Avalonia.Media.FontFeature` exists, but an explicit liga-off run was not executed; LA-02 recorded default-feature behavior (no ligature with Inter default settings at these settings — recorded honestly). If the label design needs deterministic ligature control, a follow-up probe should exercise `FontFeatureCollection` on `TextLayout`.
3. **Candidate B patch bump**: if ever revisited, HarfBuzzSharp 8.3.1.3 → 8.3.1.5 is required for SkiaSharp.HarfBuzz 3.119.4 (patch-level, same 8.3.1.x line, proven loadable).
4. **A/B pixel difference**: the two glyph paths rasterize slightly differently; the design must standardize one path so measurement and pixels agree (recommend Option B on the leased canvas).
5. **Culture policy**: probes pinned `InvariantCulture`; production label shaping should pin explicit culture per label policy (Avalonia exposes `TextRunProperties.CultureInfo` per run).
6. **Single-line only**: corpus labels are `NoWrap`; multi-line paragraph behavior (wrapping/breaking) is out of map-label scope for V1.
7. **`TextStart` derivation**: run source ranges in the spike were derived by `IndexOf`; the production design should propagate exact run source offsets from the layout stage (cluster mapping itself is exact).
8. **`GlyphRun`/`TextLayout` disposal**: spike disposed explicitly; production must own disposal lifetimes per frame/cache policy (API is disposable, no leaks observed in repeats).
9. **Subset/size strategy** for CJK fonts (16.4 MB) is a future design decision; no font subsetting was attempted.
10. **macOS**: deferred by product policy; nothing Windows-bound was assumed in the DTO design (pure data), but macOS rendering is unproven here.
11. Early probe crash artifacts kept for honesty: `evidence/fatal.txt` (an intermediate Option B run before Inter bytes were pinned to disk — fixed and rerun; final runs clean).

## 13. Required deliverables index (taskbook §13)

| Deliverable | Path |
|---|---|
| 1. HEAD/status before+after | `evidence/00-git-baseline.txt` |
| 2. Windows/SDK/runtime | `evidence/01-dotnet-info.txt` |
| 3. Dependency graph + native assets | `evidence/02-restore.log`, `evidence/03-desktop-packages.txt`, `evidence/04-Desktop-project.assets.json`, `evidence/05-baseline-builds.log`, `evidence/61-candidate-b-assets.json` |
| 4. API capability table | `evidence/10-api-capability.json`, `evidence/10-api-capability.md`, `evidence/probe-smoke.log`, `evidence/probe-fontprobe.log` |
| 5. Candidate A prototype results | `evidence/probe-shape.log`, `evidence/probe-render.log` |
| 6. Same-frame proof | `evidence/40-sameframe.log`, `evidence/35-lease-availability.txt`, `artifacts/F-*.png` |
| 7. Glyph DTO examples | `evidence/20-glyph-dtos.json`, `evidence/21-glyph-dtos.md` |
| 8. Fallback reproducibility + licenses | `evidence/70-font-identity-cmap.txt`, `evidence/font-sha256.txt`, `fonts/LICENSE-*` |
| 9. CPU pixel / RenderScaling | `evidence/30-scaling.log`, `artifacts/S-scale-*.png`, `artifacts/A-*.png`, `artifacts/B-*.png` |
| 10. Candidate B decision | `evidence/60-candidate-b.log` |
| 11. Performance | `evidence/probe-perf.log` |
| 12. Risks/recommendation | this document §12, §0 |
| Spike source (throwaway, outside repo) | `avalonia-textlayout/*.csproj+*.cs`, `sameframe/*`, `candidate-b/*` |
| Fonts (pinned, OFL) | `fonts/` |
| Published Desktop output (size evidence) | `publish-desktop/` |

## 14. Recommendation

Adopt **Candidate A** for PRA-04 implementation design:
- Presentation-owned neutral shaped-run value records exactly like the spike DTO (glyph IDs, clusters, advances, offsets, bidi level, resolved-font identity incl. content hash, metrics/extents);
- Desktop glyph backend draws from that DTO through the existing leased `SKCanvas` (Option B), with logical layout in Presentation and `RenderScaling` applied exactly once in the draw operation (matching current production `MapSceneRenderer` device-boundary math);
- Font strategy: pinned font files registered as `EmbeddedFontCollection`s addressed by `fonts:{key}#{FamilyName}`, per-range `FontFallbacks`, font content fingerprint = SHA-256 of font bytes collected once at font-set load;
- Shaped-run cache keyed by (text, culture, direction, resolved font identities, feature set, engine version) — the no-cache model measured ~18 ms/label + 10 MB/label allocations and is not viable;
- Standardize glyph rasterization on one path so collision measurement and pixels agree.

Technology choice remains subject to design acceptance review; nothing in this spike authorizes implementation.

## 15. Final declarations

- **No production code, package, font, schema or UI change was made.** Repository HEAD before and after: `ca83a5a6cc5d89f948d4b328b39947ee5c7bd3e7`; `git status --short` unchanged (only pre-existing untracked user files). The production restore/build/publish commands were run but wrote only to git-ignored `bin/obj` and the external spike directory.
- **No commit, push, PR or merge was performed** (a read-only `git fetch origin` refreshed remote-tracking refs; no local ref moved).
- **PRA-04 implementation remains unauthorized.**
- **PRA-05 remains blocked and untouched.**

> **P1 PASS — candidate validated; ready for design acceptance review**
