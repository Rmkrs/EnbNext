using System.Numerics;
using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The frame of a game object, 006F3C60, 006FC9A0, 006FF1D0, 006FBEF0, 006FC880, 00810540.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbClientObjectFrameTests : IDisposable
{
    private readonly IDisposable _jets;
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly IEnbFileFactory? _savedFiles = EnbClientGameObject.Files, _savedEffectFiles = EnbEffectFactory.FileFactory;
    private readonly EnbReadFiles _read = new();
    private readonly EnbW3DAssetManager? _savedAssets = EnbW3DAssetManager.Instance;
    private readonly Func<ReadOnlySpan<byte>, EnbMatrix3D, int, float, IEnbRslSound?> _savedCreate = EnbRslSoundSystem.Create;
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _savedLoad = EnbRslSoundSystem.LoadAudioResource;
    private readonly List<(uint Text, int Line)> _reports = [];
    // Other tests put their own here, and some leave them.
    private readonly (Action<uint, uint, int>?, Action<uint, uint, int>?, Action<uint, uint, int>?, Action<uint, uint, int>?) _savedReports =
        (EnbClientGameObject.ReportFailIfTriggered, EnbClientGameObject.ReportAssertionFailure, EnbLegoNode.ReportFailIfTriggered, EnbLegoNode.ReportAssertionFailure);
    private readonly List<string> _log = [];
    private readonly Xunit.Abstractions.ITestOutputHelper _output;
    private readonly Assets _assets = new();
    private readonly World _client;

    public EnbClientObjectFrameTests(Xunit.Abstractions.ITestOutputHelper output)
    {
        _output = output;
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, text) => _reports.Add((text.Address, line));
        EnbClientGameObject.ReportFailIfTriggered = EnbLegoNode.ReportFailIfTriggered = EnbRetailReport.ReportFailIfTriggered;
        EnbClientGameObject.ReportAssertionFailure = EnbLegoNode.ReportAssertionFailure = EnbRetailReport.ReportAssertionFailure;
        EnbClientGameObject.Files = new EnbRawFileFactory(Path.Combine(Path.GetTempPath(), "enb-no-such-folder"));
        _jets = EnbTestJets.Make();
        EnbReadFiles.Radii = EnbRetailIniDocument.Parse("");
        EnbLegoDefinition.Registry.Clear();
        EnbReadFiles.Legos = EnbRetailIniDocument.Parse("");
        EnbEffectFactory.EffectDefinitionIni = default;
        EnbEffectFactory.FileFactory = new EnbIniTestDocs.TextFiles("[EFFECT-443]\nEffectClass=SoundEffect\nDuration=1.5\n[EFFECT-710]\nEffectClass=SoundEffect\nDuration=1.5\n");
        _assets.Dx8 = EnbMainViewOptionsApplyTests.Dx8();
        EnbW3DAssetManager.Instance = _assets;
        EnbRslSoundSystem.Create = (name, _, mode, volume) =>
        {
            string text = Encoding.Latin1.GetString(name);
            _log.Add($"make {text} {mode} {volume:0.0}");
            return new Sound(text, _log);
        };
        EnbRslSoundSystem.LoadAudioResource = (name, mode) =>
        {
            _log.Add($"play {Encoding.Latin1.GetString(name)} {mode}");
            return null;
        };
        _client = new World(_log) { FrameTime = 1000, PlayerObjectId = 9 };
    }

    public void Dispose()
    {
        _client.Destroy();
        (EnbClientGameObject.ReportFailIfTriggered, EnbClientGameObject.ReportAssertionFailure, EnbLegoNode.ReportFailIfTriggered, EnbLegoNode.ReportAssertionFailure) = _savedReports;
        EnbRetailReport.DiagnosticManager = _savedManager;
        EnbClientGameObject.Files = _savedFiles;
        _jets.Dispose();
        EnbLegoDefinition.ReleaseIni();
        _read.Dispose();
        EnbEffectFactory.EffectDefinitionIni = default;
        EnbEffectFactory.FileFactory = _savedEffectFiles;
        EnbW3DAssetManager.Instance = _savedAssets;
        EnbRslSoundSystem.Create = _savedCreate;
        EnbRslSoundSystem.LoadAudioResource = _savedLoad;
    }

    private sealed class World(List<string> log) : EnbClientBase, IEnbGameObjectFrameClient
    {
        public bool CameraRunsEngine => false;
        public bool CameraFollows => false;
        public EnbProjectedDecalManager? DecalManager { get; } = new(EnbRetailIniDocument.Parse(""), EnbW3DAssetManager.Instance!);
        public readonly Dictionary<uint, EnbEffectBase> Effects = [];
        private uint _nextEffect;
        public int Mode => 0;
        public uint TakeOwnEffectId() => --_nextEffect;
        public void AddChatMessage(int kind, ReadOnlySpan<byte> text, bool plain) => log.Add($"say {kind:x} {Encoding.Latin1.GetString(text)}{(plain ? " plain" : "")}");
        public void QueueCameraEvent(int cameraEvent) => log.Add("camera " + cameraEvent);
        public void AddEffect(EnbEffectBase effect)
        {
            Effects.Add(effect.Id, effect);
            log.Add($"effect {(int)effect.Id} on {(effect as EnbEffectSourceObjectBase)?.Source?.ObjectId}");
        }
        public override EnbEffectBase? FindLiveEffectById(uint id) => Effects.GetValueOrDefault(id);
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

    private sealed class Clip(int frames) : EnbHAnimClass
    {
        public override string GetName() => "";
        public override int Load(EnbChunkLoadClass loader) => 0;
        public override int GetNumFrames() => frames;
        public override float GetFrameRate() => 30f;
        public override Vector3 GetTranslation(int pivot, float frame) => default;
        public override Quaternion GetOrientation(int pivot, float frame) => Quaternion.Identity;
        public override EnbMatrix3D GetTransform(int pivot, float frame) => EnbMatrix3D.Identity;
        public override bool GetVisibility(int pivot, float frame) => true;
        public override int GetNumPivots() => 0;
        public override bool IsNodeMotionPresent(int pivot) => false;
    }

    private sealed class Assets : EnbW3DAssetManager
    {
        public readonly Clip Animation = new(11);
        public readonly List<string> Asked = [];
        public override EnbHAnimClass? GetHAnim(ReadOnlySpan<char> name)
        {
            Asked.Add(name.ToString());
            if (name.StartsWith("NONE")) return null;
            Animation.AddRef();
            return Animation;
        }
    }

    // An HLOD as far as 00810540 and the frame ask.
    private sealed class Ship(string? name, params EnbRenderObjClass[] parts) : EnbRenderObjClass
    {
        public readonly List<(float Frame, int Mode)> Played = [];
        public override int GetClassId() => 0x19;
        public override string? GetName() => name;
        public override EnbRenderObjClass Clone() => new Ship(name, parts);
        public override void SetAnimation(EnbHAnimClass? anim, float frame, int playMode) => Played.Add((frame, playMode));
        public override int GetNumSubObjects() => parts.Length;
        public override EnbRenderObjClass? GetSubObject(int index)
        {
            parts[index].AddRef();
            return parts[index];
        }
    }

    private EnbClientGameObject Add(uint id, byte type, EnbRenderObjClass robj)
    {
        var obj = EnbClientGameObject.Create(_client, type, id);
        obj.SetRenderObj(robj, 3, 1f);
        robj.ReleaseRef();
        _client.AddGameObject(obj);
        return obj;
    }

    private static void Set(EnbAuxDataValue<int>* value, int to)
    {
        value->Value = to;
        value->Property.State = 2;
    }

    [Fact]
    public void TheRenderObjectGoesWhereTheObjectIs()
    {
        var robj = new Ship("SHIP");
        var obj = Add(3, 5, robj);
        var update = new EnbConstantPositionalData { Position = new(10, 20, 30), Orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.5f) };
        EnbPositionState.Delete(obj.PositionState);
        obj.PositionState = EnbFixedPositionState.New(&update);
        obj.Process();
        var expected = obj.GetTransform28(false);
        Assert.Equal(expected, robj.Transform);
        Assert.Equal((10f, 20f, 30f), (robj.Transform.M14, robj.Transform.M24, robj.Transform.M34));
        // A transform that is no rotation is repaired first.
        update.Orientation = new Quaternion(0f, 0f, 0.6f, 1.4f);
        EnbPositionState.Delete(obj.PositionState);
        obj.PositionState = EnbFixedPositionState.New(&update);
        Assert.False(obj.GetTransform28(false).IsBasisOrthonormal());
        obj.Process();
        Assert.True(robj.Transform.IsBasisOrthonormal());
        Assert.Equal(10f, robj.Transform.M14);
    }

    private sealed class Controller(Func<string> now, List<string> log) : IEnbGameObjectAttachmentController
    {
        public void RenderObjectChanged(int baseId, EnbRenderObjClass? renderObject) { }
        public void DestroyChildren() { }
        public void Release() { }
        public EnbMatrix3D GetChainTransform(EnbBoneChainView chain) => EnbMatrix3D.Identity;
        public void Update() => log.Add(now());
    }

    [Fact]
    public void TheControllerIsAskedOnceAFrameBeforeTheObjectMoves()
    {
        var robj = new Ship("SHIP");
        var obj = Add(3, 5, robj);
        var update = new EnbConstantPositionalData { Position = new(10, 20, 30), Orientation = Quaternion.Identity };
        EnbPositionState.Delete(obj.PositionState);
        obj.PositionState = EnbFixedPositionState.New(&update);
        obj.AttachmentController = new Controller(() => $"at {robj.Transform.M14}", _log);
        obj.Process();
        Assert.Equal(["at 0"], _log);
        obj.Process();
        Assert.Equal(["at 0", "at 10"], _log);
    }

    [Fact]
    public void AnObjectOfType29StaysWhereItIs()
    {
        var robj = new Ship("SIGN");
        var obj = Add(3, 0x29, robj);
        var update = new EnbConstantPositionalData { Position = new(10, 20, 30), Orientation = Quaternion.Identity };
        EnbPositionState.Delete(obj.PositionState);
        obj.PositionState = EnbFixedPositionState.New(&update);
        obj.StartTime174(Vector3.One);
        _assets.Dx8!.PreviousTextureClock = 0;
        _assets.Dx8.TextureClock = 500;
        obj.Process();
        Assert.Equal((EnbMatrix3D.Identity, 2f), (robj.Transform, obj.TimeLeft174));
    }

    [Fact]
    public void TheTimeRunsDownToZero()
    {
        var obj = Add(3, 5, new Ship("SHIP"));
        obj.Process();
        Assert.Equal(0f, obj.TimeLeft174);
        obj.StartTime174(new(1, 2, 3));
        Assert.Equal((2f, new Vector3(1, 2, 3)), (obj.TimeLeft174, obj.Place178));
        var dx8 = _assets.Dx8!;
        // The two clocks are apart without a sign.
        dx8.PreviousTextureClock = uint.MaxValue - 499;
        dx8.TextureClock = 1000;
        obj.Process();
        Assert.Equal(2f - EnbX87.MulU32(1500, 0.001f), obj.TimeLeft174);
        obj.Process();
        Assert.Equal(0f, obj.TimeLeft174);
    }

    [Fact]
    public void ALightTakesTheNumbersThatChanged()
    {
        var light = new EnbLightClass(0) { Intensity = 9f, Diffuse = new(9, 9, 9), Specular = new(9, 9, 9), Ambient = new(9, 9, 9), AttenuationStart = 9f, AttenuationEnd = 9f };
        var obj = Add(3, 8, light);
        var tree = (EnbLightAuxData*)obj.AuxDataTree;
        void Next(Action change)
        {
            change();
            obj.Process();
            obj.NormalizeAuxData();
        }
        // Valid but not changed: nothing.
        tree->Intensity.Value = 0.5f;
        tree->Intensity.Property.State = 1;
        obj.Process();
        Assert.Equal(9f, light.Intensity);
        tree->Object.Property.State = 2;
        Next(() => tree->Intensity.Property.State = 2);
        Assert.Equal((0.5f, new Vector3(9, 9, 9), 9f), (light.Intensity, light.Diffuse, light.AttenuationStart));
        Next(() =>
        {
            tree->DiffuseRGB.Value = new() { X = 1, Y = 2, Z = 3 };
            tree->SpecularRGB.Value = new() { X = 4, Y = 5, Z = 6 };
            tree->AmbientRGB.Value = new() { X = 7, Y = 8, Z = 9 };
            tree->DiffuseRGB.Property.State = tree->SpecularRGB.Property.State = tree->AmbientRGB.Property.State = tree->Object.Property.State = 2;
        });
        Assert.Equal((new Vector3(1, 2, 3), new Vector3(4, 5, 6), new Vector3(7, 8, 9)), (light.Diffuse, light.Specular, light.Ambient));
        (float, float) With(int kind, bool kindChanged, bool factorsChanged)
        {
            light.AttenuationStart = light.AttenuationEnd = -1f;
            tree->Attenuation.Value = (EnbLightAttenuation)kind;
            tree->AttenuationFactors.Value = new() { X = 100, Y = 200, Z = 300 };
            tree->Attenuation.Property.State = kindChanged ? 2u : 1u;
            tree->AttenuationFactors.Property.State = factorsChanged ? 2u : 1u;
            obj.Process();
            return (light.AttenuationStart, light.AttenuationEnd);
        }
        Assert.Equal((1000000f, 1000000f), With(0, true, false));
        Assert.Equal((100f, 200f), With(1, false, true));
        Assert.Equal((100f, 100f), With(2, true, true));
        Assert.Equal((100f, 200f), With(3, true, false));
        Assert.Equal((-1f, -1f), With(4, true, true));
        Assert.Equal((-1f, -1f), With(1, false, false));
    }

    [Fact]
    public void WhatCanBeMinedShowsHowFullItIs()
    {
        var obj = Add(3, 0x26, new EnbRslRenderObjClass(0));
        var full = &((EnbHarvestableAuxData*)obj.AuxDataTree)->PercentFull;
        obj.Process();
        Assert.Equal(-1, obj.ShownFillState);
        foreach (var (value, state) in new[] { (1f, 0), (0.75f, 0), (0.7499f, 1), (0.3f, 1), (0.2999f, 2), (1e-4f, 2), (0.99e-4f, 3), (0f, 3), (1f, 0), (float.NaN, 3) })
        {
            full->Value = value;
            full->Property.State = 1;
            obj.Process();
            int before = obj.ShownFillState;
            full->Property.State = 2;
            obj.Process();
            Assert.True(obj.ShownFillState == state, $"{value}: {obj.ShownFillState}");
            Assert.True(state == before || value is 1f or 0.7499f or 0.2999f or 0.99e-4f or float.NaN);
        }
        // An object of another kind is left alone.
        var other = Add(4, 0x26, new Ship("ROCK"));
        full = &((EnbHarvestableAuxData*)other.AuxDataTree)->PercentFull;
        full->Property.State = 2;
        other.Process();
        Assert.Equal(-1, other.ShownFillState);
    }

    [Theory]
    [InlineData(5, "say 11 Engine unavailable. Please wait.|play On_Fail 2")]
    [InlineData(6, "play On_Fail 2|say 11 Warp failed - local gravity interference.")]
    [InlineData(7, "say 11 Warp target lost.")]
    [InlineData(8, "say 0 Warp target reached.")]
    [InlineData(9, "say 11 Warp followers disrupted.")]
    [InlineData(10, "")]
    [InlineData(11, "say 11 Warp interrupted - out of energy.")]
    [InlineData(1, "")]
    public void ThePlayerIsToldWhyAWarpEnds(int state, string said)
    {
        var obj = Add(9, 1, new Ship("SHIP"));
        var ship = (EnbShipAuxData*)obj.AuxDataTree;
        Set(&ship->PrivateWarpState, state);
        obj.Process();
        Assert.Equal(said, string.Join('|', _log));
        Assert.Equal(state, obj.StateF8);
        // Once: then it is no change any more.
        _log.Clear();
        ship->PrivateWarpState.Property.State = 1;
        obj.Process();
        Assert.Empty(_log);
        // A type 0 hears nothing of a failed warp, all the rest.
        var npc = Add(4, 0, new Ship("SHIP"));
        Set(&((EnbShipAuxData*)npc.AuxDataTree)->PrivateWarpState, state);
        npc.Process();
        Assert.Equal(state == 6 ? "" : said, string.Join('|', _log));
    }

    [Fact]
    public void TheWarpOfThePlayersShip()
    {
        var robj = new Ship("SHIP");
        var obj = Add(9, 1, robj);
        var ship = (EnbShipAuxData*)obj.AuxDataTree;
        Set(&ship->CurrentStats.WarpPowerLevel, 4);
        ship->CurrentStats.Object.Property.State = 1;
        // Not new, or the engine makes its own loops first (EnbShipEngineFrameTests).
        Set(&ship->EngineTrailType, 3);
        ship->EngineTrailType.Property.State = 1;
        Set(&ship->GlobalWarpState, 1);
        obj.Process();
        Assert.Equal([
            "play warp_start_4 2", "make engine_loop_25 0 2.5", "make Warp_Secondary 0 1.0", "engine_loop_25 attach SHIP -1", "Warp_Secondary attach SHIP -1",
            "camera 2", "effect -1 on 9"], _log);
        Assert.Equal((unchecked((uint)-1), false, 1), (obj.WarpEffectId, obj.IsUnfolded, obj.StateF8));
        Assert.Equal(["SHIP.SHIP-1"], _assets.Asked);
        Assert.Equal([(0f, 2)], robj.Played);

        _log.Clear();
        Set(&ship->GlobalWarpState, 2);
        obj.Process();
        Assert.Equal(["camera 3", "play warp_enter_4 2", "engine_loop_25 start 1", "Warp_Secondary start 1", "effect -2 on 9"], _log);
        // The first effect is taken out, the second has the next id.
        Assert.NotEqual(0u, _client.Effects[unchecked((uint)-1)].Flags & 4);
        Assert.Equal(0u, _client.Effects[unchecked((uint)-2)].Flags & 4);

        _log.Clear();
        Set(&ship->GlobalWarpState, 3);
        obj.Process();
        Assert.Equal(["camera 4", "play warp_exit_4 2", "engine_loop_25 ending 1", "engine_loop_25 stop", "Warp_Secondary ending 1", "Warp_Secondary stop"], _log);
        Assert.NotEqual(0u, _client.Effects[unchecked((uint)-2)].Flags & 4);
        Assert.Equal((0u, true), (obj.WarpEffectId, obj.IsUnfolded));
        Assert.Equal(["SHIP.SHIP-1", "SHIP.SHIP-2"], _assets.Asked);

        // The next warp lets the old sounds go first.
        _log.Clear();
        Set(&ship->GlobalWarpState, 1);
        obj.Process();
        Assert.Equal(["play warp_start_4 2", "engine_loop_25 ending 1", "engine_loop_25 stop", "engine_loop_25 release", "Warp_Secondary ending 1", "Warp_Secondary stop", "Warp_Secondary release"], _log.Take(7));
        Assert.Empty(_reports);
    }

    [Theory]
    [InlineData((byte)0)]
    [InlineData((byte)1)]
    public void TheWarpOfAnotherShip(byte type)
    {
        var obj = Add(4, type, new Ship("SHIP"));
        var ship = (EnbShipAuxData*)obj.AuxDataTree;
        // Neither the stats nor the trail are valid; the level is not looked at then.
        ship->CurrentStats.WarpPowerLevel.Value = 5;
        ship->EngineTrailType.Value = 7;
        Set(&ship->GlobalWarpState, 1);
        obj.Process();
        Assert.Equal([
            "make warp_start_1 2 1.0", "make engine_loop_22 0 1.0", "make Warp_Secondary 0 1.0", "engine_loop_22 attach SHIP -1", "Warp_Secondary attach SHIP -1", "effect -1 on 4"], _log);
        // Only a player's ship folds.
        Assert.Equal(type == 0, obj.IsUnfolded);
        ship->CurrentStats.Object.Property.State = 1;
        foreach (var (level, name) in new[] { (0, 1), (6, 6), (7, 6), (-3, 1) })
        {
            _log.Clear();
            ship->CurrentStats.WarpPowerLevel.Value = level;
            Set(&ship->GlobalWarpState, 9);
            obj.Process();
            Assert.Equal($"make warp_exit_{name} 2 1.0", _log[0]);
        }
        // Each of these is the end of a warp.
        foreach (int state in (int[])[3, 7, 8, 11])
        {
            _log.Clear();
            Set(&ship->GlobalWarpState, state);
            obj.Process();
            Assert.Equal("make warp_exit_1 2 1.0", _log[0]);
        }
        Assert.True(obj.IsUnfolded);
        // Into a warp that it was not seen to charge for: no effect.
        _log.Clear();
        Set(&ship->GlobalWarpState, 2);
        obj.Process();
        Assert.Equal(["make warp_enter_1 2 1.0", "engine_loop_22 start 1", "Warp_Secondary start 1"], _log);
        // Nothing for the other states, and nothing at all with +0x128.
        _log.Clear();
        foreach (int state in (int[])[0, 4, 5, 6, 10, 12])
        {
            Set(&ship->GlobalWarpState, state);
            obj.Process();
            Assert.Equal(state, obj.StateF8);
        }
        obj.HidesWarp = true;
        Set(&ship->GlobalWarpState, 1);
        obj.Process();
        Assert.Equal(12, obj.StateF8);
        Assert.Empty(_log);
    }

    [Fact]
    public void AWarpEffectOfAClassWithoutASourceIsReportedAndShownAllTheSame()
    {
        EnbEffectFactory.EffectDefinitionIni = default;
        EnbEffectFactory.FileFactory = new EnbIniTestDocs.TextFiles("[EFFECT-443]\nEffectClass=RObjLookAtEffect\nBaseAssetID=13\nDuration=1.5\n[EFFECT-710]\nEffectClass=RObjLookAtEffect\nBaseAssetID=13\nDuration=1.5\n");
        EnbReadFiles.Basset = EnbRetailIniDocument.Parse("[BASE-13]\nNULLOBJECT=1\n" + EnbTestJets.Sections);
        var obj = Add(4, 0, new Ship("SHIP"));
        var ship = (EnbShipAuxData*)obj.AuxDataTree;
        Set(&ship->GlobalWarpState, 1);
        obj.Process();
        Assert.Equal([(0x00B6E944u, 0x62A)], _reports);
        Assert.Equal("effect -1 on ", _log[^1]);
        Set(&ship->GlobalWarpState, 2);
        obj.Process();
        Assert.Equal([(0x00B6E944u, 0x62A), (0x00B6E944u, 0x654)], _reports);
        Assert.Equal("effect -2 on ", _log[^1]);
        Assert.Equal(2, _client.Effects.Count);
    }

    [Fact]
    public void AnAnimationIsPlayedByEveryPartThatHasIt()
    {
        Ship inner = new("WING"), nameless = new(null), missing = new("NONE");
        var root = new Ship("SHIP", inner, nameless, missing);
        EnbShipUtils.PlayAnimation(root, 2, 0.5f);
        Assert.Equal(["SHIP.SHIP-2", "WING.WING-2", "NONE.NONE-2"], _assets.Asked);
        Assert.Equal([(5f, 2)], root.Played);
        Assert.Equal([(5f, 2)], inner.Played);
        Assert.Empty(missing.Played);
        Assert.Equal((1, 1, 1), (_assets.Animation.RefCount, inner.RefCount, missing.RefCount));
        Assert.Empty(_reports);
        EnbShipUtils.PlayAnimation(null, 2, 0.5f);
        Assert.Equal([(0x00B7200Cu, 0x20B)], _reports);
    }

    [Fact]
    public void UnfoldingIsDoneOnceUnlessItIsAskedForAlways()
    {
        var obj = Add(3, 5, new Ship("SHIP"));
        obj.SetUnfolded(true, false);
        Assert.Empty(_assets.Asked);
        obj.SetUnfolded(true, true);
        obj.SetUnfolded(false, false);
        obj.SetUnfolded(false, false);
        Assert.Equal(["SHIP.SHIP-2", "SHIP.SHIP-1"], _assets.Asked);
        Assert.False(obj.IsUnfolded);
    }

    /// <summary>A hundred objects over all kinds, and a hundred of each. The time of a frame is printed, not tested.</summary>
    [Theory]
    [InlineData(100)]
    [InlineData(1600)]
    public void AFrameOfAHundredObjectsOfEveryKindMakesNoGarbage(int count)
    {
        byte[] types = [0, 1, 2, 3, 4, 8, 0xB, 0xC, 0x18, 0x19, 0x1C, 0x22, 0x25, 0x26, 0x27, 0x29];
        var objects = new EnbClientGameObject[count];
        for (int i = 0; i < objects.Length; i++)
        {
            byte type = types[i % types.Length];
            var obj = objects[i] = Add(100 + (uint)i, type, type == 8 ? new EnbLightClass(0) : type == 0x26 ? new EnbRslRenderObjClass(0) : new Ship("SHIP"));
            var data = new EnbAdvancedPositionalData { Time = 1000, Orientation = Quaternion.Identity, Speed = 0.05f, SpeedTarget = 0.05f, YawRate = 0.0001f, YawTarget = 1000f };
            EnbPositionState.Delete(obj.PositionState);
            obj.PositionState = EnbShipPositionState.New(1000, &data);
            if (type is 0 or 1)
            {
                var ship = (EnbShipAuxData*)obj.AuxDataTree;
                ship->IsOrganic.Property.State = ship->EngineThrustState.Property.State = ship->GlobalWarpState.Property.State = ship->CurrentStats.Object.Property.State = 1;
            }
            else if (type == 0x26) ((EnbHarvestableAuxData*)obj.AuxDataTree)->PercentFull.Property.State = 1;
            else if (type == 8) ((EnbLightAuxData*)obj.AuxDataTree)->Intensity.Property.State = 2;
        }
        var dx8 = _assets.Dx8!;
        long before = 0, start = 0;
        for (uint frame = 0; frame < 200; frame++)
        {
            if (frame == 60)
            {
                start = System.Diagnostics.Stopwatch.GetTimestamp();
                before = GC.GetAllocatedBytesForCurrentThread();
            }
            _client.FrameTime = 1000 + frame * 16;
            dx8.PreviousTextureClock = dx8.TextureClock;
            dx8.TextureClock = _client.FrameTime;
            if (frame % 50 == 0) foreach (var obj in objects) obj.StartTime174(Vector3.One);
            for (var node = _client.GameObjects.First; node is not null && node.NextNode is not null; node = node.NextNode) node.NodeObject!.Process();
        }
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        _output.WriteLine($"FRAME {count} objects: {System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds / 140:0.0000} ms");
    }
}
