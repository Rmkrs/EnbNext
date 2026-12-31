using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>The dynamic mesh model 009750B0 (EnbRender2DClass) on the geometry base 0092A0A0
/// (EnbMeshGeometryClass): constructor, bounds over the counts in use, reset and Render 00975480's draws.</summary>
// The dynamic buffers and their cursors are process globals, as in retail.
[Collection("RetailRenderStatics")]
public sealed class EnbRender2DClassTests
{
    private static (EnbDX8Wrapper Dx8, RecordingDX8Device Device) Fresh()
    {
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbDynamicIBAccess.GpuBuffer = null;
        EnbDynamicIBAccess.GpuCapacity = 5000;
        EnbDynamicIBAccess.GpuCursor = 0;
        EnbDynamicIBAccess.GpuInUse = false;
        EnbDynamicIBAccess.StagingBuffer = null;
        EnbDynamicIBAccess.StagingCapacity = 0;
        EnbDynamicIBAccess.StagingCursor = 0;
        var device = new RecordingDX8Device();
        return (new EnbDX8Wrapper(device) { Caps = TestCaps.Make() }, device);
    }

    [Fact]
    public void TheConstructorSizesTheGeometryAndTheDescription()
    {
        var model = new EnbRender2DClass(4, 6);
        Assert.Equal(4, model.PolygonCount);
        Assert.Equal(6, model.VertexCount);
        Assert.Equal(12, model.PolygonIndices!.Length);
        Assert.Equal(6, model.Positions!.Length);
        Assert.Equal(0, model.DynamicPolygonCount);
        Assert.Equal(0, model.DynamicVertexCount);
        Assert.Equal(4, model.Material!.PolygonCount);
        Assert.Equal(6, model.Material.VertexCount);
        Assert.False(model.MaterialInfo.IsNull);
        // 0092A0A0's box and sphere.
        Assert.Equal(Vector3.One, model.BoxMax);
        Assert.Equal(1f, model.SphereRadius);
    }

    [Fact]
    public void BoundsCoverOnlyTheVerticesInUseAndRestoreTheCapacities()
    {
        var model = new EnbRender2DClass(4, 6);
        model.Positions![0] = new Vector3(-1f, 2f, 0f);
        model.Positions[1] = new Vector3(3f, -2f, 4f);
        model.Positions[2] = new Vector3(100f, 100f, 100f);
        model.DynamicVertexCount = 2;
        model.DynamicPolygonCount = 1;
        model.ComputeDynamicBounds(null);
        Assert.Equal(new Vector3(-1f, -2f, 0f), model.BoxMin);
        Assert.Equal(new Vector3(3f, 2f, 4f), model.BoxMax);
        Assert.Equal(new Vector3(1f, 0f, 2f), model.SphereCenter);
        float sum = 2f * 2f + 2f * 2f;
        sum += 2f * 2f;
        Assert.Equal(MathF.Sqrt(sum) * 1.00001f, model.SphereRadius);
        Assert.Equal(6, model.VertexCount);
        Assert.Equal(4, model.PolygonCount);
    }

    [Fact]
    public void ResetEmptiesTheCountsInUseAndKeepsTheCapacities()
    {
        var model = new EnbRender2DClass(4, 6);
        model.DynamicPolygonCount = 3;
        model.DynamicVertexCount = 5;
        var oldInfo = model.MaterialInfo;
        oldInfo.AddRef(); // else the new one may lie in the same block
        model.Reset();
        Assert.Equal(0, model.DynamicPolygonCount);
        Assert.Equal(0, model.DynamicVertexCount);
        Assert.Equal(4, model.PolygonCount);
        Assert.Equal(1, model.Material!.PassCount);
        Assert.True(oldInfo != model.MaterialInfo);
        Assert.Equal(1, oldInfo.RefCount);
        oldInfo.ReleaseRef();
    }

    private static EnbRender2DClass ThreeTriangles()
    {
        var model = new EnbRender2DClass(4, 6);
        for (int i = 0; i < 6; i++) model.Positions![i] = new Vector3(i, i * 2, i * 3);
        ushort[] tris = [0, 1, 2, 1, 2, 3, 3, 4, 5];
        tris.CopyTo(model.PolygonIndices.Span);
        model.DynamicPolygonCount = 3;
        model.DynamicVertexCount = 6;
        model.Material!.PassCount = 1;
        return model;
    }

    private static string[] Draws(RecordingDX8Device device)
        => device.Calls.Where(call => call.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal)).ToArray();

    [Fact]
    public void WithoutPerPolygonArraysOneDrawCoversEverything()
    {
        var (dx8, device) = Fresh();
        ThreeTriangles().Render(dx8);
        Assert.Equal(["DrawIndexedPrimitive 4 0 6 0 3"], Draws(device));
        var vertices = ((RecordingDX8Device.Buffer)EnbDynamicVBAccess.GpuBuffer!.DeviceBuffer!).Bytes;
        Assert.Equal(1f, BinaryPrimitives.ReadSingleLittleEndian(vertices.AsSpan(EnbRender2DClass.Stride)));
        Assert.Equal(6f, BinaryPrimitives.ReadSingleLittleEndian(vertices.AsSpan(2 * EnbRender2DClass.Stride + 8)));
        Assert.Equal(0xFFFFFFFFu, BinaryPrimitives.ReadUInt32LittleEndian(vertices.AsSpan(0x18)));
        Assert.Equal(0f, BinaryPrimitives.ReadSingleLittleEndian(vertices.AsSpan(0x1C)));
    }

    [Fact]
    public void AShaderChangeEndsARunWithItsVertexRange()
    {
        var (dx8, device) = Fresh();
        var model = ThreeTriangles();
        model.Material!.PolygonShaders[0] = [0x10u, 0x10u, 0x20u, 0u];
        model.Render(dx8);
        Assert.Equal(["DrawIndexedPrimitive 4 0 4 0 2", "DrawIndexedPrimitive 4 3 3 6 1"], Draws(device));
    }

    [Fact]
    public void AVertexMaterialChangeIsTestedAtEachPolygonsFirstVertex()
    {
        var (dx8, device) = Fresh();
        var model = ThreeTriangles();
        var a = new EnbVertexMaterialClass();
        var b = new EnbVertexMaterialClass();
        // Polygons start at vertices 0, 1, 3: 0 and 1 share a, 3 has b.
        model.Material!.PolygonVertexMaterials[0] = EnbRefPointerArray.Create<EnbVertexMaterialClass>([a, a, b, b, a, a]);
        model.Render(dx8);
        Assert.Equal(["DrawIndexedPrimitive 4 0 4 0 2", "DrawIndexedPrimitive 4 3 3 6 1"], Draws(device));
    }
}
