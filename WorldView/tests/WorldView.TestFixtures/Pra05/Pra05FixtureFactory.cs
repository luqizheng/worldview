using System.Globalization;
using WorldView.Application.Abstractions;
using WorldView.Domain.Time;
using WorldView.Presentation.Identity;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Text;

namespace WorldView.TestFixtures.Pra05;

/// <summary>
/// Deterministic PRA-05 fixture builders. Builders produce immutable SceneSnapshot instances (and
/// optional raster stand-in descriptors) for future benchmark harnesses. They do not implement or
/// call any Render Chunk, fragment, LOD policy, cache or raster-presentation production code.
/// </summary>
public static class Pra05FixtureFactory
{
    private const double TwoPi = Math.PI * 2.0;
    private static readonly Guid FixtureProjectId = new("05050000-0000-0000-0000-000000000001");

    private static readonly string[] MultilingualCorpus =
    {
        "Spring",
        "北京",
        "القاهرة",
        "北京 Riyadh القاهرة hello",
        "Mississippi River Basin",
        "Second spring",
        "Island",
        "北",
        "الرياض",
        "Coastal Lowlands",
        "Shanghai",
        "上海",
        "杭州",
        "الخرطوم",
        "Mediterranean Coast",
        "长江下游",
        "香港岛",
        "Sahara",
        "Alexandria",
        "مصر",
        "Nile Delta",
        "Gobi Desert",
        "Riyadh",
        "甘肃走廊",
        "Tigris",
        "Euphrates",
    };

    public static Pra05BuiltFixture BuildById(string fixtureId)
        => Build(Pra05FixtureCatalog.Find(fixtureId));

    public static Pra05BuiltFixture Build(Pra05FixtureDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (definition.Kind == Pra05FixtureKind.AuthoredPackageRecipe)
        {
            throw new NotSupportedException(
                $"Fixture '{definition.Id}' is an authored .wvproject recipe; materialization requires the PRA-05 authored-package harness. "
                + "This library only defines the deterministic recipe and expected projection counts.");
        }

        return definition.Scenario switch
        {
            Pra05FixtureScenario.CountSweep => BuildMixed(definition, rasterStandIn: null),
            Pra05FixtureScenario.DenseUrban => BuildDenseUrban(definition),
            Pra05FixtureScenario.LongCorridors => BuildLongCorridors(definition),
            Pra05FixtureScenario.LargePolygonsSparse => BuildLargePolygonsSparse(definition),
            Pra05FixtureScenario.MultilingualLabels => BuildMultilingualLabels(definition),
            Pra05FixtureScenario.MixedVectorRaster => BuildMixed(
                definition,
                Pra05RasterStandInFactory.Create(definition.Seed, definition.Extent)),
            _ => throw new NotSupportedException($"Unsupported synthetic fixture scenario {definition.Scenario}."),
        };
    }

