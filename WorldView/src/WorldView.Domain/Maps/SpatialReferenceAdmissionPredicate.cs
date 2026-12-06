using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using WorldView.Domain.Fields;
using WorldView.Domain.Objects;
using WorldView.Domain.Persistence;

namespace WorldView.Domain.Maps;

/// <summary>The only two identity admission branches permitted by PRA-03 G1.</summary>
public enum SpatialReferenceAdmissionBranch
{
    BranchA,
    BranchB,
}

/// <summary>A deterministic first-failure result from the PRA-03 dual-branch predicate.</summary>
public sealed record SpatialReferenceAdmissionResult
{
    private SpatialReferenceAdmissionResult(
        bool accepted,
        SpatialReferenceAdmissionBranch? branch,
        string? failedCheck,
        string detail)
    {
        Accepted = accepted;
        Branch = branch;
        FailedCheck = failedCheck;
        Detail = detail;
    }

    public bool Accepted { get; }
    public SpatialReferenceAdmissionBranch? Branch { get; }
    public string? FailedCheck { get; }
    public string Detail { get; }

    internal static SpatialReferenceAdmissionResult Admit(SpatialReferenceAdmissionBranch branch) =>
        new(true, branch, null, string.Empty);

    internal static SpatialReferenceAdmissionResult Reject(string check, string detail) =>
        new(false, null, check, detail);
}

/// <summary>
/// PRA-03 G1 identity admission. The Map and definition must be obtained from the authoritative
/// read chain; this predicate does not read persistence and does not mint or synthesize identities.
/// Branch B establishes generated-shape self-authentication, not derivation legitimacy.
/// </summary>
public static class SpatialReferenceAdmissionPredicate
{
    private static readonly string[] RootMembers = ["schema", "source", "derivation", "gateM"];
    private static readonly string[] SourceMembers = ["mapId", "extentRevisionId", "extent", "s"];
    private static readonly string[] ExtentMembers = ["minX", "minY", "maxX", "maxY"];
    private static readonly string[] SMembers = ["value", "source"];
    private static readonly string[] DerivationMembers =
        ["ruleId", "t", "maximumAbsoluteQuantizationError", "roundingMode", "decimalPlaces", "numericRepresentation"];
    private static readonly string[] GateMembers =
        ["m", "uNumerator", "uDenominator", "multiplier", "comparison", "result"];

    public static SpatialReferenceAdmissionResult Evaluate(
        MapRecord map,
        SpatialReferenceDefinitionRecord definition)
        => Evaluate(map, definition, branchBFault: null);

    /// <summary>
    /// Internal test seam overload: <paramref name="branchBFault"/> injects one unexpected
    /// exception after Branch A declines and immediately before Branch B evaluation begins —
    /// inside the B10-protected region — to prove the fail-closed catch-all. Production
    /// callers always use the two-argument overload; nothing sets this parameter outside tests.
    /// </summary>
    internal static SpatialReferenceAdmissionResult Evaluate(
        MapRecord map,
        SpatialReferenceDefinitionRecord definition,
        Action? branchBFault)
    {
        if (map is null || definition is null)
            return SpatialReferenceAdmissionResult.Reject("B1", "Map and definition are required.");

        try
        {
            // Evaluate Branch A first, but do not let a failed A candidate short-circuit Branch B.
            // This is what makes the two branches mutually exclusive while preserving B2's first
            // failure for an adoption-shaped record with no profile.
            try
            {
                _ = SpatialReferenceRules.ValidateDefaultLocalCartesian(definition, map);
                return SpatialReferenceAdmissionResult.Admit(SpatialReferenceAdmissionBranch.BranchA);
            }
            catch (CoreDomainConflictException)
            {
                // Continue to Branch B; its ordered checks determine the authoritative failure.
            }
            catch (ArgumentException)
            {
                // Continue to Branch B; its ordered checks determine the authoritative failure.
            }
            catch (CoreDomainDataException)
            {
                // Continue to Branch B; the authoritative read boundary normally rejects this first.
            }

            branchBFault?.Invoke();
            return EvaluateBranchB(map, definition);
        }
        // B10 — final fail-closed catch-all (normative last evaluation stage). Any unexpected
        // exception inside the evaluation becomes a deterministic Reject("B10", …); it never
        // escapes to the caller and never overrides a specific Reject already returned by an
        // earlier check (specific rejections are returns, not throws). Process-fatal exceptions
        // are deliberately excluded from the filter and are not swallowed.
        catch (Exception ex)
            when (ex is not OutOfMemoryException
                and not StackOverflowException
                and not AccessViolationException)
        {
            // Deterministic detail: only the exception type's full name — no message, no
            // random values, no timestamps, no unstable ToString().
            return SpatialReferenceAdmissionResult.Reject(
                "B10",
                $"Unexpected evaluation failure ({ex.GetType().FullName}); fail-closed, no identity mapping.");
        }
    }

