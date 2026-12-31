using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The base of the windows that examine what is in a slot, an item or a skill (0xB0 bytes, vtables 00AF814C and, at +0x84, 00AF811C; ui_slot_info.cpp): only one of them is open. Type: +0xB0.</summary>
public abstract class EnbSlotInfoWindow : EnbPopupWindow
{
    /// <summary>00B8A6DC: ui_slot_info.cpp.</summary>
    private const uint File = 0x00B8A6DC;

    /// <summary>00BE5E5C: the one that is open.</summary>
    public static EnbSlotInfoWindow? Active { get; private set; }

    /// <summary>+0xAC: the slot it shows.</summary>
    public int SlotAC { get; private set; }

    /// <summary>0062FDF0(client, section of dynawin.ini) (RET 8; decompile): the back gadget's sort is -1.</summary>
    protected EnbSlotInfoWindow(IEnbInterfaceClient? client, ReadOnlySpan<byte> name, uint size) : base(client, name, 8, size) => BackGadget!.SetSort(-1);

    /// <summary>0062FE90 -&gt; 0062FEC0 (decompile): still open is reported ("Is_Active()" 00B7EF14, line 0x53), and it is closed.</summary>
    protected override void Destruct()
    {
        if (Open7C)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7EF14, File, 0x53);
            CloseInfo();
        }
        base.Destruct();
    }

    /// <summary>vt+0x58 0062FFB0 (decompile): another one that is open is closed first. (Without a view nothing opens, and the other one stays.)</summary>
    public override void Open()
    {
        if (Open7C || View48 is null) return;
        if (Active is { } other)
        {
            if (other == this) EnbRetailReport.ReportAssertionFailure(0x00B8A710, File, 0x71);
            other.Close();
        }
        Active = this;
        base.Open();
    }

    /// <summary>vt+0x5C 00630020 (decompile): another one is the open one: asserted (line 0x80).</summary>
    public override void Close() => CloseInfo();

    private void CloseInfo()
    {
        if (!Open7C) return;
        if (Active != this) EnbRetailReport.ReportAssertionFailure(0x00B8A6BC, File, 0x80);
        Active = null;
        base.Close();
    }

    /// <summary>vt+0x94: what is in the slot <see cref="SlotAC"/> put into it; false: there is nothing.</summary>
    protected abstract bool Fill();

    /// <summary>00630070(view, slot, open, in the middle) (RET 0x10; raw): shows that slot. The one it shows already: it closes; another one while it is open: it opens with that. It stands beside the mouse, on the side where the middle of the
    /// screen is, or in the middle. True: there is something in the slot.</summary>
    public bool Show(EnbUiView? view, int slot, bool open, bool inTheMiddle)
    {
        if (Open7C)
        {
            if (SlotAC == slot)
            {
                SetView(null, false);
                return false;
            }
            open = true;
        }
        SetView(null, false);
        SlotAC = slot;
        if (slot == -1 || !Fill()) return false;
        CentreOn(default);
        var half = Window88.GetGivenSize();
        half = new Vector2(half.X * 0.5f, half.Y * 0.5f);
        Vector2 place;
        if (inTheMiddle) place = GetMiddle();
        else
        {
            EnbOwnClassicLayout.GetMouse(this, out float x, out float y);
            x = x * 640f - 320f;
            y = 240f - y * 480f;
            place = new Vector2(x < 0f ? x + half.X : x - half.X, y < 0f ? y + half.Y : y - half.Y);
        }
        CentreOn(place);
        SetView(view, open);
        return true;
    }
}
