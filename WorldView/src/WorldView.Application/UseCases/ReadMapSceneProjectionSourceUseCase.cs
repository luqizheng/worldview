using System;
using System.Collections.Generic;
using System.Text.Json;
using WorldView.Application.Abstractions;
using WorldView.Domain.Assets;
using WorldView.Domain.Geometry;
using WorldView.Domain.Maps;
using WorldView.Domain.Objects;
using WorldView.Domain.Persistence;

namespace WorldView.Application.UseCases;

/// <summary>
/// Synchronously captures the authoritative source inputs for a Map scene projection.
/// No await or Asset I/O occurs here: callers can activate the resulting SCID/2 before
/// starting asynchronous Asset loading.
/// </summary>
public static class ReadMapSceneProjectionSourceUseCase
{
    public static MapSceneProjectionSourceSnapshot Execute(
        ICoreDomainDatabase database,
        Guid projectId,
        Guid mapId)
    {
        ArgumentNullException.ThrowIfNull(database);
        if (projectId == Guid.Empty) throw new ArgumentException("ProjectId must be non-empty.", nameof(projectId));
        if (mapId == Guid.Empty) throw new ArgumentException("MapId must be non-empty.", nameof(mapId));

        var map = database.FindMap(projectId, mapId)
            ?? throw new CoreDomainConflictException($"Map {mapId:D} does not exist in Project {projectId:D}.");
        if (map.ProjectId != projectId || map.MapId != mapId
            || !string.Equals(map.LifecycleStatus, MapLifecycle.ActiveStatus, StringComparison.Ordinal)
            || !Guid.TryParseExact(map.MapSpaceId, "D", out var mapSpaceId)
            || mapSpaceId == Guid.Empty
            || !string.Equals(mapSpaceId.ToString("D"), map.MapSpaceId, StringComparison.Ordinal))
            throw new CoreDomainDataException("Map identity, active lifecycle or canonical immutable MapSpaceId is invalid.");

        var spatialReferenceId = map.SpatialReferenceId;
        if (string.IsNullOrWhiteSpace(spatialReferenceId))
            throw new CoreDomainConflictException("Map has no active Spatial Reference binding; scene projection is rejected.");

        var state = MapInitialStateService.ReadActiveState(database, projectId, mapId);
        ValidateActiveStateIdentity(state, projectId, mapId);

        var spatialReference = SpatialReferenceService.FindDefinition(database, projectId, spatialReferenceId)
            ?? throw new CoreDomainDataException(
                $"Map {mapId:D} binds missing Spatial Reference {spatialReferenceId}; scene projection is rejected.");
        if (spatialReference.ProjectId != projectId
            || !string.Equals(spatialReference.SpatialReferenceId, spatialReferenceId, StringComparison.Ordinal))
            throw new CoreDomainDataException("Active Spatial Reference definition is not bound to the requested Project/Map.");

        // One dual-branch Domain predicate is the only admission authority. It consumes the
        // definition resolved from this authoritative Map binding and fails closed otherwise.
        var admission = SpatialReferenceAdmissionPredicate.Evaluate(map, spatialReference);
        if (!admission.Accepted || admission.Branch is null)
            throw new CoreDomainConflictException(
                $"PRA-03 identity admission rejected at {admission.FailedCheck}: {admission.Detail}");

        var mapInitialStateIdentity = MapInitialStateContentIdentity.FromAuthoritativeRead(
            projectId, mapId, state.Snapshot.Revision.RevisionId);
        var spatialReferenceIdentity = SpatialReferenceDefinitionIdentity.FromValidatedDefinition(
            projectId,
            spatialReference.SpatialReferenceId,
            spatialReference.DefinitionVersion,
            spatialReference.DefinitionFingerprint);

        var members = new List<MapSceneProjectionMemberSnapshot>(state.Snapshot.Members.Count);
        var geometryCount = 0;
        foreach (var member in state.Snapshot.Members)
        {
            ValidateMemberOwner(member, state, projectId, mapId);
            var identity = database.FindObject(projectId, member.ObjectIdentityId)
                ?? throw new CoreDomainDataException(
                    $"Initial State member Object {member.ObjectIdentityId:D} is missing or belongs to another Project.");
            ObjectRules.ValidateUsableForMapPresence(identity);
            if (identity.ProjectId != projectId
                || (identity.SharingScope == ObjectSharingScope.MapLocal && identity.OwnerMapId != mapId))
                throw new CoreDomainConflictException("Initial State member Object ownership does not permit presence in this Map.");

            if (database.FindMapObjectRef(projectId, mapId, member.ObjectIdentityId) is null)
                throw new CoreDomainDataException("Initial State member has no matching Map registration.");

            var type = database.FindObjectType(projectId, identity.ObjectTypeId)
                ?? throw new CoreDomainDataException("Initial State member references a missing Object Type.");
            if (type.ProjectId != projectId || type.ObjectTypeId != identity.ObjectTypeId)
                throw new CoreDomainDataException("Object Type row does not match the member's Project/Type identity.");

            // This validates the pinned semantics/schema before descriptor use and returns the
            // immutable manifest facts from the revision-bound membership payload.
            var manifests = InitialStateGeometryMemberValidator.Validate(
                identity, type.TypeKey, member.MembershipPayloadJson);

            // PRA-04: the current Object Definition canonical_name is the only V1 label source.
            var labelSource = ReadLabelSource(database, projectId, identity.ObjectIdentityId);

            var geometryAssets = new List<MapSceneGeometryAssetDescriptor>(manifests.Count);
            foreach (var manifest in manifests)
            {
                geometryCount++;
                if (!string.Equals(manifest.SpatialReferenceId, spatialReferenceId, StringComparison.Ordinal))
                    throw new CoreDomainConflictException(
                        $"Geometry manifest {manifest.GeometryComponentId:D} is bound to a different Spatial Reference.");
                if (spatialReference.Dimension != GeometryRules.SupportedDimension)
                    throw new CoreDomainConflictException("First-slice scene geometry requires a 2D active Spatial Reference.");
                if (spatialReference.PrecisionProfile is null)
                    throw new CoreDomainConflictException(
                        GeometryPublicationPrecisionGate.MissingProfileMessage);

                var asset = database.FindAsset(projectId, manifest.AssetId)
                    ?? throw new CoreDomainDataException(
                        $"Geometry manifest references missing Asset {manifest.AssetId:D}.");
                if (asset.ProjectId != projectId || asset.AssetId != manifest.AssetId)
                    throw new CoreDomainDataException("Geometry Asset metadata is not scoped to the requested Project.");
                GeometryRules.ValidateManifestConsistency(asset, null, manifest);
                ValidateAssetMetadata(asset);

                geometryAssets.Add(new MapSceneGeometryAssetDescriptor(
                    manifest.GeometryComponentId,
                    manifest.GeometryRole,
                    manifest.GeometryFamily,
                    manifest.Dimension,
                    manifest.SpatialReferenceId,
                    manifest.GeometrySchemaVersion,
                    manifest.AssetId,
                    manifest.ContentHash,
                    manifest.Provenance,
                    manifest.ValidityMetadata,
                    asset.ByteLength,
                    asset.HashAlgorithm,
                    asset.MediaType,
                    asset.FormatVersion,
                    asset.RelativePath));
            }

            members.Add(new MapSceneProjectionMemberSnapshot(
                identity.ObjectIdentityId,
                type.TypeKey,
                identity.ObjectTypeSemanticsId,
                identity.ObjectTypeSchemaVersion,
                geometryAssets,
                labelSource.CanonicalName,
                labelSource.DefinitionHash,
                labelSource.Status));
        }

        if (geometryCount > 0 && spatialReference.PrecisionProfile is null)
            throw new CoreDomainConflictException(GeometryPublicationPrecisionGate.MissingProfileMessage);

        var extent = state.Snapshot.Extent;
        if (extent is not null)
        {
            MapExtentRules.Validate(extent);
            if (map.SpatialReferenceId is null)
                throw new CoreDomainDataException("Declared Map Extent has no active Spatial Reference binding.");
        }

        // Detect a source mutation that occurred between the separate synchronous Domain reads.
        // CursorVersion is a coherence token only; it is not copied into either semantic identity.
        var finalMap = database.FindMap(projectId, mapId)
            ?? throw new CoreDomainConflictException("Map disappeared while reading scene projection inputs.");
        var finalState = MapInitialStateService.ReadActiveState(database, projectId, mapId);
        ValidateActiveStateIdentity(finalState, projectId, mapId);
        if (!string.Equals(finalMap.SpatialReferenceId, spatialReferenceId, StringComparison.Ordinal)
            || !string.Equals(finalMap.MapSpaceId, map.MapSpaceId, StringComparison.Ordinal)
            || finalState.Cursor.ActiveRevisionId != state.Cursor.ActiveRevisionId
            || finalState.Cursor.CursorVersion != state.Cursor.CursorVersion)
            throw new CoreDomainConflictException(
                "Map scene source changed during the synchronous source read; discard this snapshot and retry.");

        // PRA-04: the final Map/Initial State cursor check cannot detect a concurrent current
        // Object Definition edit, so every captured Definition hash is re-read and compared.
        foreach (var member in members)
        {
            var currentDefinition = database.ReadObjectDefinition(projectId, member.ObjectIdentityId);
            if (!string.Equals(currentDefinition?.DefinitionHash, member.DefinitionHash, StringComparison.Ordinal))
                throw new CoreDomainConflictException(
                    "Object Definition changed during the synchronous source read; discard this snapshot and retry.");
        }

        return new MapSceneProjectionSourceSnapshot(
            projectId,
            mapId,
            map.MapSpaceId,
            state.Cursor.CursorVersion,
            mapInitialStateIdentity,
            spatialReferenceIdentity,
            admission.Branch.Value,
            ToSnapshot(spatialReference),
            extent is null ? null : new MapSceneExtentSnapshot(extent.MinX, extent.MinY, extent.MaxX, extent.MaxY),
            members);
    }

