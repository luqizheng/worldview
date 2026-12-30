using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using WorldView.Application.Abstractions;
using WorldView.Application.Bootstrap;
using WorldView.Application.Packaging;
using WorldView.Application.Sessions;
using WorldView.Application.UseCases;
using WorldView.Desktop.Rendering;
using WorldView.Desktop.Ui;
using WorldView.Desktop.ViewModels;
using WorldView.Domain.Geometry;
using WorldView.Domain.Maps;
using WorldView.Domain.Objects;
using WorldView.Domain.Persistence;
using WorldView.Domain.Projects;
using WorldView.Infrastructure.Assets;
using WorldView.Infrastructure.IO;
using WorldView.Infrastructure.Persistence;
using WorldView.Infrastructure.Persistence.CoreDomain;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Scene.HitTesting;
using Xunit;

namespace WorldView.Desktop.Tests.Presentation;

/// <summary>
/// Minimal manual Map Editor vertical slice: formal Application use case persistence,
/// Undo/Redo, package reopen, and the Desktop ViewModel refresh/selection loop.
/// </summary>
public sealed class MapEditingEndToEndTests
{
    [Fact]
    public async Task ApplicationWorkflow_CreatesMovesDeletesUndoesRedoesAndSurvivesReopen()
    {
        var root = Path.Combine(Path.GetTempPath(), $"wv-map-editing-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        ProjectSession? session = null;
        ProjectSession? reopened = null;
        string? packageRoot = null;

        try
        {
            (session, packageRoot) = await CreateAndOpenProjectAsync(root);
            var projectId = Assert.IsType<Guid>(session.ProjectId);
            var core = new SqliteCoreDomainDatabase(session.Database);
            var mapId = MapService.CreateMap(core, projectId, "Editing map", nowUtcMs: 100).Map.MapId;
            var editor = new MapEditingUseCase(core, session.AssetStore);

            var readiness = editor.ReadReadiness(projectId, mapId);
            Assert.False(readiness.IsReady);
            Assert.True(readiness.HasDeclaredExtent == false);
            Assert.True(readiness.HasPrecisionProfile == false);

            readiness = await editor.InitializeForAuthoringAsync(projectId, mapId);
            Assert.True(readiness.IsReady);
            Assert.Equal(MapEditingUseCase.DefaultExtent, readiness.Extent);
            Assert.True(readiness.CanUndo); // extent declaration is a formal revision
            Assert.False(readiness.CanRedo);

            var created = await editor.CreatePointAsync(projectId, mapId, 12.5m, -7.5m);
            var initialInfo = Assert.IsType<MapObjectEditInfo>(
                editor.ReadObjectInfo(projectId, mapId, created.ObjectIdentityId));
            Assert.Equal("Point 1", initialInfo.CanonicalName);
            Assert.True(initialInfo.IsPoint);

            var renamed = await editor.RenameObjectAsync(projectId, mapId, created.ObjectIdentityId, "  Spring  ");
            Assert.Equal("Spring", renamed.CanonicalName);
            Assert.Equal("Spring", editor.ReadObjectInfo(projectId, mapId, created.ObjectIdentityId)?.CanonicalName);
            var renamedDefinition = Assert.IsType<WorldView.Domain.Objects.ObjectDefinitionRecord>(
                core.ReadObjectDefinition(projectId, created.ObjectIdentityId));
            Assert.Contains("natural_feature", renamedDefinition.DefinitionPayloadJson);
            await Assert.ThrowsAsync<CoreDomainConflictException>(
                () => editor.RenameObjectAsync(projectId, mapId, created.ObjectIdentityId, "   "));

            var stateAfterCreate = MapInitialStateService.ReadActiveState(core, projectId, mapId);
            var createdMember = Assert.Single(stateAfterCreate.Snapshot.Members);
            var createdManifest = Assert.Single(
                GeometryComponentManifestReader.Read(createdMember.MembershipPayloadJson));
            Assert.Equal((12.5m, -7.5m), await ReadPointCoordinatesAsync(session, createdManifest.ContentHash));

            // The blank-map initializer must not overwrite a map that already has content.
            await Assert.ThrowsAsync<CoreDomainConflictException>(
                () => editor.InitializeForAuthoringAsync(projectId, mapId));

            await editor.MovePointAsync(projectId, mapId, created.ObjectIdentityId, 30m, 40m);
            var stateAfterMove = MapInitialStateService.ReadActiveState(core, projectId, mapId);
            var movedMember = Assert.Single(stateAfterMove.Snapshot.Members);
            var movedManifest = Assert.Single(
                GeometryComponentManifestReader.Read(movedMember.MembershipPayloadJson));
            Assert.Equal(createdManifest.GeometryComponentId, movedManifest.GeometryComponentId);
            Assert.NotEqual(createdManifest.AssetId, movedManifest.AssetId);
            Assert.NotEqual(createdManifest.ContentHash, movedManifest.ContentHash);
            Assert.Equal((30m, 40m), await ReadPointCoordinatesAsync(session, movedManifest.ContentHash));

            await Assert.ThrowsAsync<CoreDomainConflictException>(
                () => editor.MovePointAsync(projectId, mapId, created.ObjectIdentityId, 5000m, 0m));
            var stateAfterRejectedMove = MapInitialStateService.ReadActiveState(core, projectId, mapId);
            var unchangedManifest = Assert.Single(GeometryComponentManifestReader.Read(
                Assert.Single(stateAfterRejectedMove.Snapshot.Members).MembershipPayloadJson));
            Assert.Equal(movedManifest.ContentHash, unchangedManifest.ContentHash);

            await editor.DeleteObjectAsync(projectId, mapId, created.ObjectIdentityId);
            Assert.Empty(MapInitialStateService.ReadActiveState(core, projectId, mapId).Snapshot.Members);
            Assert.Null(editor.ReadObjectInfo(projectId, mapId, created.ObjectIdentityId));

            await editor.UndoAsync(projectId, mapId);
            var undoDelete = MapInitialStateService.ReadActiveState(core, projectId, mapId);
            Assert.Single(undoDelete.Snapshot.Members);
            Assert.Equal((30m, 40m), await ReadPointCoordinatesAsync(session, movedManifest.ContentHash));

            await editor.UndoAsync(projectId, mapId);
            var undoMove = MapInitialStateService.ReadActiveState(core, projectId, mapId);
            var undoneManifest = Assert.Single(GeometryComponentManifestReader.Read(
                Assert.Single(undoMove.Snapshot.Members).MembershipPayloadJson));
            Assert.Equal((12.5m, -7.5m), await ReadPointCoordinatesAsync(session, undoneManifest.ContentHash));

            await editor.RedoAsync(projectId, mapId);
            var redoMove = MapInitialStateService.ReadActiveState(core, projectId, mapId);
            var redoneManifest = Assert.Single(GeometryComponentManifestReader.Read(
                Assert.Single(redoMove.Snapshot.Members).MembershipPayloadJson));
            Assert.Equal((30m, 40m), await ReadPointCoordinatesAsync(session, redoneManifest.ContentHash));

            await editor.RedoAsync(projectId, mapId);
            Assert.Empty(MapInitialStateService.ReadActiveState(core, projectId, mapId).Snapshot.Members);

            await editor.UndoAsync(projectId, mapId);
            var persistedRevision = MapInitialStateService.ReadActiveState(core, projectId, mapId).Cursor.ActiveRevisionId;

            await session.CloseAsync();
            Assert.Equal(ProjectSessionState.Closed, session.State);
            session = null;

            (reopened, _) = await OpenProjectAsync(root, packageRoot!);
            var reopenedCore = new SqliteCoreDomainDatabase(reopened.Database);
            var reopenedState = MapInitialStateService.ReadActiveState(reopenedCore, projectId, mapId);
            Assert.Equal(persistedRevision, reopenedState.Cursor.ActiveRevisionId);
            var reopenedManifest = Assert.Single(GeometryComponentManifestReader.Read(
                Assert.Single(reopenedState.Snapshot.Members).MembershipPayloadJson));
            Assert.Equal((30m, 40m), await ReadPointCoordinatesAsync(reopened, reopenedManifest.ContentHash));
            var reopenedEditor = new MapEditingUseCase(reopenedCore, reopened.AssetStore);
            Assert.Equal(
                "Spring",
                reopenedEditor.ReadObjectInfo(projectId, mapId, created.ObjectIdentityId)?.CanonicalName);
        }
        finally
        {
            if (session is not null && session.State != ProjectSessionState.Closed)
            {
                try { await session.CloseAsync(); } catch { /* preserve the primary failure */ }
            }

            if (reopened is not null && reopened.State != ProjectSessionState.Closed)
            {
                try { await reopened.CloseAsync(); } catch { /* preserve the primary failure */ }
            }

            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public async Task DesktopViewModel_RefreshesSelectionSnapshotThroughCreateMoveDeleteUndoRedo()
    {
        var root = Path.Combine(Path.GetTempPath(), $"wv-map-editing-vm-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        ProjectSession? session = null;
        ProjectWorkspaceViewModel? viewModel = null;
        MapWorkspaceSession? workspace = null;
        MapViewportBinding? binding = null;

        try
        {
            (session, _) = await CreateAndOpenProjectAsync(root);
            var projectId = Assert.IsType<Guid>(session.ProjectId);
            var core = new SqliteCoreDomainDatabase(session.Database);
            var mapId = MapService.CreateMap(core, projectId, "VM editing map", nowUtcMs: 100).Map.MapId;

            var mapQuery = new CoreDomainMapQueryService(session.Database);
            var contextResolver = new CoreDomainWorkspaceContextResolver(session.Database);
            var mapCreation = new CoreDomainMapCreationService(session.Database);
            var createMap = new CreateMapUseCase(session, mapCreation);
            viewModel = new ProjectWorkspaceViewModel(
                session,
                mapQuery,
                contextResolver,
                createMap,
                uiDispatcher: InlineUiDispatcher.Instance,
                contentPreparationFactory: DesktopContentScenePreparationFactory.Create(session));

            var summary = await mapQuery.GetMapAsync(projectId, mapId);
            Assert.NotNull(summary);
            await viewModel.OpenMapAsync(summary!);
            workspace = Assert.Single(viewModel.Workspaces);
            binding = Assert.IsType<MapViewportBinding>(viewModel.GetViewportBinding(workspace));
            binding.OnViewportChanged(800, 600, 1);

            Assert.False(viewModel.IsEditingReady);
            Assert.True(viewModel.IsEditingSetupRequired);
            Assert.True(viewModel.CanInitializeEditing);
            Assert.False(viewModel.HasSelectedObject);

            await viewModel.InitializeMapEditingAsync();
            Assert.True(viewModel.IsEditingReady);
            Assert.False(viewModel.IsEditingSetupRequired);
            Assert.False(viewModel.CanInitializeEditing);

            await viewModel.CreatePointAtAsync(new ScenePoint(10d, 20d));
            Assert.True(viewModel.HasSelectedObject);
            Assert.True(viewModel.IsSelectedPoint);
            Assert.Equal("Point 1", viewModel.SelectedObjectName);
            Assert.NotNull(viewModel.SelectedObjectId);
            Assert.Contains("Point 1", viewModel.WorkspaceStatusText);
            var createdSnapshot = binding.CaptureFrame().Snapshot;
            Assert.NotNull(createdSnapshot);
            var createdPoint = Assert.Single(
                createdSnapshot!.Layers.SelectMany(layer => layer.Items).OfType<ScenePointItem>());
            Assert.Equal(new ScenePoint(10d, 20d), createdPoint.Position);

            var screenPoint = new ViewportTransform(binding.Camera, 800, 600)
                .WorldToScreen(new ScenePoint(10d, 20d));
            var hit = ViewportHitTest.Query(
                binding, index: null, new ViewportLogicalPixel(screenPoint.X, screenPoint.Y));
            Assert.Equal(SceneHitTestStatus.Candidates, hit.Status);
            Assert.Contains(hit.Candidates, candidate => candidate.ObjectIdentityId == createdPoint.Source.ObjectIdentityId);

            var objectId = viewModel.SelectedObjectId!.Value;
            Assert.True(viewModel.CanSaveObjectName);
            Assert.Equal("Point 1", viewModel.EditableObjectName);

            await viewModel.SaveSelectedObjectNameAsync("   ");
            Assert.Equal("对象名称不能为空。", viewModel.WorkspaceStatusText);
            Assert.Equal("Point 1", viewModel.EditableObjectName);

            await viewModel.SaveSelectedObjectNameAsync("  Spring  ");
            Assert.Equal("Spring", viewModel.SelectedObjectName);
            Assert.Equal("Spring", viewModel.EditableObjectName);
            Assert.Contains("已重命名", viewModel.WorkspaceStatusText);
            var renamedSnapshot = Assert.IsType<SceneSnapshot>(binding.CaptureFrame().Snapshot);
            var renamedPoint = Assert.Single(
                renamedSnapshot.Layers.SelectMany(layer => layer.Items).OfType<ScenePointItem>());
            Assert.Equal(new ScenePoint(10d, 20d), renamedPoint.Position);
            Assert.Contains(renamedSnapshot.Labels.Candidates, c => c.SourceId == objectId && c.Text == "Spring");

            await viewModel.MoveSelectedPointAsync(objectId, new ScenePoint(25d, 30d));
            var movedSnapshot = Assert.IsType<SceneSnapshot>(binding.CaptureFrame().Snapshot);
            var movedPoint = Assert.Single(
                movedSnapshot.Layers.SelectMany(layer => layer.Items).OfType<ScenePointItem>());
            Assert.Equal(new ScenePoint(25d, 30d), movedPoint.Position);
            Assert.Contains("已移动", viewModel.WorkspaceStatusText);

            viewModel.SelectObject(objectId);
            Assert.True(viewModel.HasSelectedObject);
            Assert.Contains("25", viewModel.SelectedObjectCoordinatesText);

            await viewModel.DeleteSelectedObjectAsync();
            Assert.False(viewModel.HasSelectedObject);
            Assert.Null(viewModel.SelectedObjectId);
            var deletedSnapshot = Assert.IsType<SceneSnapshot>(binding.CaptureFrame().Snapshot);
            Assert.Empty(deletedSnapshot.Layers.SelectMany(layer => layer.Items).OfType<ScenePointItem>());

            await viewModel.UndoMapEditAsync();
            var undoSnapshot = Assert.IsType<SceneSnapshot>(binding.CaptureFrame().Snapshot);
            var restored = Assert.Single(
                undoSnapshot.Layers.SelectMany(layer => layer.Items).OfType<ScenePointItem>());
            Assert.Equal(new ScenePoint(25d, 30d), restored.Position);

            await viewModel.RedoMapEditAsync();
            var redoSnapshot = Assert.IsType<SceneSnapshot>(binding.CaptureFrame().Snapshot);
            Assert.Empty(redoSnapshot.Layers.SelectMany(layer => layer.Items).OfType<ScenePointItem>());

            await viewModel.CloseProjectLifetimeAsync();
            viewModel = null;
            session = null;
        }
        finally
        {
            if (binding is not null && !binding.IsClosed)
            {
                try { await binding.RequestClose(); } catch { /* preserve the primary failure */ }
            }

            if (session is not null && session.State != ProjectSessionState.Closed)
            {
                try { await session.CloseAsync(); } catch { /* preserve the primary failure */ }
            }

            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    private static async Task<(ProjectSession Session, string PackageRoot)> CreateAndOpenProjectAsync(string root)
    {
        var fileSystem = new FileSystem();
        var databaseFactory = new SqlitePackageDatabaseFactory();
        var bootstrapper = new ApplicationBootstrapper();
        var createProject = new CreateProjectUseCase(
            fileSystem,
            databaseFactory,
            bootstrapper,
            new CoreDomainProjectCreationService(databaseFactory));
        var created = await createProject.ExecuteAsync(root, "Map editing", "Map editing");
        Assert.Equal(CreateProjectOutcome.Succeeded, created.Outcome);
        var opened = await OpenProjectAsync(root, created.PackageRootPath!);
        return (opened.Session, created.PackageRootPath!);
    }

    private static async Task<(ProjectSession Session, string PackageRoot)> OpenProjectAsync(string root, string packageRoot)
    {
        var openProject = new OpenProjectUseCase(
            new FileSystem(),
            new SqlitePackageDatabaseFactory(),
            new ApplicationBootstrapper(),
            new FileAssetStoreFactory(),
            new ProjectSessionRegistry(),
            new CoreDomainProjectIdentityReader());
        var opened = await openProject.ExecuteAsync(packageRoot);
        Assert.Equal(OpenProjectOutcome.Succeeded, opened.Outcome);
        var session = Assert.IsType<ProjectSession>(opened.Session);
        Assert.True(session.IsReady);
        return (session, packageRoot);
    }

    private static async Task<(decimal X, decimal Y)> ReadPointCoordinatesAsync(ProjectSession session, string contentHash)
    {
        await using var stream = await session.AssetStore.OpenReadAsync(contentHash, CancellationToken.None);
        Assert.NotNull(stream);
        using var document = await JsonDocument.ParseAsync(stream!);
        var body = document.RootElement.GetProperty("body");
        Assert.Equal(JsonValueKind.Array, body.ValueKind);
        return (body[0].GetDecimal(), body[1].GetDecimal());
    }
}