using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using WorldView.Domain.Fields;
using WorldView.Domain.Objects;
using WorldView.Domain.Persistence;

namespace WorldView.Domain.Maps;

/// <summary>Stable, typed fail-closed outcomes of a Profile Adoption validation.</summary>
public enum ProfileAdoptionRejection
{
    InvalidFacts,
    InvalidMapIdentity,
    InvalidDefinition,
    InvalidRevisionIdentity,
    InvalidCursorVersion,
    MissingExtent,
    InvalidExtent,
    InvalidS,
    HalfNotRepresentable,
    HalfScaleExceeded,
    GateQ1NotRepresentable,
    GateQ2PStarExceedsScale,
    GateMExceeded,
    ProvenanceMalformedJson,
    ProvenanceDuplicateKey,
    ProvenanceMissingKey,
    ProvenanceUnknownKey,
    ProvenanceNull,
    ProvenanceWrongType,
    ProvenanceNonCanonicalGuid,
    ProvenanceNonCanonicalDecimal,
    ProvenanceUnsupportedToken,
    ProvenanceCrossFieldMismatch,
    CoordinateFrameMismatch,
    DefinitionIdentityCollision,
}

/// <summary>
/// Authoritative facts supplied by a caller. All values must already be persisted facts:
/// the validator never reads a database, clock, file system or external service.
/// </summary>
public sealed record ProfileAdoptionFacts
{
    public required Guid MapId { get; init; }
    public required SpatialReferenceDefinitionRecord CurrentDefinition { get; init; }
    public required Guid ActiveRevisionId { get; init; }
    public required long CursorVersion { get; init; }
    public required MapExtent Extent { get; init; }
    public required decimal S { get; init; }

    /// <summary>Optional project-scoped identities reserved by immutable prior definitions.</summary>
    public IReadOnlyCollection<string>? ReservedSpatialReferenceIds { get; init; }
}

/// <summary>The derived, immutable adoption candidate. No caller-authored profile is accepted.</summary>
public sealed record ProfileAdoptionCandidate
{
    public required Guid ProjectId { get; init; }
    public required Guid MapId { get; init; }
    public required Guid ActiveRevisionId { get; init; }
    public required long CursorVersion { get; init; }
    public required MapExtent Extent { get; init; }
    public required string SpatialReferenceId { get; init; }
    public required int DefinitionVersion { get; init; }
    public required CoordinatePrecisionProfileRecord Profile { get; init; }
    public required string ProvenanceJson { get; init; }
    public required decimal T { get; init; }
    public required decimal Q { get; init; }
    public required decimal M { get; init; }
    public required int PStar { get; init; }

    /// <summary>The definition whose coordinate frame is preserved byte-for-byte by adoption.</summary>
    public required SpatialReferenceDefinitionRecord FrameSource { get; init; }

    /// <summary>
    /// Materialize the candidate definition with an explicitly supplied creation time and
    /// fingerprint. This is a pure factory: it does not read the system clock or compute a hash.
    /// </summary>
    public SpatialReferenceDefinitionRecord CreateDefinition(long createdAtUtcMs, string definitionFingerprint)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(createdAtUtcMs);
        ArgumentException.ThrowIfNullOrWhiteSpace(definitionFingerprint);
        var source = FrameSource;
        return new SpatialReferenceDefinitionRecord
        {
            ProjectId = source.ProjectId,
            SpatialReferenceId = SpatialReferenceId,
            DefinitionVersion = DefinitionVersion,
            Kind = source.Kind,
            CoordinateUnit = source.CoordinateUnit,
            AxisOrder = source.AxisOrder,
            Dimension = source.Dimension,
            ValidDomainJson = source.ValidDomainJson,
            WrapBehavior = source.WrapBehavior,
            VerticalReferenceId = source.VerticalReferenceId,
            PrecisionProfile = Profile,
            DefinitionParametersJson = source.DefinitionParametersJson,
            MeasurementCapabilitiesJson = source.MeasurementCapabilitiesJson,
            ProvenanceJson = ProvenanceJson,
            DefinitionFingerprint = definitionFingerprint,
            CreatedAtUtcMs = createdAtUtcMs,
        };
    }
}

