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


    [Theory]
    [InlineData(800, 600)]
    [InlineData(1536, 864)]
    [InlineData(1920, 1080)]
    public void ViewportResize_PreservesCameraCenterAndRoundTrip(double width, double height)
    {
        var camera = new ViewportCamera(12345.5, -9876.25, 1.75);
        var transform = new ViewportTransform(camera, width, height);

        var center = transform.WorldToScreen(new ScenePoint(camera.CenterX, camera.CenterY));
        var actual = transform.ScreenToWorld(center);

        Assert.Equal(width / 2, center.X);
        Assert.Equal(height / 2, center.Y);
        Assert.Equal(camera.CenterX, actual.X);
        Assert.Equal(camera.CenterY, actual.Y);
    }

    [Theory]
    [InlineData(1.0, 200.0, 100.0)]
    [InlineData(1.25, 250.0, 125.0)]
    [InlineData(2.0, 400.0, 200.0)]
    public void DevicePixel_NarrowsOnlyAfterLogicalPixelScaling(
        double scaling, float expectedX, float expectedY)
    {
        var logical = new ViewportLogicalPixel(200, 100);

        var device = DevicePixel.FromLogical(logical, scaling);

        Assert.Equal(expectedX, device.X);
        Assert.Equal(expectedY, device.Y);
    }

    [Fact]
    public void DevicePixel_RejectsInvalidScalingAndFloatOverflow()
    {
        var logical = new ViewportLogicalPixel(1, 1);

        Assert.Throws<System.ArgumentOutOfRangeException>(() => DevicePixel.FromLogical(logical, 0));
        Assert.Throws<System.ArgumentOutOfRangeException>(() => DevicePixel.FromLogical(logical, double.NaN));
        Assert.Throws<System.ArgumentOutOfRangeException>(
            () => DevicePixel.FromLogical(new ViewportLogicalPixel(double.MaxValue, 0), 2));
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
    [Theory]
    [InlineData(2.0, 1.5, 2.0, 6.0f)]
    [InlineData(10.0, 0.5, 1.25, 6.25f)]
    [InlineData(0.125, 8.0, 2.0, 2.0f)]
    public void DevicePixel_FromMapLengthChecksAndNarrowsAfterZoomAndDpi(
        double mapLength, double zoom, double scaling, float expected)
    {
        var actual = DevicePixel.FromMapLength(mapLength, zoom, scaling);

        Assert.Equal(expected, actual);
        Assert.True(float.IsFinite(actual));
    }

    [Fact]
    public void DevicePixel_TryFromMapLengthReportsInvalidValuesWithoutThrowing()
    {
        Assert.True(DevicePixel.TryFromMapLength(2, 1.5, 2, out var valid));
        Assert.Equal(6f, valid);

        Assert.False(DevicePixel.TryFromMapLength(double.NaN, 1, 1, out var invalidLength));
        Assert.Equal(0f, invalidLength);
        Assert.False(DevicePixel.TryFromMapLength(1, 0, 1, out _));
        Assert.False(DevicePixel.TryFromMapLength((double)float.MaxValue, 2, 1, out _));
        Assert.False(DevicePixel.TryFromMapLength(double.MaxValue, 2, 1, out _));
    }

    [Fact]
    public void DevicePixel_FromMapLengthRejectsNonFiniteInvalidAndOverflowingInputs()
    {
        Assert.Throws<System.ArgumentOutOfRangeException>(
            () => DevicePixel.FromMapLength(double.NaN, 1, 1));
        Assert.Throws<System.ArgumentOutOfRangeException>(
            () => DevicePixel.FromMapLength(-1, 1, 1));
        Assert.Throws<System.ArgumentOutOfRangeException>(
            () => DevicePixel.FromMapLength(1, 0, 1));
        Assert.Throws<System.ArgumentOutOfRangeException>(
            () => DevicePixel.FromMapLength(1, 1, double.PositiveInfinity));
        Assert.Throws<System.ArgumentOutOfRangeException>(
            () => DevicePixel.FromMapLength((double)float.MaxValue, 2, 1));
        Assert.Throws<System.ArgumentOutOfRangeException>(
            () => DevicePixel.FromMapLength(double.MaxValue, 2, 1));
    }

}
