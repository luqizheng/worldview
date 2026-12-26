using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Text;

namespace WorldView.Presentation.Text;

/// <summary>V1 label style/layout policy constants (versioned so cache keys change with policy).</summary>
public static class MapLabelPolicy
{
    public const string StyleVersion = "pra04-label-style-neutral/v1";
    public const string LayoutAlgorithmVersion = "pra04-label-layout-v1";
    public const string AnchorPolicyVersion = "pra04-label-anchor-v1";

    /// <summary>Screen-space label font size in Avalonia logical pixels (independent of map zoom).</summary>
    public const double FontSizeLogicalPx = 13.0;

    /// <summary>Gap between the anchor point and the label box in logical pixels.</summary>
    public const double AnchorGapLogicalPx = 4.0;

    /// <summary>Padding added on every side of the shaped run extents for collision bounds.</summary>
    public const double PaddingLogicalPx = 2.0;

    /// <summary>Minimum distance between an accepted label box and the viewport edge.</summary>
    public const double EdgeMarginLogicalPx = 0.0;

    /// <summary>Default visibility tier: lower value = higher priority.</summary>
    public const int DefaultPriorityClass = 1;

    /// <summary>V1 placement alternatives, tried in this deterministic order after the first fit.</summary>
    public static readonly ImmutableArray<LabelPlacement> PlacementAlternatives = ImmutableArray.Create(
        LabelPlacement.Top,
        LabelPlacement.Right,
        LabelPlacement.Bottom,
        LabelPlacement.Left);
}

/// <summary>Anchor-relative placement alternatives (horizontal text only).</summary>
public enum LabelPlacement
{
    Top = 0,
    Right = 1,
    Bottom = 2,
    Left = 3,
}

/// <summary>
/// Stable label source entry: one eligible member's stable Object identity and exact selected
/// canonical text. The ordered set of these entries defines the LabelSourceFingerprint.
/// </summary>
public sealed record LabelSourceEntry
{
    public LabelSourceEntry(Guid sourceId, string text)
    {
        if (sourceId == Guid.Empty) throw new ArgumentException("Label source identity must be non-empty.", nameof(sourceId));
        LabelTextRules.ValidateExactText(text);
        SourceId = sourceId;
        Text = text;
    }

    public Guid SourceId { get; }
    public string Text { get; }
}

/// <summary>One label candidate: exact source text plus its map-space anchor and ordering keys.</summary>
public sealed record LabelCandidate
{
    public LabelCandidate(
        Guid sourceId,
        string text,
        double anchorX,
        double anchorY,
        int priorityClass = MapLabelPolicy.DefaultPriorityClass,
        int sourcePriority = 0,
        int scaleSuitability = 0)
    {
        if (sourceId == Guid.Empty) throw new ArgumentException("Label source identity must be non-empty.", nameof(sourceId));
        LabelTextRules.ValidateExactText(text);
        ShapingCanonical.RequireFinite(anchorX, nameof(anchorX));
        ShapingCanonical.RequireFinite(anchorY, nameof(anchorY));
        if (priorityClass < 0) throw new ArgumentOutOfRangeException(nameof(priorityClass));
        if (sourcePriority < 0) throw new ArgumentOutOfRangeException(nameof(sourcePriority));

        SourceId = sourceId;
        Text = text;
        AnchorX = anchorX;
        AnchorY = anchorY;
        PriorityClass = priorityClass;
        SourcePriority = sourcePriority;
        ScaleSuitability = scaleSuitability;
    }

    public Guid SourceId { get; }
    public string Text { get; }
    public double AnchorX { get; }
    public double AnchorY { get; }
    public int PriorityClass { get; }
    public int SourcePriority { get; }
    public int ScaleSuitability { get; }

    /// <summary>Canonical stable label identity used as the final ordering tie-break.</summary>
    public string StableIdentity => SourceId.ToString("D");
}

/// <summary>Per-snapshot counts of label-source outcomes (diagnostics only; never part of identity).</summary>
public readonly record struct MapLabelSourceDiagnostics(
    int MemberCount,
    int AvailableSourceCount,
    int DefinitionMissingCount,
    int CanonicalNameAbsentOrBlankCount,
    int InvalidTextCount,
    int NoAnchorCount);