public sealed record ProfileAdoptionResult
{
    public ProfileAdoptionRejection? Rejection { get; private init; }
    public string? RejectionDetail { get; private init; }
    public ProfileAdoptionCandidate? Candidate { get; private init; }
    public bool Accepted => Rejection is null && Candidate is not null;

    public static ProfileAdoptionResult Accept(ProfileAdoptionCandidate candidate) =>
        new() { Candidate = candidate ?? throw new ArgumentNullException(nameof(candidate)) };

    public static ProfileAdoptionResult Reject(ProfileAdoptionRejection rejection, string detail) =>
        new() { Rejection = rejection, RejectionDetail = detail };
}

/// <summary>
/// Single Domain authority for the r10 Profile Adoption numeric derivation, Gate M and
/// <c>profile-adoption/v1</c> provenance. Pure and deterministic: no I/O, no clock, no randomness,
/// no binary64 and no approximated decimal arithmetic.
/// </summary>
public static class ProfileAdoptionValidator
{
    public const string RuleId = "local-cartesian-l0/v1";
    public const string SourceUserInput = "user_input";
    public const string RoundingModeToken = "ToEven";
    public const string ComparisonToken = "greater_than_or_equal";
    public const string GateMResultToken = "accepted";
    public const string UNumerator = "1";
    public const string UDenominator = "9007199254740992";
    public const string Multiplier = "10";

    private static readonly BigInteger MaxCoefficient = (BigInteger.One << 96) - BigInteger.One;
    private static readonly BigInteger TwoTo53 = BigInteger.One << 53;

    /// <summary>Validate persisted facts and author input <paramref name="s"/>.</summary>
    public static ProfileAdoptionResult Validate(ProfileAdoptionFacts facts)
    {
        if (!TryPrepare(facts, out var prepared, out var rejection, out var detail))
            return ProfileAdoptionResult.Reject(rejection, detail);

        var document = BuildProvenance(facts!, prepared);
        var documentCheck = ValidateProvenanceDocument(document, facts!, prepared, out detail);
        if (documentCheck is not null)
            return ProfileAdoptionResult.Reject(documentCheck.Value, detail);

        return BuildCandidate(facts!, prepared);
    }

    /// <summary>
    /// Strictly validate an existing provenance document against authoritative facts. The
    /// document is never a source of profile values: every value is recomputed from
    /// <paramref name="facts"/> before comparison.
    /// </summary>
    public static ProfileAdoptionResult ValidateProvenance(string provenanceJson, ProfileAdoptionFacts facts)
    {
        if (!TryPrepare(facts, out var prepared, out var rejection, out var detail))
            return ProfileAdoptionResult.Reject(rejection, detail);

        var documentCheck = ValidateProvenanceDocument(provenanceJson, facts!, prepared, out detail);
        if (documentCheck is not null)
            return ProfileAdoptionResult.Reject(documentCheck.Value, detail);

        return BuildCandidate(facts!, prepared);
    }

    /// <summary>
    /// Compare every coordinate-frame field. Returns the mismatch field name, or null when
    /// only identity, definition version, profile, provenance and creation time differ.
    /// </summary>
    public static string? FindCoordinateFrameMismatch(
        SpatialReferenceDefinitionRecord current,
        SpatialReferenceDefinitionRecord candidate)
    {
        if (current is null || candidate is null) return "definition";
        if (current.ProjectId != candidate.ProjectId) return "projectId";
        if (current.Kind != candidate.Kind) return "kind";
        if (!string.Equals(current.CoordinateUnit, candidate.CoordinateUnit, StringComparison.Ordinal)) return "coordinateUnit";
        if (current.AxisOrder != candidate.AxisOrder) return "axisOrder";
        if (current.Dimension != candidate.Dimension) return "dimension";
        if (current.WrapBehavior != candidate.WrapBehavior) return "wrapBehavior";
        if (!string.Equals(current.VerticalReferenceId, candidate.VerticalReferenceId, StringComparison.Ordinal)) return "verticalReferenceId";
        if (!JsonEquivalent(current.ValidDomainJson, candidate.ValidDomainJson)) return "validDomainJson";
        if (!JsonEquivalent(current.DefinitionParametersJson, candidate.DefinitionParametersJson)) return "definitionParametersJson";
        if (!JsonEquivalent(current.MeasurementCapabilitiesJson, candidate.MeasurementCapabilitiesJson)) return "measurementCapabilitiesJson";
        return null;
    }

