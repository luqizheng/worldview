using System.Globalization;

namespace WorldView.TestFixtures.Pra05;

/// <summary>
/// Deterministic viewport/edit/overlay scripts shared by PRA-05 fixtures. These scripts describe
/// workloads only: they do not define LOD thresholds, chunk sizes, cache budgets or any production
/// policy. Scale values are logical pixels per world unit (ViewportFrameInput.Zoom semantics).
/// </summary>
public static class Pra05FixtureScripts
{
    public const int DefaultViewportWidth = 1600;
    public const int DefaultViewportHeight = 1000;
    public const double DefaultRenderScaling = 1.0;

    // Fixture scale-sweep endpoints (benchmark workload bounds, not LOD thresholds).
    public const double ContinuousZoomMin = 0.05;
    public const double ContinuousZoomMax = 16.0;
    public const int ContinuousZoomSamplesPerDirection = 81;

    public const int RepeatedPanColumns = 12;
    public const int RepeatedPanRows = 4;

    public static IReadOnlyList<Pra05ViewportScript> CreateDefaultScripts(Pra05FixtureDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return new[]
        {
            CreateContinuousZoomScript(definition),
            CreateRepeatedPanScript(definition),
        };
    }

    /// <summary>
    /// Continuous geometric zoom from world scale to local-detail scale and back, centered on the
    /// map extent center. Includes both directions so hysteresis can be evaluated later without
    /// baking any policy thresholds into the fixture.
    /// </summary>
    public static Pra05ViewportScript CreateContinuousZoomScript(Pra05FixtureDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        var extent = definition.Extent;
        var steps = new List<Pra05ViewportStep>(ContinuousZoomSamplesPerDirection * 2);
        var ratio = Math.Pow(
            ContinuousZoomMax / ContinuousZoomMin,
            1.0 / (ContinuousZoomSamplesPerDirection - 1));
        var index = 0;
        for (var sample = 0; sample < ContinuousZoomSamplesPerDirection; sample++)
        {
            var zoom = ContinuousZoomMin * Math.Pow(ratio, sample);
            steps.Add(new Pra05ViewportStep(
                "zoom-in", index++, extent.CenterX, extent.CenterY, zoom,
                DefaultViewportWidth, DefaultViewportHeight, DefaultRenderScaling));
        }

        for (var sample = ContinuousZoomSamplesPerDirection - 1; sample >= 0; sample--)
        {
            var zoom = ContinuousZoomMin * Math.Pow(ratio, sample);
            steps.Add(new Pra05ViewportStep(
                "zoom-out", index++, extent.CenterX, extent.CenterY, zoom,
                DefaultViewportWidth, DefaultViewportHeight, DefaultRenderScaling));
        }

        return new Pra05ViewportScript(
            $"{definition.Id}/continuous-zoom",
            "§12.1 multiple LOD transitions during continuous zoom (world→local detail→world); no thresholds implied.",
            steps);
    }

    /// <summary>
    /// Repeated pan script: two unseen rows, cached return across the second row, a new third row,
    /// then revisits selected positions from the first row. Viewport world width is 1/12 of extent.
    /// </summary>
    public static Pra05ViewportScript CreateRepeatedPanScript(Pra05FixtureDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        var extent = definition.Extent;
        var zoom = RepeatedPanColumns * DefaultViewportWidth / extent.Width;
        var halfW = DefaultViewportWidth / (2.0 * zoom);
        var halfH = DefaultViewportHeight / (2.0 * zoom);
        var centerXSpan = Math.Max(0, extent.Width - 2 * halfW);
        var centerYSpan = Math.Max(0, extent.Height - 2 * halfH);
        var steps = new List<Pra05ViewportStep>();
        var index = 0;

        double CenterX(int column) => extent.MinX + halfW + column * centerXSpan / (RepeatedPanColumns - 1);
        double CenterY(int row) => extent.MinY + halfH + row * centerYSpan / (RepeatedPanRows - 1);
        void Add(string phase, double x, double y) => steps.Add(new Pra05ViewportStep(
            phase, index++, x, y, zoom, DefaultViewportWidth, DefaultViewportHeight, DefaultRenderScaling));

        // Row 0 and row 1: previously unseen regions.
        for (var row = 0; row <= 1; row++)
        for (var column = 0; column < RepeatedPanColumns; column++)
            Add("unseen", CenterX(column), CenterY(row));

        // Return across row 1: previously prepared/cached regions.
        for (var column = RepeatedPanColumns - 2; column >= 0; column--)
            Add("cached-return", CenterX(column), CenterY(1));

        // Row 2: new unseen region after cached traversal.
        for (var column = 0; column < RepeatedPanColumns; column++)
            Add("new-region", CenterX(column), CenterY(2));

        // Revisit row 0 at selected columns: oldest cached regions.
        foreach (var column in new[] { 0, 5, RepeatedPanColumns - 1 })
            Add("revisit-old", CenterX(column), CenterY(0));

        return new Pra05ViewportScript(
            $"{definition.Id}/repeated-pan",
            "§12.1 repeated pan across unseen and cached regions (unseen → cached return → new region → revisit old).",
            steps);
    }

