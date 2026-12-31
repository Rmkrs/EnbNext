namespace EnbNext.RetailRender.Tests;

// The detail map comes through the static EnbW3DAssetManager.Instance, which EnbTextureLoadTests.WithFiles sets.
[Collection("RetailRenderStatics")]
public sealed class EnbLandTextureTests
{
    private static byte[] Text(string s) => System.Text.Encoding.Latin1.GetBytes(s);

    [Fact]
    public void ABlankTextureIsLoadedWithItsFiltersAndPoolZeroIsRegisteredForRecovery()
        => EnbTextureLoadTests.WithFiles((dx8, device, factory) =>
        {
            int serial = dx8.TextureSerial;
            dx8.TextureClock = 1234;
            var managed = EnbTextureClass.CreateBlank(dx8, 8, 8, 2, 1, 2, false);
            Assert.True(managed.Loaded);
            Assert.True(managed.Byte0F);
            Assert.False(managed.AllowCompression);
            Assert.Equal((3, 3, 0, 0, 0), (managed.MinFilter, managed.MagFilter, managed.MipFilter, managed.AddressU, managed.AddressV));
            Assert.Equal((8, 8, 2, 2), (managed.Width, managed.Height, managed.Format, managed.Pool));
            Assert.Equal("", managed.Name);
            Assert.Equal(0u, managed.InactivityTime);
            Assert.Equal(1234u, managed.LastUsed);
            Assert.Equal(serial, managed.Serial);
            Assert.False(managed.RecoveryRegistered);
            Assert.NotNull(managed.Surface);
            Assert.Equal(2, device.TextureRequests[^1].Placement);
            Assert.Empty(dx8.TextureRecovery.Items());

            var dynamic = EnbTextureClass.CreateBlank(dx8, 8, 4, 0x14, 3, 0, false);
            Assert.True(dynamic.AllowCompression);
            Assert.Equal(3, dynamic.MipFilter);
            Assert.True(dynamic.RecoveryRegistered);
            Assert.Equal(0, device.TextureRequests[^1].Placement);
            var entry = Assert.IsType<EnbBlankTextureRecoveryEntry>(Assert.Single(dx8.TextureRecovery.Items()));
            Assert.Same(dynamic, entry.Texture);
            Assert.Equal((8, 4, 3, 0x14, false), (entry.Width, entry.Height, entry.MipLevels, entry.Format, entry.RenderTarget));
            dynamic.SetMipFilter(2);
            Assert.Equal(2, dynamic.MipFilter);
            return 0;
        });

    [Fact]
    public void SetupDownsamplesA32BitColourMapAndTakesTheDetailMap()
        => EnbTextureLoadTests.WithFiles((dx8, device, factory) =>
        {
            dx8.Caps!.DeviceCaps = dx8.Caps.DeviceCaps with { MaxTextureWidth = 2, MaxTextureHeight = 2 };
            factory.Files["land.ini"] = new ByteFile(Text("[LAND]\nCOLOR_MAP=c.tga\nDETAIL_MAP=d.tga\nPatch_Grid_Width=1\n[HEIGHTMAP]\nHEIGHT_MAP=h.hgt\n"));
            factory.Files["h.hgt"] = new ByteFile(Text("P2 4 4 255 1 1 1 1 1 1 1 1 1 1 1 1 1 1 1 1"));
            factory.Files["h.pld"] = new ByteFile([]) { Available = false, Name = "h.pld" };
            var pixels = new byte[4 * 4 * 4];
            for (int i = 0; i < 16; i++)
            {
                pixels[i * 4] = (byte)i;
                pixels[i * 4 + 1] = (byte)(2 * i);
                pixels[i * 4 + 2] = (byte)(3 * i);
                pixels[i * 4 + 3] = (byte)(4 * i);
            }
            // Descriptor 0x20 with FLIP_TGA clear: the toggle clears it, so 009D2C10 does not flip the rows.
            factory.Files["c.tga"] = new ByteFile(EnbTextureLoadTests.Tga(4, 4, 32, 0x20, pixels));
            factory.Files["d.tga"] = new ByteFile(EnbTextureLoadTests.Tga(4, 4, 32));
            var land = new EnbLandClass();
            Assert.True(land.Setup(dx8, factory, "land.ini", true));
            Assert.Equal(2u, land.HeightField!.Size);
            Assert.False(land.SixteenBitDisplay);
            Assert.Equal((2, 2, 2, 2), (land.Texture120!.Format, land.Texture120.Pool, land.Texture120.Width, land.Texture120.MipFilter == 0 ? 2 : -1));
            foreach (var t in land.Textures118)
            {
                Assert.Equal((2, 2, 0, 0), (t!.MinFilter, t.MagFilter, t.MipFilter, t.Pool));
                Assert.True(t.RecoveryRegistered);
            }
            Assert.Equal(2, dx8.TextureRecovery.Items().Length);
            // f = 4 / 2: each output is the floored mean of a 2x2 block.
            Assert.Equal(new byte[] { 2, 5, 7, 4, 9, 13, 10, 21, 31, 12, 25, 37 }, land.ColorMapRgb);
            Assert.Equal(new byte[] { 10, 18, 42, 50 }, land.ColorMapAlpha);
            var detail = land.DetailTexture!;
            Assert.True(detail.Loaded);
            Assert.Equal((2, 2, 2), (detail.MinFilter, detail.MagFilter, detail.MipFilter));
            Assert.True(land.VertexMaterial!.Dirty);
            Assert.False(land.VertexMaterial.Lighting);
            Assert.Equal(0xB9411Bu, land.Shader);
            return 0;
        });

    [Fact]
    public void SetupCopiesA24BitColourMapWholeAndFailsWithoutOne()
        => EnbTextureLoadTests.WithFiles((dx8, device, factory) =>
        {
            factory.Files["land.ini"] = new ByteFile(Text("[LAND]\nCOLOR_MAP=c.tga\nDETAIL_MAP=d.tga\nPatch_Grid_Width=1\n[HEIGHTMAP]\nHEIGHT_MAP=h.hgt\n"));
            factory.Files["h.hgt"] = new ByteFile(Text("P2 2 2 255 1 1 1 1"));
            factory.Files["h.pld"] = new ByteFile([]) { Available = false, Name = "h.pld" };
            factory.Files["d.tga"] = new ByteFile(EnbTextureLoadTests.Tga(4, 4, 32));
            var land = new EnbLandClass();
            Assert.False(land.Setup(dx8, factory, "land.ini", false));
            Assert.Null(land.ColorMapRgb);
            var pixels = Enumerable.Range(1, 12).Select(i => (byte)i).ToArray();
            factory.Files["c.tga"] = new ByteFile(EnbTextureLoadTests.Tga(2, 2, 24, 0x20, pixels));
            land = new EnbLandClass();
            Assert.True(land.Setup(dx8, factory, "land.ini", false));
            Assert.Equal(pixels, land.ColorMapRgb);
            Assert.Null(land.ColorMapAlpha);
            Assert.Equal(0x29411Bu, land.Shader);
            return 0;
        });
}
