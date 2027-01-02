using System.Globalization;
using EnbNext.Assets;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Not in the original client: the buttons beside the action bar: the last target, the next one, and Follow, which is there always and works while the target can be followed. They do what the client's scanner does, which stays as it is behind them.</summary>
internal sealed unsafe class EnbOwnTargetButtons(EnbOwnDesk desk, Func<IEnbInterfaceClient?> client, Func<EnbScannerWindow?> scanner) : EnbOwnHud(desk)
{
    internal const int Previous = 1, Following = 2, Follow = 3;

    internal const double Cell = 24;
    private const double Gap = 2, Pad = 4, Arrow = 22;

    /// <summary>So far from the end of the slots its last one reaches.</summary>
    internal const double Reach = 8 + Pad + 3 * Cell + 2 * Gap;

    public override string Name => "TargetButtons";
    protected override EnbUiGroup Part => EnbUiGroup.TargetButtons;
    protected override int Arrangement => BarArrangement;

    private bool _isThere;
    private uint _verb;

    private ReadOnlySpan<EnbVerbButton> Verbs => scanner()?.Verbs19C is { } verbs ? verbs.Buttons : default;

    private EnbVerbButton? Offered
    {
        get
        {
            foreach (var button in Verbs) if ((button.Verb64 & EnbVerbs.KindMask) == EnbVerbs.Follow) return button;
            return null;
        }
    }

    protected override bool Read()
        => Keep(ref _isThere, client() is { } theirs && theirs.View1350 is not EnbStationView) | Keep(ref _verb, Offered?.Verb64 ?? 0);

    private static EnbUiRect Map(EnbUiRect design, EnbUiRect housing, EnbUiRect target)
    {
        double sx = target.Width / housing.Width, sy = target.Height / housing.Height;
        return new(target.X + (design.X - housing.X) * sx, target.Y + (design.Y - housing.Y) * sy, design.Width * sx, design.Height * sy);
    }

    protected override void Put()
    {
        if (!_isThere) return;
        var last = HasOneBank ? BankAt(1) : SlotAt(11);
        var first = new EnbUiRect(last.Right + 8 + Pad, last.Center.Y - Cell / 2, Cell, Cell);
        Bounds = Up(new(last.Right + 8, first.Y - Pad, 3 * Cell + 2 * Gap + 2 * Pad, Cell + 2 * Pad));
        PutArrow(Previous, first, "PREV_TARGET", "LEFT");
        PutArrow(Following, first with { X = first.X + Cell + Gap }, "NEXT_TARGET", "RIGHT");
        var cell = first with { X = first.X + 2 * (Cell + Gap) };
        if (Desk.Models["vb_follow"] is { } art)
        {
            var model = Model(art, Up(cell));
            bool held = Held == (Follow, 0) && PressedButton == 1 && _overHeld;
            bool can = _verb != 0 && (_verb & ~EnbVerbs.KindMask) == 0;
            if (!can || held) model.Colour = EnbOwnModel.Dim;
            model.Lit = can && (Hover == (Follow, 0) || held);
        }
        Spot(Follow, 0, cell);
    }

    // Only the arrow: the plate of the scanner's button has the lines of its panel on it.
    private void PutArrow(int part, EnbUiRect cell, string plate, string arrow)
    {
        if (Desk.Models["tsi08a", plate] is { } housing && Desk.Models["tsi08a", arrow] is { } art)
            Model(art, Up(Map(art.Design, housing.Design, new(cell.Center.X - Arrow / 2, cell.Center.Y - Arrow / 2, Arrow, Arrow)))).Lit = Hover == (part, 0);
        Spot(part, 0, cell);
    }

    // ---- what is said about them

    private string? _said, _follow;
    private (int Part, int Count) _saidOf;

    protected override string? Says(int part, int index)
    {
        if (part is Previous or Following)
        {
            // As the scanner says it: with the number of those there are.
            var of = (part, client()?.GetSClient()?.RadarCount1354 ?? 0);
            if (_said is not null && _saidOf == of) return _said;
            _saidOf = of;
            return _said = EnbGadget.LocalizedText("UI_SCAN\0"u8, part == Previous ? "PREV_TARGET\0"u8 : "NEXT_TARGET\0"u8, of.Item2);
        }
        if (part != Follow) return null;
        _follow ??= "";
        if (Offered is { } button && button.GetTooltip() != null) Keep(ref _follow, EnbGadget.TextOf(button.GetTooltip()));
        else
        {
            Span<byte> room = stackalloc byte[EnbVerbs.TextSize];
            // The word of the verb alone, as its button has it.
            if (_followAlone is null) fixed (byte* text = EnbVerbs.Format(room, EnbVerbs.Follow)) _followAlone = EnbGadget.LocalizedText("UI_VERB\0"u8, "STRING\0"u8, new EnbTooltipArgument(text));
            _follow = _followAlone;
        }
        return _follow;
    }

