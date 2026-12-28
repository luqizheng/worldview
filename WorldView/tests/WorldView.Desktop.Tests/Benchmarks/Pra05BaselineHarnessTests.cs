using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Headless;
using SkiaSharp;
using WorldView.Desktop.Rendering;
using WorldView.TestFixtures.Pra05;
using Xunit;

namespace WorldView.Desktop.Tests.Benchmarks;

/// <summary>
/// PRA-05-FIXTURES-01 baseline measurement harness. This is a pre-PRA-05 diagnostic baseline over the
/// existing SnapshotSpatialIndex, ViewportQueryRegion, MapSceneRenderer and PRA-04 label pipeline.
/// It implements no Render Chunk, fragment, LOD policy, cache or raster presentation production code
/// and asserts no timing budgets. The test is a no-op unless WV_PRA05_BASELINE_OUT is set; when set,
/// it writes one JSON record for the repo evidence packet.
/// Optional environment variables:
///   WV_PRA05_BASELINE_FIXTURES=id1,id2   limit to selected fixture ids;
///   WV_PRA05_BASELINE_RENDER_MODE=full   render every script frame for fixtures &lt;= 25,000 objects
///                                         (default full; count-sweep fixtures always use sampled frames).
/// </summary>
public sealed class Pra05BaselineHarnessTests
{
    private static readonly Lazy<HeadlessUnitTestSession> Session = new(
        () => HeadlessUnitTestSession.GetOrStartForAssembly(typeof(Pra05BaselineHarnessTests).Assembly),
        LazyThreadSafetyMode.ExecutionAndPublication);

    private const int SurfaceWidth = Pra05FixtureScripts.DefaultViewportWidth;
    private const int SurfaceHeight = Pra05FixtureScripts.DefaultViewportHeight;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    [Fact]
    public Task BaselineHarness_WhenEnabled_MeasuresCatalogAndWritesEvidenceJson()
    {
        var outputPath = Environment.GetEnvironmentVariable("WV_PRA05_BASELINE_OUT");
        if (string.IsNullOrWhiteSpace(outputPath))
            return Task.CompletedTask;

        var fullPath = Path.GetFullPath(outputPath);
        return Session.Value.Dispatch(() => Run(fullPath), CancellationToken.None);
    }

    private static void Run(string outputPath)
    {
        var filter = ParseFixtureFilter(Environment.GetEnvironmentVariable("WV_PRA05_BASELINE_FIXTURES"));
        var renderMode = (Environment.GetEnvironmentVariable("WV_PRA05_BASELINE_RENDER_MODE") ?? "full").Trim().ToLowerInvariant();
        var records = new List<Pra05FixtureBaselineRecord>();

        foreach (var definition in Pra05FixtureCatalog.AllDefinitions)
        {
            if (filter is not null && !filter.Contains(definition.Id))
                continue;

            records.Add(definition.Kind == Pra05FixtureKind.AuthoredPackageRecipe
                ? MeasureAuthoredRecipe(definition)
                : MeasureSyntheticFixture(definition, renderMode));
        }

        Assert.NotEmpty(records);
        Assert.Contains(records, r => r.Materialized);
        Assert.All(records.Where(r => r.Materialized), r =>
        {
            Assert.NotNull(r.Build);
            Assert.NotNull(r.ViewportQuery);
            Assert.NotNull(r.Render);
            Assert.Equal(r.Expected.ObjectCount, r.Build!.Snapshot.ItemCount);
            Assert.True(r.ViewportQuery!.ContinuousZoom.StepCount > 0);
            Assert.True(r.Render!.ExecutedFrameCount > 0);
        });

        var document = new Pra05BaselineDocument
        {
            SchemaVersion = "pra05-baseline-v1",
            Packet = "PRA-05-FIXTURES-01",
            GeneratedAtUtc = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture),
            GeneratorVersion = Pra05FixtureCatalog.GeneratorVersion,
            Runtime = new Pra05RuntimeRecord
            {
                OperatingSystem = RuntimeInformation.OSDescription,
                OsArchitecture = RuntimeInformation.OSArchitecture.ToString(),
                ProcessArchitecture = RuntimeInformation.ProcessArchitecture.ToString(),
                Framework = RuntimeInformation.FrameworkDescription,
                ProcessorCount = Environment.ProcessorCount,
                Is64BitProcess = Environment.Is64BitProcess,
            },
            MeasurementPolicy = new Pra05MeasurementPolicyRecord
            {
                BaselineOnly = true,
                ProductionPra05Code = false,
                NumericThresholdsFrozen = false,
                WindowsOnly = true,
                QueryWarmup = "One untimed viewport query at extent center, zoom 1.0, 1600x1000, before scripted query timings.",
                RenderFramePolicy = "Fixtures <= 25,000 objects: all continuous-zoom and repeated-pan steps when renderMode=full; count-sweep fixtures always use deterministic evenly sampled frames. First frame is cold (no warmup removed).",
                AppliedRenderMode = renderMode,
                AuthoredDenseCity = "Recipe only; real .wvproject materialization is deferred to the authored-package harness.",
                OverlayPolicy = "Selection and moving-marker script descriptor only; no production overlay renderer exists before PRA-05.",
                RasterPolicy = "Contract-level stand-in descriptor only; no Field Package decode, sampling, colorization or raster presentation.",
                PendingPra05Metrics = new[]
                {
                    "visible chunks per viewport",
                    "fragments per source feature and fragment count distribution",
                    "Large Feature query count and preparation cost",
                    "LOD switch latency and visual stability",
                    "cache hit/miss/eviction rate and retained bytes for chunk products",
                    "edit invalidation area and rebuild cost",
                    "frame overdraw",
                    "macOS parity and resource lifecycle parity",
                },
            },
            Fixtures = records,
        };

