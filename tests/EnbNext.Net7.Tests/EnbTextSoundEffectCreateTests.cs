using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailMath;

namespace EnbNext.Net7.Tests;

/// <summary>The sounds of the interface's texts (006BD270, 006BD420, 006BD060) on the engine's own 009EFEC0, on the mixer without an output.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbTextSoundEffectCreateTests : IDisposable
{
    private readonly EnbMilesSoftwareDevice _miles = new();
    private readonly EnbWWAudioRig _rig;
    private readonly EnbWWAudioClass* _e;
    private readonly short[] _mix = new short[44100 * 2];
    private readonly Func<uint> _clock = EnbTextSoundList.TimeGetTime;
    private uint _now = 1000;

    public EnbTextSoundEffectCreateTests()
    {
        _rig = new EnbWWAudioRig(_miles);
        _rig.Registry.Values["sound volume"] = 100;
        _rig.Files["tone.wav"] = EnbWWAudioPlaylistTests.Tone(1, 4410);
        EnbTextSoundList.TimeGetTime = () => _now;
        _e = _rig.Start();
    }

    public void Dispose()
    {
        EnbTextSoundList.TimeGetTime = _clock;
        _rig.Dispose();
    }

    private int Loudest(int milliseconds)
    {
        int frames = milliseconds * 441 / 10;
        fixed (short* p = _mix) _miles.Mix(p, frames);
        _rig.Time += (uint)milliseconds;
        int most = 0;
        for (int i = 0; i < frames * 2; i++) most = Math.Max(most, Math.Abs((int)_mix[i]));
        return most;
    }

    private static void Play(EnbTextSoundList list, string name, float volume, float seconds)
    {
        var argument = new EnbTextSoundArgument { A = volume, B = seconds };
        argument.Name.AssignCString(Encoding.ASCII.GetBytes(name + "\0"));
        list.Play(ref argument);
    }

    [Fact]
    public void ATextsSoundIsHeardOnceAndStopsWhenItsTimeIsOver()
    {
        var list = new EnbTextSoundList();
        Play(list, "tone.wav", 0.5f, 0.06f);
        EnbAudibleSound* s = ((EnbLibrarySound)list.Entries.Vector![0]!.Sound!).Sound;
        Assert.Equal((0.5f, 1, 0.5f, 1), (s->Priority, s->LoopCount, s->Volume, s->State));
        Assert.InRange(Loudest(40), 5500, 6100);              // half of the 12000 of the file
        _now += 60;
        list.Update();
        Assert.Equal((1, 1), (list.Entries.ActiveCount, s->State));
        EnbHeapRefCountClass.AddRef(&s->Base.Counted);
        _now += 1;
        list.Update();                                        // one millisecond below 0: stopped, released, off the list
        Assert.Equal((0, 0), (list.Entries.ActiveCount, s->State));
        Assert.Equal(0, Loudest(20));
        EnbHeapRefCountClass.ReleaseRef(&s->Base.Counted);
        Play(list, "tone.wav", 1f, 100f);
        list.Destroy();
        Assert.Equal(0, Loudest(20));
        Play(list, "tone.wav", 1f, -1f);                      // no time: it plays, and nobody holds it
        Assert.Equal(0, list.Entries.ActiveCount);
        Assert.True(Loudest(20) > 1000);
        EnbWWAudioClass.FlushPlaylists(_e);
        Play(list, "missing.wav", 1f, 1f);
        Play(list, "", 1f, 1f);
        Assert.Equal(0, list.Entries.ActiveCount);
    }

    private static uint Blocks => EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();

    /// <summary>With a time, without one, and when the list ends before its sounds do.</summary>
    [Theory]
    [InlineData(0.4f, false)]
    [InlineData(-1f, false)]
    [InlineData(0.4f, true)]
    [InlineData(100f, true)]
    public void NothingStaysOfATextsSound(float seconds, bool listEnds)
    {
        uint before = 0;
        for (int round = 0; round < 4; round++)
        {
            var list = new EnbTextSoundList();
            for (int i = 0; i < 5; i++) Play(list, "tone.wav", 0.5f, seconds);
            Assert.Equal(seconds < 0f ? 0 : 5, list.Entries.ActiveCount);
            if (!listEnds)
            {
                Loudest(300);
                _now += 401;
                list.Update();
                Assert.Equal(0, list.Entries.ActiveCount);
            }
            list.Destroy();
            EnbWWAudioClass.OnFrameUpdate(_e, 16);
            EnbSoundDelayedRelease.Stop(10000);
            if (round == 0) before = Blocks; // the file and the room of the lists
        }
        Assert.Equal(before, Blocks);
    }

    /// <summary>A sound of 60 seconds or more is never counted down (006BD420) and would stay as long as the list; the installed texts have none.</summary>
    [InstalledRetailFact]
    public void NoInstalledTextHasASoundThatStays()
    {
        string client = Path.GetDirectoryName(Path.GetDirectoryName(EnbInstalledAssetLocator.TryLocate()!.ClientExecutablePath)!)!;
        var times = Directory.EnumerateFiles(client, "*.ini", SearchOption.AllDirectories)
            .SelectMany(f => Regex.Matches(File.ReadAllText(f, Encoding.Latin1), @"^s*Sound(On|Over|Click)Durs*=s*([-+.0-9]+)", RegexOptions.IgnoreCase | RegexOptions.Multiline))
            .Select(m => float.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)).ToArray();
        Assert.NotEmpty(times);
        Assert.All(times, t => Assert.InRange(t, 0f, 59f));
    }

    [Fact]
    public void BeforeTheEngineIsThereNothingSounds()
    {
        _rig.End();
        Assert.True(EnbWWAudio.Engine == null);
        Assert.Null(EnbTextSoundList.CreateSoundEffect("tone.wav\0"u8));
    }
}
