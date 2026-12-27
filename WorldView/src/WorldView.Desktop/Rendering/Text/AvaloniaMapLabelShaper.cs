using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Utilities;
using WorldView.Presentation.Text;

namespace WorldView.Desktop.Rendering.Text;

/// <summary>
/// Avalonia 12.1.6 text shaping adapter (PRA-04 P3). One TextLayout call shapes the exact label
/// string with the invariant culture, a pinned primary face and pinned fallback order; every
/// shaped run/bounds is mapped back to its source interval through TextLine.GetTextBounds
/// (never assuming visual order equals logical order). Output is copied immediately into the
/// renderer-neutral DTOs — no Avalonia/Skia object escapes into Presentation caches.
/// </summary>
internal sealed class AvaloniaMapLabelShaper
{
    public const string EngineVersion = "Avalonia 12.1.6 TextLayout/TextShaper";

    private readonly PinnedMapFonts _fonts;
    private readonly Typeface _primaryTypeface;
    private readonly IBrush _foreground = Brushes.Black;
    private readonly GenericTextRunProperties _runProperties;

    public AvaloniaMapLabelShaper(PinnedMapFonts fonts)
    {
        _fonts = fonts ?? throw new ArgumentNullException(nameof(fonts));
        _primaryTypeface = fonts.PrimaryTypeface;
        _runProperties = new GenericTextRunProperties(
            _primaryTypeface,
            MapLabelPolicy.FontSizeLogicalPx,
            null,
            _foreground,
            null,
            BaselineAlignment.Baseline,
            CultureInfo.InvariantCulture,
            null);
    }

    public ShapedLabel Shape(LabelCandidate candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        return Shape(candidate.SourceId, candidate.Text);
    }

