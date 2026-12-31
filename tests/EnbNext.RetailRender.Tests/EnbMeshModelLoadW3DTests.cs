using System.Buffers.Binary;
using System.Numerics;
using System.Text;

namespace EnbNext.RetailRender.Tests;

// Loads write the static triangle plane scratch, which the chunk tests check.
[Collection("RetailRenderStatics")]
public sealed class EnbMeshModelLoadW3DTests
{
    private static byte[] Header(uint version, uint attributes, string container, string mesh, int polygons, int vertices, int sortLevel = 0)
    {
        var h = new byte[0x74];
        void Put(int word, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(h.AsSpan(word * 4), value);
        void PutF(int word, float value) => Put(word, (uint)BitConverter.SingleToInt32Bits(value));
        Put(0, version);
        Put(1, attributes);
        Encoding.ASCII.GetBytes(mesh).CopyTo(h, 8);
        Encoding.ASCII.GetBytes(container).CopyTo(h, 24);
        Put(10, (uint)polygons);
        Put(11, (uint)vertices);
        Put(14, (uint)sortLevel);
        PutF(0x13, -1); PutF(0x14, -2); PutF(0x15, -3);
        PutF(0x16, 1); PutF(0x17, 2); PutF(0x18, 3);
        PutF(0x1C, 4);
        return ByteFile.Chunk(0x1F, h);
    }

    private static byte[] Floats(params float[] values)
    {
        var bytes = new byte[values.Length * 4];
        for (int i = 0; i < values.Length; i++) BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(i * 4), values[i]);
        return bytes;
    }

    private static byte[] Words(params uint[] values)
    {
        var bytes = new byte[values.Length * 4];
        for (int i = 0; i < values.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(i * 4), values[i]);
        return bytes;
    }

    private static EnbChunkLoadClass Loader(params byte[][] chunks) => new(new ByteFile([.. chunks.SelectMany(c => c)]));

    [Fact]
    public void AFirstChunkOtherThanTheHeaderReturnsTwo()
        => Assert.Equal(2, new EnbMeshModelClass().LoadW3D(Loader(ByteFile.Chunk(0x02, 1, 2, 3, 4))));

    [Fact]
    public void AShortHeaderReturnsTwo()
        => Assert.Equal(2, new EnbMeshModelClass().LoadW3D(Loader(ByteFile.Chunk(0x1F, new byte[0x40]))));

    [Fact]
    public void AFullLoadKeepsTheGeometry()
    {
        var model = new EnbMeshModelClass();
        var loader = Loader(
            Header(0x40002, 0, "CONT", "MESH", 2, 3, 5),
            ByteFile.Chunk(0x02, Floats(1, 0, 0, 0, 1, 0, 0, 0, 1)),
            ByteFile.Chunk(0x03, Floats(0, 0, 1, 0, 0, 1, 0, 0, 1)),
            ByteFile.Chunk(0x20, [.. Words(0, 1, 2, 0), .. Floats(0, 0, 1, 0), .. Words(2, 1, 0, 0), .. Floats(0, 0, -1, 0)]),
            ByteFile.Chunk(0x7777, 9, 9));
        Assert.Equal(0, model.LoadW3D(loader));
        Assert.Equal("CONT.MESH", model.Name);
        Assert.Equal((2, 3), (model.PolygonCount, model.VertexCount));
        Assert.Equal(5, model.SortLevel);
        Assert.Equal(new Vector3(-1, -2, -3), model.BoxMin);
        Assert.Equal(new Vector3(1, 2, 3), model.BoxMax);
        Assert.Equal(4f, model.SphereRadius);
        Assert.Equal(new Vector3(0, 1, 0), model.Positions![1]);
        Assert.Equal(new Vector3(0, 0, 1), model.Normals![2]);
        Assert.Equal(new ushort[] { 0, 1, 2, 2, 1, 0 }, model.PolygonIndices.ToArray());
    }

    [Fact]
    public void AnEmptyContainerNameGivesTheMeshName()
    {
        var model = new EnbMeshModelClass();
        Assert.Equal(0, model.LoadW3D(Loader(Header(0x40002, 0, "", "MESH", 0, 0))));
        Assert.Equal("MESH", model.Name);
    }

    [Fact]
    public void AnUnterminatedNameRunsOn()
    {
        // 009BAA00 measures the names with strlen: a 16-byte name runs on to the first 0 after it in the header.
        Assert.Null(Record.Exception(() => { new EnbMeshModelClass().LoadW3D(Loader(Header(0x40002, 0, "", "ABCDEFGHIJKLMNOP", 0, 0))); }));
    }