        var directory = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);
        File.WriteAllText(outputPath, JsonSerializer.Serialize(document, JsonOptions));
    }

    private static Pra05FixtureBaselineRecord MeasureAuthoredRecipe(Pra05FixtureDefinition definition)
    {
        var recipe = Pra05FixtureCatalog.AuthoredDenseCity;
        return new Pra05FixtureBaselineRecord
        {
            FixtureId = definition.Id,
            Scenario = definition.Scenario.ToString(),
            Kind = definition.Kind.ToString(),
            GeneratorVersion = Pra05FixtureCatalog.GeneratorVersion,
            Seed = definition.Seed,
            Extent = Pra05MapExtentRecord.From(definition.Extent),
            SpecDigest = Pra05FixtureDigest.ComputeSpec(definition),
            Expected = Pra05ExpectedCountsRecord.From(definition.Composition),
            ContractRequirements = definition.ContractRequirements.ToArray(),
            Notes = definition.Notes,
            Materialized = false,
            MaterializationNote = "Authored dense-city .wvproject recipe only; Pra05FixtureFactory.Build intentionally throws NotSupportedException until the authored-package harness exists.",
            AuthoredRecipe = new Pra05AuthoredRecipeRecord
            {
                PackageDirectoryName = recipe.PackageDirectoryName,
                RecipeDigest = Pra05FixtureDigest.ComputeRecipeSpec(recipe),
                BuildingPolygons = recipe.BuildingPolygons,
                RoadLines = recipe.RoadLines,
                RiverLines = recipe.RiverLines,
                LandmarkPoints = recipe.LandmarkPoints,
                LargeLandmassPolygons = recipe.LargeLandmassPolygons,
                LabeledObjectCount = recipe.LabeledObjectCount,
                SemanticNote = "buildings/roads use V1 landmass/river stand-in object types; no building/road Domain type exists in V1.",
            },
        };
    }

    private static Pra05FixtureBaselineRecord MeasureSyntheticFixture(
        Pra05FixtureDefinition definition,
        string renderMode)
    {
        var buildSamples = definition.ObjectCount <= 25_000 ? 3 : definition.ObjectCount <= 100_000 ? 2 : 1;
        var buildTimesMs = new List<double>(buildSamples);
        var buildAllocatedBytes = new List<long>(buildSamples);
        Pra05BuiltFixture? built = null;
        for (var sample = 0; sample < buildSamples; sample++)
        {
            var allocBefore = GC.GetAllocatedBytesForCurrentThread();
            var started = Stopwatch.GetTimestamp();
            built = Pra05FixtureFactory.Build(definition);
            var elapsed = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            buildTimesMs.Add(elapsed);
            buildAllocatedBytes.Add(GC.GetAllocatedBytesForCurrentThread() - allocBefore);
        }

        Assert.NotNull(built);
        var snapshot = built!.Snapshot;
        var digestStarted = Stopwatch.GetTimestamp();
        var contentDigest = Pra05FixtureDigest.ComputeContent(snapshot);
        var digestMs = Stopwatch.GetElapsedTime(digestStarted).TotalMilliseconds;

        var build = new Pra05BuildRecord
        {
            BuildSamplesMs = buildTimesMs,
            BuildMedianMs = Percentile(buildTimesMs, 0.50),
            BuildP95Ms = Percentile(buildTimesMs, 0.95),
            BuildAllocatedBytesSamples = buildAllocatedBytes,
            ContentDigest = contentDigest,
            ContentDigestComputeMs = digestMs,
            ContentIdentity = snapshot.ContentIdentity.ToString(),
            LabelSourceFingerprint = snapshot.LabelSourceFingerprint,
            LabelLayoutInputsFingerprint = snapshot.Labels.LayoutInputsFingerprint,
            Snapshot = new Pra05SnapshotDiagnosticsRecord
            {
                ItemCount = snapshot.Diagnostics.ItemCount,
                PointItemCount = snapshot.Diagnostics.PointItemCount,
                LineItemCount = snapshot.Diagnostics.LineItemCount,
                PolygonItemCount = snapshot.Diagnostics.PolygonItemCount,
                SpatialIndexEntryCount = snapshot.Diagnostics.SpatialIndexEntryCount,
                SpatialIndexBuildMs = snapshot.Diagnostics.SpatialIndexBuildDuration.TotalMilliseconds,
                SpatialIndexBuildAllocatedBytes = snapshot.Diagnostics.SpatialIndexBuildAllocatedBytes,
                LabelMemberCount = snapshot.Labels.Diagnostics.MemberCount,
                LabelSourceCount = snapshot.Diagnostics.LabelSourceCount,
                LabelCandidateCount = snapshot.Diagnostics.LabelCandidateCount,
            },
            RasterStandIn = built.RasterStandIn is null ? null : new Pra05RasterStandInRecord
            {
                Id = built.RasterStandIn.Id,
                SchemaVersion = Pra05RasterStandInFactory.SchemaVersion,
                Columns = built.RasterStandIn.Columns,
                Rows = built.RasterStandIn.Rows,
                DisplayTilePixelWidth = built.RasterStandIn.DisplayTilePixelWidth,
                DisplayTilePixelHeight = built.RasterStandIn.DisplayTilePixelHeight,
                SimulatedDecodedRgbaBytesPerTile = built.RasterStandIn.SimulatedDecodedRgbaBytesPerTile,
                FieldRevisionFingerprint = built.RasterStandIn.FieldRevisionFingerprint,
                TileCount = built.RasterStandIn.Tiles.Count,
                TileKinds = built.RasterStandIn.Tiles
                    .GroupBy(t => t.Kind.ToString())
                    .OrderBy(g => g.Key, StringComparer.Ordinal)
                    .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal),
            },
        };

        var zoomScript = Pra05FixtureScripts.CreateContinuousZoomScript(definition);
        var panScript = Pra05FixtureScripts.CreateRepeatedPanScript(definition);
        var overlayScript = Pra05FixtureScripts.CreateOverlayScript(definition);
        var viewportQuery = MeasureViewportQueries(snapshot, zoomScript, panScript);
        var render = MeasureRenderer(snapshot, zoomScript, panScript, definition, renderMode);

        return new Pra05FixtureBaselineRecord
        {
            FixtureId = definition.Id,
            Scenario = definition.Scenario.ToString(),
            Kind = definition.Kind.ToString(),
            GeneratorVersion = Pra05FixtureCatalog.GeneratorVersion,
            Seed = definition.Seed,
            Extent = Pra05MapExtentRecord.From(definition.Extent),
            SpecDigest = Pra05FixtureDigest.ComputeSpec(definition),
            Expected = Pra05ExpectedCountsRecord.From(definition.Composition),
            ContractRequirements = definition.ContractRequirements.ToArray(),
            Notes = definition.Notes,
            Materialized = true,
            Build = build,
            ViewportQuery = viewportQuery,
            Render = render,
            OverlayScript = new Pra05OverlayScriptRecord
            {
                ScriptId = overlayScript.Id,
                SelectedObjectCount = overlayScript.SelectedObjectIndices.Count,
                AnimationFrameCount = overlayScript.AnimationFrames.Count,
                RendererStatus = "descriptor-only: no production overlay renderer exists before PRA-05",
            },
        };
    }

    private static Pra05ViewportQueryRecord MeasureViewportQueries(
        WorldView.Presentation.Scene.SceneSnapshot snapshot,
        Pra05ViewportScript zoomScript,
        Pra05ViewportScript panScript)
    {
        // One untimed warmup query at the extent center to keep first-call JIT out of the scripted numbers.
        var warmupFrame = new ViewportFrameInput(
            snapshot, SurfaceWidth, SurfaceHeight, 1.0, 0, 0, 1.0, 1);
        _ = ViewportQueryRegion.SelectVisibleCandidates(snapshot.SpatialIndex, warmupFrame);

        var zoom = MeasureQueryScript(snapshot, "continuous-zoom", zoomScript.Steps);
        var pan = MeasureQueryScript(snapshot, "repeated-pan", panScript.Steps);
        return new Pra05ViewportQueryRecord
        {
            ContinuousZoom = zoom,
            RepeatedPan = pan,
        };
    }

    private static Pra05QueryScriptRecord MeasureQueryScript(
        WorldView.Presentation.Scene.SceneSnapshot snapshot,
        string scriptName,
        IReadOnlyList<Pra05ViewportStep> steps)
    {
        var stepRecords = new List<Pra05QueryStepRecord>(steps.Count);
        foreach (var step in steps)
        {
            var frame = new ViewportFrameInput(
                snapshot,
                step.WidthLogicalPx,
                step.HeightLogicalPx,
                step.RenderScaling,
                step.CenterX,
                step.CenterY,
                step.Zoom,
                ViewportGeneration: 1);
            var started = Stopwatch.GetTimestamp();
            var candidates = ViewportQueryRegion.SelectVisibleCandidates(snapshot.SpatialIndex, frame);
            var elapsedMs = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            stepRecords.Add(new Pra05QueryStepRecord
            {
                Script = scriptName,
                Index = step.Index,
                Phase = step.Phase,
                CenterX = step.CenterX,
                CenterY = step.CenterY,
                Zoom = step.Zoom,
                CandidateCount = candidates.Count,
                ElapsedMs = elapsedMs,
            });
        }

        var timings = stepRecords.Select(s => s.ElapsedMs).ToList();
        var candidateCounts = stepRecords.Select(s => s.CandidateCount).ToList();
        return new Pra05QueryScriptRecord
        {
            StepCount = stepRecords.Count,
            TotalMs = timings.Sum(),
            MeanMs = timings.Average(),
            P50Ms = Percentile(timings, 0.50),
            P95Ms = Percentile(timings, 0.95),
            MaxMs = timings.Max(),
            TotalCandidateCount = (long)candidateCounts.Sum(v => (long)v),
            MinCandidatesPerStep = candidateCounts.Min(),
            MaxCandidatesPerStep = candidateCounts.Max(),
            Steps = stepRecords,
        };
    }

    private static Pra05RenderRecord MeasureRenderer(
        WorldView.Presentation.Scene.SceneSnapshot snapshot,
        Pra05ViewportScript zoomScript,
        Pra05ViewportScript panScript,
        Pra05FixtureDefinition definition,
        string renderMode)
    {
        var fullScript = renderMode == "full" && definition.ObjectCount <= 25_000;
        var zoomSteps = fullScript ? zoomScript.Steps : SampleEvenly(zoomScript.Steps, definition.ObjectCount <= 25_000 ? 9 : 5);
        var panSteps = fullScript ? panScript.Steps : SampleEvenly(panScript.Steps, definition.ObjectCount <= 25_000 ? 4 : 2);
        var frames = new List<Pra05RenderFrameRecord>(zoomSteps.Count + panSteps.Count);

        using var renderer = new MapSceneRenderer();
        using var surface = SKSurface.Create(new SKImageInfo(SurfaceWidth, SurfaceHeight, SKColorType.Bgra8888, SKAlphaType.Premul));
        Assert.NotNull(surface);
        var canvas = surface.Canvas;

        RenderScript("continuous-zoom", zoomSteps, frames, renderer, canvas, snapshot);
        RenderScript("repeated-pan", panSteps, frames, renderer, canvas, snapshot);

        var zoomFrames = frames.Where(f => f.Script == "continuous-zoom").ToList();
        var panFrames = frames.Where(f => f.Script == "repeated-pan").ToList();
        return new Pra05RenderRecord
        {
            Policy = fullScript ? "full-script" : "sampled-steps",
            SurfaceWidth = SurfaceWidth,
            SurfaceHeight = SurfaceHeight,
            ExecutedFrameCount = frames.Count,
            TotalMs = frames.Sum(f => f.ElapsedMs),
            MeanMs = frames.Average(f => f.ElapsedMs),
            P50Ms = Percentile(frames.Select(f => f.ElapsedMs).ToList(), 0.50),
            P95Ms = Percentile(frames.Select(f => f.ElapsedMs).ToList(), 0.95),
            MaxMs = frames.Max(f => f.ElapsedMs),
            TotalAllocatedBytes = frames.Sum(f => f.AllocatedBytes),
            ContinuousZoom = Pra05RenderScriptSummary.From(zoomFrames),
            RepeatedPan = Pra05RenderScriptSummary.From(panFrames),
            Frames = frames,
        };
    }

    private static void RenderScript(
        string scriptName,
        IReadOnlyList<Pra05ViewportStep> steps,
        List<Pra05RenderFrameRecord> output,
        MapSceneRenderer renderer,
        SKCanvas canvas,
        WorldView.Presentation.Scene.SceneSnapshot snapshot)
    {
        foreach (var step in steps)
        {
            var frame = new ViewportFrameInput(
                snapshot,
                step.WidthLogicalPx,
                step.HeightLogicalPx,
                step.RenderScaling,
                step.CenterX,
                step.CenterY,
                step.Zoom,
                ViewportGeneration: 1);
            var allocBefore = GC.GetAllocatedBytesForCurrentThread();
            var started = Stopwatch.GetTimestamp();
            renderer.Draw(canvas, frame);
            var elapsedMs = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            var allocated = GC.GetAllocatedBytesForCurrentThread() - allocBefore;
            output.Add(new Pra05RenderFrameRecord
            {
                Script = scriptName,
                Index = step.Index,
                Phase = step.Phase,
                CenterX = step.CenterX,
                CenterY = step.CenterY,
                Zoom = step.Zoom,
                ElapsedMs = elapsedMs,
                AllocatedBytes = allocated,
                LabelStats = renderer.LastLabelRenderStats is { } stats
                    ? new Pra05LabelStatsRecord
                    {
                        CandidateCount = stats.CandidateCount,
                        PlacedCount = stats.PlacedCount,
                        ShapingFailureCount = stats.ShapingFailureCount,
                        DuplicateCount = stats.DuplicateCount,
                        RejectedNonFiniteTransformCount = stats.RejectedNonFiniteTransformCount,
                        RejectedNoPlacementCount = stats.RejectedNoPlacementCount,
                        LayoutCacheHit = stats.LayoutCacheHit,
                        ShapedCacheHits = stats.ShapedCacheHits,
                        ShapedCacheMisses = stats.ShapedCacheMisses,
                        RasterCacheHits = stats.RasterCacheHits,
                        RasterCacheMisses = stats.RasterCacheMisses,
                    }
                    : null,
            });
        }
    }

    private static IReadOnlyList<Pra05ViewportStep> SampleEvenly(IReadOnlyList<Pra05ViewportStep> steps, int count)
    {
        if (steps.Count <= count)
            return steps;
        if (count <= 1)
            return new[] { steps[0] };
        var selected = new List<Pra05ViewportStep>(count);
        for (var i = 0; i < count; i++)
        {
            var index = (int)Math.Round((double)i * (steps.Count - 1) / (count - 1), MidpointRounding.AwayFromZero);
            selected.Add(steps[index]);
        }

        return selected.DistinctBy(s => s.Index).ToArray();
    }

    private static HashSet<string>? ParseFixtureFilter(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;
        var ids = raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return ids.Length == 0 ? null : new HashSet<string>(ids, StringComparer.Ordinal);
    }

    private static double Percentile(List<double> samples, double p)
    {
        var sorted = samples.OrderBy(static value => value).ToArray();
        var index = Math.Clamp((int)Math.Ceiling(p * sorted.Length) - 1, 0, sorted.Length - 1);
        return sorted[index];
    }

    private sealed class Pra05BaselineDocument
    {
        public required string SchemaVersion { get; init; }
        public required string Packet { get; init; }
        public required string GeneratedAtUtc { get; init; }
        public required string GeneratorVersion { get; init; }
        public required Pra05RuntimeRecord Runtime { get; init; }
        public required Pra05MeasurementPolicyRecord MeasurementPolicy { get; init; }
        public required IReadOnlyList<Pra05FixtureBaselineRecord> Fixtures { get; init; }
    }

    private sealed class Pra05RuntimeRecord
    {
        public required string OperatingSystem { get; init; }
        public required string OsArchitecture { get; init; }
        public required string ProcessArchitecture { get; init; }
        public required string Framework { get; init; }
        public required int ProcessorCount { get; init; }
        public required bool Is64BitProcess { get; init; }
    }

    private sealed class Pra05MeasurementPolicyRecord
    {
        public required bool BaselineOnly { get; init; }
        public required bool ProductionPra05Code { get; init; }
        public required bool NumericThresholdsFrozen { get; init; }
        public required bool WindowsOnly { get; init; }
        public required string QueryWarmup { get; init; }
        public required string RenderFramePolicy { get; init; }
        public required string AppliedRenderMode { get; init; }
        public required string AuthoredDenseCity { get; init; }
        public required string OverlayPolicy { get; init; }
        public required string RasterPolicy { get; init; }
        public required IReadOnlyList<string> PendingPra05Metrics { get; init; }
    }

    private sealed class Pra05FixtureBaselineRecord
    {
        public required string FixtureId { get; init; }
        public required string Scenario { get; init; }
        public required string Kind { get; init; }
        public required string GeneratorVersion { get; init; }
        public required int Seed { get; init; }
        public required Pra05MapExtentRecord Extent { get; init; }
        public required string SpecDigest { get; init; }
        public required Pra05ExpectedCountsRecord Expected { get; init; }
        public required IReadOnlyList<string> ContractRequirements { get; init; }
        public required string Notes { get; init; }
        public required bool Materialized { get; init; }
        public string? MaterializationNote { get; init; }
        public Pra05AuthoredRecipeRecord? AuthoredRecipe { get; init; }
        public Pra05BuildRecord? Build { get; init; }
        public Pra05ViewportQueryRecord? ViewportQuery { get; init; }
        public Pra05RenderRecord? Render { get; init; }
        public Pra05OverlayScriptRecord? OverlayScript { get; init; }
    }

    private sealed class Pra05MapExtentRecord
    {
        public required double MinX { get; init; }
        public required double MinY { get; init; }
        public required double MaxX { get; init; }
        public required double MaxY { get; init; }
        public required double Width { get; init; }
        public required double Height { get; init; }
        public required double CenterX { get; init; }
        public required double CenterY { get; init; }

        public static Pra05MapExtentRecord From(Pra05MapExtent extent) => new()
        {
            MinX = extent.MinX,
            MinY = extent.MinY,
            MaxX = extent.MaxX,
            MaxY = extent.MaxY,
            Width = extent.Width,
            Height = extent.Height,
            CenterX = extent.CenterX,
            CenterY = extent.CenterY,
        };
    }

    private sealed class Pra05ExpectedCountsRecord
    {
        public required int ObjectCount { get; init; }
        public required int PointCount { get; init; }
        public required int LineCount { get; init; }
        public required int PolygonCount { get; init; }
        public required int LabelCount { get; init; }

        public static Pra05ExpectedCountsRecord From(Pra05FixtureComposition composition) => new()
        {
            ObjectCount = composition.TotalObjectCount,
            PointCount = composition.PointCount,
            LineCount = composition.LineCount,
            PolygonCount = composition.PolygonCount,
            LabelCount = composition.LabelCount,
        };
    }

    private sealed class Pra05AuthoredRecipeRecord
    {
        public required string PackageDirectoryName { get; init; }
        public required string RecipeDigest { get; init; }
        public required int BuildingPolygons { get; init; }
        public required int RoadLines { get; init; }
        public required int RiverLines { get; init; }
        public required int LandmarkPoints { get; init; }
        public required int LargeLandmassPolygons { get; init; }
        public required int LabeledObjectCount { get; init; }
        public required string SemanticNote { get; init; }
    }

    private sealed class Pra05BuildRecord
    {
        public required IReadOnlyList<double> BuildSamplesMs { get; init; }
        public required double BuildMedianMs { get; init; }
        public required double BuildP95Ms { get; init; }
        public required IReadOnlyList<long> BuildAllocatedBytesSamples { get; init; }
        public required string ContentDigest { get; init; }
        public required double ContentDigestComputeMs { get; init; }
        public required string ContentIdentity { get; init; }
        public required string LabelSourceFingerprint { get; init; }
        public required string LabelLayoutInputsFingerprint { get; init; }
        public required Pra05SnapshotDiagnosticsRecord Snapshot { get; init; }
        public Pra05RasterStandInRecord? RasterStandIn { get; init; }
    }

    private sealed class Pra05SnapshotDiagnosticsRecord
    {
        public required int ItemCount { get; init; }
        public required int PointItemCount { get; init; }
        public required int LineItemCount { get; init; }
        public required int PolygonItemCount { get; init; }
        public required int SpatialIndexEntryCount { get; init; }
        public required double SpatialIndexBuildMs { get; init; }
        public required long SpatialIndexBuildAllocatedBytes { get; init; }
        public required int LabelMemberCount { get; init; }
        public required int LabelSourceCount { get; init; }
        public required int LabelCandidateCount { get; init; }
    }

    private sealed class Pra05RasterStandInRecord
    {
        public required string Id { get; init; }
        public required string SchemaVersion { get; init; }
        public required int Columns { get; init; }
        public required int Rows { get; init; }
        public required int DisplayTilePixelWidth { get; init; }
        public required int DisplayTilePixelHeight { get; init; }
        public required int SimulatedDecodedRgbaBytesPerTile { get; init; }
        public required string FieldRevisionFingerprint { get; init; }
        public required int TileCount { get; init; }
        public required IReadOnlyDictionary<string, int> TileKinds { get; init; }
    }

    private sealed class Pra05ViewportQueryRecord
    {
        public required Pra05QueryScriptRecord ContinuousZoom { get; init; }
        public required Pra05QueryScriptRecord RepeatedPan { get; init; }
    }

    private sealed class Pra05QueryScriptRecord
    {
        public required int StepCount { get; init; }
        public required double TotalMs { get; init; }
        public required double MeanMs { get; init; }
        public required double P50Ms { get; init; }
        public required double P95Ms { get; init; }
        public required double MaxMs { get; init; }
        public required long TotalCandidateCount { get; init; }
        public required int MinCandidatesPerStep { get; init; }
        public required int MaxCandidatesPerStep { get; init; }
        public required IReadOnlyList<Pra05QueryStepRecord> Steps { get; init; }
    }

    private sealed class Pra05QueryStepRecord
    {
        public required string Script { get; init; }
        public required int Index { get; init; }
        public required string Phase { get; init; }
        public required double CenterX { get; init; }
        public required double CenterY { get; init; }
        public required double Zoom { get; init; }
        public required int CandidateCount { get; init; }
        public required double ElapsedMs { get; init; }
    }

    private sealed class Pra05RenderRecord
    {
        public required string Policy { get; init; }
        public required int SurfaceWidth { get; init; }
        public required int SurfaceHeight { get; init; }
        public required int ExecutedFrameCount { get; init; }
        public required double TotalMs { get; init; }
        public required double MeanMs { get; init; }
        public required double P50Ms { get; init; }
        public required double P95Ms { get; init; }
        public required double MaxMs { get; init; }
        public required long TotalAllocatedBytes { get; init; }
        public required Pra05RenderScriptSummary ContinuousZoom { get; init; }
        public required Pra05RenderScriptSummary RepeatedPan { get; init; }
        public required IReadOnlyList<Pra05RenderFrameRecord> Frames { get; init; }
    }

    private sealed class Pra05RenderScriptSummary
    {
        public required int FrameCount { get; init; }
        public required double TotalMs { get; init; }
        public required double MeanMs { get; init; }
        public required double P50Ms { get; init; }
        public required double P95Ms { get; init; }
        public required double MaxMs { get; init; }
        public required long AllocatedBytes { get; init; }
        public int? LastCandidateCount { get; init; }
        public int? LastPlacedCount { get; init; }

        public static Pra05RenderScriptSummary From(IReadOnlyList<Pra05RenderFrameRecord> frames)
        {
            var timings = frames.Select(f => f.ElapsedMs).ToList();
            var last = frames.Count > 0 ? frames[^1] : null;
            return new Pra05RenderScriptSummary
            {
                FrameCount = frames.Count,
                TotalMs = timings.Sum(),
                MeanMs = timings.Count == 0 ? 0 : timings.Average(),
                P50Ms = timings.Count == 0 ? 0 : Percentile(timings, 0.50),
                P95Ms = timings.Count == 0 ? 0 : Percentile(timings, 0.95),
                MaxMs = timings.Count == 0 ? 0 : timings.Max(),
                AllocatedBytes = frames.Sum(f => f.AllocatedBytes),
                LastCandidateCount = last?.LabelStats?.CandidateCount,
                LastPlacedCount = last?.LabelStats?.PlacedCount,
            };
        }
    }

    private sealed class Pra05RenderFrameRecord
    {
        public required string Script { get; init; }
        public required int Index { get; init; }
        public required string Phase { get; init; }
        public required double CenterX { get; init; }
        public required double CenterY { get; init; }
        public required double Zoom { get; init; }
        public required double ElapsedMs { get; init; }
        public required long AllocatedBytes { get; init; }
        public Pra05LabelStatsRecord? LabelStats { get; init; }
    }

    private sealed class Pra05LabelStatsRecord
    {
        public required int CandidateCount { get; init; }
        public required int PlacedCount { get; init; }
        public required int ShapingFailureCount { get; init; }
        public required int DuplicateCount { get; init; }
        public required int RejectedNonFiniteTransformCount { get; init; }
        public required int RejectedNoPlacementCount { get; init; }
        public required bool LayoutCacheHit { get; init; }
        public required long ShapedCacheHits { get; init; }
        public required long ShapedCacheMisses { get; init; }
        public required long RasterCacheHits { get; init; }
        public required long RasterCacheMisses { get; init; }
    }

    private sealed class Pra05OverlayScriptRecord
    {
        public required string ScriptId { get; init; }
        public required int SelectedObjectCount { get; init; }
        public required int AnimationFrameCount { get; init; }
        public required string RendererStatus { get; init; }
    }
}