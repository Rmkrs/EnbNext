using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbContainerAddModelTests
{
    private static EnbMeshModelClass Quad(float shift)
    {
        var model = new EnbMeshModelClass
        {
            VertexCount = 4, PolygonCount = 2, PolygonIndices = [0, 1, 2, 2, 1, 3],
            Positions = [new(shift, 0, 0), new(shift + 1, 0, 0), new(shift, 1, 0), new(shift + 1, 1, 0)],
            Normals = [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ],
        };
        model.CurrentMaterial.UVArrays[0] = [new(0, 0), new(1, 0), new(0, 1), new(1, 1)];
        return model;
    }

    private static float Float(ReadOnlySpan<byte> bytes, int at) => BinaryPrimitives.ReadSingleLittleEndian(bytes.Slice(at));

    [Fact]
    public void FillsTheVerticesAtTheLayoutOffsets()
    {
        var device = new RecordingDX8Device();
        var container = new EnbRigidContainer(0x112, false);
        container.AddModel(Quad(5), new EnbDX8Wrapper(device) { Caps = TestCaps.Make() }, false, 1);
        Assert.Equal(["CreateVertexBuffer", "CreateIndexBuffer"], device.Calls);
        Assert.Equal(4000, container.SharedVertexBuffer!.VertexCount);
        Assert.Equal(4, container.UsedVertices);
        var bytes = container.SharedVertexBuffer.DeviceBuffer!.Lock(0, 0, 0);
        // Vertex 3: position (6, 1, 0), normal (0, 0, 1), UV (1, 1), stride 32.
        Assert.Equal(6f, Float(bytes, 3 * 32)); Assert.Equal(1f, Float(bytes, 3 * 32 + 4)); Assert.Equal(0f, Float(bytes, 3 * 32 + 8));
        Assert.Equal(1f, Float(bytes, 3 * 32 + 20));
        Assert.Equal(1f, Float(bytes, 3 * 32 + 24)); Assert.Equal(1f, Float(bytes, 3 * 32 + 28));
    }

    [Fact]
    public void ASecondModelStartsAfterTheFirst()
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        var container = new EnbRigidContainer(0x112, false);
        container.AddModel(Quad(0), dx8, false, 1);
        var second = Quad(10);
        container.AddModel(second, dx8, false, 1);
        Assert.Equal(8, container.UsedVertices);
        var record = container.Categories(0).Items()[0].Ranges().Items()[1];
        Assert.Same(second, record.Model);
        Assert.Equal(4, record.VertexBase);
        Assert.Equal(10f, Float(container.SharedVertexBuffer!.DeviceBuffer!.Lock(0, 0, 0), 4 * 32));
    }

    [Fact]
    public void MissingColoursAreWhite()
    {
        var container = new EnbRigidContainer(0x152, false);
        container.AddModel(Quad(0), new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() }, false, 1);
        var bytes = container.SharedVertexBuffer!.DeviceBuffer!.Lock(0, 0, 0);
        Assert.Equal(0xFFFFFFFFu, BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(container.SharedVertexBuffer.Layout.DiffuseOffset)));
    }

    [Fact]
    public void CheckModelFitsUntilTheIndexBufferIsFull()
    {
        var container = new EnbRigidContainer(0x112, false);
        Assert.True(container.CheckModelFits(Quad(0)));
        container.AddModel(Quad(0), new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() }, false, 1);
        Assert.True(container.CheckModelFits(Quad(0)));
        container.UsedIndices = 12000 - 3;
        Assert.False(container.CheckModelFits(Quad(0)));
    }
}
