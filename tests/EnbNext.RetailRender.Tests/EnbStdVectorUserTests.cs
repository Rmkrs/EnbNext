namespace EnbNext.RetailRender.Tests;

/// <summary>The std::vector users outside the dazzles: the land's projectors, the caster vector, the environment map's
/// entries.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbStdVectorUserTests
{
    [Fact]
    public void TheProjectorsStorageDoublesAndStaysThroughAClear()
    {
        var land = new EnbLandClass();
        var p = new EnbTexProjectClass();
        var sizes = new List<int>();
        for (int i = 0; i < 5; i++)
        {
            land.AddProjector(p);
            sizes.Add(land.Projectors.Capacity);
        }
        Assert.Equal([1, 2, 4, 4, 8], sizes);
        Assert.Equal(6, p.RefCount);
        land.ClearProjectors();
        // 004788B0 sets the end back only; the slots it released are 0.
        Assert.Equal((0, 8, 1), (land.Projectors.Count, land.Projectors.Capacity, p.RefCount));
        Assert.Null(land.Projectors[0]);
        Assert.Null(land.Projectors[4]);
        land.AddProjector(p);
        Assert.Equal((1, 8), (land.Projectors.Count, land.Projectors.Capacity));
        land.ClearProjectors();
    }

    [Fact]
    public void CastersArePutInFrontOfTheOthersInOneInsert()
    {
        EnbCollectionClass a = new(), b = new();
        var v = new EnbRenderObjRefVector();
        v.Insert(0, 2, a);
        v.Insert(1, 3, b);
        Assert.Equal([a, b, b, b, a], new[] { v[0], v[1], v[2], v[3], v[4] });
        Assert.Equal((3, 4), (a.RefCount, b.RefCount));
        v.Clear();
        Assert.Equal((1, 1, 0), (a.RefCount, b.RefCount, v.Count));
    }

    [Fact]
    public void AnInsertGrowsByTheLargerOfTheCountAndTheNewOnes()
    {
        var v = new EnbStdVector<int>();
        v.Insert(0, 3, 7);
        Assert.Equal(3, v.Capacity);
        v.PushBack(8);
        Assert.Equal(6, v.Capacity);
        v.Insert(1, 9, 1);
        Assert.Equal((13, 13), (v.Count, v.Capacity));
        Assert.Equal([7, 1, 1, 1, 1, 1, 1, 1, 1, 1, 7, 7, 8], v.AsSpan().ToArray());
    }

    [Fact]
    public void DestroyFreesTheEnvironmentMapsEntries()
    {
        var map = new EnbEnvironmentMap();
        for (int i = 0; i < 3; i++) map.Entries.PushBack(new EnbEnvironmentMap.GridEntry { Name = "g" + i });
        Assert.Equal((3, 4), (map.Entries.Count, map.Entries.Capacity));
        var first = map.Entries[0];
        map.Destroy();
        Assert.Equal((0, 0, ""), (map.Entries.Count, map.Entries.Capacity, first.Name));
    }
}
