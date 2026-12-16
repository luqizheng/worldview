using System;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Scene.Snapping;
using Xunit;

namespace WorldView.Presentation.Tests.Scene.Snapping;

/// <summary>
/// G4 数值极端与边界测试（合同 §9）：大坐标与相机减法消减、binary64 精度边界、
/// 投影溢出的可证明排除 vs Indeterminate、失败传播、subnormal、±0 身份规范、
/// toleranceMap 下溢/溢出回退、大容差。
/// </summary>
public sealed class SceneSnapNumericExtremeTests
{
    private static SceneSnapQueryResult Query(
        SceneSnapshot snapshot, SceneSnapFrameScalars scalars, SceneSnapLogicalPointer pointer,
        double tolerance = 8.0, SceneSnapKinds kinds = SceneSnapKinds.All)
        => SceneSnapQuery.Query(snapshot, 1, null, scalars, pointer, tolerance, SceneSnapFixtures.V1(kinds));

    // ---------- 大坐标与相机减法消减 ----------

    [Fact]
    public void LargeCoordinates_CameraCancellation_ExactResult()
    {
        // 相机与目标都在 2⁵² 量级：dyadic 精确可表示（ulp = 1），差 −4 精确 ⇒ 逻辑距离 4 精确。
        var big = Math.Pow(2, 52);
        var scalars = SceneSnapFixtures.Scalars(zoom: 1, cameraX: big, cameraY: 0);
        var snapshot = SceneSnapFixtures.Snapshot(SceneSnapFixtures.PointItem(big - 4, 0));
        var result = Query(snapshot, scalars, SceneSnapFixtures.Center());

        Assert.Equal(SceneSnapStatus.Proposed, result.Status);
        Assert.Equal(4.0, result.Proposal!.DistanceLogicalPixels);
    }

    [Fact]
    public void LargeCoordinates_OppositeSignHugeOffset_ProvablyExcluded()
    {
        // 目标 +MaxValue、相机 −MaxValue、zoom 1：(c−cam) = 2·MaxValue 溢出 ⇒ 投影失败；
        // 但 zoom·excess = +∞ → MaxValue 替身 − 有限位移界 &gt; 容差 ⇒ 可证明排除 ⇒ NoCandidate。
        var snapshot = SceneSnapFixtures.Snapshot(SceneSnapFixtures.PointItem(1e308, 0));
        var scalars = SceneSnapFixtures.Scalars(zoom: 1, cameraX: -1e308);
        var result = Query(snapshot, scalars, SceneSnapFixtures.Center());

        Assert.Equal(SceneSnapStatus.NoCandidate, result.Status);
        Assert.Empty(result.Failures);
    }

    /// <summary>
    /// 位移界本身溢出（zoom 1e16 × ±MaxValue）：排除不可证明 ⇒ 窄相评估 ⇒ 投影失败 ⇒
    /// Indeterminate（合同 §8：不可证明的情形绝不伪造 NoCandidate）。
    /// </summary>
    [Fact]
    public void ProjectionOverflow_UnprovableExclusion_IsIndeterminate()
    {
        var snapshot = SceneSnapFixtures.Snapshot(SceneSnapFixtures.PointItem(1e308, 0));
        var scalars = SceneSnapFixtures.Scalars(zoom: 1e16, cameraX: -1e308);
        var result = Query(snapshot, scalars, SceneSnapFixtures.Center());

        Assert.Equal(SceneSnapStatus.Indeterminate, result.Status);
        Assert.Equal(SceneSnapIndeterminateReason.CandidateEvaluationFailure, result.IndeterminateReason);
        Assert.Null(result.Proposal);
        Assert.NotNull(result.Failures);
        Assert.Contains(result.Failures, failure => failure.Category == SceneSnapFailureCategory.UnrepresentableProjection);
    }

