using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Where the places and sizes of Next's own windows are kept: Next's preferences, by the names they have there ("Inventory": ModernInventoryX and so on). A place is a part of the screen (0 to 1), a size is in the units of the window.</summary>
internal interface IEnbOwnPlaces
{
    EnbUiPoint? PlaceOf(string window);
    EnbUiPoint? SizeOf(string window);
    void Moved(string window, EnbUiPoint at);
    void Resized(string window, EnbUiPoint size);
}

/// <summary>Not in the original client: what the windows of the Modern UI on the ported client have in common. The order they lie in, who has the mouse and the keys, their size of the screen, their places.</summary>
internal sealed class EnbOwnDesk : IDisposable
{
    private const int Keys = 0x103;

    // From the one behind to the one in front, open or not.
    private readonly List<EnbOwnWindow> _order = [];
    // Who took the press of a key or button: its release goes there too, and never to somebody who did not hear the press, also when that window is closed by then.
    private readonly EnbOwnWindow?[] _pressed = new EnbOwnWindow?[Keys];
    private double _scale = 1;
    private EnbUiSize _size;
    private int _width, _height, _layout;

    public readonly EnbOwnSurface Surface;
    public readonly EnbOwnFrames Frames = new();
    public readonly EnbOwnModels Models = new();
    public readonly EnbOwnRings Rings = new();
    internal readonly EnbOwnStops Stops;
    public readonly EnbDX8Wrapper Dx8;

    /// <summary>The font; the host gives it. Without one nothing is written.</summary>
    public IEnbModernTextRenderer? Font => EnbModernText.Renderer;

    public IEnbOwnPlaces? Places;

    /// <summary>How solid the backgrounds of the windows are.</summary>
    public readonly EnbOwnGrounds Grounds = new();

    /// <summary>The window whose settings the menu shows.</summary>
    internal EnbOwnWindow? SettingsOf;
    public EnbUiLayoutProfiles? Layout;

    /// <summary>A sound of the interface, by its file.</summary>
    public Action<string>? Sound;

    /// <summary>The milliseconds of the client.</summary>
    public Func<uint> Clock = EnbTimerOrigin.GetMilliseconds;

    /// <summary>The menu at the mouse; one for all windows.</summary>
    public readonly EnbOwnMenu Menu;
    internal readonly EnbOwnTooltip Tooltip;

    /// <summary>What an item, a skill or an ability is, for the tooltip.</summary>
    public readonly EnbOwnCards Cards;

    /// <summary>What an item is, in a window of its own after a right click.</summary>
    public readonly EnbOwnDetails Details;

    /// <summary>The item that goes with the mouse.</summary>
    internal readonly EnbOwnItemDrag Dragged;

    /// <summary>The shortcut that goes with the mouse, and what a skill in the action bar can do.</summary>
    internal readonly EnbOwnShortcutDrag DraggedShortcut;
    internal readonly EnbOwnAbilities Abilities;

    /// <summary>The windows that open and close with one of the client's (<see cref="EnbOwnPage.Follow"/>).</summary>
    public readonly List<EnbOwnPage> Followers = [];

    // All that open and close with one of the client's, open or not.
    private readonly List<EnbOwnWindow> _following = [];
    private readonly Func<nuint, bool> _coming;

    /// <summary>This one is asked in each frame from now on whether the client's window is open, or not any more.</summary>
    internal void Following(EnbOwnWindow window, bool on)
    {
        if (!on) _following.Remove(window);
        else if (!_following.Contains(window)) _following.Add(window);
    }

    // Not open yet, but it will stand for that one with the next frame. One that fails here is found by its own drawing.
    private bool IsComing(nuint window)
    {
        for (int i = 0; i < _following.Count; i++)
        {
            var one = _following[i];
            if (one.IsOpen || EnbOwnInterface.IsShut(one)) continue;
            try { if (one.Replaces(window)) return true; }
            catch (Exception) { }
        }
        return false;
    }

    /// <summary>Where the row of small buttons stands; the hold opens right over it.</summary>
    public Func<EnbUiRect?>? ButtonsAt;

    /// <summary>Where the first place of the action bar is on the screen; an ability that is dragged there is as large.</summary>
    public Func<EnbUiRect?>? ShortcutsAt;

    /// <summary>Edit mode is open: what always stands on the screen shows made-up content, so that the player sees how large it can be.</summary>
    internal bool IsEdited => Layout?.Editing == true;

    /// <summary>The same for one part, which he has switched on there.</summary>
    internal bool Samples(EnbUiGroup part) => part != EnbUiGroup.None && Layout?.Preview(part) == true;

    /// <summary>Tooltips stand here instead of at the mouse (Next's option).</summary>
    public EnbUiRect? TooltipArea;

    /// <summary>The window that had the mouse on one of its places last; its own <see cref="EnbOwnWindow.Hover"/> says whether it still has.</summary>
    internal EnbOwnWindow? Hovered;

    public EnbOwnDesk(EnbDX8Wrapper dx8)
    {
        Dx8 = dx8;
        Surface = new(dx8);
        _coming = IsComing;
        EnbOwnInterface.Coming = _coming;
        Stops = new(Models);
        Menu = new(this);
        Tooltip = new(this);
        Dragged = new(this);
        DraggedShortcut = new(this);
        Abilities = new(this);
        Cards = new(this);
        Details = new(this);
        Grounds.Renewed += () =>
        {
            for (int i = 0; i < _order.Count; i++) _order[i].Dirty();
        };
        Look();
    }

    public void Dispose()
    {
        Menu.Close(); // a slider that is held there is kept
        // The keys outlive this desk.
        Type(null);
        RepeatKeys(false);
        for (int i = _order.Count - 1; i >= 0; i--)
        {
            EnbOwnInterface.Close(_order[i]);
            _order[i].LetGo();
        }
        EnbOwnInterface.Close(Tooltip);
        if (EnbOwnInterface.Coming == _coming) EnbOwnInterface.Coming = null;
        _following.Clear();
        _order.Clear();
        Dragged.End();
        DraggedShortcut.End();
        Frames.Release();
        Models.Release();
        Rings.Release();
        Cards.Pictures.Begin();
        Surface.Dispose();
    }

    /// <summary>Once in each frame, before the windows are drawn, open or not.</summary>
    public void Step()
    {
        if (Typing is { } box && !EnbOwnInterface.IsOpen(box.Owner)) Type(null); // a fault shut it
        if (_toRaise is { } raised)
        {
            _toRaise = null;
            if (raised.IsOpen) Raise(raised);
        }
        Dragged.Look();
        DraggedShortcut.Look();
        for (int i = 0; i < Followers.Count; i++) Followers[i].Follow();
        Details.Adopt();
        Details.Follow();
    }

    /// <summary>Pixels for one unit of the interface, which the player chooses.</summary>
    public double Scale
    {
        get => _scale;
        set
        {
            if (_scale == value) return;
            _scale = value;
            _width = 0;
            Look();
        }
    }

    /// <summary>The screen in units of the interface.</summary>
    public EnbUiSize Size => _size;

    /// <summary>How much larger than by itself the player wants Next's own: 1 to 2.</summary>
    public double Factor
    {
        get => IsAtFirst ? 1 : _factor;
        set
        {
            if (_factor == value) return;
            _factor = value;
            Version++;
        }
    }

    private double _factor = 1;

    /// <summary>A window is laid out as it is without <see cref="Factor"/> and with nothing else on the screen, to see where its parts stand then.</summary>
    internal bool IsAtFirst;

    /// <summary>Where others stand that a part must not cover at its first place: the frames of the player and his target with all that can lie under them, the small buttons, the chat, and the lower edge of the clock and the stopwatch. Null, or 0: it is not there, or the player has put it elsewhere.</summary>
    internal readonly record struct Others(EnbUiRect? Player, EnbUiRect? Target, EnbUiRect? Buttons, EnbUiRect? Chat, double ClockBottom);

    internal Func<Others>? OthersAt;
    internal Others OthersNow => IsAtFirst || OthersAt is null ? default : OthersAt();

    /// <summary>The player has put this part elsewhere, in Edit mode.</summary>
    internal bool IsPut(EnbUiGroup part) => Layout?.IsPut(part) == true;

    /// <summary>How large it has made that part there, whether or not the screen has the room for it.</summary>
    internal double PutScale(EnbUiGroup part) => Layout?.ScaleOf(part) ?? 1;

    /// <summary>So high the damage meter can be at its first place; 0: it is not there, or elsewhere.</summary>
    internal double MeterRoom;

    /// <summary>What a unit of a window is worth: one of 1080 lines, and no less than three quarters, times <see cref="Factor"/>.</summary>
    public double Unit => IsAtFirst ? UnitOf(_size, _factor) / _factor : UnitOf(_size, _factor);

