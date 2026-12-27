using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using WorldView.Application.Abstractions;
using WorldView.Domain.Geometry;
using WorldView.Domain.Maps;
using WorldView.Domain.Time;
using WorldView.Presentation.Assembly;
using WorldView.Presentation.Identity;
using WorldView.Presentation.Results;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Text;

namespace WorldView.Presentation.Projection;

/// <summary>
/// Immutable schema-v2 content projection payload. Its enclosing PresentationResult carries
/// the exact request ContextFingerprint; this payload carries the two authoritative source
/// identities and the SCID/2 identity derived from them.
/// </summary>
public sealed class ContentSceneProjection
{
    private readonly ImmutableArray<SceneItem> _items;

    internal ContentSceneProjection(
        SceneContentIdentity contentIdentity,
        MapInitialStateContentIdentity mapInitialStateIdentity,
        SpatialReferenceDefinitionIdentity spatialReferenceIdentity,
        IEnumerable<SceneItem> items,
        MapLabelContent? labelContent = null)
    {
        if (!contentIdentity.IsValid || contentIdentity.IdentitySchemaVersion != SceneContentIdentity.CurrentSchemaVersion)
            throw new ArgumentException("Content projection requires a valid SCID/2 identity.", nameof(contentIdentity));
        ContentIdentity = contentIdentity;
        MapInitialStateIdentity = mapInitialStateIdentity ?? throw new ArgumentNullException(nameof(mapInitialStateIdentity));
        SpatialReferenceIdentity = spatialReferenceIdentity ?? throw new ArgumentNullException(nameof(spatialReferenceIdentity));
        ArgumentNullException.ThrowIfNull(items);
        _items = items.ToImmutableArray();
        if (_items.Any(static item => item is null))
            throw new ArgumentException("Content projection items cannot contain null.", nameof(items));
        LabelContent = labelContent ?? MapLabelContent.Empty;
    }

    public SceneContentIdentity ContentIdentity { get; }
    public MapInitialStateContentIdentity MapInitialStateIdentity { get; }
    public SpatialReferenceDefinitionIdentity SpatialReferenceIdentity { get; }
    public IReadOnlyList<SceneItem> Items => _items;

    /// <summary>
    /// PRA-04 label content: eligible canonical_name sources, anchor-bearing candidates and the
    /// separate LabelSourceFingerprint (distinct from SCID/2 and from geometry fingerprints).
    /// </summary>
    public MapLabelContent LabelContent { get; }

    public string LabelSourceFingerprint => LabelContent.LabelSourceFingerprint;
}

/// <summary>
/// Deterministic renderer-neutral projection of the closed M1 POI/Point, River/Line and
/// Landmass/Polygon set. All Domain reads, Asset byte verification and exact-decimal validation
/// have already occurred in Application; this class performs no I/O and has no persistence access.
/// </summary>
public static class MapSceneContentProjector
{
    private const string PoiType = "point_of_interest";
    private const string RiverType = "river";
    private const string LandmassType = "landmass";

    private sealed record OrderedItem(int KindOrder, string ObjectId, string ComponentId, SceneItem Item);

    public static PresentationResult<ContentSceneProjection> Project(
        PresentationContext context,
        MapSceneProjectionSourceSnapshot source,
        IReadOnlyList<MapSceneLoadedGeometryAsset> loadedAssets)
    {
        ArgumentNullException.ThrowIfNull(context);
        try
        {
            var payload = ProjectCore(context, source, loadedAssets);
            return PresentationResult<ContentSceneProjection>.Completed(
                context.Fingerprint,
                PresentationSubsystems.ContentScene,
                PresentationResultSchemas.ContentScene,
                payload);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or
                                   OverflowException or FormatException)
        {
            return PresentationResult<ContentSceneProjection>.Failed(
                context.Fingerprint,
                PresentationSubsystems.ContentScene,
                PresentationResultSchemas.ContentScene,
                ex.Message);
        }
    }

    private static ContentSceneProjection ProjectCore(
        PresentationContext context,
        MapSceneProjectionSourceSnapshot source,
        IReadOnlyList<MapSceneLoadedGeometryAsset> loadedAssets)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(loadedAssets);
        ValidateRequestAndSources(context, source);

