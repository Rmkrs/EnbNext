using System.Numerics;
using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The views and modes of the sclient and the way out of a sector (00742530, 00745F30, 00745750, 007451D0).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbSClientSectorTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly IEnbFileFactory? _savedFiles = EnbClientGameObject.Files;
    private readonly EnbReadFiles _read = new();
    private readonly string _folder = Directory.CreateTempSubdirectory("enb-sclient").FullName;
    private readonly List<string> _log = [];
    private readonly Client _client;

    private sealed class Client(List<string> log) : EnbSClient
    {
        public override void QueueCameraEvent(int cameraEvent) => log.Add($"camera {cameraEvent}, objects {GameObjects.Count}");
        public void LoseConnection() => IsConnectionLost = true;
        public void Rest() => (IsViewNew, Countdown) = (false, 0);
    }

    private sealed class Lists(object? input) : IEnbClientViewBase
    {
        public object? Object2C => input;
    }

    private sealed class View(string name, List<string> log, IEnbClientViewBase? lists) : IEnbCockpitView
    {
        public IEnbCockpitObject174? Object174 => null;
        public void SetPresented(bool presented) => log.Add(name + (presented ? " on" : " off"));
        public IEnbClientViewBase? GetClientViewBase() => lists;
        public object? GetBoundSceneObject() => name;
        public void UpdateView() { }
        public int Render(bool flag) => 0;
    }

    private sealed class Windows(List<string> log) : IEnbSClientInterface
    {
        private static string Name(object? list) => list == null ? "none" : "list";
        public void ClearViewPanels() => log.Add("clear");
        public void PresentationCleared() => log.Add("no view");
        public void BindSceneObject(object? sceneObject) => log.Add("bind " + sceneObject);
        public void ShowViewPanels(IEnbClientViewBase? viewBase) => log.Add("show " + Name(viewBase));
        public void AfterViewPanelsShown() => log.Add("shown");
        public void HideViewPanels() => log.Add("hide");
        public void Present1290(IEnbClientViewBase? viewBase) => log.Add("1290 " + Name(viewBase));
        public void Present1280(IEnbClientViewBase? viewBase) => log.Add("1280 " + Name(viewBase));
        public void UpdateBoundObject() { }
    }

    public EnbSClientSectorTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, _, _, _) => { };
        EnbClientGameObject.Files = new EnbRawFileFactory(_folder);
        EnbLegoDefinition.Registry.Clear();
        EnbReadFiles.Legos = EnbRetailIniDocument.Parse("");
        _client = new(_log) { FrameTime = 1000, PlayerObjectId = 9 };
        _client.Windows = new Windows(_log);
    }

    public void Dispose()
    {
        _client.Destroy();
        _client.LocalPlayer.Destroy();
        EnbRetailReport.DiagnosticManager = _savedManager;
        EnbClientGameObject.Files = _savedFiles;
        EnbLegoDefinition.ReleaseIni();
        _read.Dispose();
        Directory.Delete(_folder, true);
    }

    private string[] TakeLog()
    {
        string[] log = [.. _log];
        _log.Clear();
        return log;
    }

    [Fact]
    public void AViewTakesThePlaceOfAnother()
    {
        var input = new object();
        var station = new View("station", _log, new Lists(input));
        var film = new View("film", _log, null);
        _client.CockpitView135C = station;
        _client.LoseConnection();
        Assert.True(_client.ShowView(station));
        Assert.Equal(["clear", "bind station", "station on", "show list", "shown", "1290 list", "1280 list"], TakeLog());
        Assert.Equal((station, input, true, false), (_client.ActiveView1350, _client.InputList, _client.IsViewNew, _client.IsConnectionLost));
        Assert.True(_client.IsInAvatarPresentation);
        _client.LoseConnection();
        _client.Rest();
        Assert.True(_client.ShowView(film));
        Assert.Equal(["station off", "clear", "bind film", "film on", "hide", "1290 none", "1280 none"], TakeLog());
        Assert.Equal((film, null, true, true), (_client.ActiveView1350, _client.InputList, _client.IsViewNew, _client.IsConnectionLost));
        Assert.False(_client.IsInAvatarPresentation);
        Assert.False(_client.ShowView(null));
        Assert.Equal(["film off", "clear", "no view", "1280 none"], TakeLog());
        Assert.Null(_client.ActiveView1350);
    }

    [Fact]
    public void EachModeHasItsView()
    {
        var views = Enumerable.Range(0, 7).Select(i => new View("view" + i, _log, null)).ToArray();
        _client.View1358 = views[2];
        _client.FilmView = views[3];
        _client.CockpitView135C = views[4];
        _client.ScriptedFilmView = views[6];
        foreach (int mode in new[] { 2, 3, 4, 6 })
        {
            _client.Rest();
            _client.SetMode(mode);
            Assert.Equal((mode, 3, true), (_client.Mode, _client.Countdown, _client.IsViewNew));
            Assert.Same(views[mode], _client.ActiveView1350);
        }
        // A mode there is not leaves the view.
        _client.Rest();
        _client.SetMode(7);
        Assert.Equal((7, 3, false), (_client.Mode, _client.Countdown, _client.IsViewNew));
        Assert.Same(views[6], _client.ActiveView1350);
        foreach (int mode in new[] { 0, 1, 5 })
        {
            _client.ShowView(views[6]);
            _client.SetMode(mode);
            Assert.Null(_client.ActiveView1350);        // the main view, and there is none
        }
    }

    private sealed class Effect(uint id, List<string> log) : EnbEffectBase(null, id, 0, 0, 0)
    {
        protected internal override void Destruct()
        {
            log.Add("effect");
            base.Destruct();
        }
    }

    [Fact]
    public void NothingOfASectorStays()
    {
        _client.LocalPlayer.Initialize(9);
        var player = (EnbLocalPlayerAuxData*)_client.LocalPlayer.Player;
        _client.AddGameObject(EnbClientGameObject.Create(_client, 1, 9));
        _client.AddGameObject(EnbClientGameObject.Create(_client, 1, 10));
        _client.AddEffect(new Effect(3, _log));
        var avatar = new EnbClientAvatarObject(EnbClientAvatarData.CreateDefault(0, 0, 0), 0, 1, null);
        _client.Avatars.Set(9, avatar);
        player->MusicID.Value = 77;
        player->MusicID.Property.State = 1;
        TakeLog();
        _client.LeaveSector();
        Assert.Equal(["camera 1, objects 2", "effect"], TakeLog());
        Assert.Equal((0, 0, 0, 0), (_client.GameObjects.Count, _client.Effects.Count, _client.Avatars.Count, avatar.RefCount));
        Assert.True(_client.LocalPlayer.Player == &player->Object);
        Assert.NotEqual(77, player->MusicID.Value);
        Assert.Equal(0u, (uint)player->MusicID.Property.State);
        Assert.Equal(9u, _client.PlayerObjectId);
        _client.LeaveSector();
    }

    [Fact]
    public void TheColoursEndAtTheFirstGap()
    {
        _client.LoadColours(EnbClientGameObject.Files!);
        Assert.Empty(_client.Colours);
        File.WriteAllText(Path.Combine(_folder, "colors.ini"), "[Color00]\nRGB=0.5,0.25,1\n[Color01]\nX=1\n[Color02]\nRGB=0,0,1\n[Color04]\nRGB=0,1,0\n", Encoding.Latin1);
        _client.LoadColours(EnbClientGameObject.Files!);
        Assert.Equal([new Vector3(0.5f, 0.25f, 1f), Vector3.One, new Vector3(0f, 0f, 1f)], _client.Colours);
    }
}
