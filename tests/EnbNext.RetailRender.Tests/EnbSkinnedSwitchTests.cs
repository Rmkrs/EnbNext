using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>A skinned mesh whose container is an animated object deforms by that object's posed HTree: 0093EF80 asks
/// the container's vt+0xCC (0098BDC0: +0xC0) and the skin container (009797A0) writes the deformed vertices (00958B90
/// / 008D3260) into the dynamic buffer; the pose comes from the animation (009C5DD0).</summary>
[Collection("RetailRenderStatics")]
public sealed unsafe class EnbSkinnedSwitchTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly EnbDX8Wrapper _dx8 = new(new RecordingDX8Device()) { Caps = TestCaps.Make(), TextureClock = 1000 };

    public EnbSkinnedSwitchTests()
    {
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8 };
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbAnimationEventTable.Shutdown();
        EnbAnimationEventTable.Hook = null;
    }

    public void Dispose()
    {
        EnbW3DAssetManager.Instance = _saved;
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbAnimationEventTable.Shutdown();
    }

    private sealed class Animatable : EnbAnimatable3DObjClass
    {
        public Animatable() : base("")
        {
            var root = EnbTestPivot.Of(HTree, 0);
            HTree!.SetPivots([root, new EnbTestPivot { Name = "ARM", Index = 1, Parent = root }]);
        }
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => -3;
        public override void UpdateSubObjectTransforms() => UpdateHierarchy();
    }

    private static EnbMotionChannelClass* Channel(params ReadOnlySpan<float> data) => EnbTestChannels.Motion(0, 1, 0, data);

    // 11 frames; pivot 1 (ARM) moves x = frame.
    private static EnbHRawAnimClass Anim() => new EnbHRawAnimClass { Name = "SHIP.FLEX", NumFrames = 11, NumPivots = 2, FrameRate = 10f }
        .With(new EnbNodeMotionStruct(), new EnbNodeMotionStruct { X = Channel(0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10) });

    // Vertices 0 and 1 on the root, vertex 2 on ARM.
    private static EnbMeshModelClass Skin()
    {
        var model = new EnbMeshModelClass
        {
            VertexCount = 3, PolygonCount = 1, PolygonIndices = [0, 1, 2],
            Positions = [Vector3.Zero, Vector3.UnitX, Vector3.UnitY], Normals = [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ],
            VertexInfluences = [0, 0, 1], Bits = EnbMeshModelBits.Skin,
        };
        model.CurrentMaterial.UVArrays[0] = [Vector2.Zero, Vector2.UnitX, Vector2.UnitY];
        return model;
    }

    private float[] DrawAt(Animatable obj, float frame)
    {
        obj.SetAnimation(Anim(), frame, 0);
        obj.UpdateHierarchy();
        var renderer = new EnbMeshRenderer(_dx8);
        var mesh = new EnbMeshClass { Model = Skin(), Container = obj };
        var ri73_25 = new EnbRenderInfoClass(new EnbCameraClass());
        mesh.Render(ref ri73_25, renderer, false);
        RetailCallerFlush.Flush(renderer);
        var bytes = ((RecordingDX8Device.Buffer)EnbDynamicVBAccess.GpuBuffer!.DeviceBuffer!).Lock(0, 0, 0).ToArray();
        int v = mesh.BaseVertex + 2;
        return [BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(v * 0x2C)),
            BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(v * 0x2C + 4)),
            BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(v * 0x2C + 8))];
    }

    [Fact]
    public void TheContainersVtCCIsItsHTree()
    {
        var obj = new Animatable();
        Assert.Same(obj.HTree, obj.GetHTree());
    }

    [Fact]
    public void TheSkinnedVertexFollowsTheAnimatedPivotFrameByFrame()
    {
        var obj = new Animatable();
        // Frame 3: ARM at x = 3 (identity rotation), so vertex 2 (0, 1, 0) lands at (3, 1, 0).
        Assert.Equal([3f, 1f, 0f], DrawAt(obj, 3f));
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        // Frame 7: (7, 1, 0).
        Assert.Equal([7f, 1f, 0f], DrawAt(obj, 7f));
    }
}
