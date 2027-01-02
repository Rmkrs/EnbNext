using EnbNext.Host.Sdl;
using EnbNext.Presentation;
using SDL;

namespace EnbNext.App;

internal enum EnbWindowState { Normal, Maximized, Minimized, FullScreen }

/// <summary>What <see cref="EnbHostWindow"/> asks of the window and the screens; <see cref="SdlDisplayWindow"/> is the real one.</summary>
internal interface IEnbDisplayWindow
{
    EnbWindowState State { get; }
    int PixelWidth { get; }
    int PixelHeight { get; }
    /// <summary>The client area in units of the interface.</summary>
    EnbUiSize Size { get; }
    /// <summary>In the units of the screens' bounds.</summary>
    (int X, int Y) Position { get; set; }
    /// <summary>The scale of the interface; null: the screen's.</summary>
    double? UiScale { get; set; }
    /// <summary>Pixels for one unit of the interface: what the player chose, or what the screen says.</summary>
    double Scale { get; }
    void SetTitle(string title);
    void RefreshSize();
    void SetPixelSize(int width, int height);
    void SetFullScreen(bool on);
    void Maximize();
    void Restore();
    /// <summary>With or without the frame of the system.</summary>
    void Frame(bool on);
    /// <summary>How high the title of the frame is, above the client area; in the units of the screens' bounds.</summary>
    int TitleHeight { get; }
    /// <summary>The scale of the interface in a small picture of focus mode, before the player's own; null: it is none.</summary>
    double? ThumbnailScale { set; }
    /// <summary>In the units of the screens' bounds, without the frame.</summary>
    void Place(int x, int y, int width, int height);
    void Raise();
    /// <summary>Pixels for one of these units.</summary>
    double Density { get; }
    /// <summary>The screen that has most of the window.</summary>
    SdlScreen Screen { get; }
    SdlScreen[] Screens { get; }
    SdlScreen Primary { get; }
    IReadOnlyList<EnbDisplayChoice> Choices(EnbDisplayChoice current);
}

/// <summary>SDL's window for it.</summary>
internal sealed unsafe class SdlDisplayWindow(SdlGameWindow window) : IEnbDisplayWindow
{
    public EnbWindowState State => window.Fullscreen ? EnbWindowState.FullScreen : window.Minimized ? EnbWindowState.Minimized : window.Maximized ? EnbWindowState.Maximized : EnbWindowState.Normal;
    public int PixelWidth => window.PixelWidth;
    public int PixelHeight => window.PixelHeight;
    public EnbUiSize Size => window.Size;
    public (int X, int Y) Position { get => window.Position(); set => window.Position(value.X, value.Y); }
    public double? UiScale { get => window.UiScaleOverride; set => window.UiScaleOverride = value; }
    public double Scale => window.Scale;
    public void SetTitle(string title) => window.Title(title);
    public void RefreshSize() => window.RefreshSize();
    public void SetPixelSize(int width, int height) => window.SetPixelSize(width, height);
    public void SetFullScreen(bool on) => window.SetFullscreen(on);
    public void Maximize() => window.Maximize();
    public void Restore() => window.Restore();
    public void Frame(bool on) => window.Bordered(on);
    public int TitleHeight => window.TitleHeight;
    public double? ThumbnailScale { set => window.ThumbnailScale = value; }
    public void Place(int x, int y, int width, int height) => window.Place(x, y, width, height);
    public void Raise() => window.Raise();
    public double Density => window.PixelDensity;
    public SdlScreen Screen => SdlDisplays.Current(window);
    public SdlScreen[] Screens => SdlDisplays.All();
    public SdlScreen Primary => SdlDisplays.Primary();
    public IReadOnlyList<EnbDisplayChoice> Choices(EnbDisplayChoice current) => SdlDisplays.Choices(window, current);
}

