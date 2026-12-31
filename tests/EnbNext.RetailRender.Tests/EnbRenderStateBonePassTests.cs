using EnbNext.Assets;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbRenderStateBonePassTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly EnbW3DAssetManager _assets = new() { Dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() } };
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "enb-rsl-" + Guid.NewGuid().ToString("N"));

    public EnbRenderStateBonePassTests()
    {
        Directory.CreateDirectory(_dir);
        _assets.FileFactory = new EnbRawFileFactory(_dir);
        EnbW3DAssetManager.Instance = _assets;
    }

    public void Dispose()
    {
        EnbW3DAssetManager.Instance = _saved;
        Directory.Delete(_dir, true);
    }

    private static EnbRenderStateListClass Build(string ini) =>
        new(EnbRetailIniDocument.Parse(ini), "7", new EnbRenderStateFactory());

    [Fact]
    public void TheBoneStateReadsItsKeys()
    {
        var definition = Build(
            "[7\\STATE0]\nTYPE=bone\nBONE=gun01\nOBJECT=flash\nFILE=flash.w3d\nMESSAGE=9\nNEXT=2\nDURATION=0.5\nINITSTR=x\n" +
            "[7\\STATE1]\nTYPE=bone\n");
        var states = definition.States.All().Cast<EnbRenderStateBone>().ToList();
        Assert.Equal([1, 0], states.Select(s => s.Id));
        var b = states[1];
        Assert.Equal(("gun01", "flash", "flash.w3d", 9, 2, 0.5f, "x"), (b.BoneName, b.ObjectName, b.String14, b.Message, b.NextId, b.Duration, b.String24));
        var empty = states[0];
        Assert.Equal((null as string, null as string, null as string), (empty.BoneName, empty.ObjectName, empty.String14));
        var owner = new Owner(definition);
        var clone = Assert.IsType<EnbRenderStateBone>(EnbRenderStateLists.FindState(owner, 0));
        Assert.Equal(("gun01", 9), (clone.BoneName, clone.Message));
    }

    private sealed class Owner(EnbRenderStateListClass definition) : IEnbRenderStateOwner
    {
        public EnbRenderStateClass? StateHead { get; set; }
        public EnbRenderStateNode ActiveTail { get; } = new();
        public EnbRenderStateListClass? Definition { get; } = definition;
    }

    [Fact]
    public void AnEnvironmentPassIsMadeFromItsDescription()
    {
        File.WriteAllText(Path.Combine(_dir, "glow.ini"),
            "[Effect_Pass_Description]\nEFFECT_PASS_TYPE=environment\nTEXTURE=glow.dds\nSHADER=2\nTWO_SIDED=1\nHIDDEN=1\n");
        File.WriteAllText(Path.Combine(_dir, "axial.ini"), "[Effect_Pass_Description]\nEFFECT_PASS_TYPE=Axial\n");
        var definition = Build(
            "[7\\STATE0]\nTYPE=effect_pass\nFILE=glow.ini\nLINK=3\n[7\\STATE1]\nTYPE=effect_pass\nFILE=axial.ini\n" +
            "[7\\STATE2]\nTYPE=effect_pass\n");
        var state = Assert.IsType<EnbRenderStateEffectPass>(Assert.Single(definition.States.All()));
        Assert.Equal((0, 3, true, true), (state.Id, state.LinkId, state.TwoSided, state.Hidden));
        var pass = state.Pass!;
        Assert.Equal(EnbMeshModelClass.FogShader(0x980B3), pass.Shader);
        Assert.IsType<EnbEnvironmentMapperClass>(pass.Material!.Mappers[0]);
        Assert.True(pass.Material.Dirty);
        var texture = pass.Textures[0]!;
        Assert.Equal((1, 1), (texture.AddressU, texture.AddressV));

        var rinfo = new EnbRenderInfoClass(null!);
        rinfo.PushOverrideFlags(0x10);
        state.PushRenderPass(null, ref rinfo);
        Assert.Equal((1, 0x17u), (rinfo.PassCount, rinfo.CurrentOverrideFlags()));
        Assert.Same(pass, rinfo.Passes[0]);
        state.PopRenderPass(null, ref rinfo);
        Assert.Equal((0, 0x10u), (rinfo.PassCount, rinfo.CurrentOverrideFlags()));

        var clone = (EnbRenderStateEffectPass)state.Clone(new Owner(definition));
        Assert.NotSame(pass, clone.Pass);
        Assert.NotSame(pass.Material, clone.Pass!.Material);
        Assert.Same(texture, clone.Pass.Textures[0]);
        Assert.Equal(pass.Shader, clone.Pass.Shader);
        state.Activate(new EnbRslRenderObjClass(0));
        Assert.Equal(0x10u, state.Flags & 0x90);
    }

    [Fact]
    public void ScreenPassesFaultAsRetailDoes()
    {
        File.WriteAllText(Path.Combine(_dir, "s.ini"), "[Effect_Pass_Description]\nEFFECT_PASS_TYPE=Screen\nTEXTURE=s.dds\n");
        Assert.Throws<NullReferenceException>(() => Build("[7\\STATE0]\nTYPE=effect_pass\nFILE=s.ini\n"));
    }
}
