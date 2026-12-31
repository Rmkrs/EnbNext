namespace EnbNext.RetailRender.Tests;

// The land setup's last step 00466E70: the 0x90 displacement object at DAT_00BDC0D8 (00466BE0, the registry read
// 00468120 through the wrapper 009D1580 / 009D16A0 / 009D1680). The detail map comes through the static
// EnbW3DAssetManager.Instance, which EnbTextureLoadTests.WithFiles sets.
[Collection("RetailRenderStatics")]
public sealed class EnbLandClassTests
{
    private static byte[] Text(string s) => System.Text.Encoding.Latin1.GetBytes(s);

    private sealed class Hive : IEnbRegistryHive
    {
        public readonly Dictionary<string, object> Values = new();
        public readonly List<string> Calls = new();
        public bool Refuse;
        public IEnbRegistryKey? Create(string path) { Calls.Add("create " + path); return Refuse ? null : new Key(this); }
        public IEnbRegistryKey? Open(string path, uint access) { Calls.Add($"open {path} {access:X}"); return Refuse ? null : new Key(this); }

        private sealed class Key(Hive hive) : IEnbRegistryKey
        {
            public bool TryQueryDword(string name, out int value)
            {
                hive.Calls.Add("query " + name);
                value = hive.Values.TryGetValue(name, out var v) && v is int i ? i : 0;
                return hive.Values.TryGetValue(name, out v) && v is int;
            }
            public void Close() => hive.Calls.Add("close");
        }
    }

    private static T With<T>(IEnbRegistryHive? hive, bool readOnly, Func<EnbDX8Wrapper, TestFileFactory, T> body)
        => EnbTextureLoadTests.WithFiles((dx8, device, factory) =>
        {
            var (savedHive, savedReadOnly, savedCurrent) = (EnbRegistryClass.LocalMachine, EnbRegistryClass.ReadOnly, EnbLandDisplacement.Current);
            EnbRegistryClass.LocalMachine = hive;
            EnbRegistryClass.ReadOnly = readOnly;
            factory.Files["land.ini"] = new ByteFile(Text("[LAND]\nCOLOR_MAP=c.tga\nDETAIL_MAP=d.tga\nXDETAIL_SCALE=3\nYDETAIL_SCALE=5\nPatch_Grid_Width=1\n"
                + "[HEIGHTMAP]\nHEIGHT_MAP=h.hgt\n"));
            factory.Files["h.hgt"] = new ByteFile(Text("P2 2 2 255 1 2 3 4"));
            factory.Files["c.tga"] = new ByteFile(EnbTextureLoadTests.Tga(2, 2, 24, 0x20));
            factory.Files["d.tga"] = new ByteFile(EnbTextureLoadTests.Tga(4, 4, 32));
            try { return body(dx8, factory); }
            finally { (EnbRegistryClass.LocalMachine, EnbRegistryClass.ReadOnly, EnbLandDisplacement.Current) = (savedHive, savedReadOnly, savedCurrent); }
        });

    [Fact]
    public void WithoutTheKeyTheDefaultsAreTakenAndTheGateFailsOffMatrox()
        => With(null, false, (dx8, factory) =>
        {
            var land = new EnbLandClass();
            Assert.True(land.Setup(dx8, factory, "land.ini", false));
            var d = EnbLandDisplacement.Current!;
            Assert.Same(land.HeightField, d.HeightField);
            Assert.Equal((0x10, 0x100, 80000f), (d.BaseTessellationSize, d.DisplacementMapSize, d.TessellationRate));
            // DisplacementMappingEnabled defaults to 1, but the adapter is not 0x102B: +0x10 = 0 and +0x11 = 0.
            Assert.False(d.Enabled);
            Assert.False(d.Active);
            Assert.Equal(1, d.Field0C);
            Assert.Null(d.Quads);
            Assert.Null(d.DisplacementTexture);
            // Each setup makes a new object (the old one is not freed).
            Assert.True(new EnbLandClass().Setup(dx8, factory, "land.ini", false));
            Assert.NotSame(d, EnbLandDisplacement.Current);
            return 0;
        });

    [Fact]
    public void TheRegistryValuesAreReadAsDwordsWithCreate()
    {
        var hive = new Hive();
        hive.Values["DisplacementMappingEnabled"] = 0;
        hive.Values["BaseTessellationSize"] = 8;
        hive.Values["DisplacementMapSize"] = "512"; // not REG_DWORD: the default
        hive.Values["TessellationRate"] = 16777217; // FILD then FSTP float rounds to nearest
        With(hive, false, (dx8, factory) =>
        {
            Assert.True(new EnbLandClass().Setup(dx8, factory, "land.ini", false));
            var d = EnbLandDisplacement.Current!;
            Assert.Equal((false, 8, 0x100, 16777216f), (d.Enabled, d.BaseTessellationSize, d.DisplacementMapSize, d.TessellationRate));
            Assert.Equal(new[] { "create " + EnbLandDisplacement.RegistryPath, "query DisplacementMappingEnabled", "query BaseTessellationSize",
                "query DisplacementMapSize", "query TessellationRate", "close" }, hive.Calls);
            return 0;
        });
    }

    [Fact]
    public void ReadOnlyOpensWithKeyReadAndARefusedKeyTakesTheDefaults()
    {
        var hive = new Hive { Refuse = true };
        With(hive, true, (dx8, factory) =>
        {
            Assert.True(new EnbLandClass().Setup(dx8, factory, "land.ini", false));
            var d = EnbLandDisplacement.Current!;
            Assert.Equal((0x10, 0x100, 80000f), (d.BaseTessellationSize, d.DisplacementMapSize, d.TessellationRate));
            // Not open: no query and no RegCloseKey.
            Assert.Equal(new[] { "open " + EnbLandDisplacement.RegistryPath + " 20019" }, hive.Calls);
            return 0;
        });
    }

    [Theory]
    [InlineData(0x102Bu, 0xFFFF0103u, true)]
    [InlineData(0x102Bu, 0xFFFF0104u, false)]
    [InlineData(0x102Bu, 0xFFFF0203u, false)]
    [InlineData(0x10DEu, 0xFFFF0103u, false)]
    public void OnlyAMatroxAdapterWithPixelShader13TakesTheDeviceBranch(uint vendor, uint pixelShader, bool branch)
        => With(null, false, (dx8, factory) =>
        {
            dx8.AdapterIdentifier = new EnbD3DAdapterIdentifier { VendorId = vendor };
            dx8.Caps!.PixelShaderVersion = pixelShader;
            dx8.SystemModules = new EnbLandDisplacementTests.NoSystemModules();
            var land = new EnbLandClass();
            Assert.True(land.Setup(dx8, factory, "land.ini", false));
            var d = EnbLandDisplacement.Current!;
            // The device branch (EnbLandDisplacementTests): +0x11 stays set and the buffers, textures and shader exist.
            Assert.Equal((branch, branch), (d.Enabled, d.Active));
            Assert.Equal(branch, d.VertexShader != 0 && d.HeightTexture is not null && d.Quads is { Length: 15 * 15 });
            return 0;
        });
}
