using EnbNext.Assets;
using EnbNext.Client;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Not in the original client: the engine beside the action bar, or between its halves: ahead, astern and the warp in the arrangement of the cockpit, with the speed and the word of the warp between them, and the round buttons of the autopilot and of the damage meter.
/// The three do what the buttons of the client's cockpit do, which hear each press and release from here; the cockpit itself stays as it is behind them.</summary>
internal sealed unsafe class EnbOwnEngine(EnbOwnDesk desk, Func<IEnbInterfaceClient?> client, Func<EnbCockpitWindow?> cockpit) : EnbOwnHud(desk)
{
    internal const int Ahead = 1, Astern = 2, Warp = 3, Autopilot = 4, Meter = 5;

    private const double Opening = EngineOpening, Round = EngineRound, Row = 12, TextSize = 11;

    private static readonly byte* s_warpState = EnbInternedText.Intern("PrivateWarpState"u8);

    public override string Name => "Engine";
    // Between the halves of the action bar it is moved and scaled with them.
    protected override EnbUiGroup Part => IsHalved ? EnbUiGroup.ActionBar : EnbUiGroup.Engine;
    protected override bool HasPart => !IsHalved;
    protected override int Arrangement => BarArrangement;

    /// <summary>The player has the damage meter; it is shown; what the button does.</summary>
    public Func<bool>? HasMeter, ShowsMeter;
    public Action? ToggleMeter;

    private IEnbAutopilot? Pilot => (client()?.GetSClient() as EnbSClient)?.OwnPilot as IEnbAutopilot;

    // ---- what it shows

    // One bit for each.
    private const int There = 1, FliesAhead = 2, FliesAstern = 4, CanFlyAhead = 8, CanFlyAstern = 0x10, CanWarp = 0x20, Warps = 0x40, OutOfOrder = 0x80, HasPilot = 0x100, PilotFlies = 0x200, PilotCan = 0x400, MeterThere = 0x800, MeterShown = 0x1000;

    private int _is, _speed, _warpState;

    private bool Has(int what) => (_is & what) != 0;

    protected override bool Read()
    {
        // Let go, wherever the mouse is, or lost in another way: the ship does not fly on.
        if (_told is not null && !IsHeld(_toldPart)) LetGo();
        var theirs = client();
        if (theirs is null || theirs.View1350 is EnbStationView || cockpit() is not { WarpB4: { } warp, AheadB8: { } ahead, AsternBC: { } astern } window)
        {
            LetGo();
            return Keep(ref _is, 0);
        }
        if (_told is { } held) Tell(held, 2);
        int warps = 0;
        if (theirs.GetPlayerObject() is { } player)
        {
            EnbAuxDataName key = default;
            key.Construct(s_warpState);
            var state = EnbAuxDataTrees.FindValidValue<int>(player.AuxDataTree, &key);
            if (state != null) warps = state->Value;
        }
        int now = There;
        if (window.FliesAhead) now |= FliesAhead;
        if (window.Way144 is EnbCockpitWindow.Astern or EnbCockpitWindow.AsternLocked) now |= FliesAstern;
        if (ahead.IsEnabled()) now |= CanFlyAhead;
        if (astern.IsEnabled()) now |= CanFlyAstern;
        if (warp.IsEnabled()) now |= CanWarp;
        if (warps is 1 or 2) now |= Warps;
        if (window.IsOutOfOrder13D) now |= OutOfOrder;
        if (Pilot is { IsAllowed: true } pilot)
        {
            now |= HasPilot;
            if (pilot.IsOn) now |= PilotFlies;
            else if (pilot.CanStart) now |= PilotCan;
        }
        if (HasMeter?.Invoke() == true)
        {
            now |= MeterThere;
            if (ShowsMeter?.Invoke() == true) now |= MeterShown;
        }
        return Keep(ref _is, now) | Keep(ref _speed, window.ShownSpeed130) | Keep(ref _warpState, warps);
    }

    // ---- how it looks

