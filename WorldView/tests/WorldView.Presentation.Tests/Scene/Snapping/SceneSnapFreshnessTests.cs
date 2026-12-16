using System;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Scene.Snapping;
using Xunit;

namespace WorldView.Presentation.Tests.Scene.Snapping;

/// <summary>
/// G4 新鲜度/身份与请求契约测试（合同 §4/§7）：信封身份字段回声、snapshot 引用 /
/// ContentIdentity / ViewportGeneration / PolicyVersion 不匹配语义、InvalidRequest
/// 异常契约、proposal 非持久化性质（仅临时建议）。
/// </summary>
public sealed class SceneSnapFreshnessTests
{
    private static SceneSnapQueryResult Query(
        SceneSnapshot snapshot, SceneSnapFrameScalars scalars, SceneSnapLogicalPointer pointer,
        double tolerance = 8.0, long generation = 1, SceneSnapPolicy? policy = null)
        => SceneSnapQuery.Query(snapshot, generation, null, scalars, pointer, tolerance, policy ?? SceneSnapFixtures.V1());

    // ---------- 信封身份回声 ----------

    [Fact]
    public void ProposedResult_CarriesCompleteFreshnessIdentity()
    {
        var scalars = SceneSnapFixtures.Scalars(zoom: 2);
        var snapshot = SceneSnapFixtures.Snapshot(SceneSnapFixtures.PointItem(-4, 0));
        var result = Query(snapshot, scalars, SceneSnapFixtures.Center(), tolerance: 8.0, generation: 77);

        Assert.Equal(SceneSnapStatus.Proposed, result.Status);
        Assert.Same(snapshot, result.Snapshot);                                  // 精确引用回声（§7）
        Assert.Equal(snapshot.ContentIdentity, result.ContentIdentity);
        Assert.Equal(77, result.ViewportGeneration);
        Assert.Equal(SceneSnapPolicy.V1Version, result.PolicyVersion);
        Assert.Equal(SceneSnapKinds.All, result.EnabledKinds);
        Assert.Equal(2.0, result.Zoom);
        Assert.Equal(8.0, result.ToleranceLogicalPixels);
        Assert.Equal(SceneSnapFixtures.Center(), result.PointerLogical);
        Assert.Equal(new ScenePoint(0, 0), result.PointerMapPosition);           // cam=(0,0)、指针居中 ⇒ map (0,0)

        var proposal = result.Proposal!;
        Assert.Equal(snapshot.ContentIdentity, proposal.ContentIdentity);
        Assert.Equal(77, proposal.ViewportGeneration);
        Assert.Equal(SceneSnapPolicy.V1Version, proposal.PolicyVersion);
        Assert.StartsWith(SceneSnapPolicy.V1Version + "|SCID/2:", proposal.Identity);
        Assert.Contains("|point|", proposal.Identity);
    }

    // ---------- ViewportGeneration 不匹配 ----------

    [Fact]
    public void GenerationAdvancement_ProposalCarriesStaleGeneration_ConsumerDetects()
    {
        var scalars = SceneSnapFixtures.Scalars();
        var snapshot = SceneSnapFixtures.Snapshot(SceneSnapFixtures.PointItem(0, 0));
        var stale = Query(snapshot, scalars, SceneSnapFixtures.Center(), generation: 7);
        var fresh = Query(snapshot, scalars, SceneSnapFixtures.Center(), generation: 8);

        // 同一快照、代已推进：proposal 的代字段不再匹配新帧 ⇒ 消费方必须重查（§7）。
        Assert.NotEqual(fresh.ViewportGeneration, stale.Proposal!.ViewportGeneration);
        Assert.Equal(7, stale.Proposal.ViewportGeneration);
        Assert.Equal(8, fresh.Proposal!.ViewportGeneration);
        // 内容未变 ⇒ 胜者与目标一致（只有代回声不同）。
        Assert.Equal(stale.Proposal.ItemId, fresh.Proposal.ItemId);
        Assert.Equal(stale.Proposal.TargetMapPosition, fresh.Proposal.TargetMapPosition);
    }

    // ---------- 快照引用 / ContentIdentity 不匹配 ----------

    [Fact]
    public void SnapshotChange_NewContentIdentity_ProposalStale()
    {
        var scalars = SceneSnapFixtures.Scalars();
        var oldScene = SceneSnapFixtures.Snapshot(SceneSnapFixtures.PointItem(0, 0));
        var newScene = SceneSnapFixtures.Snapshot(SceneSnapFixtures.PointItem(0, 0)); // 内容相同、SCID 不同（新 mapId）

        var staleProposal = Query(oldScene, scalars, SceneSnapFixtures.Center()).Proposal!;
        Assert.False(ReferenceEquals(staleProposal.Snapshot, newScene));
        Assert.NotEqual(newScene.ContentIdentity, staleProposal.ContentIdentity);
    }

