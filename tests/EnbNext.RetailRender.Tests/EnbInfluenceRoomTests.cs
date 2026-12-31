namespace EnbNext.RetailRender.Tests;

/// <summary>The influence object's rooms (004061A4's room steps, 00990240, 007E9260).</summary>
public sealed class EnbInfluenceRoomTests
{
    [Fact]
    public void ARoomStartsWithAnEmptyNamedCollection()
    {
        var room = EnbInfluenceRoom.Create(3);
        var collection = Assert.IsType<EnbCollectionClass>(room.RenderObject);
        Assert.Equal("Room03", collection.GetName());
        Assert.Equal(0x17, collection.GetClassId());
        Assert.Equal(0, collection.GetNumSubObjects());
        Assert.Equal(default, collection.BoundBox);
        Assert.Equal(default, collection.BoundSphere);
        Assert.Null(room.BoundaryMesh);
        Assert.False(room.LeaveAnswer);
        Assert.Null(room.CullLink);
        Assert.Equal(1, room.RefCount);
        Assert.Equal("Room12", ((EnbCollectionClass)EnbInfluenceRoom.Create(12).RenderObject!).GetName());
    }

    [Fact]
    public void ACollectionIsWrappedInAnHLodOnceAndTheRoomReleasesWhatItHolds()
    {
        var room = EnbInfluenceRoom.Create(0);
        var collection = (EnbCollectionClass)room.RenderObject!;
        room.WrapInHLod();
        var hlod = Assert.IsType<EnbHLodClass>(room.RenderObject);
        Assert.Equal(0x19, hlod.GetClassId());
        Assert.Equal("Room00", hlod.GetName());
        Assert.Equal(1, collection.RefCount); // the HLOD's reference; the room's own was released
        room.WrapInHLod();
        Assert.Same(hlod, room.RenderObject);

        var mesh = new EnbCollectionClass();
        room.SetBoundaryMesh(mesh);
        Assert.Same(mesh, room.BoundaryMesh);
        Assert.Equal(2, mesh.RefCount);

        hlod.AddRef();
        room.ReleaseRef();
        Assert.Null(room.RenderObject);
        Assert.Null(room.BoundaryMesh);
        Assert.Equal(1, hlod.RefCount);
        Assert.Equal(1, mesh.RefCount);
    }
}