    private string? _followAlone;

    // ---- what is done with them

    private uint _pressed;
    private bool _overHeld;

    protected override void Down(int part, int index, bool right)
    {
        _overHeld = false;
        if (right) return;
        if (part is Previous or Following)
        {
            // With the press, of the kind that was chosen last.
            Desk.Sound?.Invoke("ButtonClick02.wav");
            client()?.GetSClient()?.SelectTarget12A4(part == Following, true);
        }
        else if (part == Follow) (_pressed, _overHeld) = (_verb, true);
    }

    protected override void Dragged(int part, int index, EnbUiPoint from, EnbUiPoint to)
    {
        if (part != Follow) return;
        bool over = IsOver(part, index, to);
        if (over == _overHeld) return;
        _overHeld = over;
        Dirty();
    }

    protected override void Click(int part, int index, bool right)
    {
        if (right || part != Follow || _verb == 0 || _verb != _pressed || (_verb & ~EnbVerbs.KindMask) != 0) return;
        scanner()?.Verbs19C?.OnAction((int)_verb);
    }
}

/// <summary>Not in the original client: what the player has learned, of fight, exploration and trade: the level and how far it is to the next one, in a row under the action bar; each stands on its own where the player puts it.</summary>
internal sealed unsafe class EnbOwnExperience(EnbOwnDesk desk, Func<IEnbInterfaceClient?> client) : EnbOwnHud(desk)
{
    internal const int Kind = 1;

    private const double Thick = 6, Gap = 8, LevelRoom = 20;

    private static readonly EnbUiGroup[] s_groups = [EnbUiGroup.CombatXp, EnbUiGroup.ExploreXp, EnbUiGroup.TradeXp];
    internal static EnbRgb[] Colours => EnbOwnLearned.Colours;

    public override string Name => "Experience";
    protected override EnbUiGroup Part => EnbUiGroup.CombatXp;
    protected override bool HasParts => true;
    protected override int Arrangement => BarArrangement | (ShowsPercent ? 0x100 : 0) | (ShowsValues ? 0x200 : 0);

    /// <summary>Next's options: what stands on the bars.</summary>
    public bool ShowsPercent, ShowsValues;

    private bool _isThere;
    private readonly EnbOwnLearned _learned = new();

    protected override bool Read()
    {
        var theirs = client();
        var tree = theirs?.GetSClient() is { } sclient ? sclient.PlayerTree12C0 : null;
        return Keep(ref _isThere, theirs is not null) | _learned.Read(tree);
    }

    private readonly char[] _text = new char[12];

    protected override void Put()
    {
        if (!_isThere) return;
        EnbUiRect left = SlotAt(0), right = SlotAt(11);
        var row = new EnbUiRect(left.X, right.Bottom + 4, right.Right - left.X, ExperienceRow);
        if (IsHalved && !HasOneBank)
        {
            // As long as under one row of twelve.
            const double Whole = 12 * Slot + 11 * SlotGap;
            row = row with { X = (Room.Width - Whole) / 2, Width = Whole };
        }

        Bounds = Up(row);
        double third = (row.Width - 2 * Gap) / 3;
        for (int i = 0; i < 3; i++)
        {
            Group = s_groups[i];
            var part = row with { X = row.X + i * (third + Gap), Width = third };
            _learned.Levels[i].TryFormat(_text, out int length, default, CultureInfo.InvariantCulture);
            Say(_text.AsSpan(0, length), part with { Width = LevelRoom }, Colours[i], 12, 2);
            var bar = new EnbUiRect(part.X + LevelRoom + 3, part.Center.Y - Thick / 2, part.Width - LevelRoom - 3, Thick);
            Spot(Kind, i, part);
            if (_learned.Put(this, i, Up(bar)) && (ShowsPercent || ShowsValues)) Say(_learned.OnTheBar(this, i, bar.Width * Zoom, 9 * Zoom, ShowsPercent, ShowsValues), bar with { Y = part.Center.Y - ExperienceRow / 2, Height = ExperienceRow }, new(1, 1, 1), 9, 1, true);
        }
    }

    // ---- what is said about them

    protected override string? Says(int part, int index) => part == Kind ? _learned.Tip(index) : null;
}
