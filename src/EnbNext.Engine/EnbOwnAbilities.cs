using System.Numerics;
using System.Text;
using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Not in the original client: what a skill in the action bar can do, over its place after a right click: a row for each ability the player's level is enough for, and a click on one makes the shortcut stand for it. It goes a second after
/// the mouse has left it and its place, with a press elsewhere, and with Escape.</summary>
internal sealed unsafe class EnbOwnAbilities(EnbOwnDesk desk) : EnbOwnWindow(desk)
{
    internal const int Row = 1;
    private const uint Stays = 1000;

    private EnbOwnActionBar? _bar;
    private int _place, _level;
    private EnbSlotGadget? _gadget;
    private readonly List<int> _abilities = [];
    private uint _away, _seen;

    public override string Name => "Abilities";
    protected override bool EndsWithSector => true;
    protected internal override int Layer => OverAll;
    protected override object? About => _gadget;

    internal IReadOnlyList<int> Abilities => _abilities;

    private static int LevelOf(EnbSkillRender render) => render.Data08 is EnbSkillData data ? data.Skills50.GetLevel(render.Slot20) : 0;

    /// <summary>For what lies in that place. Shown for it already, it is made anew.</summary>
    public void Show(EnbOwnActionBar bar, int place, EnbSlotGadget gadget)
    {
        Close();
        if (gadget.Render64 is not EnbSkillRender { Slot20: not -1 } render) return;
        _level = LevelOf(render);
        _said = null; // what it says goes by the level too
        _abilities.Clear();
        foreach (var ability in EnbSkillAbilities.OfSkill(render.Slot20).Abilities) if (ability.MinLevel18 <= (uint)_level) _abilities.Add(ability.Id10);
        if (_abilities.Count == 0) return;
        (_bar, _place, _gadget, _away, _seen) = (bar, place, gadget, 0, Desk.Clock());
        Open();
    }

    protected override bool HasChanged()
    {
        uint now = Desk.Clock(), passed = unchecked(now - _seen);
        _seen = now;
        var at = Desk.Pointer;
        if (Contains(at)) _away = 0;
        else if (_bar?.PlaceAt(at) != _place) _away += passed;
        if (_away > Stays || Desk.Holder is { } holder && holder != this || _bar is not { IsOpen: true } bar || bar.ContentsOf(_place) != _gadget || _gadget?.Render64 is not EnbSkillRender render || LevelOf(render) != _level) _abilities.Clear();
        return _abilities.Count == 0;
    }

    internal override void Draw()
    {
        base.Draw();
        if (_abilities.Count == 0) Close();
    }

    protected override void Build()
    {
        if (_abilities.Count == 0 || _bar is null || Desk.Models["tsi01a_right", "SKILL"] is not { } panel || Desk.Models["tsi01a_circle", "SKILL00"] is not { } circle) return;
        double sx = Desk.Size.Width / 640, sy = Desk.Size.Height / 480, high = panel.Design.Height * sy;
        var place = Desk.Layout is { } layout ? layout.Placement(EnbUiGroup.ActionBar).Apply(_bar.SlotBounds(_place), Desk.Size) : _bar.SlotBounds(_place);
        // Upwards from the middle of its place, wholly on the screen.
        double x = Math.Clamp(place.Center.X, -circle.Design.X * sx, Desk.Size.Width - panel.Design.Right * sx);
        double y = Math.Max(-circle.Design.Y * sy, place.Y - (_abilities.Count - 1) * high - panel.Design.Bottom * sy);
        // The text begins beside the circle, as far from it as it ends before the edge.
        var words = Desk.Models["tsi01a_right", "TEXT"]?.Design ?? panel.Design;
        double left = Math.Max(words.X, circle.Design.Right + Math.Max(0, panel.Design.Right - words.Right));
        words = new(left, words.Y, Math.Max(0, words.Right - left), words.Height);
        Bounds = default;
        for (int i = 0; i < _abilities.Count; i++)
        {
            double row = y + i * high;
            EnbUiRect On(EnbUiRect r) => new(x + r.X * sx, row + r.Y * sy, r.Width * sx, r.Height * sy);
            EnbUiRect back = On(panel.Design), round = On(circle.Design), whole = back.Union(round);
            Model(panel, back).Lit = Hover == (Row, i);
            Words(NameOf(_abilities[i]), On(words));
            Model(circle, round);
            var colour = Vector3.One;
            if (EnbSkillAbilities.GetIcon(_abilities[i], ref colour) is { } icon)
            {
                Icon(icon, round, new(colour.X, colour.Y, colour.Z));
                icon.ReleaseRef();
            }
            Place(Row, i, whole with { Y = back.Y, Height = back.Height });
            Bounds = i == 0 ? whole : Bounds.Union(whole);
        }
    }

    private static string NameOf(int ability) => Encoding.Latin1.GetString(EnbSkillAbilities.Get(ability).Name00.Span);

    private void Words(string text, EnbUiRect area)
    {
        double size = 12 * Math.Max(1, Desk.Size.Height / 760), line = size * 1.2, y = area.Y;
        while (text.Length > 0)
        {
            int length = text.Length;
            while (length > 1 && Measure(text.AsSpan(0, length), size) > area.Width) length--;
            if (length < text.Length && text.LastIndexOf(' ', length) is int space && space > 0) length = space;
            Text(text.AsSpan(0, length), new(area.X, y, area.Width, line), new(1, 1, 1), size);
            text = text[length..].TrimStart();
            y += line;
        }
    }

    // What an ability does, in the client's words.
    private int _saidOf = -1;
    private string? _said;

    protected override string? Says(int part, int index)
    {
        if (part != Row || (uint)index >= (uint)_abilities.Count) return null;
        if (_said is not null && _saidOf == _abilities[index]) return _said;
        _saidOf = _abilities[index];
        EnbHeapString text = default;
        text.Construct();
        EnbSkillAbilities.Describe(ref text, _saidOf, false, (uint)_level);
        _said = EnbGadget.LocalizedText("UI_SKILL_INFO\0"u8, "ABILITY\0"u8, new EnbTooltipArgument(text.CStr())).Replace("\\n", "\n", StringComparison.Ordinal);
        text.Destruct();
        return _said;
    }

    protected override void Click(int part, int index, bool right)
    {
        if (part != Row || right || (uint)index >= (uint)_abilities.Count || _gadget is not { Render64: EnbSkillRender render } gadget) return;
        int ability = _abilities[index];
        Close();
        render.SetAbility(ability, true);
        if (gadget.Listener60 is EnbSlotWindow { Shortcuts84: EnbShortcutSection shortcuts }) shortcuts.SaveNow();
    }

    protected override void Closed()
    {
        (_bar, _gadget) = (null, null);
        _abilities.Clear();
    }
}
