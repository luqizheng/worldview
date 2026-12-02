using System;
using System.Text;
using WorldView.Domain.Assets;
using WorldView.Domain.Maps;
using WorldView.Domain.Persistence;

namespace WorldView.Domain.Geometry;

/// <summary>
/// FOUNDATION-01C-R2 §4 — persisted envelope validation evidence.
///
/// The Core Domain distinguishes three separate facts:
/// 1. <b>Asset integrity</b> (<see cref="AssetIntegrityState.Verified"/>): the stored bytes hash
///    to the declared content hash. It says nothing about what those bytes mean.
/// 2. <b>Envelope semantic validation</b> (this record): the bytes were read by the trusted
///    validator, parsed as <c>worldview.geometry-json</c>, structurally validated, and found to
///    describe a specific family/dimension/axis-order/unit/precision profile. The record is bound
///    to the exact immutable content hash and byte length it was produced from.
/// 3. <b>Publication authorization</b> (<see cref="AssetEnvelopeValidationRules"/>): the evidence
///    matches the manifest and the Map's immutable Spatial Reference at formal insertion time.
///
/// The row is immutable (UPDATE/DELETE triggers). A new Asset content hash produces a new
/// <c>core_asset</c> row and therefore new evidence; evidence is never rewritten to follow a
/// changed hash.
/// </summary>
public sealed record AssetEnvelopeValidationRecord
{
    public required Guid ProjectId { get; init; }

    public required Guid AssetId { get; init; }

    /// <summary>Immutable content hash of the validated bytes (lower-case SHA-256).</summary>
    public required string ContentHash { get; init; }

    /// <summary>Immutable byte length of the validated bytes.</summary>
    public required long ByteLength { get; init; }

    /// <summary>Envelope schema identifier declared by the bytes (<c>worldview.geometry-json</c>).</summary>
    public required string EnvelopeSchemaId { get; init; }

    /// <summary>Envelope schema version declared by the bytes.</summary>
    public required long EnvelopeSchemaVersion { get; init; }

    /// <summary>Geometry family declared by the validated envelope.</summary>
    public required string GeometryFamily { get; init; }

    /// <summary>Coordinate dimension declared by the validated envelope.</summary>
    public required int Dimension { get; init; }

    /// <summary>
    /// Axis order declared by the validated envelope (<c>XY</c> / <c>YX</c>). FOUNDATION-01C-R2.1:
    /// this is an envelope semantic fact, not a formatting detail — the same coordinate pair means
    /// different points under <c>XY</c> and <c>YX</c>, so it participates in publication
    /// authorization.
    /// </summary>
    public required string AxisOrder { get; init; }

    /// <summary>
    /// Coordinate unit declared by the validated envelope. FOUNDATION-01C-R2.1: two envelopes whose
    /// numbers agree but whose units differ describe different geometry, so the unit is an
    /// evidence fact and must equal the Map Spatial Reference's coordinate unit.
    /// </summary>
    public required string Unit { get; init; }

    /// <summary>Coordinate precision profile declared by the validated envelope.</summary>
    public required string CoordinatePrecisionProfileId { get; init; }

    /// <summary>Spatial Reference declared by the validated envelope.</summary>
    public required string SpatialReferenceId { get; init; }

    /// <summary>Validator implementation version that produced this evidence.</summary>
    public required string ValidatorVersion { get; init; }

    public required long ValidatedAtUtcMs { get; init; }
}

/// <summary>
/// Opaque proof that real bytes were parsed and semantically validated by
/// <see cref="GeometryEnvelopeValidator"/>. Mirrors <see cref="AssetByteDigest"/>: the constructor
/// is private and the only factory is the validator itself, so no caller can assert
/// "this envelope is valid" without handing over the actual bytes. The proof carries the measured
/// content hash, which the persistence write path re-checks against the stored Asset row inside
/// the committing transaction.
/// </summary>
public sealed class EnvelopeValidationProof
{
    private EnvelopeValidationProof(
        string contentHash,
        long byteLength,
        string envelopeSchemaId,
        long envelopeSchemaVersion,
        string geometryFamily,
        int dimension,
        string axisOrder,
        string unit,
        string coordinatePrecisionProfileId,
        string spatialReferenceId)
    {
        ContentHash = contentHash;
        ByteLength = byteLength;
        EnvelopeSchemaId = envelopeSchemaId;
        EnvelopeSchemaVersion = envelopeSchemaVersion;
        GeometryFamily = geometryFamily;
        Dimension = dimension;
        AxisOrder = axisOrder;
        Unit = unit;
        CoordinatePrecisionProfileId = coordinatePrecisionProfileId;
        SpatialReferenceId = spatialReferenceId;
    }

