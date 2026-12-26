using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace WorldView.Presentation.Text;

/// <summary>Resolved horizontal text direction, derived from the resolved bidi level.</summary>
public enum TextDirection
{
    LeftToRight,
    RightToLeft,
}

/// <summary>Closed, backend-neutral typeface weight classes used by the pinned V1 font set.</summary>
public enum TypefaceWeight
{
    Regular = 400,
    Medium = 500,
    SemiBold = 600,
    Bold = 700,
}

/// <summary>Closed, backend-neutral slant classes.</summary>
public enum TypefaceSlant
{
    Normal,
    Italic,
}

/// <summary>Closed, backend-neutral width classes (V1 admits only Normal).</summary>
public enum TypefaceWidth
{
    Normal,
}

/// <summary>Half-open UTF-16 code-unit source range [Start, Start + Length) in the exact label string.</summary>
public readonly record struct TextSourceRange
{
    public TextSourceRange(int start, int length)
    {
        if (start < 0) throw new ArgumentOutOfRangeException(nameof(start));
        if (length < 0) throw new ArgumentOutOfRangeException(nameof(length));
        if (start > int.MaxValue - length) throw new ArgumentOutOfRangeException(nameof(length));
        Start = start;
        Length = length;
    }

    public int Start { get; }
    public int Length { get; }
    public int End => Start + Length;
}

/// <summary>
/// Value-only typeface identity (PRA-04 P2 §3.1). Paths, Avalonia/Skia types, streams and platform
/// typeface handles are deliberately absent. Equality includes the exact font byte hash and the
/// deterministic resolver key; display names alone are never sufficient.
/// </summary>
public sealed record TypefaceIdentity
{
    public TypefaceIdentity(
        string familyName,
        string typographicFamilyName,
        TypefaceWeight weight,
        TypefaceSlant slant,
        TypefaceWidth width,
        string contentSha256,
        string fontVersion,
        string resolverKey)
    {
        if (string.IsNullOrWhiteSpace(familyName)) throw new ArgumentException("FamilyName must be non-blank.", nameof(familyName));
        if (typographicFamilyName is null) throw new ArgumentNullException(nameof(typographicFamilyName));
        if (!Enum.IsDefined(weight)) throw new ArgumentOutOfRangeException(nameof(weight));
        if (!Enum.IsDefined(slant)) throw new ArgumentOutOfRangeException(nameof(slant));
        if (!Enum.IsDefined(width)) throw new ArgumentOutOfRangeException(nameof(width));
        if (!ShapingCanonical.IsLowerSha256(contentSha256))
            throw new ArgumentException("Typeface content SHA-256 must be 64 lowercase hex characters.", nameof(contentSha256));
        if (fontVersion is null) throw new ArgumentNullException(nameof(fontVersion));
        if (string.IsNullOrWhiteSpace(resolverKey)) throw new ArgumentException("ResolverKey must be non-blank.", nameof(resolverKey));

        FamilyName = familyName;
        TypographicFamilyName = typographicFamilyName;
        Weight = weight;
        Slant = slant;
        Width = width;
        ContentSha256 = contentSha256;
        FontVersion = fontVersion;
        ResolverKey = resolverKey;
    }

    public string FamilyName { get; }
    public string TypographicFamilyName { get; }
    public TypefaceWeight Weight { get; }
    public TypefaceSlant Slant { get; }
    public TypefaceWidth Width { get; }
    public string ContentSha256 { get; }
    public string FontVersion { get; }
    public string ResolverKey { get; }
}

