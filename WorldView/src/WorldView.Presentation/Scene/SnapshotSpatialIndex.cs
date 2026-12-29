using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using WorldView.Presentation.Identity;

namespace WorldView.Presentation.Scene;

/// <summary>
/// One immutable index entry (PRA-03 G2)：保留原始不可变场景项引用、稳定 ItemId、
/// ContentFingerprint 与保守 RenderBounds。RenderBounds 是索引与查询的唯一边界权威
/// （禁止用 GeometryBounds 代替）。
/// </summary>
public sealed class SnapshotSpatialIndexEntry
{
    public SnapshotSpatialIndexEntry(SceneContentItem item, SceneBounds renderBounds)
    {
        Item = item ?? throw new ArgumentNullException(nameof(item));
        ItemId = item.ItemId;
        ContentFingerprint = item.ContentFingerprint;
        RenderBounds = renderBounds;
    }

    /// <summary>原始不可变场景项引用（不复制内容）。</summary>
    public SceneContentItem Item { get; }

    /// <summary>稳定 ItemId（构造期拷贝）。</summary>
    public string ItemId { get; }

    /// <summary>内容指纹（构造期拷贝）。</summary>
    public SceneContentFingerprint ContentFingerprint { get; }

    /// <summary>保守 RenderBounds（构造期拷贝）。</summary>
    public SceneBounds RenderBounds { get; }
}

/// <summary>
/// Snapshot-scoped 不可变线性空间索引（PRA-03 G2 正式实现）。
///
/// 设计契约（docs/map-engine/PRA-03-G2-DESIGN-REVIEW-AND-IMPLEMENTATION-PREP-v0.1.md §4）：
/// - 只索引 <see cref="SceneLayerIds.MapGeometry"/> 中的正式 <see cref="SceneContentItem"/>；
///   背景层与 presentation-only 项不进入索引。
/// - 空 RenderBounds 的项不进入候选集。
/// - 构建后完全不可变；索引项按 ItemId ordinal 排序，查询结果天然继承该稳定顺序，
///   不依赖任何 Dictionary/HashSet 遍历顺序。
/// - 精确快照身份绑定：查询使用时必须同时验证
///   <c>ReferenceEquals(requestSnapshot, SourceSnapshot)</c> 与
///   <c>requestSnapshot.ContentIdentity == ContentIdentity</c>。
///   对象引用不同即拒绝，即使 ContentIdentity 相同（防止误用另一份独立发布的同 SCID 快照）。
/// - <see cref="SceneSnapshot.SnapshotVersion"/> 是 publisher lifecycle counter，
///   绝不进入索引身份或查询结果；ViewportGeneration 同样不进入。
/// - 线性扫描是 G2 的正式查询实现与正确性基线，不是等待换树的临时版本；
///   G2 不引入 Sorted-X / BVH / R-tree、全局缓存、持久化索引或第三方空间索引包。
/// - 索引不拥有原生资源，生命周期即普通托管可达性，无需 IDisposable。
/// </summary>
public sealed class SnapshotSpatialIndex
{
    private static readonly IReadOnlyList<SnapshotSpatialIndexEntry> EmptyEntries = ImmutableArray<SnapshotSpatialIndexEntry>.Empty;

    private readonly ImmutableArray<SnapshotSpatialIndexEntry> _entries;

    public SnapshotSpatialIndex(SceneSnapshot sourceSnapshot)
    {
        SourceSnapshot = sourceSnapshot ?? throw new ArgumentNullException(nameof(sourceSnapshot));
        if (!SourceSnapshot.ContentIdentity.IsValid)
            throw new ArgumentException("Source snapshot must carry a valid SceneContentIdentity.", nameof(sourceSnapshot));
        ContentIdentity = SourceSnapshot.ContentIdentity;

        var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
        var startedAt = Stopwatch.GetTimestamp();
        _entries = BuildEligibleEntries(SourceSnapshot, out var geometryBounds);
        GeometryBounds = geometryBounds;
        BuildDuration = Stopwatch.GetElapsedTime(startedAt);
        BuildAllocatedBytes = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;
    }

    /// <summary>索引绑定的唯一源快照对象引用（精确身份的一部分）。</summary>
    public SceneSnapshot SourceSnapshot { get; }

    /// <summary>
    /// PRA-03 G2 FIX-01：Fail-Open 候选提取。
    /// 当索引缺失或不与当前快照绑定时，从**当前快照自身**返回全部索引资格候选
    /// （资格规则与索引构建完全一致：MapGeometry 正式内容、非空 RenderBounds、
    /// 稳定 ItemId ordinal 排序）。结果只引用该快照自身的对象，绝不引用其他快照。
    /// 不做任何索引绑定身份校验——身份校验仍由 <see cref="Query"/> / <see cref="QueryAll"/>
    /// 严格执行，此处只是索引不可用时的保守全量候选路径。
    /// </summary>
    public static IReadOnlyList<SnapshotSpatialIndexEntry> GetEligibleEntries(SceneSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return BuildEligibleEntries(snapshot, out _);
    }

