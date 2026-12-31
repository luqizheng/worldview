using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using WorldView.Application.Abstractions;
using WorldView.Domain.Time;
using WorldView.Presentation.Assembly;
using WorldView.Presentation.Identity;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Scene.Caching;
using WorldView.Presentation.Scene.Chunking;
using WorldView.Presentation.Scene.Lod;
using WorldView.Presentation.Scene.Preparation;
using WorldView.Presentation.Tests.TestSupport;
using Xunit;

namespace WorldView.Presentation.Tests.Scene;

public sealed class Pra05CoreContractTests
{
    private static readonly Guid ProjectId = new("50515253-5455-5657-5859-5a5b5c5d5e5f");
    private static readonly Guid RevisionId = new("60616263-6465-6667-6869-6a6b6c6d6e6f");
    private static readonly Guid MapSpaceId = new("70717273-7475-7677-7879-7a7b7c7d7e7f");
    private const string SpatialReferenceId = "pra05-test-local-cartesian/v1";
    private static readonly string DefinitionFingerprint = new('b', 64);

    private static PresentationContext Context()
        => TestContexts.Create(
            historicalTime: HistoricalTime.Epoch,
            viewportGeneration: 1,
            sceneAssemblerVersion: PresentationAssemblerVersions.ContentProjection);

    private static SceneItemSource Source(string objectTypeKey, out Guid objectId)
    {
        objectId = Guid.NewGuid();
        var context = Context();
        return new SceneItemSource(context.MapId, objectId, Guid.NewGuid(), RevisionId, objectTypeKey);
    }

    private static ScenePointItem Point(SceneItemSource source, double x, double y)
        => new(source, new ScenePoint(x, y), BuiltinNeutralSceneStyles.PoiPoint);

    private static SceneLineItem Line(SceneItemSource source, params ScenePoint[] vertices)
        => new(source, new[] { new ScenePolyline(vertices) }, BuiltinNeutralSceneStyles.RiverLine);

    private static ScenePolygonItem Polygon(SceneItemSource source, params ScenePoint[] vertices)
        => new(source, new[] { new ScenePolygonRings(new[] { new SceneRing(vertices) }) },
            BuiltinNeutralSceneStyles.LandmassPolygon);

    private static SceneSnapshot BuildSnapshot(params SceneItem[] items)
    {
        var context = Context();
        var mapIdentity = MapInitialStateContentIdentity.FromAuthoritativeRead(ProjectId, context.MapId, RevisionId);
        var spatialIdentity = SpatialReferenceDefinitionIdentity.FromValidatedDefinition(
            ProjectId, SpatialReferenceId, 1, DefinitionFingerprint);
        var identity = SceneContentIdentity.Compute(context, mapIdentity, spatialIdentity);
        return new SceneSnapshot(
            context, 1, new[] { new SceneLayer(SceneLayerIds.MapGeometry, 1, items) },
            identity, mapIdentity, spatialIdentity);
    }

    private static ChunkGridSpec Grid(int version = 1)
        => new(MapSpaceId, "pra05-test-grid", version, 0, 0, 10, 10);

    private static LodSelection FullDetailSelection(string policyVersion = "pra05-lod-policy-identity-v1")
        => LodSelector.Select(1, null, LodPolicy.FullDetailIdentity(policyVersion));

    private static ChunkPreparationOptions Options(SceneSnapshot source, int maxChunks = 128,
        FragmentCache? fragmentCache = null, ChunkSceneCache? chunkCache = null,
        LargeFeaturePolicy? largeFeaturePolicy = null, LodPolicy? lodPolicy = null,
        ISceneCandidateQuery? query = null, string styleRevision = "pra05-neutral-style-v1",
        OverviewVisibleSetPolicy? visibleSetPolicy = null)
        => new(Grid(), lodPolicy ?? LodPolicy.FullDetailIdentity(), largeFeaturePolicy ?? LargeFeaturePolicy.Disabled,
            styleRevision, maxChunks, query, fragmentCache, chunkCache, visibleSetPolicy);

    private static PreparedViewportRequest Viewport(long generation = 1,
        double width = 10, double height = 10, double renderScaling = 10,
        double cameraX = 0, double cameraY = 0, double zoom = 1)
        => new(width, height, renderScaling, cameraX, cameraY, zoom, generation);

    // ---- P05-01 partition / addressing ----

