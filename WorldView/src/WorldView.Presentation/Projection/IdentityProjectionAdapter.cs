using System;
using System.Globalization;
using WorldView.Application.Abstractions;
using WorldView.Domain.Maps;
using WorldView.Presentation.Scene;

namespace WorldView.Presentation.Projection;

/// <summary>Validity of one identity projection operation.</summary>
internal enum IdentityProjectionValidity
{
    Valid,
    Rejected,
}

/// <summary>
/// Result of an identity projection operation. Units are always the authoritative
/// Spatial Reference coordinate unit; failure is deterministic and carries no coordinate.
/// </summary>
internal readonly record struct IdentityProjectionResult(
    IdentityProjectionValidity Validity,
    ScenePoint? MapCoordinate,
    DomainCoordinate? DomainCoordinate,
    string Unit,
    string? Failure)
{
    internal bool IsValid => Validity == IdentityProjectionValidity.Valid;
}

/// <summary>
/// The sole PRA-03 G1 Domain↔Map projection adapter for the currently admitted local frame.
/// The source snapshot is produced by Application only after the Domain dual-branch admission
/// predicate has accepted the definition resolved from the authoritative Map binding.
/// This adapter does not create ProjectionDefinition.Configured and does not implement camera math.
/// </summary>
internal static class IdentityProjectionAdapter
{
    internal static IdentityProjectionResult Forward(
        MapSceneProjectionSourceSnapshot source,
        DomainCoordinate coordinate)
    {
        var failure = ValidateSource(source, coordinate.SpatialReferenceId);
        if (failure is not null)
            return Rejected(source, failure);

        // Decimal is within binary64's finite exponent range. Parsing the canonical exact-decimal
        // spelling is deterministic, invariant and performs the one intentional precision boundary.
        var x = double.Parse(ExactDecimalText.Format(coordinate.X), NumberStyles.Float, CultureInfo.InvariantCulture);
        var y = double.Parse(ExactDecimalText.Format(coordinate.Y), NumberStyles.Float, CultureInfo.InvariantCulture);
        if (!double.IsFinite(x) || !double.IsFinite(y))
            return Rejected(source, "Domain coordinate is outside the finite binary64 Map coordinate range.");

        return new IdentityProjectionResult(
            IdentityProjectionValidity.Valid,
            new ScenePoint(x, y),
            null,
            source.SpatialReference.CoordinateUnit,
            null);
    }

    internal static IdentityProjectionResult Inverse(
        MapSceneProjectionSourceSnapshot source,
        ScenePoint coordinate)
    {
        var failure = ValidateSource(source, source?.SpatialReferenceIdentity.SpatialReferenceId);
        if (failure is not null)
            return Rejected(source, failure);
        if (!double.IsFinite(coordinate.X) || !double.IsFinite(coordinate.Y))
            return Rejected(source, "Map coordinate must contain finite binary64 values.");

        if (!decimal.TryParse(coordinate.X.ToString("R", CultureInfo.InvariantCulture),
                NumberStyles.Float, CultureInfo.InvariantCulture, out var x)
            || !decimal.TryParse(coordinate.Y.ToString("R", CultureInfo.InvariantCulture),
                NumberStyles.Float, CultureInfo.InvariantCulture, out var y))
            return Rejected(source, "Map coordinate cannot be represented by the Domain Decimal coordinate contract.");

        return new IdentityProjectionResult(
            IdentityProjectionValidity.Valid,
            null,
            new DomainCoordinate(x, y, source.SpatialReferenceIdentity.SpatialReferenceId),
            source.SpatialReference.CoordinateUnit,
            null);
    }

