using System.Numerics;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbGridCullTests
{
    private static EnbCullableClass Box(float x, float extent = 1f)
    {
        var obj = new EnbCullableClass();
        obj.SetCullBox(new EnbAABoxClass { Center = new Vector3(x, 0, 0), Extent = new Vector3(extent) }, true);
        return obj;
    }

    private static EnbFrustumClass Cube()
    {
        var f = new EnbFrustumClass();
        f.Planes[0] = new Vector4(1, 0, 0, 10);
        f.Planes[1] = new Vector4(-1, 0, 0, 10);
        f.Planes[2] = new Vector4(0, 1, 0, 10);
        f.Planes[3] = new Vector4(0, -1, 0, 10);
        f.Planes[4] = new Vector4(0, 0, 1, 10);
        f.Planes[5] = new Vector4(0, 0, -1, 10);
        f.BoundsMin = new Vector3(-10);
        f.BoundsMax = new Vector3(10);
        return f;
    }

    private static List<EnbCullableClass> Collected(EnbCullSystemClass system)
    {
        var list = new List<EnbCullableClass>();
        for (var o = system.GetFirstCollectedObject(); o is not null; o = EnbCullSystemClass.GetNextCollectedObject(o)) list.Add(o);
        return list;
    }

    [Fact]
    public void TheConstructorSplitsTheDefaultBoxIntoSixteenCellsPerAxis()
    {
        var grid = new EnbGridCullSystem();
        Assert.Equal((16, 16, 16), (grid.CellsX, grid.CellsY, grid.CellsZ));
        Assert.Equal(new Vector3(12.5f), grid.CellSize);
        Assert.Equal(new Vector3(0.08f), grid.OneOverCellSize);
        Assert.Equal(new Vector3(-100f), grid.Origin);
        Assert.Equal(15f, grid.MaxObjectExtent);
        Assert.Equal(4096, grid.Cells.Length);
        Assert.Equal(8191, grid.TerminatorWord);
    }

    [Fact]
    public void ObjectsGoToTheCellOfTheirCentreOrOutsideWhenTooBig()
    {
        var grid = new EnbGridCullSystem();
        EnbCullableClass a = Box(0), big = Box(0, 20), far = Box(500);
        grid.AddObject(a);
        grid.AddObject(big);
        grid.AddObject(far);
        Assert.Equal(3, grid.GetObjectCount());
        Assert.Equal((8 * 16 + 8) * 16 + 8, ((EnbGridLinkClass)a.CullLink!).Cell);
        Assert.Equal(-1, ((EnbGridLinkClass)big.CullLink!).Cell);
        Assert.Equal(-1, ((EnbGridLinkClass)far.CullLink!).Cell);
        Assert.Same(far, grid.NoGridList);
        Assert.Equal(2, a.RefCount);
    }

    [Fact]
    public void AFrustumCollectsTheCellsUnderItsBoxThenTheOutsideList()
    {
        var grid = new EnbGridCullSystem();
        EnbCullableClass a = Box(0), c = Box(50), big = Box(0, 20);
        grid.AddObject(a);
        grid.AddObject(c);
        grid.AddObject(big);
        grid.CollectObjects(Cube());
        Assert.Equal([big, a], Collected(grid));

        a.SetCullBox(new EnbAABoxClass { Center = new Vector3(50, 0, 0), Extent = Vector3.One });
        grid.ResetCollection();
        grid.CollectObjects(Cube());
        Assert.Equal([big], Collected(grid));

        grid.RemoveObject(big);
        Assert.Null(big.CullLink);
        Assert.Equal((2, 1), (grid.GetObjectCount(), big.RefCount));
        Assert.Null(grid.NoGridList);
    }

    [Fact]
    public void PointAndBoxQueriesTestEachObjectBox()
    {
        var grid = new EnbGridCullSystem();
        EnbCullableClass a = Box(0), b = Box(5);
        grid.AddObject(a);
        grid.AddObject(b);
        grid.CollectObjects(new Vector3(5.5f, 0, 0));
        Assert.Equal([b], Collected(grid));
        grid.ResetCollection();
        grid.CollectObjects(new EnbAABoxClass { Center = new Vector3(2.5f, 0, 0), Extent = new Vector3(2f) });
        Assert.Equal(2, Collected(grid).Count);
    }

    /// <summary>Each query over an object in a cell and one too big for the cells: apart on one axis is not collected.</summary>
    [Theory]
    [InlineData(1f)]   // in a cell
    [InlineData(20f)]  // on the outside list
    public void AnObjectApartOnAnyAxisIsNotCollected(float extent)
    {
        for (int axis = 0; axis < 3; axis++)
            foreach (bool apart in new[] { false, true })
            {
                var grid = new EnbGridCullSystem();
                var obj = Box(0, extent);
                grid.AddObject(obj);
                Assert.Equal(extent > 15f, ReferenceEquals(grid.NoGridList, obj));
                var centre = Vector3.Zero;
                centre[axis] = extent + (apart ? 2.5f : 1.5f);
                void Same(string query)
                {
                    Assert.True(Collected(grid).Count == (apart ? 0 : 1), $"{query}, axis {axis}, apart {apart}");
                    grid.ResetCollection();
                }
                grid.CollectObjects(new EnbAABoxClass { Center = centre, Extent = new Vector3(2f) });
                Same("box");
                grid.CollectObjects(new EnbOBBoxClass { M11 = 1, M22 = 1, M33 = 1, Center = centre, Extent = new Vector3(2f) });
                Same("turned box");
                centre[axis] = extent + (apart ? 0.5f : -0.5f);
                grid.CollectObjects(centre);
                Same("point");
                // Outside of one plane only, with the cell under the frustum's box.
                var frustum = Cube();
                for (int i = 0; i < 6; i++) frustum.Planes[i].W = 1000;
                frustum.BoundsMin = new Vector3(-50);
                frustum.BoundsMax = new Vector3(50);
                frustum.Planes[axis * 2].W = -extent + (apart ? -0.5f : 0.5f);
                grid.CollectObjects(frustum);
                Same("frustum");
            }
    }

    /// <summary>008D70D0 leaves an object out when a distance is above its extent; a distance that is no number is not.</summary>
    [Fact]
    public void APointThatIsNoNumberIsNotApart()
    {
        var grid = new EnbGridCullSystem();
        var big = Box(0, 20);
        grid.AddObject(big);
        grid.CollectObjects(new Vector3(float.NaN, 0, 0));
        Assert.Equal([big], Collected(grid));
        grid.ResetCollection();
        grid.CollectObjects(new Vector3(float.NaN, 30, 0));
        Assert.Empty(Collected(grid));
    }

    [Fact]
    public void LoadAppliesTheRecordAndPlacesTheObjectsAgain()
    {
        var grid = new EnbGridCullSystem();
        var a = Box(60);
        grid.AddObject(a);
        var record = new byte[0x34];
        float[] floats = [10, 10, 10, 0, 0, 0, 50, 50, 50];
        for (int i = 0; i < floats.Length; i++) BitConverter.TryWriteBytes(record.AsSpan(i * 4), floats[i]);
        for (int i = 9; i < 12; i++) BitConverter.TryWriteBytes(record.AsSpan(i * 4), 2);
        BitConverter.TryWriteBytes(record.AsSpan(48), 15f);
        var bytes = (byte[])[.. ByteFile.Chunk(1, 0x00, 0x00, 0x01, 0x00), .. ByteFile.Chunk(2, record)];
        grid.Load(new EnbChunkLoadClass(new ByteFile(bytes)));
        Assert.Equal((2, 2, 2), (grid.CellsX, grid.CellsY, grid.CellsZ));
        Assert.Equal(new Vector3(0.02f), grid.OneOverCellSize);
        Assert.Equal(8, grid.Cells.Length);
        Assert.Equal(1, ((EnbGridLinkClass)a.CullLink!).Cell);
        Assert.Same(a, grid.Cells[1]);
    }
}
