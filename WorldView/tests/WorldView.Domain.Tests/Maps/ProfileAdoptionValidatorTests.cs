using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using WorldView.Domain.Maps;
using WorldView.Domain.Fields;
using WorldView.Domain.Objects;
using Xunit;

namespace WorldView.Domain.Tests.Maps;

public sealed class ProfileAdoptionValidatorTests
{
    private static readonly Guid ProjectId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid MapId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid RevisionId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid OtherGuid = Guid.Parse("99999999-9999-9999-9999-999999999999");

    private static SpatialReferenceDefinitionRecord DefaultDefinition() =>
        SpatialReferenceRules.CreateDefaultLocalCartesian(ProjectId, MapId, 0);

    private static ProfileAdoptionFacts Facts(
        decimal s = 1m,
        decimal minX = -1m,
        decimal minY = -1m,
        decimal maxX = 1m,
        decimal maxY = 1m,
        SpatialReferenceDefinitionRecord? definition = null,
        Guid? mapId = null,
        Guid? revisionId = null,
        long cursorVersion = 1,
        IReadOnlyCollection<string>? reserved = null) => new()
        {
            MapId = mapId ?? MapId,
            CurrentDefinition = definition ?? DefaultDefinition(),
            ActiveRevisionId = revisionId ?? RevisionId,
            CursorVersion = cursorVersion,
            Extent = new MapExtent(minX, minY, maxX, maxY),
            S = s,
            ReservedSpatialReferenceIds = reserved,
        };

    private static ProfileAdoptionCandidate Accepted(ProfileAdoptionFacts? facts = null)
    {
        var result = ProfileAdoptionValidator.Validate(facts ?? Facts());
        Assert.True(result.Accepted, $"Expected acceptance, got {result.Rejection}: {result.RejectionDetail}");
        return result.Candidate!;
    }

    private static decimal DecimalFromParts(BigInteger coefficient, int scale)
    {
        Assert.True(ExactDecimalText.TryCreateDecimal(false, coefficient, scale, out var value));
        return value;
    }

    private static string ReplaceOnce(string text, string oldValue, string newValue)
    {
        Assert.Contains(oldValue, text);
        return text.Replace(oldValue, newValue);
    }

    [Fact]
    public void Validate_ProducesExactProfileAndStrictProvenance()
    {
        var candidate = Accepted();
        Assert.Equal("1", ExactDecimalText.Format(candidate.Profile.SmallestMeaningfulFeatureSize));
        Assert.Equal("0.5", ExactDecimalText.Format(candidate.T));
        Assert.Equal("0.5", ExactDecimalText.Format(candidate.Profile.MinimumAuthoringTolerance));
        Assert.Equal("0.05", ExactDecimalText.Format(candidate.Q));
        Assert.Equal("0.05", ExactDecimalText.Format(candidate.Profile.MaximumAbsoluteQuantizationError));
        Assert.Equal(1, candidate.PStar);
        Assert.Equal("decimal-fixed/1", candidate.Profile.NumericRepresentation);
        Assert.Equal(MidpointRounding.ToEven, candidate.Profile.RoundingMode);
        Assert.Equal(2, candidate.DefinitionVersion);
        Assert.Equal($"profile-{MapId:N}-v2", candidate.Profile.ProfileId);
        Assert.StartsWith($"adopted-profile-{MapId:N}-v2-", candidate.SpatialReferenceId);
        Assert.Equal(candidate.Profile.CoordinateUnit, candidate.FrameSource.CoordinateUnit);
        Assert.Equal(candidate.FrameSource.ValidDomainJson, candidate.CreateDefinition(1, "fp").ValidDomainJson);

        using var document = JsonDocument.Parse(candidate.ProvenanceJson);
        var root = document.RootElement;
        Assert.Equal(
            new[] { "derivation", "gateM", "schema", "source" },
            PropertyNames(root));
        Assert.Equal(
            new[] { "extent", "extentRevisionId", "mapId", "s" },
            PropertyNames(root.GetProperty("source")));
        Assert.Equal(
            new[] { "maxX", "maxY", "minX", "minY" },
            PropertyNames(root.GetProperty("source").GetProperty("extent")));
        Assert.Equal(
            new[] { "decimalPlaces", "maximumAbsoluteQuantizationError", "numericRepresentation", "roundingMode", "ruleId", "t" },
            PropertyNames(root.GetProperty("derivation")));
        Assert.Equal(
            new[] { "comparison", "m", "multiplier", "result", "uDenominator", "uNumerator" },
            PropertyNames(root.GetProperty("gateM")));

        var gate = root.GetProperty("gateM");
        Assert.Equal("1", gate.GetProperty("uNumerator").GetString());
        Assert.Equal("9007199254740992", gate.GetProperty("uDenominator").GetString());
        Assert.Equal("10", gate.GetProperty("multiplier").GetString());
        Assert.Equal("greater_than_or_equal", gate.GetProperty("comparison").GetString());
        Assert.Equal("accepted", gate.GetProperty("result").GetString());
        Assert.Equal(JsonValueKind.Number, root.GetProperty("derivation").GetProperty("decimalPlaces").ValueKind);

        var recheck = ProfileAdoptionValidator.ValidateProvenance(candidate.ProvenanceJson, Facts());
        Assert.True(recheck.Accepted, $"{recheck.Rejection}: {recheck.RejectionDetail}");
        Assert.Equal(candidate.ProvenanceJson, recheck.Candidate!.ProvenanceJson);
    }

