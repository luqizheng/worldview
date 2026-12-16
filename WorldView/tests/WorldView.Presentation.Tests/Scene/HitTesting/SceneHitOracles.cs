using System;
using System.Collections.Generic;
using System.Linq;
using WorldView.Presentation.Scene;

namespace WorldView.Presentation.Tests.Scene.HitTesting;

/// <summary>
/// G3 独立几何 Oracle（V0.1 §12.1；仅测试程序集）。
///
/// 隔离规则：Oracle 绝不调用生产距离/包含/奇偶/排序/分类代码；可与生产共享
/// 公开数据类型（ScenePoint/SceneRing 等）。所有判定以 <see cref="ExactDouble"/>
/// 精确算术完成——奇偶采用「下边含等、显式 x 交点比较」约定（与生产端的
/// 缩放归一化 cross 符号过滤谓词是不同实现），距离采用闭式 clamp 精确有理数。
/// </summary>
internal static class SceneHitOracles
{
    // ---------- Oracle 1：EvenOdd 包含（精确有理 x 交点，不同实现路径） ----------

    /// <summary>
    /// 对一个 polygon element（环集合，含隐式闭合边）判定查询点的 EvenOdd 奇偶。
    /// 约定：边 (A→B) 与水平射线相交 iff min(Ay,By) ≤ Py &lt; max(Ay,By)；
    /// x* = Ax + (Py−Ay)(Bx−Ax)/(By−Ay)；Px &lt; x* 计入。全部 BigInteger 精确。
    /// </summary>
    public static bool EvenOddContains(IReadOnlyList<IReadOnlyList<ScenePoint>> rings, ScenePoint p)
    {
        var crossings = 0;
        foreach (var ring in rings)
        {
            var count = ring.Count;
            if (count < 3)
                continue; // 与 renderer 一致：<3 顶点的环不进入路径
            for (var i = 0; i < count; i++)
            {
                var a = ring[i];
                var b = ring[(i + 1) % count]; // 含隐式闭合边
                var ay = ExactDouble.From(a.Y);
                var by = ExactDouble.From(b.Y);
                var py = ExactDouble.From(p.Y);
                var lower = ay <= by ? ay : by;
                var upper = ay <= by ? by : ay;
                if (!(lower <= py && py < upper))
                    continue;
                // Py 与 lower 同侧含等、严格低于 upper —— Δy ≠ 0，可安全除。
                // Px < x* ⟺ (Px−Ax)·(By−Ay) < (Py−Ay)·(Bx−Ax)（Δy>0 时；<0 反向）。
                var px = ExactDouble.From(p.X);
                var ax = ExactDouble.From(a.X);
                var bx = ExactDouble.From(b.X);
                var lhs = (px - ax) * (by - ay);
                var rhs = (py - ay) * (bx - ax);
                var crosses = (by - ay).Sign > 0 ? lhs < rhs : rhs < lhs;
                if (crosses)
                    crossings++;
            }
        }
        return (crossings & 1) == 1;
    }

    /// <summary>便捷封装：ScenePolygonRings 的环顶点序列。</summary>
    public static bool EvenOddContains(ScenePolygonRings polygon, ScenePoint p)
        => EvenOddContains(polygon.Rings.Select(r => (IReadOnlyList<ScenePoint>)r.Vertices).ToList(), p);

    // ---------- Oracle 2：点-线段精确距离（闭式 clamp 有理数） ----------

    /// <summary>精确平方距离：numerator/denominator（均非负）；对齐到 A/B 端点时 denominator = 1。</summary>
    public static ExactSquaredDistance SquaredDistanceToPoint(ScenePoint p, ScenePoint a, ScenePoint b)
    {
        var abx = ExactDouble.From(b.X) - ExactDouble.From(a.X);
        var aby = ExactDouble.From(b.Y) - ExactDouble.From(a.Y);
        var apx = ExactDouble.From(p.X) - ExactDouble.From(a.X);
        var apy = ExactDouble.From(p.Y) - ExactDouble.From(a.Y);
        var dot = abx * apx + aby * apy;
        var lengthSquared = abx * abx + aby * aby;
        if (lengthSquared.IsZero || dot <= ExactDouble.From(0d))
            return ExactSquaredDistance.FromExact(apx * apx + apy * apy); // clamp 到 A（含零长度段）
        if (dot >= lengthSquared)
        {
            // clamp 到 B：P−B 的精确平方。
            var pbx = ExactDouble.From(p.X) - ExactDouble.From(b.X);
            var pby = ExactDouble.From(p.Y) - ExactDouble.From(b.Y);
            return ExactSquaredDistance.FromExact(pbx * pbx + pby * pby);
        }
        // 内点投影：d² = |AP×AB|² / |AB|²（精确有理数）。
        var cross = abx * apy - aby * apx;
        return ExactSquaredDistance.FromRational(numerator: cross * cross, denominator: lengthSquared);
    }

