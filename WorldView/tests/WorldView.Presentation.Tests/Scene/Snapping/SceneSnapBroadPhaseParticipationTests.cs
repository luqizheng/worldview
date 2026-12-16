using System;
using System.Collections.Generic;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Scene.Snapping;
using Xunit;

namespace WorldView.Presentation.Tests.Scene.Snapping;

/// <summary>
/// G4-IR-05 修复测试（R5）：G2 broad-phase 查询结果必须真实参与候选集构造
/// （带精确快照/项引用身份校验与一致性防御），未进 broad-phase 集的合格项仍按
/// 完备性证明「可证明容差外才跳过，否则一律评估」处理。验收断言：
/// 索引路径、fail-open（索引缺失）、同 SCID 不同实例（拒用索引 fail-open）
/// 三条路径在多场景下产生完全一致的结果（状态/胜者身份/距离/目标坐标），
/// 证明无假排除、评估集合语义与索引枚举顺序无关。
/// </summary>
public sealed class SceneSnapBroadPhaseParticipationTests
{
    private static SceneSnapQueryResult Query(SceneSnapshot snapshot, SnapshotSpatialIndex? index, double tolerance = 8.0)
        => SceneSnapQuery.Query(snapshot, 1, index, SceneSnapFixtures.Scalars(), SceneSnapFixtures.Center(), tolerance, SceneSnapFixtures.V1());

    private static void AssertIdentical(SceneSnapQueryResult first, SceneSnapQueryResult second, string because)
    {
        Assert.True(first.Status == second.Status, because);
        Assert.Equal(first.Proposal?.ItemId, second.Proposal?.ItemId);
        Assert.Equal(first.Proposal?.Kind, second.Proposal?.Kind);
        Assert.Equal(first.Proposal?.DistanceLogicalPixels, second.Proposal?.DistanceLogicalPixels);
        Assert.Equal(first.Proposal?.TargetMapPosition, second.Proposal?.TargetMapPosition);
        Assert.Equal(first.Proposal?.SegmentParameter, second.Proposal?.SegmentParameter);
        Assert.Equal(first.Proposal?.PartIndex, second.Proposal?.PartIndex);
        Assert.Equal(first.Proposal?.SegmentIndex, second.Proposal?.SegmentIndex);
    }

    private static SceneItem[] MixedItems() => new SceneItem[]
    {
        // 容差内胜者（Point，d = 4：pointerMap = 0，map x = 4）
        SceneSnapFixtures.PointItem(4, 0),
        // 容差外远 Point（broad-phase 框外 ⇒ 完备性证明排除路径）
        SceneSnapFixtures.PointItem(5000, 0),
        // 容差内 Line（d = 6，输给 Point）
        SceneSnapFixtures.LineItem(SceneSnapFixtures.Polyline(new ScenePoint(0, 6), new ScenePoint(10, 6))),
        // Polygon 分心项（永不产生候选，合同 §10）
        SceneSnapFixtures.PolygonItem(
            new ScenePoint(-2, -2), new ScenePoint(2, -2), new ScenePoint(0, 2)),
    };

    [Fact]
    public void Indexed_FailOpen_Missing_SameOutcomes()
    {
        var snapshot = SceneSnapFixtures.Snapshot(MixedItems());
        var index = new SnapshotSpatialIndex(snapshot);

        var viaIndex = Query(snapshot, index);
        var withoutIndex = Query(snapshot, null);

        Assert.Equal(SceneSnapStatus.Proposed, viaIndex.Status);
        AssertIdentical(viaIndex, withoutIndex, "indexed and fail-open paths must agree (winner scenario)");
        Assert.Equal(4.0, viaIndex.Proposal!.DistanceLogicalPixels);
        Assert.Equal(SceneSnapCandidateKind.Point, viaIndex.Proposal.Kind);
    }

    [Theory]
    [InlineData(8.0)]    // 有胜者
    [InlineData(2.0)]    // 全部界外 ⇒ 合法 NoCandidate（排除证明路径参与）
    [InlineData(double.MaxValue)] // toleranceMap 溢出 ⇒ 查询框不可表示 ⇒ 全量回退
    public void Indexed_FailOpen_SameOutcomes_AcrossScenarios(double tolerance)
    {
        var snapshot = SceneSnapFixtures.Snapshot(MixedItems());
        var index = new SnapshotSpatialIndex(snapshot);

        var viaIndex = Query(snapshot, index, tolerance);
        var withoutIndex = Query(snapshot, null, tolerance);

        AssertIdentical(viaIndex, withoutIndex, $"scenario tolerance={tolerance}");
    }

    [Fact]
    public void SameScidDifferentInstanceIndex_FailsOpen_ToIdenticalOutcome()
    {
        // 同 SCID、不同对象引用的索引绑定 ⇒ 拒用索引（G2 FIX-01 语义），
        // fail-open 到当前快照自身；结果必须与显式 null 索引一致——且 proposal 绝不
        // 引用其他快照实例的项。
        var items = MixedItems();
        var (first, second) = SceneSnapFixtures.SameIdentityDifferentInstances(items);
        var indexBoundToSecond = new SnapshotSpatialIndex(second);

        var queried = Query(first, indexBoundToSecond);
        var failOpen = Query(first, null);

        AssertIdentical(queried, failOpen, "same-SCID/different-instance must fail-open to identical outcome");
        Assert.Same(first, queried.Snapshot);
        Assert.Same(first, queried.Proposal!.Snapshot);
    }

    [Fact]
    public void EvaluationSet_DoesNotDependOnIndexEnumerationOrder()
    {
        // 相同项对象、相反插入顺序重建的快照：状态/胜者几何字段一致——
        // 评估集合语义与枚举顺序无关（严格比较器选胜者，合同 §5.5）。
        var items = MixedItems();
        var snapshotA = SceneSnapFixtures.Snapshot(items);
        var reversed = new SceneItem[items.Length];
        for (var i = 0; i < items.Length; i++)
            reversed[i] = items[items.Length - 1 - i];
        var snapshotB = SceneSnapFixtures.Snapshot(reversed);

        var resultA = Query(snapshotA, new SnapshotSpatialIndex(snapshotA));
        var resultB = Query(snapshotB, new SnapshotSpatialIndex(snapshotB));

        AssertIdentical(resultA, resultB, "insertion order must not affect outcome");
    }
}
