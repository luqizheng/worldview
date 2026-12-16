using System;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Scene.Snapping;
using Xunit;

namespace WorldView.Presentation.Tests.Scene.Snapping;

/// <summary>
/// G4-IR-02 修复对抗性测试（合同 §9：「高精度 oracle 排序与 binary64 排序分歧 ⇒ 必须
/// Indeterminate」；§8：「不可证明的候选排序必须返回 Indeterminate，绝不把未决 binary64
/// 平局伪造成已证精确平局」）。
///
/// 构造情形（独立复审 G4-IR-02 指定的两类证据 + 对照组）：
/// (a) binary64 平局/排序与精确序相反，且破平局键偏向较远者 ⇒ 必须 Indeterminate；
/// (a′) 同一几何、破平局键与精确序一致 ⇒ 已决平局仍 Proposed（§5.4–5.5 平局规则可达）；
/// (b) 容差边界分类歧义（binary64 含入为 inclusive、精确值在容差外）⇒ 必须 Indeterminate；
/// (b′) 精确 = fl = 容差（真正在界上）⇒ inclusive Proposed（§6 边界语义）；
/// (c) 良构分离对照 ⇒ Proposed。
/// </summary>
public sealed class SceneSnapNumericDisagreementTests
{
    private static SceneSnapQueryResult Query(SceneSnapshot snapshot, SceneSnapLogicalPointer pointer, double tolerance = 8.0)
        => SceneSnapQuery.Query(snapshot, 1, null, SceneSnapFixtures.Scalars(), pointer, tolerance, SceneSnapFixtures.V1());

    // ---------- (a) binary64 平局 × 精确序相反 × 破平局键偏向较远者 ----------

    [Fact]
    public void Binary64Tie_ExactOrderReversedByKey_MustBeIndeterminate()
    {
        // 复审指定形状：width 800、camera 0、zoom 1、pointer X=400，比较 map x=1 与
        // x=BitIncrement(1)。binary64 变换 400 + x 把两者都舍入到 401（2⁻⁵² ≪ ulp(401)/2）
        // ⇒ binary64 距离相等（平局）；精确距离 1 与 (1+2⁻⁵²) 可分辨（较近者严格更近）。
        // ItemId ordinal 破平局键偏向较远点（identity1 < identity2）⇒ 修复前实现把
        // 较远点当胜者返回——oracle 分歧 ⇒ 合同要求 Indeterminate。
        var farther = SceneSnapFixtures.PointItemControlled(Math.BitIncrement(1), 0, SceneSnapFixtures.OrderedObjectIdentity1);
        var nearer = SceneSnapFixtures.PointItemControlled(1, 0, SceneSnapFixtures.OrderedObjectIdentity2);
        var snapshot = SceneSnapFixtures.Snapshot(farther, nearer);

        var result = Query(snapshot, SceneSnapFixtures.Center());

        Assert.Equal(SceneSnapStatus.Indeterminate, result.Status);
        Assert.Null(result.Proposal);
    }

    // ---------- (a′) 同一几何、破平局键与精确序一致 ⇒ 已决平局仍 Proposed ----------

    [Fact]
    public void Binary64Tie_ExactOrderMatchesKey_ReturnsExactWinner()
    {
        // 与 (a) 相同的几何，仅交换身份：破平局键选中的正是精确更近者。
        // 生产端能证明「所呈现的 binary64 平局胜者 = 精确胜者」⇒ Proposed（§5.4–5.5）。
        var nearer = SceneSnapFixtures.PointItemControlled(1, 0, SceneSnapFixtures.OrderedObjectIdentity1);
        var farther = SceneSnapFixtures.PointItemControlled(Math.BitIncrement(1), 0, SceneSnapFixtures.OrderedObjectIdentity2);
        var snapshot = SceneSnapFixtures.Snapshot(farther, nearer);

        var result = Query(snapshot, SceneSnapFixtures.Center());

        Assert.Equal(SceneSnapStatus.Proposed, result.Status);
        Assert.Equal(nearer.ItemId, result.Proposal!.ItemId);
        Assert.Equal(1.0, result.Proposal.DistanceLogicalPixels);
    }