    private static bool TryPrepare(
        ProfileAdoptionFacts? facts,
        out Prepared prepared,
        out ProfileAdoptionRejection rejection,
        out string detail)
    {
        prepared = default!;
        rejection = ProfileAdoptionRejection.InvalidFacts;
        detail = "facts must be supplied.";
        if (facts is null) return false;

        if (facts.MapId == Guid.Empty)
        {
            rejection = ProfileAdoptionRejection.InvalidMapIdentity;
            detail = "Map ID must be a non-empty GUID.";
            return false;
        }

        var definition = facts.CurrentDefinition;
        if (definition is null || definition.ProjectId == Guid.Empty
            || string.IsNullOrWhiteSpace(definition.SpatialReferenceId))
        {
            rejection = ProfileAdoptionRejection.InvalidDefinition;
            detail = "Current Spatial Reference definition must be a valid project-scoped definition.";
            return false;
        }

        if (definition.DefinitionVersion < 1)
        {
            rejection = ProfileAdoptionRejection.InvalidDefinition;
            detail = "Current Spatial Reference definition version must be >= 1.";
            return false;
        }

        if (facts.ActiveRevisionId == Guid.Empty)
        {
            rejection = ProfileAdoptionRejection.InvalidRevisionIdentity;
            detail = "Active Initial State revision ID must be a non-empty GUID.";
            return false;
        }

        if (facts.CursorVersion < 0)
        {
            rejection = ProfileAdoptionRejection.InvalidCursorVersion;
            detail = "Initial State cursor version must be non-negative.";
            return false;
        }

        if (facts.Extent is null)
        {
            rejection = ProfileAdoptionRejection.MissingExtent;
            detail = "An active declared Extent is required for Profile Adoption.";
            return false;
        }

        try
        {
            MapExtentRules.Validate(facts.Extent);
        }
        catch (ArgumentException ex)
        {
            rejection = ProfileAdoptionRejection.InvalidExtent;
            detail = ex.Message;
            return false;
        }

        var numericRejection = TryDeriveNumeric(ExactDecimalText.GetParts(facts.S), out var derived);
        if (numericRejection is not null)
        {
            rejection = numericRejection.Value;
            detail = $"Exact s/t/Q derivation rejected: {numericRejection.Value}.";
            return false;
        }

        var extentRejection = TryMaximumAbsoluteEdge(facts.Extent, out var mParts, out var maximum);
        if (extentRejection is not null)
        {
            rejection = extentRejection.Value;
            detail = $"Extent edges could not be read exactly: {extentRejection.Value}.";
            return false;
        }

        var gateRejection = EvaluateGateM(derived.TParts, mParts);
        if (gateRejection is not null)
        {
            rejection = gateRejection.Value;
            detail = $"Gate M rejected: t={ExactDecimalText.Format(derived.T)}, M={ExactDecimalText.Format(maximum)}.";
            return false;
        }

        prepared = new Prepared(
            definition.ProjectId,
            derived.TParts,
            derived.QParts,
            derived.T,
            derived.Q,
            derived.PStar,
            mParts,
            maximum);
        rejection = default;
        detail = string.Empty;
        return true;
    }

