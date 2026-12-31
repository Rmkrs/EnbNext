using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>007511A0's client half: the avatar map +0x1394 rebuilt.</summary>
public sealed class EnbClientAvatarMapTests
{
    [Fact]
    public void ANodeWithoutAnObjectIsDroppedAndNotRecreated()
    {
        var map = new EnbClientAvatarMap();
        map.Set(7, null);
        map.Rebuild(0, null);
        Assert.Null(map.Begin());
        Assert.Equal(0, map.Count);
    }

    // Each object is released and the map cleared before CreateAndCacheAvatar recreates each from its saved copy.
    [Fact]
    public void ObjectsAreReleasedAndRecreatedFromTheirCopies()
    {
        var map = new EnbClientAvatarMap();
        var data = new EnbClientAvatarData();
        data.Bytes[0xD] = 2;
        var a = new EnbClientAvatarObject(data, 0, 0, null);
        var b = new EnbClientAvatarObject(data, 0, 0, null);
        a.AddRef();
        b.AddRef();
        map.Set(3, a);
        map.Set(9, b);
        map.Rebuild(0, null);
        Assert.Equal(2, map.Count);
        Assert.NotSame(a, map.Find(3)!.Avatar);
        Assert.NotSame(b, map.Find(9)!.Avatar);
        Assert.Equal(1, a.RefCount);
        Assert.Equal(1, b.RefCount);
    }

}
