using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The music by the place, 0074BFB0. The mixer has no output.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbMusicByPlaceTests : IDisposable
{
    private const string Ini = """
        [Global]
        SilenceMin=.1
        SilenceMax=.1
        [MusicTheme-000]
        Race=Terran
        ComponentCount=1
        Component-00=w.wav
        [MusicTheme-001]
        Race=Progen
        ComponentCount=1
        Component-00=w.wav
        [MusicTheme-002]
        Race=Progen
        ComponentCount=1
        Component-00=w.wav
        [MusicTheme-003]
        Race=Terran
        Type=Starbase
        ComponentCount=1
        Component-00=st.wav
        [MusicTheme-004]
        Race=Progen
        Type=Starbase
        ComponentCount=1
        Component-00=sp.wav
        [MusicTheme-005]
        Type=Starbase
        ComponentCount=1
        Component-00=so.wav
        [MusicTheme-006]
        Sector=7
        ComponentCount=1
        Component-00=alone.wav
        """;

    private sealed class Place : IEnbMusicPlace
    {
        public int Mode { get; set; }
        public int? CameraState { get; set; }
        public bool ShowsStarbase { get; set; }
        public int? StarbaseRace { get; set; }
        public int? PlayerRace { get; set; } = 0;
    }

    private sealed class Nothing : IEnbMusicPlace;

    private readonly EnbMilesSoftwareDevice _miles = new();
    private readonly EnbWWAudioRig _rig;
    private readonly short[] _mix = new short[4410];
    private readonly EnbRandomClass _random = EnbGameRandom.Bdbb84;
    private readonly EnbRetailReport.DiagnosticQueue? _reports = EnbRetailReport.DiagnosticManager;
    private readonly IEnbFileFactory? _files = EnbClientGameObject.Files;
    private readonly List<int> _lines = [];
    private readonly EnbMusicManager _m;
    private readonly EnbClientBase _client;
    private readonly Place _place = new();

    public EnbMusicByPlaceTests()
    {
        _rig = new EnbWWAudioRig(_miles);
        _rig.Registry.Values["music volume"] = _rig.Registry.Values["sound volume"] = _rig.Registry.Values["dialog volume"] = 100;
        foreach (string n in new[] { "w", "st", "sp", "so", "alone" }) _rig.Files[n + ".wav"] = EnbWWAudioPlaylistTests.Tone(1, 4410);
        _rig.Files["sounds.ini"] = "[a]\r\nSoundFilename=w.wav\r\n"u8.ToArray();
        _rig.Files["music.ini"] = Encoding.ASCII.GetBytes(Ini.ReplaceLineEndings("\r\n") + "\r\n");
        EnbSoundLibrary.Startup();
        EnbW3DAssetManager.Instance!.Dx8!.PreviousTextureClock = 0;
        EnbW3DAssetManager.Instance.Dx8.TextureClock = 50;
        EnbTimerOrigin.Reset(() => _rig.Time);
        EnbTimerOrigin.GetMilliseconds();
        EnbGameRandom.Bdbb84 = new(0);
        EnbMusicManager.SetOff(false);
        EnbClientGameObject.Files = new EnbRawFileFactory(Path.Combine(Path.GetTempPath(), "enb-no-such-folder"));
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        _m = new EnbMusicManager();
        _client = new() { FrameTime = 1000, PlayerObjectId = 9 };
        _client.LocalPlayer.Initialize(9);
        _lines.Clear();
    }

    public void Dispose()
    {
        _client.LocalPlayer.Destroy();
        _client.Destroy();
        EnbRetailReport.DiagnosticManager = _reports;
        EnbClientGameObject.Files = _files;
        _m.Destroy();
        EnbMusicManager.SetOff(null);
        EnbGameRandom.Bdbb84 = _random;
        EnbTimerOrigin.Reset();
        EnbSoundLibrary.Shutdown();
        _rig.Dispose();
    }

    private EnbLocalPlayerAuxData* Player => (EnbLocalPlayerAuxData*)_client.LocalPlayer.Player;

    private void Frame()
    {
        fixed (short* p = _mix) _miles.Mix(p, 2205);
        _rig.Time += 50;
        EnbWWAudioClass.OnFrameUpdate(EnbWWAudio.Engine, 50);
        EnbMusicByPlace.Update(_m, _client, _place);
    }

    private EnbMusicType Kind(int mode = 0, int? camera = null, bool starbase = false)
    {
        (_place.Mode, _place.CameraState, _place.ShowsStarbase) = (mode, camera, starbase);
        Frame();
        return (EnbMusicType)_m.Now.CurrentType;
    }

    [Fact]
    public void ThePlaceChoosesTheKind()
    {
        Assert.Equal(EnbMusicType.Wander, Kind());
        Assert.Equal(EnbMusicType.Planet, Kind(1));
        for (int mode = 2; mode < 5; mode++) Assert.Equal(EnbMusicType.Wander, Kind(mode));
        Assert.Equal(EnbMusicType.Planet, Kind(5));
        Assert.Equal(EnbMusicType.None, Kind(6, 3, true));
        Assert.Equal(EnbMusicType.Wander, Kind(7));
        for (int camera = 0; camera < 9; camera++)
            Assert.Equal(camera switch { 3 => EnbMusicType.Stargate, 6 => EnbMusicType.None, _ => EnbMusicType.Starbase }, Kind(1, camera, true));
        Assert.Equal(EnbMusicType.Planet, Kind(1, 0));
        Assert.Empty(_lines);
    }

    /// <summary>Not in the original client: the player may keep combat out of the music.</summary>
    [Fact]
    public void CombatStaysOutWhenThePlayerWantsItSo()
    {
        var own = new EnbNextMusic(() => _m, () => 0);
        own.Step();
        var obj = EnbClientGameObject.Create(_client, 0, 20);
        _client.AddGameObject(obj);
        obj.SetRelationship(new() { Reaction = EnbReaction.Adore, IsAttacking = 1 });
        Assert.Equal(EnbMusicType.Combat, Kind(1));
        own.Player.CombatMusic = false;
        Assert.Equal(EnbMusicType.Planet, Kind(1));
        own.Player.CombatMusic = true;
        Assert.Equal(EnbMusicType.Combat, Kind(1));
        own.Player.CombatMusic = false;
        own.Leave();
        Assert.Equal(EnbMusicType.Combat, Kind(1));
    }

    [Fact]
    public void AnObjectThatAttacksIsCombatWhateverThePlace()
    {
        for (uint id = 20; id < 23; id++) _client.AddGameObject(EnbClientGameObject.Create(_client, 0, id));
        Assert.Equal(EnbMusicType.Planet, Kind(1));
        // The server's byte: whatever is not 0 attacks.
        foreach (var (id, attacks) in new (uint, byte)[] { (20, 1), (21, 1), (22, 1), (20, 2), (21, 0x80), (22, 0xFF) })
        {
            var obj = _client.FindClientObjectByObjectId(id)!;
            obj.SetRelationship(new() { Reaction = EnbReaction.Adore, IsAttacking = attacks });
            Assert.Equal(EnbMusicType.Combat, Kind(6));
            Assert.Equal(EnbMusicType.Combat, Kind(0, 3, true));
            obj.SetRelationship(new() { Reaction = EnbReaction.KillOnSight });
            Assert.Equal(EnbMusicType.None, Kind(6));
        }
    }

    [Theory]
    [InlineData(0, "st.wav")]
    [InlineData(1, null)]
    [InlineData(2, "sp.wav")]
    [InlineData(3, "so.wav")]
    [InlineData(-1, null)]
    [InlineData(null, "so.wav")]
    public void AStarbasePlaysTheMusicOfItsRace(int? race, string? second)
    {
        // Loading takes the themes of any starbase; the race comes in when that one is over.
        _place.StarbaseRace = race;
        Kind(0, null, true);
        EnbMusicCategory* category = _m.Category((int)EnbMusicType.Starbase);
        string? Next()
        {
            for (int i = 0; i < 200 && category->Music == null; i++) Frame();
            string? name = category->Music == null ? null : System.Runtime.InteropServices.Marshal.PtrToStringAnsi((nint)category->Music->Vt->GetFileName(category->Music));
            for (int i = 0; i < 200 && category->Music != null; i++) Frame();
            return name;
        }
        Assert.Equal(("so.wav", second), (Next(), Next()));
    }

    [Fact]
    public void WithoutAnAvatarNothingHappensAndItsRaceIsTheMusics()
    {
        _place.PlayerRace = null;
        Player->MusicID.Value = 6;
        Player->MusicID.Property.State = 2;
        Frame();
        Assert.False(_m.Now.IsLoaded);
        Assert.True(_m.Now.Alone == null);
        _place.PlayerRace = 2;
        Frame();
        Assert.Equal(3, _m.Now.Themes[0].Count);       // two of Progen, and the one of a sector
        // A sclient that answers for nothing yet.
        EnbMusicByPlace.Update(_m, _client, new Nothing());
        Assert.Empty(_lines);
    }

    [Fact]
    public void TheLevelIsTheSumOfTheValidOnes()
    {
        EnbRpgInfoAuxData* rpg = &Player->RPGInfo;
        (rpg->CombatLevel.Value, rpg->TradeLevel.Value, rpg->ExploreLevel.Value) = (1, 20, 300);
        for (int valid = 0; valid < 8; valid++)
        {
            (rpg->CombatLevel.Property.State, rpg->TradeLevel.Property.State, rpg->ExploreLevel.Property.State) = ((uint)valid & 1, (uint)valid & 2, (uint)valid >> 2);
            Frame();
            Assert.Equal((valid & 1) + (valid & 2) * 10 + (valid >> 2) * 300, _m.Now.Level);
        }
        Assert.Empty(_lines);
        _client.LocalPlayer.Destroy();
        Assert.Equal(EnbMusicType.Planet, Kind(1));
        Assert.Equal(0, _m.Now.Level);
        Assert.Equal([0x1057], _lines);
    }

    [Fact]
    public void AMusicIdPlaysAloneOnlyWhenItIsNew()
    {
        Player->MusicID.Value = 6;
        for (uint state = 0; state < 2; state++)
        {
            Player->MusicID.Property.State = state;
            Frame();
            Assert.True(_m.Now.Alone == null);
        }
        Player->MusicID.Property.State = 2;
        Frame();
        EnbAudibleSound* alone = _m.Now.Alone;
        Assert.True(alone != null);
        Assert.Equal("alone.wav", System.Runtime.InteropServices.Marshal.PtrToStringAnsi((nint)alone->Vt->GetFileName(alone)));
        Player->MusicID.Property.State = 1;
        Frame();
        Assert.True(_m.Now.Alone == alone);
        Player->MusicID.Value = -1;
        Player->MusicID.Property.State = 2;
        Frame();
        Assert.True(_m.Now.Alone == null);
    }

    [Fact]
    public void AFrameAllocatesNothing()
    {
        for (uint id = 20; id < 23; id++) _client.AddGameObject(EnbClientGameObject.Create(_client, 0, id));
        for (int i = 0; i < 10; i++) Frame();
        EnbNext.RetailRender.Tests.EnbAllocations.None(1000, () => EnbMusicByPlace.Update(_m, _client, _place));
    }
}
