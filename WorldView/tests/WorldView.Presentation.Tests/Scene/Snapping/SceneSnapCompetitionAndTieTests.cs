using System;
using System.Collections.Generic;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Scene.Snapping;
using Xunit;

namespace WorldView.Presentation.Tests.Scene.Snapping;

/// <summary>
/// G4 竞争/平局/确定性测试（合同 §9）：Point/Line 竞争、精确等距平局、稳定身份
/// 排序、枚举排列不变性、重复求值确定性、Polygon 永不入选。
/// </summary>
public sealed class SceneSnapCompetitionAndTieTests
{
    private static SceneSnapQueryResult Query(
        SceneSnapshot snapshot, SceneSnapFrameScalars scalars, SceneSnapLogicalPointer pointer,
        double tolerance = 8.0, SceneSnapKinds kinds = SceneSnapKinds.All)
        => SceneSnapQuery.Query(snapshot, 1, null, scalars, pointer, tolerance, SceneSnapFixtures.V1(kinds));

    // ---------- Point / Line 竞争 ----------

    [Fact]
    public void Competition_LineCloserThanPoint_LineWins()
    {
        var scalars = SceneSnapFixtures.Scalars();
        var point = SceneSnapFixtures.PointItem(-4, 0); // d = 4
        var line = SceneSnapFixtures.LineItem(SceneSnapFixtures.Polyline(new ScenePoint(-10, -2), new ScenePoint(10, -2))); // d = 2
        var snapshot = SceneSnapFixtures.Snapshot(point, line);
        var result = Query(snapshot, scalars, SceneSnapFixtures.Center());

        Assert.Equal(SceneSnapStatus.Proposed, result.Status);
        Assert.Equal(SceneSnapCandidateKind.Line, result.Proposal!.Kind);
        Assert.Equal(2.0, result.Proposal.DistanceLogicalPixels);
    }

    [Fact]
    public void Competition_PointCloserThanLine_PointWins()
    {
        var scalars = SceneSnapFixtures.Scalars();
        var point = SceneSnapFixtures.PointItem(-1, 0); // d = 1
        var line = SceneSnapFixtures.LineItem(SceneSnapFixtures.Polyline(new ScenePoint(-10, -2), new ScenePoint(10, -2))); // d = 2
        var snapshot = SceneSnapFixtures.Snapshot(line, point);
        var result = Query(snapshot, scalars, SceneSnapFixtures.Center());

        Assert.Equal(SceneSnapStatus.Proposed, result.Status);
        Assert.Equal(SceneSnapCandidateKind.Point, result.Proposal!.Kind);
        Assert.Equal(1.0, result.Proposal.DistanceLogicalPixels);
    }

    /// <summary>精确等距：Point 先于 Line（合同 §5.4）——与 Oracle 平局规则一致。</summary>
    [Fact]
    public void Competition_ExactDistanceTie_PointBeatsLine()
    {
        var scalars = SceneSnapFixtures.Scalars();
        // Line 身份 ordinal 更低（控制身份 1），Point 更高（2）——平局规则仍让 Point 胜出。
        var point = SceneSnapFixtures.PointItemControlled(8, 0, SceneSnapFixtures.OrderedObjectIdentity2);
        var line = new SceneLineItem(
            SceneSnapFixtures.ControlledSource("river", SceneSnapFixtures.OrderedObjectIdentity1),
            new[] { SceneSnapFixtures.Polyline(new ScenePoint(8, -8), new ScenePoint(8, 8)) },
            new SceneStyle(null, new SceneColor(0, 90, 200, 255), 1.0, 0));
        var snapshot = SceneSnapFixtures.Snapshot(point, line);
        var result = Query(snapshot, scalars, SceneSnapFixtures.Center());

        Assert.Equal(SceneSnapStatus.Proposed, result.Status);
        Assert.Equal(SceneSnapCandidateKind.Point, result.Proposal!.Kind);
        Assert.Equal(8.0, result.Proposal.DistanceLogicalPixels);
    }