        var expected = new Dictionary<(Guid ObjectId, Guid ComponentId), (MapSceneProjectionMemberSnapshot Member, MapSceneGeometryAssetDescriptor Descriptor)>();
        var memberIds = new HashSet<Guid>();
        foreach (var member in source.Members)
        {
            if (member is null || member.ObjectIdentityId == Guid.Empty)
                throw new InvalidOperationException("Source snapshot contains a missing member or empty ObjectIdentityId.");
            if (!memberIds.Add(member.ObjectIdentityId))
                throw new InvalidOperationException($"Duplicate Map Initial State member ObjectIdentityId {member.ObjectIdentityId:D}.");

            if (member.TypeKey is not (PoiType or RiverType or LandmassType))
            {
                if (member.GeometryAssets.Count != 0)
                    throw new InvalidOperationException(
                        $"Unsupported Object Type '{member.TypeKey}' on Object {member.ObjectIdentityId:D} has geometry components; M1 content projection fails closed.");
                continue;
            }

            foreach (var descriptor in member.GeometryAssets)
            {
                if (descriptor is null || descriptor.GeometryComponentId == Guid.Empty)
                    throw new InvalidOperationException($"Object {member.ObjectIdentityId:D} has an invalid geometry descriptor.");
                if (!expected.TryAdd((member.ObjectIdentityId, descriptor.GeometryComponentId), (member, descriptor)))
                    throw new InvalidOperationException(
                        $"Duplicate Object/Geometry Component identity {member.ObjectIdentityId:D}/{descriptor.GeometryComponentId:D}.");
            }
        }

        var loaded = new Dictionary<(Guid ObjectId, Guid ComponentId), MapSceneLoadedGeometryAsset>();
        foreach (var asset in loadedAssets)
        {
            if (asset is null)
                throw new InvalidOperationException("Loaded geometry list contains a null asset.");
            if (asset.ObjectIdentityId == Guid.Empty || asset.Descriptor is null || asset.ValidatedGeometry is null)
                throw new InvalidOperationException($"Loaded geometry asset for Object {asset.ObjectIdentityId:D} is invalid.");
            var key = (ObjectId: asset.ObjectIdentityId, ComponentId: asset.Descriptor.GeometryComponentId);
            if (!loaded.TryAdd(key, asset))
                throw new InvalidOperationException($"Duplicate loaded geometry {key.ObjectId:D}/{key.ComponentId:D}.");
        }
        foreach (var pair in expected)
        {
            if (!loaded.ContainsKey(pair.Key))
                throw new InvalidOperationException(
                    $"Geometry component {pair.Key.ComponentId:D} for Object {pair.Key.ObjectId:D} was not loaded.");
        }
        foreach (var pair in loaded)
        {
            if (!expected.ContainsKey(pair.Key))
                throw new InvalidOperationException(
                    $"Unexpected loaded geometry component {pair.Key.ComponentId:D} for Object {pair.Key.ObjectId:D} has no source manifest.");
        }
        if (expected.Count > 0 && source.SpatialReference.PrecisionProfile is null)
        {
            var firstKey = expected.Keys.First();
            throw new InvalidOperationException(
                $"Geometry component {firstKey.ComponentId:D} for Object {firstKey.ObjectId:D} requires an active precision profile.");
        }

