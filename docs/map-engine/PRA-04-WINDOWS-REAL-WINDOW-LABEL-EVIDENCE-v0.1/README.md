# PRA-04 — Real-window label rendering evidence (Windows, 2026-12-27)

This directory records a real desktop-process / real-window visual check of the PRA-04
map labels after the design (#133), P2 contract (#134) and implementation (#135) PRs were
merged to `master` (`54f21533`).

## Environment and build

| Item | Value |
|---|---|
| OS | Windows 11 x64 (local developer machine) |
| Revision | `master` @ `54f21533` (tree identical to verified PR #135 head `b15d1886` for implementation files) |
| App | `WorldView.Desktop.exe`, Debug (`src/WorldView.Desktop/bin/Debug/net11.0/WorldView.Desktop.exe`) |
| Display session | The app was launched and driven on an isolated Windows virtual desktop (Doubao virtual desktop, session 2) through Windows UI Automation; the console session captured the rendered desktop with `Graphics.CopyFromScreen` and cropped to the WorldView window. No pixel was synthesized or edited. |

## Fixture

The populated `.wvproject` package was exported by the existing E2E test hook (the repository
contains no checked-in sample `.wvproject`):

```powershell
$out = Join-Path $env:TEMP "pra04-labels-gui\pra04-labels.wvproject"
$env:WV_I7_GUI_FIXTURE_OUT = $out
dotnet test tests\WorldView.Desktop.Tests\WorldView.Desktop.Tests.csproj -c Debug --no-build `
  --filter "FullyQualifiedName~RealPopulatedMap_ProjectsPublishesRendersMutatesAndCloses" --nologo
```

The exported package has four label sources, each from `canonical_name` on a real Object
Definition:

| Object | `canonical_name` | Geometry | Arc/area anchor (world) |
|---|---|---|---|
| POI | `Spring` | point `(40, 40)` | `(40, 40)` |
| River | `River` | line `(-20,10) → (0,10) → (40,40) → (100,40)` | arc-length midpoint `(36, 37)` |
| Landmass | `Island` | square `(-60,-60)..(-20,-20)` | polygon bounds centre `(-40, -40)` |
| POI (mutation) | `Second spring` | point `(70, 70)` | `(70, 70)` |

## Procedure actually performed in the GUI

1. Launched `WorldView.Desktop.exe`; `StartWindow` ("World View") opened.
2. Chose the exported package via "浏览项目包…" → folder picker → "打开项目".
3. Project workspace opened (`I7 real content`).
4. Clicked "打开地图" → selected `I7 populated map` → "打开". Status bar reported
   `工作区「I7 populated map」… 已打开。场景已发布（快照 v1）。`, `缩放 100%`.
5. Captured the initial window frame (`artifacts/real-window-zoom267-three-labels.png`).
6. Clicked toolbar `−` once (zoomed out by `1 / 1.2`). Toolbar/status readout changed to
   `222%`. Captured the frame (`artifacts/real-window-zoom222-four-labels.png`).
7. Clicked toolbar `+` once (zoomed back in by `1.2`). Readout changed to `267%`. Captured the
   frame (`artifacts/real-window-zoom267-three-labels.png` was taken after this step; its
   geometry matches the initial frame pixel-for-pixel in size).

> Readout note (unrelated to PRA-04, pre-existing): immediately after opening the map the
> toolbar/status readout showed `100%` even though the effective camera zoom was already
> `267%`; the first zoom action refreshed the readout to the actual value (`222%` after `−`,
> `267%` after `+`). The screenshots therefore show `222%` and `267%`; the initial `100%`
> frame is visually identical in geometry scale to the `267%` frame.

## Observed result — PASS (real-window label compositing)

| Frame | Visible labels | Notes |
|---|---|---|
| Initial / after `+` (`267%`, 4 candidates) | `Island`, `Spring`, `Second spring` | Dark label ink rendered over the map geometry in the real window, crisp glyphs (pinned Inter face). `River` is not drawn: its arc-length midpoint `(36, 37)` lies only 5 world units from `Spring` `(40, 40)`; at this scale every Top/Right/Bottom/Left alternative collides with the already-accepted `Spring` label box, so layout drops it. This matches the documented V1 rules (label–label collision only, no placeholder text). |
| After `−` (`222%`, same 4 candidates) | `Island`, `Spring`, `River`, `Second spring` | One zoom-out step shrinks the anchor separation below the collision threshold; viewport layout is recomputed and `River` is placed below `Spring`. The river centreline passes through the `River` text box, consistent with the recorded out-of-scope item that labels do not avoid geometry. |
| After `+` (`267%`) again | `Island`, `Spring`, `Second spring` | `River` disappears again; no stale raster/layout from the `222%` frame remains. Demonstrates live viewport relayout and cached-raster invalidation in the real window. |

This closes the earlier `NOT-VERIFIED` item "real desktop-process / manual visual check" for
PRA-04 label rendering and compositing on Windows. It is a manual physical-GUI verification
record, not a new automated CI test; the automated equivalent remains the headless Avalonia +
Skia E2E (`DesktopRealMapContentEndToEndTests`). Mouse-wheel zoom/pan was not exercised here.

## Evidence files

- `artifacts/real-window-zoom267-three-labels.png` — native-resolution crop of the real
  WorldView window at `267%` (3 labels visible).
- `artifacts/real-window-zoom267-three-labels-2x.png` — 2× upscaled copy for readability.
- `artifacts/real-window-zoom222-four-labels.png` — native-resolution crop at `222%`
  (4 labels visible, `River` present).
- `artifacts/real-window-zoom222-four-labels-2x.png` — 2× upscaled copy for readability.