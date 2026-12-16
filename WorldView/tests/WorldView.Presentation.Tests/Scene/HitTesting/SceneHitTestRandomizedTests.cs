using System;
using System.Collections.Generic;
using System.Linq;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Scene.HitTesting;
using Xunit;

namespace WorldView.Presentation.Tests.Scene.HitTesting;

/// <summary>
/// G3 固定种子随机语料（任务 §5.2「fixed-seed randomized production-vs-oracle」的
/// Presentation 侧完整语料；种子已记录，结果可重复）。
/// 随机测试补充但不替代边界/相等/极端夹具（V0.1 §12.1）。每个用例：
/// 生产评估器 vs 独立 Oracle 的分类/区域/索引/距离全对账，零分歧。
/// </summary>
public sealed class SceneHitTestRandomizedTests
{
    private const int PointCorpusSize = 300;
    private const int LineCorpusSize = 300;
    private const int PolygonCorpusSize = 300;
    public const long PointSeed = 20261216001;
    public const long LineSeed = 20261216002;
    public const long PolygonSeed = 20261216003;

    private static readonly SceneHitQueryScalars Scalars = new(Zoom: 1, RenderScaling: 1, CameraX: 0, CameraY: 0, ViewportWidth: 800, ViewportHeight: 800);

    private static readonly double[] HalfSteps = Enumerable.Range(-16, 33).Select(i => i * 0.5).ToArray();
    private static readonly double[] Tolerances = { 0.0, 0.5, 2.5, 6.0 };
    private static readonly double[] Widths = { 0.5, 1.0, 2.0, 3.0 };
    private static readonly double[] Radii = { 0.5, 1.0, 1.5, 2.5 };

