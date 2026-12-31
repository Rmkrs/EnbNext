using System.Numerics;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbCullableTests
{
    private sealed class CountingSystem : EnbCullSystemClass
    {
        public readonly List<EnbCullableClass> Updated = [];
        public override void UpdateCulling(EnbCullableClass obj) => Updated.Add(obj);
    }

    [Fact]
    public void ANewCullableHasTheUnitBoxAndNoLink()
    {
        var obj = new EnbCullableClass();
        Assert.Equal((1, Vector3.Zero, Vector3.One), (obj.RefCount, obj.CullBox.Center, obj.CullBox.Extent));
        Assert.Null(obj.CullLink);
        Assert.Null(obj.NextCollected);
    }

    [Fact]
    public void SetCullBoxAsksTheLinkedSystemUnlessJustLoaded()
    {
        var system = new CountingSystem();
        var obj = new EnbCullableClass();
        var box = new EnbAABoxClass { Center = new Vector3(1, 2, 3), Extent = new Vector3(4, 5, 6) };
        obj.SetCullBox(box);
        Assert.Empty(system.Updated);
        obj.CullLink = new EnbCullLinkClass();
        obj.SetCullBox(box);
        Assert.Empty(system.Updated);
        obj.CullLink.System = system;
        obj.SetCullBox(box, true);
        Assert.Empty(system.Updated);
        obj.SetCullBox(box);
        Assert.Equal([obj], system.Updated);
        Assert.Equal(new Vector3(4, 5, 6), obj.CullBox.Extent);
    }

    [Fact]
    public void TheCollectionWalksThroughTheNextLinks()
    {
        var system = new CountingSystem();
        var a = new EnbCullableClass();
        var b = new EnbCullableClass();
        a.NextCollected = b;
        system.CollectionHead = a;
        Assert.Same(a, system.GetFirstCollectedObject());
        Assert.Same(b, EnbCullSystemClass.GetNextCollectedObject(a));
        Assert.Null(EnbCullSystemClass.GetNextCollectedObject(b));
        Assert.Null(EnbCullSystemClass.GetNextCollectedObject(null));
        system.ResetCollection();
        Assert.Null(system.GetFirstCollectedObject());
    }
}
