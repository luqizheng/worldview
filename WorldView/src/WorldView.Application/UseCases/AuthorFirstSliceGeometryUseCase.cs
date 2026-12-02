using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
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

/// <summary>
/// One input geometry component for FOUNDATION-01C first-slice authoring. The envelope bytes
/// are published once through <see cref="IAssetStore"/>; the component identity is generated
/// by the caller (Domain <see cref="GeometryRules.NewComponentId"/> is the intended source).
/// </summary>
public sealed record FirstSliceGeometryComponentInput
{
    public required Guid GeometryComponentId { get; init; }
    public required string GeometryRole { get; init; }
    public required string GeometryFamily { get; init; }
    public required byte[] EnvelopeBytes { get; init; }
    public string? ProvenanceJson { get; init; }
    public string? ValidityMetadataJson { get; init; }
}

/// <summary>A complete first-slice Object authoring intent (one-step, geometry included).</summary>
public sealed record FirstSliceGeometryAuthoringInput
{
    public required string TypeKey { get; init; }
    public required string DefinitionPayloadJson { get; init; }
    public required IReadOnlyList<FirstSliceGeometryComponentInput> Components { get; init; }
    public string? ReservationRequestKey { get; init; }
    public Guid? ReuseReservationId { get; init; }
}

public sealed record AuthorFirstSliceGeometryRequest
{
    public required Guid ProjectId { get; init; }
    public required Guid MapId { get; init; }
    public required FirstSliceGeometryAuthoringInput Object { get; init; }
}

/// <summary>Immutable result of a successful one-step geometry publication.</summary>
public sealed record AuthorFirstSliceGeometryResult
{
    public required Guid ObjectIdentityId { get; init; }
    public required Guid RevisionId { get; init; }
    public required IReadOnlyList<Guid> AssetIds { get; init; }
}

