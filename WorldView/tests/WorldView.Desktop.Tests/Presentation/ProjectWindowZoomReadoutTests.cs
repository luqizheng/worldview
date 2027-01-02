using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using WorldView.Application.Abstractions;
using WorldView.Application.Sessions;
using WorldView.Application.UseCases;
using WorldView.Desktop.Rendering;
using WorldView.Desktop.Tests.Testing;
using WorldView.Desktop.ViewModels;
using WorldView.Desktop.Views;
using WorldView.Domain.Time;
using WorldView.Presentation.Assembly;
using WorldView.Presentation.Identity;
using WorldView.Presentation.Projection;
using WorldView.Presentation.Publication;
using WorldView.Presentation.Results;
using WorldView.Presentation.Scene;
using Xunit;

namespace WorldView.Desktop.Tests.Presentation;

/// <summary>
/// Regression coverage for the real-window zoom readout defect observed during PRA-04
/// verification: immediately after opening a map the toolbar/status still showed <c>100%</c>
/// while the binding had already fitted the declared Map Extent (about <c>267%</c>); the
/// readout only caught up after the first manual zoom action.
/// </summary>
public sealed class ProjectWindowZoomReadoutTests
{
    private static readonly Lazy<HeadlessUnitTestSession> _session = new(
        () => HeadlessUnitTestSession.GetOrStartForAssembly(typeof(ProjectWindowZoomReadoutTests).Assembly),
        LazyThreadSafetyMode.ExecutionAndPublication);

