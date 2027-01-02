using System.Globalization;
using System.Text;
using EnbNext.Assets;
using EnbNext.Presentation;

namespace EnbNext.Engine;

/// <summary>Not in the original client: how many of a pile are moved, in a small window of the Modern UI above the mouse. The bar of the client (<see cref="EnbQuantityGadget"/>) asks it, unseen, and has the answer: the number goes with the mouse or is typed, a click or
/// Enter takes it, the right button or Escape takes none.</summary>
internal sealed unsafe class EnbOwnHowMany(EnbOwnDesk desk, Func<EnbInventoryWindow?> asking) : EnbOwnPage(desk)
{
    /// <summary>Its places: the bar, and everything else, on the screen too.</summary>
    internal const int Track = 1, Behind = 2;
    private const string Hint = "Click or Enter to move, right-click or Escape to cancel";

    private EnbQuantityGadget? _asked;
    private EnbUiPoint _from, _pointer;
    private EnbUiRect _track;
    private string _name = "";
    private int _count;
    private bool _moved;

    public override string Name => "HowMany";
    protected override bool HasSettings => false;
    private EnbQuantityGadget? Theirs => asking() is { TransactionC4: { State00: 1, Quantity08: { Done40: false } bar } } ? bar : null;
    protected override bool Stands => Theirs is not null;

    /// <summary>It opens for that one with the next frame.</summary>
    internal bool AsksFor(EnbInventoryTransaction way) => !EnbOwnInterface.IsShut(this) && asking()?.TransactionC4 == way;

    protected override object? About => _asked;
    protected override bool OnlyLeft => false;
    protected override bool ClosesWithEscape => false;
    protected override void CloseTheirs() => Theirs?.Answer(0);

    protected override void Closed()
    {
        base.Closed();
        // The Modern UI goes while it is asked: the client's bar is seen again.
        asking()?.TransactionC4?.ShowQuantity(true);
        _asked = null;
    }

    protected override bool HasChanged()
    {
        if (Theirs is not { } bar) return false;
        asking()!.TransactionC4!.ShowQuantity(false);
        var pointer = Desk.Pointer;
        bool changed = false;
        if (bar != _asked)
        {
            (_asked, _from, _pointer, _moved, changed) = (bar, pointer, pointer, false, true);
            var window = asking()!;
            _name = window.Items.Items54.FindItem(window.TransactionC4!.FromSlot, false) is { } item ? Encoding.Latin1.GetString(item.Name14.Span) : "";
            bar.Count48 = bar.Most44;
        }
        if (pointer != _pointer)
        {
            (_pointer, _moved) = (pointer, true);
            FollowMouse(bar);
        }
        changed |= _count != bar.Count48;
        _count = bar.Count48;
        return changed;
    }

    // What is typed goes before the mouse.
    private void FollowMouse(EnbQuantityGadget bar)
    {
        if (!_moved || _track.Width <= 0 || bar.IsTyped) return;
        bar.Count48 = (int)(Math.Clamp((_pointer.X - _track.X) / _track.Width, 0, 1) * bar.Most44);
    }

    protected override void Build()
    {
        if (_asked is not { } bar) return;
        double u = Unit, text = 14 * u, small = 12 * u, gap = 6 * u, pad = 12 * u, head = 22 * u, thick = Math.Round(16 * u);
        string most = bar.Most44.ToString(CultureInfo.InvariantCulture), count = _count.ToString(CultureInfo.InvariantCulture) + " of " + most;
        double room = Math.Ceiling(Measure(most + " of " + most, text) + 12 * u), width = Math.Max(Math.Round(320 * u), Math.Ceiling(Measure(Hint, small) + pad * 2)), inner = width - pad * 2, height = pad * 2 + head * 3 + gap * 2;
        Bounds = new(Snap(Math.Clamp(_from.X - width / 2, 0, Math.Max(0, Desk.Size.Width - width))), Snap(Math.Clamp(_from.Y - height - 12 * u, 0, Math.Max(0, Desk.Size.Height - height))), width, height);
        Place(Behind, 0, new(0, 0, Desk.Size.Width, Desk.Size.Height));
        Frame(EnbOwnFrameKind.Window, Bounds);
        double x = Bounds.X + pad, y = Bounds.Y + pad;
        Text(Cut(_name.Length > 0 ? "How many " + _name + "?" : "How many?", inner, text), new(x, y, inner, head), Title, text);
        y += head + gap;
        _track = new(Snap(x), Snap(y + (head - thick) / 2), Math.Round((inner - room) * Desk.Scale) / Desk.Scale, thick);
        Place(Track, 0, _track, "Drag or click to choose how many, or type the number");
        Picture(EnbModernIcons.Fill(new(0, 0, 0), 150), _track);
        double full = bar.Most44 > 0 ? _track.Width * _count / bar.Most44 : 0;
        if (full > 0) Picture(EnbModernIcons.Fill(new(.3f, .8f, .45f), 230), new(_track.X, _track.Y, Snap(full), _track.Height));
        Picture(EnbModernIcons.Fill(new(.45f, .55f, .8f), 200), new(_track.X, _track.Bottom - 1, _track.Width, 1));
        Text(count, new(x, y, inner, head), Plain, text, 2);
        y += head + gap;
        Text(Hint, new(x, y, inner, head), new(.6f, .65f, .78f), small);
    }

    protected override void Click(int part, int index, bool right)
    {
        if (Theirs is { } bar) bar.Answer(right ? 0 : bar.Count48);
    }

    protected internal override bool Key(in EnbInputEvent e)
    {
        if (Theirs is not { } bar) return false;
        if (e.Key == EnbInventoryKeys.Escape) bar.Answer(0);
        else if (e.Key == EnbInventoryKeys.Enter) bar.Answer(bar.Count48);
        else
        {
            var key = e;
            bar.Type(ref key);
            if (!bar.IsTyped) FollowMouse(bar);
        }
        return true;
    }
}
