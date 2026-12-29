using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Text;

namespace WorldView.Presentation.Text;

/// <summary>Logical-pixel viewport values used for label layout. RenderScaling is deliberately absent:
/// layout and collision are DPI-independent and byte-equivalent across device scales.</summary>
public readonly record struct LabelViewport(double Width, double Height, double CameraX, double CameraY, double Zoom)
{
    public bool IsValid =>
        double.IsFinite(Width) && double.IsFinite(Height) && Width > 0 && Height > 0
        && double.IsFinite(CameraX) && double.IsFinite(CameraY)
        && double.IsFinite(Zoom) && Zoom > 0;

    public void Validate()
    {
        if (!IsValid)
            throw new ArgumentOutOfRangeException(nameof(LabelViewport),
                "Label viewport requires finite positive Width/Height/Zoom and finite camera.");
    }
}

/// <summary>One label candidate together with its immutable shaped result (same SourceId).</summary>
public sealed record ShapedLabelCandidate
{
    public ShapedLabelCandidate(LabelCandidate candidate, ShapedLabel shaped)
    {
        Candidate = candidate ?? throw new ArgumentNullException(nameof(candidate));
        Shaped = shaped ?? throw new ArgumentNullException(nameof(shaped));
        if (shaped.LabelSourceId != candidate.SourceId)
            throw new ArgumentException("Shaped label source identity does not match the candidate.", nameof(shaped));
    }

    public LabelCandidate Candidate { get; }
    public ShapedLabel Shaped { get; }
}

/// <summary>Axis-aligned logical-pixel rectangle; edge touching counts as intersection.</summary>
public readonly record struct LabelBox(double Left, double Top, double Width, double Height)
{
    public double Right => Left + Width;
    public double Bottom => Top + Height;

    public bool Intersects(LabelBox other)
        => Left <= other.Right && other.Left <= Right && Top <= other.Bottom && other.Top <= Bottom;
}

/// <summary>One accepted label placement in logical pixels.</summary>
public sealed record PlacedMapLabel
{
    internal PlacedMapLabel(
        LabelCandidate candidate,
        ShapedLabel shaped,
        LabelPlacement placement,
        double anchorScreenX,
        double anchorScreenY,
        LabelBox box,
        double textOriginX,
        double textOriginY,
        double glyphScale)
    {
        Candidate = candidate;
        Shaped = shaped;
        Placement = placement;
        AnchorScreenX = anchorScreenX;
        AnchorScreenY = anchorScreenY;
        Box = box;
        TextOriginX = textOriginX;
        TextOriginY = textOriginY;
        GlyphScale = glyphScale;
    }

    public LabelCandidate Candidate { get; }
    public ShapedLabel Shaped { get; }
    public LabelPlacement Placement { get; }
    public double AnchorScreenX { get; }
    public double AnchorScreenY { get; }
    /// <summary>Final collision/clip bounds in logical pixels (includes padding).</summary>
    public LabelBox Box { get; }
    /// <summary>Logical-pixel origin of the shaped label's layout box (before scaling to device pixels).</summary>
    public double TextOriginX { get; }
    public double TextOriginY { get; }
    /// <summary>Logical-pixel em scale applied to the shaped run metrics (FontSizeLogicalPx / run em size).</summary>
    public double GlyphScale { get; }
}

/// <summary>Deterministic, stateless V1 viewport label layout result.</summary>
public sealed class LabelLayoutResult
{
    private readonly ImmutableArray<PlacedMapLabel> _placed;

    internal LabelLayoutResult(
        ImmutableArray<PlacedMapLabel> placed,
        int candidateCount,
        int duplicateCount,
        int rejectedNonFiniteTransformCount,
        int rejectedNoPlacementCount,
        string layoutFingerprint)
    {
        _placed = placed;
        CandidateCount = candidateCount;
        DuplicateCount = duplicateCount;
        RejectedNonFiniteTransformCount = rejectedNonFiniteTransformCount;
        RejectedNoPlacementCount = rejectedNoPlacementCount;
        LayoutFingerprint = layoutFingerprint;
    }

