namespace EnbNext.RetailRender.Tests;

public sealed class EnbRenderObjClassSubObjectTests
{
    [Fact]
    public void BaseIsUnnamedWithoutSubObjects()
    {
        var obj = new TestRenderObjClass();
        Assert.Equal("UNNAMED", obj.GetName());
        Assert.Equal(0, obj.GetNumSubObjects());
        Assert.Null(obj.GetSubObject(0));
        Assert.Null(obj.GetSubObjectByName("UNNAMED"));
    }

    [Fact]
    public void WholeNameFirstThenThePartAfterTheFirstDot()
    {
        var hull = new TestRenderObjClass { Name = "SHIP01.HULL" };
        var turret = new TestRenderObjClass { Name = "TURRET" };
        var obj = new TestRenderObjClass { SubObjects = [hull, turret] };
        Assert.Same(hull, obj.GetSubObjectByName("ship01.hull"));
        Assert.Same(hull, obj.GetSubObjectByName("hull"));
        Assert.Same(turret, obj.GetSubObjectByName("TURRET"));
        Assert.Null(obj.GetSubObjectByName("X.TURRET"));
    }

    [Fact]
    public void FirstPassWinsOverAnEarlierSecondPassMatch()
    {
        var dotted = new TestRenderObjClass { Name = "A.HULL" };
        var plain = new TestRenderObjClass { Name = "HULL" };
        var obj = new TestRenderObjClass { SubObjects = [dotted, plain] };
        Assert.Same(plain, obj.GetSubObjectByName("hull"));
    }
}
