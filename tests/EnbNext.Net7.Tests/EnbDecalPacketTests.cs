using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The decals and the name of a ship, and what the packets with them do.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbDecalPacketTests : EnbEffectPacketTestBase, IDisposable
{
    private const uint PlainShader = 0x985B3 & ~0x200u | 0x100, NothingShader = 0x9441B & ~0x10018u;
    private readonly EnbW3DAssetManager? _savedAssets = EnbW3DAssetManager.Instance;
    private readonly EnbGameAssetManager _assets;
    private readonly EnbDecalDefinitionManager _decals;
    private readonly EnbMeshClass _swatch;
    private readonly EnbTextureClass _swatchTexture;

    private sealed class Proto(string name, Func<EnbRenderObjClass> make) : EnbPrototypeClass
    {
        public override string? GetName() => name;
        public override int GetClassId() => 0;
        public override EnbRenderObjClass Create() => make();
        public override void Destroy() { }
    }

    private sealed class Tree(params EnbRenderObjClass[] parts) : EnbRenderObjClass
    {
        public override int GetClassId() => 0x18;
        public override EnbRenderObjClass Clone() => new Tree(parts);
        public override int GetNumSubObjects() => parts.Length;
        public override EnbRenderObjClass? GetSubObject(int index)
        {
            parts[index].AddRef();
            return parts[index];
        }
    }

    // Letters where the pixels are white; 64 x high.
    private static byte[] Font(int high)
    {
        var bytes = new byte[18 + 256 * high * 4];
        (bytes[2], bytes[13], bytes[14], bytes[16], bytes[17]) = (2, 1, (byte)high, 32, 0x28);
        for (int y = 0; y < high; y++)
            for (int x = 0; x < 240; x++)
                if (x % 3 != 0) bytes.AsSpan(18 + (y * 256 + x) * 4, 4).Fill(0xFF);
        return bytes;
    }

    public EnbDecalPacketTests()
    {
        var files = new EnbTextStyleLoadFiles()
            .Add("decal_textures.ini", "[Decal0000]\nFile=a.tga\n[Decal0001]\nFile=b.tga\nTextureWrap=0\n[Decal0002]\nOther=1\n[Decal0004]\nFile=never.tga\n")
            .Add("secret_decal_textures.ini", "[Decal0000]\nFile=s.tga\n")
            .Add("decal_swatches.ini", "[Decal00]\nSwatch=PAINT\n[Decal01]\nOther=1\n[Decal02]\nSwatch=nothere\n[Decal03]\nSwatch=TREE\n[Decal04]\nSwatch=PAINT\n[Decal05]\nSwatch=PAINT\n")
            .AddBytes("ship_font.tga", Font(16));
        _assets = new EnbGameAssetManager { Dx8 = EnbTextStyleLoadFiles.Display(800, 600), FileFactory = files };
        EnbW3DAssetManager.Instance = _assets;
        _swatchTexture = _assets.GetTexture("paint.tga", 0, 0, true)!;
        _swatch = Mesh("PAINT");
        var material = _swatch.Model!.CurrentMaterial;
        material.PassCount = 2;
        material.SetTexture(_swatchTexture, 1, 1);
        (material.Shaders[0], material.Shaders[1]) = (0x11, 0x22);
        material.SetVertexMaterial(new EnbVertexMaterialClass { Name = "second" }, 1);
        _assets.AddPrototype(new Proto("PAINT", () => { _swatch.AddRef(); return _swatch; }));
        _assets.AddPrototype(new Proto("TREE", static () => new Tree()));
        _decals = new EnbDecalDefinitionManager(_assets, files);
        Client.DecalDefinitions1334 = _decals;
    }

    void IDisposable.Dispose()
    {
        _decals.Destroy();
        Dispose();
        EnbW3DAssetManager.Instance = _savedAssets;
    }

    private static EnbMeshClass Mesh(string name)
    {
        var model = new EnbMeshModelClass { Name = name };
        model.CurrentMaterial.PassCount = 1;
        var material = new EnbVertexMaterialClass { Name = "own" };
        model.CurrentMaterial.SetVertexMaterial(material, 0);
        model.MaterialInfo.VertexMaterials.Add(material);
        return new EnbMeshClass { Model = model };
    }

    private static string? Shows(EnbMeshClass mesh, int pass = 0, int stage = 0) => mesh.Model!.CurrentMaterial.Textures[pass * 2 + stage]?.Name;

    private static uint Shader(EnbMeshClass mesh) => mesh.Model!.CurrentMaterial.Shaders[0];

    private EnbDecalMaterial Filled(int number, Vector4 colour)
    {
        EnbDecalMaterial material = default;
        material.Assign(in _decals.Nothing);
        _decals.Fill(number, colour, ref material);
        return material;
    }

    private static EnbPacketTestFrame Decals(int id, params (int Slot, int Number, Vector4 Colour)[] decals)
    {
        var body = new EnbPacketTestFrame().Int(id).Short((short)decals.Length);
        foreach (var (slot, number, c) in decals) body.Int(slot, number).Float(c.X, c.Y, c.Z, c.W);
        return body;
    }

    private static EnbPacketTestFrame Name(int id, string name, float r = 0.25f)
    {
        var body = new EnbPacketTestFrame().Int(id);
        for (int i = 0; i < 0x20; i++) body.Byte(i < name.Length ? (byte)name[i] : (byte)0);
        return body.Float(r, 0.5f, 0.75f);
    }

    [Fact]
    public void TheFilesGiveTheirNumbers()
    {
        Assert.Equal((3, 1, 6), (_decals.TextureCount, _decals.SecretCount, _decals.SwatchCount));
        Assert.Equal([0x90, 0x91, 0x8B, 0x8C, 0x84, 0x85], Lines);
        foreach (var (number, name) in new[] { (0, "a.tga"), (1, "b.tga"), (2, "default.tga"), (1000, "s.tga") })
        {
            var material = Filled(number, Vector4.One);
            var texture = material.Textures[0]!;
            Assert.Equal((1, name, 1, 1, PlainShader), (material.PassCount, texture.Name, texture.AddressU, texture.AddressV, material.Shaders[0]));
            Assert.Null(material.Textures[1]);
            Assert.True(material.Materials[0]!.Dirty && material.Materials[0]!.Lighting);
            material.Release();
        }
    }

    /// <summary>The installed files: every swatch is a mesh, and the letters are as high as retail wants them.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheInstalledFilesAreWhole()
        => EnbOpenGlDX8DeviceTests.WithDeviceAndGl((_, gl) =>
        {
            var paths = EnbNext.Assets.EnbInstalledAssetLocator.TryLocate()!;
            var files = new EnbRetailFileFactory(new EnbNext.Assets.EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, EnbNext.Assets.EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)));
            try
            {
                Assert.True(EnbRetailHost.Start(gl, files, paths.ClientExecutablePath, null, 640, 480), EnbRetailHost.Diagnostic);
                Lines.Clear();
                var decals = new EnbDecalDefinitionManager(EnbW3DAssetManager.Instance!, files);
                Assert.Empty(Lines);
                Assert.True(decals.TextureCount > 10 && decals.SwatchCount > 0, $"{decals.TextureCount} textures, {decals.SecretCount} secret, {decals.SwatchCount} swatches");
                for (int i = 1; i <= decals.SwatchCount; i++)
                {
                    EnbDecalMaterial material = default;
                    decals.Fill(-i, Vector4.One, ref material);
                    Assert.True(material.PassCount is > 0 and <= 4 && material.Materials[0] != null);
                    material.Release();
                }
                decals.Destroy();
                var font = new EnbInterfaceFont("ship_font.tga", 1, 1f);
                Assert.Equal(16, font.Height());
                font.Release();
            }
            finally
            {
                EnbRetailHost.Stop();
                EnbW3DAssetManager.Instance = _assets;
            }
        });

    [Theory]
    [InlineData(-1)]
    [InlineData(-5)]
    [InlineData(-6)]
    public void ASwatchIsTheMaterialOfItsMesh(int number)
    {
        var material = Filled(number, new Vector4(0.5f));
        Assert.Equal((2, 0x11u, 0x22u, "own", "second"), (material.PassCount, material.Shaders[0], material.Shaders[1], material.Materials[0]!.Name, material.Materials[1]!.Name));
        Assert.Same(_swatchTexture, material.Textures[3]);
        Assert.Null(material.Textures[0]);
        material.Release();
        Assert.Equal(5, _swatchTexture.RefCount - 1);      // the asset manager's table, the mesh, three swatches
    }

    [Theory]
    [InlineData(-2)]
    [InlineData(-3)]
    [InlineData(-4)]
    public void ASwatchThatCouldNotBeReadIsPlain(int number)
    {
        var material = Filled(number, Vector4.One);
        Assert.Equal((1, PlainShader), (material.PassCount, material.Shaders[0]));
        Assert.Null(material.Textures[0]);
        material.Release();
    }

    [Theory]
    [InlineData(3, 0x9D)]
    [InlineData(999, 0x9D)]
    [InlineData(-7, 0x9D)]
    [InlineData(int.MinValue, 0x9D)]
    [InlineData(1001, 0x9F)]
    [InlineData(int.MaxValue, 0x9F)]
    public void ANumberThereIsNotIsReported(int number, int line)
    {
        Lines.Clear();
        var material = Filled(number, Vector4.One);
        Assert.Equal([line], Lines);
        Assert.Equal((1, NothingShader), (material.PassCount, material.Shaders[0]));
        material.Release();
    }

    [Theory]
    [InlineData(1f, false)]
    [InlineData(0.99609375f, false)]
    [InlineData(0.99609f, true)]
    [InlineData(1.00390625f, false)]
    [InlineData(1.004f, true)]
    [InlineData(float.NaN, true)]
    public void AColourThatIsNotWhiteHasAMaterialOfItsOwn(float value, bool own)
    {
        var plain = Filled(0, Vector4.One);
        for (int i = 0; i < 4; i++)
        {
            var colour = Vector4.One;
            colour[i] = value;
            var material = Filled(0, colour);
            var vertex = material.Materials[0]!;
            Assert.Equal(own, !ReferenceEquals(plain.Materials[0], vertex));
            if (own)
            {
                Assert.Equal((new Vector3(colour.X, colour.Y, colour.Z), new Vector3(colour.X, colour.Y, colour.Z), colour.W, true, 1),
                    (vertex.GetAmbient(), vertex.GetDiffuse(), vertex.GetOpacity(), vertex.Lighting, vertex.RefCount));
            }
            material.Release();
        }
        Assert.Equal(Vector3.One, plain.Materials[0]!.GetDiffuse());
        plain.Release();
    }

    [Fact]
    public void TheEndLetsAllGo()
    {
        int before = _swatchTexture.RefCount;
        var other = new EnbDecalDefinitionManager(_assets, _assets.FileFactory!);
        Assert.Equal(before + 3, _swatchTexture.RefCount);
        EnbDecalMaterial material = default;
        other.Fill(0, Vector4.One, ref material);
        var texture = material.Textures[0]!;
        material.Release();
        int held = texture.RefCount;
        other.Destroy();
        Assert.Equal((before, held - 1), (_swatchTexture.RefCount, texture.RefCount));
    }

    [Fact]
    public void ThePlacesOfAShipShowTheirDecals()
    {
        EnbMeshClass zero = Mesh("SHIP.decal00"), one = Mesh("DECAL01b"), empty = Mesh("a.Decal02"), hull = Mesh("SHIP.hull"), longer = Mesh("x.y.decal00"), bare = Mesh("decal1"),
            letters = Mesh("decal0x");
        var shared = zero.Model!;
        shared.AddRef();
        Add(5, new Tree(zero, new Tree(one, empty), hull, longer, bare, letters));
        Run(0x10, Decals(5, (0, 2, Vector4.One), (1, -1, Vector4.One), (0, 0, new Vector4(0.5f, -1f, 3f, float.NaN))));
        Assert.Empty(Lines);
        Assert.Equal(("a.tga", "paint.tga", null, null), (Shows(zero), Shows(one, 1, 1), Shows(empty), Shows(hull)));
        Assert.Equal((PlainShader, 0x11u, NothingShader), (Shader(zero), Shader(one), Shader(empty)));
        Assert.Equal((1, 2, 1), (zero.Model!.CurrentMaterial.PassCount, one.Model!.CurrentMaterial.PassCount, empty.Model!.CurrentMaterial.PassCount));
        var vertex = zero.Model!.CurrentMaterial.VertexMaterials[0]!;
        Assert.Equal((new Vector3(0.5f, 0f, 1f), 0f), (vertex.GetDiffuse(), vertex.GetOpacity()));
        foreach (var other in new[] { hull, longer, bare, letters }) Assert.Equal("own", other.Model!.CurrentMaterial.VertexMaterials[0]!.Name);

        // The model that others have too stays as it was.
        Assert.NotSame(shared, zero.Model);
        Assert.Equal("own", shared.CurrentMaterial.VertexMaterials[0]!.Name);

        var info = one.GetMaterialInfo();
        Assert.Equal((1, 2, "second"), (info.Textures.Count, info.VertexMaterials.Count, info.VertexMaterials[1]!.Name));
        info.ReleaseRef();
        Assert.Equal(1, one.RefCount);
    }

    [Fact]
    public void APlaceBeyondTheLastIsReportedAndIsTheLast()
    {
        EnbMeshClass last = Mesh("decal15"), beyond = Mesh("decal16"), first = Mesh("decal00");
        Add(5, new Tree(last, beyond, first));
        Run(0x10, Decals(5, (99, 0, Vector4.One), (-1, 1, Vector4.One)));
        Assert.Equal([0x1B1, 0x1B1, 0x3B], Lines);
        Assert.Equal(("b.tga", "b.tga", null), (Shows(last), Shows(beyond), Shows(first)));
        Assert.Equal(NothingShader, Shader(first));
    }

    [Fact]
    public void ANewPacketLetsGoOfTheOldDecals()
    {
        var mesh = Mesh("decal00");
        Add(5, mesh);
        var texture = Filled(1, Vector4.One);
        int before = texture.Textures[0]!.RefCount;
        for (int i = 0; i < 3; i++)
        {
            Run(0x10, Decals(5, (0, 1, Vector4.One)));
            Assert.Equal(before + 2, texture.Textures[0]!.RefCount);       // the model and its info
        }
        var vertex = texture.Materials[0]!;
        int counted = vertex.RefCount;
        Assert.Equal(7, counted);               // the definitions with three swatches, the one above, the model and its info
        Run(0x10, Decals(5));
        Assert.Equal((before, counted - 2), (texture.Textures[0]!.RefCount, vertex.RefCount));
        texture.Release();
    }

    [Fact]
    public void WithoutAnObjectAModelOrTheDecalsNothingHappens()
    {
        Lines.Clear();
        Run(0x10, Decals(9, (0, 0, Vector4.One)));
        Run(0xB2, Name(9, "x"));
        Assert.Empty(Lines);
        var bare = Add(6);
        Run(0x10, Decals(6, (0, 0, Vector4.One)));
        Assert.Equal([0], Lines);
        Lines.Clear();
        Run(0xB2, Name(6, "Bare"));
        Assert.Equal([0], Lines);
        Assert.Equal("Bare", bare.Text0D8.ToString());
        Client.DecalDefinitions1334 = null;
        var mesh = Mesh("decal00");
        Add(5, mesh);
        Run(0x10, Decals(5, (0, 0, Vector4.One)));
        Assert.Equal([0], Lines);
        Assert.Equal("own", mesh.Model!.CurrentMaterial.VertexMaterials[0]!.Name);
    }

    [Fact]
    public void TheNameStandsOnTheShip()
    {
        EnbMeshClass plate = Mesh("SHIP.NameDecal"), more = Mesh("namedecal2"), hull = Mesh("SHIP.hull"), less = Mesh("namedeca");
        var obj = Add(5, new Tree(plate, more, hull, less));
        Run(0xB2, Name(5, "Wanderer"));
        Assert.Empty(Lines);
        Assert.Equal("Wanderer", obj.Text0D8.ToString());
        foreach (var mesh in new[] { plate, more })
        {
            var material = mesh.Model!.CurrentMaterial;
            var texture = material.Textures[0]!;
            Assert.Equal((2, 2, 0x9441Bu | 0x40000), (texture.MinFilter, texture.MagFilter, material.Shaders[0]));
            Assert.Equal(4, texture.RefCount);                               // two models, two infos
            var vertex = material.VertexMaterials[0]!;
            Assert.Equal(("own", new Vector3(0.25f, 0.5f, 0.75f), new Vector3(0.25f, 0.5f, 0.75f)), (vertex.Name, vertex.GetAmbient(), vertex.GetDiffuse()));
            var info = mesh.GetMaterialInfo();
            Assert.Equal((1, 1), (info.Textures.Count, info.VertexMaterials.Count));
            Assert.Same(vertex, info.VertexMaterials[0]);
            info.ReleaseRef();
        }
        Assert.Null(hull.Model!.CurrentMaterial.Textures[0]);
        Assert.Null(less.Model!.CurrentMaterial.Textures[0]);
    }

    [Fact]
    public void ANameOf32LettersEndsThere()
    {
        var obj = Add(5, Mesh("namedecal"));
        string name = new('W', 0x20);
        Run(0xB2, Name(5, name, BitConverter.UInt32BitsToSingle(0x41414141)));
        Assert.Equal(name, obj.Text0D8.ToString());
        Run(0xB2, Name(5, ""));
        Assert.Equal("", obj.Text0D8.ToString());
        Assert.Empty(Lines);
    }

    [Theory]
    [InlineData(0, 0x185)]
    [InlineData(1, 0x186)]
    [InlineData(2, 0x187)]
    [InlineData(3, 0x191)]
    public void AModelTheNameDoesNotFitIsReported(int what, int line)
    {
        var mesh = Mesh("namedecal");
        var material = mesh.Model!.CurrentMaterial;
        (material.PolygonCount, material.VertexCount) = (1, 1);
        if (what == 0) material.SetVertexVertexMaterial(0, material.VertexMaterials[0], 0);
        if (what == 1) material.SetPolygonTexture(0, _swatchTexture, 0, 0);
        if (what == 2) material.SetPolygonShader(0, 5, 0);
        if (what == 3) material.SetVertexMaterial(null, 0);
        Add(5, mesh);
        Run(0xB2, Name(5, "x"));
        Assert.Equal([line], Lines);
        Assert.Equal(what == 3, mesh.Model!.CurrentMaterial.Textures[0] != null);
        Assert.Equal(1, mesh.Model!.MaterialInfo.RefCount);
    }

    [Fact]
    public void AFontOfAnotherHeightWritesNothing()
    {
        ((EnbTextStyleLoadFiles)_assets.FileFactory!).AddBytes("ship_font.tga", Font(12));
        var mesh = Mesh("namedecal");
        Add(5, mesh);
        Run(0xB2, Name(5, "x"));
        Assert.Equal([0x1DD], Lines);
        Assert.Null(mesh.Model!.CurrentMaterial.Textures[0]);
    }
}
