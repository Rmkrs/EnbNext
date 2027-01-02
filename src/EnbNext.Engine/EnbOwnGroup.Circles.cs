using EnbNext.Assets;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What the player's other clients in his group have in their shortcuts, and which of them he has put beside their names. The host has it (NextMultibox).</summary>
public interface IEnbNextCircles
{
    /// <summary>The player's option: so many circles beside each, 0 to 12.</summary>
    int Count { get; }

    /// <summary>The same array as long as nothing of it is another.</summary>
    EnbRemoteShortcutMember[] Members { get; }

    /// <summary>That place of that character comes into the circle, -1 takes it out.</summary>
    void Bind(string key, int circle, int place);

    /// <summary>That character presses what lies in this place of his.</summary>
    void Ask(uint avatar, int place);
}

// The circles beside the rows (second part).
internal sealed unsafe partial class EnbOwnGroup
{
    internal const int Circle = 6, Most = 12;

    /// <summary>Null: the player has no other clients.</summary>
    public Func<IEnbNextCircles?>? Circles { get; set; }

    private readonly EnbOwnCircleChoice _choice = new(desk);
    private EnbRemoteShortcutMember[] _others = [];
    private int _circles;
    private double _retailHigh;
    private EnbUiPlacement _placed = EnbUiPlacement.Identity;

    internal EnbOwnCircleChoice Choice => _choice;

    // Only the leader has them, and only in space.
    private bool ReadCircles(EnbSClient? theirs)
    {
        var circles = Circles?.Invoke();
        int count = circles is null || _count == 0 || _inStation || theirs?.IsGroupLeader() != true ? 0 : Math.Clamp(circles.Count, 0, Most);
        var others = count == 0 ? [] : circles!.Members;
        bool changed = Keep(ref _circles, count) | Keep(ref _placed, Desk.Layout?.Placement(Part) ?? EnbUiPlacement.Identity) | !ReferenceEquals(others, _others) && (others.Length | _others.Length) != 0;
        _others = others;
        return changed;
    }

    internal static EnbRemoteShortcutMember? OtherOf(EnbRemoteShortcutMember[] others, uint avatar)
    {
        foreach (var other in others) if (other.Avatar == avatar) return other;
        return null;
    }

    internal static EnbRemoteShortcut? Bound(EnbRemoteShortcutMember other, int circle)
    {
        if (circle >= other.Bindings.Length) return null;
        foreach (var one in other.Slots) if (one.Slot == other.Bindings[circle]) return one;
        return null;
    }

    // As large as beside the client's own row, and on the side of the middle of the screen; they stand where the row was put, and are no part of what the player moves.
    private void PutCircles(int i, EnbUiRect box)
    {
        if (_circles == 0 || _all[i].Id == 0 || OtherOf(_others, _all[i].Id) is not { } other || Desk.Models["tsi01a_short", "BTTN_0_00"] is not { } button) return;
        Group = EnbUiGroup.None;
        var placed = _placed.Apply(Up(box), Desk.Size);
        for (int c = 0; c < _circles; c++)
        {
            var r = CircleBeside(placed, _circles, c);
            var one = Bound(other, c);
            PutCircle(this, Desk, _icons, button, r, one, other.Here, other.Here && Hover == (Circle, i * Most + c), false);
            Place(Circle, i * Most + c, r, !other.Here ? _away.Of(other) : one is null ? "Right-click to choose a shortcut slot." : one.Tooltip);
        }
        Group = Part;
    }

    /// <summary>Where one of so many circles stands beside a row that lies there on the screen.</summary>
    internal EnbUiRect CircleBeside(EnbUiRect placed, int circles, int c)
    {
        double across = Desk.Size.Width / 640, down = Desk.Size.Height / 480;
        var row = new EnbUiRect(placed.X / across, placed.Y / down, placed.Width / across, placed.Height / down);
        if (_retailHigh > row.Height) row = new(row.X, row.Center.Y - _retailHigh / 2, row.Width, _retailHigh);
        return CircleAt(row, circles, c, row.Center.X < 320, Desk.Size);
    }

