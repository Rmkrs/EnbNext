using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The music player of Next on the ported client's own music. The mixer has no output.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class NextMusicTests : IDisposable
{
    private const string Ini = """
        [Global]
        CombatFadeIn=.2
        CombatFadeOut=.3
        WanderFadeIn=.4
        WanderFadeOut=.5
        PlanetFadeIn=.6
        PlanetFadeOut=.7
        SilenceMin=2
        SilenceMax=2
        [MusicTheme-000]
        Race=Terran
        ComponentCount=1
        Component-00=TerranWander01-1.mp3
        FadeIn-00=3
        FadeOut-00=3
        [MusicTheme-001]
        Race=Terran
        ComponentCount=1
        Component-00=TerranWander02-1.mp3
        [MusicTheme-002]
        Race=Jenquai
        ComponentCount=1
        Component-00=JenquaiWander01.mp3
        [MusicTheme-003]
        Race=Progen
        ComponentCount=1
        Component-00=ProgenWander01.mp3
        [MusicTheme-004]
        LevelAvailable=5
        ComponentCount=1
        Component-00=Later.mp3
        [MusicTheme-005]
        Type=Combat
        ComponentCount=1
        Component-00=Combat01.mp3
        [MusicTheme-006]
        Type=Combat
        Race=Progen
        ComponentCount=1
        Component-00=ProgenCombat01.mp3
        [MusicTheme-007]
        Type=Planet
        ComponentCount=1
        Component-00=Planet01.mp3
        [MusicTheme-008]
        Sector=42
        ComponentCount=1
        Component-00=Sector.mp3
        [MusicTheme-009]
        Sector=7
        LoopCount=1
        ComponentCount=1
        Component-00=Alone.mp3
        [MusicTheme-010]
        Type=Stargate
        ComponentCount=1
        Component-00=Gate.mp3
        """;

    private readonly EnbMilesSoftwareDevice _miles = new();
    private readonly EnbWWAudioRig _rig;
    private readonly short[] _mix = new short[44100];
    private readonly EnbRandomClass _random = EnbGameRandom.Bdbb84;
    private readonly IEnbFileFactory? _ownFiles = EnbWWAudioClass.OwnFiles;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "enbnext-music-" + Guid.NewGuid().ToString("N"));
    private EnbMusicManager? _m;
    private EnbNextMusic? _next;

    public NextMusicTests()
    {
        _rig = new EnbWWAudioRig(_miles);
        _rig.Registry.Values["music volume"] = _rig.Registry.Values["sound volume"] = _rig.Registry.Values["dialog volume"] = 100;
        foreach (string line in Ini.Split('\n'))
            if (line.Trim() is var l && l.StartsWith("Component-00=", StringComparison.Ordinal)) _rig.Files[l[13..]] = EnbWWAudioPlaylistTests.Tone(1, 441000);
        _rig.Files["sounds.ini"] = "[a]\r\nSoundFilename=Combat01.mp3\r\n"u8.ToArray();
        _rig.Files["music.ini"] = Encoding.ASCII.GetBytes(Ini.ReplaceLineEndings("\r\n") + "\r\n");
        EnbSoundLibrary.Startup();
        EnbW3DAssetManager.Instance!.Dx8!.PreviousTextureClock = 0;
        EnbW3DAssetManager.Instance.Dx8.TextureClock = 50;
        EnbTimerOrigin.Reset(() => _rig.Time);
        EnbTimerOrigin.GetMilliseconds();
        EnbMusicManager.SetOff(false);
        Begin(true);
    }

    private void Begin(bool withNext)
    {
        End();
        EnbGameRandom.Bdbb84 = new(0);
        _m = new EnbMusicManager();
        _next = withNext ? new EnbNextMusic(() => _m, () => 0) : null;
    }

    private void End()
    {
        _next?.Leave();
        _m?.Destroy();
        (_m, _next) = (null, null);
    }

    public void Dispose()
    {
        End();
        EnbMusicManager.SetOff(null);
        EnbGameRandom.Bdbb84 = _random;
        EnbTimerOrigin.Reset();
        EnbSoundLibrary.Shutdown();
        EnbWWAudioClass.OwnFiles = _ownFiles;
        _rig.Dispose();
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private EnbMusicPlayer Player => _next!.Player;

    private EnbAudibleSound* Sound => _m!.Sound;

    private static string? Name(EnbAudibleSound* s) => s == null ? null : System.Runtime.InteropServices.Marshal.PtrToStringAnsi((nint)s->Vt->GetFileName(s));

    private string? Playing => Sound != null && Sound->Vt->IsPlaying(Sound) ? Name(Sound) : null;

    private void Pass(int milliseconds, EnbMusicType kind = EnbMusicType.Wander, int level = 0)
    {
        for (; milliseconds > 0; milliseconds -= 50)
        {
            fixed (short* p = _mix) _miles.Mix(p, 2205);
            _rig.Time += 50;
            EnbWWAudioClass.OnFrameUpdate(EnbWWAudio.Engine, 50);
            _m!.Update(kind, level, 0, 8);
            _next?.Step();
        }
    }

    // Until a piece plays.
    private string Start(EnbMusicType kind = EnbMusicType.Wander)
    {
        for (int i = 0; i < 400 && Playing is null; i++) Pass(50, kind);
        return Playing!;
    }

    private string[] Waiting(EnbMusicType kind)
    {
        ref EnbHeapStdDeque<EnbHeapVector<nint>> q = ref _m!.Category((int)kind)->Queue;
        var names = new string[q.Count];
        for (int i = 0; i < names.Length; i++)
        {
            var v = q.Front;
            names[i] = System.Runtime.InteropServices.Marshal.PtrToStringAnsi((nint)((EnbMusicComponent*)v.First[0])->FileName)!;
            q.PopFront();
            q.PushBack(v);
        }

        return names;
    }

    private EnbMusicTrack Track(string name) => Player.Library.First(t => t.Component.ResourceName == name);

    private static readonly EnbRadioStation s_one = new(Guid.NewGuid(), "One", "http://one/"), s_two = new(Guid.NewGuid(), "Two", "http://two/");
    private int Loudest => _mix.Take(4410).Max(static s => Math.Abs((int)s));
    private bool Listens => _m!.StationSound != null && _m.StationSound->Vt->IsPlaying(_m.StationSound);

    private NextRadioFake Radio()
    {
        var radio = new NextRadioFake();
        _next!.MakeRadio = () => radio;
        return radio;
    }

    private void Hear(NextRadioFake radio, int milliseconds, EnbMusicType kind = EnbMusicType.Wander)
    {
        for (; milliseconds > 0; milliseconds -= 50)
        {
            radio.Send(1);
            Pass(50, kind);
        }
    }

    /// <summary>A station plays in place of the music of the game: through a fight, a planet, a gate, a station, another sector and a theme that would play alone; then the game's music comes back at once.</summary>
    [Fact]
    public void AStationPlaysInPlaceOfTheMusic()
    {
        var radio = Radio();
        Start();
        Player.Listen(s_one);
        Pass(1000);
        Assert.Equal("http://one/", radio.Address);
        Assert.Null(Playing);
        Assert.False(Listens);
        Assert.Equal(0, Loudest);
        radio.Plays(1);
        Hear(radio, 1000);
        Assert.True(Listens);
        Assert.Equal("A song", Player.Radio.Title);
        Assert.Null(Player.Current);
        nint first = (nint)_m!.StationSound;
        foreach (var kind in new[] { EnbMusicType.Combat, EnbMusicType.None, EnbMusicType.Planet, EnbMusicType.Stargate, EnbMusicType.Starbase, EnbMusicType.Wander })
        {
            Hear(radio, 800, kind);
            Assert.Null(Playing);
            Assert.InRange(Loudest, 7000, 9000);
        }

        _m.SetSector(42);
        Hear(radio, 800);
        _m.PlayAlone(9);
        Hear(radio, 800);
        Assert.Null(Playing);
        Assert.InRange(Loudest, 7000, 9000);
        Assert.Equal(first, (nint)_m.StationSound);
        // The volume of the music is its own.
        EnbWWAudioClass.SetMusicVolume(EnbWWAudio.Engine, 0);
        Hear(radio, 200);
        Assert.Equal(0, Loudest);
        EnbWWAudioClass.SetMusicVolume(EnbWWAudio.Engine, 1);
        Hear(radio, 200);
        Assert.InRange(Loudest, 7000, 9000);

        Player.Next();
        Pass(100);
        Assert.Null(radio.Address);
        Assert.NotNull(Start());
        Assert.False(Listens);
        Assert.Null(Player.Station);
    }

    /// <summary>A pause leaves the station, and the next press comes back to it. One that has stopped is silent and is there again when it comes back, with its sound or a new one. Another one begins anew.</summary>
    [Fact]
    public void AStationPausesStopsAndChanges()
    {
        var radio = Radio();
        Start();
        Player.Listen(s_one);
        Pass(100);
        radio.Plays(1);
        Hear(radio, 500);
        Player.Paused = true;
        Pass(1000);
        Assert.Null(radio.Address);
        Assert.False(Listens);
        Assert.Null(Playing);
        Assert.Equal(0, Loudest);
        Player.Paused = false;
        Pass(100);
        Assert.Equal("http://one/", radio.Address);
        radio.Plays(2);
        Hear(radio, 500);
        Assert.InRange(Loudest, 7000, 9000);

        radio.Now = new(EnbRadioState.Waiting, Problem: "No answer.", Again: 2);
        Pass(3000);
        Assert.Equal(0, Loudest);
        Assert.Null(Playing);
        radio.Now = new(EnbRadioState.Playing, 2, 44100);
        Hear(radio, 1000);
        Assert.InRange(Loudest, 7000, 9000);

        Player.Listen(s_two);
        Pass(1000);
        Assert.Equal("http://two/", radio.Address);
        Assert.Equal(0, Loudest);
        // Asked for again while it waits: at once.
        radio.Now = new(EnbRadioState.Refused, Problem: "No.");
        Pass(100);
        int asked = radio.Tuned.Count;
        Player.Listen(s_two);
        Pass(50);
        Assert.Equal([null, "http://two/"], radio.Tuned[asked..]);

        // All sounds are stopped by the client: it begins again.
        radio.Plays(3);
        Hear(radio, 1200);
        EnbWWAudioClass.FlushPlaylists(EnbWWAudio.Engine);
        Hear(radio, 1500);
        Assert.InRange(Loudest, 7000, 9000);
        Player.Play(Track("Combat01.mp3"));
        Pass(1000);
        Assert.Equal("Combat01.mp3", Playing);
        End();
        Assert.True(radio.IsGone);
    }

    /// <summary>Its sound has no end, and nothing of it is garbage.</summary>
    [Fact]
    public void AStationGoesOnForEver()
    {
        var radio = Radio();
        Player.Listen(s_one);
        Pass(100);
        radio.Plays(1);
        Hear(radio, 1000);
        EnbAllocations.None(100, () => Hear(radio, 50));
        // Some twenty-five minutes, its file's length.
        for (int i = 0; i < 31_000; i++)
        {
            Hear(radio, 50);
            if (i % 20 == 0) Assert.InRange(Loudest, 7000, 9000);
        }
    }

    /// <summary>Left alone the music is retail's, piece for piece and at the same moments; the window sees what plays.</summary>
    [Fact]
    public void LeftAloneItIsRetails()
    {
        List<(int, string?, int)> Hear()
        {
            var heard = new List<(int, string?, int)>();
            for (int i = 0; i < 2400; i++)
            {
                var kind = i switch { < 700 => EnbMusicType.Wander, < 900 => EnbMusicType.Combat, < 1000 => EnbMusicType.None, < 1500 => EnbMusicType.Planet, < 1700 => EnbMusicType.Stargate, _ => EnbMusicType.Wander };
                if (i == 1900) _m!.SetSector(42);
                Pass(50, kind, i > 2000 ? 5 : 0);
                float loud = Sound == null ? 0 : Sound->CurrentVolume;
                heard.Add((i, Playing, (int)(loud * 1000)));
            }

            return heard;
        }

        var ours = Hear();
        Scan(0);
        Assert.Same(_ownFiles, EnbWWAudioClass.OwnFiles);
        Assert.Equal("Wander", Player.Category);
        Assert.Equal(11, Player.Library.Count);
        Assert.Equal("Terran Wander 1, part 1", Player.Library[0].Name);
        Begin(false);
        Assert.Equal(Hear(), ours);
        Assert.True(ours.Select(o => o.Item2).Distinct().Count() > 5);
    }

    /// <summary>What plays, where it is and how long it is; it goes to another place, and the place of what is held stays.</summary>
    [Fact]
    public void ItIsHeldAndMovedWithin()
    {
        string first = Start();
        Pass(2000);
        Assert.Equal((first, 10.0), (Player.Current!.Component.ResourceName, Player.Duration));
        Assert.InRange(Player.Position, 1.9, 2.1);
        Player.SeekTo(6);
        Pass(50);
        Assert.InRange(Player.Position, 5.99, 6.06);
        Player.Paused = true;
        Pass(50);
        double held = Player.Position;
        Pass(60000);
        Assert.Equal((held, (string?)null, first), (Player.Position, Playing, Player.Current!.Component.ResourceName));
        Player.SeekTo(3);
        Pass(100);
        Assert.Equal(3.0, Player.Position);
        Player.Paused = false;
        Pass(1000);
        Assert.Equal(first, Playing);
        Assert.InRange(Player.Position, 3.9, 4.05);

        // To its end, held in the silence behind it: nothing begins.
        Player.SeekTo(100);
        Pass(100);
        Assert.InRange(Player.Position, 9.5, 9.65);
        Pass(1000);
        Assert.Null(Playing);
        Player.Paused = true;
        Pass(20000);
        Assert.Equal((null, 0.0, 0.0), (Playing, Player.Position, Player.Duration));
        Assert.Null(Player.Current);
        Player.Paused = false;
        Assert.NotEqual(first, Start());
    }

    /// <summary>A piece that fades out at its end and is taken back is as loud as before.</summary>
    [Fact]
    public void WhatFadesOutComesBack()
    {
        Start();
        Player.Play(Track("TerranWander01-1.mp3"));
        Pass(8500);
        Assert.Equal(2, Sound->Fade);
        Assert.True(Sound->CurrentVolume < .9f);
        Player.SeekTo(4);
        Pass(100);
        Assert.Equal((0, 1f), (Sound->Fade, Sound->CurrentVolume));
        Pass(4000);
        Assert.Equal(2, Sound->Fade);
    }

    /// <summary>The next one comes at once, whatever waits; the one before is over in .6 s; "previous" goes to the beginning, near it to the piece before.</summary>
    [Fact]
    public void NextAndPrevious()
    {
        string first = Start();
        Pass(5000);
        var old = Sound;
        EnbHeapRefCountClass.AddRef(&old->Base.Counted);
        Player.Paused = true;
        Player.Next();
        Assert.False(Player.Paused);
        Pass(50);
        string second = Playing!;
        Assert.NotEqual(first, second);
        Assert.Equal((2, 600), (old->Fade, old->FadeTime));
        Pass(600);
        Assert.False(old->Vt->IsPlaying(old));
        EnbHeapRefCountClass.ReleaseRef(&old->Base.Counted);

        // The queue is empty now: it is filled again, without a silence.
        for (int i = 0; i < 6; i++)
        {
            string before = Playing!;
            Player.Next();
            Pass(100);
            Assert.True(Playing is not null && Playing != before);
        }

        string last = Playing!;
        Pass(5000);
        Player.Previous();
        Pass(50);
        Assert.Equal(last, Playing);
        Assert.InRange(Player.Position, 0, .06);
        var history = new List<string>();
        for (int i = 0; i < 7; i++)
        {
            Player.Previous();
            Pass(100);
            history.Add(Playing!);
        }

        Assert.Equal(first, history[^1]);
        Assert.Equal(second, history[^2]);
        Pass(1000);
        var same = Sound;
        Player.Previous();              // there is none before it
        Pass(50);
        Assert.True(first == Playing && Sound == same);
        Assert.InRange(Player.Position, 0, .06);

        // One that is held is over too.
        Player.Paused = true;
        Pass(100);
        old = Sound;
        EnbHeapRefCountClass.AddRef(&old->Base.Counted);
        Player.Next();
        Pass(700);
        Assert.True(old->Vt->GetState(old) == 0 && Sound != old && Playing is not null);
        EnbHeapRefCountClass.ReleaseRef(&old->Base.Counted);

        // Where the sector has its own theme there are others too.
        _m!.SetSector(42);
        Player.Next();
        Pass(100);
        Assert.Equal(-1, _m.Now.WantedSector);
        _m.SetSector(42);
        Pass(100);
        Assert.Equal("Sector.mp3", Start());
        Player.Next();
        Pass(50);
        Assert.StartsWith("TerranWander", Playing!);

        // In the silence between two.
        Player.SeekTo(9.9);
        Pass(1000);
        Assert.Null(Playing);
        Player.Next();
        Pass(50);
        Assert.NotNull(Playing);
    }

    /// <summary>A piece that is chosen plays at once and whole, whoever's it is; its long fade is a second at most. Then the music goes on.</summary>
    [Fact]
    public void AChosenPiecePlays()
    {
        Start();
        string[] waiting = Waiting(EnbMusicType.Wander);
        foreach (string name in new[] { "Sector.mp3", "Combat01.mp3", "TerranWander01-1.mp3" })
        {
            Player.Play(Track(name));
            Pass(50);
            Assert.Equal((name, name), (Playing, Player.Current!.Component.ResourceName));
            Assert.Equal(waiting.Skip(1), Waiting(EnbMusicType.Wander).Skip(1));
        }

        Assert.InRange(Sound->FadeTime, 1, 1000);
        Pass(1100);
        Assert.Equal(1f, Sound->CurrentVolume);
        Pass(9000);
        Assert.Null(Playing);
        Assert.Contains(Start(), waiting);

        // While there is no music it waits for it.
        Pass(100, EnbMusicType.None);
        Player.Play(Track("Later.mp3"));
        Pass(1000, EnbMusicType.None);
        Assert.Null(Playing);
        Pass(50);
        Assert.Equal("Later.mp3", Playing);

        // At a stargate behind its own theme.
        Start(EnbMusicType.Stargate);
        Pass(100, EnbMusicType.Stargate);
        Player.SeekTo(9.9);
        Pass(20000, EnbMusicType.Stargate);
        Assert.True(Playing is null && !_m!.Now.IsOn);
        Player.Play(Track("Later.mp3"));
        Pass(50, EnbMusicType.Stargate);
        Assert.Equal("Later.mp3", Playing);
    }

    /// <summary>Held music does not come back when another kind is wanted meanwhile; combat, which plays for ever, goes on from its place.</summary>
    [Fact]
    public void HeldWhileAnotherKindComes()
    {
        string first = Start();
        Pass(1000);
        var old = Sound;
        EnbHeapRefCountClass.AddRef(&old->Base.Counted);
        Player.Paused = true;
        Pass(100);
        Pass(3000, EnbMusicType.Combat);
        Assert.Equal((0, null), (old->Vt->GetState(old), Playing));
        EnbHeapRefCountClass.ReleaseRef(&old->Base.Counted);
        Assert.Equal("Combat", Player.Category);
        Player.Paused = false;
        Assert.Equal("Combat01.mp3", Start(EnbMusicType.Combat));
        Pass(23000, EnbMusicType.Combat);
        Assert.InRange(Player.Position, 2.9, 3.1);
        Player.Paused = true;
        Pass(500, EnbMusicType.Combat);
        double held = Player.Position;
        Assert.InRange(held, 2.9, 3.1);
        Player.Paused = false;
        Pass(1000, EnbMusicType.Combat);
        Assert.InRange(Player.Position, held + .9, held + 1.05);
        Assert.NotEqual(first, Start());
    }

    /// <summary>The races the player wants: what waits is chosen anew, what plays ends; the rule is the earlier client's.</summary>
    [Fact]
    public void TheRacesThePlayerWants()
    {
        string first = Start();
        Player.ToggleRace(EnbMusicPlayer.JenquaiRace);
        Assert.Equal(3, Player.Races);
        Pass(100);
        Assert.Equal(first, Playing);
        Assert.Equal([first], Waiting(EnbMusicType.Wander));
        var catalog = EnbRetailMusicCatalog.Parse(EnbRetailIniDocument.Parse(Ini));
        var heard = new HashSet<string>();
        string last = first;
        for (int i = 0; i < 30; i++)
        {
            Player.Next();
            Pass(100);
            Assert.NotEqual(last, Playing);
            heard.Add(last = Playing!);
        }

        string[] Today(string kind, int level) => [.. catalog.Playlist(kind, Player.RaceIncluded, level, null, (_, _) => 0).Select(t => t.Components[0].ResourceName).Order()];
        Assert.Equal(["JenquaiWander01.mp3", "TerranWander01-1.mp3", "TerranWander02-1.mp3"], heard.Order());
        Assert.Equal(Today("Wander", 0), heard.Order());

        // Those of his level.
        Player.ToggleRace(EnbMusicPlayer.TerranRace);
        Player.ToggleRace(EnbMusicPlayer.ProgenRace);
        Pass(100);
        heard.Clear();
        for (int i = 0; i < 30; i++)
        {
            Player.Next();
            Pass(100, level: 5);
            heard.Add(Playing!);
        }

        Assert.Equal(Today("Wander", 5), heard.Order());
        Assert.Equal(["JenquaiWander01.mp3", "Later.mp3", "ProgenWander01.mp3"], heard.Order());

        // In combat too, where a piece plays for ever.
        heard.Clear();
        for (int i = 0; i < 10; i++)
        {
            Player.Next();
            Pass(100, EnbMusicType.Combat);
            Assert.Equal(0, Sound->Vt->GetLoopCount(Sound));
            heard.Add(Playing!);
        }

        Assert.Equal(Today("Combat", 0), heard.Order());

        // Also when the client reads its music only then.
        Begin(true);
        Player.Races = 5;
        _next!.Step();
        Start(EnbMusicType.Combat);
        Assert.Equal(0, Sound->Vt->GetLoopCount(Sound));
        Pass(6000);

        // His own race alone again: the client's rule.
        Player.Races = 0;
        Pass(100);
        for (int i = 0; i < 10; i++)
        {
            Player.Next();
            Pass(100);
            Assert.StartsWith("TerranWander", Playing!);
        }
    }

    private void Write(string name, byte[] bytes)
    {
        string path = Path.Combine(_folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, bytes);
    }

    private void Scan(int count)
    {
        Player.OwnCount = -1;
        Player.Folder = _folder;
        Player.Rescan();
        for (int i = 0; i < 2000 && (Player.OwnCount != count || Player.RescanRequested); i++)
        {
            _next!.Step();
            Thread.Sleep(5);
        }

        Assert.Equal((count, (string?)null), (Player.OwnCount, Player.FolderError));
    }

    /// <summary>The player's own files, under any name, wait beside the game's; one is an MP3 as it comes.</summary>
    [Fact]
    public void ThePlayersOwnFiles()
    {
        byte[] speech = EnbMilesStreamTests.Speech("jenquai-seeker-1.mp3");
        Write("Песня ☆ 1.mp3", speech);
        Write("b.wav", EnbWWAudioPlaylistTests.Tone(2, 441000));
        Write("Combat/fight.wav", EnbWWAudioPlaylistTests.Tone(1, 441000));
        Write("read me.txt", [1]);
        Start();
        Scan(3);
        Assert.Equal(["b", "Песня ☆ 1", "fight"], Player.Library.Where(t => t.Own).Select(t => t.Name));
        var heard = new HashSet<string>();
        for (int i = 0; i < 30; i++)
        {
            Player.Next();
            Pass(100);
            Assert.NotNull(Playing);
            heard.Add(Player.Current!.Name);
        }

        Assert.Equal(new[] { "b", "Terran Wander 1, part 1", "Terran Wander 2, part 1", "Песня ☆ 1" }.Order(), heard.Order());
        heard.Clear();
        for (int i = 0; i < 10; i++)
        {
            Player.Next();
            Pass(100, EnbMusicType.Combat);
            heard.Add(Player.Current!.Name);
        }

        Assert.Equal(["Combat 1", "fight"], heard.Order());

        // The other kinds are the client's.
        Pass(50, EnbMusicType.Planet);
        Assert.Equal(["Planet01.mp3"], Waiting(EnbMusicType.Planet));

        // An MP3 knows its length, and goes on from another place and after it was held.
        Player.Play(Player.Library.First(t => t.Name == "Песня ☆ 1"));
        Pass(500);
        double length = Player.Duration;
        Assert.InRange(length, 2, 60);
        Player.SeekTo(length / 2);
        Pass(50);
        Assert.InRange(Player.Position, length / 2 - .1, length / 2 + .1);
        Player.Paused = true;
        Pass(5000);
        Player.Paused = false;
        Pass(500);
        Assert.InRange(Player.Position, length / 2 + .4, length / 2 + .6);
        Assert.Contains(_mix, s => s != 0);
        Pass((int)(length * 1000));
        Assert.True(Player.Current is null || Player.Current.Name != "Песня ☆ 1");

        // One is gone, another there; an empty folder is the client's music again.
        File.Delete(Path.Combine(_folder, "b.wav"));
        File.Delete(Path.Combine(_folder, "Песня ☆ 1.mp3"));
        Write("new.wav", EnbWWAudioPlaylistTests.Tone(1, 441000));
        Write("newer.wav", EnbWWAudioPlaylistTests.Tone(1, 441000));
        Scan(3);
        Player.Play(Player.Library.First(t => t.Name == "newer"));
        Pass(100);
        Assert.Equal("newer", Player.Current!.Name);
        Assert.True(Playing is not null);
        Directory.Delete(_folder, true);
        Scan(0);
        Pass(50);
        Assert.DoesNotContain(Player.Library, t => t.Own);
        for (int i = 0; i < 6; i++)
        {
            Player.Next();
            Pass(100);
            Assert.StartsWith("TerranWander", Playing!);
        }

        var files = EnbWWAudioClass.OwnFiles;
        Assert.NotSame(_ownFiles, files);
        _next!.Leave();
        Assert.Same(_ownFiles, EnbWWAudioClass.OwnFiles);
    }

    /// <summary>What the server lets play alone is held and passed over too.</summary>
    [Fact]
    public void TheOneTheServerPlays()
    {
        Start();
        _m!.PlayAlone(9);
        Pass(1000);
        Assert.Equal(("Alone.mp3", "Alone"), (Playing, Player.Current!.Name));
        Player.SeekTo(5);
        Player.Paused = true;
        Pass(30000);
        Assert.InRange(Player.Position, 5, 5.06);
        Player.Previous();              // to its beginning
        Pass(100);
        Assert.Equal("Alone.mp3", Playing);
        Assert.InRange(Player.Position, 0, .11);
        Player.Next();
        Pass(50);
        Assert.StartsWith("TerranWander", Playing!);
        Assert.True(_m.Now.Alone == null);
        Player.Previous();
        Pass(50);
        Assert.Equal("Alone.mp3", Playing);
        _m.PlayAlone(9);
        Pass(100);
        Player.Play(Track("ProgenWander01.mp3"));
        Pass(50);
        Assert.Equal("ProgenWander01.mp3", Playing);

        // To its end the client has its way.
        _m.PlayAlone(9);
        Pass(10500);
        Assert.True(_m.Now.Alone == null);
        Assert.NotEqual("Alone.mp3", Start());
    }

    /// <summary>Nothing of it stays, also when it goes before the music or what plays is held; a frame makes nothing.</summary>
    [Fact]
    public void NothingIsLeft()
    {
        End();
        (uint, int) before = default;
        for (int round = 0; round < 30; round++)
        {
            Begin(true);
            Start();
            Player.Races = 5;
            Pass(100);
            for (int i = 0; i < 4; i++)
            {
                Player.Next();
                Pass(100);
            }

            Player.Paused = round % 3 == 0;
            Pass(100);
            if (round % 2 == 0)
            {
                _next!.Leave();
                Assert.True(Sound == null && Waiting(EnbMusicType.Wander).Length == 0);
                Assert.Null(_m!.Own);
            }

            End();
            EnbWWAudioClass.FlushBuffers(EnbWWAudio.Engine);
            EnbSoundDelayedRelease.Stop(10000);
            (uint, int) now = (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), EnbManagedHandles.Live);
            if (round == 5) before = now;
            else if (round > 5) Assert.Equal(before, now);
        }

        Begin(true);
        Start();
        Pass(500);
        EnbAllocations.None(100, () =>
        {
            _m!.Update(EnbMusicType.Wander, 0, 0, 8);
            _next!.Step();
        });
        Player.Paused = true;
        Pass(100);
        EnbAllocations.None(100, () =>
        {
            _m!.Update(EnbMusicType.Wander, 0, 0, 8);
            _next!.Step();
        });
    }
}
