using System;
using System.Collections.Generic;
using WorldView.Application.Abstractions;
using WorldView.Presentation.Identity;
using WorldView.Presentation.Scene;
using Xunit;

namespace WorldView.Presentation.Tests.Scene;

public sealed class SceneContentModelTests
{
    private static SceneItemSource Source(Guid? map = null, Guid? obj = null, Guid? component = null, Guid? revision = null, string objectTypeKey = "point_of_interest")
        => new(
            map ?? Guid.Parse("00010203-0405-0607-0809-0a0b0c0d0e0f"),
            obj ?? Guid.Parse("11121314-1516-1718-191a-1b1c1d1e1f20"),
            component ?? Guid.Parse("21222324-2526-2728-292a-2b2c2d2e2f30"),
            revision ?? Guid.Parse("31323334-3536-3738-393a-3b3c3d3e3f40"),
            objectTypeKey);

    [Fact]
    public void SceneContentFingerprint_PinnedPointVectorMatches()
    {
        var style = new SceneStyle(
            fillColor: null,
            strokeColor: new SceneColor(48, 96, 144, 255),
            strokeWidth: 0.25,
            markerRadius: 1.5);

        var input = SceneFingerprintInput.ForPoint(new ScenePoint(1.5, -2.0), style);
        var fingerprint = SceneContentFingerprint.Compute(in input);
        Assert.Equal(
            "contentfp:f966da7501344f8a0bc93e74d14cf42383a0dc0a9793ecff6853fdb904af4070",
            fingerprint.ToString());
        Assert.Equal(-1980462308, fingerprint.GetHashCode());
        Assert.False(default(SceneContentFingerprint).IsValid);
    }

    [Fact]
    public void SceneContentFingerprint_PinnedBackgroundVectorMatches()
    {
        var input = SceneFingerprintInput.ForBackground("builtin-neutral-background/v1");
        Assert.Equal(
            "contentfp:e68464f8b7c1e92d92ef9971b9ab7fc899619d60a2228416acfabf0ec16a5d51",
            SceneContentFingerprint.Compute(in input).ToString());
        Assert.Throws<ArgumentException>(() => SceneContentFingerprint.ComputeBackground("   "));
    }

    [Fact]
    public void SceneContentFingerprint_PinnedLineVectorMatches()
    {
        var style = new SceneStyle(
            fillColor: null,
            strokeColor: new SceneColor(0, 0, 0, 255),
            strokeWidth: 1,
            markerRadius: 0);
        var line = new ScenePolyline(new[] { new ScenePoint(0, 0), new ScenePoint(1, 1) });

        Assert.Equal(
            "contentfp:cee855c391292ce5dcea96dbec8fa6b3d1b480187f61a2d1f1ed46e5f8ce8159",
            SceneContentFingerprint.ComputeLine(new[] { line }, style).ToString());
    }

    [Fact]
    public void PointAndLineRejectStylesThatProduceNoVisibleInk()
    {
        var invisiblePointStyle = new SceneStyle(null, null, 0, 1);
        Assert.Throws<ArgumentException>(() =>
            SceneContentFingerprint.ComputePoint(new ScenePoint(1, 2), invisiblePointStyle));
        Assert.Throws<ArgumentException>(() =>
            new ScenePointItem(Source(), new ScenePoint(1, 2), invisiblePointStyle));

        var invisibleLineStyle = new SceneStyle(null, null, 0, 0);
        var parts = new[] { new ScenePolyline(new[] { new ScenePoint(0, 0), new ScenePoint(1, 1) }) };
        Assert.Throws<ArgumentException>(() => SceneContentFingerprint.ComputeLine(parts, invisibleLineStyle));
        Assert.Throws<ArgumentException>(() =>
            new SceneLineItem(Source(objectTypeKey: "river"), parts, invisibleLineStyle));
    }

    [Fact]
    public void SceneItemHierarchy_PreservesBackgroundRecordValueSemantics()
    {
        Assert.True(typeof(SceneItem).IsInterface);
        Assert.True(typeof(SceneContentItem).IsAbstract);
        Assert.True(typeof(ScenePointItem).IsSealed);
        Assert.True(typeof(SceneLineItem).IsSealed);
        Assert.True(typeof(ScenePolygonItem).IsSealed);

        var first = new BlankBackgroundItem("background", "neutral/v1");
        var equal = new BlankBackgroundItem("background", "neutral/v1");
        var changed = new BlankBackgroundItem("background", "neutral/v2");
        Assert.Equal(first, equal);
        Assert.NotEqual(first, changed);
        Assert.True(first.ContentFingerprint.IsValid);
    }

