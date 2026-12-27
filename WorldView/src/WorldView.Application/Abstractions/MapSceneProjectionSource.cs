using System;
using System.Collections.Generic;
using WorldView.Domain.Maps;

namespace WorldView.Application.Abstractions;

/// <summary>
/// Application-owned identity of the immutable Map Initial State revision used for scene content.
/// It is intentionally distinct from WorldStateRevision.
/// </summary>
public sealed record MapInitialStateContentIdentity
{
    private MapInitialStateContentIdentity(Guid projectId, Guid mapId, Guid revisionId)
    {
        ProjectId = projectId;
        MapId = mapId;
        RevisionId = revisionId;
    }

    public Guid ProjectId { get; }
    public Guid MapId { get; }
    public Guid RevisionId { get; }

    internal static MapInitialStateContentIdentity FromAuthoritativeRead(
        Guid projectId,
        Guid mapId,
        Guid revisionId)
    {
        if (projectId == Guid.Empty || mapId == Guid.Empty || revisionId == Guid.Empty)
            throw new ArgumentException("Map Initial State content identity fields must be non-empty GUIDs.");
        return new MapInitialStateContentIdentity(projectId, mapId, revisionId);
    }
}

/// <summary>
/// Application-owned identity of the active immutable Spatial Reference definition.
/// It is separate from both Map Initial State identity and WorldStateRevision.
/// </summary>
public sealed record SpatialReferenceDefinitionIdentity
{
    private SpatialReferenceDefinitionIdentity(
        Guid projectId,
        string spatialReferenceId,
        int definitionVersion,
        string definitionFingerprint)
    {
        ProjectId = projectId;
        SpatialReferenceId = spatialReferenceId;
        DefinitionVersion = definitionVersion;
        DefinitionFingerprint = definitionFingerprint;
    }

    public Guid ProjectId { get; }
    public string SpatialReferenceId { get; }
    public int DefinitionVersion { get; }
    public string DefinitionFingerprint { get; }

    internal static SpatialReferenceDefinitionIdentity FromValidatedDefinition(
        Guid projectId,
        string spatialReferenceId,
        int definitionVersion,
        string definitionFingerprint)
    {
        if (projectId == Guid.Empty)
            throw new ArgumentException("Spatial Reference ProjectId must be non-empty.", nameof(projectId));
        if (string.IsNullOrWhiteSpace(spatialReferenceId))
            throw new ArgumentException("SpatialReferenceId must be non-blank.", nameof(spatialReferenceId));
        if (definitionVersion < 1)
            throw new ArgumentOutOfRangeException(nameof(definitionVersion));
        if (!IsLowerSha256(definitionFingerprint))
            throw new ArgumentException("DefinitionFingerprint must be 64 lowercase SHA-256 hex characters.", nameof(definitionFingerprint));
        return new SpatialReferenceDefinitionIdentity(projectId, spatialReferenceId, definitionVersion, definitionFingerprint);
    }

    private static bool IsLowerSha256(string value)
    {
        if (value is null || value.Length != 64) return false;
        foreach (var c in value)
            if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) return false;
        return true;
    }
}

/// <summary>Immutable copy of the precision profile used to interpret scene geometry.</summary>
public sealed record MapScenePrecisionProfileSnapshot
{
    internal MapScenePrecisionProfileSnapshot(
        string profileId, int version, string coordinateUnit, string axisOrder,
        string numericRepresentation, decimal maximumAbsoluteQuantizationError,
        string roundingMode, decimal minimumAuthoringTolerance, decimal smallestMeaningfulFeatureSize)
    {
        ProfileId = profileId;
        Version = version;
        CoordinateUnit = coordinateUnit;
        AxisOrder = axisOrder;
        NumericRepresentation = numericRepresentation;
        MaximumAbsoluteQuantizationError = maximumAbsoluteQuantizationError;
        RoundingMode = roundingMode;
        MinimumAuthoringTolerance = minimumAuthoringTolerance;
        SmallestMeaningfulFeatureSize = smallestMeaningfulFeatureSize;
    }

    public string ProfileId { get; }
    public int Version { get; }
    public string CoordinateUnit { get; }
    public string AxisOrder { get; }
    public string NumericRepresentation { get; }
    public decimal MaximumAbsoluteQuantizationError { get; }
    public string RoundingMode { get; }
    public decimal MinimumAuthoringTolerance { get; }
    public decimal SmallestMeaningfulFeatureSize { get; }
}

