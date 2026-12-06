using System;
using WorldView.Domain.Maps;
using WorldView.Domain.Objects;
using Xunit;

namespace WorldView.Domain.Tests.Maps;

public sealed class SpatialReferenceAdmissionPredicateMatrixTests
{
    private static readonly Guid ProjectId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid MapId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid RevisionId = Guid.Parse("abcdefab-cdef-abcd-efab-cdefabcdefab");

    private static SpatialReferenceDefinitionRecord Genuine()
    {
        var result = ProfileAdoptionValidator.Validate(new ProfileAdoptionFacts
        {
            MapId = MapId,
            CurrentDefinition = SpatialReferenceRules.CreateDefaultLocalCartesian(ProjectId, MapId, 0),
            ActiveRevisionId = RevisionId,
            CursorVersion = 1,
            Extent = new MapExtent(-1m, -1m, 1m, 1m),
            S = 1m,
        });
        Assert.True(result.Accepted, result.RejectionDetail);
        return SpatialReferenceRules.Create(result.Candidate!.CreateDefinition(100, "pending"));
    }

    private static MapRecord Map(SpatialReferenceDefinitionRecord definition) => new()
    {
        ProjectId = ProjectId,
        MapId = MapId,
        MapSpaceId = Guid.Parse("44444444-4444-4444-4444-444444444444").ToString("D"),
        SpatialReferenceId = definition.SpatialReferenceId,
        MapName = "fixture",
        LifecycleStatus = MapLifecycle.ActiveStatus,
        CreatedAtUtcMs = 1,
        UpdatedAtUtcMs = 1,
    };

    private static SpatialReferenceDefinitionRecord Remint(SpatialReferenceDefinitionRecord value) =>
        SpatialReferenceRules.Create(value with { DefinitionFingerprint = string.Empty });

    private static SpatialReferenceDefinitionRecord ChangeProvenance(
        SpatialReferenceDefinitionRecord definition,
        string json,
        bool rehash = true)
    {
        var id = definition.SpatialReferenceId;
        if (rehash)
        {
            var canonical = WorldView.Domain.Fields.FieldManifestCanonicalizer.Canonicalize(json);
            var digest = WorldView.Domain.Objects.CanonicalJson.Sha256Hex(canonical)[..16];
            id = id[..(id.LastIndexOf('-') + 1)] + digest;
        }
        return Remint(definition with { SpatialReferenceId = id, ProvenanceJson = json });
    }

    private static void AssertFails(SpatialReferenceDefinitionRecord definition, string check)
    {
        var result = SpatialReferenceAdmissionPredicate.Evaluate(Map(definition), definition);
        Assert.False(result.Accepted);
        Assert.Equal(check, result.FailedCheck);
    }

    [Fact]
    public void Evaluate_AcceptsCanonicalDecimalPlaces28NumberToken()
    {
        var result = ProfileAdoptionValidator.Validate(new ProfileAdoptionFacts
        {
            MapId = MapId,
            CurrentDefinition = SpatialReferenceRules.CreateDefaultLocalCartesian(ProjectId, MapId, 0),
            ActiveRevisionId = RevisionId,
            CursorVersion = 1,
            Extent = new MapExtent(-0.00000000000001m, -0.00000000000001m, 0.00000000000001m, 0.00000000000001m),
            S = 0.000000000000000000000000002m,
        });
        Assert.True(result.Accepted, result.RejectionDetail);
        Assert.Equal(28, result.Candidate!.PStar);
        var definition = SpatialReferenceRules.Create(result.Candidate.CreateDefinition(100, "pending"));
        var admission = SpatialReferenceAdmissionPredicate.Evaluate(Map(definition), definition);
        Assert.True(admission.Accepted, $"{admission.FailedCheck}: {admission.Detail}");
        Assert.Equal(SpatialReferenceAdmissionBranch.BranchB, admission.Branch);
    }