    /// <summary>同 kind 精确等距：ItemId ordinal 升序破平局（合同 §5.5），与插入顺序无关。</summary>
    [Fact]
    public void Competition_PointTie_LowerItemIdOrdinalWins_RegardlessOfInsertionOrder()
    {
        var scalars = SceneSnapFixtures.Scalars();
        var low = SceneSnapFixtures.PointItemControlled(-8, 0, SceneSnapFixtures.OrderedObjectIdentity1);
        var high = SceneSnapFixtures.PointItemControlled(8, 0, SceneSnapFixtures.OrderedObjectIdentity2);

        var forward = SceneSnapFixtures.Snapshot(low, high);
        var backward = SceneSnapFixtures.Snapshot(high, low);
        var resultForward = Query(forward, scalars, SceneSnapFixtures.Center());
        var resultBackward = Query(backward, scalars, SceneSnapFixtures.Center());

        Assert.Equal(SceneSnapStatus.Proposed, resultForward.Status);
        Assert.Equal(SceneSnapStatus.Proposed, resultBackward.Status);
        Assert.Equal(low.ItemId, resultForward.Proposal!.ItemId);
        Assert.Equal(low.ItemId, resultBackward.Proposal!.ItemId);
        Assert.Equal(resultForward.Proposal!.DistanceLogicalPixels, resultBackward.Proposal!.DistanceLogicalPixels);
    }

    // ---------- 枚举排列不变性与确定性 ----------

    [Fact]
    public void Enumeration_PermutationInvariant_SameWinnerAndIdentity()
    {
        var scalars = SceneSnapFixtures.Scalars();
        var point = SceneSnapFixtures.PointItem(-3, 4);   // d = 5
        var line = SceneSnapFixtures.LineItem(
            SceneSnapFixtures.Polyline(new ScenePoint(-10, 4), new ScenePoint(10, 4))); // d = 4
        var polygon = SceneSnapFixtures.PolygonItem(
            new ScenePoint(-5, -5), new ScenePoint(5, -5), new ScenePoint(0, -10)); // 分心项（更近但被排除）

        // 两种构建：单项层 vs 多项层 + 层序对调。
        var flat = SceneSnapFixtures.Snapshot(polygon, line, point);
        var layered = SceneSnapFixtures.SnapshotLayers(
            new SceneLayer(SceneLayerIds.MapGeometry, 2, new SceneItem[] { point }),
            new SceneLayer(SceneLayerIds.MapGeometry, 1, new SceneItem[] { line, polygon }));

        var resultFlat = Query(flat, scalars, SceneSnapFixtures.Center());
        var resultLayered = Query(layered, scalars, SceneSnapFixtures.Center());

        Assert.Equal(SceneSnapStatus.Proposed, resultFlat.Status);
        Assert.Equal(SceneSnapCandidateKind.Line, resultFlat.Proposal!.Kind); // d=4 胜 Point d=5；Polygon 永不竞争
        Assert.Equal(resultFlat.Proposal!.DistanceLogicalPixels, resultLayered.Proposal!.DistanceLogicalPixels);
        Assert.Equal(resultFlat.Proposal!.ItemId, resultLayered.Proposal!.ItemId);
        Assert.Equal(resultFlat.Proposal!.TargetMapPosition, resultLayered.Proposal!.TargetMapPosition);
        Assert.Equal(resultFlat.Proposal!.SegmentParameter, resultLayered.Proposal!.SegmentParameter);
        Assert.Equal(4.0, resultFlat.Proposal.DistanceLogicalPixels);
    }

