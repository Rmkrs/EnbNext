using EnbNext.Engine;
using EnbNext.RetailMath;

namespace EnbNext.Net7.Tests;

/// <summary>The dynamic object inside the client object of type 0x18 (0044AC70, 0070DBC0).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbDynamicObjectTests
{
    [Fact]
    public void ItsRadiusIsTheObjects()
    {
        var obj = new EnbClientGameObjectType18();
        obj.SetRadius(12.5f);
        Assert.Equal((12.5f, 12.5f), (obj.ProximityRadius, obj.Radius));
        obj.Destroy();
    }

    // How many blocks of the retail heap making an object takes; other tests use the heap too, so the middle one of many rounds counts.
    private static long Blocks(Func<EnbClientGameObject> make, bool destroy)
    {
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        long[] taken = new long[41];
        for (int i = 0; i < taken.Length; i++)
        {
            long before = heap->GetUsedBlocks();
            var obj = make();
            if (destroy) obj.Destroy();
            taken[i] = heap->GetUsedBlocks() - before;
            if (!destroy) obj.Destroy();
        }
        Array.Sort(taken);
        return taken[taken.Length / 2];
    }

    [Fact]
    public void ItHasNoProximityObjectAndLeavesNothing()
    {
        // Retail takes 11 blocks more here, which nothing ever asks; the port leaves them out on purpose.
        Assert.Equal(Blocks(() => new EnbClientGameObject(), false), Blocks(() => new EnbClientGameObjectType18(), false));
        Assert.Equal(0, Blocks(() => new EnbClientGameObjectType18(), true));
    }

    [Fact]
    public void TheType18RadiusAlsoSetsItsProximityRadius()
    {
        var go = new EnbClientGameObjectType18 { ObjectId = 1, ObjectType = 0x18 };
        go.SetRadius(12.5f);
        Assert.Equal(12.5f, go.ProximityRadius);
        Assert.Equal(12.5f, go.Radius);
    }
}