    [Fact]
    public void Validate_MintsIdentityFromCanonicalPersistedProvenanceBytes()
    {
        var candidate = Accepted();
        var canonical = FieldManifestCanonicalizer.Canonicalize(candidate.ProvenanceJson);

        Assert.Equal(canonical, candidate.ProvenanceJson);
        Assert.Equal(
            CanonicalJson.Sha256Hex(canonical)[..16],
            candidate.SpatialReferenceId.Split('-')[^1]);
    }

    private static string[] PropertyNames(JsonElement element)
    {
        var names = new List<string>();
        foreach (var property in element.EnumerateObject())
            names.Add(property.Name);
        return names.ToArray();
    }

    [Theory]
    [InlineData("0", ProfileAdoptionRejection.InvalidS)]
    [InlineData("-1", ProfileAdoptionRejection.InvalidS)]
    [InlineData("79228162514264337593543950335", ProfileAdoptionRejection.HalfNotRepresentable)]
    [InlineData("0.0000000000000000000000000001", ProfileAdoptionRejection.HalfScaleExceeded)]
    [InlineData("0.000000000000000000000000001", ProfileAdoptionRejection.HalfScaleExceeded)]
    public void Validate_RejectsInvalidSDomain(string sText, ProfileAdoptionRejection expected)
    {
        var s = decimal.Parse(sText, CultureInfo.InvariantCulture);
        var result = ProfileAdoptionValidator.Validate(Facts(s: s));
        Assert.Equal(expected, result.Rejection);
        Assert.Null(result.Candidate);
    }

    [Fact]
    public void TryDeriveNumeric_AcceptsLargestLegalQScaleAndCoefficient()
    {
        var maxEvenS = (BigInteger.One << 96) - 2;
        var s = DecimalFromParts(maxEvenS, 27);
        var candidate = Accepted(Facts(s: s));
        var qParts = ExactDecimalText.GetParts(candidate.Q);
        Assert.Equal(28, qParts.Scale);
        Assert.Equal((BigInteger.One << 95) - 1, qParts.Coefficient);
    }

    [Fact]
    public void CheckGateQ1_EnforcesScaleAndCoefficientBounds()
    {
        var max = (BigInteger.One << 96) - 1;
        Assert.Null(ProfileAdoptionValidator.CheckGateQ1(max, 28));
        Assert.Equal(ProfileAdoptionRejection.GateQ1NotRepresentable, ProfileAdoptionValidator.CheckGateQ1(max + 1, 28));
        Assert.Equal(ProfileAdoptionRejection.GateQ1NotRepresentable, ProfileAdoptionValidator.CheckGateQ1(1, 29));
        Assert.Equal(ProfileAdoptionRejection.GateQ1NotRepresentable, ProfileAdoptionValidator.CheckGateQ1(0, 28));
    }

    [Fact]
    public void ComputePStar_CoversP28AndQ2Rejection()
    {
        Assert.Null(ProfileAdoptionValidator.ComputePStar(1, 28, out var pStar));
        Assert.Equal(28, pStar);

        Assert.Equal(
            ProfileAdoptionRejection.GateQ2PStarExceedsScale,
            ProfileAdoptionValidator.ComputePStar(1, 29, out _));

        var tinyExtent = 0.00000000000001m;
        var candidate = Accepted(Facts(
            s: DecimalFromParts(2, 27),
            minX: -tinyExtent,
            minY: -tinyExtent,
            maxX: tinyExtent,
            maxY: tinyExtent));
        Assert.Equal(28, candidate.PStar);
        Assert.Equal("decimal-fixed/28", candidate.Profile.NumericRepresentation);
    }