    /// <summary>Where one of so many circles stands beside a row (a place on a screen of 640 x 480): in one line, or in two from the seventh on.</summary>
    internal static EnbUiRect CircleAt(EnbUiRect row, int circles, int c, bool onItsRight, EnbUiSize screen)
    {
        double across = screen.Width / 640, down = screen.Height / 480;
        int rows = circles > 6 ? 2 : 1, columns = Math.Min(circles, 6);
        double gap = rows == 1 ? .5 : 1, size = rows == 1 ? Math.Min(16, row.Height * .64) : Math.Min(20, (row.Height - gap) / 2), step = size + gap;
        double left = onItsRight ? row.Right + 2 : row.X - 2 - (columns * step - gap), top = row.Center.Y - (rows * step - gap) / 2;
        return new((left + c % 6 * step) * across, (top + c / 6 * step) * down, size * across, size * down);
    }

    private readonly EnbOwnCircleIcons _icons = new();
    private readonly EnbOwnAway _away = new();

    /// <summary>One circle with what lies in it and how that is.</summary>
    internal static void PutCircle(EnbOwnWindow window, EnbOwnDesk desk, EnbOwnCircleIcons icons, EnbOwnModelArt button, EnbUiRect r, EnbRemoteShortcut? one, bool here, bool lit, bool choosing)
    {
        var circle = window.Model(button, r);
        circle.Lit = lit;
        if (!here && !choosing) circle.Colour = EnbOwnModel.Dim;
        if (one is null) return;
        var models = desk.Models;
        if (one.Icon is { } name && icons[name] is { } texture)
        {
            double inset = Math.Min(2 * desk.Size.Width / 640, r.Width * .1), low = Math.Min(2 * desk.Size.Height / 480, r.Height * .1);
            var colour = new EnbRgb(one.Red, one.Green, one.Blue);
            window.Icon(texture, new(r.X + inset, r.Y + low, r.Width - 2 * inset, r.Height - 2 * low), colour == new EnbRgb(1, 1, 1) ? null : colour, brightness: here && one.Usable ? 1 : .35f);
        }
        if (!here || models["itemon"] is not { } light) return;
        if (one.Active) window.Model(light, r).Runs = true;
        if (one.RangeFrame >= 0 && models["if_targ"] is { } ring)
        {
            var model = window.Model(ring, EnbOwnActionBar.Map(ring.Design, light.Design, r));
            (model.Runs, model.Range) = (true, (one.RangeFrame, one.RangeAngle));
        }
        if (one.Cooling && models["item_timer"] is { } timer) window.Model(timer, EnbOwnActionBar.Map(timer.Design, light.Design, r)).Runs = true;
    }

    private void ClickCircle(int index, bool right)
    {
        var (i, c) = (index / Most, index % Most);
        if ((uint)i >= (uint)_count || c >= _circles || Circles?.Invoke() is not { } circles || OtherOf(_others, _all[i].Id) is not { } other) return;
        if (right) _choice.Ask(circles, other, c, PressPoint);
        else if (other.Here && Bound(other, c) is { Usable: true } one) circles.Ask(other.Avatar, one.Slot);
    }

    protected override void Closed()
    {
        _icons.Release();
        _choice.Close();
        base.Closed();
    }

}

/// <summary>Why the shortcuts of one who is not here cannot be used, made once: his client is gone, or he is somewhere else.</summary>
internal sealed class EnbOwnAway
{
    private readonly Dictionary<(string Name, bool Online), string> _known = [];
    public string Of(EnbRemoteShortcutMember other) => _known.TryGetValue((other.Name, other.Online), out string? said) ? said : _known[(other.Name, other.Online)] = other.Name + (other.Online ? ": Not in this sector" : ": Offline");
}

/// <summary>The pictures of the shortcuts by the names the other clients send, held while the window is open.</summary>
internal sealed class EnbOwnCircleIcons
{
    private readonly Dictionary<string, EnbTextureClass?> _known = [];