/// <summary>
/// Immutable Application DTO for the active Spatial Reference definition. JSON definition
/// components are retained as canonical strings so the original validated fingerprint can be
/// recomputed by the Domain reader without exposing a persistence record.
/// </summary>
public sealed record MapSceneSpatialReferenceSnapshot
{
    internal MapSceneSpatialReferenceSnapshot(
        Guid projectId, string spatialReferenceId, int definitionVersion, string kind,
        string coordinateUnit, string axisOrder, int dimension, string validDomainJson,
        string wrapBehavior, string? verticalReferenceId, MapScenePrecisionProfileSnapshot? precisionProfile,
        string definitionParametersJson, string measurementCapabilitiesJson, string provenanceJson,
        string definitionFingerprint, long createdAtUtcMs)
    {
        ProjectId = projectId;
        SpatialReferenceId = spatialReferenceId;
        DefinitionVersion = definitionVersion;
        Kind = kind;
        CoordinateUnit = coordinateUnit;
        AxisOrder = axisOrder;
        Dimension = dimension;
        ValidDomainJson = validDomainJson;
        WrapBehavior = wrapBehavior;
        VerticalReferenceId = verticalReferenceId;
        PrecisionProfile = precisionProfile;
        DefinitionParametersJson = definitionParametersJson;
        MeasurementCapabilitiesJson = measurementCapabilitiesJson;
        ProvenanceJson = provenanceJson;
        DefinitionFingerprint = definitionFingerprint;
        CreatedAtUtcMs = createdAtUtcMs;
    }

    public Guid ProjectId { get; }
    public string SpatialReferenceId { get; }
    public int DefinitionVersion { get; }
    public string Kind { get; }
    public string CoordinateUnit { get; }
    public string AxisOrder { get; }
    public int Dimension { get; }
    public string ValidDomainJson { get; }
    public string WrapBehavior { get; }
    public string? VerticalReferenceId { get; }
    public MapScenePrecisionProfileSnapshot? PrecisionProfile { get; }
    public string DefinitionParametersJson { get; }
    public string MeasurementCapabilitiesJson { get; }
    public string ProvenanceJson { get; }
    public string DefinitionFingerprint { get; }
    public long CreatedAtUtcMs { get; }
}

/// <summary>Immutable copy of one validated Initial State geometry manifest and its Asset metadata.</summary>
public sealed record MapSceneGeometryAssetDescriptor
{
    internal MapSceneGeometryAssetDescriptor(
        Guid geometryComponentId, string geometryRole, string geometryFamily, int dimension,
        string spatialReferenceId, long geometrySchemaVersion, Guid assetId, string contentHash,
        string? provenance, string? validityMetadata, long byteLength, string hashAlgorithm,
        string mediaType, string formatVersion, string relativePath)
    {
        GeometryComponentId = geometryComponentId;
        GeometryRole = geometryRole;
        GeometryFamily = geometryFamily;
        Dimension = dimension;
        SpatialReferenceId = spatialReferenceId;
        GeometrySchemaVersion = geometrySchemaVersion;
        AssetId = assetId;
        ContentHash = contentHash;
        Provenance = provenance;
        ValidityMetadata = validityMetadata;
        ByteLength = byteLength;
        HashAlgorithm = hashAlgorithm;
        MediaType = mediaType;
        FormatVersion = formatVersion;
        RelativePath = relativePath;
    }

    public Guid GeometryComponentId { get; }
    public string GeometryRole { get; }
    public string GeometryFamily { get; }
    public int Dimension { get; }
    public string SpatialReferenceId { get; }
    public long GeometrySchemaVersion { get; }
    public Guid AssetId { get; }
    public string ContentHash { get; }
    public string? Provenance { get; }
    public string? ValidityMetadata { get; }
    public long ByteLength { get; }
    public string HashAlgorithm { get; }
    public string MediaType { get; }
    public string FormatVersion { get; }
    public string RelativePath { get; }
}

/// <summary>
/// PRA-04 label source status for one Initial State member. The label text comes from the
/// current Object Definition field canonical_name; no label is synthesised from ID, TypeKey,
/// geometry or demo content.
/// </summary>
public enum MapSceneLabelSourceStatus
{
    /// <summary>Current Definition carries a non-blank, valid-Unicode canonical_name.</summary>
    Available,

    /// <summary>No current Object Definition row exists for the member.</summary>
    DefinitionMissing,

    /// <summary>Current Definition is present but canonical_name is absent, null or blank.</summary>
    CanonicalNameAbsentOrBlank,

    /// <summary>canonical_name contains an unpaired UTF-16 surrogate and is rejected at the source boundary.</summary>
    InvalidText,
}