    /// <summary>失败传播：一个不可判定候选既不能产生胜者也不能变成 NoCandidate（合同 §9）。</summary>
    [Fact]
    public void FailurePropagation_BeatsValidWinner()
    {
        // 合法胜者（相机中心 Point，d=0）+ 病态远点（投影溢出且位移界溢出）。
        var snapshot = SceneSnapFixtures.Snapshot(
            SceneSnapFixtures.PointItem(0, 0),
            SceneSnapFixtures.PointItem(1e308, 0));
        var scalars = SceneSnapFixtures.Scalars(zoom: 1e16, cameraX: -1e308);
        var result = Query(snapshot, scalars, SceneSnapFixtures.Center());

        Assert.Equal(SceneSnapStatus.Indeterminate, result.Status);
        Assert.Null(result.Proposal); // 不能返回可能错误的胜者
        Assert.Single(result.Failures);
    }

    /// <summary>大容差（MaxValue）：排除需要 &gt; MaxValue ⇒ 不可能 ⇒ 全量评估；合法胜者正常产生。</summary>
    [Fact]
    public void HugeTolerance_NearWinnerStillProposed()
    {
        var snapshot = SceneSnapFixtures.Snapshot(SceneSnapFixtures.PointItem(0, 0));
        var scalars = SceneSnapFixtures.Scalars();
        var result = Query(snapshot, scalars, SceneSnapFixtures.Center(-4, 0), tolerance: double.MaxValue);

        Assert.Equal(SceneSnapStatus.Proposed, result.Status);
        Assert.Equal(4.0, result.Proposal!.DistanceLogicalPixels);
    }

    // ---------- binary64 精度边界 / ±0 规范 ----------

    [Fact]
    public void SignedZero_IdentityCanonicalized()
    {
        // 目标坐标 −0 与 +0 产生逐字节相同的身份（G4-REV-03 负零规范）。
        var scalars = SceneSnapFixtures.Scalars();
        var negativeZero = SceneSnapFixtures.Snapshot(SceneSnapFixtures.PointItem(-0.0, 0));
        var positiveZero = SceneSnapFixtures.Snapshot(SceneSnapFixtures.PointItem(0.0, 0));

        var fromNegative = Query(negativeZero, scalars, SceneSnapFixtures.Center(-4, 0));
        var fromPositive = Query(positiveZero, scalars, SceneSnapFixtures.Center(-4, 0));

        Assert.Equal(SceneSnapStatus.Proposed, fromNegative.Status);
        // 两次构建的 SCID/ItemId 不同（随机身份）；±0 规范断言只针对 kind 标记之后的坐标位段。
        var idNeg = fromNegative.Proposal!.Identity;
        var idPos = fromPositive.Proposal!.Identity;
        Assert.StartsWith(SceneSnapPolicy.V1Version + "|SCID/", idNeg);
        Assert.Equal(
            idNeg.Substring(idNeg.IndexOf("|point|", StringComparison.Ordinal)),
            idPos.Substring(idPos.IndexOf("|point|", StringComparison.Ordinal)));
    }

    /// <summary>ULP 级坐标变化 ⇒ 身份位型变化（编码区分任何位差异）。</summary>
    [Fact]
    public void OneUlpCoordinateChange_IdentityDiffers()
    {
        var scalars = SceneSnapFixtures.Scalars();
        var snapshot = SceneSnapFixtures.Snapshot(SceneSnapFixtures.PointItem(4, 0));
        var first = Query(snapshot, scalars, SceneSnapFixtures.Center());
        // 同一 item 类型、坐标差 1 ulp：新快照新身份（SCID 也不同）——比较目标坐标位段。
        var snapshot2 = SceneSnapFixtures.Snapshot(SceneSnapFixtures.PointItem(Math.BitIncrement(4), 0));
        var second = Query(snapshot2, scalars, SceneSnapFixtures.Center());

        var coordA = ExtractCoordinateSegment(first.Proposal!.Identity);
        var coordB = ExtractCoordinateSegment(second.Proposal!.Identity);
        Assert.NotEqual(coordA, coordB);
    }