    public string ContentHash { get; }

    public long ByteLength { get; }

    public string EnvelopeSchemaId { get; }

    public long EnvelopeSchemaVersion { get; }

    public string GeometryFamily { get; }

    public int Dimension { get; }

    public string AxisOrder { get; }

    public string Unit { get; }

    public string CoordinatePrecisionProfileId { get; }

    public string SpatialReferenceId { get; }

    public string ValidatorVersion => AssetEnvelopeValidationRules.ValidatorVersion;

    internal static EnvelopeValidationProof Create(
        string contentHash,
        long byteLength,
        GeometryEnvelopeFacts facts) => new(
            contentHash,
            byteLength,
            facts.FormatId,
            facts.FormatVersion,
            facts.GeometryFamily,
            facts.Dimension,
            facts.AxisOrder,
            facts.Unit,
            facts.CoordinatePrecisionProfileId,
            facts.SpatialReferenceId);
}

/// <summary>
/// The single trusted generator of envelope validation evidence (§4.3). It is the only path that
/// turns published Asset bytes into an <see cref="EnvelopeValidationProof"/>, and it never runs
/// inside a SQLite write transaction: file read, UTF-8 decode, JSON parse and hashing all happen
/// before the short publication transaction.
/// </summary>
public static class GeometryEnvelopeValidator
{
    private static readonly UTF8Encoding StrictUtf8 =
        new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>
    /// Validate the complete bytes of one Asset as a <c>worldview.geometry-json</c> envelope,
    /// checking every coordinate token exactly (B3/B4′) against the trusted immutable profile.
    /// PA-05 v2: the structural-only v1 path is withdrawn from evidence generation — a missing
    /// profile is a fail-closed rejection, never a silent downgrade. Any decode failure, parse
    /// failure, unsupported schema version, structural violation or coordinate-bound violation
    /// throws <see cref="CoreDomainDataException"/> and therefore produces no evidence at all.
    /// </summary>
    public static EnvelopeValidationProof Validate(byte[] bytes, CoordinatePrecisionProfileRecord precisionProfile)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        ArgumentNullException.ThrowIfNull(precisionProfile);
        if (bytes.Length == 0)
        {
            throw new CoreDomainDataException("geometry envelope 字节为空，无法通过 envelope 语义验证。");
        }

        string json;
        try
        {
            json = StrictUtf8.GetString(bytes);
        }
        catch (DecoderFallbackException ex)
        {
            throw new CoreDomainDataException(
                "geometry envelope 字节不是合法 UTF-8 文本，拒绝 envelope 语义验证。", ex);
        }

        var facts = GeometryAssetEnvelope.ValidateAndDescribe(json, precisionProfile);
        return EnvelopeValidationProof.Create(AssetRules.Sha256Hex(bytes), bytes.LongLength, facts);
    }
}

/// <summary>
/// FOUNDATION-01C-R2 §5.10 — publication authorization rules. Everything here is derived from
/// persisted records: the Asset row, the immutable evidence row, the manifest and the Map's
/// Spatial Reference. The same rules run in the Domain insertion gate and again inside the SQLite
/// adapter's committing transaction, so neither path can trust a caller-supplied assertion.
/// </summary>
public static class AssetEnvelopeValidationRules
{
    /// <summary>Supported envelope schema identifier.</summary>
    public const string EnvelopeSchemaId = GeometryAssetEnvelope.FormatId;

    /// <summary>
    /// Historical v1 validator version (structural-only semantics). v1 rows are retained as
    /// immutable non-authorizing evidence and are part of the persisted closed vocabulary so
    /// the version-keyed evidence table can hold both generations.
    /// </summary>
    public const string LegacyValidatorVersionV1 = "worldview.geometry-envelope-validator/v1";

    /// <summary>
    /// Current validator version (PA-05 v2: exact-decimal B3/B4′ per-coordinate validation).
    /// Evidence produced by any other version is not publication authorization (§4.4: a
    /// validator/schema change invalidates prior evidence and requires re-validation rather
    /// than silent acceptance). v1 evidence is retained as historical non-authorizing records.
    /// </summary>
    public const string ValidatorVersion = "worldview.geometry-envelope-validator/v2";

    /// <summary>
    /// Prove that one manifest component may be published: Verified Asset, matching immutable
    /// content hash, valid evidence bound to that hash, and evidence fields matching the manifest
    /// (family, dimension) plus the Map Spatial Reference (spatial reference identity, axis order,
    /// coordinate unit and precision policy).
    /// </summary>
    public static void RequirePublicationReady(
        AssetRecord asset,
        AssetEnvelopeValidationRecord? validation,
        GeometryComponentManifest manifest,
        SpatialReferenceDefinitionRecord spatialReference)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(spatialReference);