    /// <summary>线段集上的最小精确平方距离。</summary>
    public static ExactSquaredDistance MinSquaredDistanceToSegments(ScenePoint p, IReadOnlyList<(ScenePoint A, ScenePoint B)> segments)
    {
        if (segments.Count == 0)
            throw new ArgumentException("At least one segment is required.", nameof(segments));
        var best = SquaredDistanceToPoint(p, segments[0].A, segments[0].B);
        for (var i = 1; i < segments.Count; i++)
        {
            var candidate = SquaredDistanceToPoint(p, segments[i].A, segments[i].B);
            if (candidate.CompareTo(best) < 0)
                best = candidate;
        }
        return best;
    }

    /// <summary>Polygon element 全部环（含闭合边）的最小精确平方边界距离。</summary>
    public static ExactSquaredDistance MinSquaredDistanceToRings(ScenePoint p, IReadOnlyList<IReadOnlyList<ScenePoint>> rings)
    {
        var segments = new List<(ScenePoint, ScenePoint)>();
        foreach (var ring in rings)
        {
            var count = ring.Count;
            if (count < 3)
                continue;
            for (var i = 0; i < count; i++)
                segments.Add((ring[i], ring[(i + 1) % count]));
        }
        return MinSquaredDistanceToSegments(p, segments);
    }

    // ---------- Oracle 3：圆 footprint（直接 ‖P−C‖² 精确比较） ----------

    public static ExactSquaredDistance SquaredDistanceToPoint(ScenePoint p, ScenePoint c)
    {
        var dx = ExactDouble.From(p.X) - ExactDouble.From(c.X);
        var dy = ExactDouble.From(p.Y) - ExactDouble.From(c.Y);
        return ExactSquaredDistance.FromExact(dx * dx + dy * dy);
    }

    // ---------- Oracle 4：候选枚举 + 独立排序比较器（P3 接入；本文件先提供枚举与键） ----------

    /// <summary>
    /// 忽略 broad phase，枚举快照全部合格内容项（MapGeometry + 非空 RenderBounds）。
    /// 用于捕获 broad phase 丢失与排序漂移（V0.1 §12.1 Oracle 4）。
    /// </summary>
    public static IReadOnlyList<SceneContentItem> EnumerateEligibleItems(SceneSnapshot snapshot)
    {
        var items = new List<SceneContentItem>();
        foreach (var layer in snapshot.Layers)
        {
            if (!string.Equals(layer.LayerId, SceneLayerIds.MapGeometry, StringComparison.Ordinal))
                continue;
            foreach (var item in layer.Items)
            {
                if (item is SceneContentItem content && !content.RenderBounds.IsEmpty)
                    items.Add(content);
            }
        }
        return items;
    }

    /// <summary>Renderer 绘制序键：稳定 Order 排序后的层序 + 层内索引（后者绘制 = 更高层序键）。</summary>
    public static (int PaintSequence, int ItemIndex) DrawOrderKey(SceneSnapshot snapshot, SceneContentItem item)
    {
        var paintSequence = 0;
        foreach (var layer in snapshot.Layers
            .Where(static l => string.Equals(l.LayerId, SceneLayerIds.MapGeometry, StringComparison.Ordinal))
            .OrderBy(static l => l.Order)) // LINQ OrderBy 稳定排序（契约 §3 R2-04）
        {
            for (var index = 0; index < layer.Items.Count; index++)
            {
                if (ReferenceEquals(layer.Items[index], item))
                    return (paintSequence, index);
            }
            paintSequence++;
        }
        throw new ArgumentException("Item is not part of the snapshot's MapGeometry layers.", nameof(item));
    }
}

/// <summary>精确有理平方距离（numerator/denominator ≥ 0），支持精确阈值比较。</summary>
internal readonly struct ExactSquaredDistance
{
    private readonly ExactDouble _numerator;   // 非负
    private readonly ExactDouble _denominator; // > 0（FromExact 时 = 1）

    private ExactSquaredDistance(ExactDouble numerator, ExactDouble denominator)
    {
        _numerator = numerator;
        _denominator = denominator;
    }

    public static ExactSquaredDistance FromExact(ExactDouble squaredValue)
        => new(squaredValue, ExactDouble.From(1d));

    public static ExactSquaredDistance FromRational(ExactDouble numerator, ExactDouble denominator)
    {
        if (denominator.Sign <= 0)
            throw new ArgumentException("Denominator must be positive.", nameof(denominator));
        return new ExactSquaredDistance(numerator, denominator);
    }

    public bool IsZero => _numerator.IsZero;

    /// <summary>与平方阈值（dyadic double，如 h²）的精确比较：num vs t²·den。</summary>
    public int CompareToSquaredThreshold(double squaredThreshold)
    {
        var t = ExactDouble.From(squaredThreshold);
        var scaled = t * _denominator;
        return _numerator.CompareTo(scaled);
    }

    /// <summary>与另一精确平方距离比较（交叉相乘）。</summary>
    public int CompareTo(ExactSquaredDistance other)
    {
        var left = _numerator * other._denominator;
        var right = other._numerator * _denominator;
        return left.CompareTo(right);
    }

    /// <summary>诊断用近似距离 √(num/den)（可能舍入；绝不用于判定）。</summary>
    public double ToApproximateDistance()
        => Math.Sqrt(_numerator.ToApproximateDouble() / _denominator.ToApproximateDouble());
}
