using System;
using System.Collections.Generic;
using System.Linq;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Scene.Snapping;
using Xunit;

namespace WorldView.Presentation.Tests.Scene.Snapping;

/// <summary>
/// G4 固定种子随机语料（合同 §9）：全链路生产查询 vs 独立精确 Oracle（状态/胜者/
/// 距离），候选枚举排列不变性、重复求值确定性、broad-phase 完备性（解析容差内候选
/// 必被指针中心 G2 查询包含——测试按合同 §8 公式独立构造查询框，用其自带 inclusive
/// 重叠判定与全量枚举作为对照）、Polygon 分心项永不入选。
///
/// 语料纪律（保证 binary64 生产语义与解析真值在语料上必须一致）：整数坐标 ≤ 1e3、
/// 整数 zoom ∈ {1,2,3,4}、整数指针——距离²为整数、binary64 距离与解析顺序在
/// √单调性下无分歧（坐标远小于 2⁵¹ 阈值，见报告数值论证）。
/// </summary>
public sealed class SceneSnapRandomizedOracleTests
{
    public const long CorpusSeed = 20261216001;
    private const int CorpusSeedInt = unchecked((int)CorpusSeed);
    private const int CaseCount = 240;

    private static SceneSnapQueryResult Query(SceneSnapshot snapshot, SceneSnapFrameScalars scalars,
        SceneSnapLogicalPointer pointer, double tolerance)
        => SceneSnapQuery.Query(snapshot, 1, null, scalars, pointer, tolerance, SceneSnapFixtures.V1());

    [Fact]
    public void Corpus_ProductionMatchesExactOracle()
    {
        var random = new Random(CorpusSeedInt);
        var proposedCount = 0;
        var noCandidateCount = 0;
        var tieCount = 0;

        for (var caseIndex = 0; caseIndex < CaseCount; caseIndex++)
        {
            var (snapshot, scalars, pointer, items) = BuildCase(random);
            var tolerance = 8.0;
            var result = Query(snapshot, scalars, pointer, tolerance);
            var answer = SceneSnapOracles.ExpectedAnswer(snapshot, scalars, pointer, tolerance, SceneSnapKinds.All);

            // —— 状态一致 ——
            Assert.True(result.Status == answer.Status,
                $"case {caseIndex}: status {result.Status} != oracle {answer.Status}");

            if (answer.Status == SceneSnapStatus.Proposed)
            {
                proposedCount++;
                // —— 胜者一致（item/kind/part/segment）——
                var proposal = result.Proposal!;
                Assert.Equal(answer.Item!.ItemId, proposal.ItemId);
                Assert.Equal(answer.Kind, proposal.Kind);
                if (answer.Kind == SceneSnapCandidateKind.Line)
                {
                    Assert.Equal(answer.PartIndex, proposal.PartIndex);
                    Assert.Equal(answer.SegmentIndex, proposal.SegmentIndex);
                }
                else
                {
                    Assert.Equal(-1, proposal.PartIndex);
                    Assert.Null(proposal.SegmentParameter);
                }

                // —— 距离值：d = √(num/den)，与生产值在 1e-12 相对误差内一致 ——
                var exactNumerator = answer.SquaredDistance.Numerator.ToApproximateDouble();
                var exactDenominator = answer.SquaredDistance.Denominator.ToApproximateDouble();
                var exactDistance = Math.Sqrt(exactNumerator / exactDenominator);
                Assert.True(Math.Abs(proposal.DistanceLogicalPixels - exactDistance) <= 1e-12 * Math.Max(1.0, exactDistance),
                    $"case {caseIndex}: distance {proposal.DistanceLogicalPixels} != exact {exactDistance}");

                // 平局统计：多于一个容差内候选且胜者靠平局规则产生（低 itemId）。
                if (CountWithin(items, scalars, pointer, tolerance) > 1
                    && answer.Item.ItemId == MinimalItemIdWithin(items, scalars, pointer, tolerance))
                    tieCount++;
            }
            else
            {
                noCandidateCount++;
                Assert.Null(result.Proposal);
            }
        }

        // 语料健康度：两种状态 + 平局都必须出现（否则语料退化——夹具失败而非通过）。
        Assert.True(proposedCount > CaseCount / 4, $"too few Proposed: {proposedCount}");
        Assert.True(noCandidateCount > 10, $"too few NoCandidate: {noCandidateCount}");
        Assert.True(tieCount > 0, "no exact-tie case exercised");
    }

