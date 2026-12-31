using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>MeshClass Create_Decal vt+0x140 0093F020, the rigid path: the decal switch, the translucency gate, the
/// generator's box in model space, the face collection 0092A9B0 and the rigid decal mesh's Add_Decal.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbRigidDecalAddTests
{
    private static EnbMeshClass Quad(Vector3 at)
    {
        Vector3[] p = [new(-1, -1, 0), new(1, -1, 0), new(1, 1, 0), new(-1, 1, 0)];
        Vector3[] n = [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ];
        var model = new EnbMeshModelClass
        {
            Name = "QUAD", VertexCount = 4, PolygonCount = 2, PolygonIndices = [0, 1, 2, 0, 2, 3], Positions = [.. p], Normals = [.. n],
        };
        var mesh = new EnbMeshClass { Model = model };
        mesh.SetTransform(new EnbMatrix3D { M11 = 1f, M22 = 1f, M33 = 1f, M14 = at.X, M24 = at.Y, M34 = at.Z });
        return mesh;
    }

    private static EnbMeshRenderer Renderer()
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        dx8.Caps!.ZBias = true;
        return new EnbMeshRenderer(dx8);
    }

    private static EnbDecalGeneratorClass Generator(Vector3 centre)
    {
        var g = new EnbDecalGeneratorClass(3, null);
        g.WorldBox.Center = centre;
        g.WorldBox.Extent = new Vector3(0.5f, 0.5f, 1f);
        return g;
    }

    [Fact]
    public void TheBoxIsTakenIntoModelSpaceAndTheDecalAdded()
    {
        var mesh = Quad(new Vector3(10, 0, 0));
        var gen = Generator(new Vector3(10.25f, 0, 0));
        mesh.CreateDecal(gen, Renderer());
        var decal = Assert.IsType<EnbRigidDecalMeshClass>(mesh.DecalMesh);
        Assert.Same(mesh, decal.Parent);
        Assert.Equal(1, decal.Decals.Count);
        Assert.Equal(3u, decal.Decals[0].DecalId);
        Assert.True(decal.Positions.Count >= 6);
        for (int i = 0; i < decal.Positions.Count; i++)
        {
            Assert.InRange(decal.Positions[i].X, -0.25f, 0.75f);
            Assert.InRange(decal.Positions[i].Y, -0.5f, 0.5f);
        }
        Assert.True(gen.MeshList.Contains(mesh));

        mesh.CreateDecal(Generator(new Vector3(10, 0, 0)), Renderer());
        Assert.Same(decal, mesh.DecalMesh);
        Assert.Equal(2, decal.Decals.Count);
    }

    [Fact]
    public void TheModelSpaceCentreUsesTheX87Order()
    {
        var inv = new EnbMatrix3D { M11 = 1f, M12 = 2f, M13 = 3f, M14 = 4f, M21 = 5f, M22 = 6f, M23 = 7f, M24 = 8f, M31 = 9f, M32 = 10f, M33 = 11f, M34 = 12f };
        var box = new EnbOBBoxClass { M11 = 1f, M22 = 1f, M33 = 1f, Center = new(1, 2, 3), Extent = new(4, 5, 6) };
        var r = EnbMeshClass.DecalBoxInModelSpace(inv, box);
        Assert.Equal(new Vector3(18, 46, 74), r.Center);
        Assert.Equal(new Vector3(4, 5, 6), r.Extent);
        Assert.Equal((1f, 2f, 3f, 5f, 6f, 7f, 9f, 10f, 11f), (r.M11, r.M12, r.M13, r.M21, r.M22, r.M23, r.M31, r.M32, r.M33));
    }

    [Fact]
    public void NothingWithDecalsOffATranslucentMeshOrNoFaces()
    {
        var renderer = Renderer();
        var mesh = Quad(Vector3.Zero);
        renderer.DecalsEnabled = false;
        mesh.CreateDecal(Generator(Vector3.Zero), renderer);
        Assert.Null(mesh.DecalMesh);

        renderer.DecalsEnabled = true;
        mesh.SetTranslucent(true);
        mesh.CreateDecal(Generator(Vector3.Zero), renderer);
        Assert.Null(mesh.DecalMesh);
        var translucentOk = Generator(Vector3.Zero);
        translucentOk.ApplyToTranslucentMeshes = true;
        mesh.CreateDecal(translucentOk, renderer);
        Assert.NotNull(mesh.DecalMesh);

        var far = Quad(Vector3.Zero);
        far.CreateDecal(Generator(new Vector3(20, 0, 0)), renderer);
        Assert.Null(far.DecalMesh);
    }
}