    public EnbTextureClass? this[string name]
    {
        get
        {
            if (!_known.TryGetValue(name, out var texture)) _known[name] = texture = name.Length == 0 ? null : EnbW3DAssetManager.Instance!.GetTexture(name, 1, 0, true);
            return texture;
        }
    }

    public void Release()
    {
        foreach (var texture in _known.Values) texture?.ReleaseRef();
        _known.Clear();
    }
}

/// <summary>What of the other character's shortcuts comes into a circle: an empty one first, then his in their order. A press beside it closes it.</summary>
internal sealed class EnbOwnCircleChoice(EnbOwnDesk desk) : EnbOwnWindow(desk)
{
    internal const int Choice = 1, Beside = 2, Panel = 3;
    private const double Size = 20, Step = 24, Wide = 28;

    // The picture of the frame shines in its middle. So many of its units across, the shine is a ground; with the 28 it was a band from top to bottom.
    private const double Across = 56;

    private readonly EnbOwnCircleIcons _icons = new();
    private readonly List<EnbRemoteShortcut> _slots = [];
    private IEnbNextCircles? _circles;
    private EnbRemoteShortcutMember? _of;
    private int _circle;
    private EnbUiPoint _at;

    public override string Name => "Circle";
    protected override bool EndsWithSector => true;
    protected internal override int Layer => OverAll;

    public void Ask(IEnbNextCircles circles, EnbRemoteShortcutMember of, int circle, EnbUiPoint at)
    {
        (_circles, _of, _circle, _at) = (circles, of, circle, at);
        Dirty();
        Open();
    }

    // The same character as he is now; gone, it closes. The leader may have changed the number of circles too.
    protected override bool HasChanged()
    {
        if (_circles is null || _of is null) return false;
        EnbRemoteShortcutMember? now = null;
        foreach (var member in _circles.Members) if (member.Key == _of.Key) now = member;
        if (now is null || _circle >= _circles.Count)
        {
            Close();
            return false;
        }
        if (ReferenceEquals(now, _of)) return false;
        _of = now;
        return true;
    }

    protected override void Build()
    {
        if (_of is not { } of || Desk.Models["tsi01a_short", "BTTN_0_00"] is not { } button) return;
        double across = Desk.Size.Width / 640, down = Desk.Size.Height / 480, high = (of.Slots.Length + 1) * Step + 4;
        double x = Math.Clamp(_at.X / across, 0, 640 - Wide), y = Math.Clamp(_at.Y / down, 0, Math.Max(0, 480 - high));
        Bounds = new(x * across, y * down, Wide * across, high * down);
        Place(Beside, 0, new(0, 0, Desk.Size.Width, Desk.Size.Height));
        double unit = Math.Min(Unit, Bounds.Width / Across); // its edges as thick as those of the other windows, or thinner
        Frame(EnbOwnFrameKind.Signs, Bounds, Panel, units: (unit, unit));
        _slots.Clear();
        _slots.AddRange(of.Slots);
        _slots.Sort(static (a, b) => a.Slot.CompareTo(b.Slot));
        for (int i = -1; i < _slots.Count; i++)
        {
            var r = new EnbUiRect((x + 4) * across, (y + 4 + (i + 1) * Step) * down, Size * across, Size * down);
            var one = i < 0 ? null : _slots[i];
            EnbOwnGroup.PutCircle(this, Desk, _icons, button, r, one, of.Here || one is null, Hover == (Choice, i + 1), true);
            Place(Choice, i + 1, r, one is null ? "Clear shortcut binding" : $"Bank {one.Slot / 6 + 1} / {one.Slot % 6 + 1}: {one.Tooltip}");
        }
    }

    protected override void Click(int part, int index, bool right)
    {
        if (part == Panel) return;
        if (part == Choice && _circles is { } circles && _of is { } of && index <= _slots.Count) circles.Bind(of.Key, _circle, index == 0 ? -1 : _slots[index - 1].Slot);
        Close();
    }

    protected override void Closed()
    {
        _icons.Release();
        (_circles, _of) = (null, null);
    }
}