    [Theory]
    [InlineData("0.998", 2, "0.0499")]
    [InlineData("1", 1, "0.05")]
    [InlineData("1.002", 1, "0.0501")]
    public void Validate_UsesExactPStarAcrossThePointZeroFiveBoundary(string sText, int expectedPStar, string expectedQ)
    {
        var candidate = Accepted(Facts(s: decimal.Parse(sText, CultureInfo.InvariantCulture)));
        Assert.Equal(expectedPStar, candidate.PStar);
        Assert.Equal(expectedQ, ExactDecimalText.Format(candidate.Q));
        Assert.Equal($"decimal-fixed/{expectedPStar}", candidate.Profile.NumericRepresentation);
    }

    [Theory]
    [InlineData("900719925474099.1", true)]
    [InlineData("900719925474099.2", true)]
    [InlineData("900719925474099.3", false)]
    public void GateM_UsesExactIntegerComparisonAndAcceptsEquality(string maximumText, bool accepted)
    {
        var maximum = decimal.Parse(maximumText, CultureInfo.InvariantCulture);
        var facts = Facts(s: 2m, minX: 0m, minY: 0m, maxX: maximum, maxY: 1m);
        var result = ProfileAdoptionValidator.Validate(facts);
        Assert.Equal(accepted, result.Accepted);
        Assert.Equal(
            accepted ? (ProfileAdoptionRejection?)null : ProfileAdoptionRejection.GateMExceeded,
            result.Rejection);
        if (accepted)
            Assert.Equal(maximumText, ExactDecimalText.Format(result.Candidate!.M));
        else
            Assert.Null(result.Candidate);
    }