    internal static ProfileAdoptionRejection? TryDeriveNumeric(
        ExactDecimalText.Parts sParts,
        out DerivedNumeric derived)
    {
        derived = default!;
        if (sParts.IsNegative || sParts.Coefficient.IsZero)
            return ProfileAdoptionRejection.InvalidS;

        var tCoefficient = sParts.Coefficient;
        var tScale = sParts.Scale;
        if (tCoefficient.IsEven)
        {
            tCoefficient /= 2;
        }
        else
        {
            tCoefficient *= 5;
            tScale++;
        }

        ExactDecimalText.NormalizeParts(ref tCoefficient, ref tScale);
        if (tScale > 27)
            return ProfileAdoptionRejection.HalfScaleExceeded;
        if (tCoefficient > MaxCoefficient)
            return ProfileAdoptionRejection.HalfNotRepresentable;

        var qCoefficient = tCoefficient;
        var qScale = tScale + 1;
        ExactDecimalText.NormalizeParts(ref qCoefficient, ref qScale);
        var q1Rejection = CheckGateQ1(qCoefficient, qScale);
        if (q1Rejection is not null)
            return q1Rejection;

        var pStarRejection = ComputePStar(qCoefficient, qScale, out var pStar);
        if (pStarRejection is not null)
            return pStarRejection;

        if (!ExactDecimalText.TryCreateDecimal(false, tCoefficient, tScale, out var t)
            || !ExactDecimalText.TryCreateDecimal(false, qCoefficient, qScale, out var q))
            return ProfileAdoptionRejection.GateQ1NotRepresentable;

        derived = new DerivedNumeric(
            new ExactDecimalText.Parts(false, tCoefficient, tScale),
            new ExactDecimalText.Parts(false, qCoefficient, qScale),
            t,
            q,
            pStar);
        return null;
    }

    internal static ProfileAdoptionRejection? CheckGateQ1(BigInteger qCoefficient, int qScale) =>
        qCoefficient <= BigInteger.Zero || qScale < 0 || qScale > 28 || qCoefficient > MaxCoefficient
            ? ProfileAdoptionRejection.GateQ1NotRepresentable
            : null;

    internal static ProfileAdoptionRejection? ComputePStar(
        BigInteger qCoefficient,
        int qScale,
        out int pStar)
    {
        pStar = -1;
        if (qCoefficient <= BigInteger.Zero || qScale < 0)
            return ProfileAdoptionRejection.GateQ1NotRepresentable;

        var target = BigInteger.Pow(10, qScale);
        var doubled = 2 * qCoefficient;
        for (var candidate = 0; candidate <= 28; candidate++)
        {
            if (doubled * BigInteger.Pow(10, candidate) >= target)
            {
                pStar = candidate;
                return null;
            }
        }

        return ProfileAdoptionRejection.GateQ2PStarExceedsScale;
    }

    internal static ProfileAdoptionRejection? EvaluateGateM(
        ExactDecimalText.Parts tParts,
        ExactDecimalText.Parts mParts)
    {
        var left = tParts.Coefficient * TwoTo53 * BigInteger.Pow(10, mParts.Scale);
        var right = 10 * mParts.Coefficient * BigInteger.Pow(10, tParts.Scale);
        return left >= right ? null : ProfileAdoptionRejection.GateMExceeded;
    }

    private static ProfileAdoptionRejection? TryMaximumAbsoluteEdge(
        MapExtent extent,
        out ExactDecimalText.Parts maximumParts,
        out decimal maximum)
    {
        maximumParts = new ExactDecimalText.Parts(false, BigInteger.Zero, 0);
        maximum = decimal.Zero;

        var first = true;
        foreach (var edge in new[] { extent.MinX, extent.MinY, extent.MaxX, extent.MaxY })
        {
            var parts = ExactDecimalText.GetParts(edge);
            var coefficient = BigInteger.Abs(parts.Coefficient);
            if (!first && ExactDecimalText.CompareRational(
                    coefficient,
                    BigInteger.Pow(10, parts.Scale),
                    maximumParts.Coefficient,
                    BigInteger.Pow(10, maximumParts.Scale)) <= 0)
                continue;

            maximumParts = new ExactDecimalText.Parts(false, coefficient, parts.Scale);
            first = false;
        }

        return ExactDecimalText.TryCreateDecimal(false, maximumParts.Coefficient, maximumParts.Scale, out maximum)
            ? null
            : ProfileAdoptionRejection.InvalidExtent;
    }

