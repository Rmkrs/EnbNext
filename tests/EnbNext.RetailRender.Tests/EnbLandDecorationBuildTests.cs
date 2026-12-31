using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>0047A2F0: the decorations built per patch cell from the placements, with 0047C580's part search,
/// 00464290's land normal and the ".s" turn onto the land. The asset manager comes through
/// EnbTextureLoadTests.WithFiles.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbLandDecorationBuildTests
{
    // A 4 x 4 field, one unit a sample, centred (half 2), heights h(x, y) given.
    private static EnbLandHeightField Field(Func<int, int, ushort> h)
    {
        var field = new EnbLandHeightField { Size = 4, Count = 16, Mask = 3, Shift = 2, Half = 2, LastIndex = 15 };
        field.Heights = new ushort[16];
        for (int y = 0; y < 4; y++)
            for (int x = 0; x < 4; x++) field.Heights[(y << 2) + x] = h(x, y);
        return field;
    }

    [Fact]
    public void TheLandNormalTakesTheTriangleOfThePoint()
    {
        var field = Field((x, y) => (ushort)x);
        float k = (float)EnbCollisionMath.InvSqrt(2f);
        // (0.25, 0.75): fy - iy > fx - ix, c = h(2, 3): d = 0, n = (0 - 1, -0, 1).
        var upper = field.NormalAt(0.25f, 0.75f);
        Assert.Equal((float)(k * -1f), upper.X);
        Assert.Equal(0f, upper.Y);
        Assert.Equal((float)(k * 1f), upper.Z);
        // (0.75, 0.25): c = h(3, 2): d = 1, n = (-1, 1 - 1, 1).
        var lower = field.NormalAt(0.75f, 0.25f);
        Assert.Equal((float)(k * -1f), lower.X);
        Assert.Equal(0f, lower.Y);
        Assert.Equal((float)(k * 1f), lower.Z);
        // Along y the other component carries the slope.
        var alongY = Field((x, y) => (ushort)y).NormalAt(0.75f, 0.25f);
        Assert.Equal((float)(k * -1f), alongY.Y);
        Assert.Equal(0f, alongY.X);
    }

    [Fact]
    public void AnUprightNormalOnlyLiftsAndATiltedOneTurnsTheColumns()
    {
        var m = new EnbMatrix3D { M11 = 1f, M22 = 1f, M33 = 1f, M14 = 5f, M24 = 6f, M34 = 7f };
        EnbLandDecorations.Rotate(ref m, new Vector3(0f, 0f, 1f));
        Assert.Equal(new EnbMatrix3D { M11 = 1f, M22 = 1f, M33 = 1f, M14 = 5f, M24 = 6f, M34 = 10f }, m);

        // The tilted turns are checked bit for bit in EnbLandDecorationRotateTests.
    }

    [Fact]
    public void ThePartSearchMatchesTheNameMarks()
    {
        Assert.NotNull(EnbLandDecorations.FindPart(Mesh("rock.d", 0x10, null, null), true));
        Assert.NotNull(EnbLandDecorations.FindPart(Mesh("ROCK.D", 0x10, null, null), true));
        Assert.Null(EnbLandDecorations.FindPart(Mesh("rock.d", 0x10, null, null), false));
        Assert.NotNull(EnbLandDecorations.FindPart(Mesh("rock.S", 0x10, null, null), false));
        var found = Mesh("tree.d.s", 0x10, null, null);
        int refs = found.RefCount;
        Assert.Same(found, EnbLandDecorations.FindPart(found, false));
        Assert.Equal(refs + 1, found.RefCount);
    }

    private static EnbMeshClass Mesh(string name, uint shader, EnbTextureClass? texture, EnbVertexMaterialClass? material)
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
        model.CurrentMaterial.Shaders[0] = shader;
        if (texture is not null) model.MaterialInfo.Textures.Add(texture);
        if (material is not null) model.MaterialInfo.VertexMaterials.Add(material);
        return new EnbMeshClass { Model = model };
    }

    private static EnbLandClass Land(EnbLandHeightField field)
    {
        var land = new EnbLandClass { HeightField = field, PatchGridWidth = 2, PatchCount = 4, PatchGridMask = 1 };
        land.PatchSlots = new EnbLandPatchSlot[4];
        for (int i = 0; i < 4; i++) land.PatchSlots[i] = new EnbLandPatchSlot();
        return land;
    }

    private static EnbLandDecorationPlacement At(int prototype, float x, float y, float scale = 1f)
        => new() { Prototype = prototype, Transform = new EnbMatrix3D { M11 = 1f, M22 = 1f, M33 = 1f, M14 = x, M24 = y }, Extra = scale };

    [Fact]
    public void PlacementsFillTheCellsBuffers()
        => EnbTextureLoadTests.WithFiles((dx8, device, factory) =>
        {
            var texture = new EnbTextureClass(dx8, "bark.tga", 1, 0, false);
            var material = new EnbVertexMaterialClass();
            EnbW3DAssetManager.Instance!.AddPrototype(new EnbMeshPrototype(Mesh("tree.d.s", 0x1234, texture, material)));
            var land = Land(Field((x, y) => 0));
            // (-1.5, -1.5) -> u = 0.5 -> cell 0, twice; (1, 1) -> u = 3 -> cell (1, 1) = 3.
            EnbLandDecorations.Build(land, dx8, MultiListTestExtensions.VectorOf("tree.d.s"), MultiListTestExtensions.HeapVectorOf(At(0, -1.5f, -1.5f), At(0, -1.5f, -1.5f, 2f), At(0, 1f, 1f)));
            Assert.True(land.Field190);
            Assert.True(land.Field191);
            Assert.Same(texture, land.DecorationTexture);
            Assert.Equal(0x1234u, land.Shader17C);
            Assert.Equal(0x1234u, land.Shader184);
            Assert.NotNull(land.DecorationMaterial);
            Assert.NotNull(land.DecorationMaterialS);

            var slot0 = land.PatchSlots![0];
            Assert.Equal(new uint[] { 6, 6, 6, 6 }, slot0.Field10);
            var ib = Assert.IsType<EnbIndexBufferClass>(slot0.Refs[1]);
            // The second mesh's base is the first one's largest index + 1 = 3.
            Assert.Equal(new ushort[] { 0, 1, 2, 3, 4, 5 }, ib.Lock(0, 6).ToArray());
            var vb = Assert.IsType<EnbVertexBufferClass>(slot0.Refs[0]);
            var verts = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, EnbLandDecorationVertex>(vb.LockWriteAll());
            Assert.Equal(new Vector3(-1.5f, -0.5f, 2f), verts[2].Position);
            // Scale 2 on the second.
            Assert.Equal(new Vector3(-1.5f, 0.5f, 4f), verts[5].Position);
            // The ".s" copy is lifted 3 along the flat land's normal (0, 0, k).
            float k = (float)EnbCollisionMath.InvSqrt(1f);
            var shadow = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, EnbLandDecorationVertex>(
                Assert.IsType<EnbVertexBufferClass>(slot0.Refs[2]).LockWriteAll());
            Assert.Equal(2f + (k * 3f + 0f), shadow[2].Position.Z);
            Assert.Equal(new uint[] { 0, 0, 0, 0 }, land.PatchSlots[1].Field10);
            Assert.Null(land.PatchSlots[1].Refs[0]);
            Assert.Equal(new uint[] { 3, 3, 3, 3 }, land.PatchSlots[3].Field10);
            return 0;
        });

    [Fact]
    public void AMismatchedShaderOrAMissingNameGivesUp()
        => EnbTextureLoadTests.WithFiles((dx8, device, factory) =>
        {
            var texture = new EnbTextureClass(dx8, "bark.tga", 1, 0, false);
            var material = new EnbVertexMaterialClass();
            EnbW3DAssetManager.Instance!.AddPrototype(new EnbMeshPrototype(Mesh("a.d", 1, texture, material)));
            EnbW3DAssetManager.Instance!.AddPrototype(new EnbMeshPrototype(Mesh("b.d", 2, texture, material)));
            var land = Land(Field((x, y) => 0));
            EnbLandDecorations.Build(land, dx8, MultiListTestExtensions.VectorOf("a.d", "b.d"), MultiListTestExtensions.HeapVectorOf(At(0, 0f, 0f)));
            Assert.False(land.Field190);
            Assert.Null(land.PatchSlots![0].Refs[0]);
            // The first mesh's resources were stored before the check.
            Assert.Equal(1u, land.Shader17C);

            var missing = Land(Field((x, y) => 0));
            EnbLandDecorations.Build(missing, dx8, MultiListTestExtensions.VectorOf("a.d", "nothing"), MultiListTestExtensions.HeapVectorOf(At(0, 0f, 0f)));
            Assert.False(missing.Field190);
            Assert.Null(missing.DecorationTexture);

            var wrapped = Land(Field((x, y) => 0));
            wrapped.HeightField!.Wrapping = true;
            EnbLandDecorations.Build(wrapped, dx8, MultiListTestExtensions.VectorOf("a.d"), MultiListTestExtensions.HeapVectorOf(At(0, 0f, 0f)));
            Assert.Null(wrapped.DecorationTexture);

            // Only ".s" parts: they are checked against +0x178, which only a ".d" part sets, so a first build gives up;
            // with +0x178 already matching, the ".s" pass reads the placement nothing wrote: prototype 0, a zero transform.
            EnbW3DAssetManager.Instance!.AddPrototype(new EnbMeshPrototype(Mesh("c.s", 3, texture, material)));
            var onlyS = Land(Field((x, y) => 0));
            EnbLandDecorations.Build(onlyS, dx8, MultiListTestExtensions.VectorOf("c.s"), MultiListTestExtensions.HeapVectorOf(At(0, 0f, 0f)));
            Assert.False(onlyS.Field191);
            onlyS.DecorationTexture = texture;
            EnbLandDecorations.Build(onlyS, dx8, MultiListTestExtensions.VectorOf("c.s"), MultiListTestExtensions.HeapVectorOf(At(0, 0f, 0f)));
            return 0;
        });
}