    /// <summary>What a unit of the parts that always stand on the screen is worth: one of 760 lines, and no less than one, times <see cref="Factor"/> as far as they have room beside each other.</summary>
    public double Zoom => IsAtFirst ? Math.Max(1, _size.Height * _factor / 760) / _factor : ZoomOf(_size, _factor, Layout);

    // The size of the screen is divided by what the player chose already; times that it has the lines it has without his choice.
    internal static double UnitOf(EnbUiSize screen, double factor) => Math.Max(.75, screen.Height * factor / 1080);
    internal static double ZoomOf(EnbUiSize screen, double factor, EnbUiLayoutProfiles? layout)
    {
        double zoom = Math.Max(1, screen.Height * factor / 760);
        if (factor == 1) return zoom;
        var least = EnbOwnHud.LeastRoom(layout);
        return Math.Max(zoom / factor, Math.Min(zoom, Math.Min(screen.Width / least.Width, screen.Height / least.Height)));
    }

    /// <summary>Counts the changes of the size, the scale and the player's layout.</summary>
    public int Version { get; private set; }

    /// <summary>The size of the screen may have changed.</summary>
    internal void Look()
    {
        int layout = Layout?.Revision ?? 0;
        if (_width == Dx8.DisplayWidth && _height == Dx8.DisplayHeight && _layout == layout) return;
        (_width, _height, _layout) = (Dx8.DisplayWidth, Dx8.DisplayHeight, layout);
        _size = new(_width / _scale, _height / _scale);
        Version++;
    }

    public double Snap(double value) => Math.Round(value * _scale) / _scale;

    /// <summary>The mouse in units of the interface.</summary>
    internal EnbUiPoint Pointer
    {
        get
        {
            EnbInputHandlers.Mouse!.GetPosition(out float x, out float y);
            return new(x * _size.Width, y * _size.Height);
        }
    }

    // ---- which of them

    /// <summary>In front of the others of its layer. False: it is closed until the next sector, for it failed too often.</summary>
    internal bool Raise(EnbOwnWindow window)
    {
        int at = _order.Count;
        while (at > 0 && _order[at - 1].Layer > window.Layer) at--;
        if (at > 0 && _order[at - 1] == window && EnbOwnInterface.IsOpen(window)) return true;
        if (!EnbOwnInterface.Open(window)) return false;
        int was = _order.IndexOf(window);
        if (was >= 0)
        {
            _order.RemoveAt(was);
            at--;
        }
        _order.Insert(at, window);
        // It was opened over all; those that lie over it come over it again, and the tooltip over everything.
        for (int i = at + 1; i < _order.Count; i++)
            if (EnbOwnInterface.IsOpen(_order[i])) EnbOwnInterface.Open(_order[i]);
        EnbOwnInterface.Open(Tooltip);
        return true;
    }

    private EnbOwnWindow? _toRaise;
    private readonly List<EnbUiRect> _found = [];

    /// <summary>A page of the browser is drawn over everything and takes the mouse before anybody. So its window says in each frame what lies over it there; true: that is not what it said before (<paramref name="over"/>). When the page was pressed its window comes to the front, with the next frame.</summary>
    internal bool LooksOver(EnbOwnWindow window, EnbUiRect page, bool pressed, List<EnbUiRect> over)
    {
        if (pressed) _toRaise = window;
        _found.Clear();
        for (int i = _order.IndexOf(window) + 1; i > 0 && i < _order.Count; i++)
            if (EnbOwnInterface.IsOpen(_order[i])) Found(_order[i].LiesAt);
        if (Tooltip.Shown is { } tooltip) Found(tooltip.Bounds);
        bool same = _found.Count == over.Count;
        for (int i = 0; same && i < over.Count; i++) same = _found[i] == over[i];
        if (same) return false;
        over.Clear();
        over.AddRange(_found);
        return true;

        void Found(EnbUiRect one)
        {
            if (one.Width > 0 && one.Height > 0 && one.X < page.Right && page.X < one.Right && one.Y < page.Bottom && page.Y < one.Bottom) _found.Add(one);
        }
    }

    /// <summary>The same for one of the client's pages by its number, which gets its place too.</summary>
    internal void ShowPage(EnbOwnWindow window, int number, EnbUiRect page, List<EnbUiRect> over)
    {
        if (IEnbBrowserLinks.Instance is not { } links) return;
        links.Put(number, (int)Math.Round(page.X * _scale), (int)Math.Round(page.Y * _scale), (int)Math.Round(page.Width * _scale), (int)Math.Round(page.Height * _scale));
        if (LooksOver(window, page, links.TakePressed(number), over)) links.Cover(number, [.. over.Select(r => new EnbUiRect(r.X * _scale, r.Y * _scale, r.Width * _scale, r.Height * _scale))]);
    }

    /// <summary>The open one of that name.</summary>
    internal EnbOwnWindow? WindowOf(string name) => _order.Find(w => w.Name == name);

    internal void Forget(EnbOwnWindow window)
    {
        EnbOwnInterface.Close(window);
        _order.Remove(window);
        if (Holder == window) Holder = null;
    }

    /// <summary>The one in front that is open at this place.</summary>
    internal EnbOwnWindow? WindowAt(EnbUiPoint point)
    {
        for (int i = _order.Count - 1; i >= 0; i--)
            if (EnbOwnInterface.IsOpen(_order[i]) && _order[i].Contains(point) && (_order[i].Layer != EnbOwnWindow.OnTheScreen || !EnbOwnInterface.IsCovered((float)(point.X / _size.Width), (float)(point.Y / _size.Height)))) return _order[i];
        return null;
    }

    /// <summary>The client's window behind one of these that asks how many of a pile are moved (1), or whether something is thrown away (2); null: none.</summary>
    internal EnbInventoryWindow? InTransaction(int state)
    {
        for (int i = 0; i < _order.Count; i++) if (_order[i] is EnbOwnItemWindow items && items.InTransaction(state) is { } window) return window;
        return null;
    }

    /// <summary>The window a button of the mouse was pressed on, as long as it is held: it has the mouse wherever that goes.</summary>
    internal EnbOwnWindow? Holder;

    /// <summary>The line somebody types in; it has the keys.</summary>
    internal EnbOwnTextBox? Typing { get; private set; }

    /// <summary>One of the windows that open and close is open, not only what always stands there, or will be when it is asked the next time (while nothing is drawn nobody asks it): one of the maps, or one of the others.</summary>
    internal bool HasPage(bool maps)
    {
        for (int i = 0; i < _following.Count; i++)
            if (_following[i] is EnbOwnPage page && page is EnbOwnMap == maps && (page.IsOpen || page.IsDue)) return true;
        return false;
    }

    internal void Type(EnbOwnTextBox? box)
    {
        if (Typing == box) return;
        if (Typing is { } before)
        {
            Typing = null;
            before.Editor.IsFocused = false;
            before.Owner.Dirty();
        }
        RepeatKeys(box is not null);
        if (box is null) return;
        Typing = box;
        box.Editor.IsFocused = true;
        box.Owner.Dirty();
    }

    private bool _repeats;

    /// <summary>A key that is held comes again and again as long as somebody types, as in the client's own lines (006AA720).</summary>
    internal void RepeatKeys(bool on)
    {
        if (_repeats == on || EnbInputHandlers.Keyboard is null) return;
        _repeats = on;
        EnbInputHandlers.SetKeyRepeat(on);
    }

    /// <summary>The player types in the line of the client's chat.</summary>
    internal Func<bool>? TheirLine;

    /// <summary>A key, a button or the wheel, from the window that was asked.</summary>
    internal bool Take(EnbOwnWindow window, in EnbInputEvent e)
    {
        if (e.Key >= Keys) return false;
        if ((e.Flags & 0x1000) != 0)
        {
            if (_pressed[e.Key] is not { } owner) return false;
            _pressed[e.Key] = null;
            if (e.Key is 1 or 2 or 4)
            {
                if (_pressed[1] != owner && _pressed[2] != owner && _pressed[4] != owner) Holder = null;
                owner.Released(e.Key, PointOf(e));
            }
            else owner.KeyUp(in e);
            return true;
        }
        bool taken;
        switch (e.Key)
        {
            case 1 or 2 or 4:
                var point = PointOf(e);
                if (Holder is null && PressedBeside(point) is { } menu)
                {
                    _pressed[e.Key] = menu;
                    return true;
                }
                // With one button held on a window the other ones go there too.
                var under = Holder ?? WindowAt(point);
                if (under is null)
                {
                    Type(null);
                    return false;
                }
                if (Holder is null && Typing is { } line && (line.Owner != under || !line.Bounds.Contains(point))) Type(null);
                Holder = under;
                _pressed[e.Key] = under;
                under.Pressed(e.Key, point, e.Flags);
                return true;
            case 0x101 or 0x102:
                if (WindowAt(PointOf(e)) is not { } wheeled) return false;
                wheeled.Wheeled(e.Key == 0x101 ? 1 : -1, PointOf(e));
                return true;
            default:
                if (Typing is { } box)
                {
                    if (!EnbOwnInterface.IsOpen(box.Owner)) Type(null);
                    else
                    {
                        box.Key(in e);
                        _pressed[e.Key] = box.Owner;
                        return true;
                    }
                }
                // Who types in the line of the client's chat leaves that first.
                taken = !(e.Key == 0x1B && TheirLine?.Invoke() == true) && window.Key(in e);
                break;
        }
        if (taken) _pressed[e.Key] = window;
        return taken;
    }

