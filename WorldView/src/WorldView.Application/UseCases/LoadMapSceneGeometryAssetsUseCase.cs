using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using WorldView.Application.Abstractions;
using WorldView.Domain.Assets;
using WorldView.Domain.Geometry;
using WorldView.Domain.Maps;
using WorldView.Domain.Objects;
using WorldView.Domain.Persistence;

namespace WorldView.Application.UseCases;

/// <summary>
/// Loads the content-addressed Assets referenced by an immutable source snapshot. This path is
/// deliberately read-only: it never changes AssetIntegrityState or writes envelope evidence.
/// </summary>
public static class LoadMapSceneGeometryAssetsUseCase
{
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public static async Task<IReadOnlyList<MapSceneLoadedGeometryAsset>> ExecuteAsync(
        MapSceneProjectionSourceSnapshot source,
        IAssetStore assetStore,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(assetStore);
        ValidateSourceIdentities(source);

        var spatialReference = ToDomainSpatialReference(source.SpatialReference);
        var loaded = new List<MapSceneLoadedGeometryAsset>();
        foreach (var member in source.Members)
        {
            if (member.ObjectIdentityId == Guid.Empty)
                throw new CoreDomainDataException("Map scene member has an empty Object identity.");
            ObjectRules.ValidateKnownPin(
                member.TypeKey, member.ObjectTypeSchemaVersion, member.ObjectTypeSemanticsId);

            foreach (var descriptor in member.GeometryAssets)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (descriptor.GeometryComponentId == Guid.Empty || descriptor.AssetId == Guid.Empty
                    || !string.Equals(descriptor.SpatialReferenceId, source.SpatialReference.SpatialReferenceId, StringComparison.Ordinal))
                    throw new CoreDomainDataException("Geometry manifest identity or active Spatial Reference binding is invalid.");
                var bytes = await ReadAndVerifyBytesAsync(assetStore, descriptor, cancellationToken).ConfigureAwait(false);
                string envelopeJson;
                try
                {
                    envelopeJson = StrictUtf8.GetString(bytes);
                }
                catch (DecoderFallbackException ex)
                {
                    throw new CoreDomainDataException(
                        $"Geometry Asset {descriptor.AssetId:D} is not valid UTF-8 JSON text.", ex);
                }

                var manifest = new GeometryComponentManifest
                {
                    GeometryComponentId = descriptor.GeometryComponentId,
                    GeometryRole = descriptor.GeometryRole,
                    GeometryFamily = descriptor.GeometryFamily,
                    Dimension = descriptor.Dimension,
                    SpatialReferenceId = descriptor.SpatialReferenceId,
                    GeometrySchemaVersion = descriptor.GeometrySchemaVersion,
                    AssetId = descriptor.AssetId,
                    ContentHash = descriptor.ContentHash,
                    Provenance = descriptor.Provenance,
                    ValidityMetadata = descriptor.ValidityMetadata,
                };

                var validated = ExactGeometryEnvelopeReader.ReadFirstSlice(
                    envelopeJson, member.TypeKey, manifest, spatialReference);
                loaded.Add(new MapSceneLoadedGeometryAsset(
                    member.ObjectIdentityId, member.TypeKey, descriptor, validated));
            }
        }

