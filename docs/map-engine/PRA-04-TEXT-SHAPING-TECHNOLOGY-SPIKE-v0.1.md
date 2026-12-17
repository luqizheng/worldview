# PRA-04 — Text Shaping Technology Spike V0.1

- Date: 2026-12-17
- Status: **PRELIMINARY SOURCE-BASED SPIKE — NOT VALIDATED ON WINDOWS; P1 OPEN**
- Scope: repository/package/API inspection and official package/documentation evidence only.
- Explicit limitation: no restore, compile, runtime rendering, font enumeration, native-load, or golden-glyph test was executed in this spike.

## 1. Executive result

**First candidate for the executable spike: Avalonia TextLayout + Avalonia GlyphRun rendering through the existing Avalonia/Skia host.**

Do not add `SkiaSharp.HarfBuzz` yet. Avalonia's Skia backend already uses a HarfBuzz-backed text stack, and Avalonia exposes a higher-level `TextLayout` API plus a `DrawingContext.DrawGlyphRun` operation. This path may provide shaping, font fallback and glyph rendering without introducing a second independently versioned Skia/HarfBuzz stack.

This is only a candidate, not a technology decision. The existing map renderer draws through a leased raw `SKCanvas` inside `MapDrawOperation`, so the key unresolved question is whether Avalonia-shaped glyph runs can be extracted as stable metrics/data and then rendered in the same map draw operation (or in a deterministic overlay) without losing the existing frame/camera/DPI contract.

## 2. Repository baseline

- Desktop targets `net11.0` through `Directory.Build.props`.
- Desktop directly references `Avalonia`, `Avalonia.Desktop`, `Avalonia.Themes.Fluent` and `Avalonia.Fonts.Inter`, all at `12.1.6`; it does not directly reference `SkiaSharp`, `HarfBuzzSharp` or `SkiaSharp.HarfBuzz`.
- No `packages.lock.json` or central package-version file is present in the inspected repository tree. The exact resolved package/native graph therefore cannot be asserted from source files alone.
- `MapViewportControl.Render` captures one immutable `ViewportFrameInput` and adds one `MapDrawOperation` to Avalonia's `DrawingContext`.
- `MapDrawOperation.Render` leases `ISkiaSharpApiLeaseFeature` and invokes the production renderer on the leased `SKCanvas`. This raw-canvas integration is the critical shaping/rendering seam.
- `WorldView.Presentation` must remain free of Avalonia and Skia references.

## 3. Candidate A — Avalonia TextLayout / GlyphRun

Public API evidence:
- Avalonia documents `TextLayout` for more advanced text layout than `FormattedText`, and `DrawingContext.DrawGlyphRun` for drawing pre-shaped glyph runs: https://docs.avaloniaui.net/docs/graphics-animation/custom-rendering
- Avalonia's Skia backend implements `DrawGlyphRun` by obtaining a Skia text blob from the glyph run and drawing it to its Skia canvas: https://github.com/AvaloniaUI/Avalonia/blob/main/src/Skia/Avalonia.Skia/DrawingContextImpl.cs
- Avalonia 12.1.6's `Avalonia.Skia` NuGet metadata declares minimum dependencies `HarfBuzzSharp >= 8.3.1.3` and `SkiaSharp >= 3.119.4` for its listed .NET targets: https://www.nuget.org/packages/Avalonia.Skia/12.1.6
- Avalonia's documented text APIs do not, by themselves, prove the exact paragraph bidi, fallback selection, glyph-cluster and font-face identity behavior required by this product. Those require executable fixtures.

Advantages:
- Uses the text stack already aligned with the current Avalonia version.
- Potentially shares the same Skia backend and avoids independently mixing Skia/HarfBuzz major versions.
- Provides a high-level text-layout API rather than implementing paragraph layout from raw HarfBuzz buffers.

Risks/open proof:
- Can `TextLayout` expose every required glyph ID, source cluster, advance, offset, direction, resolved font face identity/version and extents without retaining Avalonia objects in Presentation?
- Can the chosen fallback font face be pinned deterministically, including embedded font assets and per-run fallback?
- Can glyph output be emitted on the existing leased `SKCanvas` without introducing a second rendering path with different clipping, scaling or ordering?
- Does the API expose sufficient bidi/run segmentation control for Arabic mixed with Latin/digits?
- How are text layout and glyph runs invalidated/disposed across font and source changes?

## 4. Candidate B — direct SkiaSharp.HarfBuzz