    [Fact]
    public void Style01Palette_IsPinnedToApprovedOpaqueRgbaValues()
    {
        Assert.Equal(new SceneColor(231, 184, 91, 255), BuiltinNeutralSceneStyles.PoiPoint.FillColor);
        Assert.Equal(new SceneColor(70, 82, 94, 255), BuiltinNeutralSceneStyles.PoiPoint.StrokeColor);
        Assert.Equal(0.30, BuiltinNeutralSceneStyles.PoiPoint.StrokeWidth);
        Assert.Equal(1.25, BuiltinNeutralSceneStyles.PoiPoint.MarkerRadius);

        Assert.Null(BuiltinNeutralSceneStyles.RiverLine.FillColor);
        Assert.Equal(new SceneColor(86, 140, 175, 255), BuiltinNeutralSceneStyles.RiverLine.StrokeColor);
        Assert.Equal(0.55, BuiltinNeutralSceneStyles.RiverLine.StrokeWidth);
        Assert.Equal(0, BuiltinNeutralSceneStyles.RiverLine.MarkerRadius);

        Assert.Equal(new SceneColor(213, 222, 208, 255), BuiltinNeutralSceneStyles.LandmassPolygon.FillColor);
        Assert.Equal(new SceneColor(122, 135, 116, 255), BuiltinNeutralSceneStyles.LandmassPolygon.StrokeColor);
        Assert.Equal(0.35, BuiltinNeutralSceneStyles.LandmassPolygon.StrokeWidth);
        Assert.Equal(0, BuiltinNeutralSceneStyles.LandmassPolygon.MarkerRadius);
    }

    [Fact]
    public void SceneBounds_EmptyIsDefaultAndUnionIdentity()
    {
        Assert.Equal(default, SceneBounds.Empty);
        Assert.True(SceneBounds.Empty.IsEmpty);
        var bounds = SceneBounds.FromCorners(-2, -1, 3, 4);
        Assert.Equal(bounds, SceneBounds.Union(SceneBounds.Empty, bounds));
        Assert.Equal(bounds, SceneBounds.Union(bounds, SceneBounds.Empty));
    }

    [Fact]
    public void SceneBounds_ExpandZeroIsExactIdentityAndPositiveIsOutward()
    {
        var bounds = SceneBounds.FromCorners(1, 2, 3, 4);
        Assert.Equal(bounds, bounds.Expand(0));

        var expanded = bounds.Expand(0.5);
        Assert.True(expanded.MinX < 0.5);
        Assert.True(expanded.MinY < 1.5);
        Assert.True(expanded.MaxX > 3.5);
        Assert.True(expanded.MaxY > 4.5);
        Assert.Throws<ArgumentOutOfRangeException>(() => bounds.Expand(-0.1));
    }