    private static ProfileAdoptionResult BuildCandidate(ProfileAdoptionFacts facts, Prepared prepared)
    {
        var definition = facts.CurrentDefinition;
        if (definition.DefinitionVersion == int.MaxValue)
            return ProfileAdoptionResult.Reject(
                ProfileAdoptionRejection.InvalidDefinition,
                "Definition version cannot progress beyond Int32.MaxValue.");

        var version = definition.DefinitionVersion + 1;
        // The identity digest must cover the exact RFC 8785 bytes that SpatialReferenceRules.Create
        // persists. Canonicalize once here, then hash those bytes; never hash pre-canonical JSON.
        var provenance = FieldManifestCanonicalizer.Canonicalize(BuildProvenance(facts, prepared));
        var digest = CanonicalJson.Sha256Hex(provenance)[..16];
        var spatialReferenceId = $"adopted-profile-{facts.MapId:N}-v{version}-{digest}";
        var profileId = $"profile-{facts.MapId:N}-v{version}";

        if (string.Equals(spatialReferenceId, definition.SpatialReferenceId, StringComparison.Ordinal)
            || facts.ReservedSpatialReferenceIds?.Contains(spatialReferenceId, StringComparer.Ordinal) == true)
        {
            return ProfileAdoptionResult.Reject(
                ProfileAdoptionRejection.DefinitionIdentityCollision,
                $"Immutable Spatial Reference identity '{spatialReferenceId}' is already reserved.");
        }

        var candidate = new ProfileAdoptionCandidate
        {
            ProjectId = prepared.ProjectId,
            MapId = facts.MapId,
            ActiveRevisionId = facts.ActiveRevisionId,
            CursorVersion = facts.CursorVersion,
            Extent = facts.Extent,
            SpatialReferenceId = spatialReferenceId,
            DefinitionVersion = version,
            Profile = new CoordinatePrecisionProfileRecord
            {
                ProfileId = profileId,
                Version = version,
                CoordinateUnit = definition.CoordinateUnit,
                AxisOrder = definition.AxisOrder,
                NumericRepresentation = $"decimal-fixed/{prepared.PStar}",
                MaximumAbsoluteQuantizationError = prepared.Q,
                RoundingMode = MidpointRounding.ToEven,
                MinimumAuthoringTolerance = prepared.T,
                SmallestMeaningfulFeatureSize = facts.S,
            },
            ProvenanceJson = provenance,
            T = prepared.T,
            Q = prepared.Q,
            M = prepared.Maximum,
            PStar = prepared.PStar,
            FrameSource = definition,
        };

        var frameMismatch = FindCoordinateFrameMismatch(definition, candidate.CreateDefinition(0, "frame-self-check"));
        if (frameMismatch is not null)
            return ProfileAdoptionResult.Reject(
                ProfileAdoptionRejection.CoordinateFrameMismatch,
                $"Coordinate frame field '{frameMismatch}' changed during adoption.");

        return ProfileAdoptionResult.Accept(candidate);
    }

