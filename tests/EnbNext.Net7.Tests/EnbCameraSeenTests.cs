using System.Numerics;
using EnbNext.Engine;

namespace EnbNext.Net7.Tests;

/// <summary>What no other script of the cameras shows: the picture from behind a gate, on each of its sides, and what a ship that leans does while it warps.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbCameraSeenTests
{
    public static IEnumerable<object[]> Scripts => EnbCameraTestWorld.Names(EnbCameraTraceETests.Trace);

    [Theory]
    [MemberData(nameof(Scripts))]
    public void TheCameraIsWhereRetailHasIt(string script) => EnbCameraTestWorld.Replay(EnbCameraTraceETests.Trace, script);

    /// <summary>The scene is asked without its last word (00796E7D: PUSH 0), so what stands beside the ship and not where the way ends is not in its way.</summary>
    [Fact]
    public void OnTheWayUpOnlyTheEndOfTheWayIsLookedAt()
    {
        using var world = new EnbCameraTestWorld();
        world.Play("obj 9 1 30 0 0 0", "fixed 9 1000 -2000 300 0 0 0 1 0 0 0", "pic 9 ship 0 0 0 0 0 0 1", "run 3 16", "hits 0.5");
        world.Wall!.Own = new() { Center = new Vector3(1000f, -2000f, 300f), Extent = new Vector3(1000f) };
        world.Play("ev 17", "run 1 16");
        Assert.Equal((EnbCameraManager.State.TakeOff, 0), (world.Camera.Current, world.Wall.Casts));
        world.Play("ev 1", "run 1 16", "ev 22", "run 1 16");
        world.Wall.Own = new() { Center = new Vector3(1000f, -2000f, 300f), Extent = new Vector3(10000f) };
        world.Wall.Casts = 0; // the camera behind the ship looked too
        world.Play("ev 17", "run 1 16");
        Assert.Equal((EnbCameraManager.State.TakeOff, 10), (world.Camera.Current, world.Wall.Casts));
    }
}
