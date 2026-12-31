using EnbNext.Assets;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbRenderStateClassTests : IDisposable
{
    private readonly Func<ReadOnlySpan<byte>, EnbMatrix3D, int, float, IEnbRslSound?> _savedSound = EnbRslSoundSystem.Create;

    public void Dispose() => EnbRslSoundSystem.Create = _savedSound;

    private sealed class FakeSound : IEnbRslSound
    {
        public readonly List<string> Calls = [];
        public bool Playing = true;
        public void SetTransform(in EnbMatrix3D transform) => Calls.Add("3C");
        public void Slot6C(int value) => Calls.Add("6C:" + value);
        public void Slot70() => Calls.Add("70");
        public void SlotA0(int value) => Calls.Add("A0:" + value);
        public void SlotA4(int value) => Calls.Add("A4:" + value);
        public void SlotAC(int value) => Calls.Add("AC:" + value);
        public bool IsPlaying() => Playing;
        public void SlotE4(uint once) => Calls.Add("E4:" + once);
        public void Release() => Calls.Add("release");
        public void AddRef() => Calls.Add("addref");
    }

    /// <summary>An owner laid out like the RSL render object: its own list, active list and the definition.</summary>
    private sealed class Owner(EnbRenderStateListClass definition) : IEnbRenderStateOwner
    {
        public EnbRenderStateClass? StateHead { get; set; }
        public EnbRenderStateNode ActiveTail { get; } = new() { Prev = null };
        public readonly EnbRenderStateNode ActiveHead = new();
        public EnbRenderStateListClass? Definition { get; } = definition;
        public void Init() { ActiveHead.Next = ActiveTail; ActiveTail.Prev = ActiveHead; }
    }

    private static EnbRenderStateListClass Build(string ini) =>
        new(EnbRetailIniDocument.Parse(ini), "7", new EnbRenderStateFactory());

    [Fact]
    public void TheFactoryPushesEachStateAtTheHeadSoTheListRunsBackwards()
    {
        var definition = Build(
            "[7\\STATE0]\nTYPE=message\nMESSAGE=12\nRS_DELETE=1\nRS_ENABLED=yes\n" +
            "[7\\STATE1]\nTYPE=Link\nLINK=0\nID=9\nRS_DONT_LOOP_SOUND=T\n" +
            "[7\\STATE2]\nTYPE=sound\nSOUND=  boom \nLINK=9\nMESSAGE=3\nRS_ACTIVATE_NEXT=1\n" +
            "[7\\STATE3]\nTYPE=sound\n");
        var states = definition.States.All().ToList();
        Assert.Equal([3, 2, 9, 0], states.Select(s => s.Id));
        var silent = Assert.IsType<EnbRenderStateSound>(states[0]);
        Assert.Null(silent.SoundName);
        Assert.Equal(-1, silent.LinkId);
        var sound = Assert.IsType<EnbRenderStateSound>(states[1]);
        Assert.Equal(("boom", 3, 9, 0x8008u), (EnbRslSoundSystem.Text(sound.SoundName), sound.Message, sound.LinkId, sound.Flags));
        var link = Assert.IsType<EnbRenderStateLink>(states[2]);
        Assert.Equal((0, 0x40000u), (link.LinkId, link.Flags));
        var message = Assert.IsType<EnbRenderStateMessage>(states[3]);
        Assert.Equal((12, -1, 0x11u), (message.Message, message.LinkId, message.Flags));
        Assert.All(states, s => Assert.Same(definition, s.Owner));
        Assert.Null(states[3].NextState);
    }

    [Fact]
    public void TheRsFlagReaderSetsEachBit()
    {
        var ini = EnbRetailIniDocument.Parse(
            "[s]\nRS_DELETE=1\nRS_DEACTIVATE=1\nRS_STOP=1\nRS_ACTIVATE_NEXT=1\nRS_ENABLED=1\nRS_REMOVE_PROTOTYPE=1\n" +
            "RS_PRECACHED=1\nRS_INSTANCE_DATA=1\nRS_ACTIVATE_NEXT_ONCE=1\nRS_STOP_ONCE=1\nRS_STATIONARY=1\n" +
            "RS_STARTS_ENABLED=1\nRS_DONT_STOP_SOUND=1\nRS_DONT_LOOP_SOUND=1\n[t]\nRS_STOP=N\nRS_STATIONARY=y\n");
        Assert.Equal(0x74D7Fu, EnbRenderStateLists.ReadFlags(ini, "s"));
        Assert.Equal(0x4000u, EnbRenderStateLists.ReadFlags(ini, "t"));
    }

    [Fact]
    public void FindStateClonesFromTheDefinitionIntoTheOwnersList()
    {
        var definition = Build(
            "[7\\STATE0]\nTYPE=message\nMESSAGE=4\nRS_STOP_ONCE=1\nRS_DELETE=1\n[7\\STATE1]\nTYPE=link\nLINK=0\n");
        definition.StateHead!.SetString24("tag");
        definition.StateHead!.SetString14("name");
        var owner = new Owner(definition);
        owner.Init();
        Assert.Null(EnbRenderStateLists.FindState(owner, -1));
        Assert.Null(EnbRenderStateLists.FindState(owner, 5));
        var clone = Assert.IsType<EnbRenderStateLink>(EnbRenderStateLists.FindState(owner, 1));
        Assert.Same(owner, clone.Owner);
        Assert.Same(clone, owner.StateHead);
        Assert.Equal(("tag", null as string), (clone.String24, clone.String14));
        Assert.Same(clone, EnbRenderStateLists.FindState(owner, 1));
        var message = Assert.IsType<EnbRenderStateMessage>(EnbRenderStateLists.FindState(owner, 0));
        Assert.Equal((4, 0x1u), (message.Message, message.Flags)); // 0x40 is not in the copy mask 0x6051F
        Assert.Same(message, owner.StateHead);
        Assert.Same(clone, message.NextState);
        // the link resolves through its owner, so to the owner's clone
        clone.ResolveLink();
        Assert.Same(message, clone.Linked);
    }

    [Fact]
    public void ActivationAppendsToTheOwnersActiveListAndDeactivationUnlinks()
    {
        var definition = Build(
            "[7\\STATE0]\nTYPE=link\n[7\\STATE1]\nTYPE=link\n[7\\STATE2]\nTYPE=link\nLINK=0\n");
        var host = new EnbRslRenderObjClass(0);
        var s0 = definition.States.All().Single(s => s.Id == 0);
        var s1 = definition.States.All().Single(s => s.Id == 1);
        var s2 = definition.States.All().Single(s => s.Id == 2);
        s1.Activate(host);
        s0.Activate(host);
        Assert.Equal([s1, s0], Active(definition));
        Assert.Equal(0x10u, s0.Flags & 0x10);
        s1.Deactivate(host);
        Assert.Equal([s0], Active(definition));
        Assert.Equal(0u, s1.Flags & 0x10);
        // an active link moving to an inactive state switches it on; the old one (0) goes off first
        s2.Activate(host);
        s2.ResolveLink();
        s2.SetLink(host, 1);
        Assert.Equal([s2, s1], Active(definition));
        Assert.Equal(0u, s0.Flags & 0x10);
        // an inactive link switches its new target off
        s2.Deactivate(host);
        s2.SetLink(host, 0);
        s2.SetLink(host, 1);
        Assert.Empty(Active(definition));
        Assert.Null(s2.GetRenderObj());
    }

    private static List<EnbRenderStateNode> Active(EnbRenderStateListClass definition)
    {
        var list = new List<EnbRenderStateNode>();
        for (var n = definition.ActiveHead.Next; n != definition.ActiveTail; n = n!.Next) list.Add(n!);
        return list;
    }

    [Fact]
    public void TheSoundStateMakesItsSoundOnlyInAClone()
    {
        var made = new List<string?>();
        var sound = new FakeSound();
        EnbRslSoundSystem.Create = (name, transform, mode, volume) =>
        {
            // 0045FB40's pushes: an identity matrix, mode 0, volume 1.0f.
            Assert.Equal((EnbMatrix3D.Identity, 0, 1.0f), (transform, mode, volume));
            made.Add(EnbRslSoundSystem.Text(name));
            return sound;
        };
        var definition = Build("[7\\STATE0]\nTYPE=sound\nSOUND=hum\nRS_ACTIVATE_NEXT=1\n");
        var owner = new Owner(definition);
        owner.Init();
        var source = Assert.IsType<EnbRenderStateSound>(definition.StateHead);
        Assert.False(source.Prepare());
        Assert.Empty(made);
        var clone = Assert.IsType<EnbRenderStateSound>(EnbRenderStateLists.FindState(owner, 0));
        Assert.Equal(0x8u, clone.Flags);
        Assert.True(clone.Prepare());
        Assert.Equal(["hum"], made);
        Assert.Equal(["E4:1"], sound.Calls);
        Assert.True(clone.Prepare());
        Assert.Equal("A4:0", sound.Calls[^1]);

        var host = new EnbRslRenderObjClass(0);
        clone.Update(host, 0.5f);
        Assert.True(clone.Started);
        Assert.Equal(["E4:1", "A4:0", "3C", "6C:1", "3C"], sound.Calls);
        // RS_ACTIVATE_NEXT keeps it on through vt+0x18
        clone.Deactivate(host);
        Assert.Same(sound, clone.Sound);
        clone.Stop();
        Assert.Null(clone.Sound);
        Assert.Equal(["A0:1", "70", "release"], sound.Calls[^3..]);
    }

    [Fact]
    public void ASoundThatStopsWithoutActivateNextSwitchesItselfOff()
    {
        var sound = new FakeSound { Playing = false };
        EnbRslSoundSystem.Create = (_, _, _, _) => sound;
        var definition = Build("[7\\STATE0]\nTYPE=sound\nSOUND=hum\nRS_DONT_STOP_SOUND=1\nRS_DONT_LOOP_SOUND=1\n");
        var owner = new Owner(definition);
        owner.Init();
        var clone = (EnbRenderStateSound)EnbRenderStateLists.FindState(owner, 0)!;
        clone.ActivateInList();
        clone.PrepareSound();
        clone.Update(new EnbRslRenderObjClass(0), 0f);
        Assert.Equal(0u, clone.Flags & 0x10);
        Assert.Null(clone.Next);
        Assert.Equal(["E4:1", "3C", "6C:1"], sound.Calls);
        clone.Destroy();
        Assert.Equal("release", sound.Calls[^1]); // RS_DONT_STOP_SOUND: no vt+0xA0 / vt+0x70
        Assert.Null(clone.Sound);
    }

    [Fact]
    public void DestroyingAStateDestroysTheChainAfterIt()
    {
        var sound = new FakeSound();
        EnbRslSoundSystem.Create = (_, _, _, _) => sound;
        var definition = Build("[7\\STATE0]\nTYPE=sound\nSOUND=a\n[7\\STATE1]\nTYPE=link\n");
        var owner = new Owner(definition);
        owner.Init();
        var s0 = (EnbRenderStateSound)EnbRenderStateLists.FindState(owner, 0)!;
        s0.PrepareSound();
        var s1 = EnbRenderStateLists.FindState(owner, 1)!;
        s1.ActivateInList();
        Assert.Same(s0, s1.NextState);
        s1.Destroy();
        Assert.Null(s1.Next);
        Assert.Null(s0.Sound);
        Assert.Contains("release", sound.Calls);
    }

    [Fact]
    public void TheMessageAndSoundActivationsReachTheHostsSlots()
    {
        var definition = Build("[7\\STATE0]\nTYPE=message\nMESSAGE=6\n");
        // vt+0x1D8 of the RSL render object (00460BA0) is empty.
        var host = new EnbRslRenderObjClass(0);
        definition.StateHead!.Activate(host);
        Assert.Equal(0, host.GetNumSubObjects());
    }
}
