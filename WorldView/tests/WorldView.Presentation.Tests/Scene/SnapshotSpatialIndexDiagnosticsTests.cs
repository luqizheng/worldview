using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using WorldView.Application.Abstractions;
using WorldView.Presentation.Identity;
using WorldView.Presentation.Scene;
using Xunit;

namespace WorldView.Presentation.Tests.Scene;

/// <summary>
/// PRA-03 G2 性能诊断（仅测量，不做 timing pass/fail 断言）：
/// 1k / 10k / 100k items × uniform / clustered / long-extent 分布，
/// 以及 Point/Line/Polygon 混合 dense fixture。
/// 记录 index build time、query latency、candidate count、allocated memory。
/// 固定 seed，完全可复现。结论记录于 Taskbook §G2 实现记录。
/// </summary>
public sealed class SnapshotSpatialIndexDiagnosticsTests
{
    private readonly ITestOutputHelper _output;

    public SnapshotSpatialIndexDiagnosticsTests(ITestOutputHelper output) => _output = output;

    private const int Seed = 20261206;

    private static SceneItemSource Source(int index, string kind)
    {
        var suffix = kind == "point" ? "1" : kind == "line" ? "2" : "3";
        var objectId = new Guid($"00000000-0000-0000-0000-{index:D11}{suffix}");
        var componentId = new Guid($"10000000-0000-0000-0000-{index:D11}{suffix}");
        return new(Guid.NewGuid(), objectId, componentId, RevisionIdOf(index), kind switch
        {
            "point" => "point_of_interest",
            "line" => "river",
            _ => "landmass",
        });
    }

    private static Guid RevisionIdOf(int index) => new($"30313233-3435-3637-3839-{index:D12}");

    private static ScenePointItem Point(int index, double x, double y)
        => new(Source(index, "point"), new ScenePoint(x, y),
            new SceneStyle(new SceneColor(231, 184, 91, 255), null, 0, 1.25));

    private static SceneLineItem Line(int index, double x0, double y0, double x1, double y1)
        => new(Source(index, "line"),
            new[] { new ScenePolyline(new[] { new ScenePoint(x0, y0), new ScenePoint(x1, y1) }) },
            new SceneStyle(null, new SceneColor(86, 140, 175, 255), 0.55, 0));

    private static ScenePolygonItem Polygon(int index, double minX, double minY, double maxX, double maxY)
        => new(Source(index, "landmass"),
            new[] { new ScenePolygonRings(new[] { new SceneRing(new[]
            {
                new ScenePoint(minX, minY), new ScenePoint(maxX, minY),
                new ScenePoint(maxX, maxY), new ScenePoint(minX, maxY),
            }) }) },
            new SceneStyle(new SceneColor(213, 222, 208, 255), new SceneColor(122, 135, 116, 255), 0.35, 0));

    private static SceneSnapshot BuildSnapshotItems(SceneItem[] items)
    {
        var mapId = Guid.NewGuid();
        var initialState = MapInitialStateContentIdentity.FromAuthoritativeRead(
            ProjectId, mapId, RevisionIdOf(0));
        var spatialReference = SpatialReferenceDefinitionIdentity.FromValidatedDefinition(
            ProjectId, "diag.spatial-reference/v1", 1, new string('a', 64));
        var context = PresentationContextFactory.ForContentProjection(
            PresentationContextFactory.FromValidatedWorkspace(
                new ValidatedWorkspaceContext
                {
                    MapId = mapId,
                    BranchId = null,
                    RootHistoryId = Guid.NewGuid(),
                    HistoricalTime = WorldView.Domain.Time.HistoricalTime.Epoch,
                },
                viewportGeneration: 1));
        var identity = SceneContentIdentity.Compute(context, initialState, spatialReference);
        return new SceneSnapshot(
            context, snapshotVersion: 1,
            new[] { new SceneLayer(SceneLayerIds.MapGeometry, 1, items) },
            identity, initialState, spatialReference);
    }

    private static readonly Guid ProjectId = new("20212223-2425-2627-2829-2a2b2c2d2e2f");

    /// <summary>uniform：坐标均匀散布 [-1000, 1000]²，Point/Line/Polygon 轮转。</summary>
    private static SceneSnapshot UniformFixture(int count, Random random)
    {
        var items = new SceneItem[count];
        for (var i = 0; i < count; i++)
        {
            var x = random.NextDouble() * 2000 - 1000;
            var y = random.NextDouble() * 2000 - 1000;
            items[i] = (i % 3) switch
            {
                0 => Point(i, x, y),
                1 => Line(i, x, y, x + random.NextDouble() * 10, y + random.NextDouble() * 10),
                _ => Polygon(i, x, y, x + random.NextDouble() * 10, y + random.NextDouble() * 10),
            };
        }
        return BuildSnapshotItems(items);
    }

    /// <summary>clustered：10 个密集簇，簇内坐标跨度 10。</summary>
    private static SceneSnapshot ClusteredFixture(int count, Random random)
    {
        var items = new SceneItem[count];
        for (var i = 0; i < count; i++)
        {
            var cx = (i % 10) * 100 - 500;
            var cy = ((i / 10) % 10) * 100 - 500;
            var x = cx + random.NextDouble() * 10;
            var y = cy + random.NextDouble() * 10;
            items[i] = (i % 3) switch
            {
                0 => Point(i, x, y),
                1 => Line(i, x, y, x + random.NextDouble(), y + random.NextDouble()),
                _ => Polygon(i, x, y, x + random.NextDouble(), y + random.NextDouble()),
            };
        }
        return BuildSnapshotItems(items);
    }

