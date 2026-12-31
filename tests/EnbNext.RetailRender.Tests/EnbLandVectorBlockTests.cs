using System.Numerics;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender.Tests;

/// <summary>The land's std::vectors of plain data lie on the retail heap: the placements of the decorations, the vertices and indices per cell
/// while they are built (0047A2F0), the vertices under a projector (00BE3440).</summary>
[Collection("RetailRenderStatics")]
public sealed unsafe class EnbLandVectorBlockTests
{
    private static uint Blocks() => EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();

    private static EnbLandHeightField Field(bool wrapping = false) => new()
    {
        Size = 4, Count = 16, Mask = 3, Shift = 2, Half = 2, LastIndex = 15, Heights = new ushort[16], Wrapping = wrapping,
    };

    private static EnbMeshClass Mesh(string name, uint shader, EnbTextureClass texture, EnbVertexMaterialClass material)
    {
        var model = new EnbMeshModelClass
        {
            Name = name, VertexCount = 3, PolygonCount = 1, PolygonIndices = [0, 1, 2], Positions = [new(0f, 0f, 0f), new(1f, 0f, 0f), new(0f, 1f, 2f)],
        };
        model.CurrentMaterial.UVSetIndex[0] = -1;
        model.CurrentMaterial.Shaders[0] = shader;
        model.MaterialInfo.Textures.Add(texture);
        model.MaterialInfo.VertexMaterials.Add(material);
        return new EnbMeshClass { Model = model };
    }

    private static EnbLandClass Land(bool wrapping = false)
    {
        var land = new EnbLandClass { HeightField = Field(wrapping), PatchGridWidth = 2, PatchCount = 4, PatchGridMask = 1 };
        land.PatchSlots = [new(), new(), new(), new()];
        return land;
    }

    private static EnbLandDecorationPlacement At(int prototype, float x, float y)
        => new() { Prototype = prototype, Transform = new EnbMatrix3D { M11 = 1f, M22 = 1f, M33 = 1f, M14 = x, M24 = y }, Extra = 1f };

    [Fact]
    public void ABuildLeavesNoBlockAlsoWhenItGivesUp()
        => EnbTextureLoadTests.WithFiles((dx8, device, factory) =>
        {
            var texture = new EnbTextureClass(dx8, "bark.tga", 1, 0, false);
            var material = new EnbVertexMaterialClass();
            foreach (var (name, shader) in new[] { ("tree.d.s", 1u), ("other.d", 2u) })
                EnbW3DAssetManager.Instance!.AddPrototype(new EnbMeshPrototype(Mesh(name, shader, texture, material)));
            factory.Files["decoration.ini"] = new ByteFile("[7]\nNUM_DECOS=40\nNUM_PROTOS=1\nPROTO0=tree.d.s\n"u8.ToArray());
            var land = Land();
            var wrapped = Land(true);
            var placements = MultiListTestExtensions.HeapVectorOf(At(0, -1.5f, -1.5f), At(0, 1f, 1f), At(0, 1f, 1f));
            // The name a placement does not have: its number may be the count of the names (004795D0 only tests for more).
            var past = MultiListTestExtensions.HeapVectorOf(At(1, 0f, 0f), At(-1, 0f, 0f), At(int.MaxValue, 0f, 0f));
            var one = MultiListTestExtensions.VectorOf("tree.d.s");
            var two = MultiListTestExtensions.VectorOf("tree.d.s", "other.d");
            var none = MultiListTestExtensions.VectorOf("tree.d.s", "nothing");
            for (int round = 0; round < 2; round++)
            {
                uint before = Blocks();
                EnbLandDecorations.Build(land, dx8, one, past);
                Assert.Equal(0u, land.PatchSlots![0].Field10[0]);
                EnbLandDecorations.Build(land, dx8, one, placements);
                Assert.Equal((3u, 3u, 6u, 6u), (land.PatchSlots[0].Field10[0], land.PatchSlots[0].Field10[3], land.PatchSlots[3].Field10[0], land.PatchSlots[3].Field10[3]));
                EnbLandDecorations.Build(land, dx8, two, placements);
                Assert.False(land.Field190);
                EnbLandDecorations.Build(land, dx8, none, placements);
                EnbLandDecorations.Build(wrapped, dx8, one, placements);
                EnbLandDecorations.Generate(land, dx8, factory, 7);
                Assert.Equal(40 * 3, land.PatchSlots.Sum(slot => (int)slot.Field10[0]));
                if (round == 1) Assert.Equal(before, Blocks());
            }
            placements.Destruct();
            past.Destruct();
            return 0;
        });

    [Fact]
    public void ALoadedFileGivesItsPlacementsInOneBlock()
    {
        var file = new MemoryStream();
        var w = new BinaryWriter(file);
        w.Write(0xDEC0DEC0u);
        w.Write(1);
        w.Write("TREE"u8.ToArray());
        w.Write(new byte[28]);
        w.Write(5);
        for (int i = 0; i < 5; i++)
        {
            w.Write(i);
            foreach (float v in new[] { 0f, 0f, 0f, 1f, i * 0.1f, 0f, 2f }) w.Write(v);
        }
        var files = new TestFileFactory();
        files.Files["a.dcb"] = new ByteFile(file.ToArray());
        uint before = Blocks();
        EnbHeapVector<EnbLandDecorationPlacement> placements = default;
        EnbLandDecorationFile.Load(Field(), files, "a.dcb", new EnbStdVector<string>(), ref placements);
        // 1, 2, 4, 8: the block doubles.
        Assert.Equal((before + 1, 5, 8), (Blocks(), placements.Count, (int)(placements.End - placements.First)));
        Assert.Equal((0, 1, 0, 0.4f), (placements[0].Prototype, placements[1].Prototype, placements[2].Prototype, placements[4].Transform.M14));
        Assert.Throws<IndexOutOfRangeException>(() => At(ref placements, 5));
        placements.Destruct();
        Assert.Equal(before, Blocks());
    }

    private static int At(ref EnbHeapVector<EnbLandDecorationPlacement> placements, int i) => placements[i].Prototype;
}