    private static string BuildProvenance(ProfileAdoptionFacts facts, Prepared prepared)
    {
        var s = ExactDecimalText.Format(facts.S);
        var m = ExactDecimalText.Format(prepared.Maximum);
        var mapId = facts.MapId.ToString("D").ToLowerInvariant();
        var revisionId = facts.ActiveRevisionId.ToString("D").ToLowerInvariant();
        var text = ExactDecimalText.Format(facts.Extent.MinX);
        var minY = ExactDecimalText.Format(facts.Extent.MinY);
        var maxX = ExactDecimalText.Format(facts.Extent.MaxX);
        var maxY = ExactDecimalText.Format(facts.Extent.MaxY);
        var t = ExactDecimalText.Format(prepared.T);
        var q = ExactDecimalText.Format(prepared.Q);

        return string.Concat(
            "{\"schema\":\"profile-adoption/v1\",\"source\":{",
            "\"mapId\":\"", mapId, "\",",
            "\"extentRevisionId\":\"", revisionId, "\",",
            "\"extent\":{",
            "\"minX\":\"", text, "\",",
            "\"minY\":\"", minY, "\",",
            "\"maxX\":\"", maxX, "\",",
            "\"maxY\":\"", maxY, "\"},",
            "\"s\":{\"value\":\"", s, "\",\"source\":\"user_input\"}},",
            "\"derivation\":{",
            "\"ruleId\":\"local-cartesian-l0/v1\",",
            "\"t\":\"", t, "\",",
            "\"maximumAbsoluteQuantizationError\":\"", q, "\",",
            "\"roundingMode\":\"ToEven\",",
            "\"decimalPlaces\":", prepared.PStar.ToString(CultureInfo.InvariantCulture), ",",
            "\"numericRepresentation\":\"decimal-fixed/", prepared.PStar.ToString(CultureInfo.InvariantCulture), "\"},",
            "\"gateM\":{",
            "\"m\":\"", m, "\",",
            "\"uNumerator\":\"1\",",
            "\"uDenominator\":\"9007199254740992\",",
            "\"multiplier\":\"10\",",
            "\"comparison\":\"greater_than_or_equal\",",
            "\"result\":\"accepted\"}}");
    }

    private static ProfileAdoptionRejection? ValidateProvenanceDocument(
        string provenanceJson,
        ProfileAdoptionFacts facts,
        Prepared prepared,
        out string detail)
    {
        detail = string.Empty;
        if (string.IsNullOrWhiteSpace(provenanceJson))
        {
            detail = "Provenance JSON must be a non-empty object.";
            return ProfileAdoptionRejection.ProvenanceMalformedJson;
        }

        try
        {
            using var document = JsonDocument.Parse(provenanceJson, new JsonDocumentOptions
            {
                AllowTrailingCommas = false,
                CommentHandling = JsonCommentHandling.Disallow,
                MaxDepth = 32,
            });
            var root = document.RootElement;
            RequireObject(root, "$",
                ["schema", "source", "derivation", "gateM"], out var rootFields);

            RequireString(rootFields, "schema", "$", out var schema);
            RequireToken(schema, "profile-adoption/v1", "$.schema");

            RequireObject(rootFields["source"], "$.source",
                ["mapId", "extentRevisionId", "extent", "s"], out var source);
            RequireObject(source["extent"], "$.source.extent",
                ["minX", "minY", "maxX", "maxY"], out var extentFields);
            RequireObject(source["s"], "$.source.s",
                ["value", "source"], out var sFields);

            RequireObject(rootFields["derivation"], "$.derivation",
                ["ruleId", "t", "maximumAbsoluteQuantizationError", "roundingMode", "decimalPlaces", "numericRepresentation"],
                out var derivation);

            RequireObject(rootFields["gateM"], "$.gateM",
                ["m", "uNumerator", "uDenominator", "multiplier", "comparison", "result"], out var gate);

            var mapId = RequireGuid(source, "mapId", "$.source.mapId");
            if (mapId != facts.MapId)
                throw new ProvenanceException(
                    ProfileAdoptionRejection.ProvenanceCrossFieldMismatch, "$.source.mapId does not match the owning Map.");

            var revisionId = RequireGuid(source, "extentRevisionId", "$.source.extentRevisionId");
            if (revisionId != facts.ActiveRevisionId)
                throw new ProvenanceException(
                    ProfileAdoptionRejection.ProvenanceCrossFieldMismatch,
                    "$.source.extentRevisionId does not match the active revision.");

            RequireDecimal(extentFields, "minX", "$.source.extent.minX", facts.Extent.MinX);
            RequireDecimal(extentFields, "minY", "$.source.extent.minY", facts.Extent.MinY);
            RequireDecimal(extentFields, "maxX", "$.source.extent.maxX", facts.Extent.MaxX);
            RequireDecimal(extentFields, "maxY", "$.source.extent.maxY", facts.Extent.MaxY);

            RequireDecimal(sFields, "value", "$.source.s.value", facts.S);
            RequireString(sFields, "source", "$.source.s.source", out var sSource);
            RequireToken(sSource, SourceUserInput, "$.source.s.source");

            RequireString(derivation, "ruleId", "$.derivation.ruleId", out var ruleId);
            RequireToken(ruleId, RuleId, "$.derivation.ruleId");
            RequireDecimal(derivation, "t", "$.derivation.t", prepared.T);
            RequireDecimal(derivation, "maximumAbsoluteQuantizationError",
                "$.derivation.maximumAbsoluteQuantizationError", prepared.Q);
            RequireString(derivation, "roundingMode", "$.derivation.roundingMode", out var roundingMode);
            RequireToken(roundingMode, RoundingModeToken, "$.derivation.roundingMode");

            var decimalPlaces = RequireNonNegativeInteger(derivation, "decimalPlaces", "$.derivation.decimalPlaces");
            if (decimalPlaces != prepared.PStar)
                throw new ProvenanceException(
                    ProfileAdoptionRejection.ProvenanceCrossFieldMismatch,
                    "$.derivation.decimalPlaces does not match the exact p* derivation.");

            RequireString(derivation, "numericRepresentation", "$.derivation.numericRepresentation", out var representation);
            RequireToken(
                representation,
                $"decimal-fixed/{prepared.PStar}",
                "$.derivation.numericRepresentation");

            RequireDecimal(gate, "m", "$.gateM.m", prepared.Maximum);
            RequireString(gate, "uNumerator", "$.gateM.uNumerator", out var uNumerator);
            RequireToken(uNumerator, UNumerator, "$.gateM.uNumerator");
            RequireString(gate, "uDenominator", "$.gateM.uDenominator", out var uDenominator);
            RequireToken(uDenominator, UDenominator, "$.gateM.uDenominator");
            RequireString(gate, "multiplier", "$.gateM.multiplier", out var multiplier);
            RequireToken(multiplier, Multiplier, "$.gateM.multiplier");
            RequireString(gate, "comparison", "$.gateM.comparison", out var comparison);
            RequireToken(comparison, ComparisonToken, "$.gateM.comparison");
            RequireString(gate, "result", "$.gateM.result", out var result);
            RequireToken(result, GateMResultToken, "$.gateM.result");

            return null;
        }
        catch (ProvenanceException ex)
        {
            detail = ex.Message;
            return ex.Rejection;
        }
        catch (System.Text.Json.JsonException ex)
        {
            detail = ex.Message;
            return ProfileAdoptionRejection.ProvenanceMalformedJson;
        }
    }

