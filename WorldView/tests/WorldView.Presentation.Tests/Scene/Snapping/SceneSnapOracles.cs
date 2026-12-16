using System;
using System.Collections.Generic;
using System.Numerics;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Scene.Snapping;
using WorldView.Presentation.Tests.Scene.HitTesting;
using static WorldView.Presentation.Tests.Scene.HitTesting.ExactDouble;

namespace WorldView.Presentation.Tests.Scene.Snapping;

/// <summary>
/// G4 独立精确 Oracle（合同 §9：不得调用生产 Snap Evaluator、Broad Phase 或共享数值
/// 辅助方法）。算术基础是测试程序集自己的精确二进制有理数引擎
/// <see cref="HitTesting.ExactDouble"/>（Mantissa·2^Exponent，BigInteger；与生产端
/// 缩放归一化/过滤谓词完全独立的 formulation）。
///
/// - 精确逻辑变换：L(x) = w/2 + (x − cam)·zoom（合同 §5.1 的精确实数语义）。
/// - 精确线段闭投影：t = (ap·ab)/|ab|²，不用除法——内部点距离²以
///   (numerator, denominator) 有理数形式交叉相乘比较；端点分支精确。
/// - 胜者判定：全部合格 Point/Line 候选的解析（exact-rational）距离²全序 +
///   合同 §5.4–5.5 平局规则；这是「分析真值」——生产端的 binary64 排序是
///   合同的规范语义，两者只在良构夹具上要求一致，分歧情形单独刻画。
/// - Broad-phase 完备性：按合同 §8 公式独立构造查询框 + 自带 inclusive 重叠判定。
/// </summary>
internal static class SceneSnapOracles
{
    /// <summary>精确逻辑像素位置（dyadic：输入均为 double）。变换 = w/2 + (x − cam)·zoom（合同 §5.1）。</summary>
    public static ExactDouble ExactLogical(double mapCoord, SceneSnapFrameScalars scalars, bool xAxis)
    {
        var half = From((xAxis ? scalars.Width : scalars.Height) / 2);
        var cam = From(xAxis ? scalars.CameraX : scalars.CameraY);
        return half + (From(mapCoord) - cam) * From(scalars.Zoom);
    }

    /// <summary>精确 Point 候选：目标=规范坐标；返回逻辑距离²（dyadic）。</summary>
    public static ExactDouble ExactPointSquaredLogicalDistance(
        ScenePoint target, SceneSnapFrameScalars scalars, SceneSnapLogicalPointer pointer)
    {
        var dx = ExactLogical(target.X, scalars, xAxis: true) - ExactDouble.From(pointer.X);
        var dy = ExactLogical(target.Y, scalars, xAxis: false) - ExactDouble.From(pointer.Y);
        return dx * dx + dy * dy;
    }

    /// <summary>精确有理数（numerator/denominator，denominator &gt; 0；两侧均为 dyadic）。</summary>
    public readonly struct ExactRatio
    {
        public ExactDouble Numerator { get; }
        public ExactDouble Denominator { get; }

        public ExactRatio(ExactDouble numerator, ExactDouble denominator)
        {
            Numerator = numerator;
            Denominator = denominator;
        }

        /// <summary>精确比较：num_l·den_r vs num_r·den_l（全 BigInteger，无舍入）。</summary>
        public static int Compare(ExactRatio left, ExactRatio right)
            => (left.Numerator * right.Denominator).CompareTo(right.Numerator * left.Denominator);

        public bool IsZero => Numerator.IsZero;

        /// <summary>精确 ≤：num·den_r ≤ num_r·den_l。</summary>
        public static bool operator <=(ExactRatio left, ExactRatio right) => Compare(left, right) <= 0;

        /// <summary>精确 ≥（与 ≤ 配套）。</summary>
        public static bool operator >=(ExactRatio left, ExactRatio right) => Compare(left, right) >= 0;
    }

    /// <summary>精确线段投影结果：距离²（有理数）+ 投影参数 t（有理数）+ 命中分支。</summary>
    public readonly struct ExactSegmentResult
    {
        public ExactRatio SquaredDistance { get; }
        public ExactRatio Parameter { get; }
        public int Branch { get; } // 0 = A 端点钳制，1 = 内部投影，2 = B 端点钳制，3 = 零长线段

        public ExactSegmentResult(ExactRatio squaredDistance, ExactRatio parameter, int branch)
        {
            SquaredDistance = squaredDistance;
            Parameter = parameter;
            Branch = branch;
        }
    }