    // Every menu that is open and not under the mouse closes. The one that was opened by what is pressed now has the press; else it goes on to what lies there.
    private EnbOwnWindow? PressedBeside(EnbUiPoint point)
    {
        EnbOwnWindow? takes = null;
        for (int i = _order.Count - 1; i >= 0; i--)
            if (_order[i] is { IsMenu: true, IsOpen: true } menu && !menu.Contains(point) && menu.PressedBeside(point)) takes = menu;
        return takes;
    }

    /// <summary>Which parts of the layout lie on the screen now, and where they would lie without it: each window says it piece by piece.</summary>
    internal void LookAtParts(Action<EnbUiGroup, EnbUiRect> found)
    {
        for (int i = 0; i < _order.Count; i++) if (_order[i] is { IsOpen: true, Layer: < EnbOwnWindow.OverEverything } window) window.LookAtParts(found);
    }

    /// <summary>Another program came to the front: a menu does not wait for the player.</summary>
    public void LeftTheFront()
    {
        for (int i = _order.Count - 1; i >= 0; i--) if (_order[i].IsMenu) _order[i].Close();
    }

    private EnbUiPoint PointOf(in EnbInputEvent e) => new(e.X * _size.Width, e.Y * _size.Height);
}

/// <summary>A line that is typed into a window of the Modern UI: the editor is that of the earlier client.</summary>
internal sealed class EnbOwnTextBox(EnbOwnWindow owner, int most)
{
    public readonly EnbOwnWindow Owner = owner;
    public readonly EnbRetailTextEditor Editor = new(most);

    /// <summary>Where it stands in the window's last layout.</summary>
    public EnbUiRect Bounds { get; internal set; }

    // What is typed with the caret in it.
    private readonly char[] _shown = new char[most + 1];

    internal ReadOnlySpan<char> Shown
    {
        get
        {
            string text = Text;
            if (!IsTyping) return text;
            int caret = Math.Clamp(Editor.CaretIndex, 0, text.Length);
            text.AsSpan(0, caret).CopyTo(_shown);
            _shown[caret] = '|';
            text.AsSpan(caret).CopyTo(_shown.AsSpan(caret + 1));
            return _shown.AsSpan(0, text.Length + 1);
        }
    }

    /// <summary>A key it has no use for (Enter, Escape, Tab ...).</summary>
    public Action<ushort>? OtherKey;
    public Action? Changed;

    public bool IsTyping => Owner.Desk.Typing == this;
    public string Text => Editor.Text;

    internal void Key(in EnbInputEvent e)
    {
        if (EnbClipboard.IsPaste(in e))
        {
            EnbClipboard.Read(one => Editor.Key(0, 0, (char)one));
            Owner.Dirty();
            Changed?.Invoke();
            return;
        }

        ushort flags = (ushort)(e.Flags & 0x700);
        char letter = e.Key < 0x100 ? (char)EnbInputHandlers.ToCharacter(in e) : '\0';
        // With alt held a layout gives letters too (AltGr is control and alt): then it is a letter and no command.
        if (letter >= ' ' && (flags & 0x600) == 0x600) flags &= 0x100;
        if (Editor.Key(e.Key, flags, letter))
        {
            Owner.Dirty();
            Changed?.Invoke();
        }
        else OtherKey?.Invoke(e.Key);
    }
}

/// <summary>A window of the Modern UI on the ported client. It lays itself out (<see cref="Build"/>) when something of it changed, into elements it keeps; a frame without a change only draws them. <para>What it is made of
/// here: the frame, texts, buttons, scroll bars, a grip, lines to type in. The places on it that the mouse finds have a number of the window's own (part) and one more (index).</para></summary>
internal abstract partial class EnbOwnWindow : IEnbOwnWindow
{
    /// <summary>The parts each window has; its own begin at 1.</summary>
    protected internal const int Nothing = 0, Body = -1, CloseButton = -2, Grip = -3, Line = -4, ScrollTrack = -5, ScrollThumb = -6, ClearLine = -7, Gear = -8;

    /// <summary>A place on the window that the mouse finds.</summary>
    internal readonly record struct Hit(int Part, int Index, EnbUiRect Bounds, EnbUiGroup Group, string? Tip);

    // A picture or text, a frame, an icon, a model or a scene.
    private readonly record struct Item(object Shown, EnbUiGroup Group);

    /// <summary>A scroll bar as it stands: what of a list is seen.</summary>
    internal readonly record struct Bar(int Id, EnbUiRect Track, int Total, int Visible, int First);

    public readonly EnbOwnDesk Desk;

    // The elements by their order in the layout, kept and written in place.
    private readonly List<EnbInterfaceTextElement> _texts = [];
    private readonly List<EnbOwnFrame> _frames = [];
    private readonly List<EnbOwnIcon> _icons = [];
    private readonly List<EnbOwnModel> _models = [];
    private readonly List<EnbOwnView> _views = [];
    private readonly List<Item> _items = [];
    private readonly List<Hit> _hits = [];
    private readonly List<Bar> _bars = [];
    private int _text, _frame, _icon, _model, _view, _version;
    private bool _dirty = true;

    private EnbUiPoint _lastPointer = new(double.NaN, double.NaN);
    private Hit _held;
    private EnbUiPoint _heldAt;
    private EnbUiRect _heldLies;
    private double _heldThumb;
    private int _heldButton;
    private object? _heldAbout;
    private bool _moving;

    protected EnbOwnWindow(EnbOwnDesk desk) => Desk = desk;

    /// <summary>Its name in Next's preferences.</summary>
    public abstract string Name { get; }

    /// <summary>What it lies among: the parts that always stand on the screen (the chat, the bars), the windows the player opens, the menu; Edit mode lies over everything.</summary>
    protected internal const int OnTheScreen = 0, Windows = 1, OverAll = 2, OverEverything = 3;

    /// <summary>A window comes to the front of its layer with a press; what stands on the screen keeps its order.</summary>
    protected internal virtual int Layer => Windows;

    /// <summary>It closes with a press beside it, and when another program comes to the front.</summary>
    protected internal virtual bool IsMenu => false;

    /// <summary>A press beside a menu, which closes with it. True: it was on what opened the menu, which would open it again.</summary>
    internal virtual bool PressedBeside(EnbUiPoint point) => false;

    /// <summary>The part of the player's layout that the window is as a whole: moved and scaled by Edit mode, with all that is in it. None: it is not in the layout.</summary>
    protected internal virtual EnbUiGroup AsAWhole => EnbUiGroup.None;

    // A place of the screen in the units the window is laid out in; and what a way of the mouse is worth there.
    protected EnbUiPoint Inside(EnbUiPoint point) => PlacementOf(AsAWhole).Inverse(point, Desk.Size);

    /// <summary>Where it lies, as laid out last (before the layout moves it).</summary>
    public EnbUiRect Bounds { get; protected set; }

    /// <summary>The same as the layout has it.</summary>
    internal EnbUiRect LiesAt => PlacementOf(AsAWhole).Apply(Bounds, Desk.Size);

    /// <summary>The place the mouse is on; Nothing when it is on none, or while a button is held.</summary>
    internal (int Part, int Index) Hover { get; private set; }

    /// <summary>The place a button is held on.</summary>
    internal (int Part, int Index) Held => _heldButton == 0 ? default : (_held.Part, _held.Index);

    /// <summary>What is said about the place under the mouse.</summary>
    internal string? Tip
    {
        get => Says(Hover.Part, Hover.Index) ?? field;
        private set;
    }

    /// <summary>What is said about a place, when it changes while the mouse stays there; null: what the place was laid out with. The same object as long as it says the same.</summary>
    protected virtual string? Says(int part, int index) => null;

    /// <summary>What stands under that, in grey.</summary>
    internal string? TipHint => HintOf(Hover.Part, Hover.Index);
    protected virtual string? HintOf(int part, int index) => null;

    /// <summary>A card about it instead, as it is now.</summary>
    internal EnbTooltipCard? CardNow => CardOf(Hover.Part, Hover.Index);

