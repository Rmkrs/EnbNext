using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>RigidDecalMeshClass Add_Decal vt+0x0C 009B7250 and its closure: the polygon plane 0092C7B0, the clip
/// 009B6460 (00C0CB88 / 00C0CBA8), the generator 009812D0 / 00981490 / 00965250 / 00981450, the mapper
/// 0097F9E0.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbRigidDecalAddMeshTests
{
    // A 2 x 2 quad in z = 0 facing +z: triangles (0, 1, 2) and (0, 2, 3).
    private static EnbMeshClass Quad()
    {
        Vector3[] p = [new(-1, -1, 0), new(1, -1, 0), new(1, 1, 0), new(-1, 1, 0)];
        Vector3[] n = [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ];
        var model = new EnbMeshModelClass
        {
            Name = "QUAD", VertexCount = 4, PolygonCount = 2, PolygonIndices = [0, 1, 2, 0, 2, 3], Positions = [.. p], Normals = [.. n],
        };
        return new EnbMeshClass { Model = model };
    }

    private static EnbOBBoxClass Box(float m33 = 1f) => new()
    {
        M11 = 1f, M22 = 1f, M33 = m33, Center = Vector3.Zero, Extent = new(0.5f, 0.5f, 1f),
    };

    private static EnbProjectedFaceList Faces(params int[] faces)
    {
        var list = new EnbProjectedFaceList();
        foreach (var f in faces) list.Add(f);
        return list;
    }

    private static EnbDX8Wrapper Dx8(bool zBias)
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        dx8.Caps!.ZBias = zBias;
        return dx8;
    }

    [Fact]
    public void TheClipKeepsTheFrontSideAndInsertsTheCrossings()
    {
        var src = new EnbDecalPolygon();
        var dst = new EnbDecalPolygon();
        foreach (var (p, n) in new[] { (new Vector3(0, 0, 0), Vector3.UnitX), (new Vector3(2, 0, 0), Vector3.UnitY), (new Vector3(0, 2, 0), Vector3.UnitZ) })
        {
            src.Positions.Add(p);
            src.Normals.Add(n);
        }
        dst.Positions.Add(new Vector3(9, 9, 9));
        src.Clip(new Vector4(-1, 0, 0, -1), dst);
        Assert.Equal([new(0, 0, 0), new(1, 0, 0), new(1, 1, 0), new(0, 2, 0)], dst.Positions.Items());
        Assert.Equal([Vector3.UnitX, new(0.5f, 0.5f, 0), new(0, 0.5f, 0.5f), Vector3.UnitZ], dst.Normals.Items());
        var two = new EnbDecalPolygon();
        two.Positions.Add(Vector3.Zero);
        two.Positions.Add(Vector3.One);
        two.Clip(new Vector4(0, 0, 1, -5), dst);
        Assert.Equal((0, 0), (dst.Positions.Count, dst.Normals.Count));
    }

    [Fact]
    public void ThePolygonPlaneIsTheUnitNormalAndPositiveDistance()
    {
        var model = Quad().Model!;
        model.Positions![0] = new Vector3(-1, -1, 2);
        model.Positions[1] = new Vector3(1, -1, 2);
        model.Positions[2] = new Vector3(1, 1, 2);
        // 00447C40 in float (24-bit PC): 4 * InvSqrt(16) is 0.99999994f.
        Assert.Equal(new Vector4(0, 0, 0.99999994f, 1.9999999f), model.ComputePolygonPlane(0));
        model.Positions[1] = model.Positions[0];
        Assert.Equal(new Vector4(0, 0, 1, 0), model.ComputePolygonPlane(0));
    }

    [Fact]
    public void NoFacesIsFalseBeforeThePassIsTouched()
    {
        var mesh = Quad();
        var decal = new EnbRigidDecalMeshClass(mesh, null);
        var gen = new EnbDecalGeneratorClass(7, null);
        Assert.False(decal.AddDecal(gen, Box(), Faces(), Dx8(true)));
        Assert.Equal(1, gen.MaterialPass!.RefCount);
        Assert.Equal(0, decal.Decals.Count);
        Assert.False(gen.MeshList.Contains(mesh));
    }

    [Fact]
    public void ABackFacingBoxAddsNothing()
    {
        var mesh = Quad();
        var decal = new EnbRigidDecalMeshClass(mesh, null);
        var gen = new EnbDecalGeneratorClass(7, null);
        Assert.False(decal.AddDecal(gen, Box(-1f), Faces(0, 1), Dx8(true)));
        Assert.Equal(1, gen.MaterialPass!.RefCount);
        Assert.Equal((0, 0, 0), (decal.Decals.Count, decal.Triangles.Count, decal.Positions.Count));
        Assert.False(gen.MeshList.Contains(mesh));
    }

    [Theory]
    [InlineData(true, 0f)]
    [InlineData(false, 0.01f)]
    public void TheFacesAreClippedToTheBoxAndFanned(bool zBias, float z)
    {
        var mesh = Quad();
        var decal = new EnbRigidDecalMeshClass(mesh, null);
        var gen = new EnbDecalGeneratorClass(7, null);
        var dx8 = Dx8(zBias);
        var texture = new EnbTextureClass(dx8, "d.tga", 0, 0, false) { Width = 128 };
        var material = new EnbVertexMaterialClass();
        gen.MaterialPass!.SetTexture(texture, 0);
        gen.MaterialPass.SetMaterial(material);
        gen.MaterialPass.Shader = 0x1234;
        int textureRefs = texture.RefCount, materialRefs = material.RefCount;
        Assert.True(decal.AddDecal(gen, Box(), Faces(0, 1), dx8));

        int verts = decal.Positions.Count, tris = decal.Triangles.Count;
        Assert.True(verts >= 6);
        Assert.Equal((verts, verts, verts), (decal.Normals.Count, decal.Materials.Count, decal.UVs.Count));
        Assert.Equal((tris, tris), (decal.Shaders.Count, decal.Textures.Count));
        float f = 126f * 0.5f / 128f;
        float area = 0f;
        for (int i = 0; i < verts; i++)
        {
            var p = decal.Positions[i];
            Assert.InRange(p.X, -0.5f, 0.5f);
            Assert.InRange(p.Y, -0.5f, 0.5f);
            Assert.Equal(z, p.Z);
            Assert.Equal(new Vector3(0f, 0f, 0.99999994f), decal.Normals[i]); // 00447C40 in float
            Assert.Same(material, decal.Materials[i]);
            Assert.Equal(new Vector2(f * p.X + f, -f * p.Y + f), decal.UVs[i]);
        }
        for (int i = 0; i < tris; i++)
        {
            var t = decal.Triangles[i];
            Assert.True(t.J > t.I && t.K == t.J + 1);
            var a = decal.Positions[t.I];
            var b = decal.Positions[t.J];
            var c = decal.Positions[t.K];
            area += 0.5f * ((b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X));
            Assert.Equal(0x1234u, decal.Shaders[i]);
            Assert.Same(texture, decal.Textures[i]);
        }
        Assert.Equal(1f, area, 4);
        Assert.Equal(textureRefs + tris, texture.RefCount);
        Assert.Equal(materialRefs + verts, material.RefCount);
        Assert.Equal(1, gen.MaterialPass.RefCount);
        Assert.Equal(1, decal.Decals.Count);
        var e = decal.Decals[0];
        Assert.Equal((7u, 0, verts, 0, tris), (e.DecalId, (int)e.VertexStart, (int)e.VertexCount, (int)e.TriangleStart, (int)e.TriangleCount));
        Assert.True(gen.MeshList.Contains(mesh));

        Assert.True(decal.AddDecal(gen, Box(), Faces(1), dx8));
        var e2 = decal.Decals[1];
        Assert.Equal((verts, tris), ((int)e2.VertexStart, (int)e2.TriangleStart));
        Assert.Equal((decal.Positions.Count - verts, decal.Triangles.Count - tris), ((int)e2.VertexCount, (int)e2.TriangleCount));
        Assert.Equal(verts, (int)decal.Triangles[tris].I);
    }

    [Fact]
    public void TheMapperMapsRowsZeroOneAndThree()
    {
        var mapper = new EnbMatrixMapperClass(0)
        {
            ViewSpaceProjection = new Matrix4x4(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16),
        };
        Assert.Equal(new Vector3(1 + 4 + 9 + 4, 5 + 12 + 21 + 8, 13 + 28 + 45 + 16), mapper.ComputeTextureCoordinate(new Vector3(1, 2, 3)));
    }
}