    [Fact]
    public void GateM_HandlesExtremePositiveAndNegativeEdges()
    {
        var candidate = Accepted(Facts(
            s: DecimalFromParts((BigInteger.One << 96) - 2, 0),
            minX: decimal.MinValue,
            minY: decimal.MinValue,
            maxX: decimal.MaxValue,
            maxY: decimal.MaxValue));
        Assert.Equal("79228162514264337593543950335", ExactDecimalText.Format(candidate.M));

        var negativeOnly = Accepted(Facts(
            s: DecimalFromParts((BigInteger.One << 96) - 2, 0),
            minX: decimal.MinValue,
            minY: -1m,
            maxX: -0.5m,
            maxY: 0m));
        Assert.Equal("79228162514264337593543950335", ExactDecimalText.Format(negativeOnly.M));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    public void Validate_RejectsCurrentDefinitionVersionsBelowOne(int version)
    {
        var definition = DefaultDefinition() with { DefinitionVersion = version };
        var result = ProfileAdoptionValidator.Validate(Facts(definition: definition));

        Assert.Equal(ProfileAdoptionRejection.InvalidDefinition, result.Rejection);
        Assert.Null(result.Candidate);
    }

    [Fact]
    public void Validate_RejectsCurrentDefinitionVersionAtInt32MaxValue()
    {
        var definition = DefaultDefinition() with { DefinitionVersion = int.MaxValue };
        var result = ProfileAdoptionValidator.Validate(Facts(definition: definition));

        Assert.Equal(ProfileAdoptionRejection.InvalidDefinition, result.Rejection);
        Assert.Null(result.Candidate);
    }

    [Fact]
    public void Validate_RejectsMissingInvalidAndStaleContextFacts()
    {
        Assert.Equal(
            ProfileAdoptionRejection.InvalidMapIdentity,
            ProfileAdoptionValidator.Validate(Facts(mapId: Guid.Empty)).Rejection);
        Assert.Equal(
            ProfileAdoptionRejection.InvalidRevisionIdentity,
            ProfileAdoptionValidator.Validate(Facts(revisionId: Guid.Empty)).Rejection);
        Assert.Equal(
            ProfileAdoptionRejection.InvalidCursorVersion,
            ProfileAdoptionValidator.Validate(Facts(cursorVersion: -1)).Rejection);
        Assert.Equal(
            ProfileAdoptionRejection.InvalidExtent,
            ProfileAdoptionValidator.Validate(Facts(minX: 2m, maxX: 1m)).Rejection);
        Assert.Equal(
            ProfileAdoptionRejection.InvalidExtent,
            ProfileAdoptionValidator.Validate(Facts(minX: 0m, maxX: 0m)).Rejection);
        Assert.Equal(
            ProfileAdoptionRejection.InvalidFacts,
            ProfileAdoptionValidator.Validate(null!).Rejection);
    }

    [Fact]
    public void Validate_DistinguishesDecimalValuesThatCollapseToBinary64()
    {
        var left = 1m;
        var right = 1.0000000000000001m;
        Assert.NotEqual(left, right);
        Assert.True((double)left == (double)right, "Test input must collide under binary64.");

        var leftCandidate = Accepted(Facts(s: left));
        var rightCandidate = Accepted(Facts(s: right));
        Assert.Contains("\"value\":\"1\"", leftCandidate.ProvenanceJson);
        Assert.Contains("\"value\":\"1.0000000000000001\"", rightCandidate.ProvenanceJson);
        Assert.Contains("\"maximumAbsoluteQuantizationError\":\"0.05\"", leftCandidate.ProvenanceJson);
        Assert.Contains("\"maximumAbsoluteQuantizationError\":\"0.050000000000000005\"", rightCandidate.ProvenanceJson);
        Assert.NotEqual(leftCandidate.SpatialReferenceId, rightCandidate.SpatialReferenceId);
        Assert.Equal(leftCandidate.PStar, rightCandidate.PStar);
    }

    [Theory]
    [InlineData("missing-key", "\"schema\":\"profile-adoption/v1\",", ProfileAdoptionRejection.ProvenanceMissingKey)]
    [InlineData("duplicate-key", "\"schema\":\"profile-adoption/v1\",", ProfileAdoptionRejection.ProvenanceDuplicateKey)]
    [InlineData("unknown-key", "\"gateM\":{", ProfileAdoptionRejection.ProvenanceUnknownKey)]
    [InlineData("null", "\"source\":\"user_input\"", ProfileAdoptionRejection.ProvenanceNull)]
    [InlineData("wrong-type", "\"decimalPlaces\":1", ProfileAdoptionRejection.ProvenanceWrongType)]
    [InlineData("noncanonical-decimal", "\"t\":\"0.5\"", ProfileAdoptionRejection.ProvenanceNonCanonicalDecimal)]
    [InlineData("unsupported-token", "\"ToEven\"", ProfileAdoptionRejection.ProvenanceUnsupportedToken)]
    [InlineData("malformed-json", "", ProfileAdoptionRejection.ProvenanceMalformedJson)]
    public void ValidateProvenance_RejectsMalformedDocuments(string mutation, string token, ProfileAdoptionRejection expected)
    {
        var json = Accepted().ProvenanceJson;
        var mutated = mutation switch
        {
            "missing-key" => json.Replace(token, string.Empty, StringComparison.Ordinal),
            "duplicate-key" => json.Replace(token, token + token, StringComparison.Ordinal),
            "unknown-key" => json.Replace(token, "\"extra\":1," + token, StringComparison.Ordinal),
            "null" => json.Replace(token, "\"source\":null", StringComparison.Ordinal),
            "wrong-type" => json.Replace(token, "\"decimalPlaces\":\"1\"", StringComparison.Ordinal),
            "noncanonical-decimal" => json.Replace(token, "\"t\":\"0.5000\"", StringComparison.Ordinal),
            "unsupported-token" => json.Replace(token, "\"AwayFromZero\"", StringComparison.Ordinal),
            _ => json[..^1],
        };

        var result = ProfileAdoptionValidator.ValidateProvenance(mutated, Facts());
        Assert.Equal(expected, result.Rejection);
        Assert.Null(result.Candidate);
    }

    [Theory]
    [InlineData("\"mapId\":\"22222222-2222-2222-2222-222222222222\"", "\"mapId\":\"99999999-9999-9999-9999-999999999999\"", ProfileAdoptionRejection.ProvenanceCrossFieldMismatch)]
    [InlineData("\"extentRevisionId\":\"33333333-3333-3333-3333-333333333333\"", "\"extentRevisionId\":\"99999999-9999-9999-9999-999999999999\"", ProfileAdoptionRejection.ProvenanceCrossFieldMismatch)]
    [InlineData("\"minX\":\"-1\"", "\"minX\":\"-2\"", ProfileAdoptionRejection.ProvenanceCrossFieldMismatch)]
    [InlineData("\"minY\":\"-1\"", "\"minY\":\"-2\"", ProfileAdoptionRejection.ProvenanceCrossFieldMismatch)]
    [InlineData("\"maxX\":\"1\"", "\"maxX\":\"2\"", ProfileAdoptionRejection.ProvenanceCrossFieldMismatch)]
    [InlineData("\"maxY\":\"1\"", "\"maxY\":\"2\"", ProfileAdoptionRejection.ProvenanceCrossFieldMismatch)]
    [InlineData("\"value\":\"1\"", "\"value\":\"2\"", ProfileAdoptionRejection.ProvenanceCrossFieldMismatch)]
    [InlineData("\"t\":\"0.5\"", "\"t\":\"0.6\"", ProfileAdoptionRejection.ProvenanceCrossFieldMismatch)]
    [InlineData("\"maximumAbsoluteQuantizationError\":\"0.05\"", "\"maximumAbsoluteQuantizationError\":\"0.06\"", ProfileAdoptionRejection.ProvenanceCrossFieldMismatch)]
    [InlineData("\"decimalPlaces\":1", "\"decimalPlaces\":2", ProfileAdoptionRejection.ProvenanceCrossFieldMismatch)]
    [InlineData("\"numericRepresentation\":\"decimal-fixed/1\"", "\"numericRepresentation\":\"decimal-fixed/2\"", ProfileAdoptionRejection.ProvenanceUnsupportedToken)]
    [InlineData("\"m\":\"1\"", "\"m\":\"2\"", ProfileAdoptionRejection.ProvenanceCrossFieldMismatch)]
    [InlineData("\"uNumerator\":\"1\"", "\"uNumerator\":\"2\"", ProfileAdoptionRejection.ProvenanceUnsupportedToken)]
    [InlineData("\"uDenominator\":\"9007199254740992\"", "\"uDenominator\":\"9007199254740993\"", ProfileAdoptionRejection.ProvenanceUnsupportedToken)]
    [InlineData("\"multiplier\":\"10\"", "\"multiplier\":\"11\"", ProfileAdoptionRejection.ProvenanceUnsupportedToken)]
    [InlineData("\"comparison\":\"greater_than_or_equal\"", "\"comparison\":\"less_than\"", ProfileAdoptionRejection.ProvenanceUnsupportedToken)]
    [InlineData("\"result\":\"accepted\"", "\"result\":\"rejected\"", ProfileAdoptionRejection.ProvenanceUnsupportedToken)]
    [InlineData("\"ruleId\":\"local-cartesian-l0/v1\"", "\"ruleId\":\"local-cartesian-l0/v2\"", ProfileAdoptionRejection.ProvenanceUnsupportedToken)]
    [InlineData("\"source\":\"user_input\"", "\"source\":\"imported\"", ProfileAdoptionRejection.ProvenanceUnsupportedToken)]
    public void ValidateProvenance_RecomputesEveryCrossFieldFact(string oldText, string newText, ProfileAdoptionRejection expected)
    {
        var json = ReplaceOnce(Accepted().ProvenanceJson, oldText, newText);
        var result = ProfileAdoptionValidator.ValidateProvenance(json, Facts());
        Assert.Equal(expected, result.Rejection);
        Assert.Null(result.Candidate);
    }

    [Fact]
    public void ValidateProvenance_RejectsNonCanonicalGuids()
    {
        var letterGuid = Guid.Parse("aabbccdd-eeff-1122-3344-556677889900");
        var facts = Facts(mapId: letterGuid);
        var json = Accepted(facts).ProvenanceJson;
        var uppercase = ReplaceOnce(json, letterGuid.ToString("D"), letterGuid.ToString("D").ToUpperInvariant());
        Assert.Equal(
            ProfileAdoptionRejection.ProvenanceNonCanonicalGuid,
            ProfileAdoptionValidator.ValidateProvenance(uppercase, facts).Rejection);
    }

    [Fact]
    public void FindCoordinateFrameMismatch_ChecksEveryOwnedFrameField()
    {
        var current = DefaultDefinition();
        var profile = Accepted().Profile;
        var allowed = current with
        {
            SpatialReferenceId = "changed",
            DefinitionVersion = 9,
            PrecisionProfile = profile,
            ProvenanceJson = "{\"changed\":true}",
            CreatedAtUtcMs = 42,
            DefinitionFingerprint = "changed",
        };
        Assert.Null(ProfileAdoptionValidator.FindCoordinateFrameMismatch(current, allowed));

        Assert.Equal("projectId", Mismatch(current, allowed, c => c with { ProjectId = OtherGuid }));
        Assert.Equal("kind", Mismatch(current, allowed, c => c with { Kind = SpatialReferenceKind.Geographic }));
        Assert.Equal("coordinateUnit", Mismatch(current, allowed, c => c with { CoordinateUnit = "ft" }));
        Assert.Equal("axisOrder", Mismatch(current, allowed, c => c with { AxisOrder = SpatialAxisOrder.YX }));
        Assert.Equal("dimension", Mismatch(current, allowed, c => c with { Dimension = 3 }));
        Assert.Equal("wrapBehavior", Mismatch(current, allowed, c => c with { WrapBehavior = SpatialWrapBehavior.WrapX }));
        Assert.Equal("verticalReferenceId", Mismatch(current, allowed, c => c with { VerticalReferenceId = "vertical" }));
        Assert.Equal("validDomainJson", Mismatch(current, allowed, c => c with { ValidDomainJson = "{\"x\":1}" }));
        Assert.Equal("definitionParametersJson", Mismatch(current, allowed, c => c with { DefinitionParametersJson = "{\"origin\":\"other\"}" }));
        Assert.Equal("measurementCapabilitiesJson", Mismatch(current, allowed, c => c with { MeasurementCapabilitiesJson = "{\"cap\":1}" }));
    }

    private static string? Mismatch(
        SpatialReferenceDefinitionRecord current,
        SpatialReferenceDefinitionRecord allowed,
        Func<SpatialReferenceDefinitionRecord, SpatialReferenceDefinitionRecord> mutate) =>
        ProfileAdoptionValidator.FindCoordinateFrameMismatch(current, mutate(allowed));

    [Fact]
    public void RepeatAdoption_CreatesNewImmutableIdentityAndVersion()
    {
        var first = Accepted();
        var firstDefinition = first.CreateDefinition(10, "fingerprint-v2");

        var second = Accepted(Facts(
            s: 2m,
            definition: firstDefinition,
            revisionId: OtherGuid,
            cursorVersion: 2));

        Assert.Equal(2, first.DefinitionVersion);
        Assert.Equal(3, second.DefinitionVersion);
        Assert.NotEqual(first.SpatialReferenceId, second.SpatialReferenceId);
        Assert.NotEqual(first.Profile.ProfileId, second.Profile.ProfileId);
        Assert.Equal("fingerprint-v2", firstDefinition.DefinitionFingerprint);
        Assert.Equal(first.ProvenanceJson, firstDefinition.ProvenanceJson);

        var third = Accepted(Facts(
            s: 2m,
            definition: second.CreateDefinition(20, "fingerprint-v3"),
            revisionId: OtherGuid,
            cursorVersion: 3));
        Assert.Equal(4, third.DefinitionVersion);
        Assert.NotEqual(second.SpatialReferenceId, third.SpatialReferenceId);
    }

    [Fact]
    public void Validate_RejectsReservedIdentityCollision()
    {
        var first = Accepted();
        var result = ProfileAdoptionValidator.Validate(Facts(
            reserved: [first.SpatialReferenceId]));
        Assert.Equal(ProfileAdoptionRejection.DefinitionIdentityCollision, result.Rejection);
        Assert.Null(result.Candidate);
    }

    [Fact]
    public void Validate_DoesNotDependOnSystemTimeOrRandomness()
    {
        var first = ProfileAdoptionValidator.Validate(Facts());
        var second = ProfileAdoptionValidator.Validate(Facts());
        Assert.True(first.Accepted);
        Assert.True(second.Accepted);
        Assert.Equal(first.Candidate!.SpatialReferenceId, second.Candidate!.SpatialReferenceId);
        Assert.Equal(first.Candidate!.ProvenanceJson, second.Candidate!.ProvenanceJson);
        Assert.Equal(first.Candidate!.Profile.ProfileId, second.Candidate!.Profile.ProfileId);
    }
}