/// <summary>The size, the place and the screen of the window for the ported client and in the same file, so a player finds the window where it was with either. Not of retail, which makes its window once, at the start, with the size of its options,
/// and has no other way to change it. <para>What was chosen (a size, borderless full screen) and where the window happens to be are two things: a window that is maximized does not become the chosen size. A choice shown on trial is kept only by
/// <see cref="Commit"/>.</para></summary>
internal sealed class EnbHostWindow(IEnbDisplayWindow window, EnbStartupPreferences preferences, Func<long> milliseconds) : INextFocusWindow
{
    private const int CaptureAfter = 200;
    private sealed record Trial(EnbStartupPreferences Before, EnbWindowState State, EnbStartupPreferences? System, EnbStartupPreferences? Own);
    private Trial? _trial;
    private long? _captureDue;
    private bool _open, _applying, _scaleChanged, _placeAgain;

    /// <summary>The player's choices as they are now, with the place of the window. Whoever keeps them in the file writes them when they differ from what is there, and not while <see cref="OnTrial"/>.</summary>
    internal EnbStartupPreferences Preferences { get; private set; } = preferences;

    /// <summary>For a change of anything else in them.</summary>
    internal void Change(Func<EnbStartupPreferences, EnbStartupPreferences> change) => Preferences = change(Preferences);

    /// <summary>The same for what another client of the player has put into the file; <see cref="Taken"/>: whoever writes the file.</summary>
    internal void Take(Func<EnbStartupPreferences, EnbStartupPreferences> change)
    {
        Taken?.Invoke(change);
        Change(change);
    }

    internal Action<Func<EnbStartupPreferences, EnbStartupPreferences>>? Taken { get; set; }

    internal bool OnTrial => _trial is not null;

    /// <summary>The list of sizes has to be read again: another screen, or another size.</summary>
    internal event Action? ChoicesChanged;

    /// <summary>Before the window is shown: where it was, on a screen that is there now, in the chosen size.</summary>
    internal void Open()
    {
        Preferences = Sensible(Preferences);
        window.UiScale = Preferences.UiScale;
        (int X, int Y)? wanted = null;
        if (Preferences is { X: { } x, Y: { } y })
        {
            var area = (Array.Find(window.Screens, s => s.WorkingArea.Contains(x, y)) ?? window.Primary).WorkingArea;
            wanted = (Math.Clamp(x, area.X, Math.Max(area.X, area.Right - 100)), Below(y, area, area.Bottom - 80));
            window.Position = wanted.Value;
        }
        window.SetPixelSize(Preferences.DisplayWidth, Preferences.DisplayHeight);
        // On a screen of another scale the frame of the window has become another one, and the window has moved by that: each start by some pixels.
        if (wanted is { } was && (was.X, Below(was.Y, ScreenOf(was.X, was.Y).WorkingArea)) is var at && window.Position != at) window.Position = at;
        if (Preferences.FullScreen) window.SetFullScreen(true);
        else if (Preferences.Maximized) window.Maximize();
        window.RefreshSize();
        _open = true;
    }

    // It was opened as the window of a member of a group, who does not play yet.
    private bool _early;

    /// <summary><see cref="Open"/> for a client that logs in as a member of a group: at once where his window belongs, and not first where the window for all does.</summary>
    internal void OpenAs(EnbCharacterDisplayPreferences his)
    {
        if (his.Enabled)
        {
            (_system, _early) = (Preferences, true);
            Preferences = his.ApplyTo(Preferences);
        }
        Open();
    }

    /// <summary>The window is moved, sized or put into another state with it.</summary>
    internal static bool IsChange(SDL_EventType type) => type is SDL_EventType.SDL_EVENT_WINDOW_MOVED or SDL_EventType.SDL_EVENT_WINDOW_RESIZED or SDL_EventType.SDL_EVENT_WINDOW_PIXEL_SIZE_CHANGED or SDL_EventType.SDL_EVENT_WINDOW_MINIMIZED or SDL_EventType.SDL_EVENT_WINDOW_MAXIMIZED
        or SDL_EventType.SDL_EVENT_WINDOW_RESTORED or SDL_EventType.SDL_EVENT_WINDOW_DISPLAY_CHANGED or SDL_EventType.SDL_EVENT_WINDOW_DISPLAY_SCALE_CHANGED or SDL_EventType.SDL_EVENT_WINDOW_ENTER_FULLSCREEN or SDL_EventType.SDL_EVENT_WINDOW_LEAVE_FULLSCREEN;