/// <summary>
/// One shaped glyph (PRA-04 P2 §3.2 / §13.4). Horizontal-only advance model: AdvanceX, OffsetX and
/// OffsetY are finite font-space binary64 values copied from the shaping result. Glyph order is the
/// shaping engine's output order and must never be sorted by cluster or code point.
/// </summary>
public readonly record struct ShapedGlyph
{
    private ShapedGlyph(ushort glyphId, int sourceCluster, double advanceX, double offsetX, double offsetY)
    {
        GlyphId = glyphId;
        SourceCluster = sourceCluster;
        AdvanceX = advanceX;
        OffsetX = offsetX;
        OffsetY = offsetY;
    }

    public static ShapedGlyph Create(ushort glyphId, int sourceCluster, double advanceX, double offsetX, double offsetY)
    {
        if (sourceCluster < 0) throw new ArgumentOutOfRangeException(nameof(sourceCluster));
        if (!double.IsFinite(advanceX) || !double.IsFinite(offsetX) || !double.IsFinite(offsetY))
            throw new ArgumentException("Glyph metrics must be finite binary64 values.");
        return new ShapedGlyph(glyphId, sourceCluster, advanceX, offsetX, offsetY);
    }

    public ushort GlyphId { get; }
    /// <summary>Run-relative UTF-16 code-unit offset (Avalonia12_1_6RunRelativeUtf16CodeUnitOffset).</summary>
    public int SourceCluster { get; }
    public double AdvanceX { get; }
    public double OffsetX { get; }
    public double OffsetY { get; }
}

/// <summary>
/// Explicit metrics copied from the public Avalonia 12.1.6 GlyphRun / GlyphRunMetrics surface
/// (PRA-04 P2 §13.4). Values are in Avalonia text-layout logical units at the run's exact
/// FontRenderingEmSize; they are never em-normalized units or device pixels.
/// </summary>
public sealed record ShapedRunMetrics
{
    public ShapedRunMetrics(
        double baselineOriginX,
        double baselineOriginY,
        double boundsX,
        double boundsY,
        double boundsWidth,
        double boundsHeight,
        double inkBoundsX,
        double inkBoundsY,
        double inkBoundsWidth,
        double inkBoundsHeight,
        double metricsBaseline,
        double metricsWidth,
        double metricsWidthIncludingTrailingWhitespace,
        double metricsHeight,
        int trailingWhitespaceLength,
        int newLineLength,
        int firstCluster,
        int lastCluster)
    {
        ShapingCanonical.RequireFinite(baselineOriginX, nameof(baselineOriginX));
        ShapingCanonical.RequireFinite(baselineOriginY, nameof(baselineOriginY));
        ShapingCanonical.RequireFinite(boundsX, nameof(boundsX));
        ShapingCanonical.RequireFinite(boundsY, nameof(boundsY));
        ShapingCanonical.RequireFinite(boundsWidth, nameof(boundsWidth));
        ShapingCanonical.RequireFinite(boundsHeight, nameof(boundsHeight));
        ShapingCanonical.RequireFinite(inkBoundsX, nameof(inkBoundsX));
        ShapingCanonical.RequireFinite(inkBoundsY, nameof(inkBoundsY));
        ShapingCanonical.RequireFinite(inkBoundsWidth, nameof(inkBoundsWidth));
        ShapingCanonical.RequireFinite(inkBoundsHeight, nameof(inkBoundsHeight));
        ShapingCanonical.RequireFinite(metricsBaseline, nameof(metricsBaseline));
        ShapingCanonical.RequireFinite(metricsWidth, nameof(metricsWidth));
        ShapingCanonical.RequireFinite(metricsWidthIncludingTrailingWhitespace, nameof(metricsWidthIncludingTrailingWhitespace));
        ShapingCanonical.RequireFinite(metricsHeight, nameof(metricsHeight));
        if (boundsWidth < 0 || boundsHeight < 0 || inkBoundsWidth < 0 || inkBoundsHeight < 0)
            throw new ArgumentException("Run bounds widths/heights cannot be negative.");
        if (trailingWhitespaceLength < 0) throw new ArgumentOutOfRangeException(nameof(trailingWhitespaceLength));
        if (newLineLength < 0) throw new ArgumentOutOfRangeException(nameof(newLineLength));
        if (firstCluster < 0) throw new ArgumentOutOfRangeException(nameof(firstCluster));
        if (lastCluster < 0) throw new ArgumentOutOfRangeException(nameof(lastCluster));

        BaselineOriginX = baselineOriginX;
        BaselineOriginY = baselineOriginY;
        BoundsX = boundsX;
        BoundsY = boundsY;
        BoundsWidth = boundsWidth;
        BoundsHeight = boundsHeight;
        InkBoundsX = inkBoundsX;
        InkBoundsY = inkBoundsY;
        InkBoundsWidth = inkBoundsWidth;
        InkBoundsHeight = inkBoundsHeight;
        MetricsBaseline = metricsBaseline;
        MetricsWidth = metricsWidth;
        MetricsWidthIncludingTrailingWhitespace = metricsWidthIncludingTrailingWhitespace;
        MetricsHeight = metricsHeight;
        TrailingWhitespaceLength = trailingWhitespaceLength;
        NewLineLength = newLineLength;
        FirstCluster = firstCluster;
        LastCluster = lastCluster;
    }

