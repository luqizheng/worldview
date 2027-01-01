# Guangdong demo example

`guangdong-demo.json` is a derived demo dataset for opening a realistic-sized
regional map in WorldView's product shell and map editor.

## What is included

- **Mainland outline**: `广东省轮廓` — one landmass polygon from the Guangdong
  province feature in `china_province_full.geojson`.
- **Islands / islets**: 22 additional landmass polygons from the same
  `MultiPolygon` feature, named `广东岛屿 01`–`22`.
- **Prefecture-level city centers**: 21 point objects named after the
  prefecture-level cities whose `parent.adcode == 440000` in
  `china_province_city_full.geojson`.
- No rivers are included because the upstream repository does not provide a
  river layer.

Total: 23 landmass objects + 21 point objects = 44 objects.

## Data source and license

- Repository: <https://github.com/Supeset/China-GeoData>
- Commit: `5822c4c0a0bdfd73327f9454976c8661bfd6ad9f`
- License: MIT (`THIRD_PARTY_LICENSE-China-GeoData.txt`)
- Files used:
  - `geojson/china_province_full.geojson` (`广东省`, `adcode = 440000`)
  - `geojson/china_province_city_full.geojson` (`parent.adcode = 440000`)

The repository defines its data as a China GIS dataset. This example is a
local demo only and is **not** a surveying, navigation or authoritative
administrative-boundary product.

## Projection and coordinate notes

WorldView's current map authoring model uses local planar coordinates with a
default editable extent of `-1000..1000`; it is not a geographic CRS pipeline.
`extract_guangdong.py` therefore applies an illustrative equirectangular
projection:

- center: longitude/latitude midpoint of the Guangdong feature bounds;
- horizontal scale compensated by `cos(center_latitude)`;
- fit to a 1,800-unit span inside the extent, leaving 100 units of margin;
- Y axis is inverted so north appears at the top in the desktop viewport.

The transformed coordinates are round-tripped to 3 decimal places in the JSON
and are quantized again by `MapEditingUseCase` when the `.wvproject` package is
materialized.

## Regenerating the derived data

```powershell
git clone --depth 1 https://github.com/Supeset/China-GeoData.git C:\projects\worldview-fixtures\third-party\China-GeoData
python examples\guangdong\extract_guangdong.py C:\projects\worldview-fixtures\third-party\China-GeoData examples\guangdong\guangdong-demo.json
```

## Materializing and opening the `.wvproject` example

The `GuangdongExamplePackageFixture` test helper materializes the JSON through
the same Core Domain authoring path as the editor. A ready-to-open copy is also
committed at `fixtures/wvproject/guangdong-demo.wvproject` for manual debugging.

To write a persistent local example package, run from `WorldView`:

```powershell
$env:WV_GUANGDONG_EXAMPLE_OUT = 'C:\projects\worldview-fixtures\guangdong-demo.wvproject'
dotnet test tests\WorldView.Desktop.Tests\WorldView.Desktop.Tests.csproj --configuration Debug --filter-class "*GuangdongExamplePackageFixtureTests*"
```

Then use `WorldView.Desktop` → `StartWindow` → `浏览项目包…` and choose either
the checked-in `fixtures/wvproject/guangdong-demo.wvproject` directory or the
generated `.wvproject` directory.