    /// <summary>The card of a place: an item, a skill. The same object as long as it says the same, for it is asked in each frame.</summary>
    protected virtual EnbTooltipCard? CardOf(int part, int index) => null;

    internal IReadOnlyList<Hit> Hits => _hits;

    /// <summary>What it is laid out of, the lowest first: each an <see cref="EnbInterfaceTextElement"/>, <see cref="EnbOwnFrame"/>, <see cref="EnbOwnIcon"/>, <see cref="EnbOwnModel"/> or <see cref="EnbOwnView"/>.</summary>
    internal IEnumerable<object> Elements => _items.Select(i => i.Shown);
    internal IReadOnlyList<Bar> Bars => _bars;

    /// <summary>The pieces of it that belong to a part of the layout, as laid out last.</summary>
    internal void LookAtParts(Action<EnbUiGroup, EnbUiRect> found)
    {
        foreach (var (shown, part) in _items)
        {
            if (part is EnbUiGroup.None or EnbUiGroup.ModernChat) continue; // the chat has a place and a size of its own
            var bounds = BoundsOf(shown);
            if (bounds.Width > 0 && bounds.Height > 0) found(part, bounds);
        }
    }

    private static EnbUiRect BoundsOf(object shown) => shown switch
    {
        EnbInterfaceTextElement text => text.Clip ?? text.Bounds,
        EnbOwnFrame frame => frame.Bounds,
        EnbOwnIcon icon => icon.Clip ?? icon.Bounds,
        EnbOwnModel model => model.Bounds,
        EnbOwnView view => view.Bounds,
        _ => default,
    };

    // ---- what a window says of itself

    /// <summary>Lays it out anew, from what the client has now.</summary>
    protected abstract void Build();

    /// <summary>Once in each frame: true when what it shows has changed. It makes nothing.</summary>
    protected virtual bool HasChanged() => false;

    /// <summary>What the window is about now, when that can change while it stays open: a page of the client's, an item, a person. Another one ends a press: what was pressed is not what lies there now. The same object as long as it is the same.</summary>
    protected virtual object? About => null;

    protected virtual void Click(int part, int index, bool right) { }

    /// <summary>The wheel, 1 up and -1 down.</summary>
    protected virtual void Wheel(int part, int index, int by) { }

    /// <summary>A scroll bar was moved: that is now the first one seen.</summary>
    protected virtual void Scroll(int bar, int first) { }

    /// <summary>Its smallest size in units; one that has a grip says it.</summary>
    protected virtual EnbUiPoint LeastSize => new(120, 80);

    protected virtual bool ClosesWithEscape => true;

    /// <summary>The right button does nothing on what all windows have: the cross, a line to type in. The track of a scroll bar takes either one.</summary>
    protected virtual bool OnlyLeft => false;

    /// <summary>The cross was clicked; it closes then.</summary>
    protected virtual void Crossed() { }

    /// <summary>The slot of an inventory that a place is; what is dragged there goes into it.</summary>
    protected virtual EnbOwnSlot? SlotOf(int part, int index) => null;
    internal EnbOwnSlot? SlotAt(EnbUiPoint point) => Find(point) is { Part: not Nothing } hit ? SlotOf(hit.Part, hit.Index) : null;

    /// <summary>What was dragged out of that slot of a window of the client's is let go here. True: it has a shortcut for it.</summary>
    internal virtual bool TakeShortcut(EnbSlotWindow from, int slot, EnbSkillRender? skill, EnbUiPoint at) => false;

    /// <summary>The place that takes a shortcut for that slot there; null: none does.</summary>
    internal virtual (int Part, int Index)? ShortcutPlace(EnbSlotWindow from, int slot, EnbUiPoint at) => null;

    /// <summary>An ability of the page of the skills is let go here. True: it has a shortcut for it.</summary>
    internal virtual bool TakeAbility(EnbSkillWindow from, int ability, EnbUiPoint at) => false;

    /// <summary>False while it cannot be closed (it waits for the server): its cross and Escape do nothing.</summary>
    protected virtual bool MayClose => true;

    /// <summary>The client's window that this one stands for.</summary>
    public virtual bool Replaces(nuint window) => false;

    /// <summary>A line of that window that is typed in there and shown here.</summary>
    public virtual bool Hears(EnbGadget gadget) => false;

    /// <summary>Closed, by whatever way.</summary>
    protected virtual void Closed() { }

    /// <summary>A key nobody types with.</summary>
    protected internal virtual bool Key(in EnbInputEvent e)
    {
        if (e.Key != 0x1B || (e.Flags & 0x700) != 0 || !ClosesWithEscape || !MayClose) return false;
        Close();
        return true;
    }

    /// <summary>A key that this window took goes up.</summary>
    protected internal virtual void KeyUp(in EnbInputEvent e) { }

    // ---- open and closed

    public bool IsOpen => EnbOwnInterface.IsOpen(this);

    public bool Open()
    {
        if (!IsOpen) Share = 1;
        _dirty = true;
        _lastPointer = new(double.NaN, double.NaN);
        return Desk.Raise(this);
    }

    public void Close()
    {
        if (!IsOpen) return;
        if (Desk.Typing?.Owner == this) Desk.Type(null);
        if (Desk.SettingsOf == this) Desk.Menu.Close();
        _heldButton = 0;
        _corner = null;
        Hover = default;
        Tip = null;
        Desk.Forget(this);
        LetGo();
        Closed();
    }

    /// <summary>It is laid out anew in the next frame.</summary>
    public void Dirty() => _dirty = true;

    // ---- the frame

    void IEnbOwnWindow.Draw(EnbUiView view) => Draw();

    bool IEnbOwnWindow.IsUnderWindows => Layer == OnTheScreen;

    void IEnbOwnWindow.Rests(bool first) => Rest(first);

    /// <summary>The player waits and sees nothing of it: a press has no window under it any more. What is about a moment (a menu, what is dragged) or belongs to the sector closes.</summary>
    internal virtual void Rest(bool first)
    {
        if (!first) return;
        if (Desk.Holder == this) Desk.Holder = null;
        _heldButton = 0;
        _corner = null;
        _lastPointer = new(double.NaN, double.NaN);
        Hover = default;
        Tip = null;
        _dirty = true;
        if (EndsWithSector) Close();
    }

    /// <summary>It closes when the client leaves the sector; one of the client's windows that is followed closes with that.</summary>
    protected virtual bool EndsWithSector => false;

    internal virtual void Draw()
    {
        Desk.Look();
        if (HasChanged() || _version != Desk.Version) _dirty = true;
        // First as it is now, so that the mouse finds its places; then once more if the mouse changed something.
        if (_dirty) LayOut();
        FollowPointer();
        if (_dirty) LayOut();
        var surface = Desk.Surface;
        surface.Begin(Desk.Size, Desk.Scale);
        for (int i = 0; i < _items.Count; i++)
        {
            var placement = PlacementOf(_items[i].Group);
            switch (_items[i].Shown)
            {
                case EnbInterfaceTextElement text: surface.Draw(text, placement); break;
                case EnbOwnFrame frame when Desk.Frames[frame.Kind] is { } art: surface.Draw(frame, art, placement); break;
                case EnbOwnIcon icon: surface.Draw(icon, placement); break;
                case EnbOwnModel model: surface.Draw(model, placement); break;
                case EnbOwnView view: surface.Draw(view, placement); break;
                case EnbOwnLine line: surface.Draw(line, placement); break;
            }
        }
        surface.End();
    }

    /// <summary>How often it was laid out.</summary>
    internal int Layouts { get; private set; }

    private protected EnbUiPlacement PlacementOf(EnbUiGroup group) => group == EnbUiGroup.None || Desk.Layout is not { } layout ? EnbUiPlacement.Identity : layout.Placement(group);

    internal virtual void LayOut()
    {
        LayOutOnce();
        if (_corner is not { } corner) return;
        StandOn(corner);
        LayOutOnce();
    }

    private EnbUiSize _fitted;

    private void LayOutOnce()
    {
        _dirty = false;
        // As small as the last time, as long as that gives the same size: to look for it anew makes all of its texts in other sizes.
        bool same = Share < 1 && _version == Desk.Version;
        if (!same) Share = 1;
        _version = Desk.Version;
        Layouts++;
        BuildAnew();
        if (same && Bounds.Size != _fitted)
        {
            (same, Share) = (false, 1);
            BuildAnew();
        }

        // One the player's scale makes larger than the screen is as large as has room there, and never smaller than without it.
        for (int i = 0; i < 3 && !same && Desk.Factor * Share > 1; i++)
        {
            var (bounds, screen) = (Bounds, Desk.Size);
            double over = Math.Max(bounds.Width / Math.Max(1, screen.Width), bounds.Height / Math.Max(1, screen.Height)) * Math.Max(1, Desk.PutScale(AsAWhole));
            if (over <= 1) break;
            Share = Math.Max(1 / Desk.Factor, Share * .995 / over);
            BuildAnew();
            if (Bounds == bounds) break;
        }

        _fitted = Bounds.Size;
        Anchor();
        LetGo(_icon, _view);
    }