    /// <summary>One event of SDL about the window.</summary>
    internal void Handle(SDL_EventType type)
    {
        bool sized = type is SDL_EventType.SDL_EVENT_WINDOW_PIXEL_SIZE_CHANGED or SDL_EventType.SDL_EVENT_WINDOW_DISPLAY_SCALE_CHANGED;
        if (sized) window.RefreshSize();
        if (sized || type == SDL_EventType.SDL_EVENT_WINDOW_DISPLAY_CHANGED) ChoicesChanged?.Invoke();
        if (!_open || _applying || InFocusMode) return;
        var state = window.State;
        switch (type)
        {
            case SDL_EventType.SDL_EVENT_WINDOW_DISPLAY_SCALE_CHANGED:
                // On a screen of another scale the chosen size stays as many pixels as it was.
                _scaleChanged |= state == EnbWindowState.Normal;
                CaptureSoon();
                break;
            case SDL_EventType.SDL_EVENT_WINDOW_MAXIMIZED:
                _captureDue = null;
                _placeAgain = false; // when the player drags it out of this it stays where he holds it
                Preferences = Preferences with { Maximized = true };
                break;
            case SDL_EventType.SDL_EVENT_WINDOW_RESTORED:
                if (state == EnbWindowState.Normal) Preferences = Preferences with { Maximized = false };
                CaptureSoon();
                break;
            case SDL_EventType.SDL_EVENT_WINDOW_MOVED or SDL_EventType.SDL_EVENT_WINDOW_PIXEL_SIZE_CHANGED:
                CaptureSoon();
                break;
        }
    }

    private void CaptureSoon()
    {
        if (window.State == EnbWindowState.Normal && !InFocusMode) _captureDue = milliseconds() + CaptureAfter;
    }

    /// <summary>Once a turn: the place that the window has come to rest at.</summary>
    internal void Step()
    {
        if (_captureDue is not { } due || milliseconds() < due) return;
        _captureDue = null;
        if (window.State != EnbWindowState.Normal) return;
        if (!_scaleChanged && !_placeAgain)
        {
            Capture();
            return;
        }
        SizeAgain(_placeAgain);
    }

    // By itself: what is taken along is made at the start of the method, and Step comes with each turn.
    private void SizeAgain(bool place)
    {
        _scaleChanged = _placeAgain = false;
        Applying(() =>
        {
            window.SetPixelSize(Preferences.DisplayWidth, Preferences.DisplayHeight);
            if (place && Preferences is { X: { } x, Y: { } y }) window.Position = (x, Below(y, ScreenOf(x, y).WorkingArea));
        });
        CaptureSoon();
    }

    private SdlScreen ScreenOf(int x, int y) => Array.Find(window.Screens, s => s.WorkingArea.Contains(x, y)) ?? window.Screen;

    // The place is that of the client area: its title lies above it, and without that the player cannot take hold of the window.
    private int Below(int y, SdlScreenRect area, int last = int.MaxValue)
    {
        int first = area.Y + window.TitleHeight;
        return Math.Clamp(y, first, Math.Max(first, last));
    }

    // A place and size of focus mode that were kept as the player's own: the window looked like focus mode, with its title above the screen. It gets an ordinary size in the middle of that screen.
    private EnbStartupPreferences Sensible(EnbStartupPreferences other)
    {
        if (other is not { X: { } x, Y: { } y } || Array.Find(window.Screens, s => s.WorkingArea.Contains(x, y)) is not { } screen || !IsOfFocusMode(x, y, Units(other.DisplayWidth, screen), Units(other.DisplayHeight, screen))) return other;
        var area = screen.WorkingArea;
        var usual = new EnbStartupPreferences();
        int width = Math.Min(usual.DisplayWidth, (int)(area.Width * screen.Density)), height = Math.Min(usual.DisplayHeight, (int)(area.Height * screen.Density));
        x = area.X + (area.Width - Units(width, screen)) / 2;
        y = area.Y + (area.Height - Units(height, screen)) / 2;
        double scale = other.UiScale ?? screen.Scale;
        return other.WithNormalPlacement(x, y, width / scale, height / scale, width, height);
    }