    private static Pra05BuiltFixture BuildMixed(Pra05FixtureDefinition definition, Pra05RasterStandInDefinition? rasterStandIn)
    {
        var seed = definition.Seed;
        var extent = definition.Extent;
        var rng = new Pra05DeterministicRng((ulong)seed);
        var items = new SceneItem[definition.ObjectCount];
        var labels = new LabelSink(definition.ObjectCount);
        var clusters = new (double X, double Y)[16];
        for (var cluster = 0; cluster < clusters.Length; cluster++)
        {
            var column = cluster % 4;
            var row = cluster / 4;
            clusters[cluster] = (
                extent.MinX + extent.Width * (0.125 + 0.25 * column),
                extent.MinY + extent.Height * (0.125 + 0.25 * row));
        }

        var pointOrdinal = 0;
        for (var i = 0; i < items.Length; i++)
        {
            var slot = i % 20;
            var zoneRoll = rng.NextInt(0, 100);
            if (slot < 12)
            {
                var (x, y) = SamplePoint(ref rng, extent, clusters, zoneRoll);
                var source = NewSource(definition, i, "point_of_interest", out var objectId);
                items[i] = new ScenePointItem(source, new ScenePoint(x, y), BuiltinNeutralSceneStyles.PoiPoint);
                if (pointOrdinal < definition.Composition.LabelCount)
                {
                    labels.Add(
                        objectId,
                        LabelText(pointOrdinal, seed),
                        x,
                        y,
                        PriorityFor(pointOrdinal),
                        pointOrdinal % 4);
                }
                pointOrdinal++;
            }
            else if (slot < 17)
            {
                var vertices = BuildLineVertices(ref rng, extent, clusters, zoneRoll, i);
                var source = new SceneItemSource(
                    Pra05DeterministicIds.MapId(seed),
                    Pra05DeterministicIds.ObjectId(seed, i),
                    Pra05DeterministicIds.ComponentId(seed, i),
                    Pra05DeterministicIds.RevisionId(seed),
                    "river");
                items[i] = new SceneLineItem(
                    source,
                    new[] { new ScenePolyline(vertices) },
                    BuiltinNeutralSceneStyles.RiverLine);
            }
            else
            {
                var polygon = BuildPolygon(ref rng, extent, clusters, zoneRoll, i);
                var source = new SceneItemSource(
                    Pra05DeterministicIds.MapId(seed),
                    Pra05DeterministicIds.ObjectId(seed, i),
                    Pra05DeterministicIds.ComponentId(seed, i),
                    Pra05DeterministicIds.RevisionId(seed),
                    "landmass");
                items[i] = new ScenePolygonItem(
                    source,
                    new[] { polygon },
                    BuiltinNeutralSceneStyles.LandmassPolygon);
            }
        }

        return new Pra05BuiltFixture(
            definition,
            CreateSnapshot(definition, items, labels.Build()),
            rasterStandIn);
    }

    private static (double X, double Y) SamplePoint(
        ref Pra05DeterministicRng rng,
        Pra05MapExtent extent,
        (double X, double Y)[] clusters,
        int zoneRoll)
    {
        if (zoneRoll < 70)
        {
            var cluster = clusters[rng.NextInt(0, clusters.Length)];
            return (
                Clamp(cluster.X + rng.NextRange(-650, 650), extent.MinX + 1, extent.MaxX - 1),
                Clamp(cluster.Y + rng.NextRange(-650, 650), extent.MinY + 1, extent.MaxY - 1));
        }

        return (
            rng.NextRange(extent.MinX + 1, extent.MaxX - 1),
            rng.NextRange(extent.MinY + 1, extent.MaxY - 1));
    }

