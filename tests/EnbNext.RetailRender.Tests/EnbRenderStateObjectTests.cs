using EnbNext.Assets;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbRenderStateObjectTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly EnbW3DAssetManager _assets = new();
    private int _made;

    private sealed class Proto(string name, Func<EnbRenderObjClass> make) : EnbPrototypeClass
    {
        public override string? GetName() => name;
        public override int GetClassId() => 0x16;
        public override EnbRenderObjClass Create() => make();
        public override void Destroy() { }
    }

    public EnbRenderStateObjectTests()
    {
        EnbW3DAssetManager.Instance = _assets;
        _assets.AddPrototype(new Proto("box", () => { _made++; return new EnbNullRenderObjClass("box"); }));
    }

    public void Dispose() => EnbW3DAssetManager.Instance = _saved;

    private sealed class Owner(EnbRenderStateListClass definition) : IEnbRenderStateOwner
    {
        public EnbRenderStateClass? StateHead { get; set; }
        public EnbRenderStateNode ActiveTail { get; } = new();
        public EnbRenderStateListClass? Definition { get; } = definition;
    }

    private static EnbRenderStateListClass Build(string ini) =>
        new(EnbRetailIniDocument.Parse(ini), "7", new EnbRenderStateFactory());

    [Fact]
    public void TheObjectStateReadsItsKeys()
    {
        var definition = Build(
            "[7\\STATE0]\nTYPE=object\nOBJECT=box\nFILE=box.w3d\nINITSTR=go\nDURATION=2.5\nNEXT=1\nLINK=4\nRS_STOP=1\n" +
            "[7\\STATE1]\nTYPE=object\n[7\\STATE2]\nTYPE=object\nOBJECT=box\n");
        var states = definition.States.All().Cast<EnbRenderStateObject>().ToList();
        Assert.Equal([2, 0], states.Select(s => s.Id)); // STATE1 has no OBJECT: no state
        var s0 = states[1];
        Assert.Equal(("box", "box.w3d", "go", 2.5f, 1, 4, 4u), (s0.ObjectName, s0.String14, s0.String24, s0.Duration, s0.NextId, s0.LinkId, s0.Flags));
        Assert.Null(s0.RenderObj);
        Assert.Equal(0, _made);
    }

    [Fact]
    public void APrecachedStateMakesItsObjectAndCanRemoveThePrototype()
    {
        var definition = Build("[7\\STATE0]\nTYPE=object\nOBJECT=box\nRS_PRECACHED=1\nRS_REMOVE_PROTOTYPE=1\n");
        var state = (EnbRenderStateObject)definition.StateHead!;
        Assert.IsType<EnbNullRenderObjClass>(state.RenderObj);
        Assert.Equal(0x100u | 0x800u | 0x200u, state.Flags);
        Assert.Null(_assets.FindPrototype("box"));
        Assert.Empty(_assets.Prototypes.Items());
        // prepared already: vt+0x20 returns the object as it is (precached, so no clone)
        Assert.Same(state.RenderObj, state.GetRenderObj());
    }

    [Fact]
    public void AClonesObjectIsTheDefinitionStatesCloneSharedWithAReference()
    {
        var definition = Build("[7\\STATE0]\nTYPE=object\nOBJECT=box\n");
        var owner = new Owner(definition);
        var source = (EnbRenderStateObject)definition.StateHead!;
        var clone = (EnbRenderStateObject)EnbRenderStateLists.FindState(owner, 0)!;
        Assert.Equal(1, _made);
        Assert.Equal(0x300u, source.Flags); // made (0x200) and, after its clone, 0x100
        Assert.Same(source.RenderObj, clone.RenderObj);
        Assert.Equal(2, clone.RenderObj!.RefCount);
        Assert.Equal(0x200u, clone.Flags);
        // a clone's Stop releases it (its owner has a definition)
        clone.Stop();
        Assert.Null(clone.RenderObj);
        Assert.Equal(1, source.RenderObj!.RefCount);
    }

    [Fact]
    public void AnUnknownNameGivesTheNullRenderObject()
    {
        var definition = Build("[7\\STATE0]\nTYPE=object\nOBJECT=nothing\nRS_INSTANCE_DATA=1\n");
        var state = (EnbRenderStateObject)definition.StateHead!;
        Assert.True(state.Prepare());
        var obj = Assert.IsType<EnbNullRenderObjClass>(state.RenderObj);
        Assert.Equal(("NULL", 0x16), (obj.GetName(), obj.GetClassId()));
        Assert.Equal("NULL", Assert.IsType<EnbNullRenderObjClass>(obj.Clone()).Name);
    }

    [Fact]
    public void TheDurationRunsOutIntoTheFinish()
    {
        var definition = Build(
            "[7\\STATE0]\nTYPE=object\nOBJECT=box\nDURATION=1.0\nNEXT=1\nRS_STOP=1\n[7\\STATE1]\nTYPE=link\n");
        var state = definition.States.All().OfType<EnbRenderStateObject>().Single();
        var host = new EnbRslRenderObjClass(0);
        state.Update(host, 0.5f);
        Assert.Equal(0u, state.Flags & 0x80);
        state.Update(host, 0.75f);
        Assert.Equal(1.25f, state.Elapsed);
        Assert.Equal(0x80u, state.Flags & 0x80);
        Assert.Same(definition.States.All().OfType<EnbRenderStateLink>().Single(), state.NextStateFound);
    }

    [Fact]
    public void DeactivationHidesTheObjectAndActivationReachesTheHost()
    {
        var definition = Build("[7\\STATE0]\nTYPE=object\nOBJECT=box\nRS_INSTANCE_DATA=1\n");
        var state = (EnbRenderStateObject)definition.StateHead!;
        var host = new EnbRslRenderObjClass(0);
        state.Activate(host);
        Assert.Same(state, host.CurrentState);
        Assert.Same(host, state.RenderObj!.GetContainer());
        Assert.True(state.RenderObj!.IsNotHiddenAtAll());
        state.Deactivate(host);
        Assert.False(state.RenderObj.IsNotHiddenAtAll());
        Assert.Equal(0u, state.Flags & 0x10);
        state.SetUserData("u", false);
        Assert.Null(state.RenderObj.UserData); // not RS_PRECACHED
    }
}
