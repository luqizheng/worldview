using System;
using System.Threading.Tasks;
using WorldView.Application.Abstractions;
using WorldView.Application.Sessions;
using WorldView.Application.UseCases;
using WorldView.Infrastructure.Persistence.CoreDomain;
using WorldView.Presentation.Assembly;
using WorldView.Presentation.Publication;
using WorldView.Presentation.Projection;
using WorldView.Presentation.Results;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Text;

namespace WorldView.Desktop;

/// <summary>
/// Shared production composition for the authoritative Map Initial State + Spatial Reference
/// content preparation path. The Desktop host and its real-content integration test use this
/// exact factory; tests must not reproduce the source-capture or Asset-loading pipeline.
/// </summary>
internal static class DesktopContentScenePreparationFactory
{
    internal static ContentScenePreparationFactory Create(ProjectSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        // The adapter is session-bound and reuses the package database's connection owner.
        var coreDatabase = new SqliteCoreDomainDatabase(session.Database);
        return request =>
        {
            var projectId = session.ProjectId
                ?? throw new InvalidOperationException("Project identity is unavailable for map content projection.");

            // This authoritative read is deliberately synchronous. The coordinator activates
            // the SCID/2 identity before the first asynchronous Asset read begins.
            var source = ReadMapSceneProjectionSourceUseCase.Execute(
                coreDatabase, projectId, request.Context.MapId);

            return new ContentScenePreparationPlan(
                request.Context,
                source.MapInitialStateIdentity,
                source.SpatialReferenceIdentity,
                async cancellationToken =>
                {
                    // Let the coordinator release its synchronous activation gate before Asset I/O.
                    await Task.Yield();
                    cancellationToken.ThrowIfCancellationRequested();
                    var loadedAssets = await LoadMapSceneGeometryAssetsUseCase.ExecuteAsync(
                        source, session.AssetStore, cancellationToken).ConfigureAwait(false);
                    var content = MapSceneContentProjector.Project(request.Context, source, loadedAssets);
                    var backgroundPayload = new BlankSceneContent(new BlankBackgroundItem(
                        SceneItemIds.BlankBackground,
                        NeutralBackgroundTokens.BuiltinNeutralV1));
                    var background = PresentationResult<BlankSceneContent>.Completed(
                        request.Fingerprint,
                        PresentationSubsystems.BlankScene,
                        PresentationResultSchemas.BlankScene,
                        backgroundPayload);
                    return new ContentScenePreparationOutput(background, content);
                },
                declaredExtent: source.DeclaredExtent,
                labelSourceFingerprint: MapLabelContent.ComputeSourceFingerprint(source));
        };
    }
}