    [Fact]
    public void ChunkGrid_HalfOpenPointOwnership_NegativeAndExactBoundaries()
    {
        var grid = Grid();
        Assert.Equal(grid.AddressOf(-1, 0), grid.AddressOfPoint(new ScenePoint(-0.0001, 0)));
        Assert.Equal(grid.AddressOf(0, 0), grid.AddressOfPoint(new ScenePoint(0, 0)));
        Assert.Equal(grid.AddressOf(1, 0), grid.AddressOfPoint(new ScenePoint(10, 0)));
        Assert.Equal(grid.AddressOf(-1, -1), grid.AddressOfPoint(new ScenePoint(-10, -10)));
        Assert.Equal(grid.AddressOf(0, 0), grid.AddressOfPoint(new ScenePoint(9.999999, 9.999999)));
        Assert.Equal(grid.AddressOf(0, 0), grid.AddressOf(0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ChunkGridSpec(MapSpaceId, "grid", 1, 0, 0, 0, 10));
        Assert.Throws<OverflowException>(() => grid.AddressOfPoint(new ScenePoint(double.NaN, 0)));
        Assert.Throws<OverflowException>(() => grid.AddressOfPoint(new ScenePoint(double.MaxValue, 0)));
    }

    [Fact]
    public void ChunkGrid_CandidateRange_IsClosedEnvelopeConservative()
    {
        var grid = Grid();
        var range = grid.GetCandidateRange(SceneBounds.FromCorners(-10, -10, 10, 10));
        Assert.Equal(new ChunkRange(-1, -1, 1, 1), range);
        // Geometry ending exactly on a shared line conservatively references the positive cell.
        var touching = grid.GetCandidateRange(SceneBounds.FromCorners(1, 1, 10, 10));
        Assert.Equal(1, touching.MaxX);
        Assert.Equal(1, touching.MaxY);
        Assert.True(grid.TryGetCandidateRange(SceneBounds.Empty, out var empty));
        Assert.True(empty.IsEmpty);
        Assert.True(new ChunkRange(0, 0, long.MaxValue, 1).SpanExceeds(10));
    }

    [Fact]
    public void ChunkGrid_Enumerate_Deterministic_AndRejectsExtremeRanges()
    {
        var grid = Grid();
        var chunks = grid.EnumerateChunks(new ChunkRange(-1, -1, 1, 0), maxChunks: 10);
        Assert.Equal(new[]
        {
            grid.AddressOf(-1, -1), grid.AddressOf(0, -1), grid.AddressOf(1, -1),
            grid.AddressOf(-1, 0), grid.AddressOf(0, 0), grid.AddressOf(1, 0),
        }, chunks);
        Assert.Throws<InvalidOperationException>(() =>
            grid.EnumerateChunks(new ChunkRange(0, 0, 10, 10), maxChunks: 10));
        Assert.Equal("70717273-7475-7677-7879-7a7b7c7d7e7f/pra05-test-grid/v1/L0/-1/2",
            grid.AddressOf(-1, 2).ToString());
        Assert.NotEqual(grid.AddressOf(-1, 2), Grid(version: 2).AddressOf(-1, 2));
    }

    [Fact]
    public void CandidateQuery_WrapsSnapshotIndex_AndFailsOpenWithoutSecondIndex()
    {
        var point = Point(Source("point_of_interest", out _), 1, 1);
        var line = Line(Source("river", out _), new ScenePoint(-20, 0), new ScenePoint(20, 0));
        var source = BuildSnapshot(point, line);
        var adapter = new SnapshotSpatialIndexCandidateQuery(source.SpatialIndex);
        var bounds = SceneBounds.FromCorners(-5, -5, 5, 5);
        var direct = source.SpatialIndex.Query(source, bounds);
        var viaAdapter = adapter.Query(source, bounds);
        Assert.Equal(direct.Select(static e => e.ItemId), viaAdapter.Select(static e => e.ItemId));
        Assert.Empty(adapter.Query(source, SceneBounds.Empty));

        // Mismatched index -> eligible entries from the requested snapshot, never the other index.
        var other = BuildSnapshot(Point(Source("point_of_interest", out _), 50, 50));
        var mismatched = new SnapshotSpatialIndexCandidateQuery(other.SpatialIndex);
        var open = mismatched.Query(source, bounds);
        Assert.Equal(source.SpatialIndex.Query(source, bounds).Select(static e => e.ItemId),
            open.Select(static e => e.ItemId));
        Assert.Equal(2, mismatched.QueryAll(source).Count);
    }

    [Fact]
    public void ChunkGridCandidateQuery_MatchesLinearIndex_ForCellsAndMultiCellRanges_AndBuildsOnce()
    {
        var items = new List<SceneItem>
        {
            Point(Source("point_of_interest", out _), 1, 1),
            Point(Source("point_of_interest", out _), 10, 10),
            Point(Source("point_of_interest", out _), -7, 4),
            Line(Source("river", out _), new ScenePoint(-20, 0), new ScenePoint(20, 0)),
            Polygon(Source("landmass", out _),
                new ScenePoint(-18, -12), new ScenePoint(18, -12), new ScenePoint(18, 12),
                new ScenePoint(-18, 12)),
        };
        var source = BuildSnapshot(items.ToArray());
        var grid = Grid();
        var query = new ChunkGridCandidateQuery(grid);
        var boundsToCheck = new List<SceneBounds>
        {
            SceneBounds.FromCorners(-10, -10, 0, 0),
            SceneBounds.FromCorners(0, 0, 10, 10),
            SceneBounds.FromCorners(-25, -20, 25, 20),
            SceneBounds.FromCorners(4, 4, 14, 14),
            SceneBounds.FromCorners(100, 100, 120, 120),
            SceneBounds.FromCorners(-9.5, -9.5, 9.5, 9.5),
        };
        foreach (var bounds in boundsToCheck)
        {
            var expected = source.SpatialIndex.Query(source, bounds).Select(static e => e.ItemId).ToArray();
            var actual = query.Query(source, bounds).Select(static e => e.ItemId).ToArray();
            Assert.Equal(expected, actual);
        }
        Assert.Empty(query.Query(source, SceneBounds.Empty));
        Assert.Equal(1, query.IndexBuildCount);
        Assert.Equal(source.SpatialIndex.QueryAll(source).Select(static e => e.ItemId),
            query.QueryAll(source).Select(static e => e.ItemId));

        // A second snapshot gets its own index; the first is not reused across snapshots.
        var other = BuildSnapshot(Point(Source("point_of_interest", out _), 2, 2));
        Assert.Equal(other.SpatialIndex.Query(other, boundsToCheck[0]).Select(static e => e.ItemId),
            query.Query(other, boundsToCheck[0]).Select(static e => e.ItemId));
        Assert.Equal(2, query.IndexBuildCount);
    }

    [Fact]
    public void ChunkGridCandidateQuery_HugeUnindexedBounds_StillMatchLinearIndex()
    {
        var huge = Line(Source("river", out _), new ScenePoint(-150, -150), new ScenePoint(150, 150));
        var small = Point(Source("point_of_interest", out _), 5, 5);
        var source = BuildSnapshot(huge, small);
        var query = new ChunkGridCandidateQuery(Grid());
        var boundsToCheck = new SceneBounds[]
        {
            SceneBounds.FromCorners(-10, -10, 0, 0),
            SceneBounds.FromCorners(0, 0, 10, 10),
            SceneBounds.FromCorners(-160, -160, 160, 160),
            SceneBounds.FromCorners(100, 100, 120, 120),
        };
        foreach (var bounds in boundsToCheck)
        {
            Assert.Equal(
                source.SpatialIndex.Query(source, bounds).Select(static e => e.ItemId),
                query.Query(source, bounds).Select(static e => e.ItemId));
        }
    }

    [Fact]
    public void ChunkGridCandidateQuery_LargeMultiCellResult_UsesBitsetPathAndMatchesLinearIndex()
    {
        var items = new List<SceneItem>();
        for (var i = 0; i < 4_200; i++)
            items.Add(Point(Source("point_of_interest", out _), (i % 40) * 0.25, (i / 40) * 0.25));
        // Spans four cells so its ordinal repeats in each intersecting cell and must be deduplicated.
        items.Add(Polygon(Source("landmass", out _),
            new ScenePoint(1, 1), new ScenePoint(11, 1), new ScenePoint(11, 11), new ScenePoint(1, 11)));
        var source = BuildSnapshot(items.ToArray());
        var bounds = SceneBounds.FromCorners(-1, -1, 12, 12);
        var query = new ChunkGridCandidateQuery(Grid());
        Assert.Equal(
            source.SpatialIndex.Query(source, bounds).Select(static e => e.ItemId),
            query.Query(source, bounds).Select(static e => e.ItemId));
    }

    [Fact]
    public void OverviewVisibleSet_UnderBudget_IsIdentityEquivalent_AndPolicyValidates()
    {
        var items = new List<SceneItem>();
        for (var i = 0; i < 6; i++)
            items.Add(Point(Source("point_of_interest", out _), 1 + i, 4));
        var source = BuildSnapshot(items.ToArray());
        var request = Viewport(cameraX: 4, cameraY: 4);
        var identity = PreparedSceneContentBuilder.Build(source, request, Options(source));
        var policy = new OverviewVisibleSetPolicy("pra05-visible-set-test-v1", 100);
        var budgeted = PreparedSceneContentBuilder.Build(source, request,
            Options(source, visibleSetPolicy: policy));
        Assert.True(identity.Succeeded);
        Assert.True(budgeted.Succeeded);
        Assert.Equal(identity.Content!.DrawItems.Select(static item => item.Item.ItemId),
            budgeted.Content!.DrawItems.Select(static item => item.Item.ItemId));
        Assert.Equal(identity.Content.Diagnostics.FragmentCount, budgeted.Content.Diagnostics.FragmentCount);
        Assert.Equal("identity", identity.Content.Diagnostics.VisibleSetPolicyKey);
        Assert.Equal(policy.IdentityKey, budgeted.Content.Diagnostics.VisibleSetPolicyKey);
        Assert.Equal(6, budgeted.Content.Diagnostics.VisibleSetCandidateCount);
        Assert.Equal(6, budgeted.Content.Diagnostics.VisibleSetSelectedCount);
        Assert.Equal(0, budgeted.Content.Diagnostics.VisibleSetSuppressedCount);
        Assert.Throws<ArgumentException>(() => new OverviewVisibleSetPolicy(" ", 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => new OverviewVisibleSetPolicy("v1", 0));
    }

    [Fact]
    public void OverviewVisibleSet_UnderBudget_DoesNotBuildFullGridIndex()
    {
        var items = new List<SceneItem>();
        for (var i = 0; i < 6; i++)
            items.Add(Point(Source("point_of_interest", out _), 1 + i, 4));
        var source = BuildSnapshot(items.ToArray());
        var query = new ChunkGridCandidateQuery(Grid());
        var policy = new OverviewVisibleSetPolicy("pra05-visible-set-test-v1", 100);
        var budgeted = PreparedSceneContentBuilder.Build(source, Viewport(cameraX: 4, cameraY: 4),
            Options(source, query: query, visibleSetPolicy: policy));
        Assert.True(budgeted.Succeeded);
        Assert.Equal(6, budgeted.Content!.DrawItems.Count);
        Assert.Equal(0, query.IndexBuildCount);
    }

    [Fact]
    public void OverviewVisibleSet_SelectsNonPointsByExtentThenOrdinal_AndBuildsOnlySelectedFragments()
    {
        var point1 = Point(Source("point_of_interest", out _), 1, 1);
        var point2 = Point(Source("point_of_interest", out _), 2, 1);
        var polygon = Polygon(Source("landmass", out _),
            new ScenePoint(1, 2), new ScenePoint(8, 2), new ScenePoint(8, 8), new ScenePoint(1, 8));
        var shortLine = Line(Source("river", out _), new ScenePoint(1, 6), new ScenePoint(2, 6));
        var longLine = Line(Source("river", out _), new ScenePoint(1, 4), new ScenePoint(7, 4));
        var source = BuildSnapshot(point1, point2, polygon, shortLine, longLine);
        var request = Viewport(cameraX: 4.5, cameraY: 4.5);
        var policy = new OverviewVisibleSetPolicy("pra05-visible-set-test-v1", 2);
        var first = PreparedSceneContentBuilder.Build(source, request, Options(source, visibleSetPolicy: policy));
        var second = PreparedSceneContentBuilder.Build(source, request, Options(source, visibleSetPolicy: policy));
        Assert.True(first.Succeeded);
        Assert.True(second.Succeeded);
        var content = first.Content!;
        Assert.Equal(new[] { polygon.ItemId, longLine.ItemId },
            content.DrawItems.Select(static item => item.Item.ItemId).ToArray());
        Assert.Equal(content.DrawItems.Select(static item => item.Item.ItemId),
            second.Content!.DrawItems.Select(static item => item.Item.ItemId));
        Assert.Equal(5, content.Diagnostics.VisibleSetCandidateCount);
        Assert.Equal(2, content.Diagnostics.VisibleSetSelectedCount);
        Assert.Equal(3, content.Diagnostics.VisibleSetSuppressedCount);
        var selectedIds = new HashSet<string>(new[] { polygon.ItemId, longLine.ItemId }, StringComparer.Ordinal);
        var fragmentSourceIds = content.Chunks.SelectMany(static chunk => chunk.Fragments)
            .Concat(content.LargeFeatureFragments)
            .Select(static fragment => fragment.SourceItemId)
            .ToArray();
        Assert.NotEmpty(fragmentSourceIds);
        Assert.All(fragmentSourceIds, id => Assert.Contains(id, selectedIds));
        Assert.DoesNotContain(point1.ItemId, fragmentSourceIds);
        Assert.DoesNotContain(point2.ItemId, fragmentSourceIds);
        Assert.DoesNotContain(shortLine.ItemId, fragmentSourceIds);
    }

    [Fact]
    public void OverviewVisibleSet_LabelsFilterToSelectedObjectsOnlyWhenSuppressionOccurs()
    {
        var polygonSource = Source("landmass", out var polygonObjectId);
        var pointSource = Source("point_of_interest", out var pointObjectId);
        var polygon = Polygon(polygonSource,
            new ScenePoint(1, 1), new ScenePoint(8, 1), new ScenePoint(8, 8), new ScenePoint(1, 8));
        var point = Point(pointSource, 2, 2);
        var labels = new WorldView.Presentation.Text.MapLabelContent(
            new[]
            {
                new WorldView.Presentation.Text.LabelSourceEntry(polygonObjectId, "Polygon"),
                new WorldView.Presentation.Text.LabelSourceEntry(pointObjectId, "Point"),
            },
            new[]
            {
                new WorldView.Presentation.Text.LabelCandidate(polygonObjectId, "Polygon", 4, 4),
                new WorldView.Presentation.Text.LabelCandidate(pointObjectId, "Point", 2, 2),
            },
            new WorldView.Presentation.Text.MapLabelSourceDiagnostics(2, 2, 0, 0, 0, 0));
        var source = BuildSnapshotWithLabels(labels, polygon, point);
        var request = Viewport(cameraX: 4.5, cameraY: 4.5);
        var policy = new OverviewVisibleSetPolicy("pra05-visible-set-test-v1", 1);

        var identity = PreparedSceneContentBuilder.Build(source, request, Options(source));
        var underBudget = PreparedSceneContentBuilder.Build(source, request,
            Options(source, visibleSetPolicy: new OverviewVisibleSetPolicy("pra05-visible-set-test-v1", 10)));
        var budgeted = PreparedSceneContentBuilder.Build(source, request, Options(source, visibleSetPolicy: policy));

        Assert.True(identity.Succeeded);
        Assert.True(underBudget.Succeeded);
        Assert.True(budgeted.Succeeded);
        Assert.Null(identity.Content!.VisibleLabelSourceIds);
        Assert.Equal("global", identity.Content.VisibleLabelFilterIdentity);
        Assert.Null(underBudget.Content!.VisibleLabelSourceIds);
        Assert.Equal("global", underBudget.Content.VisibleLabelFilterIdentity);

        var filtered = budgeted.Content!;
        Assert.NotNull(filtered.VisibleLabelSourceIds);
        Assert.Contains(polygonObjectId, filtered.VisibleLabelSourceIds!);
        Assert.DoesNotContain(pointObjectId, filtered.VisibleLabelSourceIds!);
        Assert.NotEqual("global", filtered.VisibleLabelFilterIdentity);
        Assert.Equal(source.LabelSourceFingerprint, source.Labels.LabelSourceFingerprint);
    }

    [Fact]
    public void OverviewVisibleSet_ReservesLabelQuota_ForLabeledPoints()
    {
        var items = new List<SceneItem>();
        for (var i = 0; i < 100; i++)
        {
            items.Add(Polygon(Source("landmass", out _),
                new ScenePoint(i, 0), new ScenePoint(i + 0.5, 0), new ScenePoint(i + 0.5, 0.5)));
        }

        var labeledIds = new List<Guid>();
        var labelEntries = new List<WorldView.Presentation.Text.LabelSourceEntry>();
        var labelCandidates = new List<WorldView.Presentation.Text.LabelCandidate>();
        for (var i = 0; i < 20; i++)
        {
            var pointSource = Source("point_of_interest", out var objectId);
            items.Add(Point(pointSource, 100 + i, 4));
            labeledIds.Add(objectId);
            labelEntries.Add(new WorldView.Presentation.Text.LabelSourceEntry(objectId, $"P{i}"));
            labelCandidates.Add(new WorldView.Presentation.Text.LabelCandidate(objectId, $"P{i}", 100 + i, 4));
        }
        var labels = new WorldView.Presentation.Text.MapLabelContent(
            labelEntries,
            labelCandidates,
            new WorldView.Presentation.Text.MapLabelSourceDiagnostics(20, 20, 0, 0, 0, 0));
        var source = BuildSnapshotWithLabels(labels, items.ToArray());
        var request = Viewport(width: 200, cameraX: 60, cameraY: 4);
        var policy = new OverviewVisibleSetPolicy("pra05-visible-set-test-v1", 50);
        var result = PreparedSceneContentBuilder.Build(source, request,
            Options(source, visibleSetPolicy: policy));

        Assert.True(result.Succeeded);
        var content = result.Content!;
        Assert.Equal(50, content.Diagnostics.VisibleSetSelectedCount);
        Assert.Equal(120, content.Diagnostics.VisibleSetCandidateCount);
        Assert.Equal(70, content.Diagnostics.VisibleSetSuppressedCount);
        Assert.NotNull(content.VisibleLabelSourceIds);
        Assert.Equal(50, content.DrawItems.Count);
        var selectedLabeled = content.DrawItems
            .Where(item => labeledIds.Contains(item.Item.Source.ObjectIdentityId))
            .Select(item => ((ScenePointItem)item.Item).Position.X)
            .OrderBy(x => x)
            .ToArray();
        Assert.Equal(5, selectedLabeled.Length);
        Assert.All(selectedLabeled, x => Assert.InRange(x, 100, 119));
    }

    [Fact]
    public void OverviewVisibleSet_PartialSelection_MatchesFullSortReference_ForLargeCandidateSet()
    {
        var items = new List<SceneItem>();
        var labelEntries = new List<WorldView.Presentation.Text.LabelSourceEntry>();
        var labelCandidates = new List<WorldView.Presentation.Text.LabelCandidate>();
        for (var i = 0; i < 40; i++)
        {
            var extent = 1 + i * 0.25;
            var x = i * 0.5;
            var y = 1;
            var source = Source("landmass", out var objectId);
            items.Add(Polygon(source,
                new ScenePoint(x, y), new ScenePoint(x + extent, y),
                new ScenePoint(x + extent, y + extent), new ScenePoint(x, y + extent)));
            labelEntries.Add(new WorldView.Presentation.Text.LabelSourceEntry(objectId, $"Poly{i}"));
            labelCandidates.Add(new WorldView.Presentation.Text.LabelCandidate(objectId, $"Poly{i}", x, y));
        }
        for (var i = 0; i < 40; i++)
        {
            var x = 20 + i * 0.5;
            var source = Source("point_of_interest", out var objectId);
            items.Add(Point(source, x, 5));
            if (i % 2 == 0)
            {
                labelEntries.Add(new WorldView.Presentation.Text.LabelSourceEntry(objectId, $"Point{i}"));
                labelCandidates.Add(new WorldView.Presentation.Text.LabelCandidate(objectId, $"Point{i}", x, 5));
            }
        }
        var labels = new WorldView.Presentation.Text.MapLabelContent(
            labelEntries,
            labelCandidates,
            new WorldView.Presentation.Text.MapLabelSourceDiagnostics(
                labelEntries.Count, labelCandidates.Count, 0, 0, 0, 0));
        var sourceSnapshot = BuildSnapshotWithLabels(labels, items.ToArray());
        var request = Viewport(width: 100, height: 40, cameraX: 20, cameraY: 8);
        Assert.True(PreparedSceneContentBuilder.TryComputeVisibleBounds(request, out var bounds));
        var query = new ChunkGridCandidateQuery(Grid());
        var candidates = query.QueryLinearOrAll(sourceSnapshot, bounds);
        Assert.Equal(80, candidates.Count);

        var labelSourceIds = labelCandidates.Select(static candidate => candidate.SourceId).ToHashSet();
        var ordered = candidates
            .Select((entry, ordinal) => new
            {
                Ordinal = ordinal,
                entry.ItemId,
                entry.Item.Source.ObjectIdentityId,
                IsPoint = entry.Item is ScenePointItem,
                Extent = entry.Item is ScenePointItem
                    ? 0d
                    : Math.Max(entry.RenderBounds.MaxX - entry.RenderBounds.MinX,
                        entry.RenderBounds.MaxY - entry.RenderBounds.MinY),
                IsLabeled = labelSourceIds.Contains(entry.Item.Source.ObjectIdentityId),
            })
            .OrderBy(static key => key.IsPoint ? 1 : 0)
            .ThenByDescending(static key => key.Extent)
            .ThenBy(static key => key.Ordinal)
            .ToList();

        foreach (var budget in new[] { 1, 5, 25, 50 })
        {
            var policy = new OverviewVisibleSetPolicy("pra05-visible-set-test-v1", budget);
            var built = PreparedSceneContentBuilder.Build(sourceSnapshot, request,
                Options(sourceSnapshot, query: new ChunkGridCandidateQuery(Grid()), visibleSetPolicy: policy));
            Assert.True(built.Succeeded);
            var content = built.Content!;

            var quota = Math.Min(
                budget,
                Math.Max(1, (int)(budget * OverviewVisibleSetPolicy.ReservedLabelBudgetFraction)));
            var expectedIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var key in ordered.Where(static key => key.IsLabeled).Take(quota))
                expectedIds.Add(key.ItemId);
            foreach (var key in ordered)
            {
                if (expectedIds.Count >= budget)
                    break;
                expectedIds.Add(key.ItemId);
            }

            Assert.Equal(budget, content.DrawItems.Count);
            Assert.True(expectedIds.SetEquals(content.DrawItems.Select(static item => item.Item.ItemId)));
            var expectedSourceIds = ordered
                .Where(key => expectedIds.Contains(key.ItemId))
                .Select(static key => key.ObjectIdentityId)
                .ToHashSet();
            Assert.NotNull(content.VisibleLabelSourceIds);
            Assert.True(expectedSourceIds.SetEquals(content.VisibleLabelSourceIds!));
        }
    }

    private static SceneSnapshot BuildSnapshotWithLabels(WorldView.Presentation.Text.MapLabelContent labels, params SceneItem[] items)
    {
        var context = Context();
        var mapIdentity = MapInitialStateContentIdentity.FromAuthoritativeRead(ProjectId, context.MapId, RevisionId);
        var spatialIdentity = SpatialReferenceDefinitionIdentity.FromValidatedDefinition(
            ProjectId, SpatialReferenceId, 1, DefinitionFingerprint);
        var identity = SceneContentIdentity.Compute(context, mapIdentity, spatialIdentity);
        return new SceneSnapshot(
            context, 1, new[] { new SceneLayer(SceneLayerIds.MapGeometry, 1, items) },
            identity, mapIdentity, spatialIdentity, labels);
    }

    [Fact]
    public void OverviewVisibleSet_ChunkCacheKeySeparatesBudgets_AndRebuildsAffectedChunks()
    {
        var items = new List<SceneItem>();
        for (var i = 0; i < 6; i++)
            items.Add(Point(Source("point_of_interest", out _), 1 + i, 4));
        var source = BuildSnapshot(items.ToArray());
        var request = Viewport(cameraX: 4, cameraY: 4);
        var cache = new ChunkSceneCache(64, 1024 * 1024);
        var budget2 = new OverviewVisibleSetPolicy("pra05-visible-set-test-v1", 2);
        var budget3 = new OverviewVisibleSetPolicy("pra05-visible-set-test-v1", 3);
        var first = PreparedSceneContentBuilder.Build(source, request,
            Options(source, chunkCache: cache, visibleSetPolicy: budget2));
        var second = PreparedSceneContentBuilder.Build(source, request,
            Options(source, chunkCache: cache, visibleSetPolicy: budget3));
        Assert.True(first.Succeeded);
        Assert.True(second.Succeeded);
        Assert.Equal(2, first.Content!.DrawItems.Count);
        Assert.Equal(3, second.Content!.DrawItems.Count);
        Assert.Equal(first.Content.Chunks.Count * 2, cache.Misses);
        Assert.Equal(0, cache.Hits);
        Assert.NotEqual(
            ChunkSceneCacheKey.Create(source.ContentIdentity, Grid().AddressOf(0, 0), FullDetailSelection(),
                "style", LargeFeaturePolicy.Disabled.IdentityKey, budget2.IdentityKey),
            ChunkSceneCacheKey.Create(source.ContentIdentity, Grid().AddressOf(0, 0), FullDetailSelection(),
                "style", LargeFeaturePolicy.Disabled.IdentityKey, budget3.IdentityKey));
        Assert.Equal(
            ChunkSceneCacheKey.Create(source.ContentIdentity, Grid().AddressOf(0, 0), FullDetailSelection(),
                "style", LargeFeaturePolicy.Disabled.IdentityKey),
            ChunkSceneCacheKey.Create(source.ContentIdentity, Grid().AddressOf(0, 0), FullDetailSelection(),
                "style", LargeFeaturePolicy.Disabled.IdentityKey, "identity"));
    }

    [Fact]
    public void ChunkGridCandidateQuery_FullMapBounds_SkipsGridIndexAndMatchesLinearOrder()
    {
        var items = new[]
        {
            (SceneItem)Point(Source("point_of_interest", out _), -1, 1),
            Point(Source("point_of_interest", out _), 5, 5),
            Line(Source("river", out _), new ScenePoint(-3, 2), new ScenePoint(7, 2)),
        };
        var source = BuildSnapshot(items);
        var query = new ChunkGridCandidateQuery(Grid());
        var allBounds = source.SpatialIndex.GeometryBounds;
        Assert.True(allBounds.HasContent);
        var actual = query.Query(source, allBounds).Select(static entry => entry.ItemId).ToArray();
        var expected = source.SpatialIndex.QueryAll(source).Select(static entry => entry.ItemId).ToArray();
        Assert.Equal(expected, actual);
        Assert.Equal(0, query.IndexBuildCount);

        // A non-covering query still builds the index and matches the linear contract.
        var subset = query.Query(source, SceneBounds.FromCorners(0, 0, 10, 10))
            .Select(static entry => entry.ItemId).ToArray();
        Assert.Equal(source.SpatialIndex.Query(source, SceneBounds.FromCorners(0, 0, 10, 10))
            .Select(static entry => entry.ItemId).ToArray(), subset);
        Assert.Equal(1, query.IndexBuildCount);
    }

    [Fact]
    public void OverviewVisibleSet_WithLargeFeature_BuildsSelectedSubsetOnly_WithoutFullGridIndex()
    {
        var line = Line(Source("river", out _), new ScenePoint(-50, 0), new ScenePoint(50, 0));
        var point = Point(Source("point_of_interest", out _), 0, 0);
        var source = BuildSnapshot(line, point);
        var gridQuery = new ChunkGridCandidateQuery(Grid());
        var policy = new OverviewVisibleSetPolicy("pra05-visible-set-test-v1", 1);
        var options = Options(source, largeFeaturePolicy: new LargeFeaturePolicy(chunkSpanThreshold: 2),
            query: gridQuery, visibleSetPolicy: policy);
        var request = Viewport(width: 110, height: 40, cameraX: 0, cameraY: 0, zoom: 1);
        var result = PreparedSceneContentBuilder.Build(source, request, options);
        Assert.True(result.Succeeded, result.Diagnostic);
        var content = result.Content!;
        Assert.Equal(new[] { line.ItemId }, content.DrawItems.Select(static item => item.Item.ItemId).ToArray());
        Assert.Equal(1, content.Diagnostics.VisibleSetSelectedCount);
        Assert.Equal(1, content.Diagnostics.LargeFeatureCandidateCount);
        Assert.Equal(1, content.Diagnostics.LargeFeatureFragmentCount);
        Assert.Single(content.LargeFeatureFragments);
        Assert.Equal(line.ItemId, content.LargeFeatureFragments[0].SourceItemId);
        var chunkFragments = content.Chunks.SelectMany(static chunk => chunk.Fragments).ToArray();
        Assert.DoesNotContain(chunkFragments, fragment => fragment.SourceItemId == line.ItemId);
        Assert.DoesNotContain(chunkFragments, fragment => fragment.SourceItemId == point.ItemId);
        Assert.Equal(0, gridQuery.IndexBuildCount);

        var interior = PreparedSceneContentBuilder.Build(
            source,
            Viewport(width: 40, height: 40, cameraX: 0, cameraY: 0, zoom: 1),
            options,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(interior.Succeeded, interior.Diagnostic);
        Assert.Equal(new[] { line.ItemId }, interior.Content!.DrawItems.Select(static item => item.Item.ItemId).ToArray());
        Assert.Equal(1, interior.Content.Diagnostics.LargeFeatureFragmentCount);
        Assert.Equal(0, gridQuery.IndexBuildCount);
    }

    [Fact]
    public void PreparedScene_WithGridQuery_ReusesNonLargeIndexForInteriorFrame()
    {
        var line = Line(Source("river", out _), new ScenePoint(-50, 0), new ScenePoint(50, 0));
        var point = Point(Source("point_of_interest", out _), 0, 0);
        var source = BuildSnapshot(line, point);
        var gridQuery = new ChunkGridCandidateQuery(Grid());
        var options = Options(source, largeFeaturePolicy: new LargeFeaturePolicy(chunkSpanThreshold: 2),
            query: gridQuery);

        var fullRequest = Viewport(width: 120, height: 40, cameraX: 0, cameraY: 0, zoom: 1);
        var full = PreparedSceneContentBuilder.Build(
            source, fullRequest, options, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(full.Succeeded, full.Diagnostic);
        Assert.Equal(2, full.Content!.DrawItems.Count);
        Assert.Equal(0, gridQuery.IndexBuildCount);

        var interiorRequest = Viewport(width: 20, height: 20, cameraX: 0, cameraY: 0, zoom: 1);
        var interior = PreparedSceneContentBuilder.Build(
            source, interiorRequest, options, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(interior.Succeeded, interior.Diagnostic);
        Assert.Equal(2, interior.Content!.DrawItems.Count);
        Assert.Equal(1, interior.Content.Diagnostics.LargeFeatureFragmentCount);
        Assert.Equal(0, gridQuery.IndexBuildCount);
    }

    // ---- P05-02 fragments / Large Feature ----

    [Fact]
    public void Fragment_Identity_IsDeterministic_Sensitive_AndDoesNotMutateSource()
    {
        var line = Line(Source("river", out _),
            new ScenePoint(-25, 3), new ScenePoint(25, 7));
        var grid = Grid();
        var selection = FullDetailSelection();
        var address = grid.AddressOf(0, 0);
        var first = RenderFragmentFactory.CreateForChunk(grid, address, line, selection);
        var second = RenderFragmentFactory.CreateForChunk(grid, address, line, selection);
        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.Equal(first!.FragmentId, second!.FragmentId);
        Assert.Equal(line.ContentFingerprint, first.SourceContentFingerprint);
        Assert.Equal(line.GeometryBounds, line.GeometryBounds);
        Assert.Equal(2, line.Parts[0].Vertices.Count); // source geometry untouched

        var otherSelection = LodSelector.Select(1, null, LodPolicy.FullDetailIdentity(
            policyVersion: "other-policy", representationVersion: "other-representation"));
        var other = RenderFragmentFactory.CreateForChunk(grid, address, line, otherSelection);
        Assert.NotNull(other);
        Assert.NotEqual(first.FragmentId, other!.FragmentId);
        Assert.NotEqual(first.FragmentId,
            RenderFragmentFactory.CreateForChunk(grid, grid.AddressOf(1, 0), line, selection)?.FragmentId);
        Assert.NotEqual(first.FragmentId,
            RenderFragmentFactory.CreateForChunk(Grid(version: 2), Grid(version: 2).AddressOf(0, 0), line, selection)?.FragmentId);
    }

    [Fact]
    public void Fragment_Identity_MatchesPra05V1CanonicalSha256Format_ForContainedAndClippedItems()
    {
        var grid = Grid();
        var selection = FullDetailSelection();
        var line = Line(Source("river", out _), new ScenePoint(-25, 3), new ScenePoint(25, 7));
        var clippedAddress = grid.AddressOf(0, 0);
        var clipped = RenderFragmentFactory.CreateForChunk(grid, clippedAddress, line, selection);
        Assert.NotNull(clipped);
        Assert.Equal(ExpectedLegacyFragmentId(clippedAddress, line, selection, isLargeFeature: false), clipped!.FragmentId);

        var point = Point(Source("point_of_interest", out _), 2, 2);
        var pointAddress = grid.AddressOf(0, 0);
        var contained = RenderFragmentFactory.CreateForChunk(grid, pointAddress, point, selection);
        Assert.NotNull(contained);
        Assert.Equal(ExpectedLegacyFragmentId(pointAddress, point, selection, isLargeFeature: false), contained!.FragmentId);
    }

    private static string ExpectedLegacyFragmentId(
        ChunkAddress address,
        SceneContentItem item,
        LodSelection selection,
        bool isLargeFeature,
        SceneBounds? clipBounds = null)
    {
        var builder = new StringBuilder();
        builder.Append("pra05-fragment-v1");
        Append(builder, address.ToString());
        Append(builder, item.ItemId);
        Append(builder, item.ContentFingerprint.ToString());
        Append(builder, selection.PolicyVersion);
        Append(builder, ((int)selection.Level).ToString(CultureInfo.InvariantCulture));
        Append(builder, selection.RepresentationVersion);
        Append(builder, RenderFragmentFactory.ClipAlgorithmVersion);
        Append(builder, "0");
        if (isLargeFeature)
        {
            var bounds = clipBounds!.Value;
            Append(builder, "large-feature");
            Append(builder, FormattableString.Invariant($"{bounds.MinX:R},{bounds.MinY:R},{bounds.MaxX:R},{bounds.MaxY:R}"));
        }
        else
        {
            Append(builder, "chunk");
        }
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString()));
        return "pra05.fragment.v1/" + Convert.ToHexStringLower(hash);

        static void Append(StringBuilder target, string value)
        {
            target.Append('\u001f');
            target.Append(value.Length.ToString(CultureInfo.InvariantCulture));
            target.Append(':');
            target.Append(value);
        }
    }

    [Fact]
    public void Fragments_ClipLinesPolygonsAndOwnPointsOnce()
    {
        var grid = Grid();
        var selection = FullDetailSelection();
        var line = Line(Source("river", out _),
            new ScenePoint(-25, 5), new ScenePoint(25, 5));
        var left = RenderFragmentFactory.CreateForChunk(grid, grid.AddressOf(-2, 0), line, selection);
        var mid = RenderFragmentFactory.CreateForChunk(grid, grid.AddressOf(0, 0), line, selection);
        Assert.NotNull(left);
        Assert.NotNull(mid);
        Assert.All(left!.DerivedLines.SelectMany(static l => l.Vertices), p => Assert.InRange(p.X, -20, -10));
        Assert.All(mid!.DerivedLines.SelectMany(static l => l.Vertices), p => Assert.InRange(p.X, 0, 10));
        Assert.All(mid.DerivedLines.SelectMany(static l => l.Vertices), p => Assert.Equal(5, p.Y));

        var polygon = Polygon(Source("landmass", out _),
            new ScenePoint(-15, -15), new ScenePoint(5, -15), new ScenePoint(5, 5), new ScenePoint(-15, 5));
        var corner = RenderFragmentFactory.CreateForChunk(grid, grid.AddressOf(-1, -1), polygon, selection);
        Assert.NotNull(corner);
        Assert.All(corner!.DerivedPolygons.SelectMany(static p => p.Rings).SelectMany(static r => r.Vertices),
            p => Assert.InRange(p.X, -10, 0));
        Assert.All(corner.DerivedPolygons.SelectMany(static p => p.Rings).SelectMany(static r => r.Vertices),
            p => Assert.InRange(p.Y, -10, 0));

        var point = Point(Source("point_of_interest", out _), 10, 0);
        Assert.Null(RenderFragmentFactory.CreateForChunk(grid, grid.AddressOf(0, 0), point, selection));
        var owner = RenderFragmentFactory.CreateForChunk(grid, grid.AddressOf(1, 0), point, selection);
        Assert.NotNull(owner);
        Assert.Equal(new ScenePoint(10, 0), owner!.DerivedPoint);
    }

    [Fact]
    public void LargeFeature_UsesDedicatedCandidatePath_NoChunkDuplication()
    {
        var line = Line(Source("river", out _), new ScenePoint(-50, 0), new ScenePoint(50, 0));
        var point = Point(Source("point_of_interest", out _), 0, 0);
        var source = BuildSnapshot(line, point);
        var options = Options(source, largeFeaturePolicy: new LargeFeaturePolicy(chunkSpanThreshold: 2));
        var result = PreparedSceneContentBuilder.Build(source, Viewport(), options);
        Assert.True(result.Succeeded, result.Diagnostic);
        var content = result.Content!;
        Assert.Equal(1, content.Diagnostics.LargeFeatureCandidateCount);
        Assert.Equal(1, content.Diagnostics.LargeFeatureFragmentCount);
        Assert.Single(content.LargeFeatureFragments);
        var large = content.LargeFeatureFragments[0];
        Assert.True(large.IsLargeFeature);
        Assert.Equal(line.ItemId, large.SourceItemId);
        Assert.DoesNotContain(content.Chunks.SelectMany(static c => c.Fragments),
            fragment => fragment.SourceItemId == line.ItemId);
        Assert.Contains(content.DrawItems, drawItem => drawItem.Item.ItemId == line.ItemId);
        Assert.Single(content.DrawItems, drawItem => drawItem.Item.ItemId == line.ItemId);
        Assert.Contains(content.Chunks.SelectMany(static c => c.Fragments),
            fragment => fragment.SourceItemId == point.ItemId);
    }

    [Fact]
    public void PreparedBuilder_Chunks_Deterministic_CacheReuse_AndDrawDedup()
    {
        var point = Point(Source("point_of_interest", out _), 0, 0);
        var line = Line(Source("river", out _), new ScenePoint(-15, 0), new ScenePoint(15, 0));
        var polygon = Polygon(Source("landmass", out _),
            new ScenePoint(-2, -2), new ScenePoint(2, -2), new ScenePoint(2, 2), new ScenePoint(-2, 2));
        var source = BuildSnapshot(point, line, polygon);
        var fragmentCache = new FragmentCache(maxEntries: 32, maxLogicalBytes: 1024 * 1024);
        var chunkCache = new ChunkSceneCache(maxEntries: 32, maxLogicalBytes: 1024 * 1024);
        var options = Options(source, fragmentCache: fragmentCache, chunkCache: chunkCache);

        var first = PreparedSceneContentBuilder.Build(source, Viewport(), options);
        Assert.True(first.Succeeded, first.Diagnostic);
        var second = PreparedSceneContentBuilder.Build(source, Viewport(), options);
        Assert.True(second.Succeeded, second.Diagnostic);

        Assert.Equal(first.Content!.Chunks.Select(static c => c.Address), second.Content!.Chunks.Select(static c => c.Address));
        Assert.Equal(first.Content.LodSelection, second.Content.LodSelection);
        Assert.True(first.Content.Diagnostics.BuiltChunkCount > 0);
        Assert.Equal(0, first.Content.Diagnostics.ReusedChunkCount);
        Assert.Equal(0, second.Content.Diagnostics.BuiltChunkCount);
        Assert.Equal(first.Content.Diagnostics.VisibleChunkCount, second.Content.Diagnostics.ReusedChunkCount);
        Assert.Equal(3, first.Content.DrawItems.Count);
        Assert.Equal(3, second.Content.DrawItems.Count);
        Assert.Equal(3, first.Content.DrawItems.Select(static d => d.Item.ItemId).Distinct().Count());
        // Each drawn source feature is restricted to its own chunk fragments where applicable.
        Assert.Single(first.Content.Chunks.SelectMany(static c => c.Fragments),
            f => f.SourceItemId == point.ItemId);
        Assert.StartsWith("pra05.fragment.v1/", first.Content.Chunks[0].Fragments.FirstOrDefault()?.FragmentId ?? "pra05.fragment.v1/");
    }

    // ---- P05-03 LOD ----

    private static LodPolicy CalibratedPolicy(string version = "pra05-lod-policy-v1")
        => new(version, "pra05-representation-v1", new[]
        {
            new LodLevelBoundary(LodLevel.World, LodLevel.Region, 10, 8),
            new LodLevelBoundary(LodLevel.Region, LodLevel.Settlement, 100, 80),
            new LodLevelBoundary(LodLevel.Settlement, LodLevel.LocalDetail, 1000, 800),
        });

    [Fact]
    public void LodSelector_InitialSelection_IsScaleDeterministic_WithoutHysteresis()
    {
        var policy = CalibratedPolicy();
        Assert.Equal(LodLevel.World, LodSelector.Select(9.99, null, policy).Level);
        Assert.Equal(LodLevel.Region, LodSelector.Select(10, null, policy).Level);
        Assert.Equal(LodLevel.Region, LodSelector.Select(50, null, policy).Level);
        Assert.Equal(LodLevel.Region, LodSelector.Select(99.9, null, policy).Level);
        Assert.Equal(LodLevel.Settlement, LodSelector.Select(100, null, policy).Level);
        Assert.Equal(LodLevel.LocalDetail, LodSelector.Select(1000, null, policy).Level);
        Assert.Equal(LodSelectionReason.InitialSelection, LodSelector.Select(10, null, policy).Reason);
        Assert.Equal(LodSelector.Select(50, null, policy), LodSelector.Select(50, null, policy));
        Assert.Throws<ArgumentOutOfRangeException>(() => LodSelector.Select(0, null, policy));
        Assert.Throws<ArgumentOutOfRangeException>(() => LodSelector.Select(double.NaN, null, policy));
        Assert.Throws<ArgumentException>(() => new LodPolicy("bad", "rep", new[]
        {
            new LodLevelBoundary(LodLevel.World, LodLevel.Region, 5, 6),
        }));
    }

    [Fact]
    public void LodSelector_HysteresisHoldsBands_AndJumpsAcrossLevels()
    {
        var policy = CalibratedPolicy();
        var regionState = LodSelector.Select(50, null, policy).State;
        var worldState = LodSelector.Select(5, null, policy).State;
        // In [8,10) both Region and World hold their current level (no flicker).
        var holdRegion = LodSelector.Select(9, regionState, policy);
        Assert.Equal(LodLevel.Region, holdRegion.Level);
        Assert.Equal(LodSelectionReason.HysteresisHold, holdRegion.Reason);
        var holdWorld = LodSelector.Select(9, worldState, policy);
        Assert.Equal(LodLevel.World, holdWorld.Level);
        Assert.Equal(LodSelectionReason.HysteresisHold, holdWorld.Reason);
        // Strictly below exit threshold leaves the upper level.
        var down = LodSelector.Select(7.99, regionState, policy);
        Assert.Equal(LodLevel.World, down.Level);
        Assert.Equal(LodSelectionReason.Transitioned, down.Reason);
        // Direct multi-level jump selects target directly.
        var jump = LodSelector.Select(2000, worldState, policy);
        Assert.Equal(LodLevel.LocalDetail, jump.Level);
        var jumpDown = LodSelector.Select(1, LodSelector.Select(2000, null, policy).State, policy);
        Assert.Equal(LodLevel.World, jumpDown.Level);
        Assert.Equal(LodSelectionReason.Transitioned, jumpDown.Reason);
    }

    [Fact]
    public void LodSelector_PolicyVersionReset_AndIdentityPolicy()
    {
        var oldPolicy = CalibratedPolicy("pra05-lod-policy-v1");
        var newPolicy = new LodPolicy("pra05-lod-policy-v2", "pra05-representation-v2", new[]
        {
            new LodLevelBoundary(LodLevel.World, LodLevel.Region, 50, 40),
            new LodLevelBoundary(LodLevel.Region, LodLevel.Settlement, 500, 400),
            new LodLevelBoundary(LodLevel.Settlement, LodLevel.LocalDetail, 5000, 4000),
        });
        var previous = LodSelector.Select(500, null, oldPolicy).State;
        Assert.Equal(LodLevel.Settlement, previous.Level);
        var reset = LodSelector.Select(5, previous, newPolicy);
        Assert.Equal(LodLevel.World, reset.Level);
        Assert.Equal(LodSelectionReason.PolicyReset, reset.Reason);
        Assert.Equal("pra05-lod-policy-v2", reset.State.PolicyVersion);
        Assert.Equal("pra05-representation-v2", reset.RepresentationVersion);

        var identity = LodPolicy.FullDetailIdentity();
        Assert.Equal(LodLevel.LocalDetail, LodSelector.Select(0.01, null, identity).Level);
        Assert.Equal(LodLevel.LocalDetail, LodSelector.Select(100000, null, identity).Level);
    }

    // ---- P05-04 cache ----

    [Fact]
    public void BoundedLru_EnforcesEntryAndByteCaps_Deterministically()
    {
        var cache = new BoundedLruCache<string, int>(maxEntries: 2, maxLogicalBytes: 10, static value => value);
        Assert.True(cache.Set("a", 4));
        Assert.True(cache.Set("b", 4));
        Assert.True(cache.TryGet("a", out var value));
        Assert.Equal(4, value);
        Assert.True(cache.Set("c", 4)); // evicts least-recently-used "b"
        Assert.False(cache.TryGet("b", out _));
        Assert.True(cache.TryGet("a", out _));
        Assert.True(cache.TryGet("c", out _));
        Assert.Equal(2, cache.Count);
        Assert.Equal(8, cache.RetainedBytes);
        Assert.Equal(1, cache.Evictions);
        Assert.False(cache.Set("too-big", 11));
        Assert.Equal(8, cache.RetainedBytes);

        var byteBound = new BoundedLruCache<string, int>(maxEntries: 10, maxLogicalBytes: 6, static v => v);
        Assert.True(byteBound.Set("a", 4));
        Assert.True(byteBound.Set("b", 4)); // evict a to fit b
        Assert.Equal(4, byteBound.RetainedBytes);
        Assert.Equal(4, byteBound.PeakRetainedBytes);
        Assert.False(byteBound.Set("x", 7));
        byteBound.Clear();
        Assert.Equal(0, byteBound.Count);
    }

    [Fact]
    public void Caches_KeysInvalidateOnPolicyStylePartitionSource_NotViewport()
    {
        var point = Point(Source("point_of_interest", out _), 0, 0);
        var source = BuildSnapshot(point);
        var fragmentCache = new FragmentCache(maxEntries: 8, maxLogicalBytes: 1024);
        var chunkCache = new ChunkSceneCache(maxEntries: 8, maxLogicalBytes: 1024 * 1024);
        var options = Options(source, fragmentCache: fragmentCache, chunkCache: chunkCache);
        var first = PreparedSceneContentBuilder.Build(source, Viewport(generation: 1), options);
        Assert.True(first.Succeeded);

        Assert.True(chunkCache.Count > 0);
        var key = ChunkSceneCacheKey.Create(source.ContentIdentity, Grid().AddressOf(0, 0),
            FullDetailSelection(), "pra05-neutral-style-v1", LargeFeaturePolicy.Disabled.IdentityKey);
        Assert.True(chunkCache.TryGet(key, out var product));
        Assert.NotNull(product);

        Assert.NotEqual(key, ChunkSceneCacheKey.Create(source.ContentIdentity, Grid().AddressOf(0, 0),
            FullDetailSelection("other-policy"), key.StyleRevision, key.LargeFeaturePolicyKey));
        Assert.NotEqual(key, ChunkSceneCacheKey.Create(source.ContentIdentity, Grid().AddressOf(0, 0),
            FullDetailSelection(), "other-style", key.LargeFeaturePolicyKey));
        Assert.NotEqual(key, ChunkSceneCacheKey.Create(source.ContentIdentity, Grid(version: 2).AddressOf(0, 0),
            FullDetailSelection(), key.StyleRevision, key.LargeFeaturePolicyKey));
        Assert.NotEqual(key, ChunkSceneCacheKey.Create(source.ContentIdentity, Grid().AddressOf(1, 0),
            FullDetailSelection(), key.StyleRevision, key.LargeFeaturePolicyKey));
        Assert.Equal(key, ChunkSceneCacheKey.Create(source.ContentIdentity, Grid().AddressOf(0, 0),
            FullDetailSelection(), key.StyleRevision, key.LargeFeaturePolicyKey));

        var fragmentKey = FragmentCacheKey.Create(point, Grid().AddressOf(0, 0), FullDetailSelection());
        Assert.True(fragmentCache.TryGet(fragmentKey, out var fragment));
        Assert.NotNull(fragment);
        Assert.Equal(0, PreparedSceneContentBuilder.Build(source, Viewport(generation: 2), options).Content!.Diagnostics.BuiltChunkCount);
        Assert.True(chunkCache.Hits >= 1);
        Assert.True(fragmentCache.Hits >= 1);
    }

    [Fact]
    public void PreparedSnapshot_RetainsProductsAfterCacheClear_AndLabelsStayGlobal()
    {
        var point = Point(Source("point_of_interest", out _), 0, 0);
        var source = BuildSnapshot(point);
        var chunkCache = new ChunkSceneCache(maxEntries: 8, maxLogicalBytes: 1024 * 1024);
        var options = Options(source, chunkCache: chunkCache);
        var result = PreparedSceneContentBuilder.Build(source, Viewport(), options);
        Assert.True(result.Succeeded);
        var frame = new SceneSnapshot(
            source.Context, 2, Array.Empty<SceneLayer>(), source.ContentIdentity,
            source.MapInitialStateIdentity, source.SpatialReferenceIdentity, preparedContent: result.Content);
        Assert.NotNull(frame.PreparedContent);
        Assert.Equal(source.RenderBounds, frame.RenderBounds);
        Assert.Equal(0, frame.Layers.Count);
        Assert.Same(source.Labels, frame.Labels);
        Assert.Equal(source.LabelSourceFingerprint, frame.LabelSourceFingerprint);
        Assert.Equal(0, frame.SpatialIndex.Count);
        Assert.DoesNotContain(frame.PreparedContent!.Chunks.SelectMany(static c => c.Fragments),
            f => f.LayerId != SceneLayerIds.MapGeometry);

        chunkCache.Clear();
        Assert.Equal(0, chunkCache.Count);
        Assert.NotNull(frame.PreparedContent.Chunks[0].Fragments);
        Assert.Equal(1, frame.PreparedContent.DrawItems.Count);
    }

    [Fact]
    public void PreparedSnapshot_RejectsMixingLegacyLayers()
    {
        var point = Point(Source("point_of_interest", out _), 0, 0);
        var source = BuildSnapshot(point);
        var result = PreparedSceneContentBuilder.Build(source, Viewport(), Options(source));
        Assert.True(result.Succeeded);
        Assert.Throws<ArgumentException>(() => new SceneSnapshot(
            source.Context, 2,
            new[] { new SceneLayer(SceneLayerIds.MapGeometry, 1, new SceneItem[] { point }) },
            source.ContentIdentity, source.MapInitialStateIdentity, source.SpatialReferenceIdentity,
            preparedContent: result.Content));
    }

    // ---- P05-05 coordinator / freshness ----

    private sealed class ScriptedQuery : ISceneCandidateQuery
    {
        private readonly ISceneCandidateQuery _inner = new SnapshotSpatialIndexCandidateQuery();
        private int _calls;
        public ManualResetEventSlim FirstCallEntered { get; } = new(false);
        public ManualResetEventSlim ContinueFirst { get; } = new(false);
        public bool BlockFirstCall { get; set; }
        public bool FailNext { get; set; }

        public IReadOnlyList<SnapshotSpatialIndexEntry> Query(SceneSnapshot sourceSnapshot, SceneBounds queryBounds)
        {
            var call = Interlocked.Increment(ref _calls);
            if (FailNext)
            {
                FailNext = false;
                throw new InvalidOperationException("scripted query failure");
            }
            if (BlockFirstCall && call == 1)
            {
                FirstCallEntered.Set();
                ContinueFirst.Wait();
            }
            return _inner.Query(sourceSnapshot, queryBounds);
        }

        public IReadOnlyList<SnapshotSpatialIndexEntry> QueryAll(SceneSnapshot sourceSnapshot)
            => _inner.QueryAll(sourceSnapshot);
    }

    [Fact]
    public async Task Coordinator_LatestWins_DiscardsStale_AndKeepsPreviousOnFailure()
    {
        var point = Point(Source("point_of_interest", out _), 0, 0);
        var source = BuildSnapshot(point);
        var query = new ScriptedQuery { BlockFirstCall = true };
        var options = Options(source, query: query);
        using var coordinator = new ChunkPreparationCoordinator(options);
        var firstTask = coordinator.PrepareAsync(source, Viewport(generation: 1));
        Assert.True(query.FirstCallEntered.Wait(TimeSpan.FromSeconds(5)));
        var second = await coordinator.PrepareAsync(source, Viewport(generation: 2));
        Assert.Equal(PreparedFramePreparationStatus.Published, second.Status);
        Assert.NotNull(second.Snapshot);
        query.ContinueFirst.Set();
        var first = await firstTask;
        Assert.Equal(PreparedFramePreparationStatus.StaleDiscarded, first.Status);
        Assert.Same(second.Snapshot, coordinator.Current);
        Assert.Equal(1, coordinator.StaleDiscardedCount);

        // Older generation is rejected without replacing the current frame.
        var older = await coordinator.PrepareAsync(source, Viewport(generation: 1));
        Assert.Equal(PreparedFramePreparationStatus.StaleDiscarded, older.Status);
        Assert.Same(second.Snapshot, coordinator.Current);

        // Worker/query failure retains the previous complete snapshot.
        query.FailNext = true;
        var failed = await coordinator.PrepareAsync(source, Viewport(generation: 3));
        Assert.Equal(PreparedFramePreparationStatus.Failed, failed.Status);
        Assert.Equal(PreparedFallback.FailureCategory, failed.FailureCategory);
        Assert.Same(second.Snapshot, coordinator.Current);
        Assert.Equal(1, coordinator.FailureCount);

        // Successful next frame publishes a new immutable frame with monotonic version.
        var published = await coordinator.PrepareAsync(source, Viewport(generation: 4));
        Assert.Equal(PreparedFramePreparationStatus.Published, published.Status);
        Assert.NotNull(published.Snapshot);
        Assert.True(published.Snapshot!.SnapshotVersion > second.Snapshot!.SnapshotVersion);
        Assert.NotSame(second.Snapshot, published.Snapshot);
        Assert.Same(source, published.Snapshot.PreparedContent!.SourceSnapshot);
    }

    private static class PreparedFallback
    {
        public const string FailureCategory = "InvalidViewportQuery";
    }

    [Fact]
    public async Task Coordinator_Dispose_InvalidatesGeneration_AndLateResultCannotResurrect()
    {
        var point = Point(Source("point_of_interest", out _), 0, 0);
        var source = BuildSnapshot(point);
        var query = new ScriptedQuery { BlockFirstCall = true };
        var options = Options(source, query: query);
        var coordinator = new ChunkPreparationCoordinator(options);
        var pending = coordinator.PrepareAsync(source, Viewport(generation: 1));
        Assert.True(query.FirstCallEntered.Wait(TimeSpan.FromSeconds(5)));
        coordinator.Dispose();
        query.ContinueFirst.Set();
        var outcome = await pending;
        Assert.NotEqual(PreparedFramePreparationStatus.Published, outcome.Status);
        Assert.Null(coordinator.Current);
        var rejected = await coordinator.PrepareAsync(source, Viewport(generation: 2));
        Assert.Equal(PreparedFramePreparationStatus.RejectedClosed, rejected.Status);
    }

    [Fact]
    public async Task PreparedSession_PublishesResolvesAndDeduplicates_WithMonotonicAllocator()
    {
        var point = Point(Source("point_of_interest", out _), 0, 0);
        var source = BuildSnapshot(point);
        var query = new ScriptedQuery();
        var options = Options(source, query: query);
        long nextVersion = 40;
        using var session = new PreparedViewportSession(
            _ => options,
            snapshotVersionProvider: () => Interlocked.Increment(ref nextVersion));
        var published = new List<SceneSnapshot>();
        session.FramePublished += snapshot => published.Add(snapshot);

        Assert.Same(source, session.ResolveSnapshot(source));
        var outcome = await session.ScheduleAsync(source, Viewport(generation: 1));
        Assert.NotNull(outcome);
        Assert.Equal(PreparedFramePreparationStatus.Published, outcome!.Status);
        Assert.NotNull(outcome.Snapshot);
        Assert.Equal(41, outcome.Snapshot!.SnapshotVersion);
        Assert.Equal(1, published.Count);
        Assert.Same(outcome.Snapshot, published[0]);
        Assert.Same(outcome.Snapshot, session.PreparedSnapshot);
        Assert.Same(outcome.Snapshot, session.ResolveSnapshot(source));
        Assert.Same(outcome.Snapshot, session.ResolveSnapshot(source, Viewport(generation: 1)));

        // A different viewport request must not reuse a prepared frame clipped for another view.
        Assert.Same(source, session.ResolveSnapshot(source, Viewport(generation: 2)));

        // Identical (source, request) reuses the completed schedule instead of rebuilding.
        var duplicate = await session.ScheduleAsync(source, Viewport(generation: 1));
        Assert.Same(outcome, duplicate);
        Assert.Single(published);

        // A newer viewport generation publishes a new immutable frame with a publisher-allocated version.
        var next = await session.ScheduleAsync(source, Viewport(generation: 2));
        Assert.Equal(PreparedFramePreparationStatus.Published, next!.Status);
        Assert.True(next.Snapshot!.SnapshotVersion > outcome.Snapshot.SnapshotVersion);
        Assert.Equal(2, published.Count);
        Assert.Same(next.Snapshot, session.ResolveSnapshot(source));

        // A new authoritative source never borrows the predecessor's prepared frame.
        var replacement = BuildSnapshot(Point(Source("point_of_interest", out _), 2, 2));
        Assert.Same(replacement, session.ResolveSnapshot(replacement));
        var replacementQuery = new ScriptedQuery();
        using var replacementSession = new PreparedViewportSession(
            _ => Options(replacement, query: replacementQuery));
        var replacementOutcome = await replacementSession.ScheduleAsync(replacement, Viewport(generation: 1));
        Assert.Equal(PreparedFramePreparationStatus.Published, replacementOutcome!.Status);
        Assert.Same(replacementOutcome.Snapshot, replacementSession.ResolveSnapshot(replacement));
    }

    [Fact]
    public async Task PreparedSession_FailureKeepsLastPreparedFrame_AndResetFallsBackToBase()
    {
        var source = BuildSnapshot(Point(Source("point_of_interest", out _), 0, 0));
        var query = new ScriptedQuery();
        var options = Options(source, query: query);
        using var session = new PreparedViewportSession(_ => options);
        var first = await session.ScheduleAsync(source, Viewport(generation: 1));
        Assert.Equal(PreparedFramePreparationStatus.Published, first!.Status);
        var prepared = first.Snapshot!;

        query.FailNext = true;
        var failed = await session.ScheduleAsync(source, Viewport(generation: 2));
        Assert.Equal(PreparedFramePreparationStatus.Failed, failed!.Status);
        Assert.Same(prepared, session.PreparedSnapshot);
        Assert.Same(prepared, session.ResolveSnapshot(source));

        session.Reset();
        Assert.Null(session.PreparedSnapshot);
        Assert.Same(source, session.ResolveSnapshot(source));
        var afterReset = await session.ScheduleAsync(source, Viewport(generation: 3));
        Assert.Equal(PreparedFramePreparationStatus.Published, afterReset!.Status);
        Assert.Same(afterReset.Snapshot, session.ResolveSnapshot(source));
    }

    [Fact]
    public async Task PreparedSession_FailedAttemptIsNotCached_SameRequestRetriesAndPublishes()
    {
        var source = BuildSnapshot(Point(Source("point_of_interest", out _), 0, 0));
        var query = new ScriptedQuery { FailNext = true };
        var options = Options(source, query: query);
        using var session = new PreparedViewportSession(_ => options);
        var published = new List<SceneSnapshot>();
        session.FramePublished += snapshot => published.Add(snapshot);

        var failed = await session.ScheduleAsync(source, Viewport(generation: 1));
        Assert.Equal(PreparedFramePreparationStatus.Failed, failed!.Status);
        Assert.Empty(published);
        Assert.Same(source, session.ResolveSnapshot(source, Viewport(generation: 1)));

        // The same (source, request) must be retried instead of reusing the completed failure forever.
        var retried = await session.ScheduleAsync(source, Viewport(generation: 1));
        Assert.Equal(PreparedFramePreparationStatus.Published, retried!.Status);
        Assert.Single(published);
        Assert.Same(retried.Snapshot, session.ResolveSnapshot(source, Viewport(generation: 1)));
    }

    [Fact]
    public async Task PreparedSession_DisposeReleasesAndRejectsScheduling()
    {
        var source = BuildSnapshot(Point(Source("point_of_interest", out _), 0, 0));
        var session = new PreparedViewportSession(_ => Options(source));
        var first = await session.ScheduleAsync(source, Viewport(generation: 1));
        Assert.Equal(PreparedFramePreparationStatus.Published, first!.Status);
        session.Dispose();
        Assert.Null(session.PreparedSnapshot);
        Assert.Same(source, session.ResolveSnapshot(source));
        var rejected = await session.ScheduleAsync(source, Viewport(generation: 2));
        Assert.Equal(PreparedFramePreparationStatus.RejectedClosed, rejected!.Status);
    }

    [Fact]
    public void PreparedBuilder_Failures_ReportExplicitCategories()
    {
        var source = BuildSnapshot(Point(Source("point_of_interest", out _), 0, 0));
        var invalidViewport = PreparedSceneContentBuilder.Build(
            source, Viewport(zoom: double.NaN), Options(source));
        Assert.False(invalidViewport.Succeeded);
        Assert.Equal(PreparedSceneContentBuilder.FailureInvalidViewport, invalidViewport.FailureCategory);

        var tooManyChunks = PreparedSceneContentBuilder.Build(
            source, Viewport(), Options(source, maxChunks: 1));
        Assert.False(tooManyChunks.Succeeded);
        Assert.Equal(PreparedSceneContentBuilder.FailureVisibleChunkLimit, tooManyChunks.FailureCategory);
    }
}