using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The damage meter as the button for it in the cockpit needs it.</summary>
public interface IEnbOwnMeter
{
    /// <summary>The player's option for it.</summary>
    bool HasButton { get; }
    bool IsShown { get; }
    void Toggle();
}

public unsafe partial class EnbSClient
{
    /// <summary>Next's own; null: there is none.</summary>
    public IEnbOwnMeter? OwnMeter { get; set; }
}

/// <summary>Not in the original client: a round button with a letter beside the dial of the warp in the original cockpit, which looks like the ones that change the banks of the shortcuts (the part BANK_0 of their model), smaller. "A" turns the autopilot on and off: on when the button is let go on it,
/// off as soon as it is pressed. It is there while the player's options allow the autopilot, and dim when there is nothing to fly. "D", right of the dial, shows the damage meter and hides it, when it is let go on it, while his options have the meter.</summary>
public sealed unsafe class EnbNextRoundButton : EnbButtonGadget
{
    /// <summary>So large, seen from its model.</summary>
    private const float Size = 0.45f;
    /// <summary>It stands on the circle through the buttons of the banks round the dial, so far of their way below the middle of the dial.</summary>
    private const float Down = 0.4f;
    private static readonly Vector3 s_on = new(1f, 1f, 0.1f), s_ready = Vector3.One, s_dim = new(0.5f);

    private readonly EnbInterfaceTextElementRenderObj _letter;
    private (bool Allowed, bool On, bool Ready, bool Held)? _shown;

    private EnbNextRoundButton(EnbRenderObjClass robj, EnbInterfaceTextElementRenderObj letter, in EnbRenderLayer layer) : base(robj, in layer, 0x55, 0) => _letter = letter;

    /// <summary>The one left of the dial (-1) or right of it (1). Null: a part of the cockpit is not there.</summary>
    internal static EnbNextRoundButton? Make(EnbCockpitWindow cockpit, ReadOnlySpan<byte> letter, int side)
    {
        if (cockpit.ShortcutsDC?.BarsAC[0].Toggle40 is not { Object30: { } like } bank || cockpit.WarpB4 is not { Object30: { } dial }) return null;
        bank.GetBox(out var from);
        var middle = dial.GetBoundingBox().Center;
        var made = like.Clone();
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(made, true);
        like.ValidateTransform();
        float depth = like.Transform.M34;
        made.Scale(Size);
        float way = Vector2.Distance(new(from.Center.X, from.Center.Y), new(middle.X, middle.Y)), down = (from.Center.Y - middle.Y) * Down;
        var at = new Vector2(middle.X + side * MathF.Sqrt(way * way - down * down), middle.Y + down);
        made.SetPosition(new Vector3(at.X, at.Y, depth));      // the middle of this picture is the place of its mesh
        made.SetHidden(false);
        // The letter by its middle.
        var style = new EnbTextStyle();
        if (cockpit.SpeedText154 is { } words) style.CopyFrom(words.Style);
        var nothing = new EnbStringClass();
        style.String10.Assign(nothing);
        nothing.Free();
        (style.Dword2C, style.Dword30, style.F34, style.F38) = (0, 0, 0f, 0f);
        // The earlier client's font.
        style.FontNames[0].AssignCString("FONT_SMALL\0"u8);
        style.FontNames[1].AssignCString("FONT_SMALL\0"u8);
        var text = new EnbInterfaceTextElementRenderObj(style, null, null);
        text.SetPosition(new Vector3(at.X, at.Y, depth));
        EnbNextDrawOrder.LayOn(text, made);
        text.SetTextWidgetText(letter, 0);
        var button = new EnbNextRoundButton(made, text, in cockpit.Layer88) { _at = at };
        made.ReleaseRef();
        button.SetHidden(true);
        text.SetHidden(true);
        return button;
    }

    private Vector2 _at;

    /// <summary>Its middle, on the screen of 640 x 480 with 0 in the middle, and how far it goes to each side.</summary>
    internal (Vector2 Middle, Vector2 Half) Place
    {
        get
        {
            GetBox(out var box);
            return (_at, new(box.Extent.X, box.Extent.Y));
        }
    }

    protected override void Destruct()
    {
        _letter.RemoveFromScene();
        _letter.ReleaseRef();
        base.Destruct();
    }

    public override void AddToLayer()
    {
        base.AddToLayer();
        if (Layer38.Scene1C is { } scene) _letter.AddToScene(scene);
    }

    public override void RemoveFromLayer()
    {
        _letter.RemoveFromScene();
        base.RemoveFromLayer();
    }

    /// <summary>The whole of its circle, also between the lines of the letter.</summary>
    public override bool HitTest(float x, float y)
    {
        if (Object30 is not { } robj || robj.IsHidden() || robj.PeekScene() is null) return false;
        var (middle, half) = Place;
        float dx = (x * 640f - 320f - middle.X) / half.X, dy = (240f - y * 480f - middle.Y) / half.Y;
        return dx * dx + dy * dy <= 1f;
    }

    // Whose button it is: one of them, or none.
    private IEnbAutopilot? _pilot;
    private IEnbOwnMeter? _meter;

    public override bool OnEvent(ref EnbInputEvent e, float x, float y, uint events)
    {
        if (_shown is not { Allowed: true }) return false;
        // As in EnbGadget.OnEvent (0065F4B0): who holds the button of the mouse goes by the events that are noted there.
        (EventFlags, EventGadget) = (events, this);
        if ((events & 1) != 0)
        {
            if (_pilot is { IsOn: true } flies) flies.Stop();
            else if (_pilot is null || _pilot.CanStart) Capture();
            return true;
        }

        if (StickyLeft != this) return (events & 0x1000) != 0;
        if ((events & 4) != 0)
        {
            ReleaseCapture();
            if (!HitTest(x, y)) return true;
            _pilot?.Start();
            _meter?.Toggle();
        }

        return true;
    }

    /// <summary>Once a frame, with the cockpit.</summary>
    internal void Step(IEnbAutopilot? pilot)
    {
        _pilot = pilot;
        Look(pilot is { IsAllowed: true } ? (true, pilot.IsOn, pilot.IsOn || pilot.CanStart, StickyLeft == this) : default, "Turn on autopilot.\0"u8, "Turn off autopilot.\0"u8);
    }

    internal void Step(IEnbOwnMeter? meter)
    {
        _meter = meter;
        Look(meter is { HasButton: true } ? (true, meter.IsShown, true, StickyLeft == this) : default, "Show damage meter.\0"u8, "Hide damage meter.\0"u8);
    }

    private void Look((bool Allowed, bool On, bool Ready, bool Held) now, ReadOnlySpan<byte> off, ReadOnlySpan<byte> on)
    {
        if (now == _shown) return;
        if (_shown?.Allowed != now.Allowed)
        {
            if (!now.Allowed && StickyLeft == this) StickyLeft = null; // there is no event now that says which button
            SetHidden(!now.Allowed);
            _letter.SetHidden(!now.Allowed);
        }

        if (_shown?.On != now.On) SetTooltip(now.On ? on : off);
        if (now.On || now.Held) Dim();
        else Undim();
        var colour = now.On ? s_on : now.Ready ? s_ready : s_dim;
        // The second is where a text goes back to by itself, and with both the same it is not built again (006D64C0).
        _letter.Colour494 = new Vector4(colour, _letter.Colour494.W);
        _letter.Colour4A4 = _letter.Colour494;
        _letter.Byte4C5 = 0;
        _shown = now;
    }
}