    public ShapedLabel Shape(Guid sourceId, string exactText)
    {
        LabelTextRules.ValidateExactText(exactText);
        var emSize = MapLabelPolicy.FontSizeLogicalPx;
        var paragraphDirection = MapLabelScriptPolicy.DetectParagraphDirection(exactText);
        var flowDirection = paragraphDirection == TextDirection.RightToLeft
            ? FlowDirection.RightToLeft
            : FlowDirection.LeftToRight;

        var textStyleOverrides = new[]
        {
            new ValueSpan<TextRunProperties>(0, exactText.Length, _runProperties),
        };
        var layout = new TextLayout(
            exactText,
            _primaryTypeface,
            emSize,
            _foreground,
            TextAlignment.Left,
            TextWrapping.NoWrap,
            TextTrimming.None,
            null,
            flowDirection,
            textStyleOverrides: textStyleOverrides);

        if (layout.TextLines.Count != 1)
            throw new MapLabelShapingException($"Unwrapped label produced {layout.TextLines.Count} lines.");
        var line = layout.TextLines[0];
        if (line.HasOverflowed || line.HasCollapsed || line.FirstTextSourceIndex != 0 || line.Length != exactText.Length)
            throw new MapLabelShapingException(
                $"Label line did not cover the full source text (first={line.FirstTextSourceIndex}, length={line.Length}).");

        var boundsList = line.GetTextBounds(0, exactText.Length);
        var runsInVisualOrder = new List<ShapedRun>();
        var visualIndex = 0;
        foreach (var textBounds in boundsList)
        {
            foreach (var runBounds in textBounds.TextRunBounds)
            {
                if (runBounds.TextRun is not ShapedTextRun shapedRun || shapedRun.GlyphRun is null)
                    throw new MapLabelShapingException("Shaping produced a non-shaped text run.");
                var glyphRun = shapedRun.GlyphRun;
                var buffer = shapedRun.ShapedBuffer;
                var range = new TextSourceRange(runBounds.TextSourceCharacterIndex, runBounds.Length);
                if (range.End > exactText.Length)
                    throw new MapLabelShapingException("TextRunBounds source range exceeds the label length.");

                var bidiLevel = (sbyte)glyphRun.BiDiLevel;
                if (bidiLevel < 0)
                    throw new MapLabelShapingException("Shaping produced a negative resolved bidi level.");
                var direction = (bidiLevel & 1) == 1 ? TextDirection.RightToLeft : TextDirection.LeftToRight;
                if (glyphRun.IsLeftToRight != (direction == TextDirection.LeftToRight))
                    throw new MapLabelShapingException("GlyphRun direction disagrees with its resolved bidi level.");

                var typeface = _fonts.Identify(glyphRun.GlyphTypeface);
                if (buffer.GlyphTypeface.FamilyName != glyphRun.GlyphTypeface.FamilyName
                    || buffer.GlyphTypeface.GlyphCount != glyphRun.GlyphTypeface.GlyphCount)
                    throw new MapLabelShapingException("ShapedBuffer and GlyphRun disagree on the resolved typeface.");

                var glyphs = new List<ShapedGlyph>(buffer.Length);
                for (var i = 0; i < buffer.Length; i++)
                {
                    var info = buffer[i];
                    if (info.GlyphCluster < 0 || info.GlyphCluster >= range.Length)
                        throw new MapLabelShapingException(
                            $"Glyph cluster {info.GlyphCluster} is outside its run source range [0,{range.Length}).");
                    glyphs.Add(ShapedGlyph.Create(
                        info.GlyphIndex,
                        info.GlyphCluster,
                        info.GlyphAdvance,
                        info.GlyphOffset.X,
                        info.GlyphOffset.Y));
                }

                var metrics = new ShapedRunMetrics(
                    glyphRun.BaselineOrigin.X,
                    glyphRun.BaselineOrigin.Y,
                    glyphRun.Bounds.X,
                    glyphRun.Bounds.Y,
                    glyphRun.Bounds.Width,
                    glyphRun.Bounds.Height,
                    glyphRun.InkBounds.X,
                    glyphRun.InkBounds.Y,
                    glyphRun.InkBounds.Width,
                    glyphRun.InkBounds.Height,
                    glyphRun.Metrics.Baseline,
                    glyphRun.Metrics.Width,
                    glyphRun.Metrics.WidthIncludingTrailingWhitespace,
                    glyphRun.Metrics.Height,
                    glyphRun.Metrics.TrailingWhitespaceLength,
                    glyphRun.Metrics.NewLineLength,
                    glyphRun.Metrics.FirstCluster,
                    glyphRun.Metrics.LastCluster);

                var script = MapLabelScriptPolicy.ResolveScript(exactText, range.Start, range.Length);
                var layoutOriginX = runBounds.Rectangle.X + glyphRun.BaselineOrigin.X;
                var layoutOriginY = runBounds.Rectangle.Y + glyphRun.BaselineOrigin.Y;
                runsInVisualOrder.Add(new ShapedRun(
                    range,
                    script,
                    "und",
                    direction,
                    bidiLevel,
                    typeface,
                    glyphRun.FontRenderingEmSize,
                    visualIndex++,
                    metrics,
                    layoutOriginX,
                    layoutOriginY,
                    glyphs));
            }
        }

        if (runsInVisualOrder.Count == 0)
            throw new MapLabelShapingException("Shaping produced no runs.");

        // Logical order = ascending source range; VisualOrderIndex keeps the enumeration (visual) order.
        var logicalRuns = runsInVisualOrder
            .OrderBy(static r => r.SourceRange.Start)
            .ToArray();
        var expectedStart = 0;
        foreach (var run in logicalRuns)
        {
            if (run.SourceRange.Start != expectedStart)
                throw new MapLabelShapingException("Shaped run source ranges do not tile the label without gaps or overlaps.");
            expectedStart = run.SourceRange.End;
        }

        if (expectedStart != exactText.Length)
            throw new MapLabelShapingException("Shaped run source ranges do not account for every source code unit.");

        return new ShapedLabel(
            sourceId,
            ShapedLabel.ComputeSourceContentFingerprint(exactText),
            exactText.Length,
            paragraphDirection,
            ShapedLabel.CulturePolicyInvariant,
            logicalRuns);
    }
}

/// <summary>Raised when shaping cannot produce a trustworthy shaped result (fail closed: no label).</summary>
internal sealed class MapLabelShapingException : Exception
{
    public MapLabelShapingException(string message) : base(message) { }
}