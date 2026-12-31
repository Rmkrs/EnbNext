using EnbNext.Assets;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The gadget that waits for a key in the options (0x48 bytes, vtable 00AFA548, 29 slots; gd_key_press.cpp): while it is on it is hit everywhere, shows the keys
/// that are held in a text of the window and ends with the first that is let go. Made with the keys' page of the options (005CA330). Managed: the text is a counted render
/// object. Type: +0x48.</summary>
public unsafe class EnbKeyPressGadget : EnbGadget
{
    /// <summary>00B8D1E0: gd_key_press.cpp.</summary>
    private const uint File = 0x00B8D1E0;

    /// <summary>+0x30: the text element the key is shown in, counted; only while it is on.</summary>
    public EnbInterfaceTextElementRenderObj? Text30;
    /// <summary>+0x34: the key.</summary>
    public EnbInputEvent Key34;
    /// <summary>+0x44: the flags of the step before.</summary>
    public uint LastFlags44;

    /// <summary>0066A700: all events, far in front, off.</summary>
    public EnbKeyPressGadget() : base(0xFFFF)
    {
        SetSort(-1000);
        base.SetEnabled(false);
    }

    /// <summary>vt+0 0066A7A0 -&gt; 0066A7D0.</summary>
    protected override void Destruct()
    {
        Text30?.ReleaseRef();
        Text30 = null;
        base.Destruct();
    }

    /// <summary>vt+0x30 0066A860 (RET 8): it is on.</summary>
    public override bool HitTest(float x, float y) => IsEnabled();

    /// <summary>vt+0x2C 0066A880(event, x, y, events) (RET 0x10; raw): a key goes no further. Its press is shown; its release is the answer and ends it. Any other step: shift, control
    /// and alt that are held are shown; when they are let go without a key, that ends it too.</summary>
    public override bool OnEvent(ref EnbInputEvent e, float x, float y, uint events)
    {
        if ((events & 0x100) != 0)
        {
            Key34 = e;
            if ((Key34.Flags & 0x1000) != 0)
            {
                Key34.Flags ^= 0x1000;
                SetEnabled(false);
            }
            else ShowKey();
            e.Key = 0;
            e.Flags = 0;
            return true;
        }
        if (Key34.Key == 0)
        {
            Key34.Flags = 0;
            if (EnbInputHandlers.KeyboardQuery(0x10, 0)) Key34.Flags |= 0x100;
            if (EnbInputHandlers.KeyboardQuery(0x11, 0)) Key34.Flags |= 0x200;
            if (EnbInputHandlers.KeyboardQuery(0x12, 0)) Key34.Flags |= 0x400;
        }
        if (LastFlags44 != 0 && Key34.Flags == 0 && Key34.Key == 0)
        {
            SetEnabled(false);
            return false;
        }
        ShowKey();
        LastFlags44 = Key34.Flags;
        return false;
    }

    /// <summary>vt+0x40 0066A9C0(on) (RET 4; raw): on: no key yet; without a text it is reported (00B8D198, line 0x75) and stays off. Off: the key is shown once more, the text
    /// plain and released.</summary>
    public override void SetEnabled(bool on)
    {
        if (on)
        {
            if (Text30 is null)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B8D198, File, 0x75);
                return;
            }
            Key34 = default;
            LastFlags44 = 0;
            ShowKey();
        }
        else if (Text30 is not null)
        {
            ShowKey();
            Text30.SetActiveColour(false);
            Text30.ReleaseRef();
            Text30 = null;
        }
        base.SetEnabled(on);
    }

    /// <summary>0066AAD0(text) (RET 4; raw): the text for the next key. While it is on: reported ("Is_Enabled()" 00B8D250, line 0x87), nothing.</summary>
    public void SetText(EnbInterfaceTextElementRenderObj? text)
    {
        if (IsEnabled())
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8D250, File, 0x87);
            return;
        }
        text?.AddRef();
        Text30?.ReleaseRef();
        Text30 = text;
    }

    /// <summary>0066AB50 (thunk 0040D620; raw): the key's name in the active colour, "????" (00B8D260) without one. No text: reported ("!Text" 00B8D268, line 0x92).</summary>
    public void ShowKey()
    {
        if (Text30 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8D268, File, 0x92);
            return;
        }
        Text30.SetActiveColour(true);
        if (Key34.Key == 0 && Key34.Flags == 0)
        {
            Text30.SetTextWidgetText("????\0"u8, 0);
            return;
        }
        EnbHeapString name = default;
        name.Construct();
        DescribeKey(in Key34, ref name);
        Text30.SetTextWidgetText(GadgetText(name.CStr()), 0);
        name.Destruct();
    }

    private static ReadOnlySpan<byte> GadgetText(byte* text) => new(text, EnbStringEditor.StrLen(text) + 1);

    /// <summary>0042B7E0(event, text) (cdecl; thunk 00409E71): the text is emptied, then "Ctrl-" (0x200), "Alt-" (0x400) and "Shift-" (0x100) and the name of the key in the table
    /// 0042BC90 makes (00BDA928; of two names of a key the last one counts). A key without a name adds nothing.</summary>
    public static void DescribeKey(ref readonly EnbInputEvent e, ref EnbHeapString text)
    {
        text.Erase(0, EnbHeapString.Npos);
        if ((e.Flags & 0x200) != 0) Append(ref text, "Ctrl-");
        if ((e.Flags & 0x400) != 0) Append(ref text, "Alt-");
        if ((e.Flags & 0x100) != 0) Append(ref text, "Shift-");
        Append(ref text, EnbRetailKeyIdentity.Name(e.Key));
    }

    private static void Append(ref EnbHeapString text, string part)
    {
        byte* bytes = stackalloc byte[0x20];
        for (int i = 0; i < part.Length; i++) bytes[i] = (byte)part[i];
        text.Append(bytes, (uint)part.Length);
    }
}
