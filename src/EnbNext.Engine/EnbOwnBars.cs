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

    private const double Cell = 24, Gap = 2, Pad = 4, Arrow = 22;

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
        var last = SlotAt(11);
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
    private static readonly string[] s_bars = ["COMBAT_BAR", "EXPLORE_BAR", "TRADE_BAR"], s_names = ["Combat", "Exploration", "Trade"];
    internal static readonly EnbRgb[] Colours = [new(.35f, .9f, .9f), new(.45f, .6f, 1), new(.8f, .5f, 1)]; // those of the bars
    private static readonly byte*[] s_levels = [EnbInternedText.Intern("RPGInfo.CombatLevel"u8), EnbInternedText.Intern("RPGInfo.ExploreLevel"u8), EnbInternedText.Intern("RPGInfo.TradeLevel"u8)];
    private static readonly byte*[] s_parts = [EnbInternedText.Intern("RPGInfo.CombatExp"u8), EnbInternedText.Intern("RPGInfo.ExploreExp"u8), EnbInternedText.Intern("RPGInfo.TradeExp"u8)];

    public override string Name => "Experience";
    protected override EnbUiGroup Part => EnbUiGroup.CombatXp;
    protected override int Arrangement => BarArrangement | (ShowsPercent ? 0x100 : 0) | (ShowsValues ? 0x200 : 0);

    /// <summary>Next's options: what stands on the bars.</summary>
    public bool ShowsPercent, ShowsValues;

    private bool _isThere;
    private readonly int[] _levels = new int[3];
    private readonly float[] _values = new float[3];
    private int _debt;

    protected override bool Read()
    {
        var theirs = client();
        var tree = theirs?.GetSClient() is { } sclient ? sclient.PlayerTree12C0 : null;
        bool changed = Keep(ref _isThere, theirs is not null) | Keep(ref _debt, Find<int>(tree, EnbAuxDataNames.XPDebt));
        for (int i = 0; i < 3; i++)
        {
            float value = Find<float>(tree, s_parts[i]);
            changed |= Keep(ref _levels[i], Find<int>(tree, s_levels[i])) | Keep(ref _values[i], float.IsFinite(value) ? Math.Clamp(value, 0, 1) : 0);
        }
        return changed;
    }

    private static T Find<T>(EnbAuxDataObject* tree, byte* name) where T : unmanaged
    {
        if (tree == null) return default;
        EnbAuxDataName key = default;
        key.Construct(name);
        var found = EnbAuxDataTrees.FindValidValue<T>(tree, &key);
        return found == null ? default : found->Value;
    }

    private readonly char[] _text = new char[48];

    protected override void Put()
    {
        if (!_isThere) return;
        EnbUiRect left = SlotAt(0), right = SlotAt(11);
        var row = new EnbUiRect(left.X, right.Bottom + 4, right.Right - left.X, ExperienceRow);
        Bounds = Up(row);
        double third = (row.Width - 2 * Gap) / 3;
        for (int i = 0; i < 3; i++)
        {
            Group = s_groups[i];
            var part = row with { X = row.X + i * (third + Gap), Width = third };
            _levels[i].TryFormat(_text, out int length, default, CultureInfo.InvariantCulture);
            Say(_text.AsSpan(0, length), part with { Width = LevelRoom }, Colours[i], 12, 2);
            var bar = new EnbUiRect(part.X + LevelRoom + 3, part.Center.Y - Thick / 2, part.Width - LevelRoom - 3, Thick);
            Spot(Kind, i, part);
            if (Piece("tsi14a", s_bars[i], bar) is not { } gauge) continue;
            gauge.Filled = _values[i];
            if (ShowsPercent || ShowsValues) Say(OnTheBar(i, bar.Width), bar with { Y = part.Center.Y - ExperienceRow / 2, Height = ExperienceRow }, new(1, 1, 1), 9, 1, true);
        }
    }

    // What was earned and what is needed, the percentage, or both. Letters never get smaller: on a bar too short for it the numbers are short ones (12.3k, 4.56M), then without the percentage, and at last it is that alone. The tooltip has all of it.
    private ReadOnlySpan<char> OnTheBar(int i, double room)
    {
        if (ShowsValues && EnbNet7Progression.Step(_levels[i], _values[i]) is { } step)
            for (int way = 0; way < 3; way++)
            {
                bool isShort = way > 0, percent = ShowsPercent && way < 2;
                int length = 0;
                Write(step.Earned, ref length, " / ", isShort);
                Write(step.Required, ref length, percent ? " (" : "", isShort);
                if (percent) Write((int)Math.Floor(_values[i] * 100), ref length, "%)");
                if (Wide(_text.AsSpan(0, length), 9) + 1 <= room) return _text.AsSpan(0, length);
            }

        int alone = 0;
        Write((int)Math.Floor(_values[i] * 100), ref alone, "%");
        return _text.AsSpan(0, alone);
    }

    // A short number is cut, not rounded, so that what was earned never looks like more than it is.
    private void Write(int value, ref int length, string behind, bool isShort = false)
    {
        int digits;
        if (isShort && value >= 10_000)
        {
            bool millions = value >= 1_000_000;
            double unit = millions ? 1e6 : 1e3, parts = millions ? value < 10_000_000 ? 100 : 10 : value < 100_000 ? 10 : 1;
            (Math.Floor(value / unit * parts) / parts).TryFormat(_text.AsSpan(length), out digits, "0.##", CultureInfo.InvariantCulture);
            _text[length + digits++] = millions ? 'M' : 'k';
        }
        else value.TryFormat(_text.AsSpan(length), out digits, "N0", CultureInfo.InvariantCulture);
        length += digits;
        behind.CopyTo(_text.AsSpan(length));
        length += behind.Length;
    }

    // ---- what is said about them

    private string? _said;
    private (int Kind, int Level, float Value, int Debt) _saidOf;

    protected override string? Says(int part, int index)
    {
        if (part != Kind) return null;
        var of = (index, _levels[index], _values[index], _debt);
        if (_said is not null && _saidOf == of) return _said;
        _saidOf = of;
        int level = _levels[index];
        float value = _values[index];
        string text = $"{s_names[index]} level {level}\n";
        // The server says the part alone; how much a level needs is known (EnbNet7Progression).
        text += EnbNet7Progression.Step(level, value) is { } step
            ? $"{Number(step.Earned)} / {Number(step.Required)} XP ({Math.Floor(value * 100)}%)\n{Number(step.Required - step.Earned)} XP to level {level + 1}" : $"{value * 100:0}% to the next level";
        return _said = _debt > 0 ? text + "\n" + EnbModernMeasures.DebtLine(_debt) : text;
    }

    private static string Number(int value) => value.ToString("N0", CultureInfo.InvariantCulture);
}
