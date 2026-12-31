using System.Numerics;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbWW3DGlobalsTests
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

    private static int Tasks(EnbMeshModelClass model)
    {
        int n = 0;
        foreach (var record in model.Ranges().Items())
            for (var task = record.Category.TaskHead; task is not null; task = task.After()) n++;
        return n;
    }

    private static void Reset()
    {
        EnbWW3D.Initialized = false;
        EnbWW3D.MeshRenderer = null;
        EnbWW3D.StaticSortAdmissionEnabled = false;
        EnbWW3D.CurrentCamera = null;
        EnbWW3D.StaticSortList = null;
        EnbWW3D.SortingRenderer = null;
    }

    [Fact]
    public void SetNPatchLevelClampsAndInvalidatesTheMeshRendererWhenTheLevelCrossesOne()
    {
        try
        {
            Reset();
            var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
            var renderer = new EnbMeshRenderer(dx8);
            EnbWW3D.MeshRenderer = renderer;
            Assert.Equal(1u, dx8.PatchSegments); // the image's 00BB965C
            var skins = renderer.SkinContainers;
            EnbWW3D.SetNPatchLevel(dx8, 0); // 0 -> 1: 1 to 1, no invalidate
            Assert.Equal(1u, dx8.PatchSegments);
            Assert.Same(skins, renderer.SkinContainers);
            EnbWW3D.SetNPatchLevel(dx8, 20); // above 8 -> 8: 1 to 8 invalidates (0097B2D0 makes a new skin list)
            Assert.Equal(8u, dx8.PatchSegments);
            Assert.NotSame(skins, renderer.SkinContainers);
            skins = renderer.SkinContainers;
            EnbWW3D.SetNPatchLevel(dx8, 4); // 8 to 4: no invalidate
            Assert.Equal(4u, dx8.PatchSegments);
            Assert.Same(skins, renderer.SkinContainers);
            EnbWW3D.SetNPatchLevel(dx8, 1); // 4 to 1 invalidates
            Assert.Equal(1u, dx8.PatchSegments);
            Assert.NotSame(skins, renderer.SkinContainers);
        }
        finally { Reset(); }
    }

    [Fact]
    public void TheSceneWalkQueuesAsTheDirectRenderDoes()
    {
        try
        {
            Reset();
            var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
            var info = new EnbRenderInfoClass(new EnbCameraClass());
            var direct = Triangle();
            var directMesh = new EnbMeshClass { Model = direct };
            directMesh.SetPosition(new Vector3(0, 0, -10));
            directMesh.Render(ref info, new EnbMeshRenderer(dx8), false);

            EnbWW3D.MeshRenderer = new EnbMeshRenderer(dx8);
            var walked = Triangle();
            var mesh = new EnbMeshClass { Model = walked };
            mesh.SetPosition(new Vector3(0, 0, -10));
            var scene = new EnbSimpleSceneClass { VisibilityChecked = true };
            mesh.Bits |= EnbRenderObjBits.Visible;
            scene.AddRenderObject(mesh);
            scene.CustomizedRender(ref info, dx8);
            Assert.True(walked.Registered);
            Assert.Equal(direct.Ranges().Items().Length, walked.Ranges().Items().Length);
            Assert.Equal(Tasks(direct), Tasks(walked));
            Assert.Single(EnbWW3D.MeshRenderer.RegisteredModels.Items());
        }
        finally { Reset(); }
    }

    [Fact]
    public void WithoutAMeshRendererTheNullSlotIsPassedOn()
    {
        try
        {
            Reset();
            var mesh = new EnbMeshClass { Model = Triangle() };
            var ri77_104 = new EnbRenderInfoClass(new EnbCameraClass());
            Assert.Null(Record.Exception(() => mesh.Render(ref ri77_104))); // 0093F390 reads 00C07630 as it is
        }
        finally { Reset(); }
    }

    [Fact]
    public void TheDefaults()
    {
        Assert.False(EnbWW3D.Initialized);
        Assert.Null(EnbWW3D.MeshRenderer);
        Assert.Null(EnbWW3D.StaticSortList);
    }
}
