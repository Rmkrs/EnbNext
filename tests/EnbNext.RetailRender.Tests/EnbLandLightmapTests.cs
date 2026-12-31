namespace EnbNext.RetailRender.Tests;

// The lightmap gate of 004691D0 (from its asm), the .pld load 0046EB60 / save 0046ECF0 and the start of the compute
// 0046E670 (0046EF60). The detail map comes through the static EnbW3DAssetManager.Instance, which
// EnbTextureLoadTests.WithFiles sets.
[Collection("RetailRenderStatics")]
public sealed class EnbLandLightmapTests
{
    private static byte[] Text(string s) => System.Text.Encoding.Latin1.GetBytes(s);

    private sealed class Scene : IDisposable
    {
        public readonly string Directory = Path.Combine(Path.GetTempPath(), "enb-pld-" + Guid.NewGuid().ToString("N"));
        public string Pgm => Path.Combine(Directory, "H.PGM");
        public string Pld => Path.Combine(Directory, "h.pld").ToLowerInvariant();
        public ByteFile PgmFile = null!, PldFile = null!, ColourFile = null!, IniFile = null!;

        public Scene(TestFileFactory factory, string extra = "")
        {
            System.IO.Directory.CreateDirectory(Directory);
            IniFile = new ByteFile(Text("[LAND]\nCOLOR_MAP=c.tga\nDETAIL_MAP=d.tga\nPatch_Grid_Width=1\n[HEIGHTMAP]\nHEIGHT_MAP=" + Pgm + "\n" + extra));
            factory.Files["land.ini"] = IniFile;
            PgmFile = new ByteFile(Text("P2 16 16 255 " + string.Join(' ', Enumerable.Range(0, 256).Select(i => (i * 7) % 200))));
            factory.Files[Pgm] = PgmFile;
            ColourFile = new ByteFile(EnbTextureLoadTests.Tga(16, 16, 24, 0x20));
            factory.Files["c.tga"] = ColourFile;
            factory.Files["d.tga"] = new ByteFile(EnbTextureLoadTests.Tga(4, 4, 32));
            PldFile = new ByteFile([]) { Name = Pld, Available = false };
            factory.Files[Pld] = PldFile;
        }

        public void Dispose() { try { System.IO.Directory.Delete(Directory, true); } catch (IOException) { } }
    }

    // A .pld for an n-sample field (the scenes' 16x16 or Land()'s 2x2): the count dword, each block filled from its own
    // start byte, the 0x100 table entries i * 3 + j.
    private static void WritePld(string path, int count = 4, int n = 4)
    {
        using var w = new BinaryWriter(File.Create(path));
        w.Write(count);
        for (int i = 0; i < n; i++) w.Write((byte)(0x10 + i));
        for (int i = 0; i < n * 2; i++) w.Write((byte)(0x20 + i));
        for (int i = 0; i < n * 2; i++) w.Write((byte)(0x30 + i));
        for (int i = 0; i < n; i++) w.Write((byte)(0x40 + i));
        for (int i = 0; i < n; i++) w.Write((byte)(0x50 + i));
        for (int i = 0; i < n; i++) w.Write((byte)(0x60 + i));
        for (int i = 0; i < 0x300; i++) w.Write((float)i);
    }

    [Fact]
    public void ANewerPldIsLoaded()
        => EnbTextureLoadTests.WithFiles((dx8, device, factory) =>
        {
            using var scene = new Scene(factory);
            WritePld(scene.Pld, 256, 256);
            scene.PldFile.Available = true;
            scene.PldFile.DateTime = 100;
            scene.PgmFile.DateTime = 99;
            scene.ColourFile.DateTime = 99;
            scene.IniFile.DateTime = 99;
            var land = new EnbLandClass();
            Assert.True(land.Setup(dx8, factory, "land.ini", false));
            Assert.Equal(new byte[] { 0x10, 0x11, 0x12, 0x13 }, land.Field1E4![..4]);
            Assert.Equal(Enumerable.Range(0x20, 8).Select(i => (byte)i), land.Field1E8![..8]);
            Assert.Equal(Enumerable.Range(0x30, 8).Select(i => (byte)i), land.Field1EC![..8]);
            Assert.Equal(new byte[] { 0x60, 0x61, 0x62, 0x63 }, land.Field1F8![..4]);
            Assert.Equal(767f, land.Field1FC[0x2FF]);
            // The compute did not run: +0xE4 keeps its zeros.
            Assert.Equal(0f, land.FieldE4![0]);
            return 0;
        });

