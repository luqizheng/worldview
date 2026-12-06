using System;
using System.Collections.Generic;
using System.Linq;
using WorldView.Presentation.Scene;
using Xunit;

namespace WorldView.Presentation.Tests.Scene;

/// <summary>
/// PRA-03 G2：SceneBounds.Overlaps inclusive 语义单元测试。
/// 边界相接触（touch）必须命中；任一方 Empty 恒为 false。
/// </summary>
public sealed class SceneBoundsOverlapsTests
{
    [Fact]
    public void OverlappingRectangles_AreReported()
    {
        var a = SceneBounds.FromCorners(0, 0, 10, 10);
        var b = SceneBounds.FromCorners(5, 5, 15, 15);
        Assert.True(a.Overlaps(b));
        Assert.True(b.Overlaps(a));
    }

    [Fact]
    public void EdgeTouchingRectangles_AreInclusive()
    {
        var a = SceneBounds.FromCorners(0, 0, 10, 10);
        var b = SceneBounds.FromCorners(10, 10, 20, 20);
        Assert.True(a.Overlaps(b));
        Assert.True(b.Overlaps(a));
    }

    [Fact]
    public void ContainedRectangle_OverlapsOuter()
    {
        var outer = SceneBounds.FromCorners(-100, -100, 100, 100);
        var inner = SceneBounds.FromCorners(-1, -1, 1, 1);
        Assert.True(outer.Overlaps(inner));
        Assert.True(inner.Overlaps(outer));
    }

    [Fact]
    public void DisjointRectangles_DoNotOverlap()
    {
        var a = SceneBounds.FromCorners(0, 0, 10, 10);
        var b = SceneBounds.FromCorners(10.0001, 0, 20, 10);
        Assert.False(a.Overlaps(b));
    }

    [Fact]
    public void EmptyBounds_NeverOverlap()
    {
        var content = SceneBounds.FromCorners(0, 0, 10, 10);
        Assert.False(SceneBounds.Empty.Overlaps(SceneBounds.Empty));
        Assert.False(SceneBounds.Empty.Overlaps(content));
        Assert.False(content.Overlaps(SceneBounds.Empty));
    }

    [Fact]
    public void PointSizedBounds_TouchAtOnePoint_Overlap()
    {
        var point = SceneBounds.FromCorners(3, 7, 3, 7);
        var area = SceneBounds.FromCorners(0, 0, 3, 7);
        Assert.True(point.Overlaps(area));
    }
}
