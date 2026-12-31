namespace EnbNext.RetailRender.Tests;

public sealed class EnbCompositeRenderObjClassTests
{
    private sealed class TestComposite : EnbCompositeRenderObjClass
    {
        public TestComposite() { }
        public TestComposite(TestComposite source) : base(source) { }
        public override EnbRenderObjClass Clone() => new TestComposite(this);
        public override int GetClassId() => -2;
    }

    [Fact]
    public void DefaultHasEmptyNames()
    {
        var composite = new TestComposite();
        Assert.Equal("", composite.Name);
        Assert.Equal("", composite.GetName());
        Assert.Equal("", composite.BaseModelName);
        Assert.Equal((EnbRenderObjBits)0x601, composite.Bits);
    }

    [Fact]
    public void SetNameIsWhatGetNameReturns()
    {
        var composite = new TestComposite();
        composite.SetName("SHIP01");
        Assert.Equal("SHIP01", composite.GetName());
    }

    [Fact]
    public void SetNameNullKeepsTheOldName()
    {
        var composite = new TestComposite();
        composite.SetName("SHIP01");
        composite.SetName(null);
        Assert.Equal("SHIP01", composite.GetName());
    }

    [Fact]
    public void CopyStartsFromDefaultBaseAndCopiesTheName()
    {
        var source = new TestComposite { BaseModelName = "BASE", Bits = (EnbRenderObjBits)0x4601, NativeScreenSize = 0.5f };
        source.SetName("SHIP01");
        source.Transform.M14 = 3;
        var copy = Assert.IsType<TestComposite>(source.Clone());
        Assert.Equal("SHIP01", copy.GetName());
        Assert.Equal("BASE", copy.BaseModelName);
        Assert.Equal((EnbRenderObjBits)0x601, copy.Bits);
        Assert.True(copy.Transform.IsIdentityBits());
        Assert.Equal(1f, copy.NativeScreenSize);
        Assert.Equal(1, copy.RefCount);
    }
}