    public double BaselineOriginX { get; }
    public double BaselineOriginY { get; }
    public double BoundsX { get; }
    public double BoundsY { get; }
    public double BoundsWidth { get; }
    public double BoundsHeight { get; }
    public double InkBoundsX { get; }
    public double InkBoundsY { get; }
    public double InkBoundsWidth { get; }
    public double InkBoundsHeight { get; }
    public double MetricsBaseline { get; }
    public double MetricsWidth { get; }
    public double MetricsWidthIncludingTrailingWhitespace { get; }
    public double MetricsHeight { get; }
    public int TrailingWhitespaceLength { get; }
    public int NewLineLength { get; }
    public int FirstCluster { get; }
    public int LastCluster { get; }
}

/// <summary>Immutable shaped run (PRA-04 P2 §3.3).</summary>
public sealed class ShapedRun
{
    public const string CoordinateSpace = "Avalonia 12.1.6 text-layout logical units at FontRenderingEmSize";
    public const string ClusterCoordinateSystem = "Avalonia12_1_6RunRelativeUtf16CodeUnitOffset";
    public const string ClusterCoordinateVersion = "Avalonia 12.1.6";
    public const string ShapingFeaturesIdentity = "default";
    public const string EngineIdentity = "Avalonia 12.1.6";

    private readonly ImmutableArray<ShapedGlyph> _glyphs;

    public ShapedRun(
        TextSourceRange sourceRange,
        string scriptCode,
        string languageTag,
        TextDirection direction,
        sbyte bidiLevel,
        TypefaceIdentity typeface,
        double fontRenderingEmSize,
        int visualOrderIndex,
        ShapedRunMetrics metrics,
        double layoutBaselineOriginX,
        double layoutBaselineOriginY,
        IEnumerable<ShapedGlyph> glyphs)
    {
        if (sourceRange.Length <= 0) throw new ArgumentException("Run source range must be non-empty.", nameof(sourceRange));
        if (!ShapingCanonical.IsIso15924(scriptCode)) throw new ArgumentException("ScriptCode must be a four-letter ISO 15924 code.", nameof(scriptCode));
        if (string.IsNullOrWhiteSpace(languageTag)) throw new ArgumentException("LanguageTag must be explicit (use 'und' when unknown).", nameof(languageTag));
        if (!Enum.IsDefined(direction)) throw new ArgumentOutOfRangeException(nameof(direction));
        if (bidiLevel < 0) throw new ArgumentOutOfRangeException(nameof(bidiLevel));
        if ((bidiLevel & 1) == 1 != (direction == TextDirection.RightToLeft))
            throw new ArgumentException("Direction must be derived from the resolved bidi level (odd level = RightToLeft).", nameof(direction));
        ArgumentNullException.ThrowIfNull(typeface);
        if (!double.IsFinite(fontRenderingEmSize) || fontRenderingEmSize <= 0)
            throw new ArgumentOutOfRangeException(nameof(fontRenderingEmSize));
        if (visualOrderIndex < 0) throw new ArgumentOutOfRangeException(nameof(visualOrderIndex));
        ArgumentNullException.ThrowIfNull(metrics);
        ShapingCanonical.RequireFinite(layoutBaselineOriginX, nameof(layoutBaselineOriginX));
        ShapingCanonical.RequireFinite(layoutBaselineOriginY, nameof(layoutBaselineOriginY));

        var copiedGlyphs = glyphs.ToImmutableArray();
        if (copiedGlyphs.Length == 0)
            throw new ArgumentException("A shaped run must contain at least one glyph.", nameof(glyphs));
        foreach (var glyph in copiedGlyphs)
        {
            if (glyph.SourceCluster < 0 || glyph.SourceCluster >= sourceRange.Length)
                throw new ArgumentException(
                    $"Glyph cluster {glyph.SourceCluster} is outside the run source range [{sourceRange.Start}, {sourceRange.End}).", nameof(glyphs));
        }

        SourceRange = sourceRange;
        ScriptCode = scriptCode;
        LanguageTag = languageTag;
        Direction = direction;
        BidiLevel = bidiLevel;
        Typeface = typeface;
        FontRenderingEmSize = fontRenderingEmSize;
        VisualOrderIndex = visualOrderIndex;
        Metrics = metrics;
        LayoutBaselineOriginX = layoutBaselineOriginX;
        LayoutBaselineOriginY = layoutBaselineOriginY;
        _glyphs = copiedGlyphs;
    }

