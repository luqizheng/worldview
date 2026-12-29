# PRA-05 — Real-window runtime smoke evidence (Windows, 2026-12-29)

This directory records a real desktop-process / real-window smoke check after the
PRA-05 Prepared runtime wiring (`50c6e699`) and renderer scratch-path reuse (`4c70e207`)
were pushed to `master`. It closes the Gate 12 real-window smoke evidence requirement
for the runtime rendering change; it is not an independent review or production acceptance.

## Environment and build

| Item | Value |
|---|---|
| OS | Windows 11 x64 (local developer machine) |
| Revision | `master` @ `4c70e207` |
| App | `WorldView.Desktop.exe`, Debug (`src/WorldView.Desktop/bin/Debug/net11.0/WorldView.Desktop.exe`) |
| Runtime wiring | `Program` injects `PreparedViewportRuntimeConfig.BenchmarkCandidate` when the desktop content preparation factory is present: 512×512 grid, span > 4 Large Feature threshold, identity full-detail LOD, 4096-entry / 128 MiB fragment + chunk caches, 75 ms scheduling debounce. Values remain unfrozen candidates. |
| Display | Local Windows desktop session; app driven through Windows UI Automation in the console session and captured with `Graphics.CopyFromScreen` cropped to the WorldView window rectangle. No pixel was synthesized or edited. |

## Fixture

The populated `.wvproject` package was exported with the existing E2E test hook (the repo
contains no checked-in sample `.wvproject`):

```powershell
$out = Join-Path $env:TEMP "pra05-runtime-smoke\pra05-runtime.wvproject"
$env:WV_I7_GUI_FIXTURE_OUT = $out
dotnet test tests\WorldView.Desktop.Tests\WorldView.Desktop.Tests.csproj -c Debug --no-build `
  --filter "FullyQualifiedName~RealPopulatedMap_ProjectsPublishesRendersMutatesAndCloses" --nologo
```

The package opens the real `I7 real content` project and `I7 populated map` with four
label/geometry sources (`Island`, `River`, `Spring`, `Second spring`).

## Procedure actually performed in the GUI

1. Launched `WorldView.Desktop.exe`; `StartWindow` ("World View") opened.
2. Selected the recent exported `pra05-runtime.wvproject` entry and chose `打开所选项目`.
3. Project workspace (`World View — 项目工作区`, title `I7 real content`, page `Map Editor`) opened.
4. Chose `打开地图` → `I7 populated map` → `打开`. Status bar reported
   `工作区「I7 populated map」… 已打开。场景已发布（快照 v1）。`, toolbar/status zoom readout `269%`.
5. Captured the initial real-window frame: `artifacts/real-window-zoom267-runtime.png`.
6. Clicked the toolbar `−` button once; toolbar/status zoom readout changed to `224%`.
7. Captured the zoomed-out real-window frame: `artifacts/real-window-zoomout-runtime.png`.

## Observed result — PASS (real-window smoke)

- Source scene published first (`场景已发布（快照 v1）`); window rendered the island polygon,
  river polyline, two point markers and four labels (`Island`, `River`, `Spring`,
  `Second spring`) through the Prepared runtime path.
- Zooming out from `269%` to `224%` updated both toolbar and status readouts, repositioned the
  geometry and labels synchronously, and left no blank frame, stale geometry or exception.
- Earlier smoke run on the same build (`79d61fae` + runtime wiring before `4c70e207`) also
  verified `267% → 222% → 267%` redraw on the virtual desktop; this directory stores the
  captured screenshots from the subsequent console-session run at `269% → 224%`.

> Label layout note: current PRA-04 rules place all four labels at this machine's window size
> (`1568×1047`, readouts `269%`/`224%`). PRA-04 README recorded three labels at `267%` in a
> smaller `575×407` window where `River` collided with `Spring`; label placement depends on
> viewport/DPI metrics and was not changed by PRA-05. This smoke only checks PRA-05 runtime
> rendering/camera redraw, not a change to PRA-04 label semantics.

## Evidence files

- `artifacts/real-window-zoom267-runtime.png` — native-resolution real-window crop at the
  initial `269%` fit (filename retains the original `267` label; actual captured readout `269%`).
- `artifacts/real-window-zoomout-runtime.png` — native-resolution real-window crop after one
  toolbar `−` step at `224%`.

Windows-only limitation: this is a local Windows desktop manual/UI-Automation smoke record, not
CI; macOS remains waived per the existing PRA-02/PRA-05 product decision.