    [Theory]
    [InlineData(0x40001u, 0x10400u)]
    [InlineData(0x40000u, 0u)]
    public void TheGeometryTypeBitsNeedAVersionAbove40000(uint version, uint bits)
    {
        var model = new EnbMeshModelClass();
        Assert.Equal(0, model.LoadW3D(Loader(Header(version, 0x20000, "", "M", 0, 0))));
        Assert.Equal(bits, (uint)model.Bits);
    }

    [Fact]
    public void ThePrelitChunkIsReadOnlyWhenTheAttributesSelectIt()
    {
        byte[] prelit = ByteFile.Container(0x24, ByteFile.Chunk(0x28, Words(3, 0, 0, 0)));
        var lit = new EnbMeshModelClass();
        Assert.Equal(0, lit.LoadW3D(Loader(Header(0x40002, 0x2000000, "", "M", 0, 0), prelit)));
        Assert.Equal(3, lit.CurrentMaterial.PassCount);
        Assert.Equal(0x2000u, (uint)lit.Bits);
        var plain = new EnbMeshModelClass();
        Assert.Equal(0, plain.LoadW3D(Loader(Header(0x40002, 0, "", "M", 0, 0), prelit)));
        Assert.Equal(1, plain.CurrentMaterial.PassCount);
    }

    // Header version 0x40002, 3 vertices, 1 triangle, the given attributes; a 0x28 info (1 pass, 1 vertex material), a
    // 0x2A holding one 0x2B {0x2C "Mat", 0x2D info} and a 0x38 pass with a 4-byte 0x39 (id 0).
    internal static byte[][] MaterialMesh(uint attributes = 0, int infoLength = 0x20) =>
    [
        Header(0x40002, attributes, "", "M", 1, 3),
        ByteFile.Chunk(0x02, Floats(0, 0, 0, 1, 0, 0, 0, 1, 0)),
        ByteFile.Chunk(0x03, Floats(0, 0, 1, 0, 0, 1, 0, 0, 1)),
        ByteFile.Chunk(0x20, [.. Words(0, 1, 2, 0), .. Floats(0, 0, 1, 0)]),
        ByteFile.Chunk(0x28, Words(1, 1, 0, 0)),
        ByteFile.Container(0x2A, ByteFile.Container(0x2B,
            [.. ByteFile.Chunk(0x2C, [.. Encoding.ASCII.GetBytes("Mat"), 0]), .. ByteFile.Chunk(0x2D, new byte[infoLength])])),
        ByteFile.Container(0x38, ByteFile.Chunk(0x39, Words(0))),
    ];

    [Fact]
    public void AMeshWithAVertexMaterialLoads()
    {
        var model = new EnbMeshModelClass();
        Assert.Equal(0, model.LoadW3D(Loader(MaterialMesh())));
        var vm = model.DefaultMaterial.VertexMaterials[0];
        Assert.NotNull(vm);
        Assert.Equal("Mat", vm!.Name);
        Assert.True(vm.Lighting);
        Assert.Equal([vm], model.MaterialInfo.VertexMaterials.ToArray());
        Assert.True(model.AlternateMaterial.IsNull);
    }

    [Fact]
    public void AShortVertexMaterialInfoReturnsTwo()
    {
        var model = new EnbMeshModelClass();
        var loader = Loader(ByteFile.Container(0x2A, ByteFile.Container(0x2B, ByteFile.Chunk(0x2D, new byte[0x1F]))));
        var context = new EnbMeshLoadContext();
        Assert.True(loader.OpenChunk());
        Assert.Equal(2, model.ReadVertexMaterials(loader, ref context));
        Assert.Empty(context.VertexMaterials.Items());
        var whole = Loader(ByteFile.Container(0x2A, ByteFile.Container(0x2B, ByteFile.Chunk(0x2D, new byte[0x1F]))));
        var other = new EnbMeshLoadContext();
        Assert.Equal(2, new EnbMeshModelClass().LoadSubChunks(whole, ref other));
    }

    private static byte[] Texture(string name, int? attr = null)
        => ByteFile.Container(0x31, [.. ByteFile.Chunk(0x32, [.. Encoding.ASCII.GetBytes(name), 0]),
            .. (attr is { } a ? ByteFile.Chunk(0x33, [(byte)a, (byte)(a >> 8), 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]) : Array.Empty<byte>())]);

