using System.Numerics;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbMeshDrainTests
{
    private static (RecordingDX8Device Device, EnbDX8Wrapper Dx8, EnbRigidContainer Container, CategoryView Category, RangeView Record) Scene()
    {
        var device = new RecordingDX8Device();
        var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        var container = new EnbRigidContainer(0x112, false)
        {
            SharedVertexBuffer = EnbVertexBufferClass.CreateStatic(dx8, 0x112, 8, 0),
            SharedIndexBuffer = EnbIndexBufferClass.CreateDevice(dx8, 12, 0),
            PassCount = 1,
        };
        var category = new CategoryView(container, null, null, 0, null, 0);
        var record = new RangeView(6, new EnbMeshModelClass(), category, 2, 3, false) { MinVertex = 0, VertexSpan = 4 };
        device.Calls.Clear();
        return (device, dx8, container, category, record);
    }

    private static EnbMeshClass MeshAt(EnbMeshModelClass model, float x)
    {
        var mesh = new EnbMeshClass { Model = model };
        mesh.SetPosition(new Vector3(x, 0, 0));
        return mesh;
    }

    [Fact]
    public void TasksDrawNewestFirstWithTheirTransforms()
    {
        var (device, dx8, container, category, record) = Scene();
        int free = EnbPolyTaskPool.FreeCount, capacity = EnbPolyTaskPool.Capacity;
        foreach (float x in new[] { 1f, 2f, 3f }) category.EnqueueTask(record, MeshAt(record.Model, x));
        var renderer = new EnbMeshRenderer(dx8);
        renderer.FvfGroups.Add(MultiListTestExtensions.ListOf(container));
        RetailCallerFlush.Flush(renderer);
        Assert.Equal([3f, 2f, 1f], device.Transforms.Select(m => m.M41));
        Assert.All(device.Transforms, m => Assert.Equal(1f, m.M44));
        Assert.Equal(["DrawIndexedPrimitive 4 0 4 3 2", "DrawIndexedPrimitive 4 0 4 3 2", "DrawIndexedPrimitive 4 0 4 3 2"],
            device.Calls.Where(call => call.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal)));
        Assert.Null(category.TaskHead);
        Assert.Empty(container.Frame(0).Items());
        Assert.False(container.HasWork);
        Assert.Equal(free + (EnbPolyTaskPool.Capacity - capacity), EnbPolyTaskPool.FreeCount);
    }

    [Fact]
    public void IdentityMeshesTakeTheIdentityWorld()
    {
        var (device, dx8, container, category, record) = Scene();
        var mesh = new EnbMeshClass { Model = record.Model };
        mesh.SetTransform(EnbMatrix3D.Identity);
        category.EnqueueTask(record, mesh);
        container.Render(dx8, false);
        Assert.Single(device.Transforms);
        Assert.Equal(Matrix4x4.Identity, device.Transforms[0]);
    }

    [Fact]
    public void AContainerWithoutWorkMakesNoCall()
    {
        var (device, dx8, container, _, _) = Scene();
        container.Render(dx8, false);
        Assert.Empty(device.Calls);
    }

    [Fact]
    public void StripsDrawCountMinusTwo()
    {
        var (device, dx8, container, category, _) = Scene();
        var strip = new RangeView(6, new EnbMeshModelClass(), category, 0, 0, true) { MinVertex = 1, VertexSpan = 5 };
        category.EnqueueTask(strip, MeshAt(strip.Model, 1));
        container.Render(dx8, false);
        Assert.Equal("DrawIndexedPrimitive 5 1 5 0 4", device.Calls.Last(call => call.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal)));
    }
}
