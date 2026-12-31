using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A button that is on or off (0x68 bytes, vtable 00B075E4; 007E7E70..007E8160): it changes with the press and holds nothing. Type: +0x68.</summary>
public class EnbCheckGadget : EnbUiButtonGadget
{
    /// <summary>What it hears of: the presses.</summary>
    private const uint Presses = 0x11;

    /// <summary>+0x64: on.</summary>
    public bool On64 { get; private set; }

    /// <summary>007E7E70(object, layer, looks) (RET 0xC): off.</summary>
    public EnbCheckGadget(EnbRenderObjClass? robj, in EnbRenderLayer layer, uint looks) : base(robj, in layer, Presses, looks) => Show();

    /// <summary>007E7F20(object, looks) (RET 8): no layer yet.</summary>
    public EnbCheckGadget(EnbRenderObjClass? robj, uint looks) : base(robj, Presses, looks) => Show();

    /// <summary>007E8030(on) (RET 4): nobody is told.</summary>
    public void SetOn(bool on)
    {
        On64 = on;
        Show();
    }

    /// <summary>vt+0x2C 007E7FC0(event, x, y, events) (RET 0x10): a press is told first (0066B910), then it changes. Anything else is not for it.</summary>
    public override bool OnEvent(ref EnbInputEvent e, float x, float y, uint events)
    {
        if (!IsEnabled() || (events & Presses) == 0) return false;
        base.OnEvent(ref e, x, y, events);
        SetOn(!On64);
        return true;
    }

    /// <summary>007E8050: the picture of what it is, "if_check_on.tga" (00B78928) or "if_check_off.tga" (00B7893C).</summary>
    private void Show()
    {
        var texture = EnbW3DAssetManager.Instance!.GetTexture(On64 ? "if_check_on.tga" : "if_check_off.tga", 0, 0, true);
        EnbClientAvatarObject.ReplaceMaterialTexture(Object30, texture, 0);
        texture?.ReleaseRef();
    }
}