    [Fact]
    public void NB04_UppercaseIdentityDigest_FailsB6()
    {
        var d = Genuine();
        var id = d.SpatialReferenceId;
        var changedId = id[..^16] + new string('A', 16);
        AssertFails(Remint(d with { SpatialReferenceId = changedId }), "B6");
    }

    [Fact]
    public void NB01_ProjectBindingMismatch_FailsB1()
    {
        var d = Genuine();
        var map = Map(d) with { ProjectId = Guid.Parse("99999999-9999-9999-9999-999999999999") };
        var result = SpatialReferenceAdmissionPredicate.Evaluate(map, d);
        Assert.False(result.Accepted);
        Assert.Equal("B1", result.FailedCheck);
    }

    [Fact]
    public void NB04_WrongMapIdentity_FailsB6()
    {
        var d = Genuine();
        var otherMap = Guid.Parse("99999999-9999-9999-9999-999999999999");
        var id = d.SpatialReferenceId.Replace($"adopted-profile-{MapId:N}", $"adopted-profile-{otherMap:N}", StringComparison.Ordinal);
        AssertFails(Remint(d with { SpatialReferenceId = id }), "B6");
    }

    [Fact]
    public void NB05_RegressedVersion_FailsB3()
    {
        var d = Genuine();
        AssertFails(Remint(d with { DefinitionVersion = 1 }), "B3");
    }

    [Fact]
    public void NB06_IdVersionMismatch_FailsB6()
    {
        var d = Genuine();
        AssertFails(Remint(d with { SpatialReferenceId = d.SpatialReferenceId.Replace("-v2-", "-v3-", StringComparison.Ordinal) }), "B6");
    }

    [Fact]
    public void NB07_WrongSchema_FailsB8()
    {
        var d = Genuine();
        var json = d.ProvenanceJson.Replace("profile-adoption/v1", "profile-adoption/v2", StringComparison.Ordinal);
        AssertFails(ChangeProvenance(d, json), "B8");
    }

    [Fact]
    public void NB08_NonEmptyCapabilities_FailsB4()
    {
        var d = Genuine();
        AssertFails(Remint(d with { MeasurementCapabilitiesJson = "{\"area\":true}" }), "B4");
    }

    [Fact]
    public void NB11_RemintedDigestWithChangedFrame_FailsB5()
    {
        var d = Genuine();
        var changedProvenance = d.ProvenanceJson.Replace("\"value\":\"1\"", "\"value\":\"2\"", StringComparison.Ordinal);
        var changed = ChangeProvenance(d, changedProvenance);
        var profile = changed.PrecisionProfile! with { AxisOrder = SpatialAxisOrder.YX };
        AssertFails(Remint(changed with { AxisOrder = SpatialAxisOrder.YX, PrecisionProfile = profile }), "B5");
    }

    [Theory]
    [InlineData("kind")]
    [InlineData("unit")]
    [InlineData("axis")]
    [InlineData("dimension")]
    [InlineData("wrap")]
    [InlineData("vertical")]
    [InlineData("domain")]
    [InlineData("parameters")]
    public void NB12_EachFrameFieldDeviation_FailsB5(string field)
    {
        var d = Genuine();
        var changed = field switch
        {
            "kind" => d with { Kind = SpatialReferenceKind.Projected },
            "unit" => d with
            {
                CoordinateUnit = "meter",
                PrecisionProfile = d.PrecisionProfile! with { CoordinateUnit = "meter" },
            },
            "axis" => d with
            {
                AxisOrder = SpatialAxisOrder.YX,
                PrecisionProfile = d.PrecisionProfile! with { AxisOrder = SpatialAxisOrder.YX },
            },
            "dimension" => d with { Dimension = 3 },
            "wrap" => d with { WrapBehavior = SpatialWrapBehavior.WrapX },
            "vertical" => d with { VerticalReferenceId = "fixture:vertical" },
            "domain" => d with { ValidDomainJson = "{\"max\":1}" },
            _ => d with { DefinitionParametersJson = "{\"origin\":\"global\"}" },
        };
        AssertFails(Remint(changed), "B5");
    }

