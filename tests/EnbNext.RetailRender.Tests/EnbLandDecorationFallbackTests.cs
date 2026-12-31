using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>00479D00: random decorations from decoration.ini through 0047A2F0, with 00463BF0's grid point and the inline
/// rejection draw. Expected draws come from a second generator seeded as retail's (0x1105).</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbLandDecorationFallbackTests
{
    [Fact]
    public void TheRangeDrawMasksAndRejects()
    {
        var random = new EnbRandomGenerator(0x1105);
        var check = new EnbRandomGenerator(0x1105);
        Assert.Equal(0, EnbLandDecorations.Range(random, 0));
        // hi 2: mask 3, draws above 2 rejected.
        uint e;
        do e = check.NextUInt32() & 3; while (e > 2);
        Assert.Equal((int)e, EnbLandDecorations.Range(random, 2));
        // hi -3: [-3, 0], range 3, mask 3, plus -3.
        do e = check.NextUInt32() & 3; while (e > 3);
        Assert.Equal((int)e - 3, EnbLandDecorations.Range(random, -3));
        // hi 4: mask 7.
        do e = check.NextUInt32() & 7; while (e > 4);
        Assert.Equal((int)e, EnbLandDecorations.Range(random, 4));
        Assert.Equal(check.NextUInt32(), random.NextUInt32());
    }

    private static EnbLandHeightField Field(ushort height)
    {
        var field = new EnbLandHeightField { Size = 4, Count = 16, Mask = 3, Shift = 2, Half = 2, LastIndex = 15 };
        field.Heights = Enumerable.Repeat(height, 16).ToArray();
        return field;
    }

    [Fact]
    public void TheGridPointScalesFromTheCentre()
    {
        var field = Field(5);
        field.ScaleX = 0.5f;
        Assert.Equal(new Vector3(0.5f, -1f, 5f), field.GridPoint(0.75f, 0.25f));
    }

    private static byte[] Text(string s) => System.Text.Encoding.Latin1.GetBytes(s);

    private static EnbMeshClass Mesh(string name, EnbTextureClass texture, EnbVertexMaterialClass material)
    {
        var model = new EnbMeshModelClass
        {
            Name = name,
            VertexCount = 3,
            PolygonCount = 1,
            PolygonIndices = [0, 1, 2],
            Positions = [new(0f, 0f, 0f), new(1f, 0f, 0f), new(0f, 1f, 2f)],
        };
        model.CurrentMaterial.UVSetIndex[0] = -1;
        model.MaterialInfo.Textures.Add(texture);
        model.MaterialInfo.VertexMaterials.Add(material);
        return new EnbMeshClass { Model = model };
    }

    private static EnbLandClass Land(ushort height)
    {
        var land = new EnbLandClass { HeightField = Field(height), PatchGridWidth = 2, PatchCount = 4, PatchGridMask = 1 };
        land.PatchSlots = new EnbLandPatchSlot[4];
        for (int i = 0; i < 4; i++) land.PatchSlots[i] = new EnbLandPatchSlot();
        return land;
    }

    [Fact]
    public void TheIniSectionGivesRandomPlacements()
        => EnbTextureLoadTests.WithFiles((dx8, device, factory) =>
        {
            factory.Files["decoration.ini"] = new ByteFile(Text("[7]\nNUM_DECOS=3\nMIN_SCALE=1\nMAX_SCALE=3\nNUM_PROTOS=1\nPROTO0=tree.d.s\n"));
            EnbW3DAssetManager.Instance!.AddPrototype(new EnbMeshPrototype(Mesh("tree.d.s", new EnbTextureClass(dx8, "bark.tga", 1, 0, false), new EnbVertexMaterialClass())));
            var land = Land(0);
            land.HasSea = true;
            land.SeaLevel = -1f;
            EnbLandDecorations.Generate(land, dx8, factory, 7);
            Assert.True(land.Field190);
            Assert.True(land.Field191);
            Assert.Equal(9u, (uint)land.PatchSlots!.Sum(slot0 => slot0.Field10[0]));

            // The first placement: one prototype (no draw), the scale, a, b, the angle.
            var check = new EnbRandomGenerator(0x1105);
            float scale = check.NextFloat() * (3f - 1f) + 1f;
            float a = check.NextFloat();
            float b = check.NextFloat();
            var p = land.HeightField!.GridPoint(b, a);
            float angle = check.NextFloat() * 6.2831855f;
            float c = (float)Math.Cos(angle), s = (float)Math.Sin(angle);
            // Vertex 1 of the mesh, (1, 0, 0) * scale, lands at (c, s, 0) * scale + p.
            var expected = new Vector3(0f * (0f - s) + 0f * 0f + scale * c + p.X, 0f * 0f + 0f * c + scale * s + p.Y, p.Z);
            bool found = land.PatchSlots!.Where(slot0 => slot0.Refs[0] is not null).Any(slot =>
            {
                var vb = (EnbVertexBufferClass)slot.Refs[0]!;
                var verts = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, EnbLandDecorationVertex>(vb.LockWriteAll());
                for (int i = 0; i < verts.Length; i++) if (verts[i].Position == expected) return true;
                return false;
            });
            Assert.True(found);
            return 0;
        });

    [Fact]
    public void NoDecosOrNoProtosBuildNothing()
        => EnbTextureLoadTests.WithFiles((dx8, device, factory) =>
        {
            factory.Files["decoration.ini"] = new ByteFile(Text("[1]\nNUM_DECOS=0\nNUM_PROTOS=1\n[2]\nNUM_DECOS=4\n"));
            var land = Land(0);
            EnbLandDecorations.Generate(land, dx8, factory, 1);
            EnbLandDecorations.Generate(land, dx8, factory, 2);
            EnbLandDecorations.Generate(land, dx8, factory, 3);
            Assert.False(land.Field190);
            Assert.Null(land.DecorationTexture);
            return 0;
        });
}