    public IReadOnlyList<PlacedMapLabel> Placed => _placed;
    public int CandidateCount { get; }
    public int DuplicateCount { get; }
    public int RejectedNonFiniteTransformCount { get; }
    public int RejectedNoPlacementCount { get; }
    public string LayoutFingerprint { get; }
    public string LayoutAlgorithmVersion => MapLabelPolicy.LayoutAlgorithmVersion;

    /// <summary>Logical payload accounting estimate for the layout cache (bytes).</summary>
    public long EstimatedPayloadBytes
    {
        get
        {
            long bytes = 256;
            foreach (var placed in _placed)
            {
                bytes = checked(bytes + 192 + (long)placed.Candidate.Text.Length * 2
                    + (long)placed.Shaped.Runs.Count * 128
                    + placed.Shaped.Runs.Sum(static r => (long)r.Glyphs.Count * 32));
            }

            return bytes;
        }
    }
}

/// <summary>
/// PRA-04 P4 stateless label layout engine (pra04-label-layout-v1). Deterministic ordering policy:
/// visibility tier/PriorityClass ascending, explicit SourcePriority ascending, ScaleSuitability
/// descending, then canonical stable label identity (SourceId "D" ordinal). Collision uses
/// conservative axis-aligned logical-pixel bounds where touching counts as collision; a label is
/// accepted whole in one of the fixed alternatives (Top, Right, Bottom, Left) or rejected.
/// </summary>
public static class LabelLayoutEngine
{
    public static LabelLayoutResult Layout(LabelViewport viewport, IReadOnlyList<ShapedLabelCandidate>? shapedCandidates)
    {
        if (!viewport.IsValid)
        {
            return new LabelLayoutResult(
                ImmutableArray<PlacedMapLabel>.Empty,
                shapedCandidates?.Count ?? 0, 0, 0, 0,
                ShapingCanonical.Sha256Hex($"pra04.layout.v1\nempty-viewport\n{MapLabelPolicy.LayoutAlgorithmVersion}\n{MapLabelPolicy.StyleVersion}"));
        }

        var canonical = new List<ShapedLabelCandidate>();
        if (shapedCandidates is not null)
        {
            foreach (var item in shapedCandidates)
            {
                if (item is null) continue;
                if (item is not null) canonical.Add(item);
            }
        }

        var totalCandidates = canonical.Count;
        canonical.Sort(static (a, b) => CompareCanonical(a, b));

        var accepted = new List<PlacedMapLabel>();
        var placedSourceIds = new HashSet<Guid>();
        var duplicateCount = 0;
        var nonFiniteTransformCount = 0;
        var noPlacementCount = 0;

        var padding = MapLabelPolicy.PaddingLogicalPx;
        var gap = MapLabelPolicy.AnchorGapLogicalPx;
        var margin = MapLabelPolicy.EdgeMarginLogicalPx;
        var safeRight = viewport.Width - margin;
        var safeBottom = viewport.Height - margin;
        var halfWidth = viewport.Width / 2;
        var halfHeight = viewport.Height / 2;

        foreach (var item in canonical)
        {
            var candidate = item.Candidate;
            var shaped = item.Shaped;
            if (!placedSourceIds.Add(candidate.SourceId))
            {
                duplicateCount++;
                continue;
            }

            if (!TryComputeGlyphScale(shaped, out var glyphScale))
            {
                noPlacementCount++;
                placedSourceIds.Remove(candidate.SourceId);
                continue;
            }

            var screenX = halfWidth + (candidate.AnchorX - viewport.CameraX) * viewport.Zoom;
            var screenY = halfHeight + (candidate.AnchorY - viewport.CameraY) * viewport.Zoom;
            if (!double.IsFinite(screenX) || !double.IsFinite(screenY))
            {
                nonFiniteTransformCount++;
                placedSourceIds.Remove(candidate.SourceId);
                continue;
            }

            var extents = shaped.Extents;
            var boxWidth = extents.BoundsWidth * glyphScale + padding * 2;
            var boxHeight = extents.BoundsHeight * glyphScale + padding * 2;
            if (!double.IsFinite(boxWidth) || !double.IsFinite(boxHeight) || boxWidth <= 0 || boxHeight <= 0)
            {
                noPlacementCount++;
                placedSourceIds.Remove(candidate.SourceId);
                continue;
            }

            var placed = false;
            foreach (var placement in MapLabelPolicy.PlacementAlternatives)
            {
                double left;
                double top;
                switch (placement)
                {
                    case LabelPlacement.Top:
                        left = screenX - boxWidth / 2;
                        top = screenY - gap - boxHeight;
                        break;
                    case LabelPlacement.Right:
                        left = screenX + gap;
                        top = screenY - boxHeight / 2;
                        break;
                    case LabelPlacement.Bottom:
                        left = screenX - boxWidth / 2;
                        top = screenY + gap;
                        break;
                    default:
                        left = screenX - gap - boxWidth;
                        top = screenY - boxHeight / 2;
                        break;
                }

                if (!double.IsFinite(left) || !double.IsFinite(top))
                    continue;

                var box = new LabelBox(left, top, boxWidth, boxHeight);
                if (box.Left < margin || box.Top < margin || box.Right > safeRight || box.Bottom > safeBottom)
                    continue;

                var collides = false;
                for (var i = 0; i < accepted.Count; i++)
                {
                    if (box.Intersects(accepted[i].Box))
                    {
                        collides = true;
                        break;
                    }
                }

                if (collides)
                    continue;

                var textOriginX = left + padding - extents.BoundsX * glyphScale;
                var textOriginY = top + padding - extents.BoundsY * glyphScale;
                accepted.Add(new PlacedMapLabel(
                    candidate, shaped, placement, screenX, screenY, box, textOriginX, textOriginY, glyphScale));
                placed = true;
                break;
            }

            if (!placed)
            {
                noPlacementCount++;
                placedSourceIds.Remove(candidate.SourceId);
            }
        }

        var fingerprint = ComputeLayoutFingerprint(viewport, accepted, totalCandidates, duplicateCount,
            nonFiniteTransformCount, noPlacementCount);
        return new LabelLayoutResult(
            accepted.ToImmutableArray(), totalCandidates, duplicateCount,
            nonFiniteTransformCount, noPlacementCount, fingerprint);
    }

