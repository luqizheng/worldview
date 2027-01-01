#!/usr/bin/env python3
"""Extract a small, deterministic Guangdong demo dataset from Supeset/China-GeoData.

Usage:
    python extract_guangdong.py <China-GeoData repo root> <output json path>

The output uses WorldView's local planar authoring extent (-1000..1000) instead of
geographic longitude/latitude. This is an illustrative demo projection, not a
surveying or navigation-grade coordinate transform.
"""

from __future__ import annotations

import argparse
import json
import math
from pathlib import Path

PROVINCE_ADCODE = 440000
TARGET_SPAN = 1800.0  # leaves 100 units of margin inside the -1000..1000 extent


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("source_repo", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()

    province_path = args.source_repo / "geojson" / "china_province_full.geojson"
    city_path = args.source_repo / "geojson" / "china_province_city_full.geojson"
    province_data = json.loads(province_path.read_text(encoding="utf-8"))
    city_data = json.loads(city_path.read_text(encoding="utf-8"))

    province = next(
        feature
        for feature in province_data["features"]
        if feature["properties"].get("adcode") == PROVINCE_ADCODE
    )
    if province["geometry"]["type"] != "MultiPolygon":
        raise ValueError("Guangdong province feature is expected to be a MultiPolygon")

    raw_rings: list[list[list[float]]] = []
    for polygon in province["geometry"]["coordinates"]:
        if len(polygon) != 1:
            raise ValueError("Unexpected polygon holes in Guangdong feature")
        ring = [list(point[:2]) for point in polygon[0]]
        if len(ring) > 1 and ring[0] == ring[-1]:
            ring.pop()
        if len(ring) < 3:
            raise ValueError("Degenerate Guangdong polygon ring")
        raw_rings.append(ring)

    all_points = [point for ring in raw_rings for point in ring]
    min_lon = min(point[0] for point in all_points)
    max_lon = max(point[0] for point in all_points)
    min_lat = min(point[1] for point in all_points)
    max_lat = max(point[1] for point in all_points)
    center_lon = (min_lon + max_lon) / 2.0
    center_lat = (min_lat + max_lat) / 2.0
    cos_lat = math.cos(math.radians(center_lat))
    projected_span_x = (max_lon - min_lon) * cos_lat
    projected_span_y = max_lat - min_lat
    scale = TARGET_SPAN / max(projected_span_x, projected_span_y)

    def project(lon: float, lat: float) -> list[float]:
        # Screen/world Y grows downward in the desktop viewport, so invert latitude
        # to keep north at the top when the map is displayed.
        x = round((lon - center_lon) * cos_lat * scale, 3)
        y = round(-(lat - center_lat) * scale, 3)
        return [x, y]

    # Largest ring is the mainland outline; the remaining rings are islands/islets.
    main_index = max(range(len(raw_rings)), key=lambda index: len(raw_rings[index]))
    landmasses: list[dict[str, object]] = []
    main_ring = [project(lon, lat) for lon, lat in raw_rings[main_index]]
    landmasses.append(
        {
            "name": "广东省轮廓",
            "landform_class": "other",
            "points": main_ring,
        }
    )
    island_number = 0
    for index, ring in enumerate(raw_rings):
        if index == main_index:
            continue
        island_number += 1
        landmasses.append(
            {
                "name": f"广东岛屿 {island_number:02d}",
                "landform_class": "island",
                "points": [project(lon, lat) for lon, lat in ring],
            }
        )

    points: list[dict[str, object]] = []
    for feature in city_data["features"]:
        props = feature["properties"]
        if props.get("parent", {}).get("adcode") != PROVINCE_ADCODE:
            continue
        lon, lat = props["center"]
        x, y = project(float(lon), float(lat))
        points.append(
            {
                "name": props["name"],
                "adcode": props["adcode"],
                "poi_category": "landmark",
                "x": x,
                "y": y,
            }
        )
    points.sort(key=lambda item: item["adcode"])

    output = {
        "schema": 1,
        "name": "guangdong-demo",
        "display_name": "广东省示意地图",
        "disclaimer": "基于 Supeset/China-GeoData 的 MIT 许可数据提取并投影到本地平面坐标的演示样例；非测绘、导航或权威行政边界用途。",
        "source": {
            "repository": "https://github.com/Supeset/China-GeoData",
            "commit": "5822c4c0a0bdfd73327f9454976c8661bfd6ad9f",
            "license": "MIT",
            "province_file": "geojson/china_province_full.geojson",
            "city_file": "geojson/china_province_city_full.geojson",
            "province_adcode": PROVINCE_ADCODE,
        },
        "projection": {
            "kind": "equirectangular-local-planar",
            "center_lon": round(center_lon, 6),
            "center_lat": round(center_lat, 6),
            "cos_latitude": round(cos_lat, 8),
            "scale_units_per_degree": round(scale, 6),
            "world_extent": [-1000, -1000, 1000, 1000],
            "y_axis": "south-positive",
        },
        "landmasses": landmasses,
        "points": points,
    }

    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(
        json.dumps(output, ensure_ascii=False, indent=2) + "\n",
        encoding="utf-8",
    )
    print(
        f"Wrote {args.output}: {len(landmasses)} landmasses, {len(points)} city points"
    )


if __name__ == "__main__":
    main()
