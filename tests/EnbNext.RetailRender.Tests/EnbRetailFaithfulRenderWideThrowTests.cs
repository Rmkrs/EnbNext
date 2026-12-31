using EnbNext.RetailRender;

namespace EnbNext.RetailRender.Tests;

/// <summary>The RetailRender throws of the wider grep, ported as retail behaves: retail's std::vector does not check its
/// index / range, the RenderObjClass base bodies of vt+0x100 / vt+0x28 are empty (vtable 00AE84F8: 00462D70 RET, 00462970
/// RET 4; decompiles), 00995960 reads table 00BBB8E8 without a check.</summary>
public sealed class EnbRetailFaithfulRenderWideThrowTests
{
    private sealed class Plain : EnbRenderObjClass
    {
        public override EnbRenderObjClass Clone() => new Plain();
        public override int GetClassId() => 0x7F;
    }

    [Fact]
    public void TheVectorIndexReadsTheStorageWithoutACheck()
    {
        var v = new EnbStdVector<int>();
        v.Insert(0, 1, 7);
        v.Insert(1, 1, 8);
        v.Erase(1, 2);
        Assert.Equal(1, v.Count);
        Assert.Equal(7, v[0]);
        // Past end but inside the storage: what the storage holds (the erased 8).
        Assert.Equal(8, v[1]);
        // Past the storage: the read faults.
        Assert.Throws<IndexOutOfRangeException>(() => v[v.Capacity]);
    }

    [Fact]
    public void TheBaseRenderObjectBodiesAreEmpty()
    {
        var obj = new Plain();
        obj.UpdateObjSpaceBoundingVolumes();
    }

    [Fact]
    public void TheFormatTableIsReadWithoutACheck()
    {
        Assert.Equal(20u, EnbDX8Wrapper.ToD3DFormat(1));
        Assert.Throws<IndexOutOfRangeException>(() => EnbDX8Wrapper.ToD3DFormat(25));
    }
}
