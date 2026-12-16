using System;
using System.Collections.Generic;
using WorldView.Application.Abstractions;
using WorldView.Domain.Time;
using WorldView.Presentation.Identity;
using WorldView.Presentation.Scene;

namespace WorldView.Presentation.Tests.Scene.HitTesting;

/// <summary>
/// G3 命中测试共享夹具构建器（PRA-03 G3 设计 V0.3 §7 夹具族）。
/// 坐标默认 dyadic（整数/半/四分之一），binary64 精确表示；身份构造沿用
/// ViewportQueryRegionTests / SnapshotSpatialIndexTests 的既有模式。
/// </summary>
internal static class SceneHitFixtures
{
    public static readonly Guid ProjectId = new("20212223-2425-2627-2829-2a2b2c2d2e2f");
    public static readonly Guid RevisionId = new("30313233-3435-3637-3839-3a3b3c3d3e3f");
    public const string SpatialReferenceId = "test.spatial-reference/v2";
    public const string DefinitionFingerprint = "aabbccddeeff00112233445566778899aabbccddeeff00112233445566778899";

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

    public static SceneSnapshot SnapshotLayer(int order, params SceneItem[] items)
        => SnapshotLayers(new SceneLayer(SceneLayerIds.MapGeometry, order, items));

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

    // ---------- 项构建 ----------

    public static SceneItemSource Source(string objectTypeKey)
        => new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), RevisionId, objectTypeKey);

    public static ScenePointItem PointItem(double x, double y, SceneStyle style)
        => new(Source("point_of_interest"), new ScenePoint(x, y), style);

    public static SceneLineItem LineItem(SceneStyle style, params ScenePolyline[] parts)
        => new(Source("river"), parts, style);

    public static ScenePolyline Polyline(params ScenePoint[] vertices) => new(vertices);

    public static ScenePolygonItem PolygonItem(SceneStyle style, params ScenePolygonRings[] polygons)
        => new(Source("landmass"), polygons, style);

    public static ScenePolygonRings Polygon(params SceneRing[] rings) => new(rings);

    public static SceneRing Ring(params ScenePoint[] vertices) => new(vertices);

    // ---------- 风格（公开构造器即可达的全部组合） ----------

    public static SceneStyle FillOnly(byte r = 200) => FillOnly(r, (byte)(r / 2), (byte)(r / 3));
    public static SceneStyle FillOnly(byte rr, byte g, byte b) => new(new SceneColor(rr, g, b, 255), null, 0, 0);

    public static SceneStyle StrokeOnly(double width) => new(null, new SceneColor(0, 90, 200, 255), width, 0);

    public static SceneStyle FillAndStroke(double width) => new(new SceneColor(200, 10, 10, 255), new SceneColor(0, 90, 200, 255), width, 0);

    /// <summary>Point 风格：fill 半径由 markerRadius 承载。</summary>
    public static SceneStyle PointFillOnly(double radius, byte rr = 200) => new(new SceneColor(rr, 100, 100, 255), null, 0, radius);

    public static SceneStyle PointStrokeOnly(double radius, double width) => new(null, new SceneColor(0, 90, 200, 255), width, radius);

    public static SceneStyle PointFillAndStroke(double radius, double width) => new(new SceneColor(200, 10, 10, 255), new SceneColor(0, 90, 200, 255), width, radius);
}
