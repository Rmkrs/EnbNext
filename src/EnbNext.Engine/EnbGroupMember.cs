using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>One of the group in its window (0x54 bytes, 00593200..005938A0): his frame with its buttons and gauges, and the sign he sent last. The window has five of them and uses them again. Managed: what it holds are
/// gadgets and counted render objects; its texts are on the retail heap. Not called: 00593750, 00593790, 00593830, 00593B50. Type: +0x54.</summary>
internal sealed unsafe class EnbGroupMember
{
    /// <summary>00B7F758: ui_group.cpp.</summary>
    private const uint File = 0x00B7F758;

    /// <summary>+0.</summary>
    private readonly EnbGroupWindow _window00;
    /// <summary>+4: his name as the group's tree has it.</summary>
    internal EnbHeapString Name04;
    /// <summary>+0x14: his object; +0x18: his place in the formation, -1 none.</summary>
    internal uint Id14;
    internal int Place18;
    /// <summary>+0x1C: his object was there when the window was made up last.</summary>
    internal bool IsThere1C;
    /// <summary>+0x1D: his sign is about his target.</summary>
    internal bool AboutTarget1D;
    /// <summary>+0x20: for how many seconds his button flashes; +0x24: for how many his sign is shown.</summary>
    internal float Offers20, SignLeft24;
    /// <summary>+0x28: the model of his sign, a C text on the retail heap.</summary>
    internal byte* Sign28;
    /// <summary>+0x2C.</summary>
    internal EnbShipHealthGauges? Gauges2C;
    /// <summary>+0x30 and +0x34: his frame, counted by both; +0x38: the sign on it, counted.</summary>
    internal EnbRenderObjClass? Shown30, Frame34, SignObject38;
    /// <summary>+0x3C: the sign's button.</summary>
    internal EnbUiButtonGadget? SignButton3C;
    /// <summary>+0x40, +0x44: his frame, for the left button and for the right one; +0x48: his target; +0x4C: help for him; +0x50: out of the group.</summary>
    internal EnbUiButtonGadget? Info40, Menu44, Assist48, Help4C, Boot50;

    internal EnbGroupMember(EnbGroupWindow window) => _window00 = window;

    /// <summary>00593200(window) (RET 4), with what 00596130 sets.</summary>
    internal void Construct(byte* name, uint id, int place)
    {
        Name04.Construct();
        Name04.Assign(name);
        Id14 = id;
        Place18 = place;
        IsThere1C = true;
        AboutTarget1D = false;
        Offers20 = SignLeft24 = 0f;
    }

    /// <summary>005932E0: the window is closed for it, and open again after it.</summary>
    internal void Destruct()
    {
        bool open = _window00.Open7C;
        if (open) _window00.Close();
        RemoveSign();
        RemoveGauges();
        Shown30?.ReleaseRef();
        Shown30 = null;
        FreeSignName();
        RemoveFrame();
        if (open) _window00.Open();
        Name04.Destruct();
    }

    private void RemoveGadget(ref EnbUiButtonGadget? gadget)
    {
        if (gadget is null) return;
        _window00.Gadgets64.Remove(gadget);
        EnbGadget.Destroy(gadget);
        gadget = null;
    }

    // In line, five times.
    internal void RemoveSign()
    {
        RemoveGadget(ref SignButton3C);
        if (SignObject38 is not { } sign) return;
        sign.RemoveFromScene();
        sign.ReleaseRef();
        SignObject38 = null;
    }

    internal void RemoveGauges()
    {
        Gauges2C?.LeaveWindow();
        Gauges2C?.Destroy();
        Gauges2C = null;
    }

    private void FreeSignName()
    {
        EnbRetailHeap.FreeMemory(Sign28);
        Sign28 = null;
    }