    private static EnbUiRect Map(EnbUiRect design, EnbUiRect housing, EnbUiRect target)
    {
        double sx = target.Width / housing.Width, sy = target.Height / housing.Height;
        return new(target.X + (design.X - housing.X) * sx, target.Y + (design.Y - housing.Y) * sy, design.Width * sx, design.Height * sy);
    }

    private readonly char[] _text = new char[16];

    // It keeps the height it has beside one row, and stands in the middle beside two.
    private static EnbUiRect HubAt(double right, double top, double band, EnbUiRect design)
    {
        double width = EngineWide(design);
        return new(right - width, top + (band - EngineHigh) / 2, width, EngineHigh);
    }

    /// <summary>Where it begins on the screen, or the action bar with it, wherever the player has moved it, also in a station.</summary>
    internal double Left
    {
        get
        {
            Measure();
            double x = SlotAt(0).X;
            if (IsHalved) return (HasOneBank ? BankAt(0).X : x) * Zoom;
            x -= EngineEdge + Round;
            if (EngineDesign is { } design) x = HubAt(x - EngineGap, 0, 0, design).X;
            return x * Zoom;
        }
    }

    protected override void Put()
    {
        if (!Has(There)) return;
        EnbUiRect first = SlotAt(0), last = SlotAt(11);
        double band = last.Bottom + 4 + ExperienceRow - first.Y, x = first.X - EngineEdge - Round, top = first.Y, right = x - EngineGap;
        var (autopilot, meter) = (new EnbUiRect(x, top + (band - 2 * Round - 4) / 2, Round, Round), new EnbUiRect(x, top + (band - 2 * Round - 4) / 2 + Round + 4, Round, Round));
        if (IsHalved)
        {
            // It ends at the bottom with the slots, over the experience, with a round button on each side.
            (top, band) = (last.Bottom - EngineHigh, EngineHigh);
            autopilot = new(SlotAt(InHalf - 1).Right + EngineEdge, top + (band - Round) / 2, Round, Round);
            meter = autopilot with { X = SlotAt(InHalf).X - EngineEdge - Round };
            right = meter.X - EngineGap;
        }

        Bounds = Up(autopilot.Union(meter));
        if (Desk.Models["tsi01a", "WARP"] is { } warp && Desk.Models["tsi01a", "THROTTLE"] is { } ahead && Desk.Models["tsi01a", "REVERSE"] is { } astern)
        {
            var design = ahead.Design.Union(astern.Design).Union(warp.Design);
            var hub = HubAt(right, top, band, design);
            Bounds = Bounds.Union(Up(hub));
            var closed = hub with { Height = hub.Height - Opening };
            var middle = Map(warp.Design, design, closed);
            middle = new(hub.Center.X - middle.Height / 2, middle.Y + Opening / 2, middle.Height, middle.Height);
            var below = Map(astern.Design, design, closed);
            PutButton(Ahead, "THROTTLE", "THROTTLE_ON", Has(FliesAhead) || IsHeld(Ahead), Has(CanFlyAhead), Map(ahead.Design, design, closed));
            PutButton(Astern, "REVERSE", "REVERSE_ON", Has(FliesAstern) || IsHeld(Astern), Has(CanFlyAstern), below with { Y = below.Y + Opening });
            PutButton(Warp, "WARP", "WARP_ON", Has(Warps), Has(CanWarp), middle);
            int length = EnbCockpitThrustState.WriteSpeed(_speed, _text);
            Say(_text.AsSpan(0, length), new(hub.X, middle.Center.Y - Row / 2, middle.X - 2 - hub.X, Row), new(.88f, .92f, 1), TextSize, 1);
            // A ship that is out of order calls for help with it.
            EnbRgb colour = Has(OutOfOrder) ? new(1, .62f, .2f) : Has(Warps) ? new(.45f, .8f, 1) : Has(CanWarp) ? new(.45f, 1, .45f) : new(.5f, .55f, .6f);
            Say(Has(OutOfOrder) ? "Distress" : "Warp", new(middle.Right + 2, middle.Center.Y - Row / 2, hub.Right - middle.Right - 2, Row), colour, TextSize, 1);
        }
        if (Has(HasPilot)) PutRound(Autopilot, "A", Has(PilotFlies), Has(PilotFlies | PilotCan), autopilot);
        if (Has(MeterThere)) PutRound(Meter, "D", Has(MeterShown), true, meter);
    }