    private static bool TryComputeGlyphScale(ShapedLabel shaped, out double scale)
    {
        scale = 1;
        var runs = shaped.Runs;
        if (runs.Count == 0)
            return false;
        var em = runs[0].FontRenderingEmSize;
        for (var i = 0; i < runs.Count; i++)
        {
            if (runs[i].FontRenderingEmSize != em)
                return false;
        }

        scale = MapLabelPolicy.FontSizeLogicalPx / em;
        return double.IsFinite(scale) && scale > 0;
    }

    private static int CompareCanonical(ShapedLabelCandidate a, ShapedLabelCandidate b)
    {
        var c = a.Candidate.PriorityClass.CompareTo(b.Candidate.PriorityClass);
        if (c != 0) return c;
        c = a.Candidate.SourcePriority.CompareTo(b.Candidate.SourcePriority);
        if (c != 0) return c;
        c = b.Candidate.ScaleSuitability.CompareTo(a.Candidate.ScaleSuitability);
        if (c != 0) return c;
        c = string.CompareOrdinal(a.Candidate.StableIdentity, b.Candidate.StableIdentity);
        if (c != 0) return c;
        c = string.CompareOrdinal(a.Candidate.Text, b.Candidate.Text);
        if (c != 0) return c;
        c = a.Candidate.AnchorX.CompareTo(b.Candidate.AnchorX);
        if (c != 0) return c;
        c = a.Candidate.AnchorY.CompareTo(b.Candidate.AnchorY);
        if (c != 0) return c;
        return string.CompareOrdinal(a.Shaped.ResultFingerprint, b.Shaped.ResultFingerprint);
    }