/// <summary>
/// FOUNDATION-01C §3.7 orchestration. All file I/O, geometry validation, hashing and Asset
/// metadata work happen outside the final SQLite revision transaction. The final Domain
/// publication call remains the only writer of revision/member/link/cursor state; this use
/// case never writes Core Domain tables directly.
/// </summary>
public sealed class AuthorFirstSliceGeometryUseCase(
    ICoreDomainDatabase database,
    IAssetStore assetStore,
    TimeProvider? timeProvider = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<AuthorFirstSliceGeometryResult> ExecuteAsync(
        AuthorFirstSliceGeometryRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Object);
        var nowUtcMs = _timeProvider.GetUtcNow().ToUnixTimeMilliseconds();
        var input = request.Object;

        var descriptor = ObjectTypeRegistry.Require(input.TypeKey);
        var requiredRole = FirstSliceGeometryRoles.RequireRequiredRole(input.TypeKey);
        var roleDeclaration = descriptor.FindGeometryRole(requiredRole)
            ?? throw new CoreDomainDataException(
                $"descriptor \"{input.TypeKey}\" 缺少 required role \"{requiredRole}\"（数据损坏）。");

        var map = database.FindMap(request.ProjectId, request.MapId)
            ?? throw new CoreDomainConflictException(
                $"Map {request.MapId} 不存在或不属于 Project {request.ProjectId}。");
        var spatialReferenceId = map.SpatialReferenceId
            ?? throw new CoreDomainConflictException(
                $"Map {request.MapId} 未绑定 Spatial Reference，拒绝 geometry publication。");
        var spatialReference = database.FindSpatialReferenceDefinition(request.ProjectId, spatialReferenceId)
            ?? throw new CoreDomainDataException(
                $"Map {request.MapId} 绑定的 Spatial Reference {spatialReferenceId} 不存在（数据损坏）。");
        GeometryPublicationPrecisionGate.RequireProfile(spatialReference);

        if (input.Components.Count == 0)
        {
            throw new CoreDomainConflictException("first-slice authoring 必须提供完整 required geometry component。");
        }

        var manifests = new List<object>(input.Components.Count);
        var assetIds = new List<Guid>(input.Components.Count);
        foreach (var component in input.Components)
        {
            if (!string.Equals(component.GeometryRole, requiredRole, StringComparison.Ordinal))
            {
                throw new CoreDomainConflictException(
                    $"first-slice authoring 只接受 required role \"{requiredRole}\"；收到 \"{component.GeometryRole}\"。");
            }

            if (!roleDeclaration.Families.Contains(component.GeometryFamily, StringComparer.Ordinal))
            {
                throw new CoreDomainConflictException(
                    $"geometry family \"{component.GeometryFamily}\" 不在 role \"{requiredRole}\" 的声明 families 内。");
            }

            // Fail before publishing anything: invalid envelope bytes must never reach the
            // Asset Store. The proof is recomputed from the read-back bytes below.
            // PA-05：可信 Profile 来自 Map 绑定的 Spatial Reference（RequireProfile 已保证非空）。
            var declaredProof = GeometryEnvelopeValidator.Validate(component.EnvelopeBytes, spatialReference.PrecisionProfile!);
            RequireProofMatchesIntent(declaredProof, component, spatialReference, spatialReferenceId);

            var contentHash = AssetRules.Sha256Hex(component.EnvelopeBytes);
            var put = await assetStore.PutAsync(
                new MemoryStream(component.EnvelopeBytes, writable: false), cancellationToken).ConfigureAwait(false);
            if (!put.Success || !string.Equals(put.ContentHash, contentHash, StringComparison.Ordinal))
            {
                throw new CoreDomainConflictException(
                    $"IAssetStore.PutAsync 未返回与本地计算一致的 SHA-256：{put.Diagnostic ?? "hash mismatch"}");
            }

            // Read back the actual published bytes: the digest and the envelope proof must both
            // come from what is stored, not from the caller's input buffer.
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
                || digest.ByteLength != component.EnvelopeBytes.LongLength)
            {
                throw new CoreDomainDataException($"Asset {contentHash} 的回读字节摘要与发布输入不一致。");
            }

            // FOUNDATION-01C-R2 §4.3: semantic envelope validation is a separate fact from byte
            // integrity. The recorded proof is produced from the actual published bytes (the
            // read-back digest already proved they equal the input hash), then persisted through
            // the Core Asset evidence API; it is never accepted from a caller.
            var proof = GeometryEnvelopeValidator.Validate(publishedBytes, spatialReference.PrecisionProfile!);
            if (!string.Equals(proof.ContentHash, declaredProof.ContentHash, StringComparison.Ordinal))
            {
                throw new CoreDomainDataException(
                    $"Asset {contentHash} 的回读 envelope content hash 与发布输入不一致。");
            }

            RequireProofMatchesIntent(proof, component, spatialReference, spatialReferenceId);

            var asset = database.FindAssetByContentHash(request.ProjectId, "sha-256", contentHash)
                ?? AssetService.RegisterAsset(
                    database, request.ProjectId, Guid.NewGuid(), contentHash,
                    digest.ByteLength, "application/json", "1", nowUtcMs);
            database.MarkAssetVerified(request.ProjectId, asset.AssetId, digest, nowUtcMs);
            database.RecordAssetEnvelopeValidation(request.ProjectId, asset.AssetId, proof, nowUtcMs);

            assetIds.Add(asset.AssetId);
            manifests.Add(new
            {
                geometry_component_id = component.GeometryComponentId.ToString("D"),
                geometry_role = component.GeometryRole,
                geometry_family = component.GeometryFamily,
                dimension = GeometryRules.SupportedDimension,
                coordinate_context_id = spatialReference.SpatialReferenceId,
                child_context = new { },
                asset_id = asset.AssetId.ToString("D"),
                content_hash = contentHash,
                spatial_reference_id = spatialReference.SpatialReferenceId,
                geometry_schema_version = 1,
                provenance = component.ProvenanceJson ?? """{"source_kind":"authored"}""",
                validity_metadata = component.ValidityMetadataJson
                    ?? """{"status":"valid","validation_profile_id":"v1","issue_codes":[]}""",
            });
        }

        var membershipJson = CanonicalJson.Canonicalize(JsonSerializer.Serialize(
            new { geometry_components = manifests }));
        var reservationId = await Task.FromResult(ResolveReservation(request, nowUtcMs)).ConfigureAwait(false);
        var bound = ReuseBoundReservation(request.ProjectId, reservationId)
            ?? ObjectIdReservationService.Bind(
                database, request.ProjectId, reservationId,
                ObjectSharingScope.MapLocal, request.MapId, nowUtcMs);
        var objectIdentityId = bound.ObjectIdentityId!.Value;
        if (objectIdentityId == Guid.Empty)
        {
            throw new CoreDomainDataException("Bound reservation 缺少 Object identity（数据损坏）。");
        }

        ObjectCreationService.InsertObject(
            database,
            request.ProjectId,
            reservationId,
            new ObjectDefinitionRecord
            {
                ProjectId = request.ProjectId,
                ObjectIdentityId = objectIdentityId,
                DefinitionSchemaVersion = BuiltinObjectTypes.DescriptorSchemaVersion,
                DefinitionPayloadJson = input.DefinitionPayloadJson,
                DefinitionHash = string.Empty,
                UpdatedAtUtcMs = nowUtcMs,
            },
            new MapObjectRegistration
            {
                MapObjectRefId = Guid.NewGuid(),
                MapId = request.MapId,
            },
            new InitialObjectMembership { MembershipPayloadJson = membershipJson },
            nowUtcMs);

        var state = MapInitialStateService.ReadActiveState(database, request.ProjectId, request.MapId);
        return new AuthorFirstSliceGeometryResult
        {
            ObjectIdentityId = objectIdentityId,
            RevisionId = state.Cursor.ActiveRevisionId,
            AssetIds = assetIds.ToArray(),
        };
    }

    private static void RequireProofMatchesIntent(
        EnvelopeValidationProof proof,
        FirstSliceGeometryComponentInput component,
        SpatialReferenceDefinitionRecord spatialReference,
        string mapSpatialReferenceId)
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
                + $"\"{mapSpatialReferenceId}\" 不一致，拒绝 geometry publication。");
        }

        // FOUNDATION-01C-R2.1: fail before publishing bytes whose coordinate interpretation differs
        // from the Map Spatial Reference. This is an early, friendly rejection — the Core Domain
        // gate and the SQLite transaction re-apply the same rule from persisted evidence.
        if (!string.Equals(proof.AxisOrder, spatialReference.AxisOrder.ToString(), StringComparison.Ordinal))
        {
            throw new CoreDomainConflictException(
                $"envelope axis_order \"{proof.AxisOrder}\" 与 Map Spatial Reference "
                + $"\"{spatialReference.AxisOrder}\" 不一致，拒绝 geometry publication。");
        }

        if (!string.Equals(proof.Unit, spatialReference.CoordinateUnit, StringComparison.Ordinal))
        {
            throw new CoreDomainConflictException(
                $"envelope unit \"{proof.Unit}\" 与 Map Spatial Reference coordinate_unit "
                + $"\"{spatialReference.CoordinateUnit}\" 不一致；本包不提供单位换算，拒绝 geometry publication。");
        }

        var profile = spatialReference.PrecisionProfile
            ?? throw new CoreDomainConflictException(GeometryPublicationPrecisionGate.MissingProfileMessage);
        if (!string.Equals(proof.CoordinatePrecisionProfileId, profile.ProfileId, StringComparison.Ordinal))
        {
            throw new CoreDomainConflictException(
                $"envelope coordinate_precision_profile_id \"{proof.CoordinatePrecisionProfileId}\" "
                + $"与 Spatial Reference 的 precision profile \"{profile.ProfileId}\" 不一致。");
        }
    }

    private Guid ResolveReservation(AuthorFirstSliceGeometryRequest request, long nowUtcMs)
    {
        if (request.Object.ReuseReservationId is { } reuse)
        {
            return reuse;
        }

        var allocation = ObjectIdReservationService.ReserveByTypeKey(
            database, request.ProjectId, request.Object.TypeKey,
            request.Object.ReservationRequestKey, nowUtcMs);
        return allocation.Reservation.ReservationId;
    }

    private ReservationRecord? ReuseBoundReservation(Guid projectId, Guid reservationId)
    {
        var reservation = database.FindReservation(projectId, reservationId);
        return reservation is { State: ReservationState.Bound, ObjectIdentityId: not null }
            ? reservation
            : null;
    }
}
