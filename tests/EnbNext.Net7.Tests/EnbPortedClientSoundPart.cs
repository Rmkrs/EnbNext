using System.Text;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The sound in the ported client as a whole: the library, the music and the sounds of the sector, in the frame as 00744690 calls them (0043AE30, 0043C660, 0043FAA0),
/// the sounds that hits and shots make, a speech now and then. The mixer has no output.</summary>
internal sealed unsafe class EnbPortedClientSoundPart : EnbPortedClientPart, IEnbMainViewOptions
{
    private readonly EnbMilesSoftwareDevice _miles = new();
    private readonly short[] _mix = new short[44100];
    private EnbWWAudioRig? _rig;
    private EnbMusicManager? _music;
    private EnbSectorAmbient? _sector;
    private uint _last;
    private int _frame, _sectors;

    public bool GetBoolean(string name) => false;
    public float GetFloat(string name) => 80f;

    /// <summary>Nothing new begins. A sound that begins makes what managed-exceptions.md names (its file object, the pointer the game holds), so a test that a frame makes
    /// nothing sets it.</summary>
    public static bool Quiet;

    /// <summary>What the thread of the delayed release still holds goes now; from here on nothing waits.</summary>
    public static void Settle() => EnbSoundDelayedRelease.Stop(10000);

    /// <summary>What was heard at all: the run would be worth nothing without it.</summary>
    public int Loudest { get; private set; }

    public override void Begin(EnbPortedClientWorld client)
    {
        EnbW3DAssetManager? assets = EnbW3DAssetManager.Instance;
        _rig = new EnbWWAudioRig(_miles);
        if (assets != null) assets.Dx8 ??= EnbW3DAssetManager.Instance!.Dx8;
        EnbW3DAssetManager.Instance = assets;
        _rig.Registry.Values["music volume"] = _rig.Registry.Values["sound volume"] = _rig.Registry.Values["dialog volume"] = 100;
        foreach (string n in new[] { "hum", "shot", "word", "tune", "wind" }) _rig.Files[n + ".wav"] = EnbWWAudioPlaylistTests.Tone(1, 8820);
        _rig.Files["sounds.ini"] = Text("[hum]\nSoundFilename=hum.wav\nSoundLoopCount=0\n[shot]\nSoundFilename=shot.wav\nSoundMaxInstances=3\n[word]\nSoundFilename=word.wav\nSoundType=2\n[wind]\nSoundFilename=wind.wav\nSoundLoopCount=0\n");
        _rig.Files["music.ini"] = Text("[Global]\nSilenceMin=1\nSilenceMax=2\n[MusicTheme-000]\nComponentCount=1\nComponent-00=tune.wav\n[MusicTheme-001]\nType=Combat\nComponentCount=1\nComponent-00=tune.wav\n");
        for (int i = 0; i < 40; i++)
            _rig.Files[$"sectorsounds{i}.ini"] = Text("[Low]\nMaxElevation=100\nLoopingAmbient1=wind\nNonLoopingAmbient1=shot\nMinDelay1=1\nMaxDelay1=3\n[High]\nMaxElevation=900\nLoopingAmbient1=hum\n");
        _rig.Files["footsteps.ini"] = Text(string.Concat(Enumerable.Range(0, 32).Select(i => $"[Surface{i}]\nSoundWalking=shot\n")));
        EnbSoundLibrary.Startup();
        EnbSpeechChannels.Start();
        _music = new EnbMusicManager();
        SectorLeft(client);
    }

    private static byte[] Text(string text) => Encoding.ASCII.GetBytes(text.Replace("\n", "\r\n"));

    public override void SectorLeft(EnbPortedClientWorld client) => _sector = EnbSectorAmbient.Enter(_music, _sector, _sectors++ % 40);

    public override void View(EnbPortedClientWorld client)
    {
        uint passed = Math.Min(client.FrameTime - _last, 100);
        _last = client.FrameTime;
        _rig!.Time += passed;
        _frame++;
        if (!Quiet) Begins(client);
        EnbSoundLibrary.OnFrameUpdate(this);              // with 009F1150
        int frames = (int)passed * 441 / 10;
        fixed (short* p = _mix) _miles.Mix(p, frames);
        for (int i = 0; i < frames * 2; i++) Loudest = Math.Max(Loudest, Math.Abs((int)_mix[i]));
    }

    private void Begins(EnbPortedClientWorld client)
    {
        _music!.Update((EnbMusicType)(_frame / 400 % 2), 10, 0, 8);
        _sector!.Update((int)client.FrameTime, _frame / 300 % 2 * 200f);
        if (_frame % 7 == 0)
        {
            var at = EnbMatrix3D.Identity;
            at.M14 = _frame % 200;
            EnbSoundLibrary.Create("shot"u8, &at, 2, 1f);
        }
        if (_frame % 150 == 0) EnbSoundLibrary.Load("word"u8, 2);
        if (_frame % 90 == 0) EnbSpeechChannels.Current->Queue("word"u8, _frame % 16);
    }

    public override void AfterPackets(EnbPortedClientWorld client)
    {
        if (!Quiet) EnbSpeechChannels.Current->Update();
    }

    public override void End(EnbPortedClientWorld client)
    {
        Assert.True(Loudest > 300 || _frame < 100);
        EnbSpeechChannels.End();
        _sector!.Destroy();
        _music!.Destroy();
        EnbW3DAssetManager? assets = EnbW3DAssetManager.Instance;
        EnbSoundLibrary.Shutdown();
        _rig!.Dispose();
        EnbW3DAssetManager.Instance = assets;
    }
}
