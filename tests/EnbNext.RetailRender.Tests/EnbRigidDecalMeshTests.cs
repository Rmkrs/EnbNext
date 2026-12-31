using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>RigidDecalMeshClass: the constructor 009B6A70, its SimpleDynVecClass members (009BA2F0 / 009BA3A0 / 009BA460
/// and their slots), the render 009B6DB0 with its run walk 009B7130, the destructor 009B6B80 and the accessors 009B6B30 /
/// 009B6B40.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbRigidDecalMeshTests : IDisposable
{
    private sealed class RecordingSystem : IEnbDecalSystem
    {
        public readonly List<(uint Id, EnbDecalMeshClass Mesh)> Removed = [];
        public void DecalRemoved(uint decalId, EnbDecalMeshClass mesh) => Removed.Add((decalId, mesh));
    }

    private readonly RecordingDX8Device _device = new();
    private readonly EnbDX8Wrapper _dx8;

    public EnbRigidDecalMeshTests()
    {
        _dx8 = new EnbDX8Wrapper(_device) { Caps = TestCaps.Make() };
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbDynamicIBAccess.GpuBuffer = null;
        EnbDynamicIBAccess.StagingBuffer = null;
    }

    public void Dispose()
    {
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbDynamicIBAccess.GpuBuffer = null;
        EnbDynamicIBAccess.StagingBuffer = null;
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

    /// <summary>Four triangles over 12 vertices: triangles 0-1 share texture / shader / material, 2-3 another texture.</summary>
    private EnbRigidDecalMeshClass Decal(EnbMeshClass? parent, IEnbDecalSystem? system, out EnbTextureClass a, out EnbTextureClass b,
        out EnbVertexMaterialClass m)
    {
        var d = new EnbRigidDecalMeshClass(parent, system);
        a = new EnbTextureClass(_dx8, "a.tga", 0, 0, false);
        b = new EnbTextureClass(_dx8, "b.tga", 0, 0, false);
        m = new EnbVertexMaterialClass();
        Fill(ref d.Triangles, new EnbDecalTriangle(0, 1, 2), new EnbDecalTriangle(3, 4, 5), new EnbDecalTriangle(6, 7, 8),
            new EnbDecalTriangle(9, 10, 11));
        var pos = new Vector3[12];
        var nrm = new Vector3[12];
        var uv = new Vector2[12];
        var mats = new EnbVertexMaterialClass?[12];
        for (int i = 0; i < 12; i++)
        {
            pos[i] = new Vector3(i, 2 * i, 3 * i);
            nrm[i] = Vector3.UnitZ;
            uv[i] = new Vector2(i * 0.5f, i * 0.25f);
            mats[i] = m;
            m.AddRef();
        }
        Fill(ref d.Positions, pos);
        Fill(ref d.Normals, nrm);
        Fill(ref d.UVs, uv);
        Fill(d.Materials, mats);
        Fill(ref d.Shaders, 0x10u, 0x10u, 0x10u, 0x10u);
        a.AddRef();
        a.AddRef();
        b.AddRef();
        b.AddRef();
        Fill<EnbTextureClass?>(d.Textures, a, a, b, b);
        Fill(ref d.Decals, new EnbDecalEntry { DecalId = 7 }, new EnbDecalEntry { DecalId = 9 });
        return d;
    }

    [Fact]
    public void TheConstructorKeepsTheHeadAndStartsEveryMemberEmpty()
    {
        var system = new RecordingSystem();
        var d = new EnbRigidDecalMeshClass(null, system);
        Assert.Equal(1, d.RefCount);
        Assert.Same(system, d.DecalSystem);
        Assert.Null(d.NextVisible);
        Assert.Equal(0, d.DecalCount());
        Assert.Equal((0, 0, 0), (d.Triangles.Count, d.Positions.Count, d.UVs.Count));
        Assert.Equal((0, 0), (d.Triangles.Capacity, d.Decals.Capacity));
    }

    [Fact]
    public unsafe void TheVectorsResizeAndGrowAsTheirSlots()
    {
        var shaders = new EnbHeapSimpleDynVec<uint>();
        shaders.Resize(2, &EnbShaderSlot.Construct);
        shaders.Count = 2;
        Assert.Equal([0x8441Bu, 0x8441Bu], shaders.Items());
        shaders[0] = 5;
        shaders.Resize(3, &EnbShaderSlot.Construct);
        shaders.Count = 3;
        Assert.Equal([5u, 0x8441Bu, 0x8441Bu], shaders.Items());
        shaders.Resize(1);
        Assert.Equal((1, 1), (shaders.Capacity, shaders.Count));
        Assert.Equal(5u, shaders[0]);
        shaders.Resize(0);
        Assert.Equal((0, 0), (shaders.Capacity, shaders.Count));

        var ids = new EnbSimpleDynVecClass<string?>();
        ids.Resize(2);
        ids[0] = "4";
        ids.UninitialisedGrow(2);
        Assert.Equal("4", ids[0]);
        ids.UninitialisedGrow(3);
        Assert.Equal((3, null), (ids.Capacity, ids[0]));
    }

    [Fact]
    public void TheAccessorsReadTheDecalEntries()
    {
        var d = Decal(null, null, out _, out _, out _);
        Assert.Equal(2, d.DecalCount());
        Assert.Equal(9u, d.GetDecalId(1));
    }

    [Fact]
    public void TheRunEndsAtTheFirstChangeAndAppliesTheFirstTrianglesState()
    {
        var d = Decal(null, null, out var a, out var b, out var m);
        Assert.Equal(2, d.ApplyRunState(_dx8, 0));
        Assert.Same(a, _dx8.CachedTextures[0]);
        Assert.Same(m, _dx8.CachedMaterial);
        Assert.Equal(0x10u, _dx8.Shader);
        Assert.Equal(4, d.ApplyRunState(_dx8, 2));
        Assert.Same(b, _dx8.CachedTextures[0]);
        // The material compare reads +0x68 at the triangle index, as retail does.
        d.Materials[1] = new EnbVertexMaterialClass();
        Assert.Equal(1, d.ApplyRunState(_dx8, 0));
        d.Materials[1] = m;
        d.Shaders[3] = 0x20;
        Assert.Equal(3, d.ApplyRunState(_dx8, 2));
    }

    [Fact]
    public void TheFillsWriteTheVertexLayoutAndTheIndices()
    {
        var d = Decal(null, null, out _, out _, out _);
        var bytes = new byte[12 * 0x2C];
        bytes.AsSpan().Fill(0xCD);
        d.WriteVertices(bytes);
        float F(int v, int at) => BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(v * 0x2C + at));
        uint U(int v, int at) => BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(v * 0x2C + at));
        Assert.Equal((5f, 10f, 15f), (F(5, 0), F(5, 4), F(5, 8)));
        Assert.Equal((0f, 0f, 1f), (F(5, 0xC), F(5, 0x10), F(5, 0x14)));
        Assert.Equal(0xFFFFFFFFu, U(5, 0x18));
        Assert.Equal((2.5f, 1.25f), (F(5, 0x1C), F(5, 0x20)));
        Assert.Equal((0u, 0u), (U(5, 0x24), U(5, 0x28)));
        var idx = new ushort[12];
        d.WriteIndices(idx);
        Assert.Equal(Enumerable.Range(0, 12).Select(i => (ushort)i), idx);
    }

    [Fact]
    public void TheRenderDrawsOneListPerRunInTheParentsWorld()
    {
        var parent = new EnbMeshClass();
        parent.SetPosition(new Vector3(1, 2, 3));
        var d = Decal(parent, null, out _, out _, out _);
        var renderer = new EnbMeshRenderer(_dx8);
        d.Render(renderer);
        var draws = _device.Calls.Where(c => c.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal)).ToList();
        Assert.Equal(2, draws.Count);
        var p0 = draws[0].Split(' ');
        var p1 = draws[1].Split(' ');
        Assert.Equal(("4", "0", "6", "2"), (p0[1], p0[2], p0[3], p0[5]));
        Assert.Equal(("4", "6", "6", "2"), (p1[1], p1[2], p1[3], p1[5]));
        Assert.Equal(int.Parse(p0[4]) + 6, int.Parse(p1[4]));
        Assert.Equal(new Vector3(1, 2, 3), _dx8.World.Translation);
    }

    [Fact]
    public void NoDecalsOrTheSwitchOffDrawNothing()
    {
        var parent = new EnbMeshClass();
        var d = Decal(parent, null, out _, out _, out _);
        var renderer = new EnbMeshRenderer(_dx8) { DecalsEnabled = false };
        d.Render(renderer);
        renderer.DecalsEnabled = true;
        d.Decals.Count = 0;
        d.Render(renderer);
        Assert.DoesNotContain(_device.Calls, c => c.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal));
    }

    [Fact]
    public void TheDestructorReturnsTheIdsAndReleasesTexturesAndMaterials()
    {
        var system = new RecordingSystem();
        var d = Decal(null, system, out var a, out var b, out var m);
        d.ReleaseRef();
        Assert.True(d.Freed);
        Assert.Equal([(7u, (EnbDecalMeshClass)d), (9u, d)], system.Removed);
        Assert.Equal((1, 1, 1), (a.RefCount, b.RefCount, m.RefCount));
        Assert.Equal(0, d.Triangles.Capacity);
        Assert.Equal(0, d.Decals.Capacity);
    }
}