    public static void Require(MapRecord map, SpatialReferenceDefinitionRecord definition)
    {
        var result = Evaluate(map, definition);
        if (!result.Accepted)
            throw new CoreDomainConflictException(
                $"PRA-03 identity admission rejected at {result.FailedCheck}: {result.Detail}");
    }

    /// <summary>Branch B evaluation only; internal so the branch-exclusivity tests can call it
    /// directly on records that Branch A admits. The public <c>Evaluate</c> is the only entry
    /// point production code may use.</summary>
    internal static SpatialReferenceAdmissionResult EvaluateBranchB(
        MapRecord map,
        SpatialReferenceDefinitionRecord definition)
    {
        // B1 — project and authoritative Map binding.
        if (map.ProjectId == Guid.Empty || map.MapId == Guid.Empty
            || definition.ProjectId != map.ProjectId
            || string.IsNullOrWhiteSpace(map.SpatialReferenceId)
            || !string.Equals(definition.SpatialReferenceId, map.SpatialReferenceId, StringComparison.Ordinal))
            return Reject("B1", "Definition is not the requested Project/Map-bound definition.");

        // B2 — profile present.
        var profile = definition.PrecisionProfile;
        if (profile is null) return Reject("B2", "Profile Adoption descendant requires a precision profile.");

        // B3 — version progressed.
        if (definition.DefinitionVersion < 2)
            return Reject("B3", "Profile Adoption descendant version must be >= 2.");

        // B4 — canonical measurement capabilities.
        string capabilities;
        try { capabilities = FieldManifestCanonicalizer.Canonicalize(definition.MeasurementCapabilitiesJson); }
        catch (Exception ex) when (ex is CoreDomainDataException or ArgumentException) { return Reject("B4", ex.Message); }
        if (!string.Equals(capabilities, "{}", StringComparison.Ordinal))
            return Reject("B4", "Measurement capabilities must remain canonical empty capabilities.");

        // B5 — canonical Local Cartesian frame.
        if (definition.Kind != SpatialReferenceKind.LocalCartesian
            || !string.Equals(definition.CoordinateUnit, "world-unit", StringComparison.Ordinal)
            || definition.AxisOrder != SpatialAxisOrder.XY
            || definition.Dimension != 2
            || definition.WrapBehavior != SpatialWrapBehavior.None
            || definition.VerticalReferenceId is not null
            || !IsCanonicalJson(definition.ValidDomainJson, "{}")
            || !IsCanonicalJson(definition.DefinitionParametersJson, "{\"origin\":\"map-local\"}"))
            return Reject("B5", "Profile Adoption descendant changed the canonical coordinate frame.");

        // B6 — exact adoption ID pattern (map N-form, own version, 16 lowercase hex).
        var idPrefix = $"adopted-profile-{map.MapId:N}-v{definition.DefinitionVersion.ToString(CultureInfo.InvariantCulture)}-";
        if (!definition.SpatialReferenceId.StartsWith(idPrefix, StringComparison.Ordinal))
            return Reject("B6", "Spatial Reference ID does not match the exact adoption identity pattern.");
        var digest = definition.SpatialReferenceId[idPrefix.Length..];
        if (digest.Length != 16 || !IsLowerHex(digest))
            return Reject("B6", "Spatial Reference ID digest suffix must be 16 lowercase hexadecimal characters.");

        // B8 — parse + schema before member-set and field-level checks.
        JsonDocument document;
        try
        {
            if (string.IsNullOrWhiteSpace(definition.ProvenanceJson))
                return Reject("B8", "Provenance text is missing.");
            document = JsonDocument.Parse(definition.ProvenanceJson);
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException)
        {
            return Reject("B8", ex.Message);
        }
        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("schema", out var schema)
                || schema.ValueKind != JsonValueKind.String
                || !string.Equals(schema.GetString(), "profile-adoption/v1", StringComparison.Ordinal))
                return Reject("B8", "Provenance must be an object with String schema profile-adoption/v1.");