    // One of the places that focus mode gives, on any of the screens. The large one begins at the top of the screen, where a window with a title cannot be.
    private bool IsOfFocusMode(int x, int y, int width, int height)
    {
        const int MostClients = 10;
        var shape = new EnbFocusModePlacement.Area(x, y, width, height);
        foreach (var screen in window.Screens)
        {
            var area = screen.WorkingArea;
            var monitor = new EnbFocusModePlacement.Area(area.X, area.Y, area.Width, area.Height);
            for (int others = 1; others <= MostClients; others++)
            {
                if (shape == EnbFocusModePlacement.Main(monitor, others)) return true;
                for (int i = 0; i < others; i++)
                    if (shape == EnbFocusModePlacement.Thumbnail(monitor, i, others)) return true;
            }
        }

        return false;
    }

    /// <summary>The place and size of a window that is neither maximized nor full screen, also at the end.</summary>
    internal void Capture()
    {
        if (!_open || InFocusMode || window.State != EnbWindowState.Normal || _placeAgain || _scaleChanged) return;
        window.RefreshSize();
        var (x, y) = window.Position;
        if (window.Screen is var screen && IsOfFocusMode(x, y, Units(window.PixelWidth, screen), Units(window.PixelHeight, screen))) return;
        Preferences = Preferences.WithNormalPlacement(x, y, window.Size.Width, window.Size.Height, window.PixelWidth, window.PixelHeight);
    }

    private void Applying(Action change)
    {
        _applying = true;
        try { change(); }
        finally { _applying = false; }
    }

    // ---- one size and place for all characters, or the character's own

    private EnbStartupPreferences? _system;     // what is for all, while the character's own is in use
    private EnbStartupPreferences? _own;        // the character's own, while what is for all is in use; null: he has none
    private EnbStartupPreferences? _both, _forFile;
    private bool _plays, _always;

    /// <summary>The window has the size and place of the character who plays, and not what is for all.</summary>
    internal bool IsOwn => _system is not null;

    /// <summary>A character plays and may have his own; a member of a group always has.</summary>
    internal bool CanChoose => _plays && !_always;

    /// <summary>For startup.json: the choices with the size and place that are for all, whichever are in use. The same object while nothing is another.</summary>
    internal EnbStartupPreferences ForFile
    {
        get
        {
            if (_system is not { } system) return Preferences;
            if (ReferenceEquals(_both, Preferences) && _forFile is { } kept) return kept;
            _both = Preferences;
            return _forFile = Lay(system, Preferences);
        }
    }

    /// <summary>For the file of the character; null: nobody plays, or he never had any of his own.</summary>
    internal EnbCharacterDisplayPreferences? Own => !_plays ? null : IsOwn ? EnbCharacterDisplayPreferences.From(Preferences, true) : _own is { } own ? EnbCharacterDisplayPreferences.From(own, false) : null;

    // The size and place of the one with everything else of the other.
    private static EnbStartupPreferences Lay(EnbStartupPreferences place, EnbStartupPreferences rest) => EnbCharacterDisplayPreferences.From(place, true).ApplyTo(rest);

    /// <summary>A character plays now, with what his file has. A member of a group (<paramref name="always"/>) has his own in any case, at first as it is for all.</summary>
    internal void TakeOwn(EnbCharacterDisplayPreferences? profile, bool always)
    {
        LeaveOwn();
        _captureDue = null;
        Capture();
        if (_early)
        {
            _early = false;
            if (always)
            {
                (_plays, _always) = (true, true); // the window is his already
                return;
            }
            var system = _system!;
            _system = null;
            Use(Lay(system, Preferences));
        }
        (_plays, _always) = (true, always);
        var own = profile?.ApplyTo(Preferences);
        if (own is not null && profile!.Enabled) Change(own);
        else if (always) _system = Preferences;
        else _own = own;
    }

