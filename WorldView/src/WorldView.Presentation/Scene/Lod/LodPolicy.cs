using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace WorldView.Presentation.Scene.Lod;

/// <summary>Four conceptual V1 LOD levels (contract §7). Building interiors are never a level.</summary>
public enum LodLevel
{
    World = 0,
    Region = 1,
    Settlement = 2,
    LocalDetail = 3,
}

/// <summary>Ordered boundary between two adjacent LOD levels with a hysteresis band.</summary>
public sealed record LodLevelBoundary
{
    public LodLevel Lower { get; }
    public LodLevel Upper { get; }
    /// <summary>Upper level is entered when viewScale reaches this value.</summary>
    public double EnterUpperScale { get; }
    /// <summary>Upper level is left when viewScale is strictly below this value.</summary>
    public double ExitUpperScale { get; }

    public LodLevelBoundary(LodLevel lower, LodLevel upper, double enterUpperScale, double exitUpperScale)
    {
        if ((int)upper != (int)lower + 1)
            throw new ArgumentException("A LOD boundary must connect adjacent levels.", nameof(upper));
        if (!double.IsFinite(enterUpperScale) || enterUpperScale <= 0
            || !double.IsFinite(exitUpperScale) || exitUpperScale <= 0)
            throw new ArgumentOutOfRangeException(nameof(enterUpperScale), "LOD thresholds must be finite and positive.");
        if (exitUpperScale > enterUpperScale)
            throw new ArgumentException("Exit threshold must not exceed enter threshold (hysteresis band).");
        Lower = lower;
        Upper = upper;
        EnterUpperScale = enterUpperScale;
        ExitUpperScale = exitUpperScale;
    }
}

/// <summary>
/// Versioned deterministic LOD policy. Numeric thresholds are always injected by configuration
/// or tests; <see cref="FullDetailIdentity"/> is the transitional app policy that preserves the
/// current all-content full-detail rendering until benchmark calibration.
/// </summary>
public sealed class LodPolicy
{
    private readonly ImmutableArray<LodLevelBoundary> _boundaries;

    public string PolicyVersion { get; }
    public string RepresentationVersion { get; }
    public IReadOnlyList<LodLevelBoundary> Boundaries => _boundaries;
    public bool IsFullDetailIdentity => _boundaries.Length == 0;

    public LodPolicy(
        string policyVersion,
        string representationVersion,
        IEnumerable<LodLevelBoundary>? boundaries = null)
    {
        if (string.IsNullOrWhiteSpace(policyVersion))
            throw new ArgumentException("LodPolicyVersion must be non-empty.", nameof(policyVersion));
        if (string.IsNullOrWhiteSpace(representationVersion))
            throw new ArgumentException("RepresentationVersion must be non-empty.", nameof(representationVersion));

        var owned = (boundaries ?? Array.Empty<LodLevelBoundary>()).ToImmutableArray();
        foreach (var boundary in owned)
        {
            if (boundary is null)
                throw new ArgumentException("Boundary list cannot contain null.", nameof(boundaries));
        }

        if (owned.Length != 0)
        {
            if (owned.Length != 3)
                throw new ArgumentException("A calibrated V1 LOD policy requires exactly three adjacent boundaries.", nameof(boundaries));
            for (var index = 0; index < owned.Length; index++)
            {
                var boundary = owned[index];
                if (boundary.Lower != (LodLevel)index || boundary.Upper != (LodLevel)(index + 1))
                    throw new ArgumentException("LOD boundaries must be contiguous World→Region→Settlement→LocalDetail.", nameof(boundaries));
                if (index > 0 && boundary.EnterUpperScale < owned[index - 1].EnterUpperScale)
                    throw new ArgumentException("LOD enter thresholds must be non-decreasing.", nameof(boundaries));
                if (index > 0 && boundary.ExitUpperScale < owned[index - 1].ExitUpperScale)
                    throw new ArgumentException("LOD exit thresholds must be non-decreasing.", nameof(boundaries));
            }
        }

        PolicyVersion = policyVersion;
        RepresentationVersion = representationVersion;
        _boundaries = owned;
    }