    /// <summary>
    /// 精确闭线段最近点。分支与投影参数直接在逻辑空间判定——逻辑变换是均匀缩放+平移
    /// （精确仿射），t = dot(pa, Δ)/|Δ|²（pa = p − L_A）与 map 空间 t 精确相等（分子分母
    /// 同乘 zoom²，比值不变），全程无除法（ExactDouble 无除法——非 dyadic 有理数不可
    /// 表示）。内部点距离²以 (num, den) 精确保持：d² = |dot·Δ − pa·len2|² / len2⁴。
    /// </summary>
    public static ExactSegmentResult ExactSegment(ScenePoint a, ScenePoint b,
        SceneSnapFrameScalars scalars, SceneSnapLogicalPointer pointer)
    {
        var paX = From(pointer.X) - ExactLogical(a.X, scalars, xAxis: true);
        var paY = From(pointer.Y) - ExactLogical(a.Y, scalars, xAxis: false);
        var deltaX = ExactLogical(b.X, scalars, xAxis: true) - ExactLogical(a.X, scalars, xAxis: true);
        var deltaY = ExactLogical(b.Y, scalars, xAxis: false) - ExactLogical(a.Y, scalars, xAxis: false);
        var dot = paX * deltaX + paY * deltaY;
        var len2 = deltaX * deltaX + deltaY * deltaY;

        if (len2.IsZero)
        {
            // 零长线段：t = 0，目标 = A（合同 §8）。
            var dA = ExactPointSquaredLogicalDistance(a, scalars, pointer);
            return new ExactSegmentResult(new ExactRatio(dA, From(1)), new ExactRatio(From(0), From(1)), 3);
        }

        var zero = From(0);
        if (dot.CompareTo(zero) <= 0)
        {
            // t 钳制到 0：目标 = A。
            var dA = ExactPointSquaredLogicalDistance(a, scalars, pointer);
            return new ExactSegmentResult(new ExactRatio(dA, From(1)), new ExactRatio(zero, From(1)), 0);
        }
        if (dot.CompareTo(len2) >= 0)
        {
            // t 钳制到 1：目标 = B。
            var dB = ExactPointSquaredLogicalDistance(b, scalars, pointer);
            return new ExactSegmentResult(new ExactRatio(dB, From(1)), new ExactRatio(From(1), From(1)), 2);
        }

        // —— 内部投影：Q − p = (dot/len2)·Δ − pa ⇒ d² = |dot·Δ − pa·len2|² / len2⁴。——
        var numeratorX = dot * deltaX - paX * len2;
        var numeratorY = dot * deltaY - paY * len2;
        var numerator = numeratorX * numeratorX + numeratorY * numeratorY;
        var denominator = len2 * len2;
        return new ExactSegmentResult(
            new ExactRatio(numerator, denominator),
            new ExactRatio(dot, len2),
            1);
    }

    /// <summary>Oracle 胜者（解析真值；binary64 生产语义的对照面）。</summary>
    public readonly struct SceneSnapOracleAnswer
    {
        public SceneSnapStatus Status { get; }
        public SceneContentItem? Item { get; }
        public SceneSnapCandidateKind? Kind { get; }
        public int PartIndex { get; }
        public int SegmentIndex { get; }
        public ExactRatio SquaredDistance { get; }
        public int CandidateCount { get; }

        public SceneSnapOracleAnswer(SceneSnapStatus status, SceneContentItem? item,
            SceneSnapCandidateKind? kind, int partIndex, int segmentIndex, ExactRatio squaredDistance, int candidateCount)
        {
            Status = status;
            Item = item;
            Kind = kind;
            PartIndex = partIndex;
            SegmentIndex = segmentIndex;
            SquaredDistance = squaredDistance;
            CandidateCount = candidateCount;
        }
    }

