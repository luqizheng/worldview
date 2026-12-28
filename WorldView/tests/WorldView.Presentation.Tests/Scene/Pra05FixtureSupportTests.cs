using System;
using System.Collections.Generic;
using System.Linq;
using WorldView.Presentation.Scene;
using WorldView.TestFixtures.Pra05;
using Xunit;

namespace WorldView.Presentation.Tests.Scene;

/// <summary>
/// PRA-05-FIXTURES-01 support-library checks: catalog integrity, exact deterministic composition,
/// scripts, raster stand-in descriptor and authored recipe. No PRA-05 chunk/LOD/cache production path
/// is exercised here.
/// </summary>
public sealed class Pra05FixtureSupportTests
{
    private readonly ITestOutputHelper _output;

    public Pra05FixtureSupportTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void Catalog_AllDefinitions_AreWellFormedAndCoverRequiredScenarios()
    {
        var definitions = Pra05FixtureCatalog.AllDefinitions;
        Assert.Equal(9, definitions.Count);
        Assert.Equal(8, Pra05FixtureCatalog.SyntheticDefinitions.Count);
        Assert.Equal(definitions.Count, definitions.Select(d => d.Id).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(definitions.Count, definitions.Select(d => d.Seed).Distinct().Count());
        Assert.All(definitions, d =>
        {
            Assert.False(string.IsNullOrWhiteSpace(d.Id));
            Assert.False(string.IsNullOrWhiteSpace(d.Title));
            Assert.NotEmpty(d.ContractRequirements);
            Assert.True(d.ObjectCount > 0);
            Assert.Equal(d.ObjectCount, d.Composition.PointCount + d.Composition.LineCount + d.Composition.PolygonCount);
            Assert.True(d.Composition.LabelCount <= d.ObjectCount);
            Assert.Equal(d, Pra05FixtureCatalog.Find(d.Id));
            Assert.Equal(64, Pra05FixtureDigest.ComputeSpec(d).Length);
        });
        Assert.Contains(definitions, d => d.Scenario == Pra05FixtureScenario.MixedVectorRaster);
        Assert.Contains(definitions, d => d.Kind == Pra05FixtureKind.AuthoredPackageRecipe);
        Assert.All(
            new[] { "100000", "300000", "500000" },
            token => Assert.Contains(definitions, d => d.ContractRequirements.Any(r => r.Contains(token, StringComparison.Ordinal))));
    }

    [Fact]
    public void CountSweepDefinitions_UseExactCountsAndTheSameCompositionRule()
    {
        foreach (var definition in new[]
                 {
                     Pra05FixtureCatalog.Sweep100K,
                     Pra05FixtureCatalog.Sweep300K,
                     Pra05FixtureCatalog.Sweep500K,
                 })
        {
            var count = definition.ObjectCount;
            Assert.Equal(count * 12 / 20, definition.Composition.PointCount);
            Assert.Equal(count * 5 / 20, definition.Composition.LineCount);
            Assert.Equal(count - count * 12 / 20 - count * 5 / 20, definition.Composition.PolygonCount);
            Assert.Equal(count / 100, definition.Composition.LabelCount);
            Assert.Equal(Pra05FixtureScenario.CountSweep, definition.Scenario);
        }

        Assert.Equal(100_000, Pra05FixtureCatalog.Sweep100K.ObjectCount);
        Assert.Equal(300_000, Pra05FixtureCatalog.Sweep300K.ObjectCount);
        Assert.Equal(500_000, Pra05FixtureCatalog.Sweep500K.ObjectCount);
    }

    [Fact]
    public void BuildSynthetic_ComposesExactItemCountsLabelsAndBounds()
    {
        foreach (var definition in Pra05FixtureCatalog.SyntheticDefinitions.Where(d => d.ObjectCount <= 25_000))
        {
            var built = Pra05FixtureFactory.Build(definition);
            var snapshot = built.Snapshot;
            Assert.Equal(definition.ObjectCount, snapshot.Diagnostics.ItemCount);
            Assert.Equal(definition.Composition.PointCount, snapshot.Diagnostics.PointItemCount);
            Assert.Equal(definition.Composition.LineCount, snapshot.Diagnostics.LineItemCount);
            Assert.Equal(definition.Composition.PolygonCount, snapshot.Diagnostics.PolygonItemCount);
            Assert.Equal(definition.Composition.LabelCount, snapshot.Diagnostics.LabelSourceCount);
            Assert.Equal(definition.Composition.LabelCount, snapshot.Diagnostics.LabelCandidateCount);
            Assert.Equal(definition.ObjectCount, snapshot.Labels.Diagnostics.MemberCount);
            Assert.Equal(definition.Composition.LabelCount, snapshot.Labels.Diagnostics.AvailableSourceCount);
            Assert.Equal(definition.Composition.LabelCount, snapshot.Labels.Sources.Count);
            Assert.Equal(definition.Composition.LabelCount, snapshot.Labels.Candidates.Count);
            Assert.Single(snapshot.Layers);
            Assert.Equal(SceneLayerIds.MapGeometry, snapshot.Layers[0].LayerId);

            var objectIds = new HashSet<Guid>();
            foreach (var item in snapshot.Layers[0].Items)
            {
                var content = Assert.IsAssignableFrom<SceneContentItem>(item);
                Assert.True(objectIds.Add(content.Source.ObjectIdentityId));
                Assert.True(DecimalPlacesAreFinite(content.GeometryBounds));
                Assert.True(content.GeometryBounds.MinX >= definition.Extent.MinX - 1e-6);
                Assert.True(content.GeometryBounds.MaxX <= definition.Extent.MaxX + 1e-6);
                Assert.True(content.GeometryBounds.MinY >= definition.Extent.MinY - 1e-6);
                Assert.True(content.GeometryBounds.MaxY <= definition.Extent.MaxY + 1e-6);
            }

            foreach (var candidate in snapshot.Labels.Candidates)
            {
                Assert.Contains(candidate.SourceId, objectIds);
                Assert.True(definition.Extent.Contains(candidate.AnchorX, candidate.AnchorY));
            }

            if (definition.Scenario == Pra05FixtureScenario.MixedVectorRaster)
            {
                Assert.NotNull(built.RasterStandIn);
                Assert.Equal(256, built.RasterStandIn!.Tiles.Count);
            }
            else
            {
                Assert.Null(built.RasterStandIn);
            }
        }
    }

    [Fact]
    public void Sweep100K_BuildsExactlyAndHasStableContentDigest()
    {
        var built = Pra05FixtureFactory.Build(Pra05FixtureCatalog.Sweep100K);
        Assert.Equal(100_000, built.Snapshot.Diagnostics.ItemCount);
        Assert.Equal(60_000, built.Snapshot.Diagnostics.PointItemCount);
        Assert.Equal(25_000, built.Snapshot.Diagnostics.LineItemCount);
        Assert.Equal(15_000, built.Snapshot.Diagnostics.PolygonItemCount);
        Assert.Equal(1_000, built.Snapshot.Diagnostics.LabelCandidateCount);
        var digest = Pra05FixtureDigest.ComputeContent(built.Snapshot);
        _output.WriteLine($"sweep100k.digest={digest}");
        Assert.Equal(Sweep100KContentDigest, digest);
    }

    [Fact]
    public void FixtureBuild_RepeatedBuildsYieldSameIdentityLabelsAndContentDigest()
    {
        foreach (var definition in new[]
                 {
                     Pra05FixtureCatalog.DenseUrban20K,
                     Pra05FixtureCatalog.LongCorridors,
                     Pra05FixtureCatalog.LargePolygonsSparse,
                     Pra05FixtureCatalog.MultilingualLabels,
                     Pra05FixtureCatalog.MixedVectorRaster,
                 })
        {
            var first = Pra05FixtureFactory.Build(definition);
            var second = Pra05FixtureFactory.Build(definition);
            Assert.Equal(first.Snapshot.ContentIdentity, second.Snapshot.ContentIdentity);
            Assert.Equal(first.Snapshot.LabelSourceFingerprint, second.Snapshot.LabelSourceFingerprint);
            Assert.Equal(first.Snapshot.Labels.LayoutInputsFingerprint, second.Snapshot.Labels.LayoutInputsFingerprint);
            var firstDigest = Pra05FixtureDigest.ComputeContent(first.Snapshot);
            var secondDigest = Pra05FixtureDigest.ComputeContent(second.Snapshot);
            Assert.Equal(firstDigest, secondDigest);
            _output.WriteLine($"{definition.Id}.digest={firstDigest}");
            Assert.Equal(PinnedContentDigests[definition.Id], firstDigest);
        }
    }

    [Fact]
    public void ContinuousZoomScript_SweepsGeometricallyInBothDirections_WithoutPolicyThresholds()
    {
        var definition = Pra05FixtureCatalog.Sweep100K;
        var script = Pra05FixtureScripts.CreateContinuousZoomScript(definition);
        Assert.Equal(Pra05FixtureScripts.ContinuousZoomSamplesPerDirection * 2, script.Steps.Count);
        Assert.Equal(Enumerable.Range(0, script.Steps.Count), script.Steps.Select(s => s.Index));
        Assert.Equal(Pra05FixtureScripts.ContinuousZoomMin, script.Steps[0].Zoom, 12);
        Assert.Equal(Pra05FixtureScripts.ContinuousZoomMax, script.Steps[Pra05FixtureScripts.ContinuousZoomSamplesPerDirection - 1].Zoom, 12);
        Assert.Equal(Pra05FixtureScripts.ContinuousZoomMin, script.Steps[^1].Zoom, 12);
        Assert.All(script.Steps, step =>
        {
            Assert.True(step.Zoom > 0);
            Assert.Equal(definition.Extent.CenterX, step.CenterX);
            Assert.Equal(definition.Extent.CenterY, step.CenterY);
            Assert.Equal(Pra05FixtureScripts.DefaultViewportWidth, step.WidthLogicalPx);
            Assert.Equal(Pra05FixtureScripts.DefaultViewportHeight, step.HeightLogicalPx);
            Assert.Equal(Pra05FixtureScripts.DefaultRenderScaling, step.RenderScaling);
        });
        Assert.Contains(script.Steps, s => s.Phase == "zoom-in");
        Assert.Contains(script.Steps, s => s.Phase == "zoom-out");

        // First half increases monotonically; second half decreases monotonically.
        var half = Pra05FixtureScripts.ContinuousZoomSamplesPerDirection;
        for (var i = 1; i < half; i++)
            Assert.True(script.Steps[i].Zoom > script.Steps[i - 1].Zoom);
        for (var i = half + 1; i < script.Steps.Count; i++)
            Assert.True(script.Steps[i].Zoom < script.Steps[i - 1].Zoom);
    }

    [Fact]
    public void RepeatedPanScript_CoversUnseenCachedNewAndRevisitPhases()
    {
        var definition = Pra05FixtureCatalog.DenseUrban20K;
        var script = Pra05FixtureScripts.CreateRepeatedPanScript(definition);
        var phases = script.Steps.GroupBy(s => s.Phase).ToDictionary(g => g.Key, g => g.Count());
        Assert.Equal(Pra05FixtureScripts.RepeatedPanColumns * 2, phases["unseen"]);
        Assert.Equal(Pra05FixtureScripts.RepeatedPanColumns - 1, phases["cached-return"]);
        Assert.Equal(Pra05FixtureScripts.RepeatedPanColumns, phases["new-region"]);
        Assert.Equal(3, phases["revisit-old"]);
        Assert.Equal(Enumerable.Range(0, script.Steps.Count), script.Steps.Select(s => s.Index));
        Assert.All(script.Steps, step =>
        {
            Assert.True(step.Zoom > 0);
            Assert.True(definition.Extent.Contains(step.CenterX, step.CenterY));
        });

        // Cached-return revisits row-1 centers from unseen in reverse order.
        var row1Unseen = script.Steps.Where(s => s.Phase == "unseen").Skip(Pra05FixtureScripts.RepeatedPanColumns).Select(s => (s.CenterX, s.CenterY)).ToArray();
        var cachedReturn = script.Steps.Where(s => s.Phase == "cached-return").Select(s => (s.CenterX, s.CenterY)).ToArray();
        Assert.Equal(row1Unseen.Take(11).Reverse().ToArray(), cachedReturn);
    }

    [Fact]
    public void EditBoundaryProbes_UseCallerSuppliedGrid_AndStayAroundBoundaries()
    {
        var definition = Pra05FixtureCatalog.Sweep100K;
        var probes = Pra05FixtureScripts.CreateEditBoundaryProbes(definition, chunkWidth: 256, chunkHeight: 128);
        Assert.Equal(14, probes.Count);
        Assert.Equal(probes.Count, probes.Select(p => p.Id).Distinct(StringComparer.Ordinal).Count());
        var vertical = probes.Where(p => p.BoundaryKind == "vertical").ToArray();
        var horizontal = probes.Where(p => p.BoundaryKind == "horizontal").ToArray();
        var corner = probes.Where(p => p.BoundaryKind == "corner").ToArray();
        Assert.Equal(6, vertical.Length);
        Assert.Equal(6, horizontal.Length);
        Assert.Equal(2, corner.Length);
        Assert.Equal(2, vertical.Count(p => p.OffsetX == 0));
        Assert.Equal(2, vertical.Count(p => p.OffsetX < 0));
        Assert.Equal(2, vertical.Count(p => p.OffsetX > 0));
        Assert.All(vertical, p => Assert.Equal(0, p.OffsetY));
        Assert.All(horizontal, p => Assert.Equal(0, p.OffsetX));
        Assert.All(probes, p => Assert.True(definition.Extent.Contains(p.X, p.Y)));

        // Different candidate grid sizes produce different probe positions but never invent a default.
        var probes512 = Pra05FixtureScripts.CreateEditBoundaryProbes(definition, chunkWidth: 512, chunkHeight: 512);
        Assert.NotEqual(vertical[0].X, probes512.First(p => p.BoundaryKind == "vertical").X);
    }

    [Fact]
    public void OverlayScript_SelectionIsUniqueAndAnimationStaysInsideExtent()
    {
        var definition = Pra05FixtureCatalog.DenseUrban20K;
        var script = Pra05FixtureScripts.CreateOverlayScript(definition);
        Assert.Equal(64, script.SelectedObjectIndices.Count);
        Assert.Equal(64, script.SelectedObjectIndices.Distinct().Count());
        Assert.All(script.SelectedObjectIndices, i => Assert.InRange(i, 0, definition.ObjectCount - 1));
        Assert.Equal(120, script.AnimationFrames.Count);
        Assert.Equal(Enumerable.Range(0, 120), script.AnimationFrames.Select(f => f.FrameIndex));
        Assert.All(script.AnimationFrames, frame => Assert.True(definition.Extent.Contains(frame.X, frame.Y)));
    }

    [Fact]
    public void RasterStandIn_IsDeterministicCompleteAndDistinguishesCoverageModes()
    {
        var first = Pra05RasterStandInFactory.Create(20261234, Pra05FixtureCatalog.CanonicalExtent);
        var second = Pra05RasterStandInFactory.Create(20261234, Pra05FixtureCatalog.CanonicalExtent);
        Assert.Equal(first.FieldRevisionFingerprint, second.FieldRevisionFingerprint);
        Assert.Equal(64, first.FieldRevisionFingerprint.Length);
        Assert.Equal(256, first.Tiles.Count);
        Assert.Equal(16, first.Columns);
        Assert.Equal(16, first.Rows);
        Assert.Equal(256 * 256 * 4, first.SimulatedDecodedRgbaBytesPerTile);
        Assert.Equal(
            new[] { Pra05RasterTileKind.NoData, Pra05RasterTileKind.ValidZero, Pra05RasterTileKind.Valid }.Order(),
            first.Tiles.Select(t => t.Kind).Distinct().Order());
        Assert.Equal(first.Tiles.Select(t => (t.Column, t.Row)).Distinct().Count(), first.Tiles.Count);
        Assert.Equal(first.Tiles.Sum(t => t.Bounds.Width * t.Bounds.Height), first.Extent.Width * first.Extent.Height, 6);
        Assert.All(first.Tiles, tile =>
        {
            Assert.True(first.Extent.Contains(tile.Bounds.MinX, tile.Bounds.MinY));
            Assert.True(first.Extent.Contains(tile.Bounds.MaxX, tile.Bounds.MaxY));
            if (tile.Kind == Pra05RasterTileKind.NoData) Assert.Equal((-1, -1), (tile.ValueMin, tile.ValueMax));
            if (tile.Kind == Pra05RasterTileKind.ValidZero) Assert.Equal((0, 0), (tile.ValueMin, tile.ValueMax));
            if (tile.Kind == Pra05RasterTileKind.Valid) Assert.True(tile.ValueMax > tile.ValueMin);
        });
    }

    [Fact]
    public void AuthoredRecipe_CountsMatchDefinition_AndSnapshotBuildIsExplicitlyUnsupported()
    {
        var recipe = Pra05FixtureCatalog.AuthoredDenseCity;
        Assert.Equal(
            recipe.Definition.ObjectCount,
            recipe.BuildingPolygons + recipe.RoadLines + recipe.RiverLines + recipe.LandmarkPoints + recipe.LargeLandmassPolygons);
        Assert.Equal(1_200, recipe.Definition.ObjectCount);
        Assert.Equal(77, recipe.LabeledObjectCount);
        Assert.Equal(recipe.LabeledObjectCount, recipe.Definition.Composition.LabelCount);
        Assert.Equal(recipe.BuildingPolygons + recipe.LargeLandmassPolygons, recipe.Definition.Composition.PolygonCount);
        Assert.Equal(recipe.RoadLines + recipe.RiverLines, recipe.Definition.Composition.LineCount);
        Assert.Equal(recipe.LandmarkPoints, recipe.Definition.Composition.PointCount);
        Assert.Equal(64, Pra05FixtureDigest.ComputeRecipeSpec(recipe).Length);
        var exception = Assert.Throws<NotSupportedException>(() => Pra05FixtureFactory.Build(recipe.Definition));
        Assert.Contains("authored", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void DeterministicRngAndIds_ArePinnedStableFunctions()
    {
        var rng = new Pra05DeterministicRng(0);
        Assert.Equal(0xE220A8397B1DCDAFUL, rng.NextUInt64());
        Assert.Equal(0x6E789E6AA1B965F4UL, rng.NextUInt64());
        Assert.Equal(Pra05DeterministicIds.ObjectId(20261230, 123), Pra05DeterministicIds.ObjectId(20261230, 123));
        Assert.NotEqual(Pra05DeterministicIds.ObjectId(20261230, 123), Pra05DeterministicIds.ObjectId(20261230, 124));
        Assert.NotEqual(Pra05DeterministicIds.ObjectId(20261230, 123), Pra05DeterministicIds.ObjectId(20261231, 123));
        Assert.NotEqual(Guid.Empty, Pra05DeterministicIds.ProjectId(1));
        Assert.NotEqual(Guid.Empty, Pra05DeterministicIds.SpatialReferenceGuid(1));
    }

    private static bool DecimalPlacesAreFinite(SceneBounds bounds)
        => bounds.HasContent
            && double.IsFinite(bounds.MinX)
            && double.IsFinite(bounds.MinY)
            && double.IsFinite(bounds.MaxX)
            && double.IsFinite(bounds.MaxY);

    private const string Sweep100KContentDigest = "9b2fa952da63cd5e5b126e4fc81473fab4945b7b710e4745af54e4795e59812b";
    private static readonly IReadOnlyDictionary<string, string> PinnedContentDigests = new Dictionary<string, string>
    {
        ["dense-urban-20k"] = "d922c7f9b853ed2a9e919140ca0fcc4982bfe5fc37c5bc75b0dad9e7cdac4c78",
        ["long-corridors-1152"] = "f3b7dd61bc7635b18f27d85dd67569ae96a2e3d69b28b5008454b678ca09b1ae",
        ["large-polygons-sparse-2144"] = "187ef251aebf2f99ed4f24abe335dba8df56483b8209ee177e31a95f0c1c0878",
        ["multilingual-labels-2k"] = "a9621f8c36bd102635fc9d2c664c8f9238a315ff54a9db24ee2be7a78cb3db38",
        ["mixed-vector-raster-25k"] = "47743339237afd37d924914652d5802b2aebfe27f31ebedfd9fe1dea241a36d0",
    };
}