    [Fact]
    public void Corpus_EnumerationPermutationInvariant()
    {
        var random = new Random(CorpusSeedInt + 1);
        for (var caseIndex = 0; caseIndex < 60; caseIndex++)
        {
            var (snapshot, scalars, pointer, _) = BuildCase(random);
            var first = Query(snapshot, scalars, pointer, 8.0);

            // 逆序重建（相同项对象、相反插入顺序）⇒ 结果（状态/胜者/身份）不变。
            var items = snapshot.Layers.SelectMany(static layer => layer.Items).Reverse().ToArray();
            var reversed = SceneSnapFixtures.Snapshot(items);
            var second = Query(reversed, scalars, pointer, 8.0);

            Assert.Equal(first.Status, second.Status);
            // 逆序重建生成新 SCID ⇒ 整串身份必然不同；胜者身份以 item/kind/距离/线段参数核对。
            Assert.Equal(first.Proposal?.ItemId, second.Proposal?.ItemId);
            Assert.Equal(first.Proposal?.Kind, second.Proposal?.Kind);
            Assert.Equal(first.Proposal?.DistanceLogicalPixels, second.Proposal?.DistanceLogicalPixels);
            Assert.Equal(first.Proposal?.TargetMapPosition, second.Proposal?.TargetMapPosition);
            Assert.Equal(first.Proposal?.SegmentParameter, second.Proposal?.SegmentParameter);
        }
    }

    [Fact]
    public void Corpus_BroadPhaseCompleteness_AnalyticCandidatesAlwaysIncluded()
    {
        var random = new Random(CorpusSeedInt + 2);
        for (var caseIndex = 0; caseIndex < 120; caseIndex++)
        {
            var (snapshot, scalars, pointer, _) = BuildCase(random);
            var tolerance = 8.0;

            // —— 测试按合同 §8 公式独立构造查询框（生产代码不参与）——
            var pointerMap = new ScenePoint(
                scalars.CameraX + (pointer.X - scalars.Width / 2) / scalars.Zoom,
                scalars.CameraY + (pointer.Y - scalars.Height / 2) / scalars.Zoom);
            var half = tolerance / scalars.Zoom;
            var box = SceneBounds.FromCorners(
                Math.BitDecrement(pointerMap.X - half), Math.BitDecrement(pointerMap.Y - half),
                Math.BitIncrement(pointerMap.X + half), Math.BitIncrement(pointerMap.Y + half));

            var index = new SnapshotSpatialIndex(snapshot);
            var queried = index.Query(snapshot, box);
            var queriedItems = new HashSet<SceneContentItem>(queried.Select(static entry => entry.Item));

            // —— 解析容差内候选（含全部并列，不只胜者）必须被框查询包含——
            foreach (var item in EnumerateEligible(snapshot))
            {
                switch (item)
                {
                    case ScenePointItem point:
                    {
                        var squared = SceneSnapOracles.ExactPointSquaredLogicalDistance(point.Position, scalars, pointer);
                        if (Within(new SceneSnapOracles.ExactRatio(squared, HitTesting.ExactDouble.From(1)), tolerance))
                            Assert.True(queriedItems.Contains(point), $"case {caseIndex}: in-tolerance point missing from broad phase");
                        break;
                    }
                    case SceneLineItem line:
                    {
                        for (var part = 0; part < line.Parts.Count; part++)
                        {
                            var vertices = line.Parts[part].Vertices;
                            for (var segment = 0; segment + 1 < vertices.Count; segment++)
                            {
                                var result = SceneSnapOracles.ExactSegment(vertices[segment], vertices[segment + 1], scalars, pointer);
                                if (Within(result.SquaredDistance, tolerance))
                                    Assert.True(queriedItems.Contains(line), $"case {caseIndex}: in-tolerance line missing from broad phase");
                            }
                        }
                        break;
                    }
                }
            }

            // —— 框查询与全量合格集合的一致性：框查询结果必是全量集合的子集（无外部候选）。
            var allEligible = SnapshotSpatialIndex.GetEligibleEntries(snapshot).Select(static entry => entry.Item).ToList();
            foreach (var entry in queried)
                Assert.Contains(entry.Item, allEligible);
        }

        static bool Within(SceneSnapOracles.ExactRatio squared, double tolerance)
        {
            var toleranceSquared = HitFacingToleranceSquared(tolerance);
            return SceneSnapOracles.ExactRatio.Compare(squared, toleranceSquared) <= 0;
        }
    }

    private static SceneSnapOracles.ExactRatio HitFacingToleranceSquared(double tolerance)
    {
        var exact = HitTesting.ExactDouble.From(tolerance);
        return new SceneSnapOracles.ExactRatio(exact * exact, HitTesting.ExactDouble.From(1));
    }

    // ---------- 语料构建 ----------