    private static ScenePoint[] BuildLineVertices(
        ref Pra05DeterministicRng rng,
        Pra05MapExtent extent,
        (double X, double Y)[] clusters,
        int zoneRoll,
        int ordinal)
    {
        if (zoneRoll < 70)
        {
            var cluster = clusters[rng.NextInt(0, clusters.Length)];
            var startX = Clamp(cluster.X + rng.NextRange(-600, 600), extent.MinX + 1, extent.MaxX - 1);
            var startY = Clamp(cluster.Y + rng.NextRange(-600, 600), extent.MinY + 1, extent.MaxY - 1);
            var angle = rng.NextRange(0, TwoPi);
            var length = rng.NextRange(12, 90);
            var endX = Clamp(startX + Math.Cos(angle) * length, extent.MinX + 1, extent.MaxX - 1);
            var endY = Clamp(startY + Math.Sin(angle) * length, extent.MinY + 1, extent.MaxY - 1);
            if ((ordinal & 1) == 0)
                return new[] { new ScenePoint(startX, startY), new ScenePoint(endX, endY) };

            var bend = rng.NextRange(-0.25, 0.25) * length;
            var midX = (startX + endX) / 2 - Math.Sin(angle) * bend;
            var midY = (startY + endY) / 2 + Math.Cos(angle) * bend;
            return new[]
            {
                new ScenePoint(startX, startY),
                new ScenePoint(Clamp(midX, extent.MinX + 1, extent.MaxX - 1), Clamp(midY, extent.MinY + 1, extent.MaxY - 1)),
                new ScenePoint(endX, endY),
            };
        }

        if (zoneRoll < 92)
        {
            var startX = rng.NextRange(extent.MinX + 1, extent.MaxX - 1);
            var startY = rng.NextRange(extent.MinY + 1, extent.MaxY - 1);
            var angle = rng.NextRange(0, TwoPi);
            var length = rng.NextRange(25, 260);
            var vertexCount = rng.NextInt(2, 6);
            var vertices = new ScenePoint[vertexCount];
            for (var v = 0; v < vertexCount; v++)
            {
                var t = vertexCount == 1 ? 0 : (double)v / (vertexCount - 1);
                var wobble = Math.Sin(Math.PI * t) * rng.NextRange(-0.18, 0.18) * length;
                var x = startX + Math.Cos(angle) * length * t - Math.Sin(angle) * wobble;
                var y = startY + Math.Sin(angle) * length * t + Math.Cos(angle) * wobble;
                vertices[v] = new ScenePoint(
                    Clamp(x, extent.MinX + 1, extent.MaxX - 1),
                    Clamp(y, extent.MinY + 1, extent.MaxY - 1));
            }

            return vertices;
        }

        // Long corridor crossing the whole map (33 vertices), horizontal or vertical.
        const int corridorVertices = 33;
        var horizontal = (ordinal & 1) == 0;
        var insetX = extent.Width * 0.01;
        var insetY = extent.Height * 0.01;
        var vertices2 = new ScenePoint[corridorVertices];
        var phase = rng.NextRange(0, TwoPi);
        if (horizontal)
        {
            var baseY = rng.NextRange(extent.MinY + extent.Height * 0.10, extent.MaxY - extent.Height * 0.10);
            var amplitude = extent.Height * rng.NextRange(0.025, 0.07);
            for (var v = 0; v < corridorVertices; v++)
            {
                var t = (double)v / (corridorVertices - 1);
                var x = extent.MinX + insetX + (extent.Width - 2 * insetX) * t;
                var y = baseY + Math.Sin(Math.PI * t) * amplitude * Math.Sin(TwoPi * 2.5 * t + phase);
                vertices2[v] = new ScenePoint(x, Clamp(y, extent.MinY + insetY, extent.MaxY - insetY));
            }
        }
        else
        {
            var baseX = rng.NextRange(extent.MinX + extent.Width * 0.10, extent.MaxX - extent.Width * 0.10);
            var amplitude = extent.Width * rng.NextRange(0.025, 0.07);
            for (var v = 0; v < corridorVertices; v++)
            {
                var t = (double)v / (corridorVertices - 1);
                var y = extent.MinY + insetY + (extent.Height - 2 * insetY) * t;
                var x = baseX + Math.Sin(Math.PI * t) * amplitude * Math.Sin(TwoPi * 2.5 * t + phase);
                vertices2[v] = new ScenePoint(Clamp(x, extent.MinX + insetX, extent.MaxX - insetX), y);
            }
        }

        return vertices2;
    }

    private static ScenePolygonRings BuildPolygon(
        ref Pra05DeterministicRng rng,
        Pra05MapExtent extent,
        (double X, double Y)[] clusters,
        int zoneRoll,
        int ordinal)
    {
        if (zoneRoll < 70)
        {
            var cluster = clusters[rng.NextInt(0, clusters.Length)];
            var centerX = Clamp(cluster.X + rng.NextRange(-620, 620), extent.MinX + 10, extent.MaxX - 10);
            var centerY = Clamp(cluster.Y + rng.NextRange(-620, 620), extent.MinY + 10, extent.MaxY - 10);
            var half = rng.NextRange(2.0, 7.0);
            return Rectangle(centerX, centerY, half, half);
        }

        if (zoneRoll < 92)
        {
            var centerX = rng.NextRange(extent.MinX + 130, extent.MaxX - 130);
            var centerY = rng.NextRange(extent.MinY + 130, extent.MaxY - 130);
            var radius = rng.NextRange(15, 120);
            return StarPolygon(centerX, centerY, radius, rng.NextInt(5, 9), ref rng);
        }

        // Large polygon: radius up to min(extent dimension) * 0.14, centered so it stays in extent.
        var largeRadius = rng.NextRange(600, 2_200);
        var maxRadius = Math.Min(extent.Width, extent.Height) * 0.16;
        largeRadius = Math.Min(largeRadius, maxRadius);
        var cx = rng.NextRange(extent.MinX + largeRadius, extent.MaxX - largeRadius);
        var cy = rng.NextRange(extent.MinY + largeRadius, extent.MaxY - largeRadius);
        return StarPolygon(cx, cy, largeRadius, 8 + (ordinal % 9), ref rng);
    }