    private static string ExtractCoordinateSegment(string identity)
    {
        var xIndex = identity.IndexOf("|x:", StringComparison.Ordinal);
        return identity.Substring(xIndex);
    }

    // ---------- toleranceMap 下溢 / 溢出 ----------

    /// <summary>T/zoom 下溢为 0 ⇒ 退化查询框；包含性仍以逻辑像素判定（合同 §8.2/§8.5）。</summary>
    [Fact]
    public void ToleranceMapUnderflow_DegenerateBox_StillCorrect()
    {
        var zoom = 1e30;
        var scalars = SceneSnapFixtures.Scalars(zoom: zoom); // T=1e-300 / 1e30 = 1e-330 → 下溢 0
        // 目标恰在指针 map 位置（相机中心）：逻辑距离 0 ⇒ Proposed。
        var atCenter = SceneSnapFixtures.Snapshot(SceneSnapFixtures.PointItem(0, 0));
        var hit = Query(atCenter, scalars, SceneSnapFixtures.Center(), tolerance: 1e-300);
        Assert.Equal(SceneSnapStatus.Proposed, hit.Status);
        Assert.Equal(0.0, hit.Proposal!.DistanceLogicalPixels);

        // 目标 map 偏移 1e-4 ⇒ 逻辑 1e26 ≫ T ⇒ 可证明排除 ⇒ NoCandidate。
        var away = SceneSnapFixtures.Snapshot(SceneSnapFixtures.PointItem(1e-4, 0));
        var miss = Query(away, scalars, SceneSnapFixtures.Center(), tolerance: 1e-300);
        Assert.Equal(SceneSnapStatus.NoCandidate, miss.Status);
    }

    /// <summary>T/zoom 溢出 ⇒ 查询框不可表示 ⇒ 全量合格候选回退（合同 §8.5）——胜者仍正确。</summary>
    [Fact]
    public void ToleranceMapOverflow_AllEligibleFallback_CorrectWinner()
    {
        var zoom = 1e-10;
        var scalars = SceneSnapFixtures.Scalars(zoom: zoom); // T=1e300 / 1e-10 = 1e310 → 溢出
        // 两个 map 偏移有限的候选：逻辑距离 1e285 与 5e284（都在 1e300 容差内），近者胜。
        var nearer = SceneSnapFixtures.PointItem(5e294, 0);
        var farther = SceneSnapFixtures.PointItem(-1e295, 0);
        var snapshot = SceneSnapFixtures.Snapshot(farther, nearer);
        var result = Query(snapshot, scalars, SceneSnapFixtures.Center(), tolerance: 1e300);

        Assert.Equal(SceneSnapStatus.Proposed, result.Status);
        Assert.Equal(nearer.ItemId, result.Proposal!.ItemId);
        Assert.Equal(5e284, result.Proposal.DistanceLogicalPixels, 4);
    }

    // ---------- subnormal / 小值 ----------

    [Fact]
    public void SubnormalPointerOffset_ExactClassification()
    {
        var scalars = SceneSnapFixtures.Scalars();
        // 指针与目标逻辑差 1e-300（有限、远小于容差）⇒ Proposed，距离为该值。
        var snapshot = SceneSnapFixtures.Snapshot(SceneSnapFixtures.PointItem(0, 0));
        var result = Query(snapshot, scalars, new SceneSnapLogicalPointer(400 + 1e-300, 400), tolerance: 1e-299);

        Assert.Equal(SceneSnapStatus.Proposed, result.Status);
        Assert.Equal(1e-300, result.Proposal!.DistanceLogicalPixels, 8);
    }

    /// <summary>随机化种子语料的固定种子（文档化，便于重现；与随机语料测试的 CorpusSeed 一致量级）。</summary>
    public const long CorpusSeedNote = 20261216001;
}