    [Fact]
    public void NB13_UnparseableProvenance_FailsB8()
    {
        var d = Genuine() with { ProvenanceJson = "{" };
        AssertFails(d, "B8");
    }

    [Fact]
    public void NB18_FabricatedSelfConsistentProfileIdentityPairViolation_FailsB11()
    {
        var d = Genuine();
        var changed = Remint(d with
        {
            PrecisionProfile = d.PrecisionProfile! with { ProfileId = "profile-foreign-map-v99" },
        });
        AssertFails(changed, "B11");
    }

    [Fact]
    public void NB15_ProfileVersionMismatch_FailsB11()
    {
        var d = Genuine();
        AssertFails(Remint(d with { PrecisionProfile = d.PrecisionProfile! with { Version = 1 } }), "B11");
    }

    [Theory]
    [InlineData("profile")]
    [InlineData("provenance-numeric")]
    [InlineData("profile-rounding")]
    [InlineData("provenance-rounding")]
    [InlineData("t")]
    [InlineData("q")]
    [InlineData("s")]
    public void NB16_EachGenerationRuleMismatch_FailsB12(string field)
    {
        var d = Genuine();
        var json = d.ProvenanceJson;
        var changed = d;
        switch (field)
        {
            case "profile":
                changed = d with { PrecisionProfile = d.PrecisionProfile! with { NumericRepresentation = "decimal-fixed/2" } };
                break;
            case "provenance-numeric":
                json = json.Replace("\"numericRepresentation\":\"decimal-fixed/1\"", "\"numericRepresentation\":\"decimal-fixed/2\"", StringComparison.Ordinal);
                changed = ChangeProvenance(d, json);
                break;
            case "profile-rounding":
                changed = d with { PrecisionProfile = d.PrecisionProfile! with { RoundingMode = MidpointRounding.AwayFromZero } };
                break;
            case "provenance-rounding":
                json = json.Replace("\"roundingMode\":\"ToEven\"", "\"roundingMode\":\"AwayFromZero\"", StringComparison.Ordinal);
                changed = ChangeProvenance(d, json);
                break;
            case "t":
                json = json.Replace("\"t\":\"0.5\"", "\"t\":\"0.6\"", StringComparison.Ordinal);
                changed = ChangeProvenance(d, json);
                break;
            case "q":
                json = json.Replace("\"maximumAbsoluteQuantizationError\":\"0.05\"", "\"maximumAbsoluteQuantizationError\":\"0.06\"", StringComparison.Ordinal);
                changed = ChangeProvenance(d, json);
                break;
            case "s":
                json = json.Replace("\"value\":\"1\"", "\"value\":\"2\"", StringComparison.Ordinal);
                changed = ChangeProvenance(d, json);
                break;
        }
        AssertFails(Remint(changed), "B12");
    }

    [Fact]
    public void NB17_MissingProvenance_FailsB8()
    {
        var d = Genuine() with { ProvenanceJson = string.Empty };
        AssertFails(d, "B8");
    }

    [Theory]
    [InlineData("root")]
    [InlineData("source")]
    [InlineData("extent")]
    [InlineData("s")]
    [InlineData("derivation")]
    [InlineData("gateM")]
    public void NB19_UnknownMemberAtEveryObjectLevel_FailsB14(string level)
    {
        var d = Genuine();
        var marker = level switch
        {
            "root" => "{",
            "source" => "\"source\":{",
            "extent" => "\"extent\":{",
            "s" => "\"s\":{",
            "derivation" => "\"derivation\":{",
            _ => "\"gateM\":{",
        };
        var json = d.ProvenanceJson.Replace(marker, marker + "\"unknown\":\"x\",", StringComparison.Ordinal);
        AssertFails(ChangeProvenance(d, json), "B14");
    }