    /// <summary>005934A0: his frame and what is on it, but for the sign and the gauges; an open window that is not covered: asserted (00B7F6FC, line 0x193). Retail forgets the button that takes him out of the group (+0x50), which stays then
    /// in the window's list with an object that is gone; it goes with the others here.</summary>
    internal void RemoveFrame()
    {
        if (_window00.Cover80 is null && _window00.Open7C) EnbRetailReport.ReportAssertionFailure(0x00B7F6FC, File, 0x193);
        RemoveGadget(ref Info40);
        RemoveGadget(ref Menu44);
        RemoveGadget(ref Assist48);
        RemoveGadget(ref Help4C);
        RemoveGadget(ref Boot50);
        if (Frame34 is not { } frame) return;
        frame.RemoveFromScene();
        frame.ReleaseRef();
        Frame34 = null;
    }

    /// <summary>005935C0 (raw), once a frame: the gauges; a sign whose time is over goes, with the window closed for it (one that is not open: asserted, 00B7F788, line 0x1C8); the button that flashes ends.</summary>
    internal void Step()
    {
        Gauges2C?.Step();
        float passed = EnbGroupWindow.FrameSeconds();
        if (SignLeft24 > 0f && (SignLeft24 -= passed) < 0f)
        {
            if (!_window00.Open7C) EnbRetailReport.ReportAssertionFailure(0x00B7F788, File, 0x1C8);
            _window00.Close();
            RemoveSign();
            _window00.Open();
            FreeSignName();
            SignLeft24 = 0f;
            AboutTarget1D = false;
        }
        if (!(Offers20 > 0f) || !((Offers20 -= passed) < 0f)) return;
        EndOffer();
    }

    /// <summary>In line, twice.</summary>
    internal void EndOffer()
    {
        Offers20 = 0f;
        if (Assist48 is not { } button) return;
        button.Flags2C &= ~0x800u;
        button.StopFlash();
    }

    /// <summary>005938A0(sign, seconds, row) (RET 0xC; raw): his sign on the bone "icon" of his frame, with a button when it is about his target. No such model, or no frame: logged (00B7F7C0, line 0x233) and none.</summary>
    internal void ShowSign(byte* sign, float seconds, int row)
    {
        if (sign != Sign28 && (Sign28 == null || !EnbGadget.TextOf(sign).SequenceEqual(EnbGadget.TextOf(Sign28))))
        {
            var text = EnbGadget.TextOf(sign);
            FreeSignName();
            Sign28 = (byte*)EnbRetailHeap.AllocateMemory((uint)text.Length + 1); // DuplicateCString 009D05B0
            text.CopyTo(new Span<byte>(Sign28, text.Length));
            Sign28[text.Length] = 0;
        }
        RemoveSign();
        var asset = EnbGadget.TextOf(Sign28);
        Span<char> model = stackalloc char[0x80]; // the longest that is installed has 20 letters
        SignObject38 = EnbW3DAssetManager.Instance!.CreateRenderObj(model[..System.Text.Encoding.Latin1.GetChars(asset[..Math.Min(asset.Length, model.Length)], model)]);
        if (SignObject38 is not { } robj || Shown30 is not { } frame)
        {
            EnbRetailReport.LogErrorMessage(0x00B7F7AC, 0x00BDA908, File, 0x233, 0x00B7F7C0, default);
            SignLeft24 = 0f;
            AboutTarget1D = false;
            return;
        }
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(robj, false);
        frame.AddSubObjectToBone(robj, "icon"); // 00B7F80C
        if (AboutTarget1D)
        {
            SignButton3C = new EnbUiButtonGadget(robj, 5, 3);
            _window00.Gadgets64.Add(SignButton3C, EnbGroupWindow.SignId + row, _window00.View48, true, true);
            SignButton3C.SetSort(-1);
            SignButton3C.SetLocalizedTooltip("UI_GROUP\0"u8, "CONTEXT\0"u8); // 00B7F7F4, 00B7F800
        }
        SignLeft24 = seconds;
    }
}
