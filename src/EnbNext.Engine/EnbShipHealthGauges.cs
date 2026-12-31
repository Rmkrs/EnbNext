using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The three gauges of an object's energy, shield and hull on a model of the cockpit (ShipHealthHudController, 0x28 bytes, vtable 00AF5D70; 005DBFC0..005DCAE0): one with the
/// target's display, one with the player's own. A gauge the model has no part for is made too, but is in no list and never moves. <para>The gauges' own class (0x8C bytes, 00AF5CA0) adds
/// only a voice, "TALK_%s_ENERGY_LOW_1.wav" (005DCBE0, raw), when the value falls below 00AE7964. That number is 2, and a gauge is never above 1, so it is never heard, and <see
/// cref="EnbTrailingGaugeGadget"/> stands here for it.</para> Type: +0x28.</summary>
public sealed unsafe class EnbShipHealthGauges
{
    private sealed class Listener(EnbShipHealthGauges owner) : EnbObjectUpdateListener
    {
        protected override void ObjectRemoved(EnbClientGameObject obj) => owner.SetTarget(null);
    }

    /// <summary>+4: whose they are, not counted.</summary>
    public EnbClientGameObject? Target04 { get; private set; }
    /// <summary>+8.</summary>
    private readonly Listener _listener08;
    /// <summary>+0x18: the window they are in.</summary>
    private readonly EnbInterfaceWindow _window18;
    /// <summary>+0x1C, +0x20, +0x24.</summary>
    public readonly EnbTrailingGaugeGadget Energy1C, Shield20, Hull24;

    /// <summary>ConstructShipHealthHudController 005DBFC0(model, layer, window, sort) (RET 0x10; raw).</summary>
    public EnbShipHealthGauges(EnbRenderObjClass model, in EnbRenderLayer layer, EnbInterfaceWindow window, int sort)
    {
        _window18 = window;
        _listener08 = new Listener(this);
        Energy1C = Make(model, "reactor_bar%d", in layer, "ENERGY\0"u8, sort);
        Shield20 = Make(model, "shield_bar%d", in layer, "SHIELDS\0"u8, sort);
        Hull24 = Make(model, "hull_bar%d", in layer, "HULL\0"u8, sort);
    }

    private EnbTrailingGaugeGadget Make(EnbRenderObjClass model, string name, in EnbRenderLayer layer, ReadOnlySpan<byte> tooltip, int sort)
    {
        var gauge = new EnbTrailingGaugeGadget(model, name);
        gauge.SetView(in layer);
        gauge.SetLocalizedTooltip("UI_POWER\0"u8, tooltip, 0, 0);
        gauge.SetSort(sort);
        if (gauge.Present60) _window18.Gadgets64.Add(gauge, 0, _window18.View48, true, true);
        return gauge;
    }

    /// <summary>005DCAE0 (raw): out of the window's list, before <see cref="Destroy"/>, when the window stays (<see cref="EnbGroupWindow"/>).</summary>
    public void LeaveWindow()
    {
        if (Energy1C.Present60) _window18.Gadgets64.Remove(Energy1C);
        if (Shield20.Present60) _window18.Gadgets64.Remove(Shield20);
        if (Hull24.Present60) _window18.Gadgets64.Remove(Hull24);
    }

    /// <summary>vt+0 005DC290 -&gt; 005DC2C0. A window that goes itself lets go of its gadgets with its list.</summary>
    public void Destroy()
    {
        EnbGadget.Destroy(Shield20);
        EnbGadget.Destroy(Energy1C);
        EnbGadget.Destroy(Hull24);
        _listener08.Listen(null);
    }

    /// <summary>vt+8 BindHealthHudToClientObject 005DC470(object) (RET 4).</summary>
    public void SetTarget(EnbClientGameObject? target)
    {
        Reset();
        Target04 = target;
        _listener08.Listen(target);
    }

    /// <summary>vt+0xC ResetEnergyShieldAndHullGauges 005DC390: all empty.</summary>
    public void Reset()
    {
        Empty(Shield20, "NO_SHIELDS\0"u8);
        Empty(Energy1C, "NO_ENERGY\0"u8);
        Empty(Hull24, "NO_HULL\0"u8);
    }