    public TextSourceRange SourceRange { get; }
    public string ScriptCode { get; }
    public string LanguageTag { get; }
    public TextDirection Direction { get; }
    public sbyte BidiLevel { get; }
    public TypefaceIdentity Typeface { get; }
    public double FontRenderingEmSize { get; }
    /// <summary>Explicit visual-order index among the owning label's runs (logical order is array order).</summary>
    public int VisualOrderIndex { get; }
    public ShapedRunMetrics Metrics { get; }
    /// <summary>
    /// Run baseline origin inside the owning label's layout box (Avalonia text-layout logical units
    /// at FontRenderingEmSize): TextRunBounds.Rectangle origin + GlyphRun.BaselineOrigin. Run-local
    /// metrics (Metrics.BaselineOrigin, Bounds, InkBounds) remain exactly as emitted per run.
    /// </summary>
    public double LayoutBaselineOriginX { get; }
    public double LayoutBaselineOriginY { get; }
    /// <summary>Glyph order is the shaping engine's output order (never re-sorted by cluster).</summary>
    public IReadOnlyList<ShapedGlyph> Glyphs => _glyphs;
}

/// <summary>Aggregate conservative font-space extents of all runs in one shaped label.</summary>
public sealed record ShapedLabelExtents
{
    public ShapedLabelExtents(double boundsX, double boundsY, double boundsWidth, double boundsHeight,
        double inkBoundsX, double inkBoundsY, double inkBoundsWidth, double inkBoundsHeight, double baseline, double height)
    {
        ShapingCanonical.RequireFinite(boundsX, nameof(boundsX));
        ShapingCanonical.RequireFinite(boundsY, nameof(boundsY));
        if (!double.IsFinite(boundsWidth) || boundsWidth < 0) throw new ArgumentOutOfRangeException(nameof(boundsWidth));
        if (!double.IsFinite(boundsHeight) || boundsHeight < 0) throw new ArgumentOutOfRangeException(nameof(boundsHeight));
        ShapingCanonical.RequireFinite(inkBoundsX, nameof(inkBoundsX));
        ShapingCanonical.RequireFinite(inkBoundsY, nameof(inkBoundsY));
        if (!double.IsFinite(inkBoundsWidth) || inkBoundsWidth < 0) throw new ArgumentOutOfRangeException(nameof(inkBoundsWidth));
        if (!double.IsFinite(inkBoundsHeight) || inkBoundsHeight < 0) throw new ArgumentOutOfRangeException(nameof(inkBoundsHeight));
        ShapingCanonical.RequireFinite(baseline, nameof(baseline));
        ShapingCanonical.RequireFinite(height, nameof(height));

        BoundsX = boundsX; BoundsY = boundsY; BoundsWidth = boundsWidth; BoundsHeight = boundsHeight;
        InkBoundsX = inkBoundsX; InkBoundsY = inkBoundsY; InkBoundsWidth = inkBoundsWidth; InkBoundsHeight = inkBoundsHeight;
        Baseline = baseline; Height = height;
    }