/// <summary>Immutable Initial State member projection input; no mutable Definition row is exposed.</summary>
public sealed record MapSceneProjectionMemberSnapshot
{
    internal MapSceneProjectionMemberSnapshot(
        Guid objectIdentityId, string typeKey, string objectTypeSemanticsId,
        long objectTypeSchemaVersion, IReadOnlyList<MapSceneGeometryAssetDescriptor> geometryAssets,
        string? canonicalName = null,
        string? definitionHash = null,
        MapSceneLabelSourceStatus labelStatus = MapSceneLabelSourceStatus.DefinitionMissing)
    {
        if (labelStatus == MapSceneLabelSourceStatus.Available
            && (string.IsNullOrWhiteSpace(canonicalName) || !IsLowerSha256(definitionHash)))
            throw new ArgumentException("Available label sources require non-blank canonical_name and a 64 lowercase hex DefinitionHash.");
        if (labelStatus != MapSceneLabelSourceStatus.Available && canonicalName is not null)
            throw new ArgumentException("Non-available label sources must not carry label text.");
        if (definitionHash is not null && !IsLowerSha256(definitionHash))
            throw new ArgumentException("DefinitionHash must be 64 lowercase SHA-256 hex characters.", nameof(definitionHash));

        ObjectIdentityId = objectIdentityId;
        TypeKey = typeKey;
        ObjectTypeSemanticsId = objectTypeSemanticsId;
        ObjectTypeSchemaVersion = objectTypeSchemaVersion;
        GeometryAssets = Array.AsReadOnly(new List<MapSceneGeometryAssetDescriptor>(geometryAssets).ToArray());
        CanonicalName = canonicalName;
        DefinitionHash = definitionHash;
        LabelStatus = labelStatus;
    }

    public Guid ObjectIdentityId { get; }
    public string TypeKey { get; }
    public string ObjectTypeSemanticsId { get; }
    public long ObjectTypeSchemaVersion { get; }
    public IReadOnlyList<MapSceneGeometryAssetDescriptor> GeometryAssets { get; }

    /// <summary>Exact current Definition canonical_name copy when <see cref="LabelStatus"/> is Available; otherwise null.</summary>
    public string? CanonicalName { get; }

    /// <summary>Validated hash of the current Object Definition captured with <see cref="CanonicalName"/>; null when no Definition exists.</summary>
    public string? DefinitionHash { get; }

    /// <summary>Label source status; only Available members can produce a label candidate.</summary>
    public MapSceneLabelSourceStatus LabelStatus { get; }

    private static bool IsLowerSha256(string? value)
    {
        if (value is null || value.Length != 64) return false;
        foreach (var c in value)
            if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) return false;
        return true;
    }
}

/// <summary>Immutable declared Map Extent copied from the active Initial State revision.</summary>
public sealed record MapSceneExtentSnapshot
{
    internal MapSceneExtentSnapshot(decimal minX, decimal minY, decimal maxX, decimal maxY)
    {
        MinX = minX;
        MinY = minY;
        MaxX = maxX;
        MaxY = maxY;
    }

    public decimal MinX { get; }
    public decimal MinY { get; }
    public decimal MaxX { get; }
    public decimal MaxY { get; }
}

/// <summary>
/// Complete immutable source snapshot for one Map content projection. CursorVersion is retained
/// only as coherent-read evidence and is never part of MapInitialStateContentIdentity or SCID/2.
/// </summary>
public sealed record MapSceneProjectionSourceSnapshot
{
    internal MapSceneProjectionSourceSnapshot(
        Guid projectId, Guid mapId, string mapSpaceId, long cursorVersion,
        MapInitialStateContentIdentity mapInitialStateIdentity,
        SpatialReferenceDefinitionIdentity spatialReferenceIdentity,
        SpatialReferenceAdmissionBranch admissionBranch,
        MapSceneSpatialReferenceSnapshot spatialReference,
        MapSceneExtentSnapshot? declaredExtent,
        IReadOnlyList<MapSceneProjectionMemberSnapshot> members)
    {
        if (admissionBranch is not SpatialReferenceAdmissionBranch.BranchA
            and not SpatialReferenceAdmissionBranch.BranchB)
            throw new ArgumentOutOfRangeException(nameof(admissionBranch));

        ProjectId = projectId;
        MapId = mapId;
        MapSpaceId = mapSpaceId;
        CursorVersion = cursorVersion;
        MapInitialStateIdentity = mapInitialStateIdentity;
        SpatialReferenceIdentity = spatialReferenceIdentity;
        AdmissionBranch = admissionBranch;
        SpatialReference = spatialReference;
        DeclaredExtent = declaredExtent;
        Members = Array.AsReadOnly(new List<MapSceneProjectionMemberSnapshot>(members).ToArray());
    }

    public Guid ProjectId { get; }
    public Guid MapId { get; }
    public string MapSpaceId { get; }
    public long CursorVersion { get; }
    public MapInitialStateContentIdentity MapInitialStateIdentity { get; }
    public SpatialReferenceDefinitionIdentity SpatialReferenceIdentity { get; }

    /// <summary>
    /// Branch accepted by the Domain predicate during the authoritative Map-bound read.
    /// This is evidence carried from Application; Presentation must never reimplement the predicate.
    /// </summary>
    public SpatialReferenceAdmissionBranch AdmissionBranch { get; }

    public MapSceneSpatialReferenceSnapshot SpatialReference { get; }
    public MapSceneExtentSnapshot? DeclaredExtent { get; }
    public IReadOnlyList<MapSceneProjectionMemberSnapshot> Members { get; }
}