    private static void Empty(EnbTrailingGaugeGadget gauge, ReadOnlySpan<byte> tooltip)
    {
        if (!gauge.Present60) return;
        gauge.ResetValue(0f);
        gauge.SetLocalizedTooltip("UI_POWER\0"u8, tooltip);
    }

    /// <summary>vt+0x10 UpdateShipHealthHud 005DC4A0 (raw), once a frame: the values of this moment; under the mouse the tooltip tells the numbers.</summary>
    public void Step()
    {
        if (Target04 is not { } target) return;
        var tree = target.AuxDataTree;
        long now = target.Client!.Time10BC;
        if (Energy1C.Present60)
        {
            float part = GetFraction(tree, EnbAuxDataNames.EnergyPercent, now);
            Energy1C.SetValue(part);
            if (IsUnderMouse(Energy1C))
            {
                float most = GetNumber(tree, EnbAuxDataNames.MaxEnergyPower);
                Tell(Energy1C, "ENERGY\0"u8, Within(most * part, most), most);
            }
        }
        if (Shield20.Present60)
        {
            float part = GetFraction(tree, EnbAuxDataNames.ShieldPercent, now);
            Shield20.SetValue(part);
            if (IsUnderMouse(Shield20))
            {
                float most = GetNumber(tree, EnbAuxDataNames.MaxShieldPower);
                if (most > 0f) Tell(Shield20, "SHIELDS\0"u8, Within(most * part, most), most);
                else Shield20.SetLocalizedTooltip("UI_POWER\0"u8, "NO_SHIELDS\0"u8);
            }
        }
        if (!Hull24.Present60) return;
        float whole = GetNumber(tree, EnbAuxDataNames.MaxHullPoints), left = GetNumber(tree, EnbAuxDataNames.HullPoints);
        // Below 1, or no number.
        if (!(whole >= 1f)) (whole, left) = (0f, 0f);
        else left = Within(left, whole);
        Hull24.SetValue(whole == 0f ? 0f : left / whole);
        if (IsUnderMouse(Hull24)) Tell(Hull24, "HULL\0"u8, left, whole);
    }

    private static bool IsUnderMouse(EnbGadget gauge) => (gauge.Flags2C >> 8 & 1) != 0;

    // Below 0, or no number: 0; above the most: that.
    private static float Within(float value, float most) => !(value >= 0f) ? 0f : value > most ? most : value;

    private static void Tell(EnbGadget gauge, ReadOnlySpan<byte> key, float value, float most)
        => gauge.SetLocalizedTooltip("UI_POWER\0"u8, key, (int)EnbX87.Ftol(value), (int)EnbX87.Ftol(most));

    /// <summary>00546710: a number of the tree, 0 without a valid one.</summary>
    internal static float GetNumber(EnbAuxDataObject* tree, byte* name)
    {
        EnbAuxDataName key = default;
        key.Construct(name);
        var value = EnbAuxDataTrees.FindValidValue<float>(tree, &key);
        return value == null ? 0f : value->Value;
    }

    /// <summary>005BF2B0 and delta_interpolator.h: a value that goes on by itself, at this time; 0 without a valid one. A time before the last one is asserted (line 0x36).</summary>
    internal static float GetFraction(EnbAuxDataObject* tree, byte* name, long now) => TryGetFraction(tree, name, now, out float value) ? value : 0f;

    /// <summary>The same; false without a valid one.</summary>
    internal static bool TryGetFraction(EnbAuxDataObject* tree, byte* name, long now, out float value)
    {
        value = 0f;
        EnbAuxDataName key = default;
        key.Construct(name);
        var found = EnbAuxDataTrees.FindInterpolated(tree, &key);
        if (found == null || found->Object.Property.State == 0) return false;
        if (now < found->LastTime) EnbRetailReport.ReportAssertionFailure(0x00B731C4, 0x00B82250, 0x36);
        value = found->Ended || now == found->LastTime ? found->LastValue : found->Evaluate(&now);
        return true;
    }
}
