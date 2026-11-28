using System;
using WorldView.Domain.Assets;
using WorldView.Domain.Geometry;
using WorldView.Domain.Maps;
using WorldView.Domain.Persistence;
using WorldView.Domain.Registry;

namespace WorldView.Domain.Objects;

/// <summary>
/// FOUNDATION-01C-R1 — the Core Domain formal-insertion gate for first-slice authoring types.
/// POI/River/Landmass may not enter formal Object state without a Map registration, a complete
/// required-geometry Initial Membership, a Map Spatial Reference with a precision profile, and a
/// verified same-Project Core Asset matching every manifest hash. This is enforced at
/// <see cref="ObjectCreationService.InsertObject"/>; the SQLite adapter independently re-reads
/// and re-validates the same facts inside the committing transaction.
/// </summary>
public static class FirstSliceGeometryInsertionGate
{
    /// <summary>Reject incomplete first-slice insertion intent before any formal write is planned.</summary>
    public static void Validate(
        ICoreDomainDatabase database,
        Guid projectId,
        ObjectTypeDescriptor descriptor,
        MapObjectRegistration? registration,
        InitialObjectMembership? membership)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(descriptor);

        if (!FirstSliceGeometryRoles.IsFirstSliceType(descriptor.TypeKey))
        {
            return;
        }

        if (registration is null)
        {
            throw new CoreDomainConflictException(
                $"Object Type \"{descriptor.TypeKey}\" 的首批 authoring 必须同时提供 Map Registration，拒绝正式插入。");
        }

        if (membership is null)
        {
            throw new CoreDomainConflictException(
                $"Object Type \"{descriptor.TypeKey}\" 的首批 authoring 必须一步到位提供 Initial State geometry membership，拒绝创建 geometry-less 正式 Object。");
        }

        var map = database.FindMap(projectId, registration.MapId)
            ?? throw new CoreDomainConflictException(
                $"目标 Map {registration.MapId} 不存在或不属于项目 {projectId}，拒绝 first-slice geometry publication。");

        var spatialReferenceId = map.SpatialReferenceId;
        if (string.IsNullOrWhiteSpace(spatialReferenceId))
        {
            throw new CoreDomainConflictException(
                $"Map {map.MapId} 未绑定 Spatial Reference，拒绝 first-slice geometry publication。");
        }

        var spatialReference = database.FindSpatialReferenceDefinition(projectId, spatialReferenceId)
            ?? throw new CoreDomainDataException(
                $"Map {map.MapId} 绑定的 Spatial Reference {spatialReferenceId} 不存在（数据损坏）。");
        GeometryPublicationPrecisionGate.RequireProfile(spatialReference);

        var manifests = GeometryComponentManifestReader.Read(membership.MembershipPayloadJson);
        FirstSliceGeometryRoles.ValidateFirstSliceManifests(descriptor, manifests);

        foreach (var manifest in manifests)
        {
            if (!string.Equals(manifest.SpatialReferenceId, spatialReferenceId, StringComparison.Ordinal))
            {
                throw new CoreDomainConflictException(
                    $"Geometry Component {manifest.GeometryComponentId:D} 的 spatial_reference_id "
                    + $"\"{manifest.SpatialReferenceId}\" 与 Map {map.MapId} 的 Spatial Reference "
                    + $"\"{spatialReferenceId}\" 不一致，拒绝 first-slice geometry publication。");
            }

            var asset = database.FindAsset(projectId, manifest.AssetId)
                ?? throw new CoreDomainConflictException(
                    $"Asset {manifest.AssetId:D} 不存在或不属于 Project {projectId}，拒绝 first-slice geometry publication。");

            if (asset.IntegrityState != AssetIntegrityState.Verified)
            {
                throw new CoreDomainConflictException(
                    $"Asset {manifest.AssetId:D} integrity_state 为 {asset.IntegrityState}；只有 Verified Core Asset 可进入 first-slice 正式插入。");
            }

            string assetContentHash;
            try
            {
                assetContentHash = AssetRules.NormalizeContentHash(asset.ContentHash);
            }
            catch (ArgumentException ex)
            {
                throw new CoreDomainDataException(
                    $"Asset {manifest.AssetId:D} 的 content_hash 格式非法（数据损坏）。", ex);
            }

            var manifestContentHash = AssetRules.NormalizeContentHash(manifest.ContentHash);
            if (!string.Equals(assetContentHash, manifestContentHash, StringComparison.Ordinal))
            {
                throw new CoreDomainConflictException(
                    $"Asset {manifest.AssetId:D} 的 content_hash 与 Geometry Component "
                    + $"{manifest.GeometryComponentId:D} 不一致，拒绝 first-slice geometry publication。");
            }
        }
    }
}
