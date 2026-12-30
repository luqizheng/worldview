using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using WorldView.Application.Abstractions;
using WorldView.Domain.Assets;
using WorldView.Domain.Geometry;
using WorldView.Domain.Maps;
using WorldView.Domain.Objects;
using WorldView.Domain.Persistence;
using WorldView.Domain.Registry;

namespace WorldView.Application.UseCases;

/// <summary>Authoritative editing capability summary for the Map Editor surface.</summary>
public sealed record MapEditingReadiness(
    bool HasDeclaredExtent,
    bool HasPrecisionProfile,
    int MemberCount,
    bool CanUndo,
    bool CanRedo,
    MapExtent? Extent)
{
    public bool IsReady => HasDeclaredExtent && HasPrecisionProfile;
}

/// <summary>Read-only identity and editable definition projection for the inspector.</summary>
public sealed record MapObjectEditInfo(
    Guid ObjectIdentityId,
    string TypeKey,
    string CanonicalName,
    bool IsPoint);

/// <summary>Created point identity and authoritative coordinates.</summary>
public sealed record CreatedMapPoint(Guid ObjectIdentityId, decimal X, decimal Y);

/// <summary>Renamed object identity and normalized canonical name.</summary>
public sealed record RenamedMapObject(Guid ObjectIdentityId, string CanonicalName);