        var ordered = new List<OrderedItem>(expected.Count);
        foreach (var pair in expected)
        {
            if (!loaded.TryGetValue(pair.Key, out var asset))
                throw new InvalidOperationException(
                    $"Geometry component {pair.Key.ComponentId:D} for Object {pair.Key.ObjectId:D} was not loaded.");

            var member = pair.Value.Member;
            var descriptor = pair.Value.Descriptor;
            try
            {
                ValidateLoadedAsset(member, descriptor, asset, source);
                var item = CreateItem(context, source, member, descriptor, asset);
                var (kindOrder, objectId, componentId) = item switch
                {
                    ScenePolygonItem => (0, member.ObjectIdentityId.ToString("D"), descriptor.GeometryComponentId.ToString("D")),
                    SceneLineItem => (1, member.ObjectIdentityId.ToString("D"), descriptor.GeometryComponentId.ToString("D")),
                    ScenePointItem => (2, member.ObjectIdentityId.ToString("D"), descriptor.GeometryComponentId.ToString("D")),
                    _ => throw new InvalidOperationException("Projector produced an unsupported SceneItem subtype."),
                };
                ordered.Add(new OrderedItem(kindOrder, objectId, componentId, item));
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or OverflowException or FormatException)
            {
                throw new InvalidOperationException(
                    $"Projection failed for Object {member.ObjectIdentityId:D}, Geometry Component {descriptor.GeometryComponentId:D}: {ex.Message}", ex);
            }
        }

        var items = ordered
            .OrderBy(static x => x.KindOrder)
            .ThenBy(static x => x.ObjectId, StringComparer.Ordinal)
            .ThenBy(static x => x.ComponentId, StringComparer.Ordinal)
            .Select(static x => x.Item)
            .ToArray();

