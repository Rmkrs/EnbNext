using System.Diagnostics;
using System.Numerics;
using EnbNext.App;
using EnbNext.Host.Sdl;
using EnbNext.Presentation;
using EnbNext.Rendering.OpenGL;
using EnbNext.RetailRender;
using SDL;

namespace EnbNext.Net7.Tests;

/// <summary>In no automatic run: it shows a window, though cloaked, and something of it could be seen on this PC (the taskbar). Only with ENB_CLOAKED_WINDOW_TEST=1, when the one who sits there has agreed.</summary>
public sealed class ByHandTheoryAttribute : TheoryAttribute
{
    public ByHandTheoryAttribute() => Skip = EnbRealDriver.SkipReason ?? (Environment.GetEnvironmentVariable("ENB_CLOAKED_WINDOW_TEST") == "1" ? null : "Only by hand: it shows a cloaked window.");
}

/// <summary>The size, the place and the screen of the window, the card, and how many turns there are, for the ported client.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbHostWindowTests
{
    // The first screen, and one left of it that has another scale (150 %, in pixels as Windows counts).
    private static readonly SdlScreen First = new((SDL_DisplayID)1, new(0, 0, 1920, 1080), new(0, 0, 1920, 1040), 1920, 1080, 1, 1),
        Left = new((SDL_DisplayID)2, new(-2560, 0, 2560, 1440), new(-2560, 0, 2560, 1400), 2560, 1440, 1.5, 1);

    /// <summary>A window as SDL's behaves: a call changes it, and its events come later.</summary>
    private sealed class Window : IEnbDisplayWindow
    {
        public readonly List<string> Did = [];
        public SdlScreen[] There = [First, Left];
        public bool Full, Max, Min;
        public (int X, int Y) At = (100, 100);
        public (int Width, int Height) Normal = (1280, 720);
        public EnbWindowState State => Full ? EnbWindowState.FullScreen : Min ? EnbWindowState.Minimized : Max ? EnbWindowState.Maximized : EnbWindowState.Normal;
        public int PixelWidth => Full ? Screen.PixelWidth : Max ? Screen.WorkingArea.Width : Normal.Width;
        public int PixelHeight => Full ? Screen.PixelHeight : Max ? Screen.WorkingArea.Height : Normal.Height;
        public EnbUiSize Size => new(PixelWidth / (UiScale ?? Screen.Scale), PixelHeight / (UiScale ?? Screen.Scale));
        public (int X, int Y) Position { get => At; set { At = value; Did.Add($"at {value.X} {value.Y}"); } }
        public double? UiScale { get; set; }
        public double Scale => UiScale ?? 1;
        public string Title = "";
        public void SetTitle(string title) => Title = title;
        public void RefreshSize() { }
        public (int X, int Y) Shift;
        public Action? During;
        public void SetPixelSize(int width, int height) { During?.Invoke(); Normal = (width, height); At = (At.X + Shift.X, At.Y + Shift.Y); Did.Add($"size {width} {height}"); }
        public void SetFullScreen(bool on) { if (Full != on) Did.Add(on ? "full" : "not full"); Full = on; }
        public void Maximize() { Max = true; Did.Add("max"); }
        public void Restore() { if (Max) Did.Add("restore"); Max = false; }
        public void Frame(bool on) => Did.Add(on ? "frame" : "no frame");
        public int TitleHeight { get; set; }
        public double? Small;
        public double? ThumbnailScale { set => Small = value; }
        public double Density => 2;
        public void Place(int x, int y, int width, int height) { (At, Normal) = ((x, y), (width, height)); Did.Add($"place {x} {y} {width} {height}"); }
        public void Raise() => Did.Add("raise");
        public SdlScreen Screen => There.FirstOrDefault(s => s.Bounds.Contains(At.X + Normal.Width / 2, At.Y + Normal.Height / 2)) ?? There[0];
        public SdlScreen[] Screens => There;
        public SdlScreen Primary => There[0];
        public IReadOnlyList<EnbDisplayChoice> Choices(EnbDisplayChoice current)
            => [new(Screen.PixelWidth, Screen.PixelHeight, EnbDisplayMode.BorderlessFullscreen), new(1920, 1080, EnbDisplayMode.Windowed), new(1024, 768, EnbDisplayMode.Windowed)];
    }

    private long _now = 1000;
    private readonly Window _window = new();

    private EnbHostWindow Open(EnbStartupPreferences preferences)
    {
        var host = new EnbHostWindow(_window, preferences, () => _now);
        host.Open();
        _window.Did.Clear();
        return host;
    }

    private void Rest(EnbHostWindow host)
    {
        _now += 199;
        host.Step();
        _now++;
        host.Step();
    }

    /// <summary>What focus mode makes of the window is none of the player's choices, and it is as before when that ends.</summary>
    [Theory]
    [InlineData("window")]
    [InlineData("max")]
    [InlineData("full")]
    [InlineData("chosen")]
    public void FocusModeLeavesTheChoicesAlone(string was)
    {
        var host = Open(new EnbStartupPreferences { DisplayWidth = 1280, DisplayHeight = 720, X = 200, Y = 150, Maximized = was == "max", FullScreen = was == "full" });
        host.Capture();
        var before = host.Preferences;
        INextFocusWindow focus = host;
        Assert.Equal(new(0, 0, 1920, 1040), focus.WorkArea);
        focus.Place(new(0, 0, 1920, 900), false);
        Assert.Equal((true, null), (host.InFocusMode, _window.Small));
        focus.Place(new(10, 900, 160, 120), true);
        Assert.Equal((0.5, "no frame, place 0 0 1920 900, place 10 900 160 120"), (_window.Small, string.Join(", ", _window.Did.Where(static d => d.Contains("frame") || d.StartsWith("place")))));
        foreach (var type in new[] { SDL_EventType.SDL_EVENT_WINDOW_MOVED, SDL_EventType.SDL_EVENT_WINDOW_PIXEL_SIZE_CHANGED, SDL_EventType.SDL_EVENT_WINDOW_RESTORED, SDL_EventType.SDL_EVENT_WINDOW_DISPLAY_SCALE_CHANGED }) host.Handle(type);
        Rest(host);
        host.Capture();
        host.ToggleFullScreen();
        Assert.Equal(before, host.Preferences);
        if (was == "chosen") host.Apply(Sized(1024, 768));
        Assert.Equal((10, 900), _window.At);
        _window.Did.Clear();
        focus.Restore();
        focus.Restore();
        Assert.Equal((false, null, "frame"), (host.InFocusMode, _window.Small, _window.Did[0]));
        Assert.Single(_window.Did, "frame");
        Assert.Equal((was == "max", was == "full"), (_window.Max, _window.Full));
        Rest(host);
        Rest(host);
        if (was == "window") Assert.Equal((before, (200, 150), (1280, 720)), (host.Preferences, _window.At, _window.Normal));
        if (was == "chosen") Assert.Equal((1024, 768), _window.Normal);
        if (was is "max" or "full") Assert.Equal(before, host.Preferences);
    }

    // The large place of focus mode, kept for the first screen here.
    private static readonly EnbStartupPreferences s_wrong = new() { X = 0, Y = 0, Width = 1920, Height = 832, DisplayWidth = 1920, DisplayHeight = 832 };

    /// <summary>A maximized window dragged by its title stood in the place of focus mode, its title above the screen. A place of focus mode that was kept is replaced, and what the window has then is kept.</summary>
    [Theory]
    [InlineData("open", true)]
    [InlineData("open", false)]
    [InlineData("his", true)]
    [InlineData("his", false)]
    [InlineData("focus", true)]
    [InlineData("focus", false)]
    public void APlaceOfFocusModeThatWasKeptIsReplaced(string how, bool maximized)
    {
        _window.TitleHeight = 31;
        var wrong = s_wrong with { Maximized = maximized };
        EnbHostWindow host;
        if (how == "his")
        {
            host = Open(new() { X = 200, Y = 150 });
            host.TakeOwn(EnbCharacterDisplayPreferences.From(wrong, true), true);
        }
        else
        {
            host = new EnbHostWindow(_window, wrong, () => _now);
            host.OpenAs(EnbCharacterDisplayPreferences.From(wrong, true));
        }

        if (how == "focus")
        {
            INextFocusWindow focus = host;
            focus.Place(new(0, 0, 1920, 832), false);
            focus.Restore();
        }

        Rest(host);
        Rest(host);
        Assert.Equal((maximized, (1280, 720), (320, 160)), (_window.Max, _window.Normal, _window.At));
        Assert.Equal((maximized, 1280, 720, 320, 160), (host.Preferences.Maximized, host.Preferences.DisplayWidth, host.Preferences.DisplayHeight, host.Preferences.X, host.Preferences.Y));
        // On another screen, and a small picture.
        host.Use(host.Preferences with { Maximized = false, X = -2560, Y = 0, DisplayWidth = 2560, DisplayHeight = 1120 });
        Assert.Equal(((-1920, 340), (1280, 720)), (_window.At, _window.Normal));
        var small = EnbFocusModePlacement.Thumbnail(new(0, 0, 1920, 1040), 1, 2);
        host.Use(host.Preferences with { X = small.X, Y = small.Y, DisplayWidth = small.Width, DisplayHeight = small.Height });
        Assert.Equal(((320, 160), (1280, 720)), (_window.At, _window.Normal));
    }

    /// <summary>Dragged out of maximized: it stays where the player holds it, with the size it had, also behind focus mode and another character; and that is kept.</summary>
    [Theory]
    [InlineData("open")]
    [InlineData("focus")]
    [InlineData("used")]
    public void DraggedOutOfMaximizedItStaysInHisHand(string before)
    {
        _window.TitleHeight = 31;
        var host = Open(new() { X = 200, Y = 150, DisplayWidth = 1280, DisplayHeight = 720, Maximized = true });
        if (before == "focus")
        {
            INextFocusWindow focus = host;
            focus.Place(new(0, 0, 1920, 832), false);
            focus.Restore();
        }
        else if (before == "used") host.Use(host.Preferences with { MusicRaces = 2 });
        Assert.Equal((true, (1280, 720)), (_window.Max, _window.Normal)); // the shape that Windows gives it when it is dragged
        (_window.Max, _window.At) = (false, (500, 300));
        _window.Did.Clear();
        foreach (var type in new[] { SDL_EventType.SDL_EVENT_WINDOW_RESTORED, SDL_EventType.SDL_EVENT_WINDOW_PIXEL_SIZE_CHANGED, SDL_EventType.SDL_EVENT_WINDOW_MOVED }) host.Handle(type);
        Rest(host);
        Rest(host);
        Assert.Empty(_window.Did);
        Assert.Equal((false, 500, 300, 1280), (host.Preferences.Maximized, host.Preferences.X, host.Preferences.Y, host.Preferences.DisplayWidth));
    }

    /// <summary>The place of focus mode is never kept, whoever put the window there; and the title is always on the screen.</summary>
    [Fact]
    public void ANormalWindowHasItsTitleOnTheScreen()
    {
        _window.TitleHeight = 31;
        var host = Open(new() { X = 300, Y = 5, DisplayWidth = 1024, DisplayHeight = 768 });
        Assert.Equal((300, 31), _window.At);
        host.Capture();
        var kept = host.Preferences;
        (_window.At, _window.Normal) = ((0, 0), (1920, 832));
        host.Handle(SDL_EventType.SDL_EVENT_WINDOW_MOVED);
        Rest(host);
        Assert.Equal(kept, host.Preferences);
        INextFocusWindow focus = host;
        focus.Place(new(0, 0, 1920, 832), false);
        focus.Restore();
        Rest(host);
        Rest(host);
        Assert.Equal(((300, 31), (1024, 768)), (_window.At, _window.Normal));
        host.Use(kept with { Y = 0 });
        Rest(host);
        Assert.Equal((300, 31), _window.At);
        host.Apply(Sized(1920, 1080)); // as high as the screen
        Rest(host);
        Assert.Equal((0, 31), _window.At);
    }

    /// <summary>A character with a size and place of his own that are the ones of the window: nothing is seen of it. What differs is done, and out of full screen the window has the size that is his.</summary>
    [Fact]
    public void WhatIsThereAlreadyIsNotMadeAnew()
    {
        var all = new EnbStartupPreferences { DisplayWidth = 1280, DisplayHeight = 720, X = 200, Y = 150, FullScreen = true };
        var host = Open(all);
        host.TakeOwn(EnbCharacterDisplayPreferences.From(all with { DisplayWidth = 1024, DisplayHeight = 768, X = 300 }, true), true);
        Assert.Empty(_window.Did);
        Assert.Equal((true, 1024, 300), (host.Preferences.FullScreen, host.Preferences.DisplayWidth, host.Preferences.X));
        host.ToggleFullScreen();
        Assert.Equal((false, (1024, 768), (300, 150)), (_window.Full, _window.Normal, _window.At));
        _window.Did.Clear();
        host.Use(host.Preferences with { TextureOverrides = false });
        Assert.Empty(_window.Did);
        host.Use(host.Preferences with { X = -2000, FullScreen = true });
        Assert.True(_window.Full && _window.Did.Contains("at -2000 150"));
        _window.Did.Clear();
        host.Use(host.Preferences with { X = 300 }); // full screen, but on the other one
        Assert.True(_window.Full && _window.Did.Contains("not full"));
    }

    /// <summary>A client that is started for a member of a group stands in his place from the beginning, and nothing moves when he comes into the game. What is for all stays that, also when the login becomes another one's.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AMembersWindowOpensInItsPlace(bool member)
    {
        var all = new EnbStartupPreferences { DisplayWidth = 1280, DisplayHeight = 720, X = 200, Y = 150 };
        var his = EnbCharacterDisplayPreferences.From(all with { DisplayWidth = 1600, DisplayHeight = 900, X = -2000 }, true);
        var host = new EnbHostWindow(_window, all, () => _now);
        host.OpenAs(his);
        Assert.Equal(["at -2000 150", "size 1600 900"], _window.Did);
        Assert.Equal((all, true), (host.ForFile, host.IsOwn));
        _window.Did.Clear();
        host.TakeOwn(member ? his : null, member);
        Rest(host);
        Assert.Equal((all.X, all.DisplayWidth), (host.ForFile.X, host.ForFile.DisplayWidth));
        if (member)
        {
            Assert.Empty(_window.Did);
            Assert.Equal((-2000, 1600, true), (host.Own!.X, host.Own.DisplayWidth, host.Own.Enabled));
            host.LeaveOwn();
        }
        Assert.Equal((false, (200, 150), (1280, 720)), (host.IsOwn, _window.At, _window.Normal));
    }

    private static EnbDisplayChoice Sized(int width, int height) => new(width, height, EnbDisplayMode.Windowed);

    [Theory]
    [InlineData(200, 150, "at 200 150")]
    [InlineData(-2000, 150, "at -2000 150")]        // on the screen to the left
    [InlineData(1900, 1030, "at 1820 960")]         // something of it to take hold of
    [InlineData(9000, 9000, "at 1820 960")]         // that screen is gone
    public void ItOpensWhereItWasOnAScreenThatIsThere(int x, int y, string placed)
    {
        var host = new EnbHostWindow(_window, new EnbStartupPreferences { X = x, Y = y, DisplayWidth = 1600, DisplayHeight = 900 }, () => _now);
        host.Open();
        Assert.Equal([placed, "size 1600 900"], _window.Did);
        // The frame of the window is another one there: it is put back.
        _window.Did.Clear();
        _window.Shift = (3, 14);
        host.Open();
        Assert.Equal([placed, "size 1600 900", placed], _window.Did);
    }

    [Fact]
    public void ItOpensFullOrMaximizedAsItWas()
    {
        new EnbHostWindow(_window, new EnbStartupPreferences { Maximized = true, UiScale = 1.25 }, () => _now).Open();
        Assert.Equal(["size 1280 720", "max"], _window.Did);
        Assert.Equal(1.25, _window.UiScale);
        _window.Did.Clear();
        _window.Max = false;
        new EnbHostWindow(_window, new EnbStartupPreferences { Maximized = true, FullScreen = true }, () => _now).Open();
        Assert.Equal(["size 1280 720", "full"], _window.Did);
    }

    [Fact]
    public void APlaceIsKeptWhenItHasComeToRest()
    {
        var host = Open(new());
        for (int i = 0; i < 5; i++)
        {
            _window.At = (100 + i, 200);
            host.Handle(SDL_EventType.SDL_EVENT_WINDOW_MOVED);
            _now += 150;
            host.Step();
            Assert.Null(host.Preferences.X);
        }
        _window.Normal = (1300, 800);
        host.Handle(SDL_EventType.SDL_EVENT_WINDOW_PIXEL_SIZE_CHANGED);
        Rest(host);
        Assert.Equal((104, 200, 1300, 800), (host.Preferences.X, host.Preferences.Y, host.Preferences.DisplayWidth, host.Preferences.DisplayHeight));
        Assert.Empty(_window.Did);
        // Before it is open, nothing is the player's.
        var closed = new EnbHostWindow(_window, new(), () => _now);
        closed.Handle(SDL_EventType.SDL_EVENT_WINDOW_MOVED);
        closed.Handle(SDL_EventType.SDL_EVENT_WINDOW_MAXIMIZED);
        Assert.False(closed.Preferences.Maximized);
        Rest(closed);
        closed.Capture();
        Assert.Null(closed.Preferences.X);
    }

    [Fact]
    public void AMaximizedWindowIsNotTheChosenSize()
    {
        var host = Open(new() { X = 100, Y = 100 });
        host.Handle(SDL_EventType.SDL_EVENT_WINDOW_MOVED); // on the way to it
        _window.Max = true;
        host.Handle(SDL_EventType.SDL_EVENT_WINDOW_MAXIMIZED);
        host.Handle(SDL_EventType.SDL_EVENT_WINDOW_PIXEL_SIZE_CHANGED);
        Rest(host);
        host.Capture();
        Assert.Equal((true, 1280, 720, 100), (host.Preferences.Maximized, host.Preferences.DisplayWidth, host.Preferences.DisplayHeight, host.Preferences.X));
        // Minimized and back: still.
        (_window.Max, _window.Min) = (true, true);
        host.Handle(SDL_EventType.SDL_EVENT_WINDOW_MINIMIZED);
        _window.Min = false;
        host.Handle(SDL_EventType.SDL_EVENT_WINDOW_RESTORED);
        Assert.True(host.Preferences.Maximized);
        _window.Max = false;
        host.Handle(SDL_EventType.SDL_EVENT_WINDOW_RESTORED);
        Assert.False(host.Preferences.Maximized);
        Rest(host);
        Assert.Equal(1280, host.Preferences.DisplayWidth);
    }

    [Fact]
    public void ASizeIsSetInTheMiddleOfItsScreen()
    {
        var host = Open(new() { X = -2000, Y = 100 });
        host.Apply(Sized(1920, 1080));
        Assert.Equal(["size 1920 1080", "at -2240 160"], _window.Did);
        Assert.Equal((-2240, 160, 1920, 1080), (host.Preferences.X, host.Preferences.Y, host.Preferences.DisplayWidth, host.Preferences.DisplayHeight));
        _window.Normal = (1000, 700); // on the way there
        host.Capture();
        Assert.Equal(1920, host.Preferences.DisplayWidth);
        // SDL's own events of it; then once more, for the screen may have another scale than the one it came from.
        _window.Did.Clear();
        _window.Normal = (1280, 720);
        host.Handle(SDL_EventType.SDL_EVENT_WINDOW_DISPLAY_SCALE_CHANGED);
        host.Handle(SDL_EventType.SDL_EVENT_WINDOW_PIXEL_SIZE_CHANGED);
        host.Capture(); // the end of the client, meanwhile
        Assert.Equal(1920, host.Preferences.DisplayWidth);
        Rest(host);
        Assert.Equal(["size 1920 1080", "at -2240 160"], _window.Did);
        Rest(host);
        Assert.Equal((-2240, 1920), (host.Preferences.X, host.Preferences.DisplayWidth));
        _window.Did.Clear();
        host.Apply(Sized(1920, 1080)); // it is that already
        Assert.Empty(_window.Did);
    }

    [Fact]
    public void AnotherScreenOfAnotherScaleKeepsTheChosenPixels()
    {
        var host = Open(new() { X = 100, Y = 100 });
        int changed = 0;
        host.ChoicesChanged += () => changed++;
        _window.At = (-2000, 100);
        _window.Normal = (1920, 1080); // Windows makes it larger
        host.Handle(SDL_EventType.SDL_EVENT_WINDOW_MOVED);
        Assert.Equal(0, changed);
        host.Handle(SDL_EventType.SDL_EVENT_WINDOW_DISPLAY_CHANGED);
        host.Handle(SDL_EventType.SDL_EVENT_WINDOW_DISPLAY_SCALE_CHANGED);
        host.Handle(SDL_EventType.SDL_EVENT_WINDOW_PIXEL_SIZE_CHANGED);
        Assert.Equal(3, changed);
        host.Capture();
        Assert.Equal(1280, host.Preferences.DisplayWidth);
        Rest(host);
        Assert.Equal(["size 1280 720"], _window.Did); // where the player has put it
        Rest(host);
        Assert.Equal((-2000, 1280), (host.Preferences.X, host.Preferences.DisplayWidth));
        Assert.Equal(2560, host.Choices()[0].Width);
    }

    [Fact]
    public void FullScreenIsOnTheScreenOfTheWindowAndGoesBack()
    {
        var host = Open(new() { X = -2000, Y = 100 });
        _window.At = (-1900, 120);
        host.Apply(host.Choices()[0]);
        Assert.Equal(["at -1920 360", "full"], _window.Did);
        Assert.Equal((true, 1280, 720, -1900, 120), (host.Preferences.FullScreen, host.Preferences.DisplayWidth, host.Preferences.DisplayHeight, host.Preferences.X, host.Preferences.Y));
        Assert.Equal(new(2560, 1440, EnbDisplayMode.BorderlessFullscreen), host.Current());
        host.Handle(SDL_EventType.SDL_EVENT_WINDOW_PIXEL_SIZE_CHANGED);
        Rest(host);
        Assert.Equal(1280, host.Preferences.DisplayWidth);
        _window.Did.Clear();
        host.ToggleFullScreen();
        Assert.Equal(["not full"], _window.Did);
        Assert.False(host.Preferences.FullScreen);
        host.ToggleFullScreen();
        Assert.True(_window.Full && host.Preferences.FullScreen);
        // From full screen to a size.
        host.Apply(Sized(1024, 768));
        Assert.Equal((EnbWindowState.Normal, 1024, 768), (_window.State, _window.PixelWidth, _window.PixelHeight));
        Assert.False(host.Preferences.FullScreen);
        // A maximized one comes back maximized.
        _window.Max = true;
        host.Handle(SDL_EventType.SDL_EVENT_WINDOW_MAXIMIZED);
        host.ToggleFullScreen();
        _window.Max = false;
        host.ToggleFullScreen();
        Assert.True(_window.Max && host.Preferences.Maximized);
    }

    [Fact]
    public void WhatIsOnTrialGoesOrStays()
    {
        var host = Open(new() { X = 100, Y = 100, UiScale = 1 });
        host.Begin();
        Assert.True(host.OnTrial);
        host.Apply(Sized(1920, 1080));
        Assert.True(host.SetUiScale(1.5));
        host.Begin(); // once is enough
        host.Cancel();
        Assert.False(host.OnTrial);
        Assert.Equal((1280, 720, 1.0), (_window.PixelWidth, _window.PixelHeight, _window.UiScale!.Value));
        Assert.Equal((100, 100), _window.At);
        Assert.Equal((100, 1280, 1.0), (host.Preferences.X, host.Preferences.DisplayWidth, host.Preferences.UiScale));
        _window.At = (50, 60); // SDL is late with it
        Rest(host);
        Assert.Equal((100, 100), _window.At);

        host.Begin();
        host.Apply(Sized(1024, 768));
        host.Commit();
        host.Cancel();
        Assert.Equal((false, 1024), (host.OnTrial, host.Preferences.DisplayWidth));

        // From full screen, tried a size: back to full screen, and the place behind it is the old one.
        host.Apply(host.Choices()[0]);
        host.Begin();
        host.Apply(Sized(1920, 1080));
        host.Cancel();
        Assert.True(_window.Full && host.Preferences.FullScreen);
        Assert.Equal(1024, host.Preferences.DisplayWidth);
    }

    /// <summary>What the two pages of the graphics have goes back with Cancel; what was changed elsewhere meanwhile, such as the place of a window of the Modern UI, stays.</summary>
    [Fact]
    public void CancelTakesBackWhatItsPagesHave()
    {
        var host = Open(new() { X = 100, Y = 100, TexturePack = "mine", GameplayFps = 200 });
        host.Begin();
        var before = host.Preferences;
        host.Apply(Sized(1024, 768));
        Assert.True(host.SetUiScale(1.25));
        host.Change(p => p with { TexturePack = "", TextureOverrides = false, GraphicsAdapter = "x", EnhancedGraphics = new(true, true), FpsCap = false, GameplayFps = 60, BackgroundFpsCap = true, BackgroundGameplayFps = 30 });
        host.Change(p => p with { ModernInventoryX = .3, FocusNameSize = 30, QualityOfLife = new(LootAll: true), IntroductoryTutorialCompleted = true });
        host.Cancel();
        Assert.Equal(before with { ModernInventoryX = .3, FocusNameSize = 30, QualityOfLife = new(LootAll: true), IntroductoryTutorialCompleted = true }, host.Preferences);
    }

    [Fact]
    public void AScaleNeedsRoomForTheInterface()
    {
        var host = Open(new());
        foreach (double bad in (double[])[0.9, 2.1, double.NaN, double.PositiveInfinity, 1.6]) Assert.False(host.SetUiScale(bad)); // 720 / 1.6 is under 480
        Assert.Equal((null, 1.0), (host.Preferences.UiScale, host.ChosenScale));
        Assert.True(host.SetUiScale(1.5));
        Assert.Equal((1.5, 1.5, 1.5), (host.Preferences.UiScale, _window.UiScale, host.ChosenScale));
        Assert.Equal(3, host.Choices().Count);
        _window.Normal = (1920, 1080);
        Assert.True(host.SetUiScale(2));
        Assert.DoesNotContain(host.Choices(), c => c.Width == 1024);
        Assert.True(host.SetUiScale(null));
        Assert.Equal(3, host.Choices().Count);
    }

    [Fact]
    public void ACharactersOwnPlaceIsTakenAndLeft()
    {
        var host = Open(new() { X = 100, Y = 100 });
        var system = host.Preferences;
        host.Use(system with { X = -2500, Y = 1300, DisplayWidth = 1024, DisplayHeight = 768 });
        Assert.Equal(["at -2500 592", "size 1024 768"], _window.Did); // whole on its screen, with its title
        _window.Did.Clear();
        host.Use(system with { X = 9000, Y = 0, Maximized = true });
        Assert.Equal("at -1280 0", _window.Did[0]); // its own screen is gone: on the one that the window is on
        Assert.True(_window.Max);
        host.Use(system);
        Assert.Equal((EnbWindowState.Normal, 100, 1280), (_window.State, _window.At.X, _window.PixelWidth));
        host.Change(p => p with { GraphicsAdapter = "x" });
        Assert.Equal("x", host.Preferences.GraphicsAdapter);
    }

    [Fact]
    public void WhatHappensInTheMiddleOfAChangeIsNotThePlayers()
    {
        var host = Open(new() { X = 100, Y = 100 });
        _window.During = () => host.Handle(SDL_EventType.SDL_EVENT_WINDOW_RESTORED); // on the way to maximized the window is an ordinary one
        host.Use(host.Preferences with { Maximized = true });
        Assert.True(_window.Max && host.Preferences.Maximized);
    }

    [Fact]
    public void AWindowThatIsMaximizedMeanwhileIsLeftAsItIs()
    {
        var host = Open(new() { X = 100, Y = 100 });
        host.Handle(SDL_EventType.SDL_EVENT_WINDOW_DISPLAY_SCALE_CHANGED);
        _window.Max = true;
        Rest(host);
        Assert.Empty(_window.Did);
        Assert.Equal(1280, host.Preferences.DisplayWidth);
    }

    [Fact]
    public void TheFileIsWrittenWholeAndOnlyWhenSomethingIsAnother()
    {
        string folder = Path.Combine(Path.GetTempPath(), "enb-host-window-" + Guid.NewGuid().ToString("N")), path = Path.Combine(folder, "sub", "startup.json");
        var log = new List<string>();
        try
        {
            var file = new EnbStartupPreferencesFile(path, log.Add);
            var read = file.Read();
            Assert.Equal(new(), read);
            Assert.True(file.Write(read));
            Assert.False(Directory.Exists(folder)); // nothing to say
            Assert.True(file.Write(read with { X = 5, GraphicsAdapter = "card" }));
            var early = new DateTime(2019, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            File.SetLastWriteTimeUtc(path, early);
            Assert.True(file.Write(read with { X = 5, GraphicsAdapter = "card" }));
            Assert.Equal(early, File.GetLastWriteTimeUtc(path)); // the file has that already
            Assert.Equal((5, "card"), (new EnbStartupPreferencesFile(path, log.Add).Read().X, file.Read().GraphicsAdapter));
            var stamp = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            File.SetLastWriteTimeUtc(path, stamp);
            Assert.True(file.Write(read with { X = 5, GraphicsAdapter = "card" }));
            Assert.Equal(stamp, File.GetLastWriteTimeUtc(path));
            using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                Assert.False(file.Write(read with { X = 6 }));
                Assert.StartsWith("startup.json could not be saved: ", Assert.Single(log));
            }
            Assert.True(file.Write(read with { X = 6 }));
            Assert.Equal(6, file.Read().X);
            Assert.Single(Directory.GetFiles(Path.GetDirectoryName(path)!));
            File.WriteAllText(path, "{ \"X\": ");
            Assert.Equal(new(), file.Read());
            Assert.Equal(2, log.Count);
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }

    // ---- the card

    private sealed class CardWindow : IEnbCardWindow
    {
        public readonly List<string> Did = [];
        public (string, string, long)[] There = [("a", "Card A", 1), ("b", "Card B", 2)];
        public Func<long?, bool> Fails = _ => false;
        public bool CanSwitch { get; set; } = true;
        public long? Card { get; set; } = 1;
        public bool Lost { get; set; }
        public (string Key, string Name, long Id)[] Cards() => There;
        public void Switch(long? id)
        {
            Did.Add($"switch {id}");
            if (Fails(id)) throw new InvalidOperationException("no");
            Card = id ?? 1;
        }
        public void Remake(long? id)
        {
            Did.Add($"remake {id}");
            if (Fails(id)) throw new InvalidOperationException("no");
            (Card, Lost) = (id ?? 1, false);
        }
        public EnbGlApi Gl { get; } = new(new(EnbGlProfileType.OpenGLES, 3, 0), EnbOpenGlDX8NoAllocationTests.Resolve);
    }

    private readonly CardWindow _cards = new();
    private readonly List<string> _log = [];
    private string? _over;
    private bool _film;

    private EnbHostCard Card(string? running = null, Action? suspend = null) => new(_cards, running, () => _film, step => { try { step(); } catch (Exception ex) { _log.Add("contained " + ex.Message); } }, _log.Add,
        text => _over = text, () => _now, new EnbHostCardOwner(lost => { _cards.Did.Add(lost ? "suspend lost" : "suspend"); suspend?.Invoke(); }, () => _cards.Did.Add("resume")));

    [Fact]
    public void AnotherCardIsTakenInPlay()
    {
        var card = Card();
        Assert.Equal([(null, "Automatic"), ("a", "Card A"), ("b", "Card B")], card.Choices());
        Assert.Null(card.Choose(null));
        Assert.Null(card.Choose("a")); // the system had picked that one
        Assert.Equal("a", card.Running);
        Assert.Empty(_cards.Did);
        Assert.Null(card.Choose("b"));
        Assert.Equal(["suspend", "switch 2", "resume"], _cards.Did);
        Assert.Equal("b", card.Running);
        _cards.Did.Clear();
        _cards.Fails = id => id == 1;
        Assert.Equal("That graphics card could not be used: no", card.Choose("a"));
        Assert.Equal(["suspend", "switch 1", "resume"], _cards.Did); // they draw on, on the old one
        Assert.Equal("b", card.Running);
        Assert.Equal("That graphics card is not available.", card.Choose("c"));
        _film = true;
        Assert.Equal("The graphics card can be changed when the video has ended.", card.Choose(null));
        _film = false;
        Assert.Null(card.Choose(null));
        Assert.Null(card.Running);
        Assert.Equal(3, _log.Count);
    }

    [Fact]
    public void WhereTheCardIsSettledAtTheStartNothingMoves()
    {
        _cards.CanSwitch = false;
        var card = Card("a");
        Assert.Equal((false, true, true), (card.AtRestart("a"), card.AtRestart("b"), card.AtRestart(null)));
        Assert.Null(card.Choose("b"));
        Assert.Equal("a", card.Running);
        Assert.Empty(_cards.Did);
        _cards.There = [];
        Assert.Empty(card.Choices());
        _cards.CanSwitch = true;
        Assert.False(card.AtRestart("b"));
    }

    [Fact]
    public void ALostDeviceIsMadeAgainOnTheCardThatWasRunning()
    {
        var card = Card(suspend: () => throw new InvalidOperationException("gone"));
        Assert.True(card.Ready());
        Assert.False(card.IsLost);
        Assert.False(card.Explains(new Exception("a fault")));
        _cards.Lost = true;
        Assert.True(card.Explains(new Exception("a fault")));
        Assert.True(card.IsLost);
        // The driver is not back: the card is not in the list, and its id is another one when it is.
        _cards.There = [("b", "Card B", 2)];
        for (int i = 0; i < 10; i++) { Assert.False(card.Ready()); _now += 100; }
        Assert.Equal(["suspend lost"], _cards.Did);
        _cards.There = [("b", "Card B", 2), ("a", "Card A", 7)];
        _now += 200;
        Assert.True(card.Ready());
        Assert.False(card.IsLost);
        Assert.Equal(["suspend lost", "remake 7", "resume"], _cards.Did);
        Assert.Contains("contained gone", _log);
        Assert.Null(card.Running);
        Assert.Null(_over);
    }

    [Fact]
    public void AfterAWhileAnyCardWillDoAndThenItIsOver()
    {
        var card = Card();
        Assert.Null(card.Choose("b"));
        Assert.True(card.Ready());
        _cards.Lost = true;
        _cards.Fails = id => id == 2;
        for (int i = 0; i < 74; i++) { Assert.False(card.Ready()); _now += 200; }
        Assert.Equal("b", card.Running);
        Assert.False(card.Ready());
        _now += 200;
        Assert.True(card.Ready());
        Assert.Null(card.Running); // the choice was b, and it is not b
        _cards.Lost = true;
        _cards.Fails = _ => true;
        for (int i = 0; i < 301; i++) { Assert.False(card.Ready()); _now += 200; }
        Assert.StartsWith("The graphics card was lost and did not come back", _over);
    }

    // ---- the keys and the clipboard

    private static SDL_Event Press(SDL_Scancode place, SDL_Keymod modifiers = 0, bool repeat = false, SDL_EventType type = SDL_EventType.SDL_EVENT_KEY_DOWN)
    {
        SDL_Event e = default;
        e.type = (uint)type;
        e.key.scancode = place;
        e.key.mod = modifiers;
        e.key.repeat = repeat;
        return e;
    }

    [Fact]
    public void NextsOwnKeysAreNotTheClients()
    {
        int full = 0, panel = 0;
        bool bound = false, opens = true;
        var keys = new EnbHostKeys(_ => bound, () => full++, () => { panel++; return opens; });
        Assert.True(keys.Handle(Press(SDL_Scancode.SDL_SCANCODE_F11)));
        Assert.True(keys.Handle(Press(SDL_Scancode.SDL_SCANCODE_F11, repeat: true)));
        Assert.Equal(1, full);
        Assert.False(keys.Handle(Press(SDL_Scancode.SDL_SCANCODE_F11, type: SDL_EventType.SDL_EVENT_KEY_UP)));
        bound = true;
        Assert.False(keys.Handle(Press(SDL_Scancode.SDL_SCANCODE_F11)));
        Assert.Equal(1, full);
        var both = SDL_Keymod.SDL_KMOD_LCTRL | SDL_Keymod.SDL_KMOD_RSHIFT;
        Assert.True(keys.Handle(Press(SDL_Scancode.SDL_SCANCODE_F12, both)));
        opens = false;
        Assert.False(keys.Handle(Press(SDL_Scancode.SDL_SCANCODE_F12, both)));
        Assert.Equal(2, panel);
        foreach (var modifiers in (SDL_Keymod[])[0, SDL_Keymod.SDL_KMOD_LCTRL, SDL_Keymod.SDL_KMOD_LSHIFT]) Assert.False(keys.Handle(Press(SDL_Scancode.SDL_SCANCODE_F12, modifiers)));
        Assert.False(keys.Handle(Press(SDL_Scancode.SDL_SCANCODE_F12, both, repeat: true)));
        Assert.False(keys.Handle(Press(SDL_Scancode.SDL_SCANCODE_A)));
        Assert.Equal((1, 2), (full, panel));
    }

    // Not through the system's clipboard: that is the player's.
    private static unsafe (bool Read, byte[]? Text) Paste(string text)
    {
        byte[]? given = null;
        bool read;
        fixed (byte* p = System.Text.Encoding.UTF8.GetBytes(text + "\0")) read = SdlClipboard.Give(p, bytes => given = bytes.ToArray());
        return (read, given);
    }

    [Fact]
    public void APastedTextHasOnlyWhatABoxTakes()
    {
        Assert.Equal("abc 1!", System.Text.Encoding.ASCII.GetString(Paste("abc 1!").Text!));
        Assert.Equal("\ta\nb\n\n", System.Text.Encoding.ASCII.GetString(Paste("\ta\r\nb\n\r\u007F").Text!)); // what a line end is, the box says
        Assert.Equal([0xE4, 0x80, (byte)'x'], Paste("\u00E4\u20AC\u4E2D\U0001F600x").Text!); // the code page has two of these
        Assert.Equal((false, null), Paste(""));
        Assert.Equal((false, null), Paste("\u4E2D"));
        Assert.Equal(SdlClipboard.Most, Paste(new string('a', 5000)).Text!.Length);
    }

    [Fact]
    public unsafe void AFaultOfTheBoxComesOut()
    {
        byte[] text = [.. "a text to paste\0"u8];
        bool thrown = false;
        fixed (byte* p = text)
            try { SdlClipboard.Give(p, _ => throw new InvalidOperationException()); }
            catch (InvalidOperationException) { thrown = true; }
        Assert.True(thrown);
    }

    // ---- the pace

    [Fact]
    public void TheBackgroundHasItsOwnPaceAndNoOther()
    {
        bool world = false, front = true;
        int limit = 0, most = 360;
        long now = 5_000_000, until = 0;
        var pace = new EnbHostPace(() => world, () => front, () => most, () => limit, () => now, t => { until = t; now = Math.Max(now, t); });
        Assert.Equal(60, pace.PerSecond);
        world = true;
        Assert.Equal(360, pace.PerSecond);
        front = false;
        Assert.Equal(360, pace.PerSecond); // no limit was set: it goes on
        limit = 30;
        Assert.Equal(30, pace.PerSecond);
        limit = 5000;
        Assert.Equal(360, pace.PerSecond);
        limit = -3;
        Assert.Equal(360, pace.PerSecond);
        limit = 20;
        long began = now;
        now += 1000; // the turn itself
        pace.Rest();
        Assert.Equal(began + Stopwatch.Frequency / 20, until);
        // A turn that was longer than its time does not make the next ones shorter.
        now += Stopwatch.Frequency;
        long after = now;
        pace.Rest();
        Assert.Equal(after, now);
        pace.Rest();
        Assert.Equal(after + Stopwatch.Frequency / 20, now);
    }

    /// <summary>360 a second were 333. The rests end late, by up to a millisecond and more, as Windows' do; the number is met all the same, and no turn is shorter than a millisecond, also without the player's limit.</summary>
    [Theory]
    [InlineData(360), InlineData(240), InlineData(144), InlineData(1000)]
    public void TheNumberIsMet(int most)
    {
        var random = new Random(301);
        long now = 5_000_000, millisecond = Stopwatch.Frequency / 1000;
        var pace = new EnbHostPace(() => true, () => true, () => most, () => 0, () => now, t => { if (t > now) now = t + random.NextInt64(most == 1000 ? 1 : millisecond); });
        long began = now, least = long.MaxValue;
        const int Turns = 3000;
        for (int i = 0; i < Turns; i++)
        {
            long before = now;
            now += millisecond / 3; // the turn itself
            pace.Rest();
            least = Math.Min(least, now - before);
        }

        double perSecond = Turns * (double)Stopwatch.Frequency / (now - began);
        Assert.InRange(perSecond, most * .995, most * 1.001);
        Assert.True(least >= millisecond, $"{least} of {millisecond}");
    }

    /// <summary>Retail's clock counts whole milliseconds and is not touched: whatever number comes here, and however late the rests end, no turn is shorter than one of them.</summary>
    [Theory]
    [InlineData(1000), InlineData(100_000), InlineData(int.MaxValue)]
    public void NoTurnIsShorterThanAMillisecond(int most)
    {
        var random = new Random(302);
        long now = 5_000_000, millisecond = Stopwatch.Frequency / 1000;
        var pace = new EnbHostPace(() => true, () => true, () => most, () => 0, () => now, t => { if (t > now) now = t + random.NextInt64(millisecond); });
        Assert.Equal(EnbNext.Client.EnbFrameRatePolicy.Highest, pace.PerSecond);
        for (int i = 0; i < 2000; i++)
        {
            long before = now;
            now += millisecond / 50;
            pace.Rest();
            Assert.True(now - before >= millisecond, $"turn {i}: {now - before} of {millisecond}");
        }
    }

    [Fact]
    public void ThePlayersLimitEndsAtTheHighestRate()
    {
        var at = new EnbStartupPreferences();
        Assert.Equal((true, 360, 360), (at.FpsCap, at.GameplayFps, at.ForegroundFpsLimit));
        Assert.Equal(EnbNext.Client.EnbFrameRatePolicy.Highest, (at with { FpsCap = false }).ForegroundFpsLimit);
        Assert.Equal(EnbNext.Client.EnbFrameRatePolicy.Highest, (at with { GameplayFps = 5000 }).ForegroundFpsLimit);
        Assert.Equal((60, 360, 10), ((at with { GameplayFps = 60 }).ForegroundFpsLimit, (at with { GameplayFps = 0 }).ForegroundFpsLimit, (at with { GameplayFps = 1 }).ForegroundFpsLimit));
        Assert.Equal(EnbNext.Client.EnbFrameRatePolicy.Highest, EnbOptionDisplayWindow.Rates[^1]);
        Assert.Contains(EnbNext.Client.EnbFrameRatePolicy.Highest.ToString(), EnbOptionDisplayWindow.NoLimit);
    }
}

/// <summary>On the graphics card, with a hidden window.</summary>
[Trait("Category", "RealDriver")]
[Collection(EnbRealDriverCollection.Name)]
public sealed unsafe class EnbHostWindowRealDriverTests(EnbRealDriver driver)
{
    // The real window, but whether the device is lost is the test's.
    private sealed class Losing(SdlGameWindow window) : IEnbCardWindow
    {
        private readonly SdlCardWindow _real = new(window);
        public bool IsLost;
        public int Made;
        public bool CanSwitch => _real.CanSwitch;
        public long? Card => _real.Card;
        public bool Lost => IsLost || _real.Lost;
        public (string Key, string Name, long Id)[] Cards() => _real.Cards();
        public void Switch(long? id) { _real.Switch(id); Made++; }
        public void Remake(long? id) { _real.Remake(id); Made++; IsLost = false; }
        public EnbGlApi Gl => _real.Gl;
    }

    [InstalledRealDriverFact]
    public void TheClientDrawsOnAfterALossAndOnEveryCard()
        => driver.OnWindow(window =>
        {
            var savedSleep = EnbDX8Wrapper.HostSleep;
            EnbDX8Wrapper.HostSleep = _ => { };
            long was = window.AdapterLuid!.Value;
            try
            {
                Assert.True(EnbRetailHost.Start(window.Gl, EnbOneRetailHostTests.Box, EnbOneRetailHostTests.ClientExecutable, null, window.PixelWidth, window.PixelHeight), EnbRetailHost.Diagnostic);
                var host = EnbRetailHost.Current!;
                long now = 0;
                var losing = new Losing(window);
                var card = new EnbHostCard(losing, null, () => false, step => step(), _ => { }, text => Assert.Fail(text), () => now);
                card.Watch();
                var mesh = host.Create("BOX.BOX", "box.w3d", out string? diagnostic) ?? throw new InvalidOperationException(diagnostic);
                mesh.SetTransform(new EnbMatrix3D { M12 = 1, M23 = 1, M31 = 1, M34 = -3 });
                var scene = new EnbSimpleSceneClass { Ambient = new Vector3(0.7f, 0.5f, 0.3f) };
                scene.AddRenderObject(mesh);
                uint[]? Turn()
                {
                    if (!card.Ready() || EnbWW3D.RecoverDevice(host.Dx8) != 0) return null;
                    window.Gl.UseProgram(EnbRetailHost.Program);
                    EnbWW3D.BeginRender(true, true, new Vector3(0f, 0f, 1f), null);
                    EnbWW3D.RenderScene(scene, new EnbCameraClass(), false, false, Vector3.Zero);
                    EnbWW3D.EndRender(true);
                    var pixels = new uint[window.PixelWidth * window.PixelHeight];
                    fixed (uint* p = pixels) window.Gl.ReadPixels(0, 0, window.PixelWidth, window.PixelHeight, 0x1908, 0x1401, (byte*)p);
                    Assert.Equal(0, window.Gl.GetError());
                    return pixels;
                }
                var first = Turn()!;
                Assert.True(first.Distinct().Count() > 1);
                losing.IsLost = true;
                EnbWW3D.EndRender(true);
                Assert.True(host.Dx8.DeviceLost);
                var next = Turn();
                Assert.Equal(1, losing.Made);
                Assert.Equal(first, next);
                foreach (var (key, name) in card.Choices())
                {
                    Assert.Null(card.Choose(key));
                    Assert.Equal(key, card.Running);
                    var picture = Turn()!;
                    // Another maker's card may round a colour the other way, or an edge.
                    int off = 0;
                    for (int i = 0; i < first.Length; i++) if (!Picture.Near(first[i], picture[i], 2)) off++;
                    Assert.True(off < first.Length / 200, $"{name}: {off} pixels differ");
                }
                Assert.Same(host, EnbRetailHost.Current);
                scene.RemoveRenderObject(mesh);
            }
            finally
            {
                EnbRetailHost.Stop();
                if (window.AdapterLuid != was) window.SwitchAdapter(was);
                EnbDX8Wrapper.HostSleep = savedSleep;
            }
        });

    /// <summary>The first picture of a window whose size has changed since it was made fills it: the picture of the start stood in the corner, cut off.</summary>
    [RealDriverFact]
    public void TheFirstPictureFillsTheWindow()
        => driver.OnWindow(window =>
        {
            var real = new SdlDisplayWindow(window);
            var (place, width, height) = (real.Position, real.PixelWidth, real.PixelHeight);
            using var surface = new SdlHostSurface(window, hidden: true);
            try
            {
                new EnbHostWindow(real, new EnbStartupPreferences { DisplayWidth = width + 300, DisplayHeight = height + 200 }, () => 0).Open();
                surface.Open(false);
                var gl = window.Gl;
                gl.BindFramebuffer(0x8d40, 0);
                gl.Viewport(0, 0, real.PixelWidth, real.PixelHeight);
                gl.ClearColor(1f, 0f, 0f, 1f);
                gl.Clear(0x4000);
                using var picture = surface.Read();
                Assert.Equal((width + 300, height + 200), (picture.Width, picture.Height));
                foreach (var (x, y) in new[] { (0, 0), (width + 299, 0), (0, height + 199), (width + 299, height + 199) }) Assert.Equal((255, 0), (picture.GetPixel(x, y).Red, picture.GetPixel(x, y).Blue));
            }
            finally
            {
                real.UiScale = null;
                real.RefreshSize();
                real.SetPixelSize(width, height);
                real.Position = place;
                while (window.Poll(out _)) { }
                real.RefreshSize();
                window.Swap();
            }
        });

    /// <summary>The picture of the start stood small in the corner of a black window, for the window became full screen or maximized only when it was shown, behind that picture; and the window of a second client came in front of the first one. From its first moment the
    /// window has its whole size and its place, nobody sees it (it stays unseen in this test), and neither the front nor the keys go to it.</summary>
    [ByHandTheory]
    [InlineData("window")]
    [InlineData("max")]
    [InlineData("full")]
    public void AWindowIsWholeBeforeItIsSeen(string state)
        => driver.OnWindow(window =>
        {
            var real = new SdlDisplayWindow(window);
            var (place, width, height, front) = (real.Position, real.PixelWidth, real.PixelHeight, GetForegroundWindow());
            using var surface = new SdlHostSurface(window) { Waits = true };
            try
            {
                var area = real.Primary.WorkingArea;
                var host = new EnbHostWindow(real, new EnbStartupPreferences { X = area.X + 40, Y = area.Y + 50, DisplayWidth = 1024, DisplayHeight = 768, Maximized = state == "max", FullScreen = state == "full" }, () => 0);
                host.Open();
                surface.Open(true);
                int cloaked;
                Assert.Equal(0, DwmGetWindowAttribute(window.NativeHandle, 14, &cloaked, 4));
                Assert.True(cloaked != 0 && IsWindowVisible(window.NativeHandle) != 0);
                Assert.Equal(state switch { "max" => EnbWindowState.Maximized, "full" => EnbWindowState.FullScreen, _ => EnbWindowState.Normal }, real.State);
                if (state == "window") Assert.Equal((area.X + 40, area.Y + 50, 1024, 768), (real.Position.X, real.Position.Y, real.PixelWidth, real.PixelHeight));
                else if (state == "full") Assert.Equal((real.Primary.PixelWidth, real.Primary.PixelHeight), (real.PixelWidth, real.PixelHeight));
                else Assert.True(real.PixelWidth > 1024 && real.PixelHeight > 768);
                surface.Present();
                Assert.Equal(0, DwmGetWindowAttribute(window.NativeHandle, 14, &cloaked, 4));
                Assert.True(cloaked != 0);
                // The player may have gone to another window meanwhile, but never to this one.
                Assert.NotEqual(window.NativeHandle, GetForegroundWindow());
                if (front != 0 && front == GetForegroundWindow()) Assert.True(IsBehind(window.NativeHandle, front));
            }
            finally
            {
                // First it goes, and only then it could be seen again.
                window.Hide();
                window.Cloak(false);
                window.SetFullscreen(false);
                window.Restore();
                real.Position = place;
                real.UiScale = null;
                real.RefreshSize();
                real.SetPixelSize(width, height);
                while (window.Poll(out _)) { }
                real.RefreshSize();
                window.Swap();
            }
            Assert.Equal((width, height), (real.PixelWidth, real.PixelHeight));
        });

    private static bool IsBehind(nint window, nint front)
    {
        for (nint next = GetWindow(front, 2); next != 0; next = GetWindow(next, 2)) if (next == window) return true;
        return false;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern nint GetWindow(nint window, uint which);
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern int IsWindowVisible(nint window);
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(nint window, int attribute, void* value, int size);

    [RealDriverFact]
    public void AHiddenWindowHasItsSizeAndPlaceOnEveryScreen()
        => driver.OnWindow(window =>
        {
            var real = new SdlDisplayWindow(window);
            var (place, width, height) = (real.Position, real.PixelWidth, real.PixelHeight);
            try
            {
                Assert.Equal(EnbWindowState.Normal, real.State);
                foreach (var screen in real.Screens)
                {
                    var area = screen.WorkingArea;
                    var host = new EnbHostWindow(real, new EnbStartupPreferences { X = area.X + 40, Y = area.Y + 50, DisplayWidth = 1024, DisplayHeight = 768 }, () => 0);
                    host.Open();
                    while (window.Poll(out var e)) host.Handle((SDL_EventType)e.type);
                    Assert.Equal((area.X + 40, area.Y + 50), real.Position);
                    Assert.Equal(screen.Id, real.Screen.Id);
                    Assert.InRange(real.TitleHeight, 20, 120);
                    host.Use(host.Preferences with { X = area.X + 40, Y = area.Y });
                    while (window.Poll(out var e)) host.Handle((SDL_EventType)e.type);
                    Assert.Equal((area.X + 40, area.Y + real.TitleHeight), real.Position);
                    Assert.Equal((screen.PixelWidth, screen.PixelHeight, EnbDisplayMode.BorderlessFullscreen), (host.Choices().Max(c => c.Width), host.Choices().Max(c => c.Height), host.Choices()[0].Mode));
                    host.Apply(new(1100, 800, EnbDisplayMode.Windowed));
                    while (window.Poll(out var e)) host.Handle((SDL_EventType)e.type);
                    Assert.Equal((1100, 800), (real.PixelWidth, real.PixelHeight));
                    Assert.Equal(screen.Id, real.Screen.Id);
                }
            }
            finally
            {
                real.Position = place;
                real.UiScale = null;
                real.RefreshSize(); // the least size goes by the scale of the screen
                real.SetPixelSize(width, height);
                while (window.Poll(out _)) { }
                real.RefreshSize();
                window.Swap(); // the surface of the next test has the size of its window
            }
            Assert.Equal((width, height), (real.PixelWidth, real.PixelHeight));
        });
}