    /// <summary>
    /// 解析胜者：枚举快照全部 Point/Line 候选（无视 broad phase），精确距离²排序 +
    /// 合同 §5.4–5.5 平局规则（Point 先于 Line → ItemId ordinal → part → segment）。
    /// Polygon 与未知族永不枚举（合同 §10）。
    /// </summary>
    public static SceneSnapOracleAnswer ExpectedAnswer(
        SceneSnapshot snapshot,
        SceneSnapFrameScalars scalars,
        SceneSnapLogicalPointer pointer,
        double toleranceLogicalPixels,
        SceneSnapKinds enabledKinds)
    {
        var toleranceSquared = ExactDouble.From(toleranceLogicalPixels) * ExactDouble.From(toleranceLogicalPixels);
        SceneContentItem? bestItem = null;
        SceneSnapCandidateKind bestKind = default;
        var bestPart = -1;
        var bestSegment = -1;
        var bestSquared = new ExactRatio(ExactDouble.From(0), ExactDouble.From(0)); // 0/0 = 未设
        var bestParameter = new ExactRatio(ExactDouble.From(0), ExactDouble.From(1));
        var withinCount = 0;

        foreach (var layer in snapshot.Layers)
        {
            if (!string.Equals(layer.LayerId, SceneLayerIds.MapGeometry, StringComparison.Ordinal))
                continue;
            foreach (var item in layer.Items)
            {
                switch (item)
                {
                    case ScenePointItem pointItem when (enabledKinds & SceneSnapKinds.Point) != 0:
                    {
                        var squared = ExactPointSquaredLogicalDistance(pointItem.Position, scalars, pointer);
                        var ratio = new ExactRatio(squared, ExactDouble.From(1));
                        if (ratio <= new ExactRatio(toleranceSquared, ExactDouble.From(1)))
                        {
                            withinCount++;
                            if (bestItem is null || StrictlyBetter(-1, -1, ratio, SceneSnapCandidateKind.Point, pointItem,
                                    bestSquared, bestKind, bestItem, bestPart, bestSegment))
                                Record(pointItem, SceneSnapCandidateKind.Point, -1, -1, ratio, ratio, ref bestItem, ref bestKind, ref bestPart, ref bestSegment, ref bestSquared, ref bestParameter);
                        }
                        break;
                    }
                    case SceneLineItem lineItem when (enabledKinds & SceneSnapKinds.Line) != 0:
                    {
                        for (var partIndex = 0; partIndex < lineItem.Parts.Count; partIndex++)
                        {
                            var vertices = lineItem.Parts[partIndex].Vertices;
                            for (var segmentStart = 0; segmentStart + 1 < vertices.Count; segmentStart++)
                            {
                                var result = ExactSegment(vertices[segmentStart], vertices[segmentStart + 1], scalars, pointer);
                                if (result.SquaredDistance <= new ExactRatio(toleranceSquared, ExactDouble.From(1)))
                                {
                                    withinCount++;
                                    if (bestItem is null || StrictlyBetter(partIndex, segmentStart, result.SquaredDistance, SceneSnapCandidateKind.Line, lineItem,
                                            bestSquared, bestKind, bestItem, bestPart, bestSegment))
                                        Record(lineItem, SceneSnapCandidateKind.Line, partIndex, segmentStart, result.SquaredDistance, result.Parameter, ref bestItem, ref bestKind, ref bestPart, ref bestSegment, ref bestSquared, ref bestParameter);
                                }
                            }
                        }
                        break;
                    }
                }
            }
        }

        return bestItem is null
            ? new SceneSnapOracleAnswer(SceneSnapStatus.NoCandidate, null, null, -1, -1, default, withinCount)
            : new SceneSnapOracleAnswer(SceneSnapStatus.Proposed, bestItem, bestKind, bestPart, bestSegment, bestSquared, withinCount);

        static bool StrictlyBetter(
            int candidatePart, int candidateSegment,
            ExactRatio candidateSquared, SceneSnapCandidateKind candidateKind, SceneContentItem candidateItem,
            ExactRatio bestSquared, SceneSnapCandidateKind bestKind, SceneContentItem bestItem, int bestPart, int bestSegment)
        {
            var distanceCompare = ExactRatio.Compare(candidateSquared, bestSquared);
            if (distanceCompare != 0)
                return distanceCompare < 0;
            // 精确相等：Point 先于 Line（合同 §5.4）。
            var candidateIsPoint = candidateKind == SceneSnapCandidateKind.Point;
            var bestIsPoint = bestKind == SceneSnapCandidateKind.Point;
            if (candidateIsPoint != bestIsPoint)
                return candidateIsPoint;
            // 稳定源身份 ordinal，随后 part/segment 索引（合同 §5.5）。
            var itemCompare = string.CompareOrdinal(candidateItem.ItemId, bestItem.ItemId);
            if (itemCompare != 0)
                return itemCompare < 0;
            if (candidatePart != bestPart)
                return candidatePart < bestPart;
            if (candidateSegment != bestSegment)
                return candidateSegment < bestSegment;
            return false;
        }
    }

    private static void Record(
        SceneContentItem item, SceneSnapCandidateKind kind, int partIndex, int segmentIndex,
        ExactRatio squared, ExactRatio parameter,
        ref SceneContentItem? bestItem, ref SceneSnapCandidateKind bestKind, ref int bestPart, ref int bestSegment,
        ref ExactRatio bestSquared, ref ExactRatio bestParameter)
    {
        bestItem = item;
        bestKind = kind;
        bestPart = partIndex;
        bestSegment = segmentIndex;
        bestSquared = squared;
        bestParameter = parameter;
    }
}
