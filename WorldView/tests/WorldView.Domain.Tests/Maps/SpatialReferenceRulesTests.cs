using System;
using WorldView.Domain.Maps;
using WorldView.Domain.Persistence;
using Xunit;

namespace WorldView.Domain.Tests.Maps;

public sealed class SpatialReferenceRulesTests
{
    private static SpatialReferenceDefinitionRecord Candidate() => new()
    {
        ProjectId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
        SpatialReferenceId = "local-cartesian:world-v1",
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
            ProfileId = "local-world-precision-v1",
            Version = 1,
            CoordinateUnit = "m",
            AxisOrder = SpatialAxisOrder.XY,
            // r10 形状：decimal-fixed/2；坐标族 0..1000 全部通过 B3/B4′。
            NumericRepresentation = "decimal-fixed/2",
            MaximumAbsoluteQuantizationError = 0.05m,
            RoundingMode = MidpointRounding.ToEven,
            MinimumAuthoringTolerance = 0.5m,
            SmallestMeaningfulFeatureSize = 1m,
        },
        DefinitionParametersJson = """{"origin_x":"0","origin_y":"0"}""",
        MeasurementCapabilitiesJson = """{"area":true,"distance":true,"direction":true}""",
        ProvenanceJson = """{"source":"explicit-user-definition"}""",
        DefinitionFingerprint = "",
        CreatedAtUtcMs = 100,
    };

    [Fact]
    public void Create_ComputesStableFingerprintFromCanonicalDefinition()
    {
        var definition = SpatialReferenceRules.Create(Candidate());
        var validated = SpatialReferenceRules.Validate(definition);

        Assert.Equal(64, definition.DefinitionFingerprint.Length);
        Assert.Matches("^[0-9a-f]{64}$", definition.DefinitionFingerprint);
        Assert.Equal(definition.DefinitionFingerprint, validated.DefinitionFingerprint);
        Assert.Equal(
            definition.DefinitionFingerprint,
            SpatialReferenceRules.Create(Candidate() with
            {
                ValidDomainJson = """{"min_y":"-1000000","min_x":"-1000000","max_y":"1000000","max_x":"1000000"}""",
            }).DefinitionFingerprint);
    }

    // ---- DESIGN-EXTENT §23.4 / §8.1 DefinitionFingerprint exactness vectors ----

    [Fact]
    public void Fingerprint_EncodesProfileDecimalsAsCanonicalStrings_WithBinary64CollisionVectors()
    {
        // 两个不同 Decimal 折叠为同一 binary64 值，但 canonical 字符串与指纹必须不同。
        var collisionFree = SpatialReferenceRules.Create(Candidate());
        var collision = SpatialReferenceRules.Create(Candidate() with
        {
            PrecisionProfile = Candidate().PrecisionProfile! with
            {
                SmallestMeaningfulFeatureSize = 1.0000000000000001m,
            },
        });
        var baseline = SpatialReferenceRules.Create(Candidate() with
        {
            PrecisionProfile = Candidate().PrecisionProfile! with
            {
                SmallestMeaningfulFeatureSize = 1m,
            },
        });

        Assert.Equal("1", ExactDecimalText.Format(1m));
        Assert.Equal("1.0000000000000001", ExactDecimalText.Format(1.0000000000000001m));
        Assert.NotEqual(
            ExactDecimalText.Format(1m),
            ExactDecimalText.Format(1.0000000000000001m));
        Assert.NotEqual(baseline.DefinitionFingerprint, collision.DefinitionFingerprint);
        Assert.NotEqual(collisionFree.DefinitionFingerprint, collision.DefinitionFingerprint);
    }

    [Fact]
    public void Fingerprint_CollapsesEquivalentDecimalLexemesToOneFingerprint()
    {
        // 1.2300 与 1.23 是同一 Decimal 值；canonical 文本与指纹必须一致。
        var lexemeA = SpatialReferenceRules.Create(Candidate() with
        {
            PrecisionProfile = Candidate().PrecisionProfile! with
            {
                MinimumAuthoringTolerance = 1.2300m,
            },
        });
        var lexemeB = SpatialReferenceRules.Create(Candidate() with
        {
            PrecisionProfile = Candidate().PrecisionProfile! with
            {
                MinimumAuthoringTolerance = 1.23m,
            },
        });

        Assert.Equal(ExactDecimalText.Format(lexemeA.PrecisionProfile!.MinimumAuthoringTolerance),
            ExactDecimalText.Format(lexemeB.PrecisionProfile!.MinimumAuthoringTolerance));
        Assert.Equal(lexemeA.DefinitionFingerprint, lexemeB.DefinitionFingerprint);
    }

    [Fact]
    public void Fingerprint_ChangesWhenAnyProfileDecimalOrProvenanceFactChanges()
    {
        var baseline = SpatialReferenceRules.Create(Candidate());

        var quantization = SpatialReferenceRules.Create(Candidate() with
        {
            PrecisionProfile = Candidate().PrecisionProfile! with
            {
                MaximumAbsoluteQuantizationError = 0.000002m,
            },
        });
        var tolerance = SpatialReferenceRules.Create(Candidate() with
        {
            PrecisionProfile = Candidate().PrecisionProfile! with
            {
                MinimumAuthoringTolerance = 0.002m,
            },
        });
        var featureSize = SpatialReferenceRules.Create(Candidate() with
        {
            PrecisionProfile = Candidate().PrecisionProfile! with
            {
                SmallestMeaningfulFeatureSize = 0.02m,
            },
        });
        var provenance = SpatialReferenceRules.Create(Candidate() with
        {
            ProvenanceJson = """{"source":"explicit-user-definition-v2"}""",
        });

        foreach (var mutated in new[] { quantization, tolerance, featureSize, provenance })
        {
            Assert.NotEqual(baseline.DefinitionFingerprint, mutated.DefinitionFingerprint);
        }
    }

    [Fact]
    public void Fingerprint_ProfileFreeDefinitionsCarryNoNumericFieldAndRemainStable()
    {
        var projectId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var mapId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var definition = SpatialReferenceRules.CreateDefaultLocalCartesian(projectId, mapId, 100);

        // Profile-free 载荷不含任何 decimal 字段；指纹只由既有非 Profile 字段决定。
        var fingerprint = definition.DefinitionFingerprint;
        Assert.Equal(fingerprint,
            SpatialReferenceRules.Create(definition with { DefinitionFingerprint = "" }).DefinitionFingerprint);
        Assert.Equal(fingerprint,
            SpatialReferenceRules.CreateDefaultLocalCartesian(projectId, mapId, 100).DefinitionFingerprint);
    }

    [Fact]
    public void CreateDefaultLocalCartesian_LeavesPrecisionPolicyUnspecified()
    {
        var projectId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var mapId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

        var definition = SpatialReferenceRules.CreateDefaultLocalCartesian(projectId, mapId, 123);

        Assert.Equal(projectId, definition.ProjectId);
        Assert.Equal($"local-cartesian-2d-world-unit-{mapId:N}", definition.SpatialReferenceId);
        Assert.Equal(SpatialReferenceKind.LocalCartesian, definition.Kind);
        Assert.Equal("world-unit", definition.CoordinateUnit);
        Assert.Equal(SpatialAxisOrder.XY, definition.AxisOrder);
        Assert.Equal(2, definition.Dimension);
        Assert.Equal(SpatialWrapBehavior.None, definition.WrapBehavior);
        Assert.Null(definition.VerticalReferenceId);
        Assert.Null(definition.PrecisionProfile);
        Assert.Equal(64, definition.DefinitionFingerprint.Length);
    }

    [Fact]
    public void Validate_RejectsChangedDefinitionContent()
    {
        var definition = SpatialReferenceRules.Create(Candidate());

        Assert.Throws<ArgumentException>(() =>
            SpatialReferenceRules.Validate(definition with { CoordinateUnit = "ft" }));
    }

    [Fact]
    public void Create_RejectsNonPositivePrecisionValues()
    {
        var candidate = Candidate() with
        {
            PrecisionProfile = (Candidate().PrecisionProfile!) with
            {
                MaximumAbsoluteQuantizationError = 0,
            },
        };

        Assert.Throws<ArgumentException>(() => SpatialReferenceRules.Create(candidate));
    }

    [Fact]
    public void Create_RejectsNonObjectDefinitionExtensions()
    {
        var candidate = Candidate() with { DefinitionParametersJson = "[]" };

        Assert.Throws<ArgumentException>(() => SpatialReferenceRules.Create(candidate));
    }

    [Fact]
    public void Create_RejectsCrossDimensionalProfileValuesOnlyWhenStructurallyInvalid()
    {
        // Numeric adequacy thresholds are intentionally not guessed here. The profile carries
        // explicit values; representative-scale acceptance is a separate fixture gate.
        var definition = SpatialReferenceRules.Create(Candidate() with { Dimension = 3 });

        Assert.Equal(3, definition.Dimension);
    }
    private static SpatialReferenceDefinitionRecord RemintDefault(SpatialReferenceDefinitionRecord value) =>
        SpatialReferenceRules.Create(value with { DefinitionFingerprint = string.Empty });

    [Fact]
    public void ValidateDefaultLocalCartesian_RejectsA10WhenDefinitionIsNotTheMapBinding()
    {
        var projectId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var mapId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var otherMapId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
        var map = new MapRecord
        {
            ProjectId = projectId,
            MapId = mapId,
            MapSpaceId = Guid.NewGuid().ToString("D"),
            SpatialReferenceId = $"local-cartesian-2d-world-unit-{otherMapId:N}",
            MapName = "fixture",
            LifecycleStatus = MapLifecycle.ActiveStatus,
            CreatedAtUtcMs = 1,
            UpdatedAtUtcMs = 1,
        };
        var definition = SpatialReferenceRules.CreateDefaultLocalCartesian(projectId, mapId, 100);

        var ex = Assert.Throws<CoreDomainConflictException>(() =>
            SpatialReferenceRules.ValidateDefaultLocalCartesian(definition, map));
        Assert.Contains("A10", ex.Message);
    }

    [Fact]
    public void ValidateDefaultLocalCartesian_AcceptsCanonicalFactoryAndTimestampVariance()
    {
        var projectId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var mapId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var canonical = SpatialReferenceRules.CreateDefaultLocalCartesian(projectId, mapId, 100);
        var later = SpatialReferenceRules.CreateDefaultLocalCartesian(projectId, mapId, 999);

        Assert.Equal(canonical.DefinitionFingerprint, later.DefinitionFingerprint);
        Assert.Equal(canonical,
            SpatialReferenceRules.ValidateDefaultLocalCartesian(canonical, projectId, mapId));
        Assert.Equal(later,
            SpatialReferenceRules.ValidateDefaultLocalCartesian(later, projectId, mapId));
    }

    [Fact]
    public void ValidateDefaultLocalCartesian_AcceptsSemanticallyCanonicalWhitespaceVariants()
    {
        var projectId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var mapId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var canonical = SpatialReferenceRules.CreateDefaultLocalCartesian(projectId, mapId, 100);
        var variant = RemintDefault(canonical with
        {
            MeasurementCapabilitiesJson = " { } ",
            ProvenanceJson = "{ \"name\" : \"WorldView default\", \"kind\" : \"builtin\" }",
        });

        Assert.Equal(canonical.DefinitionFingerprint, variant.DefinitionFingerprint);
        Assert.Equal(canonical,
            SpatialReferenceRules.ValidateDefaultLocalCartesian(variant, projectId, mapId));
    }

    [Fact]
    public void ValidateDefaultLocalCartesian_RejectsNA01NonCanonicalVersion()
    {
        var projectId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var mapId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var candidate = RemintDefault(SpatialReferenceRules.CreateDefaultLocalCartesian(projectId, mapId, 100)
            with { DefinitionVersion = 7 });

        var ex = Assert.Throws<CoreDomainConflictException>(() =>
            SpatialReferenceRules.ValidateDefaultLocalCartesian(candidate, projectId, mapId));
        Assert.Contains("A5", ex.Message);
    }

    [Fact]
    public void ValidateDefaultLocalCartesian_RejectsNA02NonCanonicalCapabilities()
    {
        var projectId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var mapId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var candidate = RemintDefault(SpatialReferenceRules.CreateDefaultLocalCartesian(projectId, mapId, 100)
            with { MeasurementCapabilitiesJson = "{\"area\":true,\"length\":true}" });

        var ex = Assert.Throws<CoreDomainConflictException>(() =>
            SpatialReferenceRules.ValidateDefaultLocalCartesian(candidate, projectId, mapId));
        Assert.Contains("A7", ex.Message);
    }

    [Fact]
    public void ValidateDefaultLocalCartesian_RejectsNA03NonCanonicalProvenance()
    {
        var projectId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var mapId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var candidate = RemintDefault(SpatialReferenceRules.CreateDefaultLocalCartesian(projectId, mapId, 100)
            with { ProvenanceJson = "{\"kind\":\"custom\",\"name\":\"fixture\"}" });

        var ex = Assert.Throws<CoreDomainConflictException>(() =>
            SpatialReferenceRules.ValidateDefaultLocalCartesian(candidate, projectId, mapId));
        Assert.Contains("A8", ex.Message);
    }

    [Fact]
    public void ValidateDefaultLocalCartesian_RejectsNA04CombinedCounterexample()
    {
        var projectId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var mapId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var candidate = RemintDefault(SpatialReferenceRules.CreateDefaultLocalCartesian(projectId, mapId, 100)
            with
            {
                DefinitionVersion = 999,
                MeasurementCapabilitiesJson = "{\"area\":true}",
                ProvenanceJson = "{\"kind\":\"custom\"}",
            });

        var ex = Assert.Throws<CoreDomainConflictException>(() =>
            SpatialReferenceRules.ValidateDefaultLocalCartesian(candidate, projectId, mapId));
        Assert.Contains("A5", ex.Message);
    }

    [Fact]
    public void ValidateDefaultLocalCartesian_RejectsNA05BrokenSelfFingerprint()
    {
        var projectId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var mapId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var candidate = SpatialReferenceRules.CreateDefaultLocalCartesian(projectId, mapId, 100)
            with { DefinitionFingerprint = new string('0', 64) };

        var ex = Assert.Throws<CoreDomainConflictException>(() =>
            SpatialReferenceRules.ValidateDefaultLocalCartesian(candidate, projectId, mapId));
        Assert.Contains("A2", ex.Message);
    }

    [Fact]
    public void ValidateDefaultLocalCartesian_RejectsNA06ProjectContextMismatch()
    {
        var projectId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var otherProjectId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
        var mapId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var candidate = SpatialReferenceRules.CreateDefaultLocalCartesian(projectId, mapId, 100);

        var ex = Assert.Throws<CoreDomainConflictException>(() =>
            SpatialReferenceRules.ValidateDefaultLocalCartesian(candidate, otherProjectId, mapId));
        Assert.Contains("A1", ex.Message);
    }

    [Fact]
    public void ValidateDefaultLocalCartesian_RejectsNA07MapIdentityMismatch()
    {
        var projectId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var mapId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var otherMapId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
        var candidate = SpatialReferenceRules.CreateDefaultLocalCartesian(projectId, otherMapId, 100);

        var ex = Assert.Throws<CoreDomainConflictException>(() =>
            SpatialReferenceRules.ValidateDefaultLocalCartesian(candidate, projectId, mapId));
        Assert.Contains("A4", ex.Message);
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
    public void ValidateDefaultLocalCartesian_RejectsNA08EachNonCanonicalFrameField(string field)
    {
        var projectId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var mapId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var canonical = SpatialReferenceRules.CreateDefaultLocalCartesian(projectId, mapId, 100);
        var changed = field switch
        {
            "kind" => canonical with { Kind = SpatialReferenceKind.Projected },
            "unit" => canonical with { CoordinateUnit = "meter" },
            "axis" => canonical with { AxisOrder = SpatialAxisOrder.YX },
            "dimension" => canonical with { Dimension = 3 },
            "wrap" => canonical with { WrapBehavior = SpatialWrapBehavior.WrapX },
            "vertical" => canonical with { VerticalReferenceId = "fixture:vertical" },
            "domain" => canonical with { ValidDomainJson = "{\"max\":1}" },
            _ => canonical with { DefinitionParametersJson = "{\"origin\":\"global\"}" },
        };
        var candidate = RemintDefault(changed);

        var ex = Assert.Throws<CoreDomainConflictException>(() =>
            SpatialReferenceRules.ValidateDefaultLocalCartesian(candidate, projectId, mapId));
        Assert.Contains("A3", ex.Message);
    }

}
