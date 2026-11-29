using System;
using System.Text;
using System.Text.Json;
using WorldView.Domain.Assets;
using WorldView.Domain.Geometry;
using WorldView.Domain.Maps;
using WorldView.Domain.Persistence;
using Xunit;

namespace WorldView.Domain.Tests.Geometry;

/// <summary>
/// FOUNDATION-01C-R2: geometry envelope semantic validation evidence is a distinct fact from
/// Asset integrity. These tests pin the trusted generator (bytes → facts) and the publication
/// authorization rules (persisted evidence vs manifest vs Map Spatial Reference).
/// </summary>
public sealed class AssetEnvelopeValidationTests
{
    private const string ProfileId = "test-r2:precision-v1";
    private const string SpatialReferenceId = "test-r2:local-cartesian-v1";
    private const string OtherProfileId = "test-r2:precision-v2";

    // ---- Trusted generator: bytes → facts ----

    [Fact]
    public void Validator_ReportsFactsDeclaredByTheBytes()
    {
        var bytes = EnvelopeBytes("polygon");

        var proof = GeometryEnvelopeValidator.Validate(bytes);

        Assert.Equal(GeometryAssetEnvelope.FormatId, proof.EnvelopeSchemaId);
        Assert.Equal(1, proof.EnvelopeSchemaVersion);
        Assert.Equal("polygon", proof.GeometryFamily);
        Assert.Equal(2, proof.Dimension);
        Assert.Equal(ProfileId, proof.CoordinatePrecisionProfileId);
        Assert.Equal(SpatialReferenceId, proof.SpatialReferenceId);
        Assert.Equal(AssetRules.Sha256Hex(bytes), proof.ContentHash);
        Assert.Equal(bytes.LongLength, proof.ByteLength);
        Assert.Equal(AssetEnvelopeValidationRules.ValidatorVersion, proof.ValidatorVersion);
    }

    [Fact]
    public void Validator_RejectsNonJsonBytes()
    {
        var bytes = Encoding.UTF8.GetBytes("this is not a geometry envelope");

        var error = Assert.Throws<CoreDomainDataException>(() => GeometryEnvelopeValidator.Validate(bytes));
        Assert.Contains("不可解析", error.Message);
    }

    [Fact]
    public void Validator_RejectsInvalidUtf8Bytes()
    {
        var bytes = new byte[] { 0x7B, 0xFF, 0xFE, 0x7D };

        var error = Assert.Throws<CoreDomainDataException>(() => GeometryEnvelopeValidator.Validate(bytes));
        Assert.Contains("UTF-8", error.Message);
    }

    [Fact]
    public void Validator_RejectsEmptyBytes()
    {
        Assert.Throws<CoreDomainDataException>(() => GeometryEnvelopeValidator.Validate(Array.Empty<byte>()));
    }

    [Fact]
    public void Validator_RejectsUnsupportedSchemaVersion()
    {
        var bytes = EnvelopeBytes("point", formatVersion: 2);

        var error = Assert.Throws<CoreDomainDataException>(() => GeometryEnvelopeValidator.Validate(bytes));
        Assert.Contains("format_version", error.Message);
    }

    [Fact]
    public void Validator_RejectsUnsupportedDimension()
    {
        var bytes = EnvelopeBytes("point", dimension: 3);

        var error = Assert.Throws<CoreDomainDataException>(() => GeometryEnvelopeValidator.Validate(bytes));
        Assert.Contains("dimension", error.Message);
    }

