using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>Delete_Decal: MeshClass 0093F350 and RigidDecalMeshClass vt+0x10 009B7BF0 with the shrinks 009BA250 /
/// 009BA270 / 009BA440.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbRigidDecalDeleteTests
{
    private static void Fill<T>(ref EnbHeapSimpleDynVec<T> v, params T[] items) where T : unmanaged
    {
        v.Resize(items.Length);
        for (int i = 0; i < items.Length; i++) v[i] = items[i];
        v.Count = items.Length;
    }

    private static void Fill<T>(EnbSimpleDynVecClass<T> v, params T[] items)
    {
        v.Resize(items.Length);
        for (int i = 0; i < items.Length; i++) v[i] = items[i];
        v.Count = items.Length;
    }

    /// <summary>Decal 1: vertices 0..2, triangle 0. Decal 2: vertices 3..8, triangles 1..2.</summary>
    private static EnbRigidDecalMeshClass TwoDecals(out EnbTextureClass[] textures, out EnbVertexMaterialClass[] materials)
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        var d = new EnbRigidDecalMeshClass(null, null);
        Fill(ref d.Triangles, new EnbDecalTriangle(0, 1, 2), new EnbDecalTriangle(3, 4, 5), new EnbDecalTriangle(6, 7, 8));
        Fill(ref d.Positions, Enumerable.Range(0, 9).Select(i => new Vector3(i, 0, 0)).ToArray());
        Fill(ref d.Normals, Enumerable.Range(0, 9).Select(i => new Vector3(0, i, 0)).ToArray());
        Fill(ref d.UVs, Enumerable.Range(0, 9).Select(i => new Vector2(i, i)).ToArray());
        textures = Enumerable.Range(0, 3).Select(i => new EnbTextureClass(dx8, $"t{i}.tga", 0, 0, false)).ToArray();
        materials = Enumerable.Range(0, 9).Select(_ => new EnbVertexMaterialClass()).ToArray();
        foreach (var t in textures) t.AddRef();
        foreach (var m in materials) m.AddRef();
        Fill<EnbTextureClass?>(d.Textures, textures);
        Fill<EnbVertexMaterialClass?>(d.Materials, materials);
        Fill(ref d.Shaders, 10u, 20u, 30u);
        Fill(ref d.Decals,
            new EnbDecalEntry { DecalId = 1, VertexStart = 0, VertexCount = 3, TriangleStart = 0, TriangleCount = 1 },
            new EnbDecalEntry { DecalId = 2, VertexStart = 3, VertexCount = 6, TriangleStart = 1, TriangleCount = 2 });
        return d;
    }

    [Fact]
    public void AnUnknownIdIsFalseAndChangesNothing()
    {
        var d = TwoDecals(out _, out _);
        Assert.False(d.DeleteDecal(5));
        Assert.Equal((2, 3, 9), (d.Decals.Count, d.Triangles.Count, d.Positions.Count));
        Assert.False(new EnbRigidDecalMeshClass(null, null).DeleteDecal(1));
    }

    [Fact]
    public void DeletingTheFirstDecalRemovesItsRangesAndRebasesTheRest()
    {
        var d = TwoDecals(out var textures, out var materials);
        Assert.True(d.DeleteDecal(1));
        Assert.Equal(2, d.Triangles.Count);
        Assert.Equal((0, 1, 2), (d.Triangles[0].I, d.Triangles[0].J, d.Triangles[0].K));
        Assert.Equal((3, 4, 5), (d.Triangles[1].I, d.Triangles[1].J, d.Triangles[1].K));
        Assert.Equal((6, 6, 6), (d.Positions.Count, d.Normals.Count, d.UVs.Count));
        Assert.Equal(new Vector3(3, 0, 0), d.Positions[0]);
        Assert.Equal(new Vector3(0, 3, 0), d.Normals[0]);
        Assert.Equal(new Vector2(3, 3), d.UVs[0]);
        Assert.Equal([20u, 30u], d.Shaders.Items());
        Assert.Same(textures[1], d.Textures[0]);
        Assert.Same(materials[3], d.Materials[0]);
        Assert.Equal(1, textures[0].RefCount);
        Assert.Equal([1, 1, 1, 2, 2, 2, 2, 2, 2], materials.Select(m => m.RefCount));
        Assert.Equal(1, d.Decals.Count);
        Assert.Equal((2u, (ushort)0, (ushort)0), (d.Decals[0].DecalId, d.Decals[0].VertexStart, d.Decals[0].TriangleStart));
    }

    [Fact]
    public void TheReleasesStopAtTheCountsAsRetailReadsThem()
    {
        var d = TwoDecals(out var textures, out var materials);
        Assert.True(d.DeleteDecal(2));
        // Textures from triangle 1 while below the triangle count 2: only 1; materials from vertex 3 while below 6.
        Assert.Equal([2, 1, 2], textures.Select(t => t.RefCount));
        Assert.Equal([2, 2, 2, 1, 1, 1, 2, 2, 2], materials.Select(m => m.RefCount));
        Assert.Equal((1, 3, 1, 1), (d.Triangles.Count, d.Positions.Count, d.Textures.Count, d.Decals.Count));
        Assert.Equal(1u, d.GetDecalId(0));
    }

    [Fact]
    public void AVectorBelowAQuarterOfItsCapacityShrinksToItsCount()
    {
        var v = new EnbHeapSimpleDynVec<int>();
        v.Resize(20);
        v.Count = 5;
        v.Shrink();
        Assert.Equal(20, v.Capacity);
        v.Count = 4;
        v.Shrink();
        Assert.Equal(4, v.Capacity);
    }

    [Fact]
    public void TheMeshForwardsToItsDecalManager()
    {
        var d = TwoDecals(out _, out _);
        var mesh = new EnbMeshClass { DecalMesh = d };
        mesh.DeleteDecal(2);
        Assert.Equal(1, d.DecalCount());
        new EnbMeshClass().DeleteDecal(2);
    }
}