    private static void RequireObject(
        JsonElement parent,
        string path,
        string[] expected,
        out Dictionary<string, JsonElement> fields)
    {
        if (parent.ValueKind != System.Text.Json.JsonValueKind.Object)
            throw new ProvenanceException(ProfileAdoptionRejection.ProvenanceWrongType, $"{path} must be a JSON object.");

        fields = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var property in parent.EnumerateObject())
        {
            if (!fields.TryAdd(property.Name, property.Value))
                throw new ProvenanceException(
                    ProfileAdoptionRejection.ProvenanceDuplicateKey,
                    $"{path}.{property.Name} appears more than once.");
        }

        var allowed = new HashSet<string>(expected, StringComparer.Ordinal);
        foreach (var key in expected)
        {
            if (!fields.ContainsKey(key))
                throw new ProvenanceException(ProfileAdoptionRejection.ProvenanceMissingKey, $"{path}.{key} is missing.");
        }

        foreach (var key in fields.Keys)
        {
            if (!allowed.Contains(key))
                throw new ProvenanceException(ProfileAdoptionRejection.ProvenanceUnknownKey, $"{path}.{key} is not allowed.");
        }
    }

    private static void RequireString(
        Dictionary<string, JsonElement> fields,
        string key,
        string path,
        out string value)
    {
        var element = fields[key];
        if (element.ValueKind == System.Text.Json.JsonValueKind.Null)
            throw new ProvenanceException(ProfileAdoptionRejection.ProvenanceNull, $"{path} must not be null.");
        if (element.ValueKind != System.Text.Json.JsonValueKind.String)
            throw new ProvenanceException(ProfileAdoptionRejection.ProvenanceWrongType, $"{path} must be a JSON string.");
        value = element.GetString()!;
    }

    private static void RequireToken(string actual, string expected, string path)
    {
        if (!string.Equals(actual, expected, StringComparison.Ordinal))
            throw new ProvenanceException(
                ProfileAdoptionRejection.ProvenanceUnsupportedToken,
                $"{path} must be the exact token '{expected}'.");
    }

    private static Guid RequireGuid(Dictionary<string, JsonElement> fields, string key, string path)
    {
        RequireString(fields, key, path, out var text);
        if (!Guid.TryParseExact(text, "D", out var value)
            || !string.Equals(value.ToString("D"), text, StringComparison.Ordinal))
            throw new ProvenanceException(
                ProfileAdoptionRejection.ProvenanceNonCanonicalGuid,
                $"{path} must be a lowercase canonical D-form GUID.");
        return value;
    }

    private static void RequireDecimal(
        Dictionary<string, JsonElement> fields,
        string key,
        string path,
        decimal expected)
    {
        RequireString(fields, key, path, out var text);
        decimal parsed;
        try
        {
            parsed = ExactDecimalText.Parse(text);
        }
        catch (FormatException)
        {
            throw new ProvenanceException(
                ProfileAdoptionRejection.ProvenanceNonCanonicalDecimal,
                $"{path} must be canonical invariant fixed-point decimal text.");
        }

        if (!string.Equals(ExactDecimalText.Format(parsed), ExactDecimalText.Format(expected), StringComparison.Ordinal))
            throw new ProvenanceException(
                ProfileAdoptionRejection.ProvenanceCrossFieldMismatch,
                $"{path} does not match the authoritative decimal fact.");
    }

    private static int RequireNonNegativeInteger(
        Dictionary<string, JsonElement> fields,
        string key,
        string path)
    {
        var element = fields[key];
        if (element.ValueKind == System.Text.Json.JsonValueKind.Null)
            throw new ProvenanceException(ProfileAdoptionRejection.ProvenanceNull, $"{path} must not be null.");
        if (element.ValueKind != System.Text.Json.JsonValueKind.Number)
            throw new ProvenanceException(ProfileAdoptionRejection.ProvenanceWrongType, $"{path} must be a JSON integer.");

        var raw = element.GetRawText();
        if (raw.Length == 0 || raw[0] == '-' || (raw.Length > 1 && raw[0] == '0'))
            throw new ProvenanceException(ProfileAdoptionRejection.ProvenanceWrongType, $"{path} must be a non-negative base-10 integer.");
        foreach (var character in raw)
        {
            if (character is < '0' or > '9')
                throw new ProvenanceException(ProfileAdoptionRejection.ProvenanceWrongType, $"{path} must be a non-negative base-10 integer.");
        }

        if (!element.TryGetInt32(out var value))
            throw new ProvenanceException(ProfileAdoptionRejection.ProvenanceWrongType, $"{path} is outside the Int32 range.");
        return value;
    }

    private static bool JsonEquivalent(string left, string right)
    {
        try
        {
            return string.Equals(
                FieldManifestCanonicalizer.Canonicalize(left),
                FieldManifestCanonicalizer.Canonicalize(right),
                StringComparison.Ordinal);
        }
        catch (CoreDomainDataException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private sealed class ProvenanceException : Exception
    {
        public ProfileAdoptionRejection Rejection { get; }

        public ProvenanceException(ProfileAdoptionRejection rejection, string message) : base(message) =>
            Rejection = rejection;
    }

    internal sealed record DerivedNumeric(
        ExactDecimalText.Parts TParts,
        ExactDecimalText.Parts QParts,
        decimal T,
        decimal Q,
        int PStar);

    internal sealed record Prepared(
        Guid ProjectId,
        ExactDecimalText.Parts TParts,
        ExactDecimalText.Parts QParts,
        decimal T,
        decimal Q,
        int PStar,
        ExactDecimalText.Parts MParts,
        decimal Maximum);
}