    [Fact]
    public void Validator_RejectsFamilyThatDoesNotMatchBodyShape()
    {
        // Declares polygon but carries a single position.
        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new
        {
            format_id = GeometryAssetEnvelope.FormatId,
            format_version = 1,
            spatial_reference_id = SpatialReferenceId,
            axis_order = "XY",
            unit = "m",
            coordinate_precision_profile_id = ProfileId,
            geometry_family = "polygon",
            dimension = 2,
            body = new double[] { 1, 2 },
        }));

        Assert.Throws<CoreDomainDataException>(() => GeometryEnvelopeValidator.Validate(bytes));
    }

    [Fact]
    public void Validator_RejectsForeignFormatId()
    {
        var bytes = Encoding.UTF8.GetBytes(
            """{"format_id":"other.format","format_version":1,"spatial_reference_id":"s","axis_order":"XY","unit":"m","coordinate_precision_profile_id":"p","geometry_family":"point","dimension":2,"body":[1,2]}""");

        Assert.Throws<CoreDomainDataException>(() => GeometryEnvelopeValidator.Validate(bytes));
    }

    [Fact]
    public void Proof_IsBoundToExactBytes()
    {
        var first = GeometryEnvelopeValidator.Validate(EnvelopeBytes("point"));
        var second = GeometryEnvelopeValidator.Validate(EnvelopeBytes("point", coordinates: [9, 9]));

        Assert.NotEqual(first.ContentHash, second.ContentHash);
        Assert.Equal("point", first.GeometryFamily);
        Assert.Equal("point", second.GeometryFamily);
    }

    // ---- Publication authorization: persisted evidence vs manifest vs Map SR ----

    [Fact]
    public void Rules_AcceptCompleteMatchingEvidence()
    {
        var (asset, evidence, manifest) = Matching();

        AssetEnvelopeValidationRules.RequirePublicationReady(asset, evidence, manifest, SpatialReference());
    }

    [Fact]
    public void Rules_RejectMissingEvidence()
    {
        var (asset, _, manifest) = Matching();

        var error = Assert.Throws<CoreDomainConflictException>(() =>
            AssetEnvelopeValidationRules.RequirePublicationReady(asset, null, manifest, SpatialReference()));
        Assert.Contains("evidence", error.Message);
    }

    [Fact]
    public void Rules_RejectUnverifiedAsset()
    {
        var (asset, evidence, manifest) = Matching();

        var error = Assert.Throws<CoreDomainConflictException>(() =>
            AssetEnvelopeValidationRules.RequirePublicationReady(
                asset with { IntegrityState = AssetIntegrityState.Unverified },
                evidence, manifest, SpatialReference()));
        Assert.Contains("Verified", error.Message);
    }

    [Fact]
    public void Rules_RejectManifestHashMismatch()
    {
        var (asset, evidence, manifest) = Matching();

        var error = Assert.Throws<CoreDomainConflictException>(() =>
            AssetEnvelopeValidationRules.RequirePublicationReady(
                asset, evidence, manifest with { ContentHash = new string('a', 64) }, SpatialReference()));
        Assert.Contains("content_hash", error.Message);
    }

    [Fact]
    public void Rules_RejectEvidenceBoundToAnotherContentHash()
    {
        var (asset, evidence, manifest) = Matching();

        var error = Assert.Throws<CoreDomainConflictException>(() =>
            AssetEnvelopeValidationRules.RequirePublicationReady(
                asset, evidence with { ContentHash = new string('b', 64) }, manifest, SpatialReference()));
        Assert.Contains("content_hash", error.Message);
    }

    [Fact]
    public void Rules_RejectEvidenceBoundToAnotherByteLength()
    {
        var (asset, evidence, manifest) = Matching();

        var error = Assert.Throws<CoreDomainConflictException>(() =>
            AssetEnvelopeValidationRules.RequirePublicationReady(
                asset, evidence with { ByteLength = asset.ByteLength + 1 }, manifest, SpatialReference()));
        Assert.Contains("byte_length", error.Message);
    }

    [Fact]
    public void Rules_RejectEvidenceOwnedByAnotherAsset()
    {
        var (asset, evidence, manifest) = Matching();

        Assert.Throws<CoreDomainDataException>(() =>
            AssetEnvelopeValidationRules.RequirePublicationReady(
                asset, evidence with { AssetId = Guid.NewGuid() }, manifest, SpatialReference()));
    }

    [Fact]
    public void Rules_RejectUnsupportedSchemaId()
    {
        var (asset, evidence, manifest) = Matching();

        var error = Assert.Throws<CoreDomainConflictException>(() =>
            AssetEnvelopeValidationRules.RequirePublicationReady(
                asset, evidence with { EnvelopeSchemaId = "other.format" }, manifest, SpatialReference()));
        Assert.Contains("schema", error.Message);
    }

    [Fact]
    public void Rules_RejectUnsupportedSchemaVersion()
    {
        var (asset, evidence, manifest) = Matching();

        var error = Assert.Throws<CoreDomainConflictException>(() =>
            AssetEnvelopeValidationRules.RequirePublicationReady(
                asset, evidence with { EnvelopeSchemaVersion = 2 }, manifest, SpatialReference()));
        Assert.Contains("schema version", error.Message);
    }

    [Fact]
    public void Rules_RejectUnknownValidatorVersion()
    {
        var (asset, evidence, manifest) = Matching();

        var error = Assert.Throws<CoreDomainConflictException>(() =>
            AssetEnvelopeValidationRules.RequirePublicationReady(
                asset, evidence with { ValidatorVersion = "worldview.geometry-envelope-validator/v0" },
                manifest, SpatialReference()));
        Assert.Contains("validator version", error.Message);
    }

    [Fact]
    public void Rules_RejectFamilyMismatch()
    {
        var (asset, evidence, manifest) = Matching();

        var error = Assert.Throws<CoreDomainConflictException>(() =>
            AssetEnvelopeValidationRules.RequirePublicationReady(
                asset, evidence with { GeometryFamily = "multi_line_string" }, manifest, SpatialReference()));
        Assert.Contains("geometry_family", error.Message);
    }

    [Fact]
    public void Rules_RejectDimensionMismatch()
    {
        var (asset, evidence, manifest) = Matching();

        var error = Assert.Throws<CoreDomainConflictException>(() =>
            AssetEnvelopeValidationRules.RequirePublicationReady(
                asset, evidence with { Dimension = 3 }, manifest, SpatialReference()));
        Assert.Contains("dimension", error.Message);
    }

    [Fact]
    public void Rules_RejectPrecisionProfileMismatch()
    {
        var (asset, evidence, manifest) = Matching();

        var error = Assert.Throws<CoreDomainConflictException>(() =>
            AssetEnvelopeValidationRules.RequirePublicationReady(
                asset, evidence with { CoordinatePrecisionProfileId = OtherProfileId },
                manifest, SpatialReference()));
        Assert.Contains("precision profile", error.Message);
    }

    [Fact]
    public void Rules_RejectSpatialReferenceMismatch()
    {
        var (asset, evidence, manifest) = Matching();

        var error = Assert.Throws<CoreDomainConflictException>(() =>
            AssetEnvelopeValidationRules.RequirePublicationReady(
                asset, evidence with { SpatialReferenceId = "other:sr" }, manifest, SpatialReference()));
        Assert.Contains("Spatial Reference", error.Message);
    }

    [Fact]
    public void Rules_RejectEvidenceWithoutPrecisionPolicy()
    {
        var (asset, evidence, manifest) = Matching();

        var error = Assert.Throws<CoreDomainConflictException>(() =>
            AssetEnvelopeValidationRules.RequirePublicationReady(
                asset, evidence, manifest, SpatialReference() with { PrecisionProfile = null }));
        Assert.Contains("precision policy is not defined", error.Message);
    }

    // ---- fixtures ----

    private static (AssetRecord Asset, AssetEnvelopeValidationRecord Evidence, GeometryComponentManifest Manifest)
        Matching()
    {
        var bytes = EnvelopeBytes("point");
        var proof = GeometryEnvelopeValidator.Validate(bytes);
        var assetId = Guid.NewGuid();
        var projectId = Guid.NewGuid();

        var asset = new AssetRecord
        {
            AssetId = assetId,
            ProjectId = projectId,
            ContentHash = proof.ContentHash,
            HashAlgorithm = "sha-256",
            ByteLength = proof.ByteLength,
            MediaType = "application/json",
            FormatVersion = "1",
            RelativePath = AssetRules.ContentAddressedRelativePath(proof.ContentHash),
            PublicationState = AssetPublicationState.Published,
            IntegrityState = AssetIntegrityState.Verified,
            CreatedAtUtcMs = 1,
        };

        var evidence = new AssetEnvelopeValidationRecord
        {
            ProjectId = projectId,
            AssetId = assetId,
            ContentHash = proof.ContentHash,
            ByteLength = proof.ByteLength,
            EnvelopeSchemaId = proof.EnvelopeSchemaId,
            EnvelopeSchemaVersion = proof.EnvelopeSchemaVersion,
            GeometryFamily = proof.GeometryFamily,
            Dimension = proof.Dimension,
            CoordinatePrecisionProfileId = proof.CoordinatePrecisionProfileId,
            SpatialReferenceId = proof.SpatialReferenceId,
            ValidatorVersion = proof.ValidatorVersion,
            ValidatedAtUtcMs = 2,
        };

        var manifest = new GeometryComponentManifest
        {
            GeometryComponentId = Guid.NewGuid(),
            GeometryRole = "location",
            GeometryFamily = "point",
            Dimension = 2,
            SpatialReferenceId = SpatialReferenceId,
            GeometrySchemaVersion = 1,
            AssetId = assetId,
            ContentHash = proof.ContentHash,
        };

        return (asset, evidence, manifest);
    }

    private static SpatialReferenceDefinitionRecord SpatialReference() => new()
    {
        ProjectId = Guid.NewGuid(),
        SpatialReferenceId = SpatialReferenceId,
        DefinitionVersion = 1,
        Kind = SpatialReferenceKind.LocalCartesian,
        CoordinateUnit = "m",
        AxisOrder = SpatialAxisOrder.XY,
        Dimension = 2,
        ValidDomainJson = """{"max_x":"1000000","max_y":"1000000","min_x":"-1000000","min_y":"-1000000"}""",
        WrapBehavior = SpatialWrapBehavior.None,
        VerticalReferenceId = null,
        PrecisionProfile = new CoordinatePrecisionProfileRecord
        {
            ProfileId = ProfileId,
            Version = 1,
            CoordinateUnit = "m",
            AxisOrder = SpatialAxisOrder.XY,
            NumericRepresentation = "decimal",
            MaximumAbsoluteQuantizationError = 0.000001m,
            RoundingMode = MidpointRounding.ToEven,
            MinimumAuthoringTolerance = 0.001m,
            SmallestMeaningfulFeatureSize = 0.01m,
        },
        DefinitionParametersJson = """{"origin_x":"0","origin_y":"0"}""",
        MeasurementCapabilitiesJson = """{"area":true,"distance":true}""",
        ProvenanceJson = """{"source":"test-fixture"}""",
        DefinitionFingerprint = string.Empty,
        CreatedAtUtcMs = 1,
    };

    private static byte[] EnvelopeBytes(
        string family,
        long formatVersion = 1,
        int dimension = 2,
        double[]? coordinates = null)
    {
        object body = family switch
        {
            "point" => coordinates ?? [1, 2],
            "polygon" => new[] { new double[][] { [0, 0], [4, 0], [4, 4], [0, 0] } },
            "multi_line_string" => new[] { new double[][] { [1, 2], [3, 4] } },
            _ => new double[][] { [1, 2], [3, 4] },
        };

        return Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new
        {
            format_id = GeometryAssetEnvelope.FormatId,
            format_version = formatVersion,
            spatial_reference_id = SpatialReferenceId,
            axis_order = "XY",
            unit = "m",
            coordinate_precision_profile_id = ProfileId,
            geometry_family = family,
            dimension,
            body,
        }));
    }
}
