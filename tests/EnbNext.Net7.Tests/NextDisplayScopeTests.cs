using System.Text.Json;
using EnbNext.App;
using EnbNext.Host.Sdl;
using EnbNext.Presentation;
using SDL;

namespace EnbNext.Net7.Tests;

/// <summary>One size and place of the window for all characters, or the character's own, in Next's files.</summary>
public sealed class NextDisplayScopeTests : IDisposable
{
    private static readonly SdlScreen s_screen = new((SDL_DisplayID)1, new(0, 0, 3840, 2160), new(0, 0, 3840, 2100), 3840, 2160, 1, 1);

    private sealed class Window : IEnbDisplayWindow
    {
        public bool Full, Max;
        public (int Width, int Height) Normal = (1280, 720);
        public int Moves;
        public EnbWindowState State => Full ? EnbWindowState.FullScreen : Max ? EnbWindowState.Maximized : EnbWindowState.Normal;
        public int PixelWidth => Full ? 3840 : Max ? 3840 : Normal.Width;
        public int PixelHeight => Full ? 2160 : Max ? 2100 : Normal.Height;
        public EnbUiSize Size => new(PixelWidth / (UiScale ?? 1), PixelHeight / (UiScale ?? 1));
        public (int X, int Y) At = (100, 100);
        public (int X, int Y) Position { get => At; set { At = value; Moves++; } }
        public double? UiScale { get; set; }
        public double Scale => UiScale ?? 1;
        public void SetTitle(string title) { }
        public void RefreshSize() { }
        public void SetPixelSize(int width, int height) => Normal = (width, height);
        public void SetFullScreen(bool on) => Full = on;
        public void Maximize() => Max = true;
        public void Restore() => Max = false;
        public void Frame(bool on) { }
        public int TitleHeight => 0;
        public double? ThumbnailScale { set { } }
        public void Place(int x, int y, int width, int height) => (At, Normal) = ((x, y), (width, height));
        public void Raise() { }
        public double Density => 1;
        public SdlScreen Screen => s_screen;
        public SdlScreen[] Screens => [s_screen];
        public SdlScreen Primary => s_screen;
        public IReadOnlyList<EnbDisplayChoice> Choices(EnbDisplayChoice current) => [new(3840, 2160, EnbDisplayMode.BorderlessFullscreen), new(1600, 900, EnbDisplayMode.Windowed), new(1024, 768, EnbDisplayMode.Windowed)];
        public (int, int, int, int) Now => (At.X, At.Y, Normal.Width, Normal.Height);
    }

