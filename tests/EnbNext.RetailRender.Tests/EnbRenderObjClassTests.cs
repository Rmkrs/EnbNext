using System.Numerics;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbRenderObjClassTests
{
    private sealed class Scene : EnbRefCountClass, IEnbSceneClass
    {
        public void AddRenderObject(EnbRenderObjClass obj) { }
        public void RemoveRenderObject(EnbRenderObjClass obj) { }
        public void Register(object obj, int type) { }
        public void Unregister(object obj, int type) { }
        /// <summary>vt+0x44: a test scene that sees every point.</summary>
        public float ComputePointVisibility(ref EnbRenderInfoClass rinfo, System.Numerics.Vector3 point) => 1f;
    }

    [Fact]
    public void DefaultConstructorWritesRetailValues()
    {
        var obj = new TestRenderObjClass();
        Assert.Equal(1, obj.RefCount);
        Assert.Equal((EnbRenderObjBits)0x601, obj.Bits);
        Assert.True(obj.Transform.IsIdentityBits());
        Assert.False(obj.TransformIsIdentity);
        Assert.Equal(Vector3.Zero, obj.Sphere.Center); Assert.Equal(1f, obj.Sphere.Radius);
        Assert.Equal(Vector3.Zero, obj.Box.Center); Assert.Equal(Vector3.One, obj.Box.Extent);
        Assert.Equal(1f, obj.NativeScreenSize);
        Assert.Null(obj.Scene); Assert.Null(obj.Container); Assert.Null(obj.UserData); Assert.Null(obj.Hook);
    }

    [Fact]
    public void CopyKeepsStateAndClearsThePointers()
    {
        var source = new TestRenderObjClass
        {
            RefCount = 3,
            Bits = EnbRenderObjBits.Translucent | EnbRenderObjBits.BoundsValid,
            Sphere = new EnbSphereClass { Center = new Vector3(1, 2, 3), Radius = 4 },
            Box = new EnbAABoxClass { Center = Vector3.UnitX, Extent = new Vector3(2) },
            NativeScreenSize = 0.5f,
            TransformIsIdentity = true,
            Scene = new Scene(),
            UserData = "data",
            Hook = new EnbRecordingRenderHook([]),
        };
        source.Container = new TestRenderObjClass();
        source.Transform.M14 = 9;
        var copy = Assert.IsType<TestRenderObjClass>(source.Clone());
        Assert.Equal(1, copy.RefCount);
        Assert.Equal(source.Bits, copy.Bits);
        Assert.Equal(9f, copy.Transform.M14);
        Assert.Equal(source.Sphere, copy.Sphere);
        Assert.Equal(source.Box, copy.Box);
        Assert.Equal(0.5f, copy.NativeScreenSize);
        Assert.True(copy.TransformIsIdentity);
        Assert.Null(copy.Scene); Assert.Null(copy.Container); Assert.Null(copy.UserData); Assert.Null(copy.Hook);
        Assert.Equal(-1, copy.GetClassId());
    }
}