    private static ScenePolygonRings Rectangle(double cx, double cy, double halfWidth, double halfHeight)
    {
        return new ScenePolygonRings(new[]
        {
            new SceneRing(new[]
            {
                new ScenePoint(cx - halfWidth, cy - halfHeight),
                new ScenePoint(cx + halfWidth, cy - halfHeight),
                new ScenePoint(cx + halfWidth, cy + halfHeight),
                new ScenePoint(cx - halfWidth, cy + halfHeight),
            }),
        });
    }

    private static ScenePolygonRings StarPolygon(
        double cx,
        double cy,
        double radius,
        int vertexCount,
        ref Pra05DeterministicRng rng)
    {
        var vertices = new ScenePoint[vertexCount];
        var phase = rng.NextRange(0, TwoPi);
        for (var v = 0; v < vertexCount; v++)
        {
            var angle = phase + TwoPi * v / vertexCount;
            var r = radius * rng.NextRange(0.72, 1.0);
            vertices[v] = new ScenePoint(cx + Math.Cos(angle) * r, cy + Math.Sin(angle) * r);
        }

        return new ScenePolygonRings(new[] { new SceneRing(vertices) });
    }

    private static Pra05BuiltFixture BuildDenseUrban(Pra05FixtureDefinition definition)
    {
        const int columns = 160;
        const int rows = 100;
        const double pitch = 12.0;
        if (definition.Composition.PolygonCount != columns * rows)
            throw new InvalidOperationException("Dense urban fixture requires a 160x100 building grid.");
        var seed = definition.Seed;
        var extent = definition.Extent;
        var items = new SceneItem[definition.ObjectCount];
        var labels = new LabelSink(definition.ObjectCount);
        var rng = new Pra05DeterministicRng((ulong)seed);
        var originX = -(columns - 1) * pitch / 2.0;
        var originY = -(rows - 1) * pitch / 2.0;
        var index = 0;

        // 1. Building stand-ins: small landmass rectangles on a 160x100 grid.
        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
            {
                var cx = originX + column * pitch;
                var cy = originY + row * pitch;
                var source = NewSource(definition, index, "landmass", out _);
                items[index] = new ScenePolygonItem(
                    source,
                    new[] { Rectangle(cx, cy, 4.0, 4.0) },
                    BuiltinNeutralSceneStyles.LandmassPolygon);
                index++;
            }
        }

        // 2. Road segment stand-ins: river lines along corridor gaps (top/bottom/left/right lines).
        var roadCount = definition.Composition.LineCount;
        for (var road = 0; road < roadCount; road++)
        {
            var source = NewSource(definition, index, "river", out _);
            ScenePoint[] vertices;
            if ((road & 1) == 0)
            {
                var k = road / 2;
                var lane = (int)(k % (rows + 1));
                var segment = (int)((k / (rows + 1) * 7) % columns);
                var y = extent.MinY + lane * pitch;
                var x0 = extent.MinX + 40 + segment * pitch;
                vertices = new[] { new ScenePoint(x0, y), new ScenePoint(x0 + pitch, y) };
            }
            else
            {
                var k = road / 2;
                var lane = (int)(k % (columns + 1));
                var segment = (int)((k / (columns + 1) * 5) % rows);
                var x = extent.MinX + lane * pitch;
                var y0 = extent.MinY + 40 + segment * pitch;
                vertices = new[] { new ScenePoint(x, y0), new ScenePoint(x, y0 + pitch) };
            }

            items[index] = new SceneLineItem(source, new[] { new ScenePolyline(vertices) }, BuiltinNeutralSceneStyles.RiverLine);
            index++;
        }

