using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The two gauges of a skill the target prepares and that can be interrupted (0x48 bytes, vtable 00AF235C; ui_interrupt.cpp 0059E2C0..0059E9B0): how far the interruption is and
/// how far the skill is, on the model the scanner hangs on itself while it lasts. Type: +0x48.</summary>
public sealed class EnbInterruptGauges
{
    /// <summary>00B80378: ui_interrupt.cpp.</summary>
    private const uint File = 0x00B80378;

    private sealed class Listener(EnbInterruptGauges owner) : EnbObjectUpdateListener
    {
        // vt+4 0057DC20: vt+8 with no object.
        protected override void ObjectRemoved(EnbClientGameObject obj) => owner.SetTarget(null);
    }

    /// <summary>+4: who prepares it, not counted.</summary>
    public EnbClientGameObject? Target04 { get; private set; }
    /// <summary>+8.</summary>
    private readonly Listener _listener08;
    /// <summary>+0x18: the window they are in.</summary>
    private readonly EnbInterfaceWindow _window18;
    /// <summary>+0x1C, +0x20: the interruption, the skill.</summary>
    public readonly EnbTrailingGaugeGadget Interruption1C, Skill20;
    /// <summary>+0x28, +0x30: when the skill began and when it is ready, in the client's time.</summary>
    public long Start28, End30;
    /// <summary>+0x38: the state the server gave (<see cref="EnbScannerWindow"/>).</summary>
    public int State38;
    /// <summary>+0x3C: how far the skill is, 0..1.</summary>
    public float Part3C { get; private set; }
    /// <summary>+0x40: how far the interruption is, as the server gave it.</summary>
    public float Progress40;

    /// <summary>0059E2C0(model, layer, window, object, sort) (RET 0x14; raw).</summary>
    public EnbInterruptGauges(EnbRenderObjClass model, in EnbRenderLayer layer, EnbInterfaceWindow window, EnbClientGameObject? target, int sort)
    {
        _window18 = window;
        _listener08 = new Listener(this);
        try
        {
            Interruption1C = Make(model, "inter_bar%d", in layer, "INT_PROGRESS\0"u8, sort);
            Skill20 = Make(model, "inter2_bar%d", in layer, "SKILL_PROGRESS\0"u8, sort);
            Reset();
            Target04 = target;
            _listener08.Listen(target);
        }
        catch
        {
            // Not in retail: nobody has it yet who would let its parts go.
            LeaveWindow();
            Destroy();
            throw;
        }
    }

    private EnbTrailingGaugeGadget Make(EnbRenderObjClass model, string name, in EnbRenderLayer layer, ReadOnlySpan<byte> tooltip, int sort)
    {
        var gauge = new EnbTrailingGaugeGadget(model, name);
        try
        {
            gauge.SetView(in layer);
            gauge.SetLocalizedTooltip("UI_INTERRUPT\0"u8, tooltip, 0);
            gauge.SetSort(sort);
            _window18.Gadgets64.Add(gauge, 0, _window18.View48, true, true);
            return gauge;
        }
        catch
        {
            EnbGadget.Destroy(gauge);
            throw;
        }
    }

    /// <summary>0059E970: out of the window's list, before they go.</summary>
    public void LeaveWindow()
    {
        _window18.Gadgets64.Remove(Interruption1C);
        _window18.Gadgets64.Remove(Skill20);
    }

    /// <summary>vt+0 0059E510 -&gt; 0059E540.</summary>
    public void Destroy()
    {
        EnbGadget.Destroy(Skill20);
        EnbGadget.Destroy(Interruption1C);
        _listener08.Listen(null);
    }

    /// <summary>vt+8 0059E700(object) (RET 4).</summary>
    public void SetTarget(EnbClientGameObject? target)
    {
        Reset();
        Target04 = target;
        _listener08.Listen(target);
    }

    /// <summary>vt+0xC 0059E680, and 0059E600, the same: both empty.</summary>
    public void Reset()
    {
        Skill20.ResetValue(0f);
        Skill20.SetLocalizedTooltip("UI_INTERRUPT\0"u8, "SKILL_PROGRESS\0"u8, 0);
        Interruption1C.ResetValue(0f);
        Interruption1C.SetLocalizedTooltip("UI_INTERRUPT\0"u8, "INT_PROGRESS\0"u8, 0);
    }

    /// <summary>vt+0x10 0059E790 (raw), once a frame. The skill's gauge goes on by itself, from <see cref="Start28"/> to <see cref="End30"/>, while it is prepared (1) or could not be
    /// interrupted (3); an end that is not after the start is asserted (00B80340, line 0x7D). Under the mouse the tooltips tell the percent.</summary>
    public void Step()
    {
        if (Target04 is not { } target) return;
        long now = target.Client!.Time10BC;
        Interruption1C.SetValue(Within(Progress40));
        if (IsUnderMouse(Interruption1C)) Interruption1C.SetLocalizedTooltip("UI_INTERRUPT\0"u8, "INT_PROGRESS\0"u8, (int)EnbX87.Ftol(Progress40 * 100f));
        if (State38 is 1 or 3)
        {
            if (End30 - Start28 <= 0) EnbRetailReport.ReportAssertionFailure(0x00B80340, File, 0x7D);
            Part3C = Within((float)((double)(now - Start28) / (End30 - Start28)));
        }
        Skill20.SetValue(Part3C);
        if (IsUnderMouse(Skill20)) Skill20.SetLocalizedTooltip("UI_INTERRUPT\0"u8, "SKILL_PROGRESS\0"u8, (int)EnbX87.Ftol(Part3C * 100f));
    }

    private static bool IsUnderMouse(EnbGadget gauge) => (gauge.Flags2C >> 8 & 1) != 0;

    // Below 0, or no number (0 of 0 ms): 0; above 1: 1.
    private static float Within(float value) => !(value >= 0f) ? 0f : value > 1f ? 1f : value;
}