        if (asset.IntegrityState != AssetIntegrityState.Verified)
        {
            throw new CoreDomainConflictException(
                $"Asset {asset.AssetId:D} integrity_state 为 {asset.IntegrityState}；"
                + "只有 Verified Core Asset 可进入 first-slice 正式插入。");
        }

        var assetHash = NormalizeAssetHash(asset);
        var manifestHash = NormalizeManifestHash(manifest);
        if (!string.Equals(assetHash, manifestHash, StringComparison.Ordinal))
        {
            throw new CoreDomainConflictException(
                $"Asset {manifest.AssetId:D} 的 content_hash 与 Geometry Component "
                + $"{manifest.GeometryComponentId:D} 不一致，拒绝 first-slice geometry publication。");
        }

        if (validation is null)
        {
            throw new CoreDomainConflictException(
                $"Asset {manifest.AssetId:D} 缺少 geometry envelope validation evidence；"
                + "Verified 只证明字节与 hash 一致，不证明字节是合法 geometry envelope。拒绝正式插入。");
        }

        // Identity binding: evidence belongs to exactly this Project+Asset row.
        if (validation.ProjectId != asset.ProjectId || validation.AssetId != asset.AssetId)
        {
            throw new CoreDomainDataException(
                $"geometry envelope validation evidence 的 owner（{validation.ProjectId:D}/{validation.AssetId:D}）"
                + $"与 Asset {asset.AssetId:D}（Project {asset.ProjectId:D}）不一致（数据损坏）。");
        }

        // Content binding: evidence must describe exactly the bytes this Asset claims to hold.
        if (!string.Equals(validation.ContentHash, assetHash, StringComparison.Ordinal))
        {
            throw new CoreDomainConflictException(
                $"Asset {asset.AssetId:D} 的 envelope validation evidence 绑定 content_hash "
                + $"\"{validation.ContentHash}\"，与当前 Asset content_hash \"{assetHash}\" 不一致；"
                + "内容变化后旧证据失效，必须重新验证。");
        }

        if (validation.ByteLength != asset.ByteLength)
        {
            throw new CoreDomainConflictException(
                $"Asset {asset.AssetId:D} 的 envelope validation evidence 绑定 byte_length "
                + $"{validation.ByteLength}，与当前 Asset byte_length {asset.ByteLength} 不一致。");
        }

        // Schema binding: evidence must have been produced by a supported schema + validator.
        if (!string.Equals(validation.EnvelopeSchemaId, EnvelopeSchemaId, StringComparison.Ordinal))
        {
            throw new CoreDomainConflictException(
                $"envelope validation evidence 的 schema \"{validation.EnvelopeSchemaId}\" 不是受支持的 "
                + $"{EnvelopeSchemaId}，拒绝 formal geometry publication。");
        }

        if (!GeometryAssetEnvelope.IsSupportedFormatVersion(validation.EnvelopeSchemaVersion))
        {
            throw new CoreDomainConflictException(
                $"envelope validation evidence 的 schema version {validation.EnvelopeSchemaVersion} 不在受支持范围，"
                + "拒绝 formal geometry publication。");
        }

        if (!string.Equals(validation.ValidatorVersion, ValidatorVersion, StringComparison.Ordinal))
        {
            throw new CoreDomainConflictException(
                $"envelope validation evidence 的 validator version \"{validation.ValidatorVersion}\" "
                + $"不是当前受支持的 \"{ValidatorVersion}\"；验证器变更后必须重新验证。");
        }

        // Manifest binding: the validated envelope must describe the geometry the manifest claims.
        if (!string.Equals(validation.GeometryFamily, manifest.GeometryFamily, StringComparison.Ordinal))
        {
            throw new CoreDomainConflictException(
                $"Asset {asset.AssetId:D} 的 envelope geometry_family \"{validation.GeometryFamily}\" "
                + $"与 manifest geometry_family \"{manifest.GeometryFamily}\" 不一致，拒绝正式插入。");
        }

        if (validation.Dimension != manifest.Dimension
            || validation.Dimension != GeometryRules.SupportedDimension)
        {
            throw new CoreDomainConflictException(
                $"Asset {asset.AssetId:D} 的 envelope dimension {validation.Dimension} "
                + $"与 manifest dimension {manifest.Dimension} / V1 supported dimension "
                + $"{GeometryRules.SupportedDimension} 不一致，拒绝正式插入。");
        }

