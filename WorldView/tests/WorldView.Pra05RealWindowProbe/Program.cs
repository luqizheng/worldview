using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using WorldView.Application.Abstractions;
using WorldView.Application.Sessions;
using WorldView.Desktop.Rendering;
using WorldView.Desktop.Rendering.Text;
using WorldView.Domain.Time;
using WorldView.Presentation.Assembly;
using WorldView.Presentation.Identity;
using WorldView.Presentation.Projection;
using WorldView.Presentation.Publication;
using WorldView.Presentation.Results;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Text;
using WorldView.TestFixtures.Pra05;

namespace WorldView.Pra05RealWindowProbe;

internal static class ProbeOptions
{
    public static string OutputDirectory { get; set; } = string.Empty;
    public static string BudgetKey { get; set; } = "identity";
    public static string? OverviewBudget { get; set; }
    public static double Zoom { get; set; } = 0.05;
    public static int Width { get; set; } = 1600;
    public static int Height { get; set; } = 1000;
    public static int HoldMs { get; set; } = 12000;
    public static string FixtureId { get; set; } = "formal-vectors-500k";
}

internal sealed class ProbeState
{
    public required SceneSnapshot Snapshot { get; init; }
    public required PreparedViewportRuntimeConfig Config { get; init; }
    public required string OutputDirectory { get; init; }
    public required string BudgetKey { get; init; }
    public required double Zoom { get; init; }
    public required int HoldMs { get; init; }
    public required long FixtureBuildMilliseconds { get; init; }
}

