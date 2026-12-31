namespace EnbNext.RetailRender.Tests;

// The sea swatch and the detail map come through the static EnbW3DAssetManager.Instance, which
// EnbTextureLoadTests.WithFiles sets.
[Collection("RetailRenderStatics")]
public sealed class EnbLandSeaTests
{
    private static byte[] Text(string s) => System.Text.Encoding.Latin1.GetBytes(s);

    private static void Files(TestFileFactory factory, string heightMap, string extra, int size = 2)
    {
        factory.Files["land.ini"] = new ByteFile(Text("[GENERAL]\nHASSEA=1\n[LAND]\nCOLOR_MAP=c.tga\nDETAIL_MAP=d.tga\nPatch_Grid_Width=1\n"
            + "[HEIGHTMAP]\nHEIGHT_MAP=" + heightMap + "\n" + extra));
        factory.Files[heightMap] = new ByteFile(Text($"P2 {size} {size} 255 " + string.Join(' ', Enumerable.Range(1, size * size).Select(i => i % 250))));
        factory.Files["c.tga"] = new ByteFile(EnbTextureLoadTests.Tga((short)size, (short)size, 24, 0x20));
        factory.Files["d.tga"] = new ByteFile(EnbTextureLoadTests.Tga(4, 4, 32));
    }

    [Fact]
    public void APgmHeightMapThatExistsGoesToTheLightmap()
        => EnbTextureLoadTests.WithFiles((dx8, device, factory) =>
        {
            // The asm tests the PGM file's Is_Available (the decompile shows FLIP_TGA there); the extension is lowered first.
            string dir = Path.Combine(Path.GetTempPath(), "enb-sea-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                Files(factory, Path.Combine(dir, "H.PGM"), "", 16);
                string pld = Path.Combine(dir, "h.pld").ToLowerInvariant();
                factory.Files[pld] = new ByteFile([]) { Available = false, Name = pld };
                var land = new EnbLandClass();
                Assert.True(land.Setup(dx8, factory, "land.ini", false));
                // The compute ran and the save wrote its .pld.
                Assert.Equal(4 + 256 * 8 + 0xC00, new FileInfo(pld).Length);
            }
            finally { Directory.Delete(dir, true); }
            return 0;
        });

    [Fact]
    public void TheSeaSwatchTakesTwoPassesFromTheMeshMaterial()
        => EnbTextureLoadTests.WithFiles((dx8, device, factory) =>
        {
            Files(factory, "h.hgt", "[SEA]\nSWATCH=sea01\nSEA_LEVEL=-3.5\nDETAIL_SCALE=2\nDETAIL_SCALE4=5\n");
            var textures = Enumerable.Range(0, 6).Select(i => new EnbTextureClass(dx8, $"t{i}.tga", 1, 0, false)).ToArray();
            var materials = Enumerable.Range(0, 3).Select(_ => new EnbVertexMaterialClass()).ToArray();
            var model = new EnbMeshModelClass { Name = "sea01" };
            var desc = model.CurrentMaterial;
            desc.PassCount = 3;
            for (int i = 0; i < 6; i++) desc.Textures.Store(i, textures[i]);
            desc.Shaders[0] = 0x80300;
            desc.Shaders[1] = 0xFFFFFFFF;
            desc.Shaders[2] = 0x1234;
            desc.VertexMaterials.Store(0, materials[0]);
            desc.VertexMaterials.Store(2, materials[2]);
            EnbW3DAssetManager.Instance!.AddPrototype(new EnbMeshPrototype(new EnbMeshClass { Model = model }));
            int modelRefs = model.RefCount, textureRefs = textures[0].RefCount, materialRefs = materials[0].RefCount;
            var land = new EnbLandClass();
            Assert.True(land.Setup(dx8, factory, "land.ini", false));
            Assert.Equal(-3.5f, land.SeaLevel);
            Assert.Equal(new[] { 2f, 1f, 1f, 5f }, land.SeaDetailScales);
            Assert.Equal(2, land.SeaPassCount);
            Assert.Equal(textures[..4], land.SeaTextures);
            Assert.Equal(textureRefs + 1, textures[0].RefCount);
            Assert.Equal(textures[4].RefCount, textures[5].RefCount);
            Assert.Equal(new[] { materials[0], null }, land.SeaVertexMaterials);
            Assert.Equal(materialRefs + 1, materials[0].RefCount);
            // 0x80300: 0x200 and 0x80000 cleared, 0x100 set; 0xFFFFFFFF loses the same two bits.
            Assert.Equal(new uint[] { 0x100, 0xFFF7FDFF }, land.Shaders150);
            // 0093EDB0's reference is let go when the model has been read (retail keeps it).
            Assert.Equal(modelRefs, model.RefCount);
            return 0;
        });

    [Fact]
    public void WithoutASwatchOnlyTheShaderBitsChange()
        => EnbTextureLoadTests.WithFiles((dx8, device, factory) =>
        {
            Files(factory, "h.hgt", "");
            var land = new EnbLandClass();
            Assert.True(land.Setup(dx8, factory, "land.ini", false));
            Assert.Equal(0, land.SeaPassCount);
            Assert.All(land.SeaTextures, Assert.Null);
            // 0x8441B: 0x80000 cleared, 0x100 set, 0x200 already clear.
            Assert.Equal(new uint[] { 0x0451B, 0x0451B }, land.Shaders150);
            return 0;
        });
}
