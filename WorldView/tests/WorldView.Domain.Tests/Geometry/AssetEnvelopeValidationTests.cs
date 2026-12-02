using System;
using System.Collections.Generic;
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

        var proof = GeometryEnvelopeValidator.Validate(bytes, ExactProfile());

        Assert.Equal(GeometryAssetEnvelope.FormatId, proof.EnvelopeSchemaId);
        Assert.Equal(1, proof.EnvelopeSchemaVersion);
        Assert.Equal("polygon", proof.GeometryFamily);
        Assert.Equal(2, proof.Dimension);
        Assert.Equal("XY", proof.AxisOrder);
        Assert.Equal("world-unit", proof.Unit);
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

        var error = Assert.Throws<CoreDomainDataException>(() => GeometryEnvelopeValidator.Validate(bytes, ExactProfile()));
        Assert.Contains("不可解析", error.Message);
    }

    [Fact]
    public void Validator_RejectsInvalidUtf8Bytes()
    {
        var bytes = new byte[] { 0x7B, 0xFF, 0xFE, 0x7D };

        var error = Assert.Throws<CoreDomainDataException>(() => GeometryEnvelopeValidator.Validate(bytes, ExactProfile()));
        Assert.Contains("UTF-8", error.Message);
    }

    [Fact]
    public void Validator_RejectsEmptyBytes()
    {
        Assert.Throws<CoreDomainDataException>(() => GeometryEnvelopeValidator.Validate(Array.Empty<byte>(), ExactProfile()));
    }

    [Fact]
    public void Validator_RejectsUnsupportedSchemaVersion()
    {
        var bytes = EnvelopeBytes("point", formatVersion: 2);

        var error = Assert.Throws<CoreDomainDataException>(() => GeometryEnvelopeValidator.Validate(bytes, ExactProfile()));
        Assert.Contains("format_version", error.Message);
    }

    [Fact]
    public void Validator_RejectsUnsupportedDimension()
    {
        var bytes = EnvelopeBytes("point", dimension: 3);

        var error = Assert.Throws<CoreDomainDataException>(() => GeometryEnvelopeValidator.Validate(bytes, ExactProfile()));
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
            unit = "world-unit",
            coordinate_precision_profile_id = ProfileId,
            geometry_family = "polygon",
            dimension = 2,
            body = new double[] { 1, 2 },
        }));

        Assert.Throws<CoreDomainDataException>(() => GeometryEnvelopeValidator.Validate(bytes, ExactProfile()));
    }

    [Fact]
    public void Validator_RejectsForeignFormatId()
    {
        var bytes = Encoding.UTF8.GetBytes(
            """{"format_id":"other.format","format_version":1,"spatial_reference_id":"s","axis_order":"XY","unit":"world-unit","coordinate_precision_profile_id":"p","geometry_family":"point","dimension":2,"body":[1,2]}""");

        Assert.Throws<CoreDomainDataException>(() => GeometryEnvelopeValidator.Validate(bytes, ExactProfile()));
    }

    // ---- Closure remediation: empty Multi geometry is not a geometry ----

    [Theory]
    [InlineData("multi_point")]
    [InlineData("multi_line_string")]
    [InlineData("multi_polygon")]
    public void Validator_RejectsEmptyMultiGeometryBody(string family)
    {
        // An empty top-level array would otherwise satisfy River.centerline / Landmass.extent
        // manifest cardinality while the actual geometry body is empty.
        var bytes = Encoding.UTF8.GetBytes(
            "{\"format_id\":\"" + GeometryAssetEnvelope.FormatId + "\",\"format_version\":1,"
            + "\"spatial_reference_id\":\"" + SpatialReferenceId + "\",\"axis_order\":\"XY\","
            + "\"unit\":\"world-unit\",\"coordinate_precision_profile_id\":\"" + ProfileId + "\","
            + "\"geometry_family\":\"" + family + "\",\"dimension\":2,\"body\":[]}");

        var error = Assert.Throws<CoreDomainDataException>(() => GeometryEnvelopeValidator.Validate(bytes, ExactProfile()));
        Assert.Contains("空数组", error.Message);
    }

    [Fact]
    public void Validator_AcceptsNonEmptyMultiGeometryBodies()
    {
        var multiLine = Encoding.UTF8.GetBytes(
            "{\"format_id\":\"" + GeometryAssetEnvelope.FormatId + "\",\"format_version\":1,"
            + "\"spatial_reference_id\":\"" + SpatialReferenceId + "\",\"axis_order\":\"XY\","
            + "\"unit\":\"world-unit\",\"coordinate_precision_profile_id\":\"" + ProfileId + "\","
            + "\"geometry_family\":\"multi_line_string\",\"dimension\":2,"
            + "\"body\":[[[1,2],[3,4]],[[5,6],[7,8]]]}");
        var multiPolygon = Encoding.UTF8.GetBytes(
            "{\"format_id\":\"" + GeometryAssetEnvelope.FormatId + "\",\"format_version\":1,"
            + "\"spatial_reference_id\":\"" + SpatialReferenceId + "\",\"axis_order\":\"XY\","
            + "\"unit\":\"world-unit\",\"coordinate_precision_profile_id\":\"" + ProfileId + "\","
            + "\"geometry_family\":\"multi_polygon\",\"dimension\":2,"
            + "\"body\":[[[[0,0],[4,0],[4,4],[0,0]]]]}");

        Assert.Equal("multi_line_string", GeometryEnvelopeValidator.Validate(multiLine, ExactProfile()).GeometryFamily);
        Assert.Equal("multi_polygon", GeometryEnvelopeValidator.Validate(multiPolygon, ExactProfile()).GeometryFamily);
    }

    [Fact]
    public void Proof_IsBoundToExactBytes()    {
        var first = GeometryEnvelopeValidator.Validate(EnvelopeBytes("point"), ExactProfile());
        var second = GeometryEnvelopeValidator.Validate(EnvelopeBytes("point", coordinates: [9, 9]), ExactProfile());

        Assert.NotEqual(first.ContentHash, second.ContentHash);
        Assert.Equal("point", first.GeometryFamily);
        Assert.Equal("point", second.GeometryFamily);
    }

    // ---- R2.1: axis order and unit are envelope facts, not formatting noise ----

    [Fact]
    public void Validator_ReportsAxisOrderAndUnitDeclaredByTheBytes()
    {
        var proof = GeometryEnvelopeValidator.Validate(EnvelopeBytes("point", axisOrder: "YX", unit: "world-unit"), ExactProfile());

        Assert.Equal("YX", proof.AxisOrder);
        Assert.Equal("world-unit", proof.Unit);
    }

    [Theory]
    [InlineData("")]
    [InlineData("ZYX")]
    [InlineData("xy")]
    [InlineData("XY ")]
    [InlineData("X")]
    public void Validator_RejectsUnsupportedAxisOrder(string axisOrder)
    {
        var bytes = EnvelopeBytes("point", axisOrder: axisOrder);

        var error = Assert.Throws<CoreDomainDataException>(() => GeometryEnvelopeValidator.Validate(bytes, ExactProfile()));
        Assert.Contains("axis_order", error.Message);
    }

    [Fact]
    public void Validator_RejectsMissingAxisOrder()
    {
        var bytes = EnvelopeWithout("axis_order");

        var error = Assert.Throws<CoreDomainDataException>(() => GeometryEnvelopeValidator.Validate(bytes, ExactProfile()));
        Assert.Contains("axis_order", error.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(" m")]
    [InlineData("m ")]
    [InlineData("m")]
    [InlineData("meters")]
    [InlineData("feet")]
    [InlineData("World-Unit")]
    public void Validator_RejectsUnsupportedUnit(string unit)
    {
        var bytes = EnvelopeBytes("point", unit: unit);

        var error = Assert.Throws<CoreDomainDataException>(() => GeometryEnvelopeValidator.Validate(bytes, ExactProfile()));
        Assert.Contains("unit", error.Message);
    }

    [Fact]
    public void Validator_RejectsMissingUnit()
    {
        var bytes = EnvelopeWithout("unit");

        var error = Assert.Throws<CoreDomainDataException>(() => GeometryEnvelopeValidator.Validate(bytes, ExactProfile()));
        Assert.Contains("unit", error.Message);
    }


    [Fact]
    public void Validator_DoesNotCoerceAxisOrder()
    {
        // A YX envelope keeps YX: it is not normalized to XY, and its content hash therefore
        // differs from the XY envelope built from the same numbers.
        var xy = GeometryEnvelopeValidator.Validate(EnvelopeBytes("point", axisOrder: "XY"), ExactProfile());
        var yx = GeometryEnvelopeValidator.Validate(EnvelopeBytes("point", axisOrder: "YX"), ExactProfile());

        Assert.Equal("XY", xy.AxisOrder);
        Assert.Equal("YX", yx.AxisOrder);
        Assert.NotEqual(xy.ContentHash, yx.ContentHash);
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

    [Fact]
    public void Rules_RejectEvidenceAxisOrderMismatch()
    {
        // The bytes really do declare YX, so the evidence is honest; the Map frame is XY.
        var (asset, evidence, manifest) = Matching(EnvelopeBytes("point", axisOrder: "YX"));

        var error = Assert.Throws<CoreDomainConflictException>(() =>
            AssetEnvelopeValidationRules.RequirePublicationReady(
                asset, evidence, manifest, SpatialReference()));
        Assert.Contains("axis_order", error.Message);
    }

    [Fact]
    public void Rules_RejectEvidenceUnitMismatch()
    {
        // The evidence is genuine (world-unit). This Spatial Reference declares a physical unit,
        // which V1 cannot interpret without a conversion contract, so publication stays closed.
        var (asset, evidence, manifest) = Matching();
        var metricFrame = SpatialReference() with
        {
            CoordinateUnit = "m",
            PrecisionProfile = SpatialReference().PrecisionProfile! with { CoordinateUnit = "m" },
        };

        var error = Assert.Throws<CoreDomainConflictException>(() =>
            AssetEnvelopeValidationRules.RequirePublicationReady(
                asset, evidence, manifest, metricFrame));
        Assert.Contains("unit", error.Message);
    }

    [Fact]
    public void Rules_AcceptEvidenceWhenMapFrameItselfIsYX()
    {
        // The rule compares against the Map frame; it is not hard-wired to XY.
        var (asset, evidence, manifest) = Matching(EnvelopeBytes("point", axisOrder: "YX"));
        var spatialReference = SpatialReference() with { AxisOrder = SpatialAxisOrder.YX };
        spatialReference = spatialReference with
        {
            PrecisionProfile = spatialReference.PrecisionProfile! with { AxisOrder = SpatialAxisOrder.YX },
        };

        AssetEnvelopeValidationRules.RequirePublicationReady(asset, evidence, manifest, spatialReference);
    }

    [Fact]
    public void Rules_RejectEvidenceWithUnknownAxisOrder()
    {
        var (asset, evidence, manifest) = Matching();
        var unknown = evidence with { AxisOrder = "ZYX" };

        var error = Assert.Throws<CoreDomainDataException>(() =>
            AssetEnvelopeValidationRules.RequirePublicationReady(
                asset, unknown, manifest, SpatialReference()));
        Assert.Contains("axis_order", error.Message);
    }

    [Theory]
    [InlineData(" m ")]
    [InlineData("meters")]
    [InlineData("")]
    public void Rules_RejectEvidenceWithUnsupportedUnit(string unit)
    {
        var (asset, evidence, manifest) = Matching();
        var forged = evidence with { Unit = unit };

        var error = Assert.Throws<CoreDomainDataException>(() =>
            AssetEnvelopeValidationRules.RequirePublicationReady(
                asset, forged, manifest, SpatialReference()));
        Assert.Contains("unit", error.Message);
    }

    // ---- fixtures ----

    private static (AssetRecord Asset, AssetEnvelopeValidationRecord Evidence, GeometryComponentManifest Manifest)
        Matching(byte[]? envelopeBytes = null)
    {
        var bytes = envelopeBytes ?? EnvelopeBytes("point");
        var proof = GeometryEnvelopeValidator.Validate(bytes, ExactProfile());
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
            AxisOrder = proof.AxisOrder,
            Unit = proof.Unit,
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

    /// <summary>PA-05：validator v2 需要可信的 r10 形状 profile（decimal-fixed/2）。</summary>
    internal static CoordinatePrecisionProfileRecord ExactProfile() => new()
    {
        ProfileId = ProfileId,
        Version = 1,
        CoordinateUnit = "world-unit",
        AxisOrder = SpatialAxisOrder.XY,
        NumericRepresentation = "decimal-fixed/2",
        MaximumAbsoluteQuantizationError = 0.05m,
        RoundingMode = MidpointRounding.ToEven,
        MinimumAuthoringTolerance = 0.5m,
        SmallestMeaningfulFeatureSize = 1m,
    };

    private static SpatialReferenceDefinitionRecord SpatialReference() => new()
    {
        ProjectId = Guid.NewGuid(),
        SpatialReferenceId = SpatialReferenceId,
        DefinitionVersion = 1,
        Kind = SpatialReferenceKind.LocalCartesian,
        CoordinateUnit = "world-unit",
        AxisOrder = SpatialAxisOrder.XY,
        Dimension = 2,
        ValidDomainJson = """{"max_x":"1000000","max_y":"1000000","min_x":"-1000000","min_y":"-1000000"}""",
        WrapBehavior = SpatialWrapBehavior.None,
        VerticalReferenceId = null,
        PrecisionProfile = ExactProfile(),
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
        double[]? coordinates = null,
        string axisOrder = "XY",
        string unit = "world-unit")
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
            axis_order = axisOrder,
            unit,
            coordinate_precision_profile_id = ProfileId,
            geometry_family = family,
            dimension,
            body,
        }));
    }

    /// <summary>An otherwise valid envelope with one required property removed.</summary>
    private static byte[] EnvelopeWithout(string property)
    {
        var elements = new List<string>
        {
            $"\"format_id\":\"{GeometryAssetEnvelope.FormatId}\"",
            "\"format_version\":1",
            $"\"spatial_reference_id\":\"{SpatialReferenceId}\"",
            "\"axis_order\":\"XY\"",
            "\"unit\":\"world-unit\"",
            $"\"coordinate_precision_profile_id\":\"{ProfileId}\"",
            "\"geometry_family\":\"point\"",
            "\"dimension\":2",
            "\"body\":[1,2]",
        };
        elements.RemoveAll(x => x.StartsWith($"\"{property}\":", StringComparison.Ordinal));
        return Encoding.UTF8.GetBytes("{" + string.Join(",", elements) + "}");
    }
}