        var identity = SceneContentIdentity.Compute(
            context, source.MapInitialStateIdentity, source.SpatialReferenceIdentity);
        var labelContent = BuildLabelContent(source, items);
        if (!string.Equals(labelContent.LabelSourceFingerprint,
                MapLabelContent.ComputeSourceFingerprint(source), StringComparison.Ordinal))
            throw new InvalidOperationException("Label source fingerprint drifted between source capture and projection.");
        return new ContentSceneProjection(
            identity, source.MapInitialStateIdentity, source.SpatialReferenceIdentity, items, labelContent);
    }

    /// <summary>
    /// PRA-04 label candidates: eligible canonical_name sources from the Application source capture,
    /// with deterministic map-space anchors derived from the projected geometry items.
    /// </summary>
    private static MapLabelContent BuildLabelContent(
        MapSceneProjectionSourceSnapshot source,
        IReadOnlyList<SceneItem> projectedItems)
    {
        var contentItemsByObject = new Dictionary<Guid, List<SceneContentItem>>();
        foreach (var item in projectedItems)
        {
            if (item is not SceneContentItem contentItem)
                continue;
            if (!contentItemsByObject.TryGetValue(contentItem.Source.ObjectIdentityId, out var list))
            {
                list = new List<SceneContentItem>();
                contentItemsByObject.Add(contentItem.Source.ObjectIdentityId, list);
            }

            list.Add(contentItem);
        }

        var sources = new List<LabelSourceEntry>();
        var candidates = new List<LabelCandidate>();
        var missingDefinition = 0;
        var missingName = 0;
        var invalidText = 0;
        var noAnchor = 0;

        foreach (var member in source.Members.OrderBy(static m => m.ObjectIdentityId.ToString("D"), StringComparer.Ordinal))
        {
            switch (member.LabelStatus)
            {
                case MapSceneLabelSourceStatus.DefinitionMissing:
                    missingDefinition++;
                    continue;
                case MapSceneLabelSourceStatus.CanonicalNameAbsentOrBlank:
                    missingName++;
                    continue;
                case MapSceneLabelSourceStatus.InvalidText:
                    invalidText++;
                    continue;
                case MapSceneLabelSourceStatus.Available:
                    break;
                default:
                    throw new InvalidOperationException($"Unknown label source status {member.LabelStatus}.");
            }

            var text = member.CanonicalName
                ?? throw new InvalidOperationException(
                    $"Member {member.ObjectIdentityId:D} reports an available label source without exact text.");
            sources.Add(new LabelSourceEntry(member.ObjectIdentityId, text));

            double anchorX = 0;
            double anchorY = 0;
            var hasAnchor = false;
            if (contentItemsByObject.TryGetValue(member.ObjectIdentityId, out var memberItems))
            {
                foreach (var item in memberItems
                             .OrderBy(static i => i.Source.GeometryComponentId.ToString("D"), StringComparer.Ordinal))
                {
                    if (MapLabelAnchorPolicy.TryGetAnchor(item, out anchorX, out anchorY))
                    {
                        hasAnchor = true;
                        break;
                    }
                }
            }

            if (hasAnchor)
                candidates.Add(new LabelCandidate(member.ObjectIdentityId, text, anchorX, anchorY));
            else
                noAnchor++;
        }

        var diagnostics = new MapLabelSourceDiagnostics(
            source.Members.Count,
            sources.Count,
            missingDefinition,
            missingName,
            invalidText,
            noAnchor);
        return new MapLabelContent(sources, candidates, diagnostics);
    }

    private static void ValidateRequestAndSources(
        PresentationContext context,
        MapSceneProjectionSourceSnapshot source)
    {
        if (context.SceneAssemblerVersion != PresentationAssemblerVersions.ContentProjection)
            throw new InvalidOperationException("Content projection requires PresentationContext assembler version 3.");
        if (context.WorldStateRevision is not WorldStateRevision.NotEvaluated)
            throw new InvalidOperationException("M1 content projection requires WorldStateRevision.NotEvaluated.");
        if (context.Projection is not ProjectionDefinition.NotConfigured)
            throw new InvalidOperationException("M1 content projection requires ProjectionDefinition.NotConfigured.");
        if (!string.Equals(context.StyleToken, PresentationTokens.BuiltinNeutralStyle, StringComparison.Ordinal))
            throw new InvalidOperationException("M1 content projection requires the approved BuiltinNeutralStyle/v1 palette token.");
        if (!HistoricalTime.Epoch.Equals(context.HistoricalTime))
            throw new InvalidOperationException("HistoricalTime other than Epoch is Unsupported by M1 content projection.");

        if (source.ProjectId == Guid.Empty || source.MapId != context.MapId
            || source.MapInitialStateIdentity.ProjectId != source.ProjectId
            || source.MapInitialStateIdentity.MapId != source.MapId
            || source.MapInitialStateIdentity.RevisionId == Guid.Empty)
            throw new InvalidOperationException("Map Initial State source identity does not match the request Map/Project.");

        if (source.SpatialReferenceIdentity.ProjectId != source.ProjectId
            || source.SpatialReference.ProjectId != source.ProjectId
            || !string.Equals(source.SpatialReferenceIdentity.SpatialReferenceId,
                source.SpatialReference.SpatialReferenceId, StringComparison.Ordinal)
            || source.SpatialReferenceIdentity.DefinitionVersion != source.SpatialReference.DefinitionVersion
            || !string.Equals(source.SpatialReferenceIdentity.DefinitionFingerprint,
                source.SpatialReference.DefinitionFingerprint, StringComparison.Ordinal))
            throw new InvalidOperationException("Spatial Reference source identity does not match its immutable definition snapshot.");

        if (!Guid.TryParseExact(source.MapSpaceId, "D", out var mapSpaceId)
            || mapSpaceId == Guid.Empty
            || !string.Equals(mapSpaceId.ToString("D"), source.MapSpaceId, StringComparison.Ordinal))
            throw new InvalidOperationException("MapSpace identity is not a canonical non-empty GUID.");

        // DESIGN-SCENE r14 §5.4: V1 is an identity Domain→Map coordinate mapping in
        // LocalCartesian / XY / world-unit. Other coordinate semantics need a new contract.
        if (!string.Equals(source.SpatialReference.Kind, "LocalCartesian", StringComparison.Ordinal)
            || !string.Equals(source.SpatialReference.AxisOrder, "XY", StringComparison.Ordinal)
            || !string.Equals(source.SpatialReference.CoordinateUnit, "world-unit", StringComparison.Ordinal)
            || source.SpatialReference.Dimension != 2)
            throw new InvalidOperationException("M1 projection only admits LocalCartesian / XY / world-unit 2D Spatial Reference.");

        // A source with no geometry manifests is still a valid empty content projection;
        // the canonical Map-local Spatial Reference may therefore have no precision profile.
        // Any geometry-bearing source is required to carry one by the Application loader.
        if (source.SpatialReference.PrecisionProfile is { } profile
            && (!string.Equals(profile.AxisOrder, "XY", StringComparison.Ordinal)
                || !string.Equals(profile.CoordinateUnit, "world-unit", StringComparison.Ordinal)))
            throw new InvalidOperationException("Precision profile axis/unit does not match the M1 Map coordinate contract.");
    }

    private static void ValidateLoadedAsset(
        MapSceneProjectionMemberSnapshot member,
        MapSceneGeometryAssetDescriptor descriptor,
        MapSceneLoadedGeometryAsset asset,
        MapSceneProjectionSourceSnapshot source)
    {
        if (asset.ObjectIdentityId != member.ObjectIdentityId
            || !string.Equals(asset.TypeKey, member.TypeKey, StringComparison.Ordinal)
            || asset.Descriptor.GeometryComponentId != descriptor.GeometryComponentId
            || asset.Descriptor.AssetId != descriptor.AssetId
            || !string.Equals(asset.Descriptor.ContentHash, descriptor.ContentHash, StringComparison.Ordinal)
            || asset.Descriptor.ByteLength != descriptor.ByteLength
            || !string.Equals(asset.Descriptor.GeometryRole, descriptor.GeometryRole, StringComparison.Ordinal)
            || !string.Equals(asset.Descriptor.GeometryFamily, descriptor.GeometryFamily, StringComparison.Ordinal)
            || asset.Descriptor.Dimension != descriptor.Dimension
            || !string.Equals(asset.Descriptor.SpatialReferenceId, descriptor.SpatialReferenceId, StringComparison.Ordinal)
            || asset.Descriptor.GeometrySchemaVersion != descriptor.GeometrySchemaVersion
            || !string.Equals(asset.Descriptor.Provenance, descriptor.Provenance, StringComparison.Ordinal)
            || !string.Equals(asset.Descriptor.ValidityMetadata, descriptor.ValidityMetadata, StringComparison.Ordinal)
            || !string.Equals(asset.Descriptor.HashAlgorithm, descriptor.HashAlgorithm, StringComparison.Ordinal)
            || !string.Equals(asset.Descriptor.MediaType, descriptor.MediaType, StringComparison.Ordinal)
            || !string.Equals(asset.Descriptor.FormatVersion, descriptor.FormatVersion, StringComparison.Ordinal)
            || !string.Equals(asset.Descriptor.RelativePath, descriptor.RelativePath, StringComparison.Ordinal))
            throw new InvalidOperationException("Loaded Asset provenance/manifest metadata differs from the immutable source snapshot.");

        if (descriptor.Dimension != 2
            || !string.Equals(descriptor.SpatialReferenceId, source.SpatialReferenceIdentity.SpatialReferenceId, StringComparison.Ordinal)
            || !string.Equals(asset.ValidatedGeometry.Envelope.FormatId, GeometryAssetEnvelope.FormatId, StringComparison.Ordinal)
            || asset.ValidatedGeometry.Envelope.FormatVersion != GeometryAssetEnvelope.CurrentFormatVersion
            || !string.Equals(asset.ValidatedGeometry.Envelope.SpatialReferenceId,
                source.SpatialReferenceIdentity.SpatialReferenceId, StringComparison.Ordinal)
            || !string.Equals(asset.ValidatedGeometry.Envelope.AxisOrder, "XY", StringComparison.Ordinal)
            || !string.Equals(asset.ValidatedGeometry.Envelope.Unit, "world-unit", StringComparison.Ordinal)
            || source.SpatialReference.PrecisionProfile is null
            || !string.Equals(asset.ValidatedGeometry.Envelope.CoordinatePrecisionProfileId,
                source.SpatialReference.PrecisionProfile.ProfileId, StringComparison.Ordinal)
            || !string.Equals(asset.ValidatedGeometry.Envelope.GeometryFamily, descriptor.GeometryFamily, StringComparison.Ordinal)
            || asset.ValidatedGeometry.Envelope.Dimension != 2)
            throw new InvalidOperationException("Validated geometry envelope identity differs from the active Spatial Reference or manifest.");
    }

    private static SceneContentItem CreateItem(
        PresentationContext context,
        MapSceneProjectionSourceSnapshot source,
        MapSceneProjectionMemberSnapshot member,
        MapSceneGeometryAssetDescriptor descriptor,
        MapSceneLoadedGeometryAsset asset)
    {
        var provenance = new SceneItemSource(
            source.MapId,
            member.ObjectIdentityId,
            descriptor.GeometryComponentId,
            source.MapInitialStateIdentity.RevisionId,
            member.TypeKey);

        return member.TypeKey switch
        {
            PoiType when descriptor.GeometryRole == "location" && descriptor.GeometryFamily == "point"
                && asset.ValidatedGeometry.Geometry is ExactPointGeometryPayload point
                => new ScenePointItem(provenance, ConvertPoint(point.Position, source), BuiltinNeutralSceneStyles.PoiPoint),

            RiverType when descriptor.GeometryRole == "centerline"
                && asset.ValidatedGeometry.Geometry is ExactLineStringGeometryPayload line
                    && descriptor.GeometryFamily == "line_string"
                => new SceneLineItem(provenance, new[] { new ScenePolyline(line.Points.Select(point => ConvertPoint(point, source))) },
                    BuiltinNeutralSceneStyles.RiverLine),
            RiverType when descriptor.GeometryRole == "centerline"
                && asset.ValidatedGeometry.Geometry is ExactMultiLineStringGeometryPayload multiLine
                    && descriptor.GeometryFamily == "multi_line_string"
                => new SceneLineItem(provenance,
                    multiLine.Lines.Select(part => new ScenePolyline(part.Select(point => ConvertPoint(point, source)))),
                    BuiltinNeutralSceneStyles.RiverLine),

            LandmassType when descriptor.GeometryRole == "extent"
                && asset.ValidatedGeometry.Geometry is ExactPolygonGeometryPayload polygon
                    && descriptor.GeometryFamily == "polygon"
                => new ScenePolygonItem(provenance, new[] { ConvertPolygon(polygon.Rings, source) },
                    BuiltinNeutralSceneStyles.LandmassPolygon),
            LandmassType when descriptor.GeometryRole == "extent"
                && asset.ValidatedGeometry.Geometry is ExactMultiPolygonGeometryPayload multiPolygon
                    && descriptor.GeometryFamily == "multi_polygon"
                => new ScenePolygonItem(provenance,
                    multiPolygon.Polygons.Select(rings => ConvertPolygon(rings, source)),
                    BuiltinNeutralSceneStyles.LandmassPolygon),

            _ => throw new InvalidOperationException(
                $"Unsupported Object Type/role/family combination: {member.TypeKey}/{descriptor.GeometryRole}/{descriptor.GeometryFamily}."),
        };
    }

    private static ScenePolygonRings ConvertPolygon(
        IReadOnlyList<IReadOnlyList<ExactGeometryPoint>> rings,
        MapSceneProjectionSourceSnapshot source)
        => new(rings.Select(ring => ConvertRing(ring, source)));

    private static SceneRing ConvertRing(IReadOnlyList<ExactGeometryPoint> closedRing, MapSceneProjectionSourceSnapshot source)
    {
        if (closedRing.Count < 4 || closedRing[0] != closedRing[^1])
            throw new InvalidOperationException("Validated polygon ring must have explicit exact closure and at least four coordinates.");
        // Domain envelope validation owns closure. Presentation's ring contract stores it implicitly.
        return new SceneRing(closedRing.Take(closedRing.Count - 1).Select(point => ConvertPoint(point, source)));
    }

    private static ScenePoint ConvertPoint(ExactGeometryPoint point, MapSceneProjectionSourceSnapshot source)
    {
        var result = IdentityProjectionAdapter.Forward(
            source,
            new DomainCoordinate(point.X, point.Y, source.SpatialReferenceIdentity.SpatialReferenceId));
        if (!result.IsValid || result.MapCoordinate is not { } mapCoordinate)
            throw new InvalidOperationException(result.Failure ?? "Identity projection rejected the Domain coordinate.");
        return mapCoordinate;
    }
}