    /// <summary>同 SCID、不同实例：ContentIdentity 相等但引用不同——新鲜度必须核对精确引用（§7）。</summary>
    [Fact]
    public void SameIdentityDifferentInstances_ReferenceEqualityRequired()
    {
        var scalars = SceneSnapFixtures.Scalars();
        var (first, second) = SceneSnapFixtures.SameIdentityDifferentInstances(
            new SceneItem[] { SceneSnapFixtures.PointItem(0, 0) });

        var proposalFromFirst = Query(first, scalars, SceneSnapFixtures.Center()).Proposal!;
        Assert.Equal(second.ContentIdentity, proposalFromFirst.ContentIdentity);   // SCID 相等
        Assert.False(ReferenceEquals(proposalFromFirst.Snapshot, second));          // 引用不同 ⇒ 失效
        Assert.True(ReferenceEquals(proposalFromFirst.Snapshot, first));            // 与源帧引用一致
    }

    // ---------- PolicyVersion 不匹配 ----------

    [Fact]
    public void UnsupportedPolicyVersion_IsInvalidRequest()
    {
        var scalars = SceneSnapFixtures.Scalars();
        var snapshot = SceneSnapFixtures.Snapshot(SceneSnapFixtures.PointItem(0, 0));
        Assert.Throws<ArgumentException>(
            () => Query(snapshot, scalars, SceneSnapFixtures.Center(), policy: new SceneSnapPolicy("other-policy/v9", SceneSnapKinds.All)));
    }

    [Fact]
    public void NullPolicy_IsInvalidRequest()
    {
        var scalars = SceneSnapFixtures.Scalars();
        var snapshot = SceneSnapFixtures.Snapshot(SceneSnapFixtures.PointItem(0, 0));
        Assert.Throws<ArgumentNullException>(
            () => SceneSnapQuery.Query(snapshot, 1, null, scalars, SceneSnapFixtures.Center(), 8.0, null!));
    }

    [Fact]
    public void EmptyKindsPolicy_IsInvalidRequest()
    {
        Assert.Throws<ArgumentException>(() => new SceneSnapPolicy(SceneSnapPolicy.V1Version, SceneSnapKinds.None));
        Assert.Throws<ArgumentException>(() => new SceneSnapPolicy(SceneSnapPolicy.V1Version, (SceneSnapKinds)0x8));
    }

    // ---------- InvalidRequest：指针与容差 ----------

    [Theory]
    [InlineData(double.NaN, 400)]
    [InlineData(400, double.NaN)]
    [InlineData(double.PositiveInfinity, 400)]
    [InlineData(400, double.NegativeInfinity)]
    public void NonFinitePointer_IsInvalidRequest(double x, double y)
    {
        var scalars = SceneSnapFixtures.Scalars();
        var snapshot = SceneSnapFixtures.Snapshot(SceneSnapFixtures.PointItem(0, 0));
        Assert.Throws<ArgumentException>(
            () => Query(snapshot, scalars, new SceneSnapLogicalPointer(x, y)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.NegativeInfinity)]
    public void InvalidTolerance_IsInvalidRequest(double tolerance)
    {
        var scalars = SceneSnapFixtures.Scalars();
        var snapshot = SceneSnapFixtures.Snapshot(SceneSnapFixtures.PointItem(0, 0));
        Assert.Throws<ArgumentException>(
            () => Query(snapshot, scalars, SceneSnapFixtures.Center(), tolerance: tolerance));
    }

    [Fact]
    public void PositiveInfinityTolerance_IsInvalidRequest()
    {
        var scalars = SceneSnapFixtures.Scalars();
        var snapshot = SceneSnapFixtures.Snapshot(SceneSnapFixtures.PointItem(0, 0));
        Assert.Throws<ArgumentException>(
            () => Query(snapshot, scalars, SceneSnapFixtures.Center(), tolerance: double.PositiveInfinity));
    }

    // ---------- proposal 的临时性质（非 Domain / 非持久化）----------

    [Fact]
    public void Proposal_IsInteractionScopedValue_InteractionIdentityNotDomainIdentity()
    {
        // 身份编码含 SCID + 代 + policy：同一交互可重现，但不含任何 Domain 身份概念
        // （RevisionId/ObjectIdentityId 只经 ItemId 派生段出现，编码为交互作用域）。
        var scalars = SceneSnapFixtures.Scalars();
        var snapshot = SceneSnapFixtures.Snapshot(SceneSnapFixtures.PointItem(0, 0));
        var proposal = Query(snapshot, scalars, SceneSnapFixtures.Center()).Proposal!;

        Assert.StartsWith(SceneSnapPolicy.V1Version + "|SCID/2:", proposal.Identity);
        Assert.EndsWith("|point|x:" + BitConverter.DoubleToUInt64Bits(0).ToString("X16") + "|y:" + BitConverter.DoubleToUInt64Bits(0).ToString("X16"), proposal.Identity);
        // 源身份字段完整保留在 proposal 上（合同 §4），但不参与身份以外的任何 Domain 语义。
        Assert.Equal(snapshot.Layers[0].Items[0].ItemId, proposal.ItemId);
    }
}