    private static SceneItemSource Source(string key) => new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), key);

    private static ScenePointItem PointItem(double x, double y, double radius, bool fill, bool stroke, double width)
        => new(Source("point_of_interest"), new ScenePoint(x, y), MakeStyle(fill, stroke, width, radius));

    private static SceneLineItem LineItem(double width, IList<ScenePoint> vertices)
        => new(
            Source("river"),
            new[] { new ScenePolyline(vertices) },
            new SceneStyle(null, new SceneColor(0, 90, 200, 255), width, 0));

    private static ScenePolygonItem PolygonItem(bool fill, bool stroke, double width, params ScenePoint[] vertices)
        => new(
            Source("landmass"),
            new[] { new ScenePolygonRings(new[] { new SceneRing(vertices) }) },
            MakeStyle(fill, stroke, width, 0));

    private static SceneStyle MakeStyle(bool fill, bool stroke, double width, double markerRadius)
        => new(
            fill ? new SceneColor(200, 10, 10, 255) : null,
            stroke ? new SceneColor(0, 90, 200, 255) : null,
            stroke ? width : 0,
            markerRadius);

    // ---------- Oracle 分类器（独立实现；期望绝不来自生产评估器） ----------

    private static (SceneHitClass Class, SceneHitRegion Region, int ElementIndex, double FootprintDistance)? OracleClassify(
        SceneContentItem item, ScenePoint p, double tolerance)
    {
        return item switch
        {
            ScenePointItem point => OraclePoint(point, p, tolerance),
            SceneLineItem line => OracleLine(line, p, tolerance),
            ScenePolygonItem polygon => OraclePolygon(polygon, p, tolerance),
            _ => throw new NotSupportedException(),
        };
    }

    private static (SceneHitClass, SceneHitRegion, int, double)? OraclePoint(ScenePointItem item, ScenePoint p, double tolerance)
    {
        var r = item.Style.MarkerRadius;
        var stroked = item.Style.StrokeColor is not null;
        var filled = item.Style.FillColor is not null;
        var h = stroked ? item.Style.StrokeWidth / 2 : 0.0;
        var dx = p.X - item.Position.X;
        var dy = p.Y - item.Position.Y;
        var d = Math.Sqrt(dx * dx + dy * dy); // 夹具 dyadic、坐标有界 ⇒ 平方和不溢出
        if (stroked)
        {
            var outer = r + h;
            if (filled)
            {
                if (d <= outer)
                    return (SceneHitClass.Exact, d <= r ? SceneHitRegion.MarkerFill : SceneHitRegion.MarkerStrokeBand, -1, 0.0);
                if (d <= outer + tolerance)
                    return (SceneHitClass.Near, SceneHitRegion.MarkerStrokeBand, -1, d - outer);
                return null;
            }
            var inner = Math.Max(0, r - h);
            if (d >= inner && d <= outer)
                return (SceneHitClass.Exact, SceneHitRegion.MarkerStrokeBand, -1, 0.0);
            var gap = d < inner ? inner - d : d - outer;
            if (gap <= tolerance)
                return (SceneHitClass.Near, SceneHitRegion.MarkerStrokeBand, -1, gap);
            return null;
        }
        if (d <= r)
            return (SceneHitClass.Exact, SceneHitRegion.MarkerFill, -1, 0.0);
        if (d <= r + tolerance)
            return (SceneHitClass.Near, SceneHitRegion.MarkerFill, -1, d - r);
        return null;
    }

    private static (SceneHitClass, SceneHitRegion, int, double)? OracleLine(SceneLineItem item, ScenePoint p, double tolerance)
    {
        var h = item.Style.StrokeWidth / 2;
        (int Index, double Distance)? best = null;
        for (var partIndex = 0; partIndex < item.Parts.Count; partIndex++)
        {
            var vertices = item.Parts[partIndex].Vertices;
            var min = double.MaxValue;
            for (var i = 0; i + 1 < vertices.Count; i++)
            {
                var a = vertices[i];
                var b = vertices[i + 1];
                min = Math.Min(min, ClosedSegmentDistance(p, a, b));
            }
            if (best is null || min < best.Value.Distance)
                best = (partIndex, min);
        }
        if (best is null)
            return null;
        var (index, distance) = best.Value;
        if (distance <= h)
            return (SceneHitClass.Exact, SceneHitRegion.LineStrokeBand, index, 0.0);
        if (distance <= h + tolerance)
            return (SceneHitClass.Near, SceneHitRegion.LineStrokeBand, index, distance - h);
        return null;
    }

    /// <summary>闭式 clamp 点段距离（dyadic 夹具坐标有界 ⇒ 平方和安全；与 ExactDouble 精确路径独立的参考实现）。</summary>
    private static double ClosedSegmentDistance(ScenePoint p, ScenePoint a, ScenePoint b)
    {
        var abx = b.X - a.X;
        var aby = b.Y - a.Y;
        var lengthSquared = abx * abx + aby * aby;
        if (lengthSquared == 0)
        {
            var dx = p.X - a.X;
            var dy = p.Y - a.Y;
            return Math.Sqrt(dx * dx + dy * dy);
        }
        var t = Math.Clamp(((p.X - a.X) * abx + (p.Y - a.Y) * aby) / lengthSquared, 0.0, 1.0);
        var cx = a.X + t * abx;
        var cy = a.Y + t * aby;
        var ex = p.X - cx;
        var ey = p.Y - cy;
        return Math.Sqrt(ex * ex + ey * ey);
    }

    private static (SceneHitClass, SceneHitRegion, int, double)? OraclePolygon(ScenePolygonItem item, ScenePoint p, double tolerance)
    {
        var filled = item.Style.FillColor is not null;
        var stroked = item.Style.StrokeColor is not null;
        var h = stroked ? item.Style.StrokeWidth / 2 : 0.0;
        (int Index, SceneHitClass Class, SceneHitRegion Region, double Footprint)? best = null;
        static (int, double, int, int) Rank((int i, SceneHitClass c, SceneHitRegion r, double d) e)
            => (e.c == SceneHitClass.Exact ? 0 : 1, e.d, (int)e.r, e.i);
        for (var elementIndex = 0; elementIndex < item.Polygons.Count; elementIndex++)
        {
            var rings = item.Polygons[elementIndex].Rings.Select(r => (IReadOnlyList<ScenePoint>)r.Vertices).ToList();
            var ringDistance = RingDistance(p, rings);
            var fillHit = filled && SceneHitOracles.EvenOddContains(rings, p);
            if (fillHit)
            {
                best = Choose(best, (elementIndex, SceneHitClass.Exact, SceneHitRegion.PolygonFill, 0.0), Rank);
                continue;
            }
            if (stroked && ringDistance <= h)
            {
                best = Choose(best, (elementIndex, SceneHitClass.Exact, SceneHitRegion.PolygonBoundaryStrokeBand, 0.0), Rank);
                continue;
            }
            if (ringDistance == 0 && filled)
            {
                // §5.4.4 边界含等约定：fill-only 边界点 Exact fill（parity 不背书）。
                best = Choose(best, (elementIndex, SceneHitClass.Exact, SceneHitRegion.PolygonFill, 0.0), Rank);
                continue;
            }
            var footprint = stroked ? Math.Max(0, ringDistance - h) : ringDistance;
            if (footprint > 0 && footprint <= tolerance)
            {
                var region = filled ? SceneHitRegion.PolygonFill : SceneHitRegion.PolygonBoundaryStrokeBand;
                best = Choose(best, (elementIndex, SceneHitClass.Near, region, footprint), Rank);
            }
        }
        if (best is null)
            return null;
        return (best.Value.Class, best.Value.Region, best.Value.Index, best.Value.Footprint);
    }

    private static (int, SceneHitClass, SceneHitRegion, double)? Choose(
        (int, SceneHitClass, SceneHitRegion, double)? current,
        (int, SceneHitClass, SceneHitRegion, double) candidate,
        Func<(int, SceneHitClass, SceneHitRegion, double), (int, double, int, int)> rank)
        => current is null || rank(candidate).CompareTo(rank(current.Value)) < 0 ? candidate : current;

    private static double RingDistance(ScenePoint p, List<IReadOnlyList<ScenePoint>> rings)
    {
        var min = double.MaxValue;
        foreach (var ring in rings)
        {
            for (var i = 0; i < ring.Count; i++)
            {
                var a = ring[i];
                var b = ring[(i + 1) % ring.Count]; // 含闭合边
                min = Math.Min(min, ClosedSegmentDistance(p, a, b));
            }
        }
        return min;
    }

    private static void AssertProductionMatchesOracle(
        SceneContentItem item, double px, double py, double tolerance, string context)
    {
        var evaluation = SceneHitEvaluator.EvaluateItem(item, new ScenePoint(px, py), tolerance, Scalars);
        var oracle = OracleClassify(item, new ScenePoint(px, py), tolerance);
        if (oracle is null)
        {
            Assert.True(evaluation.NoCandidate,
                $"{context}: oracle none, production {evaluation.Candidate?.RepresentativeEvidence.Class}/{evaluation.Failure?.Category}");
        }
        else
        {
            Assert.Null(evaluation.Failure);
            if (evaluation.Candidate is null)
                throw new Xunit.Sdk.XunitException($"{context}: production null but oracle {oracle}");
            var representative = evaluation.Candidate.RepresentativeEvidence;
            Assert.True(oracle.Value.Class == representative.Class,
                $"{context}: class {representative.Class} vs oracle {oracle.Value.Class}");
            Assert.True(oracle.Value.Region == representative.Region,
                $"{context}: region {representative.Region} vs oracle {oracle.Value.Region}");
            Assert.True(oracle.Value.ElementIndex == representative.GeometryElementIndex,
                $"{context}: index {representative.GeometryElementIndex} vs oracle {oracle.Value.ElementIndex}");
            Assert.True(Math.Abs(oracle.Value.FootprintDistance - representative.FootprintDistanceMapUnits) <= 1e-9 * Math.Max(1, oracle.Value.FootprintDistance),
                $"{context}: distance {representative.FootprintDistanceMapUnits} vs oracle {oracle.Value.FootprintDistance}");
        }
    }

    // ---------- 三个族的固定种子语料 ----------

    [Fact]
    public void PointCorpus_ProductionMatchesOracle_FixedSeed()
    {
        var random = new Random((int)(PointSeed % int.MaxValue));
        for (var caseIndex = 0; caseIndex < PointCorpusSize; caseIndex++)
        {
            var cx = random.Next(-30, 31);
            var cy = random.Next(-30, 31);
            var radius = Radii[random.Next(Radii.Length)];
            var fill = random.Next(4) != 0;       // 3/4 fill
            var stroke = random.Next(4) != 0;     // 3/4 stroke
            if (!fill && !stroke)
                fill = true; // Point 构造器要求至少一种 paint
            var width = Widths[random.Next(Widths.Length)];
            var item = PointItem(cx, cy, radius, fill, stroke, width);
            var px = cx + HalfSteps[random.Next(HalfSteps.Length)];
            var py = cy + HalfSteps[random.Next(HalfSteps.Length)];
            var tolerance = Tolerances[random.Next(Tolerances.Length)];
            AssertProductionMatchesOracle(item, px, py, tolerance, $"point#{caseIndex}(seed {PointSeed})");
        }
    }

    [Fact]
    public void LineCorpus_ProductionMatchesOracle_FixedSeed()
    {
        var random = new Random((int)(LineSeed % int.MaxValue));
        for (var caseIndex = 0; caseIndex < LineCorpusSize; caseIndex++)
        {
            var width = Widths[random.Next(Widths.Length)];
            var vertexCount = 2 + random.Next(3); // 2..4 顶点
            var vertices = new List<ScenePoint>();
            for (var i = 0; i < vertexCount; i++)
                vertices.Add(new ScenePoint(random.Next(-30, 31), random.Next(-30, 31)));
            var item = LineItem(width, vertices);
            var px = random.Next(-40, 41);
            var py = random.Next(-40, 41);
            var tolerance = Tolerances[random.Next(Tolerances.Length)];
            AssertProductionMatchesOracle(item, px, py, tolerance, $"line#{caseIndex}(seed {LineSeed})");
        }
    }

    [Fact]
    public void PolygonCorpus_ProductionMatchesOracle_FixedSeed()
    {
        var random = new Random((int)(PolygonSeed % int.MaxValue));
        for (var caseIndex = 0; caseIndex < PolygonCorpusSize; caseIndex++)
        {
            var minX = random.Next(-20, 11);
            var size = 4 + random.Next(12); // 4..15
            var fill = random.Next(4) != 0;
            var stroke = random.Next(4) != 0;
            if (!fill && !stroke)
                fill = true;
            var width = Widths[random.Next(Widths.Length)];
            var hasHole = size >= 7 && random.Next(2) == 0;
            var rings = hasHole
                ? new[] { SquareRing(minX, minX + size), SquareRing(minX + 2, minX + size - 2) }
                : new[] { SquareRing(minX, minX + size) };
            var item = new ScenePolygonItem(
                Source("landmass"),
                new[] { new ScenePolygonRings(rings) },
                MakeStyle(fill, stroke, width, 0));
            var px = minX + HalfSteps[random.Next(HalfSteps.Length)] + size / 2.0;
            var py = minX + HalfSteps[random.Next(HalfSteps.Length)] + size / 2.0;
            var tolerance = Tolerances[random.Next(Tolerances.Length)];
            AssertProductionMatchesOracle(item, px, py, tolerance, $"polygon#{caseIndex}(seed {PolygonSeed})");
        }
    }

    private static SceneRing SquareRing(double min, double max) => new(new[]
    {
        new ScenePoint(min, min), new ScenePoint(max, min), new ScenePoint(max, max), new ScenePoint(min, max),
    });

    // ---------- 重复运行确定性（语料级） ----------

    [Fact]
    public void Corpus_EvaluationIsDeterministic_AcrossRepeatedRuns()
    {
        var random = new Random((int)(PointSeed % int.MaxValue));
        var first = new List<(bool HasCandidate, string Summary)>();
        for (var caseIndex = 0; caseIndex < 60; caseIndex++)
        {
            var cx = random.Next(-30, 31);
            var cy = random.Next(-30, 31);
            var radius = Radii[random.Next(Radii.Length)];
            var item = PointItem(cx, cy, radius, fill: true, stroke: random.Next(2) == 0, width: 1.0);
            var px = cx + HalfSteps[random.Next(HalfSteps.Length)];
            var py = cy + HalfSteps[random.Next(HalfSteps.Length)];
            var evaluation = SceneHitEvaluator.EvaluateItem(item, new ScenePoint(px, py), 6.0, Scalars);
            first.Add((evaluation.Candidate is not null, evaluation.Candidate?.RepresentativeEvidence.Region.ToString() ?? evaluation.Failure?.Category.ToString() ?? "none"));
        }
        // 重放同一序列（同种子重建与评估）⇒ 逐案相同。
        var random2 = new Random((int)(PointSeed % int.MaxValue));
        for (var caseIndex = 0; caseIndex < 60; caseIndex++)
        {
            var cx = random2.Next(-30, 31);
            var cy = random2.Next(-30, 31);
            var radius = Radii[random2.Next(Radii.Length)];
            var item = PointItem(cx, cy, radius, fill: true, stroke: random2.Next(2) == 0, width: 1.0);
            var px = cx + HalfSteps[random2.Next(HalfSteps.Length)];
            var py = cy + HalfSteps[random2.Next(HalfSteps.Length)];
            var evaluation = SceneHitEvaluator.EvaluateItem(item, new ScenePoint(px, py), 6.0, Scalars);
            var (hasCandidate, summary) = first[caseIndex];
            Assert.Equal(hasCandidate, evaluation.Candidate is not null);
            Assert.Equal(summary, evaluation.Candidate?.RepresentativeEvidence.Region.ToString() ?? evaluation.Failure?.Category.ToString() ?? "none");
        }
    }
}
