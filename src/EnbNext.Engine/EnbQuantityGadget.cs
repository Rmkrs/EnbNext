using System.Numerics;
using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The bar that asks how many of a pile the player takes (0x6C bytes, vtable 00AFADD4 over the rectangle's 00AF9B80; gd_selct.cpp). It opens at the
/// mouse; the number goes with the mouse, or is typed. A click or Enter takes it, the right button or Escape takes none; it is switched off then and <see
/// cref="Count48"/> is the answer. Its rectangle is the bar's on the 640 x 480 screen, but the mouse hits it anywhere. Made with each window of slots that
/// opens (006908E0). Managed: its five counted render objects; the typed text is on the retail heap. Type: +0x6C.</summary>
public sealed unsafe class EnbQuantityGadget : EnbRectGadget
{
    /// <summary>00B8D3B8: gd_selct.cpp.</summary>
    private const uint File = 0x00B8D3B8;

    /// <summary>+0x40: the player has chosen.</summary>
    public bool Done40;
    /// <summary>+0x41: a button or Enter or Escape is down.</summary>
    public bool Pressed41;
    /// <summary>+0x44: how many there are.</summary>
    public int Most44;
    /// <summary>+0x48: how many the player takes.</summary>
    public int Count48;
    /// <summary>+0x4C: what is typed, at most 10 digits.</summary>
    public EnbStringEditor* Editor4C;
    /// <summary>+0x50: the number.</summary>
    public EnbInterfaceTextElementRenderObj? Number50;
    /// <summary>+0x54: where it stands.</summary>
    public float NumberX54;
    /// <summary>+0x58: the bar, +0x5C the frame, +0x60 the back of the bar, +0x64 the back of the number.</summary>
    public EnbRect3DRenderObj? Bar58, Frame5C, Back60, NumberBack64;
    /// <summary>+0x68: the view it is in, not counted.</summary>
    public readonly IEnbGadgetView View68;

    /// <summary>0066CC00(view, most) (RET 8): the whole screen, every event (0x1FF), behind the others (-1000); the text with the font "GD_SELECT_FONT"
    /// (00B8D3A4).</summary>
    public EnbQuantityGadget(IEnbGadgetView view, int most) : base(0, 0, 1, 1, 0x1FF)
    {
        View68 = view;
        Most44 = most;
        SetSort(-1000);
        Editor4C = EnbStringEditor.Construct((EnbStringEditor*)EnbRetailHeap.AllocateMemory((uint)sizeof(EnbStringEditor)), 10, null, 0xC4, null);
        var size = new Vector4(0.1f);
        Bar58 = new EnbRect3DRenderObj(new Vector4(0f, 0.8f, 0.3f, 1f), in size);
        Frame5C = new EnbRect3DRenderObj(new Vector4(0.1f, 1f, 0.1f, 1f), in size);
        Back60 = new EnbRect3DRenderObj(new Vector4(0.1f, 0.1f, 0.1f, 1f), in size);
        NumberBack64 = new EnbRect3DRenderObj(new Vector4(0.1f, 0.1f, 0.1f, 1f), in size);
        Number50 = new EnbInterfaceTextElementRenderObj("GD_SELECT_FONT\0"u8, null, null);
        Number50.SetStaticSortLevel(4);
        Behind(Bar58, 4);
        Behind(Back60, 5);
        Behind(NumberBack64, 5);
        Behind(Frame5C, 6);
    }

    private static void Behind(EnbRect3DRenderObj part, int level)
    {
        part.SetStaticSortLevel(level);
        part.Model!.Bits &= ~(EnbMeshModelBits)0x10;
    }

    /// <summary>vt+0 0066D050 -&gt; 0066D080: switched off (this class's vt+0x40), then its parts.</summary>
    protected override void Destruct()
    {
        SetEnabled(false);
        if (Editor4C != null)
        {
            Editor4C->Destruct();
            EnbRetailHeap.FreeMemory(Editor4C);
        }
        Editor4C = null;
        Bar58?.ReleaseRef();
        Bar58 = null;
        Frame5C?.ReleaseRef();
        Frame5C = null;
        Back60?.ReleaseRef();
        Back60 = null;
        NumberBack64?.ReleaseRef();
        NumberBack64 = null;
        if (Number50 is not null)
        {
            Number50.RemoveFromScene();
            Number50.ReleaseRef();
            Number50 = null;
        }
        base.Destruct();
    }

    /// <summary>vt+0x30 0066D1B0 (RET 8): everywhere, while it asks.</summary>
    public override bool HitTest(float x, float y) => (Flags2C & 0x20) != 0 && !Done40;

    /// <summary>vt+0x2C 0066D1E0(event, x, y, events) (RET 0x10; raw): a press is noted and only the release after it counts, so that the press that opened the bar does not
    /// end it. A typed number above the most loses its last digits. While nothing is pressed the bar follows the typed number, or the mouse without
    /// one.</summary>
    public override bool OnEvent(ref EnbInputEvent e, float x, float y, uint events)
    {
        if ((Flags2C & 0x20) == 0 || Done40) return false;
        bool released = (e.Flags & 0x1000) != 0;
        if ((events & 1) != 0) Pressed41 = true;
        else if ((events & 4) != 0) Choose(true);
        else if ((events & 0x10) != 0) Pressed41 = true;
        else if ((events & 0x40) != 0) Choose(false);
        else if ((events & 0x100) != 0)
        {
            if (e.Key is 0xD or 0x1B)
            {
                if (released) Choose(e.Key == 0xD);
                else Pressed41 = true;
            }
            else TypeKey(ref e);
        }
        base.OnEvent(ref e, x, y, events);
        if (!Pressed41) ShowCount();
        else if (Done40) SetEnabled(false);
        return true;
    }

    private void Choose(bool take)
    {
        if (!Pressed41) return;
        if (!take) Count48 = 0;
        Done40 = true;
    }

    // ---- Next's own: its window of the Modern UI asks instead

    /// <summary>Something is typed.</summary>
    internal bool IsTyped => Editor4C->Text00 != null && *Editor4C->Text00 != 0;

    /// <summary>That many are taken, 0 for none; as after a click on the bar.</summary>
    internal void Answer(int count)
    {
        if ((Flags2C & 0x20) == 0 || Done40) return;
        (Count48, Done40) = (count, true);
        SetEnabled(false);
    }

    /// <summary>A key for the number.</summary>
    internal void Type(ref EnbInputEvent e)
    {
        TypeKey(ref e);
        if (!IsTyped) return;
        byte* text = Editor4C->CopyText(0xFFFFFFFF, null);
        Count48 = NumberOf(text);
        EnbRetailHeap.FreeMemory(text);
    }

    /// <summary>Its parts are in the scene, or not, while it asks.</summary>
    internal void Show(bool on)
    {
        if ((Flags2C & 0x20) == 0 || on == Frame5C!.IsInScene()) return;
        foreach (var part in (ReadOnlySpan<EnbRenderObjClass>)[Number50!, Bar58!, Back60!, NumberBack64!, Frame5C])
        {
            if (on) PutIn(part);
            else TakeOut(part);
        }
    }

    // atoi 00A27762.
    private static int NumberOf(byte* text) => EnbCrtCType.Installed.Atoi(new ReadOnlySpan<byte>(text, EnbStringEditor.StrLen(text)), 0);

    private void TypeKey(ref EnbInputEvent e)
    {
        Editor4C->Key(in e);
        byte* text = Editor4C->CopyText(0xFFFFFFFF, null);
        if (text == null) return;
        int number = NumberOf(text);
        if (number > Most44)
        {
            do
            {
                number /= 10;
                text[EnbStringEditor.StrLen(text) - 1] = 0;
            } while (number > Most44);
            Editor4C->Clear();
            Editor4C->InsertText(text);
        }
        EnbRetailHeap.FreeMemory(text);
    }

    private void ShowCount()
    {
        byte* text = Editor4C->CopyText(0xFFFFFFFF, null);
        float width;
        if (text == null || *text == 0)
        {
            width = EnbInputHandlers.GetMouseX() * 640f - 320f;
            width -= X30;
            if (!(width >= 0f)) width = 0f;
            else if (width > Width38) width = Width38;
            Count48 = (int)EnbX87.MulI32(Most44, width / Width38);
        }
        else
        {
            Count48 = NumberOf(text);
            width = EnbX87.DivI32ByI32(Count48, Most44);
            width *= Width38;
        }
        EnbRetailHeap.FreeMemory(text);
        Bar58!.SetRect(new Vector4(X30, Y34, width, Height3C));
        SetNumber(0);
        Number50!.SetPosition(new Vector3(NumberX54, Y34, 0f));
    }

    // 006CE420(number, mode, "%d" 00B71A6C, the count).
    private void SetNumber(int mode)
    {
        Span<byte> text = stackalloc byte[0x20];
        text.Clear();
        var line = new EnbCrtSnprintf(text, "%d"u8);
        line.Int(Count48);
        line.End();
        Number50!.SetTextWidgetText(text, mode);
    }

    /// <summary>vt+0x40 0066D520(on) (RET 4; raw), then the base's (0065F640). On: it asks for one of <see cref="Most44"/>: nothing typed, all of them chosen, the bar as wide as there are, but
    /// between three numbers and 192, its right end at the lower right corner of the mouse's picture (vt+0x44 of the view; without one the mouse), kept on the screen; the parts into the
    /// view's scene. Off: they are taken out.</summary>
    public override void SetEnabled(bool on)
    {
        if (on) Open();
        else
        {
            TakeOut(Frame5C!);
            TakeOut(NumberBack64!);
            TakeOut(Back60!);
            TakeOut(Bar58!);
            TakeOut(Number50!);
        }
        base.SetEnabled(on);
    }

    private static void TakeOut(EnbRenderObjClass part)
    {
        if (part.IsInScene()) part.RemoveFromScene();
    }

    private void Open()
    {
        Done40 = false;
        Pressed41 = false;
        Editor4C->Clear();
        if (View68.GetMouse() is { } mouse)
        {
            X30 = mouse.Place14.X + mouse.Size1C.X;
            Y34 = mouse.Place14.Y + mouse.Size1C.Y;
        }
        else
        {
            X30 = EnbInputHandlers.GetMouseX();
            Y34 = EnbInputHandlers.GetMouseY();
        }
        X30 = X30 * 640f - 320f;
        Y34 = 240f - Y34 * 480f;
        int digits = 0;
        for (int rest = Most44; rest != 0; rest /= 10) digits++;
        var font = Number50!.Font;
        float number = 8f;
        if (font is null) EnbRetailReport.ReportAssertionFailure(0x00B7AF10, File, 0x171);
        else
        {
            number = font.ScreenCharWidth(0x35, 640f) + 2f;
            number *= digits;
        }
        Width38 = Most44;
        float height = font!.ScreenHeight(480f) + 1f;
        Height3C = height;
        float least = number * 3f;
        if (least > Width38) Width38 = least;
        if (Width38 > 192f) Width38 = 192f;
        float right = 320f - number;
        if (!(right >= X30)) X30 = right;
        X30 -= Width38;
        if (!(X30 >= -right)) X30 = -right;
        if (!(height >= Y34)) Y34 -= height;
        float lowest = 480f - height;
        if (!(lowest >= Y34)) Y34 = lowest;
        X30 = (float)Math.Floor((double)X30);
        Y34 = (float)Math.Floor((double)Y34);
        Bar58!.SetRect(new Vector4(X30, Y34, Width38, Height3C));
        float all = number + Width38;
        Frame5C!.SetRect(new Vector4(X30 - 1f, Y34 + 1f, all + 3f, Height3C + 2f));
        Back60!.SetRect(new Vector4(X30, Y34, Width38, Height3C));
        float end = Width38 + X30;
        NumberX54 = end + 1f;
        NumberBack64!.SetRect(new Vector4(NumberX54, Y34, number, Height3C));
        NumberX54 += 1f;
        Count48 = Most44;
        SetNumber(2);
        PutIn(Number50);
        PutIn(Bar58);
        PutIn(Back60);
        PutIn(NumberBack64);
        PutIn(Frame5C);
    }

    private void PutIn(EnbRenderObjClass part)
    {
        if (!part.IsInScene()) part.AddToScene(View68.GetScene()!);
    }
}