    /// <summary>Nobody plays any more: the window is as it is for all. Whoever keeps the file of the character has read <see cref="Own"/> before.</summary>
    internal void LeaveOwn()
    {
        if (!_plays) return;
        Cancel();
        _captureDue = null;
        Capture();
        if (_system is { } system)
        {
            _system = null;
            Use(Lay(system, Preferences));
        }

        (_own, _plays, _always, _both, _forFile) = (null, false, false, null, null);
    }

    /// <summary>The player chooses whether this character has his own size and place. What he had stays for the next time.</summary>
    internal void SelectOwn(bool own)
    {
        if (!CanChoose || own == IsOwn) return;
        _captureDue = null;
        Capture();
        if (own) Change(_own is { } his ? Lay(his, Preferences) : Preferences);
        else
        {
            var system = _system!;
            (_system, _own) = (null, Preferences);
            Use(Lay(system, Preferences));
        }
    }

    // From what is for all to his own.
    private void Change(EnbStartupPreferences own)
    {
        (_system, _own) = (Preferences, null);
        Use(own);
    }

    // ---- the choices of the options

    private EnbDisplayChoice Desktop()
    {
        var screen = window.Screen;
        return new(screen.PixelWidth, screen.PixelHeight, EnbDisplayMode.BorderlessFullscreen);
    }

    internal EnbDisplayChoice Current()
    {
        var desktop = Desktop();
        return Preferences.SelectedDisplay(desktop.Width, desktop.Height);
    }

    /// <summary>The sizes of the screen that the window is on, without those that have no room for the interface.</summary>
    internal IReadOnlyList<EnbDisplayChoice> Choices()
        => [.. window.Choices(Current()).Where(c => Preferences.UiScale is not { } scale || c.Width / scale >= 640 && c.Height / scale >= 480)];

    /// <summary>A size, or full screen on the screen that the window is on.</summary>
    internal void Apply(EnbDisplayChoice choice)
    {
        var desktop = Desktop();
        if (!Preferences.WouldChangeDisplay(choice, desktop.Width, desktop.Height)) return;
        if (InFocusMode)
        {
            // It is chosen, and the window has it when focus mode ends.
            Preferences = Preferences.WithDisplayChoice(choice);
            _beforeFocus = choice.Mode == EnbDisplayMode.BorderlessFullscreen ? EnbWindowState.FullScreen : EnbWindowState.Normal;
            return;
        }
        _captureDue = null;
        var screen = window.Screen;
        if (choice.Mode == EnbDisplayMode.BorderlessFullscreen)
        {
            if (window.State == EnbWindowState.Normal) Capture();
            Preferences = Preferences.WithDisplayChoice(choice);
            Applying(() =>
            {
                // SDL takes the screen that has the middle of the window.
                var bounds = screen.Bounds;
                window.Position = (bounds.X + (bounds.Width - Units(window.PixelWidth, screen)) / 2, bounds.Y + (bounds.Height - Units(window.PixelHeight, screen)) / 2);
                window.SetFullScreen(true);
            });
            return;
        }
        _placeAgain = false;
        Preferences = Preferences.WithDisplayChoice(choice);
        Applying(() =>
        {
            window.SetFullScreen(false);
            window.Restore();
            window.SetPixelSize(choice.Width, choice.Height);
            var area = screen.WorkingArea;
            window.Position = (area.X + (area.Width - Units(choice.Width, screen)) / 2, Below(area.Y + (area.Height - Units(choice.Height, screen)) / 2, area));
            // The size may have to be set again when the scale has changed: then on the screen that was chosen now.
            var (x, y) = window.Position;
            Preferences = Preferences with { X = x, Y = y };
        });
        _placeAgain = true;
        CaptureSoon();
    }

    private static int Units(int pixels, SdlScreen screen) => (int)Math.Round(pixels / screen.Density);

    /// <summary>Full screen and back to what was before it.</summary>
    internal void ToggleFullScreen()
    {
        if (InFocusMode) return; // the place is focus mode's
        if (window.State != EnbWindowState.FullScreen)
        {
            Apply(Desktop());
            return;
        }
        if (_sizeIsOld)
        {
            Use(Preferences with { FullScreen = false });
            return;
        }
        Preferences = Preferences with { FullScreen = false };
        window.SetFullScreen(false);
        if (Preferences.Maximized) window.Maximize();
        else window.Restore();
        CaptureSoon();
    }