    private static (string? CanonicalName, string? DefinitionHash, MapSceneLabelSourceStatus Status) ReadLabelSource(
        ICoreDomainDatabase database,
        Guid projectId,
        Guid objectIdentityId)
    {
        var definition = database.ReadObjectDefinition(projectId, objectIdentityId);
        if (definition is null)
            return (null, null, MapSceneLabelSourceStatus.DefinitionMissing);
        if (definition.ProjectId != projectId || definition.ObjectIdentityId != objectIdentityId)
            throw new CoreDomainDataException("Object Definition row is not bound to the requested Project/Object identity.");
        if (!IsLowerSha256(definition.DefinitionHash))
            throw new CoreDomainDataException("Object Definition hash is not a 64 lowercase hex SHA-256 value.");

        try
        {
            using var document = JsonDocument.Parse(definition.DefinitionPayloadJson);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                throw new CoreDomainDataException("Object Definition payload is not a JSON object.");
            if (!document.RootElement.TryGetProperty("canonical_name", out var nameElement)
                || nameElement.ValueKind == JsonValueKind.Null)
                return (null, definition.DefinitionHash, MapSceneLabelSourceStatus.CanonicalNameAbsentOrBlank);
            if (nameElement.ValueKind != JsonValueKind.String)
                throw new CoreDomainDataException("Object Definition canonical_name is not a JSON string.");
            var name = nameElement.GetString();
            if (string.IsNullOrWhiteSpace(name))
                return (null, definition.DefinitionHash, MapSceneLabelSourceStatus.CanonicalNameAbsentOrBlank);
            if (ContainsUnpairedSurrogate(name!))
                return (null, definition.DefinitionHash, MapSceneLabelSourceStatus.InvalidText);
            return (name, definition.DefinitionHash, MapSceneLabelSourceStatus.Available);
        }
        catch (JsonException ex)
        {
            throw new CoreDomainDataException($"Object Definition payload is not valid JSON: {ex.Message}");
        }
    }