    private readonly List<(EnbUiGroup Part, EnbUiRect Now, EnbUiRect Before)> _anchors = [];

    /// <summary>False: another window has the part of the layout it belongs to.</summary>
    protected virtual bool HasPart => true;

    // The player has put a part somewhere, and it is larger now than it was there: the layout has to know both.
    private void Anchor()
    {
        if (Desk.Factor == 1 && !Desk.IsEdited || Desk.Layout is not { } layout || !HasPart) return;
        _anchors.Clear();
        bool isNew = false;
        for (int i = 0; i < _items.Count; i++)
        {
            var part = _items[i].Group;
            if (part == EnbUiGroup.None || !layout.NeedsAnchor(part) || _anchors.Exists(a => a.Part == part)) continue;
            var now = WholeOf(part);
            _anchors.Add((part, now, default));
            isNew |= !layout.IsAnchored(part, now, Seen(part, now));
        }

        if (!isNew) return;
        Desk.IsAtFirst = true;
        try
        {
            BuildAnew();
            for (int i = 0; i < _anchors.Count; i++) _anchors[i] = _anchors[i] with { Before = WholeOf(_anchors[i].Part) };
        }
        finally { Desk.IsAtFirst = false; }

        BuildAnew();
        foreach (var (part, now, before) in _anchors) if (before.Width > 0) layout.Anchor(part, before, now, Seen(part, now));

        // The player drags a window as it is now, to the edge of the screen.
        EnbUiRect Seen(EnbUiGroup part, EnbUiRect now) => part == AsAWhole ? Bounds : now;
    }

    /// <summary>Where that part lies with all that can be in it, by which its place on the screen is reckoned: what comes and goes in it while the player plays must not move it.</summary>
    protected virtual EnbUiRect WholeOf(EnbUiGroup part)
    {
        if (part == AsAWhole) return Bounds; // also while a gear stands beside it
        EnbUiRect? all = null;
        for (int i = 0; i < _items.Count; i++)
            if (_items[i].Group == part && BoundsOf(_items[i].Shown) is { Width: > 0, Height: > 0 } one) all = all?.Union(one) ?? one;
        return all ?? default;
    }

    /// <summary>What of the scale the player wants this window has: 1, or less when it would be larger than the screen.</summary>
    protected double Share { get; private set; } = 1;

    private void BuildAnew()
    {
        _text = _frame = _icon = _model = _view = _stroke = 0;
        _items.Clear();
        _hits.Clear();
        _bars.Clear();
        Group = AsAWhole;
        _ground = HasGround ? GroundSolid : 1;
        Build();
    }

    // The icons and scenes that are not shown any more are the client's alone.
    internal void LetGo(int icons = 0, int views = 0)
    {
        for (int i = icons; i < _icons.Count; i++) _icons[i].LetGo();
        for (int i = views; i < _views.Count; i++) _views[i].Show(null, null, default, 0f);
    }

    // ---- the mouse

    bool IEnbOwnWindow.HasMouse
    {
        get
        {
            Desk.Look();
            return Desk.Holder is { } holder ? holder == this : Desk.WindowAt(Desk.Pointer) == this;
        }
    }

    bool IEnbOwnWindow.Take(in EnbInputEvent e) => Desk.Take(this, in e);

    internal virtual bool Contains(EnbUiPoint point) => Find(point).Part != Nothing;

    /// <summary>What lies under the mouse may be another place now, though the mouse did not move.</summary>
    protected void LookAgain() => _lastPointer = new(double.NaN, double.NaN);

    /// <summary>The place that is found there.</summary>
    internal Hit HitAt(EnbUiPoint point) => Find(point);

    /// <summary>What is dragged goes to that place of this window when it is let go now.</summary>
    protected bool IsAimedAt(int part, int index) => Desk.Dragged.Target is var (window, atPart, atIndex) && window == this && (atPart, atIndex) == (part, index);

    private Hit Find(EnbUiPoint point)
    {
        for (int i = _hits.Count - 1; i >= 0; i--)
        {
            var hit = _hits[i];
            if (hit.Bounds.Contains(PlacementOf(hit.Group).Inverse(point, Desk.Size))) return hit;
        }
        return default;
    }

    /// <summary>The place that is found there is this one.</summary>
    protected bool IsOver(int part, int index, EnbUiPoint point) => Find(point) is var hit && (hit.Part, hit.Index) == (part, index);

    private void FollowPointer()
    {
        var point = Desk.Pointer;
        if (point == _lastPointer)
        {
            // Another window came between.
            if (Hover.Part != Nothing && Desk.WindowAt(point) != this) SetHover(default);
            return;
        }
        _lastPointer = point;
        if (_heldButton != 0)
        {
            Drag(point);
            return;
        }
        // A press takes the light away, and it comes back when the mouse moves.
        var hit = Desk.Holder is null && Desk.WindowAt(point) == this ? Find(point) : default;
        SetHover(hit);
    }

    private void SetHover(in Hit hit)
    {
        Tip = hit.Tip;
        if (hit.Part != Nothing) Desk.Hovered = this;
        if (Hover == (hit.Part, hit.Index)) return;
        Hover = (hit.Part, hit.Index);
        Hovers(hit.Part, hit.Index);
        _dirty = true;
    }

    /// <summary>The mouse came onto a place, or left the one it was on (Nothing); before it is laid out for it.</summary>
    protected virtual void Hovers(int part, int index) { }

    internal virtual void Pressed(ushort button, EnbUiPoint point, ushort flags)
    {
        if (Layer != OnTheScreen) Desk.Raise(this);
        // The second button while one is held changes nothing.
        if (_heldButton != 0) return;
        _held = Find(point);
        _heldButton = button;
        _heldAbout = About;
        _heldAt = _lastPointer = point;
        _heldLies = LiesAt;
        _corner = null;
        _moving = false;
        PressFlags = flags;
        PressedButton = button;
        if (_held.Part == ScrollThumb && FindBar(_held.Index) is { } bar) _heldThumb = Inside(point).Y - ThumbTop(bar);
        SetHover(default);
        Down(_held.Part, _held.Index, button == 2);
        _dirty = true;
    }

    /// <summary>The modifiers when the button was pressed (0x100 shift, 0x200 control, 0x400 alt).</summary>
    protected ushort PressFlags { get; private set; }

    /// <summary>Which it was: 1 left, 2 right, 4 the middle one.</summary>
    protected ushort PressedButton { get; private set; }
    protected bool PressedRight => PressedButton == 2;

    /// <summary>Where that was.</summary>
    protected EnbUiPoint PressPoint => _heldAt;

    /// <summary>A button went down here; what a click does comes with its release (<see cref="Click"/>).</summary>
    protected virtual void Down(int part, int index, bool right) { }

    /// <summary>The mouse moved with a button held here, on a place of the window's own.</summary>
    protected virtual void Dragged(int part, int index, EnbUiPoint from, EnbUiPoint to) { }

    /// <summary>The button went up. True: that was the end of a drag, and no click.</summary>
    protected virtual bool Dropped(int part, int index, EnbUiPoint at) => false;

    private void Drag(EnbUiPoint point)
    {
        if (_held.Part == ScrollThumb)
        {
            if (_heldButton != 1 || About != _heldAbout || FindBar(_held.Index) is not { } bar) return;
            double room = bar.Track.Height - ThumbHeight(bar);
            int most = bar.Total - bar.Visible, first = room <= 0 ? 0 : (int)Math.Round(Math.Clamp((Inside(point).Y - _heldThumb - bar.Track.Y) / room, 0, 1) * most);
            if (first == bar.First) return;
            Scroll(bar.Id, first);
            _dirty = true;
        }
        else if (_held.Part == Grip && _heldButton == 1)
        {
            if (!_moving) KeepCorner();
            _moving = true;
            // As large as the mouse makes it on the screen, and never beyond the edge of that from where it stands.
            double unit = Desk.Unit * Desk.PutScale(AsAWhole);
            var size = new EnbUiPoint(Math.Min(_heldLies.Width + point.X - _heldAt.X, Desk.Size.Width - _heldLies.X) / unit, Math.Min(_heldLies.Height + point.Y - _heldAt.Y, Desk.Size.Height - _heldLies.Y) / unit);
            _ownSize = Sized(size, size);
            _dirty = true;
        }
        else if (_held.Part == Body && _heldButton == 1)
        {
            if (!_moving && Math.Abs(point.X - _heldAt.X) + Math.Abs(point.Y - _heldAt.Y) < 4) return;
            _moving = true;
            double x = _heldLies.X + point.X - _heldAt.X, y = _heldLies.Y + point.Y - _heldAt.Y;
            var at = new EnbUiPoint(Between(x, _heldLies.Width, Desk.Size.Width), Between(y, _heldLies.Height, Desk.Size.Height));
            if (Desk.Factor == 1 && !StandsFreely && Desk.IsPut(AsAWhole))
            {
                // The layout can have put it beyond the edge of the screen: as far as its own places go there, it goes.
                var placement = PlacementOf(AsAWhole);
                var (first, last) = (placement.Apply(new EnbUiPoint(0, 0), Desk.Size), placement.Apply(new EnbUiPoint(Math.Max(0, Desk.Size.Width - Bounds.Width), Math.Max(0, Desk.Size.Height - Bounds.Height)), Desk.Size));
                at = new(Math.Clamp(x, Math.Min(at.X, first.X), Math.Max(at.X, last.X)), Math.Clamp(y, Math.Min(at.Y, first.Y), Math.Max(at.Y, last.Y)));
            }

            StandOn(at);
        }
        else Dragged(_held.Part, _held.Index, _heldAt, point);
    }