            // B14 — exact member sets and duplicate rejection at every structural level.
            if (!HasExactMembers(root, RootMembers)
                || !HasExactMembers(root.GetProperty("source"), SourceMembers)
                || !HasExactMembers(root.GetProperty("source").GetProperty("extent"), ExtentMembers)
                || !HasExactMembers(root.GetProperty("source").GetProperty("s"), SMembers)
                || !HasExactMembers(root.GetProperty("derivation"), DerivationMembers)
                || !HasExactMembers(root.GetProperty("gateM"), GateMembers))
                return Reject("B14", "Provenance structural objects must have exact, unique member sets.");

            var source = root.GetProperty("source");
            var extent = source.GetProperty("extent");
            var s = source.GetProperty("s");
            var derivation = root.GetProperty("derivation");
            var gate = root.GetProperty("gateM");

            // B9 — provenance source Map identity.
            if (!IsString(source.GetProperty("mapId"), out var sourceMapId)
                || !string.Equals(sourceMapId, map.MapId.ToString("D").ToLowerInvariant(), StringComparison.Ordinal))
                return Reject("B9", "source.mapId must be the current Map GUID in canonical D form.");

            // B11 — exact profile identity pair.
            if (!string.Equals(profile.ProfileId, $"profile-{map.MapId:N}-v{definition.DefinitionVersion}", StringComparison.Ordinal)
                || profile.Version != definition.DefinitionVersion)
                return Reject("B11", "Precision Profile identity/version pair does not match the adopted definition.");

            // B12 — decimalPlaces token/lexical contract and profile↔provenance consistency.
            var decimalPlacesToken = derivation.GetProperty("decimalPlaces");
            if (decimalPlacesToken.ValueKind != JsonValueKind.Number
                || !int.TryParse(decimalPlacesToken.GetRawText(), NumberStyles.None, CultureInfo.InvariantCulture, out var decimalPlaces)
                || decimalPlaces < 0
                || !string.Equals(decimalPlacesToken.GetRawText(), decimalPlaces.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal))
                return Reject("B12", "derivation.decimalPlaces must be a canonical nonnegative Int32 JSON integer.");

            var expectedNumeric = $"decimal-fixed/{decimalPlaces.ToString(CultureInfo.InvariantCulture)}";
            if (!string.Equals(profile.NumericRepresentation, expectedNumeric, StringComparison.Ordinal)
                || !IsString(derivation.GetProperty("numericRepresentation"), out var provenanceNumeric)
                || !string.Equals(provenanceNumeric, expectedNumeric, StringComparison.Ordinal)
                || profile.RoundingMode != MidpointRounding.ToEven
                || !IsString(derivation.GetProperty("roundingMode"), out var rounding)
                || !string.Equals(rounding, "ToEven", StringComparison.Ordinal)
                || !IsString(derivation.GetProperty("t"), out var t)
                || !string.Equals(ExactDecimalText.Format(profile.MinimumAuthoringTolerance), t, StringComparison.Ordinal)
                || !IsString(derivation.GetProperty("maximumAbsoluteQuantizationError"), out var q)
                || !string.Equals(ExactDecimalText.Format(profile.MaximumAbsoluteQuantizationError), q, StringComparison.Ordinal)
                || !IsString(s.GetProperty("value"), out var sValue)
                || !string.Equals(ExactDecimalText.Format(profile.SmallestMeaningfulFeatureSize), sValue, StringComparison.Ordinal))
                return Reject("B12", "Precision Profile and provenance derivation fields are inconsistent.");

            // B15 — canonical D-form revision GUID.
            if (!IsString(source.GetProperty("extentRevisionId"), out var revisionText)
                || !Guid.TryParseExact(revisionText, "D", out var revisionId)
                || !string.Equals(revisionId.ToString("D").ToLowerInvariant(), revisionText, StringComparison.Ordinal))
                return Reject("B15", "source.extentRevisionId must be a canonical lowercase D-form GUID String.");

