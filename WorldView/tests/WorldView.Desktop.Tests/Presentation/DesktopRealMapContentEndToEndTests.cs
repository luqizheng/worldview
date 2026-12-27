using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SkiaSharp;
using WorldView.Application.Abstractions;
using WorldView.Application.Bootstrap;
using WorldView.Application.Packaging;
using WorldView.Application.Sessions;
using WorldView.Application.UseCases;
using WorldView.Desktop.Rendering;
using WorldView.Desktop.Tests.Testing;
using WorldView.Desktop.Ui;
using WorldView.Desktop.ViewModels;
using WorldView.Domain.Assets;
using WorldView.Domain.Geometry;
using WorldView.Domain.Maps;
using WorldView.Domain.Objects;
using WorldView.Domain.Projects;
using WorldView.Infrastructure.Assets;
using WorldView.Infrastructure.IO;
using WorldView.Infrastructure.Persistence;
using WorldView.Infrastructure.Persistence.CoreDomain;
using WorldView.Presentation.Publication;
using WorldView.Presentation.Scene;
using Xunit;

namespace WorldView.Desktop.Tests.Presentation;

/// <summary>
/// I7: one populated real SQLite + file Asset Store map through the production Desktop
/// preparation factory, SCID/2 publication, captured frame and actual Skia pixels.
/// A second request is deliberately held across a real Domain mutation to prove stale
/// source candidates cannot replace the refreshed snapshot.
/// </summary>
public sealed class DesktopRealMapContentEndToEndTests
{
    private static readonly TimeSpan GateTimeout = TimeSpan.FromSeconds(15);

    private static readonly Lazy<Avalonia.Headless.HeadlessUnitTestSession> _headlessSession = new(
        () => Avalonia.Headless.HeadlessUnitTestSession.GetOrStartForAssembly(typeof(DesktopRealMapContentEndToEndTests).Assembly),
        System.Threading.LazyThreadSafetyMode.ExecutionAndPublication);