/// <summary>
/// Immutable label content of one scene snapshot: every eligible source entry, the anchor-bearing
/// candidates, and the deterministic LabelSourceFingerprint (PRA-04 §3.1). Distinct from SCID/2
/// and from the geometry SceneContentFingerprint.
/// </summary>
public sealed class MapLabelContent
{
    public const string ContentIdentityVersion = "pra04.label-source.v1";
    public const string LayoutInputsVersion = "pra04.layout-inputs.v1";

    private readonly ImmutableArray<LabelSourceEntry> _sources;
    private readonly ImmutableArray<LabelCandidate> _candidates;

    public MapLabelContent(
        IEnumerable<LabelSourceEntry> sources,
        IEnumerable<LabelCandidate> candidates,
        MapLabelSourceDiagnostics diagnostics)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(candidates);

        var orderedSources = sources
            .OrderBy(static s => s.SourceId.ToString("D"), StringComparer.Ordinal)
            .ToImmutableArray();
        if (orderedSources.Any(static s => s is null))
            throw new ArgumentException("Label sources cannot contain null.", nameof(sources));
        for (var i = 1; i < orderedSources.Length; i++)
        {
            if (orderedSources[i - 1].SourceId == orderedSources[i].SourceId)
                throw new ArgumentException(
                    $"Duplicate label source identity {orderedSources[i].SourceId:D}.", nameof(sources));
        }

        var orderedCandidates = candidates
            .OrderBy(static c => c.SourceId.ToString("D"), StringComparer.Ordinal)
            .ToImmutableArray();
        if (orderedCandidates.Any(static c => c is null))
            throw new ArgumentException("Label candidates cannot contain null.", nameof(candidates));
        var sourceById = orderedSources.ToDictionary(static s => s.SourceId);
        for (var i = 0; i < orderedCandidates.Length; i++)
        {
            var candidate = orderedCandidates[i];
            if (i > 0 && orderedCandidates[i - 1].SourceId == candidate.SourceId)
                throw new ArgumentException(
                    $"Duplicate label candidate for source identity {candidate.SourceId:D}.", nameof(candidates));
            if (!sourceById.TryGetValue(candidate.SourceId, out var entry)
                || !string.Equals(entry.Text, candidate.Text, StringComparison.Ordinal))
                throw new ArgumentException(
                    $"Label candidate {candidate.SourceId:D} does not match its label source entry.", nameof(candidates));
        }

