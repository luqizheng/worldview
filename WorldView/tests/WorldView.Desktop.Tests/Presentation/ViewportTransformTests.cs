using WorldView.Desktop.Rendering;
using WorldView.Presentation.Scene;
using Xunit;

namespace WorldView.Desktop.Tests.Presentation;

public sealed class ViewportTransformTests
{
    [Fact]
    public void WorldAndScreenCoordinates_RoundTrip()
    {
        var transform = new ViewportTransform(new ViewportCamera(120, -45, 2.5), 800, 600);
        var world = new ScenePoint(-12.5, 87.25);

        var actual = transform.ScreenToWorld(transform.WorldToScreen(world));

        Assert.Equal(world.X, actual.X, 10);
        Assert.Equal(world.Y, actual.Y, 10);
    }

    [Fact]
    public void Pan_UsesLogicalPixelDeltaAndMovesCameraInOppositeDirection()
    {
        var transform = new ViewportTransform(new ViewportCamera(10, 20, 2), 800, 600);

        var camera = transform.Pan(new ViewportLogicalDelta(40, -20));

        Assert.Equal(-10, camera.CenterX);
        Assert.Equal(30, camera.CenterY);
        Assert.Equal(2, camera.Zoom);
    }

    [Fact]
    public void ZoomAt_KeepsWorldPointUnderPointerStationary()
    {
        var transform = new ViewportTransform(new ViewportCamera(10, 20, 2), 800, 600);
        var anchor = new ViewportLogicalPixel(175, 410);
        var worldBefore = transform.ScreenToWorld(anchor);

        var cameraAfter = transform.ZoomAt(anchor, 3.5);
        var worldAfter = new ViewportTransform(cameraAfter, 800, 600).ScreenToWorld(anchor);

        Assert.Equal(worldBefore.X, worldAfter.X, 10);
        Assert.Equal(worldBefore.Y, worldAfter.Y, 10);
        Assert.Equal(7, cameraAfter.Zoom);
    }

    [Fact]
    public void Pan_RejectsNonFiniteDeltaAndOverflowedCamera()
    {
        var transform = new ViewportTransform(new ViewportCamera(0, 0, 1), 100, 100);

        Assert.Throws<System.ArgumentOutOfRangeException>(
            () => transform.Pan(new ViewportLogicalDelta(double.NaN, 0)));

        var nearLimit = new ViewportTransform(
            new ViewportCamera(double.MaxValue, 0, 1), 100, 100);
        Assert.Throws<System.ArgumentOutOfRangeException>(
            () => nearLimit.Pan(new ViewportLogicalDelta(-double.MaxValue, 0)));
    }


    [Fact]
    public void LargeCoordinatesAndSmallDeltas_RoundTripWithinBinary64Precision()
    {
        var transform = new ViewportTransform(new ViewportCamera(1e12, -1e12, 0.125), 1920, 1080);
        var world = new ScenePoint(1e12 + 0.125, -1e12 - 0.25);

        var actual = transform.ScreenToWorld(transform.WorldToScreen(world));

        Assert.Equal(world.X, actual.X, 6);
        Assert.Equal(world.Y, actual.Y, 6);
    }

    [Fact]
    public void WorldToScreen_RejectsOverflowAtLogicalPixelBoundary()
    {
        var transform = new ViewportTransform(new ViewportCamera(-double.MaxValue, 0, double.MaxValue), 100, 100);

        Assert.Throws<System.ArgumentOutOfRangeException>(
            () => transform.WorldToScreen(new ScenePoint(double.MaxValue, 0)));
    }

    [Fact]
    public void ScreenToWorld_RejectsNonFiniteScreenCoordinates()
    {
        var transform = new ViewportTransform(new ViewportCamera(0, 0, 1), 100, 100);

        Assert.Throws<System.ArgumentOutOfRangeException>(
            () => transform.ScreenToWorld(new ViewportLogicalPixel(0, double.PositiveInfinity)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Constructor_RejectsNonPositiveZoom(double zoom)
    {
        Assert.Throws<System.ArgumentOutOfRangeException>(
            () => new ViewportTransform(new ViewportCamera(0, 0, zoom), 100, 100));
    }

    [Fact]
    public void Constructor_RejectsNonFiniteZoom()
    {
        Assert.Throws<System.ArgumentOutOfRangeException>(
            () => new ViewportTransform(new ViewportCamera(0, 0, double.NaN), 100, 100));
        Assert.Throws<System.ArgumentOutOfRangeException>(
            () => new ViewportTransform(new ViewportCamera(0, 0, double.PositiveInfinity), 100, 100));
    }
}