    [Theory]
    [InlineData("source.extent.maxY")]
    [InlineData("gateM.result")]
    [InlineData("derivation.ruleId")]
    public void NB20_MissingRequiredMember_FailsB14(string member)
    {
        var d = Genuine();
        var token = member switch
        {
            "source.extent.maxY" => "\"maxY\":\"1\",",
            "gateM.result" => "\"result\":\"accepted\",",
            _ => "\"ruleId\":\"local-cartesian-l0/v1\",",
        };
        AssertFails(ChangeProvenance(d, d.ProvenanceJson.Replace(token, string.Empty, StringComparison.Ordinal)), "B14");
    }

    [Fact]
    public void NB21_DuplicateMember_FailsB14()
    {
        var d = Genuine();
        var token = "\"schema\":\"profile-adoption/v1\",";
        var json = d.ProvenanceJson.Replace(token, token + token, StringComparison.Ordinal);
        AssertFails(d with { ProvenanceJson = json }, "B14");
    }

    [Fact]
    public void NB21_DuplicateNestedGateMember_FailsB14()
    {
        var d = Genuine();
        var json = d.ProvenanceJson.Replace("\"m\":\"1\"", "\"m\":\"1\",\"m\":\"1\"", StringComparison.Ordinal);
        AssertFails(d with { ProvenanceJson = json }, "B14");
    }

    [Theory]
    [InlineData("upper")]
    [InlineData("N")]
    [InlineData("invalid")]
    public void NB22_NonCanonicalRevisionGuid_FailsB15(string format)
    {
        var d = Genuine();
        var replacement = format switch
        {
            "upper" => RevisionId.ToString("D").ToUpperInvariant(),
            "N" => RevisionId.ToString("N"),
            _ => "not-a-guid",
        };
        var json = d.ProvenanceJson.Replace(RevisionId.ToString("D").ToLowerInvariant(), replacement, StringComparison.Ordinal);
        AssertFails(ChangeProvenance(d, json), "B15");
    }

    [Theory]
    [InlineData("maxX")]
    [InlineData("maxY")]
    [InlineData("minX")]
    [InlineData("minY")]
    public void NB23_NonCanonicalExtentDecimal_FailsB16(string edge)
    {
        var d = Genuine();
        var value = edge is "maxX" or "maxY" ? "1" : "-1";
        var json = d.ProvenanceJson.Replace($"\"{edge}\":\"{value}\"", $"\"{edge}\":\"{value}.0\"", StringComparison.Ordinal);
        AssertFails(ChangeProvenance(d, json), "B16");
    }

    [Fact]
    public void NB24_NonCanonicalGateMDecimal_FailsB16()
    {
        var d = Genuine();
        var json = d.ProvenanceJson.Replace("\"m\":\"1\"", "\"m\":\"1.0\"", StringComparison.Ordinal);
        AssertFails(ChangeProvenance(d, json), "B16");
    }

    /// <summary>
    /// Review F-1 regression: empty, whitespace and otherwise unparseable decimal String tokens
    /// must fail closed at B16 (ExactDecimalText.Parse raises ArgumentException for empty or
    /// all-whitespace text and FormatException for any non-canonical text) — never an escaping
    /// exception and never a B10 generalization. Predicate-level constructed records; the stale
    /// identity digest is irrelevant because B16 precedes B13/B7.
    /// </summary>
    [Theory]
    [InlineData("\"m\":\"1\"", "\"m\":\"\"")]
    [InlineData("\"m\":\"1\"", "\"m\":\" \"")]
    [InlineData("\"m\":\"1\"", "\"m\":\"\\t\"")]
    [InlineData("\"m\":\"1\"", "\"m\":\"abc\"")]
    [InlineData("\"maxX\":\"1\"", "\"maxX\":\"\"")]
    [InlineData("\"maxX\":\"1\"", "\"maxX\":\" \"")]
    [InlineData("\"maxX\":\"1\"", "\"maxX\":\"1e2\"")]
    public void NB23_NB24_EmptyWhitespaceOrIllegalDecimalString_FailsB16(string oldToken, string newToken)
    {
        var d = Genuine();
        var json = d.ProvenanceJson.Replace(oldToken, newToken, StringComparison.Ordinal);
        AssertFails(d with { ProvenanceJson = json }, "B16");
    }