    /// <summary>It stands where it stands now from now on, for a window that has a corner of its own to be made larger by.</summary>
    protected void KeepPlace()
    {
        if (_ownPlace is not null) return;
        var at = new EnbUiPoint(Bounds.X / Math.Max(1, Desk.Size.Width), Bounds.Y / Math.Max(1, Desk.Size.Height));
        Moved(at);
        Desk.Places?.Moved(Name, at);
    }

    /// <summary>One that the layout has moved and scaled stands where the player puts it on the screen, also at its first place.</summary>
    protected virtual bool StandsFreely => false;

    /// <summary>Its upper left corner is there on the screen from the next layout on. Where the layout has moved it, its own place may be one that would be beyond the screen without that.</summary>
    protected void StandOn(EnbUiPoint onScreen)
    {
        var at = AsAWhole == EnbUiGroup.None ? onScreen : Desk.Layout?.FirstAt(AsAWhole, onScreen) ?? onScreen;
        Moved(new(at.X / Math.Max(1, Desk.Size.Width), at.Y / Math.Max(1, Desk.Size.Height)));
    }

    // While it is sized by its lower right corner: where the other one stands on the screen. How large it is there is known only once it is laid out, for the layout of the player counts with its size.
    private EnbUiPoint? _corner;

    /// <summary>It is sized by its lower right corner from now on, until the button goes up: the upper left one stays where it is on the screen.</summary>
    protected void KeepCorner()
    {
        StandOn(new(_heldLies.X, _heldLies.Y));
        if (Desk.IsPut(AsAWhole)) _corner = new(_heldLies.X, _heldLies.Y);
    }

    // On the screen; or over all of it, when the layout has made it larger than that.
    private double Between(double at, double length, double screen) => Math.Clamp(at, Desk.IsPut(AsAWhole) ? Math.Min(0, screen - length) : 0, Math.Max(0, screen - length));

    /// <summary>It stands there the next time too.</summary>
    protected void KeepStand()
    {
        if (_ownPlace is { } at) Desk.Places?.Moved(Name, at);
    }

    // With the player's scale of the interface the layout sees to it itself.
    private EnbUiRect OnScreen(EnbUiRect bounds)
    {
        if (Desk.Factor != 1 || Desk.IsAtFirst) return bounds;
        var placement = PlacementOf(AsAWhole);
        var lies = placement.Apply(bounds, Desk.Size);
        double x = Between(lies.X, lies.Width, Desk.Size.Width), y = Between(lies.Y, lies.Height, Desk.Size.Height);
        return bounds with { X = bounds.X + (x - lies.X) / placement.Scale, Y = bounds.Y + (y - lies.Y) / placement.Scale };
    }

    /// <summary>The size the player gave it, as it is kept; null: none.</summary>
    protected EnbUiPoint? KeptSize
    {
        get
        {
            ReadPlace();
            return _ownSize;
        }
        set
        {
            _ownSize = value;
            _dirty = true;
        }
    }

    private void Moved(EnbUiPoint at)
    {
        _ownPlace = at;
        _dirty = true;
    }

    internal virtual void Released(ushort button, EnbUiPoint point)
    {
        if (button != _heldButton) return;
        if (point != _lastPointer)
        {
            _lastPointer = point;
            Drag(point);
        }
        if (_corner is not null) LayOut(); // as large as it is now
        _corner = null;
        _heldButton = 0;
        _dirty = true;
        var held = _held;
        _held = default;
        if (held.Part == Body && _moving)
        {
            if (_ownPlace is { } at) Desk.Places?.Moved(Name, at);
            return;
        }
        if (held.Part == Grip)
        {
            if (!_moving) return;
            if (_ownSize is { } size) Desk.Places?.Resized(Name, size);
            if (_ownPlace is { } corner) Desk.Places?.Moved(Name, corner);
            return;
        }
        if (Dropped(held.Part, held.Index, point) || held.Part == ScrollThumb || About != _heldAbout) return;
        var now = Find(point);
        if ((now.Part, now.Index) != (held.Part, held.Index) || button == 4) return;
        if (button == 2 && OnlyLeft && held.Part is CloseButton or Line or ClearLine or Gear) return;
        if (held.Part == CloseButton)
        {
            Crossed();
            if (MayClose) Close();
            return;
        }
        if (held.Part == Gear)
        {
            OpenSettings(in held);
            return;
        }
        if (held.Part == ScrollTrack)
        {
            TurnPage(held.Index, point);
            Desk.Sound?.Invoke("slider_bar_1.wav");
            return;
        }
        if (held.Part == Line)
        {
            Desk.Type(_lines[held.Index]);
            return;
        }
        if (held.Part == ClearLine)
        {
            // As when all of it is deleted, and the player types on.
            var line = _lines[held.Index];
            line.Editor.Text = "";
            line.Changed?.Invoke();
            Desk.Type(line);
            return;
        }
        Click(held.Part, held.Index, button == 2);
    }

    /// <summary>A page up or down: to the side of the thumb where the mouse is.</summary>
    protected void TurnPage(int id, EnbUiPoint point)
    {
        if (FindBar(id) is not { } bar) return;
        double top = ThumbTop(bar), y = Inside(point).Y;
        int page = Math.Max(1, bar.Visible - 1), first = y < top ? bar.First - page : y > top + ThumbHeight(bar) ? bar.First + page : bar.First;
        Scroll(bar.Id, Math.Clamp(first, 0, bar.Total - bar.Visible));
    }

    internal virtual void Wheeled(int by, EnbUiPoint point)
    {
        var hit = Find(point);
        Wheel(hit.Part, hit.Index, by);
        _dirty = true;
    }

    // ---- its place and size

    private EnbUiPoint? _ownPlace, _ownSize;
    private bool _placeRead;

    private void ReadPlace()
    {
        if (_placeRead) return;
        _placeRead = true;
        _ownPlace = Desk.Places?.PlaceOf(Name);
        _ownSize = Desk.Places?.SizeOf(Name);
    }

    /// <summary>The player has moved it once.</summary>
    protected bool IsPlaced
    {
        get
        {
            ReadPlace();
            return _ownPlace is not null;
        }
    }

    private double _right;

    /// <summary>How far to the right a window may stand at first: up to the small buttons while they stand upright at that side, which it would cover, else to the edge of the screen.</summary>
    protected double FirstRight => _right = Desk.ButtonsAt?.Invoke() is { Width: > 0 } buttons && buttons.Height > buttons.Width && buttons.X > Desk.Size.Width / 2 ? buttons.X - 10 * Desk.Unit : Desk.Size.Width - 12 * Desk.Unit;

    /// <summary>The small buttons stand otherwise than when it was laid out.</summary>
    protected bool HasOtherRight() => !IsPlaced && _right is var before && FirstRight != before;

    /// <summary>The kept places were read anew (another character, or shared with another client).</summary>
    internal void PlacesChanged()
    {
        _placeRead = false;
        _dirty = true;
    }

    /// <summary>Where the player left it, else at this place; always wholly on the screen, on whole pixels.</summary>
    protected EnbUiRect PlaceAt(double width, double height, double x, double y)
    {
        ReadPlace();
        if (_ownPlace is { } at) (x, y) = (at.X * Desk.Size.Width, at.Y * Desk.Size.Height);
        var inside = new EnbUiPoint(Math.Clamp(x, 0, Math.Max(0, Desk.Size.Width - width)), Math.Clamp(y, 0, Math.Max(0, Desk.Size.Height - height)));
        var bounds = new EnbUiRect(Snap(inside.X), Snap(inside.Y), width, height);
        if (!Desk.IsPut(AsAWhole) || _ownPlace is null && !StandsFreely) return Bounds = bounds;
        // A place of its own that would be beyond the screen without the layout is one of a window that the layout has moved.
        var free = OnScreen(new(x, y, width, height));
        return Bounds = StandsFreely ? free : bounds with { X = x == inside.X ? bounds.X : free.X, Y = y == inside.Y ? bounds.Y : free.Y };
    }