    public double BoundsX { get; }
    public double BoundsY { get; }
    public double BoundsWidth { get; }
    public double BoundsHeight { get; }
    public double InkBoundsX { get; }
    public double InkBoundsY { get; }
    public double InkBoundsWidth { get; }
    public double InkBoundsHeight { get; }
    public double Baseline { get; }
    public double Height { get; }
}

/// <summary>
/// Immutable shaped label result (PRA-04 P2 §3.4). The exact source string stays with the owning
/// label candidate; this object retains only its length and source-content fingerprint.
/// </summary>
public sealed class ShapedLabel
{
    public const string ModelVersion = "pra04-shaping-model-v1";
    public const string CulturePolicyInvariant = "invariant";

    private readonly ImmutableArray<ShapedRun> _runs;

    public ShapedLabel(
        Guid labelSourceId,
        string sourceContentFingerprint,
        int sourceTextLength,
        TextDirection paragraphDirection,
        string culturePolicy,
        IEnumerable<ShapedRun> runs)
    {
        if (labelSourceId == Guid.Empty) throw new ArgumentException("Label source identity must be non-empty.", nameof(labelSourceId));
        if (!ShapingCanonical.IsLowerSha256(sourceContentFingerprint))
            throw new ArgumentException("Source content fingerprint must be 64 lowercase hex characters.", nameof(sourceContentFingerprint));
        if (sourceTextLength <= 0) throw new ArgumentOutOfRangeException(nameof(sourceTextLength));
        if (!Enum.IsDefined(paragraphDirection)) throw new ArgumentOutOfRangeException(nameof(paragraphDirection));
        if (!string.Equals(culturePolicy, CulturePolicyInvariant, StringComparison.Ordinal))
            throw new ArgumentException("V1 shaping requires the invariant culture policy.", nameof(culturePolicy));
        ArgumentNullException.ThrowIfNull(runs);

        var copiedRuns = runs.ToImmutableArray();
        if (copiedRuns.Length == 0)
            throw new ArgumentException("A shaped label requires at least one run.", nameof(runs));
        var covered = 0;
        var visualIndices = new HashSet<int>();
        for (var i = 0; i < copiedRuns.Length; i++)
        {
            var run = copiedRuns[i] ?? throw new ArgumentException("Runs cannot contain null.", nameof(runs));
            if (i > 0)
            {
                var previous = copiedRuns[i - 1];
                if (run.SourceRange.Start != previous.SourceRange.End)
                    throw new ArgumentException("Runs must cover adjacent source ranges in logical source order without gaps or overlaps.", nameof(runs));
            }
            else if (run.SourceRange.Start != 0)
            {
                throw new ArgumentException("The first run must start at source offset 0.", nameof(runs));
            }

            if (!visualIndices.Add(run.VisualOrderIndex))
                throw new ArgumentException("Visual order indices must be unique within a label.", nameof(runs));
            covered = checked(covered + run.SourceRange.Length);
        }

        if (covered != sourceTextLength)
            throw new ArgumentException("Run source ranges must account for every source code unit of the label.", nameof(runs));
        // V1: VisualOrderIndex is the 0..runCount-1 position in text-layout visual order (left to right).
        // In a RightToLeft paragraph the visual enumeration is the reverse of logical source order, so
        // visual indices in logical array order are a permutation, never assumed to equal the array index.
        for (var i = 0; i < copiedRuns.Length; i++)
        {
            var visualIndex = copiedRuns[i].VisualOrderIndex;
            if (visualIndex < 0 || visualIndex >= copiedRuns.Length)
                throw new ArgumentException("Visual order indices must lie in 0..runCount-1.", nameof(runs));
        }

        LabelSourceId = labelSourceId;
        SourceContentFingerprint = sourceContentFingerprint;
        SourceTextLength = sourceTextLength;
        ParagraphDirection = paragraphDirection;
        CulturePolicy = culturePolicy;
        _runs = copiedRuns;
        Extents = AggregateExtents(copiedRuns);
        ResultFingerprint = ComputeResultFingerprint(this);
    }

