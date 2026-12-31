using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>An object that enters the scene and an effect or a base asset that is looked up make no text.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbSceneNameAllocationTests : IDisposable
{
    private readonly EnbIniClass _effects = EnbEffectFactory.EffectDefinitionIni;
    private readonly IEnbFileFactory? _files = EnbEffectFactory.FileFactory;
    private readonly EnbReadFiles _read = new();

    public void Dispose()
    {
        EnbEffectFactory.EffectDefinitionIni = _effects;
        EnbEffectFactory.FileFactory = _files;
        _read.Dispose();
    }

    private sealed class Named(string? name, int id = 0x17) : EnbRenderObjClass
    {
        public override int GetClassId() => id;
        public override EnbRenderObjClass Clone() => new Named(name, id);
        public override string? GetName() => name;
    }

    [Theory]
    [InlineData("PLT_Earth", 1)]
    [InlineData("plt", 1)]
    [InlineData("pl", 0)]
    [InlineData("xplt", 0)]
    [InlineData("CLOUDS2", 2)]
    [InlineData("cLoUdS", 2)]
    [InlineData("cloud", 0)]
    [InlineData("cloud\u017F", 0)]              // only A to Z are lowered
    [InlineData("", 0)]
    [InlineData(null, 0)]
    public void TheNameSaysWhichListAnObjectIsOn(string? name, int list)
    {
        var scene = new EnbGameScene(true);
        var obj = new Named(name);
        scene.AddRenderObject(obj);
        Assert.Equal((list == 1, list == 2, false), (scene.PlanetList.Contains(obj), scene.CloudList.Contains(obj), scene.MeshList.Contains(obj)));
        scene.RemoveRenderObject(obj);
        Assert.Equal(1, obj.RefCount);
    }

    [Fact]
    public void AnObjectThatEntersAndLeavesMakesNothing()
    {
        var scene = new EnbGameScene(true);
        EnbRenderObjClass[] objects = [new Named("PLT_Earth"), new Named("Clouds"), new Named("Shot01"), new Named("SHIP", 0)];
        void All()
        {
            foreach (var obj in objects) scene.AddRenderObject(obj);
            foreach (var obj in objects) scene.RemoveRenderObject(obj);
        }
        for (int i = 0; i < 50; i++) All();
        EnbAllocations.None(1000, All);
    }

    [Fact]
    public void TheDocumentKnowsItsNumberedSections()
    {
        var ini = EnbRetailIniDocument.Parse("[BASE-12]\nA=1\n[base--7]\nA=2\n[BASE-2147483647]\nA=3\n[BASE-012]\nA=4\n[BASE--2147483648]\n");
        Assert.Equal(("BASE-12", "base--7", "BASE-2147483647"), (ini.NumberedSection("BASE-", 12), ini.NumberedSection("BASE-", -7), ini.NumberedSection("BASE-", int.MaxValue)));
        Assert.Null(ini.NumberedSection("BASE-", 1));
        Assert.Equal("BASE--2147483648", ini.NumberedSection("BASE-", int.MinValue));
        Assert.Null(ini.NumberedSection("EFFECT-", 12));
    }

    [Fact]
    public void TheSectionOfAnEffectIsWrittenWithItsZeros()
    {
        Span<byte> section = stackalloc byte[0x20];
        foreach (var (id, text) in new[] { (1234, "EFFECT-1234"), (-5, "EFFECT--5"), (0, "EFFECT-0"), (int.MinValue, "EFFECT--2147483648") })
        {
            section.Fill(0x41);
            EnbEffectFactory.FormatSection(section, id);
            Assert.Equal(text, System.Text.Encoding.ASCII.GetString(section.TrimEnd((byte)0)));
        }
    }

    [Fact]
    public void ASecondLookUpOfAnEffectMakesNothing()
    {
        EnbEffectFactory.EffectDefinitionIni = default;
        EnbEffectFactory.FileFactory = new EnbIniTestDocs.TextFiles("[EFFECT-40]\nEffectClass=RObjEffect\nDuration=2\nRObjHSV=10,0.5,-0.25\nRObjScale=2\n[EFFECT-41]\nEffectClass=RObjEffect\nDuration=1\n");
        ReadOnlySpan<float> shift = [1f, 0f, 0f];
        void Look()
        {
            Span<byte> section = stackalloc byte[0x100];
            float speedup = 1f;
            ReadOnlySpan<float> none = [1f, 0f, 0f];
            if (!EnbEffectFactory.LoadDefinition(40, 0, 1000, 1f, none, ref speedup, -1, false, section, out var d) || d.Hsv0 != 11f) throw new InvalidOperationException();
            if (!EnbEffectFactory.LoadDefinition(41, 0, 1000, 1f, none, ref speedup, 40, false, section, out _)) throw new InvalidOperationException();
        }
        Span<byte> name = stackalloc byte[0x100];
        float one = 1f;
        Assert.True(EnbEffectFactory.LoadDefinition(40, 0, 1000, 1f, shift, ref one, -1, false, name, out var load));
        Assert.Equal((11f, 0.5f, -0.25f, 2f, 2000u), (load.Hsv0, load.Hsv1, load.Hsv2, load.Scale, load.Duration));
        for (int i = 0; i < 50; i++) Look();
        EnbAllocations.None(1000, Look);
    }

    [Fact]
    public void ASecondLookUpOfABaseAssetOrOfItsRadiusMakesNothing()
    {
        var basset = EnbRetailIniDocument.Parse("[BASE-12]\nOverbrightOff=0\n");
        EnbReadFiles.Radii = EnbRetailIniDocument.Parse("[BASE-12]\nRadius=10\nRadiusAdjust=2\n");
        var ship = new EnbClientGameObject();
        ship.SetRenderObj(new Named("ship"), 12, 2f);
        float[] hsv = [0f, 0f, 0f];
        void Look()
        {
            if (EnbBaseAssetRenderObjectFactory.CreateBaseAssetRenderObjectFromConfig(basset, 12, null, 1f, hsv) != null) throw new InvalidOperationException();
            ship.BaseId = 13;
            ship.UpdateRadius();
            ship.BaseId = 12;
            ship.UpdateRadius();
        }
        Look();
        Assert.Equal(24f, ship.Radius);
        for (int i = 0; i < 50; i++) Look();
        EnbAllocations.None(1000, Look);
        ship.BaseId = 13;
        ship.UpdateRadius();
        Assert.Equal((0f, 0f), (ship.Radius, ship.RadiusAdjust));
    }

    [Fact]
    public void TheNameOfTheSoundGoesWithTheEffect()
    {
        uint before = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        var effect = new EnbSoundEffect(null, 1, 0, 100, 0);
        effect.Sfx.Assign("hum"u8);
        effect.Sfx.Assign("boom"u8);
        Assert.Equal((before + 1, 4), (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), effect.Sfx.Length));
        effect.Delete();
        Assert.Equal(before, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
    }
}