    private readonly string _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "enb-display-" + Guid.NewGuid().ToString("N"))).FullName;
    private readonly List<string> _log = [];
    private readonly Window _window = new();
    private long _now = 1000;
    private string Startup => Path.Combine(_root, "startup.json");
    private static readonly EnbStartupPreferences s_all = new() { X = 200, Y = 150, DisplayWidth = 1600, DisplayHeight = 900, MusicRaces = 3 };

    public void Dispose() => Directory.Delete(_root, true);

    private (EnbHostWindow Host, NextDisplayFile File) Open(EnbStartupPreferences? preferences = null)
    {
        var host = new EnbHostWindow(_window, preferences ?? s_all, () => _now);
        host.Open();
        Rest(host);
        return (host, new(host, Startup, _log.Add));
    }

    private void Rest(EnbHostWindow host)
    {
        for (int i = 0; i < 4; i++)
        {
            _now += 250;
            host.Step();
        }
    }

    // The player drags the window or its corner.
    private void Drag(EnbHostWindow host, int x, int y, int width, int height)
    {
        (_window.At, _window.Normal) = ((x, y), (width, height));
        host.Handle(SDL_EventType.SDL_EVENT_WINDOW_MOVED);
        host.Handle(SDL_EventType.SDL_EVENT_WINDOW_PIXEL_SIZE_CHANGED);
        Rest(host);
    }

    private static (int?, int?, int, int) Of(EnbStartupPreferences p) => (p.X, p.Y, p.DisplayWidth, p.DisplayHeight);
    private string PathOf(ulong character) => EnbCharacterDisplayPreferences.PathFor(Startup, 7, character);
    // What stands there.
    private EnbCharacterDisplayPreferences? Todays(ulong character) => File.Exists(PathOf(character)) ? JsonSerializer.Deserialize<EnbCharacterDisplayPreferences>(File.ReadAllText(PathOf(character))) : null;
    private void Write(string path, EnbCharacterDisplayPreferences profile)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(profile));
    }

    /// <summary>One who has his own gets it when he comes, what is for all stays as it was in startup.json, and is back when he goes.</summary>
    [Fact]
    public void HisOwnComesAndGoesWithHim()
    {
        Write(PathOf(9), new(true, 300, 400, DisplayWidth: 1024, DisplayHeight: 768, UiScale: 1.25));
        var (host, file) = Open();
        file.Begin(7, 9);
        Rest(host);
        Assert.Equal((300, 400, 1024, 768), _window.Now);
        Assert.Equal((1.25, true, true), (_window.UiScale, host.IsOwn, host.CanChoose));
        Assert.Equal((200, 150, 1600, 900), Of(host.ForFile));
        Assert.Equal((null, 3), (host.ForFile.UiScale, host.ForFile.MusicRaces));

        // He drags it, and another choice is made meanwhile: each goes where it belongs.
        Drag(host, 310, 410, 1100, 800);
        host.Change(p => p with { MusicRaces = 5 });
        Assert.Same(host.ForFile, host.ForFile);
        Assert.Equal(((200, 150, 1600, 900), 5), (Of(host.ForFile), host.ForFile.MusicRaces));
        file.Step();
        Assert.Equal((true, 310, 410, 1100, 800), (Todays(9)!.Enabled, Todays(9)!.X, Todays(9)!.Y, Todays(9)!.DisplayWidth, Todays(9)!.DisplayHeight));
        Drag(host, 320, 420, 1100, 800);
        _window.At = (320, 421); // and the character goes at once
        file.Leave();
        Rest(host);
        Assert.Equal((200, 150, 1600, 900), _window.Now);
        Assert.Equal((320, 421, false, false, 5), (Todays(9)!.X, Todays(9)!.Y, host.IsOwn, host.CanChoose, host.Preferences.MusicRaces));
        Assert.Same(host.Preferences, host.ForFile);
        Assert.Null(host.Own);
        Assert.Empty(_log);
    }

    /// <summary>One without his own plays in the window for all: what he does with it is for all, and he gets no file.</summary>
    [Fact]
    public void WithoutHisOwnTheWindowIsThatOfAll()
    {
        var (host, file) = Open();
        int moves = _window.Moves;
        file.Begin(7, 9);
        Assert.Equal((moves, false, true), (_window.Moves, host.IsOwn, host.CanChoose));
        Drag(host, 500, 510, 1300, 800);
        file.Step();
        Assert.Equal((500, 510, 1300, 800), Of(host.ForFile));
        moves = _window.Moves;
        file.Leave();
        Assert.Equal((moves, null), (_window.Moves, Todays(9)));

        // One who had some once, and has said that he takes what is for all.
        Write(PathOf(9), new(false, 300, 400, DisplayWidth: 1024, DisplayHeight: 768));
        file.Begin(7, 9);
        Assert.Equal((500, 510, 1300, 800), _window.Now);
        file.Step();
        host.SelectOwn(true);
        Assert.Equal((300, 400, 1024, 768), _window.Now);
    }

    /// <summary>His file is held when he comes: he plays in the window for all, nothing is written into his, and he has his own as soon as it can be read, though not while he tries another size.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HisFileIsHeld(bool member)
    {
        var (group, its) = (Guid.NewGuid(), Guid.NewGuid());
        string path = member ? SavedGroupStore.DisplayPath(Startup, group, its) : PathOf(9);
        Write(path, new(true, 300, 400, DisplayWidth: 1024, DisplayHeight: 768));
        byte[] before = File.ReadAllBytes(path);
        var (host, file) = Open();
        void Steps(double seconds)
        {
            for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed < TimeSpan.FromSeconds(seconds); Thread.Sleep(5)) file.Step();
        }

        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            if (member) file.BeginMember(group, its);
            else file.Begin(7, 9);
            Assert.Equal(((200, 150, 1600, 900), false), (_window.Now, host.IsOwn));
            Drag(host, 500, 510, 1300, 800);
            Steps(1.2);
            Assert.Single(_log);
            // His own begins as it is now, for nobody knows the one in his file; and that is not written either.
            host.SelectOwn(true);
            Rest(host);
            Assert.Equal((500, 510, 1300, 800), _window.Now);
            Steps(1.2);
            host.SelectOwn(false);
            Rest(host);
            Steps(1.2);
        }

        Assert.Equal(before, File.ReadAllBytes(path));
        host.Begin();
        host.Apply(new(1024, 768, EnbDisplayMode.Windowed));
        Steps(1.2);
        Assert.False(host.IsOwn);
        host.Cancel();
        for (var since = System.Diagnostics.Stopwatch.StartNew(); !host.IsOwn; Steps(.01)) Assert.True(since.Elapsed < TimeSpan.FromSeconds(30), "he does not get his own");
        Rest(host);
        Assert.Equal((300, 400, 1024, 768), _window.Now);
        Assert.Equal((500, 510, 1300, 800), Of(host.ForFile));
        Drag(host, 310, 410, 1100, 800);
        file.Leave();
        Rest(host);
        Assert.Equal((500, 510, 1300, 800), _window.Now);
        Assert.Equal((310, 410), (JsonSerializer.Deserialize<EnbCharacterDisplayPreferences>(File.ReadAllText(path))!.X, JsonSerializer.Deserialize<EnbCharacterDisplayPreferences>(File.ReadAllText(path))!.Y));
    }

    /// <summary>System and Character in the options: the first time his own begins as it is; back and forth each has its own; "Cancel" gives back whose it was too, and nothing of a trial is written.</summary>
    [Fact]
    public void ThePlayerChooses()
    {
        var (host, file) = Open();
        file.Begin(7, 9);
        host.Begin();
        host.SelectOwn(true);
        Assert.True(host.IsOwn);
        Assert.Equal((200, 150, 1600, 900), _window.Now);
        host.Apply(new(1024, 768, EnbDisplayMode.Windowed));
        file.Step();
        Assert.Null(Todays(9));
        host.Cancel();
        Rest(host);
        Assert.False(host.IsOwn);
        Assert.Equal((200, 150, 1600, 900), _window.Now);
        file.Step();
        Assert.Null(Todays(9));

        host.Begin();
        host.SelectOwn(true);
        host.Apply(new(1024, 768, EnbDisplayMode.Windowed));
        host.Commit();
        Rest(host);
        file.Step();
        var his = _window.Now;
        Assert.Equal((true, 1024, 768), (Todays(9)!.Enabled, Todays(9)!.DisplayWidth, Todays(9)!.DisplayHeight));
        Assert.Equal((200, 150, 1600, 900), Of(host.ForFile));
        host.SelectOwn(true); // it is that already
        host.SelectOwn(false);
        Rest(host);
        Assert.Equal((200, 150, 1600, 900), _window.Now);
        file.Step();
        Assert.Equal((false, 1024), (Todays(9)!.Enabled, Todays(9)!.DisplayWidth)); // kept for the next time
        host.Begin();
        host.SelectOwn(true);
        Rest(host);
        Assert.Equal(his, _window.Now);
        host.Cancel();
        Rest(host);
        Assert.Equal(((200, 150, 1600, 900), false), (_window.Now, host.IsOwn));
        file.Step();
        Assert.Equal((false, 1024), (Todays(9)!.Enabled, Todays(9)!.DisplayWidth));

        // Nobody plays: there is nothing to choose.
        file.Leave();
        host.SelectOwn(true);
        Assert.False(host.IsOwn);
    }

    /// <summary>The member of a group has his own always: at first as it is for all, and in a file of the group's.</summary>
    [Fact]
    public void AMemberOfAGroupHasHisOwn()
    {
        Guid group = Guid.NewGuid(), member = Guid.NewGuid();
        var (host, file) = Open();
        file.BeginMember(group, member);
        Assert.Equal((true, false), (host.IsOwn, host.CanChoose));
        Assert.Equal((200, 150, 1600, 900), _window.Now);
        host.SelectOwn(false);
        Assert.True(host.IsOwn);
        Drag(host, 0, 0, 800, 600);
        Assert.Equal((200, 150, 1600, 900), Of(host.ForFile));
        file.Leave();
        var kept = JsonSerializer.Deserialize<EnbCharacterDisplayPreferences>(File.ReadAllText(SavedGroupStore.DisplayPath(Startup, group, member)))!;
        Assert.Equal((true, 0, 0, 800, 600), (kept.Enabled, kept.X, kept.Y, kept.DisplayWidth, kept.DisplayHeight));

        // One that is there and not in use counts as none.
        Write(SavedGroupStore.DisplayPath(Startup, group, member), new(false, 5, 5, DisplayWidth: 900, DisplayHeight: 700));
        file.BeginMember(group, member);
        Assert.Equal((200, 150, 1600, 900), _window.Now);
        Assert.True(host.IsOwn);
    }

    /// <summary>The next character comes while one is there; full screen and maximized are part of it.</summary>
    [Fact]
    public void AnotherOneComes()
    {
        Write(PathOf(9), new(true, 300, 400, DisplayWidth: 1024, DisplayHeight: 768, FullScreen: true));
        Write(PathOf(10), new(true, 10, 20, DisplayWidth: 1200, DisplayHeight: 800, Maximized: true));
        var (host, file) = Open();
        file.Begin(7, 9);
        Assert.Equal(EnbWindowState.FullScreen, _window.State);
        file.Begin(7, 10);
        Assert.Equal(EnbWindowState.Maximized, _window.State);
        Assert.Equal((200, 150, 1600, 900), Of(host.ForFile));
        Assert.False(host.ForFile.Maximized || host.ForFile.FullScreen);
        file.Leave();
        Rest(host);
        Assert.Equal((EnbWindowState.Normal, (200, 150, 1600, 900)), (_window.State, _window.Now));
        Assert.True(Todays(9)!.FullScreen && Todays(10)!.Maximized);
    }

    /// <summary>The program ends while his own size is in use: startup.json keeps what is for all, his file his last place, and the window is not moved any more, whichever of the two is written first.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheEndWithHisOwnInUse(bool leaves)
    {
        Write(PathOf(9), new(true, 300, 400, DisplayWidth: 1024, DisplayHeight: 768));
        var (host, file) = Open();
        file.Begin(7, 9);
        Rest(host);
        host.Begin(); // with the options open
        host.Apply(new(1600, 900, EnbDisplayMode.Windowed));
        _window.At = (330, 440);
        // As EnbHostClient.End.
        host.Cancel();
        (_window.At, _window.Normal) = ((330, 440), (1024, 768));
        Rest(host);
        (_window.At, _window.Normal) = ((333, 444), (1024, 768));
        host.Capture();
        var first = host.ForFile;
        int moves = _window.Moves;
        if (leaves) file.Leave(); // the session was left before
        else
        {
            file.Finish(TimeSpan.FromSeconds(5));
            Assert.Equal(moves, _window.Moves);
        }

        Assert.Equal(first, host.ForFile);
        Assert.Equal((200, 150, 1600, 900), Of(first));
        Assert.Equal((333, 444, 1024), (Todays(9)!.X, Todays(9)!.Y, Todays(9)!.DisplayWidth));
        Assert.Empty(_log);
    }

    /// <summary>Who never chose a pack, and who has none any more, reads what is really on; and nothing is said of a choice that he did not make.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("Gone")]
    public void APackThatIsNotThere(string? chosen)
    {
        var (host, _) = Open(s_all with { TexturePack = chosen, TextureOverrides = true });
        List<string> did = [];
        string? pack = "";
        var display = new NextDisplay(host, _window, new(() => [(null, "Automatic")], _ => false, _ => null, () => ["", "Better"], () => pack, name => { did.Add("pack " + name); pack = name; }, _ => { }, did.Add), () => "Somebody");
        display.Begin();
        Assert.Contains(display.Textures, display.TexturePacks);
        Assert.Equal("", display.Textures);
        display.Commit();
        display.Step();
        Assert.Empty(did);
        display.Begin();
        display.Textures = "Better";
        Assert.Equal("Better", display.Textures);
        display.Step();
        Assert.Equal("Better", display.Textures);
        display.Commit();
        Assert.Equal(["pack Better", "Texture pack applied: Better."], did);
    }

    /// <summary>What the pages of the graphics choose: the window, the scale, the textures, the card, the better graphics and the limit for the background are on trial until "Ok"; another card and other textures wait for the next turn; "Cancel" gives back all of it.</summary>
    [Fact]
    public void TheChoicesOfThePages()
    {
        var (host, _) = Open(s_all with { TexturePack = "", TextureOverrides = false });
        List<string> did = [];
        string? pack = "", refuses = "broken";
        var display = new NextDisplay(host, _window, new(() => [(null, "Automatic"), ("a", "One"), ("broken", "Two")], key => key == "later", key => { did.Add("card " + key); return key == refuses ? "Not that one." : null; }, () => ["", null, "Better"], () => pack,
            name => { did.Add("pack " + name); pack = name; }, options => did.Add("show " + options.Bloom), did.Add), () => "Somebody");
        display.Begin();
        Assert.Equal(new EnbDisplayChoice(1600, 900, EnbDisplayMode.Windowed), display.Size);
        Assert.Equal((null, 1.0, "", false), (display.UiScale, display.SystemScale, display.Textures, display.IsCardAtRestart));
        Assert.Equal([null, 1, 1.25, 1.5, 1.75], display.UiScales);
        display.Size = new(1024, 768, EnbDisplayMode.Windowed);
        Assert.Equal((1024, 1024), (display.Size.Width, _window.Normal.Width));
        display.UiScale = 2;
        Assert.Equal((null, "UI scale does not fit this window."), (display.UiScale, display.Fault));
        display.UiScale = 1.25;
        Assert.Equal((1.25, null, 1.25), (display.UiScale, display.Fault, _window.UiScale));
        display.Textures = "Better";
        display.Enhanced = new(true, true);
        display.Background = (true, 24);
        display.Card = "broken";
        Assert.Equal(["show True"], did);
        Assert.Equal(("Better", "broken"), (display.Textures, display.Card));
        display.Step();
        display.Step();
        Assert.Equal(["show True", "pack Better", "card broken"], did);
        Assert.Equal((null, "Not that one."), (display.Card, display.Fault));
        display.Card = "a";
        display.Step();
        Assert.Equal(("a", null, "a"), (display.Card, display.Fault, host.Preferences.GraphicsAdapter));
        display.Card = "later";
        Assert.True(display.IsCardAtRestart);
        display.Card = "a";
        display.Step();
        did.Clear();
        display.Cancel();
        Assert.Equal((s_all with { TexturePack = "", TextureOverrides = false }).MusicRaces, host.Preferences.MusicRaces);
        Assert.Equal((null, "", null, null), (host.Preferences.GraphicsAdapter, host.Preferences.TexturePack, host.Preferences.EnhancedGraphics, host.Preferences.UiScale));
        display.Step();
        Assert.Equal(["show " + EnbNext.Rendering.EnbEnhancedGraphicsOptions.Default.Bloom, "pack ", "card "], did);
        display.Cancel(); // the page is closed: nothing more
        display.Step();
        Assert.Equal(3, did.Count);
        Rest(host);
        Assert.Equal((200, 150, 1600, 900), _window.Now);

        did.Clear();
        display.Begin();
        (display.UiScale, display.Textures, display.Background) = (1.5, null, (true, 24));
        display.Step();
        display.Commit();
        display.Cancel();
        Assert.Equal((1.5, null, true, true, 24), (host.ForFile.UiScale, host.ForFile.TexturePack, host.ForFile.TextureOverrides, host.ForFile.BackgroundFpsCap, host.ForFile.BackgroundGameplayFps));
        Assert.Equal(["pack ", "UI scale applied: 150%.", "Texture pack applied: Legacy pack."], did);
        Assert.False(host.OnTrial);
        display.Step();
        _ = display.Size; // asked once after the change
        EnbNext.RetailRender.Tests.EnbAllocations.None(100, () => { display.Step(); _ = display.Size; _ = display.Card; _ = display.Fault; });
    }
}
