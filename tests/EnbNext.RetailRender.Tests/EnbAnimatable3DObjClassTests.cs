using System.Numerics;

namespace EnbNext.RetailRender.Tests;

// ANamedTreeTheAssetManagerLacksGivesTheDefaultTree swaps the static EnbW3DAssetManager.Instance: it shares the
// loader tests' collection so it cannot race them (EnbAggregateBaseTests.AMeshBaseRenamesItsModel saw a null create).
[Collection("RetailRenderStatics")]
public sealed class EnbAnimatable3DObjClassTests
{
    private sealed class TestAnimatable : EnbAnimatable3DObjClass
    {
        public TestAnimatable(string? htreeName) : base(htreeName) { }
        public TestAnimatable(TestAnimatable source) : base(source) { }
        public override EnbRenderObjClass Clone() => new TestAnimatable(this);
        public override int GetClassId() => -3;
    }

    [Fact]
    public void NullNameHasNoTree()
    {
        var obj = new TestAnimatable((string?)null);
        Assert.Null(obj.HTree);
        Assert.Equal(1, obj.AnimMode);
        Assert.Null(obj.Anim);
        Assert.Equal(0u, obj.Timestamp);
        Assert.False(obj.TreeValid);
    }

    [Fact]
    public void AnEmptyNameHasTheDefaultTree()
    {
        var obj = new TestAnimatable("");
        Assert.Equal(1, obj.HTree!.PivotCount);
        Assert.Equal("RootTransform", obj.HTree.NameOf(0));
    }

    [Fact]
    public void ANamedTreeTheAssetManagerLacksGivesTheDefaultTree()
    {
        var saved = EnbW3DAssetManager.Instance;
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager();
        try
        {
            var obj = new TestAnimatable("SHIP_TREE");
            Assert.NotNull(obj.HTree);
            Assert.Equal(new EnbHTreeClass().PivotCount, obj.HTree!.PivotCount);
        }
        finally { EnbW3DAssetManager.Instance = saved; }
    }

    [Fact]
    public void SetTransformAndSetPositionClearTreeValid()
    {
        var obj = new TestAnimatable((string?)null) { TreeValid = true };
        var moved = EnbMatrix3D.Identity; moved.M14 = 4;
        obj.SetTransform(moved);
        Assert.False(obj.TreeValid);
        Assert.Equal(4f, obj.Transform.M14);
        obj.TreeValid = true;
        obj.SetPosition(new Vector3(1, 2, 3));
        Assert.False(obj.TreeValid);
        Assert.Equal(2f, obj.Transform.M24);
    }

    [Fact]
    public void CopyKeepsNoBaseFieldsAndCopiesTheTree()
    {
        var source = new TestAnimatable("") { TreeValid = true, AnimMode = 3, WordD8 = 9, Bits = (EnbRenderObjBits)0x4601 };
        source.SetName("SHIP01");
        source.Transform.M14 = 5;
        var root = EnbTestPivot.Of(source.HTree, 0);
        var child = new EnbTestPivot { Name = "MOUNT", Index = 1, Parent = root, Visible = 0 };
        child.Transform.M24 = 7;
        source.HTree!.SetPivots([root, child]);
        var copy = Assert.IsType<TestAnimatable>(source.Clone());
        Assert.Equal("SHIP01", copy.GetName());
        Assert.Equal((EnbRenderObjBits)0x601, copy.Bits);
        Assert.True(copy.Transform.IsIdentityBits());
        Assert.False(copy.TreeValid);
        Assert.Equal(1, copy.AnimMode);
        Assert.Equal(0u, copy.Timestamp);
        Assert.NotSame(source.HTree, copy.HTree);
        Assert.Equal(2, copy.HTree!.PivotCount);
        Assert.Equal("MOUNT", copy.HTree.NameOf(1));
        Assert.Equal(7f, copy.HTree.Pivots[1].Transform.M24);
        Assert.Equal((byte)0, copy.HTree.Pivots[1].Visible);
        Assert.Equal(0, copy.HTree.ParentOf(1));
    }
}
