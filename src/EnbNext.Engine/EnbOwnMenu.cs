using EnbNext.Presentation;
using EnbNext.Rendering;

namespace EnbNext.Engine;

/// <summary>Not in the original client: the menu at the mouse on the ported client. What it shows and does is <see cref="EnbModernMenu"/>; here it lies over all windows of the desk, and a press beside it closes it and goes on to what lies there, but for
/// the button that opened it.</summary>
internal sealed class EnbOwnMenu : EnbOwnWindow
{
    private const string Opens = "SR_scifielectronic40.wav", Shuts = "SR_scifielectronic42.wav";

    private readonly EnbModernMenu _menu = new();
    private EnbUiPoint _seen = new(double.NaN, double.NaN);

    public EnbOwnMenu(EnbOwnDesk desk) : base(desk) => _menu.SoundRequested += file => Desk.Sound?.Invoke(file);

    public override string Name => "Menu";
    protected override bool EndsWithSector => true;
    protected internal override int Layer => OverAll;
    protected internal override bool IsMenu => true;

    /// <summary>Who opened it; null while it is shut.</summary>
    public string? Owner => _menu.Owner;

    internal IEnumerable<(string Label, EnbUiRect Bounds)> Entries => _menu.Entries;
    internal (int Place, string? Tip) Told => _menu.Told;
    internal EnbUiRect? TrackOf(string label) => _menu.TrackOf(label);
    internal List<EnbInterfaceTextElement> Shown => _menu.Elements(Desk.Size, Desk.Scale, Desk.Factor);

    protected override void Build() { }

    /// <summary>Opens it there, upwards or downwards. <paramref name="button"/>: what the player pressed for it; pressed again it shuts the menu. <paramref name="refresh"/>: the entries anew after a tick.</summary>
    public void Show(string owner, string? heading, IReadOnlyList<EnbModernMenuItem> entries, EnbUiPoint at, bool upward = false, EnbUiRect? button = null, Func<IReadOnlyList<EnbModernMenuItem>>? refresh = null)
    {
        if (entries.Count == 0) return;
        SettingsShut();
        _menu.Show(owner, heading, entries, at, upward, button, refresh);
        if (!Open()) _menu.Close();
        else Desk.Sound?.Invoke(Opens);
    }

    /// <summary>The player shuts it, with Escape or a press beside it.</summary>
    internal void Shut()
    {
        Close();
        Desk.Sound?.Invoke(Shuts);
    }

    protected override void Closed()
    {
        _menu.Close();
        SettingsShut();
    }

    // The window whose settings it showed draws its gear as before.
    private void SettingsShut()
    {
        var window = Desk.SettingsOf;
        Desk.SettingsOf = null;
        window?.Dirty();
    }

    internal override bool Contains(EnbUiPoint point) => _menu.Contains(point);

    internal override bool PressedBeside(EnbUiPoint point)
    {
        bool own = _menu.Button is { } button && button.Contains(point);
        Shut();
        return own;
    }

    internal override void Pressed(ushort button, EnbUiPoint point, ushort flags)
    {
        // Only the left button chooses, as in retail's menus (0064A9B0).
        if (button != 1) return;
        _menu.Press(point);
        // What was chosen may have opened another one.
        if (!_menu.Open) Close();
    }

    internal override void Released(ushort button, EnbUiPoint point)
    {
        if (button != 1) return;
        _menu.Pointer(point);
        _menu.Release();
    }

    internal override void Wheeled(int by, EnbUiPoint point) => _menu.Wheel(point, by);

    protected internal override bool Key(in EnbInputEvent e)
    {
        if (e.Key != 0x1B) return false;
        Shut();
        return true;
    }

    internal override void Draw()
    {
        Desk.Look();
        var point = Desk.Pointer;
        if (point != _seen)
        {
            _seen = point;
            _menu.Pointer(point);
        }
        Desk.Surface.Begin(Desk.Size, Desk.Scale);
        Desk.Surface.Draw(Shown, EnbUiPlacement.Identity);
        Bounds = _menu.Box; // a page of the browser leaves it free
        Desk.Surface.End();
    }
}

