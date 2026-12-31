using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>LightEnvironmentClass end to end: built from a LightClass (Reset / Add_Light / Pre_Render_Update), carried by
/// RenderInfo +0x10 into the mesh's +0x94 (0093F390) and applied by 00926460 before the mesh's draw in the drain.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbLightEnvironmentTests
{
    [Fact]
    public void TheRenderInfoEnvironmentReachesTheDeviceBeforeTheMeshDraws()
    {
        var device = new RecordingDX8Device();
        var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        var renderer = new EnbMeshRenderer(dx8);
        var info = new EnbRenderInfoClass(new EnbCameraClass());
        var environment = new EnbLightEnvironmentClass();
        environment.Reset(Vector3.Zero, new Vector3(0.5f, 0.25f, 0f));
        var light = new EnbLightClass(1) { Ambient = Vector3.Zero, Diffuse = Vector3.One };
        environment.AddLight(light);
        environment.PreRenderUpdate(EnbMatrix3D.Identity);
        info.LightEnvironment = environment;

        var model = new EnbMeshModelClass
        {
            VertexCount = 3, PolygonCount = 1, PolygonIndices = [0, 1, 2],
            Positions = [Vector3.Zero, Vector3.UnitX, Vector3.UnitY], Normals = [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ],
            BoxMin = Vector3.Zero, BoxMax = new Vector3(1, 1, 0), SphereCenter = new Vector3(0.5f, 0.5f, 0), SphereRadius = 0.75f,
        };
        model.CurrentMaterial.UVArrays[0] = [Vector2.Zero, Vector2.UnitX, Vector2.UnitY];
        var mesh = new EnbMeshClass { Model = model };
        mesh.SetPosition(new Vector3(0, 0, -10));
        mesh.Render(ref info, renderer, true);
        Assert.Equal(environment, mesh.LightEnvironment);

        RetailCallerFlush.Flush(renderer);
        int ambient = device.Calls.IndexOf("SetRenderState 8B 7F3F00");
        int enable = device.Calls.IndexOf("LightEnable 0 True");
        int draw = device.Calls.FindIndex(call => call.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal));
        Assert.True(ambient >= 0 && enable > ambient && draw > enable, string.Join(" | ", device.Calls));
        Assert.Equal(new Vector3(-0f, -0f, 1f), dx8.Light(0).Direction);
    }
}