/// <summary>
/// Formal Application boundary for the minimal manual Map Editor vertical slice:
/// initialize a blank Map for authoring (default extent + precision profile), create points,
/// move points (new immutable geometry Asset under the same component identity), delete an
/// object from the active Initial State revision, and move the authoritative cursor for
/// Undo/Redo. All writes remain Domain-authoritative through Initial State revisions and
/// Asset publication evidence; no table is written directly.
/// </summary>
public sealed class MapEditingUseCase(
    ICoreDomainDatabase database,
    IAssetStore assetStore,
    TimeProvider? timeProvider = null)
{
    /// <summary>Default extent used only when the user explicitly initializes a blank Map.</summary>
    public static readonly MapExtent DefaultExtent = new(-1000m, -1000m, 1000m, 1000m);

    /// <summary>Smallest meaningful feature size used by the explicit blank-Map initialization.</summary>
    public const decimal DefaultSmallestMeaningfulFeatureSize = 1m;

    public const string PointTypeKey = FirstSliceGeometryRoles.PointOfInterest;
    public const string PointGeometryRole = "location";
    public const string PointGeometryFamily = "point";

    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    private long NowUtcMs => _timeProvider.GetUtcNow().ToUnixTimeMilliseconds();

    /// <summary>Read editing readiness without mutating the Map.</summary>
    public MapEditingReadiness ReadReadiness(Guid projectId, Guid mapId)
    {
        var state = MapInitialStateService.ReadActiveState(database, projectId, mapId);
        var hasProfile = HasPrecisionProfile(projectId, mapId, state);
        return new MapEditingReadiness(
            state.Snapshot.Extent is not null,
            hasProfile,
            state.Snapshot.Members.Count,
            state.Snapshot.Revision.ParentRevisionId is not null,
            state.RedoChildren.Count > 0,
            state.Snapshot.Extent);
    }

    /// <summary>
    /// Explicit initialization of an empty Map for authoring. Declares the default extent when
    /// absent, then installs the precision profile through the formal Profile Adoption path.
    /// Existing extent/profile facts are never overwritten.
    /// </summary>
    public async Task<MapEditingReadiness> InitializeForAuthoringAsync(
        Guid projectId,
        Guid mapId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var state = MapInitialStateService.ReadActiveState(database, projectId, mapId);
        if (state.Snapshot.Members.Count > 0)
        {
            throw new CoreDomainConflictException(
                "地图已有内容，不能再用空白地图的默认范围初始化；当前仅支持初始化空白地图。");
        }

        if (state.Snapshot.Extent is null)
        {
            state = MapInitialStateService.DeclareMapExtent(
                database,
                projectId,
                mapId,
                state.Cursor.ActiveRevisionId,
                state.Cursor.CursorVersion,
                DefaultExtent,
                NowUtcMs);
        }

        if (!HasPrecisionProfile(projectId, mapId, state))
        {
            MapSpatialReferenceService.AdoptDefinition(
                database,
                new MapSpatialReferenceAdoptionRequest
                {
                    ProjectId = projectId,
                    MapId = mapId,
                    SmallestMeaningfulFeatureSize = DefaultSmallestMeaningfulFeatureSize,
                    NowUtcMs = NowUtcMs,
                });
        }

        return await Task.FromResult(ReadReadiness(projectId, mapId)).ConfigureAwait(false);
    }

    /// <summary>Create one point_of_interest with a user-visible default name at world coordinates.</summary>
    public async Task<CreatedMapPoint> CreatePointAsync(
        Guid projectId,
        Guid mapId,
        decimal x,
        decimal y,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var state = MapInitialStateService.ReadActiveState(database, projectId, mapId);
        if (state.Snapshot.Extent is not { } extent || !HasPrecisionProfile(projectId, mapId, state))
        {
            throw new CoreDomainConflictException("地图尚未初始化编辑范围与精度配置，请先初始化编辑范围。");
        }

        var spatialReference = RequireSpatialReference(projectId, mapId);
        var profile = spatialReference.PrecisionProfile
            ?? throw new CoreDomainConflictException(GeometryPublicationPrecisionGate.MissingProfileMessage);
        x = QuantizeCoordinate(x, profile);
        y = QuantizeCoordinate(y, profile);
        if (!IsInsideExtent(extent, x, y))
        {
            throw new CoreDomainConflictException(
                $"点位 ({x}, {y}) 超出地图范围 [{extent.MinX}, {extent.MinY}] - [{extent.MaxX}, {extent.MaxY}]。");
        }

        var canonicalName = NextPointName(projectId, state);
        var definitionJson = JsonSerializer.Serialize(new
        {
            canonical_name = canonicalName,
            poi_category = "natural_feature",
        });

        var author = new AuthorFirstSliceGeometryUseCase(database, assetStore, _timeProvider);
        var envelopeBytes = BuildEnvelopeBytes(projectId, mapId, state, PointGeometryFamily, new[] { x, y });
        var result = await author.ExecuteAsync(
            new AuthorFirstSliceGeometryRequest
            {
                ProjectId = projectId,
                MapId = mapId,
                Object = new FirstSliceGeometryAuthoringInput
                {
                    TypeKey = PointTypeKey,
                    DefinitionPayloadJson = definitionJson,
                    Components = new[]
                    {
                        new FirstSliceGeometryComponentInput
                        {
                            GeometryComponentId = GeometryRules.NewComponentId(),
                            GeometryRole = PointGeometryRole,
                            GeometryFamily = PointGeometryFamily,
                            EnvelopeBytes = envelopeBytes,
                        },
                    },
                },
            },
            cancellationToken).ConfigureAwait(false);

        return new CreatedMapPoint(result.ObjectIdentityId, x, y);
    }

    /// <summary>
    /// Move a point by publishing a new immutable geometry Asset under the existing component
    /// identity and appending one complete Initial State revision.
    /// </summary>
    public async Task MovePointAsync(
        Guid projectId,
        Guid mapId,
        Guid objectIdentityId,
        decimal x,
        decimal y,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var state = MapInitialStateService.ReadActiveState(database, projectId, mapId);
        var extent = state.Snapshot.Extent
            ?? throw new CoreDomainConflictException("地图尚未声明范围，无法移动点位。");
        if (!HasPrecisionProfile(projectId, mapId, state))
        {
            throw new CoreDomainConflictException("地图尚未安装空间精度配置，无法移动点位。");
        }

        var spatialReference = RequireSpatialReference(projectId, mapId);
        var profile = spatialReference.PrecisionProfile
            ?? throw new CoreDomainConflictException(GeometryPublicationPrecisionGate.MissingProfileMessage);
        x = QuantizeCoordinate(x, profile);
        y = QuantizeCoordinate(y, profile);
        if (!IsInsideExtent(extent, x, y))
        {
            throw new CoreDomainConflictException(
                $"点位 ({x}, {y}) 超出地图范围 [{extent.MinX}, {extent.MinY}] - [{extent.MaxX}, {extent.MaxY}]。");
        }

        var target = state.Snapshot.Members.FirstOrDefault(m => m.ObjectIdentityId == objectIdentityId)
            ?? throw new CoreDomainConflictException($"对象 {objectIdentityId} 不在当前地图的初始状态中。");
        var identity = database.FindObject(projectId, objectIdentityId)
            ?? throw new CoreDomainConflictException($"对象 {objectIdentityId} 不存在。");
        var type = database.FindObjectType(projectId, identity.ObjectTypeId)
            ?? throw new CoreDomainDataException($"对象 {objectIdentityId} 引用的 Object Type 不存在。");
        if (!string.Equals(type.TypeKey, PointTypeKey, StringComparison.Ordinal))
        {
            throw new CoreDomainConflictException("当前最小编辑器仅支持移动点对象（point_of_interest）。");
        }

        var manifests = GeometryComponentManifestReader.Read(target.MembershipPayloadJson);
        var pointManifest = manifests.SingleOrDefault(m =>
            string.Equals(m.GeometryFamily, PointGeometryFamily, StringComparison.Ordinal))
            ?? throw new CoreDomainConflictException("点对象缺少可移动的点几何组件。");

        var envelopeBytes = BuildEnvelopeBytes(projectId, mapId, state, PointGeometryFamily, new[] { x, y });
        var (assetId, contentHash) = await PublishEnvelopeAssetAsync(
            projectId, envelopeBytes, spatialReference, pointManifest, cancellationToken).ConfigureAwait(false);

        var updatedMembershipJson = RewritePointMembership(
            target.MembershipPayloadJson, pointManifest.GeometryComponentId, assetId, contentHash);
        var writes = state.Snapshot.Members.Select(m => new InitialObjectWrite
        {
            ObjectIdentityId = m.ObjectIdentityId,
            MembershipPayloadJson = m.ObjectIdentityId == objectIdentityId
                ? updatedMembershipJson
                : m.MembershipPayloadJson,
            PlacementPayloadJson = m.PlacementPayloadJson,
            PlacementSchemaVersion = m.PlacementSchemaVersion,
        }).ToArray();

        MapInitialStateService.AppendRevision(
            database,
            projectId,
            mapId,
            state.Cursor.ActiveRevisionId,
            state.Cursor.CursorVersion,
            writes,
            NowUtcMs);
    }

    /// <summary>Delete an object from the active Initial State revision (revision history remains).</summary>
    public Task DeleteObjectAsync(
        Guid projectId,
        Guid mapId,
        Guid objectIdentityId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var state = MapInitialStateService.ReadActiveState(database, projectId, mapId);
        if (!state.Snapshot.Members.Any(m => m.ObjectIdentityId == objectIdentityId))
        {
            throw new CoreDomainConflictException($"对象 {objectIdentityId} 不在当前地图的初始状态中，无法删除。");
        }

        var writes = state.Snapshot.Members
            .Where(m => m.ObjectIdentityId != objectIdentityId)
            .Select(m => new InitialObjectWrite
            {
                ObjectIdentityId = m.ObjectIdentityId,
                MembershipPayloadJson = m.MembershipPayloadJson,
                PlacementPayloadJson = m.PlacementPayloadJson,
                PlacementSchemaVersion = m.PlacementSchemaVersion,
            })
            .ToArray();

        MapInitialStateService.AppendRevision(
            database,
            projectId,
            mapId,
            state.Cursor.ActiveRevisionId,
            state.Cursor.CursorVersion,
            writes,
            NowUtcMs);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Edit the current Object Definition's canonical_name through the formal CAS definition
    /// service while preserving all unrelated descriptor fields. Definition edits are
    /// retroactive current-definition changes and therefore are not part of Initial State
    /// revision Undo/Redo history.
    /// </summary>
    public Task<RenamedMapObject> RenameObjectAsync(
        Guid projectId,
        Guid mapId,
        Guid objectIdentityId,
        string newCanonicalName,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var name = (newCanonicalName ?? string.Empty).Trim();
        if (name.Length == 0)
        {
            throw new CoreDomainConflictException("对象名称不能为空。");
        }

        var state = MapInitialStateService.ReadActiveState(database, projectId, mapId);
        if (!state.Snapshot.Members.Any(m => m.ObjectIdentityId == objectIdentityId))
        {
            throw new CoreDomainConflictException($"对象 {objectIdentityId} 不在当前地图的初始状态中，无法重命名。");
        }

        var definition = database.ReadObjectDefinition(projectId, objectIdentityId)
            ?? throw new CoreDomainConflictException($"对象 {objectIdentityId} 缺少当前定义，无法重命名。");
        var root = JsonNode.Parse(definition.DefinitionPayloadJson) as JsonObject
            ?? throw new CoreDomainDataException("Object Definition payload 必须为 JSON object。");
        root["canonical_name"] = name;
        ObjectDefinitionService.EditDefinition(
            database,
            projectId,
            objectIdentityId,
            definition.DefinitionHash,
            root.ToJsonString(),
            definition.DefinitionSchemaVersion,
            NowUtcMs);
        return Task.FromResult(new RenamedMapObject(objectIdentityId, name));
    }

    public Task UndoAsync(
        Guid projectId,
        Guid mapId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var state = MapInitialStateService.ReadActiveState(database, projectId, mapId);
        if (state.Snapshot.Revision.ParentRevisionId is null)
        {
            throw new CoreDomainConflictException("没有可撤销的操作。");
        }

        MapInitialStateService.Undo(
            database,
            projectId,
            mapId,
            state.Cursor.ActiveRevisionId,
            state.Cursor.CursorVersion,
            NowUtcMs);
        return Task.CompletedTask;
    }

    public Task RedoAsync(
        Guid projectId,
        Guid mapId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var state = MapInitialStateService.ReadActiveState(database, projectId, mapId);
        if (state.RedoChildren.Count == 0)
        {
            throw new CoreDomainConflictException("没有可重做的操作。");
        }

        MapInitialStateService.Redo(
            database,
            projectId,
            mapId,
            state.Cursor.ActiveRevisionId,
            state.Cursor.CursorVersion,
            childRevisionId: null,
            NowUtcMs);
        return Task.CompletedTask;
    }

    /// <summary>Read inspector fields for a currently active member; null when it is not present.</summary>
    public MapObjectEditInfo? ReadObjectInfo(Guid projectId, Guid mapId, Guid objectIdentityId)
    {
        var state = MapInitialStateService.ReadActiveState(database, projectId, mapId);
        if (!state.Snapshot.Members.Any(m => m.ObjectIdentityId == objectIdentityId))
        {
            return null;
        }

        var identity = database.FindObject(projectId, objectIdentityId);
        var type = identity is null ? null : database.FindObjectType(projectId, identity.ObjectTypeId);
        var definition = database.ReadObjectDefinition(projectId, objectIdentityId);
        var name = ReadCanonicalName(definition?.DefinitionPayloadJson);
        return new MapObjectEditInfo(
            objectIdentityId,
            type?.TypeKey ?? "unknown",
            name ?? "（未命名）",
            string.Equals(type?.TypeKey, PointTypeKey, StringComparison.Ordinal));
    }

    private string NextPointName(Guid projectId, MapInitialStateRevisionState state)
    {
        var existing = new HashSet<string>(StringComparer.Ordinal);
        foreach (var member in state.Snapshot.Members)
        {
            var definition = database.ReadObjectDefinition(projectId, member.ObjectIdentityId);
            if (ReadCanonicalName(definition?.DefinitionPayloadJson) is { Length: > 0 } name)
            {
                existing.Add(name);
            }
        }

        for (var number = 1; ; number++)
        {
            var candidate = $"Point {number}";
            if (!existing.Contains(candidate))
            {
                return candidate;
            }
        }
    }

    private static string? ReadCanonicalName(string? definitionPayloadJson)
    {
        if (string.IsNullOrWhiteSpace(definitionPayloadJson))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(definitionPayloadJson);
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("canonical_name", out var value)
                && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private bool HasPrecisionProfile(Guid projectId, Guid mapId, MapInitialStateRevisionState state)
    {
        var map = database.FindMap(projectId, mapId);
        if (map?.SpatialReferenceId is not { Length: > 0 } spatialReferenceId)
        {
            return false;
        }

        var definition = database.FindSpatialReferenceDefinition(projectId, spatialReferenceId);
        return definition?.PrecisionProfile is not null;
    }

    private SpatialReferenceDefinitionRecord RequireSpatialReference(Guid projectId, Guid mapId)
    {
        var map = database.FindMap(projectId, mapId)
            ?? throw new CoreDomainConflictException($"Map {mapId} 不存在或不属于 Project {projectId}。");
        if (string.IsNullOrWhiteSpace(map.SpatialReferenceId))
        {
            throw new CoreDomainConflictException($"Map {mapId} 未绑定 Spatial Reference。");
        }

        var spatialReference = database.FindSpatialReferenceDefinition(projectId, map.SpatialReferenceId)
            ?? throw new CoreDomainDataException($"Map {mapId} 绑定的 Spatial Reference 不存在。");
        GeometryPublicationPrecisionGate.RequireProfile(spatialReference);
        return spatialReference;
    }

    private byte[] BuildEnvelopeBytes(
        Guid projectId,
        Guid mapId,
        MapInitialStateRevisionState state,
        string geometryFamily,
        decimal[] pointBody)
    {
        var spatialReference = RequireSpatialReference(projectId, mapId);
        var profile = spatialReference.PrecisionProfile
            ?? throw new CoreDomainConflictException(GeometryPublicationPrecisionGate.MissingProfileMessage);
        var json = JsonSerializer.Serialize(new
        {
            format_id = GeometryAssetEnvelope.FormatId,
            format_version = GeometryAssetEnvelope.CurrentFormatVersion,
            spatial_reference_id = spatialReference.SpatialReferenceId,
            axis_order = spatialReference.AxisOrder.ToString(),
            unit = spatialReference.CoordinateUnit,
            coordinate_precision_profile_id = profile.ProfileId,
            geometry_family = geometryFamily,
            dimension = GeometryRules.SupportedDimension,
            body = pointBody,
        });
        return Encoding.UTF8.GetBytes(json);
    }

    private async Task<(Guid AssetId, string ContentHash)> PublishEnvelopeAssetAsync(
        Guid projectId,
        byte[] envelopeBytes,
        SpatialReferenceDefinitionRecord spatialReference,
        GeometryComponentManifest component,
        CancellationToken cancellationToken)
    {
        var profile = spatialReference.PrecisionProfile
            ?? throw new CoreDomainConflictException(GeometryPublicationPrecisionGate.MissingProfileMessage);
        var declaredProof = GeometryEnvelopeValidator.Validate(envelopeBytes, profile);
        RequireProofMatchesIntent(declaredProof, spatialReference, spatialReference.SpatialReferenceId, component);

        var contentHash = AssetRules.Sha256Hex(envelopeBytes);
        var put = await assetStore.PutAsync(
            new MemoryStream(envelopeBytes, writable: false), cancellationToken).ConfigureAwait(false);
        if (!put.Success || !string.Equals(put.ContentHash, contentHash, StringComparison.Ordinal))
        {
            throw new CoreDomainConflictException(
                $"IAssetStore.PutAsync 未返回与本地计算一致的 SHA-256：{put.Diagnostic ?? "hash mismatch"}");
        }

        byte[] publishedBytes;
        await using (var published = await assetStore.OpenReadAsync(contentHash, cancellationToken).ConfigureAwait(false))
        {
            if (published is null)
            {
                throw new CoreDomainDataException($"Asset {contentHash} 已登记但字节不可读取（Asset Store 数据损坏）。");
            }

            using var buffer = new MemoryStream();
            await published.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
            publishedBytes = buffer.ToArray();
        }

        var digest = await AssetByteDigest.MeasureAsync(
            new MemoryStream(publishedBytes, writable: false), cancellationToken).ConfigureAwait(false);
        if (!string.Equals(digest.ContentHash, contentHash, StringComparison.Ordinal)
            || digest.ByteLength != envelopeBytes.LongLength)
        {
            throw new CoreDomainDataException($"Asset {contentHash} 的回读字节摘要与发布输入不一致。");
        }

        var proof = GeometryEnvelopeValidator.Validate(publishedBytes, profile);
        RequireProofMatchesIntent(proof, spatialReference, spatialReference.SpatialReferenceId, component);
        var nowUtcMs = NowUtcMs;
        var asset = database.FindAssetByContentHash(projectId, "sha-256", contentHash)
            ?? AssetService.RegisterAsset(
                database, projectId, Guid.NewGuid(), contentHash,
                digest.ByteLength, "application/json", "1", nowUtcMs);
        database.MarkAssetVerified(projectId, asset.AssetId, digest, nowUtcMs);
        database.RecordAssetEnvelopeValidation(projectId, asset.AssetId, proof, nowUtcMs);
        return (asset.AssetId, contentHash);
    }

    private static void RequireProofMatchesIntent(
        EnvelopeValidationProof proof,
        SpatialReferenceDefinitionRecord spatialReference,
        string mapSpatialReferenceId,
        GeometryComponentManifest component)
    {
        if (!string.Equals(proof.GeometryFamily, component.GeometryFamily, StringComparison.Ordinal))
        {
            throw new CoreDomainConflictException(
                $"envelope geometry_family \"{proof.GeometryFamily}\" 与声明的 \"{component.GeometryFamily}\" 不一致。");
        }

        if (!string.Equals(proof.SpatialReferenceId, mapSpatialReferenceId, StringComparison.Ordinal))
        {
            throw new CoreDomainConflictException(
                $"envelope spatial_reference_id \"{proof.SpatialReferenceId}\" 与 Map Spatial Reference "
                + $"\"{mapSpatialReferenceId}\" 不一致。");
        }

        if (!string.Equals(proof.AxisOrder, spatialReference.AxisOrder.ToString(), StringComparison.Ordinal))
        {
            throw new CoreDomainConflictException("envelope axis_order 与 Map Spatial Reference 不一致。");
        }

        if (!string.Equals(proof.Unit, spatialReference.CoordinateUnit, StringComparison.Ordinal))
        {
            throw new CoreDomainConflictException("envelope unit 与 Map Spatial Reference coordinate_unit 不一致。");
        }

        var profile = spatialReference.PrecisionProfile
            ?? throw new CoreDomainConflictException(GeometryPublicationPrecisionGate.MissingProfileMessage);
        if (!string.Equals(proof.CoordinatePrecisionProfileId, profile.ProfileId, StringComparison.Ordinal))
        {
            throw new CoreDomainConflictException("envelope coordinate_precision_profile_id 与 Spatial Reference precision profile 不一致。");
        }
    }

    private static string RewritePointMembership(
        string membershipPayloadJson,
        Guid geometryComponentId,
        Guid assetId,
        string contentHash)
    {
        var root = JsonNode.Parse(membershipPayloadJson) as JsonObject
            ?? throw new CoreDomainDataException("Initial State membership payload 必须为 JSON object。");
        var components = root[GeometryComponentManifestReader.FieldName] as JsonArray
            ?? throw new CoreDomainDataException("点对象 membership 缺少 geometry_components。");
        JsonObject? updated = null;
        foreach (var node in components)
        {
            if (node is not JsonObject item)
            {
                continue;
            }

            if (Guid.TryParse(item["geometry_component_id"]?.GetValue<string>(), out var componentId)
                && componentId == geometryComponentId)
            {
                updated = item;
                break;
            }
        }

        if (updated is null)
        {
            throw new CoreDomainDataException($"membership 中找不到几何组件 {geometryComponentId:D}。");
        }

        updated["asset_id"] = assetId.ToString("D");
        updated["content_hash"] = contentHash;
        return CanonicalJson.Canonicalize(root.ToJsonString());
    }

    /// <summary>Snap an authored coordinate to the Map precision profile's decimal grid.</summary>
    public static decimal QuantizeCoordinate(decimal value, CoordinatePrecisionProfileRecord profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var decimalPlaces = ExactGeometryCoordinates.ParseDecimalPlaces(profile.NumericRepresentation);
        var rounded = decimal.Round(value, decimalPlaces, profile.RoundingMode);
        ExactGeometryCoordinates.RequireWithinConversionBudget(
            rounded, decimalPlaces, profile.MaximumAbsoluteQuantizationError);
        return rounded;
    }

    private static bool IsInsideExtent(MapExtent extent, decimal x, decimal y)
        => x >= extent.MinX && x <= extent.MaxX && y >= extent.MinY && y <= extent.MaxY;
}