    private static T WithManager<T>(Func<EnbW3DAssetManager, T> body, Action<EnbDX8Wrapper>? setup = null)
    {
        var saved = EnbW3DAssetManager.Instance;
        var manager = new EnbW3DAssetManager { Dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() } };
        setup?.Invoke(manager.Dx8);
        EnbW3DAssetManager.Instance = manager;
        try { return body(manager); }
        finally { EnbW3DAssetManager.Instance = saved; }
    }

    private static EnbTextureClass? ReadOne(byte[] texture)
    {
        var loader = Loader(ByteFile.Container(0x30, texture));
        Assert.True(loader.OpenChunk());
        return EnbMeshModelClass.ReadTexture(loader);
    }

    [Fact]
    public void AMeshWithTexturesLoadsThemInOrder()
    {
        var model = new EnbMeshModelClass();
        WithManager(_ => model.LoadW3D(Loader([.. MaterialMesh(), ByteFile.Container(0x30, [.. Texture("a.tga"), .. Texture("b.tga", 4)])])));
        var textures = model.MaterialInfo.Textures.Items().Cast<EnbTextureClass>().ToArray();
        Assert.Equal(["a.tga", "b.tga"], textures.Select(t => t.Name));
        Assert.Equal((1, 0), (textures[1].MipLevels, textures[1].MipFilter));
        Assert.All(textures, t => Assert.True(t.AllowCompression));
    }

    [Fact]
    public void TheSameNameTwiceIsOneTexture()
        => WithManager(_ =>
        {
            var loader = Loader(ByteFile.Container(0x30, [.. Texture("a.tga"), .. Texture("A.TGA")]));
            Assert.True(loader.OpenChunk());
            Assert.Same(EnbMeshModelClass.ReadTexture(loader), EnbMeshModelClass.ReadTexture(loader));
            Assert.Null(EnbMeshModelClass.ReadTexture(loader));
            return 0;
        });

    [Fact]
    public void TheInfoAttributes()
    {
        Assert.Equal(3, WithManager(_ => ReadOne(Texture("a.tga", 0x80)))!.MipLevels);
        var packed = WithManager(_ => ReadOne(Texture("a.tga", 0x1000)), dx8 => { dx8.Caps!.BumpEnvMap = true; dx8.Caps!.TextureFormats[0x13] = true; })!;
        Assert.Equal((0x13, 1), (packed.Format, packed.MipLevels));
        Assert.Equal(0, WithManager(_ => ReadOne(Texture("a.tga", 0x1000)), dx8 => dx8.Caps!.TextureFormats[0x13] = true)!.Format);
        var u = WithManager(_ => ReadOne(Texture("a.tga", 0x08)))!;
        Assert.Equal((1, 0), (u.AddressU, u.AddressV));
        var v = WithManager(_ => ReadOne(Texture("a.tga", 0x10)))!;
        Assert.Equal((0, 1), (v.AddressU, v.AddressV));
    }

    [Fact]
    public void AnotherFirstSubChunkAddsNothing()
        => Assert.Null(WithManager(_ => ReadOne(ByteFile.Chunk(0x32, 1, 0))));

    [Fact]
    public void CollisionAttributesWithoutATreeBuildOne()
    {
        // One triangle: a single leaf, so the build draws nothing from the shared CRT rand.
        var model = new EnbMeshModelClass();
        Assert.Equal(0, model.LoadW3D(Loader(MaterialMesh(0x10))));
        Assert.NotNull(model.AABTree);
        Assert.Same(model, model.AABTree!.Model);
        Assert.Equal([0u], model.AABTree.PolygonIndices);
    }

    [Fact]
    public void ALoadedTreeIsKept()
    {
        var model = new EnbMeshModelClass();
        var node = new byte[0x20];
        BinaryPrimitives.WriteUInt32LittleEndian(node.AsSpan(24), 0x80000000);
        BinaryPrimitives.WriteUInt32LittleEndian(node.AsSpan(28), 1);
        var tree = ByteFile.Container(0x90,
            [.. ByteFile.Chunk(0x91, [.. Words(1, 1), .. new byte[24]]), .. ByteFile.Chunk(0x92, Words(0)), .. ByteFile.Chunk(0x93, node)]);
        Assert.Equal(0, model.LoadW3D(Loader([.. MaterialMesh(0x10), tree])));
        Assert.Equal(1, model.AABTree!.Nodes.Length);
        Assert.Equal(new EnbAABTreeNode { FrontOrPoly = 0x80000000, BackOrCount = 1 }, model.AABTree.Nodes[0]);
    }
}
