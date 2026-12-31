using System.Numerics;
using EnbNext.RetailRender;
using Xunit;

namespace EnbNext.RetailRender.Tests;

/// <summary>PointGroupClass 009544C0 / Set_Arrays 00954600 / the destructor 00954540.</summary>
public sealed class EnbPointGroupTests
{
    [Fact]
    public void TheConstructorSetsTheAsmDefaults()
    {
        var g = new EnbPointGroupClass();
        Assert.True(g.Points.IsNull && g.Colours.IsNull && g.Table.IsNull && g.Sizes.IsNull && g.Orientations.IsNull && g.Frames.IsNull);
        Assert.Equal(0, g.Count);
        Assert.Equal(0x94033u, g.Shader);
        Assert.Equal(Vector3.One, g.Color);
        Assert.Equal(1f, g.PointSize);
        Assert.Equal(0, g.PointMode);
        g.SetFrameLog2Width(3);
        Assert.Equal(3, g.FrameLog2Width);
        g.SetFrameLog2Width(200);
        Assert.Equal(4, g.FrameLog2Width);
    }

    [Fact]
    public void SetArraysCountsReferencesAndTakesTheCount()
    {
        var g = new EnbPointGroupClass();
        var points = EnbShareBuffer<Vector3>.MakeZeroed(7);
        var sizes = EnbShareBuffer<float>.MakeZeroed(7);
        g.SetArrays(points, default, default, sizes, default, default, 5, 1, 2, 3, 4);
        Assert.Equal(points, g.Points);
        Assert.Equal(sizes, g.Sizes);
        Assert.Equal(2, points.RefCount);
        Assert.Equal(5, g.Count);
        Assert.Equal((1, 2, 3, 4), (g.Field4C, g.Field50, g.Field54, g.Field58));
        // A negative count with +0xC null takes the points' count; the same arrays again keep their counts.
        g.SetArrays(points, default, default, sizes, default, default, -1, 0, 0, 0, 0);
        Assert.Equal(7, g.Count);
        Assert.Equal(2, points.RefCount);
        // With +0xC set the negative count stays.
        var c = EnbShareBuffer<int>.MakeZeroed(7);
        g.SetArrays(points, default, c, default, default, default, -1, 0, 0, 0, 0);
        Assert.Equal(-1, g.Count);
        Assert.Equal(1, sizes.RefCount);
        g.ScalarDeletingDestructor(1);
        Assert.True(g.Freed);
        Assert.Equal(1, points.RefCount);
        Assert.Equal(1, c.RefCount);
        Assert.Throws<NullReferenceException>(() => { _ = g.Points; });      // its block is gone with it
    }

    [Fact]
    public void RenderWithNoPointsOnlyClearsBit19()
    {
        var g = new EnbPointGroupClass { Shader = 0xFFFFFFFFu };
        var ri58_18 = default(EnbRenderInfoClass);
        g.Render(ref ri58_18!, default);
        Assert.Equal(0xFFF7FFFFu, g.Shader);
    }
}
