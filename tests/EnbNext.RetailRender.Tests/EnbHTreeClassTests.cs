namespace EnbNext.RetailRender.Tests;

public sealed class EnbHTreeClassTests
{
    [Fact]
    public void DefaultTreeHasOneRootPivot()
    {
        var tree = new EnbHTreeClass();
        Assert.Equal(1, tree.PivotCount);
        Assert.Equal(tree.PivotCount, tree.Pivots.Length);
    }

    [Fact]
    public void DefaultRootPivotIsIdentityAndVisible()
    {
        var tree = new EnbHTreeClass();
        ref var root = ref tree.Pivots[0];
        Assert.Equal("RootTransform", tree.NameOf(0));
        Assert.Equal(0, root.Index);
        Assert.Equal(-1, tree.ParentOf(0));
        Assert.True(root.BaseTransform.IsIdentityBits());
        Assert.True(root.Transform.IsIdentityBits());
        Assert.Equal((byte)1, root.Visible);
    }

    [Fact]
    public void PivotFieldsAreWritable()
    {
        var tree = new EnbHTreeClass();
        ref var pivot = ref tree.Pivots[0];
        (pivot.Transform, pivot.Visible) = (default, 0);
        Assert.False(tree.Pivots[0].Transform.IsIdentityBits());
        Assert.Equal((byte)0, tree.Pivots[0].Visible);
        pivot.Transform = EnbMatrix3D.Identity;
        pivot.Visible = 1;
        Assert.True(tree.Pivots[0].Transform.IsIdentityBits());
        Assert.Equal((byte)1, tree.Pivots[0].Visible);
    }
}
