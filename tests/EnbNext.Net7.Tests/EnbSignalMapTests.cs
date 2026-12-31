using System.Buffers.Binary;
using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The signal map 004F9350 with its connect 004F9740, disconnect 004F98D0 and emit 004F9AD0 (raw 004F7A60,
/// 004F7B80), and the bridge's callback 0053CCD0 / 0053CD60 on it.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbSignalMapTests
{
    private struct Ping { public int Number; }
    private struct Other;

    private sealed class Window(EnbSignalMap map, string name, List<string> log)
    {
        public Action<Window>? Then;
        public readonly EnbSignalMap Map = map;
        public static readonly EnbSignalHandler<Ping> OnPing = static (object target, ref Ping e, nuint key, object? sender) =>
        {
            var self = (Window)target;
            self.Log($"{self.Name}{e.Number}{sender}");
            e.Number++;
            self.Then?.Invoke(self);
        };
        public static readonly EnbSignalHandler<Ping> OnPing2 = static (object target, ref Ping e, nuint key, object? sender) => ((Window)target).Log("2");
        public static readonly EnbSignalHandler<Other> OnOther = static (object target, ref Other e, nuint key, object? sender) => ((Window)target).Log("other");
        public string Name => name;
        private void Log(string s) => log.Add(s);
        public Window On(uint key) { Map.Connect(key, this, OnPing); return this; }
        public bool Off(uint key) => Map.Disconnect(key, this, OnPing);
    }

    private readonly EnbSignalMap _map = new();
    private readonly List<string> _log = [];
    private Window New(string name) => new(_map, name, _log);

    private string Emit(uint key, object? sender = null)
    {
        _log.Clear();
        var e = new Ping();
        _map.Emit(key, sender, ref e);
        return string.Join(' ', _log);
    }

    [Fact]
    public void CallbacksRunInTheOrderTheyWereConnected()
    {
        New("a").On(5);
        New("b").On(5);
        New("c").On(6);
        New("d").On(5);
        Assert.Equal("a0! b1! d2!", Emit(5, "!"));
        Assert.Equal("c0", Emit(6));
        Assert.Equal("", Emit(7));
        Assert.Equal((2u, 193), (_map.Count, _map.Buckets));
    }

    [Fact]
    public void OnlyTheEventsClassIsCalled()
    {
        var a = New("a");
        _map.Connect(1, a, Window.OnOther);
        a.On(1);
        _map.Connect(1, a, Window.OnPing2);
        Assert.Equal("a0 2", Emit(1));
    }

    [Fact]
    public void ADisconnectTakesTheFirstEqualCallback()
    {
        var a = New("a").On(1).On(1);
        Assert.False(_map.Disconnect(1, a, Window.OnPing2));
        Assert.False(_map.Disconnect(1, a, Window.OnOther));
        Assert.False(New("a").Off(1));
        Assert.False(a.Off(2));
        Assert.True(a.Off(1));
        Assert.Equal("a0", Emit(1));
        Assert.True(a.Off(1));
        Assert.Equal((0u, 0), (_map.Count, _map.SlotCount(1)));
        Assert.False(a.Off(1));
    }

    [Fact]
    public void ACallbackMayDisconnectItself()
    {
        var a = New("a").On(1);
        New("b").On(1);
        a.Then = static w => w.Off(1);
        Assert.Equal("a0 b1", Emit(1));
        Assert.Equal("b0", Emit(1));
    }

    [Fact]
    public void ACallbackMayDisconnectTheNext()
    {
        var a = New("a").On(1);
        var b = New("b").On(1);
        New("c").On(1);
        a.Then = _ => b.Off(1);
        Assert.Equal("a0 c1", Emit(1));
    }

    [Fact]
    public void TheLastCallbackGoneEndsTheEmitEvenWhenTheKeyComesBack()
    {
        var a = New("a").On(1);
        var b = New("b");
        a.Then = w =>
        {
            w.Off(1);
            b.On(1);
        };
        Assert.Equal("a0", Emit(1));
        Assert.Equal("b0", Emit(1));
    }

    [Fact]
    public void OneConnectedMeanwhileIsReachedUnlessTheLastRuns()
    {
        var a = New("a").On(1);
        var late = New("l");
        a.Then = _ => { late.On(1); a.Then = null; };
        Assert.Equal("a0", Emit(1));
        New("b").On(1);
        late.Then = _ => { New("m").On(1); late.Then = null; };
        Assert.Equal("a0 l1 b2 m3", Emit(1));
    }

    [Fact]
    public void ANestedEmitKeepsTheOuterPlace()
    {
        var a = New("a").On(1);
        var b = New("b").On(1);
        New("c").On(1);
        int depth = 0;
        a.Then = _ =>
        {
            if (depth++ > 0) { b.Off(1); return; }
            var e = new Ping { Number = 10 };
            _map.Emit(1, null, ref e);
        };
        Assert.Equal("a0 a10 c11 c1", Emit(1));
    }

    [Fact]
    public void TheTableGrowsToTheNextPrimeAndKeepsEveryKey()
    {
        for (uint key = 1; key <= 193; key++) New("k").On(key);
        Assert.Equal(193, _map.Buckets);
        New("k").On(194);
        Assert.Equal(389, _map.Buckets);
        for (uint key = 1; key <= 194; key++) Assert.Equal("k0", Emit(key));
        for (uint key = 1; key <= 194; key++) Assert.Equal(1, _map.SlotCount(key));
    }

    [Fact]
    public void AGrowthKeepsTheOrderUnderAKeyAndARunningEmit()
    {
        var a = New("a").On(7);
        New("b").On(7);
        New("c").On(7);
        a.Then = _ =>
        {
            for (uint key = 1000; key < 1200; key++) New("k").On(key);
            a.Then = null;
        };
        Assert.Equal("a0 b1 c2", Emit(7));
        Assert.Equal((389, 201u), (_map.Buckets, _map.Count));
        Assert.Equal("a0 b1 c2", Emit(7));
    }

    [Fact]
    public void KeysInOneBucketAreErasedSingly()
    {
        var a = New("a").On(1).On(194).On(387);
        Assert.True(a.Off(194));
        Assert.Equal(("a0", "", "a0"), (Emit(1), Emit(194), Emit(387)));
        Assert.True(a.Off(387));
        Assert.True(a.Off(1));
        Assert.Equal(0u, _map.Count);
    }

    [Fact]
    public void TheDestructorStopsARunningEmit()
    {
        var a = New("a").On(1);
        New("b").On(1);
        a.Then = static w => w.Map.Destroy();
        Assert.Equal("a0", Emit(1));
        Assert.Equal(0u, _map.Count);
    }

    [Fact]
    public void AnEmitAllocatesNothing()
    {
        int calls = 0;
        EnbSignalHandler<Ping> count = (object target, ref Ping e, nuint key, object? sender) => calls++;
        _map.Connect(3, this, count);
        _map.Connect(3, this, count);
        var e = new Ping();
        _map.Emit(3, null, ref e);
        EnbAllocations.None(1000, () => _map.Emit(3, this, ref e));
        Assert.Equal(2002, calls);
    }

    [Fact]
    public void KeysAreNeverZero()
    {
        nuint a = EnbSignalMap.NewKey(0x40), b = EnbSignalMap.NewKey(0x40);
        Assert.True(a != 0 && b != 0);
        Assert.NotEqual(a, b);
        EnbSignalMap.FreeKey(a);
        EnbSignalMap.FreeKey(b);
    }

    private sealed class Gadget() : EnbGadget(0x1FF);

    private static EnbClientAvatarObject Avatar()
    {
        var data = new EnbClientAvatarData();
        BinaryPrimitives.WriteInt32LittleEndian(data.Bytes.AsSpan(0x10), 1);
        return new EnbClientAvatarObject(data, 0, 0, null);
    }

    /// <summary>The number is the key of the gadget's events, so it stays above those of the keyboard, however many there were, and two that live never have the same.</summary>
    [Fact]
    public void TheNumberOfAGadgetIsNoKeyOfTheKeyboard()
    {
        var first = new Gadget();
        for (int i = 0; i < 0x8010; i++)
        {
            var one = new Gadget();
            Assert.InRange(one.Number04, 0x8000u, 0xFFFFu);
            Assert.NotEqual(first.Number04, one.Number04);
            EnbGadget.Destroy(one);
        }
        EnbGadget.NextNumber = first.Number04;
        var second = new Gadget();
        Assert.NotEqual(first.Number04, second.Number04);
        EnbGadget.Destroy(first);
        EnbGadget.NextNumber = first.Number04;
        var third = new Gadget();
        Assert.Equal(first.Number04, third.Number04);
        EnbGadget.Destroy(second);
        EnbGadget.Destroy(third);
    }

    [Fact]
    public void AGadgetHasTheNextNumber()
    {
        var a = new Gadget();
        var b = new Gadget();
        Assert.True(b.Number04 > a.Number04 || a.Number04 > 0xF000);
        Assert.True(a.Number04 >= 0x8000);
        Assert.Equal((0x1FFu, 0x20u, 0), (a.EventMask10, a.Flags2C, a.Sort0C));
        Assert.NotEqual(a.SignalKey, b.SignalKey);
    }

    [Fact]
    public void TheAvatarTakesTheFrameOfTheSlotThatPlays()
    {
        var saved = EnbW3DAssetManager.Instance;
        EnbW3DAssetManager.Instance = new EnbBridgeAvatarTests.Assets(_ => null);
        try
        {
            var avatar = Avatar();
            avatar.SetAnimationFrame(3f, 4);
            Assert.Equal((0f, 0f), (avatar.FD4[0], avatar.FD4[1]));
            avatar.PlayAnimation("use_controls1\0"u8, 1f, 0);
            Assert.Null(avatar.Nlp);
        }
        finally { EnbW3DAssetManager.Instance = saved; }
    }

    private sealed class Anim(string name) : EnbHAnimClass
    {
        public override string GetName() => name;
        public override int Load(EnbChunkLoadClass loader) => 0;
        public override int GetNumFrames() => 10;
        public override float GetFrameRate() => 30f;
        public override System.Numerics.Vector3 GetTranslation(int pivot, float frame) => default;
        public override System.Numerics.Quaternion GetOrientation(int pivot, float frame) => default;
        public override EnbMatrix3D GetTransform(int pivot, float frame) => new();
        public override bool GetVisibility(int pivot, float frame) => true;
        public override int GetNumPivots() => 1;
        public override bool IsNodeMotionPresent(int pivot) => false;
    }

    [Fact]
    public void TheFrameGoesToTheOnlySlotOrElseTheSecond()
    {
        var avatar = Avatar();
        avatar.FC0[0] = new Anim("a");
        avatar.SetAnimationFrame(3f, 4);
        Assert.Equal((3f, 0f), (avatar.FD4[0], avatar.FD4[1]));
        Assert.Equal(4, avatar.FDC[0]);
        avatar.FCC[0] = 7f;
        avatar.SetAnimationFrame(-1f, 4);
        Assert.Equal((7f, 5), (avatar.FD4[0], avatar.FDC[0]));
        avatar.FC0[1] = new Anim("b");
        avatar.FCC[1] = 2f;
        avatar.SetAnimationFrame(-1f, 2);
        Assert.Equal((7f, 2f), (avatar.FD4[0], avatar.FD4[1]));
        Assert.Equal((5, 3), (avatar.FDC[0], avatar.FDC[1]));
    }

    private sealed class AnyAnim : EnbW3DAssetManager
    {
        public readonly List<string> Names = [];
        public override EnbHAnimClass? GetHAnim(ReadOnlySpan<char> nameText)
        {
            string name = nameText.ToString();
            Names.Add(name);
            var anim = new Anim(name);
            anim.AddRef();
            return anim;
        }
    }

    [Fact]
    public void AGesturePlaysTheAnimationOfItsNumberAndOneOfTheSameUrgencyReplacesIt()
    {
        var saved = EnbW3DAssetManager.Instance;
        var assets = new AnyAnim();
        EnbW3DAssetManager.Instance = assets;
        var bridge = new EnbClientBridge(new EnbTestClient(), new Options(), new EnbIniTestDocs.TextFiles(""));
        try
        {
            string ini = "[HEADER]\r\nLabel=Calm\r\n";
            string[] tags = ["use_controls1", "use_controls2", "use_controls3", "use_controls4", "stop_hard", "start_warp"];
            for (int i = 0; i < tags.Length; i++) ini += $"[BANIM-{i}]\r\nTag={tags[i]}\r\nAnimNumber={11 + i}\r\n";
            var personality = new EnbNlpPersonality();
            Assert.True(personality.Load(new EnbIniTestDocs.TextFiles(ini), "p.ini"));
            var avatar = Avatar();
            avatar.Nlp = new EnbPlayerNlp { Personality = personality };
            bridge.Avatar10 = avatar;
            assets.Names.Clear();
            bridge.PlayGesture(0x50000, 1f, 0, 3);
            Assert.EndsWith("-13", Assert.Single(assets.Names));
            bridge.PlayGesture(0x20000, 1f, 0, -1);
            Assert.EndsWith("-15", assets.Names[^1]);
            bridge.PlayGesture(0x20001, 1f, 0, -1);
            Assert.EndsWith("-16", assets.Names[^1]);
            Assert.Equal((3, 0x20001), (assets.Names.Count, bridge.Field7C));
        }
        finally
        {
            bridge.Avatar10 = null;
            EnbW3DAssetManager.Instance = saved;
        }
    }

    [Fact]
    public void OnlyAShownFlashingGadgetMovesTheBridgeAvatarAndMoreUrgentGesturesStay()
    {
        var saved = EnbW3DAssetManager.Instance;
        EnbW3DAssetManager.Instance = new EnbBridgeAvatarTests.Assets(_ => null);
        var bridge = new EnbClientBridge(new EnbTestClient(), new Options(), new EnbIniTestDocs.TextFiles(""));
        try
        {
            bridge.Mesh8 = new EnbBridgeInterfaceMesh(null, 0) { Model1C = new Model() };
            bridge.SwitchHeld(new EnbSimpleSceneClass());
            bridge.Avatar10 = Avatar();
            var gadget = new Gadget();
            void Flash()
            {
                var e = new EnbFlashingGadgetEvent { Gadget = gadget };
                EnbSignalMap.Interface.Emit(0, null, ref e);
            }
            Flash();
            gadget.Flash20.Present = true;
            Flash();
            Assert.Equal(0x60000, bridge.Field7C);
            gadget.Flags2C |= 4;
            Flash();
            Assert.Equal(0x50000, bridge.Field7C);
            bridge.PlayGesture(0x10000, 1f, 0, -1);
            Assert.Equal(0x10000, bridge.Field7C);
            Flash();
            Assert.Equal(0x10000, bridge.Field7C);
            var none = new EnbFlashingGadgetEvent();
            EnbSignalMap.Interface.Emit(0, null, ref none);
            Assert.Equal(0x10000, bridge.Field7C);
        }
        finally
        {
            bridge.Avatar10 = null;
            bridge.SwitchHeld(null);
            EnbW3DAssetManager.Instance = saved;
        }
    }

    private sealed class Options : IEnbMainViewOptions
    {
        public bool GetBoolean(string name) => false;
        public float GetFloat(string name) => 0f;
    }

    private sealed class Model : EnbRenderObjClass
    {
        public override void AddToScene(IEnbSceneClass scene) { }
        public override void RemoveFromScene() { }
        public override void SetTransform(in EnbMatrix3D m) { }
        public override EnbRenderObjClass Clone() => new Model();
        public override int GetClassId() => 0;
    }
}