internal sealed class ProbeApp : Avalonia.Application
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
        {
            base.OnFrameworkInitializationCompleted();
            return;
        }

        var window = new Window
        {
            Title = "WorldView PRA-05 500k Real Window Probe",
            Width = ProbeOptions.Width,
            Height = ProbeOptions.Height,
            Background = Brushes.WhiteSmoke,
            CanResize = false,
            Topmost = true,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
        };
        var viewport = new MapViewportControl();
        window.Content = new Border
        {
            Background = Brushes.WhiteSmoke,
            Child = viewport,
        };
        desktop.MainWindow = window;

        window.Opened += async (_, _) =>
        {
            try
            {
                var exitCode = await RunProbeAsync(window, viewport, ProbeApp.ProbeOptionsState);
                desktop.Shutdown(exitCode);
            }
            catch (Exception ex)
            {
                TryWriteCrash(ProbeOptions.OutputDirectory, ex);
                desktop.Shutdown(1);
            }
        };

        base.OnFrameworkInitializationCompleted();
    }

    public static ProbeState? ProbeOptionsState { get; set; }

    private static async Task<int> RunProbeAsync(Window window, MapViewportControl viewport, ProbeState? state)
    {
        if (state is null)
        {
            throw new InvalidOperationException("Probe state was not initialized.");
        }

        Directory.CreateDirectory(state.OutputDirectory);
        using var log = new StreamWriter(Path.Combine(state.OutputDirectory, "probe.log"), append: false)
        {
            AutoFlush = true,
        };
        log.WriteLine($"fixture={ProbeOptions.FixtureId} budget={state.BudgetKey} zoom={state.Zoom.ToString(CultureInfo.InvariantCulture)}");
        log.WriteLine($"window={window.ClientSize.Width}x{window.ClientSize.Height} scaling={window.RenderScaling.ToString(CultureInfo.InvariantCulture)}");

        var runtime = ViewportPresentationRuntime.Create(
            contentPreparationFactory: request => CreatePlan(request, state.Snapshot));
        var binding = new MapViewportBinding(
            new WorkspaceViewState(),
            runtime: runtime,
            preparedPresentationConfig: state.Config);
        viewport.Bind(binding);
        try
        {
            var scaling = window.RenderScaling;
            binding.OnViewportChanged(window.ClientSize.Width, window.ClientSize.Height, scaling);
            await WaitForRenderTickAsync();

            var context = new ValidatedWorkspaceContext
            {
                MapId = state.Snapshot.Context.MapId,
                BranchId = null,
                RootHistoryId = Guid.NewGuid(),
                HistoricalTime = HistoricalTime.Epoch,
            };
            var requestStopwatch = Stopwatch.StartNew();
            var published = await binding.RequestSceneAsync(context);
            var requestSceneMs = requestStopwatch.Elapsed.TotalMilliseconds;
            log.WriteLine($"requestScene>{published.Outcome.State} elapsedMs={requestSceneMs:0.0} failure={published.Failure} diagnostic={published.Outcome.Diagnostic} stage={published.Outcome.RejectionStage}");
            if (published.Outcome.State != PresentationRequestState.Published)
            {
                throw new InvalidOperationException(
                    $"RequestScene did not publish: {published.Outcome.State} stage={published.Outcome.RejectionStage} diagnostic={published.Outcome.Diagnostic} {published.Failure}");
            }
            var firstFrame = await WaitForPreparedFrameAsync(binding, previousVersion: 0, TimeSpan.FromSeconds(180));
            var firstPreparedTotalMs = requestStopwatch.Elapsed.TotalMilliseconds;
            log.WriteLine($"firstPreparedVersion={firstFrame.Snapshot!.SnapshotVersion} totalMs={firstPreparedTotalMs:0.0} prepMs={firstFrame.Snapshot.PreparedContent!.Diagnostics.Timing.PreparationMilliseconds:0.0}");

            binding.SetCamera(new ViewportCamera(0, 0, state.Zoom));
            viewport.InvalidateVisual();
            var zoomStopwatch = Stopwatch.StartNew();
            var lowZoomFrame = await WaitForPreparedFrameAsync(
                binding,
                previousVersion: firstFrame.Snapshot.SnapshotVersion,
                TimeSpan.FromSeconds(180));
            var lowZoomPreparedMs = zoomStopwatch.Elapsed.TotalMilliseconds;
            await WaitForRenderTickAsync();
            await Task.Delay(350);

            viewport.InvalidateVisual();
            await WaitForRenderTickAsync();
            await Task.Delay(250);

            var finalFrame = binding.CaptureFrame();
            var prepared = finalFrame.Snapshot?.PreparedContent
                ?? throw new InvalidOperationException("Final frame has no prepared content.");
            var diagnostics = prepared.Diagnostics;
            var result = new
            {
                fixtureId = ProbeOptions.FixtureId,
                fixtureObjectCount = state.Snapshot.Diagnostics.ItemCount,
                fixtureLabelSourceCount = state.Snapshot.Diagnostics.LabelSourceCount,
                fixtureLabelCandidateCount = state.Snapshot.Diagnostics.LabelCandidateCount,
                budgetKey = state.BudgetKey,
                policyKey = diagnostics.VisibleSetPolicyKey,
                requestedZoom = state.Zoom,
                finalCamera = new { x = binding.Camera.CenterX, y = binding.Camera.CenterY, zoom = binding.Camera.Zoom },
                windowLogicalWidth = window.ClientSize.Width,
                windowLogicalHeight = window.ClientSize.Height,
                renderScaling = scaling,
                fixtureBuildMs = state.FixtureBuildMilliseconds,
                requestSceneMs = requestSceneMs,
                firstPreparedFrameTotalMs = firstPreparedTotalMs,
                lowZoomPreparedFrameMs = lowZoomPreparedMs,
                snapshotVersion = finalFrame.Snapshot!.SnapshotVersion,
                timing = new
                {
                    preparationMs = diagnostics.Timing.PreparationMilliseconds,
                    candidateQueryMs = diagnostics.Timing.CandidateQueryMilliseconds,
                    chunkBuildMs = diagnostics.Timing.ChunkBuildMilliseconds,
                    drawBatchMs = diagnostics.Timing.DrawBatchMilliseconds,
                    selectionMs = diagnostics.VisibleSetSelectionMilliseconds,
                },
                counts = new
                {
                    visibleChunkCount = diagnostics.VisibleChunkCount,
                    builtChunkCount = diagnostics.BuiltChunkCount,
                    reusedChunkCount = diagnostics.ReusedChunkCount,
                    fragmentCount = diagnostics.FragmentCount,
                    largeFeatureCandidateCount = diagnostics.LargeFeatureCandidateCount,
                    largeFeatureFragmentCount = diagnostics.LargeFeatureFragmentCount,
                    drawItemCount = diagnostics.DrawItemCount,
                    visibleSetCandidateCount = diagnostics.VisibleSetCandidateCount,
                    visibleSetSelectedCount = diagnostics.VisibleSetSelectedCount,
                    visibleSetSuppressedCount = diagnostics.VisibleSetSuppressedCount,
                    labelFiltered = prepared.VisibleLabelSourceIds is not null,
                    labelFilterSourceCount = prepared.VisibleLabelSourceIds?.Count ?? state.Snapshot.Labels.Sources.Count,
                },
                visibleBounds = new
                {
                    minX = prepared.VisibleBounds.MinX,
                    minY = prepared.VisibleBounds.MinY,
                    maxX = prepared.VisibleBounds.MaxX,
                    maxY = prepared.VisibleBounds.MaxY,
                },
                input = new
                {
                    bindingId = binding.BindingId,
                    runtimeReady = binding.PreparedSession is not null,
                },
            };

            var resultPath = Path.Combine(state.OutputDirectory, $"probe-result-{state.BudgetKey}.json");
            await File.WriteAllTextAsync(resultPath, JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
            log.WriteLine($"result={resultPath}");

            var handle = window.TryGetPlatformHandle();
            var ready = new
            {
                processId = Environment.ProcessId,
                hwnd = handle?.Handle.ToInt64() ?? 0,
                title = window.Title,
                width = window.ClientSize.Width,
                height = window.ClientSize.Height,
                scaling,
                frameSnapshotVersion = finalFrame.Snapshot.SnapshotVersion,
                policyKey = diagnostics.VisibleSetPolicyKey,
                budgetKey = state.BudgetKey,
            };
            await File.WriteAllTextAsync(
                Path.Combine(state.OutputDirectory, "probe-ready.json"),
                JsonSerializer.Serialize(ready, new JsonSerializerOptions { WriteIndented = true }));
            log.WriteLine("READY");
            await Task.Delay(state.HoldMs);
            log.WriteLine("HOLD_DONE");
            return 0;
        }
        finally
        {
            await binding.RequestClose();
        }
    }

    private static ContentScenePreparationPlan CreatePlan(PresentationRequest request, SceneSnapshot snapshot)
    {
        var mapInitialState = snapshot.MapInitialStateIdentity
            ?? throw new InvalidOperationException("Fixture snapshot is missing Map Initial State identity.");
        var spatialReference = snapshot.SpatialReferenceIdentity
            ?? throw new InvalidOperationException("Fixture snapshot is missing Spatial Reference identity.");
        var orderedItems = new List<(int KindOrder, string ObjectId, string ComponentId, SceneItem Item)>(snapshot.Diagnostics.ItemCount);
        foreach (var item in snapshot.Layers.SelectMany(static layer => layer.Items))
        {
            var (kindOrder, source) = item switch
            {
                ScenePolygonItem polygon => (0, polygon.Source),
                SceneLineItem line => (1, line.Source),
                ScenePointItem point => (2, point.Source),
                _ => throw new InvalidOperationException($"Unsupported fixture item {item.GetType().Name}."),
            };
            orderedItems.Add((
                kindOrder,
                source.ObjectIdentityId.ToString("D"),
                source.GeometryComponentId.ToString("D"),
                item));
        }

        var items = orderedItems
            .OrderBy(static x => x.KindOrder)
            .ThenBy(static x => x.ObjectId, StringComparer.Ordinal)
            .ThenBy(static x => x.ComponentId, StringComparer.Ordinal)
            .Select(static x => x.Item)
            .ToArray();
        var identity = SceneContentIdentity.Compute(request.Context, mapInitialState, spatialReference);
        var labels = snapshot.Labels;
        return new ContentScenePreparationPlan(
            request.Context,
            mapInitialState,
            spatialReference,
            async cancellationToken =>
            {
                await Task.Yield();
                cancellationToken.ThrowIfCancellationRequested();
                var content = new ContentSceneProjection(identity, mapInitialState, spatialReference, items, labels);
                var background = PresentationResult<BlankSceneContent>.Completed(
                    request.Fingerprint,
                    PresentationSubsystems.BlankScene,
                    PresentationResultSchemas.BlankScene,
                    new BlankSceneContent(new BlankBackgroundItem(
                        SceneItemIds.BlankBackground,
                        NeutralBackgroundTokens.BuiltinNeutralV1)));
                var contentResult = PresentationResult<ContentSceneProjection>.Completed(
                    request.Fingerprint,
                    PresentationSubsystems.ContentScene,
                    PresentationResultSchemas.ContentScene,
                    content);
                return new ContentScenePreparationOutput(background, contentResult);
            },
            labelSourceFingerprint: labels.LabelSourceFingerprint);
    }

    private static async Task<ViewportFrameInput> WaitForPreparedFrameAsync(
        MapViewportBinding binding,
        long previousVersion,
        TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            var frame = binding.CaptureFrame();
            var snapshot = frame.Snapshot;
            if (snapshot is not null
                && snapshot.SnapshotVersion > previousVersion
                && snapshot.PreparedContent is not null)
            {
                return frame;
            }

            await Task.Delay(10);
        }

        throw new TimeoutException("Prepared frame was not published before the deadline.");
    }

    private static async Task WaitForRenderTickAsync()
    {
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Render);
        await Task.Delay(100);
    }

    private static void TryWriteCrash(string directory, Exception ex)
    {
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, "probe-error.txt"), ex.ToString());
        }
        catch
        {
            // 不掩盖原始异常。
        }
    }
}

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            ParseArguments(args);
            Directory.CreateDirectory(ProbeOptions.OutputDirectory);
            var definition = Pra05FixtureCatalog.Find(ProbeOptions.FixtureId);
            var fixtureStopwatch = Stopwatch.StartNew();
            var built = Pra05FixtureFactory.Build(definition);
            fixtureStopwatch.Stop();

            PreparedViewportRuntimeConfig config = PreparedViewportRuntimeConfig.BenchmarkCandidate with
            {
                OverviewVisibleSetPolicy = string.Equals(ProbeOptions.BudgetKey, "identity", StringComparison.OrdinalIgnoreCase)
                    ? null
                    : PreparedViewportRuntimeConfig.ParseVisibleSetBudget(ProbeOptions.OverviewBudget),
            };
            if (!string.Equals(ProbeOptions.BudgetKey, "identity", StringComparison.OrdinalIgnoreCase)
                && config.OverviewVisibleSetPolicy is null)
            {
                throw new ArgumentException($"Invalid overview budget: {ProbeOptions.BudgetKey}");
            }

            ProbeApp.ProbeOptionsState = new ProbeState
            {
                Snapshot = built.Snapshot,
                Config = config,
                OutputDirectory = ProbeOptions.OutputDirectory,
                BudgetKey = ProbeOptions.BudgetKey,
                Zoom = ProbeOptions.Zoom,
                HoldMs = ProbeOptions.HoldMs,
                FixtureBuildMilliseconds = (long)Math.Round(fixtureStopwatch.Elapsed.TotalMilliseconds),
            };

            return AppBuilder.Configure<ProbeApp>()
                .UsePlatformDetect()
                .WithInterFont()
                .With(PinnedMapFonts.CreateFontManagerOptions())
                .AfterSetup(_ => PinnedMapFonts.EnsureCollectionsRegistered())
                .LogToTrace()
                .StartWithClassicDesktopLifetime(Array.Empty<string>());
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.ToString());
            TryWriteCrash(ProbeOptions.OutputDirectory, ex);
            return 1;
        }
    }

    private static void ParseArguments(string[] args)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < args.Length; i++)
        {
            if (!args[i].StartsWith("--", StringComparison.Ordinal) || i + 1 >= args.Length)
            {
                throw new ArgumentException($"Invalid argument: {args[i]}");
            }

            map[args[i][2..]] = args[++i];
        }

        if (!map.TryGetValue("out", out var output) || string.IsNullOrWhiteSpace(output))
        {
            throw new ArgumentException("--out <directory> is required.");
        }

        ProbeOptions.OutputDirectory = Path.GetFullPath(output);
        ProbeOptions.BudgetKey = map.TryGetValue("budget", out var budget) ? budget.Trim() : "identity";
        ProbeOptions.OverviewBudget = ProbeOptions.BudgetKey;
        ProbeOptions.Zoom = map.TryGetValue("zoom", out var zoom)
            ? double.Parse(zoom, CultureInfo.InvariantCulture)
            : 0.05;
        ProbeOptions.Width = map.TryGetValue("width", out var width)
            ? int.Parse(width, CultureInfo.InvariantCulture)
            : 1600;
        ProbeOptions.Height = map.TryGetValue("height", out var height)
            ? int.Parse(height, CultureInfo.InvariantCulture)
            : 1000;
        ProbeOptions.HoldMs = map.TryGetValue("hold-ms", out var hold)
            ? int.Parse(hold, CultureInfo.InvariantCulture)
            : 12000;
        ProbeOptions.FixtureId = map.TryGetValue("fixture", out var fixture)
            ? fixture.Trim()
            : "formal-vectors-500k";
    }

    private static void TryWriteCrash(string directory, Exception ex)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(directory))
            {
                return;
            }

            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, "probe-error.txt"), ex.ToString());
        }
        catch
        {
            // 忽略写错误文件失败。
        }
    }
}