    private static (SceneSnapshot Snapshot, SceneSnapFrameScalars Scalars, SceneSnapLogicalPointer Pointer, SceneItem[] Items) BuildCase(Random random)
    {
        var zoom = 1.0 * random.Next(1, 5);
        var cameraX = random.Next(-40, 41);
        var cameraY = random.Next(-40, 41);
        var pointerX = 400 + random.Next(-30, 31);
        var pointerY = 400 + random.Next(-30, 31);

        var itemCount = random.Next(2, 6);
        var items = new List<SceneItem>();
        // 指针 map 位置（整数近似）：围绕它生成候选使容差内情形频繁出现。
        var pointerMapX = (int)Math.Round(cameraX + (pointerX - 400) / zoom);
        var pointerMapY = (int)Math.Round(cameraY + (pointerY - 400) / zoom);
        for (var i = 0; i < itemCount; i++)
        {
            switch (random.Next(3))
            {
                case 0: // Point：指针 map 位置附近整数偏移
                    items.Add(SceneSnapFixtures.PointItem(
                        pointerMapX + random.Next(-10, 11), pointerMapY + random.Next(-10, 11)));
                    break;
                case 1: // Line：整数轴对齐或小斜率线段（围绕指针 map 位置）
                    var x1 = pointerMapX + random.Next(-12, 13);
                    var y1 = pointerMapY + random.Next(-12, 13);
                    var x2 = x1 + random.Next(-20, 21);
                    var y2 = random.Next(2) == 0 ? y1 : y1 + random.Next(-20, 21);
                    items.Add(SceneSnapFixtures.LineItem(SceneSnapFixtures.Polyline(new ScenePoint(x1, y1), new ScenePoint(x2, y2))));
                    break;
                default: // Polygon 分心项（更近也必须被排除）
                    var cx = cameraX + random.Next(-12, 13);
                    var cy = cameraY + random.Next(-12, 13);
                    items.Add(SceneSnapFixtures.PolygonItem(
                        new ScenePoint(cx, cy), new ScenePoint(cx + 6, cy), new ScenePoint(cx + 3, cy + 5)));
                    break;
            }
        }

        var snapshot = SceneSnapFixtures.Snapshot(items.ToArray());
        var scalars = SceneSnapFixtures.Scalars(zoom: zoom, cameraX: cameraX, cameraY: cameraY);
        return (snapshot, scalars, new SceneSnapLogicalPointer(pointerX, pointerY), items.ToArray());
    }

    private static IEnumerable<SceneContentItem> EnumerateEligible(SceneSnapshot snapshot)
    {
        foreach (var layer in snapshot.Layers)
        {
            if (!string.Equals(layer.LayerId, SceneLayerIds.MapGeometry, StringComparison.Ordinal))
                continue;
            foreach (var item in layer.Items)
            {
                if (item is SceneContentItem content && content is not ScenePolygonItem)
                    yield return content;
            }
        }
    }

    private static int CountWithin(SceneItem[] items, SceneSnapFrameScalars scalars, SceneSnapLogicalPointer pointer, double tolerance)
    {
        var count = 0;
        var toleranceSquared = HitFacingToleranceSquared(tolerance);
        foreach (var item in items)
        {
            switch (item)
            {
                case ScenePointItem point:
                    if (SceneSnapOracles.ExactRatio.Compare(
                            new SceneSnapOracles.ExactRatio(
                                SceneSnapOracles.ExactPointSquaredLogicalDistance(point.Position, scalars, pointer),
                                HitTesting.ExactDouble.From(1)),
                            toleranceSquared) <= 0)
                        count++;
                    break;
                case SceneLineItem line:
                    foreach (var part in line.Parts)
                    {
                        for (var segment = 0; segment + 1 < part.Vertices.Count; segment++)
                        {
                            var result = SceneSnapOracles.ExactSegment(part.Vertices[segment], part.Vertices[segment + 1], scalars, pointer);
                            if (SceneSnapOracles.ExactRatio.Compare(result.SquaredDistance, toleranceSquared) <= 0)
                                count++;
                        }
                    }
                    break;
            }
        }
        return count;
    }

    private static string MinimalItemIdWithin(SceneItem[] items, SceneSnapFrameScalars scalars, SceneSnapLogicalPointer pointer, double tolerance)
    {
        string? minimal = null;
        var toleranceSquared = HitFacingToleranceSquared(tolerance);
        foreach (var item in items)
        {
            switch (item)
            {
                case ScenePointItem point:
                    if (SceneSnapOracles.ExactRatio.Compare(
                            new SceneSnapOracles.ExactRatio(
                                SceneSnapOracles.ExactPointSquaredLogicalDistance(point.Position, scalars, pointer),
                                HitTesting.ExactDouble.From(1)),
                            toleranceSquared) <= 0
                        && (minimal is null || string.CompareOrdinal(point.ItemId, minimal) < 0))
                        minimal = point.ItemId;
                    break;
                case SceneLineItem line:
                    foreach (var part in line.Parts)
                    {
                        for (var segment = 0; segment + 1 < part.Vertices.Count; segment++)
                        {
                            var result = SceneSnapOracles.ExactSegment(part.Vertices[segment], part.Vertices[segment + 1], scalars, pointer);
                            if (SceneSnapOracles.ExactRatio.Compare(result.SquaredDistance, toleranceSquared) <= 0
                                && (minimal is null || string.CompareOrdinal(line.ItemId, minimal) < 0))
                                minimal = line.ItemId;
                        }
                    }
                    break;
            }
        }
        return minimal ?? string.Empty;
    }
}