    /// <summary>Pixels for one unit of the interface.</summary>
    public double Scale => window.Scale;
    /// <summary>The same as far as the player chose it; 1 when it is the screen's, or that of a small picture.</summary>
    internal double ChosenScale => !_isThumbnail && Preferences.UiScale is >= 1 and <= 2 and { } scale ? scale : 1;
    private bool _isThumbnail;
    public void SetTitle(string title) => window.SetTitle(title);

    /// <summary>The player sees a title bar: not in full screen, and not at a place of focus mode.</summary>
    internal bool HasTitle => !InFocusMode && window.State != EnbWindowState.FullScreen;

    /// <summary>The scale of the interface, 1 to 2, or null for the screen's. False: the interface has no room in this window then.</summary>
    internal bool SetUiScale(double? scale)
    {
        if (scale is { } value && !(value is >= 1 and <= 2 && window.PixelWidth / value >= 640 && window.PixelHeight / value >= 480)) return false;
        Preferences = Preferences with { UiScale = scale };
        window.UiScale = scale;
        window.RefreshSize();
        return true;
    }

    /// <summary>The options are opened: what is chosen from here is on trial.</summary>
    internal void Begin()
    {
        if (_trial is not null) return;
        _captureDue = null;
        Capture();
        _trial = new(Preferences, window.State, _system, _own);
    }

    internal void Commit() => _trial = null;

    // What can be chosen on the pages that begin a trial, as it was; the rest as it is now.
    private static EnbStartupPreferences Back(EnbStartupPreferences was, EnbStartupPreferences now) => Lay(was, now) with
    {
        TexturePack = was.TexturePack, TextureOverrides = was.TextureOverrides, GraphicsAdapter = was.GraphicsAdapter, EnhancedGraphics = was.EnhancedGraphics,
        FpsCap = was.FpsCap, GameplayFps = was.GameplayFps, BackgroundFpsCap = was.BackgroundFpsCap, BackgroundGameplayFps = was.BackgroundGameplayFps,
    };

    /// <summary>What was on trial is as it was at <see cref="Begin"/>.</summary>
    internal void Cancel()
    {
        if (_trial is not { } trial) return;
        _trial = null;
        (_system, _own) = (trial.System, trial.Own);
        Use(Back(trial.Before, Preferences), trial.State);
    }

    /// <summary>Other choices, with their own place and size: a character that has some of its own, or the way back from it.</summary>
    internal void Use(EnbStartupPreferences other) => Use(other, other.FullScreen ? EnbWindowState.FullScreen : other.Maximized ? EnbWindowState.Maximized : EnbWindowState.Normal);

    private void Use(EnbStartupPreferences other, EnbWindowState state)
    {
        other = Sensible(other);
        if (InFocusMode)
        {
            (Preferences, _beforeFocus) = (other, state);
            window.UiScale = other.UiScale;
            window.RefreshSize();
            return;
        }

        _captureDue = null;
        _scaleChanged = _placeAgain = false;
        bool stands = StandsSo(other, state);
        Preferences = other;
        window.UiScale = other.UiScale;
        if (stands)
        {
            // Out of full screen and back into it, for nothing, the player sees a small picture and a black one.
            _sizeIsOld = state == EnbWindowState.FullScreen;
            window.RefreshSize();
            return;
        }

        _sizeIsOld = false;
        Applying(() =>
        {
            window.SetFullScreen(false);
            window.Restore();
            if (other is { X: { } x, Y: { } y })
            {
                var screen = ScreenOf(x, y);
                var area = screen.WorkingArea;
                int width = Math.Min(area.Width, Math.Max(1, Units(other.DisplayWidth, screen))), height = Math.Min(area.Height, Math.Max(1, Units(other.DisplayHeight, screen) + 40));
                window.Position = (Math.Clamp(x, area.X, Math.Max(area.X, area.Right - width)), Below(y, area, area.Bottom - height));
            }
            window.SetPixelSize(other.DisplayWidth, other.DisplayHeight);
            if (state == EnbWindowState.FullScreen) window.SetFullScreen(true);
            else if (state == EnbWindowState.Maximized) window.Maximize();
            window.RefreshSize();
        });
        // Behind a window that was larger than a screen the size is set once more when it has come to rest. A maximized one is at rest: done later, it would jump out of the player's hand when he drags it.
        _placeAgain = other.X is not null && state != EnbWindowState.Maximized;
        CaptureSoon();
    }

