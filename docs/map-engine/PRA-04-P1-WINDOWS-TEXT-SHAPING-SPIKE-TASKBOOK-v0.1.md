# PRA-04 P1 — Windows Text Shaping Technology Spike Taskbook V0.1

- Date: 2026-12-17
- Work mode: **single maintainer, one Windows machine, sequential execution**
- Target: Windows 11 x64, .NET SDK 11.0.100+ / `net11.0`, repository baseline `dd958a1979887854a981c62e468e606fe49d104d`
- Status: **READY FOR LOCAL CODEX EXECUTION — RESEARCH/SPIKE ONLY; NOT PRODUCTION IMPLEMENTATION**
- Prerequisite: review `plan.md` first. It is the project execution authority.
- Related docs:
  - `PRA-04-TEXT-SHAPING-SOURCE-AUDIT-v0.1.md`
  - `PRA-04-TEXT-SHAPING-LABEL-LAYOUT-CONTRACT-v0.1.md`
  - `PRA-04-TEXT-SHAPING-TECHNOLOGY-SPIKE-v0.1.md`
  - `PRA-04-IMPLEMENTATION-BOUNDARY-v0.1.md`

## 1. Objective

Produce executable Windows evidence to decide whether the existing Avalonia 12.1.6 text stack can satisfy PRA-04 without introducing an incompatible second Skia/HarfBuzz dependency line.

The preferred first candidate is:

**Avalonia `TextLayout` → Avalonia `GlyphRun` / neutral immutable glyph DTO → same-frame rendering via Avalonia glyph drawing or the existing Desktop viewport draw pipeline.**

This is a candidate to prove, not an approved technology choice. Direct `SkiaSharp.HarfBuzz` is a fallback experiment only if an exact package set can be resolved without destabilizing Avalonia 12.1.6.

The spike must answer:
1. What exact managed and native text-related packages are resolved on Windows today?
2. Can Avalonia produce correct shaped glyph runs for the required scripts and expose enough data to create renderer-neutral immutable shaped-run records?
3. Can those glyphs be drawn in the same frame and coordinate/DPI contract as the map?
4. Can font fallback be pinned and reproduced without relying on unspecified OS fallback?
5. Are native packaging, licensing, payload size and performance acceptable?

## 2. Hard scope boundary

