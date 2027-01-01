# Local debugging fixtures

This directory contains prebuilt `.wvproject` packages for manually exercising
the WorldView desktop product shell, map editor, and renderer without
regenerating data first. They are convenience fixtures for local debugging and
GUI smoke work; automated tests keep using deterministic in-test builders and
do not depend on these binary packages.

| Package | Objects | Purpose |
| --- | --- | --- |
| `wvproject/guangdong-demo.wvproject` | 44 (23 landmass + 21 point) | Guangdong demo map derived from `Supeset/China-GeoData` (MIT). See `examples/guangdong/README.md`. |
| `wvproject/pra05-authored-dense-city.wvproject` | 1,200 (1,017 landmass + 123 river + 60 point) | Authored dense-city PRA-05 fixture for editor and renderer smoke testing. |

## Opening a fixture

1. Build and start `WorldView.Desktop`.
2. On the start window, choose **Browse package… / 浏览项目包…** and select one
   of the `.wvproject` directories above.
3. Open the project, then open its map from **Map Editor / 打开地图**.

The packages are checked-in binary artifacts. Opening a map does not change the
map content, but the desktop app may still touch `project.sqlite` metadata on
open; if the working tree becomes dirty, restore the package with
`git checkout -- fixtures/wvproject/...` or work on a scratch copy. If you want
to edit and save while debugging, copy the package to a scratch directory first
so the repository stays clean.

## Provenance and regeneration

- `guangdong-demo.wvproject` is materialized from
  `examples/guangdong/guangdong-demo.json` by
  `GuangdongExamplePackageFixtureTests`; pass `WV_GUANGDONG_EXAMPLE_OUT` to
  write a fresh copy (the test refuses to overwrite an existing target).
- `pra05-authored-dense-city.wvproject` is materialized by
  `Pra05AuthoredPackageFixtureTests`; pass `WV_PRA05_AUTHORED_FIXTURE_OUT` to
  write a fresh copy (the test refuses to overwrite an existing target).
- The `China-GeoData` source clone is intentionally not committed here: it is
  a third-party Git checkout (about 13 MB including `.git`) used only as input
  to `examples/guangdong/extract_guangdong.py`. Fetch it with the commands in
  `examples/guangdong/README.md` when regenerating the derived JSON.
