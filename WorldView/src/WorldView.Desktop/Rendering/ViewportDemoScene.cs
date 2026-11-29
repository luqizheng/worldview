using System;
using System.Collections.Immutable;
using Avalonia;

namespace WorldView.Desktop.Rendering;

/// <summary>
/// Deterministic, transient geometry used only to exercise viewport navigation and rendering.
/// It is deliberately separate from Core Domain records and is never persisted.
/// </summary>
internal sealed class ViewportDemoScene
{
    internal sealed record Landmass(string Name, ImmutableArray<Point> Outline);
    internal sealed record River(string Name, ImmutableArray<Point> Path);
    internal sealed record PointOfInterest(string Name, Point Position, double Radius);

    private ViewportDemoScene(
        ImmutableArray<Landmass> landmasses,
        ImmutableArray<River> rivers,
        ImmutableArray<PointOfInterest> pointsOfInterest)
    {
        Landmasses = landmasses;
        Rivers = rivers;
        PointsOfInterest = pointsOfInterest;
    }

    public ImmutableArray<Landmass> Landmasses { get; }
    public ImmutableArray<River> Rivers { get; }
    public ImmutableArray<PointOfInterest> PointsOfInterest { get; }

    public const double MinX = -1050;
    public const double MaxX = 1050;
    public const double MinY = -700;
    public const double MaxY = 700;

    /// <summary>Create the same illustrative world on every invocation.</summary>
    public static ViewportDemoScene Create()
    {
        var landmasses = ImmutableArray.Create(
            new Landmass("Northreach", ImmutableArray.Create(
                new Point(-980, -470), new Point(-760, -650), new Point(-360, -690),
                new Point(-80, -520), new Point(20, -250), new Point(-180, -80),
                new Point(-560, -110), new Point(-880, -250))),
            new Landmass("Greenlands", ImmutableArray.Create(
                new Point(-260, 80), new Point(20, -40), new Point(390, -30),
                new Point(760, 100), new Point(930, 390), new Point(690, 650),
                new Point(260, 690), new Point(-80, 470), new Point(-340, 270))),
            new Landmass("East Isle", ImmutableArray.Create(
                new Point(610, -590), new Point(820, -670), new Point(1010, -560),
                new Point(980, -360), new Point(790, -290), new Point(640, -410))));

        var rivers = ImmutableArray.Create(
            new River("Silver Run", ImmutableArray.Create(
                new Point(-820, -360), new Point(-650, -250), new Point(-470, -180),
                new Point(-260, -120), new Point(-60, 10), new Point(170, 120),
                new Point(390, 210), new Point(590, 350), new Point(760, 500))));

        var points = ImmutableArray.Create(
            new PointOfInterest("Asterfall", new Point(-650, -390), 24),
            new PointOfInterest("North Gate", new Point(-360, -540), 18),
            new PointOfInterest("Greenmere", new Point(-80, 390), 20),
            new PointOfInterest("Old Bridge", new Point(-30, 15), 17),
            new PointOfInterest("Elder Port", new Point(520, 390), 26),
            new PointOfInterest("Stonewatch", new Point(760, -440), 21),
            new PointOfInterest("Sunfield", new Point(440, 40), 16));

        return new ViewportDemoScene(landmasses, rivers, points);
    }

    /// <summary>Fit the fixed demo extent into the current logical-pixel viewport with a small margin.</summary>
    public ViewportCamera FitCamera(double width, double height)
    {
        if (!double.IsFinite(width) || width <= 0)
            throw new ArgumentOutOfRangeException(nameof(width));
        if (!double.IsFinite(height) || height <= 0)
            throw new ArgumentOutOfRangeException(nameof(height));

        const double margin = 36;
        var zoom = Math.Min(
            Math.Max(1, width - margin * 2) / (MaxX - MinX),
            Math.Max(1, height - margin * 2) / (MaxY - MinY));

        return new ViewportCamera(
            (MinX + MaxX) / 2,
            (MinY + MaxY) / 2,
            zoom);
    }
}
