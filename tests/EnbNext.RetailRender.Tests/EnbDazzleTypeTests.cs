using EnbNext.Assets;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbDazzleTypeTests : IDisposable
{
    public EnbDazzleTypeTests() => EnbDazzleTables.Reset();
    public void Dispose() => EnbDazzleTables.Reset();

    private const string Text = """
        [Lensflares_List]
        0=SunFlare
        1=  Other  
        [SunFlare]
        TextureName=flare.tga
        FlareCount=2
        FlareLocation1=0.5
        FlareSize1=50%
        FlareColor1=0.25,0.5,1
        FlareUV1=0,0,0.5,0.5
        FlareLocation2=-1
        FlareUV2=0.5,0.5,1
        [Other]
        FlareCount=0
        [Dazzles_List]
        0=SUN
        1=Lamp
        [SUN]
        DazzleTextureName=sun.tga
        HaloTextureName=halo.tga
        LensflareName=SunFlare
        HaloScaleX=3
        DazzleScaleY=10
        FadeoutStart=20
        FadeoutEnd=30
        DazzleTestColor=1,0.5,0.25
        DazzleColor= 0.1,0.2,0.3
        HaloColor=0.4,0.5,0.6
        UseCameraTranslation=0
        Radius=7
        [Lamp]
        LensflareName=sunflare
        """;

    [Fact]
    public void TheIniFillsBothTablesAsRetailDoes()
    {
        EnbDazzleTables.InitFromIni(EnbRetailIniDocument.Parse(Text));

        // 0096B5D0 over the 0x8441B the static initializers wrote.
        Assert.Equal((0x8441Bu & 0xFFF76437) | 0x14427, EnbDazzleTables.HaloShader);
        Assert.Equal((0x8441Bu & 0xFFF76433) | 0x14423, EnbDazzleTables.DazzleShader);
        Assert.Equal((0x8441Bu & 0xFFF66417) | 0x4400, EnbDazzleTables.Shader08);
        Assert.Equal((0x8441Bu & 0xFFF66497) | 0x4480, EnbDazzleTables.ShaderF4);

        Assert.Equal(2u, EnbDazzleTables.LensflareCount);
        var sun = EnbDazzleTables.Lensflares[0]!;
        Assert.Equal("SunFlare", sun.Name);
        Assert.Equal("flare.tga", sun.TextureName);
        Assert.Equal(2, sun.FlareCount);
        Assert.Equal([0.5f, -1f], sun.Locations!);
        Assert.Equal([0.5f, 1f], sun.Sizes!); // "50%" scans 50 then times 0.01f; a missing size is 1.0
        Assert.Equal([0.25f, 0.5f, 1f, 1f, 1f, 1f], sun.Colors!);
        Assert.Equal([0f, 0f, 0.5f, 0.5f, 0f, 0f, 1f, 1f], sun.UVs!); // three numbers are not four: the default
        var other = EnbDazzleTables.Lensflares[1]!;
        Assert.Equal("Other", other.Name); // IniGetString trims
        Assert.Null(other.Locations);

        Assert.Equal(2u, EnbDazzleTables.TypeCount);
        var type = EnbDazzleTables.Types[0]!;
        Assert.Equal("SUN", type.Name);
        Assert.Equal(0u, type.Id);
        Assert.False(type.UseCameraTranslation);
        Assert.Equal("sun.tga", type.DazzleTextureName);
        Assert.Equal("halo.tga", type.HaloTextureName);
        Assert.Equal(0u, type.LensflareIndex);
        Assert.Equal(3f, type.HaloScaleX);
        Assert.Equal(2f, type.HaloScaleY);
        Assert.Equal(100f, type.DazzleScaleX);
        Assert.Equal(10f, type.DazzleScaleY);
        Assert.Equal(400f, type.FadeoutStartSquared);
        Assert.Equal(900f, type.FadeoutEndSquared);
        Assert.Equal(new System.Numerics.Vector3(0.1f, 0.2f, 0.3f), type.DazzleColor);
        Assert.Equal(new System.Numerics.Vector3(0.4f, 0.5f, 0.6f), type.HaloColor);
        Assert.Equal(7f, type.Radius);
        Assert.Equal(7f, type.RadiusCopy);
        // 0xFF, b = ftol(0.25 * 255) = 63, g = ftol(0.5 * 255) = 127, r = 255.
        Assert.Equal(0xFF3F7FFFu, type.TestColor);
        Assert.Equal(0xF83878F8u, type.TestColorMasked);
        Assert.Equal(EnbDazzleTables.HaloShader, type.HaloShader);
        Assert.Equal(EnbDazzleTables.DazzleShader, type.DazzleShader);
        // strcmp is case-sensitive: no lens flare for "sunflare"; the defaults of 0096AC30.
        var lamp = EnbDazzleTables.Types[1]!;
        Assert.Equal(0xFFFFFFFFu, lamp.LensflareIndex);
        Assert.True(lamp.UseCameraTranslation);
        Assert.Equal(0.95f, lamp.HaloIntensity);
        Assert.Equal(0.05f, lamp.DazzleArea);
        Assert.Equal(0.5f, lamp.HistoryWeight);
        Assert.Equal(0xFFFFFFFFu, lamp.TestColor);
    }

    [Fact]
    public void AVectorWithoutThreeNumbersKeepsTheCallsWord()
    {
        // 009CBDE0 scans two numbers; the third word is the default's address word the call never writes (0).
        var ini = EnbRetailIniDocument.Parse("[Dazzles_List]\n0=A\n[A]\nHaloColor=1,2\n");
        EnbDazzleTables.InitFromIni(ini);
        Assert.Equal(new System.Numerics.Vector3(1f, 2f, 0f), EnbDazzleTables.Types[0]!.HaloColor);
    }

    [Fact]
    public void ADocumentWithoutSectionsLeavesTheShadersAlone()
    {
        EnbDazzleTables.InitFromIni(EnbRetailIniDocument.Parse(""));
        Assert.Equal(0x8441Bu, EnbDazzleTables.HaloShader);
        Assert.Equal(0u, EnbDazzleTables.TypeCount);
    }

    [Fact]
    public void AnEntryAtAnExistingIndexIsReplacedAndTheTableGrowsOnlyWhenShort()
    {
        EnbDazzleTables.AddLensflare(2, "a", 0, null, null, null, null);
        Assert.Equal(3u, EnbDazzleTables.LensflareCount);
        Assert.Null(EnbDazzleTables.Lensflares[0]);
        EnbDazzleTables.AddLensflare(1, "b", 1, [1f], [2f], [3f, 4f, 5f], [6f, 7f, 8f, 9f]);
        Assert.Equal(3u, EnbDazzleTables.LensflareCount);
        Assert.Equal("b", EnbDazzleTables.Lensflares[1]!.TextureName);
        Assert.Equal(1u, EnbDazzleTables.Lensflares[1]!.Id);
        Assert.Equal("a", EnbDazzleTables.Lensflares[2]!.TextureName);
    }

    /// <summary>The installed DAZZLE.INI loads through the walled file factory: every listed lens flare and dazzle type
    /// is made, and each type's lens-flare index names the flare of its LensflareName.</summary>
    [InstalledRetailFact]
    public void TheInstalledDazzleIniLoads()
    {
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        var catalog = EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!;
        var resolver = new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, catalog);
        EnbDazzleTables.Load(new EnbRetailFileFactory(resolver));
        Assert.True(EnbDazzleTables.TypeCount > 0);
        Assert.True(EnbDazzleTables.LensflareCount > 0);
        for (uint i = 0; i < EnbDazzleTables.LensflareCount; i++)
        {
            var flare = EnbDazzleTables.Lensflares[i]!;
            Assert.Equal(i, flare.Id);
            Assert.NotEqual("", flare.Name);
            if (flare.FlareCount > 0) Assert.Equal(flare.FlareCount * 4, flare.UVs!.Length);
        }
        for (uint i = 0; i < EnbDazzleTables.TypeCount; i++)
        {
            var type = EnbDazzleTables.Types[i]!;
            Assert.Equal(i, type.Id);
            if (type.LensflareIndex != 0xFFFFFFFF)
                Assert.Equal(type.LensflareName, EnbDazzleTables.Lensflares[type.LensflareIndex]!.Name);
        }
    }
}
