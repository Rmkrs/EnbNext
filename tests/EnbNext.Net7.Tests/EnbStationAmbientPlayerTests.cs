using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>What the tests of the ambient players share: a sound library that writes down what is asked, a render object with bones, the reports.</summary>
internal sealed class EnbAmbientSoundRig : IDisposable
{
    internal sealed class Sound(EnbAmbientSoundRig rig, string name) : IEnbRslSound
    {
        public string Name => name;
        public int State = 1, Loops = 1, Count = 1;
        public float Pan = -1f;
        public void SetTransform(in EnbMatrix3D transform) { }
        public void Slot6C(int value) => rig.Calls.Add($"{name} scene {value}");
        public void Slot70() => rig.Calls.Add($"{name} out");
        public void SlotA0(int value) => rig.Calls.Add($"{name} stop {value}");
        public void SlotA4(int value) { }
        public void SlotAC(int value) => rig.Calls.Add($"{name} fade {value}");
        public bool IsPlaying() => State == 1;
        public void SlotE4(uint once) { }
        public void Release() => Count--;
        public void AddRef() => Count++;
        public void Attach(EnbRenderObjClass? renderObject, int bone) => rig.Calls.Add($"{name} on {renderObject!.GetName()} {bone}");
        public int GetState() => State;
        public void SetPan(float pan) => Pan = pan;
        public int GetLoopCount() => Loops;
    }

    /// <summary>Bone n stands at (n, 0, 0); on "used" something hangs.</summary>
    internal sealed class Mesh(string name, params string[] bones) : EnbRenderObjClass
    {
        public override string? GetName() => name;
        public override int GetNumBones() => bones.Length;
        public override int GetBoneIndex(ReadOnlySpan<char> bone) => Math.Max(0, Array.IndexOf(bones, bone.ToString()));
        public override int GetNumSubObjectsOnBone(int bone) => bones[bone] == "used" ? 1 : 0;
        public override EnbMatrix3D GetBoneTransform(int index)
        {
            var m = EnbMatrix3D.Identity;
            m.M14 = index;
            return m;
        }
        public override EnbRenderObjClass Clone() => this;
        public override int GetClassId() => 0;
    }

    public readonly List<string> Calls = [];
    public readonly List<Sound> Made = [];
    public readonly List<int> Lines = [];
    /// <summary>The library has none of these.</summary>
    public readonly HashSet<string> Missing = [];
    private readonly Func<ReadOnlySpan<byte>, EnbMatrix3D, int, float, IEnbRslSound?> _create = EnbRslSoundSystem.Create;
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _load = EnbRslSoundSystem.LoadAudioResource;
    private readonly EnbRetailReport.DiagnosticQueue? _reports = EnbRetailReport.DiagnosticManager;
    private readonly EnbRandomClass _random = EnbGameRandom.Bdbb84;
    private readonly EnbCrtRand _rand = EnbCrtRand.Shared;

    public EnbAmbientSoundRig()
    {
        EnbRslSoundSystem.Create = (name, at, mode, volume) => Make(EnbRslSoundSystem.Text(name), $" at {at.M14} {mode} {volume}");
        EnbRslSoundSystem.LoadAudioResource = (name, mode) => Make(EnbRslSoundSystem.Text(name), $" flat {mode}");
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => Lines.Add(line);
        EnbGameRandom.Bdbb84 = new(0);
        EnbCrtRand.Shared = new EnbCrtRand();
    }

    private Sound? Make(string name, string how)
    {
        Calls.Add(name + how);
        if (Missing.Contains(name)) return null;
        Made.Add(new Sound(this, name));
        return Made[^1];
    }

    public string[] Take()
    {
        string[] all = [.. Calls];
        Calls.Clear();
        return all;
    }

    /// <summary>The game's file factory with one text.</summary>
    public static void File(string text)
    {
        EnbGameFiles.StartOver();
        EnbGameFiles.Start(new EnbIniTestDocs.TextFiles(text));
    }

