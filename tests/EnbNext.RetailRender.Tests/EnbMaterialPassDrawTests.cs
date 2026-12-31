using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>The pass draw 0093F620, Mesh Render 0093F390's pass loop and the face collection 0092A900.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbMaterialPassDrawTests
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

    private static int Draws(RecordingDX8Device device)
        => device.Calls.Count(call => call.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal));

    [Fact]
    public void APushedPassIsQueuedOnTheRecordsContainerAndDrawnAfterTheCategories()
    {
        var (device, renderer, info) = Scene();
        var model = Triangle();
        var pass = new EnbMaterialPassClass();
        info.PushPass(pass);
        MeshAt(model, new Vector3(0, 0, -10)).Render(ref info, renderer, false);
        var container = model.Ranges().Items()[0].Category.Container;
        Assert.Same(pass, container.MaterialPassHead!.Pass);
        Assert.True(container.HasWork);
        RetailCallerFlush.Flush(renderer);
        Assert.Equal(2, Draws(device));
        Assert.Null(container.MaterialPassHead);
    }

    [Fact]
    public void OverrideFlagFourSendsThePassToTheRigidDelayedList()
    {
        var (_, renderer, info) = Scene();
        var model = Triangle();
        var pass = new EnbMaterialPassClass();
        info.PushPass(pass);
        info.PushOverrideFlags(4);
        MeshAt(model, new Vector3(0, 0, -10)).Render(ref info, renderer, false);
        var container = (EnbRigidContainer)model.Ranges().Items()[0].Category.Container;
        Assert.Null(container.MaterialPassHead);
        Assert.Same(pass, container.DelayedPassHead!.Pass);
        Assert.True(container.HasDelayedWork);
    }

    [Fact]
    public void AProjectorBoxDrawsOnlyTheFacesThatFaceIt()
    {
        foreach (var (m33, expected) in new[] { (1f, 2), (-1f, 1) })
        {
            var (device, renderer, info) = Scene();
            var model = Triangle();
            var pass = new EnbMaterialPassClass
            {
                Projector = new EnbOBBoxSlot { Box = new() { M11 = 1f, M22 = 1f, M33 = m33, Extent = Vector3.One } },
            };
            info.PushPass(pass);
            MeshAt(model, new Vector3(0, 0, -10)).Render(ref info, renderer, false);
            RetailCallerFlush.Flush(renderer);
            Assert.Equal(expected, Draws(device));
            Assert.Equal(expected - 1, EnbProjectedFaceList.Shared.Count);
        }
    }

    [Fact]
    public void TheModelSpaceBoxFollowsTheAsmOrder()
    {
        var inv = new EnbMatrix3D { M11 = 0f, M12 = -1f, M13 = 0f, M14 = 5f, M21 = 1f, M22 = 0f, M23 = 0f, M24 = 6f, M31 = 0f, M32 = 0f, M33 = 1f, M34 = 7f };
        var box = new EnbOBBoxClass { M11 = 1f, M22 = 1f, M33 = 1f, Center = new Vector3(1, 2, 3), Extent = new Vector3(4, 5, 6) };
        var local = EnbMeshClass.ProjectorBoxInModelSpace(inv, box);
        Assert.Equal(new Vector3(3f, 7f, 10f), local.Center);
        Assert.Equal(new Vector3(4, 5, 6), local.Extent);
        Assert.Equal((0f, -1f, 1f, 0f, 1f), (local.M11, local.M12, local.M21, local.M22, local.M33));
    }

    [Fact]
    public void TheFaceListGrowsByAQuarterAndAtLeastFour()
    {
        var list = new EnbProjectedFaceList();
        var capacities = new List<int>();
        for (int i = 0; i < 13; i++)
        {
            list.Add(i);
            capacities.Add(list.Capacity);
        }
        Assert.Equal([4, 4, 4, 4, 8, 8, 8, 8, 12, 12, 12, 12, 16], capacities);
        Assert.Equal(Enumerable.Range(0, 13), list.Data.ToArray());
        Assert.True(list.Resize(2));
        Assert.Equal(2, list.Count);
        Assert.True(list.Resize(0));
        Assert.Equal((0, 0), (list.Capacity, list.Data.Length));
        Assert.Equal(0, list.Count);
    }
}