    /// <summary>索引资格候选构建（索引与 Fail-Open 路径共用的单一规则权威）。</summary>
    private static ImmutableArray<SnapshotSpatialIndexEntry> BuildEligibleEntries(
        SceneSnapshot snapshot,
        out SceneBounds geometryBounds)
    {
        var builder = ImmutableArray.CreateBuilder<SnapshotSpatialIndexEntry>();
        var minX = double.PositiveInfinity;
        var minY = double.PositiveInfinity;
        var maxX = double.NegativeInfinity;
        var maxY = double.NegativeInfinity;
        foreach (var layer in snapshot.Layers)
        {
            if (!string.Equals(layer.LayerId, SceneLayerIds.MapGeometry, StringComparison.Ordinal))
                continue;
            foreach (var item in layer.Items)
            {
                if (item is not SceneContentItem contentItem)
                    continue;
                var renderBounds = contentItem.RenderBounds;
                if (renderBounds.IsEmpty)
                    continue;
                builder.Add(new SnapshotSpatialIndexEntry(contentItem, renderBounds));
                var geometry = contentItem.GeometryBounds;
                minX = Math.Min(minX, geometry.MinX);
                minY = Math.Min(minY, geometry.MinY);
                maxX = Math.Max(maxX, geometry.MaxX);
                maxY = Math.Max(maxY, geometry.MaxY);
            }
        }

        // Stable ItemId ordinal sort: query result order depends only on this sort, not insertion order.
        builder.Sort(static (left, right) => string.CompareOrdinal(left.ItemId, right.ItemId));
        geometryBounds = builder.Count == 0
            ? SceneBounds.Empty
            : SceneBounds.FromCorners(minX, minY, maxX, maxY);
        return builder.ToImmutable();
    }

    /// <summary>
    /// Union of all eligible item GeometryBounds, or Empty when the index has no entries.
    /// A query rectangle containing this union is guaranteed to overlap every entry's
    /// RenderBounds conservatively (geometry bounds are contained; render margins only expand).
    /// </summary>
    public SceneBounds GeometryBounds { get; }

    /// <summary>Measured eager index construction duration (diagnostic; not part of snapshot identity).</summary>
    public TimeSpan BuildDuration { get; }

    /// <summary>Managed bytes allocated on the constructing thread while building the index.</summary>
    public long BuildAllocatedBytes { get; }

    /// <summary>源快照的内容身份（构造期拷贝）。</summary>
    public SceneContentIdentity ContentIdentity { get; }

    /// <summary>索引项数量（诊断用）。</summary>
    public int Count => _entries.Length;

    /// <summary>按 ItemId ordinal 排序的全部索引项（诊断/审计用；不可变）。</summary>
    public IReadOnlyList<SnapshotSpatialIndexEntry> Entries => _entries;

    /// <summary>
    /// Map-space inclusive AABB 矩形查询：返回 RenderBounds 与查询矩形 inclusive
    /// 重叠的全部候选，按稳定 ItemId ordinal 顺序。空查询矩形返回空结果；
    /// 结果不重复。请求快照身份不匹配时抛出（拒绝使用该索引）。
    /// </summary>
    public IReadOnlyList<SnapshotSpatialIndexEntry> Query(SceneSnapshot requestSnapshot, SceneBounds queryBounds)
    {
        ValidateBinding(requestSnapshot);
        if (queryBounds.IsEmpty || _entries.Length == 0)
            return EmptyEntries;

        var results = new List<SnapshotSpatialIndexEntry>();
        // 线性扫描；entries 已按 ItemId ordinal 排序，命中顺序即稳定顺序。
        foreach (var entry in _entries)
        {
            if (entry.RenderBounds.Overlaps(queryBounds))
                results.Add(entry);
        }

        return results;
    }

    /// <summary>
    /// 返回全部索引候选（保守 fail-open 路径：视口查询区域无法安全推导时使用）。
    /// 同样验证请求快照身份。
    /// </summary>
    public IReadOnlyList<SnapshotSpatialIndexEntry> QueryAll(SceneSnapshot requestSnapshot)
    {
        ValidateBinding(requestSnapshot);
        return _entries;
    }

    private void ValidateBinding(SceneSnapshot requestSnapshot)
    {
        ArgumentNullException.ThrowIfNull(requestSnapshot);
        // 对象引用不一致必须拒绝，即使 ContentIdentity 相同。
        if (!ReferenceEquals(requestSnapshot, SourceSnapshot))
            throw new InvalidOperationException(
                "SnapshotSpatialIndex is bound to a different SceneSnapshot object reference; refusing to serve a query for another snapshot instance.");
        if (requestSnapshot.ContentIdentity != ContentIdentity)
            throw new InvalidOperationException(
                "SceneSnapshot content identity does not match the SnapshotSpatialIndex identity.");
    }
}