    /// <summary>The size the player gave it, in units, else this one; not below its smallest and not above the screen.</summary>
    protected EnbUiPoint SizeOr(EnbUiPoint size)
    {
        ReadPlace();
        return Sized(_ownSize, size);
    }

    private EnbUiPoint Sized(EnbUiPoint? kept, EnbUiPoint other)
    {
        var least = LeastSize;
        var size = kept ?? other;
        double unit = Desk.Factor == 1 ? Desk.Unit : Desk.Unit * Math.Max(1, Desk.PutScale(AsAWhole));
        return new(Math.Clamp(size.X, least.X, Math.Max(least.X, Desk.Size.Width / unit - 8)), Math.Clamp(size.Y, least.Y, Math.Max(least.Y, Desk.Size.Height / unit - 8)));
    }

    // ---- what it is laid out of

    /// <summary>The part of the interface that what follows belongs to; the layout may have moved and scaled it.</summary>
    protected EnbUiGroup Group;

    protected virtual double Unit => WindowUnit;
    private double WindowUnit => Desk.IsAtFirst ? Desk.Unit : Desk.Unit * Share;
    protected double Snap(double value) => Desk.Snap(value);

    protected static EnbUiRect Inset(EnbUiRect r, double by) => new(r.X + by, r.Y + by, Math.Max(0, r.Width - 2 * by), Math.Max(0, r.Height - 2 * by));

    /// <summary>The element that was laid out last.</summary>
    protected EnbInterfaceTextElement Last => _texts[_text - 1];

    /// <summary>The next element of the layout; what it shows is written by the caller.</summary>
    protected EnbInterfaceTextElement Next()
    {
        var element = Upcoming();
        _text++;
        _items.Add(new(element, Group));
        return element;
    }

    // The next one is looked at before it is known whether there is anything to show in it.
    protected EnbInterfaceTextElement Upcoming()
    {
        if (_text == _texts.Count) _texts.Add(new());
        return _texts[_text];
    }

    protected EnbInterfaceTextElement Picture(EnbTextureImage picture, EnbUiRect bounds, float opacity = 1) => Next().Show(picture, bounds, opacity: opacity);

    protected internal double Measure(ReadOnlySpan<char> text, double size) => Desk.Font is { } font ? font.Measure(text, (float)(size * Desk.Scale)) / Desk.Scale : 0;

    /// <summary>What does not fit ends with dots.</summary>
    protected string Cut(string text, double width, double size)
    {
        text = text.Replace('\n', ' ').Replace('\r', ' ');
        if (Measure(text, size) <= width) return text;
        int low = 0, high = text.Length;
        while (low < high)
        {
            int middle = (low + high + 1) / 2;
            if (Measure(text[..middle].TrimEnd() + "…", size) <= width) low = middle;
            else high = middle - 1;
        }
        return text[..low].TrimEnd() + "…";
    }

    /// <summary>One line in its own size, never made smaller to fit. Align 0 left, 1 in the middle, 2 right; its height goes by its capitals, or by its own letters (<paramref name="byItsLetters"/>).</summary>
    protected internal EnbInterfaceTextElement? Text(ReadOnlySpan<char> text, EnbUiRect area, EnbRgb colour, double size, int align = 0, bool byItsLetters = false)
    {
        if (text.IsEmpty || Desk.Font is not { } font) return null;
        double scale = Desk.Scale;
        float pixels = (float)(size * scale);
        var slot = Upcoming().TextStorage;
        if (font.Render(slot, text, pixels, colour) is not { } image) return null;
        double pad = font.Padding(pixels) / scale, imageWidth = image.Width / scale, imageHeight = image.Height / scale, width = imageWidth - 2 * pad;
        double x = align == 0 ? area.X : align == 1 ? area.X + (area.Width - width) / 2 : area.Right - width;
        double y = area.Center.Y - imageHeight / 2 - (byItsLetters ? slot.Ink : font.InkCenterOffset("H", pixels)) / scale;
        return Next().Show(image, new(Snap(x - pad), Snap(y), imageWidth, imageHeight));
    }

    /// <summary>A frame. The ground of the window and what lies sunk in it are as solid as its background, but no less than <paramref name="least"/>; the others stay as they are.</summary>
    protected void Frame(EnbOwnFrameKind kind, EnbUiRect bounds, int part = Nothing, int index = 0, bool shines = false, (double Across, double Down)? units = null, double least = 0)
    {
        bool ground = kind == EnbOwnFrameKind.Window && IsGround(part);
        float solid = ground || kind == EnbOwnFrameKind.Info ? (float)Math.Max(least, _ground) : 1;
        if (_frame == _frames.Count) _frames.Add(new());
        _items.Add(new(_frames[_frame++].Show(kind, bounds, units?.Across ?? Unit, shines, units?.Down, solid), Group));
        if (ground && solid < 1) Edge(bounds, solid);
        if (part != Nothing) Place(part, index, bounds);
    }

    /// <summary>The icon of an item or a skill, counted while it is shown.</summary>
    protected internal EnbOwnIcon Icon(EnbTextureClass texture, EnbUiRect bounds, EnbRgb? fill = null, float opacity = 1, float brightness = 1, EnbUiRect? clip = null)
    {
        if (_icon == _icons.Count) _icons.Add(new());
        var icon = _icons[_icon++].Show(texture, bounds, fill, opacity, brightness, clip);
        _items.Add(new(icon, Group));
        return icon;
    }

    /// <summary>A model of the interface (<see cref="EnbOwnDesk.Models"/>); what else is to be said of it is written by the caller.</summary>
    protected internal EnbOwnModel Model(EnbOwnModelArt art, EnbUiRect bounds, EnbUiRect? design = null)
    {
        if (_model == _models.Count) _models.Add(new());
        var model = _models[_model++].Show(art, bounds, design);
        _items.Add(new(model, Group));
        return model;
    }

    /// <summary>A scene of the window's own, a face or a ship, with its camera, and how many polygons it may have (<see cref="EnbOwnView.Polygons"/>).</summary>
    protected internal EnbOwnView SceneView(EnbSimpleSceneClass scene, EnbCameraClass camera, EnbUiRect bounds, float polygons)
    {
        if (_view == _views.Count) _views.Add(new());
        var view = _views[_view++].Show(scene, camera, bounds, polygons);
        _items.Add(new(view, Group));
        return view;
    }

    private readonly List<EnbOwnLine> _strokes = [];
    private int _stroke;

    /// <summary>A line between two places, so wide, in this picture of one colour; cut at the edge of <paramref name="clip"/>.</summary>
    protected EnbOwnLine Stroke(EnbUiPoint from, EnbUiPoint to, double width, EnbTextureImage fill, EnbUiRect clip)
    {
        if (_stroke == _strokes.Count) _strokes.Add(new());
        var line = _strokes[_stroke++].Show(from, to, width, fill, clip, Desk.Size);
        _items.Add(new(line, Group));
        return line;
    }

    /// <summary>The mouse finds this place. What is placed later lies over what was placed before.</summary>
    protected void Place(int part, int index, EnbUiRect bounds, string? tip = null) => _hits.Add(new(part, index, bounds, Group, tip));

    protected void Button(int part, int index, ReadOnlySpan<char> text, EnbUiRect bounds, double size, string? tip, bool enabled = true, float opacity = 1)
    {
        double scale = Desk.Scale;
        var face = new EnbUiRect(Snap(bounds.X), Snap(bounds.Y), Math.Round(bounds.Width * scale) / scale, Math.Round(bounds.Height * scale) / scale);
        Place(part, index, face, tip);
        bool hot = enabled && Hover == (part, index);
        Picture(EnbModernIcons.Button((int)Math.Round(face.Width * scale), (int)Math.Round(face.Height * scale), hot), face, (enabled ? 1 : .55f) * opacity);
        Text(text, bounds, hot ? new(1, 1, .3f) : enabled ? new(1, 1, 1) : new(.5f, .53f, .6f), size, 1);
    }

    /// <summary>The cross, and the gear beside it; <paramref name="gear"/>: not where it belongs to a question over the window.</summary>
    protected void Cross(EnbUiRect bounds, float opacity = 1, string tip = "Close", bool gear = true)
    {
        if (gear) GearBeside(bounds);
        Place(CloseButton, 0, bounds, tip);
        int pixels = (int)Math.Round(bounds.Height * Desk.Scale);
        Picture(EnbModernIcons.CloseButton(pixels, Hover.Part == CloseButton), new(Snap(bounds.X), Snap(bounds.Y), pixels / Desk.Scale, pixels / Desk.Scale), opacity);
    }