    [Theory]
    [InlineData(100, 99, 99, false)]  // no .pld
    [InlineData(100, 100, 99, true)]  // the PGM as new as the .pld (SETA is strict)
    [InlineData(100, 99, 100, true)]  // the colour map as new as the .pld
    public void AnOlderOrMissingPldIsComputed(uint pld, uint pgm, uint colour, bool available)
        => EnbTextureLoadTests.WithFiles((dx8, device, factory) =>
        {
            using var scene = new Scene(factory);
            WritePld(scene.Pld, 256, 256);
            scene.PldFile.Available = available;
            scene.PldFile.DateTime = pld;
            scene.PgmFile.DateTime = pgm;
            scene.ColourFile.DateTime = colour;
            var land = new EnbLandClass();
            Assert.True(land.Setup(dx8, factory, "land.ini", false));
            // 0046EF60 ran: +0xE4 = 1 / (i + 1) for i < size * 2 - 1.
            Assert.Equal(31, land.FieldE4!.Length);
            Assert.Equal(new[] { 1f, 0.5f, 1f / 3f }, land.FieldE4[..3]);
            // 0046F120 copied the table, and the save 0046ECF0 wrote what the compute left.
            Assert.Equal(EnbLandClass.NormalTable, land.Field1FC);
            var saved = File.ReadAllBytes(scene.Pld);
            Assert.Equal(4 + 256 * 8 + 0xC00, saved.Length);
            Assert.Equal(land.Field1E4, saved[4..260]);
            return 0;
        });

    [Fact]
    public void TheLandIniNewerThanThePldForcesTheCompute()
        => EnbTextureLoadTests.WithFiles((dx8, device, factory) =>
        {
            using var scene = new Scene(factory);
            WritePld(scene.Pld, 256, 256);
            scene.PldFile.Available = true;
            scene.PldFile.DateTime = 100;
            scene.IniFile.DateTime = 101;
            var land = new EnbLandClass();
            Assert.True(land.Setup(dx8, factory, "land.ini", false));
            // The compute ran: 0046F120 copied the client table over the .pld one.
            Assert.Equal(EnbLandClass.NormalTable, land.Field1FC);
            return 0;
        });

    [Fact]
    public void AShadowSectionWhoseAssetIsMissingIsSkipped()
        => EnbTextureLoadTests.WithFiles((dx8, device, factory) =>
        {
            using var scene = new Scene(factory, "[SHADOW0]\nAsset=nothing\n[SHADOW1]\nAsset=\n");
            var land = new EnbLandClass();
            Assert.True(land.Setup(dx8, factory, "land.ini", false));
            return 0;
        });

    [Fact]
    public void TheSaveWritesWhatTheLoadReads()
    {
        string dir = Path.Combine(Path.GetTempPath(), "enb-pld-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string a = Path.Combine(dir, "a.pld"), b = Path.Combine(dir, "b.pld");
            WritePld(a);
            var land = Land();
            Assert.True(land.LoadLightmap(a));
            land.SaveLightmap(b);
            Assert.Equal(File.ReadAllBytes(a), File.ReadAllBytes(b));
            Assert.Equal(4 + 4 * 8 + 0xC00, new FileInfo(b).Length);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void TheLoadRefusesAnotherCountATruncatedFileAndNoFile()
    {
        string dir = Path.Combine(Path.GetTempPath(), "enb-pld-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string a = Path.Combine(dir, "a.pld");
            WritePld(a, count: 5);
            Assert.False(Land().LoadLightmap(a));
            WritePld(a);
            var bytes = File.ReadAllBytes(a);
            File.WriteAllBytes(a, bytes[..^1]);
            var land = Land();
            Assert.False(land.LoadLightmap(a));
            // The blocks before the short read stay written.
            Assert.Equal(new byte[] { 0x60, 0x61, 0x62, 0x63 }, land.Field1F8);
            Assert.False(Land().LoadLightmap(Path.Combine(dir, "none.pld")));
        }
        finally { Directory.Delete(dir, true); }
    }

    private static EnbLandClass Land()
    {
        var field = new EnbLandHeightField { Size = 2, Count = 4, Heights = new ushort[4] };
        return new EnbLandClass
        {
            HeightField = field,
            Field1E4 = new byte[4], Field1E8 = new byte[8], Field1EC = new byte[8],
            Field1F0 = new byte[4], Field1F4 = new byte[4], Field1F8 = new byte[4],
        };
    }

    [Fact]
    public void TheShadeTablesFollowTheArcTangentOfTheBitPatternFloats()
    {
        var land = Land();
        land.FieldE4 = new float[3];
        land.BuildShadeTables();
        for (int i = 0; i < 0x100; i += 0x11)
        {
            double x = BitConverter.Int32BitsToSingle((int)((uint)(i + 0x770) << 19 | 0x7FFFF));
            double a = Math.PI / 2 - Math.Atan(x);
            double f = (a - Math.Sin(2 * a) * 0.5) / (2 * Math.PI);
            double g = Math.Sin(a) * Math.Sin(a) / 8;
            Assert.Equal(f * 0.70710677, EnbLandClass.ShadeTables[i * 3], 5);
            Assert.Equal(f * -0.70710677, EnbLandClass.ShadeTables[3 * 0x300 + i * 3], 5);
            Assert.Equal(g, EnbLandClass.ShadeTables[7 * 0x300 + i * 3 + 2], 5);
        }
    }
}
