using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>SkinDecalMeshClass render 009B8470 and its run walk 009B88F0.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbSkinDecalRenderTests : IDisposable
{
    private sealed class TreeHolder(EnbHTreeClass? tree) : EnbRenderObjClass
    {
        public override EnbHTreeClass? GetHTree() => tree;
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 0;
    }

    private readonly RecordingDX8Device _device = new();
    private readonly EnbDX8Wrapper _dx8;

    public EnbSkinDecalRenderTests()
    {
        _dx8 = new EnbDX8Wrapper(_device) { Caps = TestCaps.Make() };
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbDynamicIBAccess.GpuBuffer = null;
        EnbDynamicIBAccess.StagingBuffer = null;
        EnbSkinDecalMeshClass.DeformedPositions.Free();
        EnbSkinDecalMeshClass.DeformedNormals.Free();
    }

    public void Dispose()
    {
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbDynamicIBAccess.GpuBuffer = null;
        EnbDynamicIBAccess.StagingBuffer = null;
        EnbSkinDecalMeshClass.DeformedPositions.Free();
        EnbSkinDecalMeshClass.DeformedNormals.Free();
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

    private static EnbMeshClass Parent(EnbMeshModelBits bits = EnbMeshModelBits.Skin)
    {
        var tree = new EnbHTreeClass().SetPivots([new EnbTestPivot { Index = 0, Transform = new EnbMatrix3D { M11 = 1, M22 = 1, M33 = 1, M14 = 10, M24 = 20, M34 = 30 } }]);
        var model = new EnbMeshModelClass
        {
            Bits = bits,
            VertexCount = 4,
            Positions = [new(1, 0, 0), new(0, 1, 0), new(0, 0, 1), new(1, 1, 1)],
            Normals = [new(0, 0, 1), new(0, 1, 0), new(1, 0, 0), new(0, 0, 1)],
            VertexInfluences = [0, 0, 0, 0],
        };
        return new EnbMeshClass { Model = model, Container = new TreeHolder(tree) };
    }

    /// <summary>Three triangles over six decal vertices (skin vertices 3, 2, 1, 0, 1, 2): 0 and 1 share texture a,
    /// 2 has texture b.</summary>
    private EnbSkinDecalMeshClass Decal(EnbMeshClass parent)
    {
        var d = new EnbSkinDecalMeshClass(parent, null);
        var a = new EnbTextureClass(_dx8, "a.tga", 0, 0, false);
        var b = new EnbTextureClass(_dx8, "b.tga", 0, 0, false);
        var m = new EnbVertexMaterialClass();
        Fill(ref d.Triangles, new EnbDecalTriangle(0, 1, 2), new EnbDecalTriangle(3, 4, 5), new EnbDecalTriangle(3, 4, 5));
        Fill(ref d.VertexIndices, 3, 2, 1, 0, 1, 2);
        Fill(ref d.UVs, Enumerable.Range(0, 6).Select(i => new Vector2(i * 0.5f, i * 0.25f)).ToArray());
        Fill<EnbVertexMaterialClass?>(d.Materials, m, m, m, m, m, m);
        Fill(ref d.Shaders, 0x10u, 0x10u, 0x10u);
        Fill<EnbTextureClass?>(d.Textures, a, a, b);
        Fill(ref d.Decals, new EnbDecalEntry { DecalId = 7 });
        return d;
    }

    private List<string[]> Draws() => _device.Calls.Where(c => c.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal))
        .Select(c => c.Split(' ')).ToList();

    [Fact]
    public void TheRenderDeformsIntoTheScratchAndDrawsOneListPerRunInTheIdentityWorld()
    {
        var d = Decal(Parent());
        _dx8.SetWorldTransform(Matrix4x4.CreateTranslation(5, 6, 7));
        d.Render(new EnbMeshRenderer(_dx8));
        var draws = Draws();
        Assert.Equal(2, draws.Count);
        Assert.Equal(("4", "0", "6", "2"), (draws[0][1], draws[0][2], draws[0][3], draws[0][5]));
        Assert.Equal(("4", "3", "3", "1"), (draws[1][1], draws[1][2], draws[1][3], draws[1][5]));
        Assert.Equal(int.Parse(draws[0][4]) + 6, int.Parse(draws[1][4]));
        Assert.Equal(Matrix4x4.Identity, _dx8.World);
        Assert.Equal(4, EnbSkinDecalMeshClass.DeformedPositions.Size);
        Assert.Equal(new Vector3(11, 21, 31), EnbSkinDecalMeshClass.DeformedPositions[3]);
        Assert.Equal(new Vector3(1, 0, 0), EnbSkinDecalMeshClass.DeformedNormals[2]);
    }

    [Fact]
    public void TheVerticesReadTheDeformedArraysThroughTheSkinIndices()
    {
        var d = Decal(Parent());
        Vector3[] positions = [new(1, 2, 3), new(4, 5, 6), new(7, 8, 9), new(10, 11, 12)];
        Vector3[] normals = [new(0, 0, 1), new(0, 1, 0), new(1, 0, 0), new(-1, 0, 0)];
        var bytes = new byte[6 * 0x2C];
        d.WriteVertices(bytes, positions, normals);
        float F(int vertex, int offset) => BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(vertex * 0x2C + offset));
        uint U(int vertex, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(vertex * 0x2C + offset));
        Assert.Equal((10f, 11f, 12f, -1f, 0f, 0f), (F(0, 0), F(0, 4), F(0, 8), F(0, 0xC), F(0, 0x10), F(0, 0x14)));
        Assert.Equal((7f, 8f, 9f, 1f), (F(1, 0), F(1, 4), F(1, 8), F(1, 0xC)));
        Assert.Equal((0xFFFFFFFFu, 2.5f, 1.25f, 0u, 0u), (U(5, 0x18), F(5, 0x1C), F(5, 0x20), U(5, 0x24), U(5, 0x28)));
        Assert.Equal((7f, 8f, 9f), (F(5, 0), F(5, 4), F(5, 8)));
    }

    private static unsafe nint Block() => (nint)EnbSkinDecalMeshClass.DeformedPositions.Data;

    [Fact]
    public void TheScratchGrowsOnlyAboveItsCapacity()
    {
        EnbSkinDecalMeshClass.DeformedPositions.Resize(10);
        nint bigger = Block();
        Decal(Parent()).Render(new EnbMeshRenderer(_dx8));
        Assert.Equal((10, bigger), (EnbSkinDecalMeshClass.DeformedPositions.Size, Block()));
        Assert.Equal(4, EnbSkinDecalMeshClass.DeformedNormals.Size);
    }

    [Fact]
    public void NoDecalsTheSwitchOffOrASortedModelDrawNothing()
    {
        var d = Decal(Parent());
        var renderer = new EnbMeshRenderer(_dx8) { DecalsEnabled = false };
        d.Render(renderer);
        renderer.DecalsEnabled = true;
        Decal(Parent(EnbMeshModelBits.Skin | EnbMeshModelBits.Sort)).Render(renderer);
        d.Decals.Count = 0;
        d.Render(renderer);
        Assert.Empty(Draws());
        Assert.Equal(0, EnbSkinDecalMeshClass.DeformedPositions.Size);
    }

    [Fact]
    public void TheRunWalkComparesTextureShaderAndMaterialFromTheFirstTriangle()
    {
        var d = Decal(Parent());
        Assert.Equal(2, d.ApplyRunState(_dx8, 0));
        Assert.Equal(3, d.ApplyRunState(_dx8, 2));
        d.Shaders[1] = 0x20u;
        Assert.Equal(1, d.ApplyRunState(_dx8, 0));
    }
}