    /// <summary>A disc and a bar to choose a color with, as two places of the window; <paramref name="unit"/>: pixels of a screen of 1080 lines.</summary>
    protected internal void ShowWheel(EnbOwnWheel wheel, int disc, int bar, double unit)
    {
        double scale = Desk.Scale, across = wheel.Disc.Width;
        Picture(EnbModernIcons.Wheel((int)Math.Round(across * scale)), wheel.Disc);
        Place(disc, 0, wheel.Disc);
        double way = wheel.Colour.Hue * Math.Tau, far = wheel.Colour.Strength * across / 2;
        int dot = (int)Math.Round(14 * unit * scale);
        Picture(EnbModernIcons.Dot(dot, wheel.Colour.Rgb, true), new(Snap(wheel.Disc.Center.X + Math.Cos(way) * far - dot / scale / 2), Snap(wheel.Disc.Center.Y + Math.Sin(way) * far - dot / scale / 2), dot / scale, dot / scale));
        var track = new EnbUiRect(Snap(wheel.Bar.X), Snap(wheel.Bar.Center.Y - 6 * unit), Math.Round(wheel.Bar.Width * scale) / scale, Math.Round(12 * unit * scale) / scale);
        Picture(EnbModernIcons.Fill((wheel.Colour with { Light = 1 }).Rgb, 255), track);
        Picture(EnbModernIcons.Darkness(), track);
        int wide = (int)Math.Round(8 * unit * scale), high = (int)Math.Round(20 * unit * scale);
        bool hot = Hover.Part == bar || Held.Part == bar;
        Picture(EnbModernIcons.Pill(wide, high, hot ? new(1, 1, .6f) : new(.85f, .9f, 1), 255), new(Snap(track.X + (track.Width - wide / scale) * wheel.Colour.Light), Snap(wheel.Bar.Center.Y - high / scale / 2), wide / scale, high / scale));
        Place(bar, 0, wheel.Bar);
    }

    /// <summary>The light on a slot under the mouse, over what is in it.</summary>
    protected void Light(int part, int index, EnbUiRect bounds)
    {
        if (Hover != (part, index)) return;
        Picture(EnbModernIcons.SlotHighlight((int)Math.Round(bounds.Width * Desk.Scale), (int)Math.Round(bounds.Height * Desk.Scale)), bounds);
    }

    /// <summary>The corner by which the player makes it larger.</summary>
    protected void Corner() => Corner(Grip);

    /// <summary>The same as a place of the window's own.</summary>
    protected void Corner(int part)
    {
        double u = Unit;
        int pixels = (int)Math.Round(14 * u * Desk.Scale);
        var bounds = new EnbUiRect(Snap(Bounds.Right - pixels / Desk.Scale - 2 * u), Snap(Bounds.Bottom - pixels / Desk.Scale - 2 * u), pixels / Desk.Scale, pixels / Desk.Scale);
        Place(part, 0, bounds, "Drag to resize the window");
        Picture(EnbModernIcons.Grip(pixels, Hover.Part == part || Held.Part == part), bounds);
    }

    /// <summary>The room a scroll bar needs at the right edge.</summary>
    protected double BarRoom => Math.Round(14 * Unit);

    /// <summary>A bar at the right edge of this area; none when all is seen.</summary>
    protected void ScrollBar(int id, EnbUiRect area, int total, int visible, int first) => ScrollBar(id, area, total, visible, first, 8 * Unit, 3 * Unit);

    protected void ScrollBar(int id, EnbUiRect area, int total, int visible, int first, double wide, double room, float opacity = 1)
    {
        if (total <= visible || visible <= 0) return;
        double scale = Desk.Scale, width = Math.Max(4, Math.Round(wide * scale)) / scale, inset = Math.Round(room);
        var track = new EnbUiRect(Snap(area.Right - inset - width), Snap(area.Y + inset), width, Math.Round((area.Height - inset * 2) * scale) / scale);
        var bar = new Bar(id, track, total, visible, Math.Clamp(first, 0, total - visible));
        _bars.Add(bar);
        double thumbHeight = ThumbHeight(bar);
        var thumb = new EnbUiRect(track.X, Snap(ThumbTop(bar)), width, thumbHeight);
        // The places are a little wider than the bar, so that it is easy to take.
        Place(ScrollTrack, id, new(track.X - inset, track.Y, width + inset * 2, track.Height));
        Place(ScrollThumb, id, new(thumb.X - inset, thumb.Y, width + inset * 2, thumb.Height));
        bool hot = Hover == (ScrollThumb, id) || Held == (ScrollThumb, id);
        int pixels = (int)Math.Round(width * scale);
        Picture(EnbModernIcons.Pill(pixels, (int)Math.Round(track.Height * scale), new(0, 0, 0), 120), track, opacity);
        Picture(EnbModernIcons.Pill(pixels, (int)Math.Round(thumbHeight * scale), hot ? new(.72f, .84f, 1) : new(.48f, .6f, .9f), 235), thumb, opacity);
    }

    private Bar? FindBar(int id)
    {
        for (int i = 0; i < _bars.Count; i++) if (_bars[i].Id == id) return _bars[i];
        return null;
    }

    private double ThumbHeight(in Bar bar) => Math.Round(Math.Max(20 * Unit, bar.Track.Height * bar.Visible / bar.Total) * Desk.Scale) / Desk.Scale;
    private double ThumbTop(in Bar bar) => bar.Track.Y + (bar.Track.Height - ThumbHeight(bar)) * bar.First / Math.Max(1, bar.Total - bar.Visible);

    private readonly List<EnbOwnTextBox> _lines = [];

    protected EnbOwnTextBox MakeLine(int most)
    {
        var line = new EnbOwnTextBox(this, most);
        _lines.Add(line);
        return line;
    }

    /// <summary>The frame of a box to type in: it is found also where the background is gone.</summary>
    protected void SearchFrame(EnbUiRect bounds, double least = LeastOfLine) => Frame(EnbOwnFrameKind.Info, bounds, least: least);
    private const double LeastOfLine = .35;

    /// <summary>A box to search in: its frame, the word that stands there while nothing is typed, what is typed with the caret in it.</summary>
    protected void SearchBox(EnbOwnTextBox line, EnbUiRect bounds, double size, string empty, string? tip = null, double least = LeastOfLine)
    {
        SearchFrame(bounds, least);
        TypedText(line, LineArea(line, bounds, 8 * Unit, tip), size, empty);
    }

    /// <summary>A line to search in has this place. While something is typed there is a small cross at its right end, which empties it (<see cref="ClearLine"/>). What is left for the text, so far from both ends.</summary>
    protected EnbUiRect LineArea(EnbOwnTextBox line, EnbUiRect bounds, double edge, string? tip, float opacity = 1)
    {
        int index = _lines.IndexOf(line);
        Place(Line, index, bounds, tip);
        line.Bounds = bounds;
        double right = bounds.Right - edge;
        if (line.Text.Length > 0)
        {
            var end = new EnbUiRect(bounds.Right - bounds.Height, bounds.Y, bounds.Height, bounds.Height);
            Place(ClearLine, index, end, tip is null ? null : "Clear");
            int pixels = Math.Max(10, (int)Math.Round(end.Height * .6 * Desk.Scale));
            double side = pixels / Desk.Scale;
            Picture(EnbModernIcons.CloseButton(pixels, Hover == (ClearLine, index)), new(Snap(end.Center.X - side / 2), Snap(end.Center.Y - side / 2), side, side), opacity);
            right = end.X;
        }

        return new(bounds.X + edge, bounds.Y, right - bounds.X - edge, bounds.Height);
    }

    /// <summary>What is typed, as much of it as there is room for: the part with the caret in it, or from the beginning.</summary>
    protected ReadOnlySpan<char> Fitting(EnbOwnTextBox line, double width, double size)
    {
        var shown = line.Shown;
        if (Measure(shown, size) <= width) return shown;
        if (!line.IsTyping) return Cut(line.Text, width, size);
        int caret = Math.Clamp(line.Editor.CaretIndex, 0, line.Text.Length), from = 0, to = shown.Length;
        while (from < caret && Measure(shown[from..(caret + 1)], size) > width) from++;
        while (to > caret + 1 && Measure(shown[from..to], size) > width) to--;
        return shown[from..to];
    }

    protected void TypedText(EnbOwnTextBox line, EnbUiRect area, double size, string empty)
    {
        if (Fitting(line, area.Width, size) is { IsEmpty: false } typed) Text(typed, area, new(1, 1, 1), size);
        else Text(empty, area, new(.55f, .6f, .7f), size);
    }
}
