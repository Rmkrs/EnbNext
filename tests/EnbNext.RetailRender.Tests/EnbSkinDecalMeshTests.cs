using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>SkinDecalMeshClass 009B8180: members, accessors 009B8230 / 009B8240, Delete_Decal 009B8D90 and the destructor
/// 009B8270.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbSkinDecalMeshTests
{
    private sealed class Sys : IEnbDecalSystem
    {
        public readonly List<(uint, EnbDecalMeshClass)> Removed = [];
        public void DecalRemoved(uint decalId, EnbDecalMeshClass mesh) => Removed.Add((decalId, mesh));
    }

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
    private static EnbSkinDecalMeshClass TwoDecals(IEnbDecalSystem? sys, out EnbTextureClass[] textures, out EnbVertexMaterialClass[] materials)
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        var d = new EnbSkinDecalMeshClass(null, sys);
        Fill(ref d.Triangles, new EnbDecalTriangle(0, 1, 2), new EnbDecalTriangle(3, 4, 5), new EnbDecalTriangle(6, 7, 8));
        Fill(ref d.VertexIndices, Enumerable.Range(100, 9).ToArray());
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
    public void TheConstructorStartsEmptyAndTheAccessorsReadTheEntries()
    {
        var mesh = new EnbMeshClass();
        var d = new EnbSkinDecalMeshClass(mesh, null);
        Assert.Same(mesh, d.Parent);
        Assert.Equal(1, d.RefCount);
        Assert.Equal((0, 0, 0, 0), (d.Triangles.Count, d.VertexIndices.Count, d.Decals.Count, d.DecalCount()));
        var two = TwoDecals(null, out _, out _);
        Assert.Equal((2, 1u, 2u), (two.DecalCount(), two.GetDecalId(0), two.GetDecalId(1)));
    }

    [Fact]
    public void DeletingTheFirstDecalRemovesItsRangesAndRebasesTheRest()
    {
        var d = TwoDecals(null, out var textures, out var materials);
        Assert.False(d.DeleteDecal(5));
        Assert.True(d.DeleteDecal(1));
        Assert.Equal(2, d.Triangles.Count);
        Assert.Equal((0, 1, 2), (d.Triangles[0].I, d.Triangles[0].J, d.Triangles[0].K));
        Assert.Equal((3, 4, 5), (d.Triangles[1].I, d.Triangles[1].J, d.Triangles[1].K));
        Assert.Equal((6, 6), (d.VertexIndices.Count, d.UVs.Count));
        Assert.Equal(103, d.VertexIndices[0]);
        Assert.Equal(new Vector2(3, 3), d.UVs[0]);
        Assert.Equal([20u, 30u], d.Shaders.Items());
        Assert.Same(textures[1], d.Textures[0]);
        Assert.Same(materials[3], d.Materials[0]);
        Assert.Equal(1, textures[0].RefCount);
        Assert.Equal([1, 1, 1, 2, 2, 2, 2, 2, 2], materials.Select(m => m.RefCount));
        Assert.Equal(1, d.Decals.Count);
        Assert.Equal((2u, (ushort)0, (ushort)6, (ushort)0, (ushort)2),
            (d.Decals[0].DecalId, d.Decals[0].VertexStart, d.Decals[0].VertexCount, d.Decals[0].TriangleStart, d.Decals[0].TriangleCount));
    }

    [Fact]
    public void TheSecondDecalReleasesOnlyRetailsBoundedRanges()
    {
        var d = TwoDecals(null, out var textures, out var materials);
        Assert.True(d.DeleteDecal(2));
        // Textures from the first triangle (1) while below the triangle count (2): one released; materials from 3 while
        // below 6: three released.
        Assert.Equal([2, 1, 2], textures.Select(t => t.RefCount));
        Assert.Equal([2, 2, 2, 1, 1, 1, 2, 2, 2], materials.Select(m => m.RefCount));
        Assert.Equal((1, 3, 1), (d.Triangles.Count, d.VertexIndices.Count, d.Decals.Count));
    }

    [Fact]
    public void TheDestructorHandsBackEveryDecalAndReleasesTheReferences()
    {
        var sys = new Sys();
        var d = TwoDecals(sys, out var textures, out var materials);
        d.ReleaseRef();
        Assert.True(d.Freed);
        Assert.Equal([(1u, (EnbDecalMeshClass)d), (2u, d)], sys.Removed);
        Assert.All(textures, t => Assert.Equal(1, t.RefCount));
        Assert.All(materials, m => Assert.Equal(1, m.RefCount));
        Assert.Equal(0, d.Triangles.Capacity);
        Assert.Equal(0, d.Decals.Capacity);
    }
}
