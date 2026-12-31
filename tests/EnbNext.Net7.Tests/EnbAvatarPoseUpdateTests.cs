using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The avatar update's waypoint follow 00788900 (with 00784F20, 0078A5D0 / 0078A730 and 00447C40) and the
/// timed swap 007897D0.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbAvatarPoseUpdateTests : IDisposable
{
    private readonly EnbW3DAssetManager? _savedAssets = EnbW3DAssetManager.Instance;
    private readonly EnbDX8Wrapper _dx8 = EnbMainViewOptionsApplyTests.Dx8();

    public EnbAvatarPoseUpdateTests() => EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8 };

    public void Dispose() => EnbW3DAssetManager.Instance = _savedAssets;

    private static EnbClientAvatarObject Make()
    {
        var data = new EnbClientAvatarData();
        data.Bytes[0xD] = 2;
        return new EnbClientAvatarObject(data, 0, 1, null);
    }

    private static float[] Waypoint(float x, float y, float z, float c1 = 0f)
        => [1f, c1, 0f, x, 0f, 1f, 0f, y, 0f, 0f, 1f, z];

    private static void Add(EnbClientAvatarObject obj, float[] p) => obj.AddToWay(System.Runtime.InteropServices.MemoryMarshal.Cast<float, EnbMatrix3D>(p)[0], false);

    [Fact]
    public void RequestStandSetsState2OnlyOnce()
    {
        var obj = Make();
        obj.F20C = 1; obj.F208 = 3; obj.F214 = 0;
        obj.RequestStand();
        Assert.Equal((0, 2, 1), (obj.F208, obj.F20C, (int)obj.F214));
        obj.F208 = 3; obj.F214 = 0;
        obj.RequestStand();
        Assert.Equal((3, 0), (obj.F208, (int)obj.F214));
    }

    [Fact]
    public void NoWaypointsChangeNothing()
    {
        var obj = Make();
        obj.F2F8 = 0x55;
        obj.FollowWaypoints();
        Assert.Equal(0x55, obj.F2F8);
    }

    [Fact]
    public void AFarWaypointStraightAheadWalksForward()
    {
        var obj = Make();
        Add(obj, Waypoint(20f, 0f, 0f));
        obj.FollowWaypoints();
        Assert.Equal(1 | 4, obj.F2F8);
        Assert.Equal(0f, obj.F2FC);
        Assert.Equal(1, obj.Way318.Count);
    }

    [Fact]
    public void AFarWaypointToTheSideTurnsWithoutWalking()
    {
        var obj = Make();
        Add(obj, Waypoint(0f, 20f, 0f));
        obj.F2F8 = 0x30;
        obj.FollowWaypoints();
        float r = EnbCollisionMath.InvSqrt(0f * 0f + 20f * 20f + 0f * 0f);
        float side = 0f * r * 0f + 20f * r * 1f + 0f * (r * 0f);
        Assert.Equal(0x30 | 4, obj.F2F8);
        Assert.Equal(Math.Abs(side), obj.F2FC);
    }

    [Fact]
    public void ANearWaypointBehindTurnsAroundOnTheSpot()
    {
        var obj = Make();
        Add(obj, Waypoint(-5f, 0f, 0f));
        obj.F2F8 = 1;
        obj.FollowWaypoints();
        Assert.Equal(2 | 8, obj.F2F8);
        Assert.Equal(0f, obj.F2FC);
    }

    [Fact]
    public void TheLastWaypointReachedAndFacedIsDropped()
    {
        var obj = Make();
        obj.F20C = 1;
        obj.F2F8 = 0xFF | 0x10000;
        Add(obj, Waypoint(1f, 0f, 0f));
        obj.FollowWaypoints();
        Assert.Equal(0xFF & 0xFFFC & 0xFFF3, obj.F2F8);
        Assert.Equal(0, obj.Way318.Count);
        Assert.True(obj.Way318.Head == obj.Way318.First);
        Assert.Equal((0, 2, 1), (obj.F208, obj.F20C, (int)obj.F214));
    }

    [Fact]
    public void TheLastWaypointReachedButNotFacedTurnsTowardItsHeading()
    {
        var obj = Make();
        Add(obj, Waypoint(1f, 0f, 0f, 0.5f));
        obj.FollowWaypoints();
        Assert.Equal(8, obj.F2F8);
        Assert.Equal(0.5f, obj.F2FC);
        Assert.Equal(1, obj.Way318.Count);
        obj.ClearWay(false);
        Add(obj, Waypoint(1f, 0f, 0f, -0.5f));
        obj.FollowWaypoints();
        Assert.Equal(4, obj.F2F8);
    }

    [Fact]
    public void PassedWaypointsArePoppedUntilAFarOne()
    {
        var obj = Make();
        Add(obj, Waypoint(1f, 0f, 0f));
        Add(obj, Waypoint(2f, 0f, 0f));
        var far = Waypoint(30f, 0f, 0f);
        Add(obj, far);
        obj.FollowWaypoints();
        Assert.Equal(1, obj.Way318.Count);
        Assert.Equal(30f, obj.Way318.First->Value.At[3]);
        Assert.True(obj.Way318.Head == obj.Way318.Head->Previous->Next);
    }

    [Fact]
    public void TheSwapObjectAloneIsDroppedAtOnce()
    {
        var obj = Make();
        var swap = new EnbNullRenderObjClass("S");
        obj.F380 = 1;
        obj.F370 = swap;
        obj.F37C = 5f;
        obj.UpdateTimedSwap();
        Assert.True(swap.Freed);
        Assert.Null(obj.F370);
        Assert.Equal((0, -100f, 0f), (obj.F380, obj.F378, obj.F37C));
    }

    [Fact]
    public void TheSwapCountsDownHidesThenDropsBoth()
    {
        var obj = Make();
        var swap = new EnbNullRenderObjClass("S");
        var other = new EnbNullRenderObjClass("O");
        var body = new EnbNullRenderObjClass("B");
        var head = new EnbNullRenderObjClass("H");
        obj.F2BC = body; obj.F2B8 = head;
        obj.F380 = 1; obj.F370 = swap; obj.F374 = other;
        obj.F37C = 1f; obj.F378 = 0.5f;
        _dx8.PreviousTextureClock = 1000; _dx8.TextureClock = 1600;
        obj.UpdateTimedSwap();
        float left = 1f - (float)(600.0 * 0.001f);
        Assert.Equal(left, obj.F37C);
        Assert.Equal(-100f, obj.F378);
        Assert.True(body.IsHidden());
        Assert.True(head.IsHidden());
        Assert.Same(swap, obj.F370);
        obj.UpdateTimedSwap();
        Assert.True(swap.Freed);
        Assert.True(other.Freed);
        Assert.Null(obj.F370);
        Assert.Null(obj.F374);
        Assert.Equal((0, -100f, 0f), (obj.F380, obj.F378, obj.F37C));
    }

    [Fact]
    public void Mode2ShowsTheModels()
    {
        var obj = Make();
        var body = new EnbNullRenderObjClass("B");
        body.SetHidden(true);
        obj.F2BC = body;
        obj.F380 = 2; obj.F370 = new EnbNullRenderObjClass("S"); obj.F374 = new EnbNullRenderObjClass("O");
        obj.F37C = 10f; obj.F378 = 20f;
        _dx8.PreviousTextureClock = 0; _dx8.TextureClock = 100;
        obj.UpdateTimedSwap();
        Assert.False(body.IsHidden());
        Assert.Equal(2, obj.F380);
    }
}