    /// <summary>long-extent：跨越 [-1e5, 1e5] 的长线/大面与散点混合。</summary>
    private static SceneSnapshot LongExtentFixture(int count, Random random)
    {
        var items = new SceneItem[count];
        for (var i = 0; i < count; i++)
        {
            var x = random.NextDouble() * 200000 - 100000;
            var y = random.NextDouble() * 200000 - 100000;
            items[i] = (i % 3) switch
            {
                0 => Point(i, x, y),
                1 => Line(i, x, y, x + random.NextDouble() * 5000, y + random.NextDouble() * 5000),
                _ => Polygon(i, x, y, x + random.NextDouble() * 3000, y + random.NextDouble() * 3000),
            };
        }
        return BuildSnapshotItems(items);
    }

    /// <summary>dense：小区域内高密度 Point/Line/Polygon 混合。</summary>
    private static SceneSnapshot DenseMixedFixture(int count, Random random)
    {
        var items = new SceneItem[count];
        for (var i = 0; i < count; i++)
        {
            var x = random.NextDouble() * 20 - 10;
            var y = random.NextDouble() * 20 - 10;
            items[i] = (i % 3) switch
            {
                0 => Point(i, x, y),
                1 => Line(i, x, y, x + random.NextDouble() * 0.5, y + random.NextDouble() * 0.5),
                _ => Polygon(i, x, y, x + random.NextDouble() * 0.5, y + random.NextDouble() * 0.5),
            };
        }
        return BuildSnapshotItems(items);
    }

    private void Measure(string label, SceneSnapshot snapshot, int queryCount, Random random, double queryWorldExtent)
    {
        var buildBefore = GC.GetAllocatedBytesForCurrentThread();
        var buildWatch = Stopwatch.StartNew();
        var index = new SnapshotSpatialIndex(snapshot);
        buildWatch.Stop();
        var buildAllocated = GC.GetAllocatedBytesForCurrentThread() - buildBefore;

        double latencySum = 0;
        long candidateSum = 0;
        var queryAllocatedBefore = GC.GetAllocatedBytesForCurrentThread();
        for (var q = 0; q < queryCount; q++)
        {
            var qx = random.NextDouble() * queryWorldExtent - queryWorldExtent / 2;
            var qy = random.NextDouble() * queryWorldExtent - queryWorldExtent / 2;
            var qw = queryWorldExtent / 200 + random.NextDouble() * queryWorldExtent / 100;
            var qh = queryWorldExtent / 200 + random.NextDouble() * queryWorldExtent / 100;
            var rect = SceneBounds.FromCorners(qx, qy, qx + qw, qy + qh);
            var watch = Stopwatch.StartNew();
            var result = index.Query(snapshot, rect);
            watch.Stop();
            latencySum += watch.Elapsed.TotalMilliseconds;
            candidateSum += result.Count;
        }
        var queryAllocated = (GC.GetAllocatedBytesForCurrentThread() - queryAllocatedBefore) / queryCount;

        _output.WriteLine(string.Format(
            CultureInfo.InvariantCulture,
            "{0}: items={1} buildMs={2:F2} buildAllocatedBytes={3} avgQueryMs={4:F4} avgCandidates={5:F1} queryAllocatedBytesPerQuery={6}",
            label, index.Count, buildWatch.Elapsed.TotalMilliseconds, buildAllocated,
            latencySum / queryCount, (double)candidateSum / queryCount, queryAllocated));

        // 同时落盘，供 Taskbook 记录（MTP console logger 不稳定暴露测试输出）。
        var outputPath = Environment.GetEnvironmentVariable("G2_DIAGNOSTICS_OUTPUT");
        if (!string.IsNullOrWhiteSpace(outputPath))
        {
            File.AppendAllText(outputPath, string.Format(
                CultureInfo.InvariantCulture,
                "{0}: items={1} buildMs={2:F2} buildAllocatedBytes={3} avgQueryMs={4:F4} avgCandidates={5:F1} queryAllocatedBytesPerQuery={6}{7}",
                label, index.Count, buildWatch.Elapsed.TotalMilliseconds, buildAllocated,
                latencySum / queryCount, (double)candidateSum / queryCount, queryAllocated, Environment.NewLine));
        }
    }

    [Fact]
    public void Diagnostics_ScaleMatrix()
    {
        foreach (var count in new[] { 1_000, 10_000, 100_000 })
        {
            Measure($"uniform/{count}", UniformFixture(count, new Random(Seed + count)), 200, new Random(Seed + count), 2000);
            Measure($"clustered/{count}", ClusteredFixture(count, new Random(Seed + count)), 200, new Random(Seed + count), 1000);
            Measure($"long-extent/{count}", LongExtentFixture(count, new Random(Seed + count)), 200, new Random(Seed + count), 200000);
        }

        Measure("dense-mixed/100000", DenseMixedFixture(100_000, new Random(Seed)), 200, new Random(Seed + 7), 40);
        Measure("dense-mixed/10000", DenseMixedFixture(10_000, new Random(Seed)), 200, new Random(Seed + 7), 40);
    }
}
