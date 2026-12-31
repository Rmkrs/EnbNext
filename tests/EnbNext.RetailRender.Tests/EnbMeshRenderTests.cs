using System.Numerics;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbMeshRenderTests
{
    private static EnbMeshModelClass Triangle()
    {
        var model = new EnbMeshModelClass
        {
            VertexCount = 3, PolygonCount = 1, PolygonIndices = [0, 1, 2],
            Positions = [Vector3.Zero, Vector3.UnitX, Vector3.UnitY], Normals = [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ],
            BoxMin = Vector3.Zero, BoxMax = new Vector3(1, 1, 0), SphereCenter = new Vector3(0.5f, 0.5f, 0), SphereRadius = 0.75f,
        };
        model.CurrentMaterial.UVArrays[0] = [Vector2.Zero, Vector2.UnitX, Vector2.UnitY];
        return model;
    }

    private static (RecordingDX8Device Device, EnbMeshRenderer Renderer, EnbRenderInfoClass Info) Scene()
    {
        var device = new RecordingDX8Device();
        var renderer = new EnbMeshRenderer(new EnbDX8Wrapper(device) { Caps = TestCaps.Make() });
        return (device, renderer, new EnbRenderInfoClass(new EnbCameraClass()));
    }

    private static EnbMeshClass MeshAt(EnbMeshModelClass model, Vector3 position)
    {
        var mesh = new EnbMeshClass { Model = model };
        mesh.SetPosition(position);
        return mesh;
    }

    private static int Tasks(EnbMeshModelClass model)
    {
        int n = 0;
        foreach (var record in model.Ranges().Items())
            for (var task = record.Category.TaskHead; task is not null; task = task.After()) n++;
        return n;
    }

    [Fact]
    public void AVisibleMeshRegistersOnceAndQueuesOneTaskPerRecord()
    {
        var (_, renderer, info) = Scene();
        var model = Triangle();
        MeshAt(model, new Vector3(0, 0, -10)).Render(ref info, renderer, false);
        Assert.True(model.Registered);
        Assert.NotEmpty(model.Ranges().Items());
        Assert.Equal(model.Ranges().Items().Length, Tasks(model));
        MeshAt(model, new Vector3(0, 0, -10)).Render(ref info, renderer, false);
        Assert.Single(renderer.RegisteredModels.Items());
        Assert.Equal(2 * model.Ranges().Items().Length, Tasks(model));
        RetailCallerFlush.Flush(renderer);
    }

    [Fact]
    public void HiddenAndCulledMeshesQueueNothing()
    {
        var (_, renderer, info) = Scene();
        var model = Triangle();
        var hidden = MeshAt(model, new Vector3(0, 0, -10));
        hidden.SetHidden(true);
        hidden.Render(ref info, renderer, false);
        Assert.False(model.Registered);
        MeshAt(model, new Vector3(0, 0, 10)).Render(ref info, renderer, false);
        Assert.False(model.Registered);
    }

    [Fact]
    public void FlushDrawsInReverseRenderOrder()
    {
        var (device, renderer, info) = Scene();
        var model = Triangle();
        foreach (float x in new[] { -1f, 0f, 1f }) MeshAt(model, new Vector3(x, 0, -10)).Render(ref info, renderer, false);
        RetailCallerFlush.Flush(renderer);
        Assert.Equal([1f, 0f, -1f], device.Transforms.Select(m => m.M41));
        Assert.Equal(3, device.Calls.Count(call => call.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal)));
    }

    [Fact]
    public void StaticSortAdmissionCopiesTheLightEnvironment()
    {
        var (_, renderer, info) = Scene();
        var mesh = MeshAt(Triangle(), new Vector3(0, 0, -10));
        mesh.LightEnvironment = new EnbLightEnvironmentClass();
        mesh.Render(ref info, renderer, true);
        Assert.True(mesh.LightEnvironment.IsNull);
        RetailCallerFlush.Flush(renderer);
    }
}