    private static string? ValidateSource(MapSceneProjectionSourceSnapshot? source, string? coordinateSpatialReferenceId)
    {
        if (source is null)
            return "Authoritative Map scene source is required.";
        if (source.ProjectId == Guid.Empty || source.MapId == Guid.Empty
            || source.MapInitialStateIdentity.ProjectId != source.ProjectId
            || source.MapInitialStateIdentity.MapId != source.MapId
            || source.MapInitialStateIdentity.RevisionId == Guid.Empty
            || !Guid.TryParseExact(source.MapSpaceId, "D", out var mapSpaceId)
            || mapSpaceId == Guid.Empty
            || !string.Equals(mapSpaceId.ToString("D"), source.MapSpaceId, StringComparison.Ordinal))
            return "Authoritative Map/Project/Initial State/MapSpace identity is invalid.";

        var identity = source.SpatialReferenceIdentity;
        var spatial = source.SpatialReference;
        if (identity is null || spatial is null
            || identity.ProjectId != source.ProjectId
            || spatial.ProjectId != source.ProjectId
            || string.IsNullOrWhiteSpace(identity.SpatialReferenceId)
            || !string.Equals(identity.SpatialReferenceId, spatial.SpatialReferenceId, StringComparison.Ordinal)
            || identity.DefinitionVersion != spatial.DefinitionVersion
            || string.IsNullOrWhiteSpace(identity.DefinitionFingerprint)
            || !string.Equals(identity.DefinitionFingerprint, spatial.DefinitionFingerprint, StringComparison.Ordinal))
            return "Spatial Reference identity does not match its authoritative source definition.";

        if (!string.Equals(spatial.Kind, "LocalCartesian", StringComparison.Ordinal)
            || !string.Equals(spatial.AxisOrder, "XY", StringComparison.Ordinal)
            || !string.Equals(spatial.CoordinateUnit, "world-unit", StringComparison.Ordinal)
            || spatial.Dimension != 2
            || !string.Equals(spatial.WrapBehavior, "None", StringComparison.Ordinal)
            || spatial.VerticalReferenceId is not null)
            return "Identity projection only admits the validated LocalCartesian / XY / world-unit / 2D / no-wrap frame.";

        if (!string.Equals(coordinateSpatialReferenceId, identity.SpatialReferenceId, StringComparison.Ordinal))
            return "Domain coordinate Spatial Reference does not match the authoritative Map binding.";

        if (source.AdmissionBranch == SpatialReferenceAdmissionBranch.BranchA)
        {
            var expectedId = $"local-cartesian-2d-world-unit-{source.MapId:N}";
            if (spatial.DefinitionVersion != 1 || spatial.PrecisionProfile is not null
                || !string.Equals(identity.SpatialReferenceId, expectedId, StringComparison.Ordinal))
                return "Branch A admission evidence is inconsistent with a bare canonical default.";
        }
        else if (source.AdmissionBranch == SpatialReferenceAdmissionBranch.BranchB)
        {
            var prefix = $"adopted-profile-{source.MapId:N}-v{spatial.DefinitionVersion}-";
            var digest = identity.SpatialReferenceId.StartsWith(prefix, StringComparison.Ordinal)
                ? identity.SpatialReferenceId[prefix.Length..]
                : string.Empty;
            if (spatial.DefinitionVersion < 2 || spatial.PrecisionProfile is not { } branchBProfile
                || branchBProfile.Version != spatial.DefinitionVersion
                || !string.Equals(branchBProfile.ProfileId,
                    $"profile-{source.MapId:N}-v{spatial.DefinitionVersion}", StringComparison.Ordinal)
                || digest.Length != 16 || !IsLowerHex(digest))
                return "Branch B admission evidence is inconsistent with a Profile Adoption descendant.";
        }
        else
        {
            return "Unknown Spatial Reference admission branch; identity projection is rejected.";
        }

        if (spatial.PrecisionProfile is { } profile
            && (!string.Equals(profile.AxisOrder, "XY", StringComparison.Ordinal)
                || !string.Equals(profile.CoordinateUnit, "world-unit", StringComparison.Ordinal)))
            return "Precision Profile coordinate frame does not match the admitted identity projection.";

        return null;
    }

    private static bool IsLowerHex(string value)
    {
        foreach (var character in value)
            if (!((character >= '0' && character <= '9') || (character >= 'a' && character <= 'f')))
                return false;
        return true;
    }

    private static IdentityProjectionResult Rejected(MapSceneProjectionSourceSnapshot? source, string failure)
        => new(IdentityProjectionValidity.Rejected, null, null,
            source?.SpatialReference?.CoordinateUnit ?? string.Empty, failure);
}