            // B16 — canonical fixed-point decimal strings.
            foreach (var name in ExtentMembers)
                if (!IsCanonicalDecimalString(extent.GetProperty(name)))
                    return Reject("B16", $"source.extent.{name} is not canonical exact-decimal text.");
            if (!IsCanonicalDecimalString(gate.GetProperty("m")))
                return Reject("B16", "gateM.m is not canonical exact-decimal text.");

            // B17 — fixed generation tokens, with String token-kind required.
            if (!IsString(s.GetProperty("source"), out var sourceKind)
                || !string.Equals(sourceKind, "user_input", StringComparison.Ordinal)
                || !IsString(derivation.GetProperty("ruleId"), out var ruleId)
                || !string.Equals(ruleId, "local-cartesian-l0/v1", StringComparison.Ordinal)
                || !IsString(gate.GetProperty("uNumerator"), out var numerator)
                || !string.Equals(numerator, "1", StringComparison.Ordinal)
                || !IsString(gate.GetProperty("uDenominator"), out var denominator)
                || !string.Equals(denominator, "9007199254740992", StringComparison.Ordinal)
                || !IsString(gate.GetProperty("multiplier"), out var multiplier)
                || !string.Equals(multiplier, "10", StringComparison.Ordinal)
                || !IsString(gate.GetProperty("comparison"), out var comparison)
                || !string.Equals(comparison, "greater_than_or_equal", StringComparison.Ordinal)
                || !IsString(gate.GetProperty("result"), out var result)
                || !string.Equals(result, "accepted", StringComparison.Ordinal))
                return Reject("B17", "Provenance contains a non-canonical fixed generation token.");

            // B13 — canonical text and strict ASCII, before any digest computation.
            string canonical;
            try { canonical = FieldManifestCanonicalizer.Canonicalize(definition.ProvenanceJson); }
            catch (Exception ex) when (ex is CoreDomainDataException or ArgumentException) { return Reject("B13", ex.Message); }
            if (!string.Equals(canonical, definition.ProvenanceJson, StringComparison.Ordinal)
                || definition.ProvenanceJson.Any(c => c > 0x7f))
                return Reject("B13", "Predicate provenance input must be canonical RFC 8785 ASCII text.");

            // B7 — hash exactly the as-delivered canonical provenance text.
            var actualDigest = CanonicalJson.Sha256Hex(definition.ProvenanceJson)[..16];
            if (!string.Equals(digest, actualDigest, StringComparison.Ordinal))
                return Reject("B7", "Spatial Reference ID digest does not match the as-delivered provenance text.");
        }

        return SpatialReferenceAdmissionResult.Admit(SpatialReferenceAdmissionBranch.BranchB);
    }

    private static bool HasExactMembers(JsonElement value, IReadOnlyCollection<string> expected)
    {
        if (value.ValueKind != JsonValueKind.Object) return false;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in value.EnumerateObject())
            if (!seen.Add(property.Name)) return false;
        return seen.Count == expected.Count && expected.All(seen.Contains);
    }

    private static bool IsString(JsonElement value, out string text)
    {
        text = string.Empty;
        if (value.ValueKind != JsonValueKind.String) return false;
        text = value.GetString() ?? string.Empty;
        return true;
    }

    private static bool IsCanonicalDecimalString(JsonElement value)
    {
        if (!IsString(value, out var text)) return false;
        // ExactDecimalText.Parse's full contract: ArgumentNullException (null text — unreachable
        // here because a JSON String token never yields null), ArgumentException (empty or
        // all-whitespace text) and FormatException (any non-canonical text). Every failure of
        // that contract is a B16 rejection, never an escaping exception.
        try { return string.Equals(ExactDecimalText.Format(ExactDecimalText.Parse(text)), text, StringComparison.Ordinal); }
        catch (Exception ex) when (ex is FormatException or ArgumentException) { return false; }
    }

    private static bool IsCanonicalJson(string json, string expected)
    {
        try { return string.Equals(FieldManifestCanonicalizer.Canonicalize(json), expected, StringComparison.Ordinal); }
        catch (Exception ex) when (ex is CoreDomainDataException or ArgumentException) { return false; }
    }

    private static bool IsLowerHex(string value)
    {
        foreach (var c in value)
            if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) return false;
        return true;
    }

    private static SpatialReferenceAdmissionResult Reject(string check, string detail) =>
        SpatialReferenceAdmissionResult.Reject(check, detail);
}