    public void Dispose()
    {
        (EnbRslSoundSystem.Create, EnbRslSoundSystem.LoadAudioResource, EnbRetailReport.DiagnosticManager) = (_create, _load, _reports);
        (EnbGameRandom.Bdbb84, EnbCrtRand.Shared) = (_random, _rand);
        EnbGameFiles.StartOver();
    }
}

/// <summary>What the ambient player of the bridge plays (00435390, 00435E50, 00435AE0, 00435610). Expected values by hand.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbStationAmbientPlayerTests : IDisposable
{
    private readonly EnbAmbientSoundRig _rig = new();
    public void Dispose() => _rig.Dispose();

    private static EnbStationAmbientPlayer Make(string more = "") => new(new EnbIniTestDocs.TextFiles("""
        [General]
        FadeOut=1.5
        [Terran]
        LoopingAmbient1=hum
        LoopingAmbient2=air
        NonLoopingAmbient1=blip
        MinDelay1=2
        MaxDelay1=2
        MinPan1=0.25
        MaxPan1=0.75
        [Jenquai]
        LoopingAmbient1=bell
        """.ReplaceLineEndings("\r\n") + "\r\n" + more));

    [Fact]
    public void ARaceBeginsItsLoopsAndTheOldOnesFadeOut()
    {
        var p = Make();
        p.Start(0, 1000);
        Assert.Equal(["hum flat 1", "air flat 1"], _rig.Take());
        Assert.Equal((0, 2, 3000), (p.Channel24, p.Sounds4.Count, p.Random14![0][0]!.Field18));
        p.Start(1, 1000);
        Assert.Equal(["hum fade 1500", "air fade 1500", "bell flat 1"], _rig.Take());
        Assert.Equal([0, 0, 1], _rig.Made.Select(s => s.Count));
        p.StopWithFadeOut();
        Assert.Equal(["bell fade 1500"], _rig.Take());
        p.Start(3, 0);
        p.Start(-1, 0);
        Assert.Equal([0x15A, 0x15B], _rig.Lines);
        Assert.Equal(1, p.Channel24);
    }

    [Fact]
    public void ASoundByChanceComesWhenItsTimeIsThereAtAPanByChance()
    {
        var p = Make();
        p.Update(5);                      // no channel yet
        p.Start(0, 1000);
        _rig.Take();
        p.Update(2999);
        Assert.Empty(_rig.Take());
        for (int i = 0; i < 5; i++)
        {
            p.Update(3000 + 2000 * i);
            Assert.Equal(["blip flat 1"], _rig.Take());
            Assert.InRange(_rig.Made[^1].Pan, 0.25f, 0.75f);
            p.Update(4999 + 2000 * i);
            Assert.Empty(_rig.Take());
        }
        Assert.True(_rig.Made.Skip(2).Select(s => s.Pan).Distinct().Count() > 3);
        Assert.Equal(7, p.Sounds4.Count);
        // Over the wrap of the clock, too.
        p.Random14![0][0]!.Field18 = unchecked((int)0xFFFFFFF0);
        p.Update(unchecked((int)0xFFFFFFEF));
        Assert.Empty(_rig.Take());
        p.Update(3);
        Assert.Single(_rig.Take());
        p.Random14[0][0]!.Field18 = 0x7FFFFFF0;           // and over the change of the sign
        p.Update(unchecked((int)0x80000005));
        Assert.Single(_rig.Take());
        p.Random14[0][0]!.Field18 = 2003;
        _rig.Missing.Add("blip");
        p.Update(2003);
        Assert.Equal(9, p.Sounds4.Count);     // none was made: nothing is held, the next time is set all the same
        Assert.Equal(4003, p.Random14[0][0]!.Field18);
    }

    [Fact]
    public void WhatHasEndedIsLetGo()
    {
        var p = Make();
        _rig.Missing.Add("air");
        p.Start(0, 0);
        Assert.Equal(2, p.Sounds4.Count);     // the one that is missing stands there as null
        p.Update(0);
        Assert.Equal(1, p.Sounds4.Count);
        _rig.Made[0].State = 2;               // paused is not ended
        p.Update(0);
        Assert.Equal((1, 1), (p.Sounds4.Count, _rig.Made[0].Count));
        _rig.Made[0].State = 0;
        p.Update(0);
        Assert.Equal((0, 0), (p.Sounds4.Count, _rig.Made[0].Count));
    }

    [Fact]
    public void AnotherChannelBeginsWhenOnlyLoopsAreLeft()
    {
        var p = Make();
        p.Start(0, 0);
        _rig.Made[0].Loops = 0;
        p.ChangeTo(1);
        _rig.Take();
        p.Update(9000);
        Assert.Empty(_rig.Take());            // and nothing by chance meanwhile
        _rig.Made[1].State = 0;
        p.Update(9000);
        Assert.Equal(["hum stop 1", "bell flat 1"], _rig.Take());
        Assert.Equal((0, 1), (p.Byte28, p.Channel24));
    }

    [Fact]
    public void SoundsOnBonesPlayThere()
    {
        var p = Make();
        var mesh = new EnbAmbientSoundRig.Mesh("room", "root", "door", "used");
        _rig.Missing.Add("gone");
        p.AddLoopingOnBone(0, "gone", mesh, "door");
        p.AddLoopingOnBone(0, "fan", mesh, "door");
        p.AddLoopingOnBone(0, "never", mesh, "no such bone");
        p.AddRandomOnBone(0, "drip", 100, 100, mesh, "used");
        p.AddRandomOnBone(0, "never", 100, 100, mesh, "root");
        Assert.Equal(4, mesh.RefCount);
        p.Start(0, 1000);
        Assert.Equal(["hum flat 1", "air flat 1", "gone at 1 0 1", "fan at 1 0 1", "fan on room 1", "fan scene 1"], _rig.Take());
        var at = EnbMatrix3D.Identity;
        p.Update(1099, at);
        Assert.Empty(_rig.Take());
        p.Update(1100, at);
        Assert.Equal(["drip at 2 1 1"], _rig.Take());
        Assert.Equal(1200, p.PositionalRandom1C![0][0]!.NextTime20);
        p.Update(5000);
        Assert.Equal(["blip flat 1"], _rig.Take());     // without a place none on a bone
        p.Stop(0);
        Assert.Contains("fan out", _rig.Take());
        Assert.Empty(_rig.Lines);
        p.Destroy();
        Assert.Equal(1, mesh.RefCount);
        Assert.All(_rig.Made, s => Assert.Equal(0, s.Count));
    }

    [Fact]
    public void WhatIsMissingForABoneIsReported()
    {
        var p = Make();
        var mesh = new EnbAmbientSoundRig.Mesh("room", "root", "door");
        p.AddLoopingOnBone(3, "a", mesh, "door");
        p.AddLoopingOnBone(-1, "a", mesh, "door");
        p.AddLoopingOnBone(0, "a", null, "door");
        p.AddLoopingOnBone(0, "a", mesh, null);
        p.AddRandomOnBone(3, "a", 1, 2, mesh, "door");
        p.AddRandomOnBone(-1, "a", 1, 2, mesh, "door");
        p.AddRandomOnBone(0, "a", 1, 2, null, "door");
        p.AddRandomOnBone(0, "a", 1, 2, mesh, null);
        Assert.Equal([0xE3, 0xE4, 0xE5, 0xE6, 0x131, 0x132, 0x133, 0x134], _rig.Lines);
        Assert.Equal(1, mesh.RefCount);
        p.Destroy();
        _rig.Lines.Clear();
        p.Channel24 = 0;
        p.Update(0);
        p.Update(0, EnbMatrix3D.Identity);
        Assert.Equal([0x1C1, 0x193], _rig.Lines);
    }
}