        // 3. Landmark POIs with labels.
        var pointCount = definition.Composition.PointCount;
        for (var p = 0; p < pointCount; p++)
        {
            var column = (p * 37 + 13) % columns;
            var row = (p * 53 + 29) % rows;
            var x = Clamp(originX + column * pitch + rng.NextRange(-2.5, 2.5), extent.MinX + 1, extent.MaxX - 1);
            var y = Clamp(originY + row * pitch + rng.NextRange(-2.5, 2.5), extent.MinY + 1, extent.MaxY - 1);
            var source = NewSource(definition, index, "point_of_interest", out var objectId);
            items[index] = new ScenePointItem(source, new ScenePoint(x, y), BuiltinNeutralSceneStyles.PoiPoint);
            if (p < definition.Composition.LabelCount)
                labels.Add(objectId, LabelText(p, seed), x, y, PriorityFor(p), p % 4);
            index++;
        }

        if (index != items.Length)
            throw new InvalidOperationException("Dense urban composition does not match the requested object count.");

        return new Pra05BuiltFixture(definition, CreateSnapshot(definition, items, labels.Build()));
    }

    private static Pra05BuiltFixture BuildLongCorridors(Pra05FixtureDefinition definition)
    {
        var seed = definition.Seed;
        var extent = definition.Extent;
        var items = new SceneItem[definition.ObjectCount];
        var labels = new LabelSink(definition.ObjectCount);
        var rng = new Pra05DeterministicRng((ulong)seed);
        var lineCount = definition.Composition.LineCount;
        var riverCount = lineCount / 2;
        var index = 0;

        // Rivers: 33-vertex sinuous polylines crossing left to right in vertical bands.
        for (var river = 0; river < riverCount; river++)
        {
            const int vertexCount = 33;
            var vertices = new ScenePoint[vertexCount];
            var band = (river + 0.5) / riverCount;
            var baseY = extent.MinY + extent.Height * band;
            var amplitude = extent.Height / (riverCount * 2.0) * 0.8;
            var phase = rng.NextRange(0, TwoPi);
            for (var v = 0; v < vertexCount; v++)
            {
                var t = (double)v / (vertexCount - 1);
                var x = extent.MinX + extent.Width * 0.01 + extent.Width * 0.98 * t;
                var y = baseY + Math.Sin(Math.PI * t) * amplitude * Math.Sin(TwoPi * 2.0 * t + phase);
                vertices[v] = new ScenePoint(x, Clamp(y, extent.MinY + 1, extent.MaxY - 1));
            }

            var source = NewSource(definition, index, "river", out var objectId);
            items[index] = new SceneLineItem(source, new[] { new ScenePolyline(vertices) }, BuiltinNeutralSceneStyles.RiverLine);
            if (index < definition.Composition.LabelCount)
                labels.Add(objectId, $"River {river + 1}", vertices[vertexCount / 2].X, vertices[vertexCount / 2].Y, 1, index % 4);
            index++;
        }

        // Roads: 9-vertex long polylines crossing horizontally or vertically across the map.
        for (var road = 0; road < lineCount - riverCount; road++)
        {
            const int vertexCount = 9;
            var vertices = new ScenePoint[vertexCount];
            var horizontal = (road & 1) == 0;
            var fraction = (road / 2 + 0.5) / Math.Max(1, (lineCount - riverCount + 1) / 2.0);
            var phase = rng.NextRange(0, TwoPi);
            if (horizontal)
            {
                var baseY = extent.MinY + extent.Height * (0.08 + 0.84 * fraction);
                for (var v = 0; v < vertexCount; v++)
                {
                    var t = (double)v / (vertexCount - 1);
                    var x = extent.MinX + extent.Width * 0.01 + extent.Width * 0.98 * t;
                    var y = baseY + Math.Sin(Math.PI * t) * extent.Height * 0.02 * Math.Sin(TwoPi * 1.5 * t + phase);
                    vertices[v] = new ScenePoint(x, Clamp(y, extent.MinY + 1, extent.MaxY - 1));
                }
            }
            else
            {
                var baseX = extent.MinX + extent.Width * (0.08 + 0.84 * fraction);
                for (var v = 0; v < vertexCount; v++)
                {
                    var t = (double)v / (vertexCount - 1);
                    var y = extent.MinY + extent.Height * 0.01 + extent.Height * 0.98 * t;
                    var x = baseX + Math.Sin(Math.PI * t) * extent.Width * 0.02 * Math.Sin(TwoPi * 1.5 * t + phase);
                    vertices[v] = new ScenePoint(Clamp(x, extent.MinX + 1, extent.MaxX - 1), y);
                }
            }

            var source = NewSource(definition, index, "river", out var objectId);
            items[index] = new SceneLineItem(source, new[] { new ScenePolyline(vertices) }, BuiltinNeutralSceneStyles.RiverLine);
            if (index < definition.Composition.LabelCount)
                labels.Add(objectId, $"Road {road + 1}", vertices[vertexCount / 2].X, vertices[vertexCount / 2].Y, 1, index % 4);
            index++;
        }

        // Sparse context points.
        for (var p = 0; p < definition.Composition.PointCount; p++)
        {
            var x = rng.NextRange(extent.MinX + 1, extent.MaxX - 1);
            var y = rng.NextRange(extent.MinY + 1, extent.MaxY - 1);
            var source = NewSource(definition, index, "point_of_interest", out _);
            items[index] = new ScenePointItem(source, new ScenePoint(x, y), BuiltinNeutralSceneStyles.PoiPoint);
            index++;
        }

        if (index != items.Length)
            throw new InvalidOperationException("Long-corridor composition does not match the requested object count.");

        return new Pra05BuiltFixture(definition, CreateSnapshot(definition, items, labels.Build()));
    }

    private static Pra05BuiltFixture BuildLargePolygonsSparse(Pra05FixtureDefinition definition)
    {
        var seed = definition.Seed;
        var extent = definition.Extent;
        var items = new SceneItem[definition.ObjectCount];
        var labels = new LabelSink(definition.ObjectCount);
        var rng = new Pra05DeterministicRng((ulong)seed);
        var index = 0;

        // Large polygons on an 8x4 grid with deterministic radius; all labeled.
        const int polygonColumns = 8;
        var polygonCount = definition.Composition.PolygonCount;
        for (var polygon = 0; polygon < polygonCount; polygon++)
        {
            var column = polygon % polygonColumns;
            var row = polygon / polygonColumns;
            var rowCount = (polygonCount + polygonColumns - 1) / polygonColumns;
            var cx = extent.MinX + extent.Width * (column + 0.5) / polygonColumns;
            var cy = extent.MinY + extent.Height * (row + 0.5) / rowCount;
            var radius = rng.NextRange(700, 1_200);
            var rings = StarPolygon(cx, cy, radius, rng.NextInt(8, 17), ref rng);
            var source = NewSource(definition, index, "landmass", out var objectId);
            items[index] = new ScenePolygonItem(source, new[] { rings }, BuiltinNeutralSceneStyles.LandmassPolygon);
            if (polygon < definition.Composition.LabelCount)
                labels.Add(objectId, $"Large Region {polygon + 1}", cx, cy, 0, polygon % 4);
            index++;
        }

        // Sparse long-ish lines.
        for (var line = 0; line < definition.Composition.LineCount; line++)
        {
            var startX = rng.NextRange(extent.MinX + 1, extent.MaxX - 1);
            var startY = rng.NextRange(extent.MinY + 1, extent.MaxY - 1);
            var angle = rng.NextRange(0, TwoPi);
            var length = rng.NextRange(120, 900);
            var vertexCount = rng.NextInt(2, 9);
            var vertices = new ScenePoint[vertexCount];
            for (var v = 0; v < vertexCount; v++)
            {
                var t = (double)v / (vertexCount - 1);
                var x = startX + Math.Cos(angle) * length * t;
                var y = startY + Math.Sin(angle) * length * t;
                vertices[v] = new ScenePoint(
                    Clamp(x, extent.MinX + 1, extent.MaxX - 1),
                    Clamp(y, extent.MinY + 1, extent.MaxY - 1));
            }

            var source = NewSource(definition, index, "river", out _);
            items[index] = new SceneLineItem(source, new[] { new ScenePolyline(vertices) }, BuiltinNeutralSceneStyles.RiverLine);
            index++;
        }

        // Sparse points across the whole map.
        for (var p = 0; p < definition.Composition.PointCount; p++)
        {
            var x = rng.NextRange(extent.MinX + 1, extent.MaxX - 1);
            var y = rng.NextRange(extent.MinY + 1, extent.MaxY - 1);
            var source = NewSource(definition, index, "point_of_interest", out _);
            items[index] = new ScenePointItem(source, new ScenePoint(x, y), BuiltinNeutralSceneStyles.PoiPoint);
            index++;
        }

        if (index != items.Length)
            throw new InvalidOperationException("Large-polygon composition does not match the requested object count.");

        return new Pra05BuiltFixture(definition, CreateSnapshot(definition, items, labels.Build()));
    }

    private static Pra05BuiltFixture BuildMultilingualLabels(Pra05FixtureDefinition definition)
    {
        var seed = definition.Seed;
        var extent = definition.Extent;
        var items = new SceneItem[definition.ObjectCount];
        var labels = new LabelSink(definition.ObjectCount);
        var rng = new Pra05DeterministicRng((ulong)seed);
        var index = 0;

        const int columns = 64;
        var pointCount = definition.Composition.PointCount;
        var rows = (pointCount + columns - 1) / columns;
        for (var p = 0; p < pointCount; p++)
        {
            var column = p % columns;
            var row = p / columns;
            var x = Clamp(
                extent.MinX + extent.Width * (column + 0.5) / columns + rng.NextRange(-14, 14),
                extent.MinX + 1,
                extent.MaxX - 1);
            var y = Clamp(
                extent.MinY + extent.Height * (row + 0.5) / Math.Max(1, rows) + rng.NextRange(-12, 12),
                extent.MinY + 1,
                extent.MaxY - 1);
            var source = NewSource(definition, index, "point_of_interest", out var objectId);
            items[index] = new ScenePointItem(source, new ScenePoint(x, y), BuiltinNeutralSceneStyles.PoiPoint);
            if (p < definition.Composition.LabelCount)
                labels.Add(objectId, LabelText(p, seed), x, y, PriorityFor(p), p % 5);
            index++;
        }

        for (var line = 0; line < definition.Composition.LineCount; line++)
        {
            var startX = rng.NextRange(extent.MinX + 1, extent.MaxX - 1);
            var startY = rng.NextRange(extent.MinY + 1, extent.MaxY - 1);
            var angle = rng.NextRange(0, TwoPi);
            var length = rng.NextRange(40, 380);
            var endX = Clamp(startX + Math.Cos(angle) * length, extent.MinX + 1, extent.MaxX - 1);
            var endY = Clamp(startY + Math.Sin(angle) * length, extent.MinY + 1, extent.MaxY - 1);
            var source = NewSource(definition, index, "river", out _);
            items[index] = new SceneLineItem(
                source,
                new[] { new ScenePolyline(new[] { new ScenePoint(startX, startY), new ScenePoint(endX, endY) }) },
                BuiltinNeutralSceneStyles.RiverLine);
            index++;
        }

        for (var polygon = 0; polygon < definition.Composition.PolygonCount; polygon++)
        {
            var cx = rng.NextRange(extent.MinX + 160, extent.MaxX - 160);
            var cy = rng.NextRange(extent.MinY + 160, extent.MaxY - 160);
            var radius = rng.NextRange(20, 140);
            var source = NewSource(definition, index, "landmass", out _);
            items[index] = new ScenePolygonItem(
                source,
                new[] { StarPolygon(cx, cy, radius, rng.NextInt(5, 8), ref rng) },
                BuiltinNeutralSceneStyles.LandmassPolygon);
            index++;
        }

        if (index != items.Length)
            throw new InvalidOperationException("Multilingual composition does not match the requested object count.");

        return new Pra05BuiltFixture(definition, CreateSnapshot(definition, items, labels.Build()));
    }

    private static string LabelText(int labelIndex, int seed)
    {
        var corpus = MultilingualCorpus[(labelIndex + seed) % MultilingualCorpus.Length];
        return string.Concat(corpus, " ", labelIndex.ToString(CultureInfo.InvariantCulture));
    }

    private static int PriorityFor(int index)
        => index % 7 == 0 ? 0 : index % 3 == 0 ? 2 : 1;

    private static double Clamp(double value, double min, double max)
        => value < min ? min : value > max ? max : value;

    private static SceneItemSource NewSource(
        Pra05FixtureDefinition definition,
        int objectIndex,
        string objectTypeKey,
        out Guid objectId)
    {
        objectId = Pra05DeterministicIds.ObjectId(definition.Seed, objectIndex);
        return new SceneItemSource(
            Pra05DeterministicIds.MapId(definition.Seed),
            objectId,
            Pra05DeterministicIds.ComponentId(definition.Seed, objectIndex),
            Pra05DeterministicIds.RevisionId(definition.Seed),
            objectTypeKey);
    }

    private static SceneSnapshot CreateSnapshot(
        Pra05FixtureDefinition definition,
        SceneItem[] items,
        MapLabelContent labels)
    {
        var seed = definition.Seed;
        var projectId = FixtureProjectId;
        var mapId = Pra05DeterministicIds.MapId(seed);
        var revisionId = Pra05DeterministicIds.RevisionId(seed);
        var initialState = MapInitialStateContentIdentity.FromAuthoritativeRead(projectId, mapId, revisionId);
        var spatialReference = SpatialReferenceDefinitionIdentity.FromValidatedDefinition(
            projectId,
            Pra05DeterministicIds.SpatialReferenceId,
            Pra05DeterministicIds.SpatialReferenceDefinitionVersion,
            Pra05DeterministicIds.SpatialReferenceFingerprint);
        var workspace = new ValidatedWorkspaceContext
        {
            MapId = mapId,
            BranchId = null,
            RootHistoryId = Pra05DeterministicIds.RootHistoryId(seed),
            HistoricalTime = HistoricalTime.Epoch,
        };
        var context = PresentationContextFactory.ForContentProjection(
            PresentationContextFactory.FromValidatedWorkspace(workspace, viewportGeneration: 1));
        var identity = SceneContentIdentity.Compute(context, initialState, spatialReference);
        var layer = new SceneLayer(SceneLayerIds.MapGeometry, 1, items);
        return new SceneSnapshot(
            context,
            snapshotVersion: 1,
            new[] { layer },
            identity,
            initialState,
            spatialReference,
            labels);
    }

    private sealed class LabelSink
    {
        private readonly int _memberCount;
        private readonly List<LabelSourceEntry> _sources;
        private readonly List<LabelCandidate> _candidates;

        public LabelSink(int memberCount)
        {
            _memberCount = memberCount;
            _sources = new List<LabelSourceEntry>();
            _candidates = new List<LabelCandidate>();
        }

        public void Add(
            Guid sourceId,
            string text,
            double anchorX,
            double anchorY,
            int priorityClass,
            int sourcePriority)
        {
            _sources.Add(new LabelSourceEntry(sourceId, text));
            _candidates.Add(new LabelCandidate(sourceId, text, anchorX, anchorY, priorityClass, sourcePriority));
        }

        public MapLabelContent Build()
        {
            if (_sources.Count == 0)
                return MapLabelContent.Empty;
            var diagnostics = new MapLabelSourceDiagnostics(
                _memberCount,
                _sources.Count,
                0,
                0,
                0,
                0);
            return new MapLabelContent(_sources, _candidates, diagnostics);
        }
    }
}