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
            Assert.False(readiness.CanUndo); // initialization is an un-undoable editing baseline
            Assert.False(readiness.CanRedo);
            await Assert.ThrowsAsync<CoreDomainConflictException>(
                () => editor.UndoAsync(projectId, mapId));

            var created = await editor.CreatePointAsync(projectId, mapId, 12.5m, -7.5m);
            Assert.True(editor.ReadReadiness(projectId, mapId).CanUndo);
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
    public async Task ApplicationWorkflow_CreatesLineAndLandmass_AndKeepsInitializationAsBaseline()
    {
        var root = Path.Combine(Path.GetTempPath(), $"wv-map-geometry-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        ProjectSession? session = null;

        try
        {
            (session, _) = await CreateAndOpenProjectAsync(root);
            var projectId = Assert.IsType<Guid>(session.ProjectId);
            var core = new SqliteCoreDomainDatabase(session.Database);
            var mapId = MapService.CreateMap(core, projectId, "Geometry map", nowUtcMs: 100).Map.MapId;
            var editor = new MapEditingUseCase(core, session.AssetStore);

            var readiness = await editor.InitializeForAuthoringAsync(projectId, mapId);
            Assert.False(readiness.CanUndo);
            await Assert.ThrowsAsync<CoreDomainConflictException>(
                () => editor.UndoAsync(projectId, mapId));

            var line = await editor.CreateLineAsync(
                projectId,
                mapId,
                new[]
                {
                    new MapCoordinate(0m, 0m),
                    new MapCoordinate(10m, 0m),
                    new MapCoordinate(10m, 5m),
                });
            var lineInfo = Assert.IsType<MapObjectEditInfo>(
                editor.ReadObjectInfo(projectId, mapId, line.ObjectIdentityId));
            Assert.Equal("River 1", lineInfo.CanonicalName);
            Assert.Equal(MapEditingUseCase.RiverTypeKey, lineInfo.TypeKey);
            Assert.False(lineInfo.IsPoint);

            var landmass = await editor.CreateLandmassAsync(
                projectId,
                mapId,
                new[]
                {
                    new MapCoordinate(20m, 20m),
                    new MapCoordinate(30m, 20m),
                    new MapCoordinate(25m, 30m),
                });
            var landmassInfo = Assert.IsType<MapObjectEditInfo>(
                editor.ReadObjectInfo(projectId, mapId, landmass.ObjectIdentityId));
            Assert.Equal("Island 1", landmassInfo.CanonicalName);
            Assert.Equal(MapEditingUseCase.LandmassTypeKey, landmassInfo.TypeKey);
            Assert.False(landmassInfo.IsPoint);

            await Assert.ThrowsAsync<CoreDomainConflictException>(
                () => editor.CreateLineAsync(projectId, mapId, new[] { new MapCoordinate(1m, 1m) }));
            await Assert.ThrowsAsync<CoreDomainConflictException>(
                () => editor.CreateLineAsync(
                    projectId,
                    mapId,
                    new[] { new MapCoordinate(1m, 1m), new MapCoordinate(1m, 1m) }));
            await Assert.ThrowsAsync<CoreDomainConflictException>(
                () => editor.CreateLandmassAsync(
                    projectId,
                    mapId,
                    new[] { new MapCoordinate(1m, 1m), new MapCoordinate(5m, 5m) }));
            await Assert.ThrowsAsync<CoreDomainConflictException>(
                () => editor.CreateLineAsync(
                    projectId,
                    mapId,
                    new[] { new MapCoordinate(0m, 0m), new MapCoordinate(2001m, 0m) }));

            var state = MapInitialStateService.ReadActiveState(core, projectId, mapId);
            Assert.Equal(2, state.Snapshot.Members.Count);

            var lineMember = state.Snapshot.Members.Single(m => m.ObjectIdentityId == line.ObjectIdentityId);
            var lineManifest = Assert.Single(GeometryComponentManifestReader.Read(lineMember.MembershipPayloadJson));
            var lineBody = await ReadEnvelopeBodyAsync(session, lineManifest.ContentHash);
            Assert.Equal(3, lineBody.GetArrayLength());
            Assert.Equal((0m, 0m), (lineBody[0][0].GetDecimal(), lineBody[0][1].GetDecimal()));
            Assert.Equal((10m, 0m), (lineBody[1][0].GetDecimal(), lineBody[1][1].GetDecimal()));
            Assert.Equal((10m, 5m), (lineBody[2][0].GetDecimal(), lineBody[2][1].GetDecimal()));

            var landmassMember = state.Snapshot.Members.Single(m => m.ObjectIdentityId == landmass.ObjectIdentityId);
            var landmassManifest = Assert.Single(GeometryComponentManifestReader.Read(landmassMember.MembershipPayloadJson));
            var landmassBody = await ReadEnvelopeBodyAsync(session, landmassManifest.ContentHash);
            var ring = landmassBody[0];
            Assert.Equal(4, ring.GetArrayLength());
            Assert.Equal((20m, 20m), (ring[0][0].GetDecimal(), ring[0][1].GetDecimal()));
            Assert.Equal((30m, 20m), (ring[1][0].GetDecimal(), ring[1][1].GetDecimal()));
            Assert.Equal((25m, 30m), (ring[2][0].GetDecimal(), ring[2][1].GetDecimal()));
            Assert.Equal((20m, 20m), (ring[3][0].GetDecimal(), ring[3][1].GetDecimal()));

            await editor.DeleteObjectAsync(projectId, mapId, line.ObjectIdentityId);
            Assert.Single(MapInitialStateService.ReadActiveState(core, projectId, mapId).Snapshot.Members);
            await editor.UndoAsync(projectId, mapId);
            Assert.Equal(2, MapInitialStateService.ReadActiveState(core, projectId, mapId).Snapshot.Members.Count);
            await editor.UndoAsync(projectId, mapId);
            Assert.Single(MapInitialStateService.ReadActiveState(core, projectId, mapId).Snapshot.Members);
            await editor.UndoAsync(projectId, mapId);
            Assert.Empty(MapInitialStateService.ReadActiveState(core, projectId, mapId).Snapshot.Members);
            Assert.False(editor.ReadReadiness(projectId, mapId).CanUndo);
            await Assert.ThrowsAsync<CoreDomainConflictException>(
                () => editor.UndoAsync(projectId, mapId));
            await editor.RedoAsync(projectId, mapId);
            Assert.Single(MapInitialStateService.ReadActiveState(core, projectId, mapId).Snapshot.Members);
        }
        finally
        {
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

    [Fact]
    public async Task ApplicationWorkflow_TranslatesLineAndLandmass_AndRejectsOutOfExtent()
    {
        var root = Path.Combine(Path.GetTempPath(), $"wv-map-translate-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        ProjectSession? session = null;

        try
        {
            (session, _) = await CreateAndOpenProjectAsync(root);
            var projectId = Assert.IsType<Guid>(session.ProjectId);
            var core = new SqliteCoreDomainDatabase(session.Database);
            var mapId = MapService.CreateMap(core, projectId, "Translate map", nowUtcMs: 100).Map.MapId;
            var editor = new MapEditingUseCase(core, session.AssetStore);
            await editor.InitializeForAuthoringAsync(projectId, mapId);

            var line = await editor.CreateLineAsync(
                projectId,
                mapId,
                new[]
                {
                    new MapCoordinate(0m, 0m),
                    new MapCoordinate(10m, 0m),
                    new MapCoordinate(10m, 5m),
                });
            var landmass = await editor.CreateLandmassAsync(
                projectId,
                mapId,
                new[]
                {
                    new MapCoordinate(20m, 20m),
                    new MapCoordinate(30m, 20m),
                    new MapCoordinate(25m, 30m),
                });

            Assert.True(await editor.TranslateGeometryAsync(projectId, mapId, line.ObjectIdentityId, 5m, -2m));
            var state = MapInitialStateService.ReadActiveState(core, projectId, mapId);
            var lineManifest = Assert.Single(GeometryComponentManifestReader.Read(
                state.Snapshot.Members.Single(m => m.ObjectIdentityId == line.ObjectIdentityId).MembershipPayloadJson));
            var lineBody = await ReadEnvelopeBodyAsync(session, lineManifest.ContentHash);
            Assert.Equal((5m, -2m), (lineBody[0][0].GetDecimal(), lineBody[0][1].GetDecimal()));
            Assert.Equal((15m, -2m), (lineBody[1][0].GetDecimal(), lineBody[1][1].GetDecimal()));
            Assert.Equal((15m, 3m), (lineBody[2][0].GetDecimal(), lineBody[2][1].GetDecimal()));

            Assert.True(await editor.TranslateGeometryAsync(projectId, mapId, landmass.ObjectIdentityId, -5m, 10m));
            state = MapInitialStateService.ReadActiveState(core, projectId, mapId);
            var landmassManifest = Assert.Single(GeometryComponentManifestReader.Read(
                state.Snapshot.Members.Single(m => m.ObjectIdentityId == landmass.ObjectIdentityId).MembershipPayloadJson));
            var landmassBody = await ReadEnvelopeBodyAsync(session, landmassManifest.ContentHash);
            var ring = landmassBody[0];
            Assert.Equal(4, ring.GetArrayLength());
            Assert.Equal((15m, 30m), (ring[0][0].GetDecimal(), ring[0][1].GetDecimal()));
            Assert.Equal((25m, 30m), (ring[1][0].GetDecimal(), ring[1][1].GetDecimal()));
            Assert.Equal((20m, 40m), (ring[2][0].GetDecimal(), ring[2][1].GetDecimal()));
            Assert.Equal((15m, 30m), (ring[3][0].GetDecimal(), ring[3][1].GetDecimal()));

            var cursorBeforeNoOp = state.Cursor.CursorVersion;
            Assert.False(await editor.TranslateGeometryAsync(projectId, mapId, line.ObjectIdentityId, 0m, 0m));
            Assert.Equal(
                cursorBeforeNoOp,
                MapInitialStateService.ReadActiveState(core, projectId, mapId).Cursor.CursorVersion);

            await Assert.ThrowsAsync<CoreDomainConflictException>(
                () => editor.TranslateGeometryAsync(projectId, mapId, line.ObjectIdentityId, 2000m, 0m));
            Assert.Equal(
                cursorBeforeNoOp,
                MapInitialStateService.ReadActiveState(core, projectId, mapId).Cursor.CursorVersion);

            await editor.UndoAsync(projectId, mapId);
            state = MapInitialStateService.ReadActiveState(core, projectId, mapId);
            var undoneManifest = Assert.Single(GeometryComponentManifestReader.Read(
                state.Snapshot.Members.Single(m => m.ObjectIdentityId == landmass.ObjectIdentityId).MembershipPayloadJson));
            var undoneRing = (await ReadEnvelopeBodyAsync(session, undoneManifest.ContentHash))[0];
            Assert.Equal((20m, 20m), (undoneRing[0][0].GetDecimal(), undoneRing[0][1].GetDecimal()));

            await editor.RedoAsync(projectId, mapId);
            state = MapInitialStateService.ReadActiveState(core, projectId, mapId);
            var redoneManifest = Assert.Single(GeometryComponentManifestReader.Read(
                state.Snapshot.Members.Single(m => m.ObjectIdentityId == landmass.ObjectIdentityId).MembershipPayloadJson));
            var redoneRing = (await ReadEnvelopeBodyAsync(session, redoneManifest.ContentHash))[0];
            Assert.Equal((15m, 30m), (redoneRing[0][0].GetDecimal(), redoneRing[0][1].GetDecimal()));
        }
        finally
        {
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

    [Fact]
    public async Task ApplicationWorkflow_UpdatesGeometryVertices_WithNormalizationAndUndo()
    {
        var root = Path.Combine(Path.GetTempPath(), $"wv-map-vertices-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        ProjectSession? session = null;

        try
        {
            (session, _) = await CreateAndOpenProjectAsync(root);
            var projectId = Assert.IsType<Guid>(session.ProjectId);
            var core = new SqliteCoreDomainDatabase(session.Database);
            var mapId = MapService.CreateMap(core, projectId, "Vertex map", nowUtcMs: 100).Map.MapId;
            var editor = new MapEditingUseCase(core, session.AssetStore);
            await editor.InitializeForAuthoringAsync(projectId, mapId);

            var line = await editor.CreateLineAsync(
                projectId,
                mapId,
                new[]
                {
                    new MapCoordinate(0m, 0m),
                    new MapCoordinate(10m, 0m),
                    new MapCoordinate(10m, 5m),
                });
            var landmass = await editor.CreateLandmassAsync(
                projectId,
                mapId,
                new[]
                {
                    new MapCoordinate(20m, 20m),
                    new MapCoordinate(30m, 20m),
                    new MapCoordinate(25m, 30m),
                });

            Assert.True(await editor.UpdateGeometryVerticesAsync(
                projectId,
                mapId,
                line.ObjectIdentityId,
                new[]
                {
                    new MapCoordinate(1m, 1m),
                    new MapCoordinate(12m, 2m),
                    new MapCoordinate(10m, 6m),
                }));
            var state = MapInitialStateService.ReadActiveState(core, projectId, mapId);
            var lineManifest = Assert.Single(GeometryComponentManifestReader.Read(
                state.Snapshot.Members.Single(m => m.ObjectIdentityId == line.ObjectIdentityId).MembershipPayloadJson));
            var lineBody = await ReadEnvelopeBodyAsync(session, lineManifest.ContentHash);
            Assert.Equal(3, lineBody.GetArrayLength());
            Assert.Equal((1m, 1m), (lineBody[0][0].GetDecimal(), lineBody[0][1].GetDecimal()));
            Assert.Equal((12m, 2m), (lineBody[1][0].GetDecimal(), lineBody[1][1].GetDecimal()));
            Assert.Equal((10m, 6m), (lineBody[2][0].GetDecimal(), lineBody[2][1].GetDecimal()));

            Assert.True(await editor.UpdateGeometryVerticesAsync(
                projectId,
                mapId,
                landmass.ObjectIdentityId,
                new[]
                {
                    new MapCoordinate(25m, 25m),
                    new MapCoordinate(35m, 25m),
                    new MapCoordinate(30m, 35m),
                    new MapCoordinate(25m, 25m),
                }));
            state = MapInitialStateService.ReadActiveState(core, projectId, mapId);
            var landmassManifest = Assert.Single(GeometryComponentManifestReader.Read(
                state.Snapshot.Members.Single(m => m.ObjectIdentityId == landmass.ObjectIdentityId).MembershipPayloadJson));
            var ring = (await ReadEnvelopeBodyAsync(session, landmassManifest.ContentHash))[0];
            Assert.Equal(4, ring.GetArrayLength());
            Assert.Equal((25m, 25m), (ring[0][0].GetDecimal(), ring[0][1].GetDecimal()));
            Assert.Equal((35m, 25m), (ring[1][0].GetDecimal(), ring[1][1].GetDecimal()));
            Assert.Equal((30m, 35m), (ring[2][0].GetDecimal(), ring[2][1].GetDecimal()));
            Assert.Equal((25m, 25m), (ring[3][0].GetDecimal(), ring[3][1].GetDecimal()));

            await Assert.ThrowsAsync<CoreDomainConflictException>(
                () => editor.UpdateGeometryVerticesAsync(
                    projectId,
                    mapId,
                    line.ObjectIdentityId,
                    new[] { new MapCoordinate(1m, 1m), new MapCoordinate(1m, 1m) }));
            await Assert.ThrowsAsync<CoreDomainConflictException>(
                () => editor.UpdateGeometryVerticesAsync(
                    projectId,
                    mapId,
                    line.ObjectIdentityId,
                    new[]
                    {
                        new MapCoordinate(1m, 1m),
                        new MapCoordinate(12m, 2m),
                        new MapCoordinate(5000m, 6m),
                    }));

            await editor.UndoAsync(projectId, mapId);
            state = MapInitialStateService.ReadActiveState(core, projectId, mapId);
            var undoneLandmassManifest = Assert.Single(GeometryComponentManifestReader.Read(
                state.Snapshot.Members.Single(m => m.ObjectIdentityId == landmass.ObjectIdentityId).MembershipPayloadJson));
            var undoneRing = (await ReadEnvelopeBodyAsync(session, undoneLandmassManifest.ContentHash))[0];
            Assert.Equal((20m, 20m), (undoneRing[0][0].GetDecimal(), undoneRing[0][1].GetDecimal()));

            await editor.RedoAsync(projectId, mapId);
            state = MapInitialStateService.ReadActiveState(core, projectId, mapId);
            var redoneLandmassManifest = Assert.Single(GeometryComponentManifestReader.Read(
                state.Snapshot.Members.Single(m => m.ObjectIdentityId == landmass.ObjectIdentityId).MembershipPayloadJson));
            var redoneRing = (await ReadEnvelopeBodyAsync(session, redoneLandmassManifest.ContentHash))[0];
            Assert.Equal((25m, 25m), (redoneRing[0][0].GetDecimal(), redoneRing[0][1].GetDecimal()));
        }
        finally
        {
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

    [Fact]
    public async Task ApplicationWorkflow_UpdatesTypeSpecificAttributes_AndPreservesOtherFields()
    {
        var root = Path.Combine(Path.GetTempPath(), $"wv-map-attrs-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        ProjectSession? session = null;

        try
        {
            (session, _) = await CreateAndOpenProjectAsync(root);
            var projectId = Assert.IsType<Guid>(session.ProjectId);
            var core = new SqliteCoreDomainDatabase(session.Database);
            var mapId = MapService.CreateMap(core, projectId, "Attribute map", nowUtcMs: 100).Map.MapId;
            var editor = new MapEditingUseCase(core, session.AssetStore);
            await editor.InitializeForAuthoringAsync(projectId, mapId);

            var point = await editor.CreatePointAsync(projectId, mapId, 10m, 10m);
            var line = await editor.CreateLineAsync(
                projectId,
                mapId,
                new[] { new MapCoordinate(0m, 0m), new MapCoordinate(10m, 0m) });
            var landmass = await editor.CreateLandmassAsync(
                projectId,
                mapId,
                new[]
                {
                    new MapCoordinate(20m, 20m),
                    new MapCoordinate(30m, 20m),
                    new MapCoordinate(25m, 30m),
                });

            var pointInfo = Assert.IsType<MapObjectEditInfo>(
                editor.ReadObjectInfo(projectId, mapId, point.ObjectIdentityId));
            Assert.Equal("poi_category", pointInfo.EditableAttributeKey);
            Assert.Equal("POI 类别", pointInfo.EditableAttributeLabel);
            Assert.Equal("natural_feature", pointInfo.EditableAttributeValue);
            var lineInfo = Assert.IsType<MapObjectEditInfo>(
                editor.ReadObjectInfo(projectId, mapId, line.ObjectIdentityId));
            Assert.Equal("river_class", lineInfo.EditableAttributeKey);
            Assert.Equal("河流类型", lineInfo.EditableAttributeLabel);
            Assert.Equal("perennial", lineInfo.EditableAttributeValue);
            var landmassInfo = Assert.IsType<MapObjectEditInfo>(
                editor.ReadObjectInfo(projectId, mapId, landmass.ObjectIdentityId));
            Assert.Equal("landform_class", landmassInfo.EditableAttributeKey);
            Assert.Equal("地貌类型", landmassInfo.EditableAttributeLabel);
            Assert.Equal("island", landmassInfo.EditableAttributeValue);

            var cursorBefore = MapInitialStateService.ReadActiveState(core, projectId, mapId).Cursor.CursorVersion;
            var updatedRiver = await editor.UpdateObjectAttributeAsync(
                projectId, mapId, line.ObjectIdentityId, "river_class", "  seasonal  ");
            Assert.Equal("river_class", updatedRiver.AttributeKey);
            Assert.Equal("seasonal", updatedRiver.AttributeValue);
            await editor.UpdateObjectAttributeAsync(projectId, mapId, point.ObjectIdentityId, "poi_category", "landmark");
            await editor.UpdateObjectAttributeAsync(projectId, mapId, landmass.ObjectIdentityId, "landform_class", "archipelago");
            var cursorAfter = MapInitialStateService.ReadActiveState(core, projectId, mapId).Cursor.CursorVersion;
            Assert.Equal(cursorBefore, cursorAfter);

            lineInfo = Assert.IsType<MapObjectEditInfo>(
                editor.ReadObjectInfo(projectId, mapId, line.ObjectIdentityId));
            Assert.Equal("River 1", lineInfo.CanonicalName);
            Assert.Equal("seasonal", lineInfo.EditableAttributeValue);
            Assert.Equal("landmark", editor.ReadObjectInfo(projectId, mapId, point.ObjectIdentityId)?.EditableAttributeValue);
            Assert.Equal("archipelago", editor.ReadObjectInfo(projectId, mapId, landmass.ObjectIdentityId)?.EditableAttributeValue);
            var definition = core.ReadObjectDefinition(projectId, line.ObjectIdentityId);
            Assert.NotNull(definition);
            using (var document = JsonDocument.Parse(definition!.DefinitionPayloadJson))
            {
                var rootElement = document.RootElement;
                Assert.Equal("River 1", rootElement.GetProperty("canonical_name").GetString());
                Assert.Equal("seasonal", rootElement.GetProperty("river_class").GetString());
                Assert.False(rootElement.TryGetProperty("poi_category", out _));
            }

            await Assert.ThrowsAsync<CoreDomainConflictException>(
                () => editor.UpdateObjectAttributeAsync(
                    projectId, mapId, line.ObjectIdentityId, "poi_category", "landmark"));
            await Assert.ThrowsAsync<CoreDomainConflictException>(
                () => editor.UpdateObjectAttributeAsync(
                    projectId, mapId, line.ObjectIdentityId, "river_class", "   "));
            await Assert.ThrowsAsync<CoreDomainConflictException>(
                () => editor.UpdateObjectAttributeAsync(
                    projectId, mapId, line.ObjectIdentityId, "river_class", new string('x', 65)));
            await Assert.ThrowsAsync<CoreDomainConflictException>(
                () => editor.UpdateObjectAttributeAsync(
                    projectId, mapId, line.ObjectIdentityId, "river_class", "delta"));
            Assert.Equal(
                "seasonal",
                editor.ReadObjectInfo(projectId, mapId, line.ObjectIdentityId)?.EditableAttributeValue);
        }
        finally
        {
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
            Assert.False(viewModel.CanUndo);
            await viewModel.UndoMapEditAsync();
            Assert.False(viewModel.CanUndo);
            Assert.Contains("撤销失败", viewModel.WorkspaceStatusText);
            Assert.False(viewModel.HasMapObjects);
            Assert.Equal("0 个对象", viewModel.MapObjectSummaryText);
            Assert.Empty(viewModel.MapObjects);
            Assert.Null(viewModel.SelectedMapObjectListItem);

            await viewModel.CreatePointAtAsync(new ScenePoint(10d, 20d));
            Assert.True(viewModel.HasSelectedObject);
            Assert.True(viewModel.IsSelectedPoint);
            Assert.True(viewModel.CanUndo);
            Assert.True(viewModel.HasMapObjects);
            Assert.Equal("共 1 个对象：点 1 · 线 0 · 面 0", viewModel.MapObjectSummaryText);
            var pointRow = Assert.Single(viewModel.MapObjects);
            Assert.Equal("Point 1", pointRow.Name);
            Assert.Equal("点", pointRow.TypeBadge);
            Assert.True(pointRow.IsPoint);
            Assert.Same(pointRow, viewModel.SelectedMapObjectListItem);
            Assert.Contains("拖动", viewModel.SelectedObjectHint);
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
            Assert.Equal("Spring", Assert.Single(viewModel.MapObjects).Name);
            Assert.Equal("Spring", viewModel.SelectedMapObjectListItem?.Name);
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
            Assert.True(viewModel.TryGetSelectedObjectFocusPoint(out var pointFocus));
            Assert.Equal(new ScenePoint(25d, 30d), pointFocus);

            await viewModel.NudgeSelectedObjectAsync(2d, -3d);
            Assert.Contains("已移动点", viewModel.WorkspaceStatusText);
            var nudgedPoint = Assert.Single(
                Assert.IsType<SceneSnapshot>(binding.CaptureFrame().Snapshot).Layers
                    .SelectMany(layer => layer.Items).OfType<ScenePointItem>());
            Assert.Equal(new ScenePoint(27d, 27d), nudgedPoint.Position);
            await viewModel.NudgeSelectedObjectAsync(-2d, 3d);
            var restoredNudgedPoint = Assert.Single(
                Assert.IsType<SceneSnapshot>(binding.CaptureFrame().Snapshot).Layers
                    .SelectMany(layer => layer.Items).OfType<ScenePointItem>());
            Assert.Equal(new ScenePoint(25d, 30d), restoredNudgedPoint.Position);

            Assert.True(viewModel.CanSavePointCoordinates);
            Assert.False(viewModel.CanTranslateSelectedGeometry);
            Assert.Equal(string.Empty, viewModel.SelectedObjectGeometrySummaryText);
            await viewModel.TranslateSelectedObjectByInputAsync();
            Assert.Contains("点对象请使用精确坐标输入或方向键微调", viewModel.WorkspaceStatusText);
            Assert.Equal("25", viewModel.EditablePointXText);
            Assert.Equal("30", viewModel.EditablePointYText);
            viewModel.EditablePointXText = "12.5";
            viewModel.EditablePointYText = "-8.5";
            await viewModel.SaveSelectedPointCoordinatesAsync();
            Assert.Contains("已移动点", viewModel.WorkspaceStatusText);
            var coordinatePoint = Assert.Single(
                Assert.IsType<SceneSnapshot>(binding.CaptureFrame().Snapshot).Layers
                    .SelectMany(layer => layer.Items).OfType<ScenePointItem>());
            Assert.Equal(new ScenePoint(12.5d, -8.5d), coordinatePoint.Position);
            Assert.Equal("12.5", viewModel.EditablePointXText);
            Assert.Equal("-8.5", viewModel.EditablePointYText);

            viewModel.EditablePointXText = "abc";
            viewModel.EditablePointYText = "0";
            await viewModel.SaveSelectedPointCoordinatesAsync();
            Assert.Contains("坐标格式无效", viewModel.WorkspaceStatusText);
            Assert.Equal("abc", viewModel.EditablePointXText);
            Assert.Equal(new ScenePoint(12.5d, -8.5d), Assert.Single(
                Assert.IsType<SceneSnapshot>(binding.CaptureFrame().Snapshot).Layers
                    .SelectMany(layer => layer.Items).OfType<ScenePointItem>()).Position);

            viewModel.EditablePointXText = "5000";
            viewModel.EditablePointYText = "0";
            await viewModel.SaveSelectedPointCoordinatesAsync();
            Assert.Contains("移动点失败", viewModel.WorkspaceStatusText);
            Assert.Equal("12.5", viewModel.EditablePointXText);
            Assert.Equal("-8.5", viewModel.EditablePointYText);
            Assert.Equal(new ScenePoint(12.5d, -8.5d), Assert.Single(
                Assert.IsType<SceneSnapshot>(binding.CaptureFrame().Snapshot).Layers
                    .SelectMany(layer => layer.Items).OfType<ScenePointItem>()).Position);

            viewModel.EditablePointXText = "25";
            viewModel.EditablePointYText = "30";
            await viewModel.SaveSelectedPointCoordinatesAsync();
            Assert.Equal(new ScenePoint(25d, 30d), Assert.Single(
                Assert.IsType<SceneSnapshot>(binding.CaptureFrame().Snapshot).Layers
                    .SelectMany(layer => layer.Items).OfType<ScenePointItem>()).Position);

            await viewModel.DeleteSelectedObjectAsync();
            Assert.False(viewModel.HasSelectedObject);
            Assert.Null(viewModel.SelectedObjectId);
            Assert.Empty(viewModel.MapObjects);
            Assert.False(viewModel.HasMapObjects);
            Assert.Null(viewModel.SelectedMapObjectListItem);
            Assert.Equal("0 个对象", viewModel.MapObjectSummaryText);
            var deletedSnapshot = Assert.IsType<SceneSnapshot>(binding.CaptureFrame().Snapshot);
            Assert.Empty(deletedSnapshot.Layers.SelectMany(layer => layer.Items).OfType<ScenePointItem>());

            await viewModel.UndoMapEditAsync();
            var restoredRow = Assert.Single(viewModel.MapObjects);
            Assert.Equal("Spring", restoredRow.Name);
            Assert.Null(viewModel.SelectedMapObjectListItem);
            var undoSnapshot = Assert.IsType<SceneSnapshot>(binding.CaptureFrame().Snapshot);
            var restored = Assert.Single(
                undoSnapshot.Layers.SelectMany(layer => layer.Items).OfType<ScenePointItem>());
            Assert.Equal(new ScenePoint(25d, 30d), restored.Position);

            await viewModel.RedoMapEditAsync();
            var redoSnapshot = Assert.IsType<SceneSnapshot>(binding.CaptureFrame().Snapshot);
            Assert.Empty(redoSnapshot.Layers.SelectMany(layer => layer.Items).OfType<ScenePointItem>());
            Assert.Empty(viewModel.MapObjects);

            await viewModel.CreateLineAsync(
                new[]
                {
                    new ScenePoint(0d, 0d),
                    new ScenePoint(40d, 10d),
                    new ScenePoint(60d, 0d),
                });
            Assert.True(viewModel.HasSelectedObject);
            Assert.False(viewModel.IsSelectedPoint);
            Assert.Equal("River 1", viewModel.SelectedObjectName);
            Assert.Equal("线（river）", viewModel.SelectedObjectTypeText);
            Assert.Contains("包围盒中心 X 30.0  Y 5.0", viewModel.SelectedObjectCoordinatesText);
            Assert.Equal("范围 60.0 × 10.0", viewModel.SelectedObjectGeometrySummaryText);
            Assert.True(viewModel.CanTranslateSelectedGeometry);
            Assert.Equal("0", viewModel.EditableGeometryDeltaXText);
            Assert.Equal("0", viewModel.EditableGeometryDeltaYText);
            Assert.Contains("已创建线", viewModel.WorkspaceStatusText);
            var lineId = viewModel.SelectedObjectId!.Value;
            Assert.Equal("共 1 个对象：点 0 · 线 1 · 面 0", viewModel.MapObjectSummaryText);
            var lineRow = Assert.Single(viewModel.MapObjects);
            Assert.Equal(lineId, lineRow.ObjectIdentityId);
            Assert.Equal("River 1", lineRow.Name);
            Assert.Equal("线", lineRow.TypeBadge);
            Assert.False(lineRow.IsPoint);
            Assert.Same(lineRow, viewModel.SelectedMapObjectListItem);
            Assert.Contains("线/面", viewModel.SelectedObjectHint);
            Assert.False(viewModel.CanSavePointCoordinates);
            Assert.Equal(string.Empty, viewModel.EditablePointXText);
            Assert.Equal(string.Empty, viewModel.EditablePointYText);
            await viewModel.SaveSelectedPointCoordinatesAsync();
            Assert.Contains("仅点对象支持直接输入坐标", viewModel.WorkspaceStatusText);
            var lineSnapshot = Assert.IsType<SceneSnapshot>(binding.CaptureFrame().Snapshot);
            var lineItem = Assert.Single(lineSnapshot.Layers.SelectMany(layer => layer.Items).OfType<SceneLineItem>());
            Assert.Equal(lineId, lineItem.Source.ObjectIdentityId);
            Assert.Contains(lineSnapshot.Labels.Candidates, c => c.SourceId == lineId && c.Text == "River 1");
            Assert.True(viewModel.TryGetSelectedObjectFocusPoint(out var lineFocus));
            Assert.Equal(new ScenePoint(30d, 5d), lineFocus);

            await viewModel.TranslateSelectedGeometryAsync(lineId, 5d, 2d);
            Assert.Contains("已平移线", viewModel.WorkspaceStatusText);
            Assert.Equal(lineId, viewModel.SelectedObjectId);
            var translatedLineSnapshot = Assert.IsType<SceneSnapshot>(binding.CaptureFrame().Snapshot);
            var translatedLine = Assert.Single(
                translatedLineSnapshot.Layers.SelectMany(layer => layer.Items).OfType<SceneLineItem>());
            Assert.Equal(5d, translatedLine.Parts[0].Vertices[0].X, 6);
            Assert.Equal(2d, translatedLine.Parts[0].Vertices[0].Y, 6);
            Assert.True(viewModel.TryGetSelectedObjectFocusPoint(out var translatedLineFocus));
            Assert.Equal(new ScenePoint(35d, 7d), translatedLineFocus);
            Assert.Contains("包围盒中心 X 35.0  Y 7.0", viewModel.SelectedObjectCoordinatesText);
            Assert.Equal("范围 60.0 × 10.0", viewModel.SelectedObjectGeometrySummaryText);
            Assert.True(viewModel.TryGetSelectedObjectBounds(out var lineBounds));
            Assert.Equal(5d, lineBounds.MinX, 6);
            Assert.Equal(2d, lineBounds.MinY, 6);
            Assert.Equal(65d, lineBounds.MaxX, 6);
            Assert.Equal(12d, lineBounds.MaxY, 6);

            viewModel.EditableGeometryDeltaXText = "1.5";
            viewModel.EditableGeometryDeltaYText = "-2.5";
            await viewModel.TranslateSelectedObjectByInputAsync();
            Assert.Contains("已平移线", viewModel.WorkspaceStatusText);
            var inputTranslatedLine = Assert.Single(
                Assert.IsType<SceneSnapshot>(binding.CaptureFrame().Snapshot).Layers
                    .SelectMany(layer => layer.Items).OfType<SceneLineItem>());
            Assert.Equal(6.5d, inputTranslatedLine.Parts[0].Vertices[0].X, 6);
            Assert.Equal(-0.5d, inputTranslatedLine.Parts[0].Vertices[0].Y, 6);
            Assert.Equal("0", viewModel.EditableGeometryDeltaXText);
            Assert.Equal("0", viewModel.EditableGeometryDeltaYText);

            viewModel.EditableGeometryDeltaXText = "abc";
            viewModel.EditableGeometryDeltaYText = "0";
            await viewModel.TranslateSelectedObjectByInputAsync();
            Assert.Contains("平移量格式无效", viewModel.WorkspaceStatusText);
            Assert.Equal("abc", viewModel.EditableGeometryDeltaXText);
            Assert.Equal(6.5d, Assert.Single(
                Assert.IsType<SceneSnapshot>(binding.CaptureFrame().Snapshot).Layers
                    .SelectMany(layer => layer.Items).OfType<SceneLineItem>()).Parts[0].Vertices[0].X, 6);

            viewModel.EditableGeometryDeltaXText = "0";
            viewModel.EditableGeometryDeltaYText = "0";
            await viewModel.TranslateSelectedObjectByInputAsync();
            Assert.Contains("平移量为 0", viewModel.WorkspaceStatusText);
            Assert.Equal(6.5d, Assert.Single(
                Assert.IsType<SceneSnapshot>(binding.CaptureFrame().Snapshot).Layers
                    .SelectMany(layer => layer.Items).OfType<SceneLineItem>()).Parts[0].Vertices[0].X, 6);

            viewModel.EditableGeometryDeltaXText = "5000";
            viewModel.EditableGeometryDeltaYText = "0";
            await viewModel.TranslateSelectedObjectByInputAsync();
            Assert.Contains("平移对象失败", viewModel.WorkspaceStatusText);
            Assert.Equal("0", viewModel.EditableGeometryDeltaXText);
            Assert.Equal("0", viewModel.EditableGeometryDeltaYText);
            Assert.Equal(6.5d, Assert.Single(
                Assert.IsType<SceneSnapshot>(binding.CaptureFrame().Snapshot).Layers
                    .SelectMany(layer => layer.Items).OfType<SceneLineItem>()).Parts[0].Vertices[0].X, 6);

            viewModel.EditableGeometryDeltaXText = "-1.5";
            viewModel.EditableGeometryDeltaYText = "2.5";
            await viewModel.TranslateSelectedObjectByInputAsync();
            var restoredInputLine = Assert.Single(
                Assert.IsType<SceneSnapshot>(binding.CaptureFrame().Snapshot).Layers
                    .SelectMany(layer => layer.Items).OfType<SceneLineItem>());
            Assert.Equal(5d, restoredInputLine.Parts[0].Vertices[0].X, 6);
            Assert.Equal(2d, restoredInputLine.Parts[0].Vertices[0].Y, 6);
            Assert.Contains("包围盒中心 X 35.0  Y 7.0", viewModel.SelectedObjectCoordinatesText);

            await viewModel.NudgeSelectedObjectAsync(0d, 4d);
            Assert.Contains("已平移线", viewModel.WorkspaceStatusText);
            var nudgedLine = Assert.Single(
                Assert.IsType<SceneSnapshot>(binding.CaptureFrame().Snapshot).Layers
                    .SelectMany(layer => layer.Items).OfType<SceneLineItem>());
            Assert.Equal(6d, nudgedLine.Parts[0].Vertices[0].Y, 6);
            await viewModel.NudgeSelectedObjectAsync(0d, -4d);
            var restoredNudgedLine = Assert.Single(
                Assert.IsType<SceneSnapshot>(binding.CaptureFrame().Snapshot).Layers
                    .SelectMany(layer => layer.Items).OfType<SceneLineItem>());
            Assert.Equal(2d, restoredNudgedLine.Parts[0].Vertices[0].Y, 6);
            Assert.True(viewModel.TryGetSelectedGeometryOverlay(lineId, out var overlayVertices, out var overlayClosed));
            Assert.Equal(3, overlayVertices.Count);
            Assert.False(overlayClosed);

            await viewModel.MoveSelectedVertexAsync(lineId, 1, new ScenePoint(45d, 25d));
            Assert.Contains("已移动线顶点", viewModel.WorkspaceStatusText);
            Assert.Equal(lineId, viewModel.SelectedObjectId);
            var vertexMovedLineSnapshot = Assert.IsType<SceneSnapshot>(binding.CaptureFrame().Snapshot);
            var vertexMovedLine = Assert.Single(
                vertexMovedLineSnapshot.Layers.SelectMany(layer => layer.Items).OfType<SceneLineItem>());
            Assert.Equal(45d, vertexMovedLine.Parts[0].Vertices[1].X, 6);
            Assert.Equal(25d, vertexMovedLine.Parts[0].Vertices[1].Y, 6);

            await viewModel.InsertSelectedVertexAsync(lineId, 1, new ScenePoint(30d, 15d));
            Assert.Contains("已添加线顶点", viewModel.WorkspaceStatusText);
            var insertedLine = Assert.Single(
                Assert.IsType<SceneSnapshot>(binding.CaptureFrame().Snapshot).Layers
                    .SelectMany(layer => layer.Items).OfType<SceneLineItem>());
            Assert.Equal(4, insertedLine.Parts[0].Vertices.Count);
            Assert.Equal(30d, insertedLine.Parts[0].Vertices[1].X, 6);
            Assert.Equal(15d, insertedLine.Parts[0].Vertices[1].Y, 6);
            Assert.Equal(45d, insertedLine.Parts[0].Vertices[2].X, 6);
            Assert.Equal(25d, insertedLine.Parts[0].Vertices[2].Y, 6);

            await viewModel.DeleteSelectedVertexAsync(lineId, 1);
            Assert.Contains("已删除线顶点", viewModel.WorkspaceStatusText);
            var afterDeleteLine = Assert.Single(
                Assert.IsType<SceneSnapshot>(binding.CaptureFrame().Snapshot).Layers
                    .SelectMany(layer => layer.Items).OfType<SceneLineItem>());
            Assert.Equal(3, afterDeleteLine.Parts[0].Vertices.Count);
            Assert.Equal(45d, afterDeleteLine.Parts[0].Vertices[1].X, 6);
            await viewModel.DeleteSelectedVertexAsync(lineId, 1);
            Assert.Equal(2, Assert.Single(Assert.IsType<SceneSnapshot>(binding.CaptureFrame().Snapshot).Layers
                .SelectMany(layer => layer.Items).OfType<SceneLineItem>()).Parts[0].Vertices.Count);
            await viewModel.DeleteSelectedVertexAsync(lineId, 0);
            Assert.Contains("线至少保留 2 个顶点", viewModel.WorkspaceStatusText);
            Assert.Equal(2, Assert.Single(Assert.IsType<SceneSnapshot>(binding.CaptureFrame().Snapshot).Layers
                .SelectMany(layer => layer.Items).OfType<SceneLineItem>()).Parts[0].Vertices.Count);

            await viewModel.SaveSelectedObjectNameAsync("  Main River  ");
            Assert.Equal("Main River", viewModel.SelectedObjectName);
            Assert.Equal("Main River", Assert.Single(viewModel.MapObjects).Name);
            Assert.Equal("Main River", viewModel.SelectedMapObjectListItem?.Name);
            var renamedLineSnapshot = Assert.IsType<SceneSnapshot>(binding.CaptureFrame().Snapshot);
            Assert.Contains(renamedLineSnapshot.Labels.Candidates, c => c.SourceId == lineId && c.Text == "Main River");

            Assert.True(viewModel.HasEditableAttribute);
            Assert.Equal("河流类型", viewModel.SelectedAttributeLabel);
            Assert.Equal("perennial", viewModel.SelectedAttributeValue);
            Assert.Equal(new[] { "perennial", "seasonal", "intermittent", "other" }, viewModel.EditableAttributeOptions);
            viewModel.EditableObjectAttributeValue = "seasonal";
            await viewModel.SaveSelectedObjectAttributeAsync();
            Assert.Contains("已更新河流类型", viewModel.WorkspaceStatusText);
            Assert.Equal("seasonal", viewModel.SelectedAttributeValue);
            Assert.Equal("seasonal", viewModel.EditableObjectAttributeValue);
            Assert.Equal(
                "seasonal",
                new MapEditingUseCase(
                    new SqliteCoreDomainDatabase(session!.Database),
                    session.AssetStore).ReadObjectInfo(projectId, mapId, lineId)?.EditableAttributeValue);

            await viewModel.DeleteSelectedObjectAsync();
            Assert.Empty(viewModel.MapObjects);
            var deletedLineSnapshot = Assert.IsType<SceneSnapshot>(binding.CaptureFrame().Snapshot);
            Assert.Empty(deletedLineSnapshot.Layers.SelectMany(layer => layer.Items).OfType<SceneLineItem>());
            await viewModel.UndoMapEditAsync();
            var restoredLineRow = Assert.Single(viewModel.MapObjects);
            Assert.Equal(lineId, restoredLineRow.ObjectIdentityId);
            Assert.Equal("Main River", restoredLineRow.Name);
            var restoredLineSnapshot = Assert.IsType<SceneSnapshot>(binding.CaptureFrame().Snapshot);
            var restoredLine = Assert.Single(
                restoredLineSnapshot.Layers.SelectMany(layer => layer.Items).OfType<SceneLineItem>());
            Assert.Equal(lineId, restoredLine.Source.ObjectIdentityId);
            Assert.Equal(
                "Main River",
                new MapEditingUseCase(
                    new SqliteCoreDomainDatabase(session!.Database),
                    session.AssetStore).ReadObjectInfo(projectId, mapId, lineId)?.CanonicalName);

            await viewModel.CreatePolygonAsync(
                new[]
                {
                    new ScenePoint(-50d, -50d),
                    new ScenePoint(-10d, -50d),
                    new ScenePoint(-30d, -10d),
                });
            Assert.True(viewModel.HasSelectedObject);
            Assert.False(viewModel.IsSelectedPoint);
            Assert.Equal("Island 1", viewModel.SelectedObjectName);
            Assert.Equal("面（landmass）", viewModel.SelectedObjectTypeText);
            Assert.Equal("地貌类型", viewModel.SelectedAttributeLabel);
            Assert.Equal("island", viewModel.SelectedAttributeValue);
            Assert.Contains("包围盒中心 X -30.0  Y -30.0", viewModel.SelectedObjectCoordinatesText);
            Assert.Equal("范围 40.0 × 40.0", viewModel.SelectedObjectGeometrySummaryText);
            Assert.True(viewModel.CanTranslateSelectedGeometry);
            Assert.Contains("已创建面", viewModel.WorkspaceStatusText);
            var polygonId = viewModel.SelectedObjectId!.Value;
            Assert.Equal("共 2 个对象：点 0 · 线 1 · 面 1", viewModel.MapObjectSummaryText);
            Assert.Equal(2, viewModel.MapObjects.Count);
            var polygonRow = viewModel.MapObjects.Single(item => item.ObjectIdentityId == polygonId);
            Assert.Equal("Island 1", polygonRow.Name);
            Assert.Equal("面", polygonRow.TypeBadge);
            Assert.Same(polygonRow, viewModel.SelectedMapObjectListItem);
            var polygonSnapshot = Assert.IsType<SceneSnapshot>(binding.CaptureFrame().Snapshot);
            var polygonItem = Assert.Single(
                polygonSnapshot.Layers.SelectMany(layer => layer.Items).OfType<ScenePolygonItem>());
            Assert.Equal(polygonId, polygonItem.Source.ObjectIdentityId);
            Assert.Contains(polygonSnapshot.Labels.Candidates, c => c.SourceId == polygonId && c.Text == "Island 1");
            Assert.True(viewModel.TryGetSelectedObjectFocusPoint(out var polygonFocus));
            Assert.Equal(new ScenePoint(-30d, -30d), polygonFocus);

            // Content-list filtering is a view concern: it narrows visible rows without changing
            // the authoritative selected object or the persisted map content.
            viewModel.MapObjectFilterText = "river";
            Assert.Equal("显示 1 / 共 2 个对象", viewModel.MapObjectSummaryText);
            Assert.Equal(lineId, Assert.Single(viewModel.MapObjects).ObjectIdentityId);
            Assert.Null(viewModel.SelectedMapObjectListItem);
            Assert.Equal(polygonId, viewModel.SelectedObjectId);
            Assert.Equal("Island 1", viewModel.SelectedObjectName);
            viewModel.MapObjectFilterText = "  LANDMASS ";
            Assert.Equal(polygonId, Assert.Single(viewModel.MapObjects).ObjectIdentityId);
            Assert.Same(polygonRow, viewModel.SelectedMapObjectListItem);
            Assert.Equal(polygonId, viewModel.SelectedObjectId);
            viewModel.MapObjectFilterText = "missing";
            Assert.Empty(viewModel.MapObjects);
            Assert.True(viewModel.HasMapObjects);
            Assert.False(viewModel.HasFilteredMapObjects);
            Assert.True(viewModel.HasMapObjectFilterNoMatches);
            Assert.Equal("显示 0 / 共 2 个对象", viewModel.MapObjectSummaryText);
            Assert.Equal(polygonId, viewModel.SelectedObjectId);
            viewModel.MapObjectFilterText = string.Empty;
            Assert.Equal("共 2 个对象：点 0 · 线 1 · 面 1", viewModel.MapObjectSummaryText);
            Assert.Equal(2, viewModel.MapObjects.Count);
            Assert.Same(polygonRow, viewModel.SelectedMapObjectListItem);
            Assert.False(viewModel.HasMapObjectFilterNoMatches);

            viewModel.MapObjectTypeFilterIndex = 2;
            Assert.Equal("显示 1 / 共 2 个对象", viewModel.MapObjectSummaryText);
            Assert.Equal(lineId, Assert.Single(viewModel.MapObjects).ObjectIdentityId);
            Assert.Null(viewModel.SelectedMapObjectListItem);
            Assert.Equal(polygonId, viewModel.SelectedObjectId);
            Assert.Equal("Island 1", viewModel.SelectedObjectName);
            viewModel.MapObjectFilterText = "landmass";
            Assert.Empty(viewModel.MapObjects);
            Assert.True(viewModel.HasMapObjectFilterNoMatches);
            Assert.Equal("显示 0 / 共 2 个对象", viewModel.MapObjectSummaryText);
            viewModel.MapObjectFilterText = "river";
            Assert.Equal(lineId, Assert.Single(viewModel.MapObjects).ObjectIdentityId);
            Assert.False(viewModel.HasMapObjectFilterNoMatches);
            viewModel.MapObjectFilterText = string.Empty;
            viewModel.MapObjectTypeFilterIndex = 1;
            Assert.Empty(viewModel.MapObjects);
            Assert.True(viewModel.HasMapObjectFilterNoMatches);
            Assert.Equal("显示 0 / 共 2 个对象", viewModel.MapObjectSummaryText);
            viewModel.MapObjectTypeFilterIndex = 3;
            Assert.Equal("显示 1 / 共 2 个对象", viewModel.MapObjectSummaryText);
            Assert.Equal(polygonId, Assert.Single(viewModel.MapObjects).ObjectIdentityId);
            Assert.Same(polygonRow, viewModel.SelectedMapObjectListItem);
            Assert.False(viewModel.HasMapObjectFilterNoMatches);
            Assert.Equal(polygonId, viewModel.SelectedObjectId);
            viewModel.MapObjectTypeFilterIndex = 99;
            Assert.Equal(2, viewModel.MapObjects.Count);
            Assert.Equal("共 2 个对象：点 0 · 线 1 · 面 1", viewModel.MapObjectSummaryText);
            Assert.False(viewModel.HasMapObjectFilterNoMatches);
            viewModel.MapObjectTypeFilterIndex = 0;
            Assert.Equal(2, viewModel.MapObjects.Count);

            await viewModel.InsertSelectedVertexAsync(polygonId, 0, new ScenePoint(-30d, -30d));
            Assert.Contains("已添加面顶点", viewModel.WorkspaceStatusText);
            var insertedPolygon = Assert.Single(
                Assert.IsType<SceneSnapshot>(binding.CaptureFrame().Snapshot).Layers
                    .SelectMany(layer => layer.Items).OfType<ScenePolygonItem>());
            Assert.Equal(4, insertedPolygon.Polygons[0].Rings[0].Vertices.Count);
            await viewModel.DeleteSelectedVertexAsync(polygonId, 0);
            Assert.Contains("已删除面顶点", viewModel.WorkspaceStatusText);
            Assert.Equal(3, Assert.Single(Assert.IsType<SceneSnapshot>(binding.CaptureFrame().Snapshot).Layers
                .SelectMany(layer => layer.Items).OfType<ScenePolygonItem>())
                .Polygons[0].Rings[0].Vertices.Count);
            await viewModel.DeleteSelectedVertexAsync(polygonId, 0);
            Assert.Contains("面至少保留 3 个顶点", viewModel.WorkspaceStatusText);
            Assert.Equal(3, Assert.Single(Assert.IsType<SceneSnapshot>(binding.CaptureFrame().Snapshot).Layers
                .SelectMany(layer => layer.Items).OfType<ScenePolygonItem>())
                .Polygons[0].Rings[0].Vertices.Count);

            viewModel.SelectedMapObjectListItem = restoredLineRow;
            Assert.Equal(lineId, viewModel.SelectedObjectId);
            Assert.Equal("Main River", viewModel.SelectedObjectName);
            Assert.Equal("线（river）", viewModel.SelectedObjectTypeText);
            Assert.False(viewModel.IsSelectedPoint);
            Assert.Same(restoredLineRow, viewModel.SelectedMapObjectListItem);

            viewModel.SelectedMapObjectListItem = polygonRow;
            Assert.Equal(polygonId, viewModel.SelectedObjectId);
            Assert.Equal("Island 1", viewModel.SelectedObjectName);
            Assert.Same(polygonRow, viewModel.SelectedMapObjectListItem);

            await viewModel.DeleteSelectedObjectAsync();
            var deletedPolygonSnapshot = Assert.IsType<SceneSnapshot>(binding.CaptureFrame().Snapshot);
            Assert.Empty(deletedPolygonSnapshot.Layers.SelectMany(layer => layer.Items).OfType<ScenePolygonItem>());
            Assert.Single(deletedPolygonSnapshot.Layers.SelectMany(layer => layer.Items).OfType<SceneLineItem>());
            Assert.Single(viewModel.MapObjects);
            await viewModel.UndoMapEditAsync();
            Assert.Equal(2, viewModel.MapObjects.Count);
            var restoredPolygonSnapshot = Assert.IsType<SceneSnapshot>(binding.CaptureFrame().Snapshot);
            var restoredPolygon = Assert.Single(
                restoredPolygonSnapshot.Layers.SelectMany(layer => layer.Items).OfType<ScenePolygonItem>());
            Assert.Equal(polygonId, restoredPolygon.Source.ObjectIdentityId);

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

    private static async Task<JsonElement> ReadEnvelopeBodyAsync(ProjectSession session, string contentHash)
    {
        await using var stream = await session.AssetStore.OpenReadAsync(contentHash, CancellationToken.None);
        Assert.NotNull(stream);
        using var document = await JsonDocument.ParseAsync(stream!);
        return document.RootElement.GetProperty("body").Clone();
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