    // ---------- (b) 容差边界分类歧义 ----------

    [Fact]
    public void ToleranceBoundary_Binary64InclusiveButExactOutside_MustBeIndeterminate()
    {
        // pointerMap = 0、map x = 8 + 2⁻⁴⁵：精确逻辑位置 408 + 2⁻⁴⁵ ⇒ 精确距离
        // 8 + 2⁻⁴⁵ &gt; 容差 8；binary64 变换舍入到 408（2⁻⁴⁵ = 半 ulp(408)，ulp = 2⁻⁴⁴，
        // 408 尾数偶 ⇒ ties-to-even 向下）⇒ fl 距离恰为 8，按 §5.3 inclusive 语义在容差内。
        // 分类分歧（binary64 内 / 精确外）⇒ Indeterminate。
        var boundary = SceneSnapFixtures.PointItem(8 + Math.Pow(2, -45), 0);
        var snapshot = SceneSnapFixtures.Snapshot(boundary);

        var result = Query(snapshot, SceneSnapFixtures.Center());

        Assert.Equal(SceneSnapStatus.Indeterminate, result.Status);
        Assert.Null(result.Proposal);
    }

    // ---------- (b′) 精确在界上（exact = fl = 8）⇒ inclusive Proposed ----------

    [Fact]
    public void ToleranceBoundary_ExactOnBoundary_InclusiveProposed()
    {
        var snapshot = SceneSnapFixtures.Snapshot(SceneSnapFixtures.PointItem(8, 0));
        var result = Query(snapshot, SceneSnapFixtures.Center());

        Assert.Equal(SceneSnapStatus.Proposed, result.Status);
        Assert.Equal(8.0, result.Proposal!.DistanceLogicalPixels);
    }

    // ---------- (c) 良构分离对照 ----------

    [Fact]
    public void WellSeparated_ControlRemainsProposed()
    {
        var snapshot = SceneSnapFixtures.Snapshot(SceneSnapFixtures.PointItem(4, 0));
        var result = Query(snapshot, SceneSnapFixtures.Center());

        Assert.Equal(SceneSnapStatus.Proposed, result.Status);
        Assert.Equal(4.0, result.Proposal!.DistanceLogicalPixels);
    }

    [Fact]
    public void WellSeparated_AllOutside_ControlRemainsNoCandidate()
    {
        var snapshot = SceneSnapFixtures.Snapshot(SceneSnapFixtures.PointItem(396, 0));
        var result = Query(snapshot, SceneSnapFixtures.Center(), tolerance: 2.0);

        Assert.Equal(SceneSnapStatus.NoCandidate, result.Status);
        Assert.Null(result.Proposal);
    }

    // ---------- (b″) 一致界外对照：fl 与精确都在界外 ⇒ NoCandidate（不误报歧义）----------

    [Fact]
    public void ToleranceBoundary_BothOutside_ConsistentNoCandidate()
    {
        // x = 8 + 2⁻⁴³：精确 L = 408 + 2⁻⁴³ 可精确表示 ⇒ fl 距离 8 + 2⁻⁴³（fl 外），
        // 精确距离相同（外）⇒ 分类一致 ⇒ 合法 NoCandidate（歧义检测不得扩大化）。
        // （注：单轴点目标的「fl 外/精确内」方向被舍入到最近排除——精确 &lt; 8 ⇒
        // |L − 408| &lt; 半 ulp ⇒ fl 必舍入到 408 ⇒ fl 距离 = 8（界内）；
        // 反向歧义只能经多候选平局 + 边界组合产生，由 (a)/(b) 覆盖。）
        var outside = SceneSnapFixtures.PointItem(8 + Math.Pow(2, -43), 0);
        var snapshot = SceneSnapFixtures.Snapshot(outside);

        var result = Query(snapshot, SceneSnapFixtures.Center());

        Assert.Equal(SceneSnapStatus.NoCandidate, result.Status);
        Assert.Null(result.Proposal);
    }
}