    [Fact]
    public void RepeatedEvaluation_Deterministic()
    {
        var scalars = SceneSnapFixtures.Scalars();
        var snapshot = SceneSnapFixtures.Snapshot(
            SceneSnapFixtures.PointItem(-3, 4),
            SceneSnapFixtures.LineItem(SceneSnapFixtures.Polyline(new ScenePoint(390, 404), new ScenePoint(410, 404))));

        var first = Query(snapshot, scalars, SceneSnapFixtures.Center());
        var second = Query(snapshot, scalars, SceneSnapFixtures.Center());
        var third = SceneSnapQuery.Query(snapshot, 1, null, scalars, SceneSnapFixtures.Center(), 8.0, SceneSnapFixtures.V1());

        Assert.Equal(first.Status, second.Status);
        Assert.Equal(first.Proposal!.Identity, second.Proposal!.Identity);
        Assert.Equal(first.Proposal.DistanceLogicalPixels, second.Proposal.DistanceLogicalPixels);
        Assert.Equal(first.Proposal.SegmentParameter, second.Proposal.SegmentParameter);
        Assert.Equal(first.Proposal!.Identity, third.Proposal!.Identity);
    }

    // ---------- Polygon 永不入选（合同 §10 绑定产品决定）----------

    [Fact]
    public void Polygon_VertexExactlyAtPointer_IsNotAPointTarget()
    {
        var scalars = SceneSnapFixtures.Scalars();
        // Polygon 顶点恰在指针处（若顶点被重分类为 Point 目标则 d=0 Proposed）；
        // 唯一的合法 Point 目标在 d=7 处。
        var polygon = SceneSnapFixtures.PolygonItem(
            new ScenePoint(0, 0), new ScenePoint(7, 0), new ScenePoint(0, 7)); // 顶点 (0,0) 正对指针
        var point = SceneSnapFixtures.PointItem(7, 0); // d = 7
        var snapshot = SceneSnapFixtures.Snapshot(polygon, point);
        var result = Query(snapshot, scalars, SceneSnapFixtures.Center());

        Assert.Equal(SceneSnapStatus.Proposed, result.Status);
        Assert.Equal(SceneSnapCandidateKind.Point, result.Proposal!.Kind);
        Assert.Equal(7.0, result.Proposal.DistanceLogicalPixels);
        Assert.NotEqual(polygon.ItemId, result.Proposal.ItemId);
    }

    [Fact]
    public void Polygon_EdgeThroughPointer_IsNotALineTarget()
    {
        var scalars = SceneSnapFixtures.Scalars();
        // Polygon 边横穿指针位置（若边被重分类为 Line 目标则 d=0 Proposed）；无其他目标。
        var polygon = SceneSnapFixtures.PolygonItem(
            new ScenePoint(-20, 0), new ScenePoint(20, 0), new ScenePoint(0, 20));
        var snapshot = SceneSnapFixtures.Snapshot(polygon);
        var result = Query(snapshot, scalars, SceneSnapFixtures.Center());

        Assert.Equal(SceneSnapStatus.NoCandidate, result.Status);
        Assert.Null(result.Proposal);
    }

    [Fact]
    public void Polygon_RingNeverDecomposedIntoSyntheticCandidates()
    {
        var scalars = SceneSnapFixtures.Scalars();
        // 环上多个顶点/边都落在容差内——它们都不是候选（合成分解禁止，合同 §10）。
        var polygon = SceneSnapFixtures.PolygonItem(
            new ScenePoint(-4, 0), new ScenePoint(4, 0), new ScenePoint(0, 4));
        var snapshot = SceneSnapFixtures.Snapshot(polygon);
        var result = Query(snapshot, scalars, SceneSnapFixtures.Center());

        Assert.Equal(SceneSnapStatus.NoCandidate, result.Status);
        var answer = SceneSnapOracles.ExpectedAnswer(snapshot, scalars, SceneSnapFixtures.Center(), 8.0, SceneSnapKinds.All);
        Assert.Equal(SceneSnapStatus.NoCandidate, answer.Status);
        Assert.Equal(0, answer.CandidateCount);
    }
}
