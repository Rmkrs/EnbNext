using System.Numerics;
using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Not in the original client: Edit mode on the ported client, in both interfaces. It lies over everything while it is open and has the mouse and all keys. What it does is in (<see cref="EnbUiLayoutEditor"/>); here is what that asks of this client, and the
/// picture, on the art of retail's quit menu.</summary>
internal sealed partial class EnbOwnLayoutEditor : EnbOwnRetailWindow, IEnbLayoutEdited, IDisposable
{
    private const string Art = "opt02a", Click_ = "Roll_Select02b.wav";
    private const int Screen = 1;
    private static readonly EnbRgb s_word = new(1, 1, 1), s_lit = new(1, 1, .3f), s_heading = new(.3f, 1, .3f), s_off = new(.45f, .45f, .45f);
    private static readonly Vector3 s_dim = new(.25f), s_down = new(.35f);

    private readonly EnbUiLayoutProfiles _layout;
    private readonly Func<EnbSClient> _client;
    private readonly Func<EnbQualityOfLifeOptions> _options;
    private readonly Func<bool>? _rate;
    private readonly EnbUiLayoutEditor _editor;
    private readonly List<EnbOwnRetailText> _words = [];
    private readonly EnbOwnRetailText _ruler = new("FONT_SMALL");
    private readonly List<(EnbUiGroup Part, EnbUiRect Bounds)> _closed = [], _was = [];
    private readonly Dictionary<EnbUiGroup, EnbUiRect> _found = [];
    private readonly Action<EnbUiLayoutEditor.Piece> _put;
    private readonly Action<Vector4, uint> _fill;
    private readonly Action _ask;
    private int _word;
    private string? _question;
    private int _answer;
    private bool _docked;

    public EnbOwnLayoutEditor(EnbOwnDesk desk, EnbUiLayoutProfiles layout, Func<EnbSClient> client, Func<EnbQualityOfLifeOptions> options, Func<bool>? rate = null) : base(desk)
    {
        (_layout, _client, _options, _rate) = (layout, client, options, rate);
        _editor = new(this);
        (_put, _fill, _ask) = (Put, Fill, Ask);
    }

    /// <summary>The logic.</summary>
    internal EnbUiLayoutEditor Editor => _editor;

    public override string Name => "Edit mode";
    protected internal override int Layer => OverEverything;
    protected override bool ClosesWithEscape => false;

    /// <summary>"Edit mode" was pressed, in the quit menu of either interface. False: it is open already, or cannot be.</summary>
    public bool Begin()
    {
        if (IsOpen || _layout.Editing) return false;
        Desk.Type(null);
        Desk.LeftTheFront(); // no menu stays open beneath
        _docked = _layout.Docked;
        _editor.Begin();
        if (Open()) return true;
        _editor.Cancel();
        return false;
    }

    /// <summary>Once a frame, behind <see cref="EnbUiLayoutProfiles.SetContext"/>.</summary>
    public void Step()
    {
        if (!IsOpen)
        {
            // It was shut by a fault: what was not saved is as before.
            if (!_layout.Editing) return;
            _editor.Cancel();
            Desk.RepeatKeys(false);
            return;
        }

        if (_docked != _layout.Docked)
        {
            _docked = _layout.Docked;
            _editor.CancelDrag();
        }

        _editor.Refresh();
        Desk.RepeatKeys(_editor.Naming != 0); // a name is typed
        if (!_layout.Editing) Close();
    }

    /// <summary>Another program came to the front: what is dragged stays where it is.</summary>
    public void LeftTheFront()
    {
        if (IsOpen) _editor.CancelDrag();
    }

    protected override void Closed()
    {
        _question = null;
        Desk.RepeatKeys(false);
    }

    /// <summary>The client loads the next sector: what is dragged stays where it is, and what he has done is there behind it.</summary>
    internal override void Rest(bool first)
    {
        base.Rest(first);
        if (first) _editor.CancelDrag();
    }

    /// <summary>The session ends: what was not saved is not kept.</summary>
    public void Dispose()
    {
        if (_layout.Editing) _editor.Cancel();
        foreach (var word in _words) word.Dispose();
        _words.Clear();
        _ruler.Dispose();
    }

    // ---- what the editor asks

    public EnbUiLayoutProfiles Layout => _layout;
    public bool ModernUi => _options().ModernUi;
    public bool HasFixedTooltip => _options().FixedTooltips;
    public bool HasFrameRate => _rate?.Invoke() == true;
    public bool HasClock => _options().Clock;
    public bool HasStopwatch => _options().Stopwatch;
    public bool ScalesWindows => true;

    public void Open(Action<EnbUiGroup> found)
    {
        LookAtClient((part, _) =>
        {
            // What is only there in the other interface is no part of this one.
            if (_editor.Lists(part)) found(part);
        });
    }

