using EnbNext.Assets;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed unsafe class EnbRenderStateAnimTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly EnbW3DAssetManager _assets = new() { Dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() } };
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "enb-rsl-anim-" + Guid.NewGuid().ToString("N"));

    public EnbRenderStateAnimTests()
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

    private sealed class TreeHolder(EnbHTreeClass? tree) : EnbRenderObjClass
    {
        public override EnbHTreeClass? GetHTree() => tree;
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 0;
    }

    private sealed class ModelState(EnbRenderObjClass obj) : EnbRenderStateClass(null, 99, -1, 0)
    {
        public override EnbRenderStateClass Clone(IEnbRenderStateOwner owner) => throw new NotSupportedException();
        public override void Activate(EnbRslRenderObjClass host) { }
        public override EnbRenderObjClass? GetRenderObj() => obj;
    }

    private sealed class Owner(EnbRenderStateListClass definition) : IEnbRenderStateOwner
    {
        public EnbRenderStateClass? StateHead { get; set; }
        public EnbRenderStateNode ActiveTail { get; } = new();
        public EnbRenderStateListClass? Definition { get; } = definition;
    }

    private static EnbHTreeClass Tree(string name, params string[] pivots) => new EnbHTreeClass { Name = name }.SetPivots(pivots.Select((p, i) => new EnbTestPivot { Name = p, Index = i }).ToArray());

    private EnbHRawAnimClass Anim(string name, int frames, float rate)
    {
        var anim = new EnbHRawAnimClass
        {
            Name = name, NumFrames = frames, NumPivots = 3, FrameRate = rate,
        }.With(new EnbNodeMotionStruct(), new EnbNodeMotionStruct { Q = EnbMotionChannelClass.Make() }, new EnbNodeMotionStruct());
        _assets.HAnims.Animations.Add(anim);
        return anim;
    }

    private static EnbRenderStateListClass Build(string ini) =>
        new(EnbRetailIniDocument.Parse(ini), "7", new EnbRenderStateFactory());

    [Fact]
    public void TheFactoryReadsTheAnimKeysAndNeverAttachesThePivotMap()
    {
        var definition = Build(
            "[7\\STATE0]\nTYPE=anim\nANIM=walk\nSUFFIX=_b\nNEXT=3\nLINK=2\nRS_DELETE=1\n" +
            "[7\\STATE0\\PIVOTMAP0]\nBONE=head\nWEIGHT=0.5\n[7\\STATE0\\PIVOTMAP1]\nBONE=arm\n" +
            "[7\\STATE1]\nTYPE=anim\n");
        Assert.Equal(4, new EnbRenderStateFactory().CreateState(definition, EnbRetailIniDocument.Parse("[x]\nANIM=a.b\n"), "x", "anim", 9));
        var states = definition.States.All().Cast<EnbRenderStateAnim>().ToList();
        Assert.Equal([9, 1, 0], states.Select(s => s.Id));
        var a = states[2];
        Assert.Equal(("walk", "_b", 3, 2, 1u), (a.AnimName, a.Suffix, a.NextId, a.LinkId, a.Flags));
        Assert.Equal((null as EnbHAnimClass, true, 1f, true), (a.Combo.Anim, a.Combo.PivotMap.IsNull, a.Combo.Weight, a.Combo.Shared));
        Assert.Equal((-1f, 0f), (a.FadeWeight, a.FadeRate));
        Assert.Equal(("", "", -1), (states[1].AnimName, states[1].Suffix, states[1].NextId));

        var clone = Assert.IsType<EnbRenderStateAnim>(EnbRenderStateLists.FindState(new Owner(definition), 0));
        Assert.NotSame(a, clone);
        Assert.Equal(("walk", "_b", 3, 1u), (clone.AnimName, clone.Suffix, clone.NextId, clone.Flags));
    }

    [Theory]
    [InlineData("walk", "")]
    [InlineData("", "_x")]
    [InlineData("skel.walk", "")]
    public void AnActivationTakesNoMemory(string anim, string suffix)
    {
        Anim("skel.walk", 10, 0.03f);
        Anim("skel.skel_x", 10, 0.03f);
        var host = new EnbRslRenderObjClass(0) { CurrentState = new ModelState(new TreeHolder(Tree("skel", "root", "head", "arm"))) };
        var state = new EnbRenderStateAnim(Build(""), 1, -1, 0x80, anim, suffix, -1, null);
        state.Activate(host);
        Assert.NotNull(state.Combo.Anim);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++)
        {
            state.Tree = null; // the model changed
            state.Activate(host);
        }
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
        Assert.Equal(2, state.Combo.Anim.RefCount);
    }

    /// <summary>00459D50's tests of the length: the name and the tree with 2 more against 0x104, or twice the suffix and the tree;
    /// it reports and looks the whole name up all the same.</summary>
    [Theory]
    [InlineData(0x104 - 6 - 1, 0, 0)]
    [InlineData(0x104 - 6, 0, 0xD0)]
    [InlineData(700, 0, 0xD0)]
    [InlineData(0, 0x82 - 4 - 1, 0)]
    [InlineData(0, 0x82 - 4, 0xD5)]
    [InlineData(0, 600, 0xD5)]
    public void ANameThatIsTooLongIsReportedAndLookedUp(int name, int suffix, int line)
    {
        string animName = new('n', name), tail = new('s', suffix);
        var anim = Anim(name != 0 ? "skel." + animName : "skel.skel" + tail, 10, 0.03f);
        var host = new EnbRslRenderObjClass(0) { CurrentState = new ModelState(new TreeHolder(Tree("skel", "root", "head", "arm"))) };
        var state = new EnbRenderStateAnim(Build(""), 1, -1, 0x80, animName, tail, -1, null);
        var reports = new List<(uint, uint, int)>();
        EnbRetailReport.DiagnosticManager = (channel, tag, file, at, format, text) => reports.Add((text, file, at));
        try { state.Activate(host); }
        finally { EnbRetailReport.DiagnosticManager = null; }
        Assert.Same(anim, state.Combo.Anim);
        (uint, uint, int)[] expected = line == 0 ? [] : [(line == 0xD0 ? 0x00B70F5Cu : 0x00B70F14u, 0x00B70ED8u, line)];
        Assert.Equal(expected, reports);
    }

    [Fact]
    public void ActivationLooksTheAnimationUpForTheModelsTree()
    {
        var walk = Anim("skel.walk", 10, 0.03f);
        var idle = Anim("skel.skel_x", 10, 0.03f);
        var full = Anim("other.run", 10, 0.03f);
        var tree = Tree("skel", "root", "head", "arm");
        var host = new EnbRslRenderObjClass(0) { SceneFlags = 0xFF, CurrentState = new ModelState(new TreeHolder(tree)) };
        var owner = Build("");

        var named = new EnbRenderStateAnim(owner, 1, -1, 0x80, "walk", "", -1, null);
        named.Activate(host);
        Assert.Same(walk, named.Combo.Anim);
        Assert.Same(tree, named.Tree);
        Assert.Equal((0x10u, (byte)0xFD), (named.Flags, host.SceneFlags));
        Assert.Equal(2, walk.RefCount);
        named.Activate(host);
        Assert.Equal(2, walk.RefCount);

        var suffixed = new EnbRenderStateAnim(owner, 2, -1, 0, "", "_x", -1, null);
        suffixed.Activate(host);
        Assert.Same(idle, suffixed.Combo.Anim);
        var dotted = new EnbRenderStateAnim(owner, 3, -1, 0, "other.run", "", -1, null);
        dotted.Activate(host);
        Assert.Same(full, dotted.Combo.Anim);

        host.AddAnimationCombo(named.Combo);
        dotted.AddAnimation(host);
        new EnbRenderStateAnim(owner, 4, -1, 0, "none", "", -1, null).AddAnimation(host);
        Assert.Equal([walk, full], host.AnimCombo!.Entries.Items().Select(e => e.Anim));

        named.Combo.Frame = 4f;
        named.FadeWeight = 0.5f;
        named.Deactivate(host);
        Assert.Equal((0f, 4f, -1f, 0u), (named.Combo.Frame, named.Combo.PrevFrame, named.FadeWeight, named.Flags & 0x10));
    }

    [Fact]
    public void TheUpdateRunsTheFramesAndWrapsAsRetailDoes()
    {
        var anim = Anim("t.a", 10, 0.03f);
        var host = new EnbRslRenderObjClass(0);
        var owner = new Owner(Build(""));
        var state = new EnbRenderStateAnim(owner, 1, -1, 0x10, "a", "", -1, null);
        state.Combo.SetAnim(anim);
        state.Combo.Frame = 2f;
        state.Update(host, 100f);
        float expected = 0.03f * 100f + 2f;
        Assert.Equal((expected, 2f, 1f), (state.Combo.Frame, state.Combo.PrevFrame, state.Combo.Weight));

        state.Combo.Frame = 8f;
        state.Update(host, 100f);
        float wrapped = (0.03f * 100f + 8f) % 10f;
        Assert.Equal((wrapped, 8f), (state.Combo.Frame, state.Combo.PrevFrame));

        state.Flags = 0x10 | 0x40;
        state.Combo.Frame = 8f;
        state.Update(host, 100f);
        Assert.Equal(9f, state.Combo.Frame);

        state.Flags = 0;
        state.Combo.Frame = 8f;
        state.Update(host, 100f);
        Assert.Equal((0f, 8f), (state.Combo.Frame, state.Combo.PrevFrame));

        state.Start(50f);
        Assert.Equal((0.03f * 50f, 0f), (state.Combo.Frame, state.Combo.PrevFrame));
    }

    [Fact]
    public void FadesScaleTheWeightBySyncTime()
    {
        var anim = Anim("t.f", 1000, 0.03f);
        var host = new EnbRslRenderObjClass(0);
        var state = new EnbRenderStateAnim(new Owner(Build("")), 1, -1, 0x10, "f", "", -1, null);
        state.Combo.SetAnim(anim);
        state.FadeIn(200f);
        Assert.Equal((0f, 1f / 200f), (state.FadeWeight, state.FadeRate));
        state.FadeIn(0.00001f);
        Assert.Equal(1f, state.FadeRate);
        state.FadeIn(200f);
        _assets.Dx8!.PreviousTextureClock = 1000;
        _assets.Dx8.TextureClock = 1050;
        state.Update(host, 1f);
        Assert.Equal((0f, 50f * (1f / 200f)), (state.Combo.Weight, state.FadeWeight));

        state.FadeWeight = 2f;
        state.FadeOut(100f);
        Assert.Equal((1f, -1f / 100f), (state.FadeWeight, state.FadeRate));
        state.Update(host, 1f);
        Assert.Equal((1f, 50f * (-1f / 100f) + 1f), (state.Combo.Weight, state.FadeWeight));
        // Below 0 the host's 00460710 switches the state off (vt+0x18: the fade weight back to -1).
        state.FadeWeight = 0.1f;
        state.Update(host, 1f);
        Assert.Equal((-1f, 0u), (state.FadeWeight, state.Flags & 0x10));
    }

    [Fact]
    public void ThePivotMapsFollowTheTreeAndTheAnimation()
    {
        var named = new EnbNamedPivotMap();
        named.AddName("arm", 0.25f);
        named.AddName("nothing", 0.5f);
        named.UpdateFromTree(Tree("skel", "root", "head", "arm"));
        Assert.False(named.Map.AsNamed().IsNull);
        Assert.Equal(3, named.Map.Count);
        Assert.Equal([0.5f, 1f, 0.25f], named.Map.Weights.ToArray());
        named.Map.ReleaseRef();

        var data = new EnbHAnimComboEntry(false);
        data.SetAnim(Anim("t.p", 2, 1f));
        var old = new EnbPivotWeightMap();
        old.AddRef();
        data.PivotMap = old;
        data.BuildDefaultPivotMap();
        Assert.Equal(1, old.RefCount);
        old.ReleaseRef();
        Assert.True(data.PivotMap.AsNamed().IsNull);
        Assert.Equal((3, 1), (data.PivotMap.Count, data.PivotMap.RefCount));
        Assert.Equal([0f, 1f, 0f], data.PivotMap.Weights.ToArray());
    }

    [InstalledRetailFact]
    public void TheInstalledRsIniBuildsEveryState()
    {
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        var catalog = EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!;
        var resolver = new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, catalog);
        var files = new EnbRetailFileFactory(resolver);
        _assets.FileFactory = files;
        var saved = EnbRenderStateFactory.Global;
        EnbRenderStateFactory.Global = new EnbRenderStateFactory();
        try
        {
            var store = new EnbRenderStateListStore();
            store.LoadRenderSettingsIni(files, "rs.ini");
            var states = store.Slots.Where(s => s is not null).SelectMany(s => s!.States.All()).ToList();
            Assert.Contains(states, s => s is EnbRenderStateAnim);
            Assert.Contains(states, s => s is EnbRenderStateObject);
        }
        finally
        {
            EnbRenderStateFactory.Global = saved;
        }
    }
}