/// <summary>Not in the original client: the tooltip of what the mouse is on, or its card, on the ported client; laid out (<see cref="EnbModernTooltip"/>), over everything else. The mouse finds nothing on it.</summary>
internal sealed class EnbOwnTooltip(EnbOwnDesk desk) : EnbOwnWindow(desk)
{
    private readonly EnbModernTooltip _layout = new();
    private readonly EnbInterfaceTextElement _panel = new();
    private (EnbOwnWindow? Window, int Part, int Index) _on;
    private EnbUiPoint _mouse;
    private uint _since, _delay;
    private bool _ready;

    public override string Name => "Tooltip";
    protected override bool ClosesWithEscape => false;
    protected override void Build() { }

    /// <summary>What is seen of it now: where it stands, its panel and its lines, which have their places from its corner.</summary>
    internal (EnbUiRect Bounds, EnbInterfaceTextElement Panel, IReadOnlyList<EnbInterfaceTextElement> Lines)? Shown { get; private set; }

    internal override void Draw()
    {
        Shown = null;
        if (Desk.Font is not { } font || !IsReady(out string? text, out var card) || card is null && string.IsNullOrEmpty(text)) return;
        _layout.Factor = Desk.Factor;
        if (!_layout.Lay(card, text ?? "", Desk.Size, Desk.Scale, font, Desk.Menu.IsOpen ? null : Desk.Hovered?.TipHint)) return;
        var at = _layout.PlaceFor(Desk.Pointer, null, card is not null, Desk.Size, Desk.Scale);
        var bounds = new EnbUiRect(at.X, at.Y, _layout.Width, _layout.Height);
        if (Desk.TooltipArea is { } area) bounds = Fixed(bounds, area, Desk.Size);
        if (_layout.Background is { } background) _panel.Show(background, new(0, 0, bounds.Width, bounds.Height));
        Shown = (bounds, _panel, _layout.Lines);
        var placement = new EnbUiPlacement(bounds.X / Desk.Size.Width, bounds.Y / Desk.Size.Height, 1);
        var surface = Desk.Surface;
        surface.Begin(Desk.Size, Desk.Scale);
        surface.Draw(_panel, placement);
        for (int i = 0; i < _layout.Lines.Count; i++)
        {
            // The icon of an item is a texture of the client.
            if (card is not null && Desk.Cards.Pictures.Of(_layout.Lines[i]) is { } icon) surface.Draw(icon, placement);
            else surface.Draw(_layout.Lines[i], placement);
        }
        surface.End();
    }

    // In the corner of the area that is nearest to a corner of the screen, so that it grows towards the middle; always on the screen.
    internal static EnbUiRect Fixed(EnbUiRect tooltip, EnbUiRect area, EnbUiSize screen)
    {
        double x = area.Center.X > screen.Width / 2 ? area.Right - tooltip.Width : area.X, y = area.Center.Y > screen.Height / 2 ? area.Bottom - tooltip.Height : area.Y;
        return tooltip with { X = Math.Clamp(x, 0, Math.Max(0, screen.Width - tooltip.Width)), Y = Math.Clamp(y, 0, Math.Max(0, screen.Height - tooltip.Height)) };
    }

    // As the client's own (006AB930): the time of the option begins with the first picture in which the mouse stands still there, and goes on when it moves on the same place; or at once while Alt is held; and what Alt has shown stays until the mouse is on something else (006AB930).
    private bool IsReady(out string? text, out EnbTooltipCard? card)
    {
        text = null;
        card = null;
        var window = Desk.Hovered;
        // Over an open menu only its entries say something.
        var entry = Desk.Menu.IsOpen ? Desk.Menu.Told : default;
        if (Desk.Menu.IsOpen ? entry.Tip is null : window is null || !window.IsOpen || window.Hover.Part == Nothing)
        {
            _on = default;
            return false;
        }
        uint now = Desk.Clock();
        (EnbOwnWindow?, int, int) on = entry.Tip is null ? (window, window!.Hover.Part, window.Hover.Index) : (Desk.Menu, entry.Place, 0);
        if (_on != on)
        {
            var mouse = Desk.Pointer;
            if (mouse != _mouse)
            {
                _mouse = mouse;
                _on = default;
                return false;
            }

            _on = on;
            (_since, _delay) = (now, EnbInterfaceTooltip.DelayNow);
            _ready = false;
        }
        text = entry.Tip ?? window!.Tip;
        card = entry.Tip is null ? window!.CardNow : null;
        return _ready |= now - _since >= _delay || EnbInputHandlers.Keyboard?.Query(0x12, 0) == true;
    }
}
