using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The engine of a ship in its frame, 006FDBD0 and 006FD7A0.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbShipEngineFrameTests : IDisposable
{
    private readonly IDisposable _jets;
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly IEnbFileFactory? _savedFiles = EnbClientGameObject.Files;
    private readonly EnbReadFiles _read = new();
    private readonly EnbW3DAssetManager? _savedAssets = EnbW3DAssetManager.Instance;
    private readonly Func<ReadOnlySpan<byte>, EnbMatrix3D, int, float, IEnbRslSound?> _savedCreate = EnbRslSoundSystem.Create;
    private readonly (Action<uint, uint, int>?, Action<uint, uint, int>?) _savedHooks
        = (EnbClientGameObject.ReportFailIfTriggered, EnbClientGameObject.ReportAssertionFailure);
    private readonly List<(uint Text, int Line)> _reports = [];
    private readonly List<string> _log = [];
    private readonly HashSet<string> _missing = [];
    private readonly World _client;

    public EnbShipEngineFrameTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, text) => _reports.Add((text.Address, line));
        EnbClientGameObject.ReportFailIfTriggered = EnbRetailReport.ReportFailIfTriggered;
        EnbClientGameObject.ReportAssertionFailure = EnbRetailReport.ReportAssertionFailure;
        _jets = EnbTestJets.Make();
        EnbClientGameObject.Files = new EnbRawFileFactory(Path.Combine(Path.GetTempPath(), "enb-no-such-folder"));
        EnbReadFiles.Radii = EnbRetailIniDocument.Parse("");
        EnbLegoDefinition.Registry.Clear();
        EnbReadFiles.Legos = EnbRetailIniDocument.Parse("");
        var assets = new EnbGameAssetManager { Dx8 = EnbMainViewOptionsApplyTests.Dx8() };
        foreach (string name in new[] { "plnt_eng_p1", "plnt_eng_p2", "ste01p2" }) assets.AddPrototype(new Proto(name));
        EnbW3DAssetManager.Instance = assets;
        EnbRslSoundSystem.Create = (name, at, mode, volume) =>
        {
            string text = Encoding.Latin1.GetString(name);
            _log.Add($"make {text} {mode} {volume:0.0}");
            return _missing.Contains(text) ? null : new Sound(text, _log);
        };
        _client = new World { FrameTime = 1000, PlayerObjectId = 9 };
    }

    public void Dispose()
    {
        _client.Destroy();
        EnbRetailReport.DiagnosticManager = _savedManager;
        (EnbClientGameObject.ReportFailIfTriggered, EnbClientGameObject.ReportAssertionFailure) = _savedHooks;
        _jets.Dispose();
        EnbClientGameObject.Files = _savedFiles;
        EnbLegoDefinition.ReleaseIni();
        _read.Dispose();
        EnbW3DAssetManager.Instance = _savedAssets;
        EnbRslSoundSystem.Create = _savedCreate;
    }

    private sealed class World : EnbClientBase, IEnbGameObjectFrameClient
    {
        public EnbProjectedDecalManager? DecalManager { get; } = new(EnbRetailIniDocument.Parse(""), EnbW3DAssetManager.Instance!);
        public int Mode { get; set; }
        public bool CameraRunsEngine { get; set; }
        public bool CameraFollows => false;
        public uint TakeOwnEffectId() => 1;
        public void AddChatMessage(int kind, ReadOnlySpan<byte> text, bool plain) { }
        public void QueueCameraEvent(int cameraEvent) { }
        public void AddEffect(EnbEffectBase effect) { }
    }

    private sealed class Sound(string name, List<string> log) : IEnbRslSound, IEnbGameObjectEffectSlot
    {
        public void SetTransform(in EnbMatrix3D transform) { }
        public void Slot6C(int value) { }
        public void Slot70() { }
        public void SlotA0(int value) { }
        public void SlotA4(int value) { }
        public void SlotAC(int value) { }
        public bool IsPlaying() => false;
        public void SlotE4(uint once) { }
        public void Release() { }
        public void AddRef() { }
        public void Attach(EnbRenderObjClass? renderObject, int index) => log.Add($"{name} attach {renderObject?.GetName()} {index}");
        public bool IsActive() => false;
        public void Activate(int value) => log.Add($"{name} start {value}");
        public void SetEnding(int value) => log.Add($"{name} ending {value}");
        public void Deactivate() => log.Add($"{name} stop");
        public void ReleaseRef() => log.Add($"{name} release");
    }

    private sealed class Proto(string name) : EnbPrototypeClass
    {
        public override string? GetName() => name;
        public override int GetClassId() => 0;
        public override EnbRenderObjClass Create() => new Ship(name);
        public override void Destroy() { }
    }

    private sealed class Ship(string name, params string[] bones) : EnbRenderObjClass
    {
        public readonly List<EnbRenderObjClass> Parts = [];
        public readonly List<(EnbRenderObjClass Obj, int Bone)> OnBones = [];
        public override int GetClassId() => 0x7778;
        public override string? GetName() => name;
        public override EnbRenderObjClass Clone() => new Ship(name, bones);
        public override int GetNumBones() => bones.Length;
        public override string? GetBoneName(int index) => bones[index];
        public override int GetNumSubObjects() => Parts.Count;
        public override EnbRenderObjClass? GetSubObject(int index)
        {
            Parts[index].AddRef();
            return Parts[index];
        }
        public override int GetNumSubObjectsOnBone(int bone) => OnBones.Count(e => e.Bone == bone);
        public override EnbRenderObjClass? GetSubObjectOnBone(int index, int bone)
        {
            var obj = OnBones.Where(e => e.Bone == bone).Select(e => e.Obj).ElementAt(index);
            obj.AddRef();
            return obj;
        }
        public override bool AddSubObjectToBone(EnbRenderObjClass obj, int bone)
        {
            obj.AddRef();
            OnBones.Add((obj, bone));
            return true;
        }
        public override int RemoveSubObject(EnbRenderObjClass obj)
        {
            int i = OnBones.FindIndex(e => ReferenceEquals(e.Obj, obj));
            if (i < 0) return 0;
            OnBones.RemoveAt(i);
            obj.ReleaseRef();
            return 1;
        }
        public string Shown => string.Join(' ', OnBones.Select(e => $"{e.Obj.GetName()}@{e.Bone}{(e.Obj.IsHidden() ? "-" : "+")}{e.Obj.RefCount}"));
    }

    private (EnbClientGameObject, Ship) Add(uint id, byte type, int baseId = 3)
    {
        var obj = EnbClientGameObject.Create(_client, type, id);
        var ship = new Ship("SHIP", "body", "EXHAUST01", "exhaus", "Exhaust");
        ship.AddSubObjectToBone(new Ship("old"), 1);
        obj.SetRenderObj(ship, baseId, 1f);
        _client.AddGameObject(obj);
        _reports.Clear();
        _log.Clear();
        return (obj, ship);
    }

    private static void Set(EnbAuxDataValue<int>* value, int to, uint state = 2)
    {
        value->Value = to;
        value->Property.State = state;
    }

    private static EnbShipAuxData* Tree(EnbClientGameObject obj) => (EnbShipAuxData*)obj.AuxDataTree;

    private string Frame(EnbClientGameObject obj)
    {
        _log.Clear();
        obj.Process();
        if (obj.AuxDataTree != null) obj.AuxDataTree->Property.State = 2;
        obj.NormalizeAuxData();
        return string.Join('|', _log);
    }

    [Theory]
    [InlineData(1, 4, 3, "engine_loop_5", "thrust_loop_5")]
    [InlineData(1, -1, 3, "engine_loop_0", "thrust_loop_0")]
    [InlineData(0, 4, 3, "npc_engine_loop_3", "npc_thrust_loop_3")]
    [InlineData(0, 0, 13, "npc_engine_loop_1", "npc_thrust_loop_1")]
    [InlineData(0, 0, -8, "npc_engine_loop_-2", "npc_thrust_loop_-2")]
    public void TheLoopsAreMadeWhenTheEngineChanges(int type, int trail, int baseId, string engine, string thrust)
    {
        var (obj, _) = Add(5, (byte)type, baseId);
        Assert.Equal("", Frame(obj));
        Set(&Tree(obj)->EngineTrailType, trail, 1);
        Assert.Equal("", Frame(obj));
        Set(&Tree(obj)->EngineTrailType, trail);
        Assert.Equal($"make {engine} 0 1.0|{engine} attach SHIP -1|make {thrust} 0 1.0|{thrust} attach SHIP -1", Frame(obj));
        Assert.True(obj.EffectSlots[0] == null && obj.EffectSlots[1] == null && obj.EffectSlots[2] != null && obj.EffectSlots[3] != null);
        Assert.Equal("", Frame(obj));
        // Anew: the old two go, each before its new one. Without a file of the name: the general one.
        _missing.UnionWith([engine, thrust]);
        Set(&Tree(obj)->EngineTrailType, trail);
        Assert.Equal($"{engine} ending 1|{engine} stop|{engine} release|make {engine} 0 1.0|make engine_loop_1 0 1.0|engine_loop_1 attach SHIP -1"
            + $"|{thrust} ending 1|{thrust} stop|{thrust} release|make {thrust} 0 1.0|make imploop1.wav 0 1.0|imploop1.wav attach SHIP -1", Frame(obj));
        // And without that one none, and none again.
        _missing.UnionWith(["engine_loop_1", "imploop1.wav"]);
        Set(&Tree(obj)->EngineTrailType, trail);
        Frame(obj);
        Assert.True(obj.EffectSlots[2] == null && obj.EffectSlots[3] == null);
        Set(&Tree(obj)->EngineTrailType, trail);
        Set(&Tree(obj)->EngineThrustState, 1);
        Assert.Equal($"make {engine} 0 1.0|make engine_loop_1 0 1.0|make {thrust} 0 1.0|make imploop1.wav 0 1.0", Frame(obj));
        Assert.True(obj.Byte0FC);
        Assert.Empty(_reports);
    }

    [Fact]
    public void TheEngineGoesOnAndOff()
    {
        var (obj, ship) = Add(5, 1);
        Set(&Tree(obj)->EngineTrailType, 0);
        Frame(obj);
        Assert.Equal("old@1-2", ship.Shown);        // a new ship does not glow (006FCB70)
        // Not valid yet: nothing, also with a value.
        Set(&Tree(obj)->EngineThrustState, 1, 0);
        Assert.Equal(("", false), (Frame(obj), obj.Byte0FC));
        // Off as it was: the glow is not touched.
        Set(&Tree(obj)->EngineThrustState, 0);
        Assert.Equal(("", "old@1-2"), (Frame(obj), ship.Shown));
        Set(&Tree(obj)->EngineThrustState, 1);
        Assert.Equal(("engine_loop_1 start 1|thrust_loop_1 ending 1|thrust_loop_1 stop", true, "old@1+2"), (Frame(obj), obj.Byte0FC, ship.Shown));
        Assert.Equal("", Frame(obj));
        // Two and more is not on.
        Set(&Tree(obj)->EngineThrustState, 2);
        Assert.Equal(("thrust_loop_1 start 1|engine_loop_1 ending 1|engine_loop_1 stop", false, "old@1-2"), (Frame(obj), obj.Byte0FC, ship.Shown));

        // In the warp it is on without its loop; while the warp charges it stays silent.
        obj.StateF8 = 2;
        Assert.Equal(("thrust_loop_1 start 1|thrust_loop_1 ending 1|thrust_loop_1 stop", true, "old@1+2"), (Frame(obj), obj.Byte0FC, ship.Shown));
        obj.StateF8 = 1;
        Assert.Equal(("thrust_loop_1 start 1|engine_loop_1 ending 1|engine_loop_1 stop", false), (Frame(obj), obj.Byte0FC));
        Set(&Tree(obj)->EngineThrustState, 1);
        Assert.Equal(("engine_loop_1 ending 1|engine_loop_1 stop", true, "old@1+2"), (Frame(obj), obj.Byte0FC, ship.Shown));
        obj.StateF8 = 0;
        Set(&Tree(obj)->EngineThrustState, 0);
        Frame(obj);
        Assert.False(obj.Byte0FC);

        // The camera wants the engine of the player's own ship only.
        _client.CameraRunsEngine = true;
        Frame(obj);
        Assert.False(obj.Byte0FC);
        var (own, _) = Add(9, 1);
        Assert.Equal(9u, ((IEnbGameObjectClient)_client).Id112C);
        Frame(own);
        Assert.False(own.Byte0FC);
        Set(&Tree(own)->EngineThrustState, 0);
        Assert.Equal(("", true), (Frame(own), own.Byte0FC));
        _client.CameraRunsEngine = false;
        Frame(own);
        Assert.False(own.Byte0FC);
        Assert.Empty(_reports);
    }

    [Fact]
    public void TheGlowIsHiddenForSomePictures()
    {
        var (obj, ship) = Add(5, 1);
        Assert.Equal(-1, obj.GlowHiddenFrames);
        Set(&Tree(obj)->EngineThrustState, 0);
        obj.GlowHiddenFrames = 2;
        Frame(obj);
        Assert.Equal(2, obj.GlowHiddenFrames);      // the engine is off: it does not count
        Set(&Tree(obj)->EngineThrustState, 1);
        List<(int, string)> seen = [];
        for (int i = 0; i < 4; i++)
        {
            Frame(obj);
            seen.Add((obj.GlowHiddenFrames, ship.Shown));
        }

        Assert.Equal([(1, "old@1-2"), (0, "old@1-2"), (-1, "old@1+2"), (-1, "old@1+2")], seen);
    }

    [Fact]
    public void WhatIsAliveAndWhatIsNoShipHasNone()
    {
        var (obj, ship) = Add(5, 0);
        var alive = &Tree(obj)->IsOrganic;
        alive->Value = 1;
        alive->Property.State = 1;
        Set(&Tree(obj)->EngineTrailType, 0);
        Set(&Tree(obj)->EngineThrustState, 1);
        Assert.Equal(("", false), (Frame(obj), obj.Byte0FC));
        alive->Property.State = 0;
        Frame(obj);
        Assert.True(obj.Byte0FC);
        foreach (byte type in new byte[] { 0x19, 3, 0x26, 0x22 })
        {
            var (other, _) = Add(10u + type, type);
            Assert.Equal(("", false), (Frame(other), other.Byte0FC));
        }
        Assert.Empty(_reports);
    }

    [Fact]
    public void OnLandThePlayersShipsGetOtherExhausts()
    {
        var part = new Ship("part", "exhaust9");
        var (obj, ship) = Add(5, 1);
        ship.Parts.Add(part);
        Set(&Tree(obj)->EngineTrailType, 0);
        Frame(obj);
        Assert.Equal(("old@1-2", ""), (ship.Shown, part.Shown));
        foreach (int mode in new[] { 5, 1 })
        {
            _client.Mode = mode;
            Set(&Tree(obj)->EngineTrailType, 0);
            Frame(obj);
            if (mode == 5) Assert.Equal("old@1-2", ship.Shown);
        }
        // One of the four is not there. Bones 1 and 3; each is held by its bone alone.
        const string Four = "plnt_eng_p1@1-1 plnt_eng_p2@1-1 ste01p2@1-1 plnt_eng_p1@3-1 plnt_eng_p2@3-1 ste01p2@3-1";
        Assert.Equal((Four, "plnt_eng_p1@0-1 plnt_eng_p2@0-1 ste01p2@0-1"), (ship.Shown, part.Shown));
        Set(&Tree(obj)->EngineTrailType, 0);
        Set(&Tree(obj)->EngineThrustState, 1);
        Frame(obj);
        Assert.Equal((Four.Replace('-', '+'), 3), (ship.Shown, part.OnBones.Count));
        Assert.Equal(1, part.RefCount);
        // Another's ship keeps its own.
        var (other, otherShip) = Add(6, 0);
        Set(&Tree(other)->EngineTrailType, 0);
        Frame(other);
        Assert.Equal("old@1-2", otherShip.Shown);
        Assert.Empty(_reports);
    }

    [Fact]
    public void AFrameTakesNothingFromTheHeap()
    {
        var (obj, _) = Add(9, 1);
        Set(&Tree(obj)->EngineTrailType, 0);
        Set(&Tree(obj)->EngineThrustState, 1);
        for (int i = 0; i < 3; i++) Frame(obj);
        obj.Process();
        EnbNext.RetailRender.Tests.EnbAllocations.None(1000, () => obj.Process());
    }
}