    [Fact]
    public void NB25_ChangedSourceToken_FailsB17()
    {
        var d = Genuine();
        AssertFails(ChangeProvenance(d, d.ProvenanceJson.Replace("\"user_input\"", "\"derived\"", StringComparison.Ordinal)), "B17");
    }

    [Fact]
    public void NB26_ChangedRuleId_FailsB17()
    {
        var d = Genuine();
        AssertFails(ChangeProvenance(d, d.ProvenanceJson.Replace("local-cartesian-l0/v1", "local-cartesian-l0/v2", StringComparison.Ordinal)), "B17");
    }

    [Theory]
    [InlineData("\"uNumerator\":\"1\"", "\"uNumerator\":\"2\"")]
    [InlineData("\"uDenominator\":\"9007199254740992\"", "\"uDenominator\":\"4503599627370496\"")]
    [InlineData("\"multiplier\":\"10\"", "\"multiplier\":\"100\"")]
    [InlineData("\"comparison\":\"greater_than_or_equal\"", "\"comparison\":\"greater_than\"")]
    [InlineData("\"result\":\"accepted\"", "\"result\":\"rejected\"")]
    public void NB27_AlteredGateToken_FailsB17(string oldToken, string newToken)
    {
        var d = Genuine();
        AssertFails(ChangeProvenance(d, d.ProvenanceJson.Replace(oldToken, newToken, StringComparison.Ordinal)), "B17");
    }

    [Theory]
    [InlineData("\"schema\":\"profile-adoption/v1\"", "\"schema\":1", "B8")]
    [InlineData("\"mapId\":\"22222222-2222-2222-2222-222222222222\"", "\"mapId\":222", "B9")]
    [InlineData("\"numericRepresentation\":\"decimal-fixed/1\"", "\"numericRepresentation\":1", "B12")]
    [InlineData("\"roundingMode\":\"ToEven\"", "\"roundingMode\":1", "B12")]
    [InlineData("\"t\":\"0.5\"", "\"t\":0.5", "B12")]
    [InlineData("\"maximumAbsoluteQuantizationError\":\"0.05\"", "\"maximumAbsoluteQuantizationError\":0.05", "B12")]
    [InlineData("\"value\":\"1\"", "\"value\":1", "B12")]
    [InlineData("\"extentRevisionId\":\"abcdefab-cdef-abcd-efab-cdefabcdefab\"", "\"extentRevisionId\":333", "B15")]
    [InlineData("\"maxX\":\"1\"", "\"maxX\":1", "B16")]
    [InlineData("\"m\":\"1\"", "\"m\":1", "B16")]
    [InlineData("\"source\":\"user_input\"", "\"source\":1", "B17")]
    [InlineData("\"ruleId\":\"local-cartesian-l0/v1\"", "\"ruleId\":1", "B17")]
    [InlineData("\"minX\":\"-1\"", "\"minX\":-1", "B16")]
    [InlineData("\"minY\":\"-1\"", "\"minY\":-1", "B16")]
    [InlineData("\"maxY\":\"1\"", "\"maxY\":1", "B16")]
    [InlineData("\"uNumerator\":\"1\"", "\"uNumerator\":1", "B17")]
    [InlineData("\"uDenominator\":\"9007199254740992\"", "\"uDenominator\":9007199254740992", "B17")]
    [InlineData("\"multiplier\":\"10\"", "\"multiplier\":10", "B17")]
    [InlineData("\"comparison\":\"greater_than_or_equal\"", "\"comparison\":1", "B17")]
    [InlineData("\"result\":\"accepted\"", "\"result\":1", "B17")]
    [InlineData("\"schema\":\"profile-adoption/v1\"", "\"schema\":true", "B8")]
    public void NB28_StringValuedMembersRequireStringTokens(string oldToken, string newToken, string check)
    {
        var d = Genuine();
        var json = d.ProvenanceJson.Replace(oldToken, newToken, StringComparison.Ordinal);
        AssertFails(d with { ProvenanceJson = json }, check);
    }

