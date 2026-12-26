using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using WorldView.Application.Abstractions;
using WorldView.Presentation.Identity;
using WorldView.Presentation.Projection;
using WorldView.Presentation.Results;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Text;

namespace WorldView.Presentation.Publication;

/// <summary>
/// Immutable results produced after the desired content identity has been activated.
/// All results are stamped with the exact request ContextFingerprint.
/// </summary>
public sealed record ContentScenePreparationOutput(
    PresentationResult<BlankSceneContent> Background,
    PresentationResult<ContentSceneProjection> Content,
    IReadOnlyList<PresentationResult<SceneLayerDescriptor>>? ExplicitlyOptionalLayers = null);

/// <summary>
/// A synchronous source-capture plan for one content request. The factory must read the
/// authoritative source and construct this plan before any asynchronous Asset I/O begins.
/// </summary>
public sealed class ContentScenePreparationPlan
{
    public ContentScenePreparationPlan(
        PresentationContext context,
        MapInitialStateContentIdentity mapInitialStateIdentity,
        SpatialReferenceDefinitionIdentity spatialReferenceIdentity,
        Func<CancellationToken, Task<ContentScenePreparationOutput>> prepareAsync,
        MapSceneExtentSnapshot? declaredExtent = null,
        string? labelSourceFingerprint = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        MapInitialStateIdentity = mapInitialStateIdentity
            ?? throw new ArgumentNullException(nameof(mapInitialStateIdentity));
        SpatialReferenceIdentity = spatialReferenceIdentity
            ?? throw new ArgumentNullException(nameof(spatialReferenceIdentity));
        DeclaredExtent = declaredExtent;
        PrepareAsync = prepareAsync ?? throw new ArgumentNullException(nameof(prepareAsync));
        ContentIdentity = SceneContentIdentity.Compute(context, MapInitialStateIdentity, SpatialReferenceIdentity);
        LabelSourceFingerprint = labelSourceFingerprint ?? MapLabelContent.Empty.LabelSourceFingerprint;
        if (!ShapingCanonical.IsLowerSha256(LabelSourceFingerprint))
            throw new ArgumentException("LabelSourceFingerprint must be 64 lowercase hex characters.", nameof(labelSourceFingerprint));
    }

    public MapInitialStateContentIdentity MapInitialStateIdentity { get; }
    public SpatialReferenceDefinitionIdentity SpatialReferenceIdentity { get; }
    /// <summary>Exact declared Map Extent copied from the same authoritative Initial State read.</summary>
    public MapSceneExtentSnapshot? DeclaredExtent { get; }
    public SceneContentIdentity ContentIdentity { get; }

    /// <summary>PRA-04 label-content identity captured with the source read (separate from SCID/2).</summary>
    public string LabelSourceFingerprint { get; }
    public Func<CancellationToken, Task<ContentScenePreparationOutput>> PrepareAsync { get; }
}

/// <summary>
/// Captures authoritative source identities synchronously. The coordinator activates the
/// returned SCID/2 under its request gate before invoking PrepareAsync.
/// </summary>
public delegate ContentScenePreparationPlan ContentScenePreparationFactory(PresentationRequest request);
