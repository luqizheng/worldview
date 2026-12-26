using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using WorldView.Application.Abstractions;
using WorldView.Presentation.Identity;
using WorldView.Presentation.Text;

namespace WorldView.Presentation.Scene;

/// <summary>
/// 场景装配诊断（快照级诊断；不参与上下文指纹）。
/// </summary>
public sealed record SceneSnapshotDiagnostics
{
    /// <summary>装配完成时刻（诊断用；绝不进入指纹）。</summary>
    public DateTimeOffset UtcAssembledAt { get; init; }

    /// <summary>图层数。</summary>
    public int LayerCount { get; init; }

    /// <summary>场景项总数。</summary>
    public int ItemCount { get; init; }

    public int PointItemCount { get; init; }
    public int LineItemCount { get; init; }
    public int PolygonItemCount { get; init; }

    /// <summary>Measured eager spatial-index construction duration.</summary>
    public TimeSpan SpatialIndexBuildDuration { get; init; }

    /// <summary>Managed bytes allocated on the constructing thread during index construction.</summary>
    public long SpatialIndexBuildAllocatedBytes { get; init; }

    /// <summary>Number of retained spatial-index entries.</summary>
    public int SpatialIndexEntryCount { get; init; }

    /// <summary>PRA-04 eligible label sources (members with canonical_name) in the snapshot.</summary>
    public int LabelSourceCount { get; init; }

    /// <summary>PRA-04 anchor-bearing label candidates in the snapshot.</summary>
    public int LabelCandidateCount { get; init; }
}

/// <summary>
/// 不可变、渲染中立的场景快照（PRA-01 契约 §4 / M1 Profile §5）。
///
/// 所有权与不可变性：图层集合在构造时复制为私有数组；图层内的场景项集合
/// 同样私有复制；上下文与项均为不可变值——不存在经保留的可变引用改写
/// 快照内容的路径。快照不包含 Avalonia/Skia 后端资源、数据库句柄、
/// ViewModel、会话或权威 Map Extent。GeometryBounds/RenderBounds 仅是从正式内容派生的
/// map-space presentation bounds，不写回 Domain，也不替代 Map Extent。
///
/// 生命周期：快照逻辑数据在被引用期间保持有效；发布器 Dispose 不使其失效；
/// 后端资源的所有权与释放归渲染管线（WP-30B），不进入本类型。
/// </summary>
public sealed class SceneSnapshot
{
    private readonly ImmutableArray<SceneLayer> _layers;

    /// <summary>上下文指纹（与 <see cref="Context"/> 一致；装配器校验）。</summary>
    public ContextFingerprint Fingerprint { get; }

    /// <summary>完整不可变上下文（安全身份投影；提供 Map/Branch/时间溯源）。</summary>
    public PresentationContext Context { get; }

    /// <summary>发布器分配的单调快照版本（发布器生命周期内严格递增）。</summary>
    public long SnapshotVersion { get; }

    /// <summary>装配语义版本（与上下文的 SceneAssemblerVersion 一致）。</summary>
    public int SceneAssemblerVersion { get; }

    /// <summary>显式稳定排序的图层（私有副本；外部无法修改）。</summary>
    public IReadOnlyList<SceneLayer> Layers => _layers;

    /// <summary>Scene content identity: SCID/1 for source-free blank scenes, SCID/2 for content projections.</summary>
    public SceneContentIdentity ContentIdentity { get; }

    /// <summary>Authoritative Map Initial State identity for SCID/2 content snapshots; null for SCID/1 blank snapshots.</summary>
    public MapInitialStateContentIdentity? MapInitialStateIdentity { get; }

    /// <summary>Authoritative active Spatial Reference identity for SCID/2 content snapshots; null for SCID/1 blank snapshots.</summary>
    public SpatialReferenceDefinitionIdentity? SpatialReferenceIdentity { get; }

    /// <summary>Union of formal content geometry bounds; presentation-only items contribute Empty.</summary>
    public SceneBounds GeometryBounds { get; }

    /// <summary>Union of formal content render bounds; presentation-only items contribute Empty.</summary>
    public SceneBounds RenderBounds { get; }

    /// <summary>Snapshot-owned eager immutable G2 spatial index (constructed before publication).</summary>
    public SnapshotSpatialIndex SpatialIndex { get; }

    /// <summary>装配诊断。</summary>
    public SceneSnapshotDiagnostics Diagnostics { get; }

    /// <summary>
    /// PRA-04 label content (eligible sources, anchor-bearing candidates, LabelSourceFingerprint).
    /// Distinct from SCID/2 and from geometry ContentFingerprint; part of the snapshot/layout key.
    /// </summary>
    public MapLabelContent Labels { get; }

    /// <summary>Deterministic label-content identity (sha256 lowercase hex; equals Labels.LabelSourceFingerprint).</summary>
    public string LabelSourceFingerprint => Labels.LabelSourceFingerprint;