    [Fact]
    public void GeometryContainersCopyAndValidateCoordinates()
    {
        var source = new List<ScenePoint> { new(0, 0), new(1, 1), new(2, 0) };
        var ring = new SceneRing(source);
        source.Clear();
        Assert.Equal(3, ring.Vertices.Count);

        Assert.Throws<ArgumentException>(() => new ScenePolyline(new[] { new ScenePoint(1, 1) }));
        Assert.Throws<ArgumentException>(() => new SceneRing(new[] { new ScenePoint(0, 0), new ScenePoint(0, 0), new ScenePoint(0, 0) }));
        Assert.Throws<ArgumentException>(() => new SceneRing(new[] { new ScenePoint(0, 0), new ScenePoint(1, 0), new ScenePoint(0, 1), new ScenePoint(0, 0) }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScenePolyline(new[] { new ScenePoint(double.NaN, 0), new ScenePoint(1, 1) }));
        Assert.Throws<ArgumentException>(() => Source(objectTypeKey: "unknown"));
    }

    [Fact]
    public void ContentItemsHaveStableIdsBoundsAndFingerprintEquality()
    {
        var source = Source();
        var style = new SceneStyle(new SceneColor(1, 2, 3, 255), new SceneColor(4, 5, 6, 255), 0.4, 1.25);
        var point = new ScenePointItem(source, new ScenePoint(10, 20), style);
        var same = new ScenePointItem(source, new ScenePoint(10, 20), style);
        var changed = new ScenePointItem(source, new ScenePoint(11, 20), style);

        Assert.Equal("scene.item.point.v1/00010203-0405-0607-0809-0a0b0c0d0e0f/11121314-1516-1718-191a-1b1c1d1e1f20/21222324-2526-2728-292a-2b2c2d2e2f30", point.ItemId);
        Assert.Equal(point, same);
        Assert.Equal(point.GetHashCode(), same.GetHashCode());
        Assert.NotEqual(point, changed);
        Assert.Equal(SceneBounds.FromCorners(10, 20, 10, 20), point.GeometryBounds);
        Assert.True(point.RenderBounds.MinX < 10);
        Assert.True(point.RenderBounds.MaxX > 10);
    }

    [Fact]
    public void PolygonItem_UsesAllRingCoordinatesAndSupportsFillOnlyBounds()
    {
        var ring = new SceneRing(new[] { new ScenePoint(0, 0), new ScenePoint(2, 0), new ScenePoint(1, 1) });
        var polygon = new ScenePolygonRings(new[] { ring });
        var style = new SceneStyle(new SceneColor(213, 222, 208, 255), null, 0, 0);
        var item = new ScenePolygonItem(Source(objectTypeKey: "landmass"), new[] { polygon }, style);

        Assert.Equal("scene.item.polygon.v1/00010203-0405-0607-0809-0a0b0c0d0e0f/11121314-1516-1718-191a-1b1c1d1e1f20/21222324-2526-2728-292a-2b2c2d2e2f30", item.ItemId);
        Assert.Equal(SceneBounds.FromCorners(0, 0, 2, 1), item.GeometryBounds);
        Assert.Equal(item.GeometryBounds, item.RenderBounds);
        Assert.True(item.ContentFingerprint.IsValid);
        Assert.Throws<ArgumentException>(() =>
            new ScenePolygonItem(Source(objectTypeKey: "landmass"), new[] { polygon }, new SceneStyle(null, null, 0, 0)));
    }

    [Fact]
    public void SnapshotAggregatesContentBoundsAndDiagnostics()
    {
        var pointStyle = new SceneStyle(new SceneColor(1, 2, 3, 255), new SceneColor(4, 5, 6, 255), 0.4, 1.25);
        var lineStyle = new SceneStyle(null, new SceneColor(7, 8, 9, 255), 0.6, 0);
        var point = new ScenePointItem(Source(), new ScenePoint(1, 2), pointStyle);
        var lineSource = Source(component: Guid.Parse("41424344-4546-4748-494a-4b4c4d4e4f50"), objectTypeKey: "river");
        var line = new SceneLineItem(lineSource,
            new[] { new ScenePolyline(new[] { new ScenePoint(5, 6), new ScenePoint(7, 8) }) }, lineStyle);
        var context = new PresentationContext(
            Guid.Parse("00010203-0405-0607-0809-0a0b0c0d0e0f"), null,
            Guid.Parse("10111213-1415-1617-1819-1a1b1c1d1e1f"),
            WorldView.Domain.Time.HistoricalTime.Epoch,
            WorldStateRevision.NotEvaluated.Instance,
            ProjectionDefinition.NotConfigured.Instance,
            PresentationTokens.BuiltinNeutralStyle,
            PresentationTokens.BuiltinFontBaseline,
            1, PresentationAssemblerVersions.ContentProjection);
        var mapIdentity = MapInitialStateContentIdentity.FromAuthoritativeRead(
            Guid.Parse("51525354-5556-5758-595a-5b5c5d5e5f60"),
            context.MapId,
            Guid.Parse("61626364-6566-6768-696a-6b6c6d6e6f70"));
        var spatialIdentity = SpatialReferenceDefinitionIdentity.FromValidatedDefinition(
            Guid.Parse("51525354-5556-5758-595a-5b5c5d5e5f60"),
            "test.spatial-reference/v1",
            1,
            "aabbccddeeff00112233445566778899aabbccddeeff00112233445566778899");
        var contentIdentity = SceneContentIdentity.Compute(context, mapIdentity, spatialIdentity);
        var snapshot = new SceneSnapshot(context, 1, new[]
        {
            new SceneLayer("content", 1, new SceneItem[] { point, line })
        }, contentIdentity, mapIdentity, spatialIdentity);

        Assert.Equal(1, snapshot.Diagnostics.PointItemCount);
        Assert.Equal(1, snapshot.Diagnostics.LineItemCount);
        Assert.Equal(0, snapshot.Diagnostics.PolygonItemCount);
        Assert.Equal(2, snapshot.Diagnostics.ItemCount);
        Assert.Equal(1, snapshot.GeometryBounds.MinX);
        Assert.Equal(8, snapshot.GeometryBounds.MaxY);
        Assert.True(snapshot.RenderBounds.MinX < snapshot.GeometryBounds.MinX);
        Assert.True(snapshot.RenderBounds.MaxX > snapshot.GeometryBounds.MaxX);
    }
}