    /// <summary>
    /// Builds edit probes on/next to candidate chunk grid lines. The caller supplies candidate
    /// chunkWidth/chunkHeight/origin values under comparison; no partition parameter is frozen here.
    /// </summary>
    public static IReadOnlyList<Pra05EditBoundaryProbe> CreateEditBoundaryProbes(
        Pra05FixtureDefinition definition,
        double chunkWidth,
        double chunkHeight,
        double originX = 0,
        double originY = 0)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (!double.IsFinite(chunkWidth) || chunkWidth <= 0) throw new ArgumentOutOfRangeException(nameof(chunkWidth));
        if (!double.IsFinite(chunkHeight) || chunkHeight <= 0) throw new ArgumentOutOfRangeException(nameof(chunkHeight));
        if (!double.IsFinite(originX) || !double.IsFinite(originY)) throw new ArgumentOutOfRangeException(nameof(originX));

        var extent = definition.Extent;
        var probes = new List<Pra05EditBoundaryProbe>();
        var xLines = NearestGridLines(extent.MinX, extent.MaxX, originX, chunkWidth, extent.CenterX);
        var yLines = NearestGridLines(extent.MinY, extent.MaxY, originY, chunkHeight, extent.CenterY);
        var xDelta = Math.Max(1e-6, chunkWidth * 1e-6);
        var yDelta = Math.Max(1e-6, chunkHeight * 1e-6);

        foreach (var (lineIndex, lineX) in xLines)
        {
            foreach (var (tag, offset) in new[] { ("before", -xDelta), ("on", 0.0), ("after", xDelta) })
            {
                probes.Add(new Pra05EditBoundaryProbe(
                    $"vertical-{lineIndex}-{tag}",
                    lineX + offset,
                    extent.CenterY,
                    offset,
                    0,
                    "vertical"));
            }
        }

        foreach (var (lineIndex, lineY) in yLines)
        {
            foreach (var (tag, offset) in new[] { ("before", -yDelta), ("on", 0.0), ("after", yDelta) })
            {
                probes.Add(new Pra05EditBoundaryProbe(
                    $"horizontal-{lineIndex}-{tag}",
                    extent.CenterX,
                    lineY + offset,
                    0,
                    offset,
                    "horizontal"));
            }
        }

        if (xLines.Count > 0 && yLines.Count > 0)
        {
            var cornerX = xLines[0].Line;
            var cornerY = yLines[0].Line;
            probes.Add(new Pra05EditBoundaryProbe(
                "corner-0-before-before", cornerX - xDelta, cornerY - yDelta, -xDelta, -yDelta, "corner"));
            probes.Add(new Pra05EditBoundaryProbe(
                "corner-0-after-after", cornerX + xDelta, cornerY + yDelta, xDelta, yDelta, "corner"));
        }

        return probes;
    }

    /// <summary>Deterministic selection set and moving-overlay poses over a dense fixture.</summary>
    public static Pra05OverlayScript CreateOverlayScript(
        Pra05FixtureDefinition definition,
        int selectedCount = 64,
        int frameCount = 120)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (selectedCount < 0) throw new ArgumentOutOfRangeException(nameof(selectedCount));
        if (frameCount < 2) throw new ArgumentOutOfRangeException(nameof(frameCount));
        var total = definition.ObjectCount;
        var take = Math.Min(selectedCount, total);
        var selected = new List<int>(take);
        var seen = new HashSet<int>();
        var cursor = 17;
        while (selected.Count < take)
        {
            var candidate = (int)(((long)cursor * 7919 + 17) % total);
            if (seen.Add(candidate))
                selected.Add(candidate);
            cursor++;
        }

        var extent = definition.Extent;
        var poses = new List<Pra05OverlayPose>(frameCount);
        for (var frame = 0; frame < frameCount; frame++)
        {
            var angle = 2 * Math.PI * frame / (frameCount - 1);
            var x = extent.CenterX + extent.Width * 0.35 * Math.Cos(angle);
            var y = extent.CenterY + extent.Height * 0.25 * Math.Sin(2 * angle);
            poses.Add(new Pra05OverlayPose(frame, x, y));
        }

        return new Pra05OverlayScript(
            $"{definition.Id}/overlay",
            selected,
            poses);
    }

    private static List<(long LineIndex, double Line)> NearestGridLines(
        double min,
        double max,
        double origin,
        double size,
        double around)
    {
        var result = new List<(long, double)>(2);
        var firstK = (long)Math.Ceiling((min - origin) / size);
        var lastK = (long)Math.Floor((max - origin) / size);
        if (lastK < firstK)
            return result;

        var centerK = (long)Math.Floor((around - origin) / size);
        foreach (var k in new[] { centerK, centerK + 1 })
        {
            if (k < firstK || k > lastK) continue;
            var line = origin + k * size;
            result.Add((k, line));
        }

        return result;
    }
}