    internal SceneSnapshot(
        PresentationContext context,
        long snapshotVersion,
        IEnumerable<SceneLayer> layers,
        SceneContentIdentity contentIdentity,
        MapInitialStateContentIdentity? mapInitialStateIdentity = null,
        SpatialReferenceDefinitionIdentity? spatialReferenceIdentity = null,
        MapLabelContent? labels = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (snapshotVersion < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(snapshotVersion), snapshotVersion, "快照版本必须为正整数（由发布器分配）。");
        }

        ArgumentNullException.ThrowIfNull(layers);
        var owned = layers.ToImmutableArray();
        foreach (var layer in owned)
        {
            ArgumentNullException.ThrowIfNull(layer, nameof(layers));
        }

        Fingerprint = context.Fingerprint;
        Context = context;
        SnapshotVersion = snapshotVersion;
        SceneAssemblerVersion = context.SceneAssemblerVersion;
        _layers = owned;
        if (!contentIdentity.IsValid)
            throw new ArgumentException("Scene snapshot requires a valid SceneContentIdentity.", nameof(contentIdentity));
        var expectedIdentitySchema = context.SceneAssemblerVersion switch
        {
            PresentationAssemblerVersions.BlankScene => SceneContentIdentity.BlankSceneSchemaVersion,
            PresentationAssemblerVersions.ContentProjection => SceneContentIdentity.CurrentSchemaVersion,
            _ => throw new ArgumentException("Unsupported scene assembler version for snapshot identity.", nameof(context)),
        };
        if (contentIdentity.IdentitySchemaVersion != expectedIdentitySchema)
            throw new ArgumentException("SceneContentIdentity schema does not match the scene assembler version.", nameof(contentIdentity));
        if (expectedIdentitySchema == SceneContentIdentity.CurrentSchemaVersion)
        {
            if (mapInitialStateIdentity is null || spatialReferenceIdentity is null)
                throw new ArgumentException("SCID/2 snapshots must retain both authoritative source identities.");
            if (mapInitialStateIdentity.MapId != context.MapId
                || mapInitialStateIdentity.ProjectId != spatialReferenceIdentity.ProjectId
                || SceneContentIdentity.Compute(context, mapInitialStateIdentity, spatialReferenceIdentity) != contentIdentity)
                throw new ArgumentException("SCID/2 snapshot identity does not match its context and retained source identities.");
        }
        if (expectedIdentitySchema == SceneContentIdentity.BlankSceneSchemaVersion
            && (mapInitialStateIdentity is not null || spatialReferenceIdentity is not null))
            throw new ArgumentException("SCID/1 source-free blank snapshots cannot carry content source identities.");
        ContentIdentity = contentIdentity;
        MapInitialStateIdentity = mapInitialStateIdentity;
        SpatialReferenceIdentity = spatialReferenceIdentity;
        Labels = labels ?? MapLabelContent.Empty;
        if (expectedIdentitySchema == SceneContentIdentity.BlankSceneSchemaVersion
            && (Labels.Sources.Count != 0 || Labels.Candidates.Count != 0))
            throw new ArgumentException("Source-free blank snapshots cannot carry label content.", nameof(labels));
        var geometryBounds = SceneBounds.Empty;
        var renderBounds = SceneBounds.Empty;
        var pointCount = 0;
        var lineCount = 0;
        var polygonCount = 0;
        foreach (var item in owned.SelectMany(static layer => layer.Items))
        {
            if (item is not SceneContentItem contentItem)
                continue;
            geometryBounds = SceneBounds.Union(geometryBounds, contentItem.GeometryBounds);
            renderBounds = SceneBounds.Union(renderBounds, contentItem.RenderBounds);
            switch (contentItem)
            {
                case ScenePointItem: pointCount++; break;
                case SceneLineItem: lineCount++; break;
                case ScenePolygonItem: polygonCount++; break;
            }
        }
        GeometryBounds = geometryBounds;
        RenderBounds = renderBounds;
        // The index is eagerly built exactly once, after the immutable snapshot content is complete.
        SpatialIndex = new SnapshotSpatialIndex(this);
        Diagnostics = new SceneSnapshotDiagnostics
        {
            UtcAssembledAt = DateTimeOffset.UtcNow,
            LayerCount = owned.Length,
            ItemCount = owned.Sum(static layer => layer.Items.Count),
            PointItemCount = pointCount,
            LineItemCount = lineCount,
            PolygonItemCount = polygonCount,
            SpatialIndexBuildDuration = SpatialIndex.BuildDuration,
            SpatialIndexBuildAllocatedBytes = SpatialIndex.BuildAllocatedBytes,
            SpatialIndexEntryCount = SpatialIndex.Count,
            LabelSourceCount = Labels.Sources.Count,
            LabelCandidateCount = Labels.Candidates.Count,
        };
    }

    public override string ToString()
        => $"SceneSnapshot(v{SnapshotVersion}, fp={Fingerprint.ToString()[..12]}…, layers={_layers.Length}, items={Diagnostics.ItemCount})";
}