    private static string ComputeLayoutFingerprint(
        LabelViewport viewport,
        List<PlacedMapLabel> accepted,
        int candidateCount,
        int duplicateCount,
        int nonFiniteTransformCount,
        int noPlacementCount)
    {
        var builder = new StringBuilder(256);
        builder.Append("pra04.layout.v1\n")
            .Append(MapLabelPolicy.LayoutAlgorithmVersion).Append('\n')
            .Append(MapLabelPolicy.StyleVersion).Append('\n')
            .Append(ShapingCanonical.D(viewport.Width)).Append(',').Append(ShapingCanonical.D(viewport.Height)).Append(';')
            .Append(ShapingCanonical.D(viewport.CameraX)).Append(',').Append(ShapingCanonical.D(viewport.CameraY)).Append(';')
            .Append(ShapingCanonical.D(viewport.Zoom)).Append('\n')
            .Append(candidateCount).Append(',').Append(duplicateCount).Append(',')
            .Append(nonFiniteTransformCount).Append(',').Append(noPlacementCount).Append('\n');
        foreach (var placed in accepted)
        {
            builder.Append(placed.Candidate.SourceId.ToString("D")).Append(';')
                .Append((int)placed.Placement).Append(';')
                .Append(ShapingCanonical.D(placed.AnchorScreenX)).Append(',').Append(ShapingCanonical.D(placed.AnchorScreenY)).Append(';')
                .Append(ShapingCanonical.D(placed.Box.Left)).Append(',').Append(ShapingCanonical.D(placed.Box.Top)).Append(',')
                .Append(ShapingCanonical.D(placed.Box.Width)).Append(',').Append(ShapingCanonical.D(placed.Box.Height)).Append(';')
                .Append(ShapingCanonical.D(placed.TextOriginX)).Append(',').Append(ShapingCanonical.D(placed.TextOriginY)).Append(';')
                .Append(ShapingCanonical.D(placed.GlyphScale)).Append(';')
                .Append(placed.Shaped.ResultFingerprint).Append('\n');
        }

        return ShapingCanonical.Sha256Hex(builder.ToString());
    }
}

/// <summary>Viewport-layout cache key (PRA-04 P2 §6.2): every layout-relevant input, never RenderScaling.</summary>
public readonly record struct ViewportLayoutCacheKey(
    string LabelSourceFingerprint,
    string LayoutInputsFingerprint,
    string FontSetVersion,
    double Width,
    double Height,
    double CameraX,
    double CameraY,
    double Zoom,
    string StyleVersion,
    string LayoutAlgorithmVersion,
    string LabelFilterIdentity)
{
    public static ViewportLayoutCacheKey Create(
        LabelViewport viewport,
        string labelSourceFingerprint,
        string layoutInputsFingerprint,
        string fontSetVersion,
        string labelFilterIdentity = "global")
        => new(
            labelSourceFingerprint,
            layoutInputsFingerprint,
            fontSetVersion,
            viewport.Width,
            viewport.Height,
            viewport.CameraX,
            viewport.CameraY,
            viewport.Zoom,
            MapLabelPolicy.StyleVersion,
            MapLabelPolicy.LayoutAlgorithmVersion,
            labelFilterIdentity);

    public override string ToString()
        => string.Create(CultureInfo.InvariantCulture,
            $"{LabelSourceFingerprint}|{LayoutInputsFingerprint}|{FontSetVersion}|{Width:R},{Height:R}|{CameraX:R},{CameraY:R}|{Zoom:R}|{StyleVersion}|{LayoutAlgorithmVersion}|{LabelFilterIdentity}");
}