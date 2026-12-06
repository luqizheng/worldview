using System.Linq;
using WorldView.Desktop.Rendering;
using WorldView.Presentation.Scene;
using Xunit;

namespace WorldView.Desktop.Tests.Presentation;

public sealed class ViewportDemoSceneTests
{
    [Fact]
    public void Create_ReturnsDeterministicNonEmptyWorldFixture()
    {
        var first = ViewportDemoScene.Create();
        var second = ViewportDemoScene.Create();

        Assert.Equal(3, first.Landmasses.Length);
        Assert.Equal(1, first.Rivers.Length);
        Assert.Equal(7, first.PointsOfInterest.Length);
        Assert.Equal(first.Landmasses.Select(x => x.Name), second.Landmasses.Select(x => x.Name));
        Assert.Equal(
            first.PointsOfInterest.Select(x => (x.Name, x.Position, x.Radius)),
            second.PointsOfInterest.Select(x => (x.Name, x.Position, x.Radius)));
        Assert.Equal("Asterfall", first.PointsOfInterest[0].Name);
    }

    [Fact]
    public void FitCamera_ContainsDemoExtentInsideLogicalViewport()
    {
        var scene = ViewportDemoScene.Create();
        var camera = scene.FitCamera(800, 300);
        var transform = new ViewportTransform(camera, 800, 300);

        var topLeft = transform.WorldToScreen(new ScenePoint(ViewportDemoScene.MinX, ViewportDemoScene.MinY));
        var bottomRight = transform.WorldToScreen(new ScenePoint(ViewportDemoScene.MaxX, ViewportDemoScene.MaxY));

        Assert.InRange(topLeft.X, 0, 800);
        Assert.InRange(topLeft.Y, 0, 300);
        Assert.InRange(bottomRight.X, 0, 800);
        Assert.InRange(bottomRight.Y, 0, 300);
    }
}