    public static LodPolicy FullDetailIdentity(
        string policyVersion = "pra05-lod-policy-identity-v1",
        string representationVersion = "pra05-representation-identity-v1")
        => new(policyVersion, representationVersion);
}

/// <summary>Previous LOD presentation state for one viewport (never persisted as map truth).</summary>
public sealed record LodScaleState(LodLevel Level, string PolicyVersion);

public enum LodSelectionReason
{
    InitialSelection,
    PolicyReset,
    HysteresisHold,
    Transitioned,
}

public sealed record LodSelection(
    LodLevel Level,
    string PolicyVersion,
    string RepresentationVersion,
    LodScaleState State,
    LodSelectionReason Reason,
    LodLevel? PreviousLevel);

/// <summary>
/// Pure deterministic LOD selector (contract §7). Inputs are presentation context scale and
/// previous viewport presentation state; DPI/RenderScaling is never an input.
/// </summary>
public static class LodSelector
{
    public static LodSelection Select(double viewScale, LodScaleState? previous, LodPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);
        if (!double.IsFinite(viewScale) || viewScale <= 0)
            throw new ArgumentOutOfRangeException(nameof(viewScale), "viewScale must be finite and positive.");

        if (policy.IsFullDetailIdentity)
        {
            var state = new LodScaleState(LodLevel.LocalDetail, policy.PolicyVersion);
            var reason = previous is null
                ? LodSelectionReason.InitialSelection
                : (string.Equals(previous.PolicyVersion, policy.PolicyVersion, StringComparison.Ordinal)
                    ? LodSelectionReason.HysteresisHold
                    : LodSelectionReason.PolicyReset);
            return new LodSelection(
                LodLevel.LocalDetail,
                policy.PolicyVersion,
                policy.RepresentationVersion,
                state,
                reason,
                previous?.Level);
        }

        if (previous is null)
        {
            var initial = SelectInitial(viewScale, policy);
            return new LodSelection(initial, policy.PolicyVersion, policy.RepresentationVersion,
                new LodScaleState(initial, policy.PolicyVersion), LodSelectionReason.InitialSelection, null);
        }

        if (!string.Equals(previous.PolicyVersion, policy.PolicyVersion, StringComparison.Ordinal))
        {
            var resetLevel = SelectInitial(viewScale, policy);
            return new LodSelection(resetLevel, policy.PolicyVersion, policy.RepresentationVersion,
                new LodScaleState(resetLevel, policy.PolicyVersion), LodSelectionReason.PolicyReset, previous.Level);
        }

        if (previous.Level is < LodLevel.World or > LodLevel.LocalDetail)
            throw new ArgumentOutOfRangeException(nameof(previous), "Previous LOD level is not a V1 level.");

        var level = previous.Level;

        // Move upward while the enter threshold is reached (direct multi-level jumps allowed).
        while ((int)level < 3)
        {
            var boundary = policy.Boundaries[(int)level];
            if (viewScale >= boundary.EnterUpperScale)
                level = (LodLevel)((int)level + 1);
            else
                break;
        }

        // Move downward while the scale is strictly below the exit threshold.
        while ((int)level > 0)
        {
            var boundary = policy.Boundaries[(int)level - 1];
            if (viewScale < boundary.ExitUpperScale)
                level = (LodLevel)((int)level - 1);
            else
                break;
        }

        var changed = level != previous.Level;
        return new LodSelection(
            level,
            policy.PolicyVersion,
            policy.RepresentationVersion,
            new LodScaleState(level, policy.PolicyVersion),
            changed ? LodSelectionReason.Transitioned : LodSelectionReason.HysteresisHold,
            previous.Level);
    }

    private static LodLevel SelectInitial(double viewScale, LodPolicy policy)
    {
        var level = LodLevel.World;
        while ((int)level < 3)
        {
            var boundary = policy.Boundaries[(int)level];
            if (viewScale >= boundary.EnterUpperScale)
                level = (LodLevel)((int)level + 1);
            else
                break;
        }
        return level;
    }
}