    public void Look(Action<EnbUiGroup, EnbUiRect> found)
    {
        _found.Clear();
        LookAtClient(_union ??= (part, bounds) => _found[part] = _found.TryGetValue(part, out var was) ? was.Union(bounds) : bounds);
        // What is not open stands as a sample where it usually is, so that it can be moved and scaled too.
        _was.Clear();
        _was.AddRange(_closed);
        _closed.Clear();
        foreach (var part in _editor.Elements)
        {
            if (!_layout.Visible(part)) continue;
            // One of which hardly anything is there (a group with nobody in it) counts as not open.
            if (_found.TryGetValue(part, out var there) && there.Width >= Least && there.Height >= Least)
            {
                found(part, there);
                continue;
            }

            var usual = part == EnbUiGroup.Tooltip ? EnbTooltipPlace.DefaultArea(_layout.Size) : SampleAt(part) ?? Usual(part, _layout.Size, Desk.Unit, Desk.Zoom);
            _closed.Add((part, usual));
            found(part, usual);
        }

        if (!System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_was).SequenceEqual(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_closed))) Dirty();
    }

    private const double Least = 10;
    private Action<EnbUiGroup, EnbUiRect>? _union;

    private void LookAtClient(Action<EnbUiGroup, EnbUiRect> found)
    {
        Desk.LookAtParts(found);
        if (_client().ActiveView1350 is EnbUiView view) EnbOwnClassicLayout.Look(view, _layout.Size, found);
    }

    void IEnbLayoutEdited.Click() => Desk.Sound?.Invoke(Click_);

    /// <summary>Where a part usually stands while it is not there: those of retail in the units of its 640 x 480 screen, those of the Modern UI in their own.</summary>
    internal static EnbUiRect Usual(EnbUiGroup part, EnbUiSize screen, double unit, double zoom)
    {
        double kx = screen.Width / 640, ky = screen.Height / 480;
        EnbUiRect Retail(double x, double y, double wide, double high) => new(x * kx, y * ky, wide * kx, high * ky);
        double w = screen.Width / zoom, h = screen.Height / zoom;
        EnbUiRect Bar(double x, double y, double wide, double high) => new(x * zoom, y * zoom, wide * zoom, high * zoom);
        EnbUiRect Window(double wide, double high) => new(Math.Max(0, (screen.Width - wide * unit) / 2), Math.Max(0, (screen.Height - high * unit) / 2), Math.Min(screen.Width, wide * unit), Math.Min(screen.Height, high * unit));
        return part switch
        {
            EnbUiGroup.Cockpit => Retail(149, 387, 343, 85),
            EnbUiGroup.Buffs => Retail(500, 4, 136, 30),
            EnbUiGroup.Scanner => Retail(494, 309, 146, 171),
            EnbUiGroup.Target => Retail(480, 340, 80, 80),
            EnbUiGroup.Chat => Retail(11, 10, 497, 99),
            EnbUiGroup.Group => Retail(524, 102, 105, 194),
            EnbUiGroup.Utility => ModernBar(),
            EnbUiGroup.Loot => Retail(400, 120, 200, 180),
            EnbUiGroup.Multibox => Retail(4, 310, 120, 80),
            EnbUiGroup.DamageMeter => new(16, screen.Height * .35, 260 * unit, 150 * unit),
            EnbUiGroup.PlayerFrame => Bar(w / 2 - 330, h - 210, 230, 64),
            EnbUiGroup.TargetFrame => Bar(w / 2 + 100, h - 210, 230, 64),
            EnbUiGroup.ActionBar => Bar((w - 548) / 2, h - 82, 548, 42),
            EnbUiGroup.Engine => Bar((w - 548) / 2 - 90, h - 100, 80, 80),
            EnbUiGroup.TargetButtons => Bar((w + 548) / 2 + 10, h - 100, 80, 80),
            EnbUiGroup.CombatXp => Bar((w - 548) / 2, h - 34, 176, 12),
            EnbUiGroup.ExploreXp => Bar((w - 176) / 2, h - 34, 176, 12),
            EnbUiGroup.TradeXp => Bar((w + 548) / 2 - 176, h - 34, 176, 12),
            EnbUiGroup.ModernGroup => Bar(10, 150, 170, 220),
            EnbUiGroup.ModernSkills or EnbUiGroup.ModernInventory or EnbUiGroup.ModernEquipment or EnbUiGroup.ModernMissions or EnbUiGroup.ModernFactions or EnbUiGroup.ModernCommands => Window(560, 460),
            EnbUiGroup.ModernItems => Window(900, 640),
            EnbUiGroup.FrameRate => Bar(w * EnbModernMeasures.GutterDesign / 640 + 3, h * EnbModernMeasures.GutterDesign / 480 + 2, 110, 14),
            EnbUiGroup.Clock => Bar(w - 110, h * .08, 90, 26),
            EnbUiGroup.Stopwatch => Bar(w - 150, h * .142, 130, 26),
            EnbUiGroup.ModernLog => Window(580, 432),
            EnbUiGroup.ModernLocal => AtTheRight(Window(380, 412), .18),
            EnbUiGroup.ModernMusic => AtTheRight(Window(460, 620), .12),
            EnbUiGroup.Cargo => Retail(0, 122, 126, 233),
            EnbUiGroup.Equipment => Retail(146, 108, 346, 288),
            EnbUiGroup.Character => Retail(11, 113, 161, 285),
            EnbUiGroup.Map => Retail(10, 110, 369, 284),
            EnbUiGroup.Friends or EnbUiGroup.Guild => Retail(103, 143, 435, 195),
            EnbUiGroup.GroupFinder => Retail(195, 112, 249, 134),
            _ => Retail(169, 112, 305, 158),
        };

        EnbUiRect AtTheRight(EnbUiRect r, double down) => r with { X = Math.Max(0, screen.Width - r.Width - 12 * unit), Y = Math.Min(screen.Height * down, screen.Height - r.Height) };
        EnbUiRect ModernBar() => Bar(w - 330, h - 30, 320, 26);
    }

    // ---- the question about a profile

    private double QuestionUnit => _editor.Unit;
    private EnbUiRect QuestionBounds => new((_layout.Size.Width - 360 * QuestionUnit) / 2, (_layout.Size.Height - 120 * QuestionUnit) / 2, 360 * QuestionUnit, 120 * QuestionUnit);

    private EnbUiRect Answer(int which)
    {
        var r = QuestionBounds;
        double u = QuestionUnit;
        return new(which == 1 ? r.X + 24 * u : r.Right - 144 * u, r.Bottom - 54 * u, 120 * u, 34 * u);
    }

    /// <summary>Where the question has its two answers.</summary>
    internal (EnbUiRect Yes, EnbUiRect No) QuestionPlaces => (Answer(1), Answer(2));

    public void AskDelete(string profile) => (_question, _answer) = ("Delete profile \"" + profile + "\"?", 0);
    public void RetireDelete() => _answer = 0;
    public void CloseDelete() => _question = null;

    public void DeleteInput(EnbUiPoint point, ushort code, ushort modifiers, bool down)
    {
        if (code != 1 || _question is null) return;
        int on = Answer(1).Contains(point) ? 1 : Answer(2).Contains(point) ? 2 : 0;
        if (down)
        {
            _answer = on;
            return;
        }

        int before = _answer;
        _answer = 0;
        if (on == 0 || on != before) return;
        Desk.Sound?.Invoke(Click_);
        _editor.AnswerDelete(on == 1);
    }

    // ---- the mouse and the keys: all of them are its own while it is open

    internal override bool Contains(EnbUiPoint point) => true;

    internal override void Pressed(ushort button, EnbUiPoint point, ushort flags)
    {
        Dirty();
        if (button != 1) return;
        _editor.BypassSnap = (flags & 0x100) != 0;
        _editor.Press(point);
    }

    internal override void Released(ushort button, EnbUiPoint point)
    {
        Dirty();
        if (button == 1) _editor.Release(point);
    }

    internal override void Wheeled(int by, EnbUiPoint point)
    {
        Dirty();
        _editor.Wheel(by);
    }

    protected internal override bool Key(in EnbInputEvent e)
    {
        Dirty();
        if (e.Key == 0x1B) _editor.Escape();
        else if (_editor.ConfirmDelete)
        {
            // Alt+Y and Alt+N, the keys of [YES_NO] in dialogbox.ini.
            if ((e.Flags & 0x1700) != 0x400 || e.Key is not ('Y' or 'N')) return true;
            Desk.Sound?.Invoke(Click_);
            _editor.AnswerDelete(e.Key == 'Y');
        }
        else if (_editor.Naming != 0)
        {
            if (EnbClipboard.IsPaste(in e)) EnbClipboard.Read(letter => _editor.Type(((char)letter).ToString()));
            else if (e.Key == 8) _editor.Backspace();
            else if (e.Key == 0x0D) _editor.AcceptName();
            else if (e.Key == 'A' && (e.Flags & 0x600) == 0x200) _editor.ClearName();
            else if (e.Key < 0x100 && ((e.Flags & 0x600) is 0 or 0x600) && (char)EnbInputHandlers.ToCharacter(in e) is >= ' ' and var letter) _editor.Type(letter.ToString());
        }

        return true;
    }

    private EnbUiPoint _at = new(double.NaN, double.NaN);
    private int _seen = -1;
    private bool _once;

    protected override bool HasChanged()
    {
        if (!_layout.Editing) return false;
        // The parts of the interface take a new option behind the editor, in the same frame: their edges are right one frame later.
        bool changed = _once;
        _once = false;
        var now = Desk.Pointer;
        if (now != _at)
        {
            _at = now;
            _editor.BypassSnap = EnbInputHandlers.KeyboardQuery(0x10, 0);
            _editor.Move(now);
            changed = true;
        }

        if (_seen != _layout.Revision)
        {
            _seen = _layout.Revision;
            changed = _once = true;
        }

        return changed;
    }

    protected override string? Says(int part, int index) => _editor.Tip();

    // ---- the picture

    protected override void Build()
    {
        if (!_layout.Editing) return;
        var size = _layout.Size;
        Bounds = new(0, 0, size.Width, size.Height);
        Place(Screen, 0, Bounds);
        _word = 0;
        if (_ruler.Set("Group Finder")) _editor.Unit = Math.Min(Math.Max(1, Math.Max(Units(_ruler.Width) / 128, Units(_ruler.Height) / 24)), Math.Min((size.Width - 16) / 700, (size.Height - 48) / 640));
        _editor.DisplayScale = Desk.Scale;
        foreach (var (part, bounds) in _closed)
        {
            Group = part;
            if (PutSample(part, bounds)) continue;
            Frame(EnbOwnFrameKind.Window, bounds);
            Write(EnbUiLayoutEditor.ElementName(part), bounds, s_word, false);
        }

        Group = EnbUiGroup.None;
        _editor.Lines(Desk.Dx8.DisplayWidth, Desk.Dx8.DisplayHeight, Desk.Scale, QuestionBounds, _fill);
        _editor.Lay(_put, _ask);
    }

    // 0xAARRGGBB, in pixels.
    private void Fill(Vector4 r, uint colour)
    {
        double scale = Desk.Scale;
        Picture(EnbModernIcons.Fill(new((colour >> 16 & 255) / 255f, (colour >> 8 & 255) / 255f, (colour & 255) / 255f), (byte)(colour >> 24)), new(r.X / scale, r.Y / scale, (r.Z - r.X) / scale, (r.W - r.Y) / scale));
    }

    private void Put(EnbUiLayoutEditor.Piece p)
    {
        if (p.Slider is { } level)
        {
            // As the sliders of the Modern UI, whose windows alone have one here.
            double thumb = _editor.Thumb, high = p.Bounds.Height;
            Picture(EnbModernIcons.Fill(new(.03f, .05f, .12f), 255), p.Bounds with { Y = p.Bounds.Y + high * .3, Height = high * .4 });
            Picture(EnbModernIcons.Fill(new(.5f, .65f, .95f), 255), p.Bounds with { X = p.Bounds.X + (p.Bounds.Width - thumb) * level, Width = thumb });
            return;
        }

        // A plate with a label only is a label.
        if ((p.Button || p.Label.Length == 0) && Desk.Models[Art, p.Button ? "BTTN02" : "FRAME"] is { } art)
        {
            var model = Model(art, p.Bounds);
            model.Lit = p.Enabled && p.Hover && !p.Pressed;
            model.Colour = !p.Enabled ? s_dim : p.Pressed ? s_down : null;
        }

        if (p.Label.Length > 0) Write(p.Label, p.Bounds, !p.Enabled ? s_off : p.Heading ? s_heading : p.Hover || p.Pressed ? s_lit : s_word, p.Ellipsis);
    }

    private void Ask()
    {
        if (_question is not { } question) return;
        var r = QuestionBounds;
        double u = QuestionUnit;
        Put(new(r, "", false, false, false, false, true, false));
        Put(new(new(r.X + 24 * u, r.Y + 20 * u, r.Width - 48 * u, 34 * u), question, false, false, false, false, true, true));
        for (int i = 1; i <= 2; i++)
        {
            var at = Answer(i);
            bool over = at.Contains(_editor.Pointer);
            Put(new(at, i == 1 ? "Yes" : "No", true, false, over, _answer == i && over, true, false));
        }
    }

    // In the middle of its plate; what is too long is made smaller, or ends with dots.
    private void Write(string text, EnbUiRect bounds, EnbRgb colour, bool ellipsis)
    {
        if (_word == _words.Count) _words.Add(new("FONT_SMALL"));
        var word = _words[_word++];
        double room = Math.Max(1, bounds.Width - 16);
        if (!word.Set(text)) return;
        if (ellipsis && Units(word.Width) > room)
        {
            int length = text.Length;
            while (length > 0 && Units(word.Width) > room) word.Set(text.AsSpan(0, --length).ToString() + "...");
        }

        double fit = Math.Min(1, Math.Min(room / Units(word.Width), Math.Max(1, bounds.Height - 2) / Units(word.Height)));
        PutText(word, bounds.Center.X - Units(word.Width) * fit / 2, bounds.Center.Y - Units(word.Height) * fit / 2, colour, fit);
    }
}