    [Fact]
    public Task OpeningMap_WithDeclaredExtent_ShowsFittedZoomInToolbarAndStatusBar() =>
        _session.Value.Dispatch(() =>
        {
            var projectId = Guid.NewGuid();
            var mapId = Guid.NewGuid();
            var initialState = MapInitialStateContentIdentity.FromAuthoritativeRead(
                projectId, mapId, Guid.NewGuid());
            var spatialReference = SpatialReferenceDefinitionIdentity.FromValidatedDefinition(
                projectId, "local-cartesian", 1, new string('a', 64));
            var releasePrepare = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            ContentScenePreparationFactory contentFactory = request =>
            {
                var identity = SceneContentIdentity.Compute(request.Context, initialState, spatialReference);
                var items = new SceneItem[]
                {
                    new ScenePointItem(
                        new SceneItemSource(
                            request.Context.MapId,
                            Guid.NewGuid(),
                            Guid.NewGuid(),
                            initialState.RevisionId,
                            "point_of_interest"),
                        new ScenePoint(0, 0),
                        BuiltinNeutralSceneStyles.PoiPoint)
                };
                var content = new ContentSceneProjection(identity, initialState, spatialReference, items);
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
                return new ContentScenePreparationPlan(
                    request.Context,
                    initialState,
                    spatialReference,
                    async _ =>
                    {
                        await releasePrepare.Task.ConfigureAwait(true);
                        return new ContentScenePreparationOutput(background, contentResult);
                    },
                    new MapSceneExtentSnapshot(-100m, -100m, 100m, 100m));
            };

            var session = TestSessions.CreateReadySession();
            var mapQuery = new FakeMapQueryService();
            var map = new MapSummary { MapId = mapId, DisplayName = "缩放读数回归" };
            mapQuery.Maps.Add(map);
            var vm = new ProjectWorkspaceViewModel(
                session,
                mapQuery,
                new StubContextResolver(),
                new CreateMapUseCase(session, new FakeMapCreationService(mapQuery)),
                contentPreparationFactory: contentFactory);

            var window = new ProjectWindow();
            try
            {
                window.DataContext = vm;
                window.Width = 1200;
                window.Height = 800;
                window.Show();
                Dispatcher.UIThread.RunJobs();

                // Open the map while the initial content preparation is still in flight:
                // the viewport control is bound and laid out before any snapshot exists. Once
                // the declared extent is known, default framing changes the camera; the
                // toolbar/status readout must follow it without waiting for a user zoom.
                var openTask = vm.OpenMapAsync(map);
                PumpUntil(() => vm.Workspaces.Count == 1
                    && window.FindControl<ContentControl>("ViewportHost")?.Content is MapViewportControl,
                    openTask);
                AvaloniaHeadlessPlatform.ForceRenderTimerTick(1);
                Dispatcher.UIThread.RunJobs();
                var toolbar = window.FindControl<TextBlock>("ToolbarZoomText");
                var status = window.FindControl<TextBlock>("StatusBarZoomText");
                Assert.NotNull(toolbar);
                Assert.NotNull(status);

                var workspace = Assert.Single(vm.Workspaces);
                var binding = vm.GetViewportBinding(workspace);
                Assert.NotNull(binding);
                var initialZoom = binding!.Camera.Zoom;
                Assert.True(initialZoom > 2, $"Expected default camera to fit the declared extent, but zoom was {initialZoom}.");
                var initialExpected = $"{Math.Round(initialZoom * 100)}%";
                Assert.NotEqual("100%", initialExpected);
                Assert.Equal(initialExpected, toolbar!.Text);
                Assert.Equal($"缩放 {initialExpected}", status!.Text);

                // Snapshot publishes after the control is already laid out; the next frames
                // still track the fitted camera without any manual zoom input.
                releasePrepare.SetResult();
                PumpUntil(() => openTask.IsCompleted, openTask);
                openTask.GetAwaiter().GetResult();
                Dispatcher.UIThread.RunJobs();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick(1);
                Dispatcher.UIThread.RunJobs();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick(1);
                Dispatcher.UIThread.RunJobs();

                var zoom = binding.Camera.Zoom;
                Assert.True(zoom > 2, $"Expected default camera to fit the declared extent, but zoom was {zoom}.");
                var expected = $"{Math.Round(zoom * 100)}%";
                Assert.NotEqual("100%", expected);
                Assert.Equal(expected, toolbar.Text);
                Assert.Equal($"缩放 {expected}", status.Text);

                // User pans/zooms away, then clicks the real toolbar "适应窗口" button:
                // the formal map should re-fit its authoritative extent and refresh readouts.
                binding.SetCamera(new ViewportCamera(40, 30, 0.5));
                Dispatcher.UIThread.RunJobs();
                var fitButton = window.FindControl<Button>("ZoomToFitButton");
                Assert.NotNull(fitButton);
                fitButton!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick(1);
                Dispatcher.UIThread.RunJobs();

                Assert.Equal(0, binding.Camera.CenterX, 8);
                Assert.Equal(0, binding.Camera.CenterY, 8);
                Assert.True(binding.Camera.Zoom > 2,
                    $"Expected fit-window to restore declared extent zoom, but zoom was {binding.Camera.Zoom}.");
                Assert.Equal("已按当前视口适配显示范围。", vm.WorkspaceStatusText);
                var fittedExpected = $"{Math.Round(binding.Camera.Zoom * 100)}%";
                Assert.Equal(fittedExpected, toolbar.Text);
                Assert.Equal($"缩放 {fittedExpected}", status.Text);
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);

    [Fact]
    public Task DefaultCameraAppliedDuringRender_RaisesCameraChanged_ForReadoutSubscribers() =>
        _session.Value.Dispatch(() =>
        {
            var projectId = Guid.NewGuid();
            var mapId = Guid.NewGuid();
            var initialState = MapInitialStateContentIdentity.FromAuthoritativeRead(
                projectId, mapId, Guid.NewGuid());
            var spatialReference = SpatialReferenceDefinitionIdentity.FromValidatedDefinition(
                projectId, "local-cartesian", 1, new string('b', 64));

            var binding = new MapViewportBinding(new WorkspaceViewState());
            var control = new MapViewportControl();
            control.Bind(binding);
            var window = new Window
            {
                Width = 800,
                Height = 600,
                Content = control
            };

            try
            {
                window.Show();
                Dispatcher.UIThread.RunJobs();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick(1);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(1, binding.Camera.Zoom, 10);

                var notifications = 0;
                control.CameraChanged += () => notifications++;

                // Extent arrives after layout and without any resize or user input; only
                // Render -> CaptureFrame applies the default camera here.
                binding.SetDeclaredMapExtent(
                    new MapSceneExtentSnapshot(-100m, -100m, 100m, 100m),
                    initialState,
                    spatialReference);
                Assert.Equal(1, binding.Camera.Zoom, 10);
                control.InvalidateVisual();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick(1);
                Dispatcher.UIThread.RunJobs();

                Assert.True(binding.Camera.Zoom > 2,
                    $"Expected default camera to fit the declared extent, but zoom was {binding.Camera.Zoom}.");
                Assert.True(notifications > 0, "Expected CameraChanged after default framing changed the camera.");
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);

    [Fact]
    public Task CenterOnWorldPoint_PreservesZoomAndRaisesCameraChanged() =>
        _session.Value.Dispatch(() =>
        {
            var binding = new MapViewportBinding(new WorkspaceViewState());
            var control = new MapViewportControl();
            control.Bind(binding);
            var window = new Window
            {
                Width = 800,
                Height = 600,
                Content = control
            };

            try
            {
                window.Show();
                Dispatcher.UIThread.RunJobs();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick(1);
                Dispatcher.UIThread.RunJobs();

                binding.SetCamera(new ViewportCamera(1, 2, 3));
                var notifications = 0;
                control.CameraChanged += () => notifications++;

                Assert.True(control.CenterOnWorldPoint(new ScenePoint(123.5, -45.25)));
                Assert.Equal(123.5, binding.Camera.CenterX, 8);
                Assert.Equal(-45.25, binding.Camera.CenterY, 8);
                Assert.Equal(3, binding.Camera.Zoom, 8);
                Assert.True(notifications > 0, "Expected CameraChanged after centering on a world point.");
                Assert.False(control.CenterOnWorldPoint(new ScenePoint(double.NaN, 0)));
                Assert.Equal(123.5, binding.Camera.CenterX, 8);
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);

    [Fact]
    public Task FocusOnBounds_FitsObjects_ClampsTinyShapes_AndKeepsPointZoom() =>
        _session.Value.Dispatch(() =>
        {
            var largeBounds = SceneBounds.FromCorners(100, 50, 500, 250);
            Assert.True(MapViewportBinding.TryComputeFocusCamera(800, 600, largeBounds, 0.5, out var largeCamera));
            Assert.Equal(300, largeCamera.CenterX, 8);
            Assert.Equal(150, largeCamera.CenterY, 8);
            var expectedZoom = Math.Min((800d - 72d) / 400d, (600d - 72d) / 200d);
            Assert.Equal(expectedZoom, largeCamera.Zoom, 8);

            var tinyBounds = SceneBounds.FromCorners(10, 20, 11, 21);
            Assert.True(MapViewportBinding.TryComputeFocusCamera(800, 600, tinyBounds, 0.5, out var tinyCamera));
            Assert.Equal(2, tinyCamera.Zoom, 8);

            Assert.True(MapViewportBinding.TryComputeFocusCamera(800, 600, tinyBounds, 3.64, out var alreadyZoomedCamera));
            Assert.Equal(3.64, alreadyZoomedCamera.Zoom, 8);

            var horizontalLine = SceneBounds.FromCorners(0, 10, 100, 10);
            Assert.True(MapViewportBinding.TryComputeFocusCamera(800, 600, horizontalLine, 0.5, out var lineCamera));
            Assert.Equal(50, lineCamera.CenterX, 8);
            Assert.Equal(10, lineCamera.CenterY, 8);
            Assert.Equal(2, lineCamera.Zoom, 8);

            Assert.False(MapViewportBinding.TryComputeFocusCamera(800, 600, SceneBounds.Empty, 1, out _));
            Assert.False(MapViewportBinding.TryComputeFocusCamera(0, 600, largeBounds, 1, out _));

            var binding = new MapViewportBinding(new WorkspaceViewState());
            var control = new MapViewportControl();
            control.Bind(binding);
            var window = new Window
            {
                Width = 800,
                Height = 600,
                Content = control
            };

            try
            {
                window.Show();
                Dispatcher.UIThread.RunJobs();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick(1);
                Dispatcher.UIThread.RunJobs();

                binding.SetCamera(new ViewportCamera(10, 20, 0.75));
                var notifications = 0;
                control.CameraChanged += () => notifications++;

                Assert.True(control.FocusOnBounds(SceneBounds.FromPoints(new[] { new ScenePoint(123.5, -45.25) })));
                Assert.Equal(123.5, binding.Camera.CenterX, 8);
                Assert.Equal(-45.25, binding.Camera.CenterY, 8);
                Assert.Equal(0.75, binding.Camera.Zoom, 8);
                Assert.True(notifications > 0, "Expected CameraChanged after focusing a point.");

                var before = notifications;
                Assert.True(control.FocusOnBounds(largeBounds));
                Assert.Equal(300, binding.Camera.CenterX, 8);
                Assert.Equal(150, binding.Camera.CenterY, 8);
                Assert.Equal(expectedZoom, binding.Camera.Zoom, 6);
                Assert.True(notifications > before, "Expected CameraChanged after focusing bounds.");
                Assert.False(control.FocusOnBounds(SceneBounds.Empty));
                Assert.Equal(300, binding.Camera.CenterX, 8);
                Assert.Equal(expectedZoom, binding.Camera.Zoom, 6);
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);

    private static void PumpUntil(Func<bool> condition, Task task)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!condition())
        {
            Dispatcher.UIThread.RunJobs();
            if (task.IsCompleted)
            {
                task.GetAwaiter().GetResult();
            }

            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException("Timed out while pumping the headless UI queue.");
            }

            Thread.Sleep(1);
        }
    }
}