        // FOUNDATION-01C-R2.1 §4: coordinate interpretation is part of publication authorization.
        // The axis order and the unit decide what a coordinate pair *means*, so an envelope that
        // is internally valid but interprets its own tuples differently from the Map Spatial
        // Reference must not enter formal state. Neither value is defaulted, coerced or ignored
        // when missing.
        if (!Enum.TryParse<SpatialAxisOrder>(validation.AxisOrder, ignoreCase: false, out var evidenceAxisOrder)
            || !Enum.IsDefined(evidenceAxisOrder)
            || !GeometryAssetEnvelope.IsSupportedAxisOrder(validation.AxisOrder))
        {
            throw new CoreDomainDataException(
                $"Asset {asset.AssetId:D} 的 envelope validation evidence axis_order "
                + $"\"{validation.AxisOrder}\" 不是受支持的坐标轴顺序（数据损坏）。");
        }

        if (evidenceAxisOrder != spatialReference.AxisOrder)
        {
            throw new CoreDomainConflictException(
                $"Asset {asset.AssetId:D} 的 envelope axis_order \"{validation.AxisOrder}\" "
                + $"与 Map Spatial Reference \"{spatialReference.SpatialReferenceId}\" 的 axis_order "
                + $"\"{spatialReference.AxisOrder}\" 不一致；坐标系解释不同，拒绝正式插入。");
        }

        if (!GeometryAssetEnvelope.IsSupportedUnit(validation.Unit))
        {
            throw new CoreDomainDataException(
                $"Asset {asset.AssetId:D} 的 envelope validation evidence unit "
                + $"\"{validation.Unit}\" 不在受支持词汇内（数据损坏或旧验证器产物）。");
        }

        if (!string.Equals(validation.Unit, spatialReference.CoordinateUnit, StringComparison.Ordinal))
        {
            throw new CoreDomainConflictException(
                $"Asset {asset.AssetId:D} 的 envelope unit \"{validation.Unit}\" "
                + $"与 Map Spatial Reference \"{spatialReference.SpatialReferenceId}\" 的 coordinate_unit "
                + $"\"{spatialReference.CoordinateUnit}\" 不一致；本包不提供单位换算，拒绝正式插入。");
        }

        // Spatial Reference binding: evidence precision policy and SR must equal the Map's.
        var profile = spatialReference.PrecisionProfile
            ?? throw new CoreDomainConflictException(GeometryPublicationPrecisionGate.MissingProfileMessage);
        if (!string.Equals(
            validation.CoordinatePrecisionProfileId, profile.ProfileId, StringComparison.Ordinal))
        {
            throw new CoreDomainConflictException(
                $"Asset {asset.AssetId:D} 的 envelope coordinate_precision_profile_id "
                + $"\"{validation.CoordinatePrecisionProfileId}\" 与 Spatial Reference 的 precision profile "
                + $"\"{profile.ProfileId}\" 不一致，拒绝正式插入。");
        }

        if (!string.Equals(
            validation.SpatialReferenceId, spatialReference.SpatialReferenceId, StringComparison.Ordinal))
        {
            throw new CoreDomainConflictException(
                $"Asset {asset.AssetId:D} 的 envelope spatial_reference_id "
                + $"\"{validation.SpatialReferenceId}\" 与 Map Spatial Reference "
                + $"\"{spatialReference.SpatialReferenceId}\" 不一致，拒绝正式插入。");
        }

        if (!string.Equals(
            validation.SpatialReferenceId, manifest.SpatialReferenceId, StringComparison.Ordinal))
        {
            throw new CoreDomainConflictException(
                $"Asset {asset.AssetId:D} 的 envelope spatial_reference_id "
                + $"\"{validation.SpatialReferenceId}\" 与 manifest spatial_reference_id "
                + $"\"{manifest.SpatialReferenceId}\" 不一致，拒绝正式插入。");
        }
    }

    private static string NormalizeAssetHash(AssetRecord asset)
    {
        try
        {
            return AssetRules.NormalizeContentHash(asset.ContentHash);
        }
        catch (ArgumentException ex)
        {
            throw new CoreDomainDataException(
                $"Asset {asset.AssetId:D} 的 content_hash 格式非法（数据损坏）。", ex);
        }
    }

    private static string NormalizeManifestHash(GeometryComponentManifest manifest)
    {
        try
        {
            return AssetRules.NormalizeContentHash(manifest.ContentHash);
        }
        catch (ArgumentException)
        {
            throw new CoreDomainConflictException(
                $"Geometry Component {manifest.GeometryComponentId:D} 的 content_hash 非法。");
        }
    }
}