    [Theory]
    [InlineData("\"decimalPlaces\":1", "\"decimalPlaces\":-1")]
    [InlineData("\"decimalPlaces\":1", "\"decimalPlaces\":\"1\"")]
    [InlineData("\"decimalPlaces\":1", "\"decimalPlaces\":1.0")]
    [InlineData("\"decimalPlaces\":1", "\"decimalPlaces\":2.8e1")]
    [InlineData("\"decimalPlaces\":1", "\"decimalPlaces\":-0")]
    [InlineData("\"decimalPlaces\":1", "\"decimalPlaces\":2147483648")]
    public void NB28_DecimalPlacesTokenKindAndLexicalVariants_FailB12(string oldToken, string newToken)
    {
        var d = Genuine();
        // Predicate-level constructed text: do not normalize this lexical fixture through the read chain.
        var json = d.ProvenanceJson.Replace(oldToken, newToken, StringComparison.Ordinal);
        AssertFails(d with { ProvenanceJson = json }, "B12");
    }

    [Fact]
    public void NB28_StringInsteadOfMapId_FailsB9()
    {
        var d = Genuine();
        var json = d.ProvenanceJson.Replace(MapId.ToString("D").ToLowerInvariant(), "123", StringComparison.Ordinal);
        AssertFails(d with { ProvenanceJson = json }, "B9");
    }

    [Fact]
    public void NB28_NonStringSchema_FailsB8()
    {
        var d = Genuine();
        var json = d.ProvenanceJson.Replace("\"schema\":\"profile-adoption/v1\"", "\"schema\":1", StringComparison.Ordinal);
        AssertFails(d with { ProvenanceJson = json }, "B8");
    }

    [Fact]
    public void NB28_NestedArrayInsteadOfObject_FailsB14()
    {
        var d = Genuine();
        var json = d.ProvenanceJson.Replace(
            "\"extent\":{\"maxX\":\"1\",\"maxY\":\"1\",\"minX\":\"-1\",\"minY\":\"-1\"}",
            "\"extent\":[\"1\",\"1\",\"-1\",\"-1\"]",
            StringComparison.Ordinal);
        AssertFails(d with { ProvenanceJson = json }, "B14");
    }

    [Fact]
    public void NB28_NonStringExtentDecimal_FailsB16()
    {
        var d = Genuine();
        var json = d.ProvenanceJson.Replace("\"maxX\":\"1\"", "\"maxX\":1", StringComparison.Ordinal);
        AssertFails(d with { ProvenanceJson = json }, "B16");
    }

    /// <summary>Review F-5: representative null and object substitutions for String members,
    /// completing NB-28's Boolean/null/object/array substitution coverage.</summary>
    [Theory]
    [InlineData("\"schema\":\"profile-adoption/v1\"", "\"schema\":null", "B8")]
    [InlineData("\"schema\":\"profile-adoption/v1\"", "\"schema\":{}", "B8")]
    [InlineData("\"m\":\"1\"", "\"m\":null", "B16")]
    [InlineData("\"m\":\"1\"", "\"m\":{\"v\":1}", "B16")]
    [InlineData("\"ruleId\":\"local-cartesian-l0/v1\"", "\"ruleId\":null", "B17")]
    public void NB28_NullAndObjectSubstitutionsForStringMembers_FailAtOwningCheck(
        string oldToken, string newToken, string check)
    {
        var d = Genuine();
        var json = d.ProvenanceJson.Replace(oldToken, newToken, StringComparison.Ordinal);
        AssertFails(d with { ProvenanceJson = json }, check);
    }
}
