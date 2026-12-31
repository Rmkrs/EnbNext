using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The sounds of the rooms of a starbase (00441910, 00441C40, 00441DD0, 004420E0, 00441A90). Expected values by hand.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbStarbaseAmbientTests : IDisposable
{
    private readonly EnbAmbientSoundRig _rig = new();
    private readonly EnbStarbaseAmbient _s;

    public EnbStarbaseAmbientTests()
    {
        EnbAmbientSoundRig.File("""
            [General]
            FadeOut=.25
            DefaultMinDelay=1
            DefaultMaxDelay=1
            [Bazaar]
            LoopingAmbient1=crowd
            LoopingAmbient64=music
            LoopingAmbient65=never
            NonLoopingAmbient1=voice
            NonLoopingAmbient2=ping
            FixedPosition2=no
            NonLoopingAmbient3=pong
            FixedPosition3=?
            TrackedMesh1=stall
            TrackedSound1=drip
            TrackedBone1=door
            TrackedMinDelay1=3
            TrackedMaxDelay1=3
            TrackedMesh2=Stall
            TrackedSound2=never
            TrackedBone2=door
            TrackedMesh3=stall
            TrackedBone3=door
            TrackedMesh4=stall
            TrackedSound4=rootless
            TrackedMesh5=stall
            TrackedSound5=unused
            TrackedBone5=door
            OnlyAddSoundIfBoneUsed5=1
            TrackedMesh6=stall
            TrackedSound6=hangs
            TrackedBone6=used
            OnlyAddSoundIfBoneUsed6=1
            LoopingTrackedMesh5=stall
            LoopingTrackedSound5=fan
            LoopingTrackedBone5=door
            LoopingTrackedMesh7=stall
            LoopingTrackedSound7=notused
            LoopingTrackedBone7=door
            OnlyAddLoopingSoundIfBoneUsed7=yes
            [Own Room]
            LoopingAmbient1=own
            """.ReplaceLineEndings("\r\n") + "\r\n");
        _s = new EnbStarbaseAmbient(12);
    }

    public void Dispose() => _rig.Dispose();

    [Fact]
    public void WithItsEndItsFileGoes()
    {
        int texts = EnbRuntimeHeap.LiveOfThread;
        var other = new EnbStarbaseAmbient(12);
        Assert.True(EnbRuntimeHeap.LiveOfThread > texts); // the names, keys and values of starbasesounds12.ini
        other.Destroy();
        Assert.Equal(texts, EnbRuntimeHeap.LiveOfThread);
    }

    [Fact]
    public void ARoomIsFilledFromTheSectionOfItsKindOrItsOwn()
    {
        Assert.Equal((5, 250, 1f, 1f, 0.5f, 12), (_s.ChannelCount20, _s.FadeOut, _s.DefaultMinDelay, _s.DefaultMaxDelay, _s.DefaultMaxPan, _s.Number));
        _s.LoadRoom(2, default);
        Assert.Equal(["crowd", "music"], _s.Looping10![2].AsSpan().ToArray());
        Assert.Equal([("voice", 1), ("ping", 0), ("pong", 1)], _s.Random14![2].AsSpan().ToArray().Select(r => (r!.Name, (int)r.Byte24)));
        Assert.Equal((1000, 1000), (_s.Random14[2][0]!.MinDelay10, _s.Random14[2][0]!.MaxDelay14));
        _s.LoadRoom(0, default);              // no section of that kind
        _s.LoadRoom(1, "Own Room"u8);
        _s.LoadRoom(3, "no such room"u8);
        Assert.Equal([0, 1, 2, 0, 0], _s.Looping10.Select(v => v.Count));
        Assert.Empty(_rig.Lines);
    }

    [Fact]
    public void AMeshBringsItsSounds()
    {
        var stall = new EnbAmbientSoundRig.Mesh("stall", "root", "door", "used");
        _s.LoadMesh(2, stall, default);
        Assert.Equal([("drip", 1, 3000, 3000), ("hangs", 2, 1000, 1000)],
            _s.PositionalRandom1C![2].AsSpan().ToArray().Select(r => (r!.NameC, r.Bone4, r.MinDelay18, r.MaxDelay1C)));
        Assert.Equal([("fan", 1)], _s.Positional18![2].AsSpan().ToArray().Select(r => (r!.Name4, r.Field18)));
        Assert.Equal(4, stall.RefCount);
        _s.LoadMesh(5, stall, "Bazaar"u8);
        _s.LoadMesh(-1, stall, default);
        _s.LoadMesh(2, null, default);
        _s.LoadMesh(2, stall, "Own Room"u8);
        Assert.Equal(4, stall.RefCount);
        Assert.Empty(_rig.Lines);
        _s.Destroy();
        Assert.Equal(1, stall.RefCount);
        _s.LoadMesh(2, stall, default);
        _s.LoadRoom(2, default);
        Assert.Equal([0xEB], _rig.Lines);
        Assert.Equal(1, stall.RefCount);
    }

    [Fact]
    public void WhatHasAPlacePlaysAtABoneByChance()
    {
        _s.LoadRoom(2, default);
        _s.Start(2, 0, 0);
        _rig.Take();
        var room = new EnbBridgeInterfaceMesh(null, 0) { Model1C = new EnbAmbientSoundRig.Mesh("room", "a", "b", "c", "d", "e") };
        var places = new HashSet<string>();
        for (int time = 1000; time <= 12000; time += 1000)
        {
            _s.Update(time, room);
            string[] calls = _rig.Take();
            Assert.Equal(3, calls.Length);
            Assert.Matches("^voice at [0-4] 1 1$", calls[0]);
            Assert.Equal("ping flat 1", calls[1]);
            Assert.Equal(calls[0].Replace("voice", "pong"), calls[2]);     // one place a frame
            places.Add(calls[0]);
        }
        Assert.True(places.Count > 2);
        _s.Update(0, null);
        room.Model1C = null;
        _s.Update(0, room);
        Assert.Equal([0x9B, 0x9D], _rig.Lines);
    }

    [Fact]
    public void WithoutAFileNothingIsThere()
    {
        EnbGameFiles.StartOver();
        EnbGameFiles.Start(new EnbIniTestDocs.TextFiles(""));
        var s = new EnbStarbaseAmbient(1);
        s.LoadRoom(0, default);
        s.LoadRoom(9, "x"u8);
        Assert.Equal((500, 10f, 0), (s.FadeOut, s.DefaultMinDelay, s.Looping10![0].Count));
        s.Destroy();
        Assert.Empty(_rig.Lines);
    }

    [InstalledRetailFact]
    public void AnInstalledStarbaseHasItsRooms()
    {
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        EnbMixResourceCatalog catalog = EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!;
        EnbGameFiles.StartOver();
        EnbGameFiles.Start(new EnbRetailFileFactory(new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, catalog)));
        var s = new EnbStarbaseAmbient(10301);
        Assert.Equal((5500, 10f, 20f), (s.FadeOut, s.DefaultMinDelay, s.DefaultMaxDelay));
        s.LoadRoom(4, "PBAR01"u8);
        s.LoadRoom(2, "PBAR01_V"u8);
        s.LoadRoom(0, default);                           // the sections of the kinds are empty here
        Assert.Equal(["sfx_progen_lounge_loop_a", "mus_progen_lounge"], s.Looping10![4].AsSpan().ToArray());
        Assert.Equal([("sfx_p_lounge_misc_amb_a", 10000, 20000), ("Starbase_Ads_LargeFormat_Progen", 20000, 80000)],
            s.Random14![4].AsSpan().ToArray().Select(r => (r!.Name, r.MinDelay10, r.MaxDelay14)));
        Assert.Equal((40000, 80000), (s.Random14[2][0]!.MinDelay10, s.Random14[2][0]!.MaxDelay14));
        Assert.Equal(0, s.Looping10[0].Count);
        s.LoadMesh(4, new EnbAmbientSoundRig.Mesh("PBAR01_V_1MD", "root", "WELDBOT01C"), "PBAR01"u8);
        Assert.Contains(s.Positional18![4].AsSpan().ToArray(), p => p!.Name4 == "sfx_robot_engine_a" && p.Field18 == 1);
        s.Destroy();
        Assert.Empty(_rig.Lines);
    }
}
