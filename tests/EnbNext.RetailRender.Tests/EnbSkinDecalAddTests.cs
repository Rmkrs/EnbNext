using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>SkinDecalMeshClass Add_Decal 009B8A10 and Create_Decal 0093F020's skin path (the 00C011C0 vector 0047E770, the
/// skin position deform 00958AB0, the skin face collection 0092AC40).</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbSkinDecalAddTests : IDisposable
{
    private sealed class TreeHolder(EnbHTreeClass? tree) : EnbRenderObjClass
    {
        public override EnbHTreeClass? GetHTree() => tree;
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 0;
    }

    public EnbSkinDecalAddTests() => Reset();
    public void Dispose() => Reset();

    private static void Reset()
    {
        EnbMeshClass.DecalSkinPositions.Clear();
        EnbProjectedFaceList.Shared.Count = 0;
    }

    private static EnbHTreeClass Tree(Vector3 translation) => new EnbHTreeClass().SetPivots([new EnbTestPivot { Index = 0, Transform = new EnbMatrix3D { M11 = 1, M22 = 1, M33 = 1, M14 = translation.X, M24 = translation.Y, M34 = translation.Z } }]);

    /// <summary>A skinned quad (two triangles) at the origin whose one bone moves it by the given translation.</summary>
    private static EnbMeshClass SkinQuad(Vector3 bone)
    {
        var model = new EnbMeshModelClass
        {
            Name = "SKINQUAD", Bits = EnbMeshModelBits.Skin, VertexCount = 4, PolygonCount = 2, PolygonIndices = [0, 1, 2, 0, 2, 3],
            Positions = [new(-1, -1, 0), new(1, -1, 0), new(1, 1, 0), new(-1, 1, 0)],
            Normals = [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ],
            VertexInfluences = [0, 0, 0, 0],
        };
        return new EnbMeshClass { Model = model, Container = new TreeHolder(Tree(bone)) };
    }

    private static EnbMeshRenderer Renderer() => new(new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() });

    private static EnbDecalGeneratorClass Generator(Vector3 centre, uint id = 3)
    {
        var g = new EnbDecalGeneratorClass(id, null);
        g.WorldBox.Center = centre;
        g.WorldBox.Extent = new Vector3(0.5f, 0.5f, 1f);
        return g;
    }

    [Fact]
    public void TheSkinPathDeformsCollectsAgainstTheDeformedPositionsAndAddsTheFacesWhole()
    {
        var mesh = SkinQuad(new Vector3(10, 0, 0));
        var gen = Generator(new Vector3(10.25f, 0, 0));
        mesh.CreateDecal(gen, Renderer());
        var decal = Assert.IsType<EnbSkinDecalMeshClass>(mesh.DecalMesh);
        Assert.Same(mesh, decal.Parent);
        var v = EnbMeshClass.DecalSkinPositions;
        Assert.Equal((4, 0, true), (v.VectorMax, v.ActiveCount, v.IsAllocated));
        Assert.Equal(new Vector3(9, -1, 0), v[0]);
        Assert.Equal(new Vector3(11, 1, 0), v[2]);
        Assert.Equal(2, decal.Triangles.Count);
        Assert.Equal((0, 1, 2), (decal.Triangles[0].I, decal.Triangles[0].J, decal.Triangles[0].K));
        Assert.Equal((3, 4, 5), (decal.Triangles[1].I, decal.Triangles[1].J, decal.Triangles[1].K));
        Assert.Equal([0, 1, 2, 0, 2, 3], decal.VertexIndices.Items());
        Assert.Equal((6, 6, 2, 2), (decal.UVs.Count, decal.Materials.Count, decal.Shaders.Count, decal.Textures.Count));
        for (int i = 0; i < 6; i++)
        {
            var uvw = gen.ComputeTextureCoordinate(v[decal.VertexIndices[i]]);
            Assert.Equal(new Vector2(uvw.X, uvw.Y), decal.UVs[i]);
        }
        Assert.Equal(1, decal.Decals.Count);
        Assert.Equal((3u, (ushort)0, (ushort)6, (ushort)0, (ushort)2),
            (decal.Decals[0].DecalId, decal.Decals[0].VertexStart, decal.Decals[0].VertexCount, decal.Decals[0].TriangleStart, decal.Decals[0].TriangleCount));
        Assert.True(gen.MeshList.Contains(mesh));

        mesh.CreateDecal(Generator(new Vector3(9.5f, 0.75f, 0), 4), Renderer());
        Assert.Same(decal, mesh.DecalMesh);
        Assert.Equal(2, decal.Decals.Count);
        Assert.Equal((4u, (ushort)6, (ushort)2), (decal.Decals[1].DecalId, decal.Decals[1].VertexStart, decal.Decals[1].TriangleStart));
        Assert.Equal((6, 7, 8), (decal.Triangles[2].I, decal.Triangles[2].J, decal.Triangles[2].K));
    }

    [Fact]
    public void TheUndeformedPlaceIsNotWhereTheFacesAreLookedFor()
    {
        var mesh = SkinQuad(new Vector3(10, 0, 0));
        EnbMeshClass.DecalSkinPositions.Resize(9);
        mesh.CreateDecal(Generator(Vector3.Zero), Renderer());
        Assert.Null(mesh.DecalMesh);
        Assert.Equal(4, EnbMeshClass.DecalSkinPositions.VectorMax); // nothing counts the points, so each mesh gets its own size
        Assert.Equal(0, EnbProjectedFaceList.Shared.Count);
    }

    [Fact]
    public void NoFacesAddNothing()
    {
        var mesh = SkinQuad(Vector3.Zero);
        var decal = new EnbSkinDecalMeshClass(mesh, null);
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        Assert.False(decal.AddDecal(Generator(Vector3.Zero), new EnbOBBoxClass(), new EnbProjectedFaceList(), dx8));
        Assert.Equal(0, decal.Decals.Count);
    }

    [Fact]
    public void TheSkinDeformSumsInTheAsmOrder()
    {
        float tiny = MathF.ScaleB(1f, -24);
        var model = new EnbMeshModelClass { VertexCount = 1, Positions = [new(1f, tiny, tiny)], VertexInfluences = [0] };
        var tree = new EnbHTreeClass().SetPivots([new EnbTestPivot { Transform = new EnbMatrix3D { M11 = 1, M12 = 1, M13 = 1, M21 = 1, M22 = 1, M23 = 1, M31 = 1, M32 = 1, M33 = 1 } }]);
        var output = new Vector3[1];
        model.DeformSkinPositions(output, tree);
        // x: (z + y) + x keeps 2^-23; y and z: (z + x) + y loses both halves.
        Assert.Equal(new Vector3(1f + MathF.ScaleB(1f, -23), 1f, 1f), output[0]);
    }

    [Fact]
    public void TheVectorResizeCopiesTheKeptEntries()
    {
        var v = EnbNext.RetailMath.EnbHeapDynamicVector<Vector3>.Empty;
        Assert.True(v.Resize(2));
        v[1] = new Vector3(5, 6, 7);
        Assert.True(v.Resize(3));
        Assert.Equal((3, true, true), (v.VectorMax, v.IsAllocated, v.IsValid));
        Assert.Equal(new Vector3(5, 6, 7), v[1]);
        Assert.True(v.Resize(0));
        Assert.Equal((0, false), (v.VectorMax, v.IsAllocated));
    }

    [Fact]
    public void TheFlooredGrowthTakesTheMinimumWhenItIsLarger()
    {
        var v = new EnbHeapSimpleDynVec<int>();
        Assert.True(v.Add(1, 10));
        Assert.Equal((10, 1), (v.Capacity, v.Count));
        for (int i = 1; i < 10; i++) v.Add(i, 0);
        Assert.Equal(10, v.Capacity);
        v.Add(10, 3);
        Assert.Equal(14, v.Capacity);
        var w = new EnbHeapSimpleDynVec<int>();
        w.Resize(40);
        w.Count = 40;
        w.Add(0, 45);
        Assert.Equal(50, w.Capacity);
        v.Free();
        w.Free();
    }
}