        _sources = orderedSources;
        _candidates = orderedCandidates;
        Diagnostics = diagnostics;
        LabelSourceFingerprint = ComputeFingerprint(orderedSources);
        LayoutInputsFingerprint = ComputeLayoutInputsFingerprint(orderedCandidates);
    }

    public IReadOnlyList<LabelSourceEntry> Sources => _sources;
    public IReadOnlyList<LabelCandidate> Candidates => _candidates;
    public MapLabelSourceDiagnostics Diagnostics { get; }
    public string LabelSourceFingerprint { get; }

    /// <summary>
    /// Deterministic identity of every layout-relevant candidate input (identity, exact text,
    /// map-space anchor and ordering keys). Included in the viewport layout cache key so a
    /// geometry move without a label rename can never reuse a stale layout.
    /// </summary>
    public string LayoutInputsFingerprint { get; }

    public static MapLabelContent Empty => new(
        Array.Empty<LabelSourceEntry>(), Array.Empty<LabelCandidate>(),
        new MapLabelSourceDiagnostics(0, 0, 0, 0, 0, 0));

    /// <summary>
    /// Deterministic label-content identity computed directly from the Application source capture,
    /// before geometry projection or anchoring. Used to activate/validate a content request
    /// synchronously; must equal the projection payload's LabelSourceFingerprint.
    /// </summary>
    public static string ComputeSourceFingerprint(WorldView.Application.Abstractions.MapSceneProjectionSourceSnapshot source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var entries = new List<LabelSourceEntry>();
        foreach (var member in source.Members)
        {
            if (member.LabelStatus != WorldView.Application.Abstractions.MapSceneLabelSourceStatus.Available)
                continue;
            entries.Add(new LabelSourceEntry(
                member.ObjectIdentityId,
                member.CanonicalName ?? throw new InvalidOperationException(
                    $"Member {member.ObjectIdentityId:D} reports an available label source without exact text.")));
        }

        entries.Sort(static (a, b) => string.CompareOrdinal(a.SourceId.ToString("D"), b.SourceId.ToString("D")));
        return ComputeFingerprint(entries);
    }

    /// <summary>
    /// Deterministic identity over stable Object identity + exact canonical text + policy version,
    /// ordered by stable identity. Never derived from geometry or presentation context.
    /// </summary>
    public static string ComputeFingerprint(IEnumerable<LabelSourceEntry> orderedSources)
    {
        ArgumentNullException.ThrowIfNull(orderedSources);
        var canonical = new List<LabelSourceEntry>();
        var seen = new HashSet<Guid>();
        foreach (var entry in orderedSources)
        {
            if (entry is null)
                throw new ArgumentException("Label sources cannot contain null entries.", nameof(orderedSources));
            if (!seen.Add(entry.SourceId))
                throw new ArgumentException("Label sources must have unique stable identities.", nameof(orderedSources));
            canonical.Add(entry);
        }

        canonical.Sort(static (left, right) => left.SourceId.CompareTo(right.SourceId));
        var builder = new StringBuilder(256);
        builder.Append(ContentIdentityVersion).Append('\n');
        foreach (var entry in canonical)
        {
            builder.Append(entry.SourceId.ToString("D")).Append('\u001f')
                .Append(entry.Text.Length.ToString(CultureInfo.InvariantCulture)).Append('\u001f')
                .Append(entry.Text).Append('\n');
        }

        return ShapingCanonical.Sha256Hex(builder.ToString());
    }

    /// <summary>
    /// Deterministic fingerprint of the layout inputs (candidates sorted by stable identity).
    /// Captures anchors and ordering keys, which the label-source fingerprint deliberately omits.
    /// </summary>
    public static string ComputeLayoutInputsFingerprint(IEnumerable<LabelCandidate> candidates)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        var ordered = new List<LabelCandidate>();
        foreach (var candidate in candidates)
        {
            if (candidate is null)
                throw new ArgumentException("Label candidates cannot contain null entries.", nameof(candidates));
            ordered.Add(candidate);
        }

        ordered.Sort(static (left, right) => string.CompareOrdinal(
            left.SourceId.ToString("D"), right.SourceId.ToString("D")));
        var builder = new StringBuilder(256);
        builder.Append(LayoutInputsVersion).Append('\n').Append(MapLabelPolicy.AnchorPolicyVersion).Append('\n');
        foreach (var candidate in ordered)
        {
            builder.Append(candidate.SourceId.ToString("D")).Append('\u001f')
                .Append(candidate.Text.Length.ToString(CultureInfo.InvariantCulture)).Append('\u001f')
                .Append(candidate.Text).Append('\u001f')
                .Append(ShapingCanonical.D(candidate.AnchorX)).Append('\u001f')
                .Append(ShapingCanonical.D(candidate.AnchorY)).Append('\u001f')
                .Append(candidate.PriorityClass.ToString(CultureInfo.InvariantCulture)).Append('\u001f')
                .Append(candidate.SourcePriority.ToString(CultureInfo.InvariantCulture)).Append('\u001f')
                .Append(candidate.ScaleSuitability.ToString(CultureInfo.InvariantCulture)).Append('\n');
        }

        return ShapingCanonical.Sha256Hex(builder.ToString());
    }
}

/// <summary>Source-boundary text validation shared by label candidates and shaped results.</summary>
public static class LabelTextRules
{
    public static void ValidateExactText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new ArgumentException("Label text must be non-blank exact source text.", nameof(text));
        if (ContainsUnpairedSurrogate(text!))
            throw new ArgumentException("Label text contains an unpaired UTF-16 surrogate.", nameof(text));
    }

    public static bool ContainsUnpairedSurrogate(string text)
    {
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (char.IsHighSurrogate(c))
            {
                if (i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                {
                    i++;
                    continue;
                }

                return true;
            }

            if (char.IsLowSurrogate(c))
                return true;
        }

        return false;
    }
}