    public Guid LabelSourceId { get; }
    public string SourceContentFingerprint { get; }
    public int SourceTextLength { get; }
    public TextDirection ParagraphDirection { get; }
    public string CulturePolicy { get; }
    public IReadOnlyList<ShapedRun> Runs => _runs;
    public ShapedLabelExtents Extents { get; }
    /// <summary>Deterministic fingerprint encoding every shaping output value (no timestamps or hash codes).</summary>
    public string ResultFingerprint { get; }

    /// <summary>SHA-256 over a versioned canonical encoding of the exact source text.</summary>
    public static string ComputeSourceContentFingerprint(string exactSourceText)
    {
        ArgumentNullException.ThrowIfNull(exactSourceText);
        return ShapingCanonical.Sha256Hex("pra04.source-content.v1\n" + exactSourceText);
    }

    private static ShapedLabelExtents AggregateExtents(ImmutableArray<ShapedRun> runs)
    {
        var minX = double.PositiveInfinity;
        var minY = double.PositiveInfinity;
        var maxX = double.NegativeInfinity;
        var maxY = double.NegativeInfinity;
        var inkMinX = double.PositiveInfinity;
        var inkMinY = double.PositiveInfinity;
        var inkMaxX = double.NegativeInfinity;
        var inkMaxY = double.NegativeInfinity;
        var baseline = 0.0;
        var height = 0.0;
        for (var i = 0; i < runs.Length; i++)
        {
            var m = runs[i].Metrics;
            var ox = runs[i].LayoutBaselineOriginX;
            var oy = runs[i].LayoutBaselineOriginY;
            minX = Math.Min(minX, m.BoundsX + ox);
            minY = Math.Min(minY, m.BoundsY + oy);
            maxX = Math.Max(maxX, m.BoundsX + m.BoundsWidth + ox);
            maxY = Math.Max(maxY, m.BoundsY + m.BoundsHeight + oy);
            inkMinX = Math.Min(inkMinX, m.InkBoundsX + ox);
            inkMinY = Math.Min(inkMinY, m.InkBoundsY + oy);
            inkMaxX = Math.Max(inkMaxX, m.InkBoundsX + m.InkBoundsWidth + ox);
            inkMaxY = Math.Max(inkMaxY, m.InkBoundsY + m.InkBoundsHeight + oy);
            baseline = Math.Max(baseline, m.MetricsBaseline + oy);
            height = Math.Max(height, m.MetricsHeight);
        }

        return new ShapedLabelExtents(
            minX, minY, Math.Max(0, maxX - minX), Math.Max(0, maxY - minY),
            inkMinX, inkMinY, Math.Max(0, inkMaxX - inkMinX), Math.Max(0, inkMaxY - inkMinY),
            baseline, height);
    }

