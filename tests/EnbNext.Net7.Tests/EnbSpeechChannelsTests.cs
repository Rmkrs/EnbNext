using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>Who speaks next (0075AB10..0075B320). The mixer has no output.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbSpeechChannelsTests : IDisposable
{
    private readonly EnbMilesSoftwareDevice _miles = new();
    private readonly EnbWWAudioRig _rig;
    private readonly short[] _mix = new short[4410];
    private readonly EnbRetailReport.DiagnosticQueue? _reports = EnbRetailReport.DiagnosticManager;
    private readonly IEnbFileFactory? _files = EnbClientGameObject.Files;
    private readonly List<int> _lines = [];
    private static uint Blocks => EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();

    public EnbSpeechChannelsTests()
    {
        _rig = new EnbWWAudioRig(_miles);
        _rig.Registry.Values["music volume"] = _rig.Registry.Values["sound volume"] = _rig.Registry.Values["dialog volume"] = 100;
        _rig.Files["short.wav"] = EnbWWAudioPlaylistTests.Tone(1, 4410);        // 100 ms
        _rig.Files["long.wav"] = EnbWWAudioPlaylistTests.Tone(1, 441000);
        _rig.Files["sounds.ini"] = Encoding.ASCII.GetBytes(string.Concat(new[] { "a", "b", "c", "d" }.Select(static n => $"[{n}]\r\nSoundFilename=short.wav\r\n")) + "[long]\r\nSoundFilename=long.wav\r\n");
        EnbSoundLibrary.Startup();
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbSpeechChannels.Start();
        _lines.Clear();
    }

    public void Dispose()
    {
        EnbSpeechChannels.End();
        EnbRetailReport.DiagnosticManager = _reports;
        EnbClientGameObject.Files = _files;
        EnbSoundLibrary.Shutdown();
        _rig.Dispose();
    }

    private static EnbSpeechChannels* All => EnbSpeechChannels.Current;

    // The mixer first, so that what is over is over before the channels look.
    private void Frame(int milliseconds = 50)
    {
        fixed (short* p = _mix) _miles.Mix(p, milliseconds * 441 / 10);
        _rig.Time += (uint)milliseconds;
        EnbWWAudioClass.OnFrameUpdate(EnbWWAudio.Engine, (uint)milliseconds);
        All->Update();
    }

    // What the engine and its thread still hold of a sound that is over goes.
    private static void Settle()
    {
        EnbWWAudioClass.OnFrameUpdate(EnbWWAudio.Engine, 50);
        EnbSoundDelayedRelease.Stop(10000);
    }

    private static string Now(int channel)
    {
        var sound = All->Playing(channel);
        return (sound == null ? "-" : sound->LoopsLeft + " " + (sound->Vt->IsPlaying(sound) ? "plays" : "over")) + ", " + All->Waiting(channel);
    }

    private static bool Plays(int channel) => All->Playing(channel) is var sound && sound != null && sound->Vt->IsPlaying(sound);

    private static void Run(short opcode, EnbPacketTestFrame body)
    {
        EnbClientGameObject.Files = new EnbRawFileFactory(Path.Combine(Path.GetTempPath(), "enb-no-such-folder"));
        using var client = new EnbPacketTestClient();
        var packet = body.Make(opcode);
        Assert.True(packet->Vt->ProcessPacket(packet, client));
        Retail.EnbPacket.Delete(packet);
    }

    private static EnbPacketTestFrame Sound(string name, int channel, bool waits) => new EnbPacketTestFrame().Int(name.Length).Chars(name).Int(channel).Byte(waits ? (byte)1 : (byte)0);

    [Fact]
    public void ThePacketsOfTheServerLetSomebodySpeak()
    {
        Run(0x6A, Sound("long", 3, false));
        Assert.Equal((true, 0), (Plays(3), All->Waiting(3)));
        Run(0x6A, Sound("a", 3, true));
        Run(0x6A, Sound("b", 3, true));
        Run(0x6A, Sound("long", 4, true));
        Run(0x6A, Sound("a", 4, true));
        Assert.Equal((2, 2), (All->Waiting(3), All->Waiting(4)));
        Run(0x6B, new EnbPacketTestFrame().Int(0, 3));                  // the next one speaks
        Assert.Equal((false, 2), (Plays(3), All->Waiting(3)));
        Frame();
        Assert.Equal((true, 1), (Plays(3), All->Waiting(3)));
        Run(0x6B, new EnbPacketTestFrame().Int(1, 3));
        Assert.Equal((false, 0), (Plays(3), All->Waiting(3)));
        Assert.True(Plays(4));
        Run(0x6A, Sound("long", 0, false));
        Run(0x6A, Sound("long", 15, true));
        Run(0x6A, Sound("a", 15, true));
        Frame();
        Run(0x6B, new EnbPacketTestFrame().Int(3, 0));                  // no such command
        Assert.True(Plays(0) && Plays(4) && Plays(15));
        Run(0x6B, new EnbPacketTestFrame().Int(2, 3));
        for (int i = 0; i < 16; i++) Assert.Equal((false, 0), (Plays(i), All->Waiting(i)));
        Run(0x6A, Sound("", 3, true));                                  // nobody
        Assert.Equal(0, All->Waiting(3));
        Assert.Empty(_lines);
        EnbSpeechChannels.End();                                        // before the sound begins
        Run(0x6A, Sound("a", 3, false));
        Run(0x6B, new EnbPacketTestFrame().Int(2, 0));
        EnbSpeechChannels.Start();
    }

    /// <summary>The warnings that are heard in play: client.exe names them nowhere, the server sends the name of their section in sounds.ini. Each has its voice in the installed archives.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void The_warnings_of_the_ship_are_spoken_by_their_voices()
    {
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        var installed = new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!);
        Assert.True(installed.TryRead("sounds.ini", out var ini, out _, out _));
        Dictionary<string, string> voices = new(StringComparer.OrdinalIgnoreCase);
        string section = "";
        foreach (string line in Encoding.Latin1.GetString(ini).Split('\n').Select(static line => line.Split(';')[0].Trim()))
        {
            if (line.StartsWith('[')) section = line.Trim('[', ']');
            else if (line.StartsWith("SoundFilename", StringComparison.OrdinalIgnoreCase)) voices.TryAdd(section, line[(line.IndexOf('=') + 1)..].Trim());
        }
        string[] named = ["Hull_50", "Hull_25", "Hull_10", "Hull_Repaired", "Shield_Crit", "Shield_Malf", "Shields_Offline", "Shield_Dest", "Shields_Repaired", "Reactor_Crit", "Reactor_Offline"];
        string[] warnings = [.. named.Union(voices.Keys.Where(static name => !name.Contains('.') && (name.StartsWith("Hull_") || name.StartsWith("Shield") || name.StartsWith("Reactor_"))), StringComparer.OrdinalIgnoreCase)];
        Assert.DoesNotContain(named, name => !voices.ContainsKey(name));
        EnbSpeechChannels.End();
        EnbSoundLibrary.Shutdown();
        _rig.Files["sounds.ini"] = ini;
        List<string> silent = [];
        foreach (string name in warnings)
            if (installed.TryRead(voices[name], out var wave, out _, out _)) _rig.Files[voices[name]] = wave;
            else silent.Add(name);
        Assert.Empty(silent);
        EnbSoundLibrary.Startup();
        EnbSpeechChannels.Start();
        _lines.Clear();
        static string Voice(int channel) => Path.GetFileName(Encoding.Latin1.GetString(System.Runtime.InteropServices.MemoryMarshal.CreateReadOnlySpanFromNullTerminated(All->Playing(channel)->Buffer->FileName)));
        for (int i = 0; i < warnings.Length; i++)
        {
            Run(0x6A, Sound(warnings[i], i % 16, false));
            Assert.True(Plays(i % 16), warnings[i]);
            Assert.Equal(Path.GetFileName(voices[warnings[i]]), Voice(i % 16), ignoreCase: true);
            Run(0x6A, Sound(warnings[0], (i + 1) % 16, false));         // one voice at a time in the whole client (0043F2D0)
            Assert.False(Plays((i + 1) % 16));
            Run(0x6B, new EnbPacketTestFrame().Int(0, i % 16));
            Frame();
        }
        Run(0x6B, new EnbPacketTestFrame().Int(2, 0));
        // All of them in one channel: one behind the other.
        foreach (string name in warnings) Run(0x6A, Sound(name, 7, true));
        for (int i = 0; i < warnings.Length; i++)
        {
            Frame();
            Assert.Equal((warnings.Length - i - 1, true), (All->Waiting(7), Plays(7)));
            Assert.Equal(Path.GetFileName(voices[warnings[i]]), Voice(7), ignoreCase: true);
            Run(0x6B, new EnbPacketTestFrame().Int(0, 7));
        }
        Assert.Empty(_lines);
    }

    [Fact]
    public void TheNamesOfAChannelAreSaidOneBehindTheOther()
    {
        All->Queue("a"u8, 3);
        All->Queue("b"u8, 3);
        All->Queue("long"u8, 15);
        Assert.Equal((2, 1), (All->Waiting(3), All->Waiting(15)));
        Assert.True(All->Playing(3) == null);              // not before the frame
        All->Update();
        Assert.True(Plays(3) && Plays(15));
        Assert.Equal((1, 0), (All->Waiting(3), All->Waiting(15)));
        nint first = (nint)All->Playing(3), other = (nint)All->Playing(15);
        Frame();
        Assert.Equal(first, (nint)All->Playing(3));
        for (int i = 0; i < 6 && All->Waiting(3) != 0; i++) Frame();
        Assert.Equal(0, All->Waiting(3));
        Assert.True(Plays(3));                              // in the same frame
        for (int i = 0; i < 6; i++) Frame();
        Assert.True(All->Playing(3) == null, Now(3));
        Assert.Equal(other, (nint)All->Playing(15));
        Assert.Empty(_lines);
    }

    [Fact]
    public void WhatIsSaidAtOnceEndsWhatPlays()
    {
        All->PlayNow("long"u8, 0);
        All->Queue("a"u8, 0);
        var old = All->Playing(0);
        EnbHeapRefCountClass.AddRef(&old->Base.Counted);
        Assert.True(Plays(0));
        All->PlayNow("b"u8, 0);
        Assert.False(old->Vt->IsPlaying(old));
        Settle();
        Assert.Equal(1, old->Base.Counted.RefCount);
        EnbHeapRefCountClass.ReleaseRef(&old->Base.Counted);
        Assert.True(Plays(0) && All->Playing(0) != old);
        Assert.Equal(1, All->Waiting(0));
        All->Stop(0);
        Assert.True(All->Playing(0) == null);
        Assert.Equal(1, All->Waiting(0));
        All->Update();
        Assert.True(Plays(0));
        // A name that sounds.ini does not have: silence, where another played.
        All->PlayNow("nobody"u8, 0);
        Assert.True(All->Playing(0) == null);
        All->Stop(0);
        Assert.Empty(_lines);
    }

    [Fact]
    public void ANameWithoutASoundTakesItsFrame()
    {
        All->Queue("nobody"u8, 1);
        All->Queue(""u8, 1);
        All->Queue("a"u8, 1);
        foreach (int left in new[] { 2, 1 })
        {
            All->Update();
            Assert.Equal("-, " + left, Now(1));
        }

        All->Update();
        Assert.True(Plays(1));
    }

    [Fact]
    public void NothingWaitsInAnEmptyChannel()
    {
        for (int i = 0; i < 3000; i++) All->Queue("a"u8, 2);        // more than two blocks of names
        All->Queue("a"u8, 4);
        Assert.Equal(3000, All->Waiting(2));
        All->Empty(2);
        Assert.Equal((0, 1), (All->Waiting(2), All->Waiting(4)));
        All->Empty(2);
        All->Queue("b"u8, 2);
        All->Update();
        Assert.True(Plays(2) && Plays(4));
    }

    [Fact]
    public void AChannelThatIsNoneIsRefused()
    {
        foreach (int channel in new[] { 16, -1, int.MinValue, int.MaxValue })
        {
            All->Queue("a"u8, channel);
            All->PlayNow("a"u8, channel);
            All->Stop(channel);
            All->Empty(channel);
        }

        Assert.Equal([0x3C, 0x46, 0x3C, 0x46, 0x3C, 0x46, 0x3C, 0x46], _lines);
        for (int i = 0; i < EnbSpeechChannels.Count; i++) Assert.Equal("-, 0", Now(i));
    }

    [Fact]
    public void NothingIsLeftAndAFrameMakesNothing()
    {
        uint before = 0;
        for (int i = 0; i < 20; i++)
        {
            EnbSpeechChannels.End();
            EnbSpeechChannels.End();
            Assert.True(EnbSpeechChannels.Current == null);
            Settle();
            if (i == 2) before = Blocks;
            if (i > 2) Assert.Equal(before, Blocks);
            EnbSpeechChannels.Start();
            for (int k = 0; k < EnbSpeechChannels.Count; k++)
            {
                All->PlayNow("long"u8, k);
                All->Queue("a"u8, k);
                All->Queue("b"u8, k);
            }

            All->Stop(5);
            All->Update();
            Assert.Equal((1, 2), (All->Waiting(5), All->Waiting(6)));
        }

        EnbAllocations.None(200, static () => EnbSpeechChannels.Current->Update());
        EnbAllocations.None(200, static () =>
        {
            for (int i = 0; i < 20; i++) EnbSpeechChannels.Current->Queue("nobody"u8, 7);
            EnbSpeechChannels.Current->Empty(7);
        });
    }
}