        return Array.AsReadOnly(loaded.ToArray());
    }

    private static void ValidateSourceIdentities(MapSceneProjectionSourceSnapshot source)
    {
        if (source.ProjectId == Guid.Empty || source.MapId == Guid.Empty
            || !Guid.TryParseExact(source.MapSpaceId, "D", out var mapSpaceId)
            || mapSpaceId == Guid.Empty
            || !string.Equals(mapSpaceId.ToString("D"), source.MapSpaceId, StringComparison.Ordinal))
            throw new CoreDomainDataException("Map scene source snapshot has an invalid Project/Map/MapSpace identity.");

        if (source.MapInitialStateIdentity.ProjectId != source.ProjectId
            || source.MapInitialStateIdentity.MapId != source.MapId
            || source.MapInitialStateIdentity.RevisionId == Guid.Empty)
            throw new CoreDomainConflictException("Map Initial State identity does not match the source snapshot owner.");

        if (source.SpatialReferenceIdentity.ProjectId != source.ProjectId
            || source.SpatialReference.ProjectId != source.ProjectId
            || !string.Equals(source.SpatialReferenceIdentity.SpatialReferenceId,
                source.SpatialReference.SpatialReferenceId, StringComparison.Ordinal)
            || source.SpatialReferenceIdentity.DefinitionVersion != source.SpatialReference.DefinitionVersion
            || !string.Equals(source.SpatialReferenceIdentity.DefinitionFingerprint,
                source.SpatialReference.DefinitionFingerprint, StringComparison.Ordinal))
            throw new CoreDomainConflictException("Spatial Reference identity does not match the immutable source snapshot.");
    }

    private static async Task<byte[]> ReadAndVerifyBytesAsync(
        IAssetStore assetStore,
        MapSceneGeometryAssetDescriptor descriptor,
        CancellationToken cancellationToken)
    {
        if (!string.Equals(descriptor.HashAlgorithm, "sha-256", StringComparison.Ordinal)
            || !AssetRules.IsSha256Hex(descriptor.ContentHash)
            || descriptor.ByteLength <= 0
            || descriptor.ByteLength > int.MaxValue
            || !string.Equals(descriptor.MediaType, "application/json", StringComparison.Ordinal)
            || !string.Equals(descriptor.FormatVersion, "1", StringComparison.Ordinal)
            || !string.Equals(
                AssetRules.NormalizeRelativePath(descriptor.RelativePath),
                AssetRules.ContentAddressedRelativePath(descriptor.ContentHash),
                StringComparison.Ordinal))
            throw new CoreDomainDataException("Geometry Asset descriptor metadata is invalid or unsupported.");

        await using var assetStream = await assetStore.OpenReadAsync(descriptor.ContentHash, cancellationToken)
            .ConfigureAwait(false);
        if (assetStream is null)
            throw new CoreDomainDataException($"Geometry Asset {descriptor.AssetId:D} bytes are missing from Asset Store.");

        using var buffer = new MemoryStream(capacity: Math.Min(checked((int)descriptor.ByteLength), 1024 * 1024));
        var chunk = new byte[81920];
        long total = 0;
        while (true)
        {
            var read = await assetStream.ReadAsync(chunk.AsMemory(0, chunk.Length), cancellationToken)
                .ConfigureAwait(false);
            if (read == 0) break;
            total = checked(total + read);
            if (total > descriptor.ByteLength)
                throw new CoreDomainDataException(
                    $"Geometry Asset {descriptor.AssetId:D} exceeds its declared byte_length.");
            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
        }

        if (total != descriptor.ByteLength)
            throw new CoreDomainDataException(
                $"Geometry Asset {descriptor.AssetId:D} byte_length mismatch: expected {descriptor.ByteLength}, read {total}.");

        buffer.Position = 0;
        var digest = await AssetByteDigest.MeasureAsync(buffer, cancellationToken).ConfigureAwait(false);
        if (digest.ByteLength != descriptor.ByteLength
            || !string.Equals(digest.ContentHash, descriptor.ContentHash, StringComparison.Ordinal))
            throw new CoreDomainDataException(
                $"Geometry Asset {descriptor.AssetId:D} actual bytes do not match the authoritative SHA-256/length metadata.");

        return buffer.ToArray();
    }

    private static SpatialReferenceDefinitionRecord ToDomainSpatialReference(MapSceneSpatialReferenceSnapshot value)
    {
        if (!Enum.TryParse<SpatialReferenceKind>(value.Kind, ignoreCase: false, out var kind)
            || !Enum.IsDefined(kind)
            || !Enum.TryParse<SpatialAxisOrder>(value.AxisOrder, ignoreCase: false, out var axisOrder)
            || !Enum.IsDefined(axisOrder)
            || !Enum.TryParse<SpatialWrapBehavior>(value.WrapBehavior, ignoreCase: false, out var wrapBehavior)
            || !Enum.IsDefined(wrapBehavior))
            throw new CoreDomainDataException("Spatial Reference snapshot contains an unsupported enum value.");

        CoordinatePrecisionProfileRecord? profile = null;
        if (value.PrecisionProfile is { } p)
        {
            if (!Enum.TryParse<SpatialAxisOrder>(p.AxisOrder, ignoreCase: false, out var profileAxisOrder)
                || !Enum.IsDefined(profileAxisOrder)
                || !Enum.TryParse<MidpointRounding>(p.RoundingMode, ignoreCase: false, out var roundingMode)
                || !Enum.IsDefined(roundingMode))
                throw new CoreDomainDataException("Spatial Reference precision profile contains an unsupported enum value.");

            profile = new CoordinatePrecisionProfileRecord
            {
                ProfileId = p.ProfileId,
                Version = p.Version,
                CoordinateUnit = p.CoordinateUnit,
                AxisOrder = profileAxisOrder,
                NumericRepresentation = p.NumericRepresentation,
                MaximumAbsoluteQuantizationError = p.MaximumAbsoluteQuantizationError,
                RoundingMode = roundingMode,
                MinimumAuthoringTolerance = p.MinimumAuthoringTolerance,
                SmallestMeaningfulFeatureSize = p.SmallestMeaningfulFeatureSize,
            };
        }

        var definition = new SpatialReferenceDefinitionRecord
        {
            ProjectId = value.ProjectId,
            SpatialReferenceId = value.SpatialReferenceId,
            DefinitionVersion = value.DefinitionVersion,
            Kind = kind,
            CoordinateUnit = value.CoordinateUnit,
            AxisOrder = axisOrder,
            Dimension = value.Dimension,
            ValidDomainJson = value.ValidDomainJson,
            WrapBehavior = wrapBehavior,
            VerticalReferenceId = value.VerticalReferenceId,
            PrecisionProfile = profile,
            DefinitionParametersJson = value.DefinitionParametersJson,
            MeasurementCapabilitiesJson = value.MeasurementCapabilitiesJson,
            ProvenanceJson = value.ProvenanceJson,
            DefinitionFingerprint = value.DefinitionFingerprint,
            CreatedAtUtcMs = value.CreatedAtUtcMs,
        };

        try
        {
            return SpatialReferenceRules.Validate(definition);
        }
        catch (ArgumentException ex)
        {
            throw new CoreDomainDataException("Spatial Reference snapshot failed immutable fingerprint validation.", ex);
        }
    }
}