    private static string ComputeResultFingerprint(ShapedLabel label)
    {
        var builder = new StringBuilder(256);
        builder.Append("pra04.shaped-label.v1\n");
        builder.Append(label.LabelSourceId.ToString("D")).Append('\n');
        builder.Append(label.SourceContentFingerprint).Append('\n');
        builder.Append(label.SourceTextLength.ToString(CultureInfo.InvariantCulture)).Append('\n');
        builder.Append(label.ParagraphDirection == TextDirection.RightToLeft ? "rtl" : "ltr").Append('\n');
        builder.Append(label.CulturePolicy).Append('\n');
        builder.Append(label.Runs.Count.ToString(CultureInfo.InvariantCulture)).Append('\n');
        foreach (var run in label.Runs)
        {
            builder.Append(run.SourceRange.Start).Append(',').Append(run.SourceRange.Length).Append(';')
                .Append(run.ScriptCode).Append(';').Append(run.LanguageTag).Append(';')
                .Append(run.Direction == TextDirection.RightToLeft ? "rtl" : "ltr").Append(';')
                .Append(run.BidiLevel).Append(';').Append(run.VisualOrderIndex).Append(';')
                .Append(run.Typeface.FamilyName).Append(';').Append(run.Typeface.TypographicFamilyName).Append(';')
                .Append((int)run.Typeface.Weight).Append(';').Append(run.Typeface.Slant).Append(';').Append(run.Typeface.Width).Append(';')
                .Append(run.Typeface.ContentSha256).Append(';').Append(run.Typeface.FontVersion).Append(';').Append(run.Typeface.ResolverKey).Append(';')
                .Append(ShapingCanonical.D(run.FontRenderingEmSize)).Append(';')
                .Append(ShapingCanonical.D(run.LayoutBaselineOriginX)).Append(',').Append(ShapingCanonical.D(run.LayoutBaselineOriginY)).Append(';')
                .Append(ShapingCanonical.D(run.Metrics.BaselineOriginX)).Append(',').Append(ShapingCanonical.D(run.Metrics.BaselineOriginY)).Append(';')
                .Append(ShapingCanonical.D(run.Metrics.BoundsX)).Append(',').Append(ShapingCanonical.D(run.Metrics.BoundsY)).Append(',')
                .Append(ShapingCanonical.D(run.Metrics.BoundsWidth)).Append(',').Append(ShapingCanonical.D(run.Metrics.BoundsHeight)).Append(';')
                .Append(ShapingCanonical.D(run.Metrics.InkBoundsX)).Append(',').Append(ShapingCanonical.D(run.Metrics.InkBoundsY)).Append(',')
                .Append(ShapingCanonical.D(run.Metrics.InkBoundsWidth)).Append(',').Append(ShapingCanonical.D(run.Metrics.InkBoundsHeight)).Append(';')
                .Append(ShapingCanonical.D(run.Metrics.MetricsBaseline)).Append(',').Append(ShapingCanonical.D(run.Metrics.MetricsWidth)).Append(',')
                .Append(ShapingCanonical.D(run.Metrics.MetricsWidthIncludingTrailingWhitespace)).Append(',').Append(ShapingCanonical.D(run.Metrics.MetricsHeight)).Append(';')
                .Append(run.Metrics.TrailingWhitespaceLength).Append(',').Append(run.Metrics.NewLineLength).Append(',')
                .Append(run.Metrics.FirstCluster).Append(',').Append(run.Metrics.LastCluster).Append(';')
                .Append(run.Glyphs.Count).Append(';');
            foreach (var glyph in run.Glyphs)
            {
                builder.Append(glyph.GlyphId).Append(',').Append(glyph.SourceCluster).Append(',')
                    .Append(ShapingCanonical.D(glyph.AdvanceX)).Append(',').Append(ShapingCanonical.D(glyph.OffsetX)).Append(',')
                    .Append(ShapingCanonical.D(glyph.OffsetY)).Append(';');
            }

            builder.Append('\n');
        }

        var e = label.Extents;
        builder.Append(ShapingCanonical.D(e.BoundsX)).Append(',').Append(ShapingCanonical.D(e.BoundsY)).Append(',')
            .Append(ShapingCanonical.D(e.BoundsWidth)).Append(',').Append(ShapingCanonical.D(e.BoundsHeight)).Append(';')
            .Append(ShapingCanonical.D(e.InkBoundsX)).Append(',').Append(ShapingCanonical.D(e.InkBoundsY)).Append(',')
            .Append(ShapingCanonical.D(e.InkBoundsWidth)).Append(',').Append(ShapingCanonical.D(e.InkBoundsHeight)).Append(';')
            .Append(ShapingCanonical.D(e.Baseline)).Append(',').Append(ShapingCanonical.D(e.Height));
        return ShapingCanonical.Sha256Hex(builder.ToString());
    }
}

/// <summary>Canonical formatting/validation helpers shared by the shaping DTOs and caches.</summary>
public static class ShapingCanonical
{
    public static void RequireFinite(double value, string name)
    {
        if (!double.IsFinite(value))
            throw new ArgumentException($"{name} must be a finite binary64 value.", name);
    }

    public static string D(double value) => value.ToString("R", CultureInfo.InvariantCulture);

    public static bool IsLowerSha256(string? value)
    {
        if (value is null || value.Length != 64) return false;
        foreach (var c in value)
            if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) return false;
        return true;
    }

    public static bool IsIso15924(string? value)
    {
        if (value is null || value.Length != 4) return false;
        foreach (var c in value)
            if (!((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z'))) return false;
        return true;
    }

    public static string Sha256Hex(string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(bytes, hash);
        return Convert.ToHexStringLower(hash);
    }
}