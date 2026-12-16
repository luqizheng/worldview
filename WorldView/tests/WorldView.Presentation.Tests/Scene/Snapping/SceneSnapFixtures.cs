using System;
using System.Collections.Generic;
using WorldView.Application.Abstractions;
using WorldView.Domain.Time;
using WorldView.Presentation.Identity;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Scene.Snapping;

namespace WorldView.Presentation.Tests.Scene.Snapping;

/// <summary>
/// G4 snap 测试共享夹具（dyadic 坐标优先——binary64 精确表示，使 Oracle 与生产端
/// 在良构夹具上必须一致）。身份构造沿用既有 SceneSnapshot 测试模式；
/// 受控身份构建器用于 ItemId ordinal 平局测试。
/// </summary>
internal static class SceneSnapFixtures
{
    public static readonly Guid ProjectId = new("20212223-2425-2627-2829-2a2b2c2d2e2f");
    public static readonly Guid RevisionId = new("30313233-3435-3637-3839-3a3b3c3d3e3f");
    public const string SpatialReferenceId = "test.spatial-reference/v2";
    public const string DefinitionFingerprint = "aabbccddeeff00112233445566778899aabbccddeeff00112233445566778899";

    public const double FrameWidth = 800;
    public const double FrameHeight = 800;
    public const double CenterX = 400;
    public const double CenterY = 400;

    public static SceneSnapPolicy V1(SceneSnapKinds kinds = SceneSnapKinds.All) => new(SceneSnapPolicy.V1Version, kinds);

    public static SceneSnapLogicalPointer Center(double offsetX = 0, double offsetY = 0)
        => new(CenterX + offsetX, CenterY + offsetY);

    public static SceneSnapFrameScalars Scalars(
        double zoom = 1.0, double cameraX = 0, double cameraY = 0,
        double width = FrameWidth, double height = FrameHeight)
        => new(zoom, cameraX, cameraY, width, height);

    public static PresentationContext Context(long generation = 1) => Context(Guid.NewGuid(), generation);

    public static PresentationContext Context(Guid mapId, long generation = 1)
        => PresentationContextFactory.ForContentProjection(
            PresentationContextFactory.FromValidatedWorkspace(
                new ValidatedWorkspaceContext
                {
                    MapId = mapId,
                    BranchId = null,
                    RootHistoryId = Guid.NewGuid(),
                    HistoricalTime = HistoricalTime.Epoch,
                },
                viewportGeneration: generation));

    public static SceneSnapshot Snapshot(params SceneItem[] items)
        => SnapshotLayers(new SceneLayer(SceneLayerIds.MapGeometry, 1, items));

    public static SceneSnapshot SnapshotLayers(params SceneLayer[] layers)
    {
        var mapId = Guid.NewGuid();
        var initialState = MapInitialStateContentIdentity.FromAuthoritativeRead(ProjectId, mapId, RevisionId);
        var spatialReference = SpatialReferenceDefinitionIdentity.FromValidatedDefinition(
            ProjectId, SpatialReferenceId, 2, DefinitionFingerprint);
        var context = Context(mapId);
        var identity = SceneContentIdentity.Compute(context, initialState, spatialReference);
        return new SceneSnapshot(context, snapshotVersion: 1, layers, identity, initialState, spatialReference);
    }

    /// <summary>同 SCID、不同对象引用的第二份快照（G2 FIX-01 fail-open 夹具）。</summary>
    public static (SceneSnapshot First, SceneSnapshot Second) SameIdentityDifferentInstances(SceneItem[] items)
    {
        var mapId = Guid.NewGuid();
        var rootHistoryId = Guid.NewGuid(); // 两个实例共享全部上下文输入 ⇒ 同 SCID
        var initialState = MapInitialStateContentIdentity.FromAuthoritativeRead(ProjectId, mapId, RevisionId);
        var spatialReference = SpatialReferenceDefinitionIdentity.FromValidatedDefinition(
            ProjectId, SpatialReferenceId, 2, DefinitionFingerprint);

        SceneSnapshot Build()
        {
            var context = PresentationContextFactory.ForContentProjection(
                PresentationContextFactory.FromValidatedWorkspace(
                    new ValidatedWorkspaceContext
                    {
                        MapId = mapId,
                        BranchId = null,
                        RootHistoryId = rootHistoryId,
                        HistoricalTime = HistoricalTime.Epoch,
                    },
                    viewportGeneration: 1));
            var identity = SceneContentIdentity.Compute(context, initialState, spatialReference);
            return new SceneSnapshot(context, snapshotVersion: 1,
                new[] { new SceneLayer(SceneLayerIds.MapGeometry, 1, items) }, identity, initialState, spatialReference);
        }
        return (Build(), Build());
    }

    // ---------- 受控身份源（ItemId ordinal 平局测试用；共享固定 mapId 使 ordinal 只由受控段决定）----------

    public static readonly Guid ControlledMapId = new("10111213-1415-1617-1819-1a1b1c1d1e1f");
    public static readonly Guid OrderedObjectIdentity1 = new("00000000-0000-0000-0000-000000000001");
    public static readonly Guid OrderedObjectIdentity2 = new("00000000-0000-0000-0000-000000000002");

    public static SceneItemSource ControlledSource(string objectTypeKey, Guid objectIdentityId)
        => new(ControlledMapId, objectIdentityId, Guid.NewGuid(), RevisionId, objectTypeKey);

    // ---------- 项构建 ----------

    public static ScenePointItem PointItem(double x, double y, double radius = 1.0)
        => new(
            new SceneItemSource(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), RevisionId, "point_of_interest"),
            new ScenePoint(x, y),
            new SceneStyle(new SceneColor(200, 10, 10, 255), null, 0, radius));

    public static ScenePointItem PointItemControlled(double x, double y, Guid objectIdentityId)
        => new(
            ControlledSource("point_of_interest", objectIdentityId),
            new ScenePoint(x, y),
            new SceneStyle(new SceneColor(200, 10, 10, 255), null, 0, 1.0));

    public static SceneLineItem LineItem(params ScenePolyline[] parts)
        => new(
            new SceneItemSource(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), RevisionId, "river"),
            parts,
            new SceneStyle(null, new SceneColor(0, 90, 200, 255), 1.0, 0));

    public static ScenePolygonItem PolygonItem(params ScenePoint[] ring)
        => new(
            new SceneItemSource(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), RevisionId, "landmass"),
            new[] { new ScenePolygonRings(new[] { new SceneRing(ring) }) },
            new SceneStyle(new SceneColor(10, 20, 30, 255), null, 0, 0));

    public static ScenePolyline Polyline(params ScenePoint[] vertices) => new(vertices);
}