    private static bool ContainsUnpairedSurrogate(string text)
    {
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (char.IsHighSurrogate(c))
            {
                if (i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                {
                    i++;
                    continue;
                }

                return true;
            }

            if (char.IsLowSurrogate(c))
                return true;
        }

        return false;
    }

    private static bool IsLowerSha256(string? value)
    {
        if (value is null || value.Length != 64) return false;
        foreach (var c in value)
            if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) return false;
        return true;
    }

    private static void ValidateActiveStateIdentity(
        MapInitialStateRevisionState state,
        Guid projectId,
        Guid mapId)
    {
        var revision = state.Snapshot.Revision;
        var cursor = state.Cursor;
        var failures = new List<string>();
        if (revision.ProjectId != projectId) failures.Add($"revision.project={revision.ProjectId:D}");
        if (revision.MapId != mapId) failures.Add($"revision.map={revision.MapId:D}");
        if (cursor.ProjectId != projectId) failures.Add($"cursor.project={cursor.ProjectId:D}");
        if (cursor.MapId != mapId) failures.Add($"cursor.map={cursor.MapId:D}");
        if (revision.InitialStateId != cursor.InitialStateId)
            failures.Add($"baseline revision={revision.InitialStateId:D}, cursor={cursor.InitialStateId:D}");
        if (revision.RevisionId == Guid.Empty) failures.Add("revision_id is empty");
        if (cursor.ActiveRevisionId != revision.RevisionId)
            failures.Add($"active revision cursor={cursor.ActiveRevisionId:D}, snapshot={revision.RevisionId:D}");
        if (cursor.CursorVersion < 0) failures.Add($"cursor_version={cursor.CursorVersion}");
        if (failures.Count != 0)
            throw new CoreDomainDataException(
                "Map Initial State active revision/cursor pair is inconsistent: " + string.Join("; ", failures));
    }

    private static void ValidateMemberOwner(
        InitialObjectRecord member,
        MapInitialStateRevisionState state,
        Guid projectId,
        Guid mapId)
    {
        if (member.ProjectId != projectId
            || member.MapId != mapId
            || member.InitialStateId != state.Cursor.InitialStateId
            || member.RevisionId != state.Snapshot.Revision.RevisionId
            || member.ObjectIdentityId == Guid.Empty)
            throw new CoreDomainDataException(
                "Map Initial State member owner/revision identity does not match the active snapshot.");
    }

    private static void ValidateAssetMetadata(AssetRecord asset)
    {
        if (asset.PublicationState != AssetPublicationState.Published
            || !string.Equals(asset.HashAlgorithm, "sha-256", StringComparison.Ordinal)
            || !AssetRules.IsSha256Hex(asset.ContentHash)
            || asset.ByteLength <= 0
            || !string.Equals(asset.MediaType, "application/json", StringComparison.Ordinal)
            || !string.Equals(asset.FormatVersion, "1", StringComparison.Ordinal))
            throw new CoreDomainDataException("Geometry Asset metadata is invalid or uses an unsupported encoding.");
        var canonicalPath = AssetRules.ContentAddressedRelativePath(asset.ContentHash);
        var normalizedPath = AssetRules.NormalizeRelativePath(asset.RelativePath);
        if (!string.Equals(normalizedPath, canonicalPath, StringComparison.Ordinal))
            throw new CoreDomainDataException("Geometry Asset relative path does not match its content-addressed hash.");
        // IntegrityState is intentionally not trusted as proof and is not mutated here.
    }

    private static MapSceneSpatialReferenceSnapshot ToSnapshot(SpatialReferenceDefinitionRecord value)
    {
        var profile = value.PrecisionProfile is null ? null : new MapScenePrecisionProfileSnapshot(
            value.PrecisionProfile.ProfileId,
            value.PrecisionProfile.Version,
            value.PrecisionProfile.CoordinateUnit,
            value.PrecisionProfile.AxisOrder.ToString(),
            value.PrecisionProfile.NumericRepresentation,
            value.PrecisionProfile.MaximumAbsoluteQuantizationError,
            value.PrecisionProfile.RoundingMode.ToString(),
            value.PrecisionProfile.MinimumAuthoringTolerance,
            value.PrecisionProfile.SmallestMeaningfulFeatureSize);

        return new MapSceneSpatialReferenceSnapshot(
            value.ProjectId,
            value.SpatialReferenceId,
            value.DefinitionVersion,
            value.Kind.ToString(),
            value.CoordinateUnit,
            value.AxisOrder.ToString(),
            value.Dimension,
            value.ValidDomainJson,
            value.WrapBehavior.ToString(),
            value.VerticalReferenceId,
            profile,
            value.DefinitionParametersJson,
            value.MeasurementCapabilitiesJson,
            value.ProvenanceJson,
            value.DefinitionFingerprint,
            value.CreatedAtUtcMs);
    }
}