Public package evidence:
- `SkiaSharp.HarfBuzz` adds HarfBuzz shaping support to SkiaSharp: https://www.nuget.org/packages/SkiaSharp.HarfBuzz/
- The current NuGet page for `SkiaSharp.HarfBuzz 4.151.1` declares `HarfBuzzSharp >= 14.2.1.1` and `SkiaSharp >= 4.151.1`.
- This is not aligned with the minimum dependency line shown by Avalonia.Skia 12.1.6 (`HarfBuzzSharp 8.3.1.3`, `SkiaSharp 3.119.4`). Adding the latest 4.x package would risk forcing a second major-version stack or a dependency upgrade that Avalonia 12.1.6 has not been proven against.
- HarfBuzz shapes a single directional line/run; it does **not** perform paragraph bidirectional resolution. An explicit Unicode bidi algorithm and script/run segmentation are still required: https://harfbuzz.github.io/what-harfbuzz-doesnt-do.html

Advantages:
- Natural fit for the existing raw `SKCanvas` rendering operation.
- Gives direct control over shaped glyph buffers and Skia text-blob rendering.

Risks/open proof:
- Must find and prove an exact SkiaSharp.HarfBuzz/HarfBuzzSharp/SkiaSharp version set compatible with Avalonia 12.1.6; do not infer compatibility from a newer package.
- Requires an explicit paragraph bidi implementation and script/language segmentation.
- Requires explicit font matching/fallback, glyph-to-font run partitioning and deterministic font file/version pinning.
- Requires Windows native asset and redistribution verification.

## 5. Preliminary comparison

| Criterion | Avalonia TextLayout/GlyphRun | Direct SkiaSharp.HarfBuzz |
|---|---|---|
| Existing dependency alignment | Promising; same Avalonia 12.1.6 stack | Unproven; latest 4.x package has a different Skia/HarfBuzz major line |
| Shaping API | High-level TextLayout | Direct shaping buffer/API |
| Paragraph bidi | Must prove Avalonia behavior | Must supply separately |
| Font fallback | Avalonia font manager path; deterministic pinning must be proven | Must implement resolver/fallback policy |
| Existing raw SKCanvas integration | Unproven extraction/bridge or overlay | Natural rendering surface |
| Renderer-neutral Presentation output | Must extract neutral immutable glyph DTOs | Can define neutral DTOs directly |
| Native packaging | Avalonia's existing graph, exact resolved Windows assets still need proof | Explicit exact native asset graph required |
| Current recommendation | **Prototype first** | Keep as fallback if Avalonia extraction/control is insufficient |

## 6. Required Windows executable spike

The P1 gate remains open until the following is run on the actual Windows V1 environment:

1. Run `dotnet restore` and capture `project.assets.json` / `dotnet list package --include-transitive` for the exact solution HEAD. Record exact Avalonia, Avalonia.Skia, SkiaSharp, HarfBuzzSharp and all Windows native asset versions.
2. Build two tiny isolated prototypes against that exact graph:
   - Avalonia `TextLayout` → enumerate text lines/runs/glyph metrics → immutable neutral DTO → render through the existing leased `SKCanvas` or a proven same-frame Avalonia glyph overlay.
   - Direct `SkiaSharp.HarfBuzz` with a compatible version set, explicit bidi and font resolver.
3. Golden corpus: Simplified Chinese, Latin diacritics, Arabic + Latin + digits in one label, combining marks, ligatures, punctuation and a forced fallback boundary. Capture glyph IDs, clusters, advances, offsets, run direction, resolved font identity and extents.
4. Verify deterministic font fallback with bundled/pinned font files; do not rely on unspecified OS fallback. Record each font's license and redistribution terms.
5. Verify exact pixel output on CPU and compare the label output at RenderScaling 1.0 / 1.25 / 1.5 / 2.0 while asserting logical layout invariance.
6. Verify native library loading and packaged output on Windows x64. Record output size and all transitive native files.
7. Benchmark cold/warm shaping and representative label batches. Record allocation and retained-memory behavior.
8. Select a path only if all acceptance checks pass. Otherwise revise the contract; do not silently downgrade to per-character `DrawText`.

## 7. Gate disposition

- P0 semantic source authority: **RESOLVED** — current Object Definition `canonical_name`.
- P1 technology choice: **OPEN** — Avalonia TextLayout/GlyphRun is the preferred first prototype, not yet proven.
- Exact package graph: **OPEN** — repository does not commit a lock file and no Windows restore output was captured.
- Bidi, fallback, glyph metrics, same-canvas rendering, native packaging, licensing, pixel oracle and performance: **NOT YET VALIDATED**.
- No production package, font, source, test or UI changes are authorized by this preliminary report.