    // The window behind full screen has another size than the one that was chosen.
    private bool _sizeIsOld;

    // Nothing is to be done: full screen on the same screen, or the same place and size.
    private bool StandsSo(EnbStartupPreferences other, EnbWindowState state)
    {
        if (window.State != state) return false;
        if (state == EnbWindowState.Normal) return other is { X: { } x, Y: { } y } && window.Position == (x, y) && Below(y, ScreenOf(x, y).WorkingArea) == y && (window.PixelWidth, window.PixelHeight) == (other.DisplayWidth, other.DisplayHeight);
        if (state != EnbWindowState.FullScreen) return false;
        return other is not { X: { } left, Y: { } top } || Array.Find(window.Screens, s => s.WorkingArea.Contains(left, top)) is not { } screen || screen.Id == window.Screen.Id;
    }

    // ---- focus mode of the player's several clients (NextMultiboxFocus)

    private EnbWindowState? _beforeFocus;

    /// <summary>The window has the place and the size that focus mode gives it: they are none of the player's choices.</summary>
    internal bool InFocusMode => _beforeFocus is not null;

    EnbFocusModePlacement.Area INextFocusWindow.WorkArea => window.Screen.WorkingArea is var area ? new(area.X, area.Y, area.Width, area.Height) : default;

    void INextFocusWindow.Place(EnbFocusModePlacement.Area area, bool isThumbnail)
    {
        if (!InFocusMode)
        {
            Capture();
            _captureDue = null;
            _beforeFocus = window.State == EnbWindowState.Minimized ? EnbWindowState.Normal : window.State;
            Applying(() =>
            {
                window.SetFullScreen(false);
                window.Restore();
                window.Frame(false);
            });
        }

        // A small picture has the whole interface: 640 x 480 units in it.
        _isThumbnail = isThumbnail;
        window.ThumbnailScale = isThumbnail ? Math.Min(1, Math.Min(area.Width * window.Density / 640, area.Height * window.Density / 480)) : null;
        window.RefreshSize();
        window.Place(area.X, area.Y, area.Width, area.Height);
        window.RefreshSize();
    }

    void INextFocusWindow.Restore()
    {
        if (_beforeFocus is not { } state) return;
        _beforeFocus = null;
        _isThumbnail = false;
        window.ThumbnailScale = null;
        Applying(() => window.Frame(true));
        Use(Preferences, state);
    }

    void INextFocusWindow.Raise() => window.Raise();
    internal double Density => window.Density;
}

/// <summary>The file of the choices (startup.json), the same one for both clients.</summary>
internal sealed class EnbStartupPreferencesFile(string path, Action<string> log) : EnbOwnFile<EnbStartupPreferences>(path, static () => new(), log)
{
    internal static string DefaultPath => Environment.GetEnvironmentVariable("ENBNEXT_STARTUP_PREFERENCES")
        ?? EnbNext.Installation.EnbOwnPlaces.Of("startup.json");

    private readonly string _histories = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, "modern-chat");

    // With "Keep chat history" off the kept lines are deleted, and they are there only when it was on: so without the file it is on where there are some.
    protected override EnbStartupPreferences Without()
    {
        var nothing = base.Without();
        try
        {
            return Directory.Exists(_histories) && Directory.EnumerateFiles(_histories, "*.history.jsonl").Any() ? nothing with { QualityOfLife = new(ChatKeepHistory: true) } : nothing;
        }
        catch (Exception fault) when (EnbNext.Installation.EnbDisk.IsOfTheDisk(fault)) { return nothing; }
    }

    protected override EnbStartupPreferences Filled => new() { QualityOfLife = new(), EnhancedGraphics = EnbNext.Rendering.EnbEnhancedGraphicsOptions.Default, DiscordPresence = new() };
}