### Allowed
- Read `plan.md`, inspect source and current package graph.
- Run restore/build/test commands without changing tracked source.
- Create temporary spike code/projects **outside the repository working tree**, e.g. under `$env:TEMP\worldview-pra04-spike\`.
- Download package contents through normal NuGet restore.
- Generate local logs, glyph dumps, PNGs and benchmark output under the temporary spike directory.
- Produce a Markdown evidence report in the temporary directory for later review.

### Forbidden
- Do not edit any tracked repository file, including `.csproj`, `.props`, `.targets`, `Directory.Packages.props`, `global.json`, tests, fonts, source, docs or `plan.md`.
- Do not add, upgrade, pin or remove any production package reference.
- Do not add font assets or native binaries to the repository.
- Do not implement the production Presentation label model, source projection, label fingerprint, cache, layout engine or renderer pass.
- Do not start PRA-05.
- Do not commit, push, create/update a PR, merge, or change Git branches.
- Do not treat this taskbook as authorization to implement PRA-04.
- Do not rely on OS implicit font fallback as proof of deterministic fallback.
- Do not replace shaping with per-character `DrawText`, UTF-16 length estimates, or guessed glyph widths.

If a useful experiment appears to require modifying a tracked file, stop and report the exact blocker. Do not make the change.

## 3. Baseline capture

From repository root in PowerShell:

```powershell
git status --short
git rev-parse HEAD
dotnet --info
dotnet --list-sdks
```

Confirm the checked-out HEAD and working tree state in the report. Do not reset, checkout, stash, clean or otherwise alter user work.

Capture the current solution dependency graph:

```powershell
dotnet restore .\WorldView\WorldView.sln
dotnet list .\WorldView\src\WorldView.Desktop\WorldView.Desktop.csproj package --include-transitive
```

Preserve:
- full `dotnet --info`;
- restore output and exit code;
- direct/transitive package list;
- `WorldView\src\WorldView.Desktop\obj\project.assets.json`;
- all resolved versions of `Avalonia`, `Avalonia.Desktop`, `Avalonia.Skia`, `SkiaSharp`, `HarfBuzzSharp`, `SkiaSharp.HarfBuzz`, `HarfBuzzSharp.NativeAssets.*`, `SkiaSharp.NativeAssets.*` and related font packages;
- runtime identifiers and native assets selected for Windows x64.

Do not infer the resolved graph from minimum NuGet dependency declarations. The restore output is the authority. If restore fails, preserve the error and stop package experiments until the cause is understood.

Run a read-only build baseline if restore succeeds:

```powershell
dotnet build .\WorldView\WorldView.sln -c Debug --no-restore
dotnet build .\WorldView\WorldView.sln -c Release --no-restore
```

Do not run a broad test suite unless required to diagnose a baseline failure. Record exact commands, exit codes and duration.

## 4. Inspect Avalonia API surface before coding

Use the resolved 12.1.6 assemblies and XML documentation from the local NuGet cache. Inspect:
- `Avalonia.Media.TextFormatting.TextLayout` construction and text-line/run access;
- `GlyphRun` accessors for glyph indices, advances, glyph offsets, character-cluster mapping, bidi level/direction and typeface/font identity;
- text shaping options (culture, flow direction, text wrapping, font features);
- `DrawingContext.DrawGlyphRun` and the Skia backend implementation;
- font manager and fallback APIs, including how a specific font file/typeface can be selected;
- disposal/ownership requirements of text layouts, glyph runs and font resources.

Use XML docs, reflection or a minimal compile probe. Do not assume property names or API behavior from a different Avalonia version.

Create an API capability table:
- available and public;
- available but internal;
- unavailable;
- unclear / requires runtime proof.

A core requirement fails if the API cannot expose glyph IDs, source cluster mapping, advances, offsets, run direction/script information, resolved font identity or conservative extents needed by the neutral DTO. Clearly distinguish API absence from an experiment not yet implemented.

## 5. Prototype A — Avalonia TextLayout and GlyphRun

Create a throwaway project under `$env:TEMP\worldview-pra04-spike\avalonia-textlayout\`. It must not be added to the solution or repository.

Reference the exact package versions resolved by the baseline. Do not float versions and do not silently upgrade Avalonia.

Implement a small probe that:
1. Creates text layouts for every corpus entry in §7.
2. Enumerates lines and glyph runs using public APIs.
3. Extracts a neutral immutable DTO containing, at minimum:
   - exact source text;
   - glyph IDs;
   - source cluster mapping;
   - advances;
   - glyph offsets;
   - run direction / bidi level;
   - script and language when available (otherwise record the explicit upstream segmentation input);
   - resolved typeface/font identity and version/file hash;
   - ascender, descender, bearings and conservative run extents;
   - shaping options and engine/package versions.
4. Verifies that no Avalonia or Skia object is stored in the DTO.
5. Emits machine-readable JSON plus a human-readable diagnostic report.
6. Draws the shaped result using the Avalonia glyph drawing path in a deterministic test surface.

If the public API cannot expose a required field, record that gap. Do not use reflection hacks in a proposed production design; reflection may be used only to diagnose the spike.

## 6. Same-frame viewport rendering proof

Inspect the actual production path:
- `MapViewportControl.Render` captures `ViewportFrameInput`;
- `MapDrawOperation.Render` leases the Skia canvas and calls the map renderer;
- the map renderer currently draws geometry on that leased `SKCanvas`.

Prove one of the following in a disposable host:
- **Option A:** a glyph drawing operation is appended in the same Avalonia frame after the map draw operation, with the exact same captured frame, logical-pixel coordinates, clipping and RenderScaling boundary; or
- **Option B:** the shaped glyph run can be rendered to the existing leased `SKCanvas` without depending on internal Avalonia APIs or duplicating incompatible Skia/HarfBuzz binaries.

The proof must demonstrate:
- text anchor maps to the expected logical-pixel coordinate;
- RenderScaling is applied exactly once at the Desktop/device boundary;
- map geometry and labels share the same camera transform and captured viewport generation;
- resize, pan and zoom do not show one-frame stale labels;
- clipping and z-order are deterministic;
- no per-label Avalonia Control/Visual is created.

A separate demo window that does not prove integration with the map frame is insufficient. If neither option can be proven safely, report a blocker and recommend revising the integration contract; do not force a solution.

## 7. Required text corpus

Use fixed literal strings and record their Unicode code points. Keep test cases separate so failures are attributable.

| ID | Text | Required evidence |
|---|---|---|
| ZH-01 | `黄河` | Simplified Chinese glyph coverage, glyph IDs, advances and pixel output |
| ZH-02 | `长安城` | CJK multi-glyph spacing and conservative bounds |
| LA-01 | `São Tomé` | Latin diacritics and correct source clusters |
| LA-02 | `office affinity` | Ligature behavior where the selected font/features support it |
| AR-01 | `مرحبا بالعالم` | Arabic contextual shaping and run direction |
| MIX-01 | `مدينة Cairo 2026` | Arabic + Latin + digits, paragraph bidi order and visual output |
| CM-01 | `école` | Combining mark attachment and cluster mapping |
| PU-01 | `River — North (12)` | punctuation, em dash and digits |
| FB-01 | one string containing a character deliberately absent from the primary test font | deterministic fallback run split, selected fallback font identity and pixel output |

Do not assert that a particular ligature must form unless the chosen font and feature settings define it. Record the actual feature settings and expected behavior. For FB-01, first inspect the primary font's cmap; choose and document a code point genuinely absent from it. Do not guess.

## 8. Deterministic font fallback proof

- Inventory the font files available from the existing package graph and the candidate fonts that can be legally redistributed.
- Identify font family, version, file SHA-256, license, redistribution terms and package source.
- Prefer explicitly loaded/pinned font files for the spike. Do not rely on machine-installed fonts as the deterministic acceptance fixture.
- Force at least one fallback boundary and record the resolved typeface for each shaped run.
- Verify that the same input on the same pinned font set yields identical glyph IDs, clusters, advances and offsets across repeated runs.
- If the existing Inter package does not cover CJK/Arabic, do not silently accept platform fallback. Record the missing coverage and identify candidate fonts with their licenses; do not add them to the repository.

## 9. Candidate B — direct SkiaSharp.HarfBuzz (conditional)

Only attempt this if Candidate A cannot expose the required data or cannot render within the same frame.

Before coding:
1. Use NuGet metadata and the baseline assets graph to identify an exact `SkiaSharp.HarfBuzz` + `HarfBuzzSharp` + `SkiaSharp` set compatible with the current Avalonia.Skia 12.1.6 graph.
2. Do not select latest versions by default.
3. Prove there is one coherent Skia/HarfBuzz major-version graph and no assembly/native binding conflict.
4. Identify a paragraph bidi implementation (HarfBuzz alone is not bidi).
5. Identify explicit script/language segmentation and deterministic font fallback.

If a compatible set cannot be resolved without upgrading Avalonia or destabilizing the existing dependency graph, mark Candidate B **REJECTED FOR CURRENT BASELINE**. Do not modify production package references to make the experiment work.

## 10. Pixel, DPI and determinism acceptance

For each corpus case:
- render to a CPU-backed raster surface;
- save the PNG and a stable hash;
- capture glyph-run JSON;
- repeat the same render at least three times and compare glyph DTO and pixel hashes;
- compare logical placement at RenderScaling 1.0, 1.25, 1.5 and 2.0;
- verify that logical layout bounds remain invariant when only RenderScaling changes (unless the documented pixel-snap policy explicitly says otherwise);
- verify device output dimensions and that scaling is applied exactly once;
- record clipping, bearings, descenders, combining mark extents and halo/padding behavior where relevant.

Pixel hash equality across different operating systems is not required by this Windows-only spike. Within the same pinned Windows environment and font/package set, repeated output must be deterministic.

## 11. Packaging, licensing and size

Record:
- exact managed package graph and licenses;
- all native runtime assets copied to the output;
- Windows x64 load test and publish output;
- total added output size relative to the existing Desktop output;
- font file sizes and license/redistribution notices;
- whether any dependency introduces a new native DLL, platform restriction or maintenance burden.

Do not publish or redistribute a font unless its license explicitly permits the intended use. Do not commit license-incompatible assets.

## 12. Performance probe

Use a repeatable local harness, not a stopwatch around a single call.

Measure separately:
- cold shaping (first use / font initialization);
- warm shaping;
- 100, 1,000 and 5,000 labels across the corpus mix;
- neutral DTO extraction cost;
- layout-independent shaping cache candidate size;
- glyph rendering cost;
- allocations and retained memory after repeated runs.

Report environment, iterations, median and p95 where sample count supports it. Do not invent a pass threshold from one machine. Report raw measurements and identify whether costs are dominated by shaping, extraction, rasterization or font initialization.

## 13. Required deliverables

Produce `PRA-04-P1-WINDOWS-SPIKE-RESULT-v0.1.md` in the temporary spike directory, with:
1. exact repository HEAD and clean/dirty status before and after;
2. Windows/SDK/runtime information;
3. exact resolved dependency graph and native assets;
4. API capability table;
5. Candidate A prototype results;
6. same-frame viewport integration proof or explicit blocker;
7. glyph DTO examples for all corpus cases;
8. font fallback reproducibility and license inventory;
9. CPU pixel/RenderScaling evidence;
10. Candidate B compatibility decision (tested or explicitly skipped/rejected);
11. performance measurements;
12. risks, unresolved questions and recommendation.

Also preserve all source code, logs, JSON dumps and PNGs under the temporary spike directory. The result report must link to exact local artifact paths.

## 14. Acceptance decision

P1 is **PASS** only if all of the following are demonstrated:
- exact Windows dependency graph is captured;
- all required scripts and clusters shape correctly;
- neutral DTO contains sufficient stable glyph/run data without Avalonia/Skia references;
- paragraph bidi and mixed Arabic/Latin/digits render correctly;
- deterministic pinned-font fallback passes;
- same-frame map viewport rendering is proven with correct logical/device scaling;
- CPU pixel and repeatability fixtures pass;
- native packaging and licenses are acceptable;
- performance and memory evidence is recorded with no unacceptable blocker.

Otherwise P1 is **PARTIAL** or **FAIL**, with a specific blocker and a recommended contract/technology adjustment. Never mark P1 PASS merely because the demo renders text.

## 15. Final report format

End the report with exactly one disposition:

- `P1 PASS — candidate validated; ready for design acceptance review`
- `P1 PARTIAL — evidence collected; listed blockers remain`
- `P1 FAIL — current candidate rejected; redesign required`

Then explicitly state:
- no production code/package/font/schema/UI change was made;
- no commit/push/PR/merge was performed;
- PRA-04 implementation remains unauthorized;
- PRA-05 remains blocked and untouched.

## 16. Execution prompt for local Codex

You are executing **PRA-04 P1 Windows Text Shaping Technology Spike V0.1** for the World View repository.

First read repository-root `plan.md`, then this taskbook. Follow every scope boundary and acceptance rule. Work sequentially on this one Windows machine. Inspect the actual checked-out repository and package graph; do not assume the commit or dependency versions. Perform the disposable experiments only outside the repository working tree. Do not edit tracked files, production projects, tests, dependencies, fonts, docs or Git state. Do not commit, push, create/update PRs, merge, or start PRA-04/PRA-05 implementation.

Your output is the complete `PRA-04-P1-WINDOWS-SPIKE-RESULT-v0.1.md` plus supporting local artifacts. If a required proof cannot be made without violating the scope boundary, stop that subtask, record the exact blocker and continue only with independent safe evidence. Do not claim a pass without satisfying every criterion in §14.