    private void PutButton(int part, string dark, string light, bool on, bool can, EnbUiRect r)
    {
        if (Piece("tsi01a", on ? light : dark, r) is { } model) model.Lit = can && Hover == (part, 0);
        Spot(part, 0, r);
    }

    private void PutRound(int part, string letter, bool on, bool can, EnbUiRect r)
    {
        // The body of the button that switches the bank of the shortcuts.
        if (Piece("tsi01a_short", "BANK_0", r) is { } model)
        {
            bool down = on || IsHeld(part);
            if (down) model.Colour = EnbOwnModel.Dim;
            model.Lit = !down && Hover == (part, 0);
        }
        Say(letter, r, on ? new(1, 1, .1f) : can ? new(1, 1, 1) : new(.5f, .5f, .5f), 12, 1, true);
        Spot(part, 0, r);
    }

    // ---- what is said about it

    private string? _said;
    private string _button = "";
    private int _saidOf = -1;

    protected override string? Says(int part, int index)
    {
        if (part == Autopilot) return Has(PilotFlies) ? "Turn off autopilot." : "Turn on autopilot.";
        if (part == Meter) return Has(MeterShown) ? "Hide damage meter." : "Show damage meter.";
        if (Gadget(part) is not { } gadget || gadget.GetTooltip() == null) return null;
        int of = part == Warp ? _warpState : -part;
        if (!(Keep(ref _button, EnbGadget.TextOf(gadget.GetTooltip())) | Keep(ref _saidOf, of)) && _said is not null) return _said;
        // Why the warp ended.
        return _said = _button.Replace("\\n", "\n") + of switch
        {
            6 => "\nWarp failed - local gravity interference.",
            7 => "\nWarp target lost.",
            8 => "\nWarp target reached.",
            9 => "\nWarp followers disrupted.",
            11 => "\nWarp interrupted - out of energy.",
            _ => "",
        };
    }

    // ---- what is done with it

    private EnbMovingButtonGadget? _told;
    private int _toldPart;
    private bool _wasFlying;

    private bool IsHeld(int part) => Held == (part, 0) && PressedButton == 1;

    private EnbMovingButtonGadget? Gadget(int part) => part switch { Ahead => cockpit()?.AheadB8, Astern => cockpit()?.AsternBC, Warp => cockpit()?.WarpB4, _ => null };

    // As if the mouse were on the button of the cockpit: 1 pressed, 2 held, 4 let go. The mouse itself does not become its own.
    private static void Tell(EnbMovingButtonGadget button, uint what)
    {
        var holder = EnbGadget.StickyLeft;
        EnbGadget.StickyLeft = what == 1 ? null : button;
        EnbInputEvent none = default;
        button.OnEvent(ref none, 0f, 0f, what);
        EnbGadget.StickyLeft = holder;
    }

    private void LetGo()
    {
        if (_told is not { } button) return;
        _told = null;
        Tell(button, 4);
    }

    protected override void Down(int part, int index, bool right)
    {
        if (right || PressedButton != 1) return;
        if (part == Autopilot)
        {
            // It lets go of the ship at once, and takes it with the release.
            _wasFlying = Pilot?.IsOn == true;
            if (_wasFlying) Pilot!.Stop();
        }
        else if (Gadget(part) is { } button)
        {
            LetGo();
            (_told, _toldPart) = (button, part);
            Tell(button, 1);
        }
    }

    protected override void Click(int part, int index, bool right)
    {
        if (right) return;
        if (part == Autopilot && !_wasFlying) Pilot?.Start();
        else if (part == Meter) ToggleMeter?.Invoke();
    }

    protected override void Closed() => LetGo();

    // While the client loads nobody asks what is held: the button of the cockpit goes up at once.
    internal override void Rest(bool first)
    {
        base.Rest(first);
        if (first) LetGo();
    }
}