    [Fact]
    public async Task RealPopulatedMap_ProjectsPublishesRendersMutatesAndCloses()
    {
        var root = Path.Combine(Path.GetTempPath(), $"wv-i7-real-e2e-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);

        ProjectSession? session = null;
        ProjectWorkspaceViewModel? viewModel = null;
        MapWorkspaceSession? workspace = null;
        MapViewportBinding? binding = null;
        string? packageRoot = null;
        var releaseStale = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseMutation = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseRefresh = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task? pendingStaleRequest = null;
        Task? pendingMutation = null;

        try
        {
            var fileSystem = new FileSystem();
            var databaseFactory = new SqlitePackageDatabaseFactory();
            var bootstrapper = new ApplicationBootstrapper();
            var registry = new ProjectSessionRegistry();
            var createProject = new CreateProjectUseCase(
                fileSystem,
                databaseFactory,
                bootstrapper,
                new CoreDomainProjectCreationService(databaseFactory));

            var created = await createProject.ExecuteAsync(root, "I7 real content", "I7 real content");
            Assert.Equal(CreateProjectOutcome.Succeeded, created.Outcome);
            Assert.NotNull(created.Identity);
            packageRoot = created.PackageRootPath!;

            var openProject = new OpenProjectUseCase(
                fileSystem,
                databaseFactory,
                bootstrapper,
                new FileAssetStoreFactory(),
                registry,
                new CoreDomainProjectIdentityReader());
            var opened = await openProject.ExecuteAsync(packageRoot);
            Assert.Equal(OpenProjectOutcome.Succeeded, opened.Outcome);
            session = Assert.IsType<ProjectSession>(opened.Session);
            Assert.True(session.IsReady);
            var projectId = Assert.IsType<Guid>(session.ProjectId);

            var core = new SqliteCoreDomainDatabase(session.Database);
            var createdMap = MapService.CreateMap(core, projectId, "I7 populated map", nowUtcMs: 100);
            var mapId = createdMap.Map.MapId;

            // Profile Adoption requires a declared extent. Establish both through their
            // supported Domain services before authoring any geometry.
            var initial = MapInitialStateService.ReadActiveState(core, projectId, mapId);
            var extent = new MapExtent(-100m, -100m, 100m, 100m);
            MapInitialStateService.DeclareMapExtent(
                core, projectId, mapId,
                initial.Cursor.ActiveRevisionId, initial.Cursor.CursorVersion,
                extent, nowUtcMs: 110);
            var adoptedMap = MapSpatialReferenceService.AdoptDefinition(
                core,
                new MapSpatialReferenceAdoptionRequest
                {
                    ProjectId = projectId,
                    MapId = mapId,
                    SmallestMeaningfulFeatureSize = 1m,
                    NowUtcMs = 120,
                });
            var spatialReference = Assert.IsType<SpatialReferenceDefinitionRecord>(
                core.FindSpatialReferenceDefinition(projectId, adoptedMap.SpatialReferenceId!));
            var profileId = Assert.IsType<CoordinatePrecisionProfileRecord>(spatialReference.PrecisionProfile).ProfileId;

            var author = new AuthorFirstSliceGeometryUseCase(core, session.AssetStore);
            var poi = await author.ExecuteAsync(CreateAuthoringRequest(
                projectId, mapId, "point_of_interest", "location", "point",
                """{"canonical_name":"Spring","poi_category":"natural_feature"}""",
                EnvelopeBytes(spatialReference.SpatialReferenceId, profileId, "point",
                    new decimal[] { 40m, 40m })));
            var river = await author.ExecuteAsync(CreateAuthoringRequest(
                projectId, mapId, "river", "centerline", "line_string",
                """{"canonical_name":"River","river_class":"perennial"}""",
                EnvelopeBytes(spatialReference.SpatialReferenceId, profileId, "line_string",
                    new decimal[][] { new[] { -20m, 10m }, new[] { 0m, 10m }, new[] { 40m, 40m }, new[] { 100m, 40m } })));
            var landmass = await author.ExecuteAsync(CreateAuthoringRequest(
                projectId, mapId, "landmass", "extent", "polygon",
                """{"canonical_name":"Island","landform_class":"island"}""",
                EnvelopeBytes(spatialReference.SpatialReferenceId, profileId, "polygon",
                    new decimal[][][] { new[] {
                        new[] { -60m, -60m }, new[] { -20m, -60m },
                        new[] { -20m, -20m }, new[] { -60m, -20m },
                        new[] { -60m, -60m }
                    } })));

            Assert.NotEmpty(poi.AssetIds);
            Assert.NotEmpty(river.AssetIds);
            Assert.NotEmpty(landmass.AssetIds);

            var mapQuery = new CoreDomainMapQueryService(session.Database);
            var contextResolver = new CoreDomainWorkspaceContextResolver(session.Database);
            var mapCreation = new CoreDomainMapCreationService(session.Database);
            var createMap = new CreateMapUseCase(session, mapCreation);
            var productionFactory = DesktopContentScenePreparationFactory.Create(session);

            // Gate only the second preparation. It still executes the exact production plan
            // and reads the real FileAssetStore; the wrapper controls only test scheduling.
            var staleEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var stalePrepared = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var refreshEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var preparationCount = 0;
            ContentScenePreparationFactory gatedFactory = request =>
            {
                var plan = productionFactory(request);
                var call = Interlocked.Increment(ref preparationCount);
                if (call == 2)
                {
                    return new ContentScenePreparationPlan(
                        request.Context,
                        plan.MapInitialStateIdentity,
                        plan.SpatialReferenceIdentity,
                        async _ =>
                        {
                            staleEntered.TrySetResult();
                            await releaseStale.Task.WaitAsync(GateTimeout).ConfigureAwait(false);
                            var output = await plan.PrepareAsync(CancellationToken.None).ConfigureAwait(false);
                            stalePrepared.TrySetResult();
                            return output;
                        },
                        plan.DeclaredExtent, plan.LabelSourceFingerprint);
                }

                if (call == 3)
                {
                    return new ContentScenePreparationPlan(
                        request.Context,
                        plan.MapInitialStateIdentity,
                        plan.SpatialReferenceIdentity,
                        async cancellationToken =>
                        {
                            refreshEntered.TrySetResult();
                            await releaseRefresh.Task.WaitAsync(GateTimeout).ConfigureAwait(false);
                            return await plan.PrepareAsync(cancellationToken).ConfigureAwait(false);
                        },
                        plan.DeclaredExtent, plan.LabelSourceFingerprint);
                }

                return plan;
            };

            viewModel = new ProjectWorkspaceViewModel(
                session,
                mapQuery,
                contextResolver,
                createMap,
                uiDispatcher: InlineUiDispatcher.Instance,
                contentPreparationFactory: gatedFactory);

            var mapSummary = await mapQuery.GetMapAsync(projectId, mapId);
            Assert.NotNull(mapSummary);
            await viewModel.OpenMapAsync(mapSummary!);
            Assert.Equal(OpenLoadingState.Idle, viewModel.OpenLoadingState);
            workspace = Assert.Single(viewModel.Workspaces);
            binding = Assert.IsType<MapViewportBinding>(viewModel.GetViewportBinding(workspace));

            binding.OnViewportChanged(800, 600, 1);
            var initialFrame = binding.CaptureFrame();
            var initialSnapshot = Assert.IsType<SceneSnapshot>(initialFrame.Snapshot);
            Assert.Equal(2, initialSnapshot.ContentIdentity.IdentitySchemaVersion);
            Assert.Equal(3, initialSnapshot.SceneAssemblerVersion);
            Assert.Equal(landmass.RevisionId, initialSnapshot.MapInitialStateIdentity!.RevisionId);
            Assert.Equal(spatialReference.SpatialReferenceId, initialSnapshot.SpatialReferenceIdentity!.SpatialReferenceId);
            Assert.Equal(1, initialSnapshot.Diagnostics.PointItemCount);
            Assert.Equal(1, initialSnapshot.Diagnostics.LineItemCount);
            Assert.Equal(1, initialSnapshot.Diagnostics.PolygonItemCount);
            Assert.Contains(initialSnapshot.Layers.SelectMany(layer => layer.Items), item => item is ScenePointItem);
            Assert.Contains(initialSnapshot.Layers.SelectMany(layer => layer.Items), item => item is SceneLineItem);
            Assert.Contains(initialSnapshot.Layers.SelectMany(layer => layer.Items), item => item is ScenePolygonItem);
            Assert.Contains(initialSnapshot.Layers.SelectMany(layer => layer.Items).OfType<ScenePointItem>(),
                item => item.Position == new ScenePoint(40d, 40d));
            var initialContentItems = initialSnapshot.Layers
                .SelectMany(layer => layer.Items)
                .OfType<SceneContentItem>()
                .ToArray();
            Assert.Contains(initialContentItems, item =>
                item.Source.ObjectIdentityId == poi.ObjectIdentityId
                && item.Source.ObjectTypeKey == "point_of_interest");
            Assert.Contains(initialContentItems, item =>
                item.Source.ObjectIdentityId == river.ObjectIdentityId
                && item.Source.ObjectTypeKey == "river");
            Assert.Contains(initialContentItems, item =>
                item.Source.ObjectIdentityId == landmass.ObjectIdentityId
                && item.Source.ObjectTypeKey == "landmass");
            Assert.Same(initialSnapshot, binding.Runtime.Publisher.Current);
            Assert.Same(initialSnapshot, binding.CaptureFrame().Snapshot);

            // PRA-04: labels are sourced only from the living Object Definitions' canonical_name.
            Assert.Equal(3, initialSnapshot.Diagnostics.LabelSourceCount);
            Assert.Equal(3, initialSnapshot.Diagnostics.LabelCandidateCount);
            Assert.Equal(3, initialSnapshot.Labels.Sources.Count);
            Assert.Equal(3, initialSnapshot.Labels.Candidates.Count);
            Assert.Equal(WorldView.Presentation.Text.MapLabelContent.ComputeFingerprint(initialSnapshot.Labels.Sources),
                initialSnapshot.LabelSourceFingerprint);
            Assert.Contains(initialSnapshot.Labels.Candidates, c => c.SourceId == poi.ObjectIdentityId && c.Text == "Spring");
            Assert.Contains(initialSnapshot.Labels.Candidates, c => c.SourceId == river.ObjectIdentityId && c.Text == "River");
            Assert.Contains(initialSnapshot.Labels.Candidates, c => c.SourceId == landmass.ObjectIdentityId && c.Text == "Island");

            // Real CPU Skia rendering of the captured production snapshot. Probe the River
            // at two interior points away from the POI and assert the POI wins at an
            // interior crossing (not a shared line endpoint), avoiding antialiasing edges.
            // PRA-04 labels need Avalonia's FontManager, so the draw runs inside the shared
            // headless Avalonia session used by the UI tests.
            await _headlessSession.Value.Dispatch(() =>
            {
                using var surface = SKSurface.Create(new SKImageInfo(800, 600, SKColorType.Bgra8888, SKAlphaType.Premul));
                Assert.NotNull(surface);
                binding.Renderer.Draw(surface.Canvas, initialFrame);
                using var pixels = surface.PeekPixels()!;
                Assert.Equal(new SKColor(213, 222, 208, 255), pixels.GetPixelColor(ToPixelX(-40, initialFrame), ToPixelY(-40, initialFrame)));
                Assert.Equal(new SKColor(86, 140, 175, 255), pixels.GetPixelColor(ToPixelX(-10, initialFrame), ToPixelY(10, initialFrame)));
                AssertPixelColorNear(pixels, ToPixelX(70, initialFrame), ToPixelY(40, initialFrame), new SKColor(86, 140, 175, 255));
                Assert.Equal(new SKColor(231, 184, 91, 255), pixels.GetPixelColor(ToPixelX(40, initialFrame), ToPixelY(40, initialFrame)));

                // PRA-04: all three labels shaped, placed without collisions, and rasterized in the pinned fonts.
                var labelStats = binding.Renderer.LastLabelRenderStats;
                Assert.NotNull(labelStats);
                Assert.Equal(3, labelStats!.Value.CandidateCount);
                Assert.Equal(3, labelStats.Value.PlacedCount);
                Assert.Equal(0, labelStats.Value.ShapingFailureCount);
                Assert.Equal(0, labelStats.Value.RejectedNoPlacementCount);
                Assert.True(CountLabelInkPixels(pixels) > 0, "Expected rasterized label glyph pixels in the rendered frame.");
            }, CancellationToken.None);

            // Start a candidate from the old authoritative source and hold it before Asset I/O.
            var staleRequest = binding.RequestSceneAsync(workspace.Context);
            pendingStaleRequest = staleRequest;
            await staleEntered.Task.WaitAsync(GateTimeout);

            // The mutation barrier must keep the last-known-good complete snapshot visible
            // while the real Domain/Application mutation is still pending.
            var mutationEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var mutationTask = viewModel.ExecuteMapSourceMutationAsync(
                workspace,
                async cancellationToken =>
                {
                    mutationEntered.TrySetResult();
                    await releaseMutation.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
                    return await author.ExecuteAsync(CreateAuthoringRequest(
                        projectId, mapId, "point_of_interest", "location", "point",
                        """{"canonical_name":"Second spring","poi_category":"natural_feature"}""",
                        EnvelopeBytes(spatialReference.SpatialReferenceId, profileId, "point",
                            new decimal[] { 70m, 70m })),
                        cancellationToken).ConfigureAwait(false);
                });
            pendingMutation = mutationTask;
            await mutationEntered.Task.WaitAsync(GateTimeout);
            Assert.Same(initialSnapshot, binding.Runtime.Publisher.Current);
            releaseMutation.TrySetResult();

            // Once the authoritative mutation has completed and the new-source refresh is
            // preparing, the old complete snapshot must remain published until replacement.
            await refreshEntered.Task.WaitAsync(GateTimeout);
            Assert.Same(initialSnapshot, binding.Runtime.Publisher.Current);
            releaseRefresh.TrySetResult();

            var mutation = await mutationTask.WaitAsync(GateTimeout);
            Assert.Equal(PresentationRequestState.Published, mutation.RefreshRequest.Outcome.State);
            var refreshedSnapshot = Assert.IsType<SceneSnapshot>(binding.Runtime.Publisher.Current);
            Assert.NotSame(initialSnapshot, refreshedSnapshot);
            Assert.Equal(mutation.MutationResult.RevisionId, refreshedSnapshot.MapInitialStateIdentity!.RevisionId);
            Assert.NotEqual(initialSnapshot.MapInitialStateIdentity!.RevisionId, refreshedSnapshot.MapInitialStateIdentity!.RevisionId);
            Assert.Equal(2, refreshedSnapshot.Diagnostics.PointItemCount);
            Assert.Equal(1, refreshedSnapshot.Diagnostics.LineItemCount);
            Assert.Equal(1, refreshedSnapshot.Diagnostics.PolygonItemCount);
            var refreshedPointItems = refreshedSnapshot.Layers
                .SelectMany(layer => layer.Items)
                .OfType<ScenePointItem>()
                .ToArray();
            Assert.Contains(refreshedPointItems, item => item.Position == new ScenePoint(40d, 40d));
            Assert.Contains(refreshedPointItems, item => item.Position == new ScenePoint(70d, 70d));
            var refreshedContentItems = refreshedSnapshot.Layers
                .SelectMany(layer => layer.Items)
                .OfType<SceneContentItem>()
                .ToArray();
            Assert.Contains(refreshedContentItems, item =>
                item.Source.ObjectIdentityId == poi.ObjectIdentityId
                && item.Source.ObjectTypeKey == "point_of_interest");
            Assert.Contains(refreshedContentItems, item =>
                item.Source.ObjectIdentityId == mutation.MutationResult.ObjectIdentityId
                && item.Source.ObjectTypeKey == "point_of_interest");
            Assert.Contains(refreshedContentItems, item =>
                item.Source.ObjectIdentityId == river.ObjectIdentityId
                && item.Source.ObjectTypeKey == "river");
            Assert.Contains(refreshedContentItems, item =>
                item.Source.ObjectIdentityId == landmass.ObjectIdentityId
                && item.Source.ObjectTypeKey == "landmass");

            // PRA-04: the mutation adds "Second spring", which must become a fourth label source.
            Assert.Equal(4, refreshedSnapshot.Diagnostics.LabelSourceCount);
            Assert.Equal(4, refreshedSnapshot.Labels.Candidates.Count);
            Assert.Contains(refreshedSnapshot.Labels.Candidates, c => c.Text == "Second spring");
            Assert.NotEqual(initialSnapshot.LabelSourceFingerprint, refreshedSnapshot.LabelSourceFingerprint);

            // Release the fully prepared old-source candidate. It must not replace the new
            // SCID/2 publication, even though its real Asset reads complete successfully.
            releaseStale.TrySetResult();
            await stalePrepared.Task.WaitAsync(GateTimeout);
            var staleOutcome = await staleRequest.WaitAsync(GateTimeout);
            Assert.True(staleOutcome.Outcome.State is
                PresentationRequestState.Superseded or PresentationRequestState.RejectedStale);
            Assert.Same(refreshedSnapshot, binding.Runtime.Publisher.Current);

            await viewModel.CloseTabAsync(workspace);
            Assert.True(binding.IsClosed);
            Assert.True(binding.IsCloseSucceeded);
            Assert.Empty(session.Workspaces);
            await session.CloseAsync();
            Assert.Equal(ProjectSessionState.Closed, session.State);

            // Optional physical-GUI fixture export. The test's own temporary package is
            // still deleted below; the caller receives an independent copy after all handles
            // have closed. This keeps the normal CI path fully self-cleaning.
            var fixtureOutput = Environment.GetEnvironmentVariable("WV_I7_GUI_FIXTURE_OUT");
            if (!string.IsNullOrWhiteSpace(fixtureOutput))
            {
                var outputPath = NormalizeGuiFixtureOutputPath(fixtureOutput);
                var relativeOutput = Path.GetRelativePath(root, outputPath);
                var outputIsInsideTemporaryRoot = !Path.IsPathRooted(relativeOutput)
                    && (relativeOutput == "."
                        || (!relativeOutput.Equals("..", StringComparison.Ordinal)
                            && !relativeOutput.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                            && !relativeOutput.StartsWith($"..{Path.AltDirectorySeparatorChar}", StringComparison.Ordinal)));
                if (outputIsInsideTemporaryRoot)
                    throw new InvalidOperationException("WV_I7_GUI_FIXTURE_OUT must be outside the test's temporary root.");
                if (Directory.Exists(outputPath) || File.Exists(outputPath))
                    throw new IOException($"GUI fixture output already exists: {outputPath}");
                var outputParent = Path.GetDirectoryName(outputPath);
                if (!string.IsNullOrEmpty(outputParent))
                    Directory.CreateDirectory(outputParent);
                CopyDirectory(packageRoot!, outputPath);
                Console.WriteLine($"WP-40-B1 I7 GUI fixture created: {outputPath}");
            }

            // A successful delete proves SQLite and all Asset file handles have been released.
            Directory.Delete(packageRoot!, recursive: true);
            Assert.False(Directory.Exists(packageRoot));
            packageRoot = null;
        }
        finally
        {
            // Always release deterministic test gates before lifecycle cleanup. This keeps
            // an assertion/mutation failure from stranding a deliberately held preparation.
            releaseMutation.TrySetResult();
            releaseRefresh.TrySetResult();
            releaseStale.TrySetResult();
            // Drain any started mutation/request before closing their owning session.
            if (pendingMutation is not null)
            {
                try { await pendingMutation.WaitAsync(GateTimeout); } catch { /* preserve the primary failure */ }
            }
            if (pendingStaleRequest is not null)
            {
                try { await pendingStaleRequest.WaitAsync(GateTimeout); } catch { /* preserve the primary failure */ }
            }
            if (binding is not null && !binding.IsClosed)
            {
                try { await binding.RequestClose(); } catch { /* preserve the primary failure */ }
            }
            if (session is not null && session.State != ProjectSessionState.Closed)
            {
                try { await session.CloseAsync(); } catch { /* preserve the primary failure */ }
            }
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>
    /// A real mutation changes the authoritative revision, but a failing post-mutation
    /// content preparation must not replace, clear or partially overwrite the previously
    /// published SCID/2 snapshot. The fault is injected only in the preparation body of
    /// the production factory wrapper, after the synchronous source capture has run.
    /// </summary>
    [Fact]
    public async Task RefreshPreparationFailure_PreservesLastKnownGoodSnapshot_AfterRealSourceMutation()
    {
        const string injectedReason = "I7 injected refresh preparation failure";
        var root = Path.Combine(Path.GetTempPath(), $"wv-i7-refresh-failure-e2e-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);

        ProjectSession? session = null;
        ProjectWorkspaceViewModel? viewModel = null;
        MapWorkspaceSession? workspace = null;
        MapViewportBinding? binding = null;
        string? packageRoot = null;
        var refreshEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseRefresh = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task? pendingMutation = null;

        try
        {
            var fileSystem = new FileSystem();
            var databaseFactory = new SqlitePackageDatabaseFactory();
            var bootstrapper = new ApplicationBootstrapper();
            var registry = new ProjectSessionRegistry();
            var createProject = new CreateProjectUseCase(
                fileSystem,
                databaseFactory,
                bootstrapper,
                new CoreDomainProjectCreationService(databaseFactory));

            var created = await createProject.ExecuteAsync(root, "I7 refresh failure", "I7 refresh failure");
            Assert.Equal(CreateProjectOutcome.Succeeded, created.Outcome);
            Assert.NotNull(created.Identity);
            packageRoot = created.PackageRootPath!;

            var openProject = new OpenProjectUseCase(
                fileSystem,
                databaseFactory,
                bootstrapper,
                new FileAssetStoreFactory(),
                registry,
                new CoreDomainProjectIdentityReader());
            var opened = await openProject.ExecuteAsync(packageRoot);
            Assert.Equal(OpenProjectOutcome.Succeeded, opened.Outcome);
            session = Assert.IsType<ProjectSession>(opened.Session);
            Assert.True(session.IsReady);
            var projectId = Assert.IsType<Guid>(session.ProjectId);

            var core = new SqliteCoreDomainDatabase(session.Database);
            var createdMap = MapService.CreateMap(core, projectId, "I7 refresh failure map", nowUtcMs: 100);
            var mapId = createdMap.Map.MapId;

            var initial = MapInitialStateService.ReadActiveState(core, projectId, mapId);
            var extent = new MapExtent(-100m, -100m, 100m, 100m);
            MapInitialStateService.DeclareMapExtent(
                core, projectId, mapId,
                initial.Cursor.ActiveRevisionId, initial.Cursor.CursorVersion,
                extent, nowUtcMs: 110);
            var adoptedMap = MapSpatialReferenceService.AdoptDefinition(
                core,
                new MapSpatialReferenceAdoptionRequest
                {
                    ProjectId = projectId,
                    MapId = mapId,
                    SmallestMeaningfulFeatureSize = 1m,
                    NowUtcMs = 120,
                });
            var spatialReference = Assert.IsType<SpatialReferenceDefinitionRecord>(
                core.FindSpatialReferenceDefinition(projectId, adoptedMap.SpatialReferenceId!));
            var profileId = Assert.IsType<CoordinatePrecisionProfileRecord>(spatialReference.PrecisionProfile).ProfileId;

            var author = new AuthorFirstSliceGeometryUseCase(core, session.AssetStore);
            var poi = await author.ExecuteAsync(CreateAuthoringRequest(
                projectId, mapId, "point_of_interest", "location", "point",
                """{"canonical_name":"Spring","poi_category":"natural_feature"}""",
                EnvelopeBytes(spatialReference.SpatialReferenceId, profileId, "point",
                    new decimal[] { 40m, 40m })));
            var river = await author.ExecuteAsync(CreateAuthoringRequest(
                projectId, mapId, "river", "centerline", "line_string",
                """{"canonical_name":"River","river_class":"perennial"}""",
                EnvelopeBytes(spatialReference.SpatialReferenceId, profileId, "line_string",
                    new decimal[][] { new[] { -20m, 40m }, new[] { 100m, 40m } })));
            var landmass = await author.ExecuteAsync(CreateAuthoringRequest(
                projectId, mapId, "landmass", "extent", "polygon",
                """{"canonical_name":"Island","landform_class":"island"}""",
                EnvelopeBytes(spatialReference.SpatialReferenceId, profileId, "polygon",
                    new decimal[][][] { new[] {
                        new[] { -60m, -60m }, new[] { -20m, -60m },
                        new[] { -20m, -20m }, new[] { -60m, -20m },
                        new[] { -60m, -60m }
                    } })));
            Assert.NotEmpty(poi.AssetIds);
            Assert.NotEmpty(river.AssetIds);
            Assert.NotEmpty(landmass.AssetIds);

            var mapQuery = new CoreDomainMapQueryService(session.Database);
            var contextResolver = new CoreDomainWorkspaceContextResolver(session.Database);
            var mapCreation = new CoreDomainMapCreationService(session.Database);
            var createMap = new CreateMapUseCase(session, mapCreation);
            var productionFactory = DesktopContentScenePreparationFactory.Create(session);

            // The first preparation is the real published snapshot. The second is the
            // post-mutation refresh: keep the real synchronous source capture and SCID/2
            // activation, then fail deterministically before the production plan loads
            // any Asset or assembles a candidate.
            var preparationCount = 0;
            ContentScenePreparationFactory factory = request =>
            {
                var plan = productionFactory(request);
                if (Interlocked.Increment(ref preparationCount) != 2)
                    return plan;

                return new ContentScenePreparationPlan(
                    request.Context,
                    plan.MapInitialStateIdentity,
                    plan.SpatialReferenceIdentity,
                    async cancellationToken =>
                    {
                        refreshEntered.TrySetResult();
                        await releaseRefresh.Task.WaitAsync(GateTimeout).ConfigureAwait(false);
                        cancellationToken.ThrowIfCancellationRequested();
                        throw new InvalidOperationException(injectedReason);
                    },
                    plan.DeclaredExtent, plan.LabelSourceFingerprint);
            };

            viewModel = new ProjectWorkspaceViewModel(
                session,
                mapQuery,
                contextResolver,
                createMap,
                uiDispatcher: InlineUiDispatcher.Instance,
                contentPreparationFactory: factory);

            var mapSummary = await mapQuery.GetMapAsync(projectId, mapId);
            Assert.NotNull(mapSummary);
            await viewModel.OpenMapAsync(mapSummary!);
            Assert.Equal(OpenLoadingState.Idle, viewModel.OpenLoadingState);
            workspace = Assert.Single(viewModel.Workspaces);
            binding = Assert.IsType<MapViewportBinding>(viewModel.GetViewportBinding(workspace));
            binding.OnViewportChanged(800, 600, 1);

            var initialSnapshot = Assert.IsType<SceneSnapshot>(binding.CaptureFrame().Snapshot);
            Assert.Equal(PresentationRequestState.Published, binding.LastRequestOutcome?.State);
            Assert.Equal(2, initialSnapshot.ContentIdentity.IdentitySchemaVersion);
            Assert.Equal(3, initialSnapshot.SceneAssemblerVersion);
            Assert.Equal(landmass.RevisionId, initialSnapshot.MapInitialStateIdentity!.RevisionId);
            Assert.Equal(spatialReference.SpatialReferenceId, initialSnapshot.SpatialReferenceIdentity!.SpatialReferenceId);
            Assert.Equal(1, initialSnapshot.Diagnostics.PointItemCount);
            Assert.Equal(1, initialSnapshot.Diagnostics.LineItemCount);
            Assert.Equal(1, initialSnapshot.Diagnostics.PolygonItemCount);
            Assert.Same(initialSnapshot, binding.Runtime.Publisher.Current);

            var publisher = binding.Runtime.Publisher;
            var initialVersion = initialSnapshot.SnapshotVersion;
            var initialContentIdentity = initialSnapshot.ContentIdentity;
            var initialRevision = initialSnapshot.MapInitialStateIdentity!.RevisionId;
            var initialSpatialReferenceId = initialSnapshot.SpatialReferenceIdentity!.SpatialReferenceId;
            var initialGeometry = GeometrySignature(initialSnapshot);
            var initialPublishedCount = publisher.PublishedCount;
            var initialPublishedVersion = publisher.PublishedVersion;
            var initialVersionsAllocated = publisher.VersionsAllocated;
            var initialRejectedCount = publisher.RejectedPublicationCount;
            var initialContextSwitchClears = publisher.ContextSwitchClearCount;

            // A real authoritative mutation adds a second POI and advances the revision.
            var mutationTask = viewModel.ExecuteMapSourceMutationAsync(
                workspace,
                async cancellationToken => await author.ExecuteAsync(CreateAuthoringRequest(
                    projectId, mapId, "point_of_interest", "location", "point",
                    """{"canonical_name":"Unpublished spring","poi_category":"natural_feature"}""",
                    EnvelopeBytes(spatialReference.SpatialReferenceId, profileId, "point",
                        new decimal[] { 70m, 70m })),
                    cancellationToken).ConfigureAwait(false));
            pendingMutation = mutationTask;

            await refreshEntered.Task.WaitAsync(GateTimeout);
            var mutatedRevision = MapInitialStateService.ReadActiveState(core, projectId, mapId).Cursor.ActiveRevisionId;
            Assert.NotEqual(initialRevision, mutatedRevision);
            Assert.Same(initialSnapshot, publisher.Current);
            releaseRefresh.TrySetResult();

            var execution = await mutationTask.WaitAsync(GateTimeout);
            pendingMutation = null;
            Assert.Equal(mutatedRevision, execution.MutationResult.RevisionId);
            Assert.Equal(PresentationRequestState.Failed, execution.RefreshRequest.Outcome.State);
            Assert.Contains(injectedReason, execution.RefreshRequest.Outcome.Diagnostic);
            Assert.Equal(PresentationRequestState.Failed, binding.LastRequestOutcome?.State);
            Assert.Contains(injectedReason, binding.LastRequestOutcome!.Diagnostic);
            Assert.Equal(2, Volatile.Read(ref preparationCount));

            var preserved = Assert.IsType<SceneSnapshot>(publisher.Current);
            Assert.Same(initialSnapshot, preserved);
            Assert.Equal(initialVersion, preserved.SnapshotVersion);
            Assert.Equal(initialContentIdentity, preserved.ContentIdentity);
            Assert.Equal(initialRevision, preserved.MapInitialStateIdentity!.RevisionId);
            Assert.Equal(initialSpatialReferenceId, preserved.SpatialReferenceIdentity!.SpatialReferenceId);
            Assert.Equal(initialGeometry, GeometrySignature(preserved));
            Assert.Equal(1, preserved.Diagnostics.PointItemCount);
            Assert.DoesNotContain(
                preserved.Layers.SelectMany(layer => layer.Items).OfType<SceneContentItem>(),
                item => item.Source.ObjectIdentityId == execution.MutationResult.ObjectIdentityId);
            Assert.Same(initialSnapshot, binding.CaptureFrame().Snapshot);

            // No half-published candidate: the failed preparation never reached assembly,
            // candidate-version allocation, TryPublish or a semantic snapshot clear.
            Assert.Equal(initialPublishedCount, publisher.PublishedCount);
            Assert.Equal(initialPublishedVersion, publisher.PublishedVersion);
            Assert.Equal(initialVersionsAllocated, publisher.VersionsAllocated);
            Assert.Equal(initialRejectedCount, publisher.RejectedPublicationCount);
            Assert.Equal(initialContextSwitchClears, publisher.ContextSwitchClearCount);

            await viewModel.CloseTabAsync(workspace);
            Assert.True(binding.IsClosed);
            Assert.True(binding.IsCloseSucceeded);
            Assert.Empty(session.Workspaces);
            await session.CloseAsync();
            Assert.Equal(ProjectSessionState.Closed, session.State);

            // A successful delete proves SQLite and all Asset file handles were released.
            Directory.Delete(packageRoot!, recursive: true);
            Assert.False(Directory.Exists(packageRoot));
            packageRoot = null;
            Directory.Delete(root, recursive: true);
            Assert.False(Directory.Exists(root));
        }
        finally
        {
            releaseRefresh.TrySetResult();
            if (pendingMutation is not null)
            {
                try { await pendingMutation.WaitAsync(GateTimeout); } catch { /* preserve the primary failure */ }
            }
            if (binding is not null && !binding.IsClosed)
            {
                try { await binding.RequestClose(); } catch { /* preserve the primary failure */ }
            }
            if (session is not null && session.State != ProjectSessionState.Closed)
            {
                try { await session.CloseAsync(); } catch { /* preserve the primary failure */ }
            }
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }

    private static (
        string ItemId,
        SceneContentFingerprint Fingerprint,
        SceneBounds GeometryBounds,
        SceneBounds RenderBounds)[] GeometrySignature(SceneSnapshot snapshot)
        => snapshot.Layers
            .SelectMany(layer => layer.Items)
            .OfType<SceneContentItem>()
            .OrderBy(item => item.ItemId, StringComparer.Ordinal)
            .Select(item => (
                item.ItemId,
                item.ContentFingerprint,
                item.GeometryBounds,
                item.RenderBounds))
            .ToArray();

    /// <summary>
    /// The GUI fixture must be a directory whose name carries .wvproject; otherwise
    /// ProjectPackageValidator rejects it in the Desktop app before any content loads.
    /// </summary>
    internal static string NormalizeGuiFixtureOutputPath(string fixtureOutput)
    {
        var outputPath = Path.GetFullPath(fixtureOutput);
        return outputPath.EndsWith(ProjectPackageFormat.PackageSuffix, StringComparison.OrdinalIgnoreCase)
            ? outputPath
            : outputPath + ProjectPackageFormat.PackageSuffix;
    }

    [Theory]
    [InlineData("i7-real-content", "i7-real-content.wvproject")]
    [InlineData("i7-real-content.wvproject", "i7-real-content.wvproject")]
    [InlineData("I7-REAL-CONTENT.WVPROJECT", "I7-REAL-CONTENT.WVPROJECT")]
    public void GuiFixtureOutput_CarriesPackageSuffix(string requested, string expectedFileName)
    {
        var normalized = NormalizeGuiFixtureOutputPath(Path.Combine(Path.GetTempPath(), requested));
        Assert.Equal(expectedFileName, Path.GetFileName(normalized));
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var directory in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(source, directory);
            Directory.CreateDirectory(Path.Combine(destination, relative));
        }

        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(source, file);
            var target = Path.Combine(destination, relative);
            var targetDirectory = Path.GetDirectoryName(target);
            if (!string.IsNullOrEmpty(targetDirectory))
                Directory.CreateDirectory(targetDirectory);
            File.Copy(file, target);
        }
    }

    private static AuthorFirstSliceGeometryRequest CreateAuthoringRequest(
        Guid projectId,
        Guid mapId,
        string typeKey,
        string role,
        string family,
        string definitionPayload,
        byte[] envelopeBytes) => new()
    {
        ProjectId = projectId,
        MapId = mapId,
        Object = new FirstSliceGeometryAuthoringInput
        {
            TypeKey = typeKey,
            DefinitionPayloadJson = definitionPayload,
            Components = new[]
            {
                new FirstSliceGeometryComponentInput
                {
                    GeometryComponentId = GeometryRules.NewComponentId(),
                    GeometryRole = role,
                    GeometryFamily = family,
                    EnvelopeBytes = envelopeBytes,
                },
            },
        },
    };

    private static byte[] EnvelopeBytes(
        string spatialReferenceId,
        string profileId,
        string family,
        object body)
        => Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new
        {
            format_id = GeometryAssetEnvelope.FormatId,
            format_version = 1,
            spatial_reference_id = spatialReferenceId,
            axis_order = "XY",
            unit = "world-unit",
            coordinate_precision_profile_id = profileId,
            geometry_family = family,
            dimension = GeometryRules.SupportedDimension,
            body,
        }));

    private static int CountLabelInkPixels(SKPixmap pixels)
    {
        // Label ink color is SKColor(0x26, 0x2F, 0x36); antialiasing blends it toward the
        // map background, so count fully opaque dark pixels that no geometry color produces.
        var count = 0;
        for (var y = 0; y < pixels.Height; y++)
        {
            for (var x = 0; x < pixels.Width; x++)
            {
                var actual = pixels.GetPixelColor(x, y);
                if (actual.Alpha == 255 && actual.Red < 80 && actual.Green < 90 && actual.Blue < 100)
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static void AssertPixelColorNear(SKPixmap pixels, int centerX, int centerY, SKColor expected)
    {
        const int radius = 3;
        const int channelTolerance = 24;
        for (var y = Math.Max(0, centerY - radius); y <= Math.Min(pixels.Height - 1, centerY + radius); y++)
        {
            for (var x = Math.Max(0, centerX - radius); x <= Math.Min(pixels.Width - 1, centerX + radius); x++)
            {
                var actual = pixels.GetPixelColor(x, y);
                if (Math.Abs(actual.Red - expected.Red) <= channelTolerance
                    && Math.Abs(actual.Green - expected.Green) <= channelTolerance
                    && Math.Abs(actual.Blue - expected.Blue) <= channelTolerance
                    && Math.Abs(actual.Alpha - expected.Alpha) <= channelTolerance)
                {
                    return;
                }
            }
        }

        Assert.True(false, $"Expected pixel near ({centerX},{centerY}) to match {expected} within {channelTolerance} per channel.");
    }

    private static int ToPixelX(decimal worldX, ViewportFrameInput frame)
        => (int)Math.Round(frame.Width / 2 + ((double)worldX - frame.CameraX) * frame.Zoom);

    private static int ToPixelY(decimal worldY, ViewportFrameInput frame)
        => (int)Math.Round(frame.Height / 2 + ((double)worldY - frame.CameraY) * frame.